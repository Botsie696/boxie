#if UNITY_EDITOR
using UnityEditor;

/// <summary>Tools > Mobile Perf > Editor Play: Fast Leg Shader - editor Play draws the legs with the split variants (seconds to
/// compile) instead of the full every-level program (3-4 minutes with FXC after a leg edit, holding every domain reload).
/// See LegDesignKeywords316.EditorFast. On by default; untick to check the full program as iPhone draws it.</summary>
static class LegSplitEditorMenu316
{
    const string Item = "Tools/Mobile Perf/Editor Play: Fast Leg Shader (split variants)";

    [MenuItem(Item, false, 200)]
    static void Toggle() => EditorPrefs.SetBool(LegDesignKeywords316.EditorFastPref, !LegDesignKeywords316.EditorFast);

    [MenuItem(Item, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(Item, LegDesignKeywords316.EditorFast);
        return !EditorApplication.isPlaying;
    }
}
#endif
