using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The difficulty pop-up (3.12 selector), built in code on its own canvas (sorting 400) and destroyed on close.
/// AUTO / EASY / MEDIUM / HARD / ULTRA, the player's 0-10 level, run stats, DONE. Used by the main menu and the pause.
/// </summary>
public static class DifficultyPanel312
{
    static GameObject open;
    static readonly Color Good = new Color(1f, 0.79f, 0.27f, 1f);
    static readonly Color Dark = new Color(0.13f, 0.08f, 0.02f, 1f);

    public static bool IsOpen => open != null;

    public static void Open(TMP_FontAsset big, TMP_FontAsset body, bool inGame, Action onClose = null)
    {
        bool unlockChanged = false;
        if (open != null) return;
        var go = new GameObject("DifficultyPanel312", typeof(RectTransform));
        open = go;
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        void Close()
        {
            if (open == null) return;
            UnityEngine.Object.Destroy(open);
            open = null;
            MenuFeedback.Light();
            onClose?.Invoke();
            // the menu builds its bands (locks) once: rebuild it so UNLOCK ALL shows at once (in a run it applies at the menu)
            if (unlockChanged && !inGame) UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }

        Image dim = MainMenuController.NewImage(go.transform, "Dim", null, new Color(0f, 0f, 0f, 0.72f));
        MainMenuController.Stretch(dim.rectTransform);
        var dimBtn = dim.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(Close);

        const float W = 940f, H = 1420f;
        Image card = MainMenuController.NewImage(go.transform, "Card", MenuIcons.Pill, new Color(0.06f, 0.08f, 0.16f, 0.98f));
        card.type = Image.Type.Sliced;
        card.pixelsPerUnitMultiplier = 32f / 48f;
        RectTransform c = card.rectTransform;
        MainMenuController.Place(c, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H), new Vector2(0.5f, 0.5f));
        card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // taps on the card do not close

        var title = Text(c, "Title", big, 58f, Color.white);
        Top(title.rectTransform, -80f, new Vector2(W, 80f));
        title.text = "DIFFICULTY";
        title.characterSpacing = 8f;

        var rows = new Image[5];
        var names = new TextMeshProUGUI[5];
        var blurbs = new TextMeshProUGUI[5];
        void Paint()
        {
            DifficultyMode312 sel = DifficultySettings312.Mode;
            for (int i = 0; i < 5; i++)
            {
                bool on = (int)sel == i;
                rows[i].color = on ? Good : new Color(1f, 1f, 1f, 0.08f);
                names[i].color = on ? Dark : Color.white;
                blurbs[i].color = on ? new Color(Dark.r, Dark.g, Dark.b, 0.75f) : new Color(1f, 1f, 1f, 0.55f);
            }
        }
        for (int i = 0; i < 5; i++)
        {
            var mode = (DifficultyMode312)i;
            Image row = MainMenuController.NewImage(c, "Row" + mode, MenuIcons.Pill, Color.white);
            row.type = Image.Type.Sliced;
            row.pixelsPerUnitMultiplier = 32f / 40f;
            rows[i] = row;
            Top(row.rectTransform, -190f - i * 160f, new Vector2(W - 120f, 140f));
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = row;
            b.transition = Selectable.Transition.None;
            row.gameObject.AddComponent<PressScale>();
            b.onClick.AddListener(() => { DifficultySettings312.Mode = mode; MenuFeedback.Selection(); Paint(); });
            names[i] = Text(row.rectTransform, "Name", big, 46f, Color.white);
            MainMenuController.Place(names[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(48f, 18f), new Vector2(500f, 60f), new Vector2(0f, 0.5f));
            names[i].alignment = TextAlignmentOptions.Left;
            names[i].text = DifficultySettings312.Name(mode);
            names[i].characterSpacing = 4f;
            blurbs[i] = Text(row.rectTransform, "Blurb", body, 24f, Color.white);
            MainMenuController.Place(blurbs[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(50f, -30f), new Vector2(W - 220f, 34f), new Vector2(0f, 0.5f));
            blurbs[i].alignment = TextAlignmentOptions.Left;
            blurbs[i].text = DifficultySettings312.Blurb(mode);
            if (mode != DifficultyMode312.Auto)
            {
                var lv = Text(row.rectTransform, "Level", body, 26f, Color.white);
                MainMenuController.Place(lv.rectTransform, new Vector2(1f, 0.5f), new Vector2(-48f, 18f), new Vector2(200f, 40f), new Vector2(1f, 0.5f));
                lv.alignment = TextAlignmentOptions.Right;
                lv.text = DifficultySettings312.FixedLevel(mode).ToString("0.#") + " / 10";
                lv.alpha = 0.6f;
                var nameRef = names[i];
                lv.gameObject.AddComponent<FollowColor312>().source = nameRef;
            }
        }
        Paint();

        // the player's level
        var level = Text(c, "Level", big, 50f, Good);
        Top(level.rectTransform, -1035f, new Vector2(W, 70f));
        var stats = Text(c, "Stats", body, 26f, new Color(1f, 1f, 1f, 0.7f));
        Top(stats.rectTransform, -1095f, new Vector2(W - 80f, 40f));
        var note = Text(c, "Note", body, 22f, new Color(1f, 1f, 1f, 0.45f));
        // with the readout hidden the note moves up into its place, under the rows
        Top(note.rectTransform, RatingText312.Show ? -1140f : -1040f, new Vector2(W - 80f, 34f));
        RatingText312.Fill(level, stats);
        note.text = inGame ? "A new pick applies on restart or at the next checkpoint" : "Auto learns from every level you play";

        Image done = MainMenuController.NewImage(c, "Done", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.14f));
        done.type = Image.Type.Sliced;
        bool dev = DevBuild.On;   // UNLOCK ALL beside DONE: editor + Xcode-installed phones only; store build = DONE centred
        MainMenuController.Place(done.rectTransform, new Vector2(0.5f, 0f), new Vector2(dev ? 200f : 0f, 60f), new Vector2(340f, 120f), new Vector2(0.5f, 0f));
        var db = done.gameObject.AddComponent<Button>();
        db.targetGraphic = done;
        db.onClick.AddListener(Close);
        done.gameObject.AddComponent<PressScale>();
        var dl = Text(done.rectTransform, "Label", big, 44f, Color.white);
        MainMenuController.Stretch(dl.rectTransform);
        dl.text = "DONE";
        dl.characterSpacing = 4f;

        // DEBUG: UNLOCK ALL - every level opens while on; off = back to the real progress (kept underneath).
        if (dev)
        {
            Image ua = MainMenuController.NewImage(c, "UnlockAll", MenuIcons.Pill, Color.white);
            ua.type = Image.Type.Sliced;
            MainMenuController.Place(ua.rectTransform, new Vector2(0.5f, 0f), new Vector2(-200f, 60f), new Vector2(380f, 120f), new Vector2(0.5f, 0f));
            var ub = ua.gameObject.AddComponent<Button>();
            ub.targetGraphic = ua;
            ub.transition = Selectable.Transition.None;
            ua.gameObject.AddComponent<PressScale>();
            var ul = Text(ua.rectTransform, "Label", big, 34f, Color.white);
            MainMenuController.Place(ul.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(360f, 50f), new Vector2(0.5f, 0.5f));
            ul.characterSpacing = 3f;
            var us = Text(ua.rectTransform, "Sub", body, 20f, Color.white);
            MainMenuController.Place(us.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -28f), new Vector2(360f, 30f), new Vector2(0.5f, 0.5f));
            us.characterSpacing = 4f;
            void PaintUnlock()
            {
                bool on = SaveSystem.UnlockAllDebug;
                ua.color = on ? Good : new Color(1f, 1f, 1f, 0.14f);
                ul.color = on ? Dark : Color.white;
                us.color = on ? new Color(Dark.r, Dark.g, Dark.b, 0.7f) : new Color(1f, 1f, 1f, 0.5f);
                ul.text = on ? "ALL UNLOCKED" : "UNLOCK ALL";
                us.text = on ? "DEBUG · TAP FOR NORMAL" : "DEBUG · EVERY LEVEL";
            }
            ub.onClick.AddListener(() => { SaveSystem.UnlockAllDebug = !SaveSystem.UnlockAllDebug; unlockChanged = !unlockChanged; MenuFeedback.Selection(); PaintUnlock(); });
            PaintUnlock();
        }
        MenuFeedback.Light();
    }

    static void Top(RectTransform rt, float y, Vector2 size) =>
        MainMenuController.Place(rt, new Vector2(0.5f, 1f), new Vector2(0f, y), size, new Vector2(0.5f, 0.5f));

    public static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, float size, Color col)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = col;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }
}

/// <summary>Keeps a label's rgb on another label's (row selection), its own alpha kept.</summary>
public class FollowColor312 : MonoBehaviour
{
    public TextMeshProUGUI source;
    TextMeshProUGUI me;
    void Awake() => me = GetComponent<TextMeshProUGUI>();
    void LateUpdate() { if (source != null && me != null) { var c = source.color; c.a = me.color.a; me.color = c; } }
}

/// <summary>The "YOUR LEVEL x / 10" lines (temporary: remove with the selector).</summary>
public static class RatingText312
{
    /// <summary>2026-12-05 (user): "hide your level 2.5/10, both debug and production" - the skill readout and its stats
    /// line ("HARD | 7.5 | avg run 0:10 | best 0:41") are hidden on the pause screen and in the DIFFICULTY panel.
    /// True brings them back (tuning only).</summary>
    public static readonly bool Show = false;

    public static string Time(float s)
    {
        if (s <= 0f) return "-";
        int t = Mathf.RoundToInt(s);
        return (t / 60) + ":" + (t % 60).ToString("00");
    }

    public static void Fill(TextMeshProUGUI level, TextMeshProUGUI stats)
    {
        if (level != null && level.gameObject.activeSelf != Show) level.gameObject.SetActive(Show);
        if (stats != null && stats.gameObject.activeSelf != Show) stats.gameObject.SetActive(Show);
        if (!Show) return;
        var d = Difficulty312.Instance;
        AutoSave312 s = d != null ? d.Auto.S : AutoSave312.Load();
        float skill = d != null ? d.Skill : s.lastSkill;
        DifficultyMode312 mode = DifficultySettings312.Mode;
        if (level != null)
            level.text = skill >= 0f
                ? "YOUR LEVEL  " + skill.ToString("0.0") + " / 10"
                : "YOUR LEVEL  ? / 10";
        if (stats == null) return;
        string head;
        if (d != null)
            head = d.AppliedMode == DifficultyMode312.Auto
                ? "AUTO  |  this level at " + d.AppliedLevel.ToString("0.0") + " " + DifficultySettings312.BandName(d.AppliedLevel)
                : DifficultySettings312.Name(d.AppliedMode) + "  |  " + d.AppliedLevel.ToString("0.0");
        else head = mode == DifficultyMode312.Auto ? "AUTO" : DifficultySettings312.Name(mode);
        if (d != null && mode != d.AppliedMode) head += "  >  " + DifficultySettings312.Name(mode) + " next";
        string runs = s.allRuns > 0 ? "  |  avg run " + Time(s.avgRunEma) + "  |  best " + Time(s.bestRun) : "  |  learning";
        stats.text = head + runs;
    }
}

/// <summary>Pause screen (3.12): the player's level above PAUSED and a DIFFICULTY button above the meta buttons.</summary>
public class DifficultyPauseUI312 : MonoBehaviour
{
    PauseController pause;
    GameObject root;
    TextMeshProUGUI level, stats, buttonLabel;
    bool shown;

    void Start()
    {
        pause = FindFirstObjectByType<PauseController>();
        if (pause == null) { enabled = false; return; }
        var go = new GameObject("DifficultyPauseCanvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 330;   // above the pause (300) and the meta buttons (320)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        RectTransform safe = MainMenuController.NewRect(go.transform, "SafeArea");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();

        level = DifficultyPanel312.Text(safe, "Level", pause.bigFont, 56f, pause.good);
        MainMenuController.Place(level.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 420f), new Vector2(1000f, 80f), new Vector2(0.5f, 0.5f));
        stats = DifficultyPanel312.Text(safe, "Stats", pause.labelFont, 26f, new Color(1f, 1f, 1f, 0.7f));
        MainMenuController.Place(stats.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 355f), new Vector2(1000f, 40f), new Vector2(0.5f, 0.5f));

        Image b = MainMenuController.NewImage(safe, "Difficulty", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.14f));
        b.type = Image.Type.Sliced;
        MainMenuController.Place(b.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 640f), new Vector2(640f, 120f), new Vector2(0.5f, 0.5f));
        var btn = b.gameObject.AddComponent<Button>();
        btn.targetGraphic = b;
        btn.onClick.AddListener(() => DifficultyPanel312.Open(pause.bigFont, pause.labelFont, true, Refresh));
        b.gameObject.AddComponent<PressScale>();
        buttonLabel = DifficultyPanel312.Text(b.rectTransform, "Label", pause.bigFont, 40f, Color.white);
        MainMenuController.Stretch(buttonLabel.rectTransform);
        buttonLabel.rectTransform.offsetMin = new Vector2(0f, 8f);
        buttonLabel.characterSpacing = 4f;

        root = go;
        root.SetActive(false);
    }

    void Refresh()
    {
        RatingText312.Fill(level, stats);
        buttonLabel.text = "DIFFICULTY:  " + DifficultySettings312.Name(DifficultySettings312.Mode);
    }

    void Update()
    {
        bool want = pause != null && pause.Current == PauseController.State.Paused;
        if (want != shown)
        {
            shown = want;
            root.SetActive(want);
            if (want) Refresh();
        }
    }

    void OnDestroy() { if (root != null) Destroy(root); }
}

/// <summary>Main menu (MainUi): a DIFFICULTY pill just above PLAY, in the menu's own bottom bar.</summary>
public class DifficultyMenuUI312 : MonoBehaviour
{
    MainMenuController menu;
    TextMeshProUGUI label;
    float giveUpAt;

    void Start() { giveUpAt = Time.unscaledTime + 5f; DifficultySettings312.Changed += OnChanged; }
    void OnDestroy() => DifficultySettings312.Changed -= OnChanged;
    void OnChanged(DifficultyMode312 m) { if (label != null) label.text = LabelText(); }

    static string LabelText()
    {
        var s = AutoSave312.Load();
        string mode = DifficultySettings312.Name(DifficultySettings312.Mode);
        // the number is hidden with the rest of the skill readout (RatingText312.Show): "AUTO" alone
        return RatingText312.Show && DifficultySettings312.Mode == DifficultyMode312.Auto && s.lastSkill >= 0f
            ? "DIFFICULTY | AUTO " + s.lastSkill.ToString("0.0") : "DIFFICULTY | " + mode;
    }

    void Update()
    {
        if (label != null) { enabled = false; return; }
        if (Time.unscaledTime > giveUpAt) { enabled = false; return; }
        if (menu == null) menu = FindFirstObjectByType<MainMenuController>();
        if (menu == null) return;
        if (menu is JourneyMenuController) { enabled = false; return; }   // it has DIFFICULTY in its Settings instead
        Transform bar = Find(menu.transform, "BottomBar");
        if (bar == null) return;

        Image pill = MainMenuController.NewImage(bar, "Difficulty312", MenuIcons.Pill, new Color(0.035f, 0.05f, 0.11f, 0.8f));
        pill.type = Image.Type.Sliced;
        pill.pixelsPerUnitMultiplier = 32f / 40f;
        MainMenuController.Place(pill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 218f), new Vector2(480f, 78f), new Vector2(0.5f, 0f));
        var btn = pill.gameObject.AddComponent<Button>();
        btn.targetGraphic = pill;
        btn.onClick.AddListener(() => { MenuFeedback.Selection(); DifficultyPanel312.Open(menu.TitleFont, menu.BodyFont, false, () => label.text = LabelText()); });
        pill.gameObject.AddComponent<PressScale>();
        label = DifficultyPanel312.Text(pill.rectTransform, "Label", menu.BodyFont, 28f, new Color(1f, 1f, 1f, 0.9f));
        MainMenuController.Stretch(label.rectTransform);
        label.characterSpacing = 6f;
        label.text = LabelText();
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++) { var r = Find(t.GetChild(i), name); if (r != null) return r; }
        return null;
    }
}
