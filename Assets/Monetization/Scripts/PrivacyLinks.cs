using System;
using UnityEngine;
#if GOOGLE_MOBILE_ADS
using GoogleMobileAds.Ump.Api;
#endif

/// <summary>
/// The two small privacy pills at the foot of the journey menu's Settings card (2026-12-05):
///  - PRIVACY POLICY opens the policy page (Apple 5.1.1 and Google Play want the link inside the app too).
///  - PRIVACY OPTIONS shows Google's consent form again (UMP ShowPrivacyOptionsForm) so a player can change their ad
///    consent. Only for players Google's consent tool says need it (EEA / UK / Switzerland:
///    PrivacyOptionsRequirementStatus.Required) - everyone else never sees the pill. The first consent question is
///    still asked at launch by AdMobAdsBackend; the status is known once that has answered.
/// Editor: no UMP there (the editor runs the debug ads), so the options pill is hidden unless PlayerPrefs
/// "Debug.PrivacyOptionsPreview" = 1 (to look at the layout).
/// </summary>
public static class PrivacyLinks
{
    public const string PolicyUrl = "https://botsie696.github.io/privacy.html";
    public const string PreviewKey = "Debug.PrivacyOptionsPreview";

    public static void OpenPolicy()
    {
        Telemetry.Event("privacy_policy_open");
        Application.OpenURL(PolicyUrl);
    }

    /// <summary>True when this player must be able to change their ad consent (EEA / UK ...). False before UMP has
    /// answered at launch, everywhere else, and with the debug ads.</summary>
    public static bool OptionsRequired
    {
        get
        {
            if (Application.isEditor) return PlayerPrefs.GetInt(PreviewKey, 0) == 1;
#if GOOGLE_MOBILE_ADS
            if (AdsConfig.UseDebugAds) return false;
            try { return ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required; }
            catch (Exception e) { Debug.LogWarning("[Privacy] UMP status: " + e.Message); return false; }
#else
            return false;
#endif
        }
    }

    /// <summary>Google's privacy options form (change / withdraw ad consent). Analytics consent mode follows the answer.</summary>
    public static void ShowOptions(Action done = null)
    {
        Telemetry.Event("privacy_options_open");
        if (Application.isEditor) { Debug.Log("[Privacy] (editor) Google's privacy options form would open here"); done?.Invoke(); return; }
#if GOOGLE_MOBILE_ADS
        ConsentForm.ShowPrivacyOptionsForm(err =>
        {
            if (err != null) Debug.LogWarning("[Privacy] options form: " + err.Message);
            bool can = ConsentInformation.CanRequestAds();
            Telemetry.SetConsent(true, can);
            Telemetry.Event("consent_result", ("can_request_ads", can), ("status", ConsentInformation.ConsentStatus.ToString()),
                ("form_error", err != null), ("source", "settings"));
            done?.Invoke();
        });
#else
        done?.Invoke();
#endif
    }
}
