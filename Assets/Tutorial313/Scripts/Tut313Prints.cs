using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Scene 3.13 tutorial: marks lying flat on the track faces - the safe-path dots, the buddy's footprints and its
/// soft contact shadow. Drawn each frame they are wanted with Graphics.DrawMesh on one shared quad (no GameObjects).
/// A dot on a face turned away from the camera is drawn a second time through the beam (x-ray), fainter.
/// Footprints fade over `life` seconds of game time (they stay put while the tutorial freezes the world).
/// </summary>
public class Tut313Prints
{
    struct Print { public Vector3 pos, normal, fwd; public float t0; public bool on; }

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    static readonly int ModeId = Shader.PropertyToID("_Mode");
    static readonly int GlowId = Shader.PropertyToID("_Glow");
    static readonly int ZTestId = Shader.PropertyToID("_ZTest");

    readonly Print[] ring = new Print[40];
    int head;
    readonly Mesh quad;
    readonly Material mat, xray;
    readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
    public float life = 2.6f;
    public float size = 0.22f;
    public Color color = Color.white;
    public bool Valid => mat != null && quad != null;

    public Tut313Prints()
    {
        Shader s = Shader.Find("Tut313/Print");
        if (s == null || !s.isSupported) return;
        mat = new Material(s) { name = "Tut313Print", hideFlags = HideFlags.DontSave };
        mat.SetFloat(ZTestId, (float)CompareFunction.LessEqual);
        xray = new Material(s) { name = "Tut313PrintXray", hideFlags = HideFlags.DontSave };
        xray.SetFloat(ZTestId, (float)CompareFunction.Greater);
        xray.renderQueue = mat.renderQueue + 1;
        quad = new Mesh { name = "Tut313PrintQuad", hideFlags = HideFlags.DontSave };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        quad.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.2f));
    }

    public void Dispose()
    {
        if (mat != null) Object.Destroy(mat);
        if (xray != null) Object.Destroy(xray);
        if (quad != null) Object.Destroy(quad);
    }

    public void Add(Vector3 pos, Vector3 normal, Vector3 fwd, float now)
    {
        ring[head] = new Print { pos = pos, normal = normal.normalized, fwd = fwd.normalized, t0 = now, on = true };
        head = (head + 1) % ring.Length;
    }

    public void Clear()
    {
        for (int i = 0; i < ring.Length; i++) ring[i].on = false;
    }

    public void Draw(float now, float lift)
    {
        if (!Valid) return;
        for (int i = 0; i < ring.Length; i++)
        {
            if (!ring[i].on) continue;
            float age = now - ring[i].t0;
            if (age < 0f || age > life) { if (age > life) ring[i].on = false; continue; }
            float a = Mathf.Clamp01(age / 0.08f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(life * 0.45f, life, age))) * 0.9f;
            Quad(mat, ring[i].pos + ring[i].normal * lift, ring[i].normal, ring[i].fwd, size * Mathf.Lerp(0.85f, 1f, Mathf.Clamp01(age / 0.15f)), a, 0f, color, 0f);
        }
    }

    /// <summary>One safe-path dot; `xrayAlpha` > 0 also draws it through whatever hides it.</summary>
    public void Dot(Vector3 pos, Vector3 normal, Vector3 fwd, float diameter, float alpha, Color c, float glow, float xrayAlpha)
    {
        if (!Valid || alpha <= 0.002f) return;
        Quad(mat, pos, normal, fwd, diameter, alpha, 2f, c, glow);
        if (xrayAlpha > 0.002f) Quad(xray, pos, normal, fwd, diameter, alpha * xrayAlpha, 2f, c, glow);
    }

    /// <summary>The soft shadow under the buddy for this frame.</summary>
    public void Shadow(Vector3 pos, Vector3 normal, Vector3 fwd, float diameter, float alpha)
    {
        if (!Valid || alpha <= 0.002f) return;
        Quad(mat, pos, normal, fwd, diameter, alpha, 1f, new Color(0.05f, 0.04f, 0.1f, 1f), 0f);
    }

    void Quad(Material m, Vector3 pos, Vector3 normal, Vector3 fwd, float s, float alpha, float mode, Color c, float glow)
    {
        Vector3 right = Vector3.Cross(normal, fwd);
        if (right.sqrMagnitude < 0.0001f) return;
        right.Normalize();
        Vector3 up = Vector3.Cross(right, normal).normalized;
        var mx = Matrix4x4.identity;
        mx.SetColumn(0, right * s);
        mx.SetColumn(1, up * s);
        mx.SetColumn(2, normal);
        mx.SetColumn(3, new Vector4(pos.x, pos.y, pos.z, 1f));
        mpb.Clear();
        mpb.SetColor(ColorId, c);
        mpb.SetFloat(AlphaId, alpha);
        mpb.SetFloat(ModeId, mode);
        mpb.SetFloat(GlowId, glow);
        Graphics.DrawMesh(quad, mx, m, 0, null, 0, mpb, ShadowCastingMode.Off, false);
    }
}
