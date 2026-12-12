using UnityEngine;

/// <summary>
/// 2026-12-08 (user, Android: "ensure ... it won't sleep"): the game never told the phone to keep the screen on, so a
/// run without touches (or a long load) let the screen dim and lock. Every scene, every build: never sleep while the
/// game is open (the phone still sleeps normally when the app is in the background).
/// </summary>
public static class KeepAwake
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot() => Screen.sleepTimeout = SleepTimeout.NeverSleep;
}
