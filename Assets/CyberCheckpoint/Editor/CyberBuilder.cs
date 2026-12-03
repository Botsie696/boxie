#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds "Cyber City" of MainScene prop camera 3.12 (design 13 of the Neon levels, re-runnable):
///   Tools > Neon Levels > Build Cyber City
///   Materials  backdrop (CyBackdrop), the city (CyProp, depth slab), rain (the Neon flake), the TV tree (CyTvTree)
///   Look       through NeonLevelsBuilder.BuildLook (design index 12): violet legs; the SHADING of checkpoint 2's legs is
///              copied from Crimson (shadow, rim, seam, glow, grain, softness, panels) - the colours stay violet
///   Corners    three TV-tree prefabs (CyMesh.TvTree) + CornerProps_CyTvTrees (NeonLevelsBuilder.ApplyLineupScene picks it)
///   Profile    CP21_CyberCity (menu band, unlock, start-from-checkpoint); its level comes from NeonLevelsBuilder.Lineup
///   Wiring     NeonLevelsController.looks[12] + guide colour, the CyberController, then Apply 3.12 Line-up
/// Everything is procedural - no imported assets.
/// </summary>
public static class CyberBuilder
{
    public const string Root = "Assets/CyberCheckpoint";
    public const int Design = 12;   // NeonLevelsBuilder.Defs index (shader id 13)
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP21_CyberCity.asset";
    public const string CornerSetPath = Root + "/Props/CornerProps_CyTvTrees.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : NeonLevelsBuilder.LastLevel + 1;

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static void Folder(string name) { if (!AssetDatabase.IsValidFolder(Root + "/" + name)) AssetDatabase.CreateFolder(Root, name); }

    static Material Mat(string name, string shader)
    {
        Folder("Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[CyberCity] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Build Cyber City")]
    public static void Build()
    {
        BuildMaterials();
        BuildTvTrees();
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        CopyCrimsonShading(look);
        // the turn arrows: bright neon lime (HDR, it blooms) - a colour nothing else in the level uses, so they read first
        look.arrowColor = new Color(1.3f, 2.8f, 0.25f, 1f);
        EditorUtility.SetDirty(look);
        var profile = BuildProfile(look);
        AssetDatabase.SaveAssets();
        Wire(look);
        NeonLevelsBuilder.ApplyLineup();
        Debug.Log("[CyberCity] built and wired into 3.12 as level " + Level + " (profile " + profile.name + ").");
    }

    /// <summary>Level 2's leg shading in this level's colours: Crimson's shadow, rim, seam, glow, emissive, grain,
    /// softness and panel slots are copied into this look for the path cubes and crossed legs; the four face colours
    /// (0-3) and the fog slots (7, 8, 11, 12) stay this level's.</summary>
    static void CopyCrimsonShading(AtmosphereLook look)
    {
        var cp2 = AssetDatabase.LoadAssetAtPath<CheckpointProfile>("Assets/Checkpoints/Profiles/CP02_Crimson.asset");
        AtmosphereLook src = cp2 != null ? cp2.look : null;
        if (src == null || src.blockRoles == null || look.blockRoles == null) { Debug.LogWarning("[CyberCity] checkpoint 2's look not found - legs keep the default shading."); return; }
        int stride = AtmosphereLook.BlockStride;
        int[] slots = { 4, 5, 6, 9, 10, 13, 14, 15 };
        for (int role = 0; role < 2; role++)
            foreach (int k in slots)
            {
                int i = role * stride + k;
                if (i < src.blockRoles.Length && i < look.blockRoles.Length) look.blockRoles[i] = src.blockRoles[i];
            }
        EditorUtility.SetDirty(look);
    }

    [MenuItem("Tools/Neon Levels/Cyber City - materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Cy_Backdrop", "CyberCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetColor("_SkyTop", H("04040F"));
        bd.SetColor("_SkyMid", H("150A30"));
        bd.SetColor("_SkyBottom", H("3A0E52"));
        bd.SetVector("_Calm", new Vector4(0.55f, 1f, 1f, 0f));
        var city = Mat("M_Cy_City", "CyberCheckpoint/Prop");
        city.SetFloat("_Slab", 1f);
        city.SetFloat("_Cull", 2f);
        city.SetFloat("_Veil", 0.5f);
        city.SetFloat("_Haze", 0.55f);
        city.SetFloat("_Glow", 1f);
        var tv = Mat("M_Cy_TvTree", "CyberCheckpoint/TvTree");
        tv.SetColor("_BaseColor", Color.white);
        tv.SetColor("_EmissionColor", Color.white);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The corner props: three TV trees (different heaps of sets), each a prefab with a CornerPropFader.</summary>
    [MenuItem("Tools/Neon Levels/Cyber City - TV trees only")]
    public static void BuildTvTrees()
    {
        Folder("Props");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Cy_TvTree.mat");
        if (mat == null) { BuildMaterials(); mat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Cy_TvTree.mat"); }
        var prefabs = new List<GameObject>();
        for (int v = 0; v < 3; v++)
        {
            string meshPath = Root + "/Props/CyTvTreeMesh" + v + ".asset";
            Mesh built = CyMesh.TvTree(v);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, meshPath); }
            mesh.Clear();
            mesh.name = "CyTvTreeMesh" + v;   // = the file name
            mesh.SetVertices(built.vertices); mesh.SetNormals(built.normals); mesh.SetColors(built.colors);
            var uvs = new List<Vector2>(); built.GetUVs(0, uvs); mesh.SetUVs(0, uvs);
            mesh.SetTriangles(built.triangles, 0);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(built);
            EditorUtility.SetDirty(mesh);

            var go = new GameObject("CyTvTree" + v);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<CornerPropFader>();
            prefabs.Add(PrefabUtility.SaveAsPrefabAsset(go, Root + "/Props/CyTvTree" + v + ".prefab"));
            Object.DestroyImmediate(go);
        }
        var set = AssetDatabase.LoadAssetAtPath<CornerPropSet>(CornerSetPath);
        if (set == null) { set = ScriptableObject.CreateInstance<CornerPropSet>(); AssetDatabase.CreateAsset(set, CornerSetPath); }
        set.props = prefabs.ToArray();
        set.legsPerProp = 3;
        EditorUtility.SetDirty(set);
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
        p.displayName = "Cyber City";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("22E2FF");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, -110f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP21_CyberCity.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP21_CyberCity");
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
        if (ctl == null) { Debug.LogError("[CyberCity] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = NeonLevelsBuilder.ClearGuide(Design);   // neon lime, as the arrows
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        string M = Root + "/Materials/";
        var cy = Object.FindFirstObjectByType<CyberController>(FindObjectsInactive.Include);
        if (cy == null) cy = new GameObject("CyberCityLevel").AddComponent<CyberController>();
        cy.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Cy_Backdrop.mat");
        cy.cityMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Cy_City.mat");
        cy.rainMaterial = AssetDatabase.LoadAssetAtPath<Material>(NeonLevelsBuilder.Root + "/Materials/M_Neon_Flake.mat");
        cy.ApplyDefaults();
        EditorUtility.SetDirty(cy);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
