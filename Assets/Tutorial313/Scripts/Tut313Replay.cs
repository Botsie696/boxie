using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The main menu's "?" button: opens the tutorial scene (3.13 tutorial) for a short replay of the lessons. Tut313Buddy
/// takes the request in its Awake: the lessons run whether or not the player finished them before, end after a few
/// corners on a panel (MENU / PLAY), and the player's saved "tutorial done" flag is left as it was.
/// </summary>
public static class Tut313Replay
{
    public const string Scene = "MainScene prop camera 3.13 tutorial";

    static bool requested;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { requested = false; }

    /// <summary>Asks for a replay and loads the tutorial scene.</summary>
    public static void Open()
    {
        requested = true;
        TimeScaleMixer.ResetAll();   // never carry a frozen or slowed time into the tutorial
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
