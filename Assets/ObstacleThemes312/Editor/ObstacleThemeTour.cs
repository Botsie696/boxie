using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Play-mode check of the 3.12 themed / rotating obstacles (scene 3.12, the bot plays): for each level given, jump to it
/// (NeonShot.Go), run at x timeScale until the runner is ON an obstacle leg, then grab two frames of the game camera a
/// second apart (the rotating arms move between them) and log what the leg holds. Report: outDir/tour.txt.
///   ObstacleThemeTour.Run(outDir, 3, 4, 5 ...)       ObstacleThemeTour.Busy   ObstacleThemeTour.Stop()
/// </summary>
public static class ObstacleThemeTour
{
    static int[] levels;
    static int li, state, startSerial, deaths;
    static double t0;
    static string dir;
    static StringBuilder log;
    public static bool Busy { get; private set; }
    public static float speedUp = 3f;
    public static int shotW = 540, shotH = 1170;

    public static void Run(string outDir, params int[] lv)
    {
        if (!Application.isPlaying) { Debug.LogError("[ObstacleThemeTour] enter Play mode in 3.12 first."); return; }
        dir = outDir; levels = lv; li = 0; log = new StringBuilder(); deaths = 0;
        Directory.CreateDirectory(dir);
        Busy = true;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        Begin();
    }

    public static void Stop() { Finish("stopped"); }

    static void Begin()
    {
        NeonShot.Go(levels[li]);
        var g = Object.FindFirstObjectByType<DynamicPathGenerator>();
        startSerial = g != null && g.PlayerSegment != null ? g.PlayerSegment.serial : -1;
        state = 1;
        t0 = EditorApplication.timeSinceStartup;
        Time.timeScale = speedUp;
    }

    static void Next()
    {
        li++;
        if (li >= levels.Length) { Finish("done"); return; }
        Begin();
    }

    static void Finish(string why)
    {
        EditorApplication.update -= Tick;
        if (Application.isPlaying) Time.timeScale = 1f;
        Busy = false;
        if (log != null && dir != null)
        {
            log.Append("END ").Append(why).Append(" deaths ").Append(deaths).Append('\n');
            File.WriteAllText(Path.Combine(dir, "tour.txt"), log.ToString());
        }
    }

    static void Tick()
    {
        if (!Application.isPlaying) { Finish("play ended"); return; }
        var g = Object.FindFirstObjectByType<DynamicPathGenerator>();
        var r = Object.FindFirstObjectByType<CubeRailRunner>();
        if (g == null || r == null) return;
        double now = EditorApplication.timeSinceStartup;
        int L = levels[li];
        if (r.IsGameOver)
        {
            deaths++;
            var ps0 = g.PlayerSegment;
            log.Append("L").Append(L).Append(" GAME OVER on leg ").Append(ps0 != null ? ps0.serial : -1)
               .Append(ps0 != null && !string.IsNullOrEmpty(ps0.designLabel) ? " (obstacle leg: " + ps0.designLabel + ")" : "").Append('\n');
            Next();
            return;
        }
        var ps = g.PlayerSegment;
        switch (state)
        {
            case 1:
                if (now - t0 > 1.0 && ps != null && ps.serial != startSerial && !string.IsNullOrEmpty(ps.designLabel))
                {
                    state = 2; t0 = now; Time.timeScale = 1f;
                    int themed = 0, spins = 0, slides = 0;
                    foreach (GameObject c in ps.cubes)
                        if (c != null) foreach (Transform t in c.GetComponentsInChildren<Transform>(true)) if (t.name == "ThemeBody") themed++;
                    foreach (ObstacleLegHazard h in ObstacleLegHazard.Active)
                        if (h.seg == ps) { if (h.spinRoot != null) spins++; if (h.pattern.approach > 0f) slides++; }
                    log.Append("L").Append(L).Append(" leg ").Append(ps.serial).Append(" '").Append(ps.designLabel).Append("' themed bodies ")
                       .Append(themed).Append(", rotating ").Append(spins).Append(", sliding ").Append(slides)
                       .Append(", designs mask ").Append(System.Convert.ToString(ps.designMask311, 2)).Append('\n');
                }
                else if (now - t0 > 150) { log.Append("L").Append(L).Append(" no obstacle leg within 150 s\n"); Next(); }
                break;
            case 2:
                if (now - t0 > 0.8) { Shot("a"); state = 3; t0 = now; }
                break;
            case 3:
                if (now - t0 > 1.0) { Shot("b"); Next(); }
                break;
        }
    }

    /// <summary>Tiles dir/L{n}{tag}.png (in the order given) into one contact sheet, cells cellW wide.</summary>
    public static string Sheet(string outDir, string tag, int cellW, int cols, params int[] lv)
    {
        var cells = new System.Collections.Generic.List<Texture2D>();
        foreach (int n in lv)
        {
            string p = Path.Combine(outDir, "L" + n + tag + ".png");
            if (!File.Exists(p)) continue;
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(p));
            cells.Add(t);
        }
        if (cells.Count == 0) return "no shots";
        int cellH = Mathf.RoundToInt(cellW * (float)cells[0].height / cells[0].width);
        int rows = (cells.Count + cols - 1) / cols;
        var rt = RenderTexture.GetTemporary(cellW, cellH, 0, RenderTextureFormat.ARGB32);
        var sheet = new Texture2D(cellW * cols, cellH * rows, TextureFormat.RGB24, false);
        var px = new Color32[sheet.width * sheet.height];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(20, 20, 24, 255);
        sheet.SetPixels32(px);
        var cell = new Texture2D(cellW, cellH, TextureFormat.RGB24, false);
        for (int i = 0; i < cells.Count; i++)
        {
            Graphics.Blit(cells[i], rt);
            RenderTexture.active = rt;
            cell.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
            cell.Apply();
            RenderTexture.active = null;
            int cx = (i % cols) * cellW, cy = (rows - 1 - i / cols) * cellH;
            sheet.SetPixels(cx, cy, cellW, cellH, cell.GetPixels());
            Object.DestroyImmediate(cells[i]);
        }
        sheet.Apply();
        RenderTexture.ReleaseTemporary(rt);
        string outPath = Path.Combine(outDir, "sheet_" + tag + "_" + lv[0] + ".png");
        File.WriteAllBytes(outPath, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        Object.DestroyImmediate(cell);
        return outPath;
    }

    static void Shot(string tag)
    {
        try { NeonShot.Snap(Path.Combine(dir, "L" + levels[li] + tag + ".png"), shotW, shotH); }
        catch (System.Exception e) { log.Append("snap failed: ").Append(e.Message).Append('\n'); }
    }
}
