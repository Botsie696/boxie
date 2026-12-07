#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor-only probe (2026-12-07, "fresh install: the screen sticks ~0.5 s when the tutorial's first leg is touched", phone
/// release only). On a fresh install every shader variant + render setup is compiled by the iPhone the first time it is
/// drawn. This lists WHAT is drawn for the first time and WHEN: every frame it checks the renderers inside the game camera's
/// frustum (enabled, active) and the UI graphics on screen, and logs the first time each shader + material keywords +
/// mesh vertex layout shows up. FirstDrawProbe.Begin(seconds) -> Temp/LaunchProbe/firstdraw.txt.
/// Also keeps the (mesh, material) pairs it saw, for FirstRunWarmup's list (Pairs).
/// </summary>
public class FirstDrawProbe : MonoBehaviour
{
    public static readonly List<(Mesh mesh, Material mat, string key, float t)> Pairs = new List<(Mesh, Material, string, float)>();
    static readonly HashSet<string> seenKeys = new HashSet<string>();
    readonly HashSet<string> seenPairs = new HashSet<string>();
    readonly StringBuilder log = new StringBuilder();
    float t0, until;
    int saveArt;
    static readonly List<FirstSightSpec> specs = new List<FirstSightSpec>();
    static readonly string[] PassNames = { "ShadowCaster", "DepthOnly", "DepthNormals", "DepthNormalsOnly", "MotionVectors", "UniversalForward", "SRPDefaultUnlit", "Meta" };
    readonly Plane[] planes = new Plane[6];

    /// <summary>saveArtLevel > 0: at the end, write the mesh set-ups seen as Resources/ShaderWarmup/FirstSight_LNN.asset.</summary>
    public static void Begin(float seconds, int saveArtLevel = 0)
    {
        Pairs.Clear(); seenKeys.Clear(); specs.Clear();
        var go = new GameObject("FirstDrawProbe");
        DontDestroyOnLoad(go);
        var p = go.AddComponent<FirstDrawProbe>();
        p.t0 = Time.realtimeSinceStartup;
        p.until = seconds;
        p.saveArt = saveArtLevel;
    }

    internal static FirstSightSpec SpecOf(Material mat, Mesh mesh, Renderer r, float t)
    {
        var sp = new FirstSightSpec { shader = mat.shader, shaderName = mat.shader.name, keywords = mat.shaderKeywords, renderQueue = mat.renderQueue,
                                      castShadows = r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off, firstSeen = t, note = mat.name + " @ " + r.name };
        var fn = new List<string>(); var fv = new List<float>(); var inn = new List<string>(); var iv = new List<int>();
        Shader sh = mat.shader;
        for (int i = 0; i < sh.GetPropertyCount(); i++)
        {
            var ty = sh.GetPropertyType(i); string n = sh.GetPropertyName(i);
            if (ty == UnityEngine.Rendering.ShaderPropertyType.Float || ty == UnityEngine.Rendering.ShaderPropertyType.Range) { fn.Add(n); fv.Add(mat.GetFloat(n)); }
            else if (ty == UnityEngine.Rendering.ShaderPropertyType.Int) { inn.Add(n); iv.Add(mat.GetInteger(n)); }
        }
        sp.floatNames = fn.ToArray(); sp.floatValues = fv.ToArray(); sp.intNames = inn.ToArray(); sp.intValues = iv.ToArray();
        sp.passesOff = PassNames.Where(pn => !mat.GetShaderPassEnabled(pn)).ToArray();
        var q = new List<int>();
        foreach (var a in mesh.GetVertexAttributes()) { q.Add((int)a.attribute); q.Add((int)a.format); q.Add(a.dimension); q.Add(a.stream); }
        sp.layout = q.ToArray();
        return sp;
    }

    static string Layout(Mesh m)
    {
        if (m == null) return "-";
        var a = m.GetVertexAttributes();
        return string.Join("+", a.Select(x => x.attribute.ToString().Substring(0, 3) + x.dimension));
    }

    void Note(string what, Material mat, Mesh mesh, string where, Renderer r = null)
    {
        if (mat == null || mat.shader == null) return;
        float t = Time.realtimeSinceStartup - t0;
        string key = mat.shader.name + " [" + string.Join(" ", mat.shaderKeywords.OrderBy(k => k)) + "] " + Layout(mesh);
        string pair = key + "#" + mat.GetInstanceID() + "#" + (mesh != null ? mesh.GetInstanceID() : 0);
        if (seenPairs.Add(pair) && mesh != null) Pairs.Add((mesh, mat, key, t));
        if (!seenKeys.Add(key)) return;
        if (r is MeshRenderer && mesh != null) specs.Add(SpecOf(mat, mesh, r, t));
        log.Append(t.ToString("0.00")).Append("  ").Append(what).Append("  ").Append(key).Append("   <- ").Append(mat.name).Append(" @ ").Append(where).Append('\n');
    }

    public static string SavedPath = "";

    static void SaveList(int art)
    {
        string dir = "Assets/Resources/ShaderWarmup";
        if (!UnityEditor.AssetDatabase.IsValidFolder(dir)) UnityEditor.AssetDatabase.CreateFolder("Assets/Resources", "ShaderWarmup");
        string path = dir + "/FirstSight_L" + art.ToString("00") + ".asset";
        var list = ScriptableObject.CreateInstance<FirstSightList>();
        list.artLevel = art;
        list.recorded = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", group " + StartLevelAB.Group + ", " + specs.Count + " set-ups";
        list.specs.AddRange(specs);
        UnityEditor.AssetDatabase.DeleteAsset(path);
        UnityEditor.AssetDatabase.CreateAsset(list, path);
        UnityEditor.AssetDatabase.SaveAssets();
        SavedPath = path;
        Debug.Log("[FirstDrawProbe] saved " + path + " (" + specs.Count + " set-ups)");
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || (cam.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                Mesh mesh = null;
                if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); mesh = mf != null ? mf.sharedMesh : null; }
                else if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                string kind = r is ParticleSystemRenderer ? "particles" : r is SkinnedMeshRenderer ? "skinned" : r is MeshRenderer ? "mesh" : r.GetType().Name;
                foreach (Material m in r.sharedMaterials) Note(kind, m, mesh, r.name, r);
            }
        }
        foreach (Graphic g in FindObjectsByType<Graphic>(FindObjectsSortMode.None))
        {
            if (!g.enabled || !g.gameObject.activeInHierarchy || g.canvasRenderer == null || g.canvasRenderer.cull) continue;
            if (g.canvasRenderer.GetAlpha() <= 0f && g.color.a <= 0f) continue;
            Note("ui", g.materialForRendering, null, g.name);
        }
        if (Time.realtimeSinceStartup - t0 >= until)
        {
            Directory.CreateDirectory(LaunchHitchProbe.Dir);
            File.WriteAllText(Path.Combine(LaunchHitchProbe.Dir, "firstdraw.txt"), log.ToString());
            Debug.Log("[FirstDrawProbe] done: " + seenKeys.Count + " keys, " + Pairs.Count + " pairs, " + specs.Count + " mesh set-ups");
            if (saveArt > 0) SaveList(saveArt);
            Destroy(gameObject);
        }
    }
}
#endif
