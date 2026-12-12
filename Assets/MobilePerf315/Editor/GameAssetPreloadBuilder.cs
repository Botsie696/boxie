using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Writes Assets/Resources/GamePreload/GameScenePreload.asset (GameAssetPreloadList): the main assets the build's game
/// scene depends on, for GameAssetPreload to load in the background while the journey menu is up. Rebuilt before every
/// player build, so it always matches the scene; also Tools > Mobile Perf > Rebuild Game Preload List.
/// The game scene = MainScene prop camera 3.15 when it is enabled in the build list (GameLaunchRequest.PlayScene), else 3.12.
/// </summary>
public class GameAssetPreloadBuilder : IPreprocessBuildWithReport
{
    const string Folder = "Assets/Resources/GamePreload";
    const string AssetPath = Folder + "/GameScenePreload.asset";

    public int callbackOrder => -50;

    public void OnPreprocessBuild(BuildReport report) => Rebuild(false);

    [MenuItem("Tools/Mobile Perf/Rebuild Game Preload List")]
    static void RebuildMenu() => Rebuild(true);

    public static void Rebuild(bool log)
    {
        string scenePath = GameScenePath(out string sceneName);
        if (scenePath == null) { Debug.LogWarning("[GameAssetPreload] no game scene in the build list: list not written"); return; }

        var assets = new List<Object>();
        var seen = new HashSet<string>();
        foreach (string dep in AssetDatabase.GetDependencies(scenePath, true))
        {
            if (!seen.Add(dep) || !Wanted(dep) || BuildSlim315.Excluded(dep)) continue;   // BuildSlim315: left out of builds
            Object main = AssetDatabase.LoadMainAssetAtPath(dep);
            if (main == null || main is MonoScript || main is SceneAsset || main is DefaultAsset || !RuntimeType(main)) continue;
            if ((main.hideFlags & HideFlags.DontSaveInBuild) != 0) continue;
            assets.Add(main);
        }
        assets.Sort((a, b) => string.CompareOrdinal(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));

        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "GamePreload");
        var list = AssetDatabase.LoadAssetAtPath<GameAssetPreloadList>(AssetPath);
        bool created = list == null;
        if (created) list = ScriptableObject.CreateInstance<GameAssetPreloadList>();
        list.scene = sceneName;
        list.assets = assets.ToArray();
        if (created) AssetDatabase.CreateAsset(list, AssetPath);
        else EditorUtility.SetDirty(list);
        AssetDatabase.SaveAssets();
        string msg = "[GameAssetPreload] " + AssetPath + ": " + assets.Count + " assets of " + sceneName;
        if (log) Debug.Log(msg); else Debug.Log(msg + " (pre-build)");
    }

    // Scripts, scenes, plug-ins and editor-only files are not runtime assets to load.
    static bool Wanted(string path)
    {
        string p = path.Replace('\\', '/');
        if (p.Contains("/Editor/") || p.Contains("/Editor Default Resources/")) return false;
        string ext = Path.GetExtension(p).ToLowerInvariant();
        switch (ext)
        {
            case ".cs": case ".unity": case ".dll": case ".asmdef": case ".asmref": case ".so": case ".a":
            case ".jslib": case ".mm": case ".m": case ".h": case ".cginc": case ".hlsl": case ".shadersubgraph": case ".lighting":
                return false;
        }
        return true;
    }

    // Editor-only types (sub-graphs, importer helpers ...) never go into a runtime list.
    static bool RuntimeType(Object o)
    {
        string asm = o.GetType().Assembly.GetName().Name;
        return !asm.StartsWith("UnityEditor") && !asm.EndsWith("-Editor") && !asm.Contains(".Editor");
    }

    static string GameScenePath(out string name)
    {
        string want315 = null, want312 = null;
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (!s.enabled || string.IsNullOrEmpty(s.path)) continue;
            string n = Path.GetFileNameWithoutExtension(s.path);
            if (GameLaunchRequest.Is315Family(n) && (want315 == null || n == GameLaunchRequest.PerfScene)) want315 = s.path;
            else if (n == GameLaunchRequest.GameScene) want312 = s.path;
        }
        string path = want315 ?? want312;
        name = path != null ? Path.GetFileNameWithoutExtension(path) : null;
        return path;
    }
}
