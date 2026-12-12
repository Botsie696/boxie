using UnityEngine;

/// <summary>
/// Swift (shop skin swift_totem, 2026-12-11): the default Totem block WITHOUT its cape - the Curve level's runner look, sold
/// in the shop. Built by SwiftTotemBuilder from TotemCharacter.prefab: the cape removed, PlayerTotem swapped for this, and a
/// CubeCover on the root (it hides the runner's cube and the scene's caped Totem and shows / hides this with the cube).
/// Same eye as PlayerTotem: it sits on whichever of the block's front / left / right / top faces turns most toward the
/// camera (switching during a blink), blinks, and the pupil looks the way the runner is going (swinging to the next leg
/// as a corner comes). In the shop (no runner) it stays on the front face and wanders a little. Purely visual.
/// </summary>
[DisallowMultipleComponent]
public class SwiftTotemEye : MonoBehaviour
{
    public Transform eyeWhite;
    public Transform pupil;
    public Renderer body;
    [Range(0f, 0.6f)] public float switchMargin = 0.18f;
    [Range(1f, 20f)] public float lookAhead = 7f;
    [Range(0f, 0.2f)] public float maxPupilOffset = 0.11f;
    [Range(0f, 1f)] public float straightGaze = 0.55f;
    [Range(0.01f, 0.5f)] public float pupilSmooth = 0.07f;
    [Range(0f, 0.05f)] public float idleWander = 0.02f;
    public Vector2 blinkEvery = new Vector2(2.5f, 6f);
    [Range(0.05f, 0.4f)] public float blinkSeconds = 0.14f;

    static readonly Vector3[] Faces = { Vector3.forward, Vector3.right, Vector3.left, Vector3.up };
    static readonly int EyeFaceId = Shader.PropertyToID("_EyeFace");

    CubeRailRunner runner;
    DynamicPathGenerator gen;
    Transform eyeRoot;
    MaterialPropertyBlock block;
    Vector3 pupilBase, eyeScale, pupilScale;
    Vector2 gaze, gazeVel;
    float nextBlink, blinkT = -1f;
    int face, pendingFace = -1;

    void Awake()
    {
        runner = GetComponentInParent<CubeRailRunner>();
        if (eyeWhite != null) { eyeRoot = eyeWhite.parent; eyeScale = eyeWhite.localScale; }
        if (pupil != null) { pupilBase = pupil.localPosition; pupilScale = pupil.localScale; }
        block = new MaterialPropertyBlock();
        nextBlink = Random.Range(blinkEvery.x, blinkEvery.y);
        ApplyFace(0);
    }

    void Start()
    {
        if (runner != null) gen = FindFirstObjectByType<DynamicPathGenerator>();
    }

    void LateUpdate()
    {
        ChooseFace();
        UpdateBlink();
        UpdateGaze();
    }

    void ChooseFace()
    {
        Camera cam = Camera.main;
        if (cam == null || runner == null) return;
        if (Vector3.Dot(transform.up, runner.transform.up) < 0.98f) return;   // mid-roll: the choice would flicker
        Vector3 toCam = cam.orthographic ? -cam.transform.forward : (cam.transform.position - transform.position).normalized;
        int best = face;
        float bestScore = Vector3.Dot(transform.TransformDirection(Faces[face]), toCam) + switchMargin;
        for (int i = 0; i < Faces.Length; i++)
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

    void UpdateGaze()
    {
        Vector3 lookWorld = Vector3.zero;
        float amount = 0f;
        if (runner != null && gen != null && runner.IsRunning && !runner.IsGameOver)
        {
            var seg = gen.PlayerSegment;
            var next = gen.SegmentAt(gen.PlayerSegmentIndex + 1);
            Vector3 fwd = seg != null && seg.direction.sqrMagnitude > 0.01f ? seg.direction.normalized : runner.transform.forward;
            float w = 0f;
            if (seg != null && next != null)
            {
                float toCorner = Vector3.Dot(seg.endPosition - runner.transform.position, fwd) + 0.5f * gen.cubeSize;
                w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, lookAhead, toCorner));
                lookWorld = Vector3.Slerp(fwd, next.direction.normalized, w);
            }
            else lookWorld = fwd;
            amount = Mathf.Lerp(straightGaze, 1f, w);
        }
        Vector2 target = Vector2.zero;
        if (eyeRoot != null && lookWorld != Vector3.zero)
        {
            Vector3 l = eyeRoot.InverseTransformDirection(lookWorld);
            Vector2 p = new Vector2(l.x, l.y);
            if (p.sqrMagnitude > 0.04f) target = p.normalized * (maxPupilOffset * amount * Mathf.Clamp01(p.magnitude * 1.5f));
        }
        float t = Time.time;
        float wander = runner == null ? idleWander * 2.5f : idleWander;   // the shop: a livelier look-around
        target += new Vector2(Mathf.PerlinNoise(t * 0.35f, 1.7f) - 0.5f, Mathf.PerlinNoise(3.1f, t * 0.35f) - 0.5f) * (2f * wander);
        gaze = Vector2.SmoothDamp(gaze, Vector2.ClampMagnitude(target, maxPupilOffset), ref gazeVel, pupilSmooth, Mathf.Infinity, Time.deltaTime);
        if (pupil != null) pupil.localPosition = pupilBase + new Vector3(gaze.x, gaze.y, 0f);
    }

    void UpdateBlink()
    {
        if (eyeWhite == null) return;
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
        // the discs lie with their axis out of the face: their local Z is the eye's up / down
        eyeWhite.localScale = new Vector3(eyeScale.x, eyeScale.y, eyeScale.z * squeeze);
        if (pupil != null) pupil.localScale = new Vector3(pupilScale.x, pupilScale.y, pupilScale.z * squeeze);
    }

    static Quaternion FaceRotation(int i) => Quaternion.LookRotation(Faces[i], i == 3 ? Vector3.forward : Vector3.up);

    void ApplyFace(int i)
    {
        face = i;
        if (eyeRoot != null && eyeRoot != transform) eyeRoot.localRotation = FaceRotation(i);
        if (body != null)
        {
            body.GetPropertyBlock(block);
            Vector3 n = Faces[i];
            block.SetVector(EyeFaceId, new Vector4(n.x, n.y, n.z, 0f));
            body.SetPropertyBlock(block);
        }
    }
}
