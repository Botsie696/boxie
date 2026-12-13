using System.Collections.Generic;
using CurveLevel.Quest;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 2026-12-12 (user: "add to shop in a different section from shop, create tabs (please ensure great UI), and it can show
/// rare unlocked characters"). The sheet's head gets a two-way tab bar: SHOP (every coin / diamond / video character) and
/// RESCUE (the Emoji Squad + Gadget Crew, skin ids emo_*: only ever freed from a cage in the curve Rescue Quest, never sold).
///   TAB BAR     a dark track with a sliding pill (gold under SHOP, violet under RESCUE); RESCUE shows a cage and its
///               "3/14" freed count, and a pink dot while a freed character has not been looked at yet.
///   RESCUE      the goal strip turns into the RESCUE FINDS banner (cage, "FREE THEM FROM CAGES", freed count and bar);
///               locked cells keep their full-colour art (rare finds to show off) with a violet cage tag naming its quest and a
///               lock; the big button reads FIND IN RESCUE (a hint toast, never a purchase). Freed ones equip as usual.
///               Volt is SUPER RARE (cyan ring, chip, last cage).
/// Cards stay one per catalog entry (cards[i] = catalog.skins[i]); a tab only hides the other tab's cards and packs the
/// rest into grid slots (SlotOf).
/// </summary>
public partial class ShopController
{
    const float TabH = 84f, TabGap = 16f, HeadExtra = TabH + TabGap;
    static readonly Color Violet = new Color(0.69f, 0.45f, 1f, 1f);
    static readonly Color VioletDeep = new Color(0.17f, 0.1f, 0.31f, 1f);
    static readonly Color VioletTag = new Color(0.33f, 0.18f, 0.55f, 1f);
    static readonly Color SuperRareCol = new Color(0.49f, 0.98f, 1f, 1f);
    const string SeenKey = "shop_rescue_seen";

    int tab;                                   // 0 SHOP, 1 RESCUE
    readonly List<int> order = new List<int>(); // catalog indices shown in this tab, in grid order
    int[] slotOf;                              // catalog index -> grid slot (-1 = the other tab)

    RectTransform tabBarRt, tabHiRt, rescueRt, rescueFillRt, tabCountRt;
    Image tabHi, tabDot, rescueRim, shopTabIcon, rescueTabIcon;
    TextMeshProUGUI tabShopText, tabRescueText, tabCountText, rescueLabel, rescueName, rescueCount;
    float tabHiK = -1f, tabPop;

    public static bool IsRescue(CubeSkin sk) => sk != null && CurveQuest.IsRescueSkin(sk.id);
    int SlotOf(int i) => slotOf != null && i >= 0 && i < slotOf.Length ? slotOf[i] : i;
    int VisibleCount => slotOf != null ? order.Count : cards.Count;
    bool InTab(int i) => SlotOf(i) >= 0;

    int RescueOwned()
    {
        int n = 0;
        foreach (string id in CurveQuest.RescueSkins) if (OwnsSkin(id)) n++;
        return n;
    }

    // ------------------------------------------------------------------ build

    void BuildTabs()
    {
        Image track = MainMenuController.NewImage(sheetRt, "Tabs", MenuIcons.Pill, new Color(0.05f, 0.06f, 0.13f, 1f));
        track.pixelsPerUnitMultiplier = 32f / (TabH * 0.5f);
        tabBarRt = track.rectTransform;
        tabBarRt.anchorMin = new Vector2(0f, 1f); tabBarRt.anchorMax = new Vector2(1f, 1f); tabBarRt.pivot = new Vector2(0.5f, 1f);

        tabHi = MainMenuController.NewImage(tabBarRt, "Pill", MenuIcons.Pill, menu.good);
        tabHi.pixelsPerUnitMultiplier = 32f / ((TabH - 12f) * 0.5f);
        tabHi.raycastTarget = false;
        tabHiRt = tabHi.rectTransform;

        tabShopText = TabButton(0, "SHOP", MenuIcons.Coin, out shopTabIcon);
        tabRescueText = TabButton(1, "RESCUE", CurveQuestArt.CageBars, out rescueTabIcon);

        // the freed count chip after RESCUE, and the pink "new find" dot
        Image chip = MainMenuController.NewImage(tabRescueText.transform.parent, "Count", MenuIcons.Pill, new Color(0f, 0f, 0f, 0.28f));
        chip.pixelsPerUnitMultiplier = 32f / 17f;
        chip.raycastTarget = false;
        tabCountRt = chip.rectTransform;
        tabCountText = menu.NewText(tabCountRt, "Label", menu.TitleFont, 22f, Color.white, TextAlignmentOptions.Center);
        MainMenuController.Stretch(tabCountText.rectTransform);
        tabDot = MainMenuController.NewImage(tabRescueText.transform.parent, "New", MenuIcons.Round, new Color(1f, 0.33f, 0.6f, 1f));
        tabDot.raycastTarget = false;
    }

    TextMeshProUGUI TabButton(int t, string label, Sprite icon, out Image iconImg)
    {
        Image hit = MainMenuController.NewImage(tabBarRt, label, null, new Color(0f, 0f, 0f, 0f));
        RectTransform rt = hit.rectTransform;
        rt.anchorMin = new Vector2(t * 0.5f, 0f); rt.anchorMax = new Vector2(t * 0.5f + 0.5f, 1f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var btn = hit.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => SetTab(t, true));
        iconImg = MainMenuController.NewImage(rt, "Icon", icon, Color.white);
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        TextMeshProUGUI txt = menu.NewText(rt, "Label", menu.TitleFont, 34f, Color.white, TextAlignmentOptions.Center);
        txt.characterSpacing = 5f;
        txt.text = label;
        return txt;
    }

    void BuildRescueBanner()
    {
        Image card = MainMenuController.NewImage(sheetRt, "RescueFinds", MenuIcons.Pill, VioletDeep);
        card.pixelsPerUnitMultiplier = 32f / 28f;
        rescueRt = card.rectTransform;
        rescueRt.anchorMin = new Vector2(0f, 1f); rescueRt.anchorMax = new Vector2(1f, 1f); rescueRt.pivot = new Vector2(0.5f, 0.5f);
        var btn = card.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => { tabPop = 1f; MenuFeedback.Selection(); Toast("FREE THEM IN THE RESCUE QUEST!", Violet); });
        rescueRim = MainMenuController.NewImage(rescueRt, "Rim", MenuIcons.Ring, WithAlpha(Violet, 0.5f));
        rescueRim.pixelsPerUnitMultiplier = 32f / 28f;
        rescueRim.raycastTarget = false;
        MainMenuController.Stretch(rescueRim.rectTransform);

        // a little golden cage in a violet window
        Image win = MainMenuController.NewImage(rescueRt, "Window", MenuIcons.Pill, new Color(0.26f, 0.15f, 0.44f, 1f));
        win.pixelsPerUnitMultiplier = 32f / 20f;
        win.raycastTarget = false;
        MainMenuController.Place(win.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(88f, 88f), new Vector2(0f, 0.5f));
        Image cage = MainMenuController.NewImage(win.rectTransform, "Cage", CurveQuestArt.CageBars, Color.white);
        cage.preserveAspect = true;
        cage.raycastTarget = false;
        MainMenuController.Place(cage.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(70f, 74f), new Vector2(0.5f, 0.5f));

        rescueLabel = menu.NewText(rescueRt, "Label", menu.BodyFont, 21f, Violet, TextAlignmentOptions.Left);
        rescueLabel.characterSpacing = 5f;
        rescueLabel.fontStyle = FontStyles.Bold;
        MainMenuController.Place(rescueLabel.rectTransform, new Vector2(0f, 1f), new Vector2(116f, -12f), new Vector2(440f, 28f), new Vector2(0f, 1f));
        rescueName = menu.NewText(rescueRt, "Name", menu.TitleFont, 32f, Color.white, TextAlignmentOptions.Left);
        rescueName.enableAutoSizing = true; rescueName.fontSizeMin = 20f; rescueName.fontSizeMax = 32f;
        RectTransform n = rescueName.rectTransform;
        n.anchorMin = new Vector2(0f, 0.5f); n.anchorMax = new Vector2(1f, 0.5f); n.pivot = new Vector2(0f, 0.5f);
        n.offsetMin = new Vector2(116f, -19f); n.offsetMax = new Vector2(-200f, 25f);
        rescueCount = menu.NewText(rescueRt, "Count", menu.TitleFont, 30f, Color.white, TextAlignmentOptions.Right);
        rescueCount.richText = true;
        MainMenuController.Place(rescueCount.rectTransform, new Vector2(1f, 0.5f), new Vector2(-20f, 3f), new Vector2(190f, 40f), new Vector2(1f, 0.5f));

        Image track = MainMenuController.NewImage(rescueRt, "Track", MenuIcons.Pill, new Color(0.07f, 0.04f, 0.14f, 1f));
        track.pixelsPerUnitMultiplier = 32f / 7f;
        track.raycastTarget = false;
        RectTransform tr = track.rectTransform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = new Vector2(1f, 0f); tr.pivot = new Vector2(0.5f, 0f);
        tr.offsetMin = new Vector2(116f, 14f); tr.offsetMax = new Vector2(-20f, 28f);
        Image fill = MainMenuController.NewImage(tr, "Fill", MenuIcons.Pill, Violet);
        fill.pixelsPerUnitMultiplier = 32f / 7f;
        fill.raycastTarget = false;
        rescueFillRt = fill.rectTransform;
        rescueFillRt.anchorMin = Vector2.zero; rescueFillRt.anchorMax = new Vector2(0.5f, 1f);
        rescueFillRt.offsetMin = rescueFillRt.offsetMax = Vector2.zero;
        rescueRt.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ tab state

    void RebuildOrder()
    {
        order.Clear();
        if (slotOf == null || slotOf.Length != catalog.skins.Count) slotOf = new int[catalog.skins.Count];
        for (int i = 0; i < catalog.skins.Count; i++)
        {
            bool mine = IsRescue(catalog.skins[i]) == (tab == 1);
            slotOf[i] = mine ? order.Count : -1;
            if (mine) order.Add(i);
        }
        // the RESCUE tab runs in cage order (rarest last), not by price
        if (tab == 1)
        {
            order.Sort((a, b) => CurveQuest.RescueNumberOf(catalog.skins[a].id).CompareTo(CurveQuest.RescueNumberOf(catalog.skins[b].id)));
            for (int k = 0; k < order.Count; k++) slotOf[order[k]] = k;
        }
    }

    void ApplyTabVisibility()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            bool on = InTab(i);
            if (cards[i].rt.gameObject.activeSelf != on) cards[i].rt.gameObject.SetActive(on);
            if (on && catalog.skins[i].id == CurveQuest.SuperRare) cards[i].ring.color = WithAlpha(SuperRareCol, 0.9f);
        }
        if (goalRt != null) goalRt.gameObject.SetActive(tab == 0);
        if (rescueRt != null) rescueRt.gameObject.SetActive(tab == 1);
        if (tab == 1 && goalMark != null) goalMark.gameObject.SetActive(false);
        RefreshTabs();
        RefreshRescueBanner();
    }

    void SetTab(int t, bool tapped)
    {
        if (busy) return;
        if (t == tab) { if (tapped) { tabPop = 1f; MenuFeedback.Selection(); } return; }
        tab = t;
        RebuildOrder();
        ApplyTabVisibility();
        Layout();
        int eq = catalog.IndexOf(SaveSystem.EquippedSkin);
        int pick = InTab(eq) ? eq : order.Count > 0 ? order[0] : -1;
        if (t == 1) PlayerPrefs.SetInt(SeenKey, RescueOwned());
        if (pick >= 0)
        {
            if (selected >= 0 && selected < cards.Count) cards[selected].sel.gameObject.SetActive(false);
            selected = -1;
            Select(pick);
            ScrollToCell(pick);
        }
        RefreshAllCards();
        RefreshCollection();
        StartAppear();
        RefreshTabs();
        tabPop = 1f;
        if (tapped) { MenuFeedback.Light(); GameAudio.Play(Sfx.UiTap); }
    }

    void LayoutTabs(float headL, float headR, float headTop)
    {
        tabBarRt.offsetMin = new Vector2(headL, -headTop - TabH);
        tabBarRt.offsetMax = new Vector2(-headR, -headTop);
        float y = -headTop - HeadExtra;
        rescueRt.offsetMin = new Vector2(headL, y - GoalH);
        rescueRt.offsetMax = new Vector2(-headR, y);
        tabHiK = -1f;   // snap the pill
        RefreshTabs();
    }

    void RefreshTabs()
    {
        if (tabBarRt == null) return;
        int have = RescueOwned(), all = CurveQuest.RescueSkins.Length;
        tabCountText.SetText(have + "/" + all);
        tabDot.gameObject.SetActive(tab == 0 && have > PlayerPrefs.GetInt(SeenKey, 0));
        PlaceTabContents(tabShopText, shopTabIcon, null, 40f, 40f);
        PlaceTabContents(tabRescueText, rescueTabIcon, tabCountRt, 40f * CurveQuestArt.Aspect + 2f, 46f);
        Color on = Ink, off = new Color(1f, 1f, 1f, 0.72f);
        tabShopText.color = tab == 0 ? on : off;
        tabRescueText.color = tab == 1 ? Color.white : off;
        shopTabIcon.color = tab == 0 ? Color.white : new Color(1f, 1f, 1f, 0.7f);
        rescueTabIcon.color = tab == 1 ? Color.white : new Color(1f, 1f, 1f, 0.7f);
        tabCountText.color = tab == 1 ? Color.white : new Color(1f, 1f, 1f, 0.7f);
        tabCountRt.GetComponent<Image>().color = tab == 1 ? new Color(0f, 0f, 0f, 0.3f) : new Color(1f, 1f, 1f, 0.1f);
        tabHi.color = tab == 0 ? menu.good : Violet;
        TickTabs(0f);
    }

    // icon + label (+ count chip) centred as one group in their half
    void PlaceTabContents(TextMeshProUGUI txt, Image icon, RectTransform chip, float iw, float ih)
    {
        txt.ForceMeshUpdate();
        float tw = txt.preferredWidth, gap = 12f, cw = 0f;
        if (chip != null) { tabCountText.ForceMeshUpdate(); cw = tabCountText.preferredWidth + 26f; }
        float total = iw + gap + tw + (chip != null ? 12f + cw : 0f), x = -total * 0.5f;
        MainMenuController.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + iw * 0.5f, 1f), new Vector2(iw, ih), new Vector2(0.5f, 0.5f));
        x += iw + gap;
        MainMenuController.Place(txt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + tw * 0.5f, 1f), new Vector2(tw + 4f, TabH), new Vector2(0.5f, 0.5f));
        x += tw;
        if (chip != null)
        {
            MainMenuController.Place(chip, new Vector2(0.5f, 0.5f), new Vector2(x + 12f + cw * 0.5f, 0f), new Vector2(cw, 38f), new Vector2(0.5f, 0.5f));
            MainMenuController.Place(tabDot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + 12f + cw - 2f, 18f), new Vector2(18f, 18f), new Vector2(0.5f, 0.5f));
        }
    }

    // the pill glides under the chosen tab with a little overshoot; a tap pops it
    void TickTabs(float dt)
    {
        TickMystery();
        if (tabBarRt == null) return;
        float w = tabBarRt.rect.width;
        if (w < 10f) return;
        float target = tab;
        tabHiK = tabHiK < 0f ? target : dt <= 0f ? tabHiK : Mathf.Lerp(tabHiK, target, 1f - Mathf.Exp(-dt * 16f));
        if (Mathf.Abs(tabHiK - target) < 0.002f) tabHiK = target;
        tabPop = Mathf.Max(0f, tabPop - dt * 4f);
        float half = (w - 12f) * 0.5f, sc = 1f + 0.05f * Mathf.Sin(tabPop * Mathf.PI);
        tabHiRt.anchorMin = tabHiRt.anchorMax = new Vector2(0f, 0.5f);
        tabHiRt.pivot = new Vector2(0.5f, 0.5f);
        tabHiRt.sizeDelta = new Vector2(half, TabH - 12f);
        tabHiRt.anchoredPosition = new Vector2(6f + half * 0.5f + tabHiK * half, 0f);
        tabHiRt.localScale = new Vector3(sc, sc, 1f);
        if (tabDot.gameObject.activeSelf)
        {
            float d = 1f + 0.18f * Mathf.Sin(stageTime * 6f);
            tabDot.rectTransform.localScale = new Vector3(d, d, 1f);
        }
    }

    void RefreshRescueBanner()
    {
        if (rescueRt == null) return;
        int have = RescueOwned(), all = CurveQuest.RescueSkins.Length;
        bool done = have >= all;
        rescueLabel.text = done ? "ALL RESCUED!" : "RESCUE FINDS";
        rescueLabel.color = done ? Green : Violet;
        rescueName.text = done ? "THE WHOLE SQUAD IS FREE" : "FREE THEM FROM CAGES";
        rescueCount.SetText("<color=#FFFFFF>" + have + "</color><color=#FFFFFF90> / " + all + "</color>");
        rescueFillRt.anchorMax = new Vector2(Mathf.Max(0.035f, have / (float)all), 1f);
        rescueFillRt.GetComponent<Image>().color = done ? Green : Violet;
        rescueRim.color = WithAlpha(done ? Green : Violet, 0.5f);
    }

    // ------------------------------------------------------------------ mystery: a rescue find stays hidden until it is freed

    static readonly Color MysteryInk = new Color(0.1f, 0.05f, 0.2f, 1f);   // the card portrait as a dark silhouette
    RectTransform mysteryRt;
    TextMeshProUGUI mysteryMark;
    Image mysteryGlow;

    // Locked rescue find selected: the showroom keeps its secret - no character, a glowing "?" on the pedestal instead.
    void ApplyMystery(CubeSkin sk)
    {
        bool on = IsRescue(sk) && !OwnsSkin(sk.id);
        if (on)
        {
            if (character != null) character.SetActive(false);
            if (attached != null) attached.SetActive(false);
            subjectRenderer.enabled = false;
            nameText.text = "MYSTERY FRIEND";
            QuestDef home = CurveQuest.QuestOf(sk.id);
            tagText.text = home != null ? "Waiting in a cage on " + home.title : "Waiting in a rescue cage";
        }
        if (mysteryRt == null)
        {
            if (!on) return;
            mysteryRt = MainMenuController.NewRect(root, "Mystery");
            mysteryRt.anchorMin = mysteryRt.anchorMax = Vector2.zero;
            mysteryGlow = MainMenuController.NewImage(mysteryRt, "Glow", ChallengeIcons.Glow, WithAlpha(Violet, 0.55f));
            mysteryGlow.raycastTarget = false;
            MainMenuController.Place(mysteryGlow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 520f), new Vector2(0.5f, 0.5f));
            mysteryMark = menu.NewText(mysteryRt, "Mark", menu.TitleFont, 300f, Color.white, TextAlignmentOptions.Center);
            mysteryMark.text = "?";
            mysteryMark.raycastTarget = false;
            mysteryMark.outlineWidth = 0.18f;
            mysteryMark.outlineColor = new Color32(70, 30, 120, 255);
            MainMenuController.Place(mysteryMark.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 400f), new Vector2(0.5f, 0.5f));
            mysteryRt.SetSiblingIndex(stageImage.transform.GetSiblingIndex() + 1);
        }
        mysteryRt.gameObject.SetActive(on);
        if (on)
        {
            bool super = sk.id == CurveQuest.SuperRare;
            mysteryGlow.color = WithAlpha(super ? SuperRareCol : Violet, 0.55f);
            mysteryRt.anchoredPosition = toastBase + new Vector2(0f, -30f);
            mysteryRt.sizeDelta = new Vector2(400f, 400f);
        }
    }

    void TickMystery()
    {
        if (mysteryRt == null || !mysteryRt.gameObject.activeSelf) return;
        float b = 1f + 0.06f * Mathf.Sin(stageTime * 2.6f);
        mysteryMark.rectTransform.localScale = new Vector3(b, b, 1f);
        mysteryMark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(stageTime * 1.7f));
        float g = 0.9f + 0.15f * Mathf.Sin(stageTime * 3.3f);
        mysteryGlow.rectTransform.localScale = new Vector3(g, g, 1f);
    }

    // ------------------------------------------------------------------ cells / button for a character still in its cage

    void RefreshRescueCard(Card c, CubeSkin sk, float s, int i)
    {
        bool super = sk.id == CurveQuest.SuperRare;
        c.frame.color = TileDim;
        c.name.color = new Color(1f, 1f, 1f, 0.85f);
        c.tag.color = super ? new Color(0.08f, 0.36f, 0.42f, 1f) : VioletTag;
        QuestDef home = CurveQuest.QuestOf(sk.id);
        c.price.text = super ? "SUPER RARE" : home != null ? home.shortName : "RESCUE";
        c.price.color = Color.white;
        c.price.fontSize = (super ? 19f : 21f) * s;
        c.price.characterSpacing = 2f;
        c.spark.gameObject.SetActive(false);
        c.fill.gameObject.SetActive(false);
        c.coin.gameObject.SetActive(true);
        c.coin.sprite = CurveQuestArt.CageBars;
        c.coin.color = Color.white;
        float tagW = c.tag.rectTransform.sizeDelta.x, tagH = c.tag.rectTransform.sizeDelta.y;
        float ih = Mathf.Round(32f * s), iw = ih * CurveQuestArt.Aspect, gap = 6f * s;
        c.price.ForceMeshUpdate();
        float w = c.price.preferredWidth, total = iw + gap + w;
        MainMenuController.Place(c.coin.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-total * 0.5f + iw * 0.5f, 1f), new Vector2(iw, ih), new Vector2(0.5f, 0.5f));
        MainMenuController.Place(c.price.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((iw + gap) * 0.5f, 1f), new Vector2(tagW, tagH), new Vector2(0.5f, 0.5f));

        c.badge.gameObject.SetActive(true);
        float bd = c.badgeRt.sizeDelta.x;
        c.badge.color = new Color(0.1f, 0.05f, 0.2f, 0.88f);
        c.badgeIcon.sprite = MenuIcons.Lock; c.badgeIcon.color = new Color(1f, 1f, 1f, 0.85f);
        MainMenuController.Place(c.badgeIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(bd * 0.56f, bd * 0.56f), new Vector2(0.5f, 0.5f));
        c.sel.gameObject.SetActive(i == selected);
        c.sel.color = super ? SuperRareCol : Color.Lerp(Violet, Color.white, 0.4f);
    }

    void PrimaryForRescue(CubeSkin sk)
    {
        bool super = sk.id == CurveQuest.SuperRare;
        primaryImg.color = super ? new Color(0.1f, 0.42f, 0.5f, 1f) : VioletTag;
        primaryLabel.color = Color.white;
        primaryLabel.fontSize = 44f;
        primaryLabel.SetText("FIND IN RESCUE");
        primaryLabel.rectTransform.offsetMin = new Vector2(0f, 4f);
        primaryLabel.rectTransform.offsetMax = new Vector2(0f, -34f);
        primarySub.gameObject.SetActive(true);
        primarySub.color = new Color(1f, 1f, 1f, 0.7f);
        QuestDef home = CurveQuest.QuestOf(sk.id);
        primarySub.text = home == null ? "ONLY FROM A RESCUE CAGE"
                        : (super ? "SUPER RARE  ·  " : "") + home.title + "  ·  AFTER LEVEL " + home.afterLevel;
    }

    void RescueTapped(CubeSkin sk)
    {
        punch = 1f;
        tabPop = 1f;
        MenuFeedback.Light();
        GameAudio.Play(Sfx.UiTap);
        QuestDef home = CurveQuest.QuestOf(sk.id);
        Toast(home != null ? "FREE IT ON " + home.title + "!" : "FREE IT IN A RESCUE QUEST!", Violet);
    }

    // tests (ShopGridShots / MCP)
    public void DebugSetTab(int t) => SetTab(t, false);
    public int DebugTab => tab;
}
