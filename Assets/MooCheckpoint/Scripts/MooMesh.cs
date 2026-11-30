using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "The Mooooo": a tiny mesh kit for round cartoon shapes (MooToon shader). Smooth normals everywhere so the inverted-hull
/// ink outline stays unbroken. Vertex colour = LINEAR paint, uv.x = surface kind, uv.y = seed. Everything in the part's
/// own local units; MooCritters assembles parts under pivots so heads, eyes, jaws, tails and wings can move.
/// </summary>
public class MooMesh
{
    public const int Paint = 0, Hide = 1, EyeWhite = 2, Pupil = 3, Grass = 4, Earth = 5, Foliage = 6, Glow = 7, Wood = 8,
                     Gloss = 9, Wool = 10, Water = 11;

    readonly List<Vector3> v = new List<Vector3>(2048);
    readonly List<Vector3> n = new List<Vector3>(2048);
    readonly List<Color> c = new List<Color>(2048);
    readonly List<Vector2> uv = new List<Vector2>(2048);
    readonly List<int> t = new List<int>(4096);

    public int VertexCount => v.Count;

    /// <summary>sRGB hex -> the linear colour the shader expects.</summary>
    public static Color H(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color col);
        return col.linear;
    }

    void Add(Vector3 p, Vector3 nn, Color col, int kind, float seed)
    {
        v.Add(p); n.Add(nn); c.Add(col); uv.Add(new Vector2(kind, seed));
    }

    /// <summary>An ellipsoid (radii r) at centre, turned by q.</summary>
    public void Ellipsoid(Vector3 centre, Vector3 r, Quaternion q, Color col, int kind, float seed = 0f, int seg = 14, int rings = 9)
    {
        int b = v.Count;
        for (int i = 0; i <= rings; i++)
        {
            float th = Mathf.PI * i / rings;
            float sy = Mathf.Cos(th), sr = Mathf.Sin(th);
            for (int j = 0; j <= seg; j++)
            {
                float ph = 2f * Mathf.PI * j / seg;
                Vector3 d = new Vector3(sr * Mathf.Cos(ph), sy, sr * Mathf.Sin(ph));
                Vector3 p = new Vector3(d.x * r.x, d.y * r.y, d.z * r.z);
                Vector3 nn = new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized;
                Add(centre + q * p, q * nn, col, kind, seed);
            }
        }
        for (int i = 0; i < rings; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = b + i * (seg + 1) + j, a2 = a + seg + 1;
                t.Add(a); t.Add(a + 1); t.Add(a2);
                t.Add(a + 1); t.Add(a2 + 1); t.Add(a2);
            }
    }

    public void Ellipsoid(Vector3 centre, Vector3 r, Color col, int kind, float seed = 0f, int seg = 14, int rings = 9)
        => Ellipsoid(centre, r, Quaternion.identity, col, kind, seed, seg, rings);

    public void Sphere(Vector3 centre, float r, Color col, int kind, float seed = 0f, int seg = 12, int rings = 8)
        => Ellipsoid(centre, Vector3.one * r, Quaternion.identity, col, kind, seed, seg, rings);

    /// <summary>A smooth tube through pts (radius per point), round ends.</summary>
    public void Tube(Vector3[] pts, float[] rad, Color col, int kind, float seed = 0f, int seg = 8, bool roundEnds = true)
    {
        int m = pts.Length;
        if (m < 2) return;
        var tang = new Vector3[m];
        for (int i = 0; i < m; i++)
        {
            Vector3 a = pts[Mathf.Max(i - 1, 0)], bb = pts[Mathf.Min(i + 1, m - 1)];
            tang[i] = (bb - a).normalized;
        }
        Vector3 up = Mathf.Abs(Vector3.Dot(tang[0], Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
        Vector3 nx = Vector3.Cross(tang[0], up).normalized;
        int b = v.Count;
        for (int i = 0; i < m; i++)
        {
            if (i > 0)
            {
                // parallel transport: no twist along the tube
                Vector3 axis = Vector3.Cross(tang[i - 1], tang[i]);
                if (axis.sqrMagnitude > 1e-8)
                {
                    float ang = Mathf.Asin(Mathf.Clamp(axis.magnitude, -1f, 1f)) * Mathf.Rad2Deg;
                    if (Vector3.Dot(tang[i - 1], tang[i]) < 0f) ang = 180f - ang;
                    nx = Quaternion.AngleAxis(ang, axis.normalized) * nx;
                }
            }
            Vector3 ny = Vector3.Cross(tang[i], nx).normalized;
            for (int j = 0; j <= seg; j++)
            {
                float ph = 2f * Mathf.PI * j / seg;
                Vector3 d = nx * Mathf.Cos(ph) + ny * Mathf.Sin(ph);
                Add(pts[i] + d * rad[i], d, col, kind, seed);
            }
        }
        for (int i = 0; i < m - 1; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = b + i * (seg + 1) + j, a2 = a + seg + 1;
                t.Add(a); t.Add(a + 1); t.Add(a2);
                t.Add(a + 1); t.Add(a2 + 1); t.Add(a2);
            }
        if (roundEnds)
        {
            if (rad[0] > 0.005f) Sphere(pts[0], rad[0], col, kind, seed, seg, 6);
            if (rad[m - 1] > 0.005f) Sphere(pts[m - 1], rad[m - 1], col, kind, seed, seg, 6);
        }
    }

    public void Tube(Vector3 a, Vector3 b, float ra, float rb, Color col, int kind, float seed = 0f, int seg = 8)
        => Tube(new[] { a, Vector3.Lerp(a, b, 0.5f), b }, new[] { ra, (ra + rb) * 0.5f, rb }, col, kind, seed, seg);

    /// <summary>A surface of revolution about +Y through `o`: profile (rs[i], ys[i]) top to bottom or bottom to top,
    /// wobbled round the axis (organic islands). Smooth normals.</summary>
    public void Lathe(Vector3 o, float[] ys, float[] rs, Color col, int kind, float seed, int seg, float wobble, float wobbleSeed)
    {
        int m = ys.Length;
        int b = v.Count;
        for (int i = 0; i < m; i++)
        {
            // profile tangent for the normal
            int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, m - 1);
            Vector2 dt = new Vector2(rs[i1] - rs[i0], ys[i1] - ys[i0]).normalized;
            Vector2 pn = new Vector2(-dt.y, dt.x);   // outward when the profile runs top -> bottom
            for (int j = 0; j <= seg; j++)
            {
                float ph = 2f * Mathf.PI * j / seg;
                float w = 1f + wobble * (Mathf.Sin(ph * 3f + wobbleSeed) * 0.6f + Mathf.Sin(ph * 5f + wobbleSeed * 1.7f) * 0.4f);
                Vector3 d = new Vector3(Mathf.Cos(ph), 0f, Mathf.Sin(ph));
                Vector3 p = o + d * rs[i] * w + Vector3.up * ys[i];
                Vector3 nn = (d * pn.x + Vector3.up * pn.y).normalized;
                Add(p, nn, col, kind, seed);
            }
        }
        for (int i = 0; i < m - 1; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = b + i * (seg + 1) + j, a2 = a + seg + 1;
                t.Add(a); t.Add(a + 1); t.Add(a2);
                t.Add(a + 1); t.Add(a2 + 1); t.Add(a2);
            }
    }

    /// <summary>A flat-topped disc (pond, puddle) facing +Y.</summary>
    public void Disc(Vector3 centre, float rx, float rz, Color col, int kind, float seed = 0f, int seg = 20)
    {
        int b = v.Count;
        Add(centre, Vector3.up, col, kind, seed);
        for (int j = 0; j <= seg; j++)
        {
            float ph = 2f * Mathf.PI * j / seg;
            Add(centre + new Vector3(Mathf.Cos(ph) * rx, 0f, Mathf.Sin(ph) * rz), Vector3.up, col, kind, seed);
        }
        for (int j = 0; j < seg; j++) { t.Add(b); t.Add(b + 2 + j); t.Add(b + 1 + j); }
    }

    /// <summary>A small daisy (petal ring + yellow heart) lying on the ground, facing +Y (or `up`).</summary>
    public void Daisy(Vector3 p, float r, Quaternion q, float seed)
    {
        for (int k = 0; k < 6; k++)
        {
            Quaternion a = q * Quaternion.Euler(0f, k * 60f, 0f);
            Ellipsoid(p + a * new Vector3(0f, 0f, r * 0.55f), new Vector3(r * 0.26f, r * 0.12f, r * 0.45f), a, H("FFFBF0"), Paint, seed, 8, 5);
        }
        Ellipsoid(p + q * new Vector3(0f, r * 0.08f, 0f), new Vector3(r * 0.28f, r * 0.16f, r * 0.28f), q, H("FFC62A"), Gloss, seed, 8, 5);
    }

    public Mesh Build(string name)
    {
        var mesh = new Mesh { name = name };
        if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetColors(c);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
