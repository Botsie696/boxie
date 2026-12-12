using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// What the menu asks the game scene to do on its next load: which checkpoint to start at. Set by the menu (JourneyMenu,
/// MenuScene; every MENU button in the game - pause, death screen, tutorial end panel - goes back there), consumed once
/// by CheckpointRunController in the game scene (a direct Play of 3.6 in the editor = a normal start).
/// </summary>
public static class GameLaunchRequest
{
    public const string GameScene = "MainScene prop camera 3.12";
    /// <summary>3.14 = a copy of the game scene for the mode M camera (CameraParentRotator.ModeM.cs). Not in the menu: played
    /// straight from the editor. Every system gated on the game scene runs there too (IsGameScene).</summary>
    public const string CameraTestScene = "MainScene prop camera 3.14";
    /// <summary>3.15 = a copy of 3.14 for the branching path (DynamicPathGenerator.Fork315.cs). Like 3.14: not in the menu,
    /// played from the editor, and treated as the game scene everywhere 3.14 is.</summary>
    public const string BranchTestScene = "MainScene prop camera 3.15";
    /// <summary>3.16 = a copy of 3.15 for the mobile performance pass (2026-12-08, Android focus: loading, frame rate,
    /// look parity with iPhone). It IS 3.15 in every rule (Is315Family): same levels, forks, tutorial, saves, A/B, ads.
    /// Only the performance work is gated on it (Scene316.Active), so 3.15 stays exactly as it was.</summary>
    public const string PerfScene = "MainScene prop camera 3.16";
    /// <summary>3.15 or its 3.16 performance copy: every 3.15 rule applies to both.</summary>
    public static bool Is315Family(string sceneName) => sceneName == BranchTestScene || sceneName == PerfScene;
    /// <summary>True for the editor-only copies of the game scene (3.14 camera, 3.15 branches, 3.16 performance).</summary>
    public static bool IsTestCopy(string sceneName) => sceneName == CameraTestScene || Is315Family(sceneName);
    /// <summary>True for the game scene and its 3.14 / 3.15 / 3.16 copies.</summary>
    public static bool IsGameScene(string sceneName) => sceneName == GameScene || IsTestCopy(sceneName);

    /// <summary>
    /// The gameplay scene the menu and the tutorial launch: 3.16 (performance copy of 3.15) when it is in the build's scene
    /// list, else 3.15 (branches) when it is, else the 3.12 game scene. The scene list is the switch - Tools > Build Scenes
    /// (Use 3.16 Set / Use 3.15 Set / Restore Saved List).
    /// </summary>
    public static string PlayScene => Application.CanStreamedLevelBeLoaded(PerfScene) ? PerfScene
        : Application.CanStreamedLevelBeLoaded(BranchTestScene) ? BranchTestScene : GameScene;

    /// <summary>The scene name saves are kept under (bests, endless bests, journey progress): 3.15 / 3.16 play on 3.12's
    /// saves, so the journey map, stars and records carry straight across (and back, if 3.12 is launched again).</summary>
    public static string SaveScene(string sceneName) => Is315Family(sceneName) ? GameScene : sceneName;
    public const string MenuScene = "JourneyMenu";   // the journey map (was "MainUi", still in the build list)

    static int checkpointIndex;
    static bool pending, endlessPending;

    /// <summary>True when the request Consume just handed out was an ENDLESS one (that checkpoint's theme, forever).</summary>
    public static bool ConsumedEndless { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { checkpointIndex = 0; pending = false; endlessPending = false; ConsumedEndless = false; }

    public static bool Pending => pending;

    /// <summary>Asks for a start at this checkpoint (1 = the run start).</summary>
    public static void Set(int checkpoint, bool endless = false)
    {
        checkpointIndex = Mathf.Max(1, checkpoint);
        endlessPending = endless;
        pending = true;
    }

    /// <summary>The requested checkpoint (1 when nothing was asked), and whether it came from the menu. Clears the request.</summary>
    public static int Consume(out bool fromMenu)
    {
        fromMenu = pending;
        ConsumedEndless = pending && endlessPending;
        endlessPending = false;
        int c = pending ? checkpointIndex : 1;
        pending = false;
        checkpointIndex = 0;
        return Mathf.Max(1, c);
    }

    /// <summary>Sets the request and starts loading the game scene (async; the caller may hold activation for a transition).</summary>
    public static AsyncOperation LoadGame(int checkpoint, bool allowActivation = true, bool endless = false)
    {
        Set(checkpoint, endless);
        TimeScaleMixer.ResetAll();   // a run never starts with a frozen or slowed time carried over (the mixer is static)
        // A player who has not done the tutorial yet starts in the tutorial scene (3.13 tutorial), which ends by loading
        // this game scene (TutorialCompleted is saved at its hand-over, so the second call comes straight here).
        // Only a start at level 1: the tutorial scene is an older copy of the game scene (it has no Ocean Drive, and will
        // not get levels added later), so a later level - picked with progress or the ALL LEVELS debug - always loads the
        // game scene itself.
        // 3.15 (PlayScene when it is in the build) runs the first-run lessons INSIDE the game, as 3.14 does (Tut313Buddy
        // .AutoScenes: the guide is added while TutorialCompleted is unset), so only a 3.12 launch detours to the tutorial
        // scene. With 3.15, a cold start of a new player comes here from the splash (BossSplash) and HOW TO PLAY (menu "?",
        // Tut313Replay) is level 1 here too; only a 3.12 build still replays in the 3.13 scene.
        string scene = PlayScene;
        if (scene == GameScene && !endless && checkpoint <= 1 && !TutorialManager.Completed && Application.CanStreamedLevelBeLoaded(Tut313Replay.Scene)) scene = Tut313Replay.Scene;
        // 2026-12-06: the menu has been loading this scene's assets in the background (GameAssetPreload); the scene load
        // queues behind that, so finish it sooner (Normal: still smooth under the menu's iris; the menu raises it after).
        GameAssetPreload.Hurry(ThreadPriority.Normal);
        ShaderWarmup.Warm(checkpoint);   // the level about to be played (worker threads; a no-op if already warmed)
        AsyncOperation op = SceneManager.LoadSceneAsync(scene);
        if (op != null) op.allowSceneActivation = allowActivation;
        return op;
    }
}
