using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Chicago" (3.12, design 18): the mesh kit for ChProp (ChicagoCheckpoint/Prop) - the baked city, the buildings below the
/// track and the corner props. Every face carries what the comic shading needs:
///   colour  rgb = the paint (sRGB), a = a per-kind value (Hancock: height / 500, Marina City: petal width / 20, foliage: sway)
///   uv0     (kind, seed)            kinds: see ChProp.shader
///   uv1     the face's own coordinates in metres (x across, y up; roofs x / z)
///   uv2     the face's size in metres (its edges get ink; a huge size = no ink)
///   uv3     x = 1 on a ROOTED foot (ChProp pulls it far below the runner)
/// </summary>
public class ChKit
{
    readonly List<Vector3> v = new List<Vector3>(4096);
    readonly List<Vector3> n = new List<Vector3>(4096);
    readonly List<Color> c = new List<Color>(4096);
    readonly List<Vector2> uv0 = new List<Vector2>(4096), uv1 = new List<Vector2>(4096), uv2 = new List<Vector2>(4096), uv3 = new List<Vector2>(4096);
    readonly List<int> t = new List<int>(8192);

    public int VertexCount => v.Count;
    public static readonly Vector2 NoInk = new Vector2(1e5f, 1e5f);

    /// <summary>sRGB hex -> colour (kept sRGB: ChProp converts).</summary>
    public static Color Hex(string hex, float a = 0f)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color col);
        col.a = a;
        return col;
    }

    int Add(Vector3 p, Vector3 nn, Color col, float kind, float seed, Vector2 f, Vector2 s)
    {
        v.Add(p); n.Add(nn); c.Add(col);
        uv0.Add(new Vector2(kind, seed)); uv1.Add(f); uv2.Add(s); uv3.Add(Vector2.zero);
        return v.Count - 1;
    }

    /// <summary>A flat quad from o spanning ax * w (across) and ay * h (up); visible from the side cross(ay, ax) points to.
    /// Face coordinates run (f0.x .. f0.x + w, f0.y .. f0.y + h); size = (w, h) unless given.</summary>
    public void Face(Vector3 o, Vector3 ax, Vector3 ay, float w, float h, Color col, float kind, float seed, Vector2 f0 = default, Vector2? size = null)
    {
        Vector3 nn = Vector3.Cross(ay, ax).normalized;
        Vector2 s = size ?? new Vector2(w, h);
        int a = Add(o, nn, col, kind, seed, f0, s);
        int b = Add(o + ay * h, nn, col, kind, seed, f0 + new Vector2(0f, h), s);
        int d = Add(o + ax * w + ay * h, nn, col, kind, seed, f0 + new Vector2(w, h), s);
        int e = Add(o + ax * w, nn, col, kind, seed, f0 + new Vector2(w, 0f), s);
        t.Add(a); t.Add(b); t.Add(d);
        t.Add(a); t.Add(d); t.Add(e);
    }

    /// <summary>A free quad a-b-c-d (in order round its edge) with its own face coordinates at each corner and one face
    /// size; it faces the side `hint` points to (Las Vegas: the race track ribbon, the barriers, the grandstands).</summary>
    public void QuadF(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector2 fa, Vector2 fb, Vector2 fc, Vector2 fd, Vector2 size, Color col, float kind, float seed, Vector3 hint)
    {
        Vector3 nn = Vector3.Cross(b - a, d - a);
        if (Vector3.Dot(nn, hint) < 0f)
        {
            Vector3 tv = b; b = d; d = tv;
            Vector2 tf = fb; fb = fd; fd = tf;
            nn = -nn;
        }
        nn.Normalize();
        int i0 = Add(a, nn, col, kind, seed, fa, size);
        int i1 = Add(b, nn, col, kind, seed, fb, size);
        int i2 = Add(cc, nn, col, kind, seed, fc, size);
        int i3 = Add(d, nn, col, kind, seed, fd, size);
        t.Add(i0); t.Add(i1); t.Add(i2);
        t.Add(i0); t.Add(i2); t.Add(i3);
    }

    /// <summary>A box: four walls (kind wallKind) and a roof (roofKind); no bottom.</summary>
    public void Box(Vector3 min, Vector3 max, Color wall, float wallKind, Color roof, float roofKind, float seed, bool roofOn = true)
    {
        float w = max.x - min.x, d = max.z - min.z, h = max.y - min.y;
        Face(new Vector3(min.x, min.y, min.z), Vector3.right, Vector3.up, w, h, wall, wallKind, seed);           // south
        Face(new Vector3(max.x, min.y, max.z), Vector3.left, Vector3.up, w, h, wall, wallKind, seed + 0.31f);    // north
        Face(new Vector3(min.x, min.y, max.z), Vector3.back, Vector3.up, d, h, wall, wallKind, seed + 0.57f);    // west
        Face(new Vector3(max.x, min.y, min.z), Vector3.forward, Vector3.up, d, h, wall, wallKind, seed + 0.83f); // east
        if (roofOn) Face(new Vector3(min.x, max.y, min.z), Vector3.right, Vector3.forward, w, d, roof, roofKind, seed);
    }

    /// <summary>An oriented box: centre c, half-extent vectors X, Y, Z (orthogonal, Z along cross(X, Y)). All six faces.</summary>
    public void OBox(Vector3 c, Vector3 X, Vector3 Y, Vector3 Z, Color col, float kind, float seed)
    {
        Vector3 x = X.normalized, y = Y.normalized, z = Z.normalized;
        float w = X.magnitude * 2f, h = Y.magnitude * 2f, d = Z.magnitude * 2f;
        Face(c + Z + X - Y, -x, y, w, h, col, kind, seed);
        Face(c - Z - X - Y, x, y, w, h, col, kind, seed);
        Face(c + X - Z - Y, z, y, d, h, col, kind, seed);
        Face(c - X + Z - Y, -z, y, d, h, col, kind, seed);
        Face(c + Y - X - Z, x, z, w, d, col, kind, seed);
        Face(c - Y + X - Z, -x, z, w, d, col, kind, seed);
    }

    /// <summary>A square beam from a to b, w thick.</summary>
    public void Beam(Vector3 a, Vector3 b, float w, Color col, float kind, float seed)
    {
        Vector3 x = b - a;
        float len = x.magnitude;
        if (len < 1e-4f) return;
        x /= len;
        Vector3 up = Mathf.Abs(x.y) < 0.9f ? Vector3.up : Vector3.right;
        Vector3 z = Vector3.Cross(x, up).normalized;
        Vector3 y = Vector3.Cross(z, x);
        OBox((a + b) * 0.5f, x * (len * 0.5f), y * (w * 0.5f), z * (w * 0.5f), col, kind, seed);
    }

    /// <summary>An upright prism on a footprint listed CLOCKWISE seen from above (x east, z north), from y0 to y1: walls
    /// (each its own face, inked) and a flat roof.</summary>
    public void Prism(Vector2[] poly, float y0, float y1, Color wall, float wallKind, Color roof, float roofKind, float seed)
    {
        float h = y1 - y0;
        Vector3 cen = Vector3.zero;
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
            Vector3 A = new Vector3(a.x, y0, a.y), B = new Vector3(b.x, y0, b.y);
            float len = (B - A).magnitude;
            if (len > 1e-3f) Face(A, (B - A) / len, Vector3.up, len, h, wall, wallKind, seed + i * 0.13f);
            cen += new Vector3(a.x, y1, a.y);
        }
        cen /= poly.Length;
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
            Tri(cen, new Vector3(a.x, y1, a.y), new Vector3(b.x, y1, b.y), roof, roofKind, seed);
        }
    }

    /// <summary>A triangle (normal from its winding, clockwise seen from the front); no face ink.</summary>
    public void Tri(Vector3 a, Vector3 b, Vector3 d, Color col, float kind, float seed)
    {
        Vector3 nn = Vector3.Cross(b - a, d - a).normalized;
        int i = Add(a, nn, col, kind, seed, NoInk * 0.5f, NoInk);
        int j = Add(b, nn, col, kind, seed, NoInk * 0.5f, NoInk);
        int k = Add(d, nn, col, kind, seed, NoInk * 0.5f, NoInk);
        t.Add(i); t.Add(j); t.Add(k);
    }

    /// <summary>A triangle whose normal points away from `inside`.</summary>
    public void TriOut(Vector3 a, Vector3 b, Vector3 d, Vector3 inside, Color col, float kind, float seed)
    {
        Vector3 nn = Vector3.Cross(b - a, d - a);
        if (Vector3.Dot(nn, (a + b + d) / 3f - inside) < 0f) { Vector3 tmp = b; b = d; d = tmp; }
        Tri(a, b, d, col, kind, seed);
    }

    /// <summary>A (tapered) cylinder standing on b. Face x = arc length (no ink on the seams), y = height; ink top and foot.
    /// capKind &lt; 0 = no top cap.</summary>
    public void Cylinder(Vector3 b, float r, float h, int seg, Color col, float kind, float seed, float rTop = -1f, Color capCol = default, float capKind = 4f)
    {
        if (rTop < 0f) rTop = r;
        Vector3 top = b + Vector3.up * h;
        float circ = 2f * Mathf.PI * Mathf.Max(r, rTop);
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
            Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
            Vector3 nm = (d0 + d1).normalized;
            float x0 = 5000f + circ * i / seg, x1 = 5000f + circ * (i + 1) / seg;
            Vector2 s = new Vector2(1e4f, h);
            int p = Add(b + d0 * r, d0, col, kind, seed, new Vector2(x0, 0f), s);
            int q = Add(top + d0 * rTop, d0, col, kind, seed, new Vector2(x0, h), s);
            int u = Add(top + d1 * rTop, d1, col, kind, seed, new Vector2(x1, h), s);
            int w = Add(b + d1 * r, d1, col, kind, seed, new Vector2(x1, 0f), s);
            t.Add(p); t.Add(u); t.Add(q);   // outward (clockwise seen from outside)
            t.Add(p); t.Add(w); t.Add(u);
            if (capKind >= 0f && rTop > 1e-3f) Tri(top, top + d0 * rTop, top + d1 * rTop, capCol == default ? col : capCol, capKind, seed);
        }
    }

    /// <summary>A cone (a roof) standing on b.</summary>
    public void Cone(Vector3 b, float r, float h, int seg, Color col, float kind, float seed)
    {
        Vector3 tip = b + Vector3.up * h;
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
            Vector3 d0 = new Vector3(Mathf.Sin(a0), 0f, Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0f, Mathf.Cos(a1));
            TriOut(b + d0 * r, b + d1 * r, tip, b, col, kind, seed);
        }
    }

    /// <summary>A pyramid roof on a rectangle (centre b, half sizes hx / hz).</summary>
    public void Pyramid(Vector3 b, float hx, float hz, float h, Color col, float kind, float seed)
    {
        Vector3 tip = b + Vector3.up * h;
        Vector3[] q = { b + new Vector3(-hx, 0, -hz), b + new Vector3(hx, 0, -hz), b + new Vector3(hx, 0, hz), b + new Vector3(-hx, 0, hz) };
        for (int i = 0; i < 4; i++) TriOut(q[i], q[(i + 1) % 4], tip, b, col, kind, seed);
    }

    /// <summary>A soft low-poly blob (a tree crown, a cloud of leaves). sway rides in colour alpha.</summary>
    public void Blob(Vector3 centre, float r, float squash, Color col, float kind, float seed, float sway, System.Random rng, int seg = 8, int rings = 5)
    {
        col.a = sway;
        int start = v.Count;
        for (int y = 0; y <= rings; y++)
        {
            float phi = Mathf.PI * y / rings;
            for (int x = 0; x <= seg; x++)
            {
                float th = Mathf.PI * 2f * x / seg;
                Vector3 nn = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                float j = (x == seg || y == 0 || y == rings) ? 1f : 0.88f + (float)rng.NextDouble() * 0.24f;
                Add(centre + Vector3.Scale(nn * r * j, new Vector3(1f, squash, 1f)), nn, col, kind, seed, NoInk * 0.5f, NoInk);
            }
        }
        for (int y = 0; y < rings; y++)
            for (int x = 0; x < seg; x++)
            {
                int i0 = start + y * (seg + 1) + x, i1 = i0 + 1, i2 = i0 + seg + 1, i3 = i2 + 1;
                t.Add(i0); t.Add(i1); t.Add(i2);
                t.Add(i1); t.Add(i3); t.Add(i2);
            }
    }

    /// <summary>A side of a tapered tower (the Hancock, kind 8): a trapezoid from the bottom edge a0-a1 to the top edge b0-b1.
    /// Face x = 0..1 across, y = height; size = (bottom width, top width); colour alpha = height / 500.</summary>
    public void Taper(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, Color col, float kind, float seed)
    {
        float H = b0.y - a0.y;
        col.a = H / 500f;
        Vector3 nn = Vector3.Cross(b0 - a0, a1 - a0).normalized;
        Vector2 s = new Vector2((a1 - a0).magnitude, (b1 - b0).magnitude);
        int i = Add(a0, nn, col, kind, seed, new Vector2(0f, 0f), s);
        int j = Add(b0, nn, col, kind, seed, new Vector2(0f, H), s);
        int k = Add(b1, nn, col, kind, seed, new Vector2(1f, H), s);
        int l = Add(a1, nn, col, kind, seed, new Vector2(1f, 0f), s);
        t.Add(i); t.Add(j); t.Add(k);
        t.Add(i); t.Add(k); t.Add(l);
    }

    /// <summary>Marks every vertex at or below y as a rooted foot (ChProp mode 0 pulls it far below the runner).</summary>
    public void RootBelow(float y)
    {
        for (int i = 0; i < v.Count; i++) if (v[i].y <= y + 1e-4f) uv3[i] = new Vector2(1f, 0f);
    }

    public void Clear()
    {
        v.Clear(); n.Clear(); c.Clear(); uv0.Clear(); uv1.Clear(); uv2.Clear(); uv3.Clear(); t.Clear();
    }

    public Mesh Build(string name)
    {
        var m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetNormals(n); m.SetColors(c);
        m.SetUVs(0, uv0); m.SetUVs(1, uv1); m.SetUVs(2, uv2); m.SetUVs(3, uv3);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }
}
