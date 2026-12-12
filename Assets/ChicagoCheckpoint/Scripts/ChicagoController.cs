using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Chicago" (MainScene prop camera 3.15, design 18 of the Neon levels - Tools > Neon Levels > Chicago > Build + wire 3.15):
/// the city as a comic-book panel. NeonLevelsController writes the look id, the guide colour and swaps the runner. On top:
///   Panorama  ChBackdrop on a far-plane quad: the BAKED 360 degree city (ChicagoBaker -> ChCity.png) under a teal comic sky
///             with inked cumulus and airliners. The camera's heading turns the ring (_ChPano.x), so every turn of the run
///             looks down another street - the lake and Navy Pier one way, the Loop and the Willis Tower another, the
///             Hancock over Streeterville, the river's arms. It never moves with travel (a sky does not).
///   River     the water in the panorama moves (ripples drifting downstream); tour boats, yellow water taxis, barges and
///             sailboats crawl along it (here: positions on ChCityPlan's river arms, a few metres a second - very slow)
///   Dusk      _ChDay.x runs 0 (afternoon) -> 1 (golden sunset, the second reference) through the level by the runner's leg
///   Blocks    the background generator lays a few city blocks BELOW the track (far from the legs, never between them):
///             brick walk-ups with rooftop water tanks, autumn pocket parks, now and then a glass or art deco tower - ROOTED
///             (ChProp pulls their feet far down) and sinking with depth into the panorama's own colour at that spot
///   Light     _ChLight from the camera's left (the side that lights the legs)
/// Purely visual: never touches gameplay or the camera. Everything it changes is put back on disable.
/// </summary>
[DefaultExecutionOrder(1053)]   // after NeonLevelsController (1030) and the other level controllers
public class ChicagoController : MonoBehaviour, ILevelWorld315
{
    public const int Design = 18;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material propMaterial;
    [Tooltip("The baked panorama (ChicagoBaker): rgb colour, alpha 1 solid / 0.5 water / 0 sky.")]
    public Texture2D city;
    [Tooltip("The level's look (to find its profile for the dusk progress).")]
    public AtmosphereLook look;

    [Header("Panorama")]
    [Tooltip("Added to the camera's heading (degrees): which bearing of the city faces the camera's forward.")]
    public float headingOffset = -63f;
    [Tooltip("Screen heights the panorama is lifted (+ = the horizon higher).")]
    public float lift = 0f;
    [Range(0f, 1f)] public float calm = 0.45f;
    [Tooltip("How far the city slides sideways as the runner moves left / right on screen, as a share of the track's own " +
             "screen motion (0 = the city stands still until the camera turns). A far city moves much less than the track.")]
    [Range(0f, 0.5f)] public float parallax = 0.15f;
    [Tooltip("The most it slides away from centre (screen heights); it gets stiffer toward this.")]
    public float parallaxMax = 0.24f;
    [Tooltip("Seconds for the slide to settle back to centre while the runner zig-zags.")]
    public float parallaxReturn = 22f;
    [Tooltip("The same for the runner going UP / DOWN the screen (climbs and drops): the city rises / sinks a little with the track.")]
    [Range(0f, 0.5f)] public float parallaxVertical = 0.1f;
    public float parallaxVerticalMax = 0.07f;

    [Header("Sky life")]
    [Tooltip("Far jets, geese and gulls, sent in where the camera looks so there is always a little going on.")]
    public bool skyLife = true;
    [Tooltip("Far airliners at a time, each laying a contrail that spreads, breaks up and fades.")]
    [Range(0, 4)] public int jets = 3;
    [Tooltip("Seconds a jet slot waits before sending the next one (min, max).")]
    public Vector2 jetGap = new Vector2(3f, 14f);
    [Tooltip("Vs of Canada geese (autumn) crossing at a time.")]
    [Range(0, 2)] public int geese = 2;
    public Vector2 geeseGap = new Vector2(12f, 40f);
    [Tooltip("Groups of gulls wheeling over the river and the lake at a time.")]
    [Range(0, 2)] public int gulls = 2;
    public Vector2 gullGap = new Vector2(6f, 22f);
    [Tooltip("Cloud shadows drifting over the city (0 = none).")]
    [Range(0f, 1f)] public float cloudShadows = 0.5f;
    [Tooltip("Red warning lights on the Willis and Hancock antennas and Trump's spire.")]
    public bool beacons = true;
    [Tooltip("Skyline windows lighting up toward sunset (0 = none).")]
    [Range(0f, 1f)] public float skylineLights = 0.6f;

    [Header("Boats")]
    public bool boats = true;
    [Tooltip("Speed multiplier (1 = a few metres a second: very slow at this distance).")]
    public float boatSpeed = 1f;

    [Header("City blocks below the track")]
    public bool blocks = true;
    /// <summary>NeonLevelsController leaves the rocks on for this level only while the blocks are on.</summary>
    public static bool BlocksOn { get; private set; }
    public PixelCheckpointController.RockLayout chRocks = DefaultRocks();

    [Header("Dusk")]
    public Vector2 duskRange = new Vector2(0f, 1f);
    public float duskSeconds = 150f;
    public float duskEase = 0.05f;

    [Header("Fog while in the level")]
    [Range(0f, 0.9f)] public float veil = 0f;
    [Range(0f, 1f)] public float hazeMax = 0.05f;
    public float fogEaseSeconds = 1.5f;

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CameraParentRotator rig;
    public NeonLevelsController neon;
    public PathBackgroundGenerator background;
    public LookTransitionDirector director;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int RunId = Shader.PropertyToID("_NlRun");
    static readonly int DayId = Shader.PropertyToID("_ChDay");
    static readonly int PanoId = Shader.PropertyToID("_ChPano");
    static readonly int AirId = Shader.PropertyToID("_ChAir");
    static readonly int LightId = Shader.PropertyToID("_ChLight");
    static readonly int SlabId = Shader.PropertyToID("_ChSlab");
    static readonly int CityMapId = Shader.PropertyToID("_ChCityMap");
    static readonly int CityId = Shader.PropertyToID("_ChCity");
    static readonly int BoatId = Shader.PropertyToID("_ChBoat");
    static readonly int BoatBId = Shader.PropertyToID("_ChBoatB");
    static readonly int LifeId = Shader.PropertyToID("_ChLife");
    static readonly int LifeBId = Shader.PropertyToID("_ChLifeB");
    static readonly int LifeCId = Shader.PropertyToID("_ChLifeC");
    static readonly int FxId = Shader.PropertyToID("_ChFx");

    const float Ring = 2f * Mathf.PI / 2.3f;   // = kChRing: the panorama's width in screen heights

    public bool OnScreen { get; private set; }
    public float Dusk => dusk;

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    ChasmFog chasm;
    PixelCheckpointController.RockLayout originalRocks;
    GameObject[] sceneWallPrefabs, blockTemplates;
    GameObject blockRoot;
    bool rocksCh, blocksSwapped, fogCaptured, wasHere;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    float dusk, enterTime, runnerY;
    bool runnerYSet;
    Vector3 lastRun;
    bool lastRunSet;
    float slideV, slideVShown, slide, slideShown;     // the travel parallax (screen heights): target and eased
    float panNow;                // the ring pan this frame (0..1)
    int sceneMaxStack = -1;
    CheckpointProfile profile;
    readonly List<Mesh> madeMeshes = new List<Mesh>();

    public static PixelCheckpointController.RockLayout DefaultRocks() => new PixelCheckpointController.RockLayout
    {
        wallChance = 0.4f, wallsPerCell = 1, wallWidth = new Vector2(8f, 13f), wallTopRange = new Vector2(-52f, -32f),
        wallClearance = 36f, floatingChance = 0f, floatingPerCell = 0, floatingWidth = new Vector2(4f, 8f),
        floatingHeightRange = new Vector2(-20f, -9f), floatingClearance = 12f, debrisPerCell = 0, futureReach = 80f, futureDrop = 24f,
    };

    /// <summary>The tuned defaults (the builder calls it so a rebuilt scene never keeps stale values).</summary>
    public void ApplyDefaults()
    {
        chRocks = DefaultRocks();
        headingOffset = -63f; lift = 0f; calm = 0.45f;
        parallax = 0.15f; parallaxMax = 0.24f; parallaxReturn = 22f; parallaxVertical = 0.1f; parallaxVerticalMax = 0.07f;
        boats = true; boatSpeed = 1f; blocks = true;
        skyLife = true; jets = 3; jetGap = new Vector2(3f, 14f); geese = 2; geeseGap = new Vector2(12f, 40f);
        gulls = 2; gullGap = new Vector2(6f, 22f); cloudShadows = 0.5f; beacons = true; skylineLights = 0.6f;
        duskRange = new Vector2(0f, 1f); duskSeconds = 150f; duskEase = 0.05f;
        veil = 0f; hazeMax = 0.05f; fogEaseSeconds = 1.5f;
    }

    // ------------------------------------------------------------------ lifecycle

    void Awake()
    {
        LevelWorlds315.Register(this);
        if (pathGen == null) pathGen = FindFirstObjectByType<DynamicPathGenerator>();
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
        if (neon == null) neon = FindFirstObjectByType<NeonLevelsController>();
        if (background == null) background = FindFirstObjectByType<PathBackgroundGenerator>();
        if (director == null) director = FindFirstObjectByType<LookTransitionDirector>();
        Shader.SetGlobalVector(DayId, new Vector4(duskRange.x, calm, boats ? 1f : 0f, 0f));
        Shader.SetGlobalVector(SlabId, Vector4.zero);
        PushCity();
        InitBoats();
        PushBoats();
        ResetLife();
        PushLife();
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (background != null) originalRocks = PixelCheckpointController.RockLayout.From(background);
        BlocksOn = blocks;
        // 2026-12-08: the world itself is built when its level comes (LevelWorlds315), not in the activation frame
    }

    void OnDisable()
    {
        if (background != null)
        {
            background.RockTopBuilt -= OnBlockBuilt;
            if (rocksCh && originalRocks != null && (neon == null || !neon.NeonRockLayout)) originalRocks.ApplyTo(background);
            if (blocksSwapped) background.wallPrefabs = sceneWallPrefabs;
            if (sceneMaxStack > 0) background.wallMaxStack = sceneMaxStack;
        }
        rocksCh = blocksSwapped = false;
        sceneMaxStack = -1;
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        OnScreen = false;
    }

    void OnDestroy()
    {
        LevelWorlds315.Unregister(this);
        if (backdropMesh != null) Destroy(backdropMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
        foreach (Mesh m in madeMeshes) if (m != null) Destroy(m);
        if (blockRoot != null) Destroy(blockRoot);
    }

    // ------------------------------------------------------------------ lazy world (LevelWorlds315, 2026-12-08)

    int worldStep;
    public bool WorldBuilt => worldStep >= 2;
    public bool WorldIsFor(AtmosphereLook l) =>
        l != null && look != null && (l == look || (!string.IsNullOrEmpty(look.sourceScene) && l.sourceScene == look.sourceScene));
    public void BuildWorldStep()
    {
        switch (worldStep++)
        {
            case 0: BuildBackdrop(); break;
            case 1: if (blocks) BuildBlocks(); break;
        }
    }
    void BuildWorldNow() { while (!WorldBuilt) BuildWorldStep(); }

    void LateUpdate()
    {
        Vector4 lk = Shader.GetGlobalVector(LookId);
        OnScreen = Mathf.Abs(lk.x - Design) < 0.5f || Mathf.Abs(lk.y - Design) < 0.5f;
        bool zone = neon != null && neon.ZoneLevel == Design;
        bool here = OnScreen || zone;
        if (!WorldBuilt) { if (!here) return; BuildWorldNow(); }

        UpdateRocks(zone);
        UpdateFog(OnScreen);
        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        if (here && !wasHere) { enterTime = Time.time; dusk = -1f; runnerYSet = false; lastRunSet = false; slide = slideShown = slideV = slideVShown = 0f; ResetLife(); }
        wasHere = here;
        if (!here) return;
        UpdateDusk();
        UpdateSlide(Time.deltaTime);
        UpdatePanorama();
        UpdateLife(Time.deltaTime);
        UpdateAir();
        UpdateBoats(Time.deltaTime);
        PushBoats();
    }

    // ------------------------------------------------------------------ globals

    void PushCity()
    {
        if (city == null) { Shader.SetGlobalVector(CityMapId, Vector4.zero); return; }
        float pxPerScreenHeight = city.width / Ring;
        Shader.SetGlobalTexture(CityId, city);
        Shader.SetGlobalVector(CityMapId, new Vector4(1f, city.height / pxPerScreenHeight, 1f / city.width, 1f / city.height));
    }

    void UpdatePanorama()
    {
        if (cam == null) return;
        float yaw = cam.transform.eulerAngles.y + headingOffset;
        float pan = Mathf.Repeat(yaw / 360f, 1f);
        panNow = pan;
        Shader.SetGlobalVector(PanoId, new Vector4(pan, lift + slideVShown, slideShown, 0f));
        Transform ct = cam.transform;
        Vector3 l = -ct.right * 0.75f + Vector3.up * 0.8f - ct.forward * 0.45f;
        Shader.SetGlobalVector(LightId, l.normalized);
    }

    /// <summary>
    /// Travel parallax: the far city slides a little the same way the track scrolls as the runner runs left or right on
    /// screen, so the backdrop is never dead still between camera turns. Stiffer toward parallaxMax, settles back to centre
    /// over parallaxReturn seconds, eased so it never jerks; a restart / teleport (a big jump) adds nothing.
    /// </summary>
    void UpdateSlide(float dt)
    {
        if (cam == null) return;
        Vector3 run = Shader.GetGlobalVector(RunId);
        if (!lastRunSet) { lastRun = run; lastRunSet = true; }
        Vector3 d = run - lastRun;
        lastRun = run;
        if (d.sqrMagnitude > 400f || dt <= 0f) d = Vector3.zero;
        float screenH = cam.orthographic ? 2f * Mathf.Max(cam.orthographicSize, 1f) : 60f;
        // the runner moving screen-right = the track scrolling left; the city follows the track, only less
        float push = Vector3.Dot(d, cam.transform.right) / screenH * parallax;
        float max = Mathf.Max(parallaxMax, 0.01f);
        if (push * slide > 0f) push *= Mathf.Clamp01(1f - (slide / max) * (slide / max));
        slide = Mathf.Clamp(slide + push, -max, max);
        slide *= Mathf.Exp(-dt / Mathf.Max(parallaxReturn, 0.5f));
        slideShown = Mathf.Lerp(slideShown, slide, 1f - Mathf.Exp(-dt * 3f));
        // climbs and drops: the runner going up the screen = the track scrolling down; the city sinks with it, only less
        float rise = Vector3.Dot(d, cam.transform.up) / screenH * parallaxVertical;
        float maxV = Mathf.Max(parallaxVerticalMax, 0.005f);
        if (rise * slideV > 0f) rise *= Mathf.Clamp01(1f - (slideV / maxV) * (slideV / maxV));
        slideV = Mathf.Clamp(slideV + rise, -maxV, maxV);
        slideV *= Mathf.Exp(-dt / Mathf.Max(parallaxReturn, 0.5f));
        slideVShown = Mathf.Lerp(slideVShown, slideV, 1f - Mathf.Exp(-dt * 3f));
    }

    void UpdateAir()
    {
        Vector4 run = Shader.GetGlobalVector(RunId);
        float y = run.y;
        if (!runnerYSet) { runnerY = y; runnerYSet = true; }
        runnerY = Mathf.Lerp(runnerY, y, 1f - Mathf.Exp(-Time.deltaTime * 1.5f));
        Color hz = Color.Lerp(new Color(0.69f, 0.83f, 0.77f), new Color(0.93f, 0.75f, 0.63f), dusk).linear;
        Shader.SetGlobalVector(AirId, new Vector4(hz.r, hz.g, hz.b, runnerY));
    }

    // ------------------------------------------------------------------ sky life

    // Slots 0-3 jets, 4-5 geese, 6-7 gulls. Each is sent in where the camera looks at that moment (jets and geese from
    // just off a screen edge, gulls inside the view over water) and then belongs to the ring, so it pans with the city.
    const int LifeSlots = 8;
    const float Horizon = 1.6f / 2.3f;           // = kChHorizon
    const float TanLo = -1.6f, TanSpan = 2.3f;   // = kChT0, kChT1 - kChT0
    struct Flyer { public bool on; public float wait, age, life, x, y, vx, vy, size, emitEnd, trail, radius, seed, count; }
    readonly Flyer[] flyers = new Flyer[LifeSlots];
    readonly Vector4[] lifeA = new Vector4[LifeSlots];
    readonly Vector4[] lifeB = new Vector4[LifeSlots];
    readonly Vector4[] lifeC = new Vector4[LifeSlots];
    readonly System.Random rng = new System.Random();   // its own, so the game's seeded Random is never disturbed

    float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    static int KindOf(int i) => i < 4 ? 1 : i < 6 ? 2 : 3;

    void ResetLife()
    {
        for (int i = 0; i < LifeSlots; i++)
        {
            int k = KindOf(i);
            float wait = k == 1 ? Rnd(0f, 3f) + i * 5f : k == 2 ? Rnd(6f, 16f) + (i - 4) * 25f : Rnd(1f, 5f) + (i - 6) * 9f;
            flyers[i] = new Flyer { wait = wait };
            lifeB[i] = Vector4.zero;
        }
    }

    void UpdateLife(float dt)
    {
        float half = (cam != null ? cam.aspect : 0.5f) * 0.5f;          // half the screen's width, in screen heights
        float centre = Mathf.Repeat(panNow * Ring + slideShown, Ring);   // the ring point at the screen's centre
        for (int i = 0; i < LifeSlots; i++)
        {
            int kind = KindOf(i);
            bool allowed = skyLife && (kind == 1 ? i < jets : kind == 2 ? i - 4 < geese : i - 6 < gulls);
            Flyer f = flyers[i];
            if (!allowed) f.on = false;
            else if (!f.on) { f.wait -= dt; if (f.wait <= 0f) f = Spawn(kind, centre, half); }
            if (f.on)
            {
                f.age += dt;
                f.x = Mathf.Repeat(f.x + f.vx * dt, Ring);
                f.y += f.vy * dt;
                if (f.age >= f.life)
                {
                    f.on = false;
                    Vector2 gap = kind == 1 ? jetGap : kind == 2 ? geeseGap : gullGap;
                    f.wait = Rnd(gap.x, Mathf.Max(gap.x, gap.y));
                }
            }
            flyers[i] = f;
            if (!f.on) { lifeB[i] = Vector4.zero; continue; }
            float fade = kind == 1 ? 1f - Mathf.Clamp01((f.age - f.emitEnd) / 3f)
                                   : Mathf.Clamp01(f.age / 2.5f) * Mathf.Clamp01((f.life - f.age) / 3f);
            lifeA[i] = new Vector4(f.x, f.y, f.vx, f.vy);
            lifeB[i] = new Vector4(f.age, f.emitEnd, f.size, kind);
            lifeC[i] = new Vector4(kind == 3 ? f.radius : f.trail, fade, f.seed, f.count);
        }
        PushLife();
    }

    void PushLife()
    {
        Shader.SetGlobalVectorArray(LifeId, lifeA);
        Shader.SetGlobalVectorArray(LifeBId, lifeB);
        Shader.SetGlobalVectorArray(LifeCId, lifeC);
        Shader.SetGlobalVector(FxId, new Vector4(cloudShadows, beacons ? 1f : 0f, skylineLights, 0f));
    }

    Flyer Spawn(int kind, float centre, float half)
    {
        Flyer f = new Flyer { on = true, seed = Rnd(0f, 100f) };
        float dir = rng.NextDouble() < 0.5 ? -1f : 1f;
        if (kind == 1)
        {
            // a far airliner: low on the sky = far and small and slow, higher = a little nearer
            float k = Rnd(0f, 1f);
            float speed = Mathf.Lerp(0.008f, 0.014f, k) * Rnd(0.85f, 1.15f);
            f.size = Mathf.Lerp(0.0065f, 0.0115f, k);
            f.y = Horizon + Mathf.Lerp(0.05f, 0.25f, k) + Rnd(-0.015f, 0.015f);
            f.trail = rng.NextDouble() < 0.3 ? Rnd(4f, 9f) : Rnd(16f, 30f);   // dry air: a short trail; often a long one
            float cross = (2f * half + 0.12f) / speed;
            float slope = Rnd(-0.07f, 0.07f);                                   // a gentle climb or descent
            float endY = f.y + slope * speed * cross;
            if (endY < Horizon + 0.035f || endY > Horizon + 0.28f) slope = -slope;
            f.vx = dir * speed;
            f.vy = slope * speed;
            f.x = Mathf.Repeat(centre - dir * (half + 0.04f), Ring);
            f.age = f.trail;                     // its trail already laid out behind it, off screen
            f.emitEnd = f.age + cross;
            f.life = f.emitEnd + f.trail + 0.5f;
        }
        else if (kind == 2)
        {
            // a V of geese
            float speed = Rnd(0.012f, 0.018f);
            f.size = Rnd(0.0075f, 0.011f);
            f.count = rng.Next(5, 12);
            f.y = Horizon + Rnd(0.07f, 0.21f);
            f.vx = dir * speed;
            f.vy = speed * Rnd(-0.04f, 0.04f);
            float tail = (Mathf.Floor(f.count * 0.5f) + 1f) * 0.9f * f.size;
            f.x = Mathf.Repeat(centre - dir * (half + 0.02f), Ring);
            f.life = (2f * half + 0.06f + tail) / speed;
        }
        else
        {
            // gulls, over water if some is in view (what the panorama shows behind them)
            f.size = Rnd(0.0062f, 0.0085f);
            f.radius = Rnd(0.012f, 0.022f);
            f.count = rng.Next(3, 6);
            f.vx = Rnd(-0.0015f, 0.0015f);
            f.life = Rnd(26f, 45f);
            float bx = centre, by = Horizon - 0.03f;
            for (int tries = 0; tries < 12; tries++)
            {
                bx = centre + Rnd(-0.85f, 0.85f) * half;
                by = Horizon + Rnd(-0.07f, 0.015f);
                if (OverWater(bx, by)) break;
            }
            f.x = Mathf.Repeat(bx, Ring);
            f.y = by;
        }
        return f;
    }

    /// <summary>Is the panorama's ground behind ring point (x screen heights, Y) river or lake? (ChCityPlan's map)</summary>
    static bool OverWater(float ringX, float y)
    {
        float tan = TanLo + y * TanSpan;
        if (tan > -0.01f) return false;
        float dist = ChCityPlan.CamHeight / -tan;
        float th = ringX / Ring * 2f * Mathf.PI;
        Vector2 g = new Vector2(Mathf.Sin(th), Mathf.Cos(th)) * dist;
        return ChCityPlan.InLake(g) || ChCityPlan.RiverDistance(g) < ChCityPlan.RiverHalfWidth * 1.5f;
    }

    // ------------------------------------------------------------------ dusk

    float Progress()
    {
        if (pathGen == null) return -1f;
        if (profile == null && director != null && director.checkpoints != null && look != null)
            foreach (CheckpointProfile p in director.checkpoints.checkpoints)
                if (p != null && p.look == look) { profile = p; break; }
        if (profile == null) return -1f;
        int L = Mathf.Max(3, pathGen.legsBetweenPortals);
        int start = pathGen.NominalCheckpointLeg(profile.index - 1);
        float k = (pathGen.Score - start) / (float)L;
        return k < -0.1f ? -1f : Mathf.Clamp01(k);
    }

    void UpdateDusk()
    {
        float k = Progress();
        if (k < 0f) k = Mathf.Clamp01((Time.time - enterTime) / Mathf.Max(1f, duskSeconds));
        float target = Mathf.Lerp(duskRange.x, duskRange.y, k);
        // ease while playing; snap on a jump (a restart or a level start - the restart fade hides it)
        dusk = dusk < 0f || Mathf.Abs(target - dusk) > 0.25f ? target : Mathf.MoveTowards(dusk, target, Time.deltaTime * duskEase);
        Shader.SetGlobalVector(DayId, new Vector4(dusk, calm, boats ? 1f : 0f, 0f));
    }

    /// <summary>Test hook: force the time of day (0 afternoon .. 1 sunset); negative = by the level's progress again.</summary>
    public void ForceDusk(float d)
    {
        if (d < 0f) { dusk = -1f; return; }
        duskRange = new Vector2(d, d);
        dusk = d;
        Shader.SetGlobalVector(DayId, new Vector4(dusk, calm, boats ? 1f : 0f, 0f));
    }

    // ------------------------------------------------------------------ boats on the river (and sailboats on the lake)

    struct Boat { public int arm; public float s, speed, length; public int type; public float seed; public Vector2 pos, dir; }
    readonly Boat[] fleet = new Boat[12];
    readonly Vector4[] boatA = new Vector4[12];
    readonly Vector4[] boatB = new Vector4[12];

    void InitBoats()
    {
        // arm, type (0 tour boat, 1 water taxi, 2 barge, 3 sailboat), length (m), speed (m/s, signed: + = away from the forks)
        int[] arm = { 0, 0, 0, 0, 1, 1, 1, 2, 2, 2, -1, -1 };
        int[] type = { 0, 1, 0, 2, 1, 0, 2, 0, 1, 2, 3, 3 };
        float[] len = { 32f, 20f, 30f, 60f, 20f, 30f, 56f, 32f, 20f, 60f, 12f, 14f };
        float[] spd = { 2.6f, -3.6f, -2.4f, 1.5f, 3.4f, -2.5f, -1.4f, 2.4f, -3.4f, 1.6f, 1.8f, -1.6f };
        float[] at = { 0.18f, 0.42f, 0.66f, 0.85f, 0.12f, 0.33f, 0.55f, 0.15f, 0.36f, 0.6f, 0f, 0f };
        for (int i = 0; i < fleet.Length; i++)
        {
            var b = new Boat { arm = arm[i], type = type[i], length = len[i], speed = spd[i], seed = i * 1.37f };
            if (b.arm >= 0) b.s = at[i] * ChCityPlan.ArmLength(b.arm);
            else
            {
                b.pos = new Vector2(ChCityPlan.ShoreX + 300f + i * 260f, i == 10 ? -380f : 520f);
                b.dir = new Vector2(i == 10 ? 0.35f : -0.2f, i == 10 ? 0.94f : -0.98f).normalized;
            }
            fleet[i] = b;
        }
        UpdateBoats(0f);
    }

    void UpdateBoats(float dt)
    {
        for (int i = 0; i < fleet.Length; i++)
        {
            Boat b = fleet[i];
            float v = b.speed * boatSpeed;
            if (b.arm >= 0)
            {
                float L = ChCityPlan.ArmLength(b.arm);
                b.s = Mathf.Repeat(b.s + v * dt, L);   // wraps at the forks (straight under the viewpoint, never seen)
                Vector2 c = ChCityPlan.AlongArm(b.arm, b.s, out Vector2 d);
                Vector2 fw = v >= 0f ? d : -d;
                Vector2 right = new Vector2(fw.y, -fw.x);
                b.pos = c + right * 13f;               // keep to the right of the channel
                b.dir = fw;
            }
            else
            {
                b.pos += b.dir * Mathf.Abs(v) * dt;
                float shore = ChCityPlan.ShoreAt(b.pos.y);
                if (b.pos.y > 1800f || b.pos.y < -1800f || b.pos.x < shore + 120f) b.dir = -b.dir;   // tack back
            }
            fleet[i] = b;
            boatA[i] = new Vector4(b.pos.x, b.pos.y, b.dir.x, b.dir.y);
            boatB[i] = new Vector4(b.length, b.type, b.seed, boats ? 1f : 0f);
        }
    }

    void PushBoats()
    {
        Shader.SetGlobalVectorArray(BoatId, boatA);
        Shader.SetGlobalVectorArray(BoatBId, boatB);
    }

    // ------------------------------------------------------------------ rocks (city blocks) + fog

    void UpdateRocks(bool zone)
    {
        if (!blocks || background == null || originalRocks == null || zone == rocksCh) return;
        rocksCh = zone;
        background.RockTopBuilt -= OnBlockBuilt;
        if (zone)
        {
            background.RockTopBuilt += OnBlockBuilt;
            chRocks.ApplyTo(background);
            if (blockTemplates != null) { sceneWallPrefabs = background.wallPrefabs; background.wallPrefabs = blockTemplates; blocksSwapped = true; }
            sceneMaxStack = background.wallMaxStack;
            background.wallMaxStack = 1;   // one piece: its feet are rooted far below by the shader (ChProp)
        }
        else
        {
            if (neon == null || !neon.NeonRockLayout) originalRocks.ApplyTo(background);
            if (blocksSwapped) { background.wallPrefabs = sceneWallPrefabs; blocksSwapped = false; }
            if (sceneMaxStack > 0) { background.wallMaxStack = sceneMaxStack; sceneMaxStack = -1; }
        }
        background.RebuildOutOfSight();
    }

    /// <summary>The shader pulls a block's feet far down: grow its culling bounds with it, so a block whose roof is off
    /// screen still draws.</summary>
    void OnBlockBuilt(Transform holder, bool wall)
    {
        if (holder == null || holder.childCount == 0) return;
        foreach (MeshRenderer r in holder.GetComponentsInChildren<MeshRenderer>())
        {
            var f = r.GetComponent<MeshFilter>();
            if (f == null || f.sharedMesh == null) continue;
            Bounds lb = f.sharedMesh.bounds;
            float sy = Mathf.Max(0.01f, r.transform.lossyScale.y);
            lb.Encapsulate(new Vector3(lb.center.x, lb.min.y - 320f / sy, lb.center.z));
            r.localBounds = lb;
        }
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
            chasm.veil = Mathf.Lerp(on ? entryVeil : sceneVeil, veil, k);
            chasm.hazeMax = Mathf.Lerp(on ? entryHaze : sceneHaze, hazeMax, k);
        }
    }

    // ------------------------------------------------------------------ backdrop

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("ChicagoBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 2f);
        backdropMesh = new Mesh { name = "ChicagoQuad" };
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

    // ------------------------------------------------------------------ the city blocks below the track (templates)

    static Color C(string hex, float a = 0f) => ChKit.Hex(hex, a);

    void BuildBlocks()
    {
        if (background == null || propMaterial == null) return;
        blockRoot = new GameObject("ChicagoBlockTemplates");
        blockRoot.SetActive(false);
        blockRoot.transform.SetParent(transform, false);
        var rng = new System.Random(31);
        var list = new List<GameObject>();
        string[] bricks = { "C8704A", "A65A40", "E0907A", "E6D2AE", "D2A26E", "8A4E3A" };
        for (int k = 0; k < 5; k++)
        {
            var kit = new ChKit();
            Brick(kit, rng, bricks[k % bricks.Length], bricks[(k + 3) % bricks.Length], k);
            list.Add(Template(kit, "ChBrick" + k));
            list.Add(list[list.Count - 1]);                           // walk-ups twice as often
        }
        for (int k = 0; k < 2; k++)
        {
            var kit = new ChKit();
            Park(kit, rng, k);
            list.Add(Template(kit, "ChPark" + k));
        }
        {
            var kit = new ChKit();
            GlassTower(kit, rng);
            list.Add(Template(kit, "ChGlass"));
            kit = new ChKit();
            DecoTower(kit, rng);
            list.Add(Template(kit, "ChDeco"));
        }
        blockTemplates = list.ToArray();
    }

    GameObject Template(ChKit kit, string name)
    {
        kit.RootBelow(0f);
        Mesh m = kit.Build(name);
        madeMeshes.Add(m);
        var go = new GameObject(name);
        go.transform.SetParent(blockRoot.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = propMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    /// <summary>A rooftop water tank on steel legs (template units: about 1 = the block's width).</summary>
    public static void WaterTank(ChKit kit, Vector3 at, float r, float seed)
    {
        Color steel = C("4A4E58"), wood = C("9A7250"), roof = C("5C4A42");
        float legH = r * 0.9f, tankH = r * 1.3f;
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
            Vector3 p = at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r * 0.75f;
            float s = r * 0.08f;
            kit.Box(p - new Vector3(s, 0f, s), p + new Vector3(s, legH, s), steel, 0f, steel, 0f, seed);
        }
        kit.Box(at + new Vector3(-r * 0.85f, legH - r * 0.08f, -r * 0.85f), at + new Vector3(r * 0.85f, legH, r * 0.85f), steel, 0f, steel, 0f, seed);
        kit.Cylinder(at + Vector3.up * legH, r, tankH, 10, wood, 11f, seed, -1f, wood, -1f);
        kit.Cone(at + Vector3.up * (legH + tankH), r * 1.06f, r * 0.55f, 10, roof, 0f, seed);
    }

    static void Brick(ChKit kit, System.Random rng, string wall, string wall2, int k)
    {
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Color roof = C(k % 2 == 0 ? "8C8478" : "6E6C70");
        float h1 = F(0.55f, 0.95f), h2 = F(0.35f, 0.7f);
        // two buildings sharing the block: a taller one and a lower neighbour
        kit.Box(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.08f, h1, 0.5f), C(wall), 1f, roof, 4f, k * 3.1f);
        kit.Box(new Vector3(0.08f, 0f, -0.5f), new Vector3(0.5f, h2, 0.5f), C(wall2), 1f, roof, 4f, k * 3.1f + 1.3f);
        // rooftop: a water tank (Chicago!), a stair bulkhead, AC units
        WaterTank(kit, new Vector3(F(-0.35f, -0.15f), h1, F(-0.25f, 0.25f)), F(0.07f, 0.09f), k);
        kit.Box(new Vector3(-0.1f, h1, 0.22f), new Vector3(0.0f, h1 + 0.06f, 0.36f), C("B8AA98"), 1f, roof, 4f, k);
        for (int i = 0; i < 3; i++)
        {
            float x = F(0.15f, 0.42f), z = F(-0.4f, 0.4f);
            kit.Box(new Vector3(x - 0.035f, h2, z - 0.025f), new Vector3(x + 0.035f, h2 + 0.03f, z + 0.025f), C("C8C8C4"), 0f, C("DADAD4"), 0f, k + i);
        }
        if (k % 2 == 1) WaterTank(kit, new Vector3(0.3f, h2, F(-0.3f, 0.3f)), 0.065f, k + 7f);
    }

    static readonly string[] Leaves = { "E8843C", "F0A838", "F2C850", "C8582E", "D9703A", "8EA04A" };

    static void Park(ChKit kit, System.Random rng, int k)
    {
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        float h = 0.22f;
        kit.Box(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, h, 0.5f), C("B8A890"), 3f, C("7CA85A"), 12f, k);
        // a path across, then trees
        kit.Face(new Vector3(-0.5f, h + 0.002f, -0.04f), Vector3.right, Vector3.forward, 1f, 0.08f, C("DCCCAE"), 0f, k);
        int n = 7 + k * 2;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = new Vector3(F(-0.4f, 0.4f), h, F(-0.4f, 0.4f));
            if (Mathf.Abs(p.z) < 0.09f) p.z += 0.18f * Mathf.Sign(p.z + 0.001f);
            float r = F(0.08f, 0.12f);
            kit.Box(p - new Vector3(0.012f, 0f, 0.012f), p + new Vector3(0.012f, r * 1.1f, 0.012f), C("5A4236"), 0f, C("5A4236"), 0f, i);
            kit.Blob(p + Vector3.up * (r * 1.6f), r, 0.85f, C(Leaves[rng.Next(Leaves.Length)]), 6f, i, 0f, rng);
        }
    }

    static void GlassTower(ChKit kit, System.Random rng)
    {
        Color glass = C("2E4A6A"), roof = C("6A707A");
        kit.Box(new Vector3(-0.35f, 0f, -0.35f), new Vector3(0.35f, 1.9f, 0.35f), glass, 2f, roof, 4f, 2f);
        kit.Box(new Vector3(-0.25f, 1.9f, -0.25f), new Vector3(0.25f, 2.2f, 0.25f), C("3E6C80"), 2f, roof, 4f, 3f);
        kit.Box(new Vector3(-0.1f, 2.2f, -0.1f), new Vector3(0.1f, 2.28f, 0.1f), C("8A8E96"), 0f, roof, 4f, 4f);
    }

    static void DecoTower(ChKit kit, System.Random rng)
    {
        Color stone = C("E2D4B6"), roof = C("9A8E7C");
        kit.Box(new Vector3(-0.4f, 0f, -0.4f), new Vector3(0.4f, 1.1f, 0.4f), stone, 3f, roof, 4f, 5f);
        kit.Box(new Vector3(-0.3f, 1.1f, -0.3f), new Vector3(0.3f, 1.5f, 0.3f), stone, 3f, roof, 4f, 6f);
        kit.Box(new Vector3(-0.2f, 1.5f, -0.2f), new Vector3(0.2f, 1.75f, 0.2f), stone, 3f, roof, 4f, 7f);
        kit.Pyramid(new Vector3(0f, 1.75f, 0f), 0.2f, 0.2f, 0.22f, C("5E8C7A"), 0f, 8f);
    }
}
