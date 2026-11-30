#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds level 17 of MainScene prop camera 3.12 - "Tsukiyo", the moonlit hometown (design 9 of the Neon levels,
/// re-runnable):  Tools > Neon Levels > Build Tsukiyo (17)
///   Textures  from the two references in Textures/Source (the user's images):
///               TyRefScene.jpg   -> TyScene.png (the painting above its water, its moon lifted out by push-pull fill,
///                                   alpha = the sky above the traced skyline) + TyMoon.png (the moon's disc)
///               TyRefVillage.jpg -> TyBoy / TyGirls / TySpirit / TyGhost .png (traced cut-outs, snapped to the ink
///                                   outlines, colours bled into the clear border)
///             + TyKanji.png (4 x 4 brush kanji atlas for the legs / obstacles)
///   Look      through NeonLevelsBuilder.BuildLook (design index 8) - leg / player / obstacle / sky materials, post
///   Profile   CP17_Tsukiyo appended to CheckpointSet_3_12 (menu band, unlock, start-from-checkpoint), difficulty 17 -> 10
///   Wiring    NeonLevelsController.looks[8] + guide colour, depth cue, corner props (none), the TsukiyoController
/// Levels 11-16 are not touched. The debug "Start Level" dropdown (PlayerController) has Level17_Tsukiyo.
/// </summary>
public static class TsukiyoBuilder
{
    public const string Root = "Assets/TsukiyoCheckpoint";
    const int Design = 8;           // NeonLevelsBuilder.Defs index (shader id 9)
    // The level number comes from NeonLevelsBuilder.Lineup (Tsukiyo replaced Neon Shore as level 12 on 2026-11-28); the
    // profile asset keeps its first file name.
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP17_Tsukiyo.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : 12;
    const string Difficulty312 = "Assets/Difficulty/Scene3_12_CheckpointDifficulty.asset";
    const string Src = Root + "/Textures/Source/";
    const string Tex = Root + "/Textures/";

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    [MenuItem("Tools/Neon Levels/Build Tsukiyo (17)")]
    public static void Build()
    {
        BuildTextures();
        BuildAssetsAndWire();
    }

    // ================================================================== textures

    // The painting: the reference above its water, inside its white border.
    const int CropX = 32, CropW = 672, CropH = 980;
    static readonly Vector2 MoonCentre = new Vector2(306f, 86f);   // reference px (y down)
    const float MoonRadius = 78f, MoonClear = 114f;

    // The skyline of the peaks (reference px, y down), left to right: the moon only shows above it.
    static readonly Vector2[] Skyline =
    {
        new Vector2(32, 265), new Vector2(57, 271), new Vector2(79, 234), new Vector2(95, 190), new Vector2(114, 168), new Vector2(132, 157),
        new Vector2(148, 168), new Vector2(157, 215), new Vector2(167, 249), new Vector2(179, 296), new Vector2(189, 334), new Vector2(207, 340),
        new Vector2(226, 384), new Vector2(236, 427), new Vector2(251, 471), new Vector2(264, 490), new Vector2(276, 459), new Vector2(289, 459),
        new Vector2(301, 490), new Vector2(320, 465), new Vector2(339, 415), new Vector2(357, 396), new Vector2(376, 396), new Vector2(404, 340),
        new Vector2(429, 309), new Vector2(447, 252), new Vector2(463, 190), new Vector2(479, 152), new Vector2(494, 137), new Vector2(510, 140),
        new Vector2(525, 165), new Vector2(541, 221), new Vector2(554, 240), new Vector2(575, 277), new Vector2(591, 302), new Vector2(604, 315),
        new Vector2(622, 334), new Vector2(635, 302), new Vector2(654, 277), new Vector2(672, 315), new Vector2(685, 352), new Vector2(704, 340),
    };

    // Villager outlines, traced on zoomed crops of the village reference: (crop origin px, crop scale, points in crop px).
    class Trace { public string name; public Vector2 origin; public float scale; public Vector2[] pts; public Vector2 shoulder, tip; public bool arm; }

    static readonly Trace[] Traces =
    {
        new Trace { name = "TyBoy", origin = new Vector2(640, 1590), scale = 4f, arm = true, shoulder = new Vector2(300, 255), tip = new Vector2(178, 52), pts = new[] {
            new Vector2(175, 48), new Vector2(205, 75), new Vector2(228, 105), new Vector2(238, 140), new Vector2(272, 178), new Vector2(300, 200),
            new Vector2(318, 185), new Vector2(318, 140), new Vector2(335, 100), new Vector2(380, 72), new Vector2(430, 62), new Vector2(475, 80),
            new Vector2(515, 115), new Vector2(520, 175), new Vector2(500, 225), new Vector2(500, 270), new Vector2(530, 340), new Vector2(558, 430),
            new Vector2(560, 500), new Vector2(598, 575), new Vector2(592, 598), new Vector2(565, 590), new Vector2(558, 640), new Vector2(550, 700),
            new Vector2(510, 705), new Vector2(510, 790), new Vector2(500, 860), new Vector2(530, 930), new Vector2(528, 955), new Vector2(415, 955),
            new Vector2(415, 870), new Vector2(400, 780), new Vector2(385, 760), new Vector2(345, 760), new Vector2(325, 800), new Vector2(305, 870),
            new Vector2(306, 958), new Vector2(238, 958), new Vector2(242, 900), new Vector2(250, 840), new Vector2(255, 780), new Vector2(260, 705), new Vector2(200, 690),
            new Vector2(130, 660), new Vector2(112, 712), new Vector2(85, 700), new Vector2(70, 640), new Vector2(95, 560), new Vector2(150, 470),
            new Vector2(215, 390), new Vector2(245, 335), new Vector2(232, 260), new Vector2(225, 225), new Vector2(190, 165), new Vector2(158, 135),
            new Vector2(155, 105), new Vector2(165, 60) } },
        new Trace { name = "TyGirls", origin = new Vector2(775, 1630), scale = 3.5f, pts = new[] {
            new Vector2(150, 62), new Vector2(200, 50), new Vector2(245, 70), new Vector2(275, 105), new Vector2(270, 150), new Vector2(300, 230),
            new Vector2(345, 290), new Vector2(352, 350), new Vector2(365, 400), new Vector2(378, 430), new Vector2(372, 480), new Vector2(335, 470),
            new Vector2(330, 520), new Vector2(335, 560), new Vector2(300, 600), new Vector2(290, 650), new Vector2(300, 720), new Vector2(290, 800),
            new Vector2(255, 835), new Vector2(250, 900), new Vector2(255, 935), new Vector2(200, 940), new Vector2(190, 880), new Vector2(175, 880),
            new Vector2(165, 935), new Vector2(125, 935), new Vector2(130, 880), new Vector2(120, 840), new Vector2(80, 820), new Vector2(40, 760),
            new Vector2(40, 690), new Vector2(60, 620), new Vector2(55, 580), new Vector2(15, 560), new Vector2(20, 520), new Vector2(45, 480),
            new Vector2(50, 440), new Vector2(55, 400), new Vector2(80, 330), new Vector2(100, 260), new Vector2(110, 220), new Vector2(105, 150),
            new Vector2(120, 90) } },
        new Trace { name = "TySpirit", origin = new Vector2(430, 1795), scale = 3.5f, pts = new[] {
            new Vector2(105, 50), new Vector2(140, 70), new Vector2(200, 60), new Vector2(255, 72), new Vector2(280, 52), new Vector2(300, 85),
            new Vector2(305, 110), new Vector2(335, 170), new Vector2(350, 250), new Vector2(330, 320), new Vector2(300, 360), new Vector2(90, 362),
            new Vector2(60, 320), new Vector2(50, 240), new Vector2(60, 170), new Vector2(85, 120), new Vector2(95, 75) } },
        new Trace { name = "TyGhost", origin = new Vector2(1215, 1835), scale = 3.5f, pts = new[] {
            new Vector2(240, 12), new Vector2(262, 25), new Vector2(260, 55), new Vector2(240, 80), new Vector2(270, 120), new Vector2(290, 175),
            new Vector2(300, 205), new Vector2(325, 215), new Vector2(345, 255), new Vector2(340, 275), new Vector2(300, 270), new Vector2(275, 255),
            new Vector2(250, 295), new Vector2(220, 305), new Vector2(175, 300), new Vector2(160, 280), new Vector2(125, 290), new Vector2(110, 270),
            new Vector2(120, 245), new Vector2(90, 215), new Vector2(70, 170), new Vector2(80, 115), new Vector2(115, 80), new Vector2(165, 65),
            new Vector2(215, 72), new Vector2(235, 50), new Vector2(225, 25) } },
    };

    /// <summary>Per cut-out after a build: texture size and the arm (uv) - read by the material step.</summary>
    static readonly Dictionary<string, Vector4> CutArms = new Dictionary<string, Vector4>();
    static readonly Dictionary<string, Vector2Int> CutSizes = new Dictionary<string, Vector2Int>();

    [MenuItem("Tools/Neon Levels/Tsukiyo - textures only")]
    public static void BuildTextures()
    {
        Texture2D scene = LoadRaw(Src + "TyRefScene.jpg");
        Texture2D village = LoadRaw(Src + "TyRefVillage.jpg");
        if (scene == null || village == null) { Debug.LogError("[Tsukiyo] references missing in " + Src); return; }
        WritePainting(scene);
        WriteMoon(scene);
        foreach (Trace tr in Traces) WriteCutout(village, tr);
        Object.DestroyImmediate(scene);
        Object.DestroyImmediate(village);
        AssetDatabase.Refresh();
        Import(Tex + "TyScene.png", 1024, true, false);
        Import(Tex + "TySky.png", 512, true, false);
        Import(Tex + "TyMoon.png", 256, false, true);
        foreach (Trace tr in Traces) Import(Tex + tr.name + ".png", 512, true, true);
        ImportKanji(Tex + "TyKanji.png");
        Debug.Log("[Tsukiyo] textures written.");
    }

    static Texture2D LoadRaw(string path)
    {
        if (!File.Exists(path)) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        t.LoadImage(File.ReadAllBytes(path));
        return t;
    }

    // pixel at reference px (x, y down)
    static Color At(Color[] px, int w, int h, int x, int y)
    {
        x = Mathf.Clamp(x, 0, w - 1); y = Mathf.Clamp(y, 0, h - 1);
        return px[(h - 1 - y) * w + x];
    }

    static float SkylineY(float x)
    {
        if (x <= Skyline[0].x) return Skyline[0].y;
        for (int i = 1; i < Skyline.Length; i++)
            if (x <= Skyline[i].x)
            {
                Vector2 a = Skyline[i - 1], b = Skyline[i];
                return Mathf.Lerp(a.y, b.y, (x - a.x) / Mathf.Max(b.x - a.x, 1e-3f));
            }
        return Skyline[Skyline.Length - 1].y;
    }

    static void WritePainting(Texture2D src)
    {
        Color[] s = src.GetPixels();
        int SW = src.width, SH = src.height;
        int W = CropW, Hh = CropH;
        var col = new Color[W * Hh];
        var wgt = new float[W * Hh];
        Vector2 mc = MoonCentre - new Vector2(CropX, 0f);
        for (int y = 0; y < Hh; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = At(s, SW, SH, x + CropX, y);
                int i = y * W + x;
                col[i] = c;
                wgt[i] = Vector2.Distance(new Vector2(x, y), mc) > MoonClear ? 1f : 0f;
            }
        Color[] fill = PushPull(col, wgt, W, Hh);
        var outPx = new Color[W * Hh];
        var rng = new System.Random(3);
        for (int y = 0; y < Hh; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                float d = Vector2.Distance(new Vector2(x, y), mc);
                float m = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MoonClear - 12f, MoonClear, d));
                Color f = fill[i];
                float n = ((float)rng.NextDouble() - 0.5f) * 0.025f;
                f = new Color(f.r + n, f.g + n, f.b + n, 1f);
                Color c = Color.Lerp(f, col[i], m);
                float sky = Mathf.Clamp01((SkylineY(x + CropX) - y + 2f) / 4f);
                c.a = sky;
                outPx[(Hh - 1 - y) * W + x] = c;
            }
        var tex = new Texture2D(W, Hh, TextureFormat.RGBA32, false, false);
        tex.SetPixels(outPx);
        tex.Apply();
        File.WriteAllBytes(Tex + "TyScene.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        // the sky layer: only the sky (above the skyline), the land filled from it - the parallax layer behind the peaks
        var skyC = new Color[W * Hh];
        var skyW = new float[W * Hh];
        for (int y = 0; y < Hh; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = outPx[(Hh - 1 - y) * W + x];
                skyC[y * W + x] = new Color(c.r, c.g, c.b, 1f);
                skyW[y * W + x] = c.a > 0.97f && y < SkylineY(x + CropX) - 6f ? 1f : 0f;
            }
        Color[] skyFill = PushPull(skyC, skyW, W, Hh);
        var skyPx = new Color[W * Hh];
        for (int y = 0; y < Hh; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = skyFill[y * W + x];
                c.a = 1f;
                skyPx[(Hh - 1 - y) * W + x] = c;
            }
        var stex = new Texture2D(W, Hh, TextureFormat.RGBA32, false, false);
        stex.SetPixels(skyPx);
        stex.Apply();
        File.WriteAllBytes(Tex + "TySky.png", stex.EncodeToPNG());
        Object.DestroyImmediate(stex);
    }

    // Push-pull hole filling: average down the pyramid with weights, then fill the holes back up from the coarser level.
    static Color[] PushPull(Color[] col, float[] wgt, int w, int h)
    {
        var cs = new List<Color[]> { (Color[])col.Clone() };
        var ws = new List<float[]> { (float[])wgt.Clone() };
        var sizes = new List<Vector2Int> { new Vector2Int(w, h) };
        while (sizes[sizes.Count - 1].x > 1 || sizes[sizes.Count - 1].y > 1)
        {
            Vector2Int s = sizes[sizes.Count - 1];
            int nw = Mathf.Max(1, (s.x + 1) / 2), nh = Mathf.Max(1, (s.y + 1) / 2);
            var c0 = cs[cs.Count - 1]; var w0 = ws[ws.Count - 1];
            var c1 = new Color[nw * nh]; var w1 = new float[nw * nh];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                {
                    Color acc = Color.clear; float aw = 0f;
                    for (int dy = 0; dy < 2; dy++)
                        for (int dx = 0; dx < 2; dx++)
                        {
                            int sx = Mathf.Min(x * 2 + dx, s.x - 1), sy = Mathf.Min(y * 2 + dy, s.y - 1);
                            float ww = w0[sy * s.x + sx];
                            acc += c0[sy * s.x + sx] * ww; aw += ww;
                        }
                    c1[y * nw + x] = aw > 0f ? acc / aw : Color.clear;
                    w1[y * nw + x] = Mathf.Min(1f, aw);
                }
            cs.Add(c1); ws.Add(w1); sizes.Add(new Vector2Int(nw, nh));
        }
        for (int l = cs.Count - 2; l >= 0; l--)
        {
            Vector2Int s = sizes[l], sc = sizes[l + 1];
            var c = cs[l]; var ww = ws[l]; var cc = cs[l + 1];
            for (int y = 0; y < s.y; y++)
                for (int x = 0; x < s.x; x++)
                {
                    int i = y * s.x + x;
                    if (ww[i] >= 1f) continue;
                    float fx = Mathf.Clamp((x + 0.5f) * 0.5f - 0.5f, 0f, sc.x - 1), fy = Mathf.Clamp((y + 0.5f) * 0.5f - 0.5f, 0f, sc.y - 1);
                    int x0 = (int)fx, y0 = (int)fy, x1 = Mathf.Min(x0 + 1, sc.x - 1), y1 = Mathf.Min(y0 + 1, sc.y - 1);
                    float tx = fx - x0, ty = fy - y0;
                    Color up = Color.Lerp(Color.Lerp(cc[y0 * sc.x + x0], cc[y0 * sc.x + x1], tx), Color.Lerp(cc[y1 * sc.x + x0], cc[y1 * sc.x + x1], tx), ty);
                    c[i] = c[i] * ww[i] + up * (1f - ww[i]);
                    ww[i] = 1f;
                }
        }
        return cs[0];
    }

    static void WriteMoon(Texture2D src)
    {
        Color[] s = src.GetPixels();
        const int N = 200;
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float rx = x - N * 0.5f + 0.5f, ry = y - N * 0.5f + 0.5f;
                Color c = At(s, src.width, src.height, Mathf.RoundToInt(MoonCentre.x + rx), Mathf.RoundToInt(MoonCentre.y + ry));
                float r = Mathf.Sqrt(rx * rx + ry * ry);
                c.a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MoonRadius - 2.5f, MoonRadius + 0.5f, r));
                px[(N - 1 - y) * N + x] = c;
            }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(Tex + "TyMoon.png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static bool Inside(Vector2[] poly, float x, float y)
    {
        bool c = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[i], b = poly[j];
            if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) c = !c;
        }
        return c;
    }

    // A traced villager: polygon (4x supersampled coverage), then the clear background inside it peeled away from the
    // outline inward (flood through anything that is not ink, at most `band` px deep), edges softened, colours bled out.
    static void WriteCutout(Texture2D src, Trace tr)
    {
        Color[] s = src.GetPixels();
        int SW = src.width, SH = src.height;
        var poly = new Vector2[tr.pts.Length];
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < poly.Length; i++)
        {
            poly[i] = tr.origin + tr.pts[i] / tr.scale;
            minX = Mathf.Min(minX, poly[i].x); maxX = Mathf.Max(maxX, poly[i].x);
            minY = Mathf.Min(minY, poly[i].y); maxY = Mathf.Max(maxY, poly[i].y);
        }
        const int pad = 4;
        int x0 = Mathf.FloorToInt(minX) - pad, y0 = Mathf.FloorToInt(minY) - pad;
        int w = Mathf.CeilToInt(maxX) + pad - x0, h = Mathf.CeilToInt(maxY) + pad - y0;
        var cov = new float[w * h];
        var rgb = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                        if (Inside(poly, x0 + x + (sx + 0.5f) / 4f, y0 + y + (sy + 0.5f) / 4f)) inside++;
                cov[y * w + x] = inside / 16f;
                rgb[y * w + x] = At(s, SW, SH, x0 + x, y0 + y);
            }
        // peel: background that leaked inside the trace, reached from the outside through non-ink pixels
        const int band = 5;
        const float inkLum = 0.2f;
        var depth = new int[w * h];
        for (int i = 0; i < depth.Length; i++) depth[i] = -1;
        var q = new Queue<int>();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (cov[y * w + x] < 0.5f) { depth[y * w + x] = 0; q.Enqueue(y * w + x); }
        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        while (q.Count > 0)
        {
            int i = q.Dequeue();
            int x = i % w, y = i / w;
            if (depth[i] >= band) continue;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + ox[k], ny = y + oy[k];
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                int j = ny * w + nx;
                if (depth[j] >= 0) continue;
                Color c = rgb[j];
                float lum = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                if (lum < inkLum) continue;
                depth[j] = depth[i] + 1;
                q.Enqueue(j);
            }
        }
        var a = new float[w * h];
        for (int i = 0; i < a.Length; i++) a[i] = depth[i] > 0 ? 0f : cov[i];
        // soften the edge a touch (3x3, keeping solid interiors solid)
        var soft = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float acc = 0f; int n = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = Mathf.Clamp(x + dx, 0, w - 1), ny = Mathf.Clamp(y + dy, 0, h - 1);
                        acc += a[ny * w + nx]; n++;
                    }
                soft[y * w + x] = Mathf.Min(a[y * w + x] > 0.5f ? 1f : a[y * w + x], acc / n * 1.25f);
            }
        // bleed colours into the clear pixels (no dark fringe when filtered)
        var outC = new Color[w * h];
        for (int i = 0; i < outC.Length; i++) outC[i] = rgb[i];
        var known = new bool[w * h];
        for (int i = 0; i < known.Length; i++) known[i] = soft[i] > 0.3f;
        for (int pass = 0; pass < 6; pass++)
        {
            var next = (bool[])known.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (known[i]) continue;
                    Color acc = Color.clear; int n = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + ox[k], ny = y + oy[k];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int j = ny * w + nx;
                        if (known[j]) { acc += outC[j]; n++; }
                    }
                    if (n > 0) { outC[i] = acc / n; next[i] = true; }
                }
            known = next;
        }
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = outC[y * w + x];
                c.a = soft[y * w + x];
                px[(h - 1 - y) * w + x] = c;
            }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(Tex + tr.name + ".png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        CutSizes[tr.name] = new Vector2Int(w, h);
        if (tr.arm)
        {
            Vector2 sh = tr.origin + tr.shoulder / tr.scale, tp = tr.origin + tr.tip / tr.scale;
            CutArms[tr.name] = new Vector4((sh.x - x0) / w, 1f - (sh.y - y0) / h, (tp.x - x0) / w, 1f - (tp.y - y0) / h);
        }
    }

    static void Import(string path, int max, bool mips, bool alphaIsTransparency)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (ti == null) return;
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = alphaIsTransparency;
        ti.mipmapEnabled = mips;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = max;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
    }

    static void ImportKanji(string path)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (ti == null) return;
        ti.textureType = TextureImporterType.SingleChannel;
        var st = new TextureImporterSettings();
        ti.ReadTextureSettings(st);
        st.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
        ti.SetTextureSettings(st);
        ti.sRGBTexture = false;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Trilinear;
        ti.maxTextureSize = 1024;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();
    }

    // ================================================================== materials, look, profile, wiring

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[Tsukiyo] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Tsukiyo - assets + wiring only")]
    public static void BuildAssetsAndWire()
    {
        var bd = Mat("M_Ty_Backdrop", "TsukiyoCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetTexture("_TexScene", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "TyScene.png"));
        bd.SetTexture("_TexMoon", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "TyMoon.png"));
        bd.SetTexture("_TexSky", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "TySky.png"));
        bd.SetVector("_Place", new Vector4(520f, 0.5f, 6f, 1f));
        bd.SetVector("_Fade", new Vector4(580f, 960f, 600f, 130f));
        bd.SetVector("_Grade", new Vector4(0.04f, 0.9f, 0.22f, 1f));
        bd.SetColor("_MistColor", new Color(0.78f, 0.8f, 0.83f, 1f));
        bd.SetVector("_PicSize", new Vector4(CropW, CropH, MoonCentre.x - CropX, MoonCentre.y));
        bd.SetVector("_MoonPx", new Vector4(MoonRadius, MoonRadius / 100f, 0f, 0f));
        var prop = Mat("M_Ty_Prop", "TsukiyoCheckpoint/Prop");
        prop.SetFloat("_GlowGain", 2.6f);   // windows and lanterns well into the bloom
        var leaf = Mat("M_Ty_Leaf", "TsukiyoCheckpoint/Leaf");
        var mist = Mat("M_Ty_Mist", "TsukiyoCheckpoint/Mist");
        leaf.SetFloat("_Shape", 0f);
        var petal = Mat("M_Ty_Petal", "TsukiyoCheckpoint/Leaf");
        petal.SetFloat("_Shape", 1f);
        var skyLantern = Mat("M_Ty_SkyLantern", "TsukiyoCheckpoint/Leaf");
        skyLantern.SetFloat("_Shape", 2f);
        skyLantern.SetColor("_Tint", new Color(2.6f, 1.7f, 1.0f, 1f));   // the paper glows into the bloom
        var flake = AssetDatabase.LoadAssetAtPath<Material>("Assets/NeonCheckpoints/Materials/M_Neon_Flake.mat");

        // villagers: one material per cut-out; heights share one px -> world scale (the boy ~3.8 units)
        var villagers = new List<TsukiyoController.Villager>();
        float unitsPerPx = 3.8f / 236f;
        foreach (Trace tr in Traces)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + tr.name + ".png");
            if (tex == null) continue;
            var m = Mat("M_Ty_" + tr.name, "TsukiyoCheckpoint/Card");
            m.SetTexture("_MainTex", tex);
            float aspect = tex.width / (float)tex.height;
            m.SetFloat("_Aspect", aspect);
            bool spirit = tr.name == "TySpirit" || tr.name == "TyGhost";
            m.SetFloat("_Glow", tr.name == "TyGhost" ? 0.45f : tr.name == "TySpirit" ? 0.08f : 0f);
            m.SetFloat("_Bob", spirit ? 1.1f : 1.4f);
            if (CutArms.TryGetValue(tr.name, out Vector4 arm))
            {
                m.SetVector("_Arm", arm);
                m.SetVector("_ArmShape", new Vector4(0.55f, 0.18f, 1f, 0f));
            }
            else if (!tr.arm) m.SetVector("_ArmShape", new Vector4(0.5f, 0.15f, 0f, 0f));
            EditorUtility.SetDirty(m);
            villagers.Add(new TsukiyoController.Villager
            {
                name = tr.name.Substring(2),
                material = m,
                height = tex.height * unitsPerPx * (spirit ? 1.3f : 1f),
                aspect = aspect,
                points = tr.arm,
                turns = true,
                bob = tr.name == "TyGhost" ? 0.45f : tr.name == "TySpirit" ? 0.12f : 0f,
            });
        }

        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        var profile = BuildProfile(look);
        AddToSet(profile);
        SetDifficulty();
        AssetDatabase.SaveAssets();
        Wire(bd, prop, leaf, flake, mist, petal, skyLantern, villagers.ToArray(), look);
        Debug.Log("[Tsukiyo] level 17 'Tsukiyo' built and wired into 3.12 (difficulty = level 10, " + villagers.Count + " villagers).");
    }

    static CheckpointProfile BuildProfile(AtmosphereLook look)
    {
        var set310 = AssetDatabase.LoadAssetAtPath<CheckpointSet>(FlowerCheckpointBuilder.Set310);
        int L = set310.legsBetweenPortals;
        string path = ProfileFile;
        var p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(path);
        if (p == null)
        {
            AssetDatabase.CopyAsset(NeonLevelsBuilder.SpiceRoot + "/Profiles/CP10_SpiceRoute_3_10.asset", path);
            p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(path);
        }
        p.index = Level;
        p.legIndex = (Level - 1) * L;
        p.displayName = "Tsukiyo";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FF8A40");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.TelephotoPan, positionOffset = new Vector3(0f, 20f, -48f), angles = new Vector2(22f, -150f), fov = 15f, motionSpeed = 0.03f, motionAmplitude = 10f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP17_Tsukiyo.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP17_Tsukiyo");
            MenuParticles.Configure(mgo.AddComponent<ParticleSystem>(), MenuParticles.ColorFor(look), AssetDatabase.LoadAssetAtPath<Material>("Assets/Checkpoints/Menu/M_MenuMote.mat"));
            PrefabUtility.SaveAsPrefabAsset(mgo, motes);
            Object.DestroyImmediate(mgo);
        }
        p.ambientParticlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(motes);
        EditorUtility.SetDirty(p);
        return p;
    }

    static void AddToSet(CheckpointProfile p)
    {
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(NeonLevelsBuilder.Set312);
        set.checkpoints.RemoveAll(c => c == null || (c.index == Level && c != p));
        if (!set.checkpoints.Contains(p)) set.checkpoints.Add(p);
        set.checkpoints.Sort((a, b) => a.index.CompareTo(b.index));
        EditorUtility.SetDirty(set);
    }

    static void SetDifficulty()
    {
        var prof = AssetDatabase.LoadAssetAtPath<Scene310DifficultyProfile>(Difficulty312);
        if (prof == null) { Debug.LogWarning("[Tsukiyo] 3.12 difficulty profile not found: " + Difficulty312); return; }
        var list = new List<Vector2Int>(prof.sameDifficultyAs ?? new Vector2Int[0]);
        list.RemoveAll(v => v.x == Level);   // a mid-game level now: it plays with its own level's numbers
        prof.sameDifficultyAs = list.ToArray();
        EditorUtility.SetDirty(prof);
    }

    static void Wire(Material bd, Material prop, Material leaf, Material flake, Material mist, Material petal, Material skyLantern, TsukiyoController.Villager[] villagers, AtmosphereLook look)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != NeonLevelsBuilder.Scene312) scene = EditorSceneManager.OpenScene(NeonLevelsBuilder.Scene312, OpenSceneMode.Single);

        var ctl = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        if (ctl == null) { Debug.LogError("[Tsukiyo] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = new Color(1f, 0.92f, 0.68f, 0.9f);
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        var cues = Object.FindFirstObjectByType<DepthCueController>(FindObjectsInactive.Include);
        if (cues != null && cues.looks != null && cues.looks.Length > 0)
        {
            var list = new List<DepthCueController.CueLook>(cues.looks);
            while (list.Count < Level) list.Add(list[list.Count - 1]);
            var cue = SpiceRouteCheckpointBuilder.SpiceCue();
            cue.name = "Neon " + Level + " Tsukiyo";
            cue.contactColor = H("15161A");
            cue.railColor = H("15161A");
            list[Level - 1] = cue;
            cues.looks = list.ToArray();
            EditorUtility.SetDirty(cues);
        }
        var gen = Object.FindFirstObjectByType<DynamicPathGenerator>(FindObjectsInactive.Include);
        if (gen != null && gen.cornerPropSets != null && gen.cornerPropSets.Length > 0 && gen.cornerPropSets.Length < Level)
        {
            var sets = new CornerPropSet[Level];
            for (int i = 0; i < sets.Length; i++) sets[i] = i < gen.cornerPropSets.Length ? gen.cornerPropSets[i] : null;
            gen.cornerPropSets = sets;
            EditorUtility.SetDirty(gen);
        }

        var ty = Object.FindFirstObjectByType<TsukiyoController>(FindObjectsInactive.Include);
        if (ty == null) ty = new GameObject("TsukiyoLevel").AddComponent<TsukiyoController>();
        ty.backdropMaterial = bd;
        ty.propMaterial = prop;
        ty.leafMaterial = leaf;
        ty.fireflyMaterial = flake;
        ty.mistMaterial = mist;
        ty.petalMaterial = petal;
        ty.lanternMaterial = skyLantern;
        ty.kanji = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "TyKanji.png");
        ty.villagers = villagers;
        ty.ApplyDefaults();
        EditorUtility.SetDirty(ty);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
