using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// Curve level camera: the game's orthographic isometric shot (tilt 35.26 degrees, size ~22). The rig looks along
    /// the track's overall direction (so the run always climbs the screen), glides round when that direction turns,
    /// and frames the runner low with the track ahead above it. On a death it follows briefly, then holds still.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public class CurveCamera : MonoBehaviour
    {
        public CurveGame game;
        public CurveRunner runner;
        public CurveTrack track;
        public Camera cam;

        [Header("Shot")]
        public float pitch = 35.264f;
        public float distance = 60f;
        public float baseSize = 21f;
        public float fastSize = 24f;

        [Header("Follow")]
        [Tooltip("The camera frames the next this-many seconds of track (their centre, nearer track weighted more), not one point.")]
        public float lookAheadSeconds = 1.1f;
        public float minLookAhead = 10f;
        public float maxLookAhead = 36f;
        [Range(0f, 1f)] public float aheadShare = 0.55f;
        [Tooltip("The runner is kept inside this part of the screen: x = share of the half width either side, y = lowest, z = highest (share of the half height).")]
        public Vector3 runnerBox = new Vector3(0.6f, -0.68f, 0.4f);
        [Tooltip("The runner sits this share of the screen height below the middle.")]
        public float runnerDrop = 0.16f;
        public float followSmooth = 0.22f;
        public float yawSmooth = 0.85f;
        [Tooltip("The swing to a new overall direction starts this far (units) before the runner gets there.")]
        public float trendLead = 16f;
        public float holdAfterDeath = 0.25f;

        [Header("Rescue finale (set by CurveGame)")]
        [System.NonSerialized] public float overrideBlend;
        [System.NonSerialized] public Vector3 overrideFocus;
        [System.NonSerialized] public float overrideSize = 20f;
        [Tooltip("The size override's own weight (-1 = use overrideBlend): the lap zooms in while the normal follow leads.")]
        [System.NonSerialized] public float overrideSizeBlend = -1f;
        [Tooltip("Set the size this frame without easing (the finale's camera punch).")]
        [System.NonSerialized] public bool sizeSnap;
        [Tooltip("Follow in real time (slow motion should not freeze the camera).")]
        [System.NonSerialized] public bool unscaled;

        Vector3 focus, focusVel;
        float yaw, yawVel;
        float shake;

        public float Yaw => yaw;
        /// <summary>The shot's focus without the shake (CurveRegularCamera reads the shake off it).</summary>
        public Vector3 Focus => focus;

        public void Snap()
        {
            if (runner == null || track == null) return;
            yaw = TargetYaw();
            yawVel = 0f;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            if (cam != null) cam.orthographicSize = baseSize;
            focus = TargetFocus();
            focusVel = Vector3.zero;
            transform.position = focus;
        }

        public void Shake(float amount) { shake = Mathf.Max(shake, amount); }

        float TargetYaw()
        {
            Vector3 t = track.TrendAt(runner.S + trendLead);
            return Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg;
        }

        Vector3 CentreAt(float s)
        {
            track.Eval(Mathf.Max(s, track.pieces.Count > 0 ? track.pieces[0].s0 : s), out Vector3 p, out _);
            return p;
        }

        Vector3 TargetFocus()
        {
            float la = Mathf.Clamp(runner.Speed * lookAheadSeconds, minLookAhead, maxLookAhead);
            Vector3 sum = Vector3.zero;
            float wsum = 0f;
            const int samples = 10;
            for (int i = 1; i <= samples; i++)
            {
                float t = i / (float)samples;
                track.Eval(runner.S + la * t, out Vector3 p, out _);
                float w = 1f - 0.5f * t;
                sum += p * w;
                wsum += w;
            }
            // the beam's centre line under the runner, not its body: a side switch swings the body ~1 u round the beam in
            // 0.13 s and the shot followed it - a nudge on every roll (12-12, user: "camera shakes when switching sides")
            Vector3 r = runner.Alive ? CentreAt(runner.S) : runner.transform.position;
            float size = cam != null ? cam.orthographicSize : baseSize;
            float aspect = cam != null ? cam.aspect : 0.5f;
            Vector3 f = Vector3.Lerp(r, sum / wsum, aheadShare) + transform.up * (size * runnerDrop);

            // the runner stays inside its box on screen, wherever the track ahead goes
            Vector3 d = r - f;
            float x = Vector3.Dot(d, transform.right), y = Vector3.Dot(d, transform.up);
            float halfW = size * aspect, halfH = size;
            float cx = Mathf.Clamp(x, -runnerBox.x * halfW, runnerBox.x * halfW);
            float cy = Mathf.Clamp(y, runnerBox.y * halfH, runnerBox.z * halfH);
            return f + transform.right * (x - cx) + transform.up * (y - cy);
        }

        void LateUpdate()
        {
            if (runner == null || track == null) return;
            float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
            bool follow = runner.Alive || Time.time - runner.DeadTime < holdAfterDeath;
            if (follow)
            {
                yaw = Mathf.SmoothDampAngle(yaw, TargetYaw(), ref yawVel, yawSmooth, Mathf.Infinity, dt);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                Vector3 target = TargetFocus();
                if (overrideBlend > 0f) target = Vector3.Lerp(target, overrideFocus, overrideBlend);
                focus = Vector3.SmoothDamp(focus, target, ref focusVel, Mathf.Lerp(followSmooth, 0.35f, overrideBlend), Mathf.Infinity, dt);
            }
            if (cam != null && game != null)
            {
                float size = Mathf.Lerp(baseSize, fastSize, game.SpeedT);
                float sb = overrideSizeBlend >= 0f ? overrideSizeBlend : overrideBlend;
                if (sb > 0f) size = Mathf.Lerp(size, overrideSize, sb);
                cam.orthographicSize = sizeSnap ? size : Mathf.Lerp(cam.orthographicSize, size, 1f - Mathf.Exp(-(sb > 0f ? 3.5f : 2f) * dt));
            }

            Vector3 jitter = Vector3.zero;
            if (shake > 0.001f)
            {
                jitter = (transform.right * Random.Range(-1f, 1f) + transform.up * Random.Range(-1f, 1f)) * shake;
                shake = Mathf.MoveTowards(shake, 0f, dt * 2.5f);
            }
            transform.position = focus + jitter;
        }
    }
}
