#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Exports the iOS Xcode project (every enabled build scene; MainUi first) to Builds/iOS_Xcode_3_14 and writes a
/// one-line result to Builds/iOS_Xcode_3_14_result.txt. Names / signing come from Player Settings (Bloop.io,
/// com.botsie.boxicle, automatic signing, team picked on the Mac).</summary>
public static class NeonIosBuild
{
    public static string OutDir = "Builds/iOS_Xcode_3_14";
    public static string ResultFile = "Builds/iOS_Xcode_3_14_result.txt";

    [MenuItem("Tools/Neon Levels/Build iOS Xcode 3.14")]
    public static void Schedule()
    {
        if (System.IO.File.Exists(ResultFile)) System.IO.File.Delete(ResultFile);
        EditorApplication.delayCall += Run;
    }

    /// <summary>Builds right away (for tools whose call does not return to the editor loop, where Schedule's delayCall
    /// may never fire). Drops a pending Schedule so it cannot build a second time.</summary>
    public static void RunNow()
    {
        EditorApplication.delayCall -= Run;
        if (System.IO.File.Exists(ResultFile)) System.IO.File.Delete(ResultFile);
        Run();
    }

    /// <summary>Compiles the leg shader's ForwardLit fragment for Metal (~5 s). Returns null if it compiles, else the reason.
    /// Guards against a repeat of 3_15 / 3_16: Metal timed out on this shader, the build cache then reported 0 errors and
    /// the device drew no legs.</summary>
    public static string MetalLegShaderCheck()
    {
        const string path = "Assets/PixelCheckpoint/Shaders/FlatFaceBlockPixel.shader";
        var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
        if (sh == null) return null;
        var sub = ShaderUtil.GetShaderData(sh).GetSerializedSubshader(0);
        for (int i = 0; i < sub.PassCount; i++)
        {
            var p = sub.GetPass(i);
            if (p.Name != "ForwardLit") continue;
            var t0 = System.DateTime.Now;
            var info = p.CompileVariant(UnityEditor.Rendering.ShaderType.Fragment, new string[0],
                UnityEditor.Rendering.ShaderCompilerPlatform.Metal, BuildTarget.iOS, true);
            if (info.Success) return null;
            string err = "leg shader " + path + " ForwardLit does not compile for Metal (" +
                         (System.DateTime.Now - t0).TotalSeconds.ToString("F0") + " s) - legs would be missing on iOS:";
            if (info.Messages != null) foreach (var m in info.Messages) err += "\n  " + m.message;
            return err;
        }
        return null;
    }

    static void Run()
    {
        string metal = MetalLegShaderCheck();
        if (metal != null)
        {
            System.IO.File.WriteAllText(ResultFile, "ABORTED " + metal);
            Debug.LogError("[NeonIosBuild] ABORTED " + metal);
            return;
        }
        var scenes = new System.Collections.Generic.List<string>();
        foreach (var sc in EditorBuildSettings.scenes) if (sc.enabled) scenes.Add(sc.path);
        var opts = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(), locationPathName = OutDir,
            target = BuildTarget.iOS, targetGroup = BuildTargetGroup.iOS, options = BuildOptions.None,
        };
        string msg;
        try
        {
            BuildReport rep = BuildPipeline.BuildPlayer(opts);
            msg = rep.summary.result + " errors=" + rep.summary.totalErrors + " warnings=" + rep.summary.totalWarnings + " time=" + rep.summary.totalTime;
            foreach (var st in rep.steps)
                foreach (var m in st.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception) msg += "\nERR " + m.content;
        }
        catch (System.Exception e) { msg = "EXCEPTION " + e; }
        System.IO.File.WriteAllText(ResultFile, msg);
        Debug.Log("[NeonIosBuild] " + msg);
    }
}
#endif
