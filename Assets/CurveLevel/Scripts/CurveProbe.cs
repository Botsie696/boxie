using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// Curve level test helper (editor only use; added by Tools > Curve Level > Probe). Runs the bot for a while with
    /// auto-restart, saves a few screenshots, checks the track never comes near itself, then lets the runner die once
    /// (bot off) to show the game-over card, and writes a report. Never in the scene file.
    /// </summary>
    public class CurveProbe : MonoBehaviour
    {
        public float botSeconds = 30f;
        public float[] shotTimes = { 2.5f, 7f, 12f, 18f, 24f };
        public string outDir = "Temp/CurveProbe";
        public bool stressTest = true;
        [Tooltip("The visual part of the test puts obstacles on every leg (runtime only) so the shots show them.")]
        public bool showcaseObstacles = true;
        [Tooltip("Run the camera at a phone's portrait aspect (judge the *_phone shots).")]
        public bool phoneAspect = true;
        [Tooltip("After the normal bot run, the bot plays on at 4x time to this leg for a look at the fast part (0 = off).")]
        public int fastForwardLegs = 110;
        readonly StringBuilder stressLog = new StringBuilder();

        CurveGame game;
        readonly StringBuilder log = new StringBuilder();
        int deaths, frames, errors;
        float maxSpeed, minGap = 999f, worstDt;
        int maxScore, coinsTotal;

        void Start()
        {
            game = FindFirstObjectByType<CurveGame>();
            // frame like a phone (portrait 9:19.5): the camera's framing logic reads the aspect. Landscape shots look stretched.
            if (phoneAspect && Camera.main != null) Camera.main.aspect = 720f / 1560f;
            Directory.CreateDirectory(outDir);
            Application.logMessageReceived += OnLog;
            StartCoroutine(Run());
        }

        void OnDestroy() { Application.logMessageReceived -= OnLog; Time.timeScale = 1f; }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception) { errors++; if (errors < 10) log.AppendLine("ERROR " + msg); }
        }

        IEnumerator Run()
        {
            yield return null;
            if (stressTest)
            {
                float st0 = Time.realtimeSinceStartup;
                yield return CurveStress.Run(game, stressLog);
                stressLog.AppendLine($"(stress took {Time.realtimeSinceStartup - st0:F1} s)");
                yield return null;
            }
            // visual check of the obstacles: every leg carries them in this test run only (runtime values, never saved)
            int keepFirst = game.track.firstObstacleLeg;
            float keepChance = game.track.obstacleChance;
            if (showcaseObstacles) { game.track.firstObstacleLeg = 1; game.track.obstacleChance = 1f; }
            game.FreshReady();
            yield return null;
            yield return Shot("00_ready");
            game.runner.autoPlay = true;
            game.BeginRun();
            float t0 = Time.time;
            int next = 0;
            while (Time.time - t0 < botSeconds)
            {
                frames++;
                worstDt = Mathf.Max(worstDt, Time.unscaledDeltaTime);
                maxSpeed = Mathf.Max(maxSpeed, game.runner.Speed);
                maxScore = Mathf.Max(maxScore, game.Score);
                if (!game.runner.Alive && game.runner.DeadTime > t0) { deaths++; log.AppendLine($"death {game.runner.DeathCause} at S {game.runner.S:F1} score {game.Score}: {game.runner.DeathDetail}"); yield return new WaitForSeconds(1f); game.BeginRun(); }
                if (next < shotTimes.Length && Time.time - t0 >= shotTimes[next]) { yield return Shot($"{next + 1:00}_run_{shotTimes[next]:F0}s"); next++; }
                if (frames % 30 == 0) minGap = Mathf.Min(minGap, ClosestApproach());
                coinsTotal = Mathf.Max(coinsTotal, game.Coins);
                yield return null;
            }
            // fast forward: the bot at 4x time to reach the late, fast part of a run, then a look at it
            if (fastForwardLegs > 0)
            {
                if (!game.runner.Alive) { yield return new WaitForSeconds(1f); game.BeginRun(); }
                Time.timeScale = 4f;
                float tf = Time.realtimeSinceStartup;
                while (game.Score < fastForwardLegs && Time.realtimeSinceStartup - tf < 90f)
                {
                    maxSpeed = Mathf.Max(maxSpeed, game.runner.Speed);
                    if (!game.runner.Alive) { deaths++; log.AppendLine($"fast-forward death {game.runner.DeathCause} at leg {game.Score} speed {game.runner.Speed:F1}: {game.runner.DeathDetail}"); break; }
                    yield return null;
                }
                Time.timeScale = 1f;
                log.AppendLine($"fast-forward reached leg {game.Score} at speed {game.runner.Speed:F1} in {Time.realtimeSinceStartup - tf:F0} s");
                yield return new WaitForSeconds(0.4f);
                yield return Shot("06_fast");
                yield return new WaitForSeconds(0.6f);
                yield return Shot("07_fast");
            }

            // one honest death: bot off, keep going until a curve throws it off
            game.runner.autoPlay = false;
            float t1 = Time.time;
            while (game.runner.Alive && Time.time - t1 < 12f) yield return null;
            yield return new WaitForSeconds(0.3f);
            yield return Shot("90_death");
            yield return new WaitForSeconds(1.2f);
            yield return Shot("91_gameover");

            log.Insert(0, $"[CurveProbe] frames {frames} worstDt {worstDt * 1000f:F0} ms, maxSpeed {maxSpeed:F1}, maxScore {maxScore}, coins {coinsTotal}, bot deaths {deaths}, closest approach of non-adjacent track {minGap:F2} (clearance {game.track.clearance}), legs laid {game.track.LegsLaid}, errors {errors}, final death '{game.runner.DeathCause}'\n");
            game.track.firstObstacleLeg = keepFirst;
            game.track.obstacleChance = keepChance;
            log.AppendLine().Append(stressLog);
            File.WriteAllText(Path.Combine(outDir, "report.txt"), log.ToString());
            Debug.Log(log.ToString());
            Debug.Log("[CurveProbe] done");
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
            PortraitShot(name);
        }

        // the same frame as a phone sees it (portrait 9:19.5), camera only (no HUD)
        void PortraitShot(string name)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            const int w = 720, h = 1560;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture keep = cam.targetTexture, active = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = keep;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            File.WriteAllBytes(Path.Combine(outDir, name + "_phone.png"), tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
            Destroy(rt);
        }

        // smallest centre-line distance between track parts that are not neighbours (should stay >= clearance)
        float ClosestApproach()
        {
            var ps = game.track.pieces;
            float best = 999f;
            for (int i = 0; i < ps.Count; i++)
                for (int j = i + 3; j < ps.Count; j++)
                {
                    int na = Mathf.CeilToInt(ps[i].length), nb = Mathf.CeilToInt(ps[j].length);
                    for (int a = 0; a <= na; a++)
                    {
                        ps[i].Eval(ps[i].s0 + ps[i].length * a / Mathf.Max(1, na), out Vector3 pa, out _);
                        for (int b = 0; b <= nb; b++)
                        {
                            ps[j].Eval(ps[j].s0 + ps[j].length * b / Mathf.Max(1, nb), out Vector3 pb, out _);
                            best = Mathf.Min(best, Vector3.Distance(pa, pb));
                        }
                    }
                }
            return best;
        }
    }
}
