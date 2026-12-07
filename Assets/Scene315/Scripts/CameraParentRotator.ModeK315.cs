using UnityEngine;

/// <summary>
/// MODE K - "long-leg help" (3.15 only). Mode M with gentle helpers on the long-leg levels after the Spice Route (and on
/// EASY from Blossom Vale), each scaled by how much the leg in front of the runner needs it (CameraModeKProfile has the
/// why and the measurements):
///   1. zoom ramp  - M's long-leg zoom extra reaches its full size on the 25-30 cube legs these levels lay (M: 34);
///   2. runner box - the runner may sit a little further back on the trailing side, and the frame slides toward a corner
///                   that still does not fit, as far as that box allows;
///   3. boosts     - on zig-zag boosts the box opens further and the zoom may pass the cap a little, eased in ahead.
/// Mode M's code is not touched: K runs TickRailM itself with copies of the two profiles (only the fields above differ)
/// and adds its slide through the 3.15 hook M already calls (ForkShotShift315, Fork315.cs).
/// With no need (below the K levels, slow speeds, short legs) every helper is 0 and the rig runs plain mode M.
/// ModeMActive stays true in K, so everything that reads it (the obstacle-leg chase, the fork shot) behaves as in M.
/// </summary>
public partial class CameraParentRotator
{
    [Header("Mode K - long-leg help (3.15 only, on top of mode M)")]
    [Tooltip("Tuning for camera mode K. Empty: the 3.15 scene loads Resources/CameraModeK_3_15; other scenes run plain M.")]
    [SerializeField] CameraModeKProfile modeKProfile;
    [Tooltip("3.15: while mode M is selected, run it as mode K (M + long-leg help on the late levels). Off = plain M. J key in the Editor.")]
    public bool modeK315 = true;

    bool kProfileLooked;
    CameraModeKProfile KProfile
    {
        get
        {
            if (modeKProfile == null && !kProfileLooked)
            {
                kProfileLooked = true;
                if (Scene315.Active) modeKProfile = Resources.Load<CameraModeKProfile>("CameraModeK_3_15");
            }
            return modeKProfile;
        }
    }

    /// <summary>True while mode K drives the pose (mode M with the K helpers).</summary>
    public bool ModeKActive => ModeMActive && modeK315 && KProfile != null;
    /// <summary>Diagnostics: K's need (0..1), its lean (degrees), its zoom room past the cap (ortho units), its slide
    /// (half-screens) and its boost share (0..1).</summary>
    public float ModeKNeed => kNeed;
    public float ModeKLean => mKLean315;
    public float ModeKZoomRoom => kZoomRoom;
    public float ModeKBoost => kBoost;
    public Vector2 ModeKSlide { get; private set; }

    CameraFeelProfile kP, kPSrc;   // copies the K tick hands to TickRailM (and RailNet): only K's fields differ
    CameraModeMProfile kM, kMSrc;
    bool kUsedThisTick;            // the copies drove this frame (RailNet takes the same box)
    float kNeed, kNeedVel, kZoomRoom, kBoost;
    float mKLean315, mKLeanVel;
    Vector3 mKShift, mKShiftVel;
    int kLevelSerial = int.MinValue; float kLevelShare; DifficultyMode312 kLevelMode;
    // 3b. turn before a zig-zag boost
    bool kbtOn;              // DesiredYaw returns kbtYaw (from the turn's start until the runner is past that boost)
    bool kbtStart;           // the turn may start now (RailRotationBlocked lets it past the boost / bridge block)
    bool kbtStarted;         // M took it (a planned turn toward kbtYaw is under way or done)
    float kbtYaw;
    int kbtId = -1, kbtDoneId = -1;
    /// <summary>Diagnostics: boost turns started / skipped as too late since Play.</summary>
    public int ModeKBoostTurns { get; private set; }
    public int ModeKBoostTurnsLate { get; private set; }

    // CamProbe314Run (SendMessage) and the J key
    void SetModeK315(bool on) { modeK315 = on; }

    // From ResetForkShot315 (ResetModeM): a new path / mode switch starts K from nothing.
    void ResetModeK315()
    {
        kNeed = kNeedVel = 0f; kZoomRoom = 0f; kBoost = 0f;
        mKLean315 = mKLeanVel = 0f;
        mTutLean = mTutLeanVel = 0f;
        mKShift = mKShiftVel = Vector3.zero;
        kLevelSerial = int.MinValue;
        ModeKSlide = Vector2.zero;
        kUsedThisTick = false;
        kbtOn = kbtStart = kbtStarted = false; kbtId = kbtDoneId = -1;
    }

    void ModeKInput315()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.J) && KProfile != null) { SetModeK315(!modeK315); Debug.Log("[CAM K] J key: mode K " + (modeK315 ? "on" : "off (plain M)")); }
#endif
    }

    /// <summary>The render clamp's extra room (WriteModePose): K's zoom room while it is open, else 0.</summary>
    float ModeKZoomRoomNow => kZoomRoom;

    /// <summary>DesiredYaw (Modes.cs): the zig-zag's up-screen yaw while a K boost turn holds it.</summary>
    bool KBoostYaw315(out float yaw) { yaw = kbtYaw; return kbtOn && ModeKActive; }
    /// <summary>RailRotationBlocked (Motion.cs): lets the K boost turn start past the boost / bridge block (only that turn,
    /// only until it starts; the chase-glide and first-leg holds still apply).</summary>
    bool KBoostTurnMayStart315 => kbtOn && kbtStart && ModeKActive;

    /// <summary>RailNet's profile (TickRailModes): K's copy while it drove the frame, so the net keeps the same runner box.</summary>
    CameraFeelProfile KRailProfile315(CameraFeelProfile P) => kUsedThisTick && kP != null ? kP : P;

    // ------------------------------------------------------------------
    // From TickRailModes in place of TickRailM while ModeKActive.
    // ------------------------------------------------------------------
    // ---- tutorial look-ahead (2026-12-06): set by Tut313Buddy while the lessons run, eased here ----
    /// <summary>Tutorial lessons (3.15, set by Tut313Buddy each frame): how much of the lesson framing to use, 0..1 - the
    /// runner sits further back on the trailing side so the next corner comes on screen sooner. Eased in and out here over
    /// tutorialFrameEaseSeconds; 0 once the lessons are over. Same camera otherwise (zoom, angle, turns).</summary>
    [System.NonSerialized] public float tutorialFrameShare;
    [System.NonSerialized] public float tutorialLeadMax = 0.5f;      // M leadMax at full share (M: 0.30)
    [System.NonSerialized] public float tutorialLeadRoom = 0.4f;     // feel leadRoom at full share (0.25)
    [System.NonSerialized] public float tutorialBoxExtra = 0.04f;    // runner box widened by this at full share
    [System.NonSerialized] public float tutorialFrameEaseSeconds = 2.5f;
    /// <summary>Tutorial lessons: upcoming corners framed (one at a time at first; 0 = M's own, 3).</summary>
    [System.NonSerialized] public int tutorialCornersFramed;
    /// <summary>Tutorial lessons (set per leg by Tut313Buddy): the camera stands this many degrees nearer the runner's line
    /// than the shot's 45 - a little more behind the runner, so a leg running away climbs the screen (and one running toward
    /// the camera drops down it) and more of it is in view. Never past the line: the faces seen and the screen half every
    /// tap shows on stay the shot's. Rides on the fork / long-leg lean. 0 = none.</summary>
    [System.NonSerialized] public float tutorialLeanDegrees;
    float mTutLean, mTutLeanVel;
    public float TutorialLeanNow => mTutLean;

    float TutorialLeanTick(float dt)
    {
        float target = 0f;
        DynamicPathGenerator.Segment seg = pathGen.PlayerSegment;
        if (pathGen.tutorialActive && tutorialLeanDegrees > 0.01f && seg != null && !forkHave && forkW <= 0.001f)
        {
            Vector3 d = seg.direction;
            if (Mathf.Abs(d.y) > 0.5f)   // a climb or a drop has no line to stand behind: lean for the level leg after it (the
            {                            // corner at its top is the one being read), so there is no swing back and forth
                DynamicPathGenerator.Segment nx = pathGen.SegmentAfter(seg);
                d = nx != null ? nx.direction : Vector3.zero;
            }
            d.y = 0f;
            if (d.sqrMagnitude > 0.25f)
            {
                float hy = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                float o = Mathf.DeltaAngle(hy, rRotating ? rYawTo : mYaw);   // +-45: behind the runner, +-135: in front
                float a = Mathf.Min(tutorialLeanDegrees, 40f);
                target = Mathf.Abs(o) < 90f ? -Mathf.Sign(o) * a : Mathf.Sign(o) * a;
            }
        }
        mTutLean = Mathf.SmoothDamp(mTutLean, target, ref mTutLeanVel, 0.9f, 20f, dt);
        if (Mathf.Abs(mTutLean) < 0.005f && target == 0f) mTutLean = mTutLeanVel = 0f;
        return mTutLean;
    }
    float kTut;
    bool TutorialFramesFewer => pathGen.tutorialActive && tutorialCornersFramed > 0 && tutorialCornersFramed < modeMProfile.previewCorners;
    /// <summary>Diagnostics: the tutorial framing share in use (eased).</summary>
    public float TutorialFrameInUse => kTut;

    void TickRailK315(float dt, CameraFeelProfile P)
    {
        CameraModeKProfile K = KProfile;
        CameraModeMProfile M = modeMProfile;
        kUsedThisTick = false;
        kTut = Mathf.MoveTowards(kTut, pathGen.tutorialActive ? Mathf.Clamp01(tutorialFrameShare) : 0f, dt / Mathf.Max(0.1f, tutorialFrameEaseSeconds));
        float share = KLevelShare(K);
        float raw = share > 0f ? share * KNeedNow(K) : 0f;
        kNeed = Mathf.SmoothDamp(kNeed, raw, ref kNeedVel, Mathf.Max(0.05f, raw > kNeed ? K.needRiseSeconds : K.needFallSeconds), float.MaxValue, dt);
        if (kNeed < 1e-4f && raw <= 0f) kNeed = kNeedVel = 0f;
        // boosts: eased in from the route, before the boost starts (fast mode already pulls back: K's room joins it)
        float bTo = share > 0f && K.boostCounts && KBoostAhead(K) ? 1f : 0f;
        kBoost = Mathf.MoveTowards(kBoost, bTo, dt / Mathf.Max(0.05f, K.boostEaseSeconds));
        float ramp = Mathf.SmoothStep(0f, 1f, kNeed);
        // room past the cap: boosts, else only at full need on the fastest legs (rare), slowly both ways
        float roomTo = K.boostZoomExtra * kBoost * ramp;
        if (rlSpeed >= K.rareZoomSpeed) roomTo = Mathf.Max(roomTo, K.rareZoomExtra * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, kNeed)));
        // an obstacle leg next (or under the runner): close it, so its chase shot is sized from M's own zoom
        if (pathGen.PlayerOnChaseObstacleLeg || DynamicPathGenerator.IsChaseObstacleLeg(pathGen.SegmentAfter(pathGen.PlayerSegment))) roomTo = 0f;
        kZoomRoom = Mathf.MoveTowards(kZoomRoom, roomTo, Mathf.Max(0.01f, K.zoomRoomRate) * dt);
        float boxExtra = ramp * (K.runnerBoxExtra + kBoost * K.boostBoxExtra);
        KBoostTurnTick(K, share);

        bool idle = kNeed <= 0f && kZoomRoom <= 1e-4f && kBoost <= 0f && Mathf.Abs(mKLean315) < 0.01f && Mathf.Abs(mTutLean) < 0.01f && mKShift.sqrMagnitude < 1e-6f && !kbtStart && kTut <= 0f && !TutorialFramesFewer;
        if (idle) { TickRailM(dt, P, M); return; }   // no need: plain mode M, with M's own profiles

        if (kP == null || kPSrc != P) { if (kP != null) Destroy(kP); kP = Instantiate(P); kP.hideFlags = HideFlags.HideAndDontSave; kPSrc = P; }
        if (kM == null || kMSrc != M) { if (kM != null) Destroy(kM); kM = Instantiate(M); kM.hideFlags = HideFlags.HideAndDontSave; kMSrc = M; }
        kP.absoluteZoomCap = P.absoluteZoomCap + kZoomRoom;
        float tut = Mathf.SmoothStep(0f, 1f, kTut);   // tutorial lessons: more room ahead of the runner (0 elsewhere)
        kP.runnerSafeX = P.runnerSafeX + boxExtra + tut * tutorialBoxExtra;
        kP.leadRoom = Mathf.Lerp(P.leadRoom, Mathf.Max(P.leadRoom, tutorialLeadRoom), tut);
        kM.leadMax = Mathf.Lerp(M.leadMax, Mathf.Max(M.leadMax, tutorialLeadMax), tut);
        kM.previewCorners = TutorialFramesFewer ? Mathf.Clamp(tutorialCornersFramed, 1, M.previewCorners) : M.previewCorners;
        kM.longLegExtraZoom = M.longLegExtraZoom + kZoomRoom;
        kM.shortLegCubes = Mathf.Lerp(M.shortLegCubes, Mathf.Min(M.shortLegCubes, K.shortLegCubes), ramp);
        kM.longLegCubes = Mathf.Max(kM.shortLegCubes + 1f, Mathf.Lerp(M.longLegCubes, Mathf.Min(M.longLegCubes, K.longLegCubes), ramp));
        // the boost turn's own pace (a planned turn reads its length when it starts); M's everywhere else
        kM.rotSecondsPer90 = kbtStart ? Mathf.Min(M.rotSecondsPer90, K.boostTurnSecondsPer90) : M.rotSecondsPer90;
        kM.rotSecondsPer180 = kbtStart ? Mathf.Min(M.rotSecondsPer180, K.boostTurnSecondsPer180) : M.rotSecondsPer180;
        kM.rotPeakDegPerSec = kbtStart ? Mathf.Max(M.rotPeakDegPerSec, 1.5f * 90f / Mathf.Max(0.3f, K.boostTurnSecondsPer90)) : M.rotPeakDegPerSec;
        // M plans the frame with mOrtho x the boost zoom while the pose clamps that at the cap: near the cap the framing
        // thought it had more room than it showed. Keep the boost zoom inside the cap the frame is planned with.
        if (K.boostZoomInsideCap && mBoostMul > 1f && mOrtho > 1f)
            mBoostMul = Mathf.Max(1f, Mathf.Min(mBoostMul, kP.absoluteZoomCap / mOrtho));
        kUsedThisTick = true;
        TickRailM(dt, kP, kM);
    }

    // 1 on the K levels (and on EASY from easyFromLevel), the profile's share on the level just before, 0 before that.
    float KLevelShare(CameraModeKProfile K)
    {
        var s = pathGen.PlayerSegment;
        if (s == null) return kLevelSerial == int.MinValue ? 0f : kLevelShare;
        DifficultyMode312 mode = DifficultySettings312.Mode;
        if (s.serial != kLevelSerial || mode != kLevelMode)
        {
            kLevelSerial = s.serial; kLevelMode = mode;
            int level = pathGen.LevelIndexOfLeg315(s.serial) + 1;
            bool easy = mode == DifficultyMode312.Easy && K.easyFromLevel > 0 && level >= K.easyFromLevel;
            kLevelShare = level >= K.fromLevel || easy ? 1f : level == K.fromLevel - 1 ? Mathf.Clamp01(K.levelBeforeShare) : 0f;
        }
        return kLevelShare;
    }

    // ------------------------------------------------------------------
    // 3b. Turn before a zig-zag (fast mode). A left/right boost alternates two headings a, b at right angles; with the view
    // at yaw = heading(a + b) both lie on the screen diagonals and the zig-zag climbs straight up the screen, every corner
    // within ~0.7 of a leg either side of its centre line (~13 u for a 36-cube leg; half the screen is ~16 at zoom 34).
    // At the other true-isometric yaws it runs across (or down) the screen: the measured unreadable boosts. So: plan one
    // ordinary M turn (SmoothStep, K's slightly quicker pace) to end boostTurnLeadSeconds before the first double-tap
    // corner, hold that yaw through the boost (M blocks turns on boosts anyway), and hand back to M's own yaw after.
    // ------------------------------------------------------------------
    void KBoostTurnTick(CameraModeKProfile K, float share)
    {
        kbtStart = false;
        if (share <= 0f || K == null || !K.boostTurn || player.PowerAuto || pathGen.tutorialActive) { KBoostTurnEnd(); return; }
        bool found = KNextZigZag(out int id, out bool onZig, out float secs, out Vector3 a, out Vector3 b);

        if (kbtOn)
        {
            if (!found || id != kbtId) { KBoostTurnEnd(); return; }   // the runner is past it (or the path changed)
            if (!kbtStarted)
            {
                if (rRotating && Mathf.Abs(Mathf.DeltaAngle(rYawTo, kbtYaw)) < 1f) { kbtStarted = true; ModeKBoostTurns++; KBoostLog("turn to " + kbtYaw.ToString("F0") + " over " + rRotDur.ToString("F2") + " s, " + secs.ToString("F2") + " s before the zig-zag"); }
                else if (!rRotating && Mathf.Abs(Mathf.DeltaAngle(mYaw, kbtYaw)) <= 1f) kbtStarted = true;
                else if (onZig || secs < KBoostTurnSeconds(K, Mathf.Abs(Mathf.DeltaAngle(mYaw + mLean, kbtYaw))) * K.boostTurnLateShare)
                { ModeKBoostTurnsLate++; KBoostLog("too late, no turn (" + secs.ToString("F2") + " s left)"); kbtDoneId = kbtId; KBoostTurnEnd(); return; }
                else kbtStart = !forkHave && forkW <= 0.01f;   // a fork shot first: wait for it
            }
            return;
        }

        if (!found || onZig || id == kbtDoneId || a.sqrMagnitude < 0.5f || b.sqrMagnitude < 0.5f) return;
        Vector3 sum = new Vector3(a.x + b.x, 0f, a.z + b.z);
        float want = Mathf.Repeat(Mathf.Atan2(sum.x, sum.z) * Mathf.Rad2Deg, 360f);
        float from = rRotating ? rYawTo : mYaw + mLean;
        float deg = Mathf.Abs(Mathf.DeltaAngle(from, want));
        float dur = KBoostTurnSeconds(K, deg);
        if (secs > dur + Mathf.Max(0f, K.boostTurnLeadSeconds)) return;                      // not yet
        kbtDoneId = id;                                                                       // decided for this boost
        if (deg <= K.boostTurnMinDegrees) return;                                             // already climbs the screen
        if (secs < dur * K.boostTurnLateShare) { ModeKBoostTurnsLate++; KBoostLog("too late, no turn (" + secs.ToString("F2") + " s left, turn " + dur.ToString("F2") + " s)"); return; }
        kbtOn = true; kbtStarted = false; kbtYaw = want; kbtId = id;
        kbtStart = !forkHave && forkW <= 0.01f;
    }

    void KBoostTurnEnd() { kbtOn = kbtStart = kbtStarted = false; kbtId = -1; }

    float KBoostTurnSeconds(CameraModeKProfile K, float deg)
    {
        float q = deg / 90f;
        float t = q <= 1.01f ? K.boostTurnSecondsPer90 : Mathf.Lerp(K.boostTurnSecondsPer90, K.boostTurnSecondsPer180, Mathf.Clamp01(q - 1f));
        return Mathf.Max(0.3f, t);
    }

    void KBoostLog(string msg) { if (logForks315Camera || (feelProfile != null && feelProfile.logDecisions)) Debug.Log("[CAM K] boost turn: " + msg); }

    // The runner's next left/right zig-zag boost (or the one it is on): its id, whether the runner is already past its
    // run-in (on the zig-zag itself), seconds of travel to its first double-tap corner (the end of the run-in, boost leg 0),
    // and its two headings (zero until both legs are laid). Doors / staircases between: none.
    bool KNextZigZag(out int id, out bool onZig, out float secs, out Vector3 a, out Vector3 b)
    {
        id = -1; onZig = false; secs = 0f; a = b = Vector3.zero;
        var g = pathGen;
        DynamicPathGenerator.Segment s = g.PlayerSegment;
        if (s == null) return false;
        float cs = Mathf.Max(0.01f, g.cubeSize), v = Mathf.Max(4f, rlSpeed);
        float dist = Mathf.Max(0f, Vector3.Dot(s.endPosition - player.transform.position, s.direction));
        if (s.boost && s.portalRole == 0 && s.boostLeg >= 1)
        {
            id = s.boostId; onZig = true;
            return true;
        }
        for (int hop = 0; hop < 10; hop++)
        {
            float vs = Mathf.Max(v, s.speed > 0f ? s.speed : v);
            if (s.boost && s.portalRole == 0 && s.boostLeg == 0)
            {
                secs += dist / vs;
                id = s.boostId;
                DynamicPathGenerator.Segment n1 = g.SegmentAfter(s);
                bool flat = Mathf.Abs(s.direction.y) < 0.5f;
                if (n1 != null && n1.boost && n1.boostId == id && n1.cubes.Count > 0)
                {
                    if (!flat || Mathf.Abs(n1.direction.y) > 0.5f) return false;   // a staircase: left alone
                    a = s.direction; b = n1.direction;
                }
                return true;
            }
            if (s.portalRole == 1 || s.portalRole == 2) return false;   // a door first (its own forced shot)
            secs += dist / vs;
            if (secs > 6f) return false;
            s = g.SegmentAfter(s);
            if (s == null || s.cubes.Count == 0) return false;
            dist = s.cubes.Count * cs;
        }
        return false;
    }

    // A zig-zag boost on the runner's leg or starting within boostEaseSeconds of travel (power autopilot: none).
    bool KBoostAhead(CameraModeKProfile K)
    {
        if (player.PowerAuto) return false;
        var g = pathGen;
        DynamicPathGenerator.Segment s = g.PlayerSegment;
        if (s == null) return false;
        if (s.boost) return true;
        float v = Mathf.Max(4f, rlSpeed), reach = v * Mathf.Max(0.05f, K.boostEaseSeconds);
        float dist = Mathf.Max(0f, Vector3.Dot(s.endPosition - player.transform.position, s.direction));
        for (int hop = 0; hop < 3 && dist <= reach; hop++)
        {
            s = g.SegmentAfter(s);
            if (s == null || s.cubes.Count == 0) return false;
            if (s.boost) return true;
            dist += s.cubes.Count * g.cubeSize;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Need: for the runner's leg and the next ones, how far the warning its corner gets in M (min(leg, mReach) / speed)
    // falls under the target. The runner's own leg counts until its corner is in reach; a later leg as it comes near.
    // ------------------------------------------------------------------
    float KNeedNow(CameraModeKProfile K)
    {
        var g = pathGen;
        if (player.PowerAuto) return 0f;                     // autopilot: no taps, nothing to read in time
        DynamicPathGenerator.Segment s = g.PlayerSegment;
        if (s == null) return 0f;
        float cs = Mathf.Max(0.01f, g.cubeSize), v = Mathf.Max(4f, rlSpeed);
        float reach = Mathf.Max(4f, K.mReach), shortLen = reach * K.shortLegShare;
        Vector3 run = player.transform.position;
        float need = 0f;
        float runLen = s.cubes.Count * cs;                   // a run of same-direction legs = one leg (the corner is at its end)
        float before = 0f;                                   // distance from the runner to the start of the run (0: on it)
        float toEnd = Mathf.Max(0f, Vector3.Dot(s.endPosition - run, s.direction));
        bool skip = s.portalRole != 0 && !VerticalObstacle(s);
        for (int hop = 0; hop < 6; hop++)
        {
            DynamicPathGenerator.Segment nx = g.SegmentAfter(s);
            if (nx == null || nx.cubes.Count == 0) break;
            if (Vector3.Dot(nx.direction, s.direction) >= 0.9f)
            {
                runLen += nx.cubes.Count * cs; toEnd += nx.cubes.Count * cs;
                skip |= nx.portalRole != 0;
                s = nx;
                continue;
            }
            // a corner at the end of this run
            bool flat = Mathf.Abs(s.direction.y) < 0.5f;
            if (flat && !skip && runLen > shortLen)
            {
                float vLeg = Mathf.Max(v, s.speed > 0f ? s.speed : v);
                if (!K.boostCounts && s.boost) vLeg = v;
                float warn = Mathf.Min(runLen, reach) / vLeg;
                float n = Mathf.Clamp01((K.targetWarningSeconds - warn) / Mathf.Max(0.05f, K.needSpanSeconds))
                        * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shortLen, reach, runLen));
                // timing: the runner's own run until its corner is in reach; a later run as the runner nears it
                float w = before <= 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reach * 0.75f, reach, toEnd))
                                       : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(K.lookAheadSeconds, 0.3f, before / v));
                need = Mathf.Max(need, n * w);
            }
            if (before / v > K.lookAheadSeconds) break;
            // the next run starts at the corner
            before = before <= 0f ? toEnd : before + runLen;
            s = nx;
            runLen = nx.cubes.Count * cs; toEnd = runLen;
            skip = nx.portalRole != 0 && !VerticalObstacle(nx);
        }
        return need;
    }

    // The first corner ahead within `maxSeconds` of travel, and 3 cubes of the leg after it (what the probe calls readable).
    bool KCornerAhead(float maxSeconds, out Vector3 corner, out Vector3 peek)
    {
        corner = peek = Vector3.zero;
        var g = pathGen;
        DynamicPathGenerator.Segment s = g.PlayerSegment;
        if (s == null) return false;
        float cs = Mathf.Max(0.01f, g.cubeSize), v = Mathf.Max(4f, rlSpeed);
        float dist = Mathf.Max(0f, Vector3.Dot(s.endPosition - player.transform.position, s.direction));
        for (int hop = 0; hop < 5; hop++)
        {
            DynamicPathGenerator.Segment nx = g.SegmentAfter(s);
            if (nx == null || nx.cubes.Count == 0) return false;
            if (Vector3.Dot(nx.direction, s.direction) < 0.9f)
            {
                if (dist / v > maxSeconds) return false;
                corner = s.endPosition;
                peek = nx.startPosition + nx.direction * (Mathf.Min(3, nx.cubes.Count - 1) * cs);
                return true;
            }
            dist += nx.cubes.Count * cs;
            s = nx;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // 1. Reach slide (from ForkShotShift315, measured from M's slide target like the fork shift, so it never feeds back
    // on itself): a corner that does not fit pulls the frame toward it until the corner and 3 cubes of the next leg sit
    // inside the comfort window - but only as far as the runner stays inside its (widened) box / runnerMaxDown (and above the
    // thumb band). It only ever moves toward the corner; where the corner already fits it is 0 and M frames it.
    // ------------------------------------------------------------------
    Vector3 KSlide315(Vector3 focus, float dt, CameraFeelProfile P)
    {
        CameraModeKProfile K = modeKProfile;
        Vector3 want = Vector3.zero;
        float w = ModeKActive ? Mathf.SmoothStep(0f, 1f, kNeed) * (1f - Mathf.SmoothStep(0f, 1f, forkW)) : 0f;
        Vector2 dbg = Vector2.zero;
        if (w > 0.001f && KCornerAhead(K.slideCornerSeconds, out Vector3 corner, out Vector3 peek))
        {
            float orthoNow = mOrtho * mBoostMul, orthoTo = Mathf.Max(mOrtho, rzTarget) * mBoostMul;
            float hh = orthoTo, hw = orthoTo * ModeAspect();
            float soft = P.softFrameLimit, pad = P.mustSeePadding;
            float xr = (soft - (1f - fR)) * hw, xl = -(soft - (1f + fL)) * hw;
            float yt = Mathf.Min(soft - (1f - fT), fHud) * hh, yb = -(soft - (1f + fB)) * hh;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            Accum(corner - focus, pad, ref minX, ref maxX, ref minY, ref maxY);
            Accum(peek - focus, pad, ref minX, ref maxX, ref minY, ref maxY);
            float sx = maxX > xr ? maxX - xr : minX < xl ? minX - xl : 0f;
            float sy = maxY > yt ? maxY - yt : minY < yb ? minY - yb : 0f;
            // the runner's box, in the shot on screen now
            hh = orthoNow; hw = orthoNow * ModeAspect();
            Vector3 dr = RailRunnerPoint() - focus;
            float rx = Vector3.Dot(dr, mRight), ry = Vector3.Dot(dr, mUp);
            float bx = Mathf.Max(0.05f, P.runnerSafeX - 0.06f) * hw;   // P = the copy K hands M: its box already widened by need
            float lo = -Mathf.Min(K.runnerMaxDown, -Mathf.Max(P.runnerSafeYMin, fThumbY + 0.08f)) * hh;   // lowest the runner may sit
            float hi = (Mathf.Min(P.runnerSafeYMax, fHud) - 0.08f) * hh;
            if (sx > 0f) sx = Mathf.Clamp(sx, 0f, Mathf.Max(0f, rx + bx));
            else if (sx < 0f) sx = Mathf.Clamp(sx, Mathf.Min(0f, rx - bx), 0f);
            if (sy > 0f) sy = Mathf.Clamp(sy, 0f, Mathf.Max(0f, ry - lo));
            else if (sy < 0f) sy = Mathf.Clamp(sy, Mathf.Min(0f, ry - hi), 0f);
            want = (mRight * sx + mUp * sy) * w;
        }
        mKShift = Vector3.SmoothDamp(mKShift, want, ref mKShiftVel, Mathf.Max(0.05f, K != null ? K.slideSmooth : 0.8f), float.MaxValue, dt);
        {
            float hh = Mathf.Max(0.01f, mOrtho * mBoostMul), hw = Mathf.Max(0.01f, hh * ModeAspect());
            ModeKSlide = new Vector2(Vector3.Dot(mKShift, mRight) / hw, Vector3.Dot(mKShift, mUp) / hh);
        }
        return mKShift;
    }

    // ------------------------------------------------------------------
    // 2. Long-leg lean (from ForkShotTick315; added to the fork lean, so the basis and the pose both have it). The lean,
    // within +-leanMax, that frames the runner, the corner ahead and 3 cubes of the next leg in the smallest shot, less
    // a cost per degree - a long leg turned a little more up the screen. As the corner comes near the box is small and the
    // cost wins: the lean eases back before the turn. None during a planned turn or a fork shot. Slow (leanRate).
    // ------------------------------------------------------------------
    float KLeanTick315(float dt)
    {
        CameraModeKProfile K = modeKProfile;
        float target = 0f;
        if (ModeKActive && K.leanMax > 0.1f && kNeed > 0.001f && !rRotating && !forkHave && forkW <= 0.001f
            && KCornerAhead(K.slideCornerSeconds, out Vector3 corner, out Vector3 peek))
            target = BestKLean(mYaw + mLean, RailRunnerPoint(), corner, peek, K.leanMax) * Mathf.SmoothStep(0f, 1f, kNeed);
        float smooth = K != null ? K.leanSmooth : 1.1f, rate = K != null ? K.leanRate : 4f;
        mKLean315 = Mathf.SmoothDamp(mKLean315, target, ref mKLeanVel, Mathf.Max(0.05f, smooth), Mathf.Max(0.5f, rate), dt);
        if (Mathf.Abs(mKLean315) < 0.005f && target == 0f) mKLean315 = mKLeanVel = 0f;
        return mKLean315 + TutorialLeanTick(dt);
    }

    float BestKLean(float baseYaw, Vector3 run, Vector3 corner, Vector3 peek, float max)
    {
        float aspect = Mathf.Max(0.1f, ModeAspect());
        float best = 0f, bestScore = float.MaxValue;
        int n = Mathf.CeilToInt(max * 2f);
        for (int k = -n; k <= n; k++)
        {
            float lean = Mathf.Clamp(k * 0.5f, -max, max);
            Basis(baseYaw + lean, out Vector3 r, out Vector3 u, out Vector3 f);
            Vector3 a = corner - run, b = peek - run;
            float ax = Vector3.Dot(a, r), ay = Vector3.Dot(a, u), bx = Vector3.Dot(b, r), by = Vector3.Dot(b, u);
            float w = Mathf.Max(Mathf.Abs(ax), Mathf.Abs(bx), Mathf.Abs(ax - bx));   // sideways span (runner at one end)
            float h = Mathf.Max(Mathf.Abs(ay), Mathf.Abs(by), Mathf.Abs(ay - by));
            float size = Mathf.Max(w / aspect, h);                                     // the half-height-ish this needs
            float score = size + 0.12f * Mathf.Abs(lean);
            if (score < bestScore - 0.001f) { bestScore = score; best = lean; }
        }
        return best;
    }
}
