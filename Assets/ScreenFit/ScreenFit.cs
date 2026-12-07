using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Phones play PORTRAIT only. Big screens - iPad, an unfolded foldable (iPhone Duo inside, Galaxy Fold), Android tablets -
/// may also turn to LANDSCAPE.
///
/// In landscape every portrait-designed UI (a "Scale With Screen Size" CanvasScaler whose reference is taller than wide,
/// i.e. all of ours: 1080 x 1920) matches the screen HEIGHT, so it keeps its phone proportions (1920 tall, wider) instead of
/// blowing up to fill the width; back in portrait each scaler gets its own setting again. A phone never reaches landscape
/// (locked at launch) and is never "big", so none of this changes anything on a phone.
///
/// Player Settings: Default Orientation = Auto Rotation with all four allowed (Tools > Screen Fit > Apply Orientation
/// Settings); this class narrows it to portrait on phones before the first scene loads.
/// </summary>
public static class ScreenFit
{
    /// <summary>A tablet-sized screen right now (iPad, unfolded foldable, Android tablet; the editor counts as one).</summary>
    public static bool BigScreen { get; private set; }

    /// <summary>The landscape layout is on: a big screen held sideways.</summary>
    public static bool Wide => BigScreen && (DebugWide || (Screen.width > Screen.height && Screen.height > 0));

    /// <summary>Editor captures: act as if the screen were landscape whatever the Game view is.</summary>
    public static bool DebugWide;

    /// <summary>Fired when Wide or BigScreen flips (rotation, fold / unfold).</summary>
    public static event Action Changed;

    const float WideMatch = 1f;   // match the height
    static bool booted, wideSeen;
    static readonly Dictionary<CanvasScaler, float> ownMatch = new Dictionary<CanvasScaler, float>();
    static readonly List<CanvasScaler> gone = new List<CanvasScaler>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    static void Boot()
    {
        if (booted) return;
        booted = true;
        ownMatch.Clear();
        BigScreen = Classify();
        ApplyOrientation();
        wideSeen = Wide;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void StartWatcher()
    {
        Boot();
        var go = new GameObject("ScreenFit") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<ScreenFitWatcher>();
        Canvas.preWillRenderCanvases -= FitScalers;
        Canvas.preWillRenderCanvases += FitScalers;
    }

    // ------------------------------------------------------------------ device class

    static bool Classify()
    {
#if UNITY_EDITOR
        return true;   // the Game view can be any shape: test landscape here
#elif UNITY_IOS
        if (SystemInfo.deviceModel.StartsWith("iPad", StringComparison.OrdinalIgnoreCase)) return true;
        // iPhones: the panel's short side. Every iPhone is <= 1320 px (Pro Max); iPhone Duo is 1398 folded, 2007 open.
        // (Not Screen.dpi: Unity guesses it for models newer than the engine.)
        return ShortSidePx() >= 1700;
#elif UNITY_ANDROID
        int sw = SmallestWidthDp();
        if (sw > 0) return sw >= 600;   // Android's own tablet line (sw600dp): tablets, unfolded foldables
        float dpi = Screen.dpi;
        return dpi > 0f && ShortSidePx() / dpi >= 3.6f;
#else
        return true;   // desktop builds: any window shape
#endif
    }

    static int ShortSidePx()
    {
        int w = Display.main != null ? Display.main.systemWidth : 0, h = Display.main != null ? Display.main.systemHeight : 0;
        if (w <= 0 || h <= 0) { w = Screen.currentResolution.width; h = Screen.currentResolution.height; }
        if (w <= 0 || h <= 0) { w = Screen.width; h = Screen.height; }
        return Mathf.Min(w, h);
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    static int SmallestWidthDp()
    {
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var res = activity.Call<AndroidJavaObject>("getResources"))
            using (var cfg = res.Call<AndroidJavaObject>("getConfiguration"))
                return cfg.Get<int>("smallestScreenWidthDp");
        }
        catch (Exception e) { Debug.LogWarning("[ScreenFit] smallestScreenWidthDp: " + e.Message); return 0; }
    }
#endif

    static void ApplyOrientation()
    {
        if (!Application.isMobilePlatform) return;
        if (BigScreen)
        {
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = true;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }
        else
        {
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToPortrait = true;
            Screen.orientation = ScreenOrientation.Portrait;
        }
    }

    /// <summary>The screen changed size (rotation, fold / unfold, split view): re-check the class and the layout.</summary>
    internal static void OnResized()
    {
        bool big = Classify();
        if (big != BigScreen)
        {
            BigScreen = big;
            ApplyOrientation();
            Debug.Log("[ScreenFit] " + (big ? "big screen: portrait + landscape" : "phone: portrait only"));
        }
        CheckWide();
    }

    internal static void CheckWide()
    {
        bool w = Wide;
        if (w == wideSeen) return;
        wideSeen = w;
        FitScalers();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ UI scale

    /// <summary>Landscape: portrait-designed scalers match the height. Portrait: each gets its own setting back.
    /// Runs before canvases draw every frame, so a UI built this frame is right on its first frame. Nothing to do on phones.</summary>
    static void FitScalers()
    {
        if (!BigScreen && ownMatch.Count == 0) return;
        bool wide = Wide;
        if (!wide)
        {
            // back to portrait: every scaler we changed gets its own setting (hidden ones too)
            if (ownMatch.Count == 0) return;
            foreach (var kv in ownMatch) if (kv.Key != null) Refit(kv.Key, kv.Value);
            ownMatch.Clear();
            return;
        }
        var all = UnityEngine.Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            CanvasScaler s = all[i];
            if (s.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) continue;
            if (s.referenceResolution.y <= s.referenceResolution.x) continue;   // made for landscape already (debug UIs)
            if (!ownMatch.ContainsKey(s)) ownMatch[s] = s.matchWidthOrHeight;
            if (!Mathf.Approximately(s.matchWidthOrHeight, WideMatch)) Refit(s, WideMatch);
        }
        // forget destroyed canvases
        if (Time.frameCount % 60 != 0) return;
        gone.Clear();
        foreach (var kv in ownMatch) if (kv.Key == null) gone.Add(kv.Key);
        for (int i = 0; i < gone.Count; i++) ownMatch.Remove(gone[i]);
    }

    static void Refit(CanvasScaler s, float match)
    {
        s.matchWidthOrHeight = match;
        // the scaler applies its factor in its own Update; re-enabling applies it now (no oversized first frame)
        if (s.isActiveAndEnabled) { s.enabled = false; s.enabled = true; }
    }

    /// <summary>The UI's logical size for a 1080 x 1920 scaler on this screen right now (what FitScalers gives).</summary>
    public static float CanvasScaleFor1080x1920()
    {
        float w = Screen.width, h = Screen.height;
        if (Wide) return h / 1920f;
        return Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(w / 1080f, 2f), Mathf.Log(h / 1920f, 2f), 0.5f));
    }
}

/// <summary>Watches the screen size (rotation, fold / unfold) for ScreenFit. Hidden, lives for the whole session.</summary>
public class ScreenFitWatcher : MonoBehaviour
{
    int w, h;

    void OnEnable() { SceneManager.sceneLoaded += OnScene; }
    void OnDisable() { SceneManager.sceneLoaded -= OnScene; }

    void OnScene(Scene s, LoadSceneMode m) => ScreenFit.CheckWide();

    void Update()
    {
        if (Screen.width == w && Screen.height == h) { ScreenFit.CheckWide(); return; }
        bool first = w == 0;
        w = Screen.width; h = Screen.height;
        if (first) ScreenFit.CheckWide();
        else ScreenFit.OnResized();
    }
}
