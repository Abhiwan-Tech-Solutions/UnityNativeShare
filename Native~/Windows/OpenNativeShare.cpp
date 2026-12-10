// Windows native part of Open Native Share (C++/WinRT). Requires Windows 10 1607+.
// Opens the system Share UI via IDataTransferManagerInterop for the Unity window.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <roapi.h>
#include <unknwn.h>

#include <winrt/base.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.Storage.h>
#include <winrt/Windows.Storage.Streams.h>
#include <winrt/Windows.UI.h>
#include <winrt/Windows.ApplicationModel.DataTransfer.h>

#include <memory>
#include <string>
#include <thread>
#include <cstring>
#include <vector>

#pragma comment(lib, "windowsapp")

using namespace winrt;
using namespace winrt::Windows::Foundation;
using namespace winrt::Windows::Foundation::Collections;
using namespace winrt::Windows::Storage;
using namespace winrt::Windows::Storage::Streams;
using namespace winrt::Windows::ApplicationModel::DataTransfer;

// Declared here so we don't depend on which SDK header defines it.
struct __declspec(uuid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8")) IShareInterop : ::IUnknown
{
    virtual HRESULT __stdcall GetForWindow(HWND appWindow, REFIID riid, void** dataTransferManager) = 0;
    virtual HRESULT __stdcall ShowShareUIForWindow(HWND appWindow) = 0;
};

typedef void(__cdecl* ResultCallback)(int code, const char* target);

namespace
{
    struct ShareState
    {
        std::wstring title;
        std::wstring text;
        std::vector<std::wstring> files;
    };

    DataTransferManager g_dtm{ nullptr };
    event_token g_dataToken{};
    event_token g_chosenToken{};
    event_token g_providersToken{};
    RandomAccessStreamReference g_copyIcon{ nullptr };

    const unsigned char kCopyIconPng[] = {
    0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 0x00, 0x00, 0x00, 0x0d, 0x49, 0x48, 0x44, 0x52,
    0x00, 0x00, 0x00, 0x40, 0x00, 0x00, 0x00, 0x40, 0x08, 0x06, 0x00, 0x00, 0x00, 0xaa, 0x69, 0x71,
    0xde, 0x00, 0x00, 0x00, 0x67, 0x49, 0x44, 0x41, 0x54, 0x78, 0xda, 0xed, 0xd9, 0xc1, 0x09, 0x00,
    0x30, 0x08, 0x04, 0x41, 0xfb, 0x6f, 0x3a, 0x69, 0x22, 0x04, 0x4f, 0x67, 0x1b, 0x10, 0xe6, 0x75,
    0x60, 0x95, 0x24, 0x49, 0xd2, 0xe3, 0xce, 0xe7, 0x00, 0x00, 0x68, 0x0c, 0x90, 0x7c, 0x03, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x24, 0x8c, 0x2d, 0x00, 0x00, 0x06, 0x2e, 0x3d, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x80, 0xd5, 0x00,
    0xed, 0x5e, 0x63, 0x00, 0x00, 0x2c, 0xfc, 0xf8, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x00, 0x00, 0x80, 0x24, 0x49, 0x92, 0x94, 0xdd, 0x05, 0x9a, 0xa7, 0x04, 0xdd,
    0x12, 0x68, 0xb1, 0x86, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4e, 0x44, 0xae, 0x42, 0x60, 0x82
    };

    // Writes the embedded PNG to %TEMP% and wraps it as a stream reference (once).
    void EnsureCopyIcon()
    {
        if (g_copyIcon) return;
        try
        {
            wchar_t tmp[MAX_PATH];
            if (!GetTempPathW(MAX_PATH, tmp)) return;
            std::wstring path = std::wstring(tmp) + L"OpenNativeShare_copy_icon.png";
            HANDLE f = CreateFileW(path.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
            if (f == INVALID_HANDLE_VALUE) return;
            DWORD written = 0;
            WriteFile(f, kCopyIconPng, static_cast<DWORD>(sizeof(kCopyIconPng)), &written, nullptr);
            CloseHandle(f);

            // Resolve the file on a worker (MTA) thread so we never block an STA with an async .get().
            std::thread t([path]()
            {
                try
                {
                    winrt::init_apartment(winrt::apartment_type::multi_threaded);
                    StorageFile file = StorageFile::GetFileFromPathAsync(hstring(path)).get();
                    g_copyIcon = RandomAccessStreamReference::CreateFromFile(file);
                }
                catch (...) {}
            });
            t.join();
        }
        catch (...) {}
    }

    bool CopyTextToClipboard(HWND owner, const std::wstring& text)
    {
        if (!OpenClipboard(owner)) return false;
        EmptyClipboard();
        size_t bytes = (text.size() + 1) * sizeof(wchar_t);
        HGLOBAL h = GlobalAlloc(GMEM_MOVEABLE, bytes);
        if (!h) { CloseClipboard(); return false; }
        void* ptr = GlobalLock(h);
        std::memcpy(ptr, text.c_str(), bytes);
        GlobalUnlock(h);
        if (!SetClipboardData(CF_UNICODETEXT, h)) { GlobalFree(h); CloseClipboard(); return false; }
        CloseClipboard();
        return true;
    }


    // Resolves files off the UI thread, then completes the deferral. Only used when files are shared.
    winrt::fire_and_forget AddFilesAsync(std::shared_ptr<ShareState> s, DataPackage data, DataRequestDeferral deferral)
    {
        co_await winrt::resume_background();
        try
        {
            std::vector<IStorageItem> items;
            for (auto const& path : s->files)
            {
                StorageFile f = co_await StorageFile::GetFileFromPathAsync(hstring(path));
                items.push_back(f);
            }
            data.SetStorageItems(winrt::single_threaded_vector<IStorageItem>(std::move(items)), true);
        }
        catch (...) { /* share what we could resolve */ }
        deferral.Complete();
    }

    std::wstring Widen(const char* s)
    {
        if (!s || !s[0]) return L"";
        int n = MultiByteToWideChar(CP_UTF8, 0, s, -1, nullptr, 0);
        if (n <= 1) return L"";
        std::wstring w(static_cast<size_t>(n - 1), L'\0');
        MultiByteToWideChar(CP_UTF8, 0, s, -1, &w[0], n);
        return w;
    }

    std::vector<std::wstring> SplitLines(const std::wstring& s)
    {
        std::vector<std::wstring> out;
        size_t start = 0;
        while (start <= s.size())
        {
            size_t end = s.find(L'\n', start);
            if (end == std::wstring::npos) end = s.size();
            std::wstring line = s.substr(start, end - start);
            for (auto& c : line) if (c == L'/') c = L'\\';
            if (!line.empty()) out.push_back(line);
            start = end + 1;
        }
        return out;
    }

    BOOL CALLBACK EnumProc(HWND h, LPARAM lp)
    {
        DWORD pid = 0;
        GetWindowThreadProcessId(h, &pid);
        if (pid == GetCurrentProcessId() && IsWindowVisible(h) && GetWindow(h, GW_OWNER) == nullptr)
        {
            *reinterpret_cast<HWND*>(lp) = h;
            return FALSE;
        }
        return TRUE;
    }

    HWND FindUnityWindow()
    {
        HWND h = GetActiveWindow();
        if (h) return GetAncestor(h, GA_ROOTOWNER);
        h = GetForegroundWindow();
        if (h)
        {
            DWORD pid = 0;
            GetWindowThreadProcessId(h, &pid);
            if (pid == GetCurrentProcessId()) return h;
        }
        HWND found = nullptr;
        EnumWindows(EnumProc, reinterpret_cast<LPARAM>(&found));
        return found;
    }
}

extern "C" __declspec(dllexport) int __cdecl OpenNativeShare_IsSupported()
{
    try
    {
        RoInitialize(RO_INIT_SINGLETHREADED); // ignore result: may already be initialised
        auto interop = winrt::get_activation_factory<DataTransferManager, IShareInterop>();
        return interop ? 1 : 0;
    }
    catch (...) { return 0; }
}

extern "C" __declspec(dllexport) int __cdecl OpenNativeShare_Share(
    const char* title, const char* text, const char* files, float /*anchorX*/, float /*anchorY*/, int showCopy, ResultCallback cb)
{
    try
    {
        RoInitialize(RO_INIT_SINGLETHREADED);

        auto state = std::make_shared<ShareState>();
        state->title = Widen(title);
        state->text = Widen(text);
        state->files = SplitLines(Widen(files));
        if (state->text.empty() && state->files.empty()) return 0;
        if (state->title.empty()) state->title = L"Share";

        HWND hwnd = FindUnityWindow();
        if (!hwnd) return 0;

        auto interop = winrt::get_activation_factory<DataTransferManager, IShareInterop>();

        // Drop handlers from a previous share so they don't stack up.
        if (g_dtm)
        {
            g_dtm.DataRequested(g_dataToken);
            g_dtm.TargetApplicationChosen(g_chosenToken);
            g_dtm.ShareProvidersRequested(g_providersToken);
            g_dtm = nullptr;
        }

        DataTransferManager dtm{ nullptr };
        check_hresult(interop->GetForWindow(hwnd, winrt::guid_of<DataTransferManager>(), winrt::put_abi(dtm)));

        g_dataToken = dtm.DataRequested(
            [state](DataTransferManager const&, DataRequestedEventArgs const& args)
            {
                // Plain synchronous handler (same pattern as Microsoft's sample).
                // A deferral is only taken when files must be resolved asynchronously.
                auto request = args.Request();
                auto data = request.Data();

                data.Properties().Title(hstring(state->title));
                std::wstring desc = state->text.empty() ? state->title : state->text.substr(0, 100);
                data.Properties().Description(hstring(desc));
                data.RequestedOperation(DataPackageOperation::Copy);

                if (!state->text.empty()) data.SetText(hstring(state->text));

                // A lone URL is also offered as a web link (better support in some targets).
                const std::wstring& t = state->text;
                if ((t.rfind(L"http://", 0) == 0 || t.rfind(L"https://", 0) == 0) &&
                    t.find_first_of(L" \t\r\n") == std::wstring::npos)
                {
                    try { data.SetWebLink(Uri(hstring(t))); } catch (...) {}
                }

                if (!state->files.empty())
                {
                    auto deferral = request.GetDeferral();
                    AddFilesAsync(state, data, deferral);
                }
            });

        g_chosenToken = dtm.TargetApplicationChosen(
            [cb](DataTransferManager const&, TargetApplicationChosenEventArgs const& args)
            {
                if (!cb) return;
                std::string name = winrt::to_string(args.ApplicationName());
                cb(1, name.c_str());
            });

        // Native "Copy" entry inside the Share UI (Windows 10 1709+). Failure here must never break sharing.
        if (showCopy && !state->text.empty())
        {
            try
            {
                EnsureCopyIcon();
                if (g_copyIcon)
                {
                    g_providersToken = dtm.ShareProvidersRequested(
                        [state, cb, hwnd](DataTransferManager const&, ShareProvidersRequestedEventArgs const& args)
                        {
                            ShareProviderHandler handler([state, cb, hwnd](ShareProviderOperation const& op)
                            {
                                bool ok = CopyTextToClipboard(hwnd, state->text);
                                op.ReportCompleted();
                                if (cb) cb(ok ? 1 : 4, "Copy");
                            });
                            winrt::Windows::UI::Color bg{ 255, 60, 60, 60 };
                            ShareProvider provider(hstring(L"Copy"), g_copyIcon, bg, handler);
                            args.Providers().Append(provider);
                        });
                }
            }
            catch (...) {}
        }

        g_dtm = dtm;
        check_hresult(interop->ShowShareUIForWindow(hwnd));
        return 1;
    }
    catch (...)
    {
        return 0;
    }
}
