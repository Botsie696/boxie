using UnityEngine;

/// <summary>
/// Keeps an Emoji Squad character's face alive all the time (shop, menus, runs): the mouth opens and closes in its mood's
/// rhythm, the brow bobs / twitches, tears roll (or fly, laughing), steam puffs rise, sparks twinkle, the floating gloved
/// hands bob / punch / wave and the hat bounces. Bones come from the Blender kit (emoji_chars.py): Mouth, Brow, Tongue,
/// Blower, Tear_1..4, Steam_1..2, Spark_1..3, Hand_L / Hand_R, Hat - each optional. Rest poses are cached at Awake and every
/// offset is measured in the character's own up / out / side directions (found per bone from the model), so the FBX bone
/// axes never matter. Runs in LateUpdate after the eye / blink code, which never touches these bones.
/// </summary>
[DefaultExecutionOrder(200)]
public class EmojiFace : MonoBehaviour
{
    public enum Mood { Grin, Laugh, Rage, Cry, Zany, Party, Smirk, Star, Volt }

    [Tooltip("The FBX instance (its up = the character's up, its forward = out of the face).")]
    public Transform model;
    public Mood mood = Mood.Grin;
    [Range(0f, 2f)] public float energy = 1f;
    [Tooltip("Animation speed (1 = as designed).")]
    public float speed = 1f;

    class B
    {
        public Transform t;
        public Vector3 pos, scale;
        public Quaternion rot;
        public Vector3 up, out_, side;     // character directions in the bone's PARENT space (for position offsets)
        public int upAxis, outAxis;        // the bone's own local axis nearest the character's up / out (for scale)
        public Vector3 spinAxis;           // the bone's local axis nearest the face normal (for in-plane tilts)
    }

    B mouth, brow, tongue, blower, hat, handL, handR;
    B[] tears, steams, sparks;
    float t0, phase;

    void Awake()
    {
        if (model == null) model = transform;
        mouth = Find("Mouth"); brow = Find("Brow"); tongue = Find("Tongue"); blower = Find("Blower"); hat = Find("Hat");
        handL = Find("Hand_L"); handR = Find("Hand_R");
        tears = new[] { Find("Tear_1"), Find("Tear_2"), Find("Tear_3"), Find("Tear_4") };
        steams = new[] { Find("Steam_1"), Find("Steam_2") };
        sparks = new[] { Find("Spark_1"), Find("Spark_2"), Find("Spark_3") };
        phase = Random.value * 10f;
    }

    B Find(string name)
    {
        Transform t = null;
        foreach (Transform c in model.GetComponentsInChildren<Transform>(true)) if (c.name == name) { t = c; break; }
        if (t == null) return null;
        var b = new B { t = t, pos = t.localPosition, rot = t.localRotation, scale = t.localScale };
        Transform p = t.parent != null ? t.parent : t;
        b.up = p.InverseTransformDirection(model.up).normalized;
        b.out_ = p.InverseTransformDirection(model.forward).normalized;
        b.side = p.InverseTransformDirection(model.right).normalized;
        b.upAxis = Axis(t.InverseTransformDirection(model.up));
        b.outAxis = Axis(t.InverseTransformDirection(model.forward));
        Vector3 f = t.InverseTransformDirection(model.forward);
        b.spinAxis = AxisVec(f);
        return b;
    }

    static int Axis(Vector3 v)
    {
        v = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        return v.x >= v.y && v.x >= v.z ? 0 : v.y >= v.z ? 1 : 2;
    }

    static Vector3 AxisVec(Vector3 v)
    {
        int a = Axis(v);
        float s = Mathf.Sign(a == 0 ? v.x : a == 1 ? v.y : v.z);
        return a == 0 ? new Vector3(s, 0f, 0f) : a == 1 ? new Vector3(0f, s, 0f) : new Vector3(0f, 0f, s);
    }

    static Vector3 Scaled(Vector3 rest, int axis, float k)
    {
        rest[axis] *= k;
        return rest;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime > 0f ? Time.deltaTime : Time.unscaledDeltaTime;
        t0 += dt * speed;
        float t = t0 + phase;
        float e = energy;

        // ---- mouth
        if (mouth != null)
        {
            float open, wide = 1f;
            switch (mood)
            {
                case Mood.Laugh: open = 0.72f + 0.42f * Mathf.Abs(Mathf.Sin(t * 9f)) * (0.6f + 0.4f * Mathf.Sin(t * 1.3f)); break;
                case Mood.Rage: open = 1f + 0.05f * Mathf.Sin(t * 37f); wide = 1f + 0.06f * Mathf.Sin(t * 29f); break;
                case Mood.Cry: open = 0.85f + 0.22f * Mathf.Sin(t * 5.5f) + 0.07f * Mathf.Sin(t * 19f); wide = 1f + 0.05f * Mathf.Sin(t * 11f); break;
                case Mood.Party: open = 0.7f + 0.5f * Mathf.Max(0f, Mathf.Sin(t * 4.2f)); break;
                case Mood.Zany: open = 0.85f + 0.25f * Mathf.Abs(Mathf.Sin(t * 3.1f)); wide = 1f + 0.08f * Mathf.Sin(t * 2.3f); break;
                case Mood.Smirk: open = 0.92f + 0.1f * Mathf.Sin(t * 1.6f); wide = 1f + 0.05f * Mathf.Sin(t * 0.9f); break;
                case Mood.Star: open = 0.9f + 0.22f * Mathf.Abs(Mathf.Sin(t * 2.6f)); break;
                case Mood.Volt: open = 0.9f + 0.16f * Mathf.Abs(Mathf.Sin(t * 6f)) + (Mathf.Sin(t * 23f) > 0.97f ? 0.15f : 0f); break;
                default: open = 0.92f + 0.14f * Mathf.Sin(t * 2.2f); break;
            }
            open = Mathf.LerpUnclamped(1f, open, e);
            Vector3 s = Scaled(mouth.scale, mouth.upAxis, open);
            int sideAxis = 3 - mouth.upAxis - mouth.outAxis;
            if (sideAxis >= 0 && sideAxis <= 2) s = Scaled(s, sideAxis, Mathf.LerpUnclamped(1f, wide, e));
            mouth.t.localScale = s;
            float shake = mood == Mood.Rage ? 0.006f * Mathf.Sin(t * 41f) * e : 0f;
            mouth.t.localPosition = mouth.pos + mouth.side * shake;
        }

        // ---- brow
        if (brow != null)
        {
            float lift, tilt;
            switch (mood)
            {
                case Mood.Rage: lift = -0.012f + 0.01f * Mathf.Sin(t * 17f); tilt = 3f * Mathf.Sin(t * 13f); break;
                case Mood.Smirk: lift = 0.02f * Mathf.Max(0f, Mathf.Sin(t * 1.4f)); tilt = 9f * Mathf.Sin(t * 0.7f); break;
                case Mood.Cry: lift = 0.015f * Mathf.Sin(t * 3f); tilt = 4f * Mathf.Sin(t * 5.5f); break;
                case Mood.Laugh: lift = 0.025f * Mathf.Abs(Mathf.Sin(t * 9f)); tilt = 0f; break;
                case Mood.Zany: lift = 0.03f * Mathf.Sin(t * 2.4f); tilt = 12f * Mathf.Sin(t * 1.7f); break;
                default: lift = 0.022f * Mathf.Sin(t * 2f) + (Mathf.Repeat(t, 4.3f) < 0.35f ? 0.03f : 0f); tilt = 3f * Mathf.Sin(t * 1.1f); break;
            }
            brow.t.localPosition = brow.pos + brow.up * (lift * e);
            brow.t.localRotation = brow.rot * Quaternion.AngleAxis(tilt * e, brow.spinAxis);
        }

        // ---- tongue wag, party horn
        if (tongue != null) tongue.t.localRotation = tongue.rot * Quaternion.AngleAxis(Mathf.Sin(t * 6.5f) * 22f * e, tongue.spinAxis);
        if (blower != null)
        {
            float u = Mathf.Max(0f, Mathf.Sin(t * 4.2f));
            blower.t.localScale = Scaled(blower.scale, 1, Mathf.Lerp(0.35f, 1.05f, u));   // bone Y = along the horn (Blender bone axis)
        }

        // ---- tears: roll down (crying) / fly out sideways (laughing)
        for (int i = 0; i < tears.Length; i++)
        {
            B b = tears[i];
            if (b == null) continue;
            float u = Mathf.Repeat(t * (mood == Mood.Laugh ? 0.9f : 0.55f) + i * 0.27f, 1f);
            if (mood == Mood.Laugh)
            {
                float side = (i % 2 == 0) ? -1f : 1f;
                b.t.localPosition = b.pos + b.side * (side * 0.28f * u) + b.up * (0.12f * Mathf.Sin(Mathf.PI * u) - 0.14f * u * u);
                b.t.localScale = b.scale * Mathf.Clamp01(1.2f - u) * Mathf.Clamp01(u * 8f);
            }
            else
            {
                b.t.localPosition = b.pos - b.up * (0.42f * u * u + 0.04f * u);
                b.t.localScale = b.scale * (Mathf.Clamp01(u * 6f) * (1f - 0.35f * u)) * (u > 0.92f ? (1f - u) / 0.08f : 1f);
            }
        }

        // ---- steam puffs: rise, swell, pop
        for (int i = 0; i < steams.Length; i++)
        {
            B b = steams[i];
            if (b == null) continue;
            float u = Mathf.Repeat(t * 0.8f + i * 0.5f, 1f);
            b.t.localPosition = b.pos + b.up * (0.34f * u) + b.side * (0.05f * Mathf.Sin(u * 9f + i));
            float sc = u < 0.85f ? 0.35f + 0.9f * u : (1f - u) / 0.15f * 1.1f;
            b.t.localScale = b.scale * sc;
        }

        // ---- sparks: twinkle (Star) / crackle (Volt)
        for (int i = 0; i < sparks.Length; i++)
        {
            B b = sparks[i];
            if (b == null) continue;
            float k;
            if (mood == Mood.Volt) k = Mathf.PerlinNoise(t * 6f, i * 3.1f) > 0.45f ? 0.7f + 0.6f * Mathf.PerlinNoise(t * 18f, i) : 0.15f;
            else k = 0.35f + 0.75f * Mathf.Abs(Mathf.Sin(t * 2.7f + i * 2.1f));
            b.t.localScale = b.scale * k;
            b.t.localRotation = b.rot * Quaternion.AngleAxis(t * 90f * (i % 2 == 0 ? 1f : -1f), b.spinAxis);
            b.t.localPosition = b.pos + b.up * (0.03f * Mathf.Sin(t * 1.9f + i));
        }

        // ---- floating gloved hands
        Hand(handL, -1f, t, e);
        Hand(handR, 1f, t, e);

        // ---- hat: a bounce on the beat, a little tilt
        if (hat != null)
        {
            float beat = Mathf.Abs(Mathf.Sin(t * (mood == Mood.Party ? 4.2f : 2.2f)));
            hat.t.localPosition = hat.pos + hat.up * (0.025f * beat * e);
            hat.t.localRotation = hat.rot * Quaternion.AngleAxis(Mathf.Sin(t * 2.2f) * 5f * e, hat.spinAxis);
        }
    }

    void Hand(B b, float side, float t, float e)
    {
        if (b == null) return;
        Vector3 p = b.pos;
        Quaternion r = b.rot;
        switch (mood)
        {
            case Mood.Rage:   // alternating jabs at the camera + a tremble
                float jab = Mathf.Max(0f, Mathf.Sin(t * 5f + (side > 0f ? Mathf.PI : 0f)));
                p += b.out_ * (0.14f * jab * jab) + b.up * (0.012f * Mathf.Sin(t * 31f));
                break;
            case Mood.Party:  // hands up, waving
                p += b.up * (0.05f * Mathf.Sin(t * 4.2f + side));
                r *= Quaternion.AngleAxis(Mathf.Sin(t * 6f + side) * 25f, b.spinAxis);
                break;
            case Mood.Laugh:  // slapping its sides
                p += b.side * (-side * 0.05f * Mathf.Abs(Mathf.Sin(t * 9f))) + b.up * (0.02f * Mathf.Sin(t * 9f));
                break;
            case Mood.Star:   // squishing its cheeks
                p += b.side * (-side * 0.03f * Mathf.Abs(Mathf.Sin(t * 2.6f)));
                break;
            default:          // a lazy float, a wave now and then
                p += b.up * (0.035f * Mathf.Sin(t * 2f + side * 0.9f));
                float wave = Mathf.Repeat(t + (side > 0f ? 2.6f : 0f), 6f);
                if (wave < 1.1f) r *= Quaternion.AngleAxis(Mathf.Sin(wave * 14f) * 28f * (1f - wave / 1.1f), b.spinAxis);
                break;
        }
        b.t.localPosition = Vector3.LerpUnclamped(b.pos, p, e);
        b.t.localRotation = Quaternion.SlerpUnclamped(b.rot, r, e);
    }

}
