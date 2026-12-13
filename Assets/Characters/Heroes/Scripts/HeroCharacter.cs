using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Heroes: a one-eyed block character built on the totem's idea (PlayerTotem) - a huge eye that is always turned to the
/// player - plus hair, hats and cloth that move (HeroStrands, HeroSpring, HeroCloth). This object's +Z is the way the runner
/// runs, +Y its head (away from the rail), like the totem.
///   - the eye (and the painted face round it: HeroBody's FACE tile) sits on whichever of the block's front / left / right /
///     top faces is turned most toward the camera - never the back (the cape) or the bottom (the rail), and never the top
///     when the character wears something on its head. It changes face inside a blink, so it never jumps.
///   - the pupil looks the way the runner is going and swings to the next leg as a corner comes up; it wanders a little
///   - a robot head (turret) never changes eye face; it turns toward the player and round to the next leg (the user likes
///     it on the existing turret characters: Curly, Dreadeye, Lovely, Moo Cow, the screen characters, Scrappy).
///     turretLockedInRun = true keeps one square on the body in runs like the totem
///   - in a run (spawned by SkinApplier / the 3.12 debug character on the runner's CubeMesh): hides the plain cube and the
///     scene's own totem, shows and hides with the cube (death, restart, the door), squashes a little on a landing
///   - in the shop (no runner): the same eye logic against the shop camera, breathing
/// Purely visual: no colliders, nothing in the game reads it.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(962)]   // after RunnerVisualRig (0) and PlayerTotem (960), before HeroSpring (965) / HeroCloth (970) / HeroStrands (971)
public class HeroCharacter : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("Everything drawn rides on this; the landing squash and breathing are played on it.")]
    public Transform rig;
    public Renderer body;
    [Tooltip("Turned to the face the eye is on: +X = the viewer's right, +Y = the head, -Z = out of the face.")]
    public Transform faceRig;
    [Tooltip("Squeezed shut on a blink (the white, iris and pupil).")]
    public Transform eyeOpen;
    [Tooltip("Slides across the eye with the gaze (iris + pupil + glint).")]
    public Transform pupil;
    [Tooltip("Optional brow / lid: dips a little on a blink.")]
    public Transform brow;
    [Tooltip("Optional robot head: yaws toward the player and the next leg (then the eye never changes face).")]
    public Transform turret;

    [Header("Eye face")]
    [Tooltip("Off for characters with hair or a hat: the eye only uses the front and the two sides.")]
    public bool allowTopFace = true;
    [Tooltip("A face must be turned this much more toward the camera than the current one before the eye moves to it.")]
    [Range(0f, 0.6f)] public float switchMargin = 0.18f;

    [Header("Gaze")]
    [Range(1f, 20f)] public float lookAhead = 7f;
    [Tooltip("How far the pupil can slide across the eye (block units).")]
    [Range(0f, 0.25f)] public float maxPupilOffset = 0.1f;
    [Range(0f, 1f)] public float straightGaze = 0.55f;
    [Range(0.01f, 0.5f)] public float pupilSmooth = 0.07f;
    [Range(0f, 0.05f)] public float idleWander = 0.012f;

    [Header("Blink")]
    public Vector2 blinkEvery = new Vector2(2.5f, 6f);
    [Range(0.05f, 0.4f)] public float blinkSeconds = 0.14f;
    [Tooltip("How far the brow drops while the eye is shut.")]
    [Range(0f, 0.1f)] public float browDip = 0.03f;

    [Header("Turret")]
    [Tooltip("Share of the way the head turns toward the player on a straight.")]
    [Range(0f, 1f)] public float turretCamShare = 0.7f;
    [Range(0f, 180f)] public float turretMaxYaw = 120f;
    [Range(0.02f, 0.6f)] public float turretSmooth = 0.14f;
    [Tooltip("On: in a run the head stays square on the body like the totem (turns only when the runner turns). Off (default): " +
             "the head turns toward the player and round to the next leg. The shop always turns it.")]
    public bool turretLockedInRun = false;
    [Tooltip("Block heroes with no separate head: the whole block (Rig) is the turret - it turns toward the player and round to " +
             "the next leg like Curly; the eye stays on the front face. Keep turretMaxYaw small so it reads as a look, not a spin.")]
    public bool turnWholeBody = false;

    [Header("Feel")]
    [Range(0f, 0.3f)] public float landingSquash = 0.1f;
    [Tooltip("Show / hide with the runner's own cube (death shatter, restart, the checkpoint door).")]
    public bool mirrorCubeVisibility = true;
    [Tooltip("Hide the runner's white readability rim (CloseCallFX's RunnerRim, a 1.14 hull round the cube). Block heroes fill it " +
             "like the totem and keep it as an outline; textured characters with hair (Curly, Dreadeye) read as a white box in it, " +
             "so they turn it off and carry their own rim light in the shader instead.")]
    public bool hideRunnerRim = false;
    [Tooltip("The camera the eye turns to. Empty = Camera.main (the shop sets its stage camera).")]
    public Camera viewCamera;

    [Header("Moving parts (filled by the builder)")]
    public HeroCloth[] cloths = new HeroCloth[0];
    public HeroStrands[] strands = new HeroStrands[0];
    public HeroSpring[] springs = new HeroSpring[0];

    static readonly Vector3[] Faces = { Vector3.forward, Vector3.right, Vector3.left, Vector3.up };
    static readonly int EyeFaceId = Shader.PropertyToID("_EyeFace");

    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests): look ahead + landings from it
    DynamicPathGenerator gen;
    MaterialPropertyBlock block;
    readonly List<Renderer> hidden = new List<Renderer>();
    readonly List<Renderer> mine = new List<Renderer>();
    MeshRenderer cubeRenderer, runnerRim;
    Vector3 pupilBase, eyeScale, browBase, rigScale, rigPos;
    Quaternion turretBase = Quaternion.identity;
    Vector2 gaze, gazeVel;
    float nextBlink, blinkT = -1f, squash, widen, turretYaw, turretVel;
    int face, pendingFace = -1;
    bool inited, shown = true, hooked;

    /// <summary>The face the eye is on: 0 front, 1 right, 2 left, 3 top. For tests.</summary>
    public int EyeFace => face;
    /// <summary>Where the pupil is looking, -1..1 per axis of the eye. For tests.</summary>
    public Vector2 Gaze => maxPupilOffset > 0f ? gaze / maxPupilOffset : Vector2.zero;

    void Awake() { Init(); }

    void Init()
    {
        if (inited) return;
        inited = true;
        if (rig == null) rig = transform;
        rigScale = rig.localScale;
        rigPos = rig.localPosition;
        if (eyeOpen != null) eyeScale = eyeOpen.localScale;
        if (pupil != null) pupilBase = pupil.localPosition;
        if (brow != null) browBase = brow.localPosition;
        if (turnWholeBody && turret == null && rig != transform) turret = rig;
        if (turret != null) turretBase = turret.localRotation;
        block = new MaterialPropertyBlock();
        nextBlink = Random.Range(blinkEvery.x, blinkEvery.y);
        ApplyFace(0);
    }

    void Start()
    {
        runner = GetComponentInParent<CubeRailRunner>();
        if (runner == null)
        {
            standIn = GetComponentInParent<RunStandIn>();
            if (standIn != null) standIn.Landed += OnLanded;
            return;
        }
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        cubeRenderer = transform.parent != null ? transform.parent.GetComponent<MeshRenderer>() : null;
        // The scene's own eye block steps aside for a hero.
        foreach (PlayerTotem t in runner.GetComponentsInChildren<PlayerTotem>(true)) t.gameObject.SetActive(false);
        // Everything else drawn on the runner's cube (the cube itself, a hat, overlays) - not the trail or effects.
        if (transform.parent != null)
            foreach (MeshRenderer r in transform.parent.GetComponentsInChildren<MeshRenderer>(true))
                if (!r.transform.IsChildOf(transform) && r.name != "RunnerRim") hidden.Add(r);   // the rim: see hideRunnerRim
        GetComponentsInChildren(true, mine);
        runner.Landed += OnLanded;
        if (gen != null) gen.CloseCallAwarded += OnCloseCall;
        hooked = true;
    }

    void OnDestroy()
    {
        foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false;
        if (runnerRim != null) runnerRim.forceRenderingOff = false;
        if (standIn != null) standIn.Landed -= OnLanded;
        if (!hooked) return;
        if (runner != null) runner.Landed -= OnLanded;
        if (gen != null) gen.CloseCallAwarded -= OnCloseCall;
    }

    void OnLanded() { squash = 1f; }
    void OnCloseCall(int a, int b, int c) { widen = 1f; }

    /// <summary>Shop icons / previews: the eye on the front face, cloth and hair in their rest shape, nothing simulated yet.</summary>
    public void PoseStill(int eyeFace = 0)
    {
        Init();
        ApplyFace(Mathf.Clamp(eyeFace, 0, allowTopFace ? 3 : 2));
        foreach (HeroCloth c in cloths) if (c != null) c.PoseStill();
        foreach (HeroStrands s in strands) if (s != null) s.PoseStill();
    }

    void LateUpdate()
    {
        if (runner != null) Mirror();
        Camera cam = viewCamera != null ? viewCamera : Camera.main;
        Vector3 toCam = Vector3.zero;
        if (cam != null) toCam = cam.orthographic ? -cam.transform.forward : (cam.transform.position - transform.position).normalized;

        ComputeLook(out Vector3 lookWorld, out float amount, out float corner);
        if (turret != null) UpdateTurret(toCam, lookWorld, corner);
        else if (cam != null) ChooseFace(toCam);
        UpdateBlink();
        UpdateGaze(lookWorld, amount);
        UpdateBody();
    }

    // In a run: the plain cube never draws; the hero draws whenever the game would draw the cube.
    void Mirror()
    {
        foreach (Renderer r in hidden) if (r != null && !r.forceRenderingOff) r.forceRenderingOff = true;
        if (hideRunnerRim)
        {
            // CloseCallFX may build the rim after this hero started: look for it until found.
            if (runnerRim == null && transform.parent != null)
            {
                Transform t = transform.parent.Find("RunnerRim");
                if (t != null) runnerRim = t.GetComponent<MeshRenderer>();
            }
            if (runnerRim != null && !runnerRim.forceRenderingOff) runnerRim.forceRenderingOff = true;
        }
        bool show = !mirrorCubeVisibility || cubeRenderer == null || cubeRenderer.enabled;
        if (show == shown) return;
        shown = show;
        foreach (Renderer r in mine) if (r != null) r.enabled = show;
        if (show)
        {
            foreach (HeroCloth c in cloths) if (c != null) c.Snap();
            foreach (HeroStrands s in strands) if (s != null) s.Snap();
            foreach (HeroSpring s in springs) if (s != null) s.Snap();
        }
    }

    // The face rig on face i, in this block's space: -Z out of the face, +Y the block's head (top face: the running direction).
    static Quaternion FaceRotation(int i) => Quaternion.LookRotation(-Faces[i], i == 3 ? Vector3.forward : Vector3.up);

    void ApplyFace(int i)
    {
        if (turnWholeBody) i = 0;   // the body turns instead: the eye never leaves the front face
        bool moved = face != i;
        face = i;
        if (turret == null && faceRig != null)
        {
            faceRig.localRotation = FaceRotation(i);
            // what rides on the face (a moustache) jumps with it: no swing across the block
            if (moved) foreach (HeroSpring s in springs) if (s != null && s.transform.IsChildOf(faceRig)) s.Snap();
        }
        if (body != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            body.GetPropertyBlock(block);
            Vector3 n = Faces[i];
            block.SetVector(EyeFaceId, new Vector4(n.x, n.y, n.z, 0f));
            body.SetPropertyBlock(block);
        }
    }

    void ChooseFace(Vector3 toCam)
    {
        // Not while the block is mid-roll (its head is not on the root's up yet): the choice would flicker.
        if (runner != null && Vector3.Dot(transform.up, runner.transform.up) < 0.98f) return;
        int count = allowTopFace ? 4 : 3;
        int best = face;
        float bestScore = Vector3.Dot(transform.TransformDirection(Faces[face]), toCam) + switchMargin;
        for (int i = 0; i < count; i++)
        {
            float s = Vector3.Dot(transform.TransformDirection(Faces[i]), toCam);
            if (s > bestScore) { bestScore = s; best = i; }
        }
        if (best != face && pendingFace < 0)
        {
            pendingFace = best;
            if (blinkT < 0f) blinkT = 0f;   // close the eye, move it while closed
        }
    }

    // Where the hero is looking, in world space: down the leg, swinging to the next one near the corner.
    void ComputeLook(out Vector3 lookWorld, out float amount, out float corner)
    {
        lookWorld = Vector3.zero; amount = 0f; corner = 0f;
        if (runner == null && standIn != null)
        {
            // the curve quests: the same look, from the stand-in's way ahead and distance to the next turn
            if (!standIn.IsRunning || standIn.IsGameOver) return;
            corner = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, lookAhead, standIn.ToCorner));
            lookWorld = Vector3.Slerp(standIn.Ahead, standIn.NextAhead, corner);
            amount = Mathf.Lerp(straightGaze, 1f, corner);
            return;
        }
        if (runner == null) { lookWorld = transform.forward; amount = straightGaze; return; }
        if (gen == null || !runner.IsRunning || runner.IsGameOver) return;
        var seg = gen.PlayerSegment;
        var next = gen.SegmentAt(gen.PlayerSegmentIndex + 1);
        Vector3 fwd = seg != null && seg.direction.sqrMagnitude > 0.01f ? seg.direction.normalized : runner.transform.forward;
        if (seg != null && next != null)
        {
            float toCorner = Vector3.Dot(seg.endPosition - runner.transform.position, fwd) + 0.5f * gen.cubeSize;
            corner = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, lookAhead, toCorner));
            lookWorld = Vector3.Slerp(fwd, next.direction.normalized, corner);
        }
        else lookWorld = fwd;
        amount = Mathf.Lerp(straightGaze, 1f, corner);
    }

    void UpdateGaze(Vector3 lookWorld, float amount)
    {
        Vector2 target = Vector2.zero;
        if (faceRig != null && lookWorld != Vector3.zero)
        {
            Vector3 l = faceRig.InverseTransformDirection(lookWorld);
            Vector2 p = new Vector2(l.x, l.y);
            // Looking straight out of the face (running toward the camera): the pupil stays centred.
            if (p.sqrMagnitude > 0.04f) target = p.normalized * (maxPupilOffset * amount * Mathf.Clamp01(p.magnitude * 1.5f));
        }
        float t = Time.time;
        target += new Vector2(Mathf.PerlinNoise(t * 0.35f, 1.7f) - 0.5f, Mathf.PerlinNoise(3.1f, t * 0.35f) - 0.5f) * (2f * idleWander);
        gaze = Vector2.SmoothDamp(gaze, Vector2.ClampMagnitude(target, maxPupilOffset), ref gazeVel, pupilSmooth, Mathf.Infinity, Time.deltaTime);
        if (pupil != null) pupil.localPosition = pupilBase + new Vector3(gaze.x, gaze.y, 0f);
    }

    /// <summary>
    /// The most a head / eye ever turns from the body's front (deg): a character never looks back over its shoulder at the
    /// player (user rule 2026-12-12). Coming toward the camera it may look straight at it; moving away the turn toward the
    /// camera shrinks, from this limit with the camera side-on to <see cref="LookBehindYaw"/> with the camera straight behind.
    /// </summary>
    public const float LookBackLimit = 85f, LookBehindYaw = 25f;

    /// <summary>The yaw toward a camera seen at camYaw (deg from the body's front), with the look-back rule applied.</summary>
    public static float LookYaw(float camYaw, float share, float maxYaw)
    {
        float y = Mathf.Clamp(camYaw * share, -maxYaw, maxYaw);
        float behind = Mathf.InverseLerp(90f, 180f, Mathf.Abs(camYaw));   // 0 = camera in front / side-on, 1 = straight behind
        float cap = Mathf.Lerp(LookBackLimit - 5f, LookBehindYaw, behind * (2f - behind));
        return Mathf.Clamp(y, -cap, cap);
    }

    void UpdateTurret(Vector3 toCam, Vector3 lookWorld, float corner)
    {
        if ((runner != null || standIn != null) && turretLockedInRun)
        {
            // Like the totem: no turn of its own on the leg; the eye's pupil still looks ahead.
            turretYaw = turretVel = 0f;
            turret.localRotation = turretBase;
            return;
        }
        float yawCam = 0f, yawLook = 0f;
        Vector3 c = transform.InverseTransformDirection(toCam); c.y = 0f;
        if (c.sqrMagnitude > 1e-4f) yawCam = LookYaw(Mathf.Atan2(c.x, c.z) * Mathf.Rad2Deg, turretCamShare, turretMaxYaw);
        if (lookWorld != Vector3.zero)
        {
            Vector3 g = transform.InverseTransformDirection(lookWorld); g.y = 0f;
            if (g.sqrMagnitude > 0.01f) yawLook = Mathf.Atan2(g.x, g.z) * Mathf.Rad2Deg;
        }
        float t = Time.time;
        float target = Mathf.LerpAngle(yawCam, yawLook, corner) + (Mathf.PerlinNoise(t * 0.4f, 7.3f) - 0.5f) * 14f;
        target = Mathf.Clamp(target, -LookBackLimit, LookBackLimit);   // never back over the shoulder
        turretYaw = Mathf.SmoothDampAngle(turretYaw, target, ref turretVel, turretSmooth, Mathf.Infinity, Time.deltaTime);
        float nod = (Mathf.PerlinNoise(9.1f, t * 0.5f) - 0.5f) * 8f - squash * 10f;
        turret.localRotation = turretBase * Quaternion.Euler(nod, turretYaw, 0f);
    }

    void UpdateBlink()
    {
        float squeeze = 1f;
        if (blinkT >= 0f)
        {
            blinkT += Time.deltaTime;
            float u = Mathf.Clamp01(blinkT / blinkSeconds);
            squeeze = Mathf.Lerp(1f, 0.05f, Mathf.Sin(u * Mathf.PI));
            if (u >= 0.5f && pendingFace >= 0) { ApplyFace(pendingFace); pendingFace = -1; gaze = gazeVel = Vector2.zero; }
            if (u >= 1f) { blinkT = -1f; nextBlink = Random.Range(blinkEvery.x, blinkEvery.y); }
        }
        else if ((nextBlink -= Time.deltaTime) <= 0f) blinkT = 0f;

        if (widen > 0f) widen = Mathf.Max(0f, widen - Time.deltaTime / 0.45f);
        float w = 1f + 0.16f * Mathf.Sin(widen * Mathf.PI);
        if (eyeOpen != null) eyeOpen.localScale = new Vector3(eyeScale.x * w, eyeScale.y * squeeze * w, eyeScale.z);
        if (brow != null) brow.localPosition = browBase + new Vector3(0f, -browDip * (1f - squeeze) + 0.03f * Mathf.Sin(widen * Mathf.PI), 0f);
    }

    // Landing squash (kept standing on the rail) and, with no runner, a slow breath.
    void UpdateBody()
    {
        float s = 0f;
        if (squash > 0f)
        {
            squash = Mathf.Max(0f, squash - Time.deltaTime / 0.2f);
            s = landingSquash * Mathf.Sin(squash * Mathf.PI) * squash;
        }
        else if (runner == null && standIn == null) s = 0.012f * Mathf.Sin(Time.time * 2.1f);
        rig.localScale = Vector3.Scale(rigScale, new Vector3(1f + s * 0.6f, 1f - s, 1f + s * 0.6f));
        rig.localPosition = rigPos + new Vector3(0f, -0.5f * s * rigScale.y, 0f);
    }
}
