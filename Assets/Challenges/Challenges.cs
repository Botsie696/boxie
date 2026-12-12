using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What a challenge asks for. Values are saved: never renumber.</summary>
public enum ChallengeKind
{
    LevelsInRun = 1,        // clear `target` levels in one run (from whichever level it started)
    CoinShareLevel = 2,     // grab `target` % of the coins laid in one level
    CoinShareLevels = 3,    // grab `target` % of the coins laid over `param` levels in a row
    CoinsInRun = 4,         // collect `target` coins in one run (any mode)
    ScoreInRun = 5,         // score `target` in one normal run
    DiamondsInRun = 6,      // earn `target` close-call diamonds in one run (any mode)
    StreakInRun = 7,        // a close-call streak of `target`
    ClearLevel = 8,         // clear level `param` (target 1)
    CoinsTotal = 9,         // `target` coins over any runs
    LevelsTotal = 10,       // clear `target` levels over any runs
    RunsTotal = 11,         // play `target` runs
    LevelPercent = 12,      // reach `target` % of the way through a level (any level, normal run)
    EquipSkin = 13,         // wear a character from the shop (not the starting cube)
    NewRecord = 14,         // beat your journey record (`target` times)
    CloseCallsTotal = 15,   // `target` close calls over any runs
    DailySetsDone = 16,     // finish all three daily challenges `target` times
    EndlessScoreLevels = 20,// score `param` in Endless on `target` different levels
    EndlessScore = 21,      // score `target` in one Endless run
    EndlessCoins = 22,      // `target` coins in one Endless run
    EndlessScoreOnLevel = 23,// score `target` in Endless on level `param`
    EndlessRuns = 24,       // play `target` Endless runs
    StarsTotal = 25,        // own `target` stars on the journey map (stars come from Endless)
}

[Serializable]
public class ChallengeState
{
    public int kind, target, param, tier;          // tier 0 easy, 1 medium, 2 hard
    public int rewardDiamonds, rewardCoins;
    public int progress, mask;                     // mask: levels done (EndlessScoreLevels)
    public bool done, seenPopup, seenDeath;
    public int doneOrder;
    public ChallengeKind Kind => (ChallengeKind)kind;
}

[Serializable]
public class ChallengeSave
{
    [Tooltip("Sets completed so far (the set on screen is setIndex + 1).")]
    public int setIndex;
    public List<ChallengeState> active = new List<ChallengeState>();
    [Tooltip("The set just completed, kept until the popup has played its finish (bonus, then the next set).")]
    public List<ChallengeState> finished = new List<ChallengeState>();
    public bool bonusPendingPopup, bonusPendingDeath;
    public int finishedSetNumber;
    public int doneCounter;
    [Tooltip("2 = the 12-04 order (starter set first). A save still on its untouched first set of the old order gets the starter set.")]
    public int version;
}

/// <summary>
/// Challenges: five at a time, each paying diamonds + coins by difficulty; all five pay a set bonus and the next set comes
/// (tweaks of the last, some steps harder). Rewards are paid the moment a challenge completes (saved at once); the popup
/// and the death screen only replay them (seenPopup / seenDeath). Progress is kept in memory and written at the end of
/// a run, on a completion and before the app is suspended.
/// </summary>
public static class ChallengeSystem
{
    public const int SetSize = 5;
    const int SetsVersion = 2;
    // 2026-12-11: diamonds cut ~10x (were 50/75/100 + 200 set bonus = a free revive per challenge) so revives lean on videos.
    public const int BonusDiamonds = 20, BonusCoins = 10000;
    static readonly int[] TierDiamonds = { 5, 8, 10 };

    /// <summary>2026-12-07 user: "dont give any diamonds when unlocking new levels, only challenges or daily rewards". The
    /// challenges that complete ON a door crossing (unlock N levels, clear level N, N levels in one run) made every new
    /// level pay +50-100 diamonds at its door, so they pay coins only. Every other challenge, the set bonus and the daily
    /// rewards / daily challenges (Daily315) keep their diamonds.</summary>
    public static bool PaysDiamonds(ChallengeKind k) =>
        k != ChallengeKind.LevelsTotal && k != ChallengeKind.ClearLevel && k != ChallengeKind.LevelsInRun;

    /// <summary>Old saves: a challenge not completed yet drops to today's diamonds - 0 for a door challenge (12-07), the
    /// cut tier value for the rest (12-11, was 50-100). Paid ones stay paid.</summary>
    static bool DropDoorDiamonds(List<ChallengeState> l)
    {
        bool changed = false;
        foreach (var c in l)
        {
            if (c == null || c.done || c.rewardDiamonds <= 0) continue;
            int want = PaysDiamonds((ChallengeKind)c.kind) ? TierDiamonds[Mathf.Clamp(c.tier, 0, TierDiamonds.Length - 1)] : 0;
            if (c.rewardDiamonds > want) { c.rewardDiamonds = want; changed = true; }
        }
        return changed;
    }
    static readonly int[] TierCoins = { 2000, 3500, 5000 };
    public static readonly string[] TierNames = { "EASY", "MEDIUM", "HARD" };

    /// <summary>A challenge was just completed (rewards already paid).</summary>
    public static event Action<ChallengeState> Completed;
    /// <summary>All five were done: the bonus is paid and the next set is in.</summary>
    public static event Action SetCompleted;
    public static event Action Changed;

    static bool soft, hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Completed = null; SetCompleted = null; Changed = null; soft = false; hooked = false; }

    public static ChallengeSave Save
    {
        get
        {
            SaveData d = SaveSystem.Data;
            if (d.challenges == null) d.challenges = new ChallengeSave();
            ChallengeSave s = d.challenges;
            if (s.active == null) s.active = new List<ChallengeState>();
            if (s.finished == null) s.finished = new List<ChallengeState>();
            if (s.active.Count == 0) { s.active = Generate(s.setIndex); s.version = SetsVersion; SaveSystem.MarkDirty(); }
            // Endless not open yet (EndlessGate): an Endless task handed out earlier and still untouched becomes another one
            if (!EndlessGate.Open && SwapEndless(s.active)) SaveSystem.MarkDirty();
            if (DropDoorDiamonds(s.active)) SaveSystem.MarkDirty();
            if (s.version < SetsVersion)
            {
                // the old first set (two HARD tasks + Endless) never touched: swap in the starter set
                bool fresh = s.setIndex == 0 && s.finished.Count == 0;
                foreach (var c in s.active) if (c.done || c.progress > 0) fresh = false;
                if (fresh) s.active = Generate(0);
                s.version = SetsVersion;
                SaveSystem.MarkDirty();
            }
            if (!hooked && Application.isPlaying) { hooked = true; SaveSystem.BeforeAppSuspend += Commit; }
            return s;
        }
    }

    public static List<ChallengeState> Active => Save.active;
    public static int SetNumber => Save.setIndex + 1;
    public static int DoneCount { get { int n = 0; foreach (var c in Active) if (c.done) n++; return n; } }

    /// <summary>Completed challenges the popup has not celebrated yet (finished set first).</summary>
    public static int UnseenCount
    {
        get
        {
            var s = Save; int n = 0;
            foreach (var c in s.finished) if (c.done && !c.seenPopup) n++;
            foreach (var c in s.active) if (c.done && !c.seenPopup) n++;
            return n + (s.bonusPendingPopup ? 1 : 0);
        }
    }

    /// <summary>Writes progress that changed since the last write.</summary>
    public static void Commit()
    {
        Daily315.Commit();
        if (!soft) return;
        soft = false;
        SaveSystem.MarkDirty();
    }

    // ------------------------------------------------------------------ reports (ChallengeTracker)

    /// <summary>A run-scoped value reached `value` (progress keeps the best). param &lt; 0 = any param.</summary>
    public static void ReportBest(ChallengeKind kind, int value, int param = -1)
    {
        Daily315.Report(kind, value, param, false);   // today's daily three (3.15, after the tutorial)
        var list = Active;
        for (int i = 0; i < list.Count; i++)
        {
            ChallengeState c = list[i];
            if (c.done || c.kind != (int)kind || (param >= 0 && c.param != param)) continue;
            if (value <= c.progress) continue;
            c.progress = value;
            soft = true;
            Check(c);
            if (list != Active) return;   // the set just rolled over
        }
    }

    /// <summary>A running total grew by `delta`.</summary>
    public static void ReportAdd(ChallengeKind kind, int delta)
    {
        if (delta <= 0) return;
        Daily315.Report(kind, delta, -1, true);
        var list = Active;
        for (int i = 0; i < list.Count; i++)
        {
            ChallengeState c = list[i];
            if (c.done || c.kind != (int)kind) continue;
            c.progress += delta;
            soft = true;
            Check(c);
            if (list != Active) return;
        }
    }

    /// <summary>An Endless run on `level` is at `score`.</summary>
    public static void ReportEndless(int level, int score)
    {
        ReportBest(ChallengeKind.EndlessScore, score);
        ReportBest(ChallengeKind.EndlessScoreOnLevel, score, level);
        var list = Active;
        for (int i = 0; i < list.Count; i++)
        {
            ChallengeState c = list[i];
            if (c.done || c.Kind != ChallengeKind.EndlessScoreLevels || score < c.param || level < 1 || level > 30) continue;
            int bit = 1 << level;
            if ((c.mask & bit) != 0) continue;
            c.mask |= bit;
            c.progress = PopCount(c.mask);
            soft = true;
            Check(c);
            if (list != Active) return;
        }
    }

    static int PopCount(int m) { int n = 0; while (m != 0) { n += m & 1; m >>= 1; } return n; }

    static void Check(ChallengeState c)
    {
        if (c.done || c.progress < c.target) return;
        var s = Save;
        c.progress = c.target;
        c.done = true;
        c.seenPopup = c.seenDeath = false;
        c.doneOrder = ++s.doneCounter;
        SaveSystem.AddDiamonds(c.rewardDiamonds);
        SaveSystem.AddCoins(c.rewardCoins);
        soft = false;
        Completed?.Invoke(c);

        bool all = true;
        foreach (var a in s.active) if (!a.done) { all = false; break; }
        if (all)
        {
            // anything an older finished set still had unseen is folded in (it was paid long ago)
            s.finished = s.active;
            s.finishedSetNumber = s.setIndex + 1;
            s.bonusPendingPopup = s.bonusPendingDeath = true;
            SaveSystem.AddDiamonds(BonusDiamonds);
            SaveSystem.AddCoins(BonusCoins);
            s.setIndex++;
            s.active = Generate(s.setIndex);
            SetCompleted?.Invoke();
        }
        SaveSystem.MarkDirty();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ seen flags

    public static void MarkSeenPopup(ChallengeState c) { if (c != null && !c.seenPopup) { c.seenPopup = true; soft = true; } }
    public static void MarkSeenDeath(ChallengeState c) { if (c != null && !c.seenDeath) { c.seenDeath = true; soft = true; } }

    /// <summary>The popup has shown the finished set's ending: drop it (the active set shows from now on).</summary>
    public static void ClearFinished()
    {
        var s = Save;
        foreach (var c in s.finished) c.seenPopup = c.seenDeath = true;
        s.finished.Clear();
        s.bonusPendingPopup = false;
        s.bonusPendingDeath = false;
        SaveSystem.MarkDirty();
    }

    public static void ClearBonusDeath() { var s = Save; if (s.bonusPendingDeath) { s.bonusPendingDeath = false; soft = true; } }

    /// <summary>Completions the death screen has not shown yet, oldest first.</summary>
    public static List<ChallengeState> UnseenOnDeath()
    {
        var s = Save;
        var r = new List<ChallengeState>();
        foreach (var c in s.finished) if (c.done && !c.seenDeath) r.Add(c);
        foreach (var c in s.active) if (c.done && !c.seenDeath) r.Add(c);
        r.Sort((a, b) => a.doneOrder.CompareTo(b.doneOrder));
        return r;
    }

    /// <summary>Unpaid rewards still to be counted up on screen (the wallet already holds them).</summary>
    public static void PendingPopupRewards(out int diamonds, out int coins)
    {
        var s = Save; diamonds = coins = 0;
        foreach (var c in s.finished) if (c.done && !c.seenPopup) { diamonds += c.rewardDiamonds; coins += c.rewardCoins; }
        foreach (var c in s.active) if (c.done && !c.seenPopup) { diamonds += c.rewardDiamonds; coins += c.rewardCoins; }
        if (s.bonusPendingPopup) { diamonds += BonusDiamonds; coins += BonusCoins; }
    }

    // ------------------------------------------------------------------ text

    public static bool IsEndless(ChallengeState c) => c.kind >= 20;
    /// <summary>"RUN", "ENDLESS" or "ANY MODE".</summary>
    public static string ModeTag(ChallengeState c)
    {
        switch (c.Kind)
        {
            case ChallengeKind.CoinsInRun: case ChallengeKind.DiamondsInRun: case ChallengeKind.StreakInRun:
            case ChallengeKind.CoinsTotal: case ChallengeKind.RunsTotal: case ChallengeKind.CloseCallsTotal: return "ANY MODE";
            case ChallengeKind.EquipSkin: return "SHOP";
            case ChallengeKind.DailySetsDone: return "DAILY";
            default: return IsEndless(c) ? "ENDLESS" : "LEVELS";
        }
    }

    public static string Title(ChallengeState c)
    {
        switch (c.Kind)
        {
            case ChallengeKind.LevelsInRun: return $"Clear {c.target} levels in one run";
            case ChallengeKind.CoinShareLevel: return $"Grab {c.target}% of the coins in a level";
            case ChallengeKind.CoinShareLevels: return $"Grab {c.target}% of the coins in {c.param} levels in a row";
            case ChallengeKind.CoinsInRun: return $"Collect {c.target:N0} coins in one run";
            case ChallengeKind.ScoreInRun: return $"Score {c.target} in one run";
            case ChallengeKind.DiamondsInRun: return $"Earn {c.target} diamonds in one run";
            case ChallengeKind.StreakInRun: return $"Hit a {c.target}x close-call streak";
            case ChallengeKind.ClearLevel: return $"Clear level {c.param}";
            case ChallengeKind.CoinsTotal: return $"Collect {c.target:N0} coins in total";
            case ChallengeKind.LevelsTotal: return c.target == 1 ? "Clear a level" : $"Clear {c.target} levels in total";
            case ChallengeKind.RunsTotal: return $"Play {c.target} runs";
            case ChallengeKind.LevelPercent: return $"Get {c.target}% through a level";
            case ChallengeKind.EquipSkin: return "Wear a character from the Shop";
            case ChallengeKind.NewRecord: return c.target == 1 ? "Beat your record" : $"Beat your record {c.target} times";
            case ChallengeKind.CloseCallsTotal: return $"Make {c.target} close calls";
            case ChallengeKind.DailySetsDone: return c.target == 1 ? "Finish the daily challenges" : $"Finish the daily challenges {c.target} times";
            case ChallengeKind.StarsTotal: return $"Own {c.target} stars";
            case ChallengeKind.EndlessScoreLevels: return c.target == 1 ? $"Score {c.param} in Endless" : $"Score {c.param} in Endless on {c.target} levels";
            case ChallengeKind.EndlessScore: return $"Score {c.target} in one Endless run";
            case ChallengeKind.EndlessCoins: return $"Collect {c.target} coins in one Endless run";
            case ChallengeKind.EndlessScoreOnLevel: return $"Score {c.target} in Endless on level {c.param}";
            case ChallengeKind.EndlessRuns: return $"Play {c.target} Endless runs";
        }
        return "?";
    }

    /// <summary>One short help line under the title.</summary>
    public static string Hint(ChallengeState c)
    {
        switch (c.Kind)
        {
            case ChallengeKind.LevelsInRun: return "Start at any level, go through portals without dying";
            case ChallengeKind.CoinShareLevel: return $"Level 1 holds about {LevelCoinsApprox}: grab {LevelCoinsApprox * c.target / 100}+ there";
            case ChallengeKind.CoinShareLevels: return $"About {LevelCoinsApprox * c.param * c.target / 100} coins over levels 1-{c.param} - clear them all";
            case ChallengeKind.ScoreInRun: return "A revive keeps the run going";
            case ChallengeKind.DiamondsInRun: case ChallengeKind.StreakInRun: return "Pass obstacles as late as you dare";
            case ChallengeKind.ClearLevel: return $"Start at level {c.param} and reach its portal";
            case ChallengeKind.EndlessScoreLevels: return "Different levels each time - tap ENDLESS (the infinity sign)";
            case ChallengeKind.EndlessScoreOnLevel: return "Tap ENDLESS (the infinity sign) on that level";
            case ChallengeKind.EndlessScore: case ChallengeKind.EndlessCoins: case ChallengeKind.EndlessRuns: return "Any level - tap ENDLESS (the infinity sign)";
            case ChallengeKind.StarsTotal: return "Endless runs win stars - tap ENDLESS on a level";
            case ChallengeKind.LevelPercent: return Scene316.Active ? "The % shows at the top as you run" : "The % shows when a run ends";
            case ChallengeKind.NewRecord: return "Get further than ever on your journey";
            case ChallengeKind.CloseCallsTotal: return "Pass obstacles as late as you dare";
            default: return "";
        }
    }

    /// <summary>"2/3", "74%/90%" ... (short: it sits beside the bar)</summary>
    public static string ProgressText(ChallengeState c)
    {
        if (c.Kind == ChallengeKind.CoinShareLevel || c.Kind == ChallengeKind.CoinShareLevels || c.Kind == ChallengeKind.LevelPercent) return $"{c.progress}%/{c.target}%";
        if (c.Kind == ChallengeKind.ClearLevel || c.Kind == ChallengeKind.EquipSkin) return c.done ? "1/1" : "0/1";
        return $"{c.progress:N0}/{c.target:N0}";
    }

    public static float Progress01(ChallengeState c) => c.done ? 1f : Mathf.Clamp01(c.target > 0 ? (float)c.progress / c.target : 0f);

    /// <summary>Coins laid in a 40-leg level of 3.12 (measured 188 and 167 on levels 1 and 2; ~4.4 per leg). Hints only.</summary>
    public static int LevelCoinsApprox = 175;

    // ------------------------------------------------------------------ sets

    static ChallengeState Make(ChallengeKind k, int tier, int target, int param = 0)
    {
        tier = Mathf.Clamp(tier, 0, 2);
        return new ChallengeState { kind = (int)k, tier = tier, target = Mathf.Max(1, target), param = param, rewardDiamonds = PaysDiamonds(k) ? TierDiamonds[tier] : 0, rewardCoins = TierCoins[tier] };
    }

    /// <summary>The five challenges of set `index` (0-based). The first six are authored (a starter set first), then they keep stepping up.</summary>
    public static List<ChallengeState> Generate(int index)
    {
        int hi = Mathf.Max(1, SaveSystem.RealHighestCheckpoint);   // unlocked levels: Endless and "clear level N" stay achievable
        int lvl = Mathf.Clamp(hi, 1, 14);
        var l = new List<ChallengeState>();
        switch (index)
        {
            case 0:   // starter: five quick wins for the first session or two
                l.Add(Make(ChallengeKind.RunsTotal, 0, 3));
                l.Add(Make(ChallengeKind.LevelPercent, 0, 50));
                l.Add(Make(ChallengeKind.LevelsTotal, 0, 1));
                l.Add(Make(ChallengeKind.CoinsTotal, 0, 150));
                l.Add(Make(ChallengeKind.EquipSkin, 1, 1));
                break;
            case 1:   // getting going: the next level, a first streak, a first Endless run
                l.Add(Make(ChallengeKind.ClearLevel, 1, 1, Mathf.Clamp(hi, 1, 14)));
                l.Add(Make(ChallengeKind.CoinsInRun, 0, 100));
                l.Add(Make(ChallengeKind.StreakInRun, 0, 3));
                l.Add(Make(ChallengeKind.EndlessScore, 0, 50));
                l.Add(Make(ChallengeKind.CloseCallsTotal, 1, 15));
                break;
            case 2:
                l.Add(Make(ChallengeKind.CoinShareLevel, 1, 80));
                l.Add(Make(ChallengeKind.ScoreInRun, 1, 120));
                l.Add(Make(ChallengeKind.NewRecord, 0, 2));
                l.Add(Make(ChallengeKind.DiamondsInRun, 1, 15));
                l.Add(Make(ChallengeKind.StarsTotal, 1, 3));
                break;
            case 3:   // the old first set, now that the player knows the game
                l.Add(Make(ChallengeKind.LevelsInRun, 2, 3));
                l.Add(Make(ChallengeKind.CoinShareLevels, 2, 90, 2));
                l.Add(Make(ChallengeKind.EndlessScoreLevels, 1, Mathf.Min(3, hi), 100));
                l.Add(Make(ChallengeKind.CoinsTotal, 0, 600));
                l.Add(Make(ChallengeKind.DailySetsDone, 0, 1));
                break;
            case 4:
                l.Add(Make(ChallengeKind.LevelsInRun, 2, 4));
                l.Add(Make(ChallengeKind.EndlessCoins, 1, 80));
                l.Add(Make(ChallengeKind.StreakInRun, 1, 5));
                l.Add(Make(ChallengeKind.RunsTotal, 0, 5));
                l.Add(Make(ChallengeKind.ClearLevel, 1, 1, lvl));
                break;
            case 5:
                l.Add(Make(ChallengeKind.CoinShareLevels, 2, 90, 3));
                l.Add(Make(ChallengeKind.EndlessScoreOnLevel, 1, 150, Mathf.Min(hi, 3)));
                l.Add(Make(ChallengeKind.ScoreInRun, 2, 200));
                l.Add(Make(ChallengeKind.LevelsTotal, 0, 6));
                l.Add(Make(ChallengeKind.EndlessRuns, 0, 3));
                break;
            default:
                Procedural(index - 6, hi, lvl, l);
                break;
        }
        if (!EndlessGate.Open) SwapEndless(l);
        return l;
    }

    // Stand-ins for Endless tasks while Endless is not open (EndlessGate), easiest first: kinds the set does not hold yet.
    static readonly ChallengeKind[] NoEndless =
    {
        ChallengeKind.RunsTotal, ChallengeKind.CloseCallsTotal, ChallengeKind.CoinsInRun, ChallengeKind.StreakInRun,
        ChallengeKind.ScoreInRun, ChallengeKind.CoinsTotal, ChallengeKind.DiamondsInRun,
    };

    static int StandInTarget(ChallengeKind k, int tier)
    {
        switch (k)
        {
            case ChallengeKind.RunsTotal: return 3 + 2 * tier;
            case ChallengeKind.CloseCallsTotal: return 10 + 5 * tier;
            case ChallengeKind.CoinsInRun: return 80 + 40 * tier;
            case ChallengeKind.StreakInRun: return 3 + tier;
            case ChallengeKind.ScoreInRun: return 80 + 60 * tier;
            case ChallengeKind.CoinsTotal: return 300 + 300 * tier;
            default: return 10 + 5 * tier;   // DiamondsInRun
        }
    }

    /// <summary>Untouched Endless tasks in the list become stand-ins of the same tier. True if any changed.</summary>
    public static bool SwapEndless(List<ChallengeState> l)
    {
        bool any = false;
        for (int i = 0; i < l.Count; i++)
        {
            ChallengeState c = l[i];
            if (c == null || c.done || c.progress > 0 || !EndlessGate.IsEndlessKind(c.Kind)) continue;
            foreach (ChallengeKind k in NoEndless)
            {
                if (l.Exists(o => o != null && o.kind == (int)k)) continue;
                l[i] = Make(k, c.tier, StandInTarget(k, c.tier));
                any = true;
                break;
            }
        }
        return any;
    }

    // Round r = 0, 1, 2 ...: one "levels in a row" challenge, one Endless, one easy total, two more - all different kinds.
    static void Procedural(int r, int hi, int lvl, List<ChallengeState> l)
    {
        var rng = new System.Random(9173 + r * 7919);
        int step = Mathf.Min(r, 8);   // stops growing so everything stays achievable

        // 1. levels in a row
        switch (r % 3)
        {
            case 0: l.Add(Make(ChallengeKind.LevelsInRun, 2, 3 + Mathf.Min(step / 2, 3))); break;          // 3 .. 6
            case 1: l.Add(Make(ChallengeKind.CoinShareLevels, 2, 90, 2 + (step / 3) % 2)); break;      // 2 or 3 levels
            default: l.Add(Make(ChallengeKind.ClearLevel, 1, 1, Mathf.Clamp(lvl - rng.Next(0, 2), 1, 14))); break;
        }
        // 2. Endless
        switch (rng.Next(0, 4))
        {
            case 0: l.Add(Make(ChallengeKind.EndlessScoreLevels, 2, Mathf.Min(3 + step / 4, hi), 100 + 25 * (step % 3))); break;
            case 1: l.Add(Make(ChallengeKind.EndlessScore, 1, 100 + 25 * (step % 5))); break;
            case 2: l.Add(Make(ChallengeKind.EndlessCoins, 1, 80 + 20 * (step % 4))); break;
            default: l.Add(Make(ChallengeKind.EndlessScoreOnLevel, 1, 120 + 20 * (step % 4), 1 + rng.Next(0, hi))); break;
        }
        // 3. an easy total
        switch (rng.Next(0, 7))
        {
            case 0: l.Add(Make(ChallengeKind.CoinsTotal, 0, 800 + 200 * (step % 4))); break;
            case 1: l.Add(Make(ChallengeKind.LevelsTotal, 0, 5 + step % 4)); break;
            case 2: l.Add(Make(ChallengeKind.RunsTotal, 0, 5 + step % 3)); break;
            case 3: l.Add(Make(ChallengeKind.CloseCallsTotal, 0, 25 + 5 * (step % 4))); break;
            case 4: l.Add(Make(ChallengeKind.DailySetsDone, 0, 1 + step % 2)); break;
            case 5: l.Add(Make(ChallengeKind.NewRecord, 0, 1 + step % 2)); break;
            default: l.Add(Make(ChallengeKind.EndlessRuns, 0, 3 + step % 2)); break;
        }
        // 4 + 5. two of the run skills
        var pool = new List<ChallengeKind> { ChallengeKind.CoinShareLevel, ChallengeKind.CoinsInRun, ChallengeKind.ScoreInRun, ChallengeKind.DiamondsInRun, ChallengeKind.StreakInRun };
        for (int n = 0; n < 2; n++)
        {
            ChallengeKind k = pool[rng.Next(0, pool.Count)];
            pool.Remove(k);
            switch (k)
            {
                case ChallengeKind.CoinShareLevel: l.Add(Make(k, step >= 4 ? 2 : 1, step >= 4 ? 90 : 80)); break;
                case ChallengeKind.CoinsInRun: l.Add(Make(k, 1, 150 + 50 * (step % 5))); break;
                case ChallengeKind.ScoreInRun: l.Add(Make(k, step >= 3 ? 2 : 1, 150 + 25 * (step % 5))); break;
                case ChallengeKind.DiamondsInRun: l.Add(Make(k, 1, 15 + 5 * (step % 4))); break;
                default: l.Add(Make(k, 1, 4 + step % 4)); break;
            }
        }
    }
}
