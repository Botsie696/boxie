using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Segment = DynamicPathGenerator.Segment;
using PromptKind = TutorialUIController.PromptKind;

/// <summary>Opacity of the game's own HUD (score, coin counter). 1 everywhere except during the tutorial.</summary>
public static class TutorialHud
{
    public static float Alpha = 1f;
}

/// <summary>
/// One-time tutorial for the cube-rail runner, kept apart from the endless game: a state machine that watches the
/// runner and drives the hooks marked "TUTORIAL ADDITION". It never loads a scene. No words on screen: the screen
/// halves, a ghost thumb, a world-space roll arc, a ghost runner and the scene's own chevrons do the teaching.
///
///   L0  Grip and halves. Standing still: tap left, tap right, then each once more with lighter hints. Then go.
///       (3.15, bridgeL0: the same taps ROLLING along a straight starter bridge that keeps growing until they are done;
///       only then does it end and the first corner come.)
///   L1  First corner, guided: slow motion, wrong half dimmed, the right half lit, thumb + arc + ghost runner,
///       enhanced chevrons. Only the right tap is taken.
///   L2  See what happens: the same hints, every tap taken. A miss plays out, then rewinds and retries as L1.
///   L3  Hints fade: one corner with arc + thumb + ghost in real time, one with only the enhanced chevrons + lane.
///   L4  The normal chevrons only. A miss rewinds and retries with L3's first hints.
///   L5  No tap needed: hands off, the hold cue glows, taps are held back.
///   L6  The opposite face: the flip (double tap) or two taps, whichever the scene plays. Guided, then real time.
///   L7  The obstacle: blocks on three faces, only the opposite one open.
///   L8  Hand-over: TutorialCompleted is saved, the random generator carries on from the end of the scripted legs,
///       a ring and a wave of light go out, the HUD fades in and the speed ramps from 70% to full.
///
/// Misses never show a fail screen: they play out briefly, then the runner, camera and coins rewind to before the
/// corner and the lesson runs again with more help. The camera never turns during the tutorial (every zone is
/// pinned to one yaw).
///
/// The track is a fixed preset of legs (DynamicPathGeneratorTutorial.TutorialPreset), the same every time. The
/// prompt is worked out again from the runner's real face whenever it changes (a wrong tap, half a flip, a dropped
/// tap), so it never points at the wrong side. Safety nets: a guided corner waits (with a fresh nudge every few
/// seconds) until the runner is really on the turn face; three misses on one corner and the tutorial plays the
/// roll itself; a rewind that keeps landing in a miss lays the track again; twelve misses (or eight minutes) and
/// it hands over early.
///
/// Played ONCE: there is no replay button and the pause screen hides RESTART while it runs. TutorialCompleted is
/// saved at the hand-over (quitting half way plays it again next start). Boots itself in the scene named SceneName
/// (and, as before, MainScene), or in any scene whose DynamicPathGenerator has "Tutorial In This Scene" ticked.
/// Skips everything if PlayerPrefs "TutorialCompleted" is 1.
/// </summary>
public class TutorialManager : MonoBehaviour
{
    public const string SceneName = "TutorialTrialMonument2";
    public const string PrefKey = "TutorialCompleted";
    /// <summary>Scenes that run the tutorial by name (as they always have); any other scene needs the checkbox.</summary>
    static readonly string[] BootScenes = { SceneName, "MainScene" };

    [Header("Pace")]
    [Tooltip("Runner speed during the tutorial, as a share of the scene's normal starting speed.")]
    [Range(0.3f, 1f)] public float tutorialSpeedFactor = 0.7f;
    [Tooltip("Seconds to ramp from tutorial speed to full speed after the hand-off.")]
    public float rampSeconds = 4f;
    [Tooltip("Seconds for the score / coin counter to fade in after the hand-off.")]
    public float hudFadeSeconds = 1f;

    [Header("Screen halves")]
    [Tooltip("The centre seam - the line that splits the screen into its two tap halves (one thumb each) - stays on after the grip lesson until the runner has turned this many corners. 0 = it fades with the grip lesson.")]
    [Range(0, 8)] public int seamCorners = 4;

    [Header("Obstacle (L7)")]
    [Tooltip("Index (from the start of the leg) of the cube carrying the obstacle.")]
    public int obstacleCubeIndex = 9;

    public enum Lesson { L0_Halves, L1_Guided, L2_SeeWhatHappens, L3_HintsFade1, L3_HintsFade2, L4_NormalCue, L5_NoTap, L6_FlipGuided, L6_FlipReal, L7_Obstacle }
    enum Hint { Guided, GuidedNoFilter, Assist, ChevronOnly, Normal, NoTap, FlipGuided, FlipReal, Obstacle }
    enum Filter { Open, Prompt, BlockAll, Silent }
    enum Stage { L0, Lessons }
    enum L0Phase { Prompt, Pause, Outro }

    // The lesson at the end of each scripted leg; the last leg is the obstacle (L7).
    static readonly Lesson[] CornerLessons =
    {
        Lesson.L1_Guided, Lesson.L2_SeeWhatHappens, Lesson.L3_HintsFade1, Lesson.L3_HintsFade2,
        Lesson.L4_NormalCue, Lesson.L5_NoTap, Lesson.L6_FlipGuided, Lesson.L6_FlipReal
    };
    // ---- 2026-12-04 plan (set by Tut313Buddy; the defaults leave the classic tutorial exactly as it was) ----
    /// <summary>The lesson at the end of each scripted leg. Null = CornerLessons.</summary>
    [System.NonSerialized] public Lesson[] lessonPlan;
    /// <summary>False: no obstacle lesson - reaching the last scripted leg is the hand-over.</summary>
    [System.NonSerialized] public bool obstacleLesson = true;
    /// <summary>The thin guide line under the arrows shows on the first this many corners, then never again. -1 = as the
    /// lesson's hint level says (classic).</summary>
    [System.NonSerialized] public int guideLineCorners = -1;
    Lesson[] LessonPlan => lessonPlan ?? CornerLessons;

    // ---- 2026-12-04 starter bridge (3.15; set by Tut313Buddy - the defaults leave L0 standing still, as it was) ----
    /// <summary>L0 is played ROLLING along the generator's starter bridge (a straight first leg that keeps growing while it
    /// is taught, DynamicPathGenerator.tutorialBridge) instead of standing still; once the side rolls are done the bridge
    /// ends and the first corner is laid.</summary>
    [System.NonSerialized] public bool bridgeL0;
    /// <summary>The bridge's pace, as a share of the lesson speed.</summary>
    [System.NonSerialized] public float bridgeSpeedShare = 0.75f;
    /// <summary>Seconds of rolling before the first side prompt (counted once the splash, if any, has started to open and
    /// the quiet opening - TutorialQuietCurtain - has brought the UI in).</summary>
    [System.NonSerialized] public float bridgeFirstPromptSeconds = 1.2f;
    /// <summary>The halves L0 asks for on the bridge, in order (-1 left, 1 right). Null = L0Sides.</summary>
    [System.NonSerialized] public int[] bridgeSides;
    /// <summary>The first corner, at the bridge's end, is prompted once it is this many cubes away (instead of
    /// promptAfterCubes / promptAtLegFraction, which a long bridge has long passed).</summary>
    [System.NonSerialized] public float bridgeCornerPromptCubes = 14f;
    /// <summary>False ("How to play" from the menu): the hand-over does not save TutorialCompleted - the flag stays as it was.</summary>
    [System.NonSerialized] public bool saveCompletion = true;
    float outroFromSpeed;   // the speed L0's outro eases up from (0 standing still; the bridge's pace on the bridge)
    bool OnBridge => bridgeL0 && gen != null && gen.TutorialBridgeHolding;
    float BridgeSpeed => tutorialSpeed * Mathf.Clamp(bridgeSpeedShare, 0.2f, 1f);
    int[] L0Steps => bridgeL0 && bridgeSides != null && bridgeSides.Length > 0 ? bridgeSides : L0Sides;

    static readonly int[] L0Sides = { -1, 1, -1, 1 };
    const float SwipePixels = 50f;   // CubeRailRunner.SwipeThreshold

    CubeRailRunner runner;
    DynamicPathGenerator gen;
    CameraParentRotator rig;
    TurnFaceArrows arrows;
    TutorialUIController ui;
    TutorialRollArc arc;
    TutorialGhostRunner ghost;
    TutorialWorldFX fx;
    TutorialRewind rewind;
    TutorialStyle st;

    float fullSpeed, tutorialSpeed;
    float tutScale = 1f;
    // Guided lessons: the world stands still just before the corner until the right tap comes (never a miss loop).
    bool holding;
    const float GuidedHoldSeconds = 0.3f;
    // A run restarted from the pause screen rebuilds the path under the tutorial: it starts the lessons over.
    bool rebuilding;
    bool booted, done, teachFlip;
    Stage stage = Stage.L0;
    bool l0Done;
    int lastLogLeg = -2;

    // ---- L0
    int l0Step;
    L0Phase l0Phase;
    bool l0PromptShown;
    float l0T;

    // ---- the corner in hand
    int cornerLeg = -2;
    Hint hint;
    bool prompted, succeeded, handsOffShown;
    bool slow;
    float slowScale = 1f;   // the slow-motion factor while slow (guided: the style's slowMoScale; lighter hints: GentleSlow)
    const float GentleSlow = 0.45f;
    bool wrongWayHelp;      // this corner went the wrong way once: full help (chevrons, lane) until it is behind
    bool slowWaiting;       // the prompt came up early (promptLeadExtra): its slow motion waits for the lesson's own lead
    bool onTargetSeen;      // the runner was on the face this corner needs before any prompt (rolling off it = asked again)

    /// <summary>Game seconds the tap prompt (thumb, roll arc) comes up BEFORE the lesson's own lead; the slow motion still
    /// starts at the lead. Set by Tut313Buddy (players found the prompt came at the last moment).</summary>
    [System.NonSerialized] public float promptLeadExtra;
    /// <summary>0 = off. Otherwise the tap prompt (and the "no tap" hands-off) comes up once the runner is this far along
    /// the leg (0.5 = halfway), even if the lesson's lead would wait longer. The slow motion still starts at the lead.
    /// Set by Tut313Buddy (2026-12-04: the prompt came late).</summary>
    [System.NonSerialized] public float promptAtLegFraction;
    /// <summary>0 = off. Otherwise the tap prompt (and the "no tap" hands-off) comes up once the runner has landed and is
    /// this many cubes into the leg (2026-12-04: as soon as they are on the leg). The slow motion still waits for the lead.</summary>
    [System.NonSerialized] public float promptAfterCubes;
    /// <summary>0 = off. Otherwise the early prompt rules above (promptAfterCubes / promptAtLegFraction) wait until the corner
    /// is within this many cubes - about where it comes on screen - so on a long early leg the player first rolls freely and
    /// the prompt comes with the corner in view (2026-12-06, longer first legs). Shorter legs are unchanged.</summary>
    [System.NonSerialized] public float promptWithinCubes;
    /// <summary>The lesson speed goes up by this share of itself on each leg (0.04 = +4 % a leg), eased in over
    /// legSpeedEaseSeconds of game time. 0 = one speed for all lessons.</summary>
    [System.NonSerialized] public float legSpeedStep;
    [System.NonSerialized] public float legSpeedEaseSeconds = 1.5f;

    /// <summary>Why the last miss happened, shown as a line of text from the miss until the replayed corner is made
    /// (Tut313Buddy draws it). None while there is nothing to explain.</summary>
    public enum MissReason { None, NoTapInTime, WrongSide, TappedOnNoTap, NeededFlip }
    public MissReason LastMiss { get; private set; }
    int tapsThisCorner, missCornerLeg = -9;
    /// <summary>A miss rewinds to the start of the leg (its first cube), not just before the corner, so the whole leg
    /// - its early prompt included - is played again. Set by Tut313Buddy.</summary>
    [System.NonSerialized] public bool rewindWholeLeg;
    /// <summary>2026-12-07 user ("if you miss the legs like the 3rd or 4th leg, it restarts all the way from the start of
    /// the leg, and the camera is somewhere else - maybe do half way"): the whole-leg rewind lands about halfway along
    /// the part of the leg run before the miss (this share of it), ...</summary>
    [System.NonSerialized] public float rewindLegShare = 0.5f;
    /// <summary>... but never closer than this many cubes to where it missed, so there is time to see the corner coming.</summary>
    [System.NonSerialized] public int rewindMinCubes = 6;
    void CountTap(int dir) { if (!failing) tapsThisCorner++; }
    Filter filter = Filter.Open;
    int promptSide, targetFace, tapsWanted, tapsAccepted;
    PromptKind kind;
    float promptStart;
    int flipAlternate = 1;
    readonly Hint[] retryHint = new Hint[32];
    readonly bool[] hasRetry = new bool[32];
    readonly bool[] failedOnLeg = new bool[32];
    readonly int[] missesOnLeg = new int[32];
    Transform failCube;

    // ---- input
    struct Finger { public bool active; public Vector2 start; }
    readonly Finger[] fingers = new Finger[10];
    float lastOpenTapTime = -10f, lastAcceptedTime = -10f;
    int lastOpenTapDir, lastAcceptedDir;
    float LastTapTime => Mathf.Max(lastOpenTapTime, lastAcceptedTime);

    // ---- safety nets (a player who never gets it, or never does anything, is never stuck)
    int totalMisses;
    float holdIdle;          // real seconds the world has stood still at a guided corner with no tap
    float lastRewoundTime = -10f;
    float activeSeconds;
    bool giveUpPending;
    bool hudHidden;
    int quickFails;          // misses that came almost at once after a rewind (the rewind landed in a miss)
    int promptNeed;          // the taps the prompt on screen was worked out for
    const int AutoplayAfterMisses = 3;    // this many misses on one corner: the tutorial plays the roll itself
    const int GiveUpAfterMisses = 12;     // this many in all: hand over early
    const float GiveUpAfterSeconds = 480f;

    // ---- miss + rewind
    bool failing, flashLane;
    float failT, failCornerTime;
    int failLeg;

    // ---- obstacle (L7)
    bool obstacleBuilt;
    int safeSide;
    Segment obstacleLeg;
    int obstacleIdx;
    Vector3 obstacleCentre, obstacleLegDir;
    Transform obstacleHost;
    readonly List<Transform> obstacleBlocks = new List<Transform>();
    readonly List<Renderer> obstacleRenderers = new List<Renderer>();
    Vector3 obstacleBaseScale;
    bool obstacleFading;
    float blockPulseT = -1f;

    // ---- after the hand-over
    float handoverTime = -1f;
    bool deathWatch, wasGameOver;

    /// <summary>True while a tutorial is in charge of the scene (other systems stay quiet).</summary>
    public static bool Running { get; private set; }

    // ------------------------------------------------------------------ boot

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void OnLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Spawn(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => Spawn(s);

    static void Spawn(Scene s)
    {
        if (FindFirstObjectByType<TutorialManager>() != null) return;
        var g = FindFirstObjectByType<DynamicPathGenerator>();
        bool checkbox = g != null && g.tutorialInThisScene;
        bool byName = System.Array.IndexOf(BootScenes, s.name) >= 0;
        if (!byName && !checkbox) return;

        // 3.14: the 3.13 guide (arrows, pace, coins, practice, "YOU'RE READY!") is added at run time, BEFORE this
        // manager wakes up (it reads the guide's camera side in its Awake).
        Tut313Buddy.AutoAdd(s);

        var go = new GameObject("TutorialManager");
        // The tutorial scene itself and checkbox scenes also get the first-encounter hints. There is no replay:
        // the tutorial is played once, at the very start of the game.
        if (checkbox || s.name == SceneName)
            go.AddComponent<FirstEncounterHints>().enableFirstEncounterHints = true;
        go.AddComponent<TutorialManager>();
    }

    public static bool Completed => PlayerPrefs.GetInt(PrefKey, 0) == 1;

    // Statics survive between plays in the editor (domain reload off): start every play clean.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Running = false; TutorialHud.Alpha = 1f; }

    // Awake runs before the generator's Start, so flagging it here makes its very first GenerateNewPath lay the
    // scripted opening, and the camera's first plan already uses the locked yaw.
    void Awake()
    {
        if (Completed) { done = true; return; }

        gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner = FindFirstObjectByType<CubeRailRunner>();
        if (gen == null || runner == null) { done = true; return; }
        // A start from a later checkpoint (menu) is not the place for the first-run lessons; they wait for a run start.
        if (gen.checkpointStartPortal > 0) { done = true; return; }

        st = TutorialStyle.Active;
        rig = FindFirstObjectByType<CameraParentRotator>();
        gen.tutorialActive = true;
        Running = true;
        TutorialHud.Alpha = 0f;
        hudHidden = true;
        TutorialTelemetry.Reset();
        // TutorialCompleted is saved at the hand-over (or by the safety net), never cleared by the game: a player
        // who quits half way through gets the lessons on the next start, one who finished never sees them again.
        activeSeconds = 0f;

        // One camera yaw for the whole tutorial: the opening heading, turned by the rig's isometric offset (the leg
        // runs away up the screen). The generator pins every zone to it and plans the left/right lessons against it.
        Vector3 h = gen.firstCube != null ? gen.firstCube.forward : Vector3.forward;
        h.y = 0f;
        if (h.sqrMagnitude < 0.01f) h = Vector3.forward;
        float headingYaw = Mathf.Round(Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg / 90f) * 90f;
        // With a Tut313Buddy guide the lessons are watched from the rig's other standard diagonal (heading - offset), so
        // the first lessons' faces face the camera. (The 3.13 scene's Tut313LessonView does the same; a guide added at
        // run time - 3.14 - has none, and a component added at run time would start too late.)
        var guide = FindFirstObjectByType<Tut313Buddy>();
        float yawSide = guide != null && guide.lessonViewFromRight ? -1f : 1f;
        gen.tutorialViewYaw = Mathf.Repeat(headingYaw + yawSide * (rig != null ? rig.isoYawOffset : 45f), 360f);
        // A per-leg camera plan (Tut313Buddy): the opening shot is already the first leg's planned angle.
        if (gen.tutorialPlanYaws != null && gen.tutorialPlanYaws.Length > 0)
            gen.tutorialViewYaw = Mathf.Repeat(headingYaw + gen.tutorialPlanYaws[0], 360f);
        gen.tutorialViewTilt = rig != null ? rig.isometricTiltX : 35.264f;
    }

    IEnumerator Start()
    {
        if (done) { Destroy(this); yield break; }

        arrows = gen.GetComponent<TurnFaceArrows>();
        TutorialStyle.GuidanceOverride = arrows != null ? arrows.arrowColor : (Color?)null;

        // Always a fresh prompt canvas (an old hand-built one, if any, is switched off).
        foreach (var old in FindObjectsByType<TutorialUIController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            old.gameObject.SetActive(false);
        ui = TutorialUIController.Build();
        arc = gameObject.AddComponent<TutorialRollArc>();
        arc.Init(runner);
        ghost = gameObject.AddComponent<TutorialGhostRunner>();
        ghost.Init(runner);
        fx = gameObject.AddComponent<TutorialWorldFX>();
        fx.Init();
        rewind = gameObject.AddComponent<TutorialRewind>();
        rewind.Init(runner, rig);

        yield return null;   // let every Start (generator, runner, camera) finish

        fullSpeed = runner.forwardSpeed;
        tutorialSpeed = fullSpeed * tutorialSpeedFactor;
        runner.TapTaken += CountTap;

        // Control scheme of the game this hands over to (this scene): the tutorial teaches exactly that.
        DifficultyProfile p = runner.Profile;
        bool fair = p != null && p.fairInput;
        teachFlip = fair ? p.doubleTapFlip : !runner.screenAxisControls;
        bool onDown = fair && p.fireOnTouchDown;
        Debug.Log("[Tutorial] control scheme: tap the left/right half to roll; the opposite face = " +
                  (teachFlip ? "double tap the same half (flip)" : "two taps on the same half") +
                  "; taps fire on " + (onDown ? "touch-down" : "lift") +
                  "; camera-relative " + runner.cameraRelativeControls + ", screen-axis " + runner.screenAxisControls +
                  ", flip remap " + runner.flipRemapsControls + ", profile " + (p != null ? p.name : "none") +
                  ", saved mode " + ControlSettings.Mode + " (tap mode is forced while the tutorial runs).");

        runner.forceTapMode = true;
        runner.suppressGameOver = true;
        runner.tutorialInputFilter = FilterInput;
        runner.tutorialOwnsTouch = true;
        if (arrows != null)
        {
            arrows.tutorialMode = true;
            arrows.tutorialSettings = st.chevrons;
            arrows.tutorialBoost = 0f;
        }

        if (gen.TutorialSegment(0) == null) gen.BeginTutorialPath();
        StartAttempt(false);
        booted = true;
    }

    void OnDestroy()
    {
        if (runner != null) runner.TapTaken -= CountTap;
        RestoreTime();
        // Leaving the scene at any point (MENU on the pause screen, the app being closed, even before Start ran or
        // during the hand-over's fade-in): the next scene gets the HUD fully shown and no tutorial flagged as running.
        if (hudHidden || !done) TutorialHud.Alpha = 1f;
        if (!done) Running = false;
        if (runner != null && !done)
        {
            runner.tutorialInputFilter = null;
            runner.tutorialOwnsTouch = false;
            runner.suppressGameOver = false;
            runner.forceTapMode = false;
        }
        TutorialStyle.GuidanceOverride = null;
        DestroyObstacle();
    }

    void OnDisable() { if (!done) RestoreTime(); }

    // ------------------------------------------------------------------ attempts

    void StartAttempt(bool regenerate)
    {
        slow = false;
        slowWaiting = false;
        onTargetSeen = false;
        RestoreTime();
        ui.Hide();
        arc.HideAll();
        ghost.Hide();
        DestroyObstacle();
        obstacleBuilt = false;
        obstacleLeg = null;
        cornerLeg = -2;
        filter = Filter.Open;
        failing = false;
        prompted = succeeded = handsOffShown = false;
        ui.HandsOff(false);

        if (regenerate)
        {
            gen.BeginTutorialPath();          // rebuilds the path and re-places the runner on firstCube
            runner.ResetForTutorial();
            if (rig != null) rig.SnapToPlayerZone();
            rewind.Clear();
        }

        runner.BeginRun();
        if (l0Done)
        {
            stage = Stage.Lessons;
            runner.forwardSpeed = tutorialSpeed;
            ui.SetRest(false, seamCorners > 0);   // the lessons start over on leg 0: the seam is back for its corners
        }
        else
        {
            stage = Stage.L0;
            l0Step = 0;
            l0Phase = L0Phase.Prompt;
            l0PromptShown = false;
            l0T = 0f;
            runner.forwardSpeed = 0f;
            ui.SetRest(true, true);
            TutorialTelemetry.LessonStart(Lesson.L0_Halves.ToString());
        }
    }

    void FullRebuild(string why)
    {
        Debug.Log("[Tutorial] rebuild: " + why);
        StartAttempt(true);
    }

    void OnRunRestarting()
    {
        rebuilding = true;
        rewind.Cancel();
        RestoreTime();
        failing = false;
        prompted = false;
        slowWaiting = false;
        filter = Filter.Silent;
        ui.Hide();
        ui.HandsOff(false);
        ui.SetRewind(false);
        arc.HideAll();
        ghost.Hide();
        DestroyObstacle();
        if (arrows != null) { arrows.tutorialBoost = 0f; arrows.tutorialLaneFlash = 0f; }
        Log("[Tutorial] run restarted from the pause screen");
    }

    void OnRunRestarted()
    {
        rebuilding = false;
        rewind.Clear();
        lastLogLeg = -2;
        StartAttempt(false);
    }

    // ------------------------------------------------------------------ per frame

    void Update()
    {
        if (!booted) return;
        if (done) { TickAfterHandoff(); return; }

        // Restart from the pause screen: the runner rebuilds the path (scripted again, the generator is still in
        // tutorial mode); once it is back up the lessons start over on the new path.
        if (runner.IsRebuilding)
        {
            if (!rebuilding) OnRunRestarting();
            return;
        }
        if (rebuilding) OnRunRestarted();

        EaseTime();
        gen.TutorialForceZoneYaws();
        if (GamePaused) { ForgetFingers(); return; }
        ReadTouches();

        if (rewind.Playing) return;
        holding = false;   // TickCorner / TickObstacle set it again while a guided prompt waits at the corner
        if (failing) { TickFail(); return; }
        if (stage == Stage.L0) { TickL0(); return; }

        // Safety net: something has gone round too many times (or the lessons have simply run far too long - only
        // time actually playing counts: not the pause screen, the app in the background or a guided corner waiting).
        if (!holding) activeSeconds += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (!giveUpPending && (totalMisses >= GiveUpAfterMisses || activeSeconds > GiveUpAfterSeconds))
        {
            giveUpPending = true;
            Log("[Tutorial] safety net armed (misses " + totalMisses + ", " + activeSeconds.ToString("0") + " s): hand-over at the next safe moment");
        }
        // The hand-over itself waits for a moment the runner is safely on the track (never mid-air or at the edge).
        if (giveUpPending && runner.FlyingSeconds <= 0f && !runner.IsRevolving && SafeToHandOver())
        {
            Log("[Tutorial] safety net: handing over early");
            Handoff();
            return;
        }

        if (runner.FlyingSeconds > CubeRailRunner.FailFlyingSeconds) { BeginFail("missed the corner"); return; }

        Segment seg = gen.PlayerSegment;
        int leg = gen.TutorialLegOf(seg);
        if (leg != lastLogLeg) { OnLegChanged(lastLogLeg, leg); lastLogLeg = leg; }
        if (leg < 0) return;

        if (leg < gen.TutorialLegCount - 1) TickCorner(seg, leg);
        else if (obstacleLesson) TickObstacle(seg, leg);
        else TickFinalLeg();
    }

    void LateUpdate()
    {
        UpdateObstacleScale();
    }

    // Slow motion eases down (a breath, not a pause) and snaps back up; the miss plays at failTimeScale; the
    // rewind and the guided hold freeze the world. The factor goes through TimeScaleMixer (its own source), so the
    // pause screen and the game's other time effects still stack on top instead of being overwritten every frame.
    void EaseTime()
    {
        float target = rewind.Playing || holding ? 0f : failing ? st.failTimeScale : slow ? slowScale : 1f;
        float now = tutScale;
        if (target <= 0f) now = 0f;
        else if (target < now)
            now = Mathf.Max(target, now - (1f - st.slowMoScale) / Mathf.Max(0.01f, st.slowMoEaseSeconds) * Time.unscaledDeltaTime);
        else now = target;
        tutScale = now;
        TimeScaleMixer.Set(TimeScaleMixer.Source.Tutorial, now);
    }

    void RestoreTime()
    {
        tutScale = 1f;
        holding = false;
        TimeScaleMixer.Set(TimeScaleMixer.Source.Tutorial, 1f);
    }

    // The pause screen (MainScene prop camera 3.6+) is up: the tutorial stands still and reads no fingers.
    bool GamePaused => TimeScaleMixer.Get(TimeScaleMixer.Source.Pause) <= 0.0001f || runner.pauseInput;

    // ------------------------------------------------------------------ input

    // The tutorial reads every finger itself (CubeRailRunner.tutorialOwnsTouch) with the game's own rule - a tap
    // fires on lift (on touch-down with a fair-input DifficultyProfile), a swipe past 50 px goes its way - and feeds
    // it through SimulateTap, so the filter below sees exactly the taps the game would.
    void ReadTouches()
    {
        // The quiet opening (3.15): no finger counts, not even one that lifts after it (no ripple either).
        if (TutorialQuietCurtain.Blocking) { ForgetFingers(); return; }
        DifficultyProfile p = runner.Profile;
        bool onDown = p != null && p.fairInput && p.fireOnTouchDown;
        int n = Input.touchCount;
        for (int i = 0; i < n; i++)
        {
            Touch t = Input.GetTouch(i);
            int id = Mathf.Clamp(t.fingerId, 0, fingers.Length - 1);
            switch (t.phase)
            {
                case TouchPhase.Began:
                    if (Blocked(t.position)) { fingers[id].active = false; break; }   // the pause button owns it
                    fingers[id].active = true;
                    fingers[id].start = t.position;
                    ui.TouchRipple(t.position);
                    if (onDown) Fire(t.position.x > Screen.width * 0.5f ? 1 : -1);
                    break;
                case TouchPhase.Ended:
                    if (fingers[id].active && !onDown) Fire(DirOf(fingers[id].start, t.position));
                    fingers[id].active = false;
                    break;
                case TouchPhase.Canceled:
                    // The OS took the touch away (a call, the notification shade, the app going to the background,
                    // a palm): not a tap.
                    fingers[id].active = false;
                    break;
            }
        }
#if UNITY_EDITOR
        // Editor convenience: the mouse plays the part of one finger.
        if (n == 0)
        {
            if (Input.GetMouseButtonDown(0) && !Blocked(Input.mousePosition))
            {
                fingers[0].active = true;
                fingers[0].start = Input.mousePosition;
                ui.TouchRipple(Input.mousePosition);
                if (onDown) Fire(Input.mousePosition.x > Screen.width * 0.5f ? 1 : -1);
            }
            else if (Input.GetMouseButtonUp(0) && fingers[0].active)
            {
                if (!onDown) Fire(DirOf(fingers[0].start, Input.mousePosition));
                fingers[0].active = false;
            }
        }
#endif
    }

    bool Blocked(Vector2 pos) => runner.touchBlocker != null && runner.touchBlocker(pos);

    void ForgetFingers()
    {
        for (int i = 0; i < fingers.Length; i++) fingers[i].active = false;
    }

    static int DirOf(Vector2 start, Vector2 end)
    {
        float dx = end.x - start.x;
        if (Mathf.Abs(dx) >= SwipePixels) return dx > 0f ? 1 : -1;
        return end.x > Screen.width * 0.5f ? 1 : -1;
    }

    void Fire(int dir)
    {
        if (runner.IsRunning) runner.SimulateTap(dir);
    }

    // CubeRailRunner asks about every tap (touch, keys, SimulateTap). Return false to swallow it.
    bool FilterInput(int dir)
    {
        if (done) return true;
        if (TutorialQuietCurtain.Blocking) return false;   // the quiet opening: no tap taken (keys included)
        if (failing || rewind.Playing) return false;
        float now = Time.unscaledTime;
        switch (filter)
        {
            case Filter.Silent:
                return false;

            case Filter.BlockAll:
                ui.WrongHalf(dir);
                TutorialTelemetry.WrongTap(CurrentLessonName());
                return false;

            case Filter.Prompt:
                if (dir != promptSide)
                {
                    // A tap on the other half right as the prompt appears was not an answer to it.
                    if (now - promptStart >= st.promptGraceSeconds)
                    {
                        ui.WrongHalf(dir);
                        TutorialTelemetry.WrongTap(CurrentLessonName());
                    }
                    return false;
                }
                if (stage == Stage.L0)
                {
                    if (tapsAccepted >= tapsWanted) return false;
                }
                else
                {
                    // Taken while the runner still needs it: the taps already queued must not cover the turn yet.
                    // (Counting accepted taps instead left a guided corner waiting for nothing whenever the runner
                    // had dropped one, so it was missed, rewound and missed again.)
                    int need = FacesBetween(runner.currentSideIndex, targetFace);
                    if (need == 0 || runner.QueuedInputCount >= need) return false;
                }
                // A second single tap on the same half this soon would read as a double tap (a flip).
                if (kind == PromptKind.Tap && dir == lastAcceptedDir && now - lastAcceptedTime < 0.55f) return false;
                tapsAccepted++;
                lastAcceptedDir = dir;
                lastAcceptedTime = now;
                OnPromptTap(dir);
                return true;

            default:   // Open
                lastOpenTapTime = now;
                lastOpenTapDir = dir;
                if (prompted && !succeeded && dir == promptSide) OnPromptTap(dir);
                return true;
        }
    }

    // The real tap on the prompted half: the arc sweeps round with the roll.
    void OnPromptTap(int dir)
    {
        arc.Sweep(dir);
    }

    // ------------------------------------------------------------------ helpers

    // At least a second of track ahead of the runner before its next corner, and it is already on the face it
    // needs for it (or the leg is the last scripted one): the game can take over without an instant fall.
    bool SafeToHandOver()
    {
        Segment seg = gen.PlayerSegment;
        if (seg == null) return false;
        Segment next = gen.SegmentAfter(seg);
        if (next == null) return true;
        if (runner.currentSideIndex == runner.SideFacing(next.direction)) return true;   // the corner will be taken
        return SecondsTo(LastCubePos(seg), seg.direction) > 1f;   // else a second to make the turn on its own
    }

    // Rolls between two faces of the same cube: 0, 1 or 2.
    static int FacesBetween(int from, int to) => from == to ? 0 : (from + 2) % 4 == to ? 2 : 1;

    // The face a tap on `side` rolls the runner onto, or -1.
    int MidFace(int side)
    {
        int c = runner.currentSideIndex;
        for (int k = 1; k <= 3; k += 2)
        {
            int n = (c + k) % 4;
            if (runner.TapDirectionToReach(n) == side) return n;
        }
        return -1;
    }

    // The half to prompt for the opposite face: the one whose FIRST roll passes over a face the camera can see (so
    // the player sees the move); if both (or neither) can be seen, alternate between lessons.
    int FlipSide()
    {
        Camera cam = Camera.main;
        Vector3 toCam = cam != null ? -cam.transform.forward : Vector3.up;
        int ml = MidFace(-1), mr = MidFace(1);
        bool vl = ml >= 0 && Vector3.Dot(runner.SideNormal(ml), toCam) > 0.05f;
        bool vr = mr >= 0 && Vector3.Dot(runner.SideNormal(mr), toCam) > 0.05f;
        if (vl != vr) return vl ? -1 : 1;
        flipAlternate = -flipAlternate;
        return flipAlternate;
    }

    float SecondsTo(Vector3 point, Vector3 dir)
    {
        float speed = runner.forwardSpeed;
        if (speed <= 0.01f) return float.PositiveInfinity;
        float dist = Vector3.Dot(point - runner.transform.position, dir.normalized);
        return dist / speed;
    }

    static Vector3 LastCubePos(Segment seg)
    {
        GameObject last = seg.cubes.Count > 0 ? seg.cubes[seg.cubes.Count - 1] : null;
        return last != null ? last.transform.position : seg.endPosition;
    }

    float CubeScale => runner.currentCube != null ? runner.currentCube.lossyScale.x : gen.cubeSize;

    Lesson LessonOfLeg(int leg) => leg >= 0 && leg < LessonPlan.Length ? LessonPlan[leg] : (obstacleLesson ? Lesson.L7_Obstacle : Lesson.L4_NormalCue);

    string CurrentLessonName() => stage == Stage.L0 ? Lesson.L0_Halves.ToString() : LessonOfLeg(cornerLeg).ToString();

    static Hint DefaultHint(Lesson l) => l switch
    {
        Lesson.L1_Guided => Hint.Guided,
        Lesson.L2_SeeWhatHappens => Hint.GuidedNoFilter,
        Lesson.L3_HintsFade1 => Hint.Assist,
        Lesson.L3_HintsFade2 => Hint.ChevronOnly,
        Lesson.L4_NormalCue => Hint.Normal,
        Lesson.L5_NoTap => Hint.NoTap,
        Lesson.L6_FlipGuided => Hint.FlipGuided,
        Lesson.L6_FlipReal => Hint.FlipReal,
        _ => Hint.Obstacle
    };

    // The help a corner gets after a miss there.
    static Hint RetryHint(Lesson l) => l switch
    {
        Lesson.L4_NormalCue => Hint.Assist,        // L4 repeats with L3's first hints
        Lesson.L5_NoTap => Hint.Assist,
        Lesson.L6_FlipGuided => Hint.FlipGuided,
        Lesson.L6_FlipReal => Hint.FlipGuided,
        Lesson.L7_Obstacle => Hint.Obstacle,
        _ => Hint.Guided                           // L1, L2, L3: guided, only the right tap taken
    };

    float LeadFor(Hint h) => h switch
    {
        Hint.Guided => st.l1Lead,
        Hint.GuidedNoFilter => st.l2Lead,
        Hint.Assist => st.l3AssistLead,
        Hint.ChevronOnly => st.l3ChevronLead,
        Hint.Normal => st.l3ChevronLead,
        Hint.NoTap => st.l5Lead,
        Hint.FlipGuided => st.l6Lead,
        Hint.FlipReal => st.l6Lead,
        _ => st.l7Lead
    };

    static bool IsSlow(Hint h) => h == Hint.Guided || h == Hint.GuidedNoFilter || h == Hint.FlipGuided || h == Hint.Obstacle;
    static bool IsFiltered(Hint h) => h == Hint.Guided || h == Hint.FlipGuided || h == Hint.Obstacle;
    static bool HasDimmer(Hint h) => IsSlow(h);
    static bool HasThumb(Hint h) => IsSlow(h) || h == Hint.Assist;
    static bool HasArc(Hint h) => IsSlow(h) || h == Hint.Assist || h == Hint.FlipReal;
    static bool HasGhost(Hint h) => IsSlow(h) || h == Hint.Assist;

    float ArrowBoost(Hint h) => h switch
    {
        Hint.Guided or Hint.GuidedNoFilter or Hint.FlipGuided or Hint.Obstacle => 1f,
        Hint.Assist => st.l3AssistBoost,
        Hint.ChevronOnly or Hint.FlipReal => st.l3ChevronBoost,
        _ => 0f
    };

    void SetArrows(Hint h, float secs)
    {
        if (arrows == null) return;
        arrows.tutorialSettings = st.chevrons;
        arrows.tutorialBoost = wrongWayHelp ? Mathf.Max(ArrowBoost(h), st.l3AssistBoost) : ArrowBoost(h);
        // L3's chevron-only corner: the lane shrinks back to just the chevrons as the runner closes in.
        arrows.tutorialLaneScale = h == Hint.ChevronOnly && !wrongWayHelp
            ? Mathf.Clamp01((secs - 0.15f) / Mathf.Max(0.1f, st.l3ChevronLead))
            : 1f;
        // The guide line: on for the first corners (the last of them a little fainter), then gone for good.
        if (guideLineCorners >= 0)
            arrows.tutorialLaneAlpha = wrongWayHelp ? 1f   // lost on this corner: the line comes back
                                     : cornerLeg < 0 || cornerLeg >= guideLineCorners ? 0f
                                     : cornerLeg == guideLineCorners - 1 ? 0.55f : 1f;
    }

    // ------------------------------------------------------------------ L0: grip and halves

    void TickL0()
    {
        if (runner.currentCube == null) return;
        float dt = Time.unscaledDeltaTime;
        if (arrows != null) arrows.tutorialBoost = 0f;
        int[] steps = L0Steps;

        switch (l0Phase)
        {
            case L0Phase.Prompt:
            {
                if (OnBridge) BridgeRoll(dt); else runner.forwardSpeed = 0f;
                if (!l0PromptShown)
                {
                    if (runner.IsRevolving) return;
                    // The bridge: a moment of plain rolling first (once the splash has started to open and the quiet
                    // opening has brought the UI in), so the first thing the player sees is the runner on its way.
                    if (OnBridge && l0Step == 0)
                    {
                        filter = Filter.Silent;   // no stray rolls before the first prompt: L0 ends back on the top face
                        if (SplashGate.Holding || TutorialQuietCurtain.Blocking) return;
                        l0T += dt;
                        if (l0T < bridgeFirstPromptSeconds) return;
                    }
                    int side = steps[l0Step];
                    bool full = l0Step < 2;   // then once more each with lighter hints: arc + thumb, no glow
                    promptSide = side;
                    kind = PromptKind.Tap;
                    tapsWanted = 1;
                    tapsAccepted = 0;
                    promptStart = Time.unscaledTime;
                    filter = Filter.Prompt;
                    ui.SetRest(true, true);
                    ui.ShowPrompt(side, PromptKind.Tap, false, full, true);
                    arc.Show(side, TutorialRollArc.Kind.Roll90, runner.currentSideIndex, MidFace(side));
                    l0PromptShown = true;
                }
                if (tapsAccepted >= 1)
                {
                    ui.SuccessPop();
                    ui.Hide();
                    arc.Hide(promptSide);
                    fx.Sparks(runner.transform.position, CubeScale);
                    filter = Filter.Silent;
                    l0Phase = L0Phase.Pause;
                    l0T = 0f;
                }
                break;
            }

            case L0Phase.Pause:
                if (OnBridge) BridgeRoll(dt); else runner.forwardSpeed = 0f;
                l0T += dt;
                if (!runner.IsRevolving && l0T >= st.l0StepPause + 0.15f)
                {
                    l0Step++;
                    l0PromptShown = false;
                    l0T = 0f;
                    if (l0Step < steps.Length) l0Phase = L0Phase.Prompt;
                    else
                    {
                        l0Phase = L0Phase.Outro;
                        ui.HandsOff(true);   // thumbs lift
                        ui.SetRest(false, seamCorners > 0);   // the seam stays for the first corners (seamCorners)
                        outroFromSpeed = runner.forwardSpeed;
                        // The side rolls are learned: the bridge ends a little way ahead and the first corner is laid
                        // after it - the leg with a side to pick comes into view as the runner speeds up.
                        if (OnBridge) gen.TutorialBridgeRelease(runner.transform.position);
                    }
                }
                break;

            case L0Phase.Outro:
                l0T += dt;
                float k = TutorialEase.InOutCubic(l0T / Mathf.Max(0.05f, st.l0SpeedEaseSeconds));
                runner.forwardSpeed = Mathf.Lerp(outroFromSpeed, tutorialSpeed, k);
                if (l0T >= 0.5f) ui.HandsOff(false);
                if (k >= 1f)
                {
                    runner.forwardSpeed = tutorialSpeed;
                    ui.HandsOff(false);
                    filter = Filter.Open;
                    stage = Stage.Lessons;
                    l0Done = true;
                    TutorialTelemetry.LessonEnd(Lesson.L0_Halves.ToString());
                    Log("[Tutorial] L0 done, rolling");
                }
                break;
        }
    }

    // L0 on the starter bridge: the runner rolls along at the bridge's pace (eased in from the start) while the bridge keeps
    // growing ahead of it. Only at its longest (a player who does nothing for a long while) does the runner ease to a stop a
    // few cubes before its end and wait there for the tap, as L0 always did.
    void BridgeRoll(float dt)
    {
        float ahead = gen.TutorialBridgeTick(runner.transform.position);
        // Under the splash (a new player's first start) it waits: it sets off as the splash opens.
        float want = SplashGate.Holding ? 0f : BridgeSpeed * Mathf.Clamp01((ahead - 5f) / 8f);
        runner.forwardSpeed = Mathf.MoveTowards(runner.forwardSpeed, want, BridgeSpeed * dt / 0.6f);
    }

    // ------------------------------------------------------------------ L1-L6: the corners

    void OnLegChanged(int prevLeg, int leg)
    {
        Log("[Tutorial] on leg " + leg + " side=" + runner.currentSideIndex);
        // The centre seam: on through the first seamCorners corners (leg 0 ends at the first one), then it fades. A
        // rewind to an earlier leg brings it back.
        if (leg >= 0) ui.SetRest(false, leg < seamCorners);
        if (prevLeg < 0 || prevLeg >= LessonPlan.Length) return;

        Lesson l = LessonPlan[prevLeg];
        TutorialTelemetry.LessonEnd(l.ToString());
        if (l == Lesson.L2_SeeWhatHappens && !failedOnLeg[prevLeg]) TutorialTelemetry.L2(true);
        if (l == Lesson.L4_NormalCue) TutorialTelemetry.L4(!failedOnLeg[prevLeg]);

        // L5 (no tap): praised once the corner is behind.
        if (hint == Hint.NoTap && handsOffShown)
        {
            ui.HandsOff(false);
            Success();
        }
        if (prompted && !succeeded) EndPrompt(false);
        filter = Filter.Open;
        slow = false;
    }

    void BeginCorner(Segment seg, int leg)
    {
        if (leg != missCornerLeg) LastMiss = MissReason.None;   // a new corner: the old explanation goes
        cornerLeg = leg;
        tapsThisCorner = 0;
        wrongWayHelp = false;
        prompted = succeeded = handsOffShown = false;
        slow = false;
        slowWaiting = false;
        onTargetSeen = false;
        filter = Filter.Open;
        tapsAccepted = 0;
        Lesson l = LessonOfLeg(leg);
        hint = leg < hasRetry.Length && hasRetry[leg] ? retryHint[leg] : DefaultHint(l);
        gen.TutorialSnapshotCoins(seg, gen.SegmentAfter(seg));
        TutorialTelemetry.LessonStart(l.ToString());
        ui.Hide();
        arc.HideAll();
        ghost.Hide();
        Log("[Tutorial] corner " + leg + " lesson " + l + " hint " + hint);
    }

    void TickCorner(Segment seg, int leg)
    {
        if (leg != cornerLeg) BeginCorner(seg, leg);
        TickLegSpeed(leg);

        Segment next = gen.TutorialSegment(leg + 1) ?? gen.SegmentAfter(seg);
        if (next == null) return;
        int target = runner.SideFacing(next.direction);
        int cur = runner.currentSideIndex;
        int taps = cur == target ? 0 : (cur + 2) % 4 == target ? 2 : 1;
        float secs = SecondsTo(LastCubePos(seg), seg.direction);
        SetArrows(hint, secs);

        if (prompted)
        {
            if (!succeeded && cur == target) { Success(); EndPrompt(true); }
            else
            {
                if (succeeded && cur != target) ReAsk();   // got there, then rolled off again: asked again
                if (!succeeded) { RefreshPrompt(target); LateSlow(secs); }
                UpdateHold(secs, cur == target);
            }
            return;
        }

        if (hint == Hint.NoTap)
        {
            if (taps == 0)
            {
                if (Settled) onTargetSeen = true;
                if (!handsOffShown && (secs <= st.l5Lead || PromptPointPassed(seg)))
                {
                    handsOffShown = true;
                    ui.HandsOff(true);          // no tap: both thumbs lift
                    filter = Filter.BlockAll;   // taps are held back, with the wrong-half nudge
                }
                return;
            }
            // The runner is off the turn face after all: help it back instead.
            if (handsOffShown) { ui.HandsOff(false); handsOffShown = false; filter = Filter.Open; }
            hint = Hint.Assist;
        }

        if (taps == 0) { if (Settled) onTargetSeen = true; return; }   // already on the turn face: nothing to say
        if (secs <= LeadFor(hint) + promptLeadExtra || PromptPointPassed(seg))
        {
            StartPrompt(target, taps, secs);
            // It was on the right face and has rolled off it: not a lesson step but a slip - asked again with full help
            // (RefreshPrompt reads any distance from need 0 as the wrong way: thumb, roll arc, gentle slow motion).
            if (onTargetSeen) promptNeed = 0;
        }
    }

    // The runner has landed on this leg and is promptAfterCubes into it, or promptAtLegFraction of the way along.
    bool PromptPointPassed(Segment seg)
    {
        if (seg == null || seg.cubes.Count < 2 || runner.FlyingSeconds > 0f || runner.IsRevolving) return false;
        // Never while the camera is still turning to this leg's angle: the halves would read the old view.
        if (rig != null && rig.ModeRotating) return false;
        float cs = Mathf.Max(0.01f, gen.cubeSize);
        float left = Vector3.Dot(LastCubePos(seg) - runner.transform.position, seg.direction.normalized) / cs;
        // The starter bridge (3.15): its corner comes into view at the end of the long straight - prompted once it is near.
        if (bridgeL0 && gen.TutorialBridgeGrown && seg == gen.TutorialSegment(0)) return left <= bridgeCornerPromptCubes;
        float done = seg.cubes.Count - 1 - left;
        if (promptWithinCubes > 0f && left > promptWithinCubes) return false;   // a long leg: the corner is not in view yet
        if (promptAfterCubes > 0f && done >= promptAfterCubes) return true;
        return promptAtLegFraction > 0f && left <= seg.cubes.Count * (1f - promptAtLegFraction);
    }

    // Each lesson leg a little faster than the one before (legSpeedStep), eased in.
    void TickLegSpeed(int leg)
    {
        if (legSpeedStep <= 0f || leg < 0 || runner.forwardSpeed <= 0.01f || tutorialSpeed <= 0f) return;
        float want = tutorialSpeed * (1f + legSpeedStep * leg);
        float rate = tutorialSpeed * legSpeedStep / Mathf.Max(0.05f, legSpeedEaseSeconds);
        runner.forwardSpeed = Mathf.MoveTowards(runner.forwardSpeed, want, rate * Time.deltaTime);
    }

    // The runner sits still on a face: not rolling, not in the air, nothing queued.
    bool Settled => !runner.IsRevolving && runner.FlyingSeconds <= 0f && runner.QueuedInputCount == 0;

    // The prompt came up early (promptLeadExtra): its slow motion starts at the lesson's own lead.
    void LateSlow(float secs)
    {
        if (slowWaiting && secs <= LeadFor(hint)) { slowWaiting = false; slow = true; }
    }

    // The runner made it onto the face the corner needs, then left it (a stray tap, a flip too many). Once its rolls
    // have played out the corner is asked for again, as after a wrong way: thumb, roll arc, gentle slow motion, and a
    // guided corner's hold comes back (the world waits until it is on the face again).
    void ReAsk()
    {
        if (runner.QueuedInputCount > 0 || runner.IsRevolving) return;
        if (Time.unscaledTime - LastTapTime < 0.3f) return;   // a double tap may still be on its way
        succeeded = false;
        promptNeed = 0;
        Log("[Tutorial] rolled off the face it needs: asking again");
    }

    void StartPrompt(int target, int taps, float secs = 0f)
    {
        prompted = true;
        succeeded = false;
        targetFace = target;
        tapsAccepted = 0;
        holdIdle = 0f;
        PromptFor(target, taps, out kind, out promptSide);
        promptNeed = taps;
        tapsWanted = kind == PromptKind.Tap ? 1 : 2;
        promptStart = Time.unscaledTime;

        bool wantSlow = IsSlow(hint) || hint == Hint.Assist;
        slowScale = IsSlow(hint) ? st.slowMoScale : GentleSlow;   // a lighter slow-down where the hints start to fade
        slowWaiting = wantSlow && secs > LeadFor(hint);            // shown early: the slow motion waits for the lead
        slow = wantSlow && !slowWaiting;
        filter = IsFiltered(hint) ? Filter.Prompt : Filter.Open;
        // A correct tap a moment BEFORE the prompt appeared still counts.
        if (filter == Filter.Prompt && lastOpenTapDir == promptSide && Time.unscaledTime - lastOpenTapTime <= st.promptGraceSeconds)
            tapsAccepted = 1;

        if (HasThumb(hint)) ui.ShowPrompt(promptSide, kind, HasDimmer(hint), true, true);
        else ui.Hide();
        if (HasArc(hint))
        {
            TutorialRollArc.Kind ak = kind == PromptKind.Tap ? TutorialRollArc.Kind.Roll90 : kind == PromptKind.DoubleTap ? TutorialRollArc.Kind.Flip180 : TutorialRollArc.Kind.TwoRolls;
            arc.Show(promptSide, ak, runner.currentSideIndex, MidFace(promptSide));
        }
        if (HasGhost(hint)) ghost.Show(target);
        Log("[Tutorial] prompt " + hint + " " + kind + " side=" + promptSide + " face " + runner.currentSideIndex + "->" + target);
    }

    // True once the corner in hand teaches the opposite face (L6 and the obstacle); before that a face two rolls
    // away (after a wrong tap) is asked for one single tap at a time, never as a flip the player has not met yet.
    bool LessonTeachesFlip => cornerLeg >= 0 && (cornerLeg >= gen.CornerTaps.Length || gen.CornerTaps[cornerLeg] == 2);

    // What to ask for, from the runner's face right now: the kind of tap and the half of the screen.
    void PromptFor(int target, int need, out PromptKind k, out int side)
    {
        if (need <= 1)
        {
            k = PromptKind.Tap;
            // Asked of the runner itself (the same mapping as a real tap): left/right are locked per leg.
            side = runner.TapDirectionToReach(target);
        }
        else
        {
            k = LessonTeachesFlip ? (teachFlip ? PromptKind.DoubleTap : PromptKind.TwoTaps) : PromptKind.Tap;
            side = FlipSide();
        }
        if (side == 0) side = promptSide != 0 ? promptSide : 1;
    }

    // The runner is not where the prompt on screen was worked out for (a wrong tap in a lesson that takes every
    // tap, half of a flip played, a dropped tap): once everything has played out, ask again from where it is now.
    // Before this the prompt kept pointing at the half worked out when it first appeared, which then sent the
    // player to the other side of the track.
    void RefreshPrompt(int target)
    {
        if (runner.QueuedInputCount > 0 || runner.IsRevolving) return;
        if (Time.unscaledTime - LastTapTime < 0.3f) return;   // a double tap may still be on its way
        int need = FacesBetween(runner.currentSideIndex, target);
        if (need == 0) return;

        int side;
        PromptKind k;
        if (need == promptNeed)
        {
            if (need != 1) return;   // still the same two rolls away: the prompt on screen stands
            k = PromptKind.Tap;
            side = runner.TapDirectionToReach(target);
            if (side == 0 || (side == promptSide && kind == PromptKind.Tap)) return;
        }
        else PromptFor(target, need, out k, out side);

        // Rolled the wrong way (further from the face than before, or onto a face that now wants the other half):
        // whatever the lesson, the player is lost - slow the world down and show everything again: the half to tap,
        // the roll, and the ghost on the exact face to be on.
        bool wrongWay = need >= promptNeed;
        if (wrongWay) wrongWayHelp = true;
        promptNeed = need;
        kind = k;
        promptSide = side;
        tapsAccepted = 0;
        tapsWanted = k == PromptKind.Tap ? 1 : 2;
        promptStart = Time.unscaledTime;
        if (wrongWay)
        {
            if (!slow) { slow = true; slowScale = GentleSlow; }
            slowWaiting = false;
            ui.ShowPrompt(promptSide, kind, HasDimmer(hint), true, true);
            ghost.Show(target);
            if (arrows != null) arrows.tutorialBoost = Mathf.Max(arrows.tutorialBoost, st.l3AssistBoost);
            arc.HideAll();
            TutorialRollArc.Kind wk = kind == PromptKind.Tap ? TutorialRollArc.Kind.Roll90 : kind == PromptKind.DoubleTap ? TutorialRollArc.Kind.Flip180 : TutorialRollArc.Kind.TwoRolls;
            arc.Show(promptSide, wk, runner.currentSideIndex, MidFace(promptSide));
            Log("[Tutorial] wrong way: full help, slow motion, ghost on face " + target);
        }
        else if (HasThumb(hint)) ui.ShowPrompt(promptSide, kind, HasDimmer(hint), true, true);
        if (!wrongWay && HasArc(hint))
        {
            arc.HideAll();
            TutorialRollArc.Kind ak = kind == PromptKind.Tap ? TutorialRollArc.Kind.Roll90 : kind == PromptKind.DoubleTap ? TutorialRollArc.Kind.Flip180 : TutorialRollArc.Kind.TwoRolls;
            arc.Show(promptSide, ak, runner.currentSideIndex, MidFace(promptSide));
        }
        Log("[Tutorial] re-prompt " + kind + " side=" + promptSide + " face " + runner.currentSideIndex + "->" + target + " (" + need + " to go)");
    }

    // Guided prompts (only the right tap is taken) never let the corner go by: just before it the world stands
    // still until the runner is really on the face it needs (not merely until enough taps were taken - a tap the
    // runner dropped used to release the hold and send the player round the same miss forever). Released while
    // a taken tap is still to be played or the roll is under way, so each roll plays out before it waits again.
    void UpdateHold(float secs, bool onTarget)
    {
        holding = !succeeded && !onTarget && IsFiltered(hint)
                  && secs <= GuidedHoldSeconds && runner.QueuedInputCount == 0 && !runner.IsRevolving
                  && Time.unscaledTime - LastTapTime > 0.25f;
        if (!holding) { holdIdle = 0f; return; }

        holdIdle += Time.unscaledDeltaTime;
        // Waiting with no tap: the prompt is shown afresh now and then so it never just sits there.
        if (holdIdle >= 4f)
        {
            holdIdle = 0f;
            if (HasThumb(hint)) ui.ShowPrompt(promptSide, kind, HasDimmer(hint), true, true);
            if (arrows != null) arrows.Burst(0.6f);
        }
        // This corner has been missed again and again: the tutorial plays the roll itself and moves on.
        int leg = cornerLeg;
        if (leg >= 0 && leg < missesOnLeg.Length && missesOnLeg[leg] >= AutoplayAfterMisses && holdIdle > 0.6f)
        {
            Log("[Tutorial] autoplay on corner " + leg + " after " + missesOnLeg[leg] + " misses");
            holdIdle = 0f;
            Fire(promptSide);
        }
    }

    void EndPrompt(bool success)
    {
        slow = false;
        slowWaiting = false;
        filter = Filter.Open;
        ui.Hide();
        arc.HideAll();   // a sweep in flight still finishes
        if (success) ghost.Flash(); else ghost.Hide();
    }

    // Small and quick: the chevrons flare, 10-14 sparks in the success colour, a light tap of haptics.
    void Success()
    {
        succeeded = true;
        LastMiss = MissReason.None;   // made it this time: nothing left to explain
        ui.SuccessPop();
        fx.Sparks(runner.transform.position, CubeScale);
        if (arrows != null) arrows.Burst(1f);
        Haptics.LightImpact();
    }

    // ------------------------------------------------------------------ L7: the obstacle

    void TickObstacle(Segment seg, int leg)
    {
        if (leg != cornerLeg) BeginCorner(seg, leg);
        if (!obstacleBuilt) BuildObstacle(seg);
        if (obstacleLeg != seg) return;
        if (arrows != null) arrows.tutorialBoost = 0f;

        // Flip done (the runner is on the open face): hand over.
        if (runner.currentSideIndex == safeSide)
        {
            if (prompted && !succeeded) { Success(); EndPrompt(true); }
            Handoff();
            return;
        }

        // Ran into it.
        float along = Vector3.Dot(runner.transform.position - obstacleCentre, obstacleLegDir) / Mathf.Max(0.01f, gen.cubeSize);
        if (along > -0.85f) { BeginFail("hit the obstacle"); return; }

        float secs = SecondsTo(obstacleCentre, obstacleLegDir);
        if (prompted || secs > LeadFor(hint) + promptLeadExtra)
        {
            if (prompted) { RefreshPrompt(safeSide); LateSlow(secs); DrawOpenLane(); UpdateHold(secs, false); }
            return;
        }

        int cur = runner.currentSideIndex;
        int taps = (cur + 2) % 4 == safeSide ? 2 : 1;
        StartPrompt(safeSide, taps, secs);
        blockPulseT = 0f;   // the red blocks pulse once
        DrawOpenLane();
    }

    // No obstacle lesson: the runner has come round the last lesson corner onto the long final leg - that is the hand-over
    // ("YOU'RE READY!", the speed ramps up, the game carries on from here).
    void TickFinalLeg()
    {
        if (runner.FlyingSeconds > 0f || runner.IsRevolving) return;
        if (prompted && !succeeded) EndPrompt(true);
        Handoff();
    }

    // The open face's lane, from a few cubes before the blocks to just past them.
    void DrawOpenLane()
    {
        if (obstacleHost == null) return;
        float cs = gen.cubeSize;
        Vector3 safeDir = obstacleHost.TransformDirection(SideLocal(safeSide));
        Vector3 start = obstacleCentre + safeDir * (cs * 0.5f + 0.02f * cs) - obstacleLegDir * (cs * 4.5f);
        float pulse = TutorialUIController.Pulse(kind);
        fx.Strip(start, safeDir, obstacleLegDir, cs * st.chevrons.laneWidth, cs * 7f, 1.6f * pulse, st.Guidance);
    }

    void BuildObstacle(Segment seg)
    {
        obstacleBuilt = true;
        obstacleLeg = seg;
        obstacleIdx = Mathf.Clamp(obstacleCubeIndex, 4, Mathf.Max(4, seg.cubes.Count - 6));
        GameObject hostGo = seg.cubes[obstacleIdx];
        if (hostGo == null || gen.cubePrefab == null) { obstacleLeg = null; return; }

        Transform host = hostGo.transform;
        obstacleHost = host;
        obstacleLegDir = seg.direction;
        obstacleCentre = host.position;

        // Sides are numbered like the runner's: 0 top, 1 right, 2 bottom, 3 left (in the cube's own frame).
        int mine = runner.currentSideIndex;
        safeSide = (mine + 2) % 4;

        obstacleBaseScale = gen.cubePrefab.transform.localScale * 0.85f;
        DestroyObstacle();
        obstacleFading = false;
        for (int k = 0; k < 4; k++)
        {
            if (k == safeSide) continue;
            GameObject block = Instantiate(gen.cubePrefab, host.position + host.TransformDirection(SideLocal(k)) * gen.cubeSize, host.rotation);
            block.name = "TutorialObstacle";
            block.SetActive(true);
            // No collider, ever: the runner's forward probe would take it for the next path cube.
            foreach (Collider c in block.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
            foreach (Renderer r in block.GetComponentsInChildren<Renderer>())
            {
                r.material.SetColor("_BaseColor", st.danger);
                r.material.SetColor("_Color", st.danger);
                obstacleRenderers.Add(r);
            }
            block.transform.localScale = Vector3.zero;   // grows in with its cube (see UpdateObstacleScale)
            obstacleBlocks.Add(block.transform);
        }

        // Coins along the open face, either side of the obstacle.
        Vector3 safeDir = host.TransformDirection(SideLocal(safeSide));
        int run = 0;
        for (int i = obstacleIdx - 3; i <= obstacleIdx + 3; i++)
            gen.TutorialCoin(seg, i, safeDir, run++);
        gen.TutorialSnapshotCoins(seg, gen.SegmentAfter(seg));
    }

    static Vector3 SideLocal(int side) => side switch
    {
        1 => Vector3.right,
        2 => Vector3.down,
        3 => Vector3.left,
        _ => Vector3.up
    };

    // The blocks are separate objects, so they follow their host cube's fade by scale instead of popping in or out.
    // When the lesson starts they pulse once in the danger red.
    void UpdateObstacleScale()
    {
        if (obstacleBlocks.Count == 0) return;

        float shown = 1f;
        var shading = gen != null ? gen.Shading : null;
        if (obstacleHost == null) shown = 0f;
        else if (shading != null && shading.isActiveAndEnabled) shown = shading.ShownAmount(obstacleHost.gameObject);

        if (obstacleFading) shown = 0f;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shown));

        for (int i = obstacleBlocks.Count - 1; i >= 0; i--)
        {
            Transform b = obstacleBlocks[i];
            if (b == null) { obstacleBlocks.RemoveAt(i); continue; }
            b.localScale = Vector3.MoveTowards(b.localScale, obstacleBaseScale * k, obstacleBaseScale.x * 6f * Time.unscaledDeltaTime);
            if (obstacleFading && b.localScale.x < 0.01f) { Destroy(b.gameObject); obstacleBlocks.RemoveAt(i); }
        }

        if (blockPulseT >= 0f)
        {
            blockPulseT += Time.unscaledDeltaTime / Mathf.Max(0.05f, st.popSeconds * 1.6f);
            float p = blockPulseT >= 1f ? 0f : Mathf.Sin(blockPulseT * Mathf.PI);
            if (blockPulseT >= 1f) blockPulseT = -1f;
            Color c = Color.Lerp(st.danger, new Color(Mathf.Min(1f, st.danger.r * 1.5f + 0.1f), st.danger.g * 1.2f, st.danger.b * 1.2f, 1f), p);
            foreach (Renderer r in obstacleRenderers)
            {
                if (r == null) continue;
                r.material.SetColor("_BaseColor", c);
                r.material.SetColor("_Color", c);
            }
        }
    }

    void TickObstacleCleanup()
    {
        if (obstacleBlocks.Count == 0 || obstacleLeg == null) return;
        float along = Vector3.Dot(runner.transform.position - obstacleCentre, obstacleLegDir) / Mathf.Max(0.01f, gen.cubeSize);
        if (along > 4f || gen.TutorialLegOf(gen.PlayerSegment) < 0) obstacleFading = true;
    }

    void DestroyObstacle()
    {
        foreach (Transform b in obstacleBlocks)
            if (b != null) Destroy(b.gameObject);
        obstacleBlocks.Clear();
        obstacleRenderers.Clear();
        obstacleHost = null;
    }

    // ------------------------------------------------------------------ a miss: play it out, then rewind

    void BeginFail(string why)
    {
        int leg = cornerLeg;
        Lesson l = LessonOfLeg(leg);
        Log("[Tutorial] miss on " + l + ": " + why);
        TutorialTelemetry.Retry(l.ToString());
        totalMisses++;
        quickFails = Time.time - lastRewoundTime < 0.4f ? quickFails + 1 : 0;
        if (l == Lesson.L2_SeeWhatHappens) TutorialTelemetry.L2(false);
        if (leg >= 0 && leg < failedOnLeg.Length)
        {
            failedOnLeg[leg] = true;
            hasRetry[leg] = true;
            missesOnLeg[leg]++;
            Hint h = RetryHint(l);
            // Missed it again with the lighter help: from now on it is guided (only the right tap taken, and the
            // world waits at the corner), so a player who does nothing is never sent round the same miss forever.
            if (missesOnLeg[leg] >= 2 && !IsFiltered(h)) h = Hint.Guided;
            retryHint[leg] = h;
        }

        // What to say: the lesson's own tap count says what the corner wanted.
        int[] plan = gen.CornerTaps;
        int want = plan != null && leg >= 0 && leg < plan.Length ? plan[leg] : 1;
        LastMiss = want == 0 ? MissReason.TappedOnNoTap
                 : want == 2 ? MissReason.NeededFlip
                 : tapsThisCorner == 0 ? MissReason.NoTapInTime
                 : MissReason.WrongSide;
        missCornerLeg = leg;
        Log("[Tutorial] miss reason " + LastMiss + " (taps this corner " + tapsThisCorner + ")");

        failing = true;
        slowWaiting = false;
        failT = 0f;
        failLeg = leg;
        // When it left the track (game time): the rewind lands rewindToBeforeCorner before that.
        failCornerTime = Time.time - runner.FlyingSeconds;
        // The rewind never goes back past the landing on the leg it missed on. That is the leg's FIRST cube: the
        // runner's currentCube is the cube under it, i.e. the last one at a miss, and stopping there rewound a mere
        // fraction of a second, too close to the corner to do anything, so the same miss came round forever.
        Segment missLeg = gen.TutorialSegment(leg) ?? gen.PlayerSegment;
        failCube = missLeg != null && missLeg.cubes.Count > 0 && missLeg.cubes[0] != null ? missLeg.cubes[0].transform : runner.currentCube;
        flashLane = l == Lesson.L2_SeeWhatHappens;

        slow = false;
        filter = Filter.Silent;
        ui.Hide();
        ui.HandsOff(false);
        arc.HideAll();
        ghost.Hide();
    }

    void TickFail()
    {
        failT += Time.unscaledDeltaTime;
        // L2: the lane on the face that would have worked flashes twice while the miss plays out.
        if (arrows != null)
            arrows.tutorialLaneFlash = flashLane ? 2f * Mathf.Max(0f, Mathf.Sin(failT / Mathf.Max(0.05f, st.failSeconds) * Mathf.PI * 4f)) : 0f;
        if (failT < st.failSeconds) return;

        if (arrows != null) arrows.tutorialLaneFlash = 0f;
        // The last rewinds landed the runner straight into another miss: lay the track again instead (the retry
        // hints are kept, so the corners already learned go by quickly).
        if (quickFails >= 2)
        {
            quickFails = 0;
            failing = false;
            FullRebuild("the rewind keeps landing in a miss");
            return;
        }
        ui.SetRewind(true);
        // The starter bridge (3.15) is far too long to play again whole: back to a little before its corner's prompt.
        bool bridgeLeg = bridgeL0 && failLeg == 0 && gen.TutorialBridgeGrown;
        bool wholeLeg = rewindWholeLeg && !bridgeLeg;
        float bridgeBack = (bridgeCornerPromptCubes + 3f) * gen.cubeSize / Mathf.Max(0.01f, tutorialSpeed);
        float to = wholeLeg ? failCornerTime - 60f : failCornerTime - (bridgeLeg ? bridgeBack : st.rewindToBeforeCorner);
        if (wholeLeg)
        {
            // 12-07 (user: "restarts all the way from the start of the leg"): back about halfway along what was run of
            // the leg instead - still at least rewindMinCubes of runway before the corner, never before the landing.
            float landT = rewind.LandedTime(failCube);
            if (landT >= 0f && landT < failCornerTime)
            {
                float runway = rewindMinCubes * gen.cubeSize / Mathf.Max(0.01f, tutorialSpeed);
                to = Mathf.Max(landT, Mathf.Min(Mathf.Lerp(landT, failCornerTime, rewindLegShare), failCornerTime - runway));
                Log("[Tutorial] rewind to " + (to - landT).ToString("F1") + " s into the leg (ran " + (failCornerTime - landT).ToString("F1") + " s)");
            }
        }
        float secs = wholeLeg || bridgeLeg ? Mathf.Max(st.rewindSeconds, 1f) : st.rewindSeconds;   // a longer way back: a touch longer to play
        if (!rewind.Begin(to, secs, OnRewound, failCube, wholeLeg ? 60f : bridgeLeg ? bridgeBack + 1f : -1f))
        {
            ui.SetRewind(false);
            failing = false;
            FullRebuild("no history to rewind");
        }
    }

    void OnRewound()
    {
        ui.SetRewind(false);
        failing = false;
        int restored = gen.TutorialRestoreCoins(runner.transform.position, gen.PlayerSegment);
        if (restored > 0 && gen.Coins != null) gen.Coins.currentScore = Mathf.Max(0, gen.Coins.currentScore - restored);
        cornerLeg = -2;          // the corner starts again, with its retry hint
        lastOpenTapTime = -10f;
        lastAcceptedTime = -10f;
        lastRewoundTime = Time.time;
        lastLogLeg = gen.TutorialLegOf(gen.PlayerSegment);
        // 12-07: the rig still held its after-the-miss state (focus / turn toward the corner), so the camera eased off
        // somewhere else. Carry its shot back with the runner, as the 3.12 revive does; TutorialRewind's short blend
        // then eases from the rewound frame onto it.
        if (rig != null) rig.PrepareForRevive();
        Log("[Tutorial] rewound to leg " + lastLogLeg + " side=" + runner.currentSideIndex + " (coins back: " + restored + ")");
    }

    // ------------------------------------------------------------------ L8: hand-over

    void Handoff()
    {
        if (done) return;
        done = true;
        LastMiss = MissReason.None;
        holding = false;
        failing = false;
        if (rewind != null) rewind.Cancel();
        ui.SetRewind(false);
        ui.HandsOff(false);
        Running = false;
        if (saveCompletion)   // "How to play" (menu "?") leaves the saved flag exactly as it was
        {
            PlayerPrefs.SetInt(PrefKey, 1);
            PlayerPrefs.Save();
        }

        slow = false;
        slowWaiting = false;
        RestoreTime();
        ui.Hide();
        ui.SetRest(false, false);
        arc.HideAll();
        ghost.Hide();

        runner.tutorialInputFilter = null;
        runner.forceTapMode = false;
        runner.suppressGameOver = false;
        runner.tutorialOwnsTouch = false;
        if (arrows != null)
        {
            arrows.tutorialMode = false;
            arrows.tutorialBoost = 0f;
            arrows.tutorialLaneFlash = 0f;
            arrows.tutorialLaneScale = 1f;
        }
        gen.EndTutorial();

        // A ring from the runner, a wave of light along the track ahead.
        float cs = CubeScale;
        fx.RingBurst(runner.transform.position, cs);
        fx.Sparks(runner.transform.position, cs);
        if (runner.currentCube != null)
        {
            Transform cube = runner.currentCube;
            Vector3 n = runner.SideNormal(runner.currentSideIndex);
            Vector3 start = cube.position + n * (cs * 0.52f) + cube.forward * Vector3.Dot(runner.transform.position - cube.position, cube.forward);
            fx.TrackWave(start, n, cube.forward, cs, cs);
        }
        Haptics.MediumImpact();

        handoverTime = Time.unscaledTime;
        deathWatch = true;
        wasGameOver = false;
        TutorialTelemetry.Completed();
        Log("[Tutorial] hand-over");
        StartCoroutine(RampSpeedAndHud());
    }

    IEnumerator RampSpeedAndHud()
    {
        float start = runner.forwardSpeed;
        float t = 0f;
        float total = Mathf.Max(rampSeconds, hudFadeSeconds, 0.01f);
        while (t < total)
        {
            t += Time.deltaTime;
            TutorialHud.Alpha = TutorialEase.OutCubic(t / Mathf.Max(0.01f, hudFadeSeconds));
            // Never pull the speed DOWN: the generator's own score steps may have overtaken the ramp.
            float k = TutorialEase.InOutCubic(t / Mathf.Max(0.01f, rampSeconds));
            runner.forwardSpeed = Mathf.Max(runner.forwardSpeed, Mathf.Lerp(start, fullSpeed, k));
            yield return null;
        }
        TutorialHud.Alpha = 1f;
    }

    void TickAfterHandoff()
    {
        TickObstacleCleanup();
        if (!deathWatch || runner == null) return;
        bool over = runner.IsGameOver;
        if (over && !wasGameOver) TutorialTelemetry.DeathAfterHandover();
        wasGameOver = over;
        if (Time.unscaledTime - handoverTime >= 30f)
        {
            deathWatch = false;
            TutorialTelemetry.Report("30 s after the hand-over");
        }
    }

    // ------------------------------------------------------------------ log

    public readonly List<string> events = new List<string>();
    void Log(string s) { events.Add(Time.time.ToString("0.0") + " " + s); Debug.Log(s); }

    /// <summary>For tests: the screen side the tutorial is prompting, 0 when none.</summary>
    public int WantedTap => prompted && !succeeded ? promptSide : 0;
    public bool InSlowMotion => slow;
    public bool Rewinding => failing || (rewind != null && rewind.Playing);
    /// <summary>For tests: the half the tutorial is asking for right now (L0 included), 0 when none.</summary>
    public int PromptedSide => filter == Filter.Prompt || (prompted && !succeeded) ? promptSide : 0;
    /// <summary>For tests: taps the current prompt wants (2 = the opposite face).</summary>
    public int PromptedTaps => tapsWanted;
    public bool IsDone => done;
}
