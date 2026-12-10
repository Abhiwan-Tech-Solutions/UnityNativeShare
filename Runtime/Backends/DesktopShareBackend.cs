#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
using System;
using System.Runtime.InteropServices;
using System.Text;
using AOT;
using UnityEngine;

namespace OpenNativeShare
{
    /// <summary>Windows (WinRT Share UI) and macOS (NSSharingServicePicker) through one native library.</summary>
    internal sealed class DesktopShareBackend : IShareBackend
    {
        private const string Lib = "OpenNativeShare";

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void NativeCallback(int code, IntPtr targetUtf8);

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern int OpenNativeShare_IsSupported();

        // Strings are passed as null-terminated UTF-8 byte arrays so non-ASCII text works on Windows too.
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
        private static extern int OpenNativeShare_Share(byte[] title, byte[] text, byte[] files, float anchorX, float anchorY, int showCopy, NativeCallback callback);

        private static readonly NativeCallback callbackRef = OnNative; // keep alive (GC)
        private int supported = -1;

        public bool IsSupported
        {
            get
            {
                if (supported < 0)
                {
                    try { supported = OpenNativeShare_IsSupported() == 1 ? 1 : 0; }
                    catch (DllNotFoundException) { supported = 0; }
                    catch (EntryPointNotFoundException) { supported = 0; }
                    catch (BadImageFormatException) { supported = 0; }
                    if (supported == 0)
                        Debug.LogWarning("[OpenNativeShare] Native desktop library missing or unsupported. See README > 'Building the native libraries'.");
                }
                return supported == 1;
            }
        }

        public bool Share(ShareRequest r)
        {
            if (!IsSupported) return false;
            return OpenNativeShare_Share(Utf8(r.Title), Utf8(r.Text), Utf8(r.FilesJoined), r.AnchorX, r.AnchorY, r.ShowCopy ? 1 : 0, callbackRef) == 1;
        }

        [MonoPInvokeCallback(typeof(NativeCallback))]
        private static void OnNative(int code, IntPtr target)
        {
            NativeShareCallbackReceiver.Enqueue(NativeShareCallbackReceiver.FromCode(code), PtrToUtf8(target));
        }

        private static byte[] Utf8(string s) { return Encoding.UTF8.GetBytes((s ?? "") + "\0"); }

        private static string PtrToUtf8(IntPtr p)
        {
            if (p == IntPtr.Zero) return string.Empty;
            int len = 0;
            while (Marshal.ReadByte(p, len) != 0) len++;
            byte[] bytes = new byte[len];
            Marshal.Copy(p, bytes, 0, len);
            return Encoding.UTF8.GetString(bytes);
        }
    }
}
#endif
