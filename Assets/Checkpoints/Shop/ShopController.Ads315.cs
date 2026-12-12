using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 3.15 ads in the shop (only when the build plays 3.15 - Scene315.InBuild; the 3.12 shop is unchanged):
///   FREE COINS   a green + on the coin counter (with a dot while a video is waiting): a card with a coin stack, +1,000 and
///                a green WATCH VIDEO button; AdsConfig.ShopCoinsPerDay a day, ShopCoinsCooldownMinutes apart. Earned:
///                the card closes and the coins pour into the counter.
///   VIDEO SKINS  AdsConfig.AdUnlockSkins (cheap starter characters): the tile shows (video) 1/3 and a green FREE flag; the
///                big button is a green UNLOCK FREE video button with one pip per video. The last video = the usual reveal.
/// </summary>
public partial class ShopController
{
    static bool AdsHere => Scene315.InBuild;
    static bool IsVideoSkin(CubeSkin sk) => AdsHere && sk != null && AdRewards.IsVideoSkin(sk.id);

    Color deniedFrom = new Color(0.15f, 0.18f, 0.3f, 1f);
    bool videoReadyShown, watching;

    // ------------------------------------------------------------------ video characters

    AdButton skinAd;
    Image[] pips;
    const int MaxPips = 5;

    void EnsureSkinAd()
    {
        if (skinAd != null) return;
        skinAd = AdButton.Create(primaryRt, "VideoUnlock", new Vector2(PrimaryW, PrimaryH), menu.TitleFont, menu.BodyFont, "UNLOCK FREE");
        skinAd.Rect.anchorMin = skinAd.Rect.anchorMax = new Vector2(0.5f, 0.5f);
        skinAd.Rect.anchoredPosition = Vector2.zero;
        skinAd.Breathe = false;   // the primary button breathes already
        // one pip per video, at the button's right end
        pips = new Image[MaxPips];
        for (int i = 0; i < MaxPips; i++)
        {
            Image p = AdStyle.Img(skinAd.Rect, "Pip" + i, MenuIcons.Round, Color.white);
            p.rectTransform.anchorMin = p.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            p.rectTransform.sizeDelta = new Vector2(30f, 30f);
            p.gameObject.SetActive(false);
            pips[i] = p;
        }
        skinAd.gameObject.SetActive(false);
    }

    // RefreshPrimary for a character that is unlocked with videos
    void PrimaryForVideo(CubeSkin sk)
    {
        EnsureSkinAd();
        int need = AdRewards.VideosNeeded(sk.id), have = AdRewards.VideosWatched(sk.id), left = Mathf.Max(1, need - have);
        primaryImg.color = new Color(0f, 0f, 0f, 0f);   // still takes the tap; the video button draws the face
        primaryLabel.text = "";
        skinAd.gameObject.SetActive(true);
        skinAd.SetLabel("UNLOCK FREE");
        skinAd.ReadySub = left == 1 ? (need == 1 ? "WATCH A SHORT VIDEO" : "LAST VIDEO!") : "WATCH " + left + " SHORT VIDEOS";
        videoReadyShown = Ads.RewardedReady;

        // pips: filled = watched; the label gives them room
        int n = Mathf.Min(need, MaxPips);
        const float size = 30f, gap = 12f;
        for (int i = 0; i < MaxPips; i++)
        {
            Image p = pips[i];
            bool on = i < n;
            p.gameObject.SetActive(on);
            if (!on) continue;
            p.rectTransform.anchoredPosition = new Vector2(-40f - (n - 1 - i) * (size + gap) - size * 0.5f, 0f);
            bool done = i < have;
            p.sprite = done ? ChallengeIcons.Check : MenuIcons.Round;
            p.color = done ? Color.white : new Color(0.02f, 0.2f, 0.08f, 0.45f);
            p.rectTransform.sizeDelta = done ? new Vector2(34f, 34f) : new Vector2(size, size);
        }
        float pipsW = n * size + (n - 1) * gap + 40f + 16f;
        float textX = PrimaryH * 0.16f + PrimaryH * 0.74f + 14f;
        float w = PrimaryW - textX - 24f - pipsW;
        skinAd.Label.rectTransform.sizeDelta = new Vector2(w, skinAd.Label.rectTransform.sizeDelta.y);
        skinAd.Sub.rectTransform.sizeDelta = new Vector2(w, skinAd.Sub.rectTransform.sizeDelta.y);
    }

    void HideSkinAd()
    {
        if (skinAd != null && skinAd.gameObject.activeSelf) skinAd.gameObject.SetActive(false);
    }

    void WatchForSkin(CubeSkin sk)
    {
        if (watching || busy) return;
        if (!Ads.RewardedReady) { skinAd.Click(); return; }   // grey: a shake and a soft deny
        watching = true;
        skinAd.Busy = true;
        MenuFeedback.Selection();
        Ads.Offer("skin_" + sk.id, "accepted");
        Ads.ShowRewarded("skin_" + sk.id, earned =>
        {
            watching = false;
            if (skinAd != null) skinAd.Busy = false;
            if (!earned) { Ads.Offer("skin_" + sk.id, "closed_early"); if (open) RefreshPrimary(); return; }
            // a video watched to the end always counts (the last one grants the character), even if the shop was closed
            // meanwhile - only the celebration needs the shop open
            bool complete = AdRewards.AddVideo(sk.id);
            if (!open) return;
            if (complete) StartCoroutine(VideoReveal(sk));
            else
            {
                int left = AdRewards.VideosNeeded(sk.id) - AdRewards.VideosWatched(sk.id);
                MenuFeedback.Light();
                GameAudio.Play(Sfx.Reward, 0.8f);
                Toast(left == 1 ? "1 MORE VIDEO!" : left + " MORE VIDEOS!", AdStyle.GreenHi);
                RefreshAllCards();
                RefreshPrimary();
                StartCoroutine(PipPop(AdRewards.VideosWatched(sk.id) - 1));
            }
        });
    }

    IEnumerator PipPop(int i)
    {
        if (pips == null || i < 0 || i >= MaxPips) yield break;
        RectTransform r = pips[i].rectTransform;
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            float s = 1f + 0.6f * Mathf.Sin(Mathf.Clamp01(t / 0.4f) * Mathf.PI);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        r.localScale = Vector3.one;
    }

    // the last video: the same reveal as a purchase (spin-up, rarity flash, burst, UNLOCKED!, equipped)
    IEnumerator VideoReveal(CubeSkin sk)
    {
        busy = true;
        primaryRt.localScale = Vector3.one;
        HideHint();
        HideSkinAd();
        for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
        {
            float a = Smooth(t / 0.7f);
            spinBoost = Mathf.Lerp(0f, 900f, a);
            dimImage.color = new Color(0f, 0f, 0.02f, 0.5f * a);
            yield return null;
        }
        spinBoost = 0f;
        yawVel = 360f;
        rarityFlash = sk.RarityColor;
        reveal = 0f;
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Unlock, 0.75f);
        StartCoroutine(Burst(SubjectOnScreen(), sk.RarityColor));
        Toast("UNLOCKED FREE!", Color.Lerp(sk.RarityColor, Color.white, 0.25f));
        EquipSelected(sk, false);
        RefreshCollection();
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            dimImage.color = new Color(0f, 0f, 0.02f, 0.5f * (1f - t / 0.4f));
            yield return null;
        }
        dimImage.color = new Color(0f, 0f, 0.02f, 0f);
        busy = false;
    }

    // ------------------------------------------------------------------ FREE COINS: the + on the coin counter

    RectTransform plusRt, plusDot;
    Image plusDisc;
    float plusT;

    void BuildFreeCoinsPlus(Image coinPill)
    {
        RectTransform pill = coinPill.rectTransform;
        coinPill.raycastTarget = true;
        var b = coinPill.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(OpenFreeCoins);
        coinPill.gameObject.AddComponent<PressScale>();

        plusDisc = MainMenuController.NewImage(pill, "Plus", MenuIcons.Round, AdStyle.Green);
        plusDisc.raycastTarget = false;
        plusRt = plusDisc.rectTransform;
        MainMenuController.Place(plusRt, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(74f, 74f), new Vector2(0f, 0.5f));
        // a chunky white +
        Image h = MainMenuController.NewImage(plusRt, "H", MenuIcons.Pill, Color.white);
        h.raycastTarget = false;
        h.pixelsPerUnitMultiplier = 32f / 6f;
        MainMenuController.Place(h.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 12f), new Vector2(0.5f, 0.5f));
        Image v = MainMenuController.NewImage(plusRt, "V", MenuIcons.Pill, Color.white);
        v.raycastTarget = false;
        v.pixelsPerUnitMultiplier = 32f / 6f;
        MainMenuController.Place(v.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 38f), new Vector2(0.5f, 0.5f));
        // a small video badge on its corner: "this one is a video"
        Image vb = MainMenuController.NewImage(plusRt, "VideoBadge", MenuIcons.Round, Color.white);
        vb.raycastTarget = false;
        MainMenuController.Place(vb.rectTransform, new Vector2(1f, 0f), new Vector2(6f, -6f), new Vector2(34f, 34f), new Vector2(0.5f, 0.5f));
        Image vi = MainMenuController.NewImage(vb.rectTransform, "Icon", AdIcons.Video, AdStyle.GreenDeep);
        vi.raycastTarget = false;
        MainMenuController.Place(vi.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22f, 22f), new Vector2(0.5f, 0.5f));
        // the "something for you" dot
        Image dot = MainMenuController.NewImage(plusRt, "Dot", MenuIcons.Round, new Color(1f, 0.33f, 0.36f, 1f));
        dot.raycastTarget = false;
        plusDot = dot.rectTransform;
        MainMenuController.Place(plusDot, new Vector2(0f, 1f), new Vector2(4f, -4f), new Vector2(24f, 24f), new Vector2(0.5f, 0.5f));
    }

    void TickFreeCoins(float dt)
    {
        if (plusRt == null) return;
        plusT += dt;
        bool avail = AdRewards.ShopCoinsAvailable && Ads.RewardedReady;
        if (plusDot.gameObject.activeSelf != avail) plusDot.gameObject.SetActive(avail);
        Color want = avail ? AdStyle.Green : new Color(0.25f, 0.42f, 0.32f, 1f);
        if (plusDisc.color != want) plusDisc.color = want;
        float s = avail ? 1f + 0.07f * Mathf.Max(0f, Mathf.Sin(plusT * 3.4f)) : 1f;
        plusRt.localScale = new Vector3(s, s, 1f);
        if (freeSheet != null) TickFreeSheet(dt);
    }

    // ------------------------------------------------------------------ FREE COINS: the card

    RectTransform freeSheet, freeCard, freeStack, freeHalo;
    CanvasGroup freeGroup;
    AdButton freeBtn;
    TextMeshProUGUI freeAmount, freeLeft;
    float freeT;
    int freeClock = -1;
    bool freeClosing;

    void OpenFreeCoins()
    {
        if (busy || freeSheet != null || !open) return;
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiTap);
        Ads.Offer("shop_coins", "opened");
        HideHint();

        freeSheet = MainMenuController.NewRect(root, "FreeCoins");
        MainMenuController.Stretch(freeSheet);
        freeSheet.SetAsLastSibling();
        freeGroup = freeSheet.gameObject.AddComponent<CanvasGroup>();
        Image dim = MainMenuController.NewImage(freeSheet, "Dim", null, new Color(0.01f, 0.015f, 0.05f, 0.78f));
        MainMenuController.Stretch(dim.rectTransform);
        var db = dim.gameObject.AddComponent<Button>();
        db.transition = Selectable.Transition.None;
        db.onClick.AddListener(CloseFreeCoins);

        Image card = MainMenuController.NewImage(freeSheet, "Card", MenuIcons.Pill, Sheet);
        card.pixelsPerUnitMultiplier = 32f / 70f;
        freeCard = card.rectTransform;
        MainMenuController.Place(freeCard, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(840f, 940f), new Vector2(0.5f, 0.5f));
        Image rim = MainMenuController.NewImage(freeCard, "Rim", MenuIcons.Ring, new Color(1f, 0.8f, 0.27f, 0.45f));
        rim.type = Image.Type.Sliced;
        rim.pixelsPerUnitMultiplier = 32f / 70f;
        rim.raycastTarget = false;
        MainMenuController.Stretch(rim.rectTransform);

        var title = menu.NewText(freeCard, "Title", menu.TitleFont, 78f, Color.white, TextAlignmentOptions.Center);
        MainMenuController.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(760f, 96f), new Vector2(0.5f, 1f));
        title.text = "FREE COINS";
        title.characterSpacing = 4f;

        // the prize: a coin stack on a warm glow
        Image halo = MainMenuController.NewImage(freeCard, "Halo", MenuIcons.Round, new Color(1f, 0.78f, 0.25f, 0.16f));
        halo.raycastTarget = false;
        freeHalo = halo.rectTransform;
        MainMenuController.Place(freeHalo, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(330f, 330f), new Vector2(0.5f, 0.5f));
        Image stack = MainMenuController.NewImage(freeCard, "Stack", AdIcons.CoinStack, Color.white);
        stack.raycastTarget = false;
        stack.preserveAspect = true;
        freeStack = stack.rectTransform;
        MainMenuController.Place(freeStack, new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(250f, 250f), new Vector2(0.5f, 0.5f));

        freeAmount = menu.NewText(freeCard, "Amount", menu.TitleFont, 104f, AdStyle.Gold, TextAlignmentOptions.Center);
        MainMenuController.Place(freeAmount.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(700f, 120f), new Vector2(0.5f, 0.5f));
        freeAmount.text = "+" + Full(AdsConfig.ShopCoinsAmount);
        freeAmount.outlineWidth = 0.14f;
        freeAmount.outlineColor = new Color32(90, 50, 0, 255);

        freeBtn = AdButton.Create(freeCard, "Watch", new Vector2(640f, 150f), menu.TitleFont, menu.BodyFont, "WATCH VIDEO", WatchForCoins);
        freeBtn.Rect.anchoredPosition = new Vector2(0f, -200f);
        freeBtn.ReadySub = "GET " + Full(AdsConfig.ShopCoinsAmount) + " COINS FREE";

        freeLeft = menu.NewText(freeCard, "Left", menu.BodyFont, 30f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Center);
        MainMenuController.Place(freeLeft.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -318f), new Vector2(760f, 44f), new Vector2(0.5f, 0.5f));
        freeLeft.characterSpacing = 4f;

        var close = menu.NewText(freeCard, "Close", menu.BodyFont, 34f, new Color(1f, 1f, 1f, 0.55f), TextAlignmentOptions.Center);
        MainMenuController.Place(close.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(360f, 80f), new Vector2(0.5f, 0f));
        close.text = "CLOSE";
        close.characterSpacing = 6f;
        close.raycastTarget = true;
        var cb = close.gameObject.AddComponent<Button>();
        cb.transition = Selectable.Transition.None;
        cb.onClick.AddListener(CloseFreeCoins);

        freeT = 0f;
        freeClock = -1;
        freeClosing = false;
        RefreshFreeSheet();
    }

    void RefreshFreeSheet()
    {
        // the button stays where it is while waiting (no hole in the card): grey, the clock on it
        bool can = AdRewards.ShopCoinsAvailable;
        int left = AdRewards.ShopCoinsLeftToday;
        if (can)
        {
            freeBtn.WaitSub = null;
            freeBtn.SetLabel("WATCH VIDEO");
            freeLeft.text = left + " OF " + AdsConfig.ShopCoinsPerDay + " LEFT TODAY";
            freeLeft.color = new Color(1f, 1f, 1f, 0.7f);
            freeClock = -1;
            return;
        }
        int secs = left <= 0 ? AdRewards.UntilMidnight : AdRewards.ShopCoinsCooldown;
        if (secs == freeClock) return;
        freeClock = secs;
        freeBtn.SetLabel(left <= 0 ? "BACK TOMORROW" : "NEXT VIDEO SOON");
        freeBtn.WaitSub = (left <= 0 ? "MORE FREE COINS IN " : "READY IN ") + AdRewards.Clock(secs);
        freeLeft.text = left <= 0 ? "ALL " + AdsConfig.ShopCoinsPerDay + " USED TODAY" : left + " OF " + AdsConfig.ShopCoinsPerDay + " LEFT TODAY";
        freeLeft.color = new Color(1f, 1f, 1f, 0.55f);
    }

    void TickFreeSheet(float dt)
    {
        freeT += dt;
        if (!freeClosing)
        {
            freeGroup.alpha = Mathf.Clamp01(freeT / 0.18f);
            float s = Mathf.LerpUnclamped(0.86f, 1f, AdStyle.Back(freeT / 0.32f));
            freeCard.localScale = new Vector3(s, s, 1f);
        }
        float b = 0.5f + 0.5f * Mathf.Sin(freeT * 3f);
        freeHalo.localScale = Vector3.one * (1f + 0.08f * b);
        freeStack.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(freeT * 1.7f) * 4f);
        if (!watching) RefreshFreeSheet();
    }

    void WatchForCoins()
    {
        if (watching || freeClosing || !AdRewards.ShopCoinsAvailable) return;
        watching = true;
        freeBtn.Busy = true;
        Ads.Offer("shop_coins", "accepted");
        Ads.ShowRewarded("shop_coins", earned =>
        {
            watching = false;
            if (freeBtn != null) freeBtn.Busy = false;
            if (!earned) { Ads.Offer("shop_coins", "closed_early"); return; }
            int from = SaveSystem.Coins;
            int paid = AdRewards.PayShopCoins();
            if (open) StartCoroutine(PourCoins(from, paid));
        });
    }

    // earned: the card lets go, the coins pour from where the stack was into the counter, which counts up
    IEnumerator PourCoins(int from, int paid)
    {
        busy = true;
        Vector2 start = freeStack != null ? (Vector2)flightLayer.InverseTransformPoint(freeStack.position) : Vector2.zero;
        GameAudio.Play(Sfx.Reward);
        Haptics.MediumImpact();
        if (freeAmount != null) freeAmount.text = "+" + Full(paid) + "!";
        yield return CloseFreeRoutine(0.25f);
        flightLayer.SetAsLastSibling();
        Vector2 end = flightLayer.InverseTransformPoint(coinIcon.position);
        const float flight = 0.6f, stagger = 0.035f;
        float total = stagger * FlightCount + flight;
        int lastHit = -1;
        for (float t = 0f; t < total + 0.1f; t += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < FlightCount; i++)
            {
                float k = (t - i * stagger) / flight;
                RectTransform f = flights[i];
                bool live = k > 0f && k < 1f;
                if (f.gameObject.activeSelf != live) f.gameObject.SetActive(live);
                if (k >= 1f && i > lastHit) { lastHit = i; if (i % 3 == 0) GameAudio.Play(Sfx.Tick, 0.3f, 1.3f); }
                if (!live) continue;
                float e = k * k * (3f - 2f * k);
                Vector2 mid = (start + end) * 0.5f + new Vector2((i % 2 == 0 ? 1f : -1f) * 180f, 120f);
                f.anchoredPosition = Vector2.Lerp(Vector2.Lerp(start, mid, e), Vector2.Lerp(mid, end, e), e);
                float sc = Mathf.Lerp(1.15f, 0.6f, e);
                f.localScale = new Vector3(sc, sc, 1f);
            }
            float c = Mathf.Clamp01((t - flight * 0.8f) / (total - flight * 0.8f));
            shownCoins = Mathf.Lerp(from, from + paid, Smooth(c));
            float punchS = 1f + 0.12f * Mathf.Sin(Mathf.Clamp01((t - flight) / 0.6f) * Mathf.PI);
            coinIcon.localScale = new Vector3(punchS, punchS, 1f);
            yield return null;
        }
        for (int i = 0; i < FlightCount; i++) flights[i].gameObject.SetActive(false);
        coinIcon.localScale = Vector3.one;
        shownCoins = SaveSystem.Coins;
        Toast("+" + Full(paid) + " COINS!", AdStyle.Gold);
        RefreshAllCards();
        RefreshPrimary();
        busy = false;
    }

    void CloseFreeCoins()
    {
        if (freeSheet == null || freeClosing || watching) return;
        GameAudio.Play(Sfx.UiBack);
        StartCoroutine(CloseFreeRoutine(0.16f));
    }

    IEnumerator CloseFreeRoutine(float secs)
    {
        if (freeSheet == null || freeClosing) yield break;
        freeClosing = true;
        float a0 = freeGroup.alpha;
        for (float t = 0f; t < secs; t += Time.unscaledDeltaTime)
        {
            float k = t / secs;
            freeGroup.alpha = a0 * (1f - k);
            float s = Mathf.Lerp(1f, 0.94f, k);
            freeCard.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Destroy(freeSheet.gameObject);
        freeSheet = null;
        freeBtn = null;
        freeClosing = false;
    }

    // ------------------------------------------------------------------ tests

    /// <summary>Tests: open the FREE COINS card / watch its video / watch one for the selected video character.</summary>
    public void DebugOpenFreeCoins() => OpenFreeCoins();
    public void DebugWatchFreeCoins() => WatchForCoins();
    public void DebugSelectVideoSkin()
    {
        for (int i = 0; i < catalog.skins.Count; i++)
            if (IsVideoSkin(catalog.skins[i]) && !SaveSystem.Owns(catalog.skins[i].id)) { SnapTo(i); Select(i); return; }
    }
    public void DebugWatchForSelected() { if (selected >= 0) OnPrimary(); }
}
