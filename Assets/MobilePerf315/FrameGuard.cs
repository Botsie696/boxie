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
/// WHEN   (12-08) a step is only put in force on a still screen (death / retry, pause, curtain, splash, scene load):
///        SSAO + soft-shadow quality are shader keywords, and switching them mid-run froze iPhones 0.5-2 s while the
///        full leg shader recompiled (it landed at the first obstacle leg of every level). Never mid-run.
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
    // 3.16 (2026-12-08) keeps its own memory: it is much lighter (SRP-batched legs), so a phone that had to step down
    // in 3.15 starts 3.16 on the full look and only steps down again if 3.16 itself needs it.
    static string PrefKey => Scene316.InBuild || Scene316.Active ? "Perf.FrameGuard316Step" : "Perf.FrameGuard2Step";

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
    /// <summary>3.16: a slow window only lowers the look when the GPU was busy for at least this share of the frame.</summary>
    public static float CpuBoundGpuShare = 0.8f;

    static bool Applies(string scene) => GameLaunchRequest.IsGameScene(scene) || scene == Tut313Replay.Scene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Step = 0; AppliedStep = 0; DeferredSwitches = 0; }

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
    CubeRailRunner runner;

    // 12-08 (user, iPhone: "before the first obstacle leg the screen is frozen for 0.5-2 s ... many scenes"): SSAO quality
    // and soft-shadow quality are SHADER KEYWORDS. Switching them mid-run makes every lit shader on screen need a new
    // variant at once - on iPhone that includes the full leg shader (one huge Metal program), compiled on the spot =
    // a frozen screen. The guard's first step-down landed ~10-16 s into a fresh level (settle 4 s + two 3 s windows), i.e.
    // right at the first obstacle leg, in every level. Now a step only takes effect while the screen is still (death /
    // retry screen, pause, curtain, splash, scene load) - the render scale too (below 1.0 it brings in the upscale pass
    // and new render targets). Step = what the guard wants; AppliedStep = what is in force.
    /// <summary>Old behaviour: steps switch mid-run.</summary>
    public static bool LiveShaderSwitch = false;
    /// <summary>The step whose settings are in force (Step waits for a still screen to become this).</summary>
    public static int AppliedStep { get; private set; }
    int applied = -1;
    bool ShaderPending => applied != Step;
    public static int DeferredSwitches;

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
        runner = FindFirstObjectByType<CubeRailRunner>();
        if (zones != null) { zones.DoorCrossed += OnDoor; zones.OpeningRestored += OnRestart; }
    }

    void OnDisable()
    {
        if (zones != null) { zones.DoorCrossed -= OnDoor; zones.OpeningRestored -= OnRestart; }
        if (pipeline == null) return;
        int keep = sessionMax;
        Step = 0;
        ApplySettings(force: true);   // the scene is ending: the next one starts on the full look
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
        if (ShaderPending && StillMoment())
        {
            ApplyNow();
            DeferredSwitches++;
            if (Debug.isDebugBuild) Debug.Log("[FrameGuard] shader-side settings switched on a still screen -> step " + Step);
        }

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
        // 3.16 (2026-12-08, user: Android "does not look the same as iOS ... can't compromise there"): every step lowers
        // what the GPU draws (SSAO, soft shadows, resolution), which does nothing for a phone whose MAIN THREAD is the
        // slow part - it only made the game look worse. When the phone reports GPU time and the GPU had a clear margin
        // in the slow window, the look stays as it is (heat floors still apply). No GPU time reported = as before.
        if (slow && Scene316.On && gpuCount > 0 && gpuSum / gpuCount < CpuBoundGpuShare * frame * 1000f)
        {
            slow = false;
            if (Debug.isDebugBuild) Debug.Log("[FrameGuard] slow " + (1f / frame).ToString("F0") + " fps but the GPU is not the limit (gpu "
                                              + (gpuSum / gpuCount).ToString("F1") + " ms): look kept");
        }
        bool gpuOk = gpuCount == 0 || gpuSum / gpuCount < 0.8f * 1000f / target;
        bool good = frame < goodFactor / target && gpuOk && DeviceThermal.Level <= 1;

        slowWindows = slow ? slowWindows + 1 : 0;
        goodWindows = good ? goodWindows + 1 : 0;
        // a shader-side step still waiting for a still screen: no further step down until it is in (it has not had
        // its chance to help yet, and the next step would be the resolution)
        if (slowWindows >= slowWindowsToStep && fpsStep < MaxStep && !ShaderPending)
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

    float WantedScale => AppliedStep >= 4 ? Mathf.Min(origScale, 0.85f) : AppliedStep >= 3 ? Mathf.Min(origScale, 0.9f) : origScale;

    // Pixel level: point upscaling = its own low-res look is in force; it restores the scale it found when it ends.
    bool PixelLookOwnsScale => pipeline.upscalingFilter == UpscalingFilterSelection.Point;

    void KeepRenderScale()
    {
        if (AppliedStep < 3 || pipeline == null || PixelLookOwnsScale) return;
        float want = WantedScale;
        if (Mathf.Abs(pipeline.renderScale - want) > 0.001f) pipeline.renderScale = want;
    }

    // The screen does not move (or nobody is playing): a shader compile here is not seen as a freeze.
    bool StillMoment()
    {
        if (SplashGate.Holding || SceneCurtain.Up) return true;
        if (TutorialManager.Running) return false;   // its world-waits look still but a tap is due
        if (Time.timeScale <= 0.0001f) return true;  // pause
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        return runner == null || runner.IsGameOver;
    }

    void ApplySettings(bool force = false)
    {
        if (force || applied < 0 || LiveShaderSwitch || StillMoment()) ApplyNow();
    }

    void ApplyNow()
    {
        applied = Step;
        AppliedStep = Step;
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
