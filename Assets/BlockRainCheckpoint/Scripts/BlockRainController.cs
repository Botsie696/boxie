using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Block Rain" (design 22 of the Neon levels; 3.15 / 3.16, plays right after The Mooooo - StartLevelAB): a twilight world
/// built of falling blocks - the BLOCK DROP side quest grown into a level, made the way Toy Kingdom / Brick Meadow are.
/// Everything the level needs besides its look asset (colours, sky, fog, sun, post):
///   Backdrop   BlockRainCheckpoint/Backdrop on a camera quad: twilight sky, stars, tiny pieces falling far away, a GIANT
///              falling-block game played on the horizon (BrFarGame: a real bot, its board in a 10 x 20 texture), block
///              mountains, three hill rows of blocks with towers on the crests and pieces drifting down onto them
///   Islands    the background rocks become BLOCK ISLANDS (stepped mesas of bevelled blocks, giant pieces standing as islands),
///              rooted far below; their tops dressed with block towers, little block houses with lit windows, block trees
///   Rain       pieces drift slowly down out of the sky onto the island tops in view, land with a flash and a squash, stack up,
///              and a full stack flashes and clears - never across the track on screen
///   Floaters   lots of pieces and little piece stacks drifting slowly far behind the track, kept clear of it on screen
///   Globals    _BrLight (camera-relative light), _BrWorld (x progress, y the far game's line flash, z since its last lock),
///              _BrBoard + _BrBoardInfo (the far game)
/// The world is built lazily (LevelWorlds315) in short steps. Purely visual: it never touches gameplay or the camera;
/// everything it changes is put back on disable.
/// </summary>
[DefaultExecutionOrder(1058)]   // after NeonLevelsController (1030) and the other level controllers, before the rocks (1060)
public class BlockRainController : MonoBehaviour, ILevelWorld315
{
    /// <summary>The shader / _NlLook level id (NeonLevelsBuilder.Defs index 21 + 1).</summary>
    public const int Design = 22;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material propMaterial;
    [Tooltip("The level's look.")]
    public AtmosphereLook look;

    [Header("Block islands below the track")]
    public bool islands = true;
    /// <summary>NeonLevelsController leaves the rocks on for this level only while the islands are on.</summary>
    public static bool IslandsOn { get; private set; }
    public PixelCheckpointController.RockLayout brRocks = DefaultRocks();
    [Range(0, 8)] public int towersMin = 2, towersMax = 4;
    [Range(0, 8)] public int treesMin = 2, treesMax = 4;
    [Range(0f, 1f)] public float houseChance = 0.6f;
    [Tooltip("Props sink this far into the top (world units) so they never hover.")]
    public float sink = 0.05f;

    [Header("Pieces raining onto the islands")]
    public bool rain = true;
    [Range(0, 20)] public int rainCount = 10;
    [Tooltip("World size of a block of a raining piece.")]
    public Vector2 rainScale = new Vector2(1.0f, 1.35f);
    [Tooltip("Fall speed (world units / s): slow.")]
    public Vector2 rainSpeed = new Vector2(1.6f, 2.6f);
    [Tooltip("How high above the island top a piece starts.")]
    public Vector2 rainHeight = new Vector2(16f, 26f);
    [Range(1, 6)] public int stackClear = 3;

    [Header("Floating pieces")]
    public bool floaters = true;
    [Range(0, 80)] public int floatCount = 36;
    [Range(0, 16)] public int stackCount = 8;
    public Vector2 floatDepth = new Vector2(45f, 150f);
    public Vector2 floatScale = new Vector2(1.0f, 1.9f);
    public float floatSpeed = 0.55f;
    public float floatSpin = 8f;
    [Range(0f, 0.3f)] public float trackClearance = 0.07f;

    [Header("The giant game far away")]
    [Tooltip("Seconds a piece takes per row (slow: it is far away).")]
    public Vector2 rowSeconds = new Vector2(0.22f, 0.14f);
    [Tooltip("Panorama period between wells (screen-height units) and the well's height (share of the screen height).")]
    public float boardPeriod = 0.75f;
    public float boardHeight = 0.32f;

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
    static readonly int LightId = Shader.PropertyToID("_BrLight");
    static readonly int WorldId = Shader.PropertyToID("_BrWorld");
    static readonly int BoardId = Shader.PropertyToID("_BrBoard");
    static readonly int BoardInfoId = Shader.PropertyToID("_BrBoardInfo");
    static readonly int FarStartId = Shader.PropertyToID("_FarStart");
    static readonly int FarEndId = Shader.PropertyToID("_FarEnd");

    public bool OnScreen { get; private set; }
    /// <summary>Tests: pieces landed on islands / far-game rows cleared so far.</summary>
    public int Landed { get; private set; }
    public int FarLines => farGame != null ? farGame.LinesCleared : 0;

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    Material propInst, floatInst;
    ChasmFog chasm;
    PixelCheckpointController.RockLayout originalRocks;
    GameObject[] sceneWallPrefabs, cliffTemplates;
    GameObject cliffRoot, floatRoot, rainRoot;
    bool rocksBr, cliffsOn, fogCaptured;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    int sceneMaxStack = -1;
    CheckpointProfile profile;
    BrFarGame farGame;
    float sinceLock;

    readonly List<Mesh> madeMeshes = new List<Mesh>();
    Mesh[] towers, houses, trees, stacks;
    Mesh[,] pieces, glowPieces;   // [shape, jewel]

    struct Tier { public Rect r; public float y; }
    readonly Dictionary<string, Tier[]> tiersOf = new Dictionary<string, Tier[]>();
    readonly List<Vector3> candidates = new List<Vector3>();
    readonly List<Vector3> placed = new List<Vector3>();

    class Spot { public Transform holder; public Vector3 local; public int count; public float lastLand; public readonly List<Faller> on = new List<Faller>(); }
    readonly List<Spot> spots = new List<Spot>();

    class Faller
    {
        public Transform tr; public MeshFilter mf; public Spot spot;
        public int shape, jewel, state;   // 0 idle, 1 falling, 2 landed, 3 leaving
        public float scale, speed, groundY, timer, grow;
        public Quaternion settle;
    }
    readonly List<Faller> fallers = new List<Faller>();
    float rainTimer;

    class Floater { public Transform tr; public Vector3 vel; public Vector3 spin; public float scale, grow, rad; public bool stack, leaving; }
    readonly List<Floater> floats = new List<Floater>();
    readonly Vector2[] trackScr = new Vector2[DynamicPathGenerator.CentreMax];
    readonly bool[] trackIn = new bool[DynamicPathGenerator.CentreMax];
    int trackScrCount, trackFrame = -1;
    float trackHalf;
    readonly System.Random floatRng = new System.Random(91);
    readonly System.Random rainRng = new System.Random(57);

    static PixelCheckpointController.RockLayout DefaultRocks() => new PixelCheckpointController.RockLayout
    {
        wallChance = 0.8f, wallsPerCell = 2, wallWidth = new Vector2(12f, 24f), wallTopRange = new Vector2(-32f, -12f),
        wallClearance = 30f, floatingChance = 0f, floatingPerCell = 0, floatingWidth = new Vector2(4f, 8f),
        floatingHeightRange = new Vector2(-20f, -9f), floatingClearance = 12f, debrisPerCell = 0, futureReach = 90f, futureDrop = 26f,
    };

    /// <summary>The tuned defaults (the builder calls it so a rebuilt scene never keeps stale values).</summary>
    public void ApplyDefaults()
    {
        brRocks = DefaultRocks();
        islands = true; towersMin = 2; towersMax = 4; treesMin = 2; treesMax = 4; houseChance = 0.6f; sink = 0.05f;
        rain = true; rainCount = 10; rainScale = new Vector2(1.0f, 1.35f); rainSpeed = new Vector2(1.6f, 2.6f);
        rainHeight = new Vector2(16f, 26f); stackClear = 3;
        floaters = true; floatCount = 36; stackCount = 8; floatDepth = new Vector2(45f, 150f); floatScale = new Vector2(1.0f, 1.9f);
        floatSpeed = 0.55f; floatSpin = 8f; trackClearance = 0.07f;
        rowSeconds = new Vector2(0.22f, 0.14f); boardPeriod = 0.75f; boardHeight = 0.32f;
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
            if (rocksBr && originalRocks != null && (neon == null || !neon.NeonRockLayout)) originalRocks.ApplyTo(background);
            if (cliffsOn) background.wallPrefabs = sceneWallPrefabs;
            if (sceneMaxStack > 0) background.wallMaxStack = sceneMaxStack;
        }
        rocksBr = cliffsOn = false;
        sceneMaxStack = -1;
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        if (floatRoot != null) floatRoot.SetActive(false);
        if (rainRoot != null) rainRoot.SetActive(false);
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
        if (rainRoot != null) Destroy(rainRoot);
        if (propInst != null) Destroy(propInst);
        if (floatInst != null) Destroy(floatInst);
        if (farGame != null) farGame.Dispose();
    }

    // ------------------------------------------------------------------ lazy world (LevelWorlds315)

    int worldStep;
    public bool WorldBuilt => worldStep >= 7;
    public bool WorldIsFor(AtmosphereLook l) =>
        l != null && look != null && (l == look || (!string.IsNullOrEmpty(look.sourceScene) && l.sourceScene == look.sourceScene));
    public void BuildWorldStep()
    {
        if (cam == null) cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;   // may run before Start
        switch (worldStep++)
        {
            case 0: BuildBackdrop(); MakeMaterials(); farGame = new BrFarGame(2026); break;
            case 1: BuildPieces(); break;
            case 2: if (islands) BuildProps(); break;
            case 3: if (islands) BuildCliffs(); break;
            case 4: if (floaters) BuildStacks(); break;
            case 5: if (floaters) BuildFloaters(); break;
            case 6: if (rain && islands) BuildRain(); break;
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
        if (rainRoot != null && rainRoot.activeSelf != OnScreen) rainRoot.SetActive(OnScreen);
        if (!here) return;
        UpdateGlobals();
        if (!OnScreen) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (farGame != null)
        {
            int lines = farGame.LinesCleared;
            farGame.Tick(dt, Progress(), Mathf.Lerp(rowSeconds.x, rowSeconds.y, Progress()));
            sinceLock = farGame.LinesCleared != lines ? 0f : sinceLock + dt;
        }
        UpdateFloaters(dt);
        UpdateRain(dt);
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
        Shader.SetGlobalVector(WorldId, new Vector4(Progress(), farGame != null ? farGame.Flash : 0f, sinceLock, 0f));
        if (farGame != null && farGame.Texture != null) Shader.SetGlobalTexture(BoardId, farGame.Texture);
        Shader.SetGlobalVector(BoardInfoId, new Vector4(BrFarGame.W, BrFarGame.H, boardPeriod, boardHeight));
        Vector3 cp = ct.position;
        float focus = runner != null ? Mathf.Max(5f, Vector3.Dot(runner.transform.position - cp, ct.forward)) : 60f;
        if (propInst != null) { propInst.SetFloat(FarStartId, focus + 30f); propInst.SetFloat(FarEndId, focus + 220f); }
        if (floatInst != null) { floatInst.SetFloat(FarStartId, focus + 10f); floatInst.SetFloat(FarEndId, focus + floatDepth.y + 30f); }
    }

    // ------------------------------------------------------------------ rocks + fog

    void UpdateRocks(bool zone)
    {
        if (!islands) return;
        if (background == null || originalRocks == null || zone == rocksBr) return;
        rocksBr = zone;
        background.RockTopBuilt -= DressRock;
        if (zone)
        {
            background.RockTopBuilt += DressRock;
            brRocks.ApplyTo(background);
            if (cliffTemplates != null) { sceneWallPrefabs = background.wallPrefabs; background.wallPrefabs = cliffTemplates; cliffsOn = true; }
            sceneMaxStack = background.wallMaxStack;
            background.wallMaxStack = 1;   // one piece: its feet are rooted far below by the shader (BrProp _RootDepth)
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
        var go = new GameObject("BlockRainBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 2f);
        backdropMesh = new Mesh { name = "BlockRainQuad" };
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
        if (propMaterial == null) return;
        if (propInst == null)
        {
            propInst = new Material(propMaterial) { name = propMaterial.name + " (run)" };
            propInst.SetFloat("_FadeMax", 0.5f);
            propInst.SetFloat("_FadeEnd", 140f);
            propInst.SetFloat("_FarMax", 0.42f);
        }
        if (floatInst == null)
        {
            floatInst = new Material(propMaterial) { name = propMaterial.name + " (floaters)" };
            floatInst.SetFloat("_FarMax", 0.26f);
            floatInst.SetFloat("_FadeMax", 0.12f);
        }
    }

    // ------------------------------------------------------------------ meshes

    Mesh Keep(Mesh m) { madeMeshes.Add(m); return m; }
    static Color L(string hex) => BrKit.L(hex);

    /// <summary>Every piece in every jewel, lying flat, centred on whole units; a glowing copy for the landing flash.</summary>
    void BuildPieces()
    {
        if (pieces != null) return;
        int nj = BrKit.Jewels.Length;
        pieces = new Mesh[7, nj];
        glowPieces = new Mesh[7, nj];
        for (int s = 0; s < 7; s++)
            for (int j = 0; j < nj; j++)
                for (int g = 0; g < 2; g++)
                {
                    var kit = new BrKit { Alpha = g == 0 ? 0f : 0.75f };
                    Vector2Int[] cells = BrKit.Turned(s, 0);
                    int cx = 0, cz = 0;
                    foreach (Vector2Int c in cells) { cx = Mathf.Max(cx, c.x); cz = Mathf.Max(cz, c.y); }
                    // centred on whole units (the shader's block grid), resting on y = 0 (cube centres at y = 0.5 -> shifted below)
                    foreach (Vector2Int c in cells) kit.Cube(c.x - cx / 2, 0, c.y - cz / 2, BrKit.Jewel(j));
                    Mesh m = kit.Build("BrPiece_" + s + "_" + j + (g == 1 ? "_glow" : ""));
                    // lift so the piece's base sits on y = 0 (vertices move, the block grid stays on whole units + 0.5)
                    var vs = m.vertices;
                    for (int i = 0; i < vs.Length; i++) vs[i].y += 0.5f;
                    m.vertices = vs;
                    m.RecalculateBounds();
                    if (g == 0) pieces[s, j] = Keep(m); else glowPieces[s, j] = Keep(m);
                }
    }

    /// <summary>Block towers, block houses with lit windows, block trees (world units at scale 1, base at y = 0).</summary>
    void BuildProps()
    {
        if (towers != null) return;
        var rng = new System.Random(23);
        // towers: pieces stacked as the bot would leave them, 2-4 high, each its own jewel
        var tl = new List<Mesh>();
        for (int k = 0; k < 6; k++)
        {
            var kit = new BrKit();
            int layers = 2 + k % 3;
            int last = -1;
            for (int y = 0; y < layers; y++)
            {
                int j; do j = rng.Next(BrKit.Jewels.Length); while (j == last);
                last = j;
                int shape = rng.Next(7);
                foreach (Vector2Int c in BrKit.Turned(shape, rng.Next(4))) kit.Cube(c.x - 1, y, c.y - 1, BrKit.Jewel(j));
            }
            Mesh m = kit.Build("BrTower" + k);
            Lift(m);
            tl.Add(Keep(m));
        }
        towers = tl.ToArray();
        // houses: a block cube house, a stepped block roof, lit windows
        var hl = new List<Mesh>();
        string[] walls = { "F4ECFF", "FFE6B8", "CDE8FF" };
        for (int k = 0; k < 3; k++)
        {
            var kit = new BrKit();
            Color wall = L(walls[k]), roof = BrKit.Jewel(k * 3 + 2);
            float w = 1.2f + 0.2f * k, d = 1.1f, h = 1.0f + 0.25f * (k % 2);
            kit.Box(new Vector3(-w, 0f, -d), new Vector3(w, h, d), wall, BrKit.KPlain);
            foreach (float sx in new[] { -0.55f, 0.55f })
            {
                kit.Box(new Vector3(sx * w - 0.22f, h * 0.45f, -d - 0.01f), new Vector3(sx * w + 0.22f, h * 0.8f, -d), Color.white, BrKit.KWindow);
                kit.Box(new Vector3(sx * w - 0.22f, h * 0.45f, d), new Vector3(sx * w + 0.22f, h * 0.8f, d + 0.01f), Color.white, BrKit.KWindow);
            }
            kit.Box(new Vector3(-0.22f, 0f, -d - 0.01f), new Vector3(0.22f, h * 0.6f, -d), L("5A3A8A"), BrKit.KPlain);
            for (int s = 0; s < 3; s++)
            {
                float rw = w * (1.1f - s * 0.33f), rd = d * (1.1f - s * 0.3f);
                kit.Box(new Vector3(-rw, h + s * 0.35f, -rd), new Vector3(rw, h + (s + 1) * 0.35f, rd), roof * (1f - s * 0.06f), BrKit.KGloss);
            }
            hl.Add(Keep(kit.Build("BrHouse" + k)));
        }
        houses = hl.ToArray();
        // trees: a trunk, a crown of jewel-green blocks (an O, a T, an S piece)
        var trl = new List<Mesh>();
        string[] crowns = { "5CD68A", "3FC2A4", "9ADF5A", "4FB8E0" };
        for (int k = 0; k < 4; k++)
        {
            var kit = new BrKit();
            kit.Box(new Vector3(-0.18f, 0f, -0.18f), new Vector3(0.18f, 1.1f, 0.18f), L("7A4E8E"), BrKit.KPlain);
            Color cc = L(crowns[k]);
            int shape = k == 0 ? 1 : (k == 1 ? 2 : (k == 2 ? 3 : 0));
            const float cs = 0.6f;
            Vector2Int[] cells = BrKit.Turned(shape, k == 3 ? 1 : 0);
            int w = 0;
            foreach (Vector2Int c in cells) w = Mathf.Max(w, c.x);
            // the crown: the piece standing up on the trunk, centred on it
            foreach (Vector2Int c in cells) kit.CubeAt(new Vector3((c.x - (w + 1) * 0.5f) * cs, 1.05f + c.y * cs, -cs * 0.5f), cs, cc);
            Mesh m = kit.Build("BrTree" + k);
            trl.Add(Keep(m));
        }
        trees = trl.ToArray();
    }

    /// <summary>Moves a mesh up so its lowest point is at y = 0.</summary>
    static void Lift(Mesh m)
    {
        var vs = m.vertices;
        float min = float.MaxValue;
        foreach (Vector3 p in vs) min = Mathf.Min(min, p.y);
        for (int i = 0; i < vs.Length; i++) vs[i].y -= min;
        m.vertices = vs;
        m.RecalculateBounds();
    }

    /// <summary>Little piece stacks for the sky: 3-4 pieces piled the way a game leaves them, each its own jewel.</summary>
    void BuildStacks()
    {
        if (stacks != null) return;
        var rng = new System.Random(7);
        var list = new List<Mesh>();
        for (int k = 0; k < 4; k++)
        {
            var kit = new BrKit();
            var grid = new HashSet<Vector2Int>();
            int last = -1;
            for (int p = 0; p < 3 + k % 2; p++)
            {
                int shape = rng.Next(7), turns = rng.Next(4);
                Vector2Int[] cells = BrKit.Turned(shape, turns);
                int j; do j = rng.Next(BrKit.Jewels.Length); while (j == last);
                last = j;
                // drop it in at a column: lowest y where it does not overlap
                int ox = rng.Next(0, 3);
                int oy = 0;
                for (int tries = 0; tries < 12; tries++)
                {
                    bool hit = false;
                    foreach (Vector2Int c in cells) if (grid.Contains(new Vector2Int(ox + c.x, oy + c.y))) { hit = true; break; }
                    if (!hit) break;
                    oy++;
                }
                foreach (Vector2Int c in cells) { var g = new Vector2Int(ox + c.x, oy + c.y); grid.Add(g); kit.Cube(g.x - 2, g.y, 0, BrKit.Jewel(j)); }
            }
            Mesh m = kit.Build("BrStack" + k);
            Lift(m);
            list.Add(Keep(m));
        }
        stacks = list.ToArray();
    }

    // ------------------------------------------------------------------ the island templates (template units, ~1 wide)

    static readonly string[] Strata = { "4A3E9E", "6A4AB8", "3A6AB0", "5A3E8A", "7A58C8", "2E8A9E" };

    void BuildCliffs()
    {
        if (background == null || propMaterial == null) return;
        cliffRoot = new GameObject("BlockRainIslandTemplates");
        cliffRoot.SetActive(false);
        cliffRoot.transform.SetParent(transform, false);
        var rng = new System.Random(41);
        var list = new List<GameObject>();
        Color topA = L("4CD6B0"), topB = L("7CE08A");

        // stepped block mesas: two or three tiers, every tier its own twilight stratum with jewel blocks mixed in, teal tops
        for (int k = 0; k < 4; k++)
        {
            var kit = new BrKit();
            int nTiers = k % 2 == 0 ? 3 : 2;
            var tiers = new Tier[nTiers];
            float x0 = -0.5f, x1 = 0.5f, z0 = -0.4f - 0.05f * (k % 2), z1 = 0.4f;
            float y = 0f;
            for (int ti = 0; ti < nTiers; ti++)
            {
                float h = ti == 0 ? 0.55f + 0.08f * k : 0.16f + 0.05f * (float)rng.NextDouble();
                Color side = L(Strata[(k * 2 + ti) % Strata.Length]);
                kit.Alpha = ti == 0 ? 0.22f : 0.35f;
                kit.Box(new Vector3(x0, y, z0), new Vector3(x1, y + h, z1), side, BrKit.KWall, ti % 2 == 0 ? topA : topB, BrKit.KTop);
                kit.Alpha = 0f;
                y += h;
                tiers[ti] = new Tier { r = new Rect(x0, z0, x1 - x0, z1 - z0), y = y };
                if (ti == 0 && k == 1)
                {
                    float px = x0 + 0.08f, pz = z0 + 0.08f;
                    kit.Box(new Vector3(px, y, pz), new Vector3(px + 0.22f, y + 0.004f, pz + 0.18f), L("5AB8F0"), BrKit.KWater);
                }
                float shrinkX = 0.14f + 0.08f * (float)rng.NextDouble(), shrinkZ = 0.12f + 0.08f * (float)rng.NextDouble();
                bool left = rng.NextDouble() < 0.5, back = rng.NextDouble() < 0.5;
                if (left) x1 -= shrinkX * 1.4f; else x0 += shrinkX * 1.4f;
                if (back) z1 -= shrinkZ * 1.3f; else z0 += shrinkZ * 1.3f;
                x0 += shrinkX * 0.3f; x1 -= shrinkX * 0.3f; z0 += shrinkZ * 0.3f; z1 -= shrinkZ * 0.3f;
            }
            list.Add(Template("BrMesa" + k, kit, tiers));
        }

        // giant pieces standing as islands: a T, an L and an S of huge blocks (each block a stepped column), teal tops
        int[] giant = { 2, 6, 3 };
        for (int g = 0; g < giant.Length; g++)
        {
            var kit = new BrKit();
            Vector2Int[] cells = BrKit.Turned(giant[g], g);
            int mx = 0, mz = 0;
            foreach (Vector2Int c in cells) { mx = Mathf.Max(mx, c.x); mz = Mathf.Max(mz, c.y); }
            float cell = 1f / (Mathf.Max(mx, mz) + 1);
            var tiers = new List<Tier>();
            Color side = BrKit.Jewel(g * 3 + 2) * 0.75f;
            for (int i = 0; i < cells.Length; i++)
            {
                Vector2Int c = cells[i];
                float cx0 = -0.5f + c.x * cell, cz0 = -0.5f + c.y * cell;
                float h = 0.5f + 0.06f * ((i + g) % 3);
                kit.Alpha = 0.18f;
                kit.Box(new Vector3(cx0, 0f, cz0), new Vector3(cx0 + cell, h, cz0 + cell), side, BrKit.KWall, i % 2 == 0 ? topA : topB, BrKit.KTop);
                kit.Alpha = 0f;
                tiers.Add(new Tier { r = new Rect(cx0, cz0, cell, cell), y = h });
            }
            list.Add(Template("BrGiant" + g, kit, tiers.ToArray()));
        }

        // the generator picks evenly from the list: each mesa twice, each giant piece once
        var all = new List<GameObject>();
        for (int i = 0; i < 4; i++) { all.Add(list[i]); all.Add(list[i]); }
        for (int i = 4; i < list.Count; i++) all.Add(list[i]);
        cliffTemplates = all.ToArray();
    }

    GameObject Template(string name, BrKit kit, Tier[] tiers)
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

    // ------------------------------------------------------------------ dressing the island tops

    /// <summary>Called by PathBackgroundGenerator for every rock top it places while the level is the zone (out of sight).</summary>
    void DressRock(Transform holder, bool wall)
    {
        if (propInst == null || towers == null || holder == null || holder.childCount == 0) return;
        Transform visual = holder.GetChild(0);
        Vector3 hp = holder.position;
        var rng = new System.Random(Mathf.RoundToInt(hp.x * 7.31f) * 73856093 ^ Mathf.RoundToInt(hp.z * 3.17f) * 19349663 ^ Mathf.RoundToInt(hp.y) * 83492791);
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
        bool giant = visual.name.StartsWith("BrGiant");

        for (int ti = tiers.Length - 1; ti >= 0; ti--)
        {
            bool top = giant || ti == tiers.Length - 1;
            Rect hole = giant || top ? default : tiers[ti + 1].r;
            Candidates(visual, tiers[ti], hole, rng);
            if (candidates.Count == 0) continue;
            if (top)
            {
                // a landing spot for the rain first (kept clear), then the towers, a house, trees
                AddSpot(holder, rng);
                int nt = giant ? rng.Next(0, 2) : rng.Next(towersMin, towersMax + 1);
                for (int i = 0; i < nt; i++) Place(holder, Pick(towers, rng), (float)(0.8 + rng.NextDouble() * 0.4), 3.2f, yaw, rng);
                if (!giant && rng.NextDouble() < houseChance) Place(holder, Pick(houses, rng), 1f, 3.6f, yaw, rng);
                int nr = giant ? rng.Next(0, 2) : rng.Next(treesMin, treesMax + 1);
                for (int i = 0; i < nr; i++) Place(holder, Pick(trees, rng), (float)(0.85 + rng.NextDouble() * 0.3), 2.2f, yaw, rng);
            }
            else
            {
                int nl = rng.Next(1, 4);
                for (int i = 0; i < nl; i++) Place(holder, rng.NextDouble() < 0.5 ? Pick(trees, rng) : Pick(towers, rng), 0.8f, 2.2f, yaw, rng);
            }
        }
    }

    static Mesh Pick(Mesh[] list, System.Random rng) => list == null || list.Length == 0 ? null : list[rng.Next(list.Length)];

    void Candidates(Transform visual, Tier tier, Rect hole, System.Random rng)
    {
        candidates.Clear();
        float s = Mathf.Max(0.01f, visual.lossyScale.x);
        float m = 1.6f / s;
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

    /// <summary>Keeps one free point of this top for the rain (6 world units clear round it).</summary>
    void AddSpot(Transform holder, System.Random rng)
    {
        if (!rain || candidates.Count == 0) return;
        Vector3 p = candidates[rng.Next(candidates.Count)];
        placed.Add(p);
        placed.Add(p + Vector3.right * 1.5f); placed.Add(p - Vector3.right * 1.5f);
        placed.Add(p + Vector3.forward * 1.5f); placed.Add(p - Vector3.forward * 1.5f);
        spots.RemoveAll(sp => sp.holder == null || !sp.holder.gameObject.activeInHierarchy);
        if (spots.Count >= 48) spots.RemoveAt(0);
        spots.Add(new Spot { holder = holder, local = holder.InverseTransformPoint(p), lastLand = Time.time });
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

    // ------------------------------------------------------------------ the rain: pieces drifting down onto the islands

    void BuildRain()
    {
        if (rainRoot != null || pieces == null || floatInst == null) return;
        rainRoot = new GameObject("BlockRainPieces");
        rainRoot.transform.SetParent(transform, false);
        rainRoot.SetActive(false);
        for (int i = 0; i < rainCount; i++)
        {
            var go = new GameObject("RainPiece");
            go.transform.SetParent(rainRoot.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = pieces[0, 0];
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = floatInst;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
            fallers.Add(new Faller { tr = go.transform, mf = mf });
        }
    }

    Vector3 SpotWorld(Spot s) => s.holder.TransformPoint(s.local);

    void UpdateRain(float dt)
    {
        if (fallers.Count == 0 || cam == null) return;
        RefreshTrackOnScreen();
        float asp = Mathf.Max(0.3f, cam.aspect);
        // start a new piece every so often (a few falling at once, never a crowd)
        rainTimer -= dt;
        if (rainTimer <= 0f)
        {
            rainTimer = 0.9f + (float)rainRng.NextDouble() * 1.4f;
            Faller idle = fallers.Find(f => f.state == 0);
            if (idle != null) StartFall(idle, asp);
        }
        foreach (Spot s in spots)
        {
            // a stack left alone a while clears too
            if (s.on.Count > 0 && Time.time - s.lastLand > 16f) ClearSpot(s);
        }
        for (int i = 0; i < fallers.Count; i++)
        {
            Faller f = fallers[i];
            if (f.state == 0) continue;
            if (f.spot == null || f.spot.holder == null || !f.spot.holder.gameObject.activeInHierarchy) { Stop(f); continue; }
            Vector3 ground = SpotWorld(f.spot);
            switch (f.state)
            {
                case 1:
                {
                    Vector3 p = f.tr.position;
                    p.x = ground.x; p.z = ground.z;
                    p.y = Mathf.Max(f.groundY, p.y - f.speed * dt);
                    f.tr.position = p;
                    f.tr.rotation = Quaternion.RotateTowards(f.tr.rotation, f.settle, 25f * dt);
                    f.grow = Mathf.Min(1f, f.grow + dt * 1.5f);
                    f.tr.localScale = Vector3.one * f.scale * Smooth(f.grow);
                    // never across the track on screen: one the track comes near shrinks away
                    if ((i & 1) == (Time.frameCount & 1))
                    {
                        Vector3 vp = cam.WorldToViewportPoint(p);
                        float halfH = cam.orthographic ? cam.orthographicSize : 30f;
                        if (vp.z < 1f || !ClearOfTrack(new Vector2(vp.x * asp, vp.y), 2.2f * f.scale / Mathf.Max(2f * halfH, 1e-3f))) { f.state = 3; f.timer = 0f; break; }
                    }
                    if (p.y <= f.groundY + 1e-3f)
                    {
                        f.state = 2; f.timer = 0f;
                        f.tr.rotation = f.settle;
                        f.mf.sharedMesh = glowPieces[f.shape, f.jewel];
                        f.spot.on.Add(f);
                        f.spot.lastLand = Time.time;
                        Landed++;
                        if (f.spot.on.Count >= stackClear) f.spot.lastLand = Time.time - 14.8f;   // full: flashes and clears in a moment
                    }
                    break;
                }
                case 2:
                {
                    f.timer += dt;
                    // land: a glow flash and a squash
                    float k = Mathf.Clamp01(f.timer / 0.35f);
                    float sq = Mathf.Sin(k * Mathf.PI) * 0.18f;
                    f.tr.localScale = new Vector3(f.scale * (1f + sq), f.scale * (1f - sq), f.scale * (1f + sq));
                    if (f.timer > 0.3f && f.mf.sharedMesh != pieces[f.shape, f.jewel]) f.mf.sharedMesh = pieces[f.shape, f.jewel];
                    break;
                }
                case 3:
                {
                    // leaving: a flash, then shrinks away
                    f.timer += dt;
                    if (f.timer < 0.25f) f.mf.sharedMesh = glowPieces[f.shape, f.jewel];
                    float g = 1f - Mathf.Clamp01((f.timer - 0.2f) / 0.35f);
                    f.tr.localScale = Vector3.one * f.scale * Smooth(g);
                    if (g <= 0f) Stop(f);
                    break;
                }
            }
        }
    }

    static float Smooth(float x) => x * x * (3f - 2f * x);

    void StartFall(Faller f, float asp)
    {
        if (spots.Count == 0) return;
        for (int tries = 0; tries < 6; tries++)
        {
            Spot s = spots[rainRng.Next(spots.Count)];
            if (s.holder == null || !s.holder.gameObject.activeInHierarchy || s.on.Count >= stackClear) continue;
            bool busy = false;
            foreach (Faller o in fallers) if (o.state == 1 && o.spot == s) { busy = true; break; }
            if (busy) continue;
            Vector3 g = SpotWorld(s);
            Vector3 vp = cam.WorldToViewportPoint(g);
            if (vp.z < 1f || vp.x < 0.06f || vp.x > 0.94f || vp.y < 0.08f || vp.y > 0.9f) continue;
            float scale = Mathf.Lerp(rainScale.x, rainScale.y, (float)rainRng.NextDouble());
            float h = Mathf.Lerp(rainHeight.x, rainHeight.y, (float)rainRng.NextDouble());
            Vector3 start = g + Vector3.up * h;
            Vector3 vs = cam.WorldToViewportPoint(start), vm = cam.WorldToViewportPoint((g + start) * 0.5f);
            float halfH = cam.orthographic ? cam.orthographicSize : 30f;
            float rad = 2.2f * scale / Mathf.Max(2f * halfH, 1e-3f);
            if (!ClearOfTrack(new Vector2(vp.x * asp, vp.y), rad) || !ClearOfTrack(new Vector2(vm.x * asp, vm.y), rad) || !ClearOfTrack(new Vector2(vs.x * asp, vs.y), rad)) continue;
            f.spot = s;
            f.shape = rainRng.Next(7);
            f.jewel = rainRng.Next(BrKit.Jewels.Length);
            f.scale = scale;
            f.speed = Mathf.Lerp(rainSpeed.x, rainSpeed.y, (float)rainRng.NextDouble());
            f.groundY = g.y + s.on.Count * scale;
            float yaw = s.holder.eulerAngles.y + 90f * rainRng.Next(4);
            f.settle = Quaternion.Euler(0f, yaw, 0f);
            f.mf.sharedMesh = pieces[f.shape, f.jewel];
            f.tr.SetPositionAndRotation(start, Quaternion.Euler(((float)rainRng.NextDouble() - 0.5f) * 50f, yaw + ((float)rainRng.NextDouble() - 0.5f) * 60f, ((float)rainRng.NextDouble() - 0.5f) * 50f));
            f.grow = 0f;
            f.tr.localScale = Vector3.one * 0.001f;
            f.state = 1;
            f.timer = 0f;
            f.tr.gameObject.SetActive(true);
            return;
        }
    }

    void ClearSpot(Spot s)
    {
        foreach (Faller f in s.on) if (f.state == 2) { f.state = 3; f.timer = 0f; }
        s.on.Clear();
    }

    void Stop(Faller f)
    {
        if (f.spot != null) f.spot.on.Remove(f);
        f.spot = null;
        f.state = 0;
        f.tr.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ floating pieces + piece stacks

    void BuildFloaters()
    {
        if (floatRoot != null || pieces == null || floatInst == null) return;
        floatRoot = new GameObject("BlockRainFloaters");
        floatRoot.transform.SetParent(transform, false);
        floatRoot.SetActive(false);
        for (int i = 0; i < floatCount + stackCount; i++)
        {
            bool stack = i >= floatCount && stacks != null && stacks.Length > 0;
            Mesh m = stack ? stacks[i % stacks.Length] : pieces[floatRng.Next(7), floatRng.Next(BrKit.Jewels.Length)];
            var go = new GameObject(m.name);
            go.transform.SetParent(floatRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = floatInst;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var f = new Floater { tr = go.transform, stack = stack, rad = m.bounds.extents.magnitude + m.bounds.center.magnitude };
            floats.Add(f);
            Respawn(f, true);
        }
    }

    void Respawn(Floater f, bool anywhere)
    {
        if (cam == null) return;
        Transform ct = cam.transform;
        float R() => (float)floatRng.NextDouble();
        float focus = runner != null ? Mathf.Max(5f, Vector3.Dot(runner.transform.position - ct.position, ct.forward)) : 60f;
        float depth = focus + Mathf.Lerp(floatDepth.x, floatDepth.y, R()) * (f.stack ? 1.15f : 1f);
        float halfH = cam.orthographic ? cam.orthographicSize : Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * depth;
        float asp = Mathf.Max(0.3f, cam.aspect);
        float halfW = halfH * asp;
        f.scale = f.stack ? Mathf.Lerp(0.9f, 1.5f, R()) : Mathf.Lerp(floatScale.x, floatScale.y, R());
        float rad = f.rad * f.scale / Mathf.Max(2f * halfH, 1e-3f);
        float vx = 0f, vy = 0f;
        bool clear = false;
        for (int tries = 0; tries < 6 && !clear; tries++)
        {
            if (anywhere) { vx = Mathf.Lerp(-1.1f, 1.1f, R()); vy = Mathf.Lerp(-1f, 1.1f, R()); }
            else
            {
                int edge = floatRng.Next(4);
                vx = edge < 2 ? (edge == 0 ? -1.25f : 1.25f) : Mathf.Lerp(-1.1f, 1.1f, R());
                vy = edge >= 2 ? (edge == 2 ? -1.2f : 1.25f) : Mathf.Lerp(-1f, 1.1f, R());
            }
            clear = ClearOfTrack(new Vector2((0.5f + 0.5f * vx) * asp, 0.5f + 0.5f * vy), rad);
        }
        Vector3 p = ct.position + ct.forward * depth + ct.right * (vx * halfW) + ct.up * (vy * halfH);
        f.tr.position = p;
        f.tr.rotation = f.stack ? Quaternion.Euler(0f, R() * 360f, 0f) : Random.rotationUniform;
        f.grow = 0f;
        f.leaving = !clear;
        f.tr.localScale = Vector3.one * 0.001f;
        // pieces drift DOWN slowly (it is raining blocks), sideways a little; stacks hang and turn
        Vector3 dir = f.stack ? new Vector3(R() - 0.5f, 0f, R() - 0.5f).normalized
                              : new Vector3((R() - 0.5f) * 0.6f, -1f, (R() - 0.5f) * 0.6f).normalized;
        f.vel = dir * floatSpeed * Mathf.Lerp(0.5f, 1.4f, R()) * (f.stack ? 0.5f : 1f);
        f.spin = f.stack ? new Vector3(0f, (R() - 0.5f) * 2f, 0f) : new Vector3(R() - 0.5f, R() - 0.5f, R() - 0.5f).normalized * floatSpin * Mathf.Lerp(0.5f, 1.5f, R());
    }

    void RefreshTrackOnScreen()
    {
        if (trackFrame == Time.frameCount) return;
        trackFrame = Time.frameCount;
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

    bool ClearOfTrack(Vector2 p, float r)
    {
        float need = trackClearance + trackHalf + r;
        float need2 = need * need;
        for (int i = 1; i < trackScrCount; i++)
        {
            if (!trackIn[i] || !trackIn[i - 1]) continue;
            Vector2 a = trackScr[i - 1], b = trackScr[i];
            if (p.x < Mathf.Min(a.x, b.x) - need || p.x > Mathf.Max(a.x, b.x) + need ||
                p.y < Mathf.Min(a.y, b.y) - need || p.y > Mathf.Max(a.y, b.y) + need) continue;
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
            if ((a + ab * t - p).sqrMagnitude < need2) return false;
        }
        return true;
    }

    void UpdateFloaters(float dt)
    {
        if (cam == null || floats.Count == 0) return;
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
            if (!f.leaving && (i & 1) == half)
            {
                float halfH = cam.orthographic ? cam.orthographicSize : Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * vp.z;
                if (!ClearOfTrack(new Vector2(vp.x * asp, vp.y), f.rad * f.scale / Mathf.Max(2f * halfH, 1e-3f))) f.leaving = true;
            }
            if (f.leaving)
            {
                f.grow = Mathf.Max(0f, f.grow - dt * 2.5f);
                if (f.grow <= 0f) { Respawn(f, false); continue; }
            }
            else if (f.grow < 1f) f.grow = Mathf.Min(1f, f.grow + dt * 0.6f);
            else continue;
            float g = f.grow * f.grow * (3f - 2f * f.grow);
            f.tr.localScale = Vector3.one * Mathf.Max(0.001f, f.scale * g);
        }
    }
}
