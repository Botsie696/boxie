#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// "Las Vegas Grand Prix" (design 19): bakes THE STRIP PANORAMA - Tools > Neon Levels > Las Vegas > Bake panorama.
/// A procedural comic-book Las Vegas (VgCityPlan's map) is built in a preview scene (nothing in any open scene is touched):
/// the F1 street circuit round the viewpoint - its kerbs, the grid and the checkered line, barriers with sponsor boards,
/// grandstands full of fans, the pit building and the start gantry - the Sphere, the Eiffel tower and the Paris balloon,
/// the Bellagio and its fountain lake, Caesars, the High Roller, the Venetian's campanile, Wynn, Resorts World, the
/// Fontainebleau, the STRAT far north, MGM, New York New York, the Excalibur's turrets, the Luxor pyramid and Mandalay Bay
/// far south, resort towers with neon crowns, casino podiums with marquees, pools and palms, parking, the desert and the
/// mountains all round. It is rendered from 190 m over the infield as a 360 degree CYLINDRICAL panorama (256 strips, 2x
/// supersampled) three times: the day colour, the mask (solid / water / what moves there) and the night lights. Packed:
///   VgCity.png    rgb the day colour, alpha 1 solid, 0.5 water, 0 sky
///   VgLights.png  rgb the night lights (x 0.5: values to 2), alpha what moves there (0.25 track, 0.5 Sphere, 0.75 screens, 1 neon)
/// The mapping matches VgCommon.hlsl: ring u = bearing, screen Y -> tan(elevation) = kVgT0 + Y (kVgT1 - kVgT0).
/// </summary>
public static class VegasBaker
{
    public const string TexPath = VegasBuilder.Root + "/Textures/VgCity.png";
    public const string LightsPath = VegasBuilder.Root + "/Textures/VgLights.png";
    const int W = 4096, H = 1280, SS = 2, Strips = 256, Sectors = 32;
    const float T0 = -1.6f, T1 = 0.7f;
    static readonly float Ring = 2f * Mathf.PI / (T1 - T0);
    const float CityRadius = 3900f;

    [MenuItem("Tools/Neon Levels/Las Vegas/Bake panorama")]
    public static void BakeMenu() => Debug.Log("[Vegas] " + Bake());

    public static string Bake()
    {
        float t0 = Time.realtimeSinceStartup;
        Shader sh = Shader.Find("VegasCheckpoint/Prop");
        if (sh == null) return "VegasCheckpoint/Prop shader not found";
        var mat = new Material(sh) { name = "VgBake (temp)" };
        mat.SetFloat("_Mode", 1f);
        mat.SetFloat("_InkPx", 2.6f);

        Scene scene = EditorSceneManager.NewPreviewScene();
        var made = new List<Object>();
        int verts = BuildCity(scene, mat, made);

        Shader.SetGlobalVector("_VgBakeCam", new Vector4(0f, VgCityPlan.CamHeight, 0f, 0f));
        Shader.SetGlobalVector("_VgBakeSun", new Vector4(-0.7f, 0.58f, -0.42f, 0f).normalized);
        Shader.SetGlobalVector("_VgBakeTrack", new Vector4(VgCityPlan.StartS, VgCityPlan.TrackLength, VgCityPlan.StripX, CityRadius));

        int sw = W / Strips * SS, sh2 = H * SS;
        var camGo = new GameObject("VgBakeCam");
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
        var rtL = new RenderTexture(sw, sh2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var strip = new Texture2D[3];
        for (int p = 0; p < 3; p++) strip[p] = new Texture2D(sw, sh2, TextureFormat.RGBA32, false, p == 1);
        var outC = new Color32[W * H];
        var outL = new Color32[W * H];

        float topY = H / (W / Ring);
        float tTop = T0 + topY * (T1 - T0);
        float half = Mathf.Tan(Mathf.PI / Strips);
        float nearP = cam.nearClipPlane;
        Matrix4x4 proj = Matrix4x4.Frustum(-half * nearP, half * nearP, T0 * nearP, tTop * nearP, nearP, cam.farClipPlane);
        int stripW = W / Strips;
        try
        {
            for (int k = 0; k < Strips; k++)
            {
                float yaw = (k + 0.5f) * 360f / Strips;
                cam.transform.SetPositionAndRotation(new Vector3(0f, VgCityPlan.CamHeight, 0f), Quaternion.Euler(0f, yaw, 0f));
                cam.projectionMatrix = proj;
                for (int pass = 0; pass < 3; pass++)
                {
                    Shader.SetGlobalFloat("_VgBakeMask", pass);
                    RenderTexture rt = pass == 0 ? rtC : pass == 1 ? rtM : rtL;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    strip[pass].ReadPixels(new Rect(0, 0, sw, sh2), 0, 0, false);
                    RenderTexture.active = null;
                }
                Pack(strip[0].GetPixels32(), strip[1].GetPixels32(), strip[2].GetPixels32(), sw, k * stripW, stripW, outC, outL);
                if (k % 16 == 0) EditorUtility.DisplayProgressBar("Las Vegas", "Baking the Strip panorama", k / (float)Strips);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Shader.SetGlobalFloat("_VgBakeMask", 0f);
            cam.targetTexture = null;
            EditorSceneManager.ClosePreviewScene(scene);
            foreach (Object o in made) if (o != null) Object.DestroyImmediate(o);
            Object.DestroyImmediate(mat);
            foreach (var s in strip) Object.DestroyImmediate(s);
            rtC.Release(); rtM.Release(); rtL.Release();
            Object.DestroyImmediate(rtC); Object.DestroyImmediate(rtM); Object.DestroyImmediate(rtL);
        }

        Save(outC, TexPath);
        Save(outL, LightsPath);
        ConfigureImporter(TexPath);
        ConfigureImporter(LightsPath);
        return "panorama baked: " + W + "x" + H + " (day + night lights), " + verts + " vertices, " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s";
    }

    /// <summary>One strip, 2x2 down: colour un-premultiplied (alpha = cover, water halves it); lights premultiplied by cover
    /// (they add), alpha = the cover-weighted id of what moves there.</summary>
    static void Pack(Color32[] cs, Color32[] ms, Color32[] ls, int sw, int x0, int stripW, Color32[] outC, Color32[] outL)
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < stripW; x++)
            {
                float r = 0f, g = 0f, b = 0f, a = 0f, wa = 0f, ia = 0f, lr = 0f, lg = 0f, lb = 0f;
                for (int j = 0; j < SS; j++)
                    for (int i = 0; i < SS; i++)
                    {
                        int idx = (y * SS + j) * sw + x * SS + i;
                        Color32 c = cs[idx], m = ms[idx], l = ls[idx];
                        float ca = c.a / 255f;
                        r += c.r * ca; g += c.g * ca; b += c.b * ca; a += ca;
                        wa += m.g / 255f * ca;
                        ia += m.b / 255f * ca;
                        lr += l.r * ca; lg += l.g * ca; lb += l.b * ca;
                    }
                float inv = a > 1e-4f ? 1f / a : 0f;
                float cover = a / (SS * SS);
                float water = a > 1e-4f ? wa / a : 0f;
                float id = a > 1e-4f ? ia / a : 0f;
                float alpha = cover * (1f - 0.5f * Mathf.Clamp01(water));
                int o = y * W + x0 + x;
                outC[o] = new Color32((byte)Mathf.Clamp(r * inv, 0f, 255f), (byte)Mathf.Clamp(g * inv, 0f, 255f), (byte)Mathf.Clamp(b * inv, 0f, 255f), (byte)Mathf.RoundToInt(alpha * 255f));
                float q = 1f / (SS * SS);
                outL[o] = new Color32((byte)Mathf.Clamp(lr * q, 0f, 255f), (byte)Mathf.Clamp(lg * q, 0f, 255f), (byte)Mathf.Clamp(lb * q, 0f, 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(id * Mathf.Min(1f, cover * 1.5f)) * 255f));
            }
    }

    static void Save(Color32[] px, string path)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, false);
        tex.SetPixels32(px);
        tex.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
    }

    public static void ConfigureImporter(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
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

    static readonly string[] Stucco = { "F2E6D2", "E8D6B8", "F4EEE4", "E2C8A8", "D8C0A0", "F0DCC8", "EAD2C0", "F6E0D0" };
    static readonly string[] Glass = { "3E6C9A", "2E5A80", "C8A060", "9A7458", "5A8AB0", "2A4A6A", "4AA0B8", "34343E", "7A9AC0", "B88A5A" };
    static readonly string[] Roofs = { "B8B0A4", "A8A49C", "C4BCB0", "9C968C" };

    struct Keep { public Vector2 p; public float r; }
    static readonly List<Keep> keepOut = new List<Keep>();
    static float[] rayTrack;    // per half degree of bearing: how far the circuit is (the first crossing)

    static int BuildCity(Scene scene, Material mat, List<Object> made)
    {
        rng = new System.Random(1905);   // the year Las Vegas was founded
        kits = new ChKit[Sectors];
        for (int i = 0; i < Sectors; i++) kits[i] = new ChKit();
        var ground = new ChKit();
        ground.Face(new Vector3(-40000f, 0f, -40000f), Vector3.right, Vector3.forward, 80000f, 80000f, C("C8B89A"), 7f, 0f, new Vector2(-40000f, -40000f));
        var far = new ChKit();

        keepOut.Clear();
        RayTable();
        Mountains(far);
        Circuit();
        Landmarks();
        Blocks();
        StripPalms();
        Airport();

        int verts = 0;
        var all = new List<ChKit>(kits) { ground, far };
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].VertexCount == 0) continue;
            Mesh m = all[i].Build("VgCity" + i);
            made.Add(m);
            verts += m.vertexCount;
            var go = new GameObject("VgCity" + i);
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

    static void Keepout(Vector2 p, float r) => keepOut.Add(new Keep { p = p, r = r });
    static bool Blocked(Vector2 p, float r)
    {
        foreach (Keep k in keepOut) if ((k.p - p).magnitude < k.r + r) return true;
        return false;
    }

    /// <summary>For every half degree of bearing, how far away the circuit is - so nothing between the viewpoint and the
    /// track is tall enough to hide it (the race is the show).</summary>
    static void RayTable()
    {
        rayTrack = new float[720];
        for (int i = 0; i < 720; i++) rayTrack[i] = 1e9f;
        foreach (Vector2 p in VgCityPlan.Track)
        {
            float b = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
            if (b < 0f) b += 360f;
            int k = (int)(b * 2f) % 720;
            float d = p.magnitude - VgCityPlan.TrackHalfWidth - 4f;
            for (int j = -2; j <= 2; j++) { int q = (k + j + 720) % 720; rayTrack[q] = Mathf.Min(rayTrack[q], d); }
        }
    }

    /// <summary>The tallest a building at p (half size hs) may stand without hiding the track behind it; 9999 = no limit.</summary>
    static float LosLimit(Vector2 p, float hs)
    {
        float d = p.magnitude;
        float b = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
        if (b < 0f) b += 360f;
        float spread = Mathf.Atan2(hs, Mathf.Max(d, 1f)) * Mathf.Rad2Deg;
        float dt = 1e9f;
        for (float a = b - spread; a <= b + spread + 0.01f; a += 0.5f) dt = Mathf.Min(dt, rayTrack[((int)(Mathf.Repeat(a, 360f) * 2f)) % 720]);
        if (d + hs * 0.5f >= dt) return 9999f;
        return VgCityPlan.CamHeight * (1f - (d + hs) / dt) - 5f;
    }

    // ------------------------------------------------------------------ the desert's mountains
    static void Mountains(ChKit kit)
    {
        // two ridges all round: the Spring Mountains high in the west (Red Rock), Frenchman / Sunrise to the east
        for (int layer = 0; layer < 2; layer++)
        {
            float baseR = layer == 0 ? 11000f : 17000f;
            const int N = 240;
            var top = new Vector3[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float b = i * 2f * Mathf.PI / N;
                float west = Mathf.Max(0f, -Mathf.Sin(b));                       // 1 due west
                float h = (layer == 0 ? 520f : 900f) + west * (layer == 0 ? 500f : 1700f);
                h *= 0.65f + 0.35f * Mathf.PerlinNoise(i * 0.21f + layer * 9f, 0.3f) + 0.25f * Mathf.PerlinNoise(i * 0.9f, layer * 4f);
                float r = baseR + 1500f * Mathf.PerlinNoise(i * 0.13f, 2f + layer);
                top[i] = new Vector3(Mathf.Sin(b) * r, h, Mathf.Cos(b) * r);
            }
            Color rock = C(layer == 0 ? "B0745A" : "9C7868");
            for (int i = 0; i < N; i++)
            {
                Vector3 a = top[i], c = top[i + 1];
                Vector3 a0 = new Vector3(a.x, -10f, a.z) * 0.97f, c0 = new Vector3(c.x, -10f, c.z) * 0.97f;
                Vector3 inward = -new Vector3(a.x + c.x, 0f, a.z + c.z);
                kit.QuadF(a0, a, c, c0, new Vector2(0f, 0f), new Vector2(0f, a.y), new Vector2(1f, c.y), new Vector2(1f, 0f), ChKit.NoInk, rock, 19f, i, inward + Vector3.up * 0.2f);
            }
        }
    }

    // ------------------------------------------------------------------ the circuit
    static void Circuit()
    {
        List<Vector2> P = VgCityPlan.Track;
        int n = P.Count;
        float Wd = VgCityPlan.TrackHalfWidth * 2f;
        var s = new float[n + 1];
        for (int i = 1; i <= n; i++) s[i] = s[i - 1] + (P[i % n] - P[i - 1]).magnitude;
        var L = new Vector3[n + 1];
        var R = new Vector3[n + 1];
        var D = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            Vector2 a = P[(i - 1 + n) % n], b = P[(i + 1) % n];
            Vector2 d = (b - a).normalized;
            Vector2 nl = new Vector2(-d.y, d.x);
            Vector2 p = P[i % n];
            D[i] = d;
            L[i] = new Vector3(p.x + nl.x * Wd * 0.5f, 0.4f, p.y + nl.y * Wd * 0.5f);
            R[i] = new Vector3(p.x - nl.x * Wd * 0.5f, 0.4f, p.y - nl.y * Wd * 0.5f);
        }
        for (int i = 0; i < n; i++)
        {
            Vector2 mid = (P[i] + P[(i + 1) % n]) * 0.5f;
            ChKit kit = KitAt(mid);
            float kap = VgCityPlan.CurvatureAt(s[i] + 3f);
            float kerb = Mathf.Abs(kap) > 1f / 220f ? (kap > 0f ? 0.5f : 1f) : 0f;
            Color asphalt = C("424450", kerb);
            kit.QuadF(L[i], R[i], R[i + 1], L[i + 1], new Vector2(0f, s[i]), new Vector2(Wd, s[i]), new Vector2(Wd, s[i + 1]), new Vector2(0f, s[i + 1]), new Vector2(Wd, 1e5f), asphalt, 13f, 0f, Vector3.up);
            // barriers both sides: a thin concrete wall with sponsor boards (both faces)
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 e0 = side < 0f ? L[i] : R[i], e1 = side < 0f ? L[i + 1] : R[i + 1];
                Vector3 o0 = e0 + (e0 - (side < 0f ? R[i] : L[i])).normalized * 1.2f, o1 = e1 + (e1 - (side < 0f ? R[i + 1] : L[i + 1])).normalized * 1.2f;
                o0.y = o1.y = 0f;
                Vector3 h = Vector3.up * 1.8f;
                Color wall = C("C8C8C4");
                kit.QuadF(o0, o0 + h, o1 + h, o1, new Vector2(s[i], 0f), new Vector2(s[i], 1.8f), new Vector2(s[i + 1], 1.8f), new Vector2(s[i + 1], 0f), new Vector2(1e5f, 1.8f), wall, 14f, side, Vector3.Cross(o1 - o0, Vector3.up));
                kit.QuadF(o0, o0 + h, o1 + h, o1, new Vector2(s[i], 0f), new Vector2(s[i], 1.8f), new Vector2(s[i + 1], 1.8f), new Vector2(s[i + 1], 0f), new Vector2(1e5f, 1.8f), wall, 14f, side, -Vector3.Cross(o1 - o0, Vector3.up));
                // a debris fence post every 12 m
                if (i % 2 == 0) kit.Beam(o0, o0 + Vector3.up * 5.5f, 0.35f, C("3A3C44"), 0f, i);
            }
        }
        // the pit lane beside the pit straight (lighter, a dashed line), the pit wall
        {
            Vector2 a = VgCityPlan.PitLaneA, b = VgCityPlan.PitLaneB;
            Vector2 d = (b - a).normalized, nl = new Vector2(-d.y, d.x);
            float len = (b - a).magnitude, hw = 6f;
            ChKit kit = KitAt((a + b) * 0.5f);
            Vector3 A0 = V3(a + nl * hw, 0.35f), A1 = V3(a - nl * hw, 0.35f), B0 = V3(b + nl * hw, 0.35f), B1 = V3(b - nl * hw, 0.35f);
            kit.QuadF(A0, A1, B1, B0, new Vector2(0f, 0f), new Vector2(hw * 2f, 0f), new Vector2(hw * 2f, len), new Vector2(0f, len), new Vector2(hw * 2f, 1e5f), C("6E7078", 0.75f), 13f, 0f, Vector3.up);
            // the pit building: garages facing the lane (and the viewpoint), the paddock club's terrace of fans on the roof
            Vector2 pa = a + new Vector2(14f, 20f), pb = b + new Vector2(14f, -10f);
            ChKit pk = KitAt((pa + pb) * 0.5f);
            pk.Box(new Vector3(pa.x, 0f, pa.y), new Vector3(pa.x + 26f, 15f, pb.y), C("EEEEEA"), 16f, C("D8D8D4"), 15f, 3f);
            pk.Face(new Vector3(pa.x + 4f, 15.05f, pa.y + 4f), Vector3.right, Vector3.forward, 18f, pb.y - pa.y - 8f, C("A0A4AE"), 15f, 7f);
            // a giant screen on the pit roof facing the track
            Vector2 sc = new Vector2(pa.x + 2f, (pa.y + pb.y) * 0.5f);
            pk.Face(new Vector3(sc.x, 16f, sc.y + 30f), Vector3.back, Vector3.up, 60f, 18f, C("FF4C8C"), 17f, 1f);
            pk.Box(new Vector3(sc.x + 0.5f, 15f, sc.y - 30f), new Vector3(sc.x + 2f, 34f, sc.y + 30f), C("2A2A30"), 0f, C("2A2A30"), 0f, 2f);
            Keepout((pa + pb) * 0.5f, 10f);
        }
        // the start gantry over the line: two posts, a beam, the light panel (lit live by VegasController)
        {
            float st = VgCityPlan.StartS;
            Vector2 p = VgCityPlan.AtS(st, out Vector2 d);
            Vector2 nl = new Vector2(-d.y, d.x);
            float off = VgCityPlan.TrackHalfWidth + 2.5f;
            ChKit kit = KitAt(p);
            Color post = C("2C2E36");
            Vector3 pa = V3(p + nl * off, 0f), pb = V3(p - nl * off, 0f);
            kit.Beam(pa, pa + Vector3.up * 16f, 1.4f, post, 0f, 1f);
            kit.Beam(pb, pb + Vector3.up * 16f, 1.4f, post, 0f, 2f);
            kit.Beam(pa + Vector3.up * 15f, pb + Vector3.up * 15f, 1.6f, post, 0f, 3f);
            Vector3 c = V3(p, VgCityPlan.GantryHeight);
            Vector3 X = new Vector3(nl.x, 0f, nl.y) * 7f, Y = Vector3.up * 1.6f, Z = new Vector3(d.x, 0f, d.y) * 0.6f;
            kit.OBox(c, X, Y, Z, C("16161C"), 0f, 4f);
        }
        // grandstands full of fans, facing the track (and the viewpoint)
        Stand(new Vector2(380f, -1110f), new Vector2(520f, -1110f), new Vector2(0f, -1f), 34f, 22f, 1f);   // T1
        Stand(new Vector2(-340f, -1030f), new Vector2(-180f, -1030f), new Vector2(0f, -1f), 30f, 20f, 2f);  // Harmon
        Stand(new Vector2(-60f, 1640f), new Vector2(230f, 1662f), new Vector2(-0.08f, 1f), 34f, 24f, 3f);   // Sands
        Stand(new Vector2(-355f, 1300f), new Vector2(-355f, 1000f), new Vector2(-1f, 0f), 30f, 20f, 4f);    // the Strip, north
        Stand(new Vector2(-356f, 860f), new Vector2(-356f, 560f), new Vector2(-1f, 0f), 30f, 22f, 5f);      // the Strip, Caesars
        Stand(new Vector2(565f, 1320f), new Vector2(570f, 1460f), new Vector2(1f, 0f), 28f, 18f, 6f);       // round the Sphere
        Stand(new Vector2(-352f, 60f), new Vector2(-352f, -120f), new Vector2(-1f, 0f), 26f, 16f, 7f);      // the Strip, Flamingo
    }

    static Vector3 V3(Vector2 p, float y) => new Vector3(p.x, y, p.y);

    /// <summary>A grandstand: tiers of fans rising away from the track (front edge a-b, `away` = the direction it rises),
    /// a roof on posts, sponsor boards on its back.</summary>
    static void Stand(Vector2 a, Vector2 b, Vector2 away, float depth, float height, float seed)
    {
        away.Normalize();
        ChKit kit = KitAt((a + b) * 0.5f);
        float len = (b - a).magnitude;
        Vector3 f0 = V3(a, 2.5f), f1 = V3(b, 2.5f);
        Vector3 back = V3(away * depth, 0f), up = Vector3.up * height;
        float slope = new Vector2(depth, height - 2.5f).magnitude;
        kit.QuadF(f0, f0 + back + up - Vector3.up * 2.5f, f1 + back + up - Vector3.up * 2.5f, f1, new Vector2(0f, 0f), new Vector2(0f, slope), new Vector2(len, slope), new Vector2(len, 0f), new Vector2(len, slope), C("8890A0"), 15f, seed, Vector3.up - back.normalized);
        // the front wall and the back
        kit.QuadF(V3(a, 0f), f0, f1, V3(b, 0f), new Vector2(0f, 0f), new Vector2(0f, 2.5f), new Vector2(len, 2.5f), new Vector2(len, 0f), new Vector2(len, 2.5f), C("3A3E4C"), 14f, seed, -back);
        Vector3 b0 = V3(a, 0f) + back, b1 = V3(b, 0f) + back;
        kit.QuadF(b0, b0 + up, b1 + up, b1, new Vector2(0f, 0f), new Vector2(0f, height), new Vector2(len, height), new Vector2(len, 0f), new Vector2(len, height), C("D8D4CC"), 14f, seed, back);
        // the roof: a white canopy on posts
        Vector3 r0 = V3(a, height + 6f) + back * 0.35f, r1 = V3(b, height + 6f) + back * 0.35f;
        kit.QuadF(r0, r0 + back * 0.7f + Vector3.up * 2f, r1 + back * 0.7f + Vector3.up * 2f, r1, new Vector2(0f, 0f), new Vector2(0f, depth * 0.7f), new Vector2(len, depth * 0.7f), new Vector2(len, 0f), new Vector2(len, depth * 0.7f), C("F2F2EE"), 4f, seed, Vector3.up);
        for (float t = 0f; t <= len; t += 30f)
        {
            Vector3 q = Vector3.Lerp(V3(a, 0f), V3(b, 0f), t / Mathf.Max(len, 1f)) + back;
            kit.Beam(q, q + Vector3.up * (height + 8f), 0.8f, C("C8C8CC"), 0f, t);
        }
        Keepout((a + b) * 0.5f + away * depth * 0.5f, len * 0.5f);
    }

    // ------------------------------------------------------------------ landmarks
    static void Landmarks()
    {
        // ---- THE SPHERE: a ball of LED pucks on a dark plinth (the eye plays on it live)
        {
            Vector2 s = VgCityPlan.Sphere;
            ChKit kit = KitAt(s);
            float R = VgCityPlan.SphereRadius, cy = VgCityPlan.SphereCentreY;
            const int seg = 48, rings = 24;
            var pts = new Vector3[(rings + 1) * (seg + 1)];
            for (int y = 0; y <= rings; y++)
                for (int x = 0; x <= seg; x++)
                {
                    float phi = Mathf.PI * y / rings, th = 2f * Mathf.PI * x / seg;
                    pts[y * (seg + 1) + x] = new Vector3(s.x + Mathf.Sin(phi) * Mathf.Cos(th) * R, cy + Mathf.Cos(phi) * R, s.y + Mathf.Sin(phi) * Mathf.Sin(th) * R);
                }
            Vector3 cen = new Vector3(s.x, cy, s.y);
            for (int y = 0; y < rings; y++)
                for (int x = 0; x < seg; x++)
                {
                    Vector3 a = pts[y * (seg + 1) + x], b = pts[y * (seg + 1) + x + 1], c = pts[(y + 1) * (seg + 1) + x + 1], d = pts[(y + 1) * (seg + 1) + x];
                    if (a.y < 0f && c.y < 0f) continue;
                    Vector3 m = (a + b + c + d) * 0.25f;
                    kit.QuadF(a, b, c, d, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, ChKit.NoInk, C("363842"), 18f, 0f, m - cen);
                }
            kit.Cylinder(new Vector3(s.x, 0f, s.y), R * 0.82f, 8f, 32, C("2A2C34"), 0f, 1f, -1f, C("2A2C34"), 4f);
            Keepout(s, R + 20f);
        }
        // ---- PARIS: the Eiffel tower (gold lattice, sparkling at night), the hotel, the lit balloon sign
        {
            Vector2 e = VgCityPlan.Eiffel;
            ChKit kit = KitAt(e);
            float H = VgCityPlan.EiffelHeight;
            Color iron = C("8C6A48", 1f);
            // four legs curving in to the first platform, then a tapering mast
            float[] ys = { 0f, 22f, 44f, 70f, 100f, 130f, H - 12f };
            float[] hw = { 30f, 20f, 13f, 9f, 6.5f, 4.2f, 2f };
            for (int k = 0; k + 1 < ys.Length; k++)
            {
                Vector3 o = new Vector3(e.x, 0f, e.y);
                for (int side = 0; side < 4; side++)
                {
                    float a0 = side * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 1.41f, d1 = new Vector3(Mathf.Cos(a0 + Mathf.PI * 0.5f), 0f, Mathf.Sin(a0 + Mathf.PI * 0.5f)) * 1.41f;
                    Vector3 p0 = o + d0 * hw[k] + Vector3.up * ys[k], p1 = o + d1 * hw[k] + Vector3.up * ys[k];
                    Vector3 q0 = o + d0 * hw[k + 1] + Vector3.up * ys[k + 1], q1 = o + d1 * hw[k + 1] + Vector3.up * ys[k + 1];
                    float wb = (p1 - p0).magnitude, wt = (q1 - q0).magnitude, hh = ys[k + 1] - ys[k];
                    if (k == 0)
                    {
                        // the great arch between the legs: two leg panels instead of a full face
                        Vector3 m0 = Vector3.Lerp(p0, p1, 0.3f), m1 = Vector3.Lerp(p0, p1, 0.7f), n0 = Vector3.Lerp(q0, q1, 0.3f), n1 = Vector3.Lerp(q0, q1, 0.7f);
                        kit.QuadF(p0, q0, n0, m0, new Vector2(0f, 0f), new Vector2(0f, hh), new Vector2(wt * 0.3f, hh), new Vector2(wb * 0.3f, 0f), new Vector2(wb * 0.3f, hh), iron, 10f, k, (p0 + p1) * 0.5f - o);
                        kit.QuadF(m1, n1, q1, p1, new Vector2(0f, 0f), new Vector2(0f, hh), new Vector2(wt * 0.3f, hh), new Vector2(wb * 0.3f, 0f), new Vector2(wb * 0.3f, hh), iron, 10f, k, (p0 + p1) * 0.5f - o);
                    }
                    else kit.QuadF(p0, q0, q1, p1, new Vector2(0f, 0f), new Vector2(0f, hh), new Vector2(wt, hh), new Vector2(wb, 0f), new Vector2(wb, hh), iron, 10f, k, (p0 + p1) * 0.5f - o);
                }
                if (k == 1 || k == 3) kit.Box(new Vector3(e.x - hw[k + 1] * 1.5f, ys[k + 1] - 2f, e.y - hw[k + 1] * 1.5f), new Vector3(e.x + hw[k + 1] * 1.5f, ys[k + 1] + 1.5f, e.y + hw[k + 1] * 1.5f), C("A07850", 1f), 10f, C("8C6A48", 1f), 10f, k);
            }
            kit.Beam(new Vector3(e.x, H - 12f, e.y), new Vector3(e.x, H + 8f, e.y), 1.4f, C("C89A60", 1f), 10f, 9f);
            // the Paris hotel: a cream block with a mansard roof behind the tower
            Vector2 ph = e + new Vector2(150f, -60f);
            ChKit hk = KitAt(ph);
            hk.Box(new Vector3(ph.x - 70f, 0f, ph.y - 40f), new Vector3(ph.x + 70f, 26f, ph.y + 40f), C("EAD8C0"), 1f, C("9A8E80"), 4f, 11f);
            Resort3(hk, ph + new Vector2(30f, -20f), 30f, 40f, LosLimit(ph, 40f), C("EFDCC4"), 3f, 12f);
            // the balloon sign: a lit globe on a podium (pastel neon, cycling at night)
            Vector2 bl = VgCityPlan.Balloon;
            ChKit bk = KitAt(bl);
            bk.Box(new Vector3(bl.x - 14f, 0f, bl.y - 14f), new Vector3(bl.x + 14f, 12f, bl.y + 14f), C("D8C4A8"), 3f, C("9A8E80"), 4f, 13f);
            bk.Blob(new Vector3(bl.x, 34f, bl.y), 18f, 1.15f, C("FF8CC8", 0.86f), 20f, 14f, 0f, rng, 14, 9);
            bk.Cylinder(new Vector3(bl.x, 12f, bl.y), 5f, 8f, 10, C("C8A060"), 0f, 15f);
            Keepout(e, 45f);
            Keepout(ph, 70f);
            Keepout(bl, 22f);
        }
        // ---- the BELLAGIO and its fountain lake
        {
            Vector2 lk = VgCityPlan.Lake;
            Vector2 lh = VgCityPlan.LakeHalf;
            ChKit kit = KitAt(lk);
            const int seg = 40;
            Vector3 cen = new Vector3(lk.x, 0.5f, lk.y);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * 2f * Mathf.PI / seg, a1 = (i + 1) * 2f * Mathf.PI / seg;
                Vector3 p0 = cen + new Vector3(Mathf.Cos(a0) * lh.x, 0f, Mathf.Sin(a0) * lh.y), p1 = cen + new Vector3(Mathf.Cos(a1) * lh.x, 0f, Mathf.Sin(a1) * lh.y);
                kit.TriOut(cen, p0, p1, cen + Vector3.down, C("2E7A9C", 0f), 5f, 0f);
                // the balustrade round it
                kit.Beam(p0 + Vector3.up * 0.5f, p1 + Vector3.up * 0.5f, 1.2f, C("EEE6D8"), 0f, i);
            }
            Vector2 b = VgCityPlan.Bellagio;
            ChKit bk = KitAt(b);
            // a curved cream tower bowing toward the lake, the podium along its foot
            CurvedSlab(b, 34f, 150f, 155f, C("F0E2C8"), 21f, 90f, 3f, false);
            bk.Box(new Vector3(b.x - 30f, 0f, b.y - 120f), new Vector3(b.x + 40f, 28f, b.y + 120f), C("EAD8BC"), 1f, C("C87850"), 4f, 22f);
            Keepout(lk, 120f);
            Keepout(b, 150f);
        }
        // ---- CAESARS PALACE: white towers with a gold crown, columns at the front
        {
            Vector2 c = VgCityPlan.Caesars;
            ChKit kit = KitAt(c);
            kit.Box(new Vector3(c.x - 40f, 0f, c.y - 120f), new Vector3(c.x + 80f, 26f, c.y + 120f), C("F4EEE4"), 1f, C("B8B0A4"), 4f, 31f);
            kit.OBox(new Vector3(c.x - 40f, 80f, c.y + 40f), new Vector3(70f, 0f, 30f).normalized * 70f, Vector3.up * 80f, new Vector3(-30f, 0f, 70f).normalized * 16f, C("F6F2EA"), 3f, 32f);
            kit.OBox(new Vector3(c.x - 60f, 100f, c.y - 50f), new Vector3(70f, 0f, -30f).normalized * 65f, Vector3.up * 100f, new Vector3(30f, 0f, 70f).normalized * 16f, C("F6F2EA"), 3f, 33f);
            kit.Box(new Vector3(c.x - 75f, 200f, c.y - 66f), new Vector3(c.x - 45f, 206f, c.y - 34f), C("D8B060"), 20f, C("D8B060"), 4f, 34f);
            for (int i = 0; i < 9; i++) kit.Cylinder(new Vector3(c.x + 85f, 0f, c.y - 80f + i * 20f), 2.4f, 22f, 8, C("FFFFFF"), 3f, 35f + i);
            kit.Box(new Vector3(c.x + 86f, 0f, c.y + 60f), new Vector3(c.x + 92f, 46f, c.y + 72f), C("D8B060", 0.12f), 20f, C("D8B060"), 4f, 44f);   // the marquee pylon
            Keepout(c, 130f);
        }
        // ---- the HIGH ROLLER: a white rim of glowing lights, cable spokes, glass cabins, an A-frame
        {
            Vector2 h = VgCityPlan.HighRoller;
            float R = VgCityPlan.HighRollerRadius, hub = VgCityPlan.HighRollerHub;
            Vector3 c = new Vector3(h.x, hub, h.y);
            ChKit kit = KitAt(h);
            Vector3 ax = new Vector3(0.98f, 0f, -0.18f).normalized;   // in the wheel's plane: it faces the viewpoint
            Vector3 axle = Vector3.Cross(ax, Vector3.up).normalized;
            const int seg = 56;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * 2f * Mathf.PI / seg, a1 = (i + 1) * 2f * Mathf.PI / seg;
                Vector3 p0 = c + (ax * Mathf.Sin(a0) + Vector3.up * Mathf.Cos(a0)) * R, p1 = c + (ax * Mathf.Sin(a1) + Vector3.up * Mathf.Cos(a1)) * R;
                Vector3 r0 = (p0 - c).normalized * 1.8f, r1 = (p1 - c).normalized * 1.8f;
                foreach (float sd in new[] { -1f, 1f })
                    kit.QuadF(p0 - r0, p0 + r0, p1 + r1, p1 - r1, new Vector2(i * 8.3f, 0f), new Vector2(i * 8.3f, 3.6f), new Vector2(i * 8.3f + 8.3f, 3.6f), new Vector2(i * 8.3f + 8.3f, 0f), new Vector2(1e5f, 3.6f), C("F2F2F4", 0.4f), 10f, i, axle * sd);
                if (i % 2 == 0) kit.Beam(c, p0, 0.5f, C("D8DCE4"), 0f, i);
                if (i % 2 == 0)
                {
                    Vector3 g = c + (ax * Mathf.Sin(a0) + Vector3.up * Mathf.Cos(a0)) * (R + 4f);
                    kit.Blob(g, 3.4f, 0.85f, C("AFE4F4"), 0f, i, 0f, rng, 6, 4);
                }
            }
            Vector3 side = axle;
            foreach (float sd in new[] { -1f, 1f })
            {
                kit.Beam(c, new Vector3(h.x, 0f, h.y) + ax * 40f + side * sd * 10f, 3f, C("E8E8EC"), 0f, 60f);
                kit.Beam(c, new Vector3(h.x, 0f, h.y) - ax * 40f + side * sd * 10f, 3f, C("E8E8EC"), 0f, 61f);
            }
            kit.Box(new Vector3(h.x - 50f, 0f, h.y - 30f), new Vector3(h.x + 50f, 10f, h.y + 30f), C("E8DCCB"), 1f, C("A8A49C"), 4f, 62f);
            Keepout(h, 70f);
        }
        // ---- FLAMINGO: a low pink casino with a tall pink neon feather pylon
        {
            Vector2 f = VgCityPlan.Flamingo;
            ChKit kit = KitAt(f);
            kit.Box(new Vector3(f.x - 55f, 0f, f.y - 45f), new Vector3(f.x + 55f, Mathf.Max(10f, Mathf.Min(34f, LosLimit(f, 60f))), f.y + 45f), C("F4B8C8"), 1f, C("B8B0A4"), 4f, 71f);
            kit.Box(new Vector3(f.x - 70f, 0f, f.y + 30f), new Vector3(f.x - 66f, 44f, f.y + 40f), C("FF5AA0", 0.92f), 20f, C("FF5AA0", 0.92f), 20f, 72f);
            Keepout(f, 70f);
        }
        // ---- THE VENETIAN: two cream towers, the campanile, the Doge's palace front
        {
            Vector2 v = VgCityPlan.Venetian;
            ChKit kit = KitAt(v);
            kit.Box(new Vector3(v.x - 90f, 0f, v.y - 60f), new Vector3(v.x + 90f, 24f, v.y + 60f), C("F0D8C0"), 1f, C("C07850"), 4f, 81f);
            kit.OBox(new Vector3(v.x - 30f, 70f, v.y + 20f), new Vector3(1f, 0f, 0.2f).normalized * 60f, Vector3.up * 70f, new Vector3(-0.2f, 0f, 1f).normalized * 14f, C("F2DCC2"), 3f, 82f);
            kit.OBox(new Vector3(v.x + 30f, 60f, v.y - 25f), new Vector3(0.3f, 0f, 1f).normalized * 45f, Vector3.up * 60f, new Vector3(1f, 0f, -0.3f).normalized * 14f, C("EAD2B8"), 3f, 83f);
            Vector2 cp = v + new Vector2(95f, -70f);
            kit.Box(new Vector3(cp.x - 6f, 0f, cp.y - 6f), new Vector3(cp.x + 6f, 70f, cp.y + 6f), C("C8704A"), 1f, C("C8704A"), 4f, 84f);
            kit.Box(new Vector3(cp.x - 7f, 70f, cp.y - 7f), new Vector3(cp.x + 7f, 80f, cp.y + 7f), C("F2E6D2"), 3f, C("F2E6D2"), 4f, 85f);
            kit.Pyramid(new Vector3(cp.x, 80f, cp.y), 6f, 6f, 16f, C("5E8C7A"), 0f, 86f);
            kit.Box(new Vector3(cp.x - 0.6f, 96f, cp.y - 0.6f), new Vector3(cp.x + 0.6f, 101f, cp.y + 0.6f), C("D8B048", 1f), 10f, C("D8B048"), 4f, 87f);
            Keepout(v, 110f);
        }
        // ---- far north: WYNN and ENCORE (bronze curved slabs), RESORTS WORLD (red), the FONTAINEBLEAU (blue), the STRAT
        CurvedSlab(VgCityPlan.Wynn, 70f, 100f, 190f, C("9C6A48"), 91f, -20f);
        CurvedSlab(VgCityPlan.Wynn + new Vector2(150f, 120f), 60f, 90f, 180f, C("A47452"), 92f, 10f);
        {
            Vector2 r = VgCityPlan.ResortsWorld;
            ChKit kit = KitAt(r);
            kit.Box(new Vector3(r.x - 100f, 0f, r.y - 70f), new Vector3(r.x + 100f, 30f, r.y + 70f), C("E8D4C8"), 1f, C("A8A49C"), 4f, 93f);
            kit.Box(new Vector3(r.x - 60f, 30f, r.y - 18f), new Vector3(r.x - 10f, 200f, r.y + 18f), C("B8343E"), 2f, C("6A2A30"), 4f, 94f);
            kit.Box(new Vector3(r.x + 10f, 30f, r.y - 18f), new Vector3(r.x + 60f, 200f, r.y + 18f), C("B8343E"), 2f, C("6A2A30"), 4f, 95f);
            kit.Face(new Vector3(r.x + 100.5f, 32f, r.y - 60f), Vector3.forward, Vector3.up, 120f, 40f, C("FF3A6A"), 17f, 96f);   // the giant screen
            Keepout(r, 130f);
        }
        CurvedSlab(VgCityPlan.Fontainebleau, 60f, 110f, 225f, C("6A9AC8"), 97f, 15f);
        {
            Vector2 s = VgCityPlan.Strat;
            ChKit kit = KitAt(s);
            float H = VgCityPlan.StratHeight;
            kit.Box(new Vector3(s.x - 60f, 0f, s.y - 50f), new Vector3(s.x + 60f, 26f, s.y + 50f), C("EAD8C4"), 1f, C("A8A49C"), 4f, 101f);
            for (int k = 0; k < 3; k++)
            {
                float a = k * 2f * Mathf.PI / 3f;
                Vector3 leg = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 9f;
                kit.Cylinder(new Vector3(s.x, 0f, s.y) + leg, 6f, H * 0.78f, 10, C("F4F0E8"), 3f, 102f + k, 3.5f);
            }
            kit.Cylinder(new Vector3(s.x, H * 0.78f, s.y), 24f, 14f, 20, C("E8E8EC"), 2f, 105f, 30f, C("B8BCC4"), 4f);   // the pod
            kit.Cylinder(new Vector3(s.x, H * 0.78f + 14f, s.y), 30f, 12f, 20, C("4A6A8A"), 2f, 106f, 22f, C("B8BCC4"), 4f);
            kit.Cylinder(new Vector3(s.x, H * 0.78f + 26f, s.y), 14f, 8f, 16, C("F4F0E8"), 3f, 107f, 8f, C("F4F0E8"), 4f);
            kit.Beam(new Vector3(s.x, H * 0.78f + 34f, s.y), new Vector3(s.x, H + 10f, s.y), 3f, C("F4F0E8"), 0f, 108f);
            kit.Cylinder(new Vector3(s.x, H * 0.78f + 25f, s.y), 31f, 1.5f, 20, C("FF4CA0", 0.9f), 20f, 109f, -1f, default, -1f);   // the pod's neon ring
            Keepout(s, 70f);
        }
        // ---- the south end: COSMOPOLITAN, ARIA, PLANET HOLLYWOOD, MGM, NEW YORK-NEW YORK, EXCALIBUR, LUXOR, MANDALAY BAY
        {
            Vector2 c = VgCityPlan.Cosmopolitan;
            ChKit kit = KitAt(c);
            kit.Box(new Vector3(c.x - 70f, 0f, c.y - 60f), new Vector3(c.x + 70f, 30f, c.y + 60f), C("D8CCC0"), 1f, C("A8A49C"), 4f, 111f);
            kit.Box(new Vector3(c.x - 50f, 30f, c.y - 15f), new Vector3(c.x - 10f, 184f, c.y + 15f), C("2C3C52"), 2f, C("40404A"), 4f, 112f);
            kit.Box(new Vector3(c.x + 10f, 30f, c.y - 15f), new Vector3(c.x + 50f, 184f, c.y + 15f), C("2C3C52"), 2f, C("40404A"), 4f, 113f);
            kit.Face(new Vector3(c.x + 70.5f, 34f, c.y - 50f), Vector3.forward, Vector3.up, 100f, 60f, C("6A4CFF"), 17f, 114f);   // the pillar of screens
            Keepout(c, 90f);
        }
        CurvedSlab(VgCityPlan.Aria, 55f, 90f, 180f, C("5A7A98"), 121f, 30f);
        CurvedSlab(VgCityPlan.Aria + new Vector2(-170f, 90f), 45f, 70f, 150f, C("4A6A8A"), 122f, -40f);
        {
            Vector2 p = VgCityPlan.PlanetHollywood;
            ChKit kit = KitAt(p);
            kit.Box(new Vector3(p.x - 70f, 0f, p.y - 60f), new Vector3(p.x + 70f, Mathf.Max(10f, Mathf.Min(30f, LosLimit(p, 70f))), p.y + 60f), C("D8D0CC"), 1f, C("A8A49C"), 4f, 131f);
            kit.Box(new Vector3(p.x + 10f, 0f, p.y - 20f), new Vector3(p.x + 70f, 150f, p.y + 20f), C("3A3A48"), 2f, C("3A3A48"), 4f, 132f);
            kit.Face(new Vector3(p.x + 70f, 40f, p.y + 20.5f), Vector3.left, Vector3.up, 60f, 100f, C("FF6A3A"), 17f, 133f);
            kit.Face(new Vector3(p.x - 71f, 8f, p.y + 40f), Vector3.back, Vector3.up, 80f, 18f, C("3ACCFF"), 17f, 134f);
            Keepout(p, 90f);
        }
        {
            Vector2 m = VgCityPlan.MGM;
            ChKit kit = KitAt(m);
            kit.Box(new Vector3(m.x - 120f, 0f, m.y - 100f), new Vector3(m.x + 120f, 30f, m.y + 100f), C("E2E0D6"), 1f, C("A8A49C"), 4f, 141f);
            for (int k = 0; k < 4; k++)
            {
                float a = (k * 90f + 20f) * Mathf.Deg2Rad;
                Vector3 X = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 60f, Z = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * 13f;
                kit.OBox(new Vector3(m.x, 0f, m.y) + X + Vector3.up * 60f, X, Vector3.up * 60f, Z, C("3E9A70"), 2f, 142f + k);
            }
            kit.Box(new Vector3(m.x - 16f, 0f, m.y - 16f), new Vector3(m.x + 16f, 124f, m.y + 16f), C("3E9A70"), 2f, C("2E6A50"), 4f, 147f);
            Keepout(m, 140f);
        }
        {
            Vector2 ny = VgCityPlan.NewYork;
            ChKit kit = KitAt(ny);
            string[] cols = { "C8B898", "D8C8A8", "B8A888", "E0D0B0", "A89880" };
            for (int k = 0; k < 9; k++)
            {
                Vector2 o = ny + new Vector2((k % 3 - 1) * 34f, (k / 3 - 1) * 30f) + new Vector2(F(-5f, 5f), F(-5f, 5f));
                float h = F(70f, 160f);
                kit.Box(new Vector3(o.x - 12f, 0f, o.y - 12f), new Vector3(o.x + 12f, h, o.y + 12f), C(cols[k % cols.Length]), 3f, C("8C8478"), 4f, 150f + k);
                kit.Box(new Vector3(o.x - 7f, h, o.y - 7f), new Vector3(o.x + 7f, h + F(10f, 30f), o.y + 7f), C(cols[(k + 2) % cols.Length]), 3f, C("8C8478"), 4f, 160f + k);
                if (k % 3 == 0) kit.Pyramid(new Vector3(o.x, h + 20f, o.y), 7f, 7f, 18f, C("C8C8D0"), 0f, 170f + k);
            }
            // the Statue of Liberty out front, the roller coaster's red track looping round
            Vector2 lib = ny + new Vector2(80f, -60f);
            kit.Box(new Vector3(lib.x - 6f, 0f, lib.y - 6f), new Vector3(lib.x + 6f, 14f, lib.y + 6f), C("D8C8A8"), 3f, C("C8B898"), 4f, 180f);
            kit.Blob(new Vector3(lib.x, 26f, lib.y), 5f, 2.6f, C("7ABAA0"), 0f, 181f, 0f, rng, 8, 5);
            kit.Beam(new Vector3(lib.x + 3f, 34f, lib.y), new Vector3(lib.x + 5f, 46f, lib.y), 1.6f, C("7ABAA0"), 0f, 182f);
            kit.Blob(new Vector3(lib.x + 5f, 47f, lib.y), 1.6f, 1.4f, C("FFC83C", 0.1f), 20f, 183f, 0f, rng, 6, 4);
            for (int i = 0; i < 40; i++)
            {
                float a0 = i * 2f * Mathf.PI / 40f, a1 = (i + 1) * 2f * Mathf.PI / 40f;
                Vector3 p0 = new Vector3(ny.x + Mathf.Cos(a0) * 120f, 40f + 25f * Mathf.Sin(a0 * 3f), ny.y + Mathf.Sin(a0) * 90f);
                Vector3 p1 = new Vector3(ny.x + Mathf.Cos(a1) * 120f, 40f + 25f * Mathf.Sin(a1 * 3f), ny.y + Mathf.Sin(a1) * 90f);
                kit.Beam(p0, p1, 1.4f, C("D8283A"), 0f, i);
            }
            Keepout(ny, 130f);
        }
        {
            Vector2 ex = VgCityPlan.Excalibur;
            ChKit kit = KitAt(ex);
            kit.Box(new Vector3(ex.x - 60f, 0f, ex.y - 18f), new Vector3(ex.x + 60f, 90f, ex.y + 18f), C("F2EEE6"), 3f, C("C8283A"), 4f, 190f);
            kit.Box(new Vector3(ex.x - 18f, 0f, ex.y - 60f), new Vector3(ex.x + 18f, 80f, ex.y + 60f), C("F2EEE6"), 3f, C("C8283A"), 4f, 191f);
            string[] roof = { "C8283A", "2E6AC8", "F2C83C", "C8283A", "2E6AC8", "F2C83C", "C8283A", "2E6AC8" };
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector2 o = ex + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 85f;
                kit.Cylinder(new Vector3(o.x, 0f, o.y), 7f, 34f, 10, C("F2EEE6"), 3f, 192f + k);
                kit.Cone(new Vector3(o.x, 34f, o.y), 8.5f, 18f, 10, C(roof[k]), 0f, 200f + k);
            }
            Keepout(ex, 110f);
        }
        {
            Vector2 lx = VgCityPlan.Luxor;
            ChKit kit = KitAt(lx);
            float hb = VgCityPlan.LuxorHalf, H = VgCityPlan.LuxorHeight;
            Vector3 apex = new Vector3(lx.x, H, lx.y);
            Vector3[] q = { new Vector3(lx.x - hb, 0f, lx.y - hb), new Vector3(lx.x + hb, 0f, lx.y - hb), new Vector3(lx.x + hb, 0f, lx.y + hb), new Vector3(lx.x - hb, 0f, lx.y + hb) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = q[i], b = q[(i + 1) % 4];
                float slant = (apex - (a + b) * 0.5f).magnitude, w = (b - a).magnitude;
                kit.QuadF(a, apex, apex + (b - a) * 0.001f, b, new Vector2(0f, 0f), new Vector2(w * 0.5f, slant), new Vector2(w * 0.5f, slant), new Vector2(w, 0f), new Vector2(w, slant), C("2A2C3A"), 21f, i, (a + b) * 0.5f - new Vector3(lx.x, 0f, lx.y));
            }
            // the Sphinx in front
            Vector2 sp = lx + new Vector2(110f, 20f);
            kit.Box(new Vector3(sp.x - 9f, 0f, sp.y - 26f), new Vector3(sp.x + 9f, 12f, sp.y + 8f), C("D8B888"), 3f, C("C8A878"), 4f, 211f);
            kit.Box(new Vector3(sp.x - 7f, 8f, sp.y + 8f), new Vector3(sp.x + 7f, 24f, sp.y + 20f), C("D8B888"), 3f, C("C8A878"), 4f, 212f);
            Keepout(lx, 140f);
        }
        {
            Vector2 md = VgCityPlan.Mandalay;
            ChKit kit = KitAt(md);
            for (int k = 0; k < 3; k++)
            {
                float a = (k * 120f + 30f) * Mathf.Deg2Rad;
                Vector3 X = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 55f, Z = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * 12f;
                kit.OBox(new Vector3(md.x, 0f, md.y) + X + Vector3.up * 70f, X, Vector3.up * 70f, Z, C("D8A848"), 2f, 220f + k);
            }
            kit.Box(new Vector3(md.x - 14f, 0f, md.y - 14f), new Vector3(md.x + 14f, 150f, md.y + 14f), C("D8A848"), 2f, C("8A6A30"), 4f, 224f);
            Keepout(md, 120f);
        }
    }

    /// <summary>A curved slab (Wynn, Aria, Fontainebleau, Bellagio): an arc through c bulging toward the bearing rotDeg,
    /// radius R, thickness t, height h, on a podium. Outer and inner walls, end caps, a roof strip.</summary>
    static void CurvedSlab(Vector2 c, float t, float R, float h, Color glass, float seed, float rotDeg, float kind = 2f, bool podium = true)
    {
        ChKit kit = KitAt(c);
        float r0 = rotDeg * Mathf.Deg2Rad;
        Vector2 face = new Vector2(Mathf.Sin(r0), Mathf.Cos(r0));
        Vector2 O = c - face * R;
        const int N = 10;
        var outer = new Vector2[N + 1];
        var inner = new Vector2[N + 1];
        for (int i = 0; i <= N; i++)
        {
            float a = r0 + Mathf.Lerp(-0.7f, 0.7f, i / (float)N);
            Vector2 d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            outer[i] = O + d * (R + t * 0.5f);
            inner[i] = O + d * (R - t * 0.5f);
        }
        float y0 = podium ? 26f : 0f;
        if (podium) kit.Box(new Vector3(c.x - R * 0.7f, 0f, c.y - R * 0.5f), new Vector3(c.x + R * 0.7f, 26f, c.y + R * 0.5f), C(Pick(Stucco)), 1f, C(Pick(Roofs)), 4f, seed);
        float hh = h - y0;
        float pu = 0f, pi = 0f;
        for (int i = 0; i < N; i++)
        {
            Vector2 a = outer[i], b = outer[i + 1];
            float la = (b - a).magnitude;
            kit.QuadF(V3(a, y0), V3(a, h), V3(b, h), V3(b, y0), new Vector2(5000f + pu, 0f), new Vector2(5000f + pu, hh), new Vector2(5000f + pu + la, hh), new Vector2(5000f + pu + la, 0f), new Vector2(1e4f, hh), glass, kind, seed, V3((a + b) * 0.5f - O, 0f));
            pu += la;
            Vector2 e = inner[i], g = inner[i + 1];
            float li = (g - e).magnitude;
            kit.QuadF(V3(e, y0), V3(e, h), V3(g, h), V3(g, y0), new Vector2(5000f + pi, 0f), new Vector2(5000f + pi, hh), new Vector2(5000f + pi + li, hh), new Vector2(5000f + pi + li, 0f), new Vector2(1e4f, hh), glass, kind, seed + 0.5f, V3(O - (e + g) * 0.5f, 0f));
            pi += li;
            Color roof = C("6A6A72");
            kit.QuadF(V3(a, h), V3(b, h), V3(g, h), V3(e, h), new Vector2(0f, 0f), new Vector2(la, 0f), new Vector2(la, t), new Vector2(0f, t), ChKit.NoInk, roof, 4f, seed, Vector3.up);
        }
        foreach (int i in new[] { 0, N })
        {
            Vector2 a = outer[i], b = inner[i];
            Vector2 tang = i == 0 ? outer[0] - outer[1] : outer[N] - outer[N - 1];
            kit.QuadF(V3(a, y0), V3(a, h), V3(b, h), V3(b, y0), new Vector2(0f, 0f), new Vector2(0f, hh), new Vector2(t, hh), new Vector2(t, 0f), new Vector2(t, hh), glass, kind, seed + 0.7f, V3(tang, 0f));
        }
        // a lit crown band round the top
        Keepout(c, R * 0.8f);
    }

    // ------------------------------------------------------------------ generic resorts, casinos, garages, suburbs
    static void Resort3(ChKit kit, Vector2 c, float hx, float hz, float hMax, Color col, float kind, float seed)
    {
        float h = Mathf.Min(hMax, F(80f, 150f));
        if (h < 30f) return;
        kit.Box(new Vector3(c.x - hx, 26f, c.y - hz * 0.4f), new Vector3(c.x + hx, h, c.y + hz * 0.4f), col, kind, C(Pick(Roofs)), 4f, seed);
    }

    // ------------------------------------------------------------------ near detail (the user, 2026-12-04: "the closer ones
    // need to be better" - the reference: ornate crowned towers, lit globe signs, arcades, marquees, palms, screens)
    static readonly string[] Trim = { "F2D490", "F4E8D0", "E8C070", "F0C8B0" };
    static bool Near(Vector2 p) => p.magnitude < 1500f;

    /// <summary>The roof of a near building: a parapet in trim colour, a lift core, AC units, a cooling tower, sometimes a
    /// rooftop pool or a sign. core = the half size kept clear in the middle (a tower stands there).</summary>
    static void RoofGear(ChKit kit, Vector2 lo, Vector2 hi, float y, float seed, Vector2 core)
    {
        Vector2 sz = hi - lo, c = (lo + hi) * 0.5f;
        if (sz.x < 14f || sz.y < 14f) return;
        Color trim = C(Pick(Trim)), grey = C("C4C2BC"), dark = C("6A6A72");
        const float t = 0.9f, ph = 1.4f;
        kit.Box(new Vector3(lo.x, y, lo.y), new Vector3(hi.x, y + ph, lo.y + t), trim, 0f, trim, 0f, seed);
        kit.Box(new Vector3(lo.x, y, hi.y - t), new Vector3(hi.x, y + ph, hi.y), trim, 0f, trim, 0f, seed);
        kit.Box(new Vector3(lo.x, y, lo.y), new Vector3(lo.x + t, y + ph, hi.y), trim, 0f, trim, 0f, seed);
        kit.Box(new Vector3(hi.x - t, y, lo.y), new Vector3(hi.x, y + ph, hi.y), trim, 0f, trim, 0f, seed);
        Vector2 Spot(float m)
        {
            for (int k = 0; k < 8; k++)
            {
                Vector2 q = new Vector2(F(lo.x + m + 2f, hi.x - m - 2f), F(lo.y + m + 2f, hi.y - m - 2f));
                if (Mathf.Abs(q.x - c.x) > core.x + m || Mathf.Abs(q.y - c.y) > core.y + m) return q;
            }
            return new Vector2(float.NaN, 0f);
        }
        int n = Mathf.Clamp((int)(sz.x * sz.y / 500f), 2, 9);
        for (int k = 0; k < n; k++)
        {
            Vector2 q = Spot(2.5f);
            if (float.IsNaN(q.x)) continue;
            float w = F(1.6f, 3.2f), d = F(1.6f, 3.2f);
            kit.Box(new Vector3(q.x - w, y, q.y - d), new Vector3(q.x + w, y + F(1.4f, 2.6f), q.y + d), grey, 0f, C("D8D6D0"), 0f, seed + k);
        }
        {
            Vector2 q = Spot(5f);
            if (!float.IsNaN(q.x)) kit.Box(new Vector3(q.x - 5f, y, q.y - 4f), new Vector3(q.x + 5f, y + F(4f, 6f), q.y + 4f), C(Pick(Stucco)), 3f, dark, 4f, seed + 20f);   // the lift core
        }
        if (rng.NextDouble() < 0.6)
        {
            Vector2 q = Spot(3f);
            if (!float.IsNaN(q.x)) kit.Cylinder(new Vector3(q.x, y, q.y), F(2f, 3f), F(2.5f, 4f), 8, grey, 0f, seed + 30f, -1f, dark, 0f);   // a cooling tower
        }
        if (core.x <= 0f && sz.x > 40f && sz.y > 30f && rng.NextDouble() < 0.45)
        {
            // a rooftop pool with a deck and palms
            float pw = Mathf.Min(sz.x * 0.4f, 26f), pd = Mathf.Min(sz.y * 0.3f, 14f);
            Vector2 q = c + new Vector2(F(-0.15f, 0.15f) * sz.x, F(-0.15f, 0.15f) * sz.y);
            kit.Face(new Vector3(q.x - pw * 0.5f - 3f, y + 0.15f, q.y - pd * 0.5f - 3f), Vector3.right, Vector3.forward, pw + 6f, pd + 6f, C("E8D8BC"), 0f, seed);
            kit.Face(new Vector3(q.x - pw * 0.5f, y + 0.3f, q.y - pd * 0.5f), Vector3.right, Vector3.forward, pw, pd, C("3ACCE8", 1f), 5f, seed);
            for (int k = 0; k < 3; k++) Palm(kit, q + new Vector2((k - 1) * pw * 0.45f, pd * 0.5f + 4f), y, F(7f, 10f), seed + k);
        }
    }

    /// <summary>An ornate crown on a near tower (the reference's tops): setbacks with a gold cornice and a lit gold spire, a
    /// neon lantern, a gold pyramid or a ring of neon fins - within the height the race's line of sight allows (budget).</summary>
    static void Crown(ChKit kit, Vector2 p, float hx, float hz, float y, float budget, float seed)
    {
        Color gold = C("E8C070"), cream = C(Pick(Trim));
        kit.Box(new Vector3(p.x - hx - 0.8f, y - 3.2f, p.y - hz - 0.8f), new Vector3(p.x + hx + 0.8f, y - 1.2f, p.y + hz + 0.8f), gold, 3f, gold, 4f, seed);   // the cornice
        if (budget < 10f) { RoofGear(kit, new Vector2(p.x - hx, p.y - hz), new Vector2(p.x + hx, p.y + hz), y, seed, Vector2.zero); return; }
        float hue = (float)rng.NextDouble();
        int style = rng.Next(4);
        float m = Mathf.Min(hx, hz);
        if (style == 0)
        {
            float h1 = Mathf.Min(8f, budget * 0.25f), h2 = Mathf.Min(7f, budget * 0.2f);
            kit.Box(new Vector3(p.x - hx * 0.72f, y, p.y - hz * 0.72f), new Vector3(p.x + hx * 0.72f, y + h1, p.y + hz * 0.72f), cream, 3f, gold, 4f, seed + 1f);
            kit.Box(new Vector3(p.x - hx * 0.46f, y + h1, p.y - hz * 0.46f), new Vector3(p.x + hx * 0.46f, y + h1 + h2, p.y + hz * 0.46f), cream, 3f, gold, 4f, seed + 2f);
            float sh = Mathf.Min(budget - h1 - h2, 45f);
            if (sh > 4f) kit.Cone(new Vector3(p.x, y + h1 + h2, p.y), m * 0.3f, sh, 8, C("C89A50", 1f), 10f, seed + 3f);   // a gold lattice spire, sparkling
        }
        else if (style == 1)
        {
            float lh = Mathf.Min(10f, budget * 0.4f);
            kit.Box(new Vector3(p.x - hx * 0.55f, y, p.y - hz * 0.55f), new Vector3(p.x + hx * 0.55f, y + lh, p.y + hz * 0.55f), C("FF4C8C", hue), 20f, C("FF4C8C", hue), 20f, seed + 1f);
            kit.Pyramid(new Vector3(p.x, y + lh, p.y), hx * 0.62f, hz * 0.62f, Mathf.Min(10f, budget - lh), C("C89A50", 1f), 10f, seed + 2f);
            if (budget - lh > 16f) kit.Beam(new Vector3(p.x, y + lh, p.y), new Vector3(p.x, y + Mathf.Min(budget, lh + 30f), p.y), 0.8f, C("D8D8E0"), 0f, seed);
        }
        else if (style == 2)
        {
            kit.Pyramid(new Vector3(p.x, y, p.y), hx * 0.92f, hz * 0.92f, Mathf.Min(budget, 30f), C("C89A50", 1f), 10f, seed + 1f);
        }
        else
        {
            float fh = Mathf.Min(12f, budget * 0.5f);
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 6f;
                Vector2 q = p + new Vector2(Mathf.Cos(a) * hx * 0.85f, Mathf.Sin(a) * hz * 0.85f);
                kit.Box(new Vector3(q.x - 0.7f, y, q.y - 0.7f), new Vector3(q.x + 0.7f, y + fh, q.y + 0.7f), C("FF4C8C", Mathf.Repeat(hue + k * 0.03f, 1f)), 20f, C("FF4C8C", hue), 20f, seed + k);
            }
            kit.Cylinder(new Vector3(p.x, y, p.y), m * 0.45f, fh * 0.8f, 10, cream, 3f, seed + 13f, m * 0.3f, gold, 4f);
        }
    }

    /// <summary>The street front of a near casino podium (the side facing the viewpoint): a colonnade under a gold
    /// entablature, a neon porte-cochere canopy, palms along the kerb, often a lit globe sign on a pole and an LED board.</summary>
    static void DressPodium(ChKit kit, Vector2 lo, Vector2 hi, float podH, float seed)
    {
        Vector2 c = (lo + hi) * 0.5f, s = (hi - lo) * 0.5f;
        bool xSide = Mathf.Abs(c.x) / Mathf.Max(s.x, 1f) > Mathf.Abs(c.y) / Mathf.Max(s.y, 1f);
        // the front edge (A -> B along it), its outward normal N (toward the viewpoint)
        Vector3 N = xSide ? new Vector3(c.x > 0f ? -1f : 1f, 0f, 0f) : new Vector3(0f, 0f, c.y > 0f ? -1f : 1f);
        float wall = xSide ? (c.x > 0f ? lo.x : hi.x) : (c.y > 0f ? lo.y : hi.y);
        float len = xSide ? hi.y - lo.y : hi.x - lo.x;
        Vector3 along = xSide ? Vector3.forward : Vector3.right;
        Vector3 A = xSide ? new Vector3(wall, 0f, lo.y) : new Vector3(lo.x, 0f, wall);
        Color cream = C(Pick(Trim)), gold = C("E8C070");
        float colH = Mathf.Min(podH - 2f, 13f);
        if (colH > 5f && len > 30f)
        {
            for (float u = 6f; u < len - 5f; u += 7f)
                kit.Cylinder(A + along * u + N * 3f, 0.9f, colH, 6, cream, 3f, seed + u, -1f, cream, 4f);
            Vector3 e0 = A + along * 3f + N * 1f, e1 = A + along * (len - 3f) + N * 4.6f;
            kit.Box(Vector3.Min(e0, e1) + Vector3.up * colH, Vector3.Max(e0, e1) + Vector3.up * (colH + 1.8f), gold, 3f, gold, 4f, seed);
        }
        // the canopy: a neon fascia
        {
            Vector3 m = A + along * len * F(0.3f, 0.7f) + N * 8f;
            float hw = Mathf.Min(16f, len * 0.3f);
            Vector3 a0 = m - along * hw - N * 6f + Vector3.up * 7f, a1 = m + along * hw + N * 6f + Vector3.up * 8.6f;
            float hue = (float)rng.NextDouble();
            kit.Box(Vector3.Min(a0, a1), Vector3.Max(a0, a1), C("FF4C8C", hue), 20f, C(Pick(Roofs)), 4f, seed + 5f);
            for (int k = -1; k <= 1; k += 2) kit.Cylinder(m + along * hw * 0.8f * k + N * 5f, 0.6f, 7f, 6, gold, 0f, seed);
        }
        // palms along the kerb
        for (float u = 5f; u < len - 3f; u += F(10f, 14f))
            Palm(kit, new Vector2(A.x, A.z) + new Vector2(along.x, along.z) * u + new Vector2(N.x, N.z) * 11f, 0f, F(9f, 13f), seed + u);
        // a lit globe sign on a pole
        if (rng.NextDouble() < 0.55)
        {
            Vector3 g = A + along * len * (rng.NextDouble() < 0.5 ? 0.12f : 0.88f) + N * 9f;
            float R = F(6f, 9f), ph = F(12f, 22f);
            kit.Cylinder(g, 1.1f, ph, 6, C("3A3A44"), 0f, seed);
            kit.Blob(g + Vector3.up * (ph + R * 0.92f), R, 1f, C("3050C0"), 22f, seed, 0f, rng, 18, 10);
        }
        // an LED board on the wall
        if (rng.NextDouble() < 0.6 && podH > 14f)
        {
            float w = Mathf.Min(len * 0.35f, 24f), h = Mathf.Min(podH - 8f, 12f);
            Vector3 ax = Vector3.Cross(N, Vector3.up).normalized;
            Vector3 o = A + along * len * F(0.3f, 0.7f) + N * 0.4f + Vector3.up * (podH - h - 2f) - ax * w * 0.5f;
            kit.Face(o, ax, Vector3.up, w, h, C(Pick(new[] { "FF6A3A", "3ACCFF", "C84CFF", "FFD23C", "4CFF9A" })), 17f, seed);
        }
    }

    static void Resort(Vector2 lo, Vector2 hi, float hMax, float seed, bool big)
    {
        Vector2 c = (lo + hi) * 0.5f, s = (hi - lo) * 0.5f;
        ChKit kit = KitAt(c);
        float podH = Mathf.Min(F(18f, 30f), Mathf.Max(hMax, 8f));
        Color stucco = C(Pick(Stucco));
        kit.Box(new Vector3(lo.x, 0f, lo.y), new Vector3(hi.x, podH, hi.y), stucco, 1f, C(Pick(Roofs)), 4f, seed);
        bool near = Near(c);
        if (near) DressPodium(kit, lo, hi, podH, seed);
        // a pool deck with palms on the podium roof
        if (rng.NextDouble() < 0.6)
        {
            Vector2 pc = c + new Vector2(F(-s.x, s.x), F(-s.y, s.y)) * 0.4f;
            float pw = F(14f, 30f), pd = F(10f, 20f);
            kit.Face(new Vector3(pc.x - pw * 0.5f, podH + 0.2f, pc.y - pd * 0.5f), Vector3.right, Vector3.forward, pw, pd, C("3ACCE8", 1f), 5f, seed);
            for (int k = 0; k < 4; k++) Palm(kit, pc + new Vector2(F(-pw, pw), F(-pd, pd)) * 0.7f, podH, F(8f, 12f), seed + k);
        }
        // a neon marquee pylon at the front
        if (rng.NextDouble() < 0.7)
        {
            Vector2 mp = new Vector2(c.x + s.x * F(-0.8f, 0.8f), lo.y - 4f);
            float mh = F(20f, 45f);
            kit.Box(new Vector3(mp.x - 2f, 0f, mp.y - 2f), new Vector3(mp.x + 2f, mh, mp.y + 2f), C("3A3A44"), 0f, C("3A3A44"), 0f, seed);
            kit.Box(new Vector3(mp.x - 7f, mh * 0.55f, mp.y - 1.2f), new Vector3(mp.x + 7f, mh, mp.y + 1.2f), C("FF4C8C", F(0f, 1f)), 20f, C("FF4C8C", F(0f, 1f)), 20f, seed);
            if (rng.NextDouble() < 0.5) kit.Face(new Vector3(mp.x - 6f, mh * 0.2f, mp.y - 1.3f), Vector3.right, Vector3.up, 12f, mh * 0.3f, C(Pick(new[] { "FF6A3A", "3ACCFF", "C84CFF", "FFD23C", "4CFF9A" })), 17f, seed);
        }
        if (hMax < podH + 30f) { if (near) RoofGear(kit, lo, hi, podH, seed, Vector2.zero); return; }
        float h = Mathf.Min(hMax, big ? F(110f, 240f) : F(60f, 150f));
        if (near) RoofGear(kit, lo, hi, podH, seed, new Vector2(s.x * 0.72f, Mathf.Max(16f, s.y * 0.4f)));
        float budget = hMax - h;
        Color glass = C(Pick(Glass));
        double style = rng.NextDouble();
        if (style < 0.35)
        {
            // a Y: three wings round a core
            float rot = F(0f, 120f) * Mathf.Deg2Rad, wl = Mathf.Min(s.x, s.y) * F(0.55f, 0.8f);
            for (int k = 0; k < 3; k++)
            {
                float a = rot + k * 2f * Mathf.PI / 3f;
                Vector3 X = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * wl * 0.5f, Z = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * 11f;
                kit.OBox(new Vector3(c.x, podH + h * 0.5f, c.y) + X, X, Vector3.up * (h - podH) * 0.5f, Z, glass, 2f, seed + k);
            }
            if (near) Crown(kit, c, 11f, 11f, h + podH * 0.5f, budget - podH * 0.5f, seed);   // the wings' top is h + podH / 2
        }
        else if (style < 0.6)
        {
            // a stepped slab, a stucco resort
            kit.Box(new Vector3(c.x - s.x * 0.7f, podH, c.y - 14f), new Vector3(c.x + s.x * 0.7f, h, c.y + 14f), C(Pick(Stucco)), 3f, C(Pick(Roofs)), 4f, seed);
            kit.Box(new Vector3(c.x - s.x * 0.45f, h, c.y - 10f), new Vector3(c.x + s.x * 0.45f, h + 14f, c.y + 10f), C(Pick(Stucco)), 3f, C("C87850"), 4f, seed + 1f);
            if (near) Crown(kit, c, s.x * 0.45f, 10f, h + 14f, budget - 14f, seed);
        }
        else if (style < 0.8)
        {
            // twin glass towers
            float tw = Mathf.Min(s.x, s.y) * 0.28f;
            kit.Box(new Vector3(c.x - s.x * 0.6f, podH, c.y - tw), new Vector3(c.x - s.x * 0.6f + tw * 2f, h, c.y + tw), glass, 2f, C(Pick(Roofs)), 4f, seed);
            float h2 = h * F(0.75f, 0.95f);
            kit.Box(new Vector3(c.x + s.x * 0.6f - tw * 2f, podH, c.y - tw), new Vector3(c.x + s.x * 0.6f, h2, c.y + tw), glass, 2f, C(Pick(Roofs)), 4f, seed + 1f);
            if (near)
            {
                Crown(kit, new Vector2(c.x - s.x * 0.6f + tw, c.y), tw, tw, h, budget, seed);
                Crown(kit, new Vector2(c.x + s.x * 0.6f - tw, c.y), tw, tw, h2, budget + h - h2, seed + 7f);
            }
        }
        else CurvedSlab(c, 26f, Mathf.Min(s.x, s.y) * 0.9f, h, glass, seed, F(-40f, 40f));
    }

    static void Garage(ChKit kit, Vector2 lo, Vector2 hi, float h, float seed)
    {
        kit.Box(new Vector3(lo.x, 0f, lo.y), new Vector3(hi.x, h, hi.y), C("B8B4AC"), 3f, C("9C9890", 0.5f), 4f, seed);   // the top deck: parked cars
        Vector2 c = (lo + hi) * 0.5f;
        if (!Near(c)) return;
        // stair / lift towers at two corners, a neon PARK sign band
        kit.Box(new Vector3(lo.x + 1f, h, lo.y + 1f), new Vector3(lo.x + 7f, h + 4f, lo.y + 7f), C("D8D0C0"), 3f, C("6A6A72"), 4f, seed + 1f);
        kit.Box(new Vector3(hi.x - 7f, h, hi.y - 7f), new Vector3(hi.x - 1f, h + 4f, hi.y - 1f), C("D8D0C0"), 3f, C("6A6A72"), 4f, seed + 2f);
        kit.Box(new Vector3(lo.x - 0.3f, h - 2.4f, lo.y - 0.3f), new Vector3(hi.x + 0.3f, h - 1.2f, hi.y + 0.3f), C("FF4C8C", (float)rng.NextDouble()), 20f, C("9C9890"), 4f, seed + 3f, false);
    }

    static void Palm(ChKit kit, Vector2 p, float y0, float h, float seed)
    {
        kit.Beam(new Vector3(p.x, y0, p.y), new Vector3(p.x + 0.6f, y0 + h, p.y), 0.6f, C("8A6A4A"), 0f, seed);
        Vector3 top = new Vector3(p.x + 0.6f, y0 + h, p.y);
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.PI / 3f + seed;
            Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            Vector3 tip = top + d * h * 0.42f + Vector3.down * h * 0.12f;
            Vector3 side = Vector3.Cross(d, Vector3.up) * h * 0.08f;
            kit.TriOut(top, tip, top + d * h * 0.2f + side + Vector3.up * h * 0.04f, top + Vector3.down * 5f, C(k % 2 == 0 ? "4E9A4A" : "3E8442"), 6f, seed);
            kit.TriOut(top, tip, top + d * h * 0.2f - side + Vector3.up * h * 0.04f, top + Vector3.down * 5f, C(k % 2 == 0 ? "5AA850" : "448A44"), 6f, seed);
        }
    }

    /// <summary>The city's ragged edge (= the ground shader's): the desert beyond.</summary>
    static float Edge(Vector2 p)
    {
        float b = Mathf.Atan2(p.x, p.y);
        return CityRadius + 260f * Mathf.Sin(b * 3f + 1.3f) + 140f * Mathf.Sin(b * 7f) + 700f * Mathf.Max(0f, Mathf.Cos(b));   // the city runs on north
    }

    static void Blocks()
    {
        float strip = VgCityPlan.StripX;
        for (int i = -22; i <= 22; i++)
            for (int j = -22; j <= 22; j++)
            {
                float x0 = i * 240f - 13f + 26f, z0 = j * 240f - 13f + 26f;    // inside the block (streets are 26 m)
                Vector2 lo = new Vector2(x0, z0), hi = lo + new Vector2(214f, 214f);
                Vector2 c = (lo + hi) * 0.5f;
                float dist = c.magnitude;
                if (dist > Edge(c) - 150f || dist < 40f) continue;
                bool nearStrip = Mathf.Abs(c.x - strip) < 620f;
                int nx = rng.NextDouble() < 0.5 ? 1 : 2, nz = rng.NextDouble() < 0.5 ? 1 : 2;
                if (!nearStrip && dist > 1600f) { nx = 2; nz = 2; }
                float lw = 214f / nx, ld = 214f / nz;
                for (int a = 0; a < nx; a++)
                    for (int b = 0; b < nz; b++)
                    {
                        Vector2 l0 = lo + new Vector2(a * lw, b * ld) + new Vector2(4f, 4f), l1 = lo + new Vector2((a + 1) * lw, (b + 1) * ld) - new Vector2(4f, 4f);
                        // never on Las Vegas Boulevard: clip the lot to the bigger side of it
                        if (l0.x < strip + 40f && l1.x > strip - 40f)
                        {
                            if (strip - 40f - l0.x > l1.x - (strip + 40f)) l1.x = strip - 40f; else l0.x = strip + 40f;
                            if (l1.x - l0.x < 40f) continue;
                        }
                        Vector2 lc = (l0 + l1) * 0.5f;
                        float hs = (l1 - l0).magnitude * 0.5f;
                        bool loop = VgCityPlan.InLoop(lc);
                        if (VgCityPlan.TrackDistance(lc) < hs + 18f) { LotPalms(l0, l1); continue; }
                        if (Blocked(lc, hs * 0.8f)) continue;
                        float hMax = LosLimit(lc, hs);
                        float seed = (float)rng.NextDouble() * 80f;
                        ChKit kit = KitAt(lc);
                        double t = rng.NextDouble();
                        if (loop)
                        {
                            // the infield: low casinos, garages, pools - nothing hides the race
                            if (hMax < 12f) { LotPalms(l0, l1); continue; }
                            float fill = Near(lc) ? 0.68f : 0.5f;     // near the viewpoint: more dressed resorts, fewer empty lots
                            if (t < fill) Resort(l0, l1, Mathf.Min(hMax, 70f), seed, false);
                            else if (t < 0.9) Garage(kit, l0 + new Vector2(10f, 10f), l1 - new Vector2(10f, 10f), Mathf.Clamp(F(12f, 24f), 6f, hMax), seed);
                            else LotPalms(l0, l1);
                        }
                        else if (nearStrip)
                        {
                            if (hMax < 12f) { LotPalms(l0, l1); continue; }
                            if (t < 0.78) Resort(l0, l1, hMax, seed, Mathf.Abs(lc.x - strip) < 380f);
                            else Garage(kit, l0 + new Vector2(8f, 8f), l1 - new Vector2(8f, 8f), Mathf.Clamp(F(16f, 30f), 6f, hMax), seed);
                        }
                        else if (dist < 2400f)
                        {
                            if (hMax < 8f) continue;
                            if (t < 0.18) Resort(l0, l1, hMax, seed, false);
                            else if (t < 0.45) Garage(kit, l0 + new Vector2(8f, 8f), l1 - new Vector2(8f, 8f), Mathf.Clamp(F(10f, 22f), 6f, hMax), seed);
                            else if (t < 0.8)
                            {
                                float bh = Mathf.Clamp(F(6f, 14f), 4f, hMax);
                                kit.Box(new Vector3(l0.x + 10f, 0f, l0.y + 10f), new Vector3(l1.x - 10f, bh, l1.y - 10f), C(Pick(Stucco)), 1f, C(Pick(Roofs)), 4f, seed);
                                if (Near(lc)) RoofGear(kit, l0 + new Vector2(10f, 10f), l1 - new Vector2(10f, 10f), bh, seed, Vector2.zero);
                            }
                        }
                        else
                        {
                            // the suburbs: low houses with tile roofs
                            for (int k = 0; k < 4; k++)
                            {
                                Vector2 hp = new Vector2(F(l0.x + 10f, l1.x - 10f), F(l0.y + 10f, l1.y - 10f));
                                float hw = F(10f, 18f);
                                kit.Box(new Vector3(hp.x - hw, 0f, hp.y - hw * 0.6f), new Vector3(hp.x + hw, F(5f, 8f), hp.y + hw * 0.6f), C(Pick(Stucco)), 0f, C(rng.NextDouble() < 0.6 ? "C8784C" : "A8A49C"), 4f, seed + k);
                            }
                        }
                    }
            }
    }

    static void LotPalms(Vector2 lo, Vector2 hi)
    {
        if (((lo + hi) * 0.5f).magnitude > 2200f) return;
        for (int k = 0; k < 4; k++)
        {
            Vector2 p = new Vector2(F(lo.x, hi.x), F(lo.y, hi.y));
            if (VgCityPlan.TrackDistance(p) < VgCityPlan.TrackHalfWidth + 6f) continue;
            Palm(KitAt(p), p, 0f, F(9f, 13f), p.x);
        }
    }

    /// <summary>Palms down Las Vegas Boulevard's median outside the circuit, and along the track's outer side.</summary>
    static void StripPalms()
    {
        for (float y = -4200f; y < 4400f; y += 26f)
        {
            if (y > -900f && y < 1480f) continue;
            Vector2 p = new Vector2(VgCityPlan.StripX, y);
            if (p.magnitude > CityRadius) continue;
            Palm(KitAt(p), p, 0f, F(10f, 13f), y);
        }
        List<Vector2> P = VgCityPlan.Track;
        for (int i = 0; i < P.Count; i += 4)
        {
            Vector2 a = P[i], b = P[(i + 1) % P.Count];
            Vector2 d = (b - a).normalized, nl = new Vector2(-d.y, d.x);
            Vector2 q = a - nl * (VgCityPlan.TrackHalfWidth + 7f);   // the outside of the loop (racing anti-clockwise: right)
            if (VgCityPlan.InLoop(q) || Blocked(q, 4f)) continue;
            Palm(KitAt(q), q, 0f, F(10f, 13f), i);
        }
    }

    static void Airport()
    {
        Vector2 ap = VgCityPlan.Airport;
        ChKit kit = KitAt(ap);
        float b = VgCityPlan.AirportRunwayBearing * Mathf.Deg2Rad;
        Vector3 along = new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)), across = new Vector3(Mathf.Cos(b), 0f, -Mathf.Sin(b));
        foreach (float off in new[] { -160f, 160f })
        {
            Vector3 o = new Vector3(ap.x, 0.3f, ap.y) + across * off - along * 1500f;
            kit.Face(o - across * 30f, across, along, 60f, 3000f, C("5A5C64"), 0f, off);
            for (float t = 0f; t < 3000f; t += 60f)
                kit.Face(o + along * t + Vector3.up * 0.05f - across * 1f, across, along, 2f, 30f, C("F2F2EE"), 0f, t);
        }
        kit.Box(new Vector3(ap.x - 300f, 0f, ap.y + 500f), new Vector3(ap.x + 300f, 22f, ap.y + 600f), C("E8E6E0"), 2f, C("C8C8C4"), 4f, 3f);
        kit.Box(new Vector3(ap.x + 320f, 0f, ap.y + 540f), new Vector3(ap.x + 330f, 60f, ap.y + 550f), C("E8E6E0"), 3f, C("3A6A8A"), 4f, 4f);
    }
}
#endif
