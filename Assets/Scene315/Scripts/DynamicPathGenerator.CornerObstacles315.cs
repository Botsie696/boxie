using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 3.15 CORNER OBSTACLES (scene "MainScene prop camera 3.15" only - every other scene keeps exactly its corner props).
///
/// Every level from 3 on stands its OWN obstacle-leg design (ObstacleThemes312: the ruin column, the coral tower, the
/// turret, ... Lantern Peaks' lamp tower, Atlantis' sea mines, Ocean Drive's lifeguard tower) in the corner gaps of its
/// sideways turns (left or right; never a climb or a drop - DynamicPathGeneratorCornerProps.cs places them):
///   - a level that already has corner props (the flower trees of levels 1-10, Cyber City's TV trees, Ocean Drive's palms)
///     keeps them, and its obstacle takes turns with them (cornerObstacleMixLegs315 legs each);
///   - a level without any (Lantern Peaks, The Mooooo, Apocalypse, Neo Edo, Atlantis, Verdant Spires, New Friend) gets its
///     obstacle at its corners;
///   - levels 1-2 stand the plain totem on their obstacle legs (no design of their own): they keep their trees.
/// The levels follow the running order (CheckpointSet.DesignSlot: a level moved keeps its own obstacle), as the obstacle
/// legs do (ThemeAt312).
///
/// Built at run time, so the line-up and every theme mesh stay in step with the obstacle legs: one hidden template per
/// theme (the theme mesh + a material on Boxie/ObstacleThemeCorner315 tinted with the level's stage-0 obstacle colour),
/// sized by the usual corner fit (foot on the one-cube tile), faded with the legs by CornerPropFader like any corner prop.
/// </summary>
public partial class DynamicPathGenerator
{
    [Header("3.15 Corner obstacles (scene 3.15 only)")]
    [Tooltip("Each level's own obstacle-leg design stands in the corners of its left / right turns (levels 3+). Only acts in scene 3.15.")]
    public bool cornerObstacles315 = true;
    [Tooltip("Where the level already has corner props (trees, TV trees, palms): legs each prop holds before the next - its own props and its obstacle take turns.")]
    [Range(1, 10)] public int cornerObstacleMixLegs315 = 2;

    int cornerObs315Scene = -1;
    bool CornerObs315On
    {
        get
        {
            if (cornerObs315Scene < 0) cornerObs315Scene = gameObject.scene.name == GameLaunchRequest.BranchTestScene ? 1 : 0;
            return cornerObstacles315 && cornerObs315Scene == 1 && obstacleDesigns312;
        }
    }

    readonly Dictionary<string, CornerPropSet> cornerObsSets = new Dictionary<string, CornerPropSet>();
    readonly Dictionary<string, GameObject> cornerObsTemplates = new Dictionary<string, GameObject>();
    readonly HashSet<GameObject> cornerObsPrefabs = new HashSet<GameObject>();
    Transform cornerObsRoot;
    Shader cornerObsShader;
    static readonly Color CornerObsDefaultTint = new Color(0.9f, 0.28f, 0.3f, 1f);

    /// <summary>Hook in CornerPropSetFor: the set the corner of checkpoint `zone` uses, with the level's obstacle mixed in.</summary>
    CornerPropSet CornerObstacleSet315(int zone, CornerPropSet baseSet)
    {
        if (!CornerObs315On) return baseSet;
        ObstacleTheme312 theme = ThemeAt312(Mathf.Max(0, zone - 1));
        if (theme == ObstacleTheme312.Totem) return baseSet;   // levels 1-2: no design of their own
        int slot = CheckpointSet.DesignSlot(zone);
        string key = (baseSet != null ? baseSet.GetInstanceID() : 0) + "/" + (int)theme + "/" + slot;
        if (cornerObsSets.TryGetValue(key, out CornerPropSet made) && made != null) return made;

        GameObject obs = CornerObstacleTemplate(theme, slot);
        if (obs == null) return baseSet;
        var set = ScriptableObject.CreateInstance<CornerPropSet>();
        set.name = "CornerObstacles315_" + theme + "_L" + slot;
        set.hideFlags = HideFlags.DontSave;
        var list = new List<GameObject>();
        if (baseSet != null && baseSet.props != null && baseSet.props.Length > 0)
        {
            // its own props and the obstacle take turns
            foreach (GameObject p in baseSet.props) { if (p == null) continue; list.Add(p); list.Add(obs); }
            set.legsPerProp = Mathf.Max(1, cornerObstacleMixLegs315);
            set.specialProps = baseSet.specialProps;
            set.specialEveryMin = baseSet.specialEveryMin; set.specialEveryMax = baseSet.specialEveryMax;
            set.specialHeight = baseSet.specialHeight; set.specialMaxWidth = baseSet.specialMaxWidth;
        }
        if (list.Count == 0) { list.Add(obs); set.legsPerProp = 1; }
        set.props = list.ToArray();
        cornerObsSets[key] = set;
        return set;
    }

    /// <summary>One hidden, inactive template per theme and level tint: the theme mesh standing upright (+y out of the
    /// tile), the corner material, a CornerPropFader. The prop pool instantiates it like a prefab.</summary>
    GameObject CornerObstacleTemplate(ObstacleTheme312 theme, int slot)
    {
        Color tint = CornerObstacleTint315(slot);
        string key = (int)theme + "/" + ColorUtility.ToHtmlStringRGB(tint);
        if (cornerObsTemplates.TryGetValue(key, out GameObject t) && t != null) return t;

        Mesh mesh = ObstacleThemes312.Body(theme);
        if (mesh == null) return null;
        if (cornerObsShader == null) cornerObsShader = Resources.Load<Shader>("ObstacleThemeCorner315");
        if (cornerObsShader == null) cornerObsShader = Shader.Find("Boxie/ObstacleThemeCorner315");
        if (cornerObsShader == null) { Debug.LogWarning("[CornerObstacles315] shader Boxie/ObstacleThemeCorner315 not found - no corner obstacles."); return null; }

        if (cornerObsRoot == null)
        {
            // at the world origin, unscaled, inactive: the corner fit measures a template in its own space
            var root = new GameObject("CornerObstacleTemplates315");
            root.SetActive(false);
            cornerObsRoot = root.transform;
        }
        var mat = new Material(cornerObsShader) { name = "CornerObstacle315_" + theme };
        mat.SetColor("_StageTint", tint);
        // match the obstacle legs' own look (the theme material's numbers, when it has them)
        Material src = ObstacleThemes312.Material;
        if (src != null)
            foreach (string f in new[] { "_Brightness", "_GlowBoost", "_ShadeSide", "_ShadeDown", "_TopLift" })
                if (src.HasProperty(f)) mat.SetFloat(f, src.GetFloat(f));

        var go = new GameObject("CornerObstacle_" + theme);
        go.transform.SetParent(cornerObsRoot, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.AddComponent<CornerPropFader>();   // runtime transparent twin: the shader's blend properties (no keywords)
        cornerObsTemplates[key] = go;
        cornerObsPrefabs.Add(go);
        return go;
    }

    /// <summary>The level's stage-0 obstacle colour (LegStageColors' palette, by design slot); red when it has none.</summary>
    Color CornerObstacleTint315(int slot)
    {
        var lsc = FindFirstObjectByType<LegStageColors>();
        LegStagePalette pal = lsc != null ? lsc.palette : null;
        int i = slot - 1;
        if (pal == null || pal.levels == null || i < 0 || i >= pal.levels.Length || pal.levels[i] == null) return CornerObsDefaultTint;
        var st = pal.levels[i].stages;
        if (st == null || st.Length == 0 || st[0] == null || st[0].obstacle.a < 0.01f) return CornerObsDefaultTint;
        return st[0].obstacle;
    }

    void OnDestroyCornerObstacles315()
    {
        foreach (var kv in cornerObsSets) if (kv.Value != null) Destroy(kv.Value);
        cornerObsSets.Clear();
        foreach (var kv in cornerObsTemplates)
            if (kv.Value != null)
            {
                var r = kv.Value.GetComponent<MeshRenderer>();
                if (r != null && r.sharedMaterial != null) Destroy(r.sharedMaterial);
            }
        cornerObsTemplates.Clear();
        cornerObsPrefabs.Clear();
        if (cornerObsRoot != null) Destroy(cornerObsRoot.gameObject);
        cornerObsRoot = null;
    }
}
