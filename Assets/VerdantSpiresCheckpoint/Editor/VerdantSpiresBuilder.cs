#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds "Verdant Spires" of MainScene prop camera 3.12 (design 15 of the Neon levels, re-runnable):
///   Tools > Neon Levels > Build Verdant Spires
///   Materials  backdrop (VsBackdrop), the city + mist decks (VsProp, depth slab, light green mist), birds (VsProp, two-sided)
///   Look       through NeonLevelsBuilder.BuildLook (design index 14) - leg / player / obstacle / sky materials, post;
///              then no cube seams, rims, grain, panels or fog on the legs (each leg is one painted walkway)
///   Profile    CP21_VerdantSpires (menu band, unlock, start-from-checkpoint); its level comes from NeonLevelsBuilder.Lineup
///   Wiring     NeonLevelsController.looks[14] + guide colour, the VerdantSpiresController, then Apply 3.12 Line-up
/// Everything is procedural - no imported assets. Added 2026-11-29 after the user reference (green-mist comic tower city).
/// </summary>
public static class VerdantSpiresBuilder
{
    public const string Root = "Assets/VerdantSpiresCheckpoint";
    public const int Design = 14;   // NeonLevelsBuilder.Defs index (shader id 15)
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP21_VerdantSpires.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : 17;

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[VerdantSpires] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Build Verdant Spires")]
    public static void Build()
    {
        BuildMaterials();
        var look = BuildLook();
        var profile = BuildProfile(look);
        AssetDatabase.SaveAssets();
        Wire(look);
        NeonLevelsBuilder.ApplyLineup();
        Debug.Log("[VerdantSpires] built and wired into 3.12 as level " + NeonLevelsBuilder.PositionOf(Design) + " (profile " + profile.name + ").");
    }

    [MenuItem("Tools/Neon Levels/Verdant Spires - materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Vs_Backdrop", "VerdantSpiresCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetColor("_SkyTop", H("E6E4B0"));
        bd.SetColor("_SkyMid", H("A8C278"));
        bd.SetColor("_SkyBottom", H("406A42"));
        bd.SetVector("_Calm", new Vector4(0.04f, 0.14f, 0.06f, 0f));
        var prop = Mat("M_Vs_Prop", "VerdantSpiresCheckpoint/Prop");
        prop.SetFloat("_Slab", 1f);
        prop.SetFloat("_Cull", 2f);
        prop.SetFloat("_Veil", 0.3f);
        prop.SetFloat("_MistMax", 0.5f);
        var bird = Mat("M_Vs_Bird", "VerdantSpiresCheckpoint/Prop");
        bird.SetFloat("_Slab", 1f);
        bird.SetFloat("_Cull", 0f);
        bird.SetFloat("_Veil", 0f);
        bird.SetFloat("_MistMax", 0.35f);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The look, then the legs made seamless: no per-cube seam / rim / grain / panels and no depth fog, so a leg
    /// reads as one walkway (VsLeg.hlsl prints it); the legs take no fog (the mist is on the city only).</summary>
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
        p.displayName = "Verdant Spires";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FCE45A");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.LowSideTrack, positionOffset = new Vector3(0f, 3.5f, -12.5f), angles = new Vector2(12f, 30f), fov = 46f, motionSpeed = 0.03f, motionAmplitude = 5f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP21_VerdantSpires.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP21_VerdantSpires");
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
        if (ctl == null) { Debug.LogError("[VerdantSpires] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = NeonLevelsBuilder.ClearGuide(Design);   // the shared clear-guide table: glowing electric blue on the gold deck
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        string M = Root + "/Materials/";
        var vs = Object.FindFirstObjectByType<VerdantSpiresController>(FindObjectsInactive.Include);
        if (vs == null) vs = new GameObject("VerdantSpiresLevel").AddComponent<VerdantSpiresController>();
        vs.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Vs_Backdrop.mat");
        vs.propMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Vs_Prop.mat");
        vs.birdMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Vs_Bird.mat");
        vs.sparkMaterial = AssetDatabase.LoadAssetAtPath<Material>(NeonLevelsBuilder.Root + "/Materials/M_Neon_Flake.mat");
        vs.ApplyDefaults();
        EditorUtility.SetDirty(vs);

        // the debug start level: PlayerController.DebugLevel.Level4_VerdantSpires (swapped with Jellyfish Grotto, NeonLevelsBuilder.Swapped312)
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
