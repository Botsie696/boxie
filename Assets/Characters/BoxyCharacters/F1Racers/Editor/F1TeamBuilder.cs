#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace F1Racers.Build
{
    /// <summary>
    /// Tools > Characters > F1 Racers > Build Team Cars (2026-12-04): the two original Tripo F1 cubes kept as they are, with the
    /// real sponsor logos painted out, the triangles optimised (60k / 45k -> 14k + eye) and our eyeball + lids, made by
    /// .claude/skills/blender-character-tuner/scripts/f1_teams.py (work file F1TeamCars.blend in the project root):
    ///   Midnight - the navy / red / yellow car (own lines on the sidepods where the logos were)
    ///   Rosso    - the red car with the white / yellow stripes
    /// Same prefab recipe as the four F1 racers (HeroCharacter + CubeCharacterControl + CubeHero + rain light), but each car
    /// has its own mesh and maps (Teams/f1&lt;name&gt;.fbx, Teams/Textures/F1&lt;Name&gt;_*). Skin ids ship in saves: never rename.
    /// </summary>
    public static class F1TeamBuilder
    {
        const string Dir = F1RacerBuilder.Dir + "/Teams";

        public class Def
        {
            public string name, id, display, tagline, ui, trailHead, trailMid, burst;
            public Color trailTail;
            public int price;
        }

        public static readonly Def[] All =
        {
            new Def { name = "Midnight", id = "f1_midnight", display = "Midnight", tagline = "Navy, red, yellow - and already gone.", price = 120000,
                      ui = "1E2650", trailHead = "FFF3C4", trailMid = "FFC21A", trailTail = new Color(0.89f, 0.07f, 0.17f, 0f), burst = "Burst_lava" },
            new Def { name = "Rosso", id = "f1_rosso", display = "Rosso", tagline = "Born red. Built to win.", price = 120000,
                      ui = "D7141A", trailHead = "FFFFFF", trailMid = "FF2A2A", trailTail = new Color(1f, 0.82f, 0.12f, 0f), burst = "Burst_lava" },
        };

        static string Fbx(Def d) => Dir + "/f1" + d.name.ToLowerInvariant() + ".fbx";
        static string Tex(Def d, string kind) => Dir + "/Textures/F1" + d.name + "_" + kind + ".png";
        public static string PrefabPath(Def d) => "Assets/Characters/Prefabs/F1" + d.name + ".prefab";
        static string MatPath(Def d) => Dir + "/Materials/M_F1" + d.name + ".mat";
        static string SkinPath(Def d) => Dir + "/Skins/Skin_" + d.id + ".asset";

        [MenuItem("Tools/Characters/F1 Racers/Build Team Cars (Midnight, Rosso)")]
        public static void BuildMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            var log = new System.Collections.Generic.List<string>();
            AssetDatabase.Refresh();
            Material lamp = AssetDatabase.LoadAssetAtPath<Material>(F1RacerBuilder.Dir + "/Materials/M_F1RainLight.mat");
            foreach (Def d in All)
            {
                if (AssetImporter.GetAtPath(Fbx(d)) == null) { log.Add(d.display + ": no " + Fbx(d) + " (run f1_teams.py)"); continue; }
                Import(d);
                Material mat = WriteMaterial(d);
                GameObject prefab = WritePrefab(d, mat, lamp);
                WriteSkin(d, prefab, mat);
                log.Add(d.display + ": built");
            }
            AssetDatabase.SaveAssets();
            foreach (Def d in All) AssetDatabase.ImportAsset(PrefabPath(d), ImportAssetOptions.ForceUpdate);
            return "[F1Teams] " + string.Join(" | ", log);
        }

        static void Import(Def d)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx(d));
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Low;
            imp.optimizeMeshPolygons = true;
            imp.optimizeMeshVertices = true;
            imp.importBlendShapes = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.optimizeGameObjects = false;
            imp.importAnimation = false;
            imp.SaveAndReimport();
            Texture(Tex(d, "BaseColor"), TextureImporterType.Default, true, 1024);
            Texture(Tex(d, "Normal"), TextureImporterType.NormalMap, false, 512);
            Texture(Tex(d, "MetallicSmoothness"), TextureImporterType.Default, false, 512);
        }

        static void Texture(string path, TextureImporterType type, bool srgb, int max)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return;
            ti.textureType = type;
            ti.sRGBTexture = srgb;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 2;
            ti.maxTextureSize = max;
            ti.alphaSource = type == TextureImporterType.Default && !srgb ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            foreach (string platform in new[] { "iPhone", "Android" })
            {
                var s = ti.GetPlatformTextureSettings(platform);
                s.overridden = true;
                s.maxTextureSize = max;
                s.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(s);
            }
            ti.SaveAndReimport();
        }

        static Material WriteMaterial(Def d)
        {
            Directory.CreateDirectory(Dir + "/Materials");
            string path = MatPath(d);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Characters/CurlyShiny");
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "BaseColor")));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "Normal")));
            mat.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "MetallicSmoothness")));
            mat.SetFloat("_Brightness", d.name == "Midnight" ? 1.4f : 1.25f);   // the navy car needs a lift to read
            mat.SetFloat("_Saturation", 1.3f);
            mat.SetFloat("_Contrast", 1.1f);
            mat.SetFloat("_Glow", 0.16f);
            mat.SetFloat("_Rim", 0.55f);
            mat.SetFloat("_RimPower", 2.2f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject WritePrefab(Def d, Material mat, Material lampMat)
        {
            const float Scale = F1RacerBuilder.Scale;
            float lift = -0.5f * (1f - Scale);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx(d));
            var root = new GameObject("F1" + d.name);
            var rig = new GameObject("Rig").transform; rig.SetParent(root.transform, false);
            var turn = new GameObject("Turn").transform; turn.SetParent(rig, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            Transform m = inst.transform;
            m.SetParent(turn, false);
            m.localScale = Vector3.one * Scale;
            m.localPosition = new Vector3(0f, lift, 0f);
            foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            Transform eye = null;
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true)) if (t.name == "Eye") eye = t;
            Vector3 eyeLocal = eye != null ? turn.InverseTransformPoint(eye.position) : Vector3.zero;
            var face = new GameObject("FaceRig").transform; face.SetParent(turn, false);
            face.localPosition = new Vector3(0f, eyeLocal.y, 0.66f * Scale);
            face.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var probe = new GameObject("EyeProbe").transform; probe.SetParent(turn, false);
            probe.localPosition = face.localPosition;

            foreach (SkinnedMeshRenderer r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.skinnedMotionVectors = false;
                r.quality = SkinQuality.Bone1;
                r.updateWhenOffscreen = false;
            }

            if (lampMat != null)
            {
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.name = "RainLight";
                lamp.transform.SetParent(turn, false);
                lamp.transform.localPosition = new Vector3(0f, (-0.14f * Scale) + lift, -0.62f * Scale);
                lamp.transform.localScale = new Vector3(0.12f, 0.06f, 0.03f) * Scale;
                var lr = lamp.GetComponent<MeshRenderer>();
                lr.sharedMaterial = lampMat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lamp.AddComponent<F1RainLight>().lamp = lr;
            }

            var ctl = inst.GetComponent<CubeCharacterControl>();
            if (ctl == null) ctl = inst.AddComponent<CubeCharacterControl>();
            ctl.driveEyes = true;
            ctl.autoBlink = false;
            ctl.blinkDuration = 0.2f;
            ctl.proceduralHair = false;
            ctl.maxLookSideways = 15f;
            ctl.maxLookUp = 12f;
            ctl.maxLookDown = 14f;

            var hero = root.AddComponent<HeroCharacter>();
            hero.rig = rig;
            hero.turret = turn;
            hero.faceRig = face;
            hero.eyeOpen = probe;
            hero.pupil = null;
            hero.body = null;
            hero.allowTopFace = false;
            hero.maxPupilOffset = 0.1f;
            hero.turretCamShare = 0.35f;
            hero.turretMaxYaw = 30f;
            hero.turretSmooth = 0.18f;
            hero.landingSquash = 0.08f;
            hero.hideRunnerRim = true;

            var cube = root.AddComponent<CubeHero>();
            cube.hero = hero;
            cube.control = ctl;
            cube.eyeProbe = probe;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(d));
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void WriteSkin(Def d, GameObject prefab, Material mat)
        {
            Directory.CreateDirectory(Dir + "/Skins");
            string path = SkinPath(d);
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(path);
            if (skin == null) { skin = ScriptableObject.CreateInstance<CubeSkin>(); AssetDatabase.CreateAsset(skin, path); }
            skin.id = d.id;
            skin.displayName = d.display;
            skin.tagline = d.tagline;
            skin.rarity = SkinRarity.Legendary;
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
            skin.deathBurstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Checkpoints/Shop/Particles/" + d.burst + ".prefab");
            skin.landingSquash = 0f;
            EditorUtility.SetDirty(skin);
            ShopLineup.Place(skin);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        public static string Ids() => "f1_midnight,f1_rosso";
    }
}
#endif
