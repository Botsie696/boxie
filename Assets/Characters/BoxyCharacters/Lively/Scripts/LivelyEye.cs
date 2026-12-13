using UnityEngine;

/// <summary>
/// Lively characters (Frizz, Peeka, Glim, Knut, Shroom, Inky, Orbit, Mopsy): the ONE eye is not stuck on the front face.
/// Its EyeSwivel bone (eyeball + lids, and for some the periscope / helmet / head) turns smoothly toward the player's camera -
/// rolling round a round body, spinning a periscope, turning a helmet or a head - while the body itself never moves.
/// Now and then it glances down the track (where the runner is going), and a big swing comes with a blink.
/// Runs after HeroCharacter (962, blink timer + gaze) and CubeCharacterControl (eye / lids / hair, LateUpdate order 0);
/// it only ever writes the swivel bone. Purely visual.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(975)]
public class LivelyEye : MonoBehaviour
{
    public Transform swivel;
    public HeroCharacter hero;
    public CubeCharacterControl control;

    [Header("Reach")]
    [Tooltip("Yaw limit either side of straight ahead (deg). Ignored with fullTurn.")]
    [Range(0f, 180f)] public float maxYaw = 150f;
    public bool fullTurn;
    [Range(0f, 60f)] public float maxUp = 20f;
    [Range(0f, 60f)] public float maxDown = 10f;
    [Range(0f, 1f)] public float camShare = 1f;

    [Header("Feel")]
    [Range(0.03f, 0.6f)] public float smooth = 0.2f;
    [Tooltip("Idle look-around either side (deg).")]
    [Range(0f, 25f)] public float wander = 9f;
    [Tooltip("Seconds between glances down the track while running (random in range); 0 = never.")]
    public Vector2 glanceEvery = new Vector2(3.5f, 7f);
    public float glanceSeconds = 0.7f;
    [Tooltip("A swing bigger than this (deg) blinks on the way.")]
    public float blinkOnSwing = 70f;

    Quaternion rest;
    Vector3 upAxis, rightAxis;
    float yaw, yawVel, pitch, pitchVel, nextGlance, glanceLeft, lastBlink = -10f;
    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests)
    bool ready;

    void Awake() { Init(); }

    void Init()
    {
        if (ready || swivel == null) return;
        ready = true;
        if (hero == null) hero = GetComponent<HeroCharacter>();
        if (control == null) control = GetComponentInChildren<CubeCharacterControl>(true);
        rest = swivel.localRotation;
        Transform p = swivel.parent != null ? swivel.parent : transform;
        upAxis = p.InverseTransformDirection(transform.up).normalized;
        rightAxis = p.InverseTransformDirection(transform.right).normalized;
        nextGlance = Random.Range(glanceEvery.x, glanceEvery.y);
    }

    void Start() { runner = GetComponentInParent<CubeRailRunner>(); if (runner == null) standIn = GetComponentInParent<RunStandIn>(); }

    void LateUpdate()
    {
        Init();
        if (swivel == null) return;
        float dt = Time.deltaTime;
        Camera cam = hero != null && hero.viewCamera != null ? hero.viewCamera : Camera.main;
        float tYaw = 0f, tPitch = 0f;
        if (cam != null)
        {
            Vector3 toCam = cam.orthographic ? -cam.transform.forward : (cam.transform.position - swivel.position).normalized;
            Vector3 c = transform.InverseTransformDirection(toCam);
            // toward the camera, but never back over the shoulder (HeroCharacter.LookYaw: free in front, shrinking behind)
            tYaw = HeroCharacter.LookYaw(Mathf.Atan2(c.x, c.z) * Mathf.Rad2Deg, camShare, fullTurn ? 180f : maxYaw);
            tPitch = Mathf.Asin(Mathf.Clamp(c.y, -1f, 1f)) * Mathf.Rad2Deg * camShare;
        }
        // a glance down the track now and then (only while running)
        bool running = runner != null ? runner.IsRunning && !runner.IsGameOver : standIn != null && standIn.IsRunning && !standIn.IsGameOver;
        if (running && glanceEvery.y > 0f)
        {
            if (glanceLeft > 0f) glanceLeft -= dt;
            else if ((nextGlance -= dt) <= 0f) { glanceLeft = glanceSeconds; nextGlance = Random.Range(glanceEvery.x, glanceEvery.y); }
            if (glanceLeft > 0f) { tYaw = 0f; tPitch = 0f; }
        }
        float t = Time.time;
        tYaw += (Mathf.PerlinNoise(t * 0.45f, 3.7f) - 0.5f) * 2f * wander;
        tPitch += (Mathf.PerlinNoise(8.2f, t * 0.4f) - 0.5f) * wander;
        tYaw = Mathf.Clamp(tYaw, -Mathf.Min(maxYaw, HeroCharacter.LookBackLimit), Mathf.Min(maxYaw, HeroCharacter.LookBackLimit));
        tPitch = Mathf.Clamp(tPitch, -maxDown, maxUp);

        if (Mathf.Abs(Mathf.DeltaAngle(yaw, tYaw)) > blinkOnSwing && control != null && t - lastBlink > 0.8f)
        {
            control.Blink(); lastBlink = t;
        }
        yaw = Mathf.SmoothDampAngle(yaw, tYaw, ref yawVel, smooth, Mathf.Infinity, dt);
        pitch = Mathf.SmoothDamp(pitch, tPitch, ref pitchVel, smooth, Mathf.Infinity, dt);
        swivel.localRotation = Quaternion.AngleAxis(yaw, upAxis) * Quaternion.AngleAxis(-pitch, rightAxis) * rest;
    }

    /// <summary>Previews: snap to the current camera direction (edit mode, no smoothing).</summary>
    public void LookNow(Vector3 toCamWorld)
    {
        Init();
        Vector3 c = transform.InverseTransformDirection(toCamWorld.normalized);
        yaw = HeroCharacter.LookYaw(Mathf.Atan2(c.x, c.z) * Mathf.Rad2Deg, camShare, fullTurn ? 180f : maxYaw);
        pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(c.y, -1f, 1f)) * Mathf.Rad2Deg * camShare, -maxDown, maxUp);
        yawVel = pitchVel = 0f;
        swivel.localRotation = Quaternion.AngleAxis(yaw, upAxis) * Quaternion.AngleAxis(-pitch, rightAxis) * rest;
    }
}
