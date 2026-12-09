#if UNITY_ANDROID
using UnityEngine;

namespace OpenNativeShare
{
    internal sealed class AndroidShareBackend : IShareBackend
    {
        public bool IsSupported { get { return true; } }

        public bool Share(ShareRequest r)
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaClass helper = new AndroidJavaClass("com.opennativeshare.OpenNativeShareHelper"))
            {
                return helper.CallStatic<bool>("share", activity, r.Title ?? "", r.Subject ?? "", r.Text ?? "", r.FilesJoined);
            }
        }
    }
}
#endif
