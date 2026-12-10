using System.IO;
using OpenNativeShare;
using UnityEngine;

/// <summary>
/// Drop this on any GameObject in an empty scene and press Play (or build).
/// Uses IMGUI so no UI setup is needed.
/// </summary>
public class OpenNativeShareDemo : MonoBehaviour
{
    private string status = "Ready";

    private void OnGUI()
    {
        float scale = Mathf.Max(1f, Screen.dpi / 120f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale;

        GUILayout.BeginArea(new Rect(20, 20, w - 40, Screen.height / scale - 40));
        GUILayout.Label("Open Native Share  |  supported: " + NativeShare.IsSupported);
        GUILayout.Label("Last result: " + status);

        if (GUILayout.Button("Share text", GUILayout.Height(50)))
            new NativeShare().SetTitle("Demo").SetText("Hello from Unity!").SetCallback(OnDone).Share();

        if (GUILayout.Button("Share image", GUILayout.Height(50)))
        {
            Texture2D tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                    tex.SetPixel(x, y, new Color(x / 255f, y / 255f, 0.5f));
            tex.Apply();
            new NativeShare().SetText("Generated image").AddImage(tex, "demo.png").SetCallback(OnDone).Share();
            Destroy(tex);
        }

        if (GUILayout.Button("Share file (.txt)", GUILayout.Height(50)))
        {
            string path = Path.Combine(Application.temporaryCachePath, "demo.txt");
            File.WriteAllText(path, "Shared file from Unity");
            new NativeShare().AddFile(path).SetCallback(OnDone).Share();
        }

        if (GUILayout.Button("Share screenshot", GUILayout.Height(50)))
            NativeShare.ShareScreenshot("My screenshot", "Demo", OnDone);

        if (GUILayout.Button("Copy text to clipboard", GUILayout.Height(50)))
        {
            NativeShare.CopyToClipboard("Hello from Unity!");
            status = "Copied to clipboard";
        }

        GUILayout.EndArea();
    }

    private void OnDone(ShareResult result, string target)
    {
        status = result + (string.IsNullOrEmpty(target) ? "" : " via " + target);
        Debug.Log("Share result: " + status);
    }
}
