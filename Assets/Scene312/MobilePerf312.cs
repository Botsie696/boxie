using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Mobile performance switches for "MainScene prop camera 3.12" ONLY (and its copy, the 3.13 tutorial scene - see
/// AppliesTo). This component lives in those scenes alone; while it
/// is enabled <see cref="Active"/> is true and the shared scripts (PathBackgroundGenerator, TurnFaceArrows,
/// SpiceRouteCheckpointController) take their optimised code paths. Every other scene never has this component, so
/// Active stays false there and they run exactly the code they always did.
///
/// Render settings below are changed at RUNTIME only and put back in OnDisable (scene unload / leaving Play mode), so the
/// shared pipeline / renderer assets on disk are never modified and MainUi or any other scene sees them untouched.
///
///   Lean screen passes  a checkpoint's full-screen pass (toon ink, pixel art, storybook ink / paper, flower paint,
///                       pencil lines / paper, space oil, spice paper) whose look weight is exactly 0 everywhere on screen
///                       returns its source pixel unchanged - it is switched off for that frame only (no copy, no blit),
///                       and switched back on straight after rendering, so the controllers' own toggles are untouched.
///   Single AA           MSAA off (the camera's FXAA stays): one anti-aliasing instead of two on top of each other.
///   SSAO half res       ambient occlusion computed at half resolution (blurred, so it reads the same).
///   Shadow map 2048     main light shadow map 2048 instead of 4096.
///   Bloom fast filter   bloom's bicubic upsampling off (a top-priority volume overriding only that one switch).
/// </summary>
[DefaultExecutionOrder(-10000)]   // Awake before every other script in the scene, so Active is set before anything builds
[DisallowMultipleComponent]
public class MobilePerf312 : MonoBehaviour
{
    /// <summary>True only while the 3.12 scene's MobilePerf312 is enabled.</summary>
    public static bool Active { get; private set; }

    [Header("Script paths (shared scripts check MobilePerf312.Active)")]
    [Tooltip("Rock backdrop: incremental sight-line checks, binned blocking test, pooled rocks, batched rock materials, no build/destroy loop.")]
    public bool optimiseBackground = true;

    [Header("Rendering (runtime only, restored on disable)")]
    public bool leanScreenPasses = true;
    public bool singleAntiAliasing = true;
    public bool ssaoHalfResolution = true;
    [Tooltip("0 = leave as the quality level has it.")]
    public int shadowMapResolution = 2048;
    public bool bloomFastFilter = true;

    /// <summary>Read by the shared scripts (Active && optimiseBackground).</summary>
    public static bool Background => Active && instance != null && instance.optimiseBackground;

    static MobilePerf312 instance;

    /// <summary>The scene this applies to - and its copy the tutorial (3.13 tutorial), the first scene a new player runs on
    /// a phone, which used to miss every switch below (full MSAA + SSAO, 4096 shadows, the unoptimised backdrop).</summary>
    public const string SceneName = "MainScene prop camera 3.12";
    static bool AppliesTo(string scene) => scene == SceneName || scene == Tut313Replay.Scene || GameLaunchRequest.IsTestCopy(scene);

    // Added at runtime to the 3.12 scene only (so the scene file itself is not touched), and created inside that
    // scene so it goes away with it. Any other scene loading never gets one.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Active = false; instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (!AppliesTo(scene.name) || instance != null) return;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<MobilePerf312>(true) != null) return;   // placed by hand: use that one
        var go = new GameObject("MobilePerf312");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<MobilePerf312>();
    }

    UniversalRenderPipelineAsset pipeline;
    int savedMsaa = -1, savedShadowRes = -1;
    readonly List<(object settings, System.Reflection.FieldInfo field, bool value)> savedSsao = new List<(object, System.Reflection.FieldInfo, bool)>();
    GameObject bloomVolumeGO;
    VolumeProfile bloomProfile;

    // lean passes
    struct Lean { public ScriptableRendererFeature feature; public int look; }
    readonly List<Lean> leanFeatures = new List<Lean>();
    readonly List<ScriptableRendererFeature> switchedOff = new List<ScriptableRendererFeature>();
    readonly List<Vector4> lta = new List<Vector4>(), ltb = new List<Vector4>();
    const int LookToon = 0, LookPixel = 1, LookStory = 2, LookFlower = 3, LookPencil = 4, LookSpace = 5, LookSpice = 6;
    static readonly int LTAId = Shader.PropertyToID("_LTA"), LTBId = Shader.PropertyToID("_LTB");
    static readonly int[] LookIds =
    {
        0,
        Shader.PropertyToID("_PixLook"), Shader.PropertyToID("_SbLook"), Shader.PropertyToID("_FlLook"),
        Shader.PropertyToID("_PcLook"), Shader.PropertyToID("_SpLook"), Shader.PropertyToID("_SrLook"),
    };

    void Awake()
    {
        instance = this;
        Active = enabled;
    }

    void OnEnable()
    {
        instance = this;
        Active = true;
        pipeline = UniversalRenderPipeline.asset;
        ApplyRendering();
        RenderPipelineManager.beginContextRendering += BeforeRender;
        RenderPipelineManager.endContextRendering += AfterRender;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginContextRendering -= BeforeRender;
        RenderPipelineManager.endContextRendering -= AfterRender;
        RestoreLean();
        RestoreRendering();
        if (instance == this) { Active = false; instance = null; }
    }

    // ------------------------------------------------------------------ render settings

    static ScriptableRendererData[] RendererDatas(UniversalRenderPipelineAsset asset)
    {
        var f = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return f != null ? f.GetValue(asset) as ScriptableRendererData[] : null;
    }

    void ApplyRendering()
    {
        if (pipeline == null) return;
        if (singleAntiAliasing && pipeline.msaaSampleCount > 1) { savedMsaa = pipeline.msaaSampleCount; pipeline.msaaSampleCount = 1; }
        if (shadowMapResolution > 0 && pipeline.mainLightShadowmapResolution > shadowMapResolution)
        {
            savedShadowRes = pipeline.mainLightShadowmapResolution;
            pipeline.mainLightShadowmapResolution = shadowMapResolution;
        }

        leanFeatures.Clear();
        ScriptableRendererData[] datas = RendererDatas(pipeline);
        if (datas != null)
            foreach (ScriptableRendererData d in datas)
            {
                if (d == null) continue;
                foreach (ScriptableRendererFeature feat in d.rendererFeatures)
                {
                    if (feat == null) continue;
                    if (ssaoHalfResolution && feat is ScreenSpaceAmbientOcclusion) HalveSsao(feat);
                    int look = LookOf(feat.name);
                    if (look >= 0) leanFeatures.Add(new Lean { feature = feat, look = look });
                }
            }

        if (bloomFastFilter)
        {
            bloomProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            bloomProfile.name = "MobilePerf312 Bloom";
            var bloom = bloomProfile.Add<Bloom>(false);
            bloom.highQualityFiltering.Override(false);
            bloomVolumeGO = new GameObject("MobilePerf312 Volume") { hideFlags = HideFlags.DontSave };
            bloomVolumeGO.transform.SetParent(transform, false);
            var v = bloomVolumeGO.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 10000f;
            v.weight = 1f;
            v.sharedProfile = bloomProfile;
        }
    }

    void HalveSsao(ScriptableRendererFeature feat)
    {
        var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
        var sf = feat.GetType().GetField("m_Settings", bf);
        object settings = sf != null ? sf.GetValue(feat) : null;
        if (settings == null) return;
        var df = settings.GetType().GetField("Downsample", bf);
        if (df == null || df.FieldType != typeof(bool)) return;
        bool was = (bool)df.GetValue(settings);
        if (was) return;
        savedSsao.Add((settings, df, was));
        df.SetValue(settings, true);
    }

    void RestoreRendering()
    {
        if (pipeline != null)
        {
            if (savedMsaa > 0) pipeline.msaaSampleCount = savedMsaa;
            if (savedShadowRes > 0) pipeline.mainLightShadowmapResolution = savedShadowRes;
        }
        savedMsaa = savedShadowRes = -1;
        foreach (var s in savedSsao) s.field.SetValue(s.settings, s.value);
        savedSsao.Clear();
        if (bloomVolumeGO != null) Destroy(bloomVolumeGO);
        if (bloomProfile != null) Destroy(bloomProfile);
        bloomVolumeGO = null; bloomProfile = null;
        leanFeatures.Clear();
    }

    // ------------------------------------------------------------------ lean screen passes

    static int LookOf(string featureName)
    {
        if (string.IsNullOrEmpty(featureName)) return -1;
        if (featureName.StartsWith("ToonInk")) return LookToon;
        if (featureName.StartsWith("PixelArt")) return LookPixel;
        if (featureName.StartsWith("Storybook")) return LookStory;
        if (featureName.StartsWith("FlowerPaint")) return LookFlower;
        if (featureName.StartsWith("Pencil")) return LookPencil;
        if (featureName.StartsWith("SpaceOil")) return LookSpace;
        if (featureName.StartsWith("SpicePaper")) return LookSpice;
        return -1;
    }

    // The shaders skip a pixel when their look amount is below 0.001; the amount on any pixel lies between the
    // weights below (a lerp across the wipe, max'd with an "always" weight), so below 0.001 here = no pixel changes.
    float LookWeight(int look)
    {
        if (look == LookToon)
        {
            lta.Clear(); ltb.Clear();
            Shader.GetGlobalVectorArray(LTAId, lta);
            Shader.GetGlobalVectorArray(LTBId, ltb);
            if (lta.Count <= 15 || ltb.Count <= 15) return 1f;   // unknown: keep the pass
            return Mathf.Max(lta[15].z, ltb[15].z);
        }
        Vector4 v = Shader.GetGlobalVector(LookIds[look]);
        return Mathf.Max(v.x, Mathf.Max(v.y, v.z));
    }

    void BeforeRender(ScriptableRenderContext ctx, List<Camera> cams)
    {
        RestoreLean();
        if (!leanScreenPasses) return;
        for (int i = 0; i < leanFeatures.Count; i++)
        {
            Lean l = leanFeatures[i];
            if (l.feature == null || !l.feature.isActive) continue;
            if (LookWeight(l.look) >= 0.0005f) continue;
            l.feature.SetActive(false);
            switchedOff.Add(l.feature);
        }
    }

    void AfterRender(ScriptableRenderContext ctx, List<Camera> cams) => RestoreLean();

    void RestoreLean()
    {
        for (int i = 0; i < switchedOff.Count; i++) if (switchedOff[i] != null) switchedOff[i].SetActive(true);
        switchedOff.Clear();
    }
}
