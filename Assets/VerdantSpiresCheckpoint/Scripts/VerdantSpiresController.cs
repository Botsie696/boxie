using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Verdant Spires" (MainScene prop camera 3.12, design 15 of the Neon levels - Tools > Neon Levels > Build Verdant
/// Spires): a city of tall ochre towers with orange domes, cables and glowing orbs, overgrown, standing in a soft green
/// mist - printed like a comic page, after the user's reference. The legs are comic-ink walkways (VsLeg.hlsl).
///   Backdrop  VsBackdrop on a camera quad: cream light and green mist, cloud puffs drifting, two parallax layers of domed
///             towers with cables and orbs, birds, motes - sliding as the camera turns and travels
///   City      domed towers, tower clusters joined by a walkway, mossy outcrops with a domed hut, on a world grid round
///             the camera (VsMesh templates, one material, pooled). Drawn in a depth slab behind the track (VsProp _Slab)
///             so nothing can ever hide a leg; kept well below the track near it; rooted far below so nothing floats
///   Mist      light green, deeper with depth below the runner (VsProp), and two mist decks below (kind 7) - never thick
///   Motion    NOTHING rises or sinks: pieces are placed still, off screen or during a camera corner swing (the user)
///   Birds     flocks of small dark birds passing off to the side of the track; glowing motes drifting up behind it
/// Purely visual: it never touches gameplay or the camera; everything it makes goes when the level leaves the screen.
/// </summary>
[DefaultExecutionOrder(1050)]   // after NeonLevelsController (1030) and the other level controllers
public class VerdantSpiresController : MonoBehaviour
{
    public const int Design = 15;
    const int SegWindow = 90;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material propMaterial;
    public Material birdMaterial;
    public Material sparkMaterial;

    [Header("Village")]
    public float cell = 20f;
    [Tooltip("How far round the camera's focus the village stands, in orthographic sizes (+ 24 units).")]
    public float reachScale = 2.6f;
    [Range(0f, 1f)] public float density = 0.5f;
    [Tooltip("Full density within x units of the track (ground plane), thinning to farDensity of that by y.")]
    public Vector2 corridor = new Vector2(14f, 46f);
    [Range(0f, 1f)] public float farDensity = 0.1f;
    [Range(0f, 1f)] public float platformShare = 0.16f;
    [Range(0f, 1f)] public float ledgeShare = 0.22f;
    [Tooltip("A pillar this close to the track (ground plane, beyond its own radius) keeps its top this far below it.")]
    public float pathKeepOut = 10f, pathDrop = 14f;
    public int spawnsPerFrame = 1;
    public float slabSpan = 6f;

    [Header("Cloud decks (the depth)")]
    public Vector2 deckDepth = new Vector2(18f, 40f);
    public Vector2 deckThreshold = new Vector2(0.57f, 0.48f);

    [Header("Life")]
    public int flocks = 4;
    public float birdSpeed = 5f;
    public float wind = 0.08f;
    [Tooltip("The mist colour (props sink into it with depth; the calm round the runner leans toward it).")]
    public Color air = new Color(0.66f, 0.76f, 0.5f, 1f);
    [Range(0f, 0.9f)] public float fogVeil = 0.03f;
    [Range(0f, 1f)] public float fogHaze = 0.12f;
    public float fogEaseSeconds = 1.5f;

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CubeRailRunner runner;
    public CameraParentRotator rig;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int SlabId = Shader.PropertyToID("_VsSlab");
    static readonly int LightId = Shader.PropertyToID("_VsLight");
    static readonly int AirId = Shader.PropertyToID("_VsMist");
    static readonly int WindId = Shader.PropertyToID("_VsWind");

    public static bool OnScreen { get; private set; }

    Camera cam;
    Transform worldRoot;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    bool wasOn;
    Vector3 lastCam;
    float runnerY;

    // village
    Mesh[] pillars, platforms, ledges;
    class Inst { public GameObject go; public MeshFilter mf; public float top; public Vector3 pos; }
    readonly HashSet<Vector2Int> waiting = new HashSet<Vector2Int>(), stale = new HashSet<Vector2Int>();
    bool swinging;
    float lastYaw;
    [Tooltip("A piece whose rock column would already show (it arrives from the top of the screen) is only placed while the camera yaw turns faster than this (a corner swing).")]
    public float swingDegPerSec = 25f;
    readonly Dictionary<Vector2Int, Inst> live = new Dictionary<Vector2Int, Inst>();
    readonly Stack<Inst> pool = new Stack<Inst>();
    readonly List<Vector2Int> pending = new List<Vector2Int>();
    readonly List<Vector2Int> scratch = new List<Vector2Int>();
    Vector2Int lastCell = new Vector2Int(int.MinValue, 0);
    float lastReach, lastScanY;

    // cloud decks
    readonly GameObject[] decks = new GameObject[2];
    float deckY;
    readonly Mesh[] deckMeshes = new Mesh[2];

    // birds
    class FlockI { public GameObject go; public Mesh mesh; public Vector3 pos, vel; public float bob; }
    readonly List<FlockI> flockList = new List<FlockI>();

    // air + fog
    ParticleSystem sparks;
    bool airOn;
    ChasmFog chasm;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    bool fogCaptured;

    public void ApplyDefaults()
    {
        cell = 20f; reachScale = 2.6f; density = 0.5f; corridor = new Vector2(14f, 46f); farDensity = 0.1f;
        platformShare = 0.16f; ledgeShare = 0.22f; pathKeepOut = 10f; pathDrop = 14f; spawnsPerFrame = 1; slabSpan = 6f;
        swingDegPerSec = 25f;
        deckDepth = new Vector2(18f, 40f); deckThreshold = new Vector2(0.57f, 0.48f);
        flocks = 4; birdSpeed = 5f; wind = 0.08f; air = new Color(0.66f, 0.76f, 0.5f, 1f);
        fogVeil = 0.03f; fogHaze = 0.12f; fogEaseSeconds = 1.5f;
    }

    void Awake()
    {
        if (pathGen == null) pathGen = FindFirstObjectByType<DynamicPathGenerator>();
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        worldRoot = new GameObject("VerdantSpiresWorld").transform;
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
        wasOn = false;
        OnScreen = false;
    }

    void OnDestroy()
    {
        if (backdropMesh != null) Destroy(backdropMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
        if (worldRoot != null) Destroy(worldRoot.gameObject);
        foreach (Mesh dm in deckMeshes) if (dm != null) Destroy(dm);
        foreach (Mesh[] set in new[] { pillars, platforms, ledges })
            if (set != null) foreach (Mesh m in set) if (m != null) Destroy(m);
        foreach (FlockI f in flockList) if (f.mesh != null) Destroy(f.mesh);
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
        if (!OnScreen || cam == null || runner == null)
        {
            if (wasOn) ClearAll();
            wasOn = false;
            SetDecks(false);
            SetFlocks(false);
            return;
        }
        Vector3 cp = cam.transform.position;
        bool teleport = wasOn && (cp - lastCam).sqrMagnitude > 1600f;   // a restart / checkpoint jump
        if (teleport) ClearAll();
        lastCam = cp;
        float ry = runner.transform.position.y;
        runnerY = !wasOn || teleport ? ry : Mathf.Lerp(runnerY, ry, 1f - Mathf.Exp(-Time.deltaTime * 2f));
        // the cloud decks never chase the track: they stay put while the runner is within 8 units of their height and
        // otherwise drift after it at most 3 units a second - slow enough to read as weather, not as things moving
        if (!wasOn || teleport) deckY = ry;
        else
        {
            float target = ry > deckY + 8f ? ry - 8f : ry < deckY - 8f ? ry + 8f : deckY;
            deckY = Mathf.MoveTowards(deckY, target, Time.deltaTime * 3f);
        }
        bool fresh = !wasOn || teleport;
        wasOn = true;

        PushGlobals();
        UpdateSwing(Time.deltaTime);
        UpdateDecks();
        UpdateVillage();
        UpdateFlocks(Time.deltaTime, fresh);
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
        Vector3 l = (-r * 0.7f + Vector3.up * 0.75f - f * 0.25f).normalized;   // the last light: upper left
        Shader.SetGlobalVector(LightId, new Vector4(l.x, l.y, l.z, 0f));
        Color a = air.linear;
        Shader.SetGlobalVector(AirId, new Vector4(a.r, a.g, a.b, runnerY));
        Shader.SetGlobalVector(WindId, new Vector4(Mathf.Repeat(Time.time, 600f), wind, cam.transform.eulerAngles.y * Mathf.Deg2Rad, 0f));
    }

    // ------------------------------------------------------------------ cloud decks

    void SetDecks(bool on)
    {
        foreach (GameObject d in decks) if (d != null && d.activeSelf != on) d.SetActive(on);
    }

    void UpdateDecks()
    {
        if (propMaterial == null) return;
        Vector3 focus = Focus();
        for (int i = 0; i < decks.Length; i++)
        {
            if (decks[i] == null)
            {
                deckMeshes[i] = VsMesh.CloudDeck(440f, i == 0 ? deckThreshold.x : deckThreshold.y, i * 2.3f + 1f);
                decks[i] = NewRenderer("VsMistDeck" + i, deckMeshes[i], propMaterial);
            }
            if (!decks[i].activeSelf) decks[i].SetActive(true);
            float depth = i == 0 ? deckDepth.x : deckDepth.y;
            decks[i].transform.position = new Vector3(Mathf.Round(focus.x / 16f) * 16f, deckY - depth, Mathf.Round(focus.z / 16f) * 16f);
        }
    }

    GameObject NewRenderer(string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(worldRoot, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return go;
    }

    // ------------------------------------------------------------------ the village

    void BuildTemplates()
    {
        pillars = new Mesh[6];
        for (int i = 0; i < pillars.Length; i++) pillars[i] = VsMesh.Tower(i + 1);
        platforms = new Mesh[2];
        for (int i = 0; i < platforms.Length; i++) platforms[i] = VsMesh.Cluster(i + 1);
        ledges = new Mesh[3];
        for (int i = 0; i < ledges.Length; i++) ledges[i] = VsMesh.Outcrop(i + 1);
    }

    Vector3 Focus()
    {
        Vector3 o = cam.transform.position, d = cam.transform.forward;
        float dy = Mathf.Abs(d.y) > 1e-3f ? d.y : -1e-3f;
        return o + d * ((runner.transform.position.y - o.y) / dy);
    }

    void UpdateVillage()
    {
        if (propMaterial == null) return;
        if (pillars == null) BuildTemplates();
        Vector3 focus = Focus();
        float reach = cam.orthographicSize * reachScale + 24f;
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
            // out of reach, or left far below a climbing track: the cell is freed (re-rolled at the track's new height) -
            // but a piece is only taken away while it is wholly off screen; one still in view simply stays where it is
            float lost = runner.transform.position.y - 30f, towering = runner.transform.position.y + 30f;   // left far below a climb, or towering over a drop
            foreach (var kv in live)
            {
                bool far = ((Vector2)(kv.Key - c0)).magnitude * cell > reach + cell * 1.5f;
                if (kv.Value == null) { if (far) scratch.Add(kv.Key); continue; }
                if (far || kv.Value.top < lost || kv.Value.top > towering) stale.Add(kv.Key);
            }
            foreach (Vector2Int k in scratch) live.Remove(k);
        }
        // stale pieces go only while wholly off screen (or during a camera swing) - never in plain view, never sinking
        if (stale.Count > 0)
        {
            scratch.Clear();
            foreach (Vector2Int k in stale)
            {
                if (!live.TryGetValue(k, out Inst i) || i == null) { scratch.Add(k); continue; }
                if (swinging || OffScreen(i)) { Release(i); live.Remove(k); scratch.Add(k); }
            }
            foreach (Vector2Int k in scratch) stale.Remove(k);
        }
        bool instant = live.Count == 0;   // entering the level / a restart: the village is simply there
        int budget = instant ? 400 : spawnsPerFrame;
        while (budget-- > 0 && pending.Count > 0)
        {
            Vector2Int k = pending[pending.Count - 1];
            pending.RemoveAt(pending.Count - 1);
            if (live.TryGetValue(k, out Inst have) && have != null) continue;
            Inst made = Spawn(k, instant);
            if (made == Deferred) waiting.Add(k);   // unclaimed: tried again during the next camera swing / scan
            else live[k] = made;
        }
        // a camera swing: place what was waiting (a few a frame)
        if (swinging && waiting.Count > 0)
        {
            scratch.Clear();
            int n = 0;
            float reach2 = (reach + cell) * (reach + cell);
            foreach (Vector2Int k in waiting)
            {
                if (n >= 4) break;
                scratch.Add(k);
                if (live.ContainsKey(k)) continue;
                Vector2 d = new Vector2((k.x + 0.5f) * cell - focus.x, (k.y + 0.5f) * cell - focus.z);
                if (d.sqrMagnitude > reach2) continue;
                Inst made = Spawn(k, false);
                if (made != Deferred) { live[k] = made; n++; }
            }
            foreach (Vector2Int k in scratch) waiting.Remove(k);
        }
    }

    Inst Spawn(Vector2Int k, bool instant)
    {
        var rng = new System.Random(k.x * 73856093 ^ k.y * 19349663 ^ 0x2c1b3c6d);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        double roll = rng.NextDouble();
        Vector3 centre = new Vector3((k.x + 0.5f) * cell, 0f, (k.y + 0.5f) * cell);
        float along = PathDistance(centre);
        float share = Mathf.Lerp(1f, farDensity, Mathf.InverseLerp(corridor.x, corridor.y, along));
        if (roll > density * share) return null;
        double pick = rng.NextDouble();
        Mesh mesh;
        float top, foot;
        float py = Mathf.Round(runner.transform.position.y);
        if (pick < platformShare) { mesh = platforms[rng.Next(platforms.Length)]; top = py + F(-16f, -3f); foot = 9f; }
        else if (pick < platformShare + ledgeShare) { mesh = ledges[rng.Next(ledges.Length)]; top = py + F(-12f, 4f); foot = 5f; }
        else
        {
            mesh = pillars[rng.Next(pillars.Length)];
            double h = rng.NextDouble();
            top = py + (h < 0.25 ? F(2f, 12f) : h < 0.55 ? F(-8f, 0f) : F(-24f, -8f));
            foot = 10f;
        }
        Vector3 pos = new Vector3((k.x + 0.5f + F(-0.2f, 0.2f)) * cell, 0f, (k.y + 0.5f + F(-0.2f, 0.2f)) * cell);
        // never in between the legs: anything near the track stays well below it
        float pd = PathDistance(pos);
        if (pd < foot + pathKeepOut) top = Mathf.Min(top, py - pathDrop - F(0f, 8f) - (foot + pathKeepOut - pd) * 0.6f);
        pos.y = top;
        // NOTHING RISES OR SINKS (user, 2026-11-29: pieces going up and down fast was distracting). A piece is placed where
        // it stands, still, and only while none of it is on screen - or, for one whose rock column would already show
        // (pillars are rooted far below, so anything arriving from the top of the screen), while the camera swings round a
        // corner, when the whole view is sweeping anyway and a new pillar at the edge goes unnoticed. A roof that would land
        // near the track is never placed in view at all. Only a fresh level entry fills at once.
        if (!instant && Visible(pos, top + 16f))
        {
            if (!swinging) return Deferred;
            Vector3 vr = cam.WorldToViewportPoint(pos + Vector3.up * 8f);
            if (vr.y > 0.1f && vr.y < 0.9f && vr.x > 0.15f && vr.x < 0.85f) return Deferred;
        }

        Inst inst = pool.Count > 0 ? pool.Pop() : NewInst();
        inst.mf.sharedMesh = mesh;
        inst.top = top + 16f;   // roofs and pines on top
        inst.pos = pos;
        inst.go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rng.Next(8) * 45f, 0f));
        inst.go.SetActive(true);
        return inst;
    }

    static readonly Inst Deferred = new Inst();

    /// <summary>Whether any part of a piece standing at `pos` (roof line `top`) could be on screen: its box from the roof
    /// down to where the shader roots it, ~11 units round, with a margin.</summary>
    bool Visible(Vector3 pos, float top)
    {
        float lo = Mathf.Min(pos.y - 60f, runner.transform.position.y - 160f);
        float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
        for (int c = 0; c < 8; c++)
        {
            Vector3 p = new Vector3(pos.x + ((c & 1) == 0 ? -11f : 11f), (c & 4) == 0 ? lo : top + 2f, pos.z + ((c & 2) == 0 ? -11f : 11f));
            Vector3 vp = cam.WorldToViewportPoint(p);
            x0 = Mathf.Min(x0, vp.x); x1 = Mathf.Max(x1, vp.x); y0 = Mathf.Min(y0, vp.y); y1 = Mathf.Max(y1, vp.y);
        }
        return x1 > -0.06f && x0 < 1.06f && y1 > -0.06f && y0 < 1.06f;
    }

    bool OffScreen(Inst i) => !Visible(i.pos, i.top);

    Inst NewInst()
    {
        var go = NewRenderer("VsCity", null, propMaterial);
        return new Inst { go = go, mf = go.GetComponent<MeshFilter>() };
    }

    /// <summary>Whether the camera is swinging round a corner right now (its yaw turning faster than swingDegPerSec).</summary>
    void UpdateSwing(float dt)
    {
        float yaw = cam.transform.eulerAngles.y;
        float speed = dt > 1e-4f ? Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / dt : 0f;
        lastYaw = yaw;
        swinging = speed > swingDegPerSec;
    }

    void Release(Inst i)
    {
        if (i == null) return;
        i.go.SetActive(false);
        pool.Push(i);
    }

    /// <summary>Distance on the ground plane from a point to the laid track.</summary>
    float PathDistance(Vector3 p)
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
            best = Mathf.Min(best, (q - (a + ab * t)).magnitude);
        }
        return best;
    }

    void ClearAll()
    {
        foreach (var kv in live) if (kv.Value != null) Release(kv.Value);
        waiting.Clear();
        stale.Clear();
        live.Clear();
        pending.Clear();
        lastCell = new Vector2Int(int.MinValue, 0);
        SetFlocks(false);
    }

    // ------------------------------------------------------------------ birds

    void SetFlocks(bool on)
    {
        foreach (FlockI f in flockList) if (f.go != null && f.go.activeSelf != on) f.go.SetActive(on);
    }

    /// <summary>Flocks glide across the view off to the side of the track (above or below it), flapping; one that leaves
    /// the view is sent round again from the far side, out of sight.</summary>
    void UpdateFlocks(float dt, bool fresh)
    {
        Material mat = birdMaterial != null ? birdMaterial : propMaterial;
        if (mat == null) return;
        while (flockList.Count < flocks)
        {
            int idx = flockList.Count;
            var f = new FlockI { mesh = VsMesh.Flock(idx + 1, 5 + (idx % 3)) };
            f.go = NewRenderer("VsFlock" + idx, f.mesh, mat);
            f.go.transform.localScale = Vector3.one * 1.4f;
            f.go.SetActive(false);
            flockList.Add(f);
            fresh = true;
        }
        Vector3 focus = Focus();
        float reach = cam.orthographicSize * 1.6f + 10f;
        Vector3 right = Flat(cam.transform.right), fwd = Flat(cam.transform.forward);
        for (int i = 0; i < flockList.Count; i++)
        {
            FlockI f = flockList[i];
            Vector3 rel = f.pos - focus;
            bool gone = Mathf.Abs(Vector3.Dot(rel, right)) > reach * 1.25f || Mathf.Abs(Vector3.Dot(rel, fwd)) > reach * 1.6f || Mathf.Abs(f.pos.y - runnerY) > 40f;
            if (fresh || gone || !f.go.activeSelf)
            {
                float dir = (i & 1) == 0 ? 1f : -1f;
                float lateral = (fresh ? Random.Range(-0.8f, 0.8f) : -dir * 1.15f) * reach;
                float depthOff = Random.Range(-1f, 1f) * reach * 0.8f;
                float above = Random.value < 0.5f ? Random.Range(9f, 18f) : -Random.Range(8f, 16f);
                f.pos = focus + right * lateral + fwd * depthOff + Vector3.up * (runnerY - focus.y + above);
                f.vel = (right * dir + fwd * Random.Range(-0.3f, 0.3f)).normalized * birdSpeed * Random.Range(0.8f, 1.2f);
                f.bob = Random.Range(0f, 6.28f);
                if (!f.go.activeSelf) f.go.SetActive(true);
            }
            f.pos += f.vel * dt;
            f.bob += dt;
            f.go.transform.SetPositionAndRotation(f.pos + Vector3.up * Mathf.Sin(f.bob * 0.7f) * 0.6f, Quaternion.LookRotation(f.vel, Vector3.up));
        }
    }

    // ------------------------------------------------------------------ air: glowing motes / pollen behind the track

    void BuildAir()
    {
        if (sparkMaterial == null || cam == null) return;
        var go = new GameObject("VerdantSpiresMotes");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 6f);
        go.SetActive(false);
        sparks = go.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        main.startSpeed = 0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.45f), 0f), new GradientColorKey(new Color(0.85f, 1f, 0.55f), 0.6f), new GradientColorKey(new Color(1f, 0.98f, 0.8f), 1f) },
                     new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.9f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
        var em = sparks.emission;
        em.rateOverTime = 11f;
        var shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var vel = sparks.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        var noise = sparks.noise;
        noise.enabled = true;
        noise.strength = 0.6f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.2f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        var col = sparks.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = sparkMaterial;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
    }

    void SetAir(bool on)
    {
        if (sparks == null || on == airOn) return;
        airOn = on;
        if (!on) { sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting); return; }
        sparks.gameObject.SetActive(true);
        float h = cam.orthographic ? cam.orthographicSize : 20f;
        float w = h * Mathf.Max(cam.aspect, 0.4f);
        var shape = sparks.shape;
        shape.scale = new Vector3(w * 2.4f, h * 2.4f, 4f);
        sparks.Play(true);
    }

    // ------------------------------------------------------------------ sky quad + fog

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("VerdantSpiresBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 2f);
        backdropMesh = new Mesh { name = "VerdantSpiresBackdropQuad" };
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
