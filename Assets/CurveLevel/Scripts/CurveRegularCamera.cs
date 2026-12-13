using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CurveLevel
{
    /// <summary>
    /// Side quests with the MAIN GAME's camera (2026-12-12, user: "same camera as regular levels ... slightly closer since we
    /// fade early and later ... similar feel, just closer and see more legs/cubes"). A copy of the regular rig's mode M / K
    /// (Assets/Scripts/CameraParentRotator.Rail / ModeM / Motion.cs + Scene315 ModeK315.cs) reading the curve track instead
    /// of DynamicPathGenerator; the regular files are not touched (this assembly cannot even see them).
    ///
    /// Copied as is (the regular profile values, MainScenePropCamera3_1_CameraFeel + CameraModeM_3_14 + CameraModeK_3_15):
    ///   - the rail: the track centre line Gaussian-smoothed over railSigmaSeconds of travel; the focus rides it a lead
    ///     (railLeadD s + lead room) ahead, softly saturated at leadMax half-screens; never reads the roll arc;
    ///   - D's soft slide (runner + imminent bend inside softFrameLimit, under the HUD, above the thumb band);
    ///   - M's preview zoom: runner + lookAheadSeconds of track + up to 3 bends by TIME (full within cornerFullSeconds,
    ///     joining over cornerJoinSeconds) with a peek past each, in a floor..cap band by speed, hysteresis / delays / rates;
    ///   - planned SmoothStep turns (rotSecondsPer90, peak rate) inside the motion budget; the runner safety clamp; the net;
    ///   - K's long-leg help (runner box wider, long-leg zoom sooner by "need").
    /// Side-quest changes (the curve worlds draw the track only ~44 u ahead and clear it ~6 u behind):
    ///   - `closer` (0.9): every zoom number is the regular one x 0.9;
    ///   - nothing past the drawn track is framed (look-ahead and bends cut at the reveal), so the zoom never widens for
    ///     empty space and every bend that IS drawn joins the frame: closer, and more legs on screen at once;
    ///   - the view turns toward the track's overall direction (the curve generator's "trend", like a regular zone's yaw),
    ///     the planned turn centred on the change.
    /// The finale (cage approach + spiral lap) and its zooms stay the backup camera's: this hands the pose back to
    /// CurveCamera (which keeps running underneath every frame) while CurveGame drives its overrides.
    ///
    /// BACKUP: CurveCamera is unchanged and still on the rig. Tools > Curve Level > Camera: Backup (old curve camera) in the
    /// editor, or Use = false, and it alone drives the shot again. Added at runtime to every rig with a CurveCamera, so no
    /// scene needs rebuilding.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(101)]   // after CurveCamera (100): it computes its pose, this one replaces it
    public class CurveRegularCamera : MonoBehaviour
    {
        // ------------------------------------------------------------------ switch
        /// <summary>True: side quests use this (the regular game's camera). False: the backup CurveCamera alone.</summary>
        public static bool Use = true;
        public const string PrefKey = "CurveLevel.RegularCamera";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
#if UNITY_EDITOR
            Use = UnityEditor.EditorPrefs.GetBool(PrefKey, true);
#endif
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if ((!Use && !Application.isEditor) || !scene.IsValid()) return;   // (editor + backup: added to measure only)
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (CurveCamera cc in root.GetComponentsInChildren<CurveCamera>(true))
                    if (cc.GetComponent<CurveRegularCamera>() == null) cc.gameObject.AddComponent<CurveRegularCamera>();
        }

        // ------------------------------------------------------------------ tuning
        [Header("Side quest")]
        [Tooltip("Every zoom number below is the regular one times this (0.9 = 10% closer than the main game).")]
        [Range(0.6f, 1.1f)] public float closer = 0.9f;
        [Tooltip("Share of the track shader's fade-in length (ahead) still counted as visible for the framing.")]
        [Range(0f, 1f)] public float visibleFadeShare = 0.5f;
        [Tooltip("A bend joins the framing over this many units as it comes out of the fade.")]
        public float visibleJoin = 6f;
        [Tooltip("The planned turn to a new overall direction is centred this many seconds of travel before the change.")]
        public float turnLeadSeconds = 1.2f;
        [Tooltip("On a death: follow this long, then hold still (as the backup camera).")]
        public float holdAfterDeath = 0.25f;
        [Tooltip("Seconds of the hand-over to the backup camera for the finale, and back.")]
        public float handoverSeconds = 0.8f;

        [Header("Regular feel profile (MainScenePropCamera3_1_CameraFeel)")]
        public float pitch = 35.264f;
        public float speedLow = 11.9f, speedHigh = 32f;
        public float runnerSafeX = 0.45f, runnerSafeYMin = -0.6f, runnerSafeYMax = 0.3f;
        [Range(0f, 0.3f)] public float hudTopReserve = 0.12f;
        [Range(0.4f, 0.98f)] public float softFrameLimit = 0.8f;
        public float mustSeePadding = 0.75f;
        [Range(0f, 0.5f)] public float thumbZoneHeight = 0.24f, thumbZoneWidth = 0.38f;
        public float railSpeedSmooth = 0.5f;
        public AnimationCurve railSigmaSeconds = AnimationCurve.Linear(0f, 1.15f, 1f, 0.65f);
        public float railLeadD = 0.35f;
        [Range(0f, 0.5f)] public float leadRoom = 0.25f;
        public float leadRoomSmooth = 0.6f;
        public float railHardLimit = 0.92f, railNetLookAhead = 0.25f;
        public float flowMax = 45f, rotMinBudgetShare = 0.35f;
        public float absoluteZoomCap = 34f;

        [Header("Regular mode M profile (CameraModeM_3_14)")]
        [Range(1, 3)] public int previewCorners = 3;
        public AnimationCurve cornerFullSeconds = AnimationCurve.Linear(0f, 2.8f, 1f, 2.6f);
        public float cornerJoinSeconds = 1.2f;
        public float peekCubes = 4f;
        public float lookAheadSeconds = 1.6f;
        [Range(0.1f, 0.6f)] public float leadMax = 0.30f;
        public float zoomFloor = 23.1f;
        public AnimationCurve zoomCap = AnimationCurve.Linear(0f, 28.5f, 1f, 31.5f);
        public float shortLegCubes = 24f, longLegCubes = 34f, longLegExtraZoom = 2.5f;
        [Range(0f, 0.2f)] public float zoomHysteresis = 0.08f;
        public float zoomWidenPerSecond = 1.8f, zoomTightenPerSecond = 0.6f, zoomTightenDelay = 2.5f, zoomSmooth = 1.3f;
        public float rotSecondsPer90 = 2.4f, rotSecondsPer180 = 3.4f, rotPeakDegPerSec = 55f;
        public float netSmooth = 0.2f, netRelease = 1.4f;

        [Header("Regular mode K profile (CameraModeK_3_15)")]
        public float targetWarningSeconds = 1.15f, needSpanSeconds = 0.4f, mReach = 22f;
        [Range(0.5f, 1f)] public float shortLegShare = 0.85f;
        public float kLookAheadSeconds = 1.6f, needRiseSeconds = 0.9f, needFallSeconds = 2.2f;
        public float kShortLegCubes = 18f, kLongLegCubes = 27f;
        [Range(0f, 0.15f)] public float runnerBoxExtra = 0.07f;

        // ------------------------------------------------------------------ links
        CurveCamera rig;
        CurveRunner runner;
        CurveTrack track;
        Camera cam;

        /// <summary>Diagnostics: bends framed (weight over a half), zoom asked for, the hand-over weight (1 = this camera).</summary>
        public int CornersFramed { get; private set; }
        public float ZoomNeed { get; private set; }
        public float Weight => weight;
        public float Ortho => ortho;
        public bool NetActive => emergencyActive;
        public bool Turning => rRotating;

        // ------------------------------------------------------------------ state
        bool seeded;
        float rlS, rlSpeed, rlSpeedVel, rlS01, rlLeadDist, rlLeadDistVel;
        float yaw, rYawFrom, rYawTo, rRotU, rRotDur;
        bool rRotating;
        float rBudgetShare = 1f, rZoomRateAllowed = 99f;
        Vector3 mRight, mUp, mFwd, focus;
        Vector3 rSlide, rSlideVel, emOff, emVel;
        bool emergencyActive;
        float ortho, rzTarget, rzVel, rzLastWiden;
        float kNeed, kNeedVel;
        Vector3 rPrevFocus; float rPrevYaw, rPrevOrtho, rFlowPos, rRadius = 4f; bool rHavePrev; Vector3 rFocusVel;
        float fL, fR, fB, fT, fHud, fThumbY, fThumbL, fThumbR;
        float weight = 1f;
        float lastS = float.MinValue;

        // this frame's route ahead (arc from the rail point, 1 u apart) and the bends on it
        readonly List<Vector3> routePts = new List<Vector3>(96);
        readonly List<float> routeArcs = new List<float>(96);
        struct Bend { public float arcIn, arcMid, arcOut, arcPeek; public Vector3 pIn, pMid, pPeek; public bool flat; }
        readonly List<Bend> bends = new List<Bend>(8);
        float visEnd;

        // centre-line history behind the runner. The Gaussian rail reaches ~2 sigma (up to ~50 u at speed) behind the
        // runner, past the 24 u the track keeps (CurveTrack.behindDistance). Clamping those samples to the oldest kept
        // piece made the whole rail jump forward in one frame each time a piece was culled - about twice a leg, right
        // where the player switches sides (12-12, user: "camera shakes when switching sides"; trace: 10 px one-frame kicks).
        // Every whole s the rail passes is recorded while its piece still exists; older samples read the record.
        const int HistN = 256;
        readonly Vector3[] hist = new Vector3[HistN];
        int histLo = int.MaxValue, histHi = int.MinValue;

        static readonly int RevealId = Shader.PropertyToID("_CurveReveal");
        static readonly float[] RailW = BuildRailWeights();
        static float[] BuildRailWeights()
        {
            var w = new float[33];
            float sum = 0f;
            for (int k = -16; k <= 16; k++) { w[k + 16] = Mathf.Exp(-0.5f * (k / 8f) * (k / 8f)); sum += w[k + 16]; }
            for (int i = 0; i < 33; i++) w[i] /= sum;
            return w;
        }

        void Awake()
        {
            rig = GetComponent<CurveCamera>();
        }

        bool Linked()
        {
            if (rig == null) rig = GetComponent<CurveCamera>();
            if (rig == null) return false;
            runner = rig.runner; track = rig.track; cam = rig.cam;
            return runner != null && track != null && cam != null && track.pieces.Count > 0;
        }

        // ------------------------------------------------------------------ frame
        void LateUpdate()
        {
            if (!Linked()) return;
            if (!Use)
            {
#if UNITY_EDITOR
                // backup camera drives: measure it the same way (editor only)
                rlS = runner.S; rlSpeed = runner.Speed; rlS01 = SpeedFraction(rlSpeed); weight = 0f;
                FrameLimits();
                BuildRoute(false);
                Measure(false);
#endif
                return;
            }
            float dt = rig.unscaled ? Time.unscaledDeltaTime : Time.deltaTime;

            // a new run (track rebuilt, runner back at the start) or the first frame: start over at the runner
            // (s only grows during a run; ResetRunner puts it back at the start)
            bool restart = !seeded || runner.S < lastS - 1f;
            lastS = runner.S;
            if (restart) { ClearHistory(); rlS = runner.S; }
            RecordHistory();
            if (restart) Seed();

            // the backup camera's pose this frame (it ran just before this, shake included)
            Vector3 bPos = transform.position;
            Quaternion bRot = transform.rotation;
            float bOrtho = cam.orthographicSize;
            Vector3 jitter = bPos - rig.Focus;
            if (jitter.sqrMagnitude > 4f) jitter = Vector3.zero;

            // the finale (cage approach, spiral lap) is the backup camera's: CurveGame drives its overrides
            bool finale = rig.overrideBlend > 0.001f || rig.overrideSizeBlend > 0f || rig.unscaled
                          || (track.FinaleLaid && runner.S > track.FinaleS0 - Mathf.Max(8f, runner.Speed * 1f));
            weight = restart ? (finale ? 0f : 1f)
                   : Mathf.MoveTowards(weight, finale ? 0f : 1f, Time.unscaledDeltaTime / Mathf.Max(0.05f, handoverSeconds));

            bool follow = runner.Alive || Time.time - runner.DeadTime < holdAfterDeath;
            if (follow && dt > 0f) Tick(dt);

            float w = Mathf.SmoothStep(0f, 1f, weight);
            Vector3 myPos = focus + emOff + jitter;
            Quaternion myRot = Quaternion.Euler(pitch, yaw, 0f);
            float myOrtho = Mathf.Clamp(ortho, zoomFloor * closer, absoluteZoomCap * closer);
            if (w >= 0.999f)
            {
                transform.SetPositionAndRotation(myPos, myRot);
                cam.orthographicSize = myOrtho;
            }
            else if (w > 0.001f)
            {
                transform.SetPositionAndRotation(Vector3.Lerp(bPos, myPos, w), Quaternion.Slerp(bRot, myRot, w));
                cam.orthographicSize = Mathf.Lerp(bOrtho, myOrtho, w);
            }
            else
            {
                // the backup drives: keep this rail in step at the runner so a hand-back is calm
                yaw = rig.Yaw; rRotating = false;
                focus = bPos - jitter - emOff;
                ortho = rzTarget = Mathf.Clamp(bOrtho, zoomFloor * closer, absoluteZoomCap * closer);
            }
#if UNITY_EDITOR
            Measure(true);
#endif
        }

#if UNITY_EDITOR
        // ------------------------------------------------------------------ editor measurement (logged when the scene closes)
        int msFrames;
        double msOrtho, msBends, msTrack, msRunY, msMove, msYawRate;
        float msOrthoMin = 999f, msOrthoMax, msMovePeak, msYawPeak, msRunYMin = 9f, msRunYMax = -9f;
        int msTwoPlus, msNet;
        Vector3 msPrevPos; float msPrevYaw; bool msHavePrev;

        void Measure(bool regular)
        {
            if (!runner.Alive || Time.deltaTime <= 0f || (regular && weight < 0.999f) || routePts.Count < 2) { msHavePrev = false; return; }
            Transform ct = cam.transform;
            float o = cam.orthographicSize;
            // bends drawn (inside the reveal) whose middle is on screen, and the share of the drawn track ahead on screen
            int on = 0;
            for (int k = 0; k < bends.Count; k++)
            {
                if (bends[k].arcMid > visEnd) break;
                Vector3 vp = cam.WorldToViewportPoint(bends[k].pMid);
                if (vp.x > 0.02f && vp.x < 0.98f && vp.y > 0.02f && vp.y < 0.9f) on++;
            }
            int inside = 0, total = 0;
            for (int i = 0; i < routePts.Count; i++)
            {
                if (routeArcs[i] > visEnd) break;
                total++;
                Vector3 vp = cam.WorldToViewportPoint(routePts[i]);
                if (vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 0.94f) inside++;
            }
            float ry = cam.WorldToViewportPoint(runner.transform.position).y;
            msFrames++;
            msOrtho += o; msOrthoMin = Mathf.Min(msOrthoMin, o); msOrthoMax = Mathf.Max(msOrthoMax, o);
            msBends += on; if (on >= 2) msTwoPlus++;
            msTrack += total > 0 ? inside / (float)total : 0f;
            msRunY += ry; msRunYMin = Mathf.Min(msRunYMin, ry); msRunYMax = Mathf.Max(msRunYMax, ry);
            if (regular && emergencyActive) msNet++;
            float yawNow = transform.eulerAngles.y;
            if (msHavePrev)
            {
                // screen-plane camera speed in half-screens per second, and yaw rate
                Vector3 d = Vector3.ProjectOnPlane(transform.position - msPrevPos, ct.forward);
                float move = d.magnitude / Mathf.Max(0.01f, o) / Time.deltaTime;
                float yr = Mathf.Abs(Mathf.DeltaAngle(msPrevYaw, yawNow)) / Time.deltaTime;
                msMove += move; msMovePeak = Mathf.Max(msMovePeak, move);
                msYawRate += yr; msYawPeak = Mathf.Max(msYawPeak, yr);
            }
            msPrevPos = transform.position; msPrevYaw = yawNow; msHavePrev = true;
        }

        void OnDestroy()
        {
            if (msFrames < 30) return;
            float n = msFrames;
            Debug.Log($"[CurveCam] {(Use ? "REGULAR x" + closer.ToString("F2") : "BACKUP")} scene {gameObject.scene.name}: frames {msFrames}, ortho mean {msOrtho / n:F1} (min {msOrthoMin:F1} max {msOrthoMax:F1}), " +
                      $"drawn bends on screen mean {msBends / n:F2} (2+: {100f * msTwoPlus / n:F0}%), drawn track ahead on screen {100f * msTrack / n:F0}%, " +
                      $"runner screen y mean {msRunY / n:F2} ({msRunYMin:F2}..{msRunYMax:F2}), pan {msMove / n:F2} half-screens/s (peak {msMovePeak:F1}), " +
                      $"yaw {msYawRate / n:F1} deg/s (peak {msYawPeak:F0}), net {100f * msNet / n:F0}%");
        }
#endif

        void Seed()
        {
            seeded = true;
            BuildRoute(true);
            rlS = runner.S; rlSpeed = runner.Speed; rlSpeedVel = 0f;
            rlS01 = SpeedFraction(rlSpeed);
            yaw = DesiredYaw(yaw);
            rRotating = false; rBudgetShare = 1f; rZoomRateAllowed = 99f;
            Basis(yaw);
            ortho = rzTarget = zoomFloor * closer; rzVel = 0f; rzLastWiden = Time.time;
            kNeed = kNeedVel = 0f;
            rSlide = rSlideVel = emOff = emVel = Vector3.zero;
            emergencyActive = false;
            rHavePrev = false; rFocusVel = Vector3.zero;
            float hw = ortho * Aspect();
            float maxDist = Mathf.Max(0.5f, leadMax * hw / 0.7071f);
            float want = railLeadD * rlSpeed + leadRoom * hw / 0.7071f;
            rlLeadDist = maxDist * Tanh(want / maxDist); rlLeadDistVel = 0f;
            FrameLimits();
            BuildRoute(false);
            focus = RunnerSafetyClamp(RailPointAt(rlLeadDist));
            // settle the slide and the zoom at once (a run starts on its ready card: no glide from the last run's shot)
            for (int i = 0; i < 40; i++) Tick(0.05f, true);
            rHavePrev = false; rFocusVel = Vector3.zero; rFlowPos = 0f; rBudgetShare = 1f;
            rzLastWiden = Time.time;
        }

        // ------------------------------------------------------------------ the regular mode M / K tick
        void Tick(float dt, bool settle = false)
        {
            FrameLimits();
            RailUpdate(dt);
            BuildRoute(false);

            // ---- K: how much the long-leg help is needed (warning time on long straights) ----
            float raw = KNeedNow();
            kNeed = Mathf.SmoothDamp(kNeed, raw, ref kNeedVel, Mathf.Max(0.05f, raw > kNeed ? needRiseSeconds : needFallSeconds), float.MaxValue, dt);
            float ramp = Mathf.SmoothStep(0f, 1f, kNeed);
            float safeX = runnerSafeX + ramp * runnerBoxExtra;
            float shortLeg = Mathf.Lerp(shortLegCubes, Mathf.Min(shortLegCubes, kShortLegCubes), ramp);
            float longLeg = Mathf.Max(shortLeg + 1f, Mathf.Lerp(longLegCubes, Mathf.Min(longLegCubes, kLongLegCubes), ramp));

            // ---- yaw: a planned turn toward the track's overall direction ----
            float desired = DesiredYaw(yaw);
            if (settle) { yaw = desired; rRotating = false; }
            RailBudget(dt, rRotating ? PlannedYawRate() : (Mathf.Abs(Mathf.DeltaAngle(yaw, desired)) > 1f ? 45f : 0f));
            RotationTick(dt, desired);
            Basis(yaw);

            // ---- focus: D's rail lead (M's room), D's soft slide ----
            float o = ortho, hw = o * Aspect();
            const float isoScreenX = 0.7071f;
            float maxDist = Mathf.Max(0.5f, leadMax * hw / isoScreenX);
            float want = railLeadD * rlSpeed + leadRoom * hw / isoScreenX;
            want = maxDist * Tanh(want / maxDist);
            rlLeadDist = Mathf.SmoothDamp(rlLeadDist, want, ref rlLeadDistVel, Mathf.Max(0.05f, leadRoomSmooth * 1.5f), float.MaxValue, dt);
            Vector3 target = SoftSlide(RailPointAt(rlLeadDist), dt, 0.7f, safeX);
            focus = RunnerSafetyClamp(target, safeX);

            // ---- zoom: M's preview ----
            PreviewZoom(dt, focus + emOff, shortLeg, longLeg);

            // ---- net, flow ----
            RailNet(dt, safeX);
            MeasureFlow(dt);
        }

        float SpeedFraction(float v) => Mathf.Clamp01((v - speedLow) / Mathf.Max(0.01f, speedHigh - speedLow));

        void RailUpdate(float dt)
        {
            float v = runner.Speed;
            rlSpeed = Mathf.SmoothDamp(rlSpeed, v, ref rlSpeedVel, Mathf.Max(0.05f, railSpeedSmooth), float.MaxValue, dt);
            rlS01 = SpeedFraction(rlSpeed);
            // the runner's s on the curve track is exact: never backwards (as the regular rail)
            rlS = Mathf.Max(rlS, runner.S);
        }

        float Aspect() => cam != null ? cam.aspect : 0.5f;

        void Basis(float y)
        {
            Quaternion q = Quaternion.Euler(pitch, y, 0f);
            mRight = q * Vector3.right; mUp = q * Vector3.up; mFwd = q * Vector3.forward;
        }

        void FrameLimits()
        {
            float x0 = 0f, x1 = 1f, y0 = 0f, y1 = 1f;
            if (Screen.width > 0 && Screen.height > 0)
            {
                Rect sa = Screen.safeArea;
                x0 = Mathf.Clamp01(sa.xMin / Screen.width); x1 = Mathf.Clamp01(sa.xMax / Screen.width);
                y0 = Mathf.Clamp01(sa.yMin / Screen.height); y1 = Mathf.Clamp01(sa.yMax / Screen.height);
                if (x1 - x0 < 0.2f || y1 - y0 < 0.2f) { x0 = 0f; x1 = 1f; y0 = 0f; y1 = 1f; }
            }
            fL = 2f * x0 - 1f; fR = 2f * x1 - 1f; fB = 2f * y0 - 1f; fT = 2f * y1 - 1f;
            fHud = fT - 2f * hudTopReserve;
            fThumbY = fB + 2f * thumbZoneHeight * (y1 - y0);
            fThumbL = fL + 2f * thumbZoneWidth * (x1 - x0);
            fThumbR = fR - 2f * thumbZoneWidth * (x1 - x0);
        }

        // ------------------------------------------------------------------ the curve track as the regular "route"
        Vector3 Centre(float s)
        {
            float lo = track.pieces[0].s0, hi = track.EndS;
            if (s < lo && histHi >= histLo)
            {
                // behind the kept track: the recorded centre line (constant before the oldest record, as before the run)
                float h = Mathf.Clamp(s, histLo, histHi);
                int i = Mathf.Min(Mathf.FloorToInt(h), histHi - 1);
                if (i < histLo) return hist[histLo & (HistN - 1)];
                return Vector3.Lerp(hist[i & (HistN - 1)], hist[(i + 1) & (HistN - 1)], h - i);
            }
            track.Eval(Mathf.Clamp(s, lo, Mathf.Max(lo, hi)), out Vector3 p, out _);
            return p;
        }

        void ClearHistory() { histLo = int.MaxValue; histHi = int.MinValue; }

        /// <summary>Records the centre line at every whole s up to the runner while its piece is still kept.</summary>
        void RecordHistory()
        {
            float lo = track.pieces[0].s0, hi = track.EndS;
            int from = Mathf.CeilToInt(lo);
            int to = Mathf.FloorToInt(Mathf.Min(Mathf.Max(rlS, runner.S), hi));
            if (histHi >= histLo) from = Mathf.Max(from, histHi + 1);
            if (to - from >= HistN) from = to - HistN + 1;
            for (int i = from; i <= to; i++)
            {
                track.Eval(i, out Vector3 p, out _);
                if (histHi < histLo || i != histHi + 1) histLo = i;   // first record, or a gap (new run): start over
                hist[i & (HistN - 1)] = p;
                histHi = i;
            }
            if (histHi >= histLo) histLo = Mathf.Max(histLo, histHi - HistN + 1);
        }

        /// <summary>The drawn track ahead (to the reveal) as 1 u samples, and the bends on it (in, middle, peek after).</summary>
        void BuildRoute(bool seedOnly)
        {
            float s0 = seedOnly ? runner.S : rlS;
            Vector4 rv = Shader.GetGlobalVector(RevealId);
            visEnd = rv.x > 0.5f ? rv.x + Mathf.Max(0f, rv.y) * visibleFadeShare : 1e4f;
            float maxArc = Mathf.Min(visEnd, Mathf.Max(40f, rlSpeed * (cornerFullSeconds.Evaluate(rlS01) + cornerJoinSeconds) + peekCubes));
            maxArc = Mathf.Min(maxArc, Mathf.Max(1f, track.EndS - s0));
            routePts.Clear(); routeArcs.Clear();
            int n = Mathf.Clamp(Mathf.CeilToInt(maxArc), 1, 200);
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Min(i, maxArc);
                routeArcs.Add(a);
                routePts.Add(Centre(s0 + a));
            }

            bends.Clear();
            var legs = track.legs;
            for (int i = 0; i < legs.Count && bends.Count < 4; i++)
            {
                Leg L = legs[i];
                if (L == null || L.bend == null) continue;
                Piece b = L.bend;
                float mid = b.s0 + b.length * 0.5f;
                if (mid <= s0) continue;
                if (mid - s0 > maxArc + 0.01f) break;
                float nextIn = i + 1 < legs.Count && legs[i + 1].bend != null ? legs[i + 1].bend.s0 : float.MaxValue;
                float peek = Mathf.Min(b.S1 + Mathf.Max(0f, peekCubes), nextIn, s0 + visEnd);
                bends.Add(new Bend
                {
                    arcIn = Mathf.Max(0f, b.s0 - s0), arcMid = mid - s0, arcOut = b.S1 - s0, arcPeek = Mathf.Max(mid, peek) - s0,
                    pIn = Centre(Mathf.Max(s0, b.s0)), pMid = Centre(mid), pPeek = Centre(Mathf.Max(mid, peek)),
                    flat = b.dir == BendDir.Left || b.dir == BendDir.Right,
                });
            }
        }

        Vector3 RoutePointAt(float arc)
        {
            int n = routePts.Count;
            if (n == 0) return runner.transform.position;
            float a = Mathf.Clamp(arc, 0f, routeArcs[n - 1]);
            int i = Mathf.Min(Mathf.FloorToInt(a), n - 2);
            if (i < 0) return routePts[0];
            float span = routeArcs[i + 1] - routeArcs[i];
            return Vector3.Lerp(routePts[i], routePts[i + 1], span > 1e-4f ? (a - routeArcs[i]) / span : 0f);
        }

        /// <summary>Gaussian-smoothed centre-line point leadDist units of track ahead of the runner (the regular rail).</summary>
        Vector3 RailPointAt(float leadDist)
        {
            float sig = Mathf.Max(0.5f, railSigmaSeconds.Evaluate(rlS01) * rlSpeed);
            float c = rlS + leadDist;
            Vector3 sum = Vector3.zero;
            for (int k = -16; k <= 16; k++) sum += Centre(c + k * sig * 0.125f) * RailW[k + 16];
            return sum;
        }

        Vector3 RailRunnerSmooth(float sigma)
        {
            sigma = Mathf.Max(0.25f, sigma);
            Vector3 sum = Vector3.zero;
            for (int k = -16; k <= 16; k++) sum += Centre(rlS + k * sigma * 0.125f) * RailW[k + 16];
            return sum;
        }

        Vector3 RailRunnerPoint() => Centre(rlS);

        static float Tanh(float x) { float e = Mathf.Exp(-2f * Mathf.Abs(x)); float t = (1f - e) / (1f + e); return x < 0f ? -t : t; }

        // ------------------------------------------------------------------ yaw (regular: a zone's yaw, planned SmoothStep turns)
        float DesiredYaw(float keep)
        {
            Vector3 t = track.TrendAt(rlS + Mathf.Max(4f, rlSpeed) * turnLeadSeconds);
            t.y = 0f;
            return t.sqrMagnitude > 1e-4f ? Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg : keep;
        }

        float RotationSeconds(float deg)
        {
            float q = deg / 90f;
            float t = q <= 1.01f ? rotSecondsPer90 : Mathf.Lerp(rotSecondsPer90, rotSecondsPer180, Mathf.Clamp01(q - 1f));
            return Mathf.Max(t, 1.5f * deg / Mathf.Max(1f, rotPeakDegPerSec), 0.3f);
        }

        static float SmoothStepRate(float deg, float dur, float u) => 6f * u * (1f - u) * deg / Mathf.Max(0.05f, dur);
        float PlannedYawRate() => rRotating ? SmoothStepRate(Mathf.Abs(Mathf.DeltaAngle(rYawFrom, rYawTo)), rRotDur, rRotU) : 0f;

        void RotationTick(float dt, float desiredYaw)
        {
            if (!rRotating && Mathf.Abs(Mathf.DeltaAngle(yaw, desiredYaw)) > 1f)
            {
                rRotating = true;
                rYawFrom = yaw; rYawTo = desiredYaw; rRotU = 0f;
                rRotDur = RotationSeconds(Mathf.Abs(Mathf.DeltaAngle(rYawFrom, rYawTo)));
            }
            if (!rRotating) return;
            rRotU = Mathf.Clamp01(rRotU + dt / rRotDur * rBudgetShare);
            yaw = Mathf.LerpAngle(rYawFrom, rYawTo, Mathf.SmoothStep(0f, 1f, rRotU));
            if (rRotU >= 1f) { yaw = rYawTo; rRotating = false; }
        }

        // motion budget: position first, then rotation (stretched, never below rotMinBudgetShare), then zoom
        void RailBudget(float dt, float plannedYawRate)
        {
            float o = Mathf.Max(1f, ortho);
            float remaining = flowMax - rFlowPos;
            float rotFlow = 100f * plannedYawRate * Mathf.Deg2Rad * rRadius / (2f * o);
            float zoomFlow = Mathf.Max(0f, remaining - rotFlow);
            rZoomRateAllowed = Mathf.Max(0.3f, zoomFlow * o / 100f);
            float share = rotFlow > 1e-3f ? Mathf.Clamp(remaining / rotFlow, rotMinBudgetShare, 1f) : 1f;
            rBudgetShare = Mathf.MoveTowards(rBudgetShare, share, dt * 2f);
        }

        // ------------------------------------------------------------------ K: long-leg need
        float KNeedNow()
        {
            float v = Mathf.Max(4f, rlSpeed), reach = Mathf.Max(4f, mReach), shortLen = reach * shortLegShare;
            float need = 0f, before = 0f;
            var legs = track.legs;
            int hop = 0;
            for (int i = 0; i < legs.Count && hop < 6; i++)
            {
                Leg L = legs[i];
                if (L == null || L.bend == null || L.straight == null) continue;
                float cornerS = L.bend.s0 + L.bend.length * 0.5f;
                if (cornerS <= rlS) continue;
                if (L.finale) break;
                hop++;
                float runLen = L.straight.length + L.bend.length * 0.5f;   // a leg's run to its bend
                float toEnd = before <= 0f ? cornerS - rlS : runLen;
                bool flat = L.bend.dir == BendDir.Left || L.bend.dir == BendDir.Right;
                if (flat && runLen > shortLen)
                {
                    float vLeg = Mathf.Max(v, L.speed > 0f ? L.speed : v);
                    float warn = Mathf.Min(runLen, reach) / vLeg;
                    float n = Mathf.Clamp01((targetWarningSeconds - warn) / Mathf.Max(0.05f, needSpanSeconds))
                            * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shortLen, reach, runLen));
                    float w = before <= 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reach * 0.75f, reach, toEnd))
                                           : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(kLookAheadSeconds, 0.3f, before / v));
                    need = Mathf.Max(need, n * w);
                }
                if (before / v > kLookAheadSeconds) break;
                before = before <= 0f ? toEnd : before + runLen;
            }
            return need;
        }

        // ------------------------------------------------------------------ framing helpers (regular Motion.cs)
        void Accum(Vector3 d, float pad, ref float minX, ref float maxX, ref float minY, ref float maxY)
        {
            float x = Vector3.Dot(d, mRight), y = Vector3.Dot(d, mUp);
            minX = Mathf.Min(minX, x - pad); maxX = Mathf.Max(maxX, x + pad);
            minY = Mathf.Min(minY, y - pad); maxY = Mathf.Max(maxY, y + pad);
        }

        // the shift that brings [min, max] inside [lo, hi] (centred if it cannot fit) - regular Modes.cs, as is
        static float ShiftRange(float min, float max, float lo, float hi)
        {
            if (max - min >= hi - lo) return (min + max) * 0.5f - (lo + hi) * 0.5f;
            if (max > hi) return max - hi;
            if (min < lo) return min - lo;
            return 0f;
        }

        // D's soft slide: the runner and the imminent bend eased inside softFrameLimit, under the HUD; the runner keeps its box
        Vector3 SoftSlide(Vector3 f, float dt, float smooth, float safeX)
        {
            float hh = ortho, hw = ortho * Aspect();
            float soft = softFrameLimit, pad = mustSeePadding;
            float xr = (soft - (1f - fR)) * hw, xl = -(soft - (1f + fL)) * hw;
            float yt = Mathf.Min(soft - (1f - fT), fHud) * hh, yb = -(soft - (1f + fB)) * hh;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            Vector3 run = RailRunnerPoint();
            Accum(run - f, pad, ref minX, ref maxX, ref minY, ref maxY);
            float sx = ShiftRange(minX, maxX, xl, xr), sy = ShiftRange(minY, maxY, yb, yt);
            if (bends.Count > 0)
            {
                float arc = bends[0].arcMid, v = Mathf.Max(4f, rlSpeed);
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(v * 2.5f, v * 1.5f, arc));
                Vector3 c1 = bends[0].pMid, dc = c1 - run;
                if (w > 0f && Mathf.Abs(Vector3.Dot(dc, mRight)) + 2f * pad <= xr - xl && Mathf.Abs(Vector3.Dot(dc, mUp)) + 2f * pad <= yt - yb)
                {
                    Accum(c1 - f, pad, ref minX, ref maxX, ref minY, ref maxY);
                    sx = Mathf.Lerp(sx, ShiftRange(minX, maxX, xl, xr), w);
                    sy = Mathf.Lerp(sy, ShiftRange(minY, maxY, yb, yt), w);
                }
            }
            Vector3 dr = run - f;
            float rx = Vector3.Dot(dr, mRight), ry = Vector3.Dot(dr, mUp);
            float sfx = (safeX - 0.05f) * hw;
            float sfLo = Mathf.Max(runnerSafeYMin + 0.05f, fThumbY + 0.04f) * hh, sfHi = (Mathf.Min(runnerSafeYMax, fHud) - 0.05f) * hh;
            sx = Mathf.Clamp(sx, rx - sfx, rx + sfx);
            if (sfLo < sfHi) sy = Mathf.Clamp(sy, ry - sfHi, ry - sfLo);
            rSlide = Vector3.SmoothDamp(rSlide, mRight * sx + mUp * sy, ref rSlideVel, Mathf.Max(0.05f, smooth), float.MaxValue, dt);
            return f + rSlide;
        }

        const float KneeM = 0.025f;
        static float Knee(float over)
        {
            if (over <= 0f) return 0f;
            return over < 2f * KneeM ? over * over / (4f * KneeM) : over - KneeM;
        }

        Vector3 RunnerSafetyClamp(Vector3 f, float safeX = -1f)
        {
            if (safeX < 0f) safeX = runnerSafeX;
            float hh = ortho, hw = ortho * Aspect();
            Vector3 d = RailRunnerSmooth(0.3f * hw) - f;
            float x = Vector3.Dot(d, mRight) / hw, y = Vector3.Dot(d, mUp) / hh;
            float xMax = safeX - 2f * KneeM;
            float yHi = Mathf.Min(runnerSafeYMax, fHud) - 2f * KneeM;
            float yLo = Mathf.Max(runnerSafeYMin, fThumbY + 0.02f) + 2f * KneeM;
            float sx = x > 0f ? Knee(x - xMax) : -Knee(-x - xMax);
            float sy = yLo < yHi ? (y > yHi ? Knee(y - yHi) : -Knee(yLo - y)) : 0f;
            return f + mRight * (sx * hw) + mUp * (sy * hh);
        }

        // ------------------------------------------------------------------ M's preview zoom
        // weight of bend k: by TIME (as the regular corners), and only once it is drawn (the side quest's change)
        float CornerWeight(int k, float v)
        {
            float t = bends[k].arcMid / v;
            float full = cornerFullSeconds.Evaluate(rlS01);
            float byTime = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(full + Mathf.Max(0.1f, cornerJoinSeconds), full, t));
            float drawn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(visEnd, visEnd - Mathf.Max(0.5f, visibleJoin), bends[k].arcMid));
            return byTime * drawn;
        }

        float FitHalfHeight(Vector3 f, float lastArc, float thumbLastArc, float soft, float aspect, Vector3 extra, bool hasExtra)
        {
            float xr = soft - (1f - fR), xl = soft - (1f + fL);
            float yt = Mathf.Min(soft - (1f - fT), fHud), yb = soft - (1f + fB);
            float pad = mustSeePadding, H = 0f;
            int n = routePts.Count;
            for (int i = 0; i <= n; i++)
            {
                Vector3 p;
                float arc;
                if (i < n) { arc = routeArcs[i]; if (arc > lastArc + 1e-3f) continue; p = routePts[i]; }
                else if (hasExtra) { p = extra; arc = lastArc; }
                else break;
                Vector3 d = p - f;
                float x = Vector3.Dot(d, mRight), y = Vector3.Dot(d, mUp);
                float h = Mathf.Max((Mathf.Abs(x) + pad) / Mathf.Max(0.01f, aspect * (x >= 0f ? xr : xl)),
                                    y >= 0f ? (y + pad) / Mathf.Max(0.01f, yt) : (pad - y) / Mathf.Max(0.01f, yb));
                if (arc <= thumbLastArc && y < 0f && fThumbY < 0f)
                {
                    float ty = (pad - y) / -fThumbY;
                    float tx = x >= 0f ? (x + pad) / Mathf.Max(0.01f, aspect * fThumbR) : (pad - x) / Mathf.Max(0.01f, aspect * -fThumbL);
                    if (fThumbR <= 0f || fThumbL >= 0f) tx = float.MaxValue;
                    h = Mathf.Max(h, Mathf.Min(ty, tx));
                }
                H = Mathf.Max(H, h);
            }
            return H;
        }

        void PreviewZoom(float dt, Vector3 f, float shortLeg, float longLeg)
        {
            float aspect = Aspect();
            float floor = zoomFloor * closer;
            // long legs (the runner's own or the next one) raise the cap a little (regular M; K lowers the thresholds by need)
            float legLen = 0f;
            int seen = 0;
            foreach (Leg L in track.legs)
            {
                if (L == null || L.bend == null || L.straight == null || L.bend.S1 <= rlS) continue;
                if (!L.finale) legLen = Mathf.Max(legLen, L.straight.length);
                if (++seen >= 2) break;
            }
            float extra = longLegExtraZoom * closer * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(shortLeg, longLeg, legLen));
            float cap = Mathf.Max(floor, Mathf.Min(zoomCap.Evaluate(rlS01) * closer + extra, absoluteZoomCap * closer));
            float req = floor;
            int framed = 0;
            if (routePts.Count > 1)
            {
                float v = Mathf.Max(4f, rlSpeed), soft = softFrameLimit;
                float thumbLast = bends.Count > 0 ? bends[0].arcMid : routeArcs[routeArcs.Count - 1];
                float look = Mathf.Min(v * lookAheadSeconds, visEnd);
                req = FitHalfHeight(f, look, thumbLast, soft, aspect, Vector3.zero, false);
                int nc = Mathf.Min(previewCorners, bends.Count);
                for (int k = 0; k < nc; k++)
                {
                    float w = CornerWeight(k, v);
                    if (w <= 0f) break;
                    // (as the regular PeekIndex: the route up to a few cubes into the leg after the bend)
                    float rk = Mathf.Min(cap, FitHalfHeight(f, bends[k].arcPeek, thumbLast, soft, aspect, bends[k].pPeek, true));
                    req = Mathf.Lerp(req, Mathf.Max(req, rk), w);
                    if (w > 0.5f) framed++;
                }
            }
            CornersFramed = framed;
            req = Mathf.Clamp(req, floor, cap);
            ZoomNeed = req;
            if (req > rzTarget) { rzTarget = req; rzLastWiden = Time.time; }
            else if (req < rzTarget * (1f - zoomHysteresis) && Time.time - rzLastWiden > zoomTightenDelay) rzTarget = req;
            rzTarget = Mathf.Clamp(rzTarget, floor, cap);
            float maxRate = rzTarget > ortho ? zoomWidenPerSecond : zoomTightenPerSecond;
            maxRate = Mathf.Max(0.05f, Mathf.Min(maxRate, rZoomRateAllowed));
            ortho = Mathf.SmoothDamp(ortho, rzTarget, ref rzVel, Mathf.Max(0.05f, zoomSmooth), maxRate, dt);
        }

        // ------------------------------------------------------------------ safety net (regular RailNet, M's softer smoothing)
        void RailNet(float dt, float safeX)
        {
            float aspect = Aspect();
            float hh = ortho, hw = ortho * aspect;
            float lim = railHardLimit, look = railNetLookAhead, pad = mustSeePadding;
            Vector3 f = focus + emOff;
            Vector3 vPred = Vector3.ProjectOnPlane(rFocusVel, mFwd);
            if (vPred.sqrMagnitude > Mathf.Pow(2f * rlSpeed + 20f, 2f)) vPred = Vector3.zero;
            Vector3 fPred = f + vPred * look;
            float xr = (lim - (1f - fR)) * hw, xl = -(lim - (1f + fL)) * hw;
            float yt = Mathf.Min(lim - (1f - fT), fHud) * hh, yb = -(lim - (1f + fB)) * hh;

            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            Vector3 runNow = RailRunnerPoint();
            Vector3 runAhead = RoutePointAt(Mathf.Max(0.5f, rlSpeed) * look);
            Accum(runNow - f, pad, ref minX, ref maxX, ref minY, ref maxY);
            Accum(runAhead - fPred, pad, ref minX, ref maxX, ref minY, ref maxY);
            if (bends.Count > 0 && bends[0].arcMid < Mathf.Max(8f, rlSpeed * 1.5f))
            {
                Vector3 c1 = bends[0].pMid, dc = c1 - runNow;
                float spanX = Mathf.Abs(Vector3.Dot(dc, mRight)) + 2f * pad, spanY = Mathf.Abs(Vector3.Dot(dc, mUp)) + 2f * pad;
                if (spanX <= xr - xl && spanY <= yt - yb) Accum(c1 - fPred, pad, ref minX, ref maxX, ref minY, ref maxY);
            }
            float sx = ShiftRange(minX, maxX, xl, xr);
            float sy = ShiftRange(minY, maxY, yb, yt);
            {
                Vector3 dr = runNow - f;
                float rx = Vector3.Dot(dr, mRight), ry = Vector3.Dot(dr, mUp);
                float sfx = (safeX - 0.03f) * hw;
                float sfLo = (runnerSafeYMin + 0.03f) * hh, sfHi = (Mathf.Min(runnerSafeYMax, fHud) - 0.03f) * hh;
                sx = Mathf.Clamp(sx, Mathf.Min(0f, rx - sfx), Mathf.Max(0f, rx + sfx));
                sy = Mathf.Clamp(sy, Mathf.Min(0f, ry - sfHi), Mathf.Max(0f, ry - sfLo));
            }
            float engage = emergencyActive ? 0.01f : 0.25f;
            bool need = Mathf.Abs(sx) > engage || Mathf.Abs(sy) > engage;
            emergencyActive = need;
            if (need) emOff = Vector3.SmoothDamp(emOff, emOff + mRight * sx + mUp * sy, ref emVel, Mathf.Max(0.02f, netSmooth), float.MaxValue, dt);
            else emOff = Vector3.SmoothDamp(emOff, Vector3.zero, ref emVel, Mathf.Max(0.05f, netRelease), float.MaxValue, dt);
        }

        void MeasureFlow(float dt)
        {
            Vector3 f = focus + emOff;
            float o = Mathf.Max(1f, ortho);
            rRadius = Mathf.Max(4f, Vector3.ProjectOnPlane(RailRunnerPoint() - f, mFwd).magnitude);   // the beam, not the rolling body
            if (rHavePrev && dt > 0f && (f - rPrevFocus).sqrMagnitude < 100f)
            {
                rFocusVel = (f - rPrevFocus) / dt;
                rFlowPos = 100f * Vector3.ProjectOnPlane(rFocusVel, mFwd).magnitude / (2f * o);
            }
            else { rFocusVel = Vector3.zero; rFlowPos = 0f; }
            rPrevFocus = f; rPrevYaw = yaw; rPrevOrtho = o; rHavePrev = true;
        }
    }
}
