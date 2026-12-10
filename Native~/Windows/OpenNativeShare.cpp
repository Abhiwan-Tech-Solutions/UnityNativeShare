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
#include <winrt/Windows.ApplicationModel.DataTransfer.h>

#include <memory>
#include <string>
#include <vector>

#pragma comment(lib, "windowsapp")

using namespace winrt;
using namespace winrt::Windows::Foundation;
using namespace winrt::Windows::Foundation::Collections;
using namespace winrt::Windows::Storage;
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
    const char* title, const char* text, const char* files, float /*anchorX*/, float /*anchorY*/, ResultCallback cb)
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

        g_dtm = dtm;
        check_hresult(interop->ShowShareUIForWindow(hwnd));
        return 1;
    }
    catch (...)
    {
        return 0;
    }
}
