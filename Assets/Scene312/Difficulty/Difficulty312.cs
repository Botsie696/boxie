using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The 3.12 difficulty selector in the game scene (added by Difficulty312Bootstrap when the scene has a SkillProfile311).
/// Installs Adaptive311.Filter, so every time SkillProfile311 hands the tier over (run start, restart, a door ahead)
/// the modifiers come from the chosen mode: a fixed D (Easy 2.5 / Medium 5 / Hard 7.5 / Ultra 10) or Auto's D for
/// that checkpoint (AutoDifficulty312). Times every run (pauses excluded, a revive continues the run) and feeds Auto.
/// A mode picked on the pause screen applies on the next restart or at the next door (never mid-level).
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
    bool inRun, dead, ignoreRun, runAuto, wasRebuilding;
    float runSeconds;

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
        var sp = SkillProfile311.Instance;
        if (sp != null)
        {
            sp.CheckpointCleared += OnCleared;
            sp.RunDied += OnDied;
        }
    }

    void OnDestroy()
    {
        FinishRun(dead || runSeconds >= tuning.targetHigh);   // quitting a long run is still evidence
        var sp = SkillProfile311.Instance;
        if (sp != null) { sp.CheckpointCleared -= OnCleared; sp.RunDied -= OnDied; }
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
        float d = mode == DifficultyMode312.Auto ? AutoLevel(checkpoint, model.mercyStep) : DifficultySettings312.FixedLevel(mode);
        AppliedLevel = d;
        AppliedMode = mode;
        Auto.S.lastApplied = d;
        Auto.S.lastSkill = Skill;
        return DifficultyCurve312.ModsAt(d, model, mode == DifficultyMode312.Auto);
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
            }
            else if (dead) dead = false;   // revived: the run goes on
            bool paused = pause != null && pause.Current == PauseController.State.Paused;
            if (!paused && Time.timeScale > 0.001f) runSeconds += Time.unscaledDeltaTime;
        }
        else if (runner.IsGameOver && inRun) dead = true;
    }

    void FinishRun(bool count)
    {
        if (!inRun) return;
        inRun = false;
        if (count && !ignoreRun)
        {
            Auto.OnRun(runSeconds, runAuto);
            Auto.S.lastSkill = Skill;
            Save();
        }
        dead = false;
        runSeconds = 0f;
    }

    void OnCleared(int checkpoint)
    {
        if (ignoreRun || !runAuto) return;
        Auto.OnLevel(checkpoint, true);
    }

    void OnDied(int checkpoint)
    {
        if (ignoreRun || !runAuto) return;
        Auto.OnLevel(checkpoint, false);
    }

    public void Save()
    {
        if (Auto == null || SkillProfile311.RecordingOff) return;
        Auto.S.Save();
    }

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
        if (scene.name == GameLaunchRequest.GameScene)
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
