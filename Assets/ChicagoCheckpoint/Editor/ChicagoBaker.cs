#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// "Chicago" (design 18): bakes THE CITY PANORAMA (ChCity.png) - Tools > Neon Levels > Chicago > Bake panorama.
/// A procedural comic-book Chicago (ChCityPlan's map: the river's three arms from the forks, the Loop, Streeterville, the
/// lake and Navy Pier, the Willis Tower, the Hancock, Trump, Aon, Marina City, the Merchandise Mart, 333 Wacker, Wrigley,
/// Tribune, the Board of Trade, the Loop L with its trains, bascule bridges, brick walk-ups with rooftop water tanks, glass
/// and art deco towers, autumn parks and tree-lined river walks) is built in a preview scene (nothing in any open scene is
/// touched) and rendered from the viewpoint 230 m over the forks as a 360 degree CYLINDRICAL panorama: 256 narrow
/// perspective strips, 2x supersampled, ChProp in bake mode (cel bands, ink on every face edge, distance haze). Then a
/// mask pass (solid / open water), and the two are packed: rgb colour, alpha 1 solid, 0.5 water, 0 sky.
/// The mapping matches ChCommon.hlsl: ring u = bearing, screen Y -> tan(elevation) = kChT0 + Y (kChT1 - kChT0).
/// </summary>
public static class ChicagoBaker
{
    public const string TexPath = ChicagoBuilder.Root + "/Textures/ChCity.png";
    const int W = 4096, H = 1280, SS = 2, Strips = 256, Sectors = 32;
    const float T0 = -1.6f, T1 = 0.7f;
    static readonly float Ring = 2f * Mathf.PI / (T1 - T0);

    [MenuItem("Tools/Neon Levels/Chicago/Bake panorama")]
    public static void BakeMenu() => Debug.Log("[Chicago] " + Bake());

    public static string Bake()
    {
        float t0 = Time.realtimeSinceStartup;
        Shader sh = Shader.Find("ChicagoCheckpoint/Prop");
        if (sh == null) return "ChicagoCheckpoint/Prop shader not found";
        var mat = new Material(sh) { name = "ChBake (temp)" };
        mat.SetFloat("_Mode", 1f);
        mat.SetFloat("_InkPx", 2.8f);

        Scene scene = EditorSceneManager.NewPreviewScene();
        var made = new List<Object>();
        int verts = BuildCity(scene, mat, made);

        // the bake's globals
        Shader.SetGlobalVector("_ChBakeCam", new Vector4(0f, ChCityPlan.CamHeight, 0f, 0f));
        Shader.SetGlobalVector("_ChBakeSun", new Vector4(-0.62f, 0.64f, -0.46f, 0f).normalized);
        var segs = new Vector4[16];
        int n = 0;
        foreach (Vector2[] arm in ChCityPlan.Rivers)
            for (int i = 0; i + 1 < arm.Length && n < 16; i++) segs[n++] = new Vector4(arm[i].x, arm[i].y, arm[i + 1].x, arm[i + 1].y);
        Shader.SetGlobalVectorArray("_ChRiverSeg", segs);
        Shader.SetGlobalVector("_ChRiverInfo", new Vector4(n, ChCityPlan.RiverHalfWidth, ChCityPlan.ShoreX, ChCityPlan.ShoreSlope));

        int sw = W / Strips * SS, sh2 = H * SS;
        var camGo = new GameObject("ChBakeCam");
        SceneManager.MoveGameObjectToScene(camGo, scene);
        var cam = camGo.AddComponent<Camera>();
        cam.scene = scene;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.nearClipPlane = 20f;
        cam.farClipPlane = 60000f;
        var rtC = new RenderTexture(sw, sh2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var rtM = new RenderTexture(sw, sh2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var bigC = new Texture2D(W * SS, sh2, TextureFormat.RGBA32, false, false);
        var bigM = new Texture2D(W * SS, sh2, TextureFormat.RGBA32, false, true);

        float topY = H / (W / Ring);
        float tTop = T0 + topY * (T1 - T0);
        float half = Mathf.Tan(Mathf.PI / Strips);
        float nearP = cam.nearClipPlane;
        Matrix4x4 proj = Matrix4x4.Frustum(-half * nearP, half * nearP, T0 * nearP, tTop * nearP, nearP, cam.farClipPlane);
        try
        {
            for (int k = 0; k < Strips; k++)
            {
                float yaw = (k + 0.5f) * 360f / Strips;
                cam.transform.SetPositionAndRotation(new Vector3(0f, ChCityPlan.CamHeight, 0f), Quaternion.Euler(0f, yaw, 0f));
                cam.projectionMatrix = proj;
                for (int pass = 0; pass < 2; pass++)
                {
                    Shader.SetGlobalFloat("_ChBakeMask", pass);
                    RenderTexture rt = pass == 0 ? rtC : rtM;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    (pass == 0 ? bigC : bigM).ReadPixels(new Rect(0, 0, sw, sh2), k * sw, 0, false);
                    RenderTexture.active = null;
                }
                if (k % 32 == 0) EditorUtility.DisplayProgressBar("Chicago", "Baking the city panorama", k / (float)Strips);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Shader.SetGlobalFloat("_ChBakeMask", 0f);
            cam.targetTexture = null;
            EditorSceneManager.ClosePreviewScene(scene);
            foreach (Object o in made) if (o != null) Object.DestroyImmediate(o);
            Object.DestroyImmediate(mat);
        }

        // pack: 2x2 down, un-premultiplied colour, alpha = cover (water halves it)
        Color32[] cs = bigC.GetPixels32(), ms = bigM.GetPixels32();
        var outp = new Color32[W * H];
        int bw = W * SS;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f, wa = 0f;
                for (int j = 0; j < SS; j++)
                    for (int i = 0; i < SS; i++)
                    {
                        int idx = (y * SS + j) * bw + x * SS + i;
                        Color32 c = cs[idx], m = ms[idx];
                        float ca = c.a / 255f;
                        r += c.r * ca; g += c.g * ca; b += c.b * ca; a += ca;
                        wa += m.g / 255f * ca;
                    }
                float inv = a > 1e-4f ? 1f / a : 0f;
                float cover = a / (SS * SS);
                float water = a > 1e-4f ? wa / a : 0f;
                float alpha = cover * (1f - 0.5f * Mathf.Clamp01(water));
                outp[y * W + x] = new Color32((byte)Mathf.Clamp(r * inv, 0f, 255f), (byte)Mathf.Clamp(g * inv, 0f, 255f), (byte)Mathf.Clamp(b * inv, 0f, 255f), (byte)Mathf.RoundToInt(alpha * 255f));
            }
        Object.DestroyImmediate(bigC);
        Object.DestroyImmediate(bigM);
        rtC.Release(); rtM.Release();
        Object.DestroyImmediate(rtC); Object.DestroyImmediate(rtM);
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, false);
        tex.SetPixels32(outp);
        tex.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(TexPath));
        File.WriteAllBytes(TexPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(TexPath, ImportAssetOptions.ForceSynchronousImport);
        ConfigureImporter();
        return "panorama baked: " + W + "x" + H + ", " + verts + " vertices, " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s -> " + TexPath;
    }

    public static void ConfigureImporter()
    {
        var ti = AssetImporter.GetAtPath(TexPath) as TextureImporter;
        if (ti == null) return;
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = false;
        ti.mipmapEnabled = false;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.wrapModeU = TextureWrapMode.Repeat;
        ti.wrapModeV = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = 4096;
        ti.textureCompression = TextureImporterCompression.Compressed;
        foreach (string p in new[] { "iPhone", "Android" })
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = p, overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.ASTC_5x5, compressionQuality = 100 });
        ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.BC7 });
        ti.SaveAndReimport();
    }

    // =================================================================== the city

    static ChKit[] kits;
    static ChKit KitAt(Vector2 p)
    {
        float b = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
        if (b < 0f) b += 360f;
        return kits[Mathf.Clamp((int)(b / 360f * Sectors), 0, Sectors - 1)];
    }
    static ChKit KitAt(float x, float z) => KitAt(new Vector2(x, z));

    static Color C(string hex, float a = 0f) => ChKit.Hex(hex, a);
    static System.Random rng;
    static float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    static T Pick<T>(T[] a) => a[rng.Next(a.Length)];

    static readonly string[] Bricks = { "C8704A", "B35E44", "E0907A", "E8D4B0", "D4A070", "8C4E3A", "D88458", "A86A4E", "EEDCC0", "C9876A" };
    static readonly string[] Glass = { "2E4A6A", "3E6C80", "4E6E8E", "3A7A72", "5A86A8", "24364E", "6E9AB4", "41607A" };
    static readonly string[] Stone = { "E2D4B6", "D6C6A4", "C8B898", "EADFC8", "B8A888" };
    static readonly string[] Roofs = { "8C8478", "6E6C70", "9A9488", "7A7068" };
    static readonly string[] Leaves = { "E8843C", "F0A838", "F2C850", "C8582E", "D9703A", "B4502E", "8EA04A", "E89A30" };

    struct Keep { public Vector2 p; public float r; }
    static readonly List<Keep> keepOut = new List<Keep>();

    /// <summary>Builds the diorama into the preview scene. Returns its vertex count.</summary>
    static int BuildCity(Scene scene, Material mat, List<Object> made)
    {
        rng = new System.Random(1871);   // the year of the Great Fire
        kits = new ChKit[Sectors];
        for (int i = 0; i < Sectors; i++) kits[i] = new ChKit();
        var ground = new ChKit();
        ground.Face(new Vector3(-40000f, 0f, -40000f), Vector3.right, Vector3.forward, 80000f, 80000f, C("78685C"), 7f, 0f, new Vector2(-40000f, -40000f));

        keepOut.Clear();
        Landmarks();
        Bridges();
        LoopL();
        Blocks();
        RiverWalkTrees();

        int verts = 0;
        var all = new List<ChKit>(kits) { ground };
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].VertexCount == 0) continue;
            Mesh m = all[i].Build("ChCity" + i);
            made.Add(m);
            verts += m.vertexCount;
            var go = new GameObject("ChCity" + i);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        kits = null;
        return verts;
    }

    static bool Blocked(Vector2 p, float r)
    {
        foreach (Keep k in keepOut) if ((k.p - p).magnitude < k.r + r) return true;
        return false;
    }

    // ------------------------------------------------------------------ generic buildings

    static void Brick(ChKit kit, Vector2 a, Vector2 b, float h, float dist, float seed)
    {
        Color wall = C(Pick(Bricks)), roof = C(Pick(Roofs));
        kit.Box(new Vector3(a.x, 0f, a.y), new Vector3(b.x, h, b.y), wall, 1f, roof, 4f, seed);
        if (dist > 2600f) return;
        Vector2 c = (a + b) * 0.5f, s = b - a;
        // the rooftop water tank (Chicago!), a stair bulkhead, AC units
        if (rng.NextDouble() < (dist < 1400f ? 0.6 : 0.3))
        {
            Vector3 at = new Vector3(F(a.x + 5f, b.x - 5f), h, F(a.y + 5f, b.y - 5f));
            ChicagoController.WaterTank(kit, at, F(2.4f, 3.4f), seed);
        }
        if (dist < 1400f)
        {
            kit.Box(new Vector3(c.x - 2.5f, h, c.y - 2f), new Vector3(c.x + 1.5f, h + 3f, c.y + 2f), wall, 1f, roof, 4f, seed + 1f);
            int nAc = rng.Next(0, 3);
            for (int i = 0; i < nAc; i++)
            {
                float x = F(a.x + 3f, b.x - 3f), z = F(a.y + 3f, b.y - 3f);
                kit.Box(new Vector3(x - 1.4f, h, z - 1f), new Vector3(x + 1.4f, h + 1.3f, z + 1f), C("C8C8C4"), 0f, C("DADAD4"), 0f, seed + i);
            }
        }
    }

    static void GlassTower(ChKit kit, Vector2 a, Vector2 b, float h, float seed)
    {
        Color glass = C(Pick(Glass)), roof = C("6A707A");
        int tiers = rng.Next(1, 4);
        Vector2 lo = a, hi = b;
        float y = 0f;
        for (int t = 0; t < tiers; t++)
        {
            float top = t == tiers - 1 ? h : y + (h - y) * F(0.45f, 0.7f);
            kit.Box(new Vector3(lo.x, y, lo.y), new Vector3(hi.x, top, hi.y), glass, 2f, roof, 4f, seed + t);
            Vector2 inset = (hi - lo) * F(0.08f, 0.16f);
            lo += inset; hi -= inset;
            y = top;
        }
        Vector2 c = (lo + hi) * 0.5f, s = (hi - lo) * 0.35f;
        kit.Box(new Vector3(c.x - s.x, h, c.y - s.y), new Vector3(c.x + s.x, h + F(4f, 9f), c.y + s.y), C("8A8E96"), 0f, roof, 4f, seed);
        if (rng.NextDouble() < 0.25) kit.Beam(new Vector3(c.x, h, c.y), new Vector3(c.x, h + F(15f, 35f), c.y), 1.2f, C("D8DCE4"), 0f, seed);
    }

    static void DecoTower(ChKit kit, Vector2 a, Vector2 b, float h, float seed)
    {
        Color stone = C(Pick(Stone)), roof = C("9A8E7C");
        Vector2 lo = a, hi = b;
        float y = 0f;
        float[] k = { 0.6f, 0.8f, 0.92f, 1f };
        for (int t = 0; t < k.Length; t++)
        {
            float top = h * k[t];
            kit.Box(new Vector3(lo.x, y, lo.y), new Vector3(hi.x, top, hi.y), stone, 3f, roof, 4f, seed + t);
            Vector2 inset = (hi - lo) * 0.12f;
            lo += inset; hi -= inset;
            y = top;
        }
        Vector2 c = (lo + hi) * 0.5f, s = (hi - lo) * 0.5f;
        kit.Pyramid(new Vector3(c.x, h, c.y), s.x, s.y, Mathf.Max(s.x, s.y) * 1.2f, C(rng.NextDouble() < 0.5 ? "5E8C7A" : "C89A48"), 0f, seed);
    }

    static void Tree(ChKit kit, Vector2 p, float r, float seed, bool far)
    {
        float trunk = r * 0.9f;
        kit.Box(new Vector3(p.x - r * 0.12f, 0f, p.y - r * 0.12f), new Vector3(p.x + r * 0.12f, trunk, p.y + r * 0.12f), C("5A4236"), 0f, C("5A4236"), 0f, seed);
        kit.Blob(new Vector3(p.x, trunk + r * 0.8f, p.y), r, 0.85f, C(Pick(Leaves)), 6f, seed, 0f, rng, far ? 6 : 8, far ? 4 : 5);
    }

    // ------------------------------------------------------------------ the street grid, block by block

    static bool InPark(Vector2 c)
    {
        float shore = ChCityPlan.ShoreAt(c.y);
        if (c.x > shore - 520f && c.x < shore - 60f && c.y > -2300f && c.y < -200f) return true;   // Grant Park
        if (c.x > shore - 700f && c.x < shore - 60f && c.y > 3000f && c.y < 4300f) return true;     // Lincoln Park
        return false;
    }

    static void Blocks()
    {
        for (int i = -40; i <= 40; i++)
            for (int j = -40; j <= 40; j++)
            {
                float x0 = i * 110f + 10f, z0 = j * 110f + 10f;
                Vector2 c = new Vector2(x0 + 45f, z0 + 45f);
                float dist = c.magnitude;
                if (dist > 4300f || dist < 60f) continue;
                if (ChCityPlan.InLake(c, -70f)) continue;
                if (InPark(c)) { ParkBlock(x0, z0, dist); continue; }
                bool loop = c.x > 80f && c.x < 1600f && c.y > -2000f && c.y < -60f;
                bool streeter = c.x > 700f && c.y > 100f && c.y < 2300f;
                bool riverNorth = !streeter && c.x > -150f && c.x < 700f && c.y > 60f && c.y < 1800f;
                bool towers = loop || streeter;
                if (!towers && dist < 3000f && rng.NextDouble() < 0.05) { ParkBlock(x0, z0, dist); continue; }
                // lots: towers take a whole or half block, walk-ups quarters or sixths
                int nx, nz;
                double r = rng.NextDouble();
                if (dist > 2600f) { nx = 1; nz = r < 0.5 ? 1 : 2; }
                else if (towers) { nx = r < 0.5 ? 1 : 2; nz = 1; }
                else { nx = 2; nz = r < 0.5 ? 2 : 3; }
                float lw = 90f / nx, ld = 90f / nz;
                for (int a = 0; a < nx; a++)
                    for (int b = 0; b < nz; b++)
                    {
                        Vector2 lo = new Vector2(x0 + a * lw, z0 + b * ld), hi = lo + new Vector2(lw, ld);
                        Vector2 lc = (lo + hi) * 0.5f;
                        float halfDiag = new Vector2(lw, ld).magnitude * 0.5f;
                        if (ChCityPlan.RiverDistance(lc) < ChCityPlan.RiverHalfWidth + 10f + halfDiag * 0.8f) { RiverLotTrees(lo, hi); continue; }
                        if (ChCityPlan.InLake(lc, -75f)) continue;
                        if (Blocked(lc, halfDiag)) continue;
                        float ld2 = lc.magnitude;
                        float hMax = ld2 < 900f ? 18f + ld2 * 0.14f : 9999f;
                        // a narrow gap between neighbours on the same block
                        Vector2 g = new Vector2(nx > 1 ? 1.2f : 0f, nz > 1 ? 1.2f : 0f);
                        Vector2 la = lo + g, lb = hi - g;
                        ChKit kit = KitAt(lc);
                        double t = rng.NextDouble();
                        float seed = (float)rng.NextDouble() * 50f;
                        if (towers)
                        {
                            if (t < 0.48) GlassTower(kit, la, lb, Mathf.Min(hMax, F(70f, loop ? 230f : 250f)), seed);
                            else if (t < 0.72) DecoTower(kit, la, lb, Mathf.Min(hMax, F(80f, 180f)), seed);
                            else Brick(kit, la, lb, Mathf.Min(hMax, F(20f, 60f)), ld2, seed);
                        }
                        else if (riverNorth)
                        {
                            if (t < 0.2) GlassTower(kit, la, lb, Mathf.Min(hMax, F(60f, 150f)), seed);
                            else if (t < 0.28) DecoTower(kit, la, lb, Mathf.Min(hMax, F(60f, 120f)), seed);
                            else Brick(kit, la, lb, Mathf.Min(hMax, F(15f, 55f)), ld2, seed);
                        }
                        else
                        {
                            bool nearRiver = ChCityPlan.RiverDistance(lc) < 700f;
                            if (t < (nearRiver ? 0.12 : 0.05) && ld2 < 3200f) GlassTower(kit, la, lb, Mathf.Min(hMax, F(50f, 130f)), seed);
                            else Brick(kit, la, lb, Mathf.Min(hMax, F(12f, 45f)), ld2, seed);
                        }
                    }
                // street trees along some blocks near the viewpoint (autumn)
                if (dist < 1500f && !towers && rng.NextDouble() < 0.4) StreetTrees(x0, z0);
            }
    }

    static void RiverLotTrees(Vector2 lo, Vector2 hi)
    {
        if (((lo + hi) * 0.5f).magnitude > 2600f) return;
        for (float x = lo.x + 6f; x < hi.x - 4f; x += F(12f, 17f))
            for (float z = lo.y + 6f; z < hi.y - 4f; z += F(12f, 17f))
            {
                Vector2 p = new Vector2(x + F(-3f, 3f), z + F(-3f, 3f));
                if (ChCityPlan.RiverDistance(p) < ChCityPlan.RiverHalfWidth + 12f || ChCityPlan.InLake(p, -30f)) continue;
                if (rng.NextDouble() < 0.7) Tree(KitAt(p), p, F(3.6f, 5.2f), x + z, false);
            }
    }

    static void StreetTrees(float x0, float z0)
    {
        for (int side = 0; side < 4; side++)
            for (float s = 6f; s < 90f; s += F(12f, 16f))
            {
                Vector2 p = side == 0 ? new Vector2(x0 + s, z0 - 4f) : side == 1 ? new Vector2(x0 + s, z0 + 94f)
                          : side == 2 ? new Vector2(x0 - 4f, z0 + s) : new Vector2(x0 + 94f, z0 + s);
                if (ChCityPlan.RiverDistance(p) < ChCityPlan.RiverHalfWidth + 6f) continue;
                Tree(KitAt(p), p, F(3.2f, 4.4f), s, false);
            }
    }

    static void ParkBlock(float x0, float z0, float dist)
    {
        Vector2 c = new Vector2(x0 + 45f, z0 + 45f);
        ChKit kit = KitAt(c);
        kit.Box(new Vector3(x0, 0f, z0), new Vector3(x0 + 90f, 0.6f, z0 + 90f), C("B8A890"), 3f, C("7CA85A"), 12f, x0);
        // a path across
        kit.Face(new Vector3(x0, 0.65f, z0 + 42f), Vector3.right, Vector3.forward, 90f, 6f, C("DCCCAE"), 0f, x0);
        bool far = dist > 1600f;
        float step = far ? 26f : 17f;
        for (float x = x0 + 8f; x < x0 + 86f; x += step)
            for (float z = z0 + 8f; z < z0 + 86f; z += step)
            {
                Vector2 p = new Vector2(x + F(-4f, 4f), z + F(-4f, 4f));
                if (Mathf.Abs(p.y - (z0 + 45f)) < 6f) continue;
                if (ChCityPlan.InLake(p, -40f)) continue;
                Tree(kit, p, far ? F(7f, 10f) : F(4.5f, 6.5f), x + z, far);
            }
    }

    static void RiverWalkTrees()
    {
        foreach (Vector2[] arm in ChCityPlan.Rivers)
            for (int i = 0; i + 1 < arm.Length; i++)
            {
                Vector2 a = arm[i], b = arm[i + 1], d = (b - a).normalized, nrm = new Vector2(-d.y, d.x);
                float len = (b - a).magnitude;
                for (float s = 0f; s < len; s += F(14f, 20f))
                {
                    Vector2 c = a + d * s;
                    if (c.magnitude > 2400f || c.magnitude < 120f) continue;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector2 p = c + nrm * side * (ChCityPlan.RiverHalfWidth + F(9f, 12f));
                        if (ChCityPlan.InLake(p, -30f) || ChCityPlan.RiverDistance(p) < ChCityPlan.RiverHalfWidth + 6f) continue;
                        Tree(KitAt(p), p, F(3.6f, 5f), s, false);
                    }
                }
            }
    }

    // ------------------------------------------------------------------ bridges over the river, the Loop L

    static float MainStemY(float x)
    {
        Vector2[] arm = ChCityPlan.Rivers[0];
        for (int i = 0; i + 1 < arm.Length; i++)
            if (x >= arm[i].x && x <= arm[i + 1].x) return Mathf.Lerp(arm[i].y, arm[i + 1].y, (x - arm[i].x) / (arm[i + 1].x - arm[i].x));
        return 0f;
    }

    static float BranchX(int armIndex, float y)
    {
        Vector2[] arm = ChCityPlan.Rivers[armIndex];
        for (int i = 0; i + 1 < arm.Length; i++)
        {
            float ya = arm[i].y, yb = arm[i + 1].y;
            if ((y - ya) * (y - yb) <= 0f && Mathf.Abs(yb - ya) > 1e-3f) return Mathf.Lerp(arm[i].x, arm[i + 1].x, (y - ya) / (yb - ya));
        }
        return float.NaN;
    }

    static void Bridge(Vector2 c, bool alongX)
    {
        ChKit kit = KitAt(c);
        float half = ChCityPlan.RiverHalfWidth + 14f;
        Color road = C("5A5E68"), steel = C(rng.NextDouble() < 0.5 ? "3E5A54" : "4A5668"), house = C("E2D4B6");
        Vector3 lo = alongX ? new Vector3(c.x - 10f, 6f, c.y - half) : new Vector3(c.x - half, 6f, c.y - 10f);
        Vector3 hi = alongX ? new Vector3(c.x + 10f, 8f, c.y + half) : new Vector3(c.x + half, 8f, c.y + 10f);
        kit.Box(lo, hi, steel, 10f, road, 4f, c.x);
        // the trusses along both sides, and a bridge house at each corner
        for (int s = -1; s <= 1; s += 2)
        {
            if (alongX) kit.Box(new Vector3(c.x + s * 10f - 0.8f, 8f, c.y - half + 4f), new Vector3(c.x + s * 10f + 0.8f, 13f, c.y + half - 4f), steel, 10f, steel, 0f, c.y);
            else kit.Box(new Vector3(c.x - half + 4f, 8f, c.y + s * 10f - 0.8f), new Vector3(c.x + half - 4f, 13f, c.y + s * 10f + 0.8f), steel, 10f, steel, 0f, c.x);
            for (int e = -1; e <= 1; e += 2)
            {
                Vector2 hp = alongX ? new Vector2(c.x + s * 14f, c.y + e * (half - 2f)) : new Vector2(c.x + e * (half - 2f), c.y + s * 14f);
                kit.Box(new Vector3(hp.x - 3f, 0f, hp.y - 3f), new Vector3(hp.x + 3f, 12f, hp.y + 3f), house, 3f, C("5E8C7A"), 4f, hp.x);
            }
        }
    }

    static void Bridges()
    {
        for (int k = 1; k <= 21; k++)
        {
            float x = k * 110f;
            if (x > ChCityPlan.ShoreX - 80f) break;
            if (k % 2 == 0 || x < 800f) Bridge(new Vector2(x, MainStemY(x)), true);
        }
        for (int k = 1; k <= 30; k++)
        {
            float y = k * 110f;
            float bx = BranchX(1, y);
            if (!float.IsNaN(bx) && (k % 2 == 1 || y < 800f)) Bridge(new Vector2(bx, y), false);
            float sy = -k * 110f;
            float sx = BranchX(2, sy);
            if (!float.IsNaN(sx) && (k % 2 == 1 || sy > -800f)) Bridge(new Vector2(sx, sy), false);
        }
    }

    static void LoopL()
    {
        // the elevated Loop: Lake / Wabash / Van Buren / Wells (here x 330..990, y -1210..-330), with its trains
        Vector2[] corners = { new Vector2(330f, -330f), new Vector2(990f, -330f), new Vector2(990f, -1210f), new Vector2(330f, -1210f) };
        Color green = C("3E6B5A"), deck = C("4A4A50"), car = C("C4C8CE");
        for (int s = 0; s < 4; s++)
        {
            Vector2 a = corners[s], b = corners[(s + 1) % 4];
            Vector2 d = (b - a).normalized;
            float len = (b - a).magnitude;
            Vector2 n = new Vector2(-d.y, d.x);
            for (float t = 0f; t < len; t += 40f)
            {
                Vector2 p0 = a + d * t, p1 = a + d * Mathf.Min(t + 40f, len);
                Vector2 mid = (p0 + p1) * 0.5f;
                ChKit kit = KitAt(mid);
                Vector2 lo = Vector2.Min(p0, p1) - new Vector2(Mathf.Abs(n.x), Mathf.Abs(n.y)) * 4f;
                Vector2 hi = Vector2.Max(p0, p1) + new Vector2(Mathf.Abs(n.x), Mathf.Abs(n.y)) * 4f;
                kit.Box(new Vector3(lo.x, 8f, lo.y), new Vector3(hi.x, 10.5f, hi.y), green, 10f, deck, 4f, t);
                kit.Box(new Vector3(p0.x - 0.8f, 0f, p0.y - 0.8f), new Vector3(p0.x + 0.8f, 8f, p0.y + 0.8f), green, 0f, green, 0f, t);
            }
            // a train on most sides: six silver cars with a dark window band
            if (s != 3)
            {
                float start = F(60f, len - 160f);
                for (int c = 0; c < 6; c++)
                {
                    Vector2 p = a + d * (start + c * 15.5f);
                    Vector2 q = p + d * 14.5f;
                    Vector2 lo = Vector2.Min(p, q) - new Vector2(Mathf.Abs(n.x), Mathf.Abs(n.y)) * 1.6f;
                    Vector2 hi = Vector2.Max(p, q) + new Vector2(Mathf.Abs(n.x), Mathf.Abs(n.y)) * 1.6f;
                    ChKit kit = KitAt(p);
                    kit.Box(new Vector3(lo.x, 10.5f, lo.y), new Vector3(hi.x, 14f, hi.y), car, 2f, C("B8BCC4"), 4f, c);
                }
            }
        }
    }

    // ------------------------------------------------------------------ landmarks

    static void Keepout(Vector2 p, float r) => keepOut.Add(new Keep { p = p, r = r });

    static Vector2[] Rect(Vector2 c, float hx, float hz) => new[] { c + new Vector2(-hx, hz), c + new Vector2(hx, hz), c + new Vector2(hx, -hz), c + new Vector2(-hx, -hz) };

    static void Landmarks()
    {
        // ---- the Willis Tower: nine black tubes stepping up to 442 m, two white antennas
        {
            Vector2 w = ChCityPlan.Willis;
            ChKit kit = KitAt(w);
            float[,] hgt = { { 205f, 368f, 205f }, { 368f, 442f, 270f }, { 270f, 442f, 368f } };   // [row south->north, col west->east]
            const float tube = 23f;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    Vector2 lo = w + new Vector2((c - 1.5f) * tube, (r - 1.5f) * tube);
                    kit.Box(new Vector3(lo.x, 0f, lo.y), new Vector3(lo.x + tube, hgt[r, c], lo.y + tube), C("2A2E38"), 2f, C("3A3E48"), 4f, r * 3 + c);
                }
            kit.Beam(new Vector3(w.x - 5f, 442f, w.y + 6f), new Vector3(w.x - 5f, 527f, w.y + 6f), 2.2f, C("F0F0F2"), 0f, 1f);
            kit.Beam(new Vector3(w.x + 5f, 442f, w.y + 6f), new Vector3(w.x + 5f, 520f, w.y + 6f), 2.2f, C("F0F0F2"), 0f, 2f);
            Keepout(w, 70f);
        }
        // ---- the John Hancock Center: a tapering dark tower with the great X braces, two antennas
        {
            Vector2 h = ChCityPlan.Hancock;
            ChKit kit = KitAt(h);
            float H = 344f, hx = 38f, hz = 25f, tx = 24f, tz = 15f;
            Color dark = C("2C3240");
            Vector3 o = new Vector3(h.x, 0f, h.y);
            kit.Taper(o + new Vector3(-hx, 0, -hz), o + new Vector3(hx, 0, -hz), o + new Vector3(-tx, H, -tz), o + new Vector3(tx, H, -tz), dark, 8f, 1f);
            kit.Taper(o + new Vector3(hx, 0, hz), o + new Vector3(-hx, 0, hz), o + new Vector3(tx, H, tz), o + new Vector3(-tx, H, tz), dark, 8f, 2f);
            kit.Taper(o + new Vector3(-hx, 0, hz), o + new Vector3(-hx, 0, -hz), o + new Vector3(-tx, H, tz), o + new Vector3(-tx, H, -tz), dark, 8f, 3f);
            kit.Taper(o + new Vector3(hx, 0, -hz), o + new Vector3(hx, 0, hz), o + new Vector3(tx, H, -tz), o + new Vector3(tx, H, tz), dark, 8f, 4f);
            kit.Box(o + new Vector3(-tx, H, -tz), o + new Vector3(tx, H + 8f, tz), C("1E222C"), 0f, C("3A3E48"), 4f, 5f);
            kit.Beam(o + new Vector3(-8f, H + 8f, 0f), o + new Vector3(-8f, H + 108f, 0f), 2.4f, C("E8E8EC"), 0f, 6f);
            kit.Beam(o + new Vector3(8f, H + 8f, 0f), o + new Vector3(8f, H + 104f, 0f), 2.4f, C("E8E8EC"), 0f, 7f);
            Keepout(h, 80f);
        }
        // ---- Trump International: stepped silver-blue glass and a spire
        {
            Vector2 t = ChCityPlan.Trump;
            ChKit kit = KitAt(t);
            Color glass = C("8EAAC4"), roof = C("B8C4D0");
            float[] hx = { 32f, 26f, 19f, 13f }, hz = { 22f, 19f, 16f, 11f }, top = { 115f, 230f, 340f, 362f };
            float y = 0f;
            for (int i = 0; i < 4; i++) { kit.Box(new Vector3(t.x - hx[i], y, t.y - hz[i]), new Vector3(t.x + hx[i], top[i], t.y + hz[i]), glass, 2f, roof, 4f, i); y = top[i]; }
            kit.Beam(new Vector3(t.x, 362f, t.y), new Vector3(t.x, 423f, t.y), 2.4f, C("D8DCE4"), 0f, 9f);
            Keepout(t, 55f);
        }
        // ---- Aon Center: a white marble slab with full-height piers
        {
            Vector2 a = ChCityPlan.Aon;
            KitAt(a).Box(new Vector3(a.x - 29f, 0f, a.y - 29f), new Vector3(a.x + 29f, 346f, a.y + 29f), C("F0EEE6"), 3f, C("C8C8C4"), 4f, 3f);
            Keepout(a, 60f);
        }
        // ---- Marina City: the twin corncobs on the river
        {
            Vector2 m = ChCityPlan.MarinaCity;
            ChKit kit = KitAt(m);
            kit.Box(new Vector3(m.x - 46f, 0f, m.y - 22f), new Vector3(m.x + 46f, 12f, m.y + 22f), C("D8D0C0"), 3f, C("9A9488"), 4f, 1f);
            foreach (float s in new[] { -24f, 24f })
                kit.Cylinder(new Vector3(m.x + s, 12f, m.y), 17f, 167f, 16, C("EEE8DC", 6.7f / 20f), 9f, s, -1f, C("9A9488"), 4f);
            Keepout(m, 60f);
        }
        // ---- the Merchandise Mart: a huge limestone block with a central tower
        {
            Vector2 m = ChCityPlan.MerchMart;
            ChKit kit = KitAt(m);
            kit.Box(new Vector3(m.x - 70f, 0f, m.y - 45f), new Vector3(m.x + 70f, 88f, m.y + 45f), C("B89870"), 3f, C("8C8478"), 4f, 11f);
            kit.Box(new Vector3(m.x - 20f, 92f, m.y - 15f), new Vector3(m.x + 20f, 112f, m.y + 15f), C("B89870"), 3f, C("8C8478"), 4f, 12f);
            Keepout(m, 88f);
        }
        // ---- 333 Wacker: the curved green glass facing the river bend
        {
            Vector2 w = ChCityPlan.Wacker333;
            var pts = new List<Vector2>();
            Vector2 centre = w + new Vector2(45f, -45f);
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(270f, 360f, i / 8f) * Mathf.Deg2Rad;   // from west round to north
                pts.Add(centre + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 80f);
            }
            pts.Add(centre);   // the back corner (clockwise: west -> north along the curve, then back)
            KitAt(w).Prism(pts.ToArray(), 0f, 149f, C("6AA89A"), 2f, C("7A8A88"), 4f, 13f);
            Keepout(w, 70f);
        }
        // ---- the Wrigley Building: white terracotta and its clock tower
        {
            Vector2 w = ChCityPlan.Wrigley;
            ChKit kit = KitAt(w);
            Color white = C("F6F0E4"), roof = C("A8A498");
            kit.Box(new Vector3(w.x - 28f, 0f, w.y - 18f), new Vector3(w.x + 28f, 68f, w.y + 18f), white, 3f, roof, 4f, 14f);
            kit.Box(new Vector3(w.x - 9f, 68f, w.y - 9f), new Vector3(w.x + 9f, 108f, w.y + 9f), white, 3f, roof, 4f, 15f);
            kit.Box(new Vector3(w.x - 7f, 108f, w.y - 7f), new Vector3(w.x + 7f, 120f, w.y + 7f), white, 3f, roof, 4f, 16f);
            kit.Cylinder(new Vector3(w.x, 120f, w.y), 5.5f, 8f, 10, white, 3f, 17f, -1f, white, -1f);
            kit.Cone(new Vector3(w.x, 128f, w.y), 6f, 9f, 10, C("C8B888"), 0f, 18f);
            Keepout(w, 45f);
        }
        // ---- the Tribune Tower: a gothic crown with pinnacles
        {
            Vector2 t = ChCityPlan.Tribune;
            ChKit kit = KitAt(t);
            Color stone = C("D4C8AC"), roof = C("9A8E7C");
            kit.Box(new Vector3(t.x - 20f, 0f, t.y - 18f), new Vector3(t.x + 20f, 100f, t.y + 18f), stone, 3f, roof, 4f, 19f);
            kit.Box(new Vector3(t.x - 12f, 100f, t.y - 12f), new Vector3(t.x + 12f, 128f, t.y + 12f), stone, 3f, roof, 4f, 20f);
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -12f : 12f, sz = (i & 2) == 0 ? -12f : 12f;
                kit.Cone(new Vector3(t.x + sx, 128f, t.y + sz), 2.6f, 14f, 6, stone, 0f, 21f + i);
                kit.Beam(new Vector3(t.x + sx * 1.6f, 100f, t.y + sz * 1.5f), new Vector3(t.x + sx, 122f, t.y + sz), 1.6f, stone, 0f, 25f);
            }
            Keepout(t, 40f);
        }
        // ---- the Chicago Board of Trade: art deco, a pyramid roof
        {
            Vector2 b = ChCityPlan.BoardOfTrade;
            ChKit kit = KitAt(b);
            Color stone = C("C8BCA0"), roof = C("9A8E7C");
            kit.Box(new Vector3(b.x - 25f, 0f, b.y - 25f), new Vector3(b.x + 25f, 120f, b.y + 25f), stone, 3f, roof, 4f, 26f);
            kit.Box(new Vector3(b.x - 15f, 120f, b.y - 15f), new Vector3(b.x + 15f, 165f, b.y + 15f), stone, 3f, roof, 4f, 27f);
            kit.Pyramid(new Vector3(b.x, 165f, b.y), 15f, 15f, 14f, C("5E8C7A"), 0f, 28f);
            kit.Box(new Vector3(b.x - 1.5f, 179f, b.y - 1.5f), new Vector3(b.x + 1.5f, 186f, b.y + 1.5f), C("8A7A5A"), 0f, C("8A7A5A"), 0f, 29f);
            Keepout(b, 45f);
        }
        // ---- the Carbide & Carbon Building: dark green with a gold crown (a comic accent by the river)
        {
            Vector2 cc = new Vector2(640f, -300f);
            ChKit kit = KitAt(cc);
            kit.Box(new Vector3(cc.x - 15f, 0f, cc.y - 15f), new Vector3(cc.x + 15f, 120f, cc.y + 15f), C("2E4A3E"), 3f, C("C8A848"), 4f, 30f);
            kit.Box(new Vector3(cc.x - 9f, 120f, cc.y - 9f), new Vector3(cc.x + 9f, 140f, cc.y + 9f), C("2E4A3E"), 3f, C("C8A848"), 4f, 31f);
            kit.Pyramid(new Vector3(cc.x, 140f, cc.y), 9f, 9f, 12f, C("D8B048"), 0f, 32f);
            Keepout(cc, 30f);
        }
        // ---- Navy Pier and its Ferris wheel
        {
            float sx = ChCityPlan.ShoreAt(ChCityPlan.NavyPierRoot.y) - 30f;
            float z = ChCityPlan.NavyPierRoot.y;
            float L = ChCityPlan.NavyPierLength;
            for (float x = sx; x < sx + L; x += 150f)
            {
                ChKit kit = KitAt(x + 75f, z);
                kit.Box(new Vector3(x, 0f, z - 45f), new Vector3(Mathf.Min(x + 150f, sx + L), 9f, z + 45f), C("D8A078"), 1f, C("B8B0A0"), 4f, x);
            }
            ChKit endKit = KitAt(sx + L, z);
            endKit.Cylinder(new Vector3(sx + L - 30f, 9f, z), 38f, 18f, 16, C("EEE2CC"), 3f, 1f, -1f, C("EEE2CC"), -1f);
            endKit.Cone(new Vector3(sx + L - 30f, 27f, z), 40f, 16f, 16, C("5E9C8C"), 0f, 2f);
            // the wheel: a white rim in the north-south plane, spokes, gondolas, an A-frame
            Vector3 hub = new Vector3(sx + 190f, 9f + 66f, z + 10f);
            ChKit wk = KitAt(hub.x, hub.z);
            const int seg = 36;
            const float R = 60f;
            Color white = C("F4F0E8");
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 p0 = hub + new Vector3(Mathf.Sin(a0) * R, Mathf.Cos(a0) * R, 0f), p1 = hub + new Vector3(Mathf.Sin(a1) * R, Mathf.Cos(a1) * R, 0f);
                wk.Beam(p0, p1, 1.6f, white, 0f, i);
                if (i % 2 == 0) wk.Beam(hub, p0, 0.7f, white, 0f, i);
                Vector3 g = p0 + Vector3.down * 3f;
                Color gc = C(i % 3 == 0 ? "3AA8B8" : i % 3 == 1 ? "F2C850" : "F4F0E8");
                wk.Box(g - new Vector3(1.6f, 1.6f, 1.6f), g + new Vector3(1.6f, 1.6f, 1.6f), gc, 0f, gc, 0f, i);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                wk.Beam(hub, hub + new Vector3(-30f * s, -66f, -6f), 2f, white, 0f, 40f);
                wk.Beam(hub, hub + new Vector3(30f * s, -66f, 6f), 2f, white, 0f, 41f);
            }
            // the harbour lighthouse at the end of the breakwater
            Vector2 lh = new Vector2(ChCityPlan.ShoreAt(-80f) + 650f, -80f);
            ChKit lk = KitAt(lh);
            lk.Box(new Vector3(lh.x - 160f, 0f, lh.y - 4f), new Vector3(lh.x, 2f, lh.y + 4f), C("B8B0A0"), 3f, C("C8C0B0"), 4f, 3f);
            lk.Cylinder(new Vector3(lh.x, 2f, lh.y), 4f, 22f, 10, C("F4F0E8"), 3f, 4f, -1f, C("F4F0E8"), -1f);
            lk.Cone(new Vector3(lh.x, 24f, lh.y), 4.5f, 6f, 10, C("3E7C84"), 0f, 5f);
        }
        // ---- Buckingham Fountain in Grant Park
        {
            Vector2 b = new Vector2(ChCityPlan.ShoreAt(-1100f) - 260f, -1100f);
            ChKit kit = KitAt(b);
            kit.Cylinder(new Vector3(b.x, 0f, b.y), 42f, 1.2f, 20, C("E8C8B0"), 3f, 1f, -1f, C("6CC4C8"), 5f);
            kit.Cylinder(new Vector3(b.x, 1.2f, b.y), 16f, 4f, 16, C("E8C0A8"), 3f, 2f, -1f, C("6CC4C8"), 5f);
            kit.Cylinder(new Vector3(b.x, 5.2f, b.y), 8f, 4f, 12, C("E8C0A8"), 3f, 3f, -1f, C("6CC4C8"), 5f);
            kit.Cone(new Vector3(b.x, 9.2f, b.y), 3f, 12f, 8, C("DFF4F4"), 0f, 4f);
        }
    }
}
#endif
