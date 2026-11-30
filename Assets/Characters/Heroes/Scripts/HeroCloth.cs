using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Heroes: a hero's cloth - the totem's cape (RunnerCape: the same Verlet sheet, the same forces and defaults, so it flies
/// the way the totem's does) made reusable: it can hang off-centre (two thin ribbons, a scarf tail), be as narrow as two
/// columns, taper, and works at any scale and with no runner (the shop). Pinned along a line on its parent block, simulated in
/// world space: air drag against the particles' own velocity (streams out behind at speed), "gravity" toward the rail the
/// runner stands on, a flutter that grows with speed, kept out of the block and above the rail, snapped back on a teleport.
/// Drawn two-sided with Heroes/HeroCape. HeroCharacter shows / hides its renderer. Purely visual.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(970)]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class HeroCloth : MonoBehaviour
{
    [Header("Shape (block units)")]
    [Range(2, 9)] public int columns = 5;
    [Range(3, 12)] public int rows = 6;
    [Range(0.05f, 1.4f)] public float width = 0.74f;
    [Range(0.2f, 2.2f)] public float length = 0.8f;
    [Tooltip("The hem is this much wider (or narrower) than the pinned edge.")]
    [Range(0.3f, 1.8f)] public float flare = 1.18f;
    [Tooltip("Middle of the pinned edge in the block's local space: x = off-centre, y = head height, z = behind the back face.")]
    public Vector3 shoulder = new Vector3(0f, 0.44f, -0.53f);
    [Tooltip("How the rest shape falls from the pinned edge: x = down, y = back (the totem: 0.55, 0.84).")]
    public Vector2 restFall = new Vector2(0.55f, 0.84f);

    [Header("Motion")]
    public float gravity = 9f;
    [Range(0f, 8f)] public float drag = 2.4f;
    [Range(0.9f, 1f)] public float damping = 0.985f;
    [Range(0f, 4f)] public float flutter = 1.4f;
    [Range(0.5f, 12f)] public float flutterFrequency = 6f;
    public float fastSpeed = 28f;
    [Tooltip("With no runner (the shop): the speed the flutter assumes.")]
    [Range(0f, 1f)] public float idleFlutter = 0.25f;
    [Range(1, 12)] public int iterations = 6;
    [Range(30f, 240f)] public float stepRate = 120f;
    [Range(0f, 1f)] public float shear = 0.8f;
    [Range(0f, 1f)] public float bend = 0.25f;

    [Header("Collision")]
    [Range(0f, 0.1f)] public float margin = 0.035f;
    [Range(0f, 0.1f)] public float railMargin = 0.03f;
    public float teleportDistance = 2.5f;

    struct Link { public int a, b; public float rest, stiff; }

    Transform block;
    CubeRailRunner runner;
    Mesh mesh;
    Vector3[] pos, prev, verts;
    Vector3[] anchorNow, anchorLast;
    Link[] links;
    float accumulator, time, scale = 1f;
    bool built, ready;

    void Awake() { Build(); }
    void OnEnable() { ready = false; }
    void OnDestroy() { if (mesh != null) { if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh); } }

    int Index(int c, int r) => r * columns + c;

    Vector3 ShoulderLocal(int c)
    {
        float u = columns > 1 ? c / (float)(columns - 1) - 0.5f : 0f;
        return new Vector3(shoulder.x + u * width, shoulder.y, shoulder.z);
    }

    Vector3 RestLocal(int c, int r)
    {
        float v = rows > 1 ? r / (float)(rows - 1) : 0f;
        Vector3 s = ShoulderLocal(c);
        s.x = shoulder.x + (s.x - shoulder.x) * Mathf.Lerp(1f, flare, v);
        float l = v * length;
        return s + new Vector3(0f, -l * restFall.x, -l * restFall.y);
    }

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

        int n = columns * rows;
        pos = new Vector3[n];
        prev = new Vector3[n];
        verts = new Vector3[n];
        anchorNow = new Vector3[columns];
        anchorLast = new Vector3[columns];

        var uv = new Vector2[n];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                uv[Index(c, r)] = new Vector2(columns > 1 ? c / (float)(columns - 1) : 0f, rows > 1 ? r / (float)(rows - 1) : 0f);
        var tris = new int[(columns - 1) * (rows - 1) * 6];
        int t = 0;
        for (int r = 0; r < rows - 1; r++)
            for (int c = 0; c < columns - 1; c++)
            {
                int a = Index(c, r), b = Index(c + 1, r), d = Index(c, r + 1), e = Index(c + 1, r + 1);
                tris[t++] = a; tris[t++] = b; tris[t++] = d;
                tris[t++] = b; tris[t++] = e; tris[t++] = d;
            }
        mesh = new Mesh { name = "HeroCloth", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.triangles = tris;
        GetComponent<MeshFilter>().sharedMesh = mesh;

        // Rest lengths come from the rest shape in block space, flared toward the hem.
        Vector3[] rest = new Vector3[n];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
                rest[Index(c, r)] = RestLocal(c, r);
        var list = new System.Collections.Generic.List<Link>();
        void Add(int a, int b, float k) { list.Add(new Link { a = a, b = b, rest = Vector3.Distance(rest[a], rest[b]), stiff = k }); }
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                if (r + 1 < rows) Add(Index(c, r), Index(c, r + 1), 1f);
                if (c + 1 < columns) Add(Index(c, r), Index(c + 1, r), shear);
                if (r + 1 < rows && c + 1 < columns)
                {
                    Add(Index(c, r), Index(c + 1, r + 1), shear * 0.7f);
                    Add(Index(c + 1, r), Index(c, r + 1), shear * 0.7f);
                }
                if (r + 2 < rows) Add(Index(c, r), Index(c, r + 2), bend);
                if (c + 2 < columns) Add(Index(c, r), Index(c + 2, r), bend * 0.6f);
            }
        links = list.ToArray();
    }

    void ResetCloth()
    {
        scale = Mathf.Max(0.0001f, block.lossyScale.x);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                Vector3 w = block.TransformPoint(RestLocal(c, r));
                pos[Index(c, r)] = prev[Index(c, r)] = w;
            }
        for (int c = 0; c < columns; c++) anchorLast[c] = anchorNow[c] = block.TransformPoint(ShoulderLocal(c));
        accumulator = 0f;
        ready = true;
    }

    /// <summary>Back to the rest shape on the next frame (a teleport, being shown again).</summary>
    public void Snap() { ready = false; }

    /// <summary>The rest shape, written to the mesh now (shop icons, edit-mode previews).</summary>
    public void PoseStill()
    {
        Build();
        if (block == null) return;
        ResetCloth();
        WriteMesh();
    }

    void WriteMesh()
    {
        Transform me = transform;
        for (int i = 0; i < pos.Length; i++) verts[i] = me.InverseTransformPoint(pos[i]);
        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    void LateUpdate()
    {
        if (block == null) return;
        for (int c = 0; c < columns; c++) anchorNow[c] = block.TransformPoint(ShoulderLocal(c));
        float jump = teleportDistance * Mathf.Max(1f, scale);
        if (!ready || (anchorNow[columns / 2] - anchorLast[columns / 2]).sqrMagnitude > jump * jump)
            ResetCloth();

        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        if (dt > 0f)
        {
            float h = 1f / stepRate;
            accumulator += dt;
            int steps = Mathf.Min(8, Mathf.FloorToInt(accumulator / h));
            accumulator -= steps * h;
            if (accumulator > h) accumulator = 0f;
            for (int s = 0; s < steps; s++) Step(h, (s + 1f) / steps);
            for (int c = 0; c < columns; c++) anchorLast[c] = anchorNow[c];
        }
        // The block moves every frame even when no sub-step ran: keep the cloth behind it and above the rail now.
        for (int c = 0; c < columns; c++) pos[c] = prev[c] = anchorNow[c];
        Collide(runner != null ? runner.transform : block);
        WriteMesh();
    }

    void Step(float h, float f)
    {
        time += h;
        Transform root = runner != null ? runner.transform : block;
        Vector3 down = -root.up;
        float speed01 = runner != null ? Mathf.Clamp01(runner.forwardSpeed / Mathf.Max(1f, fastSpeed)) : idleFlutter;
        Vector3 across = block.right;
        float g = gravity * scale;

        for (int r = 1; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                int i = Index(c, r);
                Vector3 vel = (pos[i] - prev[i]) / h;
                float v = r / (float)(rows - 1);
                Vector3 acc = down * g - vel * drag;
                float wave = Mathf.Sin(time * flutterFrequency * 6.283f - r * 1.3f + c * 0.7f);
                acc += (root.up * 0.7f + across * 0.3f) * (wave * flutter * speed01 * v * 9f * scale);
                Vector3 p = pos[i];
                pos[i] = p + (p - prev[i]) * damping + acc * (h * h);
                prev[i] = p;
            }
        for (int c = 0; c < columns; c++)
        {
            Vector3 a = Vector3.Lerp(anchorLast[c], anchorNow[c], f);
            pos[Index(c, 0)] = prev[Index(c, 0)] = a;
        }

        for (int it = 0; it < iterations; it++)
        {
            for (int k = 0; k < links.Length; k++)
            {
                Link l = links[k];
                Vector3 d = pos[l.b] - pos[l.a];
                float len = d.magnitude;
                if (len < 1e-6f) continue;
                Vector3 corr = d * ((len - l.rest * scale) / len * l.stiff);
                bool pinA = l.a < columns, pinB = l.b < columns;
                if (pinA && pinB) continue;
                if (pinA) pos[l.b] -= corr;
                else if (pinB) pos[l.a] += corr;
                else { pos[l.a] += corr * 0.5f; pos[l.b] -= corr * 0.5f; }
            }
            Collide(root);
        }
    }

    // Outside the block's box, above the rail face.
    void Collide(Transform root)
    {
        float half = 0.5f + margin;
        Vector3 railPoint = root.position - root.up * (0.5f * Mathf.Max(0.01f, root.lossyScale.y) - railMargin * scale);
        Vector3 up = root.up;
        for (int i = columns; i < pos.Length; i++)
        {
            Vector3 lp = block.InverseTransformPoint(pos[i]);
            // Cloth hangs behind the pinned edge: never over the head onto the top face or round the front (the eye).
            if (lp.z > shoulder.z + 0.02f) { lp.z = shoulder.z + 0.02f; pos[i] = block.TransformPoint(lp); }
            if (Mathf.Abs(lp.x) < half && Mathf.Abs(lp.y) < half && Mathf.Abs(lp.z) < half)
            {
                float dx = half - Mathf.Abs(lp.x), dy = half - Mathf.Abs(lp.y), dz = half - Mathf.Abs(lp.z);
                if (dz <= dx && dz <= dy && lp.z < 0f) lp.z = -half;
                else if (dy <= dx) lp.y = Mathf.Sign(lp.y) * half;
                else lp.x = Mathf.Sign(lp.x) * half;
                pos[i] = block.TransformPoint(lp);
            }
            float above = Vector3.Dot(pos[i] - railPoint, up);
            if (above < 0f) pos[i] -= up * above;
        }
    }
}
