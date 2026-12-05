using UnityEngine;

/// <summary>
/// START-LEVEL A/B, the generator's side (StartLevelAB.cs has the whole picture). In group B the 3.15 generator's
/// difficulty profile is a run-time copy with levelShift 1: the level at position k is REAL level k + 1 (level 1 is
/// skipped). The profile answers every per-level number for the real level itself; here, the rules the generator keeps
/// about WHICH level it is (level 1's teaching, "from level N" rules, the obstacle design rows) read RealCycle /
/// RealLevelShift instead of the position. Group A and every other scene: RealLevelShift 0, nothing changes.
/// </summary>
public partial class DynamicPathGenerator
{
    /// <summary>Start-level A/B group B (3.15): the levels of this path are real level (position + RealLevelShift);
    /// the profile's levelShift. 0 everywhere else.</summary>
    public int RealLevelShift => difficultyProfile is Scene310DifficultyProfile p ? p.levelShift : 0;

    /// <summary>The REAL level index (0 = level 1) of the level being laid. For rules about which level it is; the
    /// profile calls keep cycleIndex (the profile shifts by itself).</summary>
    int RealCycle => cycleIndex + RealLevelShift;

    /// <summary>This path began with the first-run lessons (set for each new path by GenerateNewPath).</summary>
    bool lessonsPathAB;

    /// <summary>Lesson legs of a first-run path (the 3.13 coach's legs 0-9; "YOU'RE READY" at leg 10).</summary>
    const int LessonLegsAB = 10;

    void MarkNewPathAB() => lessonsPathAB = tutorialActive && checkpointStartPortal <= 0;

    /// <summary>Group B, the first level of a first-run path: real level 2 is laid from leg 0 and the lessons take its
    /// first legs (as they take level 1's in group A), so its specials go in the room after them (2 legs clear of the
    /// hand-over). The level plan's own trim drops what no longer fits. Every other level / group: `from` unchanged.</summary>
    int LessonsRoomFromAB(int from) =>
        RealLevelShift > 0 && lessonsPathAB && cycleIndex == 0 ? Mathf.Max(from, LessonLegsAB + 2) : from;

    /// <summary>Group B: no fork in the lesson legs, nor in the forkAfterLeg legs after the hand-over (a level start).</summary>
    bool ForkTooSoonAB(Segment seg) => RealLevelShift > 0 && lessonsPathAB && seg.serial < LessonLegsAB + forkAfterLeg;
}
