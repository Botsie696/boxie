#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Segment = DynamicPathGenerator.Segment;

/// <summary>
/// EDITOR ONLY (2026-12-06, tutorial pacing): added from MCP in play mode, never in a scene. Plays the tutorial like a
/// player who does what the screen says (taps the PROMPTED half after reactSeconds; with no prompt, rolls onto the
/// arrows' face 4 cubes before the corner), then lets the game's auto-play take level 1 up to `stopAtSerial`.
/// Per leg it writes one CSV row to <dir>/pace.csv, all times in REAL seconds (what a player feels, slow motion included):
///   lead    how long the corner INTO this leg (the last cubes of the leg before + the first peekCubes of this one) was
///           continuously drawn and on screen before the runner reached it - the warning the player got
///   first   how long before that corner any cube of this leg was first drawn on screen
///   prompt  how long before the corner at the END of this leg the tap prompt came up
///   turn    camera turn start after landing / its length (rig.ModeRotating)
/// plus cubes, speed in cubes/s, seconds on the leg, camera size. Captures (shots) at the first sight of each tutorial
/// corner and 0.4 s after each tutorial landing.
/// </summary>
[DefaultExecutionOrder(2000)]
public class TutPaceProbe : MonoBehaviour
{
    public string dir = "";
    public bool shots = true;
    public float reactSeconds = 0.7f;
    public int stopAtSerial = 22;
    public int peekCubes = 4;
    [Tooltip("Safe screen area (viewport): HUD at the top, thumbs at the bottom.")]
    public Rect safe = new Rect(0.03f, 0.08f, 0.94f, 0.80f);

    class Row
    {
        public int serial, tleg = -1, cubes;
        public float landT = -1f, speed, ortho, frame, lead = -1f, first = -1f, prompt = -1f, turnStart = -1f, turnLen = -1f, legSec = -1f, minTs = 1f;
        public string note = "";
    }

    CubeRailRunner runner;
    DynamicPathGenerator gen;
    CameraParentRotator rig;
    TutorialManager tm;
    readonly Dictionary<int, Row> rows = new Dictionary<int, Row>();
    readonly Dictionary<int, float> visSince = new Dictionary<int, float>();
    readonly Dictionary<int, float> firstSeen = new Dictionary<int, float>();
    readonly HashSet<string> taken = new HashSet<string>();
    readonly List<string> events = new List<string>();
    Row cur;
    float nextTap, promptSeenAt = -1f, turnBegan = -1f;
    int lastPrompt;
    bool wasRunning, autoOn, finished, wasRot, wasHolding;
    float releasedAt = -1f, nextState;
    public bool Finished => finished;

    const string FreshSave = "tutprobe_fresh.json";
    /// <summary>Back to the real save after Arm(..., firstArrival: true).</summary>
    public static void EndFreshSave() => SaveSystem.UseFile(null);
    static string armDir;
    static int armStop = 22;
    bool arrivalSeen;
    /// <summary>In play: clears the tutorial flag, loads 3.15 level 1 and adds a probe writing to `outDir` once it is in.</summary>
    public static void Arm(string outDir) => Arm(outDir, 22, false);
    /// <summary>As Arm, stopping at serial `stopAt`; `firstArrival`: also forgets FirstArrival315's once-per-install flag and
    /// captures the level 2 arrival title if it shows (run on past door 1, e.g. stopAt 26).</summary>
    public static void Arm(string outDir, int stopAt, bool firstArrival)
    {
        armDir = outDir;
        armStop = stopAt;
        if (firstArrival)
        {
            // A brand-new player: FirstArrival315 only greets a run that starts below level 2. A throwaway save file (the
            // real save is never touched); EndFreshSave() goes back to the real one.
            PlayerPrefs.DeleteKey(FirstArrival315.SeenKey);
            string fresh = System.IO.Path.Combine(Application.persistentDataPath, FreshSave);
            foreach (string f in new[] { fresh, fresh + ".bak", fresh + ".tmp" }) if (System.IO.File.Exists(f)) System.IO.File.Delete(f);
            SaveSystem.UseFile(FreshSave);
        }
        System.IO.Directory.CreateDirectory(outDir);
        foreach (string f in System.IO.Directory.GetFiles(outDir)) System.IO.File.Delete(f);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
        PlayerPrefs.DeleteKey(TutorialManager.PrefKey);
        Time.timeScale = 1f;
        GameLaunchRequest.Set(1);
        UnityEngine.SceneManagement.SceneManager.LoadScene(GameLaunchRequest.Is315Family(GameLaunchRequest.PlayScene) ? GameLaunchRequest.PlayScene : GameLaunchRequest.BranchTestScene);
    }

    static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
        var p = new GameObject("TutPaceProbe").AddComponent<TutPaceProbe>();
        p.dir = armDir;
        p.stopAtSerial = armStop;
    }

    void Start()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        rig = FindFirstObjectByType<CameraParentRotator>();
        Ev("probe start, tutorial running " + TutorialManager.Running + ", scene " + gameObject.scene.name +
           ", cube " + (gen != null ? gen.cubeSize.ToString("F2") : "?"));
    }

    void Ev(string s)
    {
        events.Add(Time.unscaledTime.ToString("F2") + " " + s);
        if (!string.IsNullOrEmpty(dir)) System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "events.txt"), events);
    }

    float Cs => gen != null ? Mathf.Max(0.01f, gen.cubeSize) : 1f;

    // A cube is seen: drawn (depth shading reveals it) and inside the safe screen area.
    bool Seen(GameObject cube, Camera cam)
    {
        if (cube == null) return false;
        bool drawn = false;
        foreach (Renderer r in cube.GetComponentsInChildren<Renderer>())
            if (r.enabled && r.transform.lossyScale.x >= 0.35f * Cs) { drawn = true; break; }
        if (!drawn) return false;
        Vector3 v = cam.WorldToViewportPoint(cube.transform.position);
        return v.z > 0f && safe.Contains(new Vector2(v.x, v.y));
    }

    // The corner INTO `s`: the last 2 cubes of the leg before and the first peekCubes of s.
    bool CornerSeen(Segment before, Segment s, Camera cam)
    {
        if (before == null || s == null || before.cubes.Count == 0 || s.cubes.Count == 0) return false;
        if (!Seen(before.cubes[before.cubes.Count - 1], cam)) return false;
        for (int i = 0; i < Mathf.Min(peekCubes, s.cubes.Count); i++) if (!Seen(s.cubes[i], cam)) return false;
        return true;
    }

    bool AnySeen(Segment s, Camera cam)
    {
        for (int i = 0; i < s.cubes.Count; i++) if (Seen(s.cubes[i], cam)) return true;
        return false;
    }

    void LateUpdate()
    {
        if (finished || runner == null || gen == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        if (tm == null) tm = FindFirstObjectByType<TutorialManager>();
        float now = Time.unscaledTime;
        bool running = TutorialManager.Running;
        if (wasRunning && !running) { Ev("HAND-OVER at serial " + (cur != null ? cur.serial : -1)); if (!AutoPlayHotkey.IsOn) { AutoPlayHotkey.Toggle(); autoOn = true; } }
        wasRunning = running;
        bool holding = gen.TutorialBridgeHolding;
        if (wasHolding && !holding && gen.TutorialSegment(0) != null)
        {
            Segment b0 = gen.TutorialSegment(0);
            float ahead = Vector3.Dot(b0.endPosition - runner.transform.position, b0.direction.normalized) / Cs;
            Ev("BRIDGE released: " + b0.cubes.Count + " cubes, " + ahead.ToString("F1") + " ahead, speed " + (runner.forwardSpeed / Cs).ToString("F1") + " c/s, ortho " + cam.orthographicSize.ToString("F1"));
            releasedAt = now;
        }
        wasHolding = holding;
        if (!arrivalSeen && !running && PlayerPrefs.GetInt(FirstArrival315.SeenKey, 0) == 1)
        {
            arrivalSeen = true;
            Ev("FIRST ARRIVAL (level 2 title) claimed at serial " + (gen.PlayerSegment != null ? gen.PlayerSegment.serial : -1) + ", highest " + SaveSystem.RealHighestCheckpoint);
            Shot("arrival_1", 0.5f); Shot("arrival_2", 1.2f); Shot("arrival_3", 2.0f); Shot("arrival_4", 3.2f);
        }

        Segment seg = gen.PlayerSegment;
        if (seg == null) return;

        // ---- upcoming corners: on screen since when (the next three legs)
        Segment a = seg;
        for (int k = 0; k < 3; k++)
        {
            Segment b = gen.SegmentAfter(a);
            if (b == null) break;
            bool seen = CornerSeen(a, b, cam);
            if (seen) { if (!visSince.ContainsKey(b.serial)) { visSince[b.serial] = now; if (gen.TutorialLegOf(b) >= 0 && gen.TutorialLegOf(b) <= 9) Shot("t" + gen.TutorialLegOf(b) + "_corner_seen", 0f); } }
            else visSince.Remove(b.serial);
            if (!firstSeen.ContainsKey(b.serial) && AnySeen(b, cam)) firstSeen[b.serial] = now;
            a = b;
        }

        // ---- a new leg
        if (cur == null || seg.serial != cur.serial)
        {
            if (cur != null) { cur.legSec = now - cur.landT; }
            if (cur != null && cur.prompt < 0f && promptSeenAt >= 0f) cur.prompt = now - promptSeenAt;
            Row r = new Row { serial = seg.serial, tleg = gen.TutorialLegOf(seg), cubes = seg.cubes.Count, landT = now,
                              speed = runner.forwardSpeed / Cs, ortho = cam.orthographic ? cam.orthographicSize : cam.fieldOfView, frame = rig != null ? rig.TutorialFrameInUse : 0f };
            if (visSince.TryGetValue(seg.serial, out float vs)) r.lead = now - vs;
            if (firstSeen.TryGetValue(seg.serial, out float fs)) r.first = now - fs;
            if (seg.portalRole != 0) r.note += "role" + seg.portalRole + " ";
            if (seg.boost) r.note += "boost ";
            rows[seg.serial] = r;
            cur = r;
            promptSeenAt = -1f;
            lastPrompt = 0;
            turnBegan = -1f;
            if (r.tleg >= 0 && r.tleg <= 9) Shot("t" + r.tleg + "_landed", 0.4f);
            if (r.tleg == 1 && releasedAt > 0f) Ev("corner 0 reached " + (now - releasedAt).ToString("F2") + " s after the bridge release; leg 1 first seen " + r.first.ToString("F2") + " s before, corner seen " + r.lead.ToString("F2") + " s before");
            Write();
            if (seg.serial >= stopAtSerial) { Finish("reached serial " + seg.serial); return; }
        }
        cur.minTs = Mathf.Min(cur.minTs, Time.timeScale);

        // ---- camera turn on this leg
        bool rot = rig != null && rig.ModeRotating;
        if (rot && !wasRot) { turnBegan = now; if (cur.turnStart < 0f) cur.turnStart = now - cur.landT; }
        if (!rot && wasRot && turnBegan >= 0f && cur.turnLen < 0f) cur.turnLen = now - turnBegan;
        wasRot = rot;

        if (!running || tm == null) return;
        if (now >= nextState)
        {
            nextState = now + 3f;
            Segment nx = gen.SegmentAfter(seg);
            int tgt = nx != null ? runner.SideFacing(nx.direction) : -1;
            float te = seg.cubes.Count > 0 ? Vector3.Dot(seg.cubes[seg.cubes.Count - 1].transform.position - runner.transform.position, seg.direction.normalized) / Cs : 0f;
            Ev("  state leg " + gen.TutorialLegOf(seg) + " side " + runner.currentSideIndex + " target " + tgt + " toEnd " + te.ToString("F1") + " prompt " + tm.PromptedSide + "x" + tm.PromptedTaps +
               " speed " + (runner.forwardSpeed / Cs).ToString("F1") + " ts " + Time.timeScale.ToString("F2") + " rev " + runner.IsRevolving + " q " + runner.QueuedInputCount + " rewinding " + tm.Rewinding +
               " camYaw " + cam.transform.eulerAngles.y.ToString("F0") + " rot " + (rig != null && rig.ModeRotating) + " ortho " + cam.orthographicSize.ToString("F1"));
        }
        if (tm.Rewinding) { lastPrompt = 0; return; }

        // ---- the prompt (this leg's corner)
        int p = tm.PromptedSide;
        if (p != 0 && lastPrompt == 0) { promptSeenAt = now; Ev("prompt " + (p > 0 ? "R" : "L") + " on serial " + seg.serial + " (" + (now - cur.landT).ToString("F2") + " s after landing)"); }
        lastPrompt = p;

        // ---- play like a player
        if (runner.IsRevolving || runner.QueuedInputCount > 0 || now < nextTap) return;
        if (p != 0)
        {
            if (now - promptSeenAt < reactSeconds) return;
            if (tm.PromptedTaps >= 2) { runner.SimulateTap(p); runner.SimulateTap(p); } else runner.SimulateTap(p);
            nextTap = now + 0.6f;
            return;
        }
        Segment next = gen.SegmentAfter(seg);
        if (next == null || seg.cubes.Count == 0) return;
        int target = runner.SideFacing(next.direction);
        GameObject last = seg.cubes[seg.cubes.Count - 1];
        float toEnd = Vector3.Dot(last.transform.position - runner.transform.position, seg.direction.normalized) / Cs;
        if (runner.currentSideIndex == target || toEnd > 4f || toEnd < 0f) return;
        int d = runner.TapDirectionToReach(target);
        if (d == 0) { runner.SimulateTap(1); runner.SimulateTap(1); } else runner.SimulateTap(d);
        nextTap = now + 0.6f;
    }

    void Finish(string why)
    {
        finished = true;
        if (autoOn && AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        Ev("first arrival title seen: " + arrivalSeen);
        Ev("DONE " + why);
        Write();
    }

    void OnDestroy() { if (autoOn && AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle(); }

    void Write()
    {
        if (string.IsNullOrEmpty(dir)) return;
        var sb = new StringBuilder("serial,tleg,cubes,speed_cps,leg_s,lead_s,first_s,prompt_s,turn_start,turn_len,ortho,frame,min_ts,note\n");
        var keys = new List<int>(rows.Keys); keys.Sort();
        foreach (int k in keys)
        {
            Row r = rows[k];
            sb.Append(r.serial).Append(',').Append(r.tleg).Append(',').Append(r.cubes).Append(',').Append(r.speed.ToString("F1")).Append(',')
              .Append(r.legSec.ToString("F2")).Append(',').Append(r.lead.ToString("F2")).Append(',').Append(r.first.ToString("F2")).Append(',')
              .Append(r.prompt.ToString("F2")).Append(',').Append(r.turnStart.ToString("F2")).Append(',').Append(r.turnLen.ToString("F2")).Append(',')
              .Append(r.ortho.ToString("F1")).Append(',').Append(r.frame.ToString("F2")).Append(',').Append(r.minTs.ToString("F2")).Append(',').Append(r.note.Trim()).Append('\n');
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "pace.csv"), sb.ToString());
        if (finished) System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "DONE.txt"), "done");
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
        // half size (the shots are only for looking at the framing)
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(70));
        Destroy(tex);
    }
}
#endif
