#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Curly.Build
{
    /// <summary>
    /// Tools > Characters > Curly > Build Curly. Turns the imported curly.fbx (+ its 3 textures) into a game-ready hero:
    ///   - import settings: clips HairRace / RaceIdle looping, Blink once; no embedded material; mobile texture compression,
    ///     the normal map as a normal map, the metallic / smoothness map linear
    ///   - Materials/M_Curly_Shiny.mat (Characters/CurlyShiny: the totem's camera-relative tones + saturation, gloss, rim)
    ///   - Curly_Hair.controller (the HairRace loop; CurlyCharacter times and scales it like the totem's cape)
    ///   - Assets/Characters/Prefabs/Curly.prefab: HeroCharacter (the totem's blink / gaze / turn-to-player brain, turret mode)
    ///     + CurlyCharacter (blendshape eye, hair)
    ///   - Skin_curly.asset in the shop catalog (sorted in among the heroes by price). Skin id "curly" is saved in player saves:
    ///     never rename it once shipped. Note: Heroes "Apply Heroes To Shop" re-sorts the heroes and moves non-hero skins (Curly)
    ///     to the end; run Build Curly (or Add Curly To Shop) again afterwards to put it back in price order.
    /// Re-runnable; generated assets are overwritten in place (same GUIDs).
    /// </summary>
    public static class CurlyBuilder
    {
        const string Dir = "Assets/Characters/BoxyCharacters/Curly";
        const string Fbx = Dir + "/curly.fbx";
        const string MatPath = Dir + "/Materials/M_Curly_Shiny.mat";
        const string ControllerPath = Dir + "/Curly_Hair.controller";
        const string SkinPath = Dir + "/Skin_curly.asset";
        public const string PrefabPath = "Assets/Characters/Prefabs/Curly.prefab";
        const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";

        // Head block (hair excluded) measured in the FBX: 0.78 wide, 0.72 tall, 0.69 deep, centred at z = 0.07.
        // Same presence as the totem and the Hero_* line-up, judged by what the eye sees: the on-screen area from the game's
        // camera angle (rendered silhouette, hair included). Curly's head is rounded and his locs are thin strands, so a bounding
        // box flatters him: at x1.4 (box ~1 unit like the totem) he covered only 6,940 px against the totem's 11,138 and the
        // heroes' median 12,365. Area grows with scale squared -> x1.8 lands between them. Bottom stays on the rail.
        // The runner's white RunnerRim is hidden for Curly (HeroCharacter.hideRunnerRim) - round the locs it read as a white box.
        public const float Scale = 1.8f;
        const float BodyCentreZ = 0.073f;
        const float EyeHeight = 0.24f, FaceFront = 0.42f;

        public const int Price = 150000;

        [MenuItem("Tools/Characters/Curly/Build Curly")]
        public static void BuildMenu() { Debug.Log(Build()); }

        [MenuItem("Tools/Characters/Curly/Add Curly To Shop")]
        public static void ShopMenu() { Debug.Log(AddToShop()); }

        public static string Build()
        {
            ImportSettings();
            Material mat = WriteMaterial();
            AnimatorController ctrl = WriteController();
            if (ctrl == null) return "[Curly] no HairRace clip in " + Fbx;
            GameObject prefab = WritePrefab(mat, ctrl);
            WriteSkin(prefab, mat);
            string shop = AddToShop();
            AssetDatabase.SaveAssets();
            // the Heroes gotcha: a prefab saved in the same pass as fresh materials can load with empty links until reimported
            AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);
            return "[Curly] built " + PrefabPath + " - " + Check() + " - " + shop;
        }

        // ------------------------------------------------------------------ import

        static void ImportSettings()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Off;   // blendshapes + thin locs: keep full precision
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
                c.loopTime = n != "Blink";
                c.loopPose = false;
                clips.Add(c);
            }
            imp.clipAnimations = clips.ToArray();
            imp.SaveAndReimport();

            Texture(Dir + "/Textures/Curly_BaseColor.png", TextureImporterType.Default, true);
            Texture(Dir + "/Textures/Curly_Normal.png", TextureImporterType.NormalMap, false);
            Texture(Dir + "/Textures/Curly_MetallicSmoothness.png", TextureImporterType.Default, false);
        }

        static void Texture(string path, TextureImporterType type, bool srgb)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = type;
            ti.sRGBTexture = srgb;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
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
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Textures/Curly_BaseColor.png"));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Textures/Curly_Normal.png"));
            mat.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Textures/Curly_MetallicSmoothness.png"));
            // bright like the totem: the painted textures are muted, the totem is a saturated yellow
            mat.SetFloat("_Brightness", 1.22f);
            mat.SetFloat("_Saturation", 1.6f);
            mat.SetFloat("_Contrast", 1.1f);
            mat.SetFloat("_Glow", 0.14f);
            // stands in for the runner's white RunnerRim (hidden on Curly): a warm edge glow so it still pops at full zoom
            mat.SetFloat("_Rim", 0.6f);
            mat.SetFloat("_RimPower", 2.0f);
            mat.enableInstancing = false;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static AnimationClip Clip(string name)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Fbx))
                if (o is AnimationClip c && c.name == name) return c;
            return null;
        }

        static AnimatorController WriteController()
        {
            AnimationClip hair = Clip("HairRace");
            if (hair == null) return null;
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
            AnimatorState st = sm.AddState("HairRace");
            st.motion = hair;
            st.writeDefaultValues = false;
            sm.defaultState = st;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static GameObject WritePrefab(Material mat, AnimatorController ctrl)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var root = new GameObject("Curly");
            var rig = new GameObject("Rig").transform; rig.SetParent(root.transform, false);
            var turn = new GameObject("Turn").transform; turn.SetParent(rig, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            Transform m = inst.transform;
            m.SetParent(turn, false);
            m.localScale = Vector3.one * Scale;
            m.localPosition = new Vector3(0f, -0.5f, -BodyCentreZ * Scale);   // pivot = bottom centre of the model -> on the rail

            var face = new GameObject("FaceRig").transform; face.SetParent(turn, false);
            face.localPosition = new Vector3(0f, -0.5f + EyeHeight * Scale, (FaceFront - BodyCentreZ) * Scale);
            face.localRotation = Quaternion.Euler(0f, 180f, 0f);   // HeroCharacter's face frame: -Z out of the face, +X the viewer's right
            var probe = new GameObject("EyeProbe").transform; probe.SetParent(turn, false);
            probe.localPosition = face.localPosition;

            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            smr.sharedMaterial = mat;
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            smr.receiveShadows = false;
            smr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            smr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            smr.skinnedMotionVectors = false;
            smr.quality = SkinQuality.Bone4;
            smr.updateWhenOffscreen = false;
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
            hero.hideRunnerRim = true;   // no white box round the locs: the shader's rim light does the reading instead

            var curly = root.AddComponent<CurlyCharacter>();
            curly.hero = hero;
            curly.face = smr;
            curly.eyeProbe = probe;
            curly.hairAnimator = anim;
            var bones = new List<Transform>();
            var rest = new List<Quaternion>();
            var depth = new List<int>();
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Hair_")) continue;
                bones.Add(t);
                rest.Add(t.localRotation);
                int d = 1;
                int.TryParse(t.name.Substring(t.name.LastIndexOf('_') + 1), out d);
                depth.Add(d);
            }
            curly.hairBones = bones.ToArray();
            curly.hairRest = rest.ToArray();
            curly.hairDepth = depth.ToArray();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void WriteSkin(GameObject prefab, Material mat)
        {
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath);
            if (skin == null) { skin = ScriptableObject.CreateInstance<CubeSkin>(); AssetDatabase.CreateAsset(skin, SkinPath); }
            skin.id = "curly";
            skin.displayName = "Curly";
            skin.tagline = "Locs in the wind. Eye on the next turn.";
            skin.rarity = SkinRarity.Legendary;
            skin.price = Price;
            skin.mesh = null;
            skin.material = mat;
            skin.keepSceneLook = false;
            skin.uiColor = Hex("FF5A2E");
            skin.characterPrefab = prefab;
            skin.sceneCharacter = false;
            skin.overrideTrail = true;
            skin.trailHead = Hex("FFF1D6");
            skin.trailMid = Hex("FF5A2E");
            skin.trailTail = new Color(0.72f, 0.78f, 0.58f, 0f);   // the locs' sage, fading out
            skin.attachedParticles = CharacterAuras.Build.CharacterAuraBuilder.Find(skin.id);   // its aura (Tools > Characters > Auras), if built
            skin.deathBurstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Checkpoints/Shop/Particles/Burst_lava.prefab");
            skin.landingSquash = 0f;   // HeroCharacter squashes Curly itself
            EditorUtility.SetDirty(skin);
        }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

        /// <summary>Puts Curly in the shop catalog among the heroes, by price (after the default skin).</summary>
        public static string AddToShop()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath);
            if (catalog == null || skin == null) return "no catalog / skin";
            catalog.skins.RemoveAll(s => s == null || s == skin);
            int at = -1;
            for (int i = 1; i < catalog.skins.Count; i++)
                if (catalog.skins[i].id.StartsWith("hero_") || catalog.skins[i].id == "dreadeye")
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
            return "shop: Curly at #" + at + " of " + catalog.skins.Count + " (" + before + " < Curly < " + after + ")";
        }

        public static string Check()
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (p == null) return "NO PREFAB";
            var smr = p.GetComponentInChildren<SkinnedMeshRenderer>();
            var c = p.GetComponent<CurlyCharacter>();
            var a = p.GetComponentInChildren<Animator>();
            bool ok = smr != null && smr.sharedMesh != null && smr.sharedMaterial != null && smr.sharedMaterial.shader.name == "Characters/CurlyShiny"
                      && smr.sharedMaterial.GetTexture("_BaseMap") != null && c != null && c.hairBones.Length > 0 && a != null && a.runtimeAnimatorController != null;
            return ok ? "prefab intact (" + c.hairBones.Length + " hair bones)" : "BROKEN REFERENCES";
        }

        // ------------------------------------------------------------------ previews

        /// <summary>Edit mode, no scene touched: Curly next to the totem - front, three-quarter, the game's from-behind view,
        /// a blink and a look-left frame, a hair-flying frame.</summary>
        public static string Sheet(string file, int cell = 340)
        {
            var curlyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var totemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Prefabs/TotemCharacter.prefab");
            Scene scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("Cam"); SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene; cam.orthographic = true; cam.orthographicSize = 1.0f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.11f, 0.14f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 50f; cam.allowHDR = false;
            var rt = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var curly = (GameObject)PrefabUtility.InstantiatePrefab(curlyPrefab, scene);
            GameObject totem = totemPrefab != null ? (GameObject)PrefabUtility.InstantiatePrefab(totemPrefab, scene) : null;
            if (totem != null) totem.transform.position = new Vector3(-1.6f, 0f, 0f);
            var smr = curly.GetComponentInChildren<SkinnedMeshRenderer>();
            var c = curly.GetComponent<CurlyCharacter>();
            // skinning is not refreshed in a preview scene: draw a baked copy instead
            var baked = new GameObject("Baked"); SceneManager.MoveGameObjectToScene(baked, scene);
            var mf = baked.AddComponent<MeshFilter>(); var mr = baked.AddComponent<MeshRenderer>();
            mr.sharedMaterial = smr.sharedMaterial;
            smr.enabled = false;
            AnimationClip hair = Clip("HairRace");
            Vector3[] views = { new Vector3(0f, 0.2f, 1f), new Vector3(0.6f, 0.45f, 0.7f), new Vector3(-0.58f, 0.57f, -0.58f), new Vector3(0f, 0.15f, 1f), new Vector3(0f, 0.15f, 1f), new Vector3(0.9f, 0.3f, -0.3f) };
            string[] shape = { "", "", "", "Blink", "Look_Left", "" };
            var sheet = new Texture2D(cell * views.Length, cell * 2, TextureFormat.RGB24, false);
            for (int row = 0; row < 2; row++)
                for (int v = 0; v < views.Length; v++)
                {
                    Transform model = c.hairAnimator.transform;
                    for (int i = 0; i < c.hairBones.Length; i++) c.hairBones[i].localRotation = c.hairRest[i];
                    if (v == 5 && hair != null) hair.SampleAnimation(model.gameObject, 1.1f);
                    for (int s = 0; s < smr.sharedMesh.blendShapeCount; s++) smr.SetBlendShapeWeight(s, 0f);
                    if (shape[v] != "") smr.SetBlendShapeWeight(smr.sharedMesh.GetBlendShapeIndex(shape[v]), shape[v] == "Blink" ? 100f : 72f);
                    var mesh = new UnityEngine.Mesh(); smr.BakeMesh(mesh, false);   // bones already carry the scale
                    if (mf.sharedMesh != null) Object.DestroyImmediate(mf.sharedMesh);
                    mf.sharedMesh = mesh;
                    baked.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    baked.transform.localScale = Vector3.one;
                    Vector3 d = views[v].normalized;
                    Vector3 target = row == 0 ? new Vector3(0f, 0.15f, 0f) : new Vector3(-0.8f, 0.1f, 0f);
                    cam.orthographicSize = row == 0 ? 0.95f : 1.45f;
                    cam.transform.position = target + d * 10f;
                    cam.transform.rotation = Quaternion.LookRotation(-d, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt;
                    sheet.ReadPixels(new Rect(0, 0, cell, cell), v * cell, (1 - row) * cell);
                    RenderTexture.active = null;
                }
            sheet.Apply();
            cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt);
            if (mf.sharedMesh != null) Object.DestroyImmediate(mf.sharedMesh);
            EditorSceneManager.ClosePreviewScene(scene);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            return "sheet: top = front, 3/4, game view, blink, look left, hair flying; bottom = next to the totem";
        }

        /// <summary>Play mode: puts Curly on the runner in place of whatever it wears (no save touched).
        /// Then Heroes.Build.HeroBuilder.Snap(png) for a phone-size crop.</summary>
        public static string Wear()
        {
            if (!Application.isPlaying) return "not playing";
            var runner = Object.FindFirstObjectByType<CubeRailRunner>();
            if (runner == null) return "no runner";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            foreach (HeroCharacter old in runner.GetComponentsInChildren<HeroCharacter>(true)) Object.Destroy(old.gameObject);
            Transform parent = FindDeep(runner.transform, "CubeMesh");
            if (parent == null) parent = runner.transform;
            GameObject ch = Object.Instantiate(prefab, parent, false);
            ch.name = prefab.name;
            foreach (Transform t in ch.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = parent.gameObject.layer;
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinPath);
            var trail = runner.GetComponent<RunnerTrailFX>();
            if (skin != null && trail != null)
            {
                trail.headColor = trail.fastHeadColor = skin.trailHead;
                trail.midColor = trail.fastMidColor = skin.trailMid;
                trail.tailColor = trail.fastTailColor = skin.trailTail;
            }
            return "wearing Curly";
        }

        static string tourFile;
        static int tourStep, tourWaits;
        static double tourNext;
        static readonly List<string> tourLog = new List<string>();

        /// <summary>Play mode (scene 3.12): the bot runs level 1 wearing Curly; 6 phone-size crops ~0.7 s apart go side by side
        /// into one PNG, with a .txt (written last = done) of speed, hair tempo, blink, gaze and head turn per frame.</summary>
        public static string Tour(string file)
        {
            if (!Application.isPlaying) return "not playing";
            tourFile = file; tourStep = 0; tourWaits = 0; tourLog.Clear();
            NeonShot.Go(1);
            tourNext = EditorApplication.timeSinceStartup + 4.0;
            EditorApplication.update -= TourTick;
            EditorApplication.update += TourTick;
            return "tour started";
        }

        static void TourTick()
        {
            if (!Application.isPlaying) { EditorApplication.update -= TourTick; return; }
            if (EditorApplication.timeSinceStartup < tourNext) return;
            var runner = Object.FindFirstObjectByType<CubeRailRunner>();
            var gen = Object.FindFirstObjectByType<DynamicPathGenerator>();
            if (runner == null || gen == null) { EditorApplication.update -= TourTick; return; }
            if (tourStep == 0)
            {
                if (gen.Score < 3 && tourWaits++ < 10)
                {
                    if (runner.IsWaitingToStart) runner.BeginRun();
                    tourNext = EditorApplication.timeSinceStartup + 2.0;
                    return;
                }
                tourLog.Add(Wear());
                tourStep = 1; tourNext = EditorApplication.timeSinceStartup + 3.0;
                return;
            }
            string dir = Path.GetDirectoryName(tourFile);
            var c = runner.GetComponentInChildren<CurlyCharacter>();
            string state = c == null ? "NO CURLY" :
                "speed " + runner.forwardSpeed.ToString("0.0") + " tempo " + c.hairAnimator.speed.ToString("0.00") +
                " blink " + c.face.GetBlendShapeWeight(c.face.sharedMesh.GetBlendShapeIndex("Blink")).ToString("0") +
                " gaze " + c.hero.Gaze.ToString("F2") + " headYaw " + c.hero.turret.localEulerAngles.y.ToString("0") +
                " visible " + c.face.enabled + " over " + runner.IsGameOver;
            tourLog.Add(tourStep + ": " + state + " | " + Heroes.Build.HeroBuilder.Snap(Path.Combine(dir, "curly_tour_" + tourStep + ".png"), 200, 2));
            tourStep++;
            tourNext = EditorApplication.timeSinceStartup + 0.7;
            if (tourStep <= 6) return;
            EditorApplication.update -= TourTick;
            int cell = 400;
            var sheet = new Texture2D(3 * cell, 2 * cell, TextureFormat.RGB24, false);
            for (int i = 0; i < 6; i++)
            {
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(Path.Combine(dir, "curly_tour_" + (i + 1) + ".png")));
                sheet.SetPixels((i % 3) * cell, (1 - i / 3) * cell, cell, cell, t.GetPixels());
                Object.DestroyImmediate(t);
            }
            sheet.Apply();
            File.WriteAllBytes(tourFile, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            File.WriteAllText(Path.ChangeExtension(tourFile, ".txt"), string.Join("\n", tourLog));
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
