using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 3.15 ONLY (Scene315.Active; added by itself when the scene loads) - the run's ad moments around the death screen:
///
///   x2 COINS     a green video button between the journey strip and TAP TO RESTART, once the score has counted up
///                (~1.2 s) and any level-unlock celebration is done: "x2 COINS / +N COINS FREE". Every run that picked up
///                AdsConfig.DoubleCoinsMinCoins coins, never when the diamond 2x COINS doubler ran. Earned: the button turns
///                gold ("COINS DOUBLED!"), coins burst into the death screen's coin row and its number counts up; the extra
///                goes straight to the wallet (never onto the run's counter, so the character booster is not paid on it).
///                TAP TO RESTART moves down while the button is there so the two never touch.
///   interstitial on TAP TO RESTART only (never on MENU, never during play, never in the tutorial), when Ads pacing says
///                so: the restart tap is held, the ad plays, the run restarts as it closes. Skipped on the death that
///                unlocked a level (the celebration) - it simply waits for a later break.
///   run count    Ads.RunFinished(seconds) when the final game-over screen comes up (after any revive).
///   Remove Ads   right after an interstitial closes, from the 5th one, at most every 3 days: a small card
///                "TIRED OF ADS?" with the $1.99 purchase (DEBUG store for now) and NO THANKS.
/// Taps on the button never restart (RunnerHUD.tapBlocker). Nothing allocates per frame while idle.
/// </summary>
[DefaultExecutionOrder(1220)]
public class AdsRun315 : MonoBehaviour
{
    const float ButtonY = -452f, ButtonShowAt = 1.15f, RetryDrop = 150f;
    // Hard / Ultra runs put the DifficultyBonus312 chip ("HARD BONUS x1.2") in the same gap under the journey strip: the
    // button and TAP TO RESTART then go this much lower, so the three never touch
    const float ChipShift = 72f;
    float buttonY = ButtonY;
    static readonly Vector2 ButtonSize = new Vector2(620f, 138f);
    const string PromptKey = "Bloop.Ads.RemoveAdsPromptUnix";

    CubeRailRunner runner;
    RunnerHUD hud;
    CoinCollector collector;
    CoinCounterUI coinUI;
    EarlyBoostOffer offers;
    LevelUnlockedUI unlockUI;
    Hud36 hud36;
    TMP_FontAsset fTitle, fBody;

    Canvas canvas;
    RectTransform root, fx;
    AdButton x2;
    CanvasGroup x2Group;

    System.Func<Vector2, bool> myBlocker, prevBlocker;

    bool wasOver, runLive, panelWas, counted, celebrated, offerChecked, offerOn, doubled, interstitialPending, promptOpen;
    float runStart, panelT, x2T = -1f, waitReady;
    int coinsAtOffer;

    /// <summary>Tests: the x2 button is up / the video for it is playing / it paid.</summary>
    public bool X2Showing => x2 != null && x2.gameObject.activeSelf;
    public bool X2Paid => doubled;
    public bool InterstitialPending => interstitialPending;
    /// <summary>Tests: offer the x2 button even under the coin minimum.</summary>
    public static bool DebugAlwaysX2;

    // ------------------------------------------------------------------ boot: one per 3.15 scene

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        TryAdd();
    }

    static void OnLoaded(Scene s, LoadSceneMode m) => TryAdd();

    static void TryAdd()
    {
        if (!Scene315.Active || FindFirstObjectByType<AdsRun315>() != null) return;
        if (FindFirstObjectByType<CubeRailRunner>() == null) return;
        new GameObject("AdsRun315").AddComponent<AdsRun315>();
    }

    void Start()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        hud = runner != null ? runner.GetComponent<RunnerHUD>() : null;
        if (runner == null || hud == null) { enabled = false; return; }
        collector = runner.GetComponent<CoinCollector>();
        coinUI = runner.GetComponent<CoinCounterUI>();
        offers = FindFirstObjectByType<EarlyBoostOffer>();
        unlockUI = FindFirstObjectByType<LevelUnlockedUI>();
        hud36 = FindFirstObjectByType<Hud36>();
        fTitle = hud36 != null ? hud36.scoreFont : null;
        fBody = hud36 != null && hud36.labelFont != null ? hud36.labelFont : fTitle;
        Ads.Init();
        Build();
    }

    void OnDestroy()
    {
        if (hud != null && hud.tapBlocker == myBlocker) hud.tapBlocker = prevBlocker;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    // ------------------------------------------------------------------ per frame

    void Update()
    {
        HookBlocker();
        float dt = Time.unscaledDeltaTime;

        // a fresh run (or a revive continuing one) is live
        bool live = runner.IsRunning && !runner.IsGameOver;
        if (live && !runLive && !wasOver) runStart = Time.unscaledTime;
        if (live) runLive = true;

        bool over = runner.IsGameOver;
        if (!over && wasOver) ResetDeath();          // restarted, or revived
        wasOver = over;
        if (!over) return;

        if (unlockUI != null && unlockUI.Busy) celebrated = true;
        RectTransform panel = hud.GameOverPanelRect;
        bool panelUp = panel != null && panel.gameObject.activeInHierarchy;
        if (panelUp && !panelWas) OnPanelShown();
        panelWas = panelUp;
        if (!panelUp) return;
        panelT += dt;

        if (!offerChecked && panelT >= ButtonShowAt && (unlockUI == null || !unlockUI.Busy)) CheckOffer();
        if (x2T >= 0f) AnimateX2(dt);
    }

    void ResetDeath()
    {
        panelWas = counted = celebrated = offerChecked = offerOn = doubled = false;
        panelT = 0f;
        x2T = -1f;
        waitReady = 0f;
        if (x2 != null) { x2.gameObject.SetActive(false); x2.Busy = false; x2.Unfreeze(); }
        hud.retryDrop = 0f;
        if (!runner.IsRunning) runLive = false;
    }

    void OnPanelShown()
    {
        panelT = 0f;
        if (counted) return;
        counted = true;
        float secs = runLive ? Time.unscaledTime - runStart : 0f;
        runLive = false;
        if (!TutorialManager.Running) Ads.RunFinished(secs);   // tutorial runs never count toward ads
    }

    // ------------------------------------------------------------------ x2 COINS

    void CheckOffer()
    {
        int coins = collector != null ? collector.currentScore : 0;
        bool eligible = AdsConfig.DoubleCoinsOn && !TutorialManager.Running && !doubled
                        && (coins >= AdsConfig.DoubleCoinsMinCoins || (DebugAlwaysX2 && coins > 0))
                        && (offers == null || !offers.DoublerOn);
        if (!eligible) { offerChecked = true; return; }
        // a video may still be loading: wait up to 3 s for one, then let this death go without the offer
        if (!Ads.RewardedReady)
        {
            waitReady += Time.unscaledDeltaTime;
            if (waitReady > 3f) offerChecked = true;
            return;
        }
        offerChecked = true;
        offerOn = true;
        coinsAtOffer = coins;
        x2.SetLabel("x2 COINS");
        x2.ReadySub = "+" + ChUI.N(coins) + " COINS  ·  FREE VIDEO";
        x2.gameObject.SetActive(true);
        x2.Face.color = AdStyle.Green;
        x2.Busy = false;
        x2T = 0f;
        RectTransform panel = hud.GameOverPanelRect;
        var chip = panel != null ? panel.Find("DifficultyBonusChip") as RectTransform : null;
        bool chipOn = chip != null && chip.gameObject.activeInHierarchy;
        buttonY = chipOn ? ButtonY - ChipShift : ButtonY;
        hud.retryDrop = chipOn ? RetryDrop + ChipShift : RetryDrop;
        Ads.Offer("double_coins", "shown");
    }

    void AnimateX2(float dt)
    {
        x2T += dt;
        float k = AdStyle.Back(x2T / 0.4f);
        x2Group.alpha = Mathf.Clamp01(x2T / 0.2f);
        x2.Rect.anchoredPosition = new Vector2(0f, buttonY - (1f - Mathf.Clamp01(x2T / 0.4f)) * 40f);
        if (!doubled) x2.Pop = Mathf.LerpUnclamped(0.6f, 1f, k);
    }

    void OnX2Tapped()
    {
        if (doubled || x2.Busy || Ads.IsShowing) return;
        if (!x2.Ready) { x2.Click(); return; }
        x2.Busy = true;
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiTap);
        Ads.Offer("double_coins", "accepted");
        Ads.ShowRewarded("double_coins", earned =>
        {
            x2.Busy = false;
            if (!earned || !runner.IsGameOver) { Ads.Offer("double_coins", "closed_early"); return; }
            StartCoroutine(PayX2());
        });
    }

    IEnumerator PayX2()
    {
        doubled = true;
        int now = collector != null ? collector.currentScore : coinsAtOffer;
        int extra = Mathf.Max(coinsAtOffer, now);
        SaveSystem.AddCoins(extra);
        SaveSystem.Flush();
        Ads.Offer("double_coins", "earned");
        Debug.Log($"[AdsRun315] x2 COINS: +{extra} (wallet {SaveSystem.Coins})");

        // the button turns gold and says so
        x2.Face.color = AdStyle.Gold;
        x2.Label.color = AdStyle.Ink;
        x2.Label.outlineWidth = 0f;
        x2.SetLabel("COINS DOUBLED!");
        x2.ReadySub = "+" + ChUI.N(extra) + " COINS IN YOUR WALLET";
        x2.Sub.color = new Color(AdStyle.Ink.r, AdStyle.Ink.g, AdStyle.Ink.b, 0.8f);
        x2.BadgeIcon.sprite = ChallengeIcons.Check;
        x2.BadgeIcon.color = new Color(0.85f, 0.55f, 0.05f, 1f);
        x2.Freeze();   // its own look (green / grey, shine, breathe) stops here
        x2.Sub.text = x2.ReadySub;
        Haptics.MediumImpact();
        GameAudio.Play(Sfx.Reward);

        // coins burst out of the button and stream into the death screen's coin row, which counts up
        RectTransform row = hud.GameOverCoinRow;
        Sprite coin = coinUI != null && coinUI.CoinSprite != null ? coinUI.CoinSprite : MenuIcons.Coin;
        Vector2 from = x2.Rect.anchoredPosition;
        Vector2 to = row != null ? (Vector2)fx.InverseTransformPoint(row.TransformPoint(row.rect.center)) + new Vector2(-70f, 0f) : new Vector2(0f, -64f);
        const int N = 14;
        for (int i = 0; i < N; i++) StartCoroutine(Fly(coin, from, to, i * 0.035f));
        int baseShown = now;
        for (float t = 0f; t < 1.1f; t += Time.unscaledDeltaTime)
        {
            float pop = 1f + 0.1f * Mathf.Sin(Mathf.Clamp01(t / 0.3f) * Mathf.PI);
            x2.Rect.localScale = new Vector3(pop, pop, 1f);
            float c = Mathf.Clamp01((t - 0.45f) / 0.55f);
            hud.SetGameOverCoins(baseShown + Mathf.RoundToInt(extra * AdStyle.EaseOut(c)));
            yield return null;
        }
        hud.SetGameOverCoins(baseShown + extra);
        x2.Rect.localScale = Vector3.one;
        // stays as a gold receipt until the restart
    }

    IEnumerator Fly(Sprite sp, Vector2 a, Vector2 b, float delay)
    {
        for (float d = 0f; d < delay; d += Time.unscaledDeltaTime) yield return null;
        Image img = AdStyle.Img(fx, "Coin", sp, Color.white);
        img.preserveAspect = true;
        RectTransform r = img.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(64f, 64f);
        Vector2 scatter = a + Random.insideUnitCircle * 120f + new Vector2(0f, 70f);
        Vector2 mid = (scatter + b) * 0.5f + new Vector2(Random.Range(-160f, 160f), 90f);
        for (float x = 0f; x < 0.75f; x += Time.unscaledDeltaTime)
        {
            Vector2 p;
            if (x < 0.2f) p = Vector2.Lerp(a, scatter, AdStyle.EaseOut(x / 0.2f));
            else { float k = Mathf.SmoothStep(0f, 1f, (x - 0.2f) / 0.55f); p = Vector2.Lerp(Vector2.Lerp(scatter, mid, k), Vector2.Lerp(mid, b, k), k); }
            r.anchoredPosition = p;
            float s = x < 0.2f ? Mathf.Lerp(0.5f, 1.1f, x / 0.2f) : Mathf.Lerp(1.1f, 0.6f, (x - 0.2f) / 0.55f);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Destroy(img.gameObject);
        GameAudio.Play(Sfx.Tick, 0.35f, 1.3f);
    }

    // ------------------------------------------------------------------ taps: the button, then the interstitial

    void HookBlocker()
    {
        if (myBlocker == null) myBlocker = Blocks;
        if (hud.tapBlocker != myBlocker)
        {
            prevBlocker = hud.tapBlocker;
            hud.tapBlocker = myBlocker;
        }
    }

    // RunnerHUD asks before a death-screen tap restarts. True = not a restart.
    // Other scripts wrap the same hook (ChallengeDeathUI wraps whatever was there); if one wrapped this one and was then
    // wrapped again by it, the chain loops back here - the guard answers "not mine" to the inner call.
    bool inBlocks;
    bool Blocks(Vector2 p)
    {
        if (inBlocks) return false;
        inBlocks = true;
        try { return BlocksInner(p); }
        finally { inBlocks = false; }
    }

    bool BlocksInner(Vector2 p)
    {
        if (interstitialPending || promptOpen || Ads.IsShowing) return true;
        if (prevBlocker != null && prevBlocker(p)) return true;   // another button (challenges, ...) took it
        // the button pops up where a player may already be tapping to restart: in its first TapGrace seconds a tap on it
        // is still a restart (what that finger meant), never an accidental video
        // once paid, the gold "COINS DOUBLED!" is only a receipt: a tap on it is a restart like anywhere else
        if (x2 != null && x2.gameObject.activeSelf && !doubled && x2T >= TapGrace && Hit(x2.Rect, p, 24f))
        {
            OnX2Tapped();
            return true;
        }
        // a real restart: the interstitial goes here when the pacing allows it
        if (TutorialManager.Running || celebrated) return false;
        if (!Ads.InterstitialAllowed(out string why))
        {
            Debug.Log("[AdsRun315] restart without interstitial: " + why);
            return false;
        }
        interstitialPending = true;
        StartCoroutine(AdBreak());
        return true;
    }

    static bool Hit(RectTransform r, Vector2 screen, float pad)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r, screen, null, out Vector2 lp)) return false;
        Rect rc = r.rect;
        return lp.x >= rc.xMin - pad && lp.x <= rc.xMax + pad && lp.y >= rc.yMin - pad && lp.y <= rc.yMax + pad;
    }

    const float TapGrace = 0.4f;
    const float AdBreakSeconds = 0.75f;
    RectTransform adBreak;

    // A beat between the restart tap and the ad. Google counts clicks on an ad that appeared under a tapping finger as
    // accidental (invalid traffic - the usual reason AdMob limits an account), so: the screen dims, a small "AD" chip says
    // what is coming, every tap is eaten (interstitialPending), and only then the ad shows. It also feels fair, not sudden.
    IEnumerator AdBreak()
    {
        adBreak = new GameObject("AdBreak", typeof(RectTransform)).GetComponent<RectTransform>();
        adBreak.SetParent(root, false);
        AdStyle.Stretch(adBreak);
        var g = adBreak.gameObject.AddComponent<CanvasGroup>();
        g.alpha = 0f;
        var dim = AdStyle.Img(adBreak, "Dim", null, new Color(0.02f, 0.03f, 0.08f, 0.96f));
        AdStyle.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        // [AD] BREAK, a thin bar filling while it waits, a thank-you line - centred, nothing else on screen
        var mid = new GameObject("Mid", typeof(RectTransform)).GetComponent<RectTransform>();
        mid.SetParent(adBreak, false);
        AdStyle.Place(mid, new Vector2(0f, 30f), new Vector2(600f, 300f));
        var badge = AdStyle.Pill(mid, "Badge", AdStyle.Gold, 76f);
        AdStyle.Place(badge.rectTransform, new Vector2(-112f, 40f), new Vector2(128f, 76f));
        var ad = AdStyle.Text(badge.rectTransform, "Ad", fTitle, 46f, AdStyle.Ink);
        AdStyle.Stretch(ad.rectTransform);
        ad.text = "AD";
        var brk = AdStyle.Text(mid, "Break", fTitle, 64f, Color.white, TextAlignmentOptions.Left);
        AdStyle.Place(brk.rectTransform, new Vector2(78f, 43f), new Vector2(260f, 90f));
        brk.text = "BREAK";
        brk.characterSpacing = 4f;
        var track = AdStyle.Pill(mid, "Track", new Color(1f, 1f, 1f, 0.14f), 10f);
        AdStyle.Place(track.rectTransform, new Vector2(0f, -38f), new Vector2(360f, 10f));
        var fill = AdStyle.Pill(track.rectTransform, "Fill", AdStyle.Gold, 10f);
        var fr = fill.rectTransform;
        fr.anchorMin = new Vector2(0f, 0f); fr.anchorMax = new Vector2(0f, 1f); fr.pivot = new Vector2(0f, 0.5f);
        fr.anchoredPosition = Vector2.zero; fr.sizeDelta = new Vector2(0f, 0f);
        var thanks = AdStyle.Text(mid, "Thanks", fBody, 32f, new Color(1f, 1f, 1f, 0.6f));
        AdStyle.Place(thanks.rectTransform, new Vector2(0f, -100f), new Vector2(900f, 50f));
        thanks.text = "THANKS FOR KEEPING BLOOP FREE";
        thanks.characterSpacing = 3f;

        for (float t = 0f; t < AdBreakSeconds; t += Time.unscaledDeltaTime)
        {
            g.alpha = AdStyle.EaseOut(t / 0.2f);
            float s = Mathf.LerpUnclamped(0.9f, 1f, AdStyle.Back(t / 0.35f));
            mid.localScale = new Vector3(s, s, 1f);
            fr.sizeDelta = new Vector2(360f * Mathf.Clamp01(t / AdBreakSeconds), 0f);
            yield return null;
        }
        g.alpha = 1f;
        fr.sizeDelta = new Vector2(360f, 0f);
        Ads.TryInterstitial("restart", () => StartCoroutine(AfterInterstitial()));
    }

    IEnumerator AfterInterstitial()
    {
        yield return null;   // let the ad's close settle (audio, time) for a frame
        if (adBreak != null) { Destroy(adBreak.gameObject); adBreak = null; }
        if (PromptDue())
        {
            promptOpen = true;
            bool done = false;
            ShowRemoveAdsPrompt(() => done = true);
            while (!done) yield return null;
            promptOpen = false;
        }
        interstitialPending = false;
        if (runner != null && runner.IsGameOver && !MenuLoader.Busy) runner.Restart();
    }

    // ------------------------------------------------------------------ Remove Ads soft prompt

    bool PromptDue()
    {
        if (Ads.Removed || Ads.InterstitialsTotal < AdsConfig.RemoveAdsPromptAfterInterstitials) return false;
        long.TryParse(PlayerPrefs.GetString(PromptKey, "0"), out long last);
        long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return now - last >= AdsConfig.RemoveAdsPromptEveryDays * 86400f;
    }

    void ShowRemoveAdsPrompt(System.Action closed)
    {
        PlayerPrefs.SetString(PromptKey, System.DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
        PlayerPrefs.Save();
        Ads.Offer("remove_ads_prompt", "shown");
        StartCoroutine(PromptRoutine(closed));
    }

    IEnumerator PromptRoutine(System.Action closed)
    {
        RectTransform layer = new GameObject("RemoveAdsPrompt", typeof(RectTransform)).GetComponent<RectTransform>();
        layer.SetParent(root, false);
        AdStyle.Stretch(layer);
        var g = layer.gameObject.AddComponent<CanvasGroup>();
        Image dim = AdStyle.Img(layer, "Dim", null, new Color(0.01f, 0.02f, 0.06f, 0.72f));
        AdStyle.Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        Image card = AdStyle.Pill(layer, "Card", new Color(0.07f, 0.09f, 0.18f, 0.98f), 120f);
        AdStyle.Place(card.rectTransform, new Vector2(0f, 60f), new Vector2(860f, 760f));
        card.raycastTarget = true;
        RectTransform c = card.rectTransform;
        Image rim = AdStyle.Img(c, "Rim", MenuIcons.Ring, new Color(1f, 0.8f, 0.27f, 0.55f));
        rim.type = Image.Type.Sliced;
        rim.pixelsPerUnitMultiplier = 32f / 60f;
        AdStyle.Stretch(rim.rectTransform);

        // a crossed-out video badge: "no more of these"
        Image disc = AdStyle.Img(c, "Disc", MenuIcons.Round, new Color(1f, 1f, 1f, 0.08f));
        AdStyle.Place(disc.rectTransform, new Vector2(0f, 220f), new Vector2(190f, 190f));
        Image vid = AdStyle.Img(c, "Video", AdIcons.Video, new Color(1f, 1f, 1f, 0.9f));
        AdStyle.Place(vid.rectTransform, new Vector2(0f, 220f), new Vector2(120f, 120f));
        Image bar = AdStyle.Pill(c, "Cross", new Color(1f, 0.38f, 0.42f, 1f), 18f);
        AdStyle.Place(bar.rectTransform, new Vector2(0f, 220f), new Vector2(190f, 18f));
        bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -38f);
        // bought right here: the badge turns into a gold crown (YOU'RE PREMIUM)
        Image crown = AdStyle.Img(c, "Crown", JourneyIcons.Crown, AdStyle.Gold);
        AdStyle.Place(crown.rectTransform, new Vector2(0f, 226f), new Vector2(124f, 124f));
        crown.gameObject.SetActive(false);

        var title = AdStyle.Text(c, "Title", fTitle, 70f, Color.white);
        AdStyle.Place(title.rectTransform, new Vector2(0f, 60f), new Vector2(800f, 90f));
        title.text = "TIRED OF ADS?";
        var body = AdStyle.Text(c, "Body", fBody, 34f, new Color(1f, 1f, 1f, 0.78f));
        AdStyle.Place(body.rectTransform, new Vector2(0f, -20f), new Vector2(760f, 50f));
        body.text = "REMOVE THEM FOREVER  ·  ONE TIME";
        body.characterSpacing = 3f;
        var small = AdStyle.Text(c, "Small", fBody, 26f, new Color(1f, 1f, 1f, 0.5f));
        AdStyle.Place(small.rectTransform, new Vector2(0f, -66f), new Vector2(760f, 40f));
        small.text = "free reward videos stay - you choose them";

        bool done = false;
        Image buy = AdStyle.Pill(c, "Buy", AdStyle.Gold, 128f);
        AdStyle.Place(buy.rectTransform, new Vector2(0f, -170f), new Vector2(640f, 128f));
        var bt = AdStyle.Text(buy.rectTransform, "Label", fTitle, 50f, AdStyle.Ink);
        AdStyle.Stretch(bt.rectTransform);
        bt.text = "REMOVE ADS  " + Store.RemoveAdsPrice;
        bt.characterSpacing = 3f;
        buy.raycastTarget = true;
        buy.gameObject.AddComponent<PressScale>();
        var bb = buy.gameObject.AddComponent<Button>();
        bb.transition = Selectable.Transition.None;
        bb.onClick.AddListener(() =>
        {
            if (Store.Busy || Ads.Removed) return;
            MenuFeedback.Selection();
            Ads.Offer("remove_ads_prompt", "buy");
            bt.text = "...";
            Store.BuyRemoveAds((ok, msg) =>
            {
                if (!ok) { bt.text = "REMOVE ADS  " + Store.RemoveAdsPrice; return; }
                // 2026-12-07: the card says thank you before it goes - crown, YOU'RE PREMIUM, AD-FREE FOREVER
                if (layer == null) return;
                disc.color = new Color(AdStyle.Gold.r, AdStyle.Gold.g, AdStyle.Gold.b, 0.16f);
                vid.gameObject.SetActive(false);
                bar.gameObject.SetActive(false);
                crown.gameObject.SetActive(true);
                title.text = "YOU'RE PREMIUM";
                title.color = AdStyle.Gold;
                body.text = "NO MORE ADS BETWEEN RUNS";
                small.text = "thank you for supporting Bloop!";
                bt.text = "AD-FREE FOREVER";
                Transform noThanks = c.Find("NoThanks");
                if (noThanks != null) noThanks.gameObject.SetActive(false);
                Transform closeX = c.Find("CloseX");
                if (closeX != null) closeX.gameObject.SetActive(false);
                Haptics.MediumImpact(); GameAudio.Play(Sfx.Unlock, 0.7f);
                AdsRunner.After(1.8f, () => done = true);
            });
        });

        // X (user 12-12): a round frosted close in the card's top-right corner, as Settings has
        Image xBack = AdStyle.Img(c, "CloseX", MenuIcons.Round, new Color(1f, 1f, 1f, 0.12f));
        AdStyle.Place(xBack.rectTransform, new Vector2(430f - 74f, 380f - 74f), new Vector2(86f, 86f));
        xBack.raycastTarget = true;
        Image xIcon = AdStyle.Img(xBack.rectTransform, "X", JourneyIcons.Close, new Color(1f, 1f, 1f, 0.92f));
        AdStyle.Place(xIcon.rectTransform, Vector2.zero, new Vector2(38f, 38f));
        xIcon.raycastTarget = false;
        var xb = xBack.gameObject.AddComponent<Button>();
        xb.transition = Selectable.Transition.None;
        xb.onClick.AddListener(() => { if (Ads.Removed) return; Ads.Offer("remove_ads_prompt", "declined"); GameAudio.Play(Sfx.UiBack); done = true; });

        var no = AdStyle.Text(c, "NoThanks", fBody, 34f, new Color(1f, 1f, 1f, 0.6f));
        AdStyle.Place(no.rectTransform, new Vector2(0f, -300f), new Vector2(420f, 80f));
        no.text = "NO THANKS";
        no.characterSpacing = 6f;
        no.raycastTarget = true;
        var nb = no.gameObject.AddComponent<Button>();
        nb.transition = Selectable.Transition.None;
        nb.onClick.AddListener(() => { Ads.Offer("remove_ads_prompt", "declined"); GameAudio.Play(Sfx.UiBack); done = true; });

        for (float t = 0f; !done; t += Time.unscaledDeltaTime)
        {
            g.alpha = Mathf.Clamp01(t / 0.2f);
            float s = Mathf.LerpUnclamped(0.85f, 1f, AdStyle.Back(t / 0.35f));
            c.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        for (float t = 0f; t < 0.18f; t += Time.unscaledDeltaTime) { g.alpha = 1f - t / 0.18f; yield return null; }
        Destroy(layer.gameObject);
        closed?.Invoke();
    }

    // ------------------------------------------------------------------ UI

    void Build()
    {
        var go = new GameObject("AdsRun315Canvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 130;   // over the HUD and the death screen (100), under the revive card (140) and pause (300)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;   // the same as RunnerHUD, so the button sits where the death screen expects it
        go.AddComponent<GraphicRaycaster>();
        root = (RectTransform)go.transform;

        var holder = new GameObject("X2", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(root, false);
        AdStyle.Stretch(holder);
        x2Group = holder.gameObject.AddComponent<CanvasGroup>();
        x2Group.blocksRaycasts = false;   // taps are read by RunnerHUD's blocker (raw touches)
        x2 = AdButton.Create(holder, "X2Coins", ButtonSize, fTitle, fBody, "x2 COINS", null, "x2");
        x2.Rect.anchoredPosition = new Vector2(0f, ButtonY);
        x2.gameObject.SetActive(false);

        fx = new GameObject("Fx", typeof(RectTransform)).GetComponent<RectTransform>();
        fx.SetParent(root, false);
        AdStyle.Stretch(fx);
    }

    // ------------------------------------------------------------------ tests

    /// <summary>Tests: put the x2 button up now on the death screen (skips the coin minimum; still needs a video).</summary>
    public void DebugOfferNow()
    {
        offerChecked = false;
        bool keep = DebugAlwaysX2;
        DebugAlwaysX2 = true;
        CheckOffer();
        DebugAlwaysX2 = keep;
    }

    public void DebugTapX2() { if (X2Showing) OnX2Tapped(); }
    public void DebugPrompt() { if (!promptOpen) { promptOpen = true; ShowRemoveAdsPrompt(() => promptOpen = false); } }
}
