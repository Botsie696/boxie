using UnityEngine;

/// <summary>
/// Level 16 of MainScene prop camera 3.12 - the grand finale "Neo Edo", design 8 of the Neon level system
/// (NeonLevelsController.looks[7] holds its look; NeonLevelsController already does the rocks, fog veil, guide colour and
/// runner swap for it). This adds what the finale needs on top:
///   Acts      _FnAct: two acts in one level, half of its legs each (Tengu, Oni - see Acts; endless legs after it keep
///             cycling). Every leg picks its act from its own serial, so the path ahead already shows the next act.
///   Backdrop  FinaleBackdrop on its own far-plane quad (the three reference posters, animated): follows the runner's act
///             through an ink-brush wipe (_FnTear); pans with the camera heading and breathes (_FnPan).
///   Gaze      _FnGaze: where the painted eyes look - the runner on screen, its climbs and drops exaggerated so the
///             eyes visibly follow it up and down, plus slow idle glances so they are never frozen.
///   Fog       the chasm colours follow the act while the look is in force (put back when it is not).
/// Purely visual: never touches gameplay or the camera. Everything it changes is put back on disable.
/// </summary>
[DefaultExecutionOrder(1040)]   // after NeonLevelsController (1030), which writes _NlLook / _NlBackdrop / _NlEye
public class FinaleController : MonoBehaviour
{
    public const int Design = 8;

    [Tooltip("Portal into the finale (portal 15 = the door into level 16).")]
    public int finalePortal = 15;
    public Material backdropMaterial;
    [Tooltip("4 x 4 kanji atlas (FinaleKanji.png) for the legs and the backdrop.")]
    public Texture2D kanji;

    [Header("Act wipe")]
    public float wipeSeconds = 1.8f;

    [Header("Gaze")]
    [Tooltip("How much the runner's climbs / drops on screen are exaggerated for the eyes.")]
    public float verticalLead = 4f;
    [Tooltip("How much the camera turning pushes the gaze sideways.")]
    public float turnLead = 0.012f;
    public float gazeEase = 3f;
    public Vector2 idleGlanceEvery = new Vector2(1.8f, 3.6f);
    public float idleGlanceSize = 0.18f;

    [Header("Backdrop pan (a turn slides the layers apart, then they ease back to centre)")]
    public float panEase = 0.8f;
    [Tooltip("Degrees of camera turn that slide the character a full step (FinaleBackdrop _Depth.x screen widths).")]
    public float turnDegrees = 90f;
    [Tooltip("How fast the view recentres after a turn (degrees per second of remembered turn).")]
    public float recenter = 7f;

    [Header("Chasm per act (Idol, Tengu, Oni, Clown)")]
    public Color[] chasmTop = { new Color32(0xF2, 0xB0, 0x38, 0xFF), new Color32(0xF8, 0x8A, 0x1C, 0xFF), new Color32(0xF0, 0xE2, 0xC2, 0xFF), new Color32(0x3A, 0x8A, 0x6A, 0xFF) };
    public Color[] chasmBottom = { new Color32(0x6A, 0x24, 0x20, 0xFF), new Color32(0x5A, 0x1E, 0x10, 0xFF), new Color32(0x5A, 0x3A, 0x30, 0xFF), new Color32(0x14, 0x22, 0x1E, 0xFF) };
    public Color[] chasmGlow = { new Color32(0xFF, 0x5A, 0x6A, 0xFF), new Color32(0xFF, 0xC0, 0x40, 0xFF), new Color32(0xFF, 0x50, 0x40, 0xFF), new Color32(0xD8, 0xF0, 0x60, 0xFF) };

    [Header("References (found when empty)")]
    public DynamicPathGenerator pathGen;
    public CubeRailRunner runner;
    public CameraParentRotator rig;
    public NeonLevelsController neon;

    static readonly int LookId = Shader.PropertyToID("_NlLook");
    static readonly int ActId = Shader.PropertyToID("_FnAct");
    static readonly int TearId = Shader.PropertyToID("_FnTear");
    static readonly int PanId = Shader.PropertyToID("_FnPan");
    static readonly int GazeId = Shader.PropertyToID("_FnGaze");
    static readonly int KanjiId = Shader.PropertyToID("_FnKanji");

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh backdropMesh;
    ChasmFog chasm;
    bool chasmTinted;
    AtmosphereLook finaleLook;

    int tearFrom, tearTo;
    float tearT = 1f;
    bool tearStarted;
    float envAct;

    Vector2 gaze = new Vector2(0.5f, 0.5f), glance;
    float nextGlance, runnerYAvg = float.NaN, lastYaw = float.NaN, yawRate;
    float pan, panVel;

    /// <summary>The act the backdrop shows now, 0..2 eased through the wipe (for other systems / tests).</summary>
    public float EnvironmentAct => envAct;
    public int RunnerAct { get; private set; }
    public bool OnScreen { get; private set; }

    void Awake()
    {
        if (pathGen == null) pathGen = FindFirstObjectByType<DynamicPathGenerator>();
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
        if (neon == null) neon = FindFirstObjectByType<NeonLevelsController>();
        Shader.SetGlobalVector(ActId, Vector4.zero);
        Shader.SetGlobalVector(TearId, Vector4.zero);
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (neon != null && neon.looks != null && neon.looks.Length >= Design) finaleLook = neon.looks[Design - 1];
        if (kanji != null) Shader.SetGlobalTexture(KanjiId, kanji);
        BuildBackdrop();
    }

    void OnEnable()
    {
        if (kanji != null) Shader.SetGlobalTexture(KanjiId, kanji);
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(ActId, Vector4.zero);
        Shader.SetGlobalVector(TearId, Vector4.zero);
        RestoreChasm();
        if (backdropRenderer != null) backdropRenderer.enabled = false;
    }

    void OnDestroy()
    {
        if (backdropMesh != null) Destroy(backdropMesh);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
    }

    // ------------------------------------------------------------------ acts

    int LevelFirst => pathGen != null ? pathGen.CheckpointLeg(finalePortal) : 0;

    int ActLen
    {
        get
        {
            if (pathGen == null) return 20;
            int first = pathGen.CheckpointLeg(finalePortal), end = pathGen.CheckpointLeg(finalePortal + 1);
            return Mathf.Max(4, (end - first) / Acts.Length);
        }
    }

    /// <summary>The acts the finale plays, in order: Tengu, Oni. The Idol (0) and the Clown (3) were cut by the user - their
    /// art and shader code are kept, benched. Must match FnActOf in FinaleCommon.hlsl.</summary>
    public static readonly int[] Acts = { 1, 2 };

    int ActOf(int serial, int first, int len) => Acts[Mathf.Max(0, Mathf.FloorToInt((serial - first) / (float)len)) % Acts.Length];

    void LateUpdate()
    {
        Vector4 look = Shader.GetGlobalVector(LookId);
        bool onA = Mathf.Abs(look.x - Design) < 0.5f, onB = Mathf.Abs(look.y - Design) < 0.5f;
        OnScreen = onA || onB;
        bool inForce = onA && look.y < 0.5f;

        int first = LevelFirst, len = ActLen;
        RunnerAct = pathGen != null ? ActOf(pathGen.Score, first, len) : Acts[0];
        UpdateTear(OnScreen);
        Shader.SetGlobalVector(ActId, new Vector4(first, len, RunnerAct, OnScreen ? 1f : 0f));

        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        if (OnScreen)
        {
            UpdateGaze();
            UpdatePan();
        }
        UpdateChasm(inForce);
    }

    void UpdateTear(bool on)
    {
        int now = RunnerAct;
        if (!on || !tearStarted)
        {
            tearFrom = tearTo = now;
            tearT = 1f;
            tearStarted = on;
        }
        else if (now != tearTo)
        {
            tearFrom = tearT >= 1f ? tearTo : (tearT < 0.5f ? tearFrom : tearTo);
            tearTo = now;
            tearT = tearFrom == tearTo ? 1f : 0f;
        }
        else if (tearT < 1f)
        {
            tearT = Mathf.MoveTowards(tearT, 1f, Time.deltaTime / Mathf.Max(0.1f, wipeSeconds));
        }
        float eased = tearT * tearT * (3f - 2f * tearT);
        envAct = Mathf.Lerp(tearFrom, tearTo, eased);
        Shader.SetGlobalVector(TearId, new Vector4(tearFrom, tearTo, eased, eased));
    }

    // ------------------------------------------------------------------ gaze + pan

    void UpdateGaze()
    {
        if (cam == null || runner == null) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        Vector3 vp = cam.WorldToViewportPoint(runner.transform.position);
        // climbs and drops: the runner's screen height against its slow average, exaggerated
        if (float.IsNaN(runnerYAvg)) runnerYAvg = vp.y;
        runnerYAvg = Mathf.Lerp(runnerYAvg, vp.y, 1f - Mathf.Exp(-dt * 0.8f));
        float dy = (vp.y - runnerYAvg) * verticalLead;
        // turning: the camera's yaw rate pushes the eyes the way the path turns
        float yaw = cam.transform.eulerAngles.y;
        if (!float.IsNaN(lastYaw)) yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(lastYaw, yaw) / dt, 1f - Mathf.Exp(-dt * 4f));
        lastYaw = yaw;
        // idle glances
        if (Time.time >= nextGlance)
        {
            nextGlance = Time.time + Random.Range(idleGlanceEvery.x, idleGlanceEvery.y);
            glance = Random.insideUnitCircle * idleGlanceSize;
        }
        Vector2 target = new Vector2(vp.x + yawRate * turnLead + glance.x, vp.y + dy + glance.y * 0.6f);
        target.x = Mathf.Clamp(target.x, -0.6f, 1.6f);
        target.y = Mathf.Clamp(target.y, -0.6f, 1.6f);
        gaze = Vector2.Lerp(gaze, target, 1f - Mathf.Exp(-dt * gazeEase));
        Shader.SetGlobalVector(GazeId, new Vector4(gaze.x, gaze.y, Mathf.Clamp01(Mathf.Abs(yawRate) / 90f), 0f));
    }

    float panYaw = float.NaN, turnAcc;

    void UpdatePan()
    {
        if (cam == null) return;
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        float yaw = cam.transform.eulerAngles.y;
        if (float.IsNaN(panYaw)) panYaw = yaw;
        turnAcc += Mathf.DeltaAngle(panYaw, yaw);
        panYaw = yaw;
        turnAcc = Mathf.MoveTowards(turnAcc, 0f, dt * recenter);
        float target = Mathf.Clamp(turnAcc / Mathf.Max(turnDegrees, 1f), -1.2f, 1.2f) * 0.9f + Mathf.Sin(Time.time * 0.07f) * 0.1f;
        pan = Mathf.SmoothDamp(pan, target, ref panVel, panEase, Mathf.Infinity, dt);
        float drift = Mathf.Sin(Time.time * 0.11f + 1.3f);
        float breathe = Mathf.Sin(Time.time * 0.6f);
        Shader.SetGlobalVector(PanId, new Vector4(pan, drift, breathe, 0f));
    }

    // ------------------------------------------------------------------ chasm colours per act

    void UpdateChasm(bool inForce)
    {
        if (chasm == null) chasm = ChasmFog.Active;
        if (chasm == null) return;
        if (!inForce) { RestoreChasm(); return; }
        int last = Mathf.Min(chasmTop.Length, Mathf.Min(chasmBottom.Length, chasmGlow.Length)) - 1;
        int a = Mathf.Clamp(Mathf.FloorToInt(envAct), 0, last), b = Mathf.Min(a + 1, last);
        float k = envAct - a;
        chasm.topColor = Color.Lerp(chasmTop[a], chasmTop[b], k);
        chasm.bottomColor = Color.Lerp(chasmBottom[a], chasmBottom[b], k);
        chasm.glowColor = Color.Lerp(chasmGlow[a], chasmGlow[b], k);
        chasmTinted = true;
    }

    void RestoreChasm()
    {
        if (!chasmTinted || chasm == null || finaleLook == null) return;
        chasmTinted = false;
        chasm.topColor = finaleLook.chasmTop;
        chasm.bottomColor = finaleLook.chasmBottom;
        chasm.glowColor = finaleLook.chasmGlow;
    }

    // ------------------------------------------------------------------ backdrop quad

    void BuildBackdrop()
    {
        if (backdropMaterial == null || cam == null) return;
        var go = new GameObject("FinaleBackdrop");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 1f);
        backdropMesh = new Mesh { name = "FinaleBackdropQuad" };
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
