using UnityEditor;
using UnityEngine;

/// <summary>Editor shortcuts for testing the tutorial (TutorialManager saves PlayerPrefs "TutorialCompleted").</summary>
public static class TutorialMenu
{
    // Also the 3.13 / 3.14 guide's practice count, so its practice corners and "YOU'RE READY!" come again too.
    // (3.14 only gets the guide while TutorialCompleted is unset: this is how to see it there.)
    [MenuItem("Tools/Tutorial/Reset TutorialCompleted (play it again)")]
    static void Reset()
    {
        PlayerPrefs.DeleteKey(TutorialManager.PrefKey);
        PlayerPrefs.DeleteKey(Tut313Buddy.PracticeKey);
        PlayerPrefs.Save();
        Debug.Log("[Tutorial] TutorialCompleted + practice count cleared - the tutorial (3.14: lessons, practice, YOU'RE READY!) runs next time.");
    }

    [MenuItem("Tools/Tutorial/Reset first-encounter hints (show them again)")]
    static void ResetHints()
    {
        foreach (FirstEncounterHints.HintType t in System.Enum.GetValues(typeof(FirstEncounterHints.HintType)))
            PlayerPrefs.DeleteKey("FirstHint_" + t);
        PlayerPrefs.Save();
        Debug.Log("[Tutorial] first-encounter hints cleared - each shows once more.");
    }

    [MenuItem("Tools/Tutorial/Mark TutorialCompleted (skip it)")]
    static void Skip()
    {
        PlayerPrefs.SetInt(TutorialManager.PrefKey, 1);
        PlayerPrefs.Save();
        Debug.Log("[Tutorial] TutorialCompleted set - the tutorial is skipped.");
    }
}
