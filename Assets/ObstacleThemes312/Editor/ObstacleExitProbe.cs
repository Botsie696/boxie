using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Play-mode probe of the camera hand-back at the END of a 3.12 obstacle leg (bot plays): jump to a level, run fast until
/// an obstacle leg, then at timeScale 1 log every ~0.08 s from the glide-back until 2.5 s into the next leg: chase weight,
/// ortho size, and the viewport place of the runner and of the next three corners (c1 = the obstacle leg's own exit
/// corner). Snaps frames at the hand-back moments. Report: outDir/exit.txt.
///   ObstacleExitProbe.Run(outDir, level, legsToProbe)    ObstacleExitProbe.Busy
/// </summary>
public static class ObstacleExitProbe
{
    public static bool Busy { get; private set; }
    static string dir; static StringBuilder log; static int level, want, done, state, obsSerial, shots;
    static double t0, lastSample, exitT;
    static readonly FieldInfo SegsF = typeof(DynamicPathGenerator).GetField("allSegments", BindingFlags.NonPublic | BindingFlags.Instance);

    public static void Run(string outDir, int lv, int legs = 2)
    {
        if (!Application.isPlaying) { Debug.LogError("[ObstacleExitProbe] play 3.12 first"); return; }
        dir = outDir; level = lv; want = legs; done = 0; log = new StringBuilder(); state = 0;
        Directory.CreateDirectory(dir);
        Busy = true;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        if (lv > 0) NeonShot.Go(lv);
        if (!AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        t0 = EditorApplication.timeSinceStartup;
        Time.timeScale = 3f;
    }

    static void Finish(string why)
    {
        EditorApplication.update -= Tick;
        if (Application.isPlaying) Time.timeScale = 1f;
        Busy = false;
        log.Append("END ").Append(why).Append('\n');
        File.WriteAllText(Path.Combine(dir, "exit.txt"), log.ToString());
        Debug.Log("[ObstacleExitProbe] " + why);
    }

    static string V(Camera c, Vector3 p)
    {
        Vector3 v = c.WorldToViewportPoint(p);
        return $"({v.x:0.00},{v.y:0.00})";
    }

    static void Tick()
    {
        if (!Application.isPlaying) { Finish("play ended"); return; }
        var g = Object.FindFirstObjectByType<DynamicPathGenerator>();
        var r = Object.FindFirstObjectByType<CubeRailRunner>();
        if (g == null || r == null) return;
        double now = EditorApplication.timeSinceStartup;
        if (now - t0 > 240) { Finish("timeout"); return; }
        if (r.IsGameOver) { log.Append("GAME OVER\n"); Finish("died"); return; }
        var ps = g.PlayerSegment;
        if (ps == null) return;
        var cam = Camera.main;
        var oc = g.GetComponent<ObstacleLegCamera>();
        var segs = (IList)SegsF.GetValue(g);
        int i = segs.IndexOf(ps);

        if (state == 0)
        {
            if (now - t0 > 1.5 && g.PlayerOnObstacleLeg && oc != null && oc.Weight > 0.995f)
            { state = 1; obsSerial = ps.serial; Time.timeScale = 1f; shots = 0; log.Append($"--- obstacle leg {ps.serial} ({ps.cubes.Count} cubes, glide out from {ps.obstacleGlideOutFrom:0.0} for {ps.obstacleGlideOutCubes:0.0})\n"); }
            return;
        }
        if (state == 1)   // wait for the glide back
        {
            float cubeAt = Vector3.Dot(r.transform.position - ps.startPosition, ps.direction) / g.cubeSize;
            bool gliding = ps.serial == obsSerial && oc.Weight < 0.97f && cubeAt > ps.obstacleGlideOutFrom - 2f;
            if (gliding || ps.serial != obsSerial) { state = 2; lastSample = 0; exitT = -1; }
            else return;
        }
        // state 2: sample
        if (now - lastSample < 0.08) return;
        lastSample = now;
        if (exitT < 0 && ps.serial != obsSerial) { exitT = now; }
        int oi = -1;
        for (int k = 0; k < segs.Count; k++) if (((DynamicPathGenerator.Segment)segs[k]).serial == obsSerial) { oi = k; break; }
        var sb = new StringBuilder();
        sb.Append($"t {(exitT < 0 ? 0 : now - exitT):0.00} leg {ps.serial} w {(oc != null ? oc.Weight : 0):0.00} size {cam.orthographicSize:0.0} runner {V(cam, r.transform.position)}");
        for (int c = 0; c < 3 && oi >= 0 && oi + c < segs.Count; c++)
        {
            var s = (DynamicPathGenerator.Segment)segs[oi + c];
            sb.Append($" c{c + 1} {V(cam, s.endPosition)}");
        }
        log.Append(sb).Append('\n');
        double since = exitT < 0 ? -1 : now - exitT;
        if (shots == 0 && oc.Weight < 0.5f) { NeonShot.Snap(Path.Combine(dir, $"e{done}_a_glide.png"), 540, 1170); shots++; }
        else if (shots == 1 && since >= 0) { NeonShot.Snap(Path.Combine(dir, $"e{done}_b_exit.png"), 540, 1170); shots++; }
        else if (shots == 2 && since > 0.8) { NeonShot.Snap(Path.Combine(dir, $"e{done}_c_0.8s.png"), 540, 1170); shots++; }
        else if (shots == 3 && since > 1.8) { NeonShot.Snap(Path.Combine(dir, $"e{done}_d_1.8s.png"), 540, 1170); shots++; }
        if (since > 2.6)
        {
            done++;
            if (done >= want) { Finish("done"); return; }
            state = 0; t0 = now; Time.timeScale = 3f;
        }
    }
}
