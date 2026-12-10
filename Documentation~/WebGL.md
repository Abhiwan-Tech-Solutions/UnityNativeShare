# WebGL guide

## How sharing works on WebGL
```
NativeShare.Share()            (C#)
  -> WebGLShareBackend          Runtime/Backends/WebGLShareBackend.cs   [DllImport("__Internal")]
  -> OpenNativeShare.jslib      Plugins/WebGL/OpenNativeShare.jslib     (JavaScript)
  -> navigator.share()          Web Share API   (or the fallback dialog / your custom handler)
  -> SendMessage("NativeShareCallbackReceiver", "OnNativeResult", "1|target")
  -> your ShareCallback(result, target)
```
Files are read in C# (`File.ReadAllBytes`, from Unity's virtual file system), copied into the browser as `File`
objects, and passed to `navigator.share({ files })`. Keep files small (every byte is copied through browser memory).

### Browser requirements
- **HTTPS** (or `http://localhost`). Web Share and the clipboard API do not exist on plain http.
- Must be triggered by a **user gesture** (tap/click). Unity handles input one frame later; the plugin copes by
  showing its fallback dialog if the browser rejects the call (a click on that dialog is a fresh gesture).
- Supported by most mobile browsers, Safari (macOS/iOS), Edge/Chrome on Windows and ChromeOS. Not by Firefox desktop ->
  the fallback dialog (Copy, WhatsApp, Telegram, X, Facebook, Email, file download) is shown automatically.
- File types accepted by `navigator.share` are limited by the browser (images, video, audio, text, PDF...).
  Unsupported ones fall back to the dialog with download buttons.
- **Embedded in an iframe** (itch.io, some portals): add `allow="web-share; clipboard-write"` to the iframe,
  otherwise the browser blocks the API and the fallback dialog is used.

### Results on WebGL
| Situation | Callback |
|---|---|
| Device share sheet completed | `Shared`, target empty |
| User closed the sheet | `NotShared` |
| Fallback dialog action | `Shared` + `whatsapp` / `telegram` / `x` / `facebook` / `email` / `clipboard` / `download` |
| Fallback dialog cancelled | `NotShared` |

## Using your own HTML page (custom template)
1. Package Manager > Open Native Share > Samples > import **WebGL Template**.
2. Move the folder `OpenNativeShare` (contains `index.html`) from `Assets/Samples/...` to `Assets/WebGLTemplates/`.
3. `Project Settings > Player > WebGL > Resolution and Presentation > WebGL Template > OpenNativeShare`.
4. Edit `index.html` freely. The important part is `window.OpenNativeShareCustomHandler`:

```js
window.OpenNativeShareCustomHandler = function (payload, done) {
  // payload = { title, text, url, files: [File, ...] }
  // show your own UI here, then report the outcome:
  done(1, "whatsapp");   // 1 = shared, 2 = cancelled; 2nd argument = any target name you like
};
```
If this function exists, the plugin calls it **instead of** `navigator.share` and its built-in dialog. If it does not
exist, the built-in behaviour is used - so the template is optional.

The template uses Unity's standard variables (`{{{ PRODUCT_NAME }}}`, `{{{ LOADER_FILENAME }}}`...) and works with
Unity 2020.3+. If you use a Brotli/Gzip build, your web server must send the right `Content-Encoding` headers.

## How to call a .jslib from your own plugin
A `.jslib` is JavaScript that is merged into the WebGL build. C# calls it through `[DllImport("__Internal")]`.

**1. `Assets/Plugins/WebGL/MyPlugin.jslib`** (write **ES5**: `var`, `function` - no `let`, arrow functions or template strings,
old Unity versions cannot parse them):
```js
var MyPlugin = {
  // number in -> number out
  MyPlugin_Add: function (a, b) { return a + b; },

  // string in (UTF-8 pointer -> JS string)
  MyPlugin_Log: function (msgPtr) { console.log(UTF8ToString(msgPtr)); },

  // string out (must allocate in the WASM heap)
  MyPlugin_GetUserAgent: function () {
    var s = navigator.userAgent;
    var size = lengthBytesUTF8(s) + 1;
    var ptr = _malloc(size);
    stringToUTF8(s, ptr, size);
    return ptr;                      // C# marshals it to a string
  },

  // bytes in (pointer + length)
  MyPlugin_Upload: function (dataPtr, length) {
    var bytes = HEAPU8.slice(dataPtr, dataPtr + length);   // slice() = copy
    /* fetch(...) / new Blob([bytes]) ... */
  },

  // call back into Unity (async results): GameObject name, method name, ONE string argument
  MyPlugin_FetchAsync: function (urlPtr) {
    var url = UTF8ToString(urlPtr);
    fetch(url).then(function (r) { return r.text(); }).then(function (t) {
      SendMessage("MyReceiver", "OnFetched", t);
    });
  }
};
mergeInto(LibraryManager.library, MyPlugin);
```

**2. C# side**
```csharp
using System.Runtime.InteropServices;
using UnityEngine;

public class MyPluginBridge : MonoBehaviour   // GameObject must be named "MyReceiver" (see SendMessage above)
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int MyPlugin_Add(int a, int b);
    [DllImport("__Internal")] private static extern void MyPlugin_Log(string msg);
    [DllImport("__Internal")] private static extern string MyPlugin_GetUserAgent();
    [DllImport("__Internal")] private static extern void MyPlugin_FetchAsync(string url);
#endif

    private void Start()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        Debug.Log(MyPlugin_Add(2, 3));
        MyPlugin_Log("hello from Unity");
        MyPlugin_FetchAsync("https://example.com/");
#endif
    }

    public void OnFetched(string body) { Debug.Log("Got " + body.Length + " chars"); }   // called by SendMessage
}
```

**Rules and pitfalls**
- Function names in the `.jslib` and in `DllImport` must match exactly (case-sensitive, no namespace).
- Always wrap calls in `#if UNITY_WEBGL && !UNITY_EDITOR`; in the Editor the functions do not exist.
- The `.jslib` must be inside a `Plugins` folder (or a package plugin with WebGL enabled in the Inspector).
- `SendMessage` can pass only one string/number argument; send JSON for structured data and parse it in C#.
- Strings from JS to C# must be allocated with `_malloc` (see above); numbers and bools are passed directly.
- Browser APIs that need permission (share, clipboard, fullscreen, audio) must be called from a user gesture.
- Debug in the browser console (F12). A Unity build error mentioning `acorn`/`Unexpected token` = ES6 syntax in the `.jslib`.
- If you need helper functions shared by several exports, define them in a `$MyHelpers: { ... }` entry and add
  `MyFunc__deps: ['$MyHelpers']` - see `Plugins/WebGL/OpenNativeShare.jslib` for a working example.
