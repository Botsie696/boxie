using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mesh kit of the "Apocalypse" level (ApocalypseCheckpoint/Prop shader): vertex colour rgb = the paint (sRGB), a = how
/// much the wind moves the vertex; uv = (surface kind, seed); uv2 = surface coordinates in world units.
/// Kinds: 0 paint, 1 facade, 2 foliage, 3 overgrown roof, 4 bark, 5 creeper curtain, 6 rock, 7 cloud deck.
/// A facade wall's uv2.x runs from 0 at its left edge; with `art` its colour alpha holds the wall length / 32, which lets
/// the shader centre a mural on it (the wind only moves foliage and creepers, so the alpha is free on walls).
/// </summary>
public class ApMesh
{
    public const float Paint = 0f, Facade = 1f, Foliage = 2f, Roof = 3f, Bark = 4f, Creeper = 5f, Rock = 6f, Cloud = 7f;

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

    /// <summary>A box: four walls (uv2 = distance along the wall, distance down from the box's top) and a top.</summary>
    public void Box(Vector3 min, Vector3 max, Color wall, float wallKind, Color top, float topKind, float seed, bool art = false)
    {
        float h = max.y - min.y, sx = max.x - min.x, sz = max.z - min.z;
        // -z, +x, +z, -x walls, the wall coordinate running on round the box
        Vector3[] corners = { new Vector3(min.x, 0, min.z), new Vector3(max.x, 0, min.z), new Vector3(max.x, 0, max.z), new Vector3(min.x, 0, max.z) };
        Vector3[] normals = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
        float[] lens = { sx, sz, sx, sz };
        for (int k = 0; k < 4; k++)
        {
            Color wc = wall;
            wc.a = art ? Mathf.Clamp01(lens[k] / 32f) : 0f;
            Vector3 a = corners[k], b = corners[(k + 1) & 3];
            a.y = b.y = max.y;
            Vector3 a0 = a, b0 = b;
            a0.y = b0.y = min.y;
            Quad(a, b, b0, a0, normals[k], wc, wallKind, seed + k * 0.37f,
                 new Vector2(0f, 0f), new Vector2(lens[k], 0f), new Vector2(lens[k], h), new Vector2(0f, h));
        }
        Quad(new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z),
             Vector3.up, top, topKind, seed, new Vector2(min.x, min.z), new Vector2(min.x, max.z), new Vector2(max.x, max.z), new Vector2(max.x, min.z));
    }

    static readonly Vector3[] OctV = { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down };
    static readonly int[] OctT = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };

    /// <summary>A lumpy low-poly blob (an octahedron split once, every corner pushed in or out a little). `lowerStretch`
    /// pulls the underside down (a floating rock's root).</summary>
    public void Blob(Vector3 centre, Vector3 radii, Color col, float kind, float seed, System.Random rng, float lump = 0.16f, float lowerStretch = 1f)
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
            if (p.y < 0f) p.y *= lowerStretch;
            Add(centre + p, d, col, kind, seed, new Vector2(p.x, p.y));
        }
        for (int t = 0; t < tris.Count; t += 3)
        {
            int a = start + tris[t], b = start + tris[t + 1], cc = start + tris[t + 2];
            bool front = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[cc] - v[a]), n[a] + n[b] + n[cc]) > 0f;
            tri.Add(a); tri.Add(front ? b : cc); tri.Add(front ? cc : b);
        }
    }

    /// <summary>A creeper curtain hanging from `topLeft`: `across` = its width vector, hanging `len` down, facing `normal`.
    /// `scale` = the size of its leaves (1 = fine, 3 = big, for buildings). The tips sway in the wind.</summary>
    public void Curtain(Vector3 topLeft, Vector3 across, float len, Vector3 normal, float seed, float scale, int rows = 4, bool twoSided = false)
    {
        float w = across.magnitude;
        var col = new Color(Mathf.Clamp01(len / 16f), Mathf.Clamp01(scale / 8f), 0f, 0f);
        for (int r = 0; r < rows; r++)
        {
            float t0 = r / (float)rows, t1 = (r + 1) / (float)rows;
            Vector3 a = topLeft + Vector3.down * (len * t0), b = a + across;
            Vector3 d = topLeft + Vector3.down * (len * t1), e = d + across;
            int s = v.Count;
            Quad(a, b, e, d, normal, col, Creeper, seed, new Vector2(0f, len * t0), new Vector2(w, len * t0), new Vector2(w, len * t1), new Vector2(0f, len * t1));
            float a0 = Mathf.Pow(t0, 1.6f), a1 = Mathf.Pow(t1, 1.6f);
            Color c0 = col, c1 = col;
            c0.a = a0; c1.a = a1;
            c[s] = c0; c[s + 1] = c0; c[s + 2] = c1; c[s + 3] = c1;
            if (twoSided)
            {
                int s2 = v.Count;
                Quad(a, b, e, d, -normal, col, Creeper, seed, new Vector2(0f, len * t0), new Vector2(w, len * t0), new Vector2(w, len * t1), new Vector2(0f, len * t1));
                c[s2] = c0; c[s2 + 1] = c0; c[s2 + 2] = c1; c[s2 + 3] = c1;
            }
        }
    }

    /// <summary>The colour alpha (sway) of one vertex (Atlantis' blades sway more toward their tips).</summary>
    public void SetAlpha(int vertex, float a)
    {
        if (vertex < 0 || vertex >= c.Count) return;
        Color k = c[vertex]; k.a = a; c[vertex] = k;
    }

    public void SetSway(int fromVertex, float amount)
    {
        for (int i = fromVertex; i < c.Count; i++) { Color k = c[i]; k.a = amount; c[i] = k; }
    }

    public Mesh Build(string name, Mesh into = null)
    {
        Mesh m = into != null ? into : new Mesh();
        m.Clear();
        m.name = name;
        m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        Bounds b = m.bounds;
        b.Expand(1f);   // the wind moves vertices a little
        m.bounds = b;
        return m;
    }

    /// <summary>A cloud deck: one big horizontal quad (the shader cuts the cloud shapes out of it). threshold = how much
    /// noise a spot needs to be cloud (lower = thicker deck).</summary>
    public static Mesh CloudDeck(float halfSize, float threshold, float seed)
    {
        var m = new ApMesh();
        var col = new Color(threshold, 0f, 0f, 0f);
        m.Quad(new Vector3(-halfSize, 0f, -halfSize), new Vector3(-halfSize, 0f, halfSize), new Vector3(halfSize, 0f, halfSize), new Vector3(halfSize, 0f, -halfSize),
               Vector3.up, col, Cloud, seed, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
        return m.Build("ApCloudDeck");
    }

    // ================================================================== the city's templates

    /// <summary>A ruined building: the roof at y = 0, the body 80 units down (its foot is lost in the air), broken upper
    /// storeys, an overgrown roof with trees and bushes, creepers hanging down its walls.</summary>
    public static Mesh Building(int seed)
    {
        var rng = new System.Random(seed * 7919 + 13);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        Color[] walls = { Rgb(160, 82, 58), Rgb(228, 208, 174), Rgb(150, 162, 164), Rgb(208, 150, 92), Rgb(124, 70, 62) };
        Color wall = walls[seed % walls.Length];
        Color concrete = Rgb(196, 186, 166);
        float w = F(7f, 12f), d = F(7f, 12f);
        const float H = 80f;
        m.Box(new Vector3(-w / 2, -H, -d / 2), new Vector3(w / 2, 0f, d / 2), wall, Facade, concrete, Roof, seed * 0.61f, true);   // its walls may carry murals

        // the broken upper storeys: one to three stubs of wall still standing, flush with an outer wall
        int stubs = rng.Next(1, 4);
        for (int k = 0; k < stubs; k++)
        {
            float sw = w * F(0.3f, 0.65f), sd = d * F(0.3f, 0.65f), sh = F(2.5f, 11f);
            float x0 = rng.Next(2) == 0 ? -w / 2 : w / 2 - sw, z0 = rng.Next(2) == 0 ? -d / 2 : d / 2 - sd;
            m.Box(new Vector3(x0, 0f, z0), new Vector3(x0 + sw, sh, z0 + sd), wall, Facade, concrete, Roof, seed * 0.61f + k + 1f);
            if (rng.NextDouble() < 0.6) Tree(m, new Vector3(x0 + sw / 2, sh, z0 + sd / 2), F(0.7f, 1f), rng);
        }
        // trees and bushes on the roof
        int trees = rng.Next(1, 3);
        for (int k = 0; k < trees; k++) Tree(m, new Vector3(F(-w * 0.35f, w * 0.35f), 0f, F(-d * 0.35f, d * 0.35f)), F(0.9f, 1.5f), rng);
        int bushes = rng.Next(3, 7);
        for (int k = 0; k < bushes; k++)
        {
            bool onX = rng.Next(2) == 0;
            float side = rng.Next(2) == 0 ? -1f : 1f;
            Vector3 p = onX ? new Vector3(side * w / 2, 0.2f, F(-d / 2, d / 2)) : new Vector3(F(-w / 2, w / 2), 0.2f, side * d / 2);
            float r = F(0.8f, 1.7f);
            int s = m.VertexCount;
            m.Blob(p, new Vector3(r, r * 0.75f, r), Color.white, Foliage, F(0f, 9f), rng, 0.22f);
            m.SetSway(s, 0.4f);
        }
        // creepers down the walls
        Vector3[] wn = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
        for (int k = 0; k < 4; k++)
        {
            int cur = rng.Next(0, 3);
            float wl = (k & 1) == 0 ? w : d;
            for (int j = 0; j < cur; j++)
            {
                float cw = F(2.2f, 5f), cl = F(4f, 15f);
                float at = F(-wl / 2, wl / 2 - cw);
                Vector3 along = Vector3.Cross(Vector3.up, wn[k]);
                Vector3 edge = wn[k] * (((k & 1) == 0 ? d : w) / 2 + 0.08f);
                m.Curtain(edge + along * at + Vector3.up * 0.3f, along * cw, cl, wn[k], F(0f, 50f), 3f, 4);
            }
        }
        return m.Build("ApBuilding" + seed);
    }

    /// <summary>A tree: a leaning trunk and a crown of three or four lumps.</summary>
    public static void Tree(ApMesh m, Vector3 foot, float size, System.Random rng)
    {
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        float h = F(2.6f, 4.2f) * size, t = 0.28f * size;
        Vector3 lean = new Vector3(F(-0.5f, 0.5f), 0f, F(-0.5f, 0.5f)) * size;
        Color bark = Rgb(104, 72, 50);
        Vector3 top = foot + Vector3.up * h + lean;
        // the trunk: a four-sided leaning post
        Vector3[] ring = { new Vector3(-t, 0, -t), new Vector3(t, 0, -t), new Vector3(t, 0, t), new Vector3(-t, 0, t) };
        Vector3[] nn = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
        for (int k = 0; k < 4; k++)
        {
            Vector3 a = foot + ring[k], b = foot + ring[(k + 1) & 3];
            Vector3 a1 = top + ring[k] * 0.6f, b1 = top + ring[(k + 1) & 3] * 0.6f;
            m.Quad(a1, b1, b, a, nn[k], bark, Bark, 0f, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }
        int lumps = rng.Next(3, 5);
        int s = m.VertexCount;
        float seed = F(0f, 9f);
        for (int k = 0; k < lumps; k++)
        {
            float r = F(1.3f, 2.3f) * size;
            Vector3 off = k == 0 ? Vector3.zero : new Vector3(F(-1.4f, 1.4f), F(-0.5f, 1.1f), F(-1.4f, 1.4f)) * size;
            m.Blob(top + off + Vector3.up * r * 0.4f, new Vector3(r, r * 0.8f, r), Color.white, Foliage, seed, rng, 0.2f);
        }
        m.SetSway(s, 1f);
    }

    /// <summary>A rock spire: grass and a tree on top, tapering down into the mist (never a floating base).</summary>
    public static Mesh FloatingRock(int seed)
    {
        var rng = new System.Random(seed * 104729 + 7);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        float r = F(3.2f, 5.2f);
        m.Blob(new Vector3(0f, -r * 0.45f, 0f), new Vector3(r, r * 0.5f, r * F(0.8f, 1.1f)), Rgb(158, 146, 136), Rock, seed * 0.77f, rng, 0.2f, 62f / (r * 0.5f));   // a spire: its tip is below -50, so the shader roots it in the mist
        Tree(m, new Vector3(F(-1f, 1f), -0.1f, F(-1f, 1f)), F(0.8f, 1.2f), rng);
        int bushes = rng.Next(2, 5);
        for (int k = 0; k < bushes; k++)
        {
            float a = F(0f, Mathf.PI * 2f), br = F(0.7f, 1.2f);
            int s = m.VertexCount;
            m.Blob(new Vector3(Mathf.Cos(a) * r * 0.8f, -r * 0.3f, Mathf.Sin(a) * r * 0.8f), new Vector3(br, br * 0.7f, br), Color.white, Foliage, F(0f, 9f), rng, 0.22f);
            m.SetSway(s, 0.4f);
        }
        return m.Build("ApRock" + seed);
    }
}
