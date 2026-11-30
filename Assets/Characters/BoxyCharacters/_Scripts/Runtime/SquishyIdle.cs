// Gives a static (unrigged) model life: a soft squash-and-stretch bounce, a little wobble and an emission pulse.
// Put it on the root; it animates "body" (the model child), never the root, so runner code keeps control.
using UnityEngine;

namespace Boxy
{
    public class SquishyIdle : MonoBehaviour
    {
        public Transform body;
        public float bounceSpeed = 5.5f;
        public float squash = 0.06f;
        public float hop = 0.035f;
        public float wobbleAngle = 4f;

        [Header("Glow pulse (emission on the body material)")]
        public Color glow = new Color(1f, 0.95f, 0.9f);
        public Vector2 glowRange = new Vector2(0.08f, 0.22f);
        public float glowSpeed = 2f;

        Vector3 restPos, restScale; Quaternion restRot;
        MaterialPropertyBlock mpb; Renderer[] rends;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            if (body == null && transform.childCount > 0) body = transform.GetChild(0);
            if (body == null) { enabled = false; return; }
            restPos = body.localPosition; restScale = body.localScale; restRot = body.localRotation;
            rends = System.Array.FindAll(body.GetComponentsInChildren<Renderer>(), r => r.GetComponent<ProceduralCape>() == null); mpb = new MaterialPropertyBlock();
        }

        void Update()
        {
            float t = Time.time;
            float s = Mathf.Sin(t * bounceSpeed);
            float up = Mathf.Abs(s);                                 // two hops per cycle
            body.localScale = Vector3.Scale(restScale, new Vector3(1f + squash * (1f - up), 1f - squash * (1f - up) + squash * up * 0.5f, 1f + squash * (1f - up)));
            body.localPosition = restPos + Vector3.up * hop * up;
            body.localRotation = restRot * Quaternion.Euler(Mathf.Sin(t * bounceSpeed * 0.5f) * wobbleAngle * 0.5f, 0f, Mathf.Sin(t * bounceSpeed * 0.5f + 1f) * wobbleAngle);

            float g = Mathf.Lerp(glowRange.x, glowRange.y, Mathf.Sin(t * glowSpeed) * 0.5f + 0.5f);
            foreach (var r in rends) { r.GetPropertyBlock(mpb); mpb.SetColor(EmissionId, glow * g); r.SetPropertyBlock(mpb); }
        }
    }
}
