using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Ocean Drive" (MainScene prop camera 3.12, design 17 of the Neon levels - Tools > Neon Levels > Build Ocean Drive): a
/// Miami beach-front at sunset. NeonLevelsController writes the look id, the guide colour and swaps the runner, and leaves
/// the rocks to this level. On top of that:
///   Backdrop  OdBackdrop on a far-plane quad: the bay, the skyline, the sun, flamingos, a helicopter, a banner plane, boats
///   Dusk      _OdDusk.x runs 0 (golden hour) -> 1 (neon dusk) through the level, by the runner's leg (time as a fallback);
///             the painting, the leg neon and windows and the islands all follow it
///   Islands   the background generator lays low, wide coral-limestone KEYS below the track (far from the legs, never
///             between them) and every top is dressed when the rock is built - which the generator only does out of sight,
///             so nothing pops in view; the props are the rock's children, so they fade and retire with it. Palms (lots),
///             now and then an art deco hotel with neon, a lifeguard tower, umbrellas, lamp posts. The columns sink into a
///             deep violet bay haze (OdProp) - grounded, never floating, never a yellow fog. Since 2026-12-01 (the user: "rocks
///             too high, floating; fewer, further away; Apocalypse vibe, up and down"): tops 28-46 below the track, one
///             piece each, half as many, smaller; every column is ROOTED (OdProp pulls its feet 170 below the runner) so it
///             rises out of the bay; now and then an art deco tower (coral with a mural / teal glass) among them.
///   Light     _OdLight: the low sun from the camera's left (the same side that lights the legs)
/// Purely visual: never touches gameplay or the camera. Everything it changes is put back on disable.
/// </summary>
[DefaultExecutionOrder(1052)]   // after NeonLevelsController (1030)
public class OceanDriveController : MonoBehaviour, ILevelWorld315
{
    public const int Design = 17;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material propMaterial;
    [Tooltip("The level's look (to find its profile for the dusk progress).")]
    public AtmosphereLook look;

    [Header("Islands below the track")]
    public bool islands = true;
    /// <summary>NeonLevelsController leaves the rocks on for this level only while the islands are on.</summary>
    public static bool IslandsOn { get; private set; }
    public PixelCheckpointController.RockLayout odRocks = new PixelCheckpointController.RockLayout
    {
        wallChance = 0.5f, wallsPerCell = 1, wallWidth = new Vector2(8f, 14f), wallTopRange = new Vector2(-46f, -28f),
        wallClearance = 34f, floatingChance = 0f, floatingPerCell = 0, floatingWidth = new Vector2(4f, 8f),
        floatingHeightRange = new Vector2(-20f, -9f), floatingClearance = 12f, debrisPerCell = 0, futureReach = 80f, futureDrop = 24f,
    };
    [Range(0, 12)] public int palmsMin = 3, palmsMax = 6;
    [Range(0f, 1f)] public float hotelChance = 0.3f;
    [Range(0f, 1f)] public float lifeguardChance = 0.2f;
    [Tooltip("Props sink this far into the top (world units) so they never hover.")]
    public float sink = 0.2f;

    [Header("Dusk")]
    [Tooltip("Dusk at the level's start and end (0 golden hour, 0.5 pink sunset, 1 neon dusk).")]
    public Vector2 duskRange = new Vector2(0.05f, 1f);
    [Tooltip("Fallback when the leg count is unknown: seconds from the start to full dusk.")]
    public float duskSeconds = 150f;
    public float duskEase = 0.05f;

    [Header("Fog while in the level")]
    [Range(0f, 0.9f)] public float veil = 0f;
    [Range(0f, 1f)] public float hazeMax = 0.06f;
    public float fogEaseSeconds = 1.5f;

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CameraParentRotator rig;
    public NeonLevelsController neon;
    public PathBackgroundGenerator background;
    public LookTransitionDirector director;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int DuskId = Shader.PropertyToID("_OdDusk");
    static readonly int LightId = Shader.PropertyToID("_OdLight");

    public bool OnScreen { get; private set; }
    public float Dusk => dusk;

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    ChasmFog chasm;
    PixelCheckpointController.RockLayout originalRocks;
    GameObject[] sceneWallPrefabs, cliffTemplates;
    GameObject cliffRoot;
    bool rocksOd, cliffsOn, fogCaptured, wasHere;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    float dusk, enterTime;
    int sceneMaxStack = -1;
    CheckpointProfile profile;

    readonly List<Mesh> madeMeshes = new List<Mesh>();
    Mesh[] palms, hotels, umbrellas;
    Mesh lifeguard, lamp;
    readonly Dictionary<string, float> cliffTopR = new Dictionary<string, float>();   // template name -> plateau radius (local)
    readonly Dictionary<string, float> cliffTopH = new Dictionary<string, float>();   // template name -> plateau height (local)
    readonly List<Vector3> candidates = new List<Vector3>();
    readonly List<Vector3> placed = new List<Vector3>();

    /// <summary>The tuned defaults (the builder calls it so a rebuilt scene never keeps stale values).</summary>
    public void ApplyDefaults()
    {
        odRocks = new PixelCheckpointController.RockLayout
        {
            wallChance = 0.5f, wallsPerCell = 1, wallWidth = new Vector2(8f, 14f), wallTopRange = new Vector2(-46f, -28f),
            wallClearance = 34f, floatingChance = 0f, floatingPerCell = 0, floatingWidth = new Vector2(4f, 8f),
            floatingHeightRange = new Vector2(-20f, -9f), floatingClearance = 12f, debrisPerCell = 0, futureReach = 80f, futureDrop = 24f,
        };
        islands = true; palmsMin = 3; palmsMax = 6; hotelChance = 0.3f; lifeguardChance = 0.2f; sink = 0.2f;
        duskRange = new Vector2(0.05f, 1f); duskSeconds = 150f; duskEase = 0.05f;
        veil = 0f; hazeMax = 0.06f; fogEaseSeconds = 1.5f;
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
        Shader.SetGlobalVector(DuskId, new Vector4(duskRange.x, 0f, 0f, 0f));
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (background != null) originalRocks = PixelCheckpointController.RockLayout.From(background);
        IslandsOn = islands;
        // 2026-12-08: the world itself is built when its level comes (LevelWorlds315), not in the activation frame
    }

    void OnDisable()
    {
        if (background != null)
        {
            background.RockTopBuilt -= DressRock;
            if (rocksOd && originalRocks != null && (neon == null || !neon.NeonRockLayout)) originalRocks.ApplyTo(background);
            if (cliffsOn) background.wallPrefabs = sceneWallPrefabs;
            if (sceneMaxStack > 0) background.wallMaxStack = sceneMaxStack;
        }
        rocksOd = cliffsOn = false;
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
        if (cliffRoot != null) Destroy(cliffRoot);
    }

    // ------------------------------------------------------------------ lazy world (LevelWorlds315, 2026-12-08)

    int worldStep;
    public bool WorldBuilt => worldStep >= 3;
    public bool WorldIsFor(AtmosphereLook l) =>
        l != null && look != null && (l == look || (!string.IsNullOrEmpty(look.sourceScene) && l.sourceScene == look.sourceScene));
    public void BuildWorldStep()
    {
        switch (worldStep++)
        {
            case 0: BuildBackdrop(); break;
            case 1: if (islands) BuildPropMeshes(); break;
            case 2: if (islands) BuildCliffs(); break;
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
        if (here && !wasHere) { enterTime = Time.time; dusk = -1f; }
        wasHere = here;
        if (!here) return;
        UpdateDusk();
        UpdateLight();
    }

    // ------------------------------------------------------------------ dusk + light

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
        dusk = dusk < 0f ? target : Mathf.MoveTowards(dusk, target, Time.deltaTime * duskEase);
        Shader.SetGlobalVector(DuskId, new Vector4(dusk, 0f, 0f, 0f));
    }

    void UpdateLight()
    {
        if (cam == null) return;
        Transform ct = cam.transform;
        Vector3 l = -ct.right * 0.75f + Vector3.up * 0.8f - ct.forward * 0.45f;
        Shader.SetGlobalVector(LightId, l.normalized);
    }

    // ------------------------------------------------------------------ rocks + fog

    void UpdateRocks(bool zone)
    {
        if (!islands) return;
        if (background == null || originalRocks == null || zone == rocksOd) return;
        rocksOd = zone;
        background.RockTopBuilt -= DressRock;
        if (zone)
        {
            background.RockTopBuilt += DressRock;
            odRocks.ApplyTo(background);
            if (cliffTemplates != null) { sceneWallPrefabs = background.wallPrefabs; background.wallPrefabs = cliffTemplates; cliffsOn = true; }
            sceneMaxStack = background.wallMaxStack;
            background.wallMaxStack = 1;   // one piece: its feet are rooted far below by the shader (OdProp _RootDepth)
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

    // ------------------------------------------------------------------ backdrop

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("OceanDriveBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 2f);
        backdropMesh = new Mesh { name = "OceanDriveQuad" };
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

    // ------------------------------------------------------------------ dressing the island tops

    /// <summary>Called by PathBackgroundGenerator for every rock top it places while the level is the zone (out of sight).</summary>
    void DressRock(Transform holder, bool wall)
    {
        if (propMaterial == null || palms == null || holder == null || holder.childCount == 0) return;
        Transform visual = holder.GetChild(0);
        Vector3 hp = holder.position;
        var rng = new System.Random(Mathf.RoundToInt(hp.x * 7.31f) * 73856093 ^ Mathf.RoundToInt(hp.z * 3.17f) * 19349663 ^ Mathf.RoundToInt(hp.y) * 83492791);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        // the shader pulls the column's feet far down: grow the culling bounds with it, so a column whose top is off
        // screen still draws
        var colR = visual.GetComponentInChildren<MeshRenderer>();
        var colF = visual.GetComponentInChildren<MeshFilter>();
        if (colR != null && colF != null && colF.sharedMesh != null)
        {
            Bounds lb = colF.sharedMesh.bounds;
            float sy = Mathf.Max(0.01f, colR.transform.lossyScale.y);
            lb.Encapsulate(new Vector3(lb.center.x, lb.min.y - 260f / sy, lb.center.z));
            colR.localBounds = lb;
        }
        float room = TopCandidates(visual, rng);
        if (room <= 0f) return;
        placed.Clear();

        // a tower's roof: a palm or two by the pool, nothing else
        if (visual.name.StartsWith("OdTower"))
        {
            int nr = rng.Next(1, 3);
            for (int i = 0; i < nr; i++) Place(holder, palms[rng.Next(palms.Length)], F(0.7f, 0.9f), 1.2f, rng);
            return;
        }

        // the hero building first (it needs the room), then the beach things, then the palms
        if (room > 6.5f && rng.NextDouble() < hotelChance) Place(holder, hotels[rng.Next(hotels.Length)], 1f, 6.2f, rng);
        if (rng.NextDouble() < lifeguardChance) Place(holder, lifeguard, 1f, 3f, rng);
        int nu = rng.Next(0, 3);
        for (int i = 0; i < nu; i++) Place(holder, umbrellas[rng.Next(umbrellas.Length)], F(0.9f, 1.1f), 1.8f, rng);
        int nl = rng.Next(0, 2);
        for (int i = 0; i < nl; i++) Place(holder, lamp, 1f, 1.5f, rng);
        int np = rng.Next(palmsMin, palmsMax + 1);
        for (int i = 0; i < np; i++) Place(holder, palms[rng.Next(palms.Length)], F(0.85f, 1.2f), 1.7f, rng);
    }

    bool Place(Transform holder, Mesh mesh, float scale, float footprint, System.Random rng)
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

    /// <summary>Spots on the island's plateau (world space). Returns the plateau radius in world units (0 = none).</summary>
    float TopCandidates(Transform visual, System.Random rng)
    {
        candidates.Clear();
        if (!cliffTopR.TryGetValue(visual.name, out float r) || !cliffTopH.TryGetValue(visual.name, out float h))
        {
            var rend = visual.GetComponentInChildren<Renderer>();
            if (rend == null) return 0f;
            Bounds b = rend.bounds;
            candidates.Add(new Vector3(b.center.x, b.max.y - 0.3f, b.center.z));
            return Mathf.Min(b.extents.x, b.extents.z) * 0.4f;
        }
        for (int i = 0; i < 40; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float d = Mathf.Sqrt((float)rng.NextDouble()) * r * 0.88f;
            candidates.Add(visual.TransformPoint(new Vector3(Mathf.Cos(a) * d, h, Mathf.Sin(a) * d)));
        }
        return r * visual.lossyScale.x;
    }

    // ------------------------------------------------------------------ the island cliffs: flat-topped coral-limestone keys

    void BuildCliffs()
    {
        if (background == null || propMaterial == null) return;
        cliffRoot = new GameObject("OceanDriveIslandTemplates");
        cliffRoot.SetActive(false);
        cliffRoot.transform.SetParent(transform, false);
        var rng = new System.Random(23);
        Color stone = L("E8B8A0"), stone2 = L("D8A08C"), sand = L("F6DCB0"), lawn = L("7CC060"), lawn2 = L("5EA84E");
        var keys = new GameObject[4];
        for (int k = 0; k < keys.Length; k++)
        {
            var kit = new Kit();
            int sides = 9 + k;
            float h = 1.1f + 0.1f * k;                      // the column's height (scaled by the island's width)
            float rTop = 0.36f, rBeach = 0.47f;
            var outer = new Vector2[sides];
            var inner = new Vector2[sides];
            float phase = (float)rng.NextDouble() * 6.28f;
            for (int i = 0; i < sides; i++)
            {
                float a = phase + i * Mathf.PI * 2f / sides;
                float j = 0.88f + 0.22f * (float)rng.NextDouble();
                outer[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rBeach * j;
                inner[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rTop * j;
            }
            Color grass = k % 2 == 0 ? lawn : lawn2;
            Vector3 top = new Vector3(0f, h, 0f);
            float hb = h - 0.012f;                          // the beach steps down a little from the lawn
            for (int i = 0; i < sides; i++)
            {
                Vector2 o0 = outer[i], o1 = outer[(i + 1) % sides], i0 = inner[i], i1 = inner[(i + 1) % sides];
                // the lawn plateau
                kit.Tri(top, new Vector3(i1.x, h, i1.y), new Vector3(i0.x, h, i0.y), grass, 2f);
                // the sand beach ring, sloping down to the seawall's rim
                kit.Quad(new Vector3(i0.x, h, i0.y), new Vector3(i1.x, h, i1.y), new Vector3(o1.x, hb, o1.y), new Vector3(o0.x, hb, o0.y), sand, 1f);
                // the seawall: a short upright rim, then the limestone flaring out to the foot
                Vector2 f0 = o0 * 1.12f, f1 = o1 * 1.12f;
                Color sc = (i % 3 == 0) ? stone2 : stone;
                kit.Quad(new Vector3(o0.x, hb - 0.05f, o0.y), new Vector3(o0.x, hb, o0.y), new Vector3(o1.x, hb, o1.y), new Vector3(o1.x, hb - 0.05f, o1.y), L("F4E8DC"), 0f);
                kit.Quad(new Vector3(f0.x, 0f, f0.y), new Vector3(o0.x, hb - 0.05f, o0.y), new Vector3(o1.x, hb - 0.05f, o1.y), new Vector3(f1.x, 0f, f1.y), sc, 0f);
            }
            string nm = "OdKey" + k;
            cliffTopR[nm + "(Clone)"] = rTop;
            cliffTopH[nm + "(Clone)"] = h;
            var go = new GameObject(nm);
            go.transform.SetParent(cliffRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Keep(kit.Build(nm, true));
            go.AddComponent<MeshRenderer>().sharedMaterial = propMaterial;
            keys[k] = go;
        }

        // A few art deco towers among the keys (the user: "comes up and downs, but not many"): rooted far below like the
        // keys, their roofs at the islands' depth, so they rise out of the bay as the track climbs and drops past them.
        var towers = new GameObject[2];
        for (int k = 0; k < towers.Length; k++)
        {
            var kit = new Kit();
            float roof = Tower(kit, k);
            string nm = "OdTower" + k;
            cliffTopR[nm + "(Clone)"] = 0.12f;
            cliffTopH[nm + "(Clone)"] = roof;
            var go = new GameObject(nm);
            go.transform.SetParent(cliffRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Keep(kit.Build(nm, true));
            go.AddComponent<MeshRenderer>().sharedMaterial = propMaterial;
            towers[k] = go;
        }
        // the generator picks evenly from the list: every key twice + each tower once = a tower now and then (1 in 5)
        cliffTemplates = new GameObject[keys.Length * 2 + towers.Length];
        for (int k = 0; k < keys.Length; k++) { cliffTemplates[k] = keys[k]; cliffTemplates[keys.Length + k] = keys[k]; }
        for (int k = 0; k < towers.Length; k++) cliffTemplates[keys.Length * 2 + k] = towers[k];
    }

    /// <summary>A slim art deco tower in template units (about one wide; the generator scales it to the island width):
    /// pastel stucco, ribbon windows on every floor, eyebrow ledges, a neon fin up one corner, a stepped crown with a neon
    /// rim, a rooftop pool. k = 0 coral pink with a painted mural (the reference's mural tower), 1 teal glass. Returns the
    /// roof height (where palms go).</summary>
    static float Tower(Kit kit, int k)
    {
        Color wall = k == 0 ? L("F49AB4") : L("7CCAD8"), trim = L("FBF6F0"), win = k == 0 ? L("3A4A70") : L("2C5878");
        Color neon = k == 0 ? L("30E8FF") : L("FF3CAC"), pool = L("40D8F0");
        float hx = 0.4f, hz = 0.3f, H = 2.6f;
        kit.Box(new Vector3(-hx, 0f, -hz), new Vector3(hx, H, hz), wall, 5f);
        // floors: ribbon windows all round + a white eyebrow ledge every other floor
        float fl = 0.085f;
        for (int f = 0; ; f++)
        {
            float y = 0.25f + f * fl;
            if (y + fl * 0.6f > H - 0.05f) break;
            float wy0 = y, wy1 = y + fl * 0.55f;
            kit.Box(new Vector3(-hx * 0.88f, wy0, -hz - 0.006f), new Vector3(hx * 0.88f, wy1, -hz), win, 6f);
            kit.Box(new Vector3(-hx * 0.88f, wy0, hz), new Vector3(hx * 0.88f, wy1, hz + 0.006f), win, 6f);
            kit.Box(new Vector3(-hx - 0.006f, wy0, -hz * 0.85f), new Vector3(-hx, wy1, hz * 0.85f), win, 6f);
            kit.Box(new Vector3(hx, wy0, -hz * 0.85f), new Vector3(hx + 0.006f, wy1, hz * 0.85f), win, 6f);
            if ((f & 1) == 0)
                kit.Box(new Vector3(-hx - 0.02f, wy1 + 0.008f, -hz - 0.03f), new Vector3(hx + 0.02f, wy1 + 0.02f, hz + 0.03f), trim, 5f);
        }
        // the mural: a tall painted panel on the front - pink, coral, sunset bands with a palm-green stripe
        if (k == 0)
        {
            string[] bands = { "FF4F8B", "FF8A5C", "FFC857", "37C9A6", "6C5CE7" };
            float x0 = -hx * 0.55f, x1 = hx * 0.15f, y0 = 0.9f, step = 0.3f;
            for (int b = 0; b < bands.Length; b++)
                kit.Box(new Vector3(x0, y0 + b * step, -hz - 0.012f), new Vector3(x1, y0 + (b + 1) * step, -hz - 0.006f), L(bands[b]), 5f);
        }
        // the neon fin up one corner and a stepped crown with a neon rim
        kit.Box(new Vector3(hx - 0.05f, 0.3f, -hz - 0.05f), new Vector3(hx + 0.03f, H + 0.35f, -hz + 0.06f), trim, 5f);
        kit.Box(new Vector3(hx + 0.03f, 0.35f, -hz - 0.03f), new Vector3(hx + 0.045f, H + 0.3f, -hz + 0.03f), neon, 7f);
        kit.Box(new Vector3(-hx - 0.03f, H, -hz - 0.03f), new Vector3(hx + 0.03f, H + 0.06f, hz + 0.03f), trim, 5f);
        kit.Box(new Vector3(-hx - 0.032f, H - 0.03f, -hz - 0.032f), new Vector3(hx + 0.032f, H - 0.01f, hz + 0.032f), neon, 7f);
        float roof = H + 0.06f;
        // the rooftop: a pool (front) and a stepped plant room with a neon rim (back)
        kit.Box(new Vector3(-hx * 0.7f, roof, -hz * 0.75f), new Vector3(hx * 0.1f, roof + 0.012f, -hz * 0.05f), pool, 6f);
        kit.Box(new Vector3(-hx * 0.5f, roof, hz * 0.45f), new Vector3(hx * 0.5f, roof + 0.18f, hz * 0.9f), wall, 5f);
        kit.Box(new Vector3(-hx * 0.3f, roof + 0.18f, hz * 0.55f), new Vector3(hx * 0.3f, roof + 0.3f, hz * 0.8f), trim, 5f);
        kit.Box(new Vector3(-hx * 0.51f, roof + 0.16f, hz * 0.44f), new Vector3(hx * 0.51f, roof + 0.175f, hz * 0.91f), neon, 7f);
        kit.Box(new Vector3(-0.012f, roof + 0.3f, hz * 0.68f - 0.012f), new Vector3(0.012f, roof + 0.55f, hz * 0.68f + 0.012f), trim, 8f);
        return roof;
    }

    // ------------------------------------------------------------------ prop meshes (built once, shared; world units)

    Mesh Keep(Mesh m) { madeMeshes.Add(m); return m; }

    static Color L(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c.linear; }

    void BuildPropMeshes()
    {
        if (palms != null) return;
        var rng = new System.Random(19);

        // palms: a curved ringed trunk and a crown of drooping fronds
        palms = new Mesh[5];
        for (int k = 0; k < palms.Length; k++)
        {
            var kit = new Kit();
            float H = 5.2f + 0.7f * k + (float)rng.NextDouble() * 0.6f;
            float lean = (k % 2 == 0 ? 1f : -1f) * (0.6f + 0.5f * (float)rng.NextDouble());
            Palm(kit, Vector3.zero, H, lean, rng, k);
            palms[k] = Keep(kit.Build("OdPalm" + k));
        }

        // art deco hotels
        string[] walls = { "F8B8C8", "A8E8D0", "C8B8F0", "FFD8B0", "F4F0EA" };
        hotels = new Mesh[4];
        for (int k = 0; k < hotels.Length; k++)
        {
            var kit = new Kit();
            Hotel(kit, L(walls[(k * 2 + 1) % walls.Length]), k, rng);
            hotels[k] = Keep(kit.Build("OdHotel" + k));
        }

        // a lifeguard tower: stilts, a striped cabin, a pyramid roof, a ramp, a flag
        {
            var kit = new Kit();
            Color post = L("F4F0EA"), cabin = L("FFD040"), stripe = L("FF5AA0"), roof = L("38C8D8"), dark = L("3A3040");
            foreach (float sx in new[] { -0.7f, 0.7f })
                foreach (float sz in new[] { -0.6f, 0.6f })
                    kit.Box(new Vector3(sx - 0.07f, 0f, sz - 0.07f), new Vector3(sx + 0.07f, 1.5f, sz + 0.07f), post, 5f);
            kit.Box(new Vector3(-0.95f, 1.45f, -0.85f), new Vector3(0.95f, 1.58f, 0.85f), post, 5f);           // the deck
            kit.Box(new Vector3(-0.75f, 1.58f, -0.65f), new Vector3(0.75f, 2.55f, 0.65f), cabin, 5f);
            kit.Box(new Vector3(-0.76f, 1.95f, -0.66f), new Vector3(0.76f, 2.12f, 0.66f), stripe, 5f);
            kit.Box(new Vector3(-0.5f, 2.18f, -0.67f), new Vector3(0.5f, 2.42f, -0.64f), dark, 6f);             // the window
            kit.Pyramid(new Vector3(0f, 2.55f, 0f), 0.95f, 0.85f, 0.55f, roof, 5f);
            kit.Quad(new Vector3(-0.3f, 0f, 2.0f), new Vector3(-0.3f, 1.5f, 0.85f), new Vector3(0.3f, 1.5f, 0.85f), new Vector3(0.3f, 0f, 2.0f), post, 5f);   // the ramp
            kit.Box(new Vector3(0.6f, 2.5f, 0.5f), new Vector3(0.65f, 3.6f, 0.55f), post, 8f);
            kit.Quad(new Vector3(0.65f, 3.25f, 0.52f), new Vector3(0.65f, 3.6f, 0.52f), new Vector3(1.2f, 3.5f, 0.52f), new Vector3(1.2f, 3.3f, 0.52f), L("FF4060"), 5f, 0.4f);
            lifeguard = Keep(kit.Build("OdLifeguard"));
        }

        // beach umbrellas: a pole and a striped canopy
        umbrellas = new Mesh[3];
        string[][] cols = { new[] { "FF5A8C", "FFF4EC" }, new[] { "38C8D8", "FFF4EC" }, new[] { "FFB040", "FF6A50" } };
        for (int k = 0; k < umbrellas.Length; k++)
        {
            var kit = new Kit();
            kit.Box(new Vector3(-0.04f, 0f, -0.04f), new Vector3(0.04f, 1.7f, 0.04f), L("F4F0EA"), 5f);
            const int seg = 8;
            Vector3 tip = new Vector3(0f, 1.95f, 0f);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * 1.05f, 1.45f, Mathf.Sin(a0) * 1.05f), p1 = new Vector3(Mathf.Cos(a1) * 1.05f, 1.45f, Mathf.Sin(a1) * 1.05f);
                kit.TriOut(tip, p1, p0, new Vector3(0f, 1.0f, 0f), L(cols[k][i % 2]), 5f, 0.05f);
            }
            umbrellas[k] = Keep(kit.Build("OdUmbrella" + k));
        }

        // a promenade lamp post: a slim pole, a glowing globe
        {
            var kit = new Kit();
            kit.Box(new Vector3(-0.06f, 0f, -0.06f), new Vector3(0.06f, 2.6f, 0.06f), L("2E2A3A"), 8f);
            kit.Box(new Vector3(-0.14f, 0f, -0.14f), new Vector3(0.14f, 0.3f, 0.14f), L("2E2A3A"), 8f);
            kit.Blob(new Vector3(0f, 2.78f, 0f), 0.2f, 1f, L("FFD8A0"), 9f, 0f, rng);
            lamp = Keep(kit.Build("OdLamp"));
        }
    }

    static void Palm(Kit kit, Vector3 foot, float H, float lean, System.Random rng, int variant)
    {
        Color trunk = L(variant % 2 == 0 ? "9A7A60" : "8A6C58");
        Color[] greens = { L("5CB84A"), L("48A040"), L("6CC858") };
        const int segs = 7;
        Vector3 prev = foot;
        float r0 = 0.24f;
        Vector3 dirSide = new Vector3(1f, 0f, 0.3f).normalized;
        for (int s = 1; s <= segs; s++)
        {
            float f = s / (float)segs;
            Vector3 p = foot + Vector3.up * H * f + dirSide * lean * f * f;
            float r1 = Mathf.Lerp(0.24f, 0.13f, f);
            kit.Cylinder(prev, r0, (p - prev).magnitude, 6, trunk, 3f, r1, (p - prev) - Vector3.up * (p - prev).magnitude);
            prev = p; r0 = r1;
        }
        Vector3 crown = prev;
        // coconuts
        for (int i = 0; i < 3; i++)
        {
            float a = i * 2.1f;
            kit.Blob(crown + new Vector3(Mathf.Cos(a) * 0.18f, -0.18f, Mathf.Sin(a) * 0.18f), 0.13f, 1f, L("6A4A2A"), 3f, 0f, rng);
        }
        // fronds: drooping strips with a folded rib, swaying more toward the tip
        int nf = 9;
        for (int i = 0; i < nf; i++)
        {
            float az = i * Mathf.PI * 2f / nf + (float)rng.NextDouble() * 0.4f;
            Vector3 dir = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float len = 2.3f + 0.6f * (float)rng.NextDouble();
            float rise = 0.55f + 0.3f * (float)rng.NextDouble();
            Color g = greens[(i + variant) % greens.Length];
            const int fs = 6;
            Vector3 a0 = crown, l0 = crown, r0f = crown;
            for (int s = 1; s <= fs; s++)
            {
                float f = s / (float)fs;
                Vector3 c = crown + dir * len * f + Vector3.up * (rise * f - 1.9f * f * f) * len * 0.5f;
                float w = 0.42f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, f * 1.15f)) + 0.04f;
                Vector3 lft = c + side * w - Vector3.up * w * 0.35f;
                Vector3 rgt = c - side * w - Vector3.up * w * 0.35f;
                float sw0 = (s - 1) / (float)fs, sw1 = f;
                kit.Quad(a0, l0, lft, c, g, 4f, sw1);
                kit.Quad(a0, c, rgt, r0f, g * 0.85f, 4f, sw1);
                a0 = c; l0 = lft; r0f = rgt;
                _ = sw0;
            }
        }
    }

    static void Hotel(Kit kit, Color wall, int k, System.Random rng)
    {
        Color white = L("FBF6F0"), trim = L("FFFFFF"), win = L("3A5070"), dark = L("3A3044");
        Color neonA = k % 2 == 0 ? L("FF3CAC") : L("30E8FF"), neonB = k % 2 == 0 ? L("30E8FF") : L("FF3CAC");
        float w = 2.6f + 0.5f * k, d = 1.8f, h = 4.2f + 0.8f * (k % 3);
        // the main block, a base band
        kit.Box(new Vector3(-w, 0f, -d), new Vector3(w, h, d), wall, 5f);
        kit.Box(new Vector3(-w - 0.05f, 0f, -d - 0.05f), new Vector3(w + 0.05f, 0.5f, d + 0.05f), white, 5f);
        // eyebrow ledges + ribbon windows on every floor (front and back)
        int floors = Mathf.FloorToInt((h - 0.8f) / 1.1f);
        for (int f = 0; f < floors; f++)
        {
            float y = 0.9f + f * 1.1f;
            foreach (float sz in new[] { -1f, 1f })
            {
                float z = sz * d;
                kit.Box(new Vector3(-w * 0.86f, y, z - (sz < 0 ? 0.04f : 0f)), new Vector3(w * 0.86f, y + 0.5f, z + (sz > 0 ? 0.04f : 0f)), win, 6f);
                kit.Box(new Vector3(-w * 0.9f, y + 0.62f, z - (sz < 0 ? 0.35f : 0f)), new Vector3(w * 0.9f, y + 0.72f, z + (sz > 0 ? 0.35f : 0f)), trim, 5f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * w;
                kit.Box(new Vector3(x - (sx < 0 ? 0.04f : 0f), y, -d * 0.7f), new Vector3(x + (sx > 0 ? 0.04f : 0f), y + 0.5f, d * 0.7f), win, 6f);
            }
        }
        // a cornice + a neon tube under it
        kit.Box(new Vector3(-w - 0.15f, h, -d - 0.15f), new Vector3(w + 0.15f, h + 0.22f, d + 0.15f), white, 5f);
        kit.Box(new Vector3(-w - 0.16f, h - 0.1f, -d - 0.16f), new Vector3(w + 0.16f, h - 0.03f, d + 0.16f), neonA, 7f);
        // the deco centre fin rising over the roof, outlined in neon, with a stepped crown
        float fw = 0.45f;
        kit.Box(new Vector3(-fw, 0.5f, -d - 0.25f), new Vector3(fw, h + 1.6f, -d + 0.4f), white, 5f);
        kit.Box(new Vector3(-fw * 0.65f, h + 1.6f, -d - 0.15f), new Vector3(fw * 0.65f, h + 2.1f, -d + 0.3f), white, 5f);
        kit.Box(new Vector3(-0.06f, h + 2.1f, -d + 0.02f), new Vector3(0.06f, h + 2.8f, -d + 0.14f), white, 5f);   // a spire
        kit.Box(new Vector3(-fw - 0.04f, 0.6f, -d - 0.27f), new Vector3(-fw + 0.04f, h + 1.6f, -d - 0.2f), neonB, 7f);
        kit.Box(new Vector3(fw - 0.04f, 0.6f, -d - 0.27f), new Vector3(fw + 0.04f, h + 1.6f, -d - 0.2f), neonB, 7f);
        // a rounded corner tower on some
        if (k % 2 == 1) kit.Cylinder(new Vector3(w, 0f, d), 0.9f, h + 0.5f, 10, wall, 5f);
        // the door canopy + a small sign glow
        kit.Box(new Vector3(-1.0f, 1.1f, -d - 0.7f), new Vector3(1.0f, 1.25f, -d), neonA * 0.6f + white * 0.4f, 5f);
        kit.Box(new Vector3(-0.5f, 0f, -d - 0.02f), new Vector3(0.5f, 1.05f, -d), dark, 8f);
        _ = rng;
    }

    // ------------------------------------------------------------------ the mesh kit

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

        public void Pyramid(Vector3 b, float hx, float hz, float h, Color col, float kind)
        {
            Vector3 tip = b + Vector3.up * h;
            Vector3[] q = { b + new Vector3(-hx, 0, -hz), b + new Vector3(hx, 0, -hz), b + new Vector3(hx, 0, hz), b + new Vector3(-hx, 0, hz) };
            Vector3 inside = b + Vector3.up * h * 0.3f;
            for (int i = 0; i < 4; i++) TriOut(q[i], q[(i + 1) % 4], tip, inside, col, kind);
            TriOut(q[0], q[1], q[2], b + Vector3.up, col * 0.5f, kind);
            TriOut(q[0], q[2], q[3], b + Vector3.up, col * 0.5f, kind);
        }

        // A soft low-poly blob; `sway` rides in the vertex alpha.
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
                    float j = (x == seg || y == 0 || y == rings) ? 1f : 0.9f + (float)rng.NextDouble() * 0.2f;
                    Vert(centre + Vector3.Scale(n * r * j, new Vector3(1f, squash, 1f)), n, col, kind, sway);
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

        /// <summary>rootFeet: every vertex at y = 0 is marked (uv.y = 1) for OdProp to pull far down - a rooted column.</summary>
        public Mesh Build(string name, bool rootFeet = false)
        {
            if (rootFeet)
                for (int i = 0; i < v.Count; i++)
                    if (v[i].y <= 1e-4f) uv[i] = new Vector2(uv[i].x, 1f);
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(nr); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
