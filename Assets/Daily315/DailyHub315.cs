using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The DAILY sheet (journey menu, 3.15): one place for everything that resets at midnight.
///   header      DAILY, "New rewards in 5h 12m", the wallet.
///   calendar    seven tiles - six in a 3 x 2 grid, Day 7 tall on the right (a mystery character). Collected tiles are
///               checked, today's glows; one big CLAIM button under them (or the countdown once claimed).
///   challenges  today's three (easy / medium / hard) in the challenge cards' style, each with GO; then the all-three
///               bonus row (a character's portrait on character days, else coins + diamonds).
///   moments     completions from runs check in as the sheet opens and their rewards fly into the wallet; a character won
///               is revealed (CharacterReveal315); after a claim, the reminder soft prompt may follow (once it is due).
/// Fits any phone: the sheet scales down when the safe area is short. Overlay canvas 440 (under the challenges popup).
/// </summary>
public class DailyHub315 : MonoBehaviour
{
    public static bool IsOpen => current != null;
    static DailyHub315 current;

    TMP_FontAsset fTitle, fBody;
    Action onClosed;
    Action<ChallengeState> goAction;
    ChallengeState pendingGo;

    RectTransform safe, sheet, fx, gemPill, coinPill, claimRt, bonusRt, bonusStatus;
    Image backdrop, claimFace, claimGlow, bonusGlow;
    CanvasGroup sheetGroup;
    TextMeshProUGUI subText, gemText, coinText, claimLabel, claimSub, weekText, chalCount, bonusSub, bonusEarned;
    readonly Image[] bonusPips = new Image[3];
    float shownGems, shownCoins, gemPunch, coinPunch, t, tickAt;
    bool canClaim;
    int targetGems, targetCoins;
    bool closing, animating;
    RenderTexture bonusRT;
    float fit = 1f;
    int todayTile;

    class Tile { public int index; public RectTransform rt, checkRt; public Image bg, rim, glow, veil; public TextMeshProUGUI day, amount; }
    readonly Tile[] tiles = new Tile[Daily315.Days];
    class Row { public ChallengeState c; public RectTransform rt, inner, statusRt, checkRt, goRt, rewardRt, gemRt, coinRt, fill; public Image bg, statusRing, status, glow; public TextMeshProUGUI num, title, prog, earned; public float barW; }
    readonly List<Row> rows = new List<Row>();

    const float SheetW = 980f, Inner = 900f, SheetH = 1500f;
    const float TileW = 190f, TileH = 196f, TileGap = 14f, Day7W = 288f;
    const float GridTop = -266f, ClaimY = -752f, ChalLabelY = -872f, RowTop = -902f, RowH = 132f, RowGap = 12f, BonusH = 128f;
    static readonly Color Dark = new Color(0.07f, 0.09f, 0.18f, 1f);

    public static DailyHub315 Open(TMP_FontAsset title, TMP_FontAsset body, Action closed = null, Action<ChallengeState> go = null)
    {
        if (current != null) return current;
        if (!Daily315.Unlocked) { closed?.Invoke(); return null; }
        var obj = new GameObject("DailyHub315", typeof(RectTransform));
        var h = obj.AddComponent<DailyHub315>();
        h.fTitle = title; h.fBody = body != null ? body : title; h.onClosed = closed; h.goAction = go;
        current = h;
        h.Build();
        return h;
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (bonusRT != null) { bonusRT.Release(); Destroy(bonusRT); }
    }

    // ------------------------------------------------------------------ build

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 440;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        if (FindFirstObjectByType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        backdrop = ChUI.Img(transform, "Backdrop", null, new Color(0.01f, 0.015f, 0.05f, 0f));
        MainMenuController.Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;
        var bb = backdrop.gameObject.AddComponent<Button>();
        bb.transition = Selectable.Transition.None;
        bb.onClick.AddListener(Close);

        safe = ChUI.Rect(transform, "Safe");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();

        // the canvas is not laid out yet: the safe height in reference pixels, as the scaler (match 0.5) will make it
        float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(Screen.width / 1080f, 2f), Mathf.Log(Screen.height / 1920f, 2f), 0.5f));
        float avail = Screen.safeArea.height / Mathf.Max(0.01f, scale) - 70f;
        fit = Mathf.Clamp(avail / SheetH, 0.72f, 1f);

        var sh = ChUI.Pill(safe, "Sheet", ChUI.Ink, 100f, 56f);
        sheet = sh.rectTransform;
        ChUI.Place(sheet, Vector2.zero, new Vector2(SheetW, SheetH));
        sh.raycastTarget = true;   // taps on the sheet do not close it
        sheetGroup = sheet.gameObject.AddComponent<CanvasGroup>();

        BuildHeader();
        BuildCalendar();
        BuildClaim();
        BuildChallenges();

        fx = ChUI.Rect(sheet, "Fx");
        MainMenuController.Stretch(fx);

        // the wallet starts below what is about to fly in (completions from runs not shown here yet)
        int pd = 0, pc = 0;
        foreach (ChallengeState c in Daily315.Challenges) if (c.done && !c.seenPopup) { pd += c.rewardDiamonds; pc += c.rewardCoins; }
        if (Daily315.BonusPendingHub) { pd += Daily315.Save.bonusPaidGems; pc += Daily315.Save.bonusPaidCoins; }
        targetGems = SaveSystem.Diamonds; targetCoins = SaveSystem.Coins;
        shownGems = targetGems - pd; shownCoins = targetCoins - pc;
        UpdateWallet();
        RefreshAll(false);
        StartCoroutine(Run());
    }

    void BuildHeader()
    {
        var title = ChUI.Text(sheet, "Title", fTitle, 72f, Color.white, TextAlignmentOptions.Left);
        ChUI.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(56f, -48f), new Vector2(500f, 90f), new Vector2(0f, 1f));
        title.text = "DAILY";
        title.characterSpacing = 2f;
        subText = ChUI.Text(sheet, "Sub", fBody, 28f, new Color(1f, 1f, 1f, 0.82f), TextAlignmentOptions.Left);
        ChUI.Place(subText.rectTransform, new Vector2(0f, 1f), new Vector2(60f, -140f), new Vector2(520f, 40f), new Vector2(0f, 1f));
        subText.characterSpacing = 3f;

        Image close = ChUI.Img(sheet, "Close", MenuIcons.Round, ChUI.Track);
        ChUI.Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -44f), new Vector2(96f, 96f), new Vector2(1f, 1f));
        ChUI.Button(close, Close);
        var x = ChUI.Img(close.rectTransform, "X", ChallengeIcons.Cross, Color.white);
        ChUI.Place(x.rectTransform, Vector2.zero, new Vector2(54f, 54f));

        coinPill = WalletPill("Coins", MenuIcons.Coin, ChUI.Gold, out coinText);
        ChUI.Place(coinPill, new Vector2(1f, 1f), new Vector2(-152f, -60f), new Vector2(200f, 64f), new Vector2(1f, 1f));
        gemPill = WalletPill("Gems", ChUI.Gem, ChUI.Cyan, out gemText);
        ChUI.Place(gemPill, new Vector2(1f, 1f), new Vector2(-366f, -60f), new Vector2(160f, 64f), new Vector2(1f, 1f));
    }

    RectTransform WalletPill(string name, Sprite icon, Color c, out TextMeshProUGUI txt)
    {
        var p = ChUI.Pill(sheet, name, ChUI.Chip, 64f).rectTransform;
        var i = ChUI.Img(p, "Icon", icon, Color.white);
        i.preserveAspect = true;
        ChUI.Place(i.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(48f, 48f), new Vector2(0f, 0.5f));
        txt = ChUI.Text(p, "Count", fTitle, 34f, c, TextAlignmentOptions.Left);
        ChUI.Place(txt.rectTransform, new Vector2(0f, 0.5f), new Vector2(66f, 2f), new Vector2(240f, 60f), new Vector2(0f, 0.5f));
        return p;
    }

    TextMeshProUGUI SectionLabel(string text, float y, out TextMeshProUGUI right)
    {
        var l = ChUI.Text(sheet, text, fBody, 25f, ChUI.Gold, TextAlignmentOptions.Left);
        ChUI.Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(42f, y), new Vector2(600f, 34f), new Vector2(0f, 0.5f));
        l.text = text;
        l.characterSpacing = 8f;
        l.fontStyle = FontStyles.Bold;
        right = ChUI.Text(sheet, text + "Right", fBody, 25f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Right);
        ChUI.Place(right.rectTransform, new Vector2(1f, 1f), new Vector2(-42f, y), new Vector2(400f, 34f), new Vector2(1f, 0.5f));
        right.characterSpacing = 5f;
        right.fontStyle = FontStyles.Bold;
        return l;
    }

    void BuildCalendar()
    {
        SectionLabel("LOGIN REWARDS", -228f, out weekText);
        for (int i = 0; i < Daily315.Days; i++)
        {
            bool big = i == Daily315.Days - 1;
            float w = big ? Day7W : TileW, h = big ? TileH * 2f + TileGap : TileH;
            float x = big ? 40f + 3f * TileW + 3f * TileGap + Day7W * 0.5f : 40f + (i % 3) * (TileW + TileGap) + TileW * 0.5f;
            float y = big ? GridTop - h * 0.5f : GridTop - (i / 3) * (TileH + TileGap) - TileH * 0.5f;
            tiles[i] = BuildTile(i, new Vector2(x, y), new Vector2(w, h), big);
        }
    }

    Tile BuildTile(int i, Vector2 pos, Vector2 size, bool big)
    {
        var tl = new Tile { index = i };
        tl.rt = ChUI.Rect(sheet, "Day" + (i + 1));
        ChUI.Place(tl.rt, new Vector2(0f, 1f), pos, size, new Vector2(0.5f, 0.5f));
        tl.glow = ChUI.Img(tl.rt, "Glow", ChallengeIcons.Glow, new Color(1f, 0.8f, 0.3f, 0f));
        MainMenuController.Stretch(tl.glow.rectTransform);
        tl.glow.rectTransform.offsetMin = new Vector2(-60f, -60f); tl.glow.rectTransform.offsetMax = new Vector2(60f, 60f);
        tl.rim = ChUI.Pill(tl.rt, "Rim", ChUI.Gold, 80f, 32f);
        MainMenuController.Stretch(tl.rim.rectTransform);
        tl.rim.rectTransform.offsetMin = new Vector2(-4f, -4f); tl.rim.rectTransform.offsetMax = new Vector2(4f, 4f);
        tl.bg = ChUI.Pill(tl.rt, "Bg", big ? new Color(0.17f, 0.12f, 0.04f, 1f) : ChUI.CardFill, 80f, 30f);
        MainMenuController.Stretch(tl.bg.rectTransform);

        tl.day = ChUI.Text(tl.rt, "Day", fTitle, 26f, new Color(1f, 1f, 1f, 0.75f));
        ChUI.Place(tl.day.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(size.x, 34f), new Vector2(0.5f, 0.5f));
        tl.day.characterSpacing = 4f;
        tl.day.text = "DAY " + (i + 1);

        Daily315.DayReward d = Daily315.Calendar[i];
        if (big)
        {
            // a mystery character: light rays, a dark cube with a gold "?", "NEW CHARACTER", +100 diamonds
            bool any = Daily315.PickLowEnd(1) != null;
            var rays = ChUI.Img(tl.rt, "Rays", JourneyIcons.Rays, new Color(1f, 0.8f, 0.3f, 0.3f));
            ChUI.Place(rays.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 44f), new Vector2(330f, 330f), new Vector2(0.5f, 0.5f));
            rays.gameObject.AddComponent<Spin315>().speed = -12f;
            if (any)
            {
                var cube = ChUI.Img(tl.rt, "Mystery", MenuIcons.Cube, new Color(0.05f, 0.06f, 0.12f, 1f));
                ChUI.Place(cube.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(170f, 170f), new Vector2(0.5f, 0.5f));
                var q = ChUI.Text(tl.rt, "Q", fTitle, 110f, ChUI.Gold);
                ChUI.Place(q.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(170f, 150f), new Vector2(0.5f, 0.5f));
                q.text = "?";
                var nc = ChUI.Text(tl.rt, "What", fTitle, 27f, ChUI.Gold);
                ChUI.Place(nc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -66f), new Vector2(size.x - 20f, 64f), new Vector2(0.5f, 0.5f));
                nc.textWrappingMode = TextWrappingModes.Normal;
                nc.lineSpacing = -10f;
                nc.text = "FREE\nCHARACTER";
            }
            else
            {
                var coin = ChUI.Img(tl.rt, "Coin", MenuIcons.Coin, Color.white);
                ChUI.Place(coin.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(150f, 150f), new Vector2(0.5f, 0.5f));
                var nc = ChUI.Text(tl.rt, "What", fTitle, 40f, ChUI.Gold);
                ChUI.Place(nc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(size.x - 20f, 50f), new Vector2(0.5f, 0.5f));
                nc.text = "+" + ChUI.N(Daily315.Day7FallbackCoins);
            }
            tl.amount = ChUI.Text(tl.rt, "Amount", fTitle, 36f, ChUI.Cyan);
            ChUI.Place(tl.amount.rectTransform, new Vector2(0.5f, 0f), new Vector2(18f, 44f), new Vector2(size.x, 46f), new Vector2(0.5f, 0.5f));
            tl.amount.text = "+" + d.gems;
            tl.amount.ForceMeshUpdate();
            var gi = ChUI.Img(tl.rt, "Gem", ChUI.Gem, Color.white);
            gi.preserveAspect = true;
            ChUI.Place(gi.rectTransform, new Vector2(0.5f, 0f), new Vector2(-tl.amount.preferredWidth * 0.5f - 6f, 44f), new Vector2(40f, 40f), new Vector2(0.5f, 0.5f));
        }
        else if (d.coins > 0 && d.gems > 0)
        {
            var coin = ChUI.Img(tl.rt, "Coin", MenuIcons.Coin, Color.white);
            ChUI.Place(coin.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-20f, 10f), new Vector2(70f, 70f), new Vector2(0.5f, 0.5f));
            var gem = ChUI.Img(tl.rt, "Gem", ChUI.Gem, Color.white);
            gem.preserveAspect = true;
            ChUI.Place(gem.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(28f, -4f), new Vector2(54f, 54f), new Vector2(0.5f, 0.5f));
            tl.amount = ChUI.Text(tl.rt, "Amount", fTitle, 26f, ChUI.Gold);
            ChUI.Place(tl.amount.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(size.x, 36f), new Vector2(0.5f, 0.5f));
            tl.amount.text = ChUI.N(d.coins) + "<color=#8CE6FF>+" + d.gems + "</color>";
        }
        else
        {
            bool gems = d.gems > 0;
            var ic = ChUI.Img(tl.rt, "Icon", gems ? ChUI.Gem : MenuIcons.Coin, Color.white);
            ic.preserveAspect = true;
            ChUI.Place(ic.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(gems ? 70f : 76f, gems ? 70f : 76f), new Vector2(0.5f, 0.5f));
            tl.amount = ChUI.Text(tl.rt, "Amount", fTitle, 32f, gems ? ChUI.Cyan : ChUI.Gold);
            ChUI.Place(tl.amount.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(size.x, 40f), new Vector2(0.5f, 0.5f));
            tl.amount.text = gems ? "+" + d.gems : ChUI.N(d.coins);
        }

        // collected: the reward dims under a veil (the day label stays bright) and a big green check sits on it
        tl.veil = ChUI.Pill(tl.rt, "Veil", new Color(0.03f, 0.05f, 0.1f, 0.62f), 80f, 30f);
        MainMenuController.Stretch(tl.veil.rectTransform);
        tl.veil.gameObject.SetActive(false);
        tl.day.transform.SetAsLastSibling();
        float cs = big ? 104f : 74f;
        tl.checkRt = ChUI.Rect(tl.rt, "Check");
        ChUI.Place(tl.checkRt, new Vector2(0.5f, 0.5f), new Vector2(0f, big ? 44f : 0f), new Vector2(cs, cs), new Vector2(0.5f, 0.5f));
        var cb = ChUI.Img(tl.checkRt, "Bg", MenuIcons.Round, ChUI.Green);
        MainMenuController.Stretch(cb.rectTransform);
        var ck = ChUI.Img(tl.checkRt, "Tick", ChallengeIcons.Check, Color.white);
        ChUI.Place(ck.rectTransform, Vector2.zero, new Vector2(cs * 0.64f, cs * 0.64f));
        return tl;
    }

    void BuildClaim()
    {
        claimGlow = ChUI.Img(sheet, "ClaimGlow", ChallengeIcons.Glow, new Color(1f, 0.8f, 0.3f, 0f));
        ChUI.Place(claimGlow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, ClaimY), new Vector2(Inner + 160f, 280f), new Vector2(0.5f, 0.5f));
        claimFace = ChUI.Pill(sheet, "Claim", ChUI.Gold, 124f);
        claimRt = claimFace.rectTransform;
        ChUI.Place(claimRt, new Vector2(0.5f, 1f), new Vector2(0f, ClaimY), new Vector2(Inner, 124f), new Vector2(0.5f, 0.5f));
        ChUI.Button(claimFace, OnClaim);
        var ps = claimRt.GetComponent<PressScale>(); if (ps != null) ps.dropPixels = 5f;
        claimLabel = ChUI.Text(claimRt, "Label", fTitle, 46f, ChUI.Ink);
        ChUI.Place(claimLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(Inner - 40f, 56f), new Vector2(0.5f, 0.5f));
        claimLabel.characterSpacing = 4f;
        claimSub = ChUI.Text(claimRt, "Sub", fBody, 25f, new Color(ChUI.Ink.r, ChUI.Ink.g, ChUI.Ink.b, 0.9f));
        claimSub.fontStyle = FontStyles.Bold;
        ChUI.Place(claimSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(Inner - 40f, 30f), new Vector2(0.5f, 0.5f));
        claimSub.characterSpacing = 3f;

        // ads (3.15): DOUBLE TODAY'S REWARD for a video, in the claim button's place after the claim
        dbl = AdButton.Create(sheet, "Double", new Vector2(Inner, 124f), fTitle, fBody, "DOUBLE TODAY'S REWARD", OnDouble, "x2");
        dbl.Rect.anchorMin = dbl.Rect.anchorMax = new Vector2(0.5f, 1f);
        dbl.Rect.anchoredPosition = new Vector2(0f, ClaimY);
        dbl.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ ads: x2 today's reward

    AdButton dbl;
    bool dblPlaying;

    bool DoubleShown(out int coins, out int gems) => AdRewards.DailyDoubleAvailable(out coins, out gems) && !Daily315.CanClaim;

    void RefreshDouble()
    {
        bool on = DoubleShown(out int coins, out int gems) || dblPlaying;
        if (dbl.gameObject.activeSelf != on)
        {
            dbl.gameObject.SetActive(on);
            claimRt.gameObject.SetActive(!on);
            if (on) Ads.Offer("daily_double", "shown");
        }
        if (!on || dblPlaying) return;
        string what = coins > 0 && gems > 0 ? "+" + ChUI.N(coins) + " COINS  +" + gems + " DIAMONDS"
                    : coins > 0 ? "+" + ChUI.N(coins) + " COINS" : "+" + gems + " DIAMONDS";
        string sub = what + "  ·  FREE VIDEO";
        if (dbl.ReadySub != sub) dbl.ReadySub = sub;
    }

    void OnDouble()
    {
        if (closing || animating || dblPlaying || CharacterReveal315.IsOpen || ReminderPrompt315.IsOpen) return;
        if (!DoubleShown(out _, out _)) return;
        dblPlaying = true;
        dbl.Busy = true;
        Ads.Offer("daily_double", "accepted");
        Ads.ShowRewarded("daily_double", earned =>
        {
            dblPlaying = false;
            if (dbl != null) dbl.Busy = false;
            if (this == null || closing) { if (earned) AdRewards.PayDailyDouble(out _, out _); return; }
            if (!earned) { Ads.Offer("daily_double", "closed_early"); return; }
            StartCoroutine(DoubleRoutine());
        });
    }

    IEnumerator DoubleRoutine()
    {
        animating = true;
        AdRewards.PayDailyDouble(out int coins, out int gems);
        targetGems = SaveSystem.Diamonds; targetCoins = SaveSystem.Coins;
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Reward);
        dbl.Freeze();
        dbl.Face.color = ChUI.Gold;
        dbl.Label.color = ChUI.Ink;
        dbl.Label.outlineWidth = 0f;
        dbl.SetLabel("REWARD DOUBLED!");
        dbl.Sub.text = "ENJOY!";
        dbl.Sub.color = new Color(ChUI.Ink.r, ChUI.Ink.g, ChUI.Ink.b, 0.8f);
        dbl.BadgeIcon.sprite = ChallengeIcons.Check;
        dbl.BadgeIcon.color = new Color(0.85f, 0.55f, 0.05f, 1f);
        Sparks(dbl.Rect, 18, ChUI.Gold, 240f);
        if (gems > 0) Fly(dbl.Rect, ChUI.Gem, gemPill, Mathf.Clamp(gems / 8, 4, 10), gems, true);
        if (coins > 0) Fly(dbl.Rect, MenuIcons.Coin, coinPill, Mathf.Clamp(coins / 400, 5, 12), coins, false);
        for (float x = 0f; x < 1.3f; x += Time.unscaledDeltaTime)
        {
            float p = 1f + 0.08f * Mathf.Sin(Mathf.Clamp01(x / 0.3f) * Mathf.PI);
            dbl.Rect.localScale = new Vector3(p, p, 1f);
            yield return null;
        }
        dbl.Rect.localScale = Vector3.one;
        dbl.Unfreeze();
        dbl.gameObject.SetActive(false);
        claimRt.gameObject.SetActive(true);
        animating = false;
        RefreshClaim();
    }

    /// <summary>Tests: tap DOUBLE TODAY'S REWARD.</summary>
    public void DebugDouble() => OnDouble();
    public bool DoubleOffered => dbl != null && dbl.gameObject.activeSelf;

    void BuildChallenges()
    {
        SectionLabel("TODAY'S CHALLENGES", ChalLabelY, out chalCount);
        List<ChallengeState> l = Daily315.Challenges;
        for (int i = 0; i < l.Count && i < 3; i++) rows.Add(BuildRow(l[i], i, RowTop - i * (RowH + RowGap)));
        BuildBonusRow(RowTop - 3 * (RowH + RowGap));
    }

    Row BuildRow(ChallengeState st, int index, float top)
    {
        Color tc = ChUI.Tier[Mathf.Clamp(st.tier, 0, 2)];
        var r = new Row { c = st };
        r.rt = ChUI.Rect(sheet, "Row" + index);
        ChUI.Place(r.rt, new Vector2(0.5f, 1f), new Vector2(0f, top), new Vector2(Inner, RowH), new Vector2(0.5f, 1f));
        r.inner = ChUI.Rect(r.rt, "Inner");
        MainMenuController.Stretch(r.inner);
        r.glow = ChUI.Img(r.inner, "Glow", ChallengeIcons.Glow, new Color(1f, 1f, 1f, 0f));
        MainMenuController.Stretch(r.glow.rectTransform);
        r.glow.rectTransform.offsetMin = new Vector2(-60f, -60f); r.glow.rectTransform.offsetMax = new Vector2(60f, 60f);
        r.bg = ChUI.Pill(r.inner, "Bg", ChUI.CardFill, 80f, 34f);
        MainMenuController.Stretch(r.bg.rectTransform);
        var accent = ChUI.Pill(r.inner, "Accent", tc, 10f);
        accent.rectTransform.anchorMin = new Vector2(0f, 0f); accent.rectTransform.anchorMax = new Vector2(0f, 1f);
        accent.rectTransform.pivot = new Vector2(0f, 0.5f);
        accent.rectTransform.offsetMin = new Vector2(14f, 26f); accent.rectTransform.offsetMax = new Vector2(24f, -26f);

        r.statusRt = ChUI.Rect(r.inner, "Status");
        ChUI.Place(r.statusRt, new Vector2(0f, 0.5f), new Vector2(76f, 0f), new Vector2(78f, 78f), new Vector2(0.5f, 0.5f));
        r.status = ChUI.Img(r.statusRt, "Fill", MenuIcons.Round, new Color(tc.r, tc.g, tc.b, 0.16f));
        MainMenuController.Stretch(r.status.rectTransform);
        r.statusRing = ChUI.Img(r.statusRt, "Ring", MenuIcons.Ring, new Color(tc.r, tc.g, tc.b, 0.9f));
        MainMenuController.Stretch(r.statusRing.rectTransform);
        r.num = ChUI.Text(r.statusRt, "Tier", fTitle, 22f, tc);
        MainMenuController.Stretch(r.num.rectTransform);
        r.num.rectTransform.offsetMin = new Vector2(0f, 2f);
        r.num.text = st.tier == 0 ? "EASY" : st.tier == 1 ? "MED" : "HARD";
        r.checkRt = ChUI.Rect(r.statusRt, "CheckRoot");
        MainMenuController.Stretch(r.checkRt);
        var checkBg = ChUI.Img(r.checkRt, "Bg", MenuIcons.Round, ChUI.Green);
        MainMenuController.Stretch(checkBg.rectTransform);
        var ck = ChUI.Img(r.checkRt, "Check", ChallengeIcons.Check, Color.white);
        ChUI.Place(ck.rectTransform, Vector2.zero, new Vector2(52f, 52f));

        bool go = goAction != null && !st.done;
        float goW = go ? 118f : 0f;
        const float tx = 132f, rewardW = 150f;
        float textW = Inner - tx - rewardW - goW - 40f;
        r.title = ChUI.Text(r.inner, "Title", fTitle, 32f, Color.white, TextAlignmentOptions.Left);
        r.title.enableAutoSizing = true; r.title.fontSizeMin = 22f; r.title.fontSizeMax = 32f;
        ChUI.Place(r.title.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -44f), new Vector2(textW, 44f), new Vector2(0f, 0.5f));
        r.title.text = ChallengeSystem.Title(st);

        r.prog = ChUI.Text(r.inner, "Prog", fBody, 25f, new Color(1f, 1f, 1f, 0.95f), TextAlignmentOptions.Right);
        r.prog.text = ChallengeSystem.ProgressText(st);
        r.prog.ForceMeshUpdate();
        float progW = Mathf.Clamp(r.prog.preferredWidth + 6f, 64f, 160f);
        r.barW = Mathf.Max(110f, textW - progW - 16f);
        var barBg = ChUI.Pill(r.inner, "Bar", ChUI.Track, 14f);
        ChUI.Place(barBg.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -92f), new Vector2(r.barW, 14f), new Vector2(0f, 0.5f));
        var fill = ChUI.Pill(barBg.rectTransform, "Fill", tc, 14f);
        r.fill = fill.rectTransform;
        ChUI.Place(r.fill, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Mathf.Max(14f, r.barW * ChallengeSystem.Progress01(st)), 14f), new Vector2(0f, 0.5f));
        fill.enabled = ChallengeSystem.Progress01(st) > 0f;
        ChUI.Place(r.prog.rectTransform, new Vector2(0f, 1f), new Vector2(tx + textW, -92f), new Vector2(progW, 32f), new Vector2(1f, 0.5f));

        // reward column
        r.rewardRt = ChUI.Rect(r.inner, "Reward");
        ChUI.Place(r.rewardRt, new Vector2(1f, 0.5f), new Vector2(-26f - goW, 0f), new Vector2(rewardW, 110f), new Vector2(1f, 0.5f));
        var gn = ChUI.Text(r.rewardRt, "GemNum", fTitle, 32f, ChUI.Cyan, TextAlignmentOptions.Right);
        ChUI.Place(gn.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, 20f), new Vector2(120f, 42f), new Vector2(1f, 0.5f));
        gn.text = "+" + st.rewardDiamonds;
        gn.ForceMeshUpdate();
        var gi = ChUI.Img(r.rewardRt, "Gem", ChUI.Gem, Color.white);
        gi.preserveAspect = true;
        r.gemRt = gi.rectTransform;
        ChUI.Place(r.gemRt, new Vector2(1f, 0.5f), new Vector2(-gn.preferredWidth - 8f, 21f), new Vector2(36f, 36f), new Vector2(1f, 0.5f));
        var cn = ChUI.Text(r.rewardRt, "CoinNum", fTitle, 27f, ChUI.Gold, TextAlignmentOptions.Right);
        ChUI.Place(cn.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, -20f), new Vector2(140f, 38f), new Vector2(1f, 0.5f));
        cn.text = "+" + ChUI.N(st.rewardCoins);
        cn.ForceMeshUpdate();
        var ci = ChUI.Img(r.rewardRt, "Coin", MenuIcons.Coin, Color.white);
        r.coinRt = ci.rectTransform;
        ChUI.Place(r.coinRt, new Vector2(1f, 0.5f), new Vector2(-cn.preferredWidth - 8f, -20f), new Vector2(30f, 30f), new Vector2(1f, 0.5f));
        r.earned = ChUI.Text(r.rewardRt, "Earned", fBody, 20f, ChUI.Green, TextAlignmentOptions.Right);
        ChUI.Place(r.earned.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, -50f), new Vector2(rewardW, 24f), new Vector2(1f, 0.5f));
        r.earned.text = "EARNED";
        r.earned.characterSpacing = 6f;
        r.earned.fontStyle = FontStyles.Bold;

        if (go)
        {
            var g = ChUI.Pill(r.inner, "Go", ChUI.Gold, 68f);
            r.goRt = g.rectTransform;
            ChUI.Place(r.goRt, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(100f, 68f), new Vector2(1f, 0.5f));
            var gl = ChUI.Text(r.goRt, "Label", fTitle, 30f, ChUI.Ink);
            MainMenuController.Stretch(gl.rectTransform);
            gl.rectTransform.offsetMin = new Vector2(0f, 2f);
            gl.text = "GO";
            gl.characterSpacing = 4f;
            ChallengeState target = st;
            ChUI.Button(g, () => Go(target));
        }
        return r;
    }

    void BuildBonusRow(float top)
    {
        DailySave315 s = Daily315.Save;
        bonusRt = ChUI.Rect(sheet, "Bonus");
        ChUI.Place(bonusRt, new Vector2(0.5f, 1f), new Vector2(0f, top), new Vector2(Inner, BonusH), new Vector2(0.5f, 1f));
        bonusGlow = ChUI.Img(bonusRt, "Glow", ChallengeIcons.Glow, new Color(1f, 0.8f, 0.3f, 0f));
        MainMenuController.Stretch(bonusGlow.rectTransform);
        bonusGlow.rectTransform.offsetMin = new Vector2(-70f, -70f); bonusGlow.rectTransform.offsetMax = new Vector2(70f, 70f);
        var border = ChUI.Pill(bonusRt, "Border", new Color(ChUI.Gold.r, ChUI.Gold.g, ChUI.Gold.b, 0.85f), 80f, 39f);
        MainMenuController.Stretch(border.rectTransform);
        border.rectTransform.offsetMin = new Vector2(-3f, -3f); border.rectTransform.offsetMax = new Vector2(3f, 3f);
        var bg = ChUI.Pill(bonusRt, "Bg", new Color(0.16f, 0.12f, 0.04f, 1f), 80f, 36f);
        MainMenuController.Stretch(bg.rectTransform);

        string skinId = !string.IsNullOrEmpty(s.bonusPaidSkin) ? s.bonusPaidSkin : s.bonusSkin;
        CubeSkin sk = null;
        if (!string.IsNullOrEmpty(skinId)) { SkinCatalog cat = SkinCatalog.Load(); sk = cat != null ? cat.Find(skinId) : null; if (sk != null && sk.id != skinId) sk = null; }
        bonusStatus = ChUI.Rect(bonusRt, "Prize");
        ChUI.Place(bonusStatus, new Vector2(0f, 0.5f), new Vector2(76f, 0f), new Vector2(96f, 96f), new Vector2(0.5f, 0.5f));
        if (sk != null)
        {
            Color rc = sk.RarityColor;
            var disc = ChUI.Img(bonusStatus, "Disc", MenuIcons.Round, Color.Lerp(new Color(0.08f, 0.1f, 0.2f, 1f), rc, 0.25f));
            MainMenuController.Stretch(disc.rectTransform);
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            bonusRT = CharacterPortrait315.Render(sk, 192, new Color(0f, 0f, 0f, 0f));
            if (bonusRT != null)
            {
                var face = new GameObject("Face", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                face.transform.SetParent(disc.rectTransform, false);
                MainMenuController.Stretch(face.rectTransform);
                face.texture = bonusRT;
                face.raycastTarget = false;
            }
            var ring = ChUI.Img(bonusStatus, "Ring", JourneyIcons.ThinRing, rc);
            MainMenuController.Stretch(ring.rectTransform);
        }
        else
        {
            var g = ChUI.Img(bonusStatus, "Gift", DailyIcons315.Gift, ChUI.Gold);
            MainMenuController.Stretch(g.rectTransform);
        }
        var title = ChUI.Text(bonusRt, "Title", fTitle, 32f, Color.white, TextAlignmentOptions.Left);
        ChUI.Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(140f, 20f), new Vector2(470f, 44f), new Vector2(0f, 0.5f));
        title.text = "ALL 3 DONE";
        title.characterSpacing = 2f;
        bonusSub = ChUI.Text(bonusRt, "Sub", fBody, 25f, new Color(1f, 0.93f, 0.75f, 0.92f), TextAlignmentOptions.Left);
        ChUI.Place(bonusSub.rectTransform, new Vector2(0f, 0.5f), new Vector2(140f, -22f), new Vector2(470f, 34f), new Vector2(0f, 0.5f));
        bonusSub.enableAutoSizing = true; bonusSub.fontSizeMin = 18f; bonusSub.fontSizeMax = 25f;
        bonusSub.text = sk != null ? "Win <b>" + sk.displayName.ToUpperInvariant() + "</b>, a new character!"
                      : "+" + ChUI.N(Daily315.BonusCoins) + " coins  +" + Daily315.BonusGems + " diamonds";
        for (int i = 0; i < 3; i++)
        {
            var p = ChUI.Img(bonusRt, "Pip" + i, MenuIcons.Round, ChUI.Track);
            ChUI.Place(p.rectTransform, new Vector2(1f, 0.5f), new Vector2(-30f - (2 - i) * 42f, 14f), new Vector2(30f, 30f), new Vector2(1f, 0.5f));
            bonusPips[i] = p;
        }
        bonusEarned = ChUI.Text(bonusRt, "Earned", fBody, 20f, ChUI.Green, TextAlignmentOptions.Right);
        ChUI.Place(bonusEarned.rectTransform, new Vector2(1f, 0.5f), new Vector2(-30f, -26f), new Vector2(200f, 26f), new Vector2(1f, 0.5f));
        bonusEarned.characterSpacing = 6f;
        bonusEarned.fontStyle = FontStyles.Bold;
    }

    // ------------------------------------------------------------------ state

    void RefreshAll(bool animatingClaim)
    {
        DailySave315 s = Daily315.Save;
        bool can = Daily315.CanClaim;
        canClaim = can;
        int claimed = Daily315.ClaimedTiles, today = Daily315.TodayTile;
        todayTile = Mathf.Clamp(today, 0, tiles.Length - 1);
        if (!can) tiles[todayTile].glow.color = new Color(1f, 0.8f, 0.3f, 0f);
        weekText.text = (can ? "DAY " + (today + 1) : "DAY " + (Mathf.Clamp(s.cycleDay, 0, 6) + 1)) + " OF 7";
        for (int i = 0; i < tiles.Length; i++)
        {
            Tile tl = tiles[i];
            bool got = i < claimed;
            bool isToday = i == today;
            tl.checkRt.gameObject.SetActive(got);
            tl.rim.gameObject.SetActive(isToday && can);
            tl.bg.color = got ? (i == Daily315.Days - 1 ? new Color(0.1f, 0.14f, 0.1f, 1f) : ChUI.CardDone) : (i == Daily315.Days - 1 ? new Color(0.17f, 0.12f, 0.04f, 1f) : ChUI.CardFill);
            tl.day.text = isToday ? "TODAY" : "DAY " + (i + 1);
            tl.day.color = isToday ? ChUI.Gold : new Color(1f, 1f, 1f, got ? 0.5f : 0.75f);
            tl.veil.gameObject.SetActive(got);
        }
        RefreshClaim();
        RefreshChallenges();
    }

    void RefreshClaim()
    {
        bool can = Daily315.CanClaim;
        if (can)
        {
            int idx = Daily315.NextIndex(out bool comeback, out _);
            Daily315.DayReward d = Daily315.Calendar[idx];
            claimFace.color = ChUI.Gold;
            claimLabel.color = ChUI.Ink;
            claimLabel.text = "CLAIM DAY " + (idx + 1);
            claimSub.color = new Color(ChUI.Ink.r, ChUI.Ink.g, ChUI.Ink.b, 0.9f);
            string what = d.character ? "A FREE CHARACTER  +" + d.gems + " DIAMONDS"
                        : d.coins > 0 && d.gems > 0 ? ChUI.N(d.coins) + " COINS  +" + d.gems + " DIAMONDS"
                        : d.coins > 0 ? ChUI.N(d.coins) + " COINS" : d.gems + " DIAMONDS";
            claimSub.text = comeback ? "WELCOME BACK!  +" + ChUI.N(Daily315.ComebackCoins) + " BONUS COINS" : what;
        }
        else
        {
            claimFace.color = Dark;
            claimLabel.color = new Color(1f, 1f, 1f, 0.85f);
            claimLabel.text = "COLLECTED";
            claimSub.color = new Color(1f, 1f, 1f, 0.6f);
            claimSub.text = "NEXT REWARD IN " + Daily315.Countdown(Daily315.UntilTomorrow).ToUpperInvariant();
        }
        if (dbl != null && !animating) RefreshDouble();
    }

    void RefreshChallenges()
    {
        int done = 0;
        foreach (Row r in rows) if (r.c.done && (r.c.seenPopup || !animating)) done++;
        chalCount.text = done + " / 3";
        for (int i = 0; i < 3; i++) bonusPips[i].color = i < done ? ChUI.Gold : ChUI.Track;
        foreach (Row r in rows) ApplyRow(r, r.c.done && r.c.seenPopup);
        bool bonusShown = Daily315.Save.bonusDone && !Daily315.BonusPendingHub;
        bonusEarned.text = bonusShown ? "EARNED" : "";
    }

    void ApplyRow(Row r, bool done)
    {
        r.checkRt.gameObject.SetActive(done);
        r.num.gameObject.SetActive(!done);
        r.statusRing.enabled = !done;
        r.status.enabled = !done;
        r.bg.color = done ? ChUI.CardDone : ChUI.CardFill;
        r.title.color = done ? new Color(1f, 1f, 1f, 0.6f) : Color.white;
        r.earned.gameObject.SetActive(done);
        if (r.goRt != null) r.goRt.gameObject.SetActive(!done && !r.c.done);
        r.prog.color = done ? ChUI.Green : new Color(1f, 1f, 1f, 0.95f);
        r.prog.text = done ? "DONE" : ChallengeSystem.ProgressText(r.c);
        float p = done ? 1f : ChallengeSystem.Progress01(r.c);
        r.fill.sizeDelta = new Vector2(Mathf.Max(14f, r.barW * p), 14f);
        r.fill.GetComponent<Image>().enabled = p > 0f;
    }

    void UpdateWallet()
    {
        gemText.SetText(ChUI.N(Mathf.RoundToInt(shownGems)));
        coinText.SetText(ChUI.N(Mathf.RoundToInt(shownCoins)));
        gemText.ForceMeshUpdate(); coinText.ForceMeshUpdate();
        coinPill.sizeDelta = new Vector2(66f + coinText.preferredWidth + 24f, 64f);
        gemPill.sizeDelta = new Vector2(66f + gemText.preferredWidth + 24f, 64f);
        gemPill.anchoredPosition = new Vector2(-152f - coinPill.sizeDelta.x - 14f, -60f);   // the wallet sits in the title row, left of the close button
        float gp = 1f + 0.18f * Mathf.Sin(Mathf.Clamp01(gemPunch) * Mathf.PI), cp = 1f + 0.18f * Mathf.Sin(Mathf.Clamp01(coinPunch) * Mathf.PI);
        gemPill.localScale = new Vector3(gp, gp, 1f); coinPill.localScale = new Vector3(cp, cp, 1f);
    }

    // ------------------------------------------------------------------ flow

    IEnumerator Run()
    {
        for (float x = 0f; x < 0.45f; x += Time.unscaledDeltaTime) { OpenFrame(x); yield return null; }
        OpenFrame(1f);

        // completions from runs check in, oldest first
        animating = true;
        var queue = new List<Row>();
        foreach (Row r in rows) if (r.c.done && !r.c.seenPopup) queue.Add(r);
        queue.Sort((a, b) => a.c.doneOrder.CompareTo(b.c.doneOrder));
        foreach (Row r in queue) { if (closing) yield break; yield return CheckIn(r); }
        animating = false;
        RefreshChallenges();

        if (Daily315.BonusPendingHub && !closing) yield return BonusIn();
        yield return RevealPending();
    }

    void OpenFrame(float x)
    {
        float k = ChUI.EaseOut(x / 0.28f);
        backdrop.color = new Color(0.01f, 0.015f, 0.05f, 0.92f * k);
        float s = Mathf.LerpUnclamped(0.88f, 1f, ChUI.Back(x / 0.4f)) * fit;
        sheet.localScale = new Vector3(s, s, 1f);
        sheetGroup.alpha = k;
    }

    IEnumerator CheckIn(Row r)
    {
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Challenge);
        r.checkRt.gameObject.SetActive(true);
        r.checkRt.localScale = Vector3.zero;
        r.num.gameObject.SetActive(false);
        Sparks(r.statusRt, 12, ChUI.Green, 150f);
        bool flew = false;
        for (float x = 0f; x < 0.8f; x += Time.unscaledDeltaTime)
        {
            float p = 1f + 0.06f * Mathf.Sin(Mathf.Clamp01(x / 0.26f) * Mathf.PI);
            r.inner.localScale = new Vector3(p, p, 1f);
            r.glow.color = new Color(ChUI.Green.r, ChUI.Green.g, ChUI.Green.b, 0.5f * (1f - ChUI.EaseOut(x / 0.6f)));
            float cs = ChUI.Back(x / 0.3f);
            r.checkRt.localScale = new Vector3(cs, cs, 1f);
            if (!flew && x > 0.3f)
            {
                flew = true;
                Fly(r.gemRt, ChUI.Gem, gemPill, 5, r.c.rewardDiamonds, true);
                Fly(r.coinRt, MenuIcons.Coin, coinPill, 6, r.c.rewardCoins, false);
            }
            yield return null;
        }
        r.inner.localScale = Vector3.one;
        Daily315.MarkSeenHub(r.c);
        ApplyRow(r, true);
        RefreshChallenges();
        yield return Wait(0.15f);
    }

    IEnumerator BonusIn()
    {
        DailySave315 s = Daily315.Save;
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Unlock);
        Sparks(bonusStatus, 18, ChUI.Gold, 220f);
        bool flew = false;
        for (float x = 0f; x < 1.1f; x += Time.unscaledDeltaTime)
        {
            float ps = 1f + 0.22f * Mathf.Sin(Mathf.Clamp01(x / 0.5f) * Mathf.PI);
            bonusStatus.localScale = new Vector3(ps, ps, 1f);
            bonusGlow.color = new Color(1f, 0.8f, 0.3f, 0.55f * (1f - Mathf.Clamp01(x / 1.1f)));
            if (!flew && x > 0.4f && (s.bonusPaidGems > 0 || s.bonusPaidCoins > 0))
            {
                flew = true;
                Fly(bonusStatus, ChUI.Gem, gemPill, 8, s.bonusPaidGems, true);
                Fly(bonusStatus, MenuIcons.Coin, coinPill, 10, s.bonusPaidCoins, false);
            }
            yield return null;
        }
        bonusStatus.localScale = Vector3.one;
        Daily315.ClearBonusHub();
        Daily315.Commit();
        RefreshChallenges();
    }

    // a character won and not shown yet (daily bonus finished in a run that was left before its death screen)
    IEnumerator RevealPending()
    {
        string id = Daily315.PendingReveal;
        if (string.IsNullOrEmpty(id) || closing) yield break;
        SkinCatalog cat = SkinCatalog.Load();
        CubeSkin sk = cat != null ? cat.Find(id) : null;
        Daily315.ClearReveal();
        if (sk == null || sk.id != id) yield break;
        bool done = false;
        CharacterReveal315.Show(sk, fTitle, fBody, () => done = true);
        while (!done) yield return null;
    }

    void OnClaim()
    {
        if (closing || animating || CharacterReveal315.IsOpen || ReminderPrompt315.IsOpen) return;
        if (!Daily315.CanClaim) { Nudge(claimRt); return; }
        int idx = Daily315.NextIndex(out _, out _);
        if (!Daily315.Claim(out Daily315.Claimed r)) return;
        if (Scene315.InBuild || Scene315.Active) AdRewards.DailyClaimed(r.coins, r.gems);
        StartCoroutine(ClaimRoutine(idx, r));
    }

    IEnumerator ClaimRoutine(int idx, Daily315.Claimed r)
    {
        animating = true;
        targetGems = SaveSystem.Diamonds; targetCoins = SaveSystem.Coins;
        Tile tl = tiles[Mathf.Clamp(idx, 0, tiles.Length - 1)];
        MenuFeedback.Medium();
        GameAudio.Play(r.skin != null ? Sfx.Unlock : Sfx.Reward);
        tl.checkRt.gameObject.SetActive(true);
        tl.checkRt.localScale = Vector3.zero;
        tl.veil.gameObject.SetActive(true);
        tl.rim.gameObject.SetActive(false);
        Sparks(tl.rt, 16, ChUI.Gold, 200f);
        bool flew = false;
        for (float x = 0f; x < 0.9f; x += Time.unscaledDeltaTime)
        {
            float p = 1f + 0.12f * Mathf.Sin(Mathf.Clamp01(x / 0.3f) * Mathf.PI);
            tl.rt.localScale = new Vector3(p, p, 1f);
            tl.glow.color = new Color(1f, 0.8f, 0.3f, 0.6f * (1f - ChUI.EaseOut(x / 0.8f)));
            float cs = ChUI.Back((x - 0.15f) / 0.3f);
            tl.checkRt.localScale = new Vector3(cs, cs, 1f);
            if (!flew && x > 0.25f)
            {
                flew = true;
                if (r.gems > 0) Fly(tl.rt, ChUI.Gem, gemPill, Mathf.Clamp(r.gems / 8, 4, 10), r.gems, true);
                if (r.coins > 0) Fly(tl.rt, MenuIcons.Coin, coinPill, Mathf.Clamp(r.coins / 400, 5, 12), r.coins, false);
            }
            yield return null;
        }
        tl.rt.localScale = Vector3.one;
        RefreshAll(false);
        yield return Wait(0.35f);

        if (!string.IsNullOrEmpty(r.skin))
        {
            SkinCatalog cat = SkinCatalog.Load();
            CubeSkin sk = cat != null ? cat.Find(r.skin) : null;
            if (sk != null && sk.id == r.skin)
            {
                bool done = false;
                CharacterReveal315.Show(sk, fTitle, fBody, () => done = true);
                while (!done) yield return null;
            }
        }
        animating = false;

        // the soft prompt for reminders, right after a reward (once it is due - never at launch)
        if (!closing && DailyNotify315.SoftPromptDue)
        {
            yield return Wait(0.25f);
            bool done = false;
            ReminderPrompt315.Show(fTitle, fBody, _ => done = true);
            while (!done) yield return null;
        }
    }

    void Go(ChallengeState st)
    {
        if (closing || animating) return;
        pendingGo = st;
        Close();
    }

    void Nudge(RectTransform r) => StartCoroutine(NudgeRoutine(r));
    IEnumerator NudgeRoutine(RectTransform r)
    {
        GameAudio.Play(Sfx.Deny, 0.6f);
        for (float x = 0f; x < 0.3f; x += Time.unscaledDeltaTime)
        {
            r.anchoredPosition = new Vector2(Mathf.Sin(x * 60f) * 10f * (1f - x / 0.3f), ClaimY);
            yield return null;
        }
        r.anchoredPosition = new Vector2(0f, ClaimY);
    }

    IEnumerator Wait(float s) { for (float x = 0f; x < s; x += Time.unscaledDeltaTime) yield return null; }

    // ------------------------------------------------------------------ fx (as the challenges popup)

    Vector2 FxPos(RectTransform r) => fx.InverseTransformPoint(r.TransformPoint(r.rect.center));

    void Fly(RectTransform from, Sprite icon, RectTransform to, int count, int value, bool gems)
    {
        if (value <= 0) return;
        int left = value;
        for (int i = 0; i < count; i++)
        {
            int share = i == count - 1 ? left : value / count;
            left -= share;
            StartCoroutine(FlyOne(FxPos(from), icon, to, i * 0.05f, share, gems));
        }
    }

    IEnumerator FlyOne(Vector2 a, Sprite icon, RectTransform to, float delay, int share, bool gems)
    {
        var img = ChUI.Img(fx, "Fly", icon, Color.white);
        img.preserveAspect = true;
        RectTransform r = img.rectTransform;
        ChUI.Place(r, a, new Vector2(54f, 54f));
        Vector2 scatter = a + UnityEngine.Random.insideUnitCircle * 90f + new Vector2(0f, 40f);
        float x = -delay;
        img.enabled = false;
        while (x < 0.75f)
        {
            x += Time.unscaledDeltaTime;
            if (x < 0f) { yield return null; continue; }
            img.enabled = true;
            Vector2 b = FxPos(to) + new Vector2(-to.rect.width * 0.5f + 34f, 0f);
            Vector2 p;
            if (x < 0.22f) p = Vector2.Lerp(a, scatter, ChUI.EaseOut(x / 0.22f));
            else
            {
                float k = ChUI.EaseInOut((x - 0.22f) / 0.53f);
                Vector2 mid = (scatter + b) * 0.5f + new Vector2(120f, 120f);
                p = Vector2.Lerp(Vector2.Lerp(scatter, mid, k), Vector2.Lerp(mid, b, k), k);
            }
            r.anchoredPosition = p;
            float s = x < 0.22f ? Mathf.Lerp(0.5f, 1.15f, x / 0.22f) : Mathf.Lerp(1.15f, 0.7f, (x - 0.22f) / 0.53f);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Destroy(img.gameObject);
        GameAudio.Play(Sfx.Reward, 1f, gems ? 1.1225f : 1f);
        if (gems) { shownGems = Mathf.Min(targetGems, shownGems + share); gemPunch = 1f; }
        else { shownCoins = Mathf.Min(targetCoins, shownCoins + share); coinPunch = 1f; }
        UpdateWallet();
    }

    void Sparks(RectTransform at, int n, Color c, float dist)
    {
        Vector2 o = FxPos(at);
        for (int i = 0; i < n; i++)
        {
            float ang = (i / (float)n) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
            Color col = i % 3 == 0 ? Color.white : (i % 3 == 1 ? c : ChUI.Gold);
            StartCoroutine(Particle(o, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist * UnityEngine.Random.Range(0.6f, 1.2f), col, UnityEngine.Random.Range(18f, 32f), 0.55f));
        }
    }

    IEnumerator Particle(Vector2 o, Vector2 travel, Color c, float size, float life)
    {
        var img = ChUI.Img(fx, "P", UnityEngine.Random.value < 0.5f ? ChallengeIcons.Sparkle : MenuIcons.Spark, c);
        RectTransform r = img.rectTransform;
        ChUI.Place(r, o, new Vector2(size, size));
        float x = 0f, spin = UnityEngine.Random.Range(-540f, 540f);
        while (x < life)
        {
            x += Time.unscaledDeltaTime;
            float k = x / life;
            r.anchoredPosition = o + travel * ChUI.EaseOut(k);
            r.localRotation = Quaternion.Euler(0f, 0f, spin * x);
            float s = k < 0.15f ? k / 0.15f : 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Destroy(img.gameObject);
    }

    // ------------------------------------------------------------------ frame + close

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        if (gemPunch > 0f || coinPunch > 0f)
        {
            gemPunch = Mathf.MoveTowards(gemPunch, 0f, dt / 0.25f);
            coinPunch = Mathf.MoveTowards(coinPunch, 0f, dt / 0.25f);
            UpdateWallet();
        }
        if (t >= tickAt)
        {
            tickAt = t + 1f;
            canClaim = Daily315.CanClaim;
            subText.text = "NEW REWARDS IN " + Daily315.Countdown(Daily315.UntilTomorrow).ToUpperInvariant();
            if (!animating && !canClaim) RefreshClaim();
        }
        // a claim waiting: the button breathes and glows, today's tile pulses
        bool can = canClaim && !animating && (dbl == null || !dbl.gameObject.activeSelf);
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.4f);
        claimGlow.color = new Color(1f, 0.8f, 0.3f, can ? 0.25f + 0.3f * pulse : 0f);
        float cs = can ? 1f + 0.025f * pulse : 1f;
        claimRt.localScale = new Vector3(cs, cs, 1f);
        if (can) tiles[todayTile].glow.color = new Color(1f, 0.8f, 0.3f, 0.2f + 0.25f * pulse);
        if (Input.GetKeyDown(KeyCode.Escape) && !CharacterReveal315.IsOpen && !ReminderPrompt315.IsOpen) Close();
    }

    public void Close()
    {
        if (closing || CharacterReveal315.IsOpen || ReminderPrompt315.IsOpen) return;
        closing = true;
        // whatever was not shown yet counts as seen (it was paid when earned)
        foreach (ChallengeState c in Daily315.Challenges) if (c.done) Daily315.MarkSeenHub(c);
        Daily315.ClearBonusHub();
        Daily315.Commit();
        StopAllCoroutines();
        StartCoroutine(CloseRoutine());
    }

    IEnumerator CloseRoutine()
    {
        float a0 = backdrop.color.a;
        for (float x = 0f; x < 0.2f; x += Time.unscaledDeltaTime)
        {
            float k = ChUI.EaseInOut(x / 0.2f);
            backdrop.color = new Color(0.01f, 0.015f, 0.05f, a0 * (1f - k));
            sheetGroup.alpha = 1f - k;
            float s = Mathf.Lerp(1f, 0.92f, k) * fit;
            sheet.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        current = null;
        onClosed?.Invoke();
        if (pendingGo != null && goAction != null) goAction(pendingGo);
        Destroy(gameObject);
    }
}

/// <summary>Turns a UI element slowly (unscaled time).</summary>
public class Spin315 : MonoBehaviour
{
    public float speed = 20f;
    void Update() => transform.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * speed);
}

/// <summary>
/// The DAILY button on the journey map (3.15): top-left under the title bar, where events usually live. A gift in a gold
/// ring and a caption under it - CLAIM! (gold) while a reward waits, "2/3" for today's challenges, or the countdown once all
/// is done; a dot and a glow when there is news, and the gift wiggles now and then. It shows once the tutorial is done
/// (popping in the first time) and opens the daily sheet on its own once a day, after the map's story, when something
/// waits there.
/// </summary>
public class DailyMenuButton315 : MonoBehaviour
{
    TMP_FontAsset fTitle, fBody;
    Func<bool> menuBusy;
    Action<ChallengeState> go;
    RectTransform root, body, gift, dot, caption;
    Image glow, captionBg;
    TextMeshProUGUI captionText;
    CanvasGroup group;
    float t, appear, idle, nextRefresh;
    bool autoDone, news;

    public const float Disc = 124f;

    public static DailyMenuButton315 Create(RectTransform parent, Vector2 topLeftPos, TMP_FontAsset title, TMP_FontAsset bodyFont, Func<bool> busy, Action<ChallengeState> go)
    {
        var rt = MainMenuController.NewRect(parent, "DailyButton");
        MainMenuController.Place(rt, new Vector2(0f, 1f), topLeftPos, new Vector2(Disc + 40f, Disc + 70f), new Vector2(0.5f, 0.5f));
        var b = rt.gameObject.AddComponent<DailyMenuButton315>();
        b.fTitle = title; b.fBody = bodyFont != null ? bodyFont : title; b.menuBusy = busy; b.go = go;
        b.root = rt;
        b.Build();
        return b;
    }

    void Build()
    {
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        body = ChUI.Rect(root, "Body");
        ChUI.Place(body, new Vector2(0.5f, 1f), new Vector2(0f, -Disc * 0.5f - 6f), new Vector2(Disc, Disc), new Vector2(0.5f, 0.5f));
        glow = ChUI.Img(body, "Glow", ChallengeIcons.Glow, new Color(1f, 0.8f, 0.3f, 0f));
        ChUI.Place(glow.rectTransform, Vector2.zero, new Vector2(Disc * 2.1f, Disc * 2.1f));
        var shadow = ChUI.Img(body, "Shadow", MenuIcons.Round, new Color(0f, 0f, 0f, 0.4f));
        ChUI.Place(shadow.rectTransform, new Vector2(0f, -8f), new Vector2(Disc + 4f, Disc + 4f));
        var face = ChUI.Img(body, "Face", MenuIcons.Round, new Color(0.07f, 0.09f, 0.18f, 0.97f));
        MainMenuController.Stretch(face.rectTransform);
        ChUI.Button(face, OpenHub);
        var ps = face.GetComponent<PressScale>(); if (ps != null) ps.pressed = 0.9f;
        var ring = ChUI.Img(body, "Ring", JourneyIcons.ThinRing, ChUI.Gold);
        MainMenuController.Stretch(ring.rectTransform);
        var gi = ChUI.Img(body, "Gift", DailyIcons315.Gift, ChUI.Gold);
        gift = gi.rectTransform;
        ChUI.Place(gift, new Vector2(0f, 4f), new Vector2(76f, 76f));
        var d = ChUI.Img(body, "Dot", MenuIcons.Round, new Color(1f, 0.33f, 0.36f, 1f));
        dot = d.rectTransform;
        ChUI.Place(dot, new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(36f, 36f), new Vector2(1f, 1f));
        var dt = ChUI.Text(dot, "Bang", fTitle, 26f, Color.white);
        MainMenuController.Stretch(dt.rectTransform);
        dt.rectTransform.offsetMin = new Vector2(0f, 2f);
        dt.text = "!";

        captionBg = ChUI.Pill(root, "Caption", new Color(0.07f, 0.09f, 0.18f, 0.97f), 44f);
        caption = captionBg.rectTransform;
        ChUI.Place(caption, new Vector2(0.5f, 1f), new Vector2(0f, -Disc - 22f), new Vector2(150f, 44f), new Vector2(0.5f, 0.5f));
        captionText = ChUI.Text(caption, "Label", fTitle, 25f, Color.white);
        MainMenuController.Stretch(captionText.rectTransform);
        captionText.rectTransform.offsetMin = new Vector2(0f, 2f);
        captionText.characterSpacing = 3f;
    }

    void OpenHub()
    {
        if (menuBusy != null && menuBusy()) return;
        if (DailyHub315.IsOpen || ChallengesPopup.IsOpen) return;
        DailyHub315.Open(fTitle, fBody, Refresh, go);
    }

    void Refresh()
    {
        nextRefresh = 0f;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        bool on = Daily315.Unlocked;
        appear = Mathf.MoveTowards(appear, on ? 1f : 0f, dt * 2.6f);
        group.alpha = Mathf.Clamp01(appear * 2f);
        group.blocksRaycasts = appear > 0.6f;
        float pop = appear < 1f ? Mathf.LerpUnclamped(0.3f, 1f, ChUI.Back(appear)) : 1f;
        if (!on) { root.localScale = new Vector3(pop, pop, 1f); return; }

        if (t >= nextRefresh)
        {
            nextRefresh = t + 1f;
            news = Daily315.HasNews;
            bool can = Daily315.CanClaim;
            int done = Daily315.DoneCount;
            if (can) { captionText.text = "CLAIM!"; captionBg.color = ChUI.Gold; captionText.color = ChUI.Ink; }
            else if (done < 3) { captionText.text = "DAILY " + done + "/3"; captionBg.color = new Color(0.07f, 0.09f, 0.18f, 0.97f); captionText.color = Color.white; }
            else { captionText.text = Daily315.Countdown(Daily315.UntilTomorrow).ToUpperInvariant(); captionBg.color = new Color(0.07f, 0.09f, 0.18f, 0.97f); captionText.color = new Color(1f, 1f, 1f, 0.8f); }
            captionText.ForceMeshUpdate();
            caption.sizeDelta = new Vector2(Mathf.Max(120f, captionText.preferredWidth + 34f), 44f);
            dot.gameObject.SetActive(news);
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.2f);
        glow.color = new Color(1f, 0.8f, 0.3f, news ? 0.22f + 0.28f * pulse : 0f);
        float breathe = news ? 1f + 0.03f * pulse : 1f;
        root.localScale = new Vector3(pop * breathe, pop * breathe, 1f);
        // the gift wiggles every 2.8 s while something waits
        float w = Mathf.Repeat(t, 2.8f);
        gift.localRotation = Quaternion.Euler(0f, 0f, news && w < 0.6f ? Mathf.Sin(w * 30f) * 12f * (1f - w / 0.6f) : 0f);

        // once a day, after the map's story: open by itself when something waits
        bool busy = menuBusy != null && menuBusy();
        idle = busy || DailyHub315.IsOpen || ChallengesPopup.IsOpen ? 0f : idle + dt;
        if (!autoDone && idle > 0.5f && appear >= 1f)
        {
            autoDone = true;
            DailySave315 s = Daily315.Save;
            int today = Daily315.Today;
            bool first = !s.introduced;
            if (first || (s.autoOpenDay != today && (Daily315.CanClaim || news)))
            {
                s.introduced = true;
                s.autoOpenDay = today;
                SaveSystem.MarkDirty();
                OpenHub();
            }
        }
    }
}
