// A generated, double-sided cape that flutters in code (no bones or clips needed).
// Hangs from this transform's position: width along local X, falls down local -Y and trails back along local -Z.
using UnityEngine;

namespace Boxy
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ProceduralCape : MonoBehaviour
    {
        [Header("Shape")]
        public float width = 0.62f;
        public float length = 0.75f;
        [Tooltip("Extra width at the hem (cape flares out).")]
        public float flare = 0.18f;
        public int columns = 8, rows = 12;

        [Header("Motion")]
        [Tooltip("0 = hangs down, 1 = flies straight back (running).")]
        [Range(0f, 1f)] public float wind = 0.7f;
        public float flutterSpeed = 7f;
        public float flutterAmount = 0.07f;
        public float sideRipple = 0.035f;

        Mesh mesh; Vector3[] verts; int half;

        void Awake()
        {
            mesh = new Mesh { name = "Cape (procedural)" };
            mesh.MarkDynamic();
            int vc = (columns + 1) * (rows + 1);
            half = vc;
            verts = new Vector3[vc * 2];
            var uv = new Vector2[vc * 2];
            var tris = new int[columns * rows * 12];
            int t = 0;
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++)
                {
                    int i = y * (columns + 1) + x;
                    uv[i] = uv[i + vc] = new Vector2((float)x / columns, 1f - (float)y / rows);
                }
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < columns; x++)
                {
                    int a = y * (columns + 1) + x, b = a + 1, c = a + columns + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = c; tris[t++] = b; tris[t++] = d; tris[t++] = c;          // outside
                    tris[t++] = a + vc; tris[t++] = c + vc; tris[t++] = b + vc; tris[t++] = b + vc; tris[t++] = c + vc; tris[t++] = d + vc; // inside
                }
            Build(0f);
            mesh.vertices = verts; mesh.uv = uv; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void Build(float time)
        {
            for (int y = 0; y <= rows; y++)
            {
                float v = (float)y / rows;                  // 0 at the shoulders, 1 at the hem
                float w = width + flare * v;
                float sway = Mathf.Sin(time * flutterSpeed - v * 5f) * flutterAmount * v;
                for (int x = 0; x <= columns; x++)
                {
                    float u = (float)x / columns - 0.5f;
                    float ripple = Mathf.Sin(time * flutterSpeed * 1.3f + u * 6f - v * 4f) * sideRipple * v;
                    // hanging (down) vs. flying (back) blended by wind; a little lift curls the hem
                    float down = -length * v * (1f - wind * 0.75f);
                    float back = -length * v * wind - v * v * 0.08f;
                    // the cape wraps slightly around the body at the sides
                    float wrap = (u * u) * 0.25f * (1f - v * 0.6f);
                    var p = new Vector3(u * w, down + sway * 0.6f + ripple * 0.5f, back + wrap + sway + ripple);
                    int i = y * (columns + 1) + x;
                    verts[i] = p; verts[i + half] = p;
                }
            }
        }

        void LateUpdate()
        {
            Build(Time.time);
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}
