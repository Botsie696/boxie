using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The main menu's "?" button (HOW TO PLAY). With 3.15 as the game scene (GameLaunchRequest.PlayScene, 2026-12-04): level 1
/// of the game, starting with the lessons (the starter bridge, the corners, "YOU'RE READY!") at the tutorial's easy pace and
/// wider close-call window, then level 1 simply carries on - Tut313Buddy.AutoAdd takes the request when 3.15 loads. The
/// player's saved "tutorial done" flag is left exactly as it was (never set, never cleared).
/// Otherwise (3.12 build): the tutorial scene (3.13 tutorial) replays the lessons and goes back to the menu, as before.
/// </summary>
public static class Tut313Replay
{
    public const string Scene = "MainScene prop camera 3.13 tutorial";

    static bool requested;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { requested = false; }

    /// <summary>Asks for a replay and loads level 1 of 3.15 (or the 3.13 tutorial scene in a 3.12 build).</summary>
    public static void Open()
    {
        requested = true;
        TimeScaleMixer.ResetAll();   // never carry a frozen or slowed time into the tutorial
        if (GameLaunchRequest.PlayScene == GameLaunchRequest.BranchTestScene) { GameLaunchRequest.LoadGame(1); return; }
        SceneManager.LoadSceneAsync(Scene);
    }

    /// <summary>True once after Open (the tutorial scene asks on load).</summary>
    public static bool Consume()
    {
        bool r = requested;
        requested = false;
        return r;
    }
}
