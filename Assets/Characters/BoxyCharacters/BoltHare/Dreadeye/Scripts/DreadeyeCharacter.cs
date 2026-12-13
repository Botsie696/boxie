using UnityEngine;

/// <summary>
/// Dreadeye (Characters/Prefabs/Dreadeye.prefab): a textured cyber-cyclops block with 43 floating dreadlocks. Like Curly it
/// rides on the totem's brain - the HeroCharacter on this object runs the blink timer, the gaze (down the leg, swinging to the
/// next leg before a corner, a small idle wander) and, in turret mode, turns the whole head toward the player. This component
/// turns that into Dreadeye's own rig:
///   - blink: HeroCharacter squeezes the empty eyeProbe (scale y / scale x = how open) -> the Blink shape on Lids and Face
///   - gaze: HeroCharacter.Gaze (-1..1, x = the viewer's right of the face) slides the real Pupil mesh across the eye white
///   - a close call (HeroCharacter widens the probe) flashes the Surprised shape
///   - locks: a lock-only copy of the model's "Run" loop (Animator), timed and scaled like the totem's cape: amplitude and tempo
///     grow with the runner's speed up to RunnerCape's fastSpeed, a flick on every landing, and the locks trail the head's and
///     the runner's turns
/// Purely visual.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(975)]   // after HeroCharacter (962) has written the blink / gaze, and after the Animator
public class DreadeyeCharacter : MonoBehaviour
{
    [Header("Eye")]
    public HeroCharacter hero;
    [Tooltip("Meshes carrying the Blink / Surprised shapes (Lids, Face).")]
    public SkinnedMeshRenderer[] faces = new SkinnedMeshRenderer[0];
    [Tooltip("HeroCharacter.eyeOpen: an empty it squeezes on a blink and widens on a close call. Nothing is drawn on it.")]
    public Transform eyeProbe;
    [Tooltip("The pupil mesh; slides across the eye white with the gaze.")]
    public Transform pupil;
    [Tooltip("The face frame the gaze is measured in (HeroCharacter.faceRig: +X the viewer's right, +Y up).")]
    public Transform faceFrame;
    [Tooltip("How far the pupil slides at full gaze, in model units (the model's pupil_range).")]
    public float pupilRange = 0.06f;
    [Range(0f, 100f)] public float blinkWeight = 100f;
    [Range(0f, 100f)] public float surpriseWeight = 70f;

    [Header("Locks - the totem cape's rhythm")]
    public Animator hairAnimator;
    [Tooltip("Lock bones (LockNN_k), filled by the builder, with their rest rotations.")]
    public Transform[] hairBones = new Transform[0];
    public Quaternion[] hairRest = new Quaternion[0];
    [Tooltip("Chain depth of each bone (0 root .. 2 tip).")]
    public int[] hairDepth = new int[0];
    public float fastSpeed = 28f;
    [Tooltip("Animation tempo standing still / at fastSpeed (1 = the clip as authored, a 2 s loop).")]
    public float idleTempo = 0.45f, runTempo = 1.1f;
    [Tooltip("Share of the clip's motion standing still (shop) / at fastSpeed.")]
    public float idleAmount = 0.45f, runAmount = 1.05f;
    [Range(0f, 1f)] public float shopSpeed01 = 0.35f;
    public float landingKick = 0.7f, landingSeconds = 0.35f;
    [Tooltip("Degrees the locks trail per degree / second of turning, the most they trail, and how fast they catch up.")]
    public float turnLag = 0.06f, maxLag = 24f, lagSmooth = 0.14f;

    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests)
    int[] sBlink = new int[0], sSurprise = new int[0];
    Vector3 pupilBase;
    float kick, lag, lagVel, lastYaw;
    bool hooked, yawReady;

    void Awake()
    {
        if (hero == null) hero = GetComponent<HeroCharacter>();
        sBlink = new int[faces.Length];
        sSurprise = new int[faces.Length];
        for (int i = 0; i < faces.Length; i++)
        {
            Mesh m = faces[i] != null ? faces[i].sharedMesh : null;
            sBlink[i] = m != null ? m.GetBlendShapeIndex("Blink") : -1;
            sSurprise[i] = m != null ? m.GetBlendShapeIndex("Surprised") : -1;
        }
        if (pupil != null) pupilBase = pupil.localPosition;
        if (hairAnimator != null) hairAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }

    void Start()
    {
        runner = GetComponentInParent<CubeRailRunner>();
        if (runner != null) { runner.Landed += OnLanded; hooked = true; }
        else if ((standIn = GetComponentInParent<RunStandIn>()) != null) standIn.Landed += OnLanded;   // the curve quests
    }

    void OnDestroy()
    {
        if (hooked && runner != null) runner.Landed -= OnLanded;
        if (standIn != null) standIn.Landed -= OnLanded;
    }

    void OnLanded() { kick = 1f; }

    /// <summary>Shop icons: eye open and centred, locks at rest.</summary>
    public void PoseStill()
    {
        for (int i = 0; i < faces.Length; i++) { SetShape(i, sBlink, 0f); SetShape(i, sSurprise, 0f); }
        if (pupil != null) pupil.localPosition = pupilBase;
        for (int i = 0; i < hairBones.Length && i < hairRest.Length; i++) if (hairBones[i] != null) hairBones[i].localRotation = hairRest[i];
    }

    void LateUpdate()
    {
        UpdateEye();
        UpdateHair();
    }

    void SetShape(int face, int[] index, float w)
    {
        if (face < index.Length && index[face] >= 0 && faces[face] != null) faces[face].SetBlendShapeWeight(index[face], w);
    }

    void UpdateEye()
    {
        float shut = 0f, wide = 0f;
        if (eyeProbe != null)
        {
            Vector3 s = eyeProbe.localScale;
            float open = s.x > 1e-4f ? s.y / s.x : 1f;   // 1 open .. 0.05 shut (the totem's squeeze)
            shut = Mathf.Clamp01(Mathf.InverseLerp(1f, 0.05f, open));
            wide = Mathf.Clamp01((s.x - 1f) / 0.16f);    // a close call widens the probe up to x1.16
        }
        for (int i = 0; i < faces.Length; i++)
        {
            SetShape(i, sBlink, shut * blinkWeight);
            SetShape(i, sSurprise, wide * surpriseWeight);
        }

        if (pupil == null || pupil.parent == null) return;
        Vector2 g = hero != null ? Vector2.ClampMagnitude(hero.Gaze, 1f) : Vector2.zero;
        g *= 1f - 0.6f * shut;   // lids down: the pupil settles
        Transform f = faceFrame != null ? faceFrame : transform;
        // pupilRange is in model units (the eye white's own space), so the slide grows and shrinks with the model
        Vector3 world = (f.right * g.x + f.up * g.y) * (pupilRange * pupil.parent.lossyScale.x);
        pupil.localPosition = pupilBase + pupil.parent.InverseTransformVector(world);
    }

    void UpdateHair()
    {
        float dt = Time.deltaTime;
        float speed01 = RunFeel.Speed01(runner, standIn, fastSpeed, 0.1f, shopSpeed01);
        if (kick > 0f) kick = Mathf.Max(0f, kick - dt / Mathf.Max(0.05f, landingSeconds));
        float amount = Mathf.Lerp(idleAmount, runAmount, speed01) + landingKick * Mathf.Sin(kick * Mathf.PI) * kick;
        if (hairAnimator != null) hairAnimator.speed = Mathf.Lerp(idleTempo, runTempo, speed01) * (1f + 0.5f * kick);

        Transform head = hero != null && hero.turret != null ? hero.turret : transform;
        Vector3 up = transform.up;
        float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.forward, up), Vector3.ProjectOnPlane(head.forward, up), up);
        float target = 0f;
        if (yawReady && dt > 1e-5f)
        {
            float rate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            if (Mathf.Abs(rate) < 2000f) target = Mathf.Clamp(-rate * turnLag, -maxLag, maxLag);   // a teleport / snap is no turn
        }
        lastYaw = yaw; yawReady = true;
        lag = Mathf.SmoothDamp(lag, target, ref lagVel, lagSmooth, Mathf.Infinity, dt);

        // Scale the clip's motion round the rest pose - only on bones the Animator wrote this frame, never twice.
        if (hairAnimator == null || !hairAnimator.isActiveAndEnabled) return;
        int n = Mathf.Min(hairBones.Length, hairRest.Length);
        for (int i = 0; i < n; i++)
        {
            Transform b = hairBones[i];
            if (b == null) continue;
            b.localRotation = Quaternion.SlerpUnclamped(hairRest[i], b.localRotation, amount);
            if (Mathf.Abs(lag) > 0.05f)
            {
                int d = i < hairDepth.Length ? hairDepth[i] : 0;
                b.rotation = Quaternion.AngleAxis(lag * (d == 0 ? 0.5f : 0.25f), up) * b.rotation;
            }
        }
    }

    /// <summary>Show / hide with the hero (it mirrors the runner's cube): the locks start over from rest, no swing.</summary>
    void OnEnable() { yawReady = false; lag = lagVel = 0f; }
}
