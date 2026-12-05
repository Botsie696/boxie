using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Journey Menu.
///   Build Scene   makes Assets/JourneyMenu/JourneyMenu.unity from MainUi (camera, sun, post volume, diorama rig, shop - MainUi
///                 itself is only read) and turns its MainMenuController into a JourneyMenuController (same serialized values:
///                 checkpoint set, rig, fonts, colours), assigns the fog shader and adds the scene to the build list (at the end,
///                 so no scene index moves). Re-runnable. 3.12 still returns to MainUi (GameLaunchRequest.MenuScene).
///   Play Map      opens the scene and enters Play.
/// </summary>
public static class JourneyMenuTools
{
    public const string ScenePath = "Assets/JourneyMenu/JourneyMenu.unity";
    const string SourceScene = "Assets/MainUi.unity";
    const string FogShaderPath = "Assets/JourneyMenu/Shaders/JourneyFog.shader";

    [MenuItem("Tools/Journey Menu/Build Scene")]
    public static void BuildScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[Journey] stop Play first."); return; }
        Scene active = SceneManager.GetActiveScene();
        if (active.isDirty && active.path != ScenePath) { Debug.LogError("[Journey] save or discard " + active.path + " first."); return; }
        if (!File.Exists(ScenePath) && !AssetDatabase.CopyAsset(SourceScene, ScenePath)) { Debug.LogError("[Journey] could not copy " + SourceScene); return; }

        Scene s = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        MainMenuController menu = null;
        foreach (GameObject root in s.GetRootGameObjects())
        {
            menu = root.GetComponentInChildren<MainMenuController>(true);
            if (menu != null) break;
        }
        if (menu == null) { Debug.LogError("[Journey] no MainMenuController in " + ScenePath); return; }

        if (!(menu is JourneyMenuController))
        {
            MonoScript script = null;
            foreach (string guid in AssetDatabase.FindAssets("JourneyMenuController t:MonoScript"))
            {
                var ms = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
                if (ms != null && ms.GetClass() == typeof(JourneyMenuController)) { script = ms; break; }
            }
            if (script == null) { Debug.LogError("[Journey] JourneyMenuController script not found (compiled?)"); return; }
            GameObject host = menu.gameObject;
            var so = new SerializedObject(menu);
            so.FindProperty("m_Script").objectReferenceValue = script;   // same serialized fields: the subclass keeps them
            so.ApplyModifiedPropertiesWithoutUndo();
            menu = host.GetComponent<MainMenuController>();
        }

        var j = menu as JourneyMenuController;
        if (j == null) { Debug.LogError("[Journey] the controller swap did not take."); return; }
        j.fogShader = AssetDatabase.LoadAssetAtPath<Shader>(FogShaderPath);
        j.gameObject.name = "JourneyMenu";
        EditorUtility.SetDirty(j);
        EditorSceneManager.MarkSceneDirty(s);
        EditorSceneManager.SaveScene(s);

        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!list.Exists(x => x.path == ScenePath))
        {
            list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
        Debug.Log("[Journey] built " + ScenePath + " (fog shader " + (j.fogShader != null ? "ok" : "MISSING") + ", " +
                  (j.checkpoints != null ? j.checkpoints.Count + " levels" : "no checkpoint set") + ").");
    }

    [MenuItem("Tools/Journey Menu/Play Map")]
    public static void PlayMap()
    {
        if (EditorApplication.isPlaying) return;
        if (!File.Exists(ScenePath)) BuildScene();
        if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
    }
}

/// <summary>
/// Play-mode test helpers for the journey map (used through the editor's code runner; no reflection). Pretend() switches to a
/// throwaway save file and journey keys, so the player's real progress is never touched; EndPretend() switches back.
/// Shots go to &lt;project&gt;/Temp/JourneyShots at an iPhone size with its notch and home bar.
/// </summary>
public static class JourneyMenuTest
{
    public const string TestSave = "journey_test.json";
    const string SetPath = "Assets/ChicagoCheckpoint/CheckpointSet_3_15.asset";   // = the journey menu's set

    public static string ShotDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/JourneyShots"));

    /// <summary>Progress `progress` (0..1) into level `highest`; the map last showed level `seenHighest` at `seenProgress`.</summary>
    public static void Pretend(int highest, float progress, int seenHighest, float seenProgress, int coins = 24500, int gems = 37)
    {
        if (!Application.isPlaying) { Debug.LogError("[JourneyTest] enter Play first."); return; }
        SaveSystem.UseFile(TestSave);
        JourneyProgress.Prefix = "JourneyTest.";
        SaveData d = SaveSystem.Data;
        d.highestCheckpointUnlocked = Mathf.Max(1, highest);
        d.newlyUnlockedCheckpoint = 0;
        d.coins = coins;
        d.diamonds = gems;
        SaveSystem.MarkDirty();
        SaveSystem.Flush();
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(SetPath);
        JourneyProgress.SetFurthest(Leg(set, highest, progress));
        JourneyProgress.SeenHighest = seenHighest;
        JourneyProgress.SeenFurthest = seenHighest > 0 ? Leg(set, seenHighest, seenProgress) : 0;
        EditorSceneManager.LoadSceneInPlayMode(JourneyMenuTools.ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
    }

    public static void EndPretend()
    {
        SaveSystem.UseFile(null);
        JourneyProgress.Prefix = "Journey.";
    }

    static int Leg(CheckpointSet set, int level, float p)
    {
        if (set == null) return 0;
        int a = set.NominalLeg(level), b = set.NominalLeg(level + 1);
        return a + Mathf.RoundToInt((b - a) * Mathf.Clamp01(p));
    }

    public static JourneyMenuController Menu => Object.FindFirstObjectByType<JourneyMenuController>();

    /// <summary>Screenshots at these real-time offsets from now (prefix_0.png, prefix_1.png, ...): for animations.</summary>
    public static void Series(string prefix, params float[] seconds)
    {
        double start = EditorApplication.timeSinceStartup;
        int next = 0;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            if (!Application.isPlaying || next >= seconds.Length) { EditorApplication.update -= tick; return; }
            if (EditorApplication.timeSinceStartup - start < seconds[next]) return;
            Shot(prefix + "_" + next);
            next++;
        };
        EditorApplication.update += tick;
    }

    /// <summary>A phone-sized screenshot of the running map (overlay canvases included).</summary>
    public static string Shot(string name, int w = 1170, int h = 2532)
    {
        Directory.CreateDirectory(ShotDir);
        string path = Path.Combine(ShotDir, name + ".png");
        UICapture.Capture(w, h, UICapture.IPhoneSafe(w, h), path);
        return path;
    }
}
