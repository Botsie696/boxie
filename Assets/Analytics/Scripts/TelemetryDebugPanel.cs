using System;
using System.Text;
using TMPro;
using UnityEngine;

// DEBUG viewer for analytics (Remove Ads sheet > DEBUG > ANALYTICS): this install's numbers (hours played, sessions,
// days / streak, runs, deaths, levels) and the newest events exactly as they go to Firebase. Development builds only
// (the button sits in the sheet's isDebugBuild block).
public static class TelemetryDebugPanel
{
    static RectTransform layer;
    static TextMeshProUGUI stats, events;
    static float nextTick;

    public static void Open()
    {
        if (layer != null) return;
        layer = MonoUI.Layer("TelemetryDebugPanel", new Color(0.01f, 0.02f, 0.05f, 0.85f));
        RectTransform card = MonoUI.Card(layer, new Vector2(1000f, 1780f));
        card.gameObject.AddComponent<UnityEngine.UI.Button>().transition = UnityEngine.UI.Selectable.Transition.None;

        var title = MonoUI.Text(card, "Title", true, 40f, MonoUI.DebugTint, "ANALYTICS  -  DEBUG");
        MonoUI.At(title.rectTransform, new Vector2(0f, 820f), new Vector2(940f, 70f));

        stats = MonoUI.Text(card, "Stats", false, 22f, Color.white, "");
        MonoUI.At(stats.rectTransform, new Vector2(0f, 560f), new Vector2(940f, 440f));
        stats.alignment = TextAlignmentOptions.TopLeft;
        stats.lineSpacing = 4f;

        var head = MonoUI.Text(card, "EventsHead", true, 24f, MonoUI.Gold, "NEWEST EVENTS");
        MonoUI.At(head.rectTransform, new Vector2(0f, 310f), new Vector2(940f, 40f));

        events = MonoUI.Text(card, "Events", false, 19f, new Color(1f, 1f, 1f, 0.85f), "");
        MonoUI.At(events.rectTransform, new Vector2(0f, -330f), new Vector2(940f, 1220f));
        events.alignment = TextAlignmentOptions.TopLeft;
        events.overflowMode = TextOverflowModes.Truncate;
        events.textWrappingMode = TextWrappingModes.Normal;

        MonoUI.Pill(card, "CLOSE", new Color(1f, 1f, 1f, 0.12f), Color.white, 28f, new Vector2(0f, -820f), new Vector2(400f, 90f), Close, out _);

        Telemetry.Logged += Refresh;
        Refresh();
        AdsRunner.Run(Tick());
    }

    public static void Close()
    {
        if (layer == null) return;
        Telemetry.Logged -= Refresh;
        UnityEngine.Object.Destroy(layer.gameObject);
        layer = null;
        stats = events = null;
    }

    static System.Collections.IEnumerator Tick()
    {
        while (layer != null)
        {
            if (Time.unscaledTime >= nextTick) { nextTick = Time.unscaledTime + 1f; Refresh(); }
            yield return null;
        }
    }

    static void Refresh()
    {
        if (layer == null) return;
        TelemetryStats s = TelemetrySession.Stats;
        TelemetrySession now = TelemetrySession.Current;
        var sb = new StringBuilder();
        sb.Append("<b>backend</b> ").Append(Telemetry.BackendName).Append("   <b>events sent</b> ").Append(Telemetry.EventCount).Append('\n');
        if (s != null)
        {
            sb.Append("<b>user</b> ").Append(s.userId.Substring(0, Math.Min(12, s.userId.Length))).Append("…   <b>installed</b> ").Append(s.installLocalDate)
              .Append("  (day ").Append(s.DaysSinceInstall).Append(")   <b>launches</b> ").Append(s.launches).Append('\n');
            sb.Append("<b>played</b> ").Append(Hours(s.totalSeconds)).Append("   <b>today</b> ").Append(Hours(s.todaySeconds))
              .Append("   <b>longest session</b> ").Append(Hours(s.longestSessionSeconds)).Append('\n');
            sb.Append("<b>sessions</b> ").Append(s.sessions).Append("   <b>this one</b> #").Append(now != null ? now.SessionNumber : 0)
              .Append(" ").Append(now != null ? Hours(now.SessionSeconds) : "-").Append("   <b>days played</b> ").Append(s.daysPlayed)
              .Append("   <b>streak</b> ").Append(s.streak).Append(" (best ").Append(s.bestStreak).Append(")\n");
            sb.Append("<b>runs</b> ").Append(s.runs).Append("   <b>deaths</b> ").Append(s.deaths).Append(" (").Append(s.deathsInARow).Append(" in a row)")
              .Append("   <b>levels cleared</b> ").Append(s.levelsCleared).Append("   <b>highest</b> ").Append(s.highestLevelCleared)
              .Append("   <b>best score</b> ").Append(s.bestScore).Append('\n');
            if (now != null)
                sb.Append("<b>this session</b> runs ").Append(now.RunsThisSession).Append(", deaths ").Append(now.DeathsThisSession)
                  .Append(", levels ").Append(now.LevelsThisSession).Append(", coins ").Append(now.CoinsThisSession)
                  .Append("   <b>screen</b> ").Append(now.CurrentScreen).Append('\n');
            sb.Append("<b>skins bought</b> ").Append(s.skinsBought).Append("   <b>coins spent</b> ").Append(s.coinsSpent)
              .Append("   <b>rewarded ads</b> ").Append(s.adsRewardedWatched).Append("   <b>interstitials</b> ").Append(s.adsInterstitialShown)
              .Append("   <b>purchases</b> ").Append(s.purchases).Append('\n');
            sb.Append("<b>one-shots</b> <size=17>").Append(string.Join(", ", s.once)).Append("</size>\n");
        }
        sb.Append("<b>remote config</b> ").Append(RemoteTuning.Source).Append(" (").Append(RemoteTuning.BackendName).Append(": ")
          .Append(RemoteTuning.FetchStatus).Append(")  ").Append(RemoteTuning.Values.Count).Append(" values")
          .Append(RemoteTuning.AbTag.Length > 0 ? "   <b>ab</b> " + RemoteTuning.AbTag : "")
          .Append(RemoteTuning.Rev.Length > 0 ? "   <b>rev</b> " + RemoteTuning.Rev : "").Append('\n');
        sb.Append("<b>").Append(StartLevelAB.Describe()).Append("</b>\n");
        sb.Append("<b>user properties</b> <size=17>");
        foreach (var kv in Telemetry.UserProperties) sb.Append(kv.Key).Append('=').Append(kv.Value).Append("  ");
        sb.Append("</size>\n<size=16><color=#ffffff88>log file: ").Append(Telemetry.LogFilePath).Append("</color></size>");
        stats.text = sb.ToString();

        var ev = new StringBuilder();
        var list = Telemetry.Recent;
        for (int i = list.Count - 1; i >= 0 && i >= list.Count - 40; i--)
            ev.Append("<color=#ffffff77>").Append(list[i].time).Append("</color>  <b>").Append(list[i].name).Append("</b>  ")
              .Append("<color=#ffffffaa>").Append(list[i].text).Append("</color>\n");
        events.text = ev.ToString();
    }

    static string Hours(double seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        return t.TotalHours >= 1 ? (int)t.TotalHours + "h " + t.Minutes + "m" : t.Minutes + "m " + t.Seconds + "s";
    }
}
