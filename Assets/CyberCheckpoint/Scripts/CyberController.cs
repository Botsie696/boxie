using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Cyber City" (MainScene prop camera 3.12, design 13 of the Neon levels - Tools > Neon Levels > Build Cyber City): a
/// rain-soaked neon megacity at night, after the user's reference (a vertical canyon of towers wrapped in screens and
/// neon, seen from above in rain).
///   Backdrop  CyBackdrop on a camera quad: night smog lit magenta, two layers of far towers with windows, signs and
///             screens, searchlights, flying-car lights, rain streaks
///   City      towers (screens playing, blade signs, neon bands), skyways with traffic, billboard masts and rocks sprayed
///             with neon art on a world grid round the camera (CyMesh templates, one material, pooled). Drawn in a depth
///             slab behind the track (CyProp _Slab) so nothing can ever hide a leg; feet rooted far below the runner
///   Mist      the depth fade: two patchy violet mist decks below the runner (CyProp kind 7); the city also sinks into the
///             mist colour with depth
///   Cars      hover cars cruising in lanes between the towers (pooled, slab depth, never near the track's height band)
///   Rain      fine streaks falling past the camera
/// Legs, runner, obstacles and the TV-tree corner props are painted by CyLeg.hlsl / NeonRunner / ObstacleThemes312 /
/// CyTvTree. Purely visual: it never touches gameplay or the camera; everything it makes is removed when the level
/// leaves the screen.
/// </summary>
[DefaultExecutionOrder(1049)]   // after NeonLevelsController (1030) ... ApocalypseController (1047)
public class CyberController : MonoBehaviour
{
    public const int Design = 13;
    const int SegWindow = 90;

    [Header("Materials")]
    public Material backdropMaterial;
    public Material cityMaterial;
    public Material rainMaterial;

    [Header("City")]
    public float cell = 16f;
    [Tooltip("How far round the camera's focus the city stands, in orthographic sizes (+ 24 units).")]
    public float cityReach = 2.6f;
    [Range(0f, 1f)] public float density = 0.62f;
    [Tooltip("Full density within x units of the track (ground plane), thinning to farDensity of that by y.")]
    public Vector2 corridor = new Vector2(12f, 44f);
    [Range(0f, 1f)] public float farDensity = 0.12f;
    [Range(0f, 1f)] public float skywayShare = 0.14f;
    [Range(0f, 1f)] public float mastShare = 0.1f;
    [Range(0f, 1f)] public float rockShare = 0.12f;
    [Range(0f, 1f)] public float tallShare = 0.12f;
    [Tooltip("A roof this close to the track (units, ground plane) is kept this far below it.")]
    public float pathKeepOut = 3f, pathDrop = 7f;
    public int spawnsPerFrame = 1;
    public float slabSpan = 6f;

    [Header("Mist decks (the depth fade)")]
    public Vector2 deckDepth = new Vector2(16f, 36f);
    public Vector2 deckThreshold = new Vector2(0.6f, 0.5f);
    public Color mist = new Color(0.2f, 0.1f, 0.32f, 1f);

    [Header("Cars")]
    public int cars = 8;
    public Vector2 carSpeed = new Vector2(6f, 12f);
    [Tooltip("Lanes sit this far above / below the runner (never in the band the track itself uses).")]
    public Vector2 laneLow = new Vector2(-16f, -5f);
    public Vector2 laneHigh = new Vector2(6f, 16f);

    [Header("Rain")]
    [Tooltip("Off since 2026-12-04: the user found the falling streaks distracting (they read as snow in front of the legs). "
           + "The backdrop keeps a very faint far rain of its own.")]
    public bool rainEnabled = false;
    public float rainRate = 60f;

    [Header("Fog")]
    [Range(0f, 0.9f)] public float fogVeil = 0f;
    [Range(0f, 1f)] public float fogHaze = 0.15f;
    public float fogEaseSeconds = 1.5f;

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CubeRailRunner runner;
    public CameraParentRotator rig;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int SlabId = Shader.PropertyToID("_CySlab");
    static readonly int AirId = Shader.PropertyToID("_CyAir");
    static readonly int LightId = Shader.PropertyToID("_CyLight");

    public static bool OnScreen { get; private set; }

    Camera cam;
    Transform worldRoot;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    bool wasOn;
    Vector3 lastCam;
    float runnerY;

    // city
    Mesh[] towers, skyways, masts, rocks, carMeshes;
    // Nothing in the city moves on its own: a piece is placed when its cell comes into reach (off screen) and freed when it
    // leaves it, both only while it is wholly off screen (UpdateCity).
    class Inst { public GameObject go; public MeshFilter mf; public float top, half; public Vector3 pos; }
    readonly Dictionary<Vector2Int, Inst> live = new Dictionary<Vector2Int, Inst>();
    readonly Stack<Inst> pool = new Stack<Inst>();
    readonly List<Vector2Int> pending = new List<Vector2Int>();
    readonly List<Vector2Int> scratch = new List<Vector2Int>();
    Vector2Int lastCell = new Vector2Int(int.MinValue, 0);
    float lastReach, nextScan, deckAnchor = float.NaN, lastYaw = float.NaN, yawSpeed;
    bool Swinging => yawSpeed > 25f;   // the camera is swinging round a corner: changes hide in the motion

    // mist
    readonly GameObject[] decks = new GameObject[2];
    readonly Mesh[] deckMeshes = new Mesh[2];

    // cars
    class Car { public Transform tr; public Vector3 pos, dir; public float speed, life, bob; }
    readonly List<Car> carList = new List<Car>();

    // rain + fog
    ParticleSystem rain;
    bool rainOn;
    ChasmFog chasm;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    bool fogCaptured;

    public void ApplyDefaults()
    {
        cell = 16f; cityReach = 2.6f; density = 0.62f; corridor = new Vector2(12f, 44f); farDensity = 0.12f;
        skywayShare = 0.14f; mastShare = 0.1f; rockShare = 0.12f; tallShare = 0.12f;
        pathKeepOut = 3f; pathDrop = 7f; spawnsPerFrame = 1; slabSpan = 6f;
        deckDepth = new Vector2(16f, 36f); deckThreshold = new Vector2(0.6f, 0.5f); mist = new Color(0.2f, 0.1f, 0.32f, 1f);
        cars = 8; carSpeed = new Vector2(6f, 12f); laneLow = new Vector2(-16f, -5f); laneHigh = new Vector2(6f, 16f);
        rainEnabled = false; rainRate = 60f; fogVeil = 0f; fogHaze = 0.15f; fogEaseSeconds = 1.5f;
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
        worldRoot = new GameObject("CyberWorld").transform;
        BuildBackdrop();
        BuildRain();
    }

    void OnDisable()
    {
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        SetRain(false);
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
        foreach (Mesh[] set in new[] { towers, skyways, masts, rocks, carMeshes })
            if (set != null) foreach (Mesh m in set) if (m != null) Destroy(m);
    }

    void LateUpdate()
    {
        Vector4 look = Shader.GetGlobalVector(LookId);
        bool onA = Mathf.Abs(look.x - Design) < 0.5f, onB = Mathf.Abs(look.y - Design) < 0.5f;
        OnScreen = onA || onB;
        bool runnerHere = Mathf.Abs(look.z - Design) < 0.5f;

        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        UpdateFog(OnScreen);
        SetRain(runnerHere);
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
        UpdateSwing(Time.deltaTime);
        UpdateDecks();
        UpdateCity();
        UpdateCars(Time.deltaTime);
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
        Vector3 l = (-r * 0.6f + Vector3.up * 0.8f - f * 0.35f).normalized;
        Shader.SetGlobalVector(LightId, new Vector4(l.x, l.y, l.z, 0f));
        Color m = mist.linear;
        Shader.SetGlobalVector(AirId, new Vector4(m.r, m.g, m.b, runnerY));
    }

    // ------------------------------------------------------------------ mist decks

    void SetDecks(bool on)
    {
        foreach (GameObject d in decks) if (d != null && d.activeSelf != on) d.SetActive(on);
    }

    /// <summary>The two mist decks hold their height while the runner stays within 8 units of where they were laid, then
    /// ease toward the edge of that band - they never ride every climb or drop (that read as the world bobbing).</summary>
    void UpdateDecks()
    {
        if (cityMaterial == null) return;
        Vector3 focus = Focus();
        float ry = runner.transform.position.y;
        if (float.IsNaN(deckAnchor) || Mathf.Abs(ry - deckAnchor) > 70f) deckAnchor = ry;
        float over = Mathf.Abs(ry - deckAnchor) - 8f;
        if (over > 0f) deckAnchor = Mathf.MoveTowards(deckAnchor, ry > deckAnchor ? ry - 8f : ry + 8f, Time.deltaTime * (3f + over * 0.6f));
        for (int i = 0; i < decks.Length; i++)
        {
            if (decks[i] == null)
            {
                deckMeshes[i] = CyMesh.MistDeck(420f, i == 0 ? deckThreshold.x : deckThreshold.y, i * 2.3f + 1f);
                decks[i] = NewRendererObject("CyMistDeck" + i, deckMeshes[i]);
            }
            if (!decks[i].activeSelf) decks[i].SetActive(true);
            float depth = i == 0 ? deckDepth.x : deckDepth.y;
            decks[i].transform.position = new Vector3(Mathf.Round(focus.x / 16f) * 16f, deckAnchor - depth, Mathf.Round(focus.z / 16f) * 16f);
        }
    }

    GameObject NewRendererObject(string name, Mesh mesh)
    {
        var go = new GameObject(name);
        go.transform.SetParent(worldRoot, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = cityMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return go;
    }

    // ------------------------------------------------------------------ the city

    void BuildTemplates()
    {
        towers = new Mesh[8];
        for (int i = 0; i < towers.Length; i++) towers[i] = CyMesh.Tower(i + 1);
        skyways = new Mesh[3];
        for (int i = 0; i < skyways.Length; i++) skyways[i] = CyMesh.Skyway(i + 1);
        masts = new Mesh[3];
        for (int i = 0; i < masts.Length; i++) masts[i] = CyMesh.BillboardMast(i + 1);
        rocks = new Mesh[3];
        for (int i = 0; i < rocks.Length; i++) rocks[i] = CyMesh.NeonRock(i + 1);
        carMeshes = new Mesh[4];
        for (int i = 0; i < carMeshes.Length; i++) carMeshes[i] = CyMesh.HoverCar(i);
    }

    Vector3 Focus()
    {
        Vector3 o = cam.transform.position, d = cam.transform.forward;
        float dy = Mathf.Abs(d.y) > 1e-3f ? d.y : -1e-3f;
        return o + d * ((runner.transform.position.y - o.y) / dy);
    }

    /// <summary>THE CITY NEVER MOVES (the user: buildings moving up and down was nauseating). A piece is placed at its final
    /// spot only while no part of it is on screen (else the cell is retried at the next scan), and freed - out of reach,
    /// or left far below / above the track - only once it is wholly off screen. Only a fresh entry fills everything at once.</summary>
    void UpdateCity()
    {
        if (cityMaterial == null) return;
        if (towers == null) BuildTemplates();
        Vector3 focus = Focus();
        float reach = cam.orthographicSize * cityReach + 24f;
        var c0 = new Vector2Int(Mathf.FloorToInt(focus.x / cell), Mathf.FloorToInt(focus.z / cell));
        if (c0 != lastCell || Mathf.Abs(reach - lastReach) > cell * 0.5f || Time.time > nextScan)
        {
            nextScan = Time.time + (Swinging ? 0f : 0.5f);
            lastCell = c0;
            lastReach = reach;
            int cr = Mathf.CeilToInt(reach / cell);
            pending.Clear();
            for (int dz = -cr; dz <= cr; dz++)
                for (int dx = -cr; dx <= cr; dx++)
                {
                    var k = new Vector2Int(c0.x + dx, c0.y + dz);
                    if (live.ContainsKey(k)) continue;
                    if (new Vector2(dx, dz).magnitude * cell > reach) continue;
                    pending.Add(k);
                }
            pending.Sort((a, b) => (b - c0).sqrMagnitude.CompareTo((a - c0).sqrMagnitude));
            float ry = runner.transform.position.y;
            scratch.Clear();
            foreach (var kv in live)
            {
                bool far = ((Vector2)(kv.Key - c0)).magnitude * cell > reach + cell * 1.5f;
                Inst i = kv.Value;
                if (i == Empty) { if (far) scratch.Add(kv.Key); continue; }
                bool stray = i.top < ry - 30f || i.top > ry + 30f;   // left far below a climb, or towering after a drop
                if ((far || stray) && (!Visible(i.pos, i.top, i.half) || (Swinging && !RoofCentral(i.pos, i.top)))) scratch.Add(kv.Key);
            }
            foreach (Vector2Int k in scratch) { Release(live[k]); live.Remove(k); }
        }
        bool instant = live.Count == 0;
        int budget = instant ? 400 : Swinging ? 4 : spawnsPerFrame * 3;
        while (budget-- > 0 && pending.Count > 0)
        {
            Vector2Int k = pending[pending.Count - 1];
            pending.RemoveAt(pending.Count - 1);
            if (live.ContainsKey(k)) continue;
            Inst s = Spawn(k, instant);
            if (s != Deferred) live[k] = s;
        }
    }

    static readonly Inst Empty = new Inst(), Deferred = new Inst();

    Inst Spawn(Vector2Int k, bool instant)
    {
        var rng = new System.Random(k.x * 73856093 ^ k.y * 19349663 ^ 0x2c1b3c6d);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        double roll = rng.NextDouble();
        Vector3 centre = new Vector3((k.x + 0.5f) * cell, 0f, (k.y + 0.5f) * cell);
        float along = PathDistance(centre, false, false);
        float share = Mathf.Lerp(1f, farDensity, Mathf.InverseLerp(corridor.x, corridor.y, along));
        if (roll > density * share) return Empty;
        double pick = rng.NextDouble();
        Mesh mesh;
        float top, foot = 6f, half = 11f;
        bool skyway = false;
        float py = Mathf.Round(runner.transform.position.y);
        if (pick < rockShare) { mesh = rocks[rng.Next(rocks.Length)]; top = py + F(-14f, 2f); foot = 5f; }
        else if (pick < rockShare + skywayShare) { mesh = skyways[rng.Next(skyways.Length)]; top = py + F(-14f, 3f); foot = 9f; skyway = true; half = 19f; }
        else if (pick < rockShare + skywayShare + mastShare) { mesh = masts[rng.Next(masts.Length)]; top = py + F(-12f, -2f); foot = 7f; }
        else
        {
            mesh = towers[rng.Next(towers.Length)];
            double h = rng.NextDouble();
            top = py + (h < tallShare ? F(3f, 14f) : h < 0.45f ? F(-8f, -1f) : F(-26f, -8f));
        }
        Vector3 pos = new Vector3((k.x + 0.5f + F(-0.2f, 0.2f)) * cell, 0f, (k.y + 0.5f + F(-0.2f, 0.2f)) * cell);
        int quarter = rng.Next(4);
        float pd = PathDistance(pos, skyway && (quarter & 1) == 0, skyway && (quarter & 1) == 1);
        if (pd < foot + pathKeepOut) top = Mathf.Min(top, py - pathDrop - F(0f, 8f));
        pos.y = top;
        // never appears in view: try again later - except while the camera swings round a corner, and even then never with
        // its roof landing in the middle of the screen
        if (!instant && Visible(pos, top + 16f, half) && (!Swinging || RoofCentral(pos, top + 16f))) return Deferred;

        Inst inst = pool.Count > 0 ? pool.Pop() : NewInst();
        inst.mf.sharedMesh = mesh;
        inst.top = top + 16f;
        inst.pos = pos;
        inst.half = half;
        inst.go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, quarter * 90f, 0f));
        inst.go.SetActive(true);
        return inst;
    }

    /// <summary>Whether any part of a piece can be on screen: its box (half wide round pos, from its roof down to where the
    /// shader roots its feet, far below the runner) projected through the camera, against the viewport + a margin.</summary>
    bool Visible(Vector3 pos, float top, float half)
    {
        float y0 = Mathf.Min(pos.y - 60f, runnerY - 160f), y1 = top + 2f;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int c = 0; c < 8; c++)
        {
            Vector3 p = new Vector3(pos.x + ((c & 1) == 0 ? -half : half), (c & 2) == 0 ? y0 : y1, pos.z + ((c & 4) == 0 ? -half : half));
            Vector3 vp = cam.WorldToViewportPoint(p);
            minX = Mathf.Min(minX, vp.x); maxX = Mathf.Max(maxX, vp.x);
            minY = Mathf.Min(minY, vp.y); maxY = Mathf.Max(maxY, vp.y);
        }
        return maxX > -0.06f && minX < 1.06f && maxY > -0.06f && minY < 1.06f;
    }

    /// <summary>Whether a roof would land in the middle of the screen (where a new piece would be noticed even mid-swing).</summary>
    bool RoofCentral(Vector3 pos, float top)
    {
        Vector3 vp = cam.WorldToViewportPoint(new Vector3(pos.x, top, pos.z));
        return vp.x > 0.15f && vp.x < 0.85f && vp.y > 0.1f && vp.y < 0.9f;
    }

    void UpdateSwing(float dt)
    {
        float yaw = cam.transform.eulerAngles.y;
        float speed = float.IsNaN(lastYaw) || dt <= 0f ? 0f : Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / dt;
        lastYaw = yaw;
        yawSpeed = Mathf.Lerp(yawSpeed, speed, 1f - Mathf.Exp(-dt * 12f));
    }

    Inst NewInst()
    {
        var go = NewRendererObject("CyCity", null);
        return new Inst { go = go, mf = go.GetComponent<MeshFilter>() };
    }

    void Release(Inst i)
    {
        if (i == null || i.go == null) return;   // Empty / Deferred cells hold no object
        i.go.SetActive(false);
        pool.Push(i);
    }

    /// <summary>Distance on the ground plane from a point to the laid track (a skyway counts along its length too).</summary>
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
            if (longX) d.x = Mathf.Max(0f, Mathf.Abs(d.x) - 17f);
            if (longZ) d.y = Mathf.Max(0f, Mathf.Abs(d.y) - 17f);
            best = Mathf.Min(best, d.magnitude);
        }
        return best;
    }

    void ClearAll()
    {
        foreach (var kv in live) if (kv.Value != null) Release(kv.Value);
        live.Clear();
        pending.Clear();
        lastCell = new Vector2Int(int.MinValue, 0);
        deckAnchor = float.NaN;
        foreach (Car c in carList) if (c.tr != null) c.tr.gameObject.SetActive(false);
        SetDecks(false);
    }

    // ------------------------------------------------------------------ hover cars

    void UpdateCars(float dt)
    {
        if (cityMaterial == null || carMeshes == null) return;
        while (carList.Count < cars)
        {
            var go = NewRendererObject("CyCar", carMeshes[carList.Count % carMeshes.Length]);
            go.SetActive(false);
            carList.Add(new Car { tr = go.transform });
        }
        Vector3 focus = Focus();
        float reach = cam.orthographicSize * 1.6f + 20f;
        foreach (Car c in carList)
        {
            if (!c.tr.gameObject.activeSelf || c.life <= 0f || (Flat3(c.pos - focus)).magnitude > reach * 1.3f)
            {
                LaunchCar(c, focus, reach);
                continue;
            }
            c.life -= dt;
            c.pos += c.dir * (c.speed * dt);
            c.bob += dt;
            c.tr.SetPositionAndRotation(c.pos + Vector3.up * (Mathf.Sin(c.bob * 1.1f) * 0.08f), Quaternion.LookRotation(c.dir, Vector3.up));
        }
    }

    static Vector3 Flat3(Vector3 v) { v.y = 0f; return v; }

    void LaunchCar(Car c, Vector3 focus, float reach)
    {
        // a lane along world x or z, starting off one edge of the city and crossing it
        int axis = Random.Range(0, 4);
        Vector3 dir = axis == 0 ? Vector3.right : axis == 1 ? Vector3.left : axis == 2 ? Vector3.forward : Vector3.back;
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        bool high = Random.value < 0.45f;
        float h = high ? Random.Range(laneHigh.x, laneHigh.y) : Random.Range(laneLow.x, laneLow.y);
        Vector3 start = focus - dir * reach + side * Random.Range(-reach * 0.8f, reach * 0.8f);
        start.y = runnerY + h;
        c.pos = start;
        c.dir = dir;
        c.speed = Random.Range(carSpeed.x, carSpeed.y);
        c.life = reach * 2.2f / c.speed;
        c.bob = Random.value * 10f;
        c.tr.SetPositionAndRotation(c.pos, Quaternion.LookRotation(dir, Vector3.up));
        if (!c.tr.gameObject.activeSelf) c.tr.gameObject.SetActive(true);
    }

    // ------------------------------------------------------------------ rain

    void BuildRain()
    {
        if (!rainEnabled || rainMaterial == null || cam == null) return;
        var go = new GameObject("CyberRain");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, 30f);
        go.SetActive(false);
        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = rain.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        main.startSpeed = 0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.09f);
        main.startColor = new Color(0.72f, 0.78f, 1f, 0.18f);
        var em = rain.emission;
        em.rateOverTime = rainRate;
        var shape = rain.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var vel = rain.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(1.5f, 2.2f);
        vel.y = new ParticleSystem.MinMaxCurve(-26f, -20f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var col = rain.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = rainMaterial;
        pr.renderMode = ParticleSystemRenderMode.Stretch;
        pr.velocityScale = 0.05f;
        pr.lengthScale = 2f;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
    }

    void SetRain(bool on)
    {
        if (rain == null || on == rainOn) return;
        rainOn = on;
        if (!on) { rain.Stop(true, ParticleSystemStopBehavior.StopEmitting); return; }
        rain.gameObject.SetActive(true);
        float h = cam.orthographic ? cam.orthographicSize : 20f;
        float w = h * Mathf.Max(cam.aspect, 0.4f);
        var shape = rain.shape;
        shape.scale = new Vector3(w * 2.4f, h * 2.6f, 24f);
        var em = rain.emission;
        em.rateOverTime = rainRate;
        rain.Play(true);
    }

    // ------------------------------------------------------------------ sky quad + fog

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("CyberBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 2f);
        backdropMesh = new Mesh { name = "CyberBackdropQuad" };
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
