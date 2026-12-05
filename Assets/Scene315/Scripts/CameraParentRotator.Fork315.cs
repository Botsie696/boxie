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
    float mForkLean, mForkLeanVel;     // degrees added to the yaw (mode M only)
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
        forkW = 0f; mForkLean = mForkLeanVel = 0f; mForkShift = mForkShiftVel = Vector3.zero; forkHave = false; forkLastMain = null;
    }

    // From TickRailM before the basis is built: the weight, the framed points and the lean.
    void ForkShotTick315(float dt, CameraFeelProfile P, CameraModeMProfile M)
    {
        var g = pathGen;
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
        mForkLean = Mathf.SmoothDamp(mForkLean, leanTo, ref mForkLeanVel, Mathf.Max(0.05f, M.forkSmooth), Mathf.Max(0.5f, M.forkLeanRate), dt);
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
        return mForkShift;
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
