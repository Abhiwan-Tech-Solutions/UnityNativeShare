using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace OpenNativeShare
{
    /// <summary>
    /// Hidden helper that receives native results (UnitySendMessage on Android/iOS,
    /// function-pointer callbacks on desktop) and invokes the user callback on the main thread.
    /// Created automatically - never add it yourself.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class NativeShareCallbackReceiver : MonoBehaviour
    {
        // The Java / Objective-C code sends messages to this exact GameObject name and method.
        internal const string ObjectName = "NativeShareCallbackReceiver";

        private static NativeShareCallbackReceiver instance;
        private static ShareCallback pending;
        private static readonly Queue<KeyValuePair<ShareResult, string>> queue = new Queue<KeyValuePair<ShareResult, string>>();
        private static readonly object gate = new object();

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void EditorInit()
        {
            UnityEditor.EditorApplication.update -= Flush;
            UnityEditor.EditorApplication.update += Flush;
        }
#endif

        internal static void EnsureExists()
        {
            if (instance != null || !Application.isPlaying) return;
            GameObject go = new GameObject(ObjectName);
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<NativeShareCallbackReceiver>();
        }

        internal static void SetPending(ShareCallback callback)
        {
            lock (gate) { pending = callback; }
        }

        /// <summary>Thread-safe. Result is delivered on the main thread.</summary>
        internal static void Enqueue(ShareResult result, string target)
        {
            lock (gate) { queue.Enqueue(new KeyValuePair<ShareResult, string>(result, target ?? string.Empty)); }
        }

        internal static bool StartRoutine(IEnumerator routine)
        {
            EnsureExists();
            if (instance == null) return false;
            instance.StartCoroutine(routine);
            return true;
        }

        private void Update() { Flush(); }

        /// <summary>Called by UnitySendMessage (Android / iOS). Format: "code|target".</summary>
        public void OnNativeResult(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            int bar = message.IndexOf('|');
            string codeStr = bar >= 0 ? message.Substring(0, bar) : message;
            string target = bar >= 0 ? message.Substring(bar + 1) : string.Empty;
            int code;
            int.TryParse(codeStr, out code);
            Enqueue(FromCode(code), target);
        }

        internal static ShareResult FromCode(int code)
        {
            switch (code)
            {
                case 1: return ShareResult.Shared;
                case 2: return ShareResult.NotShared;
                case 4: return ShareResult.Failed;
                default: return ShareResult.Unknown;
            }
        }

        private static void Flush()
        {
            while (true)
            {
                ShareResult result; string target; ShareCallback cb;
                lock (gate)
                {
                    if (queue.Count == 0) return;
                    KeyValuePair<ShareResult, string> item = queue.Dequeue();
                    result = item.Key; target = item.Value;
                    cb = pending; pending = null;
                }
                if (cb == null) continue;
                try { cb(result, target); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
