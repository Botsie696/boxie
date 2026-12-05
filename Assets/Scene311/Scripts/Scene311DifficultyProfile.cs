using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// SCENE 3.11 DIFFICULTY (production pass). A Scene310DifficultyProfile (portal schedule, per-level speed / T_human /
/// budget / decoys, endless identities - all as in 3.10) plus the 3.11 level SHAPE and the adaptive tier:
///
///   pos 0          the runway out of the door
///   1 .. R         release legs (R = releaseLegs + the tier's extra), no hazards
///   R+1 ..         hazard WAVES (2 for L1-3, 3 for L4-9): build -> peak -> 1-2 glide legs, a breather glide every
///                  10-12 legs, each later wave's peak +wavePeakStep budget
///   finale         the last finaleLegs before the exhale: peak budget +finalePeakAdd, T_human held at the level's END
///                  value, the level's signature pattern (FinaleSignature311)
///   2 exhale legs  cost <= 2, no specials
///   last leg       the runway into the door
///
/// After the last authored level (L9): FREEFALL, endless 60-leg cycles rotating the endlessIdentity levels, high score
/// only, adaptive OFF. Every number lives here (or in LevelExtra311); Adaptive311 carries the tier, applied only at run
/// start and at portals. Base (Average) T_human never drops under globalFloor1/2; the hardest tier never under
/// absoluteFloor1/2.
/// </summary>
[CreateAssetMenu(menuName = "Runner/Scene 3.11 Difficulty Profile", fileName = "Scene3_11_CheckpointDifficulty")]
public class Scene311DifficultyProfile : Scene310DifficultyProfile
{
    [Header("3.11 per-level extras (index-aligned with levels)")]
    public List<LevelExtra311> levels311 = new List<LevelExtra311>();

    [Header("3.11 level shape")]
    public int releaseLegs = 3;
    public int exhaleLegs = 2;
    [Tooltip("A breather glide about every this many legs inside a wave's build (10-12).")]
    public int glideEvery = 11;
    [Tooltip("Each later wave peaks this much higher (budget per leg).")]
    public float wavePeakStep = 0.2f;
    [Tooltip("The finale's budget per leg: the level's peak budget + this.")]
    public float finalePeakAdd = 0.3f;
    [Tooltip("Share of a wave (after its glides) that is PEAK.")]
    [Range(0.15f, 0.6f)] public float peakShare = 0.35f;
    [Tooltip("Short-leg bursts: leg durations x this.")]
    [Range(0.5f, 1f)] public float burstDurScale = 0.75f;
    public int burstLegs = 6;
    [Tooltip("Staircase finale (L2): leg durations x this.")]
    [Range(0.5f, 1f)] public float staircaseDurScale = 0.85f;
    [Tooltip("Decoy chance x this on decoy-rich finales (L4 gauntlet, L8 after the boost).")]
    public float decoyFinaleScale = 2.5f;
    [Tooltip("After a cap leg the next costs at most this (L1-6 / L7+).")]
    public Vector2Int costAfterCap = new Vector2Int(3, 4);
    public int costAfterCapFromLevel = 7;

    [Header("3.11 boosts")]
    [Tooltip("Legs of a classic boost at L2 (min, max); x boostGrowth per level after, capped at boostLegCap311.")]
    public Vector2 boostLegsL2 = new Vector2(5f, 6f);
    public float boostGrowth = 1.15f;
    public int boostLegCap311 = 14;
    [Tooltip("B2 long boosts are this many times as long.")]
    public float longBoost311 = 1.5f;
    [Tooltip("The newest unlocked boost mode takes this share; the older ones split the rest.")]
    [Range(0f, 1f)] public float newestModeShare = 0.4f;
    [Tooltip("B3 broken rhythm: each zig-zag leg gets up to this many extra cubes (so 5/7/5/6/7).")]
    public int brokenExtraCubes = 3;
    [Tooltip("B4 boost exit: the last boost leg lasts the 2-roll floor x this, then a 2-roll corner.")]
    public float exitLegFloorScale = 1.1f;

    [Header("3.11 spacing (legs)")]
    public int boostGap = 6;
    public int specialGap = 4;
    public int runwayGap = 8;
    [Tooltip("More obstacle runways per level (from level 2), on top of the level's own.")]
    public int extraRunways311 = 2;
    [Tooltip("More boosts (rush) per level, on top of the level's own (levels that have boosts).")]
    public int extraBoosts311 = 1;
    [Tooltip("Legs left between the last obstacle runway and the door (min, max).")]
    public Vector2Int closingLegsAfter311 = new Vector2Int(5, 7);

    [Header("3.12 level length (off in 3.11)")]
    [Tooltip("On: a finished obstacle runway counts obstacleLegWorth312 legs - on the score, and towards the door (each level is that much shorter in legs).")]
    public bool countObstacleLegs312 = false;
    [Min(1)] public int obstacleLegWorth312 = 5;
    [Tooltip("From this level on a level never needs more than levelLegCap312 legs (obstacle runways at their worth).")]
    public int levelCapFrom312 = 10;
    public int levelLegCap312 = 75;
    [Tooltip("3.12: level 1 (Start) never needs more than this many legs; the door to level 2 comes right after. 0 = off (the authored length, 40).")]
    public int firstLevelLegCap312 = 30;
    [Tooltip("3.15 only: level 1 cap used instead of firstLevelLegCap312 (the 3.15 game scene, and the menu of the 3.15 build).")]
    public int firstLevelLegCap315 = 21;

    [Header("3.15 level 1: gentler after the tutorial legs (production, 12-05; 3.15 game scene only)")]
    [Tooltip("Level 1 legs from this one on (0-based; the 3.15 tutorial plays legs 0-9) are eased as below, to its door. " +
             "Level 2 is untouched (its blend starts from level 1's eased end speed). 0 = off.")]
    public int firstLevelEaseFrom315 = 10;
    [Tooltip("Share of level 1's authored speed rise kept from that leg to the door (1 = as authored, 0 = held flat).")]
    [Range(0f, 1f)] public float firstLevelSpeedRise315 = 0.35f;
    [Tooltip("Reaction window + (s) on those legs.")]
    public float firstLevelTHumanAdd315 = 0.06f;
    [Tooltip("Leg seconds x on those legs (corners come less often).")]
    public float firstLevelDurScale315 = 1.1f;
    [Tooltip("Hazard budget x on those legs (the finale included).")]
    [Range(0.3f, 1f)] public float firstLevelBudget315 = 0.75f;
    [Tooltip("Rescue window + (s) on those legs (a late tap is saved a little more often).")]
    public float firstLevelRescueAdd315 = 0.02f;

    [Header("3.15 ease ranges: every ease together never goes past these (3.15 game scene only)")]
    [Tooltip("A leg's speed is never under this share of its designed speed (difficulty mode + stuck wall together). " +
             "D 0, the gentlest difficulty row, is 0.82: the wall may go a little under it, never further.")]
    [Range(0.6f, 1f)] public float easeMinSpeed315 = 0.78f;
    [Tooltip("A leg's seconds are never over this x its designed seconds (difficulty mode, learner, level 1, stuck wall " +
             "together). The difficulty modes alone stop at 1.4, so the level never gets longer than the gentlest mode allows.")]
    [Range(1f, 1.6f)] public float easeMaxDur315 = 1.4f;
    [Tooltip("The reaction window is never more than this (s) over the designed one (D 0 alone adds 0.14).")]
    public float easeMaxTHumanAdd315 = 0.16f;
    [Tooltip("The level 1 / stuck wall extras never take the rescue window past this (s); a level already above it keeps its own.")]
    public float easeMaxRescue315 = 0.15f;

    // the 3.15 game scene, or a menu (no game scene loaded) in the 3.15 build
    static bool Cap315 => Scene315.Active || (!UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("MainScene prop camera") && Scene315.InBuild);
    [Tooltip("From this level on, at most lateRunwaysMax312 obstacle runways per level.")]
    public int lateRunwaysFrom312 = 11;
    public int lateRunwaysMax312 = 2;

    [Header("3.12 late levels: leg reach (off in 3.11)")]
    [Tooltip("From this level on (1-based; 11 = Lantern Peaks) no leg runs further than its reach: speed x the leg's longest " +
             "seconds <= legReach312 x the level's reach scale. The SPEED comes down to fit, so the seconds per leg (the " +
             "difficulty) stay - in every difficulty mode. 0 = off. Levels before it are never touched.")]
    public int lateFromLevel312 = 0;
    [Tooltip("World units the longest leg may run (speed x its seconds). Spice Route's longest legs: ~29.")]
    public float legReach312 = 29.5f;
    [Tooltip("The speed never drops under this to fit the reach (the leg's seconds are trimmed instead).")]
    public float lateMinSpeed312 = 21f;
    [Tooltip("Per level from lateFromLevel312 (the last row carries on): x = reach scale (1 = Spice Route's longest legs), " +
             "y = pace (the leg seconds x this: under 1 = harder, quicker turns; over 1 = a breather).")]
    public Vector2[] lateLevels312 = new Vector2[0];

    [Header("3.11 slow motion")]
    [Tooltip("Most tiny legs in a finale slow-motion section (the finale has to hold the rest of the signature).")]
    public int finaleSlowMoCap = 14;

    // ---- 3.12 only (DynamicPathGeneratorRotateLeg312.cs / RotatingLegFX312 / Revive312); the 3.11 scene never reads them ----
    [Header("3.12 twist legs (the leg turns 90 deg about its axis under the runner)")]
    [Tooltip("First level (1 = Start) with a twist section.")]
    public int rotateFromLevel = 4;
    [Tooltip("Twist legs in a row in one section (min, max). One section per level from rotateFromLevel.")]
    public Vector2Int rotateSectionLegs = new Vector2Int(4, 5);
    [Tooltip("From this level single twist legs are mixed in too (anywhere in the waves, never touching another special).")]
    public int rotateSinglesFromLevel = 6;
    [Tooltip("Single twist legs per level at rotateSinglesFromLevel (min, max) ...")]
    public Vector2Int rotateSinglesPerLevel = new Vector2Int(1, 2);
    [Tooltip("... one more every this many levels ...")]
    public int rotateSinglesGrowEvery = 2;
    [Tooltip("... never more than this.")]
    public int rotateSinglesMax = 3;
    [Tooltip("The twist starts when the runner has run this share of the leg (random between the two: inside its first 25%).")]
    public Vector2 rotateTriggerWindow = new Vector2(0.06f, 0.25f);
    [Tooltip("Seconds the twist takes (wind-up, swing, settle), game time.")]
    [Range(0.2f, 1f)] public float rotateTwistSeconds = 0.42f;
    [Tooltip("Reaction beat after the twist, before the half-turn floor starts counting.")]
    [Range(0f, 0.6f)] public float rotateReactSeconds = 0.25f;
    [Tooltip("Time left after the twist = half-turn floor (MinLegSeconds(2), at the leg's speed) x this (x at rotateFromLevel, y by level 10).")]
    public Vector2 rotateTimeScale = new Vector2(1.3f, 1.12f);
    [Tooltip("Endless run: legs between two twist sections.")]
    public Vector2Int rotateEndlessEvery = new Vector2Int(30, 45);

    [Header("3.12 obstacle chains (an obstacle leg that continues into a second one, turning left or right)")]
    public int obstacleChainFromLevel = 5;
    [Tooltip("Chance an obstacle leg continues into a second one (x at obstacleChainFromLevel, y by level 10).")]
    public Vector2 obstacleChainChance = new Vector2(0.45f, 0.7f);

    [Header("3.12 revive (close-call diamonds)")]
    [Tooltip("Diamonds the first revive of a run costs.")]
    public int reviveCost = 50;
    [Tooltip("Each later revive in the same run costs this many times the one before.")]
    public float reviveCostGrowth = 2f;
    [Tooltip("Most revives in one run.")]
    public int reviveMaxPerRun = 1;
    [Tooltip("Seconds (real time) the revive offer stays up before the normal game over.")]
    public float reviveOfferSeconds = 4f;

    [Header("Freefall (after the last level)")]
    public Vector2 freefallTHuman1 = new Vector2(0.42f, 0.40f);
    public float freefallTHumanPerCycle = -0.005f;
    public float freefallRescue = 0.03f;
    public float freefallRescueReach = 1.5f;
    public int freefallWaves = 3;
    public int freefallFinale = 20;
    public int freefallBoosts = 2;
    public int freefallRunways = 2;
    public int freefallSlowMos = 1;
    [Tooltip("Freefall: one more runway station every this many cycles (max 10).")]
    public int freefallStationEvery = 2;

    [Header("T_human")]
    [Tooltip("2-roll T_human = 1-roll + this.")]
    public float twoRollAdd = 0.07f;
    [Tooltip("Hardest adaptive setting / freefall: never under these.")]
    public float absoluteFloor1 = 0.38f;
    public float absoluteFloor2 = 0.45f;
    [Tooltip("Weak-feature 2-roll corners: + this (the Below value).")]
    public float weakTwoRollAdd = 0.05f;

    [Header("Development")]
    [Tooltip("RunTelemetry + the per-corner recorder in development builds (never in release).")]
    public bool devTelemetry = true;

    // ---------------------------------------------------------------------- lookups

    readonly Dictionary<long, LevelSpec311> specs = new Dictionary<long, LevelSpec311>();

    bool IsFreefall(int k) { Identity(Mathf.Max(0, k), out int e); return e > 0; }

    LevelExtra311 Extra(int k, out int endlessCycle) => ExtraReal(Mathf.Max(0, k) + levelShift, out endlessCycle);

    /// <summary>The 3.11 extras of REAL level k (0 = level 1), whatever position it is played at (start-level A/B).</summary>
    LevelExtra311 ExtraReal(int k, out int endlessCycle)
    {
        LevelTuning310 t = IdentityReal(Mathf.Max(0, k), out endlessCycle);
        int idx = levels.IndexOf(t);
        if (levels311 == null || levels311.Count == 0) return new LevelExtra311();
        return levels311[Mathf.Clamp(idx, 0, levels311.Count - 1)];
    }

    /// <summary>The tier, unless this level is freefall (adaptive off there).</summary>
    /// 3.15: each level reads the numbers it was laid with to its door (Adaptive311.ModsForLevel); other scenes as before.
    TierMods311 ModsFor(int k) => IsFreefall(k) && !Adaptive311.AppliesInFreefall ? TierMods311.Average
        : Scene315.Active ? Adaptive311.ModsForLevel(k + 1) : Adaptive311.Mods;

    // ---------------------------------------------------------------------- overrides

    public override float SpeedForLeg(int leg)
    {
        if (TutorialPaceLeg(leg)) return tutorialPace.SpeedForLeg(leg);   // start-level A/B group B: the lessons' own pace
        float v = base.SpeedForLeg(leg);
        if (!HasLevels) return v;
        int k = LevelOf(leg);
        v = FirstLevelSpeed315(k, leg, v);   // the designed speed (level 1's eased ramp is part of the design in 3.15)
        TierMods311 m = ModsFor(k);
        return v * Mathf.Clamp(m.speed, 0.5f, 1.25f) * SpotSpeed315(m, k, leg - Door(k));
    }

    /// <summary>The stuck wall's speed x for a leg (1 = none), on top of the mode's speed. 3.15 range: mode x wall never
    /// under easeMinSpeed315 of the designed speed (a mode already slower than that gets no wall slow-down).</summary>
    float SpotSpeed315(TierMods311 m, int k, int pos)
    {
        float spot = Spot312(m, k, pos);
        if (spot <= 0f) return 1f;
        float mode = Mathf.Clamp(m.speed, 0.5f, 1.25f);
        float x = Mathf.Lerp(1f, Mathf.Clamp(m.spotSpeed, 0.7f, 1f), spot);
        return Mathf.Clamp(Mathf.Max(mode * x, easeMinSpeed315) / mode, x, 1f);
    }

    // ---------------------------------------------------------------------- 3.12 level 1 ease + stuck relief

    /// <summary>A leg's position in its level (0 = the first leg after the door), as the plan and the stuck relief read it.</summary>
    public int LevelPos312(int leg) => HasLevels && leg >= 0 ? leg - Door(LevelOf(leg)) : -1;

    /// <summary>The 3.15 level 1 ease is on (3.15 game scene only; other scenes lay level 1 as before). Never in start-level
    /// A/B group B: its first level is real level 2, played as level 2 (no level 1 rules).</summary>
    bool FirstLevelEaseOn315 => firstLevelEaseFrom315 > 0 && Scene315.Active && levelShift == 0;

    /// <summary>Level 1 from firstLevelEaseFrom315 on (the legs after the tutorial).</summary>
    bool FirstLevelEased315(int k, int pos) =>
        k == 0 && pos >= firstLevelEaseFrom315 && FirstLevelEaseOn315 && !IsFreefall(0);

    // Level 1: only firstLevelSpeedRise315 of the authored rise after the ease leg. Level 2's blend legs start from that
    // eased end instead of the authored one, so the pace picks back up over level 2's blend (no jump at the door).
    float FirstLevelSpeed315(int k, int leg, float v)
    {
        int from = firstLevelEaseFrom315;
        if (k > 1 || !FirstLevelEaseOn315 || IsFreefall(0) || LevelLen(0) <= from + 1) return v;
        float share = Mathf.Clamp01(firstLevelSpeedRise315);
        float atFrom = base.SpeedForLeg(Door(0) + from);
        if (k == 0)
            return leg - Door(0) > from ? atFrom + (v - atFrom) * share : v;
        LevelTuning310 t = Identity(1, out int e);
        int blend = e > 0 ? Mathf.Max(t.blendLegs, 4) : t.blendLegs;
        int pos = leg - Door(1);
        if (pos < 0 || pos >= blend) return v;
        float end0 = EndSpeed(0);
        float eased = atFrom + (end0 - atFrom) * share;
        return v - (1f - Smooth01((pos + 1f) / (blend + 1f))) * (end0 - eased);
    }

    /// <summary>How much of the stuck relief's slow-down a leg of level k at `pos` gets: 1 on the wall's legs, 1/3 and
    /// 2/3 on the two legs before it, 1/2 on the leg after it, else 0.</summary>
    static float Spot312(TierMods311 m, int k, int pos)
    {
        if (m.spotLevel != k + 1 || m.spotSpeed <= 0f || m.spotTo < m.spotFrom) return 0f;
        if (pos >= m.spotFrom && pos <= m.spotTo) return 1f;
        if (pos == m.spotTo + 1) return 0.5f;
        int before = m.spotFrom - pos;
        return before == 1 ? 2f / 3f : before == 2 ? 1f / 3f : 0f;
    }

    public override float THuman(int taps, int leg, bool boost)
    {
        if (TutorialPaceLeg(leg)) return tutorialPace.THuman(taps, leg, boost);   // start-level A/B group B: the lessons
        if (!HasLevels) return base.THuman(taps, leg, boost);
        if (taps <= 0) return tHuman0;
        int k = LevelOf(leg);
        LevelTuning310 t = Identity(k, out int e);
        int pos = leg - Door(k);
        float v;
        if (e > 0)
        {
            v = Mathf.Lerp(freefallTHuman1.x, freefallTHuman1.y, LevelT(pos, LevelLen(k))) + freefallTHumanPerCycle * (e - 1);
            if (taps >= 2) v += twoRollAdd;
            v = Mathf.Max(v, taps == 1 ? absoluteFloor1 : absoluteFloor2);
        }
        else
        {
            LevelSpec311 s = Spec311(k);
            // The ramp runs from the door to the finale; the finale holds the END value.
            float u = s != null ? Mathf.Clamp01(pos / (float)Mathf.Max(1, s.finaleStart)) : LevelT(pos, LevelLen(k));
            Vector2 band = taps == 1 ? t.tHuman1 : t.tHuman2;
            v = Mathf.Lerp(band.x, band.y, u);
            v = Mathf.Max(v, taps == 1 ? globalFloor1 : globalFloor2);           // the base (Average) floor
            TierMods311 m = ModsFor(k);
            v += m.tHumanAdd;
            if (taps >= 2 && m.weakTwoRoll) v += weakTwoRollAdd;
            // 3.15 level 1 after the tutorial + stuck relief, together never past easeMaxTHumanAdd315 over the design
            float extra = (FirstLevelEased315(k, pos) ? Mathf.Max(0f, firstLevelTHumanAdd315) : 0f)
                        + Mathf.Max(0f, m.spotTHuman) * Spot312(m, k, pos);
            if (extra > 0f) v += Mathf.Min(extra, Mathf.Max(0f, easeMaxTHumanAdd315 - Mathf.Max(0f, m.tHumanAdd)));
            v = Mathf.Max(v, taps == 1 ? absoluteFloor1 : absoluteFloor2);      // the hardest tier's floor
        }
        if (boost) v = Mathf.Max(v * boostWindowScale, taps == 1 ? boostMin1Tap : boostMin2Tap);
        return v;
    }

    public override Vector2 DurationRange(int leg)
    {
        if (TutorialPaceLeg(leg)) return tutorialPace.DurationRange(leg);   // start-level A/B group B: the lessons
        Vector2 d = base.DurationRange(leg);
        if (!HasLevels) return d;
        int k = LevelOf(leg);
        LevelSpec311 s = Spec311(k);
        if (s == null) return FitLegSeconds312(k, leg, d);
        float f = s.PlanAt(leg - Door(k)).durScale;
        if (f > 0f) d *= f;
        // 3.12 difficulty modes: longer / shorter legs. MinLegSeconds (the human floor) still wins in the generator.
        TierMods311 mods = ModsFor(k);
        float ms = mods.durScale > 0f ? Mathf.Clamp(mods.durScale, 0.7f, 1.4f) : 1f;
        float x = ms;
        int pos = leg - Door(k);
        if (FirstLevelEased315(k, pos)) x *= Mathf.Clamp(firstLevelDurScale315, 1f, 1.3f);   // 3.15 level 1 after the tutorial
        // 3.15 stuck relief: the slowed legs last as much longer (same length in cubes; the corners come less often)
        x /= SpotSpeed315(mods, k, pos);
        // 3.15 range: all of it together never past easeMaxDur315 (the mode's own scale is never cut)
        if (x > ms) x = Mathf.Min(x, Mathf.Max(ms, easeMaxDur315));
        d *= x;
        return FitLegSeconds312(k, leg, d);
    }

    // ---------------------------------------------------------------------- 3.12 late levels: leg reach

    /// <summary>Level k (0-based) is a late level; row = (reach scale, pace) for it (the last row carries on).</summary>
    bool Late312(int k, out Vector2 row)
    {
        k += levelShift;   // start-level A/B: the real level
        row = Vector2.one;
        if (lateFromLevel312 <= 0 || k + 1 < lateFromLevel312) return false;
        if (lateLevels312 != null && lateLevels312.Length > 0)
        {
            Vector2 r = lateLevels312[Mathf.Min(k + 1 - lateFromLevel312, lateLevels312.Length - 1)];
            row = new Vector2(r.x > 0f ? r.x : 1f, r.y > 0f ? r.y : 1f);
        }
        return true;
    }

    float ModDur312(int k)
    {
        float m = ModsFor(k).durScale;
        return m > 0f ? Mathf.Clamp(m, 0.7f, 1.4f) : 1f;
    }

    /// <summary>
    /// A late level's speed at its start (u 0) or end (u 1): the authored speed, brought down so its longest leg
    /// (speed x the leg's longest seconds, the difficulty mode's leg scale included) runs no further than the reach -
    /// the seconds per leg (the difficulty) stay, the legs get shorter and the runner slower. Never under
    /// lateMinSpeed312 (FitLegSeconds312 trims the seconds then), never above the authored speed.
    /// </summary>
    float FitSpeed312(int k, float v, float u)
    {
        if (!Late312(k, out Vector2 row)) return v;
        LevelTuning310 t = Identity(k, out _);
        float dMax = Mathf.Lerp(t.durStart.y, t.durEnd.y, u) * row.y * ModDur312(k);
        float ms = Mathf.Clamp(ModsFor(k).speed, 0.5f, 1.25f);
        float fit = legReach312 * row.x / Mathf.Max(0.05f, dMax * ms);
        return Mathf.Max(Mathf.Min(v, fit), Mathf.Min(v, lateMinSpeed312));
    }

    protected override float StartSpeed(int k) => FitSpeed312(k, base.StartSpeed(k), 0f);
    protected override float EndSpeed(int k) => FitSpeed312(k, base.EndSpeed(k), 1f);

    /// <summary>A late level's leg seconds x its pace, and never longer than the reach at the leg's real speed (the
    /// blend legs after the door, the speed floor, a long glide in the plan) - so no leg outruns the camera.</summary>
    Vector2 FitLegSeconds312(int k, int leg, Vector2 d)
    {
        if (!Late312(k, out Vector2 row)) return d;
        d *= row.y;
        float most = legReach312 * row.x / Mathf.Max(0.01f, SpeedForLeg(leg));
        if (d.y > most) { d.y = most; d.x = Mathf.Min(d.x, most); }
        return d;
    }

    public override float BuildAvgForCycle(int cycle) => base.BuildAvgForCycle(cycle) * ModsFor(cycle).budget;

    public override float PeakForCycle(int cycle) => base.PeakForCycle(cycle) * ModsFor(cycle).budget;

    public override float DecoyChanceOverride(int cycle)
    {
        float c = base.DecoyChanceOverride(cycle);
        if (c < 0f) return c;
        TierMods311 m = ModsFor(cycle);
        float scale = m.weakDecoy ? Mathf.Min(m.decoys, 0.75f) * 0.7f : m.decoys;
        return Mathf.Clamp01(c * scale);
    }

    public override float RescueWindowAt(int leg)
    {
        if (TutorialPaceLeg(leg)) return tutorialPace.RescueWindowAt(leg);   // start-level A/B group B: the lessons
        if (!HasLevels || leg < 0) return rescueWindow;
        int k = LevelOf(leg);
        LevelSpec311 s = Spec311(k);
        if (s == null) return rescueWindow;
        int pos = leg - Door(k);
        TierMods311 m = ModsFor(k);
        float extra = (FirstLevelEased315(k, pos) ? Mathf.Clamp(firstLevelRescueAdd315, 0f, 0.05f) : 0f)   // 3.15 level 1 after the tutorial
                    + Mathf.Clamp(m.spotRescue, 0f, 0.05f) * Spot312(m, k, pos);                         // 3.15 stuck relief
        if (extra <= 0f) return s.rescueWindow;
        // 3.15 range: the extras never take the window past easeMaxRescue315 (a level already above it keeps its own)
        return Mathf.Max(s.rescueWindow, Mathf.Min(s.rescueWindow + extra, easeMaxRescue315));
    }

    public override float RescueReachAt(int leg)
    {
        if (TutorialPaceLeg(leg)) return tutorialPace.RescueReachAt(leg);   // start-level A/B group B: the lessons
        if (!HasLevels || leg < 0) return rescueMaxCubes;
        LevelSpec311 s = Spec311(LevelOf(leg));
        return s != null ? s.rescueReach : rescueMaxCubes;
    }

    // ---------------------------------------------------------------------- 3.12 level length

    /// <summary>Extra points a finished obstacle runway pays on top of its own leg (0 when off).</summary>
    public int ObstacleLegExtra => countObstacleLegs312 ? Mathf.Max(0, obstacleLegWorth312 - 1) : 0;

    /// <summary>Obstacle runways a level gets (its own + the extra), capped from lateRunwaysFrom312 on.</summary>
    public int RunwaysFor312(int k, int planned) => RunwaysForReal312(k + levelShift, planned);   // k = position

    // The same for REAL level k (0 = level 1; start-level A/B group B plays it at position k - levelShift).
    int RunwaysForReal312(int k, int planned)
    {
        if (countObstacleLegs312 && k + 1 >= lateRunwaysFrom312) return Mathf.Min(planned, Mathf.Max(0, lateRunwaysMax312));
        return planned;
    }

    // The runways REAL level k is expected to lay (before the difficulty tier and the room trims): its legs are shortened by them.
    int ExpectedRunways312(int k)
    {
        LevelExtra311 x = ExtraReal(k, out int e);
        bool ff = e > 0;
        if (k < 1 && !ff) return 0;                                   // level 1 has no specials
        return RunwaysForReal312(k, (ff ? freefallRunways : x.runways) + extraRunways311);
    }

    int AuthoredLeg(int k) => base.RealPortalLeg(k);

    /// <summary>3.12: the door legs with each level capped and shortened by its obstacle runways (counted at their worth).
    /// REAL levels (0 = level 1): PortalLeg (Scene310) turns them into positions for the start-level A/B.</summary>
    protected override int RealPortalLeg(int k)
    {
        if (!countObstacleLegs312 || !HasLevels) return base.RealPortalLeg(k);
        if (k <= 0) return 0;
        int leg = 0;
        for (int j = 0; j < k; j++)
        {
            int len = AuthoredLeg(j + 1) - AuthoredLeg(j);
            if (j + 1 >= levelCapFrom312) len = Mathf.Min(len, Mathf.Max(20, levelLegCap312));
            int cap1 = Cap315 ? firstLevelLegCap315 : firstLevelLegCap312;
            if (j == 0 && cap1 > 0) len = Mathf.Min(len, Mathf.Max(20, cap1));
            len -= ObstacleLegExtra * ExpectedRunways312(j);
            leg += Mathf.Max(20, len);
        }
        return leg;
    }

    // The 3.11 plan replaces the 3.10 random runway cadence (the generator's specials plan places them).
    public override int[] RunwayPlan(int cycle, System.Random rng) => RunwayPlan(cycle);

    // ---------------------------------------------------------------------- the level plan

    public override LevelSpec311 Spec311(int cycle)
    {
        if (!HasLevels) return null;
        int k = Mathf.Max(0, cycle);
        long key = ((long)Adaptive311.Version << 20) | (uint)k;
        if (specs.TryGetValue(key, out LevelSpec311 s)) return s;
        if (specs.Count > 64) specs.Clear();
        s = BuildSpec(k);
        specs[key] = s;
        return s;
    }

    LevelSpec311 BuildSpec(int k)
    {
        LevelTuning310 t = Identity(k, out int e);
        LevelExtra311 x = Extra(k, out _);
        TierMods311 m = ModsFor(k);
        bool ff = e > 0;
        int len = LevelLen(k);
        int level = k + 1 + levelShift;   // the REAL level number (start-level A/B group B: one more than the position)
        var s = new LevelSpec311 { level = level, freefall = ff, length = len, signature = x.signature };

        int waves = ff ? freefallWaves : Mathf.Max(1, x.waves);
        int finale = ff ? freefallFinale : Mathf.Max(6, x.finaleLegs);
        int release = releaseLegs + Mathf.Max(0, m.releaseAdd);
        s.exhaleStart = len - 1 - exhaleLegs;                 // the last leg (len - 1) is the runway into the door
        s.finaleStart = Mathf.Max(release + 4, s.exhaleStart - finale);
        s.releaseEnd = release;
        s.finaleGlide = m.finaleGlide;
        s.plan = new LegPlan311[len];

        float build = BuildAvgForCycle(k);
        float peak = PeakForCycle(k);

        for (int p = 0; p < len; p++)
            s.plan[p] = new LegPlan311 { phase = WavePhase.Release, wave = -1, intensity = 0.5f, budget = 0f, wantTaps = -1, family = -1, decoyScale = 1f, durScale = 1f };

        for (int p = 1; p <= release && p < len; p++) s.plan[p].release = true;
        for (int p = s.exhaleStart; p < len - 1; p++) { s.plan[p].phase = WavePhase.Cooldown; s.plan[p].exhale = true; }
        if (len - 1 >= 0) s.plan[len - 1].phase = WavePhase.Cooldown;

        // Waves between the release and the finale.
        int a0 = release + 1, b0 = s.finaleStart - 1;
        int region = Mathf.Max(0, b0 - a0 + 1);
        for (int w = 0; w < waves; w++)
        {
            int a = a0 + region * w / waves, b = a0 + region * (w + 1) / waves - 1;
            int n = b - a + 1;
            if (n <= 0) continue;
            int glides = n >= 12 ? 2 : 1;
            int body = Mathf.Max(1, n - glides);
            int pk = Mathf.Clamp(Mathf.RoundToInt(body * peakShare), 1, Mathf.Max(1, body - 1));
            int bl = body - pk;
            for (int p = a; p <= b; p++)
            {
                ref LegPlan311 L = ref s.plan[p];
                L.wave = w;
                int i = p - a;
                if (i < bl)
                {
                    L.phase = WavePhase.Build;
                    L.intensity = Mathf.Lerp(0.5f, 1f, bl > 1 ? i / (float)(bl - 1) : 1f);
                    L.budget = build;
                }
                else if (i < body)
                {
                    L.phase = WavePhase.Peak;
                    L.intensity = 1f;
                    L.budget = peak + wavePeakStep * w;
                }
                else
                {
                    L.phase = WavePhase.Build;
                    L.glide = true;
                    L.budget = build;
                }
            }
            // A breather glide in the middle of a long build.
            if (bl > glideEvery) s.plan[a + bl / 2].glide = true;
        }

        // The finale.
        for (int p = s.finaleStart; p < s.exhaleStart; p++)
        {
            ref LegPlan311 L = ref s.plan[p];
            L.phase = WavePhase.Peak;
            L.finale = true;
            L.intensity = 1f;
            L.budget = peak + finalePeakAdd;
        }
        if (m.finaleGlide) s.plan[(s.finaleStart + s.exhaleStart) / 2].glide = true;

        // Specials.
        s.boosts = ff ? freefallBoosts : x.boosts;
        s.runways = ff ? freefallRunways : x.runways;
        s.slowMos = ff ? freefallSlowMos : x.slowMos;
        if (m.weakBoost) s.boosts = Mathf.RoundToInt(s.boosts * 0.7f);
        if (m.weakRunway) s.runways = Mathf.RoundToInt(s.runways * 0.7f);
        if (m.weakSlowMo) s.slowMos = Mathf.RoundToInt(s.slowMos * 0.7f);
        if (level < slowMoFromLevel) s.slowMos = 0;

        float boostScale = m.weakBoost ? Mathf.Min(m.boostLength, 0.85f) : m.boostLength;
        float grow = Mathf.Pow(boostGrowth, Mathf.Max(0, Mathf.Min(level, 10) - 2));
        s.boostLegs = new Vector2(Mathf.Clamp(boostLegsL2.x * grow * boostScale, 3f, boostLegCap311),
                                  Mathf.Clamp(boostLegsL2.y * grow * boostScale, 3f, boostLegCap311));
        int newest = Mathf.Clamp(x.newestBoostMode, -1, 3);
        for (int i = 0; i < 4; i++) s.modeWeights[i] = 0f;
        if (newest == 0) s.modeWeights[0] = 1f;
        else if (newest > 0)
        {
            for (int i = 0; i < newest; i++) s.modeWeights[i] = (1f - newestModeShare) / newest;
            s.modeWeights[newest] = newestModeShare;
        }
        if (newest < 0) s.boosts = 0;

        int stationsAdd = m.stationsAdd + (m.weakRunway ? -1 : 0);
        Vector2Int st = x.stations;
        if (ff) st += Vector2Int.one * Mathf.Min(10, (e - 1) / Mathf.Max(1, freefallStationEvery));
        s.stations = new Vector2Int(Mathf.Clamp(st.x + stationsAdd, m.stationsMin, Mathf.Min(10, m.stationsMax)),
                                    Mathf.Clamp(st.y + stationsAdd, m.stationsMin, Mathf.Min(10, m.stationsMax)));
        s.designWeights = x.designWeights;
        s.finaleDesigns = x.finaleDesigns;
        s.gapFactor = x.gapFactor;
        s.gapJitter = x.gapJitter;
        float os = m.obstacleSpeed > 0f ? Mathf.Clamp(m.obstacleSpeed, 0.5f, 1.35f) : 1f;   // 3.12 difficulty modes
        s.sliderSpeed = x.sliderSpeed * os;
        s.maxSliders = x.maxSliders;

        s.rescueWindow = ff ? freefallRescue : Mathf.Clamp(x.rescueWindow + m.rescueAdd, m.rescueMin, m.rescueCap);
        s.rescueReach = ff ? freefallRescueReach : x.rescueReachCubes;
        s.costAfterCap = level >= costAfterCapFromLevel ? costAfterCap.y : costAfterCap.x;
        float pf = Mathf.Max(0.05f, x.powerFrequency);
        s.powerGapScale = 1f / pf;
        s.shieldGapScale = 1f / Mathf.Max(0.05f, pf * m.shieldFreq);

        ApplySignature(s, x, m, ff);
        // 3.12 learner level 1 (brand new player): the only half turns are the planned ones (the finale's singles).
        if (!ff && m.learner >= 0.75f)
            for (int p = 0; p < len; p++) if (s.plan[p].wantTaps != 2) s.plan[p].oneTap = true;
        // 3.15 level 1 after the tutorial legs: a lighter hazard budget to the door (level 2 keeps its own).
        if (!ff && k == 0 && FirstLevelEaseOn315)
            for (int p = firstLevelEaseFrom315; p < len; p++) s.plan[p].budget *= Mathf.Clamp(firstLevelBudget315, 0.3f, 1f);
        return s;
    }

    void ApplySignature(LevelSpec311 s, LevelExtra311 x, TierMods311 m, bool ff)
    {
        int fs = s.finaleStart, fe = s.exhaleStart;      // finale = [fs, fe)
        int F = fe - fs;
        int classic = Mathf.RoundToInt((s.boostLegs.x + s.boostLegs.y) * 0.5f);
        int longLegs = Mathf.Clamp(Mathf.RoundToInt(classic * longBoost311), 3, boostLegCap311);
        switch (s.signature)
        {
            case FinaleSignature311.TwoRollPairs:
                // 3.12 learner level 1: one half turn at a time (a pair right after the tutorial was the main killer).
                bool singles = !ff && m.learner >= 0.5f;
                for (int p = fs + 2; p + 1 < fe; p += 6) { s.plan[p].wantTaps = 2; if (!singles) s.plan[p + 1].wantTaps = 2; }
                break;
            case FinaleSignature311.Staircase:
                for (int p = fs; p < fe; p++) { s.plan[p].family = 0; s.plan[p].durScale = staircaseDurScale; }
                break;
            case FinaleSignature311.LongBoostExit:
                if (s.boosts >= 0) s.fixedSpecials.Add(new Special311 { kind = 0, at = fs + 3, legs = longLegs, mode = BoostMode311.Exit, finale = true });
                break;
            case FinaleSignature311.DecoyGauntlet:
                for (int p = fs; p < fe; p++) { s.plan[p].decoyScale = decoyFinaleScale; s.plan[p].family = 4; }
                break;
            case FinaleSignature311.RunwaySlowBurst:
                s.fixedSpecials.Add(new Special311 { kind = 2, at = fs + 2, legs = 1, finale = true });
                s.fixedSpecials.Add(new Special311 { kind = 1, at = fs + 2 + 1 + specialGap, legs = -1, finale = true });
                break;
            case FinaleSignature311.SliderRunwayBurst:
                s.fixedSpecials.Add(new Special311 { kind = 2, at = fs + 3, legs = 1, finale = true });
                break;
            case FinaleSignature311.LongBoostDecoys:
                s.fixedSpecials.Add(new Special311 { kind = 0, at = fs + 3, legs = longLegs, mode = BoostMode311.Long, finale = true });
                for (int p = fs; p < fe; p++) s.plan[p].decoyScale = decoyFinaleScale;
                break;
            case FinaleSignature311.MixAll:
                s.fixedSpecials.Add(new Special311 { kind = 2, at = fs + 2, legs = 1, finale = true });
                s.fixedSpecials.Add(new Special311 { kind = 1, at = fs + 2 + 1 + specialGap, legs = -1, finale = true });
                for (int p = fs; p < fe; p++) s.plan[p].decoyScale = 1.5f;
                // One double spike near the end: two cap legs back to back (the cap rule is lifted after the first).
                int sp = Mathf.Max(fs, fe - 6);
                if (sp + 1 < fe)
                {
                    s.plan[sp].wantTaps = 2; s.plan[sp].spike = true; s.plan[sp].decoyScale = decoyFinaleScale;
                    s.plan[sp + 1].wantTaps = 2; s.plan[sp + 1].decoyScale = decoyFinaleScale;
                }
                break;
        }
        // A finale special consumes nothing in the waves: the level's own counts are for the waves.
        if (F <= 0) s.fixedSpecials.Clear();
    }

    /// <summary>Signature specials that end in a short-leg burst (the generator starts the burst when they finish).</summary>
    public bool BurstAfterFinaleSpecial(FinaleSignature311 sig, int kind) =>
        (sig == FinaleSignature311.RunwaySlowBurst && kind == 1) || (sig == FinaleSignature311.SliderRunwayBurst && kind == 2);

    protected override void OnValidate() { base.OnValidate(); specs.Clear(); }
    protected override void OnEnable() { base.OnEnable(); specs.Clear(); }
}
