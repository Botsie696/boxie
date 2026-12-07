using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3.15 BRANCHES (scene "MainScene prop camera 3.15" only - GameLaunchRequest.BranchTestScene; every other scene lays
/// exactly the path it always did). At some corners the track forks into TWO real routes: the main one (the ordinary
/// path, laid by AppendSegment) and an "other" branch, both fully built legs leaving the same corner in different
/// directions (2 choices, never more). Whichever face the runner is on at the corner is the way it goes.
///
///   Laying  The fork starts on an ordinary leg (M1) whose corner qualifies (CanForkAt). Its other leg (A1) is laid at
///           once from the same corner, then every main leg after it (M2, M3...) gets its twin on the other branch,
///           forkDepth legs per branch. Both branches keep pathClearance cells from each other and from all older
///           track (no merges, no loops, no touching). Each other-branch leg is as long as its twin and carries the same
///           serial (= the same score), so either way the run counts the same.
///   Pending Generation holds (like a door) until the runner commits: nothing is laid beyond either branch.
///   Commit  The runner lands on the first leg of a branch. Main: the other legs fade out. Other: its legs take the
///           main legs' places in the zones / leg list, the main legs fade out, and the path carries on from its end.
///           The unchosen branch fades from the fork corner outward (forkFadeCubesPerSecond), then is destroyed.
///
/// Never at a level's start (forkAfterLeg legs after the path start or a door's exit), never next to a boost (fast),
/// slow-motion, one-side, twist, obstacle, door or bridge leg: forkCalmLegs plain legs before the fork corner, and the
/// branches plus forkCalmLegs legs after them are laid plain (ForkQuiet, through PowerQuiet). Slow motion keeps a wider
/// berth (forkSlowMoClearLegs, 12-05): no fork right after a section or over the level's planned section slot, and no
/// section starting right after a fork (ForkHoldsSlowMo315 in TakeSlowMoLeg).
///
/// Other-branch legs are not in allSegments / zones while the fork waits: PathDepthShading draws them as extras beside
/// their twin (same reveal / fade), PathForkMirror315 copies the twin's paint (leg designs, stage colours), TurnFaceArrows
/// marks their corners, the runner's fair corner (PlayerController) accepts either face, the mode M camera frames both.
/// </summary>
public partial class DynamicPathGenerator
{
    public partial class Segment
    {
        /// <summary>3.15: while a fork waits, the other branch's leg laid beside this main-branch leg (null otherwise).</summary>
        public Segment forkAlt;
        /// <summary>3.15: a leg of either branch of a fork.</summary>
        public bool forkLeg;
    }

    [Header("3.15 Branches (scene 3.15 only)")]
    [Tooltip("Forks with two real routes. Only acts in scene \"MainScene prop camera 3.15\".")]
    public bool forkBranches = true;
    [Tooltip("No forks anywhere in level 1 (before the first door; an endless run of level 1 too).")]
    public bool forkSkipLevelOne = true;
    [Tooltip("No forks before this level (2026-12-05, user: none in level 2 either, forks from level 3 on). The REAL level, like the " +
             "other \"from level N\" rules (start-level A/B group B: its first level is real level 2). 1 = no extra limit. " +
             "Remote key fork_firstLevel.")]
    [Range(1, 20)] public int forkFirstLevel = 3;
    [Tooltip("Chance (0-1) that a corner which qualifies becomes a fork.")]
    [Range(0f, 1f)] public float forkChance = 0.35f;
    [Tooltip("At most this many forks per level (0 = no cap). Counted from each door's exit, and every forkLevelLegs legs in an endless run (no doors).")]
    [Range(0, 10)] public int forkMaxPerLevel = 2;
    [Tooltip("Legs that count as one level for forkMaxPerLevel when no door comes (endless runs). ~ CheckpointSet legsBetweenPortals.")]
    [Range(10, 200)] public int forkLevelLegs = 50;
    [Tooltip("Legs laid on each branch before the runner chooses (the visible window shows 3 legs ahead).")]
    [Range(1, 5)] public int forkDepth = 3;
    [Tooltip("No fork within this many legs of the path's start or of a door's exit runway (a level's start).")]
    [Range(1, 40)] public int forkAfterLeg = 4;
    [Tooltip("Plain legs required before the fork corner, and forced after the branches (no boost / slow-mo / one-side / twist / obstacle / door / bridge).")]
    [Range(0, 6)] public int forkCalmLegs = 2;
    [Tooltip("Slow motion keeps this far from a fork: no fork corner within this many legs after a slow-motion section (its exit leg included), and no slow-motion section within this many legs after a fork's last branch leg. Wider than the ~3 legs on screen, so a fork never shows up while time is slowed.")]
    [Range(0, 15)] public int forkSlowMoClearLegs = 6;
    [Tooltip("Plain legs between the end of a fork (its branches + calm legs) and the next door's runway: the last legs of a level never fork, so the door is only ever on one way.")]
    [Range(0, 15)] public int forkEndClearLegs = 3;
    [Tooltip("Plain legs after one fork's branches before the next fork may start.")]
    [Range(0, 40)] public int forkGapLegs = 12;
    [Tooltip("How fast the unchosen branch fades away, cubes per second, from the fork corner outward.")]
    [Range(2f, 120f)] public float forkFadeCubesPerSecond = 16f;
    [Tooltip("Cubes over which the fading edge of the unchosen branch goes from drawn to gone.")]
    [Range(1f, 20f)] public float forkFadeEdgeCubes = 6f;
    [Tooltip("AutoPlayer (bot) only: chance it takes the other branch at a fork.")]
    [Range(0f, 1f)] public float forkBotOtherChance = 0.5f;
    public bool logForks = true;

    enum ForkStage { None, Laying, Pending }

    ForkStage forkStage;
    Segment forkApproach;                                   // the leg that ends at the fork corner
    readonly List<Segment> forkMain = new List<Segment>();   // M1.. (in allSegments)
    readonly List<Segment> forkOther = new List<Segment>();  // A1.. (not in allSegments until chosen)
    Vector3 forkOtherHorizontal;                            // last horizontal heading along the other branch
    int forkQuietUntil = -1;                                // legs up to this serial are laid plain
    int forkNextAllowed;                                    // first serial a new fork may start on
    bool forkBotOther;
    int forkSceneState = -1;                                // -1 unknown, 0 no, 1 the 3.15 scene
    int forkCount, forkOtherTaken, forkAborts;
    int forksThisLevel, forkLevelFrom;                      // forks laid in the current level, and the serial it began at
    bool forkPastLevelOne;                                  // a door's exit runway has been laid on this path (level 2+)

    /// <summary>The leg being laid is in level 1: no door exit laid on this path yet and not a later-level start, or an
    /// endless run of level 1.</summary>
    bool ForkInLevelOne => RealLevelShift <= 0 && (endlessLevel > 0 ? endlessLevel <= 1 : (!forkPastLevelOne && checkpointStartPortal <= 0));   // start-level A/B group B: no real level 1
    System.Random forkRng;

    const int ForkOwnerBase = -1000000;                     // occupiedCells owner of other-branch cells (never exempt)
    const int ForkDeadOwner = int.MinValue + 7;             // cells of a branch that died (still kept clear of)

    class ForkDeadLeg { public Segment seg; public float t0; public int orderBase; }
    readonly List<ForkDeadLeg> forkDead = new List<ForkDeadLeg>();
    readonly Dictionary<GameObject, GameObject> forkRemap = new Dictionary<GameObject, GameObject>();

    static int ForkOwner(int serial) => ForkOwnerBase - serial;

    /// <summary>True in the 3.15 scene with forks switched on.</summary>
    public bool ForksOn
    {
        get
        {
            if (forkSceneState < 0) forkSceneState = gameObject.scene.name == GameLaunchRequest.BranchTestScene ? 1 : 0;
            return forkBranches && forkSceneState == 1;
        }
    }

    /// <summary>A fork is laid (or being laid) and the runner has not chosen yet.</summary>
    public bool ForkWaiting => forkStage != ForkStage.None;
    bool ForkHolding => forkStage == ForkStage.Pending;
    /// <summary>Legs laid now stay plain (the branches and the calm legs after them). Folded into PowerQuiet.</summary>
    bool ForkQuiet => forkStage != ForkStage.None || (forkQuietUntil >= 0 && segmentSerial <= forkQuietUntil);
    public int ForksLaid => forkCount;
    public int ForkOtherTaken => forkOtherTaken;

    void ForkStart315()
    {
        if (!ForksOn) return;
        if (GetComponent<PathForkMirror315>() == null) gameObject.AddComponent<PathForkMirror315>();
        if (logForks) Debug.Log($"[Fork315] branches on: chance {forkChance:0.00}, max {forkMaxPerLevel} per level, gap {forkGapLegs}, depth {forkDepth}, after leg {forkAfterLeg}, calm {forkCalmLegs}");
    }

    // GenerateNewPath: everything of the old path goes.
    void ResetFork315()
    {
        foreach (Segment a in forkOther) DestroyForkLeg(a);
        foreach (Segment m in forkMain) m.forkAlt = null;
        forkMain.Clear();
        forkOther.Clear();
        forkApproach = null;
        forkStage = ForkStage.None;
        forkQuietUntil = -1;
        forkNextAllowed = forkAfterLeg;
        forksThisLevel = 0;
        forkLevelFrom = 0;
        forkPastLevelOne = false;
        foreach (ForkDeadLeg d in forkDead) DestroyForkLeg(d.seg);
        forkDead.Clear();
        forkRemap.Clear();
    }

    void DestroyForkLeg(Segment s)
    {
        if (s == null) return;
        ReleaseCoinsOn(s);
        ReleaseGemsOn(s);
        ReleaseCornerPropsOn(s);
        ReleasePowerOn(s);
        ReleaseShieldOn(s);
        DestroyDecoy(s);
        DestroyBridgeArches(s);
        foreach (GameObject c in s.cubes)
            if (c != null && (firstCube == null || c.transform != firstCube)) Destroy(c);
        s.cubes.Clear();
    }

    // ------------------------------------------------------------------ laying

    /// <summary>
    /// AppendSegment, right after `seg` joined its zone and before anything is hung on the leg behind its corner.
    /// Starts a fork at seg's start corner, or lays the next other-branch leg of the fork being laid. True when a
    /// fork STARTED at seg's corner (the caller then hangs no corner prop / obstacle on the approach leg).
    /// </summary>
    bool ForkAfterLaid(Segment seg, Segment approach, bool plainLeg)
    {
        if (!ForksOn) return false;

        // A new level: a door's exit runway, or (endless, no doors) forkLevelLegs legs since the last one.
        if (seg.portalRole == 2) forkPastLevelOne = true;
        if (seg.portalRole == 2 || seg.serial - forkLevelFrom >= Mathf.Max(10, forkLevelLegs)) { forksThisLevel = 0; forkLevelFrom = seg.serial; }

        if (forkStage == ForkStage.Laying)
        {
            seg.forkLeg = true;
            forkMain.Add(seg);
            if (!BranchKeptApart(seg) || !LayOtherLeg(forkMain.Count - 1)) { AbortFork("the other branch has no clear way on"); return false; }
            if (forkMain.Count >= forkDepth) BeginPending();
            return false;
        }
        if (forkStage != ForkStage.None) return false;
        if (!plainLeg || approach == null || !CanForkAt(seg, approach)) return false;

        forkRng ??= new System.Random();
        if (forkRng.NextDouble() >= forkChance) return false;

        forkApproach = approach;
        seg.forkLeg = true;
        forkMain.Add(seg);
        forkOtherHorizontal = HorizontalBefore(approach);
        forkBotOther = forkRng.NextDouble() < forkBotOtherChance;
        if (!LayOtherLeg(0)) { AbortFork("no clear second way at the corner", quiet: true); return false; }

        forkStage = ForkStage.Laying;
        forkQuietUntil = seg.serial + forkDepth - 1 + forkCalmLegs;
        if (forkMain.Count >= forkDepth) BeginPending();
        return true;
    }

    void BeginPending()
    {
        forkStage = ForkStage.Pending;
        forkCount++;
        forksThisLevel++;
        // Nothing more is laid until the runner chooses: the open shot is closed on both branches as they are.
        if (zones.Count > 0 && !zones[zones.Count - 1].isSealed) SealZone(zones[zones.Count - 1]);
        if (logForks)
            Debug.Log($"[Fork315] fork #{forkCount} at leg {forkMain[0].serial}: main {DirName(forkMain[0].direction)}, other {DirName(forkOther[0].direction)} " +
                      $"({forkMain.Count} legs each, lengths {LegLengths(forkMain)} / {LegLengths(forkOther)}){(forkBotOther ? " - bot takes the other" : "")}");
    }

    // The corner between approach and seg (= M1) may fork.
    bool CanForkAt(Segment seg, Segment approach)
    {
        if (tutorialActive || portalHold || portalExitPending || OneSideActive || RotateActive312) return false;
        if (forkSkipLevelOne && ForkInLevelOne) return false;   // level 1 stays a plain single path
        if (RealCycle < forkFirstLevel - 1) return false;        // nor any level before forkFirstLevel (level 2 too)
        if (ForkTooSoonAB(seg)) return false;                    // start-level A/B group B: not in or right after the lessons
        // The end of a level: the whole fork (branches + calm legs) and forkEndClearLegs more are laid before the door's
        // runway (taken once segmentSerial + 1 reaches nextPortalSerial), so a door never shows beside a waiting branch.
        if (portalZones && seg.serial + forkDepth - 1 + forkCalmLegs + forkEndClearLegs >= nextPortalSerial - 1) return false;
        if (boostPlanIndex < boostPlanDirs.Count || slowMoPlanIndex < slowMoPlanDirs.Count) return false;
        if (seg.serial < forkNextAllowed || seg.serial < forkAfterLeg) return false;
        if (forkMaxPerLevel > 0 && forksThisLevel >= forkMaxPerLevel) return false;   // rare: a couple per level
        if (approach.cubes.Count < 4 || approach.forkLeg) return false;

        // The approach and the forkCalmLegs legs before it are plain, and there is no door exit (a level start) within
        // forkAfterLeg legs.
        int idx = allSegments.IndexOf(approach);
        if (idx < 0) return false;
        // Laid well ahead of the runner: the runner reads its corner (both ways) when it lands on the approach leg.
        if (idx <= currentPlayerSegmentIdx + 1) return false;
        int need = Mathf.Max(forkCalmLegs + 1, forkAfterLeg);
        int seen = 0;
        for (int i = idx; i >= 0 && seen < need; i--, seen++)
        {
            Segment s = allSegments[i];
            if (s.portalRole == 2) return false;                                   // a level's start runway
            if (seen <= forkCalmLegs && !PlainForFork(s)) return false;
        }
        if (seen < need) return false;

        // Never in or just after slow motion: the forkSlowMoClearLegs legs up to the corner hold no slow-motion leg
        // (12-05, user: no branches during slow motion or right after it).
        for (int i = idx, n = 0; i >= 0 && n < forkSlowMoClearLegs; i--, n++)
            if (allSegments[i].slowMo) return false;
        // ... and the level's planned slow-motion section keeps its slot: the fork gives way rather than push it out
        // (a slot that slips more than a few legs is dropped for the level).
        if (SlowMoSlotNear315(seg.serial)) return false;
        return true;
    }

    // A slow-motion section this level still has to lay overlaps the fork (its branches) widened by forkSlowMoClearLegs.
    bool SlowMoSlotNear315(int m1Serial)
    {
        if (!slowMoSections || !SpecialsOn) return false;
        EnsureSpecialsPlan();
        int from = m1Serial - forkSlowMoClearLegs, to = m1Serial + forkDepth - 1 + forkSlowMoClearLegs;
        foreach (SpecialSlot s in specialSlots)
        {
            if (s.kind != SpecialSlowMo || s.done) continue;
            int start = cycleStartSerial + s.at;
            int legs = s.legs > 0 ? s.legs : Mathf.Max(2, difficultyProfile.slowMoLegCap);
            int end = start + 4 + legs + 1;   // it may slip 4 legs; its tiny legs + the exit leg
            if (start <= to && end >= from) return true;
        }
        return false;
    }

    /// <summary>TakeSlowMoLeg: no slow-motion section starts while a fork is laid / waits, nor within forkSlowMoClearLegs
    /// legs after its last branch leg (false in every other scene).</summary>
    bool ForkHoldsSlowMo315 =>
        ForksOn && (forkStage != ForkStage.None ||
                    (forkQuietUntil >= 0 && segmentSerial <= forkQuietUntil - forkCalmLegs + forkSlowMoClearLegs));

    /// <summary>AppendSegment: no obstacle is hung on a branch leg or on the calm legs after a fork (false elsewhere).</summary>
    bool ForkKeepsPlain(Segment s) => ForksOn && s != null && (s.forkLeg || (forkQuietUntil >= 0 && s.serial <= forkQuietUntil));

    static bool PlainForFork(Segment s) =>
        s != null && s.portalRole == 0 && !s.boost && !s.slowMo && !s.oneSide && !s.rotate312 && !s.obstacleChain312 &&
        s.plankCount == 0 && !s.obstacle && !s.forkLeg;

    // The last horizontal heading of the path up to and including `leg` (the never-double-back rule's reference).
    Vector3 HorizontalBefore(Segment leg)
    {
        for (int i = allSegments.IndexOf(leg); i >= 0; i--)
            if (Mathf.Abs(allSegments[i].direction.y) < 0.9f) return allSegments[i].direction;
        return Vector3.zero;
    }

    // Lays other-branch leg i beside main leg i. False when no direction keeps clear.
    bool LayOtherLeg(int i)
    {
        Segment twin = forkMain[i];
        Segment prev = i == 0 ? forkApproach : forkOther[i - 1];
        if (twin == null || prev == null || twin.cubes.Count == 0) return false;
        Vector3 prevDir = prev.direction;
        Vector3 origin = prev.endPosition + prevDir * cubeSize;   // the diagonal riser, as AppendSegment
        int len = twin.cubes.Count;
        int exA = i == 0 ? prev.serial : ForkOwner(prev.serial);
        int exB = i == 0 ? twin.serial : exA;
        Vector3 horizontal = forkOtherHorizontal;
        bool upOk = upWeight > 0, downOk = downWeight > 0;

        var candidates = new List<Vector3>();
        var weights = new List<int>();
        foreach (Vector3 d in AxisDirs)
        {
            if (!Perpendicular(d, prevDir)) continue;                                  // a real 90 degree turn
            if (i == 0 && Vector3.Dot(d, twin.direction) > 0.9f) continue;             // not the main branch's way
            if (!VerticalAllowed(d, upOk, downOk)) continue;
            if (!IsVertical(d) && horizontal.sqrMagnitude > 0.01f && Vector3.Dot(d, horizontal) < -0.9f) continue;   // never doubling back
            candidates.Add(d);
            weights.Add(IsVertical(d) ? 1 : 3);
        }

        // Time floor of the turn at the end of `prev` (DifficultyProfile): within the caps if possible, the time alone if not.
        if (difficultyProfile != null && prev.landingSide >= 0 && candidates.Count > 0)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool timeOnly = pass == 1;
                var keep = new List<Vector3>();
                var keepW = new List<int>();
                for (int k = 0; k < candidates.Count; k++)
                    if (TurnFits(prev, candidates[k], timeOnly)) { keep.Add(candidates[k]); keepW.Add(weights[k]); }
                if (keep.Count > 0 || timeOnly) { candidates = keep; weights = keepW; break; }
            }
        }

        // Weighted order (sideways turns 3:1 over climbs / dives, like the scene's turn bias), first clear one wins.
        while (candidates.Count > 0)
        {
            int total = 0;
            foreach (int w in weights) total += w;
            int roll = forkRng.Next(0, Mathf.Max(1, total)), pick = 0;
            for (int acc = 0; pick < weights.Count; pick++) { acc += weights[pick]; if (roll < acc) break; }
            pick = Mathf.Min(pick, candidates.Count - 1);
            Vector3 dir = candidates[pick];
            candidates.RemoveAt(pick);
            weights.RemoveAt(pick);
            if (!ForkLegIsClear(origin, dir, len, exA, exB)) continue;

            LayOtherCubes(i, twin, prev, origin, dir, len);
            return true;
        }
        return false;
    }

    // LegIsClear for an other-branch leg: only the leg it leaves (and, at the fork corner, the main leg leaving the
    // same corner the other way) are exempt - every other cube, of either branch or older track, is kept clear of.
    bool ForkLegIsClear(Vector3 origin, Vector3 dir, int legLen, int exA, int exB)
    {
        int c = Mathf.Max(1, pathClearance);
        for (int i = 0; i <= legLen; i++)
        {
            Vector3Int cell = CellOf(origin + dir * (i * cubeSize));
            for (int dx = -c; dx <= c; dx++)
                for (int dy = -c; dy <= c; dy++)
                    for (int dz = -c; dz <= c; dz++)
                        if (occupiedCells.TryGetValue(cell + new Vector3Int(dx, dy, dz), out int owner) && owner != exA && owner != exB)
                            return false;
        }
        return true;
    }

    void LayOtherCubes(int i, Segment twin, Segment prev, Vector3 origin, Vector3 dir, int len)
    {
        var a = new Segment
        {
            direction = dir,
            startPosition = origin + dir * cubeSize,
            serial = twin.serial,
            forkLeg = true,
            cycle = twin.cycle,
            cyclePos = twin.cyclePos,
            phase = twin.phase,
            speed = twin.speed,
            glide = twin.glide,
            breather = twin.breather,
            teaching = twin.teaching,
        };
        Vector3 p = origin;
        for (int k = 0; k < len; k++)
        {
            p += dir * cubeSize;
            GameObject cube = Instantiate(cubePrefab, p, GetRotationForDir(dir));
            cube.name = $"ForkCube_S{twin.serial}_C{k}";
            cube.transform.SetParent(transform);
            cube.SetActive(true);
            a.cubes.Add(cube);
            occupiedCells[CellOf(p)] = ForkOwner(twin.serial);
            if (twin.zone != null && !twin.zone.framingLocked) twin.zone.Encapsulate(p);   // the shot covers both branches
        }
        a.endPosition = p;
        a.landingSide = LandingSideFor(a, prev);
        a.seconds = SecondsForCubes(len, a.speed > 0f ? a.speed : LegSpeed(a.serial, false));
        if (twin.zone != null && !twin.zone.framingLocked) twin.zone.framingSolved = false;

        // The other leg before this one now knows its turn: its taps, and its coins (like any leg behind a turn).
        if (i > 0)
        {
            PreFinalizeLeg(prev, dir);
            SpawnCoinsBehindTurn(prev, dir);
        }
        if (!IsVertical(dir)) forkOtherHorizontal = dir;
        twin.forkAlt = a;
        forkOther.Add(a);
    }

    // The main leg just laid must keep clear of the other branch too (it was laid by the ordinary chooser, which only
    // falls back to touching track when every way is blocked - then the fork is given up).
    bool BranchKeptApart(Segment m)
    {
        foreach (GameObject cube in m.cubes)
        {
            if (cube == null) continue;
            Vector3Int cell = CellOf(cube.transform.position);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                        if (occupiedCells.TryGetValue(cell + new Vector3Int(dx, dy, dz), out int owner) && owner <= ForkOwnerBase && owner > ForkDeadOwner)
                            return false;
        }
        return true;
    }

    void AbortFork(string why, bool quiet = false)
    {
        foreach (Segment a in forkOther)
        {
            foreach (GameObject c in a.cubes)
                if (c != null) occupiedCells.Remove(CellOf(c.transform.position));
            DestroyForkLeg(a);
        }
        foreach (Segment m in forkMain) { m.forkAlt = null; m.forkLeg = false; }
        int last = forkMain.Count > 0 ? forkMain[forkMain.Count - 1].serial : segmentSerial;
        forkMain.Clear();
        forkOther.Clear();
        forkApproach = null;
        forkStage = ForkStage.None;
        forkNextAllowed = last + 1;
        if (!quiet) { forkAborts++; if (logForks) Debug.Log($"[Fork315] fork given up at leg {last}: {why}"); }
    }

    // ------------------------------------------------------------------ the runner chooses

    /// <summary>Update (before the runner's leg is looked up) and TryGetCornerAfter: commits the fork once the runner
    /// stands on a branch's first leg. Also fades and clears the unchosen branches.</summary>
    void ForkTick315()
    {
        ForkCommitCheck315();
        if (forkDead.Count > 0) ForkDeadTick();
    }

    void ForkCommitCheck315()
    {
        if (forkStage == ForkStage.None || player == null || player.currentCube == null || forkMain.Count == 0) return;
        Transform cube = player.currentCube;
        if (BranchHas(forkOther, cube)) CommitFork(true);
        else if (BranchHas(forkMain, cube)) CommitFork(false);
    }

    static bool BranchHas(List<Segment> branch, Transform cube)
    {
        for (int s = 0; s < branch.Count; s++)
        {
            var cubes = branch[s].cubes;
            for (int i = 0; i < cubes.Count; i++)
                if (cubes[i] != null && cubes[i].transform == cube) return true;
        }
        return false;
    }

    void CommitFork(bool other)
    {
        int n = Mathf.Min(forkMain.Count, forkOther.Count);
        int lastSerial = forkMain[forkMain.Count - 1].serial;
        forkRemap.Clear();
        int order = 0;

        if (!other)
        {
            foreach (Segment m in forkMain) m.forkAlt = null;
            foreach (Segment a in forkOther)
            {
                foreach (GameObject c in a.cubes) if (c != null) occupiedCells[CellOf(c.transform.position)] = ForkDeadOwner;
                KillForkLeg(a, order);
                order += a.cubes.Count;
            }
        }
        else
        {
            for (int i = 0; i < n; i++)
            {
                Segment m = forkMain[i], a = forkOther[i];
                int idx = allSegments.IndexOf(m);
                if (idx >= 0) allSegments[idx] = a;
                if (m.zone != null)
                {
                    int zi = m.zone.segments.IndexOf(m);
                    if (zi >= 0) m.zone.segments[zi] = a;
                    a.zone = m.zone;
                }
                m.forkAlt = null;
                foreach (GameObject c in m.cubes) if (c != null) occupiedCells[CellOf(c.transform.position)] = ForkDeadOwner;
                foreach (GameObject c in a.cubes) if (c != null) occupiedCells[CellOf(c.transform.position)] = a.serial;
                for (int k = 0; k < m.cubes.Count; k++)
                    if (m.cubes[k] != null && a.cubes.Count > 0) forkRemap[m.cubes[k]] = a.cubes[Mathf.Min(k, a.cubes.Count - 1)];
                KillForkLeg(m, order);
                order += m.cubes.Count;
            }
            // Main legs past the other branch's depth (none normally: both are laid in step) go too.
            for (int i = n; i < forkMain.Count; i++)
            {
                Segment m = forkMain[i];
                allSegments.Remove(m);
                if (m.zone != null) m.zone.segments.Remove(m);
                KillForkLeg(m, order);
                order += m.cubes.Count;
            }

            // The corner now turns into the other branch, and the path carries on from its end.
            if (forkApproach != null) PreFinalizeLeg(forkApproach, forkOther[0].direction);
            Segment last = forkOther[n - 1];
            lastPosition = last.endPosition;
            lastDirection = last.direction;
            dirBeforeLast = n >= 2 ? forkOther[n - 2].direction : (forkApproach != null ? forkApproach.direction : dirBeforeLast);
            if (forkOtherHorizontal.sqrMagnitude > 0.01f) lastHorizontalDirection = forkOtherHorizontal;
            lastLegCubes = last.cubes.Count;
            lastSerial = last.serial;
            forkOtherTaken++;
        }

        if (logForks) Debug.Log($"[Fork315] runner took the {(other ? "OTHER" : "main")} branch at leg {forkMain[0].serial} ({(other ? DirName(forkOther[0].direction) : DirName(forkMain[0].direction))})");

        forkMain.Clear();
        forkOther.Clear();
        forkApproach = null;
        forkStage = ForkStage.None;
        forkNextAllowed = lastSerial + 1 + forkCalmLegs + forkGapLegs;
        currentPlayerSegmentIdx = FindPlayerSegment();
        portalCatchUp = true;   // the legs held back are laid a couple per frame (3.12 mobile perf), not all at once
    }

    // The leg stops being track: no collider, and it fades from orderBase (cubes from the fork corner) outward.
    void KillForkLeg(Segment s, int orderBase)
    {
        foreach (GameObject c in s.cubes)
        {
            if (c == null) continue;
            var col = c.GetComponent<Collider>();
            if (col != null) col.enabled = false;
        }
        forkDead.Add(new ForkDeadLeg { seg = s, t0 = Time.time, orderBase = orderBase });
    }

    float ForkFadeRear(ForkDeadLeg d) => (Time.time - d.t0) * Mathf.Max(0.5f, forkFadeCubesPerSecond);

    void ForkDeadTick()
    {
        for (int i = forkDead.Count - 1; i >= 0; i--)
        {
            ForkDeadLeg d = forkDead[i];
            if (ForkFadeRear(d) < d.orderBase + d.seg.cubes.Count + forkFadeEdgeCubes + 1f) continue;
            foreach (GameObject c in d.seg.cubes) if (c != null) forkRemap.Remove(c);
            DestroyForkLeg(d.seg);
            forkDead.RemoveAt(i);
        }
    }

    // ------------------------------------------------------------------ queries (shading, mirror, arrows, runner, bot, camera)

    /// <summary>Cubes of unchosen branches still fading, with how far gone each is (0 drawn .. 1 gone).</summary>
    public bool ForkCollectDying(List<GameObject> cubes, List<float> gone)
    {
        cubes.Clear();
        gone.Clear();
        if (forkDead.Count == 0) return false;
        float edge = Mathf.Max(0.5f, forkFadeEdgeCubes);
        foreach (ForkDeadLeg d in forkDead)
        {
            float rear = ForkFadeRear(d);
            for (int k = 0; k < d.seg.cubes.Count; k++)
            {
                if (d.seg.cubes[k] == null) continue;
                cubes.Add(d.seg.cubes[k]);
                gone.Add(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rear - (d.orderBase + k)) / edge)));
            }
        }
        return cubes.Count > 0;
    }

    /// <summary>A cube of a branch that just died -> the cube at the same place along the branch that was taken (or null).</summary>
    public GameObject ForkRemap(GameObject cube) => cube != null && forkRemap.TryGetValue(cube, out GameObject to) ? to : null;

    /// <summary>The other branch's corners (first = the fork corner), as GetUpcomingCorners gives the main ones.</summary>
    public int GetForkOtherCorners(List<PathCorner> into)
    {
        into.Clear();
        if (forkStage == ForkStage.None || forkApproach == null) return 0;
        for (int j = 0; j < forkOther.Count && j < forkMain.Count; j++)
        {
            Segment a = forkOther[j];
            if (a.cubes.Count == 0) break;
            into.Add(new PathCorner
            {
                position = a.startPosition,
                incomingDirection = j == 0 ? forkApproach.direction : forkOther[j - 1].direction,
                outgoingDirection = a.direction,
                segmentIndex = allSegments.IndexOf(forkMain[j]),
            });
        }
        return into.Count;
    }

    /// <summary>The runner's fair corner: if the leg starting at legCube ends at a waiting fork, the other branch's first
    /// cube and heading.</summary>
    public bool TryGetForkOther(Transform legCube, out Transform otherNext, out Vector3 otherOut)
    {
        otherNext = null;
        otherOut = Vector3.zero;
        if (forkStage == ForkStage.None || forkApproach == null || forkOther.Count == 0 || legCube == null) return false;
        var c = forkApproach.cubes;
        bool match = c.Count > 0 && c[0] != null && c[0].transform == legCube;
        if (!match || forkOther[0].cubes.Count == 0 || forkOther[0].cubes[0] == null) return false;
        otherNext = forkOther[0].cubes[0].transform;
        otherOut = forkOther[0].direction;
        return true;
    }

    /// <summary>AutoPlayer: at a waiting fork the bot takes the other branch when its roll said so.</summary>
    public void ForkBotCorner(ref PathCorner corner)
    {
        if (!forkBotOther || forkStage == ForkStage.None || forkMain.Count == 0 || forkOther.Count == 0) return;
        if ((corner.position - forkMain[0].startPosition).sqrMagnitude > 0.01f) return;
        corner.position = forkOther[0].startPosition;
        corner.outgoingDirection = forkOther[0].direction;
    }

    /// <summary>
    /// Mode M camera: when the route corner whose first outgoing cube sits at `cornerCube` is a corner of a waiting fork,
    /// the other branch's matching points (its first cube and the cube `peekCubes` into it) so the shot frames both ways.
    /// </summary>
    public int ForkOtherFramePoints(Vector3 cornerCube, float peekCubes, Vector3[] into)
    {
        if (forkStage == ForkStage.None || into == null || into.Length < 2) return 0;
        for (int j = 0; j < forkMain.Count && j < forkOther.Count; j++)
        {
            var mc = forkMain[j].cubes;
            if (mc.Count == 0 || mc[0] == null || (mc[0].transform.position - cornerCube).sqrMagnitude > 0.01f) continue;
            var ac = forkOther[j].cubes;
            if (ac.Count == 0 || ac[0] == null) return 0;
            int peek = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0f, peekCubes) / Mathf.Max(0.1f, cubeSize)), 0, ac.Count - 1);
            into[0] = ac[0].transform.position;
            into[1] = ac[peek] != null ? ac[peek].transform.position : into[0];
            return 2;
        }
        return 0;
    }

    /// <summary>
    /// Mode M fork shot (CameraParentRotator.Fork315.cs): the waiting fork's corner (the cube the runner turns on), the
    /// first leg of each branch, and the first cube of the main branch (it marks the fork's corner on the route).
    /// False when no fork waits (and in every other scene).
    /// </summary>
    public bool ForkShotInfo(out Vector3 corner, out Segment main1, out Segment other1)
    {
        corner = Vector3.zero; main1 = other1 = null;
        if (forkStage == ForkStage.None || forkMain.Count == 0 || forkOther.Count == 0) return false;
        main1 = forkMain[0]; other1 = forkOther[0];
        if (main1.cubes.Count == 0 || other1.cubes.Count == 0 || main1.cubes[0] == null || other1.cubes[0] == null) return false;
        corner = main1.startPosition - main1.direction * cubeSize;
        return true;
    }

    // ------------------------------------------------------------------ the camera's neutral rail (2026-12-06)
    // The centre line (CameraRoute.cs) runs down the MAIN branch while a fork waits, so the camera's rail lead rounded the
    // fork corner into the main branch before the runner chose: taking the other one meant swinging back across (user:
    // "if taking a path where camera is not predicting ... the camera suddenly moves"). The camera now samples the line
    // past the fork corner as a blend of both branches (CameraParentRotator.Fork315.cs): the other branch's point at the
    // same global s is found here. Branch legs are laid in step with equal cube counts, so the main branch's s maps leg
    // by leg (risers included) onto the other one.
    int fcmFrame = -1;
    bool fcmOk;
    float fcmS0;                                            // s of the approach leg's last cube (the fork corner)
    readonly List<float> fcmS = new List<float>();          // s of each other-branch vertex (start, end per leg)
    readonly List<Vector3> fcmP = new List<Vector3>();      // the vertices: the approach's end, then A_j start / end

    void BuildForkCentreMap()
    {
        if (fcmFrame == Time.frameCount) return;
        fcmFrame = Time.frameCount;
        fcmOk = false;
        fcmS.Clear(); fcmP.Clear();
        if (forkStage == ForkStage.None || forkApproach == null || forkMain.Count == 0 || forkOther.Count == 0) return;
        BuildCentreLine();
        if (!CentreLegRange(forkApproach.serial, out _, out float sA)) return;
        fcmS0 = sA;
        fcmS.Add(sA); fcmP.Add(forkApproach.endPosition);
        for (int j = 0; j < forkMain.Count && j < forkOther.Count; j++)
        {
            Segment a = forkOther[j];
            if (a.cubes.Count == 0 || !CentreLegRange(forkMain[j].serial, out float s0, out float s1)) break;
            fcmS.Add(s0); fcmP.Add(a.startPosition);
            if (s1 > s0 + 1e-3f) { fcmS.Add(s1); fcmP.Add(a.endPosition); }
        }
        fcmOk = fcmS.Count >= 2;
    }

    /// <summary>
    /// Camera rail sample at global centre-line s: past a waiting fork's corner, the main branch's point blended toward the
    /// other branch's point at the same s by wOther (0 = main as laid, 0.5 = between both ways, 1 = the other branch). Before
    /// the corner, without a waiting fork, and in every other scene: CentrePointAt(s).
    /// </summary>
    public Vector3 ForkCentrePointAt315(float s, float wOther)
    {
        Vector3 main = CentrePointAt(s);
        if (wOther <= 0.0001f || forkStage == ForkStage.None) return main;
        BuildForkCentreMap();
        if (!fcmOk || s <= fcmS0) return main;
        int n = fcmS.Count;
        Vector3 other;
        if (s >= fcmS[n - 1]) other = fcmP[n - 1] + (main - CentrePointAt(fcmS[n - 1]));   // past the other branch's laid end: keep the offset
        else
        {
            int k = 1;
            while (k < n - 1 && fcmS[k] < s) k++;
            float a = fcmS[k - 1], b = fcmS[k];
            other = Vector3.Lerp(fcmP[k - 1], fcmP[k], b > a ? Mathf.Clamp01((s - a) / (b - a)) : 1f);
        }
        return Vector3.LerpUnclamped(main, other, wOther);
    }

    static string DirName(Vector3 d) =>
        d.y > 0.9f ? "up" : d.y < -0.9f ? "down" : d.x > 0.9f ? "+x" : d.x < -0.9f ? "-x" : d.z > 0.9f ? "+z" : "-z";

    static string LegLengths(List<Segment> legs)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < legs.Count; i++) { if (i > 0) sb.Append(','); sb.Append(legs[i].cubes.Count); }
        return sb.ToString();
    }
}
