#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds "Las Vegas Grand Prix" (design 19 of the Neon levels, Defs index 18) and wires it into MainScene prop camera 3.15
/// ONLY, as level 18 in place of New Friend (3.12 keeps New Friend and is never opened):
///   Tools > Neon Levels > Las Vegas > Build + wire 3.15
///   Materials  the backdrop (VgBackdrop), the casino blocks below the track (VgProp mode 0)
///   Panorama   VegasBaker bakes the Strip (only when VgCity.png is missing - re-bake with its own menu item)
///   Look       NeonLevelsBuilder.BuildLook(18); legs = checkpoint 2's shading re-hued to a street circuit: dark asphalt
///              deck, barrier white on the lit side, night blue in shade (CircuitLegs)
///   Grade      a punchy neon grade: more bloom (the lights), contrast, warm highlights / violet shadows, a soft vignette
///   Profile    CP26_Vegas (index 18)
///   Set        CheckpointSet_3_15: New Friend's profile replaced by this one (ChicagoBuilder's refresh keeps the swap)
///   Wiring     3.15's NeonLevelsController.looks[18] + guide colour (looks[15] = null: New Friend leaves 3.15's build), the
///              depth cue for level 18, the VegasController, the NewFriendController removed, then the scene is saved
/// </summary>
public static class VegasBuilder
{
    public const string Root = "Assets/VegasCheckpoint";
    public const int Design = 18;          // NeonLevelsBuilder.Defs index (shader id 19)
    public const int Level = 18;           // in 3.15: New Friend's place
    public const int Replaces = 15;        // New Friend's design
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP26_Vegas.asset";

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[Vegas] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Las Vegas/Build + wire 3.15")]
    public static void BuildMenu() => Debug.Log("[Vegas] " + Build());

    public static string Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ChicagoBuilder.Scene315 && scene.isDirty) return "NOT built: the open scene " + scene.path + " has unsaved changes - save it or open 3.15 first.";
        BuildMaterials();
        string bake = "";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(VegasBaker.TexPath) == null || AssetDatabase.LoadAssetAtPath<Texture2D>(VegasBaker.LightsPath) == null)
            bake = VegasBaker.Bake() + "; ";
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        CircuitLegs(look);
        Grade(look);
        var profile = BuildProfile(look);
        var set = SwapInto315(profile);
        AssetDatabase.SaveAssets();
        if (set == null) return bake + "NOT wired: no CheckpointSet_3_15 (build Chicago first).";
        return bake + Wire315(look, set);
    }

    [MenuItem("Tools/Neon Levels/Las Vegas/Materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Vg_Backdrop", "VegasCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetVector("_Calm", new Vector4(0.42f, 0.08f, 0.45f, 0f));
        var pr = Mat("M_Vg_Prop", "VegasCheckpoint/Prop");
        pr.SetFloat("_Mode", 0f);
        pr.SetFloat("_InkPx", 1.5f);
        pr.SetFloat("_Veil", 0.3f);
        pr.SetFloat("_Haze", 0.85f);
        pr.SetFloat("_FaceScale", 4f);
        AssetDatabase.SaveAssets();
    }

    /// <summary>Checkpoint 2's leg roles (the depth on the edges the user likes), the face colours re-hued to a street circuit
    /// keeping Crimson's luminance steps: an asphalt deck, a white barrier lit, night blue in shade.</summary>
    static void CircuitLegs(AtmosphereLook look)
    {
        var cp2 = AssetDatabase.LoadAssetAtPath<CheckpointProfile>("Assets/Checkpoints/Profiles/CP02_Crimson.asset");
        AtmosphereLook src = cp2 != null ? cp2.look : null;
        if (src == null || src.blockRoles == null || look.blockRoles == null) { Debug.LogWarning("[Vegas] checkpoint 2's look not found - legs keep their own colours."); return; }
        int stride = AtmosphereLook.BlockStride;
        // top (asphalt), left (lit side), right (shade side), bottom, shadow tint
        Color[] hue = { H("4A4C58"), H("C8D0E0"), H("2A3A6E"), H("161A2A"), H("2A2A48") };
        float[] lumBoost = { 0.9f, 1.25f, 1f, 1f, 1f };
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
                    Color c = target * (lumSrc / lumT * lumBoost[k]);
                    float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                    if (mx > 1f) c /= mx;
                    v = new Vector4(c.r, c.g, c.b, v.w);
                }
                look.blockRoles[i] = v;
            }
        EditorUtility.SetDirty(look);
    }

    static void Grade(AtmosphereLook look)
    {
        VolumeProfile p = look.volumeProfile;
        if (p == null) { Debug.LogWarning("[Vegas] the look has no volume profile."); return; }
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
        bloom.threshold.Override(0.9f);
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.65f);
        bloom.tint.Override(H("FFE8D0"));
        var ca = Get<ColorAdjustments>();
        ca.contrast.Override(12f);
        ca.saturation.Override(10f);
        ca.colorFilter.Override(Color.white);
        var split = Get<SplitToning>();
        split.shadows.Override(H("4A3A8A"));
        split.highlights.Override(H("FFD8A8"));
        split.balance.Override(0f);
        var vig = Get<Vignette>();
        vig.color.Override(H("1A1430"));
        vig.intensity.Override(0.2f);
        vig.smoothness.Override(0.5f);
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
        p.displayName = "Las Vegas";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FFD43C");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP26_Vegas.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP26_Vegas");
            MenuParticles.Configure(mgo.AddComponent<ParticleSystem>(), MenuParticles.ColorFor(look), AssetDatabase.LoadAssetAtPath<Material>("Assets/Checkpoints/Menu/M_MenuMote.mat"));
            PrefabUtility.SaveAsPrefabAsset(mgo, motes);
            Object.DestroyImmediate(mgo);
        }
        p.ambientParticlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(motes);
        if (look != null)
        {
            look.faceColor = NeonLevelsBuilder.ClearFace(Design);
            look.faceSwitchColor = NeonLevelsBuilder.ClearFaceSwitch(Design);
            EditorUtility.SetDirty(look);
        }
        EditorUtility.SetDirty(p);
        return p;
    }

    /// <summary>Puts Las Vegas in New Friend's slot of a 3.15 line-up (ChicagoBuilder's set refresh calls it too, so the swap
    /// survives a rebuild from 3.12). True when the list changed.</summary>
    public static bool SwapIn(List<CheckpointProfile> list, int legsBetweenPortals)
    {
        CheckpointProfile vegas = NeonLevelsBuilder.ProfileOf(Design);
        if (vegas == null) return false;
        CheckpointProfile friend = NeonLevelsBuilder.ProfileOf(Replaces);
        int at = list.IndexOf(vegas);
        if (at < 0) at = friend != null ? list.IndexOf(friend) : -1;
        if (at < 0) at = Level - 1;
        while (list.Count <= at) list.Add(null);
        list[at] = vegas;
        vegas.index = at + 1;
        vegas.legIndex = at * legsBetweenPortals;
        EditorUtility.SetDirty(vegas);
        return true;
    }

    static CheckpointSet SwapInto315(CheckpointProfile vegas)
    {
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(ChicagoBuilder.Set315);
        if (set == null || vegas == null) { Debug.LogError("[Vegas] CheckpointSet_3_15 or the Vegas profile missing."); return null; }
        var list = new List<CheckpointProfile>(set.checkpoints);
        SwapIn(list, set.legsBetweenPortals);
        set.checkpoints = list;
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        return set;
    }

    static string Wire315(AtmosphereLook look, CheckpointSet set)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ChicagoBuilder.Scene315) scene = EditorSceneManager.OpenScene(ChicagoBuilder.Scene315, OpenSceneMode.Single);

        var dir = Object.FindFirstObjectByType<LookTransitionDirector>(FindObjectsInactive.Include);
        if (dir != null) { dir.checkpoints = set; EditorUtility.SetDirty(dir); }
        var crc = Object.FindFirstObjectByType<CheckpointRunController>(FindObjectsInactive.Include);
        if (crc != null) { crc.checkpoints = set; EditorUtility.SetDirty(crc); }

        var ctl = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        if (ctl == null) return "NOT wired: no NeonLevelsController in 3.15.";
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        looks[Replaces] = null;                // New Friend is not a 3.15 level: its look (and art) leave the build
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = NeonLevelsBuilder.ClearGuide(Design);
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        // the depth cue of level 18: the deck's contact / rail colour
        var cues = Object.FindFirstObjectByType<DepthCueController>(FindObjectsInactive.Include);
        if (cues != null && cues.looks != null && cues.looks.Length >= Level)
        {
            var cue = SpiceRouteCheckpointBuilder.SpiceCue();
            cue.name = "Neon " + Level + " Las Vegas";
            cue.contactColor = H("161A2A");
            cue.railColor = H("161A2A");
            cues.looks[Level - 1] = cue;
            EditorUtility.SetDirty(cues);
        }

        // New Friend is out of 3.15: its controller is removed (3.12 keeps its own), and its object too when that held nothing else
        foreach (var nf in Object.FindObjectsByType<NewFriendController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            GameObject fo = nf.gameObject;
            Object.DestroyImmediate(nf);
            if (fo.transform.childCount == 0 && fo.GetComponents<Component>().Length == 1) Object.DestroyImmediate(fo);
        }

        var vg = Object.FindFirstObjectByType<VegasController>(FindObjectsInactive.Include);
        if (vg == null) vg = new GameObject("VegasLevel").AddComponent<VegasController>();
        vg.ApplyDefaults();
        vg.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Vg_Backdrop.mat");
        vg.propMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Vg_Prop.mat");
        vg.city = AssetDatabase.LoadAssetAtPath<Texture2D>(VegasBaker.TexPath);
        vg.lights = AssetDatabase.LoadAssetAtPath<Texture2D>(VegasBaker.LightsPath);
        vg.look = look;
        EditorUtility.SetDirty(vg);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "wired into 3.15 as level " + Level + " (set " + set.checkpoints.Count + " levels, New Friend out of 3.15).";
    }
}
#endif
