using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace OpenNativeShare
{
    /// <summary>
    /// Cross-platform native share sheet.
    /// <code>
    /// new NativeShare()
    ///     .SetTitle("My Game")
    ///     .SetText("Check out my score!")
    ///     .AddFile(path)
    ///     .SetCallback((result, target) => Debug.Log(result + " " + target))
    ///     .Share();
    /// </code>
    /// </summary>
    public sealed class NativeShare
    {
        private readonly ShareRequest request = new ShareRequest();
        private ShareCallback callback;

        private static bool cleaned;

        /// <summary>
        /// Windows only (ignored elsewhere). Default false = text is shared as plain text only.
        /// Set to true as a workaround if some share targets (Teams, Mail...) open blank for text-only shares:
        /// the text is then also attached as a small .txt file (WindowsTextFileName).
        /// </summary>
        public static bool WindowsShareTextAsFile = false;
        public static string WindowsTextFileName = "message.txt";

        // ---------------------------------------------------------------- builder API

        public NativeShare SetTitle(string title) { request.Title = title ?? ""; return this; }

        /// <summary>E-mail style subject (used by mail apps on Android / iOS).</summary>
        public NativeShare SetSubject(string subject) { request.Subject = subject ?? ""; return this; }

        public NativeShare SetText(string text) { request.Text = text ?? ""; return this; }

        /// <summary>Adds any file (image, video, pdf, zip...) by absolute path.</summary>
        public NativeShare AddFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return this;
            if (path.StartsWith("file://")) path = path.Substring(7);
            if (!File.Exists(path))
            {
                Debug.LogWarning("[OpenNativeShare] File not found, skipped: " + path);
                return this;
            }
            request.Files.Add(Path.GetFullPath(path));
            return this;
        }

        public NativeShare AddFiles(IEnumerable<string> paths)
        {
            if (paths == null) return this;
            foreach (string p in paths) AddFile(p);
            return this;
        }

        /// <summary>Writes the bytes to a temp file and adds it. Handy for generated content.</summary>
        public NativeShare AddFile(byte[] data, string fileName)
        {
            if (data == null || data.Length == 0) return this;
            fileName = SanitizeFileName(fileName);
            string dir = Path.Combine(TempDir, Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, fileName);
            File.WriteAllBytes(path, data);
            request.Files.Add(path);
            return this;
        }

        /// <summary>Encodes a texture (.png by default, .jpg/.jpeg by extension) and adds it.</summary>
        public NativeShare AddImage(Texture2D texture, string fileName = "image.png")
        {
            if (texture == null) return this;
            Texture2D readable = texture;
            bool created = false;
            if (!texture.isReadable)
            {
                RenderTexture rt = RenderTexture.GetTemporary(texture.width, texture.height, 0);
                Graphics.Blit(texture, rt);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                readable = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                readable.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                created = true;
            }

            string ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
            byte[] bytes = (ext == ".jpg" || ext == ".jpeg") ? readable.EncodeToJPG(95) : readable.EncodeToPNG();
            if (created) UnityEngine.Object.Destroy(readable);
            return AddFile(bytes, string.IsNullOrEmpty(ext) ? fileName + ".png" : fileName);
        }

        /// <summary>
        /// iPad popover / macOS anchor as a normalized viewport position (0-1, origin bottom-left).
        /// Default is the screen centre.
        /// </summary>
        public NativeShare SetAnchor(Vector2 normalizedViewportPosition)
        {
            request.AnchorX = Mathf.Clamp01(normalizedViewportPosition.x);
            request.AnchorY = Mathf.Clamp01(normalizedViewportPosition.y);
            return this;
        }

        /// <summary>
        /// Windows / macOS: adds a native "Copy" entry (copies the text) to the share UI. Default true.
        /// Android, iOS and WebGL already offer Copy themselves, so this has no effect there.
        /// </summary>
        public NativeShare SetShowCopyOption(bool show) { request.ShowCopy = show; return this; }

        public NativeShare SetCallback(ShareCallback onComplete) { callback = onComplete; return this; }

        // ---------------------------------------------------------------- actions

        /// <summary>Opens the native share UI. Returns true if it was launched.</summary>
        public bool Share()
        {
            NativeShareCallbackReceiver.SetPending(callback);
            NativeShareCallbackReceiver.EnsureExists();
            CleanOldTempFiles();

            if (string.IsNullOrEmpty(request.Text) && request.Files.Count == 0)
            {
                Debug.LogWarning("[OpenNativeShare] Nothing to share. Set text or add a file.");
                NativeShareCallbackReceiver.Enqueue(ShareResult.Failed, "");
                return false;
            }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (WindowsShareTextAsFile && request.Files.Count == 0 && !string.IsNullOrEmpty(request.Text))
            {
                UTF8Encoding utf8 = new UTF8Encoding(true); // BOM keeps Notepad happy with non-ASCII text
                byte[] body = utf8.GetBytes(request.Text);
                byte[] bom = utf8.GetPreamble();
                byte[] all = new byte[bom.Length + body.Length];
                System.Buffer.BlockCopy(bom, 0, all, 0, bom.Length);
                System.Buffer.BlockCopy(body, 0, all, bom.Length, body.Length);
                AddFile(all, WindowsTextFileName);
            }
#endif
            IShareBackend backend = ShareBackendFactory.Get();
            if (!backend.IsSupported)
            {
                Debug.LogWarning("[OpenNativeShare] Sharing is not supported on this platform.");
                NativeShareCallbackReceiver.Enqueue(ShareResult.NotSupported, "");
                return false;
            }

            try
            {
                if (backend.Share(request)) return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            NativeShareCallbackReceiver.Enqueue(ShareResult.Failed, "");
            return false;
        }

        /// <summary>True when a native share UI (or the Editor fallback) is available.</summary>
        public static bool IsSupported { get { return ShareBackendFactory.Get().IsSupported; } }

        /// <summary>Captures the screen at the end of the frame and shares it. Play mode only.</summary>
        public static void ShareScreenshot(string text = "", string title = "", ShareCallback onComplete = null)
        {
            if (!NativeShareCallbackReceiver.StartRoutine(ScreenshotRoutine(text, title, onComplete)))
                Debug.LogWarning("[OpenNativeShare] ShareScreenshot only works in Play mode.");
        }

        /// <summary>
        /// Copies text to the system clipboard on every platform (Android, iOS, Windows, macOS, WebGL).
        /// On WebGL call it from a click/tap handler (browser requirement).
        /// </summary>
        public static void CopyToClipboard(string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLShareBackend.Copy(text);
#else
            GUIUtility.systemCopyBuffer = text ?? "";
#endif
        }

        /// <summary>Deletes all temporary files created by this plugin.</summary>
        public static void ClearTempFiles()
        {
            try { if (Directory.Exists(TempDir)) Directory.Delete(TempDir, true); }
            catch (Exception e) { Debug.LogWarning("[OpenNativeShare] " + e.Message); }
        }

        // ---------------------------------------------------------------- internals

        private static IEnumerator ScreenshotRoutine(string text, string title, ShareCallback cb)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            NativeShare share = new NativeShare().SetTitle(title).SetText(text).SetCallback(cb).AddImage(tex, "screenshot.png");
            UnityEngine.Object.Destroy(tex);
            share.Share();
        }

        private static string TempDir { get { return Path.Combine(Application.temporaryCachePath, "OpenNativeShare"); } }

        private static string SanitizeFileName(string name)
        {
            name = Path.GetFileName(string.IsNullOrEmpty(name) ? "file" : name);
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return string.IsNullOrEmpty(name) ? "file" : name;
        }

        // Delete temp folders older than 24 h, once per session.
        private static void CleanOldTempFiles()
        {
            if (cleaned) return;
            cleaned = true;
            try
            {
                if (!Directory.Exists(TempDir)) return;
                foreach (string d in Directory.GetDirectories(TempDir))
                    if ((DateTime.UtcNow - Directory.GetCreationTimeUtc(d)).TotalHours > 24) Directory.Delete(d, true);
            }
            catch (Exception) { /* best effort */ }
        }
    }
}
