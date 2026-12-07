using UnityEngine;

/// <summary>
/// 3.15 camera mode K support (scene MainScene prop camera 3.15 only; inert everywhere else):
///   - LevelIndexOfLeg315: the level (0-based position in the line-up) a leg belongs to, endless runs included, for
///     CameraParentRotator.ModeK315 (K only helps from the level after the Spice Route; on EASY from Blossom Vale).
///   - the leg cap: from legCapFromLevel315 on (on EASY from legCapEasyFromLevel315), the longest ORDINARY legs are rolled
///     no longer than legCapUnits315 world units, so a corner shows as the runner lands more often. Only the top of the
///     rolled range is trimmed (TimeBudgetRange): the speed is untouched (the game stays as fast) and MinLegSeconds (the
///     human floor) still wins, as do door runways, obstacle legs and boosts (they are not rolled here).
/// </summary>
public partial class DynamicPathGenerator
{
    [Header("3.15 leg cap (camera mode K)")]
    [Tooltip("3.15 only: first level (1-based position; 11 = Lantern Peaks, after the Spice Route) whose longest ordinary legs are capped. 0 = off.")]
    public int legCapFromLevel315 = 11;
    [Tooltip("3.15 only, EASY only: first level whose longest ordinary legs are capped (6 = Blossom Vale). 0 = off.")]
    public int legCapEasyFromLevel315 = 6;
    [Tooltip("3.15 only: world units the longest rolled ordinary leg may run on those levels.")]
    public float legCapUnits315 = 40f;

    [Tooltip("3.15 only, the same levels as the leg cap: most cubes a MIDDLE leg of a zig-zag boost may have (the double-tap legs; the long run-in and exit legs keep theirs). 0 = off. User 2026-12-05, fast mode: a mixture of this cap and camera K's turn before the zig-zag (CameraModeKProfile 3b). Late boosts laid 35-36 cubes at ~43 u/s.")]
    public int boostLegCapCubes315 = 30;
    [Tooltip("3.15 only: the boost cap never makes a double-tap leg shorter than the runner crosses in this many seconds at the boost's fastest speed (Ultra ~43 u/s: 31 cubes, so Ultra keeps a little more than Hard).")]
    public float boostCapMinSeconds315 = 0.68f;

    /// <summary>PlanBoost (after the floors): trims the middle legs of a boost on the K levels to boostLegCapCubes315,
    /// never under boostCapMinSeconds315 at the boost's fastest speed. Never lengthens a leg.</summary>
    int boostCapId315 = -1, boostCapCubes315;
    void CapBoost315(int[] lengths)
    {
        int count = lengths.Length;
        if (boostLegCapCubes315 <= 0 || count < 3 || LegCapCubes315(segmentSerial) == int.MaxValue) return;
        float vmax = 0f;
        for (int i = 0; i < count; i++) vmax = Mathf.Max(vmax, LegSpeed(segmentSerial + i, true));
        int cap = Mathf.Max(boostLegCapCubes315, boostCapMinSeconds315 > 0f ? CubesForSeconds(boostCapMinSeconds315, vmax) : 2);
        bool any = false;
        for (int i = 1; i < count - 1; i++) if (lengths[i] > cap) { lengths[i] = cap; any = true; }
        // the boost this plan becomes if it fits (PlanBoost counts it after the fit; a plan that does not fit is planned
        // again on the next leg and overwrites this)
        boostCapId315 = any ? boostSerialCounter + 1 : -1;
        boostCapCubes315 = cap;
        if (any && logBoosts) Debug.Log($"[Boost 3.15] middle legs capped at {cap} cubes (v {vmax:0.0} u/s, {SecondsForCubes(cap, vmax):0.00} s a double tap)");
    }

    /// <summary>ValidateLeg: the floor of a double-tap leg the boost cap laid is boostCapMinSeconds315 (the user's choice for
    /// fast mode, 12-05: ~0.7 s a double tap on Ultra, with camera K turning the zig-zag up the screen), not the profile's
    /// boost floor (~0.78 s on the late levels) - else the floor repair slowed the runner to ~88% on every capped leg
    /// (measured 12-05: fast mode slower, and a speed step at each leg). Any other leg: `need` unchanged.</summary>
    float BoostCapFloor315(Segment s, float need)
    {
        if (boostCapMinSeconds315 <= 0f || s == null || !s.boost || s.portalRole != 0 || s.boostLeg < 1) return need;
        // a leg of the boost the cap trimmed (sized at that boost's fastest speed), no longer than the cap
        return s.boostId == boostCapId315 && s.cubes.Count <= boostCapCubes315 ? Mathf.Min(need, boostCapMinSeconds315) : need;
    }

    /// <summary>Level (0-based position) of leg `serial`: portals laid before it. Endless runs stay on their level.</summary>
    public int LevelIndexOfLeg315(int serial)
    {
        int level = 0, end = CheckpointLeg(1);
        for (int k = 1; k < 64 && serial >= end; k++) { level = k; end = CheckpointLeg(k + 1); }
        return level;
    }

    /// <summary>TimeBudgetRange: most cubes a rolled leg may have (int.MaxValue = no cap).</summary>
    int LegCapCubes315(int leg)
    {
        if (legCapUnits315 <= 0f || !Scene315.Active || tutorialActive) return int.MaxValue;
        int level = LevelIndexOfLeg315(leg) + 1;
        bool late = legCapFromLevel315 > 0 && level >= legCapFromLevel315;
        bool easy = legCapEasyFromLevel315 > 0 && level >= legCapEasyFromLevel315 && DifficultySettings312.Mode == DifficultyMode312.Easy;
        if (!late && !easy) return int.MaxValue;
        return Mathf.Max(2, Mathf.FloorToInt(legCapUnits315 / Mathf.Max(0.01f, cubeSize) + 1.1f));
    }
}
