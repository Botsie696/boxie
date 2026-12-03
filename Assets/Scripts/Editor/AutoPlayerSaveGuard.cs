#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The AutoPlayer bot is a Play-mode test tool (NeonShot.Go, the Shift+L hotkey, test harnesses add it to the runner).
/// It was found SAVED on MainPlayer in scene 3.12 (2026-11-29), so every run was steered by the bot. This guard strips
/// any AutoPlayer from a scene the moment it is saved outside Play mode, and says so in the console.
/// </summary>
[InitializeOnLoad]
static class AutoPlayerSaveGuard
{
    static AutoPlayerSaveGuard()
    {
        EditorSceneManager.sceneSaving -= OnSaving;
        EditorSceneManager.sceneSaving += OnSaving;
    }

    static void OnSaving(UnityEngine.SceneManagement.Scene scene, string path)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (AutoPlayer bot in root.GetComponentsInChildren<AutoPlayer>(true))
            {
                Debug.LogWarning("[AutoPlayerSaveGuard] removed the test bot (AutoPlayer) from '" + bot.gameObject.name + "' before saving " + path + " - it is only for Play mode.");
                Object.DestroyImmediate(bot);
            }
    }
}
#endif
