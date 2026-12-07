using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 3.15 only (added by CheckpointRunController): every level a player reaches for the FIRST time gets an arrival title
/// instead of the small "CHECKPOINT N" label - its name, in its own colours (ArrivalTheme, per level name, with a fallback
/// from the level's look). 2026-12-06 user: built for level 2 ("the first new level they entered after downloading the game
/// needs to be really good"), then "ensure all levels have this new world animation ... name and ui and color should match
/// the level theme", "it should come everytime a user crosses new level". New = above the save's highest level when the
/// run (or restart) began; levels already reached keep the small label.
///
/// It lives inside the look transition's camera shot (LookTransitionDirector.ArrivalOverride). For A + B (0.8 s + 1.6 s)
/// the camera sits behind the runner and taps are ignored, so the title costs the player nothing:
///   0.30 s   "NEW WORLD" fades in, small and gold, with two hairlines drawing outwards
///   A+0.05   the NAME lands as the camera settles: drops from 1.3x with an overshoot, a soft glow, a ring of sparkles,
///            one haptic and the unlock chime (the peak)
///   +0.35    "LEVEL 2" fades in under it, and a glint sweeps across the name
///   A+B+.15  it lifts and fades (0.45 s) while the camera cranes back up. Gone about 3 s after the door, before the
///            normal camera's read time (D), so the first turn is never under it.
/// It sits in the upper third, over the sky the chase shot leaves above the runner, on a soft dark scrim (no box) so it
/// reads over bright worlds (paper levels get a parchment scrim and ink lettering). No raycaster: it never takes a tap.
/// Never in Endless. Everything is built at Start and themed for the next door ahead of time, so the door frame (a
/// hitch-sensitive moment) only switches it on.
/// </summary>
[DefaultExecutionOrder(1220)]
public class FirstArrival315 : MonoBehaviour
{
    /// <summary>Set once any arrival has played (the tutorial probe watches it for level 2).</summary>
    public const string SeenKey = "FirstArrival315.Shown";
    const float Top = 330f;   // reference px from the safe area's top to the title's centre (the score sits at 50-180)

    LookTransitionDirector director;
    CheckpointRunController ctl;
    RunnerHUD hud;
    PortalZoneController zones;
    TMP_FontAsset fTitle, fBody;

    RectTransform root, group, kickerRow, lineL, lineR, nameRt, shineRt, maskRt;
    CanvasGroup cg;
    Image scrim, glow, shine;
    TextMeshProUGUI kicker, title, sub;
    Image hairL, hairR;
    DynamicPathGenerator gen;
    int themed = -1;
    ArrivalTheme theme = new ArrivalTheme();
    readonly Image[] sparks = new Image[12];
    readonly Vector2[] sparkDir = new Vector2[12];

    int highestAtStart;
    bool playing;
    float t, land, leave;
    bool landed;

    void Start()
    {
        ctl = GetComponent<CheckpointRunController>();
        director = FindFirstObjectByType<LookTransitionDirector>();
        var runner = FindFirstObjectByType<CubeRailRunner>();
        hud = runner != null ? runner.GetComponent<RunnerHUD>() : null;
        zones = FindFirstObjectByType<PortalZoneController>();
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        if (director == null || !Scene315.Active) { enabled = false; return; }
        highestAtStart = SaveSystem.RealHighestCheckpoint;
        if (zones != null) zones.OpeningRestored += OnRestart;
        var h36 = FindFirstObjectByType<Hud36>();
        if (h36 != null) { fTitle = h36.scoreFont; fBody = h36.labelFont != null ? h36.labelFont : h36.scoreFont; }
        Build();
        PrepareNext();
        director.ArrivalOverride = Claim;
    }

    void OnDestroy()
    {
        if (zones != null) zones.OpeningRestored -= OnRestart;
        if (director != null && director.ArrivalOverride == (System.Func<CheckpointLookSequence.Entry, CheckpointLookSequence.Timing, bool>)Claim)
            director.ArrivalOverride = null;
        if (root != null) Destroy(root.gameObject);
    }

    // A restart in the scene: the bar is what the save holds now (a level reached this run is no longer "new").
    void OnRestart() { highestAtStart = SaveSystem.RealHighestCheckpoint; Stop(); PrepareNext(); }

    // Theme the title for the next door's level ahead of time (text + colours), off the door frame.
    void PrepareNext()
    {
        int next = (gen != null ? gen.PortalsTaken : 0) + 2;
        if (ctl != null && next <= ctl.MaxCheckpoint) Theme(next);
    }

    /// <summary>The director asks at each non-silent door: true = this door is ours (it then skips its own label).</summary>
    bool Claim(CheckpointLookSequence.Entry e, CheckpointLookSequence.Timing timing)
    {
        if (e == null || root == null || EndlessRun.Active) return false;
        int level = e.portal + 1;
        if (level < 2 || level <= highestAtStart || ctl == null || ctl.checkpoints == null || ctl.checkpoints.Get(level) == null) return false;
        // No PlayerPrefs.Save() on the door frame (disk IO in the hitch-sensitive moment): written at quit / pause.
        PlayerPrefs.SetInt(SeenKey, 1);
        if (themed != level) Theme(level);
        Play(timing.followThrough, timing.reveal);
        return true;
    }

    /// <summary>Dev check: plays the arrival now with the default timing (it does not touch the save or the flag).</summary>
    public void DebugPlay() => DebugPlay(Mathf.Max(2, themed));

    /// <summary>Dev check: plays level N's arrival now (theme + name), default timing.</summary>
    public void DebugPlay(int level)
    {
        if (root == null) return;
        Theme(level);
        var d = CheckpointLookSequence.Timing.Default;
        Play(d.followThrough, d.reveal);
    }

    /// <summary>Dev: forget that this install has seen it.</summary>
    public static void ResetSeen() { PlayerPrefs.DeleteKey(SeenKey); PlayerPrefs.Save(); }

    // ------------------------------------------------------------------ build (at Start)

    void Build()
    {
        var go = new GameObject("FirstArrivalCanvas", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 118;   // over the HUD (100), under the challenge banners (120) and the unlock card (125)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)go.transform;
        var safe = ChUI.Rect(root, "Safe");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();

        group = ChUI.Rect(safe, "Arrival");
        ChUI.Place(group, new Vector2(0.5f, 1f), new Vector2(0f, -Top), new Vector2(1000f, 300f), new Vector2(0.5f, 0.5f));
        cg = group.gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false; cg.interactable = false;

        scrim = ChUI.Img(group, "Scrim", ChallengeIcons.Glow, new Color(0.02f, 0.03f, 0.08f, 0f));
        ChUI.Place(scrim.rectTransform, new Vector2(0f, -6f), new Vector2(1500f, 460f));
        glow = ChUI.Img(group, "Glow", ChallengeIcons.Glow, Color.clear);
        ChUI.Place(glow.rectTransform, new Vector2(0f, -10f), new Vector2(1100f, 300f));

        kickerRow = ChUI.Rect(group, "Kicker");
        ChUI.Place(kickerRow, new Vector2(0f, 86f), new Vector2(900f, 50f));
        kicker = ChUI.Text(kickerRow, "Text", fBody, 34f, ChUI.Gold);
        ChUI.Place(kicker.rectTransform, Vector2.zero, new Vector2(420f, 50f));
        kicker.characterSpacing = 14f;
        kicker.text = "NEW WORLD";
        lineL = Hairline("LineL", new Vector2(1f, 0.5f), new Vector2(-150f, 0f));
        lineR = Hairline("LineR", new Vector2(0f, 0.5f), new Vector2(150f, 0f));

        // the name sits in a mask so the glint stays on it
        maskRt = ChUI.Rect(group, "NameMask");
        ChUI.Place(maskRt, new Vector2(0f, -6f), new Vector2(1000f, 150f));
        maskRt.gameObject.AddComponent<RectMask2D>();
        nameRt = ChUI.Rect(maskRt, "Name");
        MainMenuController.Stretch(nameRt);
        title = ChUI.Text(nameRt, "Text", fTitle, NameMaxSize, Color.white);
        MainMenuController.Stretch(title.rectTransform);
        title.enableAutoSizing = false;   // FitName sets the size from the screen's width
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.characterSpacing = 4f;
        title.outlineWidth = 0.16f;
        title.enableVertexGradient = true;
        shine = ChUI.Img(maskRt, "Glint", JourneyIcons.Shine, new Color(1f, 1f, 1f, 0f));
        shineRt = shine.rectTransform;
        ChUI.Place(shineRt, new Vector2(-700f, 0f), new Vector2(150f, 220f));
        shineRt.localRotation = Quaternion.Euler(0f, 0f, -18f);

        sub = ChUI.Text(group, "Sub", fBody, 36f, new Color(1f, 1f, 1f, 0f));
        ChUI.Place(sub.rectTransform, new Vector2(0f, -100f), new Vector2(600f, 50f));
        sub.characterSpacing = 8f;

        for (int i = 0; i < sparks.Length; i++)
        {
            sparks[i] = ChUI.Img(group, "Spark", i % 2 == 0 ? ChallengeIcons.Sparkle : MenuIcons.Spark, Color.clear);
            float a = (i / (float)sparks.Length) * Mathf.PI * 2f + 0.2f * Mathf.Sin(i * 7.3f);
            sparkDir[i] = new Vector2(Mathf.Cos(a) * 1.9f, Mathf.Sin(a) * 0.75f) * (0.8f + 0.25f * ((i * 37) % 5) / 4f);
            ChUI.Place(sparks[i].rectTransform, new Vector2(0f, -6f), Vector2.one * (i % 3 == 0 ? 40f : 28f));
        }
        foreach (Graphic g in group.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        root.gameObject.SetActive(false);
    }

    RectTransform Hairline(string n, Vector2 pivot, Vector2 pos)
    {
        var img = ChUI.Img(kickerRow, n, null, new Color(ChUI.Gold.r, ChUI.Gold.g, ChUI.Gold.b, 0.85f));
        if (hairL == null) hairL = img; else hairR = img;
        var rt = img.rectTransform;
        ChUI.Place(rt, new Vector2(0.5f, 0.5f), pos, new Vector2(0f, 3f), pivot);
        return rt;
    }

    // ------------------------------------------------------------------ theme

    void Theme(int level)
    {
        CheckpointProfile prof = ctl != null && ctl.checkpoints != null ? ctl.checkpoints.Get(level) : null;
        string name = prof != null && !string.IsNullOrEmpty(prof.displayName) ? prof.displayName : "Level " + level;
        theme = ArrivalTheme.For(name, prof);
        themed = level;
        title.text = name.ToUpperInvariant();
        fitFor = Vector2Int.zero;
        FitName();
        title.colorGradient = new VertexGradient(theme.top, theme.top, theme.bottom, theme.bottom);
        title.outlineColor = theme.outline;
        kicker.color = theme.kicker;
        Color h = theme.kicker; h.a = 0.85f;
        if (hairL != null) hairL.color = h;
        if (hairR != null) hairR.color = h;
        sub.text = "LEVEL " + level;
    }

    // ------------------------------------------------------------------ fit (2026-12-07 user: "the new level text sometimes
    // is too big and touches the sides of the screen" - OVERGROWN RUINS on an iPhone: the name's box was 1000 ref units, wider
    // than a portrait phone's canvas (~980), with no side margin)

    const float NameMaxSize = 112f, NameMinSize = 40f;
    const float SideMargin = 70f;     // ref units kept clear on each side of the safe area
    const float LandScale = 1.15f;    // the name drops in from 1.3x: it is still ~1.13x when it turns opaque
    Vector2Int fitFor;

    /// <summary>Sizes the name to the safe area's width (its box, then its font size), so the longest name keeps clear of
    /// the screen's edges even mid-landing. Re-run only when the screen size changes (rotation on tablets).</summary>
    void FitName()
    {
        if (title == null || maskRt == null) return;
        var now = new Vector2Int(Screen.width, Screen.height);
        if (now == fitFor) return;
        fitFor = now;
        // the canvas scaler's own maths (ScaleWithScreenSize, 1080 x 1920, match 0.5) - the canvas is off between arrivals
        float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(Mathf.Max(1, Screen.width) / 1080f, 2f),
                                               Mathf.Log(Mathf.Max(1, Screen.height) / 1920f, 2f), 0.5f));
        float safeW = Screen.safeArea.width > 1f ? Screen.safeArea.width : Screen.width;
        float avail = Mathf.Min(1000f, safeW / Mathf.Max(0.01f, scale) - 2f * SideMargin);
        maskRt.sizeDelta = new Vector2(avail, maskRt.sizeDelta.y);
        float fitW = avail / LandScale;
        title.fontSize = NameMaxSize;
        float w = title.GetPreferredValues(title.text, float.PositiveInfinity, float.PositiveInfinity).x;
        w += title.outlineWidth * NameMaxSize * 0.5f;   // the outline grows each side a little
        title.fontSize = w > fitW ? Mathf.Max(NameMinSize, Mathf.Floor(NameMaxSize * fitW / w)) : NameMaxSize;
    }

    // ------------------------------------------------------------------ play

    void Play(float a, float b)
    {
        FitName();   // nothing to do unless the screen changed since the door was themed
        land = Mathf.Max(0.5f, a + 0.05f);
        leave = Mathf.Max(land + 1.4f, a + b + 0.15f);
        t = 0f;
        landed = false;
        playing = true;
        root.gameObject.SetActive(true);
        Pose(0f);
    }

    void Stop()
    {
        bool was = playing;
        playing = false;
        if (root != null) root.gameObject.SetActive(false);
        if (was) PrepareNext();
    }

    const float Out = 0.45f;

    void Update()
    {
        if (!playing) return;
        if (hud != null && hud.GameOverPanelRect != null && hud.GameOverPanelRect.gameObject.activeInHierarchy) { Stop(); return; }
        if (Time.timeScale <= 0f) return;   // paused: hold the moment
        t += Time.unscaledDeltaTime;
        if (!landed && t >= land)
        {
            landed = true;
            MenuFeedback.Medium();
            GameAudio.Play(Sfx.Unlock, 0.85f);
        }
        Pose(t);
        if (t >= leave + Out) Stop();
    }

    void Pose(float x)
    {
        // 1  kicker + hairlines
        float k = ChUI.EaseOut((x - 0.3f) / 0.35f);
        kicker.alpha = k;
        kickerRow.anchoredPosition = new Vector2(0f, 86f - 14f * (1f - k));
        float ln = ChUI.EaseOut((x - 0.4f) / 0.5f) * 130f;
        lineL.sizeDelta = new Vector2(ln, 3f);
        lineR.sizeDelta = new Vector2(ln, 3f);

        // scrim under everything, in with the kicker
        Color sc = theme.scrim;
        sc.a *= ChUI.EaseOut((x - 0.2f) / 0.4f);
        scrim.color = sc;

        // 2  the name lands
        float n = (x - land + 0.18f) / 0.34f;   // starts a touch before `land` so the overshoot peaks on it
        float s = n <= 0f ? 1.3f : Mathf.LerpUnclamped(1.3f, 1f, ChUI.Back(n));
        nameRt.localScale = new Vector3(s, s, 1f);
        title.alpha = Mathf.Clamp01(n * 3f);
        float g = x < land ? 0f : Mathf.Exp(-(x - land) * 2.2f);
        Color ac = theme.glow;
        glow.color = new Color(ac.r, ac.g, ac.b, (0.22f + 0.38f * g) * Mathf.Clamp01(n * 3f));

        // sparkles burst from the name as it lands
        float sp = (x - land) / 0.85f;
        float spread = 260f * Mathf.Clamp(maskRt.sizeDelta.x / 1000f, 0.6f, 1f);   // narrow phones: the burst stays on screen
        for (int i = 0; i < sparks.Length; i++)
        {
            float u = sp - (i % 3) * 0.05f;
            bool on = u > 0f && u < 1f;
            if (!on) { sparks[i].color = Color.clear; continue; }
            float e = ChUI.EaseOut(u);
            sparks[i].rectTransform.anchoredPosition = new Vector2(0f, -6f) + sparkDir[i] * spread * e;
            sparks[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, u * 160f);
            Color c = i % 2 == 0 ? theme.spark : theme.kicker;
            c.a = 1f - u * u;
            sparks[i].color = c;
        }

        // 3  "LEVEL 2" + the glint
        float lv = ChUI.EaseOut((x - land - 0.35f) / 0.35f);
        Color su = theme.sub;
        su.a = 0.85f * lv;
        sub.color = su;
        sub.rectTransform.anchoredPosition = new Vector2(0f, -100f + 10f * (1f - lv));
        float gl = (x - land - 0.45f) / 0.6f;
        bool glOn = gl > 0f && gl < 1f;
        shine.color = new Color(1f, 1f, 1f, glOn ? (theme.paper ? 0.7f : 0.5f) * Mathf.Sin(gl * Mathf.PI) : 0f);
        shineRt.anchoredPosition = new Vector2(Mathf.Lerp(-560f, 560f, Mathf.Clamp01(gl)), 0f);

        // 4  lift away while the camera cranes back up
        float o = ChUI.EaseInOut((x - leave) / Out);
        cg.alpha = 1f - o;
        group.anchoredPosition = new Vector2(0f, -Top + 50f * o);
        float gs = 1f - 0.08f * o;
        group.localScale = new Vector3(gs, gs, 1f);
    }
}
