using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 3.16 perf: which shaders the game scene uses are NOT SRP Batcher compatible (each such draw costs its own SetPass - the
/// expensive kind on Android / Vulkan), and why. Tools > Mobile Perf > SRP Batcher Audit (3.16) writes
/// Temp/SrpBatcherAudit316.txt. Uses Unity's own internal check (the one the shader inspector shows).
/// </summary>
public static class SrpBatcherAudit316
{
    [MenuItem("Tools/Mobile Perf/SRP Batcher Audit (3.16)")]
    public static void RunMenu() => Debug.Log("[SrpAudit] " + Run());

    /// <summary>One shader by name: "ok" or why not.</summary>
    public static string Check(string shaderName)
    {
        Shader sh = Shader.Find(shaderName);
        if (sh == null) return shaderName + ": not found";
        MethodInfo code = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        MethodInfo why = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityIssueReason", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        int c = (int)code.Invoke(null, new object[] { sh, 0 });
        return shaderName + ": " + (c == 0 ? "ok" : "NOT - " + (why != null ? (string)why.Invoke(null, new object[] { sh, 0, c }) : "code " + c));
    }

    public static string Run(string scenePath = "Assets/MainScene prop camera 3.16.unity")
    {
        MethodInfo code = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        MethodInfo why = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityIssueReason", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (code == null) return "ShaderUtil.GetSRPBatcherCompatibilityCode not found in this Unity version";

        var useCount = new Dictionary<Shader, int>();
        var example = new Dictionary<Shader, string>();
        foreach (string dep in AssetDatabase.GetDependencies(scenePath, true))
        {
            if (!dep.EndsWith(".mat")) continue;
            var m = AssetDatabase.LoadAssetAtPath<Material>(dep);
            if (m == null || m.shader == null) continue;
            useCount.TryGetValue(m.shader, out int n);
            useCount[m.shader] = n + 1;
            if (!example.ContainsKey(m.shader)) example[m.shader] = dep;
        }

        var bad = new StringBuilder();
        var good = new StringBuilder();
        int nBad = 0;
        foreach (var kv in useCount.OrderByDescending(k => k.Value))
        {
            Shader sh = kv.Key;
            int subs = 1;
            try { subs = Mathf.Max(1, (int)typeof(ShaderUtil).GetMethod("GetShaderActiveSubshaderIndex", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(null, new object[] { sh }) + 1); }
            catch { subs = 1; }
            int active = subs - 1;
            int c;
            try { c = (int)code.Invoke(null, new object[] { sh, active }); }
            catch (System.Exception e) { bad.AppendLine(sh.name + "  (check failed: " + e.GetBaseException().Message + ")"); continue; }
            if (c == 0) { good.AppendLine("  ok  " + sh.name + "  (" + kv.Value + " materials)"); continue; }
            nBad++;
            string reason = "code " + c;
            try { if (why != null) reason = (string)why.Invoke(null, new object[] { sh, active, c }); } catch { }
            bad.AppendLine("NOT  " + sh.name + "  (" + kv.Value + " materials, e.g. " + example[sh] + ")\n       " + reason);
        }
        string report = "SRP Batcher audit of " + scenePath + " - " + useCount.Count + " shaders, " + nBad + " not compatible\n\n" + bad + "\n" + good;
        File.WriteAllText("Temp/SrpBatcherAudit316.txt", report);
        return useCount.Count + " shaders, " + nBad + " not SRP Batcher compatible -> Temp/SrpBatcherAudit316.txt";
    }
}
