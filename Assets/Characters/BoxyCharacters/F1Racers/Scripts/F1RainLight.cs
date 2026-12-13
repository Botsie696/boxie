using UnityEngine;

/// <summary>
/// The F1 racers' rear rain light: a small glowing block under the rear wing that flashes like a race car's
/// (steady glow, quick double-flash every second; faster while the runner is going flat out). Purely visual.
/// Uses a MaterialPropertyBlock, so the shared material is never instanced.
/// </summary>
[DisallowMultipleComponent]
public class F1RainLight : MonoBehaviour
{
    public Renderer lamp;
    [ColorUsage(false, true)] public Color color = new Color(4f, 0.25f, 0.2f, 1f);
    [Range(0f, 1f)] public float idle = 0.35f;
    public float period = 1f;
    public float fastSpeed = 28f;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    MaterialPropertyBlock mpb;
    CubeRailRunner runner;
    RunStandIn standIn;   // a run without CubeRailRunner (the curve side quests)
    float t;

    void Start()
    {
        runner = GetComponentInParent<CubeRailRunner>();
        if (runner == null) standIn = GetComponentInParent<RunStandIn>();
        if (lamp == null) lamp = GetComponent<Renderer>();
        mpb = new MaterialPropertyBlock();
    }

    void LateUpdate()
    {
        if (lamp == null) return;
        float speed01 = RunFeel.Speed01(runner, standIn, fastSpeed, 0.2f, 0.2f);
        t += Time.deltaTime / Mathf.Max(0.1f, period * Mathf.Lerp(1f, 0.55f, speed01));
        float p = t % 1f;
        // double flash at the start of every period
        bool on = p < 0.08f || (p > 0.16f && p < 0.24f);
        float k = on ? 1f : idle;
        if ((runner != null && runner.IsGameOver) || (standIn != null && standIn.IsGameOver)) k = idle * 0.5f;
        lamp.GetPropertyBlock(mpb);
        mpb.SetColor(BaseColor, color * k);
        lamp.SetPropertyBlock(mpb);
    }
}
