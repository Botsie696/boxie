#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// 3.14 camera research probe (editor only; CamProbe314Run adds it in Play). Measures what the final camera does each
/// frame, whatever mode or override wrote it:
///   motion  - screen flow (mean motion of 5 screen points at the runner's depth, screen heights / s), the centre's
///             acceleration, high-frequency wobble (fast velocity minus a 0.3 s average = jitter), yaw rate, zoom rate,
///             zoom reversals per minute (breathing) and direction flips of the pan;
///   framing - ortho size, the runner's place (outside the gaze box, under a thumb), corners readable on screen (a corner
///             AND 3 cubes of the leg after it inside the frame, under the HUD);
///   preview - for every corner passed, the seconds between it first being readable and the runner reaching it;
///   legs    - cubes and seconds of every leg crossed.
/// Split by phase: run / chase (obstacle-leg chase shot on) / exit (2 s after it) / boost. Portal cinematics are skipped.
/// </summary>
[DefaultExecutionOrder(32000)]
public class CamProbe314 : MonoBehaviour
{
    public bool recording;
    public float LiveSeconds { get; private set; }
    /// <summary>Per-frame CSV trace while recording (null = off; CamProbe314Run turns it on).</summary>
    public StringBuilder Csv;

    class Stats
    {
        public readonly List<float> flow = new List<float>(), yaw = new List<float>(), zoom = new List<float>(), acc = new List<float>(), hf = new List<float>(), ortho = new List<float>();
        public float secs; public int frames, zoomRev, panFlip, outGaze, thumb, offScreen;
        public readonly int[] corners = new int[4];
    }
    readonly Dictionary<string, Stats> phases = new Dictionary<string, Stats>();
    readonly List<float> previews = new List<float>(), exitPreviews = new List<float>(), legCubes = new List<float>(), legSecs = new List<float>();
    readonly List<string> spikes = new List<string>(), events = new List<string>();
    string lastPick = "", lastOut = "";
    readonly Dictionary<int, float> firstSeen = new Dictionary<int, float>();

    Camera cam; CameraParentRotator rig; DynamicPathGenerator g; CubeRailRunner r; ObstacleLegCamera oc; LookTransitionDirector director;
    bool havePrev; Vector3 pPos; Quaternion pRot; float pOrtho, pYaw;
    Vector2 vFast, vSlow, pvFast, panRef; float zVel, zDir, panRefT, lastChase = -10f, now;
    int curSerial = -1, curCubes; float legT0; bool curObs; Vector3 curDir;
    readonly DynamicPathGenerator.Segment[] cs = new DynamicPathGenerator.Segment[3];

    /// <summary>The run was restarted (leg serials start over): forget the corners and the frame chain.</summary>
    public void Restarted() { havePrev = false; curSerial = -1; firstSeen.Clear(); }

    Stats S(string k) { if (!phases.TryGetValue(k, out var s)) phases[k] = s = new Stats(); return s; }

    void LateUpdate()
    {
        if (!recording) { havePrev = false; return; }
        if (cam == null) cam = Camera.main;
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
        if (g == null) g = FindFirstObjectByType<DynamicPathGenerator>();
        if (r == null) r = FindFirstObjectByType<CubeRailRunner>();
        if (director == null) director = FindFirstObjectByType<LookTransitionDirector>();
        if (oc == null && g != null) oc = g.GetComponent<ObstacleLegCamera>();
        if (cam == null || g == null || r == null) return;
        float dt = Time.deltaTime;
        bool cine = director != null && director.CameraCinematicActive;
        if (!r.IsRunning || r.IsGameOver || r.IsRebuilding || dt <= 0f || cine) { havePrev = false; return; }
        now += dt; LiveSeconds += dt;

        if (oc != null && oc.LastPick != lastPick) { lastPick = oc.LastPick; events.Add($"t {now:0.0} PICK {lastPick}"); }
        if (oc != null && oc.LastGlideOut != lastOut) { lastOut = oc.LastGlideOut; events.Add($"t {now:0.0} OUT  {lastOut}"); }
        bool chase = oc != null && oc.Weight > 0.001f;
        if (chase) lastChase = now;
        string phase = chase ? "chase" : now - lastChase < 2f ? "exit" : g.PlayerOnZigZagBoost ? "boost" : r.PowerAuto ? "fast" : "run";
        Stats st = S(phase), all = S("ALL");

        Transform ct = cam.transform;
        float ortho = cam.orthographicSize, aspect = cam.aspect, yaw = ct.eulerAngles.y;
        float depth = Mathf.Max(1f, Vector3.Dot(r.transform.position - ct.position, ct.forward));

        if (havePrev)
        {
            float mag = 0f; Vector2 centre = Vector2.zero;
            for (int i = 0; i < 5; i++)
            {
                float vx = i == 0 ? 0.5f : (i % 2 == 1 ? 0.2f : 0.8f), vy = i == 0 ? 0.5f : (i < 3 ? 0.3f : 0.75f);
                Vector3 w = pPos + pRot * new Vector3((vx - 0.5f) * 2f * pOrtho * aspect, (vy - 0.5f) * 2f * pOrtho, depth);
                Vector3 nv = cam.WorldToViewportPoint(w);
                Vector2 d = new Vector2((nv.x - vx) * aspect, nv.y - vy);
                if (i == 0) centre = d;
                mag += d.magnitude;
            }
            float flow = mag / 5f / dt;
            Vector2 v = centre / dt;
            vFast = Vector2.Lerp(vFast, v, 1f - Mathf.Exp(-dt / 0.05f));
            vSlow = Vector2.Lerp(vSlow, v, 1f - Mathf.Exp(-dt / 0.3f));
            float acc = (vFast - pvFast).magnitude / dt;
            pvFast = vFast;
            float yawRate = Mathf.Abs(Mathf.DeltaAngle(pYaw, yaw)) / dt;
            float zr = Mathf.Abs(ortho - pOrtho) / Mathf.Max(1f, ortho) / dt;
            zVel = Mathf.Lerp(zVel, (ortho - pOrtho) / dt, 1f - Mathf.Exp(-dt / 0.2f));
            bool zRev = false;
            if (Mathf.Abs(zVel) > 0.25f) { float sd = Mathf.Sign(zVel); if (zDir != 0f && sd != zDir) zRev = true; zDir = sd; }
            bool flip = false;
            if (vFast.magnitude > 0.08f)
            {
                if (panRef.sqrMagnitude > 0f && now - panRefT > 0.15f) { if (Vector2.Dot(vFast.normalized, panRef) < -0.3f) flip = true; panRef = vFast.normalized; panRefT = now; }
                else if (panRef.sqrMagnitude == 0f) { panRef = vFast.normalized; panRefT = now; }
            }
            foreach (Stats s in new[] { st, all })
            {
                s.flow.Add(flow); s.yaw.Add(yawRate); s.zoom.Add(zr); s.acc.Add(acc); s.hf.Add((vFast - vSlow).magnitude);
                if (zRev) s.zoomRev++;
                if (flip) s.panFlip++;
            }
            if (yawRate > 75f || acc > 6f) spikes.Add($"t {now:0.0} {phase} yaw {yawRate:0}deg/s acc {acc:0.0} flow {flow:0.00} w {(oc != null ? oc.Weight : 0f):0.00} leg {(g.PlayerSegment != null ? g.PlayerSegment.serial : -1)} mode {(rig != null ? rig.ModeStateName : "-")}");
        }
        pPos = ct.position; pRot = ct.rotation; pOrtho = ortho; pYaw = yaw; havePrev = true;

        // framing
        Vector3 rv = cam.WorldToViewportPoint(r.transform.position);
        foreach (Stats s in new[] { st, all })
        {
            s.secs += dt; s.frames++; s.ortho.Add(ortho);
            if (Mathf.Abs(rv.x - 0.5f) > 0.3f || Mathf.Abs(rv.y - 0.5f) > 0.3f) s.outGaze++;
            if (rv.y < 0.24f && (rv.x < 0.38f || rv.x > 0.62f)) s.thumb++;
            if (rv.x < 0f || rv.x > 1f || rv.y < 0f || rv.y > 1f) s.offScreen++;
        }

        // per-frame trace (CamProbe314Run writes it next to the summary): what the player sees + what moved the M focus
        if (Csv != null)
        {
            if (Csv.Length == 0) Csv.Append("t,phase,leg,speed,yaw,ortho,rx,ry,vx,vy,m,slideTx,slideTy,slideX,slideY,clampX,clampY,netX,netY,leadX,leadY,w0,w1,w2,lean,zoomT,rot,turns\n");
            bool m = rig != null && rig.ModeMActive;
            var d = rig != null ? rig.ModeMDebug : default;
            Csv.Append(System.FormattableString.Invariant($"{now:0.000},{phase},{(g.PlayerSegment != null ? g.PlayerSegment.serial : -1)},{r.CurrentMoveSpeed:0.00},{yaw:0.00},{ortho:0.00},{rv.x:0.0000},{rv.y:0.0000},{vFast.x:0.0000},{vFast.y:0.0000},{(m ? 1 : 0)},"));
            if (m) Csv.Append(System.FormattableString.Invariant($"{d.slideTx:0.0000},{d.slideTy:0.0000},{d.slideX:0.0000},{d.slideY:0.0000},{d.clampX:0.0000},{d.clampY:0.0000},{d.netX:0.0000},{d.netY:0.0000},{d.leadX:0.0000},{d.leadY:0.0000},{d.w0:0.00},{d.w1:0.00},{d.w2:0.00},{d.lean:0.000},{d.zoomTarget:0.00},{(d.rotating ? 1 : 0)},{d.turns}\n"));
            else Csv.Append(",,,,,,,,,,,,,,,,\n");
        }

        // legs and corners
        DynamicPathGenerator.Segment s0 = g.PlayerSegment;
        if (s0 == null) return;
        if (s0.serial != curSerial)
        {
            if (curSerial >= 0 && s0.serial == curSerial + 1)
            {
                legCubes.Add(curCubes); legSecs.Add(now - legT0);
                bool turn = Vector3.Dot(s0.direction, curDir) < 0.9f;
                if (turn && firstSeen.TryGetValue(curSerial, out float t0)) (curObs ? exitPreviews : previews).Add(now - t0);
                else if (turn) (curObs ? exitPreviews : previews).Add(0f);
            }
            curSerial = s0.serial; curCubes = s0.cubes.Count; curObs = s0.portalRole == 3; curDir = s0.direction; legT0 = now;
        }
        int n = 0, readable = 0;
        DynamicPathGenerator.Segment sk = s0;
        for (int hop = 0; hop < 8 && sk != null && n < 3; hop++)
        {
            DynamicPathGenerator.Segment nk = g.SegmentAfter(sk);
            if (nk == null) break;
            if (Vector3.Dot(nk.direction, sk.direction) < 0.9f)
            {
                n++;
                if (In(sk.endPosition) && In(nk.startPosition + nk.direction * (3f * g.cubeSize)))
                {
                    readable++;
                    if (!firstSeen.ContainsKey(sk.serial)) firstSeen[sk.serial] = now;
                }
            }
            else if (!firstSeen.ContainsKey(sk.serial)) firstSeen[sk.serial] = now;   // not a turn: nothing to read
            sk = nk;
        }
        st.corners[readable]++; all.corners[readable]++;
    }

    bool In(Vector3 p)
    {
        Vector3 v = cam.WorldToViewportPoint(p);
        return v.z > 0f && v.x > 0.03f && v.x < 0.97f && v.y > 0.06f && v.y < 0.88f;
    }

    static float Pct(List<float> l, float q)
    {
        if (l.Count == 0) return 0f;
        var c = new List<float>(l); c.Sort();
        return c[Mathf.Clamp(Mathf.RoundToInt(q * (c.Count - 1)), 0, c.Count - 1)];
    }
    static float Mean(List<float> l) { if (l.Count == 0) return 0f; float s = 0f; foreach (float x in l) s += x; return s / l.Count; }

    public string Summary(string label)
    {
        var sb = new StringBuilder();
        sb.Append($"==== {label}  live {LiveSeconds:0}s  aspect {(cam != null ? cam.aspect : 0):0.000}\n");
        sb.Append($"legs {legCubes.Count}: cubes mean {Mean(legCubes):0.0} p90 {Pct(legCubes, 0.9f):0}  secs mean {Mean(legSecs):0.00}\n");
        sb.Append($"corner preview s (normal {previews.Count}): p10 {Pct(previews, 0.1f):0.00} median {Pct(previews, 0.5f):0.00} mean {Mean(previews):0.00}  <1.0s: {Frac(previews, 1f):0%}  <1.5s: {Frac(previews, 1.5f):0%}\n");
        sb.Append($"corner preview s (after obstacle leg {exitPreviews.Count}): median {Pct(exitPreviews, 0.5f):0.00} min {Pct(exitPreviews, 0f):0.00}\n");
        foreach (var kv in phases)
        {
            Stats s = kv.Value;
            if (s.frames < 10) continue;
            float min = Mathf.Max(1f / 60f, s.secs / 60f);
            int cn = s.corners[0] + s.corners[1] + s.corners[2] + s.corners[3];
            sb.Append($"[{kv.Key}] {s.secs:0}s  flow mean {Mean(s.flow):0.00} p95 {Pct(s.flow, 0.95f):0.00} | acc p95 {Pct(s.acc, 0.95f):0.0} max {Pct(s.acc, 1f):0.0} | jitter rms {Rms(s.hf):0.000} p95 {Pct(s.hf, 0.95f):0.000}"
                + $" | yaw p95 {Pct(s.yaw, 0.95f):0} max {Pct(s.yaw, 1f):0} | zoom %/s p95 {100f * Pct(s.zoom, 0.95f):0.0} rev/min {s.zoomRev / min:0.0} | pan flips/min {s.panFlip / min:0.0}"
                + $" | ortho p10 {Pct(s.ortho, 0.1f):0.0} med {Pct(s.ortho, 0.5f):0.0} p90 {Pct(s.ortho, 0.9f):0.0}"
                + $" | runner outGaze {(float)s.outGaze / s.frames:0%} thumb {(float)s.thumb / s.frames:0%} off {(float)s.offScreen / s.frames:0%}"
                + $" | corners readable 0/1/2/3: {Fr(s.corners[0], cn)}/{Fr(s.corners[1], cn)}/{Fr(s.corners[2], cn)}/{Fr(s.corners[3], cn)}\n");
        }
        foreach (string ev in events) sb.Append("  ").Append(ev).Append('\n');
        int k = 0;
        foreach (string sp in spikes) { if (k++ >= 12) { sb.Append($"  ... {spikes.Count - 12} more spikes\n"); break; } sb.Append("  spike ").Append(sp).Append('\n'); }
        return sb.ToString();
    }

    static string Fr(int a, int n) => n > 0 ? ((float)a / n).ToString("0%") : "-";
    static float Frac(List<float> l, float below) { if (l.Count == 0) return 0f; int c = 0; foreach (float x in l) if (x < below) c++; return (float)c / l.Count; }
    static float Rms(List<float> l) { if (l.Count == 0) return 0f; float s = 0f; foreach (float x in l) s += x * x; return Mathf.Sqrt(s / l.Count); }
}
#endif
