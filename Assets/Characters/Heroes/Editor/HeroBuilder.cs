#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Heroes.Build
{
    public class HeroDef
    {
        public string name;
        public Action<Kit> build;
        public SkinSpec skin;
        public HeroDef(string name, Action<Kit> build, SkinSpec skin) { this.name = name; this.build = build; this.skin = skin; }
    }

    /// <summary>
    /// Tools > Characters > Heroes. Builds the hero characters (HeroDefs) into Assets/Characters/Prefabs/Hero_*.prefab - painted
    /// face atlases, part meshes and materials go to Assets/Characters/Heroes/Generated/&lt;Name&gt; - and gives each one its CubeSkin
    /// (Assets/Characters/Heroes/Skins) in the shop's SkinCatalog: id, price, rarity, trail. Re-runnable: prefabs and skins keep
    /// their GUIDs, so saves (owned / equipped ids) and scene references hold.
    /// </summary>
    public static class HeroBuilder
    {
        /// <summary>Block heroes whose whole body turns toward the player / next leg like Curly (HeroCharacter.turnWholeBody).</summary>
        public static readonly HashSet<string> BodyTurners = new HashSet<string> { "Kasa", "Nyx", "Sparta", "Raijin", "Baron", "Koi", "Volt", "Crown" };

        public static void ApplyBodyTurn(HeroCharacter h)
        {
            h.turnWholeBody = true;
            h.turretCamShare = 0.6f;
            h.turretMaxYaw = 55f;
            h.turretSmooth = 0.16f;
        }

        /// <summary>Sets the body turn on the existing BodyTurners prefabs without a rebuild.</summary>
        [MenuItem("Tools/Characters/Heroes/Apply Body Turn (no rebuild)")]
        public static void ApplyBodyTurnToPrefabs()
        {
            foreach (string n in BodyTurners)
            {
                string path = "Assets/Characters/Prefabs/Hero_" + n + ".prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) { Debug.LogWarning("[Heroes] missing " + path); continue; }
                HeroCharacter h = root.GetComponentInChildren<HeroCharacter>(true);
                if (h != null && h.turret == null) { ApplyBodyTurn(h); PrefabUtility.SaveAsPrefabAsset(root, path); Debug.Log("[Heroes] body turn on " + n); }
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        const string SkinDir = Kit.Root + "/Skins";
        const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";
        const string ShopParticles = "Assets/Checkpoints/Shop/Particles/";
        const string HeroParticles = Kit.Root + "/Particles/";

        [MenuItem("Tools/Characters/Heroes/Build All Heroes")]
        public static void BuildAll() { Build(null); }

        /// <summary>Builds the named heroes ("Dozer,Nyx"), or all of them.</summary>
        public static string Build(string names)
        {
            var want = string.IsNullOrEmpty(names) ? null : new HashSet<string>(names.Split(','));
            int n = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            EnsureScrapParticles();
            foreach (HeroDef d in HeroDefs.All)
            {
                if (want != null && !want.Contains(d.name)) continue;
                n++;
                var kit = new Kit(d.name);
                d.build(kit);
                if (BodyTurners.Contains(d.name) && kit.hero.turret == null) ApplyBodyTurn(kit.hero);
                GameObject prefab = kit.Finish();
                WriteSkin(d, prefab, kit.bodyMat);
            }
            // a prefab saved in the same pass as its freshly written materials / meshes can load with those links empty until it is
            // imported again: do that now, for every hero
            foreach (HeroDef d in HeroDefs.All) AssetDatabase.ImportAsset(Kit.PrefabDir + "/Hero_" + d.name + ".prefab", ImportAssetOptions.ForceUpdate);
            ApplyShop();
            AssetDatabase.SaveAssets();
            string msg = "[Heroes] built " + n + " hero(es) in " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s; " + Check();
            Debug.Log(msg);
            return msg;
        }

        /// <summary>Every hero prefab must reach its materials and meshes: names the ones that do not.</summary>
        public static string Check()
        {
            string bad = "";
            foreach (HeroDef d in HeroDefs.All)
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(Kit.PrefabDir + "/Hero_" + d.name + ".prefab");
                if (p == null) { bad += d.name + "(no prefab) "; continue; }
                foreach (MeshRenderer r in p.GetComponentsInChildren<MeshRenderer>(true))
                {
                    bool runtimeMesh = r.GetComponent<HeroCloth>() != null || r.GetComponent<HeroStrands>() != null;
                    if (r.sharedMaterial == null || (!runtimeMesh && r.GetComponent<MeshFilter>().sharedMesh == null)) { bad += d.name + " "; break; }
                }
            }
            return bad.Length == 0 ? "all prefabs intact" : "BROKEN REFERENCES: " + bad;
        }

        static void WriteSkin(HeroDef d, GameObject prefab, Material bodyMat)
        {
            Kit.Ensure(SkinDir);
            SkinSpec s = d.skin;
            string path = SkinDir + "/Skin_" + s.id + ".asset";
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(path);
            if (skin == null)
            {
                skin = ScriptableObject.CreateInstance<CubeSkin>();
                AssetDatabase.CreateAsset(skin, path);
            }
            skin.id = s.id;
            skin.displayName = s.displayName;
            skin.tagline = s.tagline;
            skin.rarity = s.rarity;
            skin.price = s.price;
            skin.mesh = null;
            skin.material = bodyMat;
            skin.keepSceneLook = false;
            skin.uiColor = s.ui;
            skin.characterPrefab = prefab;
            skin.sceneCharacter = false;
            skin.overrideTrail = true;
            skin.trailHead = s.trailHead;
            skin.trailMid = s.trailMid;
            skin.trailTail = s.trailTail;
            GameObject attach = FindParticles(s.attach);
            skin.attachedParticles = attach != null ? attach : CharacterAuras.Build.CharacterAuraBuilder.Find(s.id);   // own particles, else its aura
            skin.deathBurstPrefab = FindParticles(s.burst);
            skin.landingSquash = 0f;   // the hero squashes itself (HeroCharacter)
            EditorUtility.SetDirty(skin);
        }

        /// <summary>The robot's trail extra: little compacted cubes (and the odd green shoot) tumbling off behind it.</summary>
        static void EnsureScrapParticles()
        {
            string path = HeroParticles + "Attach_scrap.prefab";
            Kit.Ensure(Kit.Root + "/Particles");
            Material mat = Kit.Shared("M_HeroScrap", "Heroes/HeroPart", m => { m.SetFloat("_Emission", 1.2f); m.SetFloat("_Glow", 0.2f); m.SetFloat("_TopSharpness", 4f); });
            var go = new GameObject("Attach_scrap");
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.45f;
            main.maxParticles = 48;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.78f, 0.2f), 0f), new GradientColorKey(new Color(0.75f, 0.4f, 0.14f), 0.45f),
                                 new GradientColorKey(new Color(0.6f, 0.58f, 0.54f), 0.75f), new GradientColorKey(new Color(0.42f, 1f, 0.42f), 1f) },
                         new[] { new GradientAlphaKey(0.25f, 0f), new GradientAlphaKey(0.25f, 0.8f), new GradientAlphaKey(0.9f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            var em = ps.emission; em.rateOverTime = 0f; em.rateOverDistance = 2.2f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.7f, 0.3f, 0.3f); sh.position = new Vector3(0f, -0.25f, -0.45f);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-4f, 4f); rot.y = new ParticleSystem.MinMaxCurve(-4f, 4f); rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            r.alignment = ParticleSystemRenderSpace.World;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
        }

        static GameObject FindParticles(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(HeroParticles + name + ".prefab");
            return go != null ? go : AssetDatabase.LoadAssetAtPath<GameObject>(ShopParticles + name + ".prefab");
        }

        /// <summary>Shop order: the Totem, the heroes by price, then the older skins as they were.</summary>
        [MenuItem("Tools/Characters/Heroes/Apply Heroes To Shop")]
        public static void ApplyShop()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
            if (catalog == null) { Debug.LogError("[Heroes] no SkinCatalog at " + CatalogPath); return; }
            var heroes = new List<CubeSkin>();
            foreach (HeroDef d in HeroDefs.All)
            {
                var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinDir + "/Skin_" + d.skin.id + ".asset");
                if (skin == null || ShopLineup.IsBenched(skin.id)) continue;
                // prices / names can be retuned in HeroDefs without rebuilding the prefab
                skin.price = d.skin.price; skin.rarity = d.skin.rarity; skin.displayName = d.skin.displayName; skin.tagline = d.skin.tagline;
                EditorUtility.SetDirty(skin);
                heroes.Add(skin);
            }
            heroes.Sort((a, b) => a.price.CompareTo(b.price));
            var rest = new List<CubeSkin>();
            foreach (CubeSkin sk in catalog.skins)
                if (sk != null && !heroes.Contains(sk) && !sk.id.StartsWith("hero_") && !ShopLineup.IsBenched(sk.id)) rest.Add(sk);
            catalog.skins.Clear();
            if (rest.Count > 0) { catalog.skins.Add(rest[0]); rest.RemoveAt(0); }   // the default skin stays first
            catalog.skins.AddRange(heroes);
            catalog.skins.AddRange(rest);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("[Heroes] shop catalog: " + catalog.skins.Count + " skins, " + heroes.Count + " heroes");
        }

        // ------------------------------------------------------------------ previews (edit mode, no scene touched)

        /// <summary>Renders the named heroes (or all) to a contact sheet PNG: per hero a front view and the game's from-behind view.</summary>
        public static string Sheet(string names, string file, int cell = 300, int perRow = 3)
        {
            var want = string.IsNullOrEmpty(names) ? null : new List<string>(names.Split(','));
            var list = new List<HeroDef>();
            foreach (HeroDef d in HeroDefs.All) if (want == null || want.Contains(d.name)) list.Add(d);
            if (list.Count == 0) return "no heroes";
            int cols = Mathf.Min(perRow, list.Count) * 2, rows = Mathf.CeilToInt(list.Count / (float)perRow);
            var sheet = new Texture2D(cols * cell, rows * cell, TextureFormat.RGB24, false);
            Scene scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("HeroShotCam");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.orthographic = true;
            cam.orthographicSize = 1.35f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.11f, 0.14f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 50f;
            cam.allowHDR = false;
            var rt = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            // toward-the-camera directions in the hero's space: front three-quarter, and the game's camera on a runner heading away
            Vector3[] views = { new Vector3(0.52f, 0.45f, 0.73f).normalized, new Vector3(-0.58f, 0.57f, -0.58f).normalized };
            string order = "";
            for (int i = 0; i < list.Count; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit.PrefabDir + "/Hero_" + list[i].name + ".prefab");
                if (prefab == null) continue;
                order += list[i].name + " ";
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                var hero = go.GetComponent<HeroCharacter>();
                for (int vi = 0; vi < 2; vi++)
                {
                    Vector3 toCam = views[vi];
                    int face = 0;
                    if (vi == 1)
                    {
                        float best = -9f;
                        Vector3[] faces = { Vector3.forward, Vector3.right, Vector3.left, Vector3.up };
                        for (int f = 0; f < (hero.allowTopFace ? 4 : 3); f++) { float s = Vector3.Dot(faces[f], toCam); if (s > best + 0.01f) { best = s; face = f; } }
                    }
                    hero.PoseStill(face);
                    if (hero.turret != null) hero.turret.localRotation = Quaternion.Euler(0f, vi == 0 ? 20f : -100f, 0f);
                    Vector3 target = new Vector3(0f, 0.3f, -0.1f);
                    cam.transform.position = target + toCam * 10f;
                    cam.transform.rotation = Quaternion.LookRotation(-toCam, Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt;
                    int cx = (i % perRow) * 2 + vi, cy = rows - 1 - i / perRow;
                    sheet.ReadPixels(new Rect(0, 0, cell, cell), cx * cell, cy * cell);
                    RenderTexture.active = null;
                }
                UnityEngine.Object.DestroyImmediate(go);
            }
            sheet.Apply();
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            EditorSceneManager.ClosePreviewScene(scene);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
            return "sheet (" + cols + "x" + rows + " cells, front | game view): " + order;
        }

        // ------------------------------------------------------------------ play-mode test helpers

        /// <summary>Play mode: puts the named hero on the runner in place of whatever it wears (no save touched).</summary>
        public static string Wear(string name)
        {
            if (!Application.isPlaying) return "not playing";
            var runner = UnityEngine.Object.FindFirstObjectByType<CubeRailRunner>();
            if (runner == null) return "no runner";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit.PrefabDir + "/Hero_" + name + ".prefab");
            if (prefab == null) prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit.PrefabDir + "/" + name + ".prefab");   // Curly, cube / screen characters
            if (prefab == null) return "no prefab " + name;
            foreach (HeroCharacter old in runner.GetComponentsInChildren<HeroCharacter>(true)) UnityEngine.Object.Destroy(old.gameObject);
            Transform parent = FindDeep(runner.transform, "CubeMesh");
            if (parent == null) parent = runner.transform;
            GameObject ch = UnityEngine.Object.Instantiate(prefab, parent, false);
            ch.name = prefab.name;
            foreach (Transform t in ch.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = parent.gameObject.layer;
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinDir + "/Skin_hero_" + name.ToLowerInvariant() + ".asset");
            var trail = runner.GetComponent<RunnerTrailFX>();
            if (skin != null && trail != null)
            {
                trail.headColor = trail.fastHeadColor = skin.trailHead;
                trail.midColor = trail.fastMidColor = skin.trailMid;
                trail.tailColor = trail.fastTailColor = skin.trailTail;
            }
            return "wearing " + name;
        }

        static string[] tourNames;
        static int tourIndex, tourWaits;
        static double tourNext;
        static bool tourWorn;
        static string tourFile;
        static readonly List<string> tourLog = new List<string>();

        /// <summary>Play mode: the bot runs level 1 while each named hero is worn for a few seconds and captured; the frames end up
        /// side by side in one PNG (a .txt with the same name is written last, as the "done" signal).</summary>
        public static string Tour(string names, string file)
        {
            if (!Application.isPlaying) return "not playing";
            tourNames = names.Split(',');
            tourFile = file;
            tourIndex = 0; tourWaits = 0; tourWorn = false; tourLog.Clear();
            NeonShot.Go(1);
            tourNext = EditorApplication.timeSinceStartup + 4.0;
            EditorApplication.update -= TourTick;
            EditorApplication.update += TourTick;
            return "tour started: " + names;
        }

        static void TourTick()
        {
            if (!Application.isPlaying) { EditorApplication.update -= TourTick; return; }
            if (EditorApplication.timeSinceStartup < tourNext) return;
            var runner = UnityEngine.Object.FindFirstObjectByType<CubeRailRunner>();
            var gen = UnityEngine.Object.FindFirstObjectByType<DynamicPathGenerator>();
            if (runner == null || gen == null) { EditorApplication.update -= TourTick; return; }
            if (runner.IsGameOver) { NeonShot.Go(1); tourWorn = false; tourNext = EditorApplication.timeSinceStartup + 5.0; return; }
            if (!tourWorn && gen.Score < 4 && tourWaits < 10)
            {
                tourWaits++;
                if (tourWaits == 10) tourLog.Add("run never got going: waiting=" + runner.IsWaitingToStart + " running=" + runner.IsRunning + " rebuilding=" + runner.IsRebuilding);
                if (runner.IsWaitingToStart) runner.BeginRun();
                tourNext = EditorApplication.timeSinceStartup + 2.0;
                return;
            }
            string frame = Path.Combine(Path.GetDirectoryName(tourFile), "tour_" + tourIndex + ".png");
            if (!tourWorn)
            {
                Wear(tourNames[tourIndex]);
                tourWorn = true; tourNext = EditorApplication.timeSinceStartup + 3.5;
                return;
            }
            tourLog.Add(tourNames[tourIndex] + ": " + Snap(frame, 150, 2));
            tourWorn = false; tourIndex++; tourNext = EditorApplication.timeSinceStartup + 0.2;
            if (tourIndex < tourNames.Length) return;
            EditorApplication.update -= TourTick;
            int cell = 300, cols = Mathf.Min(4, tourNames.Length), rows = Mathf.CeilToInt(tourNames.Length / (float)cols);
            var sheet = new Texture2D(cols * cell, rows * cell, TextureFormat.RGB24, false);
            for (int i = 0; i < tourNames.Length; i++)
            {
                var t = new Texture2D(2, 2);
                t.LoadImage(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(tourFile), "tour_" + i + ".png")));
                sheet.SetPixels((i % cols) * cell, (rows - 1 - i / cols) * cell, cell, cell, t.GetPixels());
                UnityEngine.Object.DestroyImmediate(t);
            }
            sheet.Apply();
            File.WriteAllBytes(tourFile, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
            File.WriteAllText(Path.ChangeExtension(tourFile, ".txt"), string.Join("\n", tourLog));
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = FindDeep(c, name); if (f != null) return f; }
            return null;
        }

        /// <summary>Play mode: the game camera at phone size, cropped round the runner and enlarged, to a PNG.</summary>
        public static string Snap(string file, int crop = 150, int zoom = 4)
        {
            var runner = UnityEngine.Object.FindFirstObjectByType<CubeRailRunner>();
            var cam = Camera.main;
            if (runner == null || cam == null) return "no runner / camera";
            int w = 1080, h = 2338;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
            RenderTexture.active = rt;
            var full = new Texture2D(w, h, TextureFormat.RGB24, false);
            full.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            full.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            Vector3 vp = cam.WorldToViewportPoint(runner.transform.position);
            int cx = Mathf.Clamp((int)(vp.x * w) - crop / 2, 0, w - crop), cy = Mathf.Clamp((int)(vp.y * h) - crop / 2, 0, h - crop);
            Color[] px = full.GetPixels(cx, cy, crop, crop);
            var tex = new Texture2D(crop * zoom, crop * zoom, TextureFormat.RGB24, false);
            var o = new Color[crop * zoom * crop * zoom];
            for (int y = 0; y < crop * zoom; y++)
                for (int x = 0; x < crop * zoom; x++)
                    o[y * crop * zoom + x] = px[(y / zoom) * crop + x / zoom];
            tex.SetPixels(o);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(full);
            var hero = runner.GetComponentInChildren<HeroCharacter>();
            var gen = UnityEngine.Object.FindFirstObjectByType<DynamicPathGenerator>();
            return "score " + (gen != null ? gen.Score : -1) + " over " + runner.IsGameOver + " speed " + runner.forwardSpeed.ToString("0.0") +
                   " eyeFace " + (hero != null ? hero.EyeFace : -1) + " ortho " + cam.orthographicSize.ToString("0.0");
        }
    }
}
#endif
