using System.Collections.Generic;
using CurveLevel.Quest;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    /// <summary>
    /// PAPER ROCKETS' sky traffic: paper-craft rockets blasting up across the view on layered flame trails, and paper planes
    /// gliding side to side with a gentle bank - all far behind the track (camera view plane), a few at a time, pooled.
    /// Meshes from QuestProps (one each, shared), material CurveLevel/Prop.
    /// </summary>
    [DisallowMultipleComponent]
    public class CurveFlyers : MonoBehaviour
    {
        public Camera cam;
        public Material material;
        public float depth = 110f;
        public int rockets = 2, planes = 3;
        public Vector2 rocketEvery = new Vector2(3.5f, 7f);
        public Vector2 planeEvery = new Vector2(2.5f, 5f);
        public float rocketSize = 2.2f, planeSize = 1.4f;
        public int seed = 21;

        sealed class Flyer
        {
            public Transform t, flame;
            public bool rocket, live;
            public Vector3 from, vel;
            public float age, life, phase, bank;
        }

        readonly List<Flyer> pool = new List<Flyer>();
        readonly List<Mesh> meshes = new List<Mesh>();
        System.Random rng;
        float nextRocket = 1f, nextPlane = 0.5f;

        void Start()
        {
            if (cam == null) cam = Camera.main;
            rng = new System.Random(seed);
            Mesh rocket = QuestProps.Rocket(), flame = QuestProps.Flame(seed), plane = QuestProps.PaperPlane();
            meshes.Add(rocket); meshes.Add(flame); meshes.Add(plane);
            for (int i = 0; i < rockets; i++)
            {
                var f = new Flyer { rocket = true, t = Make("Rocket", rocket, transform, rocketSize) };
                f.flame = Make("Flame", flame, f.t, 1f);
                f.flame.localPosition = new Vector3(0f, -0.72f, 0.05f);
                pool.Add(f);
            }
            for (int i = 0; i < planes; i++) pool.Add(new Flyer { rocket = false, t = Make("Plane", plane, transform, planeSize) });
        }

        Transform Make(string name, Mesh m, Transform parent, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(parent != transform);
            return go.transform;
        }

        void OnDestroy() { foreach (Mesh m in meshes) if (m != null) Destroy(m); }

        float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();

        void Launch(bool rocket)
        {
            Flyer f = null;
            foreach (Flyer p in pool) if (p.rocket == rocket && !p.live) { f = p; break; }
            if (f == null) return;
            float hh = cam.orthographicSize, hw = hh * Mathf.Max(cam.aspect, 0.4f);
            if (rocket)
            {
                // from below the view, up and across at a slant
                float x = R(-hw * 0.9f, hw * 0.9f);
                f.from = new Vector3(x, -hh - 6f, depth + R(0f, 8f));
                Vector3 to = new Vector3(Mathf.Clamp(x + R(-hw, hw), -hw * 1.3f, hw * 1.3f), hh + 6f, f.from.z);
                f.life = R(5f, 7.5f);
                f.vel = (to - f.from) / f.life;
            }
            else
            {
                bool left = rng.Next(2) == 0;
                float y = R(-hh * 0.6f, hh * 0.8f);
                f.from = new Vector3(left ? -hw - 4f : hw + 4f, y, depth - 6f + R(0f, 8f));
                f.life = R(7f, 10f);
                f.vel = new Vector3((left ? 1f : -1f) * (2f * hw + 8f) / f.life, R(-0.6f, 0.6f), 0f);
            }
            f.age = 0f;
            f.phase = R(0f, 10f);
            f.live = true;
            f.t.gameObject.SetActive(true);
        }

        void LateUpdate()
        {
            if (cam == null) return;
            float dt = Time.deltaTime;
            nextRocket -= dt; nextPlane -= dt;
            if (nextRocket <= 0f) { Launch(true); nextRocket = R(rocketEvery.x, rocketEvery.y); }
            if (nextPlane <= 0f) { Launch(false); nextPlane = R(planeEvery.x, planeEvery.y); }
            float time = Time.time;
            foreach (Flyer f in pool)
            {
                if (!f.live) continue;
                f.age += dt;
                if (f.age >= f.life) { f.live = false; f.t.gameObject.SetActive(false); continue; }
                Vector3 p = f.from + f.vel * f.age;
                if (f.rocket)
                {
                    p.x += Mathf.Sin(f.age * 1.3f + f.phase) * 0.35f;
                    f.t.localPosition = p;
                    float ang = Mathf.Atan2(f.vel.x, f.vel.y) * Mathf.Rad2Deg;
                    f.t.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 2f + f.phase) * 18f, -ang);
                    float flick = 1f + 0.18f * Mathf.Sin(time * 23f + f.phase) + 0.1f * Mathf.Sin(time * 41f);
                    f.flame.localScale = new Vector3(1f + 0.06f * Mathf.Sin(time * 31f), flick, 1f);
                }
                else
                {
                    p.y += Mathf.Sin(f.age * 1.1f + f.phase) * 0.8f;
                    f.t.localPosition = p;
                    float dir = Mathf.Sign(f.vel.x);
                    float bank = Mathf.Cos(f.age * 1.1f + f.phase) * 20f;
                    // nose along the flight (+Y of the mesh), a little tilt toward us so the wings read
                    f.t.localRotation = Quaternion.Euler(0f, 0f, -90f * dir) * Quaternion.Euler(-35f, bank * dir, 0f);
                }
            }
        }
    }
}
