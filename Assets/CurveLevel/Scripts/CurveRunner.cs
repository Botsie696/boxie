using System;
using System.Collections.Generic;
using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// Curve level runner. Same controls as 3.16: a tap rolls it 90 degrees round the beam onto the next face (RIGHT =
    /// clockwise seen from behind the runner, LEFT = anticlockwise, never re-mapped), two quick taps reach the opposite face.
    /// The rule: through a bend it must ride the INSIDE face (the one with the arrow). On any other face it keeps its
    /// momentum, the beam curves away under it and it flies off. A curved obstacle on its face stops it dead.
    /// No physics: CurveGame calls <see cref="Tick"/> once a frame.
    /// </summary>
    [DisallowMultipleComponent]
    public class CurveRunner : MonoBehaviour
    {
        public CurveTrack track;
        public CurveShards shards;

        [Header("Body")]
        public Transform body;
        public MeshRenderer bodyRenderer;
        public Transform eyeRoot;
        public Transform pupil;
        public TrailRenderer trail;
        [Tooltip("Height of the body's centre above the face it rides.")]
        public float hover = 0.36f;
        [Tooltip("A worn shop character's size against the beam, in its own 1-unit-cube units: 1 = the regular levels' ratio (the " +
                 "runner cube is exactly as wide as a leg).")]
        public float wornScale = 1f;
        [Tooltip("The built-in Totem's size against the beam: 1 = the regular levels' Totem (a 1-unit cube exactly as wide as a leg). " +
                 "The scenes were built with a 0.7 body; Awake applies this and lifts the body so it still stands on the face.")]
        public float totemScale = 1f;
        [Tooltip("Every runner (the Totem and worn characters) is drawn this share of the beam wide. 1 = exactly the beam; on a " +
                 "curve the runner often rides the face turned to the camera and sticks straight out at it, so a full-width cube " +
                 "reads bigger than the beam. 0.9 keeps the beam's edges just showing round it, as the regular levels' cube " +
                 "reads on its leg (user 12-12).")]
        public float beamFit = 0.9f;
        Transform builtInEye;

        [Header("Feel")]
        public float rollSeconds = 0.13f;
        [Tooltip("A roll with another tap already waiting (a double tap) runs this fast.")]
        public float chainedRollSeconds = 0.085f;
        public int maxQueued = 5;
        [Tooltip("Off = as 3.16 (cameraRelativeControls off): RIGHT always rolls the runner clockwise seen from behind it, LEFT anticlockwise, whatever the camera does. On = left/right re-read from the screen at each leg.")]
        public bool screenRelativeControls = false;
        [Tooltip("Checks run at least this often along the track (units), whatever the frame rate.")]
        public float maxStepUnits = 0.2f;
        [Tooltip("Same side tapped twice within this = one 180 flip straight to the opposite face (3.16 doubleTapWindow).")]
        public float doubleTapWindow = 0.22f;
        public float flipSeconds = 0.17f;
        public float hitHalfLength = 0.3f;
        public string DeathDetail { get; private set; } = "";
        public float coinReach = 0.8f;

        [Header("Testing")]
        [Tooltip("Editor bot: rolls to every bend's inside face by itself.")]
        public bool autoPlay;
        [Tooltip("Editor: nothing kills the runner.")]
        public bool godMode;

        public float S { get; private set; }
        public float Speed { get; set; }
        public int Face => face;
        public int LogicalFace => rolling ? (rollT >= 0.4f ? rollTo : rollFrom) : face;
        public bool Alive { get; private set; }
        public bool Flying { get; private set; }
        public float DeadTime { get; private set; }
        public string DeathCause { get; private set; } = "";

        public Action<string> Died;
        public Action<Coin> CoinTaken;
        public Action<Leg> LegCleared;
        public Action<int> Rolled;
        /// <summary>A roll (or a flip) has settled on its new face: the worn character's landing (squash, hair flick).</summary>
        public Action RollLanded;
        public Action<Pickup> PickupTaken;

        [Header("Rescue quest")]
        [Tooltip("Bot: >= 0 = ride this face whatever the arrows say (the finale lap on the sky face, with godMode).")]
        public int forceFace = -1;
        [Tooltip("Bot: also rolls onto every risky detour (letters, diamonds, coin runs) and back - tests their fair windows.")]
        public bool greedy;
        [Tooltip("Bot (tests): > 0 = plays like a human - waits this share of T_human after every new decision (landing on a leg, passing a station) before it rolls, and never pre-taps in a bend. 0 = instant.")]
        [System.NonSerialized] public float humanReact;
        int botLeg = -1;
        double botSince;
        /// <summary>Tests: where (S) the human bot's current decision began, and where its last roll started.</summary>
        [System.NonSerialized] public float BotDecisionS, BotRollS, BotWait, BotWaited;

        int face;
        bool rolling;
        int rollFrom, rollTo;
        float rollT, rollDur, phiFrom, phiTo;
        // run time, double and reset each run: a float that keeps counting loses whole milliseconds per step after a few hours
        double rollStartTime, clock;
        int rollRaw;
        bool flipping;
        readonly Queue<int> queue = new Queue<int>();
        readonly List<int> held = new List<int>();
        float heldUntil;
        int mapSign = 1, lockedLeg = -1;
        bool shattered;
        Vector3 flyVel, flyAxis;
        float flySpin;
        MaterialPropertyBlock block;
        int eyeFace = -1;
        float blinkAt, blinkStart = -1f;
        Vector3 pupilBase;

        static readonly int EyeFaceId = Shader.PropertyToID("_EyeFace");
        static readonly Vector3[] EyeFaces = { Vector3.forward, Vector3.right, Vector3.left, Vector3.up };

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (pupil != null) pupilBase = pupil.localPosition;
            blinkAt = Time.time + 2f;
            // As the regular levels (2026-12-12): the built-in Totem is a 1-unit cube as wide as the beam. The scenes were built
            // with a 0.7 body riding 0.36 above the face - 30% smaller than the Totem players see in every regular level.
            if (body != null && totemScale > 0f)
            {
                float ts = totemScale * Mathf.Clamp(beamFit, 0.5f, 1.2f);
                body.localScale = Vector3.one * ts;
                hover = 0.5f * ts + 0.01f;
            }
            builtInEye = eyeRoot;
        }

        public void ResetRunner(float startS)
        {
            S = startS;
            clock = 0.0;
            rollStartTime = -1.0;
            botLeg = -1;
            face = Faces.Top;
            rolling = false;
            flipping = false;
            queue.Clear();
            held.Clear();
            Alive = true;
            Flying = false;
            shattered = false;
            DeathCause = "";
            DeathDetail = "";
            lockedLeg = -1;
            mapSign = 1;
            if (body != null) body.gameObject.SetActive(true);
            UpdatePose();
            if (trail != null) { trail.Clear(); trail.emitting = true; }
        }

        // ------------------------------------------------------------------ input

        /// <summary>A screen tap: -1 left, +1 right.</summary>
        public void OnTap(int screenDir)
        {
            if (!Alive || screenDir == 0) return;
            Tap(screenDir * mapSign);
        }

        /// <summary>
        /// A player roll, with 3.16's pre-corner buffer: a tap made while the runner is on (or already rolling onto) the
        /// arrow face, from preBendBuffer seconds before the bend to its end, is for the NEXT leg - it is held and played the
        /// moment the bend ends, so lining up the next leg early never throws the runner off a curve it is riding right.
        /// </summary>
        public void Tap(int raw)
        {
            if (!Alive || raw == 0) return;
            raw = raw > 0 ? 1 : -1;
            if (held.Count > 0 && S < heldUntil) { held.Add(raw); return; }   // keeps the order of a held double tap
            Leg leg = track.LegAt(S);
            if (leg != null)
            {
                float from = leg.bend.s0 - track.difficulty.preBendBuffer * Mathf.Max(1f, Speed);
                if (S >= from && S < leg.bend.S1 && ResolvedFace == leg.Inner)
                {
                    held.Add(raw);
                    heldUntil = leg.bend.S1;
                    return;
                }
            }
            QueueRaw(raw);
        }

        /// <summary>A roll in the runner's own frame: +1 = top -> right -> bottom -> left.</summary>
        public void QueueRaw(int raw)
        {
            if (!Alive) return;
            raw = raw > 0 ? 1 : -1;
            // the same side again while the first roll still plays = ONE 180 flip straight to the opposite face (3.16
            // doubleTapFlip): the side face in between is never ridden, so an obstacle on it cannot catch a flip
            if (rolling && !flipping && queue.Count == 0 && raw == rollRaw && clock - rollStartTime <= doubleTapWindow)
            {
                float done = Mathf.Abs(Mathf.Lerp(phiFrom, phiTo, Smooth(rollT)) - phiFrom) / 180f;   // keep the pose: same angle
                rollTo = Faces.Wrap(rollFrom + 2 * raw);
                phiTo = phiFrom + raw * 180f;
                rollT = InverseSmooth(done);
                rollDur = flipSeconds;
                flipping = true;
                Rolled?.Invoke(raw);
                return;
            }
            if (queue.Count < maxQueued) queue.Enqueue(raw);
            if (rolling) rollDur = Mathf.Min(rollDur, chainedRollSeconds);
            else StartRoll(queue.Dequeue());
        }

        static float InverseSmooth(float y) => 0.5f - Mathf.Sin(Mathf.Asin(Mathf.Clamp(1f - 2f * y, -1f, 1f)) / 3f);

        void StartRoll(int raw)
        {
            rollFrom = face;
            rollTo = Faces.Wrap(face + raw);
            phiFrom = face * 90f;
            phiTo = phiFrom + raw * 90f;
            rollT = 0f;
            rollDur = queue.Count > 0 ? chainedRollSeconds : rollSeconds;
            rolling = true;
            flipping = false;
            rollRaw = raw;
            rollStartTime = clock;
            Rolled?.Invoke(raw);
        }

        // Left/right on screen -> which way round the beam. Measured once per leg from the leg's top face, so a
        // repeated "right" keeps rolling the same way round (as CubeRailRunner.ScreenRelativeDir).
        int ScreenMapSign()
        {
            Camera cam = Camera.main;
            if (cam == null) return 1;
            track.Eval(S, out _, out Quaternion rot);
            Transform ct = cam.transform;
            Vector3 swing = rot * Vector3.right, fwd = rot * Vector3.forward;
            var sw = new Vector2(Vector3.Dot(swing, ct.right), Vector3.Dot(swing, ct.up));
            if (Mathf.Abs(sw.x) > 0.3f * sw.magnitude) return sw.x >= 0f ? 1 : -1;
            var hd = new Vector2(Vector3.Dot(fwd, ct.right), Vector3.Dot(fwd, ct.up));
            var runnerRight = new Vector2(hd.y, -hd.x);
            return Vector2.Dot(sw, runnerRight) >= 0f ? 1 : -1;
        }

        // ------------------------------------------------------------------ the run

        /// <summary>running = false: stand at the start (ready screen).</summary>
        public void Tick(float dt, bool running)
        {
            if (!running) { UpdatePose(); return; }
            if (!Alive) { if (Flying) TickFly(dt); return; }

            // sub-steps: at top speed and a low frame rate one frame can cover more than a short bend's check window
            int n = Mathf.Clamp(Mathf.CeilToInt(Speed * dt / maxStepUnits), 1, 64);
            float h = dt / n;
            for (int i = 0; i < n && Alive; i++) Step(h);
            if (Alive) UpdatePose();
        }

        void Step(float dt)
        {
            S += Speed * dt;
            clock += dt;
            Piece p = track.PieceAt(S);
            if (p == null) return;
            if (!p.isBend && p.leg != lockedLeg) { lockedLeg = p.leg; mapSign = screenRelativeControls ? ScreenMapSign() : 1; }

            // taps held through a bend play the moment it ends, for the new leg (3.16 preCornerBuffer)
            if (held.Count > 0 && S >= heldUntil)
            {
                foreach (int r in held) QueueRaw(r);
                held.Clear();
            }

            if (autoPlay) Bot(p);

            if (rolling)
            {
                rollT += dt / Mathf.Max(0.01f, rollDur);
                if (rollT >= 1f)
                {
                    rolling = false;
                    flipping = false;
                    face = rollTo;
                    RollLanded?.Invoke();
                    if (queue.Count > 0) StartRoll(queue.Dequeue());
                }
            }

            // the bend: only the inside face carries the runner round. A roll onto it that has started counts, and one
            // that starts up to the rescue time after the bend begins still makes it (3.16 close call).
            if (p.isBend && !godMode)
            {
                float rescue = Mathf.Max(0.15f, track.difficulty.Rescue * Speed);
                if (S - p.s0 > rescue && !OnFace(p.inner)) { FlyOff(); return; }
            }

            // obstacles (sorted by start). Rolling away from one counts once a quarter of the roll is done.
            if (!godMode)
            {
                int hf = rolling ? (rollT >= 0.25f ? rollTo : rollFrom) : face;
                foreach (Hazard hz in track.hazards)
                {
                    if (hz.s0 > S + hitHalfLength) break;
                    if (hz.face == hf && S + hitHalfLength > hz.s0 && S - hitHalfLength < hz.s1)
                    {
                        Piece hp = track.PieceAt(S);
                        DeathDetail = $"{(hz.station ? "barrier" : hz.blade ? "blade" : "fin")} face {hz.face} [{hz.s0:F1}..{hz.s1:F1}] runner face {face} rolling {rolling} ({rollFrom}->{rollTo} t {rollT:F2}) on {(hp != null && hp.isBend ? "bend" : "straight")} leg {hp?.leg}";
                        Crash(); return;
                    }
                }
            }

            // coins (sorted by distance)
            int logical = LogicalFace;
            foreach (Coin c in track.coins)
            {
                if (c.s > S + coinReach) break;
                if (c.taken || Mathf.Abs(c.s - S) > coinReach) continue;
                bool onIt = c.face == logical || (rolling && (rollTo == c.face || rollFrom == c.face));
                if (!onIt) continue;
                track.TakeCoinAt(c);
                CoinTaken?.Invoke(c);
            }

            // quest pickups: letters + diamonds (sorted by distance)
            foreach (Pickup pk in track.pickups)
            {
                if (pk.s > S + coinReach) break;
                if (pk.taken || Mathf.Abs(pk.s - S) > coinReach) continue;
                bool onIt = pk.face == logical || (rolling && (rollTo == pk.face || rollFrom == pk.face));
                if (!onIt) continue;
                track.TakePickupAt(pk);
                PickupTaken?.Invoke(pk);
            }

            // legs cleared (score)
            foreach (Leg l in track.legs)
            {
                if (l.cleared) continue;
                if (l.bend.S1 > S) break;
                l.cleared = true;
                LegCleared?.Invoke(l);
            }
        }

        /// <summary>On face f for the bend rule: settled on it, rolling onto it, or only just starting to roll off it.</summary>
        bool OnFace(int f) => rolling ? (rollTo == f || (rollFrom == f && rollT < 0.5f)) : face == f;

        /// <summary>The face the runner ends on once every roll already started or queued has played.</summary>
        public int ResolvedFace
        {
            get
            {
                int f = rolling ? rollTo : face;
                foreach (int r in queue) f += r;
                return Faces.Wrap(f);
            }
        }

        public int HeldTaps => held.Count;

        void Bot(Piece p)
        {
            Leg leg = track.LegOf(p);
            if (leg == null) return;
            if (humanReact > 0f)
            {
                // a human's reaction clock starts when the decision appears - landing on the leg, passing its barrier -
                // even if the last roll's animation is still finishing
                int phase = leg.stationS1 > 0f ? (!p.isBend && S < leg.stationS1 + hitHalfLength + 0.05f ? 1 : 2) : 0;
                int key = leg.serial * 4 + phase;
                if (key != botLeg) { botLeg = key; botSince = clock; BotDecisionS = S; }
            }
            if (rolling || queue.Count > 0 || held.Count > 0) return;
            int target = leg.Inner;
            float share = 1f;   // the human bot's wait: a share of T_human (a station is seen coming: the detour share)
            if (forceFace >= 0) target = forceFace;
            else if (!p.isBend && leg.stationS1 > 0f && S < leg.stationS1 + hitHalfLength + 0.05f)
            {
                // an obstacle station ahead: ride past it on a free face (stay if this one is free), the arrow face after it
                target = StationFace(leg);
                share = track.detourArriveShare;
            }
            else if (greedy && !p.isBend && leg.detourFace >= 0 && S < leg.detourEndS) target = leg.detourFace;
            else if (p.isBend && humanReact <= 0f)
            {
                Leg next = track.LegAt(p.S1 + 0.01f);
                if (next != null && next != leg) target = next.stationS1 > 0f ? StationFace(next) : next.Inner;   // tapped in the bend: held till it ends
            }
            int d = Faces.Wrap(target - face);
            if (humanReact > 0f)
            {
                BotWait = humanReact * share * track.difficulty.THuman(d == 2 ? 2 : 1, leg.serial);
                if (d != 0 && clock - botSince < BotWait) return;
                if (d != 0) { BotRollS = S; BotWaited = (float)(clock - botSince); }
            }
            if (d == 0) return;
            if (d == 1) Tap(1);
            else if (d == 3) Tap(-1);
            else { Tap(1); Tap(1); }
        }

        int StationFace(Leg leg) => (leg.stationMask & (1 << face)) == 0 ? face : leg.stationOpen;

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        // distance from the beam's axis to its square surface at angle phi, for half width 1 (rounded corners)
        static float RoundSquare(float phiDeg)
        {
            float r = phiDeg * Mathf.Deg2Rad;
            float c = Mathf.Abs(Mathf.Cos(r)), s = Mathf.Abs(Mathf.Sin(r));
            return 1f / Mathf.Pow(Mathf.Pow(c, 8f) + Mathf.Pow(s, 8f), 0.125f);
        }

        void UpdatePose()
        {
            track.Eval(S, out Vector3 pos, out Quaternion rot);
            float t = Smooth(rollT);
            float phi = rolling ? Mathf.Lerp(phiFrom, phiTo, t) : face * 90f;
            float rad = phi * Mathf.Deg2Rad;
            var dl = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f);
            float r = RoundSquare(phi) * track.halfWidth + hover + (rolling ? 0.1f * Mathf.Sin(t * Mathf.PI) : 0f);
            transform.SetPositionAndRotation(pos + rot * dl * r, rot * Quaternion.LookRotation(Vector3.forward, dl));
        }

        // ------------------------------------------------------------------ dying

        void FlyOff()
        {
            Alive = false;
            Flying = true;
            DeadTime = Time.time;
            DeathCause = "curve";
            Piece fp = track.PieceAt(S);
            DeathDetail = $"face {LogicalFace} (inner {fp?.inner}) rolling {rolling} ({rollFrom}->{rollTo} t {rollT:F2}) {S - (fp?.s0 ?? 0f):F2} into the bend";
            track.Eval(S, out _, out Quaternion rot);
            flyVel = rot * Vector3.forward * Speed + transform.up * 2f;
            flyAxis = UnityEngine.Random.onUnitSphere;
            flySpin = 720f;
            rolling = false;
            queue.Clear();
            held.Clear();
            Died?.Invoke(DeathCause);
        }

        void Crash()
        {
            Alive = false;
            Flying = false;
            DeadTime = Time.time;
            DeathCause = "obstacle";
            rolling = false;
            queue.Clear();
            held.Clear();
            Died?.Invoke(DeathCause);
            track.Eval(S, out _, out Quaternion rot);
            Shatter(rot * Vector3.back * 3f + transform.up * 2f);
        }

        void TickFly(float dt)
        {
            float t = Time.time - DeadTime;
            if (t > 0.06f) flyVel += Vector3.down * 30f * dt;
            transform.position += flyVel * dt;
            transform.rotation = Quaternion.AngleAxis(flySpin * dt, flyAxis) * transform.rotation;
            if (!shattered && t > 0.42f) Shatter(flyVel * 0.35f);
        }

        void Shatter(Vector3 impulse)
        {
            shattered = true;
            Flying = false;
            if (body != null) body.gameObject.SetActive(false);
            if (trail != null) trail.emitting = false;
            if (shards != null) shards.Burst(transform.position, impulse);
        }

        // ------------------------------------------------------------------ the player's character

        /// <summary>
        /// Wear a shop character instead of the built-in Totem, mounted as the main game mounts it on its runner cube: the
        /// prefab at its own scale and origin (built for a 1-unit cube, feet at -0.5) inside the body, which IS the Totem's
        /// cube here - so every character keeps its size next to the Totem and to the leg. It rolls, flies off and
        /// shatters exactly like the Totem did.
        /// </summary>
        /// <summary>Back to the built-in Totem (probe / tests): the worn character goes, the Totem body and its eye come back.</summary>
        public void WearTotem()
        {
            if (body != null)
                foreach (Transform c in body)
                    if (c.name.StartsWith("Worn_")) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            if (bodyRenderer != null) bodyRenderer.enabled = true;
            if (builtInEye != null) { builtInEye.gameObject.SetActive(true); eyeRoot = builtInEye; }
        }

        public void Wear(GameObject character)
        {
            if (character == null || body == null) return;
            if (bodyRenderer != null) bodyRenderer.enabled = false;
            if (eyeRoot != null) eyeRoot.gameObject.SetActive(false);
            eyeRoot = null;   // the Totem eye logic stops (the character has its own face)
            // As the regular levels: the character's 1-unit cube as wide as the leg (the body is the 0.7 Totem: undo that),
            // its feet (-0.5) on the face it rides, not sunk into the beam (the body's centre is `hover` above the face).
            float bs = Mathf.Max(0.01f, body.localScale.x);
            float ws = wornScale * Mathf.Clamp(beamFit, 0.5f, 1.2f);
            float k = ws / bs;
            Transform t = character.transform;
            t.SetParent(body, false);
            t.localPosition = new Vector3(0f, (0.5f * ws - hover) / bs, 0f);
            t.localRotation = Quaternion.identity;
            t.localScale = Vector3.one * k;
            int layer = body.gameObject.layer;
            foreach (Transform c in character.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = layer;
            foreach (Renderer r in character.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // the run its scripts read (speed, landings, the next turn), then wake it (SpawnRunner hands it over asleep)
            if (character.GetComponent<RunStandIn>() == null) character.AddComponent<CurveRunStandIn>();
            character.SetActive(true);
        }

        // ------------------------------------------------------------------ the eye (as PlayerTotem: on the face most turned to the camera)

        static readonly int RunnerUpId = Shader.PropertyToID("_RunnerUp");

        /// <summary>The characters' flat tone (top brightest, camera-lit side, shade side, bottom darkest) is worked out
        /// from world up in their shaders (ShadeUp.hlsl). The runner rides every face of the beam - on a side or the
        /// underside world up made it shade sideways / upside down (dark, "off"). While it rides, the face it rides on is
        /// the characters' up; zero (world up) everywhere else.</summary>
        void PushShadeUp()
        {
            Vector3 u = transform.up;
            Shader.SetGlobalVector(RunnerUpId, Alive ? new Vector4(u.x, u.y, u.z, 1f) : Vector4.zero);
        }

        void OnDisable() => Shader.SetGlobalVector(RunnerUpId, Vector4.zero);
        void OnDestroy() => Shader.SetGlobalVector(RunnerUpId, Vector4.zero);

        void LateUpdate()
        {
            PushShadeUp();
            Camera cam = Camera.main;
            if (cam == null || body == null || eyeRoot == null || !body.gameObject.activeInHierarchy) return;
            Vector3 toCam = -cam.transform.forward;
            int best = eyeFace < 0 ? 0 : eyeFace;
            float bestScore = eyeFace >= 0 ? Vector3.Dot(body.rotation * EyeFaces[eyeFace], toCam) + 0.18f : -9f;
            for (int i = 0; i < EyeFaces.Length; i++)
            {
                float sc = Vector3.Dot(body.rotation * EyeFaces[i], toCam);
                if (sc > bestScore) { bestScore = sc; best = i; }
            }
            if (best != eyeFace) ApplyEye(best);

            float now = Time.time;
            if (now >= blinkAt) { blinkStart = now; blinkAt = now + UnityEngine.Random.Range(2.5f, 6f); }
            float b = blinkStart >= 0f ? (now - blinkStart) / 0.14f : 2f;
            float open = b < 1f ? 1f - Mathf.Sin(b * Mathf.PI) * 0.9f : 1f;
            eyeRoot.localScale = new Vector3(1f, open, 1f);

            if (pupil != null)
            {
                // the pupil looks where the runner is going (up the eye on the top face, else a touch forward)
                Vector3 look = eyeRoot.InverseTransformDirection(transform.forward);
                pupil.localPosition = pupilBase + new Vector3(look.x, look.y, 0f) * 0.07f;
            }
        }

        void ApplyEye(int i)
        {
            eyeFace = i;
            eyeRoot.localRotation = Quaternion.LookRotation(EyeFaces[i], i == 3 ? Vector3.forward : Vector3.up);
            if (bodyRenderer != null)
            {
                bodyRenderer.GetPropertyBlock(block);
                Vector3 n = EyeFaces[i];
                block.SetVector(EyeFaceId, new Vector4(n.x, n.y, n.z, 0f));
                bodyRenderer.SetPropertyBlock(block);
            }
        }
    }
}
