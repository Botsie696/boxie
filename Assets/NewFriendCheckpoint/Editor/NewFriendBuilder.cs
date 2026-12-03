#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds "New Friend" of MainScene prop camera 3.12 (design 16 of the Neon levels, Defs index 15, re-runnable):
///   Tools > Neon Levels > Build New Friend
///   Materials  the backdrop painting (NfBackdrop); fireflies use the shared M_Neon_Flake
///   Look       through NeonLevelsBuilder.BuildLook (design 15), legs = checkpoint 2's shading re-hued to grass + terracotta
///   Profile    CP23_NewFriend; its level comes from NeonLevelsBuilder.Lineup
///   Wiring     NeonLevelsController.looks[15] + guide colour, the NewFriendController, then Apply 3.12 Line-up
/// Only 3.12 is touched.
/// </summary>
public static class NewFriendBuilder
{
    public const string Root = "Assets/NewFriendCheckpoint";
    public const int Design = 15;   // NeonLevelsBuilder.Defs index (shader id 16)
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP23_NewFriend.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : NeonLevelsBuilder.LastLevel + 1;

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[NewFriend] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Build New Friend")]
    public static void Build()
    {
        BuildMaterials();
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        TurfLegs(look);
        var profile = BuildProfile(look);
        AssetDatabase.SaveAssets();
        Wire(look);
        NeonLevelsBuilder.ApplyLineup();
        Debug.Log("[NewFriend] built and wired into 3.12 as level " + Level + " (profile " + profile.name + ").");
    }

    /// <summary>The legs read like checkpoint 2's (the user likes the depth on their edges): Crimson's path-cube and
    /// crossed-leg roles are copied - shadow, edge, seam, grain, softness - and the face colours are RE-HUED to sun-bleached
    /// sand on top and coral on the sides, each keeping Crimson's luminance, so the light / shade steps between the faces stay
    /// exactly as strong. Fog slots (7, 8, 11, 12) stay this level's.</summary>
    static void TurfLegs(AtmosphereLook look)
    {
        var cp2 = AssetDatabase.LoadAssetAtPath<CheckpointProfile>("Assets/Checkpoints/Profiles/CP02_Crimson.asset");
        AtmosphereLook src = cp2 != null ? cp2.look : null;
        if (src == null || src.blockRoles == null || look.blockRoles == null) { Debug.LogWarning("[NewFriend] checkpoint 2's look not found - legs keep their own colours."); return; }
        int stride = AtmosphereLook.BlockStride;
        // top, left (lit side), right (shade side), bottom, shadow tint
        Color[] hue = { H("7CC456"), H("E0905C"), H("A05C6A"), H("3A2A30"), H("4A3040") };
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

    [MenuItem("Tools/Neon Levels/New Friend - materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Nf_Backdrop", "NewFriendCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetColor("_SkyTop", H("1E4A40"));
        bd.SetColor("_SkyMid", H("3E6E5E"));
        bd.SetColor("_Street", H("C07A3A"));
        bd.SetVector("_Calm", new Vector4(0.04f, 0.16f, 0.08f, 0f));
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
        p.displayName = "New Friend";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FFB050");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 20f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP23_NewFriend.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP23_NewFriend");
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
        if (ctl == null) { Debug.LogError("[NewFriend] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = new Color(1.8f, 1.35f, 0.35f, 1f);   // glowing warm gold: clear on the green grass deck
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        var nf = Object.FindFirstObjectByType<NewFriendController>(FindObjectsInactive.Include);
        if (nf == null) nf = new GameObject("NewFriendLevel").AddComponent<NewFriendController>();
        nf.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Nf_Backdrop.mat");
        nf.moteMaterial = AssetDatabase.LoadAssetAtPath<Material>(NeonLevelsBuilder.Root + "/Materials/M_Neon_Flake.mat");
        EditorUtility.SetDirty(nf);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
