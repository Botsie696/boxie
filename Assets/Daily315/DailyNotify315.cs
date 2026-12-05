using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_ANDROID
using Unity.Notifications.Android;
#endif
#if UNITY_IOS
using Unity.Notifications.iOS;
#endif

/// <summary>
/// 3.15 REMINDERS - local notifications (com.unity.mobile.notifications; nothing leaves the device). Lives for the whole
/// session (made at launch when 3.15 is in the build).
///
///   permission   never asked at launch. The OS dialog only comes after an in-game soft prompt (ReminderPrompt315), and that
///                only once the player has a reason: the tutorial done AND (a second daily claim, a finished daily set or
///                level 3). "Not now" asks once more 7 days later, then never; Settings > REMINDERS stays. iOS: as soon as
///                the daily rewards open, a PROVISIONAL authorization is asked (no dialog - reminders arrive quietly in the
///                Notification Center) so players who never answer still get them; the soft prompt upgrades it.
///                Android below 13 needs no permission (allowed from the start).
///   schedule     cancelled when the app comes back, rebuilt when it goes to the background or quits - at most one a day,
///                three in all, at the player's usual hour (learned from session starts, 10:00-21:00):
///                  day +1  the next daily reward ("Day 4 reward is ready"; day 7 = a free character)
///                  day +3  the journey, personal ("Your best: 62% of the way to Neon Shore" - a record, not a save point)
///                  day +7  the welcome-back gift (Daily315.ComebackCoins), then nothing more
///   android      channel "daily315". Add a white small icon in Project Settings > Mobile Notifications (see GO_LIVE).
/// </summary>
public class DailyNotify315 : MonoBehaviour
{
    public static DailyNotify315 Instance { get; private set; }
    const string ChannelId = "daily315";
    bool requesting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null || !Scene315.InBuild) return;
        var go = new GameObject("DailyNotify315");
        DontDestroyOnLoad(go);
        go.AddComponent<DailyNotify315>();
    }

    public static bool Supported =>
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        true;
#else
        false;
#endif

    static DailySave315 S => Daily315.Save;

    /// <summary>Settings shows ON: the player wants them and the OS lets them through (quietly counts on iOS).</summary>
    public static bool IsOn => S.notifyWanted && (S.permission == 1 || S.permission == 3);

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(ChannelId, "Daily rewards", "One reminder when your daily reward is ready", Importance.Default));
#endif
        RefreshPermission();
        CancelAll();   // the player is here: nothing pending should fire now
        Daily315.NoteSession();
        StartCoroutine(QuietAuthorization());
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) Reschedule();
        else { RefreshPermission(); CancelAll(); Daily315.NoteSession(); }
    }

    void OnApplicationQuit() => Reschedule();

    // ---------------------------------------------------------------------- permission

    /// <summary>Should the in-game "Never miss a reward" card be offered now?</summary>
    public static bool SoftPromptDue
    {
        get
        {
            if (!Daily315.Unlocked) return false;
            DailySave315 s = S;
            if (s.permission == 1 && s.notifyWanted) return false;   // already on
            if (s.permission == 2) return false;                     // the OS said no: only Settings brings it back
            bool earned = s.totalClaims >= 2 || s.setsDone >= 1 || SaveSystem.RealHighestCheckpoint >= 3;
            if (!earned) return false;
            if (s.promptState == 0) return true;
            if (s.promptState == 1) return DateTime.UtcNow.Ticks >= s.promptAtTicks + TimeSpan.FromDays(7).Ticks;
            return false;
        }
    }

    public void SoftPromptYes(Action<bool> done = null)
    {
        S.promptState = 2;
        SaveSystem.MarkDirty();
        Telemetry.Event("notify_prompt", ("answer", "yes"));
        RequestPermission(granted => { S.notifyWanted = granted || S.notifyWanted; SaveSystem.MarkDirty(); done?.Invoke(granted); });
    }

    public void SoftPromptNotNow()
    {
        DailySave315 s = S;
        s.promptState = s.promptState == 0 ? 1 : 2;
        s.promptAtTicks = DateTime.UtcNow.Ticks;
        SaveSystem.MarkDirty();
        Telemetry.Event("notify_prompt", ("answer", "not_now"));
    }

    /// <summary>Settings > REMINDERS. done(true) = on now; false = still off (the OS said no).</summary>
    public void SetWanted(bool on, Action<bool> done = null)
    {
        DailySave315 s = S;
        if (!on) { s.notifyWanted = false; SaveSystem.MarkDirty(); CancelAll(); done?.Invoke(false); return; }
        s.notifyWanted = true;
        if (s.promptState < 2) s.promptState = 2;
        SaveSystem.MarkDirty();
        if (s.permission == 1) { done?.Invoke(true); return; }
        RequestPermission(granted => done?.Invoke(granted));
    }

    void RequestPermission(Action<bool> done)
    {
        if (requesting) return;
#if UNITY_EDITOR
        S.permission = 1;   // the editor has no OS dialog: treat it as granted so the flow can be tried
        SaveSystem.MarkDirty();
        done?.Invoke(true);
#elif UNITY_ANDROID || UNITY_IOS
        StartCoroutine(Request(done));
#else
        done?.Invoke(false);
#endif
    }

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
    IEnumerator Request(Action<bool> done)
    {
        requesting = true;
        bool granted = false;
#if UNITY_ANDROID
        var req = new PermissionRequest();
        while (req.Status == PermissionStatus.RequestPending) yield return null;
        granted = req.Status == PermissionStatus.Allowed;
#elif UNITY_IOS
        using (var req = new AuthorizationRequest(AuthorizationOption.Alert | AuthorizationOption.Badge | AuthorizationOption.Sound, false))
        {
            while (!req.IsFinished) yield return null;
            granted = req.Granted;
        }
#endif
        S.permission = granted ? 1 : 2;
        SaveSystem.MarkDirty();
        Telemetry.Event("notify_permission", ("granted", granted ? 1 : 0));
        requesting = false;
        done?.Invoke(granted);
    }
#endif

    // iOS: once the daily rewards are open, a provisional (quiet, no dialog) authorization.
    IEnumerator QuietAuthorization()
    {
        while (!Daily315.Unlocked) yield return new WaitForSecondsRealtime(5f);
#if UNITY_IOS && !UNITY_EDITOR
        DailySave315 s = S;
        if (s.provisionalAsked || s.permission != 0) yield break;
        s.provisionalAsked = true;
        SaveSystem.MarkDirty();
        using (var req = new AuthorizationRequest(AuthorizationOption.Provisional | AuthorizationOption.Alert | AuthorizationOption.Badge | AuthorizationOption.Sound, false))
        {
            while (!req.IsFinished) yield return null;
        }
        RefreshPermission();
#else
        yield break;
#endif
    }

    void RefreshPermission()
    {
        if (!Supported) return;
        DailySave315 s = S;
#if UNITY_ANDROID && !UNITY_EDITOR
        PermissionStatus st = AndroidNotificationCenter.UserPermissionToPost;
        if (st == PermissionStatus.Allowed) s.permission = 1;
        else if (st == PermissionStatus.Denied || st == PermissionStatus.DeniedDontAskAgain || st == PermissionStatus.NotificationsBlockedForApp) s.permission = 2;
#elif UNITY_IOS && !UNITY_EDITOR
        AuthorizationStatus st = iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus;
        if (st == AuthorizationStatus.Authorized) s.permission = 1;
        else if (st == AuthorizationStatus.Provisional || st == AuthorizationStatus.Ephemeral) s.permission = 3;
        else if (st == AuthorizationStatus.Denied) s.permission = 2;
#endif
    }

    // ---------------------------------------------------------------------- schedule

    public struct Planned { public DateTime at; public string title, text; public int id; }
    readonly Planned[] plan = new Planned[3];
    int planCount;

    /// <summary>What would be sent if the app were left now (also for tests: DailyNotify315.Instance.BuildPlan).</summary>
    public int BuildPlan(out Planned[] result)
    {
        planCount = 0;
        result = plan;
        if (!Daily315.Unlocked) return 0;
        DailySave315 s = S;
        DateTime now = DateTime.Now;
        int hour = UsualHour();
        int today = Daily315.DayOf(now);

        // day +1: the next reward (or keep the streak going)
        int idx = Daily315.NextIndexOn(today + 1, out bool comeback, out _);
        int week = s.lastClaimDay >= 0 && !comeback && idx > 0 ? idx : 0;
        string title = idx == Daily315.Days - 1 ? "A free character is waiting 🎁"
                     : week >= 3 ? "Keep your streak going 🔥"
                     : "Day " + (idx + 1) + " reward is ready 🎁";
        Add(now.Date.AddDays(1).AddHours(hour), title, RewardText(idx) + " + 3 new daily challenges.", 1);

        // day +3: where the journey stands
        if (s.lastPct > 0 && !string.IsNullOrEmpty(s.nextName))
            Add(now.Date.AddDays(3).AddHours(hour), "Your best: " + s.lastPct + "% of the way to " + Pretty(s.nextName), "So close. One more run?", 3);
        else
            Add(now.Date.AddDays(3).AddHours(hour), "Your journey is waiting", "A reward to collect and 3 new daily challenges.", 3);

        // day +7: the comeback gift, then silence
        Add(now.Date.AddDays(7).AddHours(hour), "A welcome-back gift 🎁", "Come back for +" + ChUI.N(Daily315.ComebackCoins) + " bonus coins and your daily reward.", 7);
        return planCount;
    }

    static string Pretty(string upper)
    {
        if (string.IsNullOrEmpty(upper)) return upper;
        var t = System.Globalization.CultureInfo.InvariantCulture.TextInfo;
        return t.ToTitleCase(upper.ToLowerInvariant());
    }

    static string RewardText(int idx)
    {
        Daily315.DayReward d = Daily315.Calendar[Mathf.Clamp(idx, 0, Daily315.Days - 1)];
        if (d.character) return "A free character";
        if (d.coins > 0 && d.gems > 0) return ChUI.N(d.coins) + " coins and " + d.gems + " diamonds";
        return d.coins > 0 ? ChUI.N(d.coins) + " coins" : d.gems + " diamonds";
    }

    void Add(DateTime at, string title, string text, int id)
    {
        if (planCount >= plan.Length || at <= DateTime.Now.AddMinutes(5)) return;
        plan[planCount++] = new Planned { at = at, title = title, text = text, id = id };
    }

    /// <summary>The hour most sessions start at, clamped to 10:00-21:00 (19:00 before anything is known).</summary>
    public static int UsualHour()
    {
        int best = -1, bestCount = 0;
        int[] h = S.playHours;
        for (int i = 0; i < 24; i++) if (h[i] > bestCount) { bestCount = h[i]; best = i; }
        if (best < 0) best = 19;
        return Mathf.Clamp(best, 10, 21);
    }

    public void Reschedule()
    {
        CancelAll();
        if (!IsOn || !Supported || !Daily315.Unlocked) return;
        int n = BuildPlan(out Planned[] p);
        for (int i = 0; i < n; i++) Send(p[i]);
    }

    void Send(Planned p)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        var note = new AndroidNotification { Title = p.title, Text = p.text, FireTime = p.at };
        AndroidNotificationCenter.SendNotificationWithExplicitID(note, ChannelId, p.id);
#elif UNITY_IOS && !UNITY_EDITOR
        var trigger = new iOSNotificationCalendarTrigger { Year = p.at.Year, Month = p.at.Month, Day = p.at.Day, Hour = p.at.Hour, Minute = p.at.Minute, Repeats = false };
        iOSNotificationCenter.ScheduleNotification(new iOSNotification
        {
            Identifier = "d315_" + p.id, Title = p.title, Body = p.text, ShowInForeground = false,
            ForegroundPresentationOption = PresentationOption.Alert, CategoryIdentifier = "daily", ThreadIdentifier = "daily", Trigger = trigger,
        });
#endif
    }

    public void CancelAll()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.CancelAllScheduledNotifications();
        AndroidNotificationCenter.CancelAllDisplayedNotifications();
#elif UNITY_IOS && !UNITY_EDITOR
        iOSNotificationCenter.RemoveAllScheduledNotifications();
        iOSNotificationCenter.RemoveAllDeliveredNotifications();
        iOSNotificationCenter.ApplicationBadge = 0;
#endif
    }

    /// <summary>The OS said no: only the phone's settings can turn reminders back on (Settings > REMINDERS sends the player there).</summary>
    public static bool BlockedByOS => S.permission == 2;

    public static void OpenPhoneSettings()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.OpenNotificationSettings();
#elif UNITY_IOS && !UNITY_EDITOR
        iOSNotificationCenter.OpenNotificationSettings();
#else
        Debug.Log("[DailyNotify315] would open the phone's notification settings");
#endif
    }

    /// <summary>Debug: one reminder in 10 seconds (leave the app to see it).</summary>
    public void FireTest()
    {
        Send(new Planned { at = DateTime.Now.AddSeconds(10), title = "Day 4 reward is ready 🎁", text = RewardText(3) + " + 3 new daily challenges.", id = 99 });
        Debug.Log("[DailyNotify315] test reminder in 10 s" + (Supported ? "" : " (not on this platform: nothing is sent)"));
    }
}

/// <summary>
/// The soft prompt before the OS dialog (menu, 3.15): a bell, one honest line ("one a day, when your reward is ready"),
/// YES / NOT NOW. Only YES shows the OS dialog. Shown by the daily sheet after a claim, when DailyNotify315.SoftPromptDue.
/// </summary>
public class ReminderPrompt315 : MonoBehaviour
{
    public static bool IsOpen => current != null;
    static ReminderPrompt315 current;

    TMP_FontAsset fTitle, fBody;
    Action<bool> onDone;
    Image dim;
    RectTransform card, bell;
    CanvasGroup group;
    float t;
    bool closing, answer;

    public static ReminderPrompt315 Show(TMP_FontAsset title, TMP_FontAsset body, Action<bool> done = null)
    {
        if (current != null) return current;
        var go = new GameObject("ReminderPrompt315", typeof(RectTransform));
        var p = go.AddComponent<ReminderPrompt315>();
        p.fTitle = title; p.fBody = body != null ? body : title; p.onDone = done;
        current = p;
        p.Build();
        return p;
    }

    void OnDestroy() { if (current == this) current = null; }

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 470;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        if (FindFirstObjectByType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        dim = ChUI.Img(transform, "Dim", null, new Color(0.01f, 0.015f, 0.05f, 0f));
        MainMenuController.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        RectTransform safe = ChUI.Rect(transform, "Safe");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();
        group = safe.gameObject.AddComponent<CanvasGroup>();

        card = ChUI.Rect(safe, "Card");
        ChUI.Place(card, new Vector2(0f, 0f), new Vector2(900f, 860f));
        var rim = ChUI.Pill(card, "Rim", new Color(ChUI.Gold.r, ChUI.Gold.g, ChUI.Gold.b, 0.55f), 120f, 58f);   // a thin gold edge behind the card
        MainMenuController.Stretch(rim.rectTransform);
        rim.rectTransform.offsetMin = new Vector2(-3f, -3f); rim.rectTransform.offsetMax = new Vector2(3f, 3f);
        var bg = ChUI.Pill(card, "Bg", ChUI.Ink, 120f, 56f);
        MainMenuController.Stretch(bg.rectTransform);
        bg.raycastTarget = true;

        // the bell in a gold disc, a soft glow behind
        var glow = ChUI.Img(card, "Glow", ChallengeIcons.Glow, new Color(1f, 0.8f, 0.3f, 0.45f));
        ChUI.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(360f, 360f), new Vector2(0.5f, 0.5f));
        var disc = ChUI.Img(card, "Disc", MenuIcons.Round, ChUI.Gold);
        ChUI.Place(disc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(190f, 190f), new Vector2(0.5f, 0.5f));
        var bi = ChUI.Img(disc.rectTransform, "Bell", DailyIcons315.Bell, ChUI.Ink);
        bell = bi.rectTransform;
        ChUI.Place(bell, Vector2.zero, new Vector2(120f, 120f));

        var title = ChUI.Text(card, "Title", fTitle, 58f, Color.white);
        ChUI.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(820f, 80f), new Vector2(0.5f, 0.5f));
        title.text = "NEVER MISS A REWARD";
        title.enableAutoSizing = true; title.fontSizeMin = 40f; title.fontSizeMax = 58f;
        var body = ChUI.Text(card, "Body", fBody, 30f, new Color(1f, 1f, 1f, 0.82f));
        ChUI.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -446f), new Vector2(830f, 110f), new Vector2(0.5f, 0.5f));
        body.textWrappingMode = TextWrappingModes.Normal;
        body.text = "One reminder a day, when your free reward is ready.\nNo spam. Turn it off any time in Settings.";

        var yes = ChUI.Pill(card, "Yes", ChUI.Gold, 128f);
        ChUI.Place(yes.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(740f, 128f), new Vector2(0.5f, 0.5f));
        var yl = ChUI.Text(yes.rectTransform, "L", fTitle, 44f, ChUI.Ink);
        MainMenuController.Stretch(yl.rectTransform);
        yl.rectTransform.offsetMin = new Vector2(0f, 3f);
        yl.text = "YES, REMIND ME";
        yl.characterSpacing = 3f;
        ChUI.Button(yes, () => Answer(true));
        var yps = yes.GetComponent<PressScale>(); if (yps != null) yps.dropPixels = 5f;

        var no = ChUI.Img(card, "NotNow", null, new Color(0f, 0f, 0f, 0f));
        ChUI.Place(no.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(420f, 90f), new Vector2(0.5f, 0.5f));
        var nl = ChUI.Text(no.rectTransform, "L", fTitle, 34f, new Color(1f, 1f, 1f, 0.6f));
        MainMenuController.Stretch(nl.rectTransform);
        nl.text = "NOT NOW";
        nl.characterSpacing = 5f;
        ChUI.Button(no, () => Answer(false));

        MenuFeedback.Light();
        GameAudio.Play(Sfx.UiTap);
    }

    void Answer(bool yes)
    {
        if (closing || t < 0.35f) return;
        closing = true;
        answer = yes;
        t = 0f;
        DailyNotify315 n = DailyNotify315.Instance;
        if (yes) { if (n != null) n.SoftPromptYes(); }
        else if (n != null) n.SoftPromptNotNow();
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        if (closing)
        {
            float k = 1f - Mathf.Clamp01(t / 0.2f);
            group.alpha = k;
            dim.color = new Color(0.01f, 0.015f, 0.05f, 0.85f * k);
            if (t >= 0.2f) { onDone?.Invoke(answer); Destroy(gameObject); }
            return;
        }
        float e = ChUI.EaseOut(t / 0.25f);
        dim.color = new Color(0.01f, 0.015f, 0.05f, 0.85f * e);
        group.alpha = Mathf.Clamp01(t / 0.15f);
        float s = Mathf.LerpUnclamped(0.85f, 1f, ChUI.Back(t / 0.4f));
        card.localScale = new Vector3(s, s, 1f);
        // the bell rings: a short swing every 2.4 s
        float r = Mathf.Repeat(t, 2.4f);
        bell.localRotation = Quaternion.Euler(0f, 0f, r < 0.7f ? Mathf.Sin(r * 28f) * 16f * (1f - r / 0.7f) : 0f);
        if (Input.GetKeyDown(KeyCode.Escape)) Answer(false);
    }
}
