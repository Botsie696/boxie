using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    /// <summary>
    /// Curve level background: faint looping squiggle lines (the phone-wallpaper reference) drifting in the dark behind
    /// the track. They live in the camera's view plane far behind the action and slide by at a fraction of the camera's
    /// motion (parallax layers), wrapping round off screen.
    /// </summary>
    [DisallowMultipleComponent]
    public class CurveNoodles : MonoBehaviour
    {
        public Camera cam;
        public Material material;
        public int count = 18;
        public float depth = 140f;
        public Vector2 radius = new Vector2(0.16f, 0.28f);
        public Vector2 parallax = new Vector2(0.25f, 0.55f);
        public float drift = 0.35f;
        [Range(0f, 1f)] public float alpha = 0.3f;
        public Color[] palette =
        {
            new Color(1f, 0.78f, 0.25f), new Color(1f, 0.45f, 0.42f), new Color(1f, 0.26f, 0.52f),
            new Color(0.62f, 0.32f, 0.78f), new Color(0.18f, 0.62f, 0.64f), new Color(0.5f, 0.48f, 0.62f),
        };
        public int seed = 7;

        struct Line { public Transform t; public float parallax; public Vector2 drift; public MeshRenderer r; }
        readonly List<Line> lines = new List<Line>();
        Vector3 lastCamPos;
        bool hasLast;
        Vector2 field = new Vector2(48f, 70f);

        void Start()
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            UpdateField();
            for (int i = 0; i < count; i++)
            {
                var pts = new List<Vector2>();
                int k = rng.Next(6, 12);
                Vector2 p = Vector2.zero;
                float ang = R(0f, Mathf.PI * 2f);
                for (int j = 0; j < k; j++)
                {
                    pts.Add(p);
                    ang += R(-1.7f, 1.7f);
                    p += new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * R(1.4f, 3.0f);
                }
                Vector2 mid = Vector2.zero;
                foreach (Vector2 q in pts) mid += q;
                mid /= pts.Count;
                for (int j = 0; j < pts.Count; j++) pts[j] -= mid;

                Color c = palette[rng.Next(palette.Length)];
                c.a = alpha * R(0.6f, 1.1f);
                Mesh mesh = CurveMeshes.Noodle(pts, R(radius.x, radius.y), c);
                var go = new GameObject("Squiggle_" + i);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(R(-0.5f, 0.5f) * field.x, R(-0.5f, 0.5f) * field.y, depth + i * 0.5f);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, R(0f, 360f));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                lines.Add(new Line { t = go.transform, r = r, parallax = R(parallax.x, parallax.y), drift = new Vector2(R(-1f, 1f), R(-1f, 1f)) * drift });
            }
        }

        void UpdateField()
        {
            if (cam == null) return;
            float h = cam.orthographicSize * 2f, w = h * Mathf.Max(cam.aspect, 0.4f);
            field = new Vector2(Mathf.Max(field.x, w + 22f), Mathf.Max(field.y, h + 22f));
        }

        void LateUpdate()
        {
            if (cam == null) return;
            UpdateField();
            Transform rig = cam.transform.parent != null ? cam.transform.parent : cam.transform;   // the focus: an orbit of the camera round it does not slide the lines
            Vector3 camPos = rig.position;
            Vector3 d = hasLast ? cam.transform.InverseTransformVector(camPos - lastCamPos) : Vector3.zero;
            lastCamPos = camPos;
            hasLast = true;
            float dt = Time.deltaTime;
            Vector2 half = field * 0.5f;
            foreach (Line l in lines)
            {
                Vector3 p = l.t.localPosition;
                // a world-fixed line would move by -d on screen; a far one by a share of it
                p.x += -d.x * l.parallax + l.drift.x * dt;
                p.y += -d.y * l.parallax + l.drift.y * dt;
                if (p.x > half.x) p.x -= field.x; else if (p.x < -half.x) p.x += field.x;
                if (p.y > half.y) p.y -= field.y; else if (p.y < -half.y) p.y += field.y;
                l.t.localPosition = p;
            }
        }
    }
}
