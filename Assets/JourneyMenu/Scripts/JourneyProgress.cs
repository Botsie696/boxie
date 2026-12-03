using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// What the journey map needs to know about progress that the save file does not keep:
///   Furthest      the furthest leg (DynamicPathGenerator.Score, absolute) any normal run of the game scene has reached.
///                 With the checkpoint set's portal legs this gives "how far into the next level you have got" - the lit dots
///                 between the current level and the next one. Recorded by JourneyProgressProbe, which this class drops into
///                 the game scene whenever it loads (no gameplay script is changed). Endless runs do not count.
///   Seen*         what the map showed last time, so it can animate only what changed since (new dots, new levels). Kept
///                 apart from SaveSystem.NewlyUnlocked on purpose: MainUi clears that flag when it celebrates.
/// All in PlayerPrefs (Settings > RESET GAME deletes them with the rest of the progress).
/// </summary>
public static class JourneyProgress
{
    /// <summary>Key prefix. Tests switch it (with SaveSystem.UseFile) so they never touch the player's real progress.</summary>
    public static string Prefix = "Journey.";

    static string FurthestKey => Prefix + "Furthest." + GameLaunchRequest.GameScene;
    static string SeenHighestKey => Prefix + "SeenHighest";
    static string SeenFurthestKey => Prefix + "SeenFurthest";

    /// <summary>Furthest absolute leg reached in a normal run of the game scene (0 = none yet).</summary>
    public static int Furthest => PlayerPrefs.GetInt(FurthestKey, 0);

    /// <summary>Raises the furthest leg (never lowers it). PlayerPrefs is written to disk by the caller's Save.</summary>
    public static bool Record(int leg)
    {
        if (leg <= Furthest) return false;
        PlayerPrefs.SetInt(FurthestKey, leg);
        return true;
    }

    /// <summary>Tests: sets the furthest leg outright.</summary>
    public static void SetFurthest(int leg) => PlayerPrefs.SetInt(FurthestKey, Mathf.Max(0, leg));

    /// <summary>The highest level the map has shown as unlocked (0 = the map was never opened).</summary>
    public static int SeenHighest
    {
        get => PlayerPrefs.GetInt(SeenHighestKey, 0);
        set { PlayerPrefs.SetInt(SeenHighestKey, value); PlayerPrefs.Save(); }
    }

    /// <summary>The furthest leg the map has shown as lit dots.</summary>
    public static int SeenFurthest
    {
        get => PlayerPrefs.GetInt(SeenFurthestKey, 0);
        set { PlayerPrefs.SetInt(SeenFurthestKey, value); PlayerPrefs.Save(); }
    }

    // ------------------------------------------------------------------ the probe goes into every game scene load

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { SceneManager.sceneLoaded -= OnLoaded; Prefix = "Journey."; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnLoaded(Scene s, LoadSceneMode mode)
    {
        if (!s.IsValid() || GameLaunchRequest.SaveScene(s.name) != GameLaunchRequest.GameScene) return;   // 3.12, or 3.15 on its saves
        foreach (GameObject root in s.GetRootGameObjects())
            if (root.GetComponent<JourneyProgressProbe>() != null) return;
        var go = new GameObject("JourneyProgressProbe");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<JourneyProgressProbe>();
    }
}
