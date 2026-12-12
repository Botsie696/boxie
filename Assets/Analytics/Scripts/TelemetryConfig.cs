// Analytics + crash reporting settings in one place (Firebase Analytics + Crashlytics). Everything is DEBUG for now:
// events go to the Unity console (dev builds / editor) and a local file, nothing leaves the phone.
// Event list, dashboards and the go-live checklist: Assets/Analytics/README.md.
//
// 2026-12-07 LIVE ON iOS: Firebase Unity SDK 14.2.0 (Analytics + Remote Config) in Assets/Firebase, FIREBASE_SDK;
// FIREBASE_REMOTE_CONFIG on iOS, UseDebugAnalytics false on iPhone builds (below). 2026-12-08: Android too (same defines,
// FirebaseApp.androidlib/res/values/google-services.xml made from google-services.json by NeonAndroidBuild).
// To go live (when the user hands over the Firebase project):
//   1. Firebase project bloop-ca080: config files in Assets/ServiceKeys/Firebase/iOS/GoogleService-Info.plist (in) and
//      Assets/ServiceKeys/Firebase/Android/google-services.json (still to come). Map of every key: Assets/ServiceKeys/README.md.
//   2. Import the Firebase Unity SDK packages FirebaseAnalytics.unitypackage + FirebaseRemoteConfig.unitypackage (same version;
//      Crashlytics SKIPPED 2026-12-04: its calls compile only with FIREBASE_CRASHLYTICS;
//      External Dependency Manager comes with them - the Google Mobile Ads plugin uses it too). Android: Assets > External
//      Dependency Manager > Android Resolver > Force Resolve.
//   3. Player Settings > Scripting Define Symbols: add FIREBASE_SDK;FIREBASE_REMOTE_CONFIG for iOS and Android, then set
//      UseDebugAnalytics = false. (Remote Config: RemoteConfig/README.md at the project root.)
//   4. (Crashlytics skipped.)
//   5. GA4 (Firebase > Analytics > Custom definitions): register the custom parameters listed in README.md.
public static class TelemetryConfig
{
    // ---- switches ----
#if (UNITY_IOS || UNITY_ANDROID) && !UNITY_EDITOR
    // 2026-12-07: iPhone builds send to Firebase Analytics (SDK 14.2.0 in, FIREBASE_SDK define on iOS). Test builds too:
    // run with -FIRDebugEnabled in the Xcode scheme to watch them in Firebase > DebugView.
    // 2026-12-08: Android phones too (FIREBASE_SDK on Android, google-services.json; DebugView:
    // adb shell setprop debug.firebase.analytics.app com.botsie.boxicle - lowercase since 12-08, as in Play Console).
    public static readonly bool UseDebugAnalytics = false;
#else
    public static readonly bool UseDebugAnalytics = true;   // editor: console + local file only (no Firebase calls even if the SDK is in)
#endif
    public static readonly bool LogToConsole = true;        // [Telemetry] lines in the console - editor / Development builds only
    public static readonly bool WriteLocalFile = true;      // persistentDataPath/telemetry_log.jsonl - editor / Development builds only

    // ---- sessions ----
    // A new session starts when the app comes back after being away this long (also given to Firebase, so its session
    // counts match ours). 5 min is the usual mobile-game value (Firebase's own default is 30 min).
    public const int SessionTimeoutSeconds = 300;

    // ---- one-shot milestones (each logged once per install) ----
    public static readonly int[] RetentionDays = { 1, 2, 3, 7, 14, 30, 60, 90 };   // retention_d1 ... : came back on exactly that calendar day
    public static readonly int[] PlaytimeMinutes = { 5, 15, 30, 60, 120, 300, 600, 1200, 3000, 6000 };   // playtime_milestone
    public static readonly int[] SessionCounts = { 2, 3, 5, 10, 20, 50, 100, 250, 500 };                    // session_milestone
    public static readonly int[] StreakDays = { 2, 3, 5, 7, 14, 30 };                                       // streak_reached
    public static readonly int[] RunCounts = { 1, 5, 10, 25, 50, 100, 250, 500, 1000 };                     // runs_milestone
    public static readonly int[] DeathStreaks = { 5, 10, 20, 40 };                                          // death_streak (same level, no clear)
    public static readonly int[] ProgressFunnelLevels = { 1, 2 };                                           // level_progress: early levels watched closely
    public static readonly int[] ProgressFunnelPercents = { 10, 25, 50, 75, 90 };                           // ...first time the runner gets this % through it

    // ---- signals ----
    public const float QuitAfterDeathSeconds = 20f;   // app left this soon after a death, with no new run = quit_after_death (rage quit)
    public const float QuickRestartSeconds = 4f;      // run_start this soon after a death = "one more go" (quick_restart = 1)
    public const float LowFpsThreshold = 40f;         // a run averaging below this logs perf_low_fps (once per session)
    public const float HitchSeconds = 0.1f;           // a frame longer than this counts as a hitch in run_end
    public const int MaxErrorEventsPerSession = 5;    // client_error events (Crashlytics still gets every exception)
    public const int RecentEventsKept = 60;           // shown in the debug ANALYTICS panel
}
