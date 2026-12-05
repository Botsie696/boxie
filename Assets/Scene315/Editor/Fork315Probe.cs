#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 3.15 branches - play-mode checks (editor only). In Play in scene 3.15:
///   Fork315Probe.Check()  one report of the live path: every waiting fork's two branches, their nearest gap to each other
///                         and to all other track (must stay above pathClearance), cube counts, and the fading legs.
///   Fork315Probe.Watch(seconds, file)  keeps checking every 0.25 s while the bot plays and writes a summary to `file`:
///                         forks laid / main taken / other taken, the closest the branches ever came, deaths.
/// </summary>
public static class Fork315Probe
{
    static readonly System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

    [MenuItem("Tools/Scene 3.15/Fork Check (play)")]
    public static void CheckMenu() => Debug.Log(Check());

    public static string Check()
    {
        var gen = Object.FindFirstObjectByType<DynamicPathGenerator>();
        if (gen == null || !Application.isPlaying) return "[Fork315Probe] enter Play in 3.15 first";
        var main = (List<DynamicPathGenerator.Segment>)typeof(DynamicPathGenerator).GetField("forkMain", F).GetValue(gen);
        var other = (List<DynamicPathGenerator.Segment>)typeof(DynamicPathGenerator).GetField("forkOther", F).GetValue(gen);
        var all = (List<DynamicPathGenerator.Segment>)typeof(DynamicPathGenerator).GetField("allSegments", F).GetValue(gen);
        var sb = new StringBuilder();
        sb.Append($"[Fork315Probe] forksOn={gen.ForksOn} waiting={gen.ForkWaiting} laid={gen.ForksLaid} otherTaken={gen.ForkOtherTaken} score={gen.Score} legs={all.Count}");
        if (main.Count > 0 && other.Count > 0)
        {
            float gapBranches = MinGap(main, other, true);
            float gapOld = MinGapToTrack(other, all, main);
            sb.Append($"\n  fork at leg {main[0].serial}: main {Len(main)} / other {Len(other)}; branch gap {gapBranches:0.0} (corner pair excluded), other-to-old-track gap {gapOld:0.0}, clearance {gen.pathClearance}");
        }
        return sb.ToString();
    }

    static string Len(List<DynamicPathGenerator.Segment> legs)
    {
        var sb = new StringBuilder();
        foreach (var s in legs) sb.Append(s.cubes.Count).Append(' ');
        return sb.ToString().Trim();
    }

    // Nearest cube-to-cube distance (Chebyshev, in cubes) between two branches, skipping the first leg pair's first
    // cubes (they sit diagonally at the shared corner by design).
    static float MinGap(List<DynamicPathGenerator.Segment> a, List<DynamicPathGenerator.Segment> b, bool skipCorner)
    {
        float best = float.MaxValue;
        for (int i = 0; i < a.Count; i++)
            for (int ci = 0; ci < a[i].cubes.Count; ci++)
            {
                if (a[i].cubes[ci] == null) continue;
                Vector3 p = a[i].cubes[ci].transform.position;
                for (int j = 0; j < b.Count; j++)
                    for (int cj = 0; cj < b[j].cubes.Count; cj++)
                    {
                        if (b[j].cubes[cj] == null) continue;
                        if (skipCorner && i == 0 && j == 0 && ci < 4 && cj < 4) continue;
                        Vector3 d = b[j].cubes[cj].transform.position - p;
                        best = Mathf.Min(best, Mathf.Max(Mathf.Abs(d.x), Mathf.Max(Mathf.Abs(d.y), Mathf.Abs(d.z))));
                    }
            }
        return best;
    }

    // Other branch vs every older leg (not the approach leg's last stretch, not the main branch: measured above).
    static float MinGapToTrack(List<DynamicPathGenerator.Segment> other, List<DynamicPathGenerator.Segment> all, List<DynamicPathGenerator.Segment> main)
    {
        float best = float.MaxValue;
        int approach = all.IndexOf(main[0]) - 1;
        for (int s = 0; s < all.Count; s++)
        {
            if (main.Contains(all[s]) || s == approach) continue;
            var one = new List<DynamicPathGenerator.Segment> { all[s] };
            best = Mathf.Min(best, MinGap(other, one, false));
        }
        return best;
    }

    // ------------------------------------------------------------------ watch (bot plays)

    class Watcher : MonoBehaviour
    {
        public float until, next;
        public string file;
        public float minBranchGap = float.MaxValue, minOldGap = float.MaxValue;
        public int deaths, checks;
        public bool wasOver;
        readonly StringBuilder log = new StringBuilder();
        DynamicPathGenerator gen;
        CubeRailRunner runner;

        void Update()
        {
            if (gen == null) gen = FindFirstObjectByType<DynamicPathGenerator>();
            if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
            if (gen == null) return;
            if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 0.25f;
                var main = (List<DynamicPathGenerator.Segment>)typeof(DynamicPathGenerator).GetField("forkMain", F).GetValue(gen);
                var other = (List<DynamicPathGenerator.Segment>)typeof(DynamicPathGenerator).GetField("forkOther", F).GetValue(gen);
                var all = (List<DynamicPathGenerator.Segment>)typeof(DynamicPathGenerator).GetField("allSegments", F).GetValue(gen);
                if (main.Count > 0 && other.Count > 0)
                {
                    checks++;
                    minBranchGap = Mathf.Min(minBranchGap, MinGap(main, other, true));
                    minOldGap = Mathf.Min(minOldGap, MinGapToTrack(other, all, main));
                }
            }
            bool over = runner != null && runner.IsGameOver;
            if (over && !wasOver) { deaths++; log.AppendLine($"t={Time.time:0.0} death at score {gen.Score} cause={runner.LastDeathCause} forkWaiting={gen.ForkWaiting}"); }
            wasOver = over;
            if (Time.unscaledTime >= until) Finish();
        }

        void Finish()
        {
            string s = $"[Fork315Probe] forks laid {gen.ForksLaid}, other taken {gen.ForkOtherTaken}, deaths {deaths}, score {gen.Score}, " +
                       $"checks {checks}, closest branch gap {(minBranchGap < 1e6f ? minBranchGap.ToString("0.0") : "-")}, " +
                       $"closest other-to-track gap {(minOldGap < 1e6f ? minOldGap.ToString("0.0") : "-")} (clearance {gen.pathClearance})\n" + log;
            Debug.Log(s);
            if (!string.IsNullOrEmpty(file)) File.WriteAllText(file, s);
            Destroy(gameObject);
        }
    }

    // ------------------------------------------------------------------ forks vs slow motion (bot plays)

    class SlowWatcher : MonoBehaviour
    {
        public float until;
        public string file;
        public int startAt;
        public readonly StringBuilder log = new StringBuilder();
        int lastSerial = -999, lastSlowSerial = -999, lastForkSerial = -999, forks, bad, slowLegs;
        float minTs = 9f, overAt = -1f;
        bool lastFork, lastSlow;
        DynamicPathGenerator gen;
        CheckpointRunController ctl;

        void Update()
        {
            if (gen == null) gen = FindFirstObjectByType<DynamicPathGenerator>();
            if (ctl == null) ctl = FindFirstObjectByType<CheckpointRunController>();
            if (gen == null || gen.player == null) return;
            if (Time.unscaledTime >= until) { Finish(); return; }
            var r = gen.player;
            if (r.IsGameOver)
            {
                if (overAt < 0f) { overAt = Time.unscaledTime; Flush(); log.AppendLine("  death"); lastSerial = -999; lastSlowSerial = -999; lastForkSerial = -999; }
                else if (Time.unscaledTime - overAt > 2.5f && ctl != null) { overAt = -1f; ctl.RestartAt(startAt); }
                return;
            }
            overAt = -1f;
            var s = gen.PlayerSegment;
            if (s == null) return;
            if (s.serial != lastSerial)
            {
                Flush();
                lastSerial = s.serial; minTs = 9f; lastFork = s.forkLeg; lastSlow = s.slowMo;
                int clear = gen.forkSlowMoClearLegs;
                if (s.slowMo)
                {
                    if (lastSlowSerial != s.serial - 1 && lastForkSerial > -999)   // a section's first leg
                    {
                        int g = s.serial - lastForkSerial;
                        if (g <= clear) { bad++; log.AppendLine($"  !! slow-mo starts at leg {s.serial}, {g} legs after fork leg {lastForkSerial}"); }
                        else if (g <= clear + 4) log.AppendLine($"  slow-mo starts at leg {s.serial}, {g} legs after fork leg {lastForkSerial}");
                    }
                    lastSlowSerial = s.serial;
                }
                if (s.forkLeg)
                {
                    if (lastForkSerial != s.serial - 1 && lastSlowSerial > -999)    // a fork's first leg
                    {
                        int gap = s.serial - lastSlowSerial;
                        if (gap <= clear) { bad++; log.AppendLine($"  !! fork leg {s.serial} only {gap} legs after slow-mo leg {lastSlowSerial}"); }
                        else if (gap <= clear + 4) log.AppendLine($"  fork leg {s.serial} is {gap} legs after slow-mo leg {lastSlowSerial}");
                    }
                    lastForkSerial = s.serial;
                }
            }
            if (r.IsRunning && Time.timeScale > 0.001f) minTs = Mathf.Min(minTs, Time.timeScale);   // 0 = the start countdown, not slow-mo
        }

        void Flush()
        {
            if (lastSerial == -999) return;
            if (lastFork) forks++;
            if (lastSlow) slowLegs++;
            if (lastFork || lastSlow)
                log.AppendLine($"  leg {lastSerial}{(lastFork ? " FORK" : "")}{(lastSlow ? " SLOW" : "")} min timeScale {minTs:0.00}");
            if (lastFork && minTs < 0.97f) { bad++; log.AppendLine($"  !! fork leg {lastSerial} ran slowed (x{minTs:0.00})"); }
            lastSerial = -999;
        }

        void Finish()
        {
            Flush();
            string s = $"[Fork315Probe] slow-mo watch: fork legs run {forks}, slow-mo legs run {slowLegs}, problems {bad}\n" + log;
            Debug.Log(s);
            if (!string.IsNullOrEmpty(file)) File.WriteAllText(file, s);
            Destroy(gameObject);
        }
    }

    /// <summary>Bot plays from level `startAt` (restarting there on each death) for `seconds`; logs every fork / slow-mo
    /// leg with the lowest time scale on it, and flags a fork leg run slowed or within 4 legs after slow motion.</summary>
    public static void SlowWatch(float seconds, string file, int startAt)
    {
        if (!Application.isPlaying) { Debug.LogError("[Fork315Probe] enter Play in 3.15 first"); return; }
        var go = new GameObject("Fork315SlowWatch");
        DontDestroyOnLoad(go);
        var w = go.AddComponent<SlowWatcher>();
        w.until = Time.unscaledTime + seconds;
        w.file = file;
        w.startAt = startAt;
        // the editor losing focus would pause the run (PauseController) and stall the bot: off for this play session
        foreach (var pc in Object.FindObjectsByType<PauseController>(FindObjectsSortMode.None)) pc.enabled = false;
        var ctl = Object.FindFirstObjectByType<CheckpointRunController>();
        if (ctl != null) ctl.RestartAt(startAt);
    }

    static void DontDestroyOnLoad(GameObject go) => Object.DontDestroyOnLoad(go);

    /// <summary>Checks the forks while the game runs for `seconds` (start the bot first), then writes the summary.</summary>
    public static void Watch(float seconds, string file)
    {
        if (!Application.isPlaying) { Debug.LogError("[Fork315Probe] enter Play in 3.15 first"); return; }
        var go = new GameObject("Fork315Watch");
        var w = go.AddComponent<Watcher>();
        w.until = Time.unscaledTime + seconds;
        w.file = file;
    }
}
#endif
