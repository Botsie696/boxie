using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cube characters (Lovely, Moo Cow ... exported by boxy_kit/cube_char.py: a 1x1x1 head cube, Eye bone, Lid bones, Hair_NN_k
/// chains) in the game. Rides on the totem's brain like Curly: the HeroCharacter on this object runs the blink timer, the gaze
/// and the head turn toward the player; the model's own CubeCharacterControl draws the eye and the racing-wind hair. This
/// component feeds the one into the other and adds the two things a runner needs:
///   - wind: the air flows against the runner's real travel direction (in any orientation - sideways, upside down, mid-roll),
///     stronger and faster with speed, a flick on every landing
///   - gravity: after the wind, every hair bone swings toward WORLD down by how far the character is tipped from upright -
///     nothing standing upright (the authored hair already is), half on its side, all the way upside down - eased so the hair
///     lags a little behind a roll instead of snapping
/// Purely visual.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(980)]   // after CubeCharacterControl (0) has posed the hair and HeroCharacter (962) has written blink / gaze
public class CubeHero : MonoBehaviour
{
    public HeroCharacter hero;
    public CubeCharacterControl control;
    [Tooltip("HeroCharacter.eyeOpen: an empty it squeezes on a blink. Nothing is drawn on it.")]
    public Transform eyeProbe;

    [Header("Wind")]
    [Tooltip("Runner speed at which the hair flies at full strength (RunnerCape.fastSpeed).")]
    public float fastSpeed = 28f;
    public float idleWind = 0.7f, runWind = 1.6f;
    public float idleFlutter = 0.6f, runFlutter = 1.3f;
    [Range(0f, 1f)] public float shopSpeed01 = 0.35f;
    public float landingKick = 0.6f, landingSeconds = 0.35f;

    [Header("Gravity")]
    [Tooltip("Share of the way each chain segment (root, middle, tip) swings toward world down when fully upside down.")]
    public Vector3 droop = new Vector3(0.25f, 0.32f, 0.4f);
    [Tooltip("Seconds the hair takes to follow a change of which way is down (a roll, a turn onto a side face).")]
    [Range(0.01f, 0.5f)] public float gravityLag = 0.12f;

    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests)
    readonly List<Transform> bones = new List<Transform>();
    readonly List<int> segs = new List<int>();
    Vector3 downLocal = Vector3.down, downVel;
    float kick;
    bool hooked, ready;

    void Awake() { Collect(); }

    void Collect()
    {
        if (ready) return;
        ready = true;
        if (hero == null) hero = GetComponent<HeroCharacter>();
        if (control == null) control = GetComponentInChildren<CubeCharacterControl>(true);
        foreach (Transform t in GetComponentsInChildren<Transform>(true))   // depth-first: parents before their children
        {
            if (!t.name.StartsWith("Hair_")) continue;
            string[] p = t.name.Split('_');
            int seg = 1;
            if (p.Length >= 3) int.TryParse(p[2], out seg);
            bones.Add(t);
            segs.Add(Mathf.Clamp(seg, 1, 3));
        }
    }

    void Start()
    {
        runner = GetComponentInParent<CubeRailRunner>();
        if (runner != null) { runner.Landed += OnLanded; hooked = true; }
        else if ((standIn = GetComponentInParent<RunStandIn>()) != null) standIn.Landed += OnLanded;   // the curve quests
    }

    void OnDestroy() { if (hooked && runner != null) runner.Landed -= OnLanded; if (standIn != null) standIn.Landed -= OnLanded; }
    void OnLanded() { kick = 1f; }
    void OnEnable() { downLocal = transform.InverseTransformDirection(Vector3.down); downVel = Vector3.zero; }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (control != null)
        {
            // Eye: the totem's blink and gaze (CubeCharacterControl reads them next frame - one frame of lag, unseen).
            float shut = 0f;
            if (eyeProbe != null)
            {
                Vector3 s = eyeProbe.localScale;
                float open = s.x > 1e-4f ? s.y / s.x : 1f;   // 1 open .. 0.05 shut
                shut = Mathf.Clamp01(Mathf.InverseLerp(1f, 0.05f, open));
            }
            control.blink = shut;
            Vector2 g = hero != null ? Vector2.ClampMagnitude(hero.Gaze, 1f) : Vector2.zero;
            control.SetLook(g.x, g.y);   // Gaze.x > 0 = the viewer's right of the face = the character's left = lookX > 0

            // Wind: against the travel direction, in the model's own space.
            float speed01 = RunFeel.Speed01(runner, standIn, fastSpeed, 0.1f, shopSpeed01);
            if (kick > 0f) kick = Mathf.Max(0f, kick - dt / Mathf.Max(0.05f, landingSeconds));
            float k = landingKick * Mathf.Sin(kick * Mathf.PI) * kick;
            control.windStrength = Mathf.Lerp(idleWind, runWind, speed01) * (1f + k);
            control.flutterSpeed = Mathf.Lerp(idleFlutter, runFlutter, speed01) * (1f + 0.5f * k);
            Vector3 air = runner != null ? -runner.transform.forward : standIn != null ? -standIn.Ahead : -transform.forward;
            control.windDirection = control.transform.InverseTransformDirection(air);
        }
        ApplyGravity(dt);
    }

    // Swing each hair bone toward world down, by how far the character is tipped from upright.
    void ApplyGravity(float dt)
    {
        Vector3 target = transform.InverseTransformDirection(Vector3.down);   // where down is, seen from the character
        if (dt > 0f) downLocal = Vector3.SmoothDamp(downLocal, target, ref downVel, gravityLag, Mathf.Infinity, dt);
        else downLocal = target;
        if (downLocal.sqrMagnitude < 1e-6f) return;
        float tilt = Vector3.Angle(downLocal, Vector3.down) / 180f;   // 0 upright .. 0.5 on a side .. 1 upside down
        if (tilt < 0.01f) return;
        Vector3 down = transform.TransformDirection(downLocal.normalized);
        for (int i = 0; i < bones.Count; i++)
        {
            Transform b = bones[i];
            if (b == null) continue;
            Vector3 d = b.childCount > 0 ? b.GetChild(0).position - b.position
                      : (b.parent != null ? b.position - b.parent.position : b.up);
            if (d.sqrMagnitude < 1e-8f) continue;
            int s = segs[i];
            float k = (s == 1 ? droop.x : s == 2 ? droop.y : droop.z) * tilt;
            Quaternion full = Quaternion.FromToRotation(d, down);
            b.rotation = Quaternion.Slerp(Quaternion.identity, full, k) * b.rotation;
        }
    }

    /// <summary>Previews / tests (edit mode too): the hair as it hangs at the character's current orientation, no lag.</summary>
    public void HangNow()
    {
        Collect();
        downLocal = transform.InverseTransformDirection(Vector3.down);
        downVel = Vector3.zero;
        ApplyGravity(0f);
    }
}
