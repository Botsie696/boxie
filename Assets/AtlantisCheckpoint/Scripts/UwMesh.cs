using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mesh kit of "Atlantis" (AtlantisCheckpoint/Prop shader), built on the ApMesh builder (vertex colour rgb = the colour,
/// a = sway; uv = (kind, seed); uv2 = surface coordinates). Kinds (UwProp): 0 paint, 1 Atlantean stone, 2 kelp / weed,
/// 3 coral, 4 reef rock, 5 kelp ribbon curtain, 6 car paint, 7 glow, 8 habitat hull, 9 glass dome (garden inside).
/// City pieces stand with their top near y = 0 and their foot at y = -80 (the shader roots it far below the runner).
/// </summary>
public static class UwMesh
{
    public const float Paint = 0f, Stone = 1f, Weed = 2f, Coral = 3f, Rock = 4f, Ribbon = 5f, Car = 6f, Glow = 7f;

    static Color C(int r, int g, int b, float a = 0f) => ApMesh.Rgb(r, g, b, a);

    static readonly Color[] CoralCols =
    {
        C(255, 108, 72), C(255, 160, 56), C(255, 214, 72), C(214, 86, 196), C(132, 90, 222), C(72, 206, 120), C(255, 128, 150), C(90, 170, 255),
    };

    public static Color CoralColor(System.Random rng) => CoralCols[rng.Next(CoralCols.Length)];

    // ------------------------------------------------------------------ primitives

    /// <summary>A square prism from a to b (radius r at a, r * taper at b) with a cap at b - a coral branch, a column, a stalk.</summary>
    public static void Prism(ApMesh m, Vector3 a, Vector3 b, float r, float taper, Color col, float kind, float seed, float swayA = -1f, float swayB = -1f)
    {
        int first = m.VertexCount;
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-6f) return;
        Vector3 f = d.normalized;
        Vector3 s = Vector3.Cross(f, Mathf.Abs(f.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 u = Vector3.Cross(s, f).normalized;
        Vector3[] ra = new Vector3[4], rb = new Vector3[4];
        for (int k = 0; k < 4; k++)
        {
            float ang = (k * 90f + 45f) * Mathf.Deg2Rad;
            Vector3 o = s * Mathf.Cos(ang) + u * Mathf.Sin(ang);
            ra[k] = a + o * r;
            rb[k] = b + o * r * taper;
        }
        float len = d.magnitude;
        for (int k = 0; k < 4; k++)
        {
            int k1 = (k + 1) & 3;
            Vector3 nrm = Vector3.Cross(rb[k] - ra[k], ra[k1] - ra[k]).normalized;
            if (Vector3.Dot(nrm, (ra[k] + ra[k1]) * 0.5f - a) < 0f) nrm = -nrm;
            m.Quad(ra[k], ra[k1], rb[k1], rb[k], nrm, col, kind, seed,
                   new Vector2(k, len), new Vector2(k + 1, len), new Vector2(k + 1, 0f), new Vector2(k, 0f));
        }
        m.Quad(rb[0], rb[1], rb[2], rb[3], f, col, kind, seed, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        if (swayA < 0f) return;
        for (int k = 0; k < 4; k++) SetAlpha(m, first + k * 4, swayA, swayA, swayB, swayB);
        SetAlpha(m, first + 16, swayB, swayB, swayB, swayB);
    }

    /// <summary>A thin blade (both faces) from `root` up along `dir`, `w` wide, bending with the current at its tip.</summary>
    public static void Blade(ApMesh m, Vector3 root, Vector3 dir, float len, float w, Vector3 across, Color col, float seed, float baseSway = 0f)
    {
        int segs = 4;
        Vector3 side = across.normalized * w * 0.5f;
        Vector3 nrm = Vector3.Cross(across, dir).normalized;
        for (int k = 0; k < segs; k++)
        {
            float t0 = k / (float)segs, t1 = (k + 1) / (float)segs;
            float w0 = 1f - t0 * 0.7f, w1 = 1f - t1 * 0.7f;
            Vector3 p0 = root + dir * (len * t0) + nrm * (Mathf.Sin(t0 * 3f + seed) * len * 0.06f);
            Vector3 p1 = root + dir * (len * t1) + nrm * (Mathf.Sin(t1 * 3f + seed) * len * 0.06f);
            Color c0 = col, c1 = col;
            c0.a = Mathf.Clamp01(baseSway + t0 * t0); c1.a = Mathf.Clamp01(baseSway + t1 * t1);
            foreach (float sg in new[] { 1f, -1f })
            {
                int s = m.VertexCount;
                m.Quad(p0 - side * w0, p0 + side * w0, p1 + side * w1, p1 - side * w1, nrm * sg, col, Weed, seed,
                       new Vector2(0f, t0 * len), new Vector2(w, t0 * len), new Vector2(w, t1 * len), new Vector2(0f, t1 * len));
                SetAlpha(m, s, c0.a, c0.a, c1.a, c1.a);
            }
        }
    }

    static void SetAlpha(ApMesh m, int s, float a0, float a1, float a2, float a3)
    {
        m.SetAlpha(s, a0); m.SetAlpha(s + 1, a1); m.SetAlpha(s + 2, a2); m.SetAlpha(s + 3, a3);
    }

    /// <summary>A branching coral: a stalk splitting two or three ways, `depth` times, thinning toward the tips (which sway).</summary>
    public static void Branch(ApMesh m, Vector3 a, Vector3 dir, float len, float r, int depth, Color col, System.Random rng, float seed)
    {
        Vector3 b = a + dir * len;
        int s = m.VertexCount;
        Prism(m, a, b, r, depth == 0 ? 0.35f : 0.75f, col, Coral, seed);
        if (depth <= 0) { m.Blob(b, Vector3.one * r * 1.1f, col, Coral, seed, rng, 0.2f); m.SetSway(s, 1f); return; }   // alpha = lit tips (coral never sways)
        m.SetSway(s, 0.2f);
        int kids = rng.Next(2, 4);
        for (int k = 0; k < kids; k++)
        {
            Vector3 nd = (dir + new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.4f, (float)rng.NextDouble() - 0.5f) * 1.3f).normalized;
            if (nd.y < 0.15f) nd.y = 0.15f;
            Branch(m, b, nd.normalized, len * (0.62f + (float)rng.NextDouble() * 0.2f), r * 0.72f, depth - 1, col, rng, seed + k);
        }
    }

    /// <summary>A sea fan: a flat lacy disc on a short stem (the shader's polyp net makes the lace).</summary>
    public static void Fan(ApMesh m, Vector3 foot, float size, Color col, System.Random rng, float seed)
    {
        float yaw = (float)rng.NextDouble() * 360f;
        Vector3 across = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        Vector3 nrm = Vector3.Cross(across, Vector3.up);
        Prism(m, foot, foot + Vector3.up * size * 0.3f, size * 0.05f, 0.6f, col * 0.7f, Coral, seed);
        int rays = 7;
        Vector3 c0 = foot + Vector3.up * size * 0.3f;
        for (int k = 0; k < rays; k++)
        {
            float a = Mathf.Lerp(-70f, 70f, k / (float)(rays - 1)) * Mathf.Deg2Rad;
            float a1 = Mathf.Lerp(-70f, 70f, (k + 1) / (float)(rays - 1)) * Mathf.Deg2Rad;
            if (k == rays - 1) break;
            Vector3 p0 = c0 + (across * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a)) * size;
            Vector3 p1 = c0 + (across * Mathf.Sin(a1) + Vector3.up * Mathf.Cos(a1)) * size;
            foreach (float sg in new[] { 1f, -1f })
            {
                int s = m.VertexCount;
                m.Quad(c0, c0, p1, p0, nrm * sg, col, Coral, seed, Vector2.zero, Vector2.zero, Vector2.one, Vector2.up);
                SetAlpha(m, s, 0f, 0f, 0.6f, 0.6f);
            }
        }
    }

    // ------------------------------------------------------------------ the city

    /// <summary>An Atlantean tower: a stone shaft (foot at -80), carved tiers, a colonnade round a drum, a verdigris dome with
    /// a glowing orb on its spire; kelp and coral taking its ledges.</summary>
    public static Mesh Tower(int seed)
    {
        var rng = new System.Random(seed * 7919 + 11);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        Color stone = seed % 3 == 0 ? C(170, 182, 190) : seed % 3 == 1 ? C(196, 178, 146) : C(150, 168, 186);
        Color trim = C(214, 186, 110), copper = C(66, 168, 150), dark = C(40, 60, 76);
        float hw = F(3.2f, 4.6f);
        float h0 = F(-6f, 2f);
        m.Box(new Vector3(-hw, -80f, -hw), new Vector3(hw, h0, hw), stone, Stone, stone, Stone, seed);
        // a carved cornice
        m.Box(new Vector3(-hw - 0.4f, h0, -hw - 0.4f), new Vector3(hw + 0.4f, h0 + 0.6f, hw + 0.4f), trim, Paint, stone, Stone, seed + 1);
        float y = h0 + 0.6f;
        int tiers = rng.Next(1, 3);
        float w = hw * 0.78f;
        for (int k = 0; k < tiers; k++)
        {
            float th = F(3f, 6f);
            m.Box(new Vector3(-w, y, -w), new Vector3(w, y + th, w), stone, Stone, stone, Stone, seed + 2 + k);
            m.Box(new Vector3(-w - 0.3f, y + th, -w - 0.3f), new Vector3(w + 0.3f, y + th + 0.45f, w + 0.3f), trim, Paint, stone, Stone, seed + 5 + k);
            y += th + 0.45f;
            w *= 0.78f;
        }
        // the colonnade round a drum
        float dr = w * 0.7f, ch = F(2.6f, 3.6f);
        m.Box(new Vector3(-dr, y, -dr), new Vector3(dr, y + ch, dr), dark, Paint, dark, Paint, seed + 9);
        int cols = 8;
        for (int k = 0; k < cols; k++)
        {
            float a = k * Mathf.PI * 2f / cols;
            Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (w * 0.98f);
            Prism(m, new Vector3(p.x, y, p.z), new Vector3(p.x, y + ch, p.z), 0.28f, 1f, stone, Paint, seed + k);
        }
        m.Box(new Vector3(-w * 1.05f, y + ch, -w * 1.05f), new Vector3(w * 1.05f, y + ch + 0.5f, w * 1.05f), trim, Paint, stone, Stone, seed + 12);
        y += ch + 0.5f;
        // the dome, its spire and the glowing orb
        m.Blob(new Vector3(0f, y, 0f), new Vector3(w * 0.95f, w * 0.85f, w * 0.95f), copper, Paint, seed + 13, rng, 0.04f, 0.05f);
        Prism(m, new Vector3(0f, y + w * 0.8f, 0f), new Vector3(0f, y + w * 0.8f + F(1.5f, 3f), 0f), 0.16f, 0.4f, trim, Paint, seed + 14);
        m.Blob(new Vector3(0f, y + w * 0.8f + 3.2f, 0f), Vector3.one * 0.45f, seed % 2 == 0 ? C(120, 255, 236) : C(255, 206, 120), Glow, seed, rng, 0.05f);
        // kelp on the cornice, coral heads on the ledges
        int weeds = rng.Next(3, 7);
        for (int k = 0; k < weeds; k++)
        {
            float a = F(0f, 6.28f);
            Vector3 root = new Vector3(Mathf.Cos(a) * hw, h0 + 0.6f, Mathf.Sin(a) * hw);
            Blade(m, root, (Vector3.up + new Vector3(F(-0.3f, 0.3f), 0f, F(-0.3f, 0.3f))).normalized, F(3f, 8f), F(0.35f, 0.6f), new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)), C(60, 150, 90), F(0f, 9f));
        }
        int heads = rng.Next(2, 6);
        for (int k = 0; k < heads; k++)
        {
            float a = F(0f, 6.28f);
            Color cc = CoralColor(rng);
            Vector3 p = new Vector3(Mathf.Cos(a) * hw * 0.9f, h0 + 0.6f, Mathf.Sin(a) * hw * 0.9f);
            if (rng.NextDouble() < 0.5) m.Blob(p, new Vector3(F(0.6f, 1.2f), F(0.4f, 0.8f), F(0.6f, 1.2f)), cc, Coral, seed + k, rng, 0.2f);
            else Branch(m, p, Vector3.up, F(0.8f, 1.4f), 0.14f, 2, cc, rng, seed + k);
        }
        // kelp ribbons down the walls
        for (int k = 0; k < 3; k++)
        {
            int side = rng.Next(4);
            Vector3 nrm = side == 0 ? Vector3.back : side == 1 ? Vector3.right : side == 2 ? Vector3.forward : Vector3.left;
            Vector3 along = Vector3.Cross(Vector3.up, nrm);
            Vector3 tl = nrm * (hw + 0.08f) - along * F(-hw * 0.6f, hw * 0.4f) + Vector3.up * (h0 - 0.1f);
            m.Curtain(tl, along * F(1.5f, 3.5f), F(4f, 14f), nrm, F(0f, 60f), 3f, 4, true);
        }
        return m.Build("UwTower" + seed);
    }

    /// <summary>A stone arch bridge (34 long along x, deck at y = 0): piers into the deep, arches between them, lamps along the
    /// parapet, kelp ribbons hanging from it.</summary>
    public static Mesh Bridge(int seed)
    {
        var rng = new System.Random(seed * 4513 + 7);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        Color stone = C(176, 186, 190), trim = C(214, 186, 110), pier = C(150, 166, 176);
        const float half = 17f, wd = 2.2f;
        m.Box(new Vector3(-half, -1.2f, -wd), new Vector3(half, 0f, wd), stone, Stone, C(150, 150, 140), Paint, seed);
        for (int sg = -1; sg <= 1; sg += 2)
            m.Box(new Vector3(-half, 0f, sg * wd - 0.22f), new Vector3(half, 0.8f, sg * wd + 0.22f), trim, Paint, trim, Paint, seed + 1);
        // piers and the arches between them
        float[] px = { -half + 1.4f, -5.6f, 5.6f, half - 1.4f };
        foreach (float x in px) m.Box(new Vector3(x - 1.3f, -80f, -wd * 0.8f), new Vector3(x + 1.3f, -1.2f, wd * 0.8f), pier, Stone, pier, Stone, seed + 2);
        for (int k = 0; k + 1 < px.Length; k++)
        {
            float x0 = px[k] + 1.3f, x1 = px[k + 1] - 1.3f, r = (x1 - x0) * 0.5f, cx = (x0 + x1) * 0.5f;
            int segs = 8;
            for (int s = 0; s < segs; s++)
            {
                float a0 = Mathf.PI * s / segs, a1 = Mathf.PI * (s + 1) / segs;
                Vector3 p0 = new Vector3(cx - Mathf.Cos(a0) * r, -1.2f - r * 0.9f + Mathf.Sin(a0) * r * 0.9f, 0f);
                Vector3 p1 = new Vector3(cx - Mathf.Cos(a1) * r, -1.2f - r * 0.9f + Mathf.Sin(a1) * r * 0.9f, 0f);
                for (int sg = -1; sg <= 1; sg += 2)
                    Prism(m, p0 + Vector3.forward * sg * wd * 0.6f, p1 + Vector3.forward * sg * wd * 0.6f, 0.45f, 1f, pier, Paint, seed + s);
            }
        }
        // lamps on the parapet
        for (float x = -half + 3f; x < half - 2f; x += F(5f, 8f))
            for (int sg = -1; sg <= 1; sg += 2)
            {
                Prism(m, new Vector3(x, 0.8f, sg * wd), new Vector3(x, 2.6f, sg * wd), 0.1f, 1f, C(60, 70, 80), Paint, seed);
                m.Blob(new Vector3(x, 2.85f, sg * wd), Vector3.one * 0.32f, C(120, 255, 236), Glow, seed, rng, 0.05f);
            }
        // kelp ribbons under both sides, a few long
        for (int sg = -1; sg <= 1; sg += 2)
        {
            int n = rng.Next(3, 6);
            for (int k = 0; k < n; k++)
            {
                float cw = F(2f, 5f), at = F(-half, half - cw);
                m.Curtain(new Vector3(at, -0.4f, sg * (wd + 0.1f)), Vector3.right * cw, rng.NextDouble() < 0.3 ? F(8f, 15f) : F(2.5f, 7f), new Vector3(0f, 0f, sg), F(0f, 50f), 3f, 4, true);
            }
        }
        // coral on the deck edges
        int heads = rng.Next(2, 5);
        for (int k = 0; k < heads; k++)
            m.Blob(new Vector3(F(-half, half), 0.8f, (rng.Next(2) * 2 - 1) * wd), new Vector3(F(0.4f, 0.8f), F(0.3f, 0.6f), F(0.4f, 0.8f)), CoralColor(rng), Coral, seed + k, rng, 0.2f);
        return m.Build("UwBridge" + seed);
    }

    /// <summary>A coral garden on a reef pillar (top near y = 0, foot at -80): branching coral, sea fans, brain coral, tube
    /// sponges, anemones and sea grass - the reference's colours.</summary>
    public static Mesh Garden(int seed)
    {
        var rng = new System.Random(seed * 2971 + 5);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        float r = F(3.5f, 6f);
        Color rock = C(44, 66, 88);
        m.Box(new Vector3(-r * 0.75f, -80f, -r * 0.75f), new Vector3(r * 0.75f, -1.2f, r * 0.75f), rock, Rock, rock, Rock, seed);
        m.Blob(new Vector3(0f, -0.6f, 0f), new Vector3(r, 1.6f, r), rock, Rock, seed, rng, 0.22f, 1.6f);
        int items = rng.Next(6, 11);
        for (int k = 0; k < items; k++)
        {
            float a = F(0f, 6.28f), d = F(0f, r * 0.85f);
            Vector3 p = new Vector3(Mathf.Cos(a) * d, 0.6f, Mathf.Sin(a) * d);
            Color cc = CoralColor(rng);
            double pick = rng.NextDouble();
            if (pick < 0.3) Branch(m, p, Vector3.up, F(1.1f, 2f), F(0.18f, 0.26f), 3, cc, rng, seed + k);
            else if (pick < 0.48) Fan(m, p, F(1.8f, 3.2f), cc, rng, seed + k);
            else if (pick < 0.62) m.Blob(p + Vector3.up * 0.3f, new Vector3(F(0.8f, 1.5f), F(0.6f, 1f), F(0.8f, 1.5f)), cc, Coral, seed + k, rng, 0.18f);
            else if (pick < 0.76)
            {
                int tubes = rng.Next(3, 6);
                for (int i = 0; i < tubes; i++)
                {
                    Vector3 q = p + new Vector3(F(-0.6f, 0.6f), 0f, F(-0.6f, 0.6f));
                    int s = m.VertexCount;
                    Prism(m, q, q + Vector3.up * F(0.8f, 2.2f), F(0.18f, 0.3f), 1.15f, cc, Coral, seed + i);
                    m.SetSway(s, 0.15f);
                }
            }
            else if (pick < 0.88)
            {
                // an anemone: a tuft of short swaying arms round a disc
                Color ac = rng.NextDouble() < 0.5 ? C(255, 140, 200) : C(150, 255, 210);
                for (int i = 0; i < 9; i++)
                {
                    float aa = i * 0.7f;
                    Vector3 dir = (Vector3.up + new Vector3(Mathf.Cos(aa), 0f, Mathf.Sin(aa)) * 0.6f).normalized;
                    Blade(m, p, dir, F(0.7f, 1.1f), 0.16f, new Vector3(-Mathf.Sin(aa), 0f, Mathf.Cos(aa)), ac, F(0f, 9f));
                }
            }
            else
            {
                for (int i = 0; i < 4; i++)
                    Blade(m, p + new Vector3(F(-0.5f, 0.5f), 0f, F(-0.5f, 0.5f)), (Vector3.up + new Vector3(F(-0.2f, 0.2f), 0f, F(-0.2f, 0.2f))).normalized, F(1.5f, 3.5f), F(0.25f, 0.45f), Vector3.right, C(70, 160, 90), F(0f, 9f));
            }
        }
        return m.Build("UwGarden" + seed);
    }

    public const float Hull = 8f, GlassDome = 9f;

    /// <summary>A vertical cylinder wall (no caps) from y0 to y1 round `c`: uv2 = (distance round, distance down from y1).</summary>
    public static void Cylinder(ApMesh m, Vector3 c, float r, float y0, float y1, int sides, Color col, float kind, float seed)
    {
        float circ = 2f * Mathf.PI * r;
        for (int s = 0; s < sides; s++)
        {
            float a0 = s * Mathf.PI * 2f / sides, a1 = (s + 1) * Mathf.PI * 2f / sides;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Vector3 nrm = (d0 + d1).normalized;
            float u0 = circ * s / sides, u1 = circ * (s + 1) / sides, h = y1 - y0;
            m.Quad(c + d0 * r + Vector3.up * y1, c + d1 * r + Vector3.up * y1, c + d1 * r + Vector3.up * y0, c + d0 * r + Vector3.up * y0, nrm, col, kind, seed,
                   new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, h), new Vector2(u0, h));
        }
    }

    /// <summary>A flat ring / disc (a ledge, a band's top): from radius r0 to r1 at height y, facing up.</summary>
    public static void Ring(ApMesh m, Vector3 c, float r0, float r1, float y, int sides, Color col, float kind, float seed)
    {
        for (int s = 0; s < sides; s++)
        {
            float a0 = s * Mathf.PI * 2f / sides, a1 = (s + 1) * Mathf.PI * 2f / sides;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Vector3 p = c + Vector3.up * y;
            m.Quad(p + d0 * r0, p + d1 * r0, p + d1 * r1, p + d0 * r1, Vector3.up, col, kind, seed,
                   new Vector2(d0.x * r0, d0.z * r0), new Vector2(d1.x * r0, d1.z * r0), new Vector2(d1.x * r1, d1.z * r1), new Vector2(d0.x * r1, d0.z * r1));
        }
    }

    /// <summary>A dome (upper hemisphere, squashed by `tall`) on a ring of radius r at height y: uv2 = (angle 0..1, height 0..1).</summary>
    public static void Dome(ApMesh m, Vector3 c, float r, float y, float tall, int sides, int rings, Color col, float kind, float seed)
    {
        for (int k = 0; k < rings; k++)
        {
            float l0 = k * Mathf.PI * 0.5f / rings, l1 = (k + 1) * Mathf.PI * 0.5f / rings;
            for (int s = 0; s < sides; s++)
            {
                float a0 = s * Mathf.PI * 2f / sides, a1 = (s + 1) * Mathf.PI * 2f / sides;
                Vector3 P(float a, float l) => c + new Vector3(Mathf.Cos(a) * Mathf.Cos(l) * r, y + Mathf.Sin(l) * r * tall, Mathf.Sin(a) * Mathf.Cos(l) * r);
                Vector3 nrm = new Vector3(Mathf.Cos((a0 + a1) * 0.5f) * Mathf.Cos((l0 + l1) * 0.5f), Mathf.Sin((l0 + l1) * 0.5f) / Mathf.Max(tall, 0.2f), Mathf.Sin((a0 + a1) * 0.5f) * Mathf.Cos((l0 + l1) * 0.5f)).normalized;
                m.Quad(P(a0, l0), P(a1, l0), P(a1, l1), P(a0, l1), nrm, col, kind, seed,
                       new Vector2(s / (float)sides, k / (float)rings), new Vector2((s + 1) / (float)sides, k / (float)rings),
                       new Vector2((s + 1) / (float)sides, (k + 1) / (float)rings), new Vector2(s / (float)sides, (k + 1) / (float)rings));
            }
        }
    }

    /// <summary>A round tube from a to b (portholes, the entrance tunnel, pipes), its end capped with `capCol` / `capKind`.</summary>
    public static void Tube(ApMesh m, Vector3 a, Vector3 b, float r, int sides, Color col, float kind, Color capCol, float capKind, float seed)
    {
        Vector3 f = (b - a).normalized;
        Vector3 s1 = Vector3.Cross(f, Mathf.Abs(f.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 s2 = Vector3.Cross(s1, f);
        float len = (b - a).magnitude;
        for (int s = 0; s < sides; s++)
        {
            float a0 = s * Mathf.PI * 2f / sides, a1 = (s + 1) * Mathf.PI * 2f / sides;
            Vector3 d0 = s1 * Mathf.Cos(a0) + s2 * Mathf.Sin(a0), d1 = s1 * Mathf.Cos(a1) + s2 * Mathf.Sin(a1);
            m.Quad(a + d0 * r, a + d1 * r, b + d1 * r, b + d0 * r, (d0 + d1).normalized, col, kind, seed,
                   new Vector2(r * a0, len), new Vector2(r * a1, len), new Vector2(r * a1, 0f), new Vector2(r * a0, 0f));
            m.Quad(b, b, b + d1 * r * 0.999f, b + d0 * r * 0.999f, f, capCol, capKind, seed,
                   Vector2.zero, Vector2.zero, new Vector2(d1.x, d1.y), new Vector2(d0.x, d0.y));
        }
    }

    /// <summary>A porthole on a cylinder of radius R at angle `ang` (radians) and height y: a thick rim and a glowing window.</summary>
    static void Porthole(ApMesh m, Vector3 c, float R, float ang, float y, float r, Color rim, Color glow, float seed)
    {
        Vector3 d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
        Vector3 p = c + d * (R - 0.1f) + Vector3.up * y;
        Tube(m, p, p + d * 0.42f, r * 1.25f, 12, rim, Hull, rim, Hull, seed);
        Tube(m, p + d * 0.3f, p + d * 0.48f, r, 12, rim, Hull, glow, Glow, seed);
    }

    /// <summary>An UNDERWATER HABITAT after the user's reference (cartoon sci-fi: teal riveted hull cylinders, glass domes
    /// with gardens glowing inside, round amber portholes, a big round entrance with a stair, side pods, pipes, a red band,
    /// coral beds on a ledge). Top near y = 0..12, foot at -80.</summary>
    public static Mesh Habitat(int seed)
    {
        var rng = new System.Random(seed * 9241 + 29);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        Color hull = seed % 2 == 0 ? C(72, 150, 170) : C(62, 132, 160), band = C(36, 84, 108), red = C(160, 66, 70), glass = C(90, 230, 210), amber = C(255, 176, 104);
        Vector3 o = Vector3.zero;
        float R = F(4.2f, 5.6f), top = F(0f, 4f);
        const int S = 20;
        Cylinder(m, o, R, -80f, top, S, hull, Hull, seed);
        // bands: dark rings sticking out a little, one maroon band under the dome
        for (float y = top - 3.6f; y > top - 16f; y -= F(3.2f, 4.6f))
        {
            Cylinder(m, o, R + 0.18f, y - 0.35f, y, S, band, Hull, seed + 1);
            Ring(m, o, R, R + 0.18f, y, S, band, Hull, seed + 1);
        }
        Cylinder(m, o, R + 0.12f, top - 0.9f, top - 0.3f, S, red, Hull, seed + 2);
        Cylinder(m, o, R + 0.35f, top - 0.3f, top + 0.2f, S, band, Hull, seed + 3);
        Ring(m, o, 0f, R + 0.35f, top + 0.2f, S, band, Hull, seed + 3);
        // the glass dome, its ribs and a cap with an antenna
        float domeR = R * 0.92f, tall = F(0.75f, 1f);
        Dome(m, o, domeR, top + 0.2f, tall, S, 6, glass, GlassDome, seed + 4);
        int ribs = 6;
        for (int k = 0; k < ribs; k++)
        {
            float a = k * Mathf.PI * 2f / ribs;
            Vector3 prev = o + new Vector3(Mathf.Cos(a) * domeR * 1.02f, top + 0.2f, Mathf.Sin(a) * domeR * 1.02f);
            for (int j = 1; j <= 5; j++)
            {
                float l = j * Mathf.PI * 0.5f / 5f * 0.92f;
                Vector3 p = o + new Vector3(Mathf.Cos(a) * Mathf.Cos(l) * domeR * 1.02f, top + 0.2f + Mathf.Sin(l) * domeR * tall * 1.02f, Mathf.Sin(a) * Mathf.Cos(l) * domeR * 1.02f);
                Prism(m, prev, p, 0.14f, 1f, band, Paint, seed);
                prev = p;
            }
        }
        float capY = top + 0.2f + domeR * tall;
        Cylinder(m, o, domeR * 0.22f, capY - 0.3f, capY + 0.3f, 10, band, Hull, seed + 5);
        Ring(m, o, 0f, domeR * 0.22f, capY + 0.3f, 10, band, Hull, seed + 5);
        Prism(m, o + Vector3.up * (capY + 0.3f), o + Vector3.up * (capY + F(2f, 4f)), 0.06f, 0.5f, band, Paint, seed);
        m.Blob(o + Vector3.up * (capY + 0.4f) + Vector3.right * domeR * 0.15f, Vector3.one * 0.22f, C(255, 90, 80), Glow, seed, rng, 0.05f);
        // portholes in rows round the hull
        for (int row = 0; row < 3; row++)
        {
            float y = top - 2.2f - row * F(3.2f, 4.2f);
            int n = rng.Next(4, 8);
            float off = F(0f, 6.28f);
            for (int k = 0; k < n; k++)
            {
                if (rng.NextDouble() < 0.2) continue;
                Porthole(m, o, R, off + k * Mathf.PI * 2f / n, y, F(0.42f, 0.62f), band, amber, seed + row);
            }
        }
        // one big round window
        float bigA = F(0f, 6.28f);
        Porthole(m, o, R, bigA, top - 2.6f, F(1.2f, 1.6f), band, amber, seed + 9);
        // the round entrance: a tunnel with a glowing arch and a stair going down to a landing
        float entA = bigA + F(1.6f, 2.6f), entY = top - F(6f, 9f);
        Vector3 ed = new Vector3(Mathf.Cos(entA), 0f, Mathf.Sin(entA));
        Vector3 e0 = o + ed * (R - 0.4f) + Vector3.up * entY, e1 = e0 + ed * 2.4f;
        Tube(m, e0, e1, 1.6f, 16, hull, Hull, amber, Glow, seed + 10);
        Tube(m, e1 - ed * 0.3f, e1 + ed * 0.05f, 1.85f, 16, band, Hull, band, Hull, seed + 10);
        Vector3 side = Vector3.Cross(Vector3.up, ed);
        for (int st = 0; st < 7; st++)
        {
            Vector3 c0 = e1 + ed * (0.5f + st * 0.55f) + Vector3.down * (1.55f + st * 0.45f);
            Vector3 mn = c0 - side * 0.9f - ed * 0.28f - Vector3.up * 0.2f, mx = c0 + side * 0.9f + ed * 0.28f;
            m.Box(Vector3.Min(mn, mx), Vector3.Max(mn, mx), C(200, 200, 190), Paint, C(226, 222, 206), Paint, seed + st);
        }
        // side pods with their own little domes, joined by pipes
        int pods = rng.Next(1, 3);
        for (int k = 0; k < pods; k++)
        {
            float a = entA + Mathf.PI * (0.6f + k * 0.7f) + F(-0.3f, 0.3f);
            float pr = F(1.5f, 2.3f), pd = R + pr + F(1.2f, 2.5f), ptop = top - F(3f, 8f);
            Vector3 pc = new Vector3(Mathf.Cos(a) * pd, 0f, Mathf.Sin(a) * pd);
            Cylinder(m, pc, pr, -80f, ptop, 14, hull, Hull, seed + 20 + k);
            Cylinder(m, pc, pr + 0.15f, ptop - 0.4f, ptop + 0.1f, 14, red, Hull, seed + 21 + k);
            Ring(m, pc, 0f, pr + 0.15f, ptop + 0.1f, 14, band, Hull, seed + 21 + k);
            Dome(m, pc, pr * 0.9f, ptop + 0.1f, 0.9f, 14, 4, glass, GlassDome, seed + 22 + k);
            Porthole(m, pc, pr, a + Mathf.PI, ptop - 1.6f, 0.4f, band, amber, seed + k);
            Porthole(m, pc, pr, a + Mathf.PI * 0.6f, ptop - 3.8f, 0.4f, band, amber, seed + k);
            Vector3 dir = (pc - o).normalized;
            Tube(m, o + dir * (R - 0.2f) + Vector3.up * (ptop - 2.5f), pc - dir * (pr - 0.2f) + Vector3.up * (ptop - 2.5f), 0.55f, 10, band, Hull, band, Hull, seed);
        }
        // a coral ledge round the foot of the dome level: blue / purple / pink beds like the reference's garden
        float ly = top - F(11f, 15f);
        Ring(m, o, R, R + 2.6f, ly, S, C(190, 196, 186), Paint, seed + 30);
        Cylinder(m, o, R + 2.6f, ly - 0.5f, ly, S, C(150, 160, 156), Paint, seed + 30);
        int beds = rng.Next(5, 9);
        for (int k = 0; k < beds; k++)
        {
            float a = F(0f, 6.28f);
            Vector3 p = new Vector3(Mathf.Cos(a) * (R + 1.3f), ly, Mathf.Sin(a) * (R + 1.3f));
            Color bc = rng.NextDouble() < 0.4 ? C(70, 110, 230) : rng.NextDouble() < 0.5 ? C(170, 90, 200) : C(230, 110, 160);
            for (int i = 0; i < 4; i++)
                m.Blob(p + new Vector3(F(-0.8f, 0.8f), F(0.2f, 0.6f), F(-0.8f, 0.8f)), Vector3.one * F(0.35f, 0.6f), bc, Coral, seed + i, rng, 0.3f);
        }
        return m.Build("UwHabitat" + seed);
    }

    /// <summary>A CORAL FOREST clump (the user's reference: a canyon of dark blue rock overgrown with coral trees): a dark rock
    /// mass (foot at -80) crowned with 2-4 big branching coral trees (staghorn / sea-fan shapes, 5-12 tall) in one or two
    /// reef colours, coral bushes (cauliflower heads, tube sponges, fans) round their feet, sea grass and a kelp stalk or
    /// two - a little wood of coral.</summary>
    public static Mesh CoralTree(int seed)
    {
        var rng = new System.Random(seed * 6007 + 17);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        Color rock = C(30, 52, 86);
        float r = F(4f, 7f);
        // the rock mass: a column into the deep with a lumpy crown, a ledge or two
        m.Box(new Vector3(-r * 0.7f, -80f, -r * 0.7f), new Vector3(r * 0.7f, -2f, r * 0.7f), rock, Rock, rock, Rock, seed);
        m.Blob(new Vector3(0f, -1.2f, 0f), new Vector3(r, 2.4f, r * 0.9f), rock, Rock, seed, rng, 0.25f, 2.2f);
        if (rng.NextDouble() < 0.6) m.Blob(new Vector3(F(-r, r) * 0.6f, -F(5f, 10f), F(-r, r) * 0.6f), new Vector3(r * 0.6f, 1.6f, r * 0.55f), rock, Rock, seed + 1, rng, 0.25f, 1.5f);
        Color main = CoralColor(rng), second = CoralColor(rng);
        // the coral trees
        int trees = rng.Next(2, 5);
        for (int k = 0; k < trees; k++)
        {
            float a = F(0f, 6.28f), d = F(0f, r * 0.6f);
            Vector3 foot = new Vector3(Mathf.Cos(a) * d, 0.6f, Mathf.Sin(a) * d);
            Color tc = rng.NextDouble() < 0.65 ? main : second;
            float h = F(1.6f, 3f);
            Vector3 dir = (Vector3.up + new Vector3(F(-0.25f, 0.25f), 0f, F(-0.25f, 0.25f))).normalized;
            Branch(m, foot, dir, h, F(0.32f, 0.5f), rng.NextDouble() < 0.5 ? 4 : 3, tc, rng, seed + k * 3);
        }
        // bushes round their feet: cauliflower heads, tube sponges, fans, anemones
        int bushes = rng.Next(5, 10);
        for (int k = 0; k < bushes; k++)
        {
            float a = F(0f, 6.28f), d = F(r * 0.3f, r * 0.95f);
            Vector3 p = new Vector3(Mathf.Cos(a) * d, 0.4f, Mathf.Sin(a) * d);
            Color cc = CoralColor(rng);
            double pick = rng.NextDouble();
            if (pick < 0.35)
            {
                int heads = rng.Next(3, 6);
                for (int i = 0; i < heads; i++)
                    m.Blob(p + new Vector3(F(-0.7f, 0.7f), F(0f, 0.6f), F(-0.7f, 0.7f)), Vector3.one * F(0.4f, 0.75f), cc, Coral, seed + i, rng, 0.25f);
            }
            else if (pick < 0.55) Fan(m, p, F(1.6f, 2.8f), cc, rng, seed + k);
            else if (pick < 0.72)
            {
                int tubes = rng.Next(3, 6);
                for (int i = 0; i < tubes; i++)
                {
                    Vector3 q = p + new Vector3(F(-0.5f, 0.5f), 0f, F(-0.5f, 0.5f));
                    Prism(m, q, q + Vector3.up * F(0.7f, 1.8f), F(0.16f, 0.26f), 1.15f, cc, Coral, seed + i);
                }
            }
            else if (pick < 0.86) Branch(m, p, Vector3.up, F(0.8f, 1.3f), 0.16f, 2, cc, rng, seed + k);
            else
            {
                for (int i = 0; i < 5; i++)
                    Blade(m, p + new Vector3(F(-0.5f, 0.5f), 0f, F(-0.5f, 0.5f)), (Vector3.up + new Vector3(F(-0.2f, 0.2f), 0f, F(-0.2f, 0.2f))).normalized, F(1.4f, 3f), F(0.25f, 0.4f), Vector3.right, C(70, 170, 96), F(0f, 9f));
            }
        }
        // coral spilling down the rock's sides
        int spills = rng.Next(2, 5);
        for (int k = 0; k < spills; k++)
        {
            float a = F(0f, 6.28f);
            Vector3 p = new Vector3(Mathf.Cos(a) * r * 0.95f, -F(0.5f, 3f), Mathf.Sin(a) * r * 0.9f);
            Branch(m, p, (new Vector3(Mathf.Cos(a), 0.7f, Mathf.Sin(a))).normalized, F(0.8f, 1.5f), 0.18f, 2, CoralColor(rng), rng, seed + 40 + k);
        }
        if (rng.NextDouble() < 0.5)
        {
            Vector3 root = new Vector3(F(-r, r) * 0.5f, 0.4f, F(-r, r) * 0.5f);
            for (float y = 0f; y < 9f; y += 1.5f)
            {
                float yaw = F(0f, 6.28f);
                Blade(m, root + Vector3.up * y, new Vector3(Mathf.Cos(yaw), 1.4f, Mathf.Sin(yaw)).normalized, F(1.4f, 2.4f), 0.5f, new Vector3(-Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)), C(96, 160, 64), F(0f, 9f), y / 9f);
            }
            Prism(m, root, root + Vector3.up * 9f, 0.12f, 1f, C(80, 120, 60), Weed, seed, 0f, 0.6f);
        }
        return m.Build("UwCoralTree" + seed);
    }

    /// <summary>A stand of giant kelp (reference 3's towering trunks): 4-8 stalks 12-34 tall from a rock (foot at -80),
    /// leaves all the way up, everything swaying.</summary>
    public static Mesh Kelp(int seed)
    {
        var rng = new System.Random(seed * 1543 + 3);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        Color rock = C(40, 60, 80);
        m.Box(new Vector3(-2.2f, -80f, -2.2f), new Vector3(2.2f, -14f, 2.2f), rock, Rock, rock, Rock, seed);
        int n = rng.Next(4, 9);
        for (int k = 0; k < n; k++)
        {
            Vector3 root = new Vector3(F(-2f, 2f), -14f, F(-2f, 2f));
            float h = F(12f, 34f);
            Vector3 top = root + new Vector3(F(-2f, 2f), h, F(-2f, 2f));
            int segs = 5;
            Vector3 prev = root;
            for (int s = 1; s <= segs; s++)
            {
                float t = s / (float)segs;
                Vector3 p = Vector3.Lerp(root, top, t) + new Vector3(Mathf.Sin(t * 3f + k) * 0.8f, 0f, Mathf.Cos(t * 2.5f + k) * 0.8f);
                float tp = (s - 1) / (float)segs;
                Prism(m, prev, p, 0.14f, 1f, C(80, 120, 60), Weed, seed + k, tp * tp, t * t);
                prev = p;
            }
            for (float y = 2f; y < h; y += F(1.2f, 2.2f))
            {
                float t = y / h;
                Vector3 at = Vector3.Lerp(root, top, t) + new Vector3(Mathf.Sin(t * 3f + k) * 0.8f, 0f, Mathf.Cos(t * 2.5f + k) * 0.8f);
                float yaw = F(0f, 6.28f);
                Vector3 outDir = new Vector3(Mathf.Cos(yaw), 0.6f, Mathf.Sin(yaw)).normalized;
                Blade(m, at, outDir, F(1.4f, 2.6f), F(0.45f, 0.75f), new Vector3(-Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)), C(96, 160, 64), F(0f, 9f), t * t);
            }
        }
        return m.Build("UwKelp" + seed);
    }

    /// <summary>A little submarine car (6 long along +z): a rounded body in a bright paint, a glass bubble, fins, a
    /// headlight and tail lights, a spinning-looking propeller ring.</summary>
    public static Mesh SubCar(int seed)
    {
        var rng = new System.Random(seed * 337 + 1);
        Color[] paints = { C(255, 200, 60), C(60, 210, 220), C(250, 250, 240), C(255, 140, 70), C(170, 120, 255) };
        Color paint = paints[seed % paints.Length], glass = C(30, 70, 96), dark = C(36, 40, 52);
        var m = new ApMesh();
        m.Blob(Vector3.zero, new Vector3(1.25f, 0.95f, 3f), paint, Car, seed, rng, 0.02f);
        m.Blob(new Vector3(0f, 0.75f, 0.6f), new Vector3(0.9f, 0.75f, 1.25f), glass, Car, seed + 1, rng, 0.01f);
        m.Box(new Vector3(-2.1f, -0.15f, -1.6f), new Vector3(2.1f, 0.12f, -0.3f), dark, Paint, paint, Paint, seed + 2);      // wings
        m.Box(new Vector3(-0.12f, 0.4f, -3.1f), new Vector3(0.12f, 1.6f, -2f), paint, Paint, paint, Paint, seed + 3);        // tail fin
        m.Blob(new Vector3(0f, 0f, -3.15f), new Vector3(0.55f, 0.55f, 0.25f), dark, Paint, seed + 4, rng, 0.02f);           // propeller
        m.Blob(new Vector3(0f, -0.1f, 2.95f), new Vector3(0.38f, 0.32f, 0.12f), C(255, 246, 200), Glow, seed, rng, 0.02f);  // headlight
        m.Blob(new Vector3(-1.95f, 0f, -1.5f), Vector3.one * 0.16f, C(255, 90, 140), Glow, seed, rng, 0.02f);
        m.Blob(new Vector3(1.95f, 0f, -1.5f), Vector3.one * 0.16f, C(120, 255, 236), Glow, seed, rng, 0.02f);
        return m.Build("UwSubCar" + seed);
    }

    /// <summary>Floating things: 0 an amphora, 1 a treasure chest (glowing gold inside), 2 an anchor on a chain end,
    /// 3 a jellyfish (glowing bell, ribbon arms), 4 a barrel.</summary>
    public static Mesh Debris(int kind, int seed)
    {
        var rng = new System.Random(seed * 211 + kind * 17);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var m = new ApMesh();
        switch (kind)
        {
            case 0:
            {
                Color clay = C(200, 120, 80), band = C(60, 40, 40);
                m.Blob(Vector3.zero, new Vector3(0.9f, 1.25f, 0.9f), clay, Paint, seed, rng, 0.03f);
                Prism(m, new Vector3(0f, 1f, 0f), new Vector3(0f, 2.1f, 0f), 0.34f, 1.15f, clay, Paint, seed);
                m.Box(new Vector3(-0.92f, 0.1f, -0.92f), new Vector3(0.92f, 0.3f, 0.92f), band, Paint, band, Paint, seed);
                m.Blob(new Vector3(0.5f, 0.6f, 0.3f), new Vector3(0.5f, 0.3f, 0.5f), C(72, 206, 120), Coral, seed, rng, 0.2f);
                break;
            }
            case 1:
            {
                Color wood = C(130, 84, 52), metal = C(214, 186, 110);
                m.Box(new Vector3(-1.2f, 0f, -0.8f), new Vector3(1.2f, 1.1f, 0.8f), wood, Paint, wood, Paint, seed);
                m.Box(new Vector3(-1.25f, 0.4f, -0.85f), new Vector3(1.25f, 0.55f, 0.85f), metal, Paint, metal, Paint, seed);
                m.Box(new Vector3(-1.1f, 1.1f, -0.75f), new Vector3(1.1f, 1.3f, 0.75f), C(255, 214, 90), Glow, C(255, 220, 110), Glow, seed);
                Quaternion lid = Quaternion.Euler(-35f, 0f, 0f);
                Vector3 h = new Vector3(0f, 1.1f, -0.8f);
                Prism(m, h + lid * new Vector3(-1.2f, 0.1f, 0.8f), h + lid * new Vector3(1.2f, 0.1f, 0.8f), 0.18f, 1f, wood, Paint, seed);
                break;
            }
            case 2:
            {
                Color iron = C(70, 80, 92);
                Prism(m, new Vector3(0f, -1.8f, 0f), new Vector3(0f, 1.6f, 0f), 0.2f, 1f, iron, Paint, seed);
                Prism(m, new Vector3(-0.8f, 1.2f, 0f), new Vector3(0.8f, 1.2f, 0f), 0.14f, 1f, iron, Paint, seed);
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    Prism(m, new Vector3(0f, -1.8f, 0f), new Vector3(sg * 1.1f, -1.1f, 0f), 0.18f, 1f, iron, Paint, seed);
                    Prism(m, new Vector3(sg * 1.1f, -1.1f, 0f), new Vector3(sg * 1.35f, -0.5f, 0f), 0.14f, 0.3f, iron, Paint, seed);
                }
                m.Blob(new Vector3(0f, 1.9f, 0f), new Vector3(0.35f, 0.35f, 0.12f), iron, Paint, seed, rng, 0.02f);
                Branch(m, new Vector3(0f, 0.2f, 0.15f), new Vector3(0.3f, 1f, 0.3f).normalized, 0.5f, 0.07f, 1, C(255, 160, 56), rng, seed);
                break;
            }
            case 3:
            {
                Color bell = rng.NextDouble() < 0.5 ? C(255, 150, 220) : C(140, 220, 255);
                m.Blob(Vector3.zero, new Vector3(0.9f, 0.75f, 0.9f), bell, Glow, seed, rng, 0.05f, 0.25f);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * 1.047f;
                    Vector3 tl = new Vector3(Mathf.Cos(a) * 0.5f, -0.1f, Mathf.Sin(a) * 0.5f);
                    Blade(m, tl, Vector3.down, F(1.6f, 3f), 0.12f, new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)), bell * 0.8f, F(0f, 9f));
                }
                break;
            }
            default:
            {
                Color wood = C(120, 86, 60), hoop = C(80, 80, 90);
                Prism(m, new Vector3(0f, -0.9f, 0f), new Vector3(0f, 0.9f, 0f), 0.75f, 1f, wood, Paint, seed);
                m.Box(new Vector3(-0.78f, 0.45f, -0.78f), new Vector3(0.78f, 0.6f, 0.78f), hoop, Paint, hoop, Paint, seed);
                m.Box(new Vector3(-0.78f, -0.6f, -0.78f), new Vector3(0.78f, -0.45f, 0.78f), hoop, Paint, hoop, Paint, seed);
                m.Blob(new Vector3(0.3f, 0.9f, 0f), new Vector3(0.4f, 0.2f, 0.4f), C(214, 86, 196), Coral, seed, rng, 0.2f);
                break;
            }
        }
        return m.Build("UwDebris" + kind + "_" + seed);
    }

    // ------------------------------------------------------------------ fish (particle meshes for AtlantisCheckpoint/Fish)

    /// <summary>A low-poly fish, 1 long along +z (nose at +0.5): a body of rings, a forked tail, a dorsal and a belly fin.
    /// uv.x 0 tail .. 1 nose, uv.y -1 belly .. 1 back. `tall` = body height / length.</summary>
    public static Mesh Fish(float tall, string name)
    {
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        float[] zs = { 0.5f, 0.42f, 0.25f, 0.05f, -0.15f, -0.28f };
        float[] rs = { 0.0f, 0.55f, 0.95f, 1.0f, 0.6f, 0.18f };
        const int sides = 8;
        for (int r = 0; r < zs.Length; r++)
            for (int s = 0; s < sides; s++)
            {
                float a = s * Mathf.PI * 2f / sides;
                float y = Mathf.Cos(a) * tall * 0.5f * rs[r], x = Mathf.Sin(a) * tall * 0.24f * rs[r];
                v.Add(new Vector3(x, y, zs[r]));
                n.Add(new Vector3(Mathf.Sin(a) * 0.5f, Mathf.Cos(a), 0.1f).normalized);
                uv.Add(new Vector2(Mathf.InverseLerp(-0.5f, 0.5f, zs[r]), Mathf.Cos(a)));
            }
        for (int r = 0; r + 1 < zs.Length; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = r * sides + s, b = r * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                tri.AddRange(new[] { a, c, b, b, c, d });
            }
        void Fin(Vector3 p0, Vector3 p1, Vector3 p2, float yTag)
        {
            int i = v.Count;
            foreach (Vector3 p in new[] { p0, p1, p2 })
            {
                v.Add(p);
                n.Add(Vector3.right);
                uv.Add(new Vector2(Mathf.InverseLerp(-0.5f, 0.5f, p.z), yTag));
            }
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 1 });
        }
        Fin(new Vector3(0f, 0f, -0.26f), new Vector3(0f, tall * 0.55f, -0.5f), new Vector3(0f, 0.02f, -0.4f), 1f);    // tail, upper
        Fin(new Vector3(0f, 0f, -0.26f), new Vector3(0f, -tall * 0.55f, -0.5f), new Vector3(0f, -0.02f, -0.4f), -1f);  // tail, lower
        Fin(new Vector3(0f, tall * 0.45f, 0.15f), new Vector3(0f, tall * 0.78f, -0.05f), new Vector3(0f, tall * 0.4f, -0.2f), 1f);   // dorsal
        Fin(new Vector3(0f, -tall * 0.45f, 0.0f), new Vector3(0f, -tall * 0.68f, -0.12f), new Vector3(0f, -tall * 0.35f, -0.18f), -1f);
        var m = new Mesh { name = name };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        return m;
    }
}
