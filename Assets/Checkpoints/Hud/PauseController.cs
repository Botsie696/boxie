using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// MainScene prop camera 3.6 pause (on the "Hud36" object): Playing -> Paused -> Resuming (3, 2, 1) -> Playing.
///
///   Pause       the pause button (on press), Android back, OnApplicationPause(true), focus loss. Never during game over,
///               a death, a rebuild or a checkpoint start's door exit. The button's touch never reaches the runner
///               (CubeRailRunner.touchBlocker), on press, release or a double tap.
///   Paused      timeScale and fixedDeltaTime are saved; time stops through TimeScaleMixer (Source.Pause = 0), audio
///               pauses, gameplay input is blocked (CubeRailRunner.pauseInput), coins in the air hold still
///               (CoinCounterUI.FreezeFlights). A 65% dark screen, a breathing TAP TO CONTINUE, RESTART and MENU.
///   Resuming    3 -> 2 -> 1, one per second (unscaled), each popping in at 1.3x and fading, with a light haptic.
///               The game runs meanwhile, slowed: the pause factor eases in from 0.1 to 1 (fixedDeltaTime follows through
///               the mixer), input is live so a corner can be met. Then GO, and the saved values are back exactly
///               (checked in dev builds). Pausing again during the countdown pauses cleanly.
/// One time owner (the mixer) means a hit-stop or slow-mo elsewhere can never leave time wrong; the close-call hit-stop
/// is skipped while the pause owns time (CloseCallFX.TimeLocked). Everything is prebuilt; nothing allocates per frame.
///
/// External (CreateExternal): the same pause, button and screen for a scene without a CubeRailRunner (the curve quests) -
/// the scene's <see cref="External"/> says when a pause may happen and what RESTART / MENU do.
/// </summary>
public class PauseController : MonoBehaviour
{
    public enum State { Playing, Paused, Resuming }

    public TMP_FontAsset bigFont;
    public TMP_FontAsset labelFont;
    public float countdownSeconds = 3f;
    [Range(0.01f, 1f)] public float resumeStartScale = 0.1f;
    public Color good = new Color(1f, 0.79f, 0.27f, 1f);
    [Tooltip("3.11: a press of the pause button while pausing is not allowed yet (portal door exit, checkpoint start, a rebuild) waits this many seconds and pauses as soon as it is. 0 = the press is dropped, as in 3.6-3.10.")]
    public float queueEarlyPressSeconds = 0f;

    State state = State.Playing;
    CubeRailRunner runner;
    CheckpointRunController ctl;
    Hud36 hud;
    Canvas canvas;
    CanvasGroup pauseGroup;
    RectTransform pauseRoot;
    TextMeshProUGUI tapText, countText, restartSub;
    GameObject restartButton;   // hidden while the one-time tutorial runs (a restart would replay its lessons)
    float savedScale = 1f, savedFixed = 0.02f, othersAtPause = 1f;
    float t, overlayAlpha, goT = -1f;
    int lastShown = -1;
    bool overlayShown;
    float pendingUntil = -1f;

    public State Current => state;

    // ------------------------------------------------------------------ external (a scene without the main game's runner)

    /// <summary>What a scene without a CubeRailRunner tells the pause (the curve quests, through CurveQuestHostSetup).</summary>
    public class External
    {
        public System.Func<bool> canPause, showButton, runOver, canRestart;
        public System.Func<string> restartNote;
        /// <summary>true at the pause (time stopped, input off); false at TAP TO CONTINUE (the slowed 3-2-1 starts, input live).</summary>
        public System.Action<bool> paused;
        /// <summary>RESTART (time already normal); MENU (bank the run - the pause then goes through MenuLoader as the game's MENU).</summary>
        public System.Action restart, menu;
    }

    External ext;
    Canvas buttonCanvas;
    RectTransform extButton;

    /// <summary>
    /// The regular pause - the Hud36 pause button, PAUSED / TAP TO CONTINUE / RESTART / MENU, the music + sound toggles, the
    /// slowed 3-2-1 - for a scene that has no CubeRailRunner. Lives in the active scene and goes with it.
    /// </summary>
    public static PauseController CreateExternal(External host, TMP_FontAsset big, TMP_FontAsset label)
    {
        TimeScaleMixer.ResetAll();   // a scene of its own: never a frozen or slowed time carried over (the mixer is static)
        var go = new GameObject("Pause (regular)");
        go.SetActive(false);
        var pc = go.AddComponent<PauseController>();
        pc.ext = host;
        if (big != null) pc.bigFont = big;
        if (label != null) pc.labelFont = label;
        go.SetActive(true);   // Awake builds it at once (Pause() may come this frame)
        return pc;
    }

    /// <summary>TAP TO CONTINUE (tests).</summary>
    public void ContinueRun() => Continue();

    void Awake()
    {
        if (ext == null) return;
        Build();
        if (FindFirstObjectByType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        // the pause button exactly as Hud36 draws it (Hud36 defaults), on its own canvas under the pause screen
        var go = new GameObject("PauseButtonCanvas", typeof(RectTransform));
        buttonCanvas = go.AddComponent<Canvas>();
        buttonCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        buttonCanvas.sortingOrder = 102;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        RectTransform safe = MainMenuController.NewRect(go.transform, "SafeArea");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();
        extButton = Hud36.BuildPauseButton(safe, 40f, 110f, 140f, new Color(0.04f, 0.05f, 0.09f, 0.45f), OnPauseButton, out _);
        extButton.gameObject.SetActive(false);
    }

    void Start()
    {
        if (ext != null) return;
        runner = FindFirstObjectByType<CubeRailRunner>();
        ctl = FindFirstObjectByType<CheckpointRunController>();
        hud = GetComponent<Hud36>();
        if (runner == null) { enabled = false; return; }
        if (hud != null) hud.PausePressed += OnPauseButton;
        runner.touchBlocker = BlocksTouch;
        CloseCallFX.TimeLocked = TimeIsLocked;
        Build();
    }

    void OnDestroy()
    {
        GameAudio.SetPaused(false);
        if (state != State.Playing) RestoreTime(false);
        if (runner != null) { runner.touchBlocker = null; runner.pauseInput = false; }
        CloseCallFX.TimeLocked = null;
        CoinCounterUI.FreezeFlights = false;
        if (canvas != null) Destroy(canvas.gameObject);
        if (buttonCanvas != null) Destroy(buttonCanvas.gameObject);
    }

    /// <summary>The touch belongs to the pause (the screen is up, or it is on the pause button): the runner ignores it.</summary>
    public bool BlocksTouch(Vector2 screenPos)
    {
        if (state == State.Paused) return true;
        if (ext != null)
            return extButton != null && extButton.gameObject.activeInHierarchy
                   && RectTransformUtility.RectangleContainsScreenPoint(extButton, screenPos, null);
        return hud != null && hud.PauseHitRect != null && hud.PauseVisible
               && RectTransformUtility.RectangleContainsScreenPoint(hud.PauseHitRect, screenPos, null);
    }

    bool TimeIsLocked() => state != State.Playing;

    /// <summary>Pausing is allowed only while the runner is really running (not a death, rebuild or checkpoint door exit).</summary>
    public bool CanPause => ext != null ? ext.canPause != null && ext.canPause()
                            : runner != null && runner.IsRunning && !runner.IsGameOver && !runner.IsRebuilding
                              && (ctl == null || !ctl.InCheckpointEntrance);

    // ------------------------------------------------------------------ UI

    void Build()
    {
        var go = new GameObject("PauseCanvas", typeof(RectTransform));
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        // the pause screen: dark, tap anywhere to continue, two buttons in the thumb zone
        Image dim = MainMenuController.NewImage(go.transform, "Pause", null, new Color(0f, 0f, 0f, 0.65f));
        pauseRoot = dim.rectTransform;
        MainMenuController.Stretch(pauseRoot);
        pauseGroup = dim.gameObject.AddComponent<CanvasGroup>();
        var tap = dim.gameObject.AddComponent<Button>();
        tap.transition = Selectable.Transition.None;
        tap.onClick.AddListener(Continue);
        RectTransform safe = MainMenuController.NewRect(pauseRoot, "SafeArea");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();

        var paused = NewText(safe, "Paused", labelFont, 40f, new Color(1f, 1f, 1f, 0.7f));
        MainMenuController.Place(paused.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 190f), new Vector2(900f, 60f), new Vector2(0.5f, 0.5f));
        paused.text = "PAUSED";
        paused.characterSpacing = 14f;
        tapText = NewText(safe, "Tap", bigFont, 72f, Color.white);
        MainMenuController.Place(tapText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1000f, 130f), new Vector2(0.5f, 0.5f));
        tapText.text = "TAP TO CONTINUE";

        RectTransform restart = MakeButton(safe, "Restart", "RESTART", new Vector2(-170f, 300f), Restart);
        restartButton = restart.gameObject;
        restartSub = NewText(restart, "Sub", labelFont, 22f, new Color(1f, 1f, 1f, 0.6f));
        MainMenuController.Place(restartSub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(300f, 30f), new Vector2(0.5f, 0f));
        restartSub.characterSpacing = 4f;
        MakeButton(safe, "Menu", "MENU", new Vector2(170f, 300f), ToMenu);
        // sound toggles, small, above RESTART / MENU (settings are saved; the main menu's SETTINGS shows the same)
        musicToggle = MakeToggle(safe, "MusicToggle", new Vector2(-170f, 455f), () => GameAudio.MusicOn, v => GameAudio.MusicOn = v, "MUSIC");
        soundToggle = MakeToggle(safe, "SoundToggle", new Vector2(170f, 455f), () => GameAudio.SoundOn, v => GameAudio.SoundOn = v, "SOUND");
        pauseRoot.gameObject.SetActive(false);

        // countdown + GO (no raycasts: input is live during the countdown)
        countText = NewText(go.transform, "Countdown", bigFont, 300f, Color.white);
        MainMenuController.Place(countText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(800f, 400f), new Vector2(0.5f, 0.5f));
        countText.gameObject.SetActive(false);
    }

    RectTransform MakeButton(Transform parent, string name, string label, Vector2 pos, UnityEngine.Events.UnityAction action)
    {
        Image img = MainMenuController.NewImage(parent, name, MenuIcons.Pill, new Color(1f, 1f, 1f, 0.14f));
        img.type = Image.Type.Sliced;
        var rt = img.rectTransform;
        MainMenuController.Place(rt, new Vector2(0.5f, 0f), pos, new Vector2(300f, 130f), new Vector2(0.5f, 0.5f));
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(action);
        img.gameObject.AddComponent<PressScale>();
        var t = NewText(rt, "Label", bigFont, 44f, Color.white);
        MainMenuController.Stretch(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(0f, 10f);
        t.text = label;
        t.characterSpacing = 4f;
        return rt;
    }

    System.Action musicToggle, soundToggle;   // refresh their look

    // A slim pill: "MUSIC  ON" bright, "MUSIC  OFF" dim. Tapping it never continues the game (it eats the click).
    System.Action MakeToggle(Transform parent, string name, Vector2 pos, System.Func<bool> get, System.Action<bool> set, string label)
    {
        Image img = MainMenuController.NewImage(parent, name, MenuIcons.Pill, new Color(1f, 1f, 1f, 0.14f));
        img.type = Image.Type.Sliced;
        var rt = img.rectTransform;
        MainMenuController.Place(rt, new Vector2(0.5f, 0f), pos, new Vector2(300f, 96f), new Vector2(0.5f, 0.5f));
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        img.gameObject.AddComponent<PressScale>();
        var t = NewText(rt, "Label", labelFont, 30f, Color.white);
        MainMenuController.Stretch(t.rectTransform);
        t.characterSpacing = 6f;
        void Show()
        {
            bool on = get();
            t.text = on ? label + "  ON" : label + "  OFF";
            t.color = on ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            img.color = new Color(1f, 1f, 1f, on ? 0.14f : 0.05f);
        }
        b.onClick.AddListener(() =>
        {
            bool v = !get();
            set(v);
            Show();
            MenuFeedback.Selection();
            GameAudio.Play(v ? Sfx.UiTap : Sfx.UiBack);   // (silent when SOUND was just turned off)
        });
        Show();
        return Show;
    }

    TextMeshProUGUI NewText(Transform parent, string name, TMP_FontAsset font, float size, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = c;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    // ------------------------------------------------------------------ triggers

    void OnPauseButton()
    {
        if (TutorialQuietCurtain.Blocking) return;   // 3.15 tutorial's quiet opening: the button is hidden and takes nothing
        if (state == State.Resuming || CanPause) Pause();
        else if (queueEarlyPressSeconds > 0f && runner != null && !runner.IsGameOver && !runner.IsWaitingToStart)
            pendingUntil = Time.unscaledTime + queueEarlyPressSeconds;
    }

    void OnApplicationPause(bool paused)
    {
        if (MenuLoader.Busy) return;
        if (paused && (state == State.Resuming || (state == State.Playing && CanPause))) Pause();
    }

    void OnApplicationFocus(bool focus)
    {
        if (MenuLoader.Busy) return;
        if (!focus && (state == State.Resuming || (state == State.Playing && CanPause))) Pause();
    }

    // ------------------------------------------------------------------ states

    public void Pause()
    {
        if (state == State.Paused) return;
        if (state == State.Playing)
        {
            savedScale = Time.timeScale;
            savedFixed = Time.fixedDeltaTime;
            othersAtPause = TimeScaleMixer.ProductWithout(TimeScaleMixer.Source.Pause);
        }
        state = State.Paused;
        TimeScaleMixer.Set(TimeScaleMixer.Source.Pause, 0f);
        if (runner != null) runner.pauseInput = true;
        CoinCounterUI.FreezeFlights = true;
        countText.gameObject.SetActive(false);
        goT = -1f;
        if (ext != null)
        {
            restartSub.text = ext.restartNote != null ? ext.restartNote() : "";
            if (restartButton != null) restartButton.SetActive(ext.canRestart == null || ext.canRestart());
            ext.paused?.Invoke(true);
        }
        else
        {
            if (ctl != null && ctl.IsCheckpointRun) restartSub.SetText("CHECKPOINT {0}", ctl.StartCheckpoint);
            else restartSub.text = "";
            if (restartButton != null) restartButton.SetActive(!TutorialManager.Running);
        }
        pauseRoot.gameObject.SetActive(true);
        overlayShown = true;
        MenuFeedback.Light();
        GameAudio.SetPaused(true);
        GameAudio.Play(Sfx.UiTap);
        musicToggle?.Invoke(); soundToggle?.Invoke();
    }

    void Continue()
    {
        if (state != State.Paused) return;
        state = State.Resuming;
        GameAudio.SetPaused(false);
        t = 0f;
        lastShown = -1;
        overlayShown = false;
        if (runner != null) runner.pauseInput = false;
        CoinCounterUI.FreezeFlights = false;
        TimeScaleMixer.Set(TimeScaleMixer.Source.Pause, resumeStartScale);
        countText.gameObject.SetActive(true);
        ext?.paused?.Invoke(false);
    }

    /// <summary>
    /// 3.12 revive: the same 3, 2, 1, GO as TAP TO CONTINUE, straight from play - time starts slowed (resumeStartScale) and
    /// eases back to normal, input is live. Ignored unless playing. Pausing during it pauses cleanly, as after a pause.
    /// </summary>
    public bool BeginResumeCountdown()
    {
        if (state != State.Playing || runner == null) return false;
        savedScale = Time.timeScale;
        savedFixed = Time.fixedDeltaTime;
        othersAtPause = TimeScaleMixer.ProductWithout(TimeScaleMixer.Source.Pause);
        pendingUntil = -1f;
        goT = -1f;
        state = State.Resuming;
        t = 0f;
        lastShown = -1;
        overlayShown = false;
        runner.pauseInput = false;
        TimeScaleMixer.Set(TimeScaleMixer.Source.Pause, resumeStartScale);
        countText.gameObject.SetActive(true);
        return true;
    }

    void Restart()
    {
        if (state != State.Paused) return;
        if (ext != null)
        {
            if (ext.canRestart != null && !ext.canRestart()) return;
            GameAudio.Play(Sfx.UiTap);
            RestoreTime(false);
            HideAll();
            ext.restart?.Invoke();
            return;
        }
        if (TutorialManager.Running) return;   // the tutorial is played once, never restarted
        GameAudio.Play(Sfx.UiTap);
        if (ctl != null) ctl.BankCoins();
        RestoreTime(false);
        HideAll();
        runner.Restart();   // a checkpoint run restarts at its checkpoint
    }

    void ToMenu()
    {
        if (state != State.Paused || MenuLoader.Busy) return;
        GameAudio.Play(Sfx.UiBack);
        if (ext != null) ext.menu?.Invoke();
        else if (ctl != null) ctl.BankCoins();
        SaveSystem.Flush();
        // Mobile perf (MenuLoader): fade to black while the menu loads in the background, the game still paused under
        // the black; time comes back and the pause screen goes only when the menu is switched on (no frozen frame).
        if (!MenuLoader.Go(() => { RestoreTime(false); HideAll(); }) && ext != null)
        {
            RestoreTime(false);
            HideAll();
            SceneManager.LoadScene(GameLaunchRequest.MenuScene);
        }
    }

    void HideAll()
    {
        overlayShown = false;
        overlayAlpha = 0f;
        pauseGroup.alpha = 0f;
        pauseRoot.gameObject.SetActive(false);
        countText.gameObject.SetActive(false);
    }

    // Back to the saved time, exactly; in dev builds, say so loudly if anything disagrees.
    void RestoreTime(bool check)
    {
        TimeScaleMixer.Set(TimeScaleMixer.Source.Pause, 1f);
        state = State.Playing;
        GameAudio.SetPaused(false);
        if (runner != null) runner.pauseInput = false;
        CoinCounterUI.FreezeFlights = false;
        if (!check || !(Debug.isDebugBuild || Application.isEditor)) return;
        float others = TimeScaleMixer.ProductWithout(TimeScaleMixer.Source.Pause);
        float expectFixed = Mathf.Approximately(others, 1f) || others <= 0.0001f ? TimeScaleMixer.BaseFixedDelta : TimeScaleMixer.BaseFixedDelta * others;
        bool othersSame = Mathf.Abs(others - othersAtPause) < 0.0001f;
        if (Mathf.Abs(Time.timeScale - others) > 0.0001f || Mathf.Abs(Time.fixedDeltaTime - expectFixed) > 0.000001f
            || (othersSame && (Mathf.Abs(Time.timeScale - savedScale) > 0.0001f || Mathf.Abs(Time.fixedDeltaTime - savedFixed) > 0.000001f)))
            Debug.LogError("[Pause] time not restored: timeScale " + Time.timeScale + " (saved " + savedScale + "), fixedDeltaTime " + Time.fixedDeltaTime + " (saved " + savedFixed + ")", this);
    }

    void Update()
    {
        if (MenuLoader.Busy) return;   // going to the menu: nothing may pause, continue or restart under the fade
        float dt = Time.unscaledDeltaTime;

        if (extButton != null)
        {
            bool show = state != State.Playing || (ext.showButton != null && ext.showButton());
            if (extButton.gameObject.activeSelf != show) extButton.gameObject.SetActive(show);
        }

        if (pendingUntil > 0f)
        {
            if (state != State.Playing || runner == null || runner.IsGameOver || Time.unscaledTime > pendingUntil) pendingUntil = -1f;
            else if (CanPause) { pendingUntil = -1f; Pause(); }
        }

        // Android back: pause, or continue when paused
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (state == State.Paused) Continue();
            else if (state == State.Resuming || CanPause) Pause();
        }

        // the pause screen fades in/out; TAP TO CONTINUE breathes
        overlayAlpha = Mathf.MoveTowards(overlayAlpha, overlayShown ? 1f : 0f, dt / 0.16f);
        if (pauseRoot.gameObject.activeSelf)
        {
            pauseGroup.alpha = overlayAlpha;
            pauseGroup.blocksRaycasts = overlayShown;
            float b = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.6f);
            tapText.alpha = Mathf.Lerp(0.62f, 1f, b);
            float s = 1f + 0.035f * b;
            tapText.rectTransform.localScale = new Vector3(s, s, 1f);
            if (!overlayShown && overlayAlpha <= 0f) pauseRoot.gameObject.SetActive(false);
        }

        if (state == State.Resuming)
        {
            if (ext != null ? ext.runOver != null && ext.runOver() : runner.IsGameOver || runner.IsRebuilding)
            {
                RestoreTime(false);
                countText.gameObject.SetActive(false);
                return;
            }
            t += dt;
            float k = Mathf.Clamp01(t / countdownSeconds);
            TimeScaleMixer.Set(TimeScaleMixer.Source.Pause, Mathf.Lerp(resumeStartScale, 1f, k * k));   // ease-in
            int n = Mathf.Clamp(3 - Mathf.FloorToInt(t), 1, 3);
            if (n != lastShown)
            {
                lastShown = n;
                countText.SetText("{0}", n);
                countText.color = Color.white;
                MenuFeedback.Light();
                GameAudio.Play(Sfx.Tick);
            }
            float u = t - Mathf.Floor(t);
            float pop = u < 0.18f ? Mathf.Lerp(1.3f, 1f, Smooth(u / 0.18f)) : 1f;
            countText.rectTransform.localScale = new Vector3(pop, pop, 1f);
            countText.alpha = u < 0.65f ? 1f : 1f - Smooth((u - 0.65f) / 0.35f);
            if (t >= countdownSeconds)
            {
                RestoreTime(true);
                goT = 0f;
                countText.text = "GO";
                countText.color = good;
                GameAudio.Play(Sfx.Go);
            }
        }
        else if (goT >= 0f)
        {
            goT += dt;
            float k = Mathf.Clamp01(goT / 0.45f);
            float s = Mathf.Lerp(1.25f, 1f, Smooth(k));
            countText.rectTransform.localScale = new Vector3(s, s, 1f);
            countText.alpha = 1f - Smooth(k);
            if (k >= 1f) { goT = -1f; countText.gameObject.SetActive(false); }
        }
    }

    void LateUpdate()
    {
        // The pause owns time: anything that wrote timeScale behind the mixer's back is undone at once.
        if (state == State.Paused && Time.timeScale != 0f) TimeScaleMixer.Set(TimeScaleMixer.Source.Pause, 0f);
    }

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
}
