using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Boss Splash > Versions: swap the splash between the classic one (backed up 12-05, before the cute pass) and
/// the cute one. Each swap first copies what is live now into SceneBackups/BossSplash_&lt;Classic|Cute&gt;_live, so
/// nothing is lost either way. Swapped: the scene, BossSplash.cs, BossSplashBuilder.cs and the four shaders (with their
/// .meta files, so every GUID - the build list's scene entry too - stays the same). This file and
/// IosLaunchScreenPostBuild.cs are not part of either version and stay as they are. Needs no Play mode; Unity recompiles.
/// </summary>
public static class BossSplashVersions
{
    const string Live = "Assets/BossSplash";
    const string Classic = "SceneBackups/BossSplash_Classic_2026-12-05/BossSplash";
    const string CuteSaved = "SceneBackups/BossSplash_Cute_live/BossSplash";
    const string ClassicSaved = "SceneBackups/BossSplash_Classic_live/BossSplash";

    static readonly string[] Files =
    {
        "BossSplash.unity",
        "Scripts/BossSplash.cs",
        "Editor/BossSplashBuilder.cs",
        "Shaders/SplashBlock.shader",
        "Shaders/SplashGlow.shader",
        "Shaders/SplashGround.shader",
        "Shaders/SplashIris.shader",
    };

    static string Root => Path.GetDirectoryName(Application.dataPath);
    static string P(string rel) => Path.Combine(Root, rel);

    /// <summary>True when the live splash is the cute one (it has the heart iris).</summary>
    static bool LiveIsCute => File.ReadAllText(P(Live + "/Scripts/BossSplash.cs")).Contains("heartIris");

    [MenuItem("Tools/Boss Splash/Versions/Use Classic Splash (12-05 backup)")]
    static void UseClassic()
    {
        if (!LiveIsCute) { Debug.Log("[BossSplash] the classic splash is already live"); return; }
        string from = Directory.Exists(P(ClassicSaved)) ? ClassicSaved : Classic;
        Swap(from, CuteSaved, "classic");
    }

    [MenuItem("Tools/Boss Splash/Versions/Use Cute Splash")]
    static void UseCute()
    {
        if (LiveIsCute) { Debug.Log("[BossSplash] the cute splash is already live"); return; }
        if (!Directory.Exists(P(CuteSaved))) { Debug.LogWarning("[BossSplash] no saved cute splash at " + CuteSaved); return; }
        Swap(CuteSaved, ClassicSaved, "cute");
    }

    static void Swap(string from, string saveLiveTo, string name)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[BossSplash] stop Play mode first"); return; }
        foreach (string f in Files)
            if (!File.Exists(P(from + "/" + f))) { Debug.LogWarning("[BossSplash] missing " + from + "/" + f + " - nothing changed"); return; }
        if (!EditorUtility.DisplayDialog("Boss Splash", "Make the " + name + " splash live?\n\nThe splash that is live now is saved to "
                                         + saveLiveTo + " first.", "Swap", "Cancel")) return;
        foreach (string f in Files)
        {
            foreach (string ext in new[] { "", ".meta" })
            {
                string src = P(Live + "/" + f + ext), dst = P(saveLiveTo + "/" + f + ext);
                if (!File.Exists(src)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(src, dst, true);
            }
        }
        foreach (string f in Files)
        {
            foreach (string ext in new[] { "", ".meta" })
            {
                string src = P(from + "/" + f + ext), dst = P(Live + "/" + f + ext);
                if (File.Exists(src)) File.Copy(src, dst, true);
            }
        }
        AssetDatabase.Refresh();
        Debug.Log("[BossSplash] the " + name + " splash is live (from " + from + "); the previous one is in " + saveLiveTo);
    }
}
