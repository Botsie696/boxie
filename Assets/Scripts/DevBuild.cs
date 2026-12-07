using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// One switch for "is this a tester's copy?" (2026-12-07, user before the App Store submission: "disable all debug tools
/// like reset game, unlock all, keep the code in ... in the Unity editor I want them ... on my phone from Xcode debug
/// mode, but the App Store build should be release").
///
/// ON  - the Unity editor, Development builds, and an iPhone the game was put on straight from Xcode (Run / Cmd+R).
///       Xcode signs those with a DEVELOPMENT profile: the app carries embedded.mobileprovision with get-task-allow = true,
///       whichever build configuration (Debug or Release) ran it.
/// OFF - App Store and TestFlight installs (Apple re-signs them for distribution and strips the profile) and Ad Hoc
///       copies (get-task-allow = false). If anything goes wrong reading the profile the answer is OFF, so a store
///       player can never see a debug tool.
///
/// What it drives: the debug buttons (UNLOCK ALL, RESET GAME, ALL LEVELS, DEV +1000, REPLAY UNLOCK, ALL SKINS, the
/// Remove Ads sheet's DEBUG block), Google TEST ad units (AdsConfig.UseGoogleTestUnits - so your own phone never shows
/// real ads) and the analytics "build" tag (debug / release) that keeps tester sessions out of the player numbers.
/// One Xcode export therefore serves both: Run it on your phone = tester copy; Archive + upload = store copy.
/// </summary>
public static class DevBuild
{
    static int on = -1, xcode = -1;

    // Read once on the main thread before any scene or ad code runs: Application.dataPath throws off the main thread,
    // and an ad SDK callback must never be the first to ask (a failed read would mean real ads on a test phone).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Warm() => _ = On;

    public static bool On
    {
        get
        {
            if (on >= 0) return on == 1;
            if (Application.isEditor || Debug.isDebugBuild) { on = 1; return true; }
            if (xcode < 0) xcode = ReadXcodeInstall();
            if (xcode < 0) return false;   // could not read the profile (yet): "store", not remembered
            on = xcode;
            return on == 1;
        }
    }

    /// <summary>True on an iPhone / iPad the app was installed on from Xcode (development-signed).</summary>
    public static bool XcodeInstall
    {
        get
        {
            if (xcode < 0) xcode = ReadXcodeInstall();
            return xcode == 1;
        }
    }

    /// <summary>"editor" / "development" / "xcode" / "store" - for logs and the analytics debug panel.</summary>
    public static string Kind => Application.isEditor ? "editor" : Debug.isDebugBuild ? "development" : XcodeInstall ? "xcode" : "store";

    /// <summary>1 = development-signed (installed from Xcode), 0 = not, -1 = could not read (answer "no" for now, retry
    /// next time - only a main-thread read is trusted).</summary>
    static int ReadXcodeInstall()
    {
#if UNITY_IOS && !UNITY_EDITOR
        try
        {
            // Application.dataPath = .../Bloop.app/Data  ->  .../Bloop.app/embedded.mobileprovision
            string app = Path.GetDirectoryName(Application.dataPath);
            if (string.IsNullOrEmpty(app)) return -1;
            string profile = Path.Combine(app, "embedded.mobileprovision");
            if (!File.Exists(profile)) return 0;   // App Store / TestFlight: no profile in the app
            // the profile is a signed blob with its plist inside as plain text
            string text = Encoding.ASCII.GetString(File.ReadAllBytes(profile));
            return Regex.IsMatch(text, @"<key>\s*get-task-allow\s*</key>\s*<true\s*/>") ? 1 : 0;
        }
        catch
        {
            return -1;
        }
#else
        return 0;
#endif
    }
}
