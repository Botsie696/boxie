#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// LEVEL 1 STUDY (editor only): Tools/Scene 3.12/Level 1 Study while playing the game scene (3.12 or 3.14).
/// Plays several brand-new players in a row with the learner bot (AutoPlayer.learner: screen-half taps, reaction and
/// mistakes that shrink with practice), each from a fresh install's Auto state kept in memory (Difficulty312.UseSandbox:
/// the editor's saves are left alone), from level 1, for `runsPerPlayer` runs. Logs what a newcomer meets: every level-1
/// leg (seconds, taps), where and why each run ends, the D each level was laid with, the placement after the first
/// level-1 clear, and the camera (where the runner sits on screen, how many corners / seconds of track are visible
/// ahead). Report: Logs/L1Study312.txt. With baseline on, a first pass plays the old Auto (D 4, no learner level).
/// </summary>
public static class L1StudyMenu
{
    [MenuItem("Tools/Scene 3.12/Level 1 Study (new players)")]
    public static void Run()
    {
        if (!EditorApplication.isPlaying) { Debug.LogWarning("[L1Study] enter play mode first"); return; }
        if (Object.FindFirstObjectByType<L1Study312>() != null) { Debug.LogWarning("[L1Study] already running"); return; }
        new GameObject("L1Study312").AddComponent<L1Study312>();
    }
}

public class L1Study312 : MonoBehaviour
{
    public AutoPlayer.LearnerKind[] players = { AutoPlayer.LearnerKind.Novice, AutoPlayer.LearnerKind.Slow, AutoPlayer.LearnerKind.Quick, AutoPlayer.LearnerKind.Expert };
    public int runsPerPlayer = 6;
    [Tooltip("Also play each player once more with the old Auto (new player D 4, no learner level, no placement) first.")]
    public bool baseline = true;
    public float speed = 3f;
    [Tooltip("A run still alive after this many game seconds is ended (and counts as a long run).")]
    public float maxRunSeconds = 240f;
    public static string Report = "Logs/L1Study312.txt";

    DynamicPathGenerator gen;
    CubeRailRunner runner;
    CheckpointRunController crc;
    Difficulty312 d312;
    readonly StringBuilder sb = new StringBuilder();
    static readonly PropertyInfo DiamondsP = typeof(DynamicPathGenerator).GetProperty("Diamonds");

    // camera samples (level 1 only)
    readonly List<float> camY = new List<float>(), camX = new List<float>(), aheadSec = new List<float>(), cubePx = new List<float>();
    readonly List<int> aheadCorners = new List<int>();
    float nextCamSample;
    // level legs as played (current run)
    readonly List<string> legLog = new List<string>();
    readonly Dictionary<int, float> levelD = new Dictionary<int, float>();
    bool logLegs;

    void Line(string s) { sb.AppendLine(s); }

    IEnumerator Start()
    {
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner = FindFirstObjectByType<CubeRailRunner>();
        crc = FindFirstObjectByType<CheckpointRunController>();
        d312 = Difficulty312.Instance;
        if (gen == null || runner == null || crc == null || d312 == null || SkillProfile311.Instance == null)
        {
            Debug.LogWarning("[L1Study] needs the 3.12 game scene (generator, runner, run controller, Difficulty312, SkillProfile311)");
            Destroy(gameObject); yield break;
        }
        var prevMode = DifficultySettings312.Mode;
        DifficultySettings312.Mode = DifficultyMode312.Auto;
        TimeScaleMixer.KeepPhysicsStep = true;
        TimeScaleMixer.Set(TimeScaleMixer.Source.Debug, speed);
        if (AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        SkillProfile311.Instance.LegDone += OnLeg;
        Line($"[L1Study] {System.DateTime.Now:yyyy-MM-dd HH:mm}  scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}  " +
             $"game view {Screen.width}x{Screen.height}  speed x{speed}");

        var T = d312.tuning;
        float keepNew = T.newPlayerLevel; bool keepOn = T.learnerLevelOn;
        var passes = new List<(bool old, AutoPlayer.LearnerKind kind)>();
        foreach (var k in players) { if (baseline) passes.Add((true, k)); passes.Add((false, k)); }
        bool firstNew = true;
        foreach (var pass in passes)
        {
            T.newPlayerLevel = pass.old ? 4f : keepNew;
            T.learnerLevelOn = !pass.old;
            yield return PlayPlayer(pass.kind, pass.old, firstNew && !pass.old);
            if (!pass.old) firstNew = false;
        }
        T.newPlayerLevel = keepNew; T.learnerLevelOn = keepOn;

        SkillProfile311.Instance.LegDone -= OnLeg;
        TimeScaleMixer.Set(TimeScaleMixer.Source.Debug, 1f);
        TimeScaleMixer.KeepPhysicsStep = false;
        DifficultySettings312.Mode = prevMode;
        var bot = runner.GetComponent<AutoPlayer>();
        if (bot != null) Destroy(bot);
        System.IO.Directory.CreateDirectory("Logs");
        System.IO.File.WriteAllText(Report, sb.ToString());
        Debug.Log("[L1Study] done -> " + Report + " (the sandbox stays until play mode ends: stop play before playing for real)");
        Destroy(gameObject);
    }

    IEnumerator PlayPlayer(AutoPlayer.LearnerKind kind, bool old, bool camera)
    {
        d312.UseSandbox();
        AutoPlayer.ResetLearner(20);
        var bot = runner.GetComponent<AutoPlayer>();
        if (bot != null) Destroy(bot);
        yield return null;
        bot = runner.gameObject.AddComponent<AutoPlayer>();
        bot.learner = true; bot.learnerKind = kind; bot.humanBot = true; bot.report = false;
        bot.learnerSeed = 1000 + (int)kind * 17 + (old ? 5 : 0);
        Line("");
        Line($"=== {kind} {(old ? "(OLD Auto: new player D 4, no learner level)" : "(NEW: learner level 1 + placement)")}  " +
             $"reaction now {bot.LearnerRtMean:0.00}s ===");

        int reached = 1;
        for (int run = 1; run <= runsPerPlayer; run++)
        {
            DiamondsP?.GetSetMethod(true)?.Invoke(gen, new object[] { 0 });   // no revive offers: every death ends the run
            if (run == 1) crc.RestartAt(1); else runner.Restart();
            float until = Time.realtimeSinceStartup + 30f;
            while (!runner.IsRunning && Time.realtimeSinceStartup < until) yield return null;
            if (!runner.IsRunning) { Line("  could not start a run"); yield break; }
            int startCp = crc.StartCheckpoint;
            levelD.Clear(); legLog.Clear();
            logLegs = run == 1 || (startCp == 1 && run <= 3);
            float t0 = Time.time, rt0 = bot.LearnerRtMean;
            int c0 = AutoPlayer.LStatCorners, w0 = AutoPlayer.LStatWrong + AutoPlayer.LStatHalfMiss + AutoPlayer.LStatStray,
                m0 = AutoPlayer.LStatMapMismatch, f0 = AutoPlayer.LStatFixes;
            levelD[startCp] = d312.AppliedLevel;
            bool learnerRun = d312.LearnerRun;
            float placedAt = -1f;
            System.Action<float, float, float, int> onPlaced = (d, tap, clean, att) => placedAt = d;
            d312.Placed += onPlaced;
            int lastPortals = gen.PortalsTaken;
            while (runner.IsRunning || (!runner.IsGameOver && Time.time - t0 < 2f))
            {
                int cp = startCp + gen.PortalsTaken;
                if (!levelD.ContainsKey(cp) && gen.PortalsTaken != lastPortals) { levelD[cp] = d312.AppliedLevel; lastPortals = gen.PortalsTaken; }
                if (camera && cp == 1 && Time.time >= nextCamSample) { nextCamSample = Time.time + 0.5f; SampleCamera(); }
                if (Time.time - t0 > maxRunSeconds) { runner.HitObstacle(); break; }
                yield return null;
            }
            float until2 = Time.realtimeSinceStartup + 5f;
            while (!runner.IsGameOver && Time.realtimeSinceStartup < until2) yield return null;
            d312.Placed -= onPlaced;
            var seg = gen.PlayerSegment;
            int level = startCp + gen.PortalsTaken;
            reached = Mathf.Max(reached, level);
            string where = seg != null ? $"leg {seg.cyclePos} of level {seg.cycle + 1} (taps {seg.taps}, {seg.seconds:0.00}s{(seg.portalRole == 3 ? ", obstacle leg" : "")}{(seg.boost ? ", boost" : "")})" : "?";
            var dl = new StringBuilder();
            foreach (var kv in levelD) dl.Append($" L{kv.Key}@{kv.Value:0.0}");
            int corners = AutoPlayer.LStatCorners - c0;
            int mistakes = AutoPlayer.LStatWrong + AutoPlayer.LStatHalfMiss + AutoPlayer.LStatStray - w0;
            Line($" run {run}: from L{startCp}{(learnerRun ? " (learner)" : "")}  {Time.time - t0,5:0}s  died in L{level}, {where} - {runner.LastDeathCause}" +
                 $" | D{dl} | corners {corners}, mistakes {mistakes}, fixes {AutoPlayer.LStatFixes - f0}, map-mismatch {AutoPlayer.LStatMapMismatch - m0}" +
                 $" | reaction {rt0:0.00}->{bot.LearnerRtMean:0.00}s | skill {d312.Skill:0.0}" +
                 (placedAt >= 0f ? $" | PLACED at D {placedAt:0.0} (first tap {d312.Auto.S.placeFirstTap:0.00}s, clean {d312.Auto.S.placeClean:0.00}, attempts {d312.Auto.S.placeAttempts})" : ""));
            if (logLegs && legLog.Count > 0) Line("   level-1 legs (pos:seconds/taps/result): " + string.Join(" ", legLog));
            yield return new WaitForSecondsRealtime(1.2f);
        }
        Line($" -> reached level {reached}; Auto offset {d312.Auto.S.offset:0.00}, level-1 attempts {d312.Auto.S.levelAttempts[1]} clears {d312.Auto.S.levelClears[1]}");
        if (camera) CameraSummary();
    }

    void OnLeg(DynamicPathGenerator.Segment s, float result)
    {
        if (!logLegs || s == null || s.cycle != 0) return;
        legLog.Add($"{s.cyclePos}:{s.seconds:0.00}/{s.taps}{(result < 0.99f ? (result > 0f ? "/close" : "/MISS") : "")}{(s.portalRole != 0 ? "/door" : "")}");
    }

    void SampleCamera()
    {
        var cam = Camera.main;
        if (cam == null || runner.IsGameOver) return;
        Vector3 rp = runner.transform.position;
        Vector3 v = cam.WorldToViewportPoint(rp);
        camX.Add(v.x); camY.Add(v.y);
        float size = gen.cubeSize > 0f ? gen.cubeSize : 1f;
        cubePx.Add((cam.WorldToScreenPoint(rp + cam.transform.right * size) - cam.WorldToScreenPoint(rp)).magnitude);
        var corners = gen.GetUpcomingCorners(6);
        float dist = 0f; Vector3 from = rp; int seen = 0; float secs = 0f;
        float speedNow = Mathf.Max(0.1f, runner.forwardSpeed);
        foreach (var c in corners)
        {
            dist += Vector3.Distance(from, c.position); from = c.position;
            Vector3 cv = cam.WorldToViewportPoint(c.position);
            if (cv.z <= 0f || cv.x < 0f || cv.x > 1f || cv.y < 0f || cv.y > 1f) break;
            seen++; secs = dist / speedNow;
        }
        aheadCorners.Add(seen); aheadSec.Add(secs);
    }

    static float Med(List<float> a) { if (a.Count == 0) return -1f; var b = new List<float>(a); b.Sort(); return b[b.Count / 2]; }
    static float Pct(List<float> a, float p) { if (a.Count == 0) return -1f; var b = new List<float>(a); b.Sort(); return b[Mathf.Clamp(Mathf.RoundToInt(p * (b.Count - 1)), 0, b.Count - 1)]; }

    void CameraSummary()
    {
        var ac = new List<float>(); foreach (int n in aheadCorners) ac.Add(n);
        int none = 0; foreach (int n in aheadCorners) if (n == 0) none++;
        Line($" camera in level 1 ({camY.Count} samples, game view {Screen.width}x{Screen.height}): runner at screen x {Med(camX):0.00} y {Med(camY):0.00} " +
             $"(0 = bottom); corners visible ahead median {Med(ac):0} (min {Pct(ac, 0f):0}); track visible ahead median {Med(aheadSec):0.00}s " +
             $"(10th pct {Pct(aheadSec, 0.1f):0.00}s); next corner off screen in {none * 100f / Mathf.Max(1, aheadCorners.Count):0}% of samples; " +
             $"cube {Med(cubePx):0} px on this view (x{1170f / Mathf.Max(1, Screen.width):0.0} on a 1170-px-wide phone)");
    }
}
#endif
