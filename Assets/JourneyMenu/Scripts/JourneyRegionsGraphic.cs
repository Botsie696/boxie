using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The journey map's ground: one tall vertex-coloured mesh. Each level owns a band of the map in its own colours (taken
/// from its look), blended smoothly into the next; three columns per row so the path's middle can glow a little.
/// Coordinates are local to this graphic (stretched over the content, pivot bottom-left).
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class JourneyRegionsGraphic : MaskableGraphic
{
    public struct Row
    {
        public float y;
        public Color left, mid, right;
        public float midX;   // x of the bright middle (follows the path)
    }

    public Row[] rows = new Row[0];
    public int rowCount;
    public float xOffset;   // where the 1080 column starts in a wider (landscape) map: the bright middle follows the path there

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (rowCount < 2) return;
        float w = rectTransform.rect.width;
        UIVertex v = UIVertex.simpleVert;
        for (int i = 0; i < rowCount; i++)
        {
            Row r = rows[i];
            v.position = new Vector3(0f, r.y); v.color = r.left; vh.AddVert(v);
            v.position = new Vector3(Mathf.Clamp(r.midX + xOffset, 1f, w - 1f), r.y); v.color = r.mid; vh.AddVert(v);
            v.position = new Vector3(w, r.y); v.color = r.right; vh.AddVert(v);
            if (i > 0)
            {
                int k = vh.currentVertCount - 6;   // previous row: k, k+1, k+2; this row: k+3, k+4, k+5
                vh.AddTriangle(k, k + 3, k + 4);
                vh.AddTriangle(k, k + 4, k + 1);
                vh.AddTriangle(k + 1, k + 4, k + 5);
                vh.AddTriangle(k + 1, k + 5, k + 2);
            }
        }
    }
}
