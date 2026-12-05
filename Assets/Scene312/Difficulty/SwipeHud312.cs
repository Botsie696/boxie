using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// SWIPE CONTROLS HUD (scene 3.12, added with Difficulty312; does nothing on tap controls).
///   first time   the first run on swipe controls shows a short card over the first 2 legs: "SWIPE TO MOVE" with two little
///                demos (a thumb dot sliding left / right = ROLL, up / down = FLIP). It fades once the runner is on its third
///                leg; a run that ends sooner shows it again next time. PlayerPrefs "swipe312.introDone".
///   every swipe  a chevron pops where the thumb is, pointing the way the swipe was read (two stacked for a flip), and slides
///                a little that way as it fades (~0.3 s) - research: "did my swipe register?" is the top swipe complaint, and
///                a misread direction is visible at once instead of a mystery death.
/// Pause screen / game over / tutorial: nothing shows. Pooled, no allocation per swipe.
/// </summary>
[DefaultExecutionOrder(950)]
public class SwipeHud312 : MonoBehaviour
{
    const string IntroKey = "swipe312.introDone";
    const int IntroLegs = 2;

    CubeRailRunner runner;
    DynamicPathGenerator gen;
    Canvas canvas;
    RectTransform root;
    Sprite chevron, dot;
    readonly System.Collections.Generic.List<Object> owned = new System.Collections.Generic.List<Object>();

    /// <summary>For tests: show the intro again on the next swipe run.</summary>
    public static void ResetIntro() { PlayerPrefs.DeleteKey(IntroKey); }

    void Start()
    {
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner = gen != null && gen.player != null ? gen.player : FindFirstObjectByType<CubeRailRunner>();
        if (runner == null) { enabled = false; return; }
        runner.SwipeFired += OnSwipe;
        introDone = PlayerPrefs.GetInt(IntroKey, 0) != 0;
        Build();
    }

    void OnDestroy()
    {
        if (runner != null) runner.SwipeFired -= OnSwipe;
        if (canvas != null) Destroy(canvas.gameObject);
        foreach (Object o in owned) if (o != null) Destroy(o);
    }

    bool Live => runner != null && runner.SwipeControls && !runner.pauseInput && !runner.IsGameOver && !TutorialManager.Running;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        TickIntro(dt);
        TickMarks(dt);
    }

    // ------------------------------------------------------------------ first-time card

    RectTransform card, rollDot, flipDot;
    CanvasGroup cardGroup;
    float cardAlpha, demoT;
    int legsSeen, lastSerial = int.MinValue;
    bool introRun, introDone;

    void TickIntro(float dt)
    {
        bool want = false;
        if (Live && runner.IsRunning && !introDone)
        {
            int serial = gen != null && gen.PlayerSegment != null ? gen.PlayerSegment.serial : 0;
            if (!introRun) { introRun = true; legsSeen = 0; lastSerial = serial; }
            else if (serial != lastSerial) { lastSerial = serial; legsSeen++; }
            if (legsSeen >= IntroLegs) { introDone = true; PlayerPrefs.SetInt(IntroKey, 1); PlayerPrefs.Save(); }
            else want = true;
        }
        if (runner == null || runner.IsRebuilding || runner.IsWaitingToStart) introRun = false;   // a new run counts its legs from 0

        cardAlpha = Mathf.MoveTowards(cardAlpha, want ? 1f : 0f, dt / (want ? 0.25f : 0.35f));
        bool show = cardAlpha > 0.001f;
        if (card.gameObject.activeSelf != show) card.gameObject.SetActive(show);
        if (!show) { demoT = 0f; return; }
        cardGroup.alpha = cardAlpha;
        card.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, cardAlpha);

        // demos: the dot slides out from the middle to one side, then the other (1.6 s a cycle)
        demoT += dt;
        float cyc = demoT % 1.6f;
        float side = cyc < 0.8f ? 1f : -1f;
        float k = Mathf.Clamp01((cyc % 0.8f) / 0.55f);
        float e = 1f - (1f - k) * (1f - k);
        float a = Mathf.Clamp01(Mathf.Min(k * 5f, (1f - k) * 3f + 0.25f));
        rollDot.anchoredPosition = new Vector2(side * 62f * e, 0f);
        flipDot.anchoredPosition = new Vector2(0f, side * 34f * e);
        SetAlpha(rollDot, a);
        SetAlpha(flipDot, a);
    }

    static void SetAlpha(RectTransform r, float a)
    {
        var img = r.GetComponent<Image>();
        Color c = img.color; c.a = a; img.color = c;
    }

    // ------------------------------------------------------------------ per-swipe chevrons

    struct Mark { public RectTransform rt; public Image img; public Vector2 from, dir; public float t; public bool on; }
    const int MarkCount = 8;
    readonly Mark[] marks = new Mark[MarkCount];
    const float MarkLife = 0.3f;

    void OnSwipe(int code, Vector2 screenPos)
    {
        if (!Live || root == null) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPos, null, out Vector2 at)) return;
        Vector2 dir = code == 1 ? Vector2.right : code == -1 ? Vector2.left : code == 2 ? Vector2.up : Vector2.down;
        bool flip = code == 2 || code == -2;
        Spawn(at, dir, flip ? new Color(1f, 0.85f, 0.4f, 1f) : new Color(0.7f, 0.95f, 1f, 1f));
        if (flip) Spawn(at - dir * 34f, dir, new Color(1f, 0.85f, 0.4f, 1f));   // a flip = two faces: a double chevron
    }

    void Spawn(Vector2 at, Vector2 dir, Color c)
    {
        int pick = 0; float oldest = -1f;
        for (int i = 0; i < MarkCount; i++)
        {
            if (!marks[i].on) { pick = i; oldest = float.MaxValue; break; }
            if (marks[i].t > oldest) { oldest = marks[i].t; pick = i; }
        }
        ref Mark m = ref marks[pick];
        m.on = true; m.t = 0f; m.from = at; m.dir = dir;
        m.img.color = c;
        m.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        m.rt.anchoredPosition = at;
        m.rt.gameObject.SetActive(true);
    }

    void TickMarks(float dt)
    {
        bool live = Live;
        for (int i = 0; i < MarkCount; i++)
        {
            ref Mark m = ref marks[i];
            if (!m.on) continue;
            m.t += dt;
            float k = Mathf.Clamp01(m.t / MarkLife);
            if (k >= 1f || !live) { m.on = false; m.rt.gameObject.SetActive(false); continue; }
            float e = 1f - (1f - k) * (1f - k);
            m.rt.anchoredPosition = m.from + m.dir * (70f * e);
            float pop = k < 0.2f ? Mathf.Lerp(0.6f, 1.15f, k / 0.2f) : Mathf.Lerp(1.15f, 0.9f, (k - 0.2f) / 0.8f);
            m.rt.localScale = Vector3.one * pop;
            Color c = m.img.color; c.a = 1f - k * k; m.img.color = c;
        }
    }

    // ------------------------------------------------------------------ build

    void Build()
    {
        var go = new GameObject("SwipeHudCanvas");
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 115;   // over the HUD (100), under the run-start offers (130) and the game-over cards
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        root = go.GetComponent<RectTransform>();
        chevron = MakeChevron();
        dot = MakeDot();

        var hud = FindFirstObjectByType<Hud36>();
        TMP_FontAsset big = hud != null ? hud.scoreFont : null;
        TMP_FontAsset small = hud != null && hud.labelFont != null ? hud.labelFont : big;

        // the card, low on the screen (the runner and its corner arrows stay clear)
        var bg = Img(root, "SwipeIntro", MenuIcons.Pill, new Color(0.04f, 0.06f, 0.14f, 0.82f));
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 32f / 40f;
        card = bg.rectTransform;
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0f);
        card.pivot = new Vector2(0.5f, 0f);
        card.anchoredPosition = new Vector2(0f, 250f);
        card.sizeDelta = new Vector2(760f, 250f);
        cardGroup = card.gameObject.AddComponent<CanvasGroup>();
        cardGroup.blocksRaycasts = false;
        cardGroup.interactable = false;

        var title = Text(card, "Title", big, 46f, Color.white);
        title.rectTransform.anchoredPosition = new Vector2(0f, 78f);
        title.rectTransform.sizeDelta = new Vector2(700f, 60f);
        title.text = "SWIPE TO MOVE";
        title.characterSpacing = 6f;

        rollDot = Demo(card, new Vector2(-180f, -6f), 0f, 180f, small, "LEFT / RIGHT  =  ROLL", new Color(0.7f, 0.95f, 1f, 1f));
        flipDot = Demo(card, new Vector2(180f, -6f), 90f, -90f, small, "UP / DOWN  =  FLIP", new Color(1f, 0.85f, 0.4f, 1f));
        card.gameObject.SetActive(false);

        for (int i = 0; i < MarkCount; i++)
        {
            var img = Img(root, "SwipeMark", chevron, Color.white);
            img.rectTransform.sizeDelta = new Vector2(96f, 96f);
            img.gameObject.SetActive(false);
            marks[i] = new Mark { rt = img.rectTransform, img = img };
        }
    }

    // One demo: two chevrons pointing out (at rotations a / b), a moving thumb dot between them, a caption under.
    RectTransform Demo(RectTransform parent, Vector2 at, float rotA, float rotB, TMP_FontAsset font, string caption, Color c)
    {
        var g = new GameObject("Demo", typeof(RectTransform)).GetComponent<RectTransform>();
        g.SetParent(parent, false);
        g.anchoredPosition = at;
        g.sizeDelta = new Vector2(320f, 140f);
        bool vertical = Mathf.Abs(rotA) > 1f;
        Vector2 off = vertical ? new Vector2(0f, 46f) : new Vector2(100f, 0f);
        var ca = Img(g, "ChevA", chevron, new Color(c.r, c.g, c.b, 0.85f));
        ca.rectTransform.sizeDelta = new Vector2(54f, 54f);
        ca.rectTransform.anchoredPosition = new Vector2(0f, 14f) + off;
        ca.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotA);
        var cb = Img(g, "ChevB", chevron, new Color(c.r, c.g, c.b, 0.85f));
        cb.rectTransform.sizeDelta = new Vector2(54f, 54f);
        cb.rectTransform.anchoredPosition = new Vector2(0f, 14f) - off;
        cb.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotB);
        var track = new GameObject("Track", typeof(RectTransform)).GetComponent<RectTransform>();
        track.SetParent(g, false);
        track.anchoredPosition = new Vector2(0f, 14f);
        var d = Img(track, "Thumb", dot, Color.white);
        d.rectTransform.sizeDelta = new Vector2(40f, 40f);
        var t = Text(g, "Caption", font, 26f, new Color(c.r, c.g, c.b, 0.95f));
        t.rectTransform.anchoredPosition = new Vector2(0f, -72f);
        t.rectTransform.sizeDelta = new Vector2(340f, 40f);
        t.text = caption;
        t.characterSpacing = 2f;
        return d.rectTransform;
    }

    Sprite MakeChevron()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "SwipeChevron", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        Vector2 a = new Vector2(20f, 10f), b = new Vector2(44f, 32f), c = new Vector2(20f, 54f);
        const float half = 5.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float dd = Mathf.Min(SegDist(p, a, b), SegDist(p, b, c));
                float al = Mathf.Clamp01(half + 0.75f - dd);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(al * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        owned.Add(tex);
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        owned.Add(s);
        return s;
    }

    Sprite MakeDot()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "SwipeDot", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float r = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude;
                float core = Mathf.Clamp01(22f - r);
                float glow = Mathf.Clamp01(1f - r / 32f) * 0.45f;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(Mathf.Max(core, glow)) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        owned.Add(tex);
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        owned.Add(s);
        return s;
    }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return (p - (a + ab * t)).magnitude;
    }

    static Image Img(Transform parent, string name, Sprite sprite, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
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
}
