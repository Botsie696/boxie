using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// iOS safety net for phones that can't hold the frame rate. Every phone starts on the game's full settings (exactly what
/// the PC shows). Only if a phone stays clearly below its target frame rate (60 fps: below ~52) for two 3-second windows
/// in a row does it step down ONE notch, then it watches again:
///   step 1  SSAO blur High (bilateral) -> Medium (gaussian), SSAO samples Medium -> Low      (barely visible)
///   step 2  + render scale 0.9 (bilinear upscale), soft shadows Medium -> Low
///   step 3  + render scale 0.8
/// Short hitches (doors, loads) do not count: each window drops its slowest 10% of frames. Paused time is not measured.
/// It never steps back up during a session. The next session starts one step better than the last one ended, so a phone
/// that was only warm once climbs back to full quality.
///
/// Game scenes only (3.12 / 3.14 / 3.15 and the 3.13 tutorial), iOS player only (EditorTest = true tries it in the editor).
/// Everything is changed at runtime and put back in OnDisable, so the assets on disk never change.
/// The Pixel level sets the render scale itself while its look is in force (point upscaling); the guard leaves the render
/// scale alone then and puts its own back afterwards.
/// </summary>
[DefaultExecutionOrder(-9000)]
[DisallowMultipleComponent]
public class IosFrameGuard : MonoBehaviour
{
    /// <summary>Editor only: set before entering Play to run the guard there too.</summary>
    public static bool EditorTest;
    /// <summary>The step in force (0 = full quality).</summary>
    public static int Step { get; private set; }
    public const int MaxStep = 3;
    const string PrefKey = "Perf.FrameGuardStep";

    public float windowSeconds = 3f;
    [Tooltip("Slow when the window's frame time is above target x this (60 fps: 1.15 -> 19.2 ms, about 52 fps).")]
    public float slowFactor = 1.15f;
    public int slowWindowsToStep = 2;
    public float settleSeconds = 4f;

    static bool Applies(string scene) => GameLaunchRequest.IsGameScene(scene) || scene == Tut313Replay.Scene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Step = 0; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool ios = Application.platform == RuntimePlatform.IPhonePlayer || (Application.isEditor && EditorTest);
        if (!ios || mode != LoadSceneMode.Single || !Applies(scene.name)) return;
        var go = new GameObject("IosFrameGuard");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<IosFrameGuard>();
    }

    UniversalRenderPipelineAsset pipeline;
    float origScale;
    bool scaleSet;
    PropertyInfo softProp;
    object origSoft;
    struct SsaoSaved { public object settings; public FieldInfo blur, samples; public object blurWas, samplesWas; }
    readonly List<SsaoSaved> ssao = new List<SsaoSaved>();

    readonly List<float> samples = new List<float>(256);
    float windowStart, holdUntil;
    int slowWindows, sessionMax;

    void OnEnable()
    {
        pipeline = UniversalRenderPipeline.asset;
        if (pipeline == null) { enabled = false; return; }
        origScale = pipeline.renderScale;
        softProp = typeof(UniversalRenderPipelineAsset).GetProperty("softShadowQuality", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        origSoft = softProp != null ? softProp.GetValue(pipeline) : null;
        CaptureSsao();
        int start = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0) - 1, 0, MaxStep);
        sessionMax = start;
        Apply(start);
        holdUntil = Time.unscaledTime + settleSeconds;
        ResetWindow();
    }

    void OnDisable()
    {
        if (pipeline == null) return;
        Apply(0);
        PlayerPrefs.SetInt(PrefKey, sessionMax);
    }

    // ------------------------------------------------------------------ measuring

    void ResetWindow() { samples.Clear(); windowStart = Time.unscaledTime; }

    void Update()
    {
        KeepRenderScale();
        if (Time.timeScale <= 0.0001f || Time.unscaledTime < holdUntil) { ResetWindow(); return; }
        samples.Add(Time.unscaledDeltaTime);
        if (Time.unscaledTime - windowStart < windowSeconds) return;

        samples.Sort();
        int n = Mathf.Max(1, Mathf.FloorToInt(samples.Count * 0.9f));   // the slowest 10% (hitches) do not count
        float sum = 0f;
        for (int i = 0; i < n; i++) sum += samples[i];
        float frame = sum / n;
        float fps = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60f;
        bool slow = frame > slowFactor / fps;
        slowWindows = slow ? slowWindows + 1 : 0;
        if (slowWindows >= slowWindowsToStep && Step < MaxStep)
        {
            Apply(Step + 1);
            sessionMax = Mathf.Max(sessionMax, Step);
            slowWindows = 0;
            holdUntil = Time.unscaledTime + 2f;
            if (Debug.isDebugBuild) Debug.Log("[IosFrameGuard] " + (1f / frame).ToString("F0") + " fps -> step " + Step);
        }
        ResetWindow();
    }

    // ------------------------------------------------------------------ settings

    float WantedScale => Step >= 3 ? Mathf.Min(origScale, 0.8f) : Step >= 2 ? Mathf.Min(origScale, 0.9f) : origScale;

    // Pixel level: point upscaling = its own low-res look is in force; it restores the scale it found when it ends.
    bool PixelLookOwnsScale => pipeline.upscalingFilter == UpscalingFilterSelection.Point;

    void KeepRenderScale()
    {
        if (Step < 2 || pipeline == null || PixelLookOwnsScale) return;
        float want = WantedScale;
        if (Mathf.Abs(pipeline.renderScale - want) > 0.001f) pipeline.renderScale = want;
    }

    void Apply(int step)
    {
        Step = Mathf.Clamp(step, 0, MaxStep);
        // the render scale is only touched once a step needs it (and put back after it): until then the Pixel level's
        // own render-scale switching runs exactly as before
        if (!PixelLookOwnsScale && (Step >= 2 || scaleSet)) pipeline.renderScale = WantedScale;
        scaleSet = Step >= 2;
        if (softProp != null && origSoft != null)
            softProp.SetValue(pipeline, Step >= 2 && (int)origSoft > (int)SoftShadowQuality.Low ? (object)SoftShadowQuality.Low : origSoft);
        foreach (SsaoSaved s in ssao)
        {
            if (s.blur != null) s.blur.SetValue(s.settings, Step >= 1 && (int)s.blurWas == 0 ? System.Enum.ToObject(s.blur.FieldType, 1) : s.blurWas);   // High -> Medium
            if (s.samples != null) s.samples.SetValue(s.settings, Step >= 1 && (int)s.samplesWas < 2 ? System.Enum.ToObject(s.samples.FieldType, 2) : s.samplesWas);   // -> Low
        }
    }

    void CaptureSsao()
    {
        ssao.Clear();
        var bf = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        var listField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", bf);
        var datas = listField != null ? listField.GetValue(pipeline) as ScriptableRendererData[] : null;
        if (datas == null) return;
        var seen = new HashSet<object>();
        foreach (ScriptableRendererData d in datas)
        {
            if (d == null) continue;
            foreach (ScriptableRendererFeature f in d.rendererFeatures)
            {
                if (!(f is ScreenSpaceAmbientOcclusion)) continue;
                object settings = f.GetType().GetField("m_Settings", bf)?.GetValue(f);
                if (settings == null || !seen.Add(settings)) continue;
                var blur = settings.GetType().GetField("BlurQuality", bf);
                var smp = settings.GetType().GetField("Samples", bf);
                ssao.Add(new SsaoSaved
                {
                    settings = settings,
                    blur = blur != null && blur.FieldType.IsEnum ? blur : null,
                    samples = smp != null && smp.FieldType.IsEnum ? smp : null,
                    blurWas = blur != null ? blur.GetValue(settings) : null,
                    samplesWas = smp != null ? smp.GetValue(settings) : null,
                });
            }
        }
    }
}
