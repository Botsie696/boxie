using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    /// <summary>Curve level: the runner bursting into little tumbling cubes (pooled, no physics).</summary>
    [DisallowMultipleComponent]
    public class CurveShards : MonoBehaviour
    {
        public Material material;
        public Color colourA = new Color(1f, 0.79f, 0.15f, 1f);
        public Color colourB = new Color(1f, 0.55f, 0.2f, 1f);
        public int count = 16;
        public float life = 1.1f;
        public float size = 0.22f;
        public float burstSpeed = 6f;
        public float gravity = 22f;

        Transform[] shards;
        Vector3[] vel, axis;
        float[] spin;
        float startTime = -10f;

        void Awake()
        {
            Mesh a = CurveMeshes.Box(colourA), b = CurveMeshes.Box(colourB);
            shards = new Transform[count];
            vel = new Vector3[count];
            axis = new Vector3[count];
            spin = new float[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Shard");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = i % 3 == 0 ? b : a;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                shards[i] = go.transform;
            }
        }

        public void Burst(Vector3 at, Vector3 impulse)
        {
            startTime = Time.time;
            for (int i = 0; i < shards.Length; i++)
            {
                Transform t = shards[i];
                t.gameObject.SetActive(true);
                t.position = at + Random.insideUnitSphere * 0.25f;
                t.rotation = Random.rotation;
                t.localScale = Vector3.one * size * Random.Range(0.7f, 1.3f);
                vel[i] = impulse + Random.onUnitSphere * burstSpeed * Random.Range(0.5f, 1f) + Vector3.up * 2f;
                axis[i] = Random.onUnitSphere;
                spin[i] = Random.Range(360f, 900f);
            }
        }

        public void Clear()
        {
            startTime = -10f;
            if (shards == null) return;
            foreach (Transform t in shards) if (t != null) t.gameObject.SetActive(false);
        }

        void Update()
        {
            float age = Time.time - startTime;
            if (age > life + 0.1f) { if (age < life + 1f) Clear(); return; }
            float dt = Time.deltaTime;
            float shrink = Mathf.Clamp01(1f - Mathf.Max(0f, age - life * 0.6f) / (life * 0.4f));
            for (int i = 0; i < shards.Length; i++)
            {
                Transform t = shards[i];
                vel[i] += Vector3.down * gravity * dt;
                vel[i] *= 1f - 0.6f * dt;
                t.position += vel[i] * dt;
                t.rotation = Quaternion.AngleAxis(spin[i] * dt, axis[i]) * t.rotation;
                if (shrink < 1f) t.localScale = Vector3.one * size * shrink;
            }
        }
    }
}
