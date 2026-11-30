#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Level 16 "Neo Edo" in depth (re-runnable):  Tools > Neon Levels > Finale depth layers (16)
/// Splits each of the three posters into a CHARACTER and a clean BACKGROUND PLATE so the backdrop can move them as
/// separate layers (FinaleBackdrop): the plate slides slowly, a sun + ink clouds a little faster, the character fully
/// with a soft paper-cut shadow on the plate, near petals in front - a layered paper theatre instead of a flat poster.
///   &lt;Name&gt;_cut.png    the poster with alpha = the character (its background flooded away from the border, by colour key)
///   &lt;Name&gt;_plate.png  the background alone (the character's area filled in from it by push-pull), quarter size
/// and points M_Finale_Backdrop at them with the smaller, calmer placement.
/// </summary>
public static class FinaleDepthBuilder
{
    const string Tex = FinaleBuilder.Root + "/Textures/";

    class Poster { public string name; public Color key; public float tol; }

    static readonly Poster[] Posters =
    {
        new Poster { name = "Idol", key = new Color32(242, 178, 59, 255), tol = 0.26f },   // wider: her yellow background is textured; anything extra shows the same yellow plate
        new Poster { name = "Tengu", key = new Color32(252, 136, 6, 255), tol = 0.14f },
        new Poster { name = "Oni", key = new Color32(240, 228, 198, 255), tol = 0.13f },
    };

    [MenuItem("Tools/Neon Levels/Finale depth layers (16)")]
    public static void Build()
    {
        foreach (Poster p in Posters) Split(p);
        AssetDatabase.Refresh();
        foreach (Poster p in Posters)
        {
            Import(Tex + p.name + "_cut.png", 2048, true);
            Import(Tex + p.name + "_plate.png", 512, false);
        }
        var bd = AssetDatabase.LoadAssetAtPath<Material>(FinaleBuilder.Root + "/Materials/M_Finale_Backdrop.mat");
        bd.shader = Shader.Find("FinaleCheckpoint/Backdrop");
        string[] slots = { "_TexIdol", "_TexTengu", "_TexOni" }, plates = { "_PlateIdol", "_PlateTengu", "_PlateOni" };
        for (int i = 0; i < 3; i++)
        {
            bd.SetTexture(slots[i], AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + Posters[i].name + "_cut.png"));
            bd.SetTexture(plates[i], AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + Posters[i].name + "_plate.png"));
        }
        // smaller and calmer than the old full-screen posters: (height share, focus x, focus y, anchor y on screen)
        bd.SetVector("_Place0", new Vector4(0.7f, 0.55f, 0.6f, 0.52f));
        bd.SetVector("_Place1", new Vector4(0.58f, 0.44f, 0.56f, 0.44f));
        bd.SetVector("_Place2", new Vector4(0.66f, 0.5f, 0.56f, 0.5f));
        // act 3, the clown: full bleed (it covers the screen; its hair, eyes, mouth and lights are animated in the shader)
        string clown = Tex + "Clown.jpg";
        if (AssetImporter.GetAtPath(clown) is TextureImporter ci)
        {
            ci.textureType = TextureImporterType.Default; ci.sRGBTexture = true; ci.mipmapEnabled = true;
            ci.npotScale = TextureImporterNPOTScale.None; ci.wrapMode = TextureWrapMode.Clamp; ci.filterMode = FilterMode.Bilinear;
            ci.maxTextureSize = 2048; ci.textureCompression = TextureImporterCompression.CompressedHQ;
            ci.SaveAndReimport();
            bd.SetTexture("_TexClown", AssetDatabase.LoadAssetAtPath<Texture2D>(clown));
        }
        bd.SetVector("_Place3", new Vector4(1.0f, 0.5f, 0.5f, 0.5f));   // centred: the picture covers top and bottom
        bd.SetVector("_Depth", new Vector4(0.2f, 0.3f, 0.55f, 0.32f));
        bd.SetVector("_Grade", new Vector4(0.1f, 0.9f, 0.22f, 1f));
        EditorUtility.SetDirty(bd);
        AssetDatabase.SaveAssets();
        Debug.Log("[Finale] depth layers built: character cut-outs + background plates for Idol, Tengu, Oni.");
    }

    static float Dist(Color a, Color b)
    {
        float dr = a.r - b.r, dg = a.g - b.g, db = a.b - b.b;
        return Mathf.Sqrt(dr * dr + dg * dg + db * db);
    }

    static void Split(Poster p)
    {
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        src.LoadImage(File.ReadAllBytes(Tex + p.name + ".jpg"));
        int w = src.width, h = src.height;
        Color[] px = src.GetPixels();
        Object.DestroyImmediate(src);

        // background = everything of the key colour reachable from the border (4-neighbour flood)
        var bg = new bool[w * h];
        var q = new Queue<int>();
        for (int x = 0; x < w; x++) { Seed(px, bg, q, x, 0, w, p); Seed(px, bg, q, x, h - 1, w, p); }
        for (int y = 0; y < h; y++) { Seed(px, bg, q, 0, y, w, p); Seed(px, bg, q, w - 1, y, w, p); }
        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        while (q.Count > 0)
        {
            int i = q.Dequeue();
            int x = i % w, y = i / w;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + ox[k], ny = y + oy[k];
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                int j = ny * w + nx;
                if (bg[j] || Dist(px[j], p.key) > p.tol) continue;
                bg[j] = true;
                q.Enqueue(j);
            }
        }
        // the character's alpha: not background, edge softened over ~1.5 px
        var a = new float[w * h];
        for (int i = 0; i < a.Length; i++) a[i] = bg[i] ? 0f : 1f;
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
                soft[y * w + x] = acc / n;
            }
        var cut = new Color[w * h];
        for (int i = 0; i < cut.Length; i++) { Color c = px[i]; c.a = soft[i]; cut[i] = c; }
        Write(Tex + p.name + "_cut.png", cut, w, h);

        // the plate: the background with the character's area filled from it (push-pull), quarter size, softened
        int pw = Mathf.Max(1, w / 4), ph = Mathf.Max(1, h / 4);
        var pc = new Color[pw * ph];
        var pwgt = new float[pw * ph];
        for (int y = 0; y < ph; y++)
            for (int x = 0; x < pw; x++)
            {
                Color acc = Color.clear; float aw = 0f;
                for (int dy = 0; dy < 4; dy++)
                    for (int dx = 0; dx < 4; dx++)
                    {
                        int i = Mathf.Min(y * 4 + dy, h - 1) * w + Mathf.Min(x * 4 + dx, w - 1);
                        if (!bg[i]) continue;
                        acc += px[i]; aw += 1f;
                    }
                pc[y * pw + x] = aw > 0f ? acc / aw : Color.clear;
                pwgt[y * pw + x] = aw >= 12f ? 1f : 0f;
            }
        Color[] fill = PushPull(pc, pwgt, pw, ph);
        // a light blur so the plate reads as distance, not as the poster
        var blur = new Color[pw * ph];
        for (int y = 0; y < ph; y++)
            for (int x = 0; x < pw; x++)
            {
                Color acc = Color.clear; int n = 0;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int nx = Mathf.Clamp(x + dx, 0, pw - 1), ny = Mathf.Clamp(y + dy, 0, ph - 1);
                        acc += fill[ny * pw + nx]; n++;
                    }
                Color c = acc / n; c.a = 1f;
                blur[y * pw + x] = c;
            }
        Write(Tex + p.name + "_plate.png", blur, pw, ph);
    }

    static void Seed(Color[] px, bool[] bg, Queue<int> q, int x, int y, int w, Poster p)
    {
        int i = y * w + x;
        if (bg[i] || Dist(px[i], p.key) > p.tol) return;
        bg[i] = true;
        q.Enqueue(i);
    }

    static void Write(string path, Color[] px, int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        t.SetPixels(px);
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
    }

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

    static void Import(string path, int max, bool alpha)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (ti == null) return;
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.alphaIsTransparency = alpha;
        ti.mipmapEnabled = true;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = max;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
    }
}
#endif
