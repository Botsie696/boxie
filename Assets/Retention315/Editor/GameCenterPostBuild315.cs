#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

/// <summary>
/// iOS export: switches on the Game Center capability (GameCenter315) so nobody has to tick it in Xcode - the
/// com.apple.developer.game-center entitlement (in the app's existing .entitlements file, or a new Unity-iPhone/Bloop.entitlements),
/// GameKit.framework on the app and on UnityFramework (where Unity's Social code lives). Runs after the other post-build steps.
/// </summary>
public static class GameCenterPostBuild315
{
    [PostProcessBuild(950)]
    public static void OnPostProcessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string projPath = PBXProject.GetPBXProjectPath(path);
        var proj = new PBXProject();
        proj.ReadFromFile(projPath);
        string app = proj.GetUnityMainTargetGuid();
        string framework = proj.GetUnityFrameworkTargetGuid();

        // keep an entitlements file another step already set (push / sign in with Apple ...), else make ours
        string ent = proj.GetBuildPropertyForAnyConfig(app, "CODE_SIGN_ENTITLEMENTS");
        if (string.IsNullOrEmpty(ent)) ent = "Unity-iPhone/Bloop.entitlements";

        proj.AddFrameworkToProject(framework, "GameKit.framework", false);
        proj.WriteToFile(projPath);

        var caps = new ProjectCapabilityManager(projPath, ent, null, app);
        caps.AddGameCenter();
        caps.WriteToFile();
        Debug.Log("[GameCenter] capability on (entitlements " + ent + "), GameKit linked to UnityFramework");
    }
}
#endif
