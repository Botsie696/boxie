#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 3.15 test tool (2026-12-06): camera motion around fork commits, the neutral fork rail off (phase A) then on (phase B).
/// In Play in 3.15: ForkCamProbe315.Run(secondsPerPhase, startCheckpoint, file). Forks are made frequent for the run only
/// (play-mode values), the bot plays, game overs restart at startCheckpoint. Writes one CSV row per frame:
/// t,phase,vx,vy,yawRate,ortho,waiting,otherTaken,laid,blend,intent,serial,runX,runY
/// (vx / vy = camera motion across the screen in half-heights per second; runX / runY = runner viewport position).
/// </summary>
public static class ForkCamProbe315
{
    static float phaseSecs, t0;
    static int startAt, phase;
    static bool fixOnlyRun;
    static string file;
    static StringBuilder sb;
    static bool havePrev;
    static Vector3 prevPos; static float prevYaw, prevT, overAt = -1f;

    public static void Run(float secondsPerPhase, int startCheckpoint, string outFile, bool fixOnly = false)
    {
        if (!Application.isPlaying) { Debug.LogError("[ForkCamProbe315] enter Play in 3.15 first"); return; }
        phaseSecs = secondsPerPhase; startAt = startCheckpoint; file = outFile; fixOnlyRun = fixOnly;
        sb = new StringBuilder("t,phase,vx,vy,yawRate,ortho,waiting,otherTaken,laid,blend,intent,serial,runX,runY\n");
        var g = Object.FindFirstObjectByType<DynamicPathGenerator>();
        g.forkChance = 1f; g.forkGapLegs = 3; g.forkMaxPerLevel = 0; g.forkBotOtherChance = 0.5f; g.forkFirstLevel = 1;
        foreach (var pc in Object.FindObjectsByType<PauseController>(FindObjectsSortMode.None)) pc.enabled = false;
        SetFix(fixOnly);
        phase = 0; havePrev = false; overAt = -1f;
        if (!AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        Time.timeScale = 1f;
        var ctl = Object.FindFirstObjectByType<CheckpointRunController>();
        if (ctl != null) ctl.RestartAt(startAt);
        t0 = Time.unscaledTime;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
    }

    static void SetFix(bool on)
    {
        var rig = Object.FindFirstObjectByType<CameraParentRotator>();
        if (rig != null) rig.forkNeutralRail315 = on;
    }

    static void Tick()
    {
        if (!Application.isPlaying) { EditorApplication.update -= Tick; Flush(); return; }
        float el = Time.unscaledTime - t0;
        if (phase == 0 && (el > phaseSecs || fixOnlyRun)) { phase = 1; SetFix(true); }
        if (fixOnlyRun) el += phaseSecs;
        if (el > 2f * phaseSecs)
        {
            EditorApplication.update -= Tick;
            SetFix(true);
            if (AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
            Flush();
            return;
        }
        var g = Object.FindFirstObjectByType<DynamicPathGenerator>();
        var rig = Object.FindFirstObjectByType<CameraParentRotator>();
        var pl = Object.FindFirstObjectByType<CubeRailRunner>();
        Camera cam = Camera.main;
        if (g == null || rig == null || pl == null || cam == null) return;

        if (pl.IsGameOver)
        {
            havePrev = false;
            if (overAt < 0f) overAt = Time.unscaledTime;
            else if (Time.unscaledTime - overAt > 2.5f) { overAt = -1f; var ctl = Object.FindFirstObjectByType<CheckpointRunController>(); if (ctl != null) ctl.RestartAt(startAt); }
            return;
        }
        overAt = -1f;
        float t = Time.time;
        Vector3 pos = cam.transform.position;
        float yaw = cam.transform.eulerAngles.y;
        if (havePrev && t > prevT + 1e-4f)
        {
            float dt = t - prevT, hh = Mathf.Max(0.01f, cam.orthographicSize);
            Vector3 dp = pos - prevPos;
            float vx = Vector3.Dot(dp, cam.transform.right) / hh / dt, vy = Vector3.Dot(dp, cam.transform.up) / hh / dt;
            float yr = Mathf.DeltaAngle(prevYaw, yaw) / dt;
            Vector3 vp = cam.WorldToViewportPoint(pl.transform.position);
            var seg = g.PlayerSegment;
            sb.Append(t.ToString("F4")).Append(',').Append(phase).Append(',')
              .Append(vx.ToString("F4")).Append(',').Append(vy.ToString("F4")).Append(',').Append(yr.ToString("F2")).Append(',')
              .Append(hh.ToString("F2")).Append(',').Append(g.ForkWaiting ? 1 : 0).Append(',').Append(g.ForkOtherTaken).Append(',')
              .Append(g.ForksLaid).Append(',').Append(rig.ForkRailBlend315.ToString("F3")).Append(',').Append(pl.ForkIntent315).Append(',')
              .Append(seg != null ? seg.serial : -1).Append(',').Append(vp.x.ToString("F4")).Append(',').Append(vp.y.ToString("F4")).Append('\n');
        }
        prevPos = pos; prevYaw = yaw; prevT = t; havePrev = true;
    }

    static void Flush()
    {
        if (sb == null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file + ".tmp", sb.ToString());
        if (File.Exists(file)) File.Delete(file);
        File.Move(file + ".tmp", file);
        Debug.Log("[ForkCamProbe315] wrote " + file);
        sb = null;
    }
}
#endif
