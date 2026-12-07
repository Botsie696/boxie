using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Soul Cubes > Build Expressive Cubes: five one-eyed character cubes in the spirit of the yellow eye-block -
/// matte, cartoon-inked (SoulCubes/SoulOutline on every body and accessory, dark rims round the eye and iris) and with a
/// real face (SoulCharacter: pupils that track the leg and swing to corners, blinks, brows, mouth, cheeks, squash,
/// emotions on coins / close calls / crashes):
///   Zuri   - a big scalloped cartoon afro cloud, hair pick with a flower, lashes, colourful scarf (confident)
///   Fuzzo  - orange monster with a shaggy fur rim, a cowlick, ears and fangs (huge happy grin)
///   Bolt   - rusty riveted robot in a porthole, heavy brow plates, antenna (grumpy)
///   Gloop  - green slime with a goo cap dripping down the corners, purple base, sweat drops (worried)
///   Parcel - cardboard box with taped, floppy flaps and a label (curious, cheerful)
/// Prefabs go to Assets/Characters/Prefabs; meshes / materials / CubeSkins under Assets/SoulCubes. The skins are
/// appended to the shop's Resources/SkinCatalog (existing skins - the main character included - are left alone).
/// Re-runnable: it overwrites its own assets.
/// </summary>
public static partial class ExpressiveCubeBuilder
{
    const string Root = "Assets/SoulCubes";
    const string MeshDir = Root + "/Meshes", MatDir = Root + "/Materials", PrefabDir = "Assets/Characters/Prefabs", SkinDir = Root + "/Skins";
    const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";
    const float InkWidth = 0.022f;

    static Scene preview;
    static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    static Shader flatShader, outlineShader;
    static Mesh cylinder, sphere, capsule;
    static Material ink;   // the current character's outline

    [MenuItem("Tools/Soul Cubes/Build Expressive Cubes")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Expressive Cubes: leave Play mode first."); return; }
        foreach (string d in new[] { Root, MeshDir, MatDir, SkinDir, "Assets/Characters", PrefabDir }) EnsureFolder(d);
        flatShader = Shader.Find("SoulCubes/SoulFlat");
        outlineShader = Shader.Find("SoulCubes/SoulOutline");
        if (flatShader == null || outlineShader == null) { Debug.LogError("Expressive Cubes: SoulFlat / SoulOutline shader missing."); return; }
        cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
        meshes.Clear();

        var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
        preview = EditorSceneManager.NewPreviewScene();
        var made = new List<CubeSkin>();
        try
        {
            made.Add(BuildZuri());
            made.Add(BuildFuzzo());
            made.Add(BuildBolt());
            made.Add(BuildGloop());
            made.Add(BuildParcel());
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); ink = null; }

        if (catalog != null)
        {
            foreach (CubeSkin s in made)
                if (s != null && !ShopLineup.IsBenched(s.id) && !catalog.skins.Exists(x => x != null && x.id == s.id)) catalog.skins.Add(s);
            EditorUtility.SetDirty(catalog);
        }
        else Debug.LogWarning("Expressive Cubes: no SkinCatalog at " + CatalogPath);
        AssetDatabase.SaveAssets();
        Debug.Log("Expressive Cubes: built " + made.Count + " characters" + (catalog != null ? " and added them to the shop." : "."));
    }

    /// <summary>Contact sheet: one character per column; top row front three-quarter, bottom row from the other side.</summary>
    public static void RenderSheet(string pngPath, int size = 360, string only = null)
    {
        string[] names = string.IsNullOrEmpty(only) ? new[] { "Zuri", "Fuzzo", "Bolt", "Gloop", "Parcel" } : only.Split(',');
        float[] yaws = { 160f, 215f };
        var sheet = new Texture2D(size * names.Length, size * yaws.Length, TextureFormat.RGBA32, false);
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
            cam.backgroundColor = new Color(0.2f, 0.22f, 0.3f);
            cam.fieldOfView = 30f;
            cam.transform.position = new Vector3(0f, 0.9f, -5.2f);
            cam.transform.LookAt(new Vector3(0f, 0.32f, 0f));
            cam.targetTexture = rt;
            for (int i = 0; i < names.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/Soul_" + names[i] + ".prefab");
                if (prefab == null) continue;
                var go = Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(go, scene);
                for (int row = 0; row < yaws.Length; row++)
                {
                    go.transform.rotation = Quaternion.Euler(0f, yaws[row], 0f);
                    go.GetComponent<SoulCharacter>().PoseStill();
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                    tex.Apply();
                    sheet.SetPixels(i * size, (yaws.Length - 1 - row) * size, size, size, tex.GetPixels());
                }
                Object.DestroyImmediate(go);
            }
        }
        finally
        {
            RenderTexture.active = null;
            if (scene.IsValid()) foreach (GameObject g in scene.GetRootGameObjects()) { var c = g.GetComponent<Camera>(); if (c != null) c.targetTexture = null; }
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            EditorSceneManager.ClosePreviewScene(scene);
        }
        sheet.Apply();
        System.IO.File.WriteAllBytes(pngPath, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
    }

    // ================================================================== characters

    static CubeSkin BuildZuri()
    {
        const string n = "Zuri";
        Color skin = new Color(0.66f, 0.43f, 0.31f), hair = new Color(0.46f, 0.28f, 0.17f);
        Color pink = new Color(0.93f, 0.42f, 0.76f), teal = new Color(0.25f, 0.8f, 0.76f);
        ink = Ink(n, new Color(0.17f, 0.08f, 0.07f));
        var body = Flat(n, "Body", skin, 1f);
        var c = NewCharacter(n, body, out Transform rig);
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.56f, iris = 0.35f, irisColor = new Color(0.5f, 0.27f, 0.12f), pupilColor = new Color(0.09f, 0.05f, 0.05f),
            browColor = new Color(0.16f, 0.08f, 0.07f), brow = new Vector3(0.2f, 0.035f, 0.02f), browY = 0.4f, browX = 0.16f,
            mouthColor = new Color(0.66f, 0.14f, 0.22f), mouthY = -0.32f, cheekColor = new Color(0.9f, 0.42f, 0.38f), cheekX = 0.33f, cheekY = -0.13f,
        });
        // lids: purple shadow above the eye and a heavy lash line with flicks
        Material shadow = Flat(n, "Shadow", new Color(0.66f, 0.44f, 0.74f), 0.3f), lash = Flat(n, "Lash", new Color(0.12f, 0.06f, 0.06f), 0f);
        Disc(c.faceRoot, "Shadow", shadow, new Vector3(0f, 0.24f, 0.497f), new Vector3(0.56f, 0.005f, 0.2f));
        Part(c.faceRoot, "Lashes", RBox("Box_0.6x0.035", new Vector3(0.6f, 0.035f, 0.02f), 0.01f), lash, new Vector3(0f, 0.31f, 0.515f), false);
        for (int s = -1; s <= 1; s += 2)
        {
            var flick = Part(c.faceRoot, "Flick", RBox("Box_0.1x0.025", new Vector3(0.1f, 0.025f, 0.02f), 0.01f), lash, new Vector3(s * 0.32f, 0.335f, 0.515f), false);
            flick.localRotation = Quaternion.Euler(0f, 0f, s * 28f);
        }

        // scarf band round the bottom (pink and teal), like the reference
        Part(rig, "ScarfA", RBox("Box_1.06x0.14", new Vector3(1.06f, 0.14f, 1.06f), 0.05f), Flat(n, "ScarfA", pink, 1f), new Vector3(0f, -0.37f, 0f));
        Part(rig, "ScarfB", RBox("Box_1.08x0.07", new Vector3(1.08f, 0.07f, 1.08f), 0.03f), Flat(n, "ScarfB", teal, 1f), new Vector3(0f, -0.3f, 0f));

        // the afro: one big scalloped cloud, wider than the head, inked - on a sprung pivot, clear of the face
        Transform afro = Pivot(rig, "Afro", new Vector3(0f, 0.48f, 0f), Vector3.zero);
        Part(afro, "Hair", Cloud("Cloud_Afro", new Vector3(0.76f, 0.56f, 0.7f), 20, 0.44f, 0.78f, 5), Flat(n, "Hair", hair, 1f), new Vector3(0f, 0.3f, -0.08f));
        // a few loose curls round the rim break up the outline
        Material curl = Flat(n, "Curl", hair * 1.08f, 1f);
        Vector4[] curls = { new Vector4(-0.66f, 0.16f, 0.2f, 0.22f), new Vector4(0.68f, 0.14f, 0.12f, 0.2f), new Vector4(0.52f, 0.4f, -0.5f, 0.22f) };
        foreach (Vector4 k in curls) Part(afro, "Curl", sphere, curl, new Vector3(k.x, k.y, k.z)).localScale = Vector3.one * k.w;

        // the hair pick with a flower, tucked in at the top right
        Transform pick = Pivot(afro, "Pick", new Vector3(0.36f, 0.66f, 0.2f), new Vector3(-10f, 0f, -24f));
        Material gold = Flat(n, "Pick", new Color(0.98f, 0.74f, 0.26f), 0.9f);
        Part(pick, "Grip", RBox("Box_0.1x0.2", new Vector3(0.1f, 0.2f, 0.035f), 0.025f), gold, new Vector3(0f, 0.08f, 0f));
        Transform flower = Pivot(pick, "Flower", new Vector3(-0.02f, 0.2f, 0.03f), Vector3.zero);
        Material petal = Flat(n, "Petal", new Color(0.98f, 0.52f, 0.84f), 0.6f), centre = Flat(n, "FlowerCentre", new Color(1f, 0.84f, 0.26f), 0.4f);
        for (int k = 0; k < 6; k++)
        {
            float a = k * 60f * Mathf.Deg2Rad;
            Part(flower, "Petal", sphere, petal, new Vector3(Mathf.Cos(a) * 0.065f, Mathf.Sin(a) * 0.065f, 0f)).localScale = new Vector3(0.08f, 0.08f, 0.035f);
        }
        Part(flower, "Centre", sphere, centre, new Vector3(0f, 0f, 0.02f)).localScale = new Vector3(0.06f, 0.06f, 0.04f);

        c.wobblers = new[] { afro };
        Personality(c, eyeOpen: 0.92f, browTilt: -4f, smile: 0.55f, mouthWidth: 0.16f, blink: new Vector2(2.4f, 5.5f), blinkSec: 0.15f,
                    slowBlink: 0.3f, yawn: 0f, breathe: 0.016f, squash: 0.11f, cheek: 0.6f, pupilOffset: 0.06f);
        return Save(c, n, "soul_zuri", "Zuri", "Knows exactly how good she looks.", SkinRarity.Rare, 4500,
                    new Color(0.96f, 0.45f, 0.78f), new Color(0.98f, 0.55f, 0.82f), new Color(0.3f, 0.8f, 0.76f), body);
    }

    static CubeSkin BuildFuzzo()
    {
        const string n = "Fuzzo";
        Color fur = new Color(0.96f, 0.52f, 0.28f), furDark = new Color(0.74f, 0.32f, 0.18f), inner = new Color(0.98f, 0.64f, 0.6f);
        ink = Ink(n, new Color(0.32f, 0.11f, 0.06f));
        var body = Flat(n, "Body", fur, 1f);
        var c = NewCharacter(n, body, out Transform rig, FuzzBox("FuzzBody", 0.5f, 0.1f, 32, 0.09f, 11));
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.62f, iris = 0.39f, irisColor = new Color(0.66f, 0.34f, 0.1f), pupilColor = new Color(0.12f, 0.05f, 0.04f),
            browColor = furDark, brow = new Vector3(0.2f, 0.06f, 0.03f), browY = 0.41f, browX = 0.17f,
            mouthColor = new Color(0.45f, 0.08f, 0.1f), mouthY = -0.31f, cheekColor = new Color(1f, 0.58f, 0.46f), cheekX = 0.32f, cheekY = -0.12f,
        });
        // fangs on the grin
        Material tooth = Flat(n, "Fang", new Color(1f, 0.97f, 0.9f), 0.2f);
        for (int s = -1; s <= 1; s += 2)
        {
            var f = Part(c.faceRoot, "Fang", Prism("Prism_0.07x0.09", 0.07f, 0.09f, 0.02f), tooth, new Vector3(s * 0.12f, -0.275f, 0.516f), false);
            f.localRotation = Quaternion.Euler(0f, 0f, 180f);
        }
        // ears: sprung pivots holding a furry ear with a pink inside
        var pivots = new List<Transform>(); var twitch = new List<Transform>();
        Mesh earOut = Prism("Prism_0.3x0.26", 0.3f, 0.26f, 0.09f), earIn = Prism("Prism_0.17x0.15", 0.17f, 0.15f, 0.02f);
        Material furMat = Flat(n, "Ear", fur, 1f), inMat = Flat(n, "EarInner", inner, 0.6f);
        for (int s = -1; s <= 1; s += 2)
        {
            Transform p = Pivot(rig, s < 0 ? "EarL" : "EarR", new Vector3(s * 0.34f, 0.47f, 0.04f), new Vector3(0f, 0f, -s * 18f));
            Transform t = Pivot(p, "Twitch", Vector3.zero, Vector3.zero);
            Part(t, "Ear", earOut, furMat, Vector3.zero);
            Part(t, "Inner", earIn, inMat, new Vector3(0f, 0.025f, 0.05f), false);
            pivots.Add(p); twitch.Add(t);
        }
        // a cowlick of three curled tufts on top
        Mesh tuft = Tuft("Tuft_0.3", 0.3f, 0.075f, 0.14f);
        Vector4[] tufts = { new Vector4(-0.1f, 0.46f, 0.08f, 22f), new Vector4(0.02f, 0.47f, 0.02f, 0f), new Vector4(0.13f, 0.46f, -0.06f, -26f) };
        Transform crest = Pivot(rig, "Cowlick", Vector3.zero, Vector3.zero);
        foreach (Vector4 k in tufts)
        {
            var t = Part(crest, "Tuft", tuft, furMat, new Vector3(k.x, k.y, k.z));
            t.localRotation = Quaternion.Euler(-12f, 0f, k.w);
        }
        pivots.Add(crest);

        c.wobblers = pivots.ToArray();
        c.twitchers = twitch.ToArray();
        Personality(c, eyeOpen: 1.1f, browTilt: -3f, smile: 0.95f, mouthWidth: 0.36f, blink: new Vector2(2.2f, 5f), blinkSec: 0.12f,
                    slowBlink: 0.05f, yawn: 0f, breathe: 0.024f, squash: 0.16f, cheek: 0.85f, pupilOffset: 0.065f);
        Grow(rig, FriendScale);   // totem-sized (2026-12-07)
        return Save(c, n, "soul_fuzzo", "Fuzzo", "Bites nothing. Hugs everything.", SkinRarity.Common, 1400,
                    new Color(1f, 0.55f, 0.3f), new Color(1f, 0.7f, 0.4f), new Color(0.95f, 0.45f, 0.25f), body);
    }

    static CubeSkin BuildBolt()
    {
        const string n = "Bolt";
        Color steel = new Color(0.6f, 0.64f, 0.67f), steelDark = new Color(0.38f, 0.41f, 0.46f), steelLight = new Color(0.76f, 0.78f, 0.78f), rust = new Color(0.7f, 0.4f, 0.2f);
        ink = Ink(n, new Color(0.12f, 0.12f, 0.15f));
        var body = Flat(n, "Body", steel, 1f);
        var c = NewCharacter(n, body, out Transform rig);
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.5f, iris = 0.33f, irisColor = new Color(0.92f, 0.55f, 0.12f), pupilColor = new Color(0.1f, 0.06f, 0.04f),
            browColor = steelDark, brow = new Vector3(0.24f, 0.075f, 0.04f), browY = 0.36f, browX = 0.15f,
            mouthColor = new Color(0.14f, 0.12f, 0.14f), mouthY = -0.33f, cheekColor = Color.clear, cheekX = 0.33f, cheekY = -0.13f,
        });
        // porthole ring round the eye
        Material ring = Flat(n, "Ring", steelDark, 1f), ringLight = Flat(n, "RingLight", steelLight, 1f);
        Disc(c.faceRoot, "RingOuter", ring, new Vector3(0f, 0.02f, 0.488f), new Vector3(0.72f, 0.008f, 0.72f));
        Disc(c.faceRoot, "RingInner", ringLight, new Vector3(0f, 0.02f, 0.492f), new Vector3(0.62f, 0.008f, 0.62f));
        // rivets in the corners of the face, rust patches
        Material rivet = Flat(n, "Rivet", steelLight, 1f), rustMat = Flat(n, "Rust", rust, 1f), rustDark = Flat(n, "RustDark", new Color(0.5f, 0.28f, 0.16f), 1f);
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
                Part(c.faceRoot, "Rivet", sphere, rivet, new Vector3(sx * 0.41f, sy * 0.41f, 0.5f), false).localScale = new Vector3(0.07f, 0.07f, 0.04f);
        Disc(c.faceRoot, "Rust", rustMat, new Vector3(-0.3f, -0.36f, 0.497f), new Vector3(0.2f, 0.005f, 0.13f));
        Disc(c.faceRoot, "Rust", rustDark, new Vector3(0.36f, 0.12f, 0.497f), new Vector3(0.1f, 0.005f, 0.2f));
        Disc(c.faceRoot, "Rust", rustMat, new Vector3(0.18f, -0.4f, 0.497f), new Vector3(0.12f, 0.005f, 0.07f));
        Part(rig, "Lid", RBox("Box_1.04x0.09", new Vector3(1.04f, 0.09f, 1.04f), 0.03f), Flat(n, "Lid", steelDark, 1f), new Vector3(0f, 0.5f, 0f));
        Part(rig, "Base", RBox("Box_1.04x0.1", new Vector3(1.04f, 0.1f, 1.04f), 0.03f), Flat(n, "Base", steelDark, 1f), new Vector3(0f, -0.47f, 0f));
        // antenna on a spring
        Transform ant = Pivot(rig, "Antenna", new Vector3(-0.28f, 0.54f, -0.1f), new Vector3(0f, 0f, 6f));
        Part(ant, "Stalk", RBox("Box_0.04x0.3", new Vector3(0.04f, 0.3f, 0.04f), 0.015f), ring, new Vector3(0f, 0.15f, 0f));
        Part(ant, "Bulb", sphere, Flat(n, "Bulb", new Color(0.98f, 0.32f, 0.22f), 0.5f), new Vector3(0f, 0.33f, 0f)).localScale = Vector3.one * 0.11f;

        c.wobblers = new[] { ant };
        Personality(c, eyeOpen: 0.82f, browTilt: 22f, smile: -0.45f, mouthWidth: 0.28f, blink: new Vector2(3f, 7f), blinkSec: 0.1f,
                    slowBlink: 0f, yawn: 0f, breathe: 0.008f, squash: 0.06f, cheek: 0f, pupilOffset: 0.05f);
        return Save(c, n, "soul_bolt", "Bolt", "Rusty, grumpy, never skips a beat.", SkinRarity.Rare, 1400,
                    new Color(0.7f, 0.74f, 0.78f), new Color(1f, 0.7f, 0.3f), new Color(0.7f, 0.45f, 0.25f), body);
    }

    static CubeSkin BuildGloop()
    {
        const string n = "Gloop";
        Color green = new Color(0.56f, 0.8f, 0.3f), goo = new Color(0.7f, 0.9f, 0.4f), purple = new Color(0.52f, 0.3f, 0.72f);
        ink = Ink(n, new Color(0.14f, 0.24f, 0.08f));
        var body = Flat(n, "Body", green, 1f);
        var c = NewCharacter(n, body, out Transform rig, RBox("Box_1_r16", Vector3.one, 0.16f));
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.62f, iris = 0.38f, irisColor = new Color(0.36f, 0.64f, 0.22f), pupilColor = new Color(0.06f, 0.14f, 0.06f),
            browColor = new Color(0.3f, 0.48f, 0.18f), brow = new Vector3(0.17f, 0.03f, 0.02f), browY = 0.4f, browX = 0.17f,
            mouthColor = new Color(0.45f, 0.18f, 0.2f), mouthY = -0.34f, cheekColor = new Color(0.9f, 0.7f, 0.4f), cheekX = 0.34f, cheekY = -0.14f,
        });
        // purple puddle base; a goo cap on top that drips down the four corners and the back
        Part(rig, "Base", RBox("Box_1.06x0.16", new Vector3(1.06f, 0.16f, 1.06f), 0.05f), Flat(n, "Base", purple, 1f), new Vector3(0f, -0.42f, 0f));
        Material gooMat = Flat(n, "Goo", goo, 1f);
        Part(rig, "GooCap", RBox("Box_1.05x0.12_r06", new Vector3(1.05f, 0.12f, 1.05f), 0.06f), gooMat, new Vector3(0f, 0.5f, 0f));
        Vector4[] drips = { new Vector4(-0.455f, 0.36f, 0.455f, 0.13f), new Vector4(0.455f, 0.4f, 0.455f, 0.09f), new Vector4(-0.455f, 0.4f, -0.455f, 0.08f), new Vector4(0.455f, 0.34f, -0.455f, 0.15f), new Vector4(0.12f, 0.38f, -0.5f, 0.11f) };
        foreach (Vector4 d in drips) Part(rig, "Drip", capsule, gooMat, new Vector3(d.x, d.y, d.z)).localScale = new Vector3(0.09f, d.w, 0.09f);
        Material spot = Flat(n, "Spot", new Color(0.46f, 0.68f, 0.24f), 1f);
        Disc(c.faceRoot, "Spot", spot, new Vector3(-0.3f, -0.08f, 0.497f), new Vector3(0.1f, 0.005f, 0.08f));
        Disc(c.faceRoot, "Spot", spot, new Vector3(0.12f, -0.4f, 0.497f), new Vector3(0.12f, 0.005f, 0.07f));
        // sweat drops on the face's side, swaying on springs
        Material dropMat = Flat(n, "Drop", new Color(0.62f, 0.86f, 1f), 0.4f);
        var drops = new List<Transform>();
        for (int k = 0; k < 2; k++)
        {
            Transform d = Pivot(c.faceRoot, "DropPivot", new Vector3(-0.4f + k * 0.04f, 0.3f - k * 0.2f, 0.51f), Vector3.zero);
            Part(d, "Drop", sphere, dropMat, new Vector3(0f, -0.04f, 0f), false).localScale = new Vector3(0.06f, 0.085f, 0.03f);
            drops.Add(d);
        }

        c.wobblers = drops.ToArray();
        Personality(c, eyeOpen: 1.1f, browTilt: -16f, smile: -0.5f, mouthWidth: 0.2f, blink: new Vector2(1.6f, 3.6f), blinkSec: 0.1f,
                    slowBlink: 0f, yawn: 0f, breathe: 0.03f, squash: 0.2f, cheek: 0.2f, pupilOffset: 0.075f);
        Grow(rig, FriendScale);   // totem-sized (2026-12-07)
        return Save(c, n, "soul_gloop", "Gloop", "Nervous. Runs anyway.", SkinRarity.Common, 1000,
                    new Color(0.62f, 0.85f, 0.32f), new Color(0.7f, 0.9f, 0.4f), new Color(0.5f, 0.32f, 0.72f), body);
    }

    static CubeSkin BuildParcel()
    {
        const string n = "Parcel";
        Color card = new Color(0.82f, 0.62f, 0.38f), cardDark = new Color(0.7f, 0.5f, 0.3f), tape = new Color(0.93f, 0.8f, 0.52f);
        ink = Ink(n, new Color(0.28f, 0.17f, 0.09f));
        var body = Flat(n, "Body", card, 1f);
        var c = NewCharacter(n, body, out Transform rig);
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.58f, iris = 0.37f, irisColor = new Color(0.36f, 0.24f, 0.14f), pupilColor = new Color(0.08f, 0.05f, 0.03f),
            browColor = new Color(0.38f, 0.26f, 0.16f), brow = new Vector3(0.17f, 0.03f, 0.02f), browY = 0.4f, browX = 0.16f,
            mouthColor = new Color(0.4f, 0.14f, 0.12f), mouthY = -0.32f, cheekColor = new Color(0.92f, 0.52f, 0.4f), cheekX = 0.33f, cheekY = -0.14f,
        });
        // taped seam across the top, the folded rim, and a label
        Part(rig, "TapeTop", RBox("Box_0.2x1.04", new Vector3(0.2f, 0.03f, 1.04f), 0.01f), Flat(n, "Tape", tape, 1f), new Vector3(0f, 0.5f, 0f));
        Part(rig, "Rim", RBox("Box_1.03x0.05", new Vector3(1.03f, 0.05f, 1.03f), 0.02f), Flat(n, "Rim", cardDark, 1f), new Vector3(0f, 0.34f, 0f));
        Disc(c.faceRoot, "Label", Flat(n, "Label", new Color(0.97f, 0.94f, 0.87f), 0.7f), new Vector3(-0.3f, -0.4f, 0.497f), new Vector3(0.2f, 0.005f, 0.12f));
        Disc(c.faceRoot, "LabelLine", Flat(n, "LabelLine", new Color(0.35f, 0.3f, 0.26f), 0.2f), new Vector3(-0.3f, -0.4f, 0.5f), new Vector3(0.14f, 0.004f, 0.015f));
        // two loose top flaps that flop with the motion
        var pivots = new List<Transform>();
        Material flap = Flat(n, "Flap", cardDark, 1f);
        for (int s = -1; s <= 1; s += 2)
        {
            Transform p = Pivot(rig, s < 0 ? "FlapL" : "FlapR", new Vector3(s * 0.5f, 0.5f, 0f), new Vector3(0f, 0f, -s * 32f));
            Part(p, "Flap", RBox("Box_0.5x0.03x1", new Vector3(0.5f, 0.03f, 0.98f), 0.01f), flap, new Vector3(-s * 0.25f, 0.015f, 0f));
            pivots.Add(p);
        }

        c.wobblers = pivots.ToArray();
        Personality(c, eyeOpen: 1.05f, browTilt: -2f, smile: 0.7f, mouthWidth: 0.22f, blink: new Vector2(2.2f, 5f), blinkSec: 0.12f,
                    slowBlink: 0.1f, yawn: 0f, breathe: 0.02f, squash: 0.18f, cheek: 0.7f, pupilOffset: 0.065f);
        return Save(c, n, "soul_parcel", "Parcel", "Special delivery. Handle with a grin.", SkinRarity.Common, 800,
                    new Color(0.85f, 0.65f, 0.4f), new Color(0.95f, 0.78f, 0.5f), new Color(0.8f, 0.58f, 0.34f), body);
    }

    // ================================================================== shared pieces

    struct FaceSpec
    {
        public float eye, iris, browY, browX, mouthY, cheekX, cheekY;
        public Vector3 brow;
        public Color irisColor, pupilColor, browColor, mouthColor, cheekColor;
    }

    static SoulCharacter NewCharacter(string name, Material body, out Transform rig, Mesh bodyMesh = null)
    {
        var root = new GameObject("Soul_" + name);
        SceneManager.MoveGameObjectToScene(root, preview);
        var c = root.AddComponent<SoulCharacter>();
        rig = Pivot(root.transform, "Rig", Vector3.zero, Vector3.zero);
        if (bodyMesh == null) bodyMesh = RBox("Box_1_r08", Vector3.one, 0.08f);
        var b = Part(rig, "Body", bodyMesh, body, Vector3.zero);
        var r = b.GetComponent<MeshRenderer>();
        r.shadowCastingMode = ShadowCastingMode.On;
        r.receiveShadows = true;
        c.rig = rig;
        c.bodyRenderer = r;
        return c;
    }

    // One big inked eye (white with a dark rim, iris with a darker rim and a pupil riding on it, two highlights),
    // brows over it, a drawn mouth and cheeks. The rims are children, so they blink with the eye.
    static void Face(SoulCharacter c, Transform rig, string n, FaceSpec f)
    {
        Transform face = Pivot(rig, "Face", Vector3.zero, Vector3.zero);
        c.faceRoot = face;
        const float eyeY = 0.02f;
        Material white = Flat(n, "EyeWhite", new Color(1f, 0.99f, 0.96f), 0.1f);
        Material rim = Flat(n, "EyeRim", ink != null ? ink.GetColor("_OutlineColor") : new Color(0.12f, 0.08f, 0.1f), 0f);
        Material iris = Flat(n, "Iris", f.irisColor, 0.1f), irisRim = Flat(n, "IrisRim", f.irisColor * 0.55f, 0f);
        Material pupil = Flat(n, "Pupil", f.pupilColor, 0f), shine = Flat(n, "Shine", Color.white, 0f);

        Transform w = Disc(face, "EyeWhite", white, new Vector3(0f, eyeY, 0.506f), new Vector3(f.eye, 0.012f, f.eye));
        Part(w, "Rim", cylinder, rim, new Vector3(0f, -0.5f, 0f), false).localScale = new Vector3(1.1f, 0.5f, 1.1f);
        Transform ir = Disc(face, "Iris", iris, new Vector3(0f, eyeY, 0.522f), new Vector3(f.iris, 0.01f, f.iris));
        Part(ir, "Rim", cylinder, irisRim, new Vector3(0f, -0.5f, 0f), false).localScale = new Vector3(1.1f, 0.5f, 1.1f);
        Part(ir, "Pupil", cylinder, pupil, new Vector3(0f, 1.1f, 0f), false).localScale = new Vector3(0.55f, 1f, 0.55f);
        Transform s1 = Disc(face, "Shine", shine, new Vector3(-f.iris * 0.2f, eyeY + f.iris * 0.2f, 0.545f), new Vector3(f.iris * 0.3f, 0.006f, f.iris * 0.3f));
        Transform s2 = Disc(face, "Shine2", shine, new Vector3(f.iris * 0.18f, eyeY - f.iris * 0.2f, 0.545f), new Vector3(f.iris * 0.14f, 0.006f, f.iris * 0.14f));

        var brows = new List<Transform>();
        if (f.browColor.a > 0f)
            for (int s = -1; s <= 1; s += 2)
                brows.Add(Part(face, "Brow", RBox("Brow_" + n, f.brow, Mathf.Min(f.brow.y, f.brow.z) * 0.45f), Flat(n, "Brow", f.browColor, 0.4f), new Vector3(s * f.browX, f.browY, 0.514f), false));
        var cheeks = new List<Transform>();
        if (f.cheekColor.a > 0f)
            for (int s = -1; s <= 1; s += 2)
                cheeks.Add(Disc(face, "Cheek", Flat(n, "Cheek", f.cheekColor, 0.5f), new Vector3(s * f.cheekX, f.cheekY, 0.503f), new Vector3(0.1f, 0.006f, 0.06f)));

        var mouth = new GameObject("Mouth");
        mouth.transform.SetParent(face, false);
        mouth.transform.localPosition = new Vector3(0f, f.mouthY, 0.514f);
        var mf = mouth.AddComponent<MeshFilter>();
        var mr = mouth.AddComponent<MeshRenderer>();
        var mm = Flat(n, "Mouth", f.mouthColor, 0.2f);
        mm.SetFloat("_Cull", (float)CullMode.Off);
        mr.sharedMaterial = mm;
        Quiet(mr);

        c.eyeWhites = new[] { w };
        c.pupils = new[] { ir };
        c.shines = new[] { s1, s2 };
        c.brows = brows.ToArray();
        c.cheeks = cheeks.ToArray();
        c.mouth = mf;
    }

    static void Personality(SoulCharacter c, float eyeOpen, float browTilt, float smile, float mouthWidth, Vector2 blink, float blinkSec,
                            float slowBlink, float yawn, float breathe, float squash, float cheek, float pupilOffset)
    {
        c.eyeOpen = eyeOpen; c.browTilt = browTilt; c.smile = smile; c.mouthWidth = mouthWidth; c.blinkEvery = blink;
        c.blinkSeconds = blinkSec; c.slowBlinkChance = slowBlink; c.yawnEvery = yawn; c.breathe = breathe; c.landSquash = squash; c.cheekGlow = cheek;
        c.maxPupilOffset = pupilOffset;
    }

    static CubeSkin Save(SoulCharacter c, string n, string id, string display, string tagline, SkinRarity rarity, int price,
                         Color ui, Color trailHead, Color trailMid, Material body)
    {
        string prefabPath = PrefabDir + "/Soul_" + n + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(c.gameObject, prefabPath);
        Object.DestroyImmediate(c.gameObject);

        string skinPath = SkinDir + "/Skin_" + id + ".asset";
        var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(skinPath);
        bool isNew = skin == null;
        if (isNew) skin = ScriptableObject.CreateInstance<CubeSkin>();
        skin.id = id;
        skin.displayName = display;
        skin.tagline = tagline;
        skin.rarity = rarity;
        skin.price = price;
        skin.mesh = null;
        skin.material = body;
        skin.keepSceneLook = false;
        skin.uiColor = ui;
        skin.characterPrefab = prefab;
        skin.sceneCharacter = false;
        skin.overrideTrail = true;
        skin.trailHead = trailHead;
        skin.trailMid = trailMid;
        skin.trailTail = new Color(trailMid.r, trailMid.g, trailMid.b, 0f);
        skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(skin.id);   // its aura (Tools > Characters > Auras), if built
        skin.rollSfx = null;
        skin.landingSquash = 0f;   // the character squashes itself
        skin.deathBurstPrefab = null;
        if (isNew) AssetDatabase.CreateAsset(skin, skinPath);
        else EditorUtility.SetDirty(skin);
        return skin;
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

    // A mesh part. inked = the character's outline as a second material (the mesh is drawn again as the ink rim).
    static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, bool inked = true)
    {
        Transform t = Pivot(parent, name, pos, Vector3.zero);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = t.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterials = inked && ink != null && mesh != cylinder ? new[] { mat, ink } : new[] { mat };
        Quiet(r);
        return t;
    }

    // A flat disc facing out of +Z: the cylinder's axis turned onto Z. scale.x / scale.z are the DIAMETERS (the built-in
    // cylinder mesh is 2 wide), scale.y half its thickness.
    static Transform Disc(Transform parent, string name, Material mat, Vector3 pos, Vector3 scale)
    {
        Transform t = Part(parent, name, cylinder, mat, pos, false);
        t.localRotation = Quaternion.Euler(90f, 0f, 0f);
        t.localScale = new Vector3(scale.x * 0.5f, scale.y, scale.z * 0.5f);
        return t;
    }

    static void Quiet(Renderer r)
    {
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    // ================================================================== materials (matte, flat tone, ink)

    static Material Flat(string n, string part, Color c, float tone, float ribFreq = 0f, float ribAmount = 0f)
    {
        var m = LoadOrNewMat(n, part, flatShader);
        c.a = 1f;
        m.SetColor("_BaseColor", c);
        m.SetFloat("_ToneAmount", tone);
        m.SetFloat("_RibFreq", ribFreq);
        m.SetFloat("_RibAmount", ribAmount);
        m.SetFloat("_Cull", (float)CullMode.Back);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Ink(string n, Color c)
    {
        var m = LoadOrNewMat(n, "Ink", outlineShader);
        m.SetColor("_OutlineColor", c);
        m.SetFloat("_OutlineWidth", InkWidth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material LoadOrNewMat(string n, string part, Shader shader)
    {
        string dir = MatDir + "/" + n;
        EnsureFolder(dir);
        string path = dir + "/M_" + n + "_" + part + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != shader) m.shader = shader;
        return m;
    }

    // ================================================================== meshes

    // Saves (or overwrites) a generated mesh, first baking its position-welded smooth normals into UV3 for the ink.
    static Mesh SaveMesh(Mesh mesh)
    {
        BakeInkNormals(mesh);
        string path = MeshDir + "/" + mesh.name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        existing.Clear();
        EditorUtility.CopySerialized(mesh, existing);
        existing.name = mesh.name;
        Object.DestroyImmediate(mesh);
        return existing;
    }

    static void BakeInkNormals(Mesh mesh)
    {
        Vector3[] v = mesh.vertices, nm = mesh.normals;
        var sum = new Dictionary<Vector3Int, Vector3>();
        var keys = new Vector3Int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            keys[i] = Vector3Int.RoundToInt(v[i] * 10000f);
            sum.TryGetValue(keys[i], out Vector3 s);
            sum[keys[i]] = s + nm[i];
        }
        var smooth = new List<Vector3>(v.Length);
        for (int i = 0; i < v.Length; i++) smooth.Add(sum[keys[i]].normalized);
        mesh.SetUVs(3, smooth);
    }

    // A box with rounded edges. Not named "Cube" on purpose: SkinApplier re-skins every runner mesh called "Cube".
    static Mesh RBox(string name, Vector3 size, float radius, int segs = 3)
    {
        if (meshes.TryGetValue(name, out Mesh cached)) return cached;
        Vector3 h = size * 0.5f;
        float r = Mathf.Min(radius, Mathf.Min(h.x, Mathf.Min(h.y, h.z)));
        Vector3 inner = h - Vector3.one * r;
        var v = new List<Vector3>(); var nm = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 N in normals)
        {
            Vector3 U = Mathf.Abs(N.x) > 0.5f ? Vector3.forward : Vector3.right;
            Vector3 V = Mathf.Abs(N.y) > 0.5f ? Vector3.forward : Vector3.up;
            float hn = Mathf.Abs(Vector3.Dot(h, N)), hu = Mathf.Abs(Vector3.Dot(h, U)), hv = Mathf.Abs(Vector3.Dot(h, V));
            float[] cu = Coords(hu, r, segs), cv = Coords(hv, r, segs);
            int b = v.Count, nu = cu.Length;
            for (int j = 0; j < cv.Length; j++)
                for (int i = 0; i < nu; i++)
                {
                    Vector3 p = N * hn + U * cu[i] + V * cv[j];
                    Vector3 q = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                    Vector3 d = p - q;
                    Vector3 nn = d.sqrMagnitude > 1e-12f ? d.normalized : N;
                    v.Add(q + nn * r);
                    nm.Add(nn);
                    uv.Add(new Vector2(cu[i] / (2f * hu) + 0.5f, cv[j] / (2f * hv) + 0.5f));
                }
            bool front = Vector3.Dot(Vector3.Cross(U, V), N) > 0f;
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
        mesh.RecalculateBounds();
        mesh = SaveMesh(mesh);
        meshes[name] = mesh;
        return mesh;
    }

    static float[] Coords(float half, float r, int segs)
    {
        var list = new List<float>();
        float flat = half - r;
        for (int k = segs; k >= 0; k--) list.Add(-flat - r * Mathf.Tan(Mathf.PI * 0.25f * k / segs));
        for (int k = 0; k <= segs; k++) list.Add(flat + r * Mathf.Tan(Mathf.PI * 0.25f * k / segs));
        return list.ToArray();
    }

    // A cartoon cloud (afro, puff): the union of `lumps` spheres spread evenly over a core, seen from its centre - a
    // scalloped silhouette with soft creases between the puffs - then stretched to `radii`. Welded, smooth.
    static Mesh Cloud(string name, Vector3 radii, int lumps, float lumpRadius, float core, int seed)
    {
        if (meshes.TryGetValue(name, out Mesh cached)) return cached;
        var rng = new System.Random(seed);
        var centres = new Vector3[lumps]; var rads = new float[lumps];
        float centreDist = 1f - lumpRadius;
        for (int i = 0; i < lumps; i++)
        {
            float y = 1f - 2f * (i + 0.5f) / lumps, rr = Mathf.Sqrt(1f - y * y), phi = i * 2.39996323f + (float)rng.NextDouble() * 0.3f;
            centres[i] = new Vector3(Mathf.Cos(phi) * rr, y, Mathf.Sin(phi) * rr) * centreDist;
            rads[i] = lumpRadius * (0.85f + 0.3f * (float)rng.NextDouble());
        }
        const int lat = 40, lon = 64;
        var v = new List<Vector3>(); var tri = new List<int>();
        System.Func<Vector3, Vector3> surf = d =>
        {
            float t = core * centreDist + lumpRadius * 0.2f;
            for (int i = 0; i < lumps; i++)
            {
                float b = Vector3.Dot(d, centres[i]);
                float disc = rads[i] * rads[i] - (centres[i].sqrMagnitude - b * b);
                if (disc > 0f) t = Mathf.Max(t, b + Mathf.Sqrt(disc));
            }
            return Vector3.Scale(d * t, radii);
        };
        v.Add(surf(Vector3.up));
        for (int i = 1; i < lat; i++)
        {
            float th = Mathf.PI * i / lat;
            for (int j = 0; j < lon; j++)
            {
                float ph = 2f * Mathf.PI * j / lon;
                v.Add(surf(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph))));
            }
        }
        v.Add(surf(Vector3.down));
        int south = v.Count - 1;
        System.Func<int, int, int> idx = (i, j) => 1 + (i - 1) * lon + ((j % lon) + lon) % lon;
        for (int j = 0; j < lon; j++) { tri.Add(0); tri.Add(idx(1, j + 1)); tri.Add(idx(1, j)); }
        for (int i = 1; i < lat - 1; i++)
            for (int j = 0; j < lon; j++)
            {
                int a = idx(i, j), b = idx(i, j + 1), c = idx(i + 1, j), d = idx(i + 1, j + 1);
                tri.Add(a); tri.Add(b); tri.Add(c);
                tri.Add(b); tri.Add(d); tri.Add(c);
            }
        for (int j = 0; j < lon; j++) { tri.Add(south); tri.Add(idx(lat - 1, j)); tri.Add(idx(lat - 1, j + 1)); }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh = SaveMesh(mesh);
        meshes[name] = mesh;
        return mesh;
    }

    // A rounded box whose edges grow shaggy fur tufts: every point within a band of an edge is pushed out diagonally
    // (away from that edge) by a row of pointed tufts of varying length. The middle of each face stays flat, so the face
    // features never sink in; the bottom stays clean so it sits on the rail. Welded, smooth.
    static Mesh FuzzBox(string name, float half, float radius, int grid, float tuftLength, int seed)
    {
        if (meshes.TryGetValue(name, out Mesh cached)) return cached;
        float inner = half - radius;
        var verts = new List<Vector3>(); var tri = new List<int>();
        var weld = new Dictionary<Vector3Int, int>();
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 N in normals)
        {
            Vector3 U = Mathf.Abs(N.x) > 0.5f ? Vector3.forward : Vector3.right;
            Vector3 V = Mathf.Abs(N.y) > 0.5f ? Vector3.forward : Vector3.up;
            var ids = new int[(grid + 1) * (grid + 1)];
            for (int j = 0; j <= grid; j++)
                for (int i = 0; i <= grid; i++)
                {
                    Vector3 p = N * half + U * Mathf.Lerp(-half, half, i / (float)grid) + V * Mathf.Lerp(-half, half, j / (float)grid);
                    Vector3 key3 = p * 10000f;
                    var key = new Vector3Int(Mathf.RoundToInt(key3.x), Mathf.RoundToInt(key3.y), Mathf.RoundToInt(key3.z));
                    if (!weld.TryGetValue(key, out int id))
                    {
                        id = verts.Count;
                        weld[key] = id;
                        verts.Add(FurPoint(p, half, inner, radius, tuftLength, seed));
                    }
                    ids[j * (grid + 1) + i] = id;
                }
            bool front = Vector3.Dot(Vector3.Cross(U, V), N) > 0f;
            for (int j = 0; j < grid; j++)
                for (int i = 0; i < grid; i++)
                {
                    int a = ids[j * (grid + 1) + i], b = ids[j * (grid + 1) + i + 1], c = ids[(j + 1) * (grid + 1) + i], d = ids[(j + 1) * (grid + 1) + i + 1];
                    if (front) { tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(b); tri.Add(d); tri.Add(c); }
                    else { tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d); }
                }
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh = SaveMesh(mesh);
        meshes[name] = mesh;
        return mesh;
    }

    static Vector3 FurPoint(Vector3 p, float half, float inner, float radius, float tuftLength, int seed)
    {
        // onto the rounded box
        Vector3 q = new Vector3(Mathf.Clamp(p.x, -inner, inner), Mathf.Clamp(p.y, -inner, inner), Mathf.Clamp(p.z, -inner, inner));
        Vector3 d = p - q;
        Vector3 pos = q + (d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.up) * radius;

        // which edge: the two largest axes; the tufts run along the smallest
        float ax = Mathf.Abs(pos.x) / half, ay = Mathf.Abs(pos.y) / half, az = Mathf.Abs(pos.z) / half;
        int minAxis = ax <= ay && ax <= az ? 0 : (ay <= az ? 1 : 2);
        float second = minAxis == 0 ? Mathf.Min(ay, az) : minAxis == 1 ? Mathf.Min(ax, az) : Mathf.Min(ax, ay);
        float band = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0.98f, second));
        band *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.46f, -0.28f, pos.y));   // no fur under the cube
        if (band <= 0f) return pos;
        Vector3 edgeOut = pos; edgeOut[minAxis] = 0f;
        edgeOut = new Vector3(Mathf.Sign(edgeOut.x) * (minAxis == 0 ? 0f : 1f), Mathf.Sign(edgeOut.y) * (minAxis == 1 ? 0f : 1f), Mathf.Sign(edgeOut.z) * (minAxis == 2 ? 0f : 1f)).normalized;
        int edgeId = minAxis * 4 + (pos[(minAxis + 1) % 3] > 0 ? 1 : 0) + (pos[(minAxis + 2) % 3] > 0 ? 2 : 0);

        // a row of pointed tufts along the edge, each its own length and a little lean
        float along = pos[minAxis] * 7.5f + Hash(edgeId, seed) * 3f;
        float cell = Mathf.Floor(along), f = along - cell;
        float spike = Mathf.Pow(1f - Mathf.Abs(2f * f - 1f), 1.7f);
        float len = tuftLength * (0.6f + 0.7f * Hash((int)cell * 31 + edgeId, seed));
        Vector3 lean = Vector3.zero; lean[minAxis] = (Hash((int)cell * 17 + edgeId, seed) - 0.5f) * 0.6f;
        return pos + (edgeOut + lean).normalized * (len * spike * band);
    }

    static float Hash(int x, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + seed * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
        }
    }

    // A curled fur tuft / cowlick: a cone along +Y whose tip bends forward (+Z). Smooth.
    static Mesh Tuft(string name, float length, float radius, float bend)
    {
        if (meshes.TryGetValue(name, out Mesh cached)) return cached;
        const int sides = 10, rings = 8;
        var v = new List<Vector3>(); var tri = new List<int>();
        for (int r = 0; r < rings; r++)
        {
            float t = r / (float)rings;
            float rad = radius * Mathf.Pow(1f - t, 0.9f);
            Vector3 c = new Vector3(0f, t * length, bend * t * t);
            for (int s = 0; s < sides; s++)
            {
                float a = 2f * Mathf.PI * s / sides;
                v.Add(c + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad));
            }
        }
        v.Add(new Vector3(0f, length, bend));
        int tip = v.Count - 1;
        for (int r = 0; r < rings - 1; r++)
            for (int s = 0; s < sides; s++)
            {
                int a = r * sides + s, b = r * sides + (s + 1) % sides, c = a + sides, d = b + sides;
                tri.Add(a); tri.Add(c); tri.Add(b);
                tri.Add(b); tri.Add(c); tri.Add(d);
            }
        for (int s = 0; s < sides; s++) { tri.Add((rings - 1) * sides + s); tri.Add(tip); tri.Add((rings - 1) * sides + (s + 1) % sides); }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh = SaveMesh(mesh);
        meshes[name] = mesh;
        return mesh;
    }

    // A triangle (base w on the pivot, apex h up) d thick - an ear, a fang.
    static Mesh Prism(string name, float w, float h, float d)
    {
        if (meshes.TryGetValue(name, out Mesh cached)) return cached;
        Vector3 a = new Vector3(-w * 0.5f, 0f, 0f), b = new Vector3(w * 0.5f, 0f, 0f), c = new Vector3(0f, h, 0f), f = Vector3.forward * (d * 0.5f);
        var polys = new List<Vector3[]>
        {
            new[] { a + f, b + f, c + f }, new[] { a - f, b - f, c - f },
            new[] { a + f, a - f, b - f, b + f }, new[] { b + f, b - f, c - f, c + f }, new[] { c + f, c - f, a - f, a + f },
        };
        Mesh m = SaveMesh(Convex(name, polys));
        meshes[name] = m;
        return m;
    }

    static Mesh Convex(string name, List<Vector3[]> polys)
    {
        Vector3 centre = Vector3.zero; int count = 0;
        foreach (var p in polys) foreach (var q in p) { centre += q; count++; }
        centre /= Mathf.Max(1, count);
        var v = new List<Vector3>(); var nm = new List<Vector3>(); var tri = new List<int>();
        foreach (var p in polys)
        {
            Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
            bool flip = Vector3.Dot(n, p[0] - centre) < 0f;
            if (flip) n = -n;
            int b = v.Count;
            foreach (var q in p) { v.Add(q); nm.Add(n); }
            for (int k = 1; k < p.Length - 1; k++)
            {
                tri.Add(b);
                if (!flip) { tri.Add(b + k); tri.Add(b + k + 1); }
                else { tri.Add(b + k + 1); tri.Add(b + k); }
            }
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetNormals(nm); mesh.SetTriangles(tri, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
