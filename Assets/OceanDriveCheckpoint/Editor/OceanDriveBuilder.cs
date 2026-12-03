#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds "Ocean Drive" of MainScene prop camera 3.12 (design 17 of the Neon levels, Defs index 16, re-runnable):
///   Tools > Neon Levels > Build Ocean Drive
///   Materials  the backdrop painting (OdBackdrop), the palm islands + props (OdProp)
///   Look       through NeonLevelsBuilder.BuildLook (design 16), legs = checkpoint 2's shading re-hued to a cream promenade
///              on top, mint stucco on the lit side, deep teal on the shade side (cool and light against the warm sky)
///   Grade      the level's own camera grade on its volume: violet shadows / peach highlights (split toning), a warm
///              magenta white balance, pink-tinted bloom on the neon, a touch of chromatic aberration (a lens look), a
///              violet vignette - "sunset on the coast", unlike any other level
///   Profile    CP24_OceanDrive; its level comes from NeonLevelsBuilder.Lineup
///   Wiring     NeonLevelsController.looks[16] + guide colour, the OceanDriveController, then Apply 3.12 Line-up
/// Only 3.12 is touched.
/// </summary>
public static class OceanDriveBuilder
{
    public const string Root = "Assets/OceanDriveCheckpoint";
    public const int Design = 16;   // NeonLevelsBuilder.Defs index (shader id 17)
    public const string CornerSetPath = Root + "/Props/CornerProps_OdPalms.asset";
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP24_OceanDrive.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : NeonLevelsBuilder.LastLevel + 1;

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[OceanDrive] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Build Ocean Drive")]
    public static void Build()
    {
        BuildMaterials();
        BuildCornerPalms();
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        PromenadeLegs(look);
        Grade(look);
        var profile = BuildProfile(look);
        AssetDatabase.SaveAssets();
        Wire(look);
        NeonLevelsBuilder.ApplyLineup();
        Debug.Log("[OceanDrive] built and wired into 3.12 as level " + Level + " (profile " + profile.name + ").");
    }

    [MenuItem("Tools/Neon Levels/Ocean Drive - materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Od_Backdrop", "OceanDriveCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetVector("_Calm", new Vector4(0.0f, 0.14f, 0.06f, 0f));
        bd.SetVector("_Life", Vector4.one);
        var pr = Mat("M_Od_Prop", "OceanDriveCheckpoint/Prop");
        pr.SetFloat("_FadeStart", 26f);
        pr.SetFloat("_FadeEnd", 95f);
        pr.SetFloat("_FadeMax", 1f);
        pr.SetFloat("_RootDepth", 170f);
        pr.SetFloat("_Sway", 1f);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The corner props: four palm clusters (ObstacleThemes312.CornerPalms - three, two crossing, a bunch of four,
    /// one grand curved palm), each leaning its own ways, swaying in the wind; one after the other every leg
    /// (CornerProps_OdPalms, picked by NeonLevelsBuilder.ApplyLineupScene).</summary>
    [MenuItem("Tools/Neon Levels/Ocean Drive - corner palms only")]
    public static void BuildCornerPalms()
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Props")) AssetDatabase.CreateFolder(Root, "Props");
        var mat = Mat("M_Od_CornerPalm", "OceanDriveCheckpoint/CornerPalm");
        if (mat == null) return;
        var prefabs = new List<GameObject>();
        for (int v = 0; v < ObstacleThemes312.CornerPalmVariants; v++)
        {
            string meshPath = Root + "/Props/OdCornerPalmsMesh" + v + ".asset";
            Mesh built = ObstacleThemes312.CornerPalms(v);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, meshPath); }
            mesh.Clear();
            mesh.name = "OdCornerPalmsMesh" + v;   // = the file name
            mesh.indexFormat = built.indexFormat;
            mesh.SetVertices(built.vertices); mesh.SetNormals(built.normals); mesh.SetColors(built.colors);
            var uvs = new List<Vector2>(); built.GetUVs(0, uvs); mesh.SetUVs(0, uvs);
            mesh.SetTriangles(built.triangles, 0);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(built);
            EditorUtility.SetDirty(mesh);

            var go = new GameObject("OdCornerPalms" + v);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<CornerPropFader>();
            prefabs.Add(PrefabUtility.SaveAsPrefabAsset(go, Root + "/Props/OdCornerPalms" + v + ".prefab"));
            Object.DestroyImmediate(go);
        }
        var set = AssetDatabase.LoadAssetAtPath<CornerPropSet>(CornerSetPath);
        if (set == null) { set = ScriptableObject.CreateInstance<CornerPropSet>(); AssetDatabase.CreateAsset(set, CornerSetPath); }
        set.props = prefabs.ToArray();
        set.legsPerProp = 1;
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The legs read like checkpoint 2's (the depth on their edges the user likes): Crimson's path-cube and
    /// crossed-leg roles are copied and the face colours RE-HUED - cream on top, mint on the lit side, deep teal on the shade
    /// side - each keeping Crimson's luminance, so the light / shade steps between the faces stay exactly as strong. The cool
    /// light faces stand clear of the warm pink / violet painting. Fog slots (7, 8, 11, 12) stay this level's.</summary>
    static void PromenadeLegs(AtmosphereLook look)
    {
        var cp2 = AssetDatabase.LoadAssetAtPath<CheckpointProfile>("Assets/Checkpoints/Profiles/CP02_Crimson.asset");
        AtmosphereLook src = cp2 != null ? cp2.look : null;
        if (src == null || src.blockRoles == null || look.blockRoles == null) { Debug.LogWarning("[OceanDrive] checkpoint 2's look not found - legs keep their own colours."); return; }
        int stride = AtmosphereLook.BlockStride;
        // top, left (lit side), right (shade side), bottom, shadow tint
        Color[] hue = { H("F2DFC4"), H("7FD8C4"), H("2A6E86"), H("22283C"), H("3A3060") };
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
                    // the deck is pushed a little brighter than Crimson's so the walk reads first against the sky
                    float s = lumSrc / lumT * (k == 0 ? 1.12f : 1f);
                    Color c = target * s;
                    float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                    if (mx > 1f) c /= mx;
                    v = new Vector4(c.r, c.g, c.b, v.w);
                }
                look.blockRoles[i] = v;
            }
        EditorUtility.SetDirty(look);
    }

    /// <summary>The level's own camera grade, on top of BuildPost's bloom / colour adjustments / vignette.</summary>
    static void Grade(AtmosphereLook look)
    {
        VolumeProfile p = look.volumeProfile;
        if (p == null) { Debug.LogWarning("[OceanDrive] the look has no volume profile."); return; }
        T Get<T>() where T : VolumeComponent
        {
            if (!p.TryGet(out T c))
            {
                c = p.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, p);
            }
            return c;
        }
        var bloom = Get<Bloom>();
        bloom.threshold.Override(0.82f);
        bloom.intensity.Override(0.75f);
        bloom.scatter.Override(0.72f);
        bloom.tint.Override(H("FFC8E6"));
        var ca = Get<ColorAdjustments>();
        ca.contrast.Override(14f);
        ca.saturation.Override(16f);
        ca.colorFilter.Override(H("FFF2F6"));
        var split = Get<SplitToning>();
        split.shadows.Override(H("5A3AB0"));
        split.highlights.Override(H("FFA070"));
        split.balance.Override(-12f);
        var wb = Get<WhiteBalance>();
        wb.temperature.Override(6f);
        wb.tint.Override(10f);
        var chroma = Get<ChromaticAberration>();
        chroma.intensity.Override(0.1f);
        var vig = Get<Vignette>();
        vig.color.Override(H("2A0E40"));
        vig.intensity.Override(0.28f);
        vig.smoothness.Override(0.48f);
        EditorUtility.SetDirty(p);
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
        p.displayName = "Ocean Drive";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FF3CAC");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, -40f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP24_OceanDrive.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP24_OceanDrive");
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
        if (ctl == null) { Debug.LogError("[OceanDrive] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = NeonLevelsBuilder.ClearGuide(Design);
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        var od = Object.FindFirstObjectByType<OceanDriveController>(FindObjectsInactive.Include);
        if (od == null) od = new GameObject("OceanDriveLevel").AddComponent<OceanDriveController>();
        od.ApplyDefaults();
        od.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Od_Backdrop.mat");
        od.propMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Od_Prop.mat");
        od.look = look;
        EditorUtility.SetDirty(od);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
