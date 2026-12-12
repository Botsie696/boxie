using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Build-time half of LegDesignKeywords316 (3.16, 2026-12-08). The leg shader's ForwardLit fragment is built
/// - Android (Vulkan / GLES): only LEGSPLIT_ON variants holding one design in slot A (or none) and, in slot B, only the
///   partner of a pair listed in LegSplitPairs316 (A before B in LegDesignKeywords316.Options). The full all-designs
///   program fails to link on Adreno and is never used there.
/// - every other platform: only the plain program, exactly as before (no LEGSPLIT_ON / LDA_ / LDB_ variants).
/// Off switch: Tools > Mobile Perf > Leg Split (Android) - then Android gets the plain program again (and
/// LegDesignKeywords316 must not run: it is compiled in for Android, so only for a test build).
/// </summary>
public class LegSplitStripper316 : IPreprocessShaders
{
    const string ShaderName = "PixelCheckpoint/FlatFaceBlockPixel";
    const string PrefKey = "Perf.LegSplit316.Off";
    const string MenuPath = "Tools/Mobile Perf/Leg Split (Android)";

    public int callbackOrder => 10;

    public static bool SplitOnAndroid => !EditorPrefs.GetBool(PrefKey, false);

    [MenuItem(MenuPath)]
    static void Toggle() => EditorPrefs.SetBool(PrefKey, SplitOnAndroid);
    [MenuItem(MenuPath, true)]
    static bool ToggleCheck() { UnityEditor.Menu.SetChecked(MenuPath, SplitOnAndroid); return true; }

    public static int Kept, Stripped;

    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
    {
        if (shader == null || shader.name != ShaderName) return;
        string[] opts = LegDesignKeywords316.Options;
        var splitKw = new ShaderKeyword(shader, LegDesignKeywords316.SplitKeyword);
        var aKw = new ShaderKeyword[opts.Length];
        var bKw = new ShaderKeyword[opts.Length];
        for (int i = 1; i < opts.Length; i++)
        {
            aKw[i] = new ShaderKeyword(shader, "LDA_" + opts[i]);
            bKw[i] = new ShaderKeyword(shader, "LDB_" + opts[i]);
        }
        // Unity 6 hands the whole pass over once (snippet type Vertex, fragment keywords included): pass name only.
        bool splitPass = snippet.passName == "ForwardLit";

        for (int v = data.Count - 1; v >= 0; v--)
        {
            ShaderCompilerData d = data[v];
            bool android = d.shaderCompilerPlatform == ShaderCompilerPlatform.Vulkan
                        || d.shaderCompilerPlatform == ShaderCompilerPlatform.GLES3x;
            bool split = d.shaderKeywordSet.IsEnabled(splitKw);
            int a = 0, b = 0;
            for (int i = 1; i < opts.Length; i++)
            {
                if (d.shaderKeywordSet.IsEnabled(aKw[i])) a = i;
                if (d.shaderKeywordSet.IsEnabled(bKw[i])) b = i;
            }

            bool keep;
            if (!android || !SplitOnAndroid || !splitPass) keep = !split && a == 0 && b == 0;
            else if (!split) keep = false;
            else if (b == 0) keep = true;                                    // base only, or one design
            else keep = a != 0 && a < b && LegSplitPairs316.Has(opts[a], opts[b]);

            if (keep) Kept++;
            else { data.RemoveAt(v); Stripped++; }
        }
    }
}
