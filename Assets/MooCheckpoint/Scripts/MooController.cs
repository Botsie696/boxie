using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "The Mooooo" - a cartoon cow-world level of MainScene prop camera 3.12 (design 10 of the Neon level system;
/// NeonLevelsController.looks[9] holds its look and writes the look id, the guide colour and swaps the runner; the rocks
/// are switched off for it). On top of that, all procedural (no imported assets):
///   Sky       MooBackdrop on its own far-plane quad: a dark, warm, grungy night (the reference's mood), a cartoon moon a
///             cow jumps over now and then, hill silhouettes with a barn, a windmill and grazing cows
///   Hangouts  floating meadow islands with a cast of 3D cartoon critters hanging out - cows (one in a daisy crown), a
///             yellow duckling with huge eyes, a grumpy green-headed mallard, a monkey hanging upside down from a tree, a
///             sheep, songbirds on the fence. They LOOK AT EACH OTHER (googly eyes lead, heads follow, slowly), blink,
///             chew, quack, moo (a "MOO!" bubble), swing; they turn to watch the runner when it passes close
///   Birds     little flocks flapping and gliding across the sky
///   Air       cartoon particles: drifting daisies, twinkling sparkles, soft cloud puffs; hearts and music notes from the
///             critters
/// Readability first: islands are placed away from the track and the runner on screen; everything here is drawn in a
/// depth slab behind the track (MooCommon MoClip - a leg can never be hidden), veiled toward the sky, harder near the
/// runner (MoCalm), and only on this level's side of the portal wipe. Purely visual: never touches gameplay or the camera.
/// </summary>
[DefaultExecutionOrder(1046)]   // after NeonLevelsController (1030), FinaleController (1040), TsukiyoController (1045)
public class MooController : MonoBehaviour
{
    public const int Design = 10;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material toonMaterial;
    public Material daisyMaterial, heartMaterial, noteMaterial, sparkleMaterial, cloudMaterial, bubbleMaterial;

    [Header("Hangouts (floating meadow islands with the critters)")]
    [Range(0, 8)] public int islandsOnScreen = 3;
    [Tooltip("Islands float this far below the runner's height (world units).")]
    public float islandDrop = 6f;
    public float critterScale = 1.1f;
    [Tooltip("Extra scale of the cast on their islands (big enough for the eyes to read at the game's zoom).")]
    public float castScale = 1.25f;
    public float birdScale = 1.6f;
    [Tooltip("Gap kept between an island and the track on screen (world units).")]
    public float pathClearance = 1.6f;
    [Tooltip("Gap kept between an island and the runner on screen (world units).")]
    public float runnerClearance = 6f;

    [Header("Life (all slow)")]
    public float gazeMin = 2.2f, gazeMax = 5.5f;
    public float headEase = 0.9f, eyeEase = 0.22f;
    [Tooltip("Critters turn to watch the runner when it passes this close on screen (world units).")]
    public float noticeRadius = 9f;
    public float flockEvery = 10f;
    public int maxFlocks = 2;

    [Header("Calm (the track always reads first)")]
    [Range(0f, 1f)] public float veil = 0.2f;
    [Range(0f, 1f)] public float focusVeil = 0.35f;
    [Tooltip("Screen radii (share of the screen height) round the runner: full extra veil inside, none outside.")]
    public float focusInner = 0.1f, focusOuter = 0.34f;
    [Range(0f, 1f)] public float desaturate = 0.12f;
    [Range(0f, 1f)] public float rim = 0.35f;
    public Color rimColor = new Color(1f, 0.78f, 0.5f, 1f);
    public Color veilColor = new Color(0.72f, 0.8f, 0.84f, 1f);
    public float slabSpan = 6f;

    [Header("Fog while in the level")]
    [Range(0f, 0.9f)] public float fogVeil = 0f;
    [Range(0f, 1f)] public float fogHaze = 0.12f;
    public float fogEaseSeconds = 1.5f;

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CubeRailRunner runner;
    public CameraParentRotator rig;
    public NeonLevelsController neon;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int SlabId = Shader.PropertyToID("_MoSlab");
    static readonly int LightId = Shader.PropertyToID("_MoLight");
    static readonly int VeilId = Shader.PropertyToID("_MoVeil");
    static readonly int FocusId = Shader.PropertyToID("_MoFocus");
    static readonly int RimId = Shader.PropertyToID("_MoRim");
    static readonly int PanId = Shader.PropertyToID("_MoPan");
    static readonly int GazeAId = Shader.PropertyToID("_MoGazeA");
    static readonly int GazeBId = Shader.PropertyToID("_MoGazeB");
    static readonly int BlinkId = Shader.PropertyToID("_MoBlink");
    static readonly int GazeCId = Shader.PropertyToID("_MoGazeC");
    static readonly int NlBackdropId = Shader.PropertyToID("_NlBackdrop");

    [Header("The cast picture (backdrop): panorama + who looks at whom")]
    [Tooltip("Strip cells (1.2 screen heights) the panorama slides per 180 degrees the camera turns; the strip itself repeats every 1.5 (a cast group, then the chimp).")]
    public float turnSlide = 0.5f;
    [Tooltip("Screen heights the panorama slides per world unit the camera travels sideways.")]
    public float travelSlide = 0.004f;
    public float panEase = 0.9f;
    [Tooltip("Seconds the pupils take to reach a new look target.")]
    public float gazeEase = 0.35f;

    const float Cell = 1.2f;                      // MooBackdrop kCell (sets how far the strip slides per turn)
    const float Period = 1.5f;                    // MooBackdrop kGroup: a cast group, then the chimp, repeating
    static readonly Vector2 Pic = new Vector2(1536f, 2730f);
    // eye-pair centres in the picture (px, y down): panda (upside down, 2026-12-05 - it replaced the scary monster),
    // mallard, cow, duckling
    static readonly Vector2[] CastEyes = { new Vector2(1030f, 602f), new Vector2(430f, 1055f), new Vector2(1088f, 1476f), new Vector2(580f, 1978f) };
    // the chimp's own picture (MooBackdrop kChimp / kChimpH / kChimpBottom), her eye-pair centre and her lipstick
    static readonly Vector2 ChimpPic = new Vector2(735f, 1022f);
    const float ChimpHeight = 0.56f, ChimpBottom = 0.05f, ChimpX = 0.72f;
    static readonly Vector2 ChimpEyes = new Vector2(370f, 300f), ChimpLipstick = new Vector2(330f, 640f);
    Vector2 chimpGaze, chimpGazeVel;
    float chimpNext, chimpBlinkT, chimpBlinkNext;
    int chimpMode;
    readonly Vector2[] gaze = new Vector2[4], gazeVel = new Vector2[4], gazeWant = new Vector2[4];
    readonly float[] gazeNext = new float[4], blinkT = new float[4], blinkNext = new float[4];
    readonly int[] gazeMode = new int[4];        // 0 another of the cast, 1 the runner, 2 the viewer
    readonly int[] gazeWho = new int[4];
    float panAcc, panSmooth, panVel, lastYawP = float.NaN, climbSlow;
    Vector3 lastCamP;

    /// <summary>The tuned defaults (the builder calls it so a rebuilt scene never keeps stale values).</summary>
    public void ApplyDefaults()
    {
        islandsOnScreen = 3; islandDrop = 6f; critterScale = 1.1f; castScale = 1.25f; birdScale = 1.6f; pathClearance = 1.6f; runnerClearance = 6f;
        gazeMin = 2.2f; gazeMax = 5.5f; headEase = 0.9f; eyeEase = 0.22f; noticeRadius = 9f; flockEvery = 10f; maxFlocks = 2;
        veil = 0.2f; focusVeil = 0.35f; focusInner = 0.1f; focusOuter = 0.34f; desaturate = 0.12f; rim = 0.35f;
        rimColor = new Color(1f, 0.78f, 0.5f, 1f); veilColor = new Color(0.72f, 0.8f, 0.84f, 1f); slabSpan = 6f;
        turnSlide = 0.5f; travelSlide = 0.004f; panEase = 0.9f; gazeEase = 0.35f;
        fogVeil = 0f; fogHaze = 0.12f; fogEaseSeconds = 1.5f;
    }

    public bool OnScreen { get; private set; }
    public int IslandCount => live.Count;

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh, quadMesh;
    Transform worldRoot;
    ChasmFog chasm;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    bool fogCaptured, wasOn, airOn;
    float nextSpawn, nextFlock;
    Vector3 lastCam, camVel;
    readonly System.Random rng = new System.Random(4242);

    class Island
    {
        public int variant;
        public GameObject go;
        public Renderer ground;
        public readonly List<MooCritters.Rig> rigs = new List<MooCritters.Rig>();
        public float radius, offTime, age, bobPhase;
        public bool seen, noticed;
        public Vector3 basePos;
    }
    readonly List<Island> live = new List<Island>();
    readonly List<Island> pool = new List<Island>();

    class Flock
    {
        public readonly List<MooCritters.Rig> birds = new List<MooCritters.Rig>();
        public readonly List<Vector3> offsets = new List<Vector3>();
        public Vector3 pos, vel;
        public float age, glideUntil, nextGlide;
        public bool seen;
    }
    readonly List<Flock> flocks = new List<Flock>();
    readonly List<MooCritters.Rig> spareBirds = new List<MooCritters.Rig>();

    ParticleSystem daisies, sparkles, clouds, hearts, notes;
    Transform bubble;
    MooCritters.Rig bubbleCow;
    float bubbleT;

    readonly List<Vector4> pathScreen = new List<Vector4>();   // projected track segments (world-screen units)

    // ------------------------------------------------------------------ lifecycle

    void Awake()
    {
        if (pathGen == null) pathGen = FindFirstObjectByType<DynamicPathGenerator>();
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
        if (neon == null) neon = FindFirstObjectByType<NeonLevelsController>();
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        worldRoot = new GameObject("MooWorld").transform;
        BuildBackdrop();
        BuildAir();
        BuildBubble();
    }

    void OnDisable()
    {
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        SetAir(false);
        ClearAll();
        wasOn = false;
    }

    void OnDestroy()
    {
        if (backdropMesh != null) Destroy(backdropMesh);
        if (quadMesh != null) Destroy(quadMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
        if (worldRoot != null) Destroy(worldRoot.gameObject);
        MooCritters.ClearCache();
    }

    void LateUpdate()
    {
        Vector4 look = Shader.GetGlobalVector(LookId);
        bool onA = Mathf.Abs(look.x - Design) < 0.5f, onB = Mathf.Abs(look.y - Design) < 0.5f;
        OnScreen = onA || onB;
        bool zone = neon != null && neon.ZoneLevel == Design;
        bool runnerHere = Mathf.Abs(look.z - Design) < 0.5f;

        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        UpdateFog(OnScreen);
        SetAir(runnerHere);
        if (!OnScreen || cam == null || runner == null)
        {
            if (wasOn) ClearAll();
            wasOn = false;
            return;
        }
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        Vector3 cp = cam.transform.position;
        bool teleport = wasOn && (cp - lastCam).sqrMagnitude > 1600f;   // a restart / checkpoint jump
        if (teleport) ClearAll();
        camVel = Vector3.Lerp(camVel, (cp - lastCam) / dt, 1f - Mathf.Exp(-dt * 3f));
        lastCam = cp;
        bool fill = !wasOn || teleport;
        wasOn = true;

        PushGlobals();
        UpdateCastPicture(dt);
        UpdateIslands(fill, zone || runnerHere, dt);
        UpdateCritters(dt);
        UpdateFlocks(dt, zone || runnerHere);
        UpdateBubble(dt);
    }

    // ------------------------------------------------------------------ globals

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized;
    }

    void PushGlobals()
    {
        float far = cam.farClipPlane;
        float rd = Vector3.Dot(runner.transform.position - cam.transform.position, cam.transform.forward);
        Shader.SetGlobalVector(SlabId, new Vector4(rd - 150f, rd + 200f, far - 1.5f - slabSpan, slabSpan));
        Vector3 r = Flat(cam.transform.right), f = Flat(cam.transform.forward);
        // a key light from up-left, a little toward the camera: faces read lit, shadows fall to the lower right
        Vector3 l = (-r * 0.55f + Vector3.up * 0.85f - f * 0.45f).normalized;
        Shader.SetGlobalVector(LightId, new Vector4(l.x, l.y, l.z, rim));
        Color vc = veilColor.linear;
        Shader.SetGlobalVector(VeilId, new Vector4(vc.r, vc.g, vc.b, veil));
        Shader.SetGlobalVector(FocusId, new Vector4(focusVeil, focusInner, focusOuter, desaturate));
        Color rc = rimColor.linear;
        Shader.SetGlobalVector(RimId, new Vector4(rc.r, rc.g, rc.b, 0f));
    }

    // ------------------------------------------------------------------ the cast picture: panorama, gaze, blinks

    /// <summary>The runner in the cast picture's pixels (nearest group), for the eyes to follow.</summary>
    Vector2 RunnerInPicture(float castHeight)
    {
        Vector3 vp = cam.WorldToViewportPoint(runner.transform.position);
        float A = cam.aspect;
        float X = (vp.x - 0.5f) * A + panSmooth;
        float gx = X - Mathf.Round(X / Period) * Period;
        float Wi = castHeight * Pic.x / Pic.y;
        return new Vector2((gx / Wi + 0.5f) * Pic.x, (1.02f - vp.y) / castHeight * Pic.y);
    }

    /// <summary>The runner in the chimp picture's pixels (the nearest chimp, right of each cast group).</summary>
    Vector2 RunnerInChimp(float castHeight)
    {
        Vector3 vp = cam.WorldToViewportPoint(runner.transform.position);
        float X = (vp.x - 0.5f) * cam.aspect + panSmooth;
        float gx = X - ChimpX - Mathf.Floor((X - ChimpX) / Period + 0.5f) * Period;
        float Hc = ChimpHeight * castHeight, Wc = Hc * ChimpPic.x / ChimpPic.y;
        return new Vector2((gx / Wc + 0.5f) * ChimpPic.x, (ChimpBottom + Hc - vp.y) / Hc * ChimpPic.y);
    }

    void UpdateCastPicture(float dt)
    {
        float t = Time.time;
        // panorama: the camera's turning (unwrapped) and its sideways travel, eased
        float yaw = cam.transform.eulerAngles.y;
        Vector3 cp = cam.transform.position;
        if (float.IsNaN(lastYawP)) { lastYawP = yaw; lastCamP = cp; climbSlow = cp.y; }
        panAcc += Mathf.DeltaAngle(lastYawP, yaw) / 180f * turnSlide * Cell;
        lastYawP = yaw;
        Vector3 d = cp - lastCamP;
        if (d.sqrMagnitude < 400f) panAcc += Vector3.Dot(d, Flat(cam.transform.right)) * travelSlide;
        else climbSlow = cp.y;
        lastCamP = cp;
        climbSlow = Mathf.Lerp(climbSlow, cp.y, 1f - Mathf.Exp(-dt * 0.35f));
        panSmooth = Mathf.SmoothDamp(panSmooth, panAcc, ref panVel, panEase, Mathf.Infinity, dt);
        float castH = backdropMaterial != null ? backdropMaterial.GetVector("_Calm").w : 1f;
        Shader.SetGlobalVector(PanId, new Vector4(panSmooth, Mathf.Clamp(-(cp.y - climbSlow) * 0.3f, -3f, 3f), Mathf.Sin(t * 0.5f), 0f));

        // who looks at whom: mostly at each other (often both ways), sometimes at the runner, now and then at you
        Vector2 run = RunnerInPicture(castH);
        for (int i = 0; i < 4; i++)
        {
            if (t >= gazeNext[i])
            {
                gazeNext[i] = t + Mathf.Lerp(1.8f, 4.5f, (float)rng.NextDouble());
                double r = rng.NextDouble();
                gazeMode[i] = r < 0.58 ? 0 : r < 0.88 ? 1 : 2;
                if (gazeMode[i] == 0)
                {
                    int o = rng.Next(3); if (o >= i) o++;
                    gazeWho[i] = o;
                    if (rng.NextDouble() < 0.5) { gazeMode[o] = 0; gazeWho[o] = i; gazeNext[o] = Mathf.Max(gazeNext[o], t + 1.6f); }
                }
            }
            Vector2 want = gazeMode[i] == 0 ? CastEyes[gazeWho[i]] : gazeMode[i] == 1 ? run : CastEyes[i] + new Vector2(0f, 20f);
            gaze[i] = Vector2.SmoothDamp(gaze[i] == Vector2.zero ? want : gaze[i], want, ref gazeVel[i], gazeEase, Mathf.Infinity, dt);
            // blinks (never all at once: the first ones are staggered)
            if (blinkNext[i] <= 0f) blinkNext[i] = t + 0.8f + i * 0.9f + (float)rng.NextDouble() * 2f;
            if (t >= blinkNext[i]) { blinkNext[i] = t + Mathf.Lerp(2.4f, 6.5f, (float)rng.NextDouble()); blinkT[i] = 0.18f; }
            blinkT[i] -= dt;
        }
        Shader.SetGlobalVector(GazeAId, new Vector4(gaze[0].x, gaze[0].y, gaze[1].x, gaze[1].y));
        Shader.SetGlobalVector(GazeBId, new Vector4(gaze[2].x, gaze[2].y, gaze[3].x, gaze[3].y));
        float B(int i) => blinkT[i] > 0f ? Mathf.Sin(Mathf.Clamp01(1f - blinkT[i] / 0.18f) * Mathf.PI) : 0f;
        Shader.SetGlobalVector(BlinkId, new Vector4(B(0), B(1), B(2), B(3)));

        // the chimp: the runner, you, her lipstick, or off toward the panda's group; she looks at you while she puckers and
        // blows her kiss (MooBackdrop's 9 s cycle on the backdrop clock)
        float cyc = Mathf.Repeat(Shader.GetGlobalVector(NlBackdropId).y, 9f);
        if (t >= chimpNext)
        {
            chimpNext = t + Mathf.Lerp(1.6f, 3.8f, (float)rng.NextDouble());
            double r = rng.NextDouble();
            chimpMode = r < 0.45 ? 0 : r < 0.65 ? 1 : r < 0.85 ? 2 : 3;
        }
        bool kissing = cyc > 4.6f && cyc < 7.6f;
        Vector2 cw = kissing || chimpMode == 1 ? ChimpEyes + new Vector2(0f, 12f)
                   : chimpMode == 0 ? RunnerInChimp(castH) : chimpMode == 2 ? ChimpLipstick : new Vector2(-900f, 60f);
        chimpGaze = Vector2.SmoothDamp(chimpGaze == Vector2.zero ? cw : chimpGaze, cw, ref chimpGazeVel, gazeEase, Mathf.Infinity, dt);
        if (chimpBlinkNext <= 0f) chimpBlinkNext = t + 1.3f + (float)rng.NextDouble() * 2f;
        if (t >= chimpBlinkNext && !kissing) { chimpBlinkNext = t + Mathf.Lerp(2.2f, 5.5f, (float)rng.NextDouble()); chimpBlinkT = 0.18f; }
        chimpBlinkT -= dt;
        float cb = chimpBlinkT > 0f ? Mathf.Sin(Mathf.Clamp01(1f - chimpBlinkT / 0.18f) * Mathf.PI) : 0f;
        Shader.SetGlobalVector(GazeCId, new Vector4(chimpGaze.x, chimpGaze.y, cb, 0f));
    }

    // ------------------------------------------------------------------ screen helpers (world-screen units)

    float ScreenW => 2f * cam.orthographicSize * cam.aspect;
    float ScreenH => 2f * cam.orthographicSize;

    Vector2 ToScreen(Vector3 world)
    {
        Vector3 vp = cam.WorldToViewportPoint(world);
        return new Vector2(vp.x * ScreenW, vp.y * ScreenH);
    }

    Vector3 WorldAt(Vector2 vp, float h)
    {
        Vector3 o = cam.ViewportToWorldPoint(new Vector3(vp.x, vp.y, cam.nearClipPlane));
        Vector3 d = cam.transform.forward;
        float dy = Mathf.Abs(d.y) > 1e-4f ? d.y : -1e-4f;
        return o + d * ((h - o.y) / dy);
    }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-5f));
        return (p - (a + ab * t)).magnitude;
    }

    void CollectPath()
    {
        pathScreen.Clear();
        if (pathGen == null || pathGen.Zones == null) return;
        foreach (var zone in pathGen.Zones)
        {
            if (zone == null || zone.segments == null) continue;
            foreach (var seg in zone.segments)
            {
                if (seg == null) continue;
                Vector2 a = ToScreen(seg.startPosition), b = ToScreen(seg.endPosition);
                pathScreen.Add(new Vector4(a.x, a.y, b.x, b.y));
            }
        }
    }

    float PathDist(Vector2 s)
    {
        float d = 1e6f;
        foreach (var p in pathScreen) d = Mathf.Min(d, SegDist(s, new Vector2(p.x, p.y), new Vector2(p.z, p.w)));
        return d;
    }

    // ------------------------------------------------------------------ hangouts

    int PickVariant()
    {
        // the least-used variant on screen, ties broken at random (a monkey tree and a pond rarely twice in a row)
        int best = 0, bestN = int.MaxValue;
        int start = rng.Next(MooCritters.IslandVariants);
        for (int k = 0; k < MooCritters.IslandVariants; k++)
        {
            int v = (start + k) % MooCritters.IslandVariants, n = 0;
            foreach (var isl in live) if (isl.variant == v) n++;
            if (n < bestN) { bestN = n; best = v; }
        }
        return best;
    }

    Vector2 EdgePoint(float rx, float ry)
    {
        // new ground arrives from where the camera is heading
        float sx = Vector3.Dot(camVel, cam.transform.right), sy = Vector3.Dot(camVel, cam.transform.up);
        float wR = Mathf.Max(0f, sx), wL = Mathf.Max(0f, -sx), wT = Mathf.Max(0f, sy) + 0.5f, wB = Mathf.Max(0f, -sy);
        float pick = (float)rng.NextDouble() * (wR + wL + wT + wB);
        float u = Mathf.Lerp(0.06f, 0.94f, (float)rng.NextDouble());
        if ((pick -= wT) < 0f) return new Vector2(u, 1f + ry + 0.03f);
        if ((pick -= wR) < 0f) return new Vector2(1f + rx + 0.03f, u);
        if ((pick -= wL) < 0f) return new Vector2(-rx - 0.03f, u);
        return new Vector2(u, -ry - 0.03f);
    }

    bool TrySpawn(bool inside)
    {
        int variant = PickVariant();
        float R = MooCritters.IslandRadius(variant) * critterScale;
        float W = ScreenW, Hh = ScreenH;
        float rx = (R + 1.2f) / W, ry = (R * 0.6f + 2.4f) / Hh;
        Vector2 rs = ToScreen(runner.transform.position);
        float bestScore = -1e9f;
        Vector2 best = default;
        for (int k = 0; k < 12; k++)
        {
            Vector2 vp = inside ? new Vector2(Mathf.Lerp(0.06f, 0.94f, (float)rng.NextDouble()), Mathf.Lerp(0.05f, 0.95f, (float)rng.NextDouble()))
                                : EdgePoint(rx, ry);
            Vector2 s = new Vector2(vp.x * W, vp.y * Hh + 1.2f);
            float score = Mathf.Min(PathDist(s) - (R + pathClearance), (s - rs).magnitude - (R + runnerClearance));
            foreach (var o in live)
            {
                Vector2 so = ToScreen(o.basePos) + new Vector2(0f, 1.2f);
                score = Mathf.Min(score, (s - so).magnitude - (R + o.radius + 0.8f));
            }
            if (score > bestScore) { bestScore = score; best = vp; }
        }
        if (bestScore < 0f) return false;
        Place(variant, best);
        return true;
    }

    void Place(int variant, Vector2 vp)
    {
        Island isl = null;
        for (int i = 0; i < pool.Count; i++)
            if (pool[i].variant == variant) { isl = pool[i]; pool.RemoveAt(i); break; }
        if (isl == null) isl = MakeIsland(variant);
        isl.basePos = WorldAt(vp, runner.transform.position.y - islandDrop);
        isl.go.transform.position = isl.basePos;
        Vector3 toCam = -Flat(cam.transform.forward);
        float yaw = Mathf.Atan2(toCam.x, toCam.z) * Mathf.Rad2Deg + Mathf.Lerp(-22f, 22f, (float)rng.NextDouble());
        isl.go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        isl.go.transform.localScale = Vector3.one * critterScale;
        isl.offTime = 0f; isl.age = 0f; isl.seen = false; isl.noticed = false;
        isl.bobPhase = (float)rng.NextDouble() * 6.28f;
        foreach (var r in isl.rigs) ResetRig(r);
        isl.go.SetActive(true);
        live.Add(isl);
    }

    Island MakeIsland(int variant)
    {
        var go = new GameObject("MooIsland" + variant);
        go.transform.SetParent(worldRoot, false);
        Mesh ground = MooCritters.Island(variant, out MooCritters.Slot[] slots);
        go.AddComponent<MeshFilter>().sharedMesh = ground;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = toonMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        var isl = new Island { variant = variant, go = go, ground = mr, radius = MooCritters.IslandRadius(variant) };
        int birdN = 0;
        foreach (var s in slots)
        {
            var r = MooCritters.Build(s.species, s.species == MooCritters.Species.Bird ? s.variant + birdN++ : s.variant, go.transform, toonMaterial);
            Vector3 p = s.pos;
            if (s.species == MooCritters.Species.Bird) { r.root.localScale = Vector3.one * birdScale; p.y += 0.16f * birdScale; r.flier = false; }
            else r.root.localScale = Vector3.one * castScale;
            r.root.localPosition = p;
            r.root.localRotation = Quaternion.Euler(0f, s.yaw, 0f);
            r.rootRest = r.root.localRotation;
            r.rootPos = p;
            isl.rigs.Add(r);
        }
        return isl;
    }

    void ResetRig(MooCritters.Rig r)
    {
        r.root.localPosition = r.rootPos;
        r.root.localRotation = r.rootRest;
        r.yaw = r.pitch = r.yawVel = r.pitchVel = 0f;
        r.phase = (float)rng.NextDouble() * 10f;
        float now = Time.time;
        r.nextGaze = now + (float)rng.NextDouble() * 1.5f;
        r.nextBlink = now + 1f + (float)rng.NextDouble() * 3f;
        r.nextTalk = now + 2f + (float)rng.NextDouble() * 6f;
        r.nextMoo = now + 6f + (float)rng.NextDouble() * 14f;
        r.blink = r.talk = r.moo = r.surprise = 0f;
        r.lookAt = null;
        if (r.head != null) r.head.localRotation = r.headRest;
        if (r.eyeL != null) { r.eyeL.localRotation = Quaternion.identity; r.eyeL.localScale = r.eyeScale; }
        if (r.eyeR != null) { r.eyeR.localRotation = Quaternion.identity; r.eyeR.localScale = r.eyeScale; }
        r.lookPoint = r.head != null ? r.head.position + r.root.forward * 4f : r.root.position;
    }

    bool OffScreen(Vector3 world, float rWorld, float hUp, float margin)
    {
        Vector3 vp = cam.WorldToViewportPoint(world);
        float rx = rWorld / ScreenW, ryTop = (rWorld * 0.6f + hUp) / ScreenH, ryBot = (rWorld * 0.6f + 2.6f) / ScreenH;
        return vp.x < -rx - margin || vp.x > 1f + rx + margin || vp.y < -ryTop - margin || vp.y > 1f + ryBot + margin;
    }

    void UpdateIslands(bool fill, bool spawn, float dt)
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var isl = live[i];
            isl.age += dt;
            bool off = OffScreen(isl.basePos, isl.radius * critterScale, 4f, 0.02f);
            if (!off) isl.seen = true;
            isl.offTime = off ? isl.offTime + dt : 0f;
            if ((isl.seen && isl.offTime > 0.6f) || (!isl.seen && isl.age > 14f)) { Retire(i); continue; }
            float b = Mathf.Sin(Time.time * 0.45f + isl.bobPhase) * 0.12f;
            isl.go.transform.position = isl.basePos + Vector3.up * b;
        }
        if (!spawn || toonMaterial == null) return;
        if (fill)
        {
            CollectPath();
            for (int k = 0; k < islandsOnScreen * 3 && live.Count < islandsOnScreen; k++) TrySpawn(true);
            nextSpawn = Time.time + 0.4f;
            return;
        }
        if (live.Count < islandsOnScreen && Time.time >= nextSpawn)
        {
            CollectPath();
            TrySpawn(false);
            nextSpawn = Time.time + 0.35f;
        }
    }

    void Retire(int i)
    {
        var isl = live[i];
        live.RemoveAt(i);
        if (bubbleCow != null && isl.rigs.Contains(bubbleCow)) { bubbleCow = null; if (bubble != null) bubble.gameObject.SetActive(false); }
        isl.go.SetActive(false);
        pool.Add(isl);
    }

    void ClearAll()
    {
        for (int i = live.Count - 1; i >= 0; i--) Retire(i);
        for (int i = flocks.Count - 1; i >= 0; i--) RetireFlock(i);
        if (bubble != null) bubble.gameObject.SetActive(false);
        bubbleCow = null;
        if (hearts != null) hearts.Clear();
        if (notes != null) notes.Clear();
    }

    // ------------------------------------------------------------------ the critters' life

    void UpdateCritters(float dt)
    {
        float t = Time.time;
        Vector3 rp = runner.transform.position;
        Vector2 rs = ToScreen(rp);
        foreach (var isl in live)
        {
            if (!isl.go.activeSelf || !isl.ground.isVisible) continue;
            Vector2 si = ToScreen(isl.basePos) + new Vector2(0f, 1.2f);
            bool near = (si - rs).magnitude < noticeRadius + isl.radius;
            if (near && !isl.noticed)
            {
                // the runner zooms past: everyone turns to look, eyes wide
                isl.noticed = true;
                foreach (var r in isl.rigs) { r.lookAt = null; r.lookPoint = rp; r.surprise = 1.6f; r.nextGaze = t + 2.4f + (float)rng.NextDouble(); }
            }
            else if (!near && isl.noticed && (si - rs).magnitude > noticeRadius + isl.radius + 6f) isl.noticed = false;
            foreach (var r in isl.rigs) Animate(r, isl, t, dt, rp);
        }
    }

    void PickGaze(MooCritters.Rig r, Island isl, float t)
    {
        r.nextGaze = t + Mathf.Lerp(gazeMin, gazeMax, (float)rng.NextDouble());
        double roll = rng.NextDouble();
        if (roll < 0.66 && isl.rigs.Count > 1)
        {
            MooCritters.Rig o;
            do { o = isl.rigs[rng.Next(isl.rigs.Count)]; } while (o == r);
            r.lookAt = o;
            // often they look right back: a moment of eye contact
            if (rng.NextDouble() < 0.55 && o.surprise <= 0f) { o.lookAt = r; o.nextGaze = Mathf.Max(o.nextGaze, t + 1.5f); }
        }
        else
        {
            r.lookAt = null;
            Vector3 fwd = r.root.forward;
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            r.lookPoint = (r.head != null ? r.head.position : r.root.position) + fwd * 3f + side * Mathf.Lerp(-2.5f, 2.5f, (float)rng.NextDouble()) + Vector3.up * Mathf.Lerp(-0.6f, 1.6f, (float)rng.NextDouble());
        }
    }

    static Vector3 HeadPoint(MooCritters.Rig r)
    {
        if (r.eyeL != null && r.eyeR != null) return (r.eyeL.position + r.eyeR.position) * 0.5f;
        return r.head != null ? r.head.position : r.root.position + Vector3.up * 0.4f;
    }

    void Animate(MooCritters.Rig r, Island isl, float t, float dt, Vector3 runnerPos)
    {
        if (t >= r.nextGaze) PickGaze(r, isl, t);
        Vector3 target = r.lookAt != null ? HeadPoint(r.lookAt) : r.lookPoint;
        if (r.surprise > 0f) { target = runnerPos + Vector3.up * 0.5f; r.surprise -= dt; }
        float k = 0.5f + 0.5f * Mathf.Sin(t * 1.6f + r.phase);

        // breathing / bobbing
        if (r.species == MooCritters.Species.Monkey)
        {
            // hanging from the branch by its tail: a slow swing
            r.root.localRotation = r.rootRest * Quaternion.Euler(12f * Mathf.Sin(t * 0.55f + r.phase), 0f, 4f * Mathf.Sin(t * 0.31f + r.phase));
        }
        else if (r.species == MooCritters.Species.Bird)
        {
            // perched: a hop now and then, pecking
            float hop = Mathf.Max(0f, Mathf.Sin(t * 1.3f + r.phase * 3f) - 0.93f) / 0.07f;
            r.root.localPosition = r.rootPos + Vector3.up * hop * 0.25f;
            r.root.localRotation = r.rootRest * Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(t * 0.8f + r.phase) - 0.7f) * 90f, 25f * Mathf.Sin(t * 0.37f + r.phase), 0f);
            float fl = hop > 0.01f ? 50f * Mathf.Sin(t * 30f) : 0f;
            if (r.wingL != null) r.wingL.localRotation = Quaternion.Euler(0f, 0f, -fl);
            if (r.wingR != null) r.wingR.localRotation = Quaternion.Euler(0f, 0f, fl);
            return;
        }
        else
        {
            r.root.localPosition = r.rootPos + Vector3.up * (0.012f * k);
        }

        // the head turns toward what it looks at (slowly), the eyes lead
        if (r.head != null)
        {
            Transform parent = r.head.parent;
            Vector3 local = Quaternion.Inverse(parent.rotation * r.headRest) * (target - r.head.position);
            float wantYaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -70f, 70f);
            float wantPitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -28f, 30f);
            float mooLift = 0f;
            if (r.moo > 0f) mooLift = -18f * Mathf.Sin(Mathf.Clamp01(1f - r.moo / 1.8f) * Mathf.PI);
            r.yaw = Mathf.SmoothDampAngle(r.yaw, wantYaw, ref r.yawVel, headEase, Mathf.Infinity, dt);
            r.pitch = Mathf.SmoothDampAngle(r.pitch, wantPitch + mooLift, ref r.pitchVel, headEase, Mathf.Infinity, dt);
            float tilt = 6f * Mathf.Sin(t * 0.4f + r.phase);
            r.head.localRotation = r.headRest * Quaternion.Euler(r.pitch, r.yaw, tilt);
        }
        float ease = 1f - Mathf.Exp(-dt / Mathf.Max(eyeEase, 0.01f));
        // blink + wide-eyed surprise
        if (t >= r.nextBlink) { r.blink = 0.14f; r.nextBlink = t + Mathf.Lerp(2.4f, 6f, (float)rng.NextDouble()); }
        float lid = r.blink > 0f ? 0.12f : 1f;
        r.blink -= dt;
        float wide = 1f + 0.2f * Mathf.Clamp01(r.surprise);
        Eye(r.eyeL, target, ease, r.eyeScale, lid, wide);
        Eye(r.eyeR, target, ease, r.eyeScale, lid, wide);

        // mouths: cows and the sheep chew, ducks quack in turns, a cow moos now and then
        bool cow = r.species == MooCritters.Species.Cow || r.species == MooCritters.Species.BrownCow;
        bool duck = r.species == MooCritters.Species.Duckling || r.species == MooCritters.Species.Mallard;
        if (cow && t >= r.nextMoo && bubbleCow == null && isl.ground.isVisible)
        {
            r.moo = 1.8f;
            r.nextMoo = t + Mathf.Lerp(12f, 24f, (float)rng.NextDouble());
            bubbleCow = r;
            bubbleT = 0f;
        }
        if (duck && t >= r.nextTalk)
        {
            r.talk = Mathf.Lerp(0.8f, 1.6f, (float)rng.NextDouble());
            r.nextTalk = t + Mathf.Lerp(4f, 9f, (float)rng.NextDouble());
        }
        if (r.jaw != null)
        {
            float open;
            if (r.moo > 0f) open = 26f * Mathf.Sin(Mathf.Clamp01(1f - r.moo / 1.8f) * Mathf.PI);
            else if (r.talk > 0f) open = 18f * Mathf.Abs(Mathf.Sin(t * 13f));
            else if (cow || r.species == MooCritters.Species.Sheep) open = 3f + 3f * Mathf.Sin(t * 2.3f + r.phase);
            else open = 0f;
            float grind = (cow || r.species == MooCritters.Species.Sheep) && r.moo <= 0f ? 7f * Mathf.Sin(t * 1.15f + r.phase) : 0f;
            r.jaw.localRotation = r.jawRest * Quaternion.Euler(open, grind, 0f);
        }
        if (r.talk > 0f)
        {
            if (notes != null && Mathf.Repeat(t + r.phase, 0.55f) < dt && r.head != null && r.species == MooCritters.Species.Duckling)
                Emote(notes, r.head.position + Vector3.up * 0.6f, new Color(1f, 0.92f, 0.6f, 1f));
            r.talk -= dt;
        }
        if (r.moo > 0f) r.moo -= dt;
        // a heart when two cows hold each other's gaze
        if (cow && r.lookAt != null && r.lookAt.lookAt == r && hearts != null && rng.NextDouble() < dt * 0.12 && r.head != null)
            Emote(hearts, r.head.position + Vector3.up * 0.8f, new Color(1f, 0.55f, 0.7f, 1f));
        if (r.tail != null)
            r.tail.localRotation = r.tailRest * Quaternion.Euler(0f, 0f, 20f * Mathf.Sin(t * 1.25f + r.phase) + 25f * Mathf.Max(0f, Mathf.Sin(t * 0.37f + r.phase) - 0.85f) / 0.15f);
    }

    static void Eye(Transform e, Vector3 target, float ease, Vector3 baseScale, float lid, float wide)
    {
        if (e == null) return;
        Vector3 dl = Quaternion.Inverse(e.parent.rotation) * (target - e.position);
        Quaternion want = dl.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dl.normalized, Vector3.up) : Quaternion.identity;
        want = Quaternion.RotateTowards(Quaternion.identity, want, 34f);
        e.localRotation = Quaternion.Slerp(e.localRotation, want, ease);
        e.localScale = new Vector3(baseScale.x * wide, baseScale.y * wide * lid, baseScale.z * wide);
    }

    // ------------------------------------------------------------------ the "MOO!" bubble

    void BuildBubble()
    {
        if (bubbleMaterial == null) return;
        quadMesh = new Mesh { name = "MooQuad" };
        quadMesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        quadMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quadMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        quadMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quadMesh.RecalculateBounds();
        var go = new GameObject("MooBubble");
        go.transform.SetParent(worldRoot, false);
        go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = bubbleMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        bubble = go.transform;
        go.SetActive(false);
    }

    void UpdateBubble(float dt)
    {
        if (bubble == null) return;
        if (bubbleCow == null || bubbleCow.head == null || !bubbleCow.root.gameObject.activeInHierarchy)
        {
            if (bubble.gameObject.activeSelf) bubble.gameObject.SetActive(false);
            bubbleCow = null;
            return;
        }
        bubbleT += dt;
        const float life = 2.2f;
        if (bubbleT > life) { bubble.gameObject.SetActive(false); bubbleCow = null; return; }
        if (!bubble.gameObject.activeSelf) bubble.gameObject.SetActive(true);
        // pops up with a little overshoot, wobbles, shrinks away
        float a = Mathf.Clamp01(bubbleT / 0.3f), b = Mathf.Clamp01((life - bubbleT) / 0.25f);
        float s = (a < 1f ? Mathf.Sin(a * Mathf.PI * 0.5f) * (1f + 0.25f * Mathf.Sin(a * Mathf.PI)) : 1f) * b;
        bubble.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, 4f * Mathf.Sin(bubbleT * 5f));
        bubble.position = bubbleCow.head.position + cam.transform.up * (1.25f + 0.1f * bubbleT) + cam.transform.right * 0.5f;
        bubble.localScale = Vector3.one * 1.9f * critterScale * s;
    }

    // ------------------------------------------------------------------ birds

    void UpdateFlocks(float dt, bool spawn)
    {
        float t = Time.time;
        if (spawn && t >= nextFlock && flocks.Count < maxFlocks && toonMaterial != null)
        {
            SpawnFlock();
            nextFlock = t + flockEvery * Mathf.Lerp(0.7f, 1.3f, (float)rng.NextDouble());
        }
        for (int i = flocks.Count - 1; i >= 0; i--)
        {
            var f = flocks[i];
            f.age += dt;
            f.pos += f.vel * dt;
            if (t >= f.nextGlide) { f.glideUntil = t + Mathf.Lerp(0.8f, 1.6f, (float)rng.NextDouble()); f.nextGlide = f.glideUntil + Mathf.Lerp(1.4f, 2.6f, (float)rng.NextDouble()); }
            bool glide = t < f.glideUntil;
            Vector3 dir = f.vel.normalized, side = Vector3.Cross(Vector3.up, dir);
            bool anyOn = false;
            for (int b = 0; b < f.birds.Count; b++)
            {
                var r = f.birds[b];
                Vector3 o = f.offsets[b];
                float ph = r.phase;
                Vector3 p = f.pos + side * o.x + dir * o.z + Vector3.up * (o.y + 0.3f * Mathf.Sin(t * 1.7f + ph));
                r.root.position = p;
                r.root.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(-6f * Mathf.Cos(t * 1.7f + ph), 0f, 8f * Mathf.Sin(t * 0.9f + ph));
                float flap = glide ? 12f + 4f * Mathf.Sin(t * 3f + ph) : 55f * Mathf.Sin(t * 10f + ph);
                r.wingL.localRotation = Quaternion.Euler(0f, 0f, -flap);
                r.wingR.localRotation = Quaternion.Euler(0f, 0f, flap);
                if (!OffScreen(p, 0.6f, 0.6f, 0.02f)) anyOn = true;
            }
            if (anyOn) f.seen = true;
            if ((f.seen && !anyOn) || f.age > 30f) RetireFlock(i);
        }
    }

    void SpawnFlock()
    {
        bool fromLeft = rng.NextDouble() < 0.5;
        float vy = Mathf.Lerp(0.55f, 0.92f, (float)rng.NextDouble());
        Vector2 vp = new Vector2(fromLeft ? -0.08f : 1.08f, vy);
        var f = new Flock();
        f.pos = WorldAt(vp, runner.transform.position.y + 2f);
        Vector3 right = Flat(cam.transform.right);
        f.vel = (fromLeft ? right : -right) * Mathf.Lerp(3.4f, 4.6f, (float)rng.NextDouble()) + Flat(cam.transform.forward) * Mathf.Lerp(-0.6f, 0.6f, (float)rng.NextDouble());
        f.nextGlide = Time.time + 1.5f;
        int n = 3 + rng.Next(3);
        int colour = rng.Next(4);
        for (int b = 0; b < n; b++)
        {
            MooCritters.Rig r = null;
            for (int i = 0; i < spareBirds.Count; i++)
                if (spareBirds[i] != null) { r = spareBirds[i]; spareBirds.RemoveAt(i); break; }
            if (r == null)
            {
                r = MooCritters.Build(MooCritters.Species.Bird, colour + b, worldRoot, toonMaterial);
                r.root.localScale = Vector3.one * birdScale;
            }
            r.root.gameObject.SetActive(true);
            r.phase = (float)rng.NextDouble() * 6.28f;
            int row = (b + 1) / 2;
            float sgn = (b & 1) == 0 ? 1f : -1f;
            f.offsets.Add(new Vector3(sgn * row * 0.9f, Mathf.Lerp(-0.3f, 0.3f, (float)rng.NextDouble()), -row * 0.9f));
            f.birds.Add(r);
        }
        flocks.Add(f);
    }

    void RetireFlock(int i)
    {
        var f = flocks[i];
        foreach (var r in f.birds) { r.root.gameObject.SetActive(false); spareBirds.Add(r); }
        flocks.RemoveAt(i);
    }

    // ------------------------------------------------------------------ air: cartoon particles behind the track

    void BuildAir()
    {
        if (cam == null) return;
        if (daisyMaterial != null) daisies = MakeAir("MooDaisies", daisyMaterial, true);
        if (sparkleMaterial != null) sparkles = MakeAir("MooSparkles", sparkleMaterial, true);
        if (cloudMaterial != null) clouds = MakeAir("MooClouds", cloudMaterial, true);
        if (heartMaterial != null) hearts = MakeAir("MooHearts", heartMaterial, false);
        if (noteMaterial != null) notes = MakeAir("MooNotes", noteMaterial, false);
    }

    ParticleSystem MakeAir(string name, Material mat, bool onCamera)
    {
        var go = new GameObject(name);
        go.transform.SetParent(onCamera ? cam.transform : worldRoot, false);
        go.SetActive(false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        main.startSpeed = 0f;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.enabled = onCamera;
        var noise = ps.noise;
        noise.enabled = true;
        noise.quality = ParticleSystemNoiseQuality.Low;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.minParticleSize = 0f;
        pr.maxParticleSize = 0.08f;
        if (!onCamera)
        {
            // emotes: popped by the critters (Emit), rising slowly with a wobble, a little pop in size
            var em = ps.emission;
            em.enabled = false;
            main.startLifetime = 2.4f;
            main.startSize = 0.55f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(0.55f, 0.8f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            noise.strength = 0.25f; noise.frequency = 0.6f; noise.scrollSpeed = 0.3f;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.12f, 1.15f), new Keyframe(0.22f, 1f), new Keyframe(1f, 0.85f)));
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            go.SetActive(true);
            ps.Play(true);
        }
        return ps;
    }

    void Emote(ParticleSystem ps, Vector3 at, Color c)
    {
        var ep = new ParticleSystem.EmitParams { position = at + Random.insideUnitSphere * 0.15f, startColor = c, startSize = 0.55f * critterScale, startLifetime = 2.4f, applyShapeToPosition = false };
        ps.Emit(ep, 1);
    }

    void SetAir(bool on)
    {
        if (on == airOn) return;
        airOn = on;
        foreach (ParticleSystem ps in new[] { daisies, sparkles, clouds })
        {
            if (ps == null) continue;
            if (!on) { ps.Stop(true, ParticleSystemStopBehavior.StopEmitting); continue; }
            ps.gameObject.SetActive(true);
            float h = cam.orthographic ? cam.orthographicSize : 20f;
            float w = h * Mathf.Max(cam.aspect, 0.4f);
            float behind = runner != null ? Vector3.Dot(runner.transform.position - cam.transform.position, cam.transform.forward) + 22f : 80f;
            var shape = ps.shape;
            shape.scale = new Vector3(w * 2.3f, h * 2.3f, 26f);
            ps.transform.localPosition = new Vector3(0f, 0f, behind);
            var main = ps.main;
            var em = ps.emission;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            var noise = ps.noise;
            var rot = ps.rotationOverLifetime;
            if (ps == daisies)
            {
                // daisies tumbling slowly down through the sky
                main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 11f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.9f), new Color(1f, 0.96f, 0.88f, 0.85f));
                em.rateOverTime = 3.5f;
                vel.x = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.7f, -0.35f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                noise.strength = 0.7f; noise.frequency = 0.3f; noise.scrollSpeed = 0.15f;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            }
            else if (ps == sparkles)
            {
                // little four-point stars twinkling in place
                main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.6f, 0.8f), new Color(1f, 1f, 0.9f, 0.7f));
                em.rateOverTime = 4f;
                vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                vel.y = new ParticleSystem.MinMaxCurve(0.0f, 0.12f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                noise.strength = 0.1f; noise.frequency = 0.2f; noise.scrollSpeed = 0.05f;
            }
            else
            {
                // soft cartoon cloud puffs drifting through the low sky
                shape.scale = new Vector3(w * 3f, h * 2.2f, 30f);
                ps.transform.localPosition = new Vector3(0f, -h * 0.2f, behind + 10f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(18f, 26f);
                main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.48f, 0.42f, 0.22f), new Color(0.5f, 0.44f, 0.4f, 0.16f));
                main.maxParticles = 14;
                em.rateOverTime = 0.45f;
                main.prewarm = true;
                vel.x = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.05f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                noise.strength = 0.2f; noise.frequency = 0.05f; noise.scrollSpeed = 0.02f;
                ps.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.5f;
            }
            ps.Play(true);
        }
    }

    // ------------------------------------------------------------------ sky quad + fog

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("MooBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 1f);
        backdropMesh = new Mesh { name = "MooBackdropQuad" };
        backdropMesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        backdropMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        backdropMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        backdropMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        go.AddComponent<MeshFilter>().sharedMesh = backdropMesh;
        backdropRenderer = go.AddComponent<MeshRenderer>();
        backdropRenderer.sharedMaterial = backdropMaterial;
        backdropRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        backdropRenderer.receiveShadows = false;
        backdropRenderer.enabled = false;
    }

    void UpdateFog(bool on)
    {
        if (chasm == null) chasm = ChasmFog.Active;
        if (chasm == null) return;
        if (!fogCaptured) { sceneVeil = chasm.veil; sceneHaze = chasm.hazeMax; fogCaptured = true; }
        float target = on ? 1f : 0f;
        if (fogBlend == target && !on) return;
        if (fogBlend <= 0f && on) { entryVeil = chasm.veil; entryHaze = chasm.hazeMax; }
        fogBlend = fogBlend < 0f ? target : Mathf.MoveTowards(fogBlend, target, Time.deltaTime / Mathf.Max(0.01f, fogEaseSeconds));
        float k = fogBlend * fogBlend * (3f - 2f * fogBlend);
        if (on || fogBlend > 0f)
        {
            chasm.veil = Mathf.Lerp(on ? entryVeil : sceneVeil, fogVeil, k);
            chasm.hazeMax = Mathf.Lerp(on ? entryHaze : sceneHaze, fogHaze, k);
        }
    }
}
