using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Adaptive quality for iPhone AND Android (2026-12-06, replaces the iOS-only IosFrameGuard). User: "if performance is
/// good we get the same stuff as now; only when fps drops do we take measures, so fps won't drop ... never downgrade the
/// resolution to a point it looks horrible; the game should look exactly as it does on PC and iPhone."
///
/// Every phone starts on the full settings. The guard only steps down when the phone shows it needs to, one notch at a
/// time, least visible first, and steps back UP when it has recovered:
///   step 1  cheaper noise in the painted skies / paper passes (NoiseLut: the same look, applied at the next door or
///           restart, never mid-level) + SSAO blur High -> Medium, samples -> Low          (no visible change)
///   step 2  + soft shadows Low                                                             (barely visible)
///   step 3  + render scale 0.9                                                             (slightly softer)
///   step 4  + render scale 0.85 - the floor: never lower than this
/// Nothing else changes at any step: same assets, textures, props, random villages, leg designs, effects, frame rate.
///
/// DOWN   frame rate: two 3 s windows in a row below ~52 fps (60 fps target; the slowest 10% of frames - door hitches,
///        loads - do not count).  Heat (DeviceThermal): "serious" holds at least step 1, "critical" at least step 2 -
///        heat alone never lowers the resolution, so a phone that holds 60 fps keeps it.
/// UP     after upWindows good windows in a row (>= ~57 fps, GPU under 80% of the frame when the phone reports GPU time,
///        heat at most "fair"). A step that has to come back down soon after doubles the wait (no flip-flopping).
/// NEXT LAUNCH starts one step better than the last one ended, so a phone that was only warm once returns to full.
///
/// Game scenes only (3.12 / 3.14 / 3.15 and the tutorial scene); iOS and Android players (EditorTest = true runs it in
/// the editor; ForceStep pins a step there). All changes are at run time and put back in OnDisable: the pipeline assets
/// on disk never change. The Pixel level sets the render scale itself while its look is on (point upscaling); the guard
/// leaves the scale alone then.
/// </summary>
[DefaultExecutionOrder(-9000)]
[DisallowMultipleComponent]
public class FrameGuard : MonoBehaviour
{
    /// <summary>Editor only: set before entering Play to run the guard there too.</summary>
    public static bool EditorTest;
    /// <summary>Editor / tests: pin this step (-1 = off).</summary>
    public static int ForceStep = -1;
    /// <summary>The step in force (0 = full quality).</summary>
    public static int Step { get; private set; }
    public const int MaxStep = 4;
    const string PrefKey = "Perf.FrameGuard2Step";

    public float windowSeconds = 3f;
    [Tooltip("Slow when the window's frame time is above target x this (60 fps: 1.15 -> 19.2 ms, about 52 fps).")]
    public float slowFactor = 1.15f;
    [Tooltip("Good when the window's frame time is under target x this (60 fps: 1.06 -> about 57 fps).")]
    public float goodFactor = 1.06f;
    public int slowWindowsToStep = 2;
    [Tooltip("Good windows in a row before stepping back up (8 x 3 s = 24 s). Doubles after a step up that did not hold.")]
    public int upWindows = 8;
    public int maxUpWindows = 64;
    [Tooltip("A step down within this many seconds of a step up means the step up did not hold.")]
    public float probationSeconds = 30f;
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
        bool phone = Application.platform == RuntimePlatform.IPhonePlayer || Application.platform == RuntimePlatform.Android
                     || (Application.isEditor && EditorTest);
        if (!phone || mode != LoadSceneMode.Single || !Applies(scene.name)) return;
        var go = new GameObject("FrameGuard");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<FrameGuard>();
    }

    UniversalRenderPipelineAsset pipeline;
    float origScale;
    bool scaleSet;
    PropertyInfo softProp;
    object origSoft;
    struct SsaoSaved { public object settings; public FieldInfo blur, samples; public object blurWas, samplesWas; }
    readonly List<SsaoSaved> ssao = new List<SsaoSaved>();
    PortalZoneController zones;

    readonly List<float> samples = new List<float>(256);
    readonly FrameTiming[] timing = new FrameTiming[1];
    bool gpuTiming;
    float gpuSum; int gpuCount;
    float windowStart, holdUntil, lastUpAt = -999f;
    int fpsStep, slowWindows, goodWindows, upNeeded, sessionMax;

    void OnEnable()
    {
        pipeline = UniversalRenderPipeline.asset;
        if (pipeline == null) { enabled = false; return; }
        origScale = pipeline.renderScale;
        softProp = typeof(UniversalRenderPipelineAsset).GetProperty("softShadowQuality", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        origSoft = softProp != null ? softProp.GetValue(pipeline) : null;
        CaptureSsao();
        gpuTiming = FrameTimingManager.IsFeatureEnabled();
        upNeeded = Mathf.Max(1, upWindows);
        fpsStep = Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0) - 1, 0, MaxStep);
        sessionMax = fpsStep;
        DeviceThermal.Poll();
        Apply();
        NoiseLut.Apply();   // a run start: nobody sees the noise switch here
        holdUntil = Time.unscaledTime + settleSeconds;
        ResetWindow();
    }

    void Start()
    {
        zones = FindFirstObjectByType<PortalZoneController>();
        if (zones != null) { zones.DoorCrossed += OnDoor; zones.OpeningRestored += OnRestart; }
    }

    void OnDisable()
    {
        if (zones != null) { zones.DoorCrossed -= OnDoor; zones.OpeningRestored -= OnRestart; }
        if (pipeline == null) return;
        int keep = sessionMax;
        Step = 0;
        ApplySettings();
        PlayerPrefs.SetInt(PrefKey, keep);
    }

    // The look wipe brings a new world, and a restart starts a fresh run: the moments the noise may switch.
    void OnDoor(int portal) => NoiseLut.Apply();
    void OnRestart() => NoiseLut.Apply();

    // ------------------------------------------------------------------ measuring

    void ResetWindow() { samples.Clear(); gpuSum = 0f; gpuCount = 0; windowStart = Time.unscaledTime; }

    void Update()
    {
        KeepRenderScale();
        DeviceThermal.Poll();
        if (ThermalFloor() > Step || (ForceStep >= 0 && ForceStep != Step)) Apply();   // heat rose (or a test pin): at once

        if (Time.timeScale <= 0.0001f || Time.unscaledTime < holdUntil) { ResetWindow(); return; }
        samples.Add(Time.unscaledDeltaTime);
        if (gpuTiming)
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0.0) { gpuSum += (float)timing[0].gpuFrameTime; gpuCount++; }
        }
        if (Time.unscaledTime - windowStart < windowSeconds) return;

        samples.Sort();
        int n = Mathf.Max(1, Mathf.FloorToInt(samples.Count * 0.9f));   // the slowest 10% (hitches) do not count
        float sum = 0f;
        for (int i = 0; i < n; i++) sum += samples[i];
        float frame = sum / n;
        float target = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60f;
        bool slow = frame > slowFactor / target;
        bool gpuOk = gpuCount == 0 || gpuSum / gpuCount < 0.8f * 1000f / target;
        bool good = frame < goodFactor / target && gpuOk && DeviceThermal.Level <= 1;

        slowWindows = slow ? slowWindows + 1 : 0;
        goodWindows = good ? goodWindows + 1 : 0;
        if (slowWindows >= slowWindowsToStep && fpsStep < MaxStep)
        {
            if (Time.unscaledTime - lastUpAt < probationSeconds) upNeeded = Mathf.Min(maxUpWindows, upNeeded * 2);   // the step up did not hold
            fpsStep++;
            Changed("slow " + (1f / frame).ToString("F0") + " fps");
        }
        else if (goodWindows >= upNeeded && Step > 0)   // fps step, or a heat floor the phone has cooled out of
        {
            if (fpsStep > 0) fpsStep--;
            lastUpAt = Time.unscaledTime;
            Changed("recovered " + (1f / frame).ToString("F0") + " fps" + (gpuCount > 0 ? ", gpu " + (gpuSum / gpuCount).ToString("F1") + " ms" : ""));
        }
        ResetWindow();
    }

    void Changed(string why)
    {
        slowWindows = goodWindows = 0;
        Apply();
        sessionMax = Mathf.Max(sessionMax, fpsStep);
        holdUntil = Time.unscaledTime + 2f;
        if (Debug.isDebugBuild) Debug.Log("[FrameGuard] " + why + " -> step " + Step + " (heat " + DeviceThermal.Level + ")");
    }

    // ------------------------------------------------------------------ settings

    static int ThermalFloor() => DeviceThermal.Level >= 3 ? 2 : DeviceThermal.Level >= 2 ? 1 : 0;

    void Apply()
    {
        Step = ForceStep >= 0 ? Mathf.Clamp(ForceStep, 0, MaxStep) : Mathf.Clamp(Mathf.Max(fpsStep, ThermalFloor()), 0, MaxStep);
        ApplySettings();
    }

    float WantedScale => Step >= 4 ? Mathf.Min(origScale, 0.85f) : Step >= 3 ? Mathf.Min(origScale, 0.9f) : origScale;

    // Pixel level: point upscaling = its own low-res look is in force; it restores the scale it found when it ends.
    bool PixelLookOwnsScale => pipeline.upscalingFilter == UpscalingFilterSelection.Point;

    void KeepRenderScale()
    {
        if (Step < 3 || pipeline == null || PixelLookOwnsScale) return;
        float want = WantedScale;
        if (Mathf.Abs(pipeline.renderScale - want) > 0.001f) pipeline.renderScale = want;
    }

    void ApplySettings()
    {
        NoiseLut.Want = Step >= 1;   // in force at the next door / restart
        // the render scale is only touched once a step needs it (and put back after): until then the Pixel level's own
        // render-scale switching runs exactly as before
        if (!PixelLookOwnsScale && (Step >= 3 || scaleSet)) pipeline.renderScale = WantedScale;
        scaleSet = Step >= 3;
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
