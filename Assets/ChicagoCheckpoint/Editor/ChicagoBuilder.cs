#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds "Chicago" (design 18 of the Neon levels, Defs index 17) and wires it into MainScene prop camera 3.15 ONLY, as
/// level 14 in place of Neo Edo (3.12 keeps Neo Edo and is never opened):
///   Tools > Neon Levels > Chicago > Build + wire 3.15
///   Materials  the backdrop (ChBackdrop), the blocks below the track (ChProp mode 0)
///   Panorama   ChicagoBaker bakes the city (only when ChCity.png is missing - re-bake with its own menu item)
///   Look       NeonLevelsBuilder.BuildLook(17); legs = checkpoint 2's shading re-hued to the "L": a pale concrete deck,
///              L-green steel on the lit side, deep green-teal in shade (LRailLegs)
///   Grade      a clean comic grade: light bloom, a touch of contrast, warm highlights / teal shadows, a soft vignette
///   Profile    CP25_Chicago (index 14)
///   Set        CheckpointSet_3_15 = CheckpointSet_3_12 with Neo Edo's profile replaced by Chicago's (3.15's own copy,
///              so 3.12's set is untouched); 3.15's director and run controller use it
///   Wiring     3.15's NeonLevelsController.looks[17] + guide colour (looks[7] = null: Neo Edo leaves 3.15's build), the
///              depth cue for level 14, the ChicagoController, the FinaleController switched off (its textures out of the
///              build), then the scene is saved
/// </summary>
public static class ChicagoBuilder
{
    public const string Root = "Assets/ChicagoCheckpoint";
    public const int Design = 17;   // NeonLevelsBuilder.Defs index (shader id 18)
    public const int Level = 14;    // in 3.15: Neo Edo's place
    public const string Scene315 = "Assets/MainScene prop camera 3.15.unity";
    public const string Set315 = Root + "/CheckpointSet_3_15.asset";
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP25_Chicago.asset";

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[Chicago] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Chicago/Build + wire 3.15")]
    public static void BuildMenu() => Debug.Log("[Chicago] " + Build());

    public static string Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != Scene315 && scene.isDirty) return "NOT built: the open scene " + scene.path + " has unsaved changes - save it or open 3.15 first.";
        BuildMaterials();
        string bake = "";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(ChicagoBaker.TexPath) == null) bake = ChicagoBaker.Bake() + "; ";
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        LRailLegs(look);
        Grade(look);
        var profile = BuildProfile(look);
        var set = BuildSet315(profile);
        AssetDatabase.SaveAssets();
        if (set == null) return bake + "NOT wired: no CheckpointSet_3_15.";
        return bake + Wire315(look, set);
    }

    [MenuItem("Tools/Neon Levels/Chicago/Materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Ch_Backdrop", "ChicagoCheckpoint/Backdrop");
        bd.renderQueue = 2503;
        bd.SetVector("_Calm", new Vector4(0.45f, 0.1f, 0.45f, 0f));
        var pr = Mat("M_Ch_Prop", "ChicagoCheckpoint/Prop");
        pr.SetFloat("_Mode", 0f);
        pr.SetFloat("_InkPx", 1.5f);
        pr.SetFloat("_Veil", 0.3f);
        pr.SetFloat("_Haze", 0.85f);
        pr.SetFloat("_FaceScale", 4f);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The legs read like checkpoint 2's (the depth on their edges the user likes): Crimson's roles copied, the
    /// face colours re-hued to the "L" - a pale concrete deck, L-green steel lit, deep green-teal in shade - each keeping
    /// Crimson's luminance, so the light / shade steps stay exactly as strong. Fog slots (7, 8, 11, 12) stay this level's.</summary>
    static void LRailLegs(AtmosphereLook look)
    {
        var cp2 = AssetDatabase.LoadAssetAtPath<CheckpointProfile>("Assets/Checkpoints/Profiles/CP02_Crimson.asset");
        AtmosphereLook src = cp2 != null ? cp2.look : null;
        if (src == null || src.blockRoles == null || look.blockRoles == null) { Debug.LogWarning("[Chicago] checkpoint 2's look not found - legs keep their own colours."); return; }
        int stride = AtmosphereLook.BlockStride;
        // top, left (lit side), right (shade side), bottom, shadow tint
        Color[] hue = { H("E6DCC8"), H("6E9C7C"), H("2C5250"), H("1E2634"), H("2A3A48") };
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
                    float s = lumSrc / lumT * (k == 0 ? 1.15f : 1f);   // the deck a little brighter: it reads first
                    Color c = target * s;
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
        if (p == null) { Debug.LogWarning("[Chicago] the look has no volume profile."); return; }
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
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.3f);
        bloom.scatter.Override(0.6f);
        bloom.tint.Override(H("FFF0D8"));
        var ca = Get<ColorAdjustments>();
        ca.contrast.Override(10f);
        ca.saturation.Override(6f);
        ca.colorFilter.Override(Color.white);
        var split = Get<SplitToning>();
        split.shadows.Override(H("2E6A70"));
        split.highlights.Override(H("FFD8A8"));
        split.balance.Override(0f);
        var vig = Get<Vignette>();
        vig.color.Override(H("1E3038"));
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
        p.displayName = "Chicago";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FFC83C");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP25_Chicago.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP25_Chicago");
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

    /// <summary>3.15's own set: 3.12's, Neo Edo's slot given to Chicago (re-run after 3.12's line-up changes).</summary>
    [MenuItem("Tools/Neon Levels/Chicago/Refresh CheckpointSet_3_15 from 3.12")]
    public static void RefreshSetMenu() => Debug.Log("[Chicago] set: " + (BuildSet315(NeonLevelsBuilder.ProfileOf(Design)) != null ? Set315 : "failed"));

    static CheckpointSet BuildSet315(CheckpointProfile chicago)
    {
        var src = AssetDatabase.LoadAssetAtPath<CheckpointSet>(NeonLevelsBuilder.Set312);
        if (src == null || chicago == null) { Debug.LogError("[Chicago] CheckpointSet_3_12 or the Chicago profile missing."); return null; }
        CheckpointProfile neoEdo = NeonLevelsBuilder.ProfileOf(7);
        var list = new List<CheckpointProfile>(src.checkpoints);
        int at = neoEdo != null ? list.IndexOf(neoEdo) : -1;
        if (at < 0) at = Level - 1;
        while (list.Count <= at) list.Add(null);
        list[at] = chicago;
        chicago.index = at + 1;
        chicago.legIndex = at * src.legsBetweenPortals;
        EditorUtility.SetDirty(chicago);

        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(Set315);
        if (set == null)
        {
            set = Object.Instantiate(src);
            AssetDatabase.CreateAsset(set, Set315);
        }
        else EditorUtility.CopySerialized(src, set);
        set.name = "CheckpointSet_3_15";
        VegasBuilder.SwapIn(list, src.legsBetweenPortals);   // Las Vegas keeps New Friend's slot in 3.15
        SmokeShowBuilder.AppendIn(list, src.legsBetweenPortals);   // Smoke Show: level 20, after Ocean Drive (3.15 only)
        ToyKingdomBuilder.InsertIn(list, src.legsBetweenPortals);  // Toy Kingdom: the LAST index on disk, played after Crimson (StartLevelAB)
        set.checkpoints = list;
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        return set;
    }

    static string Wire315(AtmosphereLook look, CheckpointSet set)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != Scene315) scene = EditorSceneManager.OpenScene(Scene315, OpenSceneMode.Single);

        var dir = Object.FindFirstObjectByType<LookTransitionDirector>(FindObjectsInactive.Include);
        if (dir != null) { dir.checkpoints = set; EditorUtility.SetDirty(dir); }
        var crc = Object.FindFirstObjectByType<CheckpointRunController>(FindObjectsInactive.Include);
        if (crc != null) { crc.checkpoints = set; EditorUtility.SetDirty(crc); }

        var ctl = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        if (ctl == null) return "NOT wired: no NeonLevelsController in 3.15.";
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        looks[7] = null;                       // Neo Edo is not a 3.15 level: its look (and art) leave the build
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = NeonLevelsBuilder.ClearGuide(Design);
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        // the depth cue of level 14: the deck's contact / rail colour
        var cues = Object.FindFirstObjectByType<DepthCueController>(FindObjectsInactive.Include);
        if (cues != null && cues.looks != null && cues.looks.Length >= Level)
        {
            var cue = SpiceRouteCheckpointBuilder.SpiceCue();
            cue.name = "Neon " + Level + " Chicago";
            cue.contactColor = H("1E2634");
            cue.railColor = H("1E2634");
            cues.looks[Level - 1] = cue;
            EditorUtility.SetDirty(cues);
        }
        // no corner props of its own yet (3.15's corner obstacles stand the level's obstacle in the turns)
        var gen = Object.FindFirstObjectByType<DynamicPathGenerator>(FindObjectsInactive.Include);
        if (gen != null && gen.cornerPropSets != null && gen.cornerPropSets.Length >= Level)
        {
            gen.cornerPropSets[Level - 1] = AssetDatabase.LoadAssetAtPath<CornerPropSet>(Root + "/Props/CornerProps_ChMaples.asset");
            EditorUtility.SetDirty(gen);
        }

        // Neo Edo is out of 3.15: its finale controller is removed (3.12 keeps its own), and its object too when that held
        // nothing else
        var fin = Object.FindFirstObjectByType<FinaleController>(FindObjectsInactive.Include);
        if (fin != null)
        {
            GameObject fo = fin.gameObject;
            Object.DestroyImmediate(fin);
            if (fo.transform.childCount == 0 && fo.GetComponents<Component>().Length == 1) Object.DestroyImmediate(fo);
        }

        var ch = Object.FindFirstObjectByType<ChicagoController>(FindObjectsInactive.Include);
        if (ch == null) ch = new GameObject("ChicagoLevel").AddComponent<ChicagoController>();
        ch.ApplyDefaults();
        ch.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Ch_Backdrop.mat");
        ch.propMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Ch_Prop.mat");
        ch.city = AssetDatabase.LoadAssetAtPath<Texture2D>(ChicagoBaker.TexPath);
        ch.look = look;
        EditorUtility.SetDirty(ch);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "wired into 3.15 as level " + Level + " (set " + set.checkpoints.Count + " levels, Neo Edo out of 3.15).";
    }
}
#endif
