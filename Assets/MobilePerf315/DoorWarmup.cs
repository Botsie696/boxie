using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// NEXT-LEVEL SHADER WARM-UP (2026-12-07). User (phone): "stuttering or the screen getting stuck for like a second when
/// transitioning to new [levels] ... anyway to make it performant, knowing the user is going to complete the level soon".
/// An editor profile of door crossings shows only 17-45 ms of script work; the rest is the phone itself: the door brings
/// the next level's look - shaders + render set-ups the phone has never drawn - and Metal builds each one on the spot the
/// first time it is drawn. ShaderWarmup's learned collections only help from a level's second visit on this phone, and
/// warmed only the start level and the one after it.
///
/// Now the next level's set-ups (Resources/ShaderWarmup/Look_LNN, NN = art level, recorded in the editor with
/// LevelLookRecorder) are drawn BEFORE its door, once each per launch, as a sub-pixel triangle through the game camera
/// (same pipeline, passes and targets as the real objects - nothing visible):
///   - all at once while the screen is still: the death / retry screen, a pause, the black curtain, the splash;
///   - otherwise from TrickleFrom of the way through the level, one every TrickleEvery seconds and only on a straight
///     with StraightCubesAhead cubes to its corner (never on a turn, a jump or the tutorial), so all is ready long before
///     the door, and any compile lands where it cannot cost a tap.
/// Also: entering a level starts ShaderWarmup's background (worker-thread) warm-up of the level after it.
/// </summary>
public class DoorWarmup : MonoBehaviour
{
    public const string ResourcePrefix = "ShaderWarmup/Look_L";
    public static string ResourceName(int artLevel) => ResourcePrefix + artLevel.ToString("00");

    /// <summary>Share of the level run before the next level's set-ups are drawn on straights.</summary>
    public static float TrickleFrom = 0.4f;
    /// <summary>Seconds between two set-ups drawn on a straight.</summary>
    public static float TrickleEvery = 0.1f;
    /// <summary>Set-ups drawn per frame while the screen is still (death screen, pause, curtain, splash).</summary>
    public static int StillPerFrame = 8;
    /// <summary>A straight must still have this many cubes to its corner (and the runner this many behind it).</summary>
    public static float StraightCubesAhead = 4f, StraightCubesBehind = 1f;

    static readonly HashSet<string> done = new HashSet<string>();   // set-ups drawn this launch (the phone keeps them)
    public static int Drawn { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { done.Clear(); Drawn = 0; }

    /// <summary>Editor tests only: no DoorWarmup / AheadWarmup in the next game scenes.</summary>
    public static bool OffForTest;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // The scene open when Play starts in the editor (no sceneLoaded for it there); a build always arrives from the splash.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (!GameLaunchRequest.IsGameScene(scene.name) && scene.name != GameLaunchRequest.BranchTestScene) return;
        if (OffForTest) return;   // editor probes: what a level draws for the first time with no warm-up at all
        if (FindFirstObjectByType<DoorWarmup>() != null) return;
        var go = new GameObject("DoorWarmup");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<AheadWarmup>();   // 12-08: worker-thread warm-up of everything coming (first: its Awake)
        go.AddComponent<DoorWarmup>();
    }

    struct Item { public Mesh mesh; public int sub; public Material mat; public bool shadows, owned; public int level; public string key; public float queuedAt; }

    /// <summary>Look-list set-ups wait this long on straights for AheadWarmup's workers (still screens draw at once).</summary>
    public static float HoldForWorkers = 4f;
    static DoorWarmup instance;

    /// <summary>12-08: a renderer AheadWarmup warmed on worker threads, not seen yet: drawn once sub-pixel on a straight
    /// (or a still screen) so not even the last step lands on a corner or an obstacle leg.</summary>
    public static void AddExtra(Mesh mesh, int submesh, Material mat, bool shadows)
    {
        if (instance == null || mesh == null || mat == null) return;
        instance.extras.Add(new Item { mesh = mesh, sub = submesh, mat = mat, shadows = shadows, owned = false, level = 0, key = null });
    }
    readonly List<Item> extras = new List<Item>();
    readonly HashSet<int> queuedArt = new HashSet<int>();
    readonly HashSet<string> queuedKeys = new HashSet<string>();
    Camera cam;
    int startLevel = 1;
    readonly List<Item> pending = new List<Item>();
    readonly List<(Material mat, int frame)> retire = new List<(Material, int)>();
    readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    CubeRailRunner runner;
    DynamicPathGenerator gen;
    CheckpointRunController ctl;
    int level = -1;
    float nextTrickle;
    int drawnStill, drawnStraight;

    void Awake() { instance = this; }

    void Start()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        ctl = FindFirstObjectByType<CheckpointRunController>();
        startLevel = ctl != null ? Mathf.Max(1, ctl.StartCheckpoint) : 1;
        Queue(startLevel);        // the parts of the start level not on screen yet (drawn under the curtain / on straights)
        Queue(startLevel + 1);
    }

    void Queue(int lvl)
    {
        if (lvl < 1) return;
        int art = StartLevelAB.ArtLevel(lvl);
        if (!queuedArt.Add(art)) return;
        var list = Resources.Load<FirstSightList>(ResourceName(art));
        if (list == null) return;
        int added = 0;
        foreach (FirstSightSpec s in list.specs)
        {
            if (s == null) continue;
            string key = s.Key();
            if (done.Contains(key) || !queuedKeys.Add(key)) continue;
            Material mat = s.MakeMaterial();
            if (mat == null) continue;
            string lk = string.Join(",", s.layout);
            if (!meshes.TryGetValue(lk, out Mesh mesh)) meshes[lk] = mesh = FirstSightWarmup.TriangleWith(s.layout);
            if (mesh == null) { Destroy(mat); continue; }
            pending.Add(new Item { mesh = mesh, mat = mat, shadows = s.castShadows, owned = true, level = lvl, key = key, queuedAt = Time.unscaledTime });
            AheadWarmup.Offer(mat, mesh, 0, null, s.castShadows);
            added++;
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[DoorWarmup] level " + lvl + " (art " + art + "): " + added + " new set-ups queued of " + list.specs.Count);
#endif
    }

    void Update()
    {
        for (int i = retire.Count - 1; i >= 0; i--)
            if (Time.frameCount - retire[i].frame > 2) { if (retire[i].mat != null) Destroy(retire[i].mat); retire.RemoveAt(i); }
        if (gen == null || runner == null) return;

        if (ctl != null) startLevel = Mathf.Max(1, ctl.StartCheckpoint);   // FROM START / a restart elsewhere moves it
        int now = Mathf.Max(startLevel, gen.PortalsTaken + 1);   // crossing door N starts level N + 1
        if (now != level)
        {
            level = now;
            if (gen.endlessLevel <= 0 || level < gen.endlessLevel)
            {
                Queue(level);
                Queue(level + 1);
                ShaderWarmup.Warm(level + 1);   // shipped + learned collections, on worker threads
                ShaderWarmup.Warm(level + 2);   // 12-08: two levels ahead (async, nothing on the main thread)
            }
        }
        if (pending.Count == 0 && extras.Count == 0) return;

        if (Still())
        {
            // 12-08: under the first launch's logo only the start level (the tutorial starts sooner); the next level is
            // warmed by AheadWarmup's workers meanwhile and drawn later on straights
            bool splash = SplashGate.Holding;
            int n = 0;
            for (; n < StillPerFrame; n++)
            {
                if (!splash && extras.Count > 0) DrawExtra();
                else if (pending.Count > 0 && (!splash || pending[0].level <= level)) DrawNext();
                else break;
            }
            drawnStill += n;
            return;
        }
        if (Time.unscaledTime < nextTrickle || !OnStraight()) return;
        if (extras.Count > 0) DrawExtra();   // the coming world first: it is laid ahead and will be seen soonest
        else if (pending.Count > 0 && Trickling() && (Time.unscaledTime - pending[0].queuedAt >= HoldForWorkers || AheadWarmup.Idle || DoorNear())) DrawNext();
        else return;
        nextTrickle = Time.unscaledTime + TrickleEvery;
        drawnStraight++;
    }

    bool DoorNear()
    {
        int to = gen.CheckpointLeg(level);
        return to > 0 && to - gen.PlayerSerial <= 8;
    }

    void DrawExtra()
    {
        Item it = extras[0];
        extras.RemoveAt(0);
        if (it.mesh == null || it.mat == null) return;
        Draw(it);
    }

    bool Still()
    {
        if (SplashGate.Holding || SceneCurtain.Up) return true;
        if (TutorialManager.Running) return false;   // its world-waits look still but a tap is due
        return runner.IsGameOver || Time.timeScale <= 0.0001f;
    }

    // Far enough into the current level for its door to be coming (or anything of the current level still to draw).
    bool Trickling()
    {
        if (TutorialManager.Running) return false;
        if (pending[0].level <= level) return true;   // leftovers of the level being played
        int from = gen.CheckpointLeg(level - 1), to = gen.CheckpointLeg(level);
        if (to <= from) return true;
        float t = (gen.PlayerSerial - from) / (float)(to - from);
        return t >= TrickleFrom || to - gen.PlayerSerial <= 6;
    }

    bool OnStraight()
    {
        if (!runner.IsRunning || runner.IsGameOver || runner.IsRevolving || runner.isFlying) return false;
        var seg = gen.PlayerSegment;
        if (seg == null || seg.cubes.Count < 2 || seg.cubes[0] == null || seg.cubes[seg.cubes.Count - 1] == null) return false;
        Vector3 a = seg.cubes[0].transform.position, b = seg.cubes[seg.cubes.Count - 1].transform.position;
        Vector3 dir = b - a;
        float len = dir.magnitude;
        if (len < 0.01f) return false;
        dir /= len;
        float along = Vector3.Dot(runner.transform.position - a, dir);
        float cube = Mathf.Max(0.01f, gen.cubeSize);
        return along >= StraightCubesBehind * cube && len - along >= StraightCubesAhead * cube;
    }

    void DrawNext()
    {
        Item it = pending[0];   // the level being played first, then the next one
        pending.RemoveAt(0);
        if (it.mat == null) return;
        if (!Draw(it)) { Destroy(it.mat); return; }
        retire.Add((it.mat, Time.frameCount));
        done.Add(it.key);
        Drawn++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (pending.Count == 0)
            Debug.Log("[DoorWarmup] all queued set-ups drawn (level " + level + "): " + drawnStill + " on still screens, " + drawnStraight + " on straights");
#endif
    }

    bool Draw(Item it)
    {
        if (cam == null || !cam.isActiveAndEnabled) cam = GameCamera();
        if (cam == null) return false;
        int layer = 0;
        for (int l = 0; l < 32; l++) if ((cam.cullingMask & (1 << l)) != 0) { layer = l; break; }
        Transform ct = cam.transform;
        Vector3 at = ct.position + ct.forward * (Mathf.Max(cam.nearClipPlane, 0f) + 2f);
        // sub-pixel: the draw (and its pipeline) happens, no pixel is covered
        Matrix4x4 m = Matrix4x4.TRS(at, ct.rotation, Vector3.one * 0.0001f);
        var rp = new RenderParams(it.mat)
        {
            camera = cam,
            layer = layer,
            worldBounds = new Bounds(at, Vector3.one),
            shadowCastingMode = it.shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
            receiveShadows = true,
        };
        Graphics.RenderMesh(rp, it.mesh, Mathf.Clamp(it.sub, 0, Mathf.Max(0, it.mesh.subMeshCount - 1)), m);
        return true;
    }

    Camera GameCamera()
    {
        var rig = FindFirstObjectByType<CameraParentRotator>();
        return rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        extras.Clear();
        foreach (var it in pending) if (it.owned && it.mat != null) Destroy(it.mat);
        foreach (var r in retire) if (r.mat != null) Destroy(r.mat);
        foreach (var kv in meshes) if (kv.Value != null) Destroy(kv.Value);
        pending.Clear(); retire.Clear(); meshes.Clear();
    }
}
