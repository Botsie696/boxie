#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Segment = DynamicPathGenerator.Segment;

/// <summary>
/// EDITOR ONLY probe for the 2026-12-04 tutorial plan (added from MCP in play mode, never in a scene). Plays the lessons
/// like a player who does exactly what the screen says: it taps the half the PROMPT shows (never the answer the code
/// knows), so a prompt pointing the wrong way shows up as a miss. At each corner it checks, against the live camera:
///   - the runner's face and the face the corner needs: can the camera see them?
///   - the prompted half vs where the needed face sits on screen from the runner (left/right)
///   - the chevrons: is a set drawn on the needed face, and none on any other face of this leg?
///   - the coins on the leg: all on the needed face?
/// Writes report.txt (and a capture per prompt) to `dir`.
/// </summary>
[DefaultExecutionOrder(2000)]
public class Tut2026Probe : MonoBehaviour
{
    public string dir = "";
    public bool shots = true;
    [Tooltip("Real seconds between a prompt appearing and the tap (a human reacting).")]
    public float reactSeconds = 0.7f;
    float promptSeenAt = -1f;

    CubeRailRunner runner;
    DynamicPathGenerator gen;
    TutorialManager tm;
    TurnFaceArrows arrows;
    static readonly BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly int[] L0Sides = { -1, 1, -1, 1 };
    readonly List<string> log = new List<string>();
    float nextTap;
    int l0i, lastPrompt, lastLeg = -9, misses;
    bool wasRunning, finished, wasFailing;
    bool handsLogged;
    TutorialManager.MissReason lastMissSeen;
    [Tooltip("Corners to miss on purpose once (no tap): checks the replay of that leg and the miss text.")]
    public int[] missCorners = new int[0];
    readonly HashSet<int> missedOnPurpose = new HashSet<int>();
    bool Skip(int leg) => System.Array.IndexOf(missCorners, leg) >= 0 && !missedOnPurpose.Contains(leg);
    float baseYaw = float.NaN;
    readonly HashSet<string> taken = new HashSet<string>();
    readonly HashSet<int> coinChecked = new HashSet<int>();

    public string Report => string.Join("\n", log);
    public bool Finished => finished;

    void Start()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        if (gen != null) arrows = gen.GetComponent<TurnFaceArrows>();
        Log("probe start, tutorial running " + TutorialManager.Running + ", scene " + gameObject.scene.name);
    }

    void Log(string s)
    {
        log.Add(Time.unscaledTime.ToString("F1") + " " + s);
        if (!string.IsNullOrEmpty(dir)) System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "report.txt"), log);
    }

    static string FaceName(Vector3 n)
    {
        Vector3 a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
        if (a.y >= a.x && a.y >= a.z) return n.y > 0 ? "top" : "BOTTOM";
        return (a.x >= a.z ? (n.x > 0 ? "+x" : "-x") : (n.z > 0 ? "+z" : "-z"));
    }

    bool Visible(Vector3 normal)
    {
        Camera cam = Camera.main;
        return cam != null && Vector3.Dot(normal, -cam.transform.forward) > 0.02f;
    }

    // Screen x of a face's centre on the runner's cube.
    float ScreenX(int face)
    {
        Camera cam = Camera.main;
        Transform c = runner.currentCube;
        if (cam == null || c == null) return 0f;
        Vector3 p = c.position + runner.SideNormal(face) * c.lossyScale.x * 0.5f;
        return cam.WorldToScreenPoint(p).x;
    }

    void LateUpdate()
    {
        if (finished || runner == null || gen == null) return;
        if (tm == null) tm = FindFirstObjectByType<TutorialManager>();
        bool running = TutorialManager.Running;
        if (wasRunning && !running) { Log("HAND-OVER (misses " + misses + ")"); Shot("z_handover", 0.6f); }
        wasRunning = running;
        if (GameObject.Find("Tut313ReadyCard") != null) { Shot("z_ready", 0f); Log("READY card up, speed " + runner.forwardSpeed.ToString("F1")); finished = true; return; }
        if (!running || tm == null) return;

        float now = Time.unscaledTime;
        int stage = System.Convert.ToInt32(typeof(TutorialManager).GetField("stage", BF).GetValue(tm));
        bool failing = (bool)typeof(TutorialManager).GetField("failing", BF).GetValue(tm);
        if (failing && !wasFailing) { misses++; missedOnPurpose.Add(lastLeg); Log("  MISS at leg " + lastLeg + " reason " + tm.LastMiss); Shot("miss" + misses + "_text", 1.2f); }
        if (!failing && wasFailing) Log("  rewound; reason still " + tm.LastMiss);
        if (tm.LastMiss != lastMissSeen) { if (tm.LastMiss == TutorialManager.MissReason.None) Log("  miss text cleared (leg " + lastLeg + ")"); lastMissSeen = tm.LastMiss; }
        wasFailing = failing;
        if (failing || tm.Rewinding) { lastPrompt = 0; return; }
        if (stage == 0)
        {
            if (now >= nextTap && tm.PromptedSide != 0) { runner.SimulateTap(tm.PromptedSide); l0i++; nextTap = now + 0.8f; }
            return;
        }

        Segment seg = gen.PlayerSegment;
        int leg = gen.TutorialLegOf(seg);
        if (leg < 0 || seg.cubes.Count == 0) return;
        if (float.IsNaN(baseYaw))
        {
            Vector3 f = gen.TutorialSegment(0).direction;
            baseYaw = Mathf.Round(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg / 90f) * 90f;
        }
        Segment next = gen.TutorialSegment(leg + 1);
        bool hands = (bool)typeof(TutorialManager).GetField("handsOffShown", BF).GetValue(tm);
        if (hands && !handsLogged && seg.cubes.Count > 0) { handsLogged = true; GameObject lc = seg.cubes[seg.cubes.Count - 1]; float te = Vector3.Dot(lc.transform.position - runner.transform.position, seg.direction.normalized) / lc.transform.lossyScale.x; Log("  corner " + leg + " HANDS-OFF (no tap) at " + (seg.cubes.Count - 1 - te).ToString("F1") + " cubes in of " + seg.cubes.Count); }
        if (leg != lastLeg)
        {
            lastLeg = leg;
            Log("leg " + leg + " heading " + FaceName(seg.direction) + " runner on " + FaceName(runner.SideNormal(runner.currentSideIndex)) +
                " cam yaw " + Rel(Camera.main.transform.eulerAngles.y) + " speed " + runner.forwardSpeed.ToString("F1"));
            CheckCoins(seg, next);
        }
        if (next == null) return;
        int target = runner.SideFacing(next.direction);
        GameObject last = seg.cubes[seg.cubes.Count - 1];
        float cs = last.transform.lossyScale.x;
        float toEnd = Vector3.Dot(last.transform.position - runner.transform.position, seg.direction.normalized) / cs;

        // a new prompt: check it against the screen
        int p = tm.PromptedSide;
        if (p != 0 && p != lastPrompt && !runner.IsRevolving && runner.QueuedInputCount == 0)
        {
            int cur = runner.currentSideIndex;
            string where = "";
            if ((cur + 2) % 4 != target && cur != target)
            {
                float dx = ScreenX(target) - ScreenX(cur);
                int seen = Mathf.Abs(dx) < 4f ? 0 : (dx > 0 ? 1 : -1);
                where = " needed face is screen-" + (seen == 0 ? "SAME-X" : seen > 0 ? "right" : "left") +
                        (seen != 0 && seen != p ? "  <<< PROMPT DISAGREES WITH SCREEN" : "  ok");
            }
            Log("  corner " + leg + " PROMPT " + (p > 0 ? "RIGHT" : "LEFT") + " taps " + tm.PromptedTaps + " face " + FaceName(runner.SideNormal(cur)) +
                (Visible(runner.SideNormal(cur)) ? "(seen)" : "(HIDDEN)") + " -> " + FaceName(runner.SideNormal(target)) +
                (Visible(runner.SideNormal(target)) ? "(seen)" : "(HIDDEN)") + where + " | arrows " + ArrowState(target) +
                " | cam yaw " + Rel(Camera.main.transform.eulerAngles.y) + " ts " + Time.timeScale.ToString("F2") + " | " + (seg.cubes.Count - 1 - toEnd).ToString("F1") + " cubes in of " + seg.cubes.Count);
            Shot("c" + leg + "_prompt", 0f);
        }
        if (p != 0 && lastPrompt == 0) promptSeenAt = now;
        lastPrompt = p;
        if (toEnd < 6f && toEnd > 5f && !taken.Contains("c" + leg + "_near"))
            Log("  corner " + leg + " near: on " + FaceName(runner.SideNormal(runner.currentSideIndex)) + " needs " + FaceName(runner.SideNormal(target)) + " | arrows " + ArrowState(target) + " | cam yaw " + Rel(Camera.main.transform.eulerAngles.y) + " ts " + Time.timeScale.ToString("F2"));
        if (toEnd < 6f) Shot("c" + leg + "_near", 0f);

        // play: obey the prompt; with no prompt, read the arrows like a player (the face they are on)
        if (runner.IsRevolving || runner.QueuedInputCount > 0 || now < nextTap) return;
        if (p != 0)
        {
            if (now - promptSeenAt < reactSeconds || Skip(leg)) return;
            if (tm.PromptedTaps >= 2) { runner.SimulateTap(p); runner.SimulateTap(p); }
            else runner.SimulateTap(p);
            nextTap = now + 0.6f;
            return;
        }
        if (runner.currentSideIndex == target || toEnd > 4f || Skip(leg)) return;
        int d = runner.TapDirectionToReach(target);
        if (d == 0) { runner.SimulateTap(1); runner.SimulateTap(1); } else runner.SimulateTap(d);
        Log("  corner " + leg + " (no prompt) played " + (d == 0 ? "flip" : d > 0 ? "right" : "left") + " from the arrows");
        nextTap = now + 0.6f;
    }

    string Rel(float yaw) => float.IsNaN(baseYaw) ? yaw.ToString("F0") : Mathf.DeltaAngle(baseYaw, yaw).ToString("F0");

    // The chevron sets on show this frame: which faces they are on.
    string ArrowState(int target)
    {
        if (arrows == null) return "none";
        Vector3 want = runner.SideNormal(target);
        int onTarget = 0, elsewhere = 0;
        foreach (Transform t in arrows.transform)
        {
            if (!t.gameObject.activeInHierarchy || !t.name.StartsWith("TurnFaceArrows") || t.name.Contains("next")) continue;
            if (Vector3.Dot(t.forward, want) > 0.9f && Vector3.Distance(t.position, runner.transform.position) < 40f) onTarget++;
            else elsewhere++;
        }
        return (onTarget > 0 ? "ON NEEDED FACE" : "NOT on needed face") + (elsewhere > 0 ? " +" + elsewhere + " elsewhere" : "") +
               " flow " + arrows.flowAmount.ToString("F1") + " lane " + arrows.tutorialLaneAlpha.ToString("F1");
    }

    void CheckCoins(Segment seg, Segment next)
    {
        if (next == null || !coinChecked.Add(seg.serial)) return;
        var list = typeof(DynamicPathGenerator).GetField("coins", BF).GetValue(gen) as IList;
        if (list == null) return;
        int right = 0, wrong = 0;
        var idx = new List<int>();
        foreach (object c in list)
        {
            var s = c.GetType().GetField("segment").GetValue(c) as Segment;
            if (s != seg) continue;
            Vector3 o = (Vector3)c.GetType().GetField("outward").GetValue(c);
            var cube = c.GetType().GetField("cube").GetValue(c) as GameObject;
            if (Vector3.Dot(o, next.direction.normalized) > 0.9f) right++; else wrong++;
            if (cube != null) idx.Add(seg.cubes.IndexOf(cube));
        }
        idx.Sort();
        Log("  coins on leg: " + right + " on the needed face, " + wrong + " elsewhere" + (wrong > 0 ? "  <<< WRONG-FACE COINS" : "") +
            " (cubes " + string.Join(",", idx) + " of " + seg.cubes.Count + ")");
    }

    void Shot(string name, float delay)
    {
        if (!shots || string.IsNullOrEmpty(dir) || !taken.Add(name)) return;
        StartCoroutine(Capture(name, delay));
    }

    IEnumerator Capture(string name, float delay)
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        yield return new WaitForEndOfFrame();
        Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
        if (tex == null) yield break;
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
    }
}
#endif
