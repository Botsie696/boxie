using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Boss Splash:
///   Build Scene  - writes Assets/BossSplash/BossSplash.unity (one object with BossSplash, its cast, shaders, font and the
///                  marimba notes wired in), puts it FIRST in the build list (scene 0 = what a cold start opens; the
///                  journey menu follows) and gives the iOS launch screen the splash's background colour, so the
///                  hand-over from the launch screen to the first frame is seamless. Safe to run again.
///   Play Splash  - plays from the splash scene whatever scene is open (the editor goes back to normal afterwards).
///   Tune Mode    - editor only: the splash loops and never loads the menu (for tuning with DebugPlayTo / DebugShot).
/// </summary>
[InitializeOnLoad]
public static class BossSplashBuilder
{
    public const string ScenePath = "Assets/BossSplash/BossSplash.unity";
    public static readonly string[] Cast =
    {
        "Assets/Characters/Prefabs/Hero_Comet.prefab",       // B - cyan, hair like a comet's tail
        "Assets/Characters/Prefabs/TotemCharacter.prefab",   // O - the Totem, who ends up in the O
        "Assets/Characters/Prefabs/Hero_Nyx.prefab",         // S - pink
        "Assets/Characters/Prefabs/Hero_Kasa.prefab",        // S - lime
    };
    const string FontPath = "Assets/Checkpoints/Fonts/Sniglet-ExtraBold SDF.asset";
    const string MarimbaPath = "Assets/Audio/Sfx/marimba_{0}.wav";
    const string PlayFlag = "BossSplash.PlayStarted";

    static BossSplashBuilder()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(PlayFlag, false)) return;
            SessionState.SetBool(PlayFlag, false);
            EditorSceneManager.playModeStartScene = null;
        };
    }

    [MenuItem("Tools/Boss Splash/Build Scene")]
    static void BuildMenu() => Debug.Log("[BossSplash] " + BuildScene());

    [MenuItem("Tools/Boss Splash/Play Splash")]
    public static void PlaySplash()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        if (scene == null) { Debug.LogWarning("[BossSplash] build the scene first (Tools > Boss Splash > Build Scene)"); return; }
        EditorSceneManager.playModeStartScene = scene;
        SessionState.SetBool(PlayFlag, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Boss Splash/Tune Mode (loop, no menu)")]
    static void ToggleTune() => EditorPrefs.SetBool(BossSplash.TuneKey, !EditorPrefs.GetBool(BossSplash.TuneKey, false));

    [MenuItem("Tools/Boss Splash/Tune Mode (loop, no menu)", true)]
    static bool ToggleTuneCheck()
    {
        Menu.SetChecked("Tools/Boss Splash/Tune Mode (loop, no menu)", EditorPrefs.GetBool(BossSplash.TuneKey, false));
        return true;
    }

    public static void SetTune(bool on) => EditorPrefs.SetBool(BossSplash.TuneKey, on);

    public static string BuildScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "NOT built: stop Play mode first";
        var report = new List<string>();

        Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var go = new GameObject("BossSplash");
        SceneManager.MoveGameObjectToScene(go, s);
        var bs = go.AddComponent<BossSplash>();
        bs.cast = new GameObject[Cast.Length];
        for (int i = 0; i < Cast.Length; i++)
        {
            bs.cast[i] = AssetDatabase.LoadAssetAtPath<GameObject>(Cast[i]);
            if (bs.cast[i] == null) report.Add("MISSING " + Cast[i]);
        }
        bs.blockShader = Shader.Find("BossSplash/Block");
        bs.groundShader = Shader.Find("BossSplash/Ground");
        bs.glowShader = Shader.Find("BossSplash/Glow");
        bs.irisShader = Shader.Find("BossSplash/Iris");
        if (bs.blockShader == null || bs.groundShader == null || bs.glowShader == null || bs.irisShader == null) report.Add("MISSING a BossSplash shader");
        bs.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (bs.font == null) report.Add("MISSING " + FontPath);
        bs.marimba = new AudioClip[11];
        for (int i = 0; i < 11; i++)
        {
            bs.marimba[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(string.Format(MarimbaPath, i));
            if (bs.marimba[i] == null) report.Add("MISSING marimba_" + i);
        }
        Color bg = bs.background;

        bool saved = EditorSceneManager.SaveScene(s, ScenePath);
        EditorSceneManager.CloseScene(s, true);
        report.Add(saved ? "scene " + ScenePath : "SAVE FAILED " + ScenePath);
        report.Add(AddToBuildList());
        report.Add(MatchLaunchScreen(bg));
        AssetDatabase.SaveAssets();
        return string.Join("; ", report);
    }

    /// <summary>The splash first, then everything as it was (it is removed from anywhere else in the list).</summary>
    public static string AddToBuildList()
    {
        var list = EditorBuildSettings.scenes.Where(x => x.path != ScenePath).ToList();
        list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
        return "build scenes = " + string.Join(" | ", list.Select(x => System.IO.Path.GetFileNameWithoutExtension(x.path)));
    }

    /// <summary>iOS shows its launch screen until the first frame: make it the splash's own background colour (no image),
    /// so the app opens on one calm colour and the board lights up out of it.</summary>
    public static string MatchLaunchScreen(Color bg)
    {
        PlayerSettings.SplashScreen.backgroundColor = bg;   // Unity's own splash stays off; this only keeps it consistent
        PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
        PlayerSettings.iOS.SetiPadLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
        var assets = Resources.FindObjectsOfTypeAll<PlayerSettings>();
        if (assets.Length == 0) return "launch screen: type set, colour NOT set (no PlayerSettings object)";
        var so = new SerializedObject(assets[0]);
        int set = 0;
        foreach (string name in new[] { "iOSLaunchScreenBackgroundColor", "iOSLaunchScreeniPadBackgroundColor" })
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) continue;
            p.colorValue = bg;
            set++;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return "iOS launch screen = background " + ColorUtility.ToHtmlStringRGB(bg) + " (" + set + "/2 colours set)";
    }
}
