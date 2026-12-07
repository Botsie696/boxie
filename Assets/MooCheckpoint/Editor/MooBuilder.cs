#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds "The Mooooo" of MainScene prop camera 3.12 (design 10 of the Neon levels, re-runnable):
///   Tools > Neon Levels > Build The Mooooo
///   Materials  sky (MooBackdrop), the toon world (MooToon), the cartoon particles and the MOO! bubble (MooParticle)
///   Look       through NeonLevelsBuilder.BuildLook (design index 9) - leg / player / obstacle / sky materials, post
///   Profile    CP18_Moo (menu band, unlock, start-from-checkpoint); its level number comes from NeonLevelsBuilder.Lineup
///   Wiring     NeonLevelsController.looks[9] + guide colour, the MooController, then Apply 3.12 Line-up (the set,
///              difficulty, depth cues, corner props, the finale's portal)
/// Everything is procedural - no imported assets. The level replaced Green Valley on 2026-11-28 (Green Valley is benched).
/// </summary>
public static class MooBuilder
{
    public const string Root = "Assets/MooCheckpoint";
    public const int Design = 9;   // NeonLevelsBuilder.Defs index (shader id 10)
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP18_Moo.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : 12;

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[Moo] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    // ================================================================== the cast picture (the user's reference)

    const string Src = Root + "/Textures/Source/MooRef.png";
    public const string CastTex = Root + "/Textures/MoCast.png";
    // 2026-12-05 (user: the upside-down monster could scare kids): the monster is erased from the cast and a happy panda
    // (the user's art) hangs in its place on its own layer, and a chimp putting on lipstick (the user has the painter's
    // permission) fills the empty farm right after each cast group's tree. Both were cut out and prepared outside Unity
    // (Textures/Source/MooPanda_cut.png, MooChimp_cut.png -> panda turned upside down at 1.35x into cast px, eyeballs
    // repainted plain for the shader's irises, see Textures/Source/panda_chimp_art.mjs.txt); MooBackdrop draws them.
    public const string PandaTex = Root + "/Textures/MoPanda.png";
    public const string ChimpTex = Root + "/Textures/MoChimp.png";

    /// <summary>The reference picture (monster, mallard, cow, duckling on a dark grungy ground) cut out, the monster dropped: the ground is
    /// flood-filled from the picture's edges through SMOOTH, colourless, mid-dark pixels (the painted fur, patches, hatching
    /// and ink are busy or darker, so the fill stops at them), ink specks left in the ground are dropped, the edge is
    /// softened and the colours bled outward (no dark fringe when filtered). Result: MoCast.png, same size, alpha = cast.</summary>
    [MenuItem("Tools/Neon Levels/The Mooooo - cut out the cast picture")]
    public static void BuildCastTexture()
    {
        if (!System.IO.File.Exists(Src)) { Debug.LogError("[Moo] reference missing: " + Src); return; }
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
        src.LoadImage(System.IO.File.ReadAllBytes(Src));
        int W = src.width, H = src.height, N = W * H;
        var px = src.GetPixels32();
        Object.DestroyImmediate(src);
        var lum = new float[N]; var sat = new float[N];
        for (int i = 0; i < N; i++)
        {
            var c = px[i]; float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f;
            lum[i] = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            sat[i] = Mathf.Max(r, Mathf.Max(g, b)) - Mathf.Min(r, Mathf.Min(g, b));
        }
        // local spread of the luminance (5 x 5) - the ground is smooth, the painting is busy
        var S = new double[(W + 1) * (H + 1)]; var S2 = new double[(W + 1) * (H + 1)];
        for (int y = 0; y < H; y++)
        {
            double rs = 0, rs2 = 0;
            for (int x = 0; x < W; x++)
            {
                double l = lum[y * W + x]; rs += l; rs2 += l * l;
                S[(y + 1) * (W + 1) + x + 1] = S[y * (W + 1) + x + 1] + rs;
                S2[(y + 1) * (W + 1) + x + 1] = S2[y * (W + 1) + x + 1] + rs2;
            }
        }
        var sd = new float[N];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int x0 = Mathf.Max(0, x - 2), x1 = Mathf.Min(W, x + 3), y0 = Mathf.Max(0, y - 2), y1 = Mathf.Min(H, y + 3);
                double n = (x1 - x0) * (y1 - y0);
                double s = S[y1 * (W + 1) + x1] - S[y0 * (W + 1) + x1] - S[y1 * (W + 1) + x0] + S[y0 * (W + 1) + x0];
                double s2 = S2[y1 * (W + 1) + x1] - S2[y0 * (W + 1) + x1] - S2[y1 * (W + 1) + x0] + S2[y0 * (W + 1) + x0];
                double m = s / n;
                sd[y * W + x] = (float)System.Math.Sqrt(System.Math.Max(0, s2 / n - m * m));
            }
        System.Func<int, bool> ground = i => sat[i] < 0.07f && lum[i] > 0.033f && lum[i] < 0.21f && sd[i] < 0.028f;
        var bg = new byte[N];
        var q = new Queue<int>();
        for (int x = 0; x < W; x++) foreach (int y in new[] { 0, H - 1 }) { int i = y * W + x; if (ground(i)) { bg[i] = 1; q.Enqueue(i); } }
        for (int y = 0; y < H; y++) foreach (int x in new[] { 0, W - 1 }) { int i = y * W + x; if (ground(i) && bg[i] == 0) { bg[i] = 1; q.Enqueue(i); } }
        int[] ox = { 1, -1, 0, 0 }, oy = { 0, 0, 1, -1 };
        while (q.Count > 0)
        {
            int i = q.Dequeue(); int x = i % W, y = i / W;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + ox[k], ny = y + oy[k];
                if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                int j = ny * W + nx;
                if (bg[j] != 0 || !ground(j)) continue;
                bg[j] = 1; q.Enqueue(j);
            }
        }
        // ink specks left in the ground -> ground
        var lab = new bool[N]; var stack = new Stack<int>(); var comp = new List<int>();
        for (int i0 = 0; i0 < N; i0++)
        {
            if (bg[i0] != 0 || lab[i0]) continue;
            comp.Clear(); stack.Clear(); stack.Push(i0); lab[i0] = true;
            bool big = false;
            while (stack.Count > 0)
            {
                int i = stack.Pop(); comp.Add(i); int x = i % W, y = i / W;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + ox[k], ny = y + oy[k];
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int j = ny * W + nx;
                    if (bg[j] == 0 && !lab[j]) { lab[j] = true; stack.Push(j); }
                }
                if (comp.Count >= 900) big = true;
            }
            if (!big) foreach (int i in comp) bg[i] = 1;
        }
        // the upside-down monster is not wanted any more (MoPanda.png hangs there instead): everything above y 790, the beard
        // below it right of x 690 (not the cow's horn), and its last hair strand by the mallard's whiskers
        for (int y = 0; y < Mathf.Min(H, 1150); y++)
            for (int x = 0; x < W; x++)
                if (y < 790 || (x >= 690 && !(x >= 1225 && y >= 1020)) || (y < 874 && x >= 636)) bg[y * W + x] = 1;
        // soft alpha (3 x 3), interiors stay solid
        var a = new float[N];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float acc = 0; int n = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = Mathf.Clamp(x + dx, 0, W - 1), ny = Mathf.Clamp(y + dy, 0, H - 1);
                        acc += bg[ny * W + nx] == 0 ? 1f : 0f; n++;
                    }
                a[y * W + x] = acc / n;
            }
        // bleed the cast's colours into the ground (no dark fringe when the texture is filtered / mipped)
        var col = new Color32[N];
        var known = new bool[N];
        for (int i = 0; i < N; i++) { col[i] = px[i]; known[i] = bg[i] == 0; }
        for (int pass = 0; pass < 8; pass++)
        {
            var nextKnown = (bool[])known.Clone();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (known[i]) continue;
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + ox[k], ny = y + oy[k];
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                        int j = ny * W + nx;
                        if (!known[j]) continue;
                        r += col[j].r; g += col[j].g; b += col[j].b; n++;
                    }
                    if (n > 0) { col[i] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255); nextKnown[i] = true; }
                }
            known = nextKnown;
        }
        for (int i = 0; i < N; i++) col[i].a = (byte)Mathf.RoundToInt(a[i] * 255f);
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, false);
        tex.SetPixels32(col);
        tex.Apply();
        if (!AssetDatabase.IsValidFolder(Root + "/Textures")) AssetDatabase.CreateFolder(Root, "Textures");
        System.IO.File.WriteAllBytes(CastTex, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(CastTex, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(CastTex);
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = true;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Trilinear;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        Debug.Log("[Moo] cast picture cut out -> " + CastTex + " (" + W + "x" + H + ")");
    }

    /// <summary>The panda / chimp pictures: sRGB, alpha as transparency, mips, clamped, no power-of-two scaling.</summary>
    static void PictureImport(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogError("[Moo] picture missing: " + path); return; }
        if (ti.alphaIsTransparency && ti.wrapMode == TextureWrapMode.Clamp && ti.npotScale == TextureImporterNPOTScale.None) return;
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = true;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Trilinear;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
    }

    [MenuItem("Tools/Neon Levels/Build The Mooooo")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(CastTex) == null) BuildCastTexture();
        BuildMaterials();
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        var profile = BuildProfile(look);
        AssetDatabase.SaveAssets();
        Wire(look);
        NeonLevelsBuilder.ApplyLineup();
        Debug.Log("[Moo] 'The Mooooo' built and wired into 3.12 as level " + Level + " (profile " + profile.name + ").");
    }

    [MenuItem("Tools/Neon Levels/The Mooooo - materials only")]
    public static void BuildMaterials()
    {
        // the backdrop: a bright farm panorama with the user's reference cast in it (light theme, not dark)
        var bd = Mat("M_Mo_Backdrop", "MooCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetTexture("_CastTex", AssetDatabase.LoadAssetAtPath<Texture2D>(CastTex));
        foreach (string t in new[] { PandaTex, ChimpTex }) PictureImport(t);
        bd.SetTexture("_PandaTex", AssetDatabase.LoadAssetAtPath<Texture2D>(PandaTex));
        bd.SetTexture("_ChimpTex", AssetDatabase.LoadAssetAtPath<Texture2D>(ChimpTex));
        bd.SetColor("_SkyTop", H("8ED2F0"));
        bd.SetColor("_SkyMid", H("D2ECF5"));
        bd.SetColor("_SkyBottom", H("FFF4DA"));
        bd.SetColor("_HillFar", H("C2E4AC"));
        bd.SetColor("_HillNear", H("A2D688"));
        bd.SetVector("_Calm", new Vector4(0.08f, 0.3f, 0.15f, 1f));
        var toon = Mat("M_Mo_Toon", "MooCheckpoint/Toon");
        toon.SetFloat("_Outline", 0.05f);
        toon.SetColor("_InkColor", H("2E1A22"));
        toon.enableInstancing = false;
        string[] names = { "M_Mo_Daisy", "M_Mo_Heart", "M_Mo_Note", "M_Mo_Sparkle", "M_Mo_Cloud", "M_Mo_Bubble" };
        string[] tints = { "FFFFFF", "FF7AA8", "FFE68A", "FFE9A0", "FFFFFF", "FFFFFF" };
        for (int i = 0; i < names.Length; i++)
        {
            var m = Mat(names[i], "MooCheckpoint/Particle");
            m.SetFloat("_Shape", i);
            m.SetColor("_Tint", H(tints[i]));
        }
        AssetDatabase.SaveAssets();
    }

    static CheckpointProfile BuildProfile(AtmosphereLook look)
    {
        var set310 = AssetDatabase.LoadAssetAtPath<CheckpointSet>(FlowerCheckpointBuilder.Set310);
        int L = set310.legsBetweenPortals;
        var p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(ProfileFile);
        if (p == null)
        {
            AssetDatabase.CopyAsset(NeonLevelsBuilder.SpiceRoot + "/Profiles/CP10_SpiceRoute_3_10.asset", ProfileFile);
            p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(ProfileFile);
        }
        p.index = Level;
        p.legIndex = (Level - 1) * L;
        p.displayName = "The Mooooo";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FFD23F");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 160f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP18_Moo.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP18_Moo");
            MenuParticles.Configure(mgo.AddComponent<ParticleSystem>(), MenuParticles.ColorFor(look), AssetDatabase.LoadAssetAtPath<Material>("Assets/Checkpoints/Menu/M_MenuMote.mat"));
            PrefabUtility.SaveAsPrefabAsset(mgo, motes);
            Object.DestroyImmediate(mgo);
        }
        p.ambientParticlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(motes);
        EditorUtility.SetDirty(p);
        return p;
    }

    static void Wire(AtmosphereLook look)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != NeonLevelsBuilder.Scene312) scene = EditorSceneManager.OpenScene(NeonLevelsBuilder.Scene312, OpenSceneMode.Single);

        var ctl = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        if (ctl == null) { Debug.LogError("[Moo] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = new Color(1f, 0.92f, 0.62f, 0.9f);
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        string M = Root + "/Materials/";
        var mo = Object.FindFirstObjectByType<MooController>(FindObjectsInactive.Include);
        if (mo == null) mo = new GameObject("MooLevel").AddComponent<MooController>();
        mo.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Mo_Backdrop.mat");
        mo.toonMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Mo_Toon.mat");
        mo.daisyMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Mo_Daisy.mat");
        mo.heartMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Mo_Heart.mat");
        mo.noteMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Mo_Note.mat");
        mo.sparkleMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Mo_Sparkle.mat");
        mo.cloudMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Mo_Cloud.mat");
        mo.bubbleMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Mo_Bubble.mat");
        mo.ApplyDefaults();
        EditorUtility.SetDirty(mo);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
