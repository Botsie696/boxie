using UnityEditor;
using UnityEngine;

// Tools > Ads: test the 3.15 ad placements in the editor (Google's TEST ads only - AdsConfig.UseGoogleTestUnits).
static class AdsTestMenu
{
    const string AdMobKey = "Bloop.Ads.AdMobInEditor";

    // ---- what plays in the editor: the fake TEST AD cards (default) or the Google plugin's editor placeholders

    [MenuItem("Tools/Ads/Editor: Use Google Plugin Placeholders", false, 100)]
    static void ToggleAdMob()
    {
        bool on = !EditorPrefs.GetBool(AdMobKey, false);
        EditorPrefs.SetBool(AdMobKey, on);
        Debug.Log("[Ads] editor plays " + (on ? "the Google Mobile Ads placeholder ads (needs GOOGLE_MOBILE_ADS for Standalone)" : "the fake TEST AD cards") + " - from the next Play");
    }
    [MenuItem("Tools/Ads/Editor: Use Google Plugin Placeholders", true)]
    static bool ToggleAdMobCheck() { Menu.SetChecked("Tools/Ads/Editor: Use Google Plugin Placeholders", EditorPrefs.GetBool(AdMobKey, false)); return true; }

    // ---- pacing

    [MenuItem("Tools/Ads/Interstitial Pacing Off (test)", false, 120)]
    static void TogglePacing()
    {
        Ads.DebugPacingOff = !Ads.DebugPacingOff;
        Debug.Log("[Ads] interstitial pacing " + (Ads.DebugPacingOff ? "OFF - every restart may show one (tutorial / Remove Ads still respected)" : "ON (normal rules)"));
    }
    [MenuItem("Tools/Ads/Interstitial Pacing Off (test)", true)]
    static bool TogglePacingCheck() { Menu.SetChecked("Tools/Ads/Interstitial Pacing Off (test)", Ads.DebugPacingOff); return true; }

    [MenuItem("Tools/Ads/Reset Pacing + Free Coins + Video Characters + Daily x2", false, 121)]
    static void ResetAll()
    {
        Ads.DebugResetPacing();
        AdRewards.DebugReset();
        PlayerPrefs.DeleteKey("Bloop.Ads.RemoveAdsPromptUnix");
        PlayerPrefs.Save();
        Debug.Log("[Ads] pacing, run count, shop free coins, video-character progress, daily x2 and the Remove Ads prompt time cleared");
    }

    [MenuItem("Tools/Ads/Status", false, 122)]
    static void Status()
    {
        bool inter = Ads.InterstitialAllowed(out string why);
        Debug.Log("[Ads] rewarded " + (Ads.RewardedReady ? "READY" : "not loaded") + ", interstitial on restart: " + (inter ? "YES" : "no - " + why)
                  + ", interstitials so far " + Ads.InterstitialsTotal + "\n" + AdRewards.DebugStatus());
    }

    // ---- play-mode previews (3.15 game scene / menu)

    [MenuItem("Tools/Ads/Play: Death Screen x2 COINS Now", false, 140)]
    static void X2()
    {
        var a = Object.FindFirstObjectByType<AdsRun315>();
        if (!Application.isPlaying || a == null) { Debug.Log("[Ads] play the 3.15 game scene and die first"); return; }
        a.DebugOfferNow();
    }

    [MenuItem("Tools/Ads/Play: Remove Ads Prompt", false, 141)]
    static void Prompt()
    {
        var a = Object.FindFirstObjectByType<AdsRun315>();
        if (!Application.isPlaying || a == null) { Debug.Log("[Ads] play the 3.15 game scene first"); return; }
        a.DebugPrompt();
    }

    [MenuItem("Tools/Ads/Play: Next Deaths Offer Revive By Video", false, 142)]
    static void ReviveVideo() { Revive312.DebugAlways = true; Revive312.DebugPay = 1; Debug.Log("[Ads] every death with a way to pay offers the FREE (video) revive"); }

    [MenuItem("Tools/Ads/Play: Next Deaths Offer Revive Video + Diamonds", false, 143)]
    static void ReviveBoth() { Revive312.DebugAlways = true; Revive312.DebugPay = 2; Debug.Log("[Ads] every death offers video + diamonds side by side (needs enough diamonds)"); }

    [MenuItem("Tools/Ads/Play: Revive Offers Back To Normal", false, 144)]
    static void ReviveNormal() { Revive312.DebugAlways = false; Revive312.DebugPay = -1; Debug.Log("[Ads] revive offers: normal dice"); }

    [MenuItem("Tools/Ads/Play: Shop FREE COINS Card", false, 146)]
    static void ShopCoins()
    {
        var s = Object.FindFirstObjectByType<ShopController>();
        if (!Application.isPlaying || s == null || !s.IsOpen) { Debug.Log("[Ads] open the shop (3.15 build) first"); return; }
        s.DebugOpenFreeCoins();
    }

    [MenuItem("Tools/Ads/Play: Shop Select A Video Character", false, 147)]
    static void ShopSkin()
    {
        var s = Object.FindFirstObjectByType<ShopController>();
        if (!Application.isPlaying || s == null || !s.IsOpen) { Debug.Log("[Ads] open the shop (3.15 build) first"); return; }
        s.DebugSelectVideoSkin();
    }
}
