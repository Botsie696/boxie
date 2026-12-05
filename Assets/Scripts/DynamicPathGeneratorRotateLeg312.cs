using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3.12 ONLY (on where obstacleDesigns312 is on, numbers in Scene311DifficultyProfile "3.12 twist legs / obstacle chains").
///
/// TWIST LEGS - the fifth special next to boost (fast), slow motion, obstacle legs and one-side:
///   - as soon as the runner is on a twist leg, at a random point inside its first 25%, the WHOLE leg turns 90 degrees
///     about its own long axis (RotatingLegFX312 plays it) and carries the runner onto the neighbouring face, so the
///     tap the player had lined up for the turn at the end is no longer the right one;
///   - the cubes are symmetric about that axis, so only the VISUALS turn: the gameplay cubes, colliders and every face
///     index the generator knows stay exactly as they were; the runner's face index moves by one (CubeRailRunner.CarryRoll);
///   - a twist leg is laid long enough that, after the twist and a reaction beat, the slowest case (a half turn) still
///     fits at its speed: MinLegSeconds(2, leg) x rotateTimeScale + twist + react, over the 75%+ of the leg that is left;
///   - a SECTION is 4-5 twist legs in a row (from rotateFromLevel); from rotateSinglesFromLevel single twist legs are
///     mixed in as well, a limited number per level (both placed by the specials plan, never on top of another special);
///   - nothing that sits on a face is put on a twist leg (pyramids, gates, bridges, decoys, coins, power-ups).
///
/// OBSTACLE CHAINS - from obstacleChainFromLevel an obstacle leg may run straight into a SECOND obstacle leg that turns
/// left or right (flat only, never up or down); each keeps its own lead / tail, so the turn between them is fair.
/// </summary>
public partial class DynamicPathGenerator
{
    public partial class Segment
    {
        public bool rotate312;        // a twist leg
        public int rotateDir312;      // carry direction (+1 / -1, raw runner roll)
        public float rotateAt312;     // share of the leg the runner reaches when the twist starts (0.05 - 0.25)
        [System.NonSerialized] public bool rotateDone312;   // the twist has played (a revive clears it)
        public bool obstacleChain312; // second obstacle leg of a chain
    }

    [Header("Twist Legs (3.12) - numbers in the Scene311DifficultyProfile")]
    [Tooltip("3.12 (needs obstacleDesigns312): legs that turn 90 degrees about their axis once the runner is on them.")]
    public bool twistLegs312 = true;
    [Tooltip("3.12 (needs obstacleDesigns312): from the profile's level an obstacle leg may continue into a second one that turns.")]
    public bool obstacleChains312 = true;
    [Tooltip("3.12 (needs obstacleDesigns312): spend the run's close-call diamonds to revive at the start of the leg (Revive312).")]
    public bool reviveWithDiamonds312 = true;
    public bool logTwist312 = false;

    const int SpecialRotate = 4;

    Scene311DifficultyProfile P312 => difficultyProfile as Scene311DifficultyProfile;
    bool TwistOn => twistLegs312 && obstacleDesigns312 && P312 != null && !obstacleTestMode;
    bool ChainOn => obstacleChains312 && obstacleDesigns312 && P312 != null && !obstacleTestMode;

    /// <summary>A twist section is being laid: no other special may start until it is done (it stays in a row).</summary>
    bool RotateActive312 => rotateLegsLeft > 0;

    System.Random rotateRng;
    int rotateLegsLeft, rotateEndlessAt = -1, rotateEndlessCount;
    bool obstacleChainNext;     // the leg about to be laid continues the obstacle leg before it
    bool obstacleChainLaying;   // TakeObstacleLeg just handed back the second leg of a chain

    void ResetRotate312()
    {
        rotateRng ??= new System.Random();
        rotateLegsLeft = 0;
        rotateEndlessAt = -1;
        rotateEndlessCount = 0;
        obstacleChainNext = false;
        if (TwistOn && GetComponent<RotatingLegFX312>() == null) gameObject.AddComponent<RotatingLegFX312>().gen = this;
        if (obstacleDesigns312 && P312 != null && reviveWithDiamonds312 && GetComponent<Revive312>() == null) gameObject.AddComponent<Revive312>().gen = this;
    }

    float TwistRamp(int level)
    {
        var P = P312;
        return Mathf.Clamp01((level - P.rotateFromLevel) / Mathf.Max(1f, 10f - P.rotateFromLevel));
    }

    /// <summary>Specials plan (3.11/3.12): this level's twist section and single twist legs.</summary>
    void AddRotateSpecials312(List<SpecialSlot> items, int level)
    {
        if (!TwistOn) return;
        var P = P312;
        rotateRng ??= new System.Random();
        if (level >= P.rotateFromLevel)
            items.Add(new SpecialSlot { kind = SpecialRotate, legs = RollRange(rotateRng, P.rotateSectionLegs) });
        if (level >= P.rotateSinglesFromLevel)
        {
            Vector2Int r = P.rotateSinglesPerLevel;
            int extra = (level - P.rotateSinglesFromLevel) / Mathf.Max(1, P.rotateSinglesGrowEvery);
            int n = Mathf.Min(P.rotateSinglesMax, RollRange(rotateRng, r) + extra);
            for (int i = 0; i < n; i++) items.Add(new SpecialSlot { kind = SpecialRotate, legs = 1 });
        }
    }

    /// <summary>Specials plan: drops one single twist leg while more than `keep` are planned. False when it cannot.</summary>
    bool DropRotateSingle312(List<SpecialSlot> items, int keep)
    {
        int n = 0;
        foreach (var s in items) if (s.kind == SpecialRotate && s.legs == 1) n++;
        if (n <= keep) return false;
        items.RemoveAt(items.FindLastIndex(s => s.kind == SpecialRotate && s.legs == 1));
        return true;
    }

    /// <summary>Specials plan: a full level drops twist singles first, then the section. False when none is left.</summary>
    bool DropRotate312(List<SpecialSlot> items, bool sectionToo)
    {
        int i = items.FindLastIndex(s => s.kind == SpecialRotate && s.legs == 1);
        if (i < 0 && sectionToo) i = items.FindLastIndex(s => s.kind == SpecialRotate);
        if (i < 0) return false;
        items.RemoveAt(i);
        return true;
    }

    /// <summary>
    /// Called for an ORDINARY leg about to be laid (AppendSegment). True = make it a twist leg; segLen is raised to the
    /// twist floor and the carry direction / trigger point are drawn.
    /// </summary>
    bool TakeRotateLeg312(ref int segLen, out int dir, out float at)
    {
        dir = 0; at = 0f;
        if (!TwistOn || tutorialActive || !TB) return false;
        rotateRng ??= new System.Random();
        if (rotateLegsLeft <= 0)
        {
            int legs;
            if (SpecialsOn) { if (!SpecialDue(SpecialRotate, out legs)) return false; }
            else if (endlessLevel > 0)
            {
                if (rotateEndlessAt < 0) rotateEndlessAt = segmentSerial + RollRange(rotateRng, P312.rotateEndlessEvery);
                if (segmentSerial < rotateEndlessAt) return false;
                legs = RollRange(rotateRng, P312.rotateSectionLegs);
            }
            else return false;

            if (portalHold || portalExitPending || OneSideActive || boostPlanIndex < boostPlanDirs.Count || slowMoPlanIndex < slowMoPlanDirs.Count)
                return false;   // the slot waits (until its window slips by)
            if (segmentSerial < lastHeavyEndSerial + 2) return false;
            if (portalZones) legs = Mathf.Min(legs, nextPortalSerial - segmentSerial - 3);
            if (legs < 1) { if (SpecialsOn) MarkSpecialDone(); return false; }
            if (SpecialsOn) MarkSpecialDone();
            else { rotateEndlessAt = -1; rotateEndlessCount++; }
            rotateLegsLeft = legs;
            if (logTwist312) Debug.Log($"[Twist312] level {cycleIndex + 1}: {legs} twist leg(s) from leg {segmentSerial}");
        }

        int level = endlessLevel > 0 ? Mathf.Min(10, P312.rotateFromLevel + rotateEndlessCount) : RealCycle + 1;   // real level (start-level A/B)
        var P = P312;
        at = Mathf.Lerp(Mathf.Min(P.rotateTriggerWindow.x, P.rotateTriggerWindow.y), Mathf.Max(P.rotateTriggerWindow.x, P.rotateTriggerWindow.y),
                        (float)rotateRng.NextDouble());
        dir = rotateRng.Next(0, 2) == 0 ? -1 : 1;
        segLen = Mathf.Max(segLen, TwistLegCubes312(segmentSerial, at, level));
        return true;
    }

    /// <summary>The fewest cubes a twist leg needs: after the twist (at share `at`) a half turn's floor x the level's
    /// scale, plus the twist itself and a reaction beat, at the leg's own speed.</summary>
    int TwistLegCubes312(int serial, float at, int level)
    {
        var P = P312;
        float scale = Mathf.Lerp(P.rotateTimeScale.x, P.rotateTimeScale.y, TwistRamp(level));
        float after = difficultyProfile.MinLegSeconds(2, serial, false) * Mathf.Max(1f, scale) + P.rotateTwistSeconds + P.rotateReactSeconds;
        float total = after / Mathf.Max(0.5f, 1f - at);
        return Mathf.Max(5, CubesForSeconds(total, LegSpeed(serial, false)) + 1);
    }

    /// <summary>A twist leg was laid (or the section's slot passed this leg): one leg of the section used.</summary>
    void OnRotateLegLaid312()
    {
        if (rotateLegsLeft > 0) rotateLegsLeft--;
        if (rotateLegsLeft == 0) lastHeavyEndSerial = Mathf.Max(lastHeavyEndSerial, segmentSerial);
    }

    /// <summary>Nothing that sits on a face goes on a twist leg (its visuals turn, a face object would be left behind).</summary>
    static bool NoFaceItems312(Segment s) => s != null && s.rotate312;

    // ------------------------------------------------------------------ obstacle chains

    /// <summary>After an obstacle leg is laid: does the next leg continue it (level >= the profile's, rolled)?</summary>
    void RollObstacleChain312(Segment seg)
    {
        if (ChainPreRolled315(seg)) return;   // 3.15: rolled before the leg was laid (its tail made room for the camera)
        obstacleChainNext = ChainRoll312(seg.obstacleChain312);
        if (obstacleChainNext && logObstacleLegs) Debug.Log($"[ObstacleLeg312] leg {seg.serial} continues into a second obstacle leg");
    }

    /// <summary>The chain roll itself: true = the next leg continues this obstacle leg (never after a chain's second leg).</summary>
    bool ChainRoll312(bool isChainLeg)
    {
        if (!ChainOn || isChainLeg) return false;
        var P = P312;
        int level = endlessLevel > 0 ? 10 : RealCycle + 1;   // real level (start-level A/B)
        if (level < P.obstacleChainFromLevel) return false;
        if (portalZones && segmentSerial + 6 >= nextPortalSerial) return false;   // the pair must end well before a door
        float d = Mathf.Clamp01((level - P.obstacleChainFromLevel) / Mathf.Max(1f, 10f - P.obstacleChainFromLevel));
        float chance = Mathf.Lerp(P.obstacleChainChance.x, P.obstacleChainChance.y, d);
        obstacleLegRng ??= new System.Random();
        return obstacleLegRng.NextDouble() < chance;
    }

    /// <summary>True when the leg about to be laid is the second leg of an obstacle chain (TakeObstacleLeg skips its plan checks).</summary>
    bool ChainDue312(Vector3 prevDir)
    {
        if (!obstacleChainNext) return false;
        obstacleChainNext = false;
        Segment last = allSegments.Count > 0 ? allSegments[allSegments.Count - 1] : null;
        if (last == null || last.portalRole != 3 || Mathf.Abs(prevDir.y) > 0.9f) return false;
        if (portalHold || portalExitPending) return false;
        return true;
    }
}
