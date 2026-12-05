#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dreadeye.Build
{
    /// <summary>
    /// Tools > Characters > Dreadeye > Build Dreadeye. Turns the imported Dreadeye.fbx (+ its albedo) into a game-ready hero the
    /// way Curly is built (Curly.Build.CurlyBuilder):
    ///   - import settings: no embedded material, blendshapes, Generic rig; the albedo mobile-compressed
    ///   - Materials/M_Dreadeye_Shiny.mat (Characters/CurlyShiny: the totem's camera-relative tones + saturation, gloss, rim light)
    ///   - Dreadeye_LocksRun.anim: the model's "Run" loop with ONLY the 43 locks' curves (the FBX clip also moves Root and the eye
    ///     shapes, which would drag the locks off the body and fight the blink) + Dreadeye_Locks.controller
    ///   - Assets/Characters/Prefabs/Dreadeye.prefab: HeroCharacter (turret brain, white runner rim hidden) + DreadeyeCharacter
    ///   - Skin_dreadeye.asset in the shop catalog by price. Skin id "dreadeye" is saved in player saves: never rename it once shipped.
    /// Re-runnable; generated assets are overwritten in place (same GUIDs).
    /// </summary>
    public static class DreadeyeBuilder
    {
        const string Dir = "Assets/Characters/BoxyCharacters/BoltHare/Dreadeye";
        const string Fbx = Dir + "/Models/Dreadeye.fbx";
        const string Albedo = Dir + "/Textures/Dreadeye_Albedo.png";
        const string MatPath = Dir + "/Materials/M_Dreadeye_Shiny.mat";
        const string EyeMatPath = Dir + "/Materials/M_Dreadeye_Eye.mat";
        const string ClipPath = Dir + "/Dreadeye_LocksRun.anim";
        const string ControllerPath = Dir + "/Dreadeye_Locks.controller";
        const string SkinPath = Dir + "/Skin_dreadeye.asset";
        public const string PrefabPath = "Assets/Characters/Prefabs/Dreadeye.prefab";
        const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";

        // Body block measured in the FBX: 1.16 wide, 1.05 tall, 1.12 deep, bottom at y = -0.5, centred at x = -0.045, z = 0.025.
        // Same size and presence as the totem (a 1 x 1 x 1 block, -0.5..0.5): x0.95 -> 1.10 x 1.0 x 1.06, bottom on the rail,
        // centred on the cube.
        public const float Scale = 0.95f;
        const float BodyCentreX = -0.045f, BodyCentreZ = 0.025f, BodyBottom = -0.5f;
        static readonly Vector3 Eye = new Vector3(0.03f, -0.05f, 0.51f);   // the eye white's centre, on the +Z face

        public const int Price = 175000;   // Legendary, between Curly (150k) and Scrappy (200k)

        [MenuItem("Tools/Characters/Dreadeye/Build Dreadeye")]
        public static void BuildMenu() { Debug.Log(Build()); }

        [MenuItem("Tools/Characters/Dreadeye/Add Dreadeye To Shop")]
        public static void ShopMenu() { Debug.Log(AddToShop()); }

        public static string Build()
        {
            ImportSettings();
            Material mat = WriteMaterial();
            Material eyeMat = WriteEyeMaterial(mat);
            AnimationClip clip = WriteLocksClip();
            if (clip == null) return "[Dreadeye] no Run clip in " + Fbx;
            AnimatorController ctrl = WriteController(clip);
            GameObject prefab = WritePrefab(mat, eyeMat, ctrl);
            WriteSkin(prefab, mat);
            string shop = AddToShop();
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);   // the Heroes empty-links gotcha
            return "[Dreadeye] built " + PrefabPath + " - " + Check() + " - " + shop;
        }

        // ------------------------------------------------------------------ import

        static void ImportSettings()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;   // blendshapes + thin locks: keep full precision
            imp.optimizeMeshPolygons = true;
            imp.optimizeMeshVertices = true;
            imp.importBlendShapes = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.optimizeGameObjects = false;
            imp.animationCompression = ModelImporterAnimationCompression.Optimal;
            var clips = new List<ModelImporterClipAnimation>();
            foreach (ModelImporterClipAnimation c in imp.defaultClipAnimations)
            {
                string n = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                c.name = n;
                c.loopTime = true;
                c.loopPose = false;
                clips.Add(c);
            }
            imp.clipAnimations = clips.ToArray();
            imp.SaveAndReimport();

            var ti = (TextureImporter)AssetImporter.GetAtPath(Albedo);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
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

        static Material WriteMaterial()
        {
            Directory.CreateDirectory(Dir + "/Materials");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            Shader sh = Shader.Find("Characters/CurlyShiny");
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, MatPath); }
            else mat.shader = sh;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Albedo));
            mat.SetTexture("_BumpMap", null);   // albedo only: the shader's flat defaults
            mat.SetTexture("_MaskMap", null);
            mat.SetFloat("_NormalStrength", 0f);
            mat.SetFloat("_Brightness", 1.15f);
            mat.SetFloat("_Saturation", 1.35f);
            mat.SetFloat("_Contrast", 1.08f);
            mat.SetFloat("_Glow", 0.14f);
            mat.SetFloat("_ShineFloor", 0.3f);
            // stands in for the runner's white RunnerRim (hidden on Dreadeye): an edge glow so it still pops at full zoom
            mat.SetFloat("_Rim", 0.6f);
            mat.SetFloat("_RimPower", 2.0f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // The eye parts (EyeWhite, Pupil, Lids, Face) are flat discs whose normals point INTO the body: with back faces culled
        // they vanish and the body's face plate shows through. Same look, both sides drawn.
        static Material WriteEyeMaterial(Material body)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(EyeMatPath);
            if (mat == null) { mat = new Material(body); AssetDatabase.CreateAsset(mat, EyeMatPath); }
            else mat.CopyPropertiesFromMaterial(body);
            mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            mat.SetFloat("_Rim", 0f);   // flat discs: an edge glow would light the whole face
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static bool IsEyePart(string n) => n == "EyeWhite" || n == "Pupil" || n == "Lids" || n == "Face";

        static AnimationClip FbxClip(string name)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Fbx))
                if (o is AnimationClip c && c.name == name) return c;
            return null;
        }

        // The Run loop with the locks' curves only.
        static AnimationClip WriteLocksClip()
        {
            AnimationClip src = FbxClip("Run");
            if (src == null) return null;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, ClipPath); }
            clip.ClearCurves();
            clip.frameRate = src.frameRate;
            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(src))
            {
                string leaf = b.path.Contains("/") ? b.path.Substring(b.path.LastIndexOf('/') + 1) : b.path;
                if (!leaf.StartsWith("Lock")) continue;
                AnimationUtility.SetEditorCurve(clip, b, AnimationUtility.GetEditorCurve(src, b));
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        static AnimatorController WriteController(AnimationClip clip)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
            AnimatorState st = sm.AddState("LocksRun");
            st.motion = clip;
            st.writeDefaultValues = false;
            sm.defaultState = st;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static GameObject WritePrefab(Material mat, Material eyeMat, AnimatorController ctrl)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var root = new GameObject("Dreadeye");
            var rig = new GameObject("Rig").transform; rig.SetParent(root.transform, false);
            var turn = new GameObject("Turn").transform; turn.SetParent(rig, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            Transform m = inst.transform;
            m.SetParent(turn, false);
            m.localScale = Vector3.one * Scale;
            m.localPosition = new Vector3(-BodyCentreX * Scale, -0.5f - BodyBottom * Scale, -BodyCentreZ * Scale);   // bottom on the rail, centred

            var face = new GameObject("FaceRig").transform; face.SetParent(turn, false);
            face.localPosition = m.localPosition + Eye * Scale;
            face.localRotation = Quaternion.Euler(0f, 180f, 0f);   // HeroCharacter's face frame: -Z out of the face, +X the viewer's right
            var probe = new GameObject("EyeProbe").transform; probe.SetParent(turn, false);
            probe.localPosition = face.localPosition;

            SkinnedMeshRenderer lids = null, faceMesh = null;
            Transform pupil = null;
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = IsEyePart(r.name) ? eyeMat : mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                if (r is SkinnedMeshRenderer sk)
                {
                    sk.skinnedMotionVectors = false;
                    sk.quality = SkinQuality.Bone4;
                    sk.updateWhenOffscreen = false;
                    if (sk.name == "Lids") lids = sk;
                    if (sk.name == "Face") faceMesh = sk;
                }
                if (r.name == "Pupil") pupil = r.transform;
            }
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            var anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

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
            hero.hideRunnerRim = true;   // no white box round the locks: the shader's rim light does the reading instead

            var dread = root.AddComponent<DreadeyeCharacter>();
            dread.hero = hero;
            var faces = new List<SkinnedMeshRenderer>();
            if (lids != null) faces.Add(lids);
            if (faceMesh != null) faces.Add(faceMesh);
            dread.faces = faces.ToArray();
            dread.eyeProbe = probe;
            dread.pupil = pupil;
            dread.faceFrame = face;
            dread.hairAnimator = anim;
            var bones = new List<Transform>();
            var rest = new List<Quaternion>();
            var depth = new List<int>();
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Lock")) continue;
                bones.Add(t);
                rest.Add(t.localRotation);
                int d = 0;
                int.TryParse(t.name.Substring(t.name.LastIndexOf('_') + 1), out d);
                depth.Add(d);
            }
            dread.hairBones = bones.ToArray();
            dread.hairRest = rest.ToArray();
            dread.hairDepth = depth.ToArray();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void WriteSkin(GameObject prefab, Material mat)
        {
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath);
            if (skin == null) { skin = ScriptableObject.CreateInstance<CubeSkin>(); AssetDatabase.CreateAsset(skin, SkinPath); }
            skin.id = "dreadeye";
            skin.displayName = "Dreadeye";
            skin.tagline = "One eye. Forty-three locks. Zero brakes.";
            skin.rarity = SkinRarity.Legendary;
            skin.price = Price;
            skin.mesh = null;
            skin.material = mat;
            skin.keepSceneLook = false;
            skin.uiColor = Hex("2EE6FF");
            skin.characterPrefab = prefab;
            skin.sceneCharacter = false;
            skin.overrideTrail = true;
            skin.trailHead = Hex("E8FFFF");
            skin.trailMid = Hex("2EE6FF");
            skin.trailTail = new Color(0.55f, 0.3f, 1f, 0f);   // cyber violet, fading out
            skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(skin.id);   // its aura (Tools > Characters > Auras), if built
            skin.deathBurstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Checkpoints/Shop/Particles/Burst_neon.prefab");
            skin.landingSquash = 0f;   // HeroCharacter squashes Dreadeye itself
            EditorUtility.SetDirty(skin);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        /// <summary>Puts Dreadeye in the shop catalog by price among the heroes and Curly (after the default skin).</summary>
        public static string AddToShop()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath);
            if (catalog == null || skin == null) return "no catalog / skin";
            catalog.skins.RemoveAll(s => s == null || s == skin);
            int at = -1;
            for (int i = 1; i < catalog.skins.Count; i++)
                if (catalog.skins[i].id.StartsWith("hero_") || catalog.skins[i].id == "curly")
                {
                    if (catalog.skins[i].price > skin.price) { at = i; break; }
                    at = i + 1;
                }
            if (at < 0) at = Mathf.Min(1, catalog.skins.Count);
            catalog.skins.Insert(at, skin);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            string before = at > 0 ? catalog.skins[at - 1].displayName : "-";
            string after = at + 1 < catalog.skins.Count ? catalog.skins[at + 1].displayName : "-";
            return "shop: Dreadeye at #" + at + " of " + catalog.skins.Count + " (" + before + " < Dreadeye < " + after + ")";
        }

        public static string Check()
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (p == null) return "NO PREFAB";
            var d = p.GetComponent<DreadeyeCharacter>();
            var a = p.GetComponentInChildren<Animator>();
            bool ok = d != null && d.hairBones.Length > 0 && d.pupil != null && d.faces.Length == 2 && a != null && a.runtimeAnimatorController != null;
            foreach (Renderer r in p.GetComponentsInChildren<Renderer>(true))
                ok &= r.sharedMaterial != null && r.sharedMaterial.shader.name == "Characters/CurlyShiny" && r.sharedMaterial.GetTexture("_BaseMap") != null;
            return ok ? "prefab intact (" + d.hairBones.Length + " lock bones)" : "BROKEN REFERENCES";
        }

        // ------------------------------------------------------------------ previews

        /// <summary>Edit mode, no scene touched. Top row: Dreadeye front, 3/4, the game's from-behind view, a blink, looking
        /// left, locks flying. Bottom row: the totem, Curly and Dreadeye side by side (size check), from the front and the game view.</summary>
        public static string Sheet(string file, int cell = 340)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene; cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.11f, 0.14f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 50f; cam.allowHDR = false;
            var rt = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var dread = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            GameObject totem = Spawn("Assets/Characters/Prefabs/TotemCharacter.prefab", scene, new Vector3(-3.2f, 0f, 0f));
            GameObject curly = Spawn("Assets/Characters/Prefabs/Curly.prefab", scene, new Vector3(-1.6f, 0f, 0f));
            var d = dread.GetComponent<DreadeyeCharacter>();
            AnimationClip locks = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
            Vector3 front = new Vector3(0f, 0.2f, 1f), game = new Vector3(-0.58f, 0.57f, -0.58f);
            Vector3[] views = { front, new Vector3(0.6f, 0.45f, 0.7f), game, front, front, new Vector3(0.9f, 0.3f, -0.3f) };
            var sheet = new Texture2D(cell * views.Length, cell * 2, TextureFormat.RGB24, false);
            for (int row = 0; row < 2; row++)
                for (int v = 0; v < views.Length; v++)
                {
                    if (row == 1 && v >= 2) break;
                    d.PoseStill();
                    if (row == 0 && v == 5 && locks != null) locks.SampleAnimation(d.hairAnimator.gameObject, 0.7f);
                    foreach (SkinnedMeshRenderer f in d.faces)
                    {
                        int b = f.sharedMesh.GetBlendShapeIndex("Blink");
                        if (b >= 0) f.SetBlendShapeWeight(b, row == 0 && v == 3 ? 100f : 0f);
                    }
                    if (d.pupil != null && row == 0 && v == 4)
                        d.pupil.position += d.faceFrame.right * (d.pupilRange * d.pupil.parent.lossyScale.x);
                    var baked = BakeAll(scene, dread, totem, curly);
                    Vector3 dir = (row == 0 ? views[v] : (v == 0 ? front : game)).normalized;
                    Vector3 target = row == 0 ? new Vector3(0f, 0.15f, 0f) : new Vector3(-1.6f, 0.15f, 0f);
                    cam.orthographicSize = row == 0 ? 1.1f : 2.0f;                    cam.transform.position = target + dir * 10f;
                    cam.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, cell, cell), v * cell, (1 - row) * cell);
                    RenderTexture.active = null;
                    foreach (GameObject g in baked) { Object.DestroyImmediate(g.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(g); }
                }
            sheet.Apply();
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
            EditorSceneManager.ClosePreviewScene(scene);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            return "sheet: top = Dreadeye front, 3/4, game view, blink, look left, locks flying; bottom = totem | Curly | Dreadeye, front and game view";
        }

        static GameObject Spawn(string path, Scene scene, Vector3 at)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (p == null) return null;
            var g = (GameObject)PrefabUtility.InstantiatePrefab(p, scene);
            g.transform.position = at;
            return g;
        }

        // Skinning is not refreshed in a preview scene: draw a baked copy of every skinned mesh instead.
        static List<GameObject> BakeAll(Scene scene, params GameObject[] roots)
        {
            var list = new List<GameObject>();
            foreach (GameObject root in roots)
            {
                if (root == null) continue;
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
            }
            return list;
        }

        /// <summary>Play mode: puts a character prefab on the runner in place of whatever it wears (no save touched).
        /// Then Heroes.Build.HeroBuilder.Snap(png) for a phone-size crop.</summary>
        public static string Wear(string prefabPath = PrefabPath)
        {
            if (!Application.isPlaying) return "not playing";
            var runner = Object.FindFirstObjectByType<CubeRailRunner>();
            if (runner == null) return "no runner";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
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
