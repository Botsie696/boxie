using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pals round 4 (2026-12-11): the long-neck / stalk / pop-out juice that PalJuice does not do. Bones found by name, every motion
/// about the CHARACTER's own axes (the Jelly frame: +Z front, +Y up), like PalJuice.
///   Neck_*   a chain (giraffe / dino / flamingo / llama necks, the snail's eye stalks: any Neck_ bone, its level = how many Neck_
///            bones sit above it). A wobbly spring per segment: the neck bobs to the stride with the wave running up it, lags
///            behind every turn (the head swings out and settles back), dips on a landing, throws back on a tap, gulps on a coin,
///            stands proud on a close call and droops on a death. The top segment (the head) follows the eyes' gaze (PalJuice).
///   Poke_*   slides along the character's front: a turtle head that pops out on a coin, ducks in on a close call and hides on
///            a death.
///   Pop_*    slides up: toast that pops on a coin and drops back with a bounce.
/// In the shop (no runner): slow sway, curious head tilts, looks round, peeks and pops.
/// Runs after PalJuice (it reads the gaze PalJuice set this frame).
/// </summary>
[DefaultExecutionOrder(160)]
public class PalStretch : MonoBehaviour
{
    public PalJuice juice;
    [Tooltip("The squash pivot (PalJuice.jelly). Its axes are the character's: +Z front, +Y up.")]
    public Transform jelly;
    [Range(0f, 1f), Tooltip("How far the neck swings (0 stiff .. 1 noodle).")]
    public float floppy = 0.6f;
    [Tooltip("How far the head turns with the eyes (degrees at full gaze).")]
    public Vector2 headGaze = new Vector2(16f, 9f);

    class Seg
    {
        public Transform t;
        public Quaternion rot;
        public Vector3 up, right, fwd;   // the character's axes in the parent's space
        public int level, depth;
        public float side, phase;
        public Vector3 ang, vel;         // x pitch (+ nods down), y yaw (+ to the character's right), z roll
        public float W => depth > 0 ? (float)level / depth : 1f;
        public bool Top => level == depth;
    }

    class Slide
    {
        public Transform t;
        public Vector3 pos, dir;
        public bool pop;                 // Pop_ (up) or Poke_ (front)
        public float x, v;
    }

    readonly List<Seg> segs = new List<Seg>();
    readonly List<Slide> slides = new List<Slide>();
    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests): the same run moves
    CoinCollector coins;
    DynamicPathGenerator gen;
    bool inited, hooked, hasYaw, wasOver;
    float lastYaw, stride, proud, duck, nextShop, lookT = -1f, lookYaw, tiltT = -1f, tiltRoll;

    void Awake() { Init(); }

    void Init()
    {
        if (inited) return;
        inited = true;
        if (juice == null) juice = GetComponent<PalJuice>();
        if (jelly == null) jelly = juice != null && juice.jelly != null ? juice.jelly : transform;
        foreach (Transform t in jelly.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (n.StartsWith("Neck_"))
            {
                Transform p = t.parent != null ? t.parent : t;
                var s = new Seg
                {
                    t = t, rot = t.localRotation,
                    up = p.InverseTransformDirection(jelly.up).normalized,
                    right = p.InverseTransformDirection(jelly.right).normalized,
                    fwd = p.InverseTransformDirection(jelly.forward).normalized,
                    phase = Random.value * 6.283f,
                };
                for (Transform a = t; a != null && a != jelly; a = a.parent) if (a.name.StartsWith("Neck_")) s.level++;
                float x = jelly.InverseTransformPoint(t.position).x;
                s.side = Mathf.Abs(x) < 0.03f ? 0f : Mathf.Sign(x);
                segs.Add(s);
            }
            else if (n.StartsWith("Poke_") || n.StartsWith("Pop_"))
            {
                Transform p = t.parent != null ? t.parent : t;
                bool pop = n.StartsWith("Pop_");
                slides.Add(new Slide { t = t, pos = t.localPosition, pop = pop, dir = p.InverseTransformDirection(pop ? jelly.up : jelly.forward) });
            }
        }
        // a chain's depth = the deepest level found under its root
        foreach (Seg s in segs)
        {
            int d = s.level;
            foreach (Seg o in segs) if (o.level > d && o.t.IsChildOf(s.t)) d = o.level;
            s.depth = d;
        }
        // the segments above a joint share the chain's depth (a child's own search already reached the tip)
        foreach (Seg s in segs)
            foreach (Seg o in segs)
                if (s.t.IsChildOf(o.t) && o.depth > s.depth) s.depth = o.depth;
        nextShop = Random.Range(1.2f, 2.5f);
    }

    void Start()
    {
        runner = GetComponentInParent<CubeRailRunner>();
        if (runner == null)
        {
            standIn = GetComponentInParent<RunStandIn>();
            if (standIn != null) { standIn.Landed += OnLanded; standIn.Tapped += OnTap; standIn.CoinTaken += OnCoin; }
            return;
        }
        coins = runner.GetComponent<CoinCollector>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner.Landed += OnLanded;
        runner.TapTaken += OnTap;
        if (coins != null) coins.CoinCollected += OnCoin;
        if (gen != null) gen.CloseCallAwarded += OnCloseCall;
        hooked = true;
    }

    void OnDestroy()
    {
        if (standIn != null) { standIn.Landed -= OnLanded; standIn.Tapped -= OnTap; standIn.CoinTaken -= OnCoin; }
        if (!hooked) return;
        if (runner != null) { runner.Landed -= OnLanded; runner.TapTaken -= OnTap; }
        if (coins != null) coins.CoinCollected -= OnCoin;
        if (gen != null) gen.CloseCallAwarded -= OnCloseCall;
    }

    // ------------------------------------------------------------------ events

    void OnLanded()
    {
        foreach (Seg s in segs) s.vel.x += 150f * s.W * Mathf.Lerp(0.4f, 1f, floppy);
        foreach (Slide l in slides) l.v -= l.pop ? 0.5f : 0.3f;
    }

    void OnTap(int _)
    {
        float side = Random.value < 0.5f ? -1f : 1f;
        foreach (Seg s in segs) { s.vel.x -= 120f * s.W; s.vel.z += 80f * side * s.W * (s.side == 0f ? 1f : s.side); }
        foreach (Slide l in slides) l.v += l.pop ? 0.9f : 0.4f;
    }

    void OnCoin(int score, Vector3 at)
    {
        foreach (Seg s in segs) if (s.Top) s.vel.x += 170f;   // a gulp
        foreach (Slide l in slides) l.v += l.pop ? 2.6f : 1.5f;
    }

    void OnCloseCall(int a, int b, int c)
    {
        proud = 1f; duck = 1f;
        foreach (Seg s in segs) s.vel.x -= 160f * s.W;
    }

    /// <summary>Shop / tests: a celebration (the unlock reveal).</summary>
    public void Cheer()
    {
        Init();
        foreach (Seg s in segs) { s.vel.x -= 200f * s.W; s.vel.z += 120f * s.W; }
        foreach (Slide l in slides) l.v += 2.6f;
    }

    // ------------------------------------------------------------------ update

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f || jelly == null) return;
        bool inRun = runner != null || standIn != null;
        bool running = runner != null ? runner.IsRunning && !runner.IsGameOver : standIn != null && standIn.IsRunning && !standIn.IsGameOver;
        bool over = runner != null ? runner.IsGameOver : standIn != null && standIn.IsGameOver;
        float runSpeed = runner != null ? runner.forwardSpeed : standIn != null ? standIn.forwardSpeed : 0f;
        if (over && !wasOver) foreach (Seg s in segs) s.vel.x += 120f * s.W;
        wasOver = over;
        float speed01 = running ? Mathf.Clamp01(runSpeed / 28f) : 0f;
        float t = Time.time;

        // the body's turn this frame (corners, the turret turning to the camera): the neck keeps going the old way
        Vector3 f = jelly.forward;
        float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        float dYaw = hasYaw ? Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw), -25f, 25f) : 0f;
        lastYaw = yaw; hasYaw = true;

        if (running) stride += dt * Mathf.Lerp(9f, 15f, speed01);
        if (proud > 0f) proud = Mathf.Max(0f, proud - dt / 0.7f);
        if (duck > 0f) duck = Mathf.Max(0f, duck - dt / 0.6f);
        if (!inRun) ShopIdle(dt);
        float lookW = 0f, tiltW = 0f;
        if (lookT >= 0f) { lookT += dt; lookW = Mathf.Sin(Mathf.Clamp01(lookT / 1.4f) * Mathf.PI); if (lookT > 1.4f) lookT = -1f; }
        if (tiltT >= 0f) { tiltT += dt; tiltW = Mathf.Sin(Mathf.Clamp01(tiltT / 1.1f) * Mathf.PI); if (tiltT > 1.1f) tiltT = -1f; }
        Vector2 gaze = juice != null ? juice.GazeNow : Vector2.zero;

        float amp = Mathf.Lerp(0.45f, 1.25f, floppy);
        float k = 95f, zeta = Mathf.Lerp(0.45f, 0.2f, floppy);
        foreach (Seg s in segs)
        {
            float w = s.W;
            Vector3 target = Vector3.zero;
            if (running)
            {
                target.x = 3.8f * amp * Mathf.Sin(stride - s.level * 0.8f);
                target.y = 2.5f * amp * Mathf.Sin(stride * 0.5f + s.phase) * w;
                target.x -= 4f * speed01 * w;                       // a little stretch into the speed
            }
            else if (!over)
            {
                target.x = 2.6f * amp * Mathf.Sin(t * 1.7f - s.level * 0.6f);
                target.y = 5f * amp * Mathf.Sin(t * 0.7f + s.phase) * w;
                target.z = 3f * amp * Mathf.Sin(t * 1.1f + s.phase) * w;
            }
            else { target.x = 26f * w; target.z = 9f * w * (s.side == 0f ? 1f : s.side); }
            target.x -= 12f * proud * w;
            if (s.Top)
            {
                target.y += -gaze.x * headGaze.x + lookYaw * lookW;
                target.x += -gaze.y * headGaze.y;
                target.z += tiltRoll * tiltW;
            }
            // follow-through: the upper segments keep pointing the old way, then spring after the body
            s.ang.y -= dYaw * 0.55f * w * floppy;
            s.ang.z += dYaw * 0.25f * w * floppy;
            s.vel += (-(s.ang - target) * k - s.vel * 2f * zeta * Mathf.Sqrt(k)) * dt;
            s.ang += s.vel * dt;
            s.ang = new Vector3(Mathf.Clamp(s.ang.x, -38f, 38f), Mathf.Clamp(s.ang.y, -40f, 40f), Mathf.Clamp(s.ang.z, -30f, 30f));
            s.t.localRotation = Quaternion.AngleAxis(s.ang.y, s.up) * Quaternion.AngleAxis(s.ang.x, s.right) * Quaternion.AngleAxis(s.ang.z, s.fwd) * s.rot;
        }

        foreach (Slide l in slides)
        {
            float rest;
            if (l.pop) rest = over ? 0.12f : 0f;
            else if (over) rest = -0.16f;
            else rest = (running ? 0.015f * Mathf.Sin(stride) : 0.012f * Mathf.Sin(t * 1.6f)) - 0.13f * Mathf.Sin(duck * Mathf.PI);
            float kk = l.pop ? 130f : 210f, z = l.pop ? 0.22f : 0.33f;
            l.v += (-(l.x - rest) * kk - l.v * 2f * z * Mathf.Sqrt(kk)) * dt;
            l.x += l.v * dt;
            if (l.pop) { if (l.x < -0.03f) { l.x = -0.03f; l.v = Mathf.Abs(l.v) * 0.35f; } l.x = Mathf.Min(l.x, 0.34f); }
            else l.x = Mathf.Clamp(l.x, -0.2f, 0.14f);
            l.t.localPosition = l.pos + l.dir * l.x;
        }
    }

    // In the shop / menus (no runner): looks round, tilts the head, bobs, peeks and pops.
    void ShopIdle(float dt)
    {
        nextShop -= dt;
        if (nextShop > 0f) return;
        nextShop = Random.Range(2f, 3.8f);
        float r = Random.value;
        if (r < 0.3f) { lookT = 0f; lookYaw = Random.Range(18f, 28f) * (Random.value < 0.5f ? -1f : 1f); }
        else if (r < 0.55f) { tiltT = 0f; tiltRoll = Random.Range(10f, 16f) * (Random.value < 0.5f ? -1f : 1f); }
        else if (r < 0.8f) { foreach (Seg s in segs) s.vel.x -= 130f * s.W; foreach (Slide l in slides) l.v += 2.2f; }
        else { duck = 1f; foreach (Seg s in segs) s.vel.x += 90f * s.W; }
    }

    /// <summary>For tests: a one-line state.</summary>
    public string State()
    {
        string a = "";
        foreach (Seg s in segs) a += $" {s.t.name}(L{s.level}/{s.depth}) {s.ang.x:0},{s.ang.y:0},{s.ang.z:0}";
        foreach (Slide l in slides) a += $" {l.t.name} {l.x:0.00}";
        return "neck" + a;
    }
}
