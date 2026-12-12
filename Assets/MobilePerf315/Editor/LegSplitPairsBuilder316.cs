using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Writes LegSplitPairs316.cs: the leg-design pairs a door wipe can show in the 3.16 game scene (every start-level group's
/// level order: A, B, C), so the Android leg shader builds just those two-design variants (LegSplitStripper316) and
/// LegDesignKeywords316 knows them. Run after changing the level line-up or a level's design:
/// Tools > Mobile Perf > Rebuild Leg Split Pairs (NeonAndroidBuild runs it before every Android build).
/// </summary>
public static class LegSplitPairsBuilder316
{
    const string OutPath = "Assets/MobilePerf315/LegSplitPairs316.cs";

    [MenuItem("Tools/Mobile Perf/Rebuild Leg Split Pairs (3.16)")]
    static void Menu()
    {
        string report;
        bool changed = Build(out report);
        Debug.Log("[LegSplit] " + (changed ? "pairs file rewritten" : "pairs unchanged") + "\n" + report);
    }

    /// <summary>Recomputes the pairs; returns true when the file changed (a recompile follows).</summary>
    public static bool Build(out string report)
    {
        var sb = new StringBuilder();
        string scenePath = null;
        foreach (string guid in AssetDatabase.FindAssets("t:Scene \"" + GameLaunchRequest.PerfScene + "\""))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(p) == GameLaunchRequest.PerfScene) { scenePath = p; break; }
        }
        if (scenePath == null) { report = "scene " + GameLaunchRequest.PerfScene + " not found"; return false; }

        Scene scene = SceneManager.GetSceneByPath(scenePath);
        bool opened = false;
        if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive); opened = true; }
        var pairs = new SortedSet<string>();
        try
        {
            var designs = new List<KeyValuePair<AtmosphereLook, string>>();
            void Classic(string type, string field, string opt)
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (mb == null || mb.GetType().Name != type) continue;
                        var so = new SerializedObject(mb);
                        SerializedProperty sp = so.FindProperty(field);
                        if (sp == null) { sb.AppendLine("WARNING " + type + "." + field + " missing"); continue; }
                        if (sp.isArray)
                        {
                            for (int i = 0; i < sp.arraySize; i++)
                            {
                                var l = sp.GetArrayElementAtIndex(i).objectReferenceValue as AtmosphereLook;
                                int L = i + 1;
                                if (l != null) designs.Add(new KeyValuePair<AtmosphereLook, string>(l, L >= 8 && L <= 20 ? "NL" + L : "NLC"));
                            }
                        }
                        else if (sp.objectReferenceValue is AtmosphereLook l) designs.Add(new KeyValuePair<AtmosphereLook, string>(l, opt));
                    }
            }
            Classic("StorybookCheckpointController", "storyLook", "SB");
            Classic("FlowerCheckpointController", "flowerLook", "FL");
            Classic("PencilCheckpointController", "pencilLook", "PC");
            Classic("SpaceCheckpointController", "spaceLook", "SP");
            Classic("SpiceRouteCheckpointController", "spiceLook", "SR");
            Classic("NeonLevelsController", "looks", null);

            // The same matching the controllers use: the asset itself or the same source scene.
            string DesignOf(AtmosphereLook l)
            {
                if (l == null) return "";
                foreach (var kv in designs)
                    if (kv.Key == l || (!string.IsNullOrEmpty(kv.Key.sourceScene) && kv.Key.sourceScene == l.sourceScene)) return kv.Value;
                return "";
            }

            CheckpointSet set = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var d = root.GetComponentInChildren<LookTransitionDirector>(true);
                if (d != null && d.checkpoints != null) { set = d.checkpoints; break; }
            }
            if (set == null) { report = "no LookTransitionDirector / CheckpointSet in " + scenePath; return false; }

            foreach (char g in new[] { 'A', 'B', 'C' })
            {
                CheckpointSet c = StartLevelAB.ReorderedCopy(set, set.scheduleProfile, g);
                var line = new StringBuilder(g + ": ");
                string prev = null;
                foreach (CheckpointProfile p in c.checkpoints)
                {
                    if (p == null || p.look == null) continue;
                    string d = DesignOf(p.look);
                    line.Append(p.index).Append(' ').Append(p.displayName).Append('=').Append(d.Length > 0 ? d : "-").Append(", ");
                    if (prev != null && prev.Length > 0 && d.Length > 0 && prev != d)
                    {
                        int ia = System.Array.IndexOf(LegDesignKeywords316.Options, prev), ib = System.Array.IndexOf(LegDesignKeywords316.Options, d);
                        pairs.Add(ia < ib ? prev + "+" + d : d + "+" + prev);
                    }
                    prev = d;
                }
                foreach (CheckpointProfile p in c.checkpoints) if (p != null) Object.DestroyImmediate(p);
                Object.DestroyImmediate(c);
                sb.AppendLine(line.ToString());
            }
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }

        sb.AppendLine("pairs (" + pairs.Count + "): " + string.Join(" ", pairs));
        var code = new StringBuilder();
        code.AppendLine("// GENERATED by LegSplitPairsBuilder316 (Tools > Mobile Perf > Rebuild Leg Split Pairs) - do not edit by hand.");
        code.AppendLine("// The two-design leg variants Android builds: every door of the 3.16 scene's level orders (start groups A, B, C).");
        code.AppendLine("public static class LegSplitPairs316");
        code.AppendLine("{");
        code.Append("    public static readonly string[] Pairs = {");
        foreach (string p in pairs) code.Append(" \"").Append(p).Append("\",");
        code.AppendLine(" };");
        code.AppendLine();
        code.AppendLine("    /// <summary>a, b: LegDesignKeywords316.Options names, a before b in that list.</summary>");
        code.AppendLine("    public static bool Has(string a, string b)");
        code.AppendLine("    {");
        code.AppendLine("        for (int i = 0; i < Pairs.Length; i++)");
        code.AppendLine("        {");
        code.AppendLine("            string p = Pairs[i];");
        code.AppendLine("            if (p.Length == a.Length + 1 + b.Length && p.StartsWith(a, System.StringComparison.Ordinal) && p[a.Length] == '+' && p.EndsWith(b, System.StringComparison.Ordinal)) return true;");
        code.AppendLine("        }");
        code.AppendLine("        return false;");
        code.AppendLine("    }");
        code.AppendLine("}");
        string text = code.ToString().Replace("\r\n", "\n");
        string old = File.Exists(OutPath) ? File.ReadAllText(OutPath).Replace("\r\n", "\n") : "";
        report = sb.ToString();
        if (old == text) return false;
        File.WriteAllText(OutPath, text);
        AssetDatabase.ImportAsset(OutPath);
        return true;
    }
}
