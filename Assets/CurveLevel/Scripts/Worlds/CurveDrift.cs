using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    /// <summary>
    /// Slow falling bits behind the track - donut crumbs and sprinkles, snow and sparkles, pixel squares, paper stars,
    /// or a still speckle field (fall 0). ONE dynamic mesh of camera-facing quads (one draw call), rewritten each frame;
    /// the bits live in the camera's view plane, fall, sway, spin and twinkle, slide with the camera (parallax) and wrap.
    /// Vertex colours may be HDR (> 1) so bloom makes them sparkle. Material: CurveLevel/Noodle (vertex colour + alpha).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class CurveDrift : MonoBehaviour
    {
        public enum Shape { Square, Bar, Diamond }

        public Camera cam;
        public int count = 60;
        public float depth = 130f;
        public Vector2 size = new Vector2(0.12f, 0.3f);
        public Shape shape = Shape.Square;
        [Tooltip("Units / s downward (0 = a still speckle field).")]
        public Vector2 fall = new Vector2(0.4f, 1.1f);
        public float sway = 0.4f;
        public Vector2 spin = new Vector2(20f, 120f);
        [Range(0f, 1f)] public float twinkle = 0f;
        public Vector2 parallax = new Vector2(0.3f, 0.6f);
        public Color[] palette = { Color.white };
        [Range(0f, 1f)] public float alpha = 0.8f;
        public float hdr = 1f;
        public int seed = 3;

        Vector3[] pos, verts;
        Vector3[] normals;
        Color[] cols, baseCols;
        float[] sz, fallV, ang, spinV, phase, par;
        Mesh mesh;
        Vector3 lastRig;
        bool hasLast;
        Vector2 field = new Vector2(46f, 70f);

        void Start()
        {
            if (cam == null) cam = Camera.main;
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            UpdateField();
            pos = new Vector3[count]; sz = new float[count]; fallV = new float[count]; ang = new float[count];
            spinV = new float[count]; phase = new float[count]; par = new float[count]; baseCols = new Color[count];
            verts = new Vector3[count * 4]; normals = new Vector3[count * 4]; cols = new Color[count * 4];
            var tris = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                pos[i] = new Vector3(R(-0.5f, 0.5f) * field.x, R(-0.5f, 0.5f) * field.y, depth + R(0f, 6f));
                sz[i] = R(size.x, size.y);
                fallV[i] = R(fall.x, fall.y);
                ang[i] = R(0f, 360f);
                spinV[i] = R(spin.x, spin.y) * (rng.Next(2) == 0 ? -1f : 1f);
                phase[i] = R(0f, 10f);
                par[i] = R(parallax.x, parallax.y);
                Color c = palette[rng.Next(palette.Length)];
                c = new Color(c.r * hdr, c.g * hdr, c.b * hdr, alpha * R(0.6f, 1f));
                baseCols[i] = c;
                for (int k = 0; k < 4; k++) normals[i * 4 + k] = Vector3.back;
                int v0 = i * 4, t0 = i * 6;
                tris[t0] = v0; tris[t0 + 1] = v0 + 1; tris[t0 + 2] = v0 + 2;
                tris[t0 + 3] = v0; tris[t0 + 4] = v0 + 2; tris[t0 + 5] = v0 + 3;
            }
            mesh = new Mesh { name = "Drift" };
            mesh.MarkDynamic();
            Write(0f);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(new Vector3(0f, 0f, depth), new Vector3(field.x * 2f, field.y * 2f, 20f));
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void OnDestroy() { if (mesh != null) Destroy(mesh); }

        void UpdateField()
        {
            if (cam == null) return;
            float h = cam.orthographicSize * 2f, w = h * Mathf.Max(cam.aspect, 0.4f);
            field = new Vector2(Mathf.Max(field.x, w + 6f), Mathf.Max(field.y, h + 6f));
        }

        void LateUpdate()
        {
            if (cam == null || mesh == null) return;
            UpdateField();
            Transform rig = cam.transform.parent != null ? cam.transform.parent : cam.transform;
            Vector3 rigPos = rig.position;
            Vector3 d = hasLast ? cam.transform.InverseTransformVector(rigPos - lastRig) : Vector3.zero;
            lastRig = rigPos;
            hasLast = true;
            float dt = Time.deltaTime, time = Time.time;
            Vector2 half = field * 0.5f;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = pos[i];
                p.x += -d.x * par[i] + Mathf.Sin(time * 0.8f + phase[i]) * sway * dt;
                p.y += -d.y * par[i] - fallV[i] * dt;
                if (p.x > half.x) p.x -= field.x; else if (p.x < -half.x) p.x += field.x;
                if (p.y > half.y) p.y -= field.y; else if (p.y < -half.y) p.y += field.y;
                pos[i] = p;
                ang[i] += spinV[i] * dt;
            }
            Write(time);
        }

        void Write(float time)
        {
            for (int i = 0; i < count; i++)
            {
                float a = ang[i] * Mathf.Deg2Rad, s = sz[i];
                float cx = Mathf.Cos(a), sx = Mathf.Sin(a);
                float w = s, h = s;
                if (shape == Shape.Bar) { w = s * 0.32f; h = s * 1.2f; }
                Vector3 ax = new Vector3(cx, sx, 0f), ay = new Vector3(-sx, cx, 0f);
                Vector3 c = pos[i];
                int v0 = i * 4;
                if (shape == Shape.Diamond)
                {
                    verts[v0] = c + ay * h; verts[v0 + 1] = c + ax * w * 0.7f; verts[v0 + 2] = c - ay * h; verts[v0 + 3] = c - ax * w * 0.7f;
                }
                else
                {
                    verts[v0] = c - ax * w - ay * h; verts[v0 + 1] = c - ax * w + ay * h; verts[v0 + 2] = c + ax * w + ay * h; verts[v0 + 3] = c + ax * w - ay * h;
                }
                Color col = baseCols[i];
                if (twinkle > 0f) col.a *= 1f - twinkle * (0.5f + 0.5f * Mathf.Sin(time * 3.1f + phase[i] * 2.3f));
                cols[v0] = cols[v0 + 1] = cols[v0 + 2] = cols[v0 + 3] = col;
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.colors = cols;
        }
    }
}
