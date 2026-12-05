#if UNITY_EDITOR
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

/// <summary>
/// iOS launch screen = the splash's night navy, never white (12-05, user: "sometimes a white screen before the splash").
///
/// Unity's generated LaunchScreen-*.storyboard can carry a WHITE root view under a stretched 1x1 colour image (the 3.20
/// export had exactly that: white view + a dark-grey pixel). iOS sometimes draws the launch screen before that image is
/// decoded - a cold start under memory pressure - and the white shows until the first Unity frame. After every iOS export
/// this pass paints every launch storyboard's colours and every 1x1 launch image the splash's background (BossSplash
/// .background, #060A18), so the launch screen, the gap before the first frame and the splash's first frame are one colour.
/// Nothing else in the export changes.
/// </summary>
public static class IosLaunchScreenPostBuild
{
    // BossSplash.background (Hex 0x060A18) - keep in step with ProjectSettings iOS launch screen background
    static readonly Color32 Navy = new Color32(0x06, 0x0A, 0x18, 255);

    [PostProcessBuild(901)]
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS || !Directory.Exists(path)) return;
        int boards = 0, images = 0;
        string color = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "<color key=\"backgroundColor\" red=\"{0:0.######}\" green=\"{1:0.######}\" blue=\"{2:0.######}\" alpha=\"1\" colorSpace=\"custom\" customColorSpace=\"sRGB\"/>",
            Navy.r / 255f, Navy.g / 255f, Navy.b / 255f);
        var colorTag = new Regex("<color key=\"backgroundColor\"[^>]*/>");

        foreach (string f in Directory.GetFiles(path, "LaunchScreen*.storyboard", SearchOption.TopDirectoryOnly))
        {
            string text = File.ReadAllText(f);
            string fixedText = colorTag.Replace(text, color);
            if (fixedText == text && !text.Contains("backgroundColor"))
            {
                // no colour on the root view at all: give it one (the view's default is white)
                fixedText = text.Replace("<autoresizingMask key=\"autoresizingMask\" widthSizable=\"YES\" heightSizable=\"YES\"/>",
                                         "<autoresizingMask key=\"autoresizingMask\" widthSizable=\"YES\" heightSizable=\"YES\"/>\n                        " + color);
            }
            if (fixedText != text) { File.WriteAllText(f, fixedText); boards++; }
        }

        // the 1x1 "colour" images Unity generates for the launch screen: the same navy (a real picture is left alone)
        foreach (string f in Directory.GetFiles(path, "LaunchScreen*.png", SearchOption.TopDirectoryOnly))
        {
            var tex = new Texture2D(2, 2);
            bool ok = tex.LoadImage(File.ReadAllBytes(f));
            bool solid = ok && tex.width <= 4 && tex.height <= 4;
            Object.DestroyImmediate(tex);
            if (!solid) continue;
            var px = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            px.SetPixel(0, 0, Navy);
            px.Apply();
            File.WriteAllBytes(f, px.EncodeToPNG());
            Object.DestroyImmediate(px);
            images++;
        }
        Debug.Log($"[IosLaunchScreen] launch screen painted splash navy #060A18: {boards} storyboard(s), {images} colour image(s)");
    }

    /// <summary>Test: runs the pass on an existing Xcode export folder (e.g. Builds/iOS_Xcode_3_20 copy).</summary>
    public static void Apply(string xcodeFolder) => OnPostProcessBuild(BuildTarget.iOS, xcodeFolder);
}
#endif
