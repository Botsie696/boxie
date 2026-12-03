using UnityEngine;

/// <summary>
/// "New Friend" (MainScene prop camera 3.12, design 16 of the Neon levels - Tools > Neon Levels > Build New Friend): a cosy,
/// relaxing cartoon street at dusk where huge soft blob giants (our own design) watch the runner with big googly eyes.
/// Deliberately FEW pieces (the user: "less assets, more cartoonish, relaxing"): the whole world is one painting
/// (NfBackdrop on a camera quad - giants, peekers, critters, lanterns, houses), plus warm fireflies drifting behind the
/// track. Legs / obstacle caps: NfLeg.hlsl; runner: NeonRunner (L == 16). Purely visual; removed when off screen.
/// </summary>
[DefaultExecutionOrder(1051)]
public class NewFriendController : MonoBehaviour
{
    public const int Design = 16;

    public Material backdropMaterial;
    public Material moteMaterial;

    [Range(0f, 0.9f)] public float fogVeil = 0.03f;
    [Range(0f, 1f)] public float fogHaze = 0.12f;
    public float fogEaseSeconds = 1.5f;

    public CameraParentRotator rig;

    static readonly int LookId = Shader.PropertyToID("_NlLook");

    public static bool OnScreen { get; private set; }

    Camera cam;
    MeshRenderer backdropRenderer;
    Mesh quad;
    ParticleSystem fireflies;
    bool fliesOn;
    ChasmFog chasm;
    float sceneVeil, sceneHaze, fogBlend = -1f, entryVeil, entryHaze;
    bool fogCaptured;

    void Awake()
    {
        if (rig == null) rig = FindFirstObjectByType<CameraParentRotator>();
    }

    void Start()
    {
        cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (cam == null) return;
        quad = new Mesh { name = "NewFriendQuad" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quad.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        if (backdropMaterial != null)
        {
            var go = new GameObject("NewFriendBackdrop");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 3f);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            backdropRenderer = go.AddComponent<MeshRenderer>();
            backdropRenderer.sharedMaterial = backdropMaterial;
            backdropRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            backdropRenderer.receiveShadows = false;
            backdropRenderer.enabled = false;
        }
        BuildFireflies();
    }

    void OnDisable()
    {
        if (fogCaptured && chasm != null) { chasm.veil = sceneVeil; chasm.hazeMax = sceneHaze; }
        fogBlend = -1f;
        if (backdropRenderer != null) backdropRenderer.enabled = false;
        SetFlies(false);
        OnScreen = false;
    }

    void OnDestroy()
    {
        if (quad != null) Destroy(quad);
        if (backdropRenderer != null) Destroy(backdropRenderer.gameObject);
        if (fireflies != null) Destroy(fireflies.gameObject);
    }

    void LateUpdate()
    {
        Vector4 lk = Shader.GetGlobalVector(LookId);
        OnScreen = Mathf.Abs(lk.x - Design) < 0.5f || Mathf.Abs(lk.y - Design) < 0.5f;
        if (backdropRenderer != null) backdropRenderer.enabled = OnScreen;
        SetFlies(Mathf.Abs(lk.z - Design) < 0.5f);
        UpdateFog(OnScreen);
    }

    void BuildFireflies()
    {
        if (moteMaterial == null || cam == null) return;
        var go = new GameObject("NewFriendFireflies");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, Mathf.Min(cam.farClipPlane * 0.5f, 200f) - 6f);
        go.SetActive(false);
        fireflies = go.AddComponent<ParticleSystem>();
        fireflies.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = fireflies.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 70;
        main.startSpeed = 0f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.82f, 0.45f, 0.9f), new Color(1f, 0.62f, 0.3f, 0.9f));
        var em = fireflies.emission;
        em.rateOverTime = 8f;
        var shape = fireflies.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var vel = fireflies.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.45f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        var noise = fireflies.noise;
        noise.enabled = true;
        noise.strength = 0.5f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.1f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        var col = fireflies.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.3f, 0.5f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = moteMaterial;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
    }

    void SetFlies(bool on)
    {
        if (fireflies == null || on == fliesOn) return;
        fliesOn = on;
        if (!on) { fireflies.Stop(true, ParticleSystemStopBehavior.StopEmitting); return; }
        fireflies.gameObject.SetActive(true);
        float h = cam.orthographic ? cam.orthographicSize : 20f;
        float w = h * Mathf.Max(cam.aspect, 0.4f);
        var shape = fireflies.shape;
        shape.scale = new Vector3(w * 2.4f, h * 2.4f, 4f);
        fireflies.Play(true);
    }

    void UpdateFog(bool on)
    {
        if (chasm == null) chasm = ChasmFog.Active;
        if (chasm == null) return;
        if (!fogCaptured) { sceneVeil = chasm.veil; sceneHaze = chasm.hazeMax; fogCaptured = true; }
        float target = on ? 1f : 0f;
        if (fogBlend == target && !on) return;
        if (fogBlend <= 0f && on) { entryVeil = chasm.veil; entryHaze = chasm.hazeMax; }
        fogBlend = fogBlend < 0f ? target : Mathf.MoveTowards(fogBlend, target, Time.deltaTime / Mathf.Max(0.01f, fogEaseSeconds));
        float k = fogBlend * fogBlend * (3f - 2f * fogBlend);
        if (on || fogBlend > 0f)
        {
            chasm.veil = Mathf.Lerp(on ? entryVeil : sceneVeil, fogVeil, k);
            chasm.hazeMax = Mathf.Lerp(on ? entryHaze : sceneHaze, fogHaze, k);
        }
    }
}
