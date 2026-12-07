#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Android test APK, the twin of NeonIosBuild: every enabled build scene -> Builds/Android_3_21/Bloop_3_21.apk
/// (APK, not AAB; IL2CPP ARM64; debug keystore; ads / store switches exactly as in AdsConfig), one-line result in
/// Builds/Android_3_21_result.txt.
/// SwitchAndBuild(backToIos): switches the editor to Android, builds once the reload is done (the Google Mobile Ads
/// manifest step is #if UNITY_ANDROID editor code, so the build must not run before the reload), then switches back
/// to iOS (the project's normal target) when the build succeeded. VulkanOnly builds Vulkan only (GLES3 variants of the
/// leg shader take ~260 s each with HLSLcc - DXC does not cover GLES) and puts the Graphics API list back afterwards.</summary>
public static class NeonAndroidBuild
{
    public static string OutDir = "Builds/Android_3_21";
    public static string ApkName = "Bloop_3_21.apk";
    public static string ResultFile = "Builds/Android_3_21_result.txt";
    public static bool VulkanOnly = true;
    const string PendingKey = "NeonAndroidBuild.Pending";   // 1 = build, 2 = build + back to iOS

    [MenuItem("Tools/Neon Levels/Build Android Test APK (back to iOS after)")]
    public static void Menu() => SwitchAndBuild(true);

    public static void SwitchAndBuild(bool backToIos)
    {
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorUserBuildSettings.buildAppBundle = false;
        if (System.IO.File.Exists(ResultFile)) System.IO.File.Delete(ResultFile);
        SessionState.SetInt(PendingKey, backToIos ? 2 : 1);
        if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) { Hook(); return; }
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
    }

    [InitializeOnLoadMethod]
    static void AfterReload()
    {
        if (SessionState.GetInt(PendingKey, 0) != 0 && EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) Hook();
    }

    static void Hook() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }

    /// <summary>Create this file to cancel a pending build: the editor switches back to iOS instead (if asked to).</summary>
    public static string CancelFile = "Builds/Android_build.cancel";

    static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= Tick;
        int p = SessionState.GetInt(PendingKey, 0);
        SessionState.EraseInt(PendingKey);
        if (p == 0) return;
        if (System.IO.File.Exists(CancelFile))
        {
            System.IO.File.Delete(CancelFile);
            System.IO.File.WriteAllText(ResultFile, "CANCELLED (no build)");
            Debug.Log("[NeonAndroidBuild] cancelled - no build");
            if (p == 2)
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
                System.IO.File.AppendAllText(ResultFile, "\nSWITCHED back to " + EditorUserBuildSettings.activeBuildTarget);
            }
            return;
        }
        Run(p == 2);
    }

    /// <summary>Compiles the leg shader's ForwardLit fragment for Vulkan. Null if it compiles quickly (DXC), else why.</summary>
    public static string VulkanLegShaderCheck()
    {
        const string path = "Assets/PixelCheckpoint/Shaders/FlatFaceBlockPixel.shader";
        var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
        if (sh == null) return null;
        var sub = ShaderUtil.GetShaderData(sh).GetSerializedSubshader(0);
        for (int i = 0; i < sub.PassCount; i++)
        {
            var pass = sub.GetPass(i);
            if (pass.Name != "ForwardLit") continue;
            var t0 = System.DateTime.Now;
            var info = pass.CompileVariant(ShaderType.Fragment, new string[0], ShaderCompilerPlatform.Vulkan, BuildTarget.Android, true);
            double s = (System.DateTime.Now - t0).TotalSeconds;
            if (!info.Success)
            {
                string err = "leg shader ForwardLit does not compile for Vulkan (" + s.ToString("F0") + " s):";
                if (info.Messages != null) foreach (var m in info.Messages) err += "\n  " + m.message;
                return err;
            }
            if (s > 90) return "leg shader ForwardLit took " + s.ToString("F0") + " s on Vulkan (not DXC?) - variants could time out in the build; keep '#pragma use_dxc metal vulkan'";
            Debug.Log("[NeonAndroidBuild] leg shader Vulkan fragment OK in " + s.ToString("F1") + " s");
        }
        return null;
    }

    public static void Run(bool backToIos)
    {
        if (System.IO.File.Exists(ResultFile)) System.IO.File.Delete(ResultFile);
        string msg;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            msg = "ABORTED active target is " + EditorUserBuildSettings.activeBuildTarget + " - switch to Android first";
            System.IO.File.WriteAllText(ResultFile, msg);
            Debug.LogError("[NeonAndroidBuild] " + msg);
            return;
        }
        string leg = VulkanLegShaderCheck();
        if (leg != null)
        {
            System.IO.File.WriteAllText(ResultFile, "ABORTED " + leg);
            Debug.LogError("[NeonAndroidBuild] ABORTED " + leg);
            return;
        }
        System.IO.Directory.CreateDirectory(OutDir);
        var scenes = new System.Collections.Generic.List<string>();
        foreach (var sc in EditorBuildSettings.scenes) if (sc.enabled) scenes.Add(sc.path);
        EditorUserBuildSettings.buildAppBundle = false;
        var opts = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(), locationPathName = OutDir + "/" + ApkName,
            target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None,
        };
        bool autoApis = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
        GraphicsDeviceType[] apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        bool ok = false;
        try
        {
            if (VulkanOnly)
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            }
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            ok = rep.summary.result == BuildResult.Succeeded;
            msg = rep.summary.result + " errors=" + rep.summary.totalErrors + " warnings=" + rep.summary.totalWarnings +
                  " size=" + (rep.summary.totalSize / (1024 * 1024)) + "MB time=" + rep.summary.totalTime +
                  " gfx=" + string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android)) +
                  " scenes=" + string.Join(",", scenes);
            foreach (var st in rep.steps)
                foreach (var m in st.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception) msg += "\nERR " + m.content;
        }
        catch (System.Exception e) { msg = "EXCEPTION " + e; }
        finally
        {
            if (VulkanOnly)
            {
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, apis);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, autoApis);
            }
        }
        System.IO.File.WriteAllText(ResultFile, msg);
        Debug.Log("[NeonAndroidBuild] " + msg);
        if (ok && backToIos)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
            System.IO.File.AppendAllText(ResultFile, "\nSWITCHED back to " + EditorUserBuildSettings.activeBuildTarget);
        }
    }
}
#endif
