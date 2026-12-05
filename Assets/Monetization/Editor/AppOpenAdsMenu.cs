using UnityEditor;
using UnityEngine;

// Tools > Ads: check / preview the app-open ad (AppOpenAds) without flipping AdsConfig.AppOpenEnabled.
static class AppOpenAdsMenu
{
    [MenuItem("Tools/Ads/App-Open: Would This Player See It")]
    static void Who()
    {
        if (!Application.isPlaying) { Debug.Log("[Ads] app-open: press Play first (the rules read the player's stats)"); return; }
        bool yes = AppOpenAds.Eligible(out string why);
        Debug.Log("[Ads] app-open: switch " + (AdsConfig.AppOpenOn ? "ON" : "OFF") + ", rules say " + (yes ? "SHOW on the next cold start" : "skip: " + why)
                  + "  (tutorial flag read now, not at launch)");
    }

    [MenuItem("Tools/Ads/App-Open: Preview Test Ad (Play mode)")]
    static void Preview()
    {
        if (!Application.isPlaying) { Debug.Log("[Ads] app-open: press Play first"); return; }
        AppOpenAds.DebugShowNow();
    }

    [MenuItem("Tools/Ads/App-Open: Forget Last Shown Time")]
    static void Forget()
    {
        AppOpenAds.DebugForgetLastShown();
        Debug.Log("[Ads] app-open: last shown time cleared");
    }
}
