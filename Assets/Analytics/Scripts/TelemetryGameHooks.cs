using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// The gameplay side of analytics. Listens to the game (events it already raises + a cheap look at the runner's state each
// frame), so no gameplay script was edited for it:
//
//   run_start / run_end             every run: level, score, seconds, coins, close calls, rescues, fps, why it ended
//   level_start / level_end         Firebase's game events (level_end success 1 = door crossed, 0 = died on it)
//   level_first_clear               first time a level is cleared: attempts, deaths, minutes and difficulty it took
//   level_progress                  first time 10/25/50/75/90 % through level 1 / 2 (how far new players get)
//   level_up                        a new level unlocked on the journey map
//   post_score                      a new personal best
//   death_streak                    5 / 10 / 20 / 40 deaths in a row without clearing (frustration -> churn risk)
//   quit_after_death                the app left within 20 s of a death without another go (rage quit)
//   quit_mid_run                    the app left in the middle of a run
//   perf_low_fps                    a run averaged under 40 fps (once per session)
//   earn_virtual_currency / spend_virtual_currency   wallet in / out (coins, diamonds) with source / item
//   skin_unlock / skin_equip        characters bought / worn
//   challenge_complete / challenge_set_complete
//   difficulty_change, tutorial_begin / tutorial_complete / tutorial_exit, screen_view "shop" + shop_close
//   ftue_02 ... ftue_12             the first-time-user funnel (each once per install)
[DefaultExecutionOrder(1000)]
public class TelemetryGameHooks : MonoBehaviour
{
    public static TelemetryGameHooks Current { get; private set; }

    /// <summary>The level the runner is on (0 = not in a run).</summary>
    public int Level => runActive ? level : 0;

    CubeRailRunner runner;
    DynamicPathGenerator gen;
    CheckpointRunController crc;
    readonly List<CoinCollector> collectors = new List<CoinCollector>();
    float bindRetryAt;

    // run
    bool runActive, wasGameOver;
    int level, startLevel, runNumber, runCoins, runCloseCalls, frames, hitches;
    float runStartAt, levelStartAt, runSeconds, levelSeconds, runFrameTime;
    float lastDeathAt = -999f, lastRunEndAt = -999f;
    int lastDeathLevel, lastDeathScore, lastDeathPct = -1;
    int runLevelPct = -1, pctLegs = -1;   // % through the current level (death screen's number), legs it was computed at
    int lastScore, lastLegs, lastLegIndex = -1, lastRescues, lastCorners;   // last frame's numbers: the scene may be gone at run_end
    bool lastFlying;
    bool lowFpsSent;

    // wallet / save snapshot
    int lastCoins, lastDiamonds, lastHighest, lastSkinCount;
    string lastEquipped;
    float lastChallengeAt = -999f, lastUnlockAt = -999f;
    readonly Dictionary<string, int> pendingEarn = new Dictionary<string, int>();
    float earnFlushAt;

    // menus
    bool tutorialWasRunning, shopOpen;
    float tutorialStartAt, shopOpenAt, pollAt;
    int shopSkinsAtOpen;

    static TelemetryStats Stats => TelemetrySession.Stats;
    static TelemetrySession Session => TelemetrySession.Current;

    void Awake()
    {
        Current = this;
        SnapshotSave();
        SaveSystem.Changed -= OnSaveChanged;
        SaveSystem.Changed += OnSaveChanged;
        ChallengeSystem.Completed -= OnChallenge;
        ChallengeSystem.Completed += OnChallenge;
        ChallengeSystem.SetCompleted -= OnChallengeSet;
        ChallengeSystem.SetCompleted += OnChallengeSet;
        DifficultySettings312.Changed -= OnDifficulty;
        DifficultySettings312.Changed += OnDifficulty;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;

        Telemetry.SetUserProperty("difficulty", DifficultySettings312.Mode.ToString());
        Telemetry.SetUserProperty("tutorial_done", TutorialManager.Completed ? "yes" : "no");
        Telemetry.SetUserProperty("equipped_skin", SaveSystem.Data.equippedSkin);
        Telemetry.SetUserProperty("skins_owned", SaveSystem.Data.ownedSkins.Count);
        Telemetry.SetUserProperty("ads_removed", Ads.Removed ? "yes" : "no");
        if (SaveSystem.UnlockAllDebug) Stats.Once("tester");
        Telemetry.SetUserProperty("tester", Stats.once.Contains("tester") ? "yes" : "no");   // used debug unlocks on this install
        Ads.RemovedChanged += OnAdsRemovedChanged;
    }

    void OnDestroy()
    {
        SaveSystem.Changed -= OnSaveChanged;
        ChallengeSystem.Completed -= OnChallenge;
        ChallengeSystem.SetCompleted -= OnChallengeSet;
        DifficultySettings312.Changed -= OnDifficulty;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        Ads.RemovedChanged -= OnAdsRemovedChanged;
        Unbind();
        if (Current == this) Current = null;
    }

    // ------------------------------------------------------------------ binding to the scene's runner

    void OnSceneLoaded(Scene s, LoadSceneMode mode) { bindRetryAt = 0f; }

    void OnSceneUnloaded(Scene s)
    {
        if (runActive && (runner == null || runner.gameObject.scene == s)) EndRun("left_scene");
        if (runner != null && runner.gameObject.scene == s) Unbind();
    }

    void TryBind()
    {
        if (runner != null || Time.unscaledTime < bindRetryAt) return;
        bindRetryAt = Time.unscaledTime + 1f;
        runner = FindFirstObjectByType<CubeRailRunner>();
        if (runner == null) return;
        collectors.Clear();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        crc = FindFirstObjectByType<CheckpointRunController>();
        if (gen != null) gen.CloseCallAwarded += OnCloseCall;
        foreach (CoinCollector c in FindObjectsByType<CoinCollector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            c.CoinCollected += OnCoin;
            collectors.Add(c);
        }
        wasGameOver = runner.IsGameOver;
    }

    void Unbind()
    {
        if (gen != null) gen.CloseCallAwarded -= OnCloseCall;
        foreach (CoinCollector c in collectors) if (c != null) c.CoinCollected -= OnCoin;
        collectors.Clear();
        runner = null; gen = null; crc = null;
        runActive = false;
    }

    void OnCoin(int amount, Vector3 at) { if (runActive) runCoins += amount; }
    void OnCloseCall(int a, int b, int c) { if (runActive) runCloseCalls++; }

    // ------------------------------------------------------------------ per frame

    void Update()
    {
        if (runner == null) TryBind();
        if (runner != null) WatchRun();
        if (Time.unscaledTime >= pollAt) { pollAt = Time.unscaledTime + 0.5f; WatchMenus(); }
        if (pendingEarn.Count > 0 && Time.unscaledTime >= earnFlushAt) FlushEarn();
    }

    void WatchRun()
    {
        bool tutorial = TutorialManager.Running;
        bool gameOver = runner.IsGameOver;
        if (!runActive && runner.IsRunning && !tutorial) StartRun();
        if (runActive)
        {
            float dt = Time.unscaledDeltaTime;
            if (Time.timeScale > 0.01f && dt < 1f)
            {
                runSeconds += dt; levelSeconds += dt;
                frames++; runFrameTime += dt;
                if (dt > TelemetryConfig.HitchSeconds) hitches++;
            }
            if (gen != null) { lastScore = gen.DisplayScore; lastLegs = gen.Score; lastLegIndex = gen.PlayerSegmentIndex; }
            lastRescues = runner.RescuesThisRun; lastCorners = runner.CornersMadeThisRun; lastFlying = runner.isFlying;
            int now = CurrentLevel();
            if (now != level)
            {
                if (runSeconds < 1.5f || now < level) { level = startLevel = now; levelSeconds = 0f; }   // a checkpoint start settling in
                else while (level < now) LevelCleared();
            }
            if (lastLegs != pctLegs) WatchLevelPct();
            if (gameOver && !wasGameOver) EndRun("death");
            else if (runner.IsRebuilding) EndRun("restart");   // restarted from the pause menu mid-run
        }
        wasGameOver = gameOver;
    }

    int CurrentLevel()
    {
        int lv = gen != null ? gen.PortalsTaken + 1 : 1;
        if (crc != null) lv = Mathf.Max(lv, crc.StartCheckpoint);
        return Mathf.Max(1, lv);
    }

    string Skin => SaveSystem.Data.equippedSkin;

    /// <summary>The world (level look) played at level position `lv`: its name in the running checkpoint set ("Crimson").
    /// The level NUMBER counts positions, the world tells which content it was - in the start-level A/B (StartLevelAB)
    /// group B's level 1 is Crimson. "endless" past the set / without one.</summary>
    static string World(int lv)
    {
        CheckpointSet s = CheckpointSet.Active;
        CheckpointProfile p = s != null && lv >= 1 ? s.Get(lv) : null;
        return p != null && !string.IsNullOrEmpty(p.displayName) ? p.displayName : "endless";
    }

    /// <summary>How far through the current level the runner is, 0-99 (the death screen's %, legs past its door over the
    /// legs to the next door). -1 when unknown or in the last world (no door ahead).</summary>
    int LevelPct()
    {
        CheckpointSet s = CheckpointSet.Active;
        if (s == null || level < 1 || level >= s.Count) return -1;
        int legs = gen != null ? gen.Score : lastLegs;
        int a = s.NominalLeg(level), b = s.NominalLeg(level + 1);
        return Mathf.Clamp((legs - a) * 100 / Mathf.Max(1, b - a), 0, 99);   // 100 = the door: that is a clear, not a %
    }

    static string PctBucket(int p) => p < 0 ? "na" : p >= 100 ? "100" : (p / 10 * 10) + "-" + (p / 10 * 10 + 9);

    static string Diff => DifficultySettings312.Mode.ToString();
    /// <summary>The difficulty level (0-10; Auto moves it) the current level's attempt was played at, -1 outside a game scene.
    /// Difficulty312.PlayedLevelAt: AppliedLevel would already be the restart's D after a death (laid on the death frame,
    /// before this Update) or the next level's D at a door (laid a few legs before it).</summary>
    double DiffLevel => DiffAt(level);
    static double DiffAt(int lvl)
    {
        var d = Difficulty312.Instance;
        if (d == null) return -1.0;
        float played = d.PlayedLevelAt(lvl);
        return Math.Round(played >= 0f ? played : d.AppliedLevel, 1);
    }
    /// <summary>D the level's attempt was eased by for repeated deaths there (3.15 stuck relief; 0 = none).</summary>
    double StuckRelief => Difficulty312.Instance != null ? Math.Round(Difficulty312.Instance.PlayedReliefAt(level), 1) : 0.0;
    /// <summary>Auto's report card for the level just left (DOMINANT / EASY / OK / STRUGGLE / REVIVED), "none" if not graded.</summary>
    string GradeOf(int lvl) => Difficulty312.Instance != null && Difficulty312.Instance.LastGradeLevel == lvl ? Difficulty312.Instance.LastGrade : "none";

    // level_progress: the first time (per install) the runner gets 10 / 25 / 50 / 75 / 90 % through level 1 or 2 -
    // a funnel of how far new players get before they clear it, and how many attempts + what difficulty each step took.
    void WatchLevelPct()
    {
        pctLegs = lastLegs;
        int pct = LevelPct();
        if (pct < 0) { runLevelPct = -1; return; }
        runLevelPct = pct;
        if (level <= Stats.highestLevelCleared) return;   // already cleared: only first-time progress counts
        int best = TelemetryStats.Get(Stats.bestPctPerLevel, level);
        if (pct <= best) return;
        TelemetryStats.Add(Stats.bestPctPerLevel, level, pct - best);
        if (Array.IndexOf(TelemetryConfig.ProgressFunnelLevels, level) < 0) return;
        foreach (int p in TelemetryConfig.ProgressFunnelPercents)
            if (p > best && p <= pct)
                Telemetry.Event("level_progress",
                    ("level", level),
                    ("world", World(level)),
                    ("pct", p),
                    ("attempt", TelemetryStats.Get(Stats.attemptsPerLevel, level)),
                    ("deaths_on_level", TelemetryStats.Get(Stats.deathsPerLevel, level)),
                    ("level_minutes", Math.Round((TelemetryStats.Get(Stats.secondsPerLevel, level) + levelSeconds) / 60.0, 1)),
                    ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)),
                    ("difficulty", Diff),
                    ("difficulty_level", DiffLevel),
                    ("skin", Skin));
    }

    void StartRun()
    {
        runActive = true;
        runNumber = ++Stats.runs;
        if (Session != null) Session.RunsThisSession++;
        level = startLevel = CurrentLevel();
        runStartAt = levelStartAt = Time.unscaledTime;
        runSeconds = levelSeconds = runFrameTime = 0f;
        runCoins = runCloseCalls = frames = hitches = 0;
        lastScore = lastLegs = lastRescues = lastCorners = 0; lastLegIndex = -1; lastFlying = false;
        runLevelPct = pctLegs = -1;
        float sinceDeath = lastDeathAt > 0f ? Time.unscaledTime - lastDeathAt : -1f;
        TelemetryStats.Add(Stats.attemptsPerLevel, level);

        Telemetry.Event("run_start",
            ("level", level),
            ("world", World(level)),
            ("from_checkpoint", startLevel > 1),
            ("run_number", runNumber),
            ("run_in_session", Session != null ? Session.RunsThisSession : 0),
            ("since_death_s", sinceDeath >= 0f ? Math.Round(sinceDeath, 1) : -1.0),
            ("quick_restart", sinceDeath >= 0f && sinceDeath <= TelemetryConfig.QuickRestartSeconds),
            ("deaths_in_row", Stats.deathsInARow),
            ("skin", Skin),
            ("difficulty", DifficultySettings312.Mode.ToString()),
            ("scene", SceneManager.GetActiveScene().name));
        LevelStart();

        if (runNumber == 1) TelemetrySession.Once("ftue_04_first_run", ("level", level));
        if (runNumber == 2) TelemetrySession.Once("ftue_06_second_run", ("since_death_s", Math.Round(sinceDeath, 1)));
        foreach (int n in TelemetryConfig.RunCounts)
            if (runNumber == n && Stats.Once("runs_" + n)) Telemetry.Event("runs_milestone", ("runs", n), ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)), ("days_since_install", Stats.DaysSinceInstall));
        Telemetry.SetCrashKey("level", level);
        Telemetry.SetCrashKey("run_number", runNumber);
        Telemetry.SetCrashKey("skin", Skin);
    }

    void LevelStart()
    {
        Telemetry.Event("level_start", ("level_name", "level_" + level), ("level", level), ("world", World(level)),
            ("attempt", TelemetryStats.Get(Stats.attemptsPerLevel, level)), ("skin", Skin),
            ("difficulty", Diff), ("difficulty_level", DiffLevel), ("stuck_relief", StuckRelief),
            ("breather", Difficulty312.Instance != null && Difficulty312.Instance.BreatherLevel));
    }

    void LevelCleared()
    {
        int cleared = level;
        int score = gen != null ? gen.DisplayScore : 0;
        Telemetry.Event("level_end", ("level_name", "level_" + cleared), ("level", cleared), ("world", World(cleared)), ("success", true),
            ("seconds", Math.Round(levelSeconds, 1)), ("score", score), ("run_seconds", Math.Round(runSeconds, 1)),
            ("attempt", TelemetryStats.Get(Stats.attemptsPerLevel, cleared)), ("difficulty", Diff), ("difficulty_level", DiffLevel),
            ("stuck_relief", StuckRelief), ("auto_grade", GradeOf(cleared)));
        TelemetryStats.Add(Stats.secondsPerLevel, cleared, Mathf.RoundToInt(levelSeconds));
        Stats.levelsCleared++;
        Stats.deathsInARow = 0;
        if (Session != null) Session.LevelsThisSession++;
        if (cleared > Stats.highestLevelCleared)
        {
            Stats.highestLevelCleared = cleared;
            Telemetry.Event("level_first_clear",
                ("level", cleared),
                ("world", World(cleared)),
                ("attempts", TelemetryStats.Get(Stats.attemptsPerLevel, cleared)),
                ("deaths_on_level", TelemetryStats.Get(Stats.deathsPerLevel, cleared)),
                ("seconds", Math.Round(levelSeconds, 1)),
                ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)),
                ("minutes_bucket", TelemetrySession.MinutesBucket(Stats.MinutesPlayed)),   // spread for rc.mjs players
                ("days_since_install", Stats.DaysSinceInstall),
                ("skin", Skin),
                ("level_minutes", Math.Round(TelemetryStats.Get(Stats.secondsPerLevel, cleared) / 60.0, 1)),   // all attempts summed
                ("best_pct_before", TelemetryStats.Get(Stats.bestPctPerLevel, cleared)),   // furthest % reached before this clear
                ("difficulty", Diff),
                ("difficulty_level", DiffLevel));
            if (cleared == 1) TelemetrySession.Once("ftue_08_level_1_clear", ("attempts", TelemetryStats.Get(Stats.attemptsPerLevel, 1)));
            if (cleared + 1 >= 3) TelemetrySession.Once("ftue_11_level_3_reached");
            if (cleared + 1 >= 5) TelemetrySession.Once("ftue_12_level_5_reached");
            Session?.UpdateUserProperties();
        }
        level++;
        levelStartAt = Time.unscaledTime;
        levelSeconds = 0f;
        runLevelPct = pctLegs = -1;
        TelemetryStats.Add(Stats.attemptsPerLevel, level);
        LevelStart();
        Telemetry.SetCrashKey("level", level);
    }

    void EndRun(string reason)
    {
        if (!runActive) return;
        runActive = false;
        lastRunEndAt = Time.unscaledTime;
        bool died = reason == "death";
        int score = gen != null ? gen.DisplayScore : lastScore;
        int legs = gen != null ? gen.Score : lastLegs;
        float fps = runFrameTime > 0.01f ? frames / runFrameTime : 0f;
        bool newBest = died && score > Stats.bestScore;
        if (gen != null) WatchLevelPct();
        int pct = runLevelPct;
        TelemetryStats.Add(Stats.secondsPerLevel, level, Mathf.RoundToInt(levelSeconds));

        if (died)
        {
            Stats.deaths++;
            Stats.deathsInARow++;
            TelemetryStats.Add(Stats.deathsPerLevel, level);
            if (Session != null) Session.DeathsThisSession++;
            lastDeathAt = Time.unscaledTime;
            lastDeathLevel = level;
            lastDeathScore = score;
            lastDeathPct = pct;
            Telemetry.Event("level_end", ("level_name", "level_" + level), ("level", level), ("world", World(level)), ("success", false),
                ("seconds", Math.Round(levelSeconds, 1)), ("score", score), ("run_seconds", Math.Round(runSeconds, 1)),
                ("level_pct", pct), ("pct_bucket", PctBucket(pct)), ("best_pct", TelemetryStats.Get(Stats.bestPctPerLevel, level)),
                ("attempt", TelemetryStats.Get(Stats.attemptsPerLevel, level)), ("deaths_on_level", TelemetryStats.Get(Stats.deathsPerLevel, level)),
                ("difficulty", Diff), ("difficulty_level", DiffLevel), ("stuck_relief", StuckRelief));
        }
        if (Session != null)
        {
            Session.CoinsThisSession += runCoins;
            Session.BestScoreThisSession = Math.Max(Session.BestScoreThisSession, score);
        }

        Telemetry.Event("run_end",
            ("reason", reason),
            ("level", level),
            ("world", World(level)),
            ("start_level", startLevel),
            ("levels_cleared", level - startLevel),
            ("score", score),
            ("legs", legs),
            ("leg_index", gen != null ? gen.PlayerSegmentIndex : lastLegIndex),
            ("seconds", Math.Round(runSeconds, 1)),
            ("coins", runCoins),
            ("close_calls", runCloseCalls),
            ("rescues", runner != null ? runner.RescuesThisRun : lastRescues),
            ("corners", runner != null ? runner.CornersMadeThisRun : lastCorners),
            ("was_flying", runner != null ? runner.isFlying : lastFlying),
            ("new_best", newBest),
            ("deaths_in_row", Stats.deathsInARow),
            ("deaths_on_level", TelemetryStats.Get(Stats.deathsPerLevel, level)),
            ("run_number", runNumber),
            ("fps_avg", Math.Round(fps, 1)),
            ("hitches", hitches),
            ("skin", Skin),
            ("difficulty", Diff),
            ("difficulty_level", DiffLevel),
            ("level_pct", pct));

        if (newBest)
        {
            Stats.bestScore = score;
            Telemetry.Event("post_score", ("score", score), ("level", level), ("character", Skin));
        }
        if (died)
        {
            TelemetrySession.Once("ftue_05_first_death", ("level", level), ("score", score), ("seconds", Math.Round(runSeconds, 1)));
            foreach (int n in TelemetryConfig.DeathStreaks)
                if (Stats.deathsInARow == n) Telemetry.Event("death_streak", ("deaths", n), ("level", level), ("best_score", Stats.bestScore),
                    ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)));
        }
        if (score >= 10) TelemetrySession.Once("ftue_07_score_10", ("level", level));
        if (!lowFpsSent && fps > 0f && fps < TelemetryConfig.LowFpsThreshold && runSeconds > 10f)
        {
            lowFpsSent = true;
            Telemetry.Event("perf_low_fps", ("fps_avg", Math.Round(fps, 1)), ("hitches", hitches), ("level", level),
                ("device", SystemInfo.deviceModel), ("gpu", SystemInfo.graphicsDeviceName), ("memory_mb", SystemInfo.systemMemorySize));
        }
        Session?.UpdateUserProperties();
        Stats.Save();
    }

    // The app is going to the background (TelemetrySession, before session_finish).
    public void OnSuspend()
    {
        FlushEarn();
        if (runActive)
            Telemetry.Event("quit_mid_run", ("level", level), ("world", World(level)), ("run_seconds", Math.Round(runSeconds, 1)),
                ("score", gen != null ? gen.DisplayScore : lastScore), ("level_pct", LevelPct()), ("difficulty", Diff));
        else if (lastDeathAt > 0f && lastDeathAt >= lastRunEndAt - 0.01f && Time.unscaledTime - lastDeathAt <= TelemetryConfig.QuitAfterDeathSeconds)
            Telemetry.Event("quit_after_death",
                ("level", lastDeathLevel),
                ("world", World(lastDeathLevel)),
                ("score", lastDeathScore),
                ("level_pct", lastDeathPct),
                ("seconds_after_death", Math.Round(Time.unscaledTime - lastDeathAt, 1)),
                ("deaths_in_row", Stats.deathsInARow),
                ("deaths_on_level", TelemetryStats.Get(Stats.deathsPerLevel, lastDeathLevel)),
                ("best_score", Stats.bestScore));
    }

    // ------------------------------------------------------------------ menus: tutorial, shop

    void WatchMenus()
    {
        bool tut = TutorialManager.Running;
        if (tut && !tutorialWasRunning)
        {
            tutorialStartAt = Time.unscaledTime;
            Telemetry.Event("tutorial_begin", ("replay", TutorialManager.Completed));
            TelemetrySession.Once("ftue_02_tutorial_begin");
        }
        else if (!tut && tutorialWasRunning)
        {
            double secs = Math.Round(Time.unscaledTime - tutorialStartAt, 1);
            if (TutorialManager.Completed)
            {
                Telemetry.Event("tutorial_complete", ("seconds", secs));
                TelemetrySession.Once("ftue_03_tutorial_complete", ("seconds", secs));
                Telemetry.SetUserProperty("tutorial_done", "yes");
            }
            else Telemetry.Event("tutorial_exit", ("seconds", secs));
        }
        tutorialWasRunning = tut;

        ShopController shop = FindFirstObjectByType<ShopController>();
        bool open = shop != null && shop.isActiveAndEnabled && shop.IsOpen;
        if (open && !shopOpen)
        {
            shopOpenAt = Time.unscaledTime;
            shopSkinsAtOpen = SaveSystem.Data.ownedSkins.Count;
            Session?.SetScreen("shop", "ShopController");
            TelemetrySession.Once("ftue_09_first_shop_visit", ("coins", SaveSystem.Coins));
        }
        else if (!open && shopOpen)
        {
            Telemetry.Event("shop_close", ("seconds", Math.Round(Time.unscaledTime - shopOpenAt, 1)),
                ("bought", SaveSystem.Data.ownedSkins.Count - shopSkinsAtOpen), ("coins", SaveSystem.Coins));
            Session?.SetScreen(SceneManager.GetActiveScene().name == GameLaunchRequest.MenuScene ? "menu" : Telemetry.Clean(SceneManager.GetActiveScene().name), SceneManager.GetActiveScene().name);
        }
        shopOpen = open;
    }

    // ------------------------------------------------------------------ economy, skins, unlocks

    void SnapshotSave()
    {
        SaveData d = SaveSystem.Data;
        lastCoins = d.coins;
        lastDiamonds = d.diamonds;
        lastHighest = d.highestCheckpointUnlocked;
        lastSkinCount = d.ownedSkins.Count;
        lastEquipped = d.equippedSkin;
    }

    void OnSaveChanged()
    {
        SaveData d = SaveSystem.Data;
        int dc = d.coins - lastCoins, dd = d.diamonds - lastDiamonds;
        string newSkin = d.ownedSkins.Count > lastSkinCount ? d.ownedSkins[d.ownedSkins.Count - 1] : null;

        if (d.highestCheckpointUnlocked > lastHighest)
        {
            lastUnlockAt = Time.unscaledTime;
            Telemetry.Event("level_up", ("level", d.highestCheckpointUnlocked), ("character", d.equippedSkin),
                ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)), ("days_since_install", Stats.DaysSinceInstall));
        }
        if (dc > 0) Earn("coins", dc);
        if (dd > 0) Earn("diamonds", dd);
        if (dc < 0) Spend("coins", -dc, newSkin, d);
        if (dd < 0) Spend("diamonds", -dd, newSkin, d);

        if (newSkin != null)
        {
            Stats.skinsBought++;
            Telemetry.Event("skin_unlock", ("skin", newSkin), ("price", dc < 0 ? -dc : dd < 0 ? -dd : 0), ("currency", dd < 0 ? "diamonds" : "coins"),
                ("coins_left", d.coins), ("skins_owned", d.ownedSkins.Count), ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)),
                ("highest_level", d.highestCheckpointUnlocked));
            TelemetrySession.Once("ftue_10_first_skin_buy", ("skin", newSkin));
            Telemetry.SetUserProperty("skins_owned", d.ownedSkins.Count);
        }
        if (d.equippedSkin != lastEquipped)
        {
            Telemetry.Event("skin_equip", ("skin", d.equippedSkin), ("previous", lastEquipped));
            Telemetry.SetUserProperty("equipped_skin", d.equippedSkin);
        }
        if (SaveSystem.UnlockAllDebug && Stats.Once("tester")) Telemetry.SetUserProperty("tester", "yes");   // once a tester, always a tester
        SnapshotSave();
    }

    // Wallet rises come in bursts (a run banks its coins, a challenge pays out): summed per source, sent after 2 s quiet.
    void Earn(string currency, int amount)
    {
        string source = runActive || Time.unscaledTime - lastRunEndAt < 5f ? "run"
            : Time.unscaledTime - lastChallengeAt < 5f ? "challenge"
            : Time.unscaledTime - lastUnlockAt < 5f ? "level_unlock"
            : "other";
        string key = currency + "|" + source;
        pendingEarn.TryGetValue(key, out int sum);
        pendingEarn[key] = sum + amount;
        earnFlushAt = Time.unscaledTime + 2f;
    }

    void FlushEarn()
    {
        foreach (var kv in pendingEarn)
        {
            string[] k = kv.Key.Split('|');
            Telemetry.Event("earn_virtual_currency", ("virtual_currency_name", k[0]), ("value", kv.Value), ("source", k[1]),
                ("balance", k[0] == "coins" ? SaveSystem.Coins : SaveSystem.Diamonds));
        }
        pendingEarn.Clear();
    }

    void Spend(string currency, int amount, string newSkin, SaveData d)
    {
        if (currency == "coins") Stats.coinsSpent += amount;
        string item = newSkin != null ? "skin_" + newSkin
            : GameLaunchRequest.IsGameScene(SceneManager.GetActiveScene().name) ? "in_game"
            : "other";
        Telemetry.Event("spend_virtual_currency", ("virtual_currency_name", currency), ("value", amount), ("item_name", item),
            ("balance", currency == "coins" ? d.coins : d.diamonds));
    }

    void OnChallenge(ChallengeState c)
    {
        lastChallengeAt = Time.unscaledTime;
        Telemetry.Event("challenge_complete", ("kind", c.Kind.ToString()), ("tier", c.tier), ("target", c.target),
            ("reward_coins", c.rewardCoins), ("reward_diamonds", c.rewardDiamonds), ("set", ChallengeSystem.SetNumber),
            ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)));
    }

    void OnChallengeSet()
    {
        lastChallengeAt = Time.unscaledTime;
        Telemetry.Event("challenge_set_complete", ("set", ChallengeSystem.SetNumber), ("minutes_played", Math.Round(Stats.MinutesPlayed, 1)));
    }

    void OnDifficulty(DifficultyMode312 mode)
    {
        Telemetry.Event("difficulty_change", ("mode", mode.ToString()), ("highest_level", SaveSystem.RealHighestCheckpoint));
        Telemetry.SetUserProperty("difficulty", mode.ToString());
    }

    void OnAdsRemovedChanged() => Telemetry.SetUserProperty("ads_removed", Ads.Removed ? "yes" : "no");
}
