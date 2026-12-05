using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The menu's "How to play" only (Tut313Buddy, menu replay): ONE short line at the top that says where to be, following
/// the runner -
///   off the face the corner needs   "ROLL ONTO THE ARROWS"   gold badge, its chevrons nudging forward
///   on it                           "STAY ON THE ARROWS"     mint badge, a tick
///   the obstacle leg                "FLIP TO THE FREE SIDE"
/// A dark glass pill with a breathing rim and a soft shadow, in the game's own font; it slides in from the top and
/// swaps its words with a small pop (a change has to hold a moment first, so a roll in progress never flickers it).
/// Takes no taps. Unscaled time. Over the tutorial's prompts (TutorialUIController 200), under the ready card (330).
/// </summary>
public class Tut313Caption
{
    public const int RollOnto = 0, Stay = 1, FreeSide = 2;
    // Why a lesson corner was missed (TutorialManager.LastMiss): from the fall until the replayed corner is made.
    public const int MissNoTap = 3, MissWrongSide = 4, MissTappedNoTap = 5, MissFlip = 6;
    static readonly string[] Words = { "ROLL ONTO THE ARROWS", "STAY ON THE ARROWS", "FLIP TO THE FREE SIDE",
                                       "TAP BEFORE THE CORNER", "WRONG SIDE - FOLLOW THE ARROWS", "NO TAP NEEDED HERE",
                                       "DOUBLE TAP TO FLIP OVER" };
    static bool IsMiss(int w) => w >= MissNoTap;
    static readonly Color Coral = new Color(1f, 0.52f, 0.42f, 1f);
    const float MaxTextWidth = 700f, FontSize = 46f;

    static readonly Color Gold = new Color(1f, 0.79f, 0.27f, 1f);     // MainMenuController.good
    static readonly Color Mint = new Color(0.45f, 0.95f, 0.64f, 1f);
    static readonly Color Glass = new Color(0.06f, 0.08f, 0.17f, 0.9f);
    static readonly Color Ink = new Color(0.06f, 0.08f, 0.17f, 1f);

    const float H = 108f, BadgeSize = 76f, Pad = 16f, Gap = 22f, RightPad = 46f, TopY = -232f;
    const float HoldBeforeSwap = 0.18f;

    readonly GameObject root;
    readonly CanvasGroup group;
    readonly RectTransform holder, shadow, rim, pill, badgeRt, textRt, chevrons, tick;
    readonly Image rimImg, badge;
    readonly TextMeshProUGUI text;

    int line = -1, pending = -1;
    float pendingT, shown, popT = 1f, idleT, width, targetWidth;
    Color badgeColor = Gold;

    public Tut313Caption(Transform parent, TMP_FontAsset font)
    {
        root = new GameObject("Tut313Caption");
        root.transform.SetParent(parent, false);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 210;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        group = root.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        holder = Rect(root.transform, "Holder");
        holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 1f);
        holder.pivot = new Vector2(0.5f, 1f);
        holder.sizeDelta = new Vector2(800f, H);
        holder.anchoredPosition = new Vector2(0f, TopY);

        shadow = Sliced(holder, "Shadow", MenuIcons.SoftPill, new Color(0f, 0f, 0f, 0.42f), 1f).rectTransform;
        rimImg = Sliced(holder, "Rim", MenuIcons.Pill, new Color(Gold.r, Gold.g, Gold.b, 0.5f), 0.6f);
        rim = rimImg.rectTransform;
        pill = Sliced(holder, "Pill", MenuIcons.Pill, Glass, 0.6f).rectTransform;

        badge = Img(pill, "Badge", MenuIcons.Round, Gold);
        badgeRt = badge.rectTransform;
        badgeRt.anchorMin = badgeRt.anchorMax = new Vector2(0f, 0.5f);
        badgeRt.sizeDelta = new Vector2(BadgeSize, BadgeSize);
        badgeRt.anchoredPosition = new Vector2(Pad + BadgeSize * 0.5f, 0f);

        // ">>" - the game's corner arrows, in ink on the badge
        chevrons = Rect(badgeRt, "Chevrons");
        chevrons.anchorMin = chevrons.anchorMax = new Vector2(0.5f, 0.5f);
        for (int k = 0; k < 2; k++)
        {
            float tx = -3f + 15f * k;
            Bar(chevrons, new Vector2(tx - 11f, 11f), new Vector2(tx, 0f), 9f, Ink);
            Bar(chevrons, new Vector2(tx - 11f, -11f), new Vector2(tx, 0f), 9f, Ink);
        }
        // a tick, for "you are where you should be"
        tick = Rect(badgeRt, "Tick");
        tick.anchorMin = tick.anchorMax = new Vector2(0.5f, 0.5f);
        Bar(tick, new Vector2(-15f, 1f), new Vector2(-5f, -9f), 10f, Ink);
        Bar(tick, new Vector2(-5f, -9f), new Vector2(15f, 12f), 10f, Ink);
        tick.gameObject.SetActive(false);

        textRt = Rect(pill, "Words");
        textRt.anchorMin = textRt.anchorMax = new Vector2(0f, 0.5f);
        textRt.pivot = new Vector2(0f, 0.5f);
        textRt.anchoredPosition = new Vector2(Pad + BadgeSize + Gap, 3f);
        text = textRt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = FontSize;
        text.characterSpacing = 4f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
    }

    /// <summary>show: the line is wanted this frame; which: RollOnto / Stay / FreeSide.</summary>
    public void Tick(float dt, bool show, int which)
    {
        if (root == null) return;
        idleT += dt;

        if (show)
        {
            if (line < 0) Apply(which);                       // first time: straight to the right words
            else if (which != line)
            {
                if (which != pending) { pending = which; pendingT = 0f; }
                pendingT += dt;
                if (pendingT >= HoldBeforeSwap) Apply(which);
            }
            else pending = -1;
        }
        shown = Mathf.MoveTowards(shown, show && line >= 0 ? 1f : 0f, dt / (show ? 0.28f : 0.2f));
        if (shown <= 0f && !show) { group.alpha = 0f; return; }

        // in: slides down from above with a little overshoot; out: fades
        float k = OutBack(shown);
        group.alpha = Smooth(shown);
        holder.anchoredPosition = new Vector2(0f, TopY + (1f - Mathf.Clamp01(k)) * 46f);
        holder.localScale = Vector3.one * Mathf.LerpUnclamped(0.92f, 1f, k);

        // the pill eases to the width of its words
        width = width <= 0f ? targetWidth : Mathf.Lerp(width, targetWidth, 1f - Mathf.Exp(-14f * dt));
        Layout();

        // a word swap pops the badge and the words a touch
        popT = Mathf.Min(1f, popT + dt / 0.32f);
        float pop = Mathf.Sin(popT * Mathf.PI) * (1f - popT);
        badgeRt.localScale = Vector3.one * (1f + 0.35f * pop);
        textRt.localScale = Vector3.one * (1f + 0.07f * pop);
        text.alpha = Mathf.Lerp(0.25f, 1f, Smooth(popT * 2.2f));

        Color want = line == Stay ? Mint : IsMiss(line) ? Coral : Gold;
        badgeColor = Color.Lerp(badgeColor, want, 1f - Mathf.Exp(-12f * dt));
        badge.color = badgeColor;
        // the rim breathes while the player still has to move; steady once there
        float breathe = line == Stay ? 0.55f : 0.38f + 0.3f * (0.5f + 0.5f * Mathf.Sin(idleT * 4.2f));
        rimImg.color = new Color(badgeColor.r, badgeColor.g, badgeColor.b, breathe);
        // the arrows nudge forward
        chevrons.anchoredPosition = new Vector2(line == Stay ? 0f : 3.5f * Mathf.Max(0f, Mathf.Sin(idleT * 6f)), 0f);
    }

    void Apply(int which)
    {
        which = Mathf.Clamp(which, 0, Words.Length - 1);
        line = which;
        pending = -1;
        text.text = Words[which];
        text.fontSize = FontSize;
        float tw = text.GetPreferredValues(Words[which]).x;
        if (tw > MaxTextWidth) { text.fontSize = FontSize * MaxTextWidth / tw; tw = text.GetPreferredValues(Words[which]).x; }   // a long line: smaller, never off the screen
        textRt.sizeDelta = new Vector2(tw + 6f, H);
        targetWidth = Pad + BadgeSize + Gap + tw + RightPad;
        chevrons.gameObject.SetActive(which != Stay);
        tick.gameObject.SetActive(which == Stay);
        popT = 0f;
    }

    void Layout()
    {
        holder.sizeDelta = new Vector2(width, H);
        Centre(pill, width, H, 0f);
        Centre(rim, width + 7f, H + 7f, 0f);
        Centre(shadow, width + 70f, H + 70f, -12f);
    }

    public void Destroy()
    {
        if (root != null) Object.Destroy(root);
    }

    // ------------------------------------------------------------------ building

    static void Centre(RectTransform r, float w, float h, float y)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = new Vector2(0f, y);
    }

    // A round-capped stroke from a to b (the caps' centres sit on a and b, so two strokes meet in a clean joint).
    static void Bar(RectTransform parent, Vector2 a, Vector2 b, float thick, Color c)
    {
        Image img = Sliced(parent, "Stroke", MenuIcons.Pill, c, 40f / (thick * 0.5f));
        RectTransform r = img.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        Vector2 d = b - a;
        r.sizeDelta = new Vector2(d.magnitude + thick, thick);
        r.anchoredPosition = (a + b) * 0.5f;
        r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    static Image Sliced(Transform parent, string name, Sprite s, Color c, float ppuMultiplier)
    {
        Image img = Img(parent, name, s, c);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = ppuMultiplier;
        return img;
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

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static float OutBack(float x) { x = Mathf.Clamp01(x); const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }
}
