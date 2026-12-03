using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime control for the cube characters (curly / moocow / lovely ...) exported by boxy_kit/cube_char.py.
/// Put it on the imported model's root. Works with or without the imported clips:
///  - Eyes : auto blink + manual blink (Lid_Upper/Lid_Lower bones slerped to their *_Closed markers, or the Blink
///           blendshape on characters that use one) + look direction (Eye bone, rotated about the eyeball).
///  - Hair : optional procedural "racing wind" on the Hair_NN_n bones (same motion as the RaceIdle clip,
///           but with live strength / speed / direction).
///  - Screen / lens faces (computerguy, greenscreen, neonbyte, toby, nova): blink = "Eye_Squash" (screen eye squashes
///           to a line) or "Shutter_Upper"/"Shutter_Lower" (lens shutters slide shut) - bone scale along the
///           character's up axis; look = Eye bone (pivots at the glass curvature centre); the "*_Screen" material
///           gets its emission switched on (glow / tint / flicker below).
/// Runs in LateUpdate, so whatever is enabled here wins over the Animator for those channels.
/// The head itself is never moved.
/// </summary>
[DisallowMultipleComponent]
public class CubeCharacterControl : MonoBehaviour
{
    [Header("Eyes")]
    [Tooltip("Drive the eyes (lids + look) from this component (overrides blinks baked in RaceIdle).")]
    public bool driveEyes = true;
    public bool autoBlink = true;
    [Tooltip("Random time between blinks (seconds).")]
    public Vector2 blinkInterval = new Vector2(2.5f, 5f);
    public float blinkDuration = 0.22f;
    [Range(0f, 1f)] public float blink;
    [Tooltip("-1 = character's right, +1 = character's left")]
    [Range(-1f, 1f)] public float lookX;
    [Tooltip("-1 = down, +1 = up")]
    [Range(-1f, 1f)] public float lookY;
    [Tooltip("Eye bone rotation at look = +-1 (degrees). Per-character values are in <name>_info.json.")]
    public float maxLookSideways = 14f, maxLookUp = 7f, maxLookDown = 10f;

    [Tooltip("Screen/lens characters: use their own look limits (5 deg sideways, 4-4.5 up/down) instead of the values above.")]
    public bool autoLookLimits = true;
    [Tooltip("Eye_Squash scale along up when closed (screen eyes).")]
    public float squashClosedScale = 0.06f;
    [Tooltip("Shutter_* scale along up when closed (lens shutters are stored squashed to 3% = open).")]
    public float shutterClosedScale = 33.333f;

    [Header("Cube")]
    [Tooltip("Add an exact 1x1x1 BoxCollider around the cube body (pivot = cube centre). Renderer bounds include " +
             "hair/cables, the collider is the true cube.")]
    public bool addCubeCollider = false;

    [Header("Screen / lens glow (*_Screen material)")]
    public bool driveScreen = true;
    public Color screenTint = Color.white;
    [Range(0f, 4f)] public float screenGlow = 1.3f;
    [Range(0f, 0.5f)] public float screenFlicker = 0.04f;

    [Header("Hair (procedural racing wind)")]
    [Tooltip("Animate the hair bones from code. Leave off to use the HairRace / RaceIdle clips instead.")]
    public bool proceduralHair = false;
    [Range(0f, 3f)] public float windStrength = 1f;
    [Range(0f, 3f)] public float flutterSpeed = 1f;
    [Tooltip("Direction the air flows, in the character's local space. Racing forward = air flows backwards (-Z).")]
    public Vector3 windDirection = new Vector3(0f, 0f, -1f);

    SkinnedMeshRenderer smr;
    int iBlink = -1;
    readonly List<Transform> eyes = new List<Transform>();
    readonly List<Quaternion> eyeRest = new List<Quaternion>();
    readonly List<Quaternion> eyeRestToRoot = new List<Quaternion>();
    // bone lids: "Lid_Upper" / "Lid_Lower" (rest = open) and a sibling "<name>_Closed" holding the closed pose
    readonly List<Transform> lids = new List<Transform>();
    readonly List<Quaternion> lidOpen = new List<Quaternion>();
    readonly List<Quaternion> lidClosed = new List<Quaternion>();
    float nextBlink, blinkStart = -10f;
    // scale blinks: bone, rest scale, closed scale (rest with the up-axis component multiplied)
    readonly List<Transform> scaleBlink = new List<Transform>();
    readonly List<Vector3> scaleOpen = new List<Vector3>();
    readonly List<Vector3> scaleClosed = new List<Vector3>();
    readonly List<Material> screenMats = new List<Material>();
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");

    class HairBone
    {
        public Transform t;
        public Quaternion rest;
        public Vector3 restDirLocalToRoot;   // bone direction at rest, in character space
        public Quaternion restRotLocalToRoot;
        public int segment;                  // 1..3 from the tip-most parent
        public float phase;
        public Vector3 rootPos;              // position in character space (gust wave runs front -> back)
        public int chain;
    }
    readonly List<HairBone> hair = new List<HairBone>();

    void Awake()
    {
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex("Blink") >= 0) { smr = r; break; }
        }
        if (smr != null)
        {
            var m = smr.sharedMesh;
            iBlink = m.GetBlendShapeIndex("Blink");
        }
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            // Eye_Squash is the blink bone, a child of Eye on the same pivot: rotating it too doubled the look
            if (t.name == "Eye" || (t.name.StartsWith("Eye_") && t.name != "Eye_Squash"))
            {
                eyes.Add(t); eyeRest.Add(t.localRotation);
                eyeRestToRoot.Add(Quaternion.Inverse(transform.rotation) * t.rotation);
            }
            else if (t.name.StartsWith("Lid_") && !t.name.EndsWith("_Closed") && t.parent != null)
            {
                var closed = t.parent.Find(t.name + "_Closed");
                if (closed != null) { lids.Add(t); lidOpen.Add(t.localRotation); lidClosed.Add(closed.localRotation); }
            }
            if (t.name == "Eye_Squash" || t.name.StartsWith("Shutter_"))
            {
                // which local axis is the character's up? scale only that one
                Vector3 up = t.InverseTransformDirection(transform.up);
                int ax = Mathf.Abs(up.x) > Mathf.Abs(up.y) ? (Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : 2)
                                                            : (Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2);
                Vector3 open = t.localScale, closedS = open;
                closedS[ax] *= t.name == "Eye_Squash" ? squashClosedScale : shutterClosedScale;
                scaleBlink.Add(t); scaleOpen.Add(open); scaleClosed.Add(closedS);
            }
        }
        if (autoLookLimits && scaleBlink.Count > 0)
        {
            bool lens = scaleBlink.Exists(b => b.name.StartsWith("Shutter_"));
            maxLookSideways = 5f; maxLookUp = lens ? 4.5f : 4f; maxLookDown = lens ? 4.5f : 4f;
        }
        if (driveScreen)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.name.Contains("_Screen")) continue;
                    m = new Material(m) { name = m.name + " (live)" };   // only the screen is instanced (glow per character)
                    if (m.HasProperty(EmissionMap) && m.GetTexture(EmissionMap) == null) m.SetTexture(EmissionMap, m.mainTexture);
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    mats[i] = m; screenMats.Add(m); any = true;
                }
                if (any) r.sharedMaterials = mats;
            }
        }
        if (addCubeCollider && GetComponent<Collider>() == null)
        {
            var bc = gameObject.AddComponent<BoxCollider>();
            bc.center = Vector3.zero; bc.size = Vector3.one;
        }
        CollectHair(transform);
        // gust wave scaled to the hair's size (same as the baked clips) so fused neighbouring locks stay in step
        float ext = 0.5f;
        foreach (var h in hair) if (h.segment == 1) ext = Mathf.Max(ext, Mathf.Abs(h.rootPos.x), Mathf.Abs(h.rootPos.y), Mathf.Abs(h.rootPos.z));
        float ps = 0.5f / ext;
        var chainRoot = new Dictionary<int, Vector3>();
        foreach (var h in hair) if (h.segment == 1) chainRoot[h.chain] = h.rootPos;
        foreach (var h in hair)
        {
            Vector3 r = chainRoot.TryGetValue(h.chain, out var cr) ? cr : h.rootPos;   // whole lock shares its root's phase
            h.phase += ps * (-7f * r.z + 2.5f * r.x + 2f * r.y);
        }
        ScheduleBlink();
    }

    void CollectHair(Transform t)
    {
        if (t.name.StartsWith("Hair_"))
        {
            var parts = t.name.Split('_');
            int chain = 0, seg = 1;
            if (parts.Length >= 3) { int.TryParse(parts[1], out chain); int.TryParse(parts[2], out seg); }
            Vector3 dir;
            if (t.childCount > 0) dir = t.GetChild(0).position - t.position;
            else if (t.parent != null && t.parent.name.StartsWith("Hair_")) dir = t.position - t.parent.position;
            else dir = t.up;
            var rootPos = transform.InverseTransformPoint(t.position);
            hair.Add(new HairBone
            {
                t = t,
                rest = t.localRotation,
                restDirLocalToRoot = transform.InverseTransformDirection(dir.normalized),
                restRotLocalToRoot = Quaternion.Inverse(transform.rotation) * t.rotation,
                segment = Mathf.Clamp(seg, 1, 3),
                // gust wave travels from the face to the back, then down each lock
                rootPos = rootPos,
                chain = chain,
                phase = 0.12f * 2f * Mathf.PI * ((chain * 0.618034f) % 1f) + (seg - 1) * 0.8f
            });
        }
        for (int i = 0; i < t.childCount; i++) CollectHair(t.GetChild(i));
    }

    void OnDestroy() { foreach (var m in screenMats) if (m != null) Destroy(m); }

    void ScheduleBlink() { nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y); }

    /// <summary>Trigger one blink now.</summary>
    public void Blink() { blinkStart = Time.time; ScheduleBlink(); }

    /// <summary>Look direction, x: -1 right .. +1 left, y: -1 down .. +1 up.</summary>
    public void SetLook(float x, float y) { lookX = Mathf.Clamp(x, -1f, 1f); lookY = Mathf.Clamp(y, -1f, 1f); }

    void LateUpdate()
    {
        if (driveEyes) UpdateEyes();
        if (proceduralHair && hair.Count > 0) UpdateHair();
        if (driveScreen && screenMats.Count > 0)
        {
            float fl = 1f - screenFlicker * (0.5f + 0.5f * Mathf.PerlinNoise(Time.time * 7f, 0.37f))
                          - (Random.value < 0.004f ? screenFlicker * 2f : 0f);
            Color c = screenTint * (screenGlow * fl);
            foreach (var m in screenMats) m.SetColor(EmissionColor, c);
        }
    }

    void UpdateEyes()
    {
        if (autoBlink && Time.time >= nextBlink) Blink();
        float t = (Time.time - blinkStart) / Mathf.Max(0.05f, blinkDuration);
        float b = 0f;
        if (t >= 0f && t <= 1f) b = t < 0.4f ? Mathf.Sin(Mathf.PI * 0.5f * t / 0.4f) : Mathf.Cos(Mathf.PI * 0.5f * (t - 0.4f) / 0.6f);
        float closedAmount = Mathf.Clamp01(Mathf.Max(b, blink));
        for (int i = 0; i < lids.Count; i++)
            lids[i].localRotation = Quaternion.Slerp(lidOpen[i], lidClosed[i], closedAmount);
        if (smr != null && iBlink >= 0) smr.SetBlendShapeWeight(iBlink, closedAmount * 100f);
        for (int i = 0; i < scaleBlink.Count; i++)
            scaleBlink[i].localScale = Vector3.Lerp(scaleOpen[i], scaleClosed[i], closedAmount);
        // character faces +Z: its left is -X, so looking left = yaw toward -X; looking up = pitch toward +Y
        float yaw = -lookX * maxLookSideways;
        float pitch = -(lookY >= 0f ? lookY * maxLookUp : lookY * maxLookDown);
        for (int i = 0; i < eyes.Count; i++)
        {
            Quaternion inv = Quaternion.Inverse(eyeRestToRoot[i]);
            eyes[i].localRotation = eyeRest[i] * Quaternion.AngleAxis(yaw, inv * Vector3.up)
                                                * Quaternion.AngleAxis(pitch, inv * Vector3.right);
        }
    }

    void UpdateHair()
    {
        const float TAU = 2f * Mathf.PI;
        float time = Time.time * flutterSpeed;
        float tl = time / 4f;                                  // the baked loop is 4 s long
        float gust = 1f + 0.22f * Mathf.Sin(TAU * 2f * tl) + 0.08f * Mathf.Sin(TAU * 5f * tl + 1.1f);
        Vector3 wind = windDirection.sqrMagnitude > 1e-6f ? windDirection.normalized : Vector3.back;
        foreach (var h in hair)
        {
            Vector3 d = h.restDirLocalToRoot;
            Vector3 a1 = Vector3.Cross(d, wind);
            float perp = Mathf.Max(0.25f, a1.magnitude);
            if (a1.sqrMagnitude < 1e-6f) a1 = Vector3.right;
            a1.Normalize();
            Vector3 a2 = Vector3.Cross(d, a1).normalized;
            int s = h.segment;
            float sweep = (0.035f + 0.025f * s) * perp * gust;
            float flut = (0.020f + 0.016f * s) * (0.55f * Mathf.Sin(TAU * 10f * tl - h.phase)
                                                + 0.30f * Mathf.Sin(TAU * 14f * tl - 1.7f * h.phase + 0.4f)
                                                + 0.15f * Mathf.Sin(TAU * 23f * tl - 2.3f * h.phase + 1.3f));
            float side = (0.016f + 0.012f * s) * (0.6f * Mathf.Sin(TAU * 8f * tl - h.phase + 2f)
                                                + 0.4f * Mathf.Sin(TAU * 13f * tl - 1.4f * h.phase));
            // character-space axes -> the bone's own rest frame
            Quaternion inv = Quaternion.Inverse(h.restRotLocalToRoot);
            Quaternion q = Quaternion.AngleAxis((sweep + flut) * windStrength * Mathf.Rad2Deg, inv * a1)
                         * Quaternion.AngleAxis(side * windStrength * Mathf.Rad2Deg, inv * a2);
            h.t.localRotation = h.rest * q;
        }
    }
}
