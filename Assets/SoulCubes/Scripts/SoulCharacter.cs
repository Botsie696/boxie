using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Soul cubes: the personality of a character cube from the shop (CubeSkin.characterPrefab). Works in two places:
///   - in a run (spawned by SkinApplier on the runner's CubeMesh, so it rolls with it): hides the plain cube (and 3.7's
///     PlayerTotem), mirrors the cube's visibility (the death shatter / restart hide it), and reacts to the game -
///     a squash on landing, an effort squint on a tap, surprise then a grin on a close call, a happy squint on a coin,
///     a wince on a crash, a determined look at speed; the pupils look down the leg and swing to the next one near a corner
///   - in the shop (no runner): looks where it is going, glances at the camera, breathes, yawns, blinks
/// The face (eyes, brows, mouth, cheeks...) sits on whichever of the front / left / right faces is turned most toward the
/// camera - camera D looks from behind, so a front-only face would rarely be seen - and only moves there inside a blink.
/// Rigid accessories (ears, crown, hat) sway on springs; SoulCloth does the cloth. Purely visual.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(975)]   // after RunnerVisualRig (0) / PlayerTotem (960), before SoulCloth (980)
public class SoulCharacter : MonoBehaviour
{
    [Header("Parts")]
    [Tooltip("Squash / breathing scale is played on this (the body, face, hat and cloth all ride on it).")]
    public Transform rig;
    public Renderer bodyRenderer;
    [Tooltip("Turned to the face the eyes are on: +Z = out of that face, +Y = the head.")]
    public Transform faceRoot;
    public Transform[] eyeWhites = new Transform[0];
    public Transform[] pupils = new Transform[0];
    [Tooltip("Small highlights on the pupils (move with them, never squash below a dot).")]
    public Transform[] shines = new Transform[0];
    [Tooltip("Left then right.")]
    public Transform[] brows = new Transform[0];
    public Transform[] cheeks = new Transform[0];
    [Tooltip("Drawn by code: a line that smiles, frowns and opens.")]
    public MeshFilter mouth;
    [Tooltip("Optional teeth (children of the mouth, pivot at the gum, 1 unit = localScale.y long, pointing down): upper ones " +
             "hang from the upper lip, lower ones stand on the lower lip. They follow the grin and shrink away in a closed / O mouth.")]
    public Transform[] upperTeeth = new Transform[0];
    public Transform[] lowerTeeth = new Transform[0];
    [Tooltip("Optional: a raised lip band drawn round the mouth (child of the mouth, body colour).")]
    public MeshFilter lips;
    [Range(0f, 0.08f)] public float lipWidth = 0.03f;
    [Tooltip("Rigid accessories that sway on a spring when the body moves (pivot at their base).")]
    public Transform[] wobblers = new Transform[0];
    [Tooltip("Accessories that twitch now and then (cat ears).")]
    public Transform[] twitchers = new Transform[0];
    public SoulCloth[] cloths = new SoulCloth[0];

    [Header("Personality")]
    [Tooltip("How open the eyes are at rest (sleepy < 1).")]
    [Range(0.2f, 1.2f)] public float eyeOpen = 1f;
    [Tooltip("Brow angle at rest: + = determined (inner ends down), - = worried.")]
    [Range(-25f, 25f)] public float browTilt = 0f;
    [Range(-1f, 1f)] public float smile = 0.6f;
    [Range(0.04f, 0.6f)] public float mouthWidth = 0.14f;
    [Tooltip("How open the mouth is at rest (a big toothy grin > 0).")]
    [Range(0f, 1f)] public float restMouthOpen = 0f;
    [Tooltip("How far the mouth's corners lift on a full smile.")]
    [Range(0.01f, 0.15f)] public float mouthCurve = 0.035f;
    [Tooltip("How far the lower lip drops on a fully open mouth.")]
    [Range(0.04f, 0.3f)] public float mouthDrop = 0.085f;
    public Vector2 blinkEvery = new Vector2(2.2f, 5.5f);
    [Range(0.06f, 0.6f)] public float blinkSeconds = 0.13f;
    [Tooltip("Chance a blink is a slow, contented one (cats).")]
    [Range(0f, 1f)] public float slowBlinkChance = 0.1f;
    [Tooltip("Seconds between yawns while idle or slow (0 = never).")]
    public float yawnEvery = 0f;
    [Tooltip("Idle breathing bounce.")]
    [Range(0f, 0.06f)] public float breathe = 0.018f;
    [Tooltip("Squash on landing a roll.")]
    [Range(0f, 0.3f)] public float landSquash = 0.12f;
    [Range(0f, 1f)] public float cheekGlow = 0.6f;

    [Header("Eyes")]
    [Range(0f, 0.15f)] public float maxPupilOffset = 0.045f;
    [Range(1f, 20f)] public float lookAhead = 7f;
    [Range(0f, 0.6f)] public float switchMargin = 0.18f;
    [Tooltip("Face the camera from the front / left / right face (off = always the front).")]
    public bool faceFollowsCamera = true;
    [Tooltip("Camera the face turns to (empty = Camera.main). The shop sets its stage camera here.")]
    public Camera viewCamera;
    [Tooltip("Show / hide with the runner's plain cube (death shatter, restart). Off = always shown (3.12's debug character " +
             "slot switches the cube off for good).")]
    public bool mirrorCubeVisibility = true;

    [Header("Alive")]
    [Tooltip("How strongly the extra life plays: rushing at speed, whoa at corners, a hup on changing sides, leaning, " +
             "idle faces (smirk, whistle, hum), a dazed spin on a crash.")]
    [Range(0f, 1.5f)] public float expressiveness = 1f;
    [Tooltip("Seconds between idle / shop faces (smirk, whistle, hum, grin, surprise).")]
    public Vector2 idleFaceEvery = new Vector2(2.2f, 4.5f);

    enum Emotion { None, Happy, Effort, Surprised, Hurt, Yawn, Whoa, Hup, Smirk, Whistle, Hum, Oof }

    static readonly Vector3[] Faces = { Vector3.forward, Vector3.right, Vector3.left };

    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests): feelings on rolls, landings, coins
    DynamicPathGenerator gen;
    CoinCollector coins;
    MeshRenderer cubeRenderer;
    readonly List<Renderer> hidden = new List<Renderer>();
    readonly List<Renderer> mine = new List<Renderer>();
    bool shownState = true, hookedUp;

    Vector3[] eyeScale, pupilScale, pupilBase, shineBase, browBase, cheekScale;
    Quaternion[] wobbleBase, twitchBase;
    Vector3[] wobbleAngle, wobbleVel;
    float[] twitchT, twitchNext;
    Vector3 rigScale, rigPos, lastPos, lastVel, accSmooth;

    Vector2 gaze, gazeVel;
    float nextBlink, blinkT = -1f, blinkLen, squash, nextYawn, nextGlance, glanceT;
    int face, pendingFace = -1;
    Emotion emotion;
    float emotionT, emotionLen;
    Emotion queued; float queuedLen;

    // the face's current mood (smoothed)
    float mOpen = 1f, mBrowY, mBrowTilt, mSmile, mMouthOpen, mMouthW, mCheek, mPupil = 1f;
    // the extra life: O-mouth, crooked mouth, one brow up, lips flapping in the wind, body lean / stretch
    float mRound, mSkew, mBrowAsym, mFlutter, lean, leanVel, pitch, stretch;
    float side = 1f;                 // which way the current emotion leans (+1 / -1)
    int lastSeg = -1, lastSide = -1;
    float nextShow;
    Quaternion rigRot = Quaternion.identity;
    Mesh mouthMesh, lipsMesh;
    Vector3[] mouthVerts, lipVerts, upperTeethScale, lowerTeethScale;
    const int MouthSegs = 10;

    void Awake() => Init();

    bool initialised;

    /// <summary>Set up (Awake does this; editor previews call it on an instance that never woke).</summary>
    public void Init()
    {
        if (initialised) return;
        initialised = true;
        if (rig == null) rig = transform;
        rigScale = rig.localScale;
        rigPos = rig.localPosition;
        rigRot = rig.localRotation;
        nextShow = Random.Range(1f, 2.5f);
        Cache(eyeWhites, out eyeScale);
        Cache(pupils, out pupilScale);
        pupilBase = Positions(pupils);
        shineBase = Positions(shines);
        browBase = Positions(brows);
        Cache(cheeks, out cheekScale);
        wobbleBase = Rotations(wobblers);
        wobbleAngle = new Vector3[wobblers.Length];
        wobbleVel = new Vector3[wobblers.Length];
        twitchBase = Rotations(twitchers);
        twitchT = new float[twitchers.Length];
        twitchNext = new float[twitchers.Length];
        for (int i = 0; i < twitchNext.Length; i++) { twitchT[i] = -1f; twitchNext[i] = Random.Range(2f, 6f); }
        BuildMouth();
        Cache(upperTeeth, out upperTeethScale);
        Cache(lowerTeeth, out lowerTeethScale);
        mOpen = eyeOpen; mBrowTilt = browTilt; mSmile = smile; mMouthW = mouthWidth; mCheek = cheekGlow; mMouthOpen = restMouthOpen;
        nextBlink = Random.Range(blinkEvery.x, blinkEvery.y);
        nextYawn = yawnEvery > 0f ? yawnEvery * Random.Range(0.6f, 1.2f) : -1f;
        nextGlance = Random.Range(2f, 5f);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) mine.Add(r);
        ApplyFace(0);
        ApplyMood();
    }

    static void Cache(Transform[] t, out Vector3[] scales)
    {
        scales = new Vector3[t.Length];
        for (int i = 0; i < t.Length; i++) scales[i] = t[i] != null ? t[i].localScale : Vector3.one;
    }
    static Vector3[] Positions(Transform[] t)
    {
        var p = new Vector3[t.Length];
        for (int i = 0; i < t.Length; i++) p[i] = t[i] != null ? t[i].localPosition : Vector3.zero;
        return p;
    }
    static Quaternion[] Rotations(Transform[] t)
    {
        var q = new Quaternion[t.Length];
        for (int i = 0; i < t.Length; i++) q[i] = t[i] != null ? t[i].localRotation : Quaternion.identity;
        return q;
    }

    void Start()
    {
        runner = GetComponentInParent<CubeRailRunner>();
        lastPos = transform.position;
        if (runner == null)
        {
            standIn = GetComponentInParent<RunStandIn>();
            if (standIn != null) { standIn.Landed += OnLanded; standIn.Tapped += OnTap; standIn.CoinTaken += OnCoin; }
            return;
        }
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        coins = FindFirstObjectByType<CoinCollector>();
        cubeRenderer = transform.parent != null ? transform.parent.GetComponent<MeshRenderer>() : null;
        // 3.7's eye block steps aside for a character.
        foreach (PlayerTotem t in runner.GetComponentsInChildren<PlayerTotem>(true)) t.gameObject.SetActive(false);
        // Everything else drawn on the runner's cube (the cube itself, a hat, overlays) - not the trail or effects.
        if (transform.parent != null)
            foreach (MeshRenderer r in transform.parent.GetComponentsInChildren<MeshRenderer>(true))
                if (!r.transform.IsChildOf(transform)) hidden.Add(r);
        runner.Landed += OnLanded;
        runner.TapTaken += OnTap;
        if (gen != null) gen.CloseCallAwarded += OnCloseCall;
        if (coins != null) coins.CoinCollected += OnCoin;
        hookedUp = true;
        lastSide = runner.CurrentSideIndex;
        lastSeg = gen != null ? gen.PlayerSegmentIndex : -1;
    }

    // Corners (the leg changes) and side changes (the cube rolls onto another face) - polled, no events needed.
    void DetectMoves()
    {
        if (!runner.IsRunning || runner.IsGameOver) { lastSide = runner.CurrentSideIndex; if (gen != null) lastSeg = gen.PlayerSegmentIndex; return; }
        if (gen != null && gen.PlayerSegmentIndex != lastSeg)
        {
            var prev = gen.SegmentAt(lastSeg);
            var now = gen.PlayerSegment;
            float turn = prev != null && now != null ? Vector3.Cross(prev.direction, now.direction).y : 0f;
            lastSeg = gen.PlayerSegmentIndex;
            if (Mathf.Abs(turn) > 0.1f && emotion != Emotion.Surprised)
            {
                Feel(Emotion.Whoa, 0.5f, turn > 0f ? 1f : -1f);
                leanVel += (turn > 0f ? -1f : 1f) * 160f * expressiveness;   // throw the body into the turn
            }
        }
        if (runner.CurrentSideIndex != lastSide)
        {
            int d = ((runner.CurrentSideIndex - lastSide) % 4 + 4) % 4;
            lastSide = runner.CurrentSideIndex;
            if (emotion != Emotion.Whoa && emotion != Emotion.Surprised) Feel(Emotion.Hup, 0.32f, d == 1 ? 1f : -1f);
        }
    }

    void OnDestroy()
    {
        if (mouthMesh != null) Destroy(mouthMesh);
        if (lipsMesh != null) Destroy(lipsMesh);
        foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false;
        if (standIn != null) { standIn.Landed -= OnLanded; standIn.Tapped -= OnTap; standIn.CoinTaken -= OnCoin; }
        if (!hookedUp) return;
        if (runner != null) { runner.Landed -= OnLanded; runner.TapTaken -= OnTap; }
        if (gen != null) gen.CloseCallAwarded -= OnCloseCall;
        if (coins != null) coins.CoinCollected -= OnCoin;
    }

    void OnLanded()
    {
        squash = 1f;
        if (emotion == Emotion.None && Speed01 > 0.35f) Feel(Emotion.Oof, 0.2f);
    }
    void OnTap(int _) { if (emotion == Emotion.None || emotion == Emotion.Happy) Feel(Emotion.Effort, 0.22f); }
    void OnCloseCall(int a, int b, int c) { Feel(Emotion.Surprised, 0.35f); queued = Emotion.Happy; queuedLen = 0.8f; }
    void OnCoin(int n, Vector3 at) { if (emotion != Emotion.Surprised && emotion != Emotion.Hurt && emotion != Emotion.Whoa) Feel(Emotion.Happy, 0.45f); }

    void Feel(Emotion e, float seconds, float leanSide = 0f)
    {
        emotion = e; emotionT = 0f; emotionLen = seconds;
        if (leanSide != 0f) side = leanSide;
        queued = Emotion.None;
    }

    /// <summary>Pose the character for a still (shop icon): face front, rest mood, cloth in its rest shape.</summary>
    public void PoseStill()
    {
        Init();
        foreach (SoulCloth c in cloths) if (c != null) c.Init();
        ApplyFace(0);
        ApplyMood();
        foreach (SoulCloth c in cloths) if (c != null) c.Snap();
    }

    // ------------------------------------------------------------------ per frame

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (runner != null) { Mirror(); DetectMoves(); }

        Vector3 p = transform.position;
        Vector3 vel = dt > 0f ? (p - lastPos) / dt : Vector3.zero;
        if (vel.sqrMagnitude > 2500f) vel = lastVel;   // a teleport, not motion
        Vector3 acc = dt > 0f ? (vel - lastVel) / dt : Vector3.zero;
        lastPos = p; lastVel = vel;
        accSmooth = Vector3.Lerp(accSmooth, Vector3.ClampMagnitude(acc, 400f), 1f - Mathf.Exp(-dt * 12f));

        ChooseFace();
        UpdateEmotion(dt);
        UpdateBlink(dt);
        UpdateMood(dt);
        UpdateGaze(dt, vel);
        UpdateBody(dt);
        UpdateWobble(dt, accSmooth);
        ApplyMood();
    }

    // In a run: the plain cube never draws; the character draws whenever the game would draw the cube.
    void Mirror()
    {
        foreach (Renderer r in hidden) if (r != null && !r.forceRenderingOff) r.forceRenderingOff = true;
        bool show = !mirrorCubeVisibility || cubeRenderer == null || cubeRenderer.enabled;
        if (show == shownState) return;
        shownState = show;
        foreach (Renderer r in mine) if (r != null) r.enabled = show;
    }

    Camera ViewCam => viewCamera != null ? viewCamera : Camera.main;

    void ChooseFace()
    {
        if (!faceFollowsCamera || faceRoot == null) return;
        Camera cam = ViewCam;
        if (cam == null) return;
        if (runner != null && Vector3.Dot(transform.up, runner.transform.up) < 0.98f) return;   // mid-roll
        Transform frame = rig != null ? rig : transform;
        Vector3 toCam = cam.orthographic ? -cam.transform.forward : (cam.transform.position - frame.position).normalized;
        int best = face;
        float bestScore = Vector3.Dot(frame.TransformDirection(Faces[face]), toCam) + switchMargin;
        for (int i = 0; i < Faces.Length; i++)
        {
            float s = Vector3.Dot(frame.TransformDirection(Faces[i]), toCam);
            if (s > bestScore) { bestScore = s; best = i; }
        }
        if (best != face && pendingFace < 0)
        {
            pendingFace = best;
            if (blinkT < 0f) StartBlink(blinkSeconds);
        }
    }

    void ApplyFace(int i)
    {
        face = i;
        if (faceRoot != null) faceRoot.localRotation = Quaternion.LookRotation(Faces[i], Vector3.up);
    }

    void StartBlink(float len) { blinkT = 0f; blinkLen = len; }

    void UpdateBlink(float dt)
    {
        if (blinkT >= 0f)
        {
            blinkT += dt;
            float u = Mathf.Clamp01(blinkT / blinkLen);
            if (u >= 0.5f && pendingFace >= 0) { ApplyFace(pendingFace); pendingFace = -1; gaze = gazeVel = Vector2.zero; }
            if (u >= 1f)
            {
                blinkT = -1f;
                // now and then a quick double blink
                nextBlink = Random.value < 0.15f ? 0.12f : Random.Range(blinkEvery.x, blinkEvery.y);
            }
        }
        else if ((nextBlink -= dt) <= 0f)
            StartBlink(Random.value < slowBlinkChance ? blinkSeconds * 3.5f : blinkSeconds);
    }

    float BlinkClose => blinkT < 0f ? 0f : Mathf.Sin(Mathf.Clamp01(blinkT / blinkLen) * Mathf.PI);

    bool Idle => runner != null ? runner.IsWaitingToStart : standIn == null || !standIn.IsRunning;
    float Speed01 => runner != null && runner.IsRunning ? Mathf.InverseLerp(14f, 30f, runner.CurrentMoveSpeed)
        : standIn != null && standIn.IsRunning ? Mathf.InverseLerp(14f, 30f, standIn.forwardSpeed) : 0f;

    void UpdateEmotion(float dt)
    {
        if (runner != null && runner.IsGameOver)
        {
            if (emotion != Emotion.Hurt) Feel(Emotion.Hurt, 999f);
            return;
        }
        if (emotion == Emotion.Hurt && runner != null && !runner.IsGameOver) emotion = Emotion.None;

        if (emotion != Emotion.None)
        {
            emotionT += dt;
            if (emotionT >= emotionLen)
            {
                if (queued != Emotion.None) { Emotion q = queued; queued = Emotion.None; emotion = q; emotionT = 0f; emotionLen = queuedLen; }
                else emotion = Emotion.None;
            }
        }
        if (yawnEvery > 0f && emotion == Emotion.None && (Idle || Speed01 < 0.2f))
        {
            if ((nextYawn -= dt) <= 0f)
            {
                Feel(Emotion.Yawn, 1.4f);
                nextYawn = yawnEvery * Random.Range(0.8f, 1.4f);
            }
        }
        // idle / in the shop: never a frozen face - a smirk, a whistle, a little hum, a grin, a double take
        if (Idle && emotion == Emotion.None && expressiveness > 0f && (nextShow -= dt) <= 0f)
        {
            nextShow = Random.Range(idleFaceEvery.x, idleFaceEvery.y);
            float r = Random.value;
            float s = Random.value < 0.5f ? -1f : 1f;
            if (smile < -0.2f)   // a worrier / a grump: fewer grins
            {
                if (r < 0.35f) Feel(Emotion.Hum, 1.2f, s);
                else if (r < 0.65f) Feel(Emotion.Surprised, 0.3f, s);
                else Feel(Emotion.Smirk, 1.1f, s);
            }
            else if (r < 0.25f) Feel(Emotion.Smirk, 1.2f, s);
            else if (r < 0.45f) Feel(Emotion.Whistle, 1.3f, s);
            else if (r < 0.65f) Feel(Emotion.Hum, 1.2f, s);
            else if (r < 0.85f) Feel(Emotion.Happy, 0.9f, s);
            else { Feel(Emotion.Surprised, 0.3f, s); queued = Emotion.Happy; queuedLen = 0.7f; }
        }
    }

    void UpdateMood(float dt)
    {
        float speed = Speed01;
        // rest: the personality, a little more determined (squinting, brows in) as the run gets fast
        float open = Mathf.Lerp(eyeOpen, Mathf.Max(eyeOpen, 0.9f) * 0.86f, speed);
        float tilt = browTilt + 10f * speed, browY = 0f, sm = smile, mo = restMouthOpen, mw = mouthWidth, ch = cheekGlow, pupil = 1f;
        float k = emotionLen > 0f ? Mathf.Clamp01(emotionT / emotionLen) : 0f;
        float env = Mathf.Sin(Mathf.Min(1f, k * 3f) * Mathf.PI * 0.5f);   // quick in, held
        float x = expressiveness, t = Time.time;
        float round = 0f, skew = 0f, browAsym = 0f, flutter = 0f;

        // rushing: past half speed the mouth opens into the wind and the lips flap, cheeks puff, brows dig in
        float rush = Mathf.Clamp01((speed - 0.35f) / 0.65f) * x;
        if (rush > 0f && emotion == Emotion.None)
        {
            mo = Mathf.Max(mo, 0.35f * rush);
            round = 0.55f * rush;
            mw = Mathf.Lerp(mw, mouthWidth * 0.8f, rush);
            sm = Mathf.Lerp(sm, Mathf.Min(sm, 0.2f), rush);
            flutter = rush;
            ch = Mathf.Max(ch, cheekGlow * (1f + 0.35f * rush));
            open = Mathf.Lerp(open, Mathf.Max(eyeOpen, 0.9f) * 0.78f, rush);
        }

        switch (emotion)
        {
            case Emotion.Whoa:   // a corner: eyes pop, an "O" pulled to the side of the turn, one brow flies up
                open = Mathf.Lerp(open, 1.25f, env); pupil = 0.8f; mo = Mathf.Max(mo, 0.75f * env); round = 0.9f * env;
                mw = mouthWidth * 0.7f; skew = side * 0.6f * env * x; browAsym = side * 0.9f * env * x; browY = 0.03f * env; tilt = Mathf.Lerp(tilt, -8f, env);
                sm = Mathf.Lerp(sm, 0f, env);
                break;
            case Emotion.Hup:    // changing sides: a quick determined squint, mouth pulled to one side, cheeks puffed
                open = Mathf.Lerp(open, 0.6f, env); tilt += 14f * env; sm = Mathf.Lerp(sm, 0.15f, env); mw = mouthWidth * 0.75f;
                skew = side * 0.8f * env * x; ch = Mathf.Max(ch, 1.2f); mo = 0.15f * env; round = 0.3f * env;
                break;
            case Emotion.Oof:    // a hard landing: a squeeze of the eyes and a puff
                open = Mathf.Lerp(open, 0.45f, env); mo = 0.3f * env; round = 0.7f * env; mw = mouthWidth * 0.6f; ch = 1.25f; browY = -0.01f * env;
                break;
            case Emotion.Smirk:  // one brow up, a crooked half smile
                sm = Mathf.Max(smile, 0.3f) + 0.2f; skew = side * 0.9f * env * x; browAsym = side * 1f * env * x; open = Mathf.Lerp(open, 0.82f, env);
                mw = mouthWidth * 0.9f;
                break;
            case Emotion.Whistle: // a small round pucker, eyes drift up, brows lifted
                round = 1f * env; mo = 0.2f * env; mw = mouthWidth * 0.4f; browY = 0.025f * env; tilt -= 6f * env; open = Mathf.Lerp(open, 0.85f, env);
                skew = side * 0.25f * env;
                break;
            case Emotion.Hum:    // little mouth movements, like talking to itself
                {
                    float chat = Mathf.Abs(Mathf.Sin(t * 13f)) * Mathf.Abs(Mathf.Sin(t * 5.3f + 1f));
                    mo = 0.45f * chat * env; round = 0.4f; skew = Mathf.Sin(t * 3f) * 0.3f * env; browY = 0.015f * chat * env;
                    browAsym = Mathf.Sin(t * 2.3f) * 0.35f * env;
                }
                break;
            case Emotion.Happy:
                open = Mathf.Lerp(open, 0.32f, env); sm = 1f; mo = 0.45f * env; mw = mouthWidth * 1.15f; ch = 1f; browY = 0.02f * env; tilt -= 6f * env;
                break;
            case Emotion.Effort:
                open = Mathf.Lerp(open, 0.55f, env); tilt += 12f * env; sm = Mathf.Lerp(sm, -0.1f, env); mw = mouthWidth * 0.8f;
                break;
            case Emotion.Surprised:
                open = 1.3f; pupil = 0.7f; browY = 0.05f; tilt = -10f; sm = 0f; mo = 1f; mw = mouthWidth * 0.5f; ch = cheekGlow * 0.5f;
                break;
            case Emotion.Hurt:
                if (emotionT < 0.3f || x <= 0f) { open = 0.08f; tilt = -18f; browY = 0.02f; sm = -0.8f; mo = 0.35f; mw = mouthWidth * 0.9f; ch = 0.2f; }
                else
                {
                    // dazed: eyes back open with the pupil spinning round (UpdateGaze), a wobbly mouth, one brow askew
                    open = 0.85f; pupil = 0.75f; tilt = -10f; sm = -0.3f; mo = 0.25f; round = 0.5f; ch = 0.3f;
                    skew = Mathf.Sin(t * 4f) * 0.5f; browAsym = Mathf.Sin(t * 2.5f) * 0.6f;
                }
                break;
            case Emotion.Yawn:
                {
                    float y = Mathf.Sin(k * Mathf.PI);
                    open = Mathf.Lerp(open, 0.05f, Mathf.Clamp01(y * 1.6f)); mo = 1f * y; mw = mouthWidth * Mathf.Lerp(1f, 0.7f, y); sm = Mathf.Lerp(sm, 0f, y);
                    tilt -= 12f * y; browY = 0.025f * y;
                }
                break;
        }
        // glance at the player now and then while idle: a little brighter
        if (glanceT > 0f && emotion == Emotion.None) { ch = Mathf.Max(ch, cheekGlow * 1.2f); sm = Mathf.Max(sm, smile + 0.2f); }

        float rate = 1f - Mathf.Exp(-dt * (emotion == Emotion.Surprised ? 30f : 14f));
        mOpen = Mathf.Lerp(mOpen, open, rate);
        mBrowTilt = Mathf.Lerp(mBrowTilt, tilt, rate);
        mBrowY = Mathf.Lerp(mBrowY, browY, rate);
        mSmile = Mathf.Lerp(mSmile, sm, rate);
        mMouthOpen = Mathf.Lerp(mMouthOpen, mo, rate);
        mMouthW = Mathf.Lerp(mMouthW, mw, rate);
        mCheek = Mathf.Lerp(mCheek, ch, rate);
        mPupil = Mathf.Lerp(mPupil, pupil, rate);
        mRound = Mathf.Lerp(mRound, round, rate);
        mSkew = Mathf.Lerp(mSkew, skew, rate);
        mBrowAsym = Mathf.Lerp(mBrowAsym, browAsym, rate);
        mFlutter = Mathf.Lerp(mFlutter, flutter, rate);
    }

    void UpdateGaze(float dt, Vector3 vel)
    {
        Vector3 lookWorld = Vector3.zero;
        float amount = 0.6f;
        Camera cam = ViewCam;
        if (runner != null && gen != null && runner.IsRunning && !runner.IsGameOver)
        {
            var seg = gen.PlayerSegment;
            var next = gen.SegmentAt(gen.PlayerSegmentIndex + 1);
            Vector3 fwd = seg != null && seg.direction.sqrMagnitude > 0.01f ? seg.direction.normalized : runner.transform.forward;
            float w = 0f;
            if (seg != null && next != null)
            {
                float toCorner = Vector3.Dot(seg.endPosition - runner.transform.position, fwd) + 0.5f * gen.cubeSize;
                w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, lookAhead, toCorner));
                lookWorld = Vector3.Slerp(fwd, next.direction.normalized, w);
            }
            else lookWorld = fwd;
            amount = Mathf.Lerp(0.6f, 1f, w);
        }
        else
        {
            // idle / shop: look where it is going, and every few seconds look at the player
            if ((nextGlance -= dt) <= 0f) { glanceT = Random.Range(0.9f, 1.6f); nextGlance = Random.Range(3f, 7f); }
            if (glanceT > 0f) glanceT -= dt;
            if (glanceT > 0f && cam != null) { lookWorld = cam.transform.position - transform.position; amount = 1f; }
            else if (vel.sqrMagnitude > 0.25f) lookWorld = vel;
            else lookWorld = transform.forward + transform.right * (Mathf.PerlinNoise(Time.time * 0.3f, 4f) - 0.5f) * 2f;
        }

        Vector2 target = Vector2.zero;
        if (faceRoot != null && lookWorld.sqrMagnitude > 1e-6f)
        {
            Vector3 l = faceRoot.InverseTransformDirection(lookWorld.normalized);
            Vector2 p = new Vector2(l.x, l.y);
            if (p.sqrMagnitude > 0.0025f) target = p.normalized * (maxPupilOffset * amount * Mathf.Clamp01(p.magnitude * 1.5f));
        }
        float t = Time.time;
        target += new Vector2(Mathf.PerlinNoise(t * 0.4f, 1.7f) - 0.5f, Mathf.PerlinNoise(3.1f, t * 0.4f) - 0.5f) * (0.25f * maxPupilOffset);
        if (expressiveness > 0f)
        {
            if (emotion == Emotion.Hurt && emotionT > 0.3f)        // dazed: the pupil rolls round the eye
                target = new Vector2(Mathf.Cos(t * 9f), Mathf.Sin(t * 9f)) * (maxPupilOffset * 0.85f);
            else if (emotion == Emotion.Whistle)                  // innocently looking up and away
                target = new Vector2(side * 0.6f, 0.8f) * maxPupilOffset;
            else if (emotion == Emotion.Smirk)                    // a sideways glance
                target = new Vector2(side * 0.9f, 0.1f) * maxPupilOffset;
            else if (emotion == Emotion.Surprised && Idle)        // the double take: straight at the player
                target = Vector2.zero;
        }
        gaze = Vector2.SmoothDamp(gaze, Vector2.ClampMagnitude(target, maxPupilOffset), ref gazeVel, 0.07f, Mathf.Infinity, dt);
    }

    void UpdateBody(float dt)
    {
        // landing squash (bottom stays on the rail) + idle breathing
        float s = 0f;
        if (squash > 0f)
        {
            squash = Mathf.Max(0f, squash - dt / 0.22f);
            s = landSquash * Mathf.Sin(squash * Mathf.PI) * squash;
        }
        float b = (Idle || (runner != null && !runner.IsRunning)) ? breathe * Mathf.Sin(Time.time * 2.4f) : breathe * 0.3f * Mathf.Sin(Time.time * 5f);
        if (emotion == Emotion.Yawn) b += 0.04f * Mathf.Sin(Mathf.Clamp01(emotionT / emotionLen) * Mathf.PI);
        if (emotion == Emotion.Surprised) b += 0.06f * Mathf.Sin(Mathf.Clamp01(emotionT / emotionLen) * Mathf.PI);
        // stretch up on a hup, a happy bounce, a recoil on a whoa
        float x = expressiveness;
        float st = 0f;
        float ek = emotionLen > 0f ? Mathf.Clamp01(emotionT / emotionLen) : 0f;
        if (emotion == Emotion.Hup) st = 0.1f * Mathf.Sin(ek * Mathf.PI);
        else if (emotion == Emotion.Happy) st = 0.05f * Mathf.Sin(ek * Mathf.PI * 2f);
        else if (emotion == Emotion.Whoa) st = 0.06f * Mathf.Sin(ek * Mathf.PI);
        stretch = Mathf.Lerp(stretch, st * x, 1f - Mathf.Exp(-dt * 20f));
        float sy = 1f - s + b + stretch, sxz = 1f + s - b * 0.5f - stretch * 0.5f;
        rig.localScale = Vector3.Scale(rigScale, new Vector3(sxz, sy, sxz));
        rig.localPosition = rigPos + Vector3.up * ((sy - 1f) * 0.5f * rigScale.y);

        // lean: a spring that the corners kick, plus a sway when idle / on a hup, and leaning forward into the wind at speed
        float leanTarget = 0f;
        if (emotion == Emotion.Hup) leanTarget = side * 10f * Mathf.Sin(ek * Mathf.PI);
        if (emotion == Emotion.Hum || emotion == Emotion.Whistle) leanTarget = Mathf.Sin(Time.time * 4f) * 4f;
        if (emotion == Emotion.Hurt && emotionT > 0.3f) leanTarget = Mathf.Sin(Time.time * 4.5f) * 7f;
        leanVel += ((leanTarget * x - lean) * 170f - leanVel * 13f) * dt;
        lean = Mathf.Clamp(lean + leanVel * dt, -14f, 14f);   // small enough that the corners never dig into the rail
        float pitchTarget = 7f * Speed01 * x;   // Speed01 is 0 unless running (the game's runner or the curve stand-in)
        pitch = Mathf.Lerp(pitch, pitchTarget, 1f - Mathf.Exp(-dt * 6f));
        rig.localRotation = rigRot * Quaternion.Euler(pitch, 0f, lean);
    }

    void UpdateWobble(float dt, Vector3 worldAcc)
    {
        if (dt <= 0f) return;
        Vector3 a = transform.InverseTransformDirection(Vector3.ClampMagnitude(worldAcc, 400f));
        for (int i = 0; i < wobblers.Length; i++)
        {
            if (wobblers[i] == null) continue;
            // lag behind the body's acceleration: tip back when it speeds up, sideways in a turn
            Vector3 target = new Vector3(-a.z * 0.06f, 0f, a.x * 0.06f);
            target += new Vector3(Mathf.Sin(Time.time * 1.7f + i) * 1.5f, 0f, Mathf.Sin(Time.time * 1.3f + i * 2f) * 2f);
            target = Vector3.ClampMagnitude(target, 22f);
            Vector3 f = (target - wobbleAngle[i]) * 160f - wobbleVel[i] * 11f;
            wobbleVel[i] += f * dt;
            wobbleAngle[i] += wobbleVel[i] * dt;
            wobblers[i].localRotation = wobbleBase[i] * Quaternion.Euler(wobbleAngle[i]);
        }
        for (int i = 0; i < twitchers.Length; i++)
        {
            if (twitchers[i] == null) continue;
            if (twitchT[i] < 0f && (twitchNext[i] -= dt) <= 0f) { twitchT[i] = 0f; twitchNext[i] = Random.Range(2.5f, 7f); }
            float ang = 0f;
            if (twitchT[i] >= 0f)
            {
                twitchT[i] += dt;
                float u = twitchT[i] / 0.28f;
                ang = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI * 2f) * 16f * (1f - Mathf.Clamp01(u));
                if (u >= 1f) twitchT[i] = -1f;
            }
            twitchers[i].localRotation = twitchBase[i] * Quaternion.Euler(0f, 0f, ang * (i % 2 == 0 ? 1f : -1f));
        }
    }

    // ------------------------------------------------------------------ drawing the face

    void ApplyMood()
    {
        float open = Mathf.Max(0.04f, mOpen * (1f - 0.96f * BlinkClose));
        for (int i = 0; i < eyeWhites.Length; i++)
            if (eyeWhites[i] != null) eyeWhites[i].localScale = new Vector3(eyeScale[i].x, eyeScale[i].y, eyeScale[i].z * open);
        bool pupilsOn = open > 0.16f;
        for (int i = 0; i < pupils.Length; i++)
        {
            if (pupils[i] == null) continue;
            if (pupils[i].gameObject.activeSelf != pupilsOn) pupils[i].gameObject.SetActive(pupilsOn);
            // the pupil never pokes out of a half-closed eye
            float py = Mathf.Clamp(gaze.y, -PupilRoom(i, open), PupilRoom(i, open));
            pupils[i].localPosition = pupilBase[i] + new Vector3(gaze.x, py * 0.9f, 0f);
            pupils[i].localScale = new Vector3(pupilScale[i].x * mPupil, pupilScale[i].y, pupilScale[i].z * mPupil * Mathf.Min(1f, open * 1.3f));
        }
        for (int i = 0; i < shines.Length; i++)
        {
            if (shines[i] == null) continue;
            if (shines[i].gameObject.activeSelf != pupilsOn) shines[i].gameObject.SetActive(pupilsOn);
            int e = Mathf.Min(i, pupils.Length - 1);
            float room = e >= 0 ? PupilRoom(e, open) : 0f;
            shines[i].localPosition = shineBase[i] + new Vector3(gaze.x, Mathf.Clamp(gaze.y, -room, room) * 0.9f, 0f);
        }
        for (int i = 0; i < brows.Length; i++)
        {
            if (brows[i] == null) continue;
            float lr = i == 0 ? 1f : -1f;   // left brow: + tilt turns its inner (right) end down
            // mBrowAsym > 0 lifts the right brow (and drops the left a touch), < 0 the left
            float up = mBrowAsym * (i == 0 ? -0.35f : 1f);
            if (mBrowAsym < 0f) up = -mBrowAsym * (i == 0 ? 1f : -0.35f);
            brows[i].localPosition = browBase[i] + new Vector3(0f, mBrowY + 0.04f * up - 0.03f * (1f - Mathf.Min(1f, mOpen)), 0f);
            brows[i].localRotation = Quaternion.Euler(0f, 0f, -mBrowTilt * lr + 12f * up * lr);
        }
        for (int i = 0; i < cheeks.Length; i++)
            if (cheeks[i] != null) cheeks[i].localScale = cheekScale[i] * Mathf.Lerp(0.55f, 1.1f, Mathf.Clamp01(mCheek));
        DrawMouth();
    }

    // How far the pupil can slide up / down and stay inside eye i at this openness.
    float PupilRoom(int i, float open) =>
        eyeScale.Length == 0 ? 0f : Mathf.Max(0f, 0.5f * eyeScale[Mathf.Min(i, eyeScale.Length - 1)].z * open - 0.5f * pupilScale[i].z * mPupil);

    void BuildMouth()
    {
        if (mouth == null) return;
        mouthMesh = new Mesh { name = "SoulMouth" };
        mouthMesh.MarkDynamic();
        mouthVerts = new Vector3[(MouthSegs + 1) * 2];
        var tris = new int[MouthSegs * 6];
        for (int s = 0, t = 0; s < MouthSegs; s++)
        {
            int a = s * 2, b = a + 1, c = a + 2, d = a + 3;   // a/c upper, b/d lower
            tris[t++] = a; tris[t++] = c; tris[t++] = b;
            tris[t++] = c; tris[t++] = d; tris[t++] = b;
        }
        var normals = new Vector3[mouthVerts.Length];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.forward;
        mouthMesh.vertices = mouthVerts;
        mouthMesh.normals = normals;
        mouthMesh.triangles = tris;
        mouthMesh.bounds = new Bounds(Vector3.zero, new Vector3(0.6f, 0.4f, 0.05f));
        mouth.sharedMesh = mouthMesh;
    }

    // A thick line whose ends lift with the smile; opening drops the lower lip into a "D". mRound morphs it into an
    // "O" (whoa, whistle, rushing into the wind), mSkew pulls it crooked to one side (smirk, hup, a turn), mFlutter
    // makes the lips flap at speed.
    void DrawMouth()
    {
        if (mouthMesh == null) return;
        float w = mMouthW, thick = 0.024f;
        float ow = Mathf.Max(0.045f, w * 0.55f), oh = 0.03f + 0.07f * mMouthOpen;
        float time = Time.time;
        for (int s = 0; s <= MouthSegs; s++)
        {
            float t = s / (float)MouthSegs * 2f - 1f;
            // the line / "D" mouth
            float x = t * 0.5f * w;
            float yu = mSmile * mouthCurve * (t * t) - 0.5f * mSmile * mouthCurve;
            float drop = mMouthOpen * mouthDrop * (1f - t * t) * Mathf.Lerp(1f, 1.25f, Mathf.Clamp01(-mSmile + 0.5f));
            float yl = yu - thick * (0.6f + 0.4f * (1f - t * t)) - drop;
            // the "O"
            float e = Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
            float ox = t * 0.5f * ow, ouy = oh * 0.55f * e, oly = -oh * 0.55f * e - 0.004f;
            x = Mathf.Lerp(x, ox, mRound); yu = Mathf.Lerp(yu, ouy, mRound); yl = Mathf.Lerp(yl, oly, mRound);
            // crooked: one corner up, the whole mouth slides that way
            yu += mSkew * 0.03f * t; yl += mSkew * 0.03f * t; x += mSkew * 0.02f;
            // lips flapping in the wind
            if (mFlutter > 0.01f)
            {
                float f = Mathf.Sin(t * 5f + time * 38f) * 0.006f * mFlutter * (1f - t * t);
                yu += f; yl -= f;
            }
            mouthVerts[s * 2] = new Vector3(x, yu, 0f);
            mouthVerts[s * 2 + 1] = new Vector3(x, yl, 0f);
        }
        mouthMesh.SetVertices(mouthVerts);
        PlaceTeeth(upperTeeth, upperTeethScale, true);
        PlaceTeeth(lowerTeeth, lowerTeethScale, false);
        DrawLips();
    }

    // Teeth spread along the middle of the mouth, each turned with the lip it sits on and only as long as the gap allows.
    void PlaceTeeth(Transform[] teeth, Vector3[] baseScale, bool upper)
    {
        int n = teeth.Length;
        for (int k = 0; k < n; k++)
        {
            if (teeth[k] == null) continue;
            float f = Mathf.Lerp(0.1f, 0.9f, n == 1 ? 0.5f : k / (float)(n - 1)) * MouthSegs;
            int s = Mathf.Min(MouthSegs - 1, Mathf.FloorToInt(f));
            float u = f - s;
            int o = upper ? 0 : 1;
            Vector3 a = mouthVerts[s * 2 + o], b = mouthVerts[(s + 1) * 2 + o];
            Vector3 p = Vector3.Lerp(a, b, u);
            float gap = Mathf.Lerp(mouthVerts[s * 2].y - mouthVerts[s * 2 + 1].y, mouthVerts[(s + 1) * 2].y - mouthVerts[(s + 1) * 2 + 1].y, u);
            float len = Mathf.Min(baseScale[k].y, gap * (upper ? 0.52f : 0.4f)) * (1f - mRound);
            bool on = len > 0.006f;
            if (teeth[k].gameObject.activeSelf != on) teeth[k].gameObject.SetActive(on);
            if (!on) continue;
            float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            teeth[k].localPosition = new Vector3(p.x, p.y + (upper ? 0.004f : -0.004f), 0.003f);
            teeth[k].localRotation = Quaternion.Euler(0f, 0f, upper ? ang : ang + 180f);
            teeth[k].localScale = new Vector3(baseScale[k].x, len + 0.004f, baseScale[k].z);
        }
    }

    // A band round the mouth's outline, pushed out along the outline's normal.
    void DrawLips()
    {
        if (lips == null) return;
        int m = (MouthSegs + 1) * 2;   // closed outline: upper left -> right, then lower right -> left
        if (lipsMesh == null)
        {
            lipsMesh = new Mesh { name = "SoulLips" };
            lipsMesh.MarkDynamic();
            lipVerts = new Vector3[m * 2];
            var tris = new int[m * 6];
            for (int j = 0, t = 0; j < m; j++)
            {
                int a = j * 2, b = a + 1, c = ((j + 1) % m) * 2, d = c + 1;   // a/c inner, b/d outer
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = c; tris[t++] = b; tris[t++] = d;
            }
            var nm = new Vector3[lipVerts.Length];
            for (int i = 0; i < nm.Length; i++) nm[i] = Vector3.forward;
            lipsMesh.vertices = lipVerts;
            lipsMesh.normals = nm;
            lipsMesh.triangles = tris;
            lipsMesh.bounds = new Bounds(Vector3.zero, new Vector3(0.9f, 0.6f, 0.05f));
            lips.sharedMesh = lipsMesh;
        }
        Vector3 centre = Vector3.zero;
        for (int j = 0; j < m; j++) centre += LipOutline(j, m);
        centre /= m;
        for (int j = 0; j < m; j++)
        {
            Vector3 p = LipOutline(j, m), tan = LipOutline(j + 1, m) - LipOutline(j - 1, m);
            Vector3 nrm = new Vector3(tan.y, -tan.x, 0f);
            nrm = nrm.sqrMagnitude > 1e-10f ? nrm.normalized : (p - centre).normalized;
            if (Vector3.Dot(nrm, p - centre) < 0f) nrm = -nrm;
            p.z = 0.001f;
            lipVerts[j * 2] = p;
            lipVerts[j * 2 + 1] = p + nrm * lipWidth;
        }
        lipsMesh.SetVertices(lipVerts);
    }

    Vector3 LipOutline(int j, int m)
    {
        j = (j % m + m) % m;
        return j <= MouthSegs ? mouthVerts[j * 2] : mouthVerts[(m - 1 - j) * 2 + 1];
    }
}
