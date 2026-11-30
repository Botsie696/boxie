#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace Heroes.Build
{
    public static partial class HeroDefs
    {
        // ================================================================== Grin - a beanie pulled low over a wall of teeth

        static void Grin(Kit k)
        {
            Color skin = C("EBCFAC"), grey = C("AEB1C4"), dgrey = C("7C8096"), ink = C("1E1C22"), shirt = C("3E4A78");
            Tile Base() => T(skin).Shade(0.92f, 1.03f).Vignette(0.13f).Box(0f, -0.44f, 0.5f, 0.07f, shirt);
            Tile face = Base().Box(0f, -0.25f, 0.37f, 0.135f, ink, 0.11f).Box(0f, -0.25f, 0.345f, 0.11f, White, 0.09f)
                              .Line(-0.34f, -0.25f, 0.34f, -0.25f, 0.014f, ink);
            foreach (float x in new[] { -0.21f, -0.07f, 0.07f, 0.21f }) face.Line(x, -0.35f, x, -0.15f, 0.014f, ink);
            face.Socket(0f, 0.09f, 0.27f, White, ink, 0.4f);
            Tile side = Base().Disc(0f, -0.1f, 0.13f, D(skin, 0.8f)).Disc(-0.01f, -0.1f, 0.095f, skin)
                              .Line(-0.04f, -0.14f, 0.04f, -0.06f, 0.014f, D(skin, 0.6f)).Line(-0.04f, -0.06f, 0.04f, -0.14f, 0.014f, D(skin, 0.6f));
            Tile back = Base().Line(-0.16f, -0.44f, -0.06f, -0.42f, 0.016f, White).Line(-0.06f, -0.42f, 0.02f, -0.46f, 0.016f, White).Line(0.02f, -0.46f, 0.14f, -0.42f, 0.016f, White);
            k.Body(face, side, T(grey), back, D(skin, 0.6f), m => Look(m, false, 0.35f, 0.2f, C("FFE6C8")));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.09f, r = 0.27f, rim = ink, rimW = 0.03f, irisR = 0f, pupil = ink, pupilR = 0.5f, glintR = 0.16f });

            // the cuff sits low enough to hood the eye on every face
            var cuff = new Part();
            cuff.Box(V(0f, 0.385f, 0f), V(1.13f, 0.3f, 1.13f), grey);
            for (int i = -3; i <= 3; i++)
            {
                cuff.Box(V(i * 0.15f, 0.385f, 0.57f), V(0.035f, 0.3f, 0.02f), dgrey).Box(V(i * 0.15f, 0.385f, -0.57f), V(0.035f, 0.3f, 0.02f), dgrey);
                cuff.Box(V(0.57f, 0.385f, i * 0.15f), V(0.02f, 0.3f, 0.035f), dgrey).Box(V(-0.57f, 0.385f, i * 0.15f), V(0.02f, 0.3f, 0.035f), dgrey);
            }
            k.Add("Cuff", cuff);
            var dome = new Part();
            dome.Sphere(V(0f, 0.02f, -0.02f), V(0.55f, 0.33f, 0.55f), grey, 0f, 14, 8, dgrey);
            var domeGo = k.Add("Beanie", dome, null, V(0f, 0.52f, 0f), true);
            k.Spring(domeGo, 0.4f, 120f, 9f, 1.5f, 12f, 0f, 0.1f);
            var tip = new Part();
            tip.Sphere(V(0f, 0.08f, -0.04f), V(0.3f, 0.2f, 0.3f), grey, 0f, 12, 7, dgrey).Sphere(V(0f, 0.2f, -0.12f), V(0.2f, 0.13f, 0.2f), D(grey, 1.06f), 0f, 10, 6, dgrey);
            var tipGo = k.Add("BeanieTip", tip, domeGo.transform, V(0f, 0.24f, -0.08f), true);
            k.Spring(tipGo, 0.26f, 55f, 5f, 2.4f, 38f, 0.6f, 0.12f, 5f);

            k.Cloth(new CapeSpec { outer = shirt, lining = C("DAD6CE"), hem = C("DAD6CE"), hemW = 0.07f, patternId = 4, patternScale = 2.2f, patternSize = 0.16f, pattern = White, length = 0.8f });
        }

        // ================================================================== Grump - an angry eye under a slouchy pink beanie

        static void Grump(Kit k)
        {
            Color skin = C("F4703C"), pink = C("EC4472"), dpink = C("B8275C"), ink = C("1E141A");
            Tile Base() => T(skin).Shade(0.9f, 1.04f).Vignette(0.14f).Box(0f, -0.4f, 0.5f, 0.12f, pink).Line(-0.5f, -0.285f, 0.5f, -0.285f, 0.022f, dpink);
            Tile face = Base().Line(-0.08f, -0.3f, -0.1f, -0.47f, 0.02f, C("FFC2D2")).Line(0.08f, -0.3f, 0.1f, -0.47f, 0.02f, C("FFC2D2"))
                              .Socket(0f, 0f, 0.3f, White, ink, 0.45f);
            k.Body(face, Base(), T(pink), Base(), D(skin, 0.6f), m => Look(m, false, 0.4f, 0.22f, C("FFB48A")));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { r = 0.3f, rim = ink, rimW = 0.03f, irisR = 0f, pupil = ink, pupilR = 0.42f, glintR = 0.15f,
                                lid = true, lidColor = ink, lidTilt = 17f, lidCover = 0.33f });

            var cuff = new Part();
            cuff.Box(V(0f, 0.46f, 0f), V(1.12f, 0.18f, 1.12f), D(pink, 0.9f));
            for (int i = -3; i <= 3; i++)
            {
                cuff.Box(V(i * 0.15f, 0.46f, 0.565f), V(0.03f, 0.18f, 0.02f), dpink).Box(V(i * 0.15f, 0.46f, -0.565f), V(0.03f, 0.18f, 0.02f), dpink);
                cuff.Box(V(0.565f, 0.46f, i * 0.15f), V(0.02f, 0.18f, 0.03f), dpink).Box(V(-0.565f, 0.46f, i * 0.15f), V(0.02f, 0.18f, 0.03f), dpink);
            }
            k.Add("Cuff", cuff);
            var dome = new Part();
            dome.Sphere(V(0f, 0.03f, -0.02f), V(0.54f, 0.36f, 0.54f), pink, 0f, 14, 8, dpink);
            var domeGo = k.Add("Beanie", dome, null, V(0f, 0.54f, 0f), true);
            k.Spring(domeGo, 0.42f, 110f, 8f, 1.6f, 13f, 0f, 0.12f);
            var tip = new Part();
            tip.Cyl(V(0f, 0f, 0f), V(0f, 0.24f, -0.16f), 0.24f, 0.1f, pink, 10).Sphere(V(0f, 0.3f, -0.2f), 0.13f, C("FF86AA"), 0f, 10, 7, pink);
            var tipGo = k.Add("BeanieTip", tip, domeGo.transform, V(0f, 0.26f, -0.06f), true);
            k.Spring(tipGo, 0.3f, 50f, 4.5f, 2.6f, 42f, 0.8f, 0.14f, 6f);

            k.Cloth(new CapeSpec { outer = pink, outer2 = dpink, lining = C("3B7E8C"), hem = C("3B7E8C"), hemW = 0.09f, patternId = 6, patternScale = 3f, patternSize = 0.55f,
                                   pattern = dpink, length = 0.82f, flare = 1.22f });
        }

        // ================================================================== Squish - a sponge block: dents, buck teeth, one enormous eye

        static void Squish(Kit k)
        {
            Color yel = C("FFE23A"), pit = C("C9A21C"), lip = C("FFF59A"), brown = C("8E5C2C"), ink = C("1E1410");
            Tile Base(float[] dents)
            {
                Tile t = T(yel).Shade(0.93f, 1.03f).Vignette(0.1f);
                for (int i = 0; i < dents.Length; i += 4) t.Dent(dents[i], dents[i + 1], dents[i + 2], dents[i + 3], pit, lip, i * 13f);
                t.Box(0f, -0.43f, 0.5f, 0.075f, brown).Box(0f, -0.335f, 0.5f, 0.024f, White);
                for (int i = -2; i <= 2; i++) t.Box(i * 0.2f, -0.415f, 0.045f, 0.016f, ink);
                return t;
            }
            Tile face = Base(new[] { -0.4f, 0.4f, 0.06f, 0.045f, 0.41f, 0.36f, 0.05f, 0.06f, -0.43f, 0.02f, 0.04f, 0.055f, 0.43f, -0.02f, 0.045f, 0.04f });
            face.Disc(-0.36f, -0.2f, 0.06f, A(C("FF9A3A"), 0.75f), 0f, 0.02f).Disc(0.36f, -0.2f, 0.06f, A(C("FF9A3A"), 0.75f), 0f, 0.02f);
            for (int s = -1; s <= 1; s += 2) for (int i = -1; i <= 1; i++) face.Disc(s * 0.36f + i * 0.03f, -0.19f - Mathf.Abs(i) * 0.012f, 0.009f, C("C8501E"));
            face.Ellipse(0f, -0.235f, 0.235f, 0.08f, D(yel, 0.55f)).Ellipse(0f, -0.235f, 0.215f, 0.066f, C("7A1420")).Ellipse(0f, -0.25f, 0.16f, 0.04f, C("2A0508"))
                .Ellipse(0.02f, -0.275f, 0.09f, 0.024f, C("F07A8A")).Box(-0.05f, -0.19f, 0.042f, 0.03f, White, 0.012f).Box(0.05f, -0.19f, 0.042f, 0.03f, White, 0.012f);
            face.Socket(0f, 0.16f, 0.29f, C("F8F6EE"), C("5CC8F0"), 0.4f);
            Tile side = Base(new[] { -0.2f, 0.22f, 0.1f, 0.08f, 0.22f, 0.3f, 0.06f, 0.075f, 0.05f, -0.03f, 0.085f, 0.1f, -0.3f, -0.14f, 0.065f, 0.05f, 0.31f, -0.16f, 0.07f, 0.06f, -0.05f, 0.41f, 0.04f, 0.035f });
            Tile back = Base(new[] { 0.2f, 0.2f, 0.09f, 0.1f, -0.24f, 0.3f, 0.07f, 0.06f, -0.08f, -0.02f, 0.1f, 0.08f, 0.3f, -0.14f, 0.05f, 0.06f, -0.34f, -0.16f, 0.055f, 0.05f });
            Tile top = T(yel).Vignette(0.1f).Dent(-0.22f, 0.2f, 0.09f, 0.08f, pit, lip).Dent(0.24f, 0.26f, 0.06f, 0.07f, pit, lip).Dent(0.1f, -0.12f, 0.1f, 0.085f, pit, lip)
                             .Dent(-0.3f, -0.24f, 0.06f, 0.055f, pit, lip).Dent(0.34f, -0.3f, 0.05f, 0.05f, pit, lip);
            k.Body(face, side, top, back, D(brown, 0.7f), m => Look(m, false, 0.42f, 0.26f, C("FFF0A0")));

            k.Eye(new EyeSpec { y = 0.16f, r = 0.29f, rim = ink, rimW = 0.024f, white = C("F8F6EE"), iris = C("5CC8F0"), irisR = 0.54f, pupil = ink, pupilR = 0.27f, glintR = 0.15f,
                                lashes = 3, lashColor = ink });
            var nose = new Part();
            nose.Cyl(V(0f, 0f, 0f), V(0f, 0.01f, -0.13f), 0.055f, 0.05f, C("F2C81E"), 10).Sphere(V(0f, 0.01f, -0.13f), 0.052f, C("F7D43A"));
            k.Add("Nose", nose, k.faceRig, V(0f, -0.14f, -0.5f));

            k.Cloth(new CapeSpec { outer = brown, outer2 = D(brown, 0.8f), lining = C("F4F0E6"), hem = D(brown, 0.6f), hemW = 0.08f, collar = C("F4F0E6"), collarW = 0.2f,
                                   patternId = 3, patternSize = 0.16f, pattern = C("E0243F"), hemShape = 4, hemDepth = 0.07f, length = 0.78f });
        }

        // ================================================================== Tubey - a yellow tube TV with one hot pink pixel eye

        static void Tubey(Kit k)
        {
            Color yel = C("2ED3C0"), grime = C("1B8F86"), screen = C("15101C"), pink = C("FF3FB4"), teal = C("FFD23A"), dark = C("2A2530");
            Tile Base(int seed) => T(yel).Shade(0.92f, 1.04f).Blotch(A(grime, 0.55f), 6f, 0.24f, seed, 0.45f).Vignette(0.11f);
            Tile face = Base(1).Box(0f, 0.045f, 0.42f, 0.35f, D(yel, 0.68f), 0.1f).Box(0f, 0.05f, 0.39f, 0.32f, screen, 0.085f)
                               .Disc(0f, 0.05f, 0.3f, A(pink, 0.3f), 0.25f, 0.12f);
            for (int i = 0; i < 9; i++) face.Box(0f, -0.23f + i * 0.07f, 0.37f, 0.007f, A(Black, 0.35f));
            face.Line(-0.31f, 0.3f, -0.2f, 0.32f, 0.022f, A(White, 0.35f)).Disc(0.31f, -0.39f, 0.045f, C("E84A8A")).Disc(0.31f, -0.385f, 0.02f, C("FFB0D0"))
                .Disc(0.18f, -0.39f, 0.035f, teal).Box(-0.25f, -0.375f, 0.11f, 0.008f, dark).Box(-0.25f, -0.4f, 0.11f, 0.008f, dark).Box(-0.25f, -0.425f, 0.11f, 0.008f, dark);
            face.Disc(0f, 0.05f, 0.24f, pink, 1f).Disc(0f, 0.05f, 0.1f, C("FFD6F0"), 1f);
            Tile side = Base(2);
            for (int i = 0; i < 5; i++) side.Box(0.12f, 0.26f - i * 0.075f, 0.24f, 0.02f, dark, 0.02f);
            side.Disc(-0.2f, -0.24f, 0.13f, teal).Ring(-0.2f, -0.24f, 0.09f, 0.02f, White).Disc(-0.2f, -0.24f, 0.04f, C("FFE23A")).Box(0.2f, -0.3f, 0.12f, 0.055f, C("FF7A3A"), 0.02f, -8f);
            Tile back = Base(3).Box(0f, 0f, 0.37f, 0.37f, D(yel, 0.74f), 0.07f).Box(0f, 0.01f, 0.35f, 0.35f, D(yel, 0.86f), 0.06f).Disc(-0.2f, 0.2f, 0.05f, dark);
            foreach (float x in new[] { -0.3f, 0.3f }) foreach (float y in new[] { -0.3f, 0.3f }) back.Rivet(x, y, 0.025f, C("C8C8D0"));
            Tile top = Base(4).Disc(0f, 0f, 0.13f, dark).Disc(0f, 0f, 0.07f, C("5A5560"));
            k.Body(face, side, top, back, D(yel, 0.55f), m => Look(m, false, 0.42f, 0.22f, C("B8FFF0"), 1.9f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.05f, r = 0.24f, rimW = 0f, white = pink, glowWhite = 1f, iris = C("FF8AD4"), glowIris = 1f, irisR = 0.62f,
                                pupil = C("FFF0FA"), glowPupil = 1f, pupilR = 0.28f, glintR = 0f });

            // rabbit-ear antenna
            var ant = new Part();
            ant.Box(V(0f, 0.03f, 0f), V(0.2f, 0.07f, 0.16f), dark);
            for (int s = -1; s <= 1; s += 2)
                ant.Cyl(V(s * 0.03f, 0.06f, 0f), V(s * 0.34f, 0.62f, -0.04f), 0.018f, 0.012f, C("D0D0DA"), 6).Sphere(V(s * 0.34f, 0.64f, -0.04f), 0.05f, s < 0 ? pink : C("5CE0FF"), 0.8f);
            var antGo = k.Add("Antenna", ant, null, V(0f, 0.5f, 0f));
            k.Spring(antGo, 0.55f, 75f, 4f, 1.1f, 26f, 2f);

            // a loose cable
            var cable = new List<HeroStrands.Strand> { Kit.Strand(V(-0.3f, 0.18f, -0.5f), V(-0.3f, -0.4f, -1f), 0.85f, 0.03f, 0.03f, C("FF6AD5"), C("B44AFF"), 0.2f, 0.3f, 1f, White) };
            k.Strands("Cable", cable, 7, 5, s => { s.gravity = 9f; s.drag = 2.2f; s.rootShape = 0.2f; s.tipShape = 0f; s.flutter = 1.4f; }, false);

            k.Cloth(new CapeSpec { outer = C("FF7A3A"), outer2 = C("E0503A"), lining = C("FFD23A"), hem = C("FFD23A"), hemW = 0.08f, collar = C("FFD23A"), collarW = 0.1f,
                                   patternId = 3, patternSize = 0.36f, pattern = pink, length = 0.8f });
        }

        // ================================================================== Cotton - two candy afro puffs

        static void Cotton(Kit k)
        {
            Color skin = C("FFCBE0"), pink = C("FF8FC7"), blue = C("7FD4FF"), lilac = C("C9A8FF"), plum = C("B8508A");
            Tile Base() => T(skin).Shade(0.94f, 1.03f).Vignette(0.08f).Box(0f, -0.47f, 0.5f, 0.045f, White);
            Tile WithScallops(Tile t) { for (int i = -4; i <= 4; i++) t.Disc(i * 0.125f, -0.425f, 0.062f, White); return t; }
            Tile face = WithScallops(Base()).Disc(-0.34f, -0.17f, 0.075f, A(C("FF6FA8"), 0.55f), 0f, 0.04f).Disc(0.34f, -0.17f, 0.075f, A(C("FF6FA8"), 0.55f), 0f, 0.04f)
                .Line(-0.07f, -0.29f, 0f, -0.325f, 0.018f, plum).Line(0f, -0.325f, 0.07f, -0.29f, 0.018f, plum).Socket(0f, 0.03f, 0.29f, White, C("9A6BFF"), 0.32f);
            Tile side = WithScallops(Base()).Disc(0f, 0f, 0.09f, A(lilac, 0.8f)).Disc(0f, 0f, 0.045f, White);
            k.Body(face, side, T(lilac), WithScallops(Base()), D(skin, 0.7f), m => Look(m, false, 0.25f, 0.24f, C("FFE0F0")));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.03f, r = 0.29f, rim = plum, rimW = 0.028f, iris = C("9A6BFF"), irisR = 0.64f, pupil = C("2A1450"), pupilR = 0.3f, glintR = 0.2f,
                                lashes = 3, lashColor = plum });

            var rng = new System.Random(7);
            for (int s = -1; s <= 1; s += 2)
            {
                Color c = s < 0 ? pink : blue, low = s < 0 ? C("E062A6") : C("4FA8E0");
                var puff = new Part();
                puff.Sphere(V(s * 0.06f, 0.3f, 0f), 0.4f, c, 0f, 14, 9, low);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 0.7f + s, e = 0.2f + (float)rng.NextDouble() * 1.0f;
                    Vector3 d = V(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e) * 0.9f + 0.1f, Mathf.Sin(a) * Mathf.Cos(e));
                    puff.Sphere(V(s * 0.06f, 0.3f, 0f) + d * 0.3f, 0.17f + (float)rng.NextDouble() * 0.06f, D(c, 1.05f), 0f, 9, 6, low);
                }
                var go = k.Add(s < 0 ? "PuffL" : "PuffR", puff, null, V(s * 0.4f, 0.48f, -0.02f), true);
                k.Spring(go, 0.45f, 70f, 5f, 1.7f, 19f, 0.5f, 0.16f);
            }
            var mid = new Part();
            mid.Sphere(V(0f, 0.14f, 0f), V(0.38f, 0.24f, 0.44f), lilac, 0f, 12, 7, C("9A78E0"));
            Color bow = C("FFE36A");
            for (int s = -1; s <= 1; s += 2) mid.Prism(new[] { V(s * 0.02f, 0.3f, 0.3f), V(s * 0.2f, 0.4f, 0.3f), V(s * 0.2f, 0.2f, 0.3f) }, V(0f, 0f, 0.08f), bow);
            mid.Sphere(V(0f, 0.3f, 0.34f), 0.055f, C("FFB83A"));
            var midGo = k.Add("PuffTop", mid, null, V(0f, 0.5f, 0f), true);
            k.Spring(midGo, 0.3f, 100f, 7f, 1.2f, 12f, 0f, 0.1f);

            k.Cloth(new CapeSpec { outer = pink, outer2 = blue, lining = White, hem = White, hemW = 0.07f, patternId = 6, patternScale = 3.4f, patternSize = 0.4f, pattern = White,
                                   hemShape = 4, hemDepth = 0.1f, length = 0.82f, flare = 1.25f });
        }

        // ================================================================== Funk - the biggest afro in the game

        static void Funk(Kit k)
        {
            Color skin = C("BC763E"), afro = C("1C1318"), low = C("08060A"), band = C("FF7A1A"), gold = C("FFC83A"), purple = C("7A2BE2");
            Tile Base() => T(skin).Shade(0.9f, 1.04f).Vignette(0.13f).Box(0f, -0.43f, 0.5f, 0.08f, purple).Line(-0.5f, -0.35f, 0.5f, -0.35f, 0.02f, gold);
            Tile face = Base().Box(0f, -0.235f, 0.205f, 0.07f, C("3A1A14"), 0.07f).Box(0f, -0.23f, 0.185f, 0.05f, White, 0.05f).Line(0f, -0.28f, 0f, -0.18f, 0.01f, A(Black, 0.5f))
                              .Line(-0.09f, -0.275f, -0.09f, -0.185f, 0.008f, A(Black, 0.35f)).Line(0.09f, -0.275f, 0.09f, -0.185f, 0.008f, A(Black, 0.35f))
                              .Socket(0f, 0.03f, 0.28f, White, C("FFB300"), 0.45f);
            Tile side = Base().Poly(gold, 0f, 0f, -0.33f, 0.035f, -0.4f, 0f, -0.47f, -0.035f, -0.4f);
            k.Body(face, side, T(afro), Base(), D(skin, 0.6f), m => Look(m, true, 0.3f, 0.32f, C("FFC89A"), 1.6f, 1.16f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.03f, r = 0.28f, rim = C("2A1810"), rimW = 0.03f, iris = C("FFB300"), irisR = 0.62f, glowIris = 0.2f, pupil = Black, pupilR = 0.28f, glintR = 0.18f });

            var hb = new Part();
            hb.Box(V(0f, 0.43f, 0.515f), V(1.07f, 0.075f, 0.035f), band).Box(V(0f, 0.43f, -0.515f), V(1.07f, 0.075f, 0.035f), band)
              .Box(V(0.515f, 0.43f, 0f), V(0.035f, 0.075f, 1.07f), band).Box(V(-0.515f, 0.43f, 0f), V(0.035f, 0.075f, 1.07f), band);
            k.Add("Headband", hb);

            var a = new Part();
            Vector3 c = V(0f, 0.4f, -0.04f), rad = V(0.8f, 0.62f, 0.8f);
            a.Sphere(c, rad, afro, 0f, 18, 11, low);
            var rng = new System.Random(3);
            for (int i = 0; i < 22; i++)
            {
                float az = i * 2.399f, el = Mathf.Lerp(-0.05f, 1.45f, (float)rng.NextDouble());
                Vector3 d = V(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                a.Sphere(c + Vector3.Scale(d, rad) * 0.86f, 0.2f + (float)rng.NextDouble() * 0.09f, D(afro, 1.7f), 0f, 9, 6, low);
            }
            // the pick
            a.At(V(0.42f, 0.86f, -0.4f), V(18f, 0f, -28f));
            a.Box(V(0f, 0.12f, 0f), V(0.07f, 0.3f, 0.05f), gold).Sphere(V(0f, 0.31f, 0f), 0.085f, gold);
            a.Origin();
            var go = k.Add("Afro", a, null, V(0f, 0.45f, 0f), true);
            k.Spring(go, 0.65f, 85f, 6f, 1.5f, 15f, 0.5f, 0.14f);

            k.Cloth(new CapeSpec { outer = purple, outer2 = C("4A16A8"), lining = gold, hem = gold, hemW = 0.07f, patternId = 9, patternScale = 3f, patternSize = 0.62f, pattern = gold,
                                   glow = 0.5f, hemShape = 4, hemDepth = 0.09f, length = 0.85f, flare = 1.25f });
        }

        // ================================================================== Kasa - a bandaged wanderer under a straw hat

        static void Kasa(Kit k)
        {
            Color green = C("2F8F5F"), wrap = C("EEE9DE"), straw = C("DDAE3E"), cord = C("B03434"), visor = C("5CFF4A"), mustard = C("E2B232");
            Tile Wrapped(int seed, bool gap)
            {
                Tile t = T(D(green, 0.55f));
                var rng = new System.Random(seed);
                for (int i = 0; i < 9; i++)
                {
                    float y = -0.48f + i * 0.125f, rot = ((float)rng.NextDouble() - 0.5f) * 9f;
                    if (gap && y > -0.2f && y < 0.2f) continue;
                    t.Box(0f, y - 0.05f, 0.7f, 0.016f, A(Black, 0.35f), 0f, rot).Box(0f, y, 0.7f, 0.055f, D(wrap, 0.9f + 0.1f * (float)rng.NextDouble()), 0f, rot);
                }
                return t.Vignette(0.12f);
            }
            Tile face = Wrapped(1, true).Box(0f, 0.0f, 0.38f, 0.22f, A(visor, 0.28f), 0.1f, 0f, 0.3f, 0.06f).Box(0f, 0.0f, 0.31f, 0.18f, visor, 0.03f, 0f, 1f);
            k.Body(face, Wrapped(2, false), T(D(straw, 0.8f)), Wrapped(3, false), D(green, 0.4f), m => Look(m, true, 0.28f, 0.16f, C("E8FFD8"), 2f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.0f, r = 0.18f, shape = 1, aspect = 1.72f, rim = C("16301F"), rimW = 0.04f, white = visor, glowWhite = 1f, iris = C("B6FFA8"), glowIris = 1f, irisR = 0.62f,
                                pupil = C("1E6B1E"), pupilR = 0.34f, glintR = 0f });
            k.hero.maxPupilOffset = 0.07f;

            var hat = new Part();
            hat.Cyl(V(0f, 0.03f, 0f), V(0f, 0.5f, 0f), 0.72f, 0.05f, straw, 12, 0f, false, true).Cyl(V(0f, 0f, 0f), V(0f, 0.03f, 0f), 0.72f, 0.72f, D(straw, 0.62f), 12)
               .Ring(V(0f, 0.2f, 0f), Vector3.up, 0.51f, 0.44f, 0.035f, cord, 12).Sphere(V(0f, 0.5f, 0f), 0.06f, D(straw, 0.8f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f + 0.3f;
                hat.Box(V(Mathf.Cos(a) * 0.4f, 0.27f, Mathf.Sin(a) * 0.4f), V(0.42f, 0.012f, 0.03f), D(straw, 0.78f), V(0f, -a * Mathf.Rad2Deg, -35f));
            }
            var hatGo = k.Add("Hat", hat, null, V(0f, 0.56f, 0f));
            k.Spring(hatGo, 0.4f, 150f, 10f, 0.9f, 9f);

            var cords = new List<HeroStrands.Strand>();
            float[] angs = { 0.9f, 2.2f, 3.5f, 4.4f, 5.6f };
            float[] lens = { 0.5f, 0.68f, 0.56f, 0.74f, 0.48f };
            for (int i = 0; i < angs.Length; i++)
                cords.Add(Kit.Strand(V(Mathf.Cos(angs[i]) * 0.66f, 0.6f, Mathf.Sin(angs[i]) * 0.66f), V(Mathf.Cos(angs[i]) * 0.1f, -1f, Mathf.Sin(angs[i]) * 0.1f), lens[i],
                                     0.024f, 0.024f, cord, D(cord, 0.8f), 0f, 0.05f, 1f, D(cord, 0.6f)));
            k.Strands("Cords", cords, 5, 5, s => { s.gravity = 9f; s.drag = 2.4f; s.rootShape = 0.12f; s.tipShape = 0f; s.flutter = 1.3f; }, false);

            k.Cloth(new CapeSpec { outer = mustard, outer2 = C("B8861E"), lining = C("8E6414"), hem = C("8E6414"), hemW = 0f, collar = D(mustard, 0.82f), collarW = 0.16f,
                                   hemShape = 1, hemDepth = 0.3f, shoulder = V(0f, 0.3f, -0.53f), width = 0.84f, length = 0.8f, flare = 1.05f });
        }

        // ================================================================== Nyx - a night cat hood with a neon eye

        static void Nyx(Kit k)
        {
            Color ink = C("1B1830"), pink = C("FF4FA3"), gold = C("EBB63C"), lilac = C("B4AEEA"), deep = C("0E0C1A");
            Tile Base(int seed) => T(ink).Blotch(A(C("2E2858"), 0.85f), 4f, 0.36f, seed).Speckle(A(C("FF8AC8"), 0.95f), 20, 0.005f, 0.011f, seed, 0.85f)
                                         .Speckle(A(C("7AA8FF"), 0.95f), 12, 0.005f, 0.01f, seed + 5, 0.7f).Vignette(0.1f);
            Tile face = Base(1).Disc(0f, 0.05f, 0.42f, A(pink, 0.3f), 0.3f, 0.13f).Box(0f, -0.37f, 0.25f, 0.1f, lilac, 0.09f)
                               .Line(-0.07f, -0.385f, 0f, -0.36f, 0.016f, deep).Line(0f, -0.36f, 0.07f, -0.385f, 0.016f, deep).Poly(White, 0f, 0.035f, -0.375f, 0.065f, -0.385f, 0.05f, -0.42f)
                               .Disc(0f, 0.05f, 0.28f, pink, 1f).Box(0f, 0.05f, 0.05f, 0.2f, C("2A0A22"), 0.04f);
            Tile side = Base(2).Disc(0f, 0f, 0.36f, A(pink, 0.22f), 0.2f, 0.12f).Line(-0.2f, -0.2f, 0.2f, 0.2f, 0.11f, pink, 1f).Line(-0.2f, 0.2f, 0.2f, -0.2f, 0.11f, pink, 1f);
            Tile top = Base(3).Rivet(-0.2f, 0f, 0.05f, gold).Rivet(0f, 0f, 0.05f, gold).Rivet(0.2f, 0f, 0.05f, gold);
            Tile back = Base(4).Rivet(0f, 0.12f, 0.1f, gold).Line(-0.3f, -0.3f, 0.3f, -0.3f, 0.02f, A(lilac, 0.5f));
            k.Body(face, side, top, back, deep, m => Look(m, true, 0.5f, 0.1f, C("C8A8FF"), 2.2f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.05f, r = 0.28f, rimW = 0f, white = pink, glowWhite = 1f, iris = C("FFA6D2"), glowIris = 1f, irisR = 0.64f,
                                pupil = C("2A0A22"), pupilR = 0.4f, pupilAspect = 2.4f, glintR = 0f, lid = true, lidColor = deep, lidTilt = 17f, lidCover = 0.3f });

            // gold jaw clamps follow the face
            var clamp = new Part();
            for (int s = -1; s <= 1; s += 2)
                clamp.Box(V(s * 0.4f, -0.37f, -0.035f), V(0.2f, 0.17f, 0.07f), gold).Box(V(s * 0.29f, -0.32f, -0.04f), V(0.08f, 0.07f, 0.08f), gold).Sphere(V(s * 0.42f, -0.37f, -0.075f), 0.035f, D(gold, 0.7f));
            k.Add("Clamps", clamp, k.faceRig, V(0f, 0f, -0.5f));

            for (int s = -1; s <= 1; s += 2)
            {
                var ear = new Part();
                ear.At(Vector3.zero, V(0f, 45f, -s * 10f));
                ear.Cyl(V(0f, 0f, 0f), V(0f, 0.42f, 0f), 0.24f, 0.01f, C("5A4AB0"), 4).Cyl(V(0f, 0.28f, 0f), V(0f, 0.44f, 0f), 0.09f, 0.005f, pink, 4, 0.9f);
                var go = k.Add(s < 0 ? "EarL" : "EarR", ear, null, V(s * 0.3f, 0.48f, -0.02f));
                var sp = k.Spring(go, 0.32f, 190f, 9f, 0.9f, 20f, 0.6f);
                sp.twitchEvery = new Vector2(2.5f, 6f); sp.twitchAngle = 15f;
            }

            k.Cloth(new CapeSpec { outer = ink, outer2 = C("3A1A66"), lining = pink, hem = pink, hemW = 0.05f, patternId = 9, patternScale = 3.2f, patternSize = 0.5f, pattern = gold,
                                   glow = 0.6f, hemShape = 3, hemDepth = 0.24f, length = 0.9f, flare = 1.2f });
        }

        // ================================================================== Sparta - a skull in a crested helmet

        static void Sparta(Kit k)
        {
            Color steel = C("80907E"), dsteel = C("55624F"), red = C("D0223E"), bone = C("EBC76C"), sock = C("16110E"), gold = C("E8B43A");
            Tile Base(int seed)
            {
                Tile t = T(steel).Shade(0.9f, 1.05f).Blotch(A(dsteel, 0.7f), 6f, 0.3f, seed, 0.3f).Speckle(A(D(steel, 1.25f), 0.8f), 12, 0.004f, 0.012f, seed);
                var rng = new System.Random(seed);
                for (int i = 0; i < 4; i++)
                {
                    float x = (float)rng.NextDouble() - 0.5f, y = (float)rng.NextDouble() - 0.5f;
                    t.Line(x, y, x + 0.09f, y + 0.05f, 0.008f, A(D(steel, 1.3f), 0.7f));
                }
                return t.Vignette(0.14f);
            }
            Tile face = Base(1).Box(0f, 0.02f, 0.37f, 0.31f, sock, 0.13f).Box(0f, -0.32f, 0.1f, 0.2f, sock, 0.03f).Box(0f, -0.37f, 0.25f, 0.095f, bone, 0.03f);
            foreach (float x in new[] { -0.15f, -0.05f, 0.05f, 0.15f }) face.Line(x, -0.45f, x, -0.3f, 0.016f, sock);
            face.Line(-0.24f, -0.37f, 0.24f, -0.37f, 0.012f, sock).Box(0f, 0.39f, 0.44f, 0.06f, red, 0.02f).Rivet(-0.3f, 0.39f, 0.022f, gold).Rivet(0.3f, 0.39f, 0.022f, gold)
                .Disc(0f, 0.02f, 0.22f, A(C("FF5A1A"), 0.4f), 0.35f, 0.1f).Disc(0f, 0.02f, 0.15f, C("FF7A1A"), 1f).Disc(0f, 0.02f, 0.07f, C("FFE08A"), 1f);
            Tile side = Base(2).Plate(0f, -0.08f, 0.31f, 0.3f, D(steel, 0.9f), 0.06f).Box(0f, 0.39f, 0.5f, 0.05f, red);
            foreach (float x in new[] { -0.24f, 0.24f }) foreach (float y in new[] { -0.3f, 0.14f }) side.Rivet(x, y, 0.026f, gold);
            Tile back = Base(3).Plate(0f, 0.12f, 0.42f, 0.07f, D(steel, 0.92f)).Plate(0f, -0.08f, 0.42f, 0.07f, D(steel, 0.88f)).Plate(0f, -0.28f, 0.42f, 0.07f, D(steel, 0.84f)).Box(0f, 0.39f, 0.5f, 0.05f, red);
            Tile top = Base(4).Box(0f, 0f, 0.09f, 0.5f, dsteel);
            k.Body(face, side, top, back, D(dsteel, 0.6f), m => Look(m, true, 0.4f, 0.14f, C("E8F0D8"), 2f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.02f, r = 0.25f, rim = dsteel, rimW = 0.05f, rimH = 0.06f, white = sock, iris = C("FF7A1A"), glowIris = 1f, irisR = 0.64f,
                                pupil = C("FFE08A"), glowPupil = 1f, pupilR = 0.3f, glintR = 0f, lid = true, lidColor = red, lidTilt = 9f, lidCover = 0.2f });

            // the crest: a row of plates, each on its own spring
            var plate = new Part();
            plate.Box(V(0f, 0.5f, 0f), V(0.1f, 1f, 0.17f), red).Box(V(0f, 0.06f, 0f), V(0.135f, 0.12f, 0.2f), C("7A1226")).Box(V(0f, 0.94f, 0f), V(0.104f, 0.12f, 0.174f), C("FF5A6A"));
            Mesh plateMesh = k.Save(plate.ToMesh("Sparta_CrestPlate"), k.dir + "/Sparta_CrestPlate.asset");
            float[] heights = { 0.3f, 0.42f, 0.5f, 0.54f, 0.52f, 0.46f, 0.36f };
            for (int i = 0; i < heights.Length; i++)
            {
                float tilt = -6f - i * 5f;
                var go = k.Add("Crest" + i, plateMesh, null, V(0f, 0.5f, 0.44f - i * 0.145f));
                go.transform.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                go.transform.localScale = new Vector3(1f, heights[i], 1f);
                k.Spring(go, 0.4f, 120f, 6.5f, 1.7f, 26f, 2.2f, 0f, 0f, Quaternion.Euler(tilt, 0f, 0f) * Vector3.up);
            }

            k.Cloth(new CapeSpec { outer = red, outer2 = C("9A1430"), lining = C("6A0E22"), hem = gold, hemW = 0.07f, collar = gold, collarW = 0.07f, patternId = 4, patternScale = 1.6f,
                                   patternSize = 0.1f, pattern = A(gold, 0.85f), length = 0.9f, flare = 1.25f });
        }

        // ================================================================== Ash - white locs over a calm ember eye

        static void Ash(Kit k)
        {
            Color skin = C("8E5C40"), white = C("F4F0E8"), tipc = C("E6CFB0"), shirt = C("1E1E22"), orange = C("F28A1A");
            Tile Base() => T(skin).Shade(0.9f, 1.04f).Vignette(0.14f).Box(0f, -0.42f, 0.5f, 0.09f, shirt);
            Tile face = Base().Line(-0.07f, -0.27f, 0.04f, -0.27f, 0.017f, C("3A2218")).Line(0.04f, -0.27f, 0.09f, -0.245f, 0.017f, C("3A2218")).Socket(0f, 0.02f, 0.28f, C("F6F0E6"), C("FF4A1A"), 0.45f);
            Tile side = Base().Disc(0f, -0.14f, 0.032f, C("FFC83A")).Line(-0.3f, -0.42f, 0.3f, -0.4f, 0.03f, A(orange, 0.9f));
            k.Body(face, side, T(white), Base(), D(skin, 0.6f), m => Look(m, true, 0.3f, 0.32f, C("FFC89A"), 1.6f, 1.16f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.02f, r = 0.28f, rim = C("2A1810"), rimW = 0.03f, white = C("F6F0E6"), iris = C("FF4A1A"), glowIris = 0.45f, irisR = 0.62f, pupil = C("2A0A0A"), pupilR = 0.27f,
                                glintR = 0.15f, lid = true, lidColor = D(skin, 0.72f), lidTilt = -6f, lidCover = 0.28f });

            var cap = new Part();
            cap.Box(V(0f, 0.545f, 0f), V(1.06f, 0.1f, 1.06f), white).Sphere(V(0f, 0.6f, 0f), V(0.54f, 0.26f, 0.54f), white, 0f, 14, 7, tipc);
            k.Add("HairCap", cap, null, default, true);

            k.Strands("Locs", Locs(18, 0.46f, 0.58f, 0.3f, 0.9f, 0.1f, 0.07f, white, tipc, 1.0f, 0.12f, 11), 6, 6,
                      s => { s.gravity = 9f; s.drag = 2.2f; s.rootShape = 0.45f; s.tipShape = 0.03f; s.flutter = 1f; });

            k.Cloth(new CapeSpec { outer = shirt, lining = orange, hem = orange, hemW = 0f, patternId = 7, patternSize = 0.5f, pattern = orange, hemShape = 1, hemDepth = 0.22f,
                                   length = 0.88f, flare = 1.15f });
        }

        /// <summary>A ring of locs growing from the crown and falling over the edges: short above the three faces the eye can be
        /// on (a fringe), long at the corners and down the back.</summary>
        static List<HeroStrands.Strand> Locs(int count, float ring, float y, float shortLen, float longLen, float r0, float r1, Color root, Color tip,
                                             float droop, float sweep, int seed, float bandAt = -1f, Color bandColor = default, float glow = 0f)
        {
            var list = new List<HeroStrands.Strand>();
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float a = (i + 0.5f) * (Mathf.PI * 2f / count);
                float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                bool isBack = sn < -0.55f;
                float corner = Mathf.Abs(Mathf.Sin(2f * a));
                float len = (isBack ? longLen : Mathf.Lerp(shortLen, longLen, corner * corner)) * (0.9f + 0.2f * (float)rng.NextDouble());
                list.Add(Kit.Strand(V(cs * ring, y, sn * ring), V(cs * 0.3f, 0.12f, sn * 0.3f), len, r0, r1, root, tip, droop, sweep, bandAt, bandColor, glow));
            }
            return list;
        }

        // ================================================================== Raijin - a gold box head that hums with lightning

        static void Raijin(Kit k)
        {
            Color gold = C("D98A14"), dgold = C("9A5A10"), dark = C("2A1C10"), glowY = C("FFE95A"), spark = C("FF3A6A"), maroon = C("8E1F40");
            Tile Base(int seed)
            {
                Tile t = T(gold).Shade(0.82f, 1.06f).Blotch(A(dgold, 0.5f), 5f, 0.28f, seed, 0.3f).Speckle(A(dgold, 0.85f), 26, 0.006f, 0.02f, seed).Vignette(0.14f);
                foreach (float x in new[] { -0.42f, 0.42f }) foreach (float y in new[] { -0.42f, 0.42f }) t.Rivet(x, y, 0.024f, dgold);
                return t;
            }
            Tile face = Base(1).Disc(0f, 0f, 0.42f, A(C("FFB020"), 0.4f), 0.3f, 0.13f).Box(0f, 0f, 0.25f, 0.2f, glowY, 0.07f, 0f, 1f).Box(0f, 0f, 0.1f, 0.08f, C("FF9A1A"), 0.03f, 0f, 1f);
            Tile side = Base(2).Disc(0f, -0.012f, 0.32f, A(Black, 0.35f)).Disc(0f, 0f, 0.3f, dark).Ring(0f, 0f, 0.245f, 0.03f, C("5E4A38"))
                               .Ring(0f, 0f, 0.16f, 0.035f, spark, 1f).Disc(0f, 0f, 0.07f, C("5E4A38"));
            Tile top = Base(3).Disc(0f, 0f, 0.24f, dark).Ring(0f, 0f, 0.24f, 0.035f, C("5E4A38")).Disc(0f, 0f, 0.08f, C("5E4A38"));
            Tile back = Base(4).Line(-0.5f, 0.15f, 0.5f, 0.15f, 0.012f, A(dark, 0.5f)).Line(0f, 0.15f, 0f, -0.5f, 0.012f, A(dark, 0.5f));
            k.Body(face, side, top, back, D(dgold, 0.6f), m => Look(m, false, 0.42f, 0.26f, C("FFE08A"), 2f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { r = 0.2f, shape = 1, aspect = 1.25f, rim = dark, rimW = 0.04f, white = glowY, glowWhite = 1f, iris = C("FF9A1A"), glowIris = 1f, irisR = 0.56f,
                                pupil = C("3A1A00"), pupilR = 0.24f, glintR = 0f, lid = true, lidColor = dark, lidTilt = 12f, lidCover = 0.24f });

            // a sheathed blade carried across the shoulders, a hand's width drawn
            var sword = new Part();
            sword.At(V(0f, 0.6f, -0.34f), V(0f, 0f, 7f));
            sword.Cyl(V(-0.78f, 0f, 0f), V(0.4f, 0f, 0f), 0.045f, 0.045f, C("5A1424"), 8).Cyl(V(0.4f, 0f, 0f), V(0.5f, 0f, 0f), 0.03f, 0.03f, C("FFB040"), 6, 1f)
                 .Cyl(V(0.5f, 0f, 0f), V(0.535f, 0f, 0f), 0.085f, 0.085f, gold, 8).Cyl(V(0.535f, 0f, 0f), V(0.9f, 0f, 0f), 0.042f, 0.038f, C("1E1A22"), 8);
            foreach (float x in new[] { 0.6f, 0.7f, 0.8f }) sword.Cyl(V(x, 0f, 0f), V(x + 0.03f, 0f, 0f), 0.048f, 0.048f, spark, 8);
            sword.Cyl(V(-0.8f, 0f, 0f), V(-0.74f, 0f, 0f), 0.052f, 0.052f, gold, 8);
            sword.Origin();
            k.Add("Blade", sword);

            // sparks that jitter at the top corners
            for (int s = -1; s <= 1; s += 2)
            {
                var bolt = new Part();
                bolt.Box(V(0f, 0.1f, 0f), V(0.05f, 0.22f, 0.05f), spark, V(0f, 0f, 24f), 1f).Box(V(0.03f, 0.27f, 0f), V(0.05f, 0.2f, 0.05f), C("FFD0DC"), V(0f, 0f, -28f), 1f)
                    .Box(V(0f, 0.42f, 0f), V(0.04f, 0.16f, 0.04f), spark, V(0f, 0f, 20f), 1f);
                var go = k.Add(s < 0 ? "SparkL" : "SparkR", bolt, null, V(s * 0.5f, 0.52f, 0.3f));
                go.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 28f);
                k.Spring(go, 0.3f, 60f, 2.5f, 0.8f, 40f, 5f, 0.2f, 0f, Quaternion.Euler(0f, 0f, -s * 28f) * Vector3.up);
            }

            k.Cloth(new CapeSpec { outer = maroon, outer2 = C("5E1230"), lining = C("3A0F22"), hem = C("3A0F22"), hemW = 0.09f, collar = C("3A0F22"), collarW = 0.08f,
                                   patternId = 11, patternSize = 0.62f, pattern = glowY, glow = 0.9f, length = 0.9f, flare = 1.28f });
        }

        // ================================================================== Comet - hair like a comet's tail

        static void Comet(Kit k)
        {
            Color navy = C("16204A"), cyan = C("3FE0FF"), gold = C("FFD36A"), ice = C("E8FBFF"), violet = C("8A4BFF");
            Tile Base(int seed)
            {
                Tile t = T(navy).Blotch(A(C("2A2A7A"), 0.85f), 3f, 0.42f, seed).Blotch(A(C("4A2A8A"), 0.6f), 5f, 0.2f, seed + 4);
                var rng = new System.Random(seed);
                float px = (float)rng.NextDouble() * 0.5f - 0.4f, py = (float)rng.NextDouble() * 0.5f - 0.4f;
                for (int i = 0; i < 4; i++)
                {
                    float nx = Mathf.Clamp(px + 0.12f + (float)rng.NextDouble() * 0.2f, -0.42f, 0.42f), ny = Mathf.Clamp(py + ((float)rng.NextDouble() - 0.35f) * 0.4f, -0.42f, 0.42f);
                    t.Line(px, py, nx, ny, 0.008f, A(C("9AD8FF"), 0.55f), 0.4f).Disc(px, py, 0.02f, White, 1f);
                    px = nx; py = ny;
                }
                return t.Disc(px, py, 0.02f, White, 1f).Speckle(A(White, 0.95f), 24, 0.004f, 0.011f, seed, 0.9f).Speckle(A(C("9AD8FF"), 0.9f), 8, 0.01f, 0.016f, seed + 3, 0.8f).Vignette(0.08f);
            }
            Tile face = T(navy).Blotch(A(C("2A2A7A"), 0.85f), 3f, 0.42f, 1).Speckle(A(White, 0.95f), 20, 0.004f, 0.011f, 1, 0.9f)
                               .Disc(0f, 0.02f, 0.43f, A(cyan, 0.3f), 0.32f, 0.13f).Disc(0f, 0.02f, 0.28f, ice, 0.5f).Disc(0f, 0.02f, 0.17f, cyan, 1f).Disc(0f, 0.02f, 0.08f, C("0E1433"));
            k.Body(face, Base(2), Base(3), Base(4), C("0A1030"), m => Look(m, true, 0.6f, 0.1f, C("9AD8FF"), 2.2f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.02f, r = 0.28f, rim = gold, rimW = 0.045f, glowRim = 0.35f, white = ice, glowWhite = 0.5f, iris = cyan, glowIris = 1f, irisR = 0.64f,
                                pupil = C("0E1433"), pupilR = 0.28f, glintR = 0.17f });

            var cap = new Part();
            cap.Box(V(0f, 0.55f, -0.02f), V(1.08f, 0.12f, 1.1f), C("8FE6FF"), default, 0.12f).Sphere(V(0f, 0.6f, -0.05f), V(0.52f, 0.24f, 0.54f), C("A8EEFF"), 0.14f, 14, 7, C("5FB8FF"));
            for (int i = -2; i <= 2; i++) cap.Box(V(i * 0.22f, 0.47f, 0.535f), V(0.2f, 0.1f + 0.04f * Mathf.Abs(i), 0.04f), C("8FE6FF"), V(0f, 0f, i * 4f), 0.12f);
            k.Add("HairCap", cap, null, default, true);

            var tail = new List<HeroStrands.Strand>();
            var rng2 = new System.Random(5);
            for (int zi = 0; zi < 3; zi++)
                for (int xi = -2; xi <= 2; xi++)
                {
                    float x = xi * 0.21f, z = -0.5f + zi * 0.24f;
                    tail.Add(Kit.Strand(V(x, 0.58f, z), V(x * 0.6f, 0.5f - zi * 0.1f, -0.85f), 1.25f + (float)rng2.NextDouble() * 0.55f - Mathf.Abs(xi) * 0.12f, 0.105f, 0.014f,
                                        C("8FE6FF"), C("9A4BFF"), 0.12f, 0.45f, -1f, default, 0.2f));
                }
            k.Strands("Tail", tail, 8, 5, s => { s.gravity = 2.2f; s.drag = 3.2f; s.rootShape = 0.42f; s.tipShape = 0.012f; s.flutter = 1.9f; s.flutterFrequency = 3.6f; s.idleFlutter = 0.45f; });

            k.Cloth(new CapeSpec { outer = navy, outer2 = C("2A1A6A"), lining = cyan, hem = gold, hemW = 0.05f, patternId = 9, patternScale = 2.6f, patternSize = 0.6f, pattern = gold, glow = 0.8f,
                                   hemShape = 2, hemDepth = 0.26f, length = 0.72f, flare = 1.2f });
        }

        // ================================================================== Koi - dragon girl: antlers, a ponytail, two long ribbons

        static void Koi(Kit k)
        {
            Color skin = C("FFDDC2"), orange = C("F8951E"), tip = C("FFC660"), antler = C("7E4C32"), red = C("E8453A"), ribbon = C("F2F5FC");
            Tile Base() => T(skin).Shade(0.94f, 1.03f).Vignette(0.09f).Box(0f, -0.45f, 0.5f, 0.06f, White).Line(-0.5f, -0.44f, 0.5f, -0.425f, 0.008f, A(C("9FB0D8"), 0.7f))
                                  .Line(-0.5f, -0.47f, 0.5f, -0.46f, 0.008f, A(C("9FB0D8"), 0.7f)).Box(0f, 0.415f, 0.5f, 0.042f, White);
            Tile face = Base().Disc(-0.34f, -0.2f, 0.09f, A(C("FF8A8A"), 0.5f), 0f, 0.05f).Disc(0.34f, -0.2f, 0.09f, A(C("FF8A8A"), 0.5f), 0f, 0.05f)
                              .Line(-0.055f, -0.335f, 0f, -0.32f, 0.016f, C("B8503A")).Line(0f, -0.32f, 0.055f, -0.335f, 0.016f, C("B8503A")).Socket(0f, -0.02f, 0.28f, C("FFF8F2"), red, 0.35f);
            Tile side = Base().Disc(-0.3f, -0.26f, 0.07f, A(red, 0.85f)).Disc(-0.2f, -0.33f, 0.06f, A(C("FF7A5A"), 0.85f)).Disc(0.3f, -0.26f, 0.07f, A(red, 0.85f)).Disc(0.2f, -0.33f, 0.06f, A(C("FF7A5A"), 0.85f));
            k.Body(face, side, T(orange), T(orange), D(skin, 0.7f), m => Look(m, false, 0.28f, 0.22f, C("FFE6D0")));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = -0.02f, r = 0.28f, rim = C("5A2A1A"), rimW = 0.026f, white = C("FFF8F2"), iris = red, irisR = 0.62f, glowIris = 0.2f, pupil = C("5A1414"), pupilR = 0.27f,
                                glintR = 0.16f, lid = true, lidColor = D(orange, 0.86f), lidTilt = 8f, lidCover = 0.15f });

            // hair: a cap, a bob down the back, choppy bangs on the three eye faces
            var hair = new Part();
            hair.Box(V(0f, 0.56f, -0.02f), V(1.12f, 0.16f, 1.13f), orange).Sphere(V(0f, 0.62f, -0.03f), V(0.5f, 0.17f, 0.5f), C("FFA838"), 0f, 12, 6, orange)
                .Box(V(0f, 0.13f, -0.57f), V(1.1f, 0.86f, 0.12f), orange).Box(V(0f, -0.32f, -0.575f), V(1.04f, 0.1f, 0.1f), tip);
            float[] bx = { -0.39f, -0.13f, 0.13f, 0.39f }, bh = { 0.17f, 0.1f, 0.12f, 0.18f };
            for (int i = 0; i < 4; i++)
            {
                hair.Box(V(bx[i], 0.5f - bh[i] * 0.5f + 0.02f, 0.54f), V(0.255f, bh[i], 0.05f), i % 2 == 0 ? orange : C("FFA838"));
                hair.Box(V(0.54f, 0.5f - bh[3 - i] * 0.5f + 0.02f, bx[i]), V(0.05f, bh[3 - i], 0.255f), i % 2 == 0 ? C("FFA838") : orange);
                hair.Box(V(-0.54f, 0.5f - bh[i] * 0.5f + 0.02f, bx[i]), V(0.05f, bh[i], 0.255f), i % 2 == 0 ? orange : C("FFA838"));
            }
            k.Add("Hair", hair, null, default, true);

            var strands = new List<HeroStrands.Strand>
            {
                Kit.Strand(V(0f, 0.62f, -0.46f), V(0f, 0.6f, -0.85f), 1.0f, 0.16f, 0.03f, orange, tip, 0.85f, 0.2f, 0.14f, White),
                Kit.Strand(V(-0.5f, 0.3f, -0.46f), V(-0.3f, -1f, -0.25f), 0.55f, 0.085f, 0.02f, orange, tip, 0.1f, 0.2f),
                Kit.Strand(V(0.5f, 0.3f, -0.46f), V(0.3f, -1f, -0.25f), 0.55f, 0.085f, 0.02f, orange, tip, 0.1f, 0.2f),
                Kit.Strand(V(0.06f, 0.64f, 0.12f), V(0.25f, 1f, 0.05f), 0.34f, 0.04f, 0.008f, C("FFA838"), tip, 0.5f, 0.5f),
            };
            k.Strands("Ponytail", strands, 7, 6, s => { s.gravity = 6f; s.drag = 2.5f; s.rootShape = 0.5f; s.tipShape = 0.03f; s.flutter = 1.3f; });

            for (int s = -1; s <= 1; s += 2)
            {
                var an = new Part();
                an.Tube(new[] { V(0f, 0f, 0f), V(s * 0.05f, 0.2f, -0.02f), V(s * 0.16f, 0.38f, -0.04f), V(s * 0.2f, 0.6f, 0.01f) }, 0.055f, 0.02f, antler, 6);
                an.Tube(new[] { V(s * 0.05f, 0.2f, -0.02f), V(s * 0.0f, 0.28f, 0.03f), V(s * -0.07f, 0.38f, 0.08f) }, 0.034f, 0.012f, antler, 5);
                an.Tube(new[] { V(s * 0.16f, 0.38f, -0.04f), V(s * 0.25f, 0.44f, -0.07f), V(s * 0.34f, 0.54f, -0.08f) }, 0.032f, 0.012f, antler, 5);
                var go = k.Add(s < 0 ? "AntlerL" : "AntlerR", an, null, V(s * 0.27f, 0.63f, 0.1f));
                k.Spring(go, 0.5f, 220f, 10f, 0.5f, 9f);
            }

            // the headband's two long tails
            var rib = new CapeSpec { name = "RibbonL", columns = 2, rows = 10, width = 0.12f, length = 1.35f, flare = 0.85f, shoulder = V(-0.13f, 0.42f, -0.66f),
                                     outer = ribbon, outer2 = C("9FB0D8"), lining = C("E0E6F4"), hem = C("7A8EC8"), hemW = 0.06f, hemShape = 2, hemDepth = 0.1f, flutter = 2.2f, drag = 2.7f, gravity = 7f };
            HeroCloth left = k.Cloth(rib);
            rib.name = "RibbonR"; rib.shoulder = V(0.13f, 0.42f, -0.66f); rib.length = 1.2f; rib.shared = left.GetComponent<MeshRenderer>().sharedMaterial;
            HeroCloth right = k.Cloth(rib);
            right.flutterFrequency = 5.2f;
            var knot = new Part();
            knot.Box(V(0f, 0.42f, -0.645f), V(0.34f, 0.09f, 0.05f), White).Box(V(0f, 0.42f, -0.67f), V(0.09f, 0.11f, 0.05f), C("E0E6F4"));
            k.Add("Knot", knot);
        }

        // ================================================================== Volt - purple locs dipped in yellow

        static void Volt(Kit k)
        {
            Color skin = C("A05E3E"), purple = C("5E2F88"), yellow = C("FFE23A"), neck = C("17131C"), pink = C("FF3FA0"), lime = C("B8E02A");
            Tile Base() => T(skin).Shade(0.9f, 1.04f).Vignette(0.14f).Box(0f, -0.41f, 0.5f, 0.1f, neck).Box(-0.3f, -0.41f, 0.05f, 0.1f, lime).Box(0.3f, -0.41f, 0.05f, 0.1f, lime);
            Tile face = Base().Box(0f, -0.255f, 0.11f, 0.034f, C("F4DCBC"), 0.03f, -8f).Disc(-0.03f, -0.25f, 0.008f, C("C8A888")).Disc(0.03f, -0.26f, 0.008f, C("C8A888"))
                              .Poly(C("FFC83A"), 0f, 0f, 0.47f, 0.05f, 0.42f, 0f, 0.37f, -0.05f, 0.42f).Poly(C("E01B3C"), 0.6f, 0f, 0.45f, 0.03f, 0.42f, 0f, 0.39f, -0.03f, 0.42f)
                              .Socket(0f, 0.03f, 0.27f, White, C("E01B3C"), 0.45f);
            Tile side = Base().Box(0f, -0.1f, 0.022f, 0.06f, C("FFC83A"), 0.02f).Box(0.04f, -0.14f, 0.018f, 0.04f, C("FFC83A"), 0.015f);
            k.Body(face, side, T(purple), Base(), D(skin, 0.6f), m => Look(m, true, 0.3f, 0.32f, C("FFC89A"), 1.6f, 1.16f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.03f, r = 0.27f, rim = C("1E0F14"), rimW = 0.03f, iris = C("E01B3C"), glowIris = 0.35f, irisR = 0.62f, pupil = Black, pupilR = 0.28f, glintR = 0.15f,
                                lid = true, lidColor = C("3A1A55"), lidTilt = 13f, lidCover = 0.25f });

            var cap = new Part();
            cap.Box(V(0f, 0.545f, 0f), V(1.06f, 0.1f, 1.06f), purple).Sphere(V(0f, 0.6f, 0f), V(0.54f, 0.26f, 0.54f), purple, 0f, 14, 7, C("3A1A55"));
            k.Add("HairCap", cap, null, default, true);

            k.Strands("Locs", Locs(18, 0.46f, 0.58f, 0.32f, 0.95f, 0.096f, 0.066f, purple, yellow, 1.0f, 0.14f, 21, 0.62f, C("FFC83A")), 6, 6,
                      s => { s.gravity = 9f; s.drag = 2.3f; s.rootShape = 0.42f; s.tipShape = 0.03f; s.flutter = 1.2f; });
            // the wild ones on top that stand up and whip back
            var crown = new List<HeroStrands.Strand>();
            var rng = new System.Random(9);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f;
                crown.Add(Kit.Strand(V(Mathf.Cos(a) * 0.16f, 0.66f, Mathf.Sin(a) * 0.16f - 0.04f), V(Mathf.Cos(a) * 0.5f, 1f, Mathf.Sin(a) * 0.5f - 0.2f), 0.5f + (float)rng.NextDouble() * 0.4f,
                                     0.085f, 0.055f, purple, yellow, 0.35f, 0.3f, 0.55f, C("FFC83A")));
            }
            k.Strands("Crown", crown, 6, 6, s => { s.gravity = 4f; s.drag = 2.8f; s.rootShape = 0.6f; s.tipShape = 0.08f; s.flutter = 2f; });

            k.Cloth(new CapeSpec { outer = pink, outer2 = C("8A2BE2"), lining = neck, hem = neck, hemW = 0.05f, collar = C("C8207A"), collarW = 0.16f, patternId = 11, patternSize = 0.58f,
                                   pattern = yellow, glow = 0.7f, hemShape = 3, hemDepth = 0.26f, length = 0.92f, flare = 1.28f });
        }

        // ================================================================== Ember - a cinder with a head of fire

        static void Ember(Kit k)
        {
            Color rock = C("2C2426"), lava = C("FF7A1A"), hot = C("FFE23A"), deep = C("151012");
            Tile Base(int seed, bool keepCentre)
            {
                Tile t = T(rock).Blotch(A(C("3E3236"), 0.9f), 5f, 0.42f, seed).Blotch(A(deep, 0.7f), 8f, 0.2f, seed + 2).Vignette(0.1f);
                var rng = new System.Random(seed);
                for (int c = 0; c < 5; c++)
                {
                    float a = c * 1.26f + (float)rng.NextDouble();
                    float x = Mathf.Cos(a) * 0.5f, y = Mathf.Sin(a) * 0.5f;
                    for (int i = 0; i < 4; i++)
                    {
                        float k2 = keepCentre ? 0.8f : 0.55f;
                        float nx = x * k2 + ((float)rng.NextDouble() - 0.5f) * 0.14f, ny = y * k2 + ((float)rng.NextDouble() - 0.5f) * 0.14f;
                        if (keepCentre && nx * nx + ny * ny < 0.13f) break;
                        t.Line(x, y, nx, ny, 0.05f, A(C("8A1E0A"), 0.7f), 0.35f, 0.012f).Line(x, y, nx, ny, 0.022f, lava, 1f).Line(x, y, nx, ny, 0.008f, hot, 1f);
                        x = nx; y = ny;
                    }
                }
                return t;
            }
            Tile face = Base(1, true).Disc(0f, 0.02f, 0.42f, A(lava, 0.35f), 0.3f, 0.12f).Disc(0f, 0.02f, 0.27f, C("FFD23A"), 1f).Disc(0f, 0.02f, 0.17f, lava, 1f).Disc(0f, 0.02f, 0.08f, C("3A0A00"));
            k.Body(face, Base(2, false), T(lava), Base(4, false), deep, m => Look(m, true, 0.35f, 0.06f, C("FF9A4A"), 2.4f));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.02f, r = 0.27f, rim = deep, rimW = 0.055f, rimH = 0.06f, white = C("FFD23A"), glowWhite = 1f, iris = lava, glowIris = 1f, irisR = 0.66f,
                                pupil = C("3A0A00"), pupilR = 0.3f, glintR = 0f, lid = true, lidColor = deep, lidTilt = 14f, lidCover = 0.25f });

            var bed = new Part();
            bed.Box(V(0f, 0.53f, 0f), V(1.03f, 0.08f, 1.03f), lava, default, 0.85f);
            k.Add("Coals", bed, null, default, true);

            var fire = new List<HeroStrands.Strand>();
            var rng2 = new System.Random(2);
            for (int zi = 0; zi < 3; zi++)
                for (int xi = 0; xi < 4; xi++)
                {
                    float x = -0.36f + xi * 0.24f, z = 0.3f - zi * 0.3f;
                    float centre = 1f - Mathf.Abs(x) * 1.2f - Mathf.Abs(z) * 0.6f;
                    fire.Add(Kit.Strand(V(x, 0.52f, z), V(x * 0.3f, 1f, -0.12f - zi * 0.1f), 0.42f + centre * 0.5f + (float)rng2.NextDouble() * 0.2f, 0.18f, 0.012f,
                                        hot, C("FF3A1A"), -0.05f, 0.25f, -1f, default, 1f));
                }
            k.Strands("Flames", fire, 6, 5, s => { s.gravity = -5f; s.drag = 2.6f; s.rootShape = 0.38f; s.tipShape = 0.03f; s.flutter = 3.2f; s.flutterFrequency = 6.5f; s.idleFlutter = 0.6f; });

            k.Cloth(new CapeSpec { outer = C("2A1414"), outer2 = C("4A1410"), lining = lava, hem = hot, hemW = 0f, patternId = 8, patternScale = 2f, patternSize = 0.62f, pattern = lava, glow = 1.4f,
                                   hemShape = 1, hemDepth = 0.24f, length = 0.88f, flare = 1.2f });
        }

        // ================================================================== Crown - royalty

        static void Crown(Kit k)
        {
            Color purple = C("5E2CA2"), gold = C("FFC83A"), red = C("CC2240"), dpurple = C("3A1870");
            Tile Base(int seed)
            {
                Tile t = T(purple).Shade(0.84f, 1.06f).Speckle(A(C("7A44C2"), 0.8f), 18, 0.012f, 0.02f, seed).Vignette(0.12f);
                foreach (float e in new[] { -0.44f, 0.44f }) t.Line(-0.44f, e, 0.44f, e, 0.024f, gold).Line(e, -0.44f, e, 0.44f, 0.024f, gold);
                foreach (float x in new[] { -0.44f, 0.44f }) foreach (float y in new[] { -0.44f, 0.44f }) t.Disc(x, y, 0.04f, gold);
                t.Box(0f, -0.42f, 0.5f, 0.085f, White);
                var rng = new System.Random(seed);
                for (int i = 0; i < 6; i++) t.Box(-0.42f + i * 0.168f, -0.42f + ((float)rng.NextDouble() - 0.5f) * 0.05f, 0.012f, 0.028f, Black, 0.01f, 20f);
                return t;
            }
            Tile face = Base(1).Line(-0.06f, -0.285f, 0.03f, -0.29f, 0.016f, dpurple).Line(0.03f, -0.29f, 0.08f, -0.265f, 0.016f, dpurple).Socket(0f, 0.05f, 0.27f, White, C("2A7BFF"), 0.45f);
            Tile side = Base(2).Poly(gold, 0f, 0f, 0.24f, 0.17f, 0.04f, 0f, -0.16f, -0.17f, 0.04f).Poly(red, 0.3f, 0f, 0.15f, 0.09f, 0.04f, 0f, -0.07f, -0.09f, 0.04f);
            k.Body(face, side, T(red), Base(3), dpurple, m => Look(m, true, 0.4f, 0.16f, C("E0C8FF")));
            k.hero.allowTopFace = false;

            k.Eye(new EyeSpec { y = 0.05f, r = 0.27f, rim = gold, rimW = 0.05f, rimH = 0.06f, iris = C("2A7BFF"), glowIris = 0.25f, irisR = 0.62f, pupil = C("0A1440"), pupilR = 0.28f, glintR = 0.17f,
                                lid = true, lidColor = dpurple, lidTilt = -7f, lidCover = 0.2f });

            var cr = new Part();
            cr.Sphere(V(0f, 0.14f, 0f), V(0.37f, 0.22f, 0.37f), red, 0f, 12, 7, C("8A1228"));
            cr.Box(V(0f, 0.09f, 0.4f), V(0.87f, 0.18f, 0.07f), gold).Box(V(0f, 0.09f, -0.4f), V(0.87f, 0.18f, 0.07f), gold)
              .Box(V(0.4f, 0.09f, 0f), V(0.07f, 0.18f, 0.87f), gold).Box(V(-0.4f, 0.09f, 0f), V(0.07f, 0.18f, 0.87f), gold);
            Color[] gems = { C("FF3A5A"), C("3AA8FF"), C("4AFF8A"), C("FF7AE0") };
            int g = 0;
            for (int ix = -1; ix <= 1; ix++)
                for (int iz = -1; iz <= 1; iz++)
                {
                    if (ix == 0 && iz == 0) continue;
                    bool corner = ix != 0 && iz != 0;
                    Vector3 p = V(ix * 0.4f, 0.18f, iz * 0.4f);
                    float h = corner ? 0.32f : 0.24f;
                    cr.Cyl(p, p + V(0f, h, 0f), 0.11f, 0.004f, gold, 4).Sphere(p + V(0f, h + 0.02f, 0f), 0.05f, corner ? gold : gems[g % 4], corner ? 0f : 0.7f, 8, 6);
                    if (!corner) cr.Sphere(V(ix * 0.44f, 0.09f, iz * 0.44f), 0.06f, gems[(g + 1) % 4], 0.7f, 8, 6);
                    g++;
                }
            var crGo = k.Add("Crown", cr, null, V(0f, 0.5f, 0f));
            k.Spring(crGo, 0.36f, 160f, 9f, 0.7f, 9f);

            k.Cloth(new CapeSpec { outer = red, outer2 = C("A01432"), lining = purple, hem = White, hemW = 0.16f, collar = White, collarW = 0.12f, patternId = 6, patternScale = 3.2f,
                                   patternSize = 0.3f, pattern = gold, glow = 0.3f, length = 0.98f, flare = 1.32f, width = 0.8f });
        }

        // ================================================================== Baron - one colossal eye, a monocle, a moustache with a life of its own

        static void Baron(Kit k)
        {
            Color blue = C("3FA9F5"), dblue = C("1F6FC0"), stache = C("24140C"), gold = C("FFC83A"), hat = C("1C1A22"), red = C("E0243F"), vest = C("22202A");
            Tile Base() => T(blue).Shade(0.88f, 1.06f).Vignette(0.12f).Box(0f, -0.43f, 0.5f, 0.075f, White).Poly(vest, 0f, -0.5f, -0.5f, -0.5f, -0.36f, -0.2f, -0.5f)
                                  .Poly(vest, 0f, 0.5f, -0.5f, 0.5f, -0.36f, 0.2f, -0.5f);
            Tile face = Base().Disc(-0.4f, -0.2f, 0.07f, A(C("FF7A9A"), 0.6f), 0f, 0.04f).Disc(0.4f, -0.2f, 0.07f, A(C("FF7A9A"), 0.6f), 0f, 0.04f)
                              .Ellipse(0f, -0.36f, 0.3f, 0.07f, A(Black, 0.25f), 0f, 0f, 0.03f).Socket(0f, 0.07f, 0.36f, White, C("2ECC71"), 0.45f);
            Tile side = Base().Disc(0f, 0.02f, 0.2f, A(dblue, 0.9f)).Ring(0f, 0.02f, 0.2f, 0.03f, gold).Poly(gold, 0f, 0f, 0.14f, 0.1f, 0.02f, 0f, -0.1f, -0.1f, 0.02f);
            Tile back = Base().Line(0f, 0.5f, 0f, -0.36f, 0.014f, A(dblue, 0.8f));
            k.Body(face, side, T(hat), back, D(dblue, 0.6f), m => Look(m, false, 0.4f, 0.24f, C("C8E8FF")));
            k.hero.allowTopFace = false;

            // the biggest eye in the game, in a gold monocle
            k.Eye(new EyeSpec { y = 0.07f, r = 0.36f, rim = gold, rimW = 0.055f, rimH = 0.07f, glowRim = 0.25f, white = C("FFFDF6"), iris = C("2ECC71"), glowIris = 0.25f, irisR = 0.56f,
                                pupil = C("0E1A14"), pupilR = 0.27f, glintR = 0.15f });
            k.hero.blinkEvery = new Vector2(2f, 4.5f);

            // the moustache: two curled halves that bounce, flutter and twitch (they follow the face)
            for (int s = -1; s <= 1; s += 2)
            {
                var half = new Part();
                half.Tube(new[] { V(0f, 0f, 0f), V(s * 0.17f, -0.07f, 0f), V(s * 0.36f, -0.06f, 0f), V(s * 0.53f, 0.05f, 0f), V(s * 0.6f, 0.22f, 0f), V(s * 0.52f, 0.33f, 0f) },
                          0.125f, 0.03f, stache, 8);
                half.Sphere(V(s * 0.03f, 0f, 0f), V(0.13f, 0.125f, 0.11f), stache);
                var go = k.Add(s < 0 ? "StacheL" : "StacheR", half, k.faceRig, V(s * 0.01f, -0.3f, -0.66f));
                var sp = k.Spring(go, 0.5f, 95f, 5f, 1.3f, 24f, 1.6f, 0.1f, 0f, V(s, 0.25f, 0f).normalized);
                sp.twitchEvery = new Vector2(2.5f, 6f); sp.twitchAngle = 13f;
            }

            // a top hat tall enough to lean
            var top = new Part();
            top.Cyl(V(0f, 0f, 0f), V(0f, 0.05f, 0f), 0.64f, 0.64f, hat, 20).Cyl(V(0f, 0.05f, 0f), V(0f, 0.62f, 0f), 0.4f, 0.44f, hat, 20)
               .Cyl(V(0f, 0.05f, 0f), V(0f, 0.17f, 0f), 0.412f, 0.418f, red, 20, 0f, false, false).Box(V(0f, 0.11f, 0.42f), V(0.12f, 0.1f, 0.03f), gold);
            var hatGo = k.Add("TopHat", top, null, V(0f, 0.5f, -0.02f));
            k.Spring(hatGo, 0.55f, 100f, 6f, 1.5f, 16f, 0.3f);

            k.Cloth(new CapeSpec { outer = hat, outer2 = C("2E2A3A"), lining = red, hem = red, hemW = 0.05f, collar = White, collarW = 0.1f, patternId = 2, patternScale = 1f, patternSize = 0.05f,
                                   pattern = A(gold, 0.9f), hemShape = 2, hemDepth = 0.34f, length = 0.95f, flare = 1.2f });
        }

        // ================================================================== Scrappy - the last robot on the rail (the only one with two eyes)

        static void Scrappy(Kit k)
        {
            Color body = C("EBA51C"), panel = C("D38214"), steel = C("5A5650"), dsteel = C("33302C"), rust = C("8E4A1C"), pod = C("BDAE8C"), lens = C("7FD8FF");
            Tile Base(int seed) => T(body).Shade(0.9f, 1.05f).Blotch(A(D(body, 1.12f), 0.5f), 4f, 0.3f, seed + 2).Blotch(A(rust, 0.92f), 6f, 0.28f, seed, 0.45f)
                                          .Blotch(A(D(rust, 0.7f), 0.8f), 12f, 0.14f, seed + 8, 0.3f).Vignette(0.13f);
            // the front: a compactor hatch, a hazard bar, a charge meter
            Tile face = Base(1).Box(0f, 0.0f, 0.37f, 0.3f, A(Black, 0.3f), 0.05f).Box(0f, 0.012f, 0.36f, 0.29f, panel, 0.045f).Line(-0.36f, 0.012f, 0.36f, 0.012f, 0.014f, A(Black, 0.45f))
                               .Blotch(A(rust, 0.85f), 7f, 0.16f, 21, 0.2f).Box(0f, -0.41f, 0.44f, 0.06f, dsteel, 0.01f);
            for (int i = -4; i <= 4; i++) face.Poly(C("FFD21E"), 0f, i * 0.1f - 0.045f, -0.465f, i * 0.1f + 0.005f, -0.465f, i * 0.1f + 0.045f, -0.355f, i * 0.1f - 0.005f, -0.355f);
            face.Box(0.27f, 0.4f, 0.15f, 0.065f, dsteel, 0.02f);
            for (int i = 0; i < 4; i++) face.Box(0.17f + i * 0.055f, 0.4f, 0.018f, 0.04f, C("FFE23A"), 0f, 0f, i < 3 ? 0.7f : 0f);
            face.Disc(0.4f, 0.4f, 0.02f, C("FF5A3A"), 0.8f).Box(-0.3f, 0.4f, 0.04f, 0.04f, C("F2E6C8")).Box(-0.2f, 0.4f, 0.03f, 0.04f, C("F2E6C8")).Box(-0.11f, 0.4f, 0.04f, 0.04f, C("F2E6C8"));
            foreach (float x in new[] { -0.3f, 0.3f }) foreach (float y in new[] { -0.22f, 0.24f }) face.Rivet(x, y, 0.022f, steel);
            Tile side = Base(2).Box(0f, -0.25f, 0.5f, 0.25f, dsteel);
            foreach (float x in new[] { -0.3f, 0f, 0.3f }) side.Disc(x, -0.25f, 0.13f, steel).Disc(x, -0.25f, 0.05f, dsteel);
            side.Line(-0.4f, 0.26f, 0.4f, 0.26f, 0.012f, A(Black, 0.45f)).Rivet(-0.38f, 0.38f, 0.024f, steel).Rivet(0.38f, 0.38f, 0.024f, steel);
            Tile back = Base(3);
            for (int i = 0; i < 5; i++) back.Box(0f, 0.28f - i * 0.09f, 0.3f, 0.026f, dsteel, 0.026f);
            back.Box(0f, -0.36f, 0.4f, 0.07f, D(body, 0.8f), 0.02f);
            Tile top = Base(4).Box(0f, 0f, 0.38f, 0.38f, A(Black, 0.4f), 0.04f).Box(0f, 0f, 0.365f, 0.365f, D(body, 1.04f), 0.035f).Disc(0f, -0.12f, 0.12f, dsteel);
            k.Body(face, side, top, back, D(dsteel, 0.8f), m => Look(m, false, 0.45f, 0.24f, C("FFDC78"), 1.8f));
            k.hero.allowTopFace = false;
            k.hero.landingSquash = 0.07f;

            // treads and two stubby arms
            var treads = new Part();
            for (int s = -1; s <= 1; s += 2)
            {
                treads.Box(V(s * 0.575f, -0.25f, 0f), V(0.17f, 0.5f, 1.08f), dsteel);
                foreach (float z in new[] { -0.35f, 0f, 0.35f })
                    treads.Cyl(V(s * 0.65f, -0.25f, z), V(s * 0.7f, -0.25f, z), 0.17f, 0.15f, steel, 10).Cyl(V(s * 0.7f, -0.25f, z), V(s * 0.72f, -0.25f, z), 0.06f, 0.05f, C("8A847A"), 8);
                for (int i = -4; i <= 4; i++) treads.Box(V(s * 0.575f, 0.01f, i * 0.12f), V(0.2f, 0.035f, 0.05f), C("211F1C"));
                treads.Box(V(s * 0.4f, -0.08f, 0.58f), V(0.11f, 0.11f, 0.18f), steel).Box(V(s * 0.4f, -0.08f, 0.69f), V(0.16f, 0.15f, 0.05f), C("7A746C"));
            }
            k.Add("Treads", treads);

            // neck and the binocular head (it turns to look where the path goes)
            var neck = new Part();
            neck.Tube(new[] { V(0f, 0.5f, -0.12f), V(0f, 0.62f, -0.1f), V(0f, 0.74f, -0.03f) }, 0.065f, 0.055f, steel, 7).Cyl(V(0f, 0.5f, -0.12f), V(0f, 0.53f, -0.12f), 0.13f, 0.1f, dsteel, 10);
            k.Add("Neck", neck);
            Transform head = k.Turret(V(0f, 0.86f, 0f));
            var shell = new Part();
            shell.Box(V(0f, 0f, -0.04f), V(0.16f, 0.14f, 0.26f), steel);
            for (int s = -1; s <= 1; s += 2)
            {
                shell.At(V(s * 0.205f, 0f, 0f), V(0f, 0f, -s * 11f));
                shell.Box(V(0f, 0f, 0f), V(0.37f, 0.3f, 0.42f), pod).Box(V(0f, 0.16f, 0f), V(0.39f, 0.035f, 0.44f), D(pod, 0.72f)).Box(V(0f, -0.155f, 0f), V(0.33f, 0.02f, 0.38f), D(pod, 0.6f))
                     .Ring(V(0f, -0.005f, 0.21f), Vector3.forward, 0.16f, 0.115f, 0.05f, dsteel, 18).Blotch3(rust, s);
            }
            shell.Origin();
            k.Add("HeadShell", shell, head);

            // the two lenses: glass that blinks, glows that look around
            var glass = new Part();
            var glow = new Part();
            for (int s = -1; s <= 1; s += 2)
            {
                glass.Disc(V(s * 0.205f, -0.005f, 0f), Vector3.back, 0.118f, 0.03f, C("161A22"), 18).Ring(V(s * 0.205f, -0.005f, -0.028f), Vector3.back, 0.095f, 0.078f, 0.008f, C("3A5A7A"), 16);
                glow.Disc(V(s * 0.205f, -0.005f, -0.03f), Vector3.back, 0.062f, 0.012f, lens, 14, 1f).Disc(V(s * 0.205f, -0.005f, -0.042f), Vector3.back, 0.028f, 0.008f, White, 10, 1f);
            }
            GameObject open = k.Add("Lenses", glass, k.faceRig, V(0f, 0f, -0.21f));
            GameObject pupils = k.Add("Glows", glow, open.transform);
            k.hero.eyeOpen = open.transform;
            k.hero.pupil = pupils.transform;
            k.hero.maxPupilOffset = 0.045f;
            k.hero.idleWander = 0.008f;

            k.Cloth(new CapeSpec { outer = C("F2E6C8"), lining = C("A8502A"), hem = C("C8463A"), hemW = 0f, collar = C("C8463A"), collarW = 0.08f, patternId = 5, patternScale = 4f, pattern = C("C8463A"),
                                   hemShape = 1, hemDepth = 0.28f, length = 0.86f, flare = 1.12f });
        }
    }

    static class PartExtras
    {
        /// <summary>A couple of rust plates on a head pod (so the two pods do not match).</summary>
        public static Part Blotch3(this Part p, Color rust, int s)
        {
            p.Box(new Vector3(s * 0.1f, 0.06f, -0.212f), new Vector3(0.1f, 0.08f, 0.004f), rust);
            p.Box(new Vector3(-s * 0.186f, -0.05f, 0.05f), new Vector3(0.004f, 0.09f, 0.14f), rust);
            return p;
        }
    }
}
#endif
