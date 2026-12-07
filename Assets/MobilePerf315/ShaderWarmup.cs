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
/// SELF-LEARNING (2026-12-06): every device build (not only Development) records the levels it plays into the app's own
///   Documents/ShaderWarmup, for RecordSecondsPerLevel of play per level (then tracing stops for good on that level), and
///   Warm uses that file as well as the shipped one. So a level's first-ever visit on a phone may still compile; every
///   later launch finds it warm. Also warmed: the menu's likely level on every menu visit, and the level a menu tap
///   launches (started at the tap, while the iris opens and the scene loads).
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
        if (scene.name == BossSplash.SceneName || scene.name == GameLaunchRequest.MenuScene)   // the menu: after a run too (once per launch per level)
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

    /// <summary>Starts warming one level's collections (once per launch): the one shipped in Resources and the one this
    /// phone has learned (ShaderWarmupRecorder). False if there is neither for this device's API.</summary>
    public static bool Warm(int level)
    {
        PruneFinished();
        if (level < 1 || warmed.Contains(level)) return false;
        warmed.Add(level);
        bool any = Start(Resources.Load<GraphicsStateCollection>(ResourceFolder + "/" + FileName(level)));
        if (!Application.isEditor)
        {
            try
            {
                string p = ShaderWarmupRecorder.PathFor(level);
                if (File.Exists(p))
                {
                    var learned = new GraphicsStateCollection();
                    learned.LoadFromFile(p);
                    any |= Start(learned);
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[ShaderWarmup] learned collection of level " + level + ": " + e.Message); }
        }
        return any;
    }

    static bool Start(GraphicsStateCollection c)
    {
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
/// Device builds (never the editor): records each level's shader variants + render setups into
/// persistentDataPath/ShaderWarmup/Level_NN.graphicsstate (merged with what earlier sessions recorded) - ShaderWarmup.Warm
/// warms from it on later launches. A door crossing switches to the next level's collection; a restart switches back to
/// the start level. Outside Development builds each level is traced for RecordSecondsPerLevel of play in all (counted
/// across launches), then never again, so a player pays the small tracing cost only for a few minutes per level. Saved
/// (and sent to the editor when a Development build is connected) when the game scene goes away and when the app is paused.
/// </summary>
public class ShaderWarmupRecorder : MonoBehaviour
{
    public static bool Enabled => !Application.isEditor && RecordSecondsPerLevel > 0f;
    /// <summary>Play seconds each level is traced for on a phone, in all; 0 = no recording (warm-up from shipped files only).
    /// Development builds trace without the cap (collections to ship).</summary>
    public static float RecordSecondsPerLevel = 240f;

    static string Folder => Path.Combine(Application.persistentDataPath, ShaderWarmup.ResourceFolder);
    public static string PathFor(int level) => Path.Combine(Folder, ShaderWarmup.FileName(level) + ".graphicsstate");
    static string SecondsKey(int level) => "ShaderWarmup.Traced." + ShaderWarmup.FileName(level);
    static bool Capped(int level) => !Debug.isDebugBuild && PlayerPrefs.GetFloat(SecondsKey(level), 0f) >= RecordSecondsPerLevel;
    float tracedSeconds;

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
        FlushSeconds();
        level = to;
        tracing = null;
        if (Capped(to)) return;   // this level has been traced enough on this phone
        if (!byLevel.TryGetValue(to, out tracing))
        {
            tracing = new GraphicsStateCollection();
            string p = PathFor(to);
            if (File.Exists(p)) tracing.LoadFromFile(p);   // add to what earlier sessions recorded
            byLevel[to] = tracing;
        }
        tracing.BeginTrace();
    }

    void Update()
    {
        if (tracing == null) return;
        tracedSeconds += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (tracedSeconds < 5f) return;
        FlushSeconds();
        if (Capped(level)) { tracing.EndTrace(); tracing = null; }   // stays in byLevel: saved with the rest
    }

    void FlushSeconds()
    {
        if (tracedSeconds <= 0f || level < 1) return;
        string k = SecondsKey(level);
        PlayerPrefs.SetFloat(k, PlayerPrefs.GetFloat(k, 0f) + tracedSeconds);
        tracedSeconds = 0f;
    }

    void SaveAll()
    {
        FlushSeconds();
        if (byLevel.Count == 0) return;
        if (tracing != null) tracing.EndTrace();
        Directory.CreateDirectory(Folder);
        bool editor = Debug.isDebugBuild && UnityEngine.Networking.PlayerConnection.PlayerConnection.instance.isConnected;
        foreach (var kv in byLevel)
        {
            if (kv.Value.totalGraphicsStateCount <= 0) continue;
            try { kv.Value.SaveToFile(PathFor(kv.Key)); }
            catch (System.Exception e) { Debug.LogWarning("[ShaderWarmup] save level " + kv.Key + ": " + e.Message); continue; }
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
