using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>
/// How hot the phone says it is, on one scale for both platforms (read by FrameGuard every few seconds):
///   0 nominal, 1 fair (warm), 2 serious (the OS is about to slow the chip), 3 critical.
/// iOS: NSProcessInfo.thermalState (Plugins/iOS/BloopThermal.mm). Android: PowerManager.getCurrentThermalStatus (Android
/// 10+) and getThermalHeadroom (Android 11+, a forecast: 1.0 = throttling within the next 10 s). Older Android, the editor
/// and any error read 0, so nothing ever steps down because of a missing reading.
/// </summary>
public static class DeviceThermal
{
    /// <summary>0 nominal .. 3 critical (last reading).</summary>
    public static int Level { get; private set; }
    /// <summary>Android 11+: the 10 s forecast (0 cool .. 1 throttling); -1 = not available.</summary>
    public static float Headroom { get; private set; } = -1f;
    /// <summary>Editor / tests: when >= 0, Level reads this instead of the device.</summary>
    public static int Override = -1;

    const float PollSeconds = 5f;   // Android allows a headroom call about once a second; 5 s is plenty
    static float nextPoll;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Level = 0; Headroom = -1f; Override = -1; nextPoll = 0f; }

    /// <summary>Reads the device at most every few seconds (call it every frame; it returns at once in between).</summary>
    public static void Poll()
    {
        if (Override >= 0) { Level = Mathf.Clamp(Override, 0, 3); return; }
        if (Time.unscaledTime < nextPoll) return;
        nextPoll = Time.unscaledTime + PollSeconds;
        try { Level = Read(); }
        catch (System.Exception) { Level = 0; }
    }

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int _BloopThermalState();
    static int Read() => Mathf.Clamp(_BloopThermalState(), 0, 3);
#elif UNITY_ANDROID && !UNITY_EDITOR
    static AndroidJavaObject power;
    static int sdk = -1;

    static int Read()
    {
        if (sdk < 0) using (var v = new AndroidJavaClass("android.os.Build$VERSION")) sdk = v.GetStatic<int>("SDK_INT");
        if (sdk < 29) return 0;
        if (power == null)
            using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = up.GetStatic<AndroidJavaObject>("currentActivity"))
                power = activity.Call<AndroidJavaObject>("getSystemService", "power");
        if (power == null) return 0;
        // THERMAL_STATUS_NONE 0, LIGHT 1, MODERATE 2, SEVERE 3, CRITICAL 4, EMERGENCY 5, SHUTDOWN 6
        int status = power.Call<int>("getCurrentThermalStatus");
        int level = status >= 3 ? 3 : status;
        if (sdk >= 30)
        {
            float h = power.Call<float>("getThermalHeadroom", 10);
            Headroom = float.IsNaN(h) ? -1f : h;
            if (Headroom >= 1f) level = Mathf.Max(level, 2);
            else if (Headroom >= 0.85f) level = Mathf.Max(level, 1);
        }
        return level;
    }
#else
    static int Read() => 0;
#endif
}
