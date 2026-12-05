using UnityEngine;
using UnityEngine.UI;

/// <summary>A thin capsule along the BOTTOM edge of the screen showing how far through the current level the runner is
/// (legs scored / legs in the level). Moved off the top edge so the notch / Dynamic Island / camera cut-outs never cover it.
/// Design (peripheral-vision friendly, not distracting):
///  - Peripheral vision reads LUMINANCE contrast and motion, not hue, so the fill is a bright, near-white tint of the look's
///    bar colour over a dim track; a faint dark outline keeps it readable on bright skies.
///  - No idle animation (motion in the periphery pulls the eye); the fill only glides forward as legs are scored.
///  - On phones with a home indicator (safe-area bottom &gt; 0) the bar sits inside that strip and is pulled in from the sides so
///    the rounded display corners never clip its ends (0 % and 100 % stay visible). Home indicator auto-hide is on in
///    Player Settings, so the pill fades away during play.
/// Tinted by the HudThemer311 look. Hidden on the last level and in endless.</summary>
public class LevelProgressBar311 : MonoBehaviour
{
    [Tooltip("Bar thickness as a fraction of the screen's short side (0.007 = ~3 pt on an iPhone).")]
    public float thickness = 0.007f;
    [Tooltip("Gap from the bottom edge as a fraction of the safe-area bottom inset (phones with a home indicator only).")]
    public float bottomLift = 0.12f;
    [Tooltip("Side inset as a multiple of the safe-area bottom inset, to clear the rounded screen corners.")]
    public float cornerClear = 1.35f;

    DynamicPathGenerator gen;
    HudThemer311 theme;
    Image track, fill;
    Outline edge;
    float shown;
    Rect laidOutFor;
    static Sprite capsule;

    void Start()
    {
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        theme = GetComponent<HudThemer311>();
        var go = new GameObject("LevelProgressCanvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var cv = go.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 40;
        track = NewImage(go.transform, "Track");
        fill = NewImage(track.transform, "Fill");
        edge = fill.gameObject.AddComponent<Outline>();
        edge.effectColor = new Color(0f, 0f, 0f, 0.22f);
        edge.useGraphicAlpha = true;
        var fr = fill.rectTransform;
        fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(0f, 1f);
        fr.pivot = new Vector2(0f, 0.5f); fr.anchoredPosition = Vector2.zero;
        Layout();
    }

    static Image NewImage(Transform parent, string n)
    {
        var g = new GameObject(n, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(parent, false);
        var i = g.GetComponent<Image>();
        i.raycastTarget = false;
        i.sprite = Capsule();
        i.type = Image.Type.Sliced;
        return i;
    }

    /// <summary>Tiny anti-aliased circle, 9-sliced so any length becomes a pill with round caps.</summary>
    static Sprite Capsule()
    {
        if (capsule != null) return capsule;
        const int S = 32; const float R = S * 0.5f;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - R) * (x + 0.5f - R) + (y + 0.5f - R) * (y + 0.5f - R));
                px[y * S + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(R - d) * 255f));
            }
        tex.SetPixels32(px); tex.Apply(false, true);
        capsule = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(R - 1, R - 1, R - 1, R - 1));
        return capsule;
    }

    /// <summary>Pixel layout from the safe area (canvas has no scaler, so 1 unit = 1 px). Re-run on rotation / resize.</summary>
    void Layout()
    {
        Rect safe = Screen.safeArea;
        laidOutFor = new Rect(safe.x, safe.y, Screen.width, Screen.height);
        float h = Mathf.Max(3f, Mathf.Round(Mathf.Min(Screen.width, Screen.height) * thickness));
        float inset = safe.yMin;                                   // home-indicator strip (0 on phones without one)
        float lift = inset > 0f ? Mathf.Round(inset * bottomLift) : 0f;
        float side = inset > 0f ? Mathf.Max(inset * cornerClear, safe.xMin, Screen.width - safe.xMax) : 0f;
        var tr = track.rectTransform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = new Vector2(1f, 0f);
        tr.pivot = new Vector2(0.5f, 0f);
        tr.anchoredPosition = new Vector2(0f, lift);
        tr.sizeDelta = new Vector2(-2f * side, h);
        edge.effectDistance = new Vector2(Mathf.Max(1f, h * 0.2f), -Mathf.Max(1f, h * 0.2f));
    }

    void LateUpdate()
    {
        if (gen == null || track == null) return;
        Rect safe = Screen.safeArea;
        if (laidOutFor.x != safe.x || laidOutFor.y != safe.y || laidOutFor.width != Screen.width || laidOutFor.height != Screen.height)
            Layout();
        int level = Mathf.Max(1, gen.PortalsTaken + 1);
        int a = level <= 1 ? 0 : gen.NominalCheckpointLeg(level - 1);
        int b = gen.NominalCheckpointLeg(level);
        bool show = b > a && level < 10 && gen.endlessLevel == 0;
        track.enabled = fill.enabled = show;
        if (!show) return;
        float t = Mathf.Clamp01((float)(gen.Score - a) / (b - a));
        shown = Mathf.MoveTowards(shown, t, Time.unscaledDeltaTime * 2f);
        if (t < shown) shown = t;
        bool themed = theme != null && theme.Current != null;
        Color rim = themed ? theme.Current.rim : Color.white;
        Color bars = themed ? theme.Current.bars : Color.white;
        // Track: dim, themed. Fill: the look's bar colour lifted toward white -> high luminance contrast for peripheral vision.
        track.color = new Color(rim.r, rim.g, rim.b, 0.2f);
        Color f = Color.Lerp(bars, Color.white, 0.4f);
        fill.color = new Color(f.r, f.g, f.b, 0.95f);
        // Fill never shrinks below a round dot, so the start of the level still shows where you are.
        var fr = fill.rectTransform;
        fr.anchorMax = new Vector2(shown, 1f);
        float trackW = track.rectTransform.rect.width, h = track.rectTransform.rect.height;
        fr.sizeDelta = new Vector2(Mathf.Max(0f, h - shown * trackW), 0f);
    }
}
