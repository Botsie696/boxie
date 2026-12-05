using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Shared code-built UI for monetization: one overlay canvas above everything (survives scene loads).
public static class MonoUI
{
    static Canvas canvas;
    public static readonly Color Ink = new Color(0.07f, 0.09f, 0.18f, 0.98f);
    public static readonly Color Gold = new Color(1f, 0.78f, 0.25f);
    public static readonly Color DebugTint = new Color(1f, 0.6f, 0.4f, 0.95f);

    public static RectTransform Root
    {
        get
        {
            if (canvas == null)
            {
                var go = new GameObject("[MonetizationCanvas]", typeof(RectTransform));
                UnityEngine.Object.DontDestroyOnLoad(go);
                canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 30000;   // above every menu / HUD / pause canvas
                var sc = go.AddComponent<CanvasScaler>();
                sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                sc.referenceResolution = new Vector2(1080, 1920);
                sc.matchWidthOrHeight = 0f;
                go.AddComponent<GraphicRaycaster>();
            }
            if (EventSystem.current == null && UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                UnityEngine.Object.DontDestroyOnLoad(es);
            }
            return (RectTransform)canvas.transform;
        }
    }

    public static TMP_FontAsset Font(bool title)
    {
        var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
        if (menu != null && (title ? menu.TitleFont : menu.BodyFont) != null) return title ? menu.TitleFont : menu.BodyFont;
        return TMP_Settings.defaultFontAsset;
    }

    public static RectTransform Layer(string name, Color dim)
    {
        RectTransform rt = MainMenuController.NewRect(Root, name);
        MainMenuController.Stretch(rt);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = dim;   // full-screen: blocks taps on whatever is under it
        rt.SetAsLastSibling();
        return rt;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, bool title, float size, Color color, string text)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.font = Font(title);
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        t.text = text;
        return t;
    }

    public static Button Pill(Transform parent, string label, Color fill, Color textColor, float fontSize, Vector2 pos, Vector2 size, Action onClick, out TextMeshProUGUI text)
    {
        Image img = MainMenuController.NewImage(parent, label, MenuIcons.Pill, fill);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 32f / 40f;
        img.raycastTarget = true;
        MainMenuController.Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, size, new Vector2(0.5f, 0.5f));
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        img.gameObject.AddComponent<PressScale>();
        text = Text(img.rectTransform, "Label", true, fontSize, textColor, label);
        MainMenuController.Stretch(text.rectTransform);
        text.characterSpacing = 4f;
        b.onClick.AddListener(() => { MenuFeedback.Selection(); onClick?.Invoke(); });
        return b;
    }

    public static RectTransform Card(RectTransform parent, Vector2 size)
    {
        Image cb = MainMenuController.NewImage(parent, "Card", MenuIcons.Pill, Ink);
        cb.type = Image.Type.Sliced;
        cb.pixelsPerUnitMultiplier = 32f / 36f;
        cb.raycastTarget = true;
        MainMenuController.Place(cb.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, size, new Vector2(0.5f, 0.5f));
        return cb.rectTransform;
    }

    public static void At(RectTransform rt, Vector2 pos, Vector2 size) =>
        MainMenuController.Place(rt, new Vector2(0.5f, 0.5f), pos, size, new Vector2(0.5f, 0.5f));
}

// DEBUG stand-ins: a fake full-screen ad, and a fake App Store purchase sheet. Never shipped once AdsConfig is live.
public static class AdsDebugOverlay
{
    public static void Show(bool rewarded, string placement, float seconds, Action<bool> closed) =>
        AdsRunner.Run(AdRoutine(rewarded, placement, seconds, closed));

    static IEnumerator AdRoutine(bool rewarded, string placement, float seconds, Action<bool> closed)
    {
        RectTransform layer = MonoUI.Layer(rewarded ? "DebugRewardedAd" : "DebugInterstitialAd", new Color(0.03f, 0.03f, 0.06f, 1f));
        Image band = MainMenuController.NewImage(layer, "Band", null, rewarded ? new Color(0.2f, 0.55f, 0.35f) : new Color(0.25f, 0.35f, 0.75f));
        MonoUI.At(band.rectTransform, new Vector2(0f, 120f), new Vector2(1080f, 520f));
        band.raycastTarget = false;
        var big = MonoUI.Text(layer, "Title", true, 110f, Color.white, "TEST AD");
        MonoUI.At(big.rectTransform, new Vector2(0f, 190f), new Vector2(1000f, 160f));
        var kind = MonoUI.Text(layer, "Kind", true, 44f, new Color(1f, 1f, 1f, 0.85f), rewarded ? "REWARDED VIDEO" : "INTERSTITIAL");
        MonoUI.At(kind.rectTransform, new Vector2(0f, 70f), new Vector2(1000f, 70f));
        var where = MonoUI.Text(layer, "Placement", false, 30f, new Color(1f, 1f, 1f, 0.6f), "placement: " + placement + "\n(debug - no real ad, no money)");
        MonoUI.At(where.rectTransform, new Vector2(0f, -40f), new Vector2(1000f, 100f));
        var count = MonoUI.Text(layer, "Count", true, 40f, MonoUI.Gold, "");
        MonoUI.At(count.rectTransform, new Vector2(0f, -320f), new Vector2(1000f, 80f));

        bool done = false, earned = false;
        Button skip = null;
        if (rewarded)
            skip = MonoUI.Pill(layer, "CLOSE (NO REWARD)", new Color(1f, 1f, 1f, 0.12f), Color.white, 28f, new Vector2(0f, -700f), new Vector2(520f, 100f),
                               () => done = true, out _);
        Button close = MonoUI.Pill(layer, "X", new Color(1f, 1f, 1f, 0.18f), Color.white, 44f, new Vector2(430f, 820f), new Vector2(110f, 110f),
                                   () => { earned = rewarded; done = true; }, out _);
        close.gameObject.SetActive(false);

        float t = 0f;
        while (!done)
        {
            t += Time.unscaledDeltaTime;
            float left = Mathf.Max(0f, seconds - t);
            count.text = left > 0f ? (rewarded ? "REWARD IN " : "CLOSE IN ") + Mathf.CeilToInt(left) : (rewarded ? "REWARD EARNED - TAP X" : "");
            if (left <= 0f && !close.gameObject.activeSelf) close.gameObject.SetActive(true);
            yield return null;
        }
        if (skip != null) skip.interactable = false;
        UnityEngine.Object.Destroy(layer.gameObject);
        closed?.Invoke(earned);
    }

    // fake app-open ad: like AdMob's, an ad with a "Continue to app" bar at the bottom. Shown over the BOSS GAMES splash
    // (sorting 32000), so it gets its own canvas above it.
    public static void ShowAppOpen(string placement, float seconds, Action closed) =>
        AdsRunner.Run(AppOpenRoutine(placement, seconds, closed));

    static IEnumerator AppOpenRoutine(string placement, float seconds, Action closed)
    {
        RectTransform layer = MonoUI.Layer("DebugAppOpenAd", new Color(0.03f, 0.03f, 0.06f, 1f));
        var over = layer.gameObject.AddComponent<Canvas>();
        over.overrideSorting = true;
        over.sortingOrder = 32500;
        layer.gameObject.AddComponent<GraphicRaycaster>();

        Image band = MainMenuController.NewImage(layer, "Band", null, new Color(0.55f, 0.3f, 0.75f));
        MonoUI.At(band.rectTransform, new Vector2(0f, 160f), new Vector2(1080f, 520f));
        band.raycastTarget = false;
        var big = MonoUI.Text(layer, "Title", true, 110f, Color.white, "TEST AD");
        MonoUI.At(big.rectTransform, new Vector2(0f, 230f), new Vector2(1000f, 160f));
        var kind = MonoUI.Text(layer, "Kind", true, 44f, new Color(1f, 1f, 1f, 0.85f), "APP OPEN");
        MonoUI.At(kind.rectTransform, new Vector2(0f, 110f), new Vector2(1000f, 70f));
        var where = MonoUI.Text(layer, "Placement", false, 30f, new Color(1f, 1f, 1f, 0.6f), "placement: " + placement + "\n(debug - no real ad, no money)");
        MonoUI.At(where.rectTransform, new Vector2(0f, 0f), new Vector2(1000f, 100f));

        Image bar = MainMenuController.NewImage(layer, "ContinueBar", null, new Color(1f, 1f, 1f, 0.08f));
        MainMenuController.Place(bar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(1080f, 230f), new Vector2(0.5f, 0f));
        bar.raycastTarget = false;
        bool done = false;
        Button go = MonoUI.Pill(bar.rectTransform, "CONTINUE TO BLOOP  >", new Color(1f, 1f, 1f, 0.16f), Color.white, 34f, Vector2.zero,
                                new Vector2(700f, 110f), () => done = true, out _);
        go.gameObject.SetActive(false);

        for (float t = 0f; !done; t += Time.unscaledDeltaTime)
        {
            if (t >= seconds && !go.gameObject.activeSelf) go.gameObject.SetActive(true);
            yield return null;
        }
        UnityEngine.Object.Destroy(layer.gameObject);
        closed?.Invoke();
    }

    // looks roughly like Apple's sheet so the flow feels real while testing
    public static void ShowStoreSheet(string product, string price, Action<bool> answered)
    {
        RectTransform layer = MonoUI.Layer("DebugStoreSheet", new Color(0f, 0f, 0f, 0.55f));
        Image sheet = MainMenuController.NewImage(layer, "Sheet", MenuIcons.Pill, new Color(0.95f, 0.95f, 0.97f, 1f));
        sheet.type = Image.Type.Sliced;
        sheet.pixelsPerUnitMultiplier = 32f / 60f;
        sheet.raycastTarget = true;
        MainMenuController.Place(sheet.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -60f), new Vector2(1060f, 760f), new Vector2(0.5f, 0f));
        RectTransform s = sheet.rectTransform;
        Color dark = new Color(0.1f, 0.1f, 0.12f);
        var tag = MonoUI.Text(s, "Tag", true, 26f, new Color(0.9f, 0.35f, 0.2f), "DEBUG STORE  -  NO REAL MONEY");
        MainMenuController.Place(tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(900f, 40f), new Vector2(0.5f, 0.5f));
        var name = MonoUI.Text(s, "Product", true, 50f, dark, product);
        MainMenuController.Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(900f, 70f), new Vector2(0.5f, 0.5f));
        var app = MonoUI.Text(s, "App", false, 30f, new Color(0.4f, 0.4f, 0.45f), "Bloop  -  In-App Purchase  -  " + price);
        MainMenuController.Place(app.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(900f, 50f), new Vector2(0.5f, 0.5f));

        void Answer(bool yes) { UnityEngine.Object.Destroy(layer.gameObject); answered?.Invoke(yes); }
        Button buy = MonoUI.Pill(s, "PURCHASE  " + price, new Color(0.0f, 0.48f, 1f), Color.white, 36f, Vector2.zero, new Vector2(900f, 130f), () => Answer(true), out _);
        MainMenuController.Place((RectTransform)buy.transform, new Vector2(0.5f, 1f), new Vector2(0f, -380f), new Vector2(900f, 130f), new Vector2(0.5f, 0.5f));
        Button cancel = MonoUI.Pill(s, "CANCEL", new Color(0f, 0f, 0f, 0.06f), new Color(0.0f, 0.48f, 1f), 32f, Vector2.zero, new Vector2(900f, 110f), () => Answer(false), out _);
        MainMenuController.Place((RectTransform)cancel.transform, new Vector2(0.5f, 1f), new Vector2(0f, -530f), new Vector2(900f, 110f), new Vector2(0.5f, 0.5f));
    }
}
