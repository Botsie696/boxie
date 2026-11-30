using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Game scene (added by CheckpointRunController): challenges on the game-over screen.
///   diamonds  RunnerHUD shows the run's diamonds beside its coins (diamondCount hook).
///   banner    every challenge finished this run (and a finished set) drops in at the top, one after another, .io style:
///             a gold ribbon "CHALLENGE COMPLETE!" with the challenge under it, a burst of rays and sparks, then the reward
///             flies into a small wallet (diamonds, coins) that counts up.
///   button    CHALLENGES under the tap prompt, with a "k/5" badge ("!" while a completion waits for its unlock show);
///             it opens ChallengesPopup, and blocks the tap-to-restart while it is open.
/// </summary>
[DefaultExecutionOrder(1200)]
public class ChallengeDeathUI : MonoBehaviour
{
    CubeRailRunner runner;
    RunnerHUD hud;
    DynamicPathGenerator gen;
    TMP_FontAsset fTitle, fBody;

    Canvas canvas;
    RectTransform root, btn, badge, wallet, gemPill, coinPill, fx;
    CanvasGroup group, walletGroup;
    TextMeshProUGUI badgeText, gemText, coinText;
    Image btnGlow;
    float shownGems, shownCoins, gemPunch, coinPunch, t, shownFor;
    bool panelWas;
    Coroutine seq;
    readonly Vector3[] corners = new Vector3[4];

    void Start()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        hud = runner != null ? runner.GetComponent<RunnerHUD>() : null;
        if (hud == null) { enabled = false; return; }
        var h36 = FindFirstObjectByType<Hud36>();
        if (h36 != null) { fTitle = h36.scoreFont; fBody = h36.labelFont != null ? h36.labelFont : h36.scoreFont; }

        hud.diamondCount = () => gen != null ? gen.Diamonds : 0;
        hud.diamondSprite = () => ChUI.Gem;
        var prev = hud.tapBlocker;
        hud.tapBlocker = p => (prev != null && prev(p)) || Blocks(p);
        var _ = ChallengeSystem.Save;
        Build();
    }

    bool Blocks(Vector2 screen)
    {
        if (ChallengesPopup.IsOpen) return true;
        if (btn == null || !btn.gameObject.activeInHierarchy || group.alpha < 0.5f) return false;
        btn.GetWorldCorners(corners);   // overlay canvas: world = screen
        Rect r = new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
        r.xMin -= 20f; r.xMax += 20f; r.yMin -= 20f; r.yMax += 20f;
        return r.Contains(screen);
    }

    void Build()
    {
        var go = new GameObject("ChallengeDeathCanvas", typeof(RectTransform));
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;   // over the HUD (100), under the revive offer (140) and pause (300)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        root = ChUI.Rect(go.transform, "Safe");
        MainMenuController.Stretch(root);
        root.gameObject.AddComponent<SafeArea>();
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        // CHALLENGES button, under "tap anywhere" (prompt at -560 from the centre)
        Image face = ChUI.Pill(root, "Challenges", new Color(0.06f, 0.08f, 0.16f, 0.92f), 116f);
        btn = face.rectTransform;
        ChUI.Place(btn, new Vector2(0.5f, 0.5f), new Vector2(0f, -720f), new Vector2(580f, 116f), new Vector2(0.5f, 0.5f));
        btnGlow = ChUI.Img(btn, "Glow", MenuIcons.SoftPill, new Color(1f, 0.8f, 0.3f, 0f));
        MainMenuController.Stretch(btnGlow.rectTransform);
        btnGlow.rectTransform.offsetMin = new Vector2(-40f, -40f); btnGlow.rectTransform.offsetMax = new Vector2(40f, 40f);
        btnGlow.transform.SetAsFirstSibling();
        var rim = ChUI.Pill(btn, "Rim", ChUI.Gold, 116f);
        MainMenuController.Stretch(rim.rectTransform);
        rim.rectTransform.offsetMin = new Vector2(-4f, -4f); rim.rectTransform.offsetMax = new Vector2(4f, 4f);
        rim.transform.SetSiblingIndex(1);
        face.transform.SetAsLastSibling();
        // the face Image is the button itself: put the rim behind it by drawing a separate fill on top
        var fill = ChUI.Pill(btn, "Fill", new Color(0.06f, 0.08f, 0.16f, 1f), 116f);
        MainMenuController.Stretch(fill.rectTransform);
        face.color = new Color(1f, 1f, 1f, 0f);
        ChUI.Button(face, OpenPopup);
        var icon = ChUI.Img(btn, "Icon", ChallengeIcons.Scroll, ChUI.Gold);
        ChUI.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(66f, 66f), new Vector2(0f, 0.5f));
        var label = ChUI.Text(btn, "Label", fTitle, 42f, Color.white, TextAlignmentOptions.Left);
        ChUI.Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(124f, 2f), new Vector2(300f, 70f), new Vector2(0f, 0.5f));
        label.text = "CHALLENGES";
        var b = ChUI.Pill(btn, "Badge", ChUI.Gold, 52f);
        badge = b.rectTransform;
        ChUI.Place(badge, new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(84f, 52f), new Vector2(1f, 0.5f));
        badgeText = ChUI.Text(badge, "Count", fTitle, 32f, new Color(0.13f, 0.08f, 0.02f, 1f));
        MainMenuController.Stretch(badgeText.rectTransform);
        badgeText.rectTransform.offsetMin = new Vector2(0f, 2f);

        // wallet, top centre: what the rewards fly into
        wallet = ChUI.Rect(root, "Wallet");
        ChUI.Place(wallet, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(600f, 76f), new Vector2(0.5f, 1f));
        walletGroup = wallet.gameObject.AddComponent<CanvasGroup>();
        walletGroup.alpha = 0f;
        gemPill = Pill(wallet, ChUI.Gem, ChUI.Cyan, out gemText);
        coinPill = Pill(wallet, MenuIcons.Coin, ChUI.Gold, out coinText);

        fx = ChUI.Rect(root, "Fx");
        MainMenuController.Stretch(fx);
        root.gameObject.SetActive(false);
    }

    RectTransform Pill(Transform p, Sprite icon, Color c, out TextMeshProUGUI txt)
    {
        var r = ChUI.Pill(p, "Pill", new Color(0.06f, 0.08f, 0.16f, 0.85f), 76f).rectTransform;
        ChUI.Place(r, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 76f), new Vector2(0.5f, 0.5f));
        var i = ChUI.Img(r, "Icon", icon, Color.white);
        i.preserveAspect = true;
        ChUI.Place(i.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(54f, 54f), new Vector2(0f, 0.5f));
        txt = ChUI.Text(r, "Count", fTitle, 40f, c, TextAlignmentOptions.Left);
        ChUI.Place(txt.rectTransform, new Vector2(0f, 0.5f), new Vector2(76f, 2f), new Vector2(300f, 64f), new Vector2(0f, 0.5f));
        return r;
    }

    void LayoutWallet()
    {
        gemText.SetText(ChUI.N(Mathf.RoundToInt(shownGems)));
        coinText.SetText(ChUI.N(Mathf.RoundToInt(shownCoins)));
        gemText.ForceMeshUpdate(); coinText.ForceMeshUpdate();
        float gw = 76f + gemText.preferredWidth + 26f, cw = 76f + coinText.preferredWidth + 26f, gap = 20f;
        gemPill.sizeDelta = new Vector2(gw, 76f); coinPill.sizeDelta = new Vector2(cw, 76f);
        float total = gw + cw + gap;
        gemPill.anchoredPosition = new Vector2(-total * 0.5f + gw * 0.5f, 0f);
        coinPill.anchoredPosition = new Vector2(total * 0.5f - cw * 0.5f, 0f);
        float gp = 1f + 0.2f * Mathf.Sin(Mathf.Clamp01(gemPunch) * Mathf.PI), cp = 1f + 0.2f * Mathf.Sin(Mathf.Clamp01(coinPunch) * Mathf.PI);
        gemPill.localScale = new Vector3(gp, gp, 1f); coinPill.localScale = new Vector3(cp, cp, 1f);
    }

    bool PanelUp => hud.GameOverPanelRect != null && hud.GameOverPanelRect.gameObject.activeInHierarchy;

    void Update()
    {
        if (hud == null) return;
        float dt = Time.unscaledDeltaTime;
        t += dt;
        bool up = PanelUp;
        if (up && !panelWas) OnPanel();
        if (!up && panelWas) OnHide();
        panelWas = up;
        if (!up) return;

        shownFor += dt;
        group.alpha = Mathf.Clamp01((shownFor - 0.35f) / 0.5f) * (ChallengesPopup.IsOpen ? 0f : 1f);
        group.blocksRaycasts = group.alpha > 0.5f;
        bool hot = ChallengeSystem.UnseenCount > 0;
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.4f);
        btnGlow.color = new Color(1f, 0.8f, 0.3f, hot ? 0.3f + 0.35f * pulse : 0f);
        float s = hot ? 1f + 0.035f * pulse : 1f;
        btn.localScale = new Vector3(s, s, 1f);
        if (Time.frameCount % 15 == 0) RefreshBadge();

        if (gemPunch > 0f || coinPunch > 0f)
        {
            gemPunch = Mathf.MoveTowards(gemPunch, 0f, dt / 0.25f);
            coinPunch = Mathf.MoveTowards(coinPunch, 0f, dt / 0.25f);
            LayoutWallet();
        }
    }

    void RefreshBadge()
    {
        int unseen = ChallengeSystem.UnseenCount;
        badgeText.text = unseen > 0 ? "!" : ChallengeSystem.DoneCount + "/" + ChallengeSystem.SetSize;
        badge.sizeDelta = new Vector2(unseen > 0 ? 52f : 84f, 52f);
    }

    void OnPanel()
    {
        root.gameObject.SetActive(true);
        shownFor = 0f;
        RefreshBadge();
        var queue = ChallengeSystem.UnseenOnDeath();
        bool bonus = ChallengeSystem.Save.bonusPendingDeath;
        if (queue.Count > 0 || bonus) seq = StartCoroutine(Celebrate(queue, bonus));
    }

    void OnHide()
    {
        if (seq != null) StopCoroutine(seq);
        seq = null;
        // anything not shown yet counts as shown: the next run starts clean
        foreach (var c in ChallengeSystem.UnseenOnDeath()) ChallengeSystem.MarkSeenDeath(c);
        ChallengeSystem.ClearBonusDeath();
        for (int i = fx.childCount - 1; i >= 0; i--) Destroy(fx.GetChild(i).gameObject);
        walletGroup.alpha = 0f;
        group.alpha = 0f;
        root.gameObject.SetActive(false);
    }

    void OpenPopup()
    {
        if (ChallengesPopup.IsOpen) return;
        ChallengesPopup.Open(fTitle, fBody, RefreshBadge);
    }

    // ------------------------------------------------------------------ celebration

    IEnumerator Celebrate(List<ChallengeState> queue, bool bonus)
    {
        // the wallet starts at what it was before these rewards
        int pd = 0, pc = 0;
        foreach (var c in queue) { pd += c.rewardDiamonds; pc += c.rewardCoins; }
        if (bonus) { pd += ChallengeSystem.BonusDiamonds; pc += ChallengeSystem.BonusCoins; }
        shownGems = SaveSystem.Diamonds - pd; shownCoins = SaveSystem.Coins - pc;
        LayoutWallet();
        yield return Wait(0.75f);
        float w = 0f;
        while (w < 0.25f) { w += Time.unscaledDeltaTime; walletGroup.alpha = w / 0.25f; yield return null; }
        walletGroup.alpha = 1f;

        foreach (var c in queue)
        {
            ChallengeSystem.MarkSeenDeath(c);
            yield return Banner("CHALLENGE COMPLETE!", ChallengeSystem.Title(c), c.rewardDiamonds, c.rewardCoins, ChUI.Tier[Mathf.Clamp(c.tier, 0, 2)]);
        }
        if (bonus)
        {
            ChallengeSystem.ClearBonusDeath();
            yield return Banner("ALL 5 DONE!", "Set bonus - new challenges unlocked", ChallengeSystem.BonusDiamonds, ChallengeSystem.BonusCoins, ChUI.Gold);
        }
        ChallengeSystem.Commit();
        yield return Wait(1.2f);
        w = 0f;
        while (w < 0.4f) { w += Time.unscaledDeltaTime; walletGroup.alpha = 1f - w / 0.4f; yield return null; }
        walletGroup.alpha = 0f;
        seq = null;
    }

    IEnumerator Banner(string head, string sub, int gems, int coins, Color accent)
    {
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Challenge);
        var b = ChUI.Rect(fx, "Banner");
        ChUI.Place(b, new Vector2(0.5f, 1f), new Vector2(0f, -310f), new Vector2(860f, 250f), new Vector2(0.5f, 0.5f));
        var bg = b.gameObject.AddComponent<CanvasGroup>();

        var rays = ChUI.Img(b, "Rays", ChallengeIcons.Glow, new Color(accent.r, accent.g, accent.b, 0.55f));
        ChUI.Place(rays.rectTransform, new Vector2(0f, 20f), new Vector2(760f, 420f));
        var card = ChUI.Pill(b, "Card", new Color(0.06f, 0.08f, 0.16f, 0.96f), 120f, 44f);
        ChUI.Place(card.rectTransform, new Vector2(0f, -36f), new Vector2(820f, 170f));
        var ribbon = ChUI.Pill(b, "Ribbon", ChUI.Gold, 96f);
        ChUI.Place(ribbon.rectTransform, new Vector2(0f, 62f), new Vector2(740f, 96f));
        var star = ChUI.Img(ribbon.rectTransform, "Check", ChallengeIcons.Check, new Color(0.13f, 0.08f, 0.02f, 1f));
        ChUI.Place(star.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(58f, 58f), new Vector2(0f, 0.5f));
        var headT = ChUI.Text(ribbon.rectTransform, "Head", fTitle, 44f, new Color(0.13f, 0.08f, 0.02f, 1f));
        headT.enableAutoSizing = true; headT.fontSizeMin = 28f; headT.fontSizeMax = 44f;
        MainMenuController.Stretch(headT.rectTransform);
        headT.rectTransform.offsetMin = new Vector2(96f, 2f); headT.rectTransform.offsetMax = new Vector2(-40f, 0f);
        headT.text = head;
        var subT = ChUI.Text(card.rectTransform, "Sub", fBody, 32f, Color.white);
        ChUI.Place(subT.rectTransform, new Vector2(0f, -8f), new Vector2(780f, 46f));
        subT.text = sub;
        subT.enableAutoSizing = true; subT.fontSizeMin = 22f; subT.fontSizeMax = 32f;
        var rew = ChUI.Text(card.rectTransform, "Reward", fTitle, 40f, Color.white);
        ChUI.Place(rew.rectTransform, new Vector2(0f, -56f), new Vector2(780f, 54f));
        rew.text = "<color=#8CE6FF>+" + ChUI.N(gems) + " <size=80%>DIAMONDS</size></color>    <color=#FFCC45>+" + ChUI.N(coins) + " <size=80%>COINS</size></color>";

        float t0 = 0f; bool flew = false;
        const float inT = 0.45f, hold = 1.5f, outT = 0.3f;
        while (t0 < inT + hold + outT)
        {
            t0 += Time.unscaledDeltaTime;
            float e = ChUI.Back(t0 / inT);
            b.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(-180f, -310f, e) - (t0 > inT + hold ? 160f * ChUI.EaseInOut((t0 - inT - hold) / outT) : 0f));
            float sc = Mathf.LerpUnclamped(0.6f, 1f, e);
            b.localScale = new Vector3(sc, sc, 1f);
            bg.alpha = Mathf.Clamp01(t0 / 0.15f) * (1f - Mathf.Clamp01((t0 - inT - hold) / outT));
            rays.rectTransform.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(t0 * 5f));
            ribbon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t0 * 14f) * 3f * (1f - Mathf.Clamp01(t0 / 0.8f)));
            if (!flew && t0 > inT + 0.25f)
            {
                flew = true;
                Burst(ribbon.rectTransform, accent);
                Fly(rew.rectTransform, ChUI.Gem, gemPill, 6, gems, true, -140f);
                Fly(rew.rectTransform, MenuIcons.Coin, coinPill, 8, coins, false, 140f);
            }
            yield return null;
        }
        Destroy(b.gameObject);
    }

    IEnumerator Wait(float s) { float x = 0f; while (x < s) { x += Time.unscaledDeltaTime; yield return null; } }

    Vector2 FxPos(RectTransform r) => fx.InverseTransformPoint(r.TransformPoint(r.rect.center));

    void Burst(RectTransform at, Color c)
    {
        Vector2 o = FxPos(at);
        for (int i = 0; i < 18; i++)
        {
            float a = i / 18f * Mathf.PI * 2f;
            Color col = i % 3 == 0 ? Color.white : (i % 3 == 1 ? c : ChUI.Cyan);
            StartCoroutine(Particle(o + new Vector2(Mathf.Cos(a) * 300f, Mathf.Sin(a) * 40f), new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(140f, 260f), col, Random.Range(20f, 36f), 0.7f));
        }
    }

    IEnumerator Particle(Vector2 o, Vector2 travel, Color c, float size, float life)
    {
        var img = ChUI.Img(fx, "P", Random.value < 0.5f ? ChallengeIcons.Sparkle : MenuIcons.Spark, c);
        RectTransform r = img.rectTransform;
        ChUI.Place(r, o, new Vector2(size, size));
        float x = 0f, spin = Random.Range(-500f, 500f);
        while (x < life)
        {
            x += Time.unscaledDeltaTime;
            float k = x / life;
            r.anchoredPosition = o + travel * ChUI.EaseOut(k);
            r.localRotation = Quaternion.Euler(0f, 0f, spin * x);
            float s = k < 0.15f ? k / 0.15f : 1f - Mathf.Clamp01((k - 0.55f) / 0.45f);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Destroy(img.gameObject);
    }

    void Fly(RectTransform from, Sprite icon, RectTransform to, int count, int value, bool gems, float offX)
    {
        int left = value;
        Vector2 a = FxPos(from) + new Vector2(offX, 0f);
        for (int i = 0; i < count; i++)
        {
            int share = i == count - 1 ? left : value / count;
            left -= share;
            StartCoroutine(FlyOne(a, icon, to, i * 0.06f, share, gems));
        }
    }

    IEnumerator FlyOne(Vector2 a, Sprite icon, RectTransform to, float delay, int share, bool gems)
    {
        var img = ChUI.Img(fx, "Fly", icon, Color.white);
        img.preserveAspect = true;
        RectTransform r = img.rectTransform;
        ChUI.Place(r, a, new Vector2(58f, 58f));
        img.enabled = false;
        Vector2 scatter = a + Random.insideUnitCircle * 110f;
        float x = -delay;
        while (x < 0.8f)
        {
            x += Time.unscaledDeltaTime;
            if (x < 0f) { yield return null; continue; }
            img.enabled = true;
            Vector2 b = FxPos(to) + new Vector2(-to.rect.width * 0.5f + 40f, 0f);
            Vector2 p;
            if (x < 0.22f) p = Vector2.Lerp(a, scatter, ChUI.EaseOut(x / 0.22f));
            else
            {
                float k = ChUI.EaseInOut((x - 0.22f) / 0.58f);
                Vector2 mid = (scatter + b) * 0.5f + new Vector2(0f, 160f);
                p = Vector2.Lerp(Vector2.Lerp(scatter, mid, k), Vector2.Lerp(mid, b, k), k);
            }
            r.anchoredPosition = p;
            float s = x < 0.22f ? Mathf.Lerp(0.4f, 1.15f, x / 0.22f) : Mathf.Lerp(1.15f, 0.7f, (x - 0.22f) / 0.58f);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Destroy(img.gameObject);
        GameAudio.Play(Sfx.Reward, 1f, gems ? 1.1225f : 1f);
        if (gems) { shownGems = Mathf.Min(SaveSystem.Diamonds, shownGems + share); gemPunch = 1f; }
        else { shownCoins = Mathf.Min(SaveSystem.Coins, shownCoins + share); coinPunch = 1f; }
        LayoutWallet();
    }
}
