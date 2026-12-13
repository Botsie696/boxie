using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Toy Kingdom" mesh kit: boxes and studs for ToyKingdomCheckpoint/Prop. Vertex colour rgb = colour (linear), a = motion
/// weight (flags) or, on a brick wall, the share of bricks in other toy colours; uv0.x = kind (see TkProp.shader), uv0.y = 1 on
/// a rooted foot; uv1 = a sail's pivot (xy) and turn speed (w). Studs are real geometry (hexagonal, 18 triangles) and are
/// only used on props at world size; scaled templates get painted baseplate studs instead (kind 2).
/// </summary>
public sealed class TkBrickKit
{
    public const float Pitch = 0.5f;      // stud pitch (world units)
    public const float BrickH = 0.6f;     // a brick's height
    public const float PlateH = 0.2f;     // a plate's height
    public const float StudR = 0.15f, StudH = 0.1f;

    public const float KBrick = 0f, KPlain = 1f, KBase = 2f, KStud = 3f, KGlass = 4f, KFlag = 5f, KSail = 6f, KWater = 7f, KWood = 8f, KCloud = 9f;

    readonly List<Vector3> v = new List<Vector3>(2048);
    readonly List<Vector3> n = new List<Vector3>(2048);
    readonly List<Color> c = new List<Color>(2048);
    readonly List<Vector2> uv = new List<Vector2>(2048);
    readonly List<Vector4> uv1 = new List<Vector4>(2048);
    readonly List<int> t = new List<int>(4096);

    /// <summary>uv1 of what is built next (a sail's pivot + speed).</summary>
    public Vector4 Pivot;
    /// <summary>Vertex alpha of what is built next (flag wave weight / brick colour mix).</summary>
    public float Alpha;
    /// <summary>When true a flag's wave weight grows with x (its free end).</summary>
    public bool FlagGrade;
    public float FlagX0, FlagLen = 1f;

    public int Triangles => t.Count / 3;

    public static Color L(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color col); return col.linear; }

    int Vert(Vector3 p, Vector3 nrm, Color col, float kind)
    {
        col.a = FlagGrade ? Mathf.Clamp01((p.x - FlagX0) / Mathf.Max(1e-3f, FlagLen)) : Alpha;
        v.Add(p); n.Add(nrm); c.Add(col); uv.Add(new Vector2(kind, 0f)); uv1.Add(Pivot);
        return v.Count - 1;
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 nrm, Color col, float kind)
    {
        Vector3 cr = Vector3.Cross(b - a, d - a);
        if (Vector3.Dot(cr, nrm) < 0f) { Vector3 tmp = b; b = e; e = tmp; }
        int i0 = Vert(a, nrm, col, kind), i1 = Vert(b, nrm, col, kind), i2 = Vert(d, nrm, col, kind), i3 = Vert(e, nrm, col, kind);
        t.Add(i0); t.Add(i1); t.Add(i2);
        t.Add(i0); t.Add(i2); t.Add(i3);
    }

    /// <summary>An axis-aligned box: sides in one colour / kind, the top in another. No bottom unless asked.</summary>
    public void Box(Vector3 min, Vector3 max, Color side, float sideKind, Color top, float topKind, bool bottom = false)
    {
        Vector3 p000 = min, p100 = new Vector3(max.x, min.y, min.z), p010 = new Vector3(min.x, max.y, min.z), p110 = new Vector3(max.x, max.y, min.z);
        Vector3 p001 = new Vector3(min.x, min.y, max.z), p101 = new Vector3(max.x, min.y, max.z), p011 = new Vector3(min.x, max.y, max.z), p111 = max;
        Quad(p000, p010, p110, p100, Vector3.back, side, sideKind);
        Quad(p101, p111, p011, p001, Vector3.forward, side, sideKind);
        Quad(p001, p011, p010, p000, Vector3.left, side, sideKind);
        Quad(p100, p110, p111, p101, Vector3.right, side, sideKind);
        Quad(p010, p011, p111, p110, Vector3.up, top, topKind);
        if (bottom) Quad(p000, p100, p101, p001, Vector3.down, side * 0.6f, sideKind);
    }

    public void Box(Vector3 min, Vector3 max, Color col, float kind, bool bottom = false) => Box(min, max, col, kind, col, kind, bottom);

    /// <summary>One stud standing on y = foot.y (hexagonal: six sides + a cap).</summary>
    public void Stud(Vector3 foot, Color col, float r = StudR, float h = StudH)
    {
        const int seg = 6;
        Vector3 top = foot + Vector3.up * h;
        int centre = Vert(top, Vector3.up, col, KStud);
        int first = -1, prev = -1;
        for (int i = 0; i <= seg; i++)
        {
            float a = (i % seg) * Mathf.PI * 2f / seg + Mathf.PI / seg;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            int k = Vert(top + d * r, Vector3.up, col, KStud);
            if (i == 0) first = k;
            if (prev >= 0) { t.Add(centre); t.Add(k); t.Add(prev); }
            prev = k;
        }
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2f / seg + Mathf.PI / seg, a1 = (i + 1) * Mathf.PI * 2f / seg + Mathf.PI / seg;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Quad(foot + d0 * r, top + d0 * r, top + d1 * r, foot + d1 * r, (d0 + d1).normalized, col, KStud);
        }
        _ = first;
    }

    /// <summary>Studs on a rectangle's top (y), on the pitch grid, skipping those inside `hole` (the next course).</summary>
    public void Studs(float x0, float x1, float z0, float z1, float y, Color col, Rect hole = default, float pitch = Pitch, int max = 64)
    {
        int nx = Mathf.Max(1, Mathf.FloorToInt((x1 - x0) / pitch + 1e-3f)), nz = Mathf.Max(1, Mathf.FloorToInt((z1 - z0) / pitch + 1e-3f));
        float ox = x0 + ((x1 - x0) - nx * pitch) * 0.5f + pitch * 0.5f, oz = z0 + ((z1 - z0) - nz * pitch) * 0.5f + pitch * 0.5f;
        int made = 0;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float x = ox + i * pitch, z = oz + j * pitch;
                if (hole.width > 0f && hole.Contains(new Vector2(x, z))) continue;
                if (made++ >= max) return;
                Stud(new Vector3(x, y, z), col);
            }
    }

    /// <summary>A brick: a box + its studs (world units).</summary>
    public void Brick(float x0, float y0, float z0, float x1, float y1, float z1, Color col, float kind = KPlain, bool studs = true, Rect hole = default)
    {
        Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), col, kind);
        if (studs) Studs(x0, x1, z0, z1, y1, col, hole);
    }

    /// <summary>Marks every vertex at y = 0 as a rooted foot (uv.y = 1): the shader pulls it far below the runner.</summary>
    public Mesh Build(string name, bool rootFeet = false)
    {
        if (rootFeet)
            for (int i = 0; i < v.Count; i++)
                if (v[i].y <= 1e-4f) uv[i] = new Vector2(uv[i].x, 1f);
        var m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, uv1); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }
}
