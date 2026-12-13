using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 2026-12-11 (user: "players earn coins only to spend on characters - the shop should outshine, they should understand they
/// need to keep playing to get the one they want"). Coins have one job here, so the shop keeps the next character in view as a
/// goal, the way reward cards and battle passes keep the next reward visible (goal-gradient effect: effort rises as a goal
/// looks closer; locked rewards stay visible; cheap first unlocks, the dream ones far up the ladder):
///   GOAL STRIP  the sheet's head: NEXT UNLOCK (the cheapest coin character not owned) or YOUR GOAL (pinned), its portrait,
///               the wallet against its price and a bar filling as you earn; ALMOST THERE! from 75 %, READY TO UNLOCK! when
///               the wallet covers it. Tap = show it and scroll to it. The owned count sits at its top right.
///   PIN         a round target button beside the big button for a character not owned yet: pins it as YOUR GOAL
///               (PlayerPrefs, see PinnedGoal); its cell wears a gold target. Tap again to unpin.
///   CELLS       a locked cell's price tag fills with gold as the wallet grows (brighter the closer); one the wallet covers now
///               has a gold tag with a sparkle.
///   BUTTON      short of coins: "NEED 1,240 MORE" over "62% SAVED · KEEP RUNNING!" and the savings bar.
/// </summary>
public partial class ShopController
{
    const string GoalKey = "Shop.Goal";

    /// <summary>The character pinned as the player's goal in the shop ("" = none: the strip shows the next unlock). Other
    /// screens may read it (e.g. a "coins to your goal" line after a run).</summary>
    public static string PinnedGoal
    {
        get => PlayerPrefs.GetString(GoalKey, "");
        set { PlayerPrefs.SetString(GoalKey, value ?? ""); PlayerPrefs.Save(); }
    }

    RectTransform goalRt, goalMark, goalTrackRt, pinRt;
    Image goalRim, goalWindow, goalCoin, goalFillImg, pinImg, pinOuter, pinMid, pinDot;
    RawImage goalIcon;
    TextMeshProUGUI goalLabel, goalName, goalAmount, pinText;
    int goalIndex = -1;
    float goalPop;
    Vector2 primaryHome;
    static readonly Color GoldText = new Color(1f, 0.8f, 0.3f, 1f);
    const float PinD = 96f, PinGap = 16f;

    // ------------------------------------------------------------------ build

    void BuildGoalStrip()
    {
        Image card = MainMenuController.NewImage(sheetRt, "Goal", MenuIcons.Pill, new Color(0.1f, 0.12f, 0.24f, 1f));
        card.pixelsPerUnitMultiplier = 32f / 28f;
        goalRt = card.rectTransform;
        goalRt.anchorMin = new Vector2(0f, 1f); goalRt.anchorMax = new Vector2(1f, 1f); goalRt.pivot = new Vector2(0.5f, 0.5f);
        var btn = card.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(TapGoal);
        goalRim = MainMenuController.NewImage(goalRt, "Rim", MenuIcons.Ring, new Color(1f, 0.8f, 0.27f, 0.35f));
        goalRim.pixelsPerUnitMultiplier = 32f / 28f;
        goalRim.raycastTarget = false;
        MainMenuController.Stretch(goalRim.rectTransform);

        goalWindow = MainMenuController.NewImage(goalRt, "Window", MenuIcons.Pill, TileDim);
        goalWindow.pixelsPerUnitMultiplier = 32f / 20f;
        goalWindow.raycastTarget = false;
        MainMenuController.Place(goalWindow.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(88f, 88f), new Vector2(0f, 0.5f));
        goalIcon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        goalIcon.transform.SetParent(goalWindow.rectTransform, false);
        goalIcon.raycastTarget = false;
        goalIcon.uvRect = new Rect(0.06f, 0.1f, 0.88f, 0.88f);   // a close crop of the card icon
        MainMenuController.Stretch(goalIcon.rectTransform);

        goalLabel = menu.NewText(goalRt, "Label", menu.BodyFont, 21f, GoldText, TextAlignmentOptions.Left);
        goalLabel.characterSpacing = 5f;
        goalLabel.fontStyle = FontStyles.Bold;
        collectText = menu.NewText(goalRt, "Owned", menu.BodyFont, 21f, new Color(1f, 1f, 1f, 0.55f), TextAlignmentOptions.Right);
        collectText.richText = true;
        collectText.characterSpacing = 3f;
        MainMenuController.Place(collectText.rectTransform, new Vector2(1f, 1f), new Vector2(-20f, -12f), new Vector2(260f, 28f), new Vector2(1f, 1f));
        goalName = menu.NewText(goalRt, "Name", menu.TitleFont, 34f, Color.white, TextAlignmentOptions.Left);
        goalName.enableAutoSizing = true; goalName.fontSizeMin = 22f; goalName.fontSizeMax = 34f;
        goalAmount = menu.NewText(goalRt, "Amount", menu.TitleFont, 28f, Color.white, TextAlignmentOptions.Right);
        MainMenuController.Place(goalAmount.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, 3f), new Vector2(250f, 40f), new Vector2(1f, 0.5f));
        goalCoin = MainMenuController.NewImage(goalRt, "Coin", MenuIcons.Coin, Color.white);
        goalCoin.preserveAspect = true;
        goalCoin.raycastTarget = false;
        MainMenuController.Place(goalCoin.rectTransform, new Vector2(1f, 0.5f), new Vector2(-200f, 2f), new Vector2(30f, 30f), new Vector2(0.5f, 0.5f));

        Image track = MainMenuController.NewImage(goalRt, "Track", MenuIcons.Pill, new Color(0.05f, 0.06f, 0.13f, 1f));
        track.pixelsPerUnitMultiplier = 32f / 7f;
        track.raycastTarget = false;
        goalTrackRt = track.rectTransform;
        goalTrackRt.anchorMin = Vector2.zero; goalTrackRt.anchorMax = new Vector2(1f, 0f); goalTrackRt.pivot = new Vector2(0.5f, 0f);
        goalFillImg = MainMenuController.NewImage(goalTrackRt, "Fill", MenuIcons.Pill, menu.good);
        goalFillImg.pixelsPerUnitMultiplier = 32f / 7f;
        goalFillImg.raycastTarget = false;
        collectFill = goalFillImg.rectTransform;
        collectFill.anchorMin = Vector2.zero; collectFill.anchorMax = new Vector2(0.5f, 1f);
        collectFill.offsetMin = collectFill.offsetMax = Vector2.zero;
        SetGoalInset(116f);
    }

    void SetGoalInset(float x)
    {
        MainMenuController.Place(goalLabel.rectTransform, new Vector2(0f, 1f), new Vector2(x, -12f), new Vector2(440f, 28f), new Vector2(0f, 1f));
        RectTransform n = goalName.rectTransform;
        n.anchorMin = new Vector2(0f, 0.5f); n.anchorMax = new Vector2(1f, 0.5f); n.pivot = new Vector2(0f, 0.5f);
        n.offsetMin = new Vector2(x, -19f); n.offsetMax = new Vector2(-280f, 25f);
        goalTrackRt.offsetMin = new Vector2(x, 14f); goalTrackRt.offsetMax = new Vector2(-20f, 28f);
    }

    // the gold target worn by the pinned goal's cell (one, moved between cells)
    void BuildGoalMark()
    {
        goalMark = MainMenuController.NewRect(gridContent, "GoalMark");
        Image disc = MainMenuController.NewImage(goalMark, "Disc", MenuIcons.Round, menu.good);
        MainMenuController.Stretch(disc.rectTransform);
        Ring(goalMark, "Outer", 0.17f, Ink);
        Ring(goalMark, "Mid", 0.29f, menu.good);
        Ring(goalMark, "Dot", 0.4f, Ink);
        foreach (Image i in goalMark.GetComponentsInChildren<Image>()) i.raycastTarget = false;
        goalMark.gameObject.SetActive(false);
    }

    static Image Ring(RectTransform parent, string name, float inset, Color c)
    {
        Image i = MainMenuController.NewImage(parent, name, MenuIcons.Round, c);
        i.rectTransform.anchorMin = new Vector2(inset, inset); i.rectTransform.anchorMax = new Vector2(1f - inset, 1f - inset);
        i.rectTransform.offsetMin = i.rectTransform.offsetMax = Vector2.zero;
        i.raycastTarget = false;
        return i;
    }

    // the pin: a round target button right of the big button
    void BuildPin()
    {
        Button b = menu.NewButton(column, "PinGoal", MenuIcons.Round, Slate, out pinRt);
        pinImg = b.GetComponent<Image>();
        pinRt.anchorMin = pinRt.anchorMax = new Vector2(0.5f, 0f);
        pinRt.pivot = new Vector2(0.5f, 0f);
        pinRt.sizeDelta = new Vector2(PinD, PinD);
        RectTransform icon = MainMenuController.NewRect(pinRt, "Target");
        MainMenuController.Place(icon, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(44f, 44f), new Vector2(0.5f, 0.5f));
        pinOuter = Ring(icon, "Outer", 0f, Color.white);
        pinMid = Ring(icon, "Mid", 0.17f, Slate);
        pinDot = Ring(icon, "Dot", 0.33f, Color.white);
        pinText = menu.NewText(pinRt, "Label", menu.TitleFont, 18f, Color.white, TextAlignmentOptions.Center);
        MainMenuController.Place(pinText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 9f), new Vector2(PinD, 22f), new Vector2(0.5f, 0f));
        pinText.characterSpacing = 3f;
        pinText.text = "GOAL";
        b.onClick.AddListener(TogglePin);
        pinRt.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ state

    int IndexOfId(string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;
        for (int i = 0; i < catalog.skins.Count; i++) if (catalog.skins[i] != null && catalog.skins[i].id == id) return i;
        return -1;
    }

    // The pinned goal while it is not owned; otherwise the cheapest coin character not owned (the next rung of the ladder).
    int PickGoal(out bool pinned)
    {
        pinned = false;
        int p = IndexOfId(PinnedGoal);
        if (p >= 0 && !OwnsSkin(catalog.skins[p].id)) { pinned = true; return p; }
        int best = -1, bestCost = int.MaxValue;
        for (int i = 0; i < catalog.skins.Count; i++)
        {
            CubeSkin s = catalog.skins[i];
            if (s == null || OwnsSkin(s.id) || ForGems(s) || IsVideoSkin(s) || IsRescue(s)) continue;
            if (s.Price < bestCost) { bestCost = s.Price; best = i; }
        }
        return best;
    }

    void RefreshGoal()
    {
        if (goalRt == null) return;
        int was = goalIndex;
        goalIndex = PickGoal(out bool pinned);
        if (open && was >= 0 && goalIndex != was) goalPop = 1f;   // a new rung: the strip pops
        bool none = goalIndex < 0;
        goalWindow.gameObject.SetActive(!none);
        SetGoalInset(none ? 26f : 116f);
        if (none)
        {
            goalLabel.text = "COLLECTION";
            goalLabel.color = Green;
            goalName.text = "ALL UNLOCKED!";
            goalAmount.text = "";
            goalCoin.gameObject.SetActive(false);
            collectFill.anchorMax = Vector2.one;
            goalFillImg.color = Green;
            goalRim.color = WithAlpha(Green, 0.5f);
            goalMark.gameObject.SetActive(false);
            return;
        }
        CubeSkin sk = catalog.skins[goalIndex];
        int cost = Cost(sk), wallet = Wallet(sk);
        bool ready = wallet >= cost;
        float k = cost > 0 ? Mathf.Clamp01(wallet / (float)cost) : 1f;
        goalLabel.text = ready ? "READY TO UNLOCK!" : k >= 0.75f ? "ALMOST THERE!" : pinned ? "YOUR GOAL" : "NEXT UNLOCK";
        goalLabel.color = ready ? Green : GoldText;
        goalName.text = sk.displayName.ToUpperInvariant();
        goalIcon.texture = goalIndex < icons.Count ? icons[goalIndex] : null;
        goalWindow.color = Color.Lerp(TileDim, sk.RarityColor, 0.3f);
        goalAmount.text = ready ? Full(cost) : Full(wallet) + " / " + Full(cost);
        goalAmount.color = ready ? GoldText : Color.white;
        goalAmount.enableAutoSizing = true; goalAmount.fontSizeMin = 18f; goalAmount.fontSizeMax = 28f;
        goalAmount.ForceMeshUpdate();
        float w = Mathf.Min(goalAmount.preferredWidth, 250f);
        goalCoin.gameObject.SetActive(true);
        goalCoin.sprite = CurrencyIcon(sk);
        goalCoin.rectTransform.anchoredPosition = new Vector2(-20f - w - 8f - 15f, 2f);
        collectFill.anchorMax = new Vector2(Mathf.Max(0.035f, k), 1f);
        goalFillImg.color = ready ? Green : menu.good;
        goalRim.color = ready ? WithAlpha(Green, 0.6f) : new Color(1f, 0.8f, 0.27f, Mathf.Lerp(0.25f, 0.6f, k));

        // the pinned goal's cell wears the target
        if (pinned && goalIndex < cards.Count)
        {
            Card c = cards[goalIndex];
            goalMark.SetParent(c.rt, false);
            goalMark.anchorMin = c.badgeRt.anchorMin; goalMark.anchorMax = c.badgeRt.anchorMax; goalMark.pivot = c.badgeRt.pivot;
            goalMark.anchoredPosition = c.badgeRt.anchoredPosition;
            goalMark.sizeDelta = c.badgeRt.sizeDelta * 1.1f;
            goalMark.localScale = Vector3.one;
            goalMark.SetAsLastSibling();
            goalMark.gameObject.SetActive(true);
        }
        else goalMark.gameObject.SetActive(false);
    }

    void TapGoal()
    {
        if (busy || goalIndex < 0 || goalIndex >= cards.Count) return;
        goalPop = 1f;
        HideHint();
        if (goalIndex != selected) Select(goalIndex);
        else { punch = 1f; MenuFeedback.Selection(); }
        EnsureVisible(goalIndex);
        cards[goalIndex].punch = 1f;
        cardsMoving = true;
    }

    void TickGoal(float dt)
    {
        if (goalPop <= 0f || goalRt == null) return;
        goalPop = Mathf.Max(0f, goalPop - dt * 3f);
        float s = 1f + 0.05f * Mathf.Sin(goalPop * Mathf.PI);
        goalRt.localScale = new Vector3(s, s, 1f);
    }

    // ------------------------------------------------------------------ pin

    // The big button moves left to make room for the pin when it shows (the pair stays centred).
    void PlacePrimary()
    {
        if (primaryRt == null) return;
        bool pin = pinRt != null && pinRt.gameObject.activeSelf;
        float shift = pin ? (PinGap + PinD) * 0.5f : 0f;
        primaryPos = primaryHome - new Vector2(shift, 0f);
        if (denyT <= 0f) primaryRt.anchoredPosition = primaryPos;
        if (pinRt != null) pinRt.anchoredPosition = new Vector2(primaryPos.x + PrimaryW * 0.5f + PinGap + PinD * 0.5f, primaryHome.y + (PrimaryH - PinD) * 0.5f);
    }

    void RefreshPin()
    {
        if (pinRt == null) return;
        bool show = false, on = false;
        if (selected >= 0 && selected < catalog.skins.Count)
        {
            CubeSkin sk = catalog.skins[selected];
            show = !OwnsSkin(sk.id) && !IsVideoSkin(sk) && !IsRescue(sk);
            on = show && PinnedGoal == sk.id;
        }
        if (pinRt.gameObject.activeSelf != show) { pinRt.gameObject.SetActive(show); PlacePrimary(); }
        if (!show) return;
        Color bg = on ? menu.good : Slate, fg = on ? Ink : Color.white;
        pinImg.color = bg;
        pinOuter.color = fg; pinMid.color = bg; pinDot.color = fg; pinText.color = fg;
    }

    void TogglePin()
    {
        if (busy || selected < 0) return;
        CubeSkin sk = catalog.skins[selected];
        if (OwnsSkin(sk.id) || IsRescue(sk)) return;
        bool was = PinnedGoal == sk.id;
        PinnedGoal = was ? "" : sk.id;
        if (!was)
        {
            MenuFeedback.Light();
            GameAudio.Play(Sfx.UiTap);
            Toast("GOAL SET!", menu.good);
            punch = 1f;
        }
        else
        {
            MenuFeedback.Selection();
            GameAudio.Play(Sfx.UiBack, 0.7f);
        }
        goalPop = 1f;
        RefreshAllCards();   // the target moves to its cell, the strip follows
        RefreshPin();
    }
}
