using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// Per-install engagement numbers behind the retention / playtime / "one more run" events: install date, sessions, hours
// played, days played and the streak, runs, deaths, levels, which one-shot events were already sent.
// Own file (persistentDataPath/telemetry_stats.json), NOT save.json / PlayerPrefs: Settings > RESET GAME wipes progress,
// but the install is still the same player for analytics (days since install, total hours stay true).
[Serializable]
public class TelemetryStats
{
    public string userId;              // random, per install (Firebase / Crashlytics user id) - no personal data
    public string installUtc;          // ISO 8601
    public string installLocalDate;    // yyyy-MM-dd, the player's own calendar (retention days count local midnights)
    public string firstVersion;
    public int launches, sessions;
    public double totalSeconds, longestSessionSeconds;
    public int daysPlayed, lastPlayDay = -1, streak, bestStreak;
    public string todayDate;
    public double todaySeconds;
    public string lastSessionEndUtc;
    public int runs, deaths, deathsInARow, levelsCleared, highestLevelCleared, bestScore;
    public List<int> deathsPerLevel = new List<int>();
    public List<int> attemptsPerLevel = new List<int>();
    public List<int> bestPctPerLevel = new List<int>();    // furthest % ever reached inside each level before clearing it
    public List<int> secondsPerLevel = new List<int>();    // play seconds spent inside each level, all attempts summed
    public int skinsBought, adsRewardedWatched, adsInterstitialShown, purchases;
    public long coinsSpent;
    public List<string> once = new List<string>();   // one-shot keys already logged (ftue_*, retention_d*, milestones)

    // ------------------------------------------------------------------ derived

    public DateTime InstallDate =>
        DateTime.TryParseExact(installLocalDate, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out DateTime d) ? d : DateTime.Now.Date;
    public int DaysSinceInstall => Math.Max(0, (DateTime.Now.Date - InstallDate).Days);
    public double MinutesPlayed => totalSeconds / 60.0;

    public bool Once(string key)
    {
        if (once.Contains(key)) return false;
        once.Add(key);
        return true;
    }

    public static int Get(List<int> list, int i) => i >= 0 && i < list.Count ? list[i] : 0;

    public static void Add(List<int> list, int i, int amount = 1)
    {
        if (i < 0 || i > 500) return;
        while (list.Count <= i) list.Add(0);
        list[i] += amount;
    }

    // ------------------------------------------------------------------ file

    static string FilePath => Path.Combine(Application.persistentDataPath, "telemetry_stats.json");

    public static TelemetryStats Load(out bool fresh)
    {
        fresh = false;
        foreach (string p in new[] { FilePath, FilePath + ".bak" })
        {
            try
            {
                if (!File.Exists(p)) continue;
                var s = JsonUtility.FromJson<TelemetryStats>(File.ReadAllText(p, Encoding.UTF8));
                if (s != null && !string.IsNullOrEmpty(s.userId)) return s;
            }
            catch (Exception e) { Debug.LogWarning("[Telemetry] stats unreadable (" + p + "): " + e.Message); }
        }
        fresh = true;
        DateTime now = DateTime.Now;
        return new TelemetryStats
        {
            userId = Guid.NewGuid().ToString("N"),
            installUtc = DateTime.UtcNow.ToString("o"),
            installLocalDate = now.ToString("yyyy-MM-dd"),
            firstVersion = Application.version,
            todayDate = now.ToString("yyyy-MM-dd"),
        };
    }

    public void Save()
    {
        try
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(this), Encoding.UTF8);
            if (File.Exists(FilePath)) File.Copy(FilePath, FilePath + ".bak", true);
            File.Copy(tmp, FilePath, true);
            File.Delete(tmp);
        }
        catch (Exception e) { Debug.LogWarning("[Telemetry] stats not saved: " + e.Message); }
    }
}
