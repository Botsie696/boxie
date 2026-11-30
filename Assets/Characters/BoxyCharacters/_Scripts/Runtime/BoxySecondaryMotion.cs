// Extra procedural life layered on top of the baked Idle/Run clips (runs in LateUpdate, after the Animator).
//   * Ear twitches: every few seconds one ear flicks quickly and settles.
//   * Mane / hair / crest: a slow, offset wobble down each chain so it never moves in lock-step.
//   * Breathing: a tiny squash-and-stretch on the Root bone.
using System.Collections.Generic;
using UnityEngine;

namespace Boxy
{
    [DisallowMultipleComponent]
    public class BoxySecondaryMotion : MonoBehaviour
    {
        [Header("Ears")]
        public float earTwitchAngle = 18f;
        public Vector2 earTwitchInterval = new Vector2(1.5f, 4f);
        public float earSway = 4f;

        [Header("Mane / hair / crest")]
        public float maneWobble = 5f;
        public float maneSpeed = 2.4f;

        [Header("Breathing")]
        public float breathAmount = 0.015f;
        public float breathSpeed = 2.2f;

        readonly List<Transform> ears = new List<Transform>();
        readonly List<Transform> mane = new List<Transform>();
        Transform root; Vector3 rootBase, rootLast;
        readonly Dictionary<Transform, Quaternion> baseRot = new Dictionary<Transform, Quaternion>(), lastRot = new Dictionary<Transform, Quaternion>();

        // the Animator may or may not write a bone this frame: only take a new base when it did
        void Offset(Transform b, Quaternion off)
        {
            if (!lastRot.TryGetValue(b, out var last) || b.localRotation != last) baseRot[b] = b.localRotation;
            b.localRotation = baseRot[b] * off; lastRot[b] = b.localRotation;
        }
        float[] earTwitch; float nextTwitch;

        void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("Ear_")) ears.Add(t);
                else if (n.StartsWith("Mane") || n.StartsWith("Hair") || n.StartsWith("Crest")) mane.Add(t);
                else if (n == "Root" && root == null) root = t;
            }
            earTwitch = new float[ears.Count];
            nextTwitch = Time.time + Random.Range(earTwitchInterval.x, earTwitchInterval.y);
        }

        void LateUpdate()
        {
            float t = Time.time, dt = Time.deltaTime;

            if (ears.Count > 0 && t >= nextTwitch)
            {
                earTwitch[Random.Range(0, ears.Count)] = 1f;
                nextTwitch = t + Random.Range(earTwitchInterval.x, earTwitchInterval.y);
            }
            for (int i = 0; i < ears.Count; i++)
            {
                earTwitch[i] = Mathf.Max(0f, earTwitch[i] - dt * 4f);
                float flick = Mathf.Sin(earTwitch[i] * Mathf.PI * 3f) * earTwitch[i] * earTwitchAngle;
                float sway = Mathf.Sin(t * 1.7f + i * 1.3f) * earSway;
                float side = ears[i].name.Contains("_L") ? 1f : -1f;
                Offset(ears[i], Quaternion.Euler(sway, 0f, (flick + sway * 0.5f) * side));
            }

            for (int i = 0; i < mane.Count; i++)
            {
                // deeper links (…_02, …_03) swing more and lag behind
                char last = mane[i].name[mane[i].name.Length - 1];
                float depth = char.IsDigit(last) ? (last - '0') : 1f;
                float phase = i * 0.45f + depth * 0.6f;
                float a = Mathf.Sin(t * maneSpeed + phase) * maneWobble * (0.5f + depth * 0.35f);
                Offset(mane[i], Quaternion.Euler(a, 0f, a * 0.4f));
            }

            if (root != null)
            {
                float b = Mathf.Sin(t * breathSpeed) * breathAmount;
                if (root.localScale != rootLast) rootBase = root.localScale;
                root.localScale = rootLast = Vector3.Scale(rootBase, new Vector3(1f - b * 0.5f, 1f + b, 1f - b * 0.5f));
            }
        }
    }
}
