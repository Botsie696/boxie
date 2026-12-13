using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Toy Kingdom's side quest (the curve scene CurveBricks, "BRICK SKIES"): the level's OWN assets behind the curve track -
/// its backdrop painting (M_Tk_Backdrop: brick hill rows with houses and trees, castle, golden gate bridge, candy brick
/// clouds) on a quad in front of the curve sky, and its floating bricks + bright brick stacks (TkBrickKit meshes, the
/// M_Tk_Prop material) drifting slowly far behind the track in the camera's view plane with parallax.
/// In the level, NeonLevelsController / ToyKingdomController feed those shaders their globals; here this does:
/// _NlLook = Toy Kingdom on both sides of the wipe, _NlBackdrop = pan from the camera's turn + travel and the time,
/// _NlRun / _NlEye = the runner, _TkLight / _TkWorld. _NlLook is cleared again when the scene goes.
/// Mobile: 3 brick sizes x 9 colours + 4 stacks built once (small meshes, destroyed with the scene), one material copy.
/// The curve scene builder adds this by type name (the curve assemblies cannot see the game's).
/// </summary>
[DisallowMultipleComponent]
public class TkQuestWorld : MonoBehaviour
{
    public Camera cam;
    public Transform runner;
    public Material backdropMaterial, propMaterial;
    [Tooltip("The painting's distance in front of the camera (the curve sky sits at 0.95 x far, the floaters closer).")]
    public float backdropDepth = 180f;
    public int bricks = 20, stacks = 4;
    public Vector2 depth = new Vector2(118f, 170f);
    public Vector2 scale = new Vector2(0.8f, 1.5f);
    public Vector2 parallax = new Vector2(0.12f, 0.42f);
    public float drift = 0.35f, spin = 10f;
    public float yawParallax = 0.003f, travelParallax = 0.004f;
    [Range(0f, 1f)] public float progress = 0.5f;

    static readonly string[] Colours = { "E3242B", "FFCB1F", "2E74E6", "35B24C", "FF8A22", "2FB8EA", "F27DB6", "8A5CE6", "A6D62C" };
    static readonly int LookId = Shader.PropertyToID("_NlLook"), RunId = Shader.PropertyToID("_NlRun"), BackdropId = Shader.PropertyToID("_NlBackdrop"),
        EyeId = Shader.PropertyToID("_NlEye"), LightId = Shader.PropertyToID("_TkLight"), WorldId = Shader.PropertyToID("_TkWorld");

    struct Floater { public Transform t; public float parallax, size, phase; public Vector2 drift; public Vector3 axis; public float spin; }

    readonly List<Floater> floats = new List<Floater>();
    readonly List<Mesh> meshes = new List<Mesh>();
    Material propInst;
    Transform backdrop;
    Mesh quad;
    Vector3 lastRig;
    bool hasLast;
    Vector2 field = new Vector2(50f, 72f);

    void Start()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        BuildBackdrop();
        if (propMaterial != null) BuildFloaters();
        SetGlobals();
    }

    void OnDestroy()
    {
        Shader.SetGlobalVector(LookId, Vector4.zero);
        foreach (Mesh m in meshes) if (m != null) Destroy(m);
        if (quad != null) Destroy(quad);
        if (propInst != null) Destroy(propInst);
    }

    void BuildBackdrop()
    {
        if (backdropMaterial == null) return;
        var go = new GameObject("ToyKingdomBackdrop");
        go.transform.SetParent(cam.transform, false);
        quad = new Mesh { name = "TkQuestQuad" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quad.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = backdropMaterial;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        backdrop = go.transform;
        FitBackdrop();
    }

    void FitBackdrop()
    {
        if (backdrop == null) return;
        float h = cam.orthographic ? cam.orthographicSize * 2f : 2f * backdropDepth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        backdrop.localPosition = new Vector3(0f, 0f, Mathf.Min(backdropDepth, cam.farClipPlane * 0.93f));
        backdrop.localRotation = Quaternion.identity;
        backdrop.localScale = new Vector3(h * cam.aspect * 1.04f, h * 1.04f, 1f);
    }

    // the level's floating bricks (2x4, 2x2, 1x2 with real studs) and stacks of bright bricks, as ToyKingdomController makes them
    void BuildFloaters()
    {
        propInst = new Material(propMaterial) { name = propMaterial.name + " (quest)" };
        propInst.SetFloat("_FarStart", 120f);
        propInst.SetFloat("_FarEnd", 280f);
        propInst.SetFloat("_FarMax", 0.3f);
        propInst.SetFloat("_FadeMax", 0.1f);
        var brickMeshes = new List<Mesh>();
        Vector2[] sizes = { new Vector2(2f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f) };
        foreach (string hex in Colours)
            foreach (Vector2 s in sizes)
            {
                var kit = new TkBrickKit();
                Color col = TkBrickKit.L(hex);
                kit.Box(new Vector3(-s.x * 0.5f, -0.3f, -s.y * 0.5f), new Vector3(s.x * 0.5f, 0.3f, s.y * 0.5f), col, TkBrickKit.KPlain, col, TkBrickKit.KPlain, true);
                kit.Studs(-s.x * 0.5f, s.x * 0.5f, -s.y * 0.5f, s.y * 0.5f, 0.3f, col, default, TkBrickKit.Pitch, 8);
                Mesh m = kit.Build("TkQuestBrick_" + hex + "_" + s.x + "x" + s.y);
                meshes.Add(m);
                brickMeshes.Add(m);
            }
        var stackMeshes = new List<Mesh>();
        var srng = new System.Random(5);
        for (int k = 0; k < 4; k++)
        {
            var kit = new TkBrickKit();
            int n = 3 + (k % 2);
            var foot = new Rect[n];
            var cols = new Color[n];
            int last = -1;
            for (int b = 0; b < n; b++)
            {
                bool turned = (b + k) % 2 == 1;
                float w = turned ? 1f : 2f, d = turned ? 2f : 1f;
                if (b == n - 1 && k >= 2) { w = 1f; d = 1f; }
                float nx = b == 0 ? 0f : (float)(srng.NextDouble() - 0.5) * 0.9f;
                float nz = b == 0 ? 0f : (float)(srng.NextDouble() - 0.5) * 0.9f;
                foot[b] = new Rect(nx - w * 0.5f, nz - d * 0.5f, w, d);
                int ci;
                do ci = srng.Next(Colours.Length); while (ci == last);
                last = ci;
                cols[b] = TkBrickKit.L(Colours[ci]);
            }
            float h0 = n * TkBrickKit.BrickH * 0.5f;
            for (int b = 0; b < n; b++)
            {
                Rect r = foot[b];
                float y0 = b * TkBrickKit.BrickH - h0, y1 = y0 + TkBrickKit.BrickH;
                kit.Box(new Vector3(r.xMin, y0, r.yMin), new Vector3(r.xMax, y1, r.yMax), cols[b], TkBrickKit.KPlain, cols[b], TkBrickKit.KPlain, b == 0);
                kit.Studs(r.xMin, r.xMax, r.yMin, r.yMax, y1, cols[b], b < n - 1 ? foot[b + 1] : default, TkBrickKit.Pitch, 16);
            }
            Mesh m = kit.Build("TkQuestStack" + k);
            meshes.Add(m);
            stackMeshes.Add(m);
        }

        var rng = new System.Random(17);
        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
        UpdateField();
        int total = bricks + stacks;
        for (int i = 0; i < total; i++)
        {
            bool stack = i >= bricks;
            Mesh m = stack ? stackMeshes[i % stackMeshes.Count] : brickMeshes[rng.Next(brickMeshes.Count)];
            var go = new GameObject(stack ? "BrickStack" : "Brick");
            go.transform.SetParent(cam.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = propInst;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            float s = stack ? R(scale.y * 0.85f, scale.y * 1.1f) : R(scale.x, scale.y);
            float z = stack ? R(depth.x + 8f, depth.y - 10f) : R(depth.x, depth.y);
            // nearer = bigger parallax (depth reads), spread out from the ones already placed
            float near01 = 1f - Mathf.InverseLerp(depth.x, depth.y, z);
            Vector2 best = Vector2.zero;
            float bestGap = -1e9f;
            for (int tries = 0; tries < 12; tries++)
            {
                var c = new Vector2(R(-0.5f, 0.5f) * field.x, R(-0.5f, 0.5f) * field.y);
                float gap = 1e9f;
                foreach (Floater o in floats) gap = Mathf.Min(gap, Vector2.Distance(c, o.t.localPosition) - (s + o.size) * 1.3f);
                if (gap > bestGap) { bestGap = gap; best = c; }
                if (gap > 0f) break;
            }
            go.transform.localPosition = new Vector3(best.x, best.y, z);
            go.transform.localRotation = Quaternion.Euler(R(-35f, 35f), R(0f, 360f), R(-35f, 35f));
            go.transform.localScale = Vector3.one * s;
            floats.Add(new Floater
            {
                t = go.transform, size = s, phase = R(0f, 10f),
                parallax = Mathf.Lerp(parallax.x, parallax.y, near01),
                drift = new Vector2(R(-1f, 1f), R(-0.4f, 0.6f)) * drift,
                axis = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)).normalized,
                spin = R(spin * 0.4f, spin) * (rng.Next(2) == 0 ? -1f : 1f) * (stack ? 0.5f : 1f),
            });
        }
    }

    void UpdateField()
    {
        float h = cam.orthographicSize * 2f, w = h * Mathf.Max(cam.aspect, 0.4f);
        field = new Vector2(Mathf.Max(field.x, w + scale.y * 5f), Mathf.Max(field.y, h + scale.y * 5f));
    }

    void SetGlobals()
    {
        const float tk = 21f;   // ToyKingdomController.Design
        Shader.SetGlobalVector(LookId, new Vector4(tk, tk, tk, 0f));
        Transform ct = cam.transform;
        Vector3 l = -ct.right * 0.7f + Vector3.up * 0.85f - ct.forward * 0.4f;
        Shader.SetGlobalVector(LightId, l.normalized);
        Shader.SetGlobalVector(WorldId, new Vector4(progress, 0f, 0f, 0f));
        float t = Mathf.Repeat(Time.time, 1800f);
        Vector3 cp = ct.position;
        Vector3 right = ct.right; right.y = 0f;
        right = right.sqrMagnitude > 1e-6f ? right.normalized : Vector3.right;
        float tx = Mathf.Repeat(Vector3.Dot(cp, right) * travelParallax, 1000f);
        float ty = Mathf.Repeat(cp.y * travelParallax, 1000f);
        Shader.SetGlobalVector(BackdropId, new Vector4(-ct.eulerAngles.y * yawParallax, t, tx, ty));
        if (runner != null)
        {
            Vector3 rp = runner.position;
            Shader.SetGlobalVector(RunId, new Vector4(rp.x, rp.y, rp.z, 0f));
            Vector3 vp = cam.WorldToViewportPoint(rp);
            Shader.SetGlobalVector(EyeId, new Vector4(vp.x, vp.y, 0f, 0f));
        }
    }

    void LateUpdate()
    {
        if (cam == null) return;
        FitBackdrop();
        SetGlobals();
        if (floats.Count == 0) return;
        UpdateField();
        Transform rig = cam.transform.parent != null ? cam.transform.parent : cam.transform;
        Vector3 rigPos = rig.position;
        Vector3 d = hasLast ? cam.transform.InverseTransformVector(rigPos - lastRig) : Vector3.zero;
        lastRig = rigPos;
        hasLast = true;
        float dt = Time.deltaTime, time = Time.time;
        Vector2 half = field * 0.5f;
        for (int i = 0; i < floats.Count; i++)
        {
            Floater f = floats[i];
            Vector3 p = f.t.localPosition;
            p.x += -d.x * f.parallax + f.drift.x * dt;
            p.y += -d.y * f.parallax + f.drift.y * dt + Mathf.Cos(time * 0.6f + f.phase) * 0.25f * dt;
            if (p.x > half.x) p.x -= field.x; else if (p.x < -half.x) p.x += field.x;
            if (p.y > half.y) p.y -= field.y; else if (p.y < -half.y) p.y += field.y;
            f.t.localPosition = p;
            f.t.localRotation = Quaternion.AngleAxis(f.spin * dt, f.axis) * f.t.localRotation;
        }
    }
}
