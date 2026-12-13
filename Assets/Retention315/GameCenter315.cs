using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Game Center (iOS) through Unity's Social API - sign-in, two leaderboards, the Game Center sheet. Nothing on other platforms.
///   SIGN-IN   once per session, when the JOURNEY MENU opens and the tutorial is done - never on the splash or during the
///             first run (the first-time Game Center sheet would cover the tutorial). Returning players get Apple's small
///             "Welcome back" banner; a cancelled sign-in is not asked again this session (iOS itself stops after 3 cancels).
///   SCORES    BoardBestRun = the best run score shown on the death screen, BoardFurthestLevel = the furthest level unlocked.
///             The death screen calls ReportRun; the best values are kept in PlayerPrefs and only sent when they beat what
///             was last sent (so a player who is signed out keeps them until the next sign-in).
///   SHEET     Settings > GAME CENTER opens Apple's leaderboards sheet (signs in first when needed).
/// APP STORE CONNECT must have both leaderboards with exactly these ids (Features > Game Center), and the App ID Game Center
/// (on by default). The Xcode capability + GameKit come from GameCenterPostBuild315.
/// </summary>
public static class GameCenter315
{
    public const string BoardBestRun = "bloop_best_run";
    public const string BoardFurthestLevel = "bloop_furthest_level";
    /// <summary>Rescue quest (curve scene): most coins picked up in one run. Create it in App Store Connect (Integer, high to low).</summary>
    public const string BoardCurveCoins = "bloop_curve_coins";

    const string BestRunKey = "GC.BestRun", SentRunKey = "GC.SentRun", BestLevelKey = "GC.BestLevel", SentLevelKey = "GC.SentLevel";
    const string BestCurveKey = "GC.BestCurve", SentCurveKey = "GC.SentCurve";

    static bool tried, signingIn, sending;

    /// <summary>A real iPhone / iPad (Game Center does nothing in the editor or on Android).</summary>
    public static bool Available => Application.platform == RuntimePlatform.IPhonePlayer;
    public static bool SignedIn => Available && Social.localUser != null && Social.localUser.authenticated;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { tried = signingIn = sending = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        if (!Available) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (tried || !TutorialManager.Completed) return;
        if (Object.FindFirstObjectByType<JourneyMenuController>() == null) return;   // the menu only: calm, never mid-run
        SignIn(null);
    }

    static void SignIn(System.Action<bool> done)
    {
        if (!Available) { done?.Invoke(false); return; }
        if (SignedIn) { done?.Invoke(true); return; }
        if (signingIn) { done?.Invoke(false); return; }
        tried = signingIn = true;
        Social.localUser.Authenticate(ok =>
        {
            signingIn = false;
            Debug.Log("[GameCenter] sign-in " + (ok ? "OK" : "declined / failed"));
            Telemetry.Event("game_center", ("step", ok ? "signed_in" : "sign_in_failed"));
            if (ok) Flush();
            done?.Invoke(ok);
        });
    }

    /// <summary>The death screen: this run's score and the furthest level unlocked. Cheap; sends only new bests.</summary>
    public static void ReportRun(int score, int furthestLevel)
    {
        if (!Available) return;
        bool changed = false;
        if (score > PlayerPrefs.GetInt(BestRunKey, 0)) { PlayerPrefs.SetInt(BestRunKey, score); changed = true; }
        if (furthestLevel > PlayerPrefs.GetInt(BestLevelKey, 0)) { PlayerPrefs.SetInt(BestLevelKey, furthestLevel); changed = true; }
        if (changed) PlayerPrefs.Save();
        Flush();
    }

    /// <summary>Rescue quest: the best coins of one curve run (sends only new bests; queued until signed in).</summary>
    public static void ReportCurveCoins(int coins)
    {
        if (!Available) return;
        if (coins > PlayerPrefs.GetInt(BestCurveKey, 0)) { PlayerPrefs.SetInt(BestCurveKey, coins); PlayerPrefs.Save(); }
        Flush();
    }

    static void Flush()
    {
        if (!SignedIn || sending) return;
        int run = PlayerPrefs.GetInt(BestRunKey, 0), level = PlayerPrefs.GetInt(BestLevelKey, 0), curve = PlayerPrefs.GetInt(BestCurveKey, 0);
        if (run > PlayerPrefs.GetInt(SentRunKey, 0)) Send(BoardBestRun, run, SentRunKey);
        else if (level > PlayerPrefs.GetInt(SentLevelKey, 0)) Send(BoardFurthestLevel, level, SentLevelKey);
        else if (curve > PlayerPrefs.GetInt(SentCurveKey, 0)) Send(BoardCurveCoins, curve, SentCurveKey);
    }

    static void Send(string board, int value, string sentKey)
    {
        sending = true;
        Social.ReportScore(value, board, ok =>
        {
            sending = false;
            if (ok) { PlayerPrefs.SetInt(sentKey, Mathf.Max(value, PlayerPrefs.GetInt(sentKey, 0))); PlayerPrefs.Save(); Flush(); }
            else Debug.LogWarning("[GameCenter] ReportScore " + board + " = " + value + " failed (leaderboard missing in App Store Connect?)");
        });
    }

    /// <summary>Settings > GAME CENTER: Apple's leaderboards sheet (signs in first if needed).</summary>
    public static void ShowLeaderboards()
    {
        if (!Available) return;
        Telemetry.Event("game_center", ("step", "open_sheet"));
        if (SignedIn) { Social.ShowLeaderboardUI(); return; }
        tried = false;   // an explicit tap may ask again
        SignIn(ok => { if (ok) Social.ShowLeaderboardUI(); });
    }
}

/// <summary>
/// The App Store rating prompt (iOS SKStoreReviewController via Unity), asked only right after a happy moment: the death
/// screen's level-unlock celebration has just finished (HappyMoments315). Apple's own rules apply on top (at most 3 shows a
/// year, the player can switch them off; never after a button tap). Ours: the first ask once 4 levels are open, a second
/// once 9 are open and at least 4 days later, never more.
/// </summary>
public static class StoreReview315
{
    const string AsksKey = "Review.Asks", LastKey = "Review.LastDay";

    static int Today => (int)(System.DateTime.UtcNow - new System.DateTime(2026, 1, 1)).TotalDays;

    public static bool Due(int highestLevel)
    {
        if (Application.platform != RuntimePlatform.IPhonePlayer && !Application.isEditor) return false;
        int asks = PlayerPrefs.GetInt(AsksKey, 0);
        if (asks == 0) return highestLevel >= 4;
        if (asks == 1) return highestLevel >= 9 && Today - PlayerPrefs.GetInt(LastKey, 0) >= 4;
        return false;
    }

    public static void Ask(string why)
    {
        int asks = PlayerPrefs.GetInt(AsksKey, 0) + 1;
        PlayerPrefs.SetInt(AsksKey, asks);
        PlayerPrefs.SetInt(LastKey, Today);
        PlayerPrefs.Save();
        Telemetry.Event("review_prompt", ("why", why), ("ask", asks));
#if UNITY_IOS && !UNITY_EDITOR
        bool shown = UnityEngine.iOS.Device.RequestStoreReview();
        Debug.Log("[Review] asked (" + why + ", #" + asks + ") - iOS " + (shown ? "accepted the request" : "refused it"));
#else
        Debug.Log("[Review] would ask for a rating now (" + why + ", #" + asks + ") - iPhone only");
#endif
    }
}

