using UnityEngine;

/// <summary>
/// Heroes: a rigid piece that sways - an afro, a beanie's floppy top, a helmet crest, ears, an antenna, a hat. It behaves as if
/// a small weight sat at its tip (this object's pivot + axis * length) on a damped spring: the tip lags when the block moves,
/// air drag leans it back at running speed, a landing or a corner makes it bounce, and it can flutter in the wind or twitch
/// now and then (ears). The piece only rotates about its pivot (and can stretch a touch along its axis). Purely visual.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(965)]
public class HeroSpring : MonoBehaviour
{
    [Tooltip("The way the piece points at rest, in its parent's space.")]
    public Vector3 axis = Vector3.up;
    [Tooltip("Pivot to the imagined weight (block units). Longer = slower, bigger sway.")]
    [Range(0.05f, 2f)] public float length = 0.5f;
    [Range(5f, 400f)] public float stiffness = 90f;
    [Range(0f, 30f)] public float damping = 7f;
    [Tooltip("Air drag on the tip's world velocity: leans the piece back at speed.")]
    [Range(0f, 6f)] public float drag = 1.2f;
    [Tooltip("Pull toward the rail (floppy things droop).")]
    public float gravity = 0f;
    [Range(0f, 80f)] public float maxAngle = 32f;
    [Tooltip("Wind shiver at full speed.")]
    [Range(0f, 6f)] public float flutter = 0f;
    [Range(0.5f, 14f)] public float flutterFrequency = 6f;
    public float fastSpeed = 28f;
    [Tooltip("Squash / stretch along the axis with the bounce (0 = rigid).")]
    [Range(0f, 0.6f)] public float stretch = 0f;
    [Tooltip("Seconds between twitches (0 = never).")]
    public Vector2 twitchEvery = Vector2.zero;
    [Range(0f, 40f)] public float twitchAngle = 14f;
    public float teleportDistance = 2.5f;

    CubeRailRunner runner;
    Transform parent;
    Quaternion baseLocal;
    Vector3 baseScale, tip, vel, lastPivot;
    float nextTwitch, twitchT = -1f, seed;
    bool ready;

    void Awake()
    {
        parent = transform.parent;
        baseLocal = transform.localRotation;
        baseScale = transform.localScale;
        runner = GetComponentInParent<CubeRailRunner>();
        seed = Random.value * 50f;
        nextTwitch = Random.Range(twitchEvery.x, twitchEvery.y);
    }

    void OnEnable() { ready = false; }

    public void Snap() { ready = false; }

    void LateUpdate()
    {
        if (parent == null) return;
        float scale = Mathf.Max(0.0001f, parent.lossyScale.x);
        Vector3 pivot = transform.position;
        Vector3 restDir = parent.TransformDirection(axis).normalized;
        float len = length * scale;
        Vector3 target = pivot + restDir * len;
        float jump = teleportDistance * Mathf.Max(1f, scale);
        if (!ready || (pivot - lastPivot).sqrMagnitude > jump * jump)
        {
            tip = target; vel = Vector3.zero; lastPivot = pivot; ready = true;
        }
        float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
        if (dt > 0f)
        {
            Vector3 pivotVel = (pivot - lastPivot) / dt;
            lastPivot = pivot;
            Transform root = runner != null ? runner.transform : parent;
            float speed01 = runner != null ? Mathf.Clamp01(runner.forwardSpeed / Mathf.Max(1f, fastSpeed)) : 0.25f;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 6);
            float h = dt / steps;
            float t = Time.time + seed;
            for (int s = 0; s < steps; s++)
            {
                Vector3 acc = (target - tip) * stiffness - (vel - pivotVel) * damping - vel * drag - root.up * (gravity * scale);
                if (flutter > 0f)
                {
                    float w = Mathf.Sin(t * flutterFrequency * 6.283f) + 0.6f * Mathf.Sin(t * flutterFrequency * 3.7f + 1.3f);
                    acc += parent.right * (w * flutter * speed01 * 9f * scale);
                }
                vel += acc * h;
                tip += vel * h;
            }
        }

        Vector3 d = tip - pivot;
        float dist = d.magnitude;
        Vector3 dir = dist > 1e-5f ? d / dist : restDir;
        float ang = Vector3.Angle(restDir, dir);
        if (ang > maxAngle)
        {
            dir = Vector3.Slerp(restDir, dir, maxAngle / ang);
            // the weight cannot go past the stop: lose the velocity that pushes it there
            vel = Vector3.Lerp(vel, (lastPivot - pivot), 0.5f);
        }
        // keep the weight on its arm (a little slack when it may stretch)
        float keep = Mathf.Clamp(dist, len * (1f - stretch), len * (1f + stretch));
        tip = pivot + dir * keep;

        Quaternion twitch = Quaternion.identity;
        if (twitchEvery.y > 0f)
        {
            if (twitchT >= 0f)
            {
                twitchT += Time.deltaTime / 0.22f;
                twitch = Quaternion.AngleAxis(Mathf.Sin(Mathf.Clamp01(twitchT) * Mathf.PI * 2f) * twitchAngle, parent.forward);
                if (twitchT >= 1f) { twitchT = -1f; nextTwitch = Random.Range(twitchEvery.x, twitchEvery.y); }
            }
            else if ((nextTwitch -= Time.deltaTime) <= 0f) twitchT = 0f;
        }

        transform.rotation = twitch * Quaternion.FromToRotation(restDir, dir) * parent.rotation * baseLocal;
        if (stretch > 0f)
        {
            float k = keep / Mathf.Max(1e-5f, len);
            float side = 1f / Mathf.Sqrt(Mathf.Max(0.2f, k));
            // the piece's local axis that matches `axis`: scale along it
            Vector3 la = Quaternion.Inverse(baseLocal) * axis.normalized;
            Vector3 w = new Vector3(Mathf.Abs(la.x), Mathf.Abs(la.y), Mathf.Abs(la.z));
            transform.localScale = Vector3.Scale(baseScale, Vector3.one * side + w * (k - side));
        }
    }
}
