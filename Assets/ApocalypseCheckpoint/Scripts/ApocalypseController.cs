using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Apocalypse" (MainScene prop camera 3.12, design 11 of the Neon levels - Tools > Neon Levels > Build Apocalypse): an
/// abandoned city taken back by plants, painted in gouache after the user's reference (an orange tram on overgrown
/// rails between ruined towers).
///   Backdrop  ApBackdrop on a camera quad: the painted sky, two layers of far towers, the canopy
///   City      ruined buildings, rusted bridges (some with a stranded tram) and floating rocks on a world grid round the
///             camera (ApMesh templates, one material, pooled). They are drawn in a depth slab behind the track
///             (ApProp _Slab) so nothing can ever hide a leg, and sink into the air below the runner
///   Clouds    the depth fade: two patchy painted cloud decks below the runner (ApProp kind 7). No fog colour is ever laid
///             on the city (the user disliked blue and cream fog); buildings are rooted far below, so none can float
///   Murals    some building walls carry art that watches the runner: a blinking eye, a waving figure, a sign
///   Creepers  foliage hanging from the legs: one small mesh per leg, a few curtains at random places and lengths (some
///             five cubes long) - never the same twice, most legs keep clear stretches
///   Air       drifting leaves and pollen behind the track
///   HUD       creepers hanging from the score / coin pills while the runner is in the level
/// Legs, runner and obstacles are painted by ApLeg.hlsl / NeonRunner / ObstacleThemes312. Purely visual: it never
/// touches gameplay or the camera; everything it makes is removed when the level leaves the screen.
/// </summary>
[DefaultExecutionOrder(1047)]   // after NeonLevelsController (1030) ... MooController (1046)
public class ApocalypseController : MonoBehaviour
{
    public const int Design = 11;
    const int SegWindow = 90;   // the newest legs of the generator (older ones are long gone)

    [Header("Materials")]
    public Material backdropMaterial;
    public Material cityMaterial;
    public Material vineMaterial;
    public Material hudMaterial;
    public Material leafMaterial;

    [Header("City")]
    public float cell = 16f;
    [Tooltip("How far round the camera's focus the city stands, in orthographic sizes (+ 24 units).")]
    public float cityReach = 2.6f;
    [Range(0f, 1f)] public float density = 0.5f;
    [Tooltip("The city stands along the track: full density within x units of it (ground plane), thinning to farDensity of that by y.")]
    public Vector2 corridor = new Vector2(12f, 40f);
    [Range(0f, 1f)] public float farDensity = 0.06f;
    [Range(0f, 1f)] public float towerShare = 0.1f;
    [Range(0f, 1f)] public float bridgeShare = 0.12f;
    [Range(0f, 1f)] public float rockShare = 0.16f;
    [Tooltip("A roof this close to the track (units, on the ground plane) is kept this far below it.")]
    public float pathKeepOut = 3f, pathDrop = 7f;
    public int spawnsPerFrame = 1;
    [Tooltip("Depth below the runner where the city starts to sink into the air.")]
    public float sinkStart = 10f;
    public float slabSpan = 6f;

    [Header("Cloud decks (the depth fade)")]
    [Tooltip("How far below the runner the two decks float.")]
    public Vector2 deckDepth = new Vector2(17f, 38f);
    [Tooltip("Noise a spot needs to be cloud, per deck (lower = thicker).")]
    public Vector2 deckThreshold = new Vector2(0.58f, 0.49f);

    [Header("Creepers on the legs")]
    [Range(0f, 1f)] public float legChance = 0.75f;
    [Tooltip("Curtains per cube of leg (at most).")]
    public float perCube = 0.3f;
    public float longest = 5f;

    [Header("Air")]
    public float wind = 0.11f;
    [Tooltip("The backdrop sky at the horizon (clean cloud light). The city takes NO fog colour: it dissolves into brush dabs.")]
    public Color haze = new Color(1f, 0.93f, 0.86f, 1f);
    [Tooltip("The same mist high on screen (a touch more peach).")]
    public Color skyMid = new Color(0.99f, 0.86f, 0.7f, 1f);
    [Range(0f, 0.9f)] public float fogVeil = 0f;
    [Range(0f, 1f)] public float fogHaze = 0.1f;
    public float fogEaseSeconds = 1.5f;

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CubeRailRunner runner;
    public CameraParentRotator rig;
    public NeonLevelsController neon;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int SlabId = Shader.PropertyToID("_ApSlab");
    static readonly int LightId = Shader.PropertyToID("_ApLight");
    static readonly int HazeId = Shader.PropertyToID("_ApHaze");
    static readonly int SkyId = Shader.PropertyToID("_ApSky");
    static readonly int WindId = Shader.PropertyToID("_ApWind");

    public static bool OnScreen { get; private set; }

    Camera cam;
    Transform worldRoot;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    bool wasOn;
    Vector3 lastCam;
    float runnerY;

    // city
    Mesh[] buildings, rocks, bridges;
    class Inst { public GameObject go; public MeshFilter mf; public float top; public Vector3 pos; public float offset; public bool sinking; }
    // Nothing pops: a new piece of city RISES out of the clouds to its place, one that leaves SINKS back into them.
    readonly List<Inst> moving = new List<Inst>();
    readonly Dictionary<Vector2Int, Inst> live = new Dictionary<Vector2Int, Inst>();
    readonly Stack<Inst> pool = new Stack<Inst>();
    readonly List<Vector2Int> pending = new List<Vector2Int>();
    readonly List<Vector2Int> scratch = new List<Vector2Int>();
    Vector2Int lastCell = new Vector2Int(int.MinValue, 0);
    float lastReach, lastScanY;

    // cloud decks
    readonly GameObject[] decks = new GameObject[2];
    readonly Mesh[] deckMeshes = new Mesh[2];

    // creepers
    class Vine { public GameObject go; public Mesh mesh; public int stamp; public Renderer leg; }
    readonly Dictionary<DynamicPathGenerator.Segment, Vine> vines = new Dictionary<DynamicPathGenerator.Segment, Vine>();
    readonly List<DynamicPathGenerator.Segment> vineScratch = new List<DynamicPathGenerator.Segment>();
    int stamp;

    // air + fog
    ParticleSystem leaves;
    bool airOn;
    ChasmFog chasm;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    bool fogCaptured;

    // hud
    readonly List<RawImage> hudVines = new List<RawImage>();
    float hudAlpha, hudNextScan;

    public void ApplyDefaults()
    {
        cell = 16f; cityReach = 2.6f; density = 0.5f; corridor = new Vector2(12f, 40f); farDensity = 0.06f; towerShare = 0.1f; bridgeShare = 0.12f; rockShare = 0.16f;
        deckDepth = new Vector2(17f, 38f); deckThreshold = new Vector2(0.58f, 0.49f);
        pathKeepOut = 3f; pathDrop = 7f; spawnsPerFrame = 1; sinkStart = 10f; slabSpan = 6f;
        legChance = 0.75f; perCube = 0.3f; longest = 5f; wind = 0.11f;
        haze = new Color(1f, 0.93f, 0.86f, 1f); skyMid = new Color(0.99f, 0.86f, 0.7f, 1f);
        fogVeil = 0f; fogHaze = 0.1f; fogEaseSeconds = 1.5f;
    }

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
        worldRoot = new GameObject("ApocalypseWorld").transform;
        BuildBackdrop();
        BuildAir();
    }

    void OnDisable()
    {
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        SetAir(false);
        ClearAll();
        SetHud(0f, true);
        wasOn = false;
        OnScreen = false;
    }

    void OnDestroy()
    {
        if (backdropMesh != null) Destroy(backdropMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
        if (worldRoot != null) Destroy(worldRoot.gameObject);
        foreach (Mesh dm in deckMeshes) if (dm != null) Destroy(dm);
        foreach (Mesh[] set in new[] { buildings, rocks, bridges })
            if (set != null) foreach (Mesh m in set) if (m != null) Destroy(m);
        foreach (RawImage r in hudVines) if (r != null) Destroy(r.gameObject);
    }

    void LateUpdate()
    {
        Vector4 look = Shader.GetGlobalVector(LookId);
        bool onA = Mathf.Abs(look.x - Design) < 0.5f, onB = Mathf.Abs(look.y - Design) < 0.5f;
        OnScreen = onA || onB;
        bool runnerHere = Mathf.Abs(look.z - Design) < 0.5f;

        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        UpdateFog(OnScreen);
        SetAir(runnerHere);
        UpdateHud(runnerHere);
        if (!OnScreen || cam == null || runner == null)
        {
            if (wasOn) ClearAll();
            wasOn = false;
            SetDecks(false);
            return;
        }
        Vector3 cp = cam.transform.position;
        bool teleport = wasOn && (cp - lastCam).sqrMagnitude > 1600f;   // a restart / checkpoint jump
        if (teleport) ClearAll();
        lastCam = cp;
        float ry = runner.transform.position.y;
        runnerY = !wasOn || teleport ? ry : Mathf.Lerp(runnerY, ry, 1f - Mathf.Exp(-Time.deltaTime * 2f));
        wasOn = true;

        PushGlobals();
        UpdateDecks();
        UpdateCity();
        AnimateCity(Time.deltaTime);
        UpdateVines();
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
        Vector3 l = (-r * 0.6f + Vector3.up * 0.8f - f * 0.35f).normalized;   // the sun: upper left, a little toward the camera
        Shader.SetGlobalVector(LightId, new Vector4(l.x, l.y, l.z, 0f));
        Color h = haze.linear, s = skyMid.linear;
        Shader.SetGlobalVector(HazeId, new Vector4(h.r, h.g, h.b, runnerY));
        Shader.SetGlobalVector(SkyId, new Vector4(s.r, s.g, s.b, sinkStart));
        Shader.SetGlobalVector(WindId, new Vector4(Mathf.Repeat(Time.time, 600f), wind, 0f, 0f));
    }

    // ------------------------------------------------------------------ cloud decks

    void SetDecks(bool on)
    {
        foreach (GameObject d in decks) if (d != null && d.activeSelf != on) d.SetActive(on);
    }

    /// <summary>The two decks follow the camera on the ground plane (snapped, so the world-anchored cloud shapes never
    /// swim) and the runner's eased height.</summary>
    void UpdateDecks()
    {
        if (cityMaterial == null) return;
        Vector3 focus = Focus();
        for (int i = 0; i < decks.Length; i++)
        {
            if (decks[i] == null)
            {
                deckMeshes[i] = ApMesh.CloudDeck(420f, i == 0 ? deckThreshold.x : deckThreshold.y, i * 2.3f + 1f);
                var go = new GameObject("ApCloudDeck" + i);
                go.transform.SetParent(worldRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = deckMeshes[i];
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = cityMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                decks[i] = go;
            }
            if (!decks[i].activeSelf) decks[i].SetActive(true);
            float depth = i == 0 ? deckDepth.x : deckDepth.y;
            decks[i].transform.position = new Vector3(Mathf.Round(focus.x / 16f) * 16f, runnerY - depth, Mathf.Round(focus.z / 16f) * 16f);
        }
    }

    // ------------------------------------------------------------------ the city

    void BuildTemplates()
    {
        buildings = new Mesh[6];
        for (int i = 0; i < buildings.Length; i++) buildings[i] = ApMesh.Building(i + 1);
        rocks = new Mesh[3];
        for (int i = 0; i < rocks.Length; i++) rocks[i] = ApMesh.FloatingRock(i + 1);
        bridges = new Mesh[3];
        for (int i = 0; i < bridges.Length; i++) bridges[i] = ApCity.Bridge(i + 1);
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
        if (buildings == null) BuildTemplates();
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
            // nearest first (a fresh start fills the screen before its edges)
            pending.Sort((a, b) => (b - c0).sqrMagnitude.CompareTo((a - c0).sqrMagnitude));
            scratch.Clear();
            // out of reach, or left far below a climbing track (roof off screen, or under the lower cloud deck): the cell is free again (it
            // is re-rolled at the track's new height)
            float lost = runner.transform.position.y - 30f, sunk = runner.transform.position.y - deckDepth.y - 4f;
            foreach (var kv in live)
                if (((Vector2)(kv.Key - c0)).magnitude * cell > reach + cell * 1.5f || (kv.Value != null && kv.Value.top < lost && (kv.Value.top < sunk || OffScreen(kv.Value)))) scratch.Add(kv.Key);
            foreach (Vector2Int k in scratch) { Sink(live[k]); live.Remove(k); }
        }
        bool instant = live.Count == 0 && moving.Count == 0;   // entering the level / a restart: the city is simply there
        int budget = instant ? 400 : spawnsPerFrame;
        while (budget-- > 0 && pending.Count > 0)
        {
            Vector2Int k = pending[pending.Count - 1];
            pending.RemoveAt(pending.Count - 1);
            if (!live.TryGetValue(k, out Inst have) || have == null) live[k] = Spawn(k, instant);
        }
    }

    Inst Spawn(Vector2Int k, bool instant)
    {
        var rng = new System.Random(k.x * 73856093 ^ k.y * 19349663 ^ 0x5bd1e995);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        double roll = rng.NextDouble();
        Vector3 centre = new Vector3((k.x + 0.5f) * cell, 0f, (k.y + 0.5f) * cell);
        float along = PathDistance(centre, false, false);
        float share = Mathf.Lerp(1f, farDensity, Mathf.InverseLerp(corridor.x, corridor.y, along));
        if (roll > density * share) return null;
        double pick = rng.NextDouble();
        Mesh mesh;
        float top;
        float foot = 6.5f;
        bool bridge = false;
        float py = Mathf.Round(runner.transform.position.y);
        if (pick < rockShare) { mesh = rocks[rng.Next(rocks.Length)]; top = py + F(-14f, 3f); foot = 5f; }
        else if (pick < rockShare + bridgeShare) { mesh = bridges[rng.Next(bridges.Length)]; top = py + F(-12f, 4f); foot = 9f; bridge = true; }
        else
        {
            mesh = buildings[rng.Next(buildings.Length)];
            double h = rng.NextDouble();
            top = py + (h < towerShare ? F(4f, 16f) : h < 0.4f ? F(-8f, -1f) : F(-26f, -8f));
        }
        Vector3 pos = new Vector3((k.x + 0.5f + F(-0.22f, 0.22f)) * cell, 0f, (k.y + 0.5f + F(-0.22f, 0.22f)) * cell);
        int quarter = rng.Next(4);
        float pd = PathDistance(pos, bridge && (quarter & 1) == 0, bridge && (quarter & 1) == 1);
        if (pd < foot + pathKeepOut) top = Mathf.Min(top, py - pathDrop - F(0f, 8f));
        pos.y = top;

        Inst inst = pool.Count > 0 ? pool.Pop() : NewInst();
        inst.mf.sharedMesh = mesh;
        inst.top = top + 14f;   // roof + what stands on it
        inst.pos = pos;
        inst.sinking = false;
        // it starts under the lower cloud deck and rises through it
        inst.offset = instant ? 0f : Mathf.Min(-12f, (runner.transform.position.y - deckDepth.y - 24f) - (top + 16f));
        inst.go.transform.SetPositionAndRotation(pos + Vector3.up * inst.offset, Quaternion.Euler(0f, quarter * 90f, 0f));
        inst.go.SetActive(true);
        if (!instant) moving.Add(inst);
        return inst;
    }

    bool OffScreen(Inst i)
    {
        Vector3 vp = cam.WorldToViewportPoint(i.go.transform.position + Vector3.up * 8f);
        return vp.x < -0.5f || vp.x > 1.5f || vp.y < -0.25f || vp.y > 1.6f;
    }

    Inst NewInst()
    {
        var go = new GameObject("ApCity");
        go.transform.SetParent(worldRoot, false);
        var inst = new Inst { go = go, mf = go.AddComponent<MeshFilter>() };
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = cityMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        return inst;
    }

    void Release(Inst i)
    {
        if (i == null || i.go == null) return;   // the scene is unloading (OnDisable after its objects were destroyed)
        i.go.SetActive(false);
        pool.Push(i);
    }

    /// <summary>The piece leaves by sinking into the clouds (its cell is free at once; it is pooled when it is gone).</summary>
    void Sink(Inst i)
    {
        if (i == null) return;
        if (!i.sinking && !moving.Contains(i)) moving.Add(i);
        i.sinking = true;
    }

    void AnimateCity(float dt)
    {
        for (int k = moving.Count - 1; k >= 0; k--)
        {
            Inst i = moving[k];
            if (i.sinking)
            {
                i.offset -= dt * (5f + -i.offset * 0.8f);            // eases away, then drops faster under the clouds
                if (i.offset < -90f) { Release(i); moving.RemoveAt(k); continue; }
            }
            else
            {
                i.offset = Mathf.Lerp(i.offset, 0f, 1f - Mathf.Exp(-dt * 1.3f));
                i.offset = Mathf.MoveTowards(i.offset, 0f, dt * 1.2f);
                if (i.offset > -0.01f) { i.offset = 0f; moving.RemoveAt(k); }
            }
            i.go.transform.position = i.pos + Vector3.up * i.offset;
        }
    }

    /// <summary>Distance on the ground plane from a point to the laid track (a bridge counts along its length too).</summary>
    float PathDistance(Vector3 p, bool longX, bool longZ)
    {
        float best = 1e6f;
        if (pathGen == null) return best;
        var q = new Vector2(p.x, p.z);
        {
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
        }
        return best;
    }

    // ------------------------------------------------------------------ creepers hanging from the legs

    void UpdateVines()
    {
        if (vineMaterial == null || pathGen == null) return;
        stamp++;
        {
            int count = pathGen.SegmentCount;
            for (int si = Mathf.Max(0, count - SegWindow); si < count; si++)
            {
                var seg = pathGen.SegmentAt(si);
                if (seg == null || seg.cubes.Count == 0 || seg.cubes[0] == null) continue;
                if (!vines.TryGetValue(seg, out Vine vn)) { vn = BuildVine(seg); vines[seg] = vn; }
                if (vn != null)
                {
                    vn.stamp = stamp;
                    // creepers show with their leg: not while it is hidden (its PathVisual renderer off) or a see-through
                    // ghost (PathDepthShading)
                    bool solid = vn.leg != null && vn.leg.enabled && vn.leg.gameObject.activeInHierarchy && vn.leg.sharedMaterial != null && !vn.leg.sharedMaterial.name.EndsWith("(Ghost)");
                    if (vn.go.activeSelf != solid) vn.go.SetActive(solid);
                }
            }
        }
        vineScratch.Clear();
        foreach (var kv in vines)
        {
            Vine vn = kv.Value;
            bool gone = kv.Key.cubes.Count == 0 || kv.Key.cubes[0] == null || !kv.Key.cubes[0].activeInHierarchy;
            if (vn == null ? gone || vines.Count > 400 : vn.stamp != stamp || gone) vineScratch.Add(kv.Key);
        }
        foreach (var seg in vineScratch) { DropVine(vines[seg]); vines.Remove(seg); }
    }

    void DropVine(Vine vn)
    {
        if (vn == null) return;
        if (vn.go != null) Destroy(vn.go);
        if (vn.mesh != null) Destroy(vn.mesh);
    }

    /// <summary>The creepers of one leg (null = this leg has none): curtains at random places along both sides, most short,
    /// a few as long as `longest` cubes. Level legs only.</summary>
    Vine BuildVine(DynamicPathGenerator.Segment seg)
    {
        GameObject first = seg.cubes[0], last = seg.cubes[seg.cubes.Count - 1];
        if (first == null || last == null) return null;
        // the runways through a zone door and very long straights stay clean (their creepers read as detached clumps).
        // Boost legs DO get creepers: a level opened from the level pick starts with a long fast-mode run of boost legs,
        // and skipping them left the whole opening of the level bare (user report 2026-11-29).
        if (seg.portalRole != 0 || seg.cubes.Count > 60) return null;
        Vector3 a = first.transform.position, b = last.transform.position;
        Vector3 dir = b - a;
        float s = pathGen.cubeSize;
        if (Mathf.Abs(dir.y) > 0.5f * s) return null;                     // a vertical leg: the shader's ivy only
        float L = dir.magnitude + s;
        dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : first.transform.forward;
        var rng = new System.Random(seg.serial * 9176 + 131);
        float F(float x, float y) => x + (float)rng.NextDouble() * (y - x);
        if (rng.NextDouble() > legChance) return null;
        int max = Mathf.Max(1, Mathf.FloorToInt(L / s * perCube));
        int count = rng.Next(Mathf.Max(1, (max + 1) / 2), max + 1);   // at least half the leg's share: reads at the far zoom
        Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
        Vector3 start = a - dir * (s * 0.5f);
        var m = new ApMesh();
        for (int i = 0; i < count; i++)
        {
            float w = F(0.55f, 1.7f) * s;
            if (w > L - 0.3f * s) w = L - 0.3f * s;
            float u = F(0.15f * s, L - 0.15f * s - w);
            double p = rng.NextDouble();
            float len = (p < 0.5 ? F(0.7f, 1.6f) : p < 0.82 ? F(1.6f, 3f) : F(3f, longest)) * s;
            float sd = rng.Next(2) == 0 ? 1f : -1f;
            Vector3 n = side * sd;
            Vector3 tl = start + dir * u + n * (s * 0.5f + 0.035f * s) + Vector3.up * (s * 0.5f);
            m.Curtain(tl, dir * w, len, n, F(0f, 60f), 2f * s, 4, true);
            // now and then the same creeper spills down the other side as well
            if (rng.NextDouble() < 0.25)
                m.Curtain(tl - n * (s + 0.07f * s), dir * w, F(0.6f, 1.8f) * s, -n, F(0f, 60f), 2f * s, 4, true);
        }
        if (m.VertexCount == 0) return null;
        var vn = new Vine { mesh = m.Build("ApVine" + seg.serial) };
        GameObject midCube = seg.cubes[seg.cubes.Count / 2];
        if (midCube != null)
        {
            Transform pv = midCube.transform.Find("PathVisual");
            vn.leg = pv != null ? pv.GetComponent<Renderer>() : midCube.GetComponentInChildren<Renderer>();
        }
        vn.go = new GameObject("ApVine");
        vn.go.transform.SetParent(worldRoot, false);
        vn.go.AddComponent<MeshFilter>().sharedMesh = vn.mesh;
        var mr = vn.go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = vineMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        return vn;
    }

    void ClearAll()
    {
        foreach (var kv in live) if (kv.Value != null && !kv.Value.sinking) Release(kv.Value);
        live.Clear();
        foreach (Inst i in moving) if (i.sinking) Release(i);
        moving.Clear();
        pending.Clear();
        lastCell = new Vector2Int(int.MinValue, 0);
        foreach (var kv in vines) DropVine(kv.Value);
        vines.Clear();
    }

    // ------------------------------------------------------------------ air: leaves and pollen behind the track

    void BuildAir()
    {
        if (leafMaterial == null || cam == null) return;
        var go = new GameObject("ApocalypseLeaves");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 6f);
        go.SetActive(false);
        leaves = go.AddComponent<ParticleSystem>();
        leaves.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = leaves.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        main.startSpeed = 0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(new Color(0.55f, 0.75f, 0.22f), 0f), new GradientColorKey(new Color(0.95f, 0.9f, 0.45f), 0.5f), new GradientColorKey(new Color(1f, 0.98f, 0.86f), 1f) },
                     new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.85f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
        var em = leaves.emission;
        em.rateOverTime = 14f;
        var shape = leaves.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var vel = leaves.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.5f, 0.9f);
        vel.y = new ParticleSystem.MinMaxCurve(-1.1f, -0.4f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        var noise = leaves.noise;
        noise.enabled = true;
        noise.strength = 0.8f;
        noise.frequency = 0.2f;
        noise.scrollSpeed = 0.15f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        var col = leaves.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = leafMaterial;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
    }

    void SetAir(bool on)
    {
        if (leaves == null || on == airOn) return;
        airOn = on;
        if (!on) { leaves.Stop(true, ParticleSystemStopBehavior.StopEmitting); return; }
        leaves.gameObject.SetActive(true);
        float h = cam.orthographic ? cam.orthographicSize : 20f;
        float w = h * Mathf.Max(cam.aspect, 0.4f);
        var shape = leaves.shape;
        shape.scale = new Vector3(w * 2.4f, h * 2.4f, 4f);
        leaves.Play(true);
    }

    // ------------------------------------------------------------------ sky quad + fog

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("ApocalypseBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 2f);
        backdropMesh = new Mesh { name = "ApocalypseBackdropQuad" };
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

    // ------------------------------------------------------------------ HUD: creepers hanging from the pills

    void UpdateHud(bool on)
    {
        if (hudMaterial == null) return;
        if (on && Time.unscaledTime > hudNextScan)
        {
            hudNextScan = Time.unscaledTime + 2f;
            ScanHud();
        }
        SetHud(Mathf.MoveTowards(hudAlpha, on ? 1f : 0f, Time.unscaledDeltaTime * 1.5f), false);
    }

    void SetHud(float alpha, bool force)
    {
        if (!force && Mathf.Approximately(alpha, hudAlpha)) { if (alpha > 0f) FitHud(); return; }
        hudAlpha = alpha;
        foreach (RawImage r in hudVines)
        {
            if (r == null) continue;
            r.color = new Color(1f, 1f, 1f, alpha);
            if (r.gameObject.activeSelf != alpha > 0f) r.gameObject.SetActive(alpha > 0f);
        }
        if (alpha > 0f) FitHud();
    }

    /// <summary>Every pill of the game HUD (score, pause, coins, diamonds) gets a creeper child, drawn over the pill and
    /// under its text / icons.</summary>
    void ScanHud()
    {
        int n = 0;
        var imgs = new List<Image>();
        foreach (string cn in new[] { "Hud36Canvas", "CoinHUDCanvas" })
        {
            var canvasGo = GameObject.Find(cn);
            if (canvasGo != null) imgs.AddRange(canvasGo.GetComponentsInChildren<Image>(true));
        }
        foreach (Image img in imgs)
        {
            if (img.sprite == null || (img.sprite != MenuIcons.Pill && img.name.IndexOf("pill", System.StringComparison.OrdinalIgnoreCase) < 0 && !img.name.EndsWith("Counter"))) continue;
            var rt = img.rectTransform;
            if (rt.rect.height < 70f || rt.rect.width < 90f) continue;
            if (rt.Find("ApHudVine") != null) { n++; continue; }
            var go = new GameObject("ApHudVine", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
            go.GetComponent<LayoutElement>().ignoreLayout = true;   // the pills lay their children out: the creeper is not one of them
            var vr = (RectTransform)go.transform;
            vr.SetParent(rt, false);
            vr.SetAsFirstSibling();
            vr.anchorMin = new Vector2(0f, 1f);
            vr.anchorMax = new Vector2(1f, 1f);
            vr.pivot = new Vector2(0.5f, 1f);
            var raw = go.GetComponent<RawImage>();
            raw.material = hudMaterial;
            raw.raycastTarget = false;
            raw.color = new Color(1f, 1f, 1f, hudAlpha);
            go.SetActive(hudAlpha > 0f);
            hudVines.Add(raw);
            n++;
        }
        hudVines.RemoveAll(r => r == null);
    }

    void FitHud()
    {
        for (int i = 0; i < hudVines.Count; i++)
        {
            RawImage r = hudVines[i];
            if (r == null) continue;
            var parent = (RectTransform)r.transform.parent;
            float ph = parent.rect.height, pw = parent.rect.width;
            float inset = ph * 0.16f, w = Mathf.Max(20f, pw - inset * 2f), h = ph * 0.7f + 110f;
            var vr = r.rectTransform;
            vr.anchoredPosition = new Vector2(0f, 10f);
            vr.sizeDelta = new Vector2(-inset * 2f, h);
            // uv = hundredths of the reference pixels: x across, y from -h (bottom) to 0 (where it hangs from)
            r.uvRect = new Rect(i * 37f, -h / 100f, w / 100f, h / 100f);
        }
    }
}

/// <summary>The city's larger set pieces.</summary>
public static class ApCity
{
    /// <summary>A rusted truss bridge (34 long, along x, deck at y = 0) with creepers hanging under it; some carry a
    /// stranded orange tram, as in the reference.</summary>
    public static Mesh Bridge(int seed)
    {
        var rng = new System.Random(seed * 3571 + 3);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        Color rust = ApMesh.Rgb(184, 98, 50), dark = ApMesh.Rgb(96, 60, 54), deck = ApMesh.Rgb(150, 132, 112);
        const float half = 17f, wd = 2.1f;
        m.Box(new Vector3(-half, -1.1f, -wd), new Vector3(half, 0f, wd), rust, ApMesh.Paint, deck, ApMesh.Roof, seed);
        // trusses on both sides: a top chord and posts
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            float z0 = sgn * wd - 0.18f, z1 = sgn * wd + 0.18f;
            m.Box(new Vector3(-half, 2.5f, z0), new Vector3(half, 2.9f, z1), rust, ApMesh.Paint, rust, ApMesh.Paint, seed + 1);
            for (float x = -half; x <= half - 0.3f; x += 3.4f)
                m.Box(new Vector3(x, 0f, z0), new Vector3(x + 0.36f, 2.5f, z1), (Mathf.RoundToInt(x) & 1) == 0 ? rust : dark, ApMesh.Paint, rust, ApMesh.Paint, seed + 2);
        }
        // piers at both ends, lost in the air below
        m.Box(new Vector3(-half, -60f, -wd * 0.7f), new Vector3(-half + 2.4f, -1.1f, wd * 0.7f), ApMesh.Rgb(206, 192, 164), ApMesh.Facade, deck, ApMesh.Paint, seed + 3);
        m.Box(new Vector3(half - 2.4f, -60f, -wd * 0.7f), new Vector3(half, -1.1f, wd * 0.7f), ApMesh.Rgb(206, 192, 164), ApMesh.Facade, deck, ApMesh.Paint, seed + 4);
        // a stranded tram
        if (seed % 3 != 0)
        {
            float x0 = F(-11f, 1f);
            Color orange = ApMesh.Rgb(240, 142, 38), glass = ApMesh.Rgb(44, 70, 86), cream = ApMesh.Rgb(238, 224, 190);
            m.Box(new Vector3(x0, 0f, -1.25f), new Vector3(x0 + 9.5f, 0.5f, 1.25f), dark, ApMesh.Paint, dark, ApMesh.Paint, seed + 5);
            m.Box(new Vector3(x0, 0.5f, -1.3f), new Vector3(x0 + 9.5f, 3.1f, 1.3f), orange, ApMesh.Paint, cream, ApMesh.Paint, seed + 6);
            for (int sgn = -1; sgn <= 1; sgn += 2)
                for (float x = x0 + 0.7f; x < x0 + 8.6f; x += 1.65f)
                    m.Box(new Vector3(x, 1.7f, sgn * 1.3f - 0.05f), new Vector3(x + 1.2f, 2.7f, sgn * 1.3f + 0.05f), glass, ApMesh.Paint, glass, ApMesh.Paint, seed + 7);
            m.Box(new Vector3(x0 - 0.05f, 1.6f, -0.95f), new Vector3(x0 + 0.05f, 2.7f, 0.95f), glass, ApMesh.Paint, glass, ApMesh.Paint, seed + 8);
            m.Box(new Vector3(x0 + 9.45f, 1.6f, -0.95f), new Vector3(x0 + 9.55f, 2.7f, 0.95f), glass, ApMesh.Paint, glass, ApMesh.Paint, seed + 8);
            int s = m.VertexCount;
            m.Blob(new Vector3(x0 + F(2f, 7f), 3.2f, F(-0.6f, 0.6f)), new Vector3(1.6f, 0.7f, 1.1f), Color.white, ApMesh.Foliage, F(0f, 9f), rng, 0.25f);
            m.SetSway(s, 0.3f);
        }
        // creepers under both sides, a few long
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            int n = rng.Next(3, 6);
            for (int k = 0; k < n; k++)
            {
                float cw = F(2.5f, 6f), at = F(-half, half - cw);
                m.Curtain(new Vector3(at, 0.25f, sgn * (wd + 0.1f)), Vector3.right * cw, rng.NextDouble() < 0.3 ? F(8f, 15f) : F(2.5f, 7f), new Vector3(0f, 0f, sgn), F(0f, 50f), 3f, 4, true);
            }
        }
        // bushes on the deck
        int bushes = rng.Next(2, 5);
        for (int k = 0; k < bushes; k++)
        {
            float r = F(0.7f, 1.3f);
            int s = m.VertexCount;
            m.Blob(new Vector3(F(-half, half), 0.2f, F(-1f, 1f) * wd), new Vector3(r, r * 0.7f, r), Color.white, ApMesh.Foliage, F(0f, 9f), rng, 0.22f);
            m.SetSway(s, 0.4f);
        }
        return m.Build("ApBridge" + seed);
    }
}
