using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
// 2026-12-08: Android too (Plugins/Android/BloopLaunchFreeze.java) - the same moving picture on Android's UI thread.

/// <summary>
/// JOURNEY MENU -> LEVEL WITHOUT THE BLACK WAIT (2026-12-08). User (iPhone): "the loading screen is sometimes black for
/// like 3-4 [seconds] from menu to level gameplay for some scenes, fix this without a loading screen but still looking
/// instant".
///
/// Why it was black: since 12-07 the menu dived the level's picture into black and SceneCurtain held black through the
/// game scene's activation (a frozen picture read as a stuck app). On a phone that black covers the scene switch and its
/// forced GC, every level controller's set-up, and - the "some scenes" part - the first draw of a level's look on this
/// phone, which compiles its shaders on the spot. A level not played since the install can hold the screen for seconds.
///
/// Now: when the menu would dive to black, the frame on screen (the level's world, as the iris shows it) is captured and
/// held over everything, slowly zooming on into the world, until the game runs smoothly; then it dissolves into play.
///   - iPhone: the picture is a native view whose zoom runs in Core Animation (iOS's render server), so it keeps moving
///     even while Unity's main thread is busy with the load - no black, no frozen frame (Plugins/iOS/BloopLaunchFreeze.mm).
///   - editor / Android: the same picture as a Unity overlay. It pauses during the load's long frames (as the menu's iris
///     did before 12-07) but never goes black.
/// SceneCurtain still decides WHEN to reveal (the game's first calm frames) and hands the reveal to this.
/// Off (Enabled = false) or nothing to capture = the 12-07 black dive.
///
/// 12-08 (build 3_27): also the BOSS GAMES splash on a fresh install (BossSplash, first run into the tutorial). User: the
/// splash "stuck for like 3-4 seconds" before the tutorial. The finished logo is held the same way (BeginAt: through the
/// splash's own screen material, zooming slowly toward the Totem's eye where the iris will open) while the game scene
/// activates and the phone compiles the tutorial's shaders; BossSplash keeps its own zoom on the same curve (HeldZoom), so
/// the hand-back at the iris is seamless.
/// </summary>
public class LaunchFreeze : MonoBehaviour
{
    public static bool Enabled = true;
    /// <summary>How far the held picture zooms in, and over how long (it eases out, so a long load still sees it move).</summary>
    public static float ZoomTo = 1.32f, ZoomSeconds = 5f;
    /// <summary>Fail-safe: gone after this long even if no game ever arrives.</summary>
    public static float Abandon = 15f;
    /// <summary>The captured picture is at most this tall (it is the menu's world view upscaled anyway).</summary>
    public static int MaxHeight = 1280;

#if UNITY_EDITOR
    /// <summary>Test hook: gets the captured frame (LaunchHitchProbe-style checks of orientation / colour).</summary>
    public static System.Action<RenderTexture> DebugCaptured;
#endif

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int _BloopFreezeShow(byte[] rgba, int w, int h, float zoomTo, float seconds);
    [DllImport("__Internal")] static extern void _BloopFreezeHide(float seconds);
    [DllImport("__Internal")] static extern int _BloopFreezeShowAt(byte[] rgba, int w, int h, float zoomTo, float seconds, float anchorX, float anchorY);
    [DllImport("__Internal")] static extern void _BloopFreezeDecorate(int style);
    static bool NativeAvailable => SystemInfo.supportsAsyncGPUReadback;

    // anchorYTop: 0 = top (UIKit)
    static bool NativeShow(AsyncGPUReadbackRequest r, int w, int h, float zoomTo, float seconds, float anchorX, float anchorYTop, int deco)
    {
        bool up = _BloopFreezeShowAt(r.GetData<byte>().ToArray(), w, h, zoomTo, seconds, anchorX, anchorYTop) != 0;
        if (up && deco != 0) _BloopFreezeDecorate(deco);
        return up;
    }
    static void NativeHide(float seconds) => _BloopFreezeHide(seconds);
#elif UNITY_ANDROID && !UNITY_EDITOR
    // 12-08: Android twin (Plugins/Android/BloopLaunchFreeze.java): views on Android's UI thread, which Unity does not block.
    static AndroidJavaClass droid;
    static bool droidChecked;
    static AndroidJavaClass Droid
    {
        get
        {
            if (droidChecked) return droid;
            droidChecked = true;
            try { droid = new AndroidJavaClass("com.bloop.launchfreeze.BloopLaunchFreeze"); }
            catch (System.Exception e) { droid = null; Debug.LogWarning("[LaunchFreeze] no Android plugin: " + e.Message); }
            return droid;
        }
    }
    static AndroidJavaObject Activity()
    {
        using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) return up.GetStatic<AndroidJavaObject>("currentActivity");
    }
    static bool NativeAvailable => SystemInfo.supportsAsyncGPUReadback && Droid != null;

    static bool NativeShow(AsyncGPUReadbackRequest r, int w, int h, float zoomTo, float seconds, float anchorX, float anchorYTop, int deco)
    {
        try
        {
            using (AndroidJavaObject act = Activity())
                return Droid.CallStatic<bool>("show", act, r.GetData<sbyte>().ToArray(), w, h, zoomTo, seconds, anchorX, anchorYTop, deco);
        }
        catch (System.Exception e) { Debug.LogWarning("[LaunchFreeze] Android picture: " + e.Message); return false; }
    }
    static void NativeHide(float seconds)
    {
        try { using (AndroidJavaObject act = Activity()) Droid?.CallStatic("hide", act, seconds); }
        catch (System.Exception e) { Debug.LogWarning("[LaunchFreeze] Android hide: " + e.Message); }
    }
#else
    static bool NativeAvailable => false;
    static bool NativeShow(AsyncGPUReadbackRequest r, int w, int h, float zoomTo, float seconds, float anchorX, float anchorYTop, int deco) => false;
    static void NativeHide(float seconds) { }
#endif
    /// <summary>This device holds the picture natively (moving while Unity is busy): iPhone / iPad and Android builds.</summary>
    public static bool HasNative => NativeAvailable;

    static LaunchFreeze instance;

    /// <summary>The picture is up (native or Unity) and waiting to be released.</summary>
    public static bool Showing => instance != null && instance.shown && !instance.ending;
    /// <summary>Captured, waiting for the GPU read-back before the native picture can go up (1-3 frames).</summary>
    public static bool Pending => instance != null && !instance.shown && !instance.failed && !instance.ending;
    /// <summary>The picture moves on its own while Unity is busy (iPhone): the reveal can afford to wait for calm frames.</summary>
    public static bool MovesOnItsOwn => Showing && instance.native;
    /// <summary>Realtime the picture went up (its zoom started), or -1.</summary>
    public static float ShownAt => instance != null && instance.shown ? instance.shownAt : -1f;

    /// <summary>The held picture's zoom `age` seconds after it went up - the native curve exactly (cubic bezier 0.22, 0.6,
    /// 0.35, 1 over `seconds`), so a live copy (the splash's own screen) can match it.</summary>
    public static float ZoomAt(float age, float zoomTo, float seconds) =>
        Mathf.LerpUnclamped(1f, zoomTo, Bezier(Mathf.Clamp01(age / Mathf.Max(0.1f, seconds)), 0.22f, 0.6f, 0.35f, 1f));

    // CSS-style cubic bezier from (0,0) to (1,1): y at x
    static float Bezier(float x, float x1, float y1, float x2, float y2)
    {
        float s = x;
        for (int i = 0; i < 8; i++)
        {
            float bx = B(s, x1, x2) - x;
            float d = DB(s, x1, x2);
            if (Mathf.Abs(bx) < 1e-5f) break;
            if (Mathf.Abs(d) < 1e-6f) break;
            s = Mathf.Clamp01(s - bx / d);
        }
        return B(s, y1, y2);
    }
    static float B(float s, float p1, float p2) { float u = 1f - s; return 3f * u * u * s * p1 + 3f * u * s * s * p2 + s * s * s; }
    static float DB(float s, float p1, float p2) { float u = 1f - s; return 3f * u * u * p1 + 6f * u * s * (p2 - p1) + 3f * s * s * (1f - p2); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    RenderTexture rt;
    bool shown, failed, native, ending;
    float born, shownAt = -1f;
    float zoomTo = 1f, zoomSeconds = 1f;
    int deco;
    Vector2 anchor = new Vector2(0.5f, 0.5f);   // viewport, (0, 0) bottom-left
    Canvas canvas;
    CanvasGroup group;
    RectTransform picture;

    /// <summary>Captures what the menu shows now - src through uv, filling the screen - and puts it up. Returns the captured
    /// frame (show it in place of the live view so the screen and the held picture match), or null (nothing to capture,
    /// turned off): then dive to black as before.</summary>
    public static RenderTexture Begin(Texture src, Rect uv) => Capture(src, uv, null, new Vector2(0.5f, 0.5f), ZoomTo, ZoomSeconds, MaxHeight, 0);

    /// <summary>The splash's hold: src drawn through mat (the splash's screen material - mist, vignette, grain), zooming
    /// to zoomTo over seconds about anchor (viewport, (0, 0) bottom-left). Null when nothing could be captured.
    /// deco 1 (12-08): the first launch's floating hearts, twinkles and bouncing loading dots over it (native only).</summary>
    public static RenderTexture BeginAt(Texture src, Material mat, Vector2 anchor, float zoomTo, float seconds, int deco = 0) =>
        Capture(src, new Rect(0f, 0f, 1f, 1f), mat, anchor, zoomTo, seconds, 2560, deco);   // full resolution: the logo's crisp type

    static RenderTexture Capture(Texture src, Rect uv, Material mat, Vector2 anchor, float zoomTo, float seconds, int maxHeight, int deco)
    {
        if (!Enabled || src == null) return null;
        if (instance != null) Destroy(instance.gameObject);
        int h = Mathf.Clamp(Mathf.Min(Screen.height, maxHeight), 64, 4096);
        int w = Mathf.Clamp(Mathf.RoundToInt(h * Screen.width / (float)Mathf.Max(1, Screen.height)), 32, 4096);
        // sRGB: the stored bytes are display colours (what the native image expects), whatever the source's format.
        var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "LaunchFreeze", useMipMap = false };
        if (!rt.Create()) { Destroy(rt); return null; }
        if (mat != null) Graphics.Blit(src, rt, mat);
        else Graphics.Blit(src, rt, new Vector2(uv.width, uv.height), new Vector2(uv.x, uv.y));

        var go = new GameObject("LaunchFreeze");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<LaunchFreeze>();
        instance.rt = rt;
        instance.born = Time.realtimeSinceStartup;
        instance.zoomTo = zoomTo;
        instance.zoomSeconds = seconds;
        instance.deco = deco;
        instance.anchor = new Vector2(Mathf.Clamp01(anchor.x), Mathf.Clamp01(anchor.y));
#if UNITY_EDITOR
        DebugCaptured?.Invoke(rt);
#endif
        if (NativeAvailable) AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, instance.OnRead);
        else instance.ShowUnity();
        return rt;
    }

    /// <summary>Dissolves the picture into what is under it (the game) over fade seconds; 0 = at once.</summary>
    public static void End(float fade)
    {
        if (instance == null || instance.ending) return;
        instance.Finish(fade);
    }

    void OnRead(AsyncGPUReadbackRequest r)
    {
        if (this == null || ending || shown) return;
        if (r.hasError || rt == null) { ShowUnity(); return; }
        native = NativeShow(r, rt.width, rt.height, zoomTo, zoomSeconds, anchor.x, 1f - anchor.y, deco);
        if (!native) { ShowUnity(); return; }
        shown = true;
        shownAt = Time.realtimeSinceStartup;
        Note("native picture up " + rt.width + "x" + rt.height);
    }

    // The same picture as a Unity overlay (editor, Android, or if the native one failed): over SceneCurtain's black.
    void ShowUnity()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32001;   // over SceneCurtain (32000) and every HUD
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = true;
        var img = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        img.transform.SetParent(transform, false);
        img.texture = rt;
        img.raycastTarget = true;
        picture = img.rectTransform;
        picture.anchorMin = Vector2.zero; picture.anchorMax = Vector2.one;
        picture.pivot = anchor;   // the zoom's centre
        picture.offsetMin = picture.offsetMax = Vector2.zero;
        shown = true;
        shownAt = Time.realtimeSinceStartup;
        Note("unity picture up " + rt.width + "x" + rt.height);
    }

    void Update()
    {
        float age = Time.realtimeSinceStartup - born;
        if (picture != null && !ending && shownAt >= 0f) picture.localScale = Vector3.one * ZoomAt(Time.realtimeSinceStartup - shownAt, zoomTo, zoomSeconds);
        if (!ending && age > Abandon) Finish(0.3f);
        if (!shown && !ending && age > 1f) failed = true;   // no read-back after a second: the menu falls back to black
    }

    void Finish(float fade)
    {
        ending = true;
        if (native) NativeHide(fade);
        native = false;
        Note("released after " + (Time.realtimeSinceStartup - born).ToString("0.00") + " s");
        if (group == null || fade <= 0f) { Destroy(gameObject); return; }
        group.blocksRaycasts = false;
        StartCoroutine(FadeOut(fade));
    }

    IEnumerator FadeOut(float fade)
    {
        float scale = picture != null ? picture.localScale.x : 1f;
        for (float t = 0f; t < fade; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            float k = Mathf.Clamp01(t / fade);
            group.alpha = 1f - k * k * (3f - 2f * k);
            // keeps zooming on its curve as it dissolves (as the native one does)
            if (picture != null) picture.localScale = Vector3.one * (shownAt >= 0f ? ZoomAt(Time.realtimeSinceStartup - shownAt, zoomTo, zoomSeconds) : scale);
            yield return null;
        }
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (native) NativeHide(0.2f);
        native = false;
        if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
        if (instance == this) instance = null;
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    static void Note(string s) => Debug.Log("[LaunchFreeze] " + s);
}
