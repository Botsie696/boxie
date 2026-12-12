using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mood = Tut313BuddyRig.Mood;
using Segment = DynamicPathGenerator.Segment;

/// <summary>
/// Scene "MainScene prop camera 3.13 tutorial" only - a guide for the normal tutorial (TutorialManager and its helpers
/// are not changed: this reads them and adds to the scene). No words, no diagrams: it SHOWS the one rule the whole game
/// rests on - at a corner you have to be on the side of the beam that touches the next beam (the inside).
///
/// Two cues only, on purpose (each extra cue costs a new player attention): the tutorial's own thumb says WHERE TO
/// TAP, and this says WHERE TO BE.
///   The path     a line of glowing sky-blue dots on the safe face, from just ahead of the runner to the corner and
///                round it onto the next beam - the same face the game's own chevrons mark, so when the dots fade
///                the chevrons carry on. On a face the camera cannot see (the bottom) it shows through the beam. The
///                moment the runner gets onto that face a bright ripple runs along the dots to the buddy.
///   The buddy    a small sky-blue cube creature that WAITS AT THE CORNER on the safe face, at the end of the dots,
///                looking at the runner (worried while the runner is on another face, beckoning now and then). Once
///                the runner is on the safe face and getting close it smiles, hops round the inner edge onto the next
///                beam and walks on to the next corner - calmly, just ahead. A corner made: a spin. A miss: shocked.
///                Hidden faces: a silhouette through the track. At the very start it drops in in front of the runner.
///   Practice     after the lessons the help carries on into level 1 and steps down corner by corner (AidFor): the
///                buddy waves goodbye after a few corners, the dots fade last. Counted on the device; off from the
///                first door.
///   Either way   in the lessons, a corner that needs the opposite face takes taps on either half (round one way or
///                the other, or a double tap); the tutorial's prompt still shows one way.
///   Replay       opened from the main menu's "?" (Tut313Replay, "How to play"): the lessons run whatever the saved flag
///                says, with ONE short line at the top saying where to be (Tut313Caption - only here); when they are
///                done, "YOU'RE READY!" and back to the main menu.
///   The end      3.13 first run: after the practice corners "YOU'RE READY!", fade to black, the game scene loads.
///                3.14 (added at run time, AutoAdd; seamlessFinish): the same words pop over the running game and level 1
///                simply carries on - no freeze, no load, nothing to tap.
///   3.15         (2026-12-04, the game scene; added at run time) the side rolls are taught rolling along a starter bridge
///                that keeps growing until they are done, then the first corner comes (starterBridge). First run (a cold
///                start or RESET goes splash -> here, BossSplash): "YOU'RE READY!" over the running game and level 1 carries
///                on, no freeze (firstRunToMenu = true: black, then the journey menu instead). The
///                menu's "?" (Tut313Replay) plays level 1 here with the lessons, leaves the saved flag alone, and after
///                "YOU'RE READY!" level 1 carries on. The tutorial's legs get a wider close-call window (forgiveness).
///
/// The tutorial's see-through ghost runner is hidden (the buddy does that job). Paused: frozen. Restart / track relaid:
/// everything starts over. The only input change is the "either way" rule; time is only touched by the end card.
/// </summary>
// 1001: Awake after CheckpointRunController (1000), which sets the score mode from the scene name; still before any
// Start (the path is built in the generator's Start). LateUpdate reads the tutorial after its Update.
[DefaultExecutionOrder(1001)]
public class Tut313Buddy : MonoBehaviour
{
    [Header("Testing")]
    [Tooltip("Editor only: the tutorial (and its practice stretch) plays on every Play press in this scene. The saved 'tutorial done' flag is left as it was.")]
    public bool replayTutorialInEditor = true;

    [Header("Buddy")]
    [Tooltip("The cube buddy at the corners (with its shadow and see-through outline). Off (2026-12-02): the arrows are the cue.")]
    public bool buddy = false;
    public Color bodyColor = new Color(1f, 0.96f, 0.88f, 1f);
    public Color cheekColor = new Color(1f, 0.55f, 0.66f, 1f);
    [Tooltip("Silhouette shown through the track (bottom / back faces).")]
    public Color silhouetteColor = new Color(1f, 0.97f, 0.9f, 0.75f);
    [Tooltip("Body edge, in cubes.")]
    [Range(0.4f, 1.4f)] public float sizeCubes = 1.15f;
    [Tooltip("The runner on the safe face this close to the corner (cubes): the buddy walks on to the next corner.")]
    public float leaveCubes = 5f;
    [Tooltip("Its walking speed (cubes per second). Never slower than the runner (times 1.15), or it could not lead.")]
    public float walkCubesPerSecond = 8f;
    [Tooltip("Cubes per hop: longer = calmer steps.")]
    public float hopCubes = 0.85f;
    public bool hideGhostRunner = true;
    public bool sounds = true;

    [Header("Lesson track (2026-12-04)")]
    [Tooltip("A fixed 10-leg lesson track worked out so that at every taught corner the arrows sit on a side the camera can see and the half of the screen to tap is the side the arrows are on (the camera turns between legs to keep it so). Off = the classic 9-leg track with its obstacle.")]
    public bool cornerPlan = true;
    [Tooltip("Headings of legs 1..9 in the first leg's frame (F forward, B back, R right, L left, U up, D down). Corner taps: L R L R R, stay, flip, L, R.")]
    public string planHeadings = "LUBRULUBR";
    [Tooltip("Taps each corner needs (must match the headings; checked at start).")]
    public int[] planTaps = { 1, 1, 1, 1, 1, 0, 2, 1, 1 };
    [Tooltip("Camera yaw of each leg, degrees from the first leg's heading (one camera zone per lesson leg).")]
    public float[] planYaws = { 45f, -45f, -45f, -45f, 45f, 45f, -45f, -45f, -45f, -45f };
    [Tooltip("Cubes in each of the 10 legs (checked clear of each other). 2026-12-06 (user: the first legs came too fast, \"more exploratory\", then shorter and shorter toward the game): measured real seconds per leg ~3.9, 3.3, 2.9, 3.0, 2.2, 2.6, 1.9, 1.6, 1.7, then level 1's own ~1.35 s (was 2.7, 1.9, 1.8, 2.4, 1.7, 2.3, 1.6, 1.5, 1.9). Legs 1, 4 and 6 start with a camera turn, so they are a few cubes longer (4 and 6: +4 after the probe showed the climb at their end coming into view only ~1.5 s ahead). The last one is the \"YOU'RE READY!\" leg, where the speed comes up to the game's.")]
    public int[] planLegCubes = { 24, 40, 36, 32, 36, 27, 32, 24, 22, 30 };
    [Tooltip("Corners whose arrows get a thin guide line along the face; after these the line is gone.")]
    [Range(0, 8)] public int guideLineCorners = 2;
    [Tooltip("Legs that keep the white centre line (the screen halves); from the next leg on it is gone.")]
    [Range(0, 8)] public int centreLineLegs = 2;
    [Tooltip("The tap prompt comes up this far along each lesson leg (0.5 = halfway). 0 = only by time, as before.")]
    [Range(0f, 0.9f)] public float promptAtLegFraction = 0.5f;
    [Tooltip("The tap prompt comes up as soon as the runner is this many cubes into a lesson leg (0 = off: the halfway rule above).")]
    [Range(0f, 10f)] public float promptAfterCubes = 2.5f;
    [Tooltip("On a long leg the prompt (and the no-tap hands-off) waits until the corner is within this many cubes - about where it comes on screen - so the player first rolls freely and the prompt comes with the corner in view. 0 = off (prompt as soon as landed).")]
    [Range(0f, 60f)] public float promptCornerCubes = 26f;
    [Tooltip("Lesson speed on the first leg, as a share of the game's starting speed (replaces lessonSpeedFactor with the lesson track).")]
    [Range(0.3f, 1f)] public float planStartSpeed = 0.62f;
    [Tooltip("Each lesson leg is this much faster than the one before (0.04 = +4 % of the first leg's speed per leg).")]
    [Range(0f, 0.15f)] public float planSpeedStepPerLeg = 0.04f;
    [Tooltip("During the lessons a camera turn takes at most this long (seconds; the game's own is ~2.4). The early prompt waits for the turn, so this sets how soon it can come on a turning leg.")]
    [Range(0f, 3f)] public float planCameraTurnSeconds = 1.5f;
    [Tooltip("The same cap on the plan's last leg (2026-12-06): the turns ease from planCameraTurnSeconds on the first legs to this, toward the game's own (~2.4 s per 90 deg). 0 = planCameraTurnSeconds throughout.")]
    [Range(0f, 3f)] public float planCameraTurnSecondsLast = 2.2f;
    [Tooltip("3.15 camera K: during the first lessons the runner sits further back on the trailing side, so the next corner comes on screen sooner (same zoom and angle). Full on legs 0 .. frameFullLegs - 1, then it fades out by the last lesson leg. 0 = off.")]
    [Range(0f, 1f)] public float frameHelp = 1f;
    [Range(0, 9)] public int frameFullLegs = 4;
    [Tooltip("Camera M lead limit (half-screens) at full help (the game: 0.30).")]
    [Range(0.3f, 0.6f)] public float frameLeadMax = 0.5f;
    [Tooltip("Camera lead room (half-screens) at full help (the game: 0.25).")]
    [Range(0.25f, 0.5f)] public float frameLeadRoom = 0.4f;
    [Tooltip("3.15 (user 2026-12-06: \"the camera slightly behind the player, not exactly behind\"): on the first legs the camera stands this many degrees off the runner's line instead of the game's 45 (a lean camera K adds to the plan's shot, on the SAME side, so the faces seen and the screen half each tap shows on stay as tested); the leg runs further up the screen and more of it is in view. Legs running toward the camera lean the same amount the other way; climbs none. 45 = no lean.")]
    [Range(15f, 45f)] public float viewOffDegrees = 30f;
    [Tooltip("The view eases from viewOffDegrees back to the game's 45 between these legs (full on the legs before the first).")]
    public Vector2Int viewBlendLegs = new Vector2Int(3, 7);
    [Tooltip("3.15: legs of track drawn ahead of the runner's, by lesson leg (user: \"you only see the one leg coming up\"): only the next leg at first, more as the lessons go on. 0 = the game's own (3).")]
    public int[] legsAheadByLeg = { 1, 1, 1, 1, 2, 2, 2, 3, 3, 3 };
    [Tooltip("3.15 camera: upcoming corners framed, by lesson leg (one at a time at first; the game frames 3).")]
    public int[] cornersFramedByLeg = { 1, 1, 1, 1, 2, 2, 2, 3, 3, 3 };
    [Tooltip("Sideways lesson corners get the level's corner plant, small (cubes tall), so a turn reads as a wall ahead. 0 = bare (as before).")]
    [Range(0f, 6f)] public float cornerPlantCubes = 2.2f;
    [Tooltip("Corners where the track climbs (or drops) get three storybook turrets stuck out of the corner cube at 90 degrees, exactly as on an obstacle leg and the same size - both sides and the face opposite the way on (the bottom at a climb), so only the way on is open. Look only: they never end the run.")]
    public bool cornerObstacleL = true;
    [Tooltip("Legs whose coins sit only just before the corner; later legs carry a run in the middle - always on the side the corner needs.")]
    [Range(0, 9)] public int cornerCoinLegs = 3;
    [Tooltip("\"YOU'RE READY!\" the moment the runner comes round onto the last (long) leg - no practice corners after the lessons.")]
    public bool readyAtHandover = true;

    [Header("Pace (this scene only)")]
    [Tooltip("Runner speed during the lessons, as a share of the normal starting speed (TutorialManager's own default is 0.7).")]
    [Range(0.3f, 1f)] public float lessonSpeedFactor = 0.5f;
    [Tooltip("Cubes in each lesson leg (9: eight corners, then the obstacle leg). Longer than 3.12's so each corner is seen coming; the camera still shows 2-3 legs.")]
    public int[] lessonLegs = { 26, 20, 20, 18, 18, 18, 20, 18, 24 };
    [Tooltip("Game seconds the tap prompt (thumb, roll arc) comes up earlier than the lesson's own lead (TutorialManager.promptLeadExtra). The slow motion still starts at the lead.")]
    [Range(0f, 2f)] public float promptEarlierSeconds = 0.6f;

    [Header("Safe side glow (replaces the dots)")]
    [Tooltip("A see-through wash over the whole side of the beam the runner has to be on, with a bright L that runs into the corner and round onto the next beam. Sky blue (the buddy's colour) so the yellow corner arrows stay the one yellow thing on the track.")]
    public bool faceGlow = false;
    [ColorUsage(false, true)] public Color glowColor = new Color(0.4f, 0.86f, 1.2f, 1f);
    [Tooltip("Strength of the wash inside the rim (0..1).")]
    [Range(0f, 1f)] public float glowFill = 0.3f;
    [Tooltip("How far the glow and the L go onto the next beam (cubes).")]
    public float glowNextCubes = 3f;
    [Tooltip("The bright L stroke: its arm on this beam (cubes back from the corner).")]
    public float lStrokeCubes = 4f;
    [Tooltip("The L stroke's width (cubes).")]
    public float lStrokeWidth = 0.26f;

    [Header("Arrows")]
    [Tooltip("The game's yellow corner chevrons breathe and hover, a brighter roll arc round the runner, a more solid ghost thumb.")]
    public bool brighterArrows = true;
    [Tooltip("The thin glow strip on the face under the chevrons. Off: the arrows alone.")]
    public bool arrowLane = false;
    [Tooltip("3.15 lessons: the enlarged chevron set at the corner end of the runner's leg. Off (user 2026-12-06: \"remove the large arrow\" beside the leg - screenshot): not drawn; the chevrons on the next leg, the roll arc, coins, thumb and captions carry the corner. The game's chevrons are back after the hand-over.")]
    public bool cornerArrowSet = false;

    [Header("Underneath")]
    [Tooltip("How far the light of a safe side the camera cannot see (underneath / behind) spills out round the beam (cubes).")]
    public float spillCubes = 1.1f;
    [Tooltip("The runner on a side the camera cannot see: a bright silhouette of it shows through the track. Off (2026-12-02, user: the runner turning white and see-through was disliked).")]
    public bool runnerXray = false;
    public Color runnerXrayColor = new Color(1f, 1f, 1f, 0.85f);

    [Header("Path")]
    public bool safePath = false;
    public Color pathColor = new Color(0.5f, 0.88f, 1f, 1f);
    [Tooltip("How far back from the corner the dots start (cubes).")]
    public float pathCubes = 11f;
    [Tooltip("Dots onto the next beam, past the corner (cubes).")]
    public float pathNextCubes = 2.5f;

    [Header("Coins (real game coins)")]
    [Tooltip("One coin per lesson leg, early: on the face the runner lands on (the first leg: the face it starts on).")]
    public bool lessonCoins = true;
    [Tooltip("The leg's cube that carries it (0 = its first cube).")]
    [Range(0, 6)] public int coinCube = 0;
    [Tooltip("During the practice stretch the game lays no wrong-side bait coins, so coins never point at the wrong face while players are still learning.")]
    public bool noBaitCoinsInPractice = true;

    [Header("Practice (after the lessons, level 1)")]
    [Tooltip("Corners after the hand-over that still get help, stepping down.")]
    public int practiceCorners = 5;
    [Tooltip("Of those, the corners the buddy stays for.")]
    public int practiceBuddyCorners = 5;
    [Tooltip("First run: when the practice corners are done, a short \"YOU'RE READY!\" and then the real game (GameLaunchRequest, level the player has reached).")]
    public bool readyToGame = true;
    [Tooltip("First run: the game carries on in THIS scene - \"YOU'RE READY!\" pops over the running game (no freeze, no fade, no load). Off: the card fades to black and the game scene loads (3.13).")]
    public bool seamlessFinish = false;

    [Header("Replay from the main menu (How to play)")]
    [Tooltip("0: the whole lesson set, then \"YOU'RE READY!\" and back to the menu. More than 0: it ends after this many corners.")]
    public int replayCorners = 0;
    [Tooltip("One short line at the top saying where to be (only in the replay).")]
    public bool replayCaption = true;
    [Tooltip("After a miss in the lessons, a line of text says why (\"TAP BEFORE THE CORNER\", \"WRONG SIDE...\") from the fall until the replayed corner is made - first run and menu replay.")]
    public bool missText = true;
    [Tooltip("A missed lesson corner rewinds to the START of that leg (not just before the corner), so the leg and its prompt are played again.")]
    public bool missReplaysWholeLeg = true;

    [Header("3.15: starter bridge, first run, How to play (2026-12-04)")]
    [Tooltip("3.15: the side-roll lesson (tap left / right) is played ROLLING along a straight starter bridge that keeps growing until it is done; only then does the bridge end and the first corner - the first side to pick - come.")]
    public bool starterBridge = true;
    [Tooltip("The bridge's pace, as a share of the first lesson leg's speed.")]
    [Range(0.4f, 1f)] public float bridgeSpeedShare = 0.75f;
    [Tooltip("Seconds of plain rolling before the first side prompt (counted from the UI being in after the quiet opening; without one, from the splash opening).")]
    [Range(0f, 4f)] public float bridgeFirstPromptSeconds = 0.4f;
    [Tooltip("3.15 quiet opening: for this long (once the splash opens) only the world is on screen - no HUD, no hints - and no tap is taken, while the runner already rolls. 0 = off.")]
    [Range(0f, 3f)] public float quietStartSeconds = 1.2f;
    [Tooltip("Then the UI slowly rises into place, fading up, over this long (taps are taken once it is in).")]
    [Range(0.2f, 2f)] public float uiRiseSeconds = 0.8f;
    [Tooltip("How far below its place the UI starts its rise (canvas units).")]
    [Range(0f, 120f)] public float uiRiseUnits = 40f;
    [Tooltip("The tutorial's hints (thumbs, seam, captions) rise this much after the rest of the UI.")]
    [Range(0f, 1f)] public float uiHintsAfterSeconds = 0.25f;
    [Tooltip("The halves asked for on the bridge, in order (-1 left, 1 right): left side, back on top, right side, back on top - round both sides of the beam.")]
    public int[] bridgeSides = { -1, 1, 1, -1 };
    [Tooltip("While it grows, the bridge reaches this many cubes past the runner (beyond the full-size track, so new cubes grow in).")]
    [Range(16, 60)] public int bridgeAheadCubes = 32;
    [Tooltip("The longest the bridge gets: a player who does nothing for that long rolls to a stop before its end and it waits for the tap.")]
    [Range(60, 400)] public int bridgeMaxCubes = 200;
    [Tooltip("When the side rolls are done the bridge still runs at least this many cubes before its corner.")]
    [Range(10, 80)] public int bridgeTailCubes = 46;
    [Tooltip("The first corner (at the bridge's end) is prompted once it is this many cubes away.")]
    [Range(6f, 40f)] public float bridgeCornerPromptCubes = 24f;
    [Tooltip("3.15 first run: after \"YOU'RE READY!\" the screen goes black and the journey menu opens. Off (user 2026-12-04): the card pops over the running game and level 1 carries on - no freeze, no menu.")]
    public bool firstRunToMenu = false;
    [Tooltip("3.15: the close-call rescue window, its reach and the early-tap buffer are this many times wider on the tutorial's legs (first run and How to play).")]
    [Range(1f, 2.5f)] public float forgiveness = 1.5f;
    [Tooltip("Legs (from the bridge, leg 0) that get the wider window; from this leg on it is the game's own.")]
    [Range(0, 30)] public int forgivingLegs = 10;

    /// <summary>Game scenes that get this guide at run time, when a player still has the tutorial to do (AutoAdd).</summary>
    public static readonly string[] AutoScenes = { GameLaunchRequest.CameraTestScene, GameLaunchRequest.BranchTestScene, GameLaunchRequest.PerfScene };
    /// <summary>Added by AutoAdd (not a scene object): no 3.12 parity switches, no menu replay.</summary>
    [System.NonSerialized] public bool autoAdded;
    /// <summary>Added at run time to 3.15 (the game scene): the starter bridge, the first run's end in the menu, How to play
    /// and the wider window are only ever on here.</summary>
    [System.NonSerialized] public bool in315;
    /// <summary>3.15: this load is the menu's "How to play" (set by AutoAdd).</summary>
    [System.NonSerialized] public bool autoReplay;

    [Header("Input")]
    [Tooltip("In the lessons, a corner that needs the opposite face takes taps on either half.")]
    public bool eitherWayToOpposite = true;

    [Header("Camera")]
    [Tooltip("Watch the lessons from the camera's other standard diagonal, so the first lessons' safe faces face the camera instead of being the hidden back of the beam (Tut313LessonView).")]
    public bool lessonViewFromRight = true;

    const float HR = 1.05f;        // the runner's seat: cube units from a leg's centre line (CubeRailRunner.MoveAndSnap)
    const int LessonCorners = 8;   // the tutorial's scripted corners (legs 0..7 end in one; leg 8 is the obstacle)
    public const string PracticeKey = "Tut313.PracticeCorners";
    const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly FieldInfo FFailing = typeof(TutorialManager).GetField("failing", BF);
    static readonly FieldInfo FStage = typeof(TutorialManager).GetField("stage", BF);
    static readonly FieldInfo FFilter = typeof(TutorialManager).GetField("filter", BF);
    static readonly FieldInfo FPromptSide = typeof(TutorialManager).GetField("promptSide", BF);
    static readonly FieldInfo FTargetFace = typeof(TutorialManager).GetField("targetFace", BF);

    enum Phase { Off, Lessons, Practice, Done }

    struct Aid { public bool buddy; public float path; }

    struct Leg
    {
        public bool ok, hasNext, obstacle;
        public Segment seg;
        public Vector3 d, c0, nLand, nTarget, rollAxis;
        public float cs, surface, aStart, aLast, aJunction, waitA, rollStart, rollEnd, rollAngle;
    }

    CubeRailRunner runner;
    DynamicPathGenerator gen;
    PathDepthShading shading;
    Camera cam;
    TutorialManager tm;
    TutorialRewind rewind;
    float tmSearchT;
    bool ghostHidden;
    Phase phase = Phase.Off;
    int practiceDone;

    Tut313BuddyRig rig;
    Tut313Prints marks;
    Tut313FaceGlow glow;
    Tut313Emphasis emphasis;
    TurnFaceArrows arrowsRef;
    Tut313RunnerXray xray;
    float xrayA;
    float glowFlash, emphasisLevel;
    System.Func<int, bool> origFilter, myFilter;
    Segment curSeg, prevSeg;

    // the saved "tutorial done" flag, cleared so the lessons run (editor replay / menu replay), put back in Start
    bool prefTouched, prefHad;
    int prefSaved;

    // menu replay ("How to play")
    bool replay, readyToMenu;
    float replayEndDelay = -1f;
    Tut313Caption caption;
    float readyDelay = -1f;
    Tut313ReadyCard readyCard;

    readonly Leg[] legs = new Leg[3];
    bool wasTutorial, wasRebuilding, wasMiss, wasOnTarget, levelOver;
    bool shown, leadInit, havePose, buddyGone;
    float appearT = 1f, farewellT = -1f, lead, travel, moving, cheerT, beckonT, lockCooldown, rippleT = -1f, rippleFrom;
    float firstLegRollA = float.NaN;
    int missesHere;          // misses on the corner in hand (the retry gets a little more help)
    Segment missSeg;
    bool afterMiss;          // the rewind just ended: show the way once more
    int beckonCount;
    int lastCorners;
    float frozenPR;
    Segment frozenSeg, firstTutLeg;
    int frozenLeg = -1;
    Vector3 renderedPos, targetPrev, blendFromPos;
    Quaternion renderedRot = Quaternion.identity, blendFromRot = Quaternion.identity;
    float blendT = 1f;
    Vector3 lastUp = Vector3.up;

    // ------------------------------------------------------------------ life

    /// <summary>
    /// Called by TutorialManager.Spawn, just before it adds itself: in an AutoScenes scene (3.14) a player who has not
    /// done the tutorial gets this guide without it being in the scene file - the 3.13 lessons (arrows only, pace,
    /// coins), the practice corners, then "YOU'RE READY!" over the running game and on into level 1 (seamlessFinish).
    /// Nothing at all is added for a player who has done it. Editor: Tools > Tutorial > Reset TutorialCompleted.
    /// </summary>
#if UNITY_EDITOR
    /// <summary>Editor test runs only: called on an auto-added guide just before it wakes, to try tuning without a recompile.</summary>
    public static System.Action<Tut313Buddy> EditorTune;
#endif

    public static void AutoAdd(Scene s)
    {
        if (System.Array.IndexOf(AutoScenes, s.name) < 0) return;
        bool in315 = GameLaunchRequest.Is315Family(s.name);
        // 3.15: the menu's "?" (How to play) loads level 1 here and asks for the lessons whatever the saved flag says.
        bool howToPlay = in315 && Tut313Replay.Consume();
        if (TutorialManager.Completed && !howToPlay) return;
        if (FindFirstObjectByType<Tut313Buddy>(FindObjectsInactive.Include) != null) return;
        var go = new GameObject("Tut313Buddy (auto)");
        go.SetActive(false);   // its fields are set before it wakes
        var b = go.AddComponent<Tut313Buddy>();
        b.autoAdded = true;
        b.in315 = in315;
        b.autoReplay = howToPlay;
        b.replayTutorialInEditor = false;   // runs for a player who has not done it, never on every Play
        b.seamlessFinish = true;
#if UNITY_EDITOR
        EditorTune?.Invoke(b);   // test runs: tuning set from MCP before it wakes (TutPaceProbe)
#endif
        go.SetActive(true);    // Awake now, before TutorialManager's (it reads lessonViewFromRight)
        Debug.Log("[Tut313] guide added to " + s.name + (howToPlay ? " (How to play)" : " (tutorial not done yet)"));
    }

    void Awake()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        if (runner == null || gen == null) { enabled = false; return; }
        shading = FindFirstObjectByType<PathDepthShading>();

        // Scene objects wake before TutorialManager is spawned (AfterSceneLoad): clearing the flag here makes this very
        // load run the lessons. Start puts it back (TutorialManager only reads it in its Awake).
        // (3.15's How to play was taken by AutoAdd; 3.14 has none.)
        replay = autoAdded ? autoReplay : Tut313Replay.Consume();
        bool force = replay;
#if UNITY_EDITOR
        force |= replayTutorialInEditor;
        if (replayTutorialInEditor && !replay) PlayerPrefs.DeleteKey(PracticeKey);
#endif
        if (force)
        {
            prefHad = PlayerPrefs.HasKey(TutorialManager.PrefKey);
            prefSaved = PlayerPrefs.GetInt(TutorialManager.PrefKey, 0);
            PlayerPrefs.DeleteKey(TutorialManager.PrefKey);
            prefTouched = true;
        }
        practiceDone = PlayerPrefs.GetInt(PracticeKey, 0);
        // Parity with 3.12, whose code keys a few things on its exact scene name: the mobile performance switches
        // (they spawn themselves only in "...3.12" but run anywhere they are placed) and the per-level score. Not in a
        // scene that got this guide at run time (3.14): that scene is set up as it is.
        if (!autoAdded)
        {
            if (FindFirstObjectByType<MobilePerf312>(FindObjectsInactive.Include) == null) gameObject.AddComponent<MobilePerf312>();
            gen.levelScoreFromZero = true;
        }

        // Longer lesson legs (the generator lays the scripted track in its Start, after this). Same count as the
        // lesson plan or it is left alone.
        if (PlanOk)
        {
            gen.lessonLegCubes = (int[])planLegCubes.Clone();
            gen.tutorialPlanHeadings = planHeadings;
            gen.tutorialPlanTaps = (int[])planTaps.Clone();
            gen.tutorialPlanYaws = (float[])planYaws.Clone();
            gen.tutorialCornerPlantCubes = in315 ? cornerPlantCubes : 0f;
            gen.tutorialCornerObstacleL = in315 && cornerObstacleL;
            gen.tutorialCornerCoinLegs = cornerCoinLegs;
        }
        else if (lessonLegs != null && gen.lessonLegCubes != null && lessonLegs.Length == gen.lessonLegCubes.Length)
            gen.lessonLegCubes = (int[])lessonLegs.Clone();
        // 3.15: the opening leg is the starter bridge (it only grows while the tutorial runs and L0 is not done).
        if (Bridge)
        {
            gen.tutorialBridge = true;
            gen.tutorialBridgeLearned = false;
            // laid at its growing length from the start, so nothing pops in at the far end on the first frames
            gen.lessonLegCubes[0] = Mathf.Max(gen.lessonLegCubes[0], bridgeAheadCubes);
            gen.tutorialBridgeAheadCubes = bridgeAheadCubes;
            gen.tutorialBridgeMaxCubes = Mathf.Max(bridgeMaxCubes, planLegCubes[0] + 8);
            gen.tutorialBridgeTailCubes = bridgeTailCubes;
            // The quiet opening: the world first, then the UI rises in (from the first frame: nothing shows before it).
            if (quietStartSeconds > 0f)
                TutorialQuietCurtain.Begin(gameObject.scene, quietStartSeconds, uiRiseSeconds, uiRiseUnits, uiHintsAfterSeconds);
        }
        // The cues: TutorialManager (spawned after scene load, after this Awake) reads the style it is given. The guide
        // line under the arrows stays possible with the plan (it shows on its first corners only).
        if (brighterArrows) emphasis = new Tut313Emphasis(gen, faceGlow || (!arrowLane && !PlanOk));
    }

    // The plan is self-consistent: 9 headings, 9 corner tap counts, 10 leg yaws and lengths.
    bool PlanOk => cornerPlan && planHeadings != null && planTaps != null && planYaws != null && planLegCubes != null
                   && planLegCubes.Length == planHeadings.Length + 1 && planTaps.Length == planHeadings.Length
                   && planYaws.Length == planLegCubes.Length;

    // 3.15 with the lesson track: L0 on the starter bridge.
    bool Bridge => in315 && starterBridge && PlanOk;

    // 3.15 only: the bridge, How to play's own flag rule (first run as before: the hand-over saves it).
    void ApplyStarterTo(TutorialManager m)
    {
        if (m == null || !in315) return;
        m.saveCompletion = !replay;
        if (!Bridge) return;
        m.bridgeL0 = true;
        m.bridgeSpeedShare = bridgeSpeedShare;
        m.bridgeFirstPromptSeconds = bridgeFirstPromptSeconds;
        m.bridgeSides = bridgeSides != null && bridgeSides.Length > 0 ? (int[])bridgeSides.Clone() : null;
        m.bridgeCornerPromptCubes = bridgeCornerPromptCubes;
    }

    /// <summary>The lessons along the plan's corners: two held corners (the world waits for the right tap), one with
    /// everything shown but every tap taken, hints fading over two, a corner that needs no tap, the flip (held), then
    /// the arrows alone. Corner 9 runs onto the "YOU'RE READY!" leg.</summary>
    static readonly TutorialManager.Lesson[] PlanLessons =
    {
        TutorialManager.Lesson.L1_Guided, TutorialManager.Lesson.L1_Guided, TutorialManager.Lesson.L2_SeeWhatHappens,
        TutorialManager.Lesson.L3_HintsFade1, TutorialManager.Lesson.L3_HintsFade2, TutorialManager.Lesson.L5_NoTap,
        TutorialManager.Lesson.L6_FlipGuided, TutorialManager.Lesson.L4_NormalCue, TutorialManager.Lesson.L4_NormalCue
    };

    void ApplyPlanTo(TutorialManager m)
    {
        if (m == null || !PlanOk) return;
        var lessons = new TutorialManager.Lesson[planTaps.Length];
        for (int i = 0; i < lessons.Length; i++)
        {
            TutorialManager.Lesson l = PlanLessons[Mathf.Min(i, PlanLessons.Length - 1)];
            // the lesson must suit the corner: a no-tap corner gets the hands-off lesson, a flip the flip lesson
            if (planTaps[i] == 0) l = TutorialManager.Lesson.L5_NoTap;
            else if (planTaps[i] == 2) l = TutorialManager.Lesson.L6_FlipGuided;
            else if (l == TutorialManager.Lesson.L5_NoTap || l == TutorialManager.Lesson.L6_FlipGuided) l = TutorialManager.Lesson.L4_NormalCue;
            lessons[i] = l;
        }
        m.lessonPlan = lessons;
        m.obstacleLesson = false;
        m.guideLineCorners = guideLineCorners;
        m.seamCorners = centreLineLegs;
        m.promptAtLegFraction = promptAtLegFraction;
        m.promptAfterCubes = promptAfterCubes;
        m.promptWithinCubes = promptCornerCubes;
        m.tutorialSpeedFactor = planStartSpeed;
        m.legSpeedStep = planSpeedStepPerLeg;
        m.rewindWholeLeg = missReplaysWholeLeg;
        var rig = FindFirstObjectByType<CameraParentRotator>();
        if (rig != null) rig.tutorialTurnSeconds = planCameraTurnSeconds;
    }

    void Start()
    {
        cam = Camera.main;
        RestorePref();
        runner.TapTaken += OnTap;
        wasTutorial = TutorialManager.Running;
        // Slower lessons: TutorialManager reads its speed factor one frame after its Start (it waits for every Start).
        if (wasTutorial)
        {
            tm = FindFirstObjectByType<TutorialManager>();
            if (tm != null)
            {
                tm.tutorialSpeedFactor = lessonSpeedFactor;
                tm.promptLeadExtra = promptEarlierSeconds;   // the tap prompt a little before the last moment
                ApplyPlanTo(tm);
                ApplyStarterTo(tm);
            }
        }
        lastCorners = runner.CornersMadeThisRun;
        phase = wasTutorial ? Phase.Lessons : PracticeOrDone();
        if (replay && !wasTutorial) replayEndDelay = 0.5f;   // nothing to replay (should not happen): straight back
        Debug.Log("[Tut313] guide: " + phase + (replay ? " (menu replay)" : "") + " (practice corners done " + practiceDone + "/" + practiceCorners + ")");
    }

    void RestorePref()
    {
        if (!prefTouched) return;
        prefTouched = false;
        if (prefHad) PlayerPrefs.SetInt(TutorialManager.PrefKey, prefSaved);
        else PlayerPrefs.DeleteKey(TutorialManager.PrefKey);
        PlayerPrefs.Save();
    }

    Phase PracticeOrDone() =>
        !replay && practiceDone < practiceCorners && gen.checkpointStartPortal <= 0 ? Phase.Practice : Phase.Done;

    void OnDestroy()
    {
        RestorePref();
        if (runner != null)
        {
            runner.TapTaken -= OnTap;
            if (myFilter != null && runner.tutorialInputFilter == myFilter) runner.tutorialInputFilter = origFilter;
            if (in315) runner.tutorialForgiveness = 1f;
        }
        if (readyCard != null && readyCard.EndsInBlack)
        {
            TimeScaleMixer.Set(TimeScaleMixer.Source.Meta, 1f);
            if (runner != null) runner.pauseInput = false;
        }
        SetBaitCoins(true);
        caption?.Destroy();
        rig?.Destroy();
        marks?.Dispose();
        glow?.Dispose();
        emphasis?.Dispose();
        xray?.Dispose();
    }

    // Before the chevrons' LateUpdate: how strongly the yellow cues are pushed this frame (eased in and out).
    void Update()
    {
        if (emphasis == null || runner == null || gen == null) return;
        bool paused = TimeScaleMixer.Get(TimeScaleMixer.Source.Pause) <= 0.0001f;
        float want = 0f;
        if (readyCard == null && !runner.IsGameOver)
        {
            if (phase == Phase.Lessons) want = 1f;
            else if (phase == Phase.Practice) want = Mathf.Clamp01(AidFor(CornerIndex(-1)).path * 1.1f);
        }
        if (!paused) emphasisLevel = Mathf.MoveTowards(emphasisLevel, want, Mathf.Min(Time.unscaledDeltaTime, 0.1f) / 0.6f);
        emphasis.Tick(emphasisLevel, gen.cubeSize);
    }

    void OnTap(int dir)
    {
        if (rig == null || !shown || farewellT >= 0f || readyCard != null) return;
        if (phase == Phase.Lessons && ReadEnum(FStage, tm, -1) == 0) rig.Hop(0.4f);   // standing at the start: it bounces with every tap
    }

    void EnsureBuilt(float cs)
    {
        if (rig == null && buddy)
        {
            rig = new Tut313BuddyRig(transform, sizeCubes * cs, bodyColor, cheekColor, silhouetteColor);
            rig.SetLight(SunDirection());
            rig.SetActive(false);
        }
        if (marks != null) return;
        marks = new Tut313Prints { color = Color.Lerp(bodyColor, Color.white, 0.15f), size = 0.24f * cs };
        glow = new Tut313FaceGlow();
    }

    static Vector3 SunDirection()
    {
        Light sun = RenderSettings.sun;
        if (sun == null)
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l; break; }
        return sun != null ? -sun.transform.forward : new Vector3(0.35f, 0.85f, -0.4f);
    }

    static TMP_FontAsset PickFont()
    {
        var hud = FindFirstObjectByType<Hud36>(FindObjectsInactive.Include);
        if (hud != null && hud.scoreFont != null) return hud.scoreFont;
        if (hud != null && hud.labelFont != null) return hud.labelFont;
        var pause = FindFirstObjectByType<PauseController>(FindObjectsInactive.Include);
        if (pause != null && pause.bigFont != null) return pause.bigFont;
        return TMP_Settings.defaultFontAsset;
    }

    // How much help corner g gets: g 0..7 are the lessons' corners, 8.. the practice corners after them.
    Aid AidFor(int g)
    {
        var a = new Aid();
        if (g < 0) return a;
        // the later lessons dim the dots a little, so the eye starts going to the game's own chevrons on that face
        if (g < LessonCorners) { a.buddy = buddy; a.path = g < 4 ? 1f : 0.8f; return a; }
        int p = g - LessonCorners, pc = Mathf.Max(1, practiceCorners);
        if (p >= pc) return a;
        a.buddy = buddy && p < practiceBuddyCorners;
        a.path = Mathf.Lerp(0.9f, 0.3f, p / (float)pc);
        return a;
    }

    // How far (degrees) the camera stands nearer the runner's line than the shot's 45 on lesson leg `leg`: 45 - viewOffDegrees
    // on the first legs, easing to none by viewBlendLegs.y (the game's own angle by the hand-over). The shot planner keeps
    // the plan's 45-degree yaws (the side the camera stands on never changes, so neither do the faces seen or the prompt
    // halves); camera K adds this as a lean (tutorialLeanDegrees).
    float LeanForLeg(int leg)
    {
        float u = Mathf.Clamp01((leg - viewBlendLegs.x + 1f) / Mathf.Max(1f, viewBlendLegs.y - viewBlendLegs.x + 1f));
        return Mathf.Max(0f, 45f - Mathf.Lerp(viewOffDegrees, 45f, u));
    }

    // The lesson camera (2026-12-06), by the leg the runner is on: the turn cap eases from planCameraTurnSeconds (first legs)
    // to planCameraTurnSecondsLast (the last leg), toward the game's own; and 3.15's look-ahead help (frameHelp) is full on
    // the first legs and fades out by the last - the camera blends into the game's as the player gets ready.
    CameraParentRotator camRig;
    void TickLessonCamera()
    {
        if (!PlanOk) return;
        if (camRig == null) { camRig = FindFirstObjectByType<CameraParentRotator>(); if (camRig == null) return; }
        if (!TutorialManager.Running)
        {
            camRig.tutorialFrameShare = 0f; camRig.tutorialCornersFramed = 0; camRig.tutorialLeanDegrees = 0f;
            if (shading != null) shading.tutorialLegsAhead = 0;
            return;
        }
        int leg = gen.TutorialLegOf(gen.PlayerSegment);
        if (leg < 0) return;
        int last = planLegCubes.Length - 1;
        if (planCameraTurnSecondsLast > 0f)
            camRig.tutorialTurnSeconds = Mathf.Lerp(planCameraTurnSeconds, planCameraTurnSecondsLast, Mathf.Clamp01((leg - 1f) / Mathf.Max(1f, last - 1f)));
        float fade = leg < frameFullLegs ? 1f : 1f - Mathf.Clamp01((leg - frameFullLegs + 1f) / Mathf.Max(1f, last - frameFullLegs + 1f));
        camRig.tutorialFrameShare = in315 ? frameHelp * fade : 0f;
        camRig.tutorialLeadMax = frameLeadMax;
        camRig.tutorialLeadRoom = frameLeadRoom;
        camRig.tutorialLeanDegrees = in315 ? LeanForLeg(leg) : 0f;
        camRig.tutorialCornersFramed = in315 && cornersFramedByLeg != null && cornersFramedByLeg.Length > 0 ? cornersFramedByLeg[Mathf.Min(leg, cornersFramedByLeg.Length - 1)] : 0;
        if (shading != null)
            shading.tutorialLegsAhead = in315 && legsAheadByLeg != null && legsAheadByLeg.Length > 0 ? legsAheadByLeg[Mathf.Min(leg, legsAheadByLeg.Length - 1)] : 0;
    }

    int CornerIndex(int tutLeg) => phase == Phase.Lessons ? (tutLeg >= 0 ? tutLeg : LessonCorners) : LessonCorners + practiceDone;

    // ------------------------------------------------------------------ per frame

    void LateUpdate()
    {
        if (runner == null || gen == null) return;
        float dtU = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
        // 3.15: a wider close-call window on the tutorial's legs (the bridge = leg 0 .. forgivingLegs - 1); the game's own
        // from then on (a track laid again after the tutorial has no tutorial legs: normal at once).
        if (in315)
        {
            int fl = gen.TutorialLegOf(gen.PlayerSegment);
            runner.tutorialForgiveness = fl >= 0 && fl < forgivingLegs ? Mathf.Max(1f, forgiveness) : 1f;
        }
        TickLessonCamera();

        if (readyCard != null)
        {
            TickReady(dtU);
            if (readyCard != null && readyCard.EndsInBlack) return;   // a still moment before a load
        }

        bool tutorial = TutorialManager.Running;
        if (tutorial && tm == null && Time.unscaledTime >= tmSearchT)
        {
            tmSearchT = Time.unscaledTime + 0.25f;
            tm = FindFirstObjectByType<TutorialManager>();
            ApplyPlanTo(tm);
            ApplyStarterTo(tm);
        }
        // Lessons: only the corner in hand is marked (no arrows further on to follow by mistake).
        if (arrowsRef == null) arrowsRef = gen.GetComponent<TurnFaceArrows>();
        if (arrowsRef != null) arrowsRef.tutorialCurrentOnly = tutorial && PlanOk;
        if (arrowsRef != null) arrowsRef.tutorialNoCornerSet = tutorial && in315 && !cornerArrowSet;
        if (tm != null && tutorial)
        {
            if (rewind == null) rewind = tm.GetComponent<TutorialRewind>();
            if (hideGhostRunner && !ghostHidden)
            {
                var ghost = tm.GetComponent<TutorialGhostRunner>();
                if (ghost != null) { ghost.enabled = false; ghostHidden = true; }
            }
            if (eitherWayToOpposite) InstallFilter();
        }
        TickCaption(dtU);

        // A restart rebuilds the whole path: everything comes in again on the new one.
        if (runner.IsRebuilding)
        {
            if (!wasRebuilding) ResetForNewTrack();
            wasRebuilding = true;
            wasTutorial = tutorial;
            return;
        }
        if (wasRebuilding)
        {
            wasRebuilding = false;
            phase = tutorial ? Phase.Lessons : PracticeOrDone();
        }

        // Hand-over: the lessons are over - the practice stretch takes over (the buddy cheers and carries on), or a
        // menu replay ends ("YOU'RE READY!", back to the menu).
        if (wasTutorial && !tutorial)
        {
            phase = PracticeOrDone();
            if (rig != null && shown) { rig.Spin(); Note(5, 0.5f); }
            lastCorners = runner.CornersMadeThisRun;
            // 3.15 How to play is level 1 of the game with the lessons at its start: it ends like a first run, then plays on.
            bool howToPlay315 = replay && in315;
            if (replay && !in315 && replayEndDelay < 0f) replayEndDelay = 0.6f;   // 3.13 How to play: the card, then the menu
            // The plan ends on its long last leg: "YOU'RE READY!" right there (first run: over the game as it speeds up).
            else if ((!replay || howToPlay315) && readyAtHandover && PlanOk && readyToGame && readyDelay < 0f && readyCard == null)
            {
                phase = Phase.Done;
                if (!replay)
                {
                    practiceDone = Mathf.Max(practiceDone, practiceCorners);
                    PlayerPrefs.SetInt(PracticeKey, practiceDone);
                }
                readyDelay = 0.5f;
                // The card over the running game, which carries on (3.15 first run / RESET, How to play, 3.14). Only with
                // firstRunToMenu on does a 3.15 first run go card, black, journey menu instead.
                readyGoesToMenu = in315 && !replay && firstRunToMenu;
            }
            Debug.Log("[Tut313] hand-over -> " + phase);
        }
        wasTutorial = tutorial;

        // The tutorial lays its track again after repeated misses (new segments, runner back on firstCube).
        Segment firstLeg = gen.TutorialSegment(0);
        if (firstLeg != firstTutLeg)
        {
            if (firstTutLeg != null && phase == Phase.Lessons) ResetForNewTrack();
            firstTutLeg = firstLeg;
        }

        // the leg before the runner's (for the face it lands on), kept as the runner moves along
        Segment ps = gen.PlayerSegment;
        if (ps != curSeg) { prevSeg = curSeg; curSeg = ps; }

        TickRunnerXray(dtU);
        bool paused = TimeScaleMixer.Get(TimeScaleMixer.Source.Pause) <= 0.0001f || runner.pauseInput;
        if (paused) return;   // frozen under the pause screen

        // The plan's coins are laid by the generator, on the side each corner needs. The old one-coin-per-leg sat on the
        // face the runner LANDS on - for a one-tap corner the wrong one - so it is not used with the plan.
        if (phase == Phase.Lessons && lessonCoins && !PlanOk) PlaceLessonCoins();
        SetBaitCoins(!(noBaitCoinsInPractice && phase == Phase.Practice));

        // Menu replay capped at replayCorners: ends after that many corners (after a beat, so the corner is seen).
        if (replay && replayCorners > 0 && replayEndDelay < 0f && runner.CornersMadeThisRun >= replayCorners) replayEndDelay = 0.9f;
        if (readyDelay >= 0f && !runner.IsGameOver)
        {
            readyDelay -= dtU;
            if (readyDelay <= 0f) { ShowReady(readyGoesToMenu); return; }
        }
        if (replayEndDelay >= 0f)
        {
            replayEndDelay -= dtU;
            if (replayEndDelay <= 0f && !ReadBool(FFailing, tm, false) && !(rewind != null && rewind.Playing)) { ShowReady(true); return; }
        }

        if (phase == Phase.Practice)
        {
            if (ps != null && ps.portalRole != 0) levelOver = true;   // the first door: level 1 is done
            int made = runner.CornersMadeThisRun;
            if (made > lastCorners && !levelOver)
            {
                practiceDone += made - lastCorners;
                PlayerPrefs.SetInt(PracticeKey, practiceDone);
                if (practiceDone >= practiceCorners)
                {
                    phase = Phase.Done;
                    if (readyToGame && readyDelay < 0f) readyDelay = 0.8f;   // after the corner's cheer: "you're ready", then the real game
                    Debug.Log("[Tut313] practice done");
                }
            }
            if (levelOver && phase == Phase.Practice) phase = Phase.Done;
        }

        if (farewellT >= 0f) { TickFarewell(dtU); lastCorners = runner.CornersMadeThisRun; return; }
        if (phase == Phase.Lessons && tm != null) TickGuide(dtU);
        else if (phase == Phase.Practice && !runner.IsGameOver) TickGuide(dtU);
        else
        {
            if (shown && rig != null && rig.Root.gameObject.activeSelf && !buddyGone && phase == Phase.Done && !runner.IsGameOver) BeginFarewell();
            else HideBuddy();
        }
        lastCorners = runner.CornersMadeThisRun;
    }

    // The runner on a side the camera cannot see (or rolling round onto one): its silhouette through the track.
    void TickRunnerXray(float dtU)
    {
        if (!runnerXray) return;
        bool helping = (phase == Phase.Lessons || phase == Phase.Practice) && readyCard == null
                       && !runner.IsGameOver && !runner.IsRebuilding;
        bool under = helping && (runner.IsRevolving
                     || Hidden(runner.SideNormal(runner.currentSideIndex), runner.transform.position));
        xrayA = Mathf.MoveTowards(xrayA, under ? 1f : 0f, dtU / (under ? 0.12f : 0.3f));
        if (xrayA <= 0.01f) return;
        if (xray == null) xray = new Tut313RunnerXray(runner.transform, runnerXrayColor);
        xray.color = runnerXrayColor;
        xray.Draw(xrayA);
    }

    void ResetForNewTrack()
    {
        HideBuddy();
        shown = false;
        leadInit = false;
        havePose = false;
        buddyGone = false;
        farewellT = -1f;
        rippleT = -1f;
        missesHere = 0;
        missSeg = null;
        afterMiss = false;
        coinLegs.Clear();
        firstLegRollA = float.NaN;
        wasMiss = wasOnTarget = false;
        levelOver = false;
        frozenSeg = null;
        curSeg = prevSeg = null;
        marks?.Clear();
        lastCorners = 0;
    }

    void HideBuddy()
    {
        if (rig != null) rig.SetActive(false);
    }

    // ------------------------------------------------------------------ "How to play": the one line saying where to be

    // Only in the menu replay. Off the face the coming corner needs: "ROLL ONTO THE ARROWS"; on it: "STAY ON THE
    // ARROWS"; the obstacle leg: "FLIP TO THE FREE SIDE". Hidden before the rolling starts (L0), in a miss and its
    // rewind, under the pause screen and once the lessons are over.
    void TickCaption(float dtU)
    {
        if (readyCard != null) return;
        bool paused = TimeScaleMixer.Get(TimeScaleMixer.Source.Pause) <= 0.0001f || runner.pauseInput;
        // A missed lesson corner (first run and replay): why, from the fall until the replayed corner is made.
        TutorialManager.MissReason miss = missText && tm != null && TutorialManager.Running ? tm.LastMiss : TutorialManager.MissReason.None;
        if (miss != TutorialManager.MissReason.None)
        {
            if (caption == null) caption = new Tut313Caption(transform, PickFont());
            int line = miss == TutorialManager.MissReason.NoTapInTime ? Tut313Caption.MissNoTap
                     : miss == TutorialManager.MissReason.WrongSide ? Tut313Caption.MissWrongSide
                     : miss == TutorialManager.MissReason.TappedOnNoTap ? Tut313Caption.MissTappedNoTap
                     : Tut313Caption.MissFlip;
            caption.Tick(dtU, !paused, line);
            return;
        }
        if (!replay || !replayCaption)
        {
            caption?.Tick(dtU, false, 0);   // a miss line fades out once the corner is made
            return;
        }
        bool show = phase == Phase.Lessons && tm != null && TutorialManager.Running && !paused && !runner.IsRebuilding
                    && ReadEnum(FStage, tm, 0) == 1 && !ReadBool(FFailing, tm, false) && !(rewind != null && rewind.Playing);
        int which = Tut313Caption.RollOnto;
        if (show)
        {
            Segment seg = gen.PlayerSegment;
            int leg = gen.TutorialLegOf(seg);
            if (leg < 0) show = false;
            else if (leg >= gen.TutorialLegCount - 1) which = Tut313Caption.FreeSide;   // the obstacle leg
            else
            {
                Segment next = gen.TutorialSegment(leg + 1) ?? gen.SegmentAfter(seg);
                if (next == null) show = false;
                else which = runner.currentSideIndex == runner.SideFacing(next.direction) ? Tut313Caption.Stay : Tut313Caption.RollOnto;
            }
        }
        if (caption == null)
        {
            if (!show) return;
            caption = new Tut313Caption(transform, PickFont());
        }
        caption.Tick(dtU, show, which);
    }

    // ------------------------------------------------------------------ the end: "you're ready"

    // toMenu: the menu replay (3.13) or the 3.15 first run is over - a still moment, black, the menu. Otherwise the first
    // run's practice is over: 3.13 - still, black, the real game scene; 3.14 / 3.15 How to play (seamlessFinish) - over the
    // running game, which goes on.
    void ShowReady(bool toMenu = false)
    {
        if (readyCard != null) return;
        readyDelay = -1f;
        replayEndDelay = -1f;
        readyToMenu = toMenu;
        caption?.Destroy();
        caption = null;
        bool toBlack = toMenu || !seamlessFinish;
        if (toBlack)
        {
            TimeScaleMixer.Set(TimeScaleMixer.Source.Meta, 0f);   // a still moment: nothing can go wrong under the card
            runner.pauseInput = true;
        }
        readyCard = new Tut313ReadyCard(transform, PickFont(), bodyColor, toBlack);
        if (rig != null && shown && rig.Root.gameObject.activeSelf) { rig.Wave(); rig.Hop(0.6f); }
        if (sounds && GameAudio.I != null) GameAudio.Play(Sfx.Unlock, 0.6f);
        Haptics.MediumImpact();
        Debug.Log("[Tut313] " + (toMenu ? (replay ? "how to play done: ready card, then the menu" : "first run done: ready card, then the menu")
                                         : toBlack ? "practice done: ready card, then the real game"
                                                   : "practice done: ready card over the game, which carries on"));
    }

    bool readyGoesToMenu;   // 3.15 first run: the ready card ends in the journey menu (set at the hand-over)

    void TickReady(float dtU)
    {
        bool over = readyCard.Tick(dtU);
        if (!readyCard.EndsInBlack)
        {
            if (over) { readyCard.Destroy(); readyCard = null; }   // gone: the game simply goes on
            return;
        }
        if (farewellT >= 0f) TickFarewell(dtU);
        if (over && !readyLoading)
        {
            // the card has faded the screen out (and stays black): back to the menu, or into the real game at the
            // level the player reached
            readyLoading = true;
            TimeScaleMixer.ResetAll();
            if (readyToMenu) SceneManager.LoadSceneAsync(GameLaunchRequest.MenuScene);
            else GameLaunchRequest.LoadGame(Mathf.Max(1, SaveSystem.RealHighestCheckpoint));
        }
    }

    bool readyLoading;

    // ------------------------------------------------------------------ input: the opposite face either way round

    void InstallFilter()
    {
        System.Func<int, bool> cur = runner.tutorialInputFilter;
        if (cur == null) return;
        if (myFilter == null) myFilter = EitherWay;
        if (cur == myFilter) return;
        origFilter = cur;
        runner.tutorialInputFilter = myFilter;
    }

    bool EitherWay(int dir)
    {
        System.Func<int, bool> orig = origFilter;
        if (orig == null) return true;
        if (tm != null && TutorialManager.Running && FFilter != null && FTargetFace != null && FPromptSide != null
            && ReadEnum(FFilter, tm, -1) == 1    // Filter.Prompt: only the prompted half is taken
            && !ReadBool(FFailing, tm, false) && !(rewind != null && rewind.Playing))
        {
            int target = ReadPlain(FTargetFace, tm, -1), side = ReadPlain(FPromptSide, tm, 0);
            int cur = runner.currentSideIndex;
            bool opposite = target >= 0 && target <= 3 && (cur + 2) % 4 == target;
            if (opposite && dir != side && runner.QueuedInputCount < 2) return true;   // round the other way: just as good
        }
        return orig(dir);
    }

    // ------------------------------------------------------------------ the guide

    void TickGuide(float dtU)
    {
        bool lessons = phase == Phase.Lessons;
        Segment S = gen.PlayerSegment;
        int leg = lessons ? gen.TutorialLegOf(S) : -1;
        bool failing = lessons && ReadBool(FFailing, tm, false);
        bool rewinding = lessons && rewind != null && rewind.Playing;
        bool inMiss = failing || rewinding || runner.RescuePending || (runner.FlyingSeconds > (lessons && FFailing != null ? 99f : 0.12f));
        bool stageL0 = lessons && ReadEnum(FStage, tm, -1) == 0;
        bool frozen = inMiss && !rewinding;   // the miss playing out: the buddy stays put and stares

        if (inMiss && !wasMiss)
        {
            if (rig != null && shown) rig.Hop(0.7f);
            if (S != missSeg) { missSeg = S; missesHere = 0; }
            missesHere++;
        }
        if (!inMiss && wasMiss) { rig?.SnapSecondary(); afterMiss = true; }
        if (S != missSeg && !inMiss) missesHere = 0;
        wasMiss = inMiss;

        if (frozen && frozenSeg != null) { S = frozenSeg; leg = frozenLeg; }
        if (S == null || S.cubes.Count == 0 || S.cubes[0] == null) { HideBuddy(); return; }

        Segment prev = lessons ? (leg > 0 ? gen.TutorialSegment(leg - 1) : null) : (S == curSeg ? prevSeg : null);
        // The opening leg has no corner behind it: the buddy rolls onto its face once the run is under way.
        if (float.IsNaN(firstLegRollA) && prev == null)
            firstLegRollA = Vector3.Dot(runner.transform.position - S.cubes[0].transform.position, Snap(S.direction))
                            + 5f * S.cubes[0].transform.lossyScale.x;
        Segment N = (leg >= 0 ? gen.TutorialSegment(leg + 1) : null) ?? gen.SegmentAfter(S);
        Segment N2 = N != null ? ((leg >= 0 ? gen.TutorialSegment(leg + 2) : null) ?? gen.SegmentAfter(N)) : null;
        legs[0] = BuildLeg(S, prev, N, leg);
        legs[1] = N != null ? BuildLeg(N, S, N2, leg >= 0 ? leg + 1 : -1) : default;
        legs[2] = N2 != null ? BuildLeg(N2, N, gen.SegmentAfter(N2), leg >= 0 ? leg + 2 : -1) : default;
        if (!legs[0].ok) { HideBuddy(); return; }
        Leg L = legs[0];
        float cs = L.cs;
        EnsureBuilt(cs);

        Aid aid = AidFor(CornerIndex(leg));
        bool special = !lessons && (Special(S) || Special(N));
        if (!aid.buddy || special)
        {
            // no buddy (switched off, or practice past its corners - it waves goodbye) or a leg with its own rules:
            // the safe-side marks only, if they are on
            if (shown && !buddyGone && !aid.buddy && rig != null && rig.Root.gameObject.activeSelf) { BeginFarewell(); return; }
            HideBuddy();
            if (!special && !stageL0 && (safePath || faceGlow) && aid.path > 0f && L.hasNext && !inMiss)
            {
                float pR0 = RunnerPath(L, legs[1]);
                int tgt = runner.SideFacing(L.nTarget);
                DrawPath(L, legs[1], pR0, !runner.IsRevolving && runner.currentSideIndex == tgt, aid.path, dtU);
            }
            return;
        }

        float pR = frozen ? frozenPR : RunnerPath(L, legs[1]);
        if (!frozen) { frozenPR = pR; frozenSeg = S; frozenLeg = leg; }

        // Is the runner on the face the coming corner needs (on the track, not in the air)?
        bool onTrack = !runner.isFlying && runner.currentCube != null;
        int target = runner.SideFacing(L.nTarget);
        bool corner = L.hasNext || L.obstacle;
        bool onTarget = !inMiss && onTrack && !runner.IsRevolving && runner.currentSideIndex == target;
        float toCorner = (L.waitA - pR) / cs;

        // ---- where the buddy wants to be: at the corner on the safe face; on to the next corner once the runner
        //      is on that face and getting close; right in front of the runner while the lessons start
        float pDes;
        if (stageL0) pDes = pR + 3f * cs;
        else if (L.obstacle || !corner) pDes = corner ? L.waitA : pR + 4f * cs;
        else
        {
            bool leadOn = onTarget && (L.aJunction - pR) < leaveCubes * cs && legs[1].ok;
            pDes = leadOn ? L.aJunction + (legs[1].waitA - legs[1].aStart) : L.waitA;
        }
        // calm: its own walking pace, a little faster than the runner when it has to stay ahead
        float walk = Mathf.Max(walkCubesPerSecond * cs, runner.CurrentMoveSpeed * Time.timeScale * 1.15f + 1f * cs);
        float want = pDes - pR;
        if (!leadInit) { lead = want; leadInit = true; }
        else if (!frozen) lead = Mathf.MoveTowards(lead, want, (lead > want ? 3f * walk : walk) * dtU);   // stepping back to wait is quick
        float pB = pR + lead;

        PoseAt(pB, out Vector3 pos, out Quaternion rot, out Vector3 up, out Vector3 fwd, out bool blending, out float rollU);

        // ---- entrance: it drops in from above and waves
        if (!shown)
        {
            shown = true;
            buddyGone = false;
            appearT = 0f;
            havePose = false;
            rig.SnapSecondary();
        }
        rig.SetActive(true);
        float drop = 0f, scale = 1f;
        if (appearT < 1f)
        {
            float before = appearT;
            appearT = Mathf.Min(1f, appearT + dtU / 0.8f);
            drop = (1f - appearT) * (1f - appearT) * 3f * cs;
            scale = Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(appearT));
            if (before < 1f && appearT >= 1f) { rig.Land(); rig.Wave(); Note(1, 0.5f); }
        }
        rig.SetAppear(scale);

        // ---- place it (a sudden jump of the plan blends over a moment; a teleport snaps)
        Vector3 delta = havePose ? pos - targetPrev : Vector3.zero;
        float step = delta.magnitude;
        if (havePose && step > 0.8f * cs + runner.CurrentMoveSpeed * dtU * 3f + 3f * walk * dtU)
        {
            if (step > 4f * cs) { renderedPos = pos; renderedRot = rot; blendT = 1f; rig.SnapSecondary(); }
            else { blendFromPos = renderedPos; blendFromRot = renderedRot; blendT = 0f; }
            step = 0f;
        }
        if (blendT < 1f)
        {
            blendT = Mathf.Min(1f, blendT + dtU / 0.25f);
            float t = Smooth(blendT);
            renderedPos = Vector3.Lerp(blendFromPos, pos, t);
            renderedRot = Quaternion.Slerp(blendFromRot, rot, t);
        }
        else { renderedPos = pos; renderedRot = rot; }
        targetPrev = pos;
        havePose = true;
        lastUp = up;
        rig.Root.SetPositionAndRotation(renderedPos + up * drop, renderedRot);

        // ---- the walk: hops from the distance travelled (long, calm steps)
        if (step < 1.5f * cs) travel += step;
        moving = Mathf.MoveTowards(moving, Mathf.Clamp01(step / Mathf.Max(0.0001f, dtU) / (1.5f * cs)), dtU * 4f);
        float hopLen = Mathf.Max(0.3f, hopCubes) * cs;

        // ---- reactions
        if (lockCooldown > 0f) lockCooldown -= dtU;
        if (cheerT > 0f) cheerT -= dtU;
        if (onTarget && !wasOnTarget && corner && toCorner < 12f && lockCooldown <= 0f && appearT >= 1f && !stageL0)
        {
            rig.Hop(0.8f);
            Note(2, 0.55f);
            Haptics.LightImpact();
            lockCooldown = 0.6f;
            rippleT = 0f; glowFlash = 1f;                // "that's it": a bright wave runs along the dots to the buddy
            rippleFrom = pR;
        }
        wasOnTarget = onTarget;
        if (runner.CornersMadeThisRun > lastCorners && !inMiss) { rig.Spin(); Note(4, 0.5f); cheerT = 0.8f; }

        Vector3 runnerPos = runner.transform.position;
        Vector3 toCam = CamDir(renderedPos);
        Vector3 toRunner = (runnerPos - renderedPos).normalized;
        bool atCorner = Mathf.Abs(pB - L.waitA) < 0.6f * cs;
        Mood mood;
        Vector3 look, face;
        if (inMiss) { mood = Mood.Shocked; look = runnerPos; face = toCam + toRunner; }
        else if (cheerT > 0f) { mood = Mood.Happy; look = renderedPos + toCam * 10f; face = toCam; }
        else if (stageL0) { mood = Mood.Idle; look = runnerPos; face = toCam + toRunner * 0.5f; }
        else if (corner && atCorner && toCorner < 14f)
        {
            if (onTarget) { mood = Mood.Happy; look = runnerPos; face = toCam + toRunner * 0.6f; }
            else
            {
                mood = toCorner < 9f ? Mood.Worried : Mood.Idle;
                look = runnerPos;
                face = toCam + toRunner;
                // "over here": an occasional little bounce while it waits
                beckonT -= dtU;
                if (beckonT <= 0f)
                {
                    if ((beckonCount++ & 1) == 0) rig.Hop(toCorner < 6f ? 0.35f : 0.22f); else rig.Wave();
                    beckonT = toCorner < 6f ? 1.1f : 1.7f;
                }
            }
        }
        else { mood = Mood.Idle; look = renderedPos + fwd * 4f + toCam * 3f; face = fwd + toCam * 0.5f; }   // walking along

        rig.Tick(dtU, mood, look, face, travel / hopLen, moving);

        // ---- the safe path and the buddy's shadow
        float lift = 0.012f * cs;
        // back from a miss: a wave from the buddy and a bright run along the dots from the runner to the corner
        if (afterMiss && appearT >= 1f) { afterMiss = false; rig.Wave(); rippleT = 0f; rippleFrom = pR; glowFlash = 1f; }
        float pathStrength = Mathf.Min(1f, aid.path * (missesHere > 0 ? 1.3f : 1f));
        if ((safePath || faceGlow) && corner && !stageL0 && !inMiss && (faceGlow || !L.obstacle) && aid.path > 0f) DrawPath(L, legs[1], pR, onTarget, pathStrength, dtU);
        marks.Shadow(renderedPos + up * lift, up, fwd, sizeCubes * cs * 1.15f * (1f - 0.4f * rig.Air) * scale, 0.42f * (1f - 0.65f * rig.Air) * scale);
    }

    // Legs with their own rules or their own marks (boosts, gates, twists, doors, themed obstacle legs...).
    static bool Special(Segment s)
    {
        if (s == null) return true;
        return s.boost || s.slowMo || s.gate || s.rotate312 || s.oneSide || s.portalRole != 0
               || !string.IsNullOrEmpty(s.designLabel) || s.decoyCubes != null;
    }

    // ------------------------------------------------------------------ the path

    void DrawPath(in Leg L, in Leg N, float pR, bool onTarget, float strength, float dtU)
    {
        if (faceGlow) { DrawFaceGlow(L, N, pR, onTarget, strength, dtU); return; }
        DrawDots(L, N, pR, onTarget, strength, dtU);
    }

    // The safe side, lit: a see-through sky-blue wash over the WHOLE side of this beam the runner has to be on, the same
    // on the next beam's side that touches it, and a bright L along the middle of both, into the inner corner and round.
    // Not on it yet: it breathes, quicker as the corner comes. On it: steady and brighter, with a white flash the
    // moment the runner gets there.
    void DrawFaceGlow(in Leg L, in Leg N, float pR, bool onTarget, float strength, float dtU)
    {
        if (glow == null || !glow.Valid) return;
        float cs = L.cs, t = Time.unscaledTime;
        glowFlash = Mathf.MoveTowards(glowFlash, 0f, dtU / 0.55f);
        float toCorner = (L.aJunction - pR) / cs;
        float speed = toCorner < 7f ? 7f : 4.2f;
        float breathe = onTarget ? 0.94f + 0.06f * Mathf.Sin(t * 2f) : 0.7f + 0.3f * (0.5f + 0.5f * Mathf.Sin(t * speed));
        float alpha = Mathf.Clamp01(strength) * breathe;
        float fill = glowFill * (onTarget ? 1.25f : 1f);
        float flash = glowFlash * glowFlash;
        Color c = glowColor;
        float rim = 0.11f * cs, liftF = 0.02f * cs, liftS = 0.045f * cs;

        // this beam's safe side, the whole leg (the obstacle lesson: up to just past the blocks)
        Vector3 nT = L.nTarget;
        float a0 = -L.surface, a1 = L.aLast + L.surface;
        if (L.obstacle) a1 = Mathf.Min(a1, L.waitA + 4f * cs);
        if (a1 - a0 < 0.5f * cs) return;
        bool hidA = Hidden(nT, L.c0 + L.d * a1);
        glow.Fill(L.c0 + L.d * a0 + nT * (L.surface + liftF), nT, L.d, 2f * L.surface, a1 - a0, c, alpha, fill, rim, flash, hidA ? 0.8f : 0f);
        // a side the camera cannot see (underneath, behind): its light spills out round the beam's outline
        if (hidA) glow.Spill(L.c0 + L.d * a0 + nT * (L.surface + liftF), nT, L.d, 2f * L.surface, a1 - a0, spillCubes * cs, c, alpha, flash);
        if (L.obstacle || !L.hasNext || !N.ok) return;

        // round the corner: the next beam's side that touches this one (uv.y 1 = the corner end, like this beam's)
        float len = Mathf.Max(0.5f, glowNextCubes) * cs;
        Vector3 nB = N.nLand;
        bool hidB = Hidden(nB, N.c0 + N.d * (-N.surface));
        glow.Fill(N.c0 + N.d * (-N.surface + len) + nB * (N.surface + liftF), nB, -N.d, 2f * N.surface, len, c, alpha * 0.9f, fill, rim, flash, hidB ? 0.8f : 0f);
        if (hidB) glow.Spill(N.c0 + N.d * (-N.surface + len) + nB * (N.surface + liftF), nB, -N.d, 2f * N.surface, len, spillCubes * cs, c, alpha * 0.85f, flash);

        // the bright L, a light pulse running round it toward the next beam
        float sw = Mathf.Max(0.05f, lStrokeWidth) * cs, over = 0.5f * sw;
        float armA = Mathf.Min(Mathf.Max(1f, lStrokeCubes) * cs, a1 - a0), armB = len * 0.85f;
        glow.Stroke(L.c0 + L.d * (a1 - armA) + nT * (L.surface + liftS), nT, L.d, sw, armA + over, c, alpha,
                    0f, (armA + over) / cs, true, false, flash, hidA ? 0.9f : 0f);
        glow.Stroke(N.c0 + N.d * (-N.surface - over) + nB * (N.surface + liftS), nB, N.d, sw, armB + over, c, alpha,
                    armA / cs, (armA + armB + over) / cs, false, true, flash, hidB ? 0.9f : 0f);
    }

    void DrawDots(in Leg L, in Leg N, float pR, bool onTarget, float strength, float dtU)
    {
        if (marks == null || !marks.Valid) return;
        float cs = L.cs, sp = 0.5f * cs, lift = 0.015f * cs;
        float t = Time.unscaledTime;
        float baseA = (onTarget ? 0.9f : 0.65f + 0.3f * (0.5f + 0.5f * Mathf.Sin(t * 4f))) * strength;
        Color c = pathColor;
        float endA = L.aLast + 0.5f * cs - 0.25f * cs;          // just short of the inner edge
        float startA = Mathf.Max(pR + 0.9f * cs, endA - pathCubes * cs);
        bool hidA = Hidden(L.nTarget, L.c0 + L.d * endA);

        // the lock-in ripple: a bright front running from the runner along the dots and round the corner
        float rippleAt = float.NaN;
        if (rippleT >= 0f)
        {
            rippleT += dtU;
            rippleAt = rippleFrom + rippleT * 22f * cs;
            if (rippleAt > endA + pathNextCubes * cs + 2f * cs) rippleT = -1f;
        }

        // on the grid (counted back from the edge), so the dots do not swim as the runner moves
        for (int k = 0; k < 200; k++)
        {
            float a = endA - k * sp;
            if (a < startA) break;
            float fadeIn = Mathf.Clamp01((a - startA) / (1.2f * cs));
            float wave = 0.5f + 0.5f * Mathf.Sin((a / cs) * 2.4f - t * 6f);      // brightness drifting toward the corner
            float rip = float.IsNaN(rippleAt) ? 0f : Mathf.Exp(-Sq((a - rippleAt) / (0.9f * cs)));
            Vector3 p = L.c0 + L.d * a + L.nTarget * (L.surface + lift);
            marks.Dot(p, L.nTarget, L.d, cs * (Mathf.Lerp(0.36f, 0.48f, wave) + 0.2f * rip), Mathf.Min(1f, baseA * fadeIn * Mathf.Lerp(0.75f, 1f, wave) + rip),
                      Color.Lerp(c, Color.white, rip * 0.6f), wave + rip, hidA ? 0.85f : 0f);
        }
        if (!N.ok) return;
        // round the corner onto the next beam's face that touches this one
        float startB = -0.5f * cs + 0.25f * cs;
        bool hidB = Hidden(N.nLand, N.c0 + N.d * startB);
        for (int k = 0; k < 40; k++)
        {
            float b = startB + k * sp;
            if (b > startB + pathNextCubes * cs) break;
            float fade = 1f - Mathf.Clamp01((b - startB) / (pathNextCubes * cs + 0.01f)) * 0.7f;
            float along = L.aLast + cs + b;                       // the same distance measure the ripple runs on
            float wave = 0.5f + 0.5f * Mathf.Sin((along / cs) * 2.4f - t * 6f);
            float rip = float.IsNaN(rippleAt) ? 0f : Mathf.Exp(-Sq((along - rippleAt) / (0.9f * cs)));
            Vector3 p = N.c0 + N.d * b + N.nLand * (N.surface + lift);
            marks.Dot(p, N.nLand, N.d, cs * (Mathf.Lerp(0.36f, 0.48f, wave) + 0.2f * rip), Mathf.Min(1f, baseA * fade * Mathf.Lerp(0.75f, 1f, wave) + rip),
                      Color.Lerp(c, Color.white, rip * 0.6f), wave + rip, hidB ? 0.85f : 0f);
        }
    }

    static float Sq(float x) => x * x;

    // ------------------------------------------------------------------ the farewell

    void BeginFarewell()
    {
        if (rig == null) return;
        farewellT = 0f;
        buddyGone = true;
        rig.Spin();
        rig.Wave();
        if (sounds && GameAudio.I != null) GameAudio.Play(Sfx.Reward, 0.45f);
    }

    void TickFarewell(float dtU)
    {
        farewellT += dtU / 1.6f;
        float t = Mathf.Clamp01(farewellT);
        float cs = legs[0].ok ? legs[0].cs : gen.cubeSize;
        float rise = Smooth(Mathf.InverseLerp(0.35f, 1f, t)) * 3.5f * cs;
        float scale = 1f - Smooth(Mathf.InverseLerp(0.6f, 1f, t));
        rig.SetAppear(scale);
        rig.Root.SetPositionAndRotation(renderedPos + lastUp * rise, renderedRot);
        Vector3 toCam = CamDir(renderedPos);
        rig.Tick(dtU, Mood.Happy, renderedPos + toCam * 10f, toCam, travel / (Mathf.Max(0.3f, hopCubes) * cs), 0f);
        if (farewellT >= 1f) { farewellT = -1f; rig.SetActive(false); }
    }

    // ------------------------------------------------------------------ the route

    Leg BuildLeg(Segment X, Segment prev, Segment next, int tutLeg)
    {
        var L = new Leg();
        if (X == null || X.cubes.Count == 0 || X.cubes[0] == null) return L;
        GameObject last = X.cubes[X.cubes.Count - 1];
        if (last == null) return L;
        L.seg = X;
        L.d = Snap(X.direction);
        if (L.d == Vector3.zero) return L;
        Transform first = X.cubes[0].transform;
        L.c0 = first.position;
        L.cs = first.lossyScale.x > 0.0001f ? first.lossyScale.x : gen.cubeSize;
        L.surface = 0.5f * L.cs * (shading != null ? shading.cubeVisualScale : 1f);

        bool turnIn = prev != null && Turn(prev.direction, X.direction);
        L.nLand = turnIn ? -Snap(prev.direction) : PerpSnap(first.up, L.d);
        L.hasNext = next != null && next.cubes.Count > 0 && next.cubes[0] != null && Turn(X.direction, next.direction)
                    && X.portalRole != 1 && next.portalRole != 2;
        // the lessons' last leg: blocks on three faces, only the opposite one open (TutorialManager.BuildObstacle)
        bool obstacleLeg = gen.TutorialLegCount > 0 && gen.TutorialLegOf(X) == gen.TutorialLegCount - 1;
        L.obstacle = obstacleLeg && phase == Phase.Lessons;
        L.nTarget = L.obstacle ? -L.nLand : L.hasNext ? Snap(next.direction) : L.nLand;

        L.aLast = Vector3.Dot(last.transform.position - L.c0, L.d);
        L.aStart = turnIn ? (HR - 1f) * L.cs : -1000f;
        L.aJunction = L.hasNext ? L.aLast + (1f - HR) * L.cs : L.aLast + 0.25f * L.cs;
        L.waitA = L.aJunction - 1.0f * L.cs;   // right at the corner, between the corner coin and the one before it
        float aObstacle = float.NegativeInfinity;
        if (obstacleLeg && tm != null)
        {
            int oi = Mathf.Clamp(tm.obstacleCubeIndex, 4, Mathf.Max(4, X.cubes.Count - 6));
            oi = Mathf.Clamp(oi, 0, X.cubes.Count - 1);
            if (X.cubes[oi] != null) aObstacle = Vector3.Dot(X.cubes[oi].transform.position - L.c0, L.d);
            if (L.obstacle) L.waitA = aObstacle - 1.6f * L.cs;
        }

        // The roll onto the target face: right after landing (on the first leg, once the run is under way; on the
        // lessons' obstacle leg after the hand-over, only once the blocks are behind).
        float ang = Vector3.Angle(L.nLand, L.nTarget);
        L.rollAngle = ang < 45f ? 0f : ang < 135f ? 90f : 180f;
        if (L.rollAngle >= 90f)
        {
            if (L.rollAngle < 135f) L.rollAxis = Vector3.Cross(L.nLand, L.nTarget).normalized;
            else
            {
                // a flip: go over the side the camera sees, so it stays in view
                Vector3 midA = Quaternion.AngleAxis(90f, L.d) * L.nLand;
                L.rollAxis = Vector3.Dot(midA, CamDir(L.c0)) >= 0f ? L.d : -L.d;
            }
            float len = (L.rollAngle > 135f ? 1.6f : 1.1f) * L.cs;
            float rs = turnIn ? L.aStart + 0.6f * L.cs : (float.IsNaN(firstLegRollA) ? L.aStart : firstLegRollA);
            if (obstacleLeg && !L.obstacle) rs = Mathf.Max(rs, aObstacle + 1.2f * L.cs);
            rs = Mathf.Min(rs, L.waitA - len - 0.4f * L.cs);
            L.rollStart = rs;
            L.rollEnd = rs + len;
        }
        L.ok = true;
        return L;
    }

    // The runner's place along legs[0] (distance from its first cube), carried on past the corner onto the next leg
    // if the generator has not moved its leg index on yet.
    float RunnerPath(in Leg a, in Leg b)
    {
        Vector3 rp = runner.transform.position;
        float p = Vector3.Dot(rp - a.c0, a.d);
        if (a.hasNext && b.ok && p >= a.aJunction - 0.02f * a.cs)
            p = Mathf.Max(p, a.aJunction + (Vector3.Dot(rp - b.c0, b.d) - b.aStart));
        return p;
    }

    void PoseAt(float p, out Vector3 pos, out Quaternion rot, out Vector3 up, out Vector3 fwd, out bool blending, out float rollU)
    {
        blending = false;
        float a = p;
        for (int i = 0; i < legs.Length; i++)
        {
            Leg L = legs[i];
            bool canGo = L.hasNext && i + 1 < legs.Length && legs[i + 1].ok;
            if (!canGo)
            {
                PoseOn(L, Mathf.Min(a, L.aJunction), out pos, out rot, out up, out rollU);
                fwd = L.d;
                return;
            }
            float J = L.aJunction, w = 0.45f * L.cs;
            if (a <= J - w) { PoseOn(L, a, out pos, out rot, out up, out rollU); fwd = L.d; return; }
            Leg N = legs[i + 1];
            float b = N.aStart + (a - J);
            if (a < J + w)
            {
                // round the inner edge: from this leg's target face onto the next leg's landing face, with a little hop
                PoseOn(L, a, out Vector3 pA, out Quaternion rA, out Vector3 uA, out _);
                PoseOn(N, b, out Vector3 pB, out Quaternion rB, out Vector3 uB, out _);
                float t = Smooth(Mathf.InverseLerp(J - w, J + w, a));
                Vector3 diag = (N.d - L.d).normalized;
                pos = Vector3.Lerp(pA, pB, t) + diag * (Mathf.Sin(t * Mathf.PI) * 0.3f * L.cs);
                rot = Quaternion.Slerp(rA, rB, t);
                up = Vector3.Slerp(uA, uB, t).normalized;
                fwd = Vector3.Slerp(L.d, N.d, t).normalized;
                blending = true;
                rollU = 0f;
                return;
            }
            a = b;
        }
        Leg last = legs[legs.Length - 1];
        PoseOn(last, Mathf.Min(a, last.aJunction), out pos, out rot, out up, out rollU);
        fwd = last.d;
    }

    static void PoseOn(in Leg L, float a, out Vector3 pos, out Quaternion rot, out Vector3 up, out float u)
    {
        if (L.rollAngle < 1f) { u = 0f; up = L.nLand; }
        else
        {
            u = Smooth(Mathf.InverseLerp(L.rollStart, L.rollEnd, a));
            up = Quaternion.AngleAxis(L.rollAngle * u, L.rollAxis) * L.nLand;
        }
        float arc = u > 0f && u < 1f ? Mathf.Sin(u * Mathf.PI) * 0.32f * L.cs : 0f;
        pos = L.c0 + L.d * a + up * (L.surface + arc);
        rot = Quaternion.LookRotation(L.d, up);
    }

    // ------------------------------------------------------------------ coins

    readonly System.Collections.Generic.HashSet<Segment> coinLegs = new System.Collections.Generic.HashSet<Segment>();
    float savedBaitChance = -1f;

    // Real game coins (pickup, sound and the tutorial's rewind restore all as usual): ONE per lesson leg, at its very
    // start, laid while the track is fresh - before each corner's lesson snapshots its coins, so a rewind puts a
    // collected one back. A new track (relaid after misses) has new legs, so it gets its own.
    void PlaceLessonCoins()
    {
        if (gen.coinPrefab == null) return;
        int count = gen.TutorialLegCount;
        for (int k = 0; k < count; k++)
        {
            Segment S = gen.TutorialSegment(k);
            if (S == null) break;
            if (!coinLegs.Add(S)) continue;
            LegStartCoin(S, k > 0 ? gen.TutorialSegment(k - 1) : null);
        }
    }

    // On the leg's first cube (coinCube), on the face the runner lands on coming round the corner - picked up right
    // after a corner made. The first leg: the face the runner starts on, just in front of it.
    void LegStartCoin(Segment S, Segment prev)
    {
        if (S.cubes.Count == 0 || S.cubes[0] == null) return;
        Vector3 d = Snap(S.direction);
        Vector3 face = prev != null && Turn(prev.direction, S.direction)
            ? -Snap(prev.direction)
            : PerpSnap(gen.firstCube != null ? gen.firstCube.up : S.cubes[0].transform.up, d);
        Coin(S, Mathf.Clamp(coinCube, 0, S.cubes.Count - 1), face, 0);
    }

    // The generator lays no coins at all while the tutorial runs (PlaceSingleCoin): lift that for this one call.
    void Coin(Segment s, int cubeIndex, Vector3 face, int indexInRun)
    {
        if (cubeIndex < 0 || cubeIndex >= s.cubes.Count || s.cubes[cubeIndex] == null) return;
        bool was = gen.tutorialActive;
        gen.tutorialActive = false;
        try { gen.TutorialCoin(s, cubeIndex, face, indexInRun); }
        finally { gen.tutorialActive = was; }
    }

    // Practice: no wrong-side bait coin runs (the game's own coins stay, on the turn face). Put back afterwards.
    void SetBaitCoins(bool on)
    {
        if (gen == null) return;
        if (!on && savedBaitChance < 0f) { savedBaitChance = gen.wrongSideRunChance; gen.wrongSideRunChance = 0f; }
        else if (on && savedBaitChance >= 0f) { gen.wrongSideRunChance = savedBaitChance; savedBaitChance = -1f; }
    }

    // ------------------------------------------------------------------ helpers

    void Note(int variant, float volume)
    {
        if (sounds && GameAudio.I != null) GameAudio.Play(Sfx.StreakNote, volume, 1f, 0f, variant);
    }

    Vector3 CamDir(Vector3 at)
    {
        if (cam == null) return Vector3.up;
        return cam.orthographic ? -cam.transform.forward : (cam.transform.position - at).normalized;
    }

    bool Hidden(Vector3 normal, Vector3 at) => cam != null && Vector3.Dot(normal, CamDir(at)) < 0.05f;

    static bool Turn(Vector3 a, Vector3 b) => Mathf.Abs(Vector3.Dot(Snap(a), Snap(b))) < 0.5f;

    static Vector3 Snap(Vector3 d)
    {
        Vector3 a = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z));
        if (a.x < 0.01f && a.y < 0.01f && a.z < 0.01f) return Vector3.zero;
        if (a.x >= a.y && a.x >= a.z) return new Vector3(Mathf.Sign(d.x), 0f, 0f);
        if (a.y >= a.z) return new Vector3(0f, Mathf.Sign(d.y), 0f);
        return new Vector3(0f, 0f, Mathf.Sign(d.z));
    }

    // A face normal for a leg heading d: `up` made square to d.
    static Vector3 PerpSnap(Vector3 up, Vector3 d)
    {
        Vector3 v = Snap(Vector3.ProjectOnPlane(up, d));
        if (v != Vector3.zero) return v;
        return Snap(Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up));
    }

    static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    static bool ReadBool(FieldInfo f, object o, bool fallback)
    {
        if (f == null || o == null) return fallback;
        object v = f.GetValue(o);
        return v is bool b ? b : fallback;
    }

    static int ReadEnum(FieldInfo f, object o, int fallback)
    {
        if (f == null || o == null) return fallback;
        object v = f.GetValue(o);
        return v != null && v.GetType().IsEnum ? System.Convert.ToInt32(v) : fallback;
    }

    static int ReadPlain(FieldInfo f, object o, int fallback)
    {
        if (f == null || o == null) return fallback;
        object v = f.GetValue(o);
        return v is int i ? i : fallback;
    }
}
