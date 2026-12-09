#if UNITY_IOS
using System.Runtime.InteropServices;

namespace OpenNativeShare
{
    internal sealed class IOSShareBackend : IShareBackend
    {
        [DllImport("__Internal")]
        private static extern int _OpenNativeShare_Share(string title, string subject, string text, string files, float anchorX, float anchorY);

        public bool IsSupported { get { return true; } }

        public bool Share(ShareRequest r)
        {
            return _OpenNativeShare_Share(r.Title ?? "", r.Subject ?? "", r.Text ?? "", r.FilesJoined, r.AnchorX, r.AnchorY) == 1;
        }
    }
}
#endif
