using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The journey map's path in one mesh (one draw call): a soft road under everything, then the "cube dots" (rounded diamonds,
/// the game's blocks seen from above) placed along it. The owner fills <see cref="dots"/> / <see cref="road"/> and calls
/// SetVerticesDirty when something changes (only while an animation runs; a still map never rebuilds).
/// Coordinates are local to this graphic, which stretches over the map content with its pivot at the bottom-left.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class JourneyPathGraphic : MaskableGraphic
{
    public struct Dot
    {
        public Vector2 pos;
        public float size;
        public Color32 color;
    }

    public Dot[] dots = new Dot[0];
    public int dotCount;

    [Tooltip("Road centre line (content-local) and the colour of each point.")]
    public Vector2[] road = new Vector2[0];
    public Color32[] roadColors = new Color32[0];
    public int roadCount;
    public float roadWidth = 46f;

    public override Texture mainTexture => JourneyIcons.Diamond.texture;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        UIVertex v = UIVertex.simpleVert;

        // ---- the road: a strip, sampling the opaque centre of the diamond texture ----
        if (roadCount >= 2)
        {
            Vector4 uvMid = new Vector4(0.5f, 0.5f, 0f, 0f);
            float hw = roadWidth * 0.5f;
            for (int i = 0; i < roadCount; i++)
            {
                Vector2 a = road[Mathf.Max(0, i - 1)], b = road[Mathf.Min(roadCount - 1, i + 1)];
                Vector2 t = (b - a);
                if (t.sqrMagnitude < 1e-4f) t = Vector2.up;
                t.Normalize();
                Vector2 n = new Vector2(-t.y, t.x) * hw;
                v.uv0 = uvMid;
                v.color = roadColors[i];
                v.position = road[i] - n; vh.AddVert(v);
                v.position = road[i] + n; vh.AddVert(v);
                if (i > 0)
                {
                    int k = vh.currentVertCount - 4;
                    vh.AddTriangle(k, k + 1, k + 3);
                    vh.AddTriangle(k, k + 3, k + 2);
                }
            }
        }

        // ---- the dots ----
        for (int i = 0; i < dotCount; i++)
        {
            Dot d = dots[i];
            if (d.color.a == 0 || d.size <= 0.01f) continue;
            float h = d.size * 0.5f;
            int k = vh.currentVertCount;
            v.color = d.color;
            v.position = new Vector3(d.pos.x - h, d.pos.y - h); v.uv0 = new Vector4(0f, 0f, 0f, 0f); vh.AddVert(v);
            v.position = new Vector3(d.pos.x - h, d.pos.y + h); v.uv0 = new Vector4(0f, 1f, 0f, 0f); vh.AddVert(v);
            v.position = new Vector3(d.pos.x + h, d.pos.y + h); v.uv0 = new Vector4(1f, 1f, 0f, 0f); vh.AddVert(v);
            v.position = new Vector3(d.pos.x + h, d.pos.y - h); v.uv0 = new Vector4(1f, 0f, 0f, 0f); vh.AddVert(v);
            vh.AddTriangle(k, k + 1, k + 2);
            vh.AddTriangle(k, k + 2, k + 3);
        }
    }
}
