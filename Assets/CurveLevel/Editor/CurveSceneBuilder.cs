using System.IO;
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
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[CurveLevel] Stop Play mode first."); return; }
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Root, "Materials");

            // ---------------------------------------------------------------- materials (own copies; created once, then updated in place)
            Material beam = Mat("M_CurveBeam", "CurveLevel/Beam");
            beam.SetColor("_TopColor", G(CrimsonTopLin));
            beam.SetColor("_LeftColor", G(CrimsonLeftLin));
            beam.SetColor("_RightColor", G(CrimsonRightLin));
            beam.SetColor("_BottomColor", G(CrimsonBottomLin));
            beam.SetColor("_EdgeColor", G(CrimsonEdgeLin));
            beam.SetFloat("_EdgeStrength", 0.5f);
            beam.SetFloat("_EdgeWidth", 0.03f);
            beam.SetFloat("_SideSoftness", 0.35f);
            beam.SetColor("_TravelledColor", CrimsonTravelled);

            Material arrow = Mat("M_CurveArrow", "CurveLevel/Arrow");
            arrow.SetColor("_Color", new Color(1.6f, 1.55f, 1.6f, 1f));

            Material hazard = Mat("M_CurveHazard", "CurveLevel/Hazard");
            hazard.SetColor("_GlowColor", new Color(0.5f, 1.6f, 2.2f, 1f));   // electric cyan-white tips (bloom)
            hazard.SetFloat("_GlowPulse", 0.3f);
            hazard.SetFloat("_GlowPower", 2.5f);   // glow only near the tips: the sides keep their light / dark tones (depth)
            hazard.SetFloat("_UseReveal", 1f);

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

            Material sky = Mat("M_CurveSky", "PropLooks/RadialSky");
            sky.SetColor("_TopColor", G(0.016807368f, 0.011612239f, 0.04970655f));
            sky.SetColor("_BottomColor", G(0.043735016f, 0.020288555f, 0.0843762f));
            sky.SetColor("_MidColor", G(0.0423114f, 0.03189602f, 0.099898726f));
            sky.SetColor("_GlowColor", G(0.102241725f, 0.023153357f, 0.11193242f));
            sky.SetColor("_VignetteColor", G(0.017641947f, 0.012983025f, 0.046665072f));
            sky.SetVector("_GlowCenter", new Vector4(0.6f, 0.22f, 0f, 0f));
            sky.SetFloat("_GlowRadius", 0.9f);
            sky.SetFloat("_GlowStrength", 0.8f);
            sky.SetFloat("_GlowFalloff", 1.2f);
            sky.SetFloat("_HazeHeight", 0f);
            sky.SetFloat("_HazeStrength", 0f);
            sky.SetFloat("_Vignette", 0.35f);
            sky.SetFloat("_Rings", 0f);
            sky.SetFloat("_RingCount", 9f);
            sky.SetFloat("_Grain", 0.02f);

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
            foreach (Material m in new[] { beam, arrow, hazard, shadow, shard, noodle, trailMat, sky }) EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            // ---------------------------------------------------------------- borrowed (read only)
            var volumeProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/PropCameraLooks/LookTransition/Looks/Profiles/MainScene prop camera 1_Volume.asset");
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
            Scene existing = SceneManager.GetSceneByPath(ScenePath);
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

            // track
            var trackGo = new GameObject("CurveTrack");
            var track = trackGo.AddComponent<CurveTrack>();
            track.beamMaterial = beam;
            track.arrowMaterial = arrow;
            track.hazardMaterial = hazard;
            track.shadowMaterial = shadow;
            track.hazardBody = new Color(0.06f, 0.62f, 0.84f, 1f);   // electric cyan: opposite the crimson beam
            track.coinMesh = coinMesh;
            track.coinMaterials = new[] { coinGold, coinFace };

            // shards
            var shardsGo = new GameObject("Shards");
            var shards = shardsGo.AddComponent<CurveShards>();
            shards.material = shard;

            // runner: the default Totem (eye block) - mesh + materials only, none of the main game's scripts
            var runnerGo = new GameObject("Runner");
            var runner = runnerGo.AddComponent<CurveRunner>();
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(runnerGo.transform, false);
            bodyGo.transform.localScale = Vector3.one * 0.7f;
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
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.95f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.65f), 0.5f), new GradientColorKey(new Color(0.55f, 0.3f, 0.8f), 1f) },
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
            cam.backgroundColor = CrimsonCameraBg;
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

            var noodlesGo = new GameObject("Squiggles");
            noodlesGo.transform.SetParent(camGo.transform, false);
            var noodles = noodlesGo.AddComponent<CurveNoodles>();
            noodles.cam = cam;
            noodles.material = noodle;

            if (motes != null)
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
            sun.color = new Color(1f, 0.28f, 0.4f);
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
            game.fogColour = CrimsonSkyTop;

            EditorSceneManager.MarkSceneDirty(scene);
            bool ok = EditorSceneManager.SaveScene(scene, ScenePath);
            if (previousActive.IsValid() && previousActive.isLoaded) SceneManager.SetActiveScene(previousActive);
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.Refresh();
            Debug.Log(ok ? "[CurveLevel] Built " + ScenePath + " (not in the build list; other scenes untouched)." : "[CurveLevel] Could not save " + ScenePath);
        }

        [MenuItem("Tools/Curve Level/Open Curve Scene")]
        public static void Open()
        {
            if (!File.Exists(ScenePath)) Build();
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
