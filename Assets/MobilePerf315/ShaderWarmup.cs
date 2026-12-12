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
///
/// 2026-12-08 (user: fresh install "looks like its stuck", door Crimson -> Overgrown "screen gets stuck ... needs to be
///   seamless both across IOS and android"): shipped collections now carry their graphics API in the name -
///   Level_NN_Metal (iPhone / iPad), Level_NN_Vulkan (Android) - plus Tutorial_<API> for the first-run lessons (none
///   shipped yet: the phone's own learned collections are used). A new player's warm-up starts at launch
///   (tutorial + levels 1-3, on worker threads while the splash plays); every level start / door warms two levels ahead.
///   The splash waits under its moving picture until the first level's collections are warm (BossSplash).
public static class ShaderWarmup
{
    public const string ResourceFolder = "ShaderWarmup";
    public static string FileName(int level) => "Level_" + StartLevelAB.ArtLevel(level).ToString("00");   // B: the level made for the position

    public const string TutorialName = "Tutorial";
    /// <summary>The graphics API tag of shipped collections: Metal, Vulkan ...</summary>
    public static string ApiTag => SystemInfo.graphicsDeviceType.ToString();
    static readonly HashSet<int> warmed = new HashSet<int>();
    static readonly HashSet<string> warmedNames = new HashSet<string>();
    static readonly List<GraphicsStateCollection> running = new List<GraphicsStateCollection>();   // kept loaded until warm
    static readonly List<GraphicsStateCollection> templateSources = new List<GraphicsStateCollection>();
    /// <summary>Collections recorded on this phone that were loaded this launch (AheadWarmup's templates).</summary>
    public static IReadOnlyList<GraphicsStateCollection> TemplateSources => templateSources;

    /// <summary>Levels whose warm-up was started this launch (for tests / the recorder's report).</summary>
    public static IReadOnlyCollection<int> Warmed => warmed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { warmed.Clear(); warmedNames.Clear(); running.Clear(); templateSources.Clear(); }

    /// <summary>A started collection is still compiling on worker threads.</summary>
    public static bool Warming { get { PruneFinished(); return running.Count > 0; } }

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
            if (!TutorialManager.Completed)
            {
                WarmTutorial();   // a new player: the lessons, then the first levels of their start group
                Warm(1);
                Warm(2);
                Warm(3);
            }
            else
            {
                int level = LikelyLevel();
                Warm(level);
                Warm(level + 1);
                Warm(level + 2);
            }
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
        if (level < 1) return false;
        warmed.Add(level);
        return WarmNamed(FileName(level));
    }

    /// <summary>The 3.15 tutorial's own collection (its lessons' bridge, arrows, coach), whatever start level it plays on.</summary>
    public static bool WarmTutorial() => WarmNamed(TutorialName);

    static bool WarmNamed(string name)
    {
        PruneFinished();
        if (!warmedNames.Add(name)) return false;
        bool any = Start(Resources.Load<GraphicsStateCollection>(ResourceFolder + "/" + name + "_" + ApiTag));
        if (!any) any = Start(Resources.Load<GraphicsStateCollection>(ResourceFolder + "/" + name));   // an older file without the API tag
        if (!Application.isEditor)
        {
            try
            {
                string p = ShaderWarmupRecorder.PathFor(name);
                if (File.Exists(p))
                {
                    var learned = new GraphicsStateCollection();
                    learned.LoadFromFile(p);
                    any |= Start(learned);
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[ShaderWarmup] learned collection " + name + ": " + e.Message); }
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
        if (templateSources.Count < 4) templateSources.Add(c);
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
        if (TutorialManager.Running) ShaderWarmup.WarmTutorial();
        ShaderWarmup.Warm(start);
        ShaderWarmup.Warm(start + 1);
        ShaderWarmup.Warm(start + 2);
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
    public static string PathFor(int level) => PathFor(ShaderWarmup.FileName(level));
    public static string PathFor(string name) => Path.Combine(Folder, name + ".graphicsstate");
    public static string FolderPath => Folder;
    static string SecondsKey(string name) => "ShaderWarmup.Traced." + name;
    static bool Capped(string name) => !Debug.isDebugBuild && PlayerPrefs.GetFloat(SecondsKey(name), 0f) >= RecordSecondsPerLevel;
    public static ShaderWarmupRecorder Instance { get; private set; }
    /// <summary>The collection being traced now (AheadWarmup reads its render-target set-ups), or null.</summary>
    public GraphicsStateCollection Tracing => tracing;
    bool inTutorial;
    string current;
    float tracedSeconds;

    readonly Dictionary<string, GraphicsStateCollection> byName = new Dictionary<string, GraphicsStateCollection>();
    GraphicsStateCollection tracing;
    int level, startLevel;
    PortalZoneController zones;

    public void Begin(int start)
    {
        startLevel = start;
        zones = FindFirstObjectByType<PortalZoneController>();
        if (zones != null) { zones.DoorCrossed += OnDoor; zones.OpeningRestored += OnRestart; }
        Instance = this;
        level = start;
        // 12-08: the first-run lessons get their own collection (Tutorial), then level 1 carries on in the level's own
        if (TutorialManager.Running) { inTutorial = true; SwitchName(ShaderWarmup.TutorialName); }
        else Switch(start);
        Debug.Log("[ShaderWarmup] recording, level " + start + (inTutorial ? " (tutorial)" : "") + " -> " + Folder);
    }

    void OnDoor(int portal)   // crossing door N starts level N + 1
    {
        inTutorial = false;
        Switch(portal + 1);
    }
    void OnRestart() { inTutorial = false; Switch(startLevel); }

    void Switch(int to)
    {
        level = to;
        SwitchName(ShaderWarmup.FileName(to));
    }

    void SwitchName(string name)
    {
        if (name == current && tracing != null) return;
        if (tracing != null) tracing.EndTrace();
        FlushSeconds();
        current = name;
        tracing = null;
        if (Capped(name)) return;   // traced enough on this phone
        if (!byName.TryGetValue(name, out tracing))
        {
            tracing = new GraphicsStateCollection();
            string p = PathFor(name);
            if (File.Exists(p)) tracing.LoadFromFile(p);   // add to what earlier sessions recorded
            byName[name] = tracing;
        }
        tracing.BeginTrace();
    }


    void Update()
    {
        if (inTutorial && !TutorialManager.Running) { inTutorial = false; Switch(level); }   // YOU'RE READY: level 1 carries on
        if (tracing == null) return;
        tracedSeconds += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (tracedSeconds < 5f) return;
        FlushSeconds();
        if (Capped(current)) { tracing.EndTrace(); tracing = null; }   // stays in byName: saved with the rest
    }

    void FlushSeconds()
    {
        if (tracedSeconds <= 0f || string.IsNullOrEmpty(current)) return;
        string k = SecondsKey(current);
        PlayerPrefs.SetFloat(k, PlayerPrefs.GetFloat(k, 0f) + tracedSeconds);
        tracedSeconds = 0f;
    }

    void SaveAll()
    {
        FlushSeconds();
        if (byName.Count == 0) return;
        if (tracing != null) tracing.EndTrace();
        Directory.CreateDirectory(Folder);
        bool editor = Debug.isDebugBuild && UnityEngine.Networking.PlayerConnection.PlayerConnection.instance.isConnected;
        foreach (var kv in byName)
        {
            if (kv.Value.totalGraphicsStateCount <= 0) continue;
            try { kv.Value.SaveToFile(PathFor(kv.Key)); }
            catch (System.Exception e) { Debug.LogWarning("[ShaderWarmup] save level " + kv.Key + ": " + e.Message); continue; }
            if (editor) kv.Value.SendToEditor(kv.Key);
            Debug.Log("[ShaderWarmup] saved " + kv.Key + ": " + kv.Value.variantCount + " variants, "
                      + kv.Value.totalGraphicsStateCount + " states");
        }
        if (tracing != null) tracing.BeginTrace();
    }

    void OnApplicationPause(bool paused) { if (paused) SaveAll(); }

    void OnDestroy()
    {
        if (zones != null) { zones.DoorCrossed -= OnDoor; zones.OpeningRestored -= OnRestart; }
        if (Instance == this) Instance = null;
        SaveAll();
        if (tracing != null) tracing.EndTrace();
        tracing = null;
    }
}
