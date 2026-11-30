using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Level 17 of MainScene prop camera 3.12 - "Tsukiyo" (moonlit night), design 9 of the Neon level system
/// (NeonLevelsController.looks[8] holds its look; NeonLevelsController writes the look id, the guide colour and swaps the
/// runner, and leaves the rocks to this level). On top of that:
///   Backdrop  TsukiyoBackdrop on its own far-plane quad: the reference painting with its moon redrawn where the runner
///             is - the moon drifts after the runner and does not pan with the valley, so it follows you
///   Rocks     the background generator lays low, wide karst mesas BELOW the track (checkpoint 5's layout - far from the
///             legs, never between them, sinking into the valley mist) and every top is dressed as a hometown: pagodas,
///             machiya, torii, stone lanterns, lantern strings, black pines, red maples swaying in the wind
///   Villagers cut-outs of the reference's characters (TsukiyoCard): they turn to face the runner as it passes and the
///             boy's pointing arm follows it; the spirits float
///   Air       fireflies and a few maple leaves drifting BEHIND the path, a soft gust now and then, more valley mist
/// Purely visual: never touches gameplay or the camera. Everything it changes is put back on disable.
/// </summary>
[DefaultExecutionOrder(1045)]   // after NeonLevelsController (1030) and FinaleController (1040)
public class TsukiyoController : MonoBehaviour
{
    public const int Design = 9;

    [System.Serializable]
    public class Villager
    {
        public string name;
        public Material material;
        [Tooltip("Height in world units.")]
        public float height = 3.8f;
        [Tooltip("Texture aspect (w / h).")]
        public float aspect = 0.55f;
        [Tooltip("Painted pointing up-left: the arm follows the runner (the material's _Arm).")]
        public bool points;
        [Tooltip("Turns (mirrors) to face the runner.")]
        public bool turns = true;
        [Tooltip("Float up and down (world units) - the spirits.")]
        public float bob;
        [HideInInspector] public Mesh mesh;
    }

    [Header("Materials")]
    public Material backdropMaterial;
    public Material propMaterial;
    public Material leafMaterial;
    public Material fireflyMaterial;
    public Material mistMaterial;
    public Material petalMaterial;
    public Material lanternMaterial;

    [Tooltip("The 3D village on karst cliffs below the track (pagodas, houses, villagers). Off: the valley is the painting alone and the air carries the life.")]
    public bool village = false;
    /// <summary>NeonLevelsController leaves the rocks on for this level only while the village is on.</summary>
    public static bool VillageOn { get; private set; }
    public Texture2D kanji;

    [Header("Villagers (0 boy, 1 girls, 2 yellow spirit, 3 ghost)")]
    public Villager[] villagers;
    [Range(0f, 1f)] public float villagerChance = 0.6f;

    [Header("Rocks while in the level: low, wide karst below the track (checkpoint 5's layout)")]
    public PixelCheckpointController.RockLayout tyRocks = new PixelCheckpointController.RockLayout
    {
        wallChance = 0.85f, wallsPerCell = 2, wallWidth = new Vector2(12f, 22f), wallTopRange = new Vector2(-16f, -6f),
        wallClearance = 18f, floatingChance = 0f, floatingPerCell = 0, floatingWidth = new Vector2(4f, 8f),
        floatingHeightRange = new Vector2(-20f, -9f), floatingClearance = 12f, debrisPerCell = 0, futureReach = 80f, futureDrop = 24f,
    };
    public bool ownCliffs = true;
    [Tooltip("Props sink this far into the rock (world units) so they never hover.")]
    public float sink = 0.25f;

    [Header("Valley mist while in the level")]
    [Range(0f, 0.9f)] public float veil = 0f;
    [Range(0f, 1f)] public float hazeMax = 0.1f;
    public float fogEaseSeconds = 1.5f;

    [Header("Moon")]
    [Tooltip("How far the moon drifts after the runner (screen widths per screen width of runner offset).")]
    public float moonFollow = 0.3f;
    public float moonEase = 1.6f;
    [Range(0f, 2f)] public float moonHalo = 1f;
    public float panEase = 0.9f;

    [Header("Panorama (the painting slides as a mirrored panorama, in depth layers)")]
    [Tooltip("Share of a painting width the land slides per 180 degrees the camera turns (1 = a whole painting).")]
    public float turnSlide = 1f;
    [Tooltip("Picture px the land slides per world unit the camera travels sideways.")]
    public float travelSlide = 1.6f;
    [Tooltip("Sky / mist slide speed relative to the land (depth).")]
    public float skyRate = 0.3f, mistRate = 0.6f;
    [Tooltip("Picture px the land rises / sinks per world unit the camera climbs / drops (eases back).")]
    public float climbSlide = 1.2f;
    public float fogDrift = 0.025f;

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CubeRailRunner runner;
    public CameraParentRotator rig;
    public NeonLevelsController neon;
    public PathBackgroundGenerator background;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int MoonId = Shader.PropertyToID("_TyMoon");
    static readonly int PanId = Shader.PropertyToID("_TyPan");
    static readonly int LightId = Shader.PropertyToID("_TyLightDir");
    static readonly int KanjiId = Shader.PropertyToID("_TyKanji");
    static readonly int CardId = Shader.PropertyToID("_Card");
    static readonly int ArmId = Shader.PropertyToID("_Arm");
    static readonly int MapId = Shader.PropertyToID("_TyMap");
    static readonly int PicId = Shader.PropertyToID("_TyPic");
    static readonly int SceneTexId = Shader.PropertyToID("_TySceneTex");
    static readonly int SkyTexId = Shader.PropertyToID("_TySkyTex");
    static readonly int MoonTexId = Shader.PropertyToID("_TyMoonTex");
    static readonly int Map2Id = Shader.PropertyToID("_TyMap2");
    static readonly int MoonPxId = Shader.PropertyToID("_TyMoonPx");
    static readonly int FadeId = Shader.PropertyToID("_TyFade");
    static readonly int GradeId = Shader.PropertyToID("_TyGrade");
    static readonly int MistId = Shader.PropertyToID("_TyMist");

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    ChasmFog chasm;
    PixelCheckpointController.RockLayout originalRocks;
    GameObject[] sceneWallPrefabs, cliffTemplates;
    GameObject cliffRoot;
    bool rocksTy, cliffsOn, fogCaptured;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    ParticleSystem fireflies, leaves, mists, petals, lanterns;
    bool airOn;

    Vector2 moonOff, moonVel;
    float pan, panVel, gust, gustTarget, nextGust;

    class Card
    {
        public Transform tr;
        public Renderer r;
        public Villager v;
        public MaterialPropertyBlock mpb;
        public float flip = 1f, flipTarget = 1f, arm, phase, restAngle;
    }
    readonly List<Card> cards = new List<Card>();

    readonly List<Mesh> madeMeshes = new List<Mesh>();
    Mesh[] pagodas, houses, pines, maples;
    Mesh torii, toro, lanternString;
    readonly Dictionary<string, List<Vector4>> cliffColumns = new Dictionary<string, List<Vector4>>();
    readonly List<Vector3> candidates = new List<Vector3>();
    readonly List<float> candRoom = new List<float>();   // flat top radius round each candidate (world units)
    readonly List<Vector3> placed = new List<Vector3>();

    /// <summary>The tuned defaults (the builder calls it so a rebuilt scene never keeps stale values).</summary>
    public void ApplyDefaults()
    {
        tyRocks = new PixelCheckpointController.RockLayout
        {
            wallChance = 0.85f, wallsPerCell = 2, wallWidth = new Vector2(12f, 22f), wallTopRange = new Vector2(-16f, -6f),
            wallClearance = 18f, floatingChance = 0f, floatingPerCell = 0, floatingWidth = new Vector2(4f, 8f),
            floatingHeightRange = new Vector2(-20f, -9f), floatingClearance = 12f, debrisPerCell = 0, futureReach = 80f, futureDrop = 24f,
        };
        veil = 0f; hazeMax = 0.1f; villagerChance = 0.6f; moonFollow = 0.3f; moonEase = 1.6f; moonHalo = 1f; panEase = 0.9f; sink = 0.25f;
        turnSlide = 1f; travelSlide = 1.6f; skyRate = 0.3f; mistRate = 0.6f; climbSlide = 1.2f; fogDrift = 0.025f;
        village = false;
    }

    public bool OnScreen { get; private set; }
    public bool InForce { get; private set; }
    public bool TyRockLayout => rocksTy;
    public int CardCount => cards.Count;

    // ------------------------------------------------------------------ lifecycle

    void Awake()
    {
        if (pathGen == null) pathGen = FindFirstObjectByType<DynamicPathGenerator>();
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
        if (neon == null) neon = FindFirstObjectByType<NeonLevelsController>();
        if (background == null) background = FindFirstObjectByType<PathBackgroundGenerator>();
        Shader.SetGlobalVector(MoonId, new Vector4(0f, 0f, 1f, 1f));
        Shader.SetGlobalVector(PanId, Vector4.zero);
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (background != null) originalRocks = PixelCheckpointController.RockLayout.From(background);
        if (kanji != null) Shader.SetGlobalTexture(KanjiId, kanji);
        VillageOn = village;
        BuildBackdrop();
        if (village)
        {
            BuildPropMeshes();
            BuildCliffs();
            BuildVillagerMeshes();
        }
        BuildAir();
    }

    void OnEnable()
    {
        if (kanji != null) Shader.SetGlobalTexture(KanjiId, kanji);
    }

    void OnDisable()
    {
        if (background != null)
        {
            background.RockTopBuilt -= DressRock;
            if (rocksTy && originalRocks != null) originalRocks.ApplyTo(background);
            if (cliffsOn) background.wallPrefabs = sceneWallPrefabs;
        }
        rocksTy = cliffsOn = false;
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        SetAir(false);
    }

    void OnDestroy()
    {
        if (backdropMesh != null) Destroy(backdropMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
        foreach (Mesh m in madeMeshes) if (m != null) Destroy(m);
        if (cliffRoot != null) Destroy(cliffRoot);
    }

    void LateUpdate()
    {
        Vector4 look = Shader.GetGlobalVector(LookId);
        bool onA = Mathf.Abs(look.x - Design) < 0.5f, onB = Mathf.Abs(look.y - Design) < 0.5f;
        OnScreen = onA || onB;
        InForce = onA && look.y < 0.5f;
        bool zone = neon != null && neon.ZoneLevel == Design;
        bool runnerHere = Mathf.Abs(look.z - Design) < 0.5f;

        UpdateRocks(zone);
        UpdateFog(OnScreen);
        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        SetAir(runnerHere);
        if (!OnScreen) return;
        UpdateMoonAndPan();
        UpdateMap();
        UpdateLight();
        UpdateCards();
    }

    // ------------------------------------------------------------------ moon, pan, light

    void UpdateMoonAndPan()
    {
        if (cam == null) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        float A = cam.aspect;
        Vector2 target = Vector2.zero;
        if (runner != null)
        {
            Vector3 vp = cam.WorldToViewportPoint(runner.transform.position);
            target.x = Mathf.Clamp((vp.x - 0.5f) * A * moonFollow, -0.14f, 0.14f);
            target.y = Mathf.Clamp((vp.y - 0.45f) * 0.06f, -0.03f, 0.03f);
        }
        target.x += Mathf.Sin(Time.time * 0.05f) * 0.012f;
        target.y += Mathf.Sin(Time.time * 0.031f + 1.1f) * 0.008f;
        moonOff = Vector2.SmoothDamp(moonOff, target, ref moonVel, moonEase, Mathf.Infinity, dt);

        float yaw = cam.transform.eulerAngles.y * Mathf.Deg2Rad;
        float panTarget = Mathf.Sin(yaw) * 0.85f + Mathf.Sin(Time.time * 0.06f) * 0.15f;
        pan = Mathf.SmoothDamp(pan, panTarget, ref panVel, panEase, Mathf.Infinity, dt);
        if (Time.time >= nextGust)
        {
            nextGust = Time.time + Random.Range(6f, 12f);
            gustTarget = Random.Range(0.4f, 1f);
        }
        gustTarget = Mathf.MoveTowards(gustTarget, 0f, dt * 0.25f);
        gust = Mathf.Lerp(gust, gustTarget, 1f - Mathf.Exp(-dt * 1.5f));
        Shader.SetGlobalVector(MoonId, new Vector4(moonOff.x, moonOff.y, 1f, moonHalo));
        Shader.SetGlobalVector(PanId, new Vector4(pan, Mathf.Sin(Time.time * 0.09f + 0.7f), Mathf.Sin(Time.time * 0.5f), gust));
    }

    // The painting's placement (the land / sky / mist windows) for the backdrop and for whatever dissolves into it.
    void UpdateMap()
    {
        if (backdropMaterial == null || cam == null) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        Vector4 place = backdropMaterial.GetVector("_Place"), pic = backdropMaterial.GetVector("_PicSize");
        Vector4 grade = backdropMaterial.GetVector("_Grade"), moonPx = backdropMaterial.GetVector("_MoonPx");
        float motion = grade.w;
        float W = pic.x;

        // the camera's turning (unwrapped) and sideways travel / climbing, integrated
        float yaw = cam.transform.eulerAngles.y;
        Vector3 cp = cam.transform.position;
        if (float.IsNaN(lastYaw)) { lastYaw = yaw; lastCam = cp; camYSlow = cp.y; }
        yawAcc += Mathf.DeltaAngle(lastYaw, yaw);
        lastYaw = yaw;
        Vector3 right = cam.transform.right; right.y = 0f;
        right = right.sqrMagnitude < 1e-4f ? Vector3.right : right.normalized;
        Vector3 d = cp - lastCam;
        if (d.sqrMagnitude < 400f) travelPx += Vector3.Dot(d, right) * travelSlide;   // (a restart teleports: ignore)
        else camYSlow = cp.y;
        lastCam = cp;
        camYSlow = Mathf.Lerp(camYSlow, cp.y, 1f - Mathf.Exp(-dt * 0.35f));
        float landTarget = yawAcc / 180f * W * turnSlide + travelPx + Mathf.Sin(Time.time * 0.06f) * 12f;
        landPan = Mathf.SmoothDamp(landPan, landTarget, ref landVel, panEase, Mathf.Infinity, dt);
        float climb = Mathf.Clamp(-(cp.y - camYSlow) * climbSlide, -40f, 40f);
        climbPan = Mathf.Lerp(climbPan, climb, 1f - Mathf.Exp(-dt * 2f));

        Vector4 p = Shader.GetGlobalVector(PanId);
        float visW = place.x / (1f + 0.012f * p.z * motion);
        float restFx = place.y * W, restTop = place.z;
        float top = restTop + climbPan + p.y * 5f * motion;
        fogClock += dt * fogDrift * (1f + gust);
        Shader.SetGlobalVector(MapId, new Vector4(restFx + landPan, top, visW, motion));
        Shader.SetGlobalVector(Map2Id, new Vector4(restFx + landPan * skyRate, restFx + landPan * mistRate, fogClock, 0f));
        Shader.SetGlobalVector(PicId, new Vector4(pic.x, pic.y, restFx, restTop));
        Shader.SetGlobalVector(MoonPxId, new Vector4(pic.z, pic.w, moonPx.x, moonPx.y));
        Shader.SetGlobalVector(FadeId, backdropMaterial.GetVector("_Fade"));
        Shader.SetGlobalVector(GradeId, grade);
        Shader.SetGlobalVector(MistId, backdropMaterial.GetColor("_MistColor").linear);
        if (!mapTex)
        {
            Shader.SetGlobalTexture(SceneTexId, backdropMaterial.GetTexture("_TexScene"));
            Shader.SetGlobalTexture(SkyTexId, backdropMaterial.GetTexture("_TexSky"));
            Shader.SetGlobalTexture(MoonTexId, backdropMaterial.GetTexture("_TexMoon"));
            mapTex = true;
        }
    }
    bool mapTex;
    float lastYaw = float.NaN, yawAcc, travelPx, camYSlow, landPan, landVel, climbPan, fogClock;
    Vector3 lastCam;

    void UpdateLight()
    {
        if (cam == null) return;
        Vector3 f = cam.transform.forward; f.y = 0f;
        f = f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized;
        Vector3 r = cam.transform.right; r.y = 0f;
        r = r.sqrMagnitude < 1e-4f ? Vector3.right : r.normalized;
        // the moon sits up-left in the sky behind the valley: faces toward the camera fall into shade, tops and rims catch it
        Vector3 l = (-r * 0.35f + Vector3.up * 0.9f + f * 0.55f).normalized;
        Shader.SetGlobalVector(LightId, new Vector4(l.x, l.y, l.z, 1f));
    }

    // ------------------------------------------------------------------ rocks + fog

    void UpdateRocks(bool zone)
    {
        if (!village) return;
        if (background == null || originalRocks == null || zone == rocksTy) return;
        rocksTy = zone;
        background.RockTopBuilt -= DressRock;
        if (zone)
        {
            background.RockTopBuilt += DressRock;
            tyRocks.ApplyTo(background);
            if (ownCliffs && cliffTemplates != null) { sceneWallPrefabs = background.wallPrefabs; background.wallPrefabs = cliffTemplates; cliffsOn = true; }
        }
        else
        {
            if (neon == null || !neon.NeonRockLayout) originalRocks.ApplyTo(background);
            if (cliffsOn) { background.wallPrefabs = sceneWallPrefabs; cliffsOn = false; }
        }
        background.RebuildOutOfSight();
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

    // ------------------------------------------------------------------ villagers

    void UpdateCards()
    {
        if (cam == null || runner == null) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        Vector3 rv = cam.WorldToViewportPoint(runner.transform.position);
        float A = cam.aspect;
        for (int i = cards.Count - 1; i >= 0; i--)
        {
            Card cd = cards[i];
            if (cd.tr == null || cd.r == null) { cards.RemoveAt(i); continue; }
            if (!cd.r.isVisible) continue;
            float h = cd.v.height * cd.tr.lossyScale.y;
            Vector3 vp = cam.WorldToViewportPoint(cd.tr.position + cam.transform.up * h * 0.62f);
            float dx = (rv.x - vp.x) * A, dy = rv.y - vp.y;
            if (cd.v.turns)
            {
                if (dx < -0.04f) cd.flipTarget = 1f;          // painted facing / pointing left
                else if (dx > 0.04f) cd.flipTarget = -1f;
            }
            cd.flip = Mathf.MoveTowards(cd.flip, cd.flipTarget, dt * 5f);
            float armTarget = 0f;
            if (cd.v.points)
            {
                float dxT = cd.flip >= 0f ? dx : -dx;          // the runner in the painting's own (unmirrored) space
                float want = Mathf.Atan2(dy, dxT);
                float delta = Mathf.DeltaAngle(cd.restAngle * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                armTarget = Mathf.Clamp(delta, -0.5f, 0.38f) + Mathf.Sin(Time.time * 1.7f + cd.phase) * 0.06f;
            }
            cd.arm = Mathf.Lerp(cd.arm, armTarget, 1f - Mathf.Exp(-dt * 3f));
            cd.mpb.SetVector(CardId, new Vector4(cd.flip, cd.arm, cd.v.bob, cd.phase));
            cd.r.SetPropertyBlock(cd.mpb);
        }
    }

    // ------------------------------------------------------------------ air: fireflies + maple leaves behind the path

    void BuildAir()
    {
        if (cam == null) return;
        if (fireflyMaterial != null) fireflies = MakeAir("TsukiyoFireflies", fireflyMaterial);
        if (leafMaterial != null) leaves = MakeAir("TsukiyoLeaves", leafMaterial);
        if (petalMaterial != null) petals = MakeAir("TsukiyoPetals", petalMaterial);
        if (lanternMaterial != null) { lanterns = MakeAir("TsukiyoSkyLanterns", lanternMaterial); lanterns.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.12f; }
        if (mistMaterial != null)
        {
            mists = MakeAir("TsukiyoMist", mistMaterial);
            var pr = mists.GetComponent<ParticleSystemRenderer>();
            pr.maxParticleSize = 1.2f;
            var mm = mists.main;
            mm.prewarm = true;
            pr.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomX });
        }
    }

    ParticleSystem MakeAir(string name, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(cam.transform, false);
        go.SetActive(false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        main.startSpeed = 0f;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var noise = ps.noise;
        noise.enabled = true;
        noise.quality = ParticleSystemNoiseQuality.Low;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.minParticleSize = 0f;
        pr.maxParticleSize = 0.05f;
        return ps;
    }

    void SetAir(bool on)
    {
        if (on == airOn) return;
        airOn = on;
        foreach (ParticleSystem ps in new[] { fireflies, leaves, mists, petals, lanterns })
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
            if (ps == mists)
            {
                // slow fog banks drifting through the valley behind the path (the legs always draw over them)
                shape.scale = new Vector3(w * 3.2f, h * 2.4f, 40f);
                ps.transform.localPosition = new Vector3(0f, -h * 0.15f, behind + 12f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(18f, 26f);
                main.startSize = new ParticleSystem.MinMaxCurve(16f, 30f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.83f, 0.88f, 0.2f), new Color(0.72f, 0.76f, 0.82f, 0.13f));
                main.maxParticles = 24;
                em.rateOverTime = 0.6f;
                vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.08f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                noise.strength = 0.3f; noise.frequency = 0.05f; noise.scrollSpeed = 0.02f;
            }
            else if (ps == petals)
            {
                // sakura petals fluttering across the valley
                main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 10f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.84f, 0.88f, 0.92f), new Color(1f, 0.95f, 0.96f, 0.9f));
                em.rateOverTime = 6f;
                vel.x = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.7f, -0.3f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                noise.strength = 0.9f; noise.frequency = 0.35f; noise.scrollSpeed = 0.2f;
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            }
            else if (ps == lanterns)
            {
                // sky lanterns: a few warm paper lanterns rising slowly out of the valley into the night
                shape.scale = new Vector3(w * 2.4f, h * 0.6f, 30f);
                ps.transform.localPosition = new Vector3(0f, -h * 1.1f, behind + 18f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(26f, 34f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.3f, 0.95f), new Color(1f, 0.78f, 0.42f, 0.9f));
                main.maxParticles = 30;
                em.rateOverTime = 1.0f;
                vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f);
                vel.y = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                noise.strength = 0.25f; noise.frequency = 0.08f; noise.scrollSpeed = 0.05f;
            }
            else if (ps == fireflies)
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.34f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.55f, 0.85f), new Color(0.85f, 1f, 0.6f, 0.7f));
                em.rateOverTime = 12f;
                vel.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                vel.y = new ParticleSystem.MinMaxCurve(0.05f, 0.35f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                noise.strength = 0.5f; noise.frequency = 0.3f; noise.scrollSpeed = 0.15f;
            }
            else
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.42f, 0.2f, 0.9f), new Color(0.95f, 0.62f, 0.24f, 0.85f));
                em.rateOverTime = 6f;
                vel.x = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
                vel.y = new ParticleSystem.MinMaxCurve(-1.1f, -0.6f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                noise.strength = 0.7f; noise.frequency = 0.2f; noise.scrollSpeed = 0.1f;
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
            }
            ps.Play(true);
        }
    }

    // ------------------------------------------------------------------ backdrop quad

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("TsukiyoBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 1f);
        backdropMesh = new Mesh { name = "TsukiyoBackdropQuad" };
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

    // ------------------------------------------------------------------ dressing the rock tops

    /// <summary>Called by PathBackgroundGenerator for every rock top it places while the level is the zone.</summary>
    void DressRock(Transform holder, bool wall)
    {
        if (propMaterial == null || pagodas == null || holder == null || holder.childCount == 0) return;
        Transform visual = holder.GetChild(0);
        Vector3 hp = holder.position;
        var rng = new System.Random(Mathf.RoundToInt(hp.x * 7.31f) * 73856093 ^ Mathf.RoundToInt(hp.z * 3.17f) * 19349663 ^ Mathf.RoundToInt(hp.y) * 83492791);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        if (!TopCandidates(visual)) return;
        placed.Clear();

        if (!wall)
        {
            // a lone spire: one tree clinging to it
            if (rng.NextDouble() < 0.65) Place(holder, pines[rng.Next(pines.Length)], F(1.0f, 1.4f), 1f, rng);
            else Place(holder, maples[rng.Next(maples.Length)], F(0.9f, 1.2f), 1f, rng);
            return;
        }
        // the hero building first (it needs the room), then the street, then the trees, then the people
        if (rng.NextDouble() < 0.5) Place(holder, pagodas[rng.Next(pagodas.Length)], F(0.95f, 1.15f), 3.4f, rng);
        else Place(holder, houses[rng.Next(houses.Length)], F(1.15f, 1.35f), 3.2f, rng);
        int nh = rng.Next(1, 4);
        for (int i = 0; i < nh; i++) Place(holder, houses[rng.Next(houses.Length)], F(0.9f, 1.15f), 3.0f, rng);
        if (rng.NextDouble() < 0.4) Place(holder, torii, F(0.95f, 1.1f), 2.8f, rng);
        if (rng.NextDouble() < 0.4) Place(holder, lanternString, 1f, 3.4f, rng);
        int nl = rng.Next(2, 4);
        for (int i = 0; i < nl; i++) Place(holder, toro, F(0.9f, 1.1f), 1.0f, rng);
        int nm = rng.Next(2, 5);
        for (int i = 0; i < nm; i++) Place(holder, maples[rng.Next(maples.Length)], F(0.9f, 1.3f), 2.0f, rng);
        int np = rng.Next(1, 3);
        for (int i = 0; i < np; i++) Place(holder, pines[rng.Next(pines.Length)], F(0.9f, 1.3f), 2.0f, rng);

        if (villagers == null || villagers.Length == 0) return;
        if (rng.NextDouble() < villagerChance)
        {
            Vector3 at;
            if (PlaceCard(holder, 0, rng, out at))
            {
                if (rng.NextDouble() < 0.6) PlaceCardNear(holder, 1, at, 2.1f, rng);
                if (rng.NextDouble() < 0.5) PlaceCardNear(holder, rng.NextDouble() < 0.5 ? 2 : 3, at, 2.6f, rng);
            }
        }
        else if (rng.NextDouble() < 0.35)
        {
            PlaceCard(holder, rng.NextDouble() < 0.5 ? 2 : 3, rng, out _);
        }
    }

    bool Place(Transform holder, Mesh mesh, float scale, float footprint, System.Random rng)
    {
        if (mesh == null) return false;
        float gap = footprint * scale;
        for (int tries = 0; tries < 18 && candidates.Count > 0; tries++)
        {
            int ci = rng.Next(candidates.Count);
            Vector3 p = candidates[ci];
            if (candRoom[ci] < gap * 0.45f) continue;   // too narrow a top: it would hang in the air
            if (!Free(p, gap)) continue;
            placed.Add(p);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(holder, true);
            go.transform.SetPositionAndRotation(p + Vector3.down * sink, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = propMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return true;
        }
        return false;
    }

    bool Free(Vector3 p, float gap)
    {
        foreach (Vector3 q in placed)
            if ((new Vector2(p.x - q.x, p.z - q.z)).sqrMagnitude < gap * gap) return false;
        return true;
    }

    bool PlaceCard(Transform holder, int which, System.Random rng, out Vector3 at)
    {
        at = Vector3.zero;
        if (which >= villagers.Length || villagers[which] == null || villagers[which].material == null) return false;
        for (int tries = 0; tries < 14 && candidates.Count > 0; tries++)
        {
            int ci = rng.Next(candidates.Count);
            Vector3 p = candidates[ci];
            if (candRoom[ci] < 0.9f || !Free(p, 1.6f)) continue;
            at = p;
            SpawnCard(holder, which, p, rng);
            return true;
        }
        return false;
    }

    void PlaceCardNear(Transform holder, int which, Vector3 near, float dist, System.Random rng)
    {
        if (which >= villagers.Length || villagers[which] == null || villagers[which].material == null) return;
        // the nearest top point about `dist` away (any direction) that is free
        Vector3 best = Vector3.zero;
        float bestErr = float.PositiveInfinity;
        for (int ci = 0; ci < candidates.Count; ci++)
        {
            Vector3 c = candidates[ci];
            if (candRoom[ci] < 0.9f) continue;
            float d = new Vector2(c.x - near.x, c.z - near.z).magnitude;
            float err = Mathf.Abs(d - dist) + Mathf.Abs(c.y - near.y) * 0.5f;
            if (err < bestErr && d > 1.2f && Free(c, 1.0f)) { bestErr = err; best = c; }
        }
        if (bestErr < 2.5f) SpawnCard(holder, which, best, rng);
    }

    void SpawnCard(Transform holder, int which, Vector3 p, System.Random rng)
    {
        Villager v = villagers[which];
        if (v.mesh == null) return;
        placed.Add(p);
        var go = new GameObject("Villager_" + v.name);
        go.transform.SetParent(holder, true);
        go.transform.SetPositionAndRotation(p + Vector3.down * sink * 0.6f, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        go.AddComponent<MeshFilter>().sharedMesh = v.mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = v.material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        var cd = new Card { tr = go.transform, r = r, v = v, mpb = new MaterialPropertyBlock(), phase = (float)rng.NextDouble() * 6.28f };
        cd.flip = cd.flipTarget = rng.NextDouble() < 0.5 ? 1f : -1f;
        if (v.points && v.material.HasProperty(ArmId))
        {
            Vector4 arm = v.material.GetVector(ArmId);
            cd.restAngle = Mathf.Atan2(arm.w - arm.y, (arm.z - arm.x) * v.aspect);
        }
        cd.mpb.SetVector(CardId, new Vector4(cd.flip, 0f, v.bob, cd.phase));
        r.SetPropertyBlock(cd.mpb);
        cards.Add(cd);
    }

    // Spots on the rock's top (world space): the column tops of the level's own cliffs, a few per column not covered by a
    // taller one; any other rock: the top of its bounds.
    bool TopCandidates(Transform visual)
    {
        candidates.Clear();
        candRoom.Clear();
        if (cliffColumns.TryGetValue(visual.name, out List<Vector4> cols))
        {
            float ws = visual.lossyScale.x;
            foreach (Vector4 c in cols)
                for (int s = 0; s < 7; s++)
                {
                    float a = s * 0.898f, rr = s == 0 ? 0f : c.z * 0.35f;
                    float x = c.x + Mathf.Cos(a) * rr, z = c.y + Mathf.Sin(a) * rr;
                    bool covered = false;
                    foreach (Vector4 o in cols)
                        if (o.w > c.w + 1e-3f && (new Vector2(x - o.x, z - o.y)).sqrMagnitude < o.z * o.z * 1.3f) { covered = true; break; }
                    if (covered) continue;
                    candidates.Add(visual.TransformPoint(new Vector3(x, c.w, z)));
                    candRoom.Add((c.z * 0.8f - rr) * ws);   // the prism's ring is 0.8..1.2 of its radius: count the narrow side
                }
            return candidates.Count > 0;
        }
        var rend = visual.GetComponentInChildren<Renderer>();
        if (rend == null) return false;
        Bounds b = rend.bounds;
        candidates.Add(new Vector3(b.center.x, b.max.y - 0.4f, b.center.z));
        candRoom.Add(Mathf.Min(b.extents.x, b.extents.z) * 0.5f);
        return true;
    }

    // ------------------------------------------------------------------ the cliffs: chunky karst mesas of stepped columns

    void BuildCliffs()
    {
        if (!ownCliffs || background == null || background.wallPrefabs == null || background.wallPrefabs.Length == 0) return;
        Material rockMat = null;
        foreach (GameObject p in background.wallPrefabs)
        {
            var r = p != null ? p.GetComponentInChildren<Renderer>(true) : null;
            if (r != null && r.sharedMaterial != null) { rockMat = r.sharedMaterial; break; }
        }
        if (rockMat == null) return;
        cliffRoot = new GameObject("TsukiyoCliffTemplates");
        cliffRoot.SetActive(false);
        cliffRoot.transform.SetParent(transform, false);
        var rng = new System.Random(17);
        cliffTemplates = new GameObject[4];
        var columns = new List<Vector4>();
        for (int k = 0; k < cliffTemplates.Length; k++)
        {
            var kit = new Kit();
            int cols = 6 + k * 2;
            for (int i = 0; i < cols; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float d = i == 0 ? 0f : Mathf.Sqrt((float)rng.NextDouble()) * 0.32f;
                Vector2 c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                float r = Mathf.Lerp(0.15f, 0.29f, (float)rng.NextDouble());
                float h = Mathf.Lerp(0.5f, 1f, 1f - d / 0.36f) * (0.85f + 0.15f * (float)rng.NextDouble());
                h = Mathf.Round(h * 5f) / 5f;
                Prism(kit, c, r, h, 5 + rng.Next(3), rng);
                columns.Add(new Vector4(c.x, c.y, r, h));
            }
            // a bare needle at the rim: the reference's spires (no props on it)
            for (int i = 0; i < 1; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector2 c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.36f;
                Spire(kit, c, 0.06f + 0.03f * (float)rng.NextDouble(), 1.02f + 0.12f * (float)rng.NextDouble(), rng);
            }
            cliffColumns["TyCliff" + k + "(Clone)"] = new List<Vector4>(columns);
            columns.Clear();
            var go = new GameObject("TyCliff" + k);
            go.transform.SetParent(cliffRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Keep(kit.Build("TyCliff" + k));
            go.AddComponent<MeshRenderer>().sharedMaterial = rockMat;
            cliffTemplates[k] = go;
        }
    }

    static void Prism(Kit kit, Vector2 c, float r, float h, int sides, System.Random rng)
    {
        float phase = (float)rng.NextDouble() * 6.283f;
        var ring = new Vector2[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = phase + i * Mathf.PI * 2f / sides;
            ring[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * (0.8f + 0.4f * (float)rng.NextDouble());
        }
        Vector3 top = new Vector3(c.x, h, c.y);
        for (int i = 0; i < sides; i++)
        {
            Vector2 p0 = ring[i], p1 = ring[(i + 1) % sides];
            Vector2 f0 = c + (p0 - c) * 1.15f, f1 = c + (p1 - c) * 1.15f;
            kit.Quad(new Vector3(f0.x, 0f, f0.y), new Vector3(p0.x, h, p0.y), new Vector3(p1.x, h, p1.y), new Vector3(f1.x, 0f, f1.y), Color.white, 0f);
            kit.Tri(top, new Vector3(p1.x, h, p1.y), new Vector3(p0.x, h, p0.y), Color.white, 0f);
        }
    }

    static void Spire(Kit kit, Vector2 c, float r, float h, System.Random rng)
    {
        const int sides = 5;
        float phase = (float)rng.NextDouble() * 6.283f;
        Vector3 tip = new Vector3(c.x + r * 0.3f, h, c.y);
        for (int i = 0; i < sides; i++)
        {
            float a0 = phase + i * Mathf.PI * 2f / sides, a1 = phase + (i + 1) * Mathf.PI * 2f / sides;
            Vector3 b0 = new Vector3(c.x + Mathf.Cos(a0) * r * 1.6f, 0f, c.y + Mathf.Sin(a0) * r * 1.6f);
            Vector3 b1 = new Vector3(c.x + Mathf.Cos(a1) * r * 1.6f, 0f, c.y + Mathf.Sin(a1) * r * 1.6f);
            Vector3 m0 = new Vector3(c.x + Mathf.Cos(a0) * r, h * 0.7f, c.y + Mathf.Sin(a0) * r);
            Vector3 m1 = new Vector3(c.x + Mathf.Cos(a1) * r, h * 0.7f, c.y + Mathf.Sin(a1) * r);
            kit.Quad(b0, m0, m1, b1, Color.white, 0f);
            kit.Tri(m0, tip, m1, Color.white, 0f);
        }
    }

    // ------------------------------------------------------------------ villager card meshes

    void BuildVillagerMeshes()
    {
        if (villagers == null) return;
        foreach (Villager v in villagers)
        {
            if (v == null) continue;
            float h = v.height, w = h * v.aspect;
            var m = new Mesh { name = "TyCard_" + v.name };
            m.vertices = new[] { new Vector3(-w * 0.5f, 0f, 0f), new Vector3(w * 0.5f, 0f, 0f), new Vector3(-w * 0.5f, h, 0f), new Vector3(w * 0.5f, h, 0f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            float s = Mathf.Max(w, h);
            m.bounds = new Bounds(new Vector3(0f, h * 0.5f + v.bob, 0f), new Vector3(s, h + v.bob * 2f + 1f, s));
            v.mesh = Keep(m);
        }
    }

    // ------------------------------------------------------------------ prop meshes (built once, shared)

    Mesh Keep(Mesh m) { madeMeshes.Add(m); return m; }

    static Color L(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c.linear; }

    class Kit
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> nr = new List<Vector3>();
        readonly List<Color> c = new List<Color>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        int Vert(Vector3 p, Vector3 n, Color col, float kind, float sway)
        {
            col.a = sway;
            v.Add(p); nr.Add(n); c.Add(col); uv.Add(new Vector2(kind, 0f));
            return v.Count - 1;
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 d, Color col, float kind, float sway = 0f)
        {
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            int i = Vert(a, n, col, kind, sway), j = Vert(b, n, col, kind, sway), k = Vert(d, n, col, kind, sway);
            t.Add(i); t.Add(j); t.Add(k);
        }

        // a triangle whose normal points away from `inside`
        public void TriOut(Vector3 a, Vector3 b, Vector3 d, Vector3 inside, Color col, float kind, float sway = 0f)
        {
            Vector3 n = Vector3.Cross(b - a, d - a);
            if (Vector3.Dot(n, (a + b + d) / 3f - inside) < 0f) { Vector3 tmp = b; b = d; d = tmp; }
            Tri(a, b, d, col, kind, sway);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col, float kind, float sway = 0f)
        {
            Tri(a, b, d, col, kind, sway); Tri(a, d, e, col, kind, sway);
        }

        public void Box(Vector3 min, Vector3 max, Color col, float kind, float sway = 0f)
        {
            Vector3 p000 = min, p100 = new Vector3(max.x, min.y, min.z), p010 = new Vector3(min.x, max.y, min.z), p110 = new Vector3(max.x, max.y, min.z);
            Vector3 p001 = new Vector3(min.x, min.y, max.z), p101 = new Vector3(max.x, min.y, max.z), p011 = new Vector3(min.x, max.y, max.z), p111 = max;
            Quad(p000, p010, p110, p100, col, kind, sway);
            Quad(p101, p111, p011, p001, col, kind, sway);
            Quad(p001, p011, p010, p000, col, kind, sway);
            Quad(p100, p110, p111, p101, col, kind, sway);
            Quad(p010, p011, p111, p110, col, kind, sway);
            Quad(p000, p100, p101, p001, col, kind, sway);
        }

        // a box turned about y by `yaw` degrees round `pivot` (crooked trunks, branches)
        public void Cylinder(Vector3 b, float r, float h, int seg, Color col, float kind, float r2 = -1f, Vector3 lean = default)
        {
            if (r2 < 0f) r2 = r;
            Vector3 top = b + Vector3.up * h + lean;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Quad(b + d0 * r, top + d0 * r2, top + d1 * r2, b + d1 * r, col, kind);
                Tri(top, top + d1 * r2, top + d0 * r2, col, kind);
            }
        }

        public void Cone(Vector3 b, float r, float h, int seg, Color col, float kind)
        {
            Vector3 tip = b + Vector3.up * h;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r, d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
                Tri(b + d0, tip, b + d1, col, kind);
                Tri(b + d1, b, b + d0, col, kind);
            }
        }

        // A Japanese roof: wide eaves whose corners curl up and whose sides sag, rising to a small top (a hip roof with
        // flair). Square (hx == hz) for pagoda tiers, oblong for houses.
        public void FlaredRoof(Vector3 centre, float hx, float hz, float topShare, float h, float upturn, Color col, Color under)
        {
            Vector3 inside = centre + Vector3.up * h * 0.3f;
            Vector3[] o = new Vector3[8];
            Vector3[] corners = { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(hx, 0, hz), new Vector3(-hx, 0, hz) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = corners[i], b = corners[(i + 1) % 4];
                o[i * 2] = centre + a + Vector3.up * upturn + (a.normalized * upturn * 0.6f);
                o[i * 2 + 1] = centre + (a + b) * 0.5f + Vector3.down * upturn * 0.25f;
            }
            float tx = hx * topShare, tz = hz * topShare;
            if (hx > hz) tz = Mathf.Min(tz, hz * 0.18f); else if (hz > hx) tx = Mathf.Min(tx, hx * 0.18f);
            Vector3[] top = { centre + new Vector3(-tx, h, -tz), centre + new Vector3(tx, h, -tz), centre + new Vector3(tx, h, tz), centre + new Vector3(-tx, h, tz) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 A = o[i * 2], M = o[i * 2 + 1], B = o[((i + 1) % 4) * 2];
                Vector3 IA = top[i], IB = top[(i + 1) % 4];
                TriOut(A, M, IA, inside, col, 1f);
                TriOut(M, IB, IA, inside, col, 1f);
                TriOut(M, B, IB, inside, col, 1f);
            }
            // the cap and the dark underside of the eaves
            if (tx > 0.01f && tz > 0.01f) { TriOut(top[0], top[1], top[2], centre, col, 1f); TriOut(top[0], top[2], top[3], centre, col, 1f); }
            Vector3 down = centre + Vector3.up * 2f;
            for (int i = 0; i < 8; i++) TriOut(o[i], o[(i + 1) % 8], centre + Vector3.up * 0.02f, down, under, 3f);
        }

        // A soft low-poly blob (foliage); `sway` rides in the vertex alpha.
        public void Blob(Vector3 centre, float r, float squash, Color col, float kind, float sway, System.Random rng)
        {
            const int seg = 8, rings = 5;
            int start = v.Count;
            for (int y = 0; y <= rings; y++)
            {
                float phi = Mathf.PI * y / rings;
                for (int x = 0; x <= seg; x++)
                {
                    float th = Mathf.PI * 2f * x / seg;
                    Vector3 n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    float j = (x == seg || y == 0 || y == rings) ? 1f : 0.86f + (float)rng.NextDouble() * 0.28f;
                    Vector3 p = centre + Vector3.Scale(n * r * j, new Vector3(1f, squash, 1f));
                    Vert(p, n, col, kind, sway);
                }
            }
            for (int y = 0; y < rings; y++)
                for (int x = 0; x < seg; x++)
                {
                    int i0 = start + y * (seg + 1) + x, i1 = i0 + 1, i2 = i0 + seg + 1, i3 = i2 + 1;
                    t.Add(i0); t.Add(i1); t.Add(i2);
                    t.Add(i1); t.Add(i3); t.Add(i2);
                }
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(nr); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    void BuildPropMeshes()
    {
        if (pagodas != null) return;
        var rng = new System.Random(9);
        Color woodDark = L("2A1E1A"), wood = L("4A3426"), plaster = L("C8C2B4"), stone = L("8A8C92"), stoneDark = L("5C5E66");
        Color roof = L("343A46"), roofUnder = L("1A1C22"), verm = L("B83A2A"), win = L("FFB060"), lantern = L("FF7A3A");
        Color gold = L("C8A050"), trunk = L("2A2220");
        Color[] mapleCols = { L("C8301E"), L("E0522A"), L("A82418"), L("E8783A") };
        Color[] pineCols = { L("1C2A24"), L("24352C"), L("2C4034") };

        // ---- pagodas: 3 and 5 tiers, a glowing window band on every tier, vermilion balconies, a gold spire
        pagodas = new Mesh[2];
        for (int k = 0; k < 2; k++)
        {
            var kit = new Kit();
            int tiers = k == 0 ? 3 : 5;
            float baseW = k == 0 ? 2.4f : 2.6f, tierH = k == 0 ? 1.35f : 1.15f;
            kit.Box(new Vector3(-baseW * 0.78f, -1.8f, -baseW * 0.78f), new Vector3(baseW * 0.78f, 0.12f, baseW * 0.78f), stoneDark, 0f);   // ishigaki plinth into the rock
            kit.Box(new Vector3(-baseW * 0.7f, 0f, -baseW * 0.7f), new Vector3(baseW * 0.7f, 0.4f, baseW * 0.7f), stone, 0f);
            float y = 0.4f;
            for (int i = 0; i < tiers; i++)
            {
                float w = baseW * (1f - i * (k == 0 ? 0.16f : 0.11f));
                float hw = w * 0.5f, body = tierH * 0.72f;
                kit.Box(new Vector3(-hw, y, -hw), new Vector3(hw, y + body, hw), woodDark, 3f);
                // balcony
                kit.Box(new Vector3(-hw - 0.14f, y, -hw - 0.14f), new Vector3(hw + 0.14f, y + 0.09f, hw + 0.14f), verm, 5f);
                // the window band on all four faces, mullions over it
                float wy0 = y + body * 0.28f, wy1 = y + body * 0.72f, ww = hw * 0.72f, e = hw + 0.02f;
                kit.Box(new Vector3(-ww, wy0, -e), new Vector3(ww, wy1, -hw + 0.01f), win, 4f);
                kit.Box(new Vector3(-ww, wy0, hw - 0.01f), new Vector3(ww, wy1, e), win, 4f);
                kit.Box(new Vector3(-e, wy0, -ww), new Vector3(-hw + 0.01f, wy1, ww), win, 4f);
                kit.Box(new Vector3(hw - 0.01f, wy0, -ww), new Vector3(e, wy1, ww), win, 4f);
                for (int m = -1; m <= 1; m++)
                {
                    float mx = m * ww * 0.5f;
                    kit.Box(new Vector3(mx - 0.035f, wy0, -e - 0.01f), new Vector3(mx + 0.035f, wy1, e + 0.01f), woodDark, 3f);
                    kit.Box(new Vector3(-e - 0.01f, wy0, mx - 0.035f), new Vector3(e + 0.01f, wy1, mx + 0.035f), woodDark, 3f);
                }
                float over = k == 0 ? 0.75f : 0.65f;
                kit.FlaredRoof(new Vector3(0f, y + body, 0f), hw + over, hw + over, 0.42f, tierH * 0.42f, 0.22f, roof, roofUnder);
                for (int cx = -1; cx <= 1; cx += 2)
                    for (int cz = -1; cz <= 1; cz += 2)
                        kit.Blob(new Vector3(cx * (hw + over * 0.75f), y + body - 0.22f, cz * (hw + over * 0.75f)), 0.13f, 1.35f, i % 2 == 0 ? lantern : L("FFC060"), 4f, 0.4f, rng);
                y += body + tierH * 0.3f;
            }
            kit.Cylinder(new Vector3(0f, y - 0.1f, 0f), 0.07f, k == 0 ? 1.5f : 1.8f, 6, gold, 3f);
            for (int r = 0; r < 4; r++) kit.Cylinder(new Vector3(0f, y + 0.25f + r * 0.28f, 0f), 0.16f - r * 0.02f, 0.05f, 8, gold, 3f);
            pagodas[k] = Keep(kit.Build("TyPagoda" + k));
        }

        // ---- houses: machiya / minka - timber below, plaster above, glowing shoji, wide tiled hip roofs
        houses = new Mesh[4];
        float[] widths = { 3.0f, 2.4f, 3.6f, 2.2f }, depths = { 2.0f, 1.9f, 2.2f, 1.8f }, heights = { 1.5f, 1.4f, 1.6f, 1.35f };
        bool[] storeys = { false, true, false, true };
        for (int k = 0; k < 4; k++)
        {
            var kit = new Kit();
            float w = widths[k], d = depths[k], h = heights[k];
            float hx = w * 0.5f, hz = d * 0.5f;
            kit.Box(new Vector3(-hx - 0.18f, -1.6f, -hz - 0.18f), new Vector3(hx + 0.18f, 0.1f, hz + 0.18f), stoneDark, 0f);   // stone footing into the rock
            kit.Box(new Vector3(-hx, 0f, -hz), new Vector3(hx, h * 0.42f, hz), wood, 3f);
            kit.Box(new Vector3(-hx, h * 0.42f, -hz), new Vector3(hx, h, hz), plaster, 0f);
            // glowing shoji: two or three per long side, lattice over them
            int n = w > 3f ? 3 : 2;
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < n; i++)
                {
                    float x = -hx + (i + 0.5f) * w / n;
                    float z = s * (hz + 0.02f);
                    kit.Box(new Vector3(x - 0.32f, h * 0.18f, z - 0.02f), new Vector3(x + 0.32f, h * 0.78f, z + 0.02f), win, 4f);
                    kit.Box(new Vector3(x - 0.36f, h * 0.15f, z - 0.03f), new Vector3(x + 0.36f, h * 0.19f, z + 0.03f), woodDark, 3f);
                    kit.Box(new Vector3(x - 0.36f, h * 0.77f, z - 0.03f), new Vector3(x + 0.36f, h * 0.81f, z + 0.03f), woodDark, 3f);
                    kit.Box(new Vector3(x - 0.025f, h * 0.18f, z - 0.035f), new Vector3(x + 0.025f, h * 0.78f, z + 0.035f), woodDark, 3f);
                    kit.Box(new Vector3(x - 0.34f, h * 0.47f, z - 0.035f), new Vector3(x + 0.34f, h * 0.5f, z + 0.035f), woodDark, 3f);
                }
            // corner posts
            for (int cx = -1; cx <= 1; cx += 2)
                for (int cz = -1; cz <= 1; cz += 2)
                    kit.Box(new Vector3(cx * hx - 0.07f, 0f, cz * hz - 0.07f), new Vector3(cx * hx + 0.07f, h, cz * hz + 0.07f), woodDark, 3f);
            float top = h;
            if (storeys[k])
            {
                kit.FlaredRoof(new Vector3(0f, h, 0f), hx + 0.35f, hz + 0.35f, 0.75f, 0.35f, 0.08f, roof, roofUnder);
                float ux = hx * 0.72f, uz = hz * 0.72f;
                kit.Box(new Vector3(-ux, h + 0.2f, -uz), new Vector3(ux, h + 1.05f, uz), plaster, 0f);
                kit.Box(new Vector3(-ux * 0.7f, h + 0.45f, -uz - 0.02f), new Vector3(ux * 0.7f, h + 0.85f, uz + 0.02f), win, 4f);
                top = h + 1.05f;
                kit.FlaredRoof(new Vector3(0f, top, 0f), ux + 0.4f, uz + 0.4f, 0.55f, 0.75f, 0.14f, roof, roofUnder);
            }
            else kit.FlaredRoof(new Vector3(0f, top, 0f), hx + 0.45f, hz + 0.45f, 0.6f, 0.95f, 0.14f, roof, roofUnder);
            // a red paper lantern by the door
            kit.Blob(new Vector3(hx * 0.55f, h * 0.62f, -hz - 0.28f), 0.17f, 1.3f, lantern, 4f, 0.35f, rng);
            kit.Blob(new Vector3(-hx * 0.55f, h * 0.62f, -hz - 0.28f), 0.17f, 1.3f, L("FFC060"), 4f, 0.35f, rng);
            kit.Blob(new Vector3(0f, h * 0.62f, hz + 0.28f), 0.15f, 1.3f, lantern, 4f, 0.35f, rng);
            houses[k] = Keep(kit.Build("TyHouse" + k));
        }

        // ---- torii
        {
            var kit = new Kit();
            float span = 1.5f, ph = 3.0f;
            for (int s = -1; s <= 1; s += 2)
            {
                kit.Cylinder(new Vector3(s * span, -1.0f, 0f), 0.15f, ph + 1.0f, 8, verm, 5f, 0.13f);
                kit.Cylinder(new Vector3(s * span, -1.0f, 0f), 0.24f, 1.25f, 8, stoneDark, 0f);
            }
            kit.Box(new Vector3(-span - 0.35f, ph * 0.74f, -0.1f), new Vector3(span + 0.35f, ph * 0.74f + 0.16f, 0.1f), verm, 5f);
            kit.Box(new Vector3(-span - 0.55f, ph - 0.05f, -0.14f), new Vector3(span + 0.55f, ph + 0.17f, 0.14f), verm, 5f);
            kit.Box(new Vector3(-span - 0.7f, ph + 0.17f, -0.17f), new Vector3(span + 0.7f, ph + 0.32f, 0.17f), woodDark, 3f);
            // the upturned ends of the top beam
            for (int s = -1; s <= 1; s += 2)
                kit.Quad(new Vector3(s * (span + 0.7f), ph + 0.32f, -0.17f), new Vector3(s * (span + 0.95f), ph + 0.5f, -0.17f),
                         new Vector3(s * (span + 0.95f), ph + 0.5f, 0.17f), new Vector3(s * (span + 0.7f), ph + 0.32f, 0.17f), woodDark, 3f);
            kit.Box(new Vector3(-0.12f, ph * 0.74f + 0.16f, -0.08f), new Vector3(0.12f, ph - 0.05f, 0.08f), woodDark, 3f);
            torii = Keep(kit.Build("TyTorii"));
        }

        // ---- stone lantern (toro) with a glowing firebox
        {
            var kit = new Kit();
            kit.Cylinder(new Vector3(0f, -0.9f, 0f), 0.36f, 1.06f, 6, stoneDark, 0f);
            kit.Cylinder(new Vector3(0f, 0.16f, 0f), 0.12f, 0.6f, 6, stone, 0f);
            kit.Box(new Vector3(-0.26f, 0.76f, -0.26f), new Vector3(0.26f, 0.84f, 0.26f), stone, 0f);
            kit.Box(new Vector3(-0.2f, 0.84f, -0.2f), new Vector3(0.2f, 1.16f, 0.2f), win, 4f);
            for (int cx = -1; cx <= 1; cx += 2)
                for (int cz = -1; cz <= 1; cz += 2)
                    kit.Box(new Vector3(cx * 0.2f - 0.04f, 0.84f, cz * 0.2f - 0.04f), new Vector3(cx * 0.2f + 0.04f, 1.16f, cz * 0.2f + 0.04f), stone, 0f);
            kit.FlaredRoof(new Vector3(0f, 1.16f, 0f), 0.42f, 0.42f, 0.15f, 0.3f, 0.06f, stone, stoneDark);
            kit.Blob(new Vector3(0f, 1.52f, 0f), 0.09f, 1f, stone, 0f, 0f, rng);
            toro = Keep(kit.Build("TyToro"));
        }

        // ---- a string of paper lanterns between two poles (they sway)
        {
            var kit = new Kit();
            float half = 1.8f, ph = 2.6f;
            for (int s = -1; s <= 1; s += 2)
            {
                kit.Box(new Vector3(s * half - 0.1f, -1.0f, -0.1f), new Vector3(s * half + 0.1f, ph + 0.1f, 0.1f), woodDark, 3f);
                kit.Box(new Vector3(s * half - 0.18f, ph + 0.1f, -0.18f), new Vector3(s * half + 0.18f, ph + 0.2f, 0.18f), woodDark, 3f);   // cap
            }
            // the rope, sagging between the posts
            const int ropeSeg = 8;
            for (int r = 0; r < ropeSeg; r++)
            {
                float k0 = (float)r / ropeSeg, k1 = (float)(r + 1) / ropeSeg;
                float x0 = Mathf.Lerp(-half, half, k0), x1 = Mathf.Lerp(-half, half, k1);
                float y0 = ph - 0.45f * (1f - (2f * k0 - 1f) * (2f * k0 - 1f)), y1 = ph - 0.45f * (1f - (2f * k1 - 1f) * (2f * k1 - 1f));
                kit.Quad(new Vector3(x0, y0 - 0.035f, 0f), new Vector3(x0, y0 + 0.035f, 0f), new Vector3(x1, y1 + 0.035f, 0f), new Vector3(x1, y1 - 0.035f, 0f), woodDark, 3f);
            }
            const int n = 6;
            for (int i = 0; i < n; i++)
            {
                float k = (i + 0.5f) / n;
                float x = Mathf.Lerp(-half, half, k);
                float sag = 0.45f * (1f - (2f * k - 1f) * (2f * k - 1f));
                Color lc = i % 2 == 0 ? lantern : L("FFC060");
                kit.Blob(new Vector3(x, ph - 0.2f - sag, 0f), 0.14f, 1.35f, lc, 4f, 0.25f, rng);
            }
            lanternString = Keep(kit.Build("TyLanterns"));
        }

        // ---- black pines: crooked trunk, flat cloud pads of needles (bonsai shape)
        pines = new Mesh[3];
        for (int k = 0; k < 3; k++)
        {
            var kit = new Kit();
            kit.Cylinder(new Vector3(0f, -1.0f, 0f), 0.22f, 1.05f, 5, trunk, 3f, 0.16f);   // roots into the rock
            Vector3 p = Vector3.zero;
            Vector3 lean = new Vector3(0.35f + k * 0.1f, 0f, 0.1f);
            float r = 0.16f;
            var tips = new List<Vector3>();
            for (int s = 0; s < 3; s++)
            {
                Vector3 l = new Vector3(lean.x * (s % 2 == 0 ? 1f : -0.6f), 0f, lean.z * (s == 1 ? -1f : 1f));
                float h = 0.9f - s * 0.15f;
                kit.Cylinder(p, r, h, 5, trunk, 3f, r * 0.8f, l);
                p += Vector3.up * h + l;
                r *= 0.8f;
                if (s > 0) tips.Add(p);
            }
            // two side branches
            for (int b = 0; b < 2; b++)
            {
                Vector3 from = Vector3.up * (0.9f + b * 0.55f);
                Vector3 dir = new Vector3(b == 0 ? -1.1f : 0.9f, 0.25f, b == 0 ? 0.3f : -0.4f) * (0.9f + k * 0.1f);
                kit.Cylinder(from, 0.07f, 0.01f, 4, trunk, 3f, 0.05f, dir);
                tips.Add(from + dir + Vector3.up * 0.01f);
            }
            foreach (Vector3 tp in tips)
            {
                float pr = 0.55f + (float)rng.NextDouble() * 0.3f;
                kit.Blob(tp + Vector3.up * 0.08f, pr, 0.34f, pineCols[rng.Next(pineCols.Length)], 6f, 0.25f, rng);
                kit.Blob(tp + new Vector3(pr * 0.5f, 0.02f, -pr * 0.3f), pr * 0.62f, 0.32f, pineCols[rng.Next(pineCols.Length)], 6f, 0.25f, rng);
            }
            kit.Blob(p + Vector3.up * 0.1f, 0.62f, 0.38f, pineCols[0], 6f, 0.25f, rng);
            pines[k] = Keep(kit.Build("TyPine" + k));
        }

        // ---- red maples: a short trunk and a round crown of red-orange clumps (the lively ones, they sway)
        maples = new Mesh[3];
        for (int k = 0; k < 3; k++)
        {
            var kit = new Kit();
            kit.Cylinder(new Vector3(0f, -1.0f, 0f), 0.2f, 1.05f, 5, trunk, 3f, 0.14f);   // roots into the rock
            kit.Cylinder(Vector3.zero, 0.14f, 1.3f, 5, trunk, 3f, 0.09f, new Vector3(0.15f * (k - 1), 0f, 0.1f));
            kit.Cylinder(new Vector3(0f, 0.9f, 0f), 0.06f, 0.01f, 4, trunk, 3f, 0.04f, new Vector3(-0.7f, 0.6f, 0.2f));
            kit.Cylinder(new Vector3(0f, 1.0f, 0f), 0.06f, 0.01f, 4, trunk, 3f, 0.04f, new Vector3(0.6f, 0.55f, -0.3f));
            int blobs = 7 + k;
            for (int i = 0; i < blobs; i++)
            {
                float a = i * 2.39996f + k;
                float rr = i == 0 ? 0f : 0.7f + 0.35f * (float)rng.NextDouble();
                Vector3 c = new Vector3(Mathf.Cos(a) * rr, 1.75f + (i == 0 ? 0.35f : (float)rng.NextDouble() * 0.5f), Mathf.Sin(a) * rr);
                float br = i == 0 ? 0.85f : 0.5f + (float)rng.NextDouble() * 0.25f;
                kit.Blob(c, br, 0.62f, mapleCols[(i + k) % mapleCols.Length], 2f, 0.55f + 0.3f * (c.y - 1.6f), rng);
            }
            maples[k] = Keep(kit.Build("TyMaple" + k));
        }
    }
}
