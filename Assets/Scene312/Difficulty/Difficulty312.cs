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

    CubeRailRunner runner;
    CheckpointRunController crc;
    PauseController pause;
    DynamicPathGenerator gen;
    bool inRun, dead, ignoreRun, runAuto, wasRebuilding;
    float runSeconds;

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
        Auto = new AutoDifficulty312(tuning, AutoSave312.Load());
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

    void OnApplicationPause(bool p) { if (p) Save(); }

    // ------------------------------------------------------------------ the filter

    TierMods311 Filter(int checkpoint, TierMods311 model)
    {
        DifficultyMode312 mode = DifficultySettings312.Mode;
        bool auto = mode == DifficultyMode312.Auto;
        float d = auto ? AutoLevel(checkpoint, model.mercyStep) : DifficultySettings312.FixedLevel(mode);
        float learner = 0f;
        if (auto && checkpoint <= 1)
        {
            learner = Auto.Learner(NewPlayer);
            d = Auto.LearnerLevel(d, learner);
        }
        else if (auto && checkpoint == 2 && !Auto.S.placed && Auto.S.levelClears[1] == 0 && learnerRun && runner != null && runner.IsRunning)
            d = Provisional();   // the door out of the learner level is ahead: level 2 is laid at the placement it is earning
        AppliedLevel = d;
        AppliedMode = mode;
        Auto.S.lastApplied = d;
        Auto.S.lastSkill = Skill;
        TierMods311 m = DifficultyCurve312.ModsAt(d, model, auto);
        if (learner > 0f)
        {
            m.learner = learner;
            if (learner >= 1f) m.durScale *= 1f + Mathf.Max(0f, tuning.learnerDurAdd);
        }
        return m;
    }

    // ------------------------------------------------------------------ level 1 learner: stats and placement

    void OnTap(int dir)
    {
        if (!learnerRun || gen == null || runner == null) return;
        var s = gen.PlayerSegment;
        if (s == null || s.cycle != 0) return;
        if (s != tapLeg) { tapLeg = s; tapsOnLeg = 0; firstTapOnLeg = Time.time - runner.LastLandingTime; }
        tapsOnLeg++;
    }

    void OnLegDone(DynamicPathGenerator.Segment s, float result)
    {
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
        return Auto.LevelFor(checkpoint, tier, legs, mercy);
    }

    /// <summary>The player's level 0..10 (Auto's estimate, whatever mode is picked).</summary>
    public float Skill
    {
        get
        {
            var sp = SkillProfile311.Instance;
            float tier = sp != null && sp.Model != null ? sp.Model.Tier : 0f;
            int legs = sp != null && sp.Model != null ? sp.Model.S.legs : 0;
            return Auto.Skill(tier, legs);
        }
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
                runAuto = DifficultySettings312.Mode == DifficultyMode312.Auto && AppliedMode == DifficultyMode312.Auto;
                int startCp = crc != null ? crc.StartCheckpoint : 1;
                learnerRun = runAuto && !ignoreRun && startCp <= 1 && Auto.Learner(NewPlayer) >= 1f;
                placedThisRun = false;
                ResetL1Stats();
            }
            else if (dead) dead = false;   // revived: the run goes on
            bool paused = pause != null && pause.Current == PauseController.State.Paused;
            // real seconds; a dev speed-up (TimeScaleMixer Debug / Hotkey, bot studies) counts as the time a person would spend
            if (!paused && Time.timeScale > 0.001f)
                runSeconds += Time.unscaledDeltaTime * Mathf.Max(1f, TimeScaleMixer.Get(TimeScaleMixer.Source.Debug) * TimeScaleMixer.Get(TimeScaleMixer.Source.Hotkey));
        }
        else if (runner.IsGameOver && inRun) dead = true;
    }

    void FinishRun(bool count)
    {
        if (!inRun) return;
        inRun = false;
        if (count && !ignoreRun)
        {
            // a learner run that never left level 1 was learning the controls, not showing the player's level
            Auto.OnRun(runSeconds, runAuto && (!learnerRun || placedThisRun));
            Auto.S.lastSkill = Skill;
            Save();
        }
        dead = false;
        runSeconds = 0f;
        learnerRun = false;
    }

    void OnCleared(int checkpoint)
    {
        if (ignoreRun || !runAuto) return;
        bool learnerLevel = learnerRun && checkpoint <= 1;
        Auto.OnLevel(checkpoint, true, learnerLevel);
        if (learnerLevel && !Auto.S.placed && Auto.S.levelClears[1] == 1)
        {
            float tap = L1FirstTap, clean = L1Clean;
            int attempts = Auto.S.levelAttempts[1];
            float d = Auto.Placement(tap, L1FirstTaps.Count, clean, attempts);
            Auto.Place(d, Skill, tap, clean, attempts);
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
        if (ignoreRun || !runAuto) return;
        Auto.OnLevel(checkpoint, false, learnerRun && checkpoint <= 1);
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
        if (SkillProfile311.Instance != null) SkillProfile311.Instance.UseSandbox();
        learnerRun = false;
        ResetL1Stats();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSandbox() { Sandbox = false; }

    /// <summary>Dev: forget everything Auto learned.</summary>
    public void ResetAuto()
    {
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new AutoSave312()), Auto.S);
        Auto.S.Fix();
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
        }
        else if (scene.name == GameLaunchRequest.MenuScene)
        {
            if (FindFirstObjectByType<DifficultyMenuUI312>() == null) new GameObject("DifficultyMenu312").AddComponent<DifficultyMenuUI312>();
        }
    }
}
