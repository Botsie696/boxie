using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tutorial layout for DynamicPathGenerator (TUTORIAL ADDITION). Everything here is inert unless
/// TutorialManager calls BeginTutorialPath: the opening legs are then laid from the lesson plan below and the
/// coins on them are hand-placed. Once the scripted legs are down the ordinary random generator carries on from
/// the end of the last one, so the hand-off needs no scene change and no rebuild.
///
/// The lesson plan is a list of corners, each needing a given number of taps (0 = already on the turn face,
/// 1 = one roll, 2 = the opposite face). The runner lands every leg on the face that looked back at the corner it
/// came round (-incoming heading), so the taps a corner needs follow from the headings alone:
///   next heading == that face        -> 0 taps
///   next heading == the opposite face -> 2 taps (a flip)
///   anything else                     -> 1 tap, and of the two such headings one is a left tap, one a right tap.
/// Each leg's heading is picked to give its corner the lesson's tap count, with one-tap corners alternating
/// between the left and the right half of the screen (worked out against the tutorial's locked camera yaw).
///
/// The camera never turns during the tutorial: every zone is forced to one yaw (tutorialViewYaw), chosen from the
/// opening heading before the first frame. Released at the hand-off.
/// </summary>
public partial class DynamicPathGenerator
{
    [Header("Tutorial (only used while TutorialManager is running)")]
    [Tooltip("Run the one-time tutorial in this scene, on first play (PlayerPrefs \"TutorialCompleted\"). TutorialTrialMonument2 runs it whether or not this is ticked. Everything it needs is built at run time; a TurnFaceArrows on this object gives the chevron lessons.")]
    public bool tutorialInThisScene = false;
    [Tooltip("Cubes in each scripted lesson leg, in lesson order: L0 + L1 corner, L2, L3 (1), L3 (2), L4, L5, L6 (guided), L6 (real time), L7 obstacle leg.")]
    public int[] lessonLegCubes = { 22, 16, 16, 14, 14, 14, 16, 14, 20 };
    [Tooltip("Coin every Nth cube on the hand-placed coin trails.")]
    [Range(1, 3)] public int tutorialCoinSpacing = 1;
    [Tooltip("Cubes at each end of a scripted leg that carry no coins.")]
    [Range(0, 8)] public int tutorialCoinMargin = 3;

    // Legacy fields of the old three-phase tutorial, kept so scenes that saved them still load. Unused.
    [HideInInspector] public int[] tutorialLegCubes = { 18, 14, 14, 12, 14, 12, 18 };
    [HideInInspector] public int[] tutorialTurns = { 0, 1, -1, 2, 1, -2, -1 };

    /// <summary>Taps each lesson corner needs: L1, L2, L3, L3, L4 one roll; L5 none; L6 twice the opposite face.</summary>
    public static readonly int[] LessonCornerTaps = { 1, 1, 1, 1, 1, 0, 2, 2 };

    // ---- 2026-12-04 tutorial plan (set by Tut313Buddy before the generator's Start; null = the classic plan above) ----
    /// <summary>Headings of scripted legs 1.. in the opening leg's frame: F R L B U D (one letter per leg).</summary>
    [System.NonSerialized] public string tutorialPlanHeadings;
    /// <summary>Taps each scripted corner needs (corner c ends leg c).</summary>
    [System.NonSerialized] public int[] tutorialPlanTaps;
    /// <summary>Camera yaw of each scripted leg's zone, degrees from the opening heading's yaw (one zone per leg). Null = one
    /// yaw for the whole tutorial (tutorialViewYaw).</summary>
    [System.NonSerialized] public float[] tutorialPlanYaws;
    /// <summary>Scripted legs 0..n-1 that get coins only just before their corner; later legs carry a run in the middle.</summary>
    [System.NonSerialized] public int tutorialCornerCoinLegs = -1;

    // ---- 2026-12-06 lesson corner props (3.15; set by Tut313Buddy before the generator's Start; 0 = bare lesson corners) ----
    /// <summary>Height (cubes) of the level's corner plant at a lesson's sideways corner - small, so it reads as "a wall
    /// ahead, turn" without covering the runner. 0 = none.</summary>
    [System.NonSerialized] public float tutorialCornerPlantCubes;
    /// <summary>A lesson corner that climbs or drops gets three obstacle-leg turrets (storybook, stuck out of the corner
    /// cube at 90 degrees, obstacle size), leaving only the way on open. Look only.</summary>
    [System.NonSerialized] public bool tutorialCornerObstacleL;

    // ---- 2026-12-04 starter bridge (3.15; set by Tut313Buddy before the generator's Start; off = inert) ----
    /// <summary>The opening leg is a starter bridge: once it is laid nothing more is laid, and it keeps growing ahead of the
    /// runner (TutorialBridgeTick) until TutorialBridgeRelease - the side-roll lesson is played rolling along it, and the
    /// first corner is only laid once that is learned.</summary>
    [System.NonSerialized] public bool tutorialBridge;
    /// <summary>While it grows, the bridge reaches this many cubes ahead of the runner (new cubes grow in at the far end).</summary>
    [System.NonSerialized] public int tutorialBridgeAheadCubes = 32;
    /// <summary>The longest the bridge gets (a player who does nothing): the runner then stops before its end and waits.</summary>
    [System.NonSerialized] public int tutorialBridgeMaxCubes = 200;
    /// <summary>At the release the bridge reaches at least this many cubes past the runner before its corner.</summary>
    [System.NonSerialized] public int tutorialBridgeTailCubes = 22;
    /// <summary>Set at the release: a track laid again later (a rebuild, a restart) opens with the ordinary first leg.</summary>
    [System.NonSerialized] public bool tutorialBridgeLearned;
    bool tutorialBridgeOpen;
    int tutorialBridgeAdded;

    /// <summary>The bridge is down and still growing: nothing is laid after it (EnsureZonesAhead holds).</summary>
    public bool TutorialBridgeHolding => tutorialBridgeOpen && tutorialActive && tutorialLegsLaid >= 1;
    /// <summary>The opening leg was played as a bridge (it grew past its planned length).</summary>
    public bool TutorialBridgeGrown => tutorialBridgeAdded > 0 && tutorialSegments.Count > 0;

    /// <summary>The corner tap plan in use.</summary>
    public int[] CornerTaps => tutorialPlanTaps ?? LessonCornerTaps;
    bool TutorialPlanActive => tutorialPlanHeadings != null;

    /// <summary>True while the scripted opening is in charge (set by BeginTutorialPath, cleared by EndTutorial).</summary>
    public bool tutorialActive;

    /// <summary>The camera yaw the whole tutorial is shot from (set by TutorialManager before the first frame), or -1.</summary>
    [System.NonSerialized] public float tutorialViewYaw = -1f;
    [System.NonSerialized] public float tutorialViewTilt = 35.264f;

    readonly List<Segment> tutorialSegments = new List<Segment>();
    readonly List<PathZone> tutorialForcedZones = new List<PathZone>();
    int tutorialLegsLaid;
    int tutorialPendingLen;
    int tutorialLastOneTapSide;

    public int TutorialLegCount => lessonLegCubes != null ? lessonLegCubes.Length : 0;
    public PathDepthShading Shading
    {
        get { if (shadingRef == null) shadingRef = GetComponent<PathDepthShading>(); return shadingRef; }
    }

    /// <summary>Lays the scripted opening from the start (also the full rebuild when a rewind is not possible).</summary>
    public void BeginTutorialPath()
    {
        tutorialActive = true;
        GenerateNewPath();
    }

    /// <summary>Hand-off: from here on nothing is scripted and the camera may turn again. 3.15: the score carries on (the
    /// lessons are level 1's first legs); older scenes: the score starts from 0.</summary>
    public void EndTutorial()
    {
        tutorialActive = false;
        foreach (PathZone z in tutorialForcedZones)
            if (z != null && !z.framingLocked && Mathf.Abs(Mathf.DeltaAngle(z.forcedYaw, tutorialViewYaw)) < 0.5f)
                z.forcedYaw = -1f;
        tutorialForcedZones.Clear();
        LayCoinsAheadAfterTutorial();
        // 2026-12-06 (user: "after tutorial gets over on 10th leg its another 21 leg, not 21 leg including tutorial"):
        // the door is laid by leg serial (21 from the path start, lessons included), but the score went back to 0 here,
        // so the score on screen, the level %, the unlock-at-score check, the death screen, the menu's BEST % and the
        // per-leg speed all counted level 1 from the hand-over. In 3.15 the score now simply carries on: level 1 is 21
        // legs with the lessons in them, in both start A/B groups (B's first level uses level 1's numbers), exactly like a
        // restart. The speed follows the same legs (the 3.15 level 1 ease from leg 10 was tuned for these legs).
        if (Scene315.Active)
        {
            if (player != null) player.SetLegSpeed(Score);
            return;
        }
        Score = 0;
        if (player != null) player.SetLegSpeed(0);
    }

    // The track is laid a few legs ahead of the runner, and every leg laid while the lessons ran got no coins
    // (PlaceSingleCoin lays none during the tutorial). At the hand-over those legs get the game's regular coins now,
    // so the first legs of the real game are not bare. The lessons' own legs keep their plan coins.
    void LayCoinsAheadAfterTutorial()
    {
        if (!CoinSystemReady()) return;
        for (int s = Mathf.Max(0, currentPlayerSegmentIdx + 1); s + 1 < allSegments.Count; s++)
        {
            Segment seg = allSegments[s];
            if (seg == null || TutorialLegOf(seg) >= 0) continue;
            ReleaseCoinsOn(seg);
            SpawnCoinsBehindTurn(seg, allSegments[s + 1].direction);
            ClearCoinsNearObstacles(seg);
        }
    }

    /// <summary>The n-th scripted leg (null if it has not been laid).</summary>
    public Segment TutorialSegment(int n) => n >= 0 && n < tutorialSegments.Count ? tutorialSegments[n] : null;

    /// <summary>Which scripted leg this is, or -1.</summary>
    public int TutorialLegOf(Segment seg) => seg == null ? -1 : tutorialSegments.IndexOf(seg);

    /// <summary>Hand-placed coin on a chosen face (faceDir = the face's outward direction) of one cube of a leg.</summary>
    public void TutorialCoin(Segment seg, int cubeIndex, Vector3 faceDir, int indexInRun)
    {
        if (seg == null || !CoinSystemReady() || cubeIndex < 0 || cubeIndex >= seg.cubes.Count) return;
        GameObject cube = seg.cubes[cubeIndex];
        if (cube != null) PlaceSingleCoin(seg, cube.transform, faceDir, indexInRun);
    }

    // ------------------------------------------------------------------ camera: one yaw for the whole tutorial

    /// <summary>
    /// Pins every zone to tutorialViewYaw (PlanCameraYaws honours forcedYaw), so the camera never turns during
    /// the tutorial. Called as legs are laid and every frame by TutorialManager; cheap when nothing is new.
    /// </summary>
    public void TutorialForceZoneYaws()
    {
        if (!tutorialActive || tutorialViewYaw < 0f) return;
        foreach (PathZone z in zones)
        {
            if (z.forcedYaw >= 0f) continue;
            float yaw = TutorialZoneYaw(z);
            z.forcedYaw = yaw;
            tutorialForcedZones.Add(z);
            if (!z.framingLocked && (!z.yawPlanned || Mathf.Abs(Mathf.DeltaAngle(z.plannedYaw, yaw)) > 0.5f))
            {
                z.plannedYaw = yaw;
                z.yawPlanned = true;
                z.framingSolved = false;
            }
        }
    }

    // The yaw a zone is pinned to: the plan's yaw for its (one) scripted leg, the last leg's for anything after the
    // script, else the one tutorial yaw.
    float TutorialZoneYaw(PathZone z)
    {
        if (tutorialPlanYaws == null || tutorialPlanYaws.Length == 0 || tutorialSegments.Count == 0) return tutorialViewYaw;
        int leg = z.segments.Count > 0 ? TutorialLegOf(z.segments[0]) : -1;
        if (leg < 0) leg = tutorialPlanYaws.Length;
        // The camera aims at the NEXT zone's yaw once the runner is on the last leg of its own - with one-leg zones, as
        // soon as it lands. So zone k carries leg k-1's yaw: while on leg k the camera turns to (and holds) leg k's.
        leg = Mathf.Clamp(leg - 1, 0, tutorialPlanYaws.Length - 1);
        Vector3 f = SnapAxis(tutorialSegments[0].direction);
        float headingYaw = Mathf.Round(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg / 90f) * 90f;
        return Mathf.Repeat(headingYaw + tutorialPlanYaws[leg], 360f);
    }

    /// <summary>While a per-leg yaw plan lays its legs, every zone holds one leg (so each leg gets its own camera angle).</summary>
    bool TutorialOneLegZones => tutorialActive && tutorialPlanYaws != null && tutorialLegsLaid <= TutorialLegCount;

    // ------------------------------------------------------------------ hooks (see AppendSegment)

    void ResetTutorialLayout()
    {
        tutorialSegments.Clear();
        tutorialForcedZones.Clear();
        tutorialLegsLaid = 0;
        tutorialLastOneTapSide = 0;
        tutorialBridgeOpen = tutorialBridge && !tutorialBridgeLearned;   // a new track: the bridge again, unless it was learned
        tutorialBridgeAdded = 0;
    }

    // ------------------------------------------------------------------ the starter bridge (3.15)

    /// <summary>
    /// While the bridge holds: keeps it reaching tutorialBridgeAheadCubes past the runner (a few cubes a frame; they come in
    /// at the far end, where the track is drawn small and grows, like any new track), never past tutorialBridgeMaxCubes.
    /// Returns the cubes of bridge left ahead of the runner (1000 when there is no bridge holding).
    /// </summary>
    public float TutorialBridgeTick(Vector3 runnerPos)
    {
        Segment seg = TutorialSegment(0);
        if (!TutorialBridgeHolding || seg == null || seg.cubes.Count == 0) return 1000f;
        float ahead = BridgeCubesAhead(seg, runnerPos);
        for (int k = 0; k < 3 && ahead < tutorialBridgeAheadCubes && seg.cubes.Count < tutorialBridgeMaxCubes; k++, ahead += 1f)
            AddBridgeCube(seg);
        return ahead;
    }

    /// <summary>
    /// The side rolls are learned: the bridge is made to reach at least tutorialBridgeTailCubes past the runner, then it
    /// stops growing and the first corner and the lesson legs after it are laid (the generator's next Update). Later track
    /// rebuilds open with the ordinary first leg.
    /// </summary>
    public void TutorialBridgeRelease(Vector3 runnerPos)
    {
        Segment seg = TutorialSegment(0);
        if (TutorialBridgeHolding && seg != null && seg.cubes.Count > 0)
        {
            float ahead = BridgeCubesAhead(seg, runnerPos);
            for (int guard = 0; ahead < tutorialBridgeTailCubes && guard < 64; guard++, ahead += 1f) AddBridgeCube(seg);
            if (seg.seconds > 0f) seg.seconds = SecondsForCubes(seg.cubes.Count + 1, seg.speed);   // as laid (the start cube counts)
            Debug.Log("[Tutorial] starter bridge released: " + seg.cubes.Count + " cubes, " + ahead.ToString("0") + " to its corner");
        }
        tutorialBridgeOpen = false;
        tutorialBridgeLearned = true;
    }

    float BridgeCubesAhead(Segment seg, Vector3 runnerPos) =>
        Vector3.Dot(seg.endPosition - runnerPos, seg.direction.normalized) / Mathf.Max(0.01f, cubeSize);

    // One more cube on the end of the bridge, exactly as AppendSegment lays a leg's cubes.
    void AddBridgeCube(Segment seg)
    {
        Vector3 pos = seg.endPosition + seg.direction * cubeSize;
        GameObject cube = Instantiate(cubePrefab, pos, GetRotationForDir(seg.direction));
        cube.name = $"PathCube_S{Mathf.Max(0, allSegments.IndexOf(seg))}_C{seg.cubes.Count}";
        cube.transform.SetParent(transform);
        cube.SetActive(true);
        seg.cubes.Add(cube);
        occupiedCells[CellOf(pos)] = seg.serial;
        seg.endPosition = pos;
        lastPosition = pos;   // the first corner is laid from the bridge's end
        if (seg.zone != null) seg.zone.Encapsulate(pos);
        tutorialBridgeAdded++;
    }

    /// <summary>A shot opening after the bridge is seeded with only its last stretch (not the whole long bridge), as after an
    /// obstacle leg. 0 for any other leg.</summary>
    int TutorialBridgeSeedFrom(Segment handover) =>
        tutorialBridgeAdded > 0 && handover != null && tutorialSegments.Count > 0 && handover == tutorialSegments[0]
            ? Mathf.Max(0, handover.cubes.Count - Mathf.Max(8, tutorialBridgeTailCubes))
            : 0;

    bool TutorialBeginLeg(ref int segLen)
    {
        TutorialForceZoneYaws();
        if (!tutorialActive || tutorialLegsLaid >= TutorialLegCount) return false;
        segLen = Mathf.Max(4, lessonLegCubes[tutorialLegsLaid]);
        tutorialPendingLen = segLen;
        return true;
    }

    static Vector3 SnapAxis(Vector3 d)
    {
        float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z);
        if (ay >= ax && ay >= az) return new Vector3(0f, Mathf.Sign(d.y), 0f);
        if (ax >= az) return new Vector3(Mathf.Sign(d.x), 0f, 0f);
        return new Vector3(0f, 0f, Mathf.Sign(d.z));
    }

    /// <summary>Rolls from a face (outward normal) to the face that points along `target`: 0, 1 or 2.</summary>
    public static int TapsBetween(Vector3 face, Vector3 target)
    {
        float d = Vector3.Dot(face.normalized, target.normalized);
        return d > 0.9f ? 0 : d < -0.9f ? 2 : 1;
    }

    // The face the runner starts on: the opening cube's top.
    Vector3 TutorialStartFace() => firstCube != null ? SnapAxis(firstCube.up) : Vector3.up;

    /// <summary>
    /// The heading of the leg about to be laid, chosen so the corner into it needs the lesson's taps (see the
    /// class summary). Clear of older track first, then the right tap count, then the screen side.
    /// </summary>
    /// <summary>
    /// The fixed tutorial track: the heading of scripted legs 1..8, in the opening leg's frame (F = its heading,
    /// R = its right, U = up, D = down). Every run lays the same legs, so every lesson corner is the same shape each time:
    ///   F -> R (1 tap) -> U (1 tap) -> B (1 tap) -> R (1 tap) -> D (1 tap) -> L (no tap) -> D (flip) -> L (flip, then the obstacle leg).
    /// Nothing UNDER the beam in the first corners (2026-12-02, the user: going under first is hard to understand): a
    /// right turn, a climb (its safe side is the TOP, in plain view), a left turn - and only then the first underside, as
    /// the runner comes out under that left leg after the climb (it rolls off it onto a visible side). The first corner
    /// that asks the player to roll UNDER the beam is the fifth (into the drop), then the flip under and the obstacle.
    /// Why a climb at the second corner: five one-tap corners in a row force the second one onto a vertical leg (a
    /// one-roll turn is always square to both the leg and the face the runner lands on), so it is up or down - and down
    /// means rolling to the hidden underside at the second corner (the old layout: R, D, B, ...).
    /// The lesson camera (3.13 Tut313LessonView) sees the right and back sides and the top, so corners 1-4's safe sides
    /// face it. Clear of itself at both lesson-leg length sets (3.12 / 3.13) with pathClearance 3.
    /// </summary>
    enum TutorialHeading { F, R, L, B, U, D }
    static readonly TutorialHeading[] TutorialPreset =
    {
        TutorialHeading.R, TutorialHeading.U, TutorialHeading.B, TutorialHeading.R,
        TutorialHeading.D, TutorialHeading.L, TutorialHeading.D, TutorialHeading.L
    };

    Vector3 TutorialPresetDirection(int leg)
    {
        int count = TutorialPlanActive ? tutorialPlanHeadings.Length : TutorialPreset.Length;
        if (leg < 1 || leg > count || tutorialSegments.Count == 0) return Vector3.zero;
        Vector3 f = SnapAxis(tutorialSegments[0].direction);
        if (Mathf.Abs(f.y) > 0.5f) return Vector3.zero;   // a vertical opening leg: no frame for the preset
        Vector3 r = Vector3.Cross(Vector3.up, f);
        TutorialHeading h = TutorialPreset[Mathf.Min(leg, TutorialPreset.Length) - 1];
        if (TutorialPlanActive)
            switch (char.ToUpperInvariant(tutorialPlanHeadings[leg - 1]))
            {
                case 'F': h = TutorialHeading.F; break;
                case 'B': h = TutorialHeading.B; break;
                case 'R': h = TutorialHeading.R; break;
                case 'L': h = TutorialHeading.L; break;
                case 'U': h = TutorialHeading.U; break;
                default: h = TutorialHeading.D; break;
            }
        switch (h)
        {
            case TutorialHeading.F: return f;
            case TutorialHeading.B: return -f;
            case TutorialHeading.R: return r;
            case TutorialHeading.L: return -r;
            case TutorialHeading.U: return Vector3.up;
            default: return Vector3.down;
        }
    }

    Vector3 TutorialLegDirection(Vector3 prevDir)
    {
        int leg = tutorialLegsLaid;   // >= 1: the opening leg takes firstCube's heading
        int corner = leg - 1;
        prevDir = SnapAxis(prevDir);
        Vector3 face = corner == 0 ? TutorialStartFace() : -SnapAxis(tutorialSegments[corner - 1].direction);
        int[] plan = CornerTaps;
        int wantTaps = corner < plan.Length ? plan[corner] : TapsBetween(face, TutorialPresetDirection(leg) == Vector3.zero ? Vector3.up : TutorialPresetDirection(leg));
        Vector3 origin = lastPosition + prevDir * cubeSize;
        int len = Mathf.Max(4, tutorialPendingLen);

        // The fixed track first; the search below only if the scene leaves no room for it (or it would not teach).
        Vector3 preset = TutorialPresetDirection(leg);
        if (preset != Vector3.zero && Mathf.Abs(Vector3.Dot(preset, prevDir)) < 0.1f
            && TapsBetween(face, preset) == wantTaps && LegIsClear(origin, preset, len))
        {
            if (Mathf.Abs(preset.y) < 0.9f) lastHorizontalDirection = preset;
            return preset;
        }
        Debug.LogWarning("[Tutorial] preset leg " + leg + " does not fit here - searching for a heading instead");

        Vector3 best = Vector3.zero;
        int bestScore = int.MinValue;
        int bestSide = 0;
        Vector3[] axes = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };
        foreach (Vector3 cand in axes)
        {
            if (Mathf.Abs(Vector3.Dot(cand, prevDir)) > 0.1f) continue;   // a turn is always square to the leg
            int taps = TapsBetween(face, cand);
            int side = taps == 1 ? PredictTapSide(prevDir, face, cand) : 0;
            int score = 0;
            if (LegIsClear(origin, cand, len)) score += 1000;
            if (taps == wantTaps) score += 100;
            if (wantTaps == 1 && taps == 1 && (tutorialLastOneTapSide == 0 || side == -tutorialLastOneTapSide)) score += 20;
            if (Mathf.Abs(cand.y) < 0.5f) score += 3;   // level legs read best; climbs and drops when they teach something
            else if (cand.y < 0f) score += 1;           // a drop over a climb: a climb puts the runner under the next leg
            if (score > bestScore) { bestScore = score; best = cand; bestSide = side; }
        }
        if (best == Vector3.zero) best = Vector3.Cross(Vector3.up, prevDir).sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, prevDir).normalized : Vector3.right;
        if (bestSide != 0) tutorialLastOneTapSide = bestSide;
        if (Mathf.Abs(best.y) < 0.9f) lastHorizontalDirection = best;   // the random legs after the script steer off this
        return best;
    }

    /// <summary>
    /// The screen half (-1 left, +1 right) whose tap rolls a runner on `face` of a leg heading `legDir` onto the
    /// face pointing along `target`, against the tutorial's locked view. The same mapping as
    /// CubeRailRunner.ScreenRelativeDir (camera-relative controls, swing projection). 0 if unknown.
    /// </summary>
    public int PredictTapSide(Vector3 legDir, Vector3 face, Vector3 target)
    {
        if (tutorialViewYaw < 0f) return 0;
        Quaternion view = Quaternion.Euler(tutorialViewTilt, tutorialViewYaw, 0f);
        Vector3 camRight = view * Vector3.right, camUp = view * Vector3.up;

        Vector3 refNormal = GetRotationForDir(legDir) * Vector3.up;
        Vector3 rolled = Quaternion.AngleAxis(-90f, legDir) * refNormal;
        Vector3 swing = Vector3.ProjectOnPlane(rolled - refNormal, refNormal);
        Vector2 swingScreen = new Vector2(Vector3.Dot(swing, camRight), Vector3.Dot(swing, camUp));
        Vector2 heading = new Vector2(Vector3.Dot(legDir, camRight), Vector3.Dot(legDir, camUp));
        float sign;
        if (Mathf.Abs(swingScreen.x) > 0.3f * swingScreen.magnitude) sign = Mathf.Sign(swingScreen.x);
        else sign = Mathf.Sign(Vector2.Dot(swingScreen, new Vector2(heading.y, -heading.x)));
        if (sign == 0f) sign = 1f;

        int raw = Vector3.Dot(Quaternion.AngleAxis(-90f, legDir) * face, target) > 0.9f ? 1 : -1;
        return sign > 0f ? raw : -raw;
    }

    void TutorialEndLeg(Segment seg)
    {
        tutorialSegments.Add(seg);
        tutorialLegsLaid++;
    }

    /// <summary>
    /// A dense trail on the face that takes the turn, along the scripted legs before a turn. The last scripted
    /// leg carries none (TutorialManager lays its own coins on the safe face there). Also the hook that pins the
    /// newest zone's camera yaw: it runs after the leg has joined its zone.
    /// </summary>
    bool TutorialCoinsBehindTurn(Segment incoming, Vector3 nextDir)
    {
        TutorialForceZoneYaws();
        int leg = TutorialLegOf(incoming);
        if (leg < 0) return false;
        if (tutorialCornerCoinLegs >= 0) { TutorialPlanCoins(incoming, leg, nextDir); return true; }
        if (leg >= TutorialLegCount - 1) return true;

        int n = incoming.cubes.Count;
        int spacing = Mathf.Max(1, tutorialCoinSpacing);
        int run = 0;
        for (int i = tutorialCoinMargin; i <= n - 2 - tutorialCoinMargin; i += spacing)
            if (incoming.cubes[i] != null) PlaceSingleCoin(incoming, incoming.cubes[i].transform, nextDir, run++);
        return true;
    }

    /// <summary>
    /// The plan's coins (2026-12-04): every coin on the face the runner needs for the corner at the END of this leg, so
    /// the coins only ever point the right way. The first tutorialCornerCoinLegs legs: a short run just before the corner
    /// (the coin is the reward for being on the arrows). Later legs: a run in the middle of the leg (after a start margin
    /// to make the roll), ending well before the corner. Laid as the next leg is laid, so the lesson's rewind snapshot
    /// (taken when its corner begins) holds them.
    /// </summary>
    void TutorialPlanCoins(Segment incoming, int leg, Vector3 nextDir)
    {
        int n = incoming.cubes.Count;
        if (n < 6) return;
        int from, to;
        if (leg < tutorialCornerCoinLegs)
        {
            to = n - 2;                  // the cube before the corner cube
            from = Mathf.Max(0, to - 3); // four coins leading into the corner
        }
        else
        {
            from = Mathf.Max(5, n / 2 + 2);          // just past halfway: the prompt comes at halfway, the roll comes first
            to = Mathf.Min(n - 3, from + 6);         // and clear of the corner
        }
        bool was = tutorialActive;
        tutorialActive = false;   // PlaceSingleCoin lays nothing while the tutorial runs: lifted for these
        try
        {
            int run = 0;
            for (int i = from; i <= to; i++)
                if (incoming.cubes[i] != null) PlaceSingleCoin(incoming, incoming.cubes[i].transform, nextDir, run++);
        }
        finally { tutorialActive = was; }
    }

    // ------------------------------------------------------------------ lesson corner props (3.15)

    /// <summary>
    /// From PlaceCornerProp. True = a lesson corner, handled here (bare as before, or the small props below); false = an
    /// ordinary corner (the hand-over leg's corner is the game's own). A sideways lesson corner gets the level's corner
    /// plant, small, in the cell straight on from the arriving leg; a corner where the track starts to climb or drop gets
    /// an obstacle-leg L on its corner cube (TutorialObstacleL). The corner at the top of a climb (or the bottom of a drop)
    /// stays bare, as in the game.
    /// </summary>
    bool TutorialCornerProps(Segment incoming, Vector3 nextDir)
    {
        int leg = TutorialLegOf(incoming);
        if (leg < 0) return false;
        bool on = tutorialCornerPlantCubes > 0f || tutorialCornerObstacleL;
        if (on && leg >= TutorialLegCount - 1) return false;
        if (!on || !spawnCornerProps || incoming.cubes.Count == 0) return true;
        GameObject cornerCube = incoming.cubes[incoming.cubes.Count - 1];
        if (cornerCube == null) return true;
        Vector3 from = SnapAxis(incoming.direction), next = SnapAxis(nextDir);
        bool level = Mathf.Abs(from.y) < 0.5f;
        if (!level) return true;   // the top of a climb / the foot of a drop: bare
        int zone = GateZoneIndex;
        Vector3 cell = incoming.endPosition + from * cubeSize;   // straight on from the arriving leg (the tip of the V)

        if (Mathf.Abs(next.y) < 0.5f)
        {
            if (tutorialCornerPlantCubes <= 0f) return true;
            CornerPropSet set = CornerPropSetFor(zone);
            GameObject plant = set != null ? set.PropForLeg(0) : null;
            if (plant == null) return true;
            CornerPropSystemReady();
            AddTutorialCornerProp(incoming, cornerCube, plant, cell, from, Vector3.up, tutorialCornerPlantCubes, false);
            return true;
        }

        if (tutorialCornerObstacleL) TutorialObstacleL(cornerCube.transform, next);
        return true;
    }

    /// <summary>
    /// Obstacle-leg turrets on the corner cube where the track climbs (or drops): storybook turrets built exactly as an
    /// obstacle leg's (ObstacleThemes312 body, obstacle material, obstacle size, root on the face, local +y out of it), on
    /// both side faces and the face opposite the way on (the bottom at a climb, the top at a drop) - only the face to be
    /// on stays open. Look only: no
    /// collider, no PathObstacleGuard (the hints, the auto-player and the power-ups read those), grows and shrinks with its
    /// cube like an obstacle (TutorialDecorFade).
    /// </summary>
    void TutorialObstacleL(Transform cubeT, Vector3 next)
    {
        Mesh mesh = ObstacleThemes312.Body(ObstacleTheme312.CastleTurret);
        Material mat = ObstacleThemes312.Material;
        if (mesh == null || mat == null) return;
        if (obstacleLayer < 0) obstacleLayer = ResolveObstacleLayer();
        if (obstacleShading == null) obstacleShading = GetComponent<PathDepthShading>();
        Vector3[] outward = { cubeT.up, cubeT.right, -cubeT.up, -cubeT.right };   // faces 0 up, 1 right, 2 down, 3 left
        int target = 0;
        for (int i = 1; i < 4; i++) if (Vector3.Dot(outward[i], next) > Vector3.Dot(outward[target], next)) target = i;
        // user 2026-12-06: "make it 3, the other side too" - both sides and the face opposite the way on (an obstacle
        // leg's three-face wall): only the face to be on is open.
        foreach (int face in new[] { (target + 1) % 4, (target + 2) % 4, (target + 3) % 4 })
        {
            var go = new GameObject("TutorialObstacleL") { layer = obstacleLayer };
            go.transform.SetParent(cubeT, true);
            go.transform.position = cubeT.position + outward[face] * (cubeSize * 0.5f);
            go.transform.rotation = Quaternion.LookRotation(cubeT.forward, outward[face]);
            var body = new GameObject("ThemeBody") { layer = obstacleLayer };
            body.transform.SetParent(go.transform, false);
            float sc = cubeSize * obstacleLegPillarBlockSize;
            body.transform.localScale = new Vector3(sc, sc, sc);
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = body.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<TutorialDecorFade>().Init(cubeT.gameObject, obstacleShading);
        }
    }

    void AddTutorialCornerProp(Segment incoming, GameObject cornerCube, GameObject prefab, Vector3 position, Vector3 facing, Vector3 up, float cubes, bool noTile)
    {
        Bounds b = CornerPropBoundsOf(prefab);
        float h = Mathf.Max(0.0001f, b.size.y), w = Mathf.Max(0.0001f, Mathf.Max(b.size.x, b.size.z));
        float scale = cubes / h * cubeSize;
        scale = Mathf.Min(scale, cubes * 1.1f / w * cubeSize);                                         // never wider than tall
        scale = Mathf.Min(scale, cornerPropFootCubes * cubeSize / Mathf.Max(0.0001f, CornerPropBaseWidth(prefab)));   // foot on its cell
        CornerProp p = spareCornerProps.Count > 0 ? spareCornerProps.Pop() : new CornerProp();
        p.segment = incoming;
        p.cube = cornerCube;
        p.prefab = prefab;
        p.position = position;
        p.up = up;
        p.noTile = noTile;
        p.tileRotation = Quaternion.LookRotation(facing, up);
        p.rotation = p.tileRotation * Quaternion.Euler(0f, cornerPropYaw, 0f);
        p.host = cornerCube.GetComponentInChildren<Renderer>();
        p.scale = scale;
        p.tileSize = 1f;
        p.height = h * scale * cornerPropSizeMul;
        p.instance = null;
        p.tile = null;
        p.fader = null;
        p.light = null;
        cornerProps.Add(p);
    }

    // ------------------------------------------------------------------ rewind: coins

    struct TutorialCoinRecord
    {
        public Segment seg;
        public GameObject cube;
        public Vector3 centre, outward, floatAxis;
        public Quaternion stand, blobRot;
        public int index;
        public float size;
    }

    readonly List<TutorialCoinRecord> tutorialCoinSnapshot = new List<TutorialCoinRecord>(64);

    /// <summary>Remembers the coins on these legs (the rewind puts back any collected after this).</summary>
    public void TutorialSnapshotCoins(Segment a, Segment b)
    {
        tutorialCoinSnapshot.Clear();
        foreach (PathCoin c in coins)
        {
            if (c.segment == null || (c.segment != a && c.segment != b)) continue;
            tutorialCoinSnapshot.Add(new TutorialCoinRecord
            {
                seg = c.segment, cube = c.cube, centre = c.cubeCentre, outward = c.outward, floatAxis = c.floatAxis,
                stand = c.stand, blobRot = c.blobRot, index = c.indexInRun, size = c.sizeScale
            });
        }
    }

    /// <summary>
    /// Puts back every snapshot coin that has been collected since and is still ahead of the runner (on its leg
    /// `runnerLeg`, or on a later one). Returns how many were put back, so the count can be taken off the score.
    /// </summary>
    public int TutorialRestoreCoins(Vector3 runnerPos, Segment runnerLeg)
    {
        int restored = 0;
        foreach (TutorialCoinRecord r in tutorialCoinSnapshot)
        {
            if (r.cube == null) continue;
            if (r.seg == runnerLeg && Vector3.Dot(r.centre - runnerPos, runnerLeg.direction) < 0f) continue;   // behind: it was missed anyway

            bool present = false;
            foreach (PathCoin c in coins)
                if (c.cube == r.cube && Vector3.Dot(c.outward, r.outward) > 0.9f) { present = true; break; }
            if (present) continue;

            PathCoin coin = spareCoins.Count > 0 ? spareCoins.Pop() : new PathCoin();
            coin.segment = r.seg;
            coin.cube = r.cube;
            coin.cubeCentre = r.centre;
            coin.outward = r.outward;
            coin.floatAxis = r.floatAxis;
            coin.stand = r.stand;
            coin.blobRot = r.blobRot;
            coin.blob = null;
            coin.indexInRun = r.index;
            coin.sizeScale = r.size;
            coin.view = null;
            coin.viewScale = -1f;
            coins.Add(coin);
            restored++;
        }
        return restored;
    }

    // ------------------------------------------------------------------ first-encounter hints: power-up targets

    /// <summary>The nearest power-up pickup on the track (diamond first, then shield): where it is and the face it sits on.</summary>
    public bool HintPowerUpTarget(out Vector3 pos, out Vector3 outward, out Segment seg, out bool shield)
    {
        if (powerGem != null && powerGem.cube != null)
        {
            pos = powerGem.pos; outward = powerGem.outward; seg = powerGem.seg; shield = false;
            return true;
        }
        if (shieldGem != null && shieldGem.cube != null)
        {
            pos = shieldGem.pos; outward = shieldGem.outward; seg = shieldGem.seg; shield = true;
            return true;
        }
        pos = outward = Vector3.zero; seg = null; shield = false;
        return false;
    }
}
