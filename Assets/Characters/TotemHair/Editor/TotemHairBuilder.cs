using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TotemHairChars.Build
{
    /// <summary>
    /// Tools > Characters > Totem Hair > Build All. The default totem wearing another character's hair: Dread Totem
    /// (Dreadeye's locs), Curly Totem, Lovely Totem, Nova Totem. Re-runnable; everything it makes is generated:
    ///   Characters/TotemHair/Generated/{Src}_Hair.asset   the hair mesh: Dreadeye's own hair mesh, or - for the one-mesh
    ///                                                     characters - only the triangles outside the head cube (or on
    ///                                                     a hair bone), never the eye / lids / screen / face details
    ///   Characters/TotemHair/Prefabs/TotemHair_{Src}      hair only: the source rig with just that mesh + TotemHair (sway,
    ///                                                     mounting). The skin's attachedParticles in a run.
    ///   Characters/Prefabs/Totem{Src}.prefab              shop prefab: TotemCharacter + that hair (onShopTotem)
    ///   Characters/TotemHair/Skins/Skin_totem_{id}.asset  a copy of the default skin ("classic": scene totem, its trail,
    ///                                                     squash, burst...) + the two prefabs, in the catalog by price
    /// The hair keeps its own material and brightness; the totem is untouched (the run keeps the scene's own totem).
    /// Skin ids totem_* ship in saves: never rename.
    /// </summary>
    public static class TotemHairBuilder
    {
        const string Dir = "Assets/Characters/TotemHair";
        const string GenDir = Dir + "/Generated";
        const string PrefabDir = Dir + "/Prefabs";
        const string SkinDir = Dir + "/Skins";
        const string ShopPrefabDir = "Assets/Characters/Prefabs";
        const string CatalogPath = "Assets/Checkpoints/Resources/SkinCatalog.asset";
        const string TotemPrefab = "Assets/Characters/Prefabs/TotemCharacter.prefab";

        struct Def
        {
            public string id, src, display, tagline, ui;
            public int price;
            public SkinRarity rarity;
            public Def(string id, string src, string display, string tagline, int price, SkinRarity rarity, string ui)
            { this.id = id; this.src = src; this.display = display; this.tagline = tagline; this.price = price; this.rarity = rarity; this.ui = ui; }
        }

        static readonly Def[] All =
        {
            new Def("totem_dread",  "Dreadeye", "Dread Totem",  "The totem, with Dreadeye's locs.",   30000, SkinRarity.Epic, "8FA86A"),
            new Def("totem_curly",  "Curly",    "Curly Totem",  "The totem, with Curly's curls.",     34000, SkinRarity.Epic, "FF5A2E"),
            new Def("totem_lovely", "Lovely",   "Lovely Totem", "The totem, with Lovely's braids.",   38000, SkinRarity.Epic, "FF7FB0"),
            new Def("totem_nova",   "Nova",     "Nova Totem",   "The totem, with Nova's hair.",       42000, SkinRarity.Epic, "6FB7FF"),
        };

        [MenuItem("Tools/Characters/Totem Hair/Build All")]
        public static void BuildAllMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            var report = new StringBuilder();
            foreach (string d in new[] { Dir, GenDir, PrefabDir, SkinDir }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();

            var built = new List<(Def def, string hairPath, string shopPath)>();
            foreach (Def def in All)
            {
                string msg = BuildOne(def, out string hairPath, out string shopPath);
                report.AppendLine(def.display + ": " + msg);
                if (hairPath != null) built.Add((def, hairPath, shopPath));
            }
            AssetDatabase.SaveAssets();
            // a prefab saved in the same pass as freshly written meshes can load with empty links until reimported
            foreach (var b in built)
            {
                AssetDatabase.ImportAsset(b.hairPath, ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset(b.shopPath, ImportAssetOptions.ForceUpdate);
            }
            foreach (var b in built) report.AppendLine(MakeSkin(b.def, b.hairPath, b.shopPath));
            report.AppendLine(AddToShop());
            AssetDatabase.SaveAssets();
            return report.ToString();
        }

        // ------------------------------------------------------------------ one character

        static string BuildOne(Def def, out string hairPath, out string shopPath)
        {
            hairPath = shopPath = null;
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(ShopPrefabDir + "/" + def.src + ".prefab");
            var totem = AssetDatabase.LoadAssetAtPath<GameObject>(TotemPrefab);
            if (src == null) return "source prefab missing";
            if (totem == null) return "TotemCharacter prefab missing";

            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var inst = Object.Instantiate(src);
                SceneManager.MoveGameObjectToScene(inst, scene);
                inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                inst.transform.localScale = Vector3.one;

                SkinnedMeshRenderer hair = FindHairRenderer(inst, def.src);
                if (hair == null) return "no hair renderer found";

                Vector3 face = Vector3.forward;   // every source character faces +Z in its prefab (as the shop shows it)
                Mesh mesh = def.src == "Dreadeye" ? CopyMesh(hair.sharedMesh) : HairOnly(hair, out string cut);
                if (mesh == null) return "hair cut failed";
                mesh.name = def.src + "_Hair";
                mesh.ClearBlendShapes();
                string meshPath = GenDir + "/" + def.src + "_Hair.asset";
                mesh = SaveInPlace(mesh, meshPath);

                hair.sharedMesh = mesh;
                hair.sharedMaterials = new[] { hair.sharedMaterials[0] };
                hair.updateWhenOffscreen = false;
                hair.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // strip everything but the hair rig: scripts first (some require the others), then animators,
                // colliders and every other renderer
                foreach (MonoBehaviour m in inst.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(m);
                foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
                foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
                    if (r != hair) { var mf = r.GetComponent<MeshFilter>(); Object.DestroyImmediate(r); if (mf != null) Object.DestroyImmediate(mf); }

                // hair root (identity, mounted at the cube's centre) > Fit (the source's face turned to the totem's +Z)
                var root = new GameObject("TotemHair_" + def.src);
                SceneManager.MoveGameObjectToScene(root, scene);
                var fit = new GameObject("Fit").transform;
                fit.SetParent(root.transform, false);
                fit.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(face, Vector3.forward, Vector3.up), Vector3.up);   // a yaw only
                fit.localScale = Vector3.one * TotemSize(totem);
                inst.transform.SetParent(fit, false);
                inst.name = def.src;

                var th = root.AddComponent<TotemHair>();
                CollectBones(inst.transform, th);

                hairPath = PrefabDir + "/TotemHair_" + def.src + ".prefab";
                GameObject hairPrefab = PrefabUtility.SaveAsPrefabAsset(root, hairPath);

                // shop prefab: the totem + its own copy of the hair
                var shopRoot = new GameObject("Totem" + def.src);
                SceneManager.MoveGameObjectToScene(shopRoot, scene);
                var t = (GameObject)PrefabUtility.InstantiatePrefab(totem, scene);
                t.transform.SetParent(shopRoot.transform, false);
                var h = (GameObject)PrefabUtility.InstantiatePrefab(hairPrefab, scene);
                h.transform.SetParent(shopRoot.transform, false);
                h.GetComponent<TotemHair>().onShopTotem = true;
                shopPath = ShopPrefabDir + "/Totem" + def.src + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(shopRoot, shopPath);

                return "hair " + mesh.triangles.Length / 3 + " tris, " + th.bones.Length + " sway bones, face " + face + ", totem size " + TotemSize(totem).ToString("F2");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static SkinnedMeshRenderer FindHairRenderer(GameObject inst, string src)
        {
            foreach (var s in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (src == "Dreadeye") { if (s.name.Contains("Hair")) return s; continue; }
                foreach (Transform b in s.bones) if (b != null && b.name.StartsWith("Hair_")) return s;
            }
            return null;
        }

        // The way the character looks, in its root's space, snapped to the horizontal axis: its eye (an Eye bone or
        // transform), else the blink blend shape's vertices, else +Z.
        static Vector3 FaceAxis(GameObject inst, SkinnedMeshRenderer smr)
        {
            Vector3 p = Vector3.zero;
            bool got = false;
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                if (t.name == "Eye" || t.name == "EyeWhite") { p = inst.transform.InverseTransformPoint(t.position); got = true; break; }
            if (!got)
            {
                Mesh m = smr.sharedMesh;
                int bs = m.GetBlendShapeIndex("Blink");
                if (bs >= 0)
                {
                    var dv = new Vector3[m.vertexCount];
                    m.GetBlendShapeFrameVertices(bs, m.GetBlendShapeFrameCount(bs) - 1, dv, null, null);
                    var baked = Baked(smr);
                    int n = 0;
                    for (int i = 0; i < dv.Length; i++) if (dv[i].sqrMagnitude > 1e-6f) { p += baked[i]; n++; }
                    if (n > 0) { p /= n; got = true; }
                }
            }
            if (!got) return Vector3.forward;
            p.y = 0f;
            if (Mathf.Abs(p.x) > Mathf.Abs(p.z)) return new Vector3(Mathf.Sign(p.x), 0f, 0f);
            return new Vector3(0f, 0f, p.z >= 0f ? 1f : -1f);
        }

        // vertices of the skinned mesh as posed, in world space (the instance root sits at the origin, unscaled)
        static Vector3[] Baked(SkinnedMeshRenderer smr)
        {
            var b = new Mesh();
            smr.BakeMesh(b, false);
            Vector3[] v = b.vertices;
            // BakeMesh(false) already carries the renderer's scale (its bones do): position and rotation only
            Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
            Object.DestroyImmediate(b);
            return v;
        }

        // The one-mesh characters (head + hair together): keep a triangle when at least two of its corners are hair -
        // on a Hair_ bone, or outside the 1x1x1 head cube - and never the eye, the lids, the screen or anything sitting
        // just on the face.
        static Mesh HairOnly(SkinnedMeshRenderer smr, out string info)
        {
            Mesh src = smr.sharedMesh;
            Vector3[] v = Baked(smr);
            BoneWeight[] bw = src.boneWeights;
            Transform[] bones = smr.bones;
            Vector3 face = Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, face);
            var hair = new bool[v.Length];
            int nh = 0;
            for (int i = 0; i < v.Length; i++)
            {
                string bn = bones[bw[i].boneIndex0] != null ? bones[bw[i].boneIndex0].name : "";
                bool faceBone = bn == "Eye" || bn.StartsWith("Lid") || bn.StartsWith("Shutter");
                if (faceBone) continue;
                bool hairBone = bn.StartsWith("Hair_");
                Vector3 p = v[i];
                float box = Mathf.Max(Mathf.Abs(p.x), Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(p.z)));
                bool outside = box > 0.535f;
                float f = Vector3.Dot(p, face), s = Mathf.Abs(Vector3.Dot(p, side));
                // the face and what is fixed on it (eye rims, a screen frame): out to the face's own edges
                bool onFace = f > 0.45f && f < 1.1f && s < 0.75f && Mathf.Abs(p.y) < 0.75f;
                // and a clear window in front of the eye, whatever the bone (a strap, a scope, bangs): the totem's eye shows
                if (f > 0.45f && f < 1.1f && s < 0.58f && p.y > -0.58f && p.y < 0.95f) continue;
                if (hairBone || (outside && !onFace)) { hair[i] = true; nh++; }
            }
            Mesh m = CopyMesh(src);
            m.subMeshCount = 1;
            var kept = new List<int>();
            int[] tris = src.GetTriangles(0);   // sub-mesh 0 only (Nova's sub-mesh 1 is its screen face)
            for (int i = 0; i < tris.Length; i += 3)
            {
                int c = (hair[tris[i]] ? 1 : 0) + (hair[tris[i + 1]] ? 1 : 0) + (hair[tris[i + 2]] ? 1 : 0);
                if (c >= 2) { kept.Add(tris[i]); kept.Add(tris[i + 1]); kept.Add(tris[i + 2]); }
            }
            m.SetTriangles(kept, 0);
            m.RecalculateBounds();
            info = nh + " hair verts";
            return m;
        }

        static Mesh CopyMesh(Mesh src)
        {
            var m = Object.Instantiate(src);
            return m;
        }

        // Overwrites the asset in place when it exists (same GUID: prefabs keep their link).
        static Mesh SaveInPlace(Mesh mesh, string path)
        {
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, old);
            old.name = mesh.name;
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(mesh);
            return old;
        }

        // The totem's cube edge in its parent's space (the characters' head block is 1).
        static float TotemSize(GameObject totem)
        {
            var mf = totem.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return 1f;
            float s = mf.sharedMesh.bounds.size.y * totem.transform.localScale.y;
            return s > 0.6f && s < 1.6f ? s : 1f;
        }

        // Every Hair_NN_k / LockNN_k bone, chain roots first, then their children (so a parent always comes first).
        static void CollectBones(Transform root, TotemHair th)
        {
            var list = new List<(Transform t, int d)>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                int d = -1;
                if (n.StartsWith("Hair_")) { int u = n.LastIndexOf('_'); if (int.TryParse(n.Substring(u + 1), out int k)) d = k - 1; }
                else if (n.StartsWith("Lock")) { int u = n.LastIndexOf('_'); if (int.TryParse(n.Substring(u + 1), out int k)) d = k; }
                if (d >= 0) list.Add((t, d));
            }
            list.Sort((a, b) => a.d.CompareTo(b.d));
            th.bones = new Transform[list.Count];
            th.depth = new int[list.Count];
            for (int i = 0; i < list.Count; i++) { th.bones[i] = list[i].t; th.depth[i] = list[i].d; }
        }

        // ------------------------------------------------------------------ skins + shop

        static string MakeSkin(Def def, string hairPath, string shopPath)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
            CubeSkin classic = catalog != null ? catalog.skins.Find(s => s != null && s.id == "classic") : null;
            if (classic == null) return def.display + ": no classic skin to copy";
            string path = SkinDir + "/Skin_" + def.id + ".asset";
            var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(path);
            bool fresh = skin == null;
            if (fresh) { skin = ScriptableObject.CreateInstance<CubeSkin>(); AssetDatabase.CreateAsset(skin, path); }
            EditorUtility.CopySerialized(classic, skin);   // the default skin exactly: scene totem, trail, squash, burst...
            skin.name = "Skin_" + def.id;
            skin.id = def.id;
            skin.displayName = def.display;
            skin.tagline = def.tagline;
            skin.rarity = def.rarity;
            skin.price = def.price;
            skin.sceneCharacter = true;
            skin.characterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(shopPath);
            skin.attachedParticles = AssetDatabase.LoadAssetAtPath<GameObject>(hairPath);
            if (ColorUtility.TryParseHtmlString("#" + def.ui, out Color ui)) skin.uiColor = ui;
            EditorUtility.SetDirty(skin);
            return def.display + ": skin " + (fresh ? "made" : "updated") + " (" + def.id + ", " + def.price + ")";
        }

        static string AddToShop()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<SkinCatalog>(CatalogPath);
            if (catalog == null) return "no catalog";
            int added = 0;
            foreach (Def def in All)
            {
                var skin = AssetDatabase.LoadAssetAtPath<CubeSkin>(SkinDir + "/Skin_" + def.id + ".asset");
                if (skin == null) continue;
                catalog.skins.RemoveAll(s => s == null || s == skin || s.id == def.id);
                if (ShopLineup.IsBenched(def.id)) continue;   // dropped from the shop (ShopLineup.Benched)
                // among the characters after the default skin, by price
                int at = catalog.skins.Count;
                for (int i = 1; i < catalog.skins.Count; i++)
                    if (catalog.skins[i].characterPrefab != null && !catalog.skins[i].sceneCharacter && catalog.skins[i].price > skin.Price) { at = i; break; }
                catalog.skins.Insert(at, skin);
                added++;
            }
            EditorUtility.SetDirty(catalog);
            return "catalog: " + added + " totem hair skins in, " + catalog.skins.Count + " skins";
        }

        // ------------------------------------------------------------------ preview

        /// <summary>Edit-mode contact sheet: the totem and each hair totem, from the game's three-quarter view.</summary>
        public static string Sheet(string png, string only = null)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var names = new List<string> { "TotemCharacter" };
                foreach (Def d in All) names.Add("Totem" + d.src);
                if (!string.IsNullOrEmpty(only)) names = new List<string>(only.Split(','));
                var camGo = new GameObject("Cam");
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.orthographic = true;
                cam.orthographicSize = 1.6f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.12f, 0.13f, 0.17f, 1f);
                var lightGo = new GameObject("Light");
                SceneManager.MoveGameObjectToScene(lightGo, scene);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                int w = 360, h = 400;
                var sheet = new Texture2D(w * names.Count, h * 2, TextureFormat.RGB24, false);
                var rt = new RenderTexture(w, h, 24);
                for (int i = 0; i < names.Count; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShopPrefabDir + "/" + names[i] + ".prefab");
                    if (prefab == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    // preview scenes do not run skinning: draw each skinned mesh baked in its real pose instead
                    var baked = new List<Mesh>();
                    foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var bm = new Mesh();
                        smr.BakeMesh(bm, false);
                        baked.Add(bm);
                        var holder = new GameObject("Baked");
                        SceneManager.MoveGameObjectToScene(holder, scene);
                        holder.transform.SetParent(go.transform, false);
                        holder.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);   // BakeMesh(false) carries the scale
                        holder.AddComponent<MeshFilter>().sharedMesh = bm;
                        holder.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                        smr.enabled = false;
                    }
                    for (int row = 0; row < 2; row++)
                    {
                        // row 0: the game's three-quarter view from behind-above; row 1: from the front
                        Quaternion view = row == 0 ? Quaternion.Euler(35f, 45f, 0f) : Quaternion.Euler(20f, 200f, 0f);
                        cam.transform.rotation = view;
                        cam.transform.position = view * new Vector3(0f, 0f, -10f) + new Vector3(0f, 0.25f, 0f);
                        cam.targetTexture = rt;
                        cam.Render();
                        RenderTexture.active = rt;
                        sheet.ReadPixels(new Rect(0, 0, w, h), i * w, (1 - row) * h);
                        RenderTexture.active = null;
                    }
                    Object.DestroyImmediate(go);
                    foreach (Mesh bm in baked) Object.DestroyImmediate(bm);
                }
                sheet.Apply();
                File.WriteAllBytes(png, sheet.EncodeToPNG());
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(sheet);
                return png;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
