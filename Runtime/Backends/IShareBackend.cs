using System.Collections.Generic;

namespace OpenNativeShare
{
    internal sealed class ShareRequest
    {
        public string Title = "";
        public string Subject = "";
        public string Text = "";
        public readonly List<string> Files = new List<string>();
        /// <summary>Normalized viewport position (0-1, origin bottom-left) used as popover anchor. -1 = centre.</summary>
        public float AnchorX = -1f, AnchorY = -1f;
        /// <summary>Windows / macOS: add a native 'Copy' entry to the share UI (text only).</summary>
        public bool ShowCopy = true;
        public string FilesJoined { get { return string.Join("\n", Files.ToArray()); } }
    }

    internal interface IShareBackend
    {
        bool IsSupported { get; }
        /// <summary>Returns true if the share UI was launched.</summary>
        bool Share(ShareRequest request);
    }

    internal static class ShareBackendFactory
    {
        private static IShareBackend backend;

        internal static IShareBackend Get()
        {
            if (backend != null) return backend;
#if UNITY_EDITOR
            // Must come first: UNITY_ANDROID / UNITY_IOS are also defined inside the Editor
            // when that build target is selected, but the native code can't run there.
            backend = new EditorShareBackend();
#elif UNITY_ANDROID
            backend = new AndroidShareBackend();
#elif UNITY_IOS
            backend = new IOSShareBackend();
#elif UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX
            backend = new DesktopShareBackend();
#elif UNITY_WEBGL
            backend = new WebGLShareBackend();
#else
            backend = new UnsupportedShareBackend();
#endif
            return backend;
        }
    }

    internal sealed class UnsupportedShareBackend : IShareBackend
    {
        public bool IsSupported { get { return false; } }
        public bool Share(ShareRequest request) { return false; }
    }
}
