#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds "Lantern Peaks" of MainScene prop camera 3.12 (design 12 of the Neon levels, re-runnable):
///   Tools > Neon Levels > Build Lantern Peaks
///   Materials  backdrop (LpBackdrop), the village + cloud decks (LpProp, depth slab), birds (LpProp, two-sided)
///   Look       through NeonLevelsBuilder.BuildLook (design index 11) - leg / player / obstacle / sky materials, post;
///              then no cube seams, rims, grain, panels or fog on the legs (each leg is one painted walkway)
///   Profile    CP20_LanternPeaks (menu band, unlock, start-from-checkpoint); its level comes from NeonLevelsBuilder.Lineup
///   Wiring     NeonLevelsController.looks[11] + guide colour, the LanternPeaksController, then Apply 3.12 Line-up
/// Everything is procedural - no imported assets. It replaced Tsukiyo as level 11 on 2026-11-29 (Tsukiyo is benched).
/// </summary>
public static class LanternPeaksBuilder
{
    public const string Root = "Assets/LanternPeaksCheckpoint";
    public const int Design = 11;   // NeonLevelsBuilder.Defs index (shader id 12)
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP20_LanternPeaks.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : 11;

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[LanternPeaks] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Build Lantern Peaks")]
    public static void Build()
    {
        BuildMaterials();
        var look = BuildLook();
        var profile = BuildProfile(look);
        AssetDatabase.SaveAssets();
        Wire(look);
        NeonLevelsBuilder.ApplyLineup();
        Debug.Log("[LanternPeaks] built and wired into 3.12 as level " + Level + " (profile " + profile.name + ").");
    }

    [MenuItem("Tools/Neon Levels/Lantern Peaks - materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Lp_Backdrop", "LanternPeaksCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetColor("_SkyTop", H("16203E"));
        bd.SetColor("_SkyMid", H("34507A"));
        bd.SetColor("_SkyBottom", H("6E9AB0"));
        bd.SetVector("_Calm", new Vector4(0.04f, 0.16f, 0.06f, 0f));
        var prop = Mat("M_Lp_Prop", "LanternPeaksCheckpoint/Prop");
        prop.SetFloat("_Slab", 1f);
        prop.SetFloat("_Cull", 2f);
        prop.SetFloat("_Veil", 0.2f);
        var bird = Mat("M_Lp_Bird", "LanternPeaksCheckpoint/Prop");
        bird.SetFloat("_Slab", 1f);
        bird.SetFloat("_Cull", 0f);
        bird.SetFloat("_Veil", 0f);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The look, then the legs made seamless: no per-cube seam / rim / grain / panels and no depth fog, so a leg
    /// reads as one walkway (LpLeg.hlsl paints it), and nothing fades.</summary>
    static AtmosphereLook BuildLook()
    {
        Shader ff = Shader.Find("PropLooks/FlatFaceBlock");
        string S = NeonLevelsBuilder.SpiceRoot + "/Materials/";
        NeonLevelsBuilder.BuildLook(Design, ff, S);   // creates / refreshes the materials
        string M = NeonLevelsBuilder.MatPrefix(Design);
        var block = AssetDatabase.LoadAssetAtPath<Material>(M + "Leg.mat");
        var fade = AssetDatabase.LoadAssetAtPath<Material>(M + "LegFade.mat");
        var player = AssetDatabase.LoadAssetAtPath<Material>(M + "Player.mat");
        var obstacle = AssetDatabase.LoadAssetAtPath<Material>(M + "Obstacle.mat");
        var sky = AssetDatabase.LoadAssetAtPath<Material>(M + "Sky.mat");
        foreach (Material m in new[] { block, fade })
        {
            m.SetFloat("_SeamStrength", 0f);
            m.SetFloat("_EdgeStrength", 0f);
            m.SetFloat("_GrainStrength", 0f);
            m.SetFloat("_TileTop", 0f);
            m.SetFloat("_TileSide", 0f);
            m.SetFloat("_FogMax", 0f);
            m.SetFloat("_ChasmFogMix", 0f);
            m.SetFloat("_ScreenFogStrength", 0f);
            m.SetFloat("_ShadowStrength", 0.35f);
            EditorUtility.SetDirty(m);
        }
        var look = AssetDatabase.LoadAssetAtPath<AtmosphereLook>(NeonLevelsBuilder.LookPath(Design));
        look.Capture(new AtmosphereLook.Sources { block = block, blockFade = fade, player = player, obstacle = obstacle, sky = sky });
        look.hasChasm = true;   // Capture clears it without a ChasmFog source; BuildLook's chasm colours are still there
        look.aheadKeys = new[] { Color.white, Color.white, H("FBF6F0"), H("F4EEE6") };
        EditorUtility.SetDirty(look);
        return look;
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
        p.displayName = "Lantern Peaks";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FFB050");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.TelephotoPan, positionOffset = new Vector3(0f, 20f, -48f), angles = new Vector2(22f, 120f), fov = 15f, motionSpeed = 0.03f, motionAmplitude = 10f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP20_LanternPeaks.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP20_LanternPeaks");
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
        if (ctl == null) { Debug.LogError("[LanternPeaks] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = NeonLevelsBuilder.ClearGuide(Design);   // the shared clear-guide table: glowing electric cyan on the wood
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        string M = Root + "/Materials/";
        var lp = Object.FindFirstObjectByType<LanternPeaksController>(FindObjectsInactive.Include);
        if (lp == null) lp = new GameObject("LanternPeaksLevel").AddComponent<LanternPeaksController>();
        lp.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Lp_Backdrop.mat");
        lp.propMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Lp_Prop.mat");
        lp.birdMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Lp_Bird.mat");
        lp.sparkMaterial = AssetDatabase.LoadAssetAtPath<Material>(NeonLevelsBuilder.Root + "/Materials/M_Neon_Flake.mat");
        lp.ApplyDefaults();
        EditorUtility.SetDirty(lp);

        // the debug start level (PlayerController.DebugLevel 11) keeps pointing at level 11, now Lantern Peaks
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
