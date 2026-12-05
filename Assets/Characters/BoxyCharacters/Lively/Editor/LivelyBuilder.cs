#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lively.Build
{
    /// <summary>
    /// Tools > Characters > Lively > Build All. Eight one-eyed characters modelled, rigged and animated in
    /// BlenderFileCharacterTuner.blend (project root, never in Assets) by .claude/skills/blender-character-tuner/scripts/lively_*.py.
    /// Each FBX: body round the runner cube, EyeSwivel (eye + lids, sometimes periscope / helmet / head), Eye, Lid_* (+_Closed),
    /// Hair_NN_1..3 chains (hair, tentacles, plaits, lures, flags, tassels), Prop. One 512 atlas + 128 mask, one material.
    /// Prefab: HeroCharacter (totem blink rhythm, landing squash, hides the cube; body never turns in a run) + CubeCharacterControl
    /// (eye look, lids, racing-wind hair) + CubeHero (wind from the travel direction, hair hangs with gravity) + LivelyEye (the eye
    /// unit turns to the player) [+ LivelySpin]. Skins Skin_lv_&lt;id&gt; (ship in saves: never rename), shop by price, aura if built.
    /// </summary>
    public static class LivelyBuilder
    {
        public const string Dir = "Assets/Characters/BoxyCharacters/Lively";
        const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";

        public class Def
        {
            public string name, id, display, tagline, ui, trailHead, trailMid, burst, spin;
            public Color trailTail;
            public SkinRarity rarity;
            public int price;
            public float yaw = 150f, up = 15f, down = 10f, scale = 1f;
            public bool fullTurn;
            public Vector3 look = new Vector3(14f, 10f, 12f);
            public float brightness = 1.18f, saturation = 1.2f, glow = 0.16f;
        }

        public static readonly Def[] All =
        {
            new Def { name = "Shroom", scale = 1.23f, id = "lv_shroom", display = "Shroom", tagline = "Fun guy. Spotted at top speed.", rarity = SkinRarity.Epic, price = 32000,
                      ui = "FF3B4E", trailHead = "FFFFFF", trailMid = "FF3B4E", trailTail = new Color(0.43f, 1f, 0.91f, 0f), burst = "Burst_glass",
                      yaw = 150f, up = 15f, down = 10f },
            new Def { name = "Peeka", scale = 1.24f, id = "lv_peeka", display = "Peeka", tagline = "Up periscope. Eyes on you.", rarity = SkinRarity.Epic, price = 46000,
                      ui = "FFD21F", trailHead = "FFFFFF", trailMid = "7FF0FF", trailTail = new Color(1f, 0.82f, 0.12f, 0f), burst = "Burst_ice",
                      fullTurn = true, up = 0f, down = 0f, spin = "Prop", look = new Vector3(12f, 8f, 10f) },
            new Def { name = "Glim", scale = 1.29f, id = "lv_glim", display = "Glim", tagline = "Follow the light. Mind the teeth.", rarity = SkinRarity.Epic, price = 64000,
                      ui = "7B4DFF", trailHead = "FFF06A", trailMid = "B9A2FF", trailTail = new Color(0.48f, 0.3f, 1f, 0f), burst = "Burst_neon",
                      yaw = 70f, up = 28f, down = 18f },
            new Def { name = "Inky", scale = 1.15f, id = "lv_inky", display = "Inky", tagline = "Eight arms. One eye. Zero brakes.", rarity = SkinRarity.Legendary, price = 88000,
                      ui = "8A3FFF", trailHead = "FFE6FF", trailMid = "C49BFF", trailTail = new Color(0.17f, 0.42f, 1f, 0f), burst = "Burst_galaxy",
                      yaw = 160f, up = 30f, down = 5f },
            new Def { name = "Knut", scale = 1.11f, id = "lv_knut", display = "Knut", tagline = "Braids out. Horns up. Valhalla-bound.", rarity = SkinRarity.Legendary, price = 105000,
                      ui = "FF7A1A", trailHead = "FFF1D0", trailMid = "FFC83A", trailTail = new Color(0.91f, 0.2f, 0.23f, 0f), burst = "Burst_gold",
                      yaw = 150f, up = 0f, down = 0f },
            new Def { name = "Mopsy", scale = 1.21f, id = "lv_mopsy", display = "Mopsy", tagline = "Fringe benefits: none. Cuteness: max.", rarity = SkinRarity.Legendary, price = 120000,
                      ui = "5FF2D2", trailHead = "FFFFFF", trailMid = "5FF2D2", trailTail = new Color(1f, 0.25f, 0.64f, 0f), burst = "Burst_ice",
                      yaw = 150f, up = 10f, down = 10f },
            new Def { name = "Frizz", scale = 0.94f, id = "lv_frizz", display = "Frizz", tagline = "Big hair. Bigger energy.", rarity = SkinRarity.Legendary, price = 145000,
                      ui = "FF3FA4", trailHead = "FFFFFF", trailMid = "FF9AD5", trailTail = new Color(0.56f, 0.85f, 1f, 0f), burst = "Burst_pixel",
                      yaw = 140f, up = 25f, down = 10f },
            new Def { name = "Orbit", scale = 1.18f, id = "lv_orbit", display = "Orbit", tagline = "Small step for a cube. Giant run.", rarity = SkinRarity.Legendary, price = 170000,
                      ui = "FF7A1A", trailHead = "FFFFFF", trailMid = "67E8F9", trailTail = new Color(1f, 0.48f, 0.1f, 0f), burst = "Burst_galaxy",
                      fullTurn = true, up = 0f, down = 0f },
        };

        public static string PrefabPath(Def d) => "Assets/Characters/Prefabs/" + d.name + ".prefab";
        static string Fbx(Def d) => Dir + "/" + d.name.ToLowerInvariant() + ".fbx";
        static string Tex(Def d, string kind) => Dir + "/Textures/" + d.name + "_" + kind + ".png";
        static string MatPath(Def d) => Dir + "/Materials/M_" + d.name + ".mat";
        static string SkinPath(Def d) => Dir + "/Skins/Skin_" + d.id + ".asset";

        [MenuItem("Tools/Characters/Lively/Build All")]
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
                ImportSettings(d);
                Material mat = WriteMaterial(d);
                GameObject prefab = WritePrefab(d, mat);
                WriteSkin(d, prefab, mat);
                log.Add(AddToShop(d));
                done.Add(d);
            }
            AssetDatabase.SaveAssets();
            foreach (Def d in done) AssetDatabase.ImportAsset(PrefabPath(d), ImportAssetOptions.ForceUpdate);   // Heroes empty-links gotcha
            foreach (Def d in done) log.Add(d.display + ": " + Check(d));
            return "[Lively] " + string.Join(" | ", log);
        }

        // ------------------------------------------------------------------ import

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
            imp.optimizeGameObjects = false;   // bones found by name (EyeSwivel, Eye, Lid_*, Hair_*, Prop)
            imp.importAnimation = false;       // eye, lids, swivel and hair are driven at runtime; the clips are Blender previews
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

        // ------------------------------------------------------------------ assets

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
            mat.SetFloat("_Brightness", d.brightness);   // bright like the totem (the palette is already saturated)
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
            var root = new GameObject(d.name);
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
            // HeroCharacter's face frame rides on the swivel, so its gaze is measured from where the eye really points
            var face = new GameObject("FaceRig").transform; face.SetParent(swivel != null ? swivel : turn, false);
            face.position = eye != null ? eye.position : turn.position;
            face.rotation = root.transform.rotation * Quaternion.Euler(0f, 180f, 0f);   // -Z out of the face (+Z of the character)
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
                r.updateWhenOffscreen = true;   // hair / tentacles / the turning eye swing past the rest bounds
            }

            var ctl = inst.GetComponent<CubeCharacterControl>() ?? inst.AddComponent<CubeCharacterControl>();
            ctl.driveEyes = true;
            ctl.autoBlink = false;          // HeroCharacter's blink timer (the totem's rhythm) drives it through CubeHero
            ctl.proceduralHair = true;
            ctl.autoLookLimits = false;
            ctl.maxLookSideways = d.look.x; ctl.maxLookUp = d.look.y; ctl.maxLookDown = d.look.z;

            var hero = root.AddComponent<HeroCharacter>();
            hero.rig = rig;
            hero.turret = turn;
            hero.turretLockedInRun = true;  // the body never turns in a run - only the eye unit does (LivelyEye)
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
            le.maxYaw = d.yaw; le.fullTurn = d.fullTurn; le.maxUp = d.up; le.maxDown = d.down;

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
            skin.deathBurstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Checkpoints/Shop/Particles/" + d.burst + ".prefab");
            skin.landingSquash = 0f;
            EditorUtility.SetDirty(skin);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        /// <summary>Into the character band (heroes with totem-hair skins mixed in) after the last entry costing no more.</summary>
        public static string AddToShop(Def d)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath(d));
            if (catalog == null || skin == null) return d.display + ": no catalog / skin";
            catalog.skins.RemoveAll(s => s == null || s == skin);
            int lastHero = 0;
            for (int i = 1; i < catalog.skins.Count; i++)
            {
                CubeSkin s = catalog.skins[i];
                if (s.characterPrefab != null && s.characterPrefab.GetComponent<HeroCharacter>() != null) lastHero = i;
            }
            int at = 1;
            for (int i = 1; i <= lastHero; i++) if (catalog.skins[i].price <= skin.price) at = i + 1;
            catalog.skins.Insert(at, skin);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            string before = catalog.skins[at - 1].displayName;
            string after = at + 1 < catalog.skins.Count ? catalog.skins[at + 1].displayName : "-";
            return d.display + " " + d.price + " (" + before + " < " + d.display + " < " + after + ")";
        }

        public static string Check(Def d)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(d));
            if (p == null) return "NO PREFAB";
            var smr = p.GetComponentInChildren<SkinnedMeshRenderer>();
            var le = p.GetComponent<LivelyEye>();
            bool ok = smr != null && smr.sharedMesh != null && smr.sharedMaterial != null && smr.sharedMaterial.GetTexture("_BaseMap") != null
                      && p.GetComponentInChildren<CubeCharacterControl>() != null && p.GetComponent<CubeHero>() != null
                      && p.GetComponent<HeroCharacter>() != null && le != null && le.swivel != null;
            return ok ? "prefab intact" : "BROKEN REFERENCES";
        }

        // ------------------------------------------------------------------ previews

        /// <summary>Edit mode, no scene touched. Per character: front (shop), 3/4, the game camera with the eye turned to it
        /// (LivelyEye.LookNow), the same view on its side (hair hanging), next to the totem. Also returns on-screen area vs the totem.</summary>
        public static string Sheet(string file, string only = null, int cell = 240)
        {
            var defs = new List<Def>();
            foreach (Def d in All) if (string.IsNullOrEmpty(only) || only.Contains(d.name)) defs.Add(d);
            Scene scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene; cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.22f, 0.12f, 0.3f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 50f; cam.allowHDR = false;
            var rt = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            Vector3 front = new Vector3(0f, 0.15f, 1f), three = new Vector3(0.6f, 0.45f, 0.7f), game = new Vector3(-0.58f, 0.57f, -0.58f);
            Vector3[] views = { front, three, game, game, game };
            Quaternion[] poses = { Quaternion.identity, Quaternion.identity, Quaternion.identity, Quaternion.Euler(0f, 0f, 90f), Quaternion.identity };
            var sheet = new Texture2D(cell * views.Length, cell * defs.Count, TextureFormat.RGB24, false);
            var totemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Prefabs/TotemCharacter.prefab");
            var areas = new List<string>();
            var px = new Texture2D(cell, cell, TextureFormat.RGB24, false);
            for (int row = 0; row < defs.Count; row++)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(defs[row])), scene);
                var ch = g.GetComponent<CubeHero>(); var le = g.GetComponent<LivelyEye>();
                GameObject totem = null;
                for (int v = 0; v < views.Length; v++)
                {
                    Vector3 dir = views[v].normalized;
                    g.transform.rotation = poses[v];
                    if (v == 4 && totemPrefab != null) { totem = (GameObject)PrefabUtility.InstantiatePrefab(totemPrefab, scene); totem.transform.position = new Vector3(1.4f, 0f, -1.4f); }
                    if (le != null) le.LookNow(v >= 2 ? dir : front);
                    if (ch != null) ch.HangNow();
                    var baked = Bake(scene, g);
                    Vector3 target = v == 4 ? new Vector3(0.7f, 0.1f, -0.7f) : new Vector3(0f, 0.15f, 0f);
                    cam.orthographicSize = v == 4 ? 1.9f : 1.35f;
                    cam.transform.position = target + dir * 10f;
                    cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                    if (v == 2)
                    {   // area at the game view, plain background, 1.25 ortho / 280 px like the other character notes
                        Color bg = cam.backgroundColor; cam.backgroundColor = Color.black; float os = cam.orthographicSize; cam.orthographicSize = 1.25f;
                        cam.Render(); RenderTexture.active = rt; px.ReadPixels(new Rect(0, 0, cell, cell), 0, 0); px.Apply(); RenderTexture.active = null;
                        int n = 0; foreach (Color32 c in px.GetPixels32()) if (c.r + c.g + c.b > 6) n++;
                        areas.Add(defs[row].name + " " + Mathf.RoundToInt(n * (280f / cell) * (280f / cell)));
                        cam.backgroundColor = bg; cam.orthographicSize = os;
                    }
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, cell, cell), v * cell, (defs.Count - 1 - row) * cell);
                    RenderTexture.active = null;
                    foreach (GameObject b in baked) { Object.DestroyImmediate(b.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(b); }
                    foreach (SkinnedMeshRenderer s in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceRenderingOff = false;
                }
                if (totem != null) Object.DestroyImmediate(totem);
                Object.DestroyImmediate(g);
            }
            // totem area for reference
            if (totemPrefab != null)
            {
                var t = (GameObject)PrefabUtility.InstantiatePrefab(totemPrefab, scene);
                Vector3 dir = game.normalized; cam.orthographicSize = 1.25f; cam.backgroundColor = Color.black;
                cam.transform.position = new Vector3(0f, 0.15f, 0f) + dir * 10f; cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                cam.Render(); RenderTexture.active = rt; px.ReadPixels(new Rect(0, 0, cell, cell), 0, 0); px.Apply(); RenderTexture.active = null;
                int n = 0; foreach (Color32 c in px.GetPixels32()) if (c.r + c.g + c.b > 6) n++;
                areas.Insert(0, "Totem " + Mathf.RoundToInt(n * (280f / cell) * (280f / cell)));
                Object.DestroyImmediate(t);
            }
            sheet.Apply();
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(px);
            EditorSceneManager.ClosePreviewScene(scene);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            return "[Lively] sheet: front, 3/4, game view (eye turned to camera), on its side, next to totem | area: " + string.Join(", ", areas);
        }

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

        /// <summary>Play mode: wear one on the runner (no save touched).</summary>
        public static string Wear(string name) => CubeChars.Build.CubeCharacterBuilder.Wear(name);
    }
}
#endif
