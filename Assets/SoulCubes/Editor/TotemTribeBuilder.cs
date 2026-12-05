using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Soul Cubes > Build Tribe: five high-end box totems in the Heech style (2026-12-04). Each is a 1 x 1 x 1 carved
/// cube on a plinth, with its own generated albedo + normal maps (a carved border, motifs in the corners and bands, inlay,
/// enamel paint, pits), a sculpted face, painted face marks and a crown that sways:
///   Duo    - jade stone, a cyclops face on BOTH side walls (two-faced), white tribal marks, feather headdress, gold band
///   Jinx   - lacquered coral, two-eyed faces on both side walls, glowing cyan lightning marks, a magenta mohawk crest
///   Solara - sunflower-gold Aztec sun totem, a crown of gold and orange sun rays, turquoise inlay, red sun marks
///   Glacio - ice-blue frost totem, a cluster of ice crystals, snowflake glyphs, frost freckles
///   Bloom  - mint garden totem, leaf hair with three swaying flowers, vine carvings, pink blush
/// They are SoulCharacters, so they behave like Heech: blinks, gaze down the leg, moods, squash, swaying hair. The one-face
/// cubes hop their face to the side the camera sees; the two-faced ones keep a face on each side wall (SoulTwinFace copies
/// the animated face onto its mirror twin).
/// Output: Assets/Characters/Prefabs/Soul_&lt;Name&gt;.prefab, assets under Assets/SoulCubes/Tribe/&lt;Name&gt;, skins
/// Assets/SoulCubes/Skins/Skin_soul_&lt;id&gt;.asset placed in the shop by price (ShopLineup). Re-runnable.
/// </summary>
public static class TotemTribeBuilder
{
    const string Root = "Assets/SoulCubes/Tribe";
    const string PrefabDir = "Assets/Characters/Prefabs";
    const string SkinDir = "Assets/SoulCubes/Skins";
    const int TexSize = 1024;
    const float PlinthV = 0.125f;

    public enum Pattern { Key, Zigzag, Sun, Frost, Vine }
    public enum Crown { Feathers, Mohawk, SunRays, Crystals, Garden }
    public enum BrowStyle { Flame, Bar, Leaf }

    /// <summary>A painted face mark: kind 0 slab (a rounded stroke), 1 dot, 2 triangle. mirror = also at -x.</summary>
    public struct Mark
    {
        public int kind; public Vector2 pos, size; public float rot; public bool mirror;
        public Mark(int kind, float x, float y, float w, float h, float rot = 0f, bool mirror = true)
        { this.kind = kind; pos = new Vector2(x, y); size = new Vector2(w, h); this.rot = rot; this.mirror = mirror; }
    }

    public class Spec
    {
        public string name, id, display, tagline;
        public int price;
        public SkinRarity rarity = SkinRarity.Legendary;
        public Pattern pattern; public Crown crown; public BrowStyle brow;
        public Color body, bodyDark, inlay, paint, speck;
        public float lumps = 0.9f, cracks = 1f, bodyGloss = 0.3f, bright = 1.22f;
        public bool twin;
        public int eyes = 2;
        public float eyeD = 0.27f, eyeY = 0.12f, eyeX = 0.2f, browY;
        public Color irisOuter, irisMid, irisLight, irisInner, socket, cheek, lips, markCol, browRoot, browTip;
        public Color hairRoot, hairMid, hairTip, hair2Root, hair2Mid, hair2Tip, gem;
        public float browTilt, smile = 0.85f, mouthWidth = 0.5f, restMouthOpen = 0.45f, mouthCurve = 0.08f, mouthDrop = 0.15f, mouthY = -0.17f;
        public int upperTeeth = 7, lowerTeeth = 6;
        public float cheekGlow = 0.8f, maxPupil = 0.04f;
        public Mark[] marks = new Mark[0];
        public Color ui, trailHead, trailMid;
    }

    // ================================================================== the five

    public static readonly Spec[] All =
    {
        new Spec
        {
            name = "Duo", id = "soul_duo", display = "Duo", tagline = "Two faces. Zero blind spots.", price = 220000,
            pattern = Pattern.Key, crown = Crown.Feathers, brow = BrowStyle.Flame, twin = true,
            body = Hex("2FD3B0"), bodyDark = Hex("14A88E"), inlay = Hex("FFD54A"), paint = Hex("FF6F91"), speck = Hex("7DF3D8"),
            eyes = 1, eyeD = 0.46f, eyeY = 0.07f, browY = 0.33f,
            irisOuter = Hex("0B4F3A"), irisMid = Hex("2BD46E"), irisLight = Hex("D8FF6A"), irisInner = Hex("15A04A"),
            socket = Hex("FFD54A"), cheek = Hex("FF8FA8"), lips = Hex("1FB898"), markCol = Hex("FFFFFF") * 1.15f,
            browRoot = Hex("0E3D35"), browTip = Hex("1F6E60"),
            hairRoot = Hex("0FAF95"), hairMid = Hex("F4FFF9"), hairTip = Hex("FFC83A"), gem = Hex("FF3D7F") * 1.2f,
            browTilt = 8f, smile = 1f, mouthWidth = 0.7f, restMouthOpen = 0.65f, mouthCurve = 0.1f, mouthDrop = 0.18f, mouthY = -0.17f,
            upperTeeth = 9, lowerTeeth = 8, maxPupil = 0.05f,
            marks = new[]
            {
                new Mark(0, 0.34f, -0.02f, 0.1f, 0.026f, 14f), new Mark(0, 0.35f, -0.075f, 0.11f, 0.026f, 14f), new Mark(0, 0.36f, -0.13f, 0.09f, 0.026f, 14f),
                new Mark(0, 0.045f, 0.395f, 0.075f, 0.022f, -32f), new Mark(1, 0f, 0.44f, 0.035f, 0.035f, 0f, false),
                new Mark(1, 0f, -0.37f, 0.032f, 0.032f, 0f, false), new Mark(1, 0.065f, -0.36f, 0.026f, 0.026f),
            },
            ui = Hex("2FD3B0"), trailHead = Hex("B8FFF0"), trailMid = Hex("2FD3B0"),
        },
        new Spec
        {
            name = "Jinx", id = "soul_jinx", display = "Jinx", tagline = "Smiles at you. Smirks behind you.", price = 185000,
            pattern = Pattern.Zigzag, crown = Crown.Mohawk, brow = BrowStyle.Bar, twin = true,
            body = Hex("FF6B8B"), bodyDark = Hex("F0457A"), inlay = Hex("4DF2FF"), paint = Hex("FFE04A"), speck = Hex("FFB3C6"),
            lumps = 0.22f, cracks = 0f, bodyGloss = 0.55f,
            eyes = 2, eyeD = 0.26f, eyeY = 0.11f, eyeX = 0.19f,
            irisOuter = Hex("2A0F5E"), irisMid = Hex("8A4DFF"), irisLight = Hex("7EF9FF"), irisInner = Hex("5A2BD6"),
            socket = Hex("FFE04A"), cheek = Hex("FF9EC0"), lips = Hex("E23C6E"), markCol = Hex("4DF2FF") * 1.5f,
            browRoot = Hex("3A1050"), browTip = Hex("3A1050"),
            hairRoot = Hex("C21F8C"), hairMid = Hex("FF4FB8"), hairTip = Hex("FFE04A"), gem = Hex("4DF2FF") * 1.4f,
            browTilt = -12f, smile = 0.75f, mouthWidth = 0.46f, restMouthOpen = 0.35f, mouthCurve = 0.09f, mouthDrop = 0.14f, mouthY = -0.18f,
            upperTeeth = 7, lowerTeeth = 6,
            marks = new[]
            {
                new Mark(0, 0.2f, -0.06f, 0.075f, 0.024f, -55f), new Mark(0, 0.225f, -0.105f, 0.07f, 0.024f, 35f), new Mark(0, 0.205f, -0.15f, 0.07f, 0.024f, -55f),
                new Mark(0, 0f, 0.36f, 0.055f, 0.055f, 45f, false), new Mark(1, 0.355f, 0.17f, 0.03f, 0.03f), new Mark(1, 0.38f, 0.11f, 0.022f, 0.022f),
            },
            ui = Hex("FF6B8B"), trailHead = Hex("7EF9FF"), trailMid = Hex("FF4FB8"),
        },
        new Spec
        {
            name = "Solara", id = "soul_solara", display = "Solara", tagline = "Brings the sunrise to every corner.", price = 155000,
            pattern = Pattern.Sun, crown = Crown.SunRays, brow = BrowStyle.Flame,
            body = Hex("FFD23F"), bodyDark = Hex("FFAE1F"), inlay = Hex("FF5A2A"), paint = Hex("23C8C0"), speck = Hex("FFF0A0"),
            lumps = 0.6f, cracks = 0.5f, bodyGloss = 0.35f,
            eyes = 2, eyeD = 0.27f, eyeY = 0.12f, eyeX = 0.2f,
            irisOuter = Hex("5E1E05"), irisMid = Hex("FF8A1F"), irisLight = Hex("FFF06A"), irisInner = Hex("D9530E"),
            socket = Hex("FF8A1F"), cheek = Hex("FF7A4A"), lips = Hex("F0951F"), markCol = Hex("FF3B2A") * 1.2f,
            browRoot = Hex("C2410C"), browTip = Hex("FF7A1A"),
            hairRoot = Hex("FFB300"), hairMid = Hex("FFE066"), hairTip = Hex("FFFBE0"),
            hair2Root = Hex("FF4D1A"), hair2Mid = Hex("FF8A1F"), hair2Tip = Hex("FFD23F"), gem = Hex("FF2A4A") * 1.3f,
            browTilt = 4f, smile = 1f, mouthWidth = 0.56f, restMouthOpen = 0.55f, mouthCurve = 0.1f, mouthDrop = 0.16f, mouthY = -0.17f,
            upperTeeth = 8, lowerTeeth = 7,
            marks = new[]
            {
                new Mark(2, 0.2f, -0.05f, 0.065f, 0.06f, 180f), new Mark(1, 0.33f, -0.07f, 0.028f, 0.028f), new Mark(1, 0.37f, -0.02f, 0.022f, 0.022f),
                new Mark(1, 0f, 0.37f, 0.06f, 0.06f, 0f, false),
            },
            ui = Hex("FFC21F"), trailHead = Hex("FFF3B0"), trailMid = Hex("FF8A1F"),
        },
        new Spec
        {
            name = "Glacio", id = "soul_glacio", display = "Glacio", tagline = "Cool head. Cooler crown.", price = 135000,
            pattern = Pattern.Frost, crown = Crown.Crystals, brow = BrowStyle.Leaf,
            body = Hex("8FDcFF"), bodyDark = Hex("5BB4F5"), inlay = Hex("FFFFFF"), paint = Hex("3D6BF2"), speck = Hex("E6F8FF"),
            lumps = 0.45f, cracks = 0.7f, bodyGloss = 0.6f,
            eyes = 2, eyeD = 0.28f, eyeY = 0.12f, eyeX = 0.2f,
            irisOuter = Hex("0A2E6E"), irisMid = Hex("2F8BFF"), irisLight = Hex("C8FBFF"), irisInner = Hex("1D5ED9"),
            socket = Hex("FFFFFF"), cheek = Hex("C9B8FF"), lips = Hex("4F9BE8"), markCol = Hex("FFFFFF") * 1.3f,
            browRoot = Hex("E8FAFF"), browTip = Hex("FFFFFF"),
            hairRoot = Hex("2E86F0"), hairMid = Hex("8FE3FF"), hairTip = Hex("FFFFFF"), gem = Hex("B8F4FF") * 1.4f,
            browTilt = 2f, smile = 0.7f, mouthWidth = 0.42f, restMouthOpen = 0.3f, mouthCurve = 0.07f, mouthDrop = 0.13f, mouthY = -0.17f,
            upperTeeth = 6, lowerTeeth = 5,
            marks = new[]
            {
                new Mark(1, 0.29f, -0.04f, 0.024f, 0.024f), new Mark(1, 0.33f, -0.075f, 0.018f, 0.018f), new Mark(1, 0.27f, -0.09f, 0.016f, 0.016f), new Mark(1, 0.35f, -0.03f, 0.014f, 0.014f),
                new Mark(0, 0f, 0.37f, 0.1f, 0.016f, 0f, false), new Mark(0, 0f, 0.37f, 0.1f, 0.016f, 60f, false), new Mark(0, 0f, 0.37f, 0.1f, 0.016f, -60f, false),
            },
            ui = Hex("7CCBFF"), trailHead = Hex("FFFFFF"), trailMid = Hex("7CCBFF"),
        },
        new Spec
        {
            name = "Bloom", id = "soul_bloom", display = "Bloom", tagline = "Grows on you. Literally.", price = 110000,
            pattern = Pattern.Vine, crown = Crown.Garden, brow = BrowStyle.Leaf,
            body = Hex("8FEA6A"), bodyDark = Hex("5CCB4A"), inlay = Hex("FFF6C8"), paint = Hex("FF6FA8"), speck = Hex("D2FFB0"),
            lumps = 0.55f, cracks = 0.2f, bodyGloss = 0.3f,
            eyes = 2, eyeD = 0.29f, eyeY = 0.12f, eyeX = 0.2f,
            irisOuter = Hex("3B2208"), irisMid = Hex("7A4A16"), irisLight = Hex("E3C25A"), irisInner = Hex("5A3410"),
            socket = Hex("FFF6C8"), cheek = Hex("FF7FAF"), lips = Hex("4CB840"), markCol = Hex("F08A4A"),
            browRoot = Hex("2E8A2A"), browTip = Hex("6FD650"),
            hairRoot = Hex("2E9A3A"), hairMid = Hex("6EDB4E"), hairTip = Hex("C8FF7A"), gem = Hex("FFE14D") * 1.2f,
            browTilt = 0f, smile = 1f, mouthWidth = 0.5f, restMouthOpen = 0.5f, mouthCurve = 0.1f, mouthDrop = 0.16f, mouthY = -0.17f,
            upperTeeth = 7, lowerTeeth = 6, cheekGlow = 1f,
            marks = new[]
            {
                new Mark(1, 0.28f, -0.03f, 0.018f, 0.018f), new Mark(1, 0.32f, -0.055f, 0.016f, 0.016f), new Mark(1, 0.26f, -0.07f, 0.015f, 0.015f),
            },
            ui = Hex("7FE05A"), trailHead = Hex("FFD1E6"), trailMid = Hex("7FE05A"),
        },
    };

    // ================================================================== build

    class Mats { public Material body, socket, lips, cheek, hair, hair2, white, iris, teeth, mouthIn, shine, mark, brow, gold, gem, crystal; }

    static Spec cur;
    static Scene preview;
    static Shader carved, flat;
    static Mesh sphere;
    static string Dir => Root + "/" + cur.name;
    static string PrefabPath(Spec s) => PrefabDir + "/Soul_" + s.name + ".prefab";
    static string SkinPath(Spec s) => SkinDir + "/Skin_" + s.id + ".asset";

    [MenuItem("Tools/Soul Cubes/Build Tribe (Duo, Jinx, Solara, Glacio, Bloom)")]
    public static void BuildAllMenu()
    {
        var log = "";
        foreach (Spec s in All) log += Build(s.name) + "\n";
        log += CharacterAuras.Build.CharacterAuraBuilder.Build(Ids()) + "\n";
        log += ShopLineup.Apply();
        Debug.Log(log);
    }

    public static string Ids() { var l = new List<string>(); foreach (Spec s in All) l.Add(s.id); return string.Join(",", l); }

    /// <summary>Builds one character by name (textures, materials, meshes, prefab, skin). Leave Play mode first.</summary>
    public static string Build(string name)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return name + ": leave Play mode first.";
        cur = System.Array.Find(All, s => s.name == name);
        if (cur == null) return name + ": unknown";
        foreach (string d in new[] { Root, Dir, Dir + "/Textures", Dir + "/Meshes", Dir + "/Materials", SkinDir, PrefabDir }) EnsureFolder(d);
        carved = Shader.Find("SoulCubes/SoulCarved");
        flat = Shader.Find("SoulCubes/SoulFlat");
        if (carved == null || flat == null) return name + ": SoulCarved / SoulFlat shader missing";
        sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        Spec s = cur;

        // ---------------------------------------------------------------- textures + materials
        BodyTextures(out Texture2D albedo, out Texture2D normal);
        var m = new Mats();
        m.body = Carved("Body", Color.white, albedo, normal, 1.1f, 1f, 0.4f, 30f, 0.14f, s.bright);
        m.socket = Carved("Socket", s.socket, null, null, 0f, 0f, 0.6f, 40f, 0.15f, 1.15f);
        m.lips = Carved("Lips", s.lips, null, null, 0f, 0f, 0.25f, 20f, 0.1f, 1.15f);
        m.lips.SetFloat("_Cull", (float)CullMode.Off);
        m.cheek = Carved("Cheek", s.cheek, null, null, 0f, 0f, 0.2f, 16f, 0.12f, 1.15f);
        m.hair = Carved("Hair", Color.white, SaveTex(Gradient(s.hairRoot, s.hairMid, s.hairTip), "T_" + s.name + "_Hair", false), null, 0f, 0f, 0.8f, 26f, 0.25f, 1.12f);
        m.hair.SetFloat("_ToneAmount", 0.6f);
        if (s.crown == Crown.SunRays)
        {
            m.hair2 = Carved("Hair2", Color.white, SaveTex(Gradient(s.hair2Root, s.hair2Mid, s.hair2Tip), "T_" + s.name + "_Hair2", false), null, 0f, 0f, 0.8f, 26f, 0.25f, 1.12f);
            m.hair2.SetFloat("_ToneAmount", 0.6f);
        }
        m.brow = Carved("Brow", Color.white, SaveTex(Gradient(s.browRoot, Color.Lerp(s.browRoot, s.browTip, 0.5f), s.browTip), "T_" + s.name + "_Brow", false), null, 0f, 0f, 0.6f, 24f, 0.15f, 1.08f);
        m.white = Carved("EyeWhite", new Color(1f, 0.99f, 0.97f), null, null, 0f, 0f, 0.9f, 70f, 0.05f, 1.06f);
        m.white.SetFloat("_ToneAmount", 0.25f);
        m.iris = Carved("Iris", Color.white, SaveTex(IrisTexture(256), "T_" + s.name + "_Iris", false), null, 0f, 0f, 0.7f, 90f, 0f, 1.12f);
        m.iris.SetFloat("_ToneAmount", 0.15f);
        m.teeth = Carved("Teeth", new Color(1f, 0.98f, 0.93f), null, null, 0f, 0f, 0.5f, 40f, 0.05f, 1.06f);
        m.teeth.SetFloat("_ToneAmount", 0.35f);
        m.mouthIn = Flat("Mouth", Color.Lerp(s.lips, new Color(0.25f, 0.04f, 0.08f), 0.8f), 0.2f);
        m.mouthIn.SetFloat("_Cull", (float)CullMode.Off);
        m.shine = Flat("Shine", Color.white * 1.2f, 0f);
        m.mark = Flat("Mark", s.markCol, 0.15f);
        m.gold = Carved("Gold", s.inlay, null, null, 0f, 0f, 1.1f, 48f, 0.25f, 1.15f);
        m.gem = Carved("Gem", s.gem, null, null, 0f, 0f, 1.4f, 90f, 0.35f, 1.2f);
        m.gem.SetFloat("_ToneAmount", 0.35f);

        // ---------------------------------------------------------------- meshes
        Mesh bodyMesh = SaveMesh(RBox(s.name + "_Body", Vector3.one, 0.07f, 4));
        Mesh plinth = RBox(s.name + "_Plinth", new Vector3(1.035f, 0.13f, 1.035f), 0.035f, 3);
        RemapPlinthUV(plinth);
        plinth = SaveMesh(plinth);
        var ms = new Dictionary<string, Mesh>
        {
            ["socket"] = SaveMesh(Torus(s.name + "_Socket", 0.5f, 0.075f, 40, 12)),
            ["iris"] = SaveMesh(Cap(s.name + "_IrisCap", 0.018f, 32, 8)),
            ["disc"] = SaveMesh(Cap(s.name + "_Disc", 0f, 32, 2)),
            ["tooth"] = SaveMesh(ToothMesh(s.name + "_Tooth")),
            ["slab"] = SaveMesh(RBox(s.name + "_Slab", Vector3.one, 0.32f, 3)),
            ["tri"] = SaveMesh(TriPlate(s.name + "_Tri")),
            ["browLock"] = SaveMesh(Lock(s.name + "_BrowLock", 0.18f, 0.02f)),
            ["leaf"] = SaveMesh(Lock(s.name + "_Leaf", 0.3f, -0.05f)),
            ["lockA"] = SaveMesh(Lock(s.name + "_Lock_A", 0.5f, -0.14f)),
            ["lockB"] = SaveMesh(Lock(s.name + "_Lock_B", 0.75f, -0.2f)),
            ["lockC"] = SaveMesh(Lock(s.name + "_Lock_C", 1.0f, -0.1f)),
            ["ray"] = SaveMesh(Lock(s.name + "_Ray", 0.05f, 0f)),
        };
        if (s.crown == Crown.Crystals) ms["crystal"] = SaveMesh(Crystal(s.name + "_Crystal"));
        if (s.crown == Crown.Crystals) m.crystal = m.hair;

        preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("Soul_" + s.name);
            SceneManager.MoveGameObjectToScene(root, preview);
            var c = root.AddComponent<SoulCharacter>();
            Transform rig = Pivot(root.transform, "Rig", Vector3.zero, Vector3.zero);
            c.rig = rig;
            var bodyR = Part(rig, "Body", bodyMesh, m.body, Vector3.zero).GetComponent<MeshRenderer>();
            bodyR.shadowCastingMode = ShadowCastingMode.On;
            bodyR.receiveShadows = true;
            c.bodyRenderer = bodyR;
            Part(rig, "Plinth", plinth, m.body, new Vector3(0f, -0.5f + 0.065f, 0f));

            Transform holder = s.twin ? Pivot(rig, "SideA", Vector3.zero, new Vector3(0f, 90f, 0f)) : rig;
            Transform face = Pivot(holder, "Face", Vector3.zero, Vector3.zero);
            BuildFace(c, face, m, ms);
            if (s.twin)
            {
                Transform sideB = Pivot(rig, "SideB", Vector3.zero, new Vector3(0f, -90f, 0f));
                sideB.localScale = new Vector3(-1f, 1f, 1f);   // a mirror image: same local poses, mirrored layout
                var twin = Object.Instantiate(face.gameObject, sideB, false);
                twin.name = "FaceTwin";
                var tf = root.AddComponent<SoulTwinFace>();
                tf.character = c;
                tf.source = face;
                tf.twin = twin.transform;
                tf.twinMouth = twin.transform.Find("Mouth").GetComponent<MeshFilter>();
                tf.twinLips = twin.transform.Find("Mouth/Lips").GetComponent<MeshFilter>();
                c.faceFollowsCamera = false;
            }
            BuildCrown(c, rig, m, ms);

            c.eyeOpen = 1f;
            c.browTilt = s.browTilt;
            c.smile = s.smile;
            c.mouthWidth = s.mouthWidth;
            c.restMouthOpen = s.restMouthOpen;
            c.mouthCurve = s.mouthCurve;
            c.mouthDrop = s.mouthDrop;
            c.lipWidth = 0.032f;
            c.blinkEvery = new Vector2(2.2f, 5f);
            c.blinkSeconds = 0.14f;
            c.slowBlinkChance = 0.1f;
            c.yawnEvery = 0f;
            c.breathe = 0.02f;
            c.landSquash = 0.14f;
            c.cheekGlow = s.cheekGlow;
            c.maxPupilOffset = s.maxPupil;
            c.expressiveness = 1f;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(s));
            Object.DestroyImmediate(root);
            SaveSkin(prefab, m.body);
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        AssetDatabase.SaveAssets();
        return s.display + ": built " + PrefabPath(s);
    }

    // ================================================================== face

    static void BuildFace(SoulCharacter c, Transform face, Mats m, Dictionary<string, Mesh> ms)
    {
        Spec s = cur;
        c.faceRoot = face;
        var whites = new List<Transform>(); var pupils = new List<Transform>(); var shines = new List<Transform>(); var shines2 = new List<Transform>();
        for (int e = 0; e < s.eyes; e++)
        {
            float x = s.eyes == 1 ? 0f : (e == 0 ? -s.eyeX : s.eyeX);
            float D = s.eyeD, depth = D * 0.35f, irisD = D * 0.56f, apex = 0.5f + depth * 0.5f;
            var sock = Part(face, "Socket", ms["socket"], m.socket, new Vector3(x, s.eyeY, 0.505f));
            sock.localScale = new Vector3(D + 0.025f, D + 0.02f, 0.55f);
            var w = Part(face, "EyeWhite", sphere, m.white, new Vector3(x, s.eyeY, 0.5f));
            w.localRotation = Quaternion.Euler(90f, 0f, 0f);
            w.localScale = new Vector3(D, depth, D) * 0.5f;
            var ir = Part(face, "Iris", ms["iris"], m.iris, new Vector3(x, s.eyeY, apex - 0.003f));
            ir.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ir.localScale = new Vector3(irisD, 1f, irisD);
            var s1 = Part(face, "Shine", ms["disc"], m.shine, new Vector3(x - irisD * 0.2f, s.eyeY + irisD * 0.22f, apex + 0.016f));
            s1.localRotation = Quaternion.Euler(90f, 0f, 0f);
            s1.localScale = new Vector3(irisD * 0.26f, 1f, irisD * 0.2f);
            var s2 = Part(face, "Shine2", ms["disc"], m.shine, new Vector3(x + irisD * 0.2f, s.eyeY - irisD * 0.18f, apex + 0.016f));
            s2.localRotation = Quaternion.Euler(90f, 0f, 0f);
            s2.localScale = new Vector3(irisD * 0.11f, 1f, irisD * 0.11f);
            whites.Add(w); pupils.Add(ir); shines.Add(s1); shines2.Add(s2);
        }
        shines.AddRange(shines2);

        // brows
        var brows = new List<Transform>();
        float browY = s.browY > 0f ? s.browY : s.eyeY + s.eyeD * 0.5f + 0.085f;
        for (int side = -1; side <= 1; side += 2)
        {
            float bx = s.eyes == 1 ? side * 0.15f : side * s.eyeX;
            Transform b = Pivot(face, side < 0 ? "BrowL" : "BrowR", new Vector3(bx, browY, 0.53f), Vector3.zero);
            if (s.brow == BrowStyle.Flame)
            {
                float k0 = s.eyes == 1 ? 1f : 0.7f;
                Vector3[] spec = { new Vector3(-0.09f, 4f, 0.2f), new Vector3(-0.03f, 14f, 0.24f), new Vector3(0.03f, 24f, 0.24f), new Vector3(0.08f, 36f, 0.19f), new Vector3(-0.06f, -10f, 0.16f) };
                for (int k = 0; k < spec.Length; k++)
                {
                    float a = spec[k].y * Mathf.Deg2Rad;
                    Vector3 grow = new Vector3(side * Mathf.Cos(a), Mathf.Sin(a), 0f);
                    var l = Part(b, "Lock", ms["browLock"], m.brow, new Vector3(side * spec[k].x * k0, (k % 2) * -0.012f, 0.004f * k));
                    l.localRotation = Quaternion.LookRotation(Vector3.forward, grow);
                    float len = spec[k].z * k0;
                    l.localScale = new Vector3(len * 1.7f, len, len * 0.45f);
                }
            }
            else if (s.brow == BrowStyle.Bar)
            {
                var l = Part(b, "Bar", ms["slab"], m.brow, new Vector3(0f, 0f, 0f));
                l.localRotation = Quaternion.Euler(0f, 0f, side * -8f);
                l.localScale = new Vector3(0.21f, 0.055f, 0.045f);
                var tip = Part(b, "Tip", ms["slab"], m.brow, new Vector3(side * 0.1f, 0.018f, 0f));
                tip.localRotation = Quaternion.Euler(0f, 0f, side * 30f);
                tip.localScale = new Vector3(0.07f, 0.045f, 0.04f);
            }
            else
            {
                // a leaf (or a frost sliver) lying on the face, sweeping out and slightly up
                float a = 12f * Mathf.Deg2Rad;
                Vector3 grow = new Vector3(side * Mathf.Cos(a), Mathf.Sin(a), 0f);
                var l = Part(b, "Leaf", ms["leaf"], m.brow, new Vector3(-side * 0.09f, 0f, 0f));
                l.localRotation = Quaternion.LookRotation(Vector3.forward, grow);
                l.localScale = new Vector3(0.36f, 0.22f, 0.08f);
            }
            brows.Add(b);
        }

        // cheeks
        var cheeks = new List<Transform>();
        for (int side = -1; side <= 1; side += 2)
        {
            var ch = Part(face, "Cheek", sphere, m.cheek, new Vector3(side * 0.36f, s.mouthY + 0.07f, 0.5f));
            ch.localScale = new Vector3(0.09f, 0.065f, 0.014f);
            cheeks.Add(ch);
        }

        // painted marks
        foreach (Mark mk in s.marks)
            for (int k = 0; k < (mk.mirror ? 2 : 1); k++)
            {
                float sx = k == 0 ? 1f : -1f;
                Vector3 p = new Vector3(mk.pos.x * sx, mk.pos.y, 0.503f);
                float rot = mk.rot * sx;
                Transform t;
                if (mk.kind == 1)
                {
                    t = Part(face, "Mark", ms["disc"], m.mark, p);
                    t.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    t.localScale = new Vector3(mk.size.x, 1f, mk.size.y);
                }
                else
                {
                    t = Part(face, "Mark", ms[mk.kind == 0 ? "slab" : "tri"], m.mark, p);
                    t.localRotation = Quaternion.Euler(0f, 0f, rot);
                    t.localScale = new Vector3(mk.size.x, mk.size.y, 0.012f);
                }
            }

        // the mouth
        var mouth = new GameObject("Mouth");
        mouth.transform.SetParent(face, false);
        mouth.transform.localPosition = new Vector3(0f, s.mouthY, 0.512f);
        var mf = mouth.AddComponent<MeshFilter>();
        var mr = mouth.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m.mouthIn;
        Quiet(mr);
        var lips = new GameObject("Lips");
        lips.transform.SetParent(mouth.transform, false);
        var lf = lips.AddComponent<MeshFilter>();
        var lr = lips.AddComponent<MeshRenderer>();
        lr.sharedMaterial = m.lips;
        Quiet(lr);
        var upper = new List<Transform>(); var lower = new List<Transform>();
        float tw = s.mouthWidth * 0.98f / Mathf.Max(1, s.upperTeeth);
        for (int k = 0; k < s.upperTeeth; k++) upper.Add(Tooth(mouth.transform, ms["tooth"], m.teeth, (k == s.upperTeeth / 2 ? 1.08f : 1f) * tw * 1.0f, 0.085f));
        for (int k = 0; k < s.lowerTeeth; k++) lower.Add(Tooth(mouth.transform, ms["tooth"], m.teeth, tw * 0.92f, 0.068f));

        c.eyeWhites = whites.ToArray();
        c.pupils = pupils.ToArray();
        c.shines = shines.ToArray();
        c.brows = brows.ToArray();
        c.cheeks = cheeks.ToArray();
        c.mouth = mf;
        c.lips = lf;
        c.upperTeeth = upper.ToArray();
        c.lowerTeeth = lower.ToArray();
    }

    static Transform Tooth(Transform mouth, Mesh mesh, Material mat, float width, float length)
    {
        var t = Part(mouth, "Tooth", mesh, mat, Vector3.zero);
        t.localScale = new Vector3(width, length, 0.03f);
        return t;
    }

    // ================================================================== crowns

    static System.Random rnd;
    static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

    static void BuildCrown(SoulCharacter c, Transform rig, Mats m, Dictionary<string, Mesh> ms)
    {
        rnd = new System.Random(cur.name.GetHashCode() & 0xffff);
        var piv = new List<Transform>();
        switch (cur.crown)
        {
            case Crown.Feathers: Feathers(rig, m, ms, piv); break;
            case Crown.Mohawk: Mohawk(rig, m, ms, piv); break;
            case Crown.SunRays: SunRays(rig, m, ms, piv); break;
            case Crown.Crystals: Crystals(rig, m, ms, piv); break;
            case Crown.Garden: Garden(rig, m, ms, piv); break;
        }
        c.wobblers = piv.ToArray();
        c.twitchers = new Transform[0];
    }

    // a point on the square rim of the top face (t 0..1 round it), and its outward direction
    static Vector3 Rim(float t, float half, out Vector3 outDir)
    {
        t = Mathf.Repeat(t, 1f) * 4f;
        int side = Mathf.FloorToInt(t);
        float f = t - side;
        Vector3 p;
        switch (side)
        {
            case 0: p = new Vector3(Mathf.Lerp(-half, half, f), 0f, half); break;
            case 1: p = new Vector3(half, 0f, Mathf.Lerp(half, -half, f)); break;
            case 2: p = new Vector3(Mathf.Lerp(half, -half, f), 0f, -half); break;
            default: p = new Vector3(-half, 0f, Mathf.Lerp(-half, half, f)); break;
        }
        outDir = new Vector3(p.x, 0f, p.z).normalized;
        return p;
    }

    static Transform Blade(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 grow, Vector3 curl, float len, float wide, float thick)
    {
        curl = Vector3.ProjectOnPlane(curl, grow);
        if (curl.sqrMagnitude < 1e-4f) curl = Vector3.ProjectOnPlane(Vector3.forward, grow);
        var l = Part(parent, "Lock", mesh, mat, pos);
        l.localRotation = Quaternion.LookRotation(curl.normalized, grow.normalized);
        l.localScale = new Vector3(len * wide, len, len * thick);
        return l;
    }

    // A gold band round the top edge with a gem on each side, then a feather headdress: an outer ring of feathers leaning
    // out over the edges and an inner ring of tall plumes.
    static void Feathers(Transform rig, Mats m, Dictionary<string, Mesh> ms, List<Transform> piv)
    {
        for (int i = 0; i < 4; i++)
        {
            Quaternion q = Quaternion.Euler(0f, 90f * i, 0f);
            var band = Part(rig, "Band", ms["slab"], m.gold, q * new Vector3(0f, 0.465f, 0.512f));
            band.localRotation = q;
            band.localScale = new Vector3(1.05f, 0.07f, 0.04f);
            var gem = Part(rig, "Gem", sphere, m.gem, q * new Vector3(0f, 0.465f, 0.535f));
            gem.localScale = new Vector3(0.06f, 0.06f, 0.03f);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var stud = Part(rig, "Stud", sphere, m.gold, q * new Vector3(sd * 0.3f, 0.465f, 0.535f));
                stud.localScale = new Vector3(0.035f, 0.035f, 0.02f);
            }
        }
        Transform outer = Pivot(rig, "Feathers", new Vector3(0f, 0.5f, 0f), Vector3.zero);
        Transform inner = Pivot(rig, "Plumes", new Vector3(0f, 0.5f, 0f), Vector3.zero);
        piv.Add(outer); piv.Add(inner);
        const int N = 24;
        for (int k = 0; k < N; k++)
        {
            Vector3 p = Rim((k + 0.5f) / N, 0.38f, out Vector3 o);
            float lean = R(32f, 46f) * Mathf.Deg2Rad;
            Vector3 grow = Vector3.up * Mathf.Cos(lean) + o * Mathf.Sin(lean);
            Blade(outer, ms["lockA"], m.hair, p + Vector3.up * 0.01f, grow, o, R(0.34f, 0.42f), 0.95f, 0.32f);
        }
        for (int k = 0; k < 10; k++)
        {
            float a = (360f * k / 10f + R(-8f, 8f)) * Mathf.Deg2Rad;
            Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float lean = R(10f, 20f) * Mathf.Deg2Rad;
            Vector3 grow = Vector3.up * Mathf.Cos(lean) + o * Mathf.Sin(lean);
            Blade(inner, ms["lockB"], m.hair, o * 0.16f + Vector3.up * 0.02f, grow, o, R(0.48f, 0.58f), 0.9f, 0.3f);
        }
        var top = Part(rig, "TopGem", sphere, m.gem, new Vector3(0f, 0.53f, 0f));
        top.localScale = new Vector3(0.13f, 0.09f, 0.13f);
    }

    // A mohawk crest running from face to face across the top (along z, so each face wears it as a big fan),
    // with glowing studs on the top corners.
    static void Mohawk(Transform rig, Mats m, Dictionary<string, Mesh> ms, List<Transform> piv)
    {
        Transform[] groups = { Pivot(rig, "CrestA", new Vector3(0f, 0.5f, 0.2f), Vector3.zero), Pivot(rig, "CrestB", new Vector3(0f, 0.5f, 0f), Vector3.zero), Pivot(rig, "CrestC", new Vector3(0f, 0.5f, -0.2f), Vector3.zero) };
        piv.AddRange(groups);
        const int N = 11;
        for (int k = 0; k < N; k++)
        {
            float t = k / (N - 1f) * 2f - 1f;                 // -1..1 along z
            float z = t * 0.36f;
            Transform g = groups[t > 0.33f ? 0 : t < -0.33f ? 2 : 1];
            float lean = t * 38f * Mathf.Deg2Rad;
            Vector3 grow = new Vector3(R(-0.08f, 0.08f), Mathf.Cos(lean), Mathf.Sin(lean)).normalized;
            float len = Mathf.Lerp(0.62f, 0.38f, Mathf.Abs(t)) * R(0.92f, 1.08f);
            Vector3 local = new Vector3(0f, 0.01f, z) - g.localPosition + new Vector3(0f, 0.5f, 0f);
            Blade(g, ms[k % 3 == 0 ? "lockC" : k % 3 == 1 ? "lockB" : "lockA"], m.hair, local, grow, new Vector3(0f, 0f, t >= 0f ? 1f : -1f), len, 1.5f, 0.55f);
        }
        // two flanking rows of short spikes
        for (int sd = -1; sd <= 1; sd += 2)
            for (int k = 0; k < 5; k++)
            {
                float z = (k / 4f * 2f - 1f) * 0.3f;
                Transform g = groups[z > 0.1f ? 0 : z < -0.1f ? 2 : 1];
                Vector3 grow = new Vector3(sd * 0.5f, 1f, z * 0.8f).normalized;
                Vector3 local = new Vector3(sd * 0.11f, 0.005f, z) - g.localPosition + new Vector3(0f, 0.5f, 0f);
                Blade(g, ms["lockA"], m.hair, local, grow, new Vector3(sd, 0f, 0f), R(0.22f, 0.28f), 1.2f, 0.5f);
            }
        for (int i = 0; i < 4; i++)
        {
            float x = (i & 1) == 0 ? -0.38f : 0.38f, z = (i & 2) == 0 ? -0.38f : 0.38f;
            var stud = Part(rig, "Stud", sphere, m.gem, new Vector3(x, 0.505f, z));
            stud.localScale = new Vector3(0.08f, 0.05f, 0.08f);
            var ring = Part(rig, "StudRing", ms["socket"], m.gold, new Vector3(x, 0.5f, z));
            ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.localScale = new Vector3(0.1f, 0.1f, 0.3f);
        }
    }

    // A sun crown: long gold rays round the rim, shorter orange rays inside, a gold dome with a ruby on top.
    static void SunRays(Transform rig, Mats m, Dictionary<string, Mesh> ms, List<Transform> piv)
    {
        Transform outer = Pivot(rig, "Rays", new Vector3(0f, 0.5f, 0f), Vector3.zero);
        Transform inner = Pivot(rig, "InnerRays", new Vector3(0f, 0.5f, 0f), Vector3.zero);
        piv.Add(outer); piv.Add(inner);
        const int N = 20;
        for (int k = 0; k < N; k++)
        {
            Vector3 p = Rim((k + 0.5f) / N, 0.4f, out Vector3 o);
            float lean = 58f * Mathf.Deg2Rad;
            Vector3 grow = Vector3.up * Mathf.Cos(lean) + o * Mathf.Sin(lean);
            Blade(outer, ms["ray"], k % 2 == 0 ? m.hair : m.hair2, p, grow, Vector3.up, k % 2 == 0 ? 0.36f : 0.27f, 1.25f, 0.28f);
        }
        for (int k = 0; k < 12; k++)
        {
            float a = (360f * k / 12f + 15f) * Mathf.Deg2Rad;
            Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float lean = 30f * Mathf.Deg2Rad;
            Vector3 grow = Vector3.up * Mathf.Cos(lean) + o * Mathf.Sin(lean);
            Blade(inner, ms["ray"], m.hair2, o * 0.2f, grow, Vector3.up, 0.3f, 1.2f, 0.3f);
        }
        var dome = Part(rig, "Dome", sphere, m.gold, new Vector3(0f, 0.5f, 0f));
        dome.localScale = new Vector3(0.34f, 0.2f, 0.34f);
        var ruby = Part(rig, "Ruby", sphere, m.gem, new Vector3(0f, 0.6f, 0f));
        ruby.localScale = new Vector3(0.1f, 0.1f, 0.1f);
        var ring = Part(rig, "DomeRing", ms["socket"], m.hair2, new Vector3(0f, 0.505f, 0f));
        ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ring.localScale = new Vector3(0.36f, 0.36f, 0.4f);
    }

    // A cluster of ice crystals: one tall in the middle, a leaning ring round it, little shards at the corners.
    static void Crystals(Transform rig, Mats m, Dictionary<string, Mesh> ms, List<Transform> piv)
    {
        Transform cl = Pivot(rig, "Crystals", new Vector3(0f, 0.5f, 0f), Vector3.zero);
        piv.Add(cl);
        Mesh cr = ms["crystal"];
        void Shard(Vector3 pos, Vector3 grow, float h, float r)
        {
            var t = Part(cl, "Crystal", cr, m.crystal, pos);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, grow.normalized) * Quaternion.Euler(0f, R(0f, 60f), 0f);
            t.localScale = new Vector3(r, h, r);
        }
        Shard(new Vector3(0f, -0.02f, 0f), Vector3.up, 0.62f, 0.2f);
        for (int k = 0; k < 7; k++)
        {
            float a = (360f * k / 7f + R(-10f, 10f)) * Mathf.Deg2Rad;
            Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float lean = R(18f, 34f) * Mathf.Deg2Rad;
            Shard(o * R(0.13f, 0.18f) + Vector3.down * 0.02f, Vector3.up * Mathf.Cos(lean) + o * Mathf.Sin(lean), R(0.32f, 0.46f), R(0.12f, 0.16f));
        }
        for (int i = 0; i < 4; i++)
        {
            Vector3 o = new Vector3((i & 1) == 0 ? -1f : 1f, 0f, (i & 2) == 0 ? -1f : 1f);
            Shard(o * 0.34f + Vector3.down * 0.01f, Vector3.up + o * 0.7f, R(0.15f, 0.2f), 0.09f);
            Shard(o * 0.27f + new Vector3(o.z, 0f, -o.x) * 0.06f, Vector3.up + o * 0.4f, R(0.1f, 0.14f), 0.07f);
        }
        // frosted rim: a thin white band round the top edge
        for (int i = 0; i < 4; i++)
        {
            Quaternion q = Quaternion.Euler(0f, 90f * i, 0f);
            var band = Part(rig, "Frost", ms["slab"], m.gold, q * new Vector3(0f, 0.475f, 0.508f));
            band.localRotation = q;
            band.localScale = new Vector3(1.04f, 0.05f, 0.03f);
        }
    }

    // Leaf hair round the rim, and three flowers on swaying stems.
    static void Garden(Transform rig, Mats m, Dictionary<string, Mesh> ms, List<Transform> piv)
    {
        Transform leaves = Pivot(rig, "Leaves", new Vector3(0f, 0.5f, 0f), Vector3.zero);
        piv.Add(leaves);
        const int N = 18;
        for (int k = 0; k < N; k++)
        {
            Vector3 p = Rim((k + 0.5f) / N, 0.37f, out Vector3 o);
            float lean = R(45f, 62f) * Mathf.Deg2Rad;
            Vector3 grow = Vector3.up * Mathf.Cos(lean) + o * Mathf.Sin(lean);
            Blade(leaves, ms["leaf"], m.hair, p, grow, Vector3.up, R(0.3f, 0.38f), 1.6f, 0.25f);
        }
        for (int k = 0; k < 8; k++)
        {
            float a = (360f * k / 8f) * Mathf.Deg2Rad;
            Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 grow = Vector3.up * 0.7f + o * 0.7f;
            Blade(leaves, ms["leaf"], m.hair, o * 0.18f, grow, Vector3.up, 0.28f, 1.5f, 0.25f);
        }
        Color[] petal = { Hex("FF6FA8"), Hex("FFFFFF"), Hex("FFD23F") };
        Color[] heart = { Hex("FFE14D"), Hex("FFB300"), Hex("FF7A1A") };
        Vector3[] at = { new Vector3(0f, 0f, 0f), new Vector3(-0.2f, 0f, 0.12f), new Vector3(0.19f, 0f, -0.1f) };
        float[] height = { 0.5f, 0.34f, 0.38f };
        for (int f = 0; f < 3; f++)
        {
            Transform stemP = Pivot(rig, "Flower" + f, new Vector3(at[f].x, 0.5f, at[f].z), new Vector3(R(-8f, 8f), 0f, R(-10f, 10f)));
            piv.Add(stemP);
            var stem = Part(stemP, "Stem", ms["ray"], m.brow, Vector3.zero);
            stem.localScale = new Vector3(0.22f, height[f], 0.22f);
            Transform head = Pivot(stemP, "Head", new Vector3(0f, height[f] * 0.95f, 0f), new Vector3(-70f + f * 15f, f * 40f, 0f));
            var pm = Carved("Petal" + f, petal[f], null, null, 0f, 0f, 0.5f, 30f, 0.2f, 1.18f);
            var hm = Carved("Heart" + f, heart[f], null, null, 0f, 0f, 0.6f, 40f, 0.2f, 1.18f);
            int np = f == 0 ? 8 : 6;
            for (int p = 0; p < np; p++)
            {
                float a = 360f * p / np;
                Transform pp = Pivot(head, "PetalPivot", Vector3.zero, new Vector3(0f, a, 0f));
                var pt = Part(pp, "Petal", ms["iris"], pm, new Vector3(0f, 0f, 0.085f));
                pt.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                pt.localScale = new Vector3(0.1f, 2.5f, 0.15f);
            }
            var hc = Part(head, "Heart", sphere, hm, new Vector3(0f, 0.012f, 0f));
            hc.localScale = new Vector3(0.085f, 0.05f, 0.085f);
        }
    }

    // ================================================================== skin

    static void SaveSkin(GameObject prefab, Material body)
    {
        Spec s = cur;
        var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath(s));
        bool isNew = skin == null;
        if (isNew) skin = ScriptableObject.CreateInstance<CubeSkin>();
        skin.id = s.id;
        skin.displayName = s.display;
        skin.tagline = s.tagline;
        skin.rarity = s.rarity;
        skin.price = s.price;
        skin.mesh = null;
        skin.material = body;
        skin.keepSceneLook = false;
        skin.uiColor = s.ui;
        skin.characterPrefab = prefab;
        skin.sceneCharacter = false;
        skin.overrideTrail = true;
        skin.trailHead = s.trailHead;
        skin.trailMid = s.trailMid;
        skin.trailTail = new Color(s.trailMid.r, s.trailMid.g, s.trailMid.b, 0f);
        skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(s.id);
        skin.rollSfx = null;
        skin.landingSquash = 0f;
        skin.deathBurstPrefab = null;
        if (isNew) AssetDatabase.CreateAsset(skin, SkinPath(s));
        else EditorUtility.SetDirty(skin);
        ShopLineup.Place(skin);
    }

    /// <summary>All five from three angles each, one row per character, into one PNG (no Play mode needed).</summary>
    public static string RenderSheet(string pngPath, int size = 300)
    {
        float[] yaws = { 200f, 245f, 155f };
        var sheet = new Texture2D(size * yaws.Length, size * All.Length, TextureFormat.RGBA32, false);
        Scene scene = EditorSceneManager.NewPreviewScene();
        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        try
        {
            var camGo = new GameObject("PreviewCam");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.18f, 0.28f);
            cam.fieldOfView = 30f;
            cam.transform.position = new Vector3(0f, 1.5f, -4.6f);
            cam.transform.LookAt(new Vector3(0f, 0.3f, 0f));
            cam.targetTexture = rt;
            for (int r = 0; r < All.Length; r++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(All[r]));
                if (prefab == null) continue;
                var go = Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(go, scene);
                var sc = go.GetComponent<SoulCharacter>();
                sc.viewCamera = cam;
                var tw = go.GetComponent<SoulTwinFace>();
                for (int i = 0; i < yaws.Length; i++)
                {
                    go.transform.rotation = Quaternion.Euler(0f, yaws[i], 0f);
                    sc.PoseStill();
                    if (tw != null) tw.SyncNow();
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                    tex.Apply();
                    sheet.SetPixels(i * size, (All.Length - 1 - r) * size, size, size, tex.GetPixels());
                }
                Object.DestroyImmediate(go);
            }
            cam.targetTexture = null;
        }
        finally
        {
            RenderTexture.active = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            EditorSceneManager.ClosePreviewScene(scene);
        }
        sheet.Apply();
        System.IO.File.WriteAllBytes(pngPath, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        return pngPath;
    }

    // ================================================================== body texture

    static void BodyTextures(out Texture2D albedoAsset, out Texture2D normalAsset)
    {
        Spec sp = cur;
        int S = TexSize;
        var groove = new float[S * S];
        var gold = new float[S * S];
        var paint = new float[S * S];
        var crack = new float[S * S];
        const float W = 0.0062f, GW = 0.0046f;
        rnd = new System.Random(sp.name.GetHashCode() & 0xffff);

        // --- every pattern: an inset frame (groove) with an inlaid line inside it, and the plinth band
        float lo = PlinthV + 0.03f, m0 = 0.035f, m1 = 0.052f;
        Stroke(groove, S, Rect(m0, lo, 1f - m0, 1f - m0), W, 1f);
        Stroke(groove, S, Rect(m1, lo + 0.017f, 1f - m1, 1f - m1), GW, 0.6f);
        Stroke(gold, S, Rect(m1, lo + 0.017f, 1f - m1, 1f - m1), GW * 0.75f, 1f);
        Stroke(groove, S, new[] { new Vector2(0f, 0.022f), new Vector2(1f, 0.022f) }, W * 0.8f, 0.9f);
        Stroke(groove, S, new[] { new Vector2(0f, 0.103f), new Vector2(1f, 0.103f) }, W * 0.8f, 0.9f);
        var zig = new List<Vector2>();
        for (float x = 0.02f; x <= 0.98f; x += 0.03f) { zig.Add(new Vector2(x, 0.038f)); zig.Add(new Vector2(x + 0.015f, 0.087f)); }
        Stroke(groove, S, zig.ToArray(), W * 0.6f, 0.75f);
        for (float x = 0.035f; x <= 0.98f; x += 0.06f) Dot(sp.pattern == Pattern.Zigzag ? paint : gold, S, new Vector2(x, 0.05f), 0.006f, 1f);

        switch (sp.pattern)
        {
            case Pattern.Key: KeyPattern(groove, gold, paint, S, W, GW); break;
            case Pattern.Zigzag: ZigPattern(groove, gold, paint, S, W, GW); break;
            case Pattern.Sun: SunPattern(groove, gold, paint, S, W, GW); break;
            case Pattern.Frost: FrostPattern(groove, gold, paint, S, W, GW); break;
            case Pattern.Vine: VinePattern(groove, gold, paint, S, W, GW); break;
        }

        // pits and hairline cracks
        int pits = Mathf.RoundToInt(16 * sp.lumps);
        for (int i = 0; i < pits; i++) Dot(groove, S, new Vector2(R(0.12f, 0.88f), R(0.22f, 0.85f)), R(0.004f, 0.009f), R(0.4f, 0.8f));
        int cracks = Mathf.RoundToInt(5 * sp.cracks);
        for (int i = 0; i < cracks; i++)
        {
            var pts = new List<Vector2>();
            Vector2 p = i % 2 == 0 ? new Vector2(R(0.07f, 0.2f), R(0.3f, 0.75f)) : new Vector2(R(0.8f, 0.93f), R(0.3f, 0.75f));
            float dir = R(0f, Mathf.PI * 2f);
            for (int k = 0; k < 8; k++) { pts.Add(p); dir += R(-0.7f, 0.7f); p += new Vector2(Mathf.Cos(dir), Mathf.Sin(dir)) * R(0.008f, 0.018f); }
            Stroke(crack, S, pts.ToArray(), 0.002f, 1f);
        }

        // compose
        var height = new float[S * S];
        var albedo = new Color[S * S];
        Color inlayC = sp.inlay, paintC = sp.paint;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                int i = y * S + x;
                float u = x / (float)S, v = y / (float)S;
                float lumps = Fbm(u * 6f, v * 6f, 3) - 0.5f;
                float grain = Mathf.PerlinNoise(u * 90f + 3f, v * 90f + 7f) - 0.5f;
                float g = groove[i], au = gold[i], pa = paint[i], cr = crack[i];
                height[i] = lumps * sp.lumps + grain * 0.06f - g - cr * 0.4f + au * 0.25f + pa * 0.1f;

                float mott = Fbm(u * 4f + 11f, v * 4f + 5f, 3);
                Color col = Color.Lerp(sp.bodyDark, sp.body, Sstep(0.25f, 0.72f, mott));
                col = Color.Lerp(col, sp.speck, Mathf.Clamp01((Mathf.PerlinNoise(u * 140f, v * 140f) - 0.7f) * 3f) * 0.45f);
                col *= 1f + grain * 0.05f;
                col *= Mathf.Lerp(1f, 0.66f, g * (1f - au) * (1f - pa));
                col *= Mathf.Lerp(1f, 0.6f, cr);
                col = Color.Lerp(col, paintC * (0.92f + 0.12f * Mathf.PerlinNoise(u * 50f, v * 50f)), pa);
                col = Color.Lerp(col, inlayC * (0.88f + 0.25f * Mathf.PerlinNoise(u * 60f, v * 60f)), au);
                col.a = Mathf.Lerp(sp.bodyGloss, 1f, Mathf.Max(au, pa * 0.75f));
                albedo[i] = col;
            }
        var normals = new Color[S * S];
        const float strength = 5f;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float hl = height[y * S + Mathf.Max(0, x - 1)], hr = height[y * S + Mathf.Min(S - 1, x + 1)];
                float hd = height[Mathf.Max(0, y - 1) * S + x], hu = height[Mathf.Min(S - 1, y + 1) * S + x];
                var n = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                normals[y * S + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        var at = new Texture2D(S, S, TextureFormat.RGBA32, true);
        at.SetPixels(albedo); at.Apply();
        var nt = new Texture2D(S, S, TextureFormat.RGBA32, true);
        nt.SetPixels(normals); nt.Apply();
        albedoAsset = SaveTex(at, "T_" + sp.name + "_Body_Albedo", false);
        normalAsset = SaveTex(nt, "T_" + sp.name + "_Body_Normal", true);
    }

    static Vector2[] Rect(float x0, float y0, float x1, float y1) =>
        new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1), new Vector2(x0, y0) };

    static Vector2[] Mirror(Vector2[] a) { var o = new Vector2[a.Length]; for (int i = 0; i < a.Length; i++) o[i] = new Vector2(1f - a[i].x, a[i].y); return o; }

    // Duo: Greek-key fretwork in the corners, a gold chevron top, an upright triangle bottom, pink enamel diamonds.
    static void KeyPattern(float[] groove, float[] gold, float[] paint, int S, float W, float GW)
    {
        Vector2[][] key =
        {
            new[] { new Vector2(0f, 2.6f), new Vector2(0f, 0f), new Vector2(2.6f, 0f) },
            new[] { new Vector2(0.55f, 0.55f), new Vector2(2.0f, 0.55f), new Vector2(2.0f, 2.0f), new Vector2(0.55f, 2.0f), new Vector2(0.55f, 1.05f), new Vector2(1.5f, 1.05f), new Vector2(1.5f, 1.5f), new Vector2(1.05f, 1.5f) },
            new[] { new Vector2(2.6f, 0f), new Vector2(2.6f, 0.5f), new Vector2(3.6f, 0.5f) },
            new[] { new Vector2(0f, 2.6f), new Vector2(0.5f, 2.6f), new Vector2(0.5f, 3.6f) },
        };
        float m = 0.075f, s = 0.062f, lo = PlinthV + 0.055f;
        var corners = new[] { new Vector4(m, 1f - m, 1f, -1f), new Vector4(1f - m, 1f - m, -1f, -1f), new Vector4(m, lo, 1f, 1f), new Vector4(1f - m, lo, -1f, 1f) };
        foreach (Vector4 cn in corners)
        {
            foreach (var line in key) Stroke(groove, S, Map(line, cn, s), W, 1f);
            Stroke(gold, S, Map(new[] { new Vector2(2.6f, 0.5f), new Vector2(3.6f, 0.5f) }, cn, s), GW * 0.8f, 1f);
            Stroke(gold, S, Map(new[] { new Vector2(0.5f, 2.6f), new Vector2(0.5f, 3.6f) }, cn, s), GW * 0.8f, 1f);
            Vector2 d = new Vector2(cn.x + cn.z * 1.27f * s, cn.y + cn.w * 1.27f * s);
            Dot(paint, S, d, 0.012f, 1f);
        }
        Stroke(groove, S, new[] { new Vector2(0.38f, 0.93f), new Vector2(0.5f, 0.82f), new Vector2(0.62f, 0.93f) }, W, 1f);
        Stroke(gold, S, new[] { new Vector2(0.43f, 0.915f), new Vector2(0.5f, 0.85f), new Vector2(0.57f, 0.915f) }, GW, 1f);
        float b0 = PlinthV + 0.04f;
        Stroke(groove, S, new[] { new Vector2(0.38f, b0), new Vector2(0.5f, b0 + 0.12f), new Vector2(0.62f, b0) }, W, 1f);
        Stroke(gold, S, new[] { new Vector2(0.43f, b0 + 0.012f), new Vector2(0.5f, b0 + 0.085f), new Vector2(0.57f, b0 + 0.012f) }, GW, 1f);
        for (int sd = -1; sd <= 1; sd += 2)
        {
            Dot(paint, S, new Vector2(0.5f + sd * 0.17f, 0.9f), 0.011f, 1f);
            Dot(gold, S, new Vector2(0.5f + sd * 0.22f, 0.9f), 0.006f, 1f);
        }
    }

    // Jinx: cyan lightning zigzags along the top and bottom bands, yellow enamel diamonds in the corners, polka dots.
    static void ZigPattern(float[] groove, float[] gold, float[] paint, int S, float W, float GW)
    {
        foreach (float yb in new[] { 0.9f, PlinthV + 0.075f })
        {
            var z = new List<Vector2>();
            for (float x = 0.12f; x <= 0.88f; x += 0.05f) { z.Add(new Vector2(x, yb - 0.018f)); z.Add(new Vector2(x + 0.025f, yb + 0.018f)); }
            Stroke(groove, S, z.ToArray(), W * 1.1f, 0.8f);
            Stroke(gold, S, z.ToArray(), GW * 0.8f, 1f);
        }
        var corners = new[] { new Vector2(0.11f, 0.89f), new Vector2(0.89f, 0.89f), new Vector2(0.11f, PlinthV + 0.08f), new Vector2(0.89f, PlinthV + 0.08f) };
        foreach (Vector2 c in corners)
        {
            var dia = new[] { c + new Vector2(0f, 0.04f), c + new Vector2(0.04f, 0f), c + new Vector2(0f, -0.04f), c + new Vector2(-0.04f, 0f), c + new Vector2(0f, 0.04f) };
            Stroke(groove, S, dia, W, 1f);
            Stroke(paint, S, new[] { c, c + new Vector2(0.0001f, 0f) }, 0.022f, 1f);
            Dot(gold, S, c, 0.007f, 1f);
        }
        for (int i = 0; i < 26; i++)
        {
            Vector2 p = new Vector2(R(0.1f, 0.9f), R(0.25f, 0.82f));
            bool edge = p.x < 0.18f || p.x > 0.82f;
            if (!edge) continue;
            Dot(paint, S, p, R(0.006f, 0.011f), 1f);
        }
    }

    // Solara: quarter sun-bursts radiating from the corners, a stepped turquoise Aztec band on top, triangles below.
    static void SunPattern(float[] groove, float[] gold, float[] paint, int S, float W, float GW)
    {
        var corners = new[] { new Vector4(0.07f, 0.93f, 1f, -1f), new Vector4(0.93f, 0.93f, -1f, -1f), new Vector4(0.07f, PlinthV + 0.045f, 1f, 1f), new Vector4(0.93f, PlinthV + 0.045f, -1f, 1f) };
        foreach (Vector4 c in corners)
        {
            Vector2 o = new Vector2(c.x, c.y);
            for (int k = 0; k < 7; k++)
            {
                float a = (k + 0.5f) / 7f * Mathf.PI * 0.5f;
                Vector2 d = new Vector2(c.z * Mathf.Cos(a), c.w * Mathf.Sin(a));
                float len = k % 2 == 0 ? 0.15f : 0.1f;
                Stroke(groove, S, new[] { o + d * 0.035f, o + d * len }, W * 0.85f, 1f);
                if (k % 2 == 0) Stroke(gold, S, new[] { o + d * 0.04f, o + d * (len - 0.01f) }, GW * 0.7f, 1f);
            }
            Dot(paint, S, o + new Vector2(c.z, c.w) * 0.012f, 0.02f, 1f);
        }
        var step = new List<Vector2>();
        float y0 = 0.885f, h = 0.022f;
        float[] xs = { 0.2f, 0.26f, 0.32f, 0.38f, 0.44f, 0.56f, 0.62f, 0.68f, 0.74f, 0.8f };
        step.Add(new Vector2(0.2f, y0));
        for (int i = 0; i < 4; i++) { step.Add(new Vector2(xs[i + 1], y0 + h * i)); step.Add(new Vector2(xs[i + 1], y0 + h * (i + 1))); }
        for (int i = 4; i >= 1; i--)
        {
            float x = 0.56f + (4 - i) * 0.06f;
            step.Add(new Vector2(x, y0 + h * i)); step.Add(new Vector2(x, y0 + h * (i - 1)));
        }
        step.Add(new Vector2(0.8f, y0));
        Stroke(groove, S, step.ToArray(), W, 1f);
        Stroke(paint, S, step.ToArray(), GW * 1.1f, 1f);
        float b0 = PlinthV + 0.05f;
        for (int k = 0; k < 7; k++)
        {
            float x = 0.29f + k * 0.07f;
            var tri = new[] { new Vector2(x - 0.025f, b0), new Vector2(x, b0 + 0.04f), new Vector2(x + 0.025f, b0), new Vector2(x - 0.025f, b0) };
            Stroke(groove, S, tri, W * 0.8f, 0.9f);
            Dot(k % 2 == 0 ? paint : gold, S, new Vector2(x, b0 + 0.014f), 0.007f, 1f);
        }
    }

    // Glacio: snowflake glyphs in the corners, frost facets cutting in from the edges, blue enamel dots.
    static void FrostPattern(float[] groove, float[] gold, float[] paint, int S, float W, float GW)
    {
        var centres = new[] { new Vector2(0.14f, 0.86f), new Vector2(0.86f, 0.86f), new Vector2(0.14f, PlinthV + 0.11f), new Vector2(0.86f, PlinthV + 0.11f) };
        foreach (Vector2 c in centres)
        {
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f + Mathf.PI / 6f;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 n = new Vector2(-d.y, d.x);
                Stroke(groove, S, new[] { c, c + d * 0.07f }, W * 0.8f, 1f);
                Stroke(gold, S, new[] { c + d * 0.008f, c + d * 0.066f }, GW * 0.6f, 1f);
                Vector2 b = c + d * 0.042f;
                Stroke(groove, S, new[] { b, b + (d + n) * 0.016f }, W * 0.6f, 0.9f);
                Stroke(groove, S, new[] { b, b + (d - n) * 0.016f }, W * 0.6f, 0.9f);
            }
            Dot(paint, S, c, 0.012f, 1f);
        }
        // facets: straight cuts from the frame inward, meeting at shallow angles
        for (int i = 0; i < 10; i++)
        {
            bool left = i % 2 == 0;
            Vector2 a = new Vector2(left ? 0.055f : 0.945f, R(0.3f, 0.72f));
            Vector2 b = a + new Vector2((left ? 1f : -1f) * R(0.05f, 0.11f), R(-0.07f, 0.07f));
            Stroke(groove, S, new[] { a, b, b + new Vector2(0f, R(-0.05f, 0.05f)) }, W * 0.5f, 0.55f);
        }
        for (float x = 0.3f; x <= 0.71f; x += 0.08f) { Dot(paint, S, new Vector2(x, 0.905f), 0.007f, 1f); Dot(gold, S, new Vector2(x + 0.04f, 0.905f), 0.005f, 1f); }
    }

    // Bloom: vines along the top and bottom with leaves, little pink flowers in the corners and along the vines.
    static void VinePattern(float[] groove, float[] gold, float[] paint, int S, float W, float GW)
    {
        foreach (float yb in new[] { 0.9f, PlinthV + 0.07f })
        {
            var vine = new List<Vector2>();
            for (float x = 0.08f; x <= 0.921f; x += 0.01f) vine.Add(new Vector2(x, yb + Mathf.Sin(x * 28f) * 0.015f));
            Stroke(groove, S, vine.ToArray(), W * 0.9f, 1f);
            for (float x = 0.12f; x <= 0.88f; x += 0.065f)
            {
                float y = yb + Mathf.Sin(x * 28f) * 0.015f;
                float up = Mathf.Cos(x * 28f) > 0f ? 1f : -1f;
                Vector2 b = new Vector2(x, y), tip = b + new Vector2(0.022f, up * 0.03f);
                Stroke(groove, S, new[] { b, (b + tip) * 0.5f + new Vector2(-0.008f, up * 0.004f), tip }, W * 0.7f, 0.9f);
                Stroke(gold, S, new[] { b + (tip - b) * 0.2f, b + (tip - b) * 0.8f }, GW * 0.9f, 1f);
            }
        }
        var flowers = new List<Vector2> { new Vector2(0.12f, 0.84f), new Vector2(0.88f, 0.84f), new Vector2(0.12f, PlinthV + 0.13f), new Vector2(0.88f, PlinthV + 0.13f), new Vector2(0.5f, 0.92f) };
        foreach (Vector2 c in flowers)
        {
            for (int k = 0; k < 5; k++)
            {
                float a = k * Mathf.PI * 0.4f;
                Dot(paint, S, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.016f, 0.011f, 1f);
                Dot(groove, S, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.016f, 0.013f, 0.35f);
            }
            Dot(gold, S, c, 0.009f, 1f);
        }
    }

    static Vector2[] Map(Vector2[] line, Vector4 corner, float s)
    {
        var o = new Vector2[line.Length];
        for (int i = 0; i < line.Length; i++) o[i] = new Vector2(corner.x + corner.z * line[i].x * s, corner.y + corner.w * line[i].y * s);
        return o;
    }

    static void Stroke(float[] buf, int S, Vector2[] pts, float width, float depth)
    {
        for (int k = 0; k < pts.Length - 1; k++)
        {
            Vector2 a = pts[k] * S, b = pts[k + 1] * S;
            float w = width * S;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - w - 1)), x1 = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + w + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - w - 1)), y1 = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + w + 1));
            Vector2 ab = b - a;
            float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    float d = (p - (a + ab * t)).magnitude / w;
                    if (d >= 1f) continue;
                    float prof = depth * Mathf.Sqrt(1f - d * d);
                    int i = y * S + x;
                    if (prof > buf[i]) buf[i] = prof;
                }
        }
    }

    static void Dot(float[] buf, int S, Vector2 c, float r, float depth) => Stroke(buf, S, new[] { c, c + new Vector2(0.0001f, 0f) }, r, depth);

    static float Sstep(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

    static float Fbm(float x, float y, int oct)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < oct; o++) { sum += Mathf.PerlinNoise(x, y) * amp; norm += amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
        return sum / norm;
    }

    static Texture2D IrisTexture(int S)
    {
        Spec sp = cur;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        var px = new Color[S * S];
        Color pupil = new Color(0.04f, 0.03f, 0.05f);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Atan2(v, u);
                float fib = Mathf.PerlinNoise((a + Mathf.PI) * 9f, r * 4f) * 0.6f + Mathf.PerlinNoise((a + Mathf.PI) * 31f, r * 9f) * 0.4f;
                Color c = Color.Lerp(sp.irisMid, sp.irisLight, Sstep(0.85f, 0.5f, r) * 0.8f);
                c = Color.Lerp(c, sp.irisInner, Sstep(0.55f, 0.4f, r));
                c *= 0.85f + 0.35f * fib;
                c = Color.Lerp(c, sp.irisOuter, Sstep(0.86f, 0.99f, r));
                c = Color.Lerp(c, pupil, Sstep(0.39f, 0.35f, r));
                c.a = 1f;
                px[y * S + x] = c;
            }
        t.SetPixels(px); t.Apply();
        return t;
    }

    static Texture2D Gradient(Color root, Color mid, Color tip)
    {
        var t = new Texture2D(4, 64, TextureFormat.RGBA32, true);
        var px = new Color[4 * 64];
        for (int y = 0; y < 64; y++)
        {
            float k = y / 63f;
            Color c = k < 0.55f ? Color.Lerp(root, mid, Sstep(0f, 0.55f, k)) : Color.Lerp(mid, tip, Sstep(0.55f, 1f, k));
            c.a = 1f;
            for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
        }
        t.SetPixels(px); t.Apply();
        return t;
    }

    static Texture2D SaveTex(Texture2D t, string name, bool normal)
    {
        string path = Dir + "/Textures/" + name + ".png";
        System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = !normal;
        imp.alphaIsTransparency = false;
        imp.mipmapEnabled = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.anisoLevel = 4;
        imp.maxTextureSize = 1024;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ================================================================== materials

    static Material Carved(string part, Color col, Texture tex, Texture bumpTex, float bump, float relief, float gloss, float power, float rim, float bright)
    {
        var m = LoadOrNewMat(part, carved);
        col.a = 1f;
        m.SetColor("_BaseColor", col);
        m.SetTexture("_BaseMap", tex);
        m.SetTexture("_BumpMap", bumpTex);
        m.SetFloat("_BumpScale", bump);
        m.SetFloat("_Relief", relief);
        m.SetFloat("_ToneAmount", 0.75f);
        m.SetFloat("_Gloss", gloss);
        m.SetFloat("_GlossPower", power);
        m.SetFloat("_Rim", rim);
        m.SetFloat("_Brightness", bright);
        m.SetFloat("_ShadeShade", 0.8f);    // brighter than Heech: the shaded sides stay colourful
        m.SetFloat("_BottomShade", 0.62f);
        m.SetFloat("_Cull", (float)CullMode.Back);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Flat(string part, Color c, float tone)
    {
        var m = LoadOrNewMat(part, flat);
        c.a = 1f;
        m.SetColor("_BaseColor", c);
        m.SetFloat("_ToneAmount", tone);
        m.SetFloat("_Cull", (float)CullMode.Back);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material LoadOrNewMat(string part, Shader shader)
    {
        string path = Dir + "/Materials/M_" + cur.name + "_" + part + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != shader) m.shader = shader;
        return m;
    }

    // ================================================================== objects

    static Transform Pivot(Transform parent, string name, Vector3 pos, Vector3 euler)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        else SceneManager.MoveGameObjectToScene(go, preview);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        return go.transform;
    }

    static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos)
    {
        Transform t = Pivot(parent, name, pos, Vector3.zero);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = t.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        Quiet(r);
        return t;
    }

    static void Quiet(Renderer r)
    {
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

    // ================================================================== meshes

    static Mesh SaveMesh(Mesh mesh)
    {
        string path = Dir + "/Meshes/" + mesh.name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        existing.Clear();
        EditorUtility.CopySerialized(mesh, existing);
        existing.name = mesh.name;
        Object.DestroyImmediate(mesh);
        return existing;
    }

    // A box with rounded edges, one 0..1 UV square per side. Never named "Cube" (SkinApplier re-skins those).
    static Mesh RBox(string name, Vector3 size, float radius, int segs)
    {
        Vector3 h = size * 0.5f;
        float r = Mathf.Min(radius, Mathf.Min(h.x, Mathf.Min(h.y, h.z)));
        Vector3 inner = h - Vector3.one * r;
        var v = new List<Vector3>(); var nm = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 n in normals)
        {
            Vector3 U = Mathf.Abs(n.x) > 0.5f ? Vector3.forward : Vector3.right;
            Vector3 V = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
            float hn = Mathf.Abs(Vector3.Dot(h, n)), hu = Mathf.Abs(Vector3.Dot(h, U)), hv = Mathf.Abs(Vector3.Dot(h, V));
            float[] cu = Coords(hu, r, segs, 10), cv = Coords(hv, r, segs, 10);
            int b = v.Count, nu = cu.Length;
            for (int j = 0; j < cv.Length; j++)
                for (int i = 0; i < nu; i++)
                {
                    Vector3 p = n * hn + U * cu[i] + V * cv[j];
                    Vector3 q = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                    Vector3 d = p - q;
                    Vector3 nn = d.sqrMagnitude > 1e-12f ? d.normalized : n;
                    v.Add(q + nn * r);
                    nm.Add(nn);
                    float uu = cu[i] / (2f * hu) + 0.5f;
                    if (Vector3.Dot(Vector3.Cross(n, U), V) > 0f) uu = 1f - uu;
                    uv.Add(new Vector2(uu, cv[j] / (2f * hv) + 0.5f));
                }
            bool front = Vector3.Dot(Vector3.Cross(U, V), n) > 0f;
            for (int j = 0; j < cv.Length - 1; j++)
                for (int i = 0; i < nu - 1; i++)
                {
                    int a = b + j * nu + i, bb = a + 1, c = a + nu, dd = c + 1;
                    if (front) { tri.Add(a); tri.Add(bb); tri.Add(c); tri.Add(bb); tri.Add(dd); tri.Add(c); }
                    else { tri.Add(a); tri.Add(c); tri.Add(bb); tri.Add(bb); tri.Add(c); tri.Add(dd); }
                }
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetNormals(nm); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    static float[] Coords(float half, float r, int segs, int flatDiv)
    {
        var list = new List<float>();
        float flatH = half - r;
        for (int k = segs; k >= 1; k--) list.Add(-flatH - r * Mathf.Sin(Mathf.PI * 0.5f * k / segs));
        for (int k = 0; k <= flatDiv; k++) list.Add(Mathf.Lerp(-flatH, flatH, k / (float)flatDiv));
        for (int k = 1; k <= segs; k++) list.Add(flatH + r * Mathf.Sin(Mathf.PI * 0.5f * k / segs));
        return list.ToArray();
    }

    static void RemapPlinthUV(Mesh m)
    {
        var uv = new List<Vector2>();
        m.GetUVs(0, uv);
        for (int i = 0; i < uv.Count; i++) uv[i] = new Vector2(uv[i].x, Mathf.Lerp(0.008f, PlinthV - 0.008f, uv[i].y));
        m.SetUVs(0, uv);
        m.RecalculateTangents();
    }

    static Mesh Torus(string name, float R, float r, int ringSegs, int tubeSegs)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int i = 0; i <= ringSegs; i++)
        {
            float a = 2f * Mathf.PI * i / ringSegs;
            Vector3 c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            for (int j = 0; j <= tubeSegs; j++)
            {
                float b = 2f * Mathf.PI * j / tubeSegs;
                v.Add(c * (R + r * Mathf.Cos(b)) + Vector3.forward * (r * Mathf.Sin(b)));
                uv.Add(new Vector2(i / (float)ringSegs, j / (float)tubeSegs));
            }
        }
        int row = tubeSegs + 1;
        for (int i = 0; i < ringSegs; i++)
            for (int j = 0; j < tubeSegs; j++)
            {
                int a = i * row + j, b = a + row, c = a + 1, d = b + 1;
                tri.Add(a); tri.Add(c); tri.Add(b);
                tri.Add(b); tri.Add(c); tri.Add(d);
            }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        Vector3[] vv = mesh.vertices, n = mesh.normals;
        Vector3 c0 = new Vector3(vv[0].x, vv[0].y, 0f).normalized * R;
        if (Vector3.Dot(n[0], vv[0] - c0) < 0f) FlipTris(mesh);
        mesh.RecalculateBounds();
        return mesh;
    }

    static void FlipTris(Mesh mesh)
    {
        int[] t = mesh.triangles;
        for (int i = 0; i < t.Length; i += 3) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
        mesh.triangles = t;
        mesh.RecalculateNormals();
    }

    // A round cap of diameter 1 in the XZ plane bulging h along +Y (h = 0: a flat disc).
    static Mesh Cap(string name, float h, int sides, int rings)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        v.Add(new Vector3(0f, h, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
        for (int r = 1; r <= rings; r++)
        {
            float rad = 0.5f * r / rings;
            float y = h * (1f - (rad / 0.5f) * (rad / 0.5f));
            for (int s = 0; s < sides; s++)
            {
                float a = 2f * Mathf.PI * s / sides;
                float x = Mathf.Cos(a) * rad, z = Mathf.Sin(a) * rad;
                v.Add(new Vector3(x, y, z));
                uv.Add(new Vector2(x + 0.5f, z + 0.5f));
            }
        }
        for (int s = 0; s < sides; s++) { tri.Add(0); tri.Add(1 + (s + 1) % sides); tri.Add(1 + s); }
        for (int r = 1; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = 1 + (r - 1) * sides + s, b = 1 + (r - 1) * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                tri.Add(a); tri.Add(b); tri.Add(c);
                tri.Add(b); tri.Add(d); tri.Add(c);
            }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        if (mesh.normals[0].y < 0f) FlipTris(mesh);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    // A flat triangle plate pointing +Y (1 wide, 1 tall, 1 deep before scaling), flat-shaded.
    static Mesh TriPlate(string name)
    {
        Vector3[] f = { new Vector3(0f, 0.5f, 0.5f), new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f) };
        var v = new List<Vector3>(); var tri = new List<int>();
        void Face(Vector3 a, Vector3 b, Vector3 c) { int i = v.Count; v.Add(a); v.Add(b); v.Add(c); tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); }
        Vector3 back = new Vector3(0f, 0f, -1f);
        Face(f[0], f[2], f[1]);                                  // front (+Z)
        Face(f[0] + back, f[1] + back, f[2] + back);             // back
        for (int k = 0; k < 3; k++)
        {
            Vector3 a = f[k], b = f[(k + 1) % 3];
            Face(a, b, b + back); Face(a, b + back, a + back);
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        // the front must face +Z
        if (mesh.normals[0].z < 0f) FlipTris(mesh);
        mesh.RecalculateBounds();
        return mesh;
    }

    // A hexagonal ice crystal: prism radius 0.5 from y 0 to 0.68, a pointed tip at y 1. Flat facets; v = height.
    static Mesh Crystal(string name)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(0f, a.y)); uv.Add(new Vector2(1f, b.y)); uv.Add(new Vector2(1f, c.y)); uv.Add(new Vector2(0f, d.y));
            tri.Add(i); tri.Add(i + 2); tri.Add(i + 1); tri.Add(i); tri.Add(i + 3); tri.Add(i + 2);
        }
        const float top = 0.68f;
        Vector3 tip = new Vector3(0f, 1f, 0f);
        for (int k = 0; k < 6; k++)
        {
            float a0 = k * Mathf.PI / 3f, a1 = (k + 1) * Mathf.PI / 3f;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f), p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
            Vector3 q0 = p0 + Vector3.up * top, q1 = p1 + Vector3.up * top;
            Quad(p0, p1, q1, q0);
            int i = v.Count; v.Add(q0); v.Add(q1); v.Add(tip);
            uv.Add(new Vector2(0f, top)); uv.Add(new Vector2(1f, top)); uv.Add(new Vector2(0.5f, 1f));
            tri.Add(i); tri.Add(i + 2); tri.Add(i + 1);
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        // side facet 0 must face outward
        Vector3 c = (v[0] + v[1]) * 0.5f; c.y = 0f;
        if (Vector3.Dot(mesh.normals[0], c) < 0f) FlipTris(mesh);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh ToothMesh(string name)
    {
        Mesh m = RBox(name, new Vector3(1f, 1f, 1f), 0.38f, 3);
        var v = new List<Vector3>();
        m.GetVertices(v);
        for (int i = 0; i < v.Count; i++) v[i] = new Vector3(v[i].x * 0.9f, v[i].y - 0.5f, v[i].z);
        m.SetVertices(v);
        m.RecalculateBounds();
        return m;
    }

    // A flame lock: a tapered horn 1 long along +Y, slightly S-shaped, its tip curling toward +Z. v = root -> tip.
    static Mesh Lock(string name, float curl, float back)
    {
        const int sides = 12, rings = 14;
        Vector3 p0 = Vector3.zero, p1 = new Vector3(0f, 0.42f, back), p2 = new Vector3(0f, 0.8f, curl * 0.25f), p3 = new Vector3(0f, 0.95f, curl);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings;
            Vector3 c = Bez(p0, p1, p2, p3, t);
            Vector3 T = (Bez(p0, p1, p2, p3, Mathf.Min(1f, t + 0.01f)) - Bez(p0, p1, p2, p3, Mathf.Max(0f, t - 0.01f))).normalized;
            Vector3 X = Vector3.right;
            Vector3 Nn = Vector3.Cross(T, X).normalized;
            float rad = 0.16f * Mathf.Pow(1f - Mathf.Pow(t, 1.7f), 0.75f) * (1f + 0.15f * Mathf.Sin(t * Mathf.PI));
            if (r == rings) rad = 0f;
            for (int s = 0; s <= sides; s++)
            {
                float a = 2f * Mathf.PI * s / sides;
                v.Add(c + X * (Mathf.Cos(a) * rad) + Nn * (Mathf.Sin(a) * rad * 0.72f));
                uv.Add(new Vector2(s / (float)sides, t));
            }
        }
        int row = sides + 1;
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = r * row + s, b = a + 1, c = a + row, d = c + 1;
                tri.Add(a); tri.Add(c); tri.Add(b);
                tri.Add(b); tri.Add(c); tri.Add(d);
            }
        int centre = v.Count;
        v.Add(Vector3.zero); uv.Add(new Vector2(0.5f, 0f));
        for (int s = 0; s < sides; s++) { tri.Add(centre); tri.Add(s); tri.Add(s + 1); }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        Vector3[] nv = mesh.normals;
        int probe = (rings / 2) * row;
        Vector3 cMid = Bez(p0, p1, p2, p3, (rings / 2) / (float)rings);
        if (Vector3.Dot(nv[probe], v[probe] - cMid) < 0f) FlipTris(mesh);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Vector3 Bez(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
