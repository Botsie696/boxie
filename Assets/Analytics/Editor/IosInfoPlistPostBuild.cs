#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

// iOS Info.plist entries every Xcode export needs, so nobody has to remember them in Xcode:
//   ITSAppUsesNonExemptEncryption = NO   - the game only uses HTTPS (exempt): App Store Connect stops asking the
//                                          export-compliance question on every upload / TestFlight build
//   FirebaseAutomaticScreenReportingEnabled = NO - Unity is one view controller; screens are sent by TelemetrySession
//                                          (screen_view: menu / game / shop) instead of one useless "UnityViewController"
// Ads-related keys (GADApplicationIdentifier, NSUserTrackingUsageDescription, SKAdNetworkItems) come from the Google
// Mobile Ads plugin settings when ads go live - see the ads-release-check skill.
public static class IosInfoPlistPostBuild
{
    [PostProcessBuild(900)]
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string plistPath = Path.Combine(path, "Info.plist");
        if (!File.Exists(plistPath)) { Debug.LogWarning("[IosInfoPlist] no Info.plist at " + plistPath); return; }
        var plist = new PlistDocument();
        plist.ReadFromFile(plistPath);
        plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
        plist.root.SetBoolean("FirebaseAutomaticScreenReportingEnabled", false);
        // 2026-12-07 user: no tracking request at all (AdsConfig.AskForTracking). Apple rejects an app that carries the
        // tracking usage text but never shows the alert, so the key goes, whatever the Google settings say (this runs after
        // the Google Mobile Ads plist step).
        if (!AdsConfig.AskForTracking && plist.root.values.Remove("NSUserTrackingUsageDescription"))
            Debug.Log("[IosInfoPlist] NSUserTrackingUsageDescription removed (AdsConfig.AskForTracking = false)");
        plist.WriteToFile(plistPath);
        Debug.Log("[IosInfoPlist] ITSAppUsesNonExemptEncryption = NO, FirebaseAutomaticScreenReportingEnabled = NO");
    }

    // 2026-12-07 (Firebase SDK 14.2.0): Firebase reads GoogleService-Info.plist from the app bundle. Its own editor step
    // normally adds it, but on Windows it warns "Firebase iOS builds are not supported" (that is about CocoaPods; this
    // project gets the iOS SDK through Swift packages). Safety net, runs last: if the export has no GoogleService-Info.plist,
    // copy it in and add it to the app target's resources. Without it Firebase never starts on the phone.
    const string FirebasePlist = "Assets/ServiceKeys/Firebase/iOS/GoogleService-Info.plist";

    [PostProcessBuild(10000)]
    public static void EnsureFirebasePlist(BuildTarget target, string path)
    {
#if FIREBASE_SDK || FIREBASE_REMOTE_CONFIG
        if (target != BuildTarget.iOS) return;
        string projPath = PBXProject.GetPBXProjectPath(path);
        if (File.ReadAllText(projPath).Contains("GoogleService-Info.plist") && File.Exists(Path.Combine(path, "GoogleService-Info.plist")))
        {
            Debug.Log("[Firebase] GoogleService-Info.plist already in the Xcode project");
            return;
        }
        if (!File.Exists(FirebasePlist)) { Debug.LogError("[Firebase] " + FirebasePlist + " missing - Firebase will not start on iOS"); return; }
        File.Copy(FirebasePlist, Path.Combine(path, "GoogleService-Info.plist"), true);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        if (proj.FindFileGuidByProjectPath("GoogleService-Info.plist") == null)
        {
            string fileGuid = proj.AddFile("GoogleService-Info.plist", "GoogleService-Info.plist", PBXSourceTree.Source);
            proj.AddFileToBuild(proj.GetUnityMainTargetGuid(), fileGuid);
            proj.WriteToFile(projPath);
        }
        Debug.Log("[Firebase] GoogleService-Info.plist added to the Xcode project (Unity-iPhone resources)");
#endif
    }
}
#endif
