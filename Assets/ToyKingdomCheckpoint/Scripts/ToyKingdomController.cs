using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Toy Kingdom" (design 21 of the Neon levels; 3.15 / 3.16, level 3 right after Crimson): a world built entirely of toy
/// bricks. Everything the level needs besides its look asset (colours, sky, fog, sun, post):
///   Backdrop   ToyKingdomCheckpoint/Backdrop on a camera quad: blue sky, brick clouds, tiny bricks floating far away, stepped
///              brick mountains, a castle, golden gate brick bridges, a rainbow, windmills, hills of houses and block trees,
///              three studded brick hill rows below the horizon (Brick Meadow style), houses and trees on their crests
///   Islands    the background rocks become BRICK ISLANDS (stepped mesas, a castle hill, a golden gate bridge between two
///              brick piers), rooted far below; their tops dressed with houses, castle towers, windmills, block trees and
///              flowers - so houses show at every angle, further away or down
///   Floaters   toy bricks drifting slowly far behind the track (real studs), and a few stacks of bright bricks - kept
///              clear of the track on screen (never between or over the legs)
///   Globals    _TkLight (camera-relative light for the studs), _TkWorld (x: level progress)
/// The world is built lazily (LevelWorlds315) in short steps. Purely visual: it never touches gameplay or the camera;
/// everything it changes is put back on disable.
/// </summary>
[DefaultExecutionOrder(1057)]   // after NeonLevelsController (1030) and the other level controllers, before the rocks (1060)
public class ToyKingdomController : MonoBehaviour, ILevelWorld315
{
    /// <summary>The shader / _NlLook level id (NeonLevelsBuilder.Defs index 20 + 1).</summary>
    public const int Design = 21;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material propMaterial;
    [Tooltip("The level's look.")]
    public AtmosphereLook look;

    [Header("Brick islands below the track")]
    public bool islands = true;
    /// <summary>NeonLevelsController leaves the rocks on for this level only while the islands are on.</summary>
    public static bool IslandsOn { get; private set; }
    public PixelCheckpointController.RockLayout tkRocks = new PixelCheckpointController.RockLayout
    {
        wallChance = 0.8f, wallsPerCell = 2, wallWidth = new Vector2(12f, 26f), wallTopRange = new Vector2(-34f, -12f),
        wallClearance = 30f, floatingChance = 0f, floatingPerCell = 0, floatingWidth = new Vector2(4f, 8f),
        floatingHeightRange = new Vector2(-20f, -9f), floatingClearance = 12f, debrisPerCell = 0, futureReach = 90f, futureDrop = 26f,
    };
    [Range(0f, 1f)] public float houseChance = 0.75f;
    [Range(0, 10)] public int treesMin = 3, treesMax = 6;
    [Range(0, 10)] public int ledgeMin = 2, ledgeMax = 5;
    [Tooltip("Props sink this far into the top (world units) so they never hover.")]
    public float sink = 0.05f;

    [Header("Floating bricks + brick clouds")]
    public bool floaters = true;
    [Range(0, 60)] public int floatCount = 26;
    [Range(0, 12)] public int cloudCount = 6;
    [Tooltip("How far behind the runner (along the view) they drift.")]
    public Vector2 floatDepth = new Vector2(45f, 150f);
    public Vector2 floatScale = new Vector2(1.6f, 3.2f);
    public float floatSpeed = 0.6f;
    public float floatSpin = 9f;
    [Tooltip("Floaters keep at least this far (share of the screen height) from the track on screen: never between or over the legs.")]
    [Range(0f, 0.3f)] public float trackClearance = 0.07f;

    [Header("Fog while in the level")]
    [Range(0f, 0.9f)] public float veil = 0f;
    [Range(0f, 1f)] public float hazeMax = 0.08f;
    public float fogEaseSeconds = 1.5f;

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CameraParentRotator rig;
    public NeonLevelsController neon;
    public PathBackgroundGenerator background;
    public LookTransitionDirector director;
    public CubeRailRunner runner;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int LightId = Shader.PropertyToID("_TkLight");
    static readonly int WorldId = Shader.PropertyToID("_TkWorld");
    static readonly int FarStartId = Shader.PropertyToID("_FarStart");
    static readonly int FarEndId = Shader.PropertyToID("_FarEnd");

    public bool OnScreen { get; private set; }

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    Material propInst, floatInst;
    ChasmFog chasm;
    PixelCheckpointController.RockLayout originalRocks;
    GameObject[] sceneWallPrefabs, cliffTemplates;
    GameObject cliffRoot, floatRoot;
    bool rocksTk, cliffsOn, fogCaptured;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    int sceneMaxStack = -1;
    CheckpointProfile profile;

    readonly List<Mesh> madeMeshes = new List<Mesh>();
    Mesh[] trees, houses, flowers, floatBricks, clouds;
    Mesh windmill;

    struct Tier { public Rect r; public float y; }
    readonly Dictionary<string, Tier[]> tiersOf = new Dictionary<string, Tier[]>();   // template name (+ "(Clone)") -> its tiers
    readonly List<Vector3> candidates = new List<Vector3>();
    readonly List<Vector3> placed = new List<Vector3>();

    class Floater { public Transform tr; public Vector3 vel; public Vector3 spin; public float scale, grow, rad, wait; public bool cloud, leaving; }
    readonly List<Floater> floats = new List<Floater>();
    // the held track's centre line on screen (viewport, x times the aspect so distances read the same both ways), each frame
    readonly Vector2[] trackScr = new Vector2[DynamicPathGenerator.CentreMax];
    readonly bool[] trackIn = new bool[DynamicPathGenerator.CentreMax];
    int trackScrCount;
    float trackHalf;   // half a leg's width on screen (share of the screen height)
    System.Random floatRng = new System.Random(77);

    /// <summary>The tuned defaults (the builder calls it so a rebuilt scene never keeps stale values).</summary>
    public void ApplyDefaults()
    {
        tkRocks = new PixelCheckpointController.RockLayout
        {
            wallChance = 0.8f, wallsPerCell = 2, wallWidth = new Vector2(12f, 26f), wallTopRange = new Vector2(-34f, -12f),
            wallClearance = 30f, floatingChance = 0f, floatingPerCell = 0, floatingWidth = new Vector2(4f, 8f),
            floatingHeightRange = new Vector2(-20f, -9f), floatingClearance = 12f, debrisPerCell = 0, futureReach = 90f, futureDrop = 26f,
        };
        islands = true; houseChance = 0.75f; treesMin = 3; treesMax = 6; ledgeMin = 2; ledgeMax = 5; sink = 0.05f;
        floaters = true; floatCount = 26; cloudCount = 6; floatDepth = new Vector2(45f, 150f); floatScale = new Vector2(1.6f, 3.2f);
        floatSpeed = 0.6f; floatSpin = 9f; trackClearance = 0.07f;
        veil = 0f; hazeMax = 0.08f; fogEaseSeconds = 1.5f;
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
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (background != null) originalRocks = PixelCheckpointController.RockLayout.From(background);
        IslandsOn = islands;
    }

    void OnDisable()
    {
        if (background != null)
        {
            background.RockTopBuilt -= DressRock;
            if (rocksTk && originalRocks != null && (neon == null || !neon.NeonRockLayout)) originalRocks.ApplyTo(background);
            if (cliffsOn) background.wallPrefabs = sceneWallPrefabs;
            if (sceneMaxStack > 0) background.wallMaxStack = sceneMaxStack;
        }
        rocksTk = cliffsOn = false;
        sceneMaxStack = -1;
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        if (floatRoot != null) floatRoot.SetActive(false);
        OnScreen = false;
    }

    void OnDestroy()
    {
        LevelWorlds315.Unregister(this);
        if (backdropMesh != null) Destroy(backdropMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
        foreach (Mesh m in madeMeshes) if (m != null) Destroy(m);
        if (cliffRoot != null) Destroy(cliffRoot);
        if (floatRoot != null) Destroy(floatRoot);
        if (propInst != null) Destroy(propInst);
        if (floatInst != null) Destroy(floatInst);
    }

    // ------------------------------------------------------------------ lazy world (LevelWorlds315)

    int worldStep;
    public bool WorldBuilt => worldStep >= 6;
    public bool WorldIsFor(AtmosphereLook l) =>
        l != null && look != null && (l == look || (!string.IsNullOrEmpty(look.sourceScene) && l.sourceScene == look.sourceScene));
    public void BuildWorldStep()
    {
        if (cam == null) cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;   // may run before Start
        switch (worldStep++)
        {
            case 0: BuildBackdrop(); MakeMaterials(); break;
            case 1: if (islands) BuildTrees(); break;
            case 2: if (islands) BuildHouses(); break;
            case 3: if (islands) BuildCliffs(); break;
            case 4: if (floaters) BuildFloatMeshes(); break;
            case 5: if (floaters) BuildFloaters(); break;
        }
    }
    void BuildWorldNow() { while (!WorldBuilt) BuildWorldStep(); }

    void LateUpdate()
    {
        Vector4 lk = Shader.GetGlobalVector(LookId);
        bool onA = Mathf.Abs(lk.x - Design) < 0.5f, onB = Mathf.Abs(lk.y - Design) < 0.5f;
        OnScreen = onA || onB;
        bool zone = neon != null && neon.ZoneLevel == Design;
        bool here = OnScreen || zone;
        if (!WorldBuilt) { if (!here) return; BuildWorldNow(); }

        UpdateRocks(zone);
        UpdateFog(OnScreen);
        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        if (floatRoot != null && floatRoot.activeSelf != OnScreen) floatRoot.SetActive(OnScreen);
        if (!here) return;
        UpdateGlobals();
        if (OnScreen) UpdateFloaters();
    }

    // ------------------------------------------------------------------ globals

    float Progress()
    {
        if (pathGen == null) return 0f;
        if (profile == null && director != null && director.checkpoints != null && look != null)
            foreach (CheckpointProfile p in director.checkpoints.checkpoints)
                if (p != null && p.look == look) { profile = p; break; }
        if (profile == null) return 0f;
        int L = Mathf.Max(3, pathGen.legsBetweenPortals);
        int start = pathGen.NominalCheckpointLeg(profile.index - 1);
        return Mathf.Clamp01((pathGen.Score - start) / (float)L);
    }

    void UpdateGlobals()
    {
        if (cam == null) return;
        Transform ct = cam.transform;
        Vector3 l = -ct.right * 0.7f + Vector3.up * 0.85f - ct.forward * 0.4f;
        Shader.SetGlobalVector(LightId, l.normalized);
        Vector3 cp = ct.position;
        Shader.SetGlobalVector(WorldId, new Vector4(Progress(), 0f, 0f, 0f));
        // the distance haze starts past the track, wherever the camera sits
        float focus = runner != null ? Mathf.Max(5f, Vector3.Dot(runner.transform.position - cp, ct.forward)) : 60f;
        if (propInst != null) { propInst.SetFloat(FarStartId, focus + 30f); propInst.SetFloat(FarEndId, focus + 220f); }
        if (floatInst != null) { floatInst.SetFloat(FarStartId, focus + 10f); floatInst.SetFloat(FarEndId, focus + floatDepth.y + 30f); }
    }

    // ------------------------------------------------------------------ rocks + fog

    void UpdateRocks(bool zone)
    {
        if (!islands) return;
        if (background == null || originalRocks == null || zone == rocksTk) return;
        rocksTk = zone;
        background.RockTopBuilt -= DressRock;
        if (zone)
        {
            background.RockTopBuilt += DressRock;
            tkRocks.ApplyTo(background);
            if (cliffTemplates != null) { sceneWallPrefabs = background.wallPrefabs; background.wallPrefabs = cliffTemplates; cliffsOn = true; }
            sceneMaxStack = background.wallMaxStack;
            background.wallMaxStack = 1;   // one piece: its feet are rooted far below by the shader (TkProp _RootDepth)
        }
        else
        {
            if (neon == null || !neon.NeonRockLayout) originalRocks.ApplyTo(background);
            if (cliffsOn) { background.wallPrefabs = sceneWallPrefabs; cliffsOn = false; }
            if (sceneMaxStack > 0) { background.wallMaxStack = sceneMaxStack; sceneMaxStack = -1; }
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

    // ------------------------------------------------------------------ backdrop + materials

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("ToyKingdomBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 2f);
        backdropMesh = new Mesh { name = "ToyKingdomQuad" };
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

    void MakeMaterials()
    {
        // run-time copies: the haze distances follow the camera every frame, the assets stay untouched
        if (propMaterial == null) return;
        if (propInst == null)
        {
            // islands keep their colours: a lighter haze than the shader's default (tested 12-12: 0.85 washed them white)
            propInst = new Material(propMaterial) { name = propMaterial.name + " (run)" };
            propInst.SetFloat("_FadeMax", 0.5f);
            propInst.SetFloat("_FadeEnd", 140f);
            propInst.SetFloat("_FarMax", 0.42f);
        }
        if (floatInst == null)
        {
            floatInst = new Material(propMaterial) { name = propMaterial.name + " (floaters)" };
            floatInst.SetFloat("_FarMax", 0.26f);   // 12-12: 0.62 / 0.35 greyed them - they stay bright now
            floatInst.SetFloat("_FadeMax", 0.12f);
        }
    }

    // ------------------------------------------------------------------ dressing the island tops

    /// <summary>Called by PathBackgroundGenerator for every rock top it places while the level is the zone (out of sight).</summary>
    void DressRock(Transform holder, bool wall)
    {
        if (propInst == null || trees == null || holder == null || holder.childCount == 0) return;
        Transform visual = holder.GetChild(0);
        Vector3 hp = holder.position;
        var rng = new System.Random(Mathf.RoundToInt(hp.x * 7.31f) * 73856093 ^ Mathf.RoundToInt(hp.z * 3.17f) * 19349663 ^ Mathf.RoundToInt(hp.y) * 83492791);
        // the shader pulls the island's feet far down: grow the culling bounds with it, so an island whose top is off
        // screen still draws
        var colR = visual.GetComponentInChildren<MeshRenderer>();
        var colF = visual.GetComponentInChildren<MeshFilter>();
        if (colR != null && colF != null && colF.sharedMesh != null)
        {
            Bounds lb = colF.sharedMesh.bounds;
            float sy = Mathf.Max(0.01f, colR.transform.lossyScale.y);
            lb.Encapsulate(new Vector3(lb.center.x, lb.min.y - 240f / sy, lb.center.z));
            colR.localBounds = lb;
        }
        if (!tiersOf.TryGetValue(visual.name, out Tier[] tiers) || tiers.Length == 0) return;
        placed.Clear();
        float yaw = holder.eulerAngles.y;
        bool bridge = visual.name.StartsWith("TkBridge");
        bool castle = visual.name.StartsWith("TkCastle");

        for (int ti = tiers.Length - 1; ti >= 0; ti--)
        {
            bool top = ti == tiers.Length - 1;
            if (top && castle) continue;   // the keep's roof
            Rect hole = top ? default : tiers[ti + 1].r;
            Candidates(visual, tiers[ti], hole, rng);
            if (candidates.Count == 0) continue;
            if (bridge) { int nf = rng.Next(1, 3); for (int i = 0; i < nf; i++) Place(holder, Pick(trees, rng), 1f, 2f, yaw, rng); continue; }
            if (top && !castle)
            {
                // the hero piece first (it needs the room): a house, a castle tower or a windmill, then the trees
                double r = rng.NextDouble();
                if (r < houseChance) Place(holder, r < 0.12 && windmill != null ? windmill : Pick(houses, rng), 1f, 3.6f, yaw, rng);
                if (rng.NextDouble() < 0.35) Place(holder, Pick(houses, rng), 1f, 3.6f, yaw, rng);
                int nt = rng.Next(treesMin, treesMax + 1);
                for (int i = 0; i < nt; i++) Place(holder, Pick(trees, rng), (float)(0.85 + rng.NextDouble() * 0.3), 2.4f, yaw, rng);
                int nf = rng.Next(1, 4);
                for (int i = 0; i < nf; i++) Place(holder, Pick(flowers, rng), 1f, 1.2f, yaw, rng);
            }
            else
            {
                // the ledges round a lower tier: trees, flowers, a little house now and then
                int nl = rng.Next(ledgeMin, ledgeMax + 1);
                for (int i = 0; i < nl; i++)
                {
                    double r = rng.NextDouble();
                    Mesh m = r < 0.15 ? Pick(houses, rng) : (r < 0.7 ? Pick(trees, rng) : Pick(flowers, rng));
                    Place(holder, m, 1f, r < 0.15 ? 3.4f : 2f, yaw, rng);
                }
            }
        }
    }

    static Mesh Pick(Mesh[] list, System.Random rng) => list == null || list.Length == 0 ? null : list[rng.Next(list.Length)];

    /// <summary>World points on a tier's top, off the tier above it (with a margin).</summary>
    void Candidates(Transform visual, Tier tier, Rect hole, System.Random rng)
    {
        candidates.Clear();
        float s = Mathf.Max(0.01f, visual.lossyScale.x);
        float m = 1.6f / s;   // ~1.6 world units from every edge
        Rect r = tier.r;
        if (r.width < m * 2.2f || r.height < m * 2.2f) return;
        Rect hz = hole.width > 0f ? new Rect(hole.xMin - m, hole.yMin - m, hole.width + 2f * m, hole.height + 2f * m) : default;
        for (int i = 0; i < 40; i++)
        {
            float x = Mathf.Lerp(r.xMin + m, r.xMax - m, (float)rng.NextDouble());
            float z = Mathf.Lerp(r.yMin + m, r.yMax - m, (float)rng.NextDouble());
            if (hz.width > 0f && hz.Contains(new Vector2(x, z))) continue;
            candidates.Add(visual.TransformPoint(new Vector3(x, tier.y, z)));
        }
    }

    bool Place(Transform holder, Mesh mesh, float scale, float footprint, float yaw, System.Random rng)
    {
        if (mesh == null) return false;
        float gap = footprint * scale;
        for (int tries = 0; tries < 16 && candidates.Count > 0; tries++)
        {
            Vector3 p = candidates[rng.Next(candidates.Count)];
            bool free = true;
            foreach (Vector3 q in placed)
                if ((new Vector2(p.x - q.x, p.z - q.z)).sqrMagnitude < gap * gap) { free = false; break; }
            if (!free) continue;
            placed.Add(p);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(holder, true);
            go.transform.SetPositionAndRotation(p + Vector3.down * sink, Quaternion.Euler(0f, yaw + 90f * rng.Next(4), 0f));
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = propInst;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ the island templates (template units, ~1 wide)

    Mesh Keep(Mesh m) { madeMeshes.Add(m); return m; }
    static Color L(string hex) => TkBrickKit.L(hex);

    static readonly string[] Strata = { "F2C94C", "F2994A", "56A0E8", "E8D4A0", "9B8CE8", "F28AB8", "4FC3A1", "FFB547" };

    void BuildCliffs()
    {
        if (background == null || propMaterial == null) return;
        cliffRoot = new GameObject("ToyKingdomIslandTemplates");
        cliffRoot.SetActive(false);
        cliffRoot.transform.SetParent(transform, false);
        var rng = new System.Random(31);
        var list = new List<GameObject>();

        // stepped brick mesas: two or three tiers, every tier its own strata colour with bricks of other colours mixed in,
        // green / lime baseplates on top, a blue pond on some
        for (int k = 0; k < 4; k++)
        {
            var kit = new TkBrickKit();
            int nTiers = k % 2 == 0 ? 3 : 2;
            var tiers = new Tier[nTiers];
            float x0 = -0.5f, x1 = 0.5f, z0 = -0.38f - 0.06f * (k % 2), z1 = 0.4f;
            float y = 0f;
            for (int ti = 0; ti < nTiers; ti++)
            {
                float h = ti == 0 ? 0.55f + 0.08f * k : 0.16f + 0.05f * (float)rng.NextDouble();
                Color side = L(Strata[(k * 3 + ti * 2) % Strata.Length]);
                Color top = ti == nTiers - 1 && k == 3 ? L("A6D52C") : L(ti % 2 == 0 ? "4CBA46" : "6CCB4A");
                kit.Alpha = ti == 0 ? 0.42f : 0.25f;
                kit.Box(new Vector3(x0, y, z0), new Vector3(x1, y + h, z1), side, TkBrickKit.KBrick, top, TkBrickKit.KBase);
                kit.Alpha = 0f;
                y += h;
                tiers[ti] = new Tier { r = new Rect(x0, z0, x1 - x0, z1 - z0), y = y };
                if (ti == 0 && k == 1)
                {
                    // a pond of blue tiles on the lower tier
                    float px = x0 + 0.08f, pz = z0 + 0.08f;
                    kit.Box(new Vector3(px, y, pz), new Vector3(px + 0.22f, y + 0.004f, pz + 0.18f), L("2E96EB"), TkBrickKit.KWater);
                }
                // the next tier: smaller, pushed toward a corner
                float shrinkX = 0.14f + 0.08f * (float)rng.NextDouble(), shrinkZ = 0.12f + 0.08f * (float)rng.NextDouble();
                bool left = rng.NextDouble() < 0.5, back = rng.NextDouble() < 0.5;
                if (left) x1 -= shrinkX * 1.4f; else x0 += shrinkX * 1.4f;
                if (back) z1 -= shrinkZ * 1.3f; else z0 += shrinkZ * 1.3f;
                x0 += shrinkX * 0.3f; x1 -= shrinkX * 0.3f; z0 += shrinkZ * 0.3f; z1 -= shrinkZ * 0.3f;
            }
            list.Add(Template("TkMesa" + k, kit, tiers));
        }

        // the castle hill: a stepped mound, a crenellated keep, a tall central tower and four turrets with stepped roofs + flags
        {
            var kit = new TkBrickKit();
            var tiers = new List<Tier>();
            kit.Alpha = 0.3f;
            kit.Box(new Vector3(-0.5f, 0f, -0.45f), new Vector3(0.5f, 0.45f, 0.45f), L("E8D4A0"), TkBrickKit.KBrick, L("4CBA46"), TkBrickKit.KBase);
            tiers.Add(new Tier { r = new Rect(-0.5f, -0.45f, 1f, 0.9f), y = 0.45f });
            kit.Alpha = 0.15f;
            kit.Box(new Vector3(-0.36f, 0.45f, -0.32f), new Vector3(0.36f, 0.58f, 0.32f), L("F2C94C"), TkBrickKit.KBrick, L("6CCB4A"), TkBrickKit.KBase);
            tiers.Add(new Tier { r = new Rect(-0.36f, -0.32f, 0.72f, 0.64f), y = 0.58f });
            kit.Alpha = 0f;
            Color wall = L("F0D38C"), wallD = L("D9B46A"), roofR = L("E3242B"), roofB = L("2E74E6");
            float ky = 0.58f, kh = 0.2f;
            kit.Box(new Vector3(-0.26f, ky, -0.22f), new Vector3(0.26f, ky + kh, 0.22f), wall, TkBrickKit.KBrick, wallD, TkBrickKit.KBase);
            tiers.Add(new Tier { r = new Rect(-0.26f, -0.22f, 0.52f, 0.44f), y = ky + kh });   // the keep: never dressed, it is the terrace's hole
            // crenels along the keep's top edge
            for (int i = 0; i < 7; i++)
            {
                float x = -0.24f + i * 0.08f;
                kit.Box(new Vector3(x, ky + kh, -0.22f), new Vector3(x + 0.035f, ky + kh + 0.035f, -0.19f), wall, TkBrickKit.KPlain);
                kit.Box(new Vector3(x, ky + kh, 0.19f), new Vector3(x + 0.035f, ky + kh + 0.035f, 0.22f), wall, TkBrickKit.KPlain);
            }
            // the gate
            kit.Box(new Vector3(-0.05f, ky, -0.226f), new Vector3(0.05f, ky + 0.11f, -0.22f), L("6A4028"), TkBrickKit.KWood);
            // the central tower + four corner turrets
            Turret(kit, 0f, 0f, ky + kh, 0.075f, 0.42f, roofR, wall);
            Turret(kit, -0.23f, -0.19f, ky, 0.05f, 0.34f, roofB, wall);
            Turret(kit, 0.23f, -0.19f, ky, 0.05f, 0.34f, roofR, wall);
            Turret(kit, -0.23f, 0.19f, ky, 0.05f, 0.3f, roofR, wall);
            Turret(kit, 0.23f, 0.19f, ky, 0.05f, 0.3f, roofB, wall);
            list.Add(Template("TkCastle0", kit, tiers.ToArray()));
        }

        // the golden gate brick bridge between two brick piers, blue water under it
        {
            var kit = new TkBrickKit();
            Color orange = L("EC5C2E"), orangeD = L("BA3C24");
            var tiers = new Tier[2];
            for (int e = 0; e < 2; e++)
            {
                float sx = e == 0 ? -1f : 1f;
                float xa = sx < 0f ? -0.5f : 0.36f, xb = sx < 0f ? -0.36f : 0.5f;
                kit.Alpha = 0.35f;
                kit.Box(new Vector3(xa, 0f, -0.13f), new Vector3(xb, 0.56f, 0.13f), L(e == 0 ? "E8D4A0" : "F2C94C"), TkBrickKit.KBrick, L("4CBA46"), TkBrickKit.KBase);
                kit.Alpha = 0f;
                tiers[e] = new Tier { r = new Rect(xa, -0.13f, xb - xa, 0.26f), y = 0.56f };
            }
            kit.Box(new Vector3(-0.37f, 0.02f, -0.11f), new Vector3(0.37f, 0.03f, 0.11f), L("2E96EB"), TkBrickKit.KWater);
            // the deck
            kit.Box(new Vector3(-0.38f, 0.52f, -0.055f), new Vector3(0.38f, 0.56f, 0.055f), orangeD, TkBrickKit.KPlain, L("8E969E"), TkBrickKit.KPlain, true);
            // the towers: two legs each, three cross beams, a cap
            foreach (float tx in new[] { -0.2f, 0.2f })
            {
                foreach (float tz in new[] { -0.05f, 0.05f })
                    kit.Box(new Vector3(tx - 0.014f, 0f, tz - 0.012f), new Vector3(tx + 0.014f, 0.98f, tz + 0.012f), orange, TkBrickKit.KPlain);
                foreach (float by in new[] { 0.66f, 0.8f, 0.93f })
                    kit.Box(new Vector3(tx - 0.016f, by, -0.06f), new Vector3(tx + 0.016f, by + 0.025f, 0.06f), orange, TkBrickKit.KPlain);
                kit.Box(new Vector3(tx - 0.02f, 0.98f, -0.065f), new Vector3(tx + 0.02f, 1.0f, 0.065f), orangeD, TkBrickKit.KPlain);
            }
            // the main cables: brick steps from the piers up to the towers and down to mid span, hangers to the deck
            foreach (float cz in new[] { -0.05f, 0.05f })
            {
                const int steps = 38;
                for (int i = 0; i < steps; i++)
                {
                    float xa = -0.38f + i * 0.76f / steps, xb = xa + 0.76f / steps;
                    float xm = (xa + xb) * 0.5f, ax = Mathf.Abs(xm);
                    float cy = ax < 0.2f ? 0.6f + 0.36f * (ax / 0.2f) * (ax / 0.2f) : 0.96f - (ax - 0.2f) / 0.18f * 0.38f;
                    cy = Mathf.Round(cy / 0.02f) * 0.02f;
                    kit.Box(new Vector3(xa, cy - 0.008f, cz - 0.006f), new Vector3(xb, cy + 0.008f, cz + 0.006f), orange, TkBrickKit.KPlain);
                    if (i % 2 == 0 && cy > 0.58f) kit.Box(new Vector3(xm - 0.002f, 0.56f, cz - 0.002f), new Vector3(xm + 0.002f, cy, cz + 0.002f), orangeD, TkBrickKit.KPlain);
                }
            }
            list.Add(Template("TkBridge0", kit, tiers));
        }

        // the generator picks evenly from the list: each mesa twice, the castle hill and the bridge once (1 in 5 each)
        var all = new List<GameObject>();
        for (int i = 0; i < 4; i++) { all.Add(list[i]); all.Add(list[i]); }
        all.Add(list[4]); all.Add(list[5]);
        cliffTemplates = all.ToArray();
    }

    GameObject Template(string name, TkBrickKit kit, Tier[] tiers)
    {
        tiersOf[name + "(Clone)"] = tiers;
        tiersOf[name] = tiers;
        var go = new GameObject(name);
        go.transform.SetParent(cliffRoot.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = Keep(kit.Build(name, true));
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = propInst != null ? propInst : propMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    /// <summary>A round-ish castle turret in template units: square brick body, a crenel ring, a stepped roof, a flag.</summary>
    static void Turret(TkBrickKit kit, float x, float z, float y0, float r, float h, Color roof, Color wall)
    {
        kit.Box(new Vector3(x - r, y0, z - r), new Vector3(x + r, y0 + h, z + r), wall, TkBrickKit.KBrick, wall, TkBrickKit.KPlain);
        float y = y0 + h;
        kit.Box(new Vector3(x - r * 1.18f, y, z - r * 1.18f), new Vector3(x + r * 1.18f, y + 0.02f, z + r * 1.18f), wall, TkBrickKit.KPlain);
        for (int k = 0; k < 4; k++)
        {
            float w = r * (1.15f - k * 0.27f);
            kit.Box(new Vector3(x - w, y + 0.02f + k * 0.035f, z - w), new Vector3(x + w, y + 0.02f + (k + 1) * 0.035f, z + w), roof * (1f - k * 0.04f), TkBrickKit.KPlain);
        }
        float py = y + 0.02f + 4 * 0.035f;
        kit.Box(new Vector3(x - 0.003f, py, z - 0.003f), new Vector3(x + 0.003f, py + 0.12f, z + 0.003f), L("8A8F98"), TkBrickKit.KPlain);
        kit.FlagGrade = true; kit.FlagX0 = x; kit.FlagLen = 0.07f;
        kit.Box(new Vector3(x, py + 0.07f, z - 0.002f), new Vector3(x + 0.07f, py + 0.115f, z + 0.002f), L("FFCB1F"), TkBrickKit.KFlag);
        kit.FlagGrade = false;
    }

    // ------------------------------------------------------------------ the props (world units, base at y = 0)

    void BuildTrees()
    {
        if (trees != null) return;
        var rng = new System.Random(19);
        string[][] crowns =
        {
            new[] { "35B24C", "FF8A22", "FFCB1F", "2E74E6", "E3242B" },   // the reference's many-coloured crowns
            new[] { "35B24C", "1F8A4C", "A6D52C" },                       // greens
            new[] { "FF8A22", "FFCB1F", "35B24C", "F27DB6" },             // autumn + pink
        };
        var list = new List<Mesh>();
        // stacked-block crowns on a brown trunk (the reference's trees)
        for (int k = 0; k < 4; k++)
        {
            var kit = new TkBrickKit();
            string[] pal = crowns[k % crowns.Length];
            float th = 1.8f + 0.6f * (k % 2);
            kit.Box(new Vector3(-0.25f, 0f, -0.25f), new Vector3(0.25f, th, 0.25f), L("7A4A2A"), TkBrickKit.KWood);
            kit.Box(new Vector3(0.25f, th * 0.6f, -0.12f), new Vector3(0.75f, th * 0.6f + 0.3f, 0.12f), L("7A4A2A"), TkBrickKit.KWood);
            float y = th - 0.2f;
            float[] ws = { 1.5f, 1.25f, 0.9f, 0.5f };
            int courses = 3 + (k % 2);
            for (int c = 0; c < courses; c++)
            {
                float w = ws[c] + 0.25f * (float)rng.NextDouble();
                float ox = (float)(rng.NextDouble() - 0.5) * 0.3f, oz = (float)(rng.NextDouble() - 0.5) * 0.3f;
                // two or three blocks side by side, each its colour
                int blocks = c == courses - 1 ? 1 : 2 + rng.Next(2);
                float bw = 2f * w / blocks;
                for (int b = 0; b < blocks; b++)
                {
                    float bx0 = ox - w + b * bw, bx1 = bx0 + bw;
                    Color col = L(pal[rng.Next(pal.Length)]);
                    kit.Box(new Vector3(bx0, y, oz - w * 0.85f), new Vector3(bx1, y + TkBrickKit.BrickH, oz + w * 0.85f), col, TkBrickKit.KPlain);
                    // studs on what the next course leaves open
                    float nw = c + 1 < courses ? ws[c + 1] : 0f;
                    Rect hole = nw > 0f ? new Rect(ox - nw, oz - nw * 0.85f, 2f * nw, 1.7f * nw) : default;
                    kit.Studs(bx0, bx1, oz - w * 0.85f, oz + w * 0.85f, y + TkBrickKit.BrickH, col, hole, TkBrickKit.Pitch, 10);
                }
                y += TkBrickKit.BrickH;
            }
            list.Add(Keep(kit.Build("TkTree" + k)));
        }
        // a lollipop tree: a stepped ball of green plates
        {
            var kit = new TkBrickKit();
            kit.Box(new Vector3(-0.2f, 0f, -0.2f), new Vector3(0.2f, 1.6f, 0.2f), L("7A4A2A"), TkBrickKit.KWood);
            float[] ws = { 0.7f, 1.1f, 1.25f, 1.15f, 0.85f, 0.45f };
            float y = 1.4f;
            for (int c = 0; c < ws.Length; c++)
            {
                Color col = L(c % 2 == 0 ? "35B24C" : "4CC25A");
                kit.Box(new Vector3(-ws[c], y, -ws[c]), new Vector3(ws[c], y + 0.4f, ws[c]), col, TkBrickKit.KPlain);
                float nw = c + 1 < ws.Length ? ws[c + 1] : 0f;
                if (nw < ws[c]) kit.Studs(-ws[c], ws[c], -ws[c], ws[c], y + 0.4f, col, nw > 0f ? new Rect(-nw, -nw, 2f * nw, 2f * nw) : default, TkBrickKit.Pitch, 12);
                y += 0.4f;
            }
            list.Add(Keep(kit.Build("TkTreeBall")));
        }
        // a stepped pine
        {
            var kit = new TkBrickKit();
            kit.Box(new Vector3(-0.2f, 0f, -0.2f), new Vector3(0.2f, 0.8f, 0.2f), L("7A4A2A"), TkBrickKit.KWood);
            float[] ws = { 1.3f, 1.05f, 0.8f, 0.55f, 0.3f };
            float y = 0.6f;
            for (int c = 0; c < ws.Length; c++)
            {
                Color col = L(c % 2 == 0 ? "1F8A4C" : "2BA058");
                kit.Box(new Vector3(-ws[c], y, -ws[c]), new Vector3(ws[c], y + 0.6f, ws[c]), col, TkBrickKit.KPlain);
                float nw = c + 1 < ws.Length ? ws[c + 1] : 0f;
                kit.Studs(-ws[c], ws[c], -ws[c], ws[c], y + 0.6f, col, nw > 0f ? new Rect(-nw, -nw, 2f * nw, 2f * nw) : default, TkBrickKit.Pitch, 12);
                y += 0.6f;
            }
            list.Add(Keep(kit.Build("TkPine")));
        }
        trees = list.ToArray();

        // flowers: a hedge block with round flowers, a patch of single flowers
        var fl = new List<Mesh>();
        {
            var kit = new TkBrickKit();
            kit.Box(new Vector3(-0.75f, 0f, -0.5f), new Vector3(0.75f, 0.6f, 0.5f), L("35B24C"), TkBrickKit.KPlain);
            string[] fc = { "FFCB1F", "F6F6F2", "F27DB6", "E3242B" };
            int i = 0;
            for (float x = -0.5f; x <= 0.51f; x += 0.5f)
                for (float z = -0.25f; z <= 0.26f; z += 0.5f)
                {
                    Color col = L(fc[i++ % fc.Length]);
                    kit.Stud(new Vector3(x, 0.6f, z), col, 0.2f, 0.12f);
                    kit.Stud(new Vector3(x, 0.72f, z), L("FFB020"), 0.07f, 0.03f);
                }
            fl.Add(Keep(kit.Build("TkHedge")));
        }
        {
            var kit = new TkBrickKit();
            kit.Box(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0.2f, 0.5f), L("4CBA46"), TkBrickKit.KPlain);
            string[] fc = { "F27DB6", "FFCB1F", "F6F6F2", "2FB8EA" };
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -0.25f : 0.25f), z = (i < 2 ? -0.25f : 0.25f);
                kit.Box(new Vector3(x - 0.03f, 0.2f, z - 0.03f), new Vector3(x + 0.03f, 0.55f, z + 0.03f), L("2BA058"), TkBrickKit.KPlain);
                kit.Stud(new Vector3(x, 0.55f, z), L(fc[i]), 0.17f, 0.08f);
            }
            fl.Add(Keep(kit.Build("TkFlowers")));
        }
        flowers = fl.ToArray();
    }

    void BuildHouses()
    {
        if (houses != null) return;
        var list = new List<Mesh>();
        string[] walls = { "F6F6F2", "FFD84A", "8FD0F2", "FFB0CC", "F2C94C" };
        string[] roofs = { "E3242B", "2E74E6", "35B24C", "FF8A22", "7E5AE0" };
        // cottages: brick walls, windows, a door, a stepped gable roof with studs, a chimney
        for (int k = 0; k < 3; k++)
        {
            var kit = new TkBrickKit();
            Color wall = L(walls[k]), roof = L(roofs[k]);
            float hx = 1.5f, hz = 1.25f, wh = 2.4f;
            kit.Alpha = 0f;
            kit.Box(new Vector3(-hx, 0f, -hz), new Vector3(hx, wh, hz), wall, TkBrickKit.KBrick);
            Windows(kit, hx, hz, 1.4f, k);
            kit.Box(new Vector3(-0.35f, 0f, -hz - 0.04f), new Vector3(0.35f, 1.25f, -hz), L("7A4A2A"), TkBrickKit.KWood);
            kit.Stud(new Vector3(0.2f, 0.6f, -hz - 0.04f), L("FFCB1F"), 0.06f, 0.02f);
            float y = wh;
            float[] zs = { hz + 0.15f, hz * 0.62f, hz * 0.25f };
            for (int c = 0; c < 3; c++)
            {
                kit.Box(new Vector3(-hx - 0.15f, y, -zs[c]), new Vector3(hx + 0.15f, y + 0.4f, zs[c]), roof * (1f - c * 0.05f), TkBrickKit.KPlain);
                float nz = c < 2 ? zs[c + 1] : 0f;
                kit.Studs(-hx - 0.15f, hx + 0.15f, -zs[c], zs[c], y + 0.4f, roof, nz > 0f ? new Rect(-hx - 0.2f, -nz, 2f * hx + 0.4f, 2f * nz) : default, TkBrickKit.Pitch, 14);
                y += 0.4f;
            }
            kit.Box(new Vector3(hx * 0.45f, wh + 0.4f, 0.1f), new Vector3(hx * 0.45f + 0.5f, wh + 1.7f, 0.6f), L(k == 1 ? "F6F6F2" : "E3242B"), TkBrickKit.KBrick);
            kit.Studs(hx * 0.45f, hx * 0.45f + 0.5f, 0.1f, 0.6f, wh + 1.7f, L("8A8F98"), default, TkBrickKit.Pitch, 2);
            list.Add(Keep(kit.Build("TkCottage" + k)));
        }
        // a town house: two floors, a flat roof plate with studs and a little rooftop garden
        {
            var kit = new TkBrickKit();
            Color wall = L("FF9ECF"), trim = L("F6F6F2");
            float hx = 1.1f, hz = 1.1f, wh = 3.6f;
            kit.Box(new Vector3(-hx, 0f, -hz), new Vector3(hx, wh, hz), wall, TkBrickKit.KBrick);
            Windows(kit, hx, hz, 1.1f, 3);
            Windows(kit, hx, hz, 2.6f, 4);
            kit.Box(new Vector3(-0.3f, 0f, -hz - 0.04f), new Vector3(0.3f, 1.1f, -hz), L("2E74E6"), TkBrickKit.KWood);
            kit.Box(new Vector3(-hx - 0.15f, wh, -hz - 0.15f), new Vector3(hx + 0.15f, wh + 0.2f, hz + 0.15f), trim, TkBrickKit.KPlain);
            kit.Studs(-hx - 0.15f, hx + 0.15f, -hz - 0.15f, hz + 0.15f, wh + 0.2f, trim, new Rect(-0.6f, -0.6f, 1.2f, 1.2f), TkBrickKit.Pitch, 16);
            kit.Box(new Vector3(-0.5f, wh + 0.2f, -0.5f), new Vector3(0.5f, wh + 0.6f, 0.5f), L("35B24C"), TkBrickKit.KPlain);
            kit.Stud(new Vector3(-0.25f, wh + 0.6f, -0.25f), L("FFCB1F"), 0.18f, 0.1f);
            kit.Stud(new Vector3(0.25f, wh + 0.6f, 0.25f), L("F27DB6"), 0.18f, 0.1f);
            list.Add(Keep(kit.Build("TkTownHouse")));
        }
        // a castle tower: tan bricks, crenels, a stepped roof, a waving flag
        {
            var kit = new TkBrickKit();
            Color wall = L("F0D38C"), roof = L("2E74E6");
            float r = 1.0f, h = 5.0f;
            kit.Box(new Vector3(-r, 0f, -r), new Vector3(r, h, r), wall, TkBrickKit.KBrick);
            kit.Box(new Vector3(-0.25f, 2.6f, -r - 0.04f), new Vector3(0.25f, 3.3f, -r), L("4A3A40"), TkBrickKit.KPlain);
            kit.Box(new Vector3(-r - 0.2f, h, -r - 0.2f), new Vector3(r + 0.2f, h + 0.2f, r + 0.2f), wall, TkBrickKit.KPlain);
            for (int i = 0; i < 4; i++)
            {
                float a = -r - 0.2f + i * (2f * r + 0.4f - 0.4f) / 3f;
                kit.Brick(a, h + 0.2f, -r - 0.2f, a + 0.4f, h + 0.8f, -r + 0.2f, wall);
                kit.Brick(a, h + 0.2f, r - 0.2f, a + 0.4f, h + 0.8f, r + 0.2f, wall);
            }
            float y = h + 0.2f;
            float[] ws = { 0.95f, 0.7f, 0.45f, 0.2f };
            for (int c = 0; c < ws.Length; c++)
            {
                kit.Box(new Vector3(-ws[c], y, -ws[c]), new Vector3(ws[c], y + 0.6f, ws[c]), roof * (1f - c * 0.05f), TkBrickKit.KPlain);
                y += 0.6f;
            }
            kit.Box(new Vector3(-0.04f, y, -0.04f), new Vector3(0.04f, y + 1.3f, 0.04f), L("8A8F98"), TkBrickKit.KPlain);
            kit.FlagGrade = true; kit.FlagX0 = 0f; kit.FlagLen = 0.9f;
            kit.Box(new Vector3(0.04f, y + 0.7f, -0.02f), new Vector3(0.94f, y + 1.25f, 0.02f), L("E3242B"), TkBrickKit.KFlag);
            kit.FlagGrade = false;
            list.Add(Keep(kit.Build("TkTower")));
        }
        houses = list.ToArray();

        // the windmill: a white brick tower, a red cap, four sails turning slowly round the hub
        {
            var kit = new TkBrickKit();
            Color white = L("F6F6F2");
            kit.Box(new Vector3(-1f, 0f, -1f), new Vector3(1f, 2.4f, 1f), white, TkBrickKit.KBrick);
            kit.Box(new Vector3(-0.8f, 2.4f, -0.8f), new Vector3(0.8f, 4.2f, 0.8f), white, TkBrickKit.KBrick);
            kit.Box(new Vector3(-0.35f, 0f, -1.04f), new Vector3(0.35f, 1.1f, -1f), L("7A4A2A"), TkBrickKit.KWood);
            kit.Box(new Vector3(-0.95f, 4.2f, -0.95f), new Vector3(0.95f, 4.6f, 0.95f), L("E3242B"), TkBrickKit.KPlain);
            kit.Box(new Vector3(-0.6f, 4.6f, -0.6f), new Vector3(0.6f, 5.0f, 0.6f), L("E3242B"), TkBrickKit.KPlain);
            kit.Studs(-0.6f, 0.6f, -0.6f, 0.6f, 5.0f, L("E3242B"), default, TkBrickKit.Pitch, 4);
            Vector3 hub = new Vector3(0f, 3.8f, -0.9f);
            kit.Pivot = new Vector4(hub.x, hub.y, 0f, 0.45f);
            for (int s = 0; s < 4; s++)
            {
                Quaternion q = Quaternion.Euler(0f, 0f, s * 90f);
                // each sail: a spar + a lattice plate (axis-aligned boxes rotated into place by corners)
                Vector3 a = hub + q * new Vector3(0f, 0.2f, 0f), b = hub + q * new Vector3(0f, 2.6f, 0f);
                Vector3 side = q * Vector3.right;
                SailPlate(kit, a, b, side, 0.08f, L("8A6A4A"));
                SailPlate(kit, a + side * 0.12f + (b - a).normalized * 0.4f, b + side * 0.12f, side, 0.5f, L("F6F6F2"));
            }
            kit.Pivot = Vector4.zero;
            kit.Box(new Vector3(-0.18f, 3.62f, -1.0f), new Vector3(0.18f, 3.98f, -0.82f), L("7A4A2A"), TkBrickKit.KWood);
            windmill = Keep(kit.Build("TkWindmill"));
        }
    }

    /// <summary>A flat sail panel from a to b, width w along `side`, a little in front of the hub (kind 6: it turns).</summary>
    static void SailPlate(TkBrickKit kit, Vector3 a, Vector3 b, Vector3 side, float w, Color col)
    {
        Vector3 f = Vector3.back * 0.04f;
        Vector3 p0 = a + f, p1 = b + f, p2 = b + side * w + f, p3 = a + side * w + f;
        kit.Quad(p0, p1, p2, p3, Vector3.back, col, TkBrickKit.KSail);
    }

    /// <summary>Windows round a box house at height y: white frames, blue glass (pattern by k).</summary>
    static void Windows(TkBrickKit kit, float hx, float hz, float y, int k)
    {
        Color frame = L("F6F6F2"), glass = L("8FD0F2");
        float[] xs = k % 2 == 0 ? new[] { -0.85f, 0.85f } : new[] { -0.55f, 0.55f };
        foreach (float x in xs)
        {
            if (Mathf.Abs(x) + 0.35f > hx) continue;
            kit.Box(new Vector3(x - 0.34f, y - 0.36f, -hz - 0.05f), new Vector3(x + 0.34f, y + 0.36f, -hz), frame, TkBrickKit.KPlain);
            kit.Box(new Vector3(x - 0.25f, y - 0.27f, -hz - 0.06f), new Vector3(x + 0.25f, y + 0.27f, -hz - 0.05f), glass, TkBrickKit.KGlass);
            kit.Box(new Vector3(x - 0.34f, y - 0.36f, hz), new Vector3(x + 0.34f, y + 0.36f, hz + 0.05f), frame, TkBrickKit.KPlain);
            kit.Box(new Vector3(x - 0.25f, y - 0.27f, hz + 0.05f), new Vector3(x + 0.25f, y + 0.27f, hz + 0.06f), glass, TkBrickKit.KGlass);
        }
        foreach (float sx in new[] { -1f, 1f })
        {
            float x = sx * (hx + 0.025f);
            kit.Box(new Vector3(x - 0.025f, y - 0.36f, -0.34f), new Vector3(x + 0.025f, y + 0.36f, 0.34f), frame, TkBrickKit.KPlain);
            kit.Box(new Vector3(x - 0.035f, y - 0.27f, -0.25f), new Vector3(x + 0.035f, y + 0.27f, 0.25f), glass, TkBrickKit.KGlass);
        }
    }

    // ------------------------------------------------------------------ floating bricks + brick clouds

    // bright toy colours only (no white: pale bricks read as grey slabs in the haze)
    static readonly string[] FloatColours = { "E3242B", "FFCB1F", "2E74E6", "35B24C", "FF8A22", "2FB8EA", "F27DB6", "8A5CE6", "A6D62C" };

    void BuildFloatMeshes()
    {
        if (floatBricks != null) return;
        var list = new List<Mesh>();
        // 2x4, 2x2 and 1x2 bricks with their studs and an open bottom ring, in eight colours
        Vector2[] sizes = { new Vector2(2f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f) };
        foreach (string hex in FloatColours)
            foreach (Vector2 s in sizes)
            {
                var kit = new TkBrickKit();
                Color col = L(hex);
                kit.Box(new Vector3(-s.x * 0.5f, -0.3f, -s.y * 0.5f), new Vector3(s.x * 0.5f, 0.3f, s.y * 0.5f), col, TkBrickKit.KPlain, col, TkBrickKit.KPlain, true);
                kit.Studs(-s.x * 0.5f, s.x * 0.5f, -s.y * 0.5f, s.y * 0.5f, 0.3f, col, default, TkBrickKit.Pitch, 8);
                list.Add(Keep(kit.Build("TkFloat_" + hex + "_" + s.x + "x" + s.y)));
            }
        floatBricks = list.ToArray();
        // brick stacks (12-12: the white brick clouds read as big pale slabs - the user wanted colour): 3-4 bricks, each its
        // own bright colour, every one turned a quarter and nudged off the one under it, studs where nothing sits on them
        var cl = new List<Mesh>();
        var rng = new System.Random(5);
        for (int k = 0; k < 4; k++)
        {
            var kit = new TkBrickKit();
            int n = 3 + (k % 2);
            var foot = new Rect[n];
            var cols = new Color[n];
            int last = -1;
            for (int b = 0; b < n; b++)
            {
                bool turned = (b + k) % 2 == 1;
                float w = turned ? 1f : 2f, d = turned ? 2f : 1f;
                if (b == n - 1 && k >= 2) { w = 1f; d = 1f; }                      // a 2x2 on top of some
                float nx = b == 0 ? 0f : (float)(rng.NextDouble() - 0.5) * 0.9f;   // stays over the brick below
                float nz = b == 0 ? 0f : (float)(rng.NextDouble() - 0.5) * 0.9f;
                foot[b] = new Rect(nx - w * 0.5f, nz - d * 0.5f, w, d);
                int ci;
                do ci = rng.Next(FloatColours.Length); while (ci == last);
                last = ci;
                cols[b] = L(FloatColours[ci]);
            }
            for (int b = 0; b < n; b++)
            {
                Rect r = foot[b];
                float y0 = b * TkBrickKit.BrickH, y1 = y0 + TkBrickKit.BrickH;
                kit.Box(new Vector3(r.xMin, y0, r.yMin), new Vector3(r.xMax, y1, r.yMax), cols[b], TkBrickKit.KPlain, cols[b], TkBrickKit.KPlain, b == 0);
                kit.Studs(r.xMin, r.xMax, r.yMin, r.yMax, y1, cols[b], b < n - 1 ? foot[b + 1] : default, TkBrickKit.Pitch, 16);
            }
            cl.Add(Keep(kit.Build("TkStack" + k)));
        }
        clouds = cl.ToArray();
    }

    void BuildFloaters()
    {
        if (floatRoot != null || floatBricks == null || floatInst == null) return;
        floatRoot = new GameObject("ToyKingdomFloaters");
        floatRoot.transform.SetParent(transform, false);
        floatRoot.SetActive(false);
        for (int i = 0; i < floatCount + cloudCount; i++)
        {
            bool cloud = i >= floatCount;
            Mesh m = cloud ? clouds[i % clouds.Length] : floatBricks[floatRng.Next(floatBricks.Length)];
            var go = new GameObject(m.name);
            go.transform.SetParent(floatRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = floatInst;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var f = new Floater { tr = go.transform, cloud = cloud, rad = m.bounds.extents.magnitude + m.bounds.center.magnitude };
            floats.Add(f);
            Respawn(f, true);
        }
    }

    /// <summary>
    /// Puts a floater somewhere behind the track: anywhere in view at the start, otherwise just off screen. Never where the
    /// track is on screen (12-12, user: floating bricks between the legs made the track hard to read) - a few tries, and
    /// if none is clear it stays hidden and tries again next frame.
    /// </summary>
    void Respawn(Floater f, bool anywhere)
    {
        if (cam == null) return;
        Transform ct = cam.transform;
        float R() => (float)floatRng.NextDouble();
        float focus = runner != null ? Mathf.Max(5f, Vector3.Dot(runner.transform.position - ct.position, ct.forward)) : 60f;
        float depth = focus + Mathf.Lerp(floatDepth.x, floatDepth.y, R()) * (f.cloud ? 1.2f : 1f);
        float halfH = cam.orthographic ? cam.orthographicSize : Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * depth;
        float asp = Mathf.Max(0.3f, cam.aspect);
        float halfW = halfH * asp;
        f.scale = f.cloud ? Mathf.Lerp(1.6f, 2.6f, R()) : Mathf.Lerp(floatScale.x, floatScale.y, R());
        float rad = f.rad * f.scale / Mathf.Max(2f * halfH, 1e-3f);
        float vx = 0f, vy = 0f;
        bool clear = false;
        for (int tries = 0; tries < 6 && !clear; tries++)
        {
            if (anywhere) { vx = Mathf.Lerp(-1.1f, 1.1f, R()); vy = Mathf.Lerp(-1f, 1.1f, R()); }
            else
            {
                // just past an edge, so it drifts or is panned in
                int edge = floatRng.Next(4);
                vx = edge < 2 ? (edge == 0 ? -1.25f : 1.25f) : Mathf.Lerp(-1.1f, 1.1f, R());
                vy = edge >= 2 ? (edge == 2 ? -1.2f : 1.25f) : Mathf.Lerp(-1f, 1.1f, R());
            }
            if (f.cloud) vy = Mathf.Abs(vy) * 0.8f + 0.25f;   // clouds keep to the upper half
            var sp = new Vector2((0.5f + 0.5f * vx) * asp, 0.5f + 0.5f * vy);
            clear = ClearOfTrack(sp, rad) && ClearOfFloaters(f, sp, rad, asp);
        }
        Vector3 p = ct.position + ct.forward * depth + ct.right * (vx * halfW) + ct.up * (vy * halfH);
        f.tr.position = p;
        f.tr.rotation = f.cloud ? Quaternion.Euler(0f, R() * 360f, 0f) : Random.rotationUniform;
        f.grow = 0f;
        f.leaving = !clear;
        if (!clear) f.wait = Time.time + 0.5f;   // nowhere clear: hidden, tries again in a moment
        f.tr.localScale = Vector3.one * 0.001f;
        Vector3 dir = new Vector3(R() - 0.5f, (R() - 0.5f) * 0.4f, R() - 0.5f).normalized;
        f.vel = dir * floatSpeed * Mathf.Lerp(0.5f, 1.4f, R()) * (f.cloud ? 0.6f : 1f);
        f.spin = f.cloud ? new Vector3(0f, (R() - 0.5f) * 2f, 0f) : new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized * floatSpin * Mathf.Lerp(0.5f, 1.5f, R());
    }

    /// <summary>
    /// True when a floater at screen point p (radius r) keeps apart from the others: with the track's band kept clear they
    /// would otherwise all pile into the one free corner.
    /// </summary>
    bool ClearOfFloaters(Floater self, Vector2 p, float r, float asp)
    {
        for (int i = 0; i < floats.Count; i++)
        {
            Floater o = floats[i];
            if (o == self || o.tr == null || o.leaving) continue;
            Vector3 vp = cam.WorldToViewportPoint(o.tr.position);
            if (vp.z < 1f) continue;
            float halfH = cam.orthographic ? cam.orthographicSize : Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * vp.z;
            float need = r + o.rad * o.scale / Mathf.Max(2f * halfH, 1e-3f) + 0.04f;
            if ((new Vector2(vp.x * asp, vp.y) - p).sqrMagnitude < need * need) return false;
        }
        return true;
    }

    /// <summary>The held track's centre line (every leg still laid, behind and ahead) projected on screen this frame.</summary>
    void RefreshTrackOnScreen()
    {
        trackScrCount = 0;
        if (pathGen == null || cam == null) return;
        int n = Mathf.Min(pathGen.BuildCentreLine(), trackScr.Length);
        float asp = Mathf.Max(0.3f, cam.aspect);
        for (int i = 0; i < n; i++)
        {
            Vector3 vp = cam.WorldToViewportPoint(pathGen.CentrePts[i]);
            trackIn[i] = vp.z > 0.5f;
            trackScr[i] = new Vector2(vp.x * asp, vp.y);
        }
        trackScrCount = n;
        Transform ct = cam.transform;
        float depth = runner != null ? Mathf.Max(5f, Vector3.Dot(runner.transform.position - ct.position, ct.forward)) : 60f;
        float halfH = cam.orthographic ? cam.orthographicSize : Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * depth;
        trackHalf = 0.6f / Mathf.Max(2f * halfH, 1e-3f);
    }

    /// <summary>True when a floater at screen point p (viewport, x times the aspect) of screen radius r keeps clear of the track.</summary>
    bool ClearOfTrack(Vector2 p, float r)
    {
        float need = trackClearance + trackHalf + r;
        float need2 = need * need;
        for (int i = 1; i < trackScrCount; i++)
        {
            if (!trackIn[i] || !trackIn[i - 1]) continue;
            Vector2 a = trackScr[i - 1], b = trackScr[i];
            // quick reject: the segment's box, grown by the clearance, misses the point
            if (p.x < Mathf.Min(a.x, b.x) - need || p.x > Mathf.Max(a.x, b.x) + need ||
                p.y < Mathf.Min(a.y, b.y) - need || p.y > Mathf.Max(a.y, b.y) + need) continue;
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
            if ((a + ab * t - p).sqrMagnitude < need2) return false;
        }
        return true;
    }

    void UpdateFloaters()
    {
        if (cam == null || floats.Count == 0) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        RefreshTrackOnScreen();
        float asp = Mathf.Max(0.3f, cam.aspect);
        int half = Time.frameCount & 1;
        for (int i = 0; i < floats.Count; i++)
        {
            Floater f = floats[i];
            if (f.tr == null) continue;
            f.tr.position += f.vel * dt;
            f.tr.Rotate(f.spin * dt, Space.World);
            Vector3 vp = cam.WorldToViewportPoint(f.tr.position);
            if (vp.z < 1f || vp.x < -0.45f || vp.x > 1.45f || vp.y < -0.45f || vp.y > 1.45f) { Respawn(f, false); continue; }
            // never between or over the legs: one the track comes near (a turn swings the view, new legs are laid) shrinks
            // away quickly and comes back somewhere clear (half the floaters checked each frame)
            if (!f.leaving && (i & 1) == half)
            {
                float halfH = cam.orthographic ? cam.orthographicSize : Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * vp.z;
                if (!ClearOfTrack(new Vector2(vp.x * asp, vp.y), f.rad * f.scale / Mathf.Max(2f * halfH, 1e-3f))) f.leaving = true;
            }
            if (f.leaving)
            {
                f.grow = Mathf.Max(0f, f.grow - dt * 2.5f);
                if (f.grow <= 0f) { if (Time.time >= f.wait) Respawn(f, false); continue; }
            }
            else if (f.grow < 1f) f.grow = Mathf.Min(1f, f.grow + dt * 0.6f);
            else continue;
            float g = f.grow * f.grow * (3f - 2f * f.grow);
            f.tr.localScale = Vector3.one * Mathf.Max(0.001f, f.scale * g);
        }
    }
}
