using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Atlantis" (MainScene prop camera 3.12, design 14 of the Neon levels - Tools > Neon Levels > Build Atlantis): a drowned
/// city deep under the sea, after the user's references (a diver in a blue canyon of coral; a giant orange octopus; a
/// kelp forest full of orange fish). Dark-blue themed; the legs stay the brightest, clearest thing on screen.
///   Arrival   the level FILLS the screen like water rising from the bottom (LookTransitionDirector.RisingFill = this
///             level's look -> LookWipe mode 2), with a wobbling foam line, bubbles and spray on the edge (UwFill overlay)
///   Backdrop  UwBackdrop on a camera quad: deep water, the surface shimmering above, light shafts, a far kelp forest and
///             canyon, little far-away stories (divers hunting a shark, an octopus after the divers' lunch, a wreck and a
///             manta), schools of far fish, a coral ridge
///   City      on a world grid round the camera (pooled, one material per role, all in a depth slab behind the track):
///             Atlantean towers with verdigris domes, arch bridges, coral gardens, giant kelp, the level 1-2 Polybox rocks
///             dressed as coral-crusted reef rock (floating ones bob), floating amphorae / chests / anchors / jellyfish
///   Traffic   little submarine cars cruising on straight lanes below the track
///   Fish      clownfish wandering and schools of orange fish turning together (mesh particles, tails beating)
///   Water     bubbles rising, marine snow drifting, the surface light's caustics on everything facing up
///   Ribbons   kelp ribbons hanging under the legs (a few per leg, random lengths, never the same twice)
/// Legs, runner and obstacles are painted by UwLeg.hlsl / NeonRunner / ObstacleThemes312. Purely visual: it never touches
/// gameplay or the camera; everything it makes is removed when the level leaves the screen.
/// </summary>
[DefaultExecutionOrder(1049)]
public class AtlantisController : MonoBehaviour
{
    public const int Design = 14;
    const int SegWindow = 90;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material cityMaterial;
    public Material floatMaterial;
    public Material rockMaterial;
    public Material deepRockMaterial;
    public Material ribbonMaterial;
    public Material clownMaterial;
    public Material schoolMaterial;
    public Material bubbleMaterial;
    public Material snowMaterial;
    public Material fillMaterial;

    [Header("Assets")]
    [Tooltip("This level's look: the wipe into it runs as a rising fill.")]
    public AtmosphereLook look;
    [Tooltip("Rocks of levels 1-2 (Polybox), dressed as reef rock by the shader.")]
    public Mesh[] reefRocks;

    [Header("City")]
    public float cell = 16f;
    public float cityReach = 2.6f;
    [Range(0f, 1f)] public float density = 0.42f;
    public Vector2 corridor = new Vector2(12f, 40f);
    [Range(0f, 1f)] public float farDensity = 0.08f;
    [Tooltip("Coral forest clumps: dark rock crowned with branching coral trees (the user's reference; no buildings).")]
    [Range(0f, 1f)] public float treeShare = 0.38f;
    [Tooltip("Underwater habitats (the user's second reference: teal domes, portholes). Arch bridges are off (no buildings but these).")]
    [Range(0f, 1f)] public float towerShare = 0.1f;
    [Range(0f, 1f)] public float bridgeShare = 0f;
    [Range(0f, 1f)] public float gardenShare = 0.18f;
    [Range(0f, 1f)] public float kelpShare = 0.16f;
    [Range(0f, 1f)] public float rockShare = 0.2f;
    public float pathKeepOut = 5f, pathDrop = 9f;
    public int spawnsPerFrame = 1;
    public float slabSpan = 6f;

    [Header("Traffic")]
    public int cars = 7;
    public Vector2 carSpeed = new Vector2(3f, 6f);
    [Tooltip("Lane heights below the runner.")]
    public Vector2 carDepth = new Vector2(7f, 26f);

    [Header("Fish")]
    public int clownfish = 26;
    public int schoolFish = 70;

    [Header("Ribbons on the legs")]
    [Range(0f, 1f)] public float legChance = 0.7f;
    public float perCube = 0.28f;
    public float longest = 5f;

    [Header("Water")]
    [Tooltip("The deep water everything below sinks into.")]
    public Color deepWater = new Color(0.02f, 0.09f, 0.17f, 1f);
    public float sway = 0.14f;
    public float bob = 0.6f;
    [Range(0f, 0.9f)] public float fogVeil = 0.04f;
    [Range(0f, 1f)] public float fogHaze = 0.12f;
    public float fogEaseSeconds = 1.5f;

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CubeRailRunner runner;
    public CameraParentRotator rig;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int WipeId = Shader.PropertyToID("_LTWipe");
    static readonly int SlabId = Shader.PropertyToID("_UwSlab");
    static readonly int LightId = Shader.PropertyToID("_UwLight");
    static readonly int AirId = Shader.PropertyToID("_UwAir");
    static readonly int TimeId = Shader.PropertyToID("_UwTime");

    public static bool OnScreen { get; private set; }

    Camera cam;
    Transform worldRoot;
    MeshRenderer backdropRenderer, fillRenderer;
    Mesh quadMesh;
    bool wasOn;
    Vector3 lastCam;
    float runnerY;

    // city
    Mesh[] trees, towers, bridges, gardens, kelps, debris, carMeshes;
    enum Role { City, Float, Rock, DeepRock }
    class Inst { public GameObject go; public MeshFilter mf; public MeshRenderer mr; public float top; public Vector3 pos; public float offset; public bool sinking; }
    readonly List<Inst> moving = new List<Inst>();
    readonly Dictionary<Vector2Int, Inst> live = new Dictionary<Vector2Int, Inst>();
    readonly Stack<Inst> pool = new Stack<Inst>();
    readonly List<Vector2Int> pending = new List<Vector2Int>();
    readonly List<Vector2Int> scratch = new List<Vector2Int>();
    readonly Dictionary<long, Material[]> matArrays = new Dictionary<long, Material[]>();
    Vector2Int lastCell = new Vector2Int(int.MinValue, 0);
    float lastReach, lastScanY;
    float lastYaw = float.NaN;
    bool swing;   // the camera is swinging round a corner: the eye is busy, pieces may appear / leave in view

    // traffic
    class SubCar { public Transform tr; public Vector3 dir; public float speed; public float depth; }
    readonly List<SubCar> traffic = new List<SubCar>();

    // ribbons
    class Ribbon { public GameObject go; public Mesh mesh; public int stamp; public Renderer leg; }
    readonly Dictionary<DynamicPathGenerator.Segment, Ribbon> ribbons = new Dictionary<DynamicPathGenerator.Segment, Ribbon>();
    readonly List<DynamicPathGenerator.Segment> ribbonScratch = new List<DynamicPathGenerator.Segment>();
    int stamp;

    // water life
    ParticleSystem clowns, school, bubbles, snow;
    Mesh clownMesh, schoolMesh;
    bool lifeOn;
    float schoolTurnAt;
    Vector3 schoolHeading = Vector3.right;

    // fog
    ChasmFog chasm;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    bool fogCaptured;

    public void ApplyDefaults()
    {
        cell = 16f; cityReach = 2.6f; density = 0.42f; corridor = new Vector2(12f, 40f); farDensity = 0.08f;
        treeShare = 0.38f; towerShare = 0.1f; bridgeShare = 0f; gardenShare = 0.18f; kelpShare = 0.16f; rockShare = 0.2f;
        pathKeepOut = 5f; pathDrop = 9f; spawnsPerFrame = 1; slabSpan = 6f;
        cars = 7; carSpeed = new Vector2(3f, 6f); carDepth = new Vector2(7f, 26f);
        clownfish = 26; schoolFish = 70;
        legChance = 0.7f; perCube = 0.28f; longest = 5f;
        deepWater = new Color(0.02f, 0.09f, 0.17f, 1f); sway = 0.14f; bob = 0.6f;
        fogVeil = 0.04f; fogHaze = 0.12f; fogEaseSeconds = 1.5f;
    }

    void Awake()
    {
        if (pathGen == null) pathGen = FindFirstObjectByType<DynamicPathGenerator>();
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
    }

    void OnEnable()
    {
        LookTransitionDirector.RisingFill = IsOurs;
    }

    bool IsOurs(AtmosphereLook l)
    {
        if (l == null || look == null) return false;
        return l == look || (!string.IsNullOrEmpty(look.sourceScene) && l.sourceScene == look.sourceScene);
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        worldRoot = new GameObject("AtlantisWorld").transform;
        quadMesh = new Mesh { name = "AtlantisQuad" };
        quadMesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        quadMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quadMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quadMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        backdropRenderer = CameraQuad("AtlantisBackdrop", backdropMaterial, Mathf.Min(cam != null ? cam.farClipPlane * 0.5f : 200f, 200f) - 3f);
        fillRenderer = CameraQuad("AtlantisWaterLine", fillMaterial, 2f);
        BuildLife();
    }

    void OnDisable()
    {
        if (LookTransitionDirector.RisingFill == (System.Func<AtmosphereLook, bool>)IsOurs) LookTransitionDirector.RisingFill = null;
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        if (fillRenderer != null) fillRenderer.enabled = false;
        SetLife(false);
        ClearAll();
        wasOn = false;
        OnScreen = false;
    }

    void OnDestroy()
    {
        if (quadMesh != null) Destroy(quadMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
        if (fillRenderer != null) Destroy(fillRenderer.gameObject);
        if (worldRoot != null) Destroy(worldRoot.gameObject);
        foreach (Mesh[] set in new[] { trees, towers, bridges, gardens, kelps, debris, carMeshes })
            if (set != null) foreach (Mesh m in set) if (m != null) Destroy(m);
        if (clownMesh != null) Destroy(clownMesh);
        if (schoolMesh != null) Destroy(schoolMesh);
    }

    void LateUpdate()
    {
        Vector4 lk = Shader.GetGlobalVector(LookId);
        bool onA = Mathf.Abs(lk.x - Design) < 0.5f, onB = Mathf.Abs(lk.y - Design) < 0.5f;
        OnScreen = onA || onB;
        bool runnerHere = Mathf.Abs(lk.z - Design) < 0.5f;

        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        if (fillRenderer != null) fillRenderer.enabled = Shader.GetGlobalVector(WipeId).w > 1.5f;
        UpdateFog(OnScreen);
        if (!OnScreen || cam == null || runner == null)
        {
            SetLife(false);
            if (wasOn) ClearAll();
            wasOn = false;
            return;
        }
        Vector3 cp = cam.transform.position;
        bool teleport = wasOn && (cp - lastCam).sqrMagnitude > 1600f;
        if (teleport) ClearAll();
        lastCam = cp;
        float ry = runner.transform.position.y;
        runnerY = !wasOn || teleport ? ry : Mathf.Lerp(runnerY, ry, 1f - Mathf.Exp(-Time.deltaTime * 2f));
        wasOn = true;

        PushGlobals();
        UpdateSwing();
        UpdateCity();
        AnimateCity(Time.deltaTime);
        UpdateTraffic(Time.deltaTime);
        UpdateRibbons();
        SetLife(true);
        UpdateLife();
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
        Shader.SetGlobalVector(SlabId, new Vector4(rd - 220f, rd + 260f, far - 1.5f - slabSpan, slabSpan));
        Vector3 r = Flat(cam.transform.right), f = Flat(cam.transform.forward);
        Vector3 l = (-r * 0.35f + Vector3.up * 0.9f - f * 0.2f).normalized;   // the surface light: from above, a little left
        Shader.SetGlobalVector(LightId, new Vector4(l.x, l.y, l.z, 60f));
        Color d = deepWater.linear;
        Shader.SetGlobalVector(AirId, new Vector4(d.r, d.g, d.b, runnerY));
        Shader.SetGlobalVector(TimeId, new Vector4(Mathf.Repeat(Time.time, 600f), sway, bob, 0f));
    }

    // ------------------------------------------------------------------ the city

    void BuildTemplates()
    {
        trees = new Mesh[10];
        for (int i = 0; i < trees.Length; i++) trees[i] = UwMesh.CoralTree(i + 1);
        towers = new Mesh[6];
        for (int i = 0; i < towers.Length; i++) towers[i] = UwMesh.Habitat(i + 1);
        bridges = new Mesh[3];
        for (int i = 0; i < bridges.Length; i++) bridges[i] = UwMesh.Bridge(i + 1);
        gardens = new Mesh[6];
        for (int i = 0; i < gardens.Length; i++) gardens[i] = UwMesh.Garden(i + 1);
        kelps = new Mesh[4];
        for (int i = 0; i < kelps.Length; i++) kelps[i] = UwMesh.Kelp(i + 1);
        debris = new Mesh[10];
        for (int i = 0; i < debris.Length; i++) debris[i] = UwMesh.Debris(i % 5, i + 1);
        carMeshes = new Mesh[5];
        for (int i = 0; i < carMeshes.Length; i++) carMeshes[i] = UwMesh.SubCar(i);
    }

    Vector3 Focus()
    {
        Vector3 o = cam.transform.position, d = cam.transform.forward;
        float dy = Mathf.Abs(d.y) > 1e-3f ? d.y : -1e-3f;
        return o + d * ((runner.transform.position.y - o.y) / dy);
    }

    void UpdateCity()
    {
        if (cityMaterial == null) return;
        if (towers == null) BuildTemplates();
        Vector3 focus = Focus();
        float reach = cam.orthographicSize * cityReach + 24f;
        var c0 = new Vector2Int(Mathf.FloorToInt(focus.x / cell), Mathf.FloorToInt(focus.z / cell));
        if (c0 != lastCell || Mathf.Abs(reach - lastReach) > cell * 0.5f || Mathf.Abs(runner.transform.position.y - lastScanY) > 8f)
        {
            lastScanY = runner.transform.position.y;
            lastCell = c0;
            lastReach = reach;
            int cr = Mathf.CeilToInt(reach / cell);
            pending.Clear();
            for (int dz = -cr; dz <= cr; dz++)
                for (int dx = -cr; dx <= cr; dx++)
                {
                    var k = new Vector2Int(c0.x + dx, c0.y + dz);
                    if (live.TryGetValue(k, out Inst have) && have != null) continue;
                    if (new Vector2(dx, dz).magnitude * cell > reach) continue;
                    pending.Add(k);
                }
            pending.Sort((a, b) => (b - c0).sqrMagnitude.CompareTo((a - c0).sqrMagnitude));
            scratch.Clear();
            float lost = runner.transform.position.y - 30f, sunk = runner.transform.position.y - 64f;
            foreach (var kv in live)
                if (((Vector2)(kv.Key - c0)).magnitude * cell > reach + cell * 1.5f || (kv.Value != null && (kv.Value.top < lost || kv.Value.pos.y > runner.transform.position.y + 30f) && (kv.Value.top < sunk || swing || OffScreen(kv.Value)))) scratch.Add(kv.Key);
            foreach (Vector2Int k in scratch) { Sink(live[k]); live.Remove(k); }
        }
        bool instant = live.Count == 0 && moving.Count == 0;
        int budget = instant ? 400 : swing ? Mathf.Max(spawnsPerFrame, 4) : spawnsPerFrame;
        // NOTHING MOVES IN VIEW (user, 2026-11-29: background pieces rising / sinking is distracting): a cell is only filled
        // while it is wholly off screen (or all at once when the level appears); an on-screen empty cell waits for the next scan
        int tries = pending.Count;
        while (budget > 0 && tries-- > 0 && pending.Count > 0)
        {
            Vector2Int k = pending[pending.Count - 1];
            pending.RemoveAt(pending.Count - 1);
            if (live.TryGetValue(k, out Inst have) && have != null) continue;
            if (!instant && CellInView(k) && (!swing || CellCentral(k))) continue;
            live[k] = Spawn(k, instant);
            budget--;
        }
    }

    Material[] Mats(Material m, int count)
    {
        long key = ((long)(m != null ? m.GetInstanceID() : 0) << 8) ^ count;
        if (matArrays.TryGetValue(key, out Material[] arr)) return arr;
        arr = new Material[Mathf.Max(1, count)];
        for (int i = 0; i < arr.Length; i++) arr[i] = m;
        matArrays[key] = arr;
        return arr;
    }

    Inst Spawn(Vector2Int k, bool instant)
    {
        var rng = new System.Random(k.x * 73856093 ^ k.y * 19349663 ^ 0x2c1b3c6d);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        double roll = rng.NextDouble();
        Vector3 centre = new Vector3((k.x + 0.5f) * cell, 0f, (k.y + 0.5f) * cell);
        float along = PathDistance(centre, false, false);
        float share = Mathf.Lerp(1f, farDensity, Mathf.InverseLerp(corridor.x, corridor.y, along));
        if (roll > density * share) return null;
        double pick = rng.NextDouble();
        float py = Mathf.Round(runner.transform.position.y);
        Mesh mesh;
        Material mat = cityMaterial;
        float top, foot = 6f, scale = 1f, height = 14f;
        bool bridge = false, rooted = true;
        if (pick < treeShare)
        {
            mesh = trees[rng.Next(trees.Length)];
            double h = rng.NextDouble();
            top = py + (h < 0.15 ? F(-6f, 0f) : h < 0.5 ? F(-16f, -6f) : F(-30f, -16f));
            foot = 7f;
            height = 12f;
        }
        else if ((pick -= treeShare) < towerShare)
        {
            mesh = towers[rng.Next(towers.Length)];
            double h = rng.NextDouble();
            top = py + (h < 0.15 ? F(2f, 10f) : h < 0.45 ? F(-10f, -2f) : F(-28f, -10f));
            height = 20f;
        }
        else if (pick < towerShare + bridgeShare) { mesh = bridges[rng.Next(bridges.Length)]; top = py + F(-14f, 2f); foot = 9f; bridge = true; height = 4f; }
        else if (pick < towerShare + bridgeShare + gardenShare) { mesh = gardens[rng.Next(gardens.Length)]; top = py + F(-16f, 1f); foot = 6f; height = 6f; }
        else if (pick < towerShare + bridgeShare + gardenShare + kelpShare) { mesh = kelps[rng.Next(kelps.Length)]; top = py + F(-34f, -16f); foot = 4f; height = 34f; }
        else if (pick < towerShare + bridgeShare + gardenShare + kelpShare + rockShare && reefRocks != null && reefRocks.Length > 0)
        {
            mesh = reefRocks[rng.Next(reefRocks.Length)];
            if (mesh == null) return null;
            Vector3 sz = mesh.bounds.size;
            float big = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z), 0.01f);
            rooted = false;
            if (rng.NextDouble() < 0.35)
            {
                // a reef spire deep below, reaching up toward the track
                scale = F(26f, 44f) / big;
                top = py + F(-22f, -8f);
                mat = deepRockMaterial;
                height = 0f;
            }
            else
            {
                // a floating reef rock, crusted with coral, bobbing
                scale = F(3.5f, 8f) / big;
                top = py + F(-14f, 3f);
                mat = rockMaterial;
                height = 0f;
            }
            top -= (mesh.bounds.max.y) * scale;   // its pivot goes where its top should be
        }
        else
        {
            mesh = debris[rng.Next(debris.Length)];
            top = py + F(-12f, 4f);
            mat = floatMaterial;
            foot = 2f;
            height = 3f;
            rooted = false;
        }
        Vector3 pos = new Vector3((k.x + 0.5f + F(-0.22f, 0.22f)) * cell, 0f, (k.y + 0.5f + F(-0.22f, 0.22f)) * cell);
        int quarter = rng.Next(4);
        float pd = PathDistance(pos, bridge && (quarter & 1) == 0, bridge && (quarter & 1) == 1);
        if (pd < foot + pathKeepOut) top = Mathf.Min(top, py - pathDrop - F(0f, 8f) - (rooted ? 0f : 4f));
        pos.y = top;

        Inst inst = pool.Count > 0 ? pool.Pop() : NewInst();
        inst.mf.sharedMesh = mesh;
        inst.mr.sharedMaterials = Mats(mat, mesh.subMeshCount);
        inst.top = top + height;
        inst.pos = pos;
        inst.sinking = false;
        inst.offset = 0f;
        inst.go.transform.localScale = Vector3.one * scale;
        Quaternion rot = rooted ? Quaternion.Euler(0f, quarter * 90f, 0f) : Quaternion.Euler(F(-10f, 10f), F(0f, 360f), F(-10f, 10f));
        inst.go.transform.SetPositionAndRotation(pos + Vector3.up * inst.offset, rot);
        inst.go.SetActive(true);
        return inst;
    }

    bool InView(Vector3 p)
    {
        Vector3 vp = cam.WorldToViewportPoint(p);
        return vp.x > -0.3f && vp.x < 1.3f && vp.y > -0.25f && vp.y < 1.3f;
    }

    /// <summary>True while any part of a piece in this cell could be on screen (its crown, the track's height, its deep body).</summary>
    bool CellInView(Vector2Int k)
    {
        float ry = runner.transform.position.y;
        Vector3 c = new Vector3((k.x + 0.5f) * cell, ry, (k.y + 0.5f) * cell);
        return InView(c + Vector3.up * 14f) || InView(c) || InView(c + Vector3.down * 24f) || InView(c + Vector3.down * 50f);
    }

    /// <summary>A cell whose piece would stand in the middle of the screen (never placed there, not even during a swing).</summary>
    bool CellCentral(Vector2Int k)
    {
        Vector3 c = new Vector3((k.x + 0.5f) * cell, runner.transform.position.y, (k.y + 0.5f) * cell);
        Vector3 vp = cam.WorldToViewportPoint(c);
        return vp.x > 0.2f && vp.x < 0.8f && vp.y > 0.2f && vp.y < 0.8f;
    }

    void UpdateSwing()
    {
        float yaw = cam.transform.eulerAngles.y;
        swing = !float.IsNaN(lastYaw) && Time.deltaTime > 0f && Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / Time.deltaTime > 25f;
        lastYaw = yaw;
    }

    bool OffScreen(Inst i)
    {
        Vector3 p = i.go.transform.position;
        return !InView(new Vector3(p.x, i.top, p.z)) && !InView(p) && !InView(new Vector3(p.x, runnerY - 24f, p.z)) && !InView(new Vector3(p.x, runnerY - 50f, p.z));
    }

    Inst NewInst()
    {
        var go = new GameObject("UwCity");
        go.transform.SetParent(worldRoot, false);
        var inst = new Inst { go = go, mf = go.AddComponent<MeshFilter>(), mr = go.AddComponent<MeshRenderer>() };
        inst.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        inst.mr.receiveShadows = false;
        inst.mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        inst.mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return inst;
    }

    void Release(Inst i)
    {
        if (i == null || i.go == null) return;   // the world root may already be gone when the scene unloads
        i.go.SetActive(false);
        pool.Push(i);
    }

    /// <summary>A piece leaving: gone at once when off screen, otherwise it stays exactly where it is until it is.</summary>
    void Sink(Inst i)
    {
        if (i == null) return;
        if (OffScreen(i)) { moving.Remove(i); Release(i); return; }
        if (!i.sinking && !moving.Contains(i)) moving.Add(i);
        i.sinking = true;
    }

    /// <summary>Pieces waiting to leave: released the moment they are off screen. Nothing ever moves in view.</summary>
    void AnimateCity(float dt)
    {
        for (int k = moving.Count - 1; k >= 0; k--)
        {
            Inst i = moving[k];
            if (!i.sinking) { moving.RemoveAt(k); continue; }
            if (swing || OffScreen(i)) { Release(i); moving.RemoveAt(k); }
        }
    }

    float PathDistance(Vector3 p, bool longX, bool longZ)
    {
        float best = 1e6f;
        if (pathGen == null) return best;
        var q = new Vector2(p.x, p.z);
        int count = pathGen.SegmentCount;
        for (int si = Mathf.Max(0, count - SegWindow); si < count; si++)
        {
            var seg = pathGen.SegmentAt(si);
            if (seg == null || seg.cubes.Count == 0) continue;
            Vector2 a = new Vector2(seg.startPosition.x, seg.startPosition.z), b = new Vector2(seg.endPosition.x, seg.endPosition.z);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            Vector2 d = q - (a + ab * t);
            if (longX) d.x = Mathf.Max(0f, Mathf.Abs(d.x) - 14f);
            if (longZ) d.y = Mathf.Max(0f, Mathf.Abs(d.y) - 14f);
            best = Mathf.Min(best, d.magnitude);
        }
        return best;
    }

    // ------------------------------------------------------------------ traffic: submarine cars on lanes below the track

    void UpdateTraffic(float dt)
    {
        if (floatMaterial == null || carMeshes == null) return;
        Vector3 focus = Focus();
        float reach = cam.orthographicSize * 2.2f + 20f;
        while (traffic.Count < cars)
        {
            var go = new GameObject("UwSubCar");
            go.transform.SetParent(worldRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = carMeshes[traffic.Count % carMeshes.Length];
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = floatMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            var car = new SubCar { tr = go.transform };
            Relaunch(car, focus, reach, true);
            traffic.Add(car);
        }
        foreach (SubCar car in traffic)
        {
            if (!car.tr.gameObject.activeSelf) car.tr.gameObject.SetActive(true);
            Vector3 p = car.tr.position + car.dir * (car.speed * dt);
            p.y = Mathf.Lerp(p.y, runnerY - car.depth, 1f - Mathf.Exp(-dt * 0.5f));   // lanes follow the track's height, slowly
            car.tr.position = p;
            Vector3 rel = p - focus;
            rel.y = 0f;
            if (Vector3.Dot(rel, car.dir) > reach || rel.magnitude > reach * 1.6f) Relaunch(car, focus, reach, false);
        }
    }

    void Relaunch(SubCar car, Vector3 focus, float reach, bool anywhere)
    {
        Vector3 r = Flat(cam.transform.right), f = Flat(cam.transform.forward);
        float a = Random.Range(-35f, 35f) + (Random.value < 0.5f ? 0f : 180f);
        Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * r;
        car.dir = dir;
        car.speed = Random.Range(carSpeed.x, carSpeed.y);
        car.depth = Random.Range(carDepth.x, carDepth.y);
        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
        float along = anywhere ? Random.Range(-reach, reach) : -reach;
        Vector3 p = focus + dir * along + side * Random.Range(-reach * 0.6f, reach * 0.6f) + f * Random.Range(-6f, 12f);
        p.y = runnerY - car.depth;
        car.tr.SetPositionAndRotation(p, Quaternion.LookRotation(dir, Vector3.up));
    }

    // ------------------------------------------------------------------ kelp ribbons hanging from the legs

    void UpdateRibbons()
    {
        if (ribbonMaterial == null || pathGen == null) return;
        stamp++;
        int count = pathGen.SegmentCount;
        for (int si = Mathf.Max(0, count - SegWindow); si < count; si++)
        {
            var seg = pathGen.SegmentAt(si);
            if (seg == null || seg.cubes.Count == 0 || seg.cubes[0] == null) continue;
            if (!ribbons.TryGetValue(seg, out Ribbon rb)) { rb = BuildRibbon(seg); ribbons[seg] = rb; }
            if (rb != null)
            {
                rb.stamp = stamp;
                bool solid = rb.leg != null && rb.leg.enabled && rb.leg.gameObject.activeInHierarchy && rb.leg.sharedMaterial != null && !rb.leg.sharedMaterial.name.EndsWith("(Ghost)");
                if (rb.go.activeSelf != solid) rb.go.SetActive(solid);
            }
        }
        ribbonScratch.Clear();
        foreach (var kv in ribbons)
        {
            Ribbon rb = kv.Value;
            bool gone = kv.Key.cubes.Count == 0 || kv.Key.cubes[0] == null || !kv.Key.cubes[0].activeInHierarchy;
            if (rb == null ? gone || ribbons.Count > 400 : rb.stamp != stamp || gone) ribbonScratch.Add(kv.Key);
        }
        foreach (var seg in ribbonScratch) { DropRibbon(ribbons[seg]); ribbons.Remove(seg); }
    }

    void DropRibbon(Ribbon rb)
    {
        if (rb == null) return;
        if (rb.go != null) Destroy(rb.go);
        if (rb.mesh != null) Destroy(rb.mesh);
    }

    Ribbon BuildRibbon(DynamicPathGenerator.Segment seg)
    {
        GameObject first = seg.cubes[0], last = seg.cubes[seg.cubes.Count - 1];
        if (first == null || last == null) return null;
        if (seg.portalRole != 0 || seg.cubes.Count > 60) return null;
        Vector3 a = first.transform.position, b = last.transform.position;
        Vector3 dir = b - a;
        float s = pathGen.cubeSize;
        if (Mathf.Abs(dir.y) > 0.5f * s) return null;
        float L = dir.magnitude + s;
        dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : first.transform.forward;
        var rng = new System.Random(seg.serial * 6151 + 977);
        float F(float x, float y) => x + (float)rng.NextDouble() * (y - x);
        if (rng.NextDouble() > legChance) return null;
        int max = Mathf.Max(1, Mathf.FloorToInt(L / s * perCube));
        int n = rng.Next(Mathf.Max(1, (max + 1) / 2), max + 1);
        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
        Vector3 start = a - dir * (s * 0.5f);
        var m = new ApMesh();
        for (int i = 0; i < n; i++)
        {
            float w = F(0.5f, 1.5f) * s;
            if (w > L - 0.3f * s) w = L - 0.3f * s;
            float u = F(0.15f * s, L - 0.15f * s - w);
            double p = rng.NextDouble();
            float len = (p < 0.5 ? F(0.8f, 1.8f) : p < 0.82 ? F(1.8f, 3.2f) : F(3.2f, longest)) * s;
            float sd = rng.Next(2) == 0 ? 1f : -1f;
            Vector3 nrm = side * sd;
            Vector3 tl = start + dir * u + nrm * (s * 0.5f + 0.035f * s) + Vector3.up * (s * 0.42f);
            m.Curtain(tl, dir * w, len, nrm, F(0f, 60f), 2f * s, 4, true);
        }
        if (m.VertexCount == 0) return null;
        var rb = new Ribbon { mesh = m.Build("UwRibbon" + seg.serial) };
        GameObject midCube = seg.cubes[seg.cubes.Count / 2];
        if (midCube != null)
        {
            Transform pv = midCube.transform.Find("PathVisual");
            rb.leg = pv != null ? pv.GetComponent<Renderer>() : midCube.GetComponentInChildren<Renderer>();
        }
        rb.go = new GameObject("UwRibbon");
        rb.go.transform.SetParent(worldRoot, false);
        rb.go.AddComponent<MeshFilter>().sharedMesh = rb.mesh;
        var mr = rb.go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = ribbonMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        return rb;
    }

    void ClearAll()
    {
        foreach (var kv in live) if (kv.Value != null && !kv.Value.sinking) Release(kv.Value);
        live.Clear();
        foreach (Inst i in moving) if (i.sinking) Release(i);
        moving.Clear();
        pending.Clear();
        lastCell = new Vector2Int(int.MinValue, 0);
        foreach (var kv in ribbons) DropRibbon(kv.Value);
        ribbons.Clear();
        foreach (SubCar car in traffic) if (car.tr != null) Destroy(car.tr.gameObject);
        traffic.Clear();
    }

    // ------------------------------------------------------------------ water life: fish, bubbles, marine snow

    ParticleSystem NewSystem(string name, Material mat, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(worldRoot, false);
        go.SetActive(false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.startSpeed = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        return ps;
    }

    void MeshFish(ParticleSystem ps, Mesh mesh)
    {
        var pr = ps.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Mesh;
        pr.mesh = mesh;
        pr.alignment = ParticleSystemRenderSpace.Velocity;
        pr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.Center, ParticleSystemVertexStream.Velocity, ParticleSystemVertexStream.StableRandomX,
        });
        // fish appear and leave by fading in / out of the water: scale them in and out instead (they are opaque)
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.08f, 1f), new Keyframe(0.92f, 1f), new Keyframe(1f, 0f)));
    }

    void BuildLife()
    {
        if (cam == null) return;
        if (clownMaterial != null)
        {
            clownMesh = UwMesh.Fish(0.55f, "UwClownfish");
            clowns = NewSystem("UwClownfish", clownMaterial, clownfish);
            MeshFish(clowns, clownMesh);
            var main = clowns.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.05f);
            var em = clowns.emission;
            em.rateOverTime = clownfish / 16f;
            var vel = clowns.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.z = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);
            var noise = clowns.noise;
            noise.enabled = true;
            noise.strength = 0.7f;
            noise.frequency = 0.15f;
            noise.scrollSpeed = 0.1f;
            noise.quality = ParticleSystemNoiseQuality.Low;
        }
        if (schoolMaterial != null)
        {
            schoolMesh = UwMesh.Fish(0.42f, "UwSchoolFish");
            school = NewSystem("UwSchoolFish", schoolMaterial, schoolFish);
            MeshFish(school, schoolMesh);
            var main = school.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.45f, 0.12f), 0f), new GradientColorKey(new Color(1f, 0.62f, 0.2f), 0.55f), new GradientColorKey(new Color(1f, 0.82f, 0.3f), 0.85f), new GradientColorKey(new Color(0.25f, 0.5f, 1f), 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            var em = school.emission;
            em.rateOverTime = schoolFish / 12f;
            var shape = school.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            var vel = school.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            var noise = school.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.15f;
            noise.quality = ParticleSystemNoiseQuality.Low;
        }
        if (bubbleMaterial != null)
        {
            bubbles = NewSystem("UwBubbles", bubbleMaterial, 90);
            var main = bubbles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
            main.startColor = new Color(0.82f, 0.96f, 1f, 0.75f);
            var em = bubbles.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 3, 7, 0, 0.45f) });   // bubbles come in little trains
            var vel = bubbles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            vel.y = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var noise = bubbles.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.8f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            bubbles.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
        }
        if (snowMaterial != null)
        {
            snow = NewSystem("UwMarineSnow", snowMaterial, 180);
            var main = snow.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new Color(0.8f, 0.92f, 0.95f, 0.22f);
            var em = snow.emission;
            em.rateOverTime = 9f;
            var vel = snow.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.1f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            snow.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
        }
    }

    void SetLife(bool on)
    {
        if (on == lifeOn) return;
        lifeOn = on;
        foreach (ParticleSystem ps in new[] { clowns, school, bubbles, snow })
        {
            if (ps == null) continue;
            if (on) { ps.gameObject.SetActive(true); ps.Play(true); }
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    /// <summary>The emitters follow the camera's focus (the particles live in the world); the school turns now and then.</summary>
    void UpdateLife()
    {
        Vector3 focus = Focus();
        float h = cam.orthographic ? cam.orthographicSize : 20f;
        float w = h * Mathf.Max(cam.aspect, 0.4f);
        Vector3 r = Flat(cam.transform.right), f = Flat(cam.transform.forward);
        Quaternion face = Quaternion.LookRotation(f, Vector3.up);
        void Place(ParticleSystem ps, Vector3 at, Vector3 box)
        {
            if (ps == null) return;
            ps.transform.SetPositionAndRotation(at, face);
            var shape = ps.shape;
            shape.scale = box;
        }
        Place(clowns, focus + Vector3.down * 6f, new Vector3(w * 2.2f, 10f, 20f));
        Place(bubbles, focus + Vector3.down * 16f, new Vector3(w * 2.4f, 4f, 24f));
        Place(snow, focus + Vector3.up * (h * 0.6f), new Vector3(w * 2.6f, h * 1.6f, 30f));
        if (school != null)
        {
            if (Time.time > schoolTurnAt)
            {
                schoolTurnAt = Time.time + Random.Range(6f, 11f);
                float a = Random.Range(-40f, 40f) + (Random.value < 0.5f ? 0f : 180f);
                schoolHeading = Quaternion.AngleAxis(a, Vector3.up) * r;
                var vel = school.velocityOverLifetime;
                float sp = Random.Range(1.6f, 2.6f);
                vel.x = new ParticleSystem.MinMaxCurve(schoolHeading.x * sp * 0.9f, schoolHeading.x * sp * 1.1f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
                vel.z = new ParticleSystem.MinMaxCurve(schoolHeading.z * sp * 0.9f, schoolHeading.z * sp * 1.1f);
            }
            // the school forms upstream of the screen and swims across it
            Vector3 at = focus - schoolHeading * (w * 0.9f) + Vector3.down * 9f + f * 4f;
            school.transform.SetPositionAndRotation(at, face);
            var shape = school.shape;
            shape.radius = 5f;
        }
    }

    // ------------------------------------------------------------------ camera quads + fog

    MeshRenderer CameraQuad(string name, Material mat, float z)
    {
        if (mat == null || cam == null) return null;
        var go = new GameObject(name);
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.enabled = false;
        return mr;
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
