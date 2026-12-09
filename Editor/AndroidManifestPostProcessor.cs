#if UNITY_ANDROID
using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace OpenNativeShare.Editor
{
    /// <summary>
    /// Adds the content provider (needed to share files on Android 7+) to the generated
    /// Gradle project. Fully automatic - no manual manifest editing needed.
    /// </summary>
    public sealed class AndroidManifestPostProcessor : IPostGenerateGradleAndroidProject
    {
        private const string AndroidNs = "http://schemas.android.com/apk/res/android";
        private const string ProviderClass = "com.opennativeshare.OpenNativeShareProvider";

        public int callbackOrder { get { return 100; } }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src/main/AndroidManifest.xml");
            if (!File.Exists(manifestPath)) manifestPath = Path.Combine(path, "AndroidManifest.xml");
            if (!File.Exists(manifestPath))
            {
                UnityEngine.Debug.LogWarning("[OpenNativeShare] AndroidManifest.xml not found in " + path);
                return;
            }

            XmlDocument doc = new XmlDocument();
            doc.Load(manifestPath);
            XmlNode app = doc.SelectSingleNode("/manifest/application");
            if (app == null) return;

            foreach (XmlNode n in app.ChildNodes)
            {
                XmlAttribute a = n.Attributes != null ? n.Attributes["name", AndroidNs] : null;
                if (n.Name == "provider" && a != null && a.Value == ProviderClass) return; // already added
            }

            XmlElement p = doc.CreateElement("provider");
            p.SetAttribute("name", AndroidNs, ProviderClass);
            p.SetAttribute("authorities", AndroidNs, "${applicationId}.opennativeshare.provider");
            p.SetAttribute("exported", AndroidNs, "false");
            p.SetAttribute("grantUriPermissions", AndroidNs, "true");
            app.AppendChild(p);
            doc.Save(manifestPath);
        }
    }
}
#endif
