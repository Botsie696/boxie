#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Segment = DynamicPathGenerator.Segment;

/// <summary>
/// EDITOR ONLY test driver for scene 3.13 tutorial (added from MCP in play mode, never in the scene): plays the
/// tutorial like a player - the L0 taps, then each corner, deliberately missing `missCorner` once (riding a fake leg)
/// - then carries on through the practice corners after the hand-over. Saves game-view captures of the moments that
/// matter (the real screen: world marks and UI included) and a text report to `dir`.
/// </summary>
[DefaultExecutionOrder(2000)]
public class Tut313TestDriver : MonoBehaviour
{
    public string dir = "";
    public int missCorner = 1;
    public bool holdFirstCorner = true;
    public int practiceCornersToPlay = 10;
    public int practiceShotEvery = 1;

    CubeRailRunner runner;
    DynamicPathGenerator gen;
    TutorialManager tm;
    TutorialRewind rewind;
    static readonly int[] L0Sides = { -1, 1, -1, 1 };
    float nextTap;
    int l0i;
    bool missedOnce, wasRunning, done, practice;
    int lastLeg = -9, practiceStartCorners, lastPracticeCorner = -1;
    Segment lastSeg;
    float legStartT;
    readonly HashSet<string> shots = new HashSet<string>();
    readonly List<string> log = new List<string>();
    static readonly BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic;

    void Start()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        if (!TutorialManager.Running) { practice = true; practiceStartCorners = runner != null ? runner.CornersMadeThisRun : 0; }
        Log("driver start, tutorial running " + TutorialManager.Running);
    }

    void Log(string s)
    {
        string line = Time.unscaledTime.ToString("F2") + " " + s;
        log.Add(line);
        if (!string.IsNullOrEmpty(dir)) System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "driver_report.txt"), log);
    }

    void LateUpdate()
    {
        if (done || runner == null || gen == null) return;
        if (tm == null) tm = FindFirstObjectByType<TutorialManager>();
        if (tm != null && rewind == null) rewind = tm.GetComponent<TutorialRewind>();
        bool running = TutorialManager.Running;
        if (wasRunning && !running) { practice = true; practiceStartCorners = runner.CornersMadeThisRun; Log("hand-over"); Shot("h0_handover"); }
        wasRunning = running;
        if (GameObject.Find("Tut313ReadyCard") != null) { Shot("r_ready"); Log("ready card up"); done = true; return; }
        if (runner.IsGameOver) { Shot("x_gameover"); Log("GAME OVER cause " + runner.LastDeathCause); done = true; return; }
        if (!running && !practice) return;

        float now = Time.unscaledTime;
        bool failing = false, rewinding = false;
        if (running && tm != null)
        {
            int stage = System.Convert.ToInt32(typeof(TutorialManager).GetField("stage", BF).GetValue(tm));
            failing = (bool)typeof(TutorialManager).GetField("failing", BF).GetValue(tm);
            rewinding = rewind != null && rewind.Playing;
            if (stage == 0)
            {
                if (now > 1.2f) Shot("a0_start");
                if (now >= nextTap && now > 2.5f) { runner.SimulateTap(L0Sides[l0i % 4]); l0i++; nextTap = now + 0.9f; }
                return;
            }
        }

        Segment seg = gen.PlayerSegment;
        if (seg == null || seg.cubes.Count == 0) return;
        int leg = running ? gen.TutorialLegOf(seg) : -1;
        if (seg != lastSeg && !failing && !rewinding) { Log("leg " + leg + " side " + runner.currentSideIndex); lastSeg = seg; legStartT = now; }
        Vector3 d = seg.direction.normalized;
        GameObject last = seg.cubes[seg.cubes.Count - 1];
        if (last == null) return;
        float cs = last.transform.lossyScale.x;
        float toEnd = Vector3.Dot(last.transform.position - runner.transform.position, d) / cs;
        bool obstacleLeg = running && leg == gen.TutorialLegCount - 1;
        int target;
        if (obstacleLeg) target = (int)typeof(TutorialManager).GetField("safeSide", BF).GetValue(tm);
        else
        {
            Segment next = (running && leg >= 0 ? gen.TutorialSegment(leg + 1) : null) ?? gen.SegmentAfter(seg);
            if (next == null) return;
            target = runner.SideFacing(next.direction);
        }
        bool onFake = runner.currentCube != null && runner.currentCube.name.StartsWith("DecoyCube");
        bool holding = Time.timeScale < 0.05f && !failing && !rewinding;

        string c;
        if (running) c = "c" + leg + "_";
        else
        {
            int pc = runner.CornersMadeThisRun - practiceStartCorners;
            if (pc >= practiceCornersToPlay) { Log("practice played " + pc + " corners"); Shot("p_end"); done = true; return; }
            c = (pc % Mathf.Max(1, practiceShotEvery) == 0) ? "p" + pc + "_" : null;
        }

        if (c != null)
        {
            if (toEnd < 9f && toEnd > 7.5f) Shot(c + "1_approach");
            if (toEnd < 4.5f && toEnd > 3.2f) Shot(c + "2_near");
            if (holding) Shot(c + "3_hold");
            if (runner.currentSideIndex == target && toEnd < 2.5f && toEnd > 0.8f && !failing) Shot(c + "4_onface");
            if (onFake) Shot(c + "5_onfake");
            if (failing && !rewinding) Shot(c + "6_fall");
            if (rewinding) Shot(c + "7_rewind");
        }

        // play
        if (failing || rewinding || runner.IsRevolving || runner.QueuedInputCount > 0 || now < nextTap) return;
        bool wantMiss = running && leg == missCorner && !missedOnce;
        if (wantMiss) { if (onFake || runner.isFlying) { missedOnce = true; Log("missed corner " + leg + " on purpose (fake leg " + onFake + ")"); } return; }
        if (runner.currentSideIndex == target) return;
        float tapAt = obstacleLeg ? 9f : running ? 6.5f : 4.5f;
        if (running && leg == 0 && holdFirstCorner && !holding && toEnd > 0.6f) return;   // let the guided hold happen first
        if (obstacleLeg && holding) toEnd = 0f;   // the obstacle lesson holds before the blocks: answer it
        if (toEnd > tapAt) return;
        int dirTap = runner.TapDirectionToReach(target);
        if (dirTap == 0) { runner.SimulateTap(1); runner.SimulateTap(1); Log("double tap (flip) toward " + target); }
        else { runner.SimulateTap(dirTap); Log("tap " + dirTap + " toward " + target + " at " + toEnd.ToString("F1")); }
        nextTap = now + 0.35f;
    }

    void Shot(string name)
    {
        if (string.IsNullOrEmpty(dir) || shots.Contains(name)) return;
        shots.Add(name);
        StartCoroutine(Capture(name));
    }

    IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
        if (tex == null) yield break;
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
        string g = "";
        if (name.StartsWith("p"))
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.StartsWith("Tut313Ghost") && Camera.main != null) { Vector3 sp = Camera.main.WorldToScreenPoint(t.position); g += " ghost@" + Mathf.RoundToInt(sp.x) + "," + Mathf.RoundToInt(Screen.height - sp.y); }
        Log("shot " + name + " ts " + Time.timeScale.ToString("F2") + " side " + runner.currentSideIndex + g);
    }
}
#endif
