using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ONE-SIDE SECTIONS (MainScene prop camera 3.12 - on only where obstacleDesigns312 is on, the 3.12 flag).
/// The fourth special next to boost (fast), slow motion and obstacle legs: a run of SHORT legs where every new leg needs
/// exactly ONE tap and always on the SAME side of the screen - LEFT, LEFT, LEFT ... or RIGHT, RIGHT, RIGHT ...
///
/// How: the runner lands on the face looking back along the previous leg. One roll from there (raw -1 = LEFT tap in 3.12,
/// whose controls are runner-relative) lands on the face whose normal is that face rotated about the leg - so the next
/// leg's direction is exactly that normal. Chaining it gives a diagonal staircase (two flat legs and one vertical, the
/// flat headings never reversing), which can never run into itself; SlowMoFits still checks every cell against the
/// old track. Then one ordinary-length exit leg.
///
/// Difficulty (DifficultyProfile): every short leg lasts MinLegSeconds(1 tap, that leg) x oneSideTimeScale - just above
/// the human floor, below the ordinary duration range - so it is a little harder, never unfair. Starts at level 2 or 3
/// (rolled per run), one section per level after that, growing oneSideLegsPerLevel legs per level (capped).
/// </summary>
public partial class DynamicPathGenerator
{
    public partial class Segment
    {
        public bool oneSide;        // a leg of a one-side section (short legs and exit)
        public int oneSideTap;      // -1 left, +1 right
    }

    [Header("One-Side Sections (3.12) - same tap side on every short leg")]
    [Tooltip("3.12 (needs obstacleDesigns312): runs of short legs that all need one tap on the same side.")]
    public bool oneSideSections = true;
    [Tooltip("First level (1 = Start) is rolled per run between these two.")]
    public Vector2Int oneSideStartLevels = new Vector2Int(2, 3);
    // Short legs in a section: 7-10, random, never more (a full level drops the section rather than shrink it below 7).
    const int OneSideMinLegs = 7, OneSideMaxLegs = 10;
    [Tooltip("Short-leg duration = 1-tap floor x this (x at the first level, y by level 10). >1 keeps it human playable.")]
    public Vector2 oneSideTimeScale = new Vector2(1.22f, 1.10f);
    [Tooltip("Endless run: legs between two sections.")]
    public Vector2Int oneSideEndlessEvery = new Vector2Int(35, 50);
    public bool logOneSide = false;

    const int SpecialOneSide = 3;

    bool OneSideOn => oneSideSections && obstacleDesigns312;
    public bool OneSideActive => oneSidePlanIndex < oneSidePlanDirs.Count;

    System.Random oneSideRng;
    readonly List<Vector3> oneSidePlanDirs = new List<Vector3>();
    readonly List<int> oneSidePlanLengths = new List<int>();
    int oneSidePlanIndex, oneSideStartLevel = 3, oneSideEndSerial = -100, oneSideEndlessAt = -1, oneSideEndlessCount;
    int oneSideLaidLeg, oneSidePlanTap, oneSideSectionLegs;
    int oneSideExitSerial = -1;     // the section's exit leg (its end turn switches side)
    Vector3 oneSideExitBefore;      // the leg before it (the runner lands on the face looking back along it)

    [Tooltip("The exit leg (where the side switches) lasts at least a half turn's floor x this.")]
    [Range(1f, 2f)] public float oneSideExitScale = 1.35f;

    /// <summary>
    /// The turn at the end of the exit leg must not be one more tap on the same side: that would just stretch the
    /// section. Removes it when any other turn is possible (ChooseDirection, after the time filter).
    /// </summary>
    void BreakOneSide(List<Vector3> possible, Segment fitFor)
    {
        if (!OneSideOn || fitFor == null || fitFor.serial != oneSideExitSerial || !fitFor.oneSide || possible.Count < 2) return;
        Vector3 same = OneRollNext(oneSideExitBefore, fitFor.direction, fitFor.oneSideTap);
        if (!possible.Exists(d => Vector3.Dot(d, same) < 0.9f)) return;
        possible.RemoveAll(d => Vector3.Dot(d, same) > 0.9f);
    }

    /// <summary>Specials plan (3.11/3.12): shortens a one-side section by one leg, down to 7. False when it cannot.</summary>
    bool ShrinkOneSide(List<SpecialSlot> items)
    {
        foreach (var s in items)
            if (s.kind == SpecialOneSide && s.legs > OneSideMinLegs) { s.legs--; return true; }
        return false;
    }

    void ResetOneSide()
    {
        oneSideRng ??= new System.Random();
        oneSidePlanDirs.Clear();
        oneSidePlanLengths.Clear();
        oneSidePlanIndex = 0;
        oneSideEndSerial = -100;
        oneSideEndlessAt = -1;
        oneSideEndlessCount = 0;
        oneSideStartLevel = RollRange(oneSideRng, oneSideStartLevels);   // level 2 or 3, random per run
    }

    int RollOneSideLegs(int level)
    {
        oneSideRng ??= new System.Random();
        return oneSideRng.Next(OneSideMinLegs, OneSideMaxLegs + 1);   // 7-10, every level (shorter legs per level do the ramp)
    }

    /// <summary>3.11/3.12 specials plan: this level's one-side section (none before the rolled start level).</summary>
    void AddOneSideSpecials(List<SpecialSlot> items, int level)
    {
        if (!OneSideOn || level < oneSideStartLevel) return;
        items.Add(new SpecialSlot { kind = SpecialOneSide, legs = RollOneSideLegs(level) });
    }

    /// <summary>Called by AppendSegment (after slow motion, before boosts) for every leg after the first.</summary>
    bool TakeOneSideLeg(Vector3 prevDir, out Vector3 dir, out int len)
    {
        dir = Vector3.zero; len = 0;
        if (!OneSideOn || tutorialActive || difficultyProfile == null || !TB) return false;
        oneSideRng ??= new System.Random();

        if (!OneSideActive && RotateActive312) return false;   // 3.12: a twist section stays in a row
        if (!OneSideActive)
        {
            int level = RealCycle + 1, legs = 0;   // real level (start-level A/B)
            if (SpecialsOn) { if (!SpecialDue(SpecialOneSide, out legs)) return false; }
            else if (endlessLevel > 0)
            {
                if (oneSideEndlessAt < 0) oneSideEndlessAt = segmentSerial + RollRange(oneSideRng, oneSideEndlessEvery);
                if (segmentSerial < oneSideEndlessAt) return false;
                level = Mathf.Min(10, oneSideStartLevel + oneSideEndlessCount);
                legs = RollOneSideLegs(level);
            }
            else return false;

            if (portalHold || portalExitPending) return false;
            if (boostPlanIndex < boostPlanDirs.Count || slowMoPlanIndex < slowMoPlanDirs.Count) return false;
            if (slowMoSections && segmentSerial < slowMoEndSerial + 4) return false;   // 2026-12-11: 4 legs clear after a slow-motion section (as obstacle legs keep)
            if (Mathf.Abs(prevDir.y) > 0.9f) return false;
            if (segmentSerial < lastHeavyEndSerial + 4) return false;
            for (int i = allSegments.Count - 1; i >= 0 && i >= allSegments.Count - 4; i--)
                if (allSegments[i].portalRole == 3) return false;
            if (SpecialsOn)
            {
                // A late start never eats into the next planned special or the level's finale.
                int pos = segmentSerial - cycleStartSerial, limit = int.MaxValue;
                foreach (SpecialSlot s in specialSlots)
                    if (s != pendingSpecial && !s.done && s.at > pos) limit = Mathf.Min(limit, s.at - pos - 2);
                LevelSpec311 L = L311;
                if (L != null) limit = Mathf.Min(limit, (L.signature == FinaleSignature311.Mild ? L.exhaleStart : L.finaleStart) - CyclePos(segmentSerial) - 3);
                legs = Mathf.Min(legs, limit);
                if (legs < OneSideMinLegs) { MarkSpecialDone(); return false; }
            }
            if (portalZones)
            {
                legs = Mathf.Min(legs, nextPortalSerial - segmentSerial - 9);
                if (legs < OneSideMinLegs) { if (SpecialsOn) MarkSpecialDone(); return false; }
            }
            if (!PlanOneSide(prevDir, legs, level)) return false;   // no room: the next leg tries again (until the slot slips)

            if (SpecialsOn) MarkSpecialDone();
            else { oneSideEndlessCount++; oneSideEndlessAt = -1; }
            if (logOneSide) Debug.Log($"[OneSide] level {level}: {oneSidePlanDirs.Count - 1} short legs, all {(oneSidePlanTap < 0 ? "LEFT" : "RIGHT")} ({string.Join(",", oneSidePlanLengths)}) from leg {segmentSerial}");
        }

        dir = oneSidePlanDirs[oneSidePlanIndex];
        len = oneSidePlanLengths[oneSidePlanIndex];
        if (Mathf.Abs(dir.y) < 0.9f) lastHorizontalDirection = dir;
        return true;
    }

    void OnOneSideLegTaken()
    {
        oneSideLaidLeg = oneSidePlanIndex;
        oneSidePlanIndex++;
        if (oneSidePlanIndex < oneSidePlanDirs.Count) return;
        oneSidePlanDirs.Clear();
        oneSidePlanLengths.Clear();
        oneSidePlanIndex = 0;
        oneSideEndSerial = segmentSerial;
        lastHeavyEndSerial = segmentSerial;
        breatherFrom = segmentSerial + 1;
        breatherUntil = segmentSerial + 3;
        if (!Waves) nextBoostSerial = Mathf.Max(nextBoostSerial, segmentSerial + 4);
    }

    static Vector3 SnapAxisOneSide(Vector3 v)
    {
        Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        if (a.x >= a.y && a.x >= a.z) return new Vector3(Mathf.Sign(v.x), 0f, 0f);
        if (a.y >= a.z) return new Vector3(0f, Mathf.Sign(v.y), 0f);
        return new Vector3(0f, 0f, Mathf.Sign(v.z));
    }

    // The direction after leg `cur` (entered from leg `before`) that one roll of `raw` reaches - the runner's own maths
    // (CubeRailRunner.ChangeSide: normal rotated -90 x raw about the heading; 3.12 maps a LEFT tap to raw -1).
    static Vector3 OneRollNext(Vector3 before, Vector3 cur, int raw) =>
        SnapAxisOneSide(Quaternion.AngleAxis(-90f * raw, cur) * -before);

    bool PlanOneSide(Vector3 prevDir, int tiny, int level)
    {
        DifficultyProfile P = difficultyProfile;
        float d = Mathf.Clamp01((level - oneSideStartLevel) / Mathf.Max(1f, 10f - oneSideStartLevel));
        float timeScale = Mathf.Max(1.02f, Mathf.Lerp(oneSideTimeScale.x, oneSideTimeScale.y, d));
        Segment last = allSegments.Count > 0 ? allSegments[allSegments.Count - 1] : null;

        int firstTap = oneSideRng.Next(0, 2) == 0 ? -1 : 1;
        for (int t = 0; t < 2; t++)
        {
            int tap = t == 0 ? firstTap : -firstTap;
            var starts = new List<Vector3>();
            foreach (Vector3 s in AxisDirs)
            {
                if (!Perpendicular(s, prevDir)) continue;
                if (!IsVertical(s) && lastHorizontalDirection.sqrMagnitude > 0.01f && Vector3.Dot(s, lastHorizontalDirection) < -0.9f) continue;
                if (last != null && last.landingSide >= 0 && !TurnFits(last, s, true)) continue;   // the leg before keeps its floor
                starts.Add(s);
            }
            for (int i = starts.Count - 1; i > 0; i--) { int j = oneSideRng.Next(0, i + 1); (starts[i], starts[j]) = (starts[j], starts[i]); }

            foreach (Vector3 s0 in starts)
            {
                // tiny short legs + the exit; the exit runs flat (at most one in three chain legs is vertical).
                int n = Mathf.Clamp(tiny, OneSideMinLegs, OneSideMaxLegs);
                var chain = new List<Vector3> { s0 };
                Vector3 before = prevDir;
                while (chain.Count < n + 2) { Vector3 nx = OneRollNext(before, chain[chain.Count - 1], tap); before = chain[chain.Count - 1]; chain.Add(nx); }
                if (IsVertical(chain[n])) n = n < OneSideMaxLegs ? n + 1 : n - 1;   // the exit runs flat; stay inside 7-10
                if (n < OneSideMinLegs || n > OneSideMaxLegs) continue;
                // Every short leg's own turn is the same tap - flat headings may not reverse (camera rule).
                bool ok = true;
                Vector3 flat = lastHorizontalDirection;
                for (int k = 0; k <= n && ok; k++)
                {
                    if (!IsVertical(chain[k]))
                    {
                        if (flat.sqrMagnitude > 0.01f && Vector3.Dot(chain[k], flat) < -0.9f) ok = false;
                        flat = chain[k];
                    }
                }
                if (!ok) continue;

                var dirs = new Vector3[n + 1];
                var lengths = new int[n + 1];
                for (int k = 0; k < n; k++)
                {
                    dirs[k] = chain[k];
                    int serial = segmentSerial + k;
                    float secs = P.MinLegSeconds(1, serial, false) * timeScale;
                    lengths[k] = Mathf.Max(4, CubesForSeconds(secs, LegSpeed(serial, false)));
                }
                dirs[n] = chain[n];
                // The exit leg is where the player finally SWITCHES side (BreakOneSide): a long leg - the top of the
                // ordinary range and never under a half turn's floor x oneSideExitScale - so the change is readable.
                int exitSerial = segmentSerial + n;
                Vector2Int ordinary = GetSegmentLengthRange(exitSerial);
                float exitSecs = P.MinLegSeconds(2, exitSerial, false) * oneSideExitScale;
                lengths[n] = Mathf.Max(ordinary.y, CubesForSeconds(exitSecs, LegSpeed(exitSerial, false)));
                if (!SlowMoFits(prevDir, dirs, lengths)) continue;

                oneSidePlanDirs.Clear();
                oneSidePlanLengths.Clear();
                oneSidePlanDirs.AddRange(dirs);
                oneSidePlanLengths.AddRange(lengths);
                oneSidePlanIndex = 0;
                oneSidePlanTap = tap;
                oneSideSectionLegs = dirs.Length;
                oneSideExitSerial = exitSerial;
                oneSideExitBefore = dirs[n - 1];
                return true;
            }
        }
        return false;
    }
}
