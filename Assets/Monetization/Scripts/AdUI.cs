using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The look every "watch a video for X" offer shares, so a player learns it once: a GREEN pill with a white video badge
/// (a rounded screen with a play triangle - the icon players already know from other games) on the left, a big label
/// and a small line under it. Green = free with a video; gold stays "pay with coins / diamonds". When no video is
/// loaded the button greys out and says so instead of failing on a tap.
/// </summary>
public static class AdIcons
{
    static Sprite video, playDisc, coinStack;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { video = playDisc = coinStack = null; }

    delegate float Sdf(float x, float y);

    static Sprite Draw(int size, Sdf sdf, Func<float, float, Color> shade = null)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "AdIcon" };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float a = Mathf.Clamp01(0.5f - sdf(fx, fy));
                Color c = shade != null ? shade(fx / size, fy / size) : Color.white;
                c.a *= a;
                px[y * size + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static float Box(float x, float y, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x - cx) - hx + r, qy = Mathf.Abs(y - cy) - hy + r;
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    // a rounded triangle pointing right, centred on (cx, cy), "radius" r
    static float Tri(float x, float y, float cx, float cy, float r)
    {
        float d1 = (x - (cx + r)) * 0.866f + Mathf.Abs(y - cy) * 0.5f;
        float d2 = (cx - r * 0.62f) - x;
        return Mathf.Max(d1, d2);
    }

    /// <summary>The video badge: a rounded screen with a play triangle cut out of it (white, tint it).</summary>
    public static Sprite Video => video != null ? video : video = Draw(128, (x, y) =>
    {
        float screen = Box(x, y, 64f, 64f, 56f, 42f, 16f);
        float play = Tri(x, y, 60f, 64f, 22f) - 2f;
        return Mathf.Max(screen, -play);
    });

    /// <summary>A disc with a play triangle cut out (white, tint it).</summary>
    public static Sprite PlayDisc => playDisc != null ? playDisc : playDisc = Draw(128, (x, y) =>
    {
        float disc = Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f)) - 62f;
        float play = Tri(x, y, 60f, 64f, 26f) - 2f;
        return Mathf.Max(disc, -play);
    });

    /// <summary>Three stacked coins (drawn in colour; leave the Image white) - the FREE COINS offer.</summary>
    public static Sprite CoinStack => coinStack != null ? coinStack : coinStack = Draw(128, (x, y) =>
    {
        float d = 1e9f;
        for (int i = 0; i < 3; i++) d = Mathf.Min(d, Coin(x, y, i));
        return d;
    }, (u, v) =>
    {
        float x = u * 128f, y = v * 128f;
        for (int i = 2; i >= 0; i--)
        {
            if (Coin(x, y, i) > 0.5f) continue;
            float cy = 30f + i * 26f;
            float dy = (y - cy) / 18f;
            bool top = y > cy;
            Color rim = new Color(0.93f, 0.58f, 0.1f), face = new Color(1f, 0.83f, 0.3f), shine = new Color(1f, 0.94f, 0.62f);
            if (!top) return Color.Lerp(rim, new Color(0.78f, 0.45f, 0.05f), Mathf.Clamp01(-dy));
            float r = Mathf.Sqrt((x - 64f) * (x - 64f) / (46f * 46f) + (y - cy - 0f) * (y - cy) / (18f * 18f));
            return r > 0.78f ? rim : Color.Lerp(face, shine, Mathf.Clamp01((x - 40f) / 60f));
        }
        return Color.white;
    });

    static float Coin(float x, float y, int i)
    {
        // a coin seen from slightly above: an ellipse face plus its thickness below
        float cy = 30f + i * 26f;
        float ex = (x - 64f) / 50f, ey = (y - cy) / 20f;
        float face = (Mathf.Sqrt(ex * ex + ey * ey) - 1f) * 20f;
        float side = Box(x, y, 64f, cy - 7f, 50f, 7f, 2f);
        return Mathf.Min(face, Mathf.Max(side, y - cy));
    }
}

public static class AdStyle
{
    public static readonly Color Green = new Color(0.2f, 0.78f, 0.38f, 1f);
    public static readonly Color GreenHi = new Color(0.42f, 0.93f, 0.55f, 1f);
    public static readonly Color GreenDeep = new Color(0.05f, 0.36f, 0.16f, 1f);
    public static readonly Color GreenInk = new Color(0.02f, 0.16f, 0.07f, 1f);
    public static readonly Color Off = new Color(0.2f, 0.23f, 0.33f, 1f);
    public static readonly Color Gold = new Color(1f, 0.8f, 0.27f, 1f);
    public static readonly Color Ink = new Color(0.13f, 0.08f, 0.02f, 1f);

    public static Image Img(Transform parent, string name, Sprite s, Color c)
    {
        var i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(parent, false);
        i.sprite = s;
        i.color = c;
        i.raycastTarget = false;
        return i;
    }

    public static Image Pill(Transform parent, string name, Color c, float height)
    {
        Image i = Img(parent, name, MenuIcons.Pill, c);
        i.type = Image.Type.Sliced;
        i.pixelsPerUnitMultiplier = 32f / Mathf.Max(4f, height * 0.5f);
        return i;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset f, float size, Color c, TextAlignmentOptions a = TextAlignmentOptions.Center)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (f != null) t.font = f;
        t.fontSize = size;
        t.color = c;
        t.alignment = a;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    public static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }
    public static float Back(float x) { x = Mathf.Clamp01(x); const float c1 = 1.7f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }
}

/// <summary>
/// The green "watch a video" button (see AdIcons). Builds itself; the owner reads Rect for its own tap tests (the death
/// screen and the revive card read raw touches) or passes onClick for a normal uGUI button (menus, shop).
///   ready      green face with a light top lip, the video badge in a white disc, label + sub line, a shine sweeping
///              across every ~2.6 s and a slow breathe.
///   no video   grey face, "VIDEO LOADING" in the sub line; Interactable is false. It turns green by itself once one loads.
///   busy       while the video plays (Busy = true) it holds still.
/// </summary>
public class AdButton : MonoBehaviour
{
    public RectTransform Rect { get; private set; }
    public Image Face { get; private set; }
    public TextMeshProUGUI Label { get; private set; }
    public TextMeshProUGUI Sub { get; private set; }
    public Image Badge { get; private set; }
    public Image BadgeIcon { get; private set; }
    public bool Busy;
    public bool Breathe = true;
    /// <summary>Extra scale the owner animates (pop-in).</summary>
    public float Pop = 1f;
    /// <summary>Overrides the sub line while a video is available (the "no video" text replaces it otherwise).</summary>
    public string ReadySub = "WATCH A SHORT VIDEO";
    public string LoadingSub = "VIDEO LOADING...";
    public string OfflineSub = "NO INTERNET";
    /// <summary>Not offered right now for a reason of its own (a cooldown, a daily cap): grey, with this line under the
    /// label. null = normal (ready when a video is).</summary>
    public string WaitSub;
    /// <summary>A gold "x2" style tag on the badge's corner (empty = none).</summary>
    public TextMeshProUGUI Tag { get; private set; }

    Image lip, shine;
    RectTransform shineRt;
    Button button;
    Action onClick;
    float t, pressT = -1f;
    bool ready = true, readyKnown;
    Vector3 baseScale = Vector3.one;

    public bool Ready => ready;
    public bool Interactable => ready && !Busy;

    public static AdButton Create(Transform parent, string name, Vector2 size, TMP_FontAsset titleFont, TMP_FontAsset bodyFont,
                                  string label, Action onClick = null, string tag = null)
    {
        Image face = AdStyle.Pill(parent, name, AdStyle.Green, size.y);
        RectTransform rt = face.rectTransform;
        AdStyle.Place(rt, Vector2.zero, size);
        var b = face.gameObject.AddComponent<AdButton>();
        b.Rect = rt;
        b.Face = face;
        b.onClick = onClick;
        b.Build(size, titleFont, bodyFont, label, tag);
        return b;
    }

    void Build(Vector2 size, TMP_FontAsset titleFont, TMP_FontAsset bodyFont, string label, string tag)
    {
        float h = size.y;
        // the face shows through a mask so the shine stays inside the pill
        Face.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        lip = AdStyle.Pill(Rect, "Lip", new Color(1f, 1f, 1f, 0.16f), h * 0.5f);
        lip.rectTransform.anchorMin = new Vector2(0f, 0.5f); lip.rectTransform.anchorMax = new Vector2(1f, 1f);
        lip.rectTransform.offsetMin = new Vector2(10f, 0f); lip.rectTransform.offsetMax = new Vector2(-10f, -6f);
        Image bottom = AdStyle.Pill(Rect, "Shade", new Color(0f, 0.1f, 0.03f, 0.22f), h * 0.4f);
        bottom.rectTransform.anchorMin = new Vector2(0f, 0f); bottom.rectTransform.anchorMax = new Vector2(1f, 0.32f);
        bottom.rectTransform.offsetMin = new Vector2(6f, 4f); bottom.rectTransform.offsetMax = new Vector2(-6f, 0f);
        shine = AdStyle.Img(Rect, "Shine", MenuIcons.SoftPill, new Color(1f, 1f, 1f, 0f));
        shineRt = shine.rectTransform;
        shineRt.anchorMin = shineRt.anchorMax = new Vector2(0f, 0.5f);
        shineRt.sizeDelta = new Vector2(h * 0.55f, h * 2.2f);
        shineRt.localRotation = Quaternion.Euler(0f, 0f, -22f);

        // the badge: a white disc with the green video icon
        float d = h * 0.74f;
        Badge = AdStyle.Img(Rect, "Badge", MenuIcons.Round, Color.white);
        Badge.rectTransform.anchorMin = Badge.rectTransform.anchorMax = Badge.rectTransform.pivot = new Vector2(0f, 0.5f);
        Badge.rectTransform.anchoredPosition = new Vector2(h * 0.16f, 0f);
        Badge.rectTransform.sizeDelta = new Vector2(d, d);
        BadgeIcon = AdStyle.Img(Badge.rectTransform, "Icon", AdIcons.Video, AdStyle.GreenDeep);
        AdStyle.Place(BadgeIcon.rectTransform, new Vector2(0f, 0f), new Vector2(d * 0.62f, d * 0.62f));

        float textX = h * 0.16f + d + 14f;
        Label = AdStyle.Text(Rect, "Label", titleFont, h * 0.36f, Color.white, TextAlignmentOptions.Left);
        Label.rectTransform.anchorMin = Label.rectTransform.anchorMax = Label.rectTransform.pivot = new Vector2(0f, 0.5f);
        Label.rectTransform.anchoredPosition = new Vector2(textX, h * 0.12f);
        Label.rectTransform.sizeDelta = new Vector2(size.x - textX - 24f, h * 0.5f);
        Label.enableAutoSizing = true; Label.fontSizeMin = h * 0.2f; Label.fontSizeMax = h * 0.36f;
        Label.characterSpacing = 3f;
        Label.richText = true;
        Label.text = label;
        Label.outlineWidth = 0.12f;
        Label.outlineColor = new Color32(8, 70, 30, 255);
        Sub = AdStyle.Text(Rect, "Sub", bodyFont != null ? bodyFont : titleFont, h * 0.16f, new Color(0.9f, 1f, 0.92f, 0.92f), TextAlignmentOptions.Left);
        Sub.rectTransform.anchorMin = Sub.rectTransform.anchorMax = Sub.rectTransform.pivot = new Vector2(0f, 0.5f);
        Sub.rectTransform.anchoredPosition = new Vector2(textX + 2f, -h * 0.24f);
        Sub.rectTransform.sizeDelta = new Vector2(size.x - textX - 24f, h * 0.24f);
        Sub.enableAutoSizing = true; Sub.fontSizeMin = h * 0.1f; Sub.fontSizeMax = h * 0.16f;
        Sub.characterSpacing = 4f;
        Sub.fontStyle = FontStyles.Bold;
        Sub.text = ReadySub;

        if (!string.IsNullOrEmpty(tag))
        {
            // a gold tag on the badge's top-right ("x2", "FREE") - drawn outside the mask, on its own object
            var tagHost = new GameObject("TagHost", typeof(RectTransform)).GetComponent<RectTransform>();
            tagHost.SetParent(Rect.parent, false);
            tagHost.anchorMin = Rect.anchorMin; tagHost.anchorMax = Rect.anchorMax; tagHost.pivot = Rect.pivot;
            tagHost.anchoredPosition = Rect.anchoredPosition; tagHost.sizeDelta = Rect.sizeDelta;
            tagHost.gameObject.AddComponent<FollowRect>().target = Rect;
            Image tg = AdStyle.Pill(tagHost, "Tag", AdStyle.Gold, 44f);
            tg.rectTransform.anchorMin = tg.rectTransform.anchorMax = new Vector2(0f, 1f);
            tg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tg.rectTransform.anchoredPosition = new Vector2(h * 0.16f + d * 0.92f, -h * 0.14f);
            tg.rectTransform.sizeDelta = new Vector2(70f, 44f);
            tg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -10f);
            Tag = AdStyle.Text(tg.rectTransform, "Label", titleFont, 30f, AdStyle.Ink);
            AdStyle.Stretch(Tag.rectTransform);
            Tag.text = tag;
            Tag.ForceMeshUpdate();
            tg.rectTransform.sizeDelta = new Vector2(Mathf.Max(64f, Tag.preferredWidth + 26f), 44f);
        }

        if (onClick != null)
        {
            Face.raycastTarget = true;
            button = Face.gameObject.AddComponent<Button>();
            button.targetGraphic = Face;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(Click);
        }
        else Face.raycastTarget = false;
        baseScale = Rect.localScale;
        t = UnityEngine.Random.value * 2f;
    }

    /// <summary>A tap on the button (uGUI or the owner's own tap test): ignored while no video is loaded or one plays.</summary>
    public void Click()
    {
        if (!Interactable)
        {
            if (!ready) { GameAudio.Play(Sfx.Deny, 0.6f); MenuFeedback.Light(); pressT = 0f; }
            return;
        }
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiTap);
        pressT = 0f;
        onClick?.Invoke();
    }

    public bool Hits(Vector2 screen) => gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(Rect, screen, null);

    public void SetLabel(string label) { if (Label.text != label) Label.text = label; }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        bool r = (Ads.RewardedReady && WaitSub == null) || Busy;
        if (r != ready || !readyKnown)
        {
            ready = r;
            readyKnown = true;
            Face.color = ready ? AdStyle.Green : AdStyle.Off;
            BadgeIcon.color = ready ? AdStyle.GreenDeep : new Color(0.35f, 0.38f, 0.48f, 1f);
            Label.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            Label.outlineColor = ready ? new Color32(8, 70, 30, 255) : new Color32(30, 34, 50, 255);
            Sub.color = ready ? new Color(0.9f, 1f, 0.92f, 0.92f) : new Color(1f, 1f, 1f, 0.5f);
        }
        string sub = ready ? ReadySub : WaitSub != null ? WaitSub
            : Application.internetReachability == NetworkReachability.NotReachable ? OfflineSub : LoadingSub;
        if (Sub.text != sub) Sub.text = sub;

        // the shine: a soft bar sweeping left to right every ~2.6 s
        float period = 2.6f, sweep = 0.7f;
        float ph = t % period;
        float w = Rect.rect.width;
        if (ready && !Busy && ph < sweep)
        {
            float k = ph / sweep;
            shineRt.anchoredPosition = new Vector2(Mathf.Lerp(-80f, w + 80f, k), 0f);
            shine.color = new Color(1f, 1f, 1f, 0.32f * Mathf.Sin(k * Mathf.PI));
        }
        else if (shine.color.a != 0f) shine.color = new Color(1f, 1f, 1f, 0f);

        float s = 1f;
        if (Breathe && ready && !Busy) s *= 1f + 0.025f * Mathf.Sin(t * 4.2f);
        if (pressT >= 0f)
        {
            pressT += dt;
            float k = Mathf.Clamp01(pressT / 0.22f);
            s *= 1f - 0.08f * Mathf.Sin(k * Mathf.PI);
            if (k >= 1f) pressT = -1f;
        }
        Rect.localScale = baseScale * (s * Pop);
    }

    /// <summary>Stops the live look (shine, breathe, ready colours) so the owner can restyle it (a paid receipt).</summary>
    public void Freeze()
    {
        shine.color = new Color(1f, 1f, 1f, 0f);
        Rect.localScale = baseScale;
        enabled = false;
    }

    /// <summary>Back to the live look (green / grey by video availability).</summary>
    public void Unfreeze()
    {
        enabled = true;
        readyKnown = false;
        BadgeIcon.sprite = AdIcons.Video;
        Label.outlineWidth = 0.12f;
        Pop = 1f;
    }
}

/// <summary>Keeps a sibling rect on top of another (the AdButton's tag sits outside the button's mask).</summary>
public class FollowRect : MonoBehaviour
{
    public RectTransform target;
    RectTransform me;
    void LateUpdate()
    {
        if (target == null) { Destroy(gameObject); return; }
        if (me == null) me = (RectTransform)transform;
        if (me.anchorMin != target.anchorMin || me.anchorMax != target.anchorMax || me.pivot != target.pivot)
        { me.anchorMin = target.anchorMin; me.anchorMax = target.anchorMax; me.pivot = target.pivot; }
        me.sizeDelta = target.sizeDelta;
        me.anchoredPosition = target.anchoredPosition;
        me.localScale = target.localScale;
        bool on = target.gameObject.activeInHierarchy;
        for (int i = 0; i < me.childCount; i++) if (me.GetChild(i).gameObject.activeSelf != on) me.GetChild(i).gameObject.SetActive(on);
    }
}
