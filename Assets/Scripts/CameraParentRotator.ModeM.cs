using UnityEngine;

/// <summary>
/// MODE M - "preview" (scene MainScene prop camera 3.14). Only a rig with a CameraModeMProfile offers it (the 3.14 scene's,
/// whose rig starts in M); in the Editor / development builds the M key switches between M and D, and back.
///
/// Mode D (rail) with these changes:
///   1. Corners by TIME. Up to previewCorners (3) upcoming corners are framed, each with a peek of the leg after it so its
///      direction reads. A corner joins the framing smoothly as it comes within cornerFullSeconds + cornerJoinSeconds of
///      travel, so on short-leg levels (level 2) three corners are in view, and on long-leg levels the camera still shows
///      the same SECONDS of what is coming (one or two corners) instead of a fixed share of a long leg.
///   2. Forward focus: the route lookAheadSeconds ahead is always framed, and the lead may put the runner a little
///      further behind centre (leadMax) - a long leg gets room ahead without zooming out.
///      The preview is held by the ZOOM; the slide is D's (runner + imminent corner). An optional preview slide
///      (profile previewSlide, off) frames it by sliding instead - measured shakier, see the profile tooltip.
///   3. Zoom in one band (zoomFloor .. zoomCap by speed): it widens for the preview up to its cap, never past it.
///      Larger hysteresis, a longer delay before tightening and slower rates, so it does not breathe at each corner.
///   4. Planned turns are slower (rotSecondsPer90 / rotPeakDegPerSec) and never run on top of the obstacle-leg chase
///      glide: a turn waits (or eases to a pause) while the chase shot glides in or out, and runs while the chase shot
///      fully covers the live one (unseen).
///   5. The safety net corrects more softly (netSmooth / netRelease).
/// The obstacle-leg chase (ObstacleLegCamera) reads ModeMActive for its own M behaviour (S-curve glide in, longer glide
/// back, chained legs turned in one move, milder exit framing).
/// Every other mode, and every scene without the profile, is unchanged.
/// </summary>
public partial class CameraParentRotator
{
    [Header("Mode M - preview (3.14 only)")]
    [Tooltip("Tuning for camera mode M. Only the 3.14 scene's rig has one; without it the M key does nothing.")]
    [SerializeField] CameraModeMProfile modeMProfile;

    public CameraModeMProfile ModeMProfile => modeMProfile;
    /// <summary>True while mode M drives the pose.</summary>
    public bool ModeMActive => activeMode == CameraMode.M_Preview && modeInit && feelProfile != null && modeMProfile != null;
    /// <summary>Diagnostics: corners the M framing holds right now (weight over one half), and the zoom it asks for.</summary>
    public int ModeMCornersFramed { get; private set; }
    public float ModeMZoomNeed { get; private set; }

    /// <summary>Diagnostics (CamProbe314): what moved the M focus this frame, in half-screens of the current shot.</summary>
    public struct MDebug
    {
        public float slideTx, slideTy;   // the preview slide's target
        public float slideX, slideY;     // the smoothed slide
        public float clampX, clampY;     // the runner safety clamp's pull
        public float netX, netY;         // the safety net offset
        public float leadX, leadY;       // the rail lead point, from the runner
        public float w0, w1, w2;         // corner weights
        public float yaw, lean, ortho, zoomTarget;
        public bool rotating;
        public string turns;             // upcoming corners: R / L (flat turns), V (up / down)
        public float forkW;              // 3.15 fork shot weight (lean includes its lean)
    }
    public MDebug ModeMDebug;

    string TurnString(int count)
    {
        var g = pathGen;
        var sb = new System.Text.StringBuilder(count);
        for (int k = 0; k < Mathf.Min(count, g.RouteCornerCount); k++)
        {
            int ci = g.RouteCornerIdx[k];
            if (ci < 1 || ci + 1 >= g.RouteCount) { sb.Append('?'); continue; }
            Vector3 a = g.RoutePts[ci] - g.RoutePts[ci - 1], b = g.RoutePts[ci + 1] - g.RoutePts[ci];
            float cy = Vector3.Cross(new Vector3(a.x, 0f, a.z).normalized, new Vector3(b.x, 0f, b.z).normalized).y;
            sb.Append(cy > 0.5f ? 'R' : cy < -0.5f ? 'L' : 'V');
        }
        return sb.ToString();
    }

    static int mPreferM = -1;                      // the M key's last choice (1 = M, 0 = not M, -1 = none yet), kept for this play session
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetModeMStatics() { mPreferM = -1; }

    CameraMode mBackMode = CameraMode.D_Rail;
    bool mPrefApplied;
    float mToastUntil = -1f;
    float mTurnScale = 1f;                         // planned-turn speed share: eases to 0 while the chase glides
    ObstacleLegCamera mObsCam;
    float mObsLookTime = -10f;
    float mVertW;                                  // 3.15: 1 while on a vertical obstacle leg (eased)

    static bool VerticalObstacle(DynamicPathGenerator.Segment s) => s != null && s.portalRole == 3 && Mathf.Abs(s.direction.y) > 0.9f;

    /// <summary>Switches between mode M and the mode the rig was in before (the M key). No-op without a profile.</summary>
    public void ToggleModeM() => SetModeM(cameraMode != CameraMode.M_Preview);

    public void SetModeM(bool on)
    {
        if (modeMProfile == null) return;
        if (on && cameraMode != CameraMode.M_Preview) { mBackMode = cameraMode; cameraMode = CameraMode.M_Preview; }
        else if (!on && cameraMode == CameraMode.M_Preview) cameraMode = mBackMode == CameraMode.M_Preview ? CameraMode.D_Rail : mBackMode;
        mPreferM = cameraMode == CameraMode.M_Preview ? 1 : 0;
        mToastUntil = Time.unscaledTime + 2f;
    }

    // From Update (Modes.cs): the key, and the choice carried over a scene reload.
    void ModeMInput()
    {
        if (modeMProfile == null) { if (cameraMode == CameraMode.M_Preview) cameraMode = CameraMode.D_Rail; return; }
        if (!mPrefApplied)
        {
            // the scene's own mode (3.14: M) unless the M key chose otherwise earlier in this play session
            mPrefApplied = true;
            if (mPreferM == 1 && cameraMode != CameraMode.M_Preview) SetModeM(true);
            else if (mPreferM == 0 && cameraMode == CameraMode.M_Preview) SetModeM(false);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.M)) { ToggleModeM(); Debug.Log("[CAM M] M key: camera mode " + cameraMode); }
#endif
    }

    void ResetModeM()
    {
        mTurnScale = 1f;
        mVertW = 0f;
        ResetForkShot315();
        ModeMCornersFramed = 0;
    }

    // ------------------------------------------------------------------
    // The obstacle-leg chase shot: 1 while it glides in or out (or is about to on this leg), 0 otherwise.
    // ------------------------------------------------------------------
    float ChaseGlide(out bool chaseCovers)
    {
        chaseCovers = false;
        if (mObsCam == null && Time.unscaledTime - mObsLookTime > 1f) { mObsLookTime = Time.unscaledTime; mObsCam = pathGen.GetComponent<ObstacleLegCamera>(); }
        if (mObsCam == null) return 0f;
        float w = mObsCam.Weight;                       // last frame's (the chase writes after this tick)
        chaseCovers = w > 0.985f;
        if (w > 0.002f && w < 0.985f) return 1f;
        if (pathGen.PlayerOnChaseObstacleLeg && w <= 0.985f) return 1f;   // on the leg, glide not started / not done (a vertical one has no chase)
        return 0f;
    }

    // True if the runner reaches an obstacle leg before a turn of `seconds` could finish (it would run into the glide in).
    bool ObstacleLegWithin(float seconds)
    {
        var g = pathGen;
        if (g.RouteCornerCount == 0) return false;
        DynamicPathGenerator.Segment next = g.SegmentAfter(g.PlayerSegment);
        if (!DynamicPathGenerator.IsChaseObstacleLeg(next)) return false;   // (a vertical obstacle leg has no chase glide)
        return g.RouteArcs[g.RouteCornerIdx[0]] < Mathf.Max(4f, rlSpeed) * seconds;
    }

    // Degrees the glide back from the current chase shot would swing if the live shot were at `liveYaw` (the chase can
    // drift to either side of its leg, ChaseOffset off the heading).
    float GlideBackSwing(float liveYaw)
    {
        float h = mObsCam.ChaseHeading, off = mObsCam.ChaseOffset;
        return Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(liveYaw, h + off)), Mathf.Abs(Mathf.DeltaAngle(liveYaw, h - off)));
    }

    // True if turning the live shot to `desired` brings it nearer the chase shot of the obstacle leg after this one (the
    // chase sits chaseYawOffset off that leg's heading, on either side): the glide in will then swing that much less.
    bool TurnEasesChase(float desired)
    {
        var g = pathGen;
        DynamicPathGenerator.Segment next = g.SegmentAfter(g.PlayerSegment);
        if (!DynamicPathGenerator.IsChaseObstacleLeg(next)) return false;
        Vector3 d = next.direction; d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) return false;
        float h = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, off = mObsCam != null ? mObsCam.chaseYawOffset : 14f;
        float now = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(mYaw + mLean, h + off)), Mathf.Abs(Mathf.DeltaAngle(mYaw + mLean, h - off)));
        float after = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(desired, h + off)), Mathf.Abs(Mathf.DeltaAngle(desired, h - off)));
        return after + 10f < now;
    }

    // ------------------------------------------------------------------
    // MODE M (from TickRailModes; RailNet and WriteModePose run after)
    // ------------------------------------------------------------------
    void TickRailM(float dt, CameraFeelProfile P, CameraModeMProfile M)
    {
        float glide = ChaseGlide(out bool covers);
        bool hold = M.holdTurnsDuringChaseGlide && glide > 0f;

        // ---- yaw: D's plan decides when / what ----
        float desired = DesiredYaw(out DynamicPathGenerator.PathZone zone);
        bool holdFirstLeg = FirstLegHold(dt);
        if (holdFirstLeg && !rRotating) desired = mYaw;
        bool allow = !holdFirstLeg && !RailRotationBlocked(zone, P) && !hold;
        if (allow && !rRotating && M.holdTurnsDuringChaseGlide && Mathf.Abs(Mathf.DeltaAngle(mYaw, desired)) > 1f
            && ObstacleLegWithin(MRotationSeconds(Mathf.Abs(Mathf.DeltaAngle(mYaw + mLean, desired)), M))
            && !TurnEasesChase(desired))
            allow = false;   // it would still be turning when the chase glides in: let it run under the chase instead
        // under the chase shot a turn starts only if the glide back will still be short: one that ends far from the chase
        // (measured: live turned 135 -> 225 under a chase at 104, glide back 121 deg at 210 deg/s) waits for the glide back
        // and runs afterwards at the normal rate
        if (allow && !rRotating && covers && mObsCam != null && pathGen.PlayerOnChaseObstacleLeg
            && GlideBackSwing(desired) > M.maxGlideBackSwing && GlideBackSwing(desired) > GlideBackSwing(mYaw + mLean) + 1f)
            allow = false;
                             // (unless it turns the live shot toward the chase shot: then it starts, pauses for the glide,
                             // and the glide in has that much less to swing - measured 119 deg at 127 deg/s without)
        // a turn under way eases to a pause during a glide, and hurries while the chase shot covers it (unseen)
        float goal = hold ? 0f : (covers ? 2.5f : 1f);
        mTurnScale = Mathf.MoveTowards(mTurnScale, goal, dt * 2.5f / Mathf.Max(0.05f, M.turnPauseEase));
        RailBudget(dt, P, rRotating ? RailPlannedYawRate() * Mathf.Min(1f, mTurnScale) : (allow && Mathf.Abs(Mathf.DeltaAngle(mYaw, desired)) > 1f ? 45f : 0f));
        RailRotationTickM(dt, P, M, desired, allow);

        // ---- lean toward the next zone's yaw (as D; never during a glide) ----
        float leanYaw = mYaw, progress = 0f;
        DynamicPathGenerator.PathZone pz = pathGen.PlayerZone;
        if (!rRotating && pz != null)
        {
            DynamicPathGenerator.PathZone next = pathGen.GetZoneAfter(pz);
            SolveZone(next);
            if (next != null && next.framingSolved) { leanYaw = next.optimalCameraYaw; progress = pathGen.PlayerProgressThrough(pz); }
        }
        RailLean(dt, P, leanYaw, progress, !rRotating && !hold && !RailRotationBlocked(pz, P));
        ForkShotTick315(dt, P, M);   // 3.15 branches: the fork shot's weight and lean (0 elsewhere)
        Basis(mYaw + mLean + mForkLean, out mRight, out mUp, out mFwd);

        // ---- focus: D's rail lead (a little more room), then the preview slide ----
        float ortho = mOrtho * mBoostMul, hw = ortho * ModeAspect();
        const float isoScreenX = 0.7071f;
        float maxDist = Mathf.Max(0.5f, M.leadMax * hw / isoScreenX);
        float want = P.railLeadD * rlSpeed + P.leadRoom * hw / isoScreenX;
        want = maxDist * Tanh(want / maxDist);
        rlLeadDist = Mathf.SmoothDamp(rlLeadDist, want, ref rlLeadDistVel, Mathf.Max(0.05f, P.leadRoomSmooth * 1.5f), float.MaxValue, dt);
        Vector3 railPt = RailPointAt(rlLeadDist, P);
        railPt = RailLeadGlide315(railPt, dt);   // 3.15: a route swap (fork commit to the other branch) glides the lead over instead of flipping it in one frame (inert elsewhere)
        // boost zig-zags / power autopilot: legs of ~0.8 s alternate side to side, so the preview (route ahead + corners)
        // flipped sides every leg and the camera's sideways speed pulsed with it (measured on Moo: the "shake" in fast
        // mode). There D's slide - the runner and the imminent corner only - holds a straight line (measured calm).
        bool fast = M.fastUsesDSlide && (pathGen.PlayerOnZigZagBoost || player.PowerAuto || pathGen.PowerZoom > 1.001f);
        // 3.15 vertical obstacle leg (a climb / dive with obstacles, no chase shot): look further ahead, and slide toward
        // what is coming - on a straight climb that holds still and leaves the runner on the trailing side
        mVertW = Mathf.MoveTowards(mVertW, pathGen.PlayerOnVerticalObstacleLeg ? 1f : 0f, dt / Mathf.Max(0.05f, M.verticalObstacleEase));
        float lookAhead = Mathf.Lerp(M.lookAheadSeconds, Mathf.Max(M.lookAheadSeconds, M.verticalObstacleLookAheadSeconds), Mathf.SmoothStep(0f, 1f, mVertW));
        bool preview = M.previewSlide || (M.verticalObstaclePreviewSlide && mVertW > 0.5f);
        Vector3 target = fast || !preview ? SoftSlide(railPt, dt, P, 0.7f) : PreviewSlide(railPt, dt, P, M, lookAhead);
        target += ForkShotShift315(target, dt, P, M);   // 3.15 branches: the fork corner and both ways into the frame (0 elsewhere)
        RailFocusFollow(target, dt, P);
        Vector3 unclamped = mFocus;
        mFocus = RunnerSafetyClamp(mFocus, P);
        ForkCommitGlide315(mFocus, dt);   // 3.15 branches: a fork commit's route swap glides instead of popping (inert elsewhere)
        if (smoothTeleportGlide) mFocus = TeleportGlideApply(mFocus, dt);

        // ---- zoom ----
        PreviewZoom(dt, P, M, mFocus + emOff, lookAhead);

        // ---- diagnostics ----
        {
            float hh = Mathf.Max(0.01f, ortho), hw2 = Mathf.Max(0.01f, hw);
            Vector3 c = mFocus - unclamped, lead = railPt - RailRunnerPoint();
            ModeMDebug.slideX = Vector3.Dot(rSlide, mRight) / hw2; ModeMDebug.slideY = Vector3.Dot(rSlide, mUp) / hh;
            ModeMDebug.clampX = Vector3.Dot(c, mRight) / hw2; ModeMDebug.clampY = Vector3.Dot(c, mUp) / hh;
            ModeMDebug.netX = Vector3.Dot(emOff, mRight) / hw2; ModeMDebug.netY = Vector3.Dot(emOff, mUp) / hh;
            ModeMDebug.leadX = Vector3.Dot(lead, mRight) / hw2; ModeMDebug.leadY = Vector3.Dot(lead, mUp) / hh;
            ModeMDebug.yaw = mYaw; ModeMDebug.lean = mLean + mForkLean; ModeMDebug.forkW = forkW; ModeMDebug.ortho = mOrtho; ModeMDebug.zoomTarget = rzTarget;
            ModeMDebug.rotating = rRotating;
            ModeMDebug.turns = TurnString(3);
        }
    }

    float MRotationSeconds(float deg, CameraModeMProfile M)
    {
        float q = deg / 90f;
        float t = q <= 1.01f ? M.rotSecondsPer90 : Mathf.Lerp(M.rotSecondsPer90, M.rotSecondsPer180, Mathf.Clamp01(q - 1f));
        return Mathf.Max(t, 1.5f * deg / Mathf.Max(1f, M.rotPeakDegPerSec), 0.3f);
    }

    void RailRotationTickM(float dt, CameraFeelProfile P, CameraModeMProfile M, float desiredYaw, bool allowStart)
    {
        if (!rRotating && allowStart && Mathf.Abs(Mathf.DeltaAngle(mYaw, desiredYaw)) > 1f)
        {
            rRotating = true;
            rYawFrom = mYaw + mLean; mLean = 0f; mLeanVel = 0f;     // the lean is folded into the move: no pop
            rYawTo = desiredYaw; rRotU = 0f;
            rRotDur = TurnSeconds(MRotationSeconds(Mathf.Abs(Mathf.DeltaAngle(rYawFrom, rYawTo)), M));
            if (P.logDecisions) Debug.Log("[CAM M] rotate " + rYawFrom.ToString("F0") + " -> " + rYawTo.ToString("F0") + " over " + rRotDur.ToString("F2") + " s");
        }
        if (!rRotating) return;
        rRotU = Mathf.Clamp01(rRotU + dt / rRotDur * TurnShare * mTurnScale);
        mYaw = Mathf.LerpAngle(rYawFrom, rYawTo, Mathf.SmoothStep(0f, 1f, rRotU));
        if (rRotU >= 1f) { mYaw = rYawTo; rRotating = false; }
    }

    // Weight (0..1) of upcoming corner k in the framing: 1 within cornerFullSeconds of travel, joining over cornerJoinSeconds.
    float CornerWeight(int k, float v, CameraModeMProfile M)
    {
        var g = pathGen;
        float t = g.RouteArcs[g.RouteCornerIdx[k]] / v;
        float full = M.cornerFullSeconds.Evaluate(rlS01);
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(full + Mathf.Max(0.1f, M.cornerJoinSeconds), full, t));
    }

    // Route index `peekCubes` into the leg after corner k (never past that leg).
    int PeekIndex(int k, CameraModeMProfile M)
    {
        var g = pathGen;
        int ci = g.RouteCornerIdx[k];
        int end = k + 1 < g.RouteCornerCount ? g.RouteCornerIdx[k + 1] - 1 : g.RouteCount - 1;
        return Mathf.Clamp(ci + Mathf.RoundToInt(Mathf.Max(0f, M.peekCubes) / Mathf.Max(0.1f, pathGen.cubeSize)), ci, Mathf.Max(ci, end));
    }

    int RouteIndexAtArc(float arc)
    {
        var g = pathGen;
        int n = g.RouteCount, i = 1;
        while (i < n - 1 && g.RouteArcs[i] < arc) i++;
        return Mathf.Min(i, n - 1);
    }

    // ------------------------------------------------------------------
    // Preview slide: eases the runner, the route lookAheadSeconds ahead and the corners by their weights inside
    // softFrameLimit (under the HUD). What cannot fit is cut at the FAR end: the runner keeps its safe box, so it ends up
    // on the trailing side and the frame shows as much of what is coming as it can.
    // ------------------------------------------------------------------
    Vector3 PreviewSlide(Vector3 focus, float dt, CameraFeelProfile P, CameraModeMProfile M, float lookAhead)
    {
        // The window is the shot the zoom is heading to: a widening already under way makes room, so the slide does not
        // first do that work and then hand it back (a slide out and back while the zoom catches up).
        float orthoNow = mOrtho * mBoostMul, orthoTo = Mathf.Max(mOrtho, rzTarget) * mBoostMul;
        float hh = orthoTo, hw = orthoTo * ModeAspect();
        float soft = P.softFrameLimit, pad = P.mustSeePadding;
        float xr = (soft - (1f - fR)) * hw, xl = -(soft - (1f + fL)) * hw;
        float yt = Mathf.Min(soft - (1f - fT), fHud) * hh, yb = -(soft - (1f + fB)) * hh;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        var g = pathGen;
        float v = Mathf.Max(4f, rlSpeed);
        Vector3 run = RailRunnerPoint();
        Accum(run - focus, pad, ref minX, ref maxX, ref minY, ref maxY);
        float sx = ShiftRange(minX, maxX, xl, xr), sy = ShiftRange(minY, maxY, yb, yt);

        // Then the route lookAheadSeconds ahead and the corners, nearest first, each by its time weight AND by how well it
        // fits in the window together with everything nearer (fading out over fitMargin as it stops fitting). Content that
        // does not fit is never centred: in a spiral (R, R, R) the corners lie on alternating sides, and centring a set
        // that overflows swung the target from side to side as each corner joined or was passed - the camera went one
        // way and came back within a second. What does not fit is left to the zoom (up to its cap).
        float wx = xr - xl, wy = yt - yb, margin = Mathf.Max(0.01f, M.fitMargin * hw);
        int framed = 0;
        int nc = Mathf.Min(M.previewCorners, g.RouteCornerCount);
        ModeMDebug.w0 = ModeMDebug.w1 = ModeMDebug.w2 = 0f;
        for (int k = -1; k < nc; k++)
        {
            float wt = k < 0 ? (g.RouteCount > 1 ? 1f : 0f) : CornerWeight(k, v, M);
            if (k == 0) ModeMDebug.w0 = wt; else if (k == 1) ModeMDebug.w1 = wt; else if (k == 2) ModeMDebug.w2 = wt;
            if (wt <= 0f) break;          // in order: the ones after are farther
            float nMinX = minX, nMaxX = maxX, nMinY = minY, nMaxY = maxY;
            if (k < 0) Accum(RoutePointAt(v * lookAhead) - focus, pad, ref nMinX, ref nMaxX, ref nMinY, ref nMaxY);
            else
            {
                int ci = g.RouteCornerIdx[k];
                Accum(g.RoutePts[Mathf.Max(0, ci - 1)] - focus, pad, ref nMinX, ref nMaxX, ref nMinY, ref nMaxY);
                Accum(g.RoutePts[ci] - focus, pad, ref nMinX, ref nMaxX, ref nMinY, ref nMaxY);
                Accum(g.RoutePts[PeekIndex(k, M)] - focus, pad, ref nMinX, ref nMaxX, ref nMinY, ref nMaxY);
                ForkAccum315(ci, focus, pad, M, ref nMinX, ref nMaxX, ref nMinY, ref nMaxY);   // 3.15 branches: the fork's other way too (no-op elsewhere)
            }
            float over = Mathf.Max((nMaxX - nMinX) - wx, (nMaxY - nMinY) - wy);   // > 0: would not fit
            float fit = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-margin, 0f, over));
            float w = wt * fit;
            if (w <= 0.001f) break;       // it does not fit: neither do the ones after it
            minX = nMinX; maxX = nMaxX; minY = nMinY; maxY = nMaxY;
            sx = Mathf.Lerp(sx, ShiftRange(minX, maxX, xl, xr), w);
            sy = Mathf.Lerp(sy, ShiftRange(minY, maxY, yb, yt), w);
            if (k >= 0 && w > 0.5f) framed++;
        }
        ModeMCornersFramed = framed;

        // the runner keeps its safe box in the CURRENT shot (and stays above the thumb band)
        hh = orthoNow; hw = orthoNow * ModeAspect();
        Vector3 dr = run - focus;
        float rx = Vector3.Dot(dr, mRight), ry = Vector3.Dot(dr, mUp);
        // (slideRunnerMargin inside the safety clamp's box, so the clamp stays an emergency limit and never steers)
        float mg = Mathf.Max(0.05f, M.slideRunnerMargin);
        float sfx = Mathf.Max(0.05f, P.runnerSafeX - mg) * hw;
        float sfLo = Mathf.Max(P.runnerSafeYMin + mg, fThumbY + 0.04f + mg) * hh, sfHi = (Mathf.Min(P.runnerSafeYMax, fHud) - mg) * hh;
        sx = Mathf.Clamp(sx, rx - sfx, rx + sfx);
        if (sfLo < sfHi) sy = Mathf.Clamp(sy, ry - sfHi, ry - sfLo);
        ModeMDebug.slideTx = sx / Mathf.Max(0.01f, hw); ModeMDebug.slideTy = sy / Mathf.Max(0.01f, hh);
        rSlide = Vector3.SmoothDamp(rSlide, mRight * sx + mUp * sy, ref rSlideVel, Mathf.Max(0.05f, M.slideSmooth), float.MaxValue, dt);
        return focus + rSlide;
    }

    // ------------------------------------------------------------------
    // Preview zoom: the fit of the runner + lookAheadSeconds of route, then each corner by its weight, all in
    // [zoomFloor, zoomCap(s)]. Widens when the fit needs it; tightens only after zoomTightenDelay, past the hysteresis,
    // slowly.
    // ------------------------------------------------------------------
    void PreviewZoom(float dt, CameraFeelProfile P, CameraModeMProfile M, Vector3 focus, float lookAhead)
    {
        float aspect = ModeAspect();
        float floor = M.zoomFloor;
        var g = pathGen;
        int n = g.RouteCount;
        // long legs (the runner's own or the next one) raise the cap a little: a leg that cannot fit at the level-2 zoom
        // (door runways and obstacle legs are not counted: they have their own shots)
        DynamicPathGenerator.Segment ps = g.PlayerSegment, nx = ps != null ? g.SegmentAfter(ps) : null;
        float legCubes = ps != null && (ps.portalRole == 0 || VerticalObstacle(ps)) ? ps.cubes.Count : 0f;   // (3.15 vertical obstacle leg: no shot of its own)
        if (nx != null && nx.portalRole == 0) legCubes = Mathf.Max(legCubes, nx.cubes.Count);
        float extra = M.longLegExtraZoom * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(M.shortLegCubes, M.longLegCubes, legCubes * pathGen.cubeSize));
        float cap = Mathf.Max(floor, Mathf.Min(M.zoomCap.Evaluate(rlS01) + extra + ForkExtraCap315(M), P.absoluteZoomCap));   // (3.15 fork shot: a little wider)
        float req = floor;
        if (n > 1)
        {
            float v = Mathf.Max(4f, rlSpeed), soft = P.softFrameLimit;
            int thumbLast = g.RouteCornerCount > 0 ? g.RouteCornerIdx[0] : n - 1;
            req = FitHalfHeight(focus, RouteIndexAtArc(v * lookAhead), thumbLast, soft, aspect, P);
            int nc = Mathf.Min(M.previewCorners, g.RouteCornerCount);
            for (int k = 0; k < nc; k++)
            {
                float w = CornerWeight(k, v, M);
                if (w <= 0f) break;
                float rk = Mathf.Min(cap, FitHalfHeight(focus, PeekIndex(k, M), thumbLast, soft, aspect, P));
                rk = Mathf.Max(rk, Mathf.Min(cap, ForkFitHalfHeight315(g.RouteCornerIdx[k], focus, soft, aspect, P, M)));   // 3.15 branches (0 elsewhere)
                req = Mathf.Lerp(req, Mathf.Max(req, rk), w);
            }
            // 3.15 fork shot: the runner, the fork corner and both branches (0 elsewhere)
            float fk = ForkShotFit315(focus, soft, aspect, P);
            if (fk > 0f) req = Mathf.Lerp(req, Mathf.Max(req, Mathf.Min(cap, fk)), Mathf.SmoothStep(0f, 1f, forkW));
        }
        req = Mathf.Clamp(req, floor, cap);
        ModeMZoomNeed = req;
        if (req > rzTarget) { rzTarget = req; rzLastWiden = Time.time; }
        else if (req < rzTarget * (1f - M.zoomHysteresis) && Time.time - rzLastWiden > M.zoomTightenDelay) rzTarget = req;
        rzTarget = Mathf.Clamp(rzTarget, floor, cap);
        float maxRate = rzTarget > mOrtho ? M.zoomWidenPerSecond : M.zoomTightenPerSecond;
        maxRate = Mathf.Max(0.05f, Mathf.Min(maxRate, rZoomRateAllowed));
        mOrtho = Mathf.SmoothDamp(mOrtho, rzTarget, ref rzVel, Mathf.Max(0.05f, M.zoomSmooth), maxRate, dt);
    }
}
