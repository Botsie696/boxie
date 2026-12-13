using UnityEditor;
using UnityEngine;

namespace CurveLevel.EditorTools
{
    /// <summary>
    /// Test helper for the quest coin flight (12-12): in Play, waits for the first coin to leave the track and saves
    /// screenshots along its flight into the counter (Temp/coinfly_<n>_<inAir>_<landed>.png). Start a quest first (Camera
    /// Trace or the map).
    /// </summary>
    static class CurveCoinShots
    {
        static readonly double[] At = { 0.0, 0.1, 0.2, 0.3, 0.4, 0.5, 0.56, 0.66 };

        [MenuItem("Tools/Curve Level/Probe/Coin Flight Shots")]
        static void Shots()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[CoinShots] enter Play and start a quest first"); return; }
            var hud = Object.FindFirstObjectByType<CurveQuestHud>();
            if (hud == null) { Debug.LogWarning("[CoinShots] no quest HUD"); return; }
            foreach (string old in System.IO.Directory.GetFiles("Temp", "coinfly_*.png")) System.IO.File.Delete(old);
            double t0 = EditorApplication.timeSinceStartup, first = -1;
            int n = 0;
            EditorApplication.CallbackFunction cb = null;
            cb = () =>
            {
                double now = EditorApplication.timeSinceStartup;
                if (!EditorApplication.isPlaying || hud == null || n >= At.Length || now - t0 > 60)
                {
                    EditorApplication.update -= cb;
                    Debug.Log("[CoinShots] done " + n);
                    return;
                }
                if (first < 0) { if (hud.CoinsInAir > 0) first = now; else return; }
                if (now - first < At[n]) return;
                ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Temp/coinfly_" + n + "_" + hud.CoinsInAir + "_" + hud.CoinsLanded + ".png"));
                n++;
            };
            EditorApplication.update += cb;
            Debug.Log("[CoinShots] watching");
        }

        /// <summary>In Play during a quest: shots of the next 3 mid-leg station towers as the runner comes up to them
        /// (Temp/tower_<n>.png, 2 per tower).</summary>
        [MenuItem("Tools/Curve Level/Probe/Tower Shots")]
        static void TowerShots()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[TowerShots] enter Play and start a quest first"); return; }
            var track = Object.FindFirstObjectByType<CurveTrack>();
            var runner = Object.FindFirstObjectByType<CurveRunner>();
            if (track == null || runner == null) { Debug.LogWarning("[TowerShots] no quest"); return; }
            foreach (string old in System.IO.Directory.GetFiles("Temp", "tower_*.png")) System.IO.File.Delete(old);
            double t0 = EditorApplication.timeSinceStartup, next = 0;
            int n = 0, towers = 0;
            float lastS0 = -999f;
            EditorApplication.CallbackFunction cb = null;
            cb = () =>
            {
                double now = EditorApplication.timeSinceStartup;
                if (!EditorApplication.isPlaying || track == null || towers >= 3 || now - t0 > 90)
                {
                    EditorApplication.update -= cb;
                    Debug.Log("[TowerShots] done " + n + " shots, " + towers + " towers");
                    return;
                }
                if (now < next) return;
                foreach (var h in track.hazards)
                {
                    if (!h.station || h.s0 <= lastS0 + 0.5f) continue;
                    float d = h.s0 - runner.S;
                    if (d < 2.5f || d > 8f) continue;
                    ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Temp/tower_" + n + ".png"));
                    n++;
                    if (n % 2 == 0) { towers++; lastS0 = h.s0; }
                    next = now + 0.3;
                    break;
                }
            };
            EditorApplication.update += cb;
            Debug.Log("[TowerShots] watching");
        }
    }
}
