using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mesh kit of "Cyber City" (CyberCheckpoint/Prop shader): vertex colour rgb = the paint or light (sRGB), a = a per-kind
/// parameter; uv = (surface kind, seed); uv2 = surface coordinates (see CyProp.shader for each kind).
/// Templates: Tower, Skyway, BillboardMast, NeonRock, HoverCar, MistDeck - built once, shared by every instance.
/// TvTree builds the corner prop for the CyberCheckpoint/TvTree shader (its own vertex encoding).
/// </summary>
public class CyMesh
{
    public const float Metal = 0f, Facade = 1f, Screen = 2f, Roof = 3f, Neon = 4f, Sign = 5f, Rock = 6f, Mist = 7f, Traffic = 8f;

    readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<Vector2> uv = new List<Vector2>(), uv2 = new List<Vector2>();
    readonly List<int> tri = new List<int>();

    public int VertexCount => v.Count;

    public static Color Rgb(int r, int g, int b, float a = 0f) => new Color(r / 255f, g / 255f, b / 255f, a);

    /// <summary>The city's neon (never red): pink, cyan, violet, amber, blue.</summary>
    public static readonly Color[] Neons = { Rgb(255, 46, 160), Rgb(34, 226, 255), Rgb(170, 90, 255), Rgb(255, 190, 60), Rgb(70, 120, 255) };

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

    /// <summary>An axis-aligned box: four walls (uv2 = distance along the wall, distance down from the top) and a top.</summary>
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
            Quad(new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z), new Vector3(max.x, min.y, max.z), new Vector3(min.x, min.y, max.z),
                 Vector3.down, wall, wallKind, seed, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
    }

    /// <summary>A box of one kind and colour on every face (neon tubes, metal parts).</summary>
    public void Solid(Vector3 min, Vector3 max, Color col, float kind, float seed = 0f, bool bottom = false) => Box(min, max, col, kind, col, kind, seed, bottom);

    /// <summary>A screen facing `normal`, centred at `centre`, `size` = (width, height); programme 0..7. Two-sided = a
    /// billboard seen from both ways (its back shows another programme).</summary>
    public void ScreenQuad(Vector3 centre, Vector3 normal, Vector2 size, int prog, float seed, bool twoSided = false)
    {
        Vector3 right = Vector3.Cross(Vector3.up, normal).normalized;
        if (right.sqrMagnitude < 0.01f) right = Vector3.right;
        Vector3 up = Vector3.Cross(normal, right).normalized;
        Vector3 r = right * (size.x * 0.5f), u = up * (size.y * 0.5f);
        var col = new Color((prog & 7) / 8f, 0f, 0f, 0f);
        // uv2.x runs left -> right as seen from the front
        Quad(centre - r - u, centre + r - u, centre + r + u, centre - r + u, normal, col, Screen, seed,
             new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f));
        if (twoSided)
        {
            var col2 = new Color(((prog + 3) & 7) / 8f, 0f, 0f, 0f);
            Vector3 back = -normal * 0.02f;
            Quad(centre - r - u + back, centre + r - u + back, centre + r + u + back, centre - r + u + back, -normal, col2, Screen, seed + 5f,
                 new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f));
        }
    }

    /// <summary>A vertical blade sign hanging from `topCentre`: `across` = its width direction, w x h, both faces lit kana.</summary>
    public void BladeSign(Vector3 topCentre, Vector3 across, float w, float h, Color neon, float seed)
    {
        across.Normalize();
        Vector3 normal = Vector3.Cross(across, Vector3.up).normalized;
        Vector3 a = topCentre - across * (w * 0.5f), b = topCentre + across * (w * 0.5f);
        Vector3 down = Vector3.down * h;
        var col = neon;
        col.a = Mathf.Clamp01(w / 8f);
        const float half = 0.09f;
        Quad(a + normal * half, b + normal * half, b + down + normal * half, a + down + normal * half, normal, col, Sign, seed,
             new Vector2(0f, 0f), new Vector2(w, 0f), new Vector2(w, h), new Vector2(0f, h));
        Quad(b - normal * half, a - normal * half, a + down - normal * half, b + down - normal * half, -normal, col, Sign, seed + 1f,
             new Vector2(0f, 0f), new Vector2(w, 0f), new Vector2(w, h), new Vector2(0f, h));
        // its edges: neon tubes
        Color tube = neon; tube.a = 0f;
        Vector3 e0 = a - normal * half, e1 = b - normal * half;
        Quad(e0, e0 + normal * (2f * half), e0 + normal * (2f * half) + down, e0 + down, -across, tube, Neon, seed, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        Quad(e1, e1 + normal * (2f * half), e1 + normal * (2f * half) + down, e1 + down, across, tube, Neon, seed, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
    }

    /// <summary>A neon tube ring round a box footprint at height y (just outside its walls).</summary>
    public void NeonRing(Vector2 half, float y, float thick, Color col)
    {
        float o = 0.06f, hx = half.x + o, hz = half.y + o, t = thick;
        Solid(new Vector3(-hx, y - t, -hz - t), new Vector3(hx, y + t, -hz + t), col, Neon);
        Solid(new Vector3(-hx, y - t, hz - t), new Vector3(hx, y + t, hz + t), col, Neon);
        Solid(new Vector3(-hx - t, y - t, -hz), new Vector3(-hx + t, y + t, hz), col, Neon);
        Solid(new Vector3(hx - t, y - t, -hz), new Vector3(hx + t, y + t, hz), col, Neon);
    }

    static readonly Vector3[] OctV = { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down };
    static readonly int[] OctT = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };

    /// <summary>A lumpy low-poly blob (an octahedron split once). `lowerStretch` pulls the underside down (a rock's root).</summary>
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
        // flat shaded: three vertices per triangle
        var pts = new Vector3[dirs.Count];
        for (int k = 0; k < dirs.Count; k++)
        {
            float r = 1f + ((float)rng.NextDouble() * 2f - 1f) * lump;
            Vector3 p = Vector3.Scale(dirs[k] * r, radii);
            if (p.y < 0f) p.y *= lowerStretch;
            pts[k] = centre + p;
        }
        for (int t = 0; t < tris.Count; t += 3)
        {
            Vector3 a = pts[tris[t]], b = pts[tris[t + 1]], cc = pts[tris[t + 2]];
            Vector3 nn = Vector3.Cross(b - a, cc - a).normalized;
            if (Vector3.Dot(nn, (a + b + cc) / 3f - centre) < 0f) { nn = -nn; Vector3 tmp = b; b = cc; cc = tmp; }
            int i0 = Add(a, nn, col, kind, seed, Vector2.zero), i1 = Add(b, nn, col, kind, seed, Vector2.zero), i2 = Add(cc, nn, col, kind, seed, Vector2.zero);
            tri.Add(i0); tri.Add(i1); tri.Add(i2);
        }
    }

    public Mesh Build(string name, Mesh into = null)
    {
        Mesh m = into != null ? into : new Mesh();
        m.Clear();
        m.name = name;
        if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        return m;
    }

    /// <summary>A mist deck: one big horizontal quad (the shader cuts the banks out of it). threshold = how much noise a
    /// spot needs to be mist (lower = thicker).</summary>
    public static Mesh MistDeck(float halfSize, float threshold, float seed)
    {
        var m = new CyMesh();
        var col = new Color(threshold, 0f, 0f, 0f);
        m.Quad(new Vector3(-halfSize, 0f, -halfSize), new Vector3(-halfSize, 0f, halfSize), new Vector3(halfSize, 0f, halfSize), new Vector3(halfSize, 0f, -halfSize),
               Vector3.up, col, Mist, seed, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
        return m.Build("CyMistDeck");
    }

    // ================================================================== the city's templates

    static readonly Color[] Bodies = { Rgb(26, 28, 58), Rgb(34, 24, 60), Rgb(20, 34, 52), Rgb(40, 36, 66), Rgb(28, 26, 40) };

    /// <summary>A tower: the roof at y = 0, the body 80 units down (rooted in the mist), a setback crown, neon bands and
    /// corner strips, giant screens and blade signs on its walls, an antenna and rooftop clutter.</summary>
    public static Mesh Tower(int seed)
    {
        var rng = new System.Random(seed * 7919 + 13);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Color Pick() => Neons[rng.Next(Neons.Length)];
        var m = new CyMesh();
        Color body = Bodies[seed % Bodies.Length], roof = Rgb(30, 30, 46), metal = Rgb(52, 50, 70);
        float w = F(7f, 11f), d = F(7f, 11f);
        const float H = 80f;
        m.Box(new Vector3(-w / 2, -H, -d / 2), new Vector3(w / 2, 0f, d / 2), body, Facade, roof, Roof, seed * 0.61f);

        // the crown: one or two setbacks
        float top = 0f;
        float cw = w, cd = d;
        int tiers = rng.Next(0, 3);
        for (int k = 0; k < tiers; k++)
        {
            cw *= F(0.55f, 0.8f); cd *= F(0.55f, 0.8f);
            float th = F(3f, 9f);
            m.Box(new Vector3(-cw / 2, top, -cd / 2), new Vector3(cw / 2, top + th, cd / 2), body, Facade, roof, Roof, seed * 0.61f + k + 1f);
            m.NeonRing(new Vector2(cw / 2, cd / 2), top + th - 0.15f, 0.07f, Pick());
            top += th;
        }
        // an antenna with a lit tip
        if (rng.NextDouble() < 0.7)
        {
            float ah = F(3f, 9f);
            m.Solid(new Vector3(-0.12f, top, -0.12f), new Vector3(0.12f, top + ah, 0.12f), metal, Metal);
            Color tip = Neons[3]; tip.a = 0.3f;
            m.Solid(new Vector3(-0.22f, top + ah, -0.22f), new Vector3(0.22f, top + ah + 0.4f, 0.22f), tip, Neon);
        }
        // rooftop units
        int units = rng.Next(1, 4);
        for (int k = 0; k < units; k++)
        {
            float ux = F(-w * 0.35f, w * 0.35f), uz = F(-d * 0.35f, d * 0.35f), us = F(0.8f, 1.6f);
            if (Mathf.Abs(ux) < cw / 2 + 0.5f && Mathf.Abs(uz) < cd / 2 + 0.5f && tiers > 0) continue;
            m.Box(new Vector3(ux - us, 0f, uz - us * 0.7f), new Vector3(ux + us, F(0.6f, 1.4f), uz + us * 0.7f), metal, Metal, Rgb(64, 62, 84), Metal, seed);
        }
        // a rooftop billboard on stilts
        if (rng.NextDouble() < 0.35)
        {
            float bw = Mathf.Min(w, d) * F(0.7f, 1f), bh = bw * 0.56f;
            bool alongX = rng.Next(2) == 0;
            Vector3 nrm = alongX ? Vector3.back : Vector3.left;
            Vector3 cpos = new Vector3(0f, 1.6f + bh * 0.5f, 0f) + (alongX ? new Vector3(0f, 0f, d * 0.3f) : new Vector3(w * 0.3f, 0f, 0f));
            Vector3 side = Vector3.Cross(Vector3.up, nrm).normalized;
            m.Solid(cpos - side * (bw * 0.35f) + new Vector3(-0.1f, -cpos.y, -0.1f), cpos - side * (bw * 0.35f) + new Vector3(0.1f, -bh * 0.5f, 0.1f), metal, Metal);
            m.Solid(cpos + side * (bw * 0.35f) + new Vector3(-0.1f, -cpos.y, -0.1f), cpos + side * (bw * 0.35f) + new Vector3(0.1f, -bh * 0.5f, 0.1f), metal, Metal);
            m.ScreenQuad(cpos, nrm, new Vector2(bw, bh), rng.Next(8), F(0f, 50f), true);
        }

        // neon bands round the body, a few storeys down
        int bands = rng.Next(1, 4);
        float y = -F(1f, 4f);
        Color bandCol = Pick();
        for (int k = 0; k < bands; k++)
        {
            m.NeonRing(new Vector2(w / 2, d / 2), y, 0.08f, bandCol);
            y -= F(4f, 12f);
        }
        // corner strips running down
        Vector2[] cornerXZ = { new Vector2(-w / 2, -d / 2), new Vector2(w / 2, -d / 2), new Vector2(w / 2, d / 2), new Vector2(-w / 2, d / 2) };
        int strips = rng.Next(0, 3);
        for (int k = 0; k < strips; k++)
        {
            Vector2 cxz = cornerXZ[rng.Next(4)];
            float len = F(10f, 40f);
            Color sc = Pick(); sc.a = rng.NextDouble() < 0.2 ? F(0.2f, 1f) : 0f;
            m.Solid(new Vector3(cxz.x - 0.1f, -len, cxz.y - 0.1f), new Vector3(cxz.x + 0.1f, -0.2f, cxz.y + 0.1f), sc, Neon);
        }

        // walls: giant screens and blade signs
        Vector3[] wn = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
        int screens = rng.Next(1, 3);
        for (int k = 0; k < screens; k++)
        {
            int f = rng.Next(4);
            float wl = (f & 1) == 0 ? w : d, off = ((f & 1) == 0 ? d : w) / 2 + 0.12f;
            float sw = Mathf.Min(wl * F(0.55f, 0.85f), 8f), sh = sw * F(0.5f, 0.75f);
            if (rng.NextDouble() < 0.3) { float tmp = sw; sw = sh * 0.9f; sh = tmp * 1.1f; }   // a tall one
            Vector3 along = Vector3.Cross(Vector3.up, wn[f]);
            Vector3 cpos = wn[f] * off + along * F(-(wl - sw) / 2, (wl - sw) / 2) + Vector3.up * -(F(1.5f, 10f) + sh / 2);
            m.ScreenQuad(cpos, wn[f], new Vector2(sw, sh), rng.Next(8), F(0f, 50f));
            // its frame tube
            Color fc = Pick();
            Vector3 r = along * (sw / 2 + 0.12f), u = Vector3.up * (sh / 2 + 0.12f);
            Vector3 out1 = AbsV(wn[f]) * 0.06f;
            m.Solid(Vector3.Min(cpos - r + u, cpos + r + u) + new Vector3(0, -0.07f, 0) - out1, Vector3.Max(cpos - r + u, cpos + r + u) + new Vector3(0, 0.07f, 0) + out1, fc, Neon);
            m.Solid(Vector3.Min(cpos - r - u, cpos + r - u) + new Vector3(0, -0.07f, 0) - out1, Vector3.Max(cpos - r - u, cpos + r - u) + new Vector3(0, 0.07f, 0) + out1, fc, Neon);
        }
        int blades = rng.Next(1, 4);
        for (int k = 0; k < blades; k++)
        {
            int f = rng.Next(4);
            float wl = (f & 1) == 0 ? w : d, off = ((f & 1) == 0 ? d : w) / 2;
            Vector3 along = Vector3.Cross(Vector3.up, wn[f]);
            float bw = F(1.1f, 1.8f), bh = F(4f, 11f);
            float at = (rng.Next(2) == 0 ? -1f : 1f) * (wl / 2 - F(0.3f, 1.2f));
            Vector3 topC = wn[f] * (off + bw * 0.5f + 0.1f) + along * at + Vector3.up * -F(0.5f, 6f);
            m.BladeSign(topC, wn[f], bw, bh, Pick(), F(0f, 50f));
        }
        return m.Build("CyTower" + seed);
    }

    static Vector3 AbsV(Vector3 a) => new Vector3(Mathf.Abs(a.x), Mathf.Abs(a.y), Mathf.Abs(a.z));

    /// <summary>A skyway (34 long, along x, deck at y = 0): lanes of traffic sliding along it, neon rails on both sides, an
    /// under-glow, piers at both ends rooted far below; some carry a hanging sign gantry.</summary>
    public static Mesh Skyway(int seed)
    {
        var rng = new System.Random(seed * 3571 + 3);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new CyMesh();
        Color deck = Rgb(30, 30, 48), metal = Rgb(48, 46, 68);
        const float half = 17f, wd = 2.3f;
        m.Box(new Vector3(-half, -1.0f, -wd), new Vector3(half, -0.02f, wd), deck, Metal, deck, Metal, seed);
        // the lanes: two directions
        Color head = Rgb(255, 246, 226, 1f), tail = Rgb(255, 60, 170, 0f);
        m.Quad(new Vector3(-half, 0f, -wd + 0.2f), new Vector3(half, 0f, -wd + 0.2f), new Vector3(half, 0f, -0.1f), new Vector3(-half, 0f, -0.1f), Vector3.up, head, Traffic, seed,
               new Vector2(0f, 0f), new Vector2(2f * half, 0f), new Vector2(2f * half, 1f), new Vector2(0f, 1f));
        m.Quad(new Vector3(-half, 0f, 0.1f), new Vector3(half, 0f, 0.1f), new Vector3(half, 0f, wd - 0.2f), new Vector3(-half, 0f, wd - 0.2f), Vector3.up, tail, Traffic, seed + 3f,
               new Vector2(0f, 0f), new Vector2(2f * half, 0f), new Vector2(2f * half, 1f), new Vector2(0f, 1f));
        // rails
        Color railA = Neons[rng.Next(Neons.Length)], railB = Neons[rng.Next(Neons.Length)];
        m.Solid(new Vector3(-half, 0.35f, -wd - 0.06f), new Vector3(half, 0.5f, -wd + 0.06f), railA, Neon);
        m.Solid(new Vector3(-half, 0.35f, wd - 0.06f), new Vector3(half, 0.5f, wd + 0.06f), railB, Neon);
        for (float x = -half + 1f; x < half; x += 4f)
        {
            m.Solid(new Vector3(x - 0.08f, 0f, -wd - 0.05f), new Vector3(x + 0.08f, 0.35f, -wd + 0.05f), metal, Metal);
            m.Solid(new Vector3(x - 0.08f, 0f, wd - 0.05f), new Vector3(x + 0.08f, 0.35f, wd + 0.05f), metal, Metal);
        }
        // under-glow
        m.Solid(new Vector3(-half, -1.08f, -wd + 0.3f), new Vector3(half, -1.0f, -wd + 0.45f), railA, Neon);
        m.Solid(new Vector3(-half, -1.08f, wd - 0.45f), new Vector3(half, -1.0f, wd - 0.3f), railB, Neon);
        // piers, rooted in the mist
        m.Box(new Vector3(-half, -60f, -wd * 0.6f), new Vector3(-half + 2.2f, -1.0f, wd * 0.6f), Rgb(30, 30, 52), Facade, deck, Metal, seed + 4);
        m.Box(new Vector3(half - 2.2f, -60f, -wd * 0.6f), new Vector3(half, -1.0f, wd * 0.6f), Rgb(30, 30, 52), Facade, deck, Metal, seed + 5);
        // a sign gantry over the lanes
        if (seed % 2 == 0)
        {
            float gx = F(-8f, 8f);
            m.Solid(new Vector3(gx - 0.12f, 0f, -wd - 0.3f), new Vector3(gx + 0.12f, 3.2f, -wd - 0.06f), metal, Metal);
            m.Solid(new Vector3(gx - 0.12f, 0f, wd + 0.06f), new Vector3(gx + 0.12f, 3.2f, wd + 0.3f), metal, Metal);
            m.Solid(new Vector3(gx - 0.15f, 3.2f, -wd - 0.3f), new Vector3(gx + 0.15f, 3.5f, wd + 0.3f), metal, Metal);
            m.ScreenQuad(new Vector3(gx - 0.2f, 2.6f, 0f), Vector3.left, new Vector2(wd * 1.6f, 1.0f), rng.Next(8), F(0f, 40f), true);
        }
        return m.Build("CySkyway" + seed);
    }

    /// <summary>A billboard mast: a lattice column rooted in the mist, a huge two-sided screen on top in a neon frame, a
    /// blade sign half-way up.</summary>
    public static Mesh BillboardMast(int seed)
    {
        var rng = new System.Random(seed * 1543 + 29);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new CyMesh();
        Color metal = Rgb(44, 42, 62);
        m.Box(new Vector3(-0.6f, -70f, -0.6f), new Vector3(0.6f, -0.5f, 0.6f), metal, Metal, metal, Metal, seed);
        for (float y = -2f; y > -40f; y -= 3f) m.Solid(new Vector3(-0.75f, y - 0.12f, -0.75f), new Vector3(0.75f, y, 0.75f), metal, Metal);
        float bw = F(9f, 13f), bh = bw * F(0.5f, 0.62f);
        Vector3 nrm = rng.Next(2) == 0 ? Vector3.back : Vector3.left;
        Vector3 side = Vector3.Cross(Vector3.up, nrm).normalized;
        Vector3 cpos = new Vector3(0f, bh * 0.5f, 0f);
        Vector3 bmin = Vector3.Min(cpos - side * (bw / 2 + 0.25f) - Vector3.up * (bh / 2 + 0.25f) - nrm * 0.25f, cpos + side * (bw / 2 + 0.25f) + Vector3.up * (bh / 2 + 0.25f) + nrm * 0.25f);
        Vector3 bmax = Vector3.Max(cpos - side * (bw / 2 + 0.25f) - Vector3.up * (bh / 2 + 0.25f) - nrm * 0.25f, cpos + side * (bw / 2 + 0.25f) + Vector3.up * (bh / 2 + 0.25f) + nrm * 0.25f);
        m.Solid(bmin, bmax, Rgb(20, 18, 32), Metal);
        int prog = rng.Next(8);
        m.ScreenQuad(cpos + nrm * 0.27f, nrm, new Vector2(bw, bh), prog, F(0f, 40f));
        m.ScreenQuad(cpos - nrm * 0.27f, -nrm, new Vector2(bw, bh), (prog + 3) & 7, F(0f, 40f) + 9f);
        Color fc = Neons[rng.Next(Neons.Length)];
        m.Solid(new Vector3(bmin.x, bmax.y, bmin.z) - new Vector3(0.05f, 0f, 0.05f), new Vector3(bmax.x, bmax.y + 0.16f, bmax.z) + new Vector3(0.05f, 0f, 0.05f), fc, Neon);
        m.Solid(new Vector3(bmin.x, bmin.y - 0.16f, bmin.z) - new Vector3(0.05f, 0f, 0.05f), new Vector3(bmax.x, bmin.y, bmax.z) + new Vector3(0.05f, 0f, 0.05f), fc, Neon);
        m.BladeSign(new Vector3(0f, -4f, 0f) + side * 1.4f, side, F(1.2f, 1.7f), F(5f, 9f), Neons[rng.Next(Neons.Length)], F(0f, 40f));
        return m.Build("CyMast" + seed);
    }

    /// <summary>A rock spire sprayed with neon art (circuit traces, glowing cracks), tapering down into the mist, with a
    /// small antenna and a cable strung with lights on top.</summary>
    public static Mesh NeonRock(int seed)
    {
        var rng = new System.Random(seed * 104729 + 7);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new CyMesh();
        float r = F(3f, 5f);
        m.Blob(new Vector3(0f, -r * 0.45f, 0f), new Vector3(r, r * 0.5f, r * F(0.8f, 1.1f)), Rgb(44, 40, 62), Rock, seed * 0.77f, rng, 0.2f, 62f / (r * 0.5f));
        m.Blob(new Vector3(F(-1f, 1f), r * 0.05f, F(-1f, 1f)), new Vector3(r * 0.45f, r * 0.35f, r * 0.45f), Rgb(52, 46, 72), Rock, seed * 0.77f + 3f, rng, 0.25f);
        Color metal = Rgb(52, 50, 70);
        float ah = F(2.5f, 5f);
        m.Solid(new Vector3(-0.1f, 0f, -0.1f), new Vector3(0.1f, ah, 0.1f), metal, Metal);
        Color tip = Neons[rng.Next(Neons.Length)]; tip.a = 0.5f;
        m.Solid(new Vector3(-0.2f, ah, -0.2f), new Vector3(0.2f, ah + 0.35f, 0.2f), tip, Neon);
        // a little sign or a screen on it
        if (rng.NextDouble() < 0.6)
            m.ScreenQuad(new Vector3(0f, 1.4f, -r * 0.35f), Vector3.back, new Vector2(2.6f, 1.6f), rng.Next(8), F(0f, 40f), true);
        else
            m.BladeSign(new Vector3(r * 0.3f, 3.2f, 0f), Vector3.right, 1.1f, 3.2f, Neons[rng.Next(Neons.Length)], F(0f, 40f));
        return m.Build("CyRock" + seed);
    }

    /// <summary>A hover car (2.6 long along +z): a wedge body, a dark canopy, head lamps in front, tail lights behind, an
    /// under-glow. variant picks the colours.</summary>
    public static Mesh HoverCar(int variant)
    {
        var m = new CyMesh();
        Color[] bodies = { Rgb(210, 214, 230), Rgb(40, 40, 60), Rgb(255, 190, 60), Rgb(60, 70, 120) };
        Color body = bodies[variant % bodies.Length], glass = Rgb(16, 18, 34), dark = Rgb(24, 22, 34);
        m.Box(new Vector3(-0.55f, 0f, -1.3f), new Vector3(0.55f, 0.36f, 1.3f), body, Metal, body, Metal, variant, true);
        m.Box(new Vector3(-0.42f, 0.36f, -0.6f), new Vector3(0.42f, 0.72f, 0.5f), glass, Metal, body, Metal, variant + 1);
        m.Solid(new Vector3(-0.7f, 0.06f, -0.9f), new Vector3(-0.55f, 0.24f, 0.9f), dark, Metal);
        m.Solid(new Vector3(0.55f, 0.06f, -0.9f), new Vector3(0.7f, 0.24f, 0.9f), dark, Metal);
        Color head = Rgb(240, 248, 255), tailC = Rgb(255, 40, 150), under = Neons[(variant + 1) % Neons.Length];
        m.Solid(new Vector3(-0.48f, 0.12f, 1.3f), new Vector3(-0.2f, 0.24f, 1.36f), head, Neon);
        m.Solid(new Vector3(0.2f, 0.12f, 1.3f), new Vector3(0.48f, 0.24f, 1.36f), head, Neon);
        m.Solid(new Vector3(-0.5f, 0.16f, -1.36f), new Vector3(0.5f, 0.26f, -1.3f), tailC, Neon);
        m.Solid(new Vector3(-0.4f, -0.08f, -1.0f), new Vector3(0.4f, 0f, 1.0f), under, Neon, 0f, true);
        return m.Build("CyCar" + variant);
    }

    // ================================================================== the corner prop: a tree of televisions

    /// <summary>The TV tree (CyberCheckpoint/TvTree), in cube units: a planter 0.9 wide, a trunk of twisted cables, a
    /// crown of old CRT sets from ~3 to 7 high, cables dangling. Vertex colour r = screen, g = set index / 16,
    /// b = 0 casing / 0.5 neon trim / 1 cable; uv = the screen's uv (screens) or how far a cable hangs (cables).</summary>
    public static Mesh TvTree(int variant)
    {
        var rng = new System.Random(variant * 7717 + 5);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var vs = new List<Vector3>(); var ns = new List<Vector3>(); var cs = new List<Color>(); var us = new List<Vector2>(); var ts = new List<int>();
        void Q(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Vector3 nn = Vector3.Cross(b - a, cc - a).normalized;
            int s = vs.Count;
            vs.Add(a); vs.Add(b); vs.Add(cc); vs.Add(d);
            for (int k = 0; k < 4; k++) { ns.Add(nn); cs.Add(col); }
            us.Add(ua); us.Add(ub); us.Add(uc); us.Add(ud);
            ts.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });   // cross(b - a, c - a) is the outward normal
        }
        // an oriented box (centre, half extents, rotation) - faces wound outward
        void OBox(Vector3 ctr, Vector3 h, Quaternion rot, Color col)
        {
            Vector3 X = rot * Vector3.right * h.x, Y = rot * Vector3.up * h.y, Z = rot * Vector3.forward * h.z;
            Vector3 P(float a, float b, float d) => ctr + X * a + Y * b + Z * d;
            Vector2 z = Vector2.zero;
            Q(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), col, z, z, z, z);       // top
            Q(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), col, z, z, z, z);   // bottom
            Q(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), col, z, z, z, z);       // +z
            Q(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), col, z, z, z, z);   // -z
            Q(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), col, z, z, z, z);       // +x
            Q(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), col, z, z, z, z);   // -x
        }
        // a cable: a thin square tube through points, hang 0..1 along it (uv.y)
        void Cable(List<Vector3> pts, float r, float hang0, float hang1)
        {
            Color col = new Color(0f, 0f, 1f, 1f);
            for (int k = 0; k + 1 < pts.Count; k++)
            {
                Vector3 a = pts[k], b = pts[k + 1];
                Vector3 dir = (b - a).normalized;
                Vector3 s1 = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized * r;
                Vector3 s2 = Vector3.Cross(dir, s1).normalized * r;
                float ha = Mathf.Lerp(hang0, hang1, k / (float)(pts.Count - 1)), hb = Mathf.Lerp(hang0, hang1, (k + 1) / (float)(pts.Count - 1));
                Vector2 ua = new Vector2(0f, ha), ub = new Vector2(0f, hb);
                Vector3[] ring = { s1, s2, -s1, -s2 };
                for (int j = 0; j < 4; j++)
                {
                    Vector3 o0 = ring[j], o1 = ring[(j + 1) & 3];
                    Q(a + o0, a + o1, b + o1, b + o0, col, ua, ua, ub, ub);
                }
            }
        }

        Color casing = new Color(0f, 0f, 0f, 1f), trim = new Color(0f, 0f, 0.5f, 1f);
        // the planter
        OBox(new Vector3(0f, 0.17f, 0f), new Vector3(0.44f, 0.17f, 0.44f), Quaternion.identity, casing);
        OBox(new Vector3(0f, 0.355f, 0f), new Vector3(0.46f, 0.025f, 0.46f), Quaternion.identity, trim);

        // the crown: CRT sets in rings, facing out
        var tops = new List<Vector3>();
        int sets = 0;
        float[] ringY = { 3.3f, 4.3f, 5.3f, 6.25f };
        int[] ringN = { 3, 4, 3, 2 };
        for (int ring = 0; ring < ringY.Length; ring++)
        {
            int cnt = ringN[ring];
            float a0 = F(0f, 360f);
            for (int k = 0; k < cnt; k++)
            {
                float ang = a0 + k * 360f / cnt + F(-18f, 18f);
                float rad = ring == 3 ? F(0.2f, 0.5f) : F(0.65f, 1.1f) * (ring == 0 ? 0.85f : 1f);
                Quaternion rot = Quaternion.Euler(F(-14f, 8f), ang, F(-10f, 10f));
                Vector3 outDir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                float hw = F(0.42f, 0.6f), hh = hw * F(0.72f, 0.82f), hd = F(0.32f, 0.4f);
                Vector3 ctr = new Vector3(0f, ringY[ring] + F(-0.15f, 0.15f), 0f) + outDir * rad;
                OBox(ctr, new Vector3(hw, hh, hd), rot, casing);
                // the back hump of the tube
                OBox(ctr - rot * Vector3.forward * (hd + 0.14f), new Vector3(hw * 0.62f, hh * 0.62f, 0.15f), rot, casing);
                // the screen, a hair proud of the front
                Vector3 X = rot * Vector3.right, Y = rot * Vector3.up, Z = rot * Vector3.forward;
                Vector3 f = ctr + Z * (hd + 0.006f);
                float sw = hw * 0.8f, sh = hh * 0.78f;
                Color sc = new Color(1f, (sets % 16) / 16f, 0f, 1f);
                // wound to face +Z; uv.x runs to the viewer's right (the set's -X)
                Q(f - X * sw - Y * sh, f + X * sw - Y * sh, f + X * sw + Y * sh, f - X * sw + Y * sh, sc,
                  new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f));
                // a knob strip under the screen? keep the face clean - the static is the show
                tops.Add(ctr - Y * hh);
                sets++;
            }
        }

        // the trunk: strands twisting up from the planter, splitting to every set
        int strands = 9;
        for (int s = 0; s < strands; s++)
        {
            float a = s * Mathf.PI * 2f / strands + F(-0.2f, 0.2f);
            float r0 = F(0.16f, 0.3f);
            Vector3 target = tops[s % tops.Count];
            var pts = new List<Vector3>();
            for (int k = 0; k <= 10; k++)
            {
                float tt = k / 10f;
                float y = Mathf.Lerp(0.36f, 3.0f, tt);
                float tw = a + tt * 2.4f;
                float rr = Mathf.Lerp(r0, 0.12f, Mathf.Sin(tt * Mathf.PI) * 0.6f);
                Vector3 p = new Vector3(Mathf.Cos(tw) * rr, y, Mathf.Sin(tw) * rr);
                pts.Add(p);
            }
            // up to its set
            Vector3 last = pts[pts.Count - 1];
            for (int k = 1; k <= 4; k++) pts.Add(Vector3.Lerp(last, target, k / 4f) + Vector3.up * Mathf.Sin(k / 4f * Mathf.PI) * 0.2f);
            Cable(pts, F(0.035f, 0.055f), 0f, 0f);
        }
        // a few extra to the higher sets
        for (int k = strands; k < tops.Count; k++)
        {
            var pts = new List<Vector3> { new Vector3(F(-0.1f, 0.1f), 2.6f, F(-0.1f, 0.1f)), Vector3.Lerp(new Vector3(0f, 3.6f, 0f), tops[k], 0.4f), tops[k] };
            Cable(pts, 0.04f, 0f, 0f);
        }
        // dangling cables under the sets
        int dangles = 14;
        for (int k = 0; k < dangles; k++)
        {
            Vector3 from = tops[rng.Next(tops.Count)] + new Vector3(F(-0.3f, 0.3f), 0f, F(-0.3f, 0.3f));
            float len = F(0.4f, 1.4f);
            var pts = new List<Vector3>();
            Vector3 drift = new Vector3(F(-0.3f, 0.3f), 0f, F(-0.3f, 0.3f));
            for (int j = 0; j <= 4; j++) { float tt = j / 4f; pts.Add(from + Vector3.down * len * tt + drift * tt * tt); }
            Cable(pts, 0.022f, 0.5f, 1f);
        }

        var mesh = new Mesh { name = "CyTvTree" + variant };
        mesh.SetVertices(vs); mesh.SetNormals(ns); mesh.SetColors(cs); mesh.SetUVs(0, us); mesh.SetTriangles(ts, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
