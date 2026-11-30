using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// MainUi (added by MainMenuController): the CHALLENGES button above SHOP and the banked-diamond pill under the coin pill.
///   button   a round glass button like SHOP with a checklist icon and a yellow "k/5" badge; while a completion has not
///            been shown yet the badge reads "!" and the button breathes with a soft gold glow.
///   diamonds the wallet's diamonds, counting up when they change (challenge rewards land after the popup closes).
/// </summary>
public class MenuChallenges : MonoBehaviour
{
    MainMenuController menu;
    RectTransform root, btn, badge, gemPill, glowRt;
    CanvasGroup group;
    TextMeshProUGUI badgeText, gemText;
    Image glow;
    float shownGems, t;
    int lastGems = int.MinValue;

    void Start()
    {
        menu = GetComponent<MainMenuController>();
        if (menu == null || menu.SafeRoot == null) { enabled = false; return; }
        var _ = ChallengeSystem.Save;
        Build();
        shownGems = SaveSystem.Diamonds;
    }

    void Build()
    {
        root = ChUI.Rect(menu.SafeRoot, "Challenges");
        MainMenuController.Stretch(root);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        // the button, above SHOP (SHOP: 140 round at x 40, y 56, label under it)
        const float size = 124f;
        glow = ChUI.Img(root, "Glow", ChallengeIcons.Glow, new Color(1f, 0.8f, 0.3f, 0f));
        glowRt = glow.rectTransform;
        ChUI.Place(glowRt, Vector2.zero, new Vector2(110f, 56f + 140f + 64f + size * 0.5f), new Vector2(260f, 260f), new Vector2(0.5f, 0.5f));
        // solid dark face + gold ring + gold icon: reads on any band behind it (the glass SHOP style vanished on bright bands)
        Image face = ChUI.Img(root, "Button", MenuIcons.Round, new Color(0.06f, 0.08f, 0.16f, 0.94f));
        btn = face.rectTransform;
        ChUI.Place(btn, Vector2.zero, new Vector2(110f, 56f + 140f + 64f + size * 0.5f), new Vector2(size, size), new Vector2(0.5f, 0.5f));
        ChUI.Button(face, OpenPopup);
        var ring = ChUI.Img(btn, "Ring", MenuIcons.Ring, menu.good);
        MainMenuController.Stretch(ring.rectTransform);
        var icon = ChUI.Img(btn, "Icon", ChallengeIcons.Scroll, menu.good);
        ChUI.Place(icon.rectTransform, Vector2.zero, new Vector2(68f, 68f));
        // the label sits on its own solid tag across the button's foot (bare text vanished over bright bands)
        var tag = ChUI.Pill(root, "LabelTag", new Color(0.06f, 0.08f, 0.16f, 1f), 40f);
        ChUI.Place(tag.rectTransform, Vector2.zero, new Vector2(110f, 56f + 140f + 64f - 2f), new Vector2(206f, 40f), new Vector2(0.5f, 0.5f));
        var label = ChUI.Text(tag.rectTransform, "Label", menu.TitleFont, 24f, menu.good);
        MainMenuController.Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(0f, 1f);
        label.text = "CHALLENGES";
        label.characterSpacing = 3f;

        var b = ChUI.Pill(btn, "Badge", menu.good, 44f);
        badge = b.rectTransform;
        ChUI.Place(badge, new Vector2(1f, 1f), new Vector2(14f, 8f), new Vector2(72f, 44f), new Vector2(1f, 1f));
        badgeText = ChUI.Text(badge, "Count", menu.TitleFont, 28f, new Color(0.13f, 0.08f, 0.02f, 1f));
        MainMenuController.Stretch(badgeText.rectTransform);
        badgeText.rectTransform.offsetMin = new Vector2(0f, 2f);

        // diamonds under the coin pill (same glass style, right edge on the coin pill's)
        Image pill = ChUI.Pill(root, "Diamonds", menu.panel, 70f);
        gemPill = pill.rectTransform;
        ChUI.Place(gemPill, new Vector2(1f, 1f), new Vector2(-menu.margin - 96f - 20f - 220f, -menu.topBarHeight * 0.5f), new Vector2(160f, 80f), new Vector2(1f, 0.5f));   // left of the coin pill (placed each frame)
        var gi = ChUI.Img(gemPill, "Icon", ChUI.Gem, Color.white);
        gi.preserveAspect = true;
        ChUI.Place(gi.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(50f, 50f), new Vector2(0f, 0.5f));
        gemText = ChUI.Text(gemPill, "Count", menu.TitleFont, 40f, Color.white, TextAlignmentOptions.Left);
        ChUI.Place(gemText.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f + 50f + 12f, 2f), new Vector2(300f, 60f), new Vector2(0f, 0.5f));
        Refresh();
    }

    void OpenPopup()
    {
        ChallengesPopup.Open(menu.TitleFont, menu.BodyFont, Refresh);
    }

    void Refresh()
    {
        if (badgeText == null) return;
        int unseen = ChallengeSystem.UnseenCount;
        badgeText.text = unseen > 0 ? "!" : ChallengeSystem.DoneCount + "/" + ChallengeSystem.SetSize;
        badge.sizeDelta = new Vector2(unseen > 0 ? 44f : 72f, 44f);
    }

    void Update()
    {
        if (group == null) return;
        float dt = Time.unscaledDeltaTime;
        t += dt;
        bool show = !menu.Suspended && !menu.Launching && !ChallengesPopup.IsOpen;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, dt * (t < 1.5f ? 2f : 6f));
        group.blocksRaycasts = show;

        bool hot = ChallengeSystem.UnseenCount > 0;
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.2f);
        glow.color = new Color(1f, 0.8f, 0.3f, hot ? 0.25f + 0.3f * pulse : 0f);
        float s = hot ? 1f + 0.05f * pulse : 1f;
        btn.localScale = new Vector3(s, s, 1f);
        if (Time.frameCount % 20 == 0) Refresh();
        // the coin pill hugs its number: stay 16 px to its left
        if (menu.CoinIcon != null && menu.CoinIcon.parent is RectTransform cp)
            gemPill.anchoredPosition = new Vector2(cp.anchoredPosition.x - cp.sizeDelta.x - 16f, cp.anchoredPosition.y);

        int target = SaveSystem.Diamonds;
        if (Mathf.Abs(target - shownGems) > 0.01f) shownGems = Mathf.MoveTowards(shownGems, target, Mathf.Max(20f, Mathf.Abs(target - shownGems) * 4f) * dt);
        int shown = Mathf.RoundToInt(shownGems);
        if (shown != lastGems)
        {
            lastGems = shown;
            gemText.SetText(ChUI.N(shown));
            gemText.ForceMeshUpdate();
            gemPill.sizeDelta = new Vector2(14f + 50f + 12f + gemText.preferredWidth + 26f, 80f);
        }
    }
}
