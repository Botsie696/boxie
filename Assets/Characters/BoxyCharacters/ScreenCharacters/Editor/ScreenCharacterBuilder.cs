#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CubeChars.Build
{
    /// <summary>
    /// Tools > Characters > Screen Characters > Build All. The screen / lens face cube characters from boxy_kit/screen_char.py
    /// (ComputerGuy, GreenScreen, NeonByte = CRT monitor heads with cable hair; Toby, Nova = cyclops lens goggles) become shop
    /// heroes exactly like CubeCharacterBuilder's, with one difference: the face is a second material.
    ///   - import: Generic rig, bones kept (optimizeGameObjects off), clips RaceIdle / HairRace (loop) + Blink, no materials
    ///   - Materials/M_&lt;Name&gt;_Shiny.mat (Characters/CurlyShiny body) + M_&lt;Name&gt;_Screen.mat (Characters/ScreenGlow face atlas)
    ///   - Assets/Characters/Prefabs/&lt;Name&gt;.prefab: HeroCharacter + CubeHero + CubeCharacterControl (blink = Eye_Squash /
    ///     Shutter_* bone scale, gaze = Eye bone, procedural racing-wind hair, screen glow)
    ///   - Skins/Skin_&lt;id&gt;.asset, put in the shop by price among the heroes (Add To Shop redoes only that step).
    ///     Ids ship in player saves: never rename. Price ladder: Computer Guy 60k, Green Screen 70k (Epic) - Neon Byte 90k,
    ///     Toby 115k, Nova 135k (Legendary), between Moo Cow 100k and Curly 150k.
    /// The cube is exactly 1x1x1 and centred on the pivot (hair / cables / goggles stick out).
    /// </summary>
    public static class ScreenCharacterBuilder
    {
        public const string Dir = "Assets/Characters/BoxyCharacters/ScreenCharacters";
        public const float ScreenGlow = 1.5f;

        public static readonly CubeCharacterBuilder.Def[] All =
        {
            new CubeCharacterBuilder.Def { file = "computerguy", name = "ComputerGuy", id = "computerguy", display = "Computer Guy",
                tagline = "Eyes on the screen. Cables in the wind.", rarity = SkinRarity.Epic, price = 60000, ui = "4FC3FF",
                trailHead = "E6F8FF", trailMid = "4FC3FF", trailTail = new Color(0.1f, 0.3f, 0.6f, 0f), burst = "Burst_glass",
                brightness = 1.45f, saturation = 1.5f, glow = 0.18f, look = new Vector3(5f, 4f, 4f) },   // muted grey-green shell: lifted to read like the totem
            new CubeCharacterBuilder.Def { file = "greenscreen", name = "GreenScreen", id = "greenscreen", display = "Green Screen",
                tagline = "C:\\> RUN.EXE", rarity = SkinRarity.Epic, price = 70000, ui = "4CFF7A",
                trailHead = "E8FFE8", trailMid = "4CFF7A", trailTail = new Color(0.1f, 0.4f, 0.15f, 0f), burst = "Burst_glass",
                brightness = 1.25f, saturation = 1.35f, look = new Vector3(5f, 4f, 4f) },
            new CubeCharacterBuilder.Def { file = "neonbyte", name = "NeonByte", id = "neonbyte", display = "Neon Byte",
                tagline = "Synthwave at full speed.", rarity = SkinRarity.Legendary, price = 90000, ui = "FF4FD8",
                trailHead = "FFE6FA", trailMid = "FF4FD8", trailTail = new Color(0.3f, 0.9f, 1f, 0f), burst = "Burst_lava",
                brightness = 1.65f, saturation = 1.5f, glow = 0.24f, look = new Vector3(5f, 4f, 4f) },
            new CubeCharacterBuilder.Def { file = "toby", name = "Toby", id = "toby", display = "Toby",
                tagline = "One lens. Zero blind spots.", rarity = SkinRarity.Legendary, price = 115000, ui = "FF9A1F",
                trailHead = "FFF1DC", trailMid = "FF9A1F", trailTail = new Color(0.35f, 0.15f, 0.05f, 0f), burst = "Burst_lava",
                brightness = 1.6f, saturation = 1.45f, glow = 0.2f, look = new Vector3(5f, 4.5f, 4.5f) },   // dark grey hair: lifted
            new CubeCharacterBuilder.Def { file = "nova", name = "Nova", id = "nova", display = "Nova",
                tagline = "Target locked.", rarity = SkinRarity.Legendary, price = 135000, ui = "29E3FF",
                trailHead = "E6FCFF", trailMid = "29E3FF", trailTail = new Color(0.15f, 0.2f, 0.6f, 0f), burst = "Burst_glass",
                brightness = 1.6f, saturation = 1.4f, glow = 0.22f, look = new Vector3(5f, 4.5f, 4.5f) },
        };

        public static string PrefabPath(CubeCharacterBuilder.Def d) => "Assets/Characters/Prefabs/" + d.name + ".prefab";
        static string Fbx(CubeCharacterBuilder.Def d) => Dir + "/Models/" + d.file + ".fbx";
        static string Tex(CubeCharacterBuilder.Def d, string kind) => Dir + "/Textures/" + d.name + "_" + kind + ".png";
        static string MatPath(CubeCharacterBuilder.Def d, string kind) => Dir + "/Materials/M_" + d.name + "_" + kind + ".mat";
        static string SkinPath(CubeCharacterBuilder.Def d) => Dir + "/Skins/Skin_" + d.id + ".asset";

        [MenuItem("Tools/Characters/Screen Characters/Build All")]
        public static void BuildMenu() { Debug.Log(BuildAll()); }

        [MenuItem("Tools/Characters/Screen Characters/Add To Shop")]
        public static void ShopMenu() { Debug.Log(AddAllToShop()); }

        public static string BuildAll()
        {
            var log = new List<string>();
            foreach (var d in All) log.Add(Build(d));
            AssetDatabase.SaveAssets();
            foreach (var d in All) AssetDatabase.ImportAsset(PrefabPath(d), ImportAssetOptions.ForceUpdate);
            foreach (var d in All) log.Add(d.name + ": " + Check(d));
            log.Add(AddAllToShop());   // into the hero band by price, like CubeCharacterBuilder
            return "[ScreenChars] " + string.Join(" | ", log);
        }

        public static string AddAllToShop()
        {
            var log = new List<string>();
            foreach (var d in All) log.Add(AddToShop(d));
            return "[ScreenChars] " + string.Join(" | ", log);
        }

        static string Build(CubeCharacterBuilder.Def d)
        {
            ImportSettings(d);
            Material body = WriteBodyMaterial(d);
            Material screen = WriteScreenMaterial(d);
            GameObject prefab = WritePrefab(d, body, screen);
            WriteSkin(d, prefab, body);
            return d.name + " built";
        }

        // ------------------------------------------------------------------ import

        static void ImportSettings(CubeCharacterBuilder.Def d)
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
            imp.optimizeGameObjects = false;   // CubeCharacterControl finds Eye / Eye_Squash / Shutter_* / Hair_* by name
            imp.importAnimation = true;        // RaceIdle / HairRace / Blink for the Animator or previews; the game runs it procedurally
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                bool loop = c.name.EndsWith("RaceIdle") || c.name.EndsWith("HairRace");
                c.loopTime = loop; c.loopPose = false;
                c.name = c.name.Substring(c.name.LastIndexOf('|') + 1);          // "Toby|Toby|Toby_RaceIdle" -> "Toby_RaceIdle"
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
            Texture(Tex(d, "BaseColor"), TextureImporterType.Default, true, 2048);
            Texture(Tex(d, "Screen"), TextureImporterType.Default, true, 2048);
            Texture(Tex(d, "Normal"), TextureImporterType.NormalMap, false, 1024);
            Texture(Tex(d, "MetallicSmoothness"), TextureImporterType.Default, false, 1024);
        }

        static void Texture(string path, TextureImporterType type, bool srgb, int size)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return;
            ti.textureType = type;
            ti.sRGBTexture = srgb;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.maxTextureSize = size;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            foreach (string platform in new[] { "iPhone", "Android" })
            {
                var s = ti.GetPlatformTextureSettings(platform);
                s.overridden = true;
                s.maxTextureSize = size;
                s.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(s);
            }
            ti.SaveAndReimport();
        }

        // ------------------------------------------------------------------ assets

        static Material Mat(string path, string shader)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find(shader);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            return mat;
        }

        static Material WriteBodyMaterial(CubeCharacterBuilder.Def d)
        {
            var mat = Mat(MatPath(d, "Shiny"), "Characters/CurlyShiny");
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "BaseColor")));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "Normal")));
            mat.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "MetallicSmoothness")));
            mat.SetFloat("_Brightness", d.brightness);
            mat.SetFloat("_Saturation", d.saturation);
            mat.SetFloat("_Contrast", 1.1f);
            mat.SetFloat("_Glow", d.glow);
            mat.SetFloat("_Rim", 0.6f);
            mat.SetFloat("_RimPower", 2.0f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material WriteScreenMaterial(CubeCharacterBuilder.Def d)
        {
            var mat = Mat(MatPath(d, "Screen"), "Characters/ScreenGlow");   // name must contain "_Screen" (CubeCharacterControl)
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "Screen")));
            mat.SetColor("_EmissionColor", new Color(1.3f, 1.3f, 1.3f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject WritePrefab(CubeCharacterBuilder.Def d, Material body, Material screen)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx(d));
            var root = new GameObject(d.name);
            var rig = new GameObject("Rig").transform; rig.SetParent(root.transform, false);
            var turn = new GameObject("Turn").transform; turn.SetParent(rig, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            Transform m = inst.transform;
            m.SetParent(turn, false);
            m.localScale = Vector3.one * CubeCharacterBuilder.Scale;
            m.localPosition = Vector3.zero;
            foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            Transform eye = null;
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true)) if (t.name == "Eye") eye = t;
            float eyeY = eye != null ? turn.InverseTransformPoint(eye.position).y : 0f;   // Eye pivots behind the glass, at eye height
            var face = new GameObject("FaceRig").transform; face.SetParent(turn, false);
            face.localPosition = new Vector3(0f, eyeY, 0.5f * CubeCharacterBuilder.Scale);
            face.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var probe = new GameObject("EyeProbe").transform; probe.SetParent(turn, false);
            probe.localPosition = face.localPosition;

            foreach (SkinnedMeshRenderer r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.sharedMaterials = r.sharedMesh != null && r.sharedMesh.subMeshCount > 1
                    ? new[] { body, screen } : new[] { body };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.skinnedMotionVectors = false;
                r.quality = SkinQuality.Bone4;
                r.updateWhenOffscreen = true;
            }

            var ctl = inst.GetComponent<CubeCharacterControl>();
            if (ctl == null) ctl = inst.AddComponent<CubeCharacterControl>();
            ctl.driveEyes = true;
            ctl.autoBlink = false;          // HeroCharacter's blink timer drives it through CubeHero
            ctl.proceduralHair = true;
            ctl.autoLookLimits = true;
            ctl.maxLookSideways = d.look.x; ctl.maxLookUp = d.look.y; ctl.maxLookDown = d.look.z;
            ctl.driveScreen = true;
            ctl.screenGlow = ScreenGlow;   // the face is the character on a phone: a touch hotter than the exporter's 1.3

            var hero = root.AddComponent<HeroCharacter>();
            hero.rig = rig;
            hero.turret = turn;
            hero.faceRig = face;
            hero.eyeOpen = probe;
            hero.pupil = null;
            hero.body = null;
            hero.allowTopFace = false;
            hero.maxPupilOffset = 0.1f;
            hero.turretCamShare = 0.78f;
            hero.turretMaxYaw = 130f;
            hero.turretSmooth = 0.16f;
            hero.landingSquash = 0.1f;
            hero.hideRunnerRim = true;

            var cube = root.AddComponent<CubeHero>();
            cube.hero = hero;
            cube.control = ctl;
            cube.eyeProbe = probe;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(d));
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void WriteSkin(CubeCharacterBuilder.Def d, GameObject prefab, Material mat)
        {
            Directory.CreateDirectory(Dir + "/Skins");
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
            ColorUtility.TryParseHtmlString("#" + d.ui, out Color ui); skin.uiColor = ui;
            skin.characterPrefab = prefab;
            skin.sceneCharacter = false;
            skin.overrideTrail = true;
            ColorUtility.TryParseHtmlString("#" + d.trailHead, out Color th); skin.trailHead = th;
            ColorUtility.TryParseHtmlString("#" + d.trailMid, out Color tm); skin.trailMid = tm;
            skin.trailTail = d.trailTail;
            skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(skin.id);   // its aura (Tools > Characters > Auras), if built
            skin.deathBurstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Checkpoints/Shop/Particles/" + d.burst + ".prefab");
            skin.landingSquash = 0f;
            EditorUtility.SetDirty(skin);
        }

        static string AddToShop(CubeCharacterBuilder.Def d)
        {
            // same rules as CubeCharacterBuilder.AddToShop (by price inside the hero band), on this folder's skin
            const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath(d));
            if (catalog == null || skin == null) return d.name + ": no catalog / skin";
            catalog.skins.RemoveAll(s => s == null || s == skin);
            int at = 1;
            for (int i = 1; i < catalog.skins.Count; i++)
            {
                CubeSkin s = catalog.skins[i];
                bool heroBand = s.characterPrefab != null && s.characterPrefab.GetComponent<HeroCharacter>() != null;
                if (!heroBand) break;
                if (s.price > skin.price) break;
                at = i + 1;
            }
            catalog.skins.Insert(at, skin);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return d.display + " at #" + at;
        }

        public static string Check(CubeCharacterBuilder.Def d)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(d));
            if (p == null) return "NO PREFAB";
            var smr = p.GetComponentInChildren<SkinnedMeshRenderer>();
            var ctl = p.GetComponentInChildren<CubeCharacterControl>();
            bool ok = smr != null && smr.sharedMesh != null && smr.sharedMaterials.Length == 2 && smr.sharedMaterials[0] != null
                      && smr.sharedMaterials[1] != null && smr.sharedMaterials[0].GetTexture("_BaseMap") != null
                      && smr.sharedMaterials[1].GetTexture("_MainTex") != null
                      && ctl != null && p.GetComponent<CubeHero>() != null && p.GetComponent<HeroCharacter>() != null;
            long idx = 0; if (ok) for (int s = 0; s < smr.sharedMesh.subMeshCount; s++) idx += smr.sharedMesh.GetIndexCount(s);
            return ok ? "prefab intact (" + idx / 3 + " tris, " + smr.bones.Length + " bones)" : "BROKEN REFERENCES";
        }

        // ------------------------------------------------------------------ preview

        /// <summary>Edit mode, no scene touched: front, 3/4, game view, on its side, upside down (cables hang), next to the
        /// totem at the same scale - CubeCharacterBuilder's sheet on this roster.</summary>
        public static string Sheet(string file, int cell = 280) => CubeCharacterBuilder.Sheet(file, All, cell);
    }
}
#endif
