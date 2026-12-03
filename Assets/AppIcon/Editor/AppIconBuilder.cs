using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// Rebuilds every iOS / Android app icon in Assets/AppIcon from AppIcon_Source.png.
// The output file names (and so their GUIDs) are the ones Player Settings already point at,
// so the next Xcode / Android build picks the new art up with no further setup.
//
// What it does to the art:
//  - Cuts away any baked-in rounded corners (white/near-white flooded in from the corners) so
//    iOS gets the full-bleed, opaque square it wants and masks itself.
//  - iOS: opaque RGB PNGs (no alpha: App Store rejects alpha in the 1024 icon).
//  - Android adaptive (8.0+): the art is the background layer, sized so the launcher's visible
//    72dp window shows ~86% of it (the character stays clear of circle / squircle masks); the
//    18dp parallax bleed is filled with mirrored art. Foreground layer is transparent.
//  - Android legacy: rounded square. Android round: circle.
//  - Area-averaged (linear light) downscaling, plus a light sharpen on the small sizes so the
//    face still reads at 20-48px.
public static class AppIconBuilder
{
    const string Dir = "Assets/AppIcon/";
    const string SourceName = "AppIcon_Source.png";

    static readonly int[] IosSizes = { 180, 167, 152, 120, 87, 80, 76, 60, 58, 40, 29, 20 };
    static readonly int[] AndroidSizes = { 192, 144, 96, 72, 48, 36 };

    // Share of the art visible inside the adaptive icon's 72dp window.
    const float AdaptiveVisible = 0.86f;
    // Share of the art inside the legacy round icon's circle.
    const float RoundVisible = 0.90f;

    [MenuItem("Tools/App Icon/Rebuild All From Source")]
    public static void BuildAll()
    {
        string srcPath = Dir + SourceName;
        if (!File.Exists(srcPath)) { Debug.LogError("[AppIcon] Missing " + srcPath); return; }

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(srcPath));
        int n = Mathf.Min(tex.width, tex.height);
        Color32[] px = tex.GetPixels32();
        int w = tex.width;
        Object.DestroyImmediate(tex);

        // ---- 1. find and cut away baked-in rounded corners / white frame ----
        int inset = FindFrameInset(px, w, n);
        int artSize = n - 2 * inset;
        Debug.Log($"[AppIcon] Source {w}x{n}, corner inset {inset}px, art {artSize}px");

        // Linear-light float copy of the cropped art.
        var art = new Img(artSize, artSize);
        for (int y = 0; y < artSize; y++)
            for (int x = 0; x < artSize; x++)
            {
                Color32 c = px[(y + inset) * w + (x + inset)];
                int i = (y * artSize + x) * 4;
                art.p[i] = ToLin(c.r); art.p[i + 1] = ToLin(c.g); art.p[i + 2] = ToLin(c.b); art.p[i + 3] = 1f;
            }

        var written = new List<string>();

        // ---- 2. iOS + default icon: full-bleed opaque squares ----
        Save(Finish(Resize(art, 1024), 1024), "AppIcon_1024.png", false, written);
        foreach (int s in IosSizes)
            Save(Finish(Resize(art, s), s), $"iOS_{s}.png", false, written);

        // ---- 3. Android adaptive (432 = 108dp @ xxxhdpi) ----
        {
            const int C = 432;
            int a = Mathf.RoundToInt(C * (72f / 108f) / AdaptiveVisible);
            Img bg = SoftBleed(Canvas(Resize(art, a), C), (C - a) / 2, a);
            Save(bg, "Android_Adaptive_BG_432.png", false, written);
            Save(new Img(C, C), "Android_Adaptive_FG_432.png", true, written); // fully transparent
        }

        // ---- 4. Android legacy (rounded square) + round ----
        foreach (int s in AndroidSizes)
        {
            // Legacy: art fills a rounded square with a small margin.
            float margin = s * 0.04f;
            int inner = Mathf.RoundToInt(s - 2 * margin);
            Img legacy = Canvas(Resize(art, inner), s);
            ApplyMask(legacy, (fx, fy) => RoundRectInside(fx, fy, margin, s - margin, (s - 2 * margin) * 0.18f));
            Save(Finish(legacy, s), $"Android_Legacy_{s}.png", true, written);

            // Round: circle with a 2% margin; art slightly larger so the circle shows its middle.
            float r = s * 0.48f;
            int a = Mathf.RoundToInt(2 * r / RoundVisible);
            Img round = Canvas(Resize(art, a), s);
            ApplyMask(round, (fx, fy) => { float dx = fx - s * 0.5f, dy = fy - s * 0.5f; return dx * dx + dy * dy <= r * r; });
            Save(Finish(round, s), $"Android_Round_{s}.png", true, written);
        }

        AssetDatabase.Refresh();
        Debug.Log("[AppIcon] Wrote " + written.Count + " icons: " + string.Join(", ", written));
        Verify();
    }

    [MenuItem("Tools/App Icon/Verify Player Settings Icons")]
    public static void Verify()
    {
        int missing = 0, ok = 0;
        foreach (var target in new[] { NamedBuildTarget.iOS, NamedBuildTarget.Android })
        {
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(target))
            {
                foreach (var icon in PlayerSettings.GetPlatformIcons(target, kind))
                {
                    var texs = icon.GetTextures();
                    for (int l = 0; l < icon.minLayerCount; l++)
                    {
                        var t = l < texs.Length ? texs[l] : null;
                        if (t == null) { missing++; Debug.LogWarning($"[AppIcon] {target.TargetName} {kind} {icon.width}x{icon.height} layer {l} has no texture"); }
                        else if (!AssetDatabase.GetAssetPath(t).StartsWith(Dir)) Debug.LogWarning($"[AppIcon] {target.TargetName} {kind} {icon.width} uses {AssetDatabase.GetAssetPath(t)} (not from {Dir})");
                        else ok++;
                    }
                }
            }
        }
        Debug.Log($"[AppIcon] Player Settings check: {ok} icon slots point at {Dir}, {missing} empty.");
    }

    // ------------------------------------------------------------------ helpers

    class Img
    {
        public readonly int w, h; public readonly float[] p; // linear RGBA
        public Img(int w, int h) { this.w = w; this.h = h; p = new float[w * h * 4]; }
    }

    static float[] _lut;
    static float ToLin(byte v)
    {
        if (_lut == null)
        {
            _lut = new float[256];
            for (int i = 0; i < 256; i++) _lut[i] = Mathf.GammaToLinearSpace(i / 255f);
        }
        return _lut[v];
    }

    static int FindFrameInset(Color32[] px, int w, int n)
    {
        var flooded = new bool[w * n];
        var stack = new Stack<int>();
        bool IsFrame(int i) { Color32 c = px[i]; int mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b)), mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); return c.a < 20 || (mn >= 222 && mx - mn <= 30); }
        foreach (int start in new[] { 0, w - 1, (n - 1) * w, (n - 1) * w + w - 1 })
            if (IsFrame(start)) { flooded[start] = true; stack.Push(start); }
        int deepest = -1;
        while (stack.Count > 0)
        {
            int i = stack.Pop(); int x = i % w, y = i / w;
            deepest = Mathf.Max(deepest, Mathf.Min(Mathf.Min(x, y), Mathf.Min(w - 1 - x, n - 1 - y)));
            if (x > 0) TryPush(i - 1); if (x < w - 1) TryPush(i + 1);
            if (y > 0) TryPush(i - w); if (y < n - 1) TryPush(i + w);
        }
        void TryPush(int j) { if (!flooded[j] && IsFrame(j)) { flooded[j] = true; stack.Push(j); } }

        if (deepest < 0) return 0; // already full bleed
        int inset = deepest + 1 + Mathf.CeilToInt(n * 0.008f); // + anti-aliased fringe
        int cap = Mathf.RoundToInt(n * 0.12f);
        if (inset > cap) { Debug.LogWarning($"[AppIcon] Frame inset {inset}px looks too big; capping at {cap}px. Check the source."); inset = cap; }
        return inset;
    }

    // Separable area-average resize to a square of size s.
    static Img Resize(Img src, int s)
    {
        var tmp = new Img(s, src.h);
        float sx = (float)src.w / s;
        for (int x = 0; x < s; x++)
        {
            Weights(x, sx, src.w, out int j0, out float[] wt);
            for (int y = 0; y < src.h; y++)
                for (int c = 0; c < 4; c++)
                {
                    float acc = 0; for (int k = 0; k < wt.Length; k++) acc += src.p[(y * src.w + j0 + k) * 4 + c] * wt[k];
                    tmp.p[(y * s + x) * 4 + c] = acc;
                }
        }
        var dst = new Img(s, s);
        float sy = (float)src.h / s;
        for (int y = 0; y < s; y++)
        {
            Weights(y, sy, src.h, out int j0, out float[] wt);
            for (int x = 0; x < s; x++)
                for (int c = 0; c < 4; c++)
                {
                    float acc = 0; for (int k = 0; k < wt.Length; k++) acc += tmp.p[((j0 + k) * s + x) * 4 + c] * wt[k];
                    dst.p[(y * s + x) * 4 + c] = acc;
                }
        }
        return dst;
    }

    static void Weights(int i, float scale, int len, out int j0, out float[] wt)
    {
        float a = i * scale, b = (i + 1) * scale;
        if (scale < 1f) { a = (i + 0.5f) * scale - 0.5f; b = a + 1f; } // upscale: bilinear-ish
        j0 = Mathf.Clamp(Mathf.FloorToInt(a), 0, len - 1);
        int j1 = Mathf.Clamp(Mathf.CeilToInt(b) - 1, j0, len - 1);
        wt = new float[j1 - j0 + 1];
        float sum = 0;
        for (int j = j0; j <= j1; j++) { float w = Mathf.Max(0, Mathf.Min(b, j + 1) - Mathf.Max(a, j)); wt[j - j0] = w; sum += w; }
        if (sum <= 0) { wt[0] = 1; sum = 1; }
        for (int k = 0; k < wt.Length; k++) wt[k] /= sum;
    }

    // Centre an art square on a canvas of size c, mirroring the art outward where it is smaller.
    static Img Canvas(Img art, int c)
    {
        var dst = new Img(c, c);
        int off = (c - art.w) / 2;
        for (int y = 0; y < c; y++)
            for (int x = 0; x < c; x++)
            {
                int ax = Mirror(x - off, art.w), ay = Mirror(y - off, art.h);
                System.Array.Copy(art.p, (ay * art.w + ax) * 4, dst.p, (y * c + x) * 4, 4);
            }
        return dst;
    }

    // Outside the art square (the mirrored bleed), fade to a heavy blur so no mirrored
    // characters show when a launcher animates / enlarges the adaptive layer.
    static Img SoftBleed(Img img, int off, int size)
    {
        Img blur = img;
        for (int pass = 0; pass < 3; pass++) blur = BoxBlur(blur, 14);
        var o = new Img(img.w, img.h);
        const float fade = 10f;
        for (int y = 0; y < img.h; y++)
            for (int x = 0; x < img.w; x++)
            {
                float dx = Mathf.Max(off - x, x - (off + size - 1), 0), dy = Mathf.Max(off - y, y - (off + size - 1), 0);
                float outside = Mathf.Max(dx, dy); // 0 inside the art
                float t = Mathf.Clamp01((outside + fade * 0.5f) / fade);
                if (outside <= 0) t = 0;
                int i = (y * img.w + x) * 4;
                for (int c = 0; c < 4; c++) o.p[i + c] = Mathf.Lerp(img.p[i + c], blur.p[i + c], t);
            }
        return o;
    }

    static Img BoxBlur(Img s, int r)
    {
        var h = new Img(s.w, s.h); var v = new Img(s.w, s.h);
        for (int y = 0; y < s.h; y++)
            for (int x = 0; x < s.w; x++)
                for (int c = 0; c < 4; c++)
                {
                    float acc = 0; for (int k = -r; k <= r; k++) acc += s.p[(y * s.w + Mathf.Clamp(x + k, 0, s.w - 1)) * 4 + c];
                    h.p[(y * s.w + x) * 4 + c] = acc / (2 * r + 1);
                }
        for (int y = 0; y < s.h; y++)
            for (int x = 0; x < s.w; x++)
                for (int c = 0; c < 4; c++)
                {
                    float acc = 0; for (int k = -r; k <= r; k++) acc += h.p[(Mathf.Clamp(y + k, 0, s.h - 1) * s.w + x) * 4 + c];
                    v.p[(y * s.w + x) * 4 + c] = acc / (2 * r + 1);
                }
        return v;
    }

    static int Mirror(int v, int len)
    {
        int period = 2 * len;
        v %= period; if (v < 0) v += period;
        return v < len ? v : period - 1 - v;
    }

    // Anti-aliased alpha mask (4x4 supersampling).
    static void ApplyMask(Img img, System.Func<float, float, bool> inside)
    {
        for (int y = 0; y < img.h; y++)
            for (int x = 0; x < img.w; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++)
                        if (inside(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f)) hits++;
                img.p[(y * img.w + x) * 4 + 3] *= hits / 16f;
            }
    }

    static bool RoundRectInside(float x, float y, float lo, float hi, float r)
    {
        if (x < lo || y < lo || x > hi || y > hi) return false;
        float cx = Mathf.Clamp(x, lo + r, hi - r), cy = Mathf.Clamp(y, lo + r, hi - r);
        float dx = x - cx, dy = y - cy;
        return dx * dx + dy * dy <= r * r;
    }

    // Light unsharp mask on small sizes so detail survives the downscale.
    static Img Finish(Img img, int size)
    {
        float amount = size <= 48 ? 0.45f : size <= 96 ? 0.3f : size <= 180 ? 0.15f : 0f;
        if (amount <= 0) return img;
        var o = new Img(img.w, img.h);
        for (int y = 0; y < img.h; y++)
            for (int x = 0; x < img.w; x++)
            {
                int i = (y * img.w + x) * 4;
                for (int c = 0; c < 3; c++)
                {
                    float blur = 0, wsum = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = Mathf.Clamp(x + dx, 0, img.w - 1), yy = Mathf.Clamp(y + dy, 0, img.h - 1);
                            float wgt = (dx == 0 ? 2 : 1) * (dy == 0 ? 2 : 1);
                            blur += img.p[(yy * img.w + xx) * 4 + c] * wgt; wsum += wgt;
                        }
                    blur /= wsum;
                    o.p[i + c] = Mathf.Clamp01(img.p[i + c] + (img.p[i + c] - blur) * amount);
                }
                o.p[i + 3] = img.p[i + 3];
            }
        return o;
    }

    static void Save(Img img, string file, bool alpha, List<string> written)
    {
        var tex = new Texture2D(img.w, img.h, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
        var cols = new Color32[img.w * img.h];
        for (int i = 0; i < cols.Length; i++)
        {
            float a = Mathf.Clamp01(img.p[i * 4 + 3]);
            cols[i] = new Color32(
                (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(img.p[i * 4])) * 255f),
                (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(img.p[i * 4 + 1])) * 255f),
                (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(img.p[i * 4 + 2])) * 255f),
                alpha ? (byte)Mathf.RoundToInt(a * 255f) : (byte)255);
        }
        tex.SetPixels32(cols);
        tex.Apply();
        File.WriteAllBytes(Dir + file, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        written.Add(file);
    }
}
