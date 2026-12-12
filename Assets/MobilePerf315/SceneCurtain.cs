using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A black screen that outlives a scene switch and fades away once the new scene runs smoothly (2026-12-07).
///
/// Why: the journey menu -> level launch still showed the level's picture frozen "for a brief second" on iPhone. The
/// freeze is the game scene's activation frame (scene integration, the Single load's forced GC, every level controller's
/// Start - one ~1 s frame in the editor) and nothing on screen can move during it. JourneyMenuController now dives the
/// picture into black first; this curtain holds that black through the activation and fades the game in, the way game ->
/// menu already works (MenuLoader). A frozen BLACK frame is a cut; a frozen picture looks stuck.
///
/// HoldBlack(): call on a black screen, just before allowSceneActivation. Fades out FadeSeconds after the next Single
/// scene load has run CalmFrames smooth frames (or MaxWait seconds after the load). Blocks taps while up. Fail-safe: gone
/// after Abandon seconds even if no scene ever loads.
/// </summary>
public class SceneCurtain : MonoBehaviour
{
    public static float FadeSeconds = 0.3f;
    const int CalmFrames = 2;
    const float CalmDt = 1f / 25f, MaxWait = 0.6f, Abandon = 15f;
    /// <summary>12-08: while LaunchFreeze's native picture keeps zooming on its own (iPhone), the game's first rough frames
    /// cannot be seen, so the reveal may wait a little longer for calm ones.</summary>
    const float MaxWaitMoving = 1.0f;

    static SceneCurtain instance;
    public static bool Up => instance != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    CanvasGroup group;
    bool loaded;

    public static void HoldBlack()
    {
        if (instance != null) return;
        var go = new GameObject("SceneCurtain");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SceneCurtain>();
    }

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;   // over every HUD (MenuLoader's level)
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.blocksRaycasts = true;
        var img = new GameObject("Black", typeof(RectTransform), typeof(Image));
        img.transform.SetParent(transform, false);
        var rt = (RectTransform)img.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        Image image = img.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = true;
        SceneManager.sceneLoaded += OnLoaded;
        StartCoroutine(Run());
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        if (instance == this) instance = null;
        LaunchFreeze.End(0.2f);   // never left over the game (a no-op once handed over)
    }

    void OnLoaded(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) loaded = true; }

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    IEnumerator Run()
    {
        float born = Time.realtimeSinceStartup;
        while (!loaded && Time.realtimeSinceStartup - born < Abandon) yield return null;
        yield return null;   // the long activation frame's dt lands here
        float at = Time.realtimeSinceStartup;
        int calm = 0;
        while (calm < CalmFrames && Time.realtimeSinceStartup - at < (LaunchFreeze.MovesOnItsOwn ? MaxWaitMoving : MaxWait))
        {
            yield return null;
            calm = Time.unscaledDeltaTime <= CalmDt ? calm + 1 : 0;
        }
        // 12-08: the level's held picture (LaunchFreeze) is over this black: it dissolves straight into the game instead.
        if (LaunchFreeze.Showing)
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
            LaunchFreeze.End(FadeSeconds);
            Destroy(gameObject);
            yield break;
        }
        for (float t = 0f; t < FadeSeconds; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            group.alpha = 1f - Smooth(t / FadeSeconds);
            if (t > FadeSeconds * 0.3f) group.blocksRaycasts = false;
            yield return null;
        }
        Destroy(gameObject);
    }
}
