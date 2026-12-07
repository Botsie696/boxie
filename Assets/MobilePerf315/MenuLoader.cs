using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Game -> menu without the frozen frame. The pause MENU and the death screen MENU used to call SceneManager.LoadScene:
/// the last game frame stayed on screen while the game scene unloaded and the journey menu loaded and built itself
/// (19 dioramas, their cameras and textures) - a visible freeze on a phone.
///
/// Now: the screen fades to black (0.25 s, unscaled time), the menu loads in the background meanwhile, it is switched on
/// only once the screen is fully black (so the long activation frame shows nothing), and the black fades away once the
/// menu has drawn its first frames. The overlay lives on a top canvas that survives the scene switch and blocks taps
/// while it is up. Nothing else about either scene changes.
/// </summary>
[DisallowMultipleComponent]
public class MenuLoader : MonoBehaviour
{
    public static float FadeOutSeconds = 0.25f;
    public static float FadeInSeconds = 0.35f;

    static MenuLoader instance;

    /// <summary>True from the tap until the menu is visible: callers ignore taps / buttons meanwhile.</summary>
    public static bool Busy => instance != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    /// <summary>Fades out and loads the journey menu. beforeActivation runs on the black screen, just before the menu is
    /// switched on (the old scene is still there: put time / audio back as the old code did). False if already loading.</summary>
    public static bool Go(System.Action beforeActivation = null) => Load(GameLaunchRequest.MenuScene, beforeActivation);

    public static bool Load(string scene, System.Action beforeActivation)
    {
        if (instance != null) return false;
        var go = new GameObject("MenuLoader");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MenuLoader>();
        instance.StartCoroutine(instance.Run(scene, beforeActivation));
        return true;
    }

    CanvasGroup group;

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;   // above every HUD, pause screen and the splash
        gameObject.AddComponent<GraphicRaycaster>();   // the black image takes every tap while it is up
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = true;
        var img = new GameObject("Black", typeof(RectTransform), typeof(Image));
        img.transform.SetParent(transform, false);
        var rt = (RectTransform)img.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        Image image = img.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = true;
    }

    void OnDestroy() { if (instance == this) instance = null; }

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    // A long frame (the activation) must not skip the fades: at most a 30 fps step per frame.
    static float Step() => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

    IEnumerator Run(string scene, System.Action beforeActivation)
    {
        GameAssetPreload.Hurry(ThreadPriority.High);   // a background preload ahead in the queue finishes under the black
        AsyncOperation op = SceneManager.LoadSceneAsync(scene);
        if (op == null)
        {
            // could not start an async load (scene missing from the build): the old behaviour
            beforeActivation?.Invoke();
            SceneManager.LoadScene(scene);
            Destroy(gameObject);
            yield break;
        }
        op.allowSceneActivation = false;

        for (float t = 0f; t < FadeOutSeconds; t += Step())
        {
            group.alpha = Smooth(t / FadeOutSeconds);
            yield return null;
        }
        group.alpha = 1f;
        while (op.progress < 0.9f) yield return null;
        yield return null;   // one fully black frame on screen before the long activation frame

        try { beforeActivation?.Invoke(); }
        catch (System.Exception e) { Debug.LogException(e); }
        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;

        // the menu's Start / first layout / first draws happen under the black
        yield return null;
        yield return null;
        for (float t = 0f; t < FadeInSeconds; t += Step())
        {
            group.alpha = 1f - Smooth(t / FadeInSeconds);
            if (t > FadeInSeconds * 0.3f) group.blocksRaycasts = false;
            yield return null;
        }
        Destroy(gameObject);
    }
}
