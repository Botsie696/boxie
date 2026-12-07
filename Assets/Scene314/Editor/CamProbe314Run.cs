using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Play-mode camera A/B test for scene 3.14 (the bot plays): a list of jobs "level + mode", each recorded by CamProbe314
/// for `seconds` of live play at timeScale 1 (a death or a door restarts the same level), summaries appended to `file`.
///   CamProbe314Run.Run("2D,2M,8D,8M", 60, "C:/.../cam.txt")     CamProbe314Run.Busy
/// D = the scene's mode D (rail), M = mode M (preview). The file ends with "END" when the queue is done.
/// </summary>
public static class CamProbe314Run
{
    public static bool Busy { get; private set; }

    struct Job { public int level; public bool modeM; public char mode; public int diff; public float secs; public string Name => level + mode.ToString() + (diff > 0 ? "_" + "AEMHU"[diff] : ""); }
    static readonly Queue<Job> jobs = new Queue<Job>();
    static Job cur;
    static CamProbe314 probe;
    static int state, startCp, restarts;
    static double tState, tJob;
    static string outFile;
    static System.Text.StringBuilder cornerCsv = new System.Text.StringBuilder();   // every job's corners (CamProbe314.CornerCsv), written as <file>_corners.csv

    public static void Run(string spec, float seconds, string file)
    {
        if (!Application.isPlaying) { Debug.LogError("[CamProbe314] enter Play in 3.14 first"); return; }
        jobs.Clear();
        foreach (string part in spec.Split(','))
        {
            string t = part.Trim();
            if (t.Length < 2) continue;
            // "12M", "12K:H" (mode D / M / K, optional difficulty E / M / H / U set before the job)
            int colon = t.IndexOf(':'); string lm = colon > 0 ? t.Substring(0, colon) : t;
            char md = char.ToUpperInvariant(lm[lm.Length - 1]);
            int df = colon > 0 ? "AEMHU".IndexOf(char.ToUpperInvariant(t[colon + 1])) : 0;
            jobs.Enqueue(new Job { level = int.Parse(lm.Substring(0, lm.Length - 1)), modeM = md != 'D', mode = md, diff = Mathf.Max(0, df), secs = seconds });
        }
        outFile = file;
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(outFile, "CamProbe314 " + System.DateTime.Now + "  jobs " + spec + "\n");
        cornerCsv = new System.Text.StringBuilder();
        Busy = true; state = 0;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        if (!AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        Time.timeScale = 1f;
    }

    static readonly System.Reflection.FieldInfo PauseStateF = typeof(PauseController).GetField("state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    static readonly System.Reflection.MethodInfo PauseContinueM = typeof(PauseController).GetMethod("Continue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    /// <summary>True if the game was paused and has been told to continue.</summary>
    public static bool Unpause()
    {
        var pc = Object.FindFirstObjectByType<PauseController>();
        if (pc == null || PauseStateF == null || PauseContinueM == null) return false;
        if (PauseStateF.GetValue(pc).ToString() != "Paused") return false;
        PauseContinueM.Invoke(pc, null);
        return true;
    }

    // the per-frame trace of the job just finished, next to the summary: <file>_<level><D/M>.csv
    static void WriteCsv()
    {
        if (probe == null || probe.Csv == null || outFile == null) return;
        string p = Path.Combine(Path.GetDirectoryName(outFile), Path.GetFileNameWithoutExtension(outFile) + "_" + cur.Name + ".csv");
        File.WriteAllText(p, probe.Csv.ToString());
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(outFile), Path.GetFileNameWithoutExtension(outFile) + "_corners.csv"), cornerCsv.ToString());
    }

    static void Done(string why)
    {
        EditorApplication.update -= Tick;
        if (probe != null) { probe.recording = false; Object.Destroy(probe); probe = null; }
        Busy = false;
        if (outFile != null) File.AppendAllText(outFile, "END " + why + "\n");
        Debug.Log("[CamProbe314] " + why);
    }

    static void Tick()
    {
        if (!Application.isPlaying) { Done("play ended"); return; }
        var rig = Object.FindFirstObjectByType<CameraParentRotator>();
        var g = Object.FindFirstObjectByType<DynamicPathGenerator>();
        var r = Object.FindFirstObjectByType<CubeRailRunner>();
        if (rig == null || g == null || r == null) return;
        double now = EditorApplication.timeSinceStartup;
        // the game pauses on focus loss (PauseController) and the editor is not focused while a tool drives it:
        // continue through the game's own path (3-2-1 countdown) and let the job settle again
        if (Unpause())
        {
            if (state == 2) { probe.recording = false; state = 1; }
            tState = now;
            return;
        }
        if (Time.timeScale < 0.9f && state == 1) tState = now;   // countdown still easing in
        if (state != 0 && now - tJob > cur.secs * 5 + 90)
        {
            if (probe != null) { probe.recording = false; File.AppendAllText(outFile, probe.Summary("job " + cur.Name + " (TIMED OUT, restarts " + restarts + ")")); }
            state = 0;
            return;
        }
        switch (state)
        {
            case 0:
                if (jobs.Count == 0) { Done("all done"); return; }
                cur = jobs.Dequeue(); restarts = 0; tJob = now;
                if (cur.diff > 0) DifficultySettings312.Mode = (DifficultyMode312)cur.diff;
                rig.SetModeM(cur.modeM);
                rig.SendMessage("SetModeK315", cur.mode == 'K', SendMessageOptions.DontRequireReceiver);   // 3.15 mode K (no receiver = M)
                if (cur.modeM && rig.ModeMProfile == null) File.AppendAllText(outFile, "!! no CameraModeMProfile on the rig - M runs as D\n");
                if (probe != null) Object.Destroy(probe);
                probe = rig.gameObject.AddComponent<CamProbe314>();
                probe.Csv = new System.Text.StringBuilder();
                probe.CornerCsv = cornerCsv; probe.Tag = cur.Name;
                NeonShot.Go(cur.level);
                state = 1; tState = now;
                break;
            case 1:   // settle after the (re)start
                if (now - tState > 3.0 && r.IsRunning && !r.IsGameOver) { startCp = g.Checkpoint; probe.Restarted(); probe.recording = true; state = 2; tState = now; }
                else if (now - tState > 20.0) { NeonShot.Go(cur.level); tState = now; }
                break;
            case 2:
                if (r.IsGameOver || g.Checkpoint != startCp)
                {
                    probe.recording = false; restarts++;
                    NeonShot.Go(cur.level);
                    state = 1; tState = now;
                    break;
                }
                if (probe.LiveSeconds >= cur.secs || now - tJob > cur.secs * 5 + 90)
                {
                    probe.recording = false;
                    string label = "job " + cur.Name + " (restarts " + restarts + ")";
                    File.AppendAllText(outFile, probe.Summary(label));
                    WriteCsv();
                    state = 0;
                }
                break;
        }
    }
}
