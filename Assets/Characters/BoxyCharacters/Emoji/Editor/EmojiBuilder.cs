#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Emoji.Build
{
    /// <summary>
    /// Tools > Characters > Emoji > Build All. The curve RESCUE finds: 11 one-eyed emoji cubes (Volt = SUPER RARE) + 3 Gadget Crew,
    /// modelled / rigged / animated in BlenderFileCharacterTuner.blend by .claude/skills/blender-character-tuner/scripts/emoji_chars.py.
    /// The whole body rides EyeSwivel (LivelyEye fullTurn turns the face to the player); EmojiFace keeps the mouth, brow, tears,
    /// steam, sparks, hands and hat moving all the time. Material = Characters/CurlyShiny at the Lively values (the totem's
    /// brightness). Skins Skin_emo_&lt;id&gt; (ship in saves: never rename) go into the catalog but never on sale: the shop shows
    /// them in its RESCUE tab (CurveRescueSkins), and they only come from the rescue quest ladder (CurveQuest).
    /// </summary>
    public static class EmojiBuilder
    {
        public const string Dir = "Assets/Characters/BoxyCharacters/Emoji";

        public class Def
        {
            public string name, id, display, tagline, ui, trailHead, trailMid, burst, spin;
            public Color trailTail;
            public SkinRarity rarity;
            public int price;          // never sold: orders the catalog / RESCUE tab, and is what a duplicate is worth
            public EmojiFace.Mood mood;
            public float scale = 1f;
            public float brightness = 1.18f, saturation = 1.18f, glow = 0.16f;
        }

        static Color A(string h, float a) { ColorUtility.TryParseHtmlString("#" + h, out Color c); c.a = a; return c; }

        public static readonly Def[] All =
        {
            new Def { name = "Grinny", id = "emo_grinny", display = "Grinny", tagline = "All teeth. All joy.", rarity = SkinRarity.Rare, price = 60000,
                      mood = EmojiFace.Mood.Grin, ui = "FFCC33", trailHead = "FFF6C8", trailMid = "FFD23F", trailTail = A("FFB800", 0f), burst = "Burst_gold" },
            new Def { name = "Giggles", id = "emo_giggles", display = "Giggles", tagline = "Laughing so hard it's crying.", rarity = SkinRarity.Rare, price = 62000,
                      mood = EmojiFace.Mood.Laugh, ui = "FFD447", trailHead = "BFEFFF", trailMid = "FFD447", trailTail = A("7FD4FF", 0f), burst = "Burst_gold" },
            new Def { name = "Sobby", id = "emo_sobby", display = "Sobby", tagline = "Big feelings. Bigger tears.", rarity = SkinRarity.Rare, price = 64000,
                      mood = EmojiFace.Mood.Cry, ui = "62C6FF", trailHead = "E6F6FF", trailMid = "62C6FF", trailTail = A("2E8BFF", 0f), burst = "Burst_ice" },
            new Def { name = "Fury", id = "emo_fury", display = "Fury", tagline = "Hot-headed. Gloves up.", rarity = SkinRarity.Epic, price = 70000,
                      mood = EmojiFace.Mood.Rage, ui = "F0493A", trailHead = "FFD0A0", trailMid = "FF5A2B", trailTail = A("C81E1E", 0f), burst = "Burst_lava", brightness = 1.12f },
            new Def { name = "Zany", id = "emo_zany", display = "Zany", tagline = "Propeller on. Brain off.", rarity = SkinRarity.Epic, price = 72000, spin = "Prop",
                      mood = EmojiFace.Mood.Zany, ui = "FFB627", trailHead = "FFE3B8", trailMid = "FF9F1C", trailTail = A("FF5D7A", 0f), burst = "Burst_neon" },
            new Def { name = "Partyo", id = "emo_partyo", display = "Partyo", tagline = "Every run is a party.", rarity = SkinRarity.Epic, price = 74000,
                      mood = EmojiFace.Mood.Party, ui = "B57BFF", trailHead = "FFE14D", trailMid = "8B5CF6", trailTail = A("FF4FA3", 0f), burst = "Burst_neon" },
            new Def { name = "Howdy", id = "emo_howdy", display = "Howdy", tagline = "Yeehaw at top speed.", rarity = SkinRarity.Epic, price = 76000,
                      mood = EmojiFace.Mood.Grin, ui = "C9792F", trailHead = "F2D3A0", trailMid = "C9792F", trailTail = A("8A4A18", 0f), burst = "Burst_gold" },
            new Def { name = "Pip", id = "emo_pip", display = "Pip", tagline = "Specs on. Sprouts up.", rarity = SkinRarity.Epic, price = 78000,
                      mood = EmojiFace.Mood.Grin, ui = "6EE7B7", trailHead = "C8F7DD", trailMid = "34D399", trailTail = A("1F9D55", 0f), burst = "Burst_glass" },
            new Def { name = "Nib", id = "emo_nib", display = "Nib", tagline = "Fixes anything. Breaks everything.", rarity = SkinRarity.Epic, price = 80000,
                      mood = EmojiFace.Mood.Laugh, ui = "B9A5FF", trailHead = "FFD166", trailMid = "A78BFA", trailTail = A("6B5BB0", 0f), burst = "Burst_glass" },
            new Def { name = "Tock", id = "emo_tock", display = "Tock", tagline = "Goggles up. Here we go!", rarity = SkinRarity.Epic, price = 82000,
                      mood = EmojiFace.Mood.Star, ui = "FF9F80", trailHead = "7DD3FC", trailMid = "FF8A65", trailTail = A("2EC4B6", 0f), burst = "Burst_glass" },
            new Def { name = "Imp", id = "emo_imp", display = "Imp", tagline = "A little bit of trouble.", rarity = SkinRarity.Legendary, price = 90000,
                      mood = EmojiFace.Mood.Smirk, ui = "E5334B", trailHead = "FFC0D8", trailMid = "C81E4A", trailTail = A("3D0A4A", 0f), burst = "Burst_lava", brightness = 1.12f },
            new Def { name = "Starry", id = "emo_starry", display = "Starry", tagline = "Star-struck. Star-quick.", rarity = SkinRarity.Legendary, price = 95000,
                      mood = EmojiFace.Mood.Star, ui = "FFD43B", trailHead = "FFFFFF", trailMid = "FFB703", trailTail = A("FFE066", 0f), burst = "Burst_galaxy" },
            new Def { name = "Bling", id = "emo_bling", display = "Bling", tagline = "Old money. New speed.", rarity = SkinRarity.Legendary, price = 100000,
                      mood = EmojiFace.Mood.Grin, ui = "34D17A", trailHead = "FFE14D", trailMid = "1F9D55", trailTail = A("FFC94A", 0f), burst = "Burst_gold" },
            new Def { name = "Volt", id = "emo_volt", display = "Volt", tagline = "SUPER RARE. The storm in a cube.", rarity = SkinRarity.Legendary, price = 150000,
                      mood = EmojiFace.Mood.Volt, ui = "7DF9FF", trailHead = "FFFFFF", trailMid = "7DF9FF", trailTail = A("FFCF2E", 0f), burst = "Burst_galaxy", glow = 0.24f },
        };

        public static string PrefabPath(Def d) => "Assets/Characters/Prefabs/Emoji_" + d.name + ".prefab";
        static string Fbx(Def d) => Dir + "/" + d.name.ToLowerInvariant() + ".fbx";
        static string Tex(Def d, string kind) => Dir + "/Textures/" + d.name + "_" + kind + ".png";
        static string MatPath(Def d) => Dir + "/Materials/M_Emoji_" + d.name + ".mat";
        static string SkinPath(Def d) => Dir + "/Skins/Skin_" + d.id + ".asset";

        [MenuItem("Tools/Characters/Emoji/Build All")]
        public static void BuildMenu() { Debug.Log(BuildAll()); }

        public static string BuildAll(string only = null)
        {
            var want = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            Directory.CreateDirectory(Dir + "/Materials"); Directory.CreateDirectory(Dir + "/Skins");
            AssetDatabase.Refresh();
            var log = new List<string>();
            var done = new List<Def>();
            foreach (Def d in All)
            {
                if (want != null && !want.Contains(d.name)) continue;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(Fbx(d)) == null) { log.Add(d.name + ": NO FBX"); continue; }
                ImportSettings(d);
                Material mat = WriteMaterial(d);
                GameObject prefab = WritePrefab(d, mat);
                WriteSkin(d, prefab, mat);
                done.Add(d);
            }
            AssetDatabase.SaveAssets();
            foreach (Def d in done)
            {
                ShopLineup.Place(AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath(d)));
                AssetDatabase.ImportAsset(PrefabPath(d), ImportAssetOptions.ForceUpdate);
                log.Add(d.display + ": " + Check(d));
            }
            AssetDatabase.SaveAssets();
            return "[Emoji] " + string.Join(" | ", log);
        }

        static void ImportSettings(Def d)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx(d));
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.optimizeMeshPolygons = true;
            imp.optimizeMeshVertices = true;
            imp.importBlendShapes = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.optimizeGameObjects = false;   // face bones found by name
            imp.importAnimation = false;       // EmojiFace + LivelyEye drive everything at runtime
            imp.SaveAndReimport();
            Texture(Tex(d, "BaseColor"), true, 512);
            Texture(Tex(d, "Mask"), false, 128);
        }

        static void Texture(string path, bool srgb, int max)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 1;
            ti.maxTextureSize = max;
            ti.alphaSource = srgb ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            foreach (string platform in new[] { "iPhone", "Android" })
            {
                var s = ti.GetPlatformTextureSettings(platform);
                s.overridden = true; s.maxTextureSize = max; s.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(s);
            }
            ti.SaveAndReimport();
        }

        static Material WriteMaterial(Def d)
        {
            string path = MatPath(d);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Characters/CurlyShiny");
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "BaseColor")));
            mat.SetTexture("_BumpMap", null);
            mat.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "Mask")));
            mat.SetFloat("_Brightness", d.brightness);
            mat.SetFloat("_Saturation", d.saturation);
            mat.SetFloat("_Contrast", 1.08f);
            mat.SetFloat("_Glow", d.glow);
            mat.SetFloat("_Rim", 0.5f);
            mat.SetFloat("_RimPower", 2.4f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static GameObject WritePrefab(Def d, Material mat)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx(d));
            var root = new GameObject("Emoji_" + d.name);
            var rig = new GameObject("Rig").transform; rig.SetParent(root.transform, false);
            var turn = new GameObject("Turn").transform; turn.SetParent(rig, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            inst.transform.SetParent(turn, false);
            inst.transform.localScale = Vector3.one * d.scale;
            inst.transform.localPosition = Vector3.zero;
            foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            Transform swivel = Find(inst.transform, "EyeSwivel");
            Transform eye = Find(inst.transform, "Eye");
            var face = new GameObject("FaceRig").transform; face.SetParent(swivel != null ? swivel : turn, false);
            face.position = eye != null ? eye.position : turn.position;
            face.rotation = root.transform.rotation * Quaternion.Euler(0f, 180f, 0f);
            var probe = new GameObject("EyeProbe").transform; probe.SetParent(turn, false);
            probe.position = face.position;

            foreach (SkinnedMeshRenderer r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.skinnedMotionVectors = false;
                r.quality = SkinQuality.Bone2;
                r.updateWhenOffscreen = true;   // tears / steam / hands / the turning body swing past the rest bounds
            }

            var ctl = inst.GetComponent<CubeCharacterControl>() ?? inst.AddComponent<CubeCharacterControl>();
            ctl.driveEyes = true;
            ctl.autoBlink = false;
            ctl.proceduralHair = true;
            ctl.autoLookLimits = false;
            ctl.maxLookSideways = 10f; ctl.maxLookUp = 7f; ctl.maxLookDown = 8f;

            var hero = root.AddComponent<HeroCharacter>();
            hero.rig = rig;
            hero.turret = turn;
            hero.turretLockedInRun = true;
            hero.turretCamShare = 0f;
            hero.turretMaxYaw = 0f;
            hero.faceRig = face;
            hero.eyeOpen = probe;
            hero.pupil = null;
            hero.body = null;
            hero.allowTopFace = false;
            hero.maxPupilOffset = 0.1f;
            hero.landingSquash = 0.08f;
            hero.hideRunnerRim = true;

            var cube = root.AddComponent<CubeHero>();
            cube.hero = hero; cube.control = ctl; cube.eyeProbe = probe;

            var le = root.AddComponent<LivelyEye>();
            le.swivel = swivel; le.hero = hero; le.control = ctl;
            le.maxYaw = 180f; le.fullTurn = true; le.maxUp = 0f; le.maxDown = 0f;
            le.wander = 6f;

            var ef = root.AddComponent<EmojiFace>();
            ef.model = inst.transform;
            ef.mood = d.mood;

            if (!string.IsNullOrEmpty(d.spin))
            {
                var sp = root.AddComponent<LivelySpin>();
                sp.target = Find(inst.transform, d.spin);
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(d));
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void WriteSkin(Def d, GameObject prefab, Material mat)
        {
            string path = SkinPath(d);
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(path);
            if (skin == null) { skin = ScriptableObject.CreateInstance<CubeSkin>(); AssetDatabase.CreateAsset(skin, path); }
            skin.id = d.id;
            skin.displayName = d.display;
            skin.tagline = d.tagline;
            skin.rarity = d.rarity;
            skin.price = d.price;
            skin.mesh = null;
            skin.material = mat;
            skin.keepSceneLook = false;
            skin.uiColor = Hex(d.ui);
            skin.characterPrefab = prefab;
            skin.sceneCharacter = false;
            skin.overrideTrail = true;
            skin.trailHead = Hex(d.trailHead);
            skin.trailMid = Hex(d.trailMid);
            skin.trailTail = d.trailTail;
            skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(skin.id);
            var burst = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Checkpoints/Shop/Particles/" + d.burst + ".prefab");
            if (burst != null) skin.deathBurstPrefab = burst;
            skin.landingSquash = 0f;
            EditorUtility.SetDirty(skin);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        public static string Check(Def d)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(d));
            if (p == null) return "NO PREFAB";
            var smr = p.GetComponentInChildren<SkinnedMeshRenderer>();
            var le = p.GetComponent<LivelyEye>();
            var ef = p.GetComponent<EmojiFace>();
            bool ok = smr != null && smr.sharedMesh != null && smr.sharedMaterial != null && smr.sharedMaterial.GetTexture("_BaseMap") != null
                      && p.GetComponent<HeroCharacter>() != null && le != null && le.swivel != null && ef != null && ef.model != null;
            return ok ? "ok" : "BROKEN REFERENCES";
        }
    }
}
#endif
