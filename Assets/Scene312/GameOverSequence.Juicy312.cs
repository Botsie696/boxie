using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3.12 ONLY - the gamified death. Switched on in GameOverSequence.Start when the scene is
/// "MainScene prop camera 3.12"; every other scene never reaches this code.
///
///  Wall / obstacle hit:  ~0.07 s hit-stop (time almost frozen), the cube squashes flat against the wall
///                        and flashes white, then POPS.
///  Missed turn:          the cube keeps flying ~0.14 s, spinning and shrinking while it flashes white, then POPS.
///  POP:                  burst of shards in the player's own colours + fast white sparks, short camera shake
///                        with a small zoom punch, slow-mo that eases back to normal speed in ~0.35 s.
///
/// Everything it touches (time scale, camera, scale, rotation, colours, interpolation) is put back on Release.
/// </summary>
public partial class GameOverSequence
{
    const int JuicyShardCount = 14;
    const int JuicySparkCount = 8;
    const float WallWindup = 0.07f;        // unscaled seconds
    const float FallWindup = 0.14f;
    const float WallHitStopScale = 0.05f;
    const float PopSlowScale = 0.12f;
    const float PopSlowHold = 0.04f;
    const float PopSlowEase = 0.3f;
    const float ShakeSeconds = 0.28f;
    const float PunchSeconds = 0.3f;
    const float ShardLife = 1.1f;          // scaled seconds
    const float SparkLife = 0.55f;

    SkinnedMeshRenderer[] skinned = new SkinnedMeshRenderer[0];
    MaterialPropertyBlock mpb;
    readonly List<Renderer> flashRenderers = new List<Renderer>();
    readonly List<Color> flashBase = new List<Color>();
    readonly List<int> flashProp = new List<int>();
    readonly List<bool> flashHadBlock = new List<bool>();
    readonly List<float> shardLifes = new List<float>();
    readonly List<float> shardSizes = new List<float>();

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    bool wallDeath, windingUp;
    float windup;
    Vector3 baseLocalScale, fallVelocity, spinAxis;
    Quaternion baseRotation;
    bool poseTouched;

    bool interpTouched;
    RigidbodyInterpolation savedInterp;

    bool timeTouched, slowing;
    float savedTimeScale = 1f, ownedTimeScale = 1f, slowAge;

    bool shaking;
    float shakeAge, baseLens, shakeAmp;
    Camera shakeCam;
    Vector3 shakeOffset;

    // ---------------- pool ----------------

    void BuildJuicyPool()
    {
        skinned = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        mpb = new MaterialPropertyBlock();

        Material src = null;
        var colors = new List<Color>();
        foreach (var r in JuicyRenderers())
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                if (src == null) src = m;
                if (colors.Count < 4 && TryColor(m, out Color c, out _) && !HasColor(colors, c)) colors.Add(c);
            }
        if (colors.Count == 0) colors.Add(PaleCyan);

        var mats = new List<Material>();
        foreach (var c in colors) mats.Add(MakeShardMat(src, c));
        Material spark = MakeShardMat(src, Color.white);
        shardMaterial = mats[0];

        var root = new GameObject("RunnerShardPool");
        for (int i = 0; i < JuicyShardCount + JuicySparkCount; i++)
        {
            bool isSpark = i >= JuicyShardCount;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = isSpark ? "RunnerSpark" : "RunnerShard";
            g.transform.SetParent(root.transform, false);
            Material m = isSpark ? spark : mats[i % mats.Count];
            if (m != null) g.GetComponent<MeshRenderer>().sharedMaterial = m;
            var rb = g.AddComponent<Rigidbody>();
            rb.useGravity = true;
            g.SetActive(false);
            shards.Add(g.transform);
            shardBodies.Add(rb);
            shardLifes.Add(isSpark ? SparkLife : ShardLife);
            shardSizes.Add(0f);
        }
    }

    IEnumerable<Renderer> JuicyRenderers()
    {
        foreach (var r in runnerMeshes) if (r != null) yield return r;
        foreach (var r in skinned) if (r != null) yield return r;
    }

    static bool TryColor(Material m, out Color c, out int prop)
    {
        if (m.HasProperty(BaseColorId)) { c = m.GetColor(BaseColorId); prop = BaseColorId; return true; }
        if (m.HasProperty(ColorId)) { c = m.GetColor(ColorId); prop = ColorId; return true; }
        c = Color.white; prop = 0; return false;
    }

    static bool HasColor(List<Color> list, Color c)
    {
        foreach (var o in list)
            if (Mathf.Abs(o.r - c.r) + Mathf.Abs(o.g - c.g) + Mathf.Abs(o.b - c.b) < 0.08f) return true;
        return false;
    }

    static Material MakeShardMat(Material src, Color c)
    {
        if (src == null) return null;
        var m = new Material(src);
        c.a = 1f;
        if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, c);
        if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
        return m;
    }

    // ---------------- sequence ----------------

    void JuicyBegin(bool wall)
    {
        wallDeath = wall;
        windingUp = true;
        windup = wall ? WallWindup : FallWindup;
        FreezeCamera();

        baseLocalScale = transform.localScale;
        baseRotation = transform.rotation;
        poseTouched = true;
        CollectFlash();

        fallVelocity = Vector3.zero;
        if (body != null)
        {
            if (!wall) fallVelocity = body.linearVelocity;
            if (!interpTouched) { savedInterp = body.interpolation; interpTouched = true; }
            body.interpolation = RigidbodyInterpolation.None;   // the windup drives the transform by hand
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }
        Vector3 dir = fallVelocity.sqrMagnitude > 0.01f ? fallVelocity.normalized : transform.forward;
        spinAxis = Vector3.Cross(Vector3.up, dir);
        if (spinAxis.sqrMagnitude < 0.001f) spinAxis = transform.right;
        spinAxis.Normalize();

        if (wall) SetTimeScale(WallHitStopScale);   // hit-stop: the world holds while the cube squashes
    }

    void JuicyUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;

        if (windingUp)
        {
            float k = Mathf.Clamp01(t / windup);
            ApplyFlash(Mathf.Lerp(0.35f, 1f, k));
            if (wallDeath)
            {
                float sq = Mathf.Sin(k * Mathf.PI * 0.5f);
                transform.localScale = Vector3.Scale(baseLocalScale, new Vector3(1f + 0.35f * sq, 1f + 0.35f * sq, 1f - 0.5f * sq));
            }
            else
            {
                float sdt = Time.deltaTime;
                fallVelocity += Physics.gravity * sdt;
                transform.position += fallVelocity * sdt;
                transform.rotation = Quaternion.AngleAxis(1100f * sdt, spinAxis) * transform.rotation;
                transform.localScale = baseLocalScale * Mathf.Lerp(1f, 0.7f, k * k);
            }
            if (k >= 1f) JuicyPop();
        }

        if (slowing)
        {
            if (!Mathf.Approximately(Time.timeScale, ownedTimeScale)) { slowing = false; timeTouched = false; }   // someone else (pause) took over
            else
            {
                slowAge += dt;
                float a = Mathf.Clamp01((slowAge - PopSlowHold) / PopSlowEase);
                SetTimeScale(Mathf.Lerp(PopSlowScale, savedTimeScale, a * a * (3f - 2f * a)));
                if (a >= 1f) { slowing = false; ReleaseTime(); }
            }
        }

        UpdateShake(dt);
        JuicyUpdateShards();
    }

    void JuicyPop()
    {
        windingUp = false;
        ClearFlash();
        if (poseTouched) { transform.localScale = baseLocalScale; transform.rotation = baseRotation; poseTouched = false; }
        if (!impactMomentum.HasValue) impactMomentum = fallVelocity;

        Shatter();   // hides the cube, places every pooled shard with the momentum, vibrates
        foreach (var sr in skinned) if (sr != null) sr.enabled = false;

        Vector3 momentum = impactMomentum.Value;
        for (int i = 0; i < shards.Count; i++)
        {
            bool isSpark = i >= JuicyShardCount;
            var tr = shards[i];
            if (isSpark)
            {
                tr.localScale *= 0.4f;
                shardBodies[i].linearVelocity = (Random.onUnitSphere + Vector3.up * 0.6f) * Random.Range(6f, 10f) * scale + momentum * 0.4f;
            }
            else
            {
                shardBodies[i].linearVelocity = (Random.onUnitSphere + Vector3.up * 0.5f) * Random.Range(3f, 6.5f) * scale + momentum * 0.6f;
                shardBodies[i].angularVelocity = Random.onUnitSphere * 14f;
            }
            shardSizes[i] = tr.localScale.x;
        }

        SetTimeScale(PopSlowScale);
        slowing = true;
        slowAge = 0f;
        StartShake();
    }

    void JuicyUpdateShards()
    {
        if (!shattered) return;
        shardAge += Time.deltaTime;
        for (int i = 0; i < shards.Count; i++)
        {
            if (!shards[i].gameObject.activeSelf) continue;
            float k = shardAge / shardLifes[i];
            if (k >= 1f) { shards[i].gameObject.SetActive(false); continue; }
            shards[i].localScale = Vector3.one * shardSizes[i] * (1f - k * k);
        }
    }

    // ---------------- flash ----------------

    void CollectFlash()
    {
        ClearFlash();
        foreach (var r in JuicyRenderers())
        {
            if (!r.enabled || r.forceRenderingOff || r.sharedMaterial == null) continue;
            if (!TryColor(r.sharedMaterial, out Color c, out int prop)) continue;
            flashRenderers.Add(r);
            flashBase.Add(c);
            flashProp.Add(prop);
            flashHadBlock.Add(r.HasPropertyBlock());
        }
    }

    void ApplyFlash(float k)
    {
        for (int i = 0; i < flashRenderers.Count; i++)
        {
            var r = flashRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            Color c = Color.Lerp(flashBase[i], Color.white, k);
            c.a = flashBase[i].a;
            mpb.SetColor(flashProp[i], c);
            r.SetPropertyBlock(mpb);
        }
    }

    void ClearFlash()
    {
        for (int i = 0; i < flashRenderers.Count; i++)
        {
            var r = flashRenderers[i];
            if (r == null) continue;
            if (!flashHadBlock[i]) { r.SetPropertyBlock(null); continue; }
            r.GetPropertyBlock(mpb);
            mpb.SetColor(flashProp[i], flashBase[i]);
            r.SetPropertyBlock(mpb);
        }
        flashRenderers.Clear();
        flashBase.Clear();
        flashProp.Clear();
        flashHadBlock.Clear();
    }

    // ---------------- time ----------------

    void SetTimeScale(float s)
    {
        if (!timeTouched)
        {
            timeTouched = true;
            savedTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;
        }
        Time.timeScale = s;
        ownedTimeScale = s;
    }

    void ReleaseTime()
    {
        if (timeTouched && Mathf.Approximately(Time.timeScale, ownedTimeScale)) Time.timeScale = savedTimeScale;
        timeTouched = false;
    }

    // ---------------- camera shake + zoom punch ----------------

    void StartShake()
    {
        var rig = FindFirstObjectByType<CameraParentRotator>();
        shakeCam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (shakeCam == null) return;
        shaking = true;
        shakeAge = 0f;
        shakeOffset = Vector3.zero;
        baseLens = shakeCam.orthographic ? shakeCam.orthographicSize : shakeCam.fieldOfView;
        shakeAmp = shakeCam.orthographic ? shakeCam.orthographicSize * 0.025f : 0.18f * scale;
    }

    void UpdateShake(float dt)
    {
        if (!shaking) return;
        if (shakeCam == null) { shaking = false; return; }
        shakeAge += dt;
        Transform ct = shakeCam.transform;
        ct.position -= shakeOffset;
        float a = Mathf.Clamp01(shakeAge / ShakeSeconds);
        float amp = shakeAmp * (1f - a) * (1f - a);
        shakeOffset = (ct.right * Random.Range(-1f, 1f) + ct.up * Random.Range(-1f, 1f)) * amp;
        ct.position += shakeOffset;

        float p = Mathf.Clamp01(shakeAge / PunchSeconds);
        float punch = Mathf.Sin(Mathf.Sqrt(p) * Mathf.PI) * (1f - p);   // snaps in fast, eases out
        float lens = baseLens * (1f - 0.08f * punch);
        if (shakeCam.orthographic) shakeCam.orthographicSize = lens; else shakeCam.fieldOfView = lens;

        if (a >= 1f && p >= 1f) StopShake();
    }

    void StopShake()
    {
        if (shakeCam != null)
        {
            shakeCam.transform.position -= shakeOffset;
            if (shakeCam.orthographic) shakeCam.orthographicSize = baseLens; else shakeCam.fieldOfView = baseLens;
        }
        shakeOffset = Vector3.zero;
        shaking = false;
    }

    // ---------------- restore ----------------

    void JuicyRestore()
    {
        windingUp = false;
        ClearFlash();
        if (poseTouched) { transform.localScale = baseLocalScale; transform.rotation = baseRotation; poseTouched = false; }
        if (shaking) StopShake();
        slowing = false;
        ReleaseTime();
        if (interpTouched && body != null) { body.interpolation = savedInterp; interpTouched = false; }
    }
}
