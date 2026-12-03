using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>Saved Auto state (persistentDataPath/difficulty312.json). Separate from skill311.json.</summary>
[Serializable]
public class AutoSave312
{
    public const int Levels = 17;   // index = checkpoint (1-based), as SkillSave311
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

    public void Fix()
    {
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
    public int window = 10;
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
    public float gainRun = 0.25f;
    [Tooltip("D per ln(median / band edge) when the median is outside the band.")]
    public float gainMedian = 0.6f;
    [Tooltip("D per ln(strong / strongHigh) when strong runs go past strongHigh.")]
    public float gainStrong = 0.3f;
    [Tooltip("Easing moves this much faster than hardening (frustration costs more than boredom).")]
    public float easeBias = 1.35f;
    [Tooltip("Most D a single run can move (harder / easier).")]
    public float maxHarden = 0.35f, maxEase = 0.6f;
    [Tooltip("The first runs learn this much faster (find the player's level quickly).")]
    public int fastRuns = 5;
    public float fastScale = 1.6f;
    [Tooltip("Run-length offset never leaves +-this.")]
    public float offsetRange = 6f;
    [Tooltip("This many runs in a row under quickDeathSeconds: ease at once by quickDeathEase.")]
    public int quickDeathStreak = 3;
    public float quickDeathSeconds = 20f, quickDeathEase = 0.5f;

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
/// The level equalizer nudges each level by levelEta x (cleared - typical clear rate), so a level the player dies in
/// far more than the others gets gentler and a level they always walk through gets firmer, within +-levelRange.
///
/// NEW PLAYERS (fresh install = Auto): everything starts at newPlayerLevel (Easy, 2.5) and level 1 is the LEARNER level
/// until it is cleared once: D firstLevelStart (0.5, minus firstLevelMercy per failed try), single half turns only,
/// legs x(1 + learnerDurAdd). Its first clear PLACES the player (Placement): base + quick first taps + clean corners -
/// failed tries, about 0-1 for a struggling newcomer, ~2 typical, ~4+ for someone who plays like an expert from the start.
/// Learner runs never feed the run-length or clear-rate controllers (they are learning, not their level).
/// </summary>
public class AutoDifficulty312
{
    public readonly AutoTuning312 T;
    public readonly AutoSave312 S;

    public AutoDifficulty312(AutoTuning312 t, AutoSave312 s) { T = t ?? new AutoTuning312(); S = s ?? new AutoSave312(); S.Fix(); }

    public float Centre => Mathf.Clamp(T.centreSeconds, T.targetLow, T.targetHigh);

    /// <summary>The player's level, 0..10 (what the pause screen shows).</summary>
    public float Skill(float eloTier, int eloLegs)
    {
        float conf = Mathf.Clamp01(eloLegs / Mathf.Max(1f, T.eloConfidenceLegs));
        float baseD = Mathf.Lerp(T.newPlayerLevel, 5f, conf) + 2.5f * Mathf.Clamp(eloTier, -2f, 2f) * conf;
        return Mathf.Clamp(baseD + S.offset, 0f, 10f);
    }

    public float LevelFor(int checkpoint, float eloTier, int eloLegs, int mercy)
    {
        int c = Mathf.Clamp(checkpoint, 0, AutoSave312.Levels - 1);
        float d = Skill(eloTier, eloLegs) + S.levelOffset[c] - Mathf.Max(0, mercy) * T.mercyLevel;
        return Mathf.Clamp(d, T.minLevel, T.maxLevel);
    }

    /// <summary>A finished run (seconds alive, pauses excluded). `auto` = it was played in Auto (only those teach).</summary>
    public void OnRun(float seconds, bool auto)
    {
        if (seconds < T.minRunSeconds) return;
        S.allRuns++;
        S.bestRun = Mathf.Max(S.bestRun, seconds);
        S.avgRunEma = S.avgRunEma < 0f ? seconds : Mathf.Lerp(S.avgRunEma, seconds, 0.15f);
        if (!auto) return;

        S.recent.Add(seconds);
        while (S.recent.Count > Mathf.Max(3, T.window)) S.recent.RemoveAt(0);
        S.runs++;

        float delta = T.gainRun * Mathf.Log(seconds / Centre);
        int n = S.recent.Count;
        if (n >= 3)
        {
            float med = Percentile(0.5f);
            if (med < T.targetLow) delta += T.gainMedian * Mathf.Log(med / T.targetLow);
            else if (med > T.targetHigh) delta += T.gainMedian * Mathf.Log(med / T.targetHigh);
        }
        if (n >= 5)
        {
            float p80 = Percentile(0.8f);
            if (p80 > T.strongHigh) delta += T.gainStrong * Mathf.Log(p80 / T.strongHigh);
        }
        if (n >= T.quickDeathStreak)
        {
            bool streak = true;
            for (int i = n - T.quickDeathStreak; i < n; i++) if (S.recent[i] >= T.quickDeathSeconds) { streak = false; break; }
            if (streak) delta -= T.quickDeathEase;
        }
        if (delta < 0f) delta *= T.easeBias;
        bool fast = S.runs - S.runsAtPlacement <= T.fastRuns;
        if (fast) delta *= T.fastScale;
        delta = Mathf.Clamp(delta, -T.maxEase * (fast ? T.fastScale : 1f), T.maxHarden * (fast ? T.fastScale : 1f));
        S.offset = Mathf.Clamp(S.offset + delta, -T.offsetRange, T.offsetRange);
    }

    /// <summary>A level attempt ended: cleared (door crossed) or died in it. Auto runs only.</summary>
    public void OnLevel(int checkpoint, bool cleared, bool learner = false)
    {
        int c = Mathf.Clamp(checkpoint, 1, AutoSave312.Levels - 1);
        S.levelAttempts[c]++;
        if (cleared) S.levelClears[c]++;
        if (learner) return;   // the learner level 1 is counted, never taken as the player's clear rate
        float r = cleared ? 1f : 0f;
        S.clearRateEma = Mathf.Lerp(S.clearRateEma, r, 0.08f);
        S.levelOffset[c] = Mathf.Clamp(S.levelOffset[c] + T.levelEta * (r - S.clearRateEma), -T.levelRange, T.levelRange);
    }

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

    public float Percentile(float p)
    {
        int n = S.recent.Count;
        if (n == 0) return 0f;
        var a = new List<float>(S.recent);
        a.Sort();
        float x = Mathf.Clamp01(p) * (n - 1);
        int i = Mathf.FloorToInt(x);
        return i >= n - 1 ? a[n - 1] : Mathf.Lerp(a[i], a[i + 1], x - i);
    }
}
