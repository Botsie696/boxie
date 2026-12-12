using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The BOSS GAMES splash. Its scene (Assets/BossSplash/BossSplash.unity) is build scene 0, so it plays once per app launch
/// (a cold start) and after RESET in Settings - never when the player comes back to the menu from a run, and never when
/// the app returns from the background (the process keeps running, scene 0 is not loaded again).
///
/// The show (about 1.7 s, then a 0.4 s iris):
///   - four characters race in from the screen edges like snakes, each leaving a light ribbon, and each draws one letter
///     of BOSS: blocks rise behind it like the game's rail, every corner sends out a ring. B = Comet, O = the Totem,
///     S = Nyx, S = Kasa. The letters close on a rising marimba arpeggio (the close-call notes, in the menu theme's key).
///   - the Totem closes its O, dives into the pit in the middle and bursts back out big (cubes fly) - the O's eye.
///   - the others hop onto their letters; GAMES stamps in underneath; a sheen runs over the logo.
///   - the picture opens like an iris from the Totem's eye straight onto the journey map, whose intro plays as it opens.
///
/// Quick on purpose (splash research: ~1.5-2.5 s of logo, tied to real loading, skippable): the menu
/// (GameLaunchRequest.MenuScene) loads in the background from the first frame and is switched on during the still hold,
/// where its activation hitch cannot be seen; the iris opens as soon as the menu has drawn. A tap skips to the hold.
/// On a slow phone the finished logo simply idles (blinks, twinkles, the sheen) until the menu is ready.
///
/// Everything is built here at runtime on layer 30, 5000 units below the world, drawn by its own camera into a
/// screen-size texture that a top overlay canvas shows - so the menu can render underneath and show through the iris.
/// This object (and all of it) survives the scene switch and destroys itself when the iris is fully open.
/// Tools > Boss Splash: Build Scene (scene + build list + launch screen), Play Splash, Tune Mode (editor: loops, no menu).
///
/// The cute pass (12-05, same timing): candy blocks (rounded bevel, a gloss dot, a jelly wobble as they land), GAMES in
/// the menu's Sniglet (like MORE WORLDS SOON) with one colour per letter, dropping in and bobbing; three hearts float up
/// as the Totem pops out; the iris opens as a heart. Lighter too: settled blocks cost nothing per frame, blocks and glows
/// are GPU-instanced, no ambient board snakes. The classic version: SceneBackups/BossSplash_Classic_2026-12-05
/// (Tools > Boss Splash > Versions).
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-500)]
public class BossSplash : MonoBehaviour
{
    public const string SceneName = "BossSplash";
    public const string TuneKey = "BossSplash.Tune";
    const int Layer = 30;
    static readonly Vector3 RigOrigin = new Vector3(0f, -5000f, 0f);
    // grid cell (gx, gz) sits at rig-local (gx - 11, gz - 3): BOSS is 23 cells wide (letters of 5, gaps of 1), 7 deep
    const float GridX = 11f, GridZ = 3f;

    public static BossSplash Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    [Header("Cast: B, O, S, S (the O's character is the Totem: it ends up in the O)")]
    public GameObject[] cast = new GameObject[4];
    public Color[] colors = { Hex(0x3FE0FF), Hex(0xFFC93A), Hex(0xFF4FA3), Hex(0x6CF25A) };

    [Header("Assets (Tools > Boss Splash > Build Scene sets these)")]
    public Shader blockShader;
    public Shader groundShader;
    public Shader glowShader;
    public Shader irisShader;
    public TMP_FontAsset font;
    [Tooltip("The close-call marimba notes A4 B4 D5 E5 F#5 A5 B5 D6 E6 F#6 A6 (the menu theme's key).")]
    public AudioClip[] marimba = new AudioClip[0];

    [Header("Timing (seconds from the first frame)")]
    public float approachStart = 0.05f;
    [Tooltip("When the first letter (B) starts; the others follow strokeStagger apart.")]
    public float strokeStart = 0.40f;
    public float strokeStagger = 0.05f;
    public float strokeTime = 0.72f;
    public float riseTime = 0.16f;
    public float hopTime = 0.26f;
    public float diveTime = 0.18f;
    public float popDelay = 0.05f;
    public float popTime = 0.28f;
    public float wordStart = 1.26f;
    public float wordStagger = 0.05f;
    public float wordPop = 0.24f;
    public float sheenStart = 1.34f;
    public float sheenTime = 0.42f;
    [Tooltip("The logo is complete and still from here: the menu is switched on (its load hitch hides in the hold), then the iris opens.")]
    public float holdAt = 1.72f;
    [Tooltip("The finished logo stays at least this long before the iris opens, however fast the menu loads.")]
    public float minHold = 0.2f;
    public float revealTime = 0.40f;

    [Header("Look")]
    public Color background = Hex(0x060A18);
    public Color boardNear = Hex(0x171E48);
    public Color boardFar = Hex(0x0B1028);
    public Color tileGap = Hex(0x05081A);
    public Color mist = Hex(0x2E2569);
    public Color stageGlow = Hex(0x3A2B8C);
    public Color shadeTint = Hex(0x3A2470);
    public Color wordColor = Hex(0xFFF1D6);
    public Color rimColor = Hex(0xFFD45A);
    [Range(30f, 85f)] public float pitch = 56f;
    public float camDistance = 60f;
    [Tooltip("Share of the screen width the 23-block logo fills.")]
    [Range(0.6f, 0.98f)] public float widthFill = 0.88f;
    [Tooltip("Where the camera aims, rig-local (the logo's centre is 0,0,0; GAMES sits in front at -z).")]
    public Vector3 aim = new Vector3(0f, 0.6f, -1.4f);
    public float totemScale = 2.4f;
    [Tooltip("The other heroes grow to this during the hop onto their letters (reads better on a phone).")]
    public float heroScale = 1.3f;
    [Range(0f, 70f)] public float totemTilt = 38f;
    [Tooltip("The big Totem's centre height, as a share of its size (lower = deeper in the pit).")]
    public float totemSink = 0.32f;
    [Tooltip("GAMES: cap height (world units), centre (rig-local).")]
    public float wordHeight = 2.7f;
    public Vector3 wordAt = new Vector3(0f, 0.9f, -6.4f);
    public float wordSpacing = 8f;
    [Range(0f, 1f)] public float volume = 0.6f;
    [Range(0, 16)] public int ambientSnakes = 0;

    [Header("Cute")]
    [Tooltip("GAMES, one colour per letter (each top lightens a little, like candy).")]
    public Color[] wordColors = { Hex(0x3FD6FF), Hex(0xFFC833), Hex(0xFF5AA6), Hex(0x6EE84C), Hex(0xFF8A3A) };
    [Range(0f, 0.6f)] public float wordTopLight = 0.2f;
    [Tooltip("The drop shadow under GAMES (like the menu's titles).")]
    public Color wordShadow = new Color(0.07f, 0.03f, 0.16f, 0.9f);
    [Range(0f, 0.3f)] public float wordOutline = 0.0f;
    [Range(0f, 0.4f)] public float wordBold = 0.12f;
    [Tooltip("Letters bob gently once they have landed (share of the cap height).")]
    [Range(0f, 0.1f)] public float wordBob = 0.04f;
    [Range(0, 5)] public int hearts = 3;
    public Color heartColor = Hex(0xFF79B8);
    [Tooltip("The iris opens as a heart (off = a circle).")]
    public bool heartIris = true;
    public Color irisRim = Hex(0xFFB6DA);
    [Range(0, 32)] public int sparkleCount = 16;

    [Header("Hand-off (music + first run)")]
    [Tooltip("A closing note sounds this long after the iris starts to open, and the music's first beat is scheduled on the same sample (GameAudio): the splash lands on the song instead of the song starting somewhere under it.")]
    [Range(0.25f, 0.8f)] public float landDelay = 0.30f;
    [Tooltip("The closing note's marimba notes (A4 = 0, B4 = 1, D5 = 2, E5 = 3, F#5 = 4, A5 = 5 ... A6 = 10). B4 + F#5: the theme intro opens on B minor.")]
    public int[] landNotes = { 1, 4 };
    [Range(0f, 1f)] public float landVolume = 0.55f;

    // ------------------------------------------------------------------ the choreography (grid cells)

    static Vector2Int V(int x, int z) => new Vector2Int(x, z);
    // each character's run in from off screen, ending where its letter starts
    static readonly Vector2Int[][] Approaches =
    {
        new[] { V(-14, 10), V(-2, 10), V(-2, 3), V(0, 3) },     // B from the left
        new[] { V(4, 23), V(4, 12), V(8, 12), V(8, 6) },        // O from the top
        new[] { V(17, -16), V(17, -2), V(12, -2), V(12, 0) },   // S from the bottom
        new[] { V(36, -4), V(18, -4), V(18, 0) },               // S from the right
    };
    // the letters, each one unbroken line (B is an Euler path: it crosses its own middle once and rides over that block)
    static readonly Vector2Int[][] Strokes =
    {
        new[] { V(0, 3), V(0, 6), V(3, 6), V(3, 3), V(4, 3), V(4, 0), V(0, 0), V(0, 3), V(2, 3) },
        new[] { V(8, 6), V(10, 6), V(10, 0), V(6, 0), V(6, 6), V(7, 6) },
        new[] { V(12, 0), V(16, 0), V(16, 3), V(12, 3), V(12, 6), V(16, 6) },
        new[] { V(18, 0), V(22, 0), V(22, 3), V(18, 3), V(18, 6), V(22, 6) },
    };
    // where each one ends up: on top of its letter, or (the Totem) in the middle of the O
    static readonly Vector2Int[] Perches = { V(3, 6), V(8, 3), V(16, 6), V(22, 6) };
    static readonly int[] LetterNotes = { 2, 4, 5, 7 };   // D5 F#5 A5 D6, then the Totem's pop on A6 + D6

    // ------------------------------------------------------------------ runtime

    class Cube
    {
        public Transform t;
        public MeshRenderer r;
        public float tSpawn;
        public Vector3 at;
        public bool settled;   // landed, wobble and flash over: nothing to update until the show is rewound
    }

    class Heart
    {
        public Transform t;
        public MeshRenderer r;
        public Vector3 from;
        public float t0, size, rise, phase;
    }

    class Actor
    {
        public int index;
        public bool dive;
        public Color color;
        public Transform root, visual;
        public Vector3[] approach, stroke;
        public float[] approachS, strokeS;
        public float approachLen, strokeLen;
        public float tStroke0, tStroke1, v0, v1;
        public Vector3 perch;
        public TrailRenderer trail;
        public Transform trailT;
        public Quaternion yaw = Quaternion.identity;
        public bool yawSet;
        public readonly List<Cube> cubes = new List<Cube>();
        public readonly List<float> bumps = new List<float>();
        public Vector4 shadow;
        public HeroStrands[] strands;
        public HeroCloth[] cloths;
    }

    class Ring
    {
        public Transform t;
        public MeshRenderer r;
        public float t0, size, life;
        public Color color;
    }

    class Bit
    {
        public Transform t;
        public MeshRenderer r;
        public Vector3 v, axis;
        public float spin, size;
        public Color color;
    }

    class Sparkle
    {
        public Transform t;
        public MeshRenderer r;
        public float size, period, phase;
        public Color color;
    }

    class Wanderer
    {
        public Vector2Int cell, dir;
        public float along, speed;
        public TrailRenderer trail;
        public Transform emitter, head;
        public MeshRenderer headR;
        public Color color;
    }

    struct Note { public float t; public int clip; public float vol; }

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int FlashId = Shader.PropertyToID("_Flash");
    static readonly int OriginId = Shader.PropertyToID("_SplashOrigin");
    static readonly int TimeId = Shader.PropertyToID("_SplashTime");
    static readonly int SheenId = Shader.PropertyToID("_SplashSheen");
    static readonly int RevealId = Shader.PropertyToID("_Reveal");
    static readonly int HoleId = Shader.PropertyToID("_Hole");
    static readonly int HoleAmtId = Shader.PropertyToID("_HoleAmt");
    static readonly int HoleGlowId = Shader.PropertyToID("_HoleGlow");
    static readonly int PoolsId = Shader.PropertyToID("_Pools");
    static readonly int PoolColsId = Shader.PropertyToID("_PoolCols");
    static readonly int ShadowsId = Shader.PropertyToID("_Shadows");
    static readonly int CenterId = Shader.PropertyToID("_Center");
    static readonly int RadiusId = Shader.PropertyToID("_Radius");
    static readonly int ZoomId = Shader.PropertyToID("_Zoom");
    static readonly int AspectId = Shader.PropertyToID("_Aspect");
    const float JellyTime = 0.3f;   // a block's wobble after it lands
    const float HeartLife = 0.95f;

    Transform rig;
    Camera cam, clearCam;
    RenderTexture rt;
    int rtW, rtH;
    bool customSize;
    RawImage screen;
    Material blockMat, groundMat, ribbonMat, discMat, ringMat, starMat, heartMat, irisMat, wordMat;
    readonly List<Material> owned = new List<Material>();
    MaterialPropertyBlock mpb;
    Mesh cubeMesh, quadMesh;
    AudioSource audioSrc;
    AudioListener listener;
    bool sfxOn = true;
    float sfxVolume = 1f;

    readonly List<Actor> actors = new List<Actor>();
    readonly List<Ring> rings = new List<Ring>();
    readonly List<Bit> bits = new List<Bit>();
    readonly List<Sparkle> sparkles = new List<Sparkle>();
    readonly List<Wanderer> wanderers = new List<Wanderer>();
    readonly List<Heart> heartList = new List<Heart>();
    readonly List<Note> notes = new List<Note>();
    readonly List<GameObject> warm = new List<GameObject>();
    readonly Vector4[] pools = new Vector4[5];
    readonly Vector4[] poolCols = new Vector4[5];
    readonly Vector4[] shadows = new Vector4[4];

    TextMeshPro word;
    Transform wordT;
    Vector3[] wordBase;
    Color32[] wordCols;
    float wordHalfW;
    bool wordStill;   // every letter landed and the bob off: the glyph mesh is left alone
    MeshRenderer wordGlowR;

    Vector3 holeCentre;
    float diveT0, popT0;

    float T, prevT;
    int frame;
    bool frozen;
    float freezeAt = -1f;
    enum Phase { Play, Hold, Reveal }
    Phase phase;
    AsyncOperation op;
    bool activated, menuLoaded, tune, broken;
    int menuFrame;
    // 2026-12-06 (phone: "splash to menu stutters or gets stuck for like a second"): the menu's first frames are its heavy
    // ones (activation leftovers, first-use shaders, first canvas builds). The held logo covers them; the iris opens once
    // the menu runs calm frames (SettleFrames under SettleDt), or after SettleMax at most, so it never opens on a hitch.
    const int SettleFrames = 3;
    const float SettleDt = 1f / 30f, SettleMax = 0.9f;
    int calmFrames;
    // 2026-12-08 (build 3_27; user: fresh TestFlight install "stuck at splash screen ending before heading to tutorial,
    // stuck for like 3-4 seconds ... logo moving"): a new player's first start holds the finished logo as a NATIVE
    // picture (LaunchFreeze.BeginAt, iPhone) that keeps zooming slowly toward the Totem's eye while Unity is busy - the game
    // scene's activation and the phone's first shader compiles cannot draw a frame, the native zoom runs in iOS's render
    // server anyway. The game scene is only activated once the picture is up. The splash's own screen follows the same
    // zoom curve (HeldZoom), so the picture fades back into the live splash at the iris without a jump; the iris then opens
    // from the eye as before (its zoom on top). The game may take longer to settle meanwhile (SettleMaxHeld): it is not
    // seen. Editor: the same as a Unity overlay (pauses in long frames) to see the hand-back. Android: unchanged.
    //
    // 2026-12-08 (3_28; user: "still loads way too long ... looks like its stuck ... load the screen with more animations,
    // find a way to start the tutorial faster"): the native picture now goes up as soon as the show ends (the whole wait is
    // covered, not only the switch), with floating candy hearts, twinkles and bouncing loading dots drawn by iOS / Android
    // themselves (LaunchFreeze deco 1) - alive whatever Unity is doing. Under it the tutorial's graphics are compiled on
    // worker threads (ShaderWarmup's shipped collections, started at launch) and the game must run smooth frames before the
    // iris opens, so the first level never opens on a stuck frame.
    public static float HoldZoomTo = 1.18f, HoldZoomSeconds = 8f, HoldFade = 0.25f;
    const float SettleMaxHeld = 3.5f;
    const int SettleFramesHeld = 8;
    const float WarmupWaitMax = 5f;   // seconds after the game is in: the background shader compile of the first level
    const int HoldPictureMaxWait = 12;   // frames for the GPU read-back before the game is activated anyway
    int holdPicture;                     // 0 = not asked, 1 = capturing, 2 = up (or given up)
    int holdPictureFrame;
    float holdShownAt = -1f, handBackAt = -1f;
    float menuAt;
    float revealK;
    ThreadPriority oldPriority;
    System.Random rng;

    /// <summary>Seconds into the show (test hook).</summary>
    public float DebugTime => T;
    /// <summary>True while a DebugShot is being taken.</summary>
    public static bool ShotBusy { get; private set; }

    // ------------------------------------------------------------------ lifetime

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        SplashGate.Holding = true;
        SplashGate.IntoGame = false;
        SplashGate.HasFocus = false;
        SplashGate.LandDsp = 0;
        wokeAt = Time.realtimeSinceStartup;
        Application.targetFrameRate = 60;
        Time.timeScale = 1f;   // the saved TimeManager says 0 (the menu always set 1); hair, cloth and ribbons run on scaled time
#if UNITY_EDITOR
        tune = UnityEditor.EditorPrefs.GetBool(TuneKey, false);
#endif
        oldPriority = Application.backgroundLoadingPriority;
        Application.backgroundLoadingPriority = ThreadPriority.Normal;   // load the menu briskly; the show stays smooth
        SaveSystem.EnsureLoaded();
        if (SaveSystem.Data != null && SaveSystem.Data.settings != null)
        {
            sfxOn = !SaveSystem.Data.settings.sfxOff;
            sfxVolume = SaveSystem.Data.settings.sfxVolume;
        }
        rng = new System.Random(20261204);
        try { Build(); }
        catch (System.Exception e)
        {
            // never stand between the player and the menu: no show, straight on
            Debug.LogException(e);
            broken = true;
            SplashGate.Holding = false;
            if (screen != null) screen.enabled = false;
        }
    }

    IEnumerator Start()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (tune && !broken) yield break;
        // A new player (the tutorial not done yet, 3.15 the game scene): straight into level 1, where the lessons start the
        // game, and after "YOU'RE READY!" level 1 carries on (Tut313Buddy.firstRunToMenu off). Everyone else: the journey menu.
        if (FirstRunToGame)
        {
            SplashGate.IntoGame = true;   // SplashMatchCut: the game opens on a close-up of the runner where the Totem's eye was
            op = GameLaunchRequest.LoadGame(1, broken);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[BossSplash] first run: straight into level 1 (tutorial), the menu comes after it");
#endif
            yield break;
        }
        string menu = GameLaunchRequest.MenuScene;
        op = Application.CanStreamedLevelBeLoaded(menu) ? SceneManager.LoadSceneAsync(menu) : SceneManager.LoadSceneAsync(1);
        if (op != null) op.allowSceneActivation = broken;
        else Debug.LogWarning("[BossSplash] no menu scene to load");
        if (!broken) AppOpenAds.SplashStarted();   // app-open ad between the splash and the menu (off for now, see AppOpenAds)
    }

    static bool FirstRunToGame => !TutorialManager.Completed && GameLaunchRequest.Is315Family(GameLaunchRequest.PlayScene);

    void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (s.name == SceneName || mode != LoadSceneMode.Single) return;
        if (broken) { Destroy(gameObject); return; }
        menuLoaded = true;
        menuFrame = Time.frameCount;
        menuAt = Time.realtimeSinceStartup;
        calmFrames = 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[BossSplash] menu " + s.name + " in at " + Since.ToString("0.00") + " s (show T " + T.ToString("0.00") + ")");
#endif
        if (clearCam != null) clearCam.enabled = false;   // the menu's cameras draw the screen from now on
        if (listener != null && FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length > 1) listener.enabled = false;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        SplashGate.Holding = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (holdPicture > 0) LaunchFreeze.End(0.2f);   // never left over the game
        Application.backgroundLoadingPriority = oldPriority;
        if (cam != null) cam.targetTexture = null;
        if (rt != null) { rt.Release(); Destroy(rt); }
        foreach (Material m in owned) if (m != null) Destroy(m);
    }

    void Update()
    {
        if (broken) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);   // a load hitch pauses the show, it never skips it
        frame++;
        EnsureTarget();
        FitCamera();

        prevT = T;
        if (!frozen)
        {
            T += dt;
            if (freezeAt >= 0f && T >= freezeAt) { T = freezeAt; frozen = true; freezeAt = -1f; }
        }

        if (phase == Phase.Play)
        {
            if (frame > 3 && !frozen && Tapped()) SkipToHold();
            else if (T >= holdAt) phase = Phase.Hold;
        }
        if (phase == Phase.Hold)
        {
            if (tune)
            {
                if (!frozen && freezeAt < 0f && T > holdAt + 1.4f) Restart();
            }
            else
            {
                if (SplashGate.IntoGame && holdPicture == 0) HoldPictureReady();   // 12-08: the moving picture covers the whole wait
                if (!activated && op != null && op.progress >= 0.9f && HoldPictureReady()) { op.allowSceneActivation = true; activated = true; }
                // an app-open ad (if this launch earned one) shows over the held last frame; the iris opens once it is closed
                if (menuLoaded && Time.frameCount > menuFrame + 1)
                    calmFrames = Time.unscaledDeltaTime <= SettleDt ? calmFrames + 1 : 0;
                float settleMax = LaunchFreeze.MovesOnItsOwn ? SettleMaxHeld : SettleMax;
                int settleFrames = LaunchFreeze.MovesOnItsOwn ? SettleFramesHeld : SettleFrames;
                bool settled = calmFrames >= settleFrames || (menuLoaded && Time.realtimeSinceStartup - menuAt >= settleMax);
                // 12-07: a new player's first game also waits for FirstSightWarmup (the tutorial's shaders compiled under the logo)
                if (menuLoaded && Time.frameCount >= menuFrame + 2 && settled && T >= holdAt + minHold && !AppOpenAds.HoldsSplash()
                    && !FirstSightWarmup.Busy && !WaitingForWarmup())
                {
                    // 12-08: the held picture first dissolves into the live splash (same zoom, both still), then the iris opens
                    if (handBackAt < 0f && holdPicture > 0 && (LaunchFreeze.Showing || LaunchFreeze.Pending))
                    {
                        LaunchFreeze.End(HoldFade);
                        handBackAt = Time.realtimeSinceStartup + HoldFade;
                    }
                    else if (handBackAt < 0f || Time.realtimeSinceStartup >= handBackAt) BeginReveal();
                }
            }
        }

        Animate(T, dt);
        if (holdShownAt < 0f && holdPicture > 0 && LaunchFreeze.ShownAt >= 0f) holdShownAt = LaunchFreeze.ShownAt;
        if (phase == Phase.Hold && holdShownAt >= 0f) irisMat.SetFloat(ZoomId, HeldZoom);   // the live splash under the picture zooms with it
        if (phase == Phase.Hold && !tune) PublishFocus();   // the game (loading under the logo) frames its runner on the eye
        if (phase == Phase.Reveal) UpdateReveal(dt);
    }

    static bool Tapped()
    {
        if (Input.GetMouseButtonDown(0)) return true;
        for (int i = 0; i < Input.touchCount; i++) if (Input.GetTouch(i).phase == TouchPhase.Began) return true;
        return false;
    }

    void SkipToHold()
    {
        T = prevT = holdAt;
        phase = Phase.Hold;
        foreach (Actor a in actors) a.trail.Clear();
    }

    void Restart()
    {
        T = prevT = 0f;
        frame = 0;
        phase = Phase.Play;
        foreach (Actor a in actors) { a.trail.Clear(); a.yawSet = false; }
        ResetWanderers();
    }

    // ------------------------------------------------------------------ the iris

    // A new player's first start: hold the finished logo as a moving picture before the game scene activates (see fields).
    bool UseHoldPicture => SplashGate.IntoGame && LaunchFreeze.Enabled && (LaunchFreeze.HasNative || Application.isEditor) && irisMat != null && rt != null;

    /// <summary>True once the game scene may activate: at once without the hold picture; with it, once the picture is up
    /// (or the read-back took too long - then the old way).</summary>
    bool HoldPictureReady()
    {
        if (holdPicture == 2) return true;
        if (holdPicture == 0)
        {
            if (!UseHoldPicture) { holdPicture = 2; return true; }
            PublishFocus();
            Vector2 f = SplashGate.Focus;
            irisMat.SetVector(CenterId, new Vector4(f.x, f.y, 0f, 0f));   // the zoom's centre: the eye (no change at zoom 1)
            irisMat.SetFloat(ZoomId, 1f);
            if (LaunchFreeze.BeginAt(rt, irisMat, f, HoldZoomTo, HoldZoomSeconds, 1) == null) { holdPicture = 2; return true; }
            holdPicture = 1;
            holdPictureFrame = frame;
            return false;
        }
        if (LaunchFreeze.Showing || !LaunchFreeze.Pending || frame - holdPictureFrame > HoldPictureMaxWait)
        {
            holdPicture = 2;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[BossSplash] hold picture " + (LaunchFreeze.Showing ? (LaunchFreeze.MovesOnItsOwn ? "up (native)" : "up (unity)") : "not up") +
                      " after " + (frame - holdPictureFrame) + " frames - game activates");
#endif
            return true;
        }
        return false;
    }

    /// <summary>A new player's game waits (under the moving picture) for the background compile of the tutorial's and level
    /// 1's graphics (ShaderWarmup, worker threads) - at most WarmupWaitMax after the game is in.</summary>
    bool WaitingForWarmup() => SplashGate.IntoGame && ShaderWarmup.Warming && Time.realtimeSinceStartup - menuAt < WarmupWaitMax;

    /// <summary>The held picture's zoom now (1 without one): the splash's own screen follows it.</summary>
    float HeldZoom => holdShownAt >= 0f ? LaunchFreeze.ZoomAt(Time.realtimeSinceStartup - holdShownAt, HoldZoomTo, HoldZoomSeconds) : 1f;

    void BeginReveal()
    {
        phase = Phase.Reveal;
        revealK = 0f;
        if (holdPicture > 0) LaunchFreeze.End(0f);   // normally gone already (handBackAt)
        SplashGate.Holding = false;   // the menu's intro plays as the iris opens
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[BossSplash] reveal at " + Since.ToString("0.00") + " s (show T " + T.ToString("0.00") + ")");
#endif
        PublishFocus();
        irisMat.SetVector(CenterId, new Vector4(SplashGate.Focus.x, SplashGate.Focus.y, 0f, 0f));
        // The closing note, and the music's first beat on the very same sample (GameAudio reads LandDsp)
        SplashGate.LandDsp = AudioSettings.dspTime + Mathf.Max(0.25f, landDelay);
        PlayLanding(SplashGate.LandDsp);
    }

    // Where the iris opens (the Totem's eye, viewport 0..1) and how tall the Totem stands on screen (share of the height).
    void PublishFocus()
    {
        Actor totem = actors[1];
        Vector3 eye = totem.visual.TransformPoint(new Vector3(0f, 0f, 0.56f));
        Vector3 vp = cam.WorldToViewportPoint(eye);
        SplashGate.Focus = new Vector2(Mathf.Clamp01(vp.x), Mathf.Clamp01(vp.y));
        SplashGate.FocusHeight = ScreenHeightOf(totem.visual, ref totemRends, cam) * HeldZoom;   // the hold's zoom is about the eye
        SplashGate.HasFocus = true;
    }

    Renderer[] totemRends;

    /// <summary>The on-screen height (share of the screen height) of the meshes under `root`, as `c` draws them. Also used
    /// by SplashMatchCut for the runner, so both sides measure the same way.</summary>
    public static float ScreenHeightOf(Transform root, ref Renderer[] cache, Camera c)
    {
        if (root == null || c == null) return 0f;
        if (cache == null) cache = root.GetComponentsInChildren<Renderer>(true);
        bool any = false;
        Bounds b = default;
        foreach (Renderer r in cache)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any) return 0f;
        float lo = float.MaxValue, hi = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            float y = c.WorldToViewportPoint(p).y;
            lo = Mathf.Min(lo, y);
            hi = Mathf.Max(hi, y);
        }
        return Mathf.Max(0f, hi - lo);
    }

    // The closing note on its own object: the splash is gone 0.4 s after the iris starts, the note rings on past that.
    void PlayLanding(double dsp)
    {
        if (!sfxOn || landNotes == null || marimba == null || landVolume <= 0f) return;
        GameObject go = null;
        float longest = 0f;
        foreach (int n in landNotes)
        {
            if (n < 0 || n >= marimba.Length || marimba[n] == null) continue;
            if (go == null)
            {
                go = new GameObject("BossSplash Landing");
                DontDestroyOnLoad(go);
            }
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.priority = 32;
            src.clip = marimba[n];
            src.volume = Mathf.Clamp01(landVolume * volume * sfxVolume);
            src.PlayScheduled(dsp);
            longest = Mathf.Max(longest, marimba[n].length);
        }
        if (go != null) Destroy(go, (float)(dsp - AudioSettings.dspTime) + longest + 0.25f);
    }

    void UpdateReveal(float dt)
    {
        revealK = Mathf.Min(1f, revealK + dt / Mathf.Max(0.05f, revealTime));
        if (DebugRevealStop >= 0f && revealK > DebugRevealStop) revealK = DebugRevealStop;
        float aspect = rtW / (float)Mathf.Max(1, rtH);
        Vector4 c = irisMat.GetVector(CenterId);
        float maxR = 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector2 corner = new Vector2(i & 1, i >> 1);
            maxR = Mathf.Max(maxR, new Vector2((corner.x - c.x) * aspect, corner.y - c.y).magnitude);
        }
        float k = revealK;
        // a heart's narrowest reach from its centre is ~0.71 of its "radius" (half height): grow it that much more
        float cover = heartIris ? 1.45f : 1f;
        irisMat.SetFloat(RadiusId, (maxR + 0.06f) * cover * Mathf.Pow(k, 1.9f));   // a pupil first, then it rushes open
        irisMat.SetFloat(ZoomId, HeldZoom * (1f + 0.45f * k * k));
        if (revealK >= 1f)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log("[BossSplash] done at " + Since.ToString("0.00") + " s");
#endif
            Destroy(gameObject);
        }
    }

    // ------------------------------------------------------------------ the target texture and the camera

    void EnsureTarget()
    {
        if (customSize) return;
        int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
        if (rt != null && w == rtW && h == rtH) return;
        MakeTarget(w, h);
    }

    void MakeTarget(int w, int h)
    {
        if (rt != null)
        {
            cam.targetTexture = null;
            rt.Release();
            Destroy(rt);
        }
        rtW = w;
        rtH = h;
        bool iOS = Application.platform == RuntimePlatform.IPhonePlayer;
        var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 24)
        {
            msaaSamples = Application.isMobilePlatform && !iOS ? 2 : 4,
            sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear,
            useMipMap = false,
            autoGenerateMips = false,
        };
        rt = new RenderTexture(desc) { name = "BossSplash", memorylessMode = RenderTextureMemoryless.Depth | RenderTextureMemoryless.MSAA };
        rt.Create();
        cam.targetTexture = rt;
        if (screen != null) screen.texture = rt;
        if (irisMat != null) irisMat.SetFloat(AspectId, w / (float)h);
    }

    void FitCamera()
    {
        float aspect = rtW / (float)Mathf.Max(1, rtH);
        Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
        Vector3 target = rig.TransformPoint(aim);
        cam.transform.SetPositionAndRotation(target - rot * Vector3.forward * camDistance, rot);
        float tanH = (11.5f / widthFill) / camDistance;                  // the logo is 23 blocks wide
        float tanV = Mathf.Max(tanH / aspect, 8.5f / camDistance);       // wide screens: keep the whole lockup in
        cam.fieldOfView = 2f * Mathf.Atan(tanV) * Mathf.Rad2Deg;
        cam.aspect = aspect;
    }

    // ------------------------------------------------------------------ build

    static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    static Vector3 Cell(Vector2Int c, float y = 0f) => new Vector3(c.x - GridX, y, c.y - GridZ);
    static Vector4 Lin(Color c) { Color l = c.linear; return new Vector4(l.r, l.g, l.b, 1f); }

    void Build()
    {
        mpb = new MaterialPropertyBlock();
        cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        rig = new GameObject("Rig").transform;
        rig.SetParent(transform, false);
        rig.position = RigOrigin;

        BuildMaterials();
        BuildCameras();
        BuildScreen();
        BuildGround();
        BuildActors();
        BuildBits();
        BuildWord();
        BuildSparkles();
        BuildHearts();
        BuildWanderers();
        BuildAudio();
        BuildWarmup();
        SetLayer(rig, Layer);
        EnsureTarget();
        FitCamera();
        Animate(0f, 0f);
    }

    Material Own(Material m) { owned.Add(m); return m; }

    Material GlowMat(int shape, string name)
    {
        var m = Own(new Material(glowShader) { name = "BossSplash " + name, enableInstancing = true });
        m.SetFloat("_Shape", shape);
        return m;
    }

    void BuildMaterials()
    {
        if (blockShader == null) blockShader = Shader.Find("BossSplash/Block");
        if (groundShader == null) groundShader = Shader.Find("BossSplash/Ground");
        if (glowShader == null) glowShader = Shader.Find("BossSplash/Glow");
        if (irisShader == null) irisShader = Shader.Find("BossSplash/Iris");
        // instanced: every block and confetti cube (all one mesh, colour per block) draws in a handful of calls
        blockMat = Own(new Material(blockShader) { name = "BossSplash Block", enableInstancing = true });
        blockMat.SetColor("_Shade", shadeTint);
        groundMat = Own(new Material(groundShader) { name = "BossSplash Ground" });
        groundMat.SetColor("_Near", boardNear);
        groundMat.SetColor("_Far", boardFar);
        groundMat.SetColor("_Gap", tileGap);
        groundMat.SetColor("_Mist", mist);
        groundMat.SetColor("_Bg", background);
        groundMat.SetColor("_HoleColor", rimColor);
        discMat = GlowMat(0, "Disc");
        ringMat = GlowMat(1, "Ring");
        ribbonMat = GlowMat(2, "Ribbon");
        starMat = GlowMat(3, "Star");
        heartMat = GlowMat(5, "Heart");
        irisMat = Own(new Material(irisShader) { name = "BossSplash Iris" });
        irisMat.SetColor("_RimColor", irisRim);
        irisMat.SetFloat("_Shape", heartIris ? 1f : 0f);
        irisMat.SetColor("_MistTop", mist);
        irisMat.SetFloat(RadiusId, 0f);
        irisMat.SetFloat(ZoomId, 1f);
    }

    void BuildCameras()
    {
        var cg = new GameObject("SplashCamera");
        cg.transform.SetParent(transform, false);
        cam = cg.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        cam.cullingMask = 1 << Layer;
        cam.depth = 50f;
        cam.nearClipPlane = 2f;
        cam.farClipPlane = 600f;
        cam.allowHDR = false;
        cam.allowMSAA = true;
        cam.useOcclusionCulling = false;
        Lean(cam);

        // something must draw the screen itself until the menu's cameras exist (the top canvas covers it)
        var cc = new GameObject("ScreenClear");
        cc.transform.SetParent(transform, false);
        clearCam = cc.AddComponent<Camera>();
        clearCam.clearFlags = CameraClearFlags.SolidColor;
        clearCam.backgroundColor = background;
        clearCam.cullingMask = 0;
        clearCam.depth = -100f;
        clearCam.allowHDR = false;
        clearCam.allowMSAA = false;
        clearCam.useOcclusionCulling = false;
        Lean(clearCam);
    }

    static void Lean(Camera c)
    {
        UniversalAdditionalCameraData d = c.GetUniversalAdditionalCameraData();
        d.renderPostProcessing = false;
        d.renderShadows = false;
        d.antialiasing = AntialiasingMode.None;
        d.requiresDepthOption = CameraOverrideOption.Off;
        d.requiresColorOption = CameraOverrideOption.Off;
        d.stopNaN = false;
        d.dithering = false;
    }

    void BuildScreen()
    {
        var cv = new GameObject("SplashScreen", typeof(RectTransform));
        cv.transform.SetParent(transform, false);
        var canvas = cv.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;   // over every menu canvas
        cv.AddComponent<GraphicRaycaster>();   // swallows taps until the iris is open
        var img = new GameObject("Splash", typeof(RectTransform));
        img.transform.SetParent(cv.transform, false);
        var r = (RectTransform)img.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        screen = img.AddComponent<RawImage>();
        screen.material = irisMat;
        screen.raycastTarget = true;
    }

    GameObject Quad(string name, Material m, Transform parent, out MeshRenderer r)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
        r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return go;
    }

    GameObject Block(string name, Transform parent, out MeshRenderer r)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
        r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = blockMat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return go;
    }

    void BuildGround()
    {
        GameObject g = Quad("Board", groundMat, rig, out _);
        g.transform.localPosition = new Vector3(0f, 0f, 35f);
        g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        g.transform.localScale = new Vector3(150f, 180f, 1f);
        // the pit = the inside of the O (cells 7..9 x 1..5)
        holeCentre = Cell(Perches[1]);
        groundMat.SetVector(HoleId, new Vector4(holeCentre.x, holeCentre.z, 1.5f, 2.5f));
    }

    static Vector3[] ToLocal(Vector2Int[] pts)
    {
        var v = new Vector3[pts.Length];
        for (int i = 0; i < pts.Length; i++) v[i] = Cell(pts[i]);
        return v;
    }

    static float[] Cumulative(Vector3[] p, out float total)
    {
        var s = new float[p.Length];
        for (int i = 1; i < p.Length; i++) s[i] = s[i - 1] + Vector3.Distance(p[i - 1], p[i]);
        total = s[p.Length - 1];
        return s;
    }

    static Vector3 PointAt(Vector3[] p, float[] s, float at, out Vector3 dir)
    {
        int n = p.Length;
        at = Mathf.Clamp(at, 0f, s[n - 1]);
        int i = 0;
        while (i < n - 2 && at > s[i + 1]) i++;
        float len = Mathf.Max(1e-4f, s[i + 1] - s[i]);
        dir = (p[i + 1] - p[i]) / len;
        return Vector3.Lerp(p[i], p[i + 1], (at - s[i]) / len);
    }

    // distance along the run in at time t (it decelerates from v0 into the letter's speed v1)
    float ApproachS(Actor a, float t)
    {
        float d = Mathf.Max(0.01f, a.tStroke0 - approachStart);
        float tau = Mathf.Clamp(t - approachStart, 0f, d);
        return a.v0 * tau + (a.v1 - a.v0) * tau * tau / (2f * d);
    }

    float ApproachTimeAt(Actor a, float s)
    {
        float lo = approachStart, hi = a.tStroke0;
        for (int i = 0; i < 24; i++)
        {
            float mid = (lo + hi) * 0.5f;
            if (ApproachS(a, mid) < s) lo = mid; else hi = mid;
        }
        return hi;
    }

    void BuildActors()
    {
        for (int i = 0; i < 4; i++)
        {
            var a = new Actor { index = i, dive = i == 1, color = i < colors.Length ? colors[i] : Color.white };
            a.root = new GameObject("Actor " + "BOSS"[i] + (i == 3 ? "2" : "")).transform;
            a.root.SetParent(rig, false);
            a.visual = new GameObject("Visual").transform;
            a.visual.SetParent(a.root, false);
            GameObject prefab = i < cast.Length ? cast[i] : null;
            if (prefab != null)
            {
                GameObject ch = Instantiate(prefab, a.visual, false);
                ch.transform.localPosition = Vector3.zero;
                ch.transform.localRotation = Quaternion.identity;
                var hero = ch.GetComponentInChildren<HeroCharacter>();
                if (hero != null) hero.viewCamera = cam;   // its eye looks up at us
                a.strands = ch.GetComponentsInChildren<HeroStrands>(true);
                a.cloths = ch.GetComponentsInChildren<HeroCloth>(true);
                foreach (Renderer r in ch.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
            else
            {
                Block("Stand-in", a.visual, out MeshRenderer r);
                mpb.Clear();
                mpb.SetColor(ColorId, a.color);
                r.SetPropertyBlock(mpb);
            }

            a.approach = ToLocal(Approaches[i]);
            a.approachS = Cumulative(a.approach, out a.approachLen);
            a.stroke = ToLocal(Strokes[i]);
            a.strokeS = Cumulative(a.stroke, out a.strokeLen);
            a.tStroke0 = strokeStart + strokeStagger * i;
            a.tStroke1 = a.tStroke0 + strokeTime;
            a.v1 = a.strokeLen / strokeTime;
            float d = Mathf.Max(0.01f, a.tStroke0 - approachStart);
            a.v0 = Mathf.Max(a.v1, 2f * a.approachLen / d - a.v1);
            a.perch = Cell(Perches[i]);

            // the ribbon it leaves behind (lying on the board)
            var tg = new GameObject("Ribbon");
            tg.transform.SetParent(rig, false);
            tg.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // faces up
            a.trailT = tg.transform;
            a.trail = tg.AddComponent<TrailRenderer>();
            a.trail.time = 0.32f;
            a.trail.minVertexDistance = 0.08f;
            a.trail.widthMultiplier = 0.85f;
            a.trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f));
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(a.color, 0.22f), new GradientColorKey(a.color, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.3f), new GradientAlphaKey(0f, 1f) });
            a.trail.colorGradient = grad;
            a.trail.alignment = LineAlignment.TransformZ;
            a.trail.numCornerVertices = 3;
            a.trail.numCapVertices = 2;
            a.trail.textureMode = LineTextureMode.Stretch;
            a.trail.sharedMaterial = ribbonMat;
            a.trail.shadowCastingMode = ShadowCastingMode.Off;
            a.trail.receiveShadows = false;
            a.trail.emitting = false;

            // the letter's blocks, in the order the head passes them
            var byCell = new HashSet<Vector2Int>();
            Vector2Int[] pts = Strokes[i];
            float s = 0f;
            AddCube(a, pts[0], 0f, byCell);
            for (int k = 0; k < pts.Length - 1; k++)
            {
                Vector2Int step = new Vector2Int(System.Math.Sign(pts[k + 1].x - pts[k].x), System.Math.Sign(pts[k + 1].y - pts[k].y));
                Vector2Int c = pts[k];
                while (c != pts[k + 1])
                {
                    c += step;
                    s += 1f;
                    if (byCell.Contains(c)) a.bumps.Add(s);   // crossing its own body: ride over that block
                    else AddCube(a, c, s, byCell);
                }
            }

            // a ring at every corner, on the way in and in the letter
            for (int k = 1; k < a.approach.Length - 1; k++)
                AddRing(ApproachTimeAt(a, a.approachS[k]), a.approach[k], a.color, 2.0f, 0.36f, 0.7f);
            AddRing(a.tStroke0, a.stroke[0], a.color, 2.4f, 0.38f, 1f);
            for (int k = 1; k < a.stroke.Length - 1; k++)
                AddRing(a.tStroke0 + a.strokeS[k] / a.v1, a.stroke[k], a.color, 2.4f, 0.38f, 1f);

            notes.Add(new Note { t = a.tStroke1, clip = LetterNotes[i], vol = 0.55f + 0.08f * i });
            actors.Add(a);
        }

        Actor totem = actors[1];
        diveT0 = totem.tStroke1;
        popT0 = diveT0 + diveTime + popDelay;
        AddRing(popT0 + 0.02f, holeCentre, rimColor, 9f, 0.55f, 1.2f);
        AddRing(popT0 + 0.10f, holeCentre, Color.white, 6f, 0.45f, 0.6f);
        notes.Add(new Note { t = popT0 + 0.02f, clip = 10, vol = 0.75f });
        notes.Add(new Note { t = popT0 + 0.02f, clip = 7, vol = 0.45f });
    }

    void AddCube(Actor a, Vector2Int c, float s, HashSet<Vector2Int> byCell)
    {
        byCell.Add(c);
        GameObject go = Block("Block " + c.x + "," + c.y, rig, out MeshRenderer r);
        r.enabled = false;
        bool last = s >= a.strokeLen - 0.01f;
        // a block rises once the head has moved on; the last one rises as the character leaves it (or lifts it)
        float tSpawn = last ? a.tStroke1 + 0.03f : a.tStroke0 + (s + 0.55f) / a.v1;
        a.cubes.Add(new Cube { t = go.transform, r = r, tSpawn = tSpawn, at = Cell(c, 0.5f) });
    }

    void AddRing(float t0, Vector3 at, Color color, float size, float life, float strength)
    {
        GameObject go = Quad("Ring", ringMat, rig, out MeshRenderer r);
        go.transform.localPosition = new Vector3(at.x, 0.03f, at.z);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        r.enabled = false;
        color.a = strength;
        rings.Add(new Ring { t = go.transform, r = r, t0 = t0, size = size, life = life, color = color });
    }

    void BuildBits()
    {
        for (int i = 0; i < 22; i++)
        {
            GameObject go = Block("Confetti", rig, out MeshRenderer r);
            r.enabled = false;
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float out1 = 3.5f + (float)rng.NextDouble() * 6f;
            bits.Add(new Bit
            {
                t = go.transform,
                r = r,
                v = new Vector3(Mathf.Cos(ang) * out1, 9f + (float)rng.NextDouble() * 7f, Mathf.Sin(ang) * out1 * 0.7f),
                axis = Random.onUnitSphere,
                spin = 360f + (float)rng.NextDouble() * 720f,
                size = 0.17f + (float)rng.NextDouble() * 0.15f,
                color = i % 5 == 4 ? Color.white : colors[i % 4],
            });
        }
    }

    void BuildWord()
    {
        if (font == null) return;
        var wg = new GameObject("GAMES", typeof(RectTransform));   // TextMeshPro needs a RectTransform (it would swap the Transform)
        wg.transform.SetParent(rig, false);
        word = wg.AddComponent<TextMeshPro>();
        wordT = word.transform;
        word.font = font;
        // the menu's chunky Sniglet with a soft drop shadow (OUTLINE_ON + UNDERLAY_ON together: the variant TMP's own
        // Resources drop-shadow materials ship, so it is never stripped from a build)
        wordMat = Own(new Material(font.material) { name = "BossSplash GAMES" });
        wordMat.EnableKeyword("OUTLINE_ON");
        wordMat.EnableKeyword("UNDERLAY_ON");
        wordMat.SetFloat("_FaceDilate", wordBold);
        wordMat.SetFloat("_OutlineWidth", wordOutline);
        wordMat.SetColor("_OutlineColor", new Color(1f, 0.97f, 0.92f, 1f));
        wordMat.SetColor("_UnderlayColor", wordShadow);
        wordMat.SetFloat("_UnderlayOffsetX", 0.15f);
        wordMat.SetFloat("_UnderlayOffsetY", -0.75f);
        wordMat.SetFloat("_UnderlayDilate", wordBold);
        wordMat.SetFloat("_UnderlaySoftness", 0.12f);
        word.fontSharedMaterial = wordMat;
        word.text = "GAMES";
        word.fontSize = 10f;
        word.characterSpacing = wordSpacing;
        word.alignment = TextAlignmentOptions.Center;
        word.textWrappingMode = TextWrappingModes.NoWrap;
        word.color = Color.white;
        word.rectTransform.sizeDelta = new Vector2(60f, 10f);
        word.ForceMeshUpdate();
        float capH = Mathf.Max(0.01f, word.textBounds.size.y);
        word.fontSize *= wordHeight / capH;
        word.ForceMeshUpdate();
        wordHalfW = word.textBounds.size.x * 0.5f;
        wordT.localPosition = wordAt;
        wordT.localRotation = Quaternion.Euler(pitch, 0f, 0f);   // faces the camera

        // a soft glow behind it
        GameObject glow = Quad("Glow", discMat, wordT, out wordGlowR);
        glow.transform.localPosition = new Vector3(0f, 0f, 0.05f);
        glow.transform.localScale = new Vector3(wordHalfW * 3.0f, wordHeight * 3.0f, 1f);

        // cache the glyphs for the pop-in; each letter its own candy colour, its top a little lighter
        TMP_MeshInfo mi = word.textInfo.meshInfo[0];
        wordBase = (Vector3[])mi.vertices.Clone();
        wordCols = (Color32[])mi.colors32.Clone();
        TMP_TextInfo info = word.textInfo;
        for (int c = 0, n = 0; c < info.characterCount; c++)
        {
            TMP_CharacterInfo ch = info.characterInfo[c];
            if (!ch.isVisible) continue;
            Color col = wordColors != null && wordColors.Length > 0 ? wordColors[n++ % wordColors.Length] : wordColor;
            Color32 bottom = col, top = Color.Lerp(col, Color.white, wordTopLight);
            int vi = ch.vertexIndex;   // TMP quads: 0 bottom-left, 1 top-left, 2 top-right, 3 bottom-right
            wordCols[vi] = bottom;
            wordCols[vi + 1] = top;
            wordCols[vi + 2] = top;
            wordCols[vi + 3] = bottom;
        }
    }

    void BuildSparkles()
    {
        for (int i = 0; i < sparkleCount; i++)
        {
            GameObject go = Quad("Sparkle", starMat, rig, out MeshRenderer r);
            go.transform.localPosition = new Vector3(Rand(-12.8f, 12.8f), Rand(0.9f, 3.8f), Rand(-3.8f, 4.6f));
            r.enabled = false;
            sparkles.Add(new Sparkle
            {
                t = go.transform,
                r = r,
                size = Rand(0.45f, 1.15f),
                period = Rand(0.9f, 1.9f),
                phase = Rand(0f, 1f),
                color = Color.Lerp(Color.white, colors[i % 4], 0.35f),
            });
        }
    }

    float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    // a few hearts float up from the Totem as it pops out of the O (left, right, middle)
    static readonly float[] HeartX = { -1.7f, 1.85f, 0.15f, -0.9f, 1.0f };
    static readonly float[] HeartSize = { 1.9f, 1.6f, 1.3f, 1.1f, 1.1f };

    void BuildHearts()
    {
        for (int i = 0; i < hearts; i++)
        {
            GameObject go = Quad("Heart", heartMat, rig, out MeshRenderer r);
            r.enabled = false;
            heartList.Add(new Heart
            {
                t = go.transform,
                r = r,
                from = holeCentre + new Vector3(HeartX[i], totemScale * (totemSink + 0.7f), 0.8f),
                t0 = popT0 + 0.1f + 0.09f * i,
                size = HeartSize[i],
                rise = 4.2f + 0.6f * i,
                phase = i * 2.1f,
            });
        }
    }

    // little light-snakes wandering the far board, turning at right angles (the snake game, out in the dark)
    void BuildWanderers()
    {
        for (int i = 0; i < ambientSnakes; i++)
        {
            var w = new Wanderer { color = Color.Lerp(colors[i % 4], Color.white, 0.15f) };
            var e = new GameObject("Snake");
            e.transform.SetParent(rig, false);
            e.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            w.emitter = e.transform;
            w.trail = e.AddComponent<TrailRenderer>();
            w.trail.time = 0.9f;
            w.trail.minVertexDistance = 0.12f;
            w.trail.widthMultiplier = 0.3f;
            w.trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f));
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(w.color, 0f), new GradientColorKey(w.color, 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
            w.trail.colorGradient = grad;
            w.trail.alignment = LineAlignment.TransformZ;
            w.trail.numCornerVertices = 2;
            w.trail.sharedMaterial = ribbonMat;
            w.trail.shadowCastingMode = ShadowCastingMode.Off;
            w.trail.receiveShadows = false;
            GameObject h = Quad("Head", discMat, rig, out w.headR);
            h.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            h.transform.localScale = Vector3.one * 0.9f;
            w.head = h.transform;
            wanderers.Add(w);
        }
        ResetWanderers();
    }

    static bool InLogo(Vector2Int c) => c.x >= -13 && c.x <= 13 && c.y >= -9 && c.y <= 6;
    static bool OnBoard(Vector2Int c) => c.x >= -17 && c.x <= 17 && c.y >= -30 && c.y <= 46;
    static readonly Vector2Int[] Dirs = { V(1, 0), V(-1, 0), V(0, 1), V(0, -1) };

    void ResetWanderers()
    {
        foreach (Wanderer w in wanderers)
        {
            Vector2Int c;
            do c = new Vector2Int(rng.Next(-16, 17), rng.Next(-28, 45)); while (InLogo(c));
            w.cell = c;
            w.dir = Dirs[rng.Next(4)];
            w.along = 0f;
            w.speed = Rand(7f, 12f);
            Vector3 p = new Vector3(c.x, 0.04f, c.y);
            w.emitter.localPosition = p;
            w.head.localPosition = p;
            w.trail.Clear();
        }
    }

    void BuildAudio()
    {
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0f;
        audioSrc.priority = 32;
        if (FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 0) listener = gameObject.AddComponent<AudioListener>();
    }

    // the first frames draw one of everything out of sight (under the board), so no shader is compiled mid-show
    void BuildWarmup()
    {
        foreach (Material m in new[] { discMat, ringMat, ribbonMat, starMat, heartMat })
        {
            GameObject q = Quad("Warm", m, rig, out _);
            q.transform.localPosition = new Vector3(0f, -2f, 0f);
            warm.Add(q);
        }
        GameObject b = Block("Warm", rig, out _);
        b.transform.localPosition = new Vector3(0f, -3f, 0f);
        warm.Add(b);
    }

    static void SetLayer(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayer(c, layer);
    }

    // ------------------------------------------------------------------ the show (all of it a function of t)

    static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x); }
    static float EaseOutBack(float x, float s = 1.70158f)
    {
        x = Mathf.Clamp01(x) - 1f;
        return x * x * ((s + 1f) * x + s) + 1f;
    }

    void Animate(float t, float dt)
    {
        bool warming = frame <= 2;
        if (!warming && warm.Count > 0)
        {
            foreach (GameObject g in warm) Destroy(g);
            warm.Clear();
        }
        Shader.SetGlobalVector(OriginId, rig.position);
        Shader.SetGlobalFloat(TimeId, t);
        // the sheen runs once as the logo completes, then again now and then while a slow phone loads the menu
        float sheenK = (t - sheenStart) / sheenTime;
        if (t > holdAt + 0.9f) sheenK = ((t - holdAt - 0.9f) % 2.2f) / sheenTime;
        Shader.SetGlobalFloat(SheenId, Mathf.Lerp(-20f, 20f, Mathf.Clamp01(sheenK)));

        for (int i = 0; i < actors.Count; i++) AnimateActor(actors[i], t, dt, warming);
        AnimateGround(t);
        AnimateRings(t);
        AnimateBits(t);
        AnimateWord(t);
        AnimateSparkles(t);
        AnimateHearts(t);
        AnimateWanderers(warming ? 0f : dt);
        PlayNotes();
    }

    static void SnapSims(Actor a)
    {
        if (a.strands != null) foreach (HeroStrands h in a.strands) if (h != null) h.Snap();
        if (a.cloths != null) foreach (HeroCloth c in a.cloths) if (c != null) c.Snap();
    }

    float Ride(Actor a, float s)
    {
        float y = 0f;
        foreach (float b in a.bumps) y = Mathf.Max(y, Smooth01((0.95f - Mathf.Abs(s - b)) / 0.45f));
        return y;
    }

    void AnimateActor(Actor a, float t, float dt, bool warming)
    {
        Vector3 pos;
        Vector3 dir = Vector3.forward;
        Quaternion faceTo;
        Quaternion tilt = Quaternion.identity;
        float scale = 1f, squash = 0f, shadowR = 0.8f, shadowA = 0.5f;
        bool emit = false, faceCam = false;
        Quaternion camYaw = Quaternion.Euler(0f, 180f, 0f);

        if (warming)
        {
            // in view but under the board: drawn (shaders ready), never seen
            pos = new Vector3(-6f + 4f * a.index, -3f, 0f);
            faceTo = camYaw;
            shadowA = 0f;
        }
        else if (t < a.tStroke0)
        {
            pos = PointAt(a.approach, a.approachS, ApproachS(a, t), out dir);
            pos.y = 0.5f;
            faceTo = Quaternion.LookRotation(dir);
            emit = t > approachStart;
        }
        else if (t < a.tStroke1)
        {
            float s = (t - a.tStroke0) * a.v1;
            pos = PointAt(a.stroke, a.strokeS, s, out dir);
            pos.y = 0.5f + Ride(a, s) + 0.05f * Mathf.Abs(Mathf.Sin(s * Mathf.PI));   // a little gallop per block
            faceTo = Quaternion.LookRotation(dir);
            emit = true;
        }
        else if (!a.dive)
        {
            // hop up onto its letter, turn to us, land with a squash, then breathe
            Vector3 from = a.stroke[a.stroke.Length - 1] + Vector3.up * 0.5f;
            Vector3 to = a.perch + Vector3.up * (1f + 0.5f * heroScale);   // standing on the letter, at its grown size
            float k = (t - a.tStroke1) / hopTime;
            if (k < 1f)
            {
                float e = Smooth01(k);
                scale = Mathf.Lerp(1f, heroScale, e);
                SnapSims(a);   // growing: hair and cape keep their styled shape at the new size
                pos = Vector3.Lerp(from, to, e) + Vector3.up * ((1.1f + 0.25f * Vector3.Distance(from, to)) * 4f * k * (1f - k));
                faceTo = Quaternion.Slerp(Quaternion.LookRotation(a.stroke[a.stroke.Length - 1] - a.stroke[a.stroke.Length - 2]), camYaw, e);
                shadowA = 0.5f * (1f - 0.6f * Mathf.Sin(k * Mathf.PI));
            }
            else
            {
                float tt = t - a.tStroke1 - hopTime;
                scale = heroScale;
                pos = to;
                faceTo = camYaw;
                squash = 0.24f * Mathf.Exp(-tt * 9f) * Mathf.Cos(tt * 26f);
                squash += 0.018f * Mathf.Sin(t * 3.1f + a.index * 1.7f);
            }
            faceCam = true;
            shadowR = 0.75f;
        }
        else
        {
            // the Totem: dive into the pit, then burst out of it big, leaning back to look at us
            float dk = (t - diveT0) / diveTime;
            if (dk < 1f)
            {
                Vector3 from = a.stroke[a.stroke.Length - 1] + Vector3.up * 0.5f;
                Vector3 to = holeCentre + Vector3.up * -1.1f;
                pos = Vector3.Lerp(from, to, Smooth01(dk)) + Vector3.up * (1.4f * 4f * dk * (1f - dk));
                faceTo = Quaternion.LookRotation(new Vector3(to.x - from.x, 0f, to.z - from.z));
                scale = Mathf.Lerp(1f, 0.75f, dk);
                shadowA = 0.35f * (1f - dk);
            }
            else if (t < popT0)
            {
                pos = holeCentre + Vector3.down * 3f;
                faceTo = camYaw;
                shadowA = 0f;
            }
            else
            {
                float pk = (t - popT0) / popTime;
                float e = EaseOutBack(pk, 2.0f);
                float S = totemScale;
                pos = holeCentre + Vector3.up * Mathf.LerpUnclamped(-S * 0.9f, S * totemSink, e);
                scale = S * Mathf.Lerp(0.8f, 1f, EaseOut(pk));
                faceTo = camYaw;
                tilt = Quaternion.Euler(-totemTilt * EaseOut(pk), 0f, 0f);
                if (pk >= 1f)
                {
                    float tt = t - popT0 - popTime;
                    squash = 0.16f * Mathf.Exp(-tt * 8f) * Mathf.Cos(tt * 22f) + 0.012f * Mathf.Sin(t * 2.7f);
                }
                shadowR = 1.7f;
                shadowA = 0.45f;
            }
            faceCam = true;
        }

        if (!a.yawSet || warming) { a.yaw = faceTo; a.yawSet = !warming; }
        else a.yaw = faceCam ? faceTo : Quaternion.Slerp(a.yaw, faceTo, 1f - Mathf.Exp(-dt * 32f));

        a.root.localPosition = pos;
        a.root.localRotation = a.yaw;
        a.visual.localRotation = tilt;
        a.visual.localScale = new Vector3(scale * (1f + squash * 0.6f), scale * (1f - squash), scale * (1f + squash * 0.6f));
        a.visual.localPosition = new Vector3(0f, -0.5f * scale * squash, 0f);   // squash from the feet

        a.trailT.localPosition = new Vector3(pos.x, 0.06f, pos.z);
        if (a.trail.emitting != emit) a.trail.emitting = emit;
        if (warming) a.trail.Clear();

        a.shadow = new Vector4(pos.x, pos.z, shadowR, shadowA);
        AnimateCubes(a, t, warming);
    }

    void AnimateCubes(Actor a, float t, bool warming)
    {
        foreach (Cube c in a.cubes)
        {
            float k = (t - c.tSpawn) / riseTime;
            bool on = !warming && k > 0f;
            if (c.r.enabled != on) c.r.enabled = on;
            if (!on) { c.settled = false; continue; }
            float flash = Mathf.Clamp01(1f - k) * 0.8f;
            if (t > a.tStroke1) flash = Mathf.Max(flash, 0.42f * Mathf.Exp(-(t - a.tStroke1) * 9f));   // the letter is done
            float landed = t - c.tSpawn - riseTime;
            bool still = landed >= JellyTime && flash < 0.004f;
            if (still && c.settled) continue;   // at rest: no transform or property-block work at all
            c.settled = still;
            if (still) flash = 0f;

            float e = k >= 1f ? 1f : EaseOutBack(k, 2.2f);
            float s = Mathf.LerpUnclamped(0.55f, 1f, e), sy = s, sxz = s, y;
            if (k < 1f)
            {
                float st = 0.22f * Mathf.Sin(k * Mathf.PI);   // stretched as it shoots up
                sy *= 1f + st;
                sxz *= 1f - 0.4f * st;
                y = Mathf.LerpUnclamped(-0.7f, 0.5f, e);
            }
            else
            {
                // a jelly wobble as it lands, squashing onto the board
                float q = still ? 0f : 0.17f * Mathf.Exp(-landed * 15f) * Mathf.Cos(landed * 34f) * (1f - landed / JellyTime);
                sy = 1f - q;
                sxz = 1f + 0.5f * q;
                y = 0.5f * sy;
            }
            c.t.localPosition = new Vector3(c.at.x, y, c.at.z);
            c.t.localScale = new Vector3(sxz, sy, sxz);
            mpb.Clear();
            mpb.SetColor(ColorId, a.color);
            mpb.SetFloat(FlashId, flash);
            c.r.SetPropertyBlock(mpb);
        }
    }

    void AnimateGround(float t)
    {
        groundMat.SetFloat(RevealId, Smooth01(t / 0.3f));
        pools[0] = new Vector4(0f, 0.2f, 16f, 0.5f * Smooth01(t / 0.45f));
        poolCols[0] = Lin(stageGlow);
        for (int i = 0; i < actors.Count; i++)
        {
            Actor a = actors[i];
            float p = Mathf.Clamp01((t - a.tStroke0) / strokeTime);
            float done = t > a.tStroke1 ? Mathf.Exp(-(t - a.tStroke1) * 5f) : 0f;
            Vector3 c = Cell(new Vector2Int(2 + 6 * i, 3));
            pools[i + 1] = new Vector4(c.x, c.z, 4.6f, 0.16f * p + 0.22f * done);
            poolCols[i + 1] = Lin(a.color);
            shadows[i] = a.shadow;
        }
        groundMat.SetVectorArray(PoolsId, pools);
        groundMat.SetVectorArray(PoolColsId, poolCols);
        groundMat.SetVectorArray(ShadowsId, shadows);
        groundMat.SetFloat(HoleAmtId, Smooth01((t - diveT0) / 0.12f));
        float glow = t > popT0 ? 0.3f + 1.6f * Mathf.Exp(-(t - popT0) * 4f) : 0f;
        groundMat.SetFloat(HoleGlowId, glow);
    }

    void AnimateRings(float t)
    {
        foreach (Ring g in rings)
        {
            float k = (t - g.t0) / g.life;
            bool on = frame > 2 && k > 0f && k < 1f;
            if (g.r.enabled != on) g.r.enabled = on;
            if (!on) continue;
            g.t.localScale = Vector3.one * Mathf.Lerp(g.size * 0.25f, g.size, EaseOut(k));
            Color c = g.color;
            c.a *= Mathf.Pow(1f - k, 1.4f);
            mpb.Clear();
            mpb.SetColor(ColorId, c);
            g.r.SetPropertyBlock(mpb);
        }
    }

    void AnimateBits(float t)
    {
        float tau = t - popT0 - 0.02f;
        foreach (Bit b in bits)
        {
            Vector3 p = holeCentre + new Vector3(0f, 0.8f, 0f) + b.v * tau + 0.5f * 34f * tau * tau * Vector3.down;
            bool on = frame > 2 && tau > 0f && tau < 1.2f && p.y > -0.4f;
            if (b.r.enabled != on) b.r.enabled = on;
            if (!on) continue;
            b.t.localPosition = p;
            b.t.localRotation = Quaternion.AngleAxis(b.spin * tau, b.axis);
            b.t.localScale = Vector3.one * (b.size * Mathf.Lerp(1f, 0.6f, tau));
            mpb.Clear();
            mpb.SetColor(ColorId, b.color);
            mpb.SetFloat(FlashId, 0.35f * Mathf.Clamp01(1f - tau * 3f));
            b.r.SetPropertyBlock(mpb);
        }
    }

    void AnimateWord(float t)
    {
        if (word == null || wordBase == null) return;
        TMP_TextInfo info = word.textInfo;
        if (info == null || info.meshInfo.Length == 0) return;
        TMP_MeshInfo mi = info.meshInfo[0];
        if (mi.vertices == null || mi.vertices.Length < wordBase.Length) return;

        // nothing moves (all landed, no bob): leave the mesh alone
        float allIn = wordStart + Mathf.Max(0, info.characterCount - 1) * wordStagger + wordPop;
        bool still = wordBob <= 0f && t >= allIn;
        if (still && wordStill) return;
        wordStill = still;

        const float Land = 0.42f;   // share of the pop spent falling
        float H = wordHeight;
        for (int c = 0; c < info.characterCount; c++)
        {
            TMP_CharacterInfo ch = info.characterInfo[c];
            if (!ch.isVisible) continue;
            float k = Mathf.Clamp01((t - wordStart - c * wordStagger) / wordPop);
            // each letter drops in from above (stretching as it falls), plops down with a squash, wobbles and settles
            float yOff, sx, sy;
            if (k < Land)
            {
                float u = k / Land;
                yOff = (1f - u * u) * 0.85f * H;
                sy = 1f + 0.2f * u;
                sx = 1f - 0.1f * u;
            }
            else
            {
                float v = (k - Land) / (1f - Land);
                float q = 0.3f * Mathf.Exp(-v * 3.5f) * Mathf.Cos(v * Mathf.PI * 3f) * (1f - v);
                yOff = 0f;
                sy = 1f - q;
                sx = 1f + 0.55f * q;
            }
            float grow = Mathf.Lerp(0.35f, 1f, Smooth01(k / 0.3f));
            sx *= grow;
            sy *= grow;
            // then a gentle wave through the word
            float bobIn = Smooth01((t - wordStart - c * wordStagger - wordPop) / 0.3f);
            yOff += wordBob * H * bobIn * Mathf.Sin((t - wordStart) * 5.2f - c * 0.95f);

            byte alpha = (byte)(255f * Mathf.Clamp01(k * 4f));
            int vi = ch.vertexIndex;
            Vector3 foot = (wordBase[vi] + wordBase[vi + 3]) * 0.5f;   // squash from the baseline
            for (int j = 0; j < 4; j++)
            {
                Vector3 p = wordBase[vi + j] - foot;
                mi.vertices[vi + j] = foot + new Vector3(p.x * sx, p.y * sy + yOff, p.z);
                Color32 col = wordCols[vi + j];
                col.a = alpha;
                mi.colors32[vi + j] = col;
            }
        }
        word.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);

        float gk = Smooth01((t - wordStart) / 0.4f);
        bool glowOn = frame > 2 && gk > 0.001f;
        if (wordGlowR.enabled != glowOn) wordGlowR.enabled = glowOn;
        if (!glowOn || gk >= 1f && still) return;
        mpb.Clear();
        mpb.SetColor(ColorId, new Color(0.78f, 0.66f, 1f, 0.09f * gk));   // a soft lilac haze behind the letters
        wordGlowR.SetPropertyBlock(mpb);
    }

    void AnimateSparkles(float t)
    {
        float show = Smooth01((t - 1.05f) / 0.35f);
        Quaternion face = cam.transform.rotation;
        foreach (Sparkle s in sparkles)
        {
            float w = Mathf.Pow(Mathf.Max(0f, Mathf.Sin((t / s.period + s.phase) * Mathf.PI * 2f)), 6f) * show;
            bool on = frame > 2 && w > 0.02f;
            if (s.r.enabled != on) s.r.enabled = on;
            if (!on) continue;
            s.t.rotation = face;
            s.t.localScale = Vector3.one * (s.size * (0.4f + 0.6f * w));
            Color c = s.color;
            c.a = w;
            mpb.Clear();
            mpb.SetColor(ColorId, c);
            s.r.SetPropertyBlock(mpb);
        }
    }

    void AnimateHearts(float t)
    {
        if (heartList.Count == 0) return;
        Quaternion face = cam.transform.rotation;
        foreach (Heart h in heartList)
        {
            float k = (t - h.t0) / HeartLife;
            // 12-07 (phone: "small stutter when the heart pops up"): each heart draws once, invisible, on the first frame,
            // so the phone prepares its draw (per-object colour, not the instanced path the other glows take) before the show.
            if (frame == 1)
            {
                if (!h.r.enabled) h.r.enabled = true;
                h.t.localPosition = h.from;
                h.t.localScale = Vector3.one * (h.size * 0.01f);
                mpb.Clear();
                mpb.SetColor(ColorId, new Color(heartColor.r, heartColor.g, heartColor.b, 0f));
                h.r.SetPropertyBlock(mpb);
                continue;
            }
            bool on = frame > 2 && k > 0f && k < 1f;
            if (h.r.enabled != on) h.r.enabled = on;
            if (!on) continue;
            float sway = Mathf.Sin(k * Mathf.PI * 2.2f + h.phase);
            // up and a little away (both read as "up" on screen from this high camera)
            float up = h.rise * EaseOut(k);
            h.t.localPosition = h.from + new Vector3(0.35f * sway, up, 0.6f * up);
            h.t.rotation = face * Quaternion.Euler(0f, 0f, -12f * sway);
            float pop = EaseOutBack(Mathf.Clamp01(k / 0.22f), 3f);
            h.t.localScale = Vector3.one * (h.size * pop * (1f - 0.15f * k));
            Color c = heartColor;
            c.a = 1f - Smooth01((k - 0.55f) / 0.45f);
            mpb.Clear();
            mpb.SetColor(ColorId, c);
            h.r.SetPropertyBlock(mpb);
        }
    }

    void AnimateWanderers(float dt)
    {
        foreach (Wanderer w in wanderers)
        {
            w.along += w.speed * dt;
            while (w.along >= 1f)
            {
                w.along -= 1f;
                w.cell += w.dir;
                // at each block: now and then turn a corner; always turn before the logo or the board's edge
                bool blocked = !OnBoard(w.cell + w.dir) || InLogo(w.cell + w.dir);
                if (blocked || rng.NextDouble() < 0.22)
                {
                    Vector2Int left = new Vector2Int(-w.dir.y, w.dir.x), right = -left;
                    Vector2Int first = rng.NextDouble() < 0.5 ? left : right, second = -first;
                    if (OnBoard(w.cell + first) && !InLogo(w.cell + first)) w.dir = first;
                    else if (OnBoard(w.cell + second) && !InLogo(w.cell + second)) w.dir = second;
                    else if (blocked) w.dir = -w.dir;
                }
            }
            Vector3 p = new Vector3(w.cell.x + w.dir.x * w.along, 0.04f, w.cell.y + w.dir.y * w.along);
            w.emitter.localPosition = p;
            w.head.localPosition = p + Vector3.up * 0.01f;
            float fade = Smooth01(T / 0.5f);
            mpb.Clear();
            mpb.SetColor(ColorId, new Color(w.color.r, w.color.g, w.color.b, 0.55f * fade));
            w.headR.SetPropertyBlock(mpb);
        }
    }

    void PlayNotes()
    {
        if (frozen || !sfxOn || marimba == null || T <= prevT) return;
        foreach (Note n in notes)
        {
            if (prevT >= n.t || T < n.t || n.clip >= marimba.Length || marimba[n.clip] == null) continue;
            audioSrc.PlayOneShot(marimba[n.clip], Mathf.Clamp01(n.vol * volume * sfxVolume));
        }
    }

    // ------------------------------------------------------------------ test hooks (no reflection needed)

    /// <summary>Tune mode: run the show from a little before t and stop on t (ribbons and cloth look as in a real run).</summary>
    public void DebugPlayTo(float t)
    {
        frozen = false;
        T = prevT = Mathf.Max(0f, t - 0.45f);
        if (T < holdAt) phase = Phase.Play;
        foreach (Actor a in actors) a.trail.Clear();
        freezeAt = t;
    }

    public void DebugResume() { frozen = false; freezeAt = -1f; DebugRevealStop = -1f; }

    /// <summary>Editor tests of the real hand-off: the iris stops at this share of its opening (DebugResume lets it go).</summary>
    [System.NonSerialized] public float DebugRevealStop = -1f;
    /// <summary>Seconds since the splash woke, for the timing logs.</summary>
    float Since => Time.realtimeSinceStartup - wokeAt;
    float wokeAt;

    /// <summary>Tune mode: one shot per time - folder/prefix_0.png, _1.png ... (stops on each time, then runs on).</summary>
    public void DebugSeries(string prefix, int w, int h, params float[] times) => StartCoroutine(SeriesRoutine(prefix, w, h, times));

    IEnumerator SeriesRoutine(string prefix, int w, int h, float[] times)
    {
        for (int i = 0; i < times.Length; i++)
        {
            DebugPlayTo(times[i]);
            while (!frozen) yield return null;
            yield return null;
            DebugShot(prefix + "_" + i + ".png", w, h);
            yield return null;
            while (ShotBusy) yield return null;
        }
        DebugResume();
        Debug.Log("[BossSplash] series done: " + prefix);
    }

    /// <summary>Writes the splash as the screen shows it (mist, vignette, grain) at w x h, e.g. 1170 x 2532.</summary>
    public void DebugShot(string path, int w = 1170, int h = 2532) => StartCoroutine(ShotRoutine(path, w, h));

    IEnumerator ShotRoutine(string path, int w, int h)
    {
        while (ShotBusy) yield return null;
        ShotBusy = true;
        customSize = true;
        MakeTarget(w, h);
        FitCamera();
        yield return null;
        yield return null;
        yield return new WaitForEndOfFrame();
        RenderTexture outRt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(rt, outRt, irisMat);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = outRt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(outRt);
        string dir = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Destroy(tex);
        customSize = false;
        ShotBusy = false;
        Debug.Log("[BossSplash] shot t=" + T.ToString("0.00") + " -> " + path);
    }
}

/// <summary>True while the BOSS GAMES splash covers the screen (cold start). The journey menu waits on it before its intro,
/// so the intro plays as the splash opens instead of unseen underneath it. False whenever there is no splash.</summary>
public static class SplashGate
{
    public static bool Holding;
    /// <summary>This splash opens into the game (a new player's first start: the tutorial), not the menu.</summary>
    public static bool IntoGame;
    /// <summary>Set once the logo is finished: where on screen the iris opens (the Totem's eye, viewport 0..1) and how tall
    /// the Totem stands there (share of the screen height). SplashMatchCut frames the game's runner on it.</summary>
    public static bool HasFocus;
    public static Vector2 Focus;
    public static float FocusHeight;
    /// <summary>The dsp time the splash's closing note sounds (0 = none): GameAudio puts the music's first beat on it.</summary>
    public static double LandDsp;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Holding = false; IntoGame = false; HasFocus = false; Focus = default; FocusHeight = 0f; LandDsp = 0; }
}
