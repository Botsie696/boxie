using UnityEngine;

/// <summary>
/// Chase camera for the obstacle legs (DynamicPathGeneratorObstacleLeg.cs, 3.9 only; added by the generator).
/// While the runner is on an obstacle leg the camera glides from the live shot to a pose behind the runner that looks up
/// the leg (like the portal exit chase shot) and glides back before the end, so the turn after it is read on the normal
/// shot. Taps and speed are left alone.
///
/// Smooth through rolls: the shot follows the runner's place ALONG the leg (projected onto the leg's centre line), never
/// its position around the beam, so changing faces does not move the camera at all - the same calm the portal exit shot
/// has (there the runner cannot roll).
///
/// Where the runner sits: the rules modes D and E frame by (CameraFeelProfile, read from the rig when it has one) - the
/// HUD reserve at the top, the thumb keep-out zones (two thumbs: bottom band and the outer sides) and the central gaze
/// zone. The runner sits centred left-right, just above the bottom thumb band; the leg runs up the screen from it.
///
/// Size by time: lookAheadSeconds of track at the runner's speed must fit from the runner to under the HUD, and no more,
/// so nothing is smaller than it needs to be; never tighter than the authored size, never much wider than the live shot.
///
/// Through CameraParentRotator.CameraOverride: every frame it reads the pose the rig's mode wrote and blends it with the
/// chase pose by how far along the leg the runner is. Stands aside while the portal cinematic owns the camera.
/// </summary>
public class ObstacleLegCamera : MonoBehaviour
{
    public DynamicPathGenerator pathGen;

    [Header("Angle")]
    [Tooltip("Camera pitch behind the runner. Steeper than the portal chase shot so the leg runs up the portrait screen.")]
    [Range(24f, 60f)] public float chaseTilt = 40f;
    [Tooltip("Degrees the view is turned off the leg's heading: small = the leg runs straight up the screen (centred between the thumbs); some is kept so the side faces still read.")]
    [Range(0f, 45f)] public float chaseYawOffset = 14f;

    [Header("Runner on screen (modes D/E rules)")]
    [Tooltip("Margin kept above the bottom thumb band, as a share of the screen height.")]
    [Range(0f, 0.2f)] public float aboveThumbMargin = 0.05f;
    [Tooltip("Used when the rig has no CameraFeelProfile: thumb band at the bottom (share of screen height), HUD reserve at the top, gaze zone.")]
    [Range(0f, 0.5f)] public float fallbackThumbZoneHeight = 0.24f;
    [Range(0f, 0.3f)] public float fallbackHudTopReserve = 0.12f;
    [Range(0.2f, 1f)] public float fallbackGazeZone = 0.60f;

    [Header("Size by time")]
    [Tooltip("Seconds of track ahead of the runner the shot holds at its speed: a choice reaction (~0.5 s) + a double roll + margin, so the next pillar pairs are always in view.")]
    [Range(1f, 5f)] public float lookAheadSeconds = 2.2f;
    [Tooltip("Never tighter than the Camera's authored size times this (1 = the authored size is the floor).")]
    [Range(0.5f, 1.5f)] public float minSizeOfAuthored = 1f;
    [Tooltip("Never wider than the live shot times this.")]
    [Range(0.8f, 2f)] public float maxSizeOfLive = 1.1f;
    [Tooltip("Seconds the chase anchor eases after the runner (along the leg only; 0 = locked to it).")]
    [Range(0f, 0.5f)] public float anchorSmooth = 0.08f;
    [Tooltip("Print the solved framing when an obstacle leg starts.")]
    public bool logSize = false;

    [Header("Exit framing (3.12 only: obstacleDesigns312)")]
    [Tooltip("From the glide back until the first normal corner is passed, the shot is nudged (and widened a little) so the runner and the next two corners stay on screen - the live shot alone leaves the corner after the exit turn off screen.")]
    public bool exitCornerFraming = true;
    [Tooltip("Most the exit framing may widen the live shot (1.25 = 25 % wider).")]
    [Range(1f, 1.6f)] public float exitMaxWiden = 1.25f;
    [Tooltip("Corners kept inside this share of the half-width from the centre.")]
    [Range(0.5f, 0.95f)] public float exitSideLimit = 0.82f;
    [Tooltip("Seconds the exit correction eases toward its target.")]
    [Range(0.05f, 1f)] public float exitSmooth = 0.28f;
    [Tooltip("Seconds it fades out once the runner is on the second leg after the obstacle leg.")]
    [Range(0.1f, 2f)] public float exitRelease = 0.8f;

    [Header("3.15 entry pre-glide (modes M / K)")]
    [Tooltip("3.15: the glide into an obstacle leg's chase shot starts BEFORE the corner onto it (the user 2026-12-05: merge earlier, it was hard to judge what is coming), so the shot has settled before the first station. Chained legs keep their own pre-turn.")]
    public bool entryPreGlide315 = true;
    [Tooltip("Share of the glide done by the corner (0.45: the shot is ~40% of the way into the chase as the runner turns).")]
    [Range(0f, 0.6f)] public float entryPreShare315 = 0.45f;
    [Tooltip("The rest of the glide, on the leg, takes this share of the old glide-in distance: the chase shot settles sooner.")]
    [Range(0.3f, 1f)] public float entryOnLegScale315 = 0.6f;
    [Tooltip("The glide never starts more than this many seconds before the corner.")]
    [Range(0.2f, 1.5f)] public float entryMaxSeconds315 = 0.7f;

    CameraParentRotator rig;
    CubeRailRunner runner;
    LookTransitionDirector director;
    DynamicPathGenerator.Segment seg;
    float chaseYaw, chaseOrtho, runnerX, runnerY, anchorAlong, anchorVel;

    // exit framing state
    DynamicPathGenerator.Segment exitObs;      // the obstacle leg being left (null = off)
    float exitFade, exitK = 1f, exitKVel;
    Vector2 exitShift, exitShiftVel;
    bool exitFresh;
    Vector3 exitWorldShift;                   // applied to the live pose this frame (WritePose adds it to the live focus)
    readonly System.Collections.Generic.List<Vector3> exitPts = new System.Collections.Generic.List<Vector3>(4);

    /// <summary>Diagnostics: the last chase pick (leg, heading, live yaw, chase yaw, the swing between them, size).</summary>
    public string LastPick { get; private set; } = "";
    /// <summary>Heading of the obstacle leg the chase shot was last picked for (degrees); the chase sits ChaseOffset either side of it.</summary>
    public float ChaseHeading => chaseHeading;
    public float ChaseOffset => chaseYawOffset;
    /// <summary>Diagnostics: the last glide back (chase yaw, live yaw, the swing between them).</summary>
    public string LastGlideOut { get; private set; } = "";
    DynamicPathGenerator.Segment outLoggedSeg;

    /// <summary>0 = the live shot, 1 = fully behind the runner.</summary>
    public float Weight { get; private set; }

    void Start()
    {
        if (pathGen == null) pathGen = GetComponent<DynamicPathGenerator>();
        rig = FindFirstObjectByType<CameraParentRotator>();
        runner = FindFirstObjectByType<CubeRailRunner>();
        director = FindFirstObjectByType<LookTransitionDirector>();
        if (rig != null) rig.CameraOverride += OnCameraOverride;
    }

    void OnDestroy()
    {
        if (rig != null) rig.CameraOverride -= OnCameraOverride;
    }

    /// <summary>Revive (CameraParentRotator.PrepareForRevive): the rig is frozen through the death, so this never saw the
    /// game over - drop the chase / entry / exit state of the leg the runner died on; it starts again from the leg start.</summary>
    public void ResetForRevive()
    {
        seg = null; exitObs = null; preFor = null; preShownU = 0f; entryFor = null; entryOn = false;
        chainT = -1f; chainLeg = false; lastObs = null; lastObsW = 0f;
        Weight = 0f; exitWorldShift = Vector3.zero;
    }

    void OnCameraOverride(CameraParentRotator r)
    {
        Weight = 0f;
        exitWorldShift = Vector3.zero;
        if (pathGen == null || runner == null || r.boomCamera == null) return;
        if (director != null && director.CameraCinematicActive) { exitObs = null; entryFor = null; entryOn = false; return; }
        if (runner.IsGameOver || runner.IsRebuilding) { seg = null; exitObs = null; preFor = null; preShownU = 0f; entryFor = null; entryOn = false; return; }

        DynamicPathGenerator.Segment s = pathGen.PlayerSegment;
        // a vertical (climbing / diving, 3.15) obstacle leg has no heading to chase along: the normal shot follows it
        bool onObstacle = pathGen.PlayerOnChaseObstacleLeg;
        CameraModeMProfile M = r.ModeMActive ? r.ModeMProfile : null;   // mode M (3.14): calmer glides, see below
        float w = 0f, wEntry = 0f;
        bool preNow = false;
        if (onObstacle)
        {
            float along = Vector3.Dot(runner.transform.position - s.startPosition, s.direction);
            float liveYawNow = r.transform.eulerAngles.y;   // the rig's live pose (the chase is written over it below)
            if (s != seg)
            {
                // mode M, a chained obstacle leg straight after one the chase still covered: turn the chase shot over
                // to the new leg in one move (no glide back out and in again around the turn)
                bool entry = entryFor == s && M != null;   // 3.15: the glide in already started before the corner (EntryTick)
                bool chain = !entry && M != null && M.chainChase && lastObs != null && lastObs != s && lastObsW > 0.9f
                             && Time.time - lastObsTime < 0.5f && pathGen.SegmentAfter(lastObs) == s;
                // 3.15 pre-turn: the turn over already ran (most or all of it) before the corner - carry on from what was shown
                bool pre = chain && preFor == s && preShownU > 0f;
                if (chain)
                {
                    if (pre) { chainFromYaw = preShownYaw; chainFromOrtho = preShownOrtho; chainFromX = preShownX; chainFromY = preShownY; }
                    else { chainFromYaw = chaseYaw; chainFromOrtho = chaseOrtho; chainFromX = runnerX; chainFromY = runnerY; }
                    chainFromAnchor = lastObs.startPosition + lastObs.direction * anchorAlong;
                }
                seg = s; anchorAlong = along; anchorVel = 0f;
                if (entry) { }   // keep the pick made before the corner (the shot is already part way to it)
                else if (pre) PickChase(r, s, preShownYaw); else PickChase(r, s);
                entryOn = entry; entryFor = null;
                chainT = chain ? 0f : -1f; chainLeg = chain;
                chainDur = M != null ? M.chainTurnSeconds : 1f;
                if (pre) chainDur = Mathf.Max(M.chainPreTurnArriveSeconds, chainDur * (1f - preShownU));   // only what is left
                if (chain) chainFromAnchor -= s.startPosition + s.direction * along;   // now: old anchor minus new, eased out
                preFor = null; preShownU = 0f;
            }
            anchorAlong = anchorSmooth > 0f ? Mathf.SmoothDamp(anchorAlong, along, ref anchorVel, anchorSmooth) : along;

            float d = along / Mathf.Max(0.01f, pathGen.cubeSize);
            float glideIn = Mathf.Max(0.5f, s.obstacleGlideInCubes);
            float outCubes = Mathf.Max(0.5f, s.obstacleGlideOutCubes);
            if (M != null && M.chaseMaxYawRate > 1f)
            {
                // a big swing gets a longer glide in (S-curve peak = 1.875 x the mean rate), at most chaseGlideInMaxScale x the generator's
                float cpsIn = Mathf.Max(1f, runner.CurrentMoveSpeed) / Mathf.Max(0.01f, pathGen.cubeSize);
                glideIn = Mathf.Max(glideIn, Mathf.Min(Mathf.Max(1f, M.chaseGlideInMaxScale) * glideIn, Mathf.Abs(pickSwing) * 1.875f / M.chaseMaxYawRate * cpsIn));
            }
            float wIn = M != null && M.smoothGlideIn ? Smoother(d / glideIn) : EaseOut(d / glideIn);
            if (entryOn) wIn = Smoother((entryD0 - entryDLast + Mathf.Max(0f, along + pathGen.cubeSize)) / (entryD0 + entryG));   // 3.15: the same S-curve, carried on from before the corner
            if (M != null)
            {
                // a longer glide back (glideOutSeconds), never into the last reserveBeforeCorner seconds before the exit corner
                float cps = Mathf.Max(1f, runner.CurrentMoveSpeed) / Mathf.Max(0.01f, pathGen.cubeSize);
                float room = (s.cubes.Count - 1 - M.reserveBeforeCorner * cps) - s.obstacleGlideOutFrom;
                outCubes = Mathf.Max(outCubes, Mathf.Min(M.glideOutSeconds * cps, room));
                if (chainLeg) wIn = 1f;   // chained: already in the chase shot
                DynamicPathGenerator.Segment after = pathGen.SegmentAfter(s);
                if (M.chainChase && after != null && after.portalRole == 3 && after.obstacleChain312) outCubes = float.MaxValue;   // no glide back before a chained leg
            }
            float wOut = outCubes >= float.MaxValue ? 1f : 1f - Smoother((d - s.obstacleGlideOutFrom) / outCubes);
            w = Mathf.Min(wIn, wOut);
            if (M != null && chainT < 0f) FollowLive(liveYawNow, M, Time.deltaTime);
            // the glide back has started: arm the exit framing for this leg (it shapes the live shot the chase fades into)
            if (exitObs != s && exitCornerFraming && (M == null || M.exitFraming) && pathGen.obstacleDesigns312 && d >= s.obstacleGlideOutFrom - 0.5f && outCubes < float.MaxValue)
            { exitObs = s; exitFade = 1f; exitFresh = true; }
            if (outLoggedSeg != s && d >= s.obstacleGlideOutFrom) { outLoggedSeg = s; LastGlideOut = $"leg {s.serial} chase {chaseYaw:0} live {r.transform.eulerAngles.y:0} swing {Mathf.DeltaAngle(chaseYaw, r.transform.eulerAngles.y):0} outCubes {(outCubes >= float.MaxValue ? -1f : outCubes):0.0} of {s.cubes.Count}"; }
            lastObs = s; lastObsW = w; lastObsTime = Time.time;
            preNow = M != null && chainT < 0f && PreTurnTick(r, s, M, along, d);
        }
        else
        {
            seg = null; chainT = -1f; chainLeg = false; preFor = null; preShownU = 0f; entryOn = false;
            wEntry = EntryTick(r, M);
        }

        if (exitObs != null) ExitFraming(r, s, M);
        if (wEntry > 0.0001f && entryFor != null)
        {
            // 3.15: still on the leg before - the shot glides toward the obstacle leg's chase shot, the corner kept in frame
            Weight = wEntry;
            WritePose(r, entryFor, wEntry);
            return;
        }
        if (w <= 0.0001f) return;
        Weight = w;
        if (preNow)
        {
            // 3.15: the chase shot is already turning over to the chained leg ahead (PreTurnTick picked what to show)
            float yawN = chaseYaw, orthoN = chaseOrtho, xN = runnerX, yN = runnerY;
            chaseYaw = preShownYaw; chaseOrtho = preShownOrtho; runnerX = preShownX; runnerY = preShownY;
            WritePose(r, s, w);
            chaseYaw = yawN; chaseOrtho = orthoN; runnerX = xN; runnerY = yN;
            return;
        }
        if (chainT >= 0f && M != null)
        {
            // chained leg (mode M): ease the chase framing from the leg before over to this one
            chainT += Time.deltaTime;
            float u = Smoother(chainT / Mathf.Max(0.1f, chainDur));
            float yawN = chaseYaw, orthoN = chaseOrtho, xN = runnerX, yN = runnerY;
            chaseYaw = chainFromYaw + Mathf.DeltaAngle(chainFromYaw, yawN) * u;
            chaseOrtho = Mathf.Lerp(chainFromOrtho, orthoN, u);
            runnerX = Mathf.Lerp(chainFromX, xN, u);
            runnerY = Mathf.Lerp(chainFromY, yN, u);
            chainAnchorShift = chainFromAnchor * (1f - u);   // the anchor jump at the turn, eased out
            WritePose(r, s, w);
            chaseYaw = yawN; chaseOrtho = orthoN; runnerX = xN; runnerY = yN;
            chainAnchorShift = Vector3.zero;
            if (u >= 1f) chainT = -1f;
            return;
        }
        WritePose(r, s, w);
    }

    // mode M drift: the chase shot sits chaseOff degrees off the leg's heading (picked: chaseOff0, with runnerX0), and
    // eases to the side of the leg the live shot is on, so the glide back never has to cross over the leg as well
    float chaseHeading, chaseOff, chaseOff0, chaseOffVel, runnerX0, pickSwing;

    void FollowLive(float liveYaw, CameraModeMProfile M, float dt)
    {
        if (!M.chaseFollowLive || Mathf.Abs(chaseOff0) < 1f) return;
        float o = Mathf.Abs(chaseOff0);
        float dPlus = Mathf.Abs(Mathf.DeltaAngle(liveYaw, chaseHeading + o)), dMinus = Mathf.Abs(Mathf.DeltaAngle(liveYaw, chaseHeading - o));
        float target = chaseOff >= 0f ? (dMinus + 10f < dPlus ? -o : o) : (dPlus + 10f < dMinus ? o : -o);   // 10 degree hysteresis
        chaseOff = Mathf.SmoothDamp(chaseOff, target, ref chaseOffVel, Mathf.Max(0.05f, M.chaseFollowSmooth), Mathf.Max(0.1f, M.chaseFollowMaxDegPerSec), Mathf.Max(1e-4f, dt));
        chaseYaw = chaseHeading + chaseOff;
        // the run ahead leans with the offset: the runner's sideways place scales with sin(offset) (same sign as the pick's on its side)
        runnerX = runnerX0 * Mathf.Sin(chaseOff * Mathf.Deg2Rad) / Mathf.Sin(chaseOff0 * Mathf.Deg2Rad);
    }

    // 3.15 pre-turn (mode M, chained legs): from chainPreTurnSeconds before the corner (and only once the last station is
    // behind) the chase shot turns over to the next leg's chase shot on an S-curve that ends AT the corner, so the player
    // sees the next leg lined up before taking the turn, instead of the turn starting once the runner is on it. The runner
    // keeps its place at the bottom; sideways it shares the frame with the corner (each half the gap off centre), so
    // the runner, the corner and the start of the next leg are all in view through the turn.
    DynamicPathGenerator.Segment preFor;       // the chained leg the pre-turn is turning to (null = none)
    float preL, preYaw, preOrtho, preX, preY;   // its arming distance to the corner, and the next leg's chase pick
    float preShownU, preShownYaw, preShownOrtho, preShownX, preShownY;   // what was shown last frame
    int scene315 = -1;
    bool Is315 { get { if (scene315 < 0) scene315 = gameObject.scene.name == GameLaunchRequest.BranchTestScene ? 1 : 0; return scene315 == 1; } }

    bool PreTurnTick(CameraParentRotator r, DynamicPathGenerator.Segment s, CameraModeMProfile M, float along, float d)
    {
        DynamicPathGenerator.Segment next = M.chainChase && M.chainPreTurn && Is315 ? pathGen.SegmentAfter(s) : null;
        if (next == null || !next.obstacleChain312 || !DynamicPathGenerator.IsChaseObstacleLeg(next)) { preFor = null; preShownU = 0f; return false; }
        float v = Mathf.Max(1f, runner.CurrentMoveSpeed);
        Vector3 pivot = next.startPosition - next.direction * pathGen.cubeSize;   // the corner cube the runner turns on
        float D = Vector3.Dot(pivot - s.startPosition, s.direction) - along;      // world units to it
        if (preFor != next)
        {
            // arm once the corner is near enough and the last station is behind (the chain's tail is long enough in 3.15)
            if (D > M.chainPreTurnSeconds * v || d < s.obstacleGlideOutFrom) return false;
            preFor = next;
            // too little room left (a chain without the 3.15 clear tail): no pre-turn, the turn runs on the next leg as before
            if (D < M.chainPreTurnMinSeconds * v) { preL = -1f; preShownU = 0f; return false; }
            preL = Mathf.Max(0.5f * pathGen.cubeSize, D);
            // the next leg's chase shot, picked on the side nearer this one (the shorter swing); this leg's pick kept
            float cy = chaseYaw, co = chaseOrtho, rx = runnerX, ry = runnerY, ch = chaseHeading, cOff = chaseOff, cOff0 = chaseOff0,
                  cOffV = chaseOffVel, rx0 = runnerX0, ps = pickSwing;
            string lp = LastPick;
            PickChase(r, next, chaseYaw);
            preYaw = chaseYaw; preOrtho = chaseOrtho; preX = runnerX; preY = runnerY;
            chaseYaw = cy; chaseOrtho = co; runnerX = rx; runnerY = ry; chaseHeading = ch; chaseOff = cOff; chaseOff0 = cOff0;
            chaseOffVel = cOffV; runnerX0 = rx0; pickSwing = ps; LastPick = lp + $" | pre-turn to leg {next.serial}: {cy:0} -> {preYaw:0} from {D / v:0.00}s before the corner";
        }
        if (preL < 0f) return false;
        float u = Smoother(1f - Mathf.Max(0f, D) / preL);
        preShownU = u;
        preShownYaw = chaseYaw + Mathf.DeltaAngle(chaseYaw, preYaw) * u;
        preShownOrtho = Mathf.Lerp(chaseOrtho, preOrtho, u);
        preShownY = Mathf.Lerp(runnerY, preY, u);
        float x = Mathf.Lerp(runnerX, preX, u);
        // the corner sits beside the runner while the view turns: split the gap about the centre
        Camera cam = r.boomCamera;
        Vector3 right = Quaternion.Euler(0f, preShownYaw, 0f) * Vector3.right;
        Vector3 anchorPt = s.startPosition + s.direction * anchorAlong;
        float xc = Vector3.Dot(pivot - anchorPt, right) / Mathf.Max(0.01f, preShownOrtho * cam.aspect);
        CameraFeelProfile P = r.FeelProfile;
        float gaze = P != null ? P.gazeZone : fallbackGazeZone;
        preShownX = Mathf.Clamp(x - 0.5f * xc * Smoother(2f * u), -gaze, gaze);
        return true;
    }

    // 3.15 entry pre-glide (modes M / K): on the leg before a first (not chained) chase obstacle leg, the glide into its
    // chase shot starts entryD0 before the corner and carries on over entryG on the leg, one S-curve: the share of it done
    // by the corner is entryPreShare315, and the on-leg part is entryOnLegScale315 of the old glide in, so the shot has
    // settled well before the first station. The anchor is the corner cube until the runner turns onto the leg (the
    // runner's place projected on the leg's line does not move while it runs toward the corner).
    DynamicPathGenerator.Segment entryFor;     // the obstacle leg the glide in started for (null = none)
    float entryD0, entryG;                     // world units before the corner it started / on the leg it takes
    float entryDLast;                          // the runner's last distance to the corner cube before it turned (it turns a little early)
    bool entryOn;                              // the leg the runner is on had its glide in started before the corner

    float EntryTick(CameraParentRotator r, CameraModeMProfile M)
    {
        DynamicPathGenerator.Segment cur = pathGen.PlayerSegment;
        DynamicPathGenerator.Segment next = entryPreGlide315 && M != null && Is315 && cur != null && cur.cubes.Count > 0 && Mathf.Abs(cur.direction.y) < 0.5f
            ? pathGen.SegmentAfter(cur) : null;
        if (next == null || next.obstacleChain312 || !DynamicPathGenerator.IsChaseObstacleLeg(next)) { entryFor = null; return 0f; }
        float v = Mathf.Max(1f, runner.CurrentMoveSpeed), cs = pathGen.cubeSize;
        Vector3 pivot = next.startPosition - next.direction * cs;   // the corner cube the runner turns on
        float D = Vector3.Dot(pivot - runner.transform.position, cur.direction);
        if (entryFor != next)
        {
            float G = EntryGlideCubes(next, M, v, r.transform.eulerAngles.y) * cs * entryOnLegScale315;
            float share = Mathf.Clamp(entryPreShare315, 0f, 0.9f);
            float d0 = Mathf.Min(G * share / Mathf.Max(0.05f, 1f - share), entryMaxSeconds315 * v);
            if (d0 < 0.5f * cs || D > d0 || D < 0f) return 0f;
            entryFor = next; entryD0 = Mathf.Max(0.01f, D); entryG = Mathf.Max(0.5f * cs, G); entryOn = false; entryDLast = entryD0;
            PickChase(r, next);
            LastPick += $" | entry glide from {D / v:0.00}s before the corner";
        }
        anchorAlong = Vector3.Dot(runner.transform.position - next.startPosition, next.direction);
        // progress = route travelled since it started: up to the corner cube, then past it along the leg (the runner is
        // counted on the leg only from its first cube - one cube after the turn - and the on-leg formula measures the same)
        float past = Mathf.Max(0f, Vector3.Dot(runner.transform.position - pivot, next.direction));
        entryDLast = Mathf.Clamp(D, 0f, entryDLast);   // never back up; what is left when it turns stays left (the on-leg part carries it)
        return Smoother((entryD0 - entryDLast + past) / (entryD0 + entryG));
    }

    // The glide in a leg would get on landing (cubes), as OnCameraOverride works it out: the generator's, longer for a big swing.
    float EntryGlideCubes(DynamicPathGenerator.Segment s, CameraModeMProfile M, float v, float liveYaw)
    {
        float glideIn = Mathf.Max(0.5f, s.obstacleGlideInCubes);
        if (M.chaseMaxYawRate > 1f)
        {
            Vector3 dir = s.direction; dir.y = 0f;
            float heading = dir.sqrMagnitude > 1e-4f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : liveYaw;
            float swing = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(liveYaw, heading + chaseYawOffset)), Mathf.Abs(Mathf.DeltaAngle(liveYaw, heading - chaseYawOffset)));
            float cps = v / Mathf.Max(0.01f, pathGen.cubeSize);
            glideIn = Mathf.Max(glideIn, Mathf.Min(Mathf.Max(1f, M.chaseGlideInMaxScale) * glideIn, swing * 1.875f / M.chaseMaxYawRate * cps));
        }
        return glideIn;
    }

    // mode M chained legs: the chase shot of the leg before, eased over to the new one (chainT < 0 = off)
    float chainDur = 1f;
    float chainT = -1f, chainFromYaw, chainFromOrtho, chainFromX, chainFromY;
    bool chainLeg;
    Vector3 chainFromAnchor, chainAnchorShift;
    DynamicPathGenerator.Segment lastObs;
    float lastObsW, lastObsTime = -10f;

    // Exit framing (3.12): after an obstacle leg the live shot is still set up for that long straight leg, so the corner
    // after the exit turn starts off screen. From the glide back until the runner is on the second leg after it, this
    // nudges the live pose (and widens it up to exitMaxWiden) so the runner and the next two corners sit inside the
    // frame (sides: exitSideLimit; top: under the HUD; bottom: half the thumb band), then fades out over exitRelease.
    void ExitFraming(CameraParentRotator r, DynamicPathGenerator.Segment s, CameraModeMProfile M)
    {
        float exitSmooth = M != null ? M.exitSmooth : this.exitSmooth;          // mode M: milder (its own preview holds the corners)
        float exitMaxWiden = M != null ? M.exitMaxWiden : this.exitMaxWiden;
        DynamicPathGenerator.Segment n1 = pathGen.SegmentAfter(exitObs), n2 = n1 != null ? pathGen.SegmentAfter(n1) : null;
        bool releasing = s != exitObs && s != n1;   // on the second leg after (or anything later): fade out
        if (s == null || (releasing && s != n2)) { exitObs = null; return; }
        float dt = Time.deltaTime;
        if (releasing) exitFade -= dt / Mathf.Max(0.05f, exitRelease);
        if (exitFade <= 0f) { exitObs = null; return; }

        Camera cam = r.boomCamera;
        float ortho = cam.orthographicSize, aspect = cam.aspect;
        float hw = ortho * aspect, hh = ortho;

        // the runner and the corners ahead of it: the end of its leg and the end of the leg after
        exitPts.Clear();
        exitPts.Add(runner.transform.position);
        exitPts.Add(s.endPosition);
        DynamicPathGenerator.Segment sn = pathGen.SegmentAfter(s);
        if (sn != null) exitPts.Add(sn.endPosition);

        CameraFeelProfile P = r.FeelProfile;
        float thumbH = P != null ? P.thumbZoneHeight : fallbackThumbZoneHeight;
        float hud = P != null ? P.hudTopReserve : fallbackHudTopReserve;
        float yHi = 1f - 2f * hud, yLo = -1f + thumbH, xLim = exitSideLimit;
        float pad = 1.5f * pathGen.cubeSize;

        // fit: widen by k (about the centre) and shift by (sx, sy) half-units; drop the farthest corner if it cannot fit
        float k = 1f, sx = 0f, sy = 0f;
        for (int count = exitPts.Count; count >= 2; count--)
        {
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                Vector3 v = cam.WorldToViewportPoint(exitPts[i]);
                float x = v.x * 2f - 1f, y = v.y * 2f - 1f;
                minX = Mathf.Min(minX, x - pad / hw); maxX = Mathf.Max(maxX, x + pad / hw);
                minY = Mathf.Min(minY, y - pad / hh); maxY = Mathf.Max(maxY, y + pad / hh);
            }
            float need = Mathf.Max(1f, Mathf.Max((maxX - minX) / (2f * xLim), (maxY - minY) / (yHi - yLo)));
            if (need > exitMaxWiden && count > 2) continue;
            k = Mathf.Min(need, exitMaxWiden);
            sx = ShiftInto(minX, maxX, -xLim * k, xLim * k);
            sy = ShiftInto(minY, maxY, yLo * k, yHi * k);
            break;
        }

        if (exitFresh) { exitK = k; exitShift = new Vector2(sx, sy); exitKVel = 0f; exitShiftVel = Vector2.zero; exitFresh = false; }
        else
        {
            exitK = Mathf.SmoothDamp(exitK, k, ref exitKVel, exitSmooth, Mathf.Infinity, dt);
            exitShift = Vector2.SmoothDamp(exitShift, new Vector2(sx, sy), ref exitShiftVel, exitSmooth, Mathf.Infinity, dt);
        }

        float f = Smoother(exitFade);
        Transform ct = cam.transform;
        exitWorldShift = (ct.right * (exitShift.x * hw) + ct.up * (exitShift.y * hh)) * f;
        r.transform.position += exitWorldShift;
        cam.orthographicSize = ortho * Mathf.Lerp(1f, exitK, f);
    }

    // The smallest shift that moves [lo, hi] inside [a, b] (centred when it is wider).
    static float ShiftInto(float lo, float hi, float a, float b)
    {
        if (hi - lo > b - a) return (lo + hi) * 0.5f - (a + b) * 0.5f;
        if (lo < a) return lo - a;
        if (hi > b) return hi - b;
        return 0f;
    }

    // sideFrom: the yaw the side of the leg is picked by (the nearer of heading +- chaseYawOffset); NaN = the live shot's
    void PickChase(CameraParentRotator r, DynamicPathGenerator.Segment s, float sideFrom = float.NaN)
    {
        float liveYaw = r.transform.eulerAngles.y;
        Vector3 dir = s.direction; dir.y = 0f;
        float heading = dir.sqrMagnitude > 1e-4f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : liveYaw;
        float y1 = heading + chaseYawOffset, y2 = heading - chaseYawOffset;
        float refYaw = float.IsNaN(sideFrom) ? liveYaw : sideFrom;
        bool plus = Mathf.Abs(Mathf.DeltaAngle(refYaw, y1)) <= Mathf.Abs(Mathf.DeltaAngle(refYaw, y2));
        chaseYaw = plus ? y1 : y2;

        // The D/E framing rules (half-height units: -1 bottom .. +1 top; half-width units for x).
        CameraFeelProfile P = r.FeelProfile;
        float thumbH = P != null ? P.thumbZoneHeight : fallbackThumbZoneHeight;
        float hud = P != null ? P.hudTopReserve : fallbackHudTopReserve;
        float gaze = P != null ? P.gazeZone : fallbackGazeZone;
        float thumbTop = -1f + 2f * (thumbH + aboveThumbMargin);   // just above the bottom thumb band
        runnerY = Mathf.Max(thumbTop, -gaze);                       // ... and never below the gaze zone
        float top = 1f - 2f * hud;                                   // under the HUD

        // The leg leans sideways by the yaw offset: start the runner a little to the other side of centre so the run
        // ahead is balanced about the middle, within the gaze zone (both thumbs keep the sides).
        Camera cam = r.boomCamera;
        float v = Mathf.Max(1f, runner.CurrentMoveSpeed);
        float dist = v * lookAheadSeconds;
        float climb = Mathf.Cos(chaseYawOffset * Mathf.Deg2Rad) * Mathf.Sin(chaseTilt * Mathf.Deg2Rad);
        float side = Mathf.Sin(chaseYawOffset * Mathf.Deg2Rad);
        float byHeight = dist * climb / Mathf.Max(0.1f, top - runnerY);
        float bySide = dist * side / Mathf.Max(0.1f, cam.aspect * gaze * 2f);
        float live = cam.orthographicSize;
        float lo = r.AuthoredOrthoSize * minSizeOfAuthored;
        if (r.ModeMActive) lo = Mathf.Max(lo, live * r.ModeMProfile.chaseMinOfLive);   // mode M: no big zoom-in into the chase shot
        float hi = Mathf.Max(lo, live * maxSizeOfLive);
        chaseOrtho = Mathf.Clamp(Mathf.Max(byHeight, bySide), lo, hi);

        // Sideways shift of the run ahead on screen (half-widths), split about the centre, clamped to the gaze zone.
        float spanX = dist * side / Mathf.Max(0.01f, chaseOrtho * cam.aspect);
        float sign = SideSign(r, s, plus);
        runnerX = Mathf.Clamp(-0.5f * spanX * sign, -gaze, gaze);
        // mode M drift (FollowLive): the pick's side, its framing and its swing
        chaseHeading = heading; chaseOff = plus ? chaseYawOffset : -chaseYawOffset; chaseOff0 = chaseOff; chaseOffVel = 0f;
        runnerX0 = runnerX; pickSwing = Mathf.DeltaAngle(liveYaw, chaseYaw);
        LastPick = $"leg {s.serial} heading {heading:0} live {liveYaw:0} chase {chaseYaw:0} swing {Mathf.DeltaAngle(liveYaw, chaseYaw):0} size {live:0.0}->{chaseOrtho:0.0}";

        if (logSize)
            Debug.Log($"[ObstacleLegCamera] {v:0.0} u/s, {dist:0} units ahead -> size {chaseOrtho:0.0} (height {byHeight:0.0}, side {bySide:0.0}, live {live:0.0}, authored {r.AuthoredOrthoSize:0.0}); runner at x {runnerX:0.00} y {runnerY:0.00}");
    }

    // +1 when the leg ahead drifts to the screen's right in the chase view, -1 to the left.
    float SideSign(CameraParentRotator r, DynamicPathGenerator.Segment s, bool plus)
    {
        Vector3 right = Quaternion.Euler(0f, chaseYaw, 0f) * Vector3.right;
        return Vector3.Dot(s.direction, right) >= 0f ? 1f : -1f;
    }

    // The live pose blended with the chase pose by w (the runner's screen place blends, so it never leaves the frame).
    void WritePose(CameraParentRotator r, DynamicPathGenerator.Segment s, float w)
    {
        Transform rt = r.transform;
        Camera cam = r.boomCamera;
        Transform ct = cam.transform;
        float liveYaw = rt.eulerAngles.y;
        float liveTilt = ct.localEulerAngles.x;
        if (liveTilt > 180f) liveTilt -= 360f;
        float liveOrtho = cam.orthographicSize;
        Vector3 liveFocus = r.ViewFocus + exitWorldShift;
        float boom = Vector3.Distance(liveFocus, rt.position);
        if (boom < 1f) boom = r.boomDistance;

        float yaw = liveYaw + Mathf.DeltaAngle(liveYaw, chaseYaw) * w;
        float tilt = Mathf.Lerp(liveTilt, chaseTilt, w);
        float ortho = Mathf.Lerp(liveOrtho, chaseOrtho, w);
        Quaternion q = Quaternion.Euler(tilt, yaw, 0f);
        Vector3 fwd = q * Vector3.forward, right = q * Vector3.right, up = q * Vector3.up;

        // The anchor: the runner's place along the leg's centre line - rolling round the beam never moves it.
        Vector3 anchor = s.startPosition + s.direction * anchorAlong + chainAnchorShift;
        Quaternion qLive = Quaternion.Euler(liveTilt, liveYaw, 0f);
        Vector3 dl = anchor - liveFocus;
        float liveX = Vector3.Dot(dl, qLive * Vector3.right) / Mathf.Max(0.01f, liveOrtho * cam.aspect);
        float liveY = Vector3.Dot(dl, qLive * Vector3.up) / Mathf.Max(0.01f, liveOrtho);
        float liveDepth = Vector3.Dot(-dl, qLive * Vector3.forward);
        float sx = Mathf.Lerp(liveX, runnerX, w);
        float sy = Mathf.Lerp(liveY, runnerY, w);
        float depth = Mathf.Lerp(liveDepth, 0f, w);
        Vector3 focus = anchor - right * (sx * ortho * cam.aspect) - up * (sy * ortho) + fwd * depth;

        rt.SetPositionAndRotation(focus - fwd * boom, Quaternion.Euler(0f, yaw, 0f));
        ct.localRotation = Quaternion.Euler(tilt, 0f, 0f);
        ct.localPosition = Vector3.Lerp(ct.localPosition, Vector3.zero, w);
        cam.orthographicSize = ortho;
    }

    static float Smoother(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6f - 15f) + 10f); }
    static float EaseOut(float x) { x = 1f - Mathf.Clamp01(x); return 1f - x * x; }
}
