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
            EditorApplication.update -= QueueTick;
            EditorApplication.update += QueueTick;
        }

        // the queue moves on from the editor loop (a delayCall queued as play mode ends can be lost): back in edit mode,
        // nothing compiling, no probe starting, for a moment -> the next entry
        static double queueReadyAt = -1;
        static void QueueTick()
        {
            if (!SessionState.GetBool("CurveLevel.ProbeQueueOn", false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || SessionState.GetBool(Key, false))
            {
                queueReadyAt = -1;
                return;
            }
            if (queueReadyAt < 0) { queueReadyAt = EditorApplication.timeSinceStartup + 1.5; return; }
            if (EditorApplication.timeSinceStartup < queueReadyAt) return;
            queueReadyAt = -1;
            NextInQueue();
        }

        const string OutKey = "CurveLevel.ProbeOut", StressKey = "CurveLevel.ProbeStress", WearKey = "CurveLevel.ProbeWear";

        /// <summary>As Probe, wearing these shop characters in turn during the quest run (comma list) and measuring each.</summary>
        public static void ProbeWear(string scenePath, string outDir, bool stress, string wearIds)
        {
            SessionState.SetString(WearKey, wearIds ?? "");
            Probe(scenePath, outDir, stress);
        }

        [MenuItem("Tools/Curve Level/Probe (bot run + screenshots)")]
        public static void Probe() => Probe(CurveSceneBuilder.ScenePath, "Temp/CurveProbe", true);

        /// <summary>Bot run + screenshots of any curve scene (the side quests' worlds too) into outDir; stress = the track stress test first.</summary>
        public static void Probe(string scenePath, string outDir, bool stress)
        {
            SessionState.SetString(OutKey, outDir);
            SessionState.SetBool(StressKey, stress);
            if (EditorApplication.isPlaying) { AddProbe(); return; }
            if (!System.IO.File.Exists(scenePath)) { Debug.LogWarning("[CurveProbe] No scene " + scenePath); return; }
            var active = EditorSceneManager.GetActiveScene();
            if (active.path != scenePath)
            {
                if (active.isDirty) { Debug.LogWarning("[CurveProbe] The open scene has unsaved changes - save or discard them first."); return; }
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            }
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        [MenuItem("Tools/Curve Level/Probe World/Donut Drift")] static void PDonut() => Probe(CurveSceneBuilder.Root + "/CurveDonut.unity", "Temp/CurveProbe_Donut", false);
        [MenuItem("Tools/Curve Level/Probe World/Neon Noel")] static void PNoel() => Probe(CurveSceneBuilder.Root + "/CurveNoel.unity", "Temp/CurveProbe_Noel", false);
        [MenuItem("Tools/Curve Level/Probe World/Block Drop")] static void PBlocks() => Probe(CurveSceneBuilder.Root + "/CurveBlocks.unity", "Temp/CurveProbe_Blocks", false);
        [MenuItem("Tools/Curve Level/Probe World/Paper Rockets")] static void PPaper() => Probe(CurveSceneBuilder.Root + "/CurvePaper.unity", "Temp/CurveProbe_Paper", false);
        [MenuItem("Tools/Curve Level/Probe World/Brick Skies")] static void PBricks() => Probe(CurveSceneBuilder.Root + "/CurveBricks.unity", "Temp/CurveProbe_Bricks", false);

        const string QueueKey = "CurveLevel.ProbeQueue", QueueOn = "CurveLevel.ProbeQueueOn";

        /// <summary>
        /// Several probes one after another, unattended: entries split by ';', each "scenePath|outDir|stress 0/1|wear ids".
        /// Logs "[CurveProbe] queue done" after the last one.
        /// </summary>
        public static void ProbeQueue(string queue)
        {
            SessionState.SetString(QueueKey, queue ?? "");
            SessionState.SetBool(QueueOn, true);   // QueueTick starts the first one
        }

        static void NextInQueue()
        {
            if (!SessionState.GetBool(QueueOn, false)) return;
            string q = SessionState.GetString(QueueKey, "").Trim();
            if (q.Length == 0) { SessionState.SetBool(QueueOn, false); Debug.Log("[CurveProbe] queue done"); return; }
            int i = q.IndexOf(';');
            string head = i < 0 ? q : q.Substring(0, i);
            SessionState.SetString(QueueKey, i < 0 ? "" : q.Substring(i + 1));
            string[] f = head.Split('|');
            ProbeWear(f[0].Trim(), f.Length > 1 ? f[1].Trim() : "Temp/CurveProbe", f.Length > 2 && f[2].Trim() == "1", f.Length > 3 ? f[3].Trim() : "");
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
            probe.outDir = SessionState.GetString(OutKey, "Temp/CurveProbe");
            probe.stressTest = SessionState.GetBool(StressKey, true);
            probe.wearIds = SessionState.GetString(WearKey, "");
            SessionState.SetString(WearKey, "");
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
