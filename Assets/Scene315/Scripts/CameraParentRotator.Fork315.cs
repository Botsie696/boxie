using UnityEngine;

/// <summary>
/// 3.15 branches, mode M: a waiting fork's other branch is framed with the route corner it leaves from - its first cube and
/// a peek into it join that corner's set (PreviewSlide) and its zoom need (PreviewZoom), with the corner's own weight, so
/// both ways are on screen before the runner chooses. DynamicPathGenerator.ForkOtherFramePoints answers 0 in every other
/// scene and whenever no fork waits, so nothing changes there.
/// </summary>
public partial class CameraParentRotator
{
    readonly Vector3[] forkFramePts = new Vector3[4];

    // ------------------------------------------------------------------
    // FORK SHOT (mode M, 3.15). A fork is a decision: the player has to see that there are TWO legs, and where each goes,
    // before the corner (players should know a choice is coming and what it is). Game cameras do this with a "cue focus"
    // - the frame is pulled toward a point of interest - plus a short establishing pull-back, and they keep the camera
    // steady while the input is due; after the choice they commit to the route taken. Here, from forkShowSeconds before
    // the fork corner until the runner has chosen:
    //   1. Cue focus: the frame slides (on top of D's slide) to hold the runner, the corner and forkPeekSeconds of BOTH
    //      branches; the runner keeps its safe box.
    //   2. Pull-back: the zoom fits that set, its cap raised by forkExtraZoom.
    //   3. Lean: the view turns up to forkLeanMax so the branches open into a V on screen (as far apart as possible,
    //      neither heading down at the runner / thumbs), slowly - it is settled well before the corner.
    // When the runner is on a branch (the fork commits) everything eases out over forkMergeSeconds: the shot merges onto
    // the leg taken while the other branch fades. 0 everywhere else (ForkShotInfo is false without a waiting fork).
    // ------------------------------------------------------------------
    float forkW;                       // 0 = normal shot, 1 = full fork shot
    float mForkLean, mForkLeanVel;     // degrees added to the yaw (mode M only): the fork's own lean + mode K's long-leg lean
    float mForkLeanOwn;                // the fork shot's own (smoothed) lean
    Vector3 mForkShift, mForkShiftVel; // world shift added to the slide
    bool forkHave;                     // a fork is framed this frame
    Vector3 forkC, forkPm, forkPo;     // its corner and the peek points of the main / other branch
    DynamicPathGenerator.Segment forkLastMain;

    /// <summary>Diagnostics: the fork shot's weight and lean.</summary>
    public float ForkShotWeight => forkW;
    public float ForkShotLean => mForkLean;
    /// <summary>Yaw the fork shot adds (0 outside mode M).</summary>
    float ForkLeanNow => ModeMActive ? mForkLean : 0f;

    void ResetForkShot315()
    {
        forkW = 0f; mForkLean = mForkLeanOwn = mForkLeanVel = 0f; mForkShift = mForkShiftVel = Vector3.zero; forkHave = false; forkLastMain = null;
        fcHavePrev = false; fcWindow = 0f;
        fbUse = fbWasWaiting = fbCommitFrame = false; fbW = fbFrom = fbTo = 0.5f; fbU = 1f;
        ResetModeK315();
    }

    // ------------------------------------------------------------------
    // FORK COMMIT GLIDE (3.15 camera review 2026-12-05, issue 3). When the runner takes the OTHER branch the generator swaps
    // it into the route. RunnerSafetyClamp measures the runner against the route lightly rounded around it
    // (RailRunnerSmooth), and that point jumps with the swap; the fork shot often holds the runner at the edge of its safe
    // box, so the clamp then moved the camera ~2 units in one frame (measured: clamp -0.001 -> -0.12 half-widths, a pop of
    // ~7% of the screen width, level 4 Hard). The rail target's own jump is larger but mostly along the view axis (no
    // screen effect) and is blended by RailFocusFollow. While a fork waits, and for a moment after the other branch is
    // taken, a step of the final (clamped) focus that is not the runner's own travel is handed to the teleport glide
    // instead (an additive offset that eases out over teleportGlideSeconds, as at a zone door). Ordinary frames are
    // untouched; inert without forks (3.15 only).
    // ------------------------------------------------------------------
    [Tooltip("3.15 forks: smooth the one-frame camera jump when the runner takes the other branch (uses the teleport glide).")]
    public bool forkCommitGlide = true;
    const float ForkCommitWatchSeconds = 0.5f;
    int fcOtherSeen = -1;
    float fcWindow;
    Vector3 fcPrevFocus, fcPrevRunner;
    bool fcHavePrev;

    /// <summary>Diagnostics: fork commit jumps handed to the glide since play began.</summary>
    public int ForkCommitGlides { get; private set; }

    // From TickRailM on the clamped focus, just before TeleportGlideApply (which picks up tgPending this same frame).
    void ForkCommitGlide315(Vector3 focus, float dt)
    {
        var g = pathGen;
        Vector3 run = player.transform.position;
        if (fcOtherSeen != g.ForkOtherTaken) { if (fcOtherSeen >= 0) fcWindow = ForkCommitWatchSeconds; fcOtherSeen = g.ForkOtherTaken; }
        if (fbCommitFrame) fcWindow = ForkCommitWatchSeconds;   // the neutral rail let go (either branch): watch the clamp too
        bool watch = forkCommitGlide && smoothTeleportGlide && g.ForksOn && (g.ForkWaiting || fcWindow > 0f);
        fcWindow = Mathf.Max(0f, fcWindow - dt);
        if (watch && fcHavePrev)
        {
            // what the focus moved beyond the runner's own move this frame, on screen (a corner's rounded rail stays well under)
            Vector3 runStep = run - fcPrevRunner;
            Vector3 extra = Vector3.ProjectOnPlane((focus - fcPrevFocus) - runStep, mFwd);
            float limit = 0.35f + 0.9f * runStep.magnitude;
            if (extra.sqrMagnitude > limit * limit) { tgPending = true; ForkCommitGlides++; }
        }
        fcPrevFocus = focus; fcPrevRunner = run; fcHavePrev = true;
    }

    // ------------------------------------------------------------------
    // Lead glide (3.15, modes M / K; from TickRailM right after the rail lead point). The "stutter / sudden moment" the
    // user saw (2026-12-05, Spice Route and later levels, 0-2 a minute): a fork commit to the OTHER branch swaps the route,
    // so the centre line ahead of the runner jumps to the other branch and the rail lead point with it - measured 16.7
    // world units in one frame (lead -0.5 -> +0.5 half-screens), then the focus spring swung across in ~0.3 s. Any jump of
    // the lead (the point ahead minus the runner's rail point) larger than a corner's rounding can make in a frame keeps
    // showing the old lead and eases the difference out over railLeadGlideSeconds315 (zero speed at both ends).
    // ------------------------------------------------------------------
    [Tooltip("3.15: seconds a sudden jump of the rail lead point (a fork commit swapping the route) takes to glide out. 0 = off.")]
    [Range(0f, 2f)] public float railLeadGlideSeconds315 = 0.45f;
    Vector3 rlgPrevLead, rlgOff, rlgOffVel; bool rlgHave; int rlgEpoch;
    /// <summary>Diagnostics: lead jumps glided since the start (3.15).</summary>
    public int RailLeadGlides315 { get; private set; }

    Vector3 RailLeadGlide315(Vector3 railPt, float dt)
    {
        if (railLeadGlideSeconds315 <= 0f || !Scene315.Active) return railPt;
        Vector3 lead = railPt - RailRunnerPoint();
        if (!rlgHave || rlgEpoch != pathGen.CentreEpoch || dt <= 0f)
        {
            rlgHave = true; rlgEpoch = pathGen.CentreEpoch; rlgOff = rlgOffVel = Vector3.zero; rlgPrevLead = lead;   // new path: its own blend
            return railPt;
        }
        float lim = 1.5f + 1.5f * Mathf.Max(4f, rlSpeed) * dt;   // a corner's rounding moves it ~1 unit a frame at 30 u/s
        if (fbCommitFrame) lim = 0.25f;   // the neutral fork rail let go this frame: glide even a small rest of it
        if ((lead - rlgPrevLead).sqrMagnitude > lim * lim)
        {
            rlgOff += rlgPrevLead - lead;   // keep showing what was shown
            rlgOffVel = Vector3.zero;
            RailLeadGlides315++;
            if (logForks315Camera) Debug.Log($"[CAM 3.15] lead jump {(lead - rlgPrevLead).magnitude:0.0} u glided (t {Time.time:0.0})");
        }
        rlgPrevLead = lead;
        rlgOff = Vector3.SmoothDamp(rlgOff, Vector3.zero, ref rlgOffVel, railLeadGlideSeconds315 * 0.4f, float.MaxValue, dt);
        if (rlgOff.sqrMagnitude < 1e-6f) rlgOff = rlgOffVel = Vector3.zero;
        return railPt + rlgOff;
    }
    [Tooltip("3.15: log lead glides to the console.")]
    public bool logForks315Camera = false;

    // ------------------------------------------------------------------
    // NEUTRAL FORK RAIL (3.15, modes M / K; 2026-12-06). User: "if taking a path where camera is not predicting to take,
    // the camera suddenly moves ... regardless what path you take [it] should be smooth and similar to taking a normal leg".
    // Cause: while a fork waits the route's centre line runs down the MAIN branch, so the rail lead (and the safety clamp's
    // reference) rounded the fork corner into the main branch before the runner chose - smooth if the runner went that
    // way, a swing back across (glided, but late and fast) if it took the other. Now the rail past the fork corner is a
    // blend of BOTH branches (DynamicPathGenerator.ForkCentrePointAt315): halfway while the choice is open, so the camera
    // favours neither, and it glides to the branch the runner is lined up for as soon as that is known (the runner on its
    // turn face, PlayerController.ForkIntent315 - i.e. right after the tap), the way the lead rounds an ordinary corner.
    // Whatever is left at the commit (a late tap) goes to the lead glide / commit glide, never a one-frame step.
    // ------------------------------------------------------------------
    [Tooltip("3.15 forks: the camera favours neither branch until the runner lines up for one, then glides to it.")]
    public bool forkNeutralRail315 = true;
    [Tooltip("3.15 forks: seconds the rail takes to glide onto the branch the runner lined up for (about 90% done).")]
    [Range(0.1f, 1.5f)] public float forkIntentGlideSeconds315 = 0.45f;
    float fbW = 0.5f;                   // the other branch's share of the rail past the fork corner
    float fbFrom = 0.5f, fbTo = 0.5f, fbU = 1f;   // the glide under way (smootherstep: no kick at its start or end)
    bool fbUse, fbWasWaiting, fbCommitFrame;
    int fbOtherSeen = -1;

    /// <summary>Diagnostics: the other branch's share of the camera rail past a waiting fork (0.5 = neutral).</summary>
    public float ForkRailBlend315 => fbUse ? fbW : -1f;

    // Rail.cs samples the centre line through this: past a waiting fork's corner both branches, blended (3.15 M / K only).
    Vector3 RailCentre315(float s) => fbUse && ModeMActive ? pathGen.ForkCentrePointAt315(s, fbW) : pathGen.CentrePointAt(s);

    // From ForkShotTick315 (before the rail is sampled this frame).
    void ForkRailBlendTick315(float dt)
    {
        var g = pathGen;
        bool waiting = forkNeutralRail315 && Scene315.Active && g.ForksOn && g.ForkWaiting;
        int otherTaken = g.ForkOtherTaken;
        bool otherNow = fbOtherSeen >= 0 && otherTaken != fbOtherSeen;
        fbOtherSeen = otherTaken;
        // the fork just committed: what the blend had not reached yet is handed to the glides (no step)
        fbCommitFrame = fbWasWaiting && !waiting && fbUse && Mathf.Abs((otherNow ? 1f : 0f) - fbW) > 0.02f;
        fbWasWaiting = waiting;
        if (!waiting) { fbUse = false; fbW = fbFrom = fbTo = 0.5f; fbU = 1f; return; }
        if (!fbUse) { fbUse = true; fbW = fbFrom = fbTo = 0.5f; fbU = 1f; }   // a new fork: neutral from the start
        int intent = player != null ? player.ForkIntent315 : -1;
        float to = intent == 1 ? 1f : intent == 0 ? 0f : 0.5f;
        // Smootherstep from where it is (zero speed AND zero acceleration at both ends): measured 12-06, a SmoothDamp
        // start kicked the camera's sideways speed round in ~0.15 s. Duration by distance (a full 0.5 swing = the setting).
        if (Mathf.Abs(to - fbTo) > 0.001f) { fbFrom = fbW; fbTo = to; fbU = 0f; }
        if (fbU < 1f)
        {
            float dur = Mathf.Max(0.05f, forkIntentGlideSeconds315 * Mathf.Sqrt(Mathf.Clamp01(Mathf.Abs(fbTo - fbFrom) / 0.5f)));
            fbU = Mathf.Min(1f, fbU + dt / dur);
            float u = fbU, e = u * u * u * (u * (u * 6f - 15f) + 10f);
            fbW = Mathf.Lerp(fbFrom, fbTo, e);
        }
    }

    // From TickRailM before the basis is built: the weight, the framed points and the lean.
    void ForkShotTick315(float dt, CameraFeelProfile P, CameraModeMProfile M)
    {
        var g = pathGen;
        ForkRailBlendTick315(dt);   // the neutral fork rail: before the rail is sampled this frame
        forkHave = false;
        float target = 0f;
        if (M.forkShot && g.ForksOn && g.ForkShotInfo(out Vector3 c, out DynamicPathGenerator.Segment m1, out DynamicPathGenerator.Segment o1))
        {
            float v = Mathf.Max(4f, rlSpeed);
            // seconds to the fork corner: its route corner (the main branch's first cube), else hold what was shown
            float t = -1f;
            Vector3 first = m1.cubes[0].transform.position;
            for (int k = 0; k < g.RouteCornerCount; k++)
            {
                int ci = g.RouteCornerIdx[k];
                if ((g.RoutePts[ci] - first).sqrMagnitude < 0.01f) { t = g.RouteArcs[ci] / v; break; }
            }
            if (t >= 0f) target = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(M.forkShowSeconds, M.forkFullSeconds, t));
            else target = forkW > 0.5f && m1 == forkLastMain ? 1f : 0f;   // at / past the corner, not committed yet: hold
            forkLastMain = m1;
            int peek = Mathf.RoundToInt(Mathf.Clamp(v * M.forkPeekSeconds / Mathf.Max(0.1f, g.cubeSize), M.forkPeekCubes.x, M.forkPeekCubes.y));
            forkC = c;
            forkPm = PeekCube(m1, peek);
            forkPo = PeekCube(o1, peek);
            forkHave = true;
        }
        float rate = target > forkW ? 1f / Mathf.Max(0.05f, M.forkInSeconds) : 1f / Mathf.Max(0.05f, M.forkMergeSeconds);
        forkW = Mathf.MoveTowards(forkW, target, dt * rate);

        // lean: the small yaw that opens the branches into a V (none while a planned turn runs: it decides the yaw then)
        float leanTo = 0f;
        if (forkHave && forkW > 0f && !rRotating && M.forkLeanMax > 0.5f)
            leanTo = BestForkLean(mYaw + mLean, forkPm - forkC, forkPo - forkC, M.forkLeanMax) * Mathf.SmoothStep(0f, 1f, forkW);
        mForkLeanOwn = Mathf.SmoothDamp(mForkLeanOwn, leanTo, ref mForkLeanVel, Mathf.Max(0.05f, M.forkSmooth), Mathf.Max(0.5f, M.forkLeanRate), dt);
        mForkLean = mForkLeanOwn + KLeanTick315(dt);   // 3.15 mode K: the long-leg lean rides on the same yaw (0 outside K)
    }

    static Vector3 PeekCube(DynamicPathGenerator.Segment s, int peek)
    {
        int i = Mathf.Clamp(peek, 0, s.cubes.Count - 1);
        while (i > 0 && s.cubes[i] == null) i--;
        return s.cubes[i] != null ? s.cubes[i].transform.position : s.startPosition;
    }

    // The lean (degrees, |lean| <= max) whose view shows the two branch directions best: score = their angle apart on
    // screen (up to 120) - a penalty for a branch heading down the screen (toward the runner and the thumbs) - a little
    // per degree of lean, so it only leans when that helps. 1 degree steps; cheap.
    float BestForkLean(float baseYaw, Vector3 a, Vector3 b, float max)
    {
        float best = 0f, bestScore = float.MinValue;
        int n = Mathf.CeilToInt(max);
        for (int k = -n; k <= n; k++)
        {
            float lean = Mathf.Clamp(k, -max, max);
            Basis(baseYaw + lean, out Vector3 r, out Vector3 u, out Vector3 f);
            Vector2 sa = new Vector2(Vector3.Dot(a, r), Vector3.Dot(a, u)), sb = new Vector2(Vector3.Dot(b, r), Vector3.Dot(b, u));
            if (sa.sqrMagnitude < 1e-4f || sb.sqrMagnitude < 1e-4f) continue;
            sa.Normalize(); sb.Normalize();
            float apart = Mathf.Min(120f, Vector2.Angle(sa, sb));
            float down = Mathf.Max(0f, -sa.y) + Mathf.Max(0f, -sb.y);
            float score = apart - 45f * down - 0.35f * Mathf.Abs(lean);
            if (score > bestScore + 0.01f) { bestScore = score; best = lean; }
        }
        return best;
    }

    // From TickRailM after the slide: the extra slide that brings the runner, the corner and both branches into the
    // comfort window (the runner keeps its safe box), weighted and smoothed. Measured from the slide's own target, so it
    // never feeds back on itself.
    Vector3 ForkShotShift315(Vector3 focus, float dt, CameraFeelProfile P, CameraModeMProfile M)
    {
        Vector3 want = Vector3.zero;
        if (forkHave && forkW > 0.001f)
        {
            float orthoNow = mOrtho * mBoostMul, orthoTo = Mathf.Max(mOrtho, rzTarget) * mBoostMul;
            float hh = orthoTo, hw = orthoTo * ModeAspect();
            float soft = P.softFrameLimit, pad = P.mustSeePadding;
            float xr = (soft - (1f - fR)) * hw, xl = -(soft - (1f + fL)) * hw;
            float yt = Mathf.Min(soft - (1f - fT), fHud) * hh, yb = -(soft - (1f + fB)) * hh;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            Vector3 run = RailRunnerPoint();
            Accum(run - focus, pad, ref minX, ref maxX, ref minY, ref maxY);
            Accum(forkC - focus, pad, ref minX, ref maxX, ref minY, ref maxY);
            Accum(forkPm - focus, pad, ref minX, ref maxX, ref minY, ref maxY);
            Accum(forkPo - focus, pad, ref minX, ref maxX, ref minY, ref maxY);
            float sx = ShiftRange(minX, maxX, xl, xr), sy = ShiftRange(minY, maxY, yb, yt);
            // the runner stays inside its safe box in the current shot (and above the thumb band)
            hh = orthoNow; hw = orthoNow * ModeAspect();
            Vector3 dr = run - focus;
            float rx = Vector3.Dot(dr, mRight), ry = Vector3.Dot(dr, mUp);
            float mg = Mathf.Max(0.05f, M.slideRunnerMargin);
            float sfx = Mathf.Max(0.05f, P.runnerSafeX - mg) * hw;
            float sfLo = Mathf.Max(P.runnerSafeYMin + mg, fThumbY + 0.04f + mg) * hh, sfHi = (Mathf.Min(P.runnerSafeYMax, fHud) - mg) * hh;
            sx = Mathf.Clamp(sx, rx - sfx, rx + sfx);
            if (sfLo < sfHi) sy = Mathf.Clamp(sy, ry - sfHi, ry - sfLo);
            want = (mRight * sx + mUp * sy) * Mathf.SmoothStep(0f, 1f, forkW);
        }
        mForkShift = Vector3.SmoothDamp(mForkShift, want, ref mForkShiftVel, Mathf.Max(0.05f, M.forkSmooth), float.MaxValue, dt);
        return mForkShift + KSlide315(focus, dt, P);   // 3.15 mode K: the reach slide (0 outside K)
    }

    // PreviewZoom: the cap the fork shot allows (extra on top of M's) ...
    float ForkExtraCap315(CameraModeMProfile M) => forkHave || forkW > 0f ? M.forkExtraZoom * Mathf.SmoothStep(0f, 1f, forkW) : 0f;

    // ... and the half-height the fork set needs from `focus` (0 when there is no fork shot).
    float ForkShotFit315(Vector3 focus, float soft, float aspect, CameraFeelProfile P)
    {
        if (!forkHave || forkW <= 0f) return 0f;
        float xr = soft - (1f - fR), xl = soft - (1f + fL);
        float yt = Mathf.Min(soft - (1f - fT), fHud), yb = soft - (1f + fB);
        float pad = P.mustSeePadding, H = 0f;
        Vector3 run = RailRunnerPoint();
        for (int i = 0; i < 4; i++)
        {
            Vector3 d = (i == 0 ? run : i == 1 ? forkC : i == 2 ? forkPm : forkPo) - focus;
            float x = Vector3.Dot(d, mRight), y = Vector3.Dot(d, mUp);
            float h = Mathf.Max((Mathf.Abs(x) + pad) / Mathf.Max(0.01f, aspect * (x >= 0f ? xr : xl)),
                                y >= 0f ? (y + pad) / Mathf.Max(0.01f, yt) : (pad - y) / Mathf.Max(0.01f, yb));
            H = Mathf.Max(H, h);
        }
        return H;
    }

    // PreviewSlide: the other branch's points of route corner `ci` (route index of the corner's first outgoing cube).
    void ForkAccum315(int ci, Vector3 focus, float pad, CameraModeMProfile M,
                      ref float minX, ref float maxX, ref float minY, ref float maxY)
    {
        var g = pathGen;
        if (g == null || ci < 0 || ci >= g.RouteCount) return;
        int n = g.ForkOtherFramePoints(g.RoutePts[ci], M.peekCubes, forkFramePts);
        for (int i = 0; i < n; i++) Accum(forkFramePts[i] - focus, pad, ref minX, ref maxX, ref minY, ref maxY);
    }

    // PreviewZoom: half-height the other branch's points of route corner `ci` need (0 when there is no fork there).
    float ForkFitHalfHeight315(int ci, Vector3 focus, float soft, float aspect, CameraFeelProfile P, CameraModeMProfile M)
    {
        var g = pathGen;
        if (g == null || ci < 0 || ci >= g.RouteCount) return 0f;
        int n = g.ForkOtherFramePoints(g.RoutePts[ci], M.peekCubes, forkFramePts);
        if (n == 0) return 0f;
        float xr = soft - (1f - fR), xl = soft - (1f + fL);
        float yt = Mathf.Min(soft - (1f - fT), fHud), yb = soft - (1f + fB);
        float pad = P.mustSeePadding, H = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector3 d = forkFramePts[i] - focus;
            float x = Vector3.Dot(d, mRight), y = Vector3.Dot(d, mUp);
            float h = Mathf.Max((Mathf.Abs(x) + pad) / Mathf.Max(0.01f, aspect * (x >= 0f ? xr : xl)),
                                y >= 0f ? (y + pad) / Mathf.Max(0.01f, yt) : (pad - y) / Mathf.Max(0.01f, yb));
            H = Mathf.Max(H, h);
        }
        return H;
    }
}
