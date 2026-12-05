using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Shader / pipeline warm-up for the levels a player is most likely to see next - not every level.
///
/// Why: on iOS (Metal) the first time a shader is drawn with a given render setup, the driver builds a pipeline state on
/// the spot. A level door brings several never-drawn shaders at once (Sketchbook: about 10), so the first crossing of each
/// door per app launch stalls. A GraphicsStateCollection lists exactly those shader variants + render setups; WarmUp
/// builds them ahead of time on worker threads, so the door finds them ready. Nothing on screen changes.
///
/// WHEN
///   Splash (BossSplash, the cold start): the player's current level (the highest unlocked; level 1 for a new player)
///                         and the level after it - the door they are playing towards.
///   Game scene load:      the level the run starts at and the one after it (a level picked in the menu that the splash
///                         did not guess). Already warmed levels are skipped.
/// WHAT
///   One collection per level: Assets/Resources/ShaderWarmup/Level_NN.graphicsstate (NN = level number, 01, 02 ...).
///   Only collections recorded on the same graphics API (Metal on iOS) are used; a missing level is simply skipped,
///   so with no collections in the project this does nothing at all.
/// RECORDING (once per big shader / look change): make a Development Build for iOS, run it on an iPhone and play the
///   levels you want warmed (each door starts the next level's collection). ShaderWarmupRecorder saves
///   Documents/ShaderWarmup/Level_NN.graphicsstate when you leave the game scene or the app goes to the background
///   (and sends it to the editor too when the Profiler is attached). Fetch the files with Xcode > Window > Devices and
///   Simulators > the app > Download Container, then Tools > Shader Warmup > Import Recorded Collections.
/// </summary>
public static class ShaderWarmup
{
    public const string ResourceFolder = "ShaderWarmup";
    public static string FileName(int level) => "Level_" + StartLevelAB.ArtLevel(level).ToString("00");   // B: the level made for the position

    static readonly HashSet<int> warmed = new HashSet<int>();
    static readonly List<GraphicsStateCollection> running = new List<GraphicsStateCollection>();   // kept loaded until warm

    /// <summary>Levels whose warm-up was started this launch (for tests / the recorder's report).</summary>
    public static IReadOnlyCollection<int> Warmed => warmed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { warmed.Clear(); running.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (scene.name == BossSplash.SceneName)
        {
            int level = LikelyLevel();
            Warm(level);
            Warm(level + 1);
        }
        else if (GameLaunchRequest.IsGameScene(scene.name) || scene.name == GameLaunchRequest.BranchTestScene)
        {
            // the run's start level is known once CheckpointRunController has consumed the launch request (its Awake)
            var go = new GameObject("ShaderWarmup (game start)");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<ShaderWarmupGameStart>();
        }
    }

    /// <summary>The level the menu is most likely to start: the highest unlocked (1 for a new player).</summary>
    public static int LikelyLevel()
    {
        if (!TutorialManager.Completed) return 1;
        SaveSystem.EnsureLoaded();
        return Mathf.Max(1, SaveSystem.RealHighestCheckpoint);
    }

    /// <summary>Starts warming one level's collection (once per launch). False if there is none for this device's API.</summary>
    public static bool Warm(int level)
    {
        PruneFinished();
        if (level < 1 || warmed.Contains(level)) return false;
        warmed.Add(level);
        var c = Resources.Load<GraphicsStateCollection>(ResourceFolder + "/" + FileName(level));
        if (c == null) return false;
        if (c.graphicsDeviceType != SystemInfo.graphicsDeviceType || c.runtimePlatform != Application.platform) return false;
        if (c.totalGraphicsStateCount <= 0) return false;
        c.WarmUp();   // worker threads; the returned job is not waited on
        running.Add(c);
        return true;
    }

    static void PruneFinished()
    {
        for (int i = running.Count - 1; i >= 0; i--)
            if (running[i] == null || running[i].isWarmedUp) running.RemoveAt(i);
    }
}

/// <summary>Game scene: warms the start level and the next one, a frame after the scene's Awake (ShaderWarmup).</summary>
public class ShaderWarmupGameStart : MonoBehaviour
{
    void Start()
    {
        var ctl = FindFirstObjectByType<CheckpointRunController>();
        int start = ctl != null ? Mathf.Max(1, ctl.StartCheckpoint) : 1;
        ShaderWarmup.Warm(start);
        ShaderWarmup.Warm(start + 1);
        if (ShaderWarmupRecorder.Enabled) gameObject.AddComponent<ShaderWarmupRecorder>().Begin(start);
        else Destroy(this);
    }
}

/// <summary>
/// Development builds on a device only: records each level's shader variants + render setups into
/// persistentDataPath/ShaderWarmup/Level_NN.graphicsstate (merged with what earlier sessions recorded). A door crossing
/// switches to the next level's collection; a restart switches back to the start level. Saved (and sent to the editor
/// when connected) when the game scene goes away and when the app is paused. Never runs in release builds or the editor.
/// </summary>
public class ShaderWarmupRecorder : MonoBehaviour
{
    public static bool Enabled => Debug.isDebugBuild && !Application.isEditor;

    static string Folder => Path.Combine(Application.persistentDataPath, ShaderWarmup.ResourceFolder);
    static string PathFor(int level) => Path.Combine(Folder, ShaderWarmup.FileName(level) + ".graphicsstate");

    readonly Dictionary<int, GraphicsStateCollection> byLevel = new Dictionary<int, GraphicsStateCollection>();
    GraphicsStateCollection tracing;
    int level, startLevel;
    PortalZoneController zones;

    public void Begin(int start)
    {
        startLevel = start;
        zones = FindFirstObjectByType<PortalZoneController>();
        if (zones != null) { zones.DoorCrossed += OnDoor; zones.OpeningRestored += OnRestart; }
        Switch(start);
        Debug.Log("[ShaderWarmup] recording, level " + start + " -> " + Folder);
    }

    void OnDoor(int portal) => Switch(portal + 1);   // crossing door N starts level N + 1
    void OnRestart() => Switch(startLevel);

    void Switch(int to)
    {
        if (to == level && tracing != null) return;
        if (tracing != null) tracing.EndTrace();
        level = to;
        if (!byLevel.TryGetValue(to, out tracing))
        {
            tracing = new GraphicsStateCollection();
            string p = PathFor(to);
            if (File.Exists(p)) tracing.LoadFromFile(p);   // add to what earlier sessions recorded
            byLevel[to] = tracing;
        }
        tracing.BeginTrace();
    }

    void SaveAll()
    {
        if (byLevel.Count == 0) return;
        if (tracing != null) tracing.EndTrace();
        Directory.CreateDirectory(Folder);
        bool editor = UnityEngine.Networking.PlayerConnection.PlayerConnection.instance.isConnected;
        foreach (var kv in byLevel)
        {
            if (kv.Value.totalGraphicsStateCount <= 0) continue;
            kv.Value.SaveToFile(PathFor(kv.Key));
            if (editor) kv.Value.SendToEditor(ShaderWarmup.FileName(kv.Key));
            Debug.Log("[ShaderWarmup] saved level " + kv.Key + ": " + kv.Value.variantCount + " variants, "
                      + kv.Value.totalGraphicsStateCount + " states");
        }
        if (tracing != null) tracing.BeginTrace();
    }

    void OnApplicationPause(bool paused) { if (paused) SaveAll(); }

    void OnDestroy()
    {
        if (zones != null) { zones.DoorCrossed -= OnDoor; zones.OpeningRestored -= OnRestart; }
        SaveAll();
        if (tracing != null) tracing.EndTrace();
        tracing = null;
    }
}
