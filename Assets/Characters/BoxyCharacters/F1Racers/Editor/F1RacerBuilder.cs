#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace F1Racers.Build
{
    /// <summary>
    /// Tools > Characters > F1 Racers > Build All. The four F1 racer liveries (Blaze, Nitro, Viper, Sunset) made in
    /// BlenderFileCharacterTuner.blend (project root, never in Assets) by .claude/skills/blender-character-tuner/scripts/f1_racers.py:
    ///   - ONE mesh f1racer.fbx (12.8k tris, Root / Head / Eye / Lid_Upper / Lid_Lower bones, boxy_kit contract) for every livery
    ///   - Textures/F1&lt;Name&gt;_BaseColor.png (1024, ASTC 6x6) per livery + shared F1Racer_Normal / F1Racer_MetallicSmoothness (512)
    /// Output per livery: Materials/M_F1&lt;Name&gt;.mat (Characters/CurlyShiny, bright like the totem), Assets/Characters/Prefabs/F1&lt;Name&gt;.prefab
    /// (HeroCharacter blink / gaze / turn brain + CubeCharacterControl eye + CubeHero feed + F1RainLight), Skins/Skin_f1_&lt;id&gt;.asset in the
    /// shop among the heroes by price, its aura (Auras table ids f1_*) if built. Re-runnable, assets overwritten in place.
    /// Skin ids ship in saves: never rename.
    /// </summary>
    public static class F1RacerBuilder
    {
        public const string Dir = "Assets/Characters/BoxyCharacters/F1Racers";
        const string Fbx = Dir + "/f1racer.fbx";
        const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";
        public const int Price = 85000;

        public class Def
        {
            public string name, id, display, tagline, ui, trailHead, trailMid, burst;
            public Color trailTail;
            public float brightness = 1.25f, saturation = 1.35f, glow = 0.16f;
        }

        public static readonly Def[] All =
        {
            new Def { name = "F1Blaze", id = "f1_blaze", display = "Blaze", tagline = "Red mist. Green light. Gone.",
                      ui = "E3122C", trailHead = "FFF3C4", trailMid = "FF4A1A", trailTail = new Color(0.9f, 0.1f, 0.05f, 0f), burst = "Burst_lava" },
            new Def { name = "F1Nitro", id = "f1_nitro", display = "Nitro", tagline = "Push to pass. Then keep pushing.",
                      ui = "1458FF", trailHead = "E6FCFF", trailMid = "2CE6FF", trailTail = new Color(0.08f, 0.35f, 1f, 0f), burst = "Burst_ice" },
            new Def { name = "F1Viper", id = "f1_viper", display = "Viper", tagline = "Low, loud and venomously quick.",
                      ui = "6FE01E", trailHead = "F2FFD6", trailMid = "6FE01E", trailTail = new Color(1f, 0.17f, 0.84f, 0f), burst = "Burst_neon" },
            new Def { name = "F1Sunset", id = "f1_sunset", display = "Sunset", tagline = "Last lap, golden hour, flat out.",
                      ui = "FF7A1A", trailHead = "FFF0D6", trailMid = "FF7A1A", trailTail = new Color(0.55f, 0.17f, 1f, 0f), burst = "Burst_galaxy" },
        };

        /// <summary>Model scale. The car is longer than the runner's block (wings, halo): sized by rendered on-screen AREA from the
        /// game camera against the totem (Measure), like Curly / Lovely - not by bounding box.</summary>
        public const float Scale = 1.0f;   // box body = the runner block's width; area ~21k vs totem 21.8k (Measure)
        /// <summary>Lift so the car's floor sits on the runner block's floor (the model's floor is at -0.5 at x1).</summary>
        static float Lift => -0.5f * (1f - Scale);

        public static string PrefabPath(Def d) => "Assets/Characters/Prefabs/" + d.name + ".prefab";
        static string Tex(string file) => Dir + "/Textures/" + file + ".png";
        static string MatPath(Def d) => Dir + "/Materials/M_" + d.name + ".mat";
        static string SkinPath(Def d) => Dir + "/Skins/Skin_" + d.id + ".asset";

        [MenuItem("Tools/Characters/F1 Racers/Build All")]
        public static void BuildMenu() { Debug.Log(BuildAll()); }

        public static string BuildAll()
        {
            var log = new List<string>();
            ImportSettings();
            Material lamp = LampMaterial();
            foreach (Def d in All)
            {
                Material mat = WriteMaterial(d);
                GameObject prefab = WritePrefab(d, mat, lamp);
                WriteSkin(d, prefab, mat);
                log.Add(AddToShop(d));
            }
            AssetDatabase.SaveAssets();
            foreach (Def d in All) AssetDatabase.ImportAsset(PrefabPath(d), ImportAssetOptions.ForceUpdate);   // Heroes empty-links gotcha
            foreach (Def d in All) log.Add(d.display + ": " + Check(d));
            return "[F1Racers] " + string.Join(" | ", log);
        }

        // ------------------------------------------------------------------ import

        static void ImportSettings()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Low;
            imp.optimizeMeshPolygons = true;
            imp.optimizeMeshVertices = true;
            imp.importBlendShapes = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.optimizeGameObjects = false;   // CubeCharacterControl finds Eye / Lid bones by name
            imp.importAnimation = false;       // eye is procedural at runtime (the Blender clips are previews)
            imp.SaveAndReimport();
            foreach (Def d in All) Texture(Tex(d.name + "_BaseColor"), TextureImporterType.Default, true, 1024);
            Texture(Tex("F1Racer_Normal"), TextureImporterType.NormalMap, false, 512);
            Texture(Tex("F1Racer_MetallicSmoothness"), TextureImporterType.Default, false, 512);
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

        // ------------------------------------------------------------------ assets

        static Material WriteMaterial(Def d)
        {
            Directory.CreateDirectory(Dir + "/Materials");
            string path = MatPath(d);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Characters/CurlyShiny");
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d.name + "_BaseColor")));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex("F1Racer_Normal")));
            mat.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex("F1Racer_MetallicSmoothness")));
            mat.SetFloat("_Brightness", d.brightness);   // bright like the totem
            mat.SetFloat("_Saturation", d.saturation);
            mat.SetFloat("_Contrast", 1.1f);
            mat.SetFloat("_Glow", d.glow);
            mat.SetFloat("_Rim", 0.55f);                  // stands in for the hidden white RunnerRim
            mat.SetFloat("_RimPower", 2.2f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material LampMaterial()
        {
            Directory.CreateDirectory(Dir + "/Materials");
            AssetDatabase.Refresh();
            string path = Dir + "/Materials/M_F1RainLight.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            mat.SetColor("_BaseColor", new Color(4f, 0.25f, 0.2f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject WritePrefab(Def d, Material mat, Material lampMat)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var root = new GameObject(d.name);
            var rig = new GameObject("Rig").transform; rig.SetParent(root.transform, false);
            var turn = new GameObject("Turn").transform; turn.SetParent(rig, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            Transform m = inst.transform;
            m.SetParent(turn, false);
            m.localScale = Vector3.one * Scale;
            m.localPosition = new Vector3(0f, Lift, 0f);
            foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            Transform eye = null;
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true)) if (t.name == "Eye") eye = t;
            Vector3 eyeLocal = eye != null ? turn.InverseTransformPoint(eye.position) : Vector3.zero;
            var face = new GameObject("FaceRig").transform; face.SetParent(turn, false);
            face.localPosition = new Vector3(0f, eyeLocal.y, 0.66f * Scale);   // tip of the eyeball dome
            face.localRotation = Quaternion.Euler(0f, 180f, 0f);               // HeroCharacter's face frame: -Z out of the face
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
                r.quality = SkinQuality.Bone1;   // every vertex follows exactly one bone
                r.updateWhenOffscreen = false;
            }

            // rear rain light, under the rear wing (model space: -Z is the back)
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.name = "RainLight";
            lamp.transform.SetParent(turn, false);
            lamp.transform.localPosition = new Vector3(0f, (-0.14f * Scale) + Lift, -0.62f * Scale);
            lamp.transform.localScale = new Vector3(0.12f, 0.06f, 0.03f) * Scale;
            var lr = lamp.GetComponent<MeshRenderer>();
            lr.sharedMaterial = lampMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lamp.AddComponent<F1RainLight>().lamp = lr;

            var ctl = inst.GetComponent<CubeCharacterControl>();
            if (ctl == null) ctl = inst.AddComponent<CubeCharacterControl>();
            ctl.driveEyes = true;
            ctl.autoBlink = false;          // HeroCharacter's (the totem's) blink timer drives it through CubeHero
            ctl.blinkDuration = 0.2f;
            ctl.proceduralHair = false;     // no hair: a car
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
            hero.turretCamShare = 0.35f;    // a 2-unit car: noses toward the player much less than a head does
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
            skin.price = Price;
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
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        /// <summary>Into the catalog by price, among the character heroes that follow the default skin (same rule as the cube builder).</summary>
        public static string AddToShop(Def d)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath(d));
            if (catalog == null || skin == null) return d.display + ": no catalog / skin";
            catalog.skins.RemoveAll(s => s == null || s == skin);
            // the character band (heroes with totem-hair skins mixed in) runs up to the last HeroCharacter skin; the plain
            // material skins / souls come after it. Insert after the last band entry that costs no more than this one.
            int lastHero = 0;
            for (int i = 1; i < catalog.skins.Count; i++)
            {
                CubeSkin s = catalog.skins[i];
                if (s.characterPrefab != null && s.characterPrefab.GetComponent<HeroCharacter>() != null) lastHero = i;
            }
            int at = 1;
            for (int i = 1; i <= lastHero; i++)
                if (catalog.skins[i].price <= skin.price) at = i + 1;
            catalog.skins.Insert(at, skin);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            string before = at > 0 ? catalog.skins[at - 1].displayName : "-";
            string after = at + 1 < catalog.skins.Count ? catalog.skins[at + 1].displayName : "-";
            return d.display + " at #" + at + " (" + before + " < " + d.display + " < " + after + ")";
        }

        public static string Check(Def d)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(d));
            if (p == null) return "NO PREFAB";
            var smr = p.GetComponentInChildren<SkinnedMeshRenderer>();
            var ctl = p.GetComponentInChildren<CubeCharacterControl>();
            bool ok = smr != null && smr.sharedMesh != null && smr.sharedMaterial != null && smr.sharedMaterial.GetTexture("_BaseMap") != null
                      && ctl != null && p.GetComponent<CubeHero>() != null && p.GetComponent<HeroCharacter>() != null;
            return ok ? "prefab intact" : "BROKEN REFERENCES";
        }

        // ------------------------------------------------------------------ previews / sizing

        static CubeChars.Build.CubeCharacterBuilder.Def[] AsCubeDefs()
            => System.Array.ConvertAll(All, d => new CubeChars.Build.CubeCharacterBuilder.Def { name = d.name, display = d.display, id = d.id });

        /// <summary>Edit mode contact sheet (the cube builder's): front, 3/4, game view, on its side, upside down, next to the totem.</summary>
        public static string Sheet(string file) => CubeChars.Build.CubeCharacterBuilder.Sheet(file, AsCubeDefs());

        /// <summary>On-screen area (pixels) from the game camera direction, ortho, vs the totem. Totem ~11.1k, heroes 11-19k.</summary>
        public static string Measure(int cell = 400, string extraPrefabs = "")
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene; cam.orthographic = true; cam.orthographicSize = 2f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 50f; cam.allowHDR = false;
            var rt = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            Vector3 dir = new Vector3(-0.58f, 0.57f, -0.58f).normalized;
            cam.transform.position = dir * 10f; cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
            var tex = new Texture2D(cell, cell, TextureFormat.RGB24, false);
            var paths = new List<string> { "Assets/Characters/Prefabs/TotemCharacter.prefab" };
            foreach (string e in extraPrefabs.Split(',')) if (e.Trim().Length > 0) paths.Add("Assets/Characters/Prefabs/" + e.Trim() + ".prefab");
            foreach (Def d in All) paths.Add(PrefabPath(d));
            var outp = new List<string>();
            foreach (string p in paths)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(p), scene);
                var baked = new List<GameObject>();
                foreach (SkinnedMeshRenderer s in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var b = new GameObject("Baked"); SceneManager.MoveGameObjectToScene(b, scene);
                    var mesh = new Mesh(); s.BakeMesh(mesh, false);
                    b.AddComponent<MeshFilter>().sharedMesh = mesh; b.AddComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                    b.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                    s.forceRenderingOff = true; baked.Add(b);
                }
                cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, cell, cell), 0, 0); tex.Apply(); RenderTexture.active = null;
                int n = 0; foreach (Color32 c in tex.GetPixels32()) if (c.r + c.g + c.b > 6) n++;
                // reported at the 280-px / 1.25 ortho scale the earlier character notes use
                float k = (280f / cell) * (2f / 1.25f); k *= k;
                outp.Add(Path.GetFileNameWithoutExtension(p) + " " + Mathf.RoundToInt(n * k));
                foreach (GameObject b in baked) { Object.DestroyImmediate(b.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(b); }
                Object.DestroyImmediate(g);
            }
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            EditorSceneManager.ClosePreviewScene(scene);
            return "[F1Racers] on-screen area at Scale " + Scale + ": " + string.Join(", ", outp);
        }

        /// <summary>Play mode: wear one of them on the runner (no save touched).</summary>
        public static string Wear(string name) => CubeChars.Build.CubeCharacterBuilder.Wear(name);
    }
}
#endif
