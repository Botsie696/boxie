using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Soul Cubes > Build Fuzzo Friends 2 (2026-12-11): four more one-eyed, cartoon-inked Fuzzo-style cubes (same
/// SoulCharacter faces, sprung pivots, FriendScale) - cheap and early:
///   Sudsy  - a kitchen-sponge cube (yellow, pores all over, a green scrubber pad underneath) with soap bubbles that boing on
///            top and two buck teeth (replaces Squish, which the user dropped; an ORIGINAL sponge - one eye, no shorts / tie)
///   Pomp   - a hot-pink fluffball with a big pom-pom on a springy stalk, round ears and buck teeth (bubbly)
///   Zizi   - a lime fur monster with purple tiger stripes and two antennae with glowing bobbles (playful)
///   Frosty - a snow-white yeti cube with curled ice-blue horns, a frosty tuft and blue cheeks (gentle)
/// Same rules as Friends: own mesh / material names only, skins into the shop through ShopLineup.Place.
/// </summary>
public static partial class ExpressiveCubeBuilder
{
    [MenuItem("Tools/Soul Cubes/Build Fuzzo Friends 2")]
    public static void BuildFriends2Menu() { Debug.Log(BuildFriends2()); }

    public static string BuildFriends2()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Soul friends 2: leave Play mode first.";
        foreach (string d in new[] { Root, MeshDir, MatDir, SkinDir, "Assets/Characters", PrefabDir }) EnsureFolder(d);
        flatShader = Shader.Find("SoulCubes/SoulFlat");
        outlineShader = Shader.Find("SoulCubes/SoulOutline");
        if (flatShader == null || outlineShader == null) return "Soul friends 2: SoulFlat / SoulOutline shader missing.";
        cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        capsule = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
        meshes.Clear();

        preview = EditorSceneManager.NewPreviewScene();
        var made = new List<CubeSkin>();
        try
        {
            made.Add(BuildSudsy());
            made.Add(BuildPomp());
            made.Add(BuildZizi());
            made.Add(BuildFrosty());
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
        return "[Soul friends 2] " + string.Join(", ", log);
    }

    // A face-out pivot for one side of the cube: its +Z is that face's outward normal.
    static Transform FacePivot(Transform rig, string name, Vector3 euler) => Pivot(rig, name, Vector3.zero, euler);

    // ------------------------------------------------------------------ Sudsy: the kitchen sponge
    static CubeSkin BuildSudsy()
    {
        const string n = "Sudsy";
        Color yellow = new Color(1f, 0.84f, 0.16f), pore = new Color(0.86f, 0.62f, 0.04f), green = new Color(0.2f, 0.72f, 0.25f);
        ink = Ink(n, new Color(0.4f, 0.26f, 0.02f));
        var body = Flat(n, "Body", yellow, 1f);
        var c = NewCharacter(n, body, out Transform rig, RBox("Box_Sudsy_Body_1x0.8", new Vector3(1f, 0.8f, 1f), 0.08f));
        rig.Find("Body").localPosition = new Vector3(0f, 0.1f, 0f);
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.6f, iris = 0.38f, irisColor = new Color(0.2f, 0.56f, 1f), pupilColor = new Color(0.04f, 0.1f, 0.24f),
            browColor = new Color(0.55f, 0.36f, 0.02f), brow = new Vector3(0.17f, 0.035f, 0.02f), browY = 0.43f, browX = 0.17f,
            mouthColor = new Color(0.5f, 0.12f, 0.1f), mouthY = -0.25f, cheekColor = new Color(1f, 0.5f, 0.42f), cheekX = 0.34f, cheekY = -0.1f,
        });
        c.faceRoot.localPosition = new Vector3(0f, 0.06f, 0f);
        // two buck teeth under the lip
        Material tooth = Flat(n, "Tooth", new Color(1f, 0.98f, 0.92f), 0.2f);
        Mesh toothMesh = RBox("Box_Sudsy_Tooth_0.07x0.08x0.03", new Vector3(0.07f, 0.08f, 0.03f), 0.012f);
        for (int s = -1; s <= 1; s += 2) Part(c.faceRoot, "Tooth", toothMesh, tooth, new Vector3(s * 0.04f, -0.25f, 0.512f), false);
        // the green scrubber pad underneath, ribbed
        Part(rig, "Scrubber", RBox("Box_Sudsy_Scrub_1.03x0.2", new Vector3(1.03f, 0.2f, 1.03f), 0.05f), Flat(n, "Scrub", green, 0.8f, 46f, 0.35f),
             new Vector3(0f, -0.4f, 0f));
        // pores on every visible face (kept off the eye and mouth)
        Material poreMat = Flat(n, "Pore", pore, 0.3f);
        var rng = new System.Random(23);
        var faces = new (string name, Vector3 euler, Vector2[] spots)[]
        {
            ("Front", Vector3.zero, new[] { new Vector2(-0.4f, 0.38f), new Vector2(0.39f, 0.4f), new Vector2(-0.41f, -0.18f), new Vector2(0.4f, -0.2f), new Vector2(0.24f, -0.27f), new Vector2(-0.26f, 0.44f) }),
            ("Left", new Vector3(0f, -90f, 0f), new[] { new Vector2(-0.3f, 0.3f), new Vector2(0.1f, 0.38f), new Vector2(0.32f, 0.1f), new Vector2(-0.15f, -0.05f), new Vector2(0.2f, -0.18f), new Vector2(-0.35f, -0.15f) }),
            ("Right", new Vector3(0f, 90f, 0f), new[] { new Vector2(0.3f, 0.32f), new Vector2(-0.1f, 0.36f), new Vector2(-0.32f, 0.08f), new Vector2(0.14f, -0.04f), new Vector2(-0.2f, -0.18f), new Vector2(0.36f, -0.16f) }),
            ("Top", new Vector3(-90f, 0f, 0f), new[] { new Vector2(-0.3f, -0.32f), new Vector2(0.32f, 0.3f), new Vector2(-0.28f, 0.3f), new Vector2(0.05f, -0.1f), new Vector2(0.34f, -0.3f) }),
            ("Back", new Vector3(0f, 180f, 0f), new[] { new Vector2(-0.3f, 0.3f), new Vector2(0.25f, 0.1f), new Vector2(-0.1f, -0.15f), new Vector2(0.3f, -0.2f) }),
        };
        foreach (var f in faces)
        {
            Transform fp = FacePivot(rig, "Pores" + f.name, f.euler);
            fp.localPosition = new Vector3(0f, 0.1f, 0f);
            float depth = f.name == "Top" ? 0.402f : 0.502f;   // the body is 0.8 tall (raised 0.1): its top sits at 0.5
            foreach (Vector2 p in f.spots)
            {
                float w = 0.06f + 0.06f * (float)rng.NextDouble(), h = w * (0.6f + 0.3f * (float)rng.NextDouble());
                Vector3 at = f.name == "Top" ? new Vector3(p.x, p.y, depth) : new Vector3(p.x, p.y * 0.72f, depth);
                Disc(fp, "Pore", poreMat, at, new Vector3(w, 0.004f, h)).localRotation *= Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f);
            }
        }
        // soap bubbles blown off the top, on springs
        var bubbles = new List<Transform>();
        Material bubbleMat = Flat(n, "Bubble", new Color(0.82f, 0.95f, 1f), 0.2f), shineMat = Flat(n, "BubbleShine", Color.white, 0f);
        Vector4[] bs = { new Vector4(-0.22f, 0.62f, 0.05f, 0.2f), new Vector4(0.16f, 0.72f, -0.08f, 0.27f), new Vector4(0.3f, 0.6f, 0.18f, 0.13f) };
        foreach (Vector4 b in bs)
        {
            Transform p = Pivot(rig, "Bubble", new Vector3(b.x, 0.5f, b.z), Vector3.zero);
            Part(p, "Ball", sphere, bubbleMat, new Vector3(0f, b.y - 0.5f, 0f)).localScale = Vector3.one * b.w;
            Part(p, "Shine", sphere, shineMat, new Vector3(-b.w * 0.2f, b.y - 0.5f + b.w * 0.22f, b.w * 0.36f), false).localScale = new Vector3(b.w * 0.25f, b.w * 0.25f, b.w * 0.08f);
            bubbles.Add(p);
        }
        c.wobblers = bubbles.ToArray();
        Personality(c, eyeOpen: 1.12f, browTilt: -5f, smile: 1f, mouthWidth: 0.34f, blink: new Vector2(1.8f, 4f), blinkSec: 0.1f,
                    slowBlink: 0f, yawn: 0f, breathe: 0.03f, squash: 0.3f, cheek: 0.9f, pupilOffset: 0.07f);
        Grow(rig, FriendScale);
        return Save(c, n, "soul_sudsy", "Sudsy", "Soaks up every coin.", SkinRarity.Common, 1300,
                    new Color(1f, 0.82f, 0.15f), new Color(0.85f, 0.97f, 1f), new Color(1f, 0.85f, 0.25f), body);
    }

    // ------------------------------------------------------------------ Pomp: the pom-pom fluffball
    static CubeSkin BuildPomp()
    {
        const string n = "Pomp";
        Color fur = new Color(1f, 0.36f, 0.66f), furDark = new Color(0.8f, 0.16f, 0.46f), pom = new Color(1f, 0.86f, 0.22f);
        ink = Ink(n, new Color(0.36f, 0.04f, 0.2f));
        var body = Flat(n, "Body", fur, 1f);
        var c = NewCharacter(n, body, out Transform rig, FuzzBox("FuzzBody_Pomp", 0.5f, 0.12f, 32, 0.1f, 41));
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.64f, iris = 0.41f, irisColor = new Color(0.14f, 0.78f, 0.74f), pupilColor = new Color(0.03f, 0.14f, 0.14f),
            browColor = furDark, brow = new Vector3(0.18f, 0.05f, 0.03f), browY = 0.42f, browX = 0.17f,
            mouthColor = new Color(0.45f, 0.06f, 0.2f), mouthY = -0.31f, cheekColor = new Color(1f, 0.75f, 0.3f), cheekX = 0.33f, cheekY = -0.13f,
        });
        Material tooth = Flat(n, "Tooth", new Color(1f, 0.98f, 0.92f), 0.2f);
        Mesh toothMesh = RBox("Box_Pomp_Tooth_0.07x0.09x0.03", new Vector3(0.07f, 0.09f, 0.03f), 0.014f);
        for (int s = -1; s <= 1; s += 2) Part(c.faceRoot, "Tooth", toothMesh, tooth, new Vector3(s * 0.04f, -0.29f, 0.516f), false);
        var pivots = new List<Transform>(); var twitch = new List<Transform>();
        // the pom-pom on a springy stalk
        Transform stalk = Pivot(rig, "PomStalk", new Vector3(0f, 0.48f, 0.02f), Vector3.zero);
        Part(stalk, "Stalk", Tuft("Tuft_Pomp_Stalk", 0.22f, 0.05f, 0.06f), Flat(n, "Stalk", fur, 1f), Vector3.zero);
        Part(stalk, "Pom", Cloud("Cloud_Pomp_Pom", new Vector3(0.17f, 0.17f, 0.17f), 14, 0.42f, 0.75f, 9), Flat(n, "Pom", pom, 0.8f), new Vector3(0.02f, 0.3f, 0f));
        pivots.Add(stalk);
        // round ears
        Material earMat = Flat(n, "Ear", fur, 1f), inMat = Flat(n, "EarInner", new Color(1f, 0.78f, 0.86f), 0.5f);
        for (int s = -1; s <= 1; s += 2)
        {
            Transform p = Pivot(rig, s < 0 ? "EarL" : "EarR", new Vector3(s * 0.36f, 0.47f, 0.02f), new Vector3(0f, 0f, -s * 22f));
            Transform t = Pivot(p, "Twitch", Vector3.zero, Vector3.zero);
            Part(t, "Ear", sphere, earMat, new Vector3(0f, 0.08f, 0f)).localScale = new Vector3(0.2f, 0.2f, 0.09f);
            Part(t, "Inner", sphere, inMat, new Vector3(0f, 0.08f, 0.04f), false).localScale = new Vector3(0.12f, 0.12f, 0.02f);
            pivots.Add(p); twitch.Add(t);
        }
        c.wobblers = pivots.ToArray();
        c.twitchers = twitch.ToArray();
        Personality(c, eyeOpen: 1.12f, browTilt: -6f, smile: 1f, mouthWidth: 0.32f, blink: new Vector2(1.8f, 4.2f), blinkSec: 0.1f,
                    slowBlink: 0.05f, yawn: 0f, breathe: 0.028f, squash: 0.22f, cheek: 0.95f, pupilOffset: 0.07f);
        Grow(rig, FriendScale);
        return Save(c, n, "soul_pomp", "Pomp", "Pom-pom power. Hugs at full speed.", SkinRarity.Common, 1600,
                    new Color(1f, 0.36f, 0.66f), new Color(1f, 0.9f, 0.5f), new Color(1f, 0.45f, 0.72f), body);
    }

    // ------------------------------------------------------------------ Zizi: the striped antenna monster
    static CubeSkin BuildZizi()
    {
        const string n = "Zizi";
        Color fur = new Color(0.55f, 0.9f, 0.18f), stripe = new Color(0.46f, 0.18f, 0.82f), glow = new Color(1f, 0.95f, 0.35f);
        ink = Ink(n, new Color(0.14f, 0.26f, 0.04f));
        var body = Flat(n, "Body", fur, 1f);
        var c = NewCharacter(n, body, out Transform rig, FuzzBox("FuzzBody_Zizi", 0.5f, 0.1f, 32, 0.07f, 57));
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.62f, iris = 0.4f, irisColor = new Color(0.95f, 0.25f, 0.65f), pupilColor = new Color(0.2f, 0.02f, 0.12f),
            browColor = stripe, brow = new Vector3(0.18f, 0.045f, 0.03f), browY = 0.41f, browX = 0.17f,
            mouthColor = new Color(0.3f, 0.06f, 0.3f), mouthY = -0.31f, cheekColor = new Color(1f, 0.55f, 0.75f), cheekX = 0.33f, cheekY = -0.13f,
        });
        // fangs
        Material tooth = Flat(n, "Fang", new Color(1f, 0.97f, 0.9f), 0.2f);
        for (int s = -1; s <= 1; s += 2)
            Part(c.faceRoot, "Fang", Prism("Prism_0.06x0.08", 0.06f, 0.08f, 0.02f), tooth, new Vector3(s * 0.11f, -0.275f, 0.516f), false).localRotation = Quaternion.Euler(0f, 0f, 180f);
        // tiger stripes on the sides and top
        Material stripeMat = Flat(n, "Stripe", stripe, 0.5f);
        Mesh stripeMesh = RBox("Box_Zizi_Stripe_0.09x0.34x0.02", new Vector3(0.09f, 0.34f, 0.02f), 0.01f);
        foreach (var f in new (string name, Vector3 euler)[] { ("Left", new Vector3(0f, -90f, 0f)), ("Right", new Vector3(0f, 90f, 0f)), ("Back", new Vector3(0f, 180f, 0f)) })
        {
            Transform fp = FacePivot(rig, "Stripes" + f.name, f.euler);
            for (int k = -1; k <= 1; k++)
                Part(fp, "Stripe", stripeMesh, stripeMat, new Vector3(k * 0.24f, 0.18f - 0.06f * Mathf.Abs(k), 0.505f), false).localRotation = Quaternion.Euler(0f, 0f, k * 12f);
        }
        Transform top = FacePivot(rig, "StripesTop", new Vector3(-90f, 0f, 0f));
        for (int k = -1; k <= 1; k += 2)
            Part(top, "Stripe", stripeMesh, stripeMat, new Vector3(k * 0.26f, 0.1f, 0.505f), false);
        // antennae with glowing bobbles (wobble + twitch)
        var pivots = new List<Transform>(); var twitch = new List<Transform>();
        Mesh stalk = Tuft("Tuft_Zizi_Antenna", 0.32f, 0.03f, 0.1f);
        Material stalkMat = Flat(n, "Antenna", stripe, 0.6f), bobMat = Flat(n, "Bobble", glow, 0f);
        for (int s = -1; s <= 1; s += 2)
        {
            Transform p = Pivot(rig, s < 0 ? "AntennaL" : "AntennaR", new Vector3(s * 0.22f, 0.48f, 0.04f), new Vector3(0f, 0f, -s * 16f));
            Transform t = Pivot(p, "Twitch", Vector3.zero, Vector3.zero);
            Part(t, "Stalk", stalk, stalkMat, Vector3.zero);
            Part(t, "Bobble", sphere, bobMat, new Vector3(0f, 0.34f, 0f)).localScale = Vector3.one * 0.13f;
            pivots.Add(p); twitch.Add(t);
        }
        c.wobblers = pivots.ToArray();
        c.twitchers = twitch.ToArray();
        Personality(c, eyeOpen: 1.08f, browTilt: 4f, smile: 0.9f, mouthWidth: 0.34f, blink: new Vector2(1.6f, 4f), blinkSec: 0.1f,
                    slowBlink: 0.05f, yawn: 0f, breathe: 0.026f, squash: 0.2f, cheek: 0.8f, pupilOffset: 0.075f);
        Grow(rig, FriendScale);
        return Save(c, n, "soul_zizi", "Zizi", "Antennae up. Good vibes only.", SkinRarity.Rare, 2900,
                    new Color(0.55f, 0.9f, 0.18f), new Color(1f, 0.97f, 0.6f), new Color(0.7f, 0.45f, 1f), body);
    }

    // ------------------------------------------------------------------ Frosty: the little yeti
    static CubeSkin BuildFrosty()
    {
        const string n = "Frosty";
        Color fur = new Color(0.93f, 0.97f, 1f), furDark = new Color(0.55f, 0.72f, 0.92f), horn = new Color(0.45f, 0.8f, 1f);
        ink = Ink(n, new Color(0.1f, 0.2f, 0.42f));
        var body = Flat(n, "Body", fur, 1f);
        var c = NewCharacter(n, body, out Transform rig, FuzzBox("FuzzBody_Frosty", 0.5f, 0.12f, 32, 0.12f, 67));
        Face(c, rig, n, new FaceSpec
        {
            eye = 0.62f, iris = 0.4f, irisColor = new Color(0.24f, 0.66f, 1f), pupilColor = new Color(0.04f, 0.1f, 0.26f),
            browColor = furDark, brow = new Vector3(0.18f, 0.055f, 0.03f), browY = 0.41f, browX = 0.17f,
            mouthColor = new Color(0.36f, 0.1f, 0.24f), mouthY = -0.31f, cheekColor = new Color(0.55f, 0.78f, 1f), cheekX = 0.33f, cheekY = -0.13f,
        });
        // a pale-blue face patch round the eye (the yeti's face), drawn first so the eye sits on it
        Disc(c.faceRoot, "FacePatch", Flat(n, "FacePatch", new Color(0.8f, 0.9f, 1f), 0.3f), new Vector3(0f, -0.04f, 0.5f), new Vector3(0.86f, 0.004f, 0.84f));
        var pivots = new List<Transform>();
        Mesh hornMesh = Tuft("Tuft_Frosty_Horn", 0.3f, 0.08f, 0.32f);
        Material hornMat = Flat(n, "Horn", horn, 0.6f);
        for (int s = -1; s <= 1; s += 2)
        {
            Transform p = Pivot(rig, s < 0 ? "HornL" : "HornR", new Vector3(s * 0.32f, 0.48f, 0.0f), new Vector3(0f, s < 0 ? 180f : 0f, -s * 32f));
            Part(p, "Horn", hornMesh, hornMat, Vector3.zero);
            pivots.Add(p);
        }
        Material furMat = Flat(n, "Tuft", fur, 1f);
        Transform crest = Pivot(rig, "Tuft", new Vector3(0f, 0.47f, 0.08f), Vector3.zero);
        Mesh tuft = Tuft("Tuft_Frosty_Crest", 0.24f, 0.075f, 0.18f);
        Part(crest, "Tuft", tuft, furMat, Vector3.zero).localRotation = Quaternion.Euler(-16f, 0f, 10f);
        Part(crest, "Tuft2", tuft, furMat, new Vector3(0.07f, -0.02f, -0.06f)).localRotation = Quaternion.Euler(-10f, 0f, -20f);
        pivots.Add(crest);
        // snowflake freckles
        Material flake = Flat(n, "Flake", Color.white, 0f);
        foreach (Vector2 p in new[] { new Vector2(-0.37f, 0.36f), new Vector2(0.38f, 0.33f), new Vector2(-0.4f, -0.36f), new Vector2(0.39f, -0.38f) })
            for (int k = 0; k < 3; k++)
                Part(c.faceRoot, "Flake", RBox("Box_Frosty_Flake_0.09x0.018x0.01", new Vector3(0.09f, 0.018f, 0.01f), 0.004f), flake,
                     new Vector3(p.x, p.y, 0.508f), false).localRotation = Quaternion.Euler(0f, 0f, k * 60f);
        c.wobblers = pivots.ToArray();
        Personality(c, eyeOpen: 1.1f, browTilt: -6f, smile: 0.85f, mouthWidth: 0.3f, blink: new Vector2(2.2f, 5f), blinkSec: 0.13f,
                    slowBlink: 0.2f, yawn: 0f, breathe: 0.024f, squash: 0.18f, cheek: 1f, pupilOffset: 0.065f);
        Grow(rig, FriendScale);
        return Save(c, n, "soul_frosty", "Frosty", "Cold paws. Warm heart.", SkinRarity.Rare, 3600,
                    new Color(0.55f, 0.82f, 1f), new Color(1f, 1f, 1f), new Color(0.6f, 0.85f, 1f), body);
    }
}
