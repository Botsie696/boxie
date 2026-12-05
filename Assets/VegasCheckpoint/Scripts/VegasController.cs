using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Las Vegas Grand Prix" (MainScene prop camera 3.15, design 19 of the Neon levels - Tools > Neon Levels > Las Vegas >
/// Build + wire 3.15): a LIVE F1 night race on the Strip, as a comic-book panel. NeonLevelsController writes the look id,
/// the guide colour and swaps the runner. On top:
///   Panorama  VgBackdrop on a far-plane quad: the BAKED 360 degree Strip (VegasBaker -> VgCity.png + VgLights.png). The
///             camera's heading turns the ring, and the whole view also ORBITS slowly as the level goes on (a TV helicopter
///             circling the circuit), so every part of Vegas comes round: the Strip straight and the fountains, the Eiffel
///             tower, the Sphere, the pit straight and the grandstands, the STRAT, the Luxor, the mountains.
///   The race  20 cars in 10 liveries race the circuit for real: they line up on the grid, the five red lights come on one
///             by one and go out, they launch, brake hard into the corners and fly down the straights, bunch up, slipstream
///             and pass. Drawn live on the track in the panorama (_VgCar). Sparks and red rain lights at night.
///   Sphere    the Sphere's LED skin is a giant EYE that always looks at the runner (wherever it is on screen); it blinks,
///             darts, dilates, and with every long blink its iris changes: a blue eye, the Earth, a racing tyre, a roulette
///             wheel, a checkered flag, a neon cat's eye, a fire
///   Show      fireworks over the skyline (rockets rise, burst into peonies, chrysanthemums, gold willows, rings,
///             crossettes; a salvo at lights out), the Bellagio fountain show, searchlights and the Luxor's sky beam at night,
///             airliners from the airport, the TV helicopter over the race leader, a blimp
///   Time      _VgDay.x: Vegas daylight -> golden hour -> neon night through the level (dayCurve over the level's progress)
///   Blocks    casino blocks below the track (rooted, sinking into the panorama), dimmed with their lights on at night
/// Purely visual: never touches gameplay or the camera. Everything it changes is put back on disable.
/// </summary>
[DefaultExecutionOrder(1054)]   // after NeonLevelsController (1030) and the other level controllers
public class VegasController : MonoBehaviour
{
    public const int Design = 19;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material propMaterial;
    [Tooltip("The baked panorama (VegasBaker): rgb day colour, alpha 1 solid / 0.5 water / 0 sky.")]
    public Texture2D city;
    [Tooltip("The baked night lights: rgb emission (halved), alpha what moves there.")]
    public Texture2D lights;
    [Tooltip("The level's look (to find its profile for the progress).")]
    public AtmosphereLook look;

    [Header("Panorama")]
    [Tooltip("Added to the camera's heading (degrees): which bearing of the city faces the camera's forward.")]
    public float headingOffset = 205f;
    [Tooltip("Degrees the view orbits round the circuit over the whole level (a TV helicopter circling) - more angles of Vegas.")]
    public float orbitDegrees = 140f;
    public float lift = 0f;
    [Range(0f, 1f)] public float calm = 0.42f;
    [Tooltip("How far the city slides sideways as the runner moves left / right on screen (share of the track's own motion).")]
    [Range(0f, 0.5f)] public float parallax = 0.18f;
    public float parallaxMax = 0.26f;
    public float parallaxReturn = 20f;
    [Tooltip("The same for the runner going UP / DOWN the screen (climbs and drops): the city rises / sinks a little with the track.")]
    [Range(0f, 0.5f)] public float parallaxVertical = 0.1f;
    public float parallaxVerticalMax = 0.07f;

    [Header("The race")]
    public bool race = true;
    [Range(2, 20)] public int cars = 20;
    [Tooltip("Speed multiplier (1 = real F1 pace: ~340 km/h on the Strip, ~80 in the hairpins).")]
    public float raceSpeed = 1f;
    [Tooltip("Seconds on the grid before the first red light.")]
    public float gridWait = 2f;

    [Header("The show")]
    [Range(0, 8)] public int fireworks = 8;
    [Tooltip("Seconds between fireworks by day / at night (min, max).")]
    public Vector2 fireworkGapDay = new Vector2(5f, 11f);
    public Vector2 fireworkGapNight = new Vector2(1.2f, 3.6f);
    public bool fountains = true;
    public bool searchlights = true;
    [Range(0, 3)] public int planes = 3;
    public bool helicopter = true;
    public bool blimp = true;

    [Header("Time of day (0 daylight .. 0.45 golden hour .. 0.82 blue hour .. 1 neon night) over the level's progress")]
    public AnimationCurve dayCurve = DefaultDay();
    [Tooltip("Seconds for the whole curve when the level's progress is unknown.")]
    public float daySeconds = 160f;
    public float dayEase = 0.04f;

    [Header("Casino blocks below the track")]
    public bool blocks = true;
    public static bool BlocksOn { get; private set; }
    public PixelCheckpointController.RockLayout vgRocks = DefaultRocks();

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
    static readonly int EyeScreenId = Shader.PropertyToID("_NlEye");
    static readonly int DayId = Shader.PropertyToID("_VgDay");
    static readonly int PanoId = Shader.PropertyToID("_VgPano");
    static readonly int AirId = Shader.PropertyToID("_VgAir");
    static readonly int LightId = Shader.PropertyToID("_VgLight");
    static readonly int SlabId = Shader.PropertyToID("_VgSlab");
    static readonly int CityMapId = Shader.PropertyToID("_VgCityMap");
    static readonly int CityId = Shader.PropertyToID("_VgCity");
    static readonly int LightsId = Shader.PropertyToID("_VgLights");
    static readonly int CarId = Shader.PropertyToID("_VgCar");
    static readonly int CarBId = Shader.PropertyToID("_VgCarB");
    static readonly int RaceId = Shader.PropertyToID("_VgRace");
    static readonly int GantryId = Shader.PropertyToID("_VgGantry");
    static readonly int EyeId = Shader.PropertyToID("_VgEye");
    static readonly int EyeBId = Shader.PropertyToID("_VgEyeB");
    static readonly int FwId = Shader.PropertyToID("_VgFw");
    static readonly int FwBId = Shader.PropertyToID("_VgFwB");
    static readonly int JetId = Shader.PropertyToID("_VgJet");
    static readonly int FountainId = Shader.PropertyToID("_VgFountain");
    static readonly int LifeId = Shader.PropertyToID("_VgLife");
    static readonly int LifeBId = Shader.PropertyToID("_VgLifeB");
    static readonly int FxId = Shader.PropertyToID("_VgFx");
    static readonly int BeamId = Shader.PropertyToID("_VgBeam");

    const float Ring = 2f * Mathf.PI / 2.3f;
    const float Horizon = 1.6f / 2.3f;

    public bool OnScreen { get; private set; }
    public float TimeOfDay => day;

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    ChasmFog chasm;
    PixelCheckpointController.RockLayout originalRocks;
    GameObject[] sceneWallPrefabs, blockTemplates;
    GameObject blockRoot;
    bool rocksVg, blocksSwapped, fogCaptured, wasHere;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    float day = -1f, enterTime, runnerY, forcedDay = -1f;
    bool runnerYSet;
    Vector3 lastRun;
    bool lastRunSet;
    float slideV, slideVShown, slide, slideShown, panNow, orbitShown = -1f;
    int sceneMaxStack = -1;
    CheckpointProfile profile;
    readonly List<Mesh> madeMeshes = new List<Mesh>();
    readonly System.Random rng = new System.Random();   // its own: the game's seeded Random is never disturbed
    float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    /// <summary>Evening all through (the user's blue-hour reference, 2026-12-04: "keep daylight as evening themed ... so city
    /// lights shine"): the level opens in early blue hour with the lights already on and deepens into the neon night.</summary>
    public static AnimationCurve DefaultDay() => new AnimationCurve(new Keyframe(0f, 0.82f), new Keyframe(0.6f, 0.9f), new Keyframe(1f, 1f));

    public static PixelCheckpointController.RockLayout DefaultRocks() => new PixelCheckpointController.RockLayout
    {
        wallChance = 0.4f, wallsPerCell = 1, wallWidth = new Vector2(8f, 13f), wallTopRange = new Vector2(-52f, -32f),
        wallClearance = 36f, floatingChance = 0f, floatingPerCell = 0, floatingWidth = new Vector2(4f, 8f),
        floatingHeightRange = new Vector2(-20f, -9f), floatingClearance = 12f, debrisPerCell = 0, futureReach = 80f, futureDrop = 24f,
    };

    /// <summary>The tuned defaults (the builder calls it so a rebuilt scene never keeps stale values).</summary>
    public void ApplyDefaults()
    {
        vgRocks = DefaultRocks();
        headingOffset = 205f; orbitDegrees = 140f; lift = 0f; calm = 0.42f;
        parallax = 0.18f; parallaxMax = 0.26f; parallaxReturn = 20f; parallaxVertical = 0.1f; parallaxVerticalMax = 0.07f;
        race = true; cars = 20; raceSpeed = 1f; gridWait = 2f;
        fireworks = 8; fireworkGapDay = new Vector2(5f, 11f); fireworkGapNight = new Vector2(1.2f, 3.6f);
        fountains = true; searchlights = true; planes = 3; helicopter = true; blimp = true;
        dayCurve = DefaultDay(); daySeconds = 160f; dayEase = 0.04f;
        blocks = true; veil = 0f; hazeMax = 0.05f; fogEaseSeconds = 1.5f;
    }

    // ------------------------------------------------------------------ lifecycle

    void Awake()
    {
        if (pathGen == null) pathGen = FindFirstObjectByType<DynamicPathGenerator>();
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
        if (neon == null) neon = FindFirstObjectByType<NeonLevelsController>();
        if (background == null) background = FindFirstObjectByType<PathBackgroundGenerator>();
        if (director == null) director = FindFirstObjectByType<LookTransitionDirector>();
        Shader.SetGlobalVector(DayId, new Vector4(0f, calm, race ? 1f : 0f, 0f));
        Shader.SetGlobalVector(SlabId, Vector4.zero);
        PushCity();
        BuildSpeedProfile();
        GridUp();
        InitJets();
        ResetShow();
        PushAll();
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (background != null) originalRocks = PixelCheckpointController.RockLayout.From(background);
        BlocksOn = blocks;
        BuildBackdrop();
        if (blocks) BuildBlocks();
    }

    void OnDisable()
    {
        if (background != null)
        {
            background.RockTopBuilt -= OnBlockBuilt;
            if (rocksVg && originalRocks != null && (neon == null || !neon.NeonRockLayout)) originalRocks.ApplyTo(background);
            if (blocksSwapped) background.wallPrefabs = sceneWallPrefabs;
            if (sceneMaxStack > 0) background.wallMaxStack = sceneMaxStack;
        }
        rocksVg = blocksSwapped = false;
        sceneMaxStack = -1;
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        OnScreen = false;
    }

    void OnDestroy()
    {
        if (backdropMesh != null) Destroy(backdropMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
        foreach (Mesh m in madeMeshes) if (m != null) Destroy(m);
        if (blockRoot != null) Destroy(blockRoot);
    }

    void LateUpdate()
    {
        Vector4 lk = Shader.GetGlobalVector(LookId);
        OnScreen = Mathf.Abs(lk.x - Design) < 0.5f || Mathf.Abs(lk.y - Design) < 0.5f;
        bool zone = neon != null && neon.ZoneLevel == Design;
        bool here = OnScreen || zone;

        UpdateRocks(zone);
        UpdateFog(OnScreen);
        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        if (here && !wasHere) { enterTime = Time.time; day = -1f; runnerYSet = false; lastRunSet = false; slide = slideShown = slideV = slideVShown = 0f; orbitShown = -1f; GridUp(); ResetShow(); }
        wasHere = here;
        if (!here) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        float p = Progress();
        UpdateDay(p);
        UpdateSlide(dt);
        UpdatePanorama(p);
        UpdateRace(dt);
        UpdateEye(dt);
        UpdateFireworks(dt);
        UpdateFountains(dt);
        UpdateLife(dt);
        UpdateAir();
        PushAll();
    }

    // ------------------------------------------------------------------ globals

    void PushCity()
    {
        if (city == null) { Shader.SetGlobalVector(CityMapId, Vector4.zero); return; }
        float pxPerScreenHeight = city.width / Ring;
        Shader.SetGlobalTexture(CityId, city);
        if (lights != null) Shader.SetGlobalTexture(LightsId, lights);
        Shader.SetGlobalVector(CityMapId, new Vector4(lights != null ? 1f : 0f, city.height / pxPerScreenHeight, 1f / city.width, 1f / city.height));
    }

    void PushAll()
    {
        Shader.SetGlobalVectorArray(CarId, carA);
        Shader.SetGlobalVectorArray(CarBId, carB);
        Shader.SetGlobalVector(RaceId, raceV);
        Shader.SetGlobalVector(GantryId, gantryV);
        Shader.SetGlobalVector(EyeId, eyeA);
        Shader.SetGlobalVector(EyeBId, eyeB);
        Shader.SetGlobalVectorArray(FwId, fwA);
        Shader.SetGlobalVectorArray(FwBId, fwB);
        Shader.SetGlobalVectorArray(JetId, jets);
        Shader.SetGlobalVector(FountainId, fountainV);
        Shader.SetGlobalVectorArray(LifeId, lifeA);
        Shader.SetGlobalVectorArray(LifeBId, lifeB);
        Shader.SetGlobalVector(FxId, new Vector4(searchlights ? 1f : 0f, fountains ? 1f : 0f, 0f, 0f));
        Shader.SetGlobalVector(BeamId, beamV);
    }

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

    void UpdateDay(float p)
    {
        float k = p >= 0f ? p : Mathf.Clamp01((Time.time - enterTime) / Mathf.Max(1f, daySeconds));
        float target = forcedDay >= 0f ? forcedDay : Mathf.Clamp01(dayCurve.Evaluate(k));
        day = day < 0f || Mathf.Abs(target - day) > 0.25f ? target : Mathf.MoveTowards(day, target, Time.deltaTime * dayEase);
        Shader.SetGlobalVector(DayId, new Vector4(day, calm, race ? 1f : 0f, flash));
    }

    /// <summary>Test hook: force the time of day (0 daylight .. 1 neon night); negative = by the level's progress again.</summary>
    public void ForceTime(float t)
    {
        forcedDay = t;
        if (t >= 0f) day = t;
    }

    void UpdatePanorama(float p)
    {
        if (cam == null) return;
        // the level's progress counts whole legs: eased, so the orbit glides instead of stepping a few degrees at every leg
        float target = (p >= 0f ? p : Mathf.Clamp01((Time.time - enterTime) / Mathf.Max(1f, daySeconds))) * orbitDegrees;
        orbitShown = orbitShown < 0f || Mathf.Abs(target - orbitShown) > 30f ? target : Mathf.Lerp(orbitShown, target, 1f - Mathf.Exp(-Time.deltaTime * 0.7f));
        float orbit = orbitShown;
        float yaw = cam.transform.eulerAngles.y + headingOffset + orbit;
        float pan = Mathf.Repeat(yaw / 360f, 1f);
        panNow = pan;
        Shader.SetGlobalVector(PanoId, new Vector4(pan, lift + slideVShown, slideShown, 0f));
        Transform ct = cam.transform;
        Vector3 l = -ct.right * 0.75f + Vector3.up * 0.8f - ct.forward * 0.45f;
        Shader.SetGlobalVector(LightId, l.normalized);
    }

    void UpdateSlide(float dt)
    {
        if (cam == null) return;
        Vector3 run = Shader.GetGlobalVector(RunId);
        if (!lastRunSet) { lastRun = run; lastRunSet = true; }
        Vector3 d = run - lastRun;
        lastRun = run;
        if (d.sqrMagnitude > 400f || dt <= 0f) d = Vector3.zero;
        float screenH = cam.orthographic ? 2f * Mathf.Max(cam.orthographicSize, 1f) : 60f;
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
        if (!runnerYSet) { runnerY = run.y; runnerYSet = true; }
        runnerY = Mathf.Lerp(runnerY, run.y, 1f - Mathf.Exp(-Time.deltaTime * 1.5f));
        float g = Mathf.Clamp01(Mathf.InverseLerp(0.1f, 0.42f, day)) * (1f - Mathf.Clamp01(Mathf.InverseLerp(0.55f, 0.8f, day)));
        float n = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.85f, day));   // = VgNight
        Color hz = Color.Lerp(Color.Lerp(new Color(0.89f, 0.84f, 0.77f), new Color(0.98f, 0.71f, 0.56f), g), new Color(0.24f, 0.26f, 0.53f), n).linear;
        Shader.SetGlobalVector(AirId, new Vector4(hz.r, hz.g, hz.b, runnerY));
    }

    /// <summary>A world point (the city's map, metres) -> where it sits on screen right now: x screen heights from the
    /// screen's centre, y viewport height.</summary>
    Vector2 ScreenOf(Vector3 world)
    {
        Vector2 r = VgCityPlan.RingOf(world);
        float dx = r.x * Ring - (panNow * Ring + slideShown);
        dx -= Ring * Mathf.Round(dx / Ring);
        return new Vector2(dx, r.y - lift - slideVShown);
    }

    float RingX(Vector3 world) => VgCityPlan.RingOf(world).x * Ring;

    // ------------------------------------------------------------------ the race

    const int MaxCars = 20;
    struct Car { public float s, v, lane, laneT, pace; public int team; public bool brake; }
    readonly Car[] grid = new Car[MaxCars];
    readonly Vector4[] carA = new Vector4[MaxCars];
    readonly Vector4[] carB = new Vector4[MaxCars];
    readonly int[] order = new int[MaxCars];
    float[] vMax;          // the fastest a car takes each 5 m of the circuit (cornering grip, braking ahead)
    float trackLen, startS;
    Vector4 raceV, gantryV;
    enum Phase { Grid, Lights, Racing }
    Phase phase;
    float phaseT, holdT, flash;
    int leader;

    const float GripLateral = 38f;    // m/s^2 in the corners (about 4 g)
    const float Brake = 42f;          // m/s^2 (about 4.3 g)
    const float VTop = 95f;           // m/s (~340 km/h on the Strip)

    void BuildSpeedProfile()
    {
        trackLen = VgCityPlan.TrackLength;
        startS = VgCityPlan.StartS;
        int n = Mathf.CeilToInt(trackLen / 5f);
        vMax = new float[n];
        for (int i = 0; i < n; i++)
        {
            float k = Mathf.Abs(VgCityPlan.CurvatureAt(i * 5f));
            vMax[i] = Mathf.Clamp(Mathf.Sqrt(GripLateral / Mathf.Max(k, 1e-5f)), 20f, VTop);
        }
        // braking: no point may be faster than a car can slow down from to make the next corner
        for (int pass = 0; pass < 2; pass++)
            for (int i = n - 1; i >= 0; i--)
            {
                float next = vMax[(i + 1) % n];
                vMax[i] = Mathf.Min(vMax[i], Mathf.Sqrt(next * next + 2f * Brake * 5f));
            }
        // the gantry: where the start lights hang
        Vector2 gp = VgCityPlan.AtS(startS, out _);
        Vector3 g = new Vector3(gp.x, VgCityPlan.GantryHeight, gp.y);
        Vector2 gr = VgCityPlan.RingOf(g);
        float dist = gp.magnitude;
        gantryV = new Vector4(gr.x * Ring, gr.y, 1f / Mathf.Max(dist, 1f) / 2.3f, 0f);   // z = screen heights per metre there
    }

    float VAt(float s)
    {
        int n = vMax.Length;
        float f = Mathf.Repeat(s, trackLen) / 5f;
        int i = (int)f;
        return Mathf.Lerp(vMax[i % n], vMax[(i + 1) % n], f - i);
    }

    /// <summary>The cars line up on the grid behind the start line, staggered, pole on the left.</summary>
    void GridUp()
    {
        if (vMax == null) BuildSpeedProfile();
        for (int k = 0; k < MaxCars; k++)
        {
            grid[k] = new Car
            {
                s = startS - 6f - k * 8f, v = 0f, lane = k % 2 == 0 ? 3.6f : -3.6f, team = k / 2,
                pace = 1f - k * 0.0018f - Rnd(0f, 0.012f),
            };
            grid[k].laneT = grid[k].lane;
        }
        phase = Phase.Grid;
        phaseT = 0f;
        holdT = Rnd(0.6f, 2.2f);
        flash = 0f;
        WriteCars();
    }

    void UpdateRace(float dt)
    {
        phaseT += dt;
        float lightsOn = 0f;
        flash = Mathf.MoveTowards(flash, 0f, dt * 1.2f);
        if (phase == Phase.Grid)
        {
            if (phaseT >= gridWait) { phase = Phase.Lights; phaseT = 0f; }
        }
        else if (phase == Phase.Lights)
        {
            lightsOn = Mathf.Min(5f, Mathf.Floor(phaseT) + 1f);
            if (phaseT >= 5f + holdT)
            {
                phase = Phase.Racing; phaseT = 0f; lightsOn = 0f; flash = 1f;
                StartSalvo();
                eyeStyleNext = 2;       // the Sphere shows the checkered flag at lights out
                blinkT = 0f;
            }
        }
        raceV = new Vector4(lightsOn, phase == Phase.Racing ? 1f : 0f, flash, phase == Phase.Lights || phase == Phase.Grid ? 1f : 0f);
        if (phase == Phase.Racing && race) SimulateCars(dt * raceSpeed);
        WriteCars();
    }

    void SimulateCars(float dt)
    {
        int n = Mathf.Clamp(cars, 2, MaxCars);
        for (int i = 0; i < n; i++) order[i] = i;
        for (int i = 1; i < n; i++)                           // race order, furthest round first (no allocations)
        {
            int k = order[i], j = i - 1;
            while (j >= 0 && grid[order[j]].s < grid[k].s) { order[j + 1] = order[j]; j--; }
            order[j + 1] = k;
        }
        leader = order[0];
        for (int r = 0; r < n; r++)
        {
            int i = order[r];
            Car c = grid[i];
            float look = c.v * c.v / (2f * Brake) * 0.35f;
            float target = Mathf.Min(VAt(c.s), VAt(c.s + look)) * c.pace;
            bool straight = VAt(c.s) > 80f && VAt(c.s + 120f) > 80f;
            // the car ahead in the same lane (on track: ahead in distance, close)
            float gap = 1e9f; int ahead = -1;
            for (int j = 0; j < n; j++)
            {
                if (j == i) continue;
                float d = grid[j].s - c.s;
                if (d <= 0f || d > 70f) continue;
                if (Mathf.Abs(grid[j].lane - c.lane) > 3.2f) continue;
                if (d < gap) { gap = d; ahead = j; }
            }
            if (ahead >= 0)
            {
                Car a = grid[ahead];
                if (gap < 40f && straight && c.pace >= a.pace * 0.995f && c.v > a.v - 2f)
                {
                    c.laneT = a.lane >= 0f ? -3.8f : 3.8f;          // pull out of the slipstream and go round
                    target *= 1.03f;                                 // the tow
                }
                else if (gap < 16f) target = Mathf.Min(target, a.v);   // stuck behind in the corners
            }
            else if (!straight) c.laneT = Mathf.MoveTowards(c.laneT, 0f, dt * 2f);   // the racing line through the corners
            float acc = c.v < target ? (14f * (1f - c.v / 110f) + 3f) : -Brake;
            c.brake = acc < 0f && c.v - target > 4f;
            c.v = acc > 0f ? Mathf.Min(target, c.v + acc * dt) : Mathf.Max(target, c.v + acc * dt);
            c.s += c.v * dt;
            if (ahead >= 0 && Mathf.Abs(grid[ahead].lane - c.lane) < 2.6f) c.s = Mathf.Min(c.s, grid[ahead].s - 13f);   // never through it
            c.lane = Mathf.MoveTowards(c.lane, Mathf.Clamp(c.laneT, -4.5f, 4.5f), dt * 4.5f);
            grid[i] = c;
        }
    }

    void WriteCars()
    {
        int n = Mathf.Clamp(cars, 2, MaxCars);
        for (int i = 0; i < MaxCars; i++)
        {
            if (i >= n || !race) { carB[i] = Vector4.zero; continue; }
            Car c = grid[i];
            Vector2 p = VgCityPlan.AtS(c.s, out Vector2 d);
            Vector2 nl = new Vector2(-d.y, d.x);
            p += nl * c.lane;
            carA[i] = new Vector4(p.x, p.y, d.x, d.y);
            carB[i] = new Vector4(c.team, c.v, c.brake ? 1f : 0f, 1f);
        }
    }

    // ------------------------------------------------------------------ the Sphere's eye

    Vector4 eyeA, eyeB;
    Vector3 gaze;            // where the eye looks now (unit, the city's frame)
    float blinkT = 4f, lid = 1f, pupil = 0.5f, pupilT = 0.5f, styleT = 14f, dartT;
    int eyeStyle, eyeStyleNext = -1;
    Vector2 dart;
    static readonly int[] StyleCycle = { 0, 3, 1, 5, 2, 4, 6 };
    int styleIdx;

    void UpdateEye(float dt)
    {
        Vector3 C = VgCityPlan.SphereCentre;
        Vector3 viewer = new Vector3(0f, VgCityPlan.CamHeight, 0f);
        Vector3 f = (viewer - C).normalized;
        // the runner and the Sphere on screen (screen heights from the centre)
        Vector2 sp = ScreenOf(C);
        Vector4 e = Shader.GetGlobalVector(EyeScreenId);
        float aspect = cam != null ? cam.aspect : 0.5f;
        Vector2 rp = new Vector2((e.x - 0.5f) * aspect, e.y);
        Vector2 off = rp - sp;
        // a quick dart now and then (the eye checks round, then comes back to the runner)
        dartT -= dt;
        if (dartT <= 0f) { dartT = Rnd(2.5f, 6f); dart = rng.NextDouble() < 0.35 ? new Vector2(Rnd(-0.25f, 0.25f), Rnd(-0.1f, 0.12f)) : Vector2.zero; }
        if (dartT < 1.2f) dart = Vector2.zero;
        off += dart;
        off = Vector2.ClampMagnitude(off, 0.9f);
        float th = Mathf.Atan2(C.x, C.z);
        Vector3 right = new Vector3(Mathf.Cos(th), 0f, -Mathf.Sin(th));
        Vector3 want = (f + right * off.x * 1.15f + Vector3.up * off.y * 1.15f).normalized;
        if (gaze == Vector3.zero) gaze = want;
        gaze = Vector3.Slerp(gaze, want, 1f - Mathf.Exp(-dt * 9f)).normalized;
        // blinking: quick, sometimes double; a long blink swaps the iris
        blinkT -= dt;
        styleT -= dt;
        if (styleT <= 0f && eyeStyleNext < 0) { styleIdx = (styleIdx + 1) % StyleCycle.Length; eyeStyleNext = StyleCycle[styleIdx]; blinkT = 0f; styleT = Rnd(11f, 16f); }
        float closeFor = eyeStyleNext >= 0 ? 0.35f : 0.1f;
        if (blinkT <= 0f)
        {
            float k = -blinkT;
            float close = 0.1f, open = 0.16f;
            lid = k < close ? 1f - k / close : k < close + closeFor ? 0f : Mathf.Clamp01((k - close - closeFor) / open);
            if (k > close && eyeStyleNext >= 0) { eyeStyle = eyeStyleNext; eyeStyleNext = -1; }
            if (k > close + closeFor + open) { lid = 1f; blinkT = rng.NextDouble() < 0.2 ? 0.25f : Rnd(2.6f, 6.5f); }
        }
        // the pupil breathes, opens wide in the dark
        if (rng.NextDouble() < dt * 0.4) pupilT = Rnd(0.35f, 0.75f);
        pupil = Mathf.Lerp(pupil, pupilT + 0.2f * Mathf.InverseLerp(0.5f, 1f, day), 1f - Mathf.Exp(-dt * 2f));
        eyeA = new Vector4(gaze.x, gaze.y, gaze.z, lid);
        eyeB = new Vector4(eyeStyle, pupil, 1f, 0f);
    }

    // ------------------------------------------------------------------ fireworks

    const int FwSlots = 8;
    struct Firework { public bool on; public float wait, age, rise, life, x, y, size, hue, seed; public int type; }
    readonly Firework[] fws = new Firework[FwSlots];
    readonly Vector4[] fwA = new Vector4[FwSlots];
    readonly Vector4[] fwB = new Vector4[FwSlots];

    void ResetShow()
    {
        for (int i = 0; i < FwSlots; i++) { fws[i] = new Firework { wait = Rnd(1f, 6f) + i * 1.5f }; fwB[i] = Vector4.zero; fwA[i] = Vector4.zero; }
        ResetLife();
        eyeStyle = 0; eyeStyleNext = -1; styleIdx = 0; styleT = Rnd(9f, 13f); blinkT = 3f; lid = 1f; gaze = Vector3.zero;
        showT = Rnd(0f, 6f);
    }

    void StartSalvo()
    {
        float half = (cam != null ? cam.aspect : 0.5f) * 0.5f;
        float centre = Mathf.Repeat(panNow * Ring + slideShown, Ring);
        for (int i = 0; i < Mathf.Min(fireworks, FwSlots); i++) fws[i] = SpawnFirework(centre, half, Rnd(0f, 1.2f) + i * 0.15f);
    }

    Firework SpawnFirework(float centre, float half, float delay = 0f)
    {
        float k = Rnd(0f, 1f);                                   // 0 far and small and low .. 1 nearer, bigger, higher
        var fw = new Firework
        {
            on = true, age = -delay, type = rng.Next(0, 6), hue = Rnd(0f, 1f), seed = Rnd(0f, 100f),
            size = Mathf.Lerp(0.022f, 0.075f, k * k),
            rise = Rnd(1f, 1.7f),
        };
        fw.y = Horizon + Mathf.Lerp(0.05f, 0.27f, k) + Rnd(-0.02f, 0.02f);
        fw.x = Mathf.Repeat(centre + Rnd(-0.85f, 0.85f) * half, Ring);
        fw.life = fw.rise + (fw.type == 2 ? 4.2f : 3.2f);
        return fw;
    }

    void UpdateFireworks(float dt)
    {
        float half = (cam != null ? cam.aspect : 0.5f) * 0.5f;
        float centre = Mathf.Repeat(panNow * Ring + slideShown, Ring);
        float night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.9f, day));
        for (int i = 0; i < FwSlots; i++)
        {
            Firework fw = fws[i];
            bool allowed = i < fireworks;
            if (!allowed) fw.on = false;
            else if (!fw.on)
            {
                fw.wait -= dt;
                if (fw.wait <= 0f) fw = SpawnFirework(centre, half);
            }
            if (fw.on)
            {
                fw.age += dt;
                if (fw.age >= fw.life)
                {
                    fw.on = false;
                    Vector2 gap = Vector2.Lerp(fireworkGapDay, fireworkGapNight, night);
                    fw.wait = Rnd(gap.x, Mathf.Max(gap.x, gap.y)) * (i < 3 ? 1f : 1.6f);
                }
            }
            fws[i] = fw;
            if (!fw.on || fw.age < 0f) { fwB[i] = Vector4.zero; continue; }
            fwA[i] = new Vector4(fw.x, fw.y, fw.age, fw.type);
            fwB[i] = new Vector4(fw.hue, fw.size, fw.seed, fw.rise);
        }
    }

    // ------------------------------------------------------------------ the Bellagio fountains

    const int Jets = 24;
    readonly Vector4[] jets = new Vector4[Jets];
    Vector4 fountainV;
    float showT;

    /// <summary>The jets stand in an arc along the lake's Strip side: each one's ring point, base height on screen and how
    /// many screen heights a metre of water is there.</summary>
    void InitJets()
    {
        Vector2 lk = VgCityPlan.Lake, lh = VgCityPlan.LakeHalf;
        for (int j = 0; j < Jets; j++)
        {
            float a = Mathf.Lerp(-1.25f, 1.25f, j / (Jets - 1f));
            Vector2 g = lk + new Vector2(Mathf.Cos(a) * lh.x * 0.72f, Mathf.Sin(a) * lh.y * 0.72f);
            Vector2 r = VgCityPlan.RingOf(new Vector3(g.x, 1f, g.y));
            jets[j] = new Vector4(r.x * Ring, r.y, 1f / Mathf.Max(g.magnitude, 1f) / 2.3f, j / (Jets - 1f));
        }
    }

    void UpdateFountains(float dt)
    {
        // a show: ~22 s on (a pattern), ~10 s rest; patterns: 0 wave, 1 sway, 2 shooters, 3 all rise
        showT += dt;
        const float on = 22f, rest = 10f;
        float k = Mathf.Repeat(showT, on + rest);
        int pattern = Mathf.FloorToInt(showT / (on + rest)) % 4;
        float amt = k < on ? Mathf.Clamp01(k / 1.5f) * Mathf.Clamp01((on - k) / 2f) : 0f;
        fountainV = new Vector4(pattern, k, amt, fountains ? 1f : 0f);
    }

    // ------------------------------------------------------------------ sky life: airliners, the TV helicopter, a blimp

    const int LifeSlots = 6;
    struct Flyer { public bool on; public float wait, age, life, x, y, vx, vy, size, seed; public int kind; }
    readonly Flyer[] flyers = new Flyer[LifeSlots];
    readonly Vector4[] lifeA = new Vector4[LifeSlots];
    readonly Vector4[] lifeB = new Vector4[LifeSlots];
    Vector4 beamV;

    static int KindOf(int i) => i < 3 ? 1 : i < 5 ? 2 : 3;   // 1 airliner, 2 helicopter, 3 blimp

    void ResetLife()
    {
        for (int i = 0; i < LifeSlots; i++)
        {
            flyers[i] = new Flyer { wait = KindOf(i) == 1 ? Rnd(0f, 4f) + i * 6f : Rnd(0f, 3f) };
            lifeB[i] = Vector4.zero;
        }
        // the Luxor's beam: straight up from the pyramid's apex
        Vector2 lx = VgCityPlan.Luxor;
        Vector2 r = VgCityPlan.RingOf(new Vector3(lx.x, VgCityPlan.LuxorHeight, lx.y));
        beamV = new Vector4(r.x * Ring, r.y, 2.5f / Mathf.Max(lx.magnitude, 1f) / 2.3f * 30f, 0f);
    }

    void UpdateLife(float dt)
    {
        float half = (cam != null ? cam.aspect : 0.5f) * 0.5f;
        float centre = Mathf.Repeat(panNow * Ring + slideShown, Ring);
        for (int i = 0; i < LifeSlots; i++)
        {
            int kind = KindOf(i);
            bool allowed = kind == 1 ? i < planes : kind == 2 ? (i == 3 ? helicopter : helicopter) : blimp;
            Flyer f = flyers[i];
            if (!allowed) f.on = false;
            else if (!f.on) { f.wait -= dt; if (f.wait <= 0f) f = SpawnFlyer(i, kind, centre, half); }
            if (f.on)
            {
                f.age += dt;
                if (kind == 2 && i == 3 && race && phase == Phase.Racing)
                {
                    // the TV helicopter: hangs over the race leader, a little behind and above, swaying
                    Vector2 p = new Vector2(carA[leader].x, carA[leader].y) - new Vector2(carA[leader].z, carA[leader].w) * 60f;
                    Vector2 r = VgCityPlan.RingOf(new Vector3(p.x, 150f, p.y));
                    float tx = r.x * Ring, ty = Mathf.Max(r.y, Horizon + 0.02f);
                    float dx = tx - f.x; dx -= Ring * Mathf.Round(dx / Ring);
                    f.x = Mathf.Repeat(f.x + dx * (1f - Mathf.Exp(-dt * 0.6f)), Ring);
                    f.y += (ty - f.y) * (1f - Mathf.Exp(-dt * 0.6f));
                }
                else
                {
                    f.x = Mathf.Repeat(f.x + f.vx * dt, Ring);
                    f.y += f.vy * dt;
                }
                if (f.age >= f.life)
                {
                    f.on = false;
                    f.wait = kind == 1 ? Rnd(4f, 14f) : kind == 2 ? Rnd(3f, 9f) : Rnd(20f, 40f);
                }
            }
            flyers[i] = f;
            if (!f.on) { lifeB[i] = Vector4.zero; continue; }
            float fade = Mathf.Clamp01(f.age / 2f) * Mathf.Clamp01((f.life - f.age) / 2f);
            lifeA[i] = new Vector4(f.x, f.y, f.vx, f.vy);
            lifeB[i] = new Vector4(kind, f.size, fade, f.seed);
        }
    }

    Flyer SpawnFlyer(int i, int kind, float centre, float half)
    {
        Flyer f = new Flyer { on = true, kind = kind, seed = Rnd(0f, 100f) };
        float dir = rng.NextDouble() < 0.5 ? -1f : 1f;
        if (kind == 1)
        {
            // an airliner climbing out of (or letting down into) the airport, far off, with its lights
            float k = Rnd(0f, 1f);
            float speed = Mathf.Lerp(0.009f, 0.016f, k);
            f.size = Mathf.Lerp(0.008f, 0.014f, k);
            f.y = Horizon + Mathf.Lerp(0.03f, 0.2f, k);
            f.vx = dir * speed;
            f.vy = Rnd(-0.08f, 0.08f) * speed;
            f.x = Mathf.Repeat(centre - dir * (half + 0.04f), Ring);
            f.life = (2f * half + 0.1f) / speed;
        }
        else if (kind == 2)
        {
            f.size = Rnd(0.012f, 0.018f);
            f.y = Horizon + Rnd(0.02f, 0.1f);
            f.x = Mathf.Repeat(centre + Rnd(-0.7f, 0.7f) * half, Ring);
            f.vx = dir * Rnd(0.002f, 0.004f);
            f.life = Rnd(25f, 45f);
        }
        else
        {
            f.size = Rnd(0.045f, 0.06f);
            f.y = Horizon + Rnd(0.12f, 0.2f);
            f.vx = dir * Rnd(0.0018f, 0.0028f);
            f.x = Mathf.Repeat(centre - dir * (half + 0.06f), Ring);
            f.life = (2f * half + 0.2f) / Mathf.Abs(f.vx);
        }
        return f;
    }

    // ------------------------------------------------------------------ rocks (casino blocks) + fog

    void UpdateRocks(bool zone)
    {
        if (!blocks || background == null || originalRocks == null || zone == rocksVg) return;
        rocksVg = zone;
        background.RockTopBuilt -= OnBlockBuilt;
        if (zone)
        {
            background.RockTopBuilt += OnBlockBuilt;
            vgRocks.ApplyTo(background);
            if (blockTemplates != null) { sceneWallPrefabs = background.wallPrefabs; background.wallPrefabs = blockTemplates; blocksSwapped = true; }
            sceneMaxStack = background.wallMaxStack;
            background.wallMaxStack = 1;
        }
        else
        {
            if (neon == null || !neon.NeonRockLayout) originalRocks.ApplyTo(background);
            if (blocksSwapped) { background.wallPrefabs = sceneWallPrefabs; blocksSwapped = false; }
            if (sceneMaxStack > 0) { background.wallMaxStack = sceneMaxStack; sceneMaxStack = -1; }
        }
        background.RebuildOutOfSight();
    }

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
        var go = new GameObject("VegasBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 2f);
        backdropMesh = new Mesh { name = "VegasQuad" };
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

    // ------------------------------------------------------------------ the casino blocks below the track (templates)

    static Color C(string hex, float a = 0f) => ChKit.Hex(hex, a);

    void BuildBlocks()
    {
        if (background == null || propMaterial == null) return;
        blockRoot = new GameObject("VegasBlockTemplates");
        blockRoot.SetActive(false);
        blockRoot.transform.SetParent(transform, false);
        var r = new System.Random(77);
        var list = new List<GameObject>();
        string[] stucco = { "F2E6D2", "E8D6B8", "F4B8C8", "E2C8A8", "F0DCC8" };
        string[] glass = { "3E6C9A", "C8A060", "2E5A80", "9A7458", "4AA0B8" };
        for (int k = 0; k < 4; k++)
        {
            var kit = new ChKit();
            Casino(kit, r, stucco[k % stucco.Length], k);
            list.Add(Template(kit, "VgCasino" + k));
            list.Add(list[list.Count - 1]);
        }
        for (int k = 0; k < 3; k++)
        {
            var kit = new ChKit();
            Tower(kit, r, glass[k % glass.Length], k);
            list.Add(Template(kit, "VgTower" + k));
        }
        {
            var kit = new ChKit();
            PoolDeck(kit, r);
            list.Add(Template(kit, "VgPool"));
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
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = propMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    static void Palm(ChKit kit, Vector3 at, float h, float seed)
    {
        kit.Beam(at, at + new Vector3(0.02f, h, 0f), 0.025f, C("8A6A4A"), 0f, seed);
        Vector3 top = at + new Vector3(0.02f, h, 0f);
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.PI / 3f + seed;
            Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            Vector3 tip = top + d * h * 0.45f + Vector3.down * h * 0.14f;
            Vector3 side = Vector3.Cross(d, Vector3.up) * h * 0.09f;
            kit.TriOut(top, tip, top + d * h * 0.2f + side + Vector3.up * h * 0.04f, top + Vector3.down, C(k % 2 == 0 ? "4E9A4A" : "3E8442"), 6f, seed);
            kit.TriOut(top, tip, top + d * h * 0.2f - side + Vector3.up * h * 0.04f, top + Vector3.down, C("5AA850"), 6f, seed);
        }
    }

    static void Casino(ChKit kit, System.Random r, string wall, int k)
    {
        float F(float a, float b) => a + (float)r.NextDouble() * (b - a);
        float h = F(0.35f, 0.6f);
        kit.Box(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, h, 0.5f), C(wall), 1f, C("B8B0A4"), 4f, k * 3.1f);
        // a neon marquee pylon and a screen
        kit.Box(new Vector3(0.3f, h, -0.05f), new Vector3(0.34f, h + 0.5f, 0.05f), C("3A3A44"), 0f, C("3A3A44"), 0f, k);
        kit.Box(new Vector3(0.22f, h + 0.28f, -0.02f), new Vector3(0.42f, h + 0.5f, 0.02f), C("FF4C8C", F(0f, 1f)), 20f, C("FF4C8C", F(0f, 1f)), 20f, k);
        kit.Face(new Vector3(-0.3f, h * 0.4f, -0.501f), Vector3.right, Vector3.up, 0.4f, h * 0.35f, C("3ACCFF"), 17f, k);
        for (int i = 0; i < 3; i++) Palm(kit, new Vector3(F(-0.4f, 0.1f), h, F(-0.4f, 0.4f)), F(0.16f, 0.24f), i + k);
    }

    static void Tower(ChKit kit, System.Random r, string glass, int k)
    {
        kit.Box(new Vector3(-0.45f, 0f, -0.45f), new Vector3(0.45f, 0.4f, 0.45f), C("F2E6D2"), 1f, C("B8B0A4"), 4f, k);
        kit.Box(new Vector3(-0.3f, 0.4f, -0.14f), new Vector3(0.3f, 1.9f + k * 0.2f, 0.14f), C(glass), 2f, C("6A6A72"), 4f, k + 1f);
        kit.Box(new Vector3(-0.2f, 1.9f + k * 0.2f, -0.1f), new Vector3(0.2f, 2.05f + k * 0.2f, 0.1f), C("FF4CA0", 0.85f - k * 0.2f), 20f, C("6A6A72"), 4f, k + 2f);
    }

    static void PoolDeck(ChKit kit, System.Random r)
    {
        kit.Box(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0.25f, 0.5f), C("E8D6B8"), 1f, C("D8C8B0"), 4f, 9f);
        kit.Face(new Vector3(-0.3f, 0.252f, -0.2f), Vector3.right, Vector3.forward, 0.6f, 0.4f, C("3ACCE8", 1f), 5f, 9f);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            Palm(kit, new Vector3(Mathf.Cos(a) * 0.42f, 0.25f, Mathf.Sin(a) * 0.38f), 0.2f + 0.04f * (i % 2), i);
        }
    }
}
