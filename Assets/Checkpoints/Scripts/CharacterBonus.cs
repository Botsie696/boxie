using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// CHARACTER BONUS (added by CheckpointRunController): a booster character (SkinPerks) multiplies the coins a run collects
/// when the run ends, and a very rare few also pay diamonds.
///   in the run   a small "x1.5" chip with a coin under the coin counter, breathing, so the player knows it is working.
///   at the end   after the death has played, any revive offer is settled and the coin doubler (EarlyBoostOffer) has paid:
///                a quick card (~1.9 s) in the character's rarity colour - the run's coins roll up to the boosted total,
///                the "x1.5" stamp slams, coins burst out and stream into the coin counter, "+N" diamonds pop under it.
///                The extra coins go on the run's counter and are banked at once, like the doubler.
///   always       the base is the coins the runner actually picked up (never the doubler's or this bonus's own extra), and
///                each death pays only what was picked up since the last payout (a revive keeps the run going). A restart
///                or leaving the scene before the card pays banks the bonus silently, so it is never lost.
/// Purely an end-of-run payout: speed, controls and the in-run counting never change. Nothing is allocated per frame in a run.
/// </summary>
[DefaultExecutionOrder(910)]   // after EarlyBoostOffer (900), so its doubler pays first on the same frame
public class CharacterBonus : MonoBehaviour
{
    [Tooltip("Seconds after the death before the card can come up (the doubler waits 0.9 s).")]
    public float delay = 0.9f;

    CubeRailRunner runner;
    CoinCollector collector;
    CoinCounterUI coinUI;
    CheckpointRunController ctl;
    EarlyBoostOffer offers;
    Revive312 revive;
    string skinId, skinName;
    Color tint = Color.white;
    float mult = 1f;
    bool gems;

    // book-keeping (see the summary): base = score - my extras - the doubler's extras since the run started
    int myExtras, doublerMark, paidBase, lastBase, lastScore;
    bool paidThisDeath;
    float overSince = -1f;

    /// <summary>For tests: coins and diamonds this bonus paid since the scene loaded.</summary>
    public int CoinsPaid { get; private set; }
    public int DiamondsPaid { get; private set; }
    public float Multiplier => mult;

    void Start()
    {
        if (Scene315.Active) cardSpeed = 1.6f;
        var gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner = gen != null && gen.player != null ? gen.player : FindFirstObjectByType<CubeRailRunner>();
        if (runner == null) { enabled = false; return; }
        ctl = GetComponent<CheckpointRunController>();
        offers = GetComponent<EarlyBoostOffer>();
        collector = runner.GetComponent<CoinCollector>();
        coinUI = runner.GetComponent<CoinCounterUI>();
        if (gen != null) revive = gen.GetComponent<Revive312>();

        // the skin the run wears (SkinApplier knows when the 3.12 debug character stands in)
        var applier = FindFirstObjectByType<SkinApplier>();
        CubeSkin sk = applier != null && applier.Skin != null ? applier.Skin : (SkinCatalog.Load() != null ? SkinCatalog.Load().Equipped : null);
        if (sk == null) { enabled = false; return; }
        skinId = sk.id;
        skinName = sk.displayName.ToUpperInvariant();
        tint = sk.RarityColor;
        mult = sk.CoinMultiplier;
        gems = sk.GivesDiamonds;
        if (mult <= 1f && !gems) { enabled = false; return; }
        if (offers != null) doublerMark = offers.DoublerCoinsPaid;
        Build();
        Debug.Log($"[CharacterBonus] {skinId}: coins x{mult.ToString(CultureInfo.InvariantCulture)}{(gems ? " + diamonds" : "")}");
    }

    int DoublerPaid => offers != null ? offers.DoublerCoinsPaid : 0;

    void Update()
    {
        if (collector == null) return;
        float dt = Time.unscaledDeltaTime;

        // a restart zeroes the run's count: bank what was not paid yet, then start the tally over
        int score = collector.currentScore;
        if (score < lastScore)
        {
            PaySilently(lastBase - paidBase);
            myExtras = 0; paidBase = 0; doublerMark = DoublerPaid;
        }
        lastScore = score;
        lastBase = Mathf.Max(0, score - myExtras - (DoublerPaid - doublerMark));

        bool over = runner.IsGameOver;
        if (!over) { overSince = -1f; paidThisDeath = false; }
        else if (overSince < 0f) overSince = Time.unscaledTime;
        if (over && !paidThisDeath && Time.unscaledTime - overSince > delay
            && (revive == null || !revive.Offering) && (offers == null || !offers.DoublerBusy))
        {
            paidThisDeath = true;
            PayWithCard();
        }

        TickBadge(dt);
        if (payT >= 0f) TickCard(dt);
        TickBits(dt);
    }

    void OnDestroy()
    {
        // leaving mid-run (pause > menu, app closed): the bonus is still owed
        PaySilently(lastBase - paidBase);
        if (canvas != null) Destroy(canvas.gameObject);
        foreach (Object o in owned) if (o != null) Destroy(o);
    }

    void PaySilently(int unpaidBase)
    {
        if (unpaidBase <= 0 || string.IsNullOrEmpty(skinId)) return;
        int extra = SkinPerks.ExtraCoins(skinId, unpaidBase), d = SkinPerks.Diamonds(skinId, unpaidBase);
        paidBase += unpaidBase;
        if (extra > 0) SaveSystem.AddCoins(extra);
        if (d > 0) SaveSystem.AddDiamonds(d);
        CoinsPaid += extra; DiamondsPaid += d;
        SaveSystem.Flush();
    }

    void PayWithCard()
    {
        int unpaid = lastBase - paidBase;
        if (unpaid <= 0) return;
        int extra = SkinPerks.ExtraCoins(skinId, unpaid), d = SkinPerks.Diamonds(skinId, unpaid);
        paidBase += unpaid;
        payFrom = collector.currentScore;
        if (extra > 0)
        {
            collector.currentScore += extra;     // on the run's counter ...
            myExtras += extra;
            if (ctl != null) ctl.BankCoins();    // ... and banked straight away
            else SaveSystem.AddCoins(extra);
        }
        if (d > 0) SaveSystem.AddDiamonds(d);
        SaveSystem.Flush();
        CoinsPaid += extra; DiamondsPaid += d;
        lastScore = collector.currentScore;
        payTo = collector.currentScore;
        payGems = d;
        payT = 0f;
        stamped = gemsShown = false;
        Haptics.LightImpact();
        Debug.Log($"[CharacterBonus] {skinId} paid +{extra} coins (+{d} diamonds) on a base of {unpaid}; wallet {SaveSystem.Coins} / {SaveSystem.Diamonds}");
    }

    // ------------------------------------------------------------------ UI

    Canvas canvas;
    RectTransform root, badge, card, rays, coinRt, stamp, gemRow, fly;
    CanvasGroup cardGroup;
    Image raysImg, badgeImg;
    TextMeshProUGUI count, stampText, gemText;
    Sprite raysSprite;
    readonly System.Collections.Generic.List<Object> owned = new System.Collections.Generic.List<Object>();
    float payT = -1f, badgeT;
    /// <summary>The end-of-run bonus card is on screen.</summary>
    public bool CardShowing => payT >= 0f;
    // 3.15 (12-04, a calmer death screen): the card plays 1.6x faster (~1.2 s)
    float cardSpeed = 1f;
    int payFrom, payTo, payGems;
    bool stamped, gemsShown;
    readonly Vector3[] corners = new Vector3[4];

    const float CardY = 420f;
    static readonly Color Gold = new Color(1f, 0.84f, 0.25f);
    static readonly Color Ink = new Color(0.13f, 0.08f, 0.02f);

    void Build()
    {
        var go = new GameObject("CharacterBonusCanvas");
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 131;   // over the HUD and the run-start offers (130), under the revive (140)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        root = go.GetComponent<RectTransform>();

        var hud = FindFirstObjectByType<Hud36>();
        TMP_FontAsset big = hud != null ? hud.scoreFont : null, small = hud != null && hud.labelFont != null ? hud.labelFont : big;
        Sprite coin = CoinSprite();
        string label = SkinPerks.Label(skinId);

        // in-run chip under the coin counter
        badgeImg = Img(root, "BoosterChip", MenuIcons.Pill, Gold);
        badgeImg.pixelsPerUnitMultiplier = 32f / 26f;
        badge = badgeImg.rectTransform;
        var bc = Img(badge, "Coin", coin, Color.white);
        bc.preserveAspect = true;
        Place(bc.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(40f, 40f), new Vector2(0f, 0.5f));
        var bt = Text(badge, "Label", big, 36f, Ink);
        bt.alignment = TextAlignmentOptions.Left;
        bt.text = label.Length > 0 ? label : "+";
        bt.ForceMeshUpdate();
        Place(bt.rectTransform, new Vector2(0f, 0.5f), new Vector2(56f, 1f), new Vector2(bt.preferredWidth + 6f, 52f), new Vector2(0f, 0.5f));
        float bw = 56f + bt.preferredWidth + 14f;
        if (gems)
        {
            var bg = Img(badge, "Gem", ChUI.Gem, Color.white);
            bg.preserveAspect = true;
            Place(bg.rectTransform, new Vector2(0f, 0.5f), new Vector2(bw - 4f, 0f), new Vector2(36f, 36f), new Vector2(0f, 0.5f));
            bw += 40f;
        }
        badge.sizeDelta = new Vector2(bw, 52f);
        badge.pivot = new Vector2(1f, 1f);
        badge.anchorMin = badge.anchorMax = new Vector2(0.5f, 0.5f);

        // the payout card
        card = new GameObject("BonusCard", typeof(RectTransform)).GetComponent<RectTransform>();
        card.SetParent(root, false);
        cardGroup = card.gameObject.AddComponent<CanvasGroup>();
        cardGroup.blocksRaycasts = false;
        raysSprite = MakeRays();
        raysImg = Img(card, "Rays", raysSprite, Color.clear);
        rays = raysImg.rectTransform; rays.sizeDelta = new Vector2(760f, 760f);
        Color deep = Color.Lerp(new Color(0.05f, 0.06f, 0.14f), tint, 0.25f);
        var rim = Img(card, "Rim", MenuIcons.Pill, Color.Lerp(tint, Color.white, 0.25f));
        rim.pixelsPerUnitMultiplier = 32f / 60f;
        rim.rectTransform.sizeDelta = new Vector2(600f, 270f);
        var back = Img(card, "Back", MenuIcons.Pill, new Color(deep.r, deep.g, deep.b, 0.97f));
        back.pixelsPerUnitMultiplier = 32f / 56f;
        back.rectTransform.sizeDelta = new Vector2(584f, 254f);
        var head = Text(card, "Head", small, 34f, Color.Lerp(tint, Color.white, 0.5f));
        head.rectTransform.anchoredPosition = new Vector2(0f, 82f);
        head.rectTransform.sizeDelta = new Vector2(560f, 50f);
        head.text = skinName + " BONUS";
        head.characterSpacing = 6f;
        head.enableAutoSizing = true; head.fontSizeMin = 22f; head.fontSizeMax = 34f;
        var ci = Img(card, "Coin", coin, Color.white);
        ci.preserveAspect = true;
        coinRt = ci.rectTransform; coinRt.sizeDelta = new Vector2(92f, 92f); coinRt.anchoredPosition = new Vector2(-170f, -18f);
        count = Text(card, "Count", big, 96f, Gold);
        count.rectTransform.anchoredPosition = new Vector2(30f, -14f);
        count.rectTransform.sizeDelta = new Vector2(360f, 120f);
        count.outlineWidth = 0.2f; count.outlineColor = new Color32(60, 30, 0, 255);
        stampText = Text(card, "Stamp", big, 104f, Color.Lerp(tint, Color.white, 0.35f));
        stamp = stampText.rectTransform;
        stamp.anchoredPosition = new Vector2(262f, 118f);
        stamp.sizeDelta = new Vector2(260f, 140f);
        stampText.text = label.Length > 0 ? label : "+";
        stampText.outlineWidth = 0.25f; stampText.outlineColor = (Color32)Color.Lerp(tint, Color.black, 0.7f);

        // + diamonds row under the card
        gemRow = new GameObject("Gems", typeof(RectTransform)).GetComponent<RectTransform>();
        gemRow.SetParent(card, false);
        gemRow.anchoredPosition = new Vector2(0f, -170f);
        var gp = Img(gemRow, "Pill", MenuIcons.Pill, new Color(0.06f, 0.16f, 0.24f, 0.97f));
        gp.pixelsPerUnitMultiplier = 32f / 34f;
        gp.rectTransform.sizeDelta = new Vector2(250f, 72f);
        var gi = Img(gemRow, "Gem", ChUI.Gem, Color.white);
        gi.preserveAspect = true;
        gi.rectTransform.sizeDelta = new Vector2(54f, 54f); gi.rectTransform.anchoredPosition = new Vector2(-70f, 0f);
        gemText = Text(gemRow, "Count", big, 50f, ChUI.Cyan);
        gemText.rectTransform.anchoredPosition = new Vector2(30f, 2f);
        gemText.rectTransform.sizeDelta = new Vector2(200f, 70f);
        gemRow.gameObject.SetActive(false);
        card.gameObject.SetActive(false);

        // pooled coins / sparks
        fly = new GameObject("Bits", typeof(RectTransform)).GetComponent<RectTransform>();
        fly.SetParent(root, false);
        for (int i = 0; i < BitCount; i++)
        {
            var b = Img(fly, "Bit", coin, Color.white);
            b.preserveAspect = true;
            b.gameObject.SetActive(false);
            bits[i] = new Bit { img = b, rt = b.rectTransform };
        }
    }

    Sprite CoinSprite() => coinUI != null && coinUI.CoinSprite != null ? coinUI.CoinSprite : MenuIcons.Coin;

    // the coin counter's centre / bottom-right corner, in this canvas
    bool CounterPoint(out Vector2 centre, out Vector2 bottomRight)
    {
        centre = bottomRight = Vector2.zero;
        if (coinUI == null || coinUI.Pill == null || !coinUI.Pill.gameObject.activeInHierarchy) return false;
        coinUI.Pill.GetWorldCorners(corners);
        Canvas c = coinUI.Pill.GetComponentInParent<Canvas>();
        Camera cam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
        Vector2 sMid = RectTransformUtility.WorldToScreenPoint(cam, (corners[0] + corners[2]) * 0.5f);
        Vector2 sBr = RectTransformUtility.WorldToScreenPoint(cam, corners[3]);
        bool a = RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sMid, null, out centre);
        bool b = RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sBr, null, out bottomRight);
        return a && b;
    }

    // the lowest bottom-right corner of the top-right counters (coins, and the diamond pill stacked under it):
    // the in-run chip hangs under this, never on top of the diamonds
    CloseCallDiamondUI gemUI;
    bool StackCorner(out Vector2 bottomRight)
    {
        if (!CounterPoint(out _, out bottomRight)) return false;
        if (gemUI == null) gemUI = runner.GetComponent<CloseCallDiamondUI>();
        if (gemUI == null || !gemUI.Showing) return true;
        gemUI.Pill.GetWorldCorners(corners);
        Canvas c = gemUI.Pill.GetComponentInParent<Canvas>();
        Camera cam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
        Vector2 s = RectTransformUtility.WorldToScreenPoint(cam, corners[3]);
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, s, null, out Vector2 g))
            bottomRight = new Vector2(Mathf.Max(bottomRight.x, g.x), Mathf.Min(bottomRight.y, g.y));
        return true;
    }

    void TickBadge(float dt)
    {
        bool hasCounter = StackCorner(out Vector2 corner);
        bool show = runner.IsRunning && payT < 0f && hasCounter;
        if (badge.gameObject.activeSelf != show) { badge.gameObject.SetActive(show); if (show) badgeT = 0f; }
        if (!show) return;

        badgeT += dt;
        float pop = BackOut(Mathf.Clamp01(badgeT / 0.35f));
        float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.6f);
        badge.localScale = Vector3.one * (Mathf.LerpUnclamped(0.3f, 1f, pop) * (1f + 0.04f * beat));
        badge.anchoredPosition = corner + new Vector2(0f, -10f);
    }

    void TickCard(float dt)
    {
        payT += dt * cardSpeed;
        if (!card.gameObject.activeSelf) card.gameObject.SetActive(true);
        // in (0.25) - roll up (0.2..0.75) - stamp (0.75) - gems (0.95) - coins stream to the counter - out (1.6..1.9)
        float inK = BackOut(Mathf.Clamp01(payT / 0.25f));
        float outK = Mathf.Clamp01((payT - 1.6f) / 0.3f);
        cardGroup.alpha = Mathf.Clamp01(payT / 0.12f) * (1f - outK);
        card.localScale = Vector3.one * (Mathf.LerpUnclamped(0.45f, 1f, inK) * (1f - 0.25f * outK));
        card.anchoredPosition = new Vector2(0f, CardY + 120f * outK * outK);

        float cnt = Mathf.Clamp01((payT - 0.2f) / 0.55f);
        cnt = 1f - (1f - cnt) * (1f - cnt);
        count.text = Mathf.RoundToInt(Mathf.Lerp(payFrom, payTo, cnt)).ToString("N0", CultureInfo.InvariantCulture);
        coinRt.localScale = Vector3.one * (1f + 0.16f * Mathf.Abs(Mathf.Sin(payT * 20f)) * (cnt < 1f ? 1f : 0f));

        float st = payT - 0.75f;
        stamp.gameObject.SetActive(st >= 0f);
        if (st >= 0f)
        {
            float sk = Mathf.Clamp01(st / 0.18f);
            stamp.localScale = Vector3.one * Mathf.Lerp(2.8f, 1f, sk * sk);
            stamp.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-34f, -12f, sk));
            stampText.alpha = sk;
            if (!stamped)
            {
                stamped = true;
                Haptics.MediumImpact();
                GameAudio.Play(Sfx.Buy);
                Vector2 c0 = card.anchoredPosition;
                bool toCounter = CounterPoint(out Vector2 target, out _);
                for (int i = 0; i < 16; i++)
                {
                    float ang = i / 16f * Mathf.PI * 2f;
                    Spawn(c0 + new Vector2(30f, -14f), new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(520f, 950f), Random.Range(34f, 52f),
                          Random.Range(0.45f, 0.65f), false, Vector2.zero, CoinSprite(), Color.white);
                }
                // a stream of coins into the counter: the money lands where it lives
                if (toCounter)
                    for (int i = 0; i < 10; i++)
                        Spawn(c0 + new Vector2(30f, -14f), new Vector2(Random.Range(-420f, 420f), Random.Range(200f, 560f)), 44f,
                              0.55f + i * 0.035f, true, target, CoinSprite(), Color.white);
            }
        }
        float gt = payT - 0.95f;
        bool showGems = payGems > 0 && gt >= 0f;
        if (gemRow.gameObject.activeSelf != showGems) gemRow.gameObject.SetActive(showGems);
        if (showGems)
        {
            float gk = BackOut(Mathf.Clamp01(gt / 0.25f));
            gemRow.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1f, gk);
            gemText.text = "+" + payGems.ToString(CultureInfo.InvariantCulture);
            if (!gemsShown)
            {
                gemsShown = true;
                Haptics.LightImpact();
                GameAudio.Play(Sfx.Unlock, 0.55f);
                for (int i = 0; i < 10; i++)
                {
                    float ang = i / 10f * Mathf.PI * 2f;
                    Spawn(card.anchoredPosition + new Vector2(0f, -170f), new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(300f, 600f), 30f,
                          0.5f, false, Vector2.zero, ChUI.Gem, Color.white);
                }
            }
        }
        float glow = 0.5f + 0.5f * Mathf.Sin(payT * 8f);
        rays.localRotation = Quaternion.Euler(0f, 0f, -payT * 50f);
        raysImg.color = new Color(tint.r, tint.g, tint.b, (0.28f + 0.2f * glow) * (1f - outK) * Mathf.Clamp01(payT / 0.2f));
        if (payT >= 1.9f) { payT = -1f; card.gameObject.SetActive(false); }
    }

    // ------------------------------------------------------------------ pooled bits

    class Bit { public RectTransform rt; public Image img; public Vector2 v, from, to; public float t, life, size; public bool home; }
    const int BitCount = 40;
    readonly Bit[] bits = new Bit[BitCount];

    void Spawn(Vector2 at, Vector2 v, float size, float life, bool home, Vector2 to, Sprite sp, Color c)
    {
        for (int i = 0; i < BitCount; i++)
        {
            Bit b = bits[i];
            if (b.rt.gameObject.activeSelf) continue;
            b.img.sprite = sp; b.img.color = c;
            b.rt.anchoredPosition = b.from = at; b.v = v; b.to = to; b.home = home;
            b.t = 0f; b.life = life; b.size = size;
            b.rt.sizeDelta = new Vector2(size, size);
            b.rt.gameObject.SetActive(true);
            return;
        }
    }

    void TickBits(float dt)
    {
        for (int i = 0; i < BitCount; i++)
        {
            Bit b = bits[i];
            if (b == null || !b.rt.gameObject.activeSelf) continue;
            b.t += dt;
            float k = Mathf.Clamp01(b.t / b.life);
            if (b.home)
            {
                // a curve out then into the counter, shrinking as it lands
                Vector2 mid = b.from + b.v * 0.6f;
                float e = k * k * (3f - 2f * k);
                b.rt.anchoredPosition = Vector2.Lerp(Vector2.Lerp(b.from, mid, e), Vector2.Lerp(mid, b.to, e), e);
                b.rt.sizeDelta = Vector2.one * Mathf.Lerp(b.size, b.size * 0.55f, e);

            }
            else
            {
                b.v *= 1f - 3.4f * dt;
                b.v.y -= 700f * dt;
                b.rt.anchoredPosition += b.v * dt;
                Color c = b.img.color; c.a = 1f - k * k; b.img.color = c;
            }
            b.rt.localRotation = Quaternion.Euler(0f, 0f, b.t * (i % 2 == 0 ? 300f : -260f));
            if (k >= 1f) b.rt.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------------ helpers

    Sprite MakeRays()
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "BonusRays", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.5f;
                float r = Mathf.Sqrt(u * u + v * v) * 2f;
                float ang = Mathf.Atan2(v, u);
                float ray = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(ang * 12f), 3f);
                float a = Mathf.Clamp01(1f - r) * Mathf.Clamp01(ray * 1.2f + 0.15f * (1f - r));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        owned.Add(tex);
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        owned.Add(s);
        return s;
    }

    static float BackOut(float x) { x = Mathf.Clamp01(x); const float c = 1.70158f; float t = x - 1f; return 1f + (c + 1f) * t * t * t + c * t * t; }

    static Image Img(Transform parent, string name, Sprite sprite, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (sprite == MenuIcons.Pill) img.type = Image.Type.Sliced;
        return img;
    }

    static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, float size, Color color)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
