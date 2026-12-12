#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds "Smoke Show" (design 20 of the Neon levels, Defs index 19) and wires it into MainScene prop camera 3.15 ONLY, as
/// level 20 right after Ocean Drive (3.12 is never opened):
///   Tools > Neon Levels > Smoke Show > Build + wire 3.15
///   Cars       Textures/SmCars.png = the user's five car posters cut out, every logo painted out (recipe in Textures/Source)
///   Materials  the backdrop (SmBackdrop: speed-burst sky, arena, floor, five rows of cars with live tyre smoke)
///   Look       NeonLevelsBuilder.BuildLook(19); legs = checkpoint 2's shading re-hued to a drift track: asphalt deck, a
///              white wall on the lit side, M navy in the shade (TrackLegs; SmLeg.hlsl dresses them)
///   Grade      punchy M grade: contrast, saturation, cool shadows / warm highlights, a navy vignette, bloom for the lights
///   Profile    CP27_SmokeShow (index 20)
///   Set        CheckpointSet_3_15: appended after Ocean Drive (ChicagoBuilder's refresh calls AppendIn, so it stays)
///   Wiring     3.15's NeonLevelsController.looks[19] + guide colour, the depth cue for level 20, cornerPropSets[19] (none of
///              its own: 3.15's corner obstacles stand the cone towers in the turns), the SmokeShowController, then saves
/// </summary>
public static class SmokeShowBuilder
{
    public const string Root = "Assets/SmokeShowCheckpoint";
    public const int Design = 19;          // NeonLevelsBuilder.Defs index (shader id 20)
    public const int Level = 20;           // in 3.15: after Ocean Drive
    /// <summary>2026-12-11 (user: "remove the last level, the car one, from 3.16 ... store the information, but dont
    /// include in next build ... ocean drive is the last level for now"): BENCHED. AppendIn takes it OUT of a line-up (so
    /// ChicagoBuilder's set refresh keeps it out) and BuildSlim315 leaves its scene object + art out of builds. Assets,
    /// profile CP27_SmokeShow, the scene's SmokeShowController and the looks / cue / leg shader all stay. To bring it back:
    /// false here, then Tools > Neon Levels > Smoke Show > Build + wire 3.15 (and move Benched/Level_20.png +
    /// Benched/Look_L20.asset back to JourneyMenu/Resources/JourneyPostcards and Resources/ShaderWarmup).</summary>
    public static readonly bool Benched = true;
    public const string CarsPath = Root + "/Textures/SmCars.png";
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP27_SmokeShow.asset";

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[SmokeShow] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Smoke Show/Build + wire 3.15")]
    public static void BuildMenu() => Debug.Log("[SmokeShow] " + Build());

    public static string Build()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ChicagoBuilder.Scene315 && scene.isDirty) return "NOT built: the open scene " + scene.path + " has unsaved changes - save it or open 3.15 first.";
        ImportCars();
        BuildMaterials();
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        TrackLegs(look);
        Grade(look);
        var profile = BuildProfile(look);
        var set = AppendInto315(profile);
        AssetDatabase.SaveAssets();
        if (set == null) return "NOT wired: no CheckpointSet_3_15 (build Chicago first).";
        return Wire315(look, set);
    }

    /// <summary>The car atlas: sRGB colour with straight alpha (edges dilated), mipmaps for the far rows (the shader samples
    /// with explicit gradients), clamped, ASTC on the phones.</summary>
    [MenuItem("Tools/Neon Levels/Smoke Show/Re-import the car atlas")]
    public static void ImportCars()
    {
        var ti = AssetImporter.GetAtPath(CarsPath) as TextureImporter;
        if (ti == null) { Debug.LogError("[SmokeShow] " + CarsPath + " missing."); return; }
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = true;
        ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 1;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        foreach (string platform in new[] { "iPhone", "Android" })
        {
            var ps = ti.GetPlatformTextureSettings(platform);
            ps.overridden = true;
            ps.maxTextureSize = 2048;
            ps.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(ps);
        }
        ti.SaveAndReimport();
    }

    [MenuItem("Tools/Neon Levels/Smoke Show/Materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Sm_Backdrop", "SmokeShowCheckpoint/Backdrop");
        if (bd == null) return;
        bd.renderQueue = 2503;
        bd.SetTexture("_CarTex", AssetDatabase.LoadAssetAtPath<Texture2D>(CarsPath));
        AssetDatabase.SaveAssets();
    }

    /// <summary>Checkpoint 2's leg roles (the depth on the edges the user likes), the face colours re-hued to a drift track
    /// keeping Crimson's luminance steps: an asphalt deck, a white wall lit, M navy in shade. No red.</summary>
    static void TrackLegs(AtmosphereLook look)
    {
        var cp2 = AssetDatabase.LoadAssetAtPath<CheckpointProfile>("Assets/Checkpoints/Profiles/CP02_Crimson.asset");
        AtmosphereLook src = cp2 != null ? cp2.look : null;
        if (src == null || src.blockRoles == null || look.blockRoles == null) { Debug.LogWarning("[SmokeShow] checkpoint 2's look not found - legs keep their own colours."); return; }
        int stride = AtmosphereLook.BlockStride;
        // top (asphalt), left (lit side), right (shade side), bottom, shadow tint
        Color[] hue = { H("3E4250"), H("DCE4F0"), H("1C3A78"), H("0E1A3C"), H("1C2450") };   // dark asphalt: white lines + walls carry the leg over the bright smoke
        float[] lumBoost = { 1f, 1.25f, 1f, 1f, 1f };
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
        if (p == null) { Debug.LogWarning("[SmokeShow] the look has no volume profile."); return; }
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
        bloom.threshold.Override(0.92f);
        bloom.intensity.Override(0.45f);
        bloom.scatter.Override(0.6f);
        bloom.tint.Override(H("E8F0FF"));
        var ca = Get<ColorAdjustments>();
        ca.contrast.Override(12f);
        ca.saturation.Override(12f);
        ca.colorFilter.Override(Color.white);
        var split = Get<SplitToning>();
        split.shadows.Override(H("2A3A8A"));
        split.highlights.Override(H("FFF0E0"));
        split.balance.Override(0f);
        var vig = Get<Vignette>();
        vig.color.Override(H("0E1A3C"));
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
        p.designSlot = 0;
        p.displayName = "Smoke Show";
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("81C4FF");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP27_SmokeShow.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP27_SmokeShow");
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

    /// <summary>Puts Smoke Show right after Ocean Drive in a 3.15 line-up (ChicagoBuilder's set refresh calls it too, so it
    /// survives a rebuild from 3.12). True when it is in the list.</summary>
    public static bool AppendIn(List<CheckpointProfile> list, int legsBetweenPortals)
    {
        CheckpointProfile smoke = NeonLevelsBuilder.ProfileOf(Design);
        if (smoke == null) return false;
        list.RemoveAll(x => x == smoke);
        if (Benched) return false;   // benched: left out (see Benched)
        CheckpointProfile ocean = NeonLevelsBuilder.ProfileOf(OceanDriveBuilder.Design);
        int at = ocean != null ? list.IndexOf(ocean) + 1 : 0;
        if (at <= 0) at = list.Count;
        if (at < list.Count && list[at] == null) list[at] = smoke;
        else
        {
            if (at < list.Count) Debug.LogWarning("[SmokeShow] levels follow Ocean Drive in 3.15 - Smoke Show goes in at " + (at + 1) + "; re-number the ones after it.");
            list.Insert(at, smoke);
        }
        smoke.index = at + 1;
        smoke.legIndex = at * legsBetweenPortals;
        EditorUtility.SetDirty(smoke);
        return true;
    }

    static CheckpointSet AppendInto315(CheckpointProfile smoke)
    {
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(ChicagoBuilder.Set315);
        if (set == null || smoke == null) { Debug.LogError("[SmokeShow] CheckpointSet_3_15 or the Smoke Show profile missing."); return null; }
        var list = new List<CheckpointProfile>(set.checkpoints);
        AppendIn(list, set.legsBetweenPortals);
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
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = NeonLevelsBuilder.ClearGuide(Design);
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        int at = set.checkpoints.IndexOf(NeonLevelsBuilder.ProfileOf(Design)) + 1;
        if (at <= 0) at = Level;

        // the depth cue of level 20: the deck's contact / rail colour
        var cues = Object.FindFirstObjectByType<DepthCueController>(FindObjectsInactive.Include);
        if (cues != null && cues.looks != null && cues.looks.Length >= at - 1)
        {
            var list = new List<DepthCueController.CueLook>(cues.looks);
            while (list.Count < at) list.Add(null);
            var cue = SpiceRouteCheckpointBuilder.SpiceCue();
            cue.name = "Neon " + at + " Smoke Show";
            cue.contactColor = H("0E1A3C");
            cue.railColor = H("0E1A3C");
            list[at - 1] = cue;
            cues.looks = list.ToArray();
            EditorUtility.SetDirty(cues);
        }
        // no corner props of its own (the last entry would carry Ocean Drive's palms on): 3.15's corner obstacles stand the
        // cone towers in the turns
        var gen = Object.FindFirstObjectByType<DynamicPathGenerator>(FindObjectsInactive.Include);
        if (gen != null && gen.cornerPropSets != null && gen.cornerPropSets.Length >= at - 1)
        {
            var sets = new List<CornerPropSet>(gen.cornerPropSets);
            while (sets.Count < at) sets.Add(null);
            sets[at - 1] = null;
            gen.cornerPropSets = sets.ToArray();
            EditorUtility.SetDirty(gen);
        }

        var sm = Object.FindFirstObjectByType<SmokeShowController>(FindObjectsInactive.Include);
        if (sm == null) sm = new GameObject("SmokeShowLevel").AddComponent<SmokeShowController>();
        sm.ApplyDefaults();
        sm.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Sm_Backdrop.mat");
        sm.look = look;
        EditorUtility.SetDirty(sm);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "wired into 3.15 as level " + at + " (set " + set.checkpoints.Count + " levels).";
    }
}
#endif
