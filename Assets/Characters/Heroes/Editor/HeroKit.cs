#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Heroes.Build
{
    /// <summary>
    /// One painted face of a hero's block (256 px, sRGB; alpha = glow mask). Shapes are signed-distance fills, in the face's
    /// own coordinates: x -0.5..0.5 to the viewer's right, y -0.5..0.5 toward the head - the same numbers the 3D eye and
    /// parts use, so paint and geometry line up.
    /// </summary>
    public class Tile
    {
        public const int N = 256;
        public readonly Color[] px = new Color[N * N];

        public Tile(Color c) { Fill(c); }

        public Tile Fill(Color c) { c.a = 0f; for (int i = 0; i < px.Length; i++) px[i] = c; return this; }

        public Tile Paint(Func<float, float, float> sdf, Color c, float glow = 0f, float soft = 0f,
                          float x0 = -0.5f, float y0 = -0.5f, float x1 = 0.5f, float y1 = 0.5f)
        {
            int ix0 = Mathf.Clamp(Mathf.FloorToInt((x0 - soft + 0.5f) * N) - 2, 0, N - 1), ix1 = Mathf.Clamp(Mathf.CeilToInt((x1 + soft + 0.5f) * N) + 2, 0, N - 1);
            int iy0 = Mathf.Clamp(Mathf.FloorToInt((y0 - soft + 0.5f) * N) - 2, 0, N - 1), iy1 = Mathf.Clamp(Mathf.CeilToInt((y1 + soft + 0.5f) * N) + 2, 0, N - 1);
            float aa = 1f / N + soft;
            for (int y = iy0; y <= iy1; y++)
                for (int x = ix0; x <= ix1; x++)
                {
                    float d = sdf((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f);
                    float a = Mathf.Clamp01(0.5f - d / aa) * c.a;
                    if (a <= 0f) continue;
                    int i = y * N + x;
                    Color p = px[i];
                    p.r += (c.r - p.r) * a; p.g += (c.g - p.g) * a; p.b += (c.b - p.b) * a; p.a += (glow - p.a) * a;
                    px[i] = p;
                }
            return this;
        }

        /// <summary>Multiplies the colour by k(x, y).</summary>
        public Tile Mul(Func<float, float, float> k)
        {
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float f = k((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f);
                    int i = y * N + x;
                    Color p = px[i];
                    p.r *= f; p.g *= f; p.b *= f;
                    px[i] = p;
                }
            return this;
        }

        public Tile Disc(float x, float y, float r, Color c, float glow = 0f, float soft = 0f)
            => Paint((u, v) => Mathf.Sqrt((u - x) * (u - x) + (v - y) * (v - y)) - r, c, glow, soft, x - r, y - r, x + r, y + r);

        public Tile Ring(float x, float y, float r, float w, Color c, float glow = 0f, float soft = 0f)
            => Paint((u, v) => Mathf.Abs(Mathf.Sqrt((u - x) * (u - x) + (v - y) * (v - y)) - r) - w * 0.5f, c, glow, soft, x - r - w, y - r - w, x + r + w, y + r + w);

        public Tile Ellipse(float x, float y, float rx, float ry, Color c, float rot = 0f, float glow = 0f, float soft = 0f)
        {
            float cs = Mathf.Cos(-rot * Mathf.Deg2Rad), sn = Mathf.Sin(-rot * Mathf.Deg2Rad), m = Mathf.Max(rx, ry), k = Mathf.Min(rx, ry);
            return Paint((u, v) =>
            {
                float px2 = (u - x) * cs - (v - y) * sn, py2 = (u - x) * sn + (v - y) * cs;
                return (Mathf.Sqrt(px2 * px2 / (rx * rx) + py2 * py2 / (ry * ry)) - 1f) * k;
            }, c, glow, soft, x - m, y - m, x + m, y + m);
        }

        public Tile Box(float x, float y, float hw, float hh, Color c, float round = 0f, float rot = 0f, float glow = 0f, float soft = 0f)
        {
            float cs = Mathf.Cos(-rot * Mathf.Deg2Rad), sn = Mathf.Sin(-rot * Mathf.Deg2Rad), m = Mathf.Sqrt(hw * hw + hh * hh);
            round = Mathf.Min(round, Mathf.Min(hw, hh));
            return Paint((u, v) =>
            {
                float px2 = Mathf.Abs((u - x) * cs - (v - y) * sn) - (hw - round), py2 = Mathf.Abs((u - x) * sn + (v - y) * cs) - (hh - round);
                float ox = Mathf.Max(px2, 0f), oy = Mathf.Max(py2, 0f);
                return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(px2, py2), 0f) - round;
            }, c, glow, soft, x - m, y - m, x + m, y + m);
        }

        public Tile Line(float ax, float ay, float bx, float by, float w, Color c, float glow = 0f, float soft = 0f)
        {
            float dx = bx - ax, dy = by - ay, l2 = Mathf.Max(1e-8f, dx * dx + dy * dy);
            return Paint((u, v) =>
            {
                float h = Mathf.Clamp01(((u - ax) * dx + (v - ay) * dy) / l2);
                float qx = u - ax - dx * h, qy = v - ay - dy * h;
                return Mathf.Sqrt(qx * qx + qy * qy) - w * 0.5f;
            }, c, glow, soft, Mathf.Min(ax, bx) - w, Mathf.Min(ay, by) - w, Mathf.Max(ax, bx) + w, Mathf.Max(ay, by) + w);
        }

        /// <summary>A convex polygon: x0, y0, x1, y1, ... (either winding).</summary>
        public Tile Poly(Color c, float glow, params float[] p)
        {
            int n = p.Length / 2;
            float area = 0f, minX = 9f, minY = 9f, maxX = -9f, maxY = -9f;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                area += p[i * 2] * p[j * 2 + 1] - p[j * 2] * p[i * 2 + 1];
                minX = Mathf.Min(minX, p[i * 2]); maxX = Mathf.Max(maxX, p[i * 2]);
                minY = Mathf.Min(minY, p[i * 2 + 1]); maxY = Mathf.Max(maxY, p[i * 2 + 1]);
            }
            float sign = area >= 0f ? 1f : -1f;
            return Paint((u, v) =>
            {
                float d = -9f;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    float ex = p[j * 2] - p[i * 2], ey = p[j * 2 + 1] - p[i * 2 + 1];
                    float len = Mathf.Sqrt(ex * ex + ey * ey) + 1e-8f;
                    // distance outside this edge (positive = outside for a CCW polygon)
                    float o = ((u - p[i * 2]) * ey - (v - p[i * 2 + 1]) * ex) / len * sign;
                    if (o > d) d = o;
                }
                return d;
            }, c, glow, 0f, minX, minY, maxX, maxY);
        }

        /// <summary>A soft dark halo round a disc: the contact shadow under a raised eye or plate.</summary>
        public Tile Shadow(float x, float y, float r, float amount, float width = 0.07f)
            => Mul((u, v) => 1f - amount * (1f - Mathf.SmoothStep(0f, width, Mathf.Sqrt((u - x) * (u - x) + (v - y) * (v - y)) - r)));

        /// <summary>Darkens toward the face's edges (reads as a slightly pillowed block).</summary>
        public Tile Vignette(float amount)
            => Mul((u, v) => 1f - amount * Mathf.Pow(Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) * 2f, 3f));

        /// <summary>Vertical light: multiplies by `bottom` at the rail side up to `top` at the head.</summary>
        public Tile Shade(float bottom, float top) => Mul((u, v) => Mathf.Lerp(bottom, top, v + 0.5f));

        static float Hash(int x, int y, int s)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + s * 974711;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        static float VNoise(float x, float y, int s)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(xi, yi, s), Hash(xi + 1, yi, s), fx), Mathf.Lerp(Hash(xi, yi + 1, s), Hash(xi + 1, yi + 1, s), fx), fy);
        }

        public static float Fbm(float x, float y, int s) => VNoise(x, y, s) * 0.65f + VNoise(x * 2.3f, y * 2.3f, s + 7) * 0.35f;

        /// <summary>Organic patches (rust, grime, moss): `cover` 0..1 of the face, `edge` pulls them toward the borders.</summary>
        public Tile Blotch(Color c, float scale, float cover, int seed, float edge = 0f, float glow = 0f)
            => Paint((u, v) =>
            {
                float n = Fbm((u + 0.5f) * scale, (v + 0.5f) * scale, seed) + edge * Mathf.Pow(Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) * 2f, 4f);
                return (1f - cover - n) * (0.5f / scale);
            }, c, glow);

        public Tile Speckle(Color c, int count, float rMin, float rMax, int seed, float glow = 0f)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
                Disc((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, Mathf.Lerp(rMin, rMax, (float)rng.NextDouble()), c, glow);
            return this;
        }

        /// <summary>A hole pressed into the face: a light lower lip under a dark pit.</summary>
        public Tile Dent(float x, float y, float rx, float ry, Color pit, Color lip, float rot = 0f)
            => Ellipse(x, y - ry * 0.22f, rx * 1.08f, ry * 1.08f, lip, rot).Ellipse(x, y, rx, ry, pit, rot);

        /// <summary>A raised plate: a drop shadow, the plate, a light top edge.</summary>
        public Tile Plate(float x, float y, float hw, float hh, Color c, float round = 0.02f, float rot = 0f)
        {
            Box(x, y - 0.018f, hw, hh, new Color(0f, 0f, 0f, 0.35f), round, rot);
            Box(x, y, hw, hh, c, round, rot);
            Color hi = Color.Lerp(c, Color.white, 0.35f);
            float cs = Mathf.Cos(rot * Mathf.Deg2Rad), sn = Mathf.Sin(rot * Mathf.Deg2Rad), k = hh - 0.012f, w = hw - round;
            return Line(x - sn * k - cs * w, y + cs * k - sn * w, x - sn * k + cs * w, y + cs * k + sn * w, 0.012f, hi);
        }

        public Tile Rivet(float x, float y, float r, Color c)
            => Disc(x, y - r * 0.35f, r * 1.1f, new Color(0f, 0f, 0f, 0.4f)).Disc(x, y, r, c).Disc(x - r * 0.3f, y + r * 0.3f, r * 0.35f, Color.Lerp(c, Color.white, 0.5f));

        /// <summary>The place the 3D eye sits on: a contact shadow, and a flat painted eye under it (what a plain cube with this
        /// material shows - the menu's ghost runners).</summary>
        public Tile Socket(float x, float y, float r, Color white, Color pupil, float shadow = 0.5f)
            => Shadow(x, y - 0.03f, r, shadow, 0.08f).Disc(x, y, r, white).Disc(x, y, r * 0.45f, pupil);

        /// <summary>FACE | SIDE over TOP | BACK, as Heroes/HeroBody reads it.</summary>
        public static Texture2D Atlas(Tile face, Tile side, Tile top, Tile back)
        {
            var tex = new Texture2D(N * 2, N * 2, TextureFormat.RGBA32, false);
            var all = new Color[N * 2 * N * 2];
            void Blit(Tile t, int ox, int oy)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                        all[(oy + y) * N * 2 + ox + x] = t.px[y * N + x];
            }
            Blit(face, 0, N); Blit(side, N, N); Blit(top, 0, 0); Blit(back, N, 0);
            tex.SetPixels(all);
            tex.Apply();
            return tex;
        }
    }

    /// <summary>
    /// Vertex-coloured geometry for Heroes/HeroPart: boxes, cylinders, spheres, rings, prisms, tubes. Colours are given in sRGB
    /// and stored linear; `glow` goes in the vertex alpha. Triangles are wound from the outward direction, so a shape cannot
    /// come out inside-out.
    /// </summary>
    public class Part
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Color> c = new List<Color>();
        readonly List<int> t = new List<int>();
        Matrix4x4 m = Matrix4x4.identity;
        static bool Lin => QualitySettings.activeColorSpace == ColorSpace.Linear;

        public bool Empty => v.Count == 0;

        static Color Col(Color col, float glow) { Color o = Lin ? col.linear : col; o.a = glow; return o; }

        /// <summary>Everything added after this is moved / turned / scaled by it.</summary>
        public Part At(Vector3 pos, Vector3 euler = default, float scale = 1f) { m = Matrix4x4.TRS(pos, Quaternion.Euler(euler), Vector3.one * scale); return this; }
        public Part At(Vector3 pos, Vector3 euler, Vector3 scale) { m = Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale); return this; }
        public Part Origin() { m = Matrix4x4.identity; return this; }

        int Add(Vector3 p, Vector3 nn, Color col)
        {
            v.Add(m.MultiplyPoint3x4(p));
            Vector3 w = m.inverse.transpose.MultiplyVector(nn);
            n.Add(w.sqrMagnitude > 1e-12f ? w.normalized : Vector3.up);
            c.Add(col);
            return v.Count - 1;
        }

        // outward is in the part's final space.
        void Tri(int a, int b, int d, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[d] - v[a]), outward) < 0f) { t.Add(a); t.Add(d); t.Add(b); }
            else { t.Add(a); t.Add(b); t.Add(d); }
        }

        void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Color col)
        {
            int a = Add(p0, normal, col), b = Add(p1, normal, col), d = Add(p2, normal, col), e = Add(p3, normal, col);
            Vector3 o = n[a];
            Tri(a, b, d, o); Tri(a, d, e, o);
        }

        public Part Box(Vector3 center, Vector3 size, Color col, Vector3 euler = default, float glow = 0f)
        {
            Quaternion q = Quaternion.Euler(euler);
            Vector3 h = size * 0.5f;
            Color cc = Col(col, glow);
            Vector3[] ax = { Vector3.right, Vector3.up, Vector3.forward };
            for (int i = 0; i < 3; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 nn = ax[i] * s, u = ax[(i + 1) % 3], w = ax[(i + 2) % 3];
                    float hn = h[i], hu = h[(i + 1) % 3], hw = h[(i + 2) % 3];
                    Vector3 o = nn * hn;
                    Quad(center + q * (o - u * hu - w * hw), center + q * (o + u * hu - w * hw),
                         center + q * (o + u * hu + w * hw), center + q * (o - u * hu + w * hw), q * nn, cc);
                }
            return this;
        }

        static void Basis(Vector3 axis, out Vector3 u, out Vector3 w)
        {
            u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            w = Vector3.Cross(axis, u).normalized;
        }

        /// <summary>A cylinder / cone / frustum from a to b.</summary>
        public Part Cyl(Vector3 a, Vector3 b, float r0, float r1, Color col, int sides = 12, float glow = 0f, bool capA = true, bool capB = true)
        {
            Vector3 axis = (b - a).normalized;
            float len = Vector3.Distance(a, b);
            Basis(axis, out Vector3 u, out Vector3 w);
            Color cc = Col(col, glow);
            int baseIdx = v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float ang = i * (Mathf.PI * 2f / sides);
                Vector3 rad = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                Vector3 nn = (rad + axis * ((r0 - r1) / Mathf.Max(1e-5f, len))).normalized;
                Add(a + rad * r0, nn, cc);
                Add(b + rad * r1, nn, cc);
            }
            for (int i = 0; i < sides; i++)
            {
                int i0 = baseIdx + i * 2, i1 = i0 + 1, j0 = i0 + 2, j1 = i0 + 3;
                Vector3 o = n[i0] + n[j0];
                Tri(i0, i1, j0, o); Tri(j0, i1, j1, o);
            }
            if (capA && r0 > 1e-4f) Cap(a, -axis, u, w, r0, sides, cc);
            if (capB && r1 > 1e-4f) Cap(b, axis, u, w, r1, sides, cc);
            return this;
        }

        void Cap(Vector3 p, Vector3 normal, Vector3 u, Vector3 w, float r, int sides, Color cc)
        {
            int ctr = Add(p, normal, cc);
            int first = v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float ang = i * (Mathf.PI * 2f / sides);
                Add(p + (u * Mathf.Cos(ang) + w * Mathf.Sin(ang)) * r, normal, cc);
            }
            Vector3 o = n[ctr];
            for (int i = 0; i < sides; i++) Tri(ctr, first + i, first + i + 1, o);
        }

        /// <summary>A flat disc lying on `normal` (a thin cylinder, `thick` deep, standing out along the normal).</summary>
        public Part Disc(Vector3 center, Vector3 normal, float r, float thick, Color col, int sides = 20, float glow = 0f)
            => Cyl(center, center + normal.normalized * thick, r, r, col, sides, glow, false, true);

        /// <summary>A flat-topped ring (an annulus `height` tall along `axis`).</summary>
        public Part Ring(Vector3 center, Vector3 axis, float rOut, float rIn, float height, Color col, int sides = 20, float glow = 0f)
        {
            axis = axis.normalized;
            Basis(axis, out Vector3 u, out Vector3 w);
            Color cc = Col(col, glow);
            Vector3 top = center + axis * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * (Mathf.PI * 2f / sides), a1 = (i + 1) * (Mathf.PI * 2f / sides);
                Vector3 r0 = u * Mathf.Cos(a0) + w * Mathf.Sin(a0), r1 = u * Mathf.Cos(a1) + w * Mathf.Sin(a1);
                // outer wall (smooth), inner wall, top
                int a = Add(center + r0 * rOut, r0, cc), b = Add(top + r0 * rOut, r0, cc), d = Add(top + r1 * rOut, r1, cc), e = Add(center + r1 * rOut, r1, cc);
                Vector3 o = n[a] + n[e];
                Tri(a, b, d, o); Tri(a, d, e, o);
                a = Add(center + r0 * rIn, -r0, cc); b = Add(top + r0 * rIn, -r0, cc); d = Add(top + r1 * rIn, -r1, cc); e = Add(center + r1 * rIn, -r1, cc);
                o = n[a] + n[e];
                Tri(a, b, d, o); Tri(a, d, e, o);
                Quad(top + r0 * rIn, top + r0 * rOut, top + r1 * rOut, top + r1 * rIn, axis, cc);
            }
            return this;
        }

        public Part Sphere(Vector3 center, Vector3 radii, Color col, float glow = 0f, int lon = 12, int lat = 8, Color? low = null)
        {
            int baseIdx = v.Count;
            for (int j = 0; j <= lat; j++)
            {
                float phi = Mathf.PI * j / lat;
                float y = Mathf.Cos(phi), s = Mathf.Sin(phi);
                Color cc = Col(low.HasValue ? Color.Lerp(low.Value, col, y * 0.5f + 0.5f) : col, glow);
                for (int i = 0; i <= lon; i++)
                {
                    float th = Mathf.PI * 2f * i / lon;
                    Vector3 d = new Vector3(s * Mathf.Cos(th), y, s * Mathf.Sin(th));
                    Vector3 nn = new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z).normalized;
                    Add(center + Vector3.Scale(d, radii), nn, cc);
                }
            }
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = baseIdx + j * (lon + 1) + i, b = a + 1, d = a + lon + 1, e = d + 1;
                    Vector3 o = n[a] + n[e];
                    if (j > 0) Tri(a, b, d, o);
                    if (j < lat - 1) Tri(b, e, d, o);
                }
            return this;
        }

        public Part Sphere(Vector3 center, float r, Color col, float glow = 0f, int lon = 12, int lat = 8, Color? low = null)
            => Sphere(center, Vector3.one * r, col, glow, lon, lat, low);

        /// <summary>A convex polygon pushed along `extrude` (ears, fins, crest plates, bow ties).</summary>
        public Part Prism(Vector3[] poly, Vector3 extrude, Color col, float glow = 0f)
        {
            Color cc = Col(col, glow);
            Vector3 centre = Vector3.zero;
            foreach (Vector3 p in poly) centre += p;
            centre = centre / poly.Length + extrude * 0.5f;
            Vector3 dir = extrude.normalized;
            for (int side = 0; side < 2; side++)
            {
                Vector3 off = side == 0 ? Vector3.zero : extrude, nn = side == 0 ? -dir : dir;
                int first = v.Count;
                foreach (Vector3 p in poly) Add(p + off, nn, cc);
                Vector3 o = n[first];
                for (int i = 1; i < poly.Length - 1; i++) Tri(first, first + i, first + i + 1, o);
            }
            for (int i = 0; i < poly.Length; i++)
            {
                Vector3 a = poly[i], b = poly[(i + 1) % poly.Length];
                Vector3 nn = Vector3.Cross(b - a, extrude).normalized;
                if (Vector3.Dot(nn, (a + b) * 0.5f + extrude * 0.5f - centre) < 0f) nn = -nn;
                Quad(a, b, b + extrude, a + extrude, nn, cc);
            }
            return this;
        }

        /// <summary>A round tube along a path, r0 at the start to r1 at the end (antlers, cables, bands).</summary>
        public Part Tube(Vector3[] path, float r0, float r1, Color col, int sides = 7, float glow = 0f)
        {
            Color cc = Col(col, glow);
            int baseIdx = v.Count;
            Vector3 u = Vector3.zero, w = Vector3.zero;
            for (int k = 0; k < path.Length; k++)
            {
                Vector3 tg = (path[Mathf.Min(path.Length - 1, k + 1)] - path[Mathf.Max(0, k - 1)]).normalized;
                if (k == 0) Basis(tg, out u, out w);
                else { u = (u - tg * Vector3.Dot(u, tg)).normalized; w = Vector3.Cross(tg, u).normalized; }
                float r = Mathf.Lerp(r0, r1, k / (float)(path.Length - 1));
                for (int i = 0; i <= sides; i++)
                {
                    float ang = i * (Mathf.PI * 2f / sides);
                    Vector3 rad = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                    Add(path[k] + rad * r, rad, cc);
                }
            }
            for (int k = 0; k < path.Length - 1; k++)
                for (int i = 0; i < sides; i++)
                {
                    int a = baseIdx + k * (sides + 1) + i, b = a + 1, d = a + sides + 1, e = d + 1;
                    Vector3 o = n[a] + n[e];
                    Tri(a, d, b, o); Tri(b, d, e, o);
                }
            Vector3 t0 = (path[0] - path[1]).normalized, t1 = (path[path.Length - 1] - path[path.Length - 2]).normalized;
            Basis(t0, out Vector3 cu, out Vector3 cw);
            if (r0 > 1e-3f) Cap(path[0], t0, cu, cw, r0, sides, cc);
            Basis(t1, out cu, out cw);
            if (r1 > 1e-3f) Cap(path[path.Length - 1], t1, cu, cw, r1, sides, cc);
            return this;
        }

        /// <summary>Points along an arc from a to b bulging toward `bulge` (headphone bands, antler curves).</summary>
        public static Vector3[] Arc(Vector3 a, Vector3 b, Vector3 bulge, int steps = 8)
        {
            var p = new Vector3[steps + 1];
            Vector3 mid = (a + b) * 0.5f + bulge;
            for (int i = 0; i <= steps; i++)
            {
                float k = i / (float)steps;
                p[i] = Vector3.Lerp(Vector3.Lerp(a, mid, k), Vector3.Lerp(mid, b, k), k);
            }
            return p;
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>A hero's eye, in face coordinates (x right, y up; it stands out of the face).</summary>
    public class EyeSpec
    {
        public float x = 0f, y = 0f;
        [Tooltip("Half size of the white.")]
        public float r = 0.31f;
        [Tooltip("0 round, 1 box (r tall, r * aspect wide).")]
        public int shape = 0;
        public float aspect = 1f;
        public Color rim = new Color(0.1f, 0.08f, 0.1f), white = Color.white, iris = new Color(0.2f, 0.5f, 1f), pupil = new Color(0.08f, 0.05f, 0.1f), glint = Color.white;
        public float rimW = 0.04f, rimH = 0.05f;
        [Tooltip("Sizes as a share of r.")]
        public float irisR = 0.58f, pupilR = 0.3f, glintR = 0.13f;
        public float glowWhite = 0f, glowIris = 0f, glowPupil = 0f, glowRim = 0f;
        [Tooltip("1 = the pupil is a tall slit.")]
        public float pupilAspect = 1f;
        public bool lid;
        public Color lidColor = Color.black;
        [Tooltip("Degrees: + = the lid's inner (viewer-left) end is lower.")]
        public float lidTilt = 0f;
        [Tooltip("Share of the eye's height the lid hides, from the top.")]
        public float lidCover = 0.25f;
        public int lashes = 0;
        public Color lashColor = Color.black;
    }

    public class CapeSpec
    {
        public string name = "Cape";
        public int columns = 5, rows = 6;
        public float width = 0.74f, length = 0.8f, flare = 1.18f;
        public Vector3 shoulder = new Vector3(0f, 0.44f, -0.53f);
        public Color outer = Color.white, outer2 = new Color(0, 0, 0, 0), lining = Color.gray, pattern = Color.black, hem = Color.white, collar = Color.white;
        public float hemW = 0.1f, collarW = 0f, patternScale = 4f, patternSize = 0.5f, hemDepth = 0.18f, glow = 0f;
        public int patternId = 0, hemShape = 0;
        public float flutter = 1.4f, drag = 2.4f, gravity = 9f;
        [Tooltip("Reuse this material (the second ribbon of a pair).")]
        public Material shared;
    }

    public class SkinSpec
    {
        public string id, displayName, tagline;
        public SkinRarity rarity;
        public int price;
        public Color ui, trailHead, trailMid, trailTail;
        public string burst;        // Burst_<x> from Checkpoints/Shop/Particles, or null
        public string attach;       // Attach_<x> from Checkpoints/Shop/Particles (or a hero one), or null
    }

    /// <summary>Builds one hero prefab: the block, the eye, parts, springs, hair and cloth, saved under Assets/Characters.</summary>
    public class Kit
    {
        public const string Root = "Assets/Characters/Heroes";
        public const string GenRoot = Root + "/Generated";
        public const string PrefabDir = "Assets/Characters/Prefabs";

        public readonly string name, dir;
        public readonly GameObject root;
        public readonly Transform rig, faceRig;
        public readonly HeroCharacter hero;
        public Material bodyMat;
        readonly List<HeroCloth> cloths = new List<HeroCloth>();
        readonly List<HeroStrands> strands = new List<HeroStrands>();
        readonly List<HeroSpring> springs = new List<HeroSpring>();
        int meshCount;

        public Kit(string name)
        {
            this.name = name;
            dir = GenRoot + "/" + name;
            Ensure(dir);   // assets are overwritten in place (Save): their GUIDs never change, so nothing that points at them breaks
            Ensure(PrefabDir);
            root = new GameObject("Hero_" + name);
            hero = root.AddComponent<HeroCharacter>();
            rig = Child("Rig", root.transform);
            faceRig = Child("FaceRig", rig);
            faceRig.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            hero.rig = rig;
            hero.faceRig = faceRig;
        }

        readonly HashSet<string> written = new HashSet<string>();

        /// <summary>Writes a generated asset: over the one already at `path` when there is one (same GUID), else as a new asset.</summary>
        public T Save<T>(T obj, string path) where T : UnityEngine.Object
        {
            written.Add(path);
            obj.name = Path.GetFileNameWithoutExtension(path);
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null) { AssetDatabase.CreateAsset(obj, path); return obj; }
            EditorUtility.CopySerialized(obj, existing);
            UnityEngine.Object.DestroyImmediate(obj);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        public static void Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int cut = path.LastIndexOf('/');
            Ensure(path.Substring(0, cut));
            AssetDatabase.CreateFolder(path.Substring(0, cut), path.Substring(cut + 1));
        }

        public static Transform Child(string n, Transform parent, Vector3 pos = default)
        {
            var go = new GameObject(n);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go.transform;
        }

        public static Material Shared(string file, string shader, Action<Material> setup)
        {
            string path = Root + "/Materials/" + file + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Ensure(Root + "/Materials");
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find(shader);
            setup(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Rigid parts: crisp tones like the block.</summary>
        public static Material PartMat => Shared("M_HeroPart", "Heroes/HeroPart", m =>
        {
            m.SetFloat("_TopSharpness", 5f); m.SetFloat("_SideSoft", 0.12f); m.SetFloat("_Rim", 0.14f); m.SetFloat("_Glow", 0.14f);
            m.SetFloat("_ShadeShade", 0.7f); m.SetFloat("_BottomShade", 0.48f); m.SetFloat("_Emission", 1.6f); m.SetFloat("_Cull", 2f);
        });

        /// <summary>Hair and other round, soft things: softer tones and a stronger rim so curls catch the light.</summary>
        public static Material HairMat => Shared("M_HeroHair", "Heroes/HeroPart", m =>
        {
            m.SetFloat("_TopSharpness", 1.6f); m.SetFloat("_SideSoft", 0.45f); m.SetFloat("_Rim", 0.4f); m.SetFloat("_RimPower", 2.2f); m.SetFloat("_Glow", 0.1f);
            m.SetFloat("_ShadeShade", 0.62f); m.SetFloat("_BottomShade", 0.42f); m.SetFloat("_Emission", 1.8f); m.SetFloat("_Cull", 2f);
        });

        static void Quiet(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>The block. `bottom` is the colour of the face on the rail; `tweak` adjusts the material (edge line, glow).</summary>
        public void Body(Tile face, Tile side, Tile top, Tile back, Color bottom, Action<Material> tweak = null)
        {
            string png = dir + "/" + name + "_Faces.png";
            Texture2D atlas = Tile.Atlas(face, side, top, back);
            File.WriteAllBytes(png, atlas.EncodeToPNG());
            written.Add(png);
            UnityEngine.Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(png);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = false;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.maxTextureSize = 512;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();

            bodyMat = new Material(Shader.Find("Heroes/HeroBody")) { name = "M_" + name + "_Body" };
            bodyMat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            bodyMat.SetColor("_BottomColor", bottom);
            tweak?.Invoke(bodyMat);
            bodyMat = Save(bodyMat, dir + "/M_" + name + "_Body.mat");

            var go = new GameObject("Body");
            go.transform.SetParent(rig, false);
            go.transform.SetAsFirstSibling();
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = bodyMat;
            Quiet(r);
            hero.body = r;
        }

        /// <summary>A piece of geometry as its own object (its pivot at `pos` in the parent: what a spring turns it about).</summary>
        public GameObject Add(string n, Part p, Transform parent = null, Vector3 pos = default, bool hair = false)
        {
            Mesh mesh = Save(p.ToMesh(name + "_" + n), dir + "/" + name + "_" + n + "_" + (meshCount++) + ".asset");
            return Add(n, mesh, parent, pos, hair);
        }

        public GameObject Add(string n, Mesh mesh, Transform parent = null, Vector3 pos = default, bool hair = false)
        {
            var go = new GameObject(n);
            go.transform.SetParent(parent != null ? parent : rig, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = hair ? HairMat : PartMat;
            Quiet(r);
            return go;
        }

        public HeroSpring Spring(GameObject go, float length, float stiffness, float damping, float drag, float maxAngle,
                                 float flutter = 0f, float stretch = 0f, float gravity = 0f, Vector3? axis = null)
        {
            var s = go.AddComponent<HeroSpring>();
            s.axis = axis ?? Vector3.up;
            s.length = length; s.stiffness = stiffness; s.damping = damping; s.drag = drag; s.maxAngle = maxAngle;
            s.flutter = flutter; s.stretch = stretch; s.gravity = gravity;
            springs.Add(s);
            return s;
        }

        public HeroStrands Strands(string n, List<HeroStrands.Strand> list, int segments = 5, int sides = 5, Action<HeroStrands> tweak = null, bool hair = true)
        {
            var go = new GameObject(n);
            go.transform.SetParent(rig, false);
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = hair ? HairMat : PartMat;
            Quiet(r);
            var s = go.AddComponent<HeroStrands>();
            s.strandList = list.ToArray();
            s.segments = segments;
            s.sides = sides;
            tweak?.Invoke(s);
            strands.Add(s);
            return s;
        }

        public static HeroStrands.Strand Strand(Vector3 root, Vector3 dir, float length, float radius, float tipRadius, Color rootColor, Color tipColor,
                                                float droop = 0.5f, float sweep = 0.2f, float bandAt = -1f, Color bandColor = default, float glow = 0f)
            => new HeroStrands.Strand { root = root, dir = dir, length = length, radius = radius, tipRadius = tipRadius, rootColor = rootColor, tipColor = tipColor,
                                        droop = droop, sweep = sweep, bandAt = bandAt, bandColor = bandColor, glow = glow };

        public HeroCloth Cloth(CapeSpec s)
        {
            Material mat = s.shared;
            if (mat == null)
            {
                mat = new Material(Shader.Find("Heroes/HeroCape")) { name = "M_" + name + "_" + s.name };
                mat.SetColor("_OuterColor", s.outer);
                mat.SetColor("_OuterColor2", s.outer2.a > 0f ? s.outer2 : s.outer);
                mat.SetColor("_LiningColor", s.lining);
                mat.SetColor("_PatternColor", s.pattern);
                mat.SetColor("_HemColor", s.hem);
                mat.SetFloat("_HemWidth", s.hemW);
                mat.SetColor("_CollarColor", s.collar);
                mat.SetFloat("_CollarWidth", s.collarW);
                mat.SetFloat("_Pattern", s.patternId);
                mat.SetFloat("_PatternScale", s.patternScale);
                mat.SetFloat("_PatternSize", s.patternSize);
                mat.SetFloat("_HemShape", s.hemShape);
                mat.SetFloat("_HemDepth", s.hemDepth);
                mat.SetFloat("_Glow", s.glow);
                mat = Save(mat, dir + "/M_" + name + "_" + s.name + ".mat");
            }
            var go = new GameObject(s.name);
            go.transform.SetParent(rig, false);
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            Quiet(r);
            var c = go.AddComponent<HeroCloth>();
            c.columns = s.columns; c.rows = s.rows; c.width = s.width; c.length = s.length; c.flare = s.flare; c.shoulder = s.shoulder;
            c.flutter = s.flutter; c.drag = s.drag; c.gravity = s.gravity;
            cloths.Add(c);
            return c;
        }

        /// <summary>The eye on the face rig: a rim that stays, a white that blinks, an iris / pupil / glint that looks around,
        /// an optional lid (anger, sleepiness) and lashes.</summary>
        public void Eye(EyeSpec e, Transform holder = null, float plane = 0.5f)
        {
            holder = holder != null ? holder : faceRig;
            Vector3 c = new Vector3(e.x, e.y, -plane);
            Vector3 outward = Vector3.back;
            float hw = e.r * (e.shape == 1 ? e.aspect : 1f), hh = e.r;

            var frame = new Part();
            if (e.rimW > 0f)
            {
                if (e.shape == 0) frame.Ring(Vector3.zero, outward, e.r + e.rimW, e.r - 0.012f, e.rimH, e.rim, 28, e.glowRim);
                else
                {
                    float w = e.rimW, z = -e.rimH * 0.5f;
                    frame.Box(new Vector3(0f, hh + w * 0.5f, z), new Vector3(hw * 2f + w * 2f, w, e.rimH), e.rim, default, e.glowRim);
                    frame.Box(new Vector3(0f, -hh - w * 0.5f, z), new Vector3(hw * 2f + w * 2f, w, e.rimH), e.rim, default, e.glowRim);
                    frame.Box(new Vector3(hw + w * 0.5f, 0f, z), new Vector3(w, hh * 2f, e.rimH), e.rim, default, e.glowRim);
                    frame.Box(new Vector3(-hw - w * 0.5f, 0f, z), new Vector3(w, hh * 2f, e.rimH), e.rim, default, e.glowRim);
                }
            }
            for (int i = 0; i < e.lashes; i++)
            {
                float a = (i - (e.lashes - 1) * 0.5f) * 24f;
                frame.At(Vector3.zero, new Vector3(0f, 0f, -a));
                frame.Box(new Vector3(0f, e.r + e.rimW + 0.05f, -0.03f), new Vector3(0.035f, 0.12f, 0.035f), e.lashColor);
                frame.Origin();
            }
            if (!frame.Empty) Add("EyeFrame", frame, holder, c);

            var white = new Part();
            if (e.shape == 0) white.Disc(Vector3.zero, outward, e.r, 0.034f, e.white, 28, e.glowWhite);
            else white.Box(new Vector3(0f, 0f, -0.017f), new Vector3(hw * 2f, hh * 2f, 0.034f), e.white, default, e.glowWhite);
            GameObject open = Add("EyeOpen", white, holder, c);
            hero.eyeOpen = open.transform;

            var pup = new Part();
            float ir = e.r * e.irisR, pr = e.r * e.pupilR;
            if (e.irisR > 0f)
            {
                if (e.shape == 0) pup.Disc(new Vector3(0f, 0f, -0.03f), outward, ir, 0.016f, e.iris, 24, e.glowIris);
                else pup.Box(new Vector3(0f, 0f, -0.04f), new Vector3(ir * 2f * Mathf.Min(1.4f, e.aspect), ir * 2f, 0.016f), e.iris, default, e.glowIris);
            }
            if (e.pupilR > 0f)
            {
                if (e.shape == 0 && Mathf.Approximately(e.pupilAspect, 1f)) pup.Disc(new Vector3(0f, 0f, -0.042f), outward, pr, 0.014f, e.pupil, 20, e.glowPupil);
                else pup.Box(new Vector3(0f, 0f, -0.05f), new Vector3(pr * 2f / Mathf.Max(1f, e.pupilAspect), pr * 2f * Mathf.Min(1.9f, e.pupilAspect), 0.014f), e.pupil, default, e.glowPupil);
            }
            if (e.glintR > 0f)
            {
                float gr = e.r * e.glintR, go = Mathf.Max(ir, pr);
                pup.Disc(new Vector3(-go * 0.42f, go * 0.42f, -0.054f), outward, gr, 0.01f, e.glint, 12, 0.6f);
                pup.Disc(new Vector3(go * 0.3f, -go * 0.36f, -0.054f), outward, gr * 0.5f, 0.01f, e.glint, 10, 0.6f);
            }
            GameObject pupil = Add("Pupil", pup, open.transform, Vector3.zero);
            hero.pupil = pupil.transform;
            hero.maxPupilOffset = Mathf.Max(0.02f, (e.r - Mathf.Max(ir, pr)) * 0.82f);
            hero.idleWander = hero.maxPupilOffset * 0.14f;

            if (e.lid)
            {
                var lid = new Part();
                float lidH = e.r * 0.95f, bottom = e.r - 2f * e.r * e.lidCover;
                lid.At(Vector3.zero, new Vector3(0f, 0f, e.lidTilt));
                lid.Box(new Vector3(0f, bottom + lidH * 0.5f, -0.06f), new Vector3((hw + e.rimW) * 2.1f, lidH, 0.03f), e.lidColor);
                hero.brow = Add("Lid", lid, holder, c).transform;
            }
        }

        /// <summary>A robot head that turns: the face rig (eyes) rides on it, looking out of its +Z.</summary>
        public Transform Turret(Vector3 pos)
        {
            Transform head = Child("Head", rig, pos);
            faceRig.SetParent(head, false);
            faceRig.localPosition = Vector3.zero;
            faceRig.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            hero.turret = head;
            return head;
        }

        public GameObject Finish()
        {
            hero.cloths = cloths.ToArray();
            hero.strands = strands.ToArray();
            hero.springs = springs.ToArray();
            // drop generated files this build no longer writes (a part that was removed from the definition)
            foreach (string guid in AssetDatabase.FindAssets("", new[] { dir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!written.Contains(p) && !AssetDatabase.IsValidFolder(p)) AssetDatabase.DeleteAsset(p);
            }
            AssetDatabase.SaveAssets();
            string path = PrefabDir + "/Hero_" + name + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
#endif
