#if UNITY_WEBGL && !UNITY_EDITOR
using System.IO;
using System.Runtime.InteropServices;

namespace OpenNativeShare
{
    /// <summary>Web Share API through Plugins/WebGL/OpenNativeShare.jslib (with a fallback dialog).</summary>
    internal sealed class WebGLShareBackend : IShareBackend
    {
        [DllImport("__Internal")] private static extern void OpenNativeShare_WebGL_Reset();
        [DllImport("__Internal")] private static extern void OpenNativeShare_WebGL_AddFile(string name, string mime, byte[] data, int length);
        [DllImport("__Internal")] private static extern void OpenNativeShare_WebGL_Share(string title, string text, string url);
        [DllImport("__Internal")] private static extern void OpenNativeShare_WebGL_Copy(string text);

        public bool IsSupported { get { return true; } } // worst case the built-in dialog is shown

        public bool Share(ShareRequest r)
        {
            OpenNativeShare_WebGL_Reset();
            foreach (string path in r.Files)
            {
                byte[] data = File.ReadAllBytes(path);
                OpenNativeShare_WebGL_AddFile(Path.GetFileName(path), MimeFor(path), data, data.Length);
            }

            string text = (r.Text ?? "").Trim();
            string url = "";
            bool isUrl = (text.StartsWith("http://") || text.StartsWith("https://")) && text.IndexOfAny(new[] { ' ', '\n', '\r', '\t' }) < 0;
            if (isUrl) { url = text; text = ""; }

            OpenNativeShare_WebGL_Share(r.Title ?? "", text, url);
            return true;
        }

        internal static void Copy(string text) { OpenNativeShare_WebGL_Copy(text ?? ""); }

        private static string MimeFor(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".png": return "image/png";
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".mp4": return "video/mp4";
                case ".webm": return "video/webm";
                case ".mp3": return "audio/mpeg";
                case ".wav": return "audio/wav";
                case ".pdf": return "application/pdf";
                case ".txt": return "text/plain";
                case ".csv": return "text/csv";
                case ".json": return "application/json";
                case ".zip": return "application/zip";
                default: return "application/octet-stream";
            }
        }
    }
}
#endif
