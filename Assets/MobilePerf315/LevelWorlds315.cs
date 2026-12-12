using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One level's world in the game scene whose heavy build (procedural props, cliffs, backdrops) can wait until it is
/// needed (LevelWorlds315). Start only captures the scene's own state; BuildWorldStep builds the world part by part.
/// </summary>
public interface ILevelWorld315
{
    /// <summary>The whole world is built (the controller then runs exactly as it always did).</summary>
    bool WorldBuilt { get; }
    /// <summary>This is the world of that level's look.</summary>
    bool WorldIsFor(AtmosphereLook look);
    /// <summary>Builds the next part of the world. Each part is one short piece of work (one frame's worth).</summary>
    void BuildWorldStep();
}

/// <summary>
/// LEVEL WORLDS BUILT AS THEY COME (2026-12-08). User, after a fresh TestFlight install froze 3-4 s at the end of the
/// splash: "build them as worlds come in ... once user is in, completed tutorial and heading towards level 2 or so build
/// them ... in menu build the latest one ... we cant have things like this in the game".
///
/// The 3.15 game scene holds every level's world controller, and seven of them built their whole world in Start (the
/// game scene's activation frame - the frame the splash and the menu launch hold on): Spice Route alone allocated 30 MB,
/// all seven 54 MB and ~60 ms of script work in an editor profile, for levels the player may reach hours later.
///
/// Now those controllers (ILevelWorld315: Spice Route, Voxel, Pencil, Flower, Storybook, Ocean Drive, Chicago) only
/// capture the scene's state in Start. A world is built:
///   - by the controller itself, at once, when its level is on screen or about to be (its look in force or being wiped
///     in, its zone of rocks ahead of the door). The level a run starts in - the tutorial's level 1, or the level picked
///     in the menu - is built in the very first frame, under the splash / the launch picture, as before; nothing else.
///   - by this, AHEAD of the door, for the level after the one being played, one part per step and only at quiet
///     moments: the death / retry screen (after the hit), a pause, or a straight (StraightCubesAhead cubes to its corner)
///     once the run is BuildFrom of the way through the level - never in the tutorial, on a turn, under the splash or a
///     launch curtain. Last resort, a few legs before the door, any frame (better there than in the door's wipe).
/// Built worlds stay built (restarts, revives, FROM START) - as all worlds did before.
/// </summary>
[DefaultExecutionOrder(-200)]
public class LevelWorlds315 : MonoBehaviour
{
    /// <summary>Share of the level run before the next level's world is built on straights.</summary>
    public static float BuildFrom = 0.3f;
    /// <summary>Seconds between two build steps on straights.</summary>
    public static float StepEvery = 0.2f;
    /// <summary>Legs before the door when the next world is finished on any frame.</summary>
    public static int LastLegs = 3;
    public static float StraightCubesAhead = 4f, StraightCubesBehind = 1f;
    /// <summary>Seconds after the hit before the death screen counts as quiet (the hit's shake / slow-mo stay smooth).</summary>
    public static float DeadQuietAfter = 0.6f;

    static readonly List<ILevelWorld315> worlds = new List<ILevelWorld315>();
    /// <summary>Build steps run by this (ahead of doors) this launch, and how many on each kind of moment.</summary>
    public static int StepsAhead, StepsQuiet, StepsStraight, StepsLast;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { worlds.Clear(); StepsAhead = StepsQuiet = StepsStraight = StepsLast = 0; }

    /// <summary>Called by each lazy world in Awake.</summary>
    public static void Register(ILevelWorld315 w) { if (w != null && !worlds.Contains(w)) worlds.Add(w); }
    public static void Unregister(ILevelWorld315 w) { worlds.Remove(w); }

    /// <summary>Worlds not built yet (probes).</summary>
    public static int Unbuilt { get { int n = 0; foreach (var w in worlds) if (w != null && !w.WorldBuilt) n++; return n; } }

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
        if (FindFirstObjectByType<LevelWorlds315>() != null) return;
        var go = new GameObject("LevelWorlds315");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<LevelWorlds315>();
    }

    CubeRailRunner runner;
    DynamicPathGenerator gen;
    LookTransitionDirector director;
    float nextStep, deadSince = -1f;

    void Start()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        director = FindFirstObjectByType<LookTransitionDirector>();
    }

    void Update()
    {
        if (gen == null || runner == null || director == null || worlds.Count == 0) return;
        deadSince = runner.IsGameOver ? (deadSince < 0f ? Time.unscaledTime : deadSince) : -1f;

        // The world the next door brings (null past the last door, or no world of ours there). Endless never reaches it.
        int door = gen.PortalsTaken + 1;
        if (gen.endlessLevel > 0 && door >= gen.endlessLevel) return;
        ILevelWorld315 target = UnbuiltFor(director.LookAtPortal(door));
        if (target == null) return;

        if (SplashGate.Holding || SceneCurtain.Up || LaunchFreeze.Showing || LaunchFreeze.Pending) return;   // never lengthen a launch
        int serial = gen.PlayerSerial;
        if (serial < 0) return;
        if (gen.CheckpointLeg(door) - serial <= LastLegs) { Step(target, ref StepsLast); return; }
        if (TutorialManager.Running) return;   // its taps are due anywhere
        if (Quiet()) { Step(target, ref StepsQuiet); return; }
        if (Time.unscaledTime < nextStep || !Due(door) || !OnStraight()) return;
        nextStep = Time.unscaledTime + StepEvery;
        Step(target, ref StepsStraight);
    }

    static ILevelWorld315 UnbuiltFor(AtmosphereLook look)
    {
        if (look == null) return null;
        foreach (var w in worlds)
            if (w != null && !w.WorldBuilt && w.WorldIsFor(look)) return w;
        return null;
    }

    static void Step(ILevelWorld315 w, ref int counter)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        float t0 = Time.realtimeSinceStartup;
#endif
        w.BuildWorldStep();
        counter++;
        StepsAhead++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[LevelWorlds315] " + ((Component)w).GetType().Name + " step " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("0.0") +
                  " ms" + (w.WorldBuilt ? " - built" : ""));
#endif
    }

    // The death / retry screen (once the hit has played) or a pause: nothing moves that a step could stutter.
    bool Quiet()
    {
        if (Time.timeScale <= 0.0001f) return true;
        return deadSince >= 0f && Time.unscaledTime - deadSince >= DeadQuietAfter;
    }

    // Far enough into the level for its door to be coming.
    bool Due(int door)
    {
        int from = gen.CheckpointLeg(door - 1), to = gen.CheckpointLeg(door);
        if (to <= from) return true;
        float t = (gen.PlayerSerial - from) / (float)(to - from);
        return t >= BuildFrom || to - gen.PlayerSerial <= 8;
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
}
