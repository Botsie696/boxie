using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Tools > Shader Warmup: bring the per-level collections recorded on an iPhone (ShaderWarmupRecorder, Development
/// Build) into Assets/Resources/ShaderWarmup, where ShaderWarmup loads them by name (Level_NN).</summary>
public static class ShaderWarmupTools
{
    const string Target = "Assets/Resources/" + ShaderWarmup.ResourceFolder;

    [MenuItem("Tools/Shader Warmup/Import Recorded Collections...")]
    static void Import()
    {
        string from = EditorUtility.OpenFolderPanel("Folder with Level_NN.graphicsstate files (the app's Documents/ShaderWarmup)", "", "");
        if (string.IsNullOrEmpty(from)) return;
        string[] files = Directory.GetFiles(from, "Level_*.graphicsstate", SearchOption.AllDirectories);
        if (files.Length == 0) { EditorUtility.DisplayDialog("Shader Warmup", "No Level_NN.graphicsstate files in that folder.", "OK"); return; }
        Directory.CreateDirectory(Target);
        foreach (string f in files) File.Copy(f, Path.Combine(Target, Path.GetFileName(f)), true);
        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Shader Warmup", "Imported " + files.Length + " collection(s):\n" +
            string.Join("\n", files.Select(Path.GetFileName)), "OK");
    }

    [MenuItem("Tools/Shader Warmup/Show Collections In Project")]
    static void Show()
    {
        Directory.CreateDirectory(Target);
        AssetDatabase.Refresh();
        EditorUtility.RevealInFinder(Target);
    }
}
