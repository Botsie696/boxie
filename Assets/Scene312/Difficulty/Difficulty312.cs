using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The 3.12 difficulty selector in the game scene (added by Difficulty312Bootstrap when the scene has a SkillProfile311).
/// Installs Adaptive311.Filter, so every time SkillProfile311 hands the tier over (run start, restart, a door ahead)
/// the modifiers come from the chosen mode: a fixed D (Easy 2.5 / Medium 5 / Hard 7.5 / Ultra 10) or Auto's D for
/// that checkpoint (AutoDifficulty312). Times every run (pauses excluded, a revive continues the run) and feeds Auto.
/// A mode picked on the pause screen applies on the next restart or at the next door (never mid-level).
/// New players: level 1 is the learner level until its first clear, which places them (AutoDifficulty312); the corner
/// stats that placement reads (first-tap time, wrong taps, close calls) are gathered here during learner runs.
///
/// 3.15 game scene (AutoTuning312.attempts315): Auto learns from every level attempt instead of run seconds - each door
/// crossed raises the level a little, each death lowers it (AutoDifficulty312.OnAttempt315), saved at once, so a restart
/// is laid with it and closing the app on the death screen keeps it. The tutorial run counts from its hand-over (level 1
/// carries on there: the learner stats and the placement at its door), endless runs and freefall levels teach nothing,
/// and while a level's stuck relief eases it the overall level moves half as much.
/// </summary>
[DefaultExecutionOrder(-790)]
public class Difficulty312 : MonoBehaviour
{
    public AutoTuning312 tuning = new AutoTuning312();

    public static Difficulty312 Instance { get; private set; }
    public AutoDifficulty312 Auto { get; private set; }

    /// <summary>The D the level being played was laid with, and the mode it came from.</summary>
    public float AppliedLevel { get; private set; } = 5f;
    public DifficultyMode312 AppliedMode { get; private set; }
    /// <summary>Seconds alive in the current run (pauses excluded).</summary>
    public float RunSeconds => runSeconds;

    /// <summary>The D a level's current (or last) attempt was played at - not moved by the re-lay after a death or by the
    /// next level laid at a door (AppliedLevel is). -1 = not played in this scene yet.</summary>
    public float PlayedLevelAt(int checkpoint) { int c = Slot(checkpoint); return playedD[c] >= 0f ? playedD[c] : -1f; }
    /// <summary>The stuck relief (D) a level's current or last attempt was eased by.</summary>
    public float PlayedReliefAt(int checkpoint) => playedRelief[Slot(checkpoint)];
    readonly float[] laidD = NewSlots(), laidRelief = NewSlots(), playedD = NewSlots(), playedRelief = NewSlots();
    static float[] NewSlots() { var a = new float[AutoSave312.Levels]; for (int i = 0; i < a.Length; i++) a[i] = -1f; return a; }
    static int Slot(int checkpoint) => Mathf.Clamp(checkpoint, 0, AutoSave312.Levels - 1);
    void BeginAttempt(int checkpoint)
    {
        int c = Slot(checkpoint);
        playedD[c] = laidD[c];
        playedRelief[c] = Mathf.Max(0f, laidRelief[c]);
        attTapLegs = attClose = 0;
        attFrontier = Frontier(checkpoint);
    }
    bool attFrontier;   // the current level attempt is at a level never cleared before (3.15 hot streak)

    /// <summary>3.15 game scene (the level-attempt learning, hand-over adoption and the other 3.15-only rules).</summary>
    static bool Is315 => Scene315.Active;
    bool Attempts315 => Is315 && tuning.attempts315;
    bool tutorialRun;      // the run began under the tutorial: adopted at its hand-over (3.15)
    int attTapLegs, attClose;   // the current level attempt's tap legs / close calls (door to door; heat's counters are door-ahead to door-ahead)

    CubeRailRunner runner;
    CheckpointRunController crc;
    PauseController pause;
    DynamicPathGenerator gen;
    bool inRun, dead, ignoreRun, runAuto, wasRebuilding;
    bool runSwipe, runMixed;   // the run was played on swipe controls / switched controls part way
    float runSeconds;

    // ---- in-run heat (Auto): the levels of this run cleared easily lay the next one harder, a struggle gentler ----
    float runHeat;
    int easyStreak, lvlTapLegs, lvlClose;
    bool lvlRevived;
    int climbs;                    // levels in a row that raised the heat (breatherEvery of them -> a breather)
    int hotN;                      // 3.15 hot streak as of the last door judged: saved streak + the level just judged (0 = cold)
    /// <summary>3.15: the player is on a hot streak (comfortable early clears in a row, counting the level just judged at
    /// the door ahead): in-run heat climbs faster, goes further on new levels and brings no sawtooth breather.</summary>
    public bool HotNow => Attempts315 && tuning.hot315 && hotN >= Mathf.Max(1, tuning.hotFrom315);
    /// <summary>The hot streak count as of the last door judged this run (0 = none).</summary>
    public int HotCount => hotN;
    bool breatherNext, lvlBreather; // the next level to be laid is / the level being played was a breather
    int lvlLegs;                   // legs played in the current level (any kind), for where a death came
    /// <summary>The level being played was laid as a breather (sawtooth / after a struggle).</summary>
    public bool BreatherLevel => lvlBreather;
    /// <summary>The grade the last door gave (DOMINANT / EASY / OK / STRUGGLE / REVIVED), for the pause screen and logs.</summary>
    public string LastGrade { get; private set; } = "";
    /// <summary>The level LastGrade was given to (0 = none yet this run).</summary>
    public int LastGradeLevel { get; private set; }

    // ---- session warm-up: the first run after a long break starts a little gentler ----
    static bool sessionChecked, warmupDue;
    /// <summary>D added to Auto's level for the rest of this run (AutoTuning312 heat*). 0 outside a run.</summary>
    public float RunHeat => runHeat;
    /// <summary>Easy levels in a row this run.</summary>
    public int EasyStreak => easyStreak;

    // ---- level 1 learner (new players) ----
    /// <summary>Studies (L1Study312): a brand-new player kept in memory only - nothing is saved, the progress save is ignored.</summary>
    public static bool Sandbox { get; private set; }
    /// <summary>This run began as a learner run (level 1 never cleared): its first door places the player.</summary>
    public bool LearnerRun => learnerRun;
    /// <summary>Level-1 corner stats of the current learner run (for the study log): one-roll first taps, legs, taps.</summary>
    public readonly System.Collections.Generic.List<float> L1FirstTaps = new System.Collections.Generic.List<float>();
    public int L1TapLegs, L1Taps, L1Needed, L1CloseCalls;
    bool learnerRun, placedThisRun;
    DynamicPathGenerator.Segment tapLeg;
    int tapsOnLeg;
    float firstTapOnLeg = -1f;
    /// <summary>Raised when a new player is placed: (D, median first tap s, clean share, attempts).</summary>
    public event System.Action<float, float, float, int> Placed;

    /// <summary>The game has never been past level 1 (a study counts as a fresh install).</summary>
    public static bool NewPlayer => Sandbox || SaveSystem.RealHighestCheckpoint <= 1;

    void Awake()
    {
        Instance = this;
        RemoteTuning.ApplyAuto(tuning, gameObject.scene);   // Remote Config auto_* keys (3.15 game scene; nothing set = as built)
        Auto = new AutoDifficulty312(tuning, AutoSave312.Load());
        Auto.Use315 = Is315;
        if (!sessionChecked)
        {
            sessionChecked = true;
            long last = Auto.S.lastPlayTicks;
            warmupDue = last > 0 && (System.DateTime.UtcNow - new System.DateTime(last, System.DateTimeKind.Utc)).TotalHours >= tuning.warmupHours;
        }
        Adaptive311.Filter = Filter;
        Adaptive311.AppliesInFreefall = DifficultySettings312.Mode != DifficultyMode312.Auto;
        DifficultySettings312.Changed += OnModeChanged;
    }

    void Start()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        crc = FindFirstObjectByType<CheckpointRunController>();
        pause = FindFirstObjectByType<PauseController>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        Auto.Use315 = Is315;   // the scene is surely the active one by now
        var sp = SkillProfile311.Instance;
        if (sp != null)
        {
            sp.CheckpointCleared += OnCleared;
            sp.RunDied += OnDied;
            sp.LegDone += OnLegDone;
        }
        if (runner != null) runner.TapTaken += OnTap;
    }

    void OnDestroy()
    {
        FinishRun(dead || runSeconds >= tuning.targetHigh);   // quitting a long run is still evidence
        var sp = SkillProfile311.Instance;
        if (sp != null) { sp.CheckpointCleared -= OnCleared; sp.RunDied -= OnDied; sp.LegDone -= OnLegDone; }
        if (runner != null) runner.TapTaken -= OnTap;
        DifficultySettings312.Changed -= OnModeChanged;
        if (Adaptive311.Filter == (System.Func<int, TierMods311, TierMods311>)Filter) Adaptive311.Filter = null;
        Adaptive311.AppliesInFreefall = false;
        if (Instance == this) Instance = null;
        Save();
    }

    void OnApplicationPause(bool p)
    {
        if (p) { Save(); return; }
        // 3.15: a phone keeps the app alive in the background - coming back after a long break is a new session too
        if (Is315 && tuning.warmupOn && !inRun && Auto != null && Auto.S.lastPlayTicks > 0 &&
            (System.DateTime.UtcNow - new System.DateTime(Auto.S.lastPlayTicks, System.DateTimeKind.Utc)).TotalHours >= tuning.warmupHours)
        {
            warmupDue = true;
            if (runner != null && runner.IsWaitingToStart) ReApply();   // the waiting level is laid again, gentler
        }
    }

    // ------------------------------------------------------------------ the filter

    TierMods311 Filter(int checkpoint, TierMods311 model)
    {
        DifficultyMode312 mode = DifficultySettings312.Mode;
        bool auto = mode == DifficultyMode312.Auto;
        float d = auto ? AutoLevel(checkpoint, model.mercyStep) : DifficultySettings312.FixedLevel(mode);
        float learner = 0f;
        bool provisional = false;
        if (auto && checkpoint <= 1)
        {
            learner = Auto.Learner(NewPlayer);
            d = Auto.LearnerLevel(d, learner);
        }
        else if (auto && checkpoint == 2 && !Auto.S.placed && Auto.S.levelClears[1] == 0 && learnerRun && runner != null && runner.IsRunning)
        {
            d = Provisional();   // the door out of the learner level is ahead: level 2 is laid at the placement it is earning
            provisional = true;
        }
        if (auto && learner <= 0f && !provisional)
        {
            bool door = HeatJudgeable(checkpoint);
            if (door)
            {
                JudgeLevel(checkpoint - 1);
                lvlBreather = breatherNext && tuning.breathersOn;
                breatherNext = false;
            }
            float adj = runHeat;
            // a level the player has never cleared is its own challenge: hold positive heat there (further on a hot streak:
            // a strong player walking through new levels is not challenged by them)
            if (adj > 0f && Frontier(checkpoint))
                adj = Mathf.Min(adj, Mathf.Max(0f, HotNow ? tuning.hotFrontierMax315 : tuning.heatFrontierMax));
            if (door && lvlBreather) adj -= Mathf.Max(0f, tuning.breatherD);
            // the first level of the first run after a long break (laid before the run starts)
            if (!inRun && WarmupNow) adj -= Mathf.Max(0f, tuning.warmupD);
            if (adj != 0f) d = Mathf.Clamp(d + adj, tuning.minLevel, tuning.maxLevel);
        }
        // stuck relief: a level the player keeps dying at is laid gentler, and the legs where they keep dying slower
        // (the learner level 1 has its own mercy for the D; its wall is still slowed)
        float relief = StuckReliefFor(checkpoint, mode, out int spotFrom, out int spotTo, out float spotSpeed);
        if (relief > 0f && learner <= 0f && !provisional)
            d = Mathf.Clamp(d - relief, Mathf.Min(tuning.minLevel, d), tuning.maxLevel);
        AppliedLevel = d;
        AppliedMode = mode;
        AppliedRelief = relief;
        laidD[Slot(checkpoint)] = d;
        laidRelief[Slot(checkpoint)] = relief > 0f && learner <= 0f && !provisional ? relief : 0f;
        Auto.S.lastApplied = d;
        Auto.S.lastSkill = Skill;
        TierMods311 m = DifficultyCurve312.ModsAt(d, model, auto);
        if (learner > 0f)
        {
            m.learner = learner;
            if (learner >= 1f) m.durScale *= 1f + Mathf.Max(0f, tuning.learnerDurAdd);
        }
        if (spotSpeed > 0f && spotTo >= spotFrom)
        {
            m.spotLevel = checkpoint;
            m.spotFrom = spotFrom;
            m.spotTo = spotTo;
            m.spotSpeed = spotSpeed;
            m.spotTHuman = Mathf.Max(0f, tuning.stuckSpotTHuman);
            m.spotRescue = Mathf.Max(0f, tuning.stuckSpotRescue);
        }
        if (relief > 0f && Debug.isDebugBuild)
            Debug.Log($"[Difficulty312] level {checkpoint} stuck relief: {Auto.StuckDeaths(checkpoint)} deaths since its last clear -> " +
                      $"D -{relief:0.0} = {d:0.0}" + (spotSpeed > 0f ? $", legs {spotFrom}-{spotTo} at speed x{spotSpeed:0.00}" : ""));
        return m;
    }

    // ------------------------------------------------------------------ stuck relief

    /// <summary>D the level being played was eased by for repeated deaths there (0 = none).</summary>
    public float AppliedRelief { get; private set; }

    /// <summary>Stuck relief applies (3.15 game scene only): Auto, and Easy / Medium (no coin bonus there); never Hard /
    /// Ultra or endless.</summary>
    bool StuckReliefMode(DifficultyMode312 mode) =>
        tuning.stuckOn && Scene315.Active && !EndlessRun.Active &&
        (mode == DifficultyMode312.Auto ||
         (tuning.stuckInFixedModes && (mode == DifficultyMode312.Easy || mode == DifficultyMode312.Medium)));

    float StuckReliefFor(int checkpoint, DifficultyMode312 mode, out int spotFrom, out int spotTo, out float spotSpeed)
    {
        spotFrom = 0; spotTo = -1; spotSpeed = 0f;
        if (!StuckReliefMode(mode) || checkpoint < 1) return 0f;
        return Auto.StuckRelief(checkpoint, out spotFrom, out spotTo, out spotSpeed);
    }

    /// <summary>The position in its level (0 = first leg) of the leg the runner is on, or -1.</summary>
    int PlayerLegPos()
    {
        var s = gen != null ? gen.PlayerSegment : null;
        var prof = gen != null ? gen.difficultyProfile as Scene311DifficultyProfile : null;
        if (s == null) return -1;
        return prof != null ? prof.LevelPos312(s.serial) : s.cyclePos;
    }

    // ------------------------------------------------------------------ in-run heat

    // A door ahead in a live Auto run (SkillProfile311 hands over the next level's tier once its runway is laid).
    // 3.15: also the new player's first run once level 1 placed them - judged only for the hot streak (HotLearnerRun).
    bool HeatJudgeable(int checkpoint) =>
        tuning.heatOn && inRun && runAuto && !ignoreRun && (!learnerRun || HotLearnerRun) && runner != null && runner.IsRunning
        && !runner.IsGameOver && gen != null && checkpoint > gen.PortalsTaken + 1;

    /// <summary>3.15: the first run went on past the level-1 placement. Its doors are judged, but the heat moves only while
    /// the player is hot (before 12-06 a learner run had no heat at all, so a strong newcomer walked through levels 2-5
    /// laid at their placement; a non-hot newcomer's first run stays exactly as before).</summary>
    bool HotLearnerRun => learnerRun && placedThisRun && Attempts315 && tuning.hot315;

    // The level being left gets a report card (the door's runway is laid, so the next level's tier goes in now):
    //   DOMINANT  first try at it, no revive, close calls <= heatDominantClose -> +heatStep at once
    //   EASY      close calls <= heatEasyClose -> +heatEasyStep, from the heatStreak-th easy level in a row +heatStep
    //   OK        nothing changes (the streak ends)
    //   STRUGGLE  close calls >= heatHardClose -> -heatEase x heatStruggleShare, next level a breather
    //   REVIVED   -heatEase, next level a breather
    // A hard-won clear (heatHardWonTries+ tries) is never read as easy. A breather level that went easily is only back at
    // the run's heat (no raise): it was gentler on purpose. breatherEvery raises in a row bring a breather too (sawtooth).
    // Too few legs played (and no revive): not judged.
    void JudgeLevel(int level)
    {
        if (lvlTapLegs >= Mathf.Max(1, tuning.heatMinLegs) || lvlRevived)
        {
            float share = lvlTapLegs > 0 ? lvlClose / (float)lvlTapLegs : 1f;
            int tries = Auto.TriesAt(level);
            bool hardWon = tries >= Mathf.Max(2, tuning.heatHardWonTries);
            float was = runHeat;
            bool raised = false;
            LastGradeLevel = level;
            hotN = 0;   // set again below if this level was a comfortable clear
            if (lvlRevived)
            {
                LastGrade = "REVIVED";
                easyStreak = 0;
                runHeat -= tuning.heatEase;
                if (tuning.breatherAfterStruggle) breatherNext = true;
            }
            else if (share >= tuning.heatHardClose)
            {
                LastGrade = "STRUGGLE";
                easyStreak = 0;
                runHeat -= tuning.heatEase * Mathf.Clamp01(tuning.heatStruggleShare);
                if (tuning.breatherAfterStruggle) breatherNext = true;
            }
            else if (!hardWon && share <= tuning.heatEasyClose)
            {
                bool dominant = tries <= 1 && share <= tuning.heatDominantClose;
                // 3.15 hot streak: this comfortable clear (at the door ahead, before the door teaches it) extends the
                // saved streak of comfortable clears since the last death
                if (Attempts315 && tuning.hot315 && level <= tuning.hotMaxLevel315 && tries <= Mathf.Max(1, tuning.hotTries315) && share <= tuning.hotClose315 && Frontier(level))
                    hotN = Auto.HotStreak(runSwipe) + 1;
                LastGrade = dominant ? "DOMINANT" : "EASY";
                easyStreak++;
                if (!lvlBreather)
                {
                    float step = dominant || easyStreak >= Mathf.Max(1, tuning.heatStreak) ? tuning.heatStep : tuning.heatEasyStep;
                    if (HotNow) step = Mathf.Max(step, tuning.heatStep) * Auto.HotMult(hotN);   // hot: climb faster
                    if (step > 0f) { runHeat += step; raised = true; }
                }
            }
            else
            {
                LastGrade = "OK";
                easyStreak = 0;
            }
            runHeat = Mathf.Clamp(runHeat, tuning.heatMin, tuning.heatMax);
            if (learnerRun && !HotNow) { runHeat = was; breatherNext = false; }   // first run: only a hot streak moves the heat
            raised &= runHeat > was;
            climbs = raised ? climbs + 1 : 0;
            // sawtooth: a breather after a few raises - not on a hot streak (3.15), where nothing was tense
            if (climbs >= Mathf.Max(1, tuning.breatherEvery))
            {
                if (!(tuning.hotSkipBreathers315 && HotNow)) breatherNext = true;
                climbs = 0;
            }
            if (Debug.isDebugBuild)
                Debug.Log($"[Difficulty312] level {level} {LastGrade}: {lvlClose}/{lvlTapLegs} close calls, try {tries}" +
                          $"{(lvlBreather ? ", was a breather" : "")} -> easy streak {easyStreak}, heat {was:+0.0;-0.0;0} -> " +
                          $"{runHeat:+0.0;-0.0;0}{(HotNow ? $", HOT streak {hotN}" : "")}{(breatherNext && tuning.breathersOn ? ", next level a breather" : "")}");
        }
        lvlTapLegs = lvlClose = 0;
        lvlRevived = false;
    }

    void ResetHeat()
    {
        LastGradeLevel = 0;
        runHeat = 0f;
        easyStreak = lvlTapLegs = lvlClose = climbs = lvlLegs = hotN = 0;
        lvlRevived = breatherNext = lvlBreather = false;
    }

    /// <summary>A level the player has never cleared (it is their furthest unlocked one, or past it).</summary>
    bool Frontier(int checkpoint) => !Sandbox && checkpoint >= Mathf.Max(1, SaveSystem.RealHighestCheckpoint);

    /// <summary>The session warm-up applies to the next run's first level (a placed player, Auto, after a long break).</summary>
    /// 3.15: also a player past level 1 who was never placed (their tutorial run was not counted before 3.15 adopted it).
    bool WarmupNow => tuning.warmupOn && warmupDue && !Sandbox &&
                      (Auto.S.placed || Auto.S.levelClears[1] > 0 || (Is315 && !NewPlayer));

    /// <summary>A freefall level (past the authored ones): Auto's D does not reach it, so it teaches Auto nothing.</summary>
    bool Freefall(int checkpoint)
    {
        var spec = gen != null && gen.difficultyProfile != null ? gen.difficultyProfile.Spec311(Mathf.Max(0, checkpoint - 1)) : null;
        return spec != null && spec.freefall;
    }

    /// <summary>3.15: this level attempt moves Auto's learned level (an Auto run on one control scheme, not endless practice,
    /// not a freefall level; the learner level 1 only keeps its books).</summary>
    bool TeachesAttempt(int checkpoint) => Attempts315 && !EndlessRun.Active && !runMixed && !Freefall(checkpoint);

    /// <summary>The Elo prior Auto's learned shift sits on (AutoDifficulty312.BaseSkill), from the skill profile as it stands.</summary>
    float BaseNow
    {
        get
        {
            var sp = SkillProfile311.Instance;
            float tier = sp != null && sp.Model != null ? sp.Model.Tier : 0f;
            int legs = sp != null && sp.Model != null ? sp.Model.S.legs : 0;
            return Auto.BaseSkill(tier, legs);
        }
    }

    /// <summary>How far into the current level the player is (0 = its start, 1 = its door), or -1 if unknown.</summary>
    float LevelProgress(int checkpoint)
    {
        var spec = gen != null && gen.difficultyProfile != null ? gen.difficultyProfile.Spec311(Mathf.Max(0, checkpoint - 1)) : null;
        if (spec == null || spec.length <= 1) return -1f;
        return Mathf.Clamp01(lvlLegs / (float)spec.length);
    }

    // ------------------------------------------------------------------ level 1 learner: stats and placement

    void OnTap(int dir)
    {
        if (!learnerRun || gen == null || runner == null) return;
        var s = gen.PlayerSegment;
        if (s == null || s.cycle != 0) return;
        if (s != tapLeg)
        {
            tapLeg = s; tapsOnLeg = 0; firstTapOnLeg = Time.time - runner.LastLandingTime;
            // a swipe is known only once the finger has travelled: placement reads it as the tap it would have been
            if (SwipeNow) firstTapOnLeg = Mathf.Max(0.03f, firstTapOnLeg - tuning.swipeTapLag);
        }
        tapsOnLeg++;
    }

    void OnLegDone(DynamicPathGenerator.Segment s, float result)
    {
        if (inRun && s != null) lvlLegs++;   // where in the level a death comes (LevelProgress)
        // heat stats: every played tap leg of the level (door and boost legs aside); a rescue / shield save = a close call
        if (inRun && runAuto && s != null && s.portalRole == 0 && !s.boost && (s.taps > 0 || result < 0.99f))
        {
            lvlTapLegs++; attTapLegs++;
            if (result < 0.99f) { lvlClose++; attClose++; }
        }
        if (!learnerRun || s == null || s.cycle != 0 || s.portalRole != 0 || s.boost) return;
        int taps = s == tapLeg ? tapsOnLeg : 0;
        L1Taps += taps;
        L1Needed += Mathf.Max(0, s.taps);
        if (s.taps > 0 || taps > 0)
        {
            L1TapLegs++;
            if (result < 0.99f) L1CloseCalls++;
        }
        if (s.taps == 1 && s == tapLeg && firstTapOnLeg > 0.02f && firstTapOnLeg <= s.seconds) L1FirstTaps.Add(firstTapOnLeg);
        if (s == tapLeg) { tapLeg = null; tapsOnLeg = 0; firstTapOnLeg = -1f; }
    }

    /// <summary>Median first-tap time on one-roll legs this learner run (s), or -1.</summary>
    public float L1FirstTap
    {
        get
        {
            int n = L1FirstTaps.Count;
            if (n == 0) return -1f;
            var a = new System.Collections.Generic.List<float>(L1FirstTaps);
            a.Sort();
            return n % 2 == 1 ? a[n / 2] : 0.5f * (a[n / 2 - 1] + a[n / 2]);
        }
    }

    /// <summary>Share of level-1 corners played clean this learner run: no wrong tap (two extra taps each) and no close call.</summary>
    public float L1Clean => L1TapLegs <= 0 ? -1f
        : Mathf.Clamp01(1f - (Mathf.Max(0, L1Taps - L1Needed) * 0.5f + L1CloseCalls) / L1TapLegs);

    float Provisional() => Auto.Placement(L1FirstTap, L1FirstTaps.Count, L1Clean, Auto.S.levelAttempts[1] + 1);

    void ResetL1Stats()
    {
        L1FirstTaps.Clear();
        L1TapLegs = L1Taps = L1Needed = L1CloseCalls = 0;
        tapLeg = null; tapsOnLeg = 0; firstTapOnLeg = -1f;
    }

    float AutoLevel(int checkpoint, int mercy)
    {
        var sp = SkillProfile311.Instance;
        float tier = sp != null && sp.Model != null ? sp.Model.Tier : 0f;
        int legs = sp != null && sp.Model != null ? sp.Model.S.legs : 0;
        return Auto.LevelFor(checkpoint, tier, legs, mercy, SwipeNow);
    }

    /// <summary>Swipe controls are on (the settings choice; the tutorial forces taps). Auto then uses the swipe level.</summary>
    public bool SwipeNow => runner != null ? runner.SwipeControls : ControlSettings.Mode == ControlMode.Flick;

    /// <summary>The player's level 0..10 (Auto's estimate, whatever mode is picked) on the controls in use.</summary>
    public float Skill => SkillOn(SwipeNow);

    /// <summary>The player's level on tap (false) or swipe (true) controls.</summary>
    public float SkillOn(bool swipe)
    {
        var sp = SkillProfile311.Instance;
        float tier = sp != null && sp.Model != null ? sp.Model.Tier : 0f;
        int legs = sp != null && sp.Model != null ? sp.Model.S.legs : 0;
        return Auto.Skill(tier, legs, swipe);
    }

    void OnModeChanged(DifficultyMode312 m)
    {
        Adaptive311.AppliesInFreefall = m != DifficultyMode312.Auto;
        // Not applied now: the level on screen keeps its numbers. The next restart or door picks the new mode up.
        // Between runs (waiting to start / game over) it is safe to apply at once.
        if (runner != null && (runner.IsWaitingToStart || runner.IsGameOver)) ReApply();
    }

    void ReApply()
    {
        var sp = SkillProfile311.Instance;
        if (sp == null || sp.Model == null) return;
        sp.ApplyFor(crc != null ? crc.StartCheckpoint : 1);
    }

    // ------------------------------------------------------------------ run timing

    void Update()
    {
        if (runner == null) return;
        bool rebuilding = runner.IsRebuilding;
        if (rebuilding && !wasRebuilding)
        {
            FinishRun(dead || runSeconds >= tuning.targetHigh);   // a death counts; a restart while alive only if it was a long run
            ReApply();             // the new path is laid after the old one sinks: give it the mode / Auto D as they now stand
        }
        wasRebuilding = rebuilding;

        if (runner.IsRunning)
        {
            if (!inRun)
            {
                inRun = true; dead = false; runSeconds = 0f;
                ignoreRun = TutorialManager.Running || SkillProfile311.RecordingOff;
                tutorialRun = TutorialManager.Running && !SkillProfile311.RecordingOff && Is315;
                runAuto = DifficultySettings312.Mode == DifficultyMode312.Auto && AppliedMode == DifficultyMode312.Auto;
                int startCp = crc != null ? crc.StartCheckpoint : 1;
                learnerRun = runAuto && !ignoreRun && startCp <= 1 && Auto.Learner(NewPlayer) >= 1f;
                placedThisRun = false;
                runSwipe = SwipeNow;
                runMixed = false;
                ResetL1Stats();
                ResetHeat();
                BeginAttempt(startCp);
            }
            else if (dead) { dead = false; lvlRevived = true; }   // revived: the run goes on (the level counts as a struggle)
            else if (tutorialRun && !TutorialManager.Running) AdoptHandover();
            if (SwipeNow != runSwipe) runMixed = true;   // controls switched mid-run: it teaches neither level
            bool paused = pause != null && pause.Current == PauseController.State.Paused;
            // real seconds; a dev speed-up (TimeScaleMixer Debug / Hotkey, bot studies) counts as the time a person would spend
            if (!paused && Time.timeScale > 0.001f)
                runSeconds += Time.unscaledDeltaTime * Mathf.Max(1f, TimeScaleMixer.Get(TimeScaleMixer.Source.Debug) * TimeScaleMixer.Get(TimeScaleMixer.Source.Hotkey));
        }
        else if (runner.IsGameOver && inRun) dead = true;
    }

    /// <summary>
    /// 3.15: the tutorial has handed over and level 1 carries on in the same run - from here it is the player's first real
    /// run: a learner run (new player) whose corner stats start now and whose level-1 door places them, as a restart would.
    /// Before 3.15 the whole run was ignored, so a new player who went on past level 1 was never placed.
    /// </summary>
    void AdoptHandover()
    {
        tutorialRun = false;
        if (SkillProfile311.RecordingOff) return;
        ignoreRun = false;
        runSeconds = 0f;
        runAuto = DifficultySettings312.Mode == DifficultyMode312.Auto && AppliedMode == DifficultyMode312.Auto;
        int cp = gen != null ? gen.PortalsTaken + 1 : 1;
        learnerRun = runAuto && cp <= 1 && Auto.Learner(NewPlayer) >= 1f;
        placedThisRun = false;
        runSwipe = SwipeNow;
        runMixed = false;
        ResetL1Stats();
        ResetHeat();
        lvlLegs = Mathf.Max(0, PlayerLegPos());   // legs already behind in level 1 (where a death comes)
        attTapLegs = attClose = 0;
        if (Debug.isDebugBuild)
            Debug.Log($"[Difficulty312] tutorial hand-over: run counted from here (level {cp}, leg {lvlLegs}, learner {learnerRun}, " +
                      $"D {PlayedLevelAt(cp):0.0})");
    }

    void FinishRun(bool count)
    {
        if (!inRun) return;
        inRun = false;
        tutorialRun = false;
        warmupDue = false;   // the warm-up is the session's first run only
        if (!ignoreRun) Auto.S.lastPlayTicks = System.DateTime.UtcNow.Ticks;
        if (count && !ignoreRun)
        {
            // a learner run that never left level 1 was learning the controls, not showing the player's level
            bool teach = runAuto && !runMixed && (!learnerRun || placedThisRun);
            if (Attempts315) Auto.OnRunEnd315(runSeconds, teach && !EndlessRun.Active, runHeat, runSwipe, BaseNow);   // the attempts taught already
            else Auto.OnRun(runSeconds, teach, runHeat, runSwipe);
            Auto.S.lastSkill = Skill;
            Save();
        }
        dead = false;
        runSeconds = 0f;
        learnerRun = false;
        ResetHeat();   // the next run (and the ReApply laying it) starts from the learned level
    }

    void OnCleared(int checkpoint)
    {
        lvlLegs = 0;   // a new level starts at this door
        float closeShare = attTapLegs > 0 ? attClose / (float)attTapLegs : -1f;
        float playedD = PlayedLevelAt(checkpoint);
        bool frontier = attFrontier;
        BeginAttempt(checkpoint + 1);
        if (!ignoreRun && inRun) Auto.NoteStuckClear(checkpoint);   // any mode: the wall is down
        if (ignoreRun || !runAuto) return;
        bool learnerLevel = learnerRun && checkpoint <= 1;
        if (!learnerLevel && TeachesAttempt(checkpoint))
        {
            float moved = Auto.OnAttempt315(checkpoint, true, -1f, runSwipe, false, BaseNow, closeShare, frontier);
            if (Debug.isDebugBuild)
                Debug.Log($"[Difficulty312] level {checkpoint} cleared at D {playedD:0.0} (close calls {Mathf.Max(0f, closeShare) * 100f:0}%, " +
                          $"grade {LastGrade}, hot streak {Auto.HotStreak(runSwipe)}) -> Auto {moved:+0.00;-0.00;0}, level now {Skill:0.0}");
        }
        else Auto.OnLevel(checkpoint, true, learnerLevel, runSwipe || runMixed);
        if (learnerLevel && !Auto.S.placed && Auto.S.levelClears[1] == 1)
        {
            float tap = L1FirstTap, clean = L1Clean;
            int attempts = Auto.S.levelAttempts[1];
            float d = Auto.Placement(tap, L1FirstTaps.Count, clean, attempts);
            Auto.Place(d, SkillOn(false), tap, clean, attempts);   // placement sets the tap level; swipe sits swipeAdjust from it
            if (TeachesAttempt(checkpoint) && !runSwipe) Auto.SeedHot315(d, attempts);   // a strong first read starts the hot streak
            lvlTapLegs = lvlClose = 0;   // the first run's next door judges level 2 alone
            Auto.S.lastSkill = Skill;
            placedThisRun = true;
            Debug.Log($"[Difficulty312] new player placed at D {d:0.0} (first tap {tap:0.00}s over {L1FirstTaps.Count} legs, clean {clean:0.00}, " +
                      $"level 1 cleared at attempt {attempts}; level 2 was laid at {AppliedLevel:0.0})");
            Placed?.Invoke(d, tap, clean, attempts);
            Save();
        }
    }

    void OnDied(int checkpoint)
    {
        // the level's stuck relief was already easing this attempt (counted before this death is)
        bool reliefWasOn = PlayedReliefAt(checkpoint) > 0f;
        // stuck relief counts before the restart / revive is laid (SkillProfile311 applies right after this event)
        if (!ignoreRun && inRun && StuckReliefMode(DifficultySettings312.Mode)) Auto.NoteStuckDeath(checkpoint, PlayerLegPos());
        if (ignoreRun || !runAuto) return;
        float at = LevelProgress(checkpoint);
        float closeShare = attTapLegs > 0 ? attClose / (float)attTapLegs : -1f;
        attTapLegs = attClose = 0;   // a revive carries on in the same level: a fresh attempt from here
        // a death cools the heat before the restart / revive is laid (SkillProfile311 applies right after this event);
        // dying early in a level the heat made harder = that raise overshot: keep less of it
        if (runHeat > 0f)
        {
            float keep = Mathf.Clamp01(tuning.heatKeptOnDeath);
            if (at >= 0f && at < tuning.earlyDeathShare) keep *= Mathf.Clamp01(tuning.earlyDeathHeatKeep);
            runHeat *= keep;
        }
        easyStreak = climbs = 0;
        bool learnerLevel = learnerRun && checkpoint <= 1;
        float moved = 0f;
        if (!learnerLevel && TeachesAttempt(checkpoint))
            moved = Auto.OnAttempt315(checkpoint, false, at, runSwipe, reliefWasOn, BaseNow);
        else Auto.OnLevel(checkpoint, false, learnerLevel, runSwipe || runMixed, at);
        if (Attempts315)
        {
            // kept now: the restart is laid with it, and closing the app on the death screen does not lose it
            Auto.S.lastPlayTicks = System.DateTime.UtcNow.Ticks;
            Auto.S.lastSkill = Skill;
            Save();
        }
        if (Debug.isDebugBuild)
            Debug.Log($"[Difficulty312] died in level {checkpoint} at {(at < 0f ? "?" : (at * 100f).ToString("0") + " %")} " +
                      $"(try {Auto.TriesAt(checkpoint) - 1}, D {PlayedLevelAt(checkpoint):0.0}, relief {PlayedReliefAt(checkpoint):0.0}, " +
                      $"close calls {Mathf.Max(0f, closeShare) * 100f:0}%), heat now {runHeat:+0.0;-0.0;0}" +
                      (Attempts315 ? $", Auto {moved:+0.00;-0.00;0}, level now {Skill:0.0}" : ""));
    }

    public void Save()
    {
        if (Auto == null || SkillProfile311.RecordingOff || Sandbox) return;
        Auto.S.Save();
    }

    /// <summary>Study: a brand-new player from now on (this Auto and the skill profile), in memory only, until play ends.</summary>
    public void UseSandbox()
    {
        Sandbox = true;
        Auto = new AutoDifficulty312(tuning, new AutoSave312());
        Auto.Use315 = Is315;
        if (SkillProfile311.Instance != null) SkillProfile311.Instance.UseSandbox();
        learnerRun = false;
        ResetL1Stats();
        ResetHeat();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSandbox() { Sandbox = false; sessionChecked = warmupDue = false; }

    /// <summary>Dev: forget everything Auto learned.</summary>
    public void ResetAuto()
    {
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new AutoSave312()), Auto.S);
        Auto.S.Fix();
        ResetHeat();
        Save();
    }

    // ------------------------------------------------------------------ bootstrap

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // sceneLoaded runs after the scene's Awakes and before its Starts: the filter is in before SkillProfile311.Start
    // lays the first path.
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (GameLaunchRequest.IsGameScene(scene.name))
        {
            if (FindFirstObjectByType<Difficulty312>() != null) return;
            if (FindFirstObjectByType<SkillProfile311>() == null && FindFirstObjectByType<Scene311Systems>() == null) return;
            var go = new GameObject("Difficulty312");
            go.AddComponent<Difficulty312>();
            go.AddComponent<DifficultyPauseUI312>();
            go.AddComponent<DifficultyBonus312>();   // Hard / Ultra coin + diamond bonus, paid before the doubler and character bonus
            go.AddComponent<SwipeHud312>();          // swipe controls only: first-time card + an arrow per swipe
        }
        else if (scene.name == GameLaunchRequest.MenuScene)
        {
            if (FindFirstObjectByType<DifficultyMenuUI312>() == null) new GameObject("DifficultyMenu312").AddComponent<DifficultyMenuUI312>();
        }
    }
}
