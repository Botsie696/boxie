using UnityEngine;

/// <summary>
/// On a 3.12 blocked-lane strip (DynamicPathGenerator.Lane312: the red plate along the faces an obstacle station blocks).
/// The strip spans many cubes, so it shows only once the track is drawn all the way to its FAR end (it never hangs in the
/// air ahead of the reveal), grows in with it, and shrinks away with the leg once the runner has left it - the same
/// PathDepthShading amounts PathObstacleGuard uses for the pillars. Hidden from the frame it is made (no one-frame flash).
///
/// Scenes 3.14 / 3.15 (GameLaunchRequest.IsTestCopy) also match the track's opacity: the strip is as see-through as the
/// leg under it (still coming in, far ahead, left behind) and as thin, so a faint far leg no longer carries a full-bright
/// red plate. Every other scene draws it exactly as before (solid).
/// </summary>
[DefaultExecutionOrder(60)]   // after PathDepthShading (50) has set this frame's amounts
public class ObstacleLaneFade : MonoBehaviour
{
    PathDepthShading shading;
    GameObject near, far, mid;
    MeshRenderer mr;
    Vector3 baseScale;

    // ---- 3.14 / 3.15: opacity from the track ----
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static Material fadeMat;
    bool matchTrack;
    Material solidMat;
    Color color;
    MaterialPropertyBlock block;

    public void Init(PathDepthShading shading, GameObject nearCube, GameObject farCube, GameObject midCube)
    {
        this.shading = shading;
        near = nearCube; far = farCube; mid = midCube;
        mr = GetComponent<MeshRenderer>();
        baseScale = transform.localScale;
        if (mr != null && GameLaunchRequest.IsTestCopy(gameObject.scene.name) && FadeMaterial() != null)
        {
            matchTrack = true;
            solidMat = mr.sharedMaterial;
            color = solidMat != null && solidMat.HasProperty(BaseColorId) ? solidMat.GetColor(BaseColorId) : new Color(1f, 0.32f, 0.26f, 1f);
        }
        Apply(0f, 1f, 1f);
    }

    static Material FadeMaterial()
    {
        if (fadeMat == null)
        {
            Shader sh = Resources.Load<Shader>("ObstacleLane312");
            if (sh == null || !sh.isSupported) return null;
            fadeMat = new Material(sh) { name = "ObstacleLane312 (Fade)" };
        }
        return fadeMat;
    }

    void LateUpdate()
    {
        if (mr == null) return;
        if (shading == null) { Apply(1f, 1f, 1f); return; }
        float shown = Mathf.Min(shading.ShownAmount(near), shading.ShownAmount(far));
        shown *= 1f - Mathf.SmoothStep(0f, 1f, shading.CrossedAmount(mid));
        if (matchTrack) Apply(shown, shading.DrawnAlpha(mid), shading.TrackSize(mid));
        else Apply(shown, 1f, 1f);
    }

    void Apply(float shown, float alpha, float size)
    {
        bool show = shown > 0.01f && alpha > 0.01f;
        if (mr.enabled != show) mr.enabled = show;
        if (!show) return;
        float s = Mathf.SmoothStep(0f, 1f, shown) * size;
        // thin and narrow while it comes in / goes away; its length stays (it is a lane along the leg)
        transform.localScale = new Vector3(baseScale.x * s, baseScale.y * s, baseScale.z);
        if (!matchTrack) return;

        // Solid where the leg is solid (the near track), see-through as much as the leg wherever it fades.
        bool fade = alpha < 0.995f;
        Material want = fade ? fadeMat : solidMat;
        if (mr.sharedMaterial != want) mr.sharedMaterial = want;
        if (fade)
        {
            block ??= new MaterialPropertyBlock();
            Color c = color;
            c.a = alpha;
            block.SetColor(BaseColorId, c);
            mr.SetPropertyBlock(block);
        }
        else mr.SetPropertyBlock(null);
    }
}
