using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Soul Cubes > Build Fuzzo &amp; Gloop Friends (2026-12-07): four cousins of Fuzzo and Gloop in the same matte,
/// cartoon-inked one-eyed style (SoulCharacter faces), each with its own look and mood:
///   Fizzo  - sky-blue shaggy monster with curled cream horns, one snaggle tooth and a cheeky grin (mischievous)
///   Fuzzle - lilac fluffball with long floppy ears, freckles and a big blush (shy, sweet)
///   Blorp  - bubblegum slime on a blue puddle, a wobbling bubble on its head and sparkly eyes (excited)
///   Slurp  - aqua slime melting like a popsicle, tongue out, long drips, yawns (goofy)
/// Totem-sized: the base 1-unit cube reads a little smaller on screen than the totem (its dark ink melts into the scene), so the rig is grown by FriendScale (bottom kept
/// on the leg). Fuzzo and Gloop get the same (Grow in their builds). Meshes / materials use the new names only, so nothing
/// of the first five is overwritten. Skins go into the shop through ShopLineup.Place (price-sorted, benched ids skipped).
/// </summary>
public static partial class ExpressiveCubeBuilder
{
    /// <summary>Rig scale that puts a Soul Cube at the totem's on-screen size (PalsBuilder.MeasurePrefabs).</summary>
    public const float FriendScale = 1.05f;

    /// <summary>Grows a character's rig about its body centre, keeping the bottom on the leg (SoulCharacter keeps the rest
    /// scale / position it finds and squashes from there).</summary>
    static void Grow(Transform rig, float s)
    {
        rig.localScale = Vector3.one * s;
        rig.localPosition = new Vector3(0f, 0.5f * (s - 1f), 0f);
    }

    [MenuItem("Tools/Soul Cubes/Build Fuzzo & Gloop Friends")]
    public static void BuildFriendsMenu() { Debug.Log(BuildFriends()); }

    public static string BuildFriends()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Soul friends: leave Play mode first.";
        foreach (string d in new[] { Root, MeshDir, MatDir, SkinDir, "Assets/Characters", PrefabDir }) EnsureFolder(d);
        flatShader = Shader.Find("SoulCubes/SoulFlat");
        outlineShader = Shader.Find("SoulCubes/SoulOutline");
        if (flatShader == null || outlineShader == null) return "Soul friends: SoulFlat / SoulOutline shader missing.";
        cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
        meshes.Clear();

        preview = EditorSceneManager.NewPreviewScene();
        var made = new List<CubeSkin>();
        try
        {
            made.Add(BuildFizzo());
            made.Add(BuildFuzzle());
            made.Add(BuildBlorp());
            made.Add(BuildSlurp());
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); ink = null; }
        var log = new List<string>();
        foreach (CubeSkin s in made)
        {
            if (s == null) continue;
            if (ShopLineup.IsBenched(s.id)) { log.Add(s.displayName + " benched"); continue; }
            ShopLineup.Place(s);
            log.Add(s.displayName + " " + s.price);
        }
        AssetDatabase.SaveAssets();
        return "[Soul friends] " + string.Join(", ", log);
    }

    // ------------------------------------------------------------------ Fizzo: Fuzzo's mischievous blue cousin
    static CubeSkin BuildFizzo()
    {
        const string n = "Fizzo";
        Color fur = new Color(0.3f, 0.64f, 0.98f), furDark = new Color(0.14f, 0.36f, 0.76f), horn = new Color(1f, 0.92f, 0.74f);
        ink = Ink(n, new Color(0.06f, 0.14f, 0.36f));
        var body = Flat(n, "Body", fur, 1f);
        var c = NewCharacter(n, body, out Transform rig, FuzzBox("FuzzBody_Fizzo", 0.5f, 0.1f, 32, 0.11f, 23));
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.64f, iris = 0.4f, irisColor = new Color(0.98f, 0.7f, 0.1f), pupilColor = new Color(0.1f, 0.06f, 0.02f),
            browColor = furDark, brow = new Vector3(0.2f, 0.06f, 0.03f), browY = 0.41f, browX = 0.17f,
            mouthColor = new Color(0.36f, 0.06f, 0.14f), mouthY = -0.31f, cheekColor = new Color(1f, 0.56f, 0.7f), cheekX = 0.33f, cheekY = -0.13f,
        });
        // one snaggle tooth, off to the side
        Material tooth = Flat(n, "Tooth", new Color(1f, 0.97f, 0.9f), 0.2f);
        Part(c.faceRoot, "Tooth", Prism("Prism_0.08x0.1", 0.08f, 0.1f, 0.02f), tooth, new Vector3(0.09f, -0.28f, 0.516f), false).localRotation = Quaternion.Euler(0f, 0f, 180f);
        // curled cream horns on sprung pivots, and a little fur tuft between them
        var pivots = new List<Transform>();
        Mesh hornMesh = Tuft("Tuft_Fizzo_Horn", 0.34f, 0.085f, 0.34f);
        Material hornMat = Flat(n, "Horn", horn, 0.6f);
        for (int s = -1; s <= 1; s += 2)
        {
            Transform p = Pivot(rig, s < 0 ? "HornL" : "HornR", new Vector3(s * 0.3f, 0.48f, 0.02f), new Vector3(0f, s < 0 ? 180f : 0f, -s * 28f));
            Part(p, "Horn", hornMesh, hornMat, Vector3.zero);
            pivots.Add(p);
        }
        Material furMat = Flat(n, "Tuft", fur, 1f);
        Transform crest = Pivot(rig, "Tuft", new Vector3(0f, 0.47f, 0.05f), Vector3.zero);
        Part(crest, "Tuft", Tuft("Tuft_Fizzo_Crest", 0.22f, 0.07f, 0.16f), furMat, Vector3.zero).localRotation = Quaternion.Euler(-14f, 0f, 8f);
        pivots.Add(crest);
        c.wobblers = pivots.ToArray();
        Personality(c, eyeOpen: 1.05f, browTilt: 7f, smile: 0.85f, mouthWidth: 0.32f, blink: new Vector2(2f, 4.6f), blinkSec: 0.11f,
                    slowBlink: 0.08f, yawn: 0f, breathe: 0.024f, squash: 0.18f, cheek: 0.75f, pupilOffset: 0.07f);
        Grow(rig, FriendScale);
        return Save(c, n, "soul_fizzo", "Fizzo", "Up to something. Always.", SkinRarity.Common, 1800,
                    new Color(0.3f, 0.64f, 0.98f), new Color(0.75f, 0.9f, 1f), new Color(0.3f, 0.6f, 1f), body);
    }

    // ------------------------------------------------------------------ Fuzzle: the shy lilac one with floppy ears
    static CubeSkin BuildFuzzle()
    {
        const string n = "Fuzzle";
        Color fur = new Color(0.78f, 0.6f, 0.98f), furDark = new Color(0.52f, 0.34f, 0.8f), inner = new Color(1f, 0.72f, 0.86f);
        ink = Ink(n, new Color(0.24f, 0.1f, 0.38f));
        var body = Flat(n, "Body", fur, 1f);
        var c = NewCharacter(n, body, out Transform rig, FuzzBox("FuzzBody_Fuzzle", 0.5f, 0.12f, 32, 0.08f, 31));
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.64f, iris = 0.41f, irisColor = new Color(0.16f, 0.72f, 0.68f), pupilColor = new Color(0.04f, 0.12f, 0.12f),
            browColor = furDark, brow = new Vector3(0.16f, 0.045f, 0.025f), browY = 0.42f, browX = 0.16f,
            mouthColor = new Color(0.5f, 0.12f, 0.24f), mouthY = -0.33f, cheekColor = new Color(1f, 0.5f, 0.66f), cheekX = 0.33f, cheekY = -0.14f,
        });
        // freckles across the cheeks
        Material freckle = Flat(n, "Freckle", new Color(0.5f, 0.3f, 0.76f), 0.3f);
        for (int s = -1; s <= 1; s += 2)
            for (int k = 0; k < 3; k++)
                Disc(c.faceRoot, "Freckle", freckle, new Vector3(s * (0.3f + 0.06f * k), -0.25f + 0.035f * (k % 2), 0.512f), new Vector3(0.042f, 0.004f, 0.042f));
        // long floppy ears hanging off the top corners (twitch + wobble)
        var pivots = new List<Transform>(); var twitch = new List<Transform>();
        Mesh ear = RBox("Box_Fuzzle_Ear_0.17x0.46x0.08", new Vector3(0.17f, 0.46f, 0.08f), 0.07f);
        Mesh earIn = RBox("Box_Fuzzle_EarIn_0.09x0.32x0.02", new Vector3(0.09f, 0.32f, 0.02f), 0.01f);
        Material earMat = Flat(n, "Ear", fur, 1f), inMat = Flat(n, "EarInner", inner, 0.6f);
        for (int s = -1; s <= 1; s += 2)
        {
            Transform p = Pivot(rig, s < 0 ? "EarL" : "EarR", new Vector3(s * 0.46f, 0.44f, 0.02f), new Vector3(0f, 0f, -s * 145f));   // lop ears: out, then down the sides
            Transform t = Pivot(p, "Twitch", Vector3.zero, Vector3.zero);
            Part(t, "Ear", ear, earMat, new Vector3(0f, 0.21f, 0f));
            Part(t, "Inner", earIn, inMat, new Vector3(0f, 0.22f, 0.045f), false);
            pivots.Add(p); twitch.Add(t);
        }
        c.wobblers = pivots.ToArray();
        c.twitchers = twitch.ToArray();
        Personality(c, eyeOpen: 1.15f, browTilt: -8f, smile: 0.6f, mouthWidth: 0.16f, blink: new Vector2(2.4f, 5.2f), blinkSec: 0.14f,
                    slowBlink: 0.25f, yawn: 0f, breathe: 0.026f, squash: 0.2f, cheek: 1f, pupilOffset: 0.06f);
        Grow(rig, FriendScale);
        return Save(c, n, "soul_fuzzle", "Fuzzle", "Too shy to say hi. Waves anyway.", SkinRarity.Rare, 3200,
                    new Color(0.78f, 0.6f, 0.98f), new Color(1f, 0.85f, 1f), new Color(0.75f, 0.55f, 1f), body);
    }

    // ------------------------------------------------------------------ Blorp: Gloop's excited bubblegum cousin
    static CubeSkin BuildBlorp()
    {
        const string n = "Blorp";
        Color pink = new Color(1f, 0.48f, 0.72f), goo = new Color(1f, 0.7f, 0.86f), blue = new Color(0.28f, 0.58f, 1f);
        ink = Ink(n, new Color(0.4f, 0.08f, 0.24f));
        var body = Flat(n, "Body", pink, 1f);
        var c = NewCharacter(n, body, out Transform rig, RBox("Box_1_r16", Vector3.one, 0.16f));
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.64f, iris = 0.4f, irisColor = new Color(0.6f, 0.28f, 0.92f), pupilColor = new Color(0.12f, 0.04f, 0.2f),
            browColor = new Color(0.78f, 0.24f, 0.5f), brow = new Vector3(0.17f, 0.035f, 0.02f), browY = 0.41f, browX = 0.17f,
            mouthColor = new Color(0.45f, 0.08f, 0.24f), mouthY = -0.33f, cheekColor = new Color(1f, 0.82f, 0.4f), cheekX = 0.34f, cheekY = -0.14f,
        });
        Part(rig, "Base", RBox("Box_1.06x0.16", new Vector3(1.06f, 0.16f, 1.06f), 0.05f), Flat(n, "Base", blue, 1f), new Vector3(0f, -0.42f, 0f));
        Material gooMat = Flat(n, "Goo", goo, 1f);
        Part(rig, "GooCap", RBox("Box_1.05x0.12_r06", new Vector3(1.05f, 0.12f, 1.05f), 0.06f), gooMat, new Vector3(0f, 0.5f, 0f));
        Vector4[] drips = { new Vector4(-0.455f, 0.38f, 0.455f, 0.1f), new Vector4(0.455f, 0.34f, 0.455f, 0.14f), new Vector4(0.455f, 0.38f, -0.455f, 0.1f),
                            new Vector4(-0.2f, 0.36f, -0.5f, 0.12f), new Vector4(-0.5f, 0.35f, -0.1f, 0.13f) };
        foreach (Vector4 d in drips) Part(rig, "Drip", capsule, gooMat, new Vector3(d.x, d.y, d.z)).localScale = new Vector3(0.09f, d.w, 0.09f);
        // a bubble blown off the top, wobbling on a spring, with a shine
        Transform bub = Pivot(rig, "Bubble", new Vector3(0.18f, 0.6f, -0.05f), Vector3.zero);
        Part(bub, "Ball", sphere, Flat(n, "Bubble", new Color(1f, 0.86f, 0.94f), 0.3f), new Vector3(0f, 0.12f, 0f)).localScale = Vector3.one * 0.24f;
        Part(bub, "Shine", sphere, Flat(n, "BubbleShine", Color.white, 0f), new Vector3(-0.05f, 0.17f, 0.09f), false).localScale = new Vector3(0.06f, 0.06f, 0.02f);
        // sparkles on the face
        Material spark = Flat(n, "Sparkle", new Color(1f, 1f, 0.85f), 0f);
        Disc(c.faceRoot, "Sparkle", spark, new Vector3(-0.38f, 0.32f, 0.505f), new Vector3(0.05f, 0.004f, 0.05f));
        Disc(c.faceRoot, "Sparkle", spark, new Vector3(0.36f, 0.28f, 0.505f), new Vector3(0.035f, 0.004f, 0.035f));
        c.wobblers = new[] { bub };
        Personality(c, eyeOpen: 1.15f, browTilt: -4f, smile: 1f, mouthWidth: 0.3f, blink: new Vector2(1.4f, 3.2f), blinkSec: 0.09f,
                    slowBlink: 0f, yawn: 0f, breathe: 0.032f, squash: 0.24f, cheek: 0.9f, pupilOffset: 0.075f);
        Grow(rig, FriendScale);
        return Save(c, n, "soul_blorp", "Blorp", "Pop goes the pal!", SkinRarity.Common, 1200,
                    new Color(1f, 0.5f, 0.74f), new Color(1f, 0.8f, 0.92f), new Color(1f, 0.45f, 0.7f), body);
    }

    // ------------------------------------------------------------------ Slurp: the goofy melting popsicle slime
    static CubeSkin BuildSlurp()
    {
        const string n = "Slurp";
        Color aqua = new Color(0.28f, 0.84f, 0.9f), goo = new Color(0.56f, 0.95f, 0.96f), violet = new Color(0.4f, 0.32f, 0.86f);
        ink = Ink(n, new Color(0.04f, 0.26f, 0.32f));
        var body = Flat(n, "Body", aqua, 1f);
        var c = NewCharacter(n, body, out Transform rig, RBox("Box_1_r16", Vector3.one, 0.16f));
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.62f, iris = 0.39f, irisColor = new Color(1f, 0.52f, 0.16f), pupilColor = new Color(0.16f, 0.06f, 0.02f),
            browColor = new Color(0.12f, 0.5f, 0.56f), brow = new Vector3(0.17f, 0.035f, 0.02f), browY = 0.4f, browX = 0.17f,
            mouthColor = new Color(0.4f, 0.1f, 0.2f), mouthY = -0.33f, cheekColor = new Color(1f, 0.6f, 0.7f), cheekX = 0.34f, cheekY = -0.15f,
        });
        Part(rig, "Base", RBox("Box_1.07x0.14", new Vector3(1.07f, 0.14f, 1.07f), 0.06f), Flat(n, "Base", violet, 1f), new Vector3(0f, -0.43f, 0f));
        Material gooMat = Flat(n, "Goo", goo, 1f);
        Part(rig, "GooCap", RBox("Box_1.05x0.14_r07", new Vector3(1.05f, 0.14f, 1.05f), 0.07f), gooMat, new Vector3(0f, 0.5f, 0f));
        // long melting drips, on springs so they swing
        var swing = new List<Transform>();
        Vector4[] drips = { new Vector4(-0.455f, 0.37f, 0.455f, 0.16f), new Vector4(0.455f, 0.41f, 0.455f, 0.1f), new Vector4(-0.455f, 0.38f, -0.455f, 0.14f),
                            new Vector4(0.455f, 0.35f, -0.455f, 0.19f), new Vector4(0.2f, 0.37f, -0.5f, 0.15f), new Vector4(0.5f, 0.38f, -0.15f, 0.13f) };
        foreach (Vector4 d in drips)
        {
            Transform p = Pivot(rig, "DripPivot", new Vector3(d.x, 0.48f, d.z), Vector3.zero);
            Part(p, "Drip", capsule, gooMat, new Vector3(0f, d.y - 0.48f, 0f)).localScale = new Vector3(0.1f, d.w, 0.1f);
            swing.Add(p);
        }
        // tongue poking out of the corner of the mouth
        Part(c.faceRoot, "Tongue", RBox("Box_Slurp_Tongue_0.11x0.13x0.05", new Vector3(0.11f, 0.13f, 0.05f), 0.04f), Flat(n, "Tongue", new Color(1f, 0.42f, 0.56f), 0.5f),
             new Vector3(0.1f, -0.4f, 0.53f)).localRotation = Quaternion.Euler(-20f, 0f, -14f);
        c.wobblers = swing.ToArray();
        Personality(c, eyeOpen: 0.95f, browTilt: 9f, smile: 0.8f, mouthWidth: 0.26f, blink: new Vector2(2.6f, 5.5f), blinkSec: 0.16f,
                    slowBlink: 0.3f, yawn: 9f, breathe: 0.03f, squash: 0.24f, cheek: 0.6f, pupilOffset: 0.07f);
        Grow(rig, FriendScale);
        return Save(c, n, "soul_slurp", "Slurp", "Melting? Nah. Chilling.", SkinRarity.Rare, 2600,
                    new Color(0.3f, 0.84f, 0.9f), new Color(0.85f, 1f, 1f), new Color(0.3f, 0.8f, 0.95f), body);
    }
}
