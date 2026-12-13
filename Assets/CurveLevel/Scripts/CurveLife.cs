using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    /// <summary>
    /// Rescue quest: a livelier sky and a party. Everything is cheap (pooled quads / boxes, no physics, no textures):
    ///  - big crimson blocks drifting and turning far below the track (they move slower than the camera = depth)
    ///  - warm lanterns rising slowly with a sway
    ///  - a shooting star now and then
    ///  - <see cref="Confetti"/>: a burst of tumbling paper bits (game time, so slow motion slows it)
    /// Lives on the camera rig (CurveGame adds it).
    /// </summary>
    public class CurveLife : MonoBehaviour
    {
        public CurveTrack track;
        public Camera cam;
        public int blocks = 10;
        public int lanterns = 18;
        public float starEvery = 3.2f;
        public int confettiPool = 90;

        struct Block { public Transform t; public Vector3 offset, axis; public float spin, drift; }
        struct Lantern { public Transform t; public Vector3 offset; public float speed, phase, size; }
        struct Bit { public Transform t; public Vector3 vel, axis; public float spin, life, age, size; }

        readonly List<Block> blockList = new List<Block>();
        readonly List<Lantern> lanternList = new List<Lantern>();
        readonly List<Bit> bits = new List<Bit>();
        readonly List<Mesh> meshes = new List<Mesh>();
        Transform star;
        float starAt, starAge = 99f;
        Vector3 starFrom, starDir;
        Vector3 anchor;
        bool anchorSet;

        static readonly Color[] BlockTones =
        {
            new Color(0.55f, 0.03f, 0.12f, 0.06f), new Color(0.32f, 0.04f, 0.16f, 0.04f), new Color(0.42f, 0.12f, 0.36f, 0.08f),
        };
        static readonly Color[] ConfettiTones =
        {
            new Color(1f, 0.82f, 0.25f, 0.45f), new Color(1f, 0.35f, 0.6f, 0.4f), new Color(0.35f, 0.9f, 1f, 0.45f),
            new Color(1f, 1f, 1f, 0.5f), new Color(0.6f, 1f, 0.45f, 0.4f),
        };

        void Start()
        {
            if (track == null || cam == null) { enabled = false; return; }
            var root = new GameObject("Life").transform;
            root.SetParent(transform.parent, false);

            var blockMeshes = new List<Mesh>();
            foreach (Color c in BlockTones) { Mesh m = CurveMeshes.Box(c); meshes.Add(m); blockMeshes.Add(m); }
            var rng = new System.Random(4242);
            for (int i = 0; i < blocks; i++)
            {
                var go = new GameObject("Block");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = blockMeshes[i % blockMeshes.Count];
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = track.cageMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                float size = 2.5f + (float)rng.NextDouble() * 5f;
                go.transform.localScale = Vector3.one * size;
                var b = new Block
                {
                    t = go.transform,
                    offset = new Vector3(R(rng, -60f, 60f), R(rng, -38f, -16f), R(rng, -60f, 60f)),
                    axis = new Vector3(R(rng, -1f, 1f), 1f, R(rng, -1f, 1f)).normalized,
                    spin = R(rng, 6f, 18f) * (rng.Next(2) == 0 ? 1 : -1),
                    drift = R(rng, 0f, 6.28f),
                };
                blockList.Add(b);
            }

            for (int i = 0; i < lanterns; i++)
            {
                Transform q = track.GlowQuad(root, "lantern", 0, new Color(1f, 0.62f, 0.35f, 0.75f), 1f, 0.45f);
                var l = new Lantern
                {
                    t = q,
                    offset = new Vector3(R(rng, -45f, 45f), R(rng, -30f, 20f), R(rng, -45f, 45f)),
                    speed = R(rng, 0.8f, 2f),
                    phase = R(rng, 0f, 6.28f),
                    size = R(rng, 0.7f, 1.6f),
                };
                lanternList.Add(l);
            }

            star = track.GlowQuad(root, "star", 4, new Color(1f, 0.9f, 1f, 1f), 1f, 0.5f);
            star.gameObject.SetActive(false);
            starAt = Time.time + 1.5f;

            var bitMeshes = new List<Mesh>();
            foreach (Color c in ConfettiTones) { Mesh m = CurveMeshes.Box(c); meshes.Add(m); bitMeshes.Add(m); }
            for (int i = 0; i < confettiPool; i++)
            {
                var go = new GameObject("Confetti");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = bitMeshes[i % bitMeshes.Count];
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = track.cageMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                bits.Add(new Bit { t = go.transform });
            }
        }

        static float R(System.Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();

        void OnDestroy() { foreach (Mesh m in meshes) if (m != null) Destroy(m); }

        /// <summary>A burst of confetti at `at`, thrown up along `up`.</summary>
        public void Confetti(Vector3 at, Vector3 up, int count, float power = 1f)
        {
            int made = 0;
            for (int i = 0; i < bits.Count && made < count; i++)
            {
                Bit b = bits[i];
                if (b.t.gameObject.activeSelf) continue;
                b.t.gameObject.SetActive(true);
                b.t.position = at + Random.insideUnitSphere * 0.6f;
                b.t.rotation = Random.rotation;
                b.size = Random.Range(0.18f, 0.3f);
                b.t.localScale = new Vector3(b.size, b.size * 0.12f, b.size * 0.65f);
                b.vel = (Random.onUnitSphere * Random.Range(3f, 8f) + up * Random.Range(8f, 15f)) * power;
                b.axis = Random.onUnitSphere;
                b.spin = Random.Range(300f, 800f);
                b.life = Random.Range(2.2f, 3.4f);
                b.age = 0f;
                bits[i] = b;
                made++;
            }
        }

        void LateUpdate()
        {
            if (cam == null) return;
            float dt = Time.deltaTime, now = Time.time;
            Vector3 c = cam.transform.parent != null ? cam.transform.parent.position : cam.transform.position;
            if (!anchorSet) { anchor = c; anchorSet = true; }
            // the far world moves at 40% of the camera: depth without perspective
            Vector3 far = anchor + (c - anchor) * 0.6f;
            Quaternion bill = cam.transform.rotation;

            for (int i = 0; i < blockList.Count; i++)
            {
                Block b = blockList[i];
                Vector3 p = far + b.offset + new Vector3(Mathf.Sin(now * 0.15f + b.drift) * 4f, Mathf.Sin(now * 0.22f + b.drift) * 1.5f, Mathf.Cos(now * 0.13f + b.drift) * 4f);
                p = Wrap(p, c, 70f);
                b.t.SetPositionAndRotation(p, Quaternion.AngleAxis(now * b.spin, b.axis));
            }

            for (int i = 0; i < lanternList.Count; i++)
            {
                Lantern l = lanternList[i];
                float y = Mathf.Repeat(l.offset.y + now * l.speed + 30f, 52f) - 30f;
                Vector3 p = Vector3.Lerp(far, c, 0.5f) + new Vector3(l.offset.x + Mathf.Sin(now * 0.7f + l.phase) * 1.2f, y, l.offset.z + Mathf.Cos(now * 0.6f + l.phase) * 1.2f);
                p = Wrap(p, c, 50f);
                float fade = Mathf.Clamp01((y + 30f) / 6f) * Mathf.Clamp01((22f - y) / 6f);
                l.t.SetPositionAndRotation(p, bill);
                l.t.localScale = Vector3.one * l.size * (0.85f + 0.15f * Mathf.Sin(now * 4f + l.phase)) * fade;
            }

            // a shooting star across the back of the sky
            starAge += dt;
            if (now >= starAt)
            {
                starAt = now + starEvery * Random.Range(0.6f, 1.5f);
                starAge = 0f;
                Vector3 side = cam.transform.right, upv = cam.transform.up, fwd = cam.transform.forward;
                starFrom = c + fwd * 70f + side * Random.Range(-28f, 4f) + upv * Random.Range(10f, 30f);
                starDir = (side * Random.Range(0.8f, 1f) - upv * Random.Range(0.3f, 0.6f)).normalized;
                star.gameObject.SetActive(true);
            }
            if (star.gameObject.activeSelf)
            {
                float k = starAge / 0.9f;
                if (k >= 1f) star.gameObject.SetActive(false);
                else
                {
                    Vector3 head = starFrom + starDir * (44f * k);
                    Vector3 view = cam.transform.forward;
                    star.position = head - starDir * 3.5f;
                    star.localScale = new Vector3(7f, 0.35f, 1f) * Mathf.Sin(k * Mathf.PI);
                    // the quad's x runs along the streak (bright head at uv.x = 1)
                    star.rotation = Quaternion.LookRotation(view, Vector3.Cross(view, starDir));
                }
            }

            // confetti: flutter (heavy drag, slow fall, tumbling)
            for (int i = 0; i < bits.Count; i++)
            {
                Bit b = bits[i];
                if (!b.t.gameObject.activeSelf) continue;
                b.age += dt;
                if (b.age >= b.life) { b.t.gameObject.SetActive(false); bits[i] = b; continue; }
                b.vel += Vector3.down * 9f * dt;
                b.vel *= 1f - Mathf.Min(0.9f, 2.4f * dt);
                b.t.position += (b.vel + new Vector3(Mathf.Sin(b.age * 5f + i), 0f, Mathf.Cos(b.age * 4f + i)) * 0.8f) * dt;
                b.t.rotation = Quaternion.AngleAxis(b.spin * dt, b.axis) * b.t.rotation;
                float s = b.size * Mathf.Clamp01((b.life - b.age) / 0.5f);
                b.t.localScale = new Vector3(s, s * 0.12f, s * 0.65f);
                bits[i] = b;
            }
        }

        static Vector3 Wrap(Vector3 p, Vector3 c, float half)
        {
            p.x = c.x + Mathf.Repeat(p.x - c.x + half, half * 2f) - half;
            p.z = c.z + Mathf.Repeat(p.z - c.z + half, half * 2f) - half;
            return p;
        }
    }
}
