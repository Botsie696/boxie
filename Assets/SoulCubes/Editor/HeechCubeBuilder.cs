using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Soul Cubes > Build Heech (Cyclops Totem): the terracotta cyclops totem from the concept image - a carved clay
/// cube (Greek-key fretwork in the corners, gold-inlaid chevrons top and bottom, a zigzag plinth, pits and hairline cracks,
/// all baked into generated albedo + normal maps), one big glossy amber eye in a raised socket, spiky dark-brown flame
/// hair and flame brows, a wide toothy grin with raised lips and a little "H333CH" speech badge.
/// It is a SoulCharacter, so it behaves like the totem / the other soul cubes: blinks, the pupil looks down the leg and
/// swings to corners, the face hops to whichever side is turned to the camera (inside a blink), it squashes, the hair sways,
/// and it pulls faces (grin, smirk, whoa, surprise, wince on a crash...).
/// Output: Assets/Characters/Prefabs/Soul_Heech.prefab, assets under Assets/SoulCubes/Heech, the CubeSkin
/// Assets/SoulCubes/Skins/Skin_soul_heech.asset, appended to the shop's SkinCatalog. Re-runnable (overwrites its own assets).
/// </summary>
public static class HeechCubeBuilder
{
    const string N = "Heech";
    const string Root = "Assets/SoulCubes/Heech";
    const string TexDir = Root + "/Textures", MeshDir = Root + "/Meshes", MatDir = Root + "/Materials";
    const string PrefabPath = "Assets/Characters/Prefabs/Soul_Heech.prefab";
    const string SkinPath = "Assets/SoulCubes/Skins/Skin_soul_heech.asset";
    const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";
    const string FontPath = "Assets/Checkpoints/Fonts/Sniglet-ExtraBold SDF.asset";
    const int TexSize = 1024;
    const float PlinthV = 0.125f;   // the bottom band of the body texture, worn by the plinth

    static readonly Color Clay = new Color(0.9f, 0.41f, 0.26f);
    static readonly Color ClayDark = new Color(0.8f, 0.33f, 0.2f);
    static readonly Color Gold = new Color(0.96f, 0.75f, 0.36f);

    static Scene preview;
    static Shader carved, flat;
    static Mesh sphere;

    [MenuItem("Tools/Soul Cubes/Build Heech (Cyclops Totem)")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Heech: leave Play mode first."); return; }
        foreach (string d in new[] { Root, TexDir, MeshDir, MatDir, "Assets/SoulCubes/Skins", "Assets/Characters/Prefabs" }) EnsureFolder(d);
        carved = Shader.Find("SoulCubes/SoulCarved");
        flat = Shader.Find("SoulCubes/SoulFlat");
        if (carved == null || flat == null) { Debug.LogError("Heech: SoulCarved / SoulFlat shader missing."); return; }
        sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");

        // ---------------------------------------------------------------- textures
        BodyTextures(out Texture2D bodyAlbedo, out Texture2D bodyNormal);
        Texture2D iris = SaveTex(IrisTexture(256), "T_Heech_Iris", false);
        Texture2D hairGrad = SaveTex(HairGradient(), "T_Heech_HairGradient", false);

        // ---------------------------------------------------------------- materials
        Material body = Carved("Body", Color.white, bodyAlbedo, bodyNormal, bump: 1.1f, relief: 1f, gloss: 0.35f, power: 28f, rim: 0.12f, bright: 1.12f);
        Material clay = Carved("Clay", Clay, null, null, 0f, 0f, 0.12f, 16f, 0.12f, 1.12f);
        Material lipsMat = Carved("Lips", Clay * 1.04f, null, null, 0f, 0f, 0.15f, 16f, 0.1f, 1.12f);
        lipsMat.SetFloat("_Cull", (float)CullMode.Off);
        Material cheek = Carved("Cheek", new Color(0.92f, 0.43f, 0.28f), null, null, 0f, 0f, 0.15f, 16f, 0.12f, 1.12f);
        Material hair = Carved("Hair", Color.white, hairGrad, null, 0f, 0f, 0.75f, 22f, 0.22f, 1.05f);
        hair.SetFloat("_ToneAmount", 0.7f);
        Material white = Carved("EyeWhite", new Color(0.99f, 0.96f, 0.92f), null, null, 0f, 0f, 0.9f, 70f, 0.05f, 1.05f);
        white.SetFloat("_ToneAmount", 0.25f);
        Material irisMat = Carved("Iris", Color.white, iris, null, 0f, 0f, 0.6f, 90f, 0f, 1.08f);
        irisMat.SetFloat("_ToneAmount", 0.15f);
        Material teeth = Carved("Teeth", new Color(0.98f, 0.95f, 0.88f), null, null, 0f, 0f, 0.5f, 40f, 0.05f, 1.05f);
        teeth.SetFloat("_ToneAmount", 0.35f);
        Material badge = Carved("Badge", new Color(0.98f, 0.96f, 0.92f), null, null, 0f, 0f, 0.4f, 40f, 0f, 1.05f);
        badge.SetFloat("_ToneAmount", 0.3f);
        Material ink = Flat("Ink", new Color(0.24f, 0.09f, 0.07f), 0.2f);
        Material mouthIn = Flat("Mouth", new Color(0.3f, 0.07f, 0.06f), 0.2f);
        mouthIn.SetFloat("_Cull", (float)CullMode.Off);
        Material shine = Flat("Shine", Color.white, 0f);

        // ---------------------------------------------------------------- meshes
        Mesh bodyMesh = SaveMesh(RBox("Heech_Body", Vector3.one, 0.07f, 4));
        Mesh plinth = RBox("Heech_Plinth", new Vector3(1.035f, 0.13f, 1.035f), 0.035f, 3);
        RemapPlinthUV(plinth);
        plinth = SaveMesh(plinth);
        Mesh socket = SaveMesh(Torus("Heech_Socket", 0.5f, 0.075f, 40, 12));
        Mesh irisCap = SaveMesh(Cap("Heech_IrisCap", 0.018f, 32, 8));
        Mesh disc = SaveMesh(Cap("Heech_Disc", 0f, 32, 2));
        Mesh tooth = SaveMesh(ToothMesh("Heech_Tooth"));
        Mesh browLock = SaveMesh(Lock("Heech_BrowLock", 0.18f, 0.02f));
        Mesh[] locks = { SaveMesh(Lock("Heech_Lock_A", 0.5f, -0.14f)), SaveMesh(Lock("Heech_Lock_B", 0.75f, -0.2f)), SaveMesh(Lock("Heech_Lock_C", 1.0f, -0.1f)) };

        preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("Soul_Heech");
            SceneManager.MoveGameObjectToScene(root, preview);
            var c = root.AddComponent<SoulCharacter>();
            Transform rig = Pivot(root.transform, "Rig", Vector3.zero, Vector3.zero);
            c.rig = rig;
            var bodyT = Part(rig, "Body", bodyMesh, body, Vector3.zero);
            var bodyR = bodyT.GetComponent<MeshRenderer>();
            bodyR.shadowCastingMode = ShadowCastingMode.On;
            bodyR.receiveShadows = true;
            c.bodyRenderer = bodyR;
            Part(rig, "Plinth", plinth, body, new Vector3(0f, -0.5f + 0.065f, 0f));

            BuildFace(c, rig, clay, lipsMat, cheek, hair, white, irisMat, teeth, badge, ink, mouthIn, shine, socket, irisCap, disc, tooth, browLock);
            BuildHair(c, rig, hair, locks);

            // personality: a cocky, delighted grin, determined brows, a big round eye
            c.eyeOpen = 1f;
            c.browTilt = 9f;
            c.smile = 1f;
            c.mouthWidth = 0.72f;
            c.restMouthOpen = 0.7f;
            c.mouthCurve = 0.1f;
            c.mouthDrop = 0.19f;
            c.lipWidth = 0.034f;
            c.blinkEvery = new Vector2(2.2f, 5f);
            c.blinkSeconds = 0.14f;
            c.slowBlinkChance = 0.08f;
            c.yawnEvery = 0f;
            c.breathe = 0.02f;
            c.landSquash = 0.14f;
            c.cheekGlow = 0.85f;
            c.maxPupilOffset = 0.05f;
            c.expressiveness = 1f;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            SaveSkin(prefab, body);
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        AssetDatabase.SaveAssets();
        Debug.Log("Heech: built " + PrefabPath + " and added it to the shop (" + SkinPath + ").");
    }

    // ================================================================== face

    static void BuildFace(SoulCharacter c, Transform rig, Material clay, Material lipsMat, Material cheekMat, Material hair, Material white,
                          Material irisMat, Material teethMat, Material badgeMat, Material ink, Material mouthIn, Material shine,
                          Mesh socket, Mesh irisCap, Mesh disc, Mesh tooth, Mesh browLock)
    {
        Transform face = Pivot(rig, "Face", Vector3.zero, Vector3.zero);
        c.faceRoot = face;
        const float eyeY = 0.09f, eyeD = 0.52f, eyeDepth = 0.18f, irisD = 0.29f;
        float apex = 0.5f + eyeDepth * 0.5f;

        // the raised socket round the eye (stays put on a blink, so a closed eye reads as lids)
        var sock = Part(face, "Socket", socket, clay, new Vector3(0f, eyeY, 0.505f));
        sock.localScale = new Vector3(eyeD + 0.025f, eyeD + 0.02f, 0.55f);

        // the eyeball: a squashed sphere bulging out of the face; local z = up / down (SoulCharacter blinks on it)
        var w = Part(face, "EyeWhite", sphere, white, new Vector3(0f, eyeY, 0.5f));
        w.localRotation = Quaternion.Euler(90f, 0f, 0f);
        w.localScale = new Vector3(eyeD, eyeDepth, eyeD) * 0.5f;   // the built-in sphere is 2 wide

        // the amber iris (pupil baked in), a shallow cap hugging the eyeball
        var ir = Part(face, "Iris", irisCap, irisMat, new Vector3(0f, eyeY, apex - 0.003f));
        ir.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ir.localScale = new Vector3(irisD, 1f, irisD);
        var s1 = Part(face, "Shine", disc, shine, new Vector3(-irisD * 0.2f, eyeY + irisD * 0.22f, apex + 0.016f));
        s1.localRotation = Quaternion.Euler(90f, 0f, 0f);
        s1.localScale = new Vector3(irisD * 0.26f, 1f, irisD * 0.2f);
        var s2 = Part(face, "Shine2", disc, shine, new Vector3(irisD * 0.2f, eyeY - irisD * 0.18f, apex + 0.016f));
        s2.localRotation = Quaternion.Euler(90f, 0f, 0f);
        s2.localScale = new Vector3(irisD * 0.11f, 1f, irisD * 0.11f);

        // flame brows: a fan of flattened locks per side, lying on the face, sweeping out and up
        var brows = new List<Transform>();
        for (int side = -1; side <= 1; side += 2)
        {
            Transform b = Pivot(face, side < 0 ? "BrowL" : "BrowR", new Vector3(side * 0.15f, 0.37f, 0.53f), Vector3.zero);
            // x along the brow from inner (0) to outer (1), angle from the horizontal, length
            Vector3[] spec = { new Vector3(-0.09f, 4f, 0.2f), new Vector3(-0.03f, 14f, 0.24f), new Vector3(0.03f, 24f, 0.24f), new Vector3(0.08f, 36f, 0.19f), new Vector3(-0.06f, -10f, 0.16f) };
            for (int k = 0; k < spec.Length; k++)
            {
                float a = spec[k].y * Mathf.Deg2Rad;
                Vector3 grow = new Vector3(side * Mathf.Cos(a), Mathf.Sin(a), 0f);
                // the blade lies flat: its wide axis (x) in the face, its thin one and the slight tip lift out of the face (+z)
                var l = Part(b, "Lock", browLock, hair, new Vector3(side * spec[k].x, (k % 2) * -0.012f, 0.004f * k));
                l.localRotation = Quaternion.LookRotation(Vector3.forward, grow);
                float len = spec[k].z;
                l.localScale = new Vector3(len * 1.7f, len, len * 0.45f);
            }
            brows.Add(b);
        }

        // cheeks: the smile's round bulges at the mouth corners (they puff with the mood)
        var cheeks = new List<Transform>();
        for (int side = -1; side <= 1; side += 2)
        {
            var ch = Part(face, "Cheek", sphere, cheekMat, new Vector3(side * 0.37f, -0.07f, 0.5f));
            ch.localScale = new Vector3(0.085f, 0.06f, 0.014f);
            cheeks.Add(ch);
        }

        // the grin: SoulCharacter draws the mouth, the lips round it, and moves the teeth
        var mouth = new GameObject("Mouth");
        mouth.transform.SetParent(face, false);
        mouth.transform.localPosition = new Vector3(0f, -0.13f, 0.512f);
        var mf = mouth.AddComponent<MeshFilter>();
        var mr = mouth.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mouthIn;
        Quiet(mr);
        var lips = new GameObject("Lips");
        lips.transform.SetParent(mouth.transform, false);
        var lf = lips.AddComponent<MeshFilter>();
        var lr = lips.AddComponent<MeshRenderer>();
        lr.sharedMaterial = lipsMat;
        Quiet(lr);
        var upper = new List<Transform>(); var lower = new List<Transform>();
        for (int k = 0; k < 9; k++) upper.Add(Tooth(mouth.transform, tooth, teethMat, k == 4 ? 0.08f : 0.074f, 0.09f));
        for (int k = 0; k < 8; k++) lower.Add(Tooth(mouth.transform, tooth, teethMat, 0.068f, 0.07f));

        // the little speech badge: "H333CH"
        Transform bg = Pivot(face, "Badge", new Vector3(-0.395f, eyeY + 0.01f, 0.51f), new Vector3(0f, 0f, 0f));
        var rimT = Part(bg, "Rim", disc, ink, new Vector3(0f, 0f, 0f));
        rimT.localRotation = Quaternion.Euler(90f, 0f, 0f);
        rimT.localScale = new Vector3(0.17f, 1f, 0.135f);
        var fill = Part(bg, "Fill", disc, badgeMat, new Vector3(0f, 0f, 0.003f));
        fill.localRotation = Quaternion.Euler(90f, 0f, 0f);
        fill.localScale = new Vector3(0.152f, 1f, 0.117f);
        var tail = Part(bg, "Tail", disc, ink, new Vector3(0.07f, -0.05f, -0.001f));
        tail.localRotation = Quaternion.Euler(90f, 0f, -35f);
        tail.localScale = new Vector3(0.05f, 1f, 0.025f);
        var textGo = new GameObject("Text");
        textGo.transform.SetParent(bg, false);
        textGo.transform.localPosition = new Vector3(0f, 0.004f, 0.006f);
        var tmp = textGo.AddComponent<TextMeshPro>();
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font != null) tmp.font = font;
        tmp.text = "H333CH";
        tmp.color = new Color(0.28f, 0.1f, 0.08f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.05f;
        tmp.fontSizeMax = 2f;
        tmp.rectTransform.sizeDelta = new Vector2(0.12f, 0.05f);
        tmp.rectTransform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // TextMeshPro reads from -Z; the face is seen from +Z
        var tr = tmp.GetComponent<MeshRenderer>();
        if (tr != null) Quiet(tr);
        // a little underline squiggle
        var ul = Part(bg, "Underline", disc, ink, new Vector3(0f, -0.032f, 0.006f));
        ul.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ul.localScale = new Vector3(0.07f, 1f, 0.008f);

        c.eyeWhites = new[] { w };
        c.pupils = new[] { ir };
        c.shines = new[] { s1, s2 };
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

    // ================================================================== hair

    // A big crown of glossy flame locks: an upright core, a ring leaning out and an outer ring curling over the edges.
    // Three sprung pivots so the clumps sway on their own.
    static void BuildHair(SoulCharacter c, Transform rig, Material hair, Mesh[] locks)
    {
        var rnd = new System.Random(311);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        var pivots = new List<Transform>();
        // ring: count, radius, lean (deg), length range
        var rings = new[]
        {
            new { n = 7, r = 0.06f, lean = 10f, l0 = 0.4f, l1 = 0.5f },
            new { n = 12, r = 0.19f, lean = 24f, l0 = 0.34f, l1 = 0.44f },
            new { n = 17, r = 0.3f, lean = 46f, l0 = 0.27f, l1 = 0.36f },
        };
        for (int ri = 0; ri < rings.Length; ri++)
        {
            Transform p = Pivot(rig, "Hair" + ri, new Vector3(0f, 0.46f, 0f), Vector3.zero);
            pivots.Add(p);
            var ring = rings[ri];
            float off = R(0f, 360f);
            for (int k = 0; k < ring.n; k++)
            {
                float ang = (off + 360f * k / ring.n + R(-10f, 10f)) * Mathf.Deg2Rad;
                Vector3 outDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                float rad = ring.r * R(0.8f, 1.15f);
                // keep the outer ring inside the top face (a square, not a circle)
                Vector3 pos = outDir * rad;
                float m = Mathf.Max(Mathf.Abs(pos.x), Mathf.Abs(pos.z));
                if (m > 0.36f) pos *= 0.36f / m;
                pos.y = 0.04f - (ri == 2 ? 0.02f : 0f);
                float lean = (ring.lean + R(-10f, 10f)) * Mathf.Deg2Rad;
                Vector3 grow = (Vector3.up * Mathf.Cos(lean) + outDir * Mathf.Sin(lean)).normalized;
                // tips curl outward (mostly) or sideways, like the concept
                Vector3 curl = Quaternion.AngleAxis(R(-50f, 50f), grow) * outDir;
                curl = Vector3.ProjectOnPlane(curl, grow);
                if (curl.sqrMagnitude < 1e-4f) curl = Vector3.ProjectOnPlane(Vector3.forward, grow);
                var l = Part(p, "Lock", locks[rnd.Next(locks.Length)], hair, pos);
                l.localRotation = Quaternion.LookRotation(curl.normalized, grow);
                float len = R(ring.l0, ring.l1);
                l.localScale = new Vector3(len * R(1.25f, 1.6f), len, len * R(1.2f, 1.5f));
            }
        }
        c.wobblers = pivots.ToArray();
        c.twitchers = new Transform[0];
    }

    // ================================================================== skin / shop

    static void SaveSkin(GameObject prefab, Material body)
    {
        var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath);
        bool isNew = skin == null;
        if (isNew) skin = ScriptableObject.CreateInstance<CubeSkin>();
        skin.id = "soul_heech";
        skin.displayName = "Heech";
        skin.tagline = "One eye. All teeth. Zero chill.";
        skin.rarity = SkinRarity.Epic;
        skin.price = 26000;
        skin.mesh = null;
        skin.material = body;
        skin.keepSceneLook = false;
        skin.uiColor = new Color(0.93f, 0.42f, 0.27f);
        skin.characterPrefab = prefab;
        skin.sceneCharacter = false;
        skin.overrideTrail = true;
        skin.trailHead = new Color(1f, 0.66f, 0.38f);
        skin.trailMid = new Color(0.95f, 0.42f, 0.24f);
        skin.trailTail = new Color(0.95f, 0.42f, 0.24f, 0f);
        skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(skin.id);   // its aura (Tools > Characters > Auras), if built
        skin.rollSfx = null;
        skin.landingSquash = 0f;   // the character squashes itself
        skin.deathBurstPrefab = null;
        if (isNew) AssetDatabase.CreateAsset(skin, SkinPath);
        else EditorUtility.SetDirty(skin);

        var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
        if (catalog == null) { Debug.LogWarning("Heech: no SkinCatalog at " + CatalogPath); return; }
        if (!catalog.skins.Exists(x => x != null && x.id == skin.id)) catalog.skins.Add(skin);
        EditorUtility.SetDirty(catalog);
    }

    /// <summary>Renders the prefab from a few angles into one PNG (for checking the look without entering play mode).</summary>
    public static void RenderPreview(string pngPath, int size = 420, float distance = 4.6f)
    {
        float[] yaws = { 200f, 160f, 240f };
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) { Debug.LogError("Heech: build the prefab first."); return; }
        var sheet = new Texture2D(size * yaws.Length, size, TextureFormat.RGBA32, false);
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
            cam.backgroundColor = new Color(0.9f, 0.4f, 0.3f);
            cam.fieldOfView = 30f;
            cam.transform.position = new Vector3(0f, 1.3f * distance / 4.6f, -distance);
            cam.transform.LookAt(new Vector3(0f, 0.3f, 0f));
            cam.targetTexture = rt;
            var go = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(go, scene);
            var sc = go.GetComponent<SoulCharacter>();
            sc.viewCamera = cam;
            for (int i = 0; i < yaws.Length; i++)
            {
                go.transform.rotation = Quaternion.Euler(0f, yaws[i], 0f);
                sc.PoseStill();
                foreach (var t in go.GetComponentsInChildren<TextMeshPro>(true)) t.ForceMeshUpdate();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                tex.Apply();
                sheet.SetPixels(i * size, 0, size, size, tex.GetPixels());
            }
            Object.DestroyImmediate(go);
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
    }

    // ================================================================== textures

    // The carved clay: a height field (sculpted lumps, grooves, gold inlays, pits, cracks) -> albedo (+ gloss in alpha)
    // and a normal map. One square texture worn by every side (the fretwork is mirror-symmetric, so mirrored UVs are fine);
    // v < PlinthV is the zigzag band the plinth shows.
    static void BodyTextures(out Texture2D albedoAsset, out Texture2D normalAsset)
    {
        int S = TexSize;
        var groove = new float[S * S];   // 0..1 carve depth
        var gold = new float[S * S];     // 0..1 gold inlay
        var crack = new float[S * S];
        const float W = 0.0062f, GW = 0.0046f;

        // --- corner fretwork (Greek key) - local units, axes pointing into the face, scaled by s
        const float m = 0.055f, s = 0.07f;
        Vector2[][] key =
        {
            new[] { new Vector2(0f, 2.6f), new Vector2(0f, 0f), new Vector2(2.6f, 0f) },
            new[] { new Vector2(0.55f, 0.55f), new Vector2(2.0f, 0.55f), new Vector2(2.0f, 2.0f), new Vector2(0.55f, 2.0f), new Vector2(0.55f, 1.05f), new Vector2(1.5f, 1.05f), new Vector2(1.5f, 1.5f), new Vector2(1.05f, 1.5f) },
            new[] { new Vector2(2.6f, 0f), new Vector2(2.6f, 0.5f), new Vector2(3.6f, 0.5f) },
            new[] { new Vector2(0f, 2.6f), new Vector2(0.5f, 2.6f), new Vector2(0.5f, 3.6f) },
            new[] { new Vector2(3.1f, 1.0f), new Vector2(3.4f, 1.0f), new Vector2(3.4f, 1.3f), new Vector2(3.1f, 1.3f), new Vector2(3.1f, 1.0f) },
            new[] { new Vector2(1.0f, 3.1f), new Vector2(1.3f, 3.1f), new Vector2(1.3f, 3.4f), new Vector2(1.0f, 3.4f), new Vector2(1.0f, 3.1f) },
        };
        Vector2[][] keyGold =
        {
            new[] { new Vector2(2.6f, 0.5f), new Vector2(3.6f, 0.5f) },
            new[] { new Vector2(0.5f, 2.6f), new Vector2(0.5f, 3.6f) },
        };
        // corners: (origin, x sign, y sign). The bottom ones sit above the plinth band.
        var corners = new[]
        {
            new Vector4(m, 1f - m, 1f, -1f), new Vector4(1f - m, 1f - m, -1f, -1f),
            new Vector4(m, PlinthV + 0.035f, 1f, 1f), new Vector4(1f - m, PlinthV + 0.035f, -1f, 1f),
        };
        foreach (Vector4 cn in corners)
        {
            foreach (var line in key) Stroke(groove, S, Map(line, cn, s), W, 1f);
            foreach (var line in keyGold) { Stroke(groove, S, Map(line, cn, s), GW, 0.7f); Stroke(gold, S, Map(line, cn, s), GW * 0.8f, 1f); }
        }

        // --- top chevron (pointing down) with a gold inner V, and stepped wings
        Stroke(groove, S, new[] { new Vector2(0.38f, 0.935f), new Vector2(0.62f, 0.935f) }, W, 1f);
        Stroke(groove, S, new[] { new Vector2(0.40f, 0.935f), new Vector2(0.5f, 0.80f), new Vector2(0.60f, 0.935f) }, W, 1f);
        Stroke(groove, S, new[] { new Vector2(0.44f, 0.918f), new Vector2(0.5f, 0.838f), new Vector2(0.56f, 0.918f) }, GW, 0.7f);
        Stroke(gold, S, new[] { new Vector2(0.44f, 0.918f), new Vector2(0.5f, 0.838f), new Vector2(0.56f, 0.918f) }, GW * 0.85f, 1f);
        for (int sd = -1; sd <= 1; sd += 2)
            Stroke(groove, S, new[] { new Vector2(0.5f + sd * 0.12f, 0.935f), new Vector2(0.5f + sd * 0.15f, 0.935f), new Vector2(0.5f + sd * 0.15f, 0.905f), new Vector2(0.5f + sd * 0.19f, 0.905f) }, W * 0.8f, 0.9f);

        // --- bottom: a line over the plinth, an upright triangle with a gold inner one
        float b0 = PlinthV + 0.012f;
        Stroke(groove, S, new[] { new Vector2(0.37f, b0), new Vector2(0.5f, b0 + 0.15f), new Vector2(0.63f, b0) }, W, 1f);
        Stroke(groove, S, new[] { new Vector2(0.42f, b0 + 0.012f), new Vector2(0.5f, b0 + 0.11f), new Vector2(0.58f, b0 + 0.012f) }, GW, 0.7f);
        Stroke(gold, S, new[] { new Vector2(0.42f, b0 + 0.012f), new Vector2(0.5f, b0 + 0.11f), new Vector2(0.58f, b0 + 0.012f) }, GW * 0.85f, 1f);
        for (int sd = -1; sd <= 1; sd += 2)
            Stroke(groove, S, new[] { new Vector2(0.5f + sd * 0.17f, b0 + 0.04f), new Vector2(0.5f + sd * 0.21f, b0 + 0.04f) }, W * 0.8f, 0.9f);

        // --- the plinth band: two rails and a row of little triangles
        Stroke(groove, S, new[] { new Vector2(0.0f, 0.022f), new Vector2(1f, 0.022f) }, W * 0.8f, 0.9f);
        Stroke(groove, S, new[] { new Vector2(0.0f, 0.103f), new Vector2(1f, 0.103f) }, W * 0.8f, 0.9f);
        var zig = new List<Vector2>();
        for (float x = 0.02f; x <= 0.98f; x += 0.022f) { zig.Add(new Vector2(x, 0.038f)); zig.Add(new Vector2(x + 0.011f, 0.087f)); }
        Stroke(groove, S, zig.ToArray(), W * 0.6f, 0.75f);
        for (float x = 0.02f + 0.011f; x <= 0.98f; x += 0.022f)
            Stroke(groove, S, new[] { new Vector2(x - 0.004f, 0.045f), new Vector2(x + 0.004f, 0.045f) }, W * 0.45f, 0.6f);
        // gold flecks on the plinth under the triangle
        Stroke(gold, S, new[] { new Vector2(0.46f, 0.062f), new Vector2(0.54f, 0.062f) }, GW * 0.7f, 1f);

        // --- pits and hairline cracks
        var rnd = new System.Random(7);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        for (int i = 0; i < 18; i++) Dot(groove, S, new Vector2(R(0.12f, 0.88f), R(0.2f, 0.85f)), R(0.004f, 0.011f), R(0.5f, 0.9f));
        for (int i = 0; i < 5; i++)
        {
            var pts = new List<Vector2>();
            Vector2 p = i % 2 == 0 ? new Vector2(R(0.05f, 0.2f), R(0.3f, 0.75f)) : new Vector2(R(0.8f, 0.95f), R(0.3f, 0.75f));
            float dir = R(0f, Mathf.PI * 2f);
            for (int k = 0; k < 9; k++)
            {
                pts.Add(p);
                dir += R(-0.7f, 0.7f);
                p += new Vector2(Mathf.Cos(dir), Mathf.Sin(dir)) * R(0.008f, 0.02f);
            }
            Stroke(crack, S, pts.ToArray(), 0.0022f, 1f);
        }

        // --- compose
        var height = new float[S * S];
        var albedo = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                int i = y * S + x;
                float u = x / (float)S, v = y / (float)S;
                float lumps = Fbm(u * 6f, v * 6f, 3) - 0.5f;       // hand-sculpted unevenness
                float grain = Mathf.PerlinNoise(u * 90f + 3f, v * 90f + 7f) - 0.5f;
                float g = groove[i], au = gold[i], cr = crack[i];
                height[i] = lumps * 0.9f + grain * 0.08f - g * 1.0f - cr * 0.45f + au * 0.25f;

                float mott = Fbm(u * 4f + 11f, v * 4f + 5f, 3);
                Color col = Color.Lerp(ClayDark, Clay, Sstep(0.25f, 0.75f, mott));
                col = Color.Lerp(col, new Color(0.96f, 0.52f, 0.36f), Mathf.Clamp01((Mathf.PerlinNoise(u * 140f, v * 140f) - 0.72f) * 3f) * 0.5f);
                col *= 1f + grain * 0.06f;
                col *= Mathf.Lerp(1f, 0.62f, g * (1f - au));        // grooves hold shadow
                col *= Mathf.Lerp(1f, 0.55f, cr);
                Color goldC = Gold * (0.85f + 0.3f * Mathf.PerlinNoise(u * 60f, v * 60f));
                col = Color.Lerp(col, goldC, au);
                col.a = Mathf.Lerp(0.28f, 1f, au);                 // gloss mask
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
        albedoAsset = SaveTex(at, "T_Heech_Body_Albedo", false);
        normalAsset = SaveTex(nt, "T_Heech_Body_Normal", true);
    }

    static Vector2[] Map(Vector2[] line, Vector4 corner, float s)
    {
        var o = new Vector2[line.Length];
        for (int i = 0; i < line.Length; i++) o[i] = new Vector2(corner.x + corner.z * line[i].x * s, corner.y + corner.w * line[i].y * s);
        return o;
    }

    // A rounded groove along a polyline: buffer = max(buffer, depth * profile), stamped only inside each segment's box.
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
                    float prof = depth * Mathf.Sqrt(1f - d * d);   // a round-bottomed chisel cut
                    int i = y * S + x;
                    if (prof > buf[i]) buf[i] = prof;
                }
        }
    }

    static void Dot(float[] buf, int S, Vector2 c, float r, float depth) => Stroke(buf, S, new[] { c, c + new Vector2(0.0001f, 0f) }, r, depth);

    // GLSL smoothstep (Mathf.SmoothStep interpolates between its first two arguments instead).
    static float Sstep(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

    static float Fbm(float x, float y, int oct)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < oct; o++) { sum += Mathf.PerlinNoise(x, y) * amp; norm += amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
        return sum / norm;
    }

    // Amber iris with radial fibres, a dark limbal ring, a gold-yellow collarette and the pupil baked in.
    static Texture2D IrisTexture(int S)
    {
        var t = new Texture2D(S, S, TextureFormat.RGBA32, true);
        var px = new Color[S * S];
        Color outer = new Color(0.45f, 0.22f, 0.05f), amber = new Color(0.93f, 0.6f, 0.12f), yellow = new Color(1f, 0.84f, 0.34f);
        Color inner = new Color(0.78f, 0.44f, 0.08f), pupil = new Color(0.05f, 0.03f, 0.03f);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Atan2(v, u);
                float fib = Mathf.PerlinNoise((a + Mathf.PI) * 9f, r * 4f) * 0.6f + Mathf.PerlinNoise((a + Mathf.PI) * 31f, r * 9f) * 0.4f;
                Color c = Color.Lerp(amber, yellow, Sstep(0.85f, 0.5f, r) * 0.8f);
                c = Color.Lerp(c, inner, Sstep(0.55f, 0.4f, r));
                c *= 0.85f + 0.35f * fib;
                c = Color.Lerp(c, outer, Sstep(0.86f, 0.99f, r));
                c = Color.Lerp(c, pupil, Sstep(0.39f, 0.35f, r));
                c.a = 1f;
                px[y * S + x] = c;
            }
        t.SetPixels(px); t.Apply();
        return t;
    }

    // Along a lock (v = root -> tip): deep brown roots to a warmer, lighter reddish brown at the tips.
    static Texture2D HairGradient()
    {
        var t = new Texture2D(4, 64, TextureFormat.RGBA32, true);
        var px = new Color[4 * 64];
        for (int y = 0; y < 64; y++)
        {
            float k = y / 63f;
            Color c = Color.Lerp(new Color(0.13f, 0.06f, 0.05f), new Color(0.3f, 0.15f, 0.11f), Sstep(0f, 1f, k));
            c = Color.Lerp(c, new Color(0.38f, 0.2f, 0.15f), Sstep(0.75f, 1f, k) * 0.6f);
            c.a = 1f;
            for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
        }
        t.SetPixels(px); t.Apply();
        return t;
    }

    static Texture2D SaveTex(Texture2D t, string name, bool normal)
    {
        string path = TexDir + "/" + name + ".png";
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
        m.SetFloat("_ToneAmount", 0.8f);
        m.SetFloat("_Gloss", gloss);
        m.SetFloat("_GlossPower", power);
        m.SetFloat("_Rim", rim);
        m.SetFloat("_Brightness", bright);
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
        string path = MatDir + "/M_" + N + "_" + part + ".mat";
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

    // ================================================================== meshes

    static Mesh SaveMesh(Mesh mesh)
    {
        string path = MeshDir + "/" + mesh.name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        existing.Clear();
        EditorUtility.CopySerialized(mesh, existing);
        existing.name = mesh.name;
        Object.DestroyImmediate(mesh);
        return existing;
    }

    // A box with rounded edges, one 0..1 UV square per side (v up on the sides). Never named "Cube": SkinApplier
    // re-skins every runner mesh called that.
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
                    // mirror u on the faces whose U axis runs right-to-left seen from outside, so every side reads the same way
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

    // Rounded-corner coordinates along one side, with a few extra flat subdivisions (so the face texture is not stretched
    // across two huge triangles - harmless, and it keeps the tangents well behaved).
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

    // A torus in the XY plane (ring radius R, tube radius r), facing +Z.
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
        FixWindingOutward(mesh, Vector3.zero, R);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Torus normals must point away from the tube's centre line; flip the triangles if they came out inward.
    static void FixWindingOutward(Mesh mesh, Vector3 centre, float R)
    {
        Vector3[] v = mesh.vertices, n = mesh.normals;
        Vector3 c0 = new Vector3(v[0].x, v[0].y, 0f).normalized * R;
        if (Vector3.Dot(n[0], v[0] - c0) >= 0f) return;
        int[] t = mesh.triangles;
        for (int i = 0; i < t.Length; i += 3) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
        mesh.triangles = t;
        mesh.RecalculateNormals();
    }

    // A round cap of diameter 1 in the XZ plane bulging height h along +Y (h = 0: a flat disc). UVs = planar.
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
        // the cap must face +Y
        Vector3[] n = mesh.normals;
        if (n[0].y < 0f)
        {
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
            mesh.triangles = t;
            mesh.RecalculateNormals();
        }
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    // A tooth: 1 wide, 1 long hanging down from its pivot (the gum), 1 deep, with a rounded tip.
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

    // A flame lock: a tapered horn 1 long along +Y, slightly S-shaped, its tip curling toward +Z. Elliptic section,
    // base radius 0.16. v runs root -> tip (the hair gradient).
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
        // a cap at the root so no hole shows
        int centre = v.Count;
        v.Add(Vector3.zero); uv.Add(new Vector2(0.5f, 0f));
        for (int s = 0; s < sides; s++) { tri.Add(centre); tri.Add(s); tri.Add(s + 1); }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        // outward check: a side vertex halfway up must have its normal pointing away from the centre line
        Vector3[] nv = mesh.normals;
        int probe = (rings / 2) * row;
        Vector3 cMid = Bez(p0, p1, p2, p3, (rings / 2) / (float)rings);
        if (Vector3.Dot(nv[probe], v[probe] - cMid) < 0f)
        {
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
            mesh.triangles = t;
            mesh.RecalculateNormals();
        }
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
