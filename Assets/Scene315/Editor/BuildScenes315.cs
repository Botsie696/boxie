#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The build's scene list for a 3.15 build: only the scenes the game opens - the BOSS GAMES splash (scene 0, a cold start
/// only: BossSplash), JourneyMenu (the menu it opens onto), 3.15 (the game:
/// GameLaunchRequest.PlayScene picks it whenever it is in the list). The 3.13 tutorial scene is out since 2026-12-05 (app size,
/// GO_LIVE_CHECKLIST 8A): with 3.15 in the build the game never opens it - new players, the menu "?" and HOW TO PLAY all
/// run the lessons in 3.15 level 1 (GameLaunchRequest.LoadGame, Tut313Replay.Open); its Tut313 shaders ship from
/// Tutorial313/Resources. The scene file is kept. The other
/// scenes in the normal list (old prop camera looks, MainUi, 3.12) are never opened by the game but shipped everything they
/// reference - about 540 MB (Optimization_Notes_3.12.txt, S1). Nothing is deleted or changed in any scene or asset.
///
/// Undo: Tools > Build Scenes > Restore Saved List puts back the list as it was before the first switch (saved to
/// BuildScenes_saved_before_3_15.txt in the project folder; a raw copy of the settings file is in
/// EditorBuildSettings_before_3_15_build.asset.bak). With 3.15 out of the list the menu launches 3.12 again.
/// </summary>
public static class BuildScenes315
{
    public const string SavedFile = "BuildScenes_saved_before_3_15.txt";
    public static readonly string[] Set315 =
    {
        "Assets/BossSplash/BossSplash.unity",
        "Assets/JourneyMenu/JourneyMenu.unity",
        "Assets/MainScene prop camera 3.15.unity",
    };

    /// <summary>2026-12-08: the 3.16 build (the mobile performance copy of 3.15) - the same list with 3.16 as the game.
    /// GameLaunchRequest.PlayScene picks 3.16 whenever it is in the list.</summary>
    public static readonly string[] Set316 =
    {
        "Assets/BossSplash/BossSplash.unity",
        "Assets/JourneyMenu/JourneyMenu.unity",
        // 2026-12-12: the side quests' loading screen (CurveLoader) - loaded additively under the menu, tiny
        "Assets/CurveQuestMenu/Loading/CurveLoading.unity",
        "Assets/MainScene prop camera 3.16.unity",
        // 2026-12-12: the six side quests (curve scenes, CurveQuest.Quests) - opened from their islands on the map. Small:
        // their own materials / shaders / scene (~1.3 MB); music + sounds come from the GameAudioBank the game already ships
        "Assets/CurveLevel/CurveScene.unity",
        "Assets/CurveLevel/CurveBricks.unity",
        "Assets/CurveLevel/CurveDonut.unity",
        "Assets/CurveLevel/CurveNoel.unity",
        "Assets/CurveLevel/CurveBlocks.unity",
        "Assets/CurveLevel/CurvePaper.unity",
    };

    [MenuItem("Tools/Build Scenes/Use 3.16 Set (Splash + Journey Menu + 3.16 + side quests)")]
    static void Use316Menu() => Debug.Log("[BuildScenes315] " + Use316());

    [MenuItem("Tools/Build Scenes/Use 3.15 Set (Splash + Journey Menu + 3.15)")]
    static void Use315Menu() => Debug.Log("[BuildScenes315] " + Use315());

    [MenuItem("Tools/Build Scenes/Restore Saved List")]
    static void RestoreMenu() => Debug.Log("[BuildScenes315] " + Restore());

    public static string Use315() => UseSet(Set315, "3.15");
    public static string Use316() => UseSet(Set316, "3.16");

    static string UseSet(string[] set, string label)
    {
        foreach (string p in set) if (!File.Exists(p)) return "NOT switched: missing " + p;
        EditorBuildSettingsScene[] now = EditorBuildSettings.scenes;
        if (now.Length == set.Length && now.Select(s => s.path).SequenceEqual(set) && now.All(s => s.enabled))
            return "already the " + label + " set";
        // Keep the FIRST list (the normal one): a second switch never overwrites it.
        if (!File.Exists(SavedFile)) File.WriteAllLines(SavedFile, now.Select(s => (s.enabled ? "1 " : "0 ") + s.path));
        EditorBuildSettings.scenes = set.Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
        AssetDatabase.SaveAssets();
        return "build scenes = " + string.Join(" | ", set) + "; the list before is in " + SavedFile;
    }

    public static string Restore()
    {
        if (!File.Exists(SavedFile)) return "nothing to restore (" + SavedFile + " not found)";
        EditorBuildSettingsScene[] list = File.ReadAllLines(SavedFile)
            .Where(l => l.Length > 2)
            .Select(l => new EditorBuildSettingsScene(l.Substring(2), l[0] == '1'))
            .ToArray();
        EditorBuildSettings.scenes = list;
        AssetDatabase.SaveAssets();
        return "restored " + list.Length + " build scenes from " + SavedFile;
    }
}
#endif
