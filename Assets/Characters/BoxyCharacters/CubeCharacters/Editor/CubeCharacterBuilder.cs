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
    /// Tools > Characters > Cube Characters > Build All. Turns the boxy_kit cube characters in this folder (a 1x1x1 head cube
    /// centred on the pivot, Eye bone, Lid bones, Hair_NN_k chains, three textures) into shop heroes:
    ///   - import settings (no embedded material, mobile texture compression, the normal map as a normal map)
    ///   - Materials/M_&lt;Name&gt;_Shiny.mat (Characters/CurlyShiny: the totem's camera-relative tones, brightness / saturation lift,
    ///     gloss, the edge rim light that stands in for the runner's white RunnerRim)
    ///   - Assets/Characters/Prefabs/&lt;Name&gt;.prefab: HeroCharacter (the totem's blink / gaze / turn-to-player brain, white rim
    ///     hidden) + the model's CubeCharacterControl (eye, procedural racing-wind hair) + CubeHero (wind from the travel
    ///     direction, hair hanging toward world down when sideways / upside down)
    ///   - Skins/Skin_&lt;id&gt;.asset, in the shop catalog among the heroes by price. Skin ids ship in player saves: never rename.
    /// Size: the cube is exactly 1x1x1 and centred, so at x1 it covers the runner's cube the way the totem does.
    /// Re-runnable; generated assets are overwritten in place (same GUIDs). Add a character = one line in All.
    /// </summary>
    public static class CubeCharacterBuilder
    {
        const string Dir = "Assets/Characters/BoxyCharacters/CubeCharacters";
        const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";

        public class Def
        {
            public string file, name, id, display, tagline, ui, trailHead, trailMid, burst;
            public Color trailTail;
            public SkinRarity rarity;
            public int price;
            public float brightness = 1.22f, saturation = 1.5f, glow = 0.14f;
            public Vector3 look;   // eye_look_max_deg from the info json: sideways, up, down
        }

        public static readonly Def[] All =
        {
            new Def { file = "moocow", name = "MooCow", id = "moocow", display = "Moo Cow", tagline = "Spots on. Hooves down. Udderly fast.",
                      rarity = SkinRarity.Legendary, price = 100000, ui = "F2A7C3", trailHead = "FFFFFF", trailMid = "F2A7C3",
                      trailTail = new Color(0.25f, 0.2f, 0.22f, 0f), burst = "Burst_glass", brightness = 1.15f, saturation = 1.35f,
                      look = new Vector3(11.9f, 11.6f, 16.5f) },
            new Def { file = "lovely", name = "Lovely", id = "lovely", display = "Lovely", tagline = "All heart, no brakes.",
                      rarity = SkinRarity.Legendary, price = 160000, ui = "FF4F8B", trailHead = "FFE6F0", trailMid = "FF4F8B",
                      trailTail = new Color(0.65f, 0.35f, 1f, 0f), burst = "Burst_lava", brightness = 1.7f, saturation = 1.4f, glow = 0.24f,   // dark braids + brown cube: lifted to read like the totem
                      look = new Vector3(12.4f, 13.9f, 19.8f) },
        };

        public const float Scale = 1.0f;   // the cube is 1x1x1 and centred: covers the runner's cube like the totem

        public static string PrefabPath(Def d) => "Assets/Characters/Prefabs/" + d.name + ".prefab";
        static string Fbx(Def d) => Dir + "/" + d.file + ".fbx";
        static string Tex(Def d, string kind) => Dir + "/Textures/" + d.name + "_" + kind + ".png";
        static string MatPath(Def d) => Dir + "/Materials/M_" + d.name + "_Shiny.mat";
        static string SkinPath(Def d) => Dir + "/Skins/Skin_" + d.id + ".asset";

        [MenuItem("Tools/Characters/Cube Characters/Build All")]
        public static void BuildMenu() { Debug.Log(BuildAll()); }

        public static string BuildAll()
        {
            var log = new List<string>();
            foreach (Def d in All) log.Add(Build(d));
            AssetDatabase.SaveAssets();
            foreach (Def d in All) AssetDatabase.ImportAsset(PrefabPath(d), ImportAssetOptions.ForceUpdate);   // Heroes empty-links gotcha
            foreach (Def d in All) log.Add(d.name + ": " + Check(d));
            return "[CubeChars] " + string.Join(" | ", log);
        }

        static string Build(Def d)
        {
            ImportSettings(d);
            Material mat = WriteMaterial(d);
            GameObject prefab = WritePrefab(d, mat);
            WriteSkin(d, prefab, mat);
            return AddToShop(d);
        }

        // ------------------------------------------------------------------ import

        static void ImportSettings(Def d)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx(d));
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;   // thin hair chains: keep full precision
            imp.optimizeMeshPolygons = true;
            imp.optimizeMeshVertices = true;
            imp.importBlendShapes = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.optimizeGameObjects = false;   // CubeCharacterControl finds the Eye / Lid / Hair bones by name
            imp.importAnimation = false;       // the hair is procedural (CubeCharacterControl + CubeHero)
            imp.SaveAndReimport();
            Texture(Tex(d, "BaseColor"), TextureImporterType.Default, true);
            Texture(Tex(d, "Normal"), TextureImporterType.NormalMap, false);
            Texture(Tex(d, "MetallicSmoothness"), TextureImporterType.Default, false);
        }

        static void Texture(string path, TextureImporterType type, bool srgb)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return;
            ti.textureType = type;
            ti.sRGBTexture = srgb;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            foreach (string platform in new[] { "iPhone", "Android" })
            {
                var s = ti.GetPlatformTextureSettings(platform);
                s.overridden = true;
                s.maxTextureSize = 1024;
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
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "BaseColor")));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "Normal")));
            mat.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(d, "MetallicSmoothness")));
            mat.SetFloat("_Brightness", d.brightness);   // bright like the totem: the painted textures are muted
            mat.SetFloat("_Saturation", d.saturation);
            mat.SetFloat("_Contrast", 1.1f);
            mat.SetFloat("_Glow", d.glow);
            mat.SetFloat("_Rim", 0.6f);                   // stands in for the hidden white RunnerRim
            mat.SetFloat("_RimPower", 2.0f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject WritePrefab(Def d, Material mat)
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
            m.localScale = Vector3.one * Scale;
            m.localPosition = Vector3.zero;   // the cube is centred on the pivot, like the totem
            foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            Transform eye = null;
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true)) if (t.name == "Eye") eye = t;
            float eyeY = eye != null ? turn.InverseTransformPoint(eye.position).y : 0f;
            var face = new GameObject("FaceRig").transform; face.SetParent(turn, false);
            face.localPosition = new Vector3(0f, eyeY, 0.5f * Scale);     // on the front (+Z) face, at eye height
            face.localRotation = Quaternion.Euler(0f, 180f, 0f);          // HeroCharacter's face frame: -Z out of the face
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
                r.quality = SkinQuality.Bone4;
                r.updateWhenOffscreen = true;   // the hair swings well past the cube; never culled while on screen
            }

            var ctl = inst.GetComponent<CubeCharacterControl>();
            if (ctl == null) ctl = inst.AddComponent<CubeCharacterControl>();
            ctl.driveEyes = true;
            ctl.autoBlink = false;          // the totem's blink timer (HeroCharacter) drives it through CubeHero
            ctl.proceduralHair = true;
            ctl.maxLookSideways = d.look.x;
            ctl.maxLookUp = d.look.y;
            ctl.maxLookDown = d.look.z;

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
            hero.hideRunnerRim = true;   // no white box round the hair: the shader's rim light does the reading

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
            skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(skin.id);   // its aura (Tools > Characters > Auras), if built
            skin.deathBurstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Checkpoints/Shop/Particles/" + d.burst + ".prefab");
            skin.landingSquash = 0f;   // HeroCharacter squashes it itself
            EditorUtility.SetDirty(skin);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        /// <summary>Into the catalog by price, among the character heroes that follow the default skin.</summary>
        public static string AddToShop(Def d)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath(d));
            if (catalog == null || skin == null) return d.name + ": no catalog / skin";
            catalog.skins.RemoveAll(s => s == null || s == skin);
            int at = 1;
            for (int i = 1; i < catalog.skins.Count; i++)
            {
                CubeSkin s = catalog.skins[i];
                bool heroBand = s.characterPrefab != null && s.characterPrefab.GetComponent<HeroCharacter>() != null;
                if (!heroBand) break;               // the hero band ends where the material skins / souls begin
                if (s.price > skin.price) break;
                at = i + 1;
            }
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

        // ------------------------------------------------------------------ previews

        /// <summary>Edit mode, no scene touched. One row per character: front, 3/4, the game's view, sideways (on its side),
        /// upside down (hair hanging), next to the totem at the same scale.</summary>
        public static string Sheet(string file, int cell = 280) => Sheet(file, All, cell);

        /// <summary>Same sheet for any list of these characters (ScreenCharacterBuilder uses it too).</summary>
        public static string Sheet(string file, Def[] defs, int cell = 280)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene; cam.orthographic = true; cam.orthographicSize = 1.25f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.22f, 0.12f, 0.3f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 50f; cam.allowHDR = false;
            var rt = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            Vector3 front = new Vector3(0f, 0.15f, 1f), three = new Vector3(0.6f, 0.45f, 0.7f), game = new Vector3(-0.58f, 0.57f, -0.58f);
            Quaternion[] poses = { Quaternion.identity, Quaternion.identity, Quaternion.identity, Quaternion.Euler(0f, 0f, 90f), Quaternion.Euler(0f, 0f, 180f), Quaternion.identity };
            Vector3[] views = { front, three, game, front, front, game };
            var sheet = new Texture2D(cell * views.Length, cell * defs.Length, TextureFormat.RGB24, false);
            var totemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Prefabs/TotemCharacter.prefab");
            for (int row = 0; row < defs.Length; row++)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(defs[row])), scene);
                var c = g.GetComponent<CubeHero>();
                GameObject totem = null;
                for (int v = 0; v < views.Length; v++)
                {
                    if (v == 5 && totemPrefab != null)
                    {
                        totem = (GameObject)PrefabUtility.InstantiatePrefab(totemPrefab, scene);
                        totem.transform.position = new Vector3(1.4f, 0f, -1.4f);   // beside it, same scale, in the game view
                    }
                    g.transform.rotation = poses[v];
                    ResetHair(g);
                    c.HangNow();
                    var baked = Bake(scene, g);
                    Vector3 dir = views[v].normalized;
                    Vector3 target = v == 5 ? new Vector3(0.7f, 0.1f, -0.7f) : Vector3.zero;
                    cam.orthographicSize = v == 5 ? 1.8f : 1.25f;
                    cam.transform.position = target + dir * 10f;
                    cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, cell, cell), v * cell, (defs.Length - 1 - row) * cell);
                    RenderTexture.active = null;
                    foreach (GameObject b in baked) { Object.DestroyImmediate(b.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(b); }
                }
                if (totem != null) Object.DestroyImmediate(totem);
                Object.DestroyImmediate(g);
            }
            sheet.Apply();
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
            EditorSceneManager.ClosePreviewScene(scene);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            return "sheet rows: " + string.Join(", ", System.Array.ConvertAll(defs, d => d.display)) +
                   "; columns: front, 3/4, game view, on its side, upside down (hair hangs), game view next to the totem";
        }

        // Back to the authored rest pose (the prefab's own bone rotations) before each preview pose.
        static void ResetHair(GameObject g)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g));
            var rest = new Dictionary<string, Quaternion>();
            foreach (Transform t in src.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Hair_")) rest[t.name] = t.localRotation;
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                if (rest.TryGetValue(t.name, out Quaternion q)) t.localRotation = q;
        }

        // Skinning is not refreshed in a preview scene: draw baked copies.
        static List<GameObject> Bake(Scene scene, GameObject root)
        {
            var list = new List<GameObject>();
            foreach (SkinnedMeshRenderer s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var g = new GameObject("Baked"); SceneManager.MoveGameObjectToScene(g, scene);
                var mesh = new UnityEngine.Mesh(); s.BakeMesh(mesh, false);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                g.AddComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                g.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation);
                s.forceRenderingOff = true;
                list.Add(g);
            }
            return list;
        }

        /// <summary>Play mode: puts a cube character on the runner in place of whatever it wears (no save touched).</summary>
        public static string Wear(string name)
        {
            if (!Application.isPlaying) return "not playing";
            var runner = Object.FindFirstObjectByType<CubeRailRunner>();
            if (runner == null) return "no runner";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Prefabs/" + name + ".prefab");
            if (prefab == null) return "no prefab " + name;
            foreach (HeroCharacter old in runner.GetComponentsInChildren<HeroCharacter>(true)) Object.Destroy(old.gameObject);
            Transform parent = FindDeep(runner.transform, "CubeMesh");
            if (parent == null) parent = runner.transform;
            GameObject ch = Object.Instantiate(prefab, parent, false);
            ch.name = prefab.name;
            foreach (Transform t in ch.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = parent.gameObject.layer;
            return "wearing " + prefab.name;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = FindDeep(c, name); if (f != null) return f; }
            return null;
        }
    }
}
#endif
