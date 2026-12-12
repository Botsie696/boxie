using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Go-live 2026-12-07 (user: "ensure we are sending things to Xcode that are only required by the scenes in the game
/// ... dont delete them"). Leaves unused things out of PLAYER BUILDS only: nothing is deleted, no scene or asset file
/// changes, editor play mode is untouched.
///  - The 3.15 game scene's "TsukiyoLevel" object (TsukiyoController). Tsukiyo is benched: it is not in
///    CheckpointSet_3_15, so the controller never wakes up there. Drops the Assets/TsukiyoCheckpoint art (~6 MB).
///    Guard: if CP17_Tsukiyo is ever put back in the 3.15 set, nothing is stripped.
///  - 2026-12-11 (user: "remove the last level, the car one, from 3.16 ... dont include in next build"): the game scene's
///    SmokeShowController object while Smoke Show (CP27_SmokeShow) is not in CheckpointSet_3_15 - drops the car atlas +
///    backdrop (Assets/SmokeShowCheckpoint). Same guard as Tsukiyo: put it back in the set and nothing is stripped.
///  - Post Processing v2 components (PostProcessLayer / PostProcessVolume) in the 3.15 scene: URP never runs them and no
///    game code uses them. Drops the package's shaders + textures (~2.7 MB).
/// GameAssetPreloadBuilder skips the same folders (Excluded) so the Resources preload list doesn't pull them back in.
/// Undo: Enabled = false.
/// </summary>
public class BuildSlim315 : IProcessSceneWithReport
{
    public const bool Enabled = true;

    const string Set315 = "Assets/ChicagoCheckpoint/CheckpointSet_3_15.asset";
    const string TsukiyoProfile = "Assets/NeonCheckpoints/Profiles/CP17_Tsukiyo.asset";
    const string TsukiyoFolder = "Assets/TsukiyoCheckpoint/";
    const string SmokeProfile = "Assets/NeonCheckpoints/Profiles/CP27_SmokeShow.asset";
    const string SmokeFolder = "Assets/SmokeShowCheckpoint/";
    const string PostV2Folder = "Packages/com.unity.postprocessing/";
    const string PostV2Namespace = "UnityEngine.Rendering.PostProcessing";

    public int callbackOrder => 0;

    /// <summary>True for an asset path the build leaves out (used by GameAssetPreloadBuilder).</summary>
    public static bool Excluded(string path)
    {
        if (!Enabled || string.IsNullOrEmpty(path)) return false;
        string p = path.Replace('\\', '/');
        if (p.StartsWith(PostV2Folder)) return true;
        if (p.StartsWith(TsukiyoFolder)) return TsukiyoBenched315();
        if (p.StartsWith(SmokeFolder)) return Benched315(SmokeProfile);
        return false;
    }

    /// <summary>A level profile that exists but is not in CheckpointSet_3_15. Unknown = not benched (strip nothing).</summary>
    public static bool Benched315(string profile)
    {
        if (AssetDatabase.LoadMainAssetAtPath(Set315) == null || AssetDatabase.LoadMainAssetAtPath(profile) == null) return false;
        foreach (string d in AssetDatabase.GetDependencies(Set315, true))
            if (d == profile) return false;
        return true;
    }

    /// <summary>Tsukiyo is not a 3.15 level (its profile is not in CheckpointSet_3_15). Unknown = not benched (strip nothing).</summary>
    public static bool TsukiyoBenched315()
    {
        if (AssetDatabase.LoadMainAssetAtPath(Set315) == null || AssetDatabase.LoadMainAssetAtPath(TsukiyoProfile) == null) return false;
        foreach (string d in AssetDatabase.GetDependencies(Set315, true))
            if (d == TsukiyoProfile) return false;
        return true;
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (!Enabled || report == null || !BuildPipeline.isBuildingPlayer) return;   // player builds only, never play mode
        if (!GameLaunchRequest.Is315Family(scene.name)) return;              // the 3.15 game scene

        bool tsukiyo = TsukiyoBenched315();
        bool smoke = Benched315(SmokeProfile);
        int tsukiyoGone = 0, postGone = 0, smokeGone = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                if (tsukiyo && mb is TsukiyoController)
                {
                    Object.DestroyImmediate(mb.gameObject);
                    tsukiyoGone++;
                }
                else if (smoke && mb is SmokeShowController)
                {
                    Object.DestroyImmediate(mb.gameObject);
                    smokeGone++;
                }
                else if (mb.GetType().Namespace == PostV2Namespace)
                {
                    Object.DestroyImmediate(mb);
                    postGone++;
                }
            }
        }
        Debug.Log("[BuildSlim315] " + scene.name + ": left out " + tsukiyoGone + " TsukiyoController object(s)" +
                  (tsukiyo ? "" : " (Tsukiyo is in the 3.15 set - kept)") + ", " + smokeGone + " SmokeShowController object(s)" +
                  (smoke ? "" : " (Smoke Show is in the 3.15 set - kept)") + ", " + postGone + " Post Processing v2 component(s)");
    }
}
