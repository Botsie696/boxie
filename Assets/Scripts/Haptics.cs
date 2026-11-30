using System.Runtime.InteropServices;

/// <summary>Soft iOS haptics (UISelectionFeedbackGenerator / light and medium UIImpactFeedbackGenerator). No-op elsewhere.</summary>
public static class Haptics
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void _HapticSelection();
    [DllImport("__Internal")] static extern void _HapticLightImpact();
    [DllImport("__Internal")] static extern void _HapticMediumImpact();

    // honours Settings > HAPTICS everywhere (gameplay used to buzz even with it OFF)
    static bool On => SaveSystem.Data.settings.haptics;
    public static void Selection() { if (On) _HapticSelection(); }
    public static void LightImpact() { if (On) _HapticLightImpact(); }
    public static void MediumImpact() { if (On) _HapticMediumImpact(); }
#else
    public static void Selection() { }
    public static void LightImpact() { }
    public static void MediumImpact() { }
#endif
}
