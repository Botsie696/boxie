using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>Saved Auto state (persistentDataPath/difficulty312.json). Separate from skill311.json.</summary>
[Serializable]
public class AutoSave312
{
    public const int Levels = 40;   // index = checkpoint (1-based), as SkillSave311 (was 17: levels 16-19 shared one slot)
    public int version = 1;
    public float offset;                                  // D shift learned from run lengths
    public float[] levelOffset = new float[Levels];       // D shift per level (equalizer: no level is a wall)
    public int[] levelAttempts = new int[Levels];
    public int[] levelClears = new int[Levels];
    public float clearRateEma = 0.5f;                     // the player's typical chance to clear a level they enter
    public List<float> recent = new List<float>();        // last run lengths (s), Auto runs only
    public int runs;                                      // Auto runs counted
    public int allRuns;                                   // every finished run, any mode
    public float bestRun, avgRunEma = -1f;                // seconds, any mode
    public float lastSkill = -1f;                         // the 0..10 rating last shown (for the menu)
    public float lastApplied = -1f;                       // the D the current/last run was laid with
    // version 2: the first clear of level 1 places a new player (AutoDifficulty312.Place)
    public bool placed;
    public float placedAt = -1f;                          // the D it placed them at
    public float placeFirstTap = -1f, placeClean = -1f;   // what it read: median first-tap time (s), clean corner share
    public int placeAttempts;                             // attempts at level 1 up to that first clear
    public int runsAtPlacement;                           // S.runs then: the fast learning restarts after a placement
    // swipe controls: their own run-length learning on top of the tap level (swipe D = tap D + swipeAdjust)
    public float swipeAdjust = -0.75f;                    // starts a little gentler than the tap level (AutoTuning312.swipeStart)
    public List<float> swipeRecent = new List<float>();   // last swipe run lengths (s)
    public int swipeRuns;                                 // swipe Auto runs counted
    // version 3 (12-04 polish): tries per level and the session warm-up
    public int[] levelFails = new int[Levels];            // deaths at a level since it was last cleared (tap Auto): 0 = next clear is "first try"
    public long lastPlayTicks;                            // UTC ticks of the last finished run (warm-up after a long break)
    // version 4 (12-05 stuck relief): deaths at a level since it was last cleared (Auto, Easy and Medium; tap or swipe) and
    // where the last two came (position in the level + 1; 0 = none)
    public int[] stuckDeaths = new int[Levels];
    public int[] stuckLegA = new int[Levels], stuckLegB = new int[Levels];

    public void Fix()
    {
        if (swipeRecent == null) swipeRecent = new List<float>();
        if (levelFails == null || levelFails.Length < Levels) Array.Resize(ref levelFails, Levels);
        if (stuckDeaths == null || stuckDeaths.Length < Levels) Array.Resize(ref stuckDeaths, Levels);
        if (stuckLegA == null || stuckLegA.Length < Levels) Array.Resize(ref stuckLegA, Levels);
        if (stuckLegB == null || stuckLegB.Length < Levels) Array.Resize(ref stuckLegB, Levels);
        if (levelOffset == null || levelOffset.Length < Levels) Array.Resize(ref levelOffset, Levels);
        if (levelAttempts == null || levelAttempts.Length < Levels) Array.Resize(ref levelAttempts, Levels);
        if (levelClears == null || levelClears.Length < Levels) Array.Resize(ref levelClears, Levels);
        if (recent == null) recent = new List<float>();
    }

    static string FilePath => Path.Combine(Application.persistentDataPath, "difficulty312.json");

    public static AutoSave312 Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonUtility.FromJson<AutoSave312>(File.ReadAllText(FilePath, Encoding.UTF8));
                if (s != null) { s.Fix(); return s; }
            }
        }
        catch (Exception e) { Debug.LogWarning("[Difficulty312] could not read the save: " + e.Message); }
        var n = new AutoSave312(); n.Fix(); return n;
    }

    public void Save()
    {
        try
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(this), Encoding.UTF8);
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
        }
        catch (Exception e) { Debug.LogWarning("[Difficulty312] could not save: " + e.Message); }
    }
}

/// <summary>Every Auto number. Defaults are the tuned values; edit on the Difficulty312 component at runtime.</summary>
[Serializable]
public class AutoTuning312
{
    [Header("Targets (seconds)")]
    [Tooltip("An average run should last between these.")]
    public float targetLow = 45f, targetHigh = 90f;
    [Tooltip("A strong run (the player's ~top 20%) should reach this band.")]
    public float strongLow = 120f, strongHigh = 180f;
    [Tooltip("Runs remembered for the median / strong-run estimate.")]
    public int window = 8;
    [Tooltip("Runs shorter than this are not evidence (an accidental restart).")]
    public float minRunSeconds = 1.5f;

    [Header("Learning")]
    [Tooltip("D a brand-new player starts at (5 = as designed, Easy = 2.5). Level 1 itself is the learner level below; this is " +
             "where everything else starts until the first clear of level 1 places the player.")]
    public float newPlayerLevel = 2.5f;
    [Tooltip("Legs before the Elo skill rating is trusted fully.")]
    public float eloConfidenceLegs = 150f;
    [Tooltip("Run length every run is pulled towards (inside the 45-90 band; easing is biased, so a little above its middle).")]
    public float centreSeconds = 70f;
    [Tooltip("D per ln(run / centre) for every run (fast, small).")]
    public float gainRun = 0.4f;
    [Tooltip("D per ln(median / band edge) when the median is outside the band.")]
    public float gainMedian = 0.75f;
    [Tooltip("D per ln(strong / strongHigh) when strong runs go past strongHigh.")]
    public float gainStrong = 0.3f;
    [Tooltip("Easing moves this much faster than hardening (frustration costs more than boredom).")]
    public float easeBias = 1.35f;
    [Tooltip("Most D a single run can move (harder / easier).")]
    public float maxHarden = 0.6f, maxEase = 0.9f;
    [Tooltip("The first runs learn this much faster (find the player's level quickly).")]
    public int fastRuns = 6;
    public float fastScale = 1.6f;
    [Tooltip("Run-length offset never leaves +-this.")]
    public float offsetRange = 6f;
    [Tooltip("This many runs in a row under quickDeathSeconds: ease at once by quickDeathEase.")]
    public int quickDeathStreak = 3;
    public float quickDeathSeconds = 20f, quickDeathEase = 0.5f;
    [Tooltip("The last two runs both past targetHigh: harden by this on top (two long runs in a row = it is too easy now).")]
    public float longStreakHarden = 0.3f;
    [Tooltip("The last two runs both under shortStreakSeconds: ease by this on top (before easeBias).")]
    public float shortStreakSeconds = 25f, shortStreakEase = 0.3f;

    [Header("In-run heat (levels cleared easily / with a struggle, Auto only)")]
    [Tooltip("Off = D only moves between runs, as before.")]
    public bool heatOn = true;
    [Tooltip("A level is judged when the door out of it is laid, if at least this many tap legs of it were played.")]
    public int heatMinLegs = 6;
    [Tooltip("Close-call share (rescues, shield saves) at or under this = the level was easy; at or over heatHardClose = a struggle.")]
    public float heatEasyClose = 0.12f, heatHardClose = 0.3f;
    [Tooltip("Easy levels in a row before the next level is laid harder; each further easy level adds heatStep again.")]
    public int heatStreak = 2;
    public float heatStep = 0.4f;
    [Tooltip("D off the next level after a struggle or a revive in this one.")]
    public float heatEase = 0.4f;
    [Tooltip("Heat stays inside this (D).")]
    public float heatMin = -1.5f, heatMax = 2f;
    [Tooltip("Share of positive heat kept after a death (a revive continues the run with it).")]
    public float heatKeptOnDeath = 0.5f;
    [Tooltip("Share of the run's heat carried into the learned offset when the run ends.")]
    public float heatCarry = 0.35f;

    [Header("Level report card (judged at every door, Auto only)")]
    [Tooltip("DOMINANT = cleared at the first try (no death at this level since its last clear), no revive, close-call share " +
             "at or under this. It lays the next level +heatStep harder at once - no streak needed.")]
    public float heatDominantClose = 0.05f;
    [Tooltip("An EASY level that is not yet a streak adds this much (the streak then adds heatStep per level).")]
    public float heatEasyStep = 0.2f;
    [Tooltip("A level cleared only after this many tries (deaths there since its last clear + 1) is a hard-won clear: " +
             "never read as easy, whatever its close calls (the player was learning it, not above it).")]
    public int heatHardWonTries = 3;
    [Tooltip("A struggle (close-call share >= heatHardClose) eases the heat by this share of heatEase (a revive = all of it).")]
    public float heatStruggleShare = 0.6f;
    [Tooltip("Positive heat on a level the player has never cleared is held to this (D): a new level is its own challenge.")]
    public float heatFrontierMax = 0.8f;

    [Header("Breathers (sawtooth pacing: push, then let them breathe)")]
    [Tooltip("Off = no breather levels.")]
    public bool breathersOn = true;
    [Tooltip("D off one breather level. It does not change the heat: the level after it is back at the run's heat.")]
    public float breatherD = 0.6f;
    [Tooltip("After this many levels in a row that raised the heat, the next one is a breather.")]
    public int breatherEvery = 3;
    [Tooltip("A struggle or a revive also makes the next level a breather (on top of the heat drop).")]
    public bool breatherAfterStruggle = true;

    [Header("Deaths: where in the level")]
    [Tooltip("A death's weight in the level equalizer at the start of the level (0 %) and at its door (100 %): an early death " +
             "says the level is above the player, one by the door is a near miss (it motivates; little easing needed).")]
    public float deathEarlyWeight = 1.3f, deathLateWeight = 0.6f;
    [Tooltip("A death in the first share of a level whose heat was raised: the raise overshot, keep only heatKeptOnDeath x this.")]
    public float earlyDeathShare = 0.35f, earlyDeathHeatKeep = 0.5f;

    [Header("Stuck relief (dying again and again at one level; 3.15 game scene only, production 12-05)")]
    [Tooltip("Off = a level is never eased for repeated deaths there (the level equalizer and the 3.11 mercy still work).")]
    public bool stuckOn = true;
    [Tooltip("Deaths at a level since its last clear before it is eased (one death is part of the game).")]
    public int stuckFrom = 2;
    [Tooltip("D off the level per death from stuckFrom on (2nd death 1 step, 3rd 2 steps ...), and the most it ever eases.")]
    public float stuckStep = 0.5f, stuckMax = 2.5f;
    [Tooltip("The last two deaths at most this many legs apart = the same wall: a further stuckSpotD off and the legs " +
             "around it slowed (speed, leg seconds, windows below).")]
    public int stuckSpotLegs = 4;
    public float stuckSpotD = 0.5f;
    [Tooltip("Speed at the wall: x(1 - stuckSpotSlow) per death from stuckFrom on, never below x(1 - stuckSpotSlowMax). " +
             "Those legs last as much longer (same length in cubes, the corners come less often).")]
    public float stuckSpotSlow = 0.05f, stuckSpotSlowMax = 0.12f;
    [Tooltip("Reaction window + and rescue window + (s) on the wall's legs.")]
    public float stuckSpotTHuman = 0.05f, stuckSpotRescue = 0.015f;
    [Tooltip("Legs before the earlier and after the later death leg that the wall covers (eased in over 2 more legs).")]
    public int stuckSpotLead = 2, stuckSpotTail = 1;
    [Tooltip("Easy and Medium get the relief too (they pay no coin bonus). Hard and Ultra never: picked and paid for.")]
    public bool stuckInFixedModes = true;

    [Header("Session warm-up")]
    [Tooltip("The first run after a break this long (hours) starts its first level warmupD gentler (hands are cold).")]
    public bool warmupOn = true;
    public float warmupHours = 8f, warmupD = 0.5f;

    [Header("Level 1 for a new player (learner)")]
    [Tooltip("Off = level 1 is laid like every other level (Auto D, the authored half-turn pairs), as before the learner level.")]
    public bool learnerLevelOn = true;
    [Tooltip("Level 1's D before the player has ever cleared it. With it: single half turns only (no pairs, no random ones), " +
             "legs x(1 + learnerDurAdd), more release legs.")]
    public float firstLevelStart = 0.5f;
    [Tooltip("Each failed attempt at level 1 before its first clear lowers it by this (never under 0).")]
    public float firstLevelMercy = 0.25f;
    [Tooltip("After one clear of level 1 its D is at most this (pairs of half turns stay out, random ones come back).")]
    public float firstLevelSecond = 2f;
    [Tooltip("Learner legs last this much longer on top of the D curve (the profile never makes a leg longer than x1.4).")]
    public float learnerDurAdd = 0.1f;

    [Header("Placement: the first clear of level 1 sets the new player's level")]
    [Tooltip("D for an average first-tap time, average accuracy and a first-try clear.")]
    public float placeBase = 1.5f;
    [Tooltip("Median first-tap time on one-roll legs (landing -> first tap, s) that reads as average, and D per 0.1 s quicker.")]
    public float placeTapMid = 0.50f, placeTapGain = 1.3f;
    public float placeTapMin = -1.5f, placeTapMax = 2.5f;
    [Tooltip("Clean corner share (no wrong tap, no close call) that reads as average; D per 0.04 above it, and the range.")]
    public float placeCleanMid = 0.93f, placeCleanGain = 0.5f, placeCleanMin = -0.75f, placeCleanMax = 0.5f;
    [Tooltip("D off per failed attempt before the first clear (counted up to 3).")]
    public float placePerAttempt = 0.5f;
    [Tooltip("Fewer first-tap samples than this: the first-tap term is left out.")]
    public int placeMinSamples = 6;
    public float placeMin = 0f, placeMax = 6f;

    [Header("Per level")]
    [Tooltip("Level equalizer step per attempt, and its range (D).")]
    public float levelEta = 0.2f, levelRange = 1.5f;
    [Tooltip("D eased per mercy step (too many attempts at one checkpoint, from the 3.11 model).")]
    public float mercyLevel = 0.5f;

    [Header("Swipe controls (tap is never affected)")]
    [Tooltip("Where a player's swipe level starts relative to their tap level (D). A swipe is recognised ~30-80 ms after the " +
             "finger lands, a tap at once, so the same player is a little weaker on swipe.")]
    public float swipeStart = -0.75f;
    [Tooltip("The swipe adjustment never leaves this range (D; wide, so a swipe-only player can still go anywhere).")]
    public float swipeAdjustMin = -6f, swipeAdjustMax = 6f;
    [Tooltip("First-tap times read in a swipe learner run (placement) are shortened by this (s): the gesture's travel time.")]
    public float swipeTapLag = 0.05f;

    [Header("Safety")]
    [Tooltip("Auto never goes outside this D range.")]
    public float minLevel = 0f, maxLevel = 10f;
}

/// <summary>
/// AUTO DIFFICULTY (scene 3.12). Pure logic, no Unity objects but the save. The player's D for a level =
///   skill   = lerp(newPlayerLevel, 5, conf) + 2.5 x EloTier x conf + offset
///   D       = skill + levelOffset[level] - mercy x mercyLevel                 (clamped 0..10)
/// where EloTier is the 3.11 per-leg Elo skill (-2..+2, difficulty-aware), conf = legs / eloConfidenceLegs and
/// `offset` is a run-length controller: after each Auto run it moves D by
///   gainRun x ln(run / 64 s)                       every run - mean-reverts the geometric mean to the 45-90 s centre
///   + gainMedian x ln(median / edge)               median of the last `window` runs outside 45..90 s
///   + gainStrong x ln(p80 / 180 s)                 strong runs (80th percentile) past 3 min = too easy at the top
///   - quickDeathEase                               a streak of very short runs (frustration guard)
/// easing x easeBias, capped per run (no rubber band: it moves at run start / doors only, a little at a time).
/// Two long runs in a row add longStreakHarden, two very short ones take shortStreakEase, and the run's in-run HEAT
/// (Difficulty312: 2+ levels in a row cleared with almost no close calls lay the next level +heatStep harder, a struggle
/// or a revive lays it heatEase gentler) is carried into the offset by heatCarry when the run ends.
/// The level equalizer nudges each level by levelEta x (cleared - typical clear rate), so a level the player dies in
/// far more than the others gets gentler and a level they always walk through gets firmer, within +-levelRange.
/// A death early in a level weighs more there (deathEarlyWeight) than a near miss by its door (deathLateWeight).
///
/// LEVEL REPORT CARD (12-04 polish, Difficulty312): every door grades the level being left - DOMINANT (first try, no
/// revive, close calls <= 5 %) lays the next level harder at once; EASY adds a little, two in a row the full step; a
/// STRUGGLE or a revive eases and makes the next level a BREATHER (one level gentler, heat unchanged). After three
/// raises in a row a breather comes too (sawtooth: push, then breathe). A level the player has never cleared gets at most
/// heatFrontierMax of positive heat, and the first run after a long break warms up on a gentler first level.
/// Research behind it: DDA should be moderate and invisible (no felt rubber band), ease faster than it hardens (failure
/// costs retention more than boredom), and pace tension with release.
///
/// NEW PLAYERS (fresh install = Auto): everything starts at newPlayerLevel (Easy, 2.5) and level 1 is the LEARNER level
/// until it is cleared once: D firstLevelStart (0.5, minus firstLevelMercy per failed try), single half turns only,
/// legs x(1 + learnerDurAdd). Its first clear PLACES the player (Placement): base + quick first taps + clean corners -
/// failed tries, about 0-1 for a struggling newcomer, ~2 typical, ~4+ for someone who plays like an expert from the start.
/// Learner runs never feed the run-length or clear-rate controllers (they are learning, not their level).
///
/// SWIPE CONTROLS: the swipe level = the tap level + S.swipeAdjust, which starts at swipeStart (-0.75: a little gentler) and
/// is the only thing swipe runs teach (same run-length rules, its own run list). Swipe runs never move the tap offset, the
/// level equalizer or the clear rate, and SkillProfile311 does not rate swipe legs, so a tap player's Auto is untouched.
/// </summary>
public class AutoDifficulty312
{
    public readonly AutoTuning312 T;
    public readonly AutoSave312 S;

    public AutoDifficulty312(AutoTuning312 t, AutoSave312 s)
    {
        T = t ?? new AutoTuning312();
        S = s ?? new AutoSave312();
        S.Fix();
        if (S.swipeRuns == 0) S.swipeAdjust = T.swipeStart;   // nothing learned on swipe yet: the tuned starting point
    }

    public float Centre => Mathf.Clamp(T.centreSeconds, T.targetLow, T.targetHigh);

    /// <summary>The player's level, 0..10 (what the pause screen shows). swipe = their level on swipe controls.</summary>
    public float Skill(float eloTier, int eloLegs, bool swipe = false)
    {
        float conf = Mathf.Clamp01(eloLegs / Mathf.Max(1f, T.eloConfidenceLegs));
        float baseD = Mathf.Lerp(T.newPlayerLevel, 5f, conf) + 2.5f * Mathf.Clamp(eloTier, -2f, 2f) * conf;
        return Mathf.Clamp(baseD + S.offset + (swipe ? S.swipeAdjust : 0f), 0f, 10f);
    }

    public float LevelFor(int checkpoint, float eloTier, int eloLegs, int mercy, bool swipe = false)
    {
        int c = Mathf.Clamp(checkpoint, 0, AutoSave312.Levels - 1);
        float d = Skill(eloTier, eloLegs, swipe) + S.levelOffset[c] - Mathf.Max(0, mercy) * T.mercyLevel;
        return Mathf.Clamp(d, T.minLevel, T.maxLevel);
    }

    /// <summary>A finished run (seconds alive, pauses excluded). `auto` = it was played in Auto (only those teach).
    /// heat = the run's in-run heat at its end (Difficulty312), partly carried into the offset.
    /// swipe = played on swipe controls: it teaches only the swipe adjustment (never the tap offset).</summary>
    public void OnRun(float seconds, bool auto, float heat = 0f, bool swipe = false)
    {
        if (seconds < T.minRunSeconds) return;
        S.allRuns++;
        S.bestRun = Mathf.Max(S.bestRun, seconds);
        S.avgRunEma = S.avgRunEma < 0f ? seconds : Mathf.Lerp(S.avgRunEma, seconds, 0.15f);
        if (!auto) return;

        List<float> rec = swipe ? S.swipeRecent : S.recent;
        rec.Add(seconds);
        while (rec.Count > Mathf.Max(3, T.window)) rec.RemoveAt(0);
        if (swipe) S.swipeRuns++; else S.runs++;

        float delta = T.gainRun * Mathf.Log(seconds / Centre);
        int n = rec.Count;
        if (n >= 3)
        {
            float med = Percentile(rec, 0.5f);
            if (med < T.targetLow) delta += T.gainMedian * Mathf.Log(med / T.targetLow);
            else if (med > T.targetHigh) delta += T.gainMedian * Mathf.Log(med / T.targetHigh);
        }
        if (n >= 5)
        {
            float p80 = Percentile(rec, 0.8f);
            if (p80 > T.strongHigh) delta += T.gainStrong * Mathf.Log(p80 / T.strongHigh);
        }
        if (n >= T.quickDeathStreak)
        {
            bool streak = true;
            for (int i = n - T.quickDeathStreak; i < n; i++) if (rec[i] >= T.quickDeathSeconds) { streak = false; break; }
            if (streak) delta -= T.quickDeathEase;
        }
        if (n >= 2)
        {
            float a = rec[n - 2], b = rec[n - 1];
            if (a > T.targetHigh && b > T.targetHigh) delta += T.longStreakHarden;
            else if (a < T.shortStreakSeconds && b < T.shortStreakSeconds) delta -= T.shortStreakEase;
        }
        delta += T.heatCarry * Mathf.Clamp(heat, T.heatMin, T.heatMax);
        if (delta < 0f) delta *= T.easeBias;
        bool fast = swipe ? S.swipeRuns <= T.fastRuns : S.runs - S.runsAtPlacement <= T.fastRuns;
        if (fast) delta *= T.fastScale;
        delta = Mathf.Clamp(delta, -T.maxEase * (fast ? T.fastScale : 1f), T.maxHarden * (fast ? T.fastScale : 1f));
        if (swipe) S.swipeAdjust = Mathf.Clamp(S.swipeAdjust + delta, T.swipeAdjustMin, T.swipeAdjustMax);
        else S.offset = Mathf.Clamp(S.offset + delta, -T.offsetRange, T.offsetRange);
    }

    /// <summary>A level attempt ended: cleared (door crossed) or died in it. Auto runs only.
    /// deathAt = how far into the level a death came (0 = its start, 1 = its door; -1 = unknown): an early death eases the
    /// level more than a near miss by the door.</summary>
    public void OnLevel(int checkpoint, bool cleared, bool learner = false, bool swipe = false, float deathAt = -1f)
    {
        int c = Mathf.Clamp(checkpoint, 1, AutoSave312.Levels - 1);
        S.levelAttempts[c]++;
        if (cleared) S.levelClears[c]++;
        if (learner || swipe) return;   // learner level 1 / swipe play: counted, never taken as the (tap) clear rate
        if (cleared) S.levelFails[c] = 0; else S.levelFails[c]++;
        float r = cleared ? 1f : 0f;
        S.clearRateEma = Mathf.Lerp(S.clearRateEma, r, 0.08f);
        float step = T.levelEta * (r - S.clearRateEma);
        if (!cleared && deathAt >= 0f) step *= Mathf.Max(0f, Mathf.Lerp(T.deathEarlyWeight, T.deathLateWeight, Mathf.Clamp01(deathAt)));
        S.levelOffset[c] = Mathf.Clamp(S.levelOffset[c] + step, -T.levelRange, T.levelRange);
    }

    // ------------------------------------------------------------------ stuck relief

    /// <summary>A death at a level (any relief mode); legPos = the leg's position in the level (0 = first), -1 unknown.</summary>
    public void NoteStuckDeath(int checkpoint, int legPos)
    {
        int c = Mathf.Clamp(checkpoint, 1, AutoSave312.Levels - 1);
        S.stuckDeaths[c] = Mathf.Min(S.stuckDeaths[c] + 1, 999);
        S.stuckLegA[c] = S.stuckLegB[c];
        S.stuckLegB[c] = legPos >= 0 ? legPos + 1 : 0;
    }

    /// <summary>The level was cleared: no more relief there.</summary>
    public void NoteStuckClear(int checkpoint)
    {
        int c = Mathf.Clamp(checkpoint, 1, AutoSave312.Levels - 1);
        S.stuckDeaths[c] = S.stuckLegA[c] = S.stuckLegB[c] = 0;
    }

    /// <summary>
    /// Relief for a level the player keeps dying at: D off it (0 = none), and the wall (spotFrom..spotTo, positions in the
    /// level) slowed to spotSpeed when the last two deaths came within stuckSpotLegs of each other (spotSpeed 0 = no wall).
    /// deaths 2 -> 0.5 D (1.0 at the same spot, speed x0.95 there), 3 -> 1.0 (1.5, x0.90), 4 -> 1.5 (2.0, x0.88) ... max 2.5.
    /// </summary>
    public float StuckRelief(int checkpoint, out int spotFrom, out int spotTo, out float spotSpeed)
    {
        spotFrom = 0; spotTo = -1; spotSpeed = 0f;
        if (!T.stuckOn) return 0f;
        int c = Mathf.Clamp(checkpoint, 1, AutoSave312.Levels - 1);
        int steps = S.stuckDeaths[c] - Mathf.Max(1, T.stuckFrom) + 1;
        if (steps <= 0) return 0f;
        float d = Mathf.Max(0f, T.stuckStep) * steps;
        int a = S.stuckLegA[c], b = S.stuckLegB[c];
        if (a > 0 && b > 0 && Mathf.Abs(a - b) <= Mathf.Max(0, T.stuckSpotLegs))
        {
            d += Mathf.Max(0f, T.stuckSpotD);
            spotFrom = Mathf.Max(0, Mathf.Min(a, b) - 1 - Mathf.Max(0, T.stuckSpotLead));
            spotTo = Mathf.Max(a, b) - 1 + Mathf.Max(0, T.stuckSpotTail);
            spotSpeed = 1f - Mathf.Min(Mathf.Clamp(T.stuckSpotSlowMax, 0f, 0.3f), Mathf.Max(0f, T.stuckSpotSlow) * steps);
        }
        return Mathf.Min(d, Mathf.Max(0f, T.stuckMax));
    }

    /// <summary>Deaths at a level since its last clear (stuck relief's count).</summary>
    public int StuckDeaths(int checkpoint) => S.stuckDeaths[Mathf.Clamp(checkpoint, 1, AutoSave312.Levels - 1)];

    /// <summary>The try this is at a level: deaths there since its last clear + 1 (1 = a clear now is a first-try clear).</summary>
    public int TriesAt(int checkpoint) => S.levelFails[Mathf.Clamp(checkpoint, 1, AutoSave312.Levels - 1)] + 1;

    // ------------------------------------------------------------------ level 1 learner + placement

    /// <summary>Learner strength for level 1: 1 = never cleared it (a new player), 0.5 = cleared it once, 0 = not a learner.
    /// newPlayer = the game has never been past level 1 (the caller checks the progress save).</summary>
    public float Learner(bool newPlayer)
    {
        if (!T.learnerLevelOn) return 0f;
        int clears = S.levelClears[1];
        if (clears == 0) return newPlayer && !S.placed ? 1f : 0f;
        return clears == 1 && S.placed ? 0.5f : 0f;
    }

    /// <summary>Level 1's D for a learner (strength from Learner): never above the learner cap.</summary>
    public float LearnerLevel(float d, float learner)
    {
        if (learner >= 1f)
        {
            int fails = Mathf.Max(0, S.levelAttempts[1] - S.levelClears[1]);
            return Mathf.Min(d, Mathf.Max(0f, T.firstLevelStart - T.firstLevelMercy * fails));
        }
        return learner > 0f ? Mathf.Min(d, T.firstLevelSecond) : d;
    }

    /// <summary>The D a new player is placed at from their first clear of level 1.</summary>
    public float Placement(float firstTap, int samples, float clean, int attempts)
    {
        float tap = samples >= T.placeMinSamples && firstTap > 0f
            ? Mathf.Clamp((T.placeTapMid - firstTap) * 10f * T.placeTapGain, T.placeTapMin, T.placeTapMax) : 0f;
        float cl = clean >= 0f ? Mathf.Clamp((clean - T.placeCleanMid) / 0.04f * T.placeCleanGain, T.placeCleanMin, T.placeCleanMax) : 0f;
        float tries = -T.placePerAttempt * Mathf.Min(Mathf.Max(0, attempts - 1), 3);
        return Mathf.Clamp(T.placeBase + tap + cl + tries, T.placeMin, T.placeMax);
    }

    /// <summary>Places the player: from now on Skill reads d (the run-length offset absorbs the difference) and the fast
    /// learning starts again. skillNow = Skill as it reads now.</summary>
    public void Place(float d, float skillNow, float firstTap, float clean, int attempts)
    {
        S.offset = Mathf.Clamp(S.offset + (d - skillNow), -T.offsetRange, T.offsetRange);
        S.placed = true;
        S.placedAt = d;
        S.placeFirstTap = firstTap;
        S.placeClean = clean;
        S.placeAttempts = attempts;
        S.runsAtPlacement = S.runs;
        S.recent.Clear();   // the learner runs were learning, not the player's level
    }

    public float Percentile(float p) => Percentile(S.recent, p);

    public static float Percentile(List<float> runs, float p)
    {
        int n = runs != null ? runs.Count : 0;
        if (n == 0) return 0f;
        var a = new List<float>(runs);
        a.Sort();
        float x = Mathf.Clamp01(p) * (n - 1);
        int i = Mathf.FloorToInt(x);
        return i >= n - 1 ? a[n - 1] : Mathf.Lerp(a[i], a[i + 1], x - i);
    }
}
