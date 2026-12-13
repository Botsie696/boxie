using System.IO;
using CurveLevel.Quest;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CurveLevel.EditorTools
{
    /// <summary>
    /// Tools > Curve Level > Build Curve Scene: writes Assets/CurveLevel/CurveScene.unity (level 2 / Crimson look, the
    /// curved endless track) and its materials under Assets/CurveLevel/Materials. Other scenes, the build list and the
    /// shared assets it borrows (Crimson's volume profile, motes, the Totem, coins, fonts, music) are only read.
    /// The scene is built additively and closed again, so whatever is open in the editor stays as it is.
    /// </summary>
    public static class CurveSceneBuilder
    {
        public const string Root = "Assets/CurveLevel";
        public const string ScenePath = Root + "/CurveScene.unity";
        const string MatDir = Root + "/Materials";

        // Level 2 (Crimson) = "Look_MainScene prop camera 1" (CheckpointProfile CP02_Crimson). Block colours are linear.
        static readonly Color CrimsonTopLin = new Color(0.8148467f, 0.0080231875f, 0.074213564f);
        static readonly Color CrimsonLeftLin = new Color(0.25415218f, 0.017641947f, 0.07818741f);
        static readonly Color CrimsonRightLin = new Color(0.5775805f, 0.010329818f, 0.076185375f);
        static readonly Color CrimsonBottomLin = new Color(0.08021981f, 0.021219002f, 0.06847817f);
        static readonly Color CrimsonEdgeLin = new Color(0.34239164f, 0.23302203f, 0.5704816f);
        static readonly Color CrimsonCameraBg = new Color(0.23137255f, 0.15294118f, 0.32156864f);
        static readonly Color CrimsonSkyTop = new Color(0.13725486f, 0.10980389f, 0.24705878f);
        static readonly Color CrimsonTravelled = new Color(0.66f, 0.6f, 0.78f);

        static Color G(Color lin) => new Color(Mathf.LinearToGammaSpace(lin.r), Mathf.LinearToGammaSpace(lin.g), Mathf.LinearToGammaSpace(lin.b), 1f);
        static Color G(float r, float g, float b) => G(new Color(r, g, b));

        [MenuItem("Tools/Curve Level/Build Curve Scene")]
        public static void Build() => Build(CurveWorld.Swirl);

        [MenuItem("Tools/Curve Level/Build All Quest Scenes (6 worlds)")]
        public static void BuildAll()
        {
            foreach (CurveWorld w in new[] { CurveWorld.Swirl, CurveWorld.Bricks, CurveWorld.Donut, CurveWorld.Noel, CurveWorld.Blocks, CurveWorld.Paper }) Build(w);
        }

        [MenuItem("Tools/Curve Level/Build World/Donut Drift")] static void BuildDonut() => Build(CurveWorld.Donut);
        [MenuItem("Tools/Curve Level/Build World/Neon Noel")] static void BuildNoel() => Build(CurveWorld.Noel);
        [MenuItem("Tools/Curve Level/Build World/Block Drop")] static void BuildBlocks() => Build(CurveWorld.Blocks);
        [MenuItem("Tools/Curve Level/Build World/Paper Rockets")] static void BuildPaper() => Build(CurveWorld.Paper);
        [MenuItem("Tools/Curve Level/Build World/Brick Skies (Toy Kingdom)")] static void BuildBricks() => Build(CurveWorld.Bricks);

        static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }

        /// <summary>One world's look (sRGB colours). Swirl = the original curve (level 2 / Crimson).</summary>
        sealed class Theme
        {
            public CurveWorld world;
            public string questId, suffix;
            public Color top, left, right, bottom, edge, travelled = new Color(0.84f, 0.8f, 0.9f);
            public float edgeStrength = 0.5f;
            // the beam's corner seams + face shading: every face reads apart, so it is always clear which one the runner is on
            public float seamStrength = 0.75f, faceContrast = 0.3f;
            public Color seam = new Color(0.07f, 0.03f, 0.09f, 1f);
            public string pattern = "_PAT_NONE";
            public Color patA = Color.white, patB = Color.white, patC = Color.white, patD = Color.white;
            public float patScale = 1f, patGlow = 0f;
            public Color hazardBody, hazardGlow;
            public Color skyTop, skyMid, skyBottom, skyGlow, skyVignette, camBg, fog;
            public float skyGrain = 0.02f, skyGlowStrength = 0.8f;
            public Vector2 skyGlowCentre = new Vector2(0.6f, 0.22f);
            public Color sun = new Color(1f, 0.28f, 0.4f);
            public Color trailA, trailB, trailC;
            public float bloom = 0.35f, bloomThreshold = 0.92f, vignette = 0.28f, grain = 0.2f, contrast = 6f, saturation = 4f;
            public Color bloomTint = Color.white, vignetteColour = new Color(0.1f, 0.08f, 0.19f);
            public float propSpec, propGrain, propRim = 0.15f, propGlow = 3f, propAmbient = 0.62f;
        }

        static Theme ThemeFor(CurveWorld w)
        {
            switch (w)
            {
                case CurveWorld.Donut:
                    return new Theme
                    {
                        world = w, questId = "donut", suffix = "_Donut",
                        top = H("FF7FA8"), left = H("B85A22"), right = H("E8893A"), bottom = H("6E3214"), edge = H("FFE3EC"), edgeStrength = 0.55f,
                        seam = H("2A0E14"), seamStrength = 0.8f, faceContrast = 0.25f,
                        pattern = "_PAT_SPRINKLE", patA = H("FFE14D"), patB = H("33C7FF"), patC = H("FFFFFF"), patD = H("7CFF6B"), patScale = 1f, patGlow = 0.6f,
                        hazardBody = H("1E9FB8"), hazardGlow = new Color(0.6f, 1.8f, 2.2f),
                        skyTop = H("1A0A1C"), skyMid = H("2A0F2C"), skyBottom = H("3A1434"), skyGlow = H("6E2350"), skyVignette = H("0C040E"), camBg = H("1A0A1C"), fog = H("200C22"),
                        skyGlowCentre = new Vector2(0.4f, 0.35f), skyGlowStrength = 0.75f, sun = new Color(1f, 0.85f, 0.8f),
                        trailA = new Color(1f, 0.95f, 0.98f), trailB = new Color(1f, 0.5f, 0.7f), trailC = new Color(1f, 0.6f, 0.25f),
                        bloom = 0.42f, bloomThreshold = 0.9f, vignette = 0.3f, grain = 0.12f, contrast = 8f, saturation = 10f,
                        bloomTint = new Color(1f, 0.85f, 0.9f), vignetteColour = Color.black,
                        propSpec = 0.85f, propRim = 0.2f,
                    };
                case CurveWorld.Noel:
                    return new Theme
                    {
                        world = w, questId = "noel", suffix = "_Noel",
                        top = H("FFFFFF"), left = H("E9DCE2"), right = H("F7EFF2"), bottom = H("B79FAB"), edge = H("FFD6E0"), edgeStrength = 0.4f,
                        seam = H("2A0A2E"), seamStrength = 0.95f, faceContrast = 0.8f,
                        pattern = "_PAT_STRIPE", patA = H("E01F35"), patB = new Color(0.3f, 1f, 0.62f), patScale = 0.9f, patGlow = 1.6f,
                        hazardBody = H("1F9F5A"), hazardGlow = new Color(2.2f, 1.6f, 0.5f),
                        skyTop = H("1C0A26"), skyMid = H("341043"), skyBottom = H("5A1A50"), skyGlow = H("B8467A"), skyVignette = H("10040F"), camBg = H("1C0A26"), fog = H("26102E"),
                        skyGlowCentre = new Vector2(0.5f, 0.12f), skyGlowStrength = 0.75f, sun = new Color(1f, 0.8f, 0.85f),
                        trailA = new Color(1f, 1f, 1f), trailB = new Color(1f, 0.45f, 0.55f), trailC = new Color(0.4f, 1f, 0.7f),
                        bloom = 0.8f, bloomThreshold = 0.74f, vignette = 0.26f, grain = 0.12f, contrast = 8f, saturation = 12f,
                        bloomTint = new Color(1f, 0.86f, 0.86f), vignetteColour = H("10040F"),
                        propSpec = 0.45f, propRim = 0.25f, propGlow = 3.6f,
                    };
                case CurveWorld.Blocks:
                    return new Theme
                    {
                        world = w, questId = "blocks", suffix = "_Blocks",
                        top = H("F5B48A"), left = H("C94FA8"), right = H("E8604A"), bottom = H("3A2A48"), edge = H("FFE0D0"), edgeStrength = 0.15f,
                        seam = H("0C0812"), seamStrength = 0.95f, faceContrast = 0.3f,
                        pattern = "_PAT_BLOCKS", patA = H("FF6B5E"), patB = H("FF4F8B"), patC = H("2EC4D6"), patD = H("5B86FF"), patScale = 1f, patGlow = 0.25f,
                        hazardBody = H("2B2235"), hazardGlow = new Color(2.4f, 2f, 0.6f),
                        skyTop = H("0E0B14"), skyMid = H("15101E"), skyBottom = H("1E1628"), skyGlow = H("3A2142"), skyVignette = H("050408"), camBg = H("0E0B14"), fog = H("120E18"),
                        skyGlowCentre = new Vector2(0.5f, 0.05f), skyGlowStrength = 0.7f, sun = new Color(1f, 0.9f, 0.85f),
                        trailA = new Color(1f, 0.9f, 0.85f), trailB = new Color(0.95f, 0.47f, 0.43f), trailC = new Color(0.25f, 0.65f, 0.71f),
                        bloom = 0.35f, bloomThreshold = 0.92f, vignette = 0.3f, grain = 0.22f, contrast = 6f, saturation = 6f,
                        vignetteColour = Color.black, propSpec = 0.15f, propRim = 0.1f,
                    };
                case CurveWorld.Paper:
                    return new Theme
                    {
                        world = w, questId = "paper", suffix = "_Paper",
                        top = H("F4EFE6"), left = H("D9502C"), right = H("FF8A1F"), bottom = H("7A3418"), edge = H("FFFFFF"), edgeStrength = 0.3f,
                        seam = H("3A1A0C"), seamStrength = 0.6f, faceContrast = 0.2f,
                        pattern = "_PAT_PAPER", patA = H("C9B89A"),
                        hazardBody = H("2E9FD0"), hazardGlow = new Color(1.4f, 1.7f, 1.9f),
                        skyTop = H("17457A"), skyMid = H("205992"), skyBottom = H("2A68A6"), skyGlow = H("3E86C6"), skyVignette = H("0C2848"), camBg = H("17457A"), fog = H("1B4F86"),
                        skyGrain = 0.09f, skyGlowCentre = new Vector2(0.45f, 0.3f), skyGlowStrength = 0.55f, sun = new Color(1f, 0.95f, 0.9f),
                        trailA = new Color(1f, 1f, 0.95f), trailB = new Color(1f, 0.72f, 0.2f), trailC = new Color(1f, 0.45f, 0.15f),
                        bloom = 0.25f, bloomThreshold = 0.95f, vignette = 0.3f, grain = 0.3f, contrast = 4f, saturation = 6f,
                        vignetteColour = H("0C2848"), propGrain = 0.12f, propRim = 0.05f, propAmbient = 0.72f,
                    };
                case CurveWorld.Bricks:
                    // Toy Kingdom's side quest: the level's own backdrop + floating bricks (TkQuestWorld), a studded toy-brick track
                    return new Theme
                    {
                        world = w, questId = "bricks", suffix = "_Bricks",
                        top = H("FFFFFF"), left = H("E3242B"), right = H("FFCB1F"), bottom = H("2E74E6"), edge = H("FFFFFF"), edgeStrength = 0.12f,
                        seam = H("1C2433"), seamStrength = 0.6f, faceContrast = 0.15f,
                        pattern = "_PAT_STUDS", patA = H("E3242B"), patB = H("FFCB1F"), patC = H("2E74E6"), patD = H("8A5CE6"), patScale = 1f,
                        travelled = new Color(0.92f, 0.94f, 1f),
                        hazardBody = H("3B4250"), hazardGlow = new Color(2.2f, 1.9f, 0.6f),
                        skyTop = H("4DAAF0"), skyMid = H("86CBF7"), skyBottom = H("C4E8FF"), skyGlow = H("FFFFFF"), skyVignette = H("3A8FD8"), camBg = H("7EC6F6"), fog = H("8ECFF8"),
                        skyGlowStrength = 0.4f, sun = new Color(1f, 0.97f, 0.9f),
                        trailA = new Color(1f, 1f, 1f), trailB = new Color(1f, 0.8f, 0.12f), trailC = new Color(0.18f, 0.45f, 0.9f),
                        bloom = 0.18f, bloomThreshold = 0.96f, vignette = 0.16f, grain = 0.06f, contrast = 5f, saturation = 8f,
                        vignetteColour = H("1E4E8C"), propSpec = 0.3f, propRim = 0.1f, propAmbient = 0.72f,
                    };
                default:
                    return new Theme
                    {
                        world = CurveWorld.Swirl, questId = "curve", suffix = "",
                        top = G(CrimsonTopLin), left = G(CrimsonLeftLin), right = G(CrimsonRightLin), bottom = G(CrimsonBottomLin), edge = G(CrimsonEdgeLin),
                        seamStrength = 0.45f, faceContrast = 0f,
                        travelled = CrimsonTravelled, hazardBody = new Color(0.06f, 0.62f, 0.84f, 1f), hazardGlow = new Color(0.5f, 1.6f, 2.2f, 1f),
                        skyTop = G(0.016807368f, 0.011612239f, 0.04970655f), skyMid = G(0.0423114f, 0.03189602f, 0.099898726f), skyBottom = G(0.043735016f, 0.020288555f, 0.0843762f),
                        skyGlow = G(0.102241725f, 0.023153357f, 0.11193242f), skyVignette = G(0.017641947f, 0.012983025f, 0.046665072f),
                        camBg = CrimsonCameraBg, fog = CrimsonSkyTop,
                        trailA = new Color(1f, 0.9f, 0.95f), trailB = new Color(1f, 0.45f, 0.65f), trailC = new Color(0.55f, 0.3f, 0.8f),
                    };
            }
        }

        public static void Build(CurveWorld world)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[CurveLevel] Stop Play mode first."); return; }
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");
            Theme th = ThemeFor(world);
            QuestDef def = CurveQuest.Find(th.questId);
            string scenePath = Root + "/" + def.scene + ".unity";
            string sx = th.suffix;

            // ---------------------------------------------------------------- materials (own copies; created once, then updated in place)
            Material beam = Mat("M_CurveBeam" + sx, "CurveLevel/Beam");
            beam.SetColor("_TopColor", th.top);
            beam.SetColor("_LeftColor", th.left);
            beam.SetColor("_RightColor", th.right);
            beam.SetColor("_BottomColor", th.bottom);
            beam.SetColor("_EdgeColor", th.edge);
            beam.SetFloat("_EdgeStrength", th.edgeStrength);
            beam.SetFloat("_EdgeWidth", 0.03f);
            beam.SetColor("_SeamColor", th.seam);
            beam.SetFloat("_SeamStrength", th.seamStrength);
            beam.SetFloat("_SeamWidth", 0.045f);
            beam.SetFloat("_FaceContrast", th.faceContrast);
            beam.SetFloat("_LitSideA", 0.84f);
            beam.SetFloat("_LitSideB", 0.64f);
            beam.SetFloat("_LitBottom", 0.46f);
            beam.SetFloat("_SideSoftness", 0.35f);
            beam.SetColor("_TravelledColor", th.travelled);
            string[] pats = { "_PAT_NONE", "_PAT_SPRINKLE", "_PAT_STRIPE", "_PAT_BLOCKS", "_PAT_PAPER", "_PAT_STUDS" };
            foreach (string k in pats) beam.DisableKeyword(k);
            beam.EnableKeyword(th.pattern);
            beam.SetFloat("_Pat", System.Array.IndexOf(pats, th.pattern));
            beam.SetColor("_PatA", th.patA); beam.SetColor("_PatB", th.patB); beam.SetColor("_PatC", th.patC); beam.SetColor("_PatD", th.patD);
            beam.SetFloat("_PatScale", th.patScale);
            beam.SetFloat("_PatGlow", th.patGlow);

            Material arrow = Mat("M_CurveArrow", "CurveLevel/Arrow");
            arrow.SetColor("_Color", new Color(1.6f, 1.55f, 1.6f, 1f));

            Material hazard = Mat("M_CurveHazard" + sx, "CurveLevel/Hazard");
            hazard.SetColor("_GlowColor", th.hazardGlow);   // glowing tips (bloom)
            hazard.SetFloat("_GlowPulse", 0.3f);
            hazard.SetFloat("_GlowPower", 2.5f);   // glow only near the tips: the sides keep their light / dark tones (depth)
            hazard.SetFloat("_UseReveal", 1f);

            // the world's props (code-made meshes) + the map islands' copy (Resources: the menu loads it)
            Material prop = Mat("M_CurveProp" + sx, "CurveLevel/Prop");
            prop.SetFloat("_Spec", th.propSpec);
            prop.SetFloat("_Grain", th.propGrain);
            prop.SetFloat("_Rim", th.propRim);
            prop.SetFloat("_GlowBoost", th.propGlow);
            prop.SetFloat("_Ambient", th.propAmbient);
            prop.SetFloat("_Dim", 0f);
            Material propFar = Mat("M_CurvePropFar" + sx, "CurveLevel/Prop");
            propFar.CopyPropertiesFromMaterial(prop);
            propFar.SetFloat("_Dim", 0.38f);
            propFar.SetColor("_DimColor", th.skyMid);
            IslandMaterial();

            Material shadow = Mat("M_CurveShadow", "CurveLevel/Shadow");
            shadow.SetColor("_Color", new Color(0.03f, 0.01f, 0.07f, 0.62f));
            shadow.SetFloat("_EdgeSoftness", 0.45f);
            shadow.SetFloat("_EndSoftness", 0.3f);
            Material shard = Mat("M_CurveShard", "CurveLevel/Hazard");
            shard.SetColor("_GlowColor", new Color(0.35f, 0.25f, 0.05f, 1f));
            shard.SetFloat("_GlowPulse", 0f);
            shard.SetFloat("_UseReveal", 0f);

            Material noodle = Mat("M_CurveNoodle", "CurveLevel/Noodle");
            Material trailMat = Mat("M_CurveTrail", "CurveLevel/Trail");

            Material sky = Mat("M_CurveSky" + sx, "PropLooks/RadialSky");
            sky.SetColor("_TopColor", th.skyTop);
            sky.SetColor("_BottomColor", th.skyBottom);
            sky.SetColor("_MidColor", th.skyMid);
            sky.SetColor("_GlowColor", th.skyGlow);
            sky.SetColor("_VignetteColor", th.skyVignette);
            sky.SetVector("_GlowCenter", new Vector4(th.skyGlowCentre.x, th.skyGlowCentre.y, 0f, 0f));
            sky.SetFloat("_GlowRadius", 0.9f);
            sky.SetFloat("_GlowStrength", th.skyGlowStrength);
            sky.SetFloat("_GlowFalloff", 1.2f);
            sky.SetFloat("_HazeHeight", 0f);
            sky.SetFloat("_HazeStrength", 0f);
            sky.SetFloat("_Vignette", 0.35f);
            sky.SetFloat("_Rings", 0f);
            sky.SetFloat("_RingCount", 9f);
            sky.SetFloat("_Grain", th.skyGrain);

            Material coinGold = CopyMat("Assets/BackgroundAssets/Coins/Coin_Gold.mat", "M_CurveCoin_Gold");
            Material coinFace = CopyMat("Assets/BackgroundAssets/Coins/Coin_Face.mat", "M_CurveCoin_Face");
            foreach (Material m in new[] { coinGold, coinFace })
            {
                if (m == null) continue;
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * 0.55f);
                EditorUtility.SetDirty(m);
            }
            // rescue quest: gems (cyan glow), letter tiles (pink glow), the cage + scenery blocks (gold), glows, the gold carpet
            Material gem = Mat("M_CurveGem", "CurveLevel/Hazard");
            gem.SetColor("_GlowColor", new Color(0.6f, 2.2f, 2.8f, 1f));
            gem.SetFloat("_GlowPulse", 0.35f);
            gem.SetFloat("_GlowPower", 1.5f);
            gem.SetFloat("_UseReveal", 0f);
            Material token = Mat("M_CurveToken", "CurveLevel/Hazard");
            token.SetColor("_GlowColor", new Color(2.4f, 0.7f, 1.5f, 1f));
            token.SetFloat("_GlowPulse", 0.3f);
            token.SetFloat("_GlowPower", 1.5f);
            token.SetFloat("_UseReveal", 0f);
            // letters + diamonds stand on their face like the coins (depth tested like the coins)
            foreach (Material m in new[] { gem, token })
            {
                m.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
                m.renderQueue = -1;
            }
            gem.SetColor("_GlowColor", new Color(0.7f, 1.8f, 2.4f, 1f));
            gem.SetFloat("_GlowPower", 1.3f);
            gem.SetFloat("_GlowPulse", 0.45f);
            Material cageMat = Mat("M_CurveCage", "CurveLevel/Hazard");
            cageMat.SetColor("_GlowColor", new Color(2.2f, 1.4f, 0.35f, 1f));
            cageMat.SetFloat("_GlowPulse", 0.2f);
            cageMat.SetFloat("_GlowPower", 2f);
            cageMat.SetFloat("_UseReveal", 0f);
            Material glowMat = Mat("M_CurveGlow", "CurveLevel/Glow");
            Material carpet = Mat("M_CurveCarpet", "CurveLevel/Arrow");
            carpet.SetColor("_Color", new Color(2.2f, 1.6f, 0.45f, 1f));
            foreach (Material m in new[] { beam, arrow, hazard, shadow, shard, noodle, trailMat, sky, gem, token, cageMat, glowMat, carpet, prop, propFar }) EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            // ---------------------------------------------------------------- borrowed (read only)
            var volumeProfile = world == CurveWorld.Swirl
                ? AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/PropCameraLooks/LookTransition/Looks/Profiles/MainScene prop camera 1_Volume.asset")
                : Profile("V_Curve" + sx, th);
            var motes = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Checkpoints/Particles/Motes_CP02.prefab");
            var coinModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BackgroundAssets/Coins/source (3)/Coins_1.fbx");
            var totemMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/DepthCues37/Materials/PlayerTotemCube.asset");
            var totemMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/DepthCues37/Materials/M_PlayerTotem_37.mat");
            var eyeWhiteMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/DepthCues37/Materials/M_PlayerTotem_EyeWhite_37.mat");
            var pupilMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/DepthCues37/Materials/M_PlayerTotem_Pupil_37.mat");
            var scoreFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Checkpoints/Fonts/Sniglet-ExtraBold SDF.asset");
            var labelFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Checkpoints/Fonts/VarelaRound-Regular SDF.asset");
            Mesh cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            Mesh quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            Mesh coinMesh = null;
            if (coinModel != null)
            {
                MeshFilter mf = coinModel.GetComponentInChildren<MeshFilter>(true);
                if (mf != null) coinMesh = mf.sharedMesh;
            }

            // ---------------------------------------------------------------- the scene
            Scene previousActive = SceneManager.GetActiveScene();
            Scene existing = SceneManager.GetSceneByPath(scenePath);
            if (existing.IsValid() && existing.isLoaded)
            {
                if (SceneManager.sceneCount == 1) { Debug.LogWarning("[CurveLevel] The curve scene is the only open scene - open another scene first, then build."); return; }
                EditorSceneManager.CloseScene(existing, true);
            }
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.13f, 0.08f, 0.22f);
            RenderSettings.ambientEquatorColor = new Color(0.114f, 0.125f, 0.133f);
            RenderSettings.ambientGroundColor = new Color(0.047f, 0.043f, 0.035f);
            string lightingPath = Root + "/CurveLightingSettings.lighting";
            var lighting = AssetDatabase.LoadAssetAtPath<LightingSettings>(lightingPath);
            if (lighting == null)
            {
                lighting = new LightingSettings { name = "CurveLightingSettings", bakedGI = false, realtimeGI = false };
                AssetDatabase.CreateAsset(lighting, lightingPath);
            }
            Lightmapping.SetLightingSettingsForScene(scene, lighting);

            // game
            var gameGo = new GameObject("CurveGame");
            var game = gameGo.AddComponent<CurveGame>();
            var audioGo = new GameObject("Audio");
            audioGo.transform.SetParent(gameGo.transform, false);
            var sound = audioGo.AddComponent<CurveAudio>();
            sound.music = Clip("Assets/Audio/Music/theme_v1.wav");
            sound.rolls = new[] { Clip("Assets/Audio/Sfx/hh_switch_1.wav"), Clip("Assets/Audio/Sfx/hh_switch_2.wav"), Clip("Assets/Audio/Sfx/hh_switch_3.wav"), Clip("Assets/Audio/Sfx/hh_switch_4.wav") };
            sound.flip = Clip("Assets/Audio/Sfx/hh_flip.wav");
            sound.coins = new[] { Clip("Assets/Audio/Sfx/hh_coin_1.wav"), Clip("Assets/Audio/Sfx/hh_coin_2.wav"), Clip("Assets/Audio/Sfx/hh_coin_3.wav") };
            sound.death = Clip("Assets/Audio/Sfx/death.wav");
            var marimba = new AudioClip[11];
            for (int i = 0; i < marimba.Length; i++) marimba[i] = Clip("Assets/Audio/Sfx/marimba_" + i + ".wav");
            sound.marimba = marimba;
            sound.diamond = Clip("Assets/Audio/Sfx/power_up.wav");
            sound.word = Clip("Assets/Audio/Sfx/challenge.wav");
            sound.slowIn = Clip("Assets/Audio/Sfx/mode_slow_in.wav");
            sound.smash = Clip("Assets/Audio/Sfx/twist_impact.wav");
            sound.unlock = Clip("Assets/Audio/Sfx/unlock.wav");
            sound.reward = Clip("Assets/Audio/Sfx/reward.wav");
            sound.tick = Clip("Assets/Audio/Sfx/tick.wav");
            sound.go = Clip("Assets/Audio/Sfx/go.wav");
            sound.tap = Clip("Assets/Audio/Sfx/ui_tap.wav");

            // track
            var trackGo = new GameObject("CurveTrack");
            var track = trackGo.AddComponent<CurveTrack>();
            track.beamMaterial = beam;
            track.arrowMaterial = arrow;
            track.hazardMaterial = hazard;
            track.shadowMaterial = shadow;
            track.hazardBody = th.hazardBody;   // opposite the beam's colours
            track.coinMesh = coinMesh;
            track.coinMaterials = new[] { coinGold, coinFace };
            track.gemMaterial = gem;
            track.tokenMaterial = token;
            track.cageMaterial = cageMat;
            track.glowMaterial = glowMat;
            track.carpetMaterial = carpet;
            track.letterFont = scoreFont;
            track.letterGlyphMaterial = null;
            // letter coins: the coin's own materials in pink (rim) / blush (faces) - the letter is printed on both faces
            Material tokenRim = CopyMat("Assets/BackgroundAssets/Coins/Coin_Gold.mat", "M_CurveToken_Rim");
            Material tokenFace = CopyMat("Assets/BackgroundAssets/Coins/Coin_Face.mat", "M_CurveToken_Face");
            var tokenCols = new[] { new Color(1f, 0.36f, 0.68f, 1f), new Color(1f, 0.82f, 0.92f, 1f) };
            var tokenMats = new[] { tokenRim, tokenFace };
            for (int i = 0; i < 2; i++)
            {
                Material m = tokenMats[i];
                if (m == null) continue;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tokenCols[i]);
                if (m.HasProperty("_Color")) m.SetColor("_Color", tokenCols[i]);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", tokenCols[i] * 0.6f);
                EditorUtility.SetDirty(m);
            }
            track.tokenMaterials = tokenMats;

            // shards
            var shardsGo = new GameObject("Shards");
            var shards = shardsGo.AddComponent<CurveShards>();
            shards.material = shard;

            // runner: the default Totem (eye block) - mesh + materials only, none of the main game's scripts
            var runnerGo = new GameObject("Runner");
            var runner = runnerGo.AddComponent<CurveRunner>();
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(runnerGo.transform, false);
            bodyGo.transform.localScale = Vector3.one;   // the regular levels' Totem: a 1-unit cube as wide as the beam (CurveRunner.totemScale)
            bodyGo.AddComponent<MeshFilter>().sharedMesh = totemMesh != null ? totemMesh : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var bodyR = bodyGo.AddComponent<MeshRenderer>();
            bodyR.sharedMaterial = totemMat;
            bodyR.shadowCastingMode = ShadowCastingMode.Off;
            var eyeRoot = new GameObject("EyeRoot");
            eyeRoot.transform.SetParent(bodyGo.transform, false);
            Transform eyeWhite = Disc(eyeRoot.transform, "EyeWhite", cylinder, eyeWhiteMat, new Vector3(0f, 0.02f, 0.53f), new Vector3(0.62f, 0.05f, 0.62f));
            Transform pupil = Disc(eyeRoot.transform, "Pupil", cylinder, pupilMat, new Vector3(0f, 0.02f, 0.57f), new Vector3(0.36f, 0.09f, 0.36f));
            var trail = runnerGo.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMat;
            trail.time = 0.32f;
            trail.minVertexDistance = 0.12f;
            trail.widthMultiplier = 0.5f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(th.trailA, 0f), new GradientColorKey(th.trailB, 0.5f), new GradientColorKey(th.trailC, 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = grad;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            runner.track = track;
            runner.shards = shards;
            runner.body = bodyGo.transform;
            runner.bodyRenderer = bodyR;
            runner.eyeRoot = eyeRoot.transform;
            runner.pupil = pupil;
            runner.trail = trail;
            _ = eyeWhite;

            // camera rig
            var rigGo = new GameObject("CameraRig");
            var rig = rigGo.AddComponent<CurveCamera>();
            rigGo.transform.rotation = Quaternion.Euler(35.264f, 45f, 0f);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rigGo.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -60f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 21f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = th.camBg;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.renderShadows = false;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var skyGo = new GameObject("Sky");
            skyGo.transform.SetParent(camGo.transform, false);
            skyGo.AddComponent<MeshFilter>().sharedMesh = quad;
            var skyR = skyGo.AddComponent<MeshRenderer>();
            skyR.sharedMaterial = sky;
            skyR.shadowCastingMode = ShadowCastingMode.Off;
            skyR.receiveShadows = false;
            var skyC = skyGo.AddComponent<CurveSky>();
            skyC.cam = cam;
            if (world == CurveWorld.Bricks) skyGo.SetActive(false);   // Toy Kingdom's painting covers the whole view (no extra full-screen fill)

            if (world == CurveWorld.Swirl)
            {
                var noodlesGo = new GameObject("Squiggles");
                noodlesGo.transform.SetParent(camGo.transform, false);
                var noodles = noodlesGo.AddComponent<CurveNoodles>();
                noodles.cam = cam;
                noodles.material = noodle;
            }
            else
            {
                Material halo = Mat("M_CurveHalo", "CurveLevel/Glow");
                halo.SetColor("_Color", Color.white);
                halo.SetFloat("_Shape", 0f);
                halo.SetFloat("_Softness", 0.32f);
                halo.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
                EditorUtility.SetDirty(halo);
                BuildWorld(th, camGo.transform, cam, prop, propFar, noodle, halo, game);
            }

            if (motes != null && world == CurveWorld.Swirl)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(motes, scene);
                m.transform.SetParent(rigGo.transform, false);
                m.transform.localPosition = Vector3.zero;
            }

            rig.game = game;
            rig.runner = runner;
            rig.track = track;
            rig.cam = cam;

            // light + post (level 2's volume profile)
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = th.sun;
            sun.intensity = 0.85f;
            sun.shadows = LightShadows.None;
            sunGo.transform.rotation = Quaternion.Euler(50f, 330f, 0f);
            var fill = new GameObject("CoinFill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(1f, 0.93f, 0.8f);
            fill.intensity = 0.6f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(35f, 45f, 0f);

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volumeProfile;

            // HUD
            var hudGo = new GameObject("HUD");
            var hud = hudGo.AddComponent<CurveHud>();
            hud.scoreFont = scoreFont;
            hud.labelFont = labelFont;

            game.track = track;
            game.runner = runner;
            game.cameraRig = rig;
            game.hud = hud;
            game.sound = sound;
            game.shards = shards;
            game.fogColour = th.fog;
            game.questId = th.questId;

            // rescue quest (prototype): 40 legs, the cage finale, its own HUD; the old endless HUD stays for the stress tools
            game.questMode = true;
            var questGo = new GameObject("QuestHUD");
            var qhud = questGo.AddComponent<CurveQuestHud>();
            qhud.titleFont = scoreFont;
            qhud.bodyFont = labelFont;
            game.questHud = qhud;
            var life = rigGo.AddComponent<CurveLife>();
            life.track = track;
            life.cam = cam;
            if (world != CurveWorld.Swirl) { life.blocks = 0; life.lanterns = 0; life.starEvery = world == CurveWorld.Donut || world == CurveWorld.Paper ? 4f : 9999f; }
            game.life = life;

            EditorSceneManager.MarkSceneDirty(scene);
            bool ok = EditorSceneManager.SaveScene(scene, scenePath);
            if (previousActive.IsValid() && previousActive.isLoaded) SceneManager.SetActiveScene(previousActive);
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.Refresh();
            Debug.Log(ok ? "[CurveLevel] Built " + scenePath + " (not in the build list; other scenes untouched)." : "[CurveLevel] Could not save " + scenePath);
        }

        // ---------------------------------------------------------------- a side quest's world (everything behind the track)

        static CurveFloaters Floaters(Transform cam, Camera c, string name, CurveWorld w, Material m, int count, float depth, Vector2 scale, Vector2 parallax, float clear, int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(cam, false);
            var f = go.AddComponent<CurveFloaters>();
            f.cam = c; f.material = m; f.world = w; f.count = count; f.depth = depth; f.scale = scale; f.parallax = parallax; f.clearMiddle = clear; f.seed = seed;
            return f;
        }

        static CurveDrift Drift(Transform cam, Camera c, string name, Material m, int count, float depth, Vector2 size, CurveDrift.Shape shape, Vector2 fall, Color[] palette, float alpha, float hdr, float twinkle, int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(cam, false);
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            var d = go.AddComponent<CurveDrift>();
            d.cam = c; d.count = count; d.depth = depth; d.size = size; d.shape = shape; d.fall = fall; d.palette = palette; d.alpha = alpha; d.hdr = hdr; d.twinkle = twinkle; d.seed = seed;
            return d;
        }

        static void BuildWorld(Theme th, Transform camT, Camera cam, Material prop, Material propFar, Material noodle, Material halo, CurveGame game)
        {
            switch (th.world)
            {
                case CurveWorld.Donut:
                    Floaters(camT, cam, "DonutsFar", CurveWorld.Donut, propFar, 8, 165f, new Vector2(1.3f, 2.2f), new Vector2(0.12f, 0.22f), 0f, 5);
                    Floaters(camT, cam, "DonutsNear", CurveWorld.Donut, prop, 5, 135f, new Vector2(2.6f, 4f), new Vector2(0.32f, 0.48f), 0.35f, 9);
                    Drift(camT, cam, "Speckles", noodle, 170, 175f, new Vector2(0.035f, 0.09f), CurveDrift.Shape.Square, new Vector2(0.01f, 0.05f),
                        new[] { Color.white, new Color(1f, 0.9f, 0.95f) }, 0.75f, 1f, 0.55f, 4);
                    Drift(camT, cam, "Crumbs", noodle, 55, 125f, new Vector2(0.1f, 0.2f), CurveDrift.Shape.Bar, new Vector2(0.25f, 0.6f),
                        new[] { H("FFE14D"), H("33C7FF"), H("FF4FA3"), H("FFFFFF"), H("7CFF6B"), H("FF6A2B") }, 0.9f, 1.2f, 0f, 6);
                    break;
                case CurveWorld.Noel:
                {
                    var far = Floaters(camT, cam, "NeonFar", CurveWorld.Noel, propFar, 13, 165f, new Vector2(1.1f, 1.9f), new Vector2(0.12f, 0.22f), 0f, 3);
                    far.haloMaterial = halo; far.haloAlpha = 0.4f; far.haloScale = 3f;
                    var near = Floaters(camT, cam, "NeonNear", CurveWorld.Noel, prop, 7, 135f, new Vector2(2f, 3f), new Vector2(0.32f, 0.48f), 0.35f, 8);
                    near.haloMaterial = halo; near.haloAlpha = 0.6f; near.haloScale = 2.8f;
                    Drift(camT, cam, "Snow", noodle, 90, 128f, new Vector2(0.08f, 0.2f), CurveDrift.Shape.Diamond, new Vector2(0.4f, 0.9f),
                        new[] { Color.white, new Color(1f, 0.92f, 0.96f) }, 0.85f, 1f, 0f, 5);
                    Drift(camT, cam, "Sparkles", noodle, 46, 150f, new Vector2(0.1f, 0.24f), CurveDrift.Shape.Diamond, new Vector2(0.02f, 0.08f),
                        new[] { H("FFE36E"), H("FF7AD9"), H("7DF9FF"), H("7CFF9B"), H("FF5D6E") }, 1f, 1f, 0.85f, 7);
                    break;
                }
                case CurveWorld.Blocks:
                {
                    var go = new GameObject("BlockGame");
                    go.transform.SetParent(camT, false);
                    var bg = go.AddComponent<CurveBlockGame>();
                    // the game fills the whole view behind everything, faded toward the sky: a quiet picture, never on the legs
                    Material board = Mat("M_CurveBoard_Blocks", "CurveLevel/Prop");
                    board.CopyPropertiesFromMaterial(prop);
                    board.SetFloat("_Dim", 0.08f);
                    board.SetColor("_DimColor", th.skyMid);
                    board.SetFloat("_Spec", 0f);
                    board.SetFloat("_Rim", 0f);
                    EditorUtility.SetDirty(board);
                    bg.cam = cam; bg.game = game; bg.material = board;
                    bg.backdrop = th.skyMid;
                    bg.fade = 0.58f;
                    Floaters(camT, cam, "PiecesFar", CurveWorld.Blocks, propFar, 6, 160f, new Vector2(0.6f, 1f), new Vector2(0.12f, 0.22f), 0f, 4);
                    var paint = new Color[QuestProps.BlockPaint.Length + 1];
                    for (int i = 0; i < QuestProps.BlockPaint.Length; i++) { paint[i] = QuestProps.BlockPaint[i]; paint[i].a = 1f; }
                    paint[paint.Length - 1] = new Color(0.85f, 0.85f, 0.85f, 1f);
                    var px = Drift(camT, cam, "Pixels", noodle, 26, 140f, new Vector2(0.14f, 0.3f), CurveDrift.Shape.Square, new Vector2(0.15f, 0.45f), paint, 0.85f, 1f, 0f, 9);
                    px.spin = Vector2.zero;
                    px.sway = 0f;
                    break;
                }
                case CurveWorld.Bricks:
                {
                    // Toy Kingdom's own assets: its backdrop painting + floating bricks / brick stacks (the game assembly's TkQuestWorld)
                    System.Type tk = System.Type.GetType("TkQuestWorld, Assembly-CSharp");
                    if (tk == null) { Debug.LogWarning("[CurveLevel] TkQuestWorld not found - Brick Skies has no backdrop."); break; }
                    var go = new GameObject("ToyKingdomWorld");
                    go.transform.SetParent(camT, false);
                    var comp = go.AddComponent(tk);
                    var so = new SerializedObject(comp);
                    so.FindProperty("cam").objectReferenceValue = cam;
                    so.FindProperty("runner").objectReferenceValue = Object.FindFirstObjectByType<CurveRunner>()?.transform;
                    so.FindProperty("backdropMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/ToyKingdomCheckpoint/Materials/M_Tk_Backdrop.mat");
                    so.FindProperty("propMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/ToyKingdomCheckpoint/Materials/M_Tk_Prop.mat");
                    so.ApplyModifiedPropertiesWithoutUndo();
                    break;
                }
                case CurveWorld.Paper:
                {
                    Floaters(camT, cam, "PaperFar", CurveWorld.Paper, propFar, 10, 165f, new Vector2(1.3f, 2.2f), new Vector2(0.12f, 0.22f), 0f, 6);
                    Floaters(camT, cam, "PaperNear", CurveWorld.Paper, prop, 6, 135f, new Vector2(2.4f, 3.4f), new Vector2(0.32f, 0.48f), 0.35f, 10);
                    var go = new GameObject("Flyers");
                    go.transform.SetParent(camT, false);
                    var fl = go.AddComponent<CurveFlyers>();
                    fl.cam = cam; fl.material = prop; fl.depth = 132f;
                    Drift(camT, cam, "Twinkles", noodle, 50, 170f, new Vector2(0.08f, 0.18f), CurveDrift.Shape.Diamond, new Vector2(0.02f, 0.08f),
                        new[] { H("FFA62B"), H("FFD84D"), Color.white }, 0.9f, 1.3f, 0.45f, 11);
                    break;
                }
            }
        }

        // the map islands render with this (Resources, so the journey menu can load it)
        static void IslandMaterial()
        {
            const string dir = Root + "/Quest/Resources";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Root + "/Quest", "Resources");
            string path = dir + "/M_QuestIsland.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("CurveLevel/Prop");
            if (m == null) { m = new Material(sh) { name = "M_QuestIsland" }; AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Ambient", 0.7f);
            m.SetFloat("_Diffuse", 0.5f);
            m.SetFloat("_Spec", 0.35f);
            m.SetFloat("_Rim", 0.2f);
            m.SetFloat("_GlowBoost", 2f);
            EditorUtility.SetDirty(m);
        }

        static VolumeProfile Profile(string name, Theme th)
        {
            string path = MatDir + "/" + name + ".asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            foreach (VolumeComponent c in p.components.ToArray()) { AssetDatabase.RemoveObjectFromAsset(c); Object.DestroyImmediate(c, true); }
            p.components.Clear();
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(th.bloomThreshold);
            bloom.intensity.Override(th.bloom);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(th.bloomTint);
            bloom.highQualityFiltering.Override(false);   // mobile
            bloom.maxIterations.Override(5);
            var vig = p.Add<Vignette>(true);
            vig.color.Override(th.vignetteColour);
            vig.intensity.Override(th.vignette);
            vig.smoothness.Override(0.45f);
            var grain = p.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(th.grain);
            grain.response.Override(0.7f);
            var adj = p.Add<ColorAdjustments>(true);
            adj.contrast.Override(th.contrast);
            adj.saturation.Override(th.saturation);
            foreach (VolumeComponent c in p.components) { c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, p); }
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        [MenuItem("Tools/Curve Level/Open Curve Scene")]
        public static void Open()
        {
            if (!File.Exists(ScenePath)) Build(CurveWorld.Swirl);
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        static Transform Disc(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        static Material Mat(string name, string shaderName)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find(shaderName);
            if (sh == null) Debug.LogError("[CurveLevel] Shader not found: " + shaderName);
            if (m == null)
            {
                m = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (sh != null && m.shader != sh) m.shader = sh;
            return m;
        }

        static Material CopyMat(string source, string name)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            if (!AssetDatabase.CopyAsset(source, path)) return null;
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }
    }
}
