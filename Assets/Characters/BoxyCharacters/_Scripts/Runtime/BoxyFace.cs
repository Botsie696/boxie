// BoxyFace - drives the face of any Boxy character prefab.
//   * Expressions: SetExpression("Happy" | "Angry" | "Sad" | "Surprised" | "Sleepy", weight) - blends the matching
//     blendshape on every face mesh (Lids*, Face, Mouth). ClearExpression() returns to neutral.
//   * Blink(): uses the "Blink" blendshape (lids close), or squashes the eye discs if a character has none.
//     Auto-blinks every 2-5 s when autoBlink is on.
//   * Look(dir): slides the pupils (dir.x = right, dir.y = up, -1..1) inside pupilRange; small random drift keeps it alive.
//   * Talk(amount 0..1): opens the mouth ("Talk" blendshape) - characters with a Mouth mesh.
//   * totem: the Totem3D transform. Rotate it to move the whole face to another cube face (your existing eye code).
using System.Collections.Generic;
using UnityEngine;

namespace Boxy
{
    [DisallowMultipleComponent]
    public class BoxyFace : MonoBehaviour
    {
        [Header("Wiring (auto-filled by AutoWire / Tools > Boxy)")]
        public Transform totem;
        public Transform[] eyeWhites;
        public Transform[] pupils;
        public SkinnedMeshRenderer[] faceMeshes;

        [Header("Pupils")]
        [Tooltip("Max pupil slide in metres (from the character's info file).")]
        public float pupilRange = 0.05f;
        [Tooltip("Flip if pupils move the wrong way horizontally.")]
        public float lookSignX = 1f;
        public float lookSpeed = 14f;
        [Range(0f, 1f)] public float idleDrift = 0.15f;

        [Header("Blink")]
        public bool autoBlink = true;
        public Vector2 blinkInterval = new Vector2(2f, 5f);
        public float blinkDuration = 0.14f;

        [Header("Expressions")]
        public float expressionFade = 0.15f;

        readonly Dictionary<string, float> target = new Dictionary<string, float>();
        readonly Dictionary<string, float> current = new Dictionary<string, float>();
        Vector3[] pupilRest;
        Vector3[] eyeRestScale;
        Vector2 look, lookTarget;
        float nextBlink, blinkT = -1f, talk;
        bool hasBlinkShape;

        public static readonly string[] Expressions = { "Happy", "Angry", "Sad", "Surprised", "Sleepy" };

        void Reset() { AutoWire(); }

        public void AutoWire()
        {
            totem = FindDeep(transform, "Totem3D");
            var whites = new List<Transform>(); var pups = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "EyeWhite" || t.name.StartsWith("EyeWhite_")) whites.Add(t);
                if (t.name == "Pupil" || t.name.StartsWith("Pupil_")) pups.Add(t);
            }
            eyeWhites = whites.ToArray(); pupils = pups.ToArray();
            var fm = new List<SkinnedMeshRenderer>();
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0) fm.Add(r);
            faceMeshes = fm.ToArray();
        }

        static Transform FindDeep(Transform p, string n)
        {
            foreach (var t in p.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        void Awake()
        {
            if (faceMeshes == null || faceMeshes.Length == 0) AutoWire();
            pupilRest = new Vector3[pupils.Length];
            for (int i = 0; i < pupils.Length; i++) pupilRest[i] = pupils[i].localPosition;
            eyeRestScale = new Vector3[eyeWhites.Length];
            for (int i = 0; i < eyeWhites.Length; i++) eyeRestScale[i] = eyeWhites[i].localScale;
            foreach (var r in faceMeshes)
                if (r.sharedMesh.GetBlendShapeIndex("Blink") >= 0) hasBlinkShape = true;
            nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
        }

        // ------------------------------------------------------------------ public API
        public void SetExpression(string name, float weight = 1f)
        {
            foreach (var e in Expressions) target[e] = 0f;
            if (!string.IsNullOrEmpty(name)) target[name] = Mathf.Clamp01(weight);
        }

        public void AddExpression(string name, float weight) { target[name] = Mathf.Clamp01(weight); }
        public void ClearExpression() { SetExpression(null); }
        public void Blink() { blinkT = 0f; }
        public void Look(Vector2 dir) { lookTarget = Vector2.ClampMagnitude(dir, 1f); }
        public void Talk(float amount) { talk = Mathf.Clamp01(amount); }

        /// Set any blendshape directly (0..1) on all face meshes, e.g. SetShape("Talk", 0.5f).
        public void SetShape(string shape, float w01)
        {
            foreach (var r in faceMeshes)
            {
                int i = r.sharedMesh.GetBlendShapeIndex(shape);
                if (i >= 0) r.SetBlendShapeWeight(i, w01 * 100f);
            }
        }

        // ------------------------------------------------------------------ update
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            // expressions
            float k = expressionFade <= 0 ? 1f : Mathf.Clamp01(dt / expressionFade);
            foreach (var kv in target)
            {
                current.TryGetValue(kv.Key, out var c);
                c = Mathf.Lerp(c, kv.Value, k);
                current[kv.Key] = c;
            }
            foreach (var kv in current) SetShape(kv.Key, kv.Value);
            SetShape("Talk", talk);

            // blink
            if (autoBlink && Time.time >= nextBlink && blinkT < 0f) { Blink(); nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y); }
            float b = 0f;
            if (blinkT >= 0f)
            {
                blinkT += dt;
                float u = blinkT / blinkDuration;
                b = u < 0.5f ? u * 2f : 2f - u * 2f;
                if (u >= 1f) { blinkT = -1f; b = 0f; }
            }
            if (hasBlinkShape) SetShape("Blink", b);
            else
                for (int i = 0; i < eyeWhites.Length; i++)
                {
                    var s = eyeRestScale[i]; s.y *= Mathf.Lerp(1f, 0.05f, b);
                    eyeWhites[i].localScale = s;
                }

            // pupils
            Vector2 drift = idleDrift > 0 ? new Vector2(Mathf.PerlinNoise(Time.time * 0.4f, 1.3f) - 0.5f, Mathf.PerlinNoise(2.7f, Time.time * 0.35f) - 0.5f) * idleDrift : Vector2.zero;
            look = Vector2.Lerp(look, lookTarget + drift, Mathf.Clamp01(dt * lookSpeed));
            var off = new Vector3(look.x * lookSignX, look.y, 0f) * pupilRange;
            for (int i = 0; i < pupils.Length; i++) pupils[i].localPosition = pupilRest[i] + off;
        }
    }
}
