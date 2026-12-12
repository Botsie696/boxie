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
