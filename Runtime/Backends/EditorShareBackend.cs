#if UNITY_EDITOR
using UnityEngine;

namespace OpenNativeShare
{
    /// <summary>
    /// Editor behaviour: on Windows/macOS editors the real native share UI is used when the
    /// native library is present. Otherwise (Linux editor, library not built yet) it falls back to:
    /// text -> clipboard, first file -> revealed in Explorer/Finder.
    /// </summary>
    internal sealed class EditorShareBackend : IShareBackend
    {
#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
        private readonly DesktopShareBackend native = new DesktopShareBackend();
#endif
        public bool IsSupported { get { return true; } }

        public bool Share(ShareRequest r)
        {
#if UNITY_EDITOR_WIN || UNITY_EDITOR_OSX
            try { if (native.IsSupported && native.Share(r)) return true; }
            catch (System.Exception e) { Debug.LogWarning("[OpenNativeShare] Native share failed in Editor, using fallback. " + e.Message); }
#endif
            if (!string.IsNullOrEmpty(r.Text)) GUIUtility.systemCopyBuffer = r.Text;
            if (r.Files.Count > 0) UnityEditor.EditorUtility.RevealInFinder(r.Files[0]);
            Debug.Log("[OpenNativeShare] (Editor fallback) Text copied to clipboard" +
                      (r.Files.Count > 0 ? ", " + r.Files.Count + " file(s) - first one revealed." : ".") +
                      "\nTitle: " + r.Title + "\nText: " + r.Text + "\nFiles:\n" + r.FilesJoined);
            NativeShareCallbackReceiver.Enqueue(ShareResult.Unknown, "EditorFallback");
            return true;
        }
    }
}
#endif
