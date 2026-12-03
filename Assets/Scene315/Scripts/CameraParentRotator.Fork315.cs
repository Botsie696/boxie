using UnityEngine;

/// <summary>
/// 3.15 branches, mode M: a waiting fork's other branch is framed with the route corner it leaves from - its first cube and
/// a peek into it join that corner's set (PreviewSlide) and its zoom need (PreviewZoom), with the corner's own weight, so
/// both ways are on screen before the runner chooses. DynamicPathGenerator.ForkOtherFramePoints answers 0 in every other
/// scene and whenever no fork waits, so nothing changes there.
/// </summary>
public partial class CameraParentRotator
{
    readonly Vector3[] forkFramePts = new Vector3[4];

    // PreviewSlide: the other branch's points of route corner `ci` (route index of the corner's first outgoing cube).
    void ForkAccum315(int ci, Vector3 focus, float pad, CameraModeMProfile M,
                      ref float minX, ref float maxX, ref float minY, ref float maxY)
    {
        var g = pathGen;
        if (g == null || ci < 0 || ci >= g.RouteCount) return;
        int n = g.ForkOtherFramePoints(g.RoutePts[ci], M.peekCubes, forkFramePts);
        for (int i = 0; i < n; i++) Accum(forkFramePts[i] - focus, pad, ref minX, ref maxX, ref minY, ref maxY);
    }

    // PreviewZoom: half-height the other branch's points of route corner `ci` need (0 when there is no fork there).
    float ForkFitHalfHeight315(int ci, Vector3 focus, float soft, float aspect, CameraFeelProfile P, CameraModeMProfile M)
    {
        var g = pathGen;
        if (g == null || ci < 0 || ci >= g.RouteCount) return 0f;
        int n = g.ForkOtherFramePoints(g.RoutePts[ci], M.peekCubes, forkFramePts);
        if (n == 0) return 0f;
        float xr = soft - (1f - fR), xl = soft - (1f + fL);
        float yt = Mathf.Min(soft - (1f - fT), fHud), yb = soft - (1f + fB);
        float pad = P.mustSeePadding, H = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector3 d = forkFramePts[i] - focus;
            float x = Vector3.Dot(d, mRight), y = Vector3.Dot(d, mUp);
            float h = Mathf.Max((Mathf.Abs(x) + pad) / Mathf.Max(0.01f, aspect * (x >= 0f ? xr : xl)),
                                y >= 0f ? (y + pad) / Mathf.Max(0.01f, yt) : (pad - y) / Mathf.Max(0.01f, yb));
            H = Mathf.Max(H, h);
        }
        return H;
    }
}
