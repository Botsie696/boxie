#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds "Block Rain" (design 22 of the Neon levels, Defs index 21) and wires it into MainScene prop camera 3.15 AND 3.16
/// (the build's game scene; 3.15 is wired, then copied over 3.16), the way ToyKingdomBuilder does:
///   Tools > Neon Levels > Block Rain > Build + wire 3.15 + 3.16
///   Materials  M_Br_Backdrop (twilight sky, falling pieces, the giant game far away, block hills), M_Br_Prop
///   Look       NeonLevelsBuilder.BuildLook(21); legs = checkpoint 2's shading steps on neutral faces (BrLeg.hlsl paints the
///              fitted jewel pieces, bevelled blocks and gold corner blocks)
///   Grade      twilight: violet shadows, warm highlights, a little bloom for the glowing pieces, a deep indigo vignette
///   Profile    CP29_BlockRain (designSlot 22: its own cue / corner / HUD / stage tables)
///   Set        CheckpointSet_3_15: APPENDED as the last index, after Toy Kingdom (InsertIn; ToyKingdomBuilder.InsertIn and
///              ChicagoBuilder's refresh keep it last). It PLAYS right after The Mooooo in every start group
///              (StartLevelAB.Insert2Name): A level 14. Difficulty by position.
///   Wiring     NeonLevelsController.looks[21] + guide colour, the depth cue of slot 22, cornerPropSets[21] (none: 3.15's corner
///              obstacles stand the block columns in the turns), the BlockRainController, then saves
/// After it: the postcard (Tools > Journey Menu > Bake -> Level_21.png), the warm-up recording (Look_L21), the Android
/// leg-split pairs, GameAssetPreload.
/// </summary>
public static class BlockRainBuilder
{
    public const string Root = "Assets/BlockRainCheckpoint";
    public const int Design = 21;          // NeonLevelsBuilder.Defs index (shader id 22 = BlockRainController.Design)
    public const int Slot = 22;            // its designSlot: the per-level tables it reads
    const string ProfileFile = NeonLevelsBuilder.Root + "/Profiles/CP29_BlockRain.asset";

    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

    static Material Mat(string name, string shader)
    {
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        string p = Root + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        Shader sh = Shader.Find(shader);
        if (sh == null) { Debug.LogError("[BlockRain] shader not found: " + shader); return null; }
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
        m.shader = sh;
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Neon Levels/Block Rain/Build + wire 3.15 + 3.16")]
    public static void BuildMenu() => Debug.Log("[BlockRain] " + Build());

    public static string Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "NOT built: stop Play first.";
        var active = EditorSceneManager.GetActiveScene();
        string back = active.path;
        if (active.isDirty) return "NOT built: the open scene " + active.path + " has unsaved changes - save it first.";
        BuildMaterials();
        var look = NeonLevelsBuilder.BuildLook(Design, Shader.Find("PropLooks/FlatFaceBlock"), NeonLevelsBuilder.SpiceRoot + "/Materials/");
        TrackLegs(look);
        Grade(look);
        var profile = BuildProfile(look);
        var set = InsertInto315(profile);
        AssetDatabase.SaveAssets();
        if (set == null) return "NOT wired: no CheckpointSet_3_15 (build Chicago first).";
        string r = Wire(look, set);
        if (!string.IsNullOrEmpty(back) && back != ChicagoBuilder.Scene315 && File.Exists(back))
            EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
        return r;
    }

    [MenuItem("Tools/Neon Levels/Block Rain/Materials only")]
    public static void BuildMaterials()
    {
        var bd = Mat("M_Br_Backdrop", "BlockRainCheckpoint/Backdrop");
        if (bd != null) bd.renderQueue = 2503;
        Mat("M_Br_Prop", "BlockRainCheckpoint/Prop");
        AssetDatabase.SaveAssets();
    }

    /// <summary>Checkpoint 2's leg roles on neutral, slightly violet faces: BrLeg paints the colours, the look only gives the
    /// light steps (lit side bright, shade side a cool lilac, bottom deep indigo).</summary>
    static void TrackLegs(AtmosphereLook look)
    {
        var cp2 = AssetDatabase.LoadAssetAtPath<CheckpointProfile>("Assets/Checkpoints/Profiles/CP02_Crimson.asset");
        AtmosphereLook src = cp2 != null ? cp2.look : null;
        if (src == null || src.blockRoles == null || look.blockRoles == null) { Debug.LogWarning("[BlockRain] checkpoint 2's look not found - legs keep their own colours."); return; }
        int stride = AtmosphereLook.BlockStride;
        // top, left (lit side), right (shade side), bottom, shadow tint
        Color[] hue = { H("F4F0FA"), H("ECE6F4"), H("B2B0D2"), H("4E4878"), H("8A86B0") };
        float[] lumBoost = { 1.1f, 1.15f, 1f, 1f, 1f };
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
        if (p == null) { Debug.LogWarning("[BlockRain] the look has no volume profile."); return; }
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
        bloom.threshold.Override(1.0f);
        bloom.intensity.Override(0.3f);
        bloom.scatter.Override(0.6f);
        bloom.tint.Override(H("FFF0F6"));
        var ca = Get<ColorAdjustments>();
        ca.contrast.Override(8f);
        ca.saturation.Override(14f);
        ca.colorFilter.Override(Color.white);
        var split = Get<SplitToning>();
        split.shadows.Override(H("5A3EAA"));
        split.highlights.Override(H("FFE8D8"));
        split.balance.Override(0f);
        var vig = Get<Vignette>();
        vig.color.Override(H("1A164E"));
        vig.intensity.Override(0.16f);
        vig.smoothness.Override(0.5f);
        EditorUtility.SetDirty(p);
    }

    static CheckpointProfile BuildProfile(AtmosphereLook look)
    {
        var set310 = AssetDatabase.LoadAssetAtPath<CheckpointSet>(FlowerCheckpointBuilder.Set310);
        int L = set310 != null ? set310.legsBetweenPortals : 50;
        var p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(ProfileFile);
        if (p == null)
        {
            AssetDatabase.CopyAsset(NeonLevelsBuilder.SpiceRoot + "/Profiles/CP10_SpiceRoute_3_10.asset", ProfileFile);
            p = AssetDatabase.LoadAssetAtPath<CheckpointProfile>(ProfileFile);
        }
        p.index = 21;
        p.legIndex = 20 * L;
        p.designSlot = Slot;
        p.displayName = StartLevelAB.Insert2Name;
        p.look = look;
        p.label = "";
        p.keepObstacle = false;
        p.takePlankColor = true;
        p.lockedTeaseColor = H("34DCD2");
        p.menuCamera = new MenuCameraPreset { motion = MenuShotMotion.HighOrbit, positionOffset = new Vector3(0f, 13f, -15f), angles = new Vector2(35f, 60f), fov = 42f, motionSpeed = 0.03f, motionAmplitude = 35f };
        string motes = "Assets/Checkpoints/Particles/Motes_CP29_BlockRain.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(motes) == null)
        {
            var mgo = new GameObject("Motes_CP29_BlockRain");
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

    /// <summary>Puts Block Rain at the END of a 3.15 line-up (after Toy Kingdom): no other level's index, look table or art
    /// file moves. StartLevelAB plays it right after The Mooooo. ToyKingdomBuilder.InsertIn calls it after placing Toy
    /// Kingdom, so the two keep their order (Toy Kingdom 20, Block Rain 21) whichever builder runs.</summary>
    public static bool InsertIn(List<CheckpointProfile> list, int legsBetweenPortals)
    {
        CheckpointProfile br = NeonLevelsBuilder.ProfileOf(Design);
        if (br == null) return false;
        list.RemoveAll(x => x == br);
        while (list.Count > 0 && list[list.Count - 1] == null) list.RemoveAt(list.Count - 1);
        list.Add(br);
        br.index = list.Count;
        br.legIndex = (list.Count - 1) * legsBetweenPortals;
        br.designSlot = Slot;
        EditorUtility.SetDirty(br);
        return true;
    }

    static CheckpointSet InsertInto315(CheckpointProfile br)
    {
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(ChicagoBuilder.Set315);
        if (set == null || br == null) { Debug.LogError("[BlockRain] CheckpointSet_3_15 or the Block Rain profile missing."); return null; }
        var list = new List<CheckpointProfile>(set.checkpoints);
        InsertIn(list, set.legsBetweenPortals);
        set.checkpoints = list;
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        return set;
    }

    static string Wire(AtmosphereLook look, CheckpointSet set)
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

        // the per-level tables, at its design slot (22): the depth cue (a deep indigo contact line under the jewel blocks) and
        // no corner props of its own (3.15's corner obstacles stand the block columns in the turns)
        var cues = Object.FindFirstObjectByType<DepthCueController>(FindObjectsInactive.Include);
        if (cues != null && cues.looks != null)
        {
            var list = new List<DepthCueController.CueLook>(cues.looks);
            while (list.Count < Slot) list.Add(null);
            var cue = SpiceRouteCheckpointBuilder.SpiceCue();
            cue.name = "Neon " + Slot + " Block Rain";
            cue.contactColor = H("1A164E");
            cue.railColor = H("1A164E");
            list[Slot - 1] = cue;
            cues.looks = list.ToArray();
            EditorUtility.SetDirty(cues);
        }
        var gen = Object.FindFirstObjectByType<DynamicPathGenerator>(FindObjectsInactive.Include);
        if (gen != null && gen.cornerPropSets != null)
        {
            var sets = new List<CornerPropSet>(gen.cornerPropSets);
            while (sets.Count < Slot) sets.Add(null);
            sets[Slot - 1] = null;
            gen.cornerPropSets = sets.ToArray();
            EditorUtility.SetDirty(gen);
        }

        var br = Object.FindFirstObjectByType<BlockRainController>(FindObjectsInactive.Include);
        if (br == null) br = new GameObject("BlockRainLevel").AddComponent<BlockRainController>();
        br.ApplyDefaults();
        br.backdropMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Br_Backdrop.mat");
        br.propMaterial = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/M_Br_Prop.mat");
        br.look = look;
        EditorUtility.SetDirty(br);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string copied = CopyTo316();
        int at = set.checkpoints.IndexOf(NeonLevelsBuilder.ProfileOf(Design)) + 1;
        return "wired into 3.15 (disk index " + at + " of " + set.checkpoints.Count + ", plays after The Mooooo); 3.16: " + copied;
    }

    /// <summary>Copies the wired 3.15 scene over 3.16 (its .meta and GUID stay). Refused when 3.16 has changes of its own.</summary>
    static string CopyTo316()
    {
        string a = Path.GetFullPath(ChicagoBuilder.Scene315), b = Path.GetFullPath(ToyKingdomBuilder.Scene316);
        if (!File.Exists(b)) return "missing";
        var open316 = EditorSceneManager.GetSceneByPath(ToyKingdomBuilder.Scene316);
        if (open316.IsValid() && open316.isDirty) return "NOT copied: 3.16 is open with unsaved changes.";
        File.Copy(a, b, true);
        AssetDatabase.ImportAsset(ToyKingdomBuilder.Scene316, ImportAssetOptions.ForceUpdate);
        return "copied from 3.15";
    }

    /// <summary>Its look is in the scene's tables, its controller is wired, and the set carries it last (for checks).</summary>
    [MenuItem("Tools/Neon Levels/Block Rain/Check wiring")]
    public static void Check()
    {
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(ChicagoBuilder.Set315);
        var p = NeonLevelsBuilder.ProfileOf(Design);
        string s = "set " + (set != null ? set.Count + " levels" : "missing") + ", profile " + (p != null ? p.name + " index " + p.index + " slot " + p.designSlot : "missing");
        if (set != null)
        {
            StartLevelAB.NoteInsert(set);
            s += ", last = " + (set.Count > 0 && set.checkpoints[set.Count - 1] != null ? set.checkpoints[set.Count - 1].displayName : "-")
                 + ", inserted at " + StartLevelAB.InsertedAt(StartLevelAB.Insert2Name) + ", A plays it at level ";
            int pos = -1;
            for (int k = 1; k <= set.Count; k++) if (StartLevelAB.OriginalAt('A', k) == StartLevelAB.InsertedAt(StartLevelAB.Insert2Name)) { pos = k; break; }
            s += pos;
        }
        var br = Object.FindFirstObjectByType<BlockRainController>(FindObjectsInactive.Include);
        s += ", scene controller " + (br != null ? "yes" : "no");
        var ctl = Object.FindFirstObjectByType<NeonLevelsController>(FindObjectsInactive.Include);
        s += ", looks[21] " + (ctl != null && ctl.looks != null && ctl.looks.Length > Design && ctl.looks[Design] != null ? ctl.looks[Design].name : "-");
        Debug.Log("[BlockRain] " + s);
    }
}
#endif
