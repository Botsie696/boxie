#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds "Apocalypse" of MainScene prop camera 3.12 (design 11 of the Neon levels, re-runnable):
///   Tools > Neon Levels > Build Apocalypse
///   Materials  backdrop (ApBackdrop), the city (ApProp, depth slab), leg creepers (ApProp, real depth), HUD creepers
///   Look       through NeonLevelsBuilder.BuildLook (design index 10) - leg / player / obstacle / sky materials, post
///   Profile    CP19_Apocalypse (menu band, unlock, start-from-checkpoint); its level comes from NeonLevelsBuilder.Lineup
///   Wiring     NeonLevelsController.looks[10] + guide colour, the ApocalypseController, then Apply 3.12 Line-up
/// Everything is procedural - no imported assets. It replaced Grimoire on 2026-11-28 (Grimoire is benched, not deleted).
/// </summary>
public static class ApocalypseBuilder
{
    public const string Root = "Assets/ApocalypseCheckpoint";
    public const int Design = 10;   // NeonLevelsBuilder.Defs index (shader id 11)
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP19_Apocalypse.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : 13;

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[Apocalypse] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Build Apocalypse")]
    public static void Build()
    {
        BuildMaterials();
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        CopyCrimsonLegs(look);
        var profile = BuildProfile(look);
        AssetDatabase.SaveAssets();
        Wire(look);
        NeonLevelsBuilder.ApplyLineup();
        Debug.Log("[Apocalypse] built and wired into 3.12 as level " + Level + " (profile " + profile.name + ").");
    }

    /// <summary>The legs are checkpoint 2's legs exactly (the user's call): the path-cube and crossed-leg block roles of the
    /// Crimson look are copied into this look - colours, shadow, edge, seam, grain, softness - all but the fog slots
    /// (7, 8, 11, 12), which stay this level's.</summary>
    static void CopyCrimsonLegs(AtmosphereLook look)
    {
        var cp2 = AssetDatabase.LoadAssetAtPath<CheckpointProfile>("Assets/Checkpoints/Profiles/CP02_Crimson.asset");
        AtmosphereLook src = cp2 != null ? cp2.look : null;
        if (src == null || src.blockRoles == null || look.blockRoles == null) { Debug.LogWarning("[Apocalypse] checkpoint 2's look not found - legs keep their own colours."); return; }
        int stride = AtmosphereLook.BlockStride;
        for (int role = 0; role < 2; role++)
            for (int k = 0; k < stride; k++)
            {
                if (k == 7 || k == 8 || k == 11 || k == 12) continue;
                int i = role * stride + k;
                if (i < src.blockRoles.Length && i < look.blockRoles.Length) look.blockRoles[i] = src.blockRoles[i];
            }
        EditorUtility.SetDirty(look);
    }

    [MenuItem("Tools/Neon Levels/Apocalypse - materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Ap_Backdrop", "ApocalypseCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetColor("_SkyTop", H("2E74C6"));
        bd.SetColor("_SkyMid", H("45A6DC"));
        bd.SetColor("_SkyBottom", H("FFEEDC"));
        bd.SetVector("_Calm", new Vector4(0.04f, 0.2f, 0.08f, 0f));
        var city = Mat("M_Ap_City", "ApocalypseCheckpoint/Prop");
        city.SetFloat("_Slab", 1f);
        city.SetFloat("_Cull", 2f);
        city.SetFloat("_Veil", 0.2f);
        city.SetFloat("_Mute", 0.1f);
        var vine = Mat("M_Ap_Vine", "ApocalypseCheckpoint/Prop");
        vine.SetFloat("_Slab", 0f);
        vine.SetFloat("_Cull", 2f);
        vine.SetFloat("_Veil", 0f);
        vine.SetFloat("_Mute", 0f);
        vine.renderQueue = 2060;
        var hud = Mat("M_Ap_HudVine", "ApocalypseCheckpoint/HudVine");
        hud.SetFloat("_Scale", 1.6f);
        AssetDatabase.SaveAssets();
    }

    static CheckpointProfile BuildProfile(AtmosphereLook look)
    {
        var set310 = AssetDatabase.LoadAssetAtPath<CheckpointSet>(FlowerCheckpointBuilder.Set310);
        int L = set310.legsBetweenPortals;
        var p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(ProfileFile);
        if (p == null)
        {
            AssetDatabase.CopyAsset(NeonLevelsBuilder.SpiceRoot + "/Profiles/CP10_SpiceRoute_3_10.asset", ProfileFile);
            p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(ProfileFile);
        }
        p.index = Level;
        p.legIndex = (Level - 1) * L;
        p.displayName = "Apocalypse";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FFB43C");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 75f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP19_Apocalypse.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP19_Apocalypse");
            MenuParticles.Configure(mgo.AddComponent<ParticleSystem>(), MenuParticles.ColorFor(look), AssetDatabase.LoadAssetAtPath<Material>("Assets/Checkpoints/Menu/M_MenuMote.mat"));
            PrefabUtility.SaveAsPrefabAsset(mgo, motes);
            Object.DestroyImmediate(mgo);
        }
        p.ambientParticlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(motes);
        EditorUtility.SetDirty(p);
        return p;
    }

    static void Wire(AtmosphereLook look)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != NeonLevelsBuilder.Scene312) scene = EditorSceneManager.OpenScene(NeonLevelsBuilder.Scene312, OpenSceneMode.Single);

        var ctl = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        if (ctl == null) { Debug.LogError("[Apocalypse] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = new Color(1f, 0.96f, 0.8f, 0.9f);
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        string M = Root + "/Materials/";
        var ap = Object.FindFirstObjectByType<ApocalypseController>(FindObjectsInactive.Include);
        if (ap == null) ap = new GameObject("ApocalypseLevel").AddComponent<ApocalypseController>();
        ap.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Ap_Backdrop.mat");
        ap.cityMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Ap_City.mat");
        ap.vineMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Ap_Vine.mat");
        ap.hudMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Ap_HudVine.mat");
        ap.leafMaterial = AssetDatabase.LoadAssetAtPath<Material>(NeonLevelsBuilder.Root + "/Materials/M_Neon_Flake.mat");
        ap.ApplyDefaults();
        EditorUtility.SetDirty(ap);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
