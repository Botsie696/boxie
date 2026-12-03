using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "YOU'RE READY!" - the moment that ends the tutorial (Tut313Buddy). Two ways:
///   to black   the world stands still under a soft dim, the title pops in with a burst of sparks, then the screen fades
///              to black (Tick returns true once it is fully black, and it stays black while the next scene loads):
///              3.13's first run (then the game scene) and the menu's "How to play" (then the menu).
///   over play  3.14 (the game carries on in the same scene): no dim, no freeze, nothing takes a tap - the title pops in
///              the upper part of the screen with its sparks, holds a moment and floats away (Tick returns true once
///              it is gone; Destroy it then).
/// Unscaled time throughout. Over everything (330).
/// </summary>
public class Tut313ReadyCard
{
    const float PopSeconds = 0.45f, HoldUntil = 1.9f, FadeSeconds = 0.45f;
    const float PlayHoldUntil = 1.5f, PlayFadeSeconds = 0.4f;

    readonly GameObject root;
    readonly CanvasGroup group;
    readonly Image dim, black;
    readonly RectTransform title;
    readonly TextMeshProUGUI titleText;
    readonly RectTransform[] sparks;
    readonly Vector2[] sparkDir;
    readonly bool toBlack;
    float t;

    static readonly Color Gold = new Color(1f, 0.79f, 0.27f, 1f);   // MainMenuController.good

    /// <summary>True: still, dimmed, ends black (a scene load follows). False: over the running game.</summary>
    public bool EndsInBlack => toBlack;

    public Tut313ReadyCard(Transform parent, TMP_FontAsset font, Color accent, bool endsInBlack = true)
    {
        toBlack = endsInBlack;
        root = new GameObject("Tut313ReadyCard");
        root.transform.SetParent(parent, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 330;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        group = root.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = toBlack;
        if (toBlack) root.AddComponent<GraphicRaycaster>();   // the dim swallows taps while it is up

        dim = Img(root.transform, "Dim", null, new Color(0.035f, 0.05f, 0.11f, 0f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = toBlack;

        // over play: high on the screen, clear of the track the player is watching
        float y = toBlack ? 0.56f : 0.72f;

        // sparks behind the title, in the accent and the menu's gold
        sparks = new RectTransform[14];
        sparkDir = new Vector2[sparks.Length];
        for (int i = 0; i < sparks.Length; i++)
        {
            Image s = Img(root.transform, "Spark" + i, MenuIcons.Round, i % 2 == 0 ? Gold : accent);
            RectTransform r = s.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, y);
            float size = 18f + 14f * ((i * 7) % 5) / 4f;
            r.sizeDelta = new Vector2(size, size);
            float a = (i / (float)sparks.Length) * Mathf.PI * 2f + 0.3f * ((i * 13) % 3);
            sparkDir[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (260f + 60f * ((i * 5) % 4)) * (toBlack ? 1f : 0.8f);
            sparks[i] = r;
            r.localScale = Vector3.zero;
        }

        title = Rect(root.transform, "Title");
        title.anchorMin = title.anchorMax = new Vector2(0.5f, y);
        title.sizeDelta = new Vector2(1000f, 220f);
        titleText = title.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) titleText.font = font;
        titleText.text = "YOU'RE READY!";
        titleText.fontSize = 108f;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = Gold;
        titleText.textWrappingMode = TextWrappingModes.NoWrap;
        titleText.enableAutoSizing = true;
        titleText.fontSizeMin = 60f;
        titleText.fontSizeMax = toBlack ? 108f : 96f;
        titleText.raycastTarget = false;
        if (!toBlack)
        {
            // no dim behind it: a dark edge keeps it readable over any level
            titleText.outlineWidth = 0.22f;
            titleText.outlineColor = new Color32(14, 16, 34, 235);
        }
        title.localScale = Vector3.zero;

        black = Img(root.transform, "Black", null, new Color(0f, 0f, 0f, 0f));
        Stretch(black.rectTransform);
        if (!toBlack) black.gameObject.SetActive(false);
    }

    /// <summary>Animates; true once the screen is fully black (to black) or the card is gone (over play).</summary>
    public bool Tick(float dt)
    {
        if (root == null) return true;
        t += dt;
        float pop = Mathf.Clamp01(t / PopSeconds);
        if (toBlack) dim.color = new Color(dim.color.r, dim.color.g, dim.color.b, 0.5f * Smooth(Mathf.Clamp01(t / 0.3f)));
        title.localScale = Vector3.one * (t < PopSeconds ? Mathf.LerpUnclamped(0.3f, 1f, OutBack(pop)) : 1f + 0.03f * Mathf.Sin((t - PopSeconds) * 6f));

        float st = Mathf.Clamp01((t - 0.1f) / 0.9f);
        for (int i = 0; i < sparks.Length; i++)
        {
            sparks[i].anchoredPosition = sparkDir[i] * OutCubic(st);
            sparks[i].localScale = Vector3.one * (st <= 0f ? 0f : Mathf.Sin(Mathf.Min(1f, st * 1.2f) * Mathf.PI));
        }

        if (!toBlack)
        {
            float o = Mathf.Clamp01((t - PlayHoldUntil) / PlayFadeSeconds);
            group.alpha = 1f - Smooth(o);
            title.anchoredPosition = new Vector2(0f, 70f * OutCubic(o));   // floats up as it goes
            return o >= 1f;
        }

        float f = Mathf.Clamp01((t - HoldUntil) / FadeSeconds);
        black.color = new Color(0f, 0f, 0f, Smooth(f));
        return f >= 1f;
    }

    public void Destroy()
    {
        if (root != null) Object.Destroy(root);
    }

    static RectTransform Rect(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image Img(Transform parent, string name, Sprite s, Color c)
    {
        var img = Rect(parent, name).gameObject.AddComponent<Image>();
        img.sprite = s;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static float OutCubic(float x) { x = Mathf.Clamp01(x); return 1f - Mathf.Pow(1f - x, 3f); }
    static float OutBack(float x) { const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }
}
