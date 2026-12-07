using UnityEngine;

/// <summary>
/// A look-only piece on a tutorial track cube (the obstacle-leg L at a lesson climb, DynamicPathGeneratorTutorial.cs):
/// grows in and shrinks away with its cube exactly as an obstacle does (PathObstacleGuard's ShownAmount x
/// (1 - CrossedAmount) scale), but has no collider and is not a PathObstacleGuard, so nothing in the game takes it for a
/// real obstacle (the first-encounter hints, the auto-player, the power-ups). Parented to the cube, so culling the cube
/// takes it along.
/// </summary>
[DefaultExecutionOrder(60)] // after PathDepthShading (50) has set this frame's ShownAmount / CrossedAmount
public class TutorialDecorFade : MonoBehaviour
{
    GameObject host;
    PathDepthShading shading;
    Vector3 baseScale;

    public void Init(GameObject hostCube, PathDepthShading depthShading)
    {
        host = hostCube;
        shading = depthShading;
        baseScale = transform.localScale;
        Apply(0f);
    }

    void LateUpdate()
    {
        if (host == null) { Destroy(gameObject); return; }
        float shown = shading != null ? shading.ShownAmount(host) : 1f;
        if (shading != null) shown *= 1f - Mathf.SmoothStep(0f, 1f, shading.CrossedAmount(host));
        Apply(shown);
    }

    void Apply(float shown) => transform.localScale = baseScale * Mathf.SmoothStep(0f, 1f, shown);
}
