#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds level 16 of MainScene prop camera 3.12 - the grand finale "Neo Edo" (design 8 of the Neon levels, re-runnable):
///   Tools > Neon Levels > Build Finale (16)
/// Textures (the three posters + the kanji atlas), the backdrop material, the look / post / leg materials (through
/// NeonLevelsBuilder.BuildLook), the profile CP16_NeoEdo appended to CheckpointSet_3_12, and the 3.12 wiring:
/// NeonLevelsController.looks[7], guide colour, depth cue, corner props (none), the FinaleController, and the difficulty
/// (sameDifficultyAs 16 -> 10 on the 3.12 profile). Levels 11-15 are not touched.
/// </summary>
public static class FinaleBuilder
{
    public const string Root = "Assets/FinaleCheckpoint";
    const int Design = 7;           // NeonLevelsBuilder.Defs index (shader id 8)
    // The level number follows the set (it was 16 before Offworld was cut): an existing profile keeps its index.
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP16_NeoEdo.asset";
    static int Level => NeonLevelsBuilder.LevelOf(Design) > 0 ? NeonLevelsBuilder.LevelOf(Design) : 15;   // the last of NeonLevelsBuilder.Lineup
    const string Difficulty312 = "Assets/Difficulty/Scene3_12_CheckpointDifficulty.asset";

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    [MenuItem("Tools/Neon Levels/Build Finale (16)")]
    public static void Build()
    {
        string tex = Root + "/Textures/";
        var idol = Poster(tex + "Idol.jpg");
        var tengu = Poster(tex + "Tengu.jpg");
        var oni = Poster(tex + "Oni.jpg");
        var kanji = Kanji(tex + "FinaleKanji.png");

        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string mp = Root + "/Materials/M_Finale_Backdrop.mat";
        var bd = AssetDatabase.LoadAssetAtPath<Material>(mp);
        Shader bs = Shader.Find("FinaleCheckpoint/Backdrop");
        if (bd == null) { bd = new Material(bs); AssetDatabase.CreateAsset(bd, mp); }
        bd.shader = bs;
        bd.renderQueue = 2503;
        bd.SetTexture("_TexIdol", idol);
        bd.SetTexture("_TexTengu", tengu);
        bd.SetTexture("_TexOni", oni);
        bd.SetColor("_Fill1", new Color32(255, 135, 4, 255));
        bd.SetColor("_Fill2", new Color32(226, 209, 171, 255));
        EditorUtility.SetDirty(bd);

        // look, post, leg / player / obstacle / sky materials - the same recipe as levels 11-15
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        var profile = BuildProfile(look);
        AddToSet(profile);
        SetDifficulty();
        AssetDatabase.SaveAssets();
        Wire(bd, kanji, look);
        Debug.Log("[Finale] level 16 'Neo Edo' built and wired into 3.12 (difficulty = level 10).");
    }

    static Texture2D Poster(string path)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.mipmapEnabled = true;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D Kanji(string path)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.SingleChannel;
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
        ti.SetTextureSettings(s);
        ti.sRGBTexture = false;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Trilinear;
        ti.maxTextureSize = 1024;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static CheckpointProfile BuildProfile(AtmosphereLook look)
    {
        var set310 = AssetDatabase.LoadAssetAtPath<CheckpointSet>(FlowerCheckpointBuilder.Set310);
        int L = set310.legsBetweenPortals;
        string path = ProfileFile;
        var p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(path);
        if (p == null)
        {
            AssetDatabase.CopyAsset(NeonLevelsBuilder.SpiceRoot + "/Profiles/CP10_SpiceRoute_3_10.asset", path);
            p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(path);
        }
        p.index = Level;
        p.legIndex = (Level - 1) * L;
        p.displayName = "Neo Edo";
        p.look = look;
        p.label = "GRAND FINALE";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("FFC83C");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, -60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP16_NeoEdo.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP16_NeoEdo");
            MenuParticles.Configure(mgo.AddComponent<ParticleSystem>(), MenuParticles.ColorFor(look), AssetDatabase.LoadAssetAtPath<Material>("Assets/Checkpoints/Menu/M_MenuMote.mat"));
            PrefabUtility.SaveAsPrefabAsset(mgo, motes);
            Object.DestroyImmediate(mgo);
        }
        p.ambientParticlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(motes);
        EditorUtility.SetDirty(p);
        return p;
    }

    static void AddToSet(CheckpointProfile p)
    {
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(NeonLevelsBuilder.Set312);
        set.checkpoints.RemoveAll(c => c == null || (c.index == Level && c != p));
        if (!set.checkpoints.Contains(p)) set.checkpoints.Add(p);
        set.checkpoints.Sort((a, b) => a.index.CompareTo(b.index));
        EditorUtility.SetDirty(set);
    }

    static void SetDifficulty()
    {
        var prof = AssetDatabase.LoadAssetAtPath<Scene310DifficultyProfile>(Difficulty312);
        if (prof == null) { Debug.LogWarning("[Finale] 3.12 difficulty profile not found: " + Difficulty312); return; }
        var list = new List<Vector2Int>(prof.sameDifficultyAs ?? new Vector2Int[0]);
        list.RemoveAll(v => v.x == Level);
        list.Add(new Vector2Int(Level, 10));
        prof.sameDifficultyAs = list.ToArray();
        EditorUtility.SetDirty(prof);
    }

    static void Wire(Material bd, Texture2D kanji, AtmosphereLook look)
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != NeonLevelsBuilder.Scene312) scene = EditorSceneManager.OpenScene(NeonLevelsBuilder.Scene312, OpenSceneMode.Single);

        var ctl = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        if (ctl == null) { Debug.LogError("[Finale] no NeonLevelsController in 3.12 - run Tools > Neon Levels > Wire 3.12 first."); return; }
        var looks = new List<AtmosphereLook>(ctl.looks ?? new AtmosphereLook[0]);
        while (looks.Count < Design + 1) looks.Add(null);
        looks[Design] = look;
        ctl.looks = looks.ToArray();
        var guides = new List<Color>(ctl.guideColors ?? new Color[0]);
        while (guides.Count < Design + 1) guides.Add(Color.white);
        guides[Design] = new Color(1f, 0.96f, 0.86f, 0.9f);
        ctl.guideColors = guides.ToArray();
        EditorUtility.SetDirty(ctl);

        // depth cue + corner props: one entry per level, index 15 = level 16
        var cues = Object.FindFirstObjectByType<DepthCueController>(FindObjectsInactive.Include);
        if (cues != null && cues.looks != null && cues.looks.Length > 0)
        {
            var list = new List<DepthCueController.CueLook>(cues.looks);
            while (list.Count < Level) list.Add(list[list.Count - 1]);
            var cue = SpiceRouteCheckpointBuilder.SpiceCue();
            cue.name = "Neon " + Level + " Neo Edo";
            cue.contactColor = H("140C10");
            cue.railColor = H("140C10");
            list[Level - 1] = cue;
            cues.looks = list.ToArray();
            EditorUtility.SetDirty(cues);
        }
        var gen = Object.FindFirstObjectByType<DynamicPathGenerator>(FindObjectsInactive.Include);
        if (gen != null && gen.cornerPropSets != null && gen.cornerPropSets.Length > 0 && gen.cornerPropSets.Length < Level)
        {
            var sets = new CornerPropSet[Level];
            for (int i = 0; i < sets.Length; i++) sets[i] = i < gen.cornerPropSets.Length ? gen.cornerPropSets[i] : null;
            gen.cornerPropSets = sets;
            EditorUtility.SetDirty(gen);
        }

        var fin = Object.FindFirstObjectByType<FinaleController>(FindObjectsInactive.Include);
        if (fin == null) fin = new GameObject("FinaleLevel").AddComponent<FinaleController>();
        fin.backdropMaterial = bd;
        fin.kanji = kanji;
        fin.finalePortal = Level - 1;
        EditorUtility.SetDirty(fin);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
#endif
