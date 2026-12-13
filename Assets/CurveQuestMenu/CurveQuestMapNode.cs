using System;
using CurveLevel.Quest;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A side quest on the journey map: a small floating 3D island (QuestIslandArt - the world's emblem on it) out toward the
/// map's edge beside its level, joined to the level by a dotted spur. Over it a glass bubble holds the next prize as a
/// MYSTERY ("?" - who is inside is only seen when the cage breaks; coins / diamond once the quest's friends are all free).
/// Under it the quest's name on a ribbon and its three ticket stubs, then the round timer. Locked (grey, padlock,
/// "AFTER LEVEL 5") until that level is cleared. Tap: into the quest's scene with a ticket; no ticket: a shake +
/// "BACK IN ..."; locked: a shake + "CLEAR LEVEL 5 FIRST". Prototype: only in DevBuild.On builds until CurveQuest.Official.
/// </summary>
public class CurveQuestMapNode : MonoBehaviour
{
    const float IslandSize = 178f, BubbleD = 70f;

    QuestDef def;
    TMP_FontAsset font;
    Func<bool> menuBusy;
    RectTransform root, island, bubble, ribbon, pill, badge, toast, shadowRt;
    RawImage islandImg;
    Image glow, bubbleImg, bubbleRing, prizeIcon, lockImg, ribbonImg, toastBg;
    TextMeshProUGUI mark, title, timer, toastText;
    float ribbonY;
    readonly Image[] stubs = new Image[CurveQuest.TicketsPerRound];
    readonly System.Collections.Generic.List<Image> spur = new System.Collections.Generic.List<Image>();
    float t, nextRefresh, shake, toastT, press, seed;
    int left;
    bool unlocked, going;

    /// <summary>Shown at all (the prototype gate): official, or a debug / Xcode build.</summary>
    public static bool Allowed => CurveQuest.Official || DevBuild.On;

    static bool CanLoad(QuestDef d)
    {
#if UNITY_EDITOR
        return System.IO.File.Exists(d.ScenePath);
#else
        return Application.CanStreamedLevelBeLoaded(d.scene);
#endif
    }

    /// <summary>Builds quest `d`'s stop at `spot` (map layer space) with a dotted spur from its level node at `from` (radius fromR).</summary>
    public static CurveQuestMapNode Create(RectTransform layer, QuestDef d, Vector2 spot, Vector2 from, float fromR, TMP_FontAsset font, Func<bool> busy)
    {
        if (!Allowed || d == null || !CanLoad(d)) return null;
        var rt = MainMenuController.NewRect(layer, "Quest_" + d.id);
        MainMenuController.Place(rt, Vector2.zero, spot, new Vector2(216f, 256f), new Vector2(0.5f, 0.5f));
        var n = rt.gameObject.AddComponent<CurveQuestMapNode>();
        n.def = d;
        n.root = rt;
        n.font = font;
        n.menuBusy = busy;
        n.seed = d.id.Length * 1.37f;
        n.BuildSpur(layer, from, fromR, spot);
        n.Build();
        rt.SetAsLastSibling();
        return n;
    }

    void BuildSpur(RectTransform layer, Vector2 from, float fromR, Vector2 to)
    {
        Vector2 d = to - from;
        float len = d.magnitude;
        if (len < 1f) return;
        Vector2 u = d / len;
        float a = fromR + 12f, b = len - IslandSize * 0.42f;
        for (float s = a; s <= b; s += 20f)
        {
            var dot = ChUI.Img(layer, "SpurDot", MenuIcons.Round, Color.white);
            MainMenuController.Place(dot.rectTransform, Vector2.zero, from + u * s, new Vector2(10f, 10f), new Vector2(0.5f, 0.5f));
            dot.raycastTarget = false;
            dot.rectTransform.SetAsFirstSibling();   // under the level stops and their chips
            spur.Add(dot);
        }
    }

    void Build()
    {
        // the whole stop is the button (bigger than the island, so a thumb finds it)
        var hit = ChUI.Img(root, "Hit", null, new Color(0f, 0f, 0f, 0f));
        MainMenuController.Stretch(hit.rectTransform);
        ChUI.Button(hit, Tap);
        var ps = hit.GetComponent<PressScale>(); if (ps != null) Destroy(ps);   // the island itself squashes (below)

        float islandY = 30f;
        glow = ChUI.Img(root, "Glow", ChallengeIcons.Glow, WithA(def.colour, 0f));
        ChUI.Place(glow.rectTransform, new Vector2(0f, islandY), new Vector2(300f, 300f));
        var sh = ChUI.Img(root, "Shadow", MenuIcons.Round, new Color(0f, 0f, 0f, 0.28f));
        shadowRt = sh.rectTransform;
        ChUI.Place(shadowRt, new Vector2(0f, islandY - IslandSize * 0.5f + 8f), new Vector2(IslandSize * 0.5f, 18f));

        island = ChUI.Rect(root, "Island");
        ChUI.Place(island, new Vector2(0f, islandY), new Vector2(IslandSize, IslandSize));
        islandImg = new GameObject("Art", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        islandImg.transform.SetParent(island, false);
        islandImg.raycastTarget = false;
        QuestIslandArt.Apply(islandImg, def);
        MainMenuController.Stretch(islandImg.rectTransform);

        // the mystery bubble floating over the island
        bubble = ChUI.Rect(root, "Bubble");
        ChUI.Place(bubble, new Vector2(52f, islandY + 82f), new Vector2(BubbleD, BubbleD));
        bubbleImg = ChUI.Img(bubble, "Glass", MenuIcons.Round, WithA(def.deep, 0.92f));
        MainMenuController.Stretch(bubbleImg.rectTransform);
        bubbleRing = ChUI.Img(bubble, "Ring", MenuIcons.Ring, WithA(def.colour, 1f));
        MainMenuController.Stretch(bubbleRing.rectTransform);
        var shine = ChUI.Img(bubble, "Shine", MenuIcons.Round, new Color(1f, 1f, 1f, 0.35f));
        ChUI.Place(shine.rectTransform, new Vector2(-BubbleD * 0.2f, BubbleD * 0.22f), new Vector2(BubbleD * 0.22f, BubbleD * 0.14f));
        shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 35f);
        mark = ChUI.Text(bubble, "Mark", font, 50f, Color.white);
        MainMenuController.Stretch(mark.rectTransform);
        mark.rectTransform.offsetMin = new Vector2(0f, 2f);
        mark.text = "?";
        mark.outlineWidth = 0.22f;
        mark.outlineColor = new Color32(40, 10, 50, 255);
        prizeIcon = ChUI.Img(bubble, "Prize", MenuIcons.Coin, Color.white);
        ChUI.Place(prizeIcon.rectTransform, Vector2.zero, new Vector2(BubbleD * 0.56f, BubbleD * 0.56f));
        prizeIcon.preserveAspect = true;
        lockImg = ChUI.Img(bubble, "Lock", MenuIcons.Lock, new Color(1f, 1f, 1f, 0.9f));
        ChUI.Place(lockImg.rectTransform, Vector2.zero, new Vector2(BubbleD * 0.5f, BubbleD * 0.5f));
        lockImg.preserveAspect = true;

        // NEW
        var bd = ChUI.Pill(bubble, "New", new Color(1f, 0.33f, 0.42f, 1f), 26f);
        badge = bd.rectTransform;
        ChUI.Place(badge, new Vector2(1f, 1f), new Vector2(6f, -2f), new Vector2(54f, 26f), new Vector2(0.5f, 0.5f));
        badge.localRotation = Quaternion.Euler(0f, 0f, -14f);
        var bt = ChUI.Text(badge, "Label", font, 16f, Color.white);
        MainMenuController.Stretch(bt.rectTransform);
        bt.rectTransform.offsetMin = new Vector2(0f, 1f);
        bt.text = "NEW";

        // the name ribbon + ticket stubs + timer under the island
        ribbonY = islandY - IslandSize * 0.5f - 6f;
        ribbonImg = ChUI.Pill(root, "Ribbon", def.colour, 38f);
        ribbon = ribbonImg.rectTransform;
        title = ChUI.Text(ribbon, "Title", font, 22f, new Color(0.12f, 0.05f, 0.1f, 1f));
        MainMenuController.Stretch(title.rectTransform);
        title.rectTransform.offsetMin = new Vector2(0f, 1f);
        title.text = def.title;
        title.characterSpacing = 3f;
        title.ForceMeshUpdate();
        ChUI.Place(ribbon, new Vector2(0f, ribbonY), new Vector2(title.preferredWidth + 34f, 38f));

        var p = ChUI.Pill(root, "Tickets", new Color(0.08f, 0.04f, 0.12f, 0.92f), 30f);
        pill = p.rectTransform;
        ChUI.Place(pill, new Vector2(0f, ribbonY - 34f), new Vector2(112f, 30f));
        for (int i = 0; i < stubs.Length; i++)
        {
            stubs[i] = ChUI.Img(pill, "Stub" + i, CurveQuestArt.Ticket, ChUI.Gold);
            ChUI.Place(stubs[i].rectTransform, new Vector2((i - 1) * 32f, 0f), new Vector2(28f, 19f));
        }
        timer = ChUI.Text(root, "Timer", font, 17f, Color.white);
        ChUI.Place(timer.rectTransform, new Vector2(0f, ribbonY - 64f), new Vector2(240f, 24f));
        timer.outlineWidth = 0.3f;
        timer.outlineColor = new Color32(20, 6, 26, 255);
        timer.raycastTarget = false;

        // a toast over the island (no tickets / locked)
        toastBg = ChUI.Pill(root, "Toast", new Color(1f, 0.42f, 0.5f, 1f), 36f);
        toast = toastBg.rectTransform;
        ChUI.Place(toast, new Vector2(0f, islandY + 10f), new Vector2(220f, 36f));
        toastText = ChUI.Text(toast, "Label", font, 18f, Color.white);
        MainMenuController.Stretch(toastText.rectTransform);
        toastText.rectTransform.offsetMin = new Vector2(0f, 1f);
        toast.gameObject.SetActive(false);
    }

    static Color WithA(Color c, float a) { c.a = a; return c; }

    void Tap()
    {
        if (going || CurveLoader.Busy) return;
        if (menuBusy != null && menuBusy()) return;
        press = 1f;
        if (!unlocked) { Toast("CLEAR LEVEL " + def.afterLevel + " FIRST"); return; }
        if (CurveQuest.Peek(def, () => CurveQuest.TicketsLeft) <= 0) { Toast("BACK IN " + Short(CurveQuest.Peek(def, () => CurveQuest.UntilNextRound))); return; }
        going = true;
        Telemetry.Event("curve_quest_menu_tap", ("quest", def.id), ("tickets", CurveQuest.Peek(def, () => CurveQuest.TicketsLeft)), ("rescues", CurveQuest.Peek(def, () => CurveQuest.Rescues)));
        Open(def);
    }

    void Toast(string text)
    {
        shake = 1f;
        toastT = 2f;
        toast.gameObject.SetActive(true);
        toastText.text = text;
        toastText.ForceMeshUpdate();
        toast.sizeDelta = new Vector2(toastText.preferredWidth + 30f, 36f);
        Haptics.LightImpact();
    }

    /// <summary>Into a quest's scene (in the editor also when it is not in the build list). Null = the original curve.</summary>
    public static void Open(QuestDef d = null)
    {
        d = d ?? CurveQuest.Quests[0];
        CurveQuest.Active = d;
        SaveSystem.Flush();
#if UNITY_EDITOR
        if (!Application.CanStreamedLevelBeLoaded(d.scene))
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(d.ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        // the quest loading screen (the Totem round the red [] loop while the scene loads; CurveLoader), else the same
        // fade-to-black background load as every other scene switch (no frozen map frame on a phone)
        if (CurveLoader.Busy || CurveLoader.Go(d)) return;
        if (!MenuLoader.Load(d.scene, null)) SceneManager.LoadScene(d.scene);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        if (t >= nextRefresh)
        {
            nextRefresh = t + 1f;
            left = CurveQuest.Peek(def, () => CurveQuest.TicketsLeft);
            unlocked = CurveQuest.Peek(def, () => CurveQuest.Unlocked);
            bool full = left >= CurveQuest.TicketsPerRound;
            CurveQuest.Reward r = CurveQuest.Peek(def, () => CurveQuest.NextReward);
            bool mystery = r.kind == CurveQuest.Kind.Character && !r.duplicate;
            if (!unlocked) { timer.text = "AFTER LEVEL " + def.afterLevel; timer.color = new Color(0.9f, 0.9f, 0.95f, 1f); }
            else if (left <= 0) { timer.text = "BACK IN " + Short(CurveQuest.Peek(def, () => CurveQuest.UntilNextRound)); timer.color = Color.white; }
            else if (full) { timer.text = mystery ? "WHO'S INSIDE?" : "TREASURE!"; timer.color = ChUI.Gold; }
            else { timer.text = "+" + CurveQuest.TicketsPerRound + " IN " + Short(CurveQuest.Peek(def, () => CurveQuest.UntilNextRound)); timer.color = Color.white; }
            pill.gameObject.SetActive(unlocked);
            // locked: no ticket stubs, so the "AFTER LEVEL n" line sits right under the ribbon
            timer.rectTransform.anchoredPosition = new Vector2(0f, ribbonY - (unlocked ? 64f : 34f));
            for (int i = 0; i < stubs.Length; i++) stubs[i].color = i < left ? ChUI.Gold : new Color(1f, 1f, 1f, 0.18f);
            badge.gameObject.SetActive(unlocked && !CurveQuest.Peek(def, () => CurveQuest.Seen));
            lockImg.gameObject.SetActive(!unlocked);
            mark.gameObject.SetActive(unlocked && mystery);
            prizeIcon.gameObject.SetActive(unlocked && !mystery);
            prizeIcon.sprite = r.kind == CurveQuest.Kind.Diamonds ? ChUI.Gem : MenuIcons.Coin;
            islandImg.color = unlocked ? Color.white : new Color(0.5f, 0.5f, 0.56f, 1f);
            ribbonImg.color = unlocked ? def.colour : new Color(0.55f, 0.55f, 0.62f, 1f);
            bubbleRing.color = unlocked ? def.colour : new Color(0.7f, 0.7f, 0.75f, 1f);
            foreach (Image d in spur) d.color = unlocked ? WithA(Color.Lerp(def.colour, Color.white, 0.35f), 0.9f) : new Color(1f, 1f, 1f, 0.3f);
        }

        bool live = unlocked && left > 0;
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 3f + seed);
        glow.color = WithA(def.colour, live ? 0.18f + 0.22f * pulse : 0f);
        // the island floats; its shadow breathes with it; the bubble bobs and the "?" wiggles now and then
        float bob = Mathf.Sin(t * 1.4f + seed) * 6f;
        press = Mathf.MoveTowards(press, 0f, dt * 5f);
        shake = Mathf.MoveTowards(shake, 0f, dt * 2.5f);
        float sq = Mathf.Sin(press * Mathf.PI) * 0.1f;
        island.anchoredPosition = new Vector2(Mathf.Sin(t * 60f) * 9f * shake, 30f + bob);
        island.localScale = new Vector3(1f + sq, 1f - sq, 1f);
        float sh = 1f - bob / 40f;
        shadowRt.localScale = new Vector3(sh, sh, 1f);
        float w = Mathf.Repeat(t + seed, 3.4f);
        float wiggle = live && w < 0.5f ? Mathf.Sin(w * 34f) * 9f * (1f - w / 0.5f) : 0f;
        bubble.anchoredPosition = new Vector2(52f, 30f + 82f + bob * 1.4f + Mathf.Sin(t * 2.1f + seed) * 3f);
        bubble.localRotation = Quaternion.Euler(0f, 0f, wiggle);
        bubble.localScale = Vector3.one * (live ? 1f + 0.05f * pulse : 1f);
        if (toastT > 0f) { toastT -= dt; if (toastT <= 0f) toast.gameObject.SetActive(false); }
        // the spur's dots run toward the island while it waits for you
        for (int i = 0; i < spur.Count; i++)
        {
            float k = Mathf.Repeat(t * 1.6f - i * 0.18f, 1f);
            spur[i].rectTransform.localScale = Vector3.one * (live ? 0.8f + 0.5f * Mathf.Max(0f, 1f - k * 3f) : 0.8f);
        }
    }

    /// <summary>"1D 04H" / "14H 09M" / "09:58".</summary>
    static string Short(TimeSpan t)
    {
        if (t.TotalDays >= 1) return (int)t.TotalDays + "D " + t.Hours.ToString("00") + "H";
        if (t.TotalHours >= 1) return t.Hours + "H " + t.Minutes.ToString("00") + "M";
        return t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
    }
}
