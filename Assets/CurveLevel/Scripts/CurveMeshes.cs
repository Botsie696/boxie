using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    /// <summary>
    /// Builds the curve level's meshes. Track pieces, arrows and obstacles are built in WORLD space straight from the
    /// track's frames (their GameObjects sit at the origin), so a bend is one smooth sweep with no seams.
    /// </summary>
    public static class CurveMeshes
    {
        static readonly List<Vector3> V = new List<Vector3>(1024);
        static readonly List<Vector3> N = new List<Vector3>(1024);
        static readonly List<Vector2> U0 = new List<Vector2>(1024);
        static readonly List<Vector4> U1 = new List<Vector4>(1024);
        static readonly List<Color> C = new List<Color>(1024);
        static readonly List<int> T = new List<int>(4096);

        static void Begin() { V.Clear(); N.Clear(); U0.Clear(); U1.Clear(); C.Clear(); T.Clear(); }

        static Mesh Finish(string name, bool uv1, bool colours)
        {
            var m = new Mesh { name = name };
            if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(V);
            m.SetNormals(N);
            if (U0.Count == V.Count) m.SetUVs(0, U0);
            if (uv1 && U1.Count == V.Count) m.SetUVs(1, U1);
            if (colours && C.Count == V.Count) m.SetColors(C);
            m.SetTriangles(T, 0);
            m.RecalculateBounds();
            return m;
        }

        // Quad A(i,0) B(i,1) C(i+1,0) D(i+1,1), with "across" running clockwise round the beam seen from behind
        // and i running forward: (A, C, D) + (A, D, B) faces outward.
        static void Quad(int a, int b, int c, int d) { T.Add(a); T.Add(c); T.Add(d); T.Add(a); T.Add(d); T.Add(b); }

        static void Fan(Vector3 centre, Vector3 normal, IList<Vector3> ring, Color col, float s, Color centreCol, bool close = false)
        {
            int c0 = V.Count;
            V.Add(centre); N.Add(normal); C.Add(centreCol); U0.Add(new Vector2(0.5f, s));
            for (int k = 0; k < ring.Count; k++) { V.Add(ring[k]); N.Add(normal); C.Add(col); U0.Add(new Vector2(0.5f, s)); }
            bool flip = ring.Count >= 2 && Vector3.Dot(Vector3.Cross(ring[0] - centre, ring[1] - centre), normal) < 0f;
            for (int k = 0; k < ring.Count - 1; k++)
            {
                int p = c0 + 1 + k, q = p + 1;
                if (flip) { T.Add(c0); T.Add(q); T.Add(p); }
                else { T.Add(c0); T.Add(p); T.Add(q); }
            }
            if (close && ring.Count >= 3)
            {
                int p = c0 + ring.Count, q = c0 + 1;   // last point back to the first (the base line)
                if (flip) { T.Add(c0); T.Add(q); T.Add(p); }
                else { T.Add(c0); T.Add(p); T.Add(q); }
            }
        }

        // ---------------------------------------------------------------- track

        /// <summary>One track piece (straight or bend) as a square beam: 4 faces, uv.x across each face, uv.y = track distance.</summary>
        public static Mesh Beam(Piece p, float a, float stepDegrees, bool startCap)
        {
            Begin();
            int segs = p.isBend ? Mathf.Max(4, Mathf.CeilToInt(90f / Mathf.Max(1f, stepDegrees))) : 1;
            for (int f = 0; f < 4; f++)
            {
                Vector3 nl = Faces.Normal(f), al = Faces.Across(f);
                int b0 = V.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float s = p.s0 + p.length * i / segs;
                    p.Eval(s, out Vector3 pos, out Quaternion rot);
                    Vector3 n = rot * nl, ac = rot * al, c = pos + n * a;
                    V.Add(c - ac * a); N.Add(n); U0.Add(new Vector2(0f, s));
                    V.Add(c + ac * a); N.Add(n); U0.Add(new Vector2(1f, s));
                }
                for (int i = 0; i < segs; i++)
                {
                    int A = b0 + i * 2;
                    Quad(A, A + 1, A + 2, A + 3);
                }
            }
            if (startCap)
            {
                p.Eval(p.s0, out Vector3 pos, out Quaternion rot);
                Vector3 r = rot * Vector3.right * a, u = rot * Vector3.up * a, back = rot * Vector3.back;
                int b = V.Count;
                V.Add(pos - r + u); V.Add(pos + r + u); V.Add(pos + r - u); V.Add(pos - r - u);
                for (int k = 0; k < 4; k++) { N.Add(back); U0.Add(new Vector2(0.5f, p.s0)); }
                T.Add(b); T.Add(b + 1); T.Add(b + 2); T.Add(b); T.Add(b + 2); T.Add(b + 3);
            }
            return Finish("CurveBeam_" + p.index, false, false);
        }

        struct FaceFrame { public Vector3 c, n, ac, fw; public float s; }
        static readonly List<FaceFrame> Frames = new List<FaceFrame>(256);

        static void SampleFace(CurveTrack track, int face, float sA, float sB, float lift, float step)
        {
            Frames.Clear();
            int count = Mathf.Max(2, Mathf.CeilToInt((sB - sA) / Mathf.Max(0.05f, step)) + 1);
            Vector3 nl = Faces.Normal(face), al = Faces.Across(face);
            for (int i = 0; i < count; i++)
            {
                float s = Mathf.Lerp(sA, sB, i / (float)(count - 1));
                track.Eval(s, out Vector3 pos, out Quaternion rot);
                Vector3 n = rot * nl;
                Frames.Add(new FaceFrame { c = pos + n * (track.halfWidth + lift), n = n, ac = rot * al, fw = rot * Vector3.forward, s = s });
            }
        }

        /// <summary>
        /// The arrow strip: one band on a face from sA to sB, lifted a hair off it. uv0 = (across, surface distance),
        /// uv1 = (0..1 along, strip length, track distance, 0).
        /// </summary>
        public static Mesh FaceStrip(CurveTrack track, int face, float sA, float sB, float width, float lift, float step)
        {
            Begin();
            SampleFace(track, face, sA, sB, lift, step);
            float total = 0f;
            var dist = new float[Frames.Count];
            for (int i = 1; i < Frames.Count; i++) { total += Vector3.Distance(Frames[i].c, Frames[i - 1].c); dist[i] = total; }
            total = Mathf.Max(total, 0.01f);
            float h = width * 0.5f;
            for (int i = 0; i < Frames.Count; i++)
            {
                FaceFrame f = Frames[i];
                V.Add(f.c - f.ac * h); N.Add(f.n); U0.Add(new Vector2(0f, dist[i])); U1.Add(new Vector4(dist[i] / total, total, f.s, 0f));
                V.Add(f.c + f.ac * h); N.Add(f.n); U0.Add(new Vector2(1f, dist[i])); U1.Add(new Vector4(dist[i] / total, total, f.s, 0f));
            }
            for (int i = 0; i < Frames.Count - 1; i++) { int A = i * 2; Quad(A, A + 1, A + 2, A + 3); }
            return Finish("CurveArrow", true, false);
        }

        // ---------------------------------------------------------------- obstacles

        // The spike rail's base: a low slab across a face (x across, y out of the face), for 0.5 half-width.
        static readonly Vector2[] RailProfile = { new Vector2(-0.44f, 0f), new Vector2(-0.42f, 0.13f), new Vector2(0.42f, 0.13f), new Vector2(0.44f, 0f) };
        static readonly float[] RailGlow = { 0.15f, 0.55f, 0.15f };
        static readonly List<Vector3> Ring = new List<Vector3>(64);

        /// <summary>One flat-shaded triangle (own vertices, face normal pointed away from `inside`).</summary>
        static void Tri(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc, Vector3 inside, float s)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) { (b, c) = (c, b); (cb, cc) = (cc, cb); n = -n; }
            int i = V.Count;
            V.Add(a); V.Add(b); V.Add(c);
            N.Add(n); N.Add(n); N.Add(n);
            C.Add(ca); C.Add(cb); C.Add(cc);
            U0.Add(new Vector2(0f, s)); U0.Add(new Vector2(0.5f, s)); U0.Add(new Vector2(1f, s));
            T.Add(i); T.Add(i + 1); T.Add(i + 2);
        }

        /// <summary>
        /// A spike rail that hugs a face from sA to sB (it follows the bend): a low base slab with a row of tall pyramids
        /// on it. The pyramids stand out past the beam's outline, their sides catch the face tones (depth) and their tips
        /// glow (vertex alpha).
        /// </summary>
        public static Mesh SpikeRail(CurveTrack track, int face, float sA, float sB, Color body, float step, float spikeHeight = 0.62f, float pitch = 0.62f)
        {
            Begin();
            float k = track.halfWidth / 0.5f;

            // the base slab, following the face
            SampleFace(track, face, sA, sB, 0f, step);
            for (int seg = 0; seg < RailProfile.Length - 1; seg++)
            {
                Vector2 p0 = RailProfile[seg] * k, p1 = RailProfile[seg + 1] * k, d = p1 - p0;
                Vector2 n2 = new Vector2(-d.y, d.x).normalized;
                Color g = new Color(body.r, body.g, body.b, RailGlow[seg]);
                int b0 = V.Count;
                for (int i = 0; i < Frames.Count; i++)
                {
                    FaceFrame f = Frames[i];
                    Vector3 nw = f.ac * n2.x + f.n * n2.y;
                    V.Add(f.c + f.ac * p0.x + f.n * p0.y); N.Add(nw); C.Add(g); U0.Add(new Vector2(0f, f.s));
                    V.Add(f.c + f.ac * p1.x + f.n * p1.y); N.Add(nw); C.Add(g); U0.Add(new Vector2(1f, f.s));
                }
                for (int i = 0; i < Frames.Count - 1; i++) { int A = b0 + i * 2; Quad(A, A + 1, A + 2, A + 3); }
            }
            Color capCol = new Color(body.r, body.g, body.b, 0.15f);
            for (int end = 0; end < 2; end++)
            {
                FaceFrame f = end == 0 ? Frames[0] : Frames[Frames.Count - 1];
                Ring.Clear();
                foreach (Vector2 p in RailProfile) Ring.Add(f.c + f.ac * (p.x * k) + f.n * (p.y * k));
                Fan(f.c + f.n * (0.06f * k), end == 0 ? -f.fw : f.fw, Ring, capCol, f.s, capCol, true);
            }

            // the spikes: square pyramids standing on the slab, one every `pitch` of track
            Vector3 nl = Faces.Normal(face), al = Faces.Across(face);
            int count = Mathf.Max(1, Mathf.FloorToInt((sB - sA) / pitch));
            float first = sA + ((sB - sA) - (count - 1) * pitch) * 0.5f;
            float baseH = 0.13f * k, halfAcross = 0.34f * k, halfAlong = Mathf.Min(0.27f, pitch * 0.45f), tip = spikeHeight * k;
            Color baseCol = new Color(body.r, body.g, body.b, 0f), tipCol = new Color(body.r, body.g, body.b, 1f);
            for (int i = 0; i < count; i++)
            {
                float s = first + i * pitch;
                track.Eval(s, out Vector3 pos, out Quaternion rot);
                Vector3 n = rot * nl, ac = rot * al, fw = rot * Vector3.forward;
                Vector3 c = pos + n * (track.halfWidth + baseH);
                Vector3 apex = pos + n * (track.halfWidth + tip);
                Vector3 p00 = c - ac * halfAcross - fw * halfAlong, p10 = c + ac * halfAcross - fw * halfAlong;
                Vector3 p11 = c + ac * halfAcross + fw * halfAlong, p01 = c - ac * halfAcross + fw * halfAlong;
                Vector3 inside = c + n * (tip - baseH) * 0.25f;
                Tri(p00, p10, apex, baseCol, baseCol, tipCol, inside, s);
                Tri(p10, p11, apex, baseCol, baseCol, tipCol, inside, s);
                Tri(p11, p01, apex, baseCol, baseCol, tipCol, inside, s);
                Tri(p01, p00, apex, baseCol, baseCol, tipCol, inside, s);
            }
            return Finish("CurveSpikes", false, true);
        }

        /// <summary>
        /// A mid-leg barrier (the quests' obstacle legs): a chunky block standing on a face of a STRAIGHT from sA to sB, almost
        /// the face's width, hazard stripes across its front (the side the runner meets) and along its top, a glowing top rim.
        /// </summary>
        public static Mesh Barrier(CurveTrack track, int face, float sA, float sB, Color body, float height = 0.56f)
        {
            Begin();
            BarrierBody(track, face, sA, sB, body, height);
            return Finish("CurveBarrier", false, true);
        }

        static void BarrierBody(CurveTrack track, int face, float sA, float sB, Color body, float height)
        {
            float k = track.halfWidth / 0.5f, w = 0.43f * k, h = height * k, mid = (sA + sB) * 0.5f;
            track.Eval(sA, out Vector3 pa, out Quaternion rot);
            track.Eval(sB, out Vector3 pb, out _);
            Vector3 n = rot * Faces.Normal(face), ac = rot * Faces.Across(face);
            Vector3 a0 = pa + n * track.halfWidth, b0 = pb + n * track.halfWidth;
            Vector3 inside = (a0 + b0) * 0.5f + n * (h * 0.5f);
            Color bc = new Color(body.r, body.g, body.b, 0.08f), dark = new Color(body.r * 0.7f, body.g * 0.7f, body.b * 0.7f, 0.04f);
            Color stripe = new Color(1f, 1f, 1f, 0.72f), rim = new Color(body.r, body.g, body.b, 0.9f);
            Vector3 P(Vector3 at, float x, float y) => at + ac * x + n * y;
            void Q(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color c, float s) { Tri(p0, p1, p2, c, c, c, inside, s); Tri(p0, p2, p3, c, c, c, inside, s); }

            // front: stripes across (alternating body / white), the face the runner rides into
            const int across = 5;
            for (int i = 0; i < across; i++)
            {
                float x0 = Mathf.Lerp(-w, w, i / (float)across), x1 = Mathf.Lerp(-w, w, (i + 1) / (float)across);
                Q(P(a0, x0, 0f), P(a0, x1, 0f), P(a0, x1, h), P(a0, x0, h), i % 2 == 0 ? stripe : bc, sA);
            }
            // top: stripes along the track, a bright rim on the front edge
            int along = Mathf.Max(2, Mathf.RoundToInt((sB - sA) / 0.28f));
            for (int i = 0; i < along; i++)
            {
                Vector3 c0 = Vector3.Lerp(a0, b0, i / (float)along), c1 = Vector3.Lerp(a0, b0, (i + 1) / (float)along);
                Q(P(c0, -w, h), P(c0, w, h), P(c1, w, h), P(c1, -w, h), i == 0 ? rim : i % 2 == 0 ? bc : stripe, mid);
            }
            // sides + back: plain body (the sides take the hazard shader's face tones)
            Q(P(a0, -w, 0f), P(a0, -w, h), P(b0, -w, h), P(b0, -w, 0f), dark, mid);
            Q(P(a0, w, 0f), P(b0, w, 0f), P(b0, w, h), P(a0, w, h), dark, mid);
            Q(P(b0, -w, 0f), P(b0, -w, h), P(b0, w, h), P(b0, w, 0f), bc, sB);
        }

        /// <summary>Themes of the mid-leg station tower (one per quest world, picked by scene name in CurveTrack).</summary>
        public enum TowerStyle { Neon, Bricks, Donut, Noel, Blocks, Paper }

        public static TowerStyle TowerStyleFor(string scene)
        {
            switch (scene)
            {
                case "CurveBricks": return TowerStyle.Bricks;
                case "CurveDonut": return TowerStyle.Donut;
                case "CurveNoel": return TowerStyle.Noel;
                case "CurveBlocks": return TowerStyle.Blocks;
                case "CurvePaper": return TowerStyle.Paper;
                default: return TowerStyle.Neon;
            }
        }

        static Color Lin(string hex, float glow)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            c = c.linear;
            c.a = glow;
            return c;
        }

        /// <summary>
        /// A mid-leg station obstacle as a tall themed TOWER (12-12, user: "more lighthouse shaped and taller like the regular
        /// levels, so it is seen when the camera is at a weird angle, under the leg or on the other side"): a low striped plinth
        /// over the whole blocked stretch (the part that kills - same faces and span as before) with a ~2 leg-widths tall
        /// tower standing out of it along the face normal, so it pokes past the beam's outline from any side. Themes: Neon
        /// lighthouse (glowing rings + lamp), Bricks (stacked toy bricks with studs), Donut (candy stripes, frosting, cherry),
        /// Noel (candy-cane lighthouse, warm lamp, gold ball), Blocks (stacked falling-block cubes, top one glowing), Paper
        /// (a paper rocket with fins and a porthole). Vertex rgb = colour (linear), alpha = glow - the hazard shader as is.
        /// </summary>
        /// <summary>Vertical stretch of the station towers (1 = about 2.5 leg widths tall).</summary>
        public const float TowerHeight = 1.3f;

        public static Mesh Tower(CurveTrack track, int face, float sA, float sB, Color body, TowerStyle style)
        {
            Begin();
            float k = track.halfWidth / 0.5f;
            BarrierBody(track, face, sA, sB, body, 0.16f);
            float mid = (sA + sB) * 0.5f;
            track.Eval(mid, out Vector3 pm, out Quaternion rot);
            Vector3 n = rot * Faces.Normal(face), right = rot * Faces.Across(face), fw = Vector3.Cross(right, n).normalized;
            Vector3 b = pm + n * (track.halfWidth + 0.16f * k);
            Vector3 up = n * TowerHeight;   // heights below are in leg widths, stretched by TowerHeight
            Color white = Lin("FFFFFF", 0f);
            Color bodyGlow = new Color(body.r, body.g, body.b, 0.05f);
            switch (style)
            {
                case TowerStyle.Bricks:
                {
                    Color[] bricks = { Lin("E53935", 0f), Lin("FDD835", 0f), Lin("1E88E5", 0f), Lin("43A047", 0f) };
                    float y = 0f;
                    for (int i = 0; i < 6; i++)
                    {
                        float hw = Mathf.Lerp(0.4f, 0.3f, i / 5f) * k, bh = 0.32f * k;
                        Frustum(b, up, right, fw, y, y + bh, hw, hw, 4, bricks[i % 4], mid, true, i == 0);
                        y += bh;
                    }
                    float st = 0.13f * k;
                    for (int i = 0; i < 4; i++)
                        Frustum(b + right * ((i & 1) == 0 ? -st : st) + fw * ((i & 2) == 0 ? -st : st), up, right, fw, y, y + 0.09f * k, 0.075f * k, 0.075f * k, 8, bricks[1], mid, true, false);
                    break;
                }
                case TowerStyle.Blocks:
                {
                    Color[] blocks = { Lin("00BCD4", 0f), Lin("FFEB3B", 0f), Lin("9C27B0", 0f), Lin("FF9800", 0f), Lin("4CAF50", 0.55f) };
                    float y = 0f, bh = 0.4f * k;
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 off = right * (((i * 37) % 3 - 1) * 0.04f * k);
                        Frustum(b + off, up, right, fw, y + 0.015f * k, y + bh - 0.015f * k, 0.36f * k, 0.36f * k, 4, blocks[i], mid, true, true);
                        y += bh;
                    }
                    break;
                }
                case TowerStyle.Donut:
                {
                    Color pink = Lin("F48FB1", 0f), cream = Lin("FFF3E0", 0f);
                    Bands(b, up, right, fw, 0f, 1.85f * k, 0.4f * k, 0.28f * k, 7, pink, cream, 12, mid);
                    Frustum(b, up, right, fw, 1.85f * k, 2.0f * k, 0.37f * k, 0.33f * k, 12, Lin("EC407A", 0.08f), mid, true, true);
                    Ball(b + up * (2.2f * k), up, right, fw, 0.2f * k, Lin("D81B60", 0.35f), mid);
                    break;
                }
                case TowerStyle.Paper:
                {
                    Color paper = Lin("F5F3EC", 0f), red = Lin("E53935", 0f);
                    Frustum(b, up, right, fw, 0f, 0.3f * k, 0.3f * k, 0.32f * k, 10, red, mid, false, true);
                    Frustum(b, up, right, fw, 0.3f * k, 1.25f * k, 0.32f * k, 0.32f * k, 10, paper, mid, false, false);
                    Frustum(b, up, right, fw, 1.25f * k, 1.45f * k, 0.32f * k, 0.32f * k, 10, Lin("4FC3F7", 0.8f), mid, false, false);
                    Frustum(b, up, right, fw, 1.45f * k, 1.8f * k, 0.32f * k, 0.3f * k, 10, paper, mid, true, false);
                    Frustum(b, up, right, fw, 1.8f * k, 2.55f * k, 0.3f * k, 0f, 10, red, mid, false, false);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (45f + 90f * i) * Mathf.Deg2Rad;
                        Vector3 d = right * Mathf.Cos(a) + fw * Mathf.Sin(a);
                        Vector3 p0 = b + d * (0.28f * k), p1 = b + d * (0.62f * k), p2 = b + d * (0.28f * k) + up * (0.7f * k);
                        Vector3 side = Vector3.Cross(n, d) * (0.02f * k);
                        Tri(p0 + side, p1 + side, p2 + side, red, red, red, p0 - side, mid);
                        Tri(p0 - side, p1 - side, p2 - side, red, red, red, p0 + side, mid);
                    }
                    break;
                }
                default:   // Neon + Noel: a lighthouse
                {
                    bool noel = style == TowerStyle.Noel;
                    Color a = noel ? Lin("D32F2F", 0f) : bodyGlow;
                    Color stripe = noel ? white : new Color(1f, 1f, 1f, 0.55f);
                    Color roof = noel ? Lin("2E7D32", 0f) : new Color(body.r, body.g, body.b, 0.2f);
                    Bands(b, up, right, fw, 0f, 1.7f * k, 0.4f * k, 0.26f * k, 6, a, stripe, 12, mid);
                    Frustum(b, up, right, fw, 1.7f * k, 1.78f * k, 0.36f * k, 0.36f * k, 12, roof, mid, true, true);
                    Frustum(b, up, right, fw, 1.78f * k, 2.12f * k, 0.2f * k, 0.2f * k, 12, new Color(1f, 0.97f, 0.85f, 1f), mid, false, false);
                    Frustum(b, up, right, fw, 2.12f * k, 2.42f * k, 0.28f * k, 0f, 12, roof, mid, false, true);
                    if (noel) Ball(b + up * (2.5f * k), up, right, fw, 0.09f * k, Lin("FFD54F", 0.8f), mid);
                    break;
                }
            }
            return Finish("CurveTower", false, true);
        }

        // stripes up a tapered round tower: n bands, alternating colours
        static void Bands(Vector3 b, Vector3 up, Vector3 right, Vector3 fw, float h0, float h1, float r0, float r1, int n, Color c0, Color c1, int sides, float s)
        {
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1) / (float)n;
                Frustum(b, up, right, fw, Mathf.Lerp(h0, h1, t0), Mathf.Lerp(h0, h1, t1), Mathf.Lerp(r0, r1, t0), Mathf.Lerp(r0, r1, t1), sides, i % 2 == 0 ? c0 : c1, s, false, i == 0);
            }
        }

        static void Ball(Vector3 centre, Vector3 up, Vector3 right, Vector3 fw, float r, Color c, float s)
        {
            const int rings = 6;
            for (int i = 0; i < rings; i++)
            {
                float p0 = Mathf.Lerp(-90f, 90f, i / (float)rings) * Mathf.Deg2Rad, p1 = Mathf.Lerp(-90f, 90f, (i + 1) / (float)rings) * Mathf.Deg2Rad;
                Frustum(centre, up, right, fw, r * Mathf.Sin(p0), r * Mathf.Sin(p1), r * Mathf.Cos(p0), r * Mathf.Cos(p1), 8, c, s, false, false);
            }
        }

        /// <summary>A flat-shaded frustum along the up axis from height h0 to h1 (radius r0 to r1; 4 sides = a box, half-width r).</summary>
        static void Frustum(Vector3 b, Vector3 up, Vector3 right, Vector3 fw, float h0, float h1, float r0, float r1, int sides, Color c, float s, bool capTop, bool capBottom)
        {
            float off = sides == 4 ? 45f : 0f, sq = sides == 4 ? 1.41421f : 1f;
            Vector3 axisMid = b + up * ((h0 + h1) * 0.5f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a0 = Ring3(b, up, right, fw, h0, r0 * sq, off, i, sides), a1 = Ring3(b, up, right, fw, h0, r0 * sq, off, i + 1, sides);
                Vector3 c0 = Ring3(b, up, right, fw, h1, r1 * sq, off, i, sides), c1 = Ring3(b, up, right, fw, h1, r1 * sq, off, i + 1, sides);
                if (r0 > 1e-4f) Tri(a0, a1, c1, c, c, c, axisMid, s);
                if (r1 > 1e-4f) Tri(a0, c1, c0, c, c, c, axisMid, s);
                else Tri(a0, a1, c0, c, c, c, axisMid, s);
                if (capTop && r1 > 1e-4f) Tri(b + up * h1, c0, c1, c, c, c, b + up * (h1 - 1f), s);
                if (capBottom && r0 > 1e-4f) Tri(b + up * h0, a0, a1, c, c, c, b + up * (h0 + 1f), s);
            }
        }

        static Vector3 Ring3(Vector3 b, Vector3 up, Vector3 right, Vector3 fw, float h, float r, float offDeg, int i, int sides)
        {
            float a = (offDeg + 360f * i / sides) * Mathf.Deg2Rad;
            return b + up * h + (right * Mathf.Cos(a) + fw * Mathf.Sin(a)) * r;
        }

        /// <summary>A saw blade: a toothed half disc standing across a face at track distance s, glowing teeth.</summary>
        public static Mesh Blade(CurveTrack track, int face, float s, float radius, float thickness, Color body)
        {
            Begin();
            track.Eval(s, out Vector3 pos, out Quaternion rot);
            Vector3 n = rot * Faces.Normal(face), ac = rot * Faces.Across(face), fw = rot * Vector3.forward;
            Vector3 b = pos + n * track.halfWidth;
            const int K = 20;                                   // 10 teeth over the half disc
            const float valley = 0.76f;
            Color centreCol = new Color(body.r, body.g, body.b, 0f), sideEdge = new Color(body.r, body.g, body.b, 0.25f);
            var pts = new Vector3[K + 1];
            var glow = new float[K + 1];
            for (int i = 0; i <= K; i++)
            {
                float t = Mathf.PI * i / K;
                float r = (i % 2 == 0) ? radius : radius * valley;
                pts[i] = ac * (r * Mathf.Cos(t)) + n * (r * Mathf.Sin(t));
                glow[i] = i % 2 == 0 ? 1f : 0.45f;
            }
            for (int side = 0; side < 2; side++)
            {
                Vector3 off = fw * (side == 0 ? -0.5f : 0.5f) * thickness;
                Ring.Clear();
                for (int i = 0; i <= K; i++) Ring.Add(b + off + pts[i]);
                Fan(b + off + n * (radius * 0.2f), side == 0 ? -fw : fw, Ring, sideEdge, s, centreCol, true);
            }
            // the toothed rim, flat-shaded per segment
            Vector3 hub = b + n * (radius * 0.2f);
            for (int i = 0; i < K; i++)
            {
                Vector3 a0 = b + pts[i] - fw * 0.5f * thickness, a1 = b + pts[i] + fw * 0.5f * thickness;
                Vector3 c0 = b + pts[i + 1] - fw * 0.5f * thickness, c1 = b + pts[i + 1] + fw * 0.5f * thickness;
                Color g0 = new Color(body.r, body.g, body.b, glow[i]), g1 = new Color(body.r, body.g, body.b, glow[i + 1]);
                Tri(a0, a1, c0, g0, g0, g1, hub, s);
                Tri(a1, c1, c0, g0, g1, g1, hub, s);
            }
            return Finish("CurveBlade", false, true);
        }

        // ---------------------------------------------------------------- runner shards

        public static Mesh Box(Color col)
        {
            Begin();
            Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (Vector3 n in dirs)
            {
                Vector3 a = n.y != 0f ? Vector3.right : Vector3.up;
                Vector3 bb = Vector3.Cross(n, a);
                Vector3 c = n * 0.5f;
                int i0 = V.Count;
                V.Add(c - a * 0.5f - bb * 0.5f); V.Add(c + a * 0.5f - bb * 0.5f); V.Add(c + a * 0.5f + bb * 0.5f); V.Add(c - a * 0.5f + bb * 0.5f);
                for (int k = 0; k < 4; k++) { N.Add(n); C.Add(col); U0.Add(Vector2.zero); }
                if (Vector3.Dot(Vector3.Cross(V[i0 + 1] - V[i0], V[i0 + 2] - V[i0]), n) > 0f) { T.Add(i0); T.Add(i0 + 1); T.Add(i0 + 2); T.Add(i0); T.Add(i0 + 2); T.Add(i0 + 3); }
                else { T.Add(i0); T.Add(i0 + 2); T.Add(i0 + 1); T.Add(i0); T.Add(i0 + 3); T.Add(i0 + 2); }
            }
            return Finish("CurveShard", false, true);
        }


        // ---------------------------------------------------------------- rescue quest

        /// <summary>A faceted gem (stretched octahedron with a girdle), flat shaded. Vertex alpha = glow share.</summary>
        public static Mesh Gem(Color body, Color top)
        {
            Begin();
            const int sides = 6;
            var ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                ring[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0.12f, Mathf.Sin(a) * 0.5f);
            }
            Vector3 crown = new Vector3(0f, 0.42f, 0f), tip = new Vector3(0f, -0.55f, 0f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % sides];
                Tri(crown, b, a, top);
                Tri(tip, a, b, body);
            }
            return Finish("CurveGem", false, true);
        }

        /// <summary>
        /// A brilliant-cut diamond, point down, 1 unit across: an octagonal table on top, crown facets (kite + star) down
        /// to the girdle, a deep pavilion to the tip. Facet colours alternate (that is the sparkle under flat tones);
        /// vertex alpha = glow for CurveLevel/Hazard (table brightest, crown bright, pavilion soft).
        /// </summary>
        public static Mesh Brilliant(Color light, Color dark, Color table)
        {
            Begin();
            const int n = 8;
            var tab = new Vector3[n];
            var gir = new Vector3[n];
            var mid = new Vector3[n];   // girdle points half way between the main ones (star facets)
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, am = (i + 0.5f) * Mathf.PI * 2f / n;
                tab[i] = new Vector3(Mathf.Cos(am) * 0.27f, 0.3f, Mathf.Sin(am) * 0.27f);
                gir[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0.06f, Mathf.Sin(a) * 0.5f);
                mid[i] = new Vector3(Mathf.Cos(am) * 0.5f, 0.06f, Mathf.Sin(am) * 0.5f);
            }
            Vector3 top = new Vector3(0f, 0.3f, 0f), tip = new Vector3(0f, -0.62f, 0f);
            Color tg = table; tg.a = 1f;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Color cl = light; cl.a = 0.75f;
                Color cd = dark; cd.a = 0.5f;
                Color pl = light; pl.a = 0.3f;
                Color pd = dark; pd.a = 0.12f;
                Tri(top, tab[i], tab[j], tg);                          // the table
                Tri(tab[i], tab[j], gir[j], i % 2 == 0 ? cl : cd);    // crown: star facet down to the main girdle point
                Tri(tab[i], gir[j], mid[i], cd);                       // crown: upper girdle halves
                Tri(tab[j], mid[j], gir[j], cl);
                Tri(tip, gir[i], mid[i], i % 2 == 0 ? pl : pd);       // pavilion halves
                Tri(tip, mid[i], gir[j], i % 2 == 0 ? pd : pl);
            }
            return Finish("CurveBrilliant", false, true);
        }

        static void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(n, (a + b + c) / 3f) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }   // face away from the centre
            int i0 = V.Count;
            V.Add(a); V.Add(b); V.Add(c);
            for (int k = 0; k < 3; k++) { N.Add(n); C.Add(col); U0.Add(Vector2.zero); }
            T.Add(i0); T.Add(i0 + 1); T.Add(i0 + 2);
        }

        /// <summary>A unit quad in the xy plane facing -z (towards a camera looking along +z), uv 0..1, white.</summary>
        public static Mesh Quad01()
        {
            Begin();
            V.Add(new Vector3(-0.5f, -0.5f, 0f)); V.Add(new Vector3(0.5f, -0.5f, 0f)); V.Add(new Vector3(0.5f, 0.5f, 0f)); V.Add(new Vector3(-0.5f, 0.5f, 0f));
            U0.Add(new Vector2(0f, 0f)); U0.Add(new Vector2(1f, 0f)); U0.Add(new Vector2(1f, 1f)); U0.Add(new Vector2(0f, 1f));
            for (int k = 0; k < 4; k++) { N.Add(Vector3.back); C.Add(Color.white); }
            T.Add(0); T.Add(2); T.Add(1); T.Add(0); T.Add(3); T.Add(2);
            return Finish("CurveQuad", false, true);
        }

        // ---------------------------------------------------------------- background squiggles

        static readonly List<Vector3> Pts = new List<Vector3>(256);

        /// <summary>A soft tube through the given points (local xy plane, the camera looks along +z), dot caps at both ends.</summary>
        public static Mesh Noodle(IList<Vector2> controls, float radius, Color col, int perSpan = 10, int sides = 8)
        {
            Begin();
            Pts.Clear();
            int n = controls.Count;
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 p0 = controls[Mathf.Max(0, i - 1)], p1 = controls[i], p2 = controls[i + 1], p3 = controls[Mathf.Min(n - 1, i + 2)];
                for (int k = 0; k < perSpan; k++)
                {
                    float t = k / (float)perSpan, t2 = t * t, t3 = t2 * t;
                    Vector2 q = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
                    Pts.Add(q);
                }
            }
            Pts.Add(controls[n - 1]);
            for (int i = 0; i < Pts.Count; i++)
            {
                Vector3 tan = (Pts[Mathf.Min(Pts.Count - 1, i + 1)] - Pts[Mathf.Max(0, i - 1)]).normalized;
                Vector3 b1 = new Vector3(-tan.y, tan.x, 0f), b2 = Vector3.forward;
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    Vector3 d = b1 * Mathf.Cos(a) + b2 * Mathf.Sin(a);
                    V.Add(Pts[i] + d * radius); N.Add(d); C.Add(col); U0.Add(Vector2.zero);
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < Pts.Count - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int A = i * ring + j, B = A + 1, Cc = A + ring, D = Cc + 1;
                    T.Add(A); T.Add(D); T.Add(Cc); T.Add(A); T.Add(B); T.Add(D);
                }
            for (int end = 0; end < 2; end++)
            {
                Vector3 c = end == 0 ? Pts[0] : Pts[Pts.Count - 1];
                Ring.Clear();
                for (int j = 0; j <= 16; j++) { float a = j * Mathf.PI * 2f / 16; Ring.Add(c + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius * 1.25f - Vector3.forward * radius); }
                Fan(c - Vector3.forward * radius, Vector3.back, Ring, col, 0f, col);
            }
            return Finish("CurveNoodle", false, true);
        }
    }
}
