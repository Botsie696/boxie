using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Tools > Curve Level > Build Loading Scene: writes Assets/CurveQuestMenu/Loading/CurveLoading.unity (the side quests'
/// loading screen, CurveLoader) - the [] loop of red legs as ONE mesh (28 cubes, each cube's place round the loop in uv2),
/// its two materials, the Totem (the curve runner's own mesh + materials) with its trail, the loader camera and the sky -
/// and puts the scene in the 3.16 build list (BuildScenes315.Set316) right after the journey menu. Safe to run again.
/// </summary>
public static class CurveLoaderBuilder
{
    public const string Dir = "Assets/CurveQuestMenu/Loading";
    public const string ScenePath = Dir + "/CurveLoading.unity";
    const string MeshPath = Dir + "/LoaderRing.asset";
    const string LegMatPath = Dir + "/M_LoaderLeg.mat";
    const string SkyMatPath = Dir + "/M_LoaderSky.mat";

    // Level 2 (Crimson) leg colours, linear (CurveSceneBuilder's CrimsonTopLin etc.): "pick the red leg"
    static readonly Color TopLin = new Color(0.8148467f, 0.0080231875f, 0.074213564f);
    static readonly Color LeftLin = new Color(0.25415218f, 0.017641947f, 0.07818741f);
    static readonly Color RightLin = new Color(0.5775805f, 0.010329818f, 0.076185375f);
    static readonly Color BottomLin = new Color(0.08021981f, 0.021219002f, 0.06847817f);
    static readonly Color EdgeLin = new Color(0.34239164f, 0.23302203f, 0.5704816f);

    [MenuItem("Tools/Curve Level/Build Loading Scene")]
    public static void BuildMenu() => Debug.Log("[CurveLoaderBuilder] " + Build());

    public static string Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "stop Play mode first";
        Scene before = SceneManager.GetActiveScene();
        if (before.isDirty) return "the open scene has unsaved changes - save or discard them first";
        string beforePath = before.path;
        const int side = 8;

        // ---- assets
        Mesh ring = RingMesh(side);
        Mesh oldMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (oldMesh != null) { EditorUtility.CopySerialized(ring, oldMesh); ring = oldMesh; }
        else AssetDatabase.CreateAsset(ring, MeshPath);

        Material leg = Mat(LegMatPath, "CurveLoader/Leg");
        leg.SetColor("_TopCol", TopLin.gamma);
        leg.SetColor("_FrontCol", RightLin.gamma);
        leg.SetColor("_SideCol", LeftLin.gamma);
        leg.SetColor("_BottomCol", BottomLin.gamma);
        leg.SetColor("_EdgeCol", EdgeLin.gamma);
        leg.SetColor("_LitCol", new Color(1f, 0.5f, 0.62f));
        leg.SetColor("_HeadCol", new Color(1.45f, 0.85f, 0.72f));
        Material sky = Mat(SkyMatPath, "CurveLoader/Backdrop");
        sky.SetColor("_SquareCol", new Color(0.72f, 0.58f, 1f, 0.075f));
        EditorUtility.SetDirty(leg);
        EditorUtility.SetDirty(sky);

        var totemMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/DepthCues37/Materials/PlayerTotemCube.asset");
        var totemMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/DepthCues37/Materials/M_PlayerTotem_37.mat");
        var eyeWhiteMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/DepthCues37/Materials/M_PlayerTotem_EyeWhite_37.mat");
        var pupilMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/DepthCues37/Materials/M_PlayerTotem_Pupil_37.mat");
        var trailMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/CurveLevel/Materials/M_CurveTrail.mat");
        var titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Checkpoints/Fonts/Sniglet-ExtraBold SDF.asset");
        var labelFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Checkpoints/Fonts/VarelaRound-Regular SDF.asset");
        Mesh cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        if (totemMesh == null || totemMat == null || trailMat == null || titleFont == null) return "missing a borrowed asset (Totem / trail / font)";

        // ---- the scene
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject("CurveLoader");
        root.transform.position = new Vector3(0f, -5000f, 0f);   // far from anything the menu's cameras look at
        var loader = root.AddComponent<CurveLoader>();
        var stage = new GameObject("Stage");
        stage.transform.SetParent(root.transform, false);

        var camGo = new GameObject("LoaderCam");
        camGo.transform.SetParent(stage.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 14f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = CurveLoader.OpeningColour;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 200f;
        cam.cullingMask = ~((1 << MenuDioramaRig.BackdropLayer) | (1 << 5));   // not the menu's full-screen backdrop, not UI
        cam.allowHDR = false;
        cam.allowMSAA = true;
        cam.depth = -50f;
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = false;
        camData.renderShadows = false;
        camData.antialiasing = AntialiasingMode.None;
        camData.requiresColorOption = CameraOverrideOption.Off;
        camData.requiresDepthOption = CameraOverrideOption.Off;

        var skyGo = new GameObject("Sky");
        skyGo.transform.SetParent(camGo.transform, false);
        skyGo.transform.localPosition = new Vector3(0f, 0f, 90f);
        skyGo.AddComponent<MeshFilter>().sharedMesh = quad;
        var skyR = skyGo.AddComponent<MeshRenderer>();
        skyR.sharedMaterial = sky;
        Quiet(skyR);

        // a camera that only clears the screen: the menu's are switched off while the loader shows, and the overlay UI
        // (the loader's view) needs one camera drawing to the screen under it
        var screenGo = new GameObject("ScreenCam");
        screenGo.transform.SetParent(stage.transform, false);
        var screenCam = screenGo.AddComponent<Camera>();
        screenCam.clearFlags = CameraClearFlags.SolidColor;
        screenCam.backgroundColor = CurveLoader.OpeningColour;
        screenCam.cullingMask = 0;
        screenCam.depth = 90f;
        screenCam.allowHDR = false;
        screenCam.allowMSAA = false;
        screenCam.orthographic = true;
        var screenData = screenGo.AddComponent<UniversalAdditionalCameraData>();
        screenData.renderPostProcessing = false;
        screenData.renderShadows = false;

        var ringGo = new GameObject("Ring");
        ringGo.transform.SetParent(stage.transform, false);
        ringGo.AddComponent<MeshFilter>().sharedMesh = ring;
        var ringR = ringGo.AddComponent<MeshRenderer>();
        ringR.sharedMaterial = leg;
        Quiet(ringR);

        var totem = new GameObject("Totem");
        totem.transform.SetParent(stage.transform, false);
        var body = new GameObject("Body");
        body.transform.SetParent(totem.transform, false);
        body.AddComponent<MeshFilter>().sharedMesh = totemMesh;
        var bodyR = body.AddComponent<MeshRenderer>();
        bodyR.sharedMaterial = totemMat;
        Quiet(bodyR);
        var eyeRoot = new GameObject("EyeRoot");
        eyeRoot.transform.SetParent(body.transform, false);
        Disc(eyeRoot.transform, "EyeWhite", cylinder, eyeWhiteMat, new Vector3(0f, 0.02f, 0.53f), new Vector3(0.62f, 0.05f, 0.62f));
        Disc(eyeRoot.transform, "Pupil", cylinder, pupilMat, new Vector3(0f, 0.02f, 0.57f), new Vector3(0.36f, 0.09f, 0.36f));

        var trailGo = new GameObject("Trail");
        trailGo.transform.SetParent(totem.transform, false);
        trailGo.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        var trail = trailGo.AddComponent<TrailRenderer>();
        trail.sharedMaterial = trailMat;
        trail.time = 0.32f;
        trail.minVertexDistance = 0.08f;
        trail.widthMultiplier = 0.62f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        var grad = new Gradient();
        // the Swirl (Crimson) quest's trail colours
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.9f, 0.95f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.65f), 0.5f), new GradientColorKey(new Color(0.55f, 0.3f, 0.8f), 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.4f, 0.5f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = grad;
        trail.alignment = LineAlignment.View;
        trail.emitting = false;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;

        loader.stage = stage;
        loader.cam = cam;
        loader.screenCam = screenCam;
        loader.ring = ringGo.transform;
        loader.ringRenderer = ringR;
        loader.sky = skyR;
        loader.totem = totem.transform;
        loader.totemBody = body.transform;
        loader.trail = trail;
        loader.titleFont = titleFont;
        loader.labelFont = labelFont;
        loader.side = side;
        stage.SetActive(false);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        string list = AddToBuildList();
        if (!string.IsNullOrEmpty(beforePath)) EditorSceneManager.OpenScene(beforePath, OpenSceneMode.Single);
        return $"wrote {ScenePath} ({ring.vertexCount} ring vertices); {list}";
    }

    /// <summary>The scene in the build list right after the journey menu (and in the 3.16 set, which lists it too).</summary>
    static string AddToBuildList()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Exists(s => s.path == ScenePath)) return "already in the build list";
        int at = scenes.FindIndex(s => s.path == "Assets/JourneyMenu/JourneyMenu.unity");
        scenes.Insert(at >= 0 ? at + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        return "added to the build list after JourneyMenu";
    }

    static void Quiet(Renderer r)
    {
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    static Material Mat(string path, string shaderName)
    {
        Shader sh = Shader.Find(shaderName);
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else if (m.shader != sh) m.shader = sh;
        return m;
    }

    static void Disc(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        Quiet(go.AddComponent<MeshRenderer>());
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    /// <summary>The rounded [] loop (12-12): 4 x (side-1) leg segments along CurveLoader.LoopEval, each a flat slab
    /// (width 0.93, CurveLoader.SlabHeight, tops at y 0.5) sliced 4 times so the corners are smooth curves, end caps for
    /// the pop-in; uv = across each face (seams), uv2.x = the place round the loop at the vertex, uv2.y = the segment's
    /// start (the intro pops whole segments), uv3 = the segment's centre.</summary>
    static Mesh RingMesh(int side)
    {
        int steps = 4 * (side - 1);
        const int slices = 4;
        const float width = 0.93f;
        float hb = CurveLoader.SlabHeight, yTop = 0.5f, yBot = 0.5f - hb;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var uv3 = new List<Vector3>(); var tri = new List<int>();
        for (int i = 0; i < steps; i++)
        {
            float t0 = i / (float)steps, t1 = (i + 1) / (float)steps;
            CurveLoader.LoopEval((t0 + t1) * 0.5f, side, out Vector3 cm, out _);
            Vector3 centre = cm + Vector3.up * (yTop - hb * 0.5f);
            for (int j = 0; j < slices; j++)
            {
                float ta = Mathf.Lerp(t0, t1, j / (float)slices), tb = Mathf.Lerp(t0, t1, (j + 1) / (float)slices);
                float va = j / (float)slices, vb = (j + 1) / (float)slices;
                CurveLoader.LoopEval(ta, side, out Vector3 pa, out Vector3 da);
                CurveLoader.LoopEval(tb, side, out Vector3 pb, out Vector3 db);
                Vector3 sa = Vector3.Cross(Vector3.up, da).normalized * (width * 0.5f), sb = Vector3.Cross(Vector3.up, db).normalized * (width * 0.5f);
                Vector3 la = pa - sa, ra = pa + sa, lb = pb - sb, rb = pb + sb;
                Vector3 up = Vector3.up * yTop, dn = Vector3.up * yBot;
                // top, bottom, the two walls (smooth normals round the curve)
                Face(new[] { la + up, ra + up, rb + up, lb + up }, new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                     new[] { new Vector2(0f, va), new Vector2(1f, va), new Vector2(1f, vb), new Vector2(0f, vb) }, new[] { ta, ta, tb, tb });
                Face(new[] { la + dn, ra + dn, rb + dn, lb + dn }, new[] { Vector3.down, Vector3.down, Vector3.down, Vector3.down },
                     new[] { new Vector2(0f, va), new Vector2(1f, va), new Vector2(1f, vb), new Vector2(0f, vb) }, new[] { ta, ta, tb, tb });
                Vector3 nla = -sa.normalized, nlb = -sb.normalized;
                Face(new[] { la + dn, la + up, lb + up, lb + dn }, new[] { nla, nla, nlb, nlb },
                     new[] { new Vector2(0f, va), new Vector2(1f, va), new Vector2(1f, vb), new Vector2(0f, vb) }, new[] { ta, ta, tb, tb });
                Face(new[] { ra + dn, ra + up, rb + up, rb + dn }, new[] { -nla, -nla, -nlb, -nlb },
                     new[] { new Vector2(0f, va), new Vector2(1f, va), new Vector2(1f, vb), new Vector2(0f, vb) }, new[] { ta, ta, tb, tb });
                // end caps (seen only while the segments pop in)
                if (j == 0) Face(new[] { la + dn, ra + dn, ra + up, la + up }, new[] { -da, -da, -da, -da },
                     new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }, new[] { ta, ta, ta, ta });
                if (j == slices - 1) Face(new[] { lb + dn, rb + dn, rb + up, lb + up }, new[] { db, db, db, db },
                     new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }, new[] { tb, tb, tb, tb });
            }

            void Face(Vector3[] q, Vector3[] nq, Vector2[] quv, float[] arc)
            {
                int b = v.Count;
                for (int k = 0; k < 4; k++) { v.Add(q[k]); n.Add(nq[k]); uv.Add(quv[k]); uv2.Add(new Vector2(arc[k], t0)); uv3.Add(centre); }
                Vector3 nn = nq[0] + nq[1] + nq[2] + nq[3];
                // wind so the face points along its normal (Unity: clockwise seen from the front)
                Vector3 cross = Vector3.Cross(q[1] - q[0], q[2] - q[0]);
                if (Vector3.Dot(cross, nn) > 0f) { tri.Add(b); tri.Add(b + 1); tri.Add(b + 2); tri.Add(b); tri.Add(b + 2); tri.Add(b + 3); }
                else { tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b); tri.Add(b + 3); tri.Add(b + 2); }
            }
        }
        var m = new Mesh { name = "LoaderRing" };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetUVs(2, uv3); m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        return m;
    }
}
