# Changelog
## 1.1.0
- WebGL support: Web Share API (text, images, video, files) through `OpenNativeShare.jslib`, built-in fallback dialog
  (copy / WhatsApp / Telegram / X / Facebook / email / download), optional custom HTML template + handler.
- `NativeShare.CopyToClipboard(string)` on all platforms.
- Windows: text-only shares also attach a `.txt` file (`NativeShare.WindowsShareTextAsFile`, default on) because some
  share targets (Teams / Mail) opened blank for text-only shares. Lone URLs are also passed as a web link.
- Docs: `Documentation~/WebGL.md` (WebGL requirements, custom page, writing your own .jslib).
## 1.0.1
- Windows: fix blank share target (Teams / Mail / OneNote) when sharing text only.
  Text-only shares now fill the DataPackage synchronously; added description + copy operation.
## 1.0.0
- Initial release: Android, iOS, macOS, Windows, Editor fallback.
