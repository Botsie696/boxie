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

        int face;
        bool rolling;
        int rollFrom, rollTo;
        float rollT, rollDur, phiFrom, phiTo, rollStartTime, clock;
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
        }

        public void ResetRunner(float startS)
        {
            S = startS;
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
                        DeathDetail = $"{(hz.blade ? "blade" : "fin")} face {hz.face} [{hz.s0:F1}..{hz.s1:F1}] runner face {face} rolling {rolling} ({rollFrom}->{rollTo} t {rollT:F2}) on {(hp != null && hp.isBend ? "bend" : "straight")} leg {hp?.leg}";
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
            if (rolling || queue.Count > 0 || held.Count > 0) return;
            Leg leg = track.LegOf(p);
            if (leg == null) return;
            int target = leg.Inner;
            if (p.isBend)
            {
                Leg next = track.LegAt(p.S1 + 0.01f);
                if (next != null && next != leg) target = next.Inner;   // tapped in the bend: held till it ends
            }
            int d = Faces.Wrap(target - face);
            if (d == 0) return;
            if (d == 1) Tap(1);
            else if (d == 3) Tap(-1);
            else { Tap(1); Tap(1); }
        }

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

        // ------------------------------------------------------------------ the eye (as PlayerTotem: on the face most turned to the camera)

        void LateUpdate()
        {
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
