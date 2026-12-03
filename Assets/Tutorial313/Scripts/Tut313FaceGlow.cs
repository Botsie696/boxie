using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Scene 3.13 tutorial: the "be on THIS side" highlight (Tut313/FaceGlow), drawn each frame it is wanted with
/// Graphics.DrawMesh on one shared quad (no GameObjects):
///   Fill    a see-through wash (sky blue in 3.13) over the whole safe face of a beam, with a bright rim - the same idea as
///           Mirror's Edge's red "runner vision": one colour that only ever means "this is the way".
///   Stroke  one arm of a bright L that runs along the safe face into the inner corner and on round onto the next
///           beam, a light pulse travelling round it.
/// A face turned away from the camera is drawn a second time through the beam (x-ray), fainter.
/// </summary>
public class Tut313FaceGlow
{
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    static readonly int ModeId = Shader.PropertyToID("_Mode");
    static readonly int SizeId = Shader.PropertyToID("_Size");
    static readonly int RimId = Shader.PropertyToID("_Rim");
    static readonly int FillId = Shader.PropertyToID("_Fill");
    static readonly int FlashId = Shader.PropertyToID("_Flash");
    static readonly int TId = Shader.PropertyToID("_T");
    static readonly int V0Id = Shader.PropertyToID("_V0");
    static readonly int V1Id = Shader.PropertyToID("_V1");
    static readonly int FadeId = Shader.PropertyToID("_Fade");
    static readonly int ZTestId = Shader.PropertyToID("_ZTest");

    readonly Mesh quad;
    readonly Material mat, xray;
    readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
    public bool Valid => mat != null && quad != null;

    public Tut313FaceGlow()
    {
        Shader s = Shader.Find("Tut313/FaceGlow");
        if (s == null || !s.isSupported) { Debug.LogWarning("[Tut313] FaceGlow shader missing"); return; }
        mat = new Material(s) { name = "Tut313FaceGlow", hideFlags = HideFlags.DontSave };
        mat.SetFloat(ZTestId, (float)CompareFunction.LessEqual);
        xray = new Material(s) { name = "Tut313FaceGlowXray", hideFlags = HideFlags.DontSave };
        xray.SetFloat(ZTestId, (float)CompareFunction.Greater);
        xray.renderQueue = mat.renderQueue + 1;
        // Unit quad: x across (-0.5..0.5), y along (0..1), z out of the face.
        quad = new Mesh { name = "Tut313FaceGlowQuad", hideFlags = HideFlags.DontSave };
        quad.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f) };
        quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        quad.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 0.2f));
    }

    public void Dispose()
    {
        if (mat != null) Object.Destroy(mat);
        if (xray != null) Object.Destroy(xray);
        if (quad != null) Object.Destroy(quad);
    }

    /// <summary>
    /// A wash over a face: from `start` (centre of the face's far edge) `length` along `along` (uv.y 1 = the corner end),
    /// `width` across. `flash` 0..1 whitens it (the moment the runner gets on it).
    /// </summary>
    public void Fill(Vector3 start, Vector3 normal, Vector3 along, float width, float length, Color c, float alpha,
                     float fill, float rim, float flash, float xrayAlpha)
    {
        if (!Valid || alpha <= 0.002f || length <= 0.001f) return;
        if (!Frame(start, normal, along, width, length, out Matrix4x4 mx)) return;
        mpb.Clear();
        mpb.SetColor(ColorId, c);
        mpb.SetFloat(ModeId, 0f);
        mpb.SetVector(SizeId, new Vector4(width, length, 0f, 0f));
        mpb.SetFloat(RimId, rim);
        mpb.SetFloat(FillId, fill);
        mpb.SetFloat(FlashId, flash);
        mpb.SetFloat(TId, Time.unscaledTime);
        Draw(mx, alpha, xrayAlpha);
    }

    /// <summary>
    /// One arm of the L: a bar from `start` along `along` for `length`. v0 / v1 = distance along the whole L (cubes) at
    /// its two ends, so the travelling pulse crosses from one arm onto the other. fadeStart / fadeEnd soften those ends.
    /// </summary>
    public void Stroke(Vector3 start, Vector3 normal, Vector3 along, float width, float length, Color c, float alpha,
                       float v0, float v1, bool fadeStart, bool fadeEnd, float flash, float xrayAlpha)
    {
        if (!Valid || alpha <= 0.002f || length <= 0.001f) return;
        if (!Frame(start, normal, along, width, length, out Matrix4x4 mx)) return;
        mpb.Clear();
        mpb.SetColor(ColorId, c);
        mpb.SetFloat(ModeId, 1f);
        mpb.SetFloat(FlashId, flash);
        mpb.SetFloat(TId, Time.unscaledTime);
        mpb.SetFloat(V0Id, v0);
        mpb.SetFloat(V1Id, v1);
        mpb.SetVector(FadeId, new Vector4(fadeStart ? 1f : 0f, fadeEnd ? 1f : 0f, 0f, 0f));
        Draw(mx, alpha, xrayAlpha);
    }

    /// <summary>
    /// Under-glow for a face the camera cannot see: a halo in the face's plane reaching `reach` past each of its edges,
    /// so the light shows round the beam's outline. Same frame as Fill (start = centre of the face's far edge).
    /// </summary>
    public void Spill(Vector3 start, Vector3 normal, Vector3 along, float width, float length, float reach, Color c, float alpha, float flash)
    {
        if (!Valid || alpha <= 0.002f || length <= 0.001f) return;
        Vector3 f = along.normalized;
        if (!Frame(start - f * reach, normal, along, width + 2f * reach, length + 2f * reach, out Matrix4x4 mx)) return;
        mpb.Clear();
        mpb.SetColor(ColorId, c);
        mpb.SetFloat(ModeId, 2f);
        mpb.SetVector(SizeId, new Vector4(width, length, width + 2f * reach, length + 2f * reach));
        mpb.SetFloat(RimId, reach * 0.55f);
        mpb.SetFloat(FlashId, flash);
        mpb.SetFloat(TId, Time.unscaledTime);
        Draw(mx, alpha, 0f);
    }

    void Draw(Matrix4x4 mx, float alpha, float xrayAlpha)
    {
        mpb.SetFloat(AlphaId, alpha);
        Graphics.DrawMesh(quad, mx, mat, 0, null, 0, mpb, ShadowCastingMode.Off, false);
        if (xrayAlpha > 0.002f)
        {
            mpb.SetFloat(AlphaId, alpha * xrayAlpha);
            Graphics.DrawMesh(quad, mx, xray, 0, null, 0, mpb, ShadowCastingMode.Off, false);
        }
    }

    static bool Frame(Vector3 start, Vector3 normal, Vector3 along, float width, float length, out Matrix4x4 mx)
    {
        mx = Matrix4x4.identity;
        Vector3 n = normal.normalized, f = along.normalized;
        Vector3 right = Vector3.Cross(n, f);
        if (right.sqrMagnitude < 0.0001f) return false;
        right.Normalize();
        mx.SetColumn(0, right * width);
        mx.SetColumn(1, f * length);
        mx.SetColumn(2, n);
        mx.SetColumn(3, new Vector4(start.x, start.y, start.z, 1f));
        return true;
    }
}
