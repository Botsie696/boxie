using System.Collections.Generic;
using UnityEngine;

namespace CurveLevel.Quest
{
    /// <summary>
    /// A tiny mesh builder for the side quests' code-made 3D props (no textures, no imported models): one merged mesh per
    /// prop, vertex colours, and vertex ALPHA = how much the vertex glows (0 = lit, 1 = full neon; the CurveLevel/Prop shader
    /// lights / boosts it). Everything is built once when a scene (or the map's island render) starts and destroyed with it.
    /// </summary>
    public sealed class QuestShapes
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Color> c = new List<Color>();
        readonly List<int> t = new List<int>();

        public int VertexCount => v.Count;

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            m.UploadMeshData(true);   // no CPU copy kept
            return m;
        }

        /// <summary>Rewrites an existing (dynamic) mesh in place - for props rebuilt while playing (no new Mesh object).</summary>
        public void WriteTo(Mesh m)
        {
            m.Clear();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
        }

        public void Clear() { v.Clear(); n.Clear(); c.Clear(); t.Clear(); }

        public static Color Glow(Color col, float glow) { col.a = glow; return col; }

        int V(Vector3 p, Vector3 nn, Color col) { v.Add(p); n.Add(nn); c.Add(col); return v.Count - 1; }
        void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
        void Quad(int a, int b, int d, int e) { Tri(a, b, d); Tri(a, d, e); }

        // ------------------------------------------------------------------ primitives

        /// <summary>A box (flat faces) at `centre`, `size`, turned by `rot`.</summary>
        public void Box(Vector3 centre, Vector3 size, Quaternion rot, Color col) => Box(centre, size, rot, col, col, col);

        /// <summary>A box whose top / sides / bottom take their own colours (stylised shading baked in).</summary>
        public void Box(Vector3 centre, Vector3 size, Quaternion rot, Color top, Color side, Color bottom)
        {
            Vector3 h = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                Vector3 nn = f switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.up, 3 => Vector3.down, 4 => Vector3.forward, _ => Vector3.back };
                Vector3 u = Mathf.Abs(nn.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(nn, u);
                Color col = f == 2 ? top : f == 3 ? bottom : side;
                Vector3 nw = rot * nn;
                int a = V(centre + rot * Vector3.Scale(nn - u - w, h), nw, col);
                int b = V(centre + rot * Vector3.Scale(nn + u - w, h), nw, col);
                int d = V(centre + rot * Vector3.Scale(nn + u + w, h), nw, col);
                int e = V(centre + rot * Vector3.Scale(nn - u + w, h), nw, col);
                Quad(a, b, d, e);
            }
        }

        public delegate Color ColourAt(Vector3 local, Vector3 normal, float u, float v);

        /// <summary>A torus lying in the local XZ plane (hole along local Y).</summary>
        public void Torus(Vector3 centre, Quaternion rot, float R, float r, int segU, int segV, ColourAt colour, float squashY = 1f)
        {
            int start = v.Count;
            for (int i = 0; i <= segU; i++)
            {
                float u = i / (float)segU, a = u * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= segV; j++)
                {
                    float vv = j / (float)segV, b = vv * Mathf.PI * 2f;
                    Vector3 nl = dir * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    Vector3 pl = dir * (R + r * Mathf.Cos(b)) + Vector3.up * (r * Mathf.Sin(b) * squashY);
                    Vector3 nn = new Vector3(nl.x, nl.y / Mathf.Max(0.05f, squashY), nl.z).normalized;
                    V(centre + rot * pl, rot * nn, colour(pl, nn, u, vv));
                }
            }
            int row = segV + 1;
            for (int i = 0; i < segU; i++)
                for (int j = 0; j < segV; j++)
                {
                    int a = start + i * row + j, b = a + row;
                    Quad(a, a + 1, b + 1, b);
                }
        }

        public void Sphere(Vector3 centre, Vector3 radii, int seg, Color col) => Sphere(centre, radii, seg, (p, nn, u, w) => col);

        public void Sphere(Vector3 centre, Vector3 radii, int seg, ColourAt colour)
        {
            int start = v.Count, rings = Mathf.Max(3, seg / 2);
            for (int i = 0; i <= rings; i++)
            {
                float vv = i / (float)rings, b = vv * Mathf.PI - Mathf.PI * 0.5f;
                for (int j = 0; j <= seg; j++)
                {
                    float u = j / (float)seg, a = u * Mathf.PI * 2f;
                    Vector3 nn = new Vector3(Mathf.Cos(b) * Mathf.Cos(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Sin(a));
                    Vector3 p = Vector3.Scale(nn, radii);
                    Vector3 nw = new Vector3(nn.x / radii.x, nn.y / radii.y, nn.z / radii.z).normalized;
                    V(centre + p, nw, colour(p, nw, u, vv));
                }
            }
            int row = seg + 1;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = start + i * row + j, b = a + row;
                    Quad(a, b, b + 1, a + 1);
                }
        }

        /// <summary>A frustum / cylinder / cone along local +Y from `baseCentre` (r1 = 0: a cone). Caps optional.</summary>
        public void Frustum(Vector3 baseCentre, Quaternion rot, float r0, float r1, float height, int seg, Color side, Color cap, bool caps = true)
        {
            int start = v.Count;
            float slope = (r0 - r1) / Mathf.Max(1e-4f, height);
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 nn = rot * (d + Vector3.up * slope).normalized;
                V(baseCentre + rot * (d * r0), nn, side);
                V(baseCentre + rot * (d * r1 + Vector3.up * height), nn, side);
            }
            for (int i = 0; i < seg; i++) { int a = start + i * 2; Quad(a, a + 1, a + 3, a + 2); }
            if (!caps) return;
            Disc(baseCentre + rot * (Vector3.up * height), rot, r1, seg, cap, true);
            Disc(baseCentre, rot, r0, seg, cap, false);
        }

        void Disc(Vector3 centre, Quaternion rot, float r, int seg, Color col, bool up)
        {
            if (r <= 1e-4f) return;
            Vector3 nn = rot * (up ? Vector3.up : Vector3.down);
            int mid = V(centre, nn, col);
            int first = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                V(centre + rot * new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), nn, col);
            }
            for (int i = 0; i < seg; i++)
                if (up) Tri(mid, first + i + 1, first + i); else Tri(mid, first + i, first + i + 1);
        }

        /// <summary>A round tube along a polyline (colour per segment index / share along).</summary>
        public void Tube(IList<Vector3> pts, float radius, int seg, System.Func<int, float, Color> colour, bool caps = true)
        {
            if (pts.Count < 2) return;
            Vector3 prevSide = Vector3.zero;
            int start = v.Count, ring = seg + 1;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 fwd = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = i == 0 ? Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.9f ? Vector3.right : Vector3.up).normalized
                                      : Vector3.Cross(Vector3.Cross(fwd, prevSide), fwd).normalized;
                prevSide = side;
                Vector3 up = Vector3.Cross(side, fwd);
                Color col = colour(i, i / (float)(pts.Count - 1));
                for (int j = 0; j <= seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2f;
                    Vector3 nn = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    V(pts[i] + nn * radius, nn, col);
                }
            }
            for (int i = 0; i < pts.Count - 1; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = start + i * ring + j, b = a + ring;
                    Quad(a, b, b + 1, a + 1);
                }
            if (!caps) return;
            Sphere(pts[0], Vector3.one * radius, Mathf.Max(6, seg), colour(0, 0f));
            Sphere(pts[pts.Count - 1], Vector3.one * radius, Mathf.Max(6, seg), colour(pts.Count - 2, 1f));
        }

        /// <summary>A flat shape cut from card: a star-convex outline (fanned from its centre) given `depth`, in the local XY
        /// plane facing local -Z (toward a camera looking down +Z). Front / back in `face`, the cut edge in `edge`.</summary>
        public void Slab(IList<Vector2> outline, float depth, Vector3 centre, Quaternion rot, Color face, Color edge)
        {
            int k = outline.Count;
            Vector2 mid = Vector2.zero;
            foreach (Vector2 p in outline) mid += p;
            mid /= k;
            float hz = depth * 0.5f;
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? -hz : hz;
                Vector3 nn = rot * (side == 0 ? Vector3.back : Vector3.forward);
                int m = V(centre + rot * new Vector3(mid.x, mid.y, z), nn, face);
                int first = v.Count;
                for (int i = 0; i < k; i++) V(centre + rot * new Vector3(outline[i].x, outline[i].y, z), nn, face);
                for (int i = 0; i < k; i++)
                {
                    int a = first + i, b = first + (i + 1) % k;
                    if (side == 0) Tri(m, b, a); else Tri(m, a, b);
                }
            }
            for (int i = 0; i < k; i++)
            {
                Vector2 p0 = outline[i], p1 = outline[(i + 1) % k];
                Vector2 d = (p1 - p0).normalized;
                Vector3 nn = rot * new Vector3(d.y, -d.x, 0f);
                if (Vector2.Dot(new Vector2(d.y, -d.x), (p0 + p1) * 0.5f - mid) < 0f) nn = -nn;
                int a = V(centre + rot * new Vector3(p0.x, p0.y, -hz), nn, edge);
                int b = V(centre + rot * new Vector3(p1.x, p1.y, -hz), nn, edge);
                int dd = V(centre + rot * new Vector3(p1.x, p1.y, hz), nn, edge);
                int e = V(centre + rot * new Vector3(p0.x, p0.y, hz), nn, edge);
                Tri(a, b, dd); Tri(a, dd, e);
                Tri(a, dd, b); Tri(a, e, dd);   // both windings: card edges never vanish whatever the outline's direction
            }
        }

        // ------------------------------------------------------------------ outlines

        public static List<Vector2> Circle(float r, int seg, float sx = 1f, float sy = 1f)
        {
            var o = new List<Vector2>(seg);
            for (int i = 0; i < seg; i++) { float a = i / (float)seg * Mathf.PI * 2f; o.Add(new Vector2(Mathf.Cos(a) * r * sx, Mathf.Sin(a) * r * sy)); }
            return o;
        }

        public static List<Vector2> Star(int points, float outer, float inner, float turn = 90f)
        {
            var o = new List<Vector2>(points * 2);
            for (int i = 0; i < points * 2; i++)
            {
                float a = (turn + i * 180f / points) * Mathf.Deg2Rad, r = i % 2 == 0 ? outer : inner;
                o.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return o;
        }

        /// <summary>A puffy cloud outline: bumps round an ellipse (star-convex).</summary>
        public static List<Vector2> Cloud(float w, float h, int bumps, System.Random rng, int seg = 48)
        {
            var o = new List<Vector2>(seg);
            float[] amp = new float[bumps];
            for (int i = 0; i < bumps; i++) amp[i] = 0.12f + 0.16f * (float)rng.NextDouble();
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                float bump = Mathf.Abs(Mathf.Sin(a * bumps * 0.5f)) * amp[(int)(i / (float)seg * bumps) % bumps];
                float flat = Mathf.Sin(a) < 0f ? 0.55f : 1f;   // flatter underneath
                o.Add(new Vector2(Mathf.Cos(a) * w * (1f + bump), Mathf.Sin(a) * h * flat * (1f + bump * 1.6f)));
            }
            return o;
        }
    }
}
