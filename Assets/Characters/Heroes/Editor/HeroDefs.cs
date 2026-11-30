#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace Heroes.Build
{
    /// <summary>
    /// The hero roster: each one a painted block, one huge eye, something that moves on its head and a cape of its own.
    /// Faces are painted in face coordinates (x -0.5..0.5 to the viewer's right, y -0.5..0.5 toward the head); parts are in the
    /// block's space (+Z the way it runs, +Y its head). Order here is free: the shop sorts by price.
    /// Prices: see the pricing note at the bottom of HeroDefsB.cs.
    /// </summary>
    public static partial class HeroDefs
    {
        public static List<HeroDef> All => new List<HeroDef>
        {
            //                                   id         shop name   tagline                                   rarity                 price   ui        trail head / mid      burst           attach           trail tail
            new HeroDef("Boxley",  Boxley,  Skin("boxley",  "Boxley",   "Fragile. Handle with flair.",           SkinRarity.Common,      2000, "CF9150", "FFE9C4", "E0A860", null,           null)),
            new HeroDef("Grin",    Grin,    Skin("grin",    "Grin",     "Hat down. Teeth out.",                  SkinRarity.Common,      3500, "93939C", "FFFFFF", "B8B8C4", "Burst_glass",  null)),
            new HeroDef("Grump",   Grump,   Skin("grump",   "Grump",    "Not mad. Just focused. Okay, mad.",     SkinRarity.Rare,        6000, "EC4472", "FFC2D2", "EC4472", "Burst_neon",   null, "B8275C")),
            new HeroDef("Squish",  Squish,  Skin("squish",  "Squish",   "Absorbs every landing.",                SkinRarity.Rare,        9000, "FFE23A", "FFF59A", "FFE23A", "Burst_gold",   null, "5CC8F0")),
            new HeroDef("Dozer",   Dozer,   Skin("dozer",   "Dozer",    "Rusted shut. Still watching.",          SkinRarity.Rare,       12000, "EDB42C", "FFE08A", "FFA42A", "Burst_gold",   null)),
            new HeroDef("Tubey",   Tubey,   Skin("tubey",   "Tubey",    "One channel. All action.",              SkinRarity.Rare,       15000, "2ED3C0", "FFD6F0", "FF3FB4", "Burst_pixel",  null, "3FA6B5")),
            new HeroDef("Cotton",  Cotton,  Skin("cotton",  "Cotton",   "Two puffs of pure sugar.",              SkinRarity.Rare,       18000, "FF8FC7", "FFFFFF", "FF8FC7", "Burst_glass",  null, "7FD4FF")),
            new HeroDef("Funk",    Funk,    Skin("funk",    "Funk",     "The afro arrives first.",               SkinRarity.Epic,       24000, "7A2BE2", "FFE9A0", "FFC83A", "Burst_gold",   null, "7A2BE2")),
            new HeroDef("Kasa",    Kasa,    Skin("kasa",    "Kasa",     "Wanders every rail. Sees it coming.",   SkinRarity.Epic,       30000, "5CFF4A", "E8FFD8", "5CFF4A", "Burst_neon",   null, "2F8F5F")),
            new HeroDef("Nyx",     Nyx,     Skin("nyx",     "Nyx",      "Nine lives. One eye on you.",           SkinRarity.Epic,       36000, "FF4FA3", "FFC2E2", "FF4FA3", "Burst_galaxy", null, "5A2BE2")),
            new HeroDef("Sparta",  Sparta,  Skin("sparta",  "Sparta",   "The crest never bows.",                 SkinRarity.Epic,       42000, "D0223E", "FFD0A0", "D0223E", "Burst_lava",   null)),
            new HeroDef("Jade",    Jade,    Skin("jade",    "Jade",     "Locs up. Eyes on the next turn.",       SkinRarity.Epic,       48000, "6CFF2A", "D8FF9A", "5CFF4A", "Burst_neon",   null)),
            new HeroDef("Ash",     Ash,     Skin("ash",     "Ash",      "Calm as smoke.",                        SkinRarity.Epic,       55000, "F4F0E8", "FFFFFF", "F28A1A", "Burst_glass",  null)),
            new HeroDef("Raijin",  Raijin,  Skin("raijin",  "Raijin",   "Thunder in a gold box.",                SkinRarity.Epic,       62000, "E4AC24", "FFF6C0", "FFB020", "Burst_gold",   null, "FF3A6A")),
            new HeroDef("Baron",   Baron,   Skin("baron",   "Baron",    "All eye. All moustache.",               SkinRarity.Epic,       70000, "3FA9F5", "FFFFFF", "3FA9F5", "Burst_glass",  null, "FFC83A")),
            new HeroDef("Comet",   Comet,  Skin("comet",   "Comet",    "Hair like a tail of stars.",            SkinRarity.Legendary,  80000, "3FE0FF", "E8FBFF", "3FE0FF", "Burst_galaxy", "Attach_galaxy", "8A4BFF")),
            new HeroDef("Koi",     Koi,     Skin("koi",     "Koi",      "Small dragon. Big attitude.",           SkinRarity.Legendary,  95000, "F8951E", "FFF0E0", "F8951E", "Burst_lava",   null, "E8453A")),
            new HeroDef("Volt",    Volt,    Skin("volt",    "Volt",     "Dipped in lightning.",                  SkinRarity.Legendary, 110000, "FF3FA0", "FFF59A", "FF3FA0", "Burst_neon",   null, "8A2BE2")),
            new HeroDef("Ember",   Ember,   Skin("ember",   "Ember",    "Runs hot. Always.",                     SkinRarity.Legendary, 125000, "FF7A1A", "FFE23A", "FF7A1A", "Burst_lava",   "Attach_lava", "FF3A1A")),
            new HeroDef("Crown",   Crown,   Skin("crown",   "Crown",    "Born to rule the rail.",                SkinRarity.Legendary, 140000, "FFC83A", "FFF2C0", "FFC83A", "Burst_gold",   "Attach_gold", "CC2240")),
            new HeroDef("Scrappy", Scrappy, Skin("scrappy", "Scrappy",  "The last little robot. Still tidying.", SkinRarity.Legendary, 200000, "EBA51C", "FFE9A0", "FFB03A", "Burst_gold",   "Attach_scrap", "6CFF6A")),
        };

        // ------------------------------------------------------------------ helpers

        static Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }
        static Color D(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
        static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Tile T(Color c) => new Tile(c);
        static readonly Color White = Color.white, Black = new Color(0.06f, 0.05f, 0.07f);

        static SkinSpec Skin(string id, string display, string tagline, SkinRarity rarity, int price, string ui, string trailHead, string trailMid,
                             string burst, string attach, string trailTail = null)
        {
            Color mid = C(trailMid), tail = trailTail != null ? C(trailTail) : mid;
            return new SkinSpec
            {
                id = "hero_" + id, displayName = display, tagline = tagline, rarity = rarity, price = price, ui = C(ui),
                trailHead = C(trailHead), trailMid = mid, trailTail = new Color(tail.r, tail.g, tail.b, 0f), burst = burst, attach = attach,
            };
        }

        /// <summary>The block's edge line and glow: a light edge for dark blocks, a dark edge for bright ones.</summary>
        static void Look(Material m, bool lightEdge, float edge, float glow, Color glowTint, float emission = 1.6f, float brightness = 1.05f)
        {
            m.SetColor("_Edge", lightEdge ? new Color(1f, 1f, 1f, edge) : new Color(0.55f, 0.5f, 0.5f, edge));
            m.SetFloat("_Glow", glow);
            m.SetColor("_GlowTint", glowTint);
            m.SetFloat("_Emission", emission);
            m.SetFloat("_Brightness", brightness);
        }

        static CapeSpec Cape(Color outer, Color lining, Color hem, float hemW = 0.1f) => new CapeSpec { outer = outer, lining = lining, hem = hem, hemW = hemW };

        // ================================================================== Boxley - a cardboard box with a bow tie

        static void Boxley(Kit k)
        {
            Color card = C("CF9150"), dark = C("8A5A2E"), tape = C("EBCB96"), ink = C("5E3B1C");
            Tile Base(int seed) => T(card).Blotch(A(D(card, 0.88f), 0.55f), 5f, 0.45f, seed)
                                          .Mul((u, v) => 1f - 0.06f * Mathf.Max(0f, Mathf.Sin(v * 120f))).Vignette(0.18f);
            Tile face = Base(1).Box(0f, 0.42f, 0.5f, 0.055f, tape).Line(-0.5f, 0.365f, 0.5f, 0.365f, 0.01f, A(dark, 0.5f))
                               .Socket(0f, 0f, 0.3f, C("1E1410"), White, 0.4f);
            Tile side = Base(2).Box(0f, 0.3f, 0.15f, 0.045f, C("3A2414"), 0.045f).Box(0f, 0.31f, 0.13f, 0.02f, C("1E1410"), 0.02f);
            for (int s = -1; s <= 1; s += 2)
                side.Poly(ink, 0f, s * 0.16f - 0.09f, -0.12f, s * 0.16f + 0.09f, -0.12f, s * 0.16f, 0.02f).Box(s * 0.16f, -0.2f, 0.035f, 0.09f, ink);
            side.Line(-0.3f, -0.34f, 0.3f, -0.34f, 0.03f, ink);
            Tile top = Base(3).Box(0f, 0f, 0.5f, 0.07f, tape).Box(0f, 0f, 0.07f, 0.5f, tape).Line(-0.5f, 0f, 0.5f, 0f, 0.008f, A(dark, 0.6f));
            Tile back = Base(4).Box(0f, 0.1f, 0.07f, 0.5f, tape);
            for (int i = 0; i < 9; i++) back.Box(-0.2f + i * 0.05f, -0.3f, i % 3 == 0 ? 0.016f : 0.008f, 0.08f, ink);
            k.Body(face, side, top, back, D(card, 0.7f), m => Look(m, false, 0.4f, 0.2f, C("FFD9A0")));

            k.Eye(new EyeSpec { r = 0.3f, rim = C("E9BD80"), rimW = 0.04f, white = C("1E1410"), irisR = 0f, pupil = White, pupilR = 0.36f, glowPupil = 0.7f, glintR = 0f });

            // bow tie under the eye (it follows the face)
            var bow = new Part();
            Color mustard = C("D9982E"), plum = C("6A3A6E");
            for (int s = -1; s <= 1; s += 2)
                bow.Prism(new[] { V(s * 0.02f, 0f, 0f), V(s * 0.19f, 0.09f, 0f), V(s * 0.19f, -0.09f, 0f) }, V(0f, 0f, -0.06f), mustard);
            bow.Box(V(0f, 0f, -0.035f), V(0.07f, 0.09f, 0.08f), plum);
            k.Add("BowTie", bow, k.faceRig, V(0f, -0.41f, -0.5f));

            k.Cloth(new CapeSpec { outer = C("F6F0F2"), lining = C("D9C9E2"), hem = C("D9C9E2"), hemW = 0.08f, collar = C("D9982E"), collarW = 0.1f,
                                   patternId = 2, patternScale = 1f, patternSize = 0.06f, pattern = C("B9A8C2"), length = 0.78f });
        }

        // ================================================================== Dozer - a rusted yard robot with one camera eye

        static void Dozer(Kit k)
        {
            Color yel = C("EDB42C"), rust = C("8E4A1C"), steel = C("77726C"), dark = C("2E2A28"), amber = C("FFC340");
            Tile Base(int seed)
            {
                Tile t = T(yel).Blotch(A(D(yel, 1.12f), 0.5f), 4f, 0.32f, seed + 3).Blotch(A(rust, 0.92f), 6f, 0.3f, seed, 0.4f)
                               .Blotch(A(D(rust, 0.7f), 0.8f), 11f, 0.16f, seed + 9, 0.3f).Vignette(0.14f);
                foreach (float x in new[] { -0.42f, 0.42f }) foreach (float y in new[] { -0.42f, 0.42f }) t.Rivet(x, y, 0.028f, steel);
                return t;
            }
            Tile face = Base(1).Line(-0.5f, 0.26f, 0.5f, 0.26f, 0.012f, A(dark, 0.55f));
            face.Box(-0.26f, 0.37f, 0.045f, 0.04f, steel).Box(-0.15f, 0.37f, 0.03f, 0.04f, steel).Box(-0.05f, 0.37f, 0.045f, 0.04f, steel).Box(-0.05f, 0.385f, 0.02f, 0.03f, yel);
            face.Plate(0f, -0.41f, 0.22f, 0.065f, steel, 0.02f);
            for (int i = -2; i <= 2; i++) face.Box(i * 0.075f, -0.41f, 0.018f, 0.04f, dark);
            face.Socket(0f, -0.02f, 0.3f, C("241F1C"), amber, 0.5f);
            Tile side = Base(2).Disc(0f, -0.015f, 0.32f, A(Black, 0.3f)).Ring(0f, 0f, 0.27f, 0.06f, steel).Disc(0f, 0f, 0.21f, D(yel, 0.9f)).Ring(0f, 0f, 0.12f, 0.035f, steel).Disc(0f, 0f, 0.05f, dark);
            for (int i = 0; i < 8; i++) side.Disc(Mathf.Cos(i * 0.785f) * 0.27f, Mathf.Sin(i * 0.785f) * 0.27f, 0.016f, dark);
            Tile top = Base(3).Box(0f, 0f, 0.3f, 0.36f, A(dark, 0.5f), 0.03f).Box(0f, 0f, 0.285f, 0.345f, D(yel, 1.04f), 0.025f);
            Tile back = Base(4);
            for (int i = 0; i < 4; i++) back.Box(0f, 0.2f - i * 0.11f, 0.3f, 0.03f, dark, 0.03f);
            k.Body(face, side, top, back, D(yel, 0.55f), m => Look(m, false, 0.45f, 0.24f, C("FFDC78")));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = -0.02f, r = 0.3f, rim = steel, rimW = 0.075f, rimH = 0.075f, white = C("241F1C"), iris = C("5E4A30"), irisR = 0.72f,
                                pupil = amber, pupilR = 0.38f, glowPupil = 1f, glintR = 0.1f });
            // the grill stands out of the face too
            var grill = new Part();
            grill.Box(V(0f, 0f, -0.03f), V(0.5f, 0.1f, 0.06f), steel).Box(V(0f, -0.045f, -0.045f), V(0.36f, 0.06f, 0.09f), D(steel, 0.75f));
            k.Add("Grill", grill, k.faceRig, V(0f, -0.43f, -0.5f));

            // two hinged flaps for ears
            for (int s = -1; s <= 1; s += 2)
            {
                var flap = new Part();
                flap.Cyl(V(0f, 0f, -0.17f), V(0f, 0f, 0.17f), 0.055f, 0.055f, steel, 10);
                flap.At(Vector3.zero, V(0f, 0f, -s * 38f));
                flap.Box(V(0f, 0.22f, 0f), V(0.05f, 0.4f, 0.3f), yel).Box(V(0f, 0.3f, 0.06f), V(0.054f, 0.12f, 0.1f), rust);
                var go = k.Add(s < 0 ? "FlapL" : "FlapR", flap, null, V(s * 0.36f, 0.53f, -0.05f));
                k.Spring(go, 0.36f, 150f, 7f, 1.6f, 22f, 1.2f);
            }
            // a lever antenna with a ball
            var ant = new Part();
            ant.Cyl(V(0f, 0f, 0f), V(0f, 0.42f, 0f), 0.022f, 0.014f, steel, 6).Sphere(V(0f, 0.45f, 0f), 0.055f, steel).Cyl(V(0f, -0.02f, 0f), V(0f, 0.04f, 0f), 0.05f, 0.04f, dark, 8);
            var antGo = k.Add("Antenna", ant, null, V(0f, 0.5f, -0.36f));
            k.Spring(antGo, 0.45f, 70f, 3.5f, 1.2f, 38f, 1.6f);

            k.Cloth(new CapeSpec { outer = C("7A5A3A"), outer2 = C("5E4028"), lining = C("4A3220"), hem = C("4A3220"), hemW = 0f, hemShape = 1, hemDepth = 0.26f,
                                   patternId = 1, patternScale = 5f, patternSize = 0.12f, pattern = A(C("5E4028"), 0.6f), length = 0.85f, flare = 1.1f });
        }

        // ================================================================== Jade - a dreadlock bun, braids with beads, one green eye

        static void Jade(Kit k)
        {
            Color skin = C("B86C40"), hair = C("1B1A24"), hairLow = C("0C0B12"), green = C("6CFF2A"), red = C("FF4A3A"), silver = C("D8DCE6");
            Tile Base() => T(skin).Shade(0.9f, 1.04f).Vignette(0.13f).Box(0f, -0.41f, 0.5f, 0.1f, green).Line(-0.5f, -0.31f, 0.5f, -0.31f, 0.02f, C("17161E"));
            Tile face = Base().Line(0f, -0.5f, 0f, -0.33f, 0.022f, C("17161E")).Box(0.24f, -0.41f, 0.09f, 0.04f, red, 0.01f).Box(0.24f, -0.41f, 0.09f, 0.012f, White)
                              .Ellipse(0f, -0.25f, 0.065f, 0.022f, C("7A3A30")).Socket(0f, 0.03f, 0.28f, White, C("3FD45A"), 0.45f);
            Tile side = Base().Disc(0f, -0.41f, 0.06f, C("17161E")).Ring(0f, -0.41f, 0.035f, 0.012f, White);
            Tile back = Base();
            Tile top = T(hair);
            k.Body(face, side, top, back, D(skin, 0.6f), m => Look(m, true, 0.3f, 0.32f, C("FFC89A"), 1.6f, 1.16f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.03f, r = 0.28f, rim = C("2A1810"), rimW = 0.03f, white = C("F6F6EE"), iris = C("3FD45A"), irisR = 0.62f, glowIris = 0.25f,
                                pupil = Black, pupilR = 0.28f, glintR = 0.15f, lid = true, lidColor = C("2A1810"), lidTilt = 0f, lidCover = 0.16f });

            // scalp cap + silver hoops
            var cap = new Part();
            cap.Box(V(0f, 0.545f, 0f), V(1.07f, 0.1f, 1.07f), hair);
            for (int s = -1; s <= 1; s += 2) cap.Ring(V(s * 0.515f, -0.26f, -0.3f), V(s, 0f, 0f), 0.1f, 0.072f, 0.025f, silver, 16);
            k.Add("HairCap", cap, null, default, true);

            // the bun: a knot of locs that bounces
            var bun = new Part();
            bun.Sphere(V(0f, 0.25f, 0f), V(0.36f, 0.3f, 0.36f), hair, 0f, 12, 8, hairLow);
            bun.Sphere(V(-0.22f, 0.15f, 0.1f), 0.2f, hair, 0f, 10, 7, hairLow).Sphere(V(0.23f, 0.16f, 0.04f), 0.2f, hair, 0f, 10, 7, hairLow);
            bun.Sphere(V(0f, 0.17f, -0.24f), 0.22f, hair, 0f, 10, 7, hairLow).Sphere(V(0.04f, 0.46f, 0.02f), 0.19f, hair, 0f, 10, 7, hairLow);
            bun.Sphere(V(-0.1f, 0.2f, 0.26f), 0.16f, hair, 0f, 10, 7, hairLow);
            bun.Ring(V(0f, 0.36f, 0f), Vector3.up, 0.34f, 0.3f, 0.035f, red, 14).Ring(V(0f, 0.12f, 0f), Vector3.up, 0.38f, 0.34f, 0.03f, green, 14, 0.4f);
            var bunGo = k.Add("Bun", bun, null, V(0f, 0.56f, -0.04f), true);
            k.Spring(bunGo, 0.42f, 110f, 7f, 1.3f, 15f, 0f, 0.1f);

            // braids with beads, hanging at the corners and down the back (never over the eye)
            var list = new List<HeroStrands.Strand>();
            Color[] beads = { red, green, silver };
            Vector3[] roots = { V(-0.47f, 0.5f, 0.44f), V(0.47f, 0.5f, 0.44f), V(-0.5f, 0.5f, -0.42f), V(0.5f, 0.5f, -0.42f), V(-0.26f, 0.52f, -0.5f), V(0.26f, 0.52f, -0.5f),
                                V(0f, 0.54f, -0.5f), V(-0.3f, 0.78f, -0.2f), V(0.3f, 0.78f, -0.2f) };
            float[] lens = { 0.7f, 0.74f, 0.82f, 0.78f, 0.9f, 0.86f, 0.95f, 1.0f, 0.96f };
            for (int i = 0; i < roots.Length; i++)
            {
                Vector3 r = roots[i];
                Vector3 dir = V(r.x * 0.5f, i >= 7 ? -0.2f : -1f, r.z < 0f ? -0.35f : 0.12f);
                list.Add(Kit.Strand(r, dir, lens[i], 0.078f, 0.055f, hair, hair, i >= 7 ? 0.9f : 0.15f, 0.12f, 0.82f, beads[i % 3]));
            }
            k.Strands("Braids", list, 6, 6, s => { s.gravity = 9f; s.drag = 2.2f; s.rootShape = 0.32f; s.tipShape = 0.02f; s.flutter = 0.9f; });

            k.Cloth(new CapeSpec { outer = green, outer2 = C("3FD41A"), lining = C("17161E"), hem = C("17161E"), hemW = 0.09f, collar = C("17161E"), collarW = 0.08f,
                                   patternId = 10, patternSize = 0.46f, pattern = C("17161E"), length = 0.82f, flare = 1.2f });
        }
    }
}
#endif
