using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CurveLevel.EditorTools
{
    /// <summary>
    /// Tools > Curve Level > Probe: opens the curve scene, enters Play, runs the bot (CurveProbe) with screenshots and a
    /// report in Temp/CurveProbe, then leaves Play. Only for testing the prototype.
    /// </summary>
    [InitializeOnLoad]
    public static class CurveProbeMenu
    {
        const string Key = "CurveLevel.ProbePending";

        static CurveProbeMenu()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("Tools/Curve Level/Probe (bot run + screenshots)")]
        public static void Probe()
        {
            if (EditorApplication.isPlaying) { AddProbe(); return; }
            if (!System.IO.File.Exists(CurveSceneBuilder.ScenePath)) CurveSceneBuilder.Build();
            var active = EditorSceneManager.GetActiveScene();
            if (active.path != CurveSceneBuilder.ScenePath)
            {
                if (active.isDirty) { Debug.LogWarning("[CurveProbe] The open scene has unsaved changes - save or discard them first."); return; }
                EditorSceneManager.OpenScene(CurveSceneBuilder.ScenePath, OpenSceneMode.Single);
            }
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            AddProbe();
        }

        static void AddProbe()
        {
            var game = Object.FindFirstObjectByType<CurveGame>();
            if (game == null) { Debug.LogWarning("[CurveProbe] No CurveGame in the open scene."); return; }
            var probe = game.gameObject.AddComponent<CurveProbe>();
            Application.logMessageReceived += StopWhenDone;
            _ = probe;
        }

        static void StopWhenDone(string msg, string stack, LogType type)
        {
            if (msg != "[CurveProbe] done") return;
            Application.logMessageReceived -= StopWhenDone;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        }
    }
}
