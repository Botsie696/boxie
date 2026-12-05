using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Game scene (added by CheckpointRunController): feeds a run's numbers to ChallengeSystem as they happen, so challenges
/// complete mid-run (two or more in one run is fine), and banks the run's close-call diamonds into the wallet.
///
///   run       begins when the runner starts moving; ends when the game-over screen comes up (a revive keeps it going) or
///             on a restart / leaving the scene. A run started at level L counts levels from L: the entrance door is not one.
///   level     a door crossing clears the level before it. Its coins = coins picked up since the previous door; the coins
///             it had = what its legs held as they were laid (gen.LegFinalized, before any pickup).
///   coins     only pickups while the runner moves count (a coin doubler raising the count after death does not).
///   diamonds  what is left of the run's gen.Diamonds (after a revive's price) goes to SaveSystem once the run ends.
/// </summary>
[DefaultExecutionOrder(1100)]
public class ChallengeTracker : MonoBehaviour
{
    DynamicPathGenerator gen;
    CubeRailRunner runner;
    PortalZoneController zones;
    CheckpointRunController crc;
    RunnerHUD hud;
    CoinCollector collector;

    readonly Dictionary<int, int> coinsBySerial = new Dictionary<int, int>();
    readonly List<int> levelGot = new List<int>(), levelHad = new List<int>();

    bool inRun, endless;
    int startLevel, level, endlessLevel;
    int levelsCleared, coinsRun, coinsAtLevel, levelStartSerial, lastCoins, lastScore = -1;
    int diamondsEarned, bestStreak, bankedDiamonds;
    int furthestBefore, bestLevelPct;
    CheckpointSet set;

    /// <summary>Close-call diamonds this run has banked (the death screen shows them).</summary>
    public int RunDiamonds => gen != null ? gen.Diamonds : 0;
    public int LevelsClearedThisRun => levelsCleared;
    /// <summary>This run's close-call diamonds not yet added to the wallet (SaveSystem.Diamonds).</summary>
    public int UnbankedDiamonds => gen != null ? Mathf.Max(0, gen.Diamonds - bankedDiamonds) : 0;

    void Start()
    {
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner = FindFirstObjectByType<CubeRailRunner>();
        zones = FindFirstObjectByType<PortalZoneController>();
        crc = GetComponent<CheckpointRunController>();
        if (runner != null) { hud = runner.GetComponent<RunnerHUD>(); collector = runner.GetComponent<CoinCollector>(); }
        if (gen != null) { gen.LegFinalized += OnLeg; gen.CloseCallAwarded += OnCloseCall; }
        if (zones != null) zones.DoorCrossed += OnDoor;
        set = crc != null ? StartLevelAB.Map(crc.checkpoints) : null;
        if (set == null) { var dir = FindFirstObjectByType<LookTransitionDirector>(); set = dir != null ? StartLevelAB.Map(dir.checkpoints) : null; }
        SaveSystem.BeforeAppSuspend += OnSuspend;
        var _ = ChallengeSystem.Save;   // makes sure a set exists
    }

    void OnDestroy()
    {
        if (gen != null) { gen.LegFinalized -= OnLeg; gen.CloseCallAwarded -= OnCloseCall; }
        if (zones != null) zones.DoorCrossed -= OnDoor;
        SaveSystem.BeforeAppSuspend -= OnSuspend;
        if (inRun) BankDiamonds();
        ChallengeSystem.Commit();
    }

    void OnSuspend()
    {
        if (!inRun) return;
        ChallengeSystem.Commit();
    }

    void OnLeg(DynamicPathGenerator.Segment seg)
    {
        if (seg == null || gen == null) return;
        coinsBySerial[seg.serial] = gen.CoinsOnSegment(seg);
    }

    int CurrentSerial => gen != null && gen.PlayerSegment != null ? gen.PlayerSegment.serial : 0;
    bool PanelUp => hud != null && hud.GameOverPanelRect != null && hud.GameOverPanelRect.gameObject.activeInHierarchy;

    void Update()
    {
        if (runner == null || gen == null) return;
        if (collector == null) collector = runner.GetComponent<CoinCollector>();

        if (!inRun)
        {
            if (runner.IsRunning && !PanelUp) BeginRun();
            else return;
        }

        if (runner.IsRebuilding) { EndRun(false); return; }
        if (PanelUp) { EndRun(true); return; }

        // coins: only what is picked up while running
        int c = collector != null ? collector.currentScore : 0;
        if (c < lastCoins) lastCoins = c;
        if (c > lastCoins)
        {
            int d = c - lastCoins;
            lastCoins = c;
            if (runner.IsRunning)
            {
                coinsRun += d;
                ChallengeSystem.ReportBest(ChallengeKind.CoinsInRun, coinsRun);
                ChallengeSystem.ReportAdd(ChallengeKind.CoinsTotal, d);
                if (endless) ChallengeSystem.ReportBest(ChallengeKind.EndlessCoins, coinsRun);
            }
        }

        int s = gen.DisplayScore;
        if (s != lastScore && runner.IsRunning)
        {
            lastScore = s;
            if (endless) ChallengeSystem.ReportEndless(endlessLevel, s);
            else { ChallengeSystem.ReportBest(ChallengeKind.ScoreInRun, s); ReportLevelPercent(); }
        }
    }

    void BeginRun()
    {
        inRun = true;
        endless = EndlessRun.Active;
        endlessLevel = EndlessRun.Level;
        startLevel = crc != null ? crc.StartCheckpoint : 1;
        level = startLevel;
        levelsCleared = coinsRun = coinsAtLevel = diamondsEarned = bestStreak = bankedDiamonds = 0;
        lastCoins = collector != null ? collector.currentScore : 0;
        lastScore = -1;
        levelStartSerial = CurrentSerial;
        levelGot.Clear(); levelHad.Clear();
        furthestBefore = JourneyProgress.Furthest;
        bestLevelPct = 0;
    }

    // How far through its level the runner is (normal runs; the last level has no door ahead, so it is not counted).
    void ReportLevelPercent()
    {
        if (set == null || gen == null) return;
        int s = gen.Score, count = set.Count, lv = 0;
        for (int k = 1; k <= count; k++) if (set.NominalLeg(k) <= s) lv = k;
        if (lv < 1 || lv >= count) return;
        int a = set.NominalLeg(lv), b = set.NominalLeg(lv + 1);
        int pct = Mathf.Clamp((s - a) * 100 / Mathf.Max(1, b - a), 0, 100);
        if (pct <= bestLevelPct) return;
        bestLevelPct = pct;
        ChallengeSystem.ReportBest(ChallengeKind.LevelPercent, pct);
    }

    void EndRun(bool counted)
    {
        if (!inRun) return;
        inRun = false;
        BankDiamonds();
        if (counted)
        {
            ChallengeSystem.ReportAdd(ChallengeKind.RunsTotal, 1);
            if (endless) ChallengeSystem.ReportAdd(ChallengeKind.EndlessRuns, 1);
            else if (gen != null && gen.Score > furthestBefore) ChallengeSystem.ReportAdd(ChallengeKind.NewRecord, 1);   // further than ever
        }
        ChallengeSystem.Commit();
    }

    void BankDiamonds()
    {
        if (gen == null) return;
        int d = gen.Diamonds - bankedDiamonds;
        if (d > 0) { SaveSystem.AddDiamonds(d); bankedDiamonds += d; }
    }

    void OnCloseCall(int points, int streak, int total)
    {
        if (!inRun) return;
        diamondsEarned += points;   // diamonds this close call paid (equals the streak outside 3.15)
        if (streak > bestStreak) bestStreak = streak;
        ChallengeSystem.ReportAdd(ChallengeKind.CloseCallsTotal, 1);
        ChallengeSystem.ReportBest(ChallengeKind.DiamondsInRun, diamondsEarned);
        ChallengeSystem.ReportBest(ChallengeKind.StreakInRun, bestStreak);
    }

    void OnDoor(int portal)
    {
        if (!inRun || endless) return;
        int entered = portal + 1;
        int exitSerial = gen != null && gen.PortalExitSegment != null ? gen.PortalExitSegment.serial : CurrentSerial;
        if (entered <= level)
        {
            // the checkpoint start's own entrance (or a repeat): only the level's baseline moves
            levelStartSerial = exitSerial;
            coinsAtLevel = coinsRun;
            return;
        }
        int cleared = entered - 1;
        level = entered;
        levelsCleared++;

        int got = coinsRun - coinsAtLevel, had = 0;
        for (int sr = levelStartSerial; sr < exitSerial; sr++) if (coinsBySerial.TryGetValue(sr, out int n)) had += n;
        had = Mathf.Max(had, got);
        levelGot.Add(got); levelHad.Add(had);
        levelStartSerial = exitSerial;
        coinsAtLevel = coinsRun;

        ChallengeSystem.ReportBest(ChallengeKind.LevelsInRun, levelsCleared);
        ChallengeSystem.ReportAdd(ChallengeKind.LevelsTotal, 1);
        ChallengeSystem.ReportBest(ChallengeKind.ClearLevel, 1, cleared);
        if (had >= 10) ChallengeSystem.ReportBest(ChallengeKind.CoinShareLevel, got * 100 / had);
        for (int k = 2; k <= 4 && k <= levelGot.Count; k++)
        {
            int g = 0, h = 0;
            for (int i = levelGot.Count - k; i < levelGot.Count; i++) { g += levelGot[i]; h += levelHad[i]; }
            if (h >= 10 * k) ChallengeSystem.ReportBest(ChallengeKind.CoinShareLevels, g * 100 / h, k);
        }
        if (Debug.isDebugBuild) Debug.Log($"[Challenges] cleared level {cleared}: coins {got}/{had}, levels this run {levelsCleared}");
    }
}
