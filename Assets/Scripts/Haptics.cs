using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>Soft haptics. iOS: UISelectionFeedbackGenerator / light and medium UIImpactFeedbackGenerator (Plugins/iOS/Haptics.mm).
/// Android (2026-12-05): the phone's vibrator with the system's built-in effects - tick / click / heavy click (API 29+),
/// short one-shots on API 26-28, nothing on older phones except the medium tap. Both honour Settings > HAPTICS.
/// No-op in the editor.</summary>
public static class Haptics
{
    // honours Settings > HAPTICS everywhere (gameplay used to buzz even with it OFF)
    static bool On => SaveSystem.Data.settings.haptics;

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void _HapticSelection();
    [DllImport("__Internal")] static extern void _HapticLightImpact();
    [DllImport("__Internal")] static extern void _HapticMediumImpact();

    public static void Selection() { if (On) _HapticSelection(); }
    public static void LightImpact() { if (On) _HapticLightImpact(); }
    public static void MediumImpact() { if (On) _HapticMediumImpact(); }
#elif UNITY_ANDROID && !UNITY_EDITOR
    // VibrationEffect.EFFECT_TICK / EFFECT_CLICK / EFFECT_HEAVY_CLICK, and the API 26-28 fallback (ms, amplitude 1-255)
    static readonly int[] Predefined = { 2, 0, 5 };
    static readonly long[] OneShotMs = { 8, 14, 24 };
    static readonly int[] OneShotAmp = { 70, 120, 200 };
    static readonly AndroidJavaObject[] effects = new AndroidJavaObject[3];   // VibrationEffects are immutable: built once
    static AndroidJavaObject vibrator;
    static int sdk = -1;
    static bool dead;   // no vibrator / a Java call failed: stay quiet for the session

    public static void Selection() => Play(0);
    public static void LightImpact() => Play(1);
    public static void MediumImpact() => Play(2);

    static void Play(int kind)
    {
        if (!On || dead) return;
        try
        {
            if (vibrator == null)
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator == null || !vibrator.Call<bool>("hasVibrator")) { dead = true; return; }
            }
            if (sdk < 26)
            {
                if (kind == 2) Handheld.Vibrate();
                return;
            }
            if (effects[kind] == null)
                using (var fx = new AndroidJavaClass("android.os.VibrationEffect"))
                    effects[kind] = sdk >= 29
                        ? fx.CallStatic<AndroidJavaObject>("createPredefined", Predefined[kind])
                        : fx.CallStatic<AndroidJavaObject>("createOneShot", OneShotMs[kind], OneShotAmp[kind]);
            vibrator.Call("vibrate", effects[kind]);
        }
        catch (System.Exception e)
        {
            dead = true;
            Debug.LogWarning("[Haptics] Android vibrator unavailable: " + e.Message);
        }
    }
#else
    public static void Selection() { }
    public static void LightImpact() { }
    public static void MediumImpact() { }
#endif
}
