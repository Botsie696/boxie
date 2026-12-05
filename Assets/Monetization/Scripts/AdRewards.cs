using System;
using UnityEngine;

/// <summary>
/// Book-keeping for the rewarded videos that live outside a run (PlayerPrefs, so Settings RESET GAME clears it too):
///   shop free coins   AdsConfig.ShopCoinsAmount per video, ShopCoinsPerDay a day (local midnight), ShopCoinsCooldownMinutes apart
///   video characters  AdsConfig.AdUnlockSkins: cheap starter characters unlocked with N videos instead of coins
///   daily x2          today's daily-calendar reward can be doubled once with a video
/// </summary>
public static class AdRewards
{
    const string ShopDayKey = "Bloop.Ads.ShopCoinsDay", ShopCountKey = "Bloop.Ads.ShopCoinsCount", ShopLastKey = "Bloop.Ads.ShopCoinsLastUnix";
    const string VideosKey = "Bloop.Ads.Videos.";
    const string DailyDayKey = "Bloop.Ads.DailyDay", DailyCoinsKey = "Bloop.Ads.DailyCoins", DailyGemsKey = "Bloop.Ads.DailyGems", DailyDoneKey = "Bloop.Ads.DailyDoubled";

    static string Today => DateTime.Now.ToString("yyyy-MM-dd");
    static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    // ------------------------------------------------------------------ shop free coins

    public static int ShopCoinsUsedToday => PlayerPrefs.GetString(ShopDayKey, "") == Today ? PlayerPrefs.GetInt(ShopCountKey, 0) : 0;
    public static int ShopCoinsLeftToday => Mathf.Max(0, AdsConfig.ShopCoinsPerDay - ShopCoinsUsedToday);

    /// <summary>Seconds until the next free-coins video may be watched (0 = now).</summary>
    public static int ShopCoinsCooldown
    {
        get
        {
            long.TryParse(PlayerPrefs.GetString(ShopLastKey, "0"), out long last);
            long wait = (long)(AdsConfig.ShopCoinsCooldownMinutes * 60f) - (Now - last);
            return last <= 0 ? 0 : (int)Mathf.Clamp(wait, 0, int.MaxValue);
        }
    }

    /// <summary>Seconds until the daily allowance comes back (local midnight).</summary>
    public static int UntilMidnight => (int)(DateTime.Today.AddDays(1) - DateTime.Now).TotalSeconds;

    public static bool ShopCoinsOn => AdsConfig.ShopCoinsOn && AdsConfig.ShopCoinsPerDay > 0;
    public static bool ShopCoinsAvailable => ShopCoinsOn && ShopCoinsLeftToday > 0 && ShopCoinsCooldown == 0;

    /// <summary>Pays the free coins (call on the earned callback). Returns the coins paid.</summary>
    public static int PayShopCoins()
    {
        int used = ShopCoinsUsedToday;
        PlayerPrefs.SetString(ShopDayKey, Today);
        PlayerPrefs.SetInt(ShopCountKey, used + 1);
        PlayerPrefs.SetString(ShopLastKey, Now.ToString());
        PlayerPrefs.Save();
        int coins = AdsConfig.ShopCoinsAmount;
        SaveSystem.AddCoins(coins);
        SaveSystem.Flush();
        Ads.Offer("shop_coins", "earned");
        return coins;
    }

    public static string Clock(int seconds)
    {
        seconds = Mathf.Max(0, seconds);
        int h = seconds / 3600, m = seconds / 60 % 60, s = seconds % 60;
        return h > 0 ? h + "H " + m.ToString("00") + "M" : m + ":" + s.ToString("00");
    }

    // ------------------------------------------------------------------ video characters

    /// <summary>Videos this character needs (0 = a normal coin character).</summary>
    public static int VideosNeeded(string skinId)
    {
        if (!AdsConfig.AdUnlockOn || string.IsNullOrEmpty(skinId)) return 0;
        foreach (var e in AdsConfig.AdUnlockSkins) if (e.id == skinId) return e.videos;
        return 0;
    }

    public static bool IsVideoSkin(string skinId) => VideosNeeded(skinId) > 0;
    public static int VideosWatched(string skinId) => PlayerPrefs.GetInt(VideosKey + skinId, 0);

    /// <summary>One more video watched for this character. True when that completed it (the skin is granted here).</summary>
    public static bool AddVideo(string skinId)
    {
        int need = VideosNeeded(skinId);
        if (need <= 0) return false;
        int have = Mathf.Min(need, VideosWatched(skinId) + 1);
        PlayerPrefs.SetInt(VideosKey + skinId, have);
        PlayerPrefs.Save();
        Ads.Offer("skin_" + skinId, "video_" + have + "_of_" + need);
        if (have < need) return false;
        SaveSystem.GrantSkin(skinId);
        SaveSystem.Flush();
        Telemetry.Event("skin_unlocked_by_video", ("skin", skinId), ("videos", need));
        return true;
    }

    // ------------------------------------------------------------------ daily x2

    /// <summary>The daily calendar was claimed (DailyHub315): remember what, so it can be doubled once today.</summary>
    public static void DailyClaimed(int coins, int gems)
    {
        PlayerPrefs.SetString(DailyDayKey, Today);
        PlayerPrefs.SetInt(DailyCoinsKey, Mathf.Max(0, coins));
        PlayerPrefs.SetInt(DailyGemsKey, Mathf.Max(0, gems));
        PlayerPrefs.SetInt(DailyDoneKey, 0);
        PlayerPrefs.Save();
    }

    public static bool DailyDoubleAvailable(out int coins, out int gems)
    {
        coins = PlayerPrefs.GetInt(DailyCoinsKey, 0);
        gems = PlayerPrefs.GetInt(DailyGemsKey, 0);
        return AdsConfig.DailyDoubleOn && PlayerPrefs.GetString(DailyDayKey, "") == Today
               && PlayerPrefs.GetInt(DailyDoneKey, 0) == 0 && (coins > 0 || gems > 0);
    }

    /// <summary>Pays today's reward a second time (call on the earned callback).</summary>
    public static void PayDailyDouble(out int coins, out int gems)
    {
        if (!DailyDoubleAvailable(out coins, out gems)) { coins = gems = 0; return; }
        PlayerPrefs.SetInt(DailyDoneKey, 1);
        PlayerPrefs.Save();
        if (coins > 0) SaveSystem.AddCoins(coins);
        if (gems > 0) SaveSystem.AddDiamonds(gems);
        SaveSystem.Flush();
        Ads.Offer("daily_double", "earned");
    }

    // ------------------------------------------------------------------ tests

    /// <summary>Tests: forget today's free coins, every video character's progress (not skins already granted) and the daily x2.</summary>
    public static void DebugReset()
    {
        foreach (string k in new[] { ShopDayKey, ShopCountKey, ShopLastKey, DailyDayKey, DailyCoinsKey, DailyGemsKey, DailyDoneKey })
            PlayerPrefs.DeleteKey(k);
        foreach (var e in AdsConfig.AdUnlockSkins) PlayerPrefs.DeleteKey(VideosKey + e.id);
        PlayerPrefs.Save();
    }

    /// <summary>Tests: one line on what the player is offered right now.</summary>
    public static string DebugStatus()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("shop coins ").Append(ShopCoinsLeftToday).Append('/').Append(AdsConfig.ShopCoinsPerDay).Append(" left, cooldown ").Append(ShopCoinsCooldown).Append("s");
        foreach (var e in AdsConfig.AdUnlockSkins)
            sb.Append(" | ").Append(e.id).Append(' ').Append(VideosWatched(e.id)).Append('/').Append(e.videos).Append(SaveSystem.Owns(e.id) ? " owned" : "");
        sb.Append(" | daily x2 ").Append(DailyDoubleAvailable(out int c, out int g) ? "ready (" + c + " coins, " + g + " gems)" : "no");
        return sb.ToString();
    }
}
