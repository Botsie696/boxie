using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Small UI kit shared by the challenges popup, the death screen and the menu button (code-built, 1080 x 1920 reference).</summary>
public static class ChUI
{
    // Opaque: the project renders in linear space, where light translucent fills wash out to grey.
    public static readonly Color Ink = new Color(0.045f, 0.058f, 0.12f, 1f);
    public static readonly Color CardFill = new Color(0.085f, 0.105f, 0.2f, 1f);
    public static readonly Color CardDone = new Color(0.06f, 0.17f, 0.14f, 1f);
    public static readonly Color Track = new Color(0.2f, 0.24f, 0.38f, 1f);
    public static readonly Color Chip = new Color(0.12f, 0.145f, 0.25f, 1f);
    public static readonly Color Gold = new Color(1f, 0.8f, 0.27f, 1f);
    public static readonly Color Cyan = new Color(0.55f, 0.9f, 1f, 1f);
    public static readonly Color Green = new Color(0.33f, 0.88f, 0.55f, 1f);
    public static readonly Color[] Tier = { new Color(0.36f, 0.86f, 0.6f, 1f), new Color(1f, 0.72f, 0.26f, 1f), new Color(1f, 0.42f, 0.5f, 1f) };

    public static string N(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

    public static RectTransform Rect(Transform p, string name) => MainMenuController.NewRect(p, name);
    public static Image Img(Transform p, string name, Sprite s, Color c)
    {
        Image i = MainMenuController.NewImage(p, name, s, c);
        if (s == MenuIcons.Ring) i.type = Image.Type.Simple;   // a full circle, not 9-sliced into a rounded square
        i.raycastTarget = false;
        return i;
    }
    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot) => MainMenuController.Place(rt, anchor, pos, size, pivot);
    public static void Place(RectTransform rt, Vector2 pos, Vector2 size) => MainMenuController.Place(rt, new Vector2(0.5f, 0.5f), pos, size, new Vector2(0.5f, 0.5f));

    public static TextMeshProUGUI Text(Transform p, string name, TMP_FontAsset f, float size, Color c, TextAlignmentOptions a = TextAlignmentOptions.Center)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(p, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (f != null) t.font = f;
        t.fontSize = size;
        t.color = c;
        t.alignment = a;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    /// <summary>A rounded pill of this height (corner = half the height unless radius is given).</summary>
    public static Image Pill(Transform p, string name, Color c, float height, float radius = -1f)
    {
        Image i = Img(p, name, MenuIcons.Pill, c);
        i.type = Image.Type.Sliced;
        i.pixelsPerUnitMultiplier = 32f / Mathf.Max(4f, radius > 0f ? radius : height * 0.5f);
        return i;
    }

    public static Button Button(Image face, System.Action click)
    {
        face.raycastTarget = true;
        var b = face.gameObject.AddComponent<Button>();
        b.targetGraphic = face;
        var cb = b.colors; cb.highlightedColor = Color.white; cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f); cb.selectedColor = Color.white; cb.fadeDuration = 0.06f; b.colors = cb;
        face.gameObject.AddComponent<PressScale>();
        b.onClick.AddListener(() => { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); click?.Invoke(); });
        return b;
    }

    public static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
    public static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    public static float Back(float x) { x = Mathf.Clamp01(x); const float c1 = 1.9f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }

    /// <summary>Gem sprite (the close-call diamond).</summary>
    public static Sprite Gem => CloseCallDiamondUI.SharedGem;
}

/// <summary>Procedural icons for the challenges UI (white, tinted by the Image).</summary>
public static class ChallengeIcons
{
    static Sprite check, cross, trophy, sparkle, glow, scroll;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { check = cross = trophy = sparkle = glow = scroll = null; }

    delegate float Sdf(float x, float y);

    static Sprite Draw(int size, Sdf sdf, System.Func<float, float, Color> shade = null)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        float k = size / 128f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / k, fy = (y + 0.5f) / k;
                float a = Mathf.Clamp01(0.5f - sdf(fx, fy) * k);
                Color c = shade != null ? shade(fx / 128f, fy / 128f) : Color.white;
                c.a *= a;
                px[y * size + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static float Seg(float px, float py, float ax, float ay, float bx, float by, float r)
    {
        float pax = px - ax, pay = py - ay, bax = bx - ax, bay = by - ay;
        float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
        float dx = pax - bax * h, dy = pay - bay * h;
        return Mathf.Sqrt(dx * dx + dy * dy) - r;
    }
    static float Circ(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
    static float Box(float x, float y, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x - cx) - hx + r, qy = Mathf.Abs(y - cy) - hy + r;
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    public static Sprite Check => check != null ? check : check = Draw(128, (x, y) => Mathf.Min(Seg(x, y, 30, 66, 54, 42, 10), Seg(x, y, 54, 42, 100, 90, 10)));
    public static Sprite Cross => cross != null ? cross : cross = Draw(128, (x, y) => Mathf.Min(Seg(x, y, 38, 38, 90, 90, 7), Seg(x, y, 38, 90, 90, 38, 7)));

    /// <summary>A cup with handles on a stand (gold shading built in; leave the Image white).</summary>
    public static Sprite Trophy => trophy != null ? trophy : trophy = Draw(128, (x, y) =>
    {
        float cup = Mathf.Max(Circ(x, y, 64, 78, 34), y - 108f);       // bowl
        cup = Mathf.Min(cup, Box(x, y, 64, 100, 34, 8, 3));
        float handles = Mathf.Min(Mathf.Abs(Circ(x, y, 30, 86, 15)) - 5f, Mathf.Abs(Circ(x, y, 98, 86, 15)) - 5f);
        handles = Mathf.Max(handles, 64f - Mathf.Abs(x - 64f) - 30f > 0 ? 1f : -1f);
        float stem = Box(x, y, 64, 38, 8, 12, 2);
        float b = Box(x, y, 64, 20, 30, 8, 4);
        return Mathf.Min(Mathf.Min(cup, handles), Mathf.Min(stem, b));
    }, (u, v) => Color.Lerp(new Color(0.95f, 0.6f, 0.12f), new Color(1f, 0.93f, 0.55f), Mathf.Clamp01((v - 0.15f) * 1.3f + (0.5f - Mathf.Abs(u - 0.42f)) * 0.4f)));

    /// <summary>A four-point sparkle.</summary>
    public static Sprite Sparkle => sparkle != null ? sparkle : sparkle = Draw(64, (x, y) =>
    {
        float dx = Mathf.Abs(x - 64f) / 60f, dy = Mathf.Abs(y - 64f) / 60f;
        return (Mathf.Sqrt(dx) + Mathf.Sqrt(dy) - 1f) * 40f;
    });

    /// <summary>A soft round glow.</summary>
    public static Sprite Glow => glow != null ? glow : glow = Draw(64, (x, y) => -1f, (u, v) =>
    {
        float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
        return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), 2f));
    });

    /// <summary>The menu's challenges icon: a checklist card with a check.</summary>
    public static Sprite Scroll => scroll != null ? scroll : scroll = Draw(128, (x, y) =>
    {
        float card = Mathf.Abs(Box(x, y, 64, 64, 38, 48, 12)) - 6f;
        float l1 = Seg(x, y, 50, 82, 80, 82, 5), l2 = Seg(x, y, 50, 62, 80, 62, 5);
        float tick = Mathf.Min(Seg(x, y, 44, 40, 56, 30, 6), Seg(x, y, 56, 30, 84, 54, 6));
        return Mathf.Min(card, Mathf.Min(Mathf.Min(l1, l2), tick));
    });
}

/// <summary>Bends a TextMeshPro line round an arc (radius &gt; 0: an arch over a centre below the text).</summary>
[RequireComponent(typeof(TextMeshProUGUI))]
public class CurvedTMP : MonoBehaviour
{
    public float radius = 520f;
    TextMeshProUGUI t;

    void OnEnable()
    {
        t = GetComponent<TextMeshProUGUI>();
        t.OnPreRenderText += Bend;
        t.SetVerticesDirty();
    }

    void OnDisable() { if (t != null) t.OnPreRenderText -= Bend; }

    void Bend(TMP_TextInfo info)
    {
        if (Mathf.Abs(radius) < 1f) return;
        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo ch = info.characterInfo[i];
            if (!ch.isVisible) continue;
            Vector3[] v = info.meshInfo[ch.materialReferenceIndex].vertices;
            int vi = ch.vertexIndex;
            float midX = (v[vi].x + v[vi + 2].x) * 0.5f;
            Vector3 pivot = new Vector3(midX, ch.baseLine, 0f);
            float a = midX / radius;
            float s = Mathf.Sin(a), c = Mathf.Cos(a);
            Vector3 np = new Vector3(radius * s, ch.baseLine + radius * c - radius, 0f);
            for (int j = 0; j < 4; j++)
            {
                Vector3 o = v[vi + j] - pivot;
                v[vi + j] = np + new Vector3(o.x * c + o.y * s, -o.x * s + o.y * c, o.z);
            }
        }
    }
}

/// <summary>
/// The challenges popup (menu and game scene): a dimmed backdrop and a tall sheet -
///   header    CHALLENGES, "SET n - k of 5 done", the wallet (diamonds, coins) counting up as rewards land, close.
///   pips      five segments, gold when done.
///   list      scrollable: the set bonus card (all five: +200 diamonds +10,000 coins), then the five cards - status circle,
///             difficulty + mode tag, the title (struck through once done), a progress bar, a short hint, the reward.
///   unlock    every completion the popup has not shown yet plays in turn: scroll to it, the card punches and flashes,
///             the circle pops into a check, a strike sweeps each line of the title, sparks, and the reward flies to
///             the wallet. A finished set then plays its bonus (trophy, confetti, the bonus flying in) and the next set
///             slides in. Rewards were paid when earned; this only shows them.
/// Runs on unscaled time. ChallengesPopup.IsOpen tells game-scene taps to stay away.
/// </summary>
public class ChallengesPopup : MonoBehaviour
{
    public static bool IsOpen => current != null;
    static ChallengesPopup current;

    TMP_FontAsset fTitle, fBody;
    System.Action onClosed;

    RectTransform safe, sheet, content, viewport, fx, gemPill, coinPill;
    Image backdrop;
    CanvasGroup sheetGroup;
    ScrollRect scroll;
    TextMeshProUGUI subText, gemText, coinText, titleText;
    readonly List<Image> pips = new List<Image>();
    Card bonus;
    readonly List<Card> cards = new List<Card>();
    float shownGems, shownCoins, gemPunch, coinPunch;
    int targetGems, targetCoins;
    bool closing, animating;
    float openT;
    List<ChallengeState> showing;
    int showingSet;
    bool showingFinished;

    const float SheetW = 980f, CardW = 900f, Gap = 18f, CardH = 150f;
    System.Action<ChallengeState> goAction;
    ChallengeState pendingGo;

    class Card
    {
        public ChallengeState c;
        public bool isBonus;
        public RectTransform rt, statusRt, checkRt, rewardRt, gemRt, coinRt, barFill, inner, goRt;
        public Image bg, status, statusRing, check, flash, glow;
        public TextMeshProUGUI title, tag, prog, hint, num, earned, gemNum, coinNum;
        public readonly List<RectTransform> strikes = new List<RectTransform>();
        public readonly List<float> strikeW = new List<float>();
        public float height, y, barW;
        public CanvasGroup group;
    }

    /// <summary>go: optional - a GO button on each open challenge closes the popup and calls it (the menu starts the right
    /// level or mode).</summary>
    public static ChallengesPopup Open(TMP_FontAsset title, TMP_FontAsset body, System.Action closed = null, System.Action<ChallengeState> go = null)
    {
        if (current != null) return current;
        var obj = new GameObject("ChallengesPopup", typeof(RectTransform));
        var p = obj.AddComponent<ChallengesPopup>();
        p.fTitle = title; p.fBody = body != null ? body : title; p.onClosed = closed; p.goAction = go;
        current = p;
        p.Build();
        return p;
    }

    void OnDestroy() { if (current == this) current = null; }

    // ------------------------------------------------------------------ build

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        if (FindFirstObjectByType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        backdrop = ChUI.Img(transform, "Backdrop", null, new Color(0.01f, 0.015f, 0.05f, 0f));
        MainMenuController.Stretch(backdrop.rectTransform);
        backdrop.raycastTarget = true;
        backdrop.gameObject.AddComponent<Button>().onClick.AddListener(Close);
        backdrop.GetComponent<Button>().transition = Selectable.Transition.None;

        safe = ChUI.Rect(transform, "Safe");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();

        // the canvas is not laid out yet: the safe height in reference pixels, as the scaler (match 0.5) will make it
        float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(Screen.width / 1080f, 2f), Mathf.Log(Screen.height / 1920f, 2f), 0.5f));
        float h = Mathf.Clamp(Screen.safeArea.height / Mathf.Max(0.01f, scale) - 110f, 900f, 1720f);
        maxSheetH = h;   // BuildList shrinks the sheet to its cards (no empty band at the bottom)
        sheet = ChUI.Pill(safe, "Sheet", ChUI.Ink, 100f, 56f).rectTransform;
        ChUI.Place(sheet, Vector2.zero, new Vector2(SheetW, h));
        sheet.GetComponent<Image>().raycastTarget = true;   // taps on the sheet do not close
        sheetGroup = sheet.gameObject.AddComponent<CanvasGroup>();

        BuildHeader();

        // scroll list
        viewport = ChUI.Rect(sheet, "Viewport");
        viewport.anchorMin = new Vector2(0f, 0f); viewport.anchorMax = new Vector2(1f, 1f);
        viewport.offsetMin = new Vector2(0f, 30f); viewport.offsetMax = new Vector2(0f, -300f);
        viewport.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 24);
        var hit = viewport.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
        content = ChUI.Rect(viewport, "Content");
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero; content.sizeDelta = new Vector2(0f, 1000f);
        scroll = sheet.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport; scroll.content = content;
        scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic; scroll.elasticity = 0.12f;
        scroll.scrollSensitivity = 30f; scroll.decelerationRate = 0.12f;

        fx = ChUI.Rect(sheet, "Fx");
        MainMenuController.Stretch(fx);

        // what to show first: a finished set that has not played its ending yet
        var s = ChallengeSystem.Save;
        showingFinished = s.finished.Count > 0 && s.bonusPendingPopup;
        if (!showingFinished && s.finished.Count > 0) ChallengeSystem.ClearFinished();
        showing = showingFinished ? s.finished : s.active;
        showingSet = showingFinished ? s.finishedSetNumber : ChallengeSystem.SetNumber;

        ChallengeSystem.PendingPopupRewards(out int pd, out int pc);
        targetGems = SaveSystem.Diamonds; targetCoins = SaveSystem.Coins;
        // the rewards were banked when earned: wallet minus them is where the count-up starts - never below 0 (diamonds
        // spent since, on a revive or in the shop, made it start at "-10")
        shownGems = Mathf.Max(0, targetGems - pd); shownCoins = Mathf.Max(0, targetCoins - pc);
        UpdateWallet(true);

        BuildList(showing, showingFinished && s.bonusPendingPopup ? false : AllDone(showing));
        RefreshHeader(showing, showingSet);
        StartCoroutine(Run());
    }

    void BuildHeader()
    {
        titleText = ChUI.Text(sheet, "Title", fTitle, 72f, Color.white, TextAlignmentOptions.Left);
        ChUI.Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(56f, -48f), new Vector2(600f, 90f), new Vector2(0f, 1f));
        titleText.text = "CHALLENGES";
        titleText.characterSpacing = 2f;
        subText = ChUI.Text(sheet, "Sub", fBody, 30f, new Color(1f, 1f, 1f, 0.88f), TextAlignmentOptions.Left);
        ChUI.Place(subText.rectTransform, new Vector2(0f, 1f), new Vector2(60f, -140f), new Vector2(560f, 40f), new Vector2(0f, 1f));
        subText.characterSpacing = 6f;

        // close
        Image close = ChUI.Img(sheet, "Close", MenuIcons.Round, ChUI.Track);
        ChUI.Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -44f), new Vector2(96f, 96f), new Vector2(1f, 1f));
        ChUI.Button(close, Close);
        var x = ChUI.Img(close.rectTransform, "X", ChallengeIcons.Cross, Color.white);
        ChUI.Place(x.rectTransform, Vector2.zero, new Vector2(54f, 54f));

        // wallet: diamonds then coins, right aligned on the sub line
        coinPill = WalletPill("Coins", MenuIcons.Coin, ChUI.Gold, out coinText);
        ChUI.Place(coinPill, new Vector2(1f, 1f), new Vector2(-40f, -168f), new Vector2(200f, 64f), new Vector2(1f, 1f));
        gemPill = WalletPill("Gems", ChUI.Gem, ChUI.Cyan, out gemText);
        ChUI.Place(gemPill, new Vector2(1f, 1f), new Vector2(-260f, -168f), new Vector2(160f, 64f), new Vector2(1f, 1f));

        // five pips
        for (int i = 0; i < ChallengeSystem.SetSize; i++)
        {
            float w = (SheetW - 112f - 4 * 12f) / 5f;
            var p = ChUI.Pill(sheet, "Pip" + i, ChUI.Track, 14f);
            ChUI.Place(p.rectTransform, new Vector2(0f, 1f), new Vector2(56f + i * (w + 12f), -258f), new Vector2(w, 14f), new Vector2(0f, 0.5f));
            pips.Add(p);
        }
    }

    RectTransform WalletPill(string name, Sprite icon, Color c, out TextMeshProUGUI t)
    {
        var p = ChUI.Pill(sheet, name, ChUI.Chip, 64f).rectTransform;
        var i = ChUI.Img(p, "Icon", icon, Color.white);
        i.preserveAspect = true;
        ChUI.Place(i.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(48f, 48f), new Vector2(0f, 0.5f));
        t = ChUI.Text(p, "Count", fTitle, 34f, c, TextAlignmentOptions.Left);
        ChUI.Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(66f, 2f), new Vector2(240f, 60f), new Vector2(0f, 0.5f));
        return p;
    }

    void UpdateWallet(bool snap)
    {
        gemText.SetText(ChUI.N(Mathf.RoundToInt(shownGems)));
        coinText.SetText(ChUI.N(Mathf.RoundToInt(shownCoins)));
        gemText.ForceMeshUpdate(); coinText.ForceMeshUpdate();
        coinPill.sizeDelta = new Vector2(66f + coinText.preferredWidth + 24f, 64f);
        gemPill.sizeDelta = new Vector2(66f + gemText.preferredWidth + 24f, 64f);
        gemPill.anchoredPosition = new Vector2(-40f - coinPill.sizeDelta.x - 14f, -168f);
        float gp = 1f + 0.18f * Mathf.Sin(Mathf.Clamp01(gemPunch) * Mathf.PI), cp = 1f + 0.18f * Mathf.Sin(Mathf.Clamp01(coinPunch) * Mathf.PI);
        gemPill.localScale = new Vector3(gp, gp, 1f); coinPill.localScale = new Vector3(cp, cp, 1f);
    }

    static bool AllDone(List<ChallengeState> l) { foreach (var c in l) if (!c.done) return false; return l.Count > 0; }

    void RefreshHeader(List<ChallengeState> l, int set)
    {
        int done = 0;
        for (int i = 0; i < l.Count; i++) if (l[i].done && (l[i].seenPopup || !animating)) done++;
        subText.SetText("SET {0}   ·   {1} OF {2} DONE", set, CountShownDone(l), l.Count);
        for (int i = 0; i < pips.Count; i++) pips[i].color = i < CountShownDone(l) ? ChUI.Gold : ChUI.Track;
    }

    int CountShownDone(List<ChallengeState> l) { int n = 0; foreach (var c in l) if (c.done && c.seenPopup) n++; return n; }

    void ClearList()
    {
        if (bonus != null) Destroy(bonus.rt.gameObject);
        foreach (var c in cards) Destroy(c.rt.gameObject);
        cards.Clear();
        bonus = null;
    }

    void BuildList(List<ChallengeState> l, bool bonusDone)
    {
        ClearList();
        float y = -10f;
        bonus = BuildBonusCard(l, bonusDone);
        bonus.y = y; bonus.rt.anchoredPosition = new Vector2(0f, y);
        y -= bonus.height + Gap;
        for (int i = 0; i < l.Count; i++)
        {
            Card c = BuildCard(l[i], i);
            c.y = y; c.rt.anchoredPosition = new Vector2(0f, y);
            y -= c.height + Gap;
            cards.Add(c);
        }
        content.sizeDelta = new Vector2(0f, -y + 20f);
        content.anchoredPosition = Vector2.zero;
        sheet.sizeDelta = new Vector2(SheetW, Mathf.Clamp(330f + (-y + 20f), 900f, maxSheetH));
    }
    float maxSheetH = 1720f;

    Card NewCardShell(string name, float height, Color fill)
    {
        var c = new Card();
        c.rt = ChUI.Rect(content, name);
        ChUI.Place(c.rt, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(CardW, height), new Vector2(0.5f, 1f));
        c.group = c.rt.gameObject.AddComponent<CanvasGroup>();
        c.inner = ChUI.Rect(c.rt, "Inner");
        MainMenuController.Stretch(c.inner);
        c.glow = ChUI.Img(c.inner, "Glow", ChallengeIcons.Glow, new Color(1f, 1f, 1f, 0f));
        MainMenuController.Stretch(c.glow.rectTransform);
        c.glow.rectTransform.offsetMin = new Vector2(-70f, -70f); c.glow.rectTransform.offsetMax = new Vector2(70f, 70f);
        c.bg = ChUI.Pill(c.inner, "Bg", fill, 80f, 36f);
        MainMenuController.Stretch(c.bg.rectTransform);
        c.height = height;
        return c;
    }

    // One line per challenge (the 12-04 simpler card): status disc, the title, a bar with "2/3" beside it, the reward,
    // and GO (straight to where it can be done) while it is open and the menu offers a way there.
    Card BuildCard(ChallengeState st, int index)
    {
        Color tc = ChUI.Tier[Mathf.Clamp(st.tier, 0, 2)];
        const float height = CardH;
        Card c = NewCardShell("Card" + index, height, ChUI.CardFill);
        c.c = st;
        var accent = ChUI.Pill(c.inner, "Accent", tc, 10f);
        accent.rectTransform.anchorMin = new Vector2(0f, 0f); accent.rectTransform.anchorMax = new Vector2(0f, 1f);
        accent.rectTransform.pivot = new Vector2(0f, 0.5f);
        accent.rectTransform.offsetMin = new Vector2(14f, 30f); accent.rectTransform.offsetMax = new Vector2(24f, -30f);

        // status circle: the number, a green check once done
        c.statusRt = ChUI.Rect(c.inner, "Status");
        ChUI.Place(c.statusRt, new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(84f, 84f), new Vector2(0.5f, 0.5f));
        c.status = ChUI.Img(c.statusRt, "Fill", MenuIcons.Round, new Color(tc.r, tc.g, tc.b, 0.16f));
        MainMenuController.Stretch(c.status.rectTransform);
        c.statusRing = ChUI.Img(c.statusRt, "Ring", MenuIcons.Ring, new Color(tc.r, tc.g, tc.b, 0.9f));
        MainMenuController.Stretch(c.statusRing.rectTransform);
        c.num = ChUI.Text(c.statusRt, "Num", fTitle, 40f, tc);
        MainMenuController.Stretch(c.num.rectTransform);
        c.num.rectTransform.offsetMin = new Vector2(0f, 2f);
        c.num.text = (index + 1).ToString();
        c.checkRt = ChUI.Rect(c.statusRt, "CheckRoot");
        MainMenuController.Stretch(c.checkRt);
        var checkBg = ChUI.Img(c.checkRt, "Bg", MenuIcons.Round, ChUI.Green);
        MainMenuController.Stretch(checkBg.rectTransform);
        c.check = ChUI.Img(c.checkRt, "Check", ChallengeIcons.Check, Color.white);
        ChUI.Place(c.check.rectTransform, Vector2.zero, new Vector2(58f, 58f));
        c.checkRt.gameObject.SetActive(false);

        bool go = goAction != null && !st.done;
        float goW = go ? 120f : 0f;
        const float tx = 142f, rewardW = 150f;
        float textW = CardW - tx - rewardW - goW - 40f;

        c.title = ChUI.Text(c.inner, "Title", fTitle, 34f, Color.white, TextAlignmentOptions.Left);
        c.title.enableAutoSizing = true; c.title.fontSizeMin = 24f; c.title.fontSizeMax = 34f;
        ChUI.Place(c.title.rectTransform, new Vector2(0f, 1f), new Vector2(tx, -50f), new Vector2(textW, 48f), new Vector2(0f, 0.5f));
        c.title.text = ChallengeSystem.Title(st);

        const float by = -106f;
        c.prog = ChUI.Text(c.inner, "Prog", fBody, 26f, new Color(1f, 1f, 1f, 0.95f), TextAlignmentOptions.Right);
        c.prog.text = ChallengeSystem.ProgressText(st);
        c.prog.ForceMeshUpdate();
        float progW = Mathf.Clamp(c.prog.preferredWidth + 6f, 70f, 170f);
        c.barW = Mathf.Max(120f, textW - progW - 18f);
        var barBg = ChUI.Pill(c.inner, "Bar", ChUI.Track, 16f);
        ChUI.Place(barBg.rectTransform, new Vector2(0f, 1f), new Vector2(tx, by), new Vector2(c.barW, 16f), new Vector2(0f, 0.5f));
        var fill = ChUI.Pill(barBg.rectTransform, "Fill", tc, 16f);
        c.barFill = fill.rectTransform;
        ChUI.Place(c.barFill, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Mathf.Max(16f, c.barW * ChallengeSystem.Progress01(st)), 16f), new Vector2(0f, 0.5f));
        fill.enabled = ChallengeSystem.Progress01(st) > 0f;
        ChUI.Place(c.prog.rectTransform, new Vector2(0f, 1f), new Vector2(tx + textW, by), new Vector2(progW, 34f), new Vector2(1f, 0.5f));

        BuildReward(c, st.rewardDiamonds, st.rewardCoins, height, 38f, goW);

        if (go)
        {
            var g = ChUI.Pill(c.inner, "Go", ChUI.Gold, 72f);
            c.goRt = g.rectTransform;
            ChUI.Place(c.goRt, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(104f, 72f), new Vector2(1f, 0.5f));
            var gl = ChUI.Text(c.goRt, "Label", fTitle, 32f, ChUI.Ink);
            MainMenuController.Stretch(gl.rectTransform);
            gl.rectTransform.offsetMin = new Vector2(0f, 2f);
            gl.text = "GO";
            gl.characterSpacing = 4f;
            ChallengeState target = st;
            ChUI.Button(g, () => Go(target));
        }

        ApplyDone(c, st.done && (st.seenPopup || !NeedsUnlock(st)));
        return c;
    }

    bool NeedsUnlock(ChallengeState st) => st.done && !st.seenPopup;

    void Go(ChallengeState st)
    {
        if (closing || animating) return;
        pendingGo = st;
        Close();
    }

    void BuildReward(Card c, int gems, int coins, float height, float gemSize, float rightPad = 0f)
    {
        c.rewardRt = ChUI.Rect(c.inner, "Reward");
        ChUI.Place(c.rewardRt, new Vector2(1f, 0.5f), new Vector2(-28f - rightPad, 0f), new Vector2(170f, 120f), new Vector2(1f, 0.5f));
        c.earned = ChUI.Text(c.rewardRt, "Earned", fBody, 20f, ChUI.Green, TextAlignmentOptions.Right);
        ChUI.Place(c.earned.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(170f, 30f), new Vector2(1f, 0.5f));
        c.earned.text = "EARNED";
        c.earned.characterSpacing = 8f;
        c.earned.fontStyle = FontStyles.Bold;
        c.earned.gameObject.SetActive(false);

        c.gemNum = ChUI.Text(c.rewardRt, "GemNum", fTitle, 34f, ChUI.Cyan, TextAlignmentOptions.Right);
        ChUI.Place(c.gemNum.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, 22f), new Vector2(130f, 44f), new Vector2(1f, 0.5f));
        c.gemNum.text = "+" + ChUI.N(gems);
        c.gemNum.ForceMeshUpdate();
        var gi = ChUI.Img(c.rewardRt, "Gem", ChUI.Gem, Color.white);
        gi.preserveAspect = true;
        c.gemRt = gi.rectTransform;
        ChUI.Place(c.gemRt, new Vector2(1f, 0.5f), new Vector2(-c.gemNum.preferredWidth - 8f, 23f), new Vector2(gemSize, gemSize), new Vector2(1f, 0.5f));

        // a coins-only reward (the door challenges, ChallengeSystem.PaysDiamonds): no "+0" diamonds, the coins centred
        bool noGems = gems <= 0;
        if (noGems) { c.gemNum.gameObject.SetActive(false); gi.gameObject.SetActive(false); }
        float coinY = noGems ? 0f : -22f;
        c.coinNum = ChUI.Text(c.rewardRt, "CoinNum", fTitle, noGems ? 34f : 28f, ChUI.Gold, TextAlignmentOptions.Right);
        ChUI.Place(c.coinNum.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, coinY), new Vector2(150f, 40f), new Vector2(1f, 0.5f));
        c.coinNum.text = "+" + ChUI.N(coins);
        c.coinNum.ForceMeshUpdate();
        var ci = ChUI.Img(c.rewardRt, "Coin", MenuIcons.Coin, Color.white);
        c.coinRt = ci.rectTransform;
        ChUI.Place(c.coinRt, new Vector2(1f, 0.5f), new Vector2(-c.coinNum.preferredWidth - 8f, coinY), new Vector2(gemSize * 0.82f, gemSize * 0.82f), new Vector2(1f, 0.5f));
    }

    Card BuildBonusCard(List<ChallengeState> l, bool done)
    {
        const float h = 132f;
        Card c = NewCardShell("Bonus", h, new Color(0.16f, 0.12f, 0.04f, 1f));
        c.isBonus = true;
        var border = ChUI.Pill(c.inner, "Border", new Color(ChUI.Gold.r, ChUI.Gold.g, ChUI.Gold.b, 0.85f), 80f, 39f);
        MainMenuController.Stretch(border.rectTransform);
        border.rectTransform.offsetMin = new Vector2(-3f, -3f); border.rectTransform.offsetMax = new Vector2(3f, 3f);
        border.transform.SetSiblingIndex(c.bg.transform.GetSiblingIndex());

        c.statusRt = ChUI.Rect(c.inner, "Trophy");
        ChUI.Place(c.statusRt, new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(84f, 84f), new Vector2(0.5f, 0.5f));
        var tg = ChUI.Img(c.statusRt, "Glow", ChallengeIcons.Glow, new Color(1f, 0.75f, 0.2f, 0.4f));
        ChUI.Place(tg.rectTransform, Vector2.zero, new Vector2(160f, 160f));
        c.status = ChUI.Img(c.statusRt, "Icon", ChallengeIcons.Trophy, Color.white);
        MainMenuController.Stretch(c.status.rectTransform);

        c.title = ChUI.Text(c.inner, "Title", fTitle, 34f, Color.white, TextAlignmentOptions.Left);
        ChUI.Place(c.title.rectTransform, new Vector2(0f, 0.5f), new Vector2(142f, 18f), new Vector2(480f, 46f), new Vector2(0f, 0.5f));
        c.title.text = "ALL 5 DONE";
        c.title.characterSpacing = 2f;
        c.prog = ChUI.Text(c.inner, "Prog", fBody, 25f, new Color(1f, 0.93f, 0.75f, 0.9f), TextAlignmentOptions.Left);
        ChUI.Place(c.prog.rectTransform, new Vector2(0f, 0.5f), new Vector2(142f, -24f), new Vector2(480f, 34f), new Vector2(0f, 0.5f));
        c.prog.text = "Bonus, then a new set";
        c.tag = c.prog;

        BuildReward(c, ChallengeSystem.BonusDiamonds, ChallengeSystem.BonusCoins, h, 44f);
        if (done) { c.gemNum.alpha = c.coinNum.alpha = 0.5f; }   // paid: the reward dims (no label over it)
        return c;
    }

    // The finished look: green circle with a check, the title struck through and dimmed, rewards marked earned.
    void ApplyDone(Card c, bool done)
    {
        if (c.isBonus) return;
        c.checkRt.gameObject.SetActive(done);
        c.num.gameObject.SetActive(!done);
        c.statusRing.enabled = !done;
        c.status.enabled = !done;
        c.bg.color = done ? ChUI.CardDone : ChUI.CardFill;
        c.title.color = done ? new Color(1f, 1f, 1f, 0.62f) : Color.white;
        c.earned.gameObject.SetActive(false);   // the check, the green bar and DONE say it (EARNED sat on the reward)
        c.gemNum.alpha = c.coinNum.alpha = done ? 0.5f : 1f;
        c.gemRt.GetComponent<Image>().color = c.coinRt.GetComponent<Image>().color = new Color(1f, 1f, 1f, done ? 0.5f : 1f);
        if (c.hint != null) c.hint.gameObject.SetActive(!done);
        if (c.goRt != null) c.goRt.gameObject.SetActive(!done);
        if (c.rewardRt != null && done && c.goRt != null) c.rewardRt.anchoredPosition = new Vector2(-28f, 0f);
        c.prog.color = done ? ChUI.Green : new Color(1f, 1f, 1f, 0.95f);
        if (done) c.prog.text = "DONE";
        BuildStrikes(c, done ? 1f : 0f);
    }

    // One strike line per line of the title, at x-height.
    void BuildStrikes(Card c, float amount)
    {
        if (c.strikes.Count == 0)
        {
            c.title.ForceMeshUpdate();
            TMP_TextInfo info = c.title.textInfo;
            for (int i = 0; i < info.lineCount; i++)
            {
                TMP_LineInfo li = info.lineInfo[i];
                if (li.characterCount == 0) continue;
                float x0 = info.characterInfo[li.firstVisibleCharacterIndex].bottomLeft.x;
                float x1 = info.characterInfo[li.lastVisibleCharacterIndex].topRight.x;
                float y = li.baseline + (li.ascender - li.baseline) * 0.36f;
                var s = ChUI.Pill(c.title.rectTransform, "Strike" + i, new Color(1f, 1f, 1f, 0.9f), 5f);
                RectTransform rt = s.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(c.title.rectTransform.pivot.x, c.title.rectTransform.pivot.y);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(x0 - 6f, y);
                c.strikes.Add(rt);
                c.strikeW.Add(x1 - x0 + 12f);
            }
        }
        SetStrike(c, amount);
    }

    // amount 0..1 sweeps across all lines in turn
    void SetStrike(Card c, float amount)
    {
        int n = c.strikes.Count;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Clamp01(amount * n - i);
            c.strikes[i].sizeDelta = new Vector2(c.strikeW[i] * a, 5f);
            c.strikes[i].gameObject.SetActive(a > 0f);
        }
    }

    // ------------------------------------------------------------------ animation

    IEnumerator Run()
    {
        // open: backdrop, sheet pop, cards rise in
        float t = 0f;
        var all = new List<Card> { bonus }; all.AddRange(cards);
        while (t < 0.55f)
        {
            t += Time.unscaledDeltaTime;
            OpenFrame(t, all);
            yield return null;
        }
        OpenFrame(1f, all);

        // unlocks
        animating = true;
        var queue = new List<Card>();
        foreach (var c in cards) if (NeedsUnlock(c.c)) queue.Add(c);
        queue.Sort((a, b) => a.c.doneOrder.CompareTo(b.c.doneOrder));
        foreach (var c in queue)
        {
            if (closing) yield break;
            yield return Unlock(c);
        }

        if (showingFinished && !closing)
        {
            yield return BonusUnlock();
            if (closing) yield break;
            yield return NextSet();
        }
        animating = false;
        RefreshHeader(showing, showingSet);
    }

    void OpenFrame(float t, List<Card> all)
    {
        float k = ChUI.EaseOut(t / 0.3f);
        backdrop.color = new Color(0.01f, 0.015f, 0.05f, 0.92f * k);
        float s = Mathf.LerpUnclamped(0.88f, 1f, ChUI.Back(t / 0.42f));
        sheet.localScale = new Vector3(s, s, 1f);
        sheetGroup.alpha = k;
        for (int i = 0; i < all.Count; i++)
        {
            float e = ChUI.EaseOut((t - 0.08f - i * 0.05f) / 0.35f);
            all[i].group.alpha = e;
            all[i].rt.anchoredPosition = new Vector2(0f, all[i].y - 60f * (1f - e));
        }
    }

    IEnumerator ScrollTo(Card c)
    {
        float viewH = viewport.rect.height, contentH = content.sizeDelta.y;
        if (contentH <= viewH) yield break;
        float want = Mathf.Clamp(-c.y - (viewH - c.height) * 0.5f, 0f, contentH - viewH);
        float from = content.anchoredPosition.y, t = 0f;
        scroll.velocity = Vector2.zero;
        while (t < 0.35f && Mathf.Abs(from - want) > 2f)
        {
            t += Time.unscaledDeltaTime;
            content.anchoredPosition = new Vector2(0f, Mathf.Lerp(from, want, ChUI.EaseInOut(t / 0.35f)));
            yield return null;
        }
    }

    IEnumerator Unlock(Card c)
    {
        yield return ScrollTo(c);
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Challenge);
        Color tc = ChUI.Tier[Mathf.Clamp(c.c.tier, 0, 2)];
        // flash + punch, the check pops, the strike sweeps
        c.checkRt.gameObject.SetActive(true);
        c.checkRt.localScale = Vector3.zero;
        Sparks(c.statusRt, 14, ChUI.Green, 170f);
        float t = 0f;
        bool flew = false;
        while (t < 1.0f)
        {
            t += Time.unscaledDeltaTime;
            float p = 1f + 0.07f * Mathf.Sin(Mathf.Clamp01(t / 0.28f) * Mathf.PI);
            c.inner.localScale = new Vector3(p, p, 1f);
            c.glow.color = new Color(ChUI.Green.r, ChUI.Green.g, ChUI.Green.b, 0.55f * (1f - ChUI.EaseOut(t / 0.7f)));
            float cs = ChUI.Back(t / 0.32f);
            c.checkRt.localScale = new Vector3(cs, cs, 1f);
            c.num.alpha = 1f - Mathf.Clamp01(t / 0.15f);
            c.statusRing.color = new Color(tc.r, tc.g, tc.b, 0.9f * (1f - Mathf.Clamp01(t / 0.2f)));
            if (t > 0.2f) { if (c.strikes.Count == 0) BuildStrikes(c, 0f); SetStrike(c, ChUI.EaseInOut((t - 0.2f) / 0.4f)); }
            c.title.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0.5f, Mathf.Clamp01((t - 0.3f) / 0.4f)));
            if (!flew && t > 0.35f)
            {
                flew = true;
                if (c.c.rewardDiamonds > 0) Fly(c.gemRt, ChUI.Gem, gemPill, 6, c.c.rewardDiamonds, true);
                Fly(c.coinRt, MenuIcons.Coin, coinPill, 7, c.c.rewardCoins, false);
                if (c.c.rewardDiamonds > 0) FloatText(c.rewardRt, "+" + ChUI.N(c.c.rewardDiamonds), ChUI.Cyan);
                else FloatText(c.rewardRt, "+" + ChUI.N(c.c.rewardCoins), ChUI.Gold);
            }
            yield return null;
        }
        c.inner.localScale = Vector3.one;
        ChallengeSystem.MarkSeenPopup(c.c);
        ApplyDone(c, true);
        RefreshHeader(showing, showingSet);
        PunchPip(CountShownDone(showing) - 1);
        yield return Wait(0.25f);
    }

    IEnumerator BonusUnlock()
    {
        yield return ScrollTo(bonus);
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Unlock);   // a whole set done: the big one
        // a banner over the sheet
        var banner = ChUI.Text(fx, "AllDone", fTitle, 96f, ChUI.Gold);
        ChUI.Place(banner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(900f, 140f), new Vector2(0.5f, 0.5f));
        banner.text = "SET COMPLETE!";
        banner.characterSpacing = 2f;
        var bannerSub = ChUI.Text(fx, "AllDoneSub", fBody, 34f, Color.white);
        ChUI.Place(bannerSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(900f, 50f), new Vector2(0.5f, 0.5f));
        bannerSub.text = "+" + ChUI.N(ChallengeSystem.BonusDiamonds) + " diamonds   +" + ChUI.N(ChallengeSystem.BonusCoins) + " coins";
        var dim = ChUI.Pill(fx, "Dim", new Color(0f, 0f, 0f, 0f), 100f, 56f);
        MainMenuController.Stretch(dim.rectTransform);
        dim.transform.SetAsFirstSibling();
        Confetti(70);
        float t = 0f; bool flew = false;
        while (t < 2.1f)
        {
            t += Time.unscaledDeltaTime;
            float s = ChUI.Back(t / 0.45f);
            banner.rectTransform.localScale = new Vector3(s, s, 1f);
            banner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 5f) * 2.5f * (1f - Mathf.Clamp01(t / 1.6f)));
            float fade = 1f - Mathf.Clamp01((t - 1.7f) / 0.4f);
            banner.alpha = Mathf.Clamp01(t / 0.15f) * fade;
            bannerSub.alpha = Mathf.Clamp01((t - 0.3f) / 0.3f) * fade;
            dim.color = new Color(0f, 0f, 0f, 0.5f * Mathf.Clamp01(t / 0.25f) * fade);
            float ts = 1f + 0.25f * Mathf.Sin(Mathf.Clamp01(t / 0.6f) * Mathf.PI);
            bonus.statusRt.localScale = new Vector3(ts, ts, 1f);
            bonus.statusRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 9f) * 10f * (1f - Mathf.Clamp01(t / 1f)));
            bonus.glow.color = new Color(1f, 0.8f, 0.3f, 0.6f * (0.5f + 0.5f * Mathf.Sin(t * 6f)) * fade);
            if (!flew && t > 0.5f)
            {
                flew = true;
                Fly(bonus.gemRt, ChUI.Gem, gemPill, 12, ChallengeSystem.BonusDiamonds, true);
                Fly(bonus.coinRt, MenuIcons.Coin, coinPill, 14, ChallengeSystem.BonusCoins, false);
                MenuFeedback.Medium();
            }
            yield return null;
        }
        Destroy(banner.gameObject); Destroy(bannerSub.gameObject); Destroy(dim.gameObject);
        bonus.earned.gameObject.SetActive(true);
        bonus.glow.color = new Color(1f, 1f, 1f, 0f);
        yield return Wait(0.3f);
    }

    IEnumerator NextSet()
    {
        // old cards out to the left, staggered
        var old = new List<Card> { bonus }; old.AddRange(cards);
        float t = 0f;
        while (t < 0.6f)
        {
            t += Time.unscaledDeltaTime;
            for (int i = 0; i < old.Count; i++)
            {
                float e = ChUI.EaseInOut((t - i * 0.05f) / 0.35f);
                old[i].rt.anchoredPosition = new Vector2(-1100f * e, old[i].y);
                old[i].group.alpha = 1f - e;
            }
            yield return null;
        }
        ChallengeSystem.ClearFinished();
        showingFinished = false;
        showing = ChallengeSystem.Active;
        showingSet = ChallengeSystem.SetNumber;
        BuildList(showing, false);
        RefreshHeader(showing, showingSet);

        var label = ChUI.Text(fx, "New", fTitle, 64f, Color.white);
        ChUI.Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(900f, 100f), new Vector2(0.5f, 0.5f));
        label.text = "NEW CHALLENGES";
        var all = new List<Card> { bonus }; all.AddRange(cards);
        t = 0f;
        while (t < 1.3f)
        {
            t += Time.unscaledDeltaTime;
            for (int i = 0; i < all.Count; i++)
            {
                float e = ChUI.EaseOut((t - 0.1f - i * 0.07f) / 0.45f);
                all[i].rt.anchoredPosition = new Vector2(1100f * (1f - e), all[i].y);
                all[i].group.alpha = e;
            }
            float ls = ChUI.Back(t / 0.4f);
            label.rectTransform.localScale = new Vector3(ls, ls, 1f);
            label.alpha = Mathf.Clamp01(t / 0.15f) * (1f - Mathf.Clamp01((t - 0.9f) / 0.4f));
            yield return null;
        }
        Destroy(label.gameObject);
    }

    IEnumerator Wait(float s) { float t = 0f; while (t < s) { t += Time.unscaledDeltaTime; yield return null; } }

    void PunchPip(int i) { if (i >= 0 && i < pips.Count) StartCoroutine(PipPunch(pips[i].rectTransform)); }
    IEnumerator PipPunch(RectTransform r)
    {
        float t = 0f;
        while (t < 0.35f) { t += Time.unscaledDeltaTime; float s = 1f + 0.6f * Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI); r.localScale = new Vector3(1f, s, 1f); yield return null; }
        r.localScale = Vector3.one;
    }

    // ------------------------------------------------------------------ fx

    Vector2 FxPos(RectTransform r) => fx.InverseTransformPoint(r.TransformPoint(r.rect.center));

    // `count` icons arc from `from` to the wallet pill; each landing adds its share to the counter.
    void Fly(RectTransform from, Sprite icon, RectTransform to, int count, int value, bool gems)
    {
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
        Vector2 scatter = a + Random.insideUnitCircle * 90f + new Vector2(0f, 40f);
        float t = -delay;
        img.enabled = false;
        while (t < 0.75f)
        {
            t += Time.unscaledDeltaTime;
            if (t < 0f) { yield return null; continue; }
            img.enabled = true;
            Vector2 b = FxPos(to) + new Vector2(-to.rect.width * 0.5f + 34f, 0f);
            Vector2 p;
            if (t < 0.22f) p = Vector2.Lerp(a, scatter, ChUI.EaseOut(t / 0.22f));
            else
            {
                float k = ChUI.EaseInOut((t - 0.22f) / 0.53f);
                Vector2 mid = (scatter + b) * 0.5f + new Vector2(120f, 120f);
                p = Vector2.Lerp(Vector2.Lerp(scatter, mid, k), Vector2.Lerp(mid, b, k), k);
            }
            r.anchoredPosition = p;
            float s = t < 0.22f ? Mathf.Lerp(0.5f, 1.15f, t / 0.22f) : Mathf.Lerp(1.15f, 0.7f, (t - 0.22f) / 0.53f);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Destroy(img.gameObject);
        GameAudio.Play(Sfx.Reward, 1f, gems ? 1.1225f : 1f);   // each landing ticks (rate-limited in the bank)
        if (gems) { shownGems = Mathf.Min(targetGems, shownGems + share); gemPunch = 1f; }
        else { shownCoins = Mathf.Min(targetCoins, shownCoins + share); coinPunch = 1f; }
        UpdateWallet(false);
    }

    void Sparks(RectTransform at, int n, Color c, float dist)
    {
        Vector2 o = FxPos(at);
        for (int i = 0; i < n; i++)
        {
            float ang = (i / (float)n) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            Color col = i % 3 == 0 ? Color.white : (i % 3 == 1 ? c : ChUI.Gold);
            StartCoroutine(Particle(o, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist * Random.Range(0.6f, 1.2f), col, Random.Range(18f, 34f), 0.55f, 0f));
        }
    }

    void Confetti(int n)
    {
        Color[] cols = { ChUI.Gold, ChUI.Cyan, ChUI.Green, ChUI.Tier[2], Color.white };
        float H = sheet.rect.height;
        for (int i = 0; i < n; i++)
        {
            Vector2 o = new Vector2(Random.Range(-SheetW * 0.5f, SheetW * 0.5f), H * 0.5f + 40f);
            Vector2 v = new Vector2(Random.Range(-140f, 140f), -Random.Range(H * 0.6f, H * 1.05f));
            StartCoroutine(Particle(o, v, cols[i % cols.Length], Random.Range(20f, 38f), Random.Range(1.3f, 2f), Random.Range(0f, 0.5f)));
        }
    }

    IEnumerator Particle(Vector2 o, Vector2 travel, Color c, float size, float life, float delay)
    {
        var img = ChUI.Img(fx, "P", Random.value < 0.5f ? ChallengeIcons.Sparkle : MenuIcons.Spark, c);
        RectTransform r = img.rectTransform;
        ChUI.Place(r, o, new Vector2(size, size));
        img.enabled = false;
        float t = -delay, spin = Random.Range(-540f, 540f);
        while (t < life)
        {
            t += Time.unscaledDeltaTime;
            if (t < 0f) { yield return null; continue; }
            img.enabled = true;
            float k = t / life;
            r.anchoredPosition = o + travel * ChUI.EaseOut(k);
            r.localRotation = Quaternion.Euler(0f, 0f, spin * t);
            float s = k < 0.15f ? k / 0.15f : 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Destroy(img.gameObject);
    }

    void FloatText(RectTransform at, string s, Color c)
    {
        var t = ChUI.Text(fx, "Float", fTitle, 48f, c);
        ChUI.Place(t.rectTransform, FxPos(at), new Vector2(300f, 70f));
        t.text = s;
        StartCoroutine(FloatRoutine(t));
    }

    IEnumerator FloatRoutine(TextMeshProUGUI txt)
    {
        Vector2 o = txt.rectTransform.anchoredPosition;
        float t = 0f;
        while (t < 0.9f)
        {
            t += Time.unscaledDeltaTime;
            txt.rectTransform.anchoredPosition = o + new Vector2(0f, 110f * ChUI.EaseOut(t / 0.9f));
            float s = ChUI.Back(t / 0.25f);
            txt.rectTransform.localScale = new Vector3(s, s, 1f);
            txt.alpha = 1f - Mathf.Clamp01((t - 0.55f) / 0.35f);
            yield return null;
        }
        Destroy(txt.gameObject);
    }

    // ------------------------------------------------------------------ frame + close

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (gemPunch > 0f || coinPunch > 0f)
        {
            gemPunch = Mathf.MoveTowards(gemPunch, 0f, dt / 0.25f);
            coinPunch = Mathf.MoveTowards(coinPunch, 0f, dt / 0.25f);
            UpdateWallet(false);
        }
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    public void Close()
    {
        if (closing) return;
        openT = 0f;
        closing = true;
        // whatever was not shown yet counts as seen (it was paid when earned)
        var s = ChallengeSystem.Save;
        foreach (var c in s.active) if (c.done) ChallengeSystem.MarkSeenPopup(c);
        if (s.finished.Count > 0) ChallengeSystem.ClearFinished();
        ChallengeSystem.Commit();
        StopAllCoroutines();
        StartCoroutine(CloseRoutine());
    }

    IEnumerator CloseRoutine()
    {
        float t = 0f;
        float a0 = backdrop.color.a;
        while (t < 0.2f)
        {
            t += Time.unscaledDeltaTime;
            float k = ChUI.EaseInOut(t / 0.2f);
            backdrop.color = new Color(0.01f, 0.015f, 0.05f, a0 * (1f - k));
            sheetGroup.alpha = 1f - k;
            float s = Mathf.Lerp(1f, 0.92f, k);
            sheet.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        current = null;
        onClosed?.Invoke();
        if (pendingGo != null && goAction != null) goAction(pendingGo);
        Destroy(gameObject);
    }
}
