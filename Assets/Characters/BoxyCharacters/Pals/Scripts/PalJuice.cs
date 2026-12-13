using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pals (BoxyCharacters/Pals): the game feel of a boxy Paper.io-style buddy. Bones are found by name in the FBX
/// (pals_kit.py) and every motion is a rotation / scale / nudge about the CHARACTER's own axes (the Jelly frame: +Z front,
/// +Y up), so it never depends on how a bone's local axes came out of the FBX.
///   Body (Jelly, pivot on the leg)  a jelly spring: squash on landing, stretch on a tap, a pop on a coin, a run bounce,
///                                   breathing and a happy hop in the shop. `squish` 0..1 = how soft the toy is.
///   Blink_* (eyes)   squashed with HeroCharacter's blink rhythm (its eye probe), wide on a close call, shut tight on a death,
///                    a wink in the shop.
///   Pupil_*          slide over the eye (rotation about the eye ball's centre): HeroCharacter's gaze down the leg plus a
///                    glance at the player now and then (camera), wander, dilate on a coin.
///   Brow_*           lift on a coin / close call.        Mouth  squeezed shut to `mouthClosed`, chomps on a coin, gasps on death.
///   Jaw (beaks)      snaps on a coin.                     Tongue hidden, flicks out on a coin (Ribbit).
///   Flap_*           wings / flippers / arms beat (`flapHz`), a burst on a tap.   Wag_*  tails swing.   Nod_*  a whale tail beat.
///   Swing_*          a held hammer / stalk swings; every 8th coin a full twirl.   Punch_*  gloves jab on taps.
///   Pulse_*          speaker / spout / sparkle pump to a beat, pop on a coin.     Jiggle_*  springy ears / antennae / cherries.
///   Spin_*           the whole prop rolls about the run axis (Stormhammer): a springy quarter-turn ratchet on every tap, a full
///                    roll on every 8th coin / a cheer.
///   Wheel_<pos>_<r>  car wheels: roll with the run speed (r = radius in cm, so big wheels turn slower), rev on taps / coins /
///                    cheers and on shop hops.
///   Hair_NN_k        not here: CubeCharacterControl (wind) + CubeHero (gravity).
/// Emission (PalToy's _EmitBoost): `emitFlicker` = candle flicker (Jack), `emitBeat` = LEDs on the beat (Beep); _Flash on close calls.
/// Runs after HeroCharacter (it reads the blink probe and the gaze it set this frame).
/// </summary>
[DefaultExecutionOrder(150)]
public class PalJuice : MonoBehaviour
{
    [System.Serializable]
    public class Eye
    {
        public Transform blink, pupil, brow;
        [Tooltip("Pupil slide limits, degrees about the eye ball's centre.")]
        public float yaw = 7f, up = 6f, down = 5f;
    }

    public HeroCharacter hero;
    [Tooltip("The squash pivot (on the leg, under the model). Its axes are the character's: +Z front, +Y up.")]
    public Transform jelly;
    public SkinnedMeshRenderer body;
    public Eye[] eyes = new Eye[0];
    public Transform mouth, jaw, tongue;
    [Range(0.05f, 1f)] public float mouthClosed = 0.3f;

    [Header("Feel")]
    [Range(0f, 1f)] public float squish = 0.7f;
    public float flapHz = 3f;
    [Range(0f, 1f)] public float emitFlicker;
    [Range(0f, 1f)] public float emitBeat;
    [Tooltip("Glance at the player every this many seconds (random in range).")]
    public Vector2 glanceEvery = new Vector2(2.5f, 5.5f);

    class Bone
    {
        public Transform t;
        public Quaternion rot; public Vector3 pos, scale;
        public Vector3 up, right, fwd;   // the character's axes in the parent's space
        public int upAxis, fwdAxis;      // the bone's local axis closest to the character's up / front
        public float side, phase;        // side: +1 / -1 by the character's x, 0 in the middle
        public Vector2 ang, vel;         // spring (Jiggle)
        public float radius = 0.17f, roll;  // Wheel_
    }

    readonly List<Bone> flaps = new List<Bone>(), wags = new List<Bone>(), swings = new List<Bone>(), punches = new List<Bone>(),
                        pulses = new List<Bone>(), jiggles = new List<Bone>(), nods = new List<Bone>(), spins = new List<Bone>();
    float spinAng, spinVel, spinTarget;
    readonly List<Bone> wheels = new List<Bone>();
    float wheelRev;
    Bone[] blinkB, pupilB, browB;
    Bone mouthB, jawB, tongueB;
    Vector3 jellyScale, jellyPos;
    MaterialPropertyBlock block;
    static readonly int EmitId = Shader.PropertyToID("_EmitBoost"), FlashId = Shader.PropertyToID("_Flash");

    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests): the same run moves
    CoinCollector coins;
    DynamicPathGenerator gen;
    bool inited, hooked, wasOver;

    // state
    float s, sv;                 // body squash (+) / stretch (-) spring
    float lean, leanV;           // roll wobble (deg)
    float stride, beat, flapBurst, wide, flash, mouthOpen, mouthT, chomp, tongueT = -1f, dilate, browUp, wagExcite;
    float twirlT = -1f, nextGlance, glanceT = -1f, nextShopMove, winkT = -1f, gasp;
    int coinCount, punchSide = 1, winkEye;
    readonly float[] punchT = { -1f, -1f };
    Vector2 gaze, gazeVel, glanceDir, wander;

    void Awake() { Init(); }

    void Init()
    {
        if (inited) return;
        inited = true;
        if (hero == null) hero = GetComponent<HeroCharacter>();
        if (jelly == null) jelly = transform;
        jellyScale = jelly.localScale; jellyPos = jelly.localPosition;
        block = new MaterialPropertyBlock();
        var all = jelly.GetComponentsInChildren<Transform>(true);
        foreach (Transform t in all)
        {
            string n = t.name;
            if (n.StartsWith("Flap_")) flaps.Add(Make(t));
            else if (n.StartsWith("Wag_")) wags.Add(Make(t));
            else if (n.StartsWith("Swing_")) swings.Add(Make(t));
            else if (n.StartsWith("Punch_")) punches.Add(Make(t));
            else if (n.StartsWith("Pulse_")) pulses.Add(Make(t));
            else if (n.StartsWith("Jiggle_")) jiggles.Add(Make(t));
            else if (n.StartsWith("Nod_")) nods.Add(Make(t));
            else if (n.StartsWith("Spin_")) spins.Add(Make(t));
            else if (n.StartsWith("Wheel_"))
            {
                Bone w = Make(t);
                int us = n.LastIndexOf('_');
                if (us > 0 && int.TryParse(n.Substring(us + 1), out int cm) && cm > 0) w.radius = cm / 100f;
                wheels.Add(w);
            }
        }
        blinkB = new Bone[eyes.Length]; pupilB = new Bone[eyes.Length]; browB = new Bone[eyes.Length];
        for (int i = 0; i < eyes.Length; i++)
        {
            if (eyes[i].blink != null) blinkB[i] = Make(eyes[i].blink);
            if (eyes[i].pupil != null) pupilB[i] = Make(eyes[i].pupil);
            if (eyes[i].brow != null) browB[i] = Make(eyes[i].brow);
        }
        if (mouth != null) mouthB = Make(mouth);
        if (jaw != null) jawB = Make(jaw);
        if (tongue != null) tongueB = Make(tongue);
        nextGlance = Random.Range(glanceEvery.x, glanceEvery.y);
        nextShopMove = Random.Range(1.5f, 3f);
    }

    Bone Make(Transform t)
    {
        Transform p = t.parent != null ? t.parent : t;
        var b = new Bone
        {
            t = t, rot = t.localRotation, pos = t.localPosition, scale = t.localScale,
            up = p.InverseTransformDirection(jelly.up).normalized,
            right = p.InverseTransformDirection(jelly.right).normalized,
            fwd = p.InverseTransformDirection(jelly.forward).normalized,
            upAxis = Closest(t, jelly.up), fwdAxis = Closest(t, jelly.forward),
            phase = Random.value * 6.283f,
        };
        float x = jelly.InverseTransformPoint(t.position).x;
        b.side = Mathf.Abs(x) < 0.03f ? 0f : Mathf.Sign(x);
        return b;
    }

    static int Closest(Transform t, Vector3 dir)
    {
        float x = Mathf.Abs(Vector3.Dot(t.right, dir)), y = Mathf.Abs(Vector3.Dot(t.up, dir)), z = Mathf.Abs(Vector3.Dot(t.forward, dir));
        return x >= y && x >= z ? 0 : y >= z ? 1 : 2;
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
        sv += 3.4f * Mathf.Lerp(0.35f, 1f, squish);
        foreach (Bone j in jiggles) j.vel.x += 260f;
    }

    void OnTap(int _)
    {
        sv -= 2.2f * Mathf.Lerp(0.3f, 1f, squish);
        punchSide = -punchSide;
        leanV += 120f * punchSide;
        flapBurst = 1f;
        if (punches.Count > 0) punchT[punchSide > 0 ? 0 : 1] = 0f;
        foreach (Bone j in jiggles) j.vel.y += 200f * punchSide;
        if (spins.Count > 0) spinTarget += 90f;
        wheelRev += 0.8f;
    }

    void OnCoin(int score, Vector3 at)
    {
        coinCount++;
        sv -= 0.9f * Mathf.Lerp(0.3f, 1f, squish);
        chomp = 1f; dilate = 1f; browUp = Mathf.Max(browUp, 0.6f); wagExcite = 1f;
        if (tongueB != null) tongueT = 0f;
        foreach (Bone p in pulses) p.vel.x = 1f;   // pop (vel.x used as the pop amount)
        foreach (Bone j in jiggles) j.vel.x += 90f;
        if (swings.Count > 0 && coinCount % 8 == 0) twirlT = 0f;
        if (spins.Count > 0 && coinCount % 8 == 0) spinTarget += 360f;
        wheelRev += 0.25f;
    }

    void OnCloseCall(int a, int b, int c)
    {
        wide = 1f; flash = 1f; browUp = 1f;
        sv -= 2.6f * Mathf.Lerp(0.4f, 1f, squish);
        if (Random.value < 0.6f) { glanceT = 0f; glanceDir = Vector2.zero; }   // "did you see that?"
    }

    /// <summary>Shop / tests: a celebration (the unlock reveal).</summary>
    public void Cheer()
    {
        Init();
        sv -= 3.2f; flapBurst = 1f; chomp = 1f; wagExcite = 1f; browUp = 1f; wide = 0.6f;
        if (tongueB != null) tongueT = 0f;
        if (swings.Count > 0) twirlT = 0f;
        if (spins.Count > 0) spinTarget += 360f;
        wheelRev += 1.6f;
        foreach (Bone p in pulses) p.vel.x = 1f;
        foreach (Bone j in jiggles) j.vel.x -= 200f;
    }

    // ------------------------------------------------------------------ update

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;
        bool inRun = runner != null || standIn != null;
        bool running = runner != null ? runner.IsRunning && !runner.IsGameOver : standIn != null && standIn.IsRunning && !standIn.IsGameOver;
        bool over = runner != null ? runner.IsGameOver : standIn != null && standIn.IsGameOver;
        float runSpeed = runner != null ? runner.forwardSpeed : standIn != null ? standIn.forwardSpeed : 0f;
        if (over && !wasOver) { sv += 4.5f; gasp = 1f; flash = 0.5f; }
        wasOver = over;
        float speed01 = running ? Mathf.Clamp01(runSpeed / 28f) : 0f;
        float t = Time.time;

        if (!inRun) ShopIdle(dt);

        // ---- body: a jelly spring with a run bounce / breathing as its moving rest
        float k = 240f, zeta = Mathf.Lerp(0.5f, 0.17f, squish);
        float rest = 0f;
        if (running) { stride += dt * Mathf.Lerp(9f, 15f, speed01); rest = squish * 0.028f * Mathf.Sin(stride); }
        else if (!over) rest = 0.012f * Mathf.Sin(t * 2.3f) * (0.5f + squish);
        else rest = 0.1f * squish;
        sv += (-(s - rest) * k - sv * 2f * zeta * Mathf.Sqrt(k)) * dt;
        s += sv * dt;
        s = Mathf.Clamp(s, -0.32f, 0.38f);
        float xz = 1f / Mathf.Sqrt(Mathf.Max(0.3f, 1f - s));
        leanV += (-lean * 150f - leanV * 9f) * dt;
        lean = Mathf.Clamp(lean + leanV * dt, -9f, 9f);
        jelly.localScale = Vector3.Scale(jellyScale, new Vector3(xz, 1f - s, xz));
        jelly.localPosition = jellyPos;
        jelly.localRotation = Quaternion.AngleAxis(lean * (0.4f + 0.6f * squish), Vector3.forward);

        // ---- eyes
        float open = 1f;
        if (hero != null && hero.eyeOpen != null)
        {
            Vector3 ps = hero.eyeOpen.localScale;
            open = ps.x > 1e-4f ? Mathf.Clamp(ps.y / ps.x, 0.05f, 1.3f) : 1f;
        }
        if (over) open = 0.12f;
        if (wide > 0f) wide = Mathf.Max(0f, wide - dt / 0.6f);
        float w = 1f + 0.2f * Mathf.Sin(wide * Mathf.PI);
        if (dilate > 0f) dilate = Mathf.Max(0f, dilate - dt / 0.35f);
        if (winkT >= 0f) { winkT += dt; if (winkT > 0.45f) winkT = -1f; }
        UpdateGaze(dt, running, t);
        for (int i = 0; i < eyes.Length; i++)
        {
            float o = open;
            if (winkT >= 0f && i == winkEye) o = Mathf.Min(o, Mathf.Lerp(1f, 0.06f, Mathf.Sin(Mathf.Clamp01(winkT / 0.45f) * Mathf.PI)));
            Bone b = blinkB[i];
            if (b != null)
            {
                Vector3 sc = b.scale * w;
                sc[b.upAxis] = b.scale[b.upAxis] * w * o;
                b.t.localScale = sc;
            }
            Bone p = pupilB[i];
            if (p != null)
            {
                Eye e = eyes[i];
                float yaw = -gaze.x * e.yaw, pitch = -gaze.y * (gaze.y > 0f ? e.up : e.down);
                p.t.localRotation = Quaternion.AngleAxis(yaw, p.up) * Quaternion.AngleAxis(pitch, p.right) * p.rot;
                float d = 1f + 0.16f * Mathf.Sin(dilate * Mathf.PI);
                Vector3 sc = p.scale * d; sc[p.fwdAxis] = p.scale[p.fwdAxis];
                p.t.localScale = sc;
            }
            Bone br = browB[i];
            if (br != null)
            {
                float lift = 0.045f * browUp - 0.02f * (1f - o);
                br.t.localPosition = br.pos + br.up * lift;
                br.t.localRotation = Quaternion.AngleAxis(-br.side * 8f * browUp, br.fwd) * br.rot;
            }
        }
        if (browUp > 0f) browUp = Mathf.Max(0f, browUp - dt / 0.8f);

        // ---- mouth, jaw, tongue
        if (chomp > 0f) chomp = Mathf.Max(0f, chomp - dt / 0.22f);
        if (gasp > 0f && !over) gasp = Mathf.Max(0f, gasp - dt / 0.5f);
        float smile = 0f;
        if (mouthT >= 0f) { mouthT += dt; smile = Mathf.Sin(Mathf.Clamp01(mouthT / 0.9f) * Mathf.PI); if (mouthT > 0.9f) mouthT = -1f; }
        float m = Mathf.Max(Mathf.Sin(chomp * Mathf.PI), Mathf.Max(smile * 0.7f, gasp));
        mouthOpen = Mathf.MoveTowards(mouthOpen, m, dt * 12f);
        if (mouthB != null)
        {
            Vector3 sc = mouthB.scale;
            sc[mouthB.upAxis] = mouthB.scale[mouthB.upAxis] * Mathf.Lerp(mouthClosed, 1.08f, mouthOpen);
            mouthB.t.localScale = sc;
        }
        if (jawB != null) jawB.t.localRotation = Quaternion.AngleAxis(26f * mouthOpen, jawB.right) * jawB.rot;
        if (tongueB != null)
        {
            float f = 0f;
            if (tongueT >= 0f)
            {
                tongueT += dt;
                f = tongueT < 0.07f ? tongueT / 0.07f : Mathf.Clamp01(1f - (tongueT - 0.07f) / 0.2f);
                if (tongueT > 0.3f) tongueT = -1f;
            }
            tongueB.t.localScale = tongueB.scale * Mathf.Max(0.001f, f);
        }

        // ---- wings / flippers / arms
        if (flapBurst > 0f) flapBurst = Mathf.Max(0f, flapBurst - dt / 0.5f);
        float flapAmp = Mathf.Lerp(10f, 20f, speed01) + 26f * flapBurst + (over ? -8f : 0f);
        float hz = flapHz * (running ? 1.4f : 1f) * (1f + flapBurst);
        foreach (Bone b in flaps)
        {
            b.phase += dt * hz * 6.283f;
            float a = flapAmp * Mathf.Sin(b.phase) * (b.side == 0f ? 1f : b.side);
            b.t.localRotation = Quaternion.AngleAxis(a, b.fwd) * b.rot;
        }
        // ---- tails
        if (wagExcite > 0f) wagExcite = Mathf.Max(0f, wagExcite - dt / 1.2f);
        foreach (Bone b in wags)
        {
            b.phase += dt * (2.2f + 4f * wagExcite) * 6.283f;
            b.t.localRotation = Quaternion.AngleAxis((16f + 14f * wagExcite) * Mathf.Sin(b.phase), b.up) * b.rot;
        }
        foreach (Bone b in nods)
        {
            b.phase += dt * (running ? 2.6f : 1.4f) * 6.283f;
            b.t.localRotation = Quaternion.AngleAxis(18f * Mathf.Sin(b.phase), b.right) * b.rot;
        }
        // ---- the spinning prop: an under-damped spring onto the target, so each quarter turn clicks past and settles back
        if (spins.Count > 0)
        {
            const float ks = 420f;
            spinVel += ((spinTarget - spinAng) * ks - spinVel * 2f * 0.42f * Mathf.Sqrt(ks)) * dt;
            spinAng += spinVel * dt;
            if (spinTarget >= 3600f) { spinTarget -= 3600f; spinAng -= 3600f; }
            foreach (Bone b in spins) b.t.localRotation = Quaternion.AngleAxis(spinAng, b.fwd) * b.rot;
        }
        // ---- car wheels: roll at the run speed (capped so the hub star still reads instead of strobing) plus a rev burst
        if (wheels.Count > 0)
        {
            float v = running ? Mathf.Max(runSpeed, 0f) : 0f;
            wheelRev = Mathf.Max(0f, wheelRev - wheelRev * 2.2f * dt - 0.05f * dt);
            foreach (Bone b in wheels)
            {
                float degPerSec = Mathf.Min(v / b.radius * Mathf.Rad2Deg, 1100f) + wheelRev * 900f;
                b.roll = Mathf.Repeat(b.roll + degPerSec * dt, 360f);
                b.t.localRotation = Quaternion.AngleAxis(b.roll, b.right) * b.rot;
            }
        }
        // ---- held props
        float twirl = 0f;
        if (twirlT >= 0f) { twirlT += dt; float u = Mathf.Clamp01(twirlT / 0.55f); twirl = 360f * u * u * (3f - 2f * u); if (twirlT > 0.55f) twirlT = -1f; }
        foreach (Bone b in swings)
        {
            b.phase += dt * (running ? 1.8f : 1.1f) * 6.283f;
            float a = 11f * Mathf.Sin(b.phase) + twirl + (over ? 25f : 0f);
            b.t.localRotation = Quaternion.AngleAxis(a, b.right) * b.rot;
        }
        for (int i = 0; i < punches.Count; i++)
        {
            Bone b = punches[i];
            int slot = b.side >= 0f ? 0 : 1;
            float jab = 0f;
            if (punchT[slot] >= 0f)
            {
                punchT[slot] += dt;
                float u = punchT[slot];
                jab = u < 0.06f ? u / 0.06f : Mathf.Clamp01(1f - (u - 0.06f) / 0.22f);
                if (u > 0.3f) punchT[slot] = -1f;
            }
            float bob = 0.02f * Mathf.Sin(t * 5f + slot * 3.1f);
            b.t.localPosition = b.pos + b.fwd * (0.2f * jab) + b.up * bob;
            b.t.localRotation = Quaternion.AngleAxis(-20f * jab * (b.side == 0f ? 1f : b.side), b.up) * b.rot;
        }
        // ---- pulses (speaker, spout, sparkle)
        beat += dt * (running ? 2.2f : 1.3f);
        float beatShape = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(beat * 6.283f)), 6f);
        foreach (Bone b in pulses)
        {
            b.vel.x = Mathf.Max(0f, b.vel.x - dt / 0.3f);
            float pop = Mathf.Sin(b.vel.x * Mathf.PI) * 0.35f;
            b.t.localScale = b.scale * (1f + 0.13f * beatShape + pop);
        }
        // ---- springy bits
        foreach (Bone b in jiggles)
        {
            Vector2 target = new Vector2(Mathf.Sin(t * 1.7f + b.phase) * 3f, Mathf.Sin(t * 1.3f + b.phase * 1.7f) * 4f);
            if (running) target += new Vector2(-6f * speed01, 0f);
            b.vel += (-(b.ang - target) * 170f - b.vel * 7f) * dt;
            b.vel.x -= sv * 60f * dt;   // the body's squash throws them
            b.ang += b.vel * dt;
            b.ang = Vector2.ClampMagnitude(b.ang, 38f);
            b.t.localRotation = Quaternion.AngleAxis(b.ang.x, b.right) * Quaternion.AngleAxis(b.ang.y, b.fwd) * b.rot;
        }

        // ---- glow bits + flash
        if (flash > 0f) flash = Mathf.Max(0f, flash - dt / 0.3f);
        if (body != null && (emitFlicker > 0f || emitBeat > 0f || flash > 0f || block.GetFloat(FlashId) > 0f))
        {
            float boost = 1f;
            if (emitFlicker > 0f) boost += emitFlicker * ((Mathf.PerlinNoise(t * 7f, 0.3f) - 0.5f) * 1.1f + (Mathf.PerlinNoise(t * 23f, 4.1f) - 0.5f) * 0.4f);
            if (emitBeat > 0f) boost += emitBeat * (beatShape * 1.2f - 0.25f);
            body.GetPropertyBlock(block);
            block.SetFloat(EmitId, Mathf.Max(0.2f, boost));
            block.SetFloat(FlashId, flash * 0.55f);
            body.SetPropertyBlock(block);
        }
    }

    void UpdateGaze(float dt, bool running, float t)
    {
        Vector2 target = hero != null ? Vector2.ClampMagnitude(hero.Gaze, 1f) : Vector2.zero;
        // a glance at the player: the camera, seen from the eyes
        nextGlance -= dt;
        if (glanceT < 0f && nextGlance <= 0f) { glanceT = 0f; nextGlance = Random.Range(glanceEvery.x, glanceEvery.y); }
        if (glanceT >= 0f)
        {
            glanceT += dt;
            Camera cam = hero != null && hero.viewCamera != null ? hero.viewCamera : Camera.main;
            if (cam != null)
            {
                Vector3 toCam = cam.orthographic ? -cam.transform.forward : (cam.transform.position - jelly.position).normalized;
                Vector3 d = jelly.InverseTransformDirection(toCam);
                // Gaze.x > 0 = the character's left (-x)
                glanceDir = new Vector2(Mathf.Clamp(-d.x * 2.2f, -1f, 1f), Mathf.Clamp(d.y * 1.8f, -0.6f, 1f));
                // camera behind (running away from it): only a small side glance, never a look back over the shoulder
                if (d.z < 0f) glanceDir *= Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(-d.z * 1.5f));
            }
            float g = Mathf.Sin(Mathf.Clamp01(glanceT / (running ? 0.9f : 1.6f)) * Mathf.PI);
            target = Vector2.Lerp(target, glanceDir, Mathf.Clamp01(g * 1.6f));
            if (glanceT > (running ? 0.9f : 1.6f)) glanceT = -1f;
        }
        // small saccades when nothing else is going on
        if (Random.value < dt * 0.8f) wander = new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(-0.2f, 0.25f));
        target += wander * (running ? 0.25f : 0.6f);
        gaze = Vector2.SmoothDamp(gaze, Vector2.ClampMagnitude(target, 1f), ref gazeVel, 0.06f, Mathf.Infinity, dt);
    }

    // In the shop / menus (no runner): breathing, a happy hop, a wink, a smile, a little show-off.
    void ShopIdle(float dt)
    {
        nextShopMove -= dt;
        if (nextShopMove > 0f) return;
        nextShopMove = Random.Range(2.2f, 4.2f);
        float r = Random.value;
        if (r < 0.3f) { sv -= 2.4f * Mathf.Lerp(0.5f, 1f, squish); flapBurst = 0.8f; wheelRev += 1.2f; foreach (Bone j in jiggles) j.vel.x -= 160f; }   // hop
        else if (r < 0.5f && eyes.Length >= 2) { winkT = 0f; winkEye = Random.Range(0, eyes.Length); mouthT = 0f; }
        else if (r < 0.7f) { mouthT = 0f; wagExcite = 1f; }
        else if (r < 0.85f)
        {
            if (tongueB != null) tongueT = 0f;
            else if (punches.Count > 0) { punchSide = -punchSide; punchT[punchSide > 0 ? 0 : 1] = 0f; }
            else if (swings.Count > 0) twirlT = 0f;
            else if (spins.Count > 0) spinTarget += 90f;
            else { chomp = 1f; foreach (Bone p in pulses) p.vel.x = 1f; }
        }
        else { glanceT = 0f; }
    }

    /// <summary>Previews (edit mode too): the rest pose - eyes open, mouth closed to its smile, tongue in, body unsquashed.</summary>
    public void PoseRest()
    {
        Init();
        jelly.localScale = jellyScale; jelly.localPosition = jellyPos; jelly.localRotation = Quaternion.identity;
        for (int i = 0; i < eyes.Length; i++)
        {
            if (blinkB[i] != null) blinkB[i].t.localScale = blinkB[i].scale;
            if (pupilB[i] != null) { pupilB[i].t.localRotation = pupilB[i].rot; pupilB[i].t.localScale = pupilB[i].scale; }
            if (browB[i] != null) { browB[i].t.localPosition = browB[i].pos; browB[i].t.localRotation = browB[i].rot; }
        }
        if (mouthB != null) { Vector3 sc = mouthB.scale; sc[mouthB.upAxis] *= mouthClosed; mouthB.t.localScale = sc; }
        if (jawB != null) jawB.t.localRotation = jawB.rot;
        if (tongueB != null) tongueB.t.localScale = tongueB.scale * 0.001f;
    }

    /// <summary>Where the eyes look this frame (x > 0 = the character's left, y > 0 = up); PalStretch turns a neck's head with it.</summary>
    public Vector2 GazeNow => gaze;

    /// <summary>For tests: a one-line state.</summary>
    public string State() => $"squash {s:0.00} lean {lean:0.0} gaze {gaze.x:0.00},{gaze.y:0.00} mouth {mouthOpen:0.00} coins {coinCount} bones f{flaps.Count} w{wags.Count} s{swings.Count} p{punches.Count} u{pulses.Count} j{jiggles.Count} n{nods.Count}";
}
