using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Levels 11-17 of MainScene prop camera 3.12 (premium levels after the Spice Route): Haunted, Snow Neon, Neon Shore,
/// Arcade 84, Offworld, Green Valley, Grimoire. Everything a level needs besides its look asset (colours, sky, fog, sun,
/// post):
///   Where     _NlLook (x level on the look-A side of the wipe, y on the B side, z the runner's level; 0 = not ours) -
///             the leg painter (NeonLeg.hlsl in FlatFaceBlockPixel), the backdrop and the corner pylons read it
///   Backdrop  NeonBackdrop: one animated painting per level on a camera quad at the far plane (no rocks - the painting
///             is the world: ghosts, snowy neon streets, a neon shore, a pixel city, an offworld colony, a valley,
///             a sorcerer reading)
///   Rocks     switched off while a level is the zone (an empty rock layout), put back after - except level 17 (Tsukiyo),
///             whose own controller lays low karst mesas and dresses them as a village
///   Trail     _NlRun / _NlSegA / _NlSegB: the runner and its leg, for the snow trail on the legs (level 12)
///   Runner    the eye block swapped for NeonCheckpoints/Runner (a design per level) once the wipe is past it
///   Particles a tiny pooled particle system on the camera: snow (12), ghost motes (11), embers (17)
/// Purely visual: it never touches gameplay or the camera framing; everything it changes is put back on disable.
/// </summary>
[DefaultExecutionOrder(1030)]   // after the Spice Route controller (1020)
public class NeonLevelsController : MonoBehaviour
{
    [Tooltip("Looks of levels 11..17 in order (element 0 = level 11).")]
    public AtmosphereLook[] looks = new AtmosphereLook[7];

    [Header("References (found when empty)")]
    public LookTransitionDirector director;
    public PathBackgroundGenerator background;
    public DynamicPathGenerator pathGen;
    public CubeRailRunner runner;
    public CameraParentRotator rig;
    public SpiceRouteCheckpointController spice;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material runnerBody;
    public Material flakeMaterial;

    [Header("Backdrop parallax")]
    public float yawParallax = 0.003f;
    public float travelParallax = 0.004f;

    [Header("Fog while in a level")]
    [Range(0f, 0.9f)] public float veil = 0.02f;
    [Range(0f, 1f)] public float hazeMax = 0.2f;
    public float fogEaseSeconds = 1.5f;

    [Header("Guide line colour per level (11..17)")]
    public Color[] guideColors =
    {
        new Color(0.75f, 1f, 0.7f, 0.9f), new Color(1f, 0.85f, 0.95f, 0.9f), new Color(0.6f, 1f, 0.95f, 0.9f),
        new Color(1f, 0.7f, 0.95f, 0.9f), new Color(1f, 0.9f, 0.55f, 0.9f), new Color(1f, 0.95f, 0.7f, 0.9f), new Color(1f, 0.8f, 0.45f, 0.9f),
    };

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int RunId = Shader.PropertyToID("_NlRun");
    static readonly int SegAId = Shader.PropertyToID("_NlSegA");
    static readonly int SegBId = Shader.PropertyToID("_NlSegB");
    static readonly int BackdropId = Shader.PropertyToID("_NlBackdrop");
    static readonly int EyeId = Shader.PropertyToID("_NlEye");
    static readonly int WipeId = Shader.PropertyToID("_LTWipe");

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    PixelCheckpointController.RockLayout originalRocks, emptyRocks;
    GameObject[] sceneWallPrefabs;
    bool rocksOff;
    ChasmFog chasm;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    bool fogCaptured;
    Color sceneGuide;
    bool guideCaptured, guideOurs;
    int lastScore = int.MinValue;
    Vector4 segA, segB;

    readonly List<Renderer> runnerRenderers = new List<Renderer>();
    readonly List<Material> runnerOriginals = new List<Material>();
    bool runnerSwapped;

    ParticleSystem particles;
    int particleLevel = -1;

    public int ZoneLevel { get; private set; }
    public bool NeonRockLayout => rocksOff;

    void Awake()
    {
        if (director == null) director = FindFirstObjectByType<LookTransitionDirector>();
        if (background == null) background = FindFirstObjectByType<PathBackgroundGenerator>();
        if (pathGen == null) pathGen = FindFirstObjectByType<DynamicPathGenerator>();
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
        if (spice == null) spice = FindFirstObjectByType<SpiceRouteCheckpointController>();
        Shader.SetGlobalVector(LookId, Vector4.zero);
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (background != null)
        {
            originalRocks = PixelCheckpointController.RockLayout.From(background);
            emptyRocks = PixelCheckpointController.RockLayout.From(background);
            emptyRocks.wallChance = 0f;
            emptyRocks.floatingChance = 0f;
            emptyRocks.floatingPerCell = 0;
            emptyRocks.debrisPerCell = 0;
        }
        CollectRunner();
        BuildBackdrop();
        BuildParticles();
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(LookId, Vector4.zero);
        SwapRunner(false);
        if (rocksOff && background != null && originalRocks != null) { originalRocks.ApplyTo(background); if (sceneWallPrefabs != null) background.wallPrefabs = sceneWallPrefabs; }
        rocksOff = false;
        if (guideOurs && pathGen != null) pathGen.guideTrailColor = sceneGuide;
        if (pathGen != null) pathGen.neonRunways = false;
        guideOurs = false;
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        if (particles != null) particles.gameObject.SetActive(false);
        if (backdropRenderer != null) backdropRenderer.enabled = false;
    }

    void OnDestroy()
    {
        if (backdropMesh != null) Destroy(backdropMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
    }

    int LevelOf(AtmosphereLook l)
    {
        if (l == null || looks == null) return 0;
        for (int i = 0; i < looks.Length; i++)
        {
            AtmosphereLook k = looks[i];
            if (k == null) continue;
            if (l == k || (!string.IsNullOrEmpty(k.sourceScene) && l.sourceScene == k.sourceScene)) return i + 1;
        }
        return 0;
    }

    bool WipePastRunner()
    {
        if (cam == null || runner == null) return true;
        Vector3 vp = cam.WorldToViewportPoint(runner.transform.position);
        Vector4 w = Shader.GetGlobalVector(WipeId);
        return w.x > (w.w > 1.5f ? vp.y : vp.x);   // mode 2 = a rising fill (Atlantis): the edge is a water level
    }

    void LateUpdate()
    {
        AtmosphereLook now = director != null ? director.CurrentLook : null;
        AtmosphereLook next = director != null ? director.NextLook : null;
        int a = LevelOf(now), b = LevelOf(next);
        bool onScreen = a > 0 || b > 0;
        ZoneLevel = next != null ? b : a;
        int runnerLevel = next != null && WipePastRunner() ? b : a;
        Shader.SetGlobalVector(LookId, new Vector4(a, b, runnerLevel, 0f));
        // the runways laid while one of our levels is the zone: stations to the end, no red lane strips
        if (pathGen != null) pathGen.neonRunways = ZoneLevel > 0;

        if (onScreen) PushRunner();
        UpdateBackdrop(onScreen);
        UpdateRocks(ZoneLevel > 0 && !(ZoneLevel == TsukiyoController.Design && TsukiyoController.VillageOn)
                    && !(ZoneLevel == OceanDriveController.Design && OceanDriveController.IslandsOn)    // Tsukiyo (village) and Ocean Drive (palm islands) keep their rocks
                    && !(ZoneLevel == ChicagoController.Design && ChicagoController.BlocksOn)        // ... and Chicago (city blocks below the track)
                    && !(ZoneLevel == VegasController.Design && VegasController.BlocksOn)           // ... and Las Vegas (casino blocks)
                    && !(ZoneLevel == ToyKingdomController.Design && ToyKingdomController.IslandsOn)   // ... and Toy Kingdom (brick islands)
                    && !(ZoneLevel == BlockRainController.Design && BlockRainController.IslandsOn));  // ... and Block Rain (block islands)
        UpdateFog(onScreen);
        UpdateGuide(onScreen ? (runnerLevel > 0 ? runnerLevel : Mathf.Max(a, b)) : 0);
        SwapRunner(runnerLevel > 0);
        UpdateParticles(runnerLevel);
    }

    // ------------------------------------------------------------------ globals

    void PushRunner()
    {
        if (runner == null || pathGen == null) return;
        Vector3 rp = runner.transform.position;
        int score = pathGen.Score;
        if (score != lastScore)
        {
            lastScore = score;
            segA = Vector4.zero;
            foreach (var zone in pathGen.Zones)
                foreach (var seg in zone.segments)
                    if (seg != null && seg.serial == score)
                    {
                        segA = new Vector4(seg.startPosition.x, seg.startPosition.y, seg.startPosition.z, 1f);
                        segB = new Vector4(seg.endPosition.x, seg.endPosition.y, seg.endPosition.z, 1f);
                    }
        }
        Shader.SetGlobalVector(RunId, new Vector4(rp.x, rp.y, rp.z, score));
        Shader.SetGlobalVector(SegAId, segA);
        Shader.SetGlobalVector(SegBId, segB);
        if (cam != null)
        {
            Vector3 vp = cam.WorldToViewportPoint(rp);
            Shader.SetGlobalVector(EyeId, new Vector4(vp.x, vp.y, 0f, 0f));
        }
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 1e-4f ? Vector3.right : v.normalized;
    }

    // ------------------------------------------------------------------ backdrop

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("NeonBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f));
        backdropMesh = new Mesh { name = "NeonBackdropQuad" };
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

    void UpdateBackdrop(bool on)
    {
        float t = Mathf.Repeat(Time.time, 1800f);
        if (backdropRenderer == null) { Shader.SetGlobalVector(BackdropId, new Vector4(0f, t, 0f, 0f)); return; }
        backdropRenderer.enabled = on;
        if (!on) return;
        float yaw = cam.transform.eulerAngles.y;
        Vector3 cp = cam.transform.position;
        float tx = Mathf.Repeat(Vector3.Dot(cp, Flat(cam.transform.right)) * travelParallax, 1000f);
        float ty = Mathf.Repeat(cp.y * travelParallax, 1000f);
        Shader.SetGlobalVector(BackdropId, new Vector4(-yaw * yawParallax, t, tx, ty));
    }

    // ------------------------------------------------------------------ rocks + fog + guide

    void UpdateRocks(bool zone)
    {
        if (background == null || originalRocks == null || zone == rocksOff) return;
        rocksOff = zone;
        if (zone)
        {
            emptyRocks.ApplyTo(background);
        }
        else if ((spice == null || !spice.SpiceRockLayout) && !NeighbourRocks())
        {
            originalRocks.ApplyTo(background);
        }
        background.RebuildOutOfSight();
    }

    // A level 1-10 right after one of ours (3.12+ swap: Jellyfish Grotto plays between Atlantis and New Friend, Verdant
    // Spires before the Storybook Keep): its controller runs earlier in the frame and has already laid its own rocks -
    // leave them (as Storybook / Flower do for each other).
    PixelCheckpointController pixelCp;
    StorybookCheckpointController storyCp;
    ToonCheckpointController toonCp;
    bool neighboursFound;

    bool NeighbourRocks()
    {
        if (!neighboursFound)
        {
            pixelCp = FindFirstObjectByType<PixelCheckpointController>();
            storyCp = FindFirstObjectByType<StorybookCheckpointController>();
            toonCp = FindFirstObjectByType<ToonCheckpointController>();
            neighboursFound = true;
        }
        return (pixelCp != null && pixelCp.PixelRockLayout) || (storyCp != null && storyCp.StoryRockLayout)
            || (toonCp != null && toonCp.ToonRockLayout);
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
        chasm.veil = Mathf.Lerp(on ? entryVeil : sceneVeil, veil, k);
        chasm.hazeMax = Mathf.Lerp(on ? entryHaze : sceneHaze, hazeMax, k);
    }

    void UpdateGuide(int level)
    {
        if (pathGen == null) return;
        if (!guideCaptured) { sceneGuide = pathGen.guideTrailColor; guideCaptured = true; }
        if (level > 0 && guideColors != null && guideColors.Length > 0)
        {
            pathGen.guideTrailColor = guideColors[Mathf.Clamp(level - 1, 0, guideColors.Length - 1)];
            guideOurs = true;
        }
        else if (guideOurs)
        {
            guideOurs = false;
            if (spice == null || !spice.SpiceOnScreen) pathGen.guideTrailColor = sceneGuide;
        }
    }

    // ------------------------------------------------------------------ runner

    void CollectRunner()
    {
        var totem = FindFirstObjectByType<PlayerTotem>(FindObjectsInactive.Include);
        if (totem == null || runnerBody == null) return;
        foreach (Renderer r in totem.GetComponentsInChildren<Renderer>(true))
        {
            if (r != totem.body || r.sharedMaterial == null) continue;
            runnerRenderers.Add(r);
            runnerOriginals.Add(r.sharedMaterial);
        }
    }

    void SwapRunner(bool on)
    {
        if (on == runnerSwapped) return;
        runnerSwapped = on;
        for (int i = 0; i < runnerRenderers.Count; i++)
            if (runnerRenderers[i] != null) runnerRenderers[i].sharedMaterial = on ? runnerBody : runnerOriginals[i];
    }

    // ------------------------------------------------------------------ particles

    void BuildParticles()
    {
        if (flakeMaterial == null || cam == null) return;
        var go = new GameObject("NeonParticles");
        go.transform.SetParent(cam.transform, false);
        go.SetActive(false);
        particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 500;
        main.startSpeed = 0f;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var noise = particles.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.2f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        var col = particles.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = flakeMaterial;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        pr.minParticleSize = 0f;
        pr.maxParticleSize = 0.02f;
    }

    void UpdateParticles(int level)
    {
        if (particles == null) return;
        int want = level == 1 || level == 2 || level == 7 ? level : 0;
        if (want == particleLevel) return;
        particleLevel = want;
        if (want == 0) { particles.Stop(true, ParticleSystemStopBehavior.StopEmitting); return; }
        particles.gameObject.SetActive(true);
        float h = cam.orthographic ? cam.orthographicSize : 20f;
        float w = h * Mathf.Max(cam.aspect, 0.4f);
        var shape = particles.shape;
        shape.position = Vector3.zero;
        shape.scale = new Vector3(w * 2.2f, h * 2.2f, 30f);
        particles.transform.localPosition = new Vector3(0f, 0f, 40f);
        var main = particles.main;
        var em = particles.emission;
        var vel = particles.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        if (want == 2)
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new Color(0.95f, 0.97f, 1f, 0.55f);
            em.rateOverTime = 100f;
            vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            vel.y = new ParticleSystem.MinMaxCurve(-2.2f, -1.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        }
        else if (want == 1)
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new Color(0.55f, 1f, 0.6f, 0.45f);
            em.rateOverTime = 35f;
            vel.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            vel.y = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        }
        else
        {
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
            main.startColor = new Color(1f, 0.65f, 0.25f, 0.6f);
            em.rateOverTime = 30f;
            vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        }
        particles.Play(true);
    }
}
