using System.Collections.Generic;
using UnityEngine;

namespace CurveLevel.Quest
{
    /// <summary>
    /// The side quests' props, built from <see cref="QuestShapes"/> (vertex colour, alpha = glow): donuts, Christmas neon,
    /// falling blocks, paper-craft space, and the floating islands the journey map shows for each quest. Each returns one
    /// mesh, centred, about 2 units across (scale it where it is used). Flat props face local -Z (the camera, when they hang
    /// in camera space).
    /// </summary>
    public static class QuestProps
    {
        static float R(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();
        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); c.a = 0f; return c; }
        static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        // ================================================================== donuts

        public static readonly string[] DonutNames = { "Strawberry", "Blueberry", "Cherry", "Choco", "Magenta", "Vanilla" };
        static readonly Color[] Icing = { Hex("FF6F9C"), Hex("1E8FA8"), Hex("E8193F"), Hex("3A1C10"), Hex("D6286E"), Hex("FFF1D6") };
        static readonly Color[] Drizzle = { Hex("FFFFFF"), Hex("FFE36E"), Hex("FFD1DC"), Hex("FF5A5A"), Hex("FFFFFF"), Hex("FF6F9C") };
        static readonly Color[] SprinkleCols = { Hex("FFE14D"), Hex("33C7FF"), Hex("FF4FA3"), Hex("FFFFFF"), Hex("7CFF6B"), Hex("FF6A2B"), Hex("B57BFF") };

        /// <summary>A glazed donut (hole along local Y): dough, wavy icing on the top half, sprinkles or drizzle.</summary>
        public static Mesh Donut(int variant, int seed)
        {
            var rng = new System.Random(seed);
            var b = new QuestShapes();
            Color dough = Hex("F09A3E"), doughDark = Hex("C9611E");
            Color ice = Icing[variant % Icing.Length], drip = Drizzle[variant % Drizzle.Length];
            bool drizzle = variant == 3 || variant == 5;
            float wob = R(rng, 0f, 6f);
            const float Rm = 1f, rm = 0.46f;
            b.Torus(Vector3.zero, Quaternion.identity, Rm, rm, 40, 18, (p, nn, u, v) =>
            {
                float edge = -0.12f + 0.09f * Mathf.Sin(u * Mathf.PI * 14f + wob) + 0.05f * Mathf.Sin(u * Mathf.PI * 34f);
                bool iced = nn.y > edge;
                if (!iced) return Color.Lerp(doughDark, dough, Mathf.Clamp01(0.6f + nn.y));
                if (drizzle)
                {
                    float s = Mathf.Sin(u * Mathf.PI * 22f + Mathf.Sin(v * 9f) * 2f);
                    if (s > 0.82f && nn.y > 0.1f) return drip;
                }
                return ice;
            }, 0.82f);
            if (!drizzle)
            {
                int count = 46;
                for (int i = 0; i < count; i++)
                {
                    float u = R(rng, 0f, 1f) * Mathf.PI * 2f, vv = R(rng, 0.25f, 2.9f);   // top half of the tube
                    Vector3 dir = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                    Vector3 nn = (dir * Mathf.Cos(vv) + Vector3.up * Mathf.Sin(vv)).normalized;
                    Vector3 p = dir * (Rm + rm * Mathf.Cos(vv)) + Vector3.up * (rm * Mathf.Sin(vv) * 0.82f) + nn * 0.02f;
                    Quaternion q = Quaternion.LookRotation(Vector3.Cross(nn, dir).normalized, nn) * Quaternion.Euler(0f, R(rng, 0f, 180f), 0f);
                    b.Box(p, new Vector3(0.07f, 0.05f, 0.22f), q, SprinkleCols[rng.Next(SprinkleCols.Length)]);
                }
            }
            return b.ToMesh("Donut_" + DonutNames[variant % DonutNames.Length]);
        }

        // ================================================================== Christmas neon

        static readonly Color[] NeonCols = { Hex("FFFFFF"), Hex("7DF9FF"), Hex("FF7AD9"), Hex("B98CFF"), Hex("FFE36E"), Hex("7CFF9B") };

        public enum Noel { Snowflake, Star, Snowman, Cane, Gift, Ornament, Holly, Tree, Lights }

        /// <summary>The colour a Christmas prop glows (its halo); clear = no halo. Same seed as NoelProp.</summary>
        public static Color NoelGlow(Noel kind, int seed)
        {
            var rng = new System.Random(seed);
            Color neon = NeonCols[rng.Next(NeonCols.Length)];
            switch (kind)
            {
                case Noel.Snowflake: return neon;
                case Noel.Star: return Hex("FFD84D");
                case Noel.Snowman: return Hex("BFE9FF");
                case Noel.Cane: return Hex("FF4D6A");
                case Noel.Ornament: return new[] { Hex("FF3B55"), Hex("FFC83D"), Hex("2EC4FF"), Hex("B98CFF") }[rng.Next(4)];
                case Noel.Tree: return Hex("7CFF9B");
                case Noel.Lights: return Hex("FFE9A8");
                default: return Color.clear;
            }
        }

        public static Mesh NoelProp(Noel kind, int seed)
        {
            var rng = new System.Random(seed);
            var b = new QuestShapes();
            Color neon = NeonCols[rng.Next(NeonCols.Length)];
            switch (kind)
            {
                case Noel.Snowflake:
                {
                    Color g = QuestShapes.Glow(neon, 1f);
                    for (int k = 0; k < 6; k++)
                    {
                        Quaternion q = Quaternion.Euler(0f, 0f, k * 60f);
                        b.Box(q * new Vector3(0f, 0.5f, 0f), new Vector3(0.09f, 1f, 0.06f), q, g);
                        for (int s = 1; s <= 2; s++)
                        {
                            float y = 0.32f + s * 0.22f, len = 0.36f - s * 0.08f;
                            foreach (float side in new[] { -1f, 1f })
                            {
                                Quaternion qb = q * Quaternion.Euler(0f, 0f, side * 50f);
                                b.Box(q * new Vector3(0f, y, 0f) + qb * new Vector3(0f, len * 0.5f, 0f), new Vector3(0.07f, len, 0.05f), qb, g);
                            }
                        }
                    }
                    break;
                }
                case Noel.Star:
                {
                    Color face = QuestShapes.Glow(Hex("FFE36E"), 0.85f);
                    b.Slab(QuestShapes.Star(5, 1f, 0.44f), 0.16f, Vector3.zero, Quaternion.identity, face, QuestShapes.Glow(Hex("FFB627"), 0.6f));
                    break;
                }
                case Noel.Snowman:
                {
                    Color ring = QuestShapes.Glow(Hex("FFFFFF"), 1f);
                    Quaternion face = Quaternion.Euler(90f, 0f, 0f);
                    b.Torus(new Vector3(0f, -0.42f, 0f), face, 0.52f, 0.06f, 32, 6, (p, nn, u, v) => ring);
                    b.Torus(new Vector3(0f, 0.42f, 0f), face, 0.36f, 0.06f, 28, 6, (p, nn, u, v) => ring);
                    Color red = Hex("E8243C"), white = Hex("FFFFFF");
                    b.Frustum(new Vector3(0f, 0.72f, 0f), Quaternion.Euler(0f, 0f, -12f), 0.34f, 0.08f, 0.48f, 16, red, red);
                    b.Frustum(new Vector3(0f, 0.68f, 0f), Quaternion.Euler(0f, 0f, -12f), 0.4f, 0.4f, 0.1f, 16, white, white);
                    b.Sphere(new Vector3(0.12f, 1.16f, 0f), Vector3.one * 0.09f, 10, white);
                    Color ink = Hex("231417");
                    b.Sphere(new Vector3(-0.12f, 0.5f, -0.04f), Vector3.one * 0.05f, 8, ink);
                    b.Sphere(new Vector3(0.12f, 0.5f, -0.04f), Vector3.one * 0.05f, 8, ink);
                    b.Frustum(new Vector3(0f, 0.38f, -0.02f), Quaternion.Euler(-90f, 0f, 0f), 0.06f, 0f, 0.22f, 8, Hex("FF7A1A"), Hex("FF7A1A"));
                    for (int i = 0; i < 3; i++) b.Sphere(new Vector3(0f, -0.2f - i * 0.2f, -0.04f), Vector3.one * 0.045f, 8, ink);
                    break;
                }
                case Noel.Cane:
                {
                    var pts = new List<Vector3>();
                    for (int i = 0; i <= 10; i++) pts.Add(new Vector3(0.3f, -1f + i * 0.13f, 0f));
                    for (int i = 1; i <= 12; i++) { float a = i / 12f * Mathf.PI; pts.Add(new Vector3(Mathf.Cos(a) * 0.3f, 0.3f + Mathf.Sin(a) * 0.3f, 0f)); }
                    // a neon tube cane: glowing white and red bands
                    b.Tube(pts, 0.11f, 10, (i, s) => (i / 2) % 2 == 0 ? QuestShapes.Glow(Hex("FFF4F6"), 0.55f) : QuestShapes.Glow(Hex("FF2E4D"), 0.8f));
                    break;
                }
                case Noel.Gift:
                {
                    Color box = rng.Next(2) == 0 ? Hex("E8243C") : Hex("2EB872");
                    Color rib = Hex("FFC83D");
                    b.Box(Vector3.zero, new Vector3(1.1f, 0.9f, 1.1f), Quaternion.identity, Mul(box, 1.12f), box, Mul(box, 0.7f));
                    b.Box(Vector3.zero, new Vector3(0.18f, 0.92f, 1.12f), Quaternion.identity, rib);
                    b.Box(Vector3.zero, new Vector3(1.12f, 0.92f, 0.18f), Quaternion.identity, rib);
                    b.Torus(new Vector3(-0.17f, 0.55f, 0f), Quaternion.Euler(0f, 0f, 70f), 0.17f, 0.05f, 16, 6, (p, nn, u, v) => rib);
                    b.Torus(new Vector3(0.17f, 0.55f, 0f), Quaternion.Euler(0f, 0f, -70f), 0.17f, 0.05f, 16, 6, (p, nn, u, v) => rib);
                    break;
                }
                case Noel.Ornament:
                {
                    Color ball = new[] { Hex("E8243C"), Hex("FFC83D"), Hex("2EC4FF"), Hex("B98CFF") }[rng.Next(4)];
                    b.Sphere(Vector3.zero, Vector3.one * 0.7f, 20, (p, nn, u, v) => Mathf.Abs(p.y) < 0.08f ? QuestShapes.Glow(Hex("FFF6D0"), 0.8f) : QuestShapes.Glow(ball, 0.18f));
                    b.Frustum(new Vector3(0f, 0.62f, 0f), Quaternion.identity, 0.16f, 0.16f, 0.16f, 12, Hex("D9A441"), Hex("D9A441"));
                    b.Torus(new Vector3(0f, 0.86f, 0f), Quaternion.Euler(90f, 0f, 0f), 0.08f, 0.025f, 12, 5, (p, nn, u, v) => Hex("D9A441"));
                    break;
                }
                case Noel.Holly:
                {
                    Color leaf = Hex("1F8F4E"), edge = Hex("146B38");
                    var shape = new List<Vector2>();
                    for (int i = 0; i < 24; i++)
                    {
                        float a = i / 24f * Mathf.PI * 2f;
                        float spike = 1f + 0.18f * Mathf.Max(0f, Mathf.Sin(a * 7f));
                        shape.Add(new Vector2(Mathf.Cos(a) * 0.72f * spike, Mathf.Sin(a) * 0.3f * spike));
                    }
                    b.Slab(shape, 0.06f, new Vector3(-0.55f, 0.1f, 0f), Quaternion.Euler(0f, 0f, 25f), leaf, edge);
                    b.Slab(shape, 0.06f, new Vector3(0.55f, 0.1f, 0.02f), Quaternion.Euler(0f, 0f, -25f), leaf, edge);
                    Color berry = QuestShapes.Glow(Hex("FF2B3C"), 0.35f);
                    b.Sphere(new Vector3(-0.12f, -0.12f, -0.08f), Vector3.one * 0.16f, 12, berry);
                    b.Sphere(new Vector3(0.14f, -0.1f, -0.08f), Vector3.one * 0.16f, 12, berry);
                    b.Sphere(new Vector3(0f, 0.12f, -0.1f), Vector3.one * 0.16f, 12, berry);
                    break;
                }
                case Noel.Tree:
                {
                    Color g1 = Hex("2EB872"), g2 = Hex("1F8F4E");
                    for (int k = 0; k < 3; k++)
                        b.Frustum(new Vector3(0f, -0.55f + k * 0.42f, 0f), Quaternion.identity, 0.75f - k * 0.18f, 0.06f, 0.75f, 16, k % 2 == 0 ? g1 : g2, g2);
                    b.Frustum(new Vector3(0f, -0.85f, 0f), Quaternion.identity, 0.14f, 0.14f, 0.32f, 8, Hex("7A4320"), Hex("7A4320"));
                    for (int i = 0; i < 14; i++)
                    {
                        float y = R(rng, -0.45f, 0.75f), rr = Mathf.Lerp(0.66f, 0.1f, (y + 0.45f) / 1.2f) * 0.85f, a = R(rng, 0f, Mathf.PI * 2f);
                        b.Sphere(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Vector3.one * 0.06f, 6, QuestShapes.Glow(NeonCols[rng.Next(NeonCols.Length)], 1f));
                    }
                    b.Slab(QuestShapes.Star(5, 0.22f, 0.1f), 0.06f, new Vector3(0f, 0.98f, 0f), Quaternion.identity, QuestShapes.Glow(Hex("FFE36E"), 1f), QuestShapes.Glow(Hex("FFB627"), 1f));
                    break;
                }
                case Noel.Lights:
                {
                    // a string of fairy lights on a sagging wire, bulbs in alternating neon colours
                    var wire = new List<Vector3>();
                    const int segs = 24;
                    for (int i = 0; i <= segs; i++)
                    {
                        float x = -1.3f + 2.6f * i / segs;
                        wire.Add(new Vector3(x, 0.32f * (x * x / 1.69f) - 0.32f, 0f));
                    }
                    Color wireCol = Hex("1E3A2A");
                    b.Tube(wire, 0.022f, 6, (i, sv) => wireCol);
                    Color[] bulbs = { Hex("FF3B55"), Hex("FFD84D"), Hex("3BE3FF"), Hex("7CFF6B"), Hex("FF7AD9"), Hex("B98CFF") };
                    int start = rng.Next(bulbs.Length);
                    for (int k = 0; k < 10; k++)
                    {
                        float x = -1.17f + 2.34f * k / 9f;
                        float y = 0.32f * (x * x / 1.69f) - 0.32f;
                        // hang straight down from the wire, a little swing each
                        Quaternion q = Quaternion.Euler(0f, 0f, R(rng, -16f, 16f));
                        Vector3 at = new Vector3(x, y, 0f);
                        b.Frustum(at + q * new Vector3(0f, -0.05f, 0f), q, 0.04f, 0.04f, 0.07f, 6, wireCol, wireCol);
                        b.Sphere(at + q * new Vector3(0f, -0.17f, 0f), new Vector3(0.09f, 0.13f, 0.09f), 10, QuestShapes.Glow(bulbs[(start + k) % bulbs.Length], 1f));
                    }
                    break;
                }
            }
            return b.ToMesh("Noel_" + kind);
        }

        // ================================================================== falling blocks

        public static readonly Color[] BlockPaint =
        {
            Hex("F2786D"), Hex("E8507A"), Hex("C94FA8"), Hex("3FA7B5"), Hex("5B7FE0"), Hex("F5B48A"), Hex("E8604A"), Hex("F59A5B"),
        };

        // the seven classic tetromino shapes (generic falling-block pieces): cells in a 4x4 box, rotation 0
        public static readonly Vector2Int[][] Pieces =
        {
            new[] { new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(3, 1) },   // I
            new[] { new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(1, 1), new Vector2Int(2, 1) },   // O
            new[] { new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(1, 2) },   // T
            new[] { new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(0, 2), new Vector2Int(1, 2) },   // S
            new[] { new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, 2), new Vector2Int(2, 2) },   // Z
            new[] { new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(2, 2) },   // L
            new[] { new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(0, 2) },   // J
        };

        /// <summary>One painted block (unit cube, lighter top, darker underside, a soft paint drip) into `b`.</summary>
        public static void Block(QuestShapes b, Vector3 centre, float size, Color col, System.Random rng)
        {
            Color top = Color.Lerp(col, Color.white, 0.22f), side = col, bottom = Mul(col, 0.62f);
            b.Box(centre, Vector3.one * size * 0.96f, Quaternion.identity, top, side, bottom);
            if (rng != null && rng.NextDouble() < 0.35)   // a paint drip down the front
            {
                float x = R(rng, -0.3f, 0.3f) * size, len = R(rng, 0.2f, 0.55f) * size;
                b.Box(centre + new Vector3(x, -size * 0.48f + len * 0.5f - len * 0.4f, -size * 0.49f), new Vector3(size * 0.12f, len, size * 0.04f), Quaternion.identity, Color.Lerp(col, Color.white, 0.35f));
            }
        }

        public static Mesh Tetromino(int piece, Color col, int seed, float size = 1f)
        {
            var rng = new System.Random(seed);
            var b = new QuestShapes();
            Vector2Int[] cells = Pieces[piece % Pieces.Length];
            Vector2 mid = Vector2.zero;
            foreach (Vector2Int c in cells) mid += c;
            mid /= cells.Length;
            foreach (Vector2Int c in cells)
            {
                Color k = Color.Lerp(col, BlockPaint[rng.Next(BlockPaint.Length)], 0.18f);
                Block(b, new Vector3((c.x - mid.x) * size, (c.y - mid.y) * size, 0f), size, k, rng);
            }
            return b.ToMesh("Piece_" + piece);
        }

        // ================================================================== paper-craft space

        static readonly Color[] CloudShades = { Hex("D9F2F7"), Hex("9ADBE8"), Hex("5FC1D6"), Hex("3A9FBF") };

        /// <summary>Stacked paper-cut cloud: 3-4 layers, darker at the back, offset like a paper diorama.</summary>
        public static Mesh PaperCloud(int seed)
        {
            var rng = new System.Random(seed);
            var b = new QuestShapes();
            int layers = rng.Next(3, 5);
            for (int i = 0; i < layers; i++)
            {
                int back = layers - 1 - i;
                Color col = CloudShades[Mathf.Min(back, CloudShades.Length - 1)];
                var o = QuestShapes.Cloud(R(rng, 0.7f, 1.05f) - i * 0.06f, R(rng, 0.42f, 0.55f) - i * 0.04f, rng.Next(4, 7), rng);
                b.Slab(o, 0.07f, new Vector3(R(rng, -0.25f, 0.25f), i * 0.08f - 0.1f, back * 0.12f), Quaternion.identity, col, Mul(col, 0.78f));
            }
            // a round "porthole" puff like the reference's cloud eyes
            if (rng.NextDouble() < 0.4) b.Slab(QuestShapes.Circle(0.14f, 20), 0.05f, new Vector3(0.2f, 0.12f, -0.12f), Quaternion.identity, Hex("2E9FD0"), Hex("1F7CA8"));
            return b.ToMesh("PaperCloud");
        }

        public static Mesh PaperPlanet(int seed, bool swirl)
        {
            var rng = new System.Random(seed);
            var b = new QuestShapes();
            if (swirl)
            {
                Color[] sw = { Hex("E8402C"), Hex("FF8A1F"), Hex("FFB627"), Hex("FFD84D") };
                for (int i = 0; i < 7; i++)
                {
                    float r = 1f - i * 0.12f;
                    Vector3 off = new Vector3(R(rng, -0.08f, 0.08f) * i, R(rng, -0.08f, 0.08f) * i, -i * 0.05f);
                    b.Slab(QuestShapes.Circle(r, 40), 0.05f, off, Quaternion.identity, sw[i % sw.Length], Mul(sw[i % sw.Length], 0.8f));
                }
                Color ring = Hex("FFB627");
                b.Torus(new Vector3(0f, 0f, -0.2f), Quaternion.Euler(70f, 0f, 25f), 1.45f, 0.07f, 48, 6, (p, nn, u, v) => ring, 0.35f);
            }
            else
            {
                Color[] bands = { Hex("D9A066"), Hex("E8BC85"), Hex("C98A4E"), Hex("F2D0A0") };
                b.Sphere(Vector3.zero, Vector3.one * 0.8f, 28, (p, nn, u, v) => bands[Mathf.Abs(Mathf.FloorToInt(p.y * 6f + Mathf.Sin(p.x * 5f) * 0.5f)) % bands.Length]);
                Color ring = Hex("B8C4D6"), ring2 = Hex("6E86A8");
                b.Torus(Vector3.zero, Quaternion.Euler(72f, 0f, -18f), 1.25f, 0.1f, 48, 8, (p, nn, u, v) => nn.y > 0f ? ring : ring2, 0.3f);
            }
            return b.ToMesh(swirl ? "SwirlPlanet" : "RingPlanet");
        }

        public static Mesh PaperStar(int seed)
        {
            var b = new QuestShapes();
            Color face = QuestShapes.Glow(Hex("FFA62B"), 0.25f);
            b.Slab(QuestShapes.Star(5, 1f, 0.46f, 90f + seed % 30), 0.12f, Vector3.zero, Quaternion.identity, face, Hex("D9771A"));
            return b.ToMesh("PaperStar");
        }

        /// <summary>A paper rocket pointing along local +Y (nose at +1.1); its flame is a separate mesh (<see cref="Flame"/>).</summary>
        public static Mesh Rocket()
        {
            var b = new QuestShapes();
            Color body = Hex("F2F4F7"), shade = Hex("C9D0DA"), red = Hex("E8243C"), blue = Hex("2E9FD0");
            b.Frustum(new Vector3(0f, -0.7f, 0f), Quaternion.identity, 0.32f, 0.36f, 1.2f, 20, body, shade);
            b.Frustum(new Vector3(0f, 0.5f, 0f), Quaternion.identity, 0.36f, 0f, 0.62f, 20, red, red);
            b.Frustum(new Vector3(0f, -0.72f, 0f), Quaternion.identity, 0.33f, 0.33f, 0.14f, 20, blue, blue);
            b.Slab(QuestShapes.Circle(0.15f, 24), 0.06f, new Vector3(0f, 0.12f, -0.34f), Quaternion.identity, blue, Hex("1F7CA8"));
            var fin = new List<Vector2> { new Vector2(0f, 0.2f), new Vector2(0.42f, -0.35f), new Vector2(0.42f, -0.62f), new Vector2(0f, -0.3f) };
            var finL = new List<Vector2>();
            foreach (Vector2 p in fin) finL.Add(new Vector2(-p.x, p.y));
            b.Slab(fin, 0.07f, new Vector3(0.3f, -0.45f, 0f), Quaternion.identity, red, Mul(red, 0.75f));
            b.Slab(finL, 0.07f, new Vector3(-0.3f, -0.45f, 0f), Quaternion.identity, red, Mul(red, 0.75f));
            return b.ToMesh("Rocket");
        }

        /// <summary>A layered paper flame / smoke trail hanging down from local 0 (scale its Y to flicker).</summary>
        public static Mesh Flame(int seed)
        {
            var rng = new System.Random(seed);
            var b = new QuestShapes();
            Color[] cols = { Hex("FFD84D"), Hex("FFB627"), Hex("FF8A1F") };
            for (int i = 0; i < 9; i++)
            {
                float y = -0.25f - i * 0.28f, w = 0.3f + i * 0.05f;
                Color c = QuestShapes.Glow(cols[i % 3], 0.35f);
                b.Slab(QuestShapes.Cloud(w, 0.2f + i * 0.02f, 4, rng, 24), 0.05f, new Vector3(R(rng, -0.06f, 0.06f) * i, y, i % 2 * 0.04f), Quaternion.identity, c, Mul(c, 0.8f));
            }
            return b.ToMesh("Flame");
        }

        public static Mesh PaperPlane()
        {
            var b = new QuestShapes();
            Color w = Hex("F7F7F2"), s = Hex("C9CCD6");
            var wingL = new List<Vector2> { new Vector2(0f, 0.9f), new Vector2(-0.75f, -0.6f), new Vector2(0f, -0.35f) };
            var wingR = new List<Vector2> { new Vector2(0f, 0.9f), new Vector2(0f, -0.35f), new Vector2(0.75f, -0.6f) };
            b.Slab(wingL, 0.02f, Vector3.zero, Quaternion.Euler(0f, -18f, 0f), w, s);
            b.Slab(wingR, 0.02f, Vector3.zero, Quaternion.Euler(0f, 18f, 0f), Color.Lerp(w, s, 0.4f), s);
            var keel = new List<Vector2> { new Vector2(0f, 0.9f), new Vector2(0f, -0.35f), new Vector2(0.18f, -0.42f) };
            b.Slab(keel, 0.02f, new Vector3(0f, 0f, 0.05f), Quaternion.Euler(0f, 90f, 0f), s, s);
            return b.ToMesh("PaperPlane");
        }

        // ================================================================== map islands

        /// <summary>A floating island for a quest's map stop: a soft-edged top, rocky underside, the world's emblem on top.</summary>
        public static Mesh Island(string questId, int seed)
        {
            var rng = new System.Random(seed);
            var b = new QuestShapes();
            Color top, rim, rock, rockDark;
            switch (questId)
            {
                case "donut": top = Hex("FF8FB4"); rim = Hex("FFC6D8"); rock = Hex("E58A3C"); rockDark = Hex("A85620"); break;
                case "noel": top = Hex("F4FAFF"); rim = Hex("FFFFFF"); rock = Hex("8C5A86"); rockDark = Hex("553457"); break;
                case "blocks": top = Hex("6CC6A0"); rim = Hex("A6E8C8"); rock = Hex("E8604A"); rockDark = Hex("9C3346"); break;
                case "paper": top = Hex("9ADBE8"); rim = Hex("D9F2F7"); rock = Hex("2C4F8C"); rockDark = Hex("1B3260"); break;
                case "bricks": top = Hex("4CC24A"); rim = Hex("A6E87A"); rock = Hex("D9B074"); rockDark = Hex("A47A45"); break;
                default: top = Hex("FF5D8A"); rim = Hex("FFB0C8"); rock = Hex("7A2457"); rockDark = Hex("47143A"); break;
            }
            // top: an irregular round slab lying flat (outline in XZ), a lighter rim ring
            var outline = new List<Vector2>();
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                float r = 1f + 0.08f * Mathf.Sin(a * 3f + seed) + 0.05f * Mathf.Sin(a * 7f);
                outline.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.86f));
            }
            Quaternion flat = Quaternion.Euler(90f, 0f, 0f);
            b.Slab(outline, 0.22f, new Vector3(0f, -0.04f, 0f), flat, rim, Mul(rim, 0.92f));
            var inner = new List<Vector2>();
            foreach (Vector2 p in outline) inner.Add(p * 0.9f);
            b.Slab(inner, 0.08f, new Vector3(0f, 0.1f, 0f), flat, top, top);
            // underside: tiers shrinking downward, then hanging rocks
            for (int k = 0; k < 4; k++)
            {
                float r0 = 0.95f - k * 0.22f, h = 0.32f;
                Color col = Color.Lerp(rock, rockDark, k / 3f);
                b.Frustum(new Vector3(0f, -0.15f - (k + 1) * h, 0f), Quaternion.Euler(0f, k * 23f, 0f), r0 - 0.2f, r0, h, 9, col, col, k == 3);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = R(rng, 0f, Mathf.PI * 2f), rr = R(rng, 0.2f, 0.6f);
                b.Frustum(new Vector3(Mathf.Cos(a) * rr, -0.7f - R(rng, 0f, 0.4f), Mathf.Sin(a) * rr * 0.8f), Quaternion.Euler(180f, R(rng, 0f, 90f), 0f), 0.14f, 0.02f, R(rng, 0.25f, 0.5f), 5, rockDark, rockDark, false);
            }

            // the emblem
            switch (questId)
            {
                case "donut":
                {
                    AddDonutInto(b, new Vector3(-0.05f, 0.75f, 0.05f), Quaternion.Euler(70f, 0f, -8f), 0.62f, 0, rng);
                    AddDonutInto(b, new Vector3(0.62f, 0.3f, -0.35f), Quaternion.Euler(15f, 30f, 10f), 0.28f, 1, rng);
                    AddDonutInto(b, new Vector3(-0.6f, 0.27f, -0.3f), Quaternion.Euler(-10f, 0f, 20f), 0.24f, 3, rng);
                    break;
                }
                case "noel":
                {
                    Color g1 = Hex("2EB872"), g2 = Hex("1F8F4E");
                    for (int k = 0; k < 3; k++)
                        b.Frustum(new Vector3(0f, 0.18f + k * 0.34f, 0f), Quaternion.identity, 0.55f - k * 0.13f, 0.05f, 0.6f, 14, k % 2 == 0 ? g1 : g2, g2);
                    for (int i = 0; i < 12; i++)
                    {
                        float y = R(rng, 0.3f, 1.05f), rr = Mathf.Lerp(0.47f, 0.08f, (y - 0.3f) / 0.75f), a = R(rng, 0f, Mathf.PI * 2f);
                        b.Sphere(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Vector3.one * 0.05f, 6, QuestShapes.Glow(NeonCols[rng.Next(NeonCols.Length)], 1f));
                    }
                    b.Slab(QuestShapes.Star(5, 0.17f, 0.08f), 0.05f, new Vector3(0f, 1.32f, 0f), Quaternion.identity, QuestShapes.Glow(Hex("FFE36E"), 1f), QuestShapes.Glow(Hex("FFB627"), 1f));
                    Color red = Hex("E8243C"), gold = Hex("FFC83D");
                    b.Box(new Vector3(0.6f, 0.3f, -0.3f), new Vector3(0.36f, 0.3f, 0.36f), Quaternion.Euler(0f, 20f, 0f), Mul(red, 1.1f), red, Mul(red, 0.7f));
                    b.Box(new Vector3(0.6f, 0.3f, -0.3f), new Vector3(0.07f, 0.31f, 0.37f), Quaternion.Euler(0f, 20f, 0f), gold);
                    var pts = new List<Vector3>();
                    for (int i = 0; i <= 6; i++) pts.Add(new Vector3(-0.62f, 0.14f + i * 0.09f, -0.25f));
                    for (int i = 1; i <= 8; i++) { float a = i / 8f * Mathf.PI; pts.Add(new Vector3(-0.62f + 0.12f - Mathf.Cos(a) * 0.12f, 0.68f + Mathf.Sin(a) * 0.12f, -0.25f)); }
                    b.Tube(pts, 0.05f, 8, (i, s) => (i / 2) % 2 == 0 ? Hex("F5F0F0") : Hex("E01F35"));
                    break;
                }
                case "blocks":
                {
                    float s = 0.27f;
                    int[,] stack = { { 0, 1, 1, 2, 3 }, { 4, 4, 1, 2, 3 }, { 5, 4, 6, 6, -1 }, { -1, 5, 6, -1, -1 } };
                    for (int y = 0; y < 4; y++)
                        for (int x = 0; x < 5; x++)
                        {
                            int k = stack[y, x];
                            if (k < 0) continue;
                            Block(b, new Vector3((x - 2f) * s, 0.24f + y * s, 0f), s, BlockPaint[k % BlockPaint.Length], rng);
                        }
                    foreach (Vector2Int c in Pieces[2]) Block(b, new Vector3((c.x - 1f) * s + 0.2f, 1.55f + (c.y - 1.3f) * s, -0.05f), s, BlockPaint[2], rng);
                    break;
                }
                case "bricks":
                {
                    // a little toy-brick tower: stacked bricks in toy colours, each turned a quarter, studs on every free top
                    Color[] toy = { Hex("E3242B"), Hex("FFCB1F"), Hex("2E74E6"), Hex("35B24C"), Hex("FF8A22"), Hex("F27DB6") };
                    float bh = 0.24f;
                    var tower = new[] { new Vector4(0f, 0f, 0.9f, 0.45f), new Vector4(0.08f, 0.02f, 0.45f, 0.9f), new Vector4(-0.05f, -0.02f, 0.9f, 0.45f), new Vector4(0.04f, 0f, 0.45f, 0.45f) };
                    int start = rng.Next(toy.Length);
                    for (int k = 0; k < tower.Length; k++)
                    {
                        Vector4 t = tower[k];
                        Color c = toy[(start + k * 2) % toy.Length];
                        float y = 0.2f + k * bh;
                        b.Box(new Vector3(t.x, y + bh * 0.5f, t.y), new Vector3(t.z, bh, t.w), Quaternion.identity, Mul(c, 1.08f), c, Mul(c, 0.72f));
                        int nx = Mathf.RoundToInt(t.z / 0.225f), nz = Mathf.RoundToInt(t.w / 0.225f);
                        for (int i = 0; i < nx; i++)
                            for (int j = 0; j < nz; j++)
                                b.Frustum(new Vector3(t.x + (i - (nx - 1) * 0.5f) * 0.225f, y + bh, t.y + (j - (nz - 1) * 0.5f) * 0.225f), Quaternion.identity, 0.075f, 0.075f, 0.06f, 10, Mul(c, 1.12f), c);
                    }
                    // a loose 2x2 brick and a tiny tree beside it
                    Color loose = toy[(start + 1) % toy.Length];
                    b.Box(new Vector3(0.62f, 0.32f, -0.3f), new Vector3(0.45f, bh, 0.45f), Quaternion.Euler(0f, 25f, 0f), Mul(loose, 1.08f), loose, Mul(loose, 0.72f));
                    b.Frustum(new Vector3(-0.62f, 0.2f, -0.25f), Quaternion.identity, 0.05f, 0.05f, 0.25f, 6, Hex("8A5A2B"), Hex("8A5A2B"));
                    b.Box(new Vector3(-0.62f, 0.55f, -0.25f), new Vector3(0.36f, 0.36f, 0.36f), Quaternion.identity, Hex("5FD35A"), Hex("35B24C"), Hex("24803A"));
                    break;
                }
                case "paper":
                {
                    Color body = Hex("F2F4F7"), red = Hex("E8243C"), blue = Hex("2E9FD0");
                    b.Frustum(new Vector3(0f, 0.25f, 0f), Quaternion.identity, 0.2f, 0.22f, 0.75f, 16, body, body);
                    b.Frustum(new Vector3(0f, 1f, 0f), Quaternion.identity, 0.22f, 0f, 0.4f, 16, red, red);
                    b.Frustum(new Vector3(0f, 0.2f, 0f), Quaternion.identity, 0.21f, 0.21f, 0.1f, 16, blue, blue);
                    b.Slab(QuestShapes.Circle(0.09f, 18), 0.04f, new Vector3(0f, 0.72f, -0.21f), Quaternion.identity, blue, blue);
                    var fin = new List<Vector2> { new Vector2(0f, 0.15f), new Vector2(0.26f, -0.2f), new Vector2(0.26f, -0.36f), new Vector2(0f, -0.18f) };
                    var finL = new List<Vector2>();
                    foreach (Vector2 p in fin) finL.Add(new Vector2(-p.x, p.y));
                    b.Slab(fin, 0.05f, new Vector3(0.19f, 0.42f, 0f), Quaternion.identity, red, red);
                    b.Slab(finL, 0.05f, new Vector3(-0.19f, 0.42f, 0f), Quaternion.identity, red, red);
                    for (int i = 0; i < 3; i++)
                    {
                        Color c = new[] { Hex("FFD84D"), Hex("FFB627"), Hex("FF8A1F") }[i];
                        b.Slab(QuestShapes.Cloud(0.32f + i * 0.08f, 0.14f, 4, rng, 24), 0.05f, new Vector3((i - 1) * 0.12f, 0.18f + i * 0.02f, -0.3f + i * 0.05f), Quaternion.identity, c, c);
                    }
                    b.Slab(QuestShapes.Star(5, 0.16f, 0.07f), 0.04f, new Vector3(0.62f, 0.95f, 0f), Quaternion.identity, Hex("FFA62B"), Hex("D9771A"));
                    b.Slab(QuestShapes.Star(5, 0.11f, 0.05f), 0.04f, new Vector3(-0.58f, 1.12f, 0f), Quaternion.identity, Hex("FFA62B"), Hex("D9771A"));
                    break;
                }
                default:   // the original swirl: a neon ring and crimson blocks
                {
                    Color ring = QuestShapes.Glow(Hex("FF5D8A"), 1f);
                    b.Torus(new Vector3(0f, 0.72f, 0f), Quaternion.Euler(90f, 0f, 0f), 0.45f, 0.07f, 36, 8, (p, nn, u, v) => ring);
                    Color c1 = Hex("D0143A"), c2 = Hex("8E0E3A");
                    b.Box(new Vector3(-0.45f, 0.3f, -0.1f), Vector3.one * 0.34f, Quaternion.Euler(0f, 25f, 0f), Mul(c1, 1.15f), c1, c2);
                    b.Box(new Vector3(0.5f, 0.25f, -0.25f), Vector3.one * 0.26f, Quaternion.Euler(0f, -15f, 0f), Mul(c1, 1.15f), c1, c2);
                    b.Box(new Vector3(0.1f, 0.25f, 0.4f), Vector3.one * 0.22f, Quaternion.Euler(0f, 40f, 0f), Mul(c1, 1.15f), c1, c2);
                    break;
                }
            }
            return b.ToMesh("Island_" + questId);
        }

        static void AddDonutInto(QuestShapes b, Vector3 at, Quaternion rot, float scale, int variant, System.Random rng)
        {
            Color dough = Hex("F09A3E"), doughDark = Hex("C9611E"), ice = Icing[variant % Icing.Length];
            float wob = R(rng, 0f, 6f);
            b.Torus(at, rot, 1f * scale, 0.46f * scale, 32, 14, (p, nn, u, v) =>
            {
                float edge = -0.12f + 0.09f * Mathf.Sin(u * Mathf.PI * 14f + wob);
                if (nn.y <= edge) return Color.Lerp(doughDark, dough, Mathf.Clamp01(0.6f + nn.y));
                float sp = Mathf.Sin(u * 211f) * Mathf.Sin(v * 97f);
                if (sp > 0.93f) return SprinkleCols[(int)(u * 7919f) % SprinkleCols.Length];
                return ice;
            }, 0.82f);
        }
    }
}
