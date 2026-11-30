using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mesh kit of the "Verdant Spires" level (VerdantSpiresCheckpoint/Prop shader): vertex colour rgb = the paint (sRGB),
/// a = how much the wind moves the vertex (foliage) or a bird's wing factor; uv = (surface kind, seed); uv2 = surface
/// coordinates in world units (walls: x along the wall, y down from its top).
/// Kinds: 0 paint, 1 rock, 2 foliage, 3 tower wall (plating, windows, seams), 4 dome, 5 dark metal (struts, cables), 6 glow
/// (orb lamps), 7 mist deck, 8 bird, 9 bark.
/// Every template stands with its top at y = 0; anything with object y below -50 is rooted far below by the shader.
/// </summary>
public class VsMesh
{
    public const float Paint = 0f, Rock = 1f, Foliage = 2f, Wall = 3f, Dome = 4f, Metal = 5f, Glow = 6f, Cloud = 7f, Bird = 8f, Bark = 9f;

    readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<Vector2> uv = new List<Vector2>(), uv2 = new List<Vector2>();
    readonly List<int> tri = new List<int>();

    public int VertexCount => v.Count;

    public static Color Rgb(int r, int g, int b, float a = 0f) => new Color(r / 255f, g / 255f, b / 255f, a);

    int Add(Vector3 p, Vector3 normal, Color col, float kind, float seed, Vector2 st)
    {
        v.Add(p); n.Add(normal); c.Add(col); uv.Add(new Vector2(kind, seed)); uv2.Add(st);
        return v.Count - 1;
    }

    /// <summary>A quad a-b-c-d (any winding; it is turned to face `normal`).</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 normal, Color col, float kind, float seed,
                     Vector2 sa, Vector2 sb, Vector2 sc, Vector2 sd)
    {
        int i0 = Add(a, normal, col, kind, seed, sa), i1 = Add(b, normal, col, kind, seed, sb);
        int i2 = Add(cc, normal, col, kind, seed, sc), i3 = Add(d, normal, col, kind, seed, sd);
        bool front = Vector3.Dot(Vector3.Cross(b - a, cc - a), normal) > 0f;
        if (front) { tri.Add(i0); tri.Add(i1); tri.Add(i2); tri.Add(i0); tri.Add(i2); tri.Add(i3); }
        else { tri.Add(i0); tri.Add(i2); tri.Add(i1); tri.Add(i0); tri.Add(i3); tri.Add(i2); }
    }

    public void Tri(Vector3 a, Vector3 b, Vector3 cc, Vector3 normal, Color col, float kind, float seed, Vector2 sa, Vector2 sb, Vector2 sc)
    {
        int i0 = Add(a, normal, col, kind, seed, sa), i1 = Add(b, normal, col, kind, seed, sb), i2 = Add(cc, normal, col, kind, seed, sc);
        bool front = Vector3.Dot(Vector3.Cross(b - a, cc - a), normal) > 0f;
        tri.Add(i0); tri.Add(front ? i1 : i2); tri.Add(front ? i2 : i1);
    }

    /// <summary>An axis box: four walls (uv2 = distance along the wall, distance down from its top), a top and a bottom.</summary>
    public void Box(Vector3 min, Vector3 max, Color wall, float wallKind, Color top, float topKind, float seed, bool bottom = false)
    {
        float h = max.y - min.y, sx = max.x - min.x, sz = max.z - min.z;
        Vector3[] corners = { new Vector3(min.x, 0, min.z), new Vector3(max.x, 0, min.z), new Vector3(max.x, 0, max.z), new Vector3(min.x, 0, max.z) };
        Vector3[] normals = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
        float[] lens = { sx, sz, sx, sz };
        for (int k = 0; k < 4; k++)
        {
            Vector3 a = corners[k], b = corners[(k + 1) & 3];
            a.y = b.y = max.y;
            Vector3 a0 = a, b0 = b;
            a0.y = b0.y = min.y;
            Quad(a, b, b0, a0, normals[k], wall, wallKind, seed + k * 0.37f,
                 new Vector2(0f, 0f), new Vector2(lens[k], 0f), new Vector2(lens[k], h), new Vector2(0f, h));
        }
        Quad(new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z),
             Vector3.up, top, topKind, seed, new Vector2(min.x, min.z), new Vector2(min.x, max.z), new Vector2(max.x, max.z), new Vector2(max.x, min.z));
        if (bottom)
            Quad(new Vector3(min.x, min.y, min.z), new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z), new Vector3(max.x, min.y, min.z),
                 Vector3.down, wall * 0.6f, Paint, seed, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
    }

    /// <summary>A thin box between two points (a beam, a post, a lattice strut).</summary>
    public void Beam(Vector3 a, Vector3 b, float thick, Color col, float kind, float seed)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 1e-4f) return;
        Vector3 f = d / len;
        Vector3 s = Vector3.Cross(f, Mathf.Abs(f.y) > 0.9f ? Vector3.forward : Vector3.up).normalized * thick * 0.5f;
        Vector3 u = Vector3.Cross(s, f).normalized * thick * 0.5f;
        Vector3[] ring = { s + u, -s + u, -s - u, s - u };
        for (int k = 0; k < 4; k++)
        {
            Vector3 p0 = ring[k], p1 = ring[(k + 1) & 3];
            Vector3 nn = (p0 + p1).normalized;
            Quad(a + p0, a + p1, b + p1, b + p0, nn, col, kind, seed, new Vector2(0, 0), new Vector2(thick, 0), new Vector2(thick, len), new Vector2(0, len));
        }
        Quad(b + ring[0], b + ring[1], b + ring[2], b + ring[3], f, col, kind, seed, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
    }

    static readonly Vector3[] OctV = { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down };
    static readonly int[] OctT = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };

    /// <summary>A lumpy low-poly blob (an octahedron split once, every corner pushed in or out a little).</summary>
    public void Blob(Vector3 centre, Vector3 radii, Color col, float kind, float seed, System.Random rng, float lump = 0.16f)
    {
        var dirs = new List<Vector3>(18);
        var index = new Dictionary<long, int>();
        var tris = new List<int>(96);
        int Dir(Vector3 d)
        {
            d.Normalize();
            long key = Mathf.RoundToInt(d.x * 500f) * 1000003L + Mathf.RoundToInt(d.y * 500f) * 1009L + Mathf.RoundToInt(d.z * 500f);
            if (index.TryGetValue(key, out int i)) return i;
            dirs.Add(d);
            index[key] = dirs.Count - 1;
            return dirs.Count - 1;
        }
        for (int t = 0; t < OctT.Length; t += 3)
        {
            Vector3 a = OctV[OctT[t]], b = OctV[OctT[t + 1]], cc = OctV[OctT[t + 2]];
            int ia = Dir(a), ib = Dir(b), ic = Dir(cc), iab = Dir(a + b), ibc = Dir(b + cc), ica = Dir(cc + a);
            tris.AddRange(new[] { ia, iab, ica, iab, ib, ibc, ica, ibc, ic, iab, ibc, ica });
        }
        int start = v.Count;
        foreach (Vector3 d in dirs)
        {
            float r = 1f + ((float)rng.NextDouble() * 2f - 1f) * lump;
            Vector3 p = Vector3.Scale(d * r, radii);
            Add(centre + p, d, col, kind, seed, new Vector2(p.x, p.y));
        }
        for (int t = 0; t < tris.Count; t += 3)
        {
            int a = start + tris[t], b = start + tris[t + 1], cc = start + tris[t + 2];
            bool front = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[cc] - v[a]), n[a] + n[b] + n[cc]) > 0f;
            tri.Add(a); tri.Add(front ? b : cc); tri.Add(front ? cc : b);
        }
    }

    /// <summary>A rock spire: rings of `sides` jittered corners going down from the top (y = 0), a flat top cap. Faceted
    /// (flat normals per face) for the cel look. ringY / ringR = heights and mean radii, top first.</summary>
    public void Spire(float[] ringY, float[] ringR, int sides, Color col, float seed, System.Random rng, float jitter = 0.22f)
    {
        int R = ringY.Length;
        var pts = new Vector3[R, sides];
        float squash = 0.75f + 0.5f * (float)rng.NextDouble();
        for (int r = 0; r < R; r++)
            for (int k = 0; k < sides; k++)
            {
                float a = (k + 0.25f * ((float)rng.NextDouble() - 0.5f)) / sides * Mathf.PI * 2f;
                float rad = ringR[r] * (1f + ((float)rng.NextDouble() * 2f - 1f) * jitter);
                pts[r, k] = new Vector3(Mathf.Cos(a) * rad, ringY[r], Mathf.Sin(a) * rad * squash);
            }
        for (int r = 0; r < R - 1; r++)
            for (int k = 0; k < sides; k++)
            {
                Vector3 a = pts[r, k], b = pts[r, (k + 1) % sides], d = pts[r + 1, k], e = pts[r + 1, (k + 1) % sides];
                Vector3 mid = (a + b + d + e) * 0.25f;
                Vector3 nn = Vector3.Cross(b - a, d - a).normalized;
                if (Vector3.Dot(nn, new Vector3(mid.x, 0f, mid.z)) < 0f) nn = -nn;
                float ua = k * 3f, ub = (k + 1) * 3f;
                Quad(a, b, e, d, nn, col, Rock, seed, new Vector2(ua, -a.y), new Vector2(ub, -b.y), new Vector2(ub, -e.y), new Vector2(ua, -d.y));
            }
        // the top: a fan
        Vector3 ctr = Vector3.zero;
        for (int k = 0; k < sides; k++) ctr += pts[0, k];
        ctr /= sides;
        ctr.y = 0f;
        for (int k = 0; k < sides; k++)
            Tri(ctr, pts[0, k], pts[0, (k + 1) % sides], Vector3.up, col, Rock, seed, new Vector2(ctr.x, ctr.z), new Vector2(pts[0, k].x, pts[0, k].z), new Vector2(pts[0, (k + 1) % sides].x, pts[0, (k + 1) % sides].z));
    }

    public void SetAlpha(int fromVertex, float amount)
    {
        for (int i = fromVertex; i < c.Count; i++) { Color k = c[i]; k.a = amount; c[i] = k; }
    }

    public Mesh Build(string name, Mesh into = null)
    {
        Mesh m = into != null ? into : new Mesh();
        m.Clear();
        m.name = name;
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        Bounds b = m.bounds;
        b.Expand(2f);
        m.bounds = b;
        return m;
    }


    /// <summary>A faceted cylinder (frustum) between heights y0 (bottom) and y1 (top), radii r0 / r1: flat facets for the
    /// printed look; uv2 = (distance round, distance down from topRef) so windows and seams line up storey by storey.</summary>
    public void Cylinder(Vector3 c0, float y0, float y1, float r0, float r1, int sides, Color col, float kind, float seed, float topRef, bool capTop = true)
    {
        float per = 2f * Mathf.PI * Mathf.Max(r0, r1) / sides;
        for (int k = 0; k < sides; k++)
        {
            float a0 = k / (float)sides * Mathf.PI * 2f, a1 = (k + 1) / (float)sides * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Vector3 p00 = c0 + d0 * r0 + Vector3.up * y0, p01 = c0 + d1 * r0 + Vector3.up * y0;
            Vector3 p10 = c0 + d0 * r1 + Vector3.up * y1, p11 = c0 + d1 * r1 + Vector3.up * y1;
            Vector3 nn = ((d0 + d1) * 0.5f).normalized;
            float u0 = k * per, u1 = (k + 1) * per;
            Quad(p10, p11, p01, p00, nn, col, kind, seed, new Vector2(u0, topRef - y1), new Vector2(u1, topRef - y1), new Vector2(u1, topRef - y0), new Vector2(u0, topRef - y0));
            if (capTop) Tri(c0 + Vector3.up * y1, p10, p11, Vector3.up, col, kind, seed, Vector2.zero, Vector2.right, Vector2.up);
        }
    }

    /// <summary>A dome: rings of a squashed hemisphere from radius r at y0, height h.</summary>
    public void DomeCap(Vector3 c0, float y0, float r, float h, int sides, Color col, float seed)
    {
        const int rings = 4;
        for (int i = 0; i < rings; i++)
        {
            float t0 = i / (float)rings, t1 = (i + 1) / (float)rings;
            float ra = r * Mathf.Cos(t0 * Mathf.PI * 0.5f), rb = r * Mathf.Cos(t1 * Mathf.PI * 0.5f);
            float ya = y0 + h * Mathf.Sin(t0 * Mathf.PI * 0.5f), yb = y0 + h * Mathf.Sin(t1 * Mathf.PI * 0.5f);
            for (int k = 0; k < sides; k++)
            {
                float a0 = k / (float)sides * Mathf.PI * 2f, a1 = (k + 1) / (float)sides * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 pa0 = c0 + d0 * ra + Vector3.up * ya, pa1 = c0 + d1 * ra + Vector3.up * ya;
                Vector3 pb0 = c0 + d0 * rb + Vector3.up * yb, pb1 = c0 + d1 * rb + Vector3.up * yb;
                float mt = (t0 + t1) * 0.25f * Mathf.PI;
                Vector3 nn = (((d0 + d1) * 0.5f).normalized * Mathf.Cos(mt) + Vector3.up * Mathf.Sin(mt)).normalized;
                if (i == rings - 1) Tri(pa0, pa1, c0 + Vector3.up * (y0 + h), nn, col, Dome, seed, Vector2.zero, Vector2.right, Vector2.up);
                else Quad(pa0, pa1, pb1, pb0, nn, col, Dome, seed, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
        }
    }

    // ================================================================== templates

    public static Mesh CloudDeck(float halfSize, float threshold, float seed)
    {
        var m = new VsMesh();
        var col = new Color(threshold, 0f, 0f, 0f);
        m.Quad(new Vector3(-halfSize, 0f, -halfSize), new Vector3(-halfSize, 0f, halfSize), new Vector3(halfSize, 0f, halfSize), new Vector3(halfSize, 0f, -halfSize),
               Vector3.up, col, Cloud, seed, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
        return m.Build("VsMistDeck");
    }

    static readonly Color[] Ochres = { Rgb(214, 166, 36), Rgb(196, 150, 44), Rgb(160, 150, 70), Rgb(206, 126, 46) };
    static readonly Color DomeOrange = Rgb(232, 152, 38), DomeRed = Rgb(240, 64, 30), Steel = Rgb(64, 74, 52), Orb = Rgb(255, 246, 150), Moss = Rgb(255, 255, 255);

    /// <summary>A bushy tuft of foliage (sways).</summary>
    static void Tuft(VsMesh m, Vector3 p, float r, System.Random rng)
    {
        int s = m.VertexCount;
        m.Blob(p, new Vector3(r, r * 0.6f, r), Moss, Foliage, (float)rng.NextDouble() * 9f, rng, 0.22f);
        m.SetAlpha(s, 0.4f);
    }

    /// <summary>An orb lamp hanging off a short bracket.</summary>
    static void OrbLamp(VsMesh m, Vector3 at, Vector3 outDir, float r, System.Random rng)
    {
        m.Beam(at, at + outDir * (r * 2.2f), 0.12f, Steel, Metal, 0f);
        m.Blob(at + outDir * (r * 2.2f) + Vector3.down * r * 0.6f, Vector3.one * r, Orb, Glow, (float)rng.NextDouble() * 9f, rng, 0.04f);
    }

    /// <summary>A tall stacked tower like the reference: faceted segments of varying girth, ring bands, side pods,
    /// orb lamps, moss tufts on ledges, an orange (sometimes red) dome with an antenna; its foot rooted far below.</summary>
    public static Mesh Tower(int seed)
    {
        var rng = new System.Random(seed * 7919 + 13);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new VsMesh();
        Color wall = Ochres[rng.Next(Ochres.Length)];
        int sides = 10;
        float r = F(2.6f, 3.6f);
        Color dome = rng.NextDouble() < 0.2 ? DomeRed : DomeOrange;
        m.Cylinder(Vector3.zero, -0.5f, 0f, r * 1.05f, r * 1.12f, sides, Steel, Metal, seed, 0f);
        m.DomeCap(Vector3.zero, 0f, r * 1.05f, r * 0.85f, sides, dome, seed);
        m.Beam(new Vector3(0f, r * 0.8f, 0f), new Vector3(0f, r * 0.8f + F(2.5f, 5f), 0f), 0.14f, Steel, Metal, 0f);
        float y = -0.5f;
        int segs = rng.Next(5, 8);
        for (int s = 0; s < segs; s++)
        {
            float h = F(3.2f, 5.5f);
            float rs = r * F(0.82f, 1.22f);
            m.Cylinder(Vector3.zero, y - h, y, rs * 1.03f, rs, sides, wall, Wall, seed + s, 0f, true);
            m.Cylinder(Vector3.zero, y - 0.35f, y, rs * 1.1f, rs * 1.1f, sides, Steel, Metal, seed, 0f);
            if (rng.NextDouble() < 0.6)
            {
                float a = F(0f, Mathf.PI * 2f);
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float pw = F(1f, 1.8f), ph = F(1.2f, 2.2f);
                Vector3 c = d * (rs + pw * 0.6f) + Vector3.up * (y - h * 0.4f);
                m.Box(c - new Vector3(pw, ph * 0.5f, pw), c + new Vector3(pw, ph * 0.5f, pw), wall * 0.9f, Wall, wall, Metal, seed + 9f, true);
                if (rng.NextDouble() < 0.5) Tuft(m, c + Vector3.up * ph * 0.5f, F(0.7f, 1.1f), rng);
            }
            if (rng.NextDouble() < 0.55)
            {
                float a = F(0f, Mathf.PI * 2f);
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                OrbLamp(m, d * rs + Vector3.up * (y - 0.6f), (d + Vector3.down * 0.2f).normalized, F(0.32f, 0.45f), rng);
            }
            if (rng.NextDouble() < 0.5)
            {
                float a = F(0f, Mathf.PI * 2f);
                Tuft(m, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rs * 1.05f + Vector3.up * y, F(0.8f, 1.4f), rng);
            }
            y -= h;
        }
        m.Cylinder(Vector3.zero, -95f, y, r * 1.3f, r * 1.1f, sides, wall, Wall, seed + 20f, 0f, false);
        return m.Build("VsTower" + seed);
    }

    /// <summary>Two or three towers of different heights joined by a walkway and cables.</summary>
    public static Mesh Cluster(int seed)
    {
        var rng = new System.Random(seed * 3571 + 3);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new VsMesh();
        int n = rng.Next(2, 4);
        var tops = new List<Vector3>();
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n + F(-0.3f, 0.3f);
            Vector3 c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * F(4.5f, 6f);
            float top = i == 0 ? 0f : -F(3f, 9f);
            float r = F(1.8f, 2.6f);
            Color wall = Ochres[rng.Next(Ochres.Length)];
            m.Cylinder(c, top - 0.4f, top, r * 1.08f, r * 1.12f, 8, Steel, Metal, seed, top);
            m.DomeCap(c + Vector3.up * top, 0f, r * 1.08f, r * 0.8f, 8, rng.NextDouble() < 0.25 ? DomeRed : DomeOrange, seed);
            m.Cylinder(c, -95f, top - 0.4f, r * 1.2f, r, 8, wall, Wall, seed + i, top, false);
            if (rng.NextDouble() < 0.6) OrbLamp(m, c + new Vector3(r, top - 1.5f, 0f), Vector3.right, 0.35f, rng);
            Tuft(m, c + new Vector3(0f, top - 2.5f, r), F(0.8f, 1.2f), rng);
            tops.Add(c + Vector3.up * (top - F(2.5f, 5f)));
        }
        m.Beam(tops[0], tops[1], 0.9f, Rgb(170, 136, 60), Metal, 0f);
        for (int i = 0; i < tops.Count; i++)
        {
            Vector3 p = tops[i] + Vector3.up * 2f, q = tops[(i + 1) % tops.Count] + Vector3.up * 2.5f;
            Vector3 mid = (p + q) * 0.5f + Vector3.down * 1.4f;
            m.Beam(p, mid, 0.08f, Steel, Metal, 0f);
            m.Beam(mid, q, 0.08f, Steel, Metal, 0f);
        }
        return m.Build("VsCluster" + seed);
    }

    /// <summary>A mossy rock outcrop with bushes and a small domed hut, rooted far below.</summary>
    public static Mesh Outcrop(int seed)
    {
        var rng = new System.Random(seed * 104729 + 7);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new VsMesh();
        float r = F(3f, 4.5f);
        m.Spire(new[] { 0f, -1.2f, -5f, -14f, -45f, -95f }, new[] { r, r * 1.1f, r * 0.95f, r * 0.8f, r * 0.9f, r * 1.1f }, 8, Rgb(196, 168, 96), seed, rng, 0.25f);
        int bushes = rng.Next(2, 5);
        for (int k = 0; k < bushes; k++)
        {
            float a = F(0f, Mathf.PI * 2f);
            Tuft(m, new Vector3(Mathf.Cos(a) * r * 0.6f, 0.2f, Mathf.Sin(a) * r * 0.6f), F(0.9f, 1.5f), rng);
        }
        if (rng.NextDouble() < 0.6)
        {
            Vector3 c = new Vector3(F(-1f, 1f), 0f, F(-1f, 1f));
            m.Cylinder(c, 0f, 1.8f, 1.2f, 1.1f, 8, Ochres[rng.Next(Ochres.Length)], Wall, seed, 1.8f);
            m.DomeCap(c + Vector3.up * 1.8f, 0f, 1.25f, 1f, 8, DomeOrange, seed);
            OrbLamp(m, c + new Vector3(1.1f, 1.2f, 0f), Vector3.right, 0.28f, rng);
        }
        return m.Build("VsOutcrop" + seed);
    }

    /// <summary>A flock of small dark birds in a loose V (colour alpha = wing factor; uv.y = flap phase).</summary>
    public static Mesh Flock(int seed, int count)
    {
        var rng = new System.Random(seed * 331 + 5);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new VsMesh();
        Color ink = Rgb(52, 62, 40);
        for (int i = 0; i < count; i++)
        {
            int rank = (i + 1) / 2;
            float side = (i & 1) == 0 ? 1f : -1f;
            Vector3 o = new Vector3(side * rank * F(1.3f, 1.8f), F(-0.4f, 0.4f), -rank * F(1.2f, 1.8f));
            float s = F(0.6f, 0.9f);
            float ph = F(0f, 6.28f);
            Color body = ink; body.a = 0f;
            Color tip = ink; tip.a = 1f;
            m.Quad(o + new Vector3(0f, 0f, 0.5f * s), o + new Vector3(0.1f * s, 0f, 0f), o + new Vector3(0f, 0f, -0.4f * s), o + new Vector3(-0.1f * s, 0f, 0f), Vector3.up, body, Bird, ph, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            for (int w = -1; w <= 1; w += 2)
            {
                int st = m.VertexCount;
                m.Quad(o + new Vector3(0.07f * w * s, 0f, 0.15f * s), o + new Vector3(0.85f * w * s, 0f, -0.1f * s), o + new Vector3(0.8f * w * s, 0f, -0.3f * s), o + new Vector3(0.07f * w * s, 0f, -0.12f * s), Vector3.up, body, Bird, ph, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                m.c[st + 1] = tip; m.c[st + 2] = tip;
            }
        }
        return m.Build("VsFlock" + seed);
    }
}
