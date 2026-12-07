using UnityEngine;

/// <summary>
/// "Smoke Show" (MainScene prop camera 3.15, design 20 of the Neon levels - Tools > Neon Levels > Smoke Show > Build + wire
/// 3.15): a drift show in the M colours, the user's own car posters brought to life. NeonLevelsController writes the look id,
/// the guide colour and swaps the runner (the rocks are off). On top:
///   Backdrop  SmBackdrop on a far-plane quad: the M speed-burst sky with a marbled swirl and comic clouds, the arena at the
///             horizon (stands with camera flashes, strobing light towers, a neon city), the floor in perspective with M
///             speed stripes, and the user's cars (SmCars.png - logos painted out) in five depth rows: burnouts with live
///             M-colour tyre smoke, flames, flashing headlights; two lanes of BMWs (and a few others) CRUISING slowly
///   Pan       the whole arena slides with the camera's turning and sideways travel, plus a slow drift so new cars keep
///             coming on a straight; every row at its own depth = its own parallax
///   Air       jets with contrails, a stunt plane trailing M-colour smoke, bird flocks - spawned where the camera looks
///   Parts     now and then a part flies out of a burnout: a tyre, a nut, a spoiler, a hubcap, a turbo (they arc and fall)
/// Purely visual: never touches gameplay or the camera. Everything it changes is put back on disable.
/// </summary>
[DefaultExecutionOrder(1056)]   // after NeonLevelsController (1030) and the other level controllers (Vegas 1054)
public class SmokeShowController : MonoBehaviour
{
    public const int Design = 20;

    [Header("Materials")]
    public Material backdropMaterial;
    [Tooltip("The level's look (to find its profile for the progress).")]
    public AtmosphereLook look;

    [Header("Pan (ground units of the arena floor)")]
    [Tooltip("Pan for a half turn of the camera.")]
    public float turnSlide = 7f;
    [Tooltip("Pan per world unit the camera travels sideways.")]
    public float travelSlide = 0.18f;
    [Tooltip("A slow constant drift (units / s): new cars come by even on a long straight.")]
    public float drift = 0.16f;
    public float panEase = 0.7f;
    [Tooltip("The horizon rises / sinks a little as the track climbs and drops (screen heights per world unit, clamped).")]
    public float climb = 0.004f;
    public float climbMax = 0.035f;

    [Header("The car rows, far to near: x depth, y spacing, z fill 0..1, w car height")]
    public Vector4[] rows = DefaultRows();
    [Tooltip("x speed (units / s, lanes), y kind (0 burnouts, 1 cruising lane), z row id, w far flag (tall smoke)")]
    public Vector4[] rowsB = DefaultRowsB();
    [Tooltip("Cruising lanes' speed multiplier.")]
    public float laneSpeed = 1f;

    [Header("Calm (the track always reads first)")]
    [Range(0f, 1f)] public float calm = 0.15f;
    [Range(0f, 1f)] public float focusVeil = 0.5f;
    [Range(0f, 1f)] public float focusDesaturate = 0.35f;
    [Tooltip("Opacity of the tyre smoke.")]
    [Range(0f, 1f)] public float smoke = 1f;
    [Tooltip("How strongly the speed-burst rays paint the sky.")]
    [Range(0f, 1f)] public float rays = 0.7f;

    [Header("Air + parts")]
    [Range(0, 3)] public int jets = 2;
    public bool stuntPlane = true;
    [Range(0, 3)] public int flocks = 2;
    public bool parts = true;
    public Vector2 partEvery = new Vector2(2.2f, 5f);
    public Vector2 crowdFlashEvery = new Vector2(2.5f, 7f);

    [Header("Fog while in the level")]
    [Range(0f, 0.9f)] public float veil = 0f;
    [Range(0f, 1f)] public float hazeMax = 0.05f;
    public float fogEaseSeconds = 1.5f;

    [Header("References (found when empty)")]
    public CameraParentRotator rig;
    public NeonLevelsController neon;
    public DynamicPathGenerator pathGen;
    public LookTransitionDirector director;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int PanId = Shader.PropertyToID("_SmPan");
    static readonly int FxId = Shader.PropertyToID("_SmFx");
    static readonly int FlashId = Shader.PropertyToID("_SmFlash");
    static readonly int RowId = Shader.PropertyToID("_SmRow");
    static readonly int RowBId = Shader.PropertyToID("_SmRowB");
    static readonly int LifeId = Shader.PropertyToID("_SmLife");
    static readonly int LifeBId = Shader.PropertyToID("_SmLifeB");
    static readonly int PartId = Shader.PropertyToID("_SmPart");
    static readonly int PartBId = Shader.PropertyToID("_SmPartB");

    const float Horizon = 0.6f;
    const float SkyDepth = 40f;

    public bool OnScreen { get; private set; }

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    ChasmFog chasm;
    bool fogCaptured, wasHere;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    float panAcc, panShown, panVel, lastYaw = float.NaN, climbSlow, lift, lastPanShown;
    Vector3 lastCam;
    float flash, nextFlash, nextPart;
    CheckpointProfile profile;
    readonly System.Random rng = new System.Random();   // its own: the game's seeded Random is never disturbed
    float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    readonly Vector4[] rowA = new Vector4[5], rowB = new Vector4[5];
    readonly Vector4[] lifeA = new Vector4[8], lifeB = new Vector4[8];
    readonly Vector4[] partA = new Vector4[6], partB = new Vector4[6];

    struct Flyer { public bool on; public Vector2 pos, vel; public float size, seed, alpha; public int kind; }
    readonly Flyer[] life = new Flyer[8];
    struct Part { public bool on; public Vector2 pos, vel; public float rot, spin, size, age, life, depth; public int kind; }
    readonly Part[] bits = new Part[6];

    // spacing must divide 360 (the rows repeat every 360 units of pan)
    public static Vector4[] DefaultRows() => new[]
    {
        new Vector4(14f, 1.8f, 0.85f, 0.9f),    // far: burnouts, their smoke in tall columns
        new Vector4(9f, 1.6f, 0.7f, 0.75f),     // lane A: cruising left
        new Vector4(5.5f, 2f, 0.7f, 0.75f),     // mid: burnouts
        new Vector4(3.6f, 2.4f, 0.55f, 0.62f),  // lane B: cruising right
        new Vector4(2f, 2.5f, 0.75f, 0.4f),     // near: the hero burnouts (low on the screen, under the runner)
    };

    public static Vector4[] DefaultRowsB() => new[]
    {
        new Vector4(0f, 0f, 1f, 1f),
        new Vector4(-0.32f, 1f, 2f, 0f),
        new Vector4(0f, 0f, 3f, 0f),
        new Vector4(0.38f, 1f, 4f, 0f),
        new Vector4(0f, 0f, 5f, 0f),
    };

    /// <summary>The tuned defaults (the builder calls it so a rebuilt scene never keeps stale values).</summary>
    public void ApplyDefaults()
    {
        turnSlide = 7f; travelSlide = 0.18f; drift = 0.16f; panEase = 0.7f; climb = 0.004f; climbMax = 0.035f;
        rows = DefaultRows(); rowsB = DefaultRowsB(); laneSpeed = 1f;
        calm = 0.15f; focusVeil = 0.5f; focusDesaturate = 0.35f; smoke = 1f; rays = 0.7f;
        jets = 2; stuntPlane = true; flocks = 2; parts = true; partEvery = new Vector2(2.2f, 5f); crowdFlashEvery = new Vector2(2.5f, 7f);
        veil = 0f; hazeMax = 0.05f; fogEaseSeconds = 1.5f;
    }

    // ------------------------------------------------------------------ lifecycle

    void Awake()
    {
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
        if (neon == null) neon = FindFirstObjectByType<NeonLevelsController>();
        if (pathGen == null) pathGen = FindFirstObjectByType<DynamicPathGenerator>();
        if (director == null) director = FindFirstObjectByType<LookTransitionDirector>();
        Shader.SetGlobalVector(PanId, Vector4.zero);
        PushRows();
        PushAll();
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        BuildBackdrop();
    }

    void OnDisable()
    {
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        OnScreen = false;
    }

    void OnDestroy()
    {
        if (backdropMesh != null) Destroy(backdropMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
    }

    void LateUpdate()
    {
        Vector4 lk = Shader.GetGlobalVector(LookId);
        OnScreen = Mathf.Abs(lk.x - Design) < 0.5f || Mathf.Abs(lk.y - Design) < 0.5f;
        bool zone = neon != null && neon.ZoneLevel == Design;
        bool here = OnScreen || zone;
        UpdateFog(OnScreen);
        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        if (here && !wasHere) Enter();
        wasHere = here;
        if (!here || cam == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        UpdatePan(dt);
        UpdateFlash(dt);
        UpdateLife(dt);
        UpdateParts(dt);
        PushRows();
        PushAll();
    }

    void Enter()
    {
        lastYaw = float.NaN;
        panVel = 0f;
        lift = 0f;
        flash = 0f;
        nextFlash = Time.time + Rnd(crowdFlashEvery.x, crowdFlashEvery.y);
        nextPart = Time.time + Rnd(1f, 2.5f);
        for (int i = 0; i < life.Length; i++) life[i].on = false;
        for (int i = 0; i < bits.Length; i++) bits[i].on = false;
        // the sky starts lived in: a jet and a flock already crossing
        if (cam != null) { SpawnFlyer(0, true); SpawnFlyer(1, true); }
    }

    // ------------------------------------------------------------------ globals

    void PushRows()
    {
        for (int i = 0; i < 5; i++)
        {
            rowA[i] = rows != null && i < rows.Length ? rows[i] : Vector4.zero;
            rowB[i] = rowsB != null && i < rowsB.Length ? rowsB[i] : Vector4.zero;
        }
        Shader.SetGlobalVectorArray(RowId, rowA);
        Shader.SetGlobalVectorArray(RowBId, rowB);
    }

    void PushAll()
    {
        Shader.SetGlobalVector(PanId, new Vector4(panShown, lift, Progress01(), 1f));
        Shader.SetGlobalVector(FxId, new Vector4(calm, focusVeil, focusDesaturate, smoke));
        Shader.SetGlobalVector(FlashId, new Vector4(flash, 0f, laneSpeed, rays));
        for (int i = 0; i < life.Length; i++)
        {
            lifeA[i] = new Vector4(life[i].pos.x, life[i].pos.y, life[i].kind, life[i].size);
            Vector2 d = life[i].vel.sqrMagnitude > 1e-8f ? life[i].vel.normalized : Vector2.right;
            lifeB[i] = new Vector4(d.x, d.y, life[i].seed, life[i].on ? life[i].alpha : 0f);
        }
        for (int i = 0; i < bits.Length; i++)
        {
            float a = bits[i].on ? Mathf.Clamp01(Mathf.Min(bits[i].age / 0.15f, (bits[i].life - bits[i].age) / 0.4f)) : 0f;
            partA[i] = new Vector4(bits[i].pos.x, bits[i].pos.y, bits[i].rot, bits[i].kind);
            partB[i] = new Vector4(bits[i].size, a, 0f, 0f);
        }
        Shader.SetGlobalVectorArray(LifeId, lifeA);
        Shader.SetGlobalVectorArray(LifeBId, lifeB);
        Shader.SetGlobalVectorArray(PartId, partA);
        Shader.SetGlobalVectorArray(PartBId, partB);
    }

    float Progress01()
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

    // ------------------------------------------------------------------ pan

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.right : v.normalized; }

    void UpdatePan(float dt)
    {
        float yaw = cam.transform.eulerAngles.y;
        Vector3 cp = cam.transform.position;
        if (float.IsNaN(lastYaw)) { lastYaw = yaw; lastCam = cp; climbSlow = cp.y; lastPanShown = panShown; }
        panAcc += Mathf.DeltaAngle(lastYaw, yaw) / 180f * turnSlide;
        lastYaw = yaw;
        Vector3 d = cp - lastCam;
        if (d.sqrMagnitude < 400f) panAcc += Vector3.Dot(d, Flat(cam.transform.right)) * travelSlide;
        else climbSlow = cp.y;
        lastCam = cp;
        panAcc += drift * dt;
        panShown = Mathf.SmoothDamp(panShown, panAcc, ref panVel, panEase, Mathf.Infinity, dt);
        // wrap both together (the shader's rows repeat every 360 units)
        if (panShown > 360f || panShown < 0f)
        {
            float w = Mathf.Floor(panShown / 360f) * 360f;
            panShown -= w; panAcc -= w; lastPanShown -= w;
        }
        climbSlow = Mathf.Lerp(climbSlow, cp.y, 1f - Mathf.Exp(-dt * 0.35f));
        lift = Mathf.Clamp(-(cp.y - climbSlow) * climb, -climbMax, climbMax);
        // what moved on screen this frame: the sky (far) and each row slide by dPan / depth
        float dPan = panShown - lastPanShown;
        lastPanShown = panShown;
        if (Mathf.Abs(dPan) < 5f)
        {
            for (int i = 0; i < life.Length; i++) if (life[i].on) life[i].pos.x -= dPan / SkyDepth;
            for (int i = 0; i < bits.Length; i++) if (bits[i].on) bits[i].pos.x -= dPan / Mathf.Max(bits[i].depth, 1f);
        }
    }

    void UpdateFlash(float dt)
    {
        flash = Mathf.MoveTowards(flash, 0f, dt / 0.7f);
        if (Time.time >= nextFlash)
        {
            flash = 1f;
            nextFlash = Time.time + Rnd(crowdFlashEvery.x, crowdFlashEvery.y);
        }
    }

    // ------------------------------------------------------------------ air: jets, the stunt plane, flocks

    float HalfWidth => 0.5f * (cam != null ? Mathf.Max(cam.aspect, 0.3f) : 0.5f);

    void SpawnFlyer(int kind, bool inside)
    {
        int slot = -1;
        for (int i = 0; i < life.Length; i++) if (!life[i].on) { slot = i; break; }
        if (slot < 0) return;
        float hw = HalfWidth;
        bool fromLeft = rng.NextDouble() < 0.5;
        float size = kind == 0 ? Rnd(0.018f, 0.026f) : kind == 2 ? Rnd(0.024f, 0.03f) : Rnd(0.009f, 0.013f);
        float speed = kind == 0 ? Rnd(0.03f, 0.045f) : kind == 2 ? Rnd(0.06f, 0.085f) : Rnd(0.04f, 0.06f);
        float y = kind == 0 ? Rnd(0.8f, 0.95f) : kind == 2 ? Rnd(0.72f, 0.88f) : Rnd(0.7f, 0.9f);
        float x = inside ? Rnd(-hw * 0.6f, hw * 0.6f) : (fromLeft ? -hw - 0.12f : hw + 0.12f);
        float ang = Rnd(-0.12f, 0.12f) + (kind == 2 ? Rnd(-0.08f, 0.18f) : 0f);
        Vector2 dir = new Vector2(fromLeft ? 1f : -1f, ang).normalized;
        life[slot] = new Flyer { on = true, pos = new Vector2(x, y), vel = dir * speed, size = size, seed = (float)rng.NextDouble(), alpha = 1f, kind = kind };
    }

    void UpdateLife(float dt)
    {
        float hw = HalfWidth;
        int nJets = 0, nFlocks = 0, nStunt = 0;
        for (int i = 0; i < life.Length; i++)
        {
            if (!life[i].on) continue;
            life[i].pos += life[i].vel * dt;
            if (life[i].kind == 1) life[i].pos.y += Mathf.Sin(Time.time * 0.8f + life[i].seed * 6f) * 0.004f * dt;
            float margin = life[i].kind == 2 ? 0.5f : 0.3f;
            if (life[i].pos.x < -hw - margin || life[i].pos.x > hw + margin || life[i].pos.y > 1.2f) { life[i].on = false; continue; }
            if (life[i].kind == 0) nJets++; else if (life[i].kind == 1) nFlocks++; else nStunt++;
        }
        if (nJets < jets && rng.NextDouble() < dt * 0.15) SpawnFlyer(0, false);
        if (nFlocks < flocks && rng.NextDouble() < dt * 0.12) SpawnFlyer(1, false);
        if (stuntPlane && nStunt < 1 && rng.NextDouble() < dt * 0.05) SpawnFlyer(2, false);
    }

    // ------------------------------------------------------------------ parts flying out of a burnout

    // The shader's hash (PixelCommon PixHash / NeonCommon NlHash1), so C# finds the same cars the backdrop draws.
    static float Frac(float x) => x - Mathf.Floor(x);
    static float H1(float x)
    {
        float px = Frac(x * 0.1031f), py = Frac((x * 0.618f + 3.1f) * 0.1031f), pz = Frac(17.31f * 0.1031f);
        float d = px * (pz + 31.32f) + py * (py + 31.32f) + pz * (px + 31.32f);
        px += d; py += d; pz += d;
        return Frac((px + py) * pz);
    }

    // rear wheel / ground contact (card uv) + aspect, as in SmBackdrop (the SmCars.json anchors)
    static readonly Vector2[] Rear = { new Vector2(0.9428f, 0.0574f), new Vector2(0.0401f, 0.0683f), new Vector2(0.8953f, 0.5429f), new Vector2(0.0476f, 0.1944f), new Vector2(0.0444f, 0.2911f) };
    static readonly Vector2[] Ground = { new Vector2(0.5921f, 0.0287f), new Vector2(0.5f, 0.0124f), new Vector2(0.5407f, 0.0279f), new Vector2(0.5023f, 0.0376f), new Vector2(0.3609f, 0.0042f) };
    static readonly float[] Aspect = { 2.291f, 1.7019f, 1.3733f, 2.0408f, 0.9508f };
    static readonly float[] SmokeX = { 1f, -1f, 0.8f, -1f, -1f };

    /// <summary>The rear wheel of a burnout car of row r on screen now (p units), if one is in view.</summary>
    bool BurnoutWheel(int r, out Vector2 wheel, out float H, out float dirX)
    {
        wheel = default; H = 0f; dirX = 1f;
        if (rows == null || r >= rows.Length || rowsB == null || r >= rowsB.Length) return false;
        Vector4 R = rows[r], B = rowsB[r];
        if (R.x <= 0f || B.y > 0.5f) return false;
        float gz = R.x, spacing = R.y, rowId = B.z, h = Horizon + lift;
        float period = 360f / spacing;
        float hw = HalfWidth;
        float k0 = Mathf.Floor((-hw * gz + panShown) / spacing) - 1f, k1 = Mathf.Ceil((hw * gz + panShown) / spacing) + 1f;
        int count = 0;
        for (float k = k0; k <= k1; k++)
        {
            float kk = ((k % period) + period) % period;
            if (H1(kk * 1.37f + rowId * 17f) > R.z) continue;
            float h2 = H1(kk * 2.71f + rowId * 5f), h3 = H1(kk * 0.53f + rowId * 11f), h4 = H1(kk * 3.91f + rowId * 3f);
            int car = h2 < 0.28f ? 0 : h2 < 0.5f ? 1 : h2 < 0.68f ? 2 : h2 < 0.84f ? 3 : 4;
            if (car == 4 && B.w > 0.5f) car = 1;
            bool mir = h3 < 0.5f && car != 4;
            float gc = k * spacing + (h4 - 0.5f) * spacing * 0.3f;
            float x = (gc - panShown) / gz;
            if (Mathf.Abs(x) > hw * 0.9f) continue;
            if (rng.Next(++count) != 0) continue;   // a random one of those in view
            float Hc = R.w / gz * (0.88f + 0.24f * h2);
            float W = Hc * Aspect[car];
            Vector2 G = new Vector2(x, h - 1f / gz + (h3 - 0.5f) * 0.15f / gz);
            Vector2 rear = Rear[car], gA = Ground[car];
            if (mir) { rear.x = 1f - rear.x; gA.x = 1f - gA.x; }
            wheel = G + new Vector2((rear.x - gA.x) * W, (rear.y - gA.y) * Hc);
            H = Hc;
            dirX = SmokeX[car] * (mir ? -1f : 1f);
        }
        return count > 0;
    }

    void UpdateParts(float dt)
    {
        for (int i = 0; i < bits.Length; i++)
        {
            if (!bits[i].on) continue;
            bits[i].age += dt;
            bits[i].vel.y -= 0.85f * dt;
            bits[i].pos += bits[i].vel * dt;
            bits[i].rot += bits[i].spin * dt;
            if (bits[i].age >= bits[i].life || bits[i].pos.y < -0.1f) bits[i].on = false;
        }
        if (!parts || Time.time < nextPart) return;
        nextPart = Time.time + Rnd(partEvery.x, partEvery.y);
        int slot = -1;
        for (int i = 0; i < bits.Length; i++) if (!bits[i].on) { slot = i; break; }
        if (slot < 0) return;
        int row = rng.NextDouble() < 0.6 ? 4 : 2;
        if (!BurnoutWheel(row, out Vector2 wheel, out float H, out float dirX) && !BurnoutWheel(6 - row, out wheel, out H, out dirX)) return;
        int kind = rng.Next(5);
        float size = H * (kind == 0 ? Rnd(0.16f, 0.22f) : kind == 1 ? Rnd(0.06f, 0.09f) : kind == 2 ? Rnd(0.3f, 0.4f) : kind == 3 ? Rnd(0.12f, 0.16f) : Rnd(0.14f, 0.18f));
        bits[slot] = new Part
        {
            on = true, pos = wheel + new Vector2(0f, H * 0.1f), vel = new Vector2(dirX * Rnd(0.06f, 0.16f), Rnd(0.42f, 0.62f)),
            rot = Rnd(0f, 6.28f), spin = Rnd(-7f, 7f), size = size, age = 0f, life = Rnd(1.6f, 2.4f),
            depth = rows[Mathf.Min(row, rows.Length - 1)].x, kind = kind,
        };
    }

    // ------------------------------------------------------------------ fog + backdrop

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

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("SmokeShowBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 2f);
        backdropMesh = new Mesh { name = "SmokeShowQuad" };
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
}
