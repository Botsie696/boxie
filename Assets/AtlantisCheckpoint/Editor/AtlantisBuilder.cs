#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds "Atlantis" of MainScene prop camera 3.12 (design 14 of the Neon levels, Defs index 13, re-runnable):
///   Tools > Neon Levels > Build Atlantis
///   Materials  backdrop, city / floating / reef rock / deep rock (UwProp), leg ribbons, fish (clown / school), bubbles,
///              marine snow, the water line of the arrival
///   Look       through NeonLevelsBuilder.BuildLook (design 13), legs = checkpoint 2's shading re-hued to sand + coral
///   Profile    CP22_Atlantis (menu band, unlock, start-from-checkpoint); its level comes from NeonLevelsBuilder.Lineup
///   Wiring     NeonLevelsController.looks[13] + guide colour, the AtlantisController (+ the level 1-2 Polybox rocks),
///              then Apply 3.12 Line-up
/// Only 3.12 is touched; every other scene and level keeps its assets.
/// </summary>
public static class AtlantisBuilder
{
    public const string Root = "Assets/AtlantisCheckpoint";
    public const int Design = 13;   // NeonLevelsBuilder.Defs index (shader id 14)
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP22_Atlantis.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : NeonLevelsBuilder.LastLevel + 1;

    const string Poly = "Assets/POLYBOX/Polyquest_Worlds_Full_Pack_Vol.1/models/models_multimat/";
    static readonly string[] RockPrefabs =
    {
        "Rocks_MultiMat_prefabs/Rock_Sharp_A_MultiMat.prefab", "Rocks_MultiMat_prefabs/Rock_Sharp_E_MultiMat.prefab",
        "Rocks_MultiMat_prefabs/Rock_Sharp_G_MultiMat.prefab", "Rocks_MultiMat_prefabs/Rock_Sharp_I_MultiMat.prefab",
        "Rocks_MultiMat_prefabs/Rock_Blocky_C_MultiMat.prefab", "Rocks_MultiMat_prefabs/Rock_Blocky_I_MultiMat.prefab",
        "Stones_MultiMat_prefabs/Big_Stone_A_MultiMat.prefab", "Stones_MultiMat_prefabs/Big_Stone_C_MultiMat.prefab",
        "Stones_MultiMat_prefabs/Big_Stone_E_MultiMat.prefab", "Stones_MultiMat_prefabs/Big_Stone_G_MultiMat.prefab",
        "Stones_MultiMat_prefabs/Big_Stone_M_MultiMat.prefab", "Stones_MultiMat_prefabs/Big_Stone_Cracked_A_MultiMat.prefab",
        "Cliffs_MultiMat_prefabs/Cliff_C_MultiMat.prefab", "Cliffs_MultiMat_prefabs/Cliff_E_MultiMat.prefab",
        "Cliffs_MultiMat_prefabs/Cliff_I_MultiMat.prefab", "Cliffs_MultiMat_prefabs/Cliff_S_MultiMat.prefab",
    };

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[Atlantis] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Build Atlantis")]
    public static void Build()
    {
        BuildMaterials();
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        ReefLegs(look);
        var profile = BuildProfile(look);
        AssetDatabase.SaveAssets();
        Wire(look);
        NeonLevelsBuilder.ApplyLineup();
        Debug.Log("[Atlantis] built and wired into 3.12 as level " + Level + " (profile " + profile.name + ").");
    }

    /// <summary>The legs read like checkpoint 2's (the user likes the depth on their edges): Crimson's path-cube and
    /// crossed-leg roles are copied - shadow, edge, seam, grain, softness - and the face colours are RE-HUED to sun-bleached
    /// sand on top and coral on the sides, each keeping Crimson's luminance, so the light / shade steps between the faces stay
    /// exactly as strong. Fog slots (7, 8, 11, 12) stay this level's.</summary>
    static void ReefLegs(AtmosphereLook look)
    {
        var cp2 = AssetDatabase.LoadAssetAtPath<CheckpointProfile>("Assets/Checkpoints/Profiles/CP02_Crimson.asset");
        AtmosphereLook src = cp2 != null ? cp2.look : null;
        if (src == null || src.blockRoles == null || look.blockRoles == null) { Debug.LogWarning("[Atlantis] checkpoint 2's look not found - legs keep their own colours."); return; }
        int stride = AtmosphereLook.BlockStride;
        // top, left (lit side), right (shade side), bottom, shadow tint
        Color[] hue = { H("F4DEB4"), H("FF8A5C"), H("C8506A"), H("4A2A44"), H("6A2E50") };
        for (int role = 0; role < 2; role++)
            for (int k = 0; k < stride; k++)
            {
                if (k == 7 || k == 8 || k == 11 || k == 12) continue;
                int i = role * stride + k;
                if (i >= src.blockRoles.Length || i >= look.blockRoles.Length) continue;
                Vector4 v = src.blockRoles[i];
                if (k <= 4)
                {
                    Color target = hue[k].linear;
                    float lumSrc = 0.2126f * v.x + 0.7152f * v.y + 0.0722f * v.z;
                    float lumT = Mathf.Max(1e-4f, 0.2126f * target.r + 0.7152f * target.g + 0.0722f * target.b);
                    float s = lumSrc / lumT;
                    Color c = target * s;
                    float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                    if (mx > 1f) c /= mx;
                    v = new Vector4(c.r, c.g, c.b, v.w);
                }
                look.blockRoles[i] = v;
            }
        EditorUtility.SetDirty(look);
    }

    [MenuItem("Tools/Neon Levels/Atlantis - materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Uw_Backdrop", "AtlantisCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetColor("_Surface", H("1E8CA8"));
        bd.SetColor("_Mid", H("0C3E5E"));
        bd.SetColor("_Deep", H("04142A"));
        bd.SetVector("_Calm", new Vector4(0.04f, 0.18f, 0.1f, 0.5f));

        var city = Mat("M_Uw_City", "AtlantisCheckpoint/Prop");
        city.SetFloat("_Slab", 1f); city.SetFloat("_ForceKind", -1f); city.SetFloat("_Bob", 0f); city.SetFloat("_Cull", 0f);
        city.SetFloat("_Veil", 0.25f); city.SetFloat("_Mute", 0.08f);
        city.SetFloat("_DeepNear", 4f); city.SetFloat("_DeepFar", 38f);
        var fl = Mat("M_Uw_Float", "AtlantisCheckpoint/Prop");
        fl.CopyPropertiesFromMaterial(city);
        fl.SetFloat("_Bob", 1f);
        var rock = Mat("M_Uw_Rock", "AtlantisCheckpoint/Prop");
        rock.CopyPropertiesFromMaterial(city);
        rock.SetFloat("_ForceKind", 4f); rock.SetFloat("_Bob", 1f); rock.SetFloat("_Cull", 2f);
        rock.SetColor("_BaseColor", H("3E5E78"));
        var deep = Mat("M_Uw_DeepRock", "AtlantisCheckpoint/Prop");
        deep.CopyPropertiesFromMaterial(rock);
        deep.SetFloat("_Bob", 0f);
        deep.SetColor("_BaseColor", H("2C4A64"));
        var rib = Mat("M_Uw_Ribbon", "AtlantisCheckpoint/Prop");
        rib.CopyPropertiesFromMaterial(city);
        rib.SetFloat("_Slab", 0f); rib.SetFloat("_Veil", 0f); rib.SetFloat("_Mute", 0f); rib.SetFloat("_Cull", 2f);
        rib.renderQueue = 2060;

        var clown = Mat("M_Uw_Clownfish", "AtlantisCheckpoint/Fish");
        clown.SetFloat("_Pattern", 0f);
        var school = Mat("M_Uw_SchoolFish", "AtlantisCheckpoint/Fish");
        school.SetFloat("_Pattern", 1f);
        var bub = Mat("M_Uw_Bubble", "AtlantisCheckpoint/Bubble");
        bub.SetFloat("_Ring", 1f);
        var snow = Mat("M_Uw_Snow", "AtlantisCheckpoint/Bubble");
        snow.SetFloat("_Ring", 0f);
        Mat("M_Uw_Fill", "AtlantisCheckpoint/Fill");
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
        p.displayName = "Atlantis";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("60F0E0");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, -120f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP22_Atlantis.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP22_Atlantis");
            MenuParticles.Configure(mgo.AddComponent<ParticleSystem>(), MenuParticles.ColorFor(look), AssetDatabase.LoadAssetAtPath<Material>("Assets/Checkpoints/Menu/M_MenuMote.mat"));
            PrefabUtility.SaveAsPrefabAsset(mgo, motes);
            Object.DestroyImmediate(mgo);
        }
        p.ambientParticlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(motes);
        EditorUtility.SetDirty(p);
        return p;
    }

    static Mesh[] ReefRocks()
    {
        var list = new List<Mesh>();
        foreach (string r in RockPrefabs)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Poly + r);
            var mf = go != null ? go.GetComponentInChildren<MeshFilter>(true) : null;
            if (mf != null && mf.sharedMesh != null) list.Add(mf.sharedMesh);
            else Debug.LogWarning("[Atlantis] rock not found: " + r);
        }
        return list.ToArray();
    }

    static void Wire(AtmosphereLook look)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != NeonLevelsBuilder.Scene312) scene = EditorSceneManager.OpenScene(NeonLevelsBuilder.Scene312, OpenSceneMode.Single);

        var ctl = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        if (ctl == null) { Debug.LogError("[Atlantis] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = new Color(0.1f, 1.5f, 1.8f, 1f);   // glowing electric cyan: clear on the pale sand deck and the dark water
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        string M = Root + "/Materials/";
        Material Load(string n) => AssetDatabase.LoadAssetAtPath<Material>(M + n + ".mat");
        var uw = Object.FindFirstObjectByType<AtlantisController>(FindObjectsInactive.Include);
        if (uw == null) uw = new GameObject("AtlantisLevel").AddComponent<AtlantisController>();
        uw.backdropMaterial = Load("M_Uw_Backdrop");
        uw.cityMaterial = Load("M_Uw_City");
        uw.floatMaterial = Load("M_Uw_Float");
        uw.rockMaterial = Load("M_Uw_Rock");
        uw.deepRockMaterial = Load("M_Uw_DeepRock");
        uw.ribbonMaterial = Load("M_Uw_Ribbon");
        uw.clownMaterial = Load("M_Uw_Clownfish");
        uw.schoolMaterial = Load("M_Uw_SchoolFish");
        uw.bubbleMaterial = Load("M_Uw_Bubble");
        uw.snowMaterial = Load("M_Uw_Snow");
        uw.fillMaterial = Load("M_Uw_Fill");
        uw.look = look;
        uw.reefRocks = ReefRocks();
        uw.ApplyDefaults();
        EditorUtility.SetDirty(uw);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
