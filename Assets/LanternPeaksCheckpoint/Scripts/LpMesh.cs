using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mesh kit of the "Lantern Peaks" level (LanternPeaksCheckpoint/Prop shader): vertex colour rgb = the paint (sRGB),
/// a = how much the wind moves the vertex (foliage) or a bird's wing factor; uv = (surface kind, seed); uv2 = surface
/// coordinates in world units (walls: x along the wall, y down from its top).
/// Kinds: 0 paint, 1 rock, 2 foliage, 3 plaster wall (timber frame, lit windows), 4 roof tiles, 5 wood, 6 glow (lanterns,
/// lamps), 7 cloud deck, 8 bird, 9 bark.
/// Every template stands with its top at y = 0; anything with object y below -50 is rooted far below by the shader.
/// </summary>
public class LpMesh
{
    public const float Paint = 0f, Rock = 1f, Foliage = 2f, Wall = 3f, Roof = 4f, Wood = 5f, Glow = 6f, Cloud = 7f, Bird = 8f, Bark = 9f;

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

    /// <summary>A pagoda roof: four slopes from the eave rectangle (corners lifted = upturned eaves) up to a short ridge,
    /// and a dark underside.</summary>
    public void PagodaRoof(Vector3 centre, float hw, float hd, float height, float lift, Color col, float seed)
    {
        float y0 = centre.y;
        Vector3 E(float sx, float sz) => new Vector3(centre.x + sx * hw, y0 + lift, centre.z + sz * hd);
        Vector3 M(float sx, float sz) => new Vector3(centre.x + sx * hw * 0.98f, y0, centre.z + sz * hd * 0.98f);   // mid-eave sags
        float rx = hw * 0.32f, rz = hd * 0.12f;
        Vector3 T(float sx, float sz) => new Vector3(centre.x + sx * rx, y0 + height, centre.z + sz * rz);
        // each side: corner - mid - corner along the eave, up to the ridge
        void Side(Vector3 c0, Vector3 m, Vector3 c1, Vector3 t0, Vector3 t1)
        {
            Vector3 nn = Vector3.Cross(c1 - c0, t0 - c0).normalized;
            Vector3 outward = (m - new Vector3(centre.x, m.y, centre.z)).normalized;
            if (Vector3.Dot(nn, outward + Vector3.up) < 0f) nn = -nn;
            Vector3 tm = (t0 + t1) * 0.5f;
            float w = (c1 - c0).magnitude, s = (tm - m).magnitude;
            Quad(c0, m, tm, t0, nn, col, Roof, seed, new Vector2(0, s), new Vector2(w * 0.5f, s), new Vector2(w * 0.5f, 0), new Vector2(0, 0));
            Quad(m, c1, t1, tm, nn, col, Roof, seed, new Vector2(w * 0.5f, s), new Vector2(w, s), new Vector2(w, 0), new Vector2(w * 0.5f, 0));
        }
        Side(E(-1, -1), M(0, -1), E(1, -1), T(-1, -1), T(1, -1));
        Side(E(1, -1), M(1, 0), E(1, 1), T(1, -1), T(1, 1));
        Side(E(1, 1), M(0, 1), E(-1, 1), T(1, 1), T(-1, 1));
        Side(E(-1, 1), M(-1, 0), E(-1, -1), T(-1, 1), T(-1, -1));
        Quad(T(-1, -1), T(1, -1), T(1, 1), T(-1, 1), Vector3.up, col * 0.8f, Roof, seed, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        Quad(E(-1, -1), E(1, -1), E(1, 1), E(-1, 1), Vector3.down, Rgb(30, 34, 52), Paint, seed, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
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

    // ================================================================== templates

    public static Mesh CloudDeck(float halfSize, float threshold, float seed)
    {
        var m = new LpMesh();
        var col = new Color(threshold, 0f, 0f, 0f);
        m.Quad(new Vector3(-halfSize, 0f, -halfSize), new Vector3(-halfSize, 0f, halfSize), new Vector3(halfSize, 0f, halfSize), new Vector3(halfSize, 0f, -halfSize),
               Vector3.up, col, Cloud, seed, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
        return m.Build("LpCloudDeck");
    }

    static readonly Color[] Plasters = { Rgb(226, 206, 168), Rgb(214, 178, 132), Rgb(200, 196, 184), Rgb(232, 214, 186) };
    static readonly Color[] Roofs = { Rgb(64, 92, 140), Rgb(52, 74, 116), Rgb(84, 112, 150), Rgb(118, 70, 62) };
    static readonly Color Timber = Rgb(92, 62, 46), RockCol = Rgb(170, 160, 142), Lantern = Rgb(255, 186, 92);

    /// <summary>A house: plaster walls with timber and lit windows, a pagoda roof (two storeys sometimes), lanterns at
    /// the eaves, a little balcony. Its foot at `foot`, `deep` = how far the walls run down (into the rock).</summary>
    public static void House(LpMesh m, Vector3 foot, float w, float d, float h, System.Random rng, float deep = 0.6f)
    {
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Color wall = Plasters[rng.Next(Plasters.Length)], roof = Roofs[rng.Next(Roofs.Length)];
        float seed = F(0f, 50f);
        m.Box(new Vector3(foot.x - w / 2, foot.y - deep, foot.z - d / 2), new Vector3(foot.x + w / 2, foot.y + h, foot.z + d / 2), wall, Wall, Timber, Wood, seed);
        float eave = foot.y + h;
        m.PagodaRoof(new Vector3(foot.x, eave, foot.z), w * 0.5f + 0.9f, d * 0.5f + 0.9f, F(1.4f, 2.2f), F(0.35f, 0.6f), roof, seed);
        float top = eave + 0.9f;
        if (rng.NextDouble() < 0.45)
        {
            float w2 = w * F(0.5f, 0.7f), d2 = d * F(0.5f, 0.7f), h2 = F(2f, 3f);
            m.Box(new Vector3(foot.x - w2 / 2, top - 0.3f, foot.z - d2 / 2), new Vector3(foot.x + w2 / 2, top + h2, foot.z + d2 / 2), wall, Wall, Timber, Wood, seed + 3f);
            m.PagodaRoof(new Vector3(foot.x, top + h2, foot.z), w2 * 0.5f + 0.7f, d2 * 0.5f + 0.7f, F(1.1f, 1.7f), F(0.3f, 0.5f), roof, seed + 3f);
        }
        // lanterns hanging from the eave corners
        int lan = rng.Next(1, 4);
        for (int k = 0; k < lan; k++)
        {
            float sx = rng.Next(2) == 0 ? -1f : 1f, sz = rng.Next(2) == 0 ? -1f : 1f;
            Vector3 p = new Vector3(foot.x + sx * (w * 0.5f + 0.55f), eave - 0.6f, foot.z + sz * (d * 0.5f + 0.55f));
            m.Beam(p + Vector3.up * 0.65f, p + Vector3.up * 0.3f, 0.06f, Rgb(30, 30, 40), Paint, 0f);
            m.Blob(p, new Vector3(0.32f, 0.42f, 0.32f), Lantern, Glow, F(0f, 9f), rng, 0.05f);
        }
        // a balcony of planks on one side, sometimes
        if (rng.NextDouble() < 0.5)
        {
            bool onX = rng.Next(2) == 0;
            float sgn = rng.Next(2) == 0 ? -1f : 1f;
            float by = foot.y + h * 0.35f;
            Vector3 a = onX ? new Vector3(foot.x + sgn * w / 2, by - 0.25f, foot.z - d * 0.4f) : new Vector3(foot.x - w * 0.4f, by - 0.25f, foot.z + sgn * d / 2);
            Vector3 b = onX ? new Vector3(foot.x + sgn * (w / 2 + 1.3f), by, foot.z + d * 0.4f) : new Vector3(foot.x + w * 0.4f, by, foot.z + sgn * (d / 2 + 1.3f));
            m.Box(Vector3.Min(a, b), Vector3.Max(a, b), Timber, Wood, Rgb(150, 116, 84), Wood, seed + 7f);
        }
    }

    /// <summary>A gnarled pine like the reference's: a leaning, bending trunk and flat pads of needles at its branch ends.</summary>
    public static void Pine(LpMesh m, Vector3 foot, float size, Vector3 lean, System.Random rng)
    {
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Color bark = Rgb(70, 54, 50);
        Vector3 p0 = foot;
        Vector3 dir = (Vector3.up * 1.2f + lean).normalized;
        int segs = 3;
        Vector3 p = p0;
        var tips = new List<Vector3>();
        for (int s = 0; s < segs; s++)
        {
            Vector3 q = p + dir * F(1.6f, 2.4f) * size + new Vector3(F(-0.6f, 0.6f), 0f, F(-0.6f, 0.6f)) * size;
            m.Beam(p, q, (0.5f - s * 0.12f) * size, bark, Bark, 0f);
            // a branch off each joint
            Vector3 side = new Vector3(F(-1f, 1f), F(0.1f, 0.4f), F(-1f, 1f)).normalized;
            Vector3 bEnd = q + side * F(1.4f, 2.4f) * size;
            m.Beam(q, bEnd, 0.22f * size, bark, Bark, 0f);
            tips.Add(bEnd);
            p = q;
            dir = (dir + new Vector3(F(-0.5f, 0.5f), 0.3f, F(-0.5f, 0.5f))).normalized;
        }
        tips.Add(p);
        int start = m.VertexCount;
        float seed = F(0f, 9f);
        foreach (Vector3 tp in tips)
        {
            float r = F(1.3f, 2.1f) * size;
            m.Blob(tp + Vector3.up * 0.2f * size, new Vector3(r, r * 0.38f, r * F(0.8f, 1.1f)), Color.white, Foliage, seed, rng, 0.2f);
            if (rng.NextDouble() < 0.6)
                m.Blob(tp + new Vector3(F(-0.8f, 0.8f), 0.6f, F(-0.8f, 0.8f)) * size, new Vector3(r * 0.7f, r * 0.3f, r * 0.7f), Color.white, Foliage, seed, rng, 0.2f);
        }
        m.SetAlpha(start, 0.5f);
    }

    /// <summary>A stone pillar with a village on top: a faceted spire rooted in the clouds far below, one to three houses,
    /// pines leaning off its shoulders, sometimes a house built into its flank lower down.</summary>
    public static Mesh Pillar(int seed)
    {
        var rng = new System.Random(seed * 7919 + 13);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new LpMesh();
        float r0 = F(5f, 8f);
        m.Spire(new[] { 0f, -1.2f, -5f, -12f, -24f, -45f, -90f },
                new[] { r0, r0 * 1.05f, r0 * F(0.9f, 1.15f), r0 * F(0.85f, 1.2f), r0 * F(0.95f, 1.3f), r0 * F(1f, 1.4f), r0 * 1.5f },
                9, RockCol, seed * 0.61f, rng);
        int houses = rng.Next(1, 4);
        for (int k = 0; k < houses; k++)
        {
            float a = F(0f, Mathf.PI * 2f), rr = houses == 1 ? F(0f, 1f) : F(1.5f, r0 * 0.45f);
            Vector3 foot = new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
            House(m, foot, F(3f, 4.6f), F(3f, 4.6f), F(2.4f, 3.6f), rng);
        }
        int pines = rng.Next(1, 3);
        for (int k = 0; k < pines; k++)
        {
            float a = F(0f, Mathf.PI * 2f);
            Vector3 foot = new Vector3(Mathf.Cos(a) * r0 * 0.85f, -0.2f, Mathf.Sin(a) * r0 * 0.85f);
            Pine(m, foot, F(0.8f, 1.15f), new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.9f, rng);
        }
        if (rng.NextDouble() < 0.6)
        {
            // a house clinging to the flank lower down, a pine growing out of the rock under it
            float a = F(0f, Mathf.PI * 2f), y = -F(7f, 14f);
            Vector3 foot = new Vector3(Mathf.Cos(a) * r0 * 0.95f, y, Mathf.Sin(a) * r0 * 0.95f);
            House(m, foot, F(3f, 4f), F(3f, 4f), F(2.2f, 3f), rng, 2.5f);
            Pine(m, foot + new Vector3(Mathf.Cos(a + 0.8f), 0f, Mathf.Sin(a + 0.8f)) * 2.5f + Vector3.down * 4f, 0.8f, new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * 1.4f, rng);
        }
        // moss / bushes on the top's rim
        int bushes = rng.Next(2, 5);
        for (int k = 0; k < bushes; k++)
        {
            float a = F(0f, Mathf.PI * 2f), br = F(0.8f, 1.4f);
            int s = m.VertexCount;
            m.Blob(new Vector3(Mathf.Cos(a) * r0 * 0.9f, 0.1f, Mathf.Sin(a) * r0 * 0.9f), new Vector3(br, br * 0.6f, br), Color.white, Foliage, F(0f, 9f), rng, 0.22f);
            m.SetAlpha(s, 0.3f);
        }
        return m.Build("LpPillar" + seed);
    }

    /// <summary>The reference's lamp platform: a wide plank deck on a thick dark column, two lattice towers with glowing
    /// lamps, crates, a little hut, railings.</summary>
    public static Mesh Platform(int seed)
    {
        var rng = new System.Random(seed * 3571 + 3);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new LpMesh();
        Color deck = Rgb(156, 120, 86), iron = Rgb(52, 56, 76), dark = Rgb(40, 44, 62), crate = Rgb(206, 104, 56);
        float hw = F(5f, 7f), hd = F(5f, 7f);
        m.Box(new Vector3(-hw, -1.2f, -hd), new Vector3(hw, 0f, hd), iron, Paint, deck, Wood, seed, true);
        // the column, rooted far below
        m.Spire(new[] { -1.2f, -6f, -20f, -50f, -90f }, new[] { hw * 0.55f, hw * 0.5f, hw * 0.55f, hw * 0.5f, hw * 0.6f }, 8, Rgb(70, 76, 98), seed, rng, 0.08f);
        // lattice towers
        int towers = rng.Next(1, 3);
        for (int k = 0; k < towers; k++)
        {
            Vector3 b = new Vector3(F(-hw * 0.6f, hw * 0.6f), 0f, F(-hd * 0.6f, hd * 0.6f));
            float th = F(7f, 11f), tw = 0.8f;
            for (int c4 = 0; c4 < 4; c4++)
            {
                float sx = (c4 & 1) == 0 ? -1f : 1f, sz = (c4 & 2) == 0 ? -1f : 1f;
                m.Beam(b + new Vector3(sx * tw, 0f, sz * tw), b + new Vector3(sx * tw * 0.35f, th, sz * tw * 0.35f), 0.16f, dark, Paint, 0f);
            }
            for (float y = 1.4f; y < th - 0.5f; y += 1.6f)
            {
                float s0 = Mathf.Lerp(tw, tw * 0.35f, y / th), s1 = Mathf.Lerp(tw, tw * 0.35f, (y + 1.6f) / th);
                m.Beam(b + new Vector3(-s0, y, -s0), b + new Vector3(s1, y + 1.6f, -s1), 0.08f, dark, Paint, 0f);
                m.Beam(b + new Vector3(s0, y, s0), b + new Vector3(-s1, y + 1.6f, s1), 0.08f, dark, Paint, 0f);
                m.Beam(b + new Vector3(-s0, y, -s0), b + new Vector3(s0, y, -s0), 0.08f, dark, Paint, 0f);
            }
            m.Box(b + new Vector3(-0.5f, th, -0.5f), b + new Vector3(0.5f, th + 0.25f, 0.5f), dark, Paint, dark, Paint, 0f);
            m.Blob(b + Vector3.up * (th + 0.65f), new Vector3(0.45f, 0.45f, 0.45f), Lantern, Glow, F(0f, 9f), rng, 0.04f);
        }
        // crates and a hut
        int crates = rng.Next(2, 6);
        for (int k = 0; k < crates; k++)
        {
            Vector3 p = new Vector3(F(-hw + 1f, hw - 1f), 0f, F(-hd + 1f, hd - 1f));
            float s = F(0.6f, 1.1f);
            m.Box(p + new Vector3(-s, 0f, -s), p + new Vector3(s, s * 1.4f, s), crate, Wood, Rgb(226, 140, 80), Wood, F(0f, 9f));
        }
        House(m, new Vector3(F(-hw * 0.4f, hw * 0.4f), 0f, F(-hd * 0.4f, hd * 0.4f)), F(2.6f, 3.4f), F(2.6f, 3.4f), F(2f, 2.6f), rng, 0.1f);
        // railing posts round the edge
        for (float x = -hw; x <= hw; x += 1.4f)
        {
            m.Beam(new Vector3(x, 0f, -hd), new Vector3(x, 1f, -hd), 0.1f, dark, Paint, 0f);
            m.Beam(new Vector3(x, 0f, hd), new Vector3(x, 1f, hd), 0.1f, dark, Paint, 0f);
        }
        m.Beam(new Vector3(-hw, 1f, -hd), new Vector3(hw, 1f, -hd), 0.08f, dark, Paint, 0f);
        m.Beam(new Vector3(-hw, 1f, hd), new Vector3(hw, 1f, hd), 0.08f, dark, Paint, 0f);
        return m.Build("LpPlatform" + seed);
    }

    /// <summary>A small rock ledge with a pine (a stepping stone between the pillars), rooted far below.</summary>
    public static Mesh Ledge(int seed)
    {
        var rng = new System.Random(seed * 104729 + 7);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new LpMesh();
        float r = F(2.4f, 3.8f);
        m.Spire(new[] { 0f, -1f, -4f, -12f, -40f, -90f }, new[] { r, r * 1.1f, r * 0.9f, r * 0.75f, r * 0.9f, r * 1.1f }, 7, RockCol, seed, rng, 0.25f);
        Pine(m, new Vector3(F(-0.6f, 0.6f), -0.1f, F(-0.6f, 0.6f)), F(0.9f, 1.3f), new Vector3(F(-1f, 1f), 0f, F(-1f, 1f)), rng);
        if (rng.NextDouble() < 0.5) House(m, new Vector3(F(-1f, 1f), 0f, F(-1f, 1f)), 2.6f, 2.6f, 2f, rng, 0.3f);
        return m.Build("LpLedge" + seed);
    }

    /// <summary>A flock of white birds in a loose V (each bird: a body and two wings; colour alpha = wing factor 0 body,
    /// 1 wing tip; uv.y = the bird's flap phase).</summary>
    public static Mesh Flock(int seed, int count)
    {
        var rng = new System.Random(seed * 331 + 5);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new LpMesh();
        Color white = Rgb(240, 242, 246);
        for (int i = 0; i < count; i++)
        {
            int rank = (i + 1) / 2;
            float side = (i & 1) == 0 ? 1f : -1f;
            Vector3 o = new Vector3(side * rank * F(1.3f, 1.8f), F(-0.4f, 0.4f), -rank * F(1.2f, 1.8f));
            float s = F(0.7f, 1f);
            float ph = F(0f, 6.28f);
            Color body = white; body.a = 0f;
            Color tip = white; tip.a = 1f;
            // body: a flat diamond, nose forward (+z)
            m.Quad(o + new Vector3(0f, 0f, 0.55f * s), o + new Vector3(0.12f * s, 0f, 0f), o + new Vector3(0f, 0f, -0.45f * s), o + new Vector3(-0.12f * s, 0f, 0f), Vector3.up, body, Bird, ph, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            // wings: inner edge on the body, tips out (flapped in the shader by colour alpha)
            for (int w = -1; w <= 1; w += 2)
            {
                int st = m.VertexCount;
                m.Quad(o + new Vector3(0.08f * w * s, 0f, 0.2f * s), o + new Vector3(0.9f * w * s, 0f, -0.05f * s), o + new Vector3(0.85f * w * s, 0f, -0.3f * s), o + new Vector3(0.08f * w * s, 0f, -0.15f * s), Vector3.up, body, Bird, ph, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                var cc = m.c;
                cc[st + 1] = tip; cc[st + 2] = tip;
            }
        }
        return m.Build("LpFlock" + seed);
    }
}
