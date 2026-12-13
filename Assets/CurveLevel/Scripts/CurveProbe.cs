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
            if (game.questMode) { yield return QuestProbe(); yield break; }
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

        // ------------------------------------------------------------------ rescue quest

        [Tooltip("Quest probe: the run before the finale plays at this time scale (the finale sets its own).")]
        public float questRunSpeedUp = 2.5f;

        readonly System.Collections.Generic.HashSet<string> pickupShots = new System.Collections.Generic.HashSet<string>();

        [Tooltip("Quest probe: shop characters worn in turn during the run (comma list; empty = the equipped one). Each is " +
                 "measured against the beam (regular ratio = 1 leg wide), its feet against the face, its moving parts and its run.")]
        public string wearIds = "";

        GameObject FindWorn()
        {
            if (game.runner.body == null) return null;
            foreach (Transform c in game.runner.body) if (c.name.StartsWith("Worn_") && c.gameObject.activeSelf) return c.gameObject;
            return null;
        }

        IEnumerator WornCheck()
        {
            string[] ids = string.IsNullOrEmpty(wearIds) ? new string[] { null } : wearIds.Split(',');
            float keep = Time.timeScale;
            Time.timeScale = 1f;
            foreach (string raw in ids)
            {
                string id = raw != null ? raw.Trim() : null;
                GameObject worn = id != null ? game.DebugWear(id) : FindWorn();
                if (worn == null)
                {
                    log.AppendLine($"[worn] {id ?? "equipped"}: none (the built-in Totem)");
                    if (id == "totem" && game.runner.bodyRenderer != null)
                    {
                        yield return new WaitForSeconds(0.5f);
                        Camera tc = Camera.main;
                        Bounds tb = game.runner.bodyRenderer.bounds;
                        float t0y = 9f, t1y = -9f;
                        for (int c = 0; c < 8; c++)
                        {
                            Vector3 corner = tb.center + Vector3.Scale(tb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                            float vy = tc != null ? tc.WorldToViewportPoint(corner).y : 0f;
                            t0y = Mathf.Min(t0y, vy); t1y = Mathf.Max(t1y, vy);
                        }
                        log.AppendLine($"[size] Totem: {game.runner.body.lossyScale.x / (game.track.halfWidth * 2f):F2} beams wide (target = beamFit), " +
                                       $"{t1y - t0y:F3} of the screen tall, camera ortho {(tc != null ? tc.orthographicSize : 0f):F1}");
                        yield return Shot("q03_worn_totem");
                    }
                    continue;
                }
                int landings = 0;
                RunStandIn si = worn.GetComponent<RunStandIn>();
                System.Action onLand = () => landings++;
                if (si != null) si.Landed += onLand;
                yield return new WaitForSeconds(0.3f);
                if (worn == null) continue;

                // size + feet in the runner's frame (bind-pose mesh bounds of every drawn mesh)
                Transform rt = game.runner.transform;
                Bounds b = default;
                bool any = false;
                foreach (Renderer r in worn.GetComponentsInChildren<Renderer>())
                {
                    Mesh m = r is SkinnedMeshRenderer smr ? smr.sharedMesh : (r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null);
                    if (m == null || !r.enabled) continue;
                    Bounds mb = m.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        Vector3 p = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        Vector3 l = rt.InverseTransformPoint(r.transform.TransformPoint(p));
                        if (!any) { b = new Bounds(l, Vector3.zero); any = true; } else b.Encapsulate(l);
                    }
                }
                float beam = game.track.halfWidth * 2f;

                // moving parts: every bone / part's local pose now and 0.8 s later
                var parts = worn.GetComponentsInChildren<Transform>();
                var pose = new Matrix4x4[parts.Length];
                for (int i = 0; i < parts.Length; i++) pose[i] = Matrix4x4.TRS(parts[i].localPosition, parts[i].localRotation, parts[i].localScale);
                yield return new WaitForSeconds(0.8f);
                if (worn == null) continue;
                int moved = 0;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (parts[i] == null || parts[i] == worn.transform) continue;
                    Matrix4x4 now = Matrix4x4.TRS(parts[i].localPosition, parts[i].localRotation, parts[i].localScale);
                    float d = 0f;
                    for (int k = 0; k < 16; k++) d = Mathf.Max(d, Mathf.Abs(now[k] - pose[i][k]));
                    if (d > 1e-4f) moved++;
                }
                int scripts = 0, on = 0;
                foreach (MonoBehaviour mb in worn.GetComponentsInChildren<MonoBehaviour>()) { scripts++; if (mb.enabled) on++; }
                int ps = worn.GetComponentsInChildren<ParticleSystem>().Length;
                log.AppendLine($"[worn] {worn.name}: {b.size.x / beam:F2} beams wide (target = beamFit), {b.size.y:F2} tall, feet {b.min.y + game.runner.hover:+0.00;-0.00} off the face; " +
                               $"moving parts {moved}/{parts.Length - 1}, scripts on {on}/{scripts}, aura systems {ps}; " +
                               (si != null ? $"stand-in running {si.IsRunning} speed {si.forwardSpeed:F1} to corner {si.ToCorner:F1} landings {landings}" : "NO stand-in"));
                // on-screen size, to compare with the regular game (3.16 level 14: ortho 31.2, emo_zany 0.038 of the screen tall)
                {
                    Camera gc = Camera.main;
                    Bounds wb = new Bounds(worn.transform.position, Vector3.zero); bool anyR = false;
                    foreach (Renderer rd in worn.GetComponentsInChildren<Renderer>())
                    {
                        if (rd is ParticleSystemRenderer || rd is TrailRenderer || rd is LineRenderer || !rd.enabled) continue;
                        if (!anyR) { wb = rd.bounds; anyR = true; } else wb.Encapsulate(rd.bounds);
                    }
                    float y0 = 9f, y1 = -9f;
                    for (int c = 0; c < 8; c++)
                    {
                        Vector3 corner = wb.center + Vector3.Scale(wb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        float vy = gc != null ? gc.WorldToViewportPoint(corner).y : 0f;
                        y0 = Mathf.Min(y0, vy); y1 = Mathf.Max(y1, vy);
                    }
                    log.AppendLine($"[size] {worn.name}: {y1 - y0:F3} of the screen tall, camera ortho {(gc != null ? gc.orthographicSize : 0f):F1}, world scale {worn.transform.lossyScale.x:F2}");
                }
                yield return Shot("q03_worn_" + (id ?? "equipped"));
                if (si != null) si.Landed -= onLand;
            }
            Time.timeScale = keep;
        }

        IEnumerator QuestProbe()
        {
            game.dryRun = true;
            game.probeBot = true;
            yield return null;
            // the ready card first (no run)
            var startReady = typeof(CurveGame).GetMethod("ReadyCard", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            startReady?.Invoke(game, null);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("q00_ready");

            log.AppendLine($"[quest] warm-up drew {CurveWarmup.LastCount} materials under the opening fade");
            game.ProbeStart(true);
            float t0 = Time.realtimeSinceStartup;
            int shot = 0;
            float[] runShots = { 1.2f, 6f, 14f };
            while (!game.QuestFinale && game.runner.Alive && Time.realtimeSinceStartup - t0 < 120f)
            {
                Time.timeScale = questRunSpeedUp;
                if (shot < runShots.Length && Time.realtimeSinceStartup - t0 >= runShots[shot])
                {
                    Time.timeScale = 1f;
                    yield return Shot($"q0{shot + 1}_run");
                    if (shot == 0 && game.runner.Alive) yield return WornCheck();
                    if (shot == 1 && game.runner.Alive && !game.QuestFinale)
                    {
                        // the pause panel, then the 3-2-1 count back in, then the run carries on
                        game.ProbePause();
                        yield return new WaitForSecondsRealtime(0.4f);
                        bool frozen = Time.timeScale == 0f && game.QuestPaused;
                        yield return Shot("q04_pause");
                        game.ProbeResume();
                        yield return new WaitForSecondsRealtime(0.3f);
                        yield return Shot("q04_countdown");
                        // leaving the app mid-count: back on the PAUSED panel, the count cancelled, the run still frozen
                        game.DebugAppLeave();
                        yield return new WaitForSecondsRealtime(1.6f);
                        log.AppendLine($"[quest] app left mid-count: paused {game.QuestPaused}, count cancelled {!game.QuestCounting}, frozen {Time.timeScale == 0f}");
                        game.ProbeResume();
                        float tp = Time.realtimeSinceStartup;
                        while (game.QuestPaused && Time.realtimeSinceStartup - tp < 4f) yield return null;
                        log.AppendLine($"[quest] pause: frozen {frozen}, resumed after the count {!game.QuestPaused} ({Time.realtimeSinceStartup - tp:F2} s), alive {game.runner.Alive}");
                    }
                    shot++;
                }
                // close-ups of the pickups: a letter and a diamond (the face they are on is logged), and the HUD after each lands
                foreach (Pickup p in game.track.pickups)
                {
                    if (p.taken || p.s - game.runner.S > 7f || p.s - game.runner.S < 3f) continue;
                    string tag = p.kind == PickupKind.Letter ? "letter" : "diamond";
                    if (pickupShots.Contains(tag)) continue;
                    pickupShots.Add(tag);
                    Time.timeScale = 1f;
                    log.AppendLine($"[quest] {tag} shot: face {p.face} (runner face {game.runner.Face}), {p.s - game.runner.S:F1} ahead");
                    yield return Shot($"q05_{tag}");
                    float tw = Time.realtimeSinceStartup;
                    while (!p.taken && game.runner.Alive && Time.realtimeSinceStartup - tw < 3f) yield return null;
                    yield return new WaitForSecondsRealtime(0.25f);
                    yield return Shot($"q06_{tag}_flying");
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Shot($"q07_{tag}_landed");
                    break;
                }
                yield return null;
            }
            log.AppendLine($"[quest] word {game.track.Word}: letters {game.LettersGot}/{game.track.Word.Length}, diamonds {game.Diamonds}, coins {game.Coins}, legs {game.Score}, alive {game.runner.Alive} ({game.runner.DeathCause} {game.runner.DeathDetail}), run took {Time.realtimeSinceStartup - t0:F0} s real");
            log.AppendLine("[quest] path: " + game.track.PathShape);
            if (game.QuestFinale)
            {
                float tf = Time.realtimeSinceStartup;
                // the bullet-time moment just before the cage
                while (game.Cage != null && !game.Cage.Broken && game.Cage.HitS - game.runner.S > 1.6f && Time.realtimeSinceStartup - tf < 10f) yield return null;
                log.AppendLine($"[quest] finale entry -> bullet time {Time.realtimeSinceStartup - tf:F2} s real");
                yield return Shot("q10_approach");
                while (game.Cage != null && !game.Cage.Broken && Time.realtimeSinceStartup - tf < 15f) yield return null;
                float ts = Time.realtimeSinceStartup;
                yield return new WaitForSecondsRealtime(0.03f);
                yield return Shot("q11_smash");
                yield return new WaitForSecondsRealtime(0.15f);
                yield return Shot("q12_punch");
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("q13_sprint");
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("q14_lap");
                while (!game.QuestRewardShown && Time.realtimeSinceStartup - ts < 20f) yield return null;
                log.AppendLine($"[quest] smash -> reward sheet {Time.realtimeSinceStartup - ts:F2} s real (incl. screenshot time), card {(game.QuestRewardShown ? "shown" : "MISSING")}, coins {game.Coins}");
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("q15_reward");
            }

            // a death: bot off -> the over card
            game.ProbeStart(false);
            float td = Time.realtimeSinceStartup;
            while (game.runner.Alive && Time.realtimeSinceStartup - td < 20f) yield return null;
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Shot("q20_over");

            Time.timeScale = 1f;
            log.Insert(0, $"[CurveProbe quest] errors {errors}\n");
            log.AppendLine().Append(stressLog);
            File.WriteAllText(Path.Combine(outDir, "report.txt"), log.ToString());
            Debug.Log(log.ToString());
            Debug.Log("[CurveProbe] done");
        }
    }
}
