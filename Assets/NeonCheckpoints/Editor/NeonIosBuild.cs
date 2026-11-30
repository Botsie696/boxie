#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Exports the iOS Xcode project (every enabled build scene; MainUi first) to Builds/iOS_Xcode_3_14 and writes a
/// one-line result to Builds/iOS_Xcode_3_14_result.txt. Names / signing come from Player Settings (Boxicle,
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

    static void Run()
    {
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
