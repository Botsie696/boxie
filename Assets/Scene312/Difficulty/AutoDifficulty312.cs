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
    [Tooltip("D a brand-new player starts at (5 = as designed): a gentle first impression.")]
    public float newPlayerLevel = 4f;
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
        if (S.runs <= T.fastRuns) delta *= T.fastScale;
        delta = Mathf.Clamp(delta, -T.maxEase * (S.runs <= T.fastRuns ? T.fastScale : 1f), T.maxHarden * (S.runs <= T.fastRuns ? T.fastScale : 1f));
        S.offset = Mathf.Clamp(S.offset + delta, -T.offsetRange, T.offsetRange);
    }

    /// <summary>A level attempt ended: cleared (door crossed) or died in it. Auto runs only.</summary>
    public void OnLevel(int checkpoint, bool cleared)
    {
        int c = Mathf.Clamp(checkpoint, 1, AutoSave312.Levels - 1);
        S.levelAttempts[c]++;
        if (cleared) S.levelClears[c]++;
        float r = cleared ? 1f : 0f;
        S.clearRateEma = Mathf.Lerp(S.clearRateEma, r, 0.08f);
        S.levelOffset[c] = Mathf.Clamp(S.levelOffset[c] + T.levelEta * (r - S.clearRateEma), -T.levelRange, T.levelRange);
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
