using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3.12 ONLY - plays a twist leg (DynamicPathGeneratorRotateLeg312.cs). Added by the generator when twistLegs312 is on.
///
/// When the runner has run the leg's rotateAt312 share (inside its first 25%), the WHOLE leg turns 90 degrees about its
/// own long axis and carries the runner onto the neighbouring face (CubeRailRunner.CarryRoll):
///   wind-up   ~20%  the leg shivers and leans back a few degrees (the tell)
///   swing     ~60%  eased swing to a small overshoot, rippling down the leg from the runner's cube outwards
///   settle    ~20%  back onto 90 degrees; a short, light camera shake, a soft haptic and a puff of sparks off the edges
/// Only the cubes' VISUALS turn (PathDepthShading's PathVisual child, or a temporary copy of the cube's own mesh): the
/// cubes, colliders and face indices never move, and a cube turned 90 degrees about that axis looks the same, so the
/// visuals are put straight back afterwards. Game time, so pause and slow motion hold it. Nothing allocates per frame.
/// </summary>
[DefaultExecutionOrder(500)]   // after the camera rig: the shake is added on top of its pose and taken off after render
public class RotatingLegFX312 : MonoBehaviour
{
    public DynamicPathGenerator gen;
    [Tooltip("Lean-back of the wind-up, degrees.")]
    public float windUpDegrees = 7f;
    [Tooltip("Overshoot past 90 degrees before it settles, degrees.")]
    public float overshootDegrees = 7f;
    [Tooltip("Seconds the swing takes to run down a whole leg (0 = all cubes together).")]
    public float rippleSeconds = 0.12f;
    [Tooltip("Camera shake at the settle, world units (small: the game's look is calm).")]
    public float shakeAmplitude = 0.10f;
    public float shakeSeconds = 0.18f;
    [Tooltip("Sparks per cube edge burst, every other cube, at most maxSparks per twist.")]
    public int maxSparks = 48;

    const string VisualName = "PathVisual";
    const float WindShare = 0.2f, SwingShare = 0.6f;

    CubeRailRunner runner;
    Scene311DifficultyProfile P;

    DynamicPathGenerator.Segment seg;
    bool twisting, carried, impacted;
    float t, duration, maxDelay;
    int dir, runnerIdx;
    readonly List<Transform> visuals = new List<Transform>(64);
    readonly List<float> delays = new List<float>(64);
    readonly List<Quaternion> baseRot = new List<Quaternion>(64);
    readonly List<Renderer> hiddenOwn = new List<Renderer>(16);
    readonly List<GameObject> proxies = new List<GameObject>(16);
    MaterialPropertyBlock mpb;

    ParticleSystem sparks;
    Material sparkMat;
    float shakeAge = -1f;
    Vector3 shakeApplied;
    Transform shakeCam;
    readonly WaitForEndOfFrame endOfFrame = new WaitForEndOfFrame();

    void Start()
    {
        if (gen == null) gen = GetComponent<DynamicPathGenerator>();
        runner = gen != null && gen.player != null ? gen.player : FindFirstObjectByType<CubeRailRunner>();
        P = gen != null ? gen.Profile as Scene311DifficultyProfile : null;
        if (gen == null || runner == null || P == null) { enabled = false; return; }
        mpb = new MaterialPropertyBlock();
        BuildSparks();
        StartCoroutine(UndoShake());
    }

    void OnDisable() { if (twisting) Finish(); }

    void OnDestroy()
    {
        if (sparkMat != null) Destroy(sparkMat);
    }

    void Update()
    {
        if (twisting)
        {
            if (runner.IsGameOver || runner.IsRebuilding || SegGone()) { Finish(); return; }
            Step(Time.deltaTime);
            return;
        }
        if (!runner.IsRunning || runner.isFlying || runner.currentCube == null) return;
        DynamicPathGenerator.Segment s = gen.PlayerSegment;
        if (s == null || !s.rotate312 || s.rotateDone312 || s.cubes.Count == 0) return;
        if (s.cubes[0] == null || runner.currentCube != s.cubes[0].transform) return;   // landed on it (not still on the corner before)
        float len = s.cubes.Count * gen.cubeSize;
        float along = Vector3.Dot(runner.transform.position - s.startPosition, s.direction) / Mathf.Max(0.01f, len);
        if (along < s.rotateAt312 || runner.IsRevolving) return;   // a roll in flight lands first
        Begin(s, along);
    }

    /// <summary>For tests: a twist is playing, and how far into it (0 - 1, the runner's own cube).</summary>
    public bool Twisting => twisting;
    public float Progress => twisting ? t / Mathf.Max(0.01f, duration) : 0f;

    bool SegGone() => seg == null || seg.cubes.Count == 0 || seg.cubes[0] == null;

    void Begin(DynamicPathGenerator.Segment s, float along)
    {
        seg = s;
        s.rotateDone312 = true;
        twisting = true;
        carried = impacted = false;
        t = 0f;
        dir = s.rotateDir312 != 0 ? s.rotateDir312 : 1;
        duration = Mathf.Max(0.15f, P.rotateTwistSeconds);
        int n = s.cubes.Count;
        runnerIdx = Mathf.Clamp(Mathf.RoundToInt(along * n), 0, n - 1);
        maxDelay = 0f;
        visuals.Clear(); delays.Clear(); baseRot.Clear(); hiddenOwn.Clear(); proxies.Clear();
        for (int i = 0; i < n; i++)
        {
            GameObject c = s.cubes[i];
            if (c == null) continue;
            Transform v = c.transform.Find(VisualName);
            if (v == null) v = MakeProxy(c);
            if (v == null) continue;
            visuals.Add(v);
            baseRot.Add(v.localRotation);   // a replay (after a revive) turns on from where the last twist left it
            float d = rippleSeconds * Mathf.Abs(i - runnerIdx) / Mathf.Max(1f, n);
            delays.Add(d);
            maxDelay = Mathf.Max(maxDelay, d);
        }
        Haptics.LightImpact();
        GameAudio.Play(Sfx.Twist);
        if (gen.logTwist312) Debug.Log($"[Twist312] leg {s.serial}: twist {(dir < 0 ? "left" : "right")} at {along:0.00} of the leg ({n} cubes)");
    }

    // A cube that draws itself (no PathDepthShading proxy): a child copy of its mesh turns instead, the cube's own renderer
    // is off for the twist and back on after.
    Transform MakeProxy(GameObject c)
    {
        var own = c.GetComponent<MeshRenderer>();
        var mf = c.GetComponent<MeshFilter>();
        if (own == null || mf == null || !own.enabled) return null;
        var go = new GameObject("TwistVisual") { layer = c.layer };
        go.transform.SetParent(c.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = own.sharedMaterials;
        r.shadowCastingMode = own.shadowCastingMode;
        r.receiveShadows = own.receiveShadows;
        if (own.HasPropertyBlock()) { own.GetPropertyBlock(mpb); r.SetPropertyBlock(mpb); }
        own.enabled = false;
        hiddenOwn.Add(own);
        proxies.Add(go);
        return go.transform;
    }

    void Step(float dt)
    {
        t += dt;
        float sign = -dir;   // the same sense as the runner's carry roll (normal turned -90 x dir about the heading)
        for (int i = 0; i < visuals.Count; i++)
        {
            Transform v = visuals[i];
            if (v == null) continue;
            float u = (t - delays[i]) / duration;
            float a = Angle(u, i);
            v.localRotation = baseRot[i] * Quaternion.AngleAxis(sign * a, Vector3.forward);
        }

        // The runner rides the swing of its own cube (no ripple delay there).
        float ur = t / duration;
        if (!carried && ur >= WindShare)
        {
            float left = Mathf.Max(0.08f, duration * (WindShare + SwingShare) - t);
            carried = runner.CarryRoll(dir, left);
            if (!carried && ur >= WindShare + SwingShare) carried = true;   // could not ride it (rolling / off the leg): no carry
        }
        if (!impacted && ur >= WindShare + SwingShare * 0.92f)
        {
            impacted = true;
            Impact();
        }
        if (t >= duration + maxDelay) Finish();
    }

    // Wind-up lean back (with a faint shiver), eased swing to an overshoot, settle onto 90.
    float Angle(float u, int i)
    {
        if (u <= 0f) return 0f;
        if (u >= 1f) return 90f;
        if (u < WindShare)
        {
            float w = u / WindShare;
            float shiver = Mathf.Sin((t * 70f) + i * 1.7f) * 1.2f * (1f - w);
            return -windUpDegrees * Mathf.Sin(w * Mathf.PI * 0.5f) + shiver;
        }
        if (u < WindShare + SwingShare)
        {
            float w = (u - WindShare) / SwingShare;
            w = w * w * (3f - 2f * w);
            return Mathf.Lerp(-windUpDegrees, 90f + overshootDegrees, w);
        }
        float k = (u - WindShare - SwingShare) / (1f - WindShare - SwingShare);
        k = 1f - (1f - k) * (1f - k);
        return Mathf.Lerp(90f + overshootDegrees, 90f, k);
    }

    void Finish()
    {
        // The leg STAYS turned (its faces are not all alike: a grass top must not jump back). Only the temporary copies of a
        // cube that draws itself go (their cube was never turned, and is identical under a quarter turn when it has no proxy).
        Quaternion quarter = Quaternion.AngleAxis(-dir * 90f, Vector3.forward);
        for (int i = 0; i < visuals.Count; i++) if (visuals[i] != null) visuals[i].localRotation = baseRot[i] * quarter;
        foreach (Renderer r in hiddenOwn) if (r != null) r.enabled = true;
        foreach (GameObject g in proxies) if (g != null) Destroy(g);
        visuals.Clear(); delays.Clear(); baseRot.Clear(); hiddenOwn.Clear(); proxies.Clear();
        twisting = false;
        seg = null;
    }

    // ------------------------------------------------------------------ settle: shake + sparks

    void Impact()
    {
        Haptics.MediumImpact();
        GameAudio.Play(Sfx.TwistImpact);
        shakeAge = 0f;
        if (sparks == null || seg == null) return;
        int n = seg.cubes.Count, emitted = 0;
        float s = gen.cubeSize;
        Vector3 axis = seg.direction;
        Vector3 a = Mathf.Abs(axis.y) > 0.9f ? Vector3.forward : Vector3.up;
        Vector3 b = Vector3.Cross(axis, a).normalized;
        a = Vector3.Cross(b, axis).normalized;
        Color tint = Color.white;
        var ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < n && emitted < maxSparks; i += 2)
        {
            GameObject c = seg.cubes[i];
            if (c == null) continue;
            for (int k = 0; k < 2 && emitted < maxSparks; k++)
            {
                // a cube edge (corner of the cross-section), flung out along the swing's tangent
                float ex = Random.value < 0.5f ? -0.5f : 0.5f, ey = Random.value < 0.5f ? -0.5f : 0.5f;
                Vector3 edge = (a * ey + b * ex) * s;
                Vector3 tangent = Vector3.Cross(axis, edge).normalized * (-dir);
                ep.position = c.transform.position + edge * 1.05f + axis * (Random.value - 0.5f) * s;
                ep.velocity = (tangent * Random.Range(1.4f, 2.6f) + edge.normalized * Random.Range(0.6f, 1.2f)) * s;
                ep.startSize = Random.Range(0.07f, 0.15f) * s;
                ep.startLifetime = Random.Range(0.3f, 0.55f);
                ep.startColor = Color.Lerp(tint, new Color(1f, 0.93f, 0.75f, 1f), Random.value);
                sparks.Emit(ep, 1);
                emitted++;
            }
        }
    }

    void BuildSparks()
    {
        var src = Resources.Load<Material>("BoostFX/BoostStreak");
        if (src == null) return;
        sparkMat = new Material(src) { name = "TwistSpark (runtime)" };
        var go = new GameObject("TwistSparks312");
        go.transform.SetParent(transform, false);
        sparks = go.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(8, maxSparks * 2);
        main.gravityModifier = 0.25f;
        main.startSpeed = 0f;
        var em = sparks.emission; em.enabled = false;
        var shape = sparks.shape; shape.enabled = false;
        var col = sparks.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = sparkMat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        sparks.Play();
    }

    void LateUpdate()
    {
        if (shakeAge < 0f) return;
        shakeAge += Time.deltaTime;
        if (shakeAge >= shakeSeconds) { shakeAge = -1f; return; }
        Camera cam = Camera.main;
        if (cam == null) return;
        float k = 1f - shakeAge / shakeSeconds;
        float amp = shakeAmplitude * gen.cubeSize * k * k;
        float ph = shakeAge * 55f;
        shakeCam = cam.transform;
        shakeApplied = (shakeCam.right * Mathf.Sin(ph) + shakeCam.up * Mathf.Cos(ph * 1.3f)) * amp;
        shakeCam.position += shakeApplied;
    }

    // The shake is on top of the rig's pose for the rendered frame only: taken off again before the next frame.
    IEnumerator UndoShake()
    {
        while (true)
        {
            yield return endOfFrame;
            if (shakeCam != null && shakeApplied != Vector3.zero) shakeCam.position -= shakeApplied;
            shakeApplied = Vector3.zero;
        }
    }
}
