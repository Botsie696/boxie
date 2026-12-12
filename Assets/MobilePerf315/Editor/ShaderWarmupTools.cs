using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

/// <summary>Tools > Shader Warmup: bring the collections recorded on a phone (ShaderWarmupRecorder:
/// the app's Documents/ShaderWarmup on iPhone, files/ShaderWarmup on Android) into Assets/Resources/ShaderWarmup.
/// 2026-12-08: each file is named after the graphics API it was recorded on - Level_NN_Metal, Level_NN_Vulkan,
/// Tutorial_Metal ... - so iPhone and Android collections live side by side (ShaderWarmup loads name + "_" + API).</summary>
public static class ShaderWarmupTools
{
    const string Target = "Assets/Resources/" + ShaderWarmup.ResourceFolder;

    [MenuItem("Tools/Shader Warmup/Import Recorded Collections...")]
    static void Import()
    {
        string from = EditorUtility.OpenFolderPanel("Folder with the phone's ShaderWarmup files (Level_NN / Tutorial .graphicsstate)", "", "");
        if (string.IsNullOrEmpty(from)) return;
        EditorUtility.DisplayDialog("Shader Warmup", ImportFrom(from), "OK");
    }

    /// <summary>Copies every Level_NN / Tutorial .graphicsstate under folder into the project, named by API. Returns a report.</summary>
    public static string ImportFrom(string folder)
    {
        var files = new List<string>();
        files.AddRange(Directory.GetFiles(folder, "Level_*.graphicsstate", SearchOption.AllDirectories));
        files.AddRange(Directory.GetFiles(folder, ShaderWarmup.TutorialName + "*.graphicsstate", SearchOption.AllDirectories));
        if (files.Count == 0) return "No Level_NN / Tutorial .graphicsstate files in " + folder;
        Directory.CreateDirectory(Target);
        var report = new System.Text.StringBuilder();
        int n = 0;
        foreach (string f in files)
        {
            var c = new GraphicsStateCollection();
            if (!c.LoadFromFile(f)) { report.AppendLine("unreadable: " + Path.GetFileName(f)); continue; }
            string api = c.graphicsDeviceType.ToString();
            string name = Path.GetFileNameWithoutExtension(f);
            if (name.EndsWith("_" + api)) name = name.Substring(0, name.Length - api.Length - 1);
            string to = Path.Combine(Target, name + "_" + api + ".graphicsstate");
            File.Copy(f, to, true);
            report.AppendLine(Path.GetFileName(to) + "  (" + c.runtimePlatform + ", " + c.variantCount + " variants, " + c.totalGraphicsStateCount + " states)");
            n++;
        }
        AssetDatabase.Refresh();
        return "Imported " + n + " collection(s):\n" + report;
    }

    [MenuItem("Tools/Shader Warmup/Show Collections In Project")]
    static void Show()
    {
        Directory.CreateDirectory(Target);
        AssetDatabase.Refresh();
        EditorUtility.RevealInFinder(Target);
    }
}
