# Open Native Share for Unity

One-line **native share sheet** for Unity. Share **text, images, videos and any file** on
**Android, iOS, macOS, Windows and WebGL** - with **Editor support**. MIT licensed.

Unity **2020.3.18f1 and newer** (incl. Unity 2021 / 2022 / 6).

```csharp
using OpenNativeShare;

new NativeShare()
    .SetTitle("My Game")
    .SetText("Check out my score!")
    .AddFile(pathToVideoOrImageOrAnyFile)
    .SetCallback((result, target) => Debug.Log(result + " via " + target))
    .Share();

NativeShare.ShareScreenshot("Look at this!");          // screenshot helper (Play mode)
new NativeShare().AddImage(texture2D, "pic.png").Share();
new NativeShare().AddFile(bytes, "report.pdf").Share(); // generated data
```

## Install
`Window > Package Manager > + > Add package from git URL...`
```
https://github.com/Abhiwan-Tech-Solutions/UnityNativeShare.git
```
Import the **Demo** sample from the Package Manager to try it.

## Platform support

| Platform | Implementation | Result callback |
|---|---|---|
| Android 5+ | `Intent.createChooser` + built-in content provider (no AndroidX needed) | `Shared` + chosen app package. Cancel is not reported by Android |
| iOS 9+ (iPhone & iPad) | `UIActivityViewController` (iPad popover handled) | `Shared` / `NotShared` + activity type |
| macOS 10.13+ (Intel & Apple Silicon) | `NSSharingServicePicker` | `Shared` / `NotShared` + service name |
| Windows 10 1607+ (x64 / x86) | WinRT Share UI via `IDataTransferManagerInterop` | `Shared` + app name. Cancel is not reported by Windows |
| Unity Editor (Win/Mac) | Real native UI when native lib is built, otherwise fallback | |
| Editor fallback / Linux editor | text -> clipboard, first file revealed in Explorer/Finder | `Unknown` |
| WebGL (browser) | Web Share API via `.jslib`; fallback dialog on browsers without it; optional custom HTML | `Shared` / `NotShared` + target name for fallback actions |
| Linux player | not supported -> `ShareResult.NotSupported` | |

Everything is automatic: the Android provider is injected into the manifest at build time; nothing
needs to be linked or configured on iOS.

## API
| Member | Description |
|---|---|
| `SetTitle(string)` / `SetSubject(string)` / `SetText(string)` | Chooser title, mail subject, text |
| `AddFile(string path)` / `AddFiles(IEnumerable<string>)` | Share existing files (absolute path) |
| `AddFile(byte[] data, string fileName)` | Share generated data |
| `AddImage(Texture2D, string fileName)` | PNG or JPG (by extension); non-readable textures work |
| `SetAnchor(Vector2 viewport01)` | iPad / macOS popover anchor (default: centre) |
| `SetShowCopyOption(bool)` | Windows / macOS: native "Copy" entry in the share UI (default on) |
| `SetCallback(ShareCallback)` | Called on the main thread |
| `Share()` | Opens the share UI, returns `true` if launched |
| `NativeShare.IsSupported` | Is sharing available? |
| `NativeShare.ShareScreenshot(...)` | Captures + shares the screen |
| `NativeShare.CopyToClipboard(string)` | Native copy on every platform (call from a click on WebGL) |
| `NativeShare.WindowsShareTextAsFile` | Windows workaround, **off by default**: when `true`, text-only shares also attach a `.txt` file |
| `NativeShare.ClearTempFiles()` | Removes temp files created by the plugin |

Files must be real files on disk (not `StreamingAssets` paths inside an APK).

## WebGL
See [`Documentation~/WebGL.md`](Documentation~/WebGL.md): browser requirements, custom HTML template, and how to call your own `.jslib`.

## Building the native libraries (macOS & Windows)
Binaries are built from `Native~/`. Easiest: push to GitHub and run the **Build native plugins**
Action (Actions tab > *Build native plugins* > Run workflow). It builds the macOS universal bundle and
Windows x64/x86 DLLs and commits them into `Plugins/`.

Manual build:
- **macOS**: `bash Native~/macOS/build_macos.sh` (needs Xcode command line tools)
- **Windows**: run `Native~\Windows\build_windows.bat` (Visual Studio C++ workload + CMake)

Until these are built, the Editor uses the fallback and desktop players return `NotSupported`.
Android and iOS work out of the box.

## Notes
- macOS: the bundle is ad-hoc signed. If you notarize your app, Unity/Xcode re-signs plugins with your identity.
- Android: if you enable minification, keep `com.opennativeshare.**`.
- Windows: `DataPackage` file sharing needs Windows 10 1607+. Some target apps ignore text when a file is attached; that is OS/app behaviour.

## Author
Primus - https://github.com/Abhiwan-Tech-Solutions

## License
MIT
