using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Journey Menu > Bake Level Postcards (in Play mode): each level's own look for the journey map. For every level of
/// the menu's set (CheckpointSet_3_15 since 2026-12-04) it starts the game scene the menu launches (GameLaunchRequest.PlayScene,
/// 3.15 when it is in the build) at that level exactly as the menu does, lets the start settle, hides
/// every canvas, renders the real cameras at 1080 x 1920 (UICapture) into Temp/JourneyShots/postcards_raw, then cuts the
/// band around the run's start and softens it into Resources/JourneyPostcards/Level_NN.png (blurred a little, slightly
/// desaturated, feathered at top and bottom so neighbouring bands cross-fade on the map).
/// The bake runs on a throwaway save with every level open and its own journey keys; the real best score is put back.
/// Re-cut without capturing again: JourneyPostcardBaker.ProcessAll().
/// </summary>
public static class JourneyPostcardBaker
{
    public const string OutDir = "Assets/JourneyMenu/Resources/JourneyPostcards";
    const string SetPath = "Assets/ChicagoCheckpoint/CheckpointSet_3_15.asset";   // = the journey menu's set
    public static string RawDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/JourneyShots/postcards_raw"));
    static string RawPath(int level) => Path.Combine(RawDir, "Level_" + level.ToString("00") + ".png");

    public static bool Running { get; private set; }
    public static string Report = "";

    [Tooltip("The band of the 1080 x 1920 capture that is kept (fractions of its height, from the bottom).")]
    public static float bandCentre = 0.56f;
    public static int outW = 1024, outH = 416;   // = the map band (1080 x levelSpacing * artHeight)
    public static float settleSeconds = 2.4f;
    public static int blurRadius = 1;          // in output pixels
    public static float desaturate = 0.05f;

    [MenuItem("Tools/Journey Menu/Bake Level Postcards (in Play mode)")]
    public static void BakeMenu() => Bake(1, 0);

    /// <summary>Levels from..to (to 0 = the last). Play mode only.</summary>
    public static void Bake(int from, int to)
    {
        if (!Application.isPlaying) { Debug.LogError("[Postcards] enter Play mode (any scene) first."); return; }
        if (Running) { Debug.LogWarning("[Postcards] already running."); return; }
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(SetPath);
        if (set == null) { Debug.LogError("[Postcards] no " + SetPath); return; }
        int last = to > 0 ? Mathf.Min(to, set.Count) : set.Count;
        Directory.CreateDirectory(RawDir);
        Running = true;
        Report = "";

        SaveSystem.UseFile("journey_postcards.json");
        SaveSystem.Data.highestCheckpointUnlocked = set.Count;
        SaveSystem.MarkDirty();
        SaveSystem.Flush();
        JourneyProgress.Prefix = "JourneyBake.";
        string bestKey = "RunnerBest_" + GameLaunchRequest.GameScene;
        int keepBest = PlayerPrefs.GetInt(bestKey, 0);

        int level = Mathf.Max(1, from), phase = 0, frame0 = 0;
        double t0 = 0;
        Camera cam = null;
        RenderTexture rt = null;
        EditorApplication.CallbackFunction tick = null;
        void Finish()
        {
            EditorApplication.update -= tick;
            PlayerPrefs.SetInt(bestKey, keepBest);
            PlayerPrefs.Save();
            SaveSystem.UseFile(null);
            JourneyProgress.Prefix = "Journey.";
            Running = false;
            Debug.Log("[Postcards] done.\n" + Report);
        }
        tick = () =>
        {
            if (!Application.isPlaying) { Finish(); return; }
            double now = EditorApplication.timeSinceStartup;
            switch (phase)
            {
                case 0:   // start the level as a menu launch would
                    if (File.Exists(RawPath(level))) File.Delete(RawPath(level));
                    GameLaunchRequest.Set(level);
                    SceneManager.LoadScene(GameLaunchRequest.PlayScene);
                    t0 = now;
                    phase = 1;
                    break;
                case 1:   // let the start settle (legs rise, the look is in force), then point the game camera at a target
                    if (now - t0 < settleSeconds) return;
                    foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
                    HideTrackAndRunner();   // the world only: the map draws its own path
                    cam = GameCamera();
                    if (cam == null) { Report += "L" + level + ": no camera\n"; phase = 3; return; }
                    cam.cullingMask &= ~(1 << HiddenLayer);
                    rt = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32) { name = "PostcardRT", antiAliasing = 1 };
                    cam.targetTexture = rt;   // the normal render loop draws it (URP), exactly as the game does
                    frame0 = Time.frameCount;
                    t0 = now;
                    phase = 2;
                    break;
                case 2:   // two frames later: read it back, give the camera its screen again
                    if (Time.frameCount < frame0 + 2 && now - t0 < 5) return;
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    var shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    shot.Apply();
                    RenderTexture.active = prev;
                    if (cam != null) cam.targetTexture = null;
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    // named by the level the art was made for (StartLevelAB.ArtLevel: an inserted level keeps its disk
                    // index, e.g. Toy Kingdom = Level_20 while it plays at position 3)
                    int art = StartLevelAB.ArtLevel(level);
                    File.WriteAllBytes(RawPath(art), shot.EncodeToPNG());
                    Object.DestroyImmediate(shot);
                    Report += "L" + level + (art != level ? " (art " + art + ")" : "") + ": " + Process(art) + "\n";
                    phase = 3;
                    break;
                default:
                    level++;
                    if (level > last) { Finish(); AssetDatabase.Refresh(); return; }
                    phase = 0;
                    break;
            }
        };
        EditorApplication.update += tick;
    }

    /// <summary>A layer the capture camera leaves out (scripts like PathDepthShading switch leg renderers back on every
    /// frame, so the legs are moved out of sight rather than switched off).</summary>
    const int HiddenLayer = 31;

    /// <summary>Hides the laid legs (every segment's cubes, decoys, arches and what sits on them), the runner and its trail.</summary>
    static void HideTrackAndRunner()
    {
        var gen = Object.FindFirstObjectByType<DynamicPathGenerator>();
        if (gen != null)
        {
            for (int i = 0; i < 256; i++)
            {
                DynamicPathGenerator.Segment seg = gen.SegmentAt(i);
                if (seg == null) break;
                Hide(seg.cubes);
                Hide(seg.decoyCubes);
                Hide(seg.archObjects);
            }
            if (gen.firstCube != null) HideTree(gen.firstCube);
        }
        var runner = Object.FindFirstObjectByType<CubeRailRunner>();
        if (runner != null) HideTree(runner.transform);
        foreach (TrailRenderer t in Object.FindObjectsByType<TrailRenderer>(FindObjectsSortMode.None)) t.enabled = false;
    }

    static void Hide(System.Collections.Generic.List<GameObject> list)
    {
        if (list == null) return;
        foreach (GameObject g in list) if (g != null) HideTree(g.transform);
    }

    static void HideTree(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HiddenLayer;
    }

    /// <summary>The camera that draws the game to the screen (enabled, no target, the deepest).</summary>
    static Camera GameCamera()
    {
        Camera best = null;
        foreach (Camera c in Camera.allCameras)
            if (c.targetTexture == null && c.cullingMask != 0 && (best == null || c.depth > best.depth)) best = c;
        return best != null ? best : Camera.main;
    }

    /// <summary>Re-cuts every raw capture into its postcard (no Play mode needed).</summary>
    public static string ProcessAll()
    {
        var sb = new System.Text.StringBuilder();
        if (!Directory.Exists(RawDir)) return "no raw captures in " + RawDir;
        foreach (string f in Directory.GetFiles(RawDir, "Level_*.png"))
        {
            if (!int.TryParse(Path.GetFileNameWithoutExtension(f).Substring(6), out int level)) continue;
            sb.Append("L").Append(level).Append(": ").Append(Process(level)).Append('\n');
        }
        AssetDatabase.Refresh();
        return sb.ToString();
    }

    static string Process(int level)
    {
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!src.LoadImage(File.ReadAllBytes(RawPath(level)))) return "unreadable";
        int sw = src.width, sh = src.height;
        Color[] s = src.GetPixels();
        Object.DestroyImmediate(src);

        // the band: full width, the output's aspect, placed where the picture has the most going on (colour change from
        // row to row and along each row: the scenery, not the empty sky), nudged toward bandCentre
        float bandH = sw * (float)outH / outW;
        float y0 = BusiestBand(s, sw, sh, bandH);

        // sample (bilinear-ish nearest at this scale) into the output
        var o = new Color[outW * outH];
        for (int y = 0; y < outH; y++)
        {
            int sy = Mathf.Clamp(Mathf.RoundToInt(y0 + (y + 0.5f) / outH * bandH), 0, sh - 1);
            for (int x = 0; x < outW; x++)
            {
                int sx = Mathf.Clamp(Mathf.RoundToInt((x + 0.5f) / outW * sw), 0, sw - 1);
                o[y * outW + x] = s[sy * sw + sx];
            }
        }
        // soften: a separable box blur (two passes), so the map art stays calm behind the nodes
        if (blurRadius > 0) { o = BoxBlur(o, outW, outH, blurRadius, true); o = BoxBlur(o, outW, outH, blurRadius, false); }

        // a touch less saturated, and feathered at top and bottom (neighbouring levels cross-fade)
        for (int y = 0; y < outH; y++)
        {
            float t = (y + 0.5f) / outH;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.4f, t)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.6f, t));
            for (int x = 0; x < outW; x++)
            {
                Color c = o[y * outW + x];
                float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                c = Color.Lerp(c, new Color(g, g, g), desaturate);
                c.a = a;
                o[y * outW + x] = c;
            }
        }

        var tex = new Texture2D(outW, outH, TextureFormat.RGBA32, false);
        tex.SetPixels(o);
        tex.Apply();
        Directory.CreateDirectory(OutDir);
        string path = OutDir + "/Level_" + level.ToString("00") + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return path;
    }

    static float BusiestBand(Color[] s, int sw, int sh, float bandH)
    {
        // detail per row: summed luminance steps along the row and to the row above (sampled every 4 px)
        var row = new float[sh];
        for (int y = 1; y < sh; y++)
        {
            float d = 0f;
            for (int x = 4; x < sw; x += 4)
            {
                Color a = s[y * sw + x], b = s[y * sw + x - 4], c = s[(y - 1) * sw + x];
                float la = a.r * 0.3f + a.g * 0.59f + a.b * 0.11f;
                d += Mathf.Abs(la - (b.r * 0.3f + b.g * 0.59f + b.b * 0.11f)) + Mathf.Abs(la - (c.r * 0.3f + c.g * 0.59f + c.b * 0.11f));
            }
            row[y] = d;
        }
        int h = Mathf.RoundToInt(bandH);
        float best = -1f, bestY = sh * bandCentre - bandH * 0.5f, sum = 0f;
        for (int y = 0; y < h && y < sh; y++) sum += row[y];
        for (int y0 = 0; y0 + h <= sh; y0 += 1)
        {
            if (y0 > 0) sum += row[y0 + h - 1] - row[y0 - 1];
            float centre = (y0 + h * 0.5f) / sh;
            float score = sum * (1f - 0.6f * Mathf.Abs(centre - bandCentre));   // prefer the middle a little
            if (score > best) { best = score; bestY = y0; }
        }
        return Mathf.Clamp(bestY, 0f, sh - bandH);
    }

    static Color[] BoxBlur(Color[] c, int w, int h, int r, bool horizontal)
    {
        var o = new Color[c.Length];
        float inv = 1f / (2 * r + 1);
        for (int j = 0; j < (horizontal ? h : w); j++)
        {
            for (int i = 0; i < (horizontal ? w : h); i++)
            {
                Color sum = Color.clear;
                for (int k = -r; k <= r; k++)
                {
                    int ii = Mathf.Clamp(i + k, 0, (horizontal ? w : h) - 1);
                    sum += horizontal ? c[j * w + ii] : c[ii * w + j];
                }
                if (horizontal) o[j * w + i] = sum * inv; else o[i * w + j] = sum * inv;
            }
        }
        return o;
    }
}

/// <summary>Journey postcards import as clamped, un-mipped UI art with transparency (their feathered edges).</summary>
public class JourneyPostcardImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("/JourneyPostcards/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = 1024;
        ti.sRGBTexture = true;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.npotScale = TextureImporterNPOTScale.None;   // keep the band shape (a power-of-two stretch would crop its feathered edges)
    }
}
