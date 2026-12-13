using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CurveLevel.EditorTools
{
    /// <summary>Tools > Curve Level > Camera Trace: opens a quest world, plays a bot run with many side switches and logs
    /// the camera every frame (CurveCamTrace), then leaves Play.</summary>
    [InitializeOnLoad]
    public static class CurveCamTraceMenu
    {
        const string Key = "CurveLevel.CamTracePending";

        static CurveCamTraceMenu()
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("Tools/Curve Level/Camera Trace/Brick Skies")] static void TBricks() => Trace(CurveSceneBuilder.Root + "/CurveBricks.unity");
        [MenuItem("Tools/Curve Level/Camera Trace/Donut Drift")] static void TDonut() => Trace(CurveSceneBuilder.Root + "/CurveDonut.unity");
        [MenuItem("Tools/Curve Level/Camera Trace/Neon Swirl")] static void TSwirl() => Trace(CurveSceneBuilder.ScenePath);
        [MenuItem("Tools/Curve Level/Camera Trace/Noel")] static void TNoel() => Trace(CurveSceneBuilder.Root + "/CurveNoel.unity");
        [MenuItem("Tools/Curve Level/Camera Trace/Block Drop")] static void TBlocks() => Trace(CurveSceneBuilder.Root + "/CurveBlocks.unity");
        [MenuItem("Tools/Curve Level/Camera Trace/Paper Rockets")] static void TPaper() => Trace(CurveSceneBuilder.Root + "/CurvePaper.unity");

        public static void Trace(string scenePath)
        {
            if (EditorApplication.isPlaying) return;
            var active = EditorSceneManager.GetActiveScene();
            if (active.path != scenePath)
            {
                if (active.isDirty) { Debug.LogWarning("[CurveCamTrace] save or discard the open scene first"); return; }
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            }
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            var game = Object.FindFirstObjectByType<CurveGame>();
            if (game == null) return;
            game.gameObject.AddComponent<CurveCamTrace>();
            Application.logMessageReceived += StopWhenDone;
        }

        static void StopWhenDone(string msg, string stack, LogType type)
        {
            if (!msg.StartsWith("[CurveCamTrace] done")) return;
            Application.logMessageReceived -= StopWhenDone;
            EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        }
    }
}
