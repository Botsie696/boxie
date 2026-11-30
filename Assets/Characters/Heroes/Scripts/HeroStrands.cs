using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Heroes: hair that moves - dreadlocks, braids, a ponytail, flames, hat cords. Each strand is a short Verlet chain rooted
/// on the parent block and drawn as a tapered tube (one mesh for all strands, vertex colours: root to tip, an optional bead /
/// wrap band, an optional glow), simulated in world space like the cape: air drag against each particle's own velocity (the
/// hair streams back at speed), "gravity" toward the rail the runner stands on (negative = it rises: flames), a flutter that
/// grows with speed, and a pull back to the strand's styled rest shape that is strong at the root and loose at the tip - so
/// a style keeps its volume, bounces on a landing and whips round a corner. Kept out of the block and above the rail.
/// Drawn with Heroes/HeroPart. HeroCharacter shows / hides its renderer. Purely visual.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(971)]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class HeroStrands : MonoBehaviour
{
    [System.Serializable]
    public struct Strand
    {
        [Tooltip("Where it grows from, in the block's local space.")]
        public Vector3 root;
        [Tooltip("The way it leaves the head.")]
        public Vector3 dir;
        public float length;
        [Tooltip("Bends the rest shape toward the rail (+) along its length.")]
        public float droop;
        [Tooltip("Bends the rest shape toward the back (+) along its length.")]
        public float sweep;
        public float radius, tipRadius;
        public Color rootColor, tipColor;
        [Tooltip("0..1 along the strand where a bead / wrap sits (< 0 = none).")]
        public float bandAt;
        public Color bandColor;
        [Tooltip("0..1: drawn unshaded and bright (flames, neon).")]
        public float glow;
    }

    public Strand[] strandList = new Strand[0];
    [Range(2, 10)] public int segments = 5;
    [Range(3, 8)] public int sides = 5;

    [Header("Motion")]
    [Tooltip("Pull toward the rail (units/s²). Negative = rises (flames).")]
    public float gravity = 7f;
    [Range(0f, 8f)] public float drag = 2f;
    [Range(0.9f, 1f)] public float damping = 0.975f;
    [Tooltip("Pull back to the styled shape per step at the root...")]
    [Range(0f, 1f)] public float rootShape = 0.5f;
    [Tooltip("...and at the tip.")]
    [Range(0f, 1f)] public float tipShape = 0.04f;
    [Range(0f, 4f)] public float flutter = 0.8f;
    [Range(0.5f, 12f)] public float flutterFrequency = 5f;
    public float fastSpeed = 28f;
    [Tooltip("With no runner (the shop): the speed the flutter assumes.")]
    [Range(0f, 1f)] public float idleFlutter = 0.3f;
    [Range(30f, 240f)] public float stepRate = 90f;
    [Range(0f, 0.1f)] public float margin = 0.02f;
    public float teleportDistance = 2.5f;

    Transform block;
    CubeRailRunner runner;
    Mesh mesh;
    Vector3[] pos, prev, restLocal, verts, normals;
    Vector3 lastAnchor;
    float accumulator, time, scale = 1f;
    int ringCount, perStrand;
    bool built, ready;

    void Awake() { Build(); }
    void OnEnable() { ready = false; }
    void OnDestroy() { if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); } }

    void Build()
    {
        if (built) return;
        built = true;
        block = transform.parent;
        runner = GetComponentInParent<CubeRailRunner>();
        var mr = GetComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

        ringCount = segments + 1;
        int count = strandList.Length;
        pos = new Vector3[count * ringCount];
        prev = new Vector3[count * ringCount];
        restLocal = new Vector3[count * ringCount];
        perStrand = ringCount * sides + 1;   // rings + the tip point
        verts = new Vector3[count * perStrand];
        normals = new Vector3[count * perStrand];
        var colors = new Color[count * perStrand];
        var tris = new int[count * (segments * sides * 6 + sides * 3)];
        int t = 0;
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        for (int s = 0; s < count; s++)
        {
            Strand st = strandList[s];
            Vector3 d = st.dir.sqrMagnitude > 1e-6f ? st.dir.normalized : Vector3.up;
            int band = st.bandAt >= 0f ? Mathf.Clamp(Mathf.RoundToInt(st.bandAt * segments), 1, segments) : -1;
            for (int i = 0; i < ringCount; i++)
            {
                float v = i / (float)segments;
                restLocal[s * ringCount + i] = st.root + d * (st.length * v) + new Vector3(0f, -st.droop, -st.sweep) * (st.length * v * v);
                Color c = i == band ? st.bandColor : Color.Lerp(st.rootColor, st.tipColor, v);
                if (linear) c = c.linear;
                c.a = i == band ? 0f : st.glow;
                for (int k = 0; k < sides; k++) colors[s * perStrand + i * sides + k] = c;
            }
            Color tip = linear ? st.tipColor.linear : st.tipColor;
            tip.a = st.glow;
            colors[s * perStrand + ringCount * sides] = tip;
            int b = s * perStrand;
            for (int i = 0; i < segments; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a0 = b + i * sides + k, a1 = b + i * sides + (k + 1) % sides;
                    int c0 = a0 + sides, c1 = a1 + sides;
                    tris[t++] = a0; tris[t++] = c0; tris[t++] = a1;
                    tris[t++] = a1; tris[t++] = c0; tris[t++] = c1;
                }
            int last = b + segments * sides, apex = b + ringCount * sides;
            for (int k = 0; k < sides; k++) { tris[t++] = last + k; tris[t++] = apex; tris[t++] = last + (k + 1) % sides; }
        }
        mesh = new Mesh { name = "HeroStrands", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.colors = colors;
        mesh.triangles = tris;
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    void ResetStrands()
    {
        scale = Mathf.Max(0.0001f, block.lossyScale.x);
        for (int i = 0; i < pos.Length; i++) pos[i] = prev[i] = block.TransformPoint(restLocal[i]);
        lastAnchor = block.position;
        accumulator = 0f;
        ready = true;
    }

    public void Snap() { ready = false; }

    public void PoseStill()
    {
        Build();
        if (block == null) return;
        ResetStrands();
        WriteMesh();
    }

    void LateUpdate()
    {
        if (block == null || strandList.Length == 0) return;
        float jump = teleportDistance * Mathf.Max(1f, scale);
        if (!ready || (block.position - lastAnchor).sqrMagnitude > jump * jump) ResetStrands();
        lastAnchor = block.position;

        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        if (dt > 0f)
        {
            float h = 1f / stepRate;
            accumulator += dt;
            int steps = Mathf.Min(6, Mathf.FloorToInt(accumulator / h));
            accumulator -= steps * h;
            if (accumulator > h) accumulator = 0f;
            for (int s = 0; s < steps; s++) Step(h);
        }
        // Roots ride the block every frame.
        for (int s = 0; s < strandList.Length; s++) pos[s * ringCount] = prev[s * ringCount] = block.TransformPoint(restLocal[s * ringCount]);
        WriteMesh();
    }

    void Step(float h)
    {
        time += h;
        Transform root = runner != null ? runner.transform : block;
        Vector3 up = root.up;
        float speed01 = runner != null ? Mathf.Clamp01(runner.forwardSpeed / Mathf.Max(1f, fastSpeed)) : idleFlutter;
        Vector3 across = block.right, fwd = block.forward;
        float g = gravity * scale;
        Vector3 railPoint = root.position - up * (0.5f * Mathf.Max(0.01f, root.lossyScale.y) - 0.03f * scale);

        for (int s = 0; s < strandList.Length; s++)
        {
            Strand st = strandList[s];
            int b = s * ringCount;
            float segLen = st.length / segments * scale;
            pos[b] = prev[b] = block.TransformPoint(restLocal[b]);
            for (int i = 1; i < ringCount; i++)
            {
                int p = b + i;
                float v = i / (float)segments;
                Vector3 vel = (pos[p] - prev[p]) / h;
                Vector3 acc = -up * g - vel * drag;
                float wave = Mathf.Sin(time * flutterFrequency * 6.283f - i * 1.1f + s * 1.9f);
                float wave2 = Mathf.Sin(time * flutterFrequency * 4.1f + i * 0.7f + s * 0.6f);
                acc += (across * wave + up * (0.6f * wave2) + fwd * (0.3f * wave)) * (flutter * speed01 * v * 9f * scale);
                Vector3 q = pos[p];
                pos[p] = q + (q - prev[p]) * damping + acc * (h * h);
                prev[p] = q;
            }
            for (int it = 0; it < 2; it++)
                for (int i = 1; i < ringCount; i++)
                {
                    int p = b + i;
                    // back toward the style, then the strand keeps its length
                    float v = i / (float)segments;
                    pos[p] = Vector3.Lerp(pos[p], block.TransformPoint(restLocal[p]), Mathf.Lerp(rootShape, tipShape, v) * 0.5f);
                    Vector3 d = pos[p] - pos[p - 1];
                    float len = d.magnitude;
                    if (len > 1e-6f) pos[p] = pos[p - 1] + d * (segLen / len);
                }
            // Out of the block, above the rail.
            float half = 0.5f + margin + st.radius * 0.5f;
            for (int i = 1; i < ringCount; i++)
            {
                int p = b + i;
                Vector3 lp = block.InverseTransformPoint(pos[p]);
                if (Mathf.Abs(lp.x) < half && Mathf.Abs(lp.y) < half && Mathf.Abs(lp.z) < half)
                {
                    float dx = half - Mathf.Abs(lp.x), dy = half - Mathf.Abs(lp.y), dz = half - Mathf.Abs(lp.z);
                    if (dy <= dx && dy <= dz) lp.y = Mathf.Sign(lp.y) * half;
                    else if (dx <= dz) lp.x = Mathf.Sign(lp.x) * half;
                    else lp.z = Mathf.Sign(lp.z) * half;
                    pos[p] = block.TransformPoint(lp);
                }
                float above = Vector3.Dot(pos[p] - railPoint, up);
                if (above < 0f) pos[p] -= up * above;
            }
        }
    }

    void WriteMesh()
    {
        Transform me = transform;
        Vector3 refA = block.right, refB = block.forward;
        for (int s = 0; s < strandList.Length; s++)
        {
            Strand st = strandList[s];
            int b = s * ringCount, vb = s * perStrand;
            int band = st.bandAt >= 0f ? Mathf.Clamp(Mathf.RoundToInt(st.bandAt * segments), 1, segments) : -1;
            Vector3 tangent = Vector3.up;
            for (int i = 0; i < ringCount; i++)
            {
                Vector3 a = pos[b + Mathf.Max(0, i - 1)], c = pos[b + Mathf.Min(ringCount - 1, i + 1)];
                Vector3 tg = c - a;
                if (tg.sqrMagnitude > 1e-10f) tangent = tg.normalized;
                Vector3 n1 = Vector3.Cross(tangent, refA);
                if (n1.sqrMagnitude < 0.05f) n1 = Vector3.Cross(tangent, refB);
                n1.Normalize();
                Vector3 n2 = Vector3.Cross(tangent, n1);
                float v = i / (float)segments;
                float r = Mathf.Lerp(st.radius, st.tipRadius, v) * scale * (i == band ? 1.25f : 1f);
                for (int k = 0; k < sides; k++)
                {
                    float ang = k * (6.2831853f / sides);
                    Vector3 n = n1 * Mathf.Cos(ang) + n2 * Mathf.Sin(ang);
                    verts[vb + i * sides + k] = me.InverseTransformPoint(pos[b + i] + n * r);
                    normals[vb + i * sides + k] = me.InverseTransformDirection(n);
                }
            }
            Vector3 end = pos[b + ringCount - 1] + tangent * (Mathf.Max(st.tipRadius, 0.01f) * scale * 1.2f);
            verts[vb + ringCount * sides] = me.InverseTransformPoint(end);
            normals[vb + ringCount * sides] = me.InverseTransformDirection(tangent);
        }
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.RecalculateBounds();
    }
}
