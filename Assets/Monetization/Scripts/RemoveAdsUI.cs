using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A "NO ADS" pill on a menu's bottom bar, opening the Remove Ads sheet; added at runtime. The journey menu now builds
// its own NO ADS slot in its navigation bar (an object named "RemoveAds" under "BottomBar"): then this adds nothing.
// After the purchase the pill reads "PREMIUM" (gold) and still opens the sheet (YOU'RE PREMIUM + restore + debug tools).
public class RemoveAdsMenuButton : MonoBehaviour
{
    const string MenuSceneName = "JourneyMenu";

    Image pill;
    TextMeshProUGUI label;
    float giveUpAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnLoaded(Scene s, LoadSceneMode mode)
    {
        if (s.name != MenuSceneName) return;
        if (FindFirstObjectByType<RemoveAdsMenuButton>() != null) return;
        var go = new GameObject("RemoveAdsMenuButton");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<RemoveAdsMenuButton>();
    }

    void Start() { giveUpAt = Time.unscaledTime + 5f; }

    void OnDestroy() { Ads.RemovedChanged -= Refresh; }

    void Update()
    {
        if (pill != null) { enabled = false; return; }
        if (Time.unscaledTime > giveUpAt) { enabled = false; return; }
        var menu = FindFirstObjectByType<JourneyMenuController>();
        if (menu == null) return;
        Transform bar = Find(menu.transform, "BottomBar");
        if (bar == null) return;
        // the journey menu's navigation bar has its own NO ADS slot (named "RemoveAds", opens RemoveAdsSheet): add nothing
        if (Find(bar, "RemoveAds") != null) { enabled = false; return; }

        pill = MainMenuController.NewImage(bar, "RemoveAds", MenuIcons.Pill, new Color(0.035f, 0.05f, 0.11f, 0.8f));
        pill.type = Image.Type.Sliced;
        pill.pixelsPerUnitMultiplier = 32f / 40f;
        pill.raycastTarget = true;
        // bottom-right (over ENDLESS), same height as the difficulty pill (centre, 480 wide) - clear of it and of the
        // challenges button (bottom-left) on the 1080-wide canvas
        MainMenuController.Place(pill.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 231f), new Vector2(226f, 78f), new Vector2(1f, 0f));
        var btn = pill.gameObject.AddComponent<Button>();
        btn.targetGraphic = pill;
        pill.gameObject.AddComponent<PressScale>();
        btn.onClick.AddListener(() =>
        {
            if (Ads.IsShowing) return;
            MenuFeedback.Selection();
            GameAudio.Play(Sfx.UiTap);
            RemoveAdsSheet.Open();
        });

        // a little "AD" badge with a slash through it
        Image badge = MainMenuController.NewImage(pill.rectTransform, "Badge", MenuIcons.Ring, MonoUI.Gold);
        MainMenuController.Place(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(52f, 52f), new Vector2(0f, 0.5f));
        badge.raycastTarget = false;
        var ad = MonoUI.Text(badge.rectTransform, "AD", true, 20f, MonoUI.Gold, "AD");
        MainMenuController.Stretch(ad.rectTransform);
        Image slash = MainMenuController.NewImage(badge.rectTransform, "Slash", null, MonoUI.Gold);
        MainMenuController.Place(slash.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 5f), new Vector2(0.5f, 0.5f));
        slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        slash.raycastTarget = false;

        label = MonoUI.Text(pill.rectTransform, "Label", false, 28f, new Color(1f, 1f, 1f, 0.9f), "");
        MainMenuController.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(76f, 0f), new Vector2(140f, 60f), new Vector2(0f, 0.5f));
        label.characterSpacing = 6f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;   // "AD-FREE" is wider than "NO ADS": shrink to fit, never past the pill's edge
        label.fontSizeMin = 20f;
        label.fontSizeMax = 28f;

        Ads.RemovedChanged += Refresh;
        Refresh();
    }

    void Refresh()
    {
        if (label == null) return;
        label.text = Ads.Removed ? "PREMIUM" : "NO ADS";
        label.color = Ads.Removed ? new Color(MonoUI.Gold.r, MonoUI.Gold.g, MonoUI.Gold.b, 0.95f) : new Color(1f, 1f, 1f, 0.9f);
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++) { var r = Find(t.GetChild(i), name); if (r != null) return r; }
        return null;
    }
}

// The Remove Ads offer. Debug builds add a DEBUG block with ad test buttons.
public static class RemoveAdsSheet
{
    static RectTransform layer;
    static TextMeshProUGUI status, debugInfo;
    static Button buyBtn;
    static TextMeshProUGUI buyText, headline, pitch, closeText;
    static Image crown;   // over the title once bought (YOU'RE PREMIUM)
    static float titleY;

    public static bool IsOpen => layer != null;

    public static void Open()
    {
        if (layer != null) return;
        Store.Init();
        layer = MonoUI.Layer("RemoveAdsSheet", new Color(0.01f, 0.02f, 0.05f, 0.74f));
        var dimBtn = layer.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(Close);

        bool dbg = DevBuild.On;   // DEBUG block: editor + Xcode-installed phones, never the App Store build
        RectTransform card = MonoUI.Card(layer, new Vector2(900f, dbg ? 1680f : 1080f));
        card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // taps on the card don't close it
        float top = (dbg ? 1680f : 1080f) * 0.5f;
        float y = top - 110f;
        titleY = y;

        // X (user 12-12): a round frosted close in the card's top-right corner, as Settings has (NOT NOW and the dim still work)
        Image xBack = MainMenuController.NewImage(card, "CloseX", MenuIcons.Round, new Color(1f, 1f, 1f, 0.12f));
        MonoUI.At(xBack.rectTransform, new Vector2(450f - 72f, top - 72f), new Vector2(86f, 86f));
        xBack.raycastTarget = true;
        var xBtn = xBack.gameObject.AddComponent<Button>();
        xBtn.transition = Selectable.Transition.None;
        xBtn.onClick.AddListener(() => { GameAudio.Play(Sfx.UiBack); Close(); });
        Image xIcon = MainMenuController.NewImage(xBack.rectTransform, "X", JourneyIcons.Close, new Color(1f, 1f, 1f, 0.92f));
        MonoUI.At(xIcon.rectTransform, Vector2.zero, new Vector2(38f, 38f));
        xIcon.raycastTarget = false;

        crown = MainMenuController.NewImage(card, "Crown", JourneyIcons.Crown, MonoUI.Gold);
        MonoUI.At(crown.rectTransform, new Vector2(0f, top - 50f), new Vector2(84f, 84f));
        crown.raycastTarget = false;
        headline = MonoUI.Text(card, "Title", true, 64f, Color.white, "");
        MonoUI.At(headline.rectTransform, new Vector2(0f, y), new Vector2(780f, 100f));
        headline.characterSpacing = 4f;
        y -= 200f;
        pitch = MonoUI.Text(card, "Pitch", false, 32f, new Color(1f, 1f, 1f, 0.8f), "");
        MonoUI.At(pitch.rectTransform, new Vector2(0f, y), new Vector2(760f, 260f));
        pitch.lineSpacing = 18f;
        y -= 230f;

        buyBtn = MonoUI.Pill(card, "Buy", MonoUI.Gold, new Color(0.08f, 0.09f, 0.14f), 40f, new Vector2(0f, y), new Vector2(760f, 130f), Buy, out buyText);
        y -= 120f;
        status = MonoUI.Text(card, "Status", false, 28f, MonoUI.Gold, "");
        MonoUI.At(status.rectTransform, new Vector2(0f, y), new Vector2(780f, 50f));
        y -= 90f;
        MonoUI.Pill(card, "RESTORE PURCHASES", new Color(1f, 1f, 1f, 0.1f), Color.white, 28f, new Vector2(-195f, y), new Vector2(370f, 100f), Restore, out _);
        MonoUI.Pill(card, "NOT NOW", new Color(1f, 1f, 1f, 0.1f), Color.white, 28f, new Vector2(195f, y), new Vector2(370f, 100f), Close, out closeText);
        y -= 130f;

        if (dbg) BuildDebug(card, y);
        Ads.RemovedChanged += Refresh;
        Refresh();
        Telemetry.Event("remove_ads_view", ("already_removed", Ads.Removed), ("price", Store.RemoveAdsPrice),
            ("runs_finished", Ads.RunsFinished), ("screen", TelemetrySession.Current != null ? TelemetrySession.Current.CurrentScreen : ""));
    }

    static void BuildDebug(RectTransform card, float y)
    {
        var tag = MonoUI.Text(card, "DebugTag", true, 24f, MonoUI.DebugTint, "DEBUG  -  ADS & STORE");
        MonoUI.At(tag.rectTransform, new Vector2(0f, y), new Vector2(780f, 40f));
        tag.characterSpacing = 6f;
        y -= 90f;
        Color f = new Color(MonoUI.DebugTint.r, MonoUI.DebugTint.g, MonoUI.DebugTint.b, 0.2f);
        MonoUI.Pill(card, "TEST REWARDED", f, Color.white, 26f, new Vector2(-195f, y), new Vector2(370f, 100f), () =>
            Ads.ShowRewarded("debug_menu", earned => Say(earned ? "REWARD EARNED (+0, test)" : "NO REWARD")), out _);
        MonoUI.Pill(card, "TEST INTERSTITIAL", f, Color.white, 26f, new Vector2(195f, y), new Vector2(370f, 100f), () =>
        {
            if (Ads.Removed) { Say("ADS REMOVED - NO INTERSTITIALS"); return; }
            if (!Ads.InterstitialAllowed(out string why)) Say("PACING WOULD SKIP: " + why.ToUpperInvariant());
            Ads.ForceInterstitial("debug_menu", () => Say("INTERSTITIAL CLOSED"));
        }, out _);
        y -= 120f;
        TextMeshProUGUI fillText = null;
        MonoUI.Pill(card, "NoFill", f, Color.white, 26f, new Vector2(-195f, y), new Vector2(370f, 100f), () =>
        {
            Ads.DebugNoFill = !Ads.DebugNoFill;
            fillText.text = Ads.DebugNoFill ? "NO FILL: ON" : "NO FILL: OFF";
        }, out fillText);
        fillText.text = Ads.DebugNoFill ? "NO FILL: ON" : "NO FILL: OFF";
        MonoUI.Pill(card, "UN-BUY", f, Color.white, 26f, new Vector2(195f, y), new Vector2(370f, 100f), () =>
        {
            Ads.SetRemoved(false);   // receipt kept: RESTORE brings it back
            Say("ENTITLEMENT CLEARED - TRY RESTORE");
        }, out _);
        y -= 120f;
        MonoUI.Pill(card, "SIM RUN END", f, Color.white, 26f, new Vector2(-195f, y), new Vector2(370f, 100f), () =>
        {
            Ads.RunFinished();
            bool shown = Ads.TryInterstitial("debug_restart");
            Say(shown ? "INTERSTITIAL SHOWN" : "NO INTERSTITIAL (PACING)");
        }, out _);
        MonoUI.Pill(card, "RESET ALL", f, Color.white, 26f, new Vector2(195f, y), new Vector2(370f, 100f), () =>
        {
            Ads.SetRemoved(false);
            DebugStoreBackend.DebugForgetReceipt();
            Ads.DebugResetPacing();
            Say("ADS + PURCHASE + PACING RESET");
        }, out _);
        y -= 120f;
        MonoUI.Pill(card, "ANALYTICS (FIREBASE LOG)", f, Color.white, 26f, new Vector2(0f, y), new Vector2(760f, 100f), TelemetryDebugPanel.Open, out _);
        y -= 90f;
        debugInfo = MonoUI.Text(card, "DebugInfo", false, 22f, new Color(1f, 1f, 1f, 0.5f), "");
        MonoUI.At(debugInfo.rectTransform, new Vector2(0f, y), new Vector2(800f, 40f));
    }

    static void Refresh()
    {
        if (layer == null) return;
        bool removed = Ads.Removed;
        // bought (2026-12-07): crown over a gold YOU'RE PREMIUM, a gold AD-FREE FOREVER badge (tap = close), CLOSE
        crown.gameObject.SetActive(removed);
        MonoUI.At(headline.rectTransform, new Vector2(0f, removed ? titleY - 22f : titleY), new Vector2(780f, 100f));
        headline.text = removed ? "YOU'RE PREMIUM" : "REMOVE ADS";
        headline.color = removed ? MonoUI.Gold : Color.white;
        pitch.text = removed
            ? "No more ads between runs - ever.\nThank you for supporting Bloop!\nBonus videos stay, only when YOU want a reward."
            : "No more ads between runs.\nBonus videos stay - only when YOU want a reward.\nOne-time purchase, yours forever.";
        buyText.text = removed ? "AD-FREE FOREVER" : "REMOVE ADS  -  " + Store.RemoveAdsPrice;
        buyBtn.interactable = true;   // bought: stays bright gold, a tap just closes the sheet
        if (closeText != null) closeText.text = removed ? "CLOSE" : "NOT NOW";
        if (debugInfo != null)
            debugInfo.text = Ads.BackendName + "  -  runs " + Ads.RunsFinished + "  -  removed " + removed + "  -  product " + AdsConfig.RemoveAdsProductId;
    }

    static void Buy()
    {
        if (Ads.Removed) { Close(); return; }   // the AD-FREE FOREVER badge
        if (Store.Busy) return;
        GameAudio.Play(Sfx.UiTap);
        Say("CONNECTING...");
        Telemetry.Event("remove_ads_tap", ("price", Store.RemoveAdsPrice), ("runs_finished", Ads.RunsFinished));
        Store.BuyRemoveAds((ok, msg) =>
        {
            if (ok) { GameAudio.Play(Sfx.Unlock); MenuFeedback.Medium(); }
            if (ok && TelemetrySession.Stats != null) TelemetrySession.Stats.purchases++;
            Telemetry.Event("remove_ads_result", ("ok", ok), ("result", msg ?? ""), ("price", Store.RemoveAdsPrice),
                ("minutes_played", TelemetrySession.Stats != null ? System.Math.Round(TelemetrySession.Stats.MinutesPlayed, 1) : 0.0));
            if (ok) TelemetrySession.Current?.UpdateUserProperties();
            Say(msg);
        });
    }

    static void Restore()
    {
        if (Store.Busy) return;
        GameAudio.Play(Sfx.UiTap);
        Say("RESTORING...");
        Telemetry.Event("restore_purchases_tap", ("already_removed", Ads.Removed));
        Store.Restore((ok, msg) =>
        {
            if (ok) { GameAudio.Play(Sfx.Unlock); MenuFeedback.Medium(); }
            Telemetry.Event("restore_purchases_result", ("ok", ok), ("result", msg ?? ""));
            Say(msg);
        });
    }

    static void Say(string msg)
    {
        if (status != null) status.text = msg ?? "";
        Refresh();
    }

    public static void Close()
    {
        if (layer == null || Ads.IsShowing) return;
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiBack);
        Ads.RemovedChanged -= Refresh;
        Object.Destroy(layer.gameObject);
        layer = null;
        status = debugInfo = buyText = headline = pitch = closeText = null;
        buyBtn = null;
        crown = null;
    }
}
