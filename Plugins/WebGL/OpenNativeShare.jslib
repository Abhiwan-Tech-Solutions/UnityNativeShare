// Open Native Share - WebGL bridge. Keep this file ES5 (no arrow functions / let / template strings):
// older Unity versions fail to parse ES6 inside .jslib files.
var OpenNativeShareWebGL = {

  $ONS: {
    files: [],

    // Sends "code|target" to the C# receiver (see NativeShareCallbackReceiver.OnNativeResult).
    send: function (code, target) {
      var msg = code + '|' + (target || '');
      try {
        if (typeof SendMessage === 'function') SendMessage('NativeShareCallbackReceiver', 'OnNativeResult', msg);
        else if (Module.SendMessage) Module.SendMessage('NativeShareCallbackReceiver', 'OnNativeResult', msg);
        else if (window.unityInstance && window.unityInstance.SendMessage) window.unityInstance.SendMessage('NativeShareCallbackReceiver', 'OnNativeResult', msg);
        else console.warn('[OpenNativeShare] SendMessage not available');
      } catch (e) { console.warn('[OpenNativeShare] ' + e); }
    },

    el: function (tag, css, txt) {
      var e = document.createElement(tag);
      if (css) e.style.cssText = css;
      if (txt) e.textContent = txt;
      return e;
    },

    data: function (p) {
      var d = {};
      if (p.title) d.title = p.title;
      if (p.text) d.text = p.text;
      if (p.url) d.url = p.url;
      if (p.files && p.files.length) d.files = p.files;
      return d;
    },

    copy: function (text, done) {
      function legacy() {
        try {
          var ta = document.createElement('textarea');
          ta.value = text; ta.style.position = 'fixed'; ta.style.opacity = '0';
          document.body.appendChild(ta); ta.focus(); ta.select();
          var ok = document.execCommand('copy');
          document.body.removeChild(ta);
          done(ok);
        } catch (e) { done(false); }
      }
      if (navigator.clipboard && window.isSecureContext) {
        navigator.clipboard.writeText(text).then(function () { done(true); }, legacy);
      } else legacy();
    },

    share: function (p) {
      // A page can take over completely: window.OpenNativeShareCustomHandler(payload, done)
      if (typeof window.OpenNativeShareCustomHandler === 'function') {
        window.OpenNativeShareCustomHandler(p, function (code, target) { ONS.send(code, target); });
        return;
      }
      var d = ONS.data(p);
      var canNative = false;
      try { canNative = !!navigator.share && (!navigator.canShare || navigator.canShare(d)); } catch (e) { canNative = false; }
      if (canNative) {
        navigator.share(d).then(
          function () { ONS.send(1, ''); },
          function (err) {
            if (err && err.name === 'AbortError') ONS.send(2, '');
            else ONS.dialog(p); // e.g. NotAllowedError: gesture expired / blocked in iframe
          });
      } else {
        ONS.dialog(p);
      }
    },

    // Built-in fallback dialog (browsers without the Web Share API, e.g. Firefox desktop).
    dialog: function (p) {
      var old = document.getElementById('ons-overlay');
      if (old && old.parentNode) old.parentNode.removeChild(old);
      var finished = false;
      var ov = ONS.el('div', 'position:fixed;left:0;top:0;right:0;bottom:0;background:rgba(0,0,0,.55);z-index:2147483647;display:flex;align-items:center;justify-content:center;font-family:Arial,sans-serif;');
      ov.id = 'ons-overlay';
      function finish(code, target) {
        if (finished) return;
        finished = true;
        if (ov.parentNode) ov.parentNode.removeChild(ov);
        ONS.send(code, target);
      }
      var box = ONS.el('div', 'background:#fff;color:#111;border-radius:12px;padding:16px;width:340px;max-width:92vw;max-height:84vh;overflow:auto;box-shadow:0 10px 40px rgba(0,0,0,.4);');
      box.appendChild(ONS.el('div', 'font-weight:bold;font-size:18px;margin-bottom:8px;', p.title || 'Share'));
      var full = [p.text, p.url].filter(function (s) { return !!s; }).join('\n');
      if (full) box.appendChild(ONS.el('div', 'font-size:13px;color:#555;margin-bottom:12px;white-space:pre-wrap;word-break:break-word;max-height:80px;overflow:hidden;', full));

      function btn(label, fn, grey) {
        var b = ONS.el('button', 'display:block;width:100%;margin:6px 0;padding:11px;border:0;border-radius:8px;color:#fff;font-size:15px;cursor:pointer;background:' + (grey ? '#888' : '#2d6cdf') + ';', label);
        b.onclick = fn;
        box.appendChild(b);
        return b;
      }
      function link(label, href, name, sameTab) {
        btn(label, function () {
          if (sameTab) window.location.href = href; else window.open(href, '_blank', 'noopener');
          finish(1, name);
        });
      }
      function enc(s) { return encodeURIComponent(s || ''); }

      // Real click = fresh user gesture, so navigator.share often works here even if it failed before.
      if (navigator.share) btn('Share via device...', function () {
        navigator.share(ONS.data(p)).then(function () { finish(1, ''); }, function () { /* keep dialog open */ });
      });
      if (full) {
        btn('Copy', function () { ONS.copy(full, function () { finish(1, 'clipboard'); }); });
        link('WhatsApp', 'https://wa.me/?text=' + enc(full), 'whatsapp');
        link('Telegram', 'https://t.me/share/url?url=' + enc(p.url || ' ') + '&text=' + enc(p.text), 'telegram');
        link('X (Twitter)', 'https://twitter.com/intent/tweet?text=' + enc(p.text) + '&url=' + enc(p.url), 'x');
        if (p.url) link('Facebook', 'https://www.facebook.com/sharer/sharer.php?u=' + enc(p.url), 'facebook');
        link('Email', 'mailto:?subject=' + enc(p.title) + '&body=' + enc(full), 'email', true);
      }
      for (var i = 0; i < (p.files || []).length; i++) {
        (function (f) {
          btn('Download ' + f.name, function () {
            var a = document.createElement('a');
            a.href = URL.createObjectURL(f); a.download = f.name;
            document.body.appendChild(a); a.click(); document.body.removeChild(a);
            finish(1, 'download');
          });
        })(p.files[i]);
      }
      btn('Cancel', function () { finish(2, ''); }, true);
      ov.onclick = function (e) { if (e.target === ov) finish(2, ''); };
      ov.appendChild(box);
      document.body.appendChild(ov);
    }
  },

  OpenNativeShare_WebGL_Reset__deps: ['$ONS'],
  OpenNativeShare_WebGL_Reset: function () {
    ONS.files = [];
  },

  OpenNativeShare_WebGL_AddFile__deps: ['$ONS'],
  OpenNativeShare_WebGL_AddFile: function (namePtr, mimePtr, dataPtr, length) {
    var bytes = HEAPU8.slice(dataPtr, dataPtr + length); // slice() copies out of the WASM heap
    ONS.files.push(new File([bytes], UTF8ToString(namePtr), { type: UTF8ToString(mimePtr) }));
  },

  OpenNativeShare_WebGL_Share__deps: ['$ONS'],
  OpenNativeShare_WebGL_Share: function (titlePtr, textPtr, urlPtr) {
    ONS.share({
      title: UTF8ToString(titlePtr),
      text: UTF8ToString(textPtr),
      url: UTF8ToString(urlPtr),
      files: ONS.files
    });
  },

  OpenNativeShare_WebGL_Copy__deps: ['$ONS'],
  OpenNativeShare_WebGL_Copy: function (textPtr) {
    ONS.copy(UTF8ToString(textPtr), function () {});
  }
};

mergeInto(LibraryManager.library, OpenNativeShareWebGL);
