using UnityEngine;

/// <summary>
/// Curly (Characters/Prefabs/Curly.prefab): a textured, skinned hero whose eye and hair are baked into one model, so it can not
/// move its eye from face to face like the totem. It keeps the totem's rhythm by riding on the same brain: the HeroCharacter
/// on this object runs the totem's blink timer (every 2.5 - 6 s, 0.14 s shut), the gaze (down the leg, swinging to the next
/// leg before a corner, a small idle wander) and, in turret mode, turns the whole head toward the player like the robot
/// heroes. This component only turns that into Curly's own rig:
///   - blink: HeroCharacter squeezes the empty eyeProbe on a blink (scale y / scale x = how open); that drives the Blink shape
///   - gaze: HeroCharacter.Gaze (-1..1, x = the viewer's right of the face = Curly's left) drives Look_Left/Right/Up/Down
///   - hair: the model's own "HairRace" loop (Animator), timed and scaled the way the totem's cape flutters: amplitude and
///     tempo grow with the runner's speed up to RunnerCape's fastSpeed (28 u/s), a flick on every landing, and the locs lag
///     behind when the head or the runner turns
/// Purely visual.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(975)]   // after HeroCharacter (962) has written the blink / gaze, and after the Animator
public class CurlyCharacter : MonoBehaviour
{
    [Header("Face")]
    public HeroCharacter hero;
    [Tooltip("The mesh with the Blink / Look_* blendshapes.")]
    public SkinnedMeshRenderer face;
    [Tooltip("HeroCharacter.eyeOpen: an empty it squeezes on a blink. Nothing is drawn on it.")]
    public Transform eyeProbe;
    [Range(0f, 100f)] public float blinkWeight = 100f;
    [Tooltip("Look_* weight at full gaze. The shapes stretch the iris past ~80.")]
    [Range(0f, 100f)] public float lookWeight = 72f;
    [Range(0f, 2f)] public float lookUpBoost = 1.4f;

    [Header("Hair - the totem cape's rhythm")]
    public Animator hairAnimator;
    [Tooltip("Hair bones (Hair_NN_k), filled by the builder, with their rest rotations.")]
    public Transform[] hairBones = new Transform[0];
    public Quaternion[] hairRest = new Quaternion[0];
    [Tooltip("Chain depth of each bone (1 root .. 3 tip).")]
    public int[] hairDepth = new int[0];
    [Tooltip("Runner speed at which the hair flies at full strength (RunnerCape.fastSpeed).")]
    public float fastSpeed = 28f;
    [Tooltip("Animation tempo standing still / at fastSpeed (1 = the clip as authored, a 4 s loop).")]
    public float idleTempo = 0.6f, runTempo = 1.35f;
    [Tooltip("Share of the clip's motion standing still (shop) / at fastSpeed.")]
    public float idleAmount = 0.4f, runAmount = 1.05f;
    [Tooltip("Speed the shop stage counts as (no runner there).")]
    [Range(0f, 1f)] public float shopSpeed01 = 0.35f;
    [Tooltip("Extra hair motion on a landing, fading in landingSeconds.")]
    public float landingKick = 0.7f, landingSeconds = 0.35f;
    [Tooltip("Degrees the locs trail per degree / second of turning, the most they trail, and how fast they catch up.")]
    public float turnLag = 0.06f, maxLag = 24f, lagSmooth = 0.14f;

    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests)
    int sBlink = -1, sLeft = -1, sRight = -1, sUp = -1, sDown = -1;
    float kick, lag, lagVel, lastYaw;
    bool hooked, yawReady;

    void Awake()
    {
        if (hero == null) hero = GetComponent<HeroCharacter>();
        if (face != null && face.sharedMesh != null)
        {
            Mesh m = face.sharedMesh;
            sBlink = m.GetBlendShapeIndex("Blink");
            sLeft = m.GetBlendShapeIndex("Look_Left");
            sRight = m.GetBlendShapeIndex("Look_Right");
            sUp = m.GetBlendShapeIndex("Look_Up");
            sDown = m.GetBlendShapeIndex("Look_Down");
        }
        if (hairAnimator != null) hairAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // the scaling below needs fresh bones every frame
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

    /// <summary>Shop icons: eye open and centred, hair at rest.</summary>
    public void PoseStill()
    {
        SetShape(sBlink, 0f); SetShape(sLeft, 0f); SetShape(sRight, 0f); SetShape(sUp, 0f); SetShape(sDown, 0f);
        for (int i = 0; i < hairBones.Length && i < hairRest.Length; i++) if (hairBones[i] != null) hairBones[i].localRotation = hairRest[i];
    }

    void LateUpdate()
    {
        UpdateFace();
        UpdateHair();
    }

    void SetShape(int index, float w)
    {
        if (index >= 0 && face != null) face.SetBlendShapeWeight(index, w);
    }

    void UpdateFace()
    {
        if (face == null) return;
        float shut = 0f;
        if (eyeProbe != null)
        {
            Vector3 s = eyeProbe.localScale;
            float open = s.x > 1e-4f ? s.y / s.x : 1f;          // 1 open .. 0.05 shut (the totem's squeeze)
            shut = Mathf.Clamp01(Mathf.InverseLerp(1f, 0.05f, open));
        }
        SetShape(sBlink, shut * blinkWeight);

        Vector2 g = hero != null ? hero.Gaze : Vector2.zero;
        g = Vector2.ClampMagnitude(g, 1f) * (1f - 0.6f * shut);   // lids down: the iris settles
        SetShape(sLeft, Mathf.Max(0f, g.x) * lookWeight);
        SetShape(sRight, Mathf.Max(0f, -g.x) * lookWeight);
        SetShape(sUp, Mathf.Clamp(g.y * lookWeight * lookUpBoost, 0f, 100f));
        SetShape(sDown, Mathf.Max(0f, -g.y) * lookWeight);
    }

    void UpdateHair()
    {
        float dt = Time.deltaTime;
        float speed01 = RunFeel.Speed01(runner, standIn, fastSpeed, 0.1f, shopSpeed01);
        if (kick > 0f) kick = Mathf.Max(0f, kick - dt / Mathf.Max(0.05f, landingSeconds));
        float amount = Mathf.Lerp(idleAmount, runAmount, speed01) + landingKick * Mathf.Sin(kick * Mathf.PI) * kick;
        if (hairAnimator != null) hairAnimator.speed = Mathf.Lerp(idleTempo, runTempo, speed01) * (1f + 0.5f * kick);

        // Turning (the head toward the player, the runner round a corner): the locs trail the turn and catch up.
        Transform head = hero != null && hero.turret != null ? hero.turret : transform;
        Vector3 f = head.forward;
        Vector3 up = transform.up;
        float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.forward, up), Vector3.ProjectOnPlane(f, up), up);
        float target = 0f;
        if (yawReady && dt > 1e-5f)
        {
            float rate = Mathf.DeltaAngle(lastYaw, yaw) / dt;
            if (Mathf.Abs(rate) < 2000f) target = Mathf.Clamp(-rate * turnLag, -maxLag, maxLag);   // a teleport / snap is no turn
        }
        lastYaw = yaw; yawReady = true;
        lag = Mathf.SmoothDamp(lag, target, ref lagVel, lagSmooth, Mathf.Infinity, dt);

        // Scale the clip's motion round the rest pose - only on bones the Animator wrote this frame, never twice.
        if (hairAnimator == null || !hairAnimator.isActiveAndEnabled || face == null || !face.enabled) return;
        int n = Mathf.Min(hairBones.Length, hairRest.Length);
        for (int i = 0; i < n; i++)
        {
            Transform b = hairBones[i];
            if (b == null) continue;
            b.localRotation = Quaternion.SlerpUnclamped(hairRest[i], b.localRotation, amount);
            if (Mathf.Abs(lag) > 0.05f)
            {
                int d = i < hairDepth.Length ? hairDepth[i] : 1;
                b.rotation = Quaternion.AngleAxis(lag * (d == 1 ? 0.5f : 0.25f), up) * b.rotation;
            }
        }
    }

    /// <summary>Show / hide with the hero (it mirrors the runner's cube): the hair starts over from rest, no swing.</summary>
    void OnEnable() { yawReady = false; lag = lagVel = 0f; }
}
