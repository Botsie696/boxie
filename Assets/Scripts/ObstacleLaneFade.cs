using UnityEngine;

/// <summary>
/// On a 3.12 blocked-lane strip (DynamicPathGenerator.Lane312: the red plate along the faces an obstacle station blocks).
/// The strip spans many cubes, so it shows only once the track is drawn all the way to its FAR end (it never hangs in the
/// air ahead of the reveal), grows in with it, and shrinks away with the leg once the runner has left it - the same
/// PathDepthShading amounts PathObstacleGuard uses for the pillars. Hidden from the frame it is made (no one-frame flash).
/// </summary>
[DefaultExecutionOrder(60)]   // after PathDepthShading (50) has set this frame's amounts
public class ObstacleLaneFade : MonoBehaviour
{
    PathDepthShading shading;
    GameObject near, far, mid;
    MeshRenderer mr;
    Vector3 baseScale;

    public void Init(PathDepthShading shading, GameObject nearCube, GameObject farCube, GameObject midCube)
    {
        this.shading = shading;
        near = nearCube; far = farCube; mid = midCube;
        mr = GetComponent<MeshRenderer>();
        baseScale = transform.localScale;
        Apply(0f);
    }

    void LateUpdate()
    {
        if (mr == null) return;
        if (shading == null) { Apply(1f); return; }
        float shown = Mathf.Min(shading.ShownAmount(near), shading.ShownAmount(far));
        shown *= 1f - Mathf.SmoothStep(0f, 1f, shading.CrossedAmount(mid));
        Apply(shown);
    }

    void Apply(float shown)
    {
        bool show = shown > 0.01f;
        if (mr.enabled != show) mr.enabled = show;
        if (!show) return;
        float s = Mathf.SmoothStep(0f, 1f, shown);
        // thin and narrow while it comes in / goes away; its length stays (it is a lane along the leg)
        transform.localScale = new Vector3(baseScale.x * s, baseScale.y * s, baseScale.z);
    }
}
