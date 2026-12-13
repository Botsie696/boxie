using System.Collections.Generic;
using CurveLevel.Quest;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    public enum CurveWorld { Swirl, Donut, Noel, Blocks, Paper, Bricks }

    /// <summary>
    /// A side quest's floating 3D props (QuestProps: donuts / Christmas neon / falling blocks / paper craft) hanging far
    /// behind the track in the camera's view plane, sliding by at a share of the camera's motion (parallax), drifting,
    /// bobbing and turning slowly, wrapping round off screen - the CurveNoodles idea with real 3D shapes. One small
    /// mesh per variant (shared by every copy), built at Start and destroyed with the scene; one material.
    /// Two of these per world (far + near layers, different counts / sizes / dim) make the depth.
    /// </summary>
    [DisallowMultipleComponent]
    public class CurveFloaters : MonoBehaviour
    {
        public Camera cam;
        public Material material;
        public CurveWorld world = CurveWorld.Donut;
        public int count = 10;
        public float depth = 150f;
        public Vector2 scale = new Vector2(2f, 4f);
        public Vector2 parallax = new Vector2(0.2f, 0.4f);
        public float drift = 0.3f;
        [Tooltip("Degrees / s: tumbling props (donuts, blocks) turn round a random axis; flat ones (paper, neon) sway.")]
        public Vector2 spin = new Vector2(8f, 22f);
        [Tooltip("Keep this share of the screen's middle band (where the track runs) clear of the bigger props.")]
        [Range(0f, 0.8f)] public float clearMiddle = 0.25f;
        public int seed = 11;
        [Tooltip("Optional soft additive halo (CurveLevel/Glow, white) behind props that glow: the neon reads lit on LDR phones.")]
        public Material haloMaterial;
        public float haloScale = 2.4f;
        [Range(0f, 1f)] public float haloAlpha = 0.45f;

        struct Item { public Transform t, halo; public float parallax, spin, bob, phase, size; public Vector2 drift; public Vector3 axis; public bool flat; public Quaternion rest; }
        readonly List<Item> items = new List<Item>();
        readonly List<Mesh> meshes = new List<Mesh>();
        Vector3 lastRig;
        bool hasLast;
        Vector2 field = new Vector2(50f, 72f);

        void Start()
        {
            if (cam == null) cam = Camera.main;
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            var variants = Variants(rng, out bool[] flatVariant, out Color[] haloCol);
            var haloMeshes = new Mesh[variants.Count];
            if (haloMaterial != null)
                for (int v = 0; v < variants.Count; v++)
                    // (QuestProps colours carry alpha 0 - their alpha is the prop shader's glow amount - so "no halo" = black)
                    if (haloCol[v].maxColorComponent > 0.01f) { haloMeshes[v] = HaloQuad(haloCol[v]); meshes.Add(haloMeshes[v]); }
            UpdateField();
            for (int i = 0; i < count; i++)
            {
                int vi = i % variants.Count;
                var go = new GameObject(variants[vi].name);
                go.transform.SetParent(transform, false);
                float s = R(scale.x, scale.y);
                // a spot clear of the props already placed (best of a few tries)
                Vector2 best = Vector2.zero;
                float bestGap = -1e9f;
                for (int tries = 0; tries < 14; tries++)
                {
                    var c = new Vector2(R(-0.5f, 0.5f) * field.x, R(-0.5f, 0.5f) * field.y);
                    float gap = 1e9f;
                    foreach (Item o in items)
                        gap = Mathf.Min(gap, Vector2.Distance(c, o.t.localPosition) - (s + o.size) * Radius);
                    if (gap > bestGap) { bestGap = gap; best = c; }
                    if (gap > 0f) break;
                }
                go.transform.localPosition = new Vector3(best.x, best.y, depth + i * 0.8f);
                Quaternion rest = flatVariant[vi] ? Quaternion.Euler(R(-12f, 12f), R(-20f, 20f), R(-25f, 25f)) : Random(rng);
                go.transform.localRotation = rest;
                go.transform.localScale = Vector3.one * s;
                go.AddComponent<MeshFilter>().sharedMesh = variants[vi];
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                Transform halo = null;
                if (haloMeshes[vi] != null)
                {
                    var hg = new GameObject("Halo");
                    hg.transform.SetParent(transform, false);
                    hg.AddComponent<MeshFilter>().sharedMesh = haloMeshes[vi];
                    var hr = hg.AddComponent<MeshRenderer>();
                    hr.sharedMaterial = haloMaterial;
                    hr.shadowCastingMode = ShadowCastingMode.Off;
                    hr.receiveShadows = false;
                    hr.lightProbeUsage = LightProbeUsage.Off;
                    hr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    halo = hg.transform;
                }
                items.Add(new Item
                {
                    t = go.transform, halo = halo, size = s, flat = flatVariant[vi], rest = rest,
                    parallax = R(parallax.x, parallax.y), drift = new Vector2(R(-1f, 1f), R(-1f, 1f)) * drift,
                    axis = new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f)).normalized, spin = R(spin.x, spin.y) * (rng.Next(2) == 0 ? -1f : 1f),
                    bob = R(0.15f, 0.45f), phase = R(0f, 10f),
                });
            }
        }

        static Quaternion Random(System.Random rng) =>
            Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f);

        // a unit quad facing the camera (local XY), uv 0..1, the halo colour in its vertices (the glow material is white)
        Mesh HaloQuad(Color c)
        {
            c.a = haloAlpha;
            var m = new Mesh { name = "Halo" };
            m.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            m.SetColors(new List<Color> { c, c, c, c });
            m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one);
            m.UploadMeshData(true);
            return m;
        }

        List<Mesh> Variants(System.Random rng, out bool[] flat, out Color[] halo)
        {
            var list = new List<Mesh>();
            var flags = new List<bool>();
            var halos = new List<Color>();
            void Add(Mesh m, bool f, Color h = default) { list.Add(m); flags.Add(f); halos.Add(h); meshes.Add(m); }
            switch (world)
            {
                case CurveWorld.Donut:
                    for (int k = 0; k < 6; k++) Add(QuestProps.Donut(k, seed * 31 + k), false);
                    break;
                case CurveWorld.Noel:
                {
                    var kinds = new[] { QuestProps.Noel.Snowflake, QuestProps.Noel.Lights, QuestProps.Noel.Star, QuestProps.Noel.Snowman, QuestProps.Noel.Cane, QuestProps.Noel.Gift,
                                        QuestProps.Noel.Ornament, QuestProps.Noel.Lights, QuestProps.Noel.Holly, QuestProps.Noel.Snowflake, QuestProps.Noel.Tree, QuestProps.Noel.Star, QuestProps.Noel.Ornament };
                    for (int k = 0; k < kinds.Length; k++)
                    {
                        QuestProps.Noel kind = kinds[k];
                        bool solid = kind == QuestProps.Noel.Gift || kind == QuestProps.Noel.Ornament || kind == QuestProps.Noel.Tree;
                        Add(QuestProps.NoelProp(kind, seed * 17 + k), !solid, QuestProps.NoelGlow(kind, seed * 17 + k));
                    }
                    break;
                }
                case CurveWorld.Blocks:
                    for (int k = 0; k < 7; k++) Add(QuestProps.Tetromino(k, QuestProps.BlockPaint[(k + seed) % QuestProps.BlockPaint.Length], seed * 13 + k), false);
                    break;
                case CurveWorld.Paper:
                    for (int k = 0; k < 4; k++) Add(QuestProps.PaperCloud(seed * 7 + k), true);
                    Add(QuestProps.PaperPlanet(seed, true), true);
                    Add(QuestProps.PaperStar(seed + 1), true);
                    Add(QuestProps.PaperPlanet(seed + 2, false), true);
                    Add(QuestProps.PaperStar(seed + 3), true);
                    break;
                default:
                    Add(QuestProps.Island("curve", seed), false);
                    break;
            }
            flat = flags.ToArray();
            halo = halos.ToArray();
            return list;
        }

        void OnDestroy()
        {
            foreach (Mesh m in meshes) if (m != null) Destroy(m);
        }

        // a prop's rough screen radius per unit of scale (the meshes are ~1 unit round)
        const float Radius = 1.15f;

        void UpdateField()
        {
            if (cam == null) return;
            float h = cam.orthographicSize * 2f, w = h * Mathf.Max(cam.aspect, 0.4f);
            field = new Vector2(Mathf.Max(field.x, w + scale.y * 4f), Mathf.Max(field.y, h + scale.y * 4f));
        }

        void LateUpdate()
        {
            if (cam == null) return;
            UpdateField();
            Transform rig = cam.transform.parent != null ? cam.transform.parent : cam.transform;
            Vector3 rigPos = rig.position;
            Vector3 d = hasLast ? cam.transform.InverseTransformVector(rigPos - lastRig) : Vector3.zero;
            lastRig = rigPos;
            hasLast = true;
            float dt = Time.deltaTime, time = Time.time;
            Vector2 half = field * 0.5f;
            float viewHalfW = cam.orthographicSize * cam.aspect;
            for (int i = 0; i < items.Count; i++)
            {
                Item it = items[i];
                Vector3 p = it.t.localPosition;
                p.x += -d.x * it.parallax + it.drift.x * dt;
                p.y += -d.y * it.parallax + it.drift.y * dt + Mathf.Cos(time * 0.7f + it.phase) * it.bob * dt;
                bool wrapped = false;
                if (p.x > half.x) { p.x -= field.x; wrapped = true; } else if (p.x < -half.x) { p.x += field.x; wrapped = true; }
                if (p.y > half.y) { p.y -= field.y; wrapped = true; } else if (p.y < -half.y) { p.y += field.y; wrapped = true; }
                // big props drift out of the middle band (the track's) while on screen
                if (clearMiddle > 0f && it.size > scale.x + (scale.y - scale.x) * 0.4f)
                {
                    float band = viewHalfW * clearMiddle;
                    if (Mathf.Abs(p.x) < band) p.x += Mathf.Sign(p.x == 0f ? 1f : p.x) * dt * 1.5f;
                }
                // props never pile up: a soft push away from any neighbour they overlap
                for (int j = 0; j < items.Count; j++)
                {
                    if (j == i) continue;
                    Vector3 q = items[j].t.localPosition;
                    Vector2 dv = new Vector2(p.x - q.x, p.y - q.y);
                    float dist = dv.magnitude, need = (it.size + items[j].size) * Radius;
                    if (dist >= need) continue;
                    if (dist < 0.01f) dv = new Vector2(i < j ? -1f : 1f, 0.3f); else dv /= dist;
                    float push = Mathf.Min(need - dist, 6f) * dt * 0.9f;
                    p.x += dv.x * push;
                    p.y += dv.y * push;
                }
                if (wrapped) it.phase += 1.7f;
                it.t.localPosition = p;
                if (it.halo != null)
                {
                    // just behind the prop, always facing us; breathes a little like a lamp
                    it.halo.localPosition = new Vector3(p.x, p.y, p.z + it.size * 0.9f);
                    it.halo.localScale = Vector3.one * (it.size * haloScale * (1f + 0.07f * Mathf.Sin(time * 2.3f + it.phase * 3f)));
                }
                if (it.flat)
                    it.t.localRotation = it.rest * Quaternion.Euler(Mathf.Sin(time * 0.6f + it.phase) * 9f, Mathf.Sin(time * 0.45f + it.phase * 1.3f) * 14f, Mathf.Sin(time * 0.35f + it.phase) * 6f + time * it.spin * 0.15f);
                else
                    it.t.localRotation = Quaternion.AngleAxis(it.spin * dt, it.axis) * it.t.localRotation;
                items[i] = it;
            }
        }
    }
}
