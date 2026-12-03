using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Scene 3.13 tutorial: the guide buddy's body - a small rounded cube with big eyes, cheeks, a mouth, two feet and a
/// springy antenna, built from procedural meshes (nothing imported). Tut313Buddy places Root on the track (position =
/// the contact point on a face, up = that face's normal, forward = the way it travels); this class only animates the
/// parts under it: hopping with squash and stretch, stepping feet, blinking, eyes that follow a point, facing, moods
/// (idle, happy, worried, shocked) and one-shot moves (hop, spin, wave). Everything runs on the dt it is given
/// (unscaled), so the buddy stays alive while the tutorial freezes or slows time.
///
/// The body and the antenna ball also carry a second material: a see-through silhouette drawn only where the track
/// hides them (Tut313/Silhouette), so the buddy can still be seen on the bottom or the back of a beam.
/// </summary>
public class Tut313BuddyRig
{
    public enum Mood { Idle, Happy, Worried, Shocked }

    public readonly Transform Root;
    readonly Transform yaw, body, eyeL, eyeR, pupilL, pupilR, glintL, glintR, cheekL, cheekR, smile, mouthO, footL, footR, stalk, ball;
    readonly List<Object> owned = new List<Object>();
    readonly Material mBody, mWhite, mDark, mCheek, mBall, mFoot, mSil;
    readonly Color cheekBase;
    public readonly float Size;   // body edge, world units
    public Mesh CubeMesh { get; }

    const float FootH = 0.12f;    // body units
    static readonly Vector3 EyeL = new Vector3(-0.2f, 0.6f, 0.45f), EyeR = new Vector3(0.2f, 0.6f, 0.45f);

    float yawAngle;
    bool yawInit;
    float blinkT, nextBlink = 1.5f;
    float eyeScale = 1f, pupilScale = 1f, squint = 1f, smileAmt = 0.45f, oAmt, cheekGlow;
    Vector2 gaze;
    float hopT = -1f, hopStrength, spinT = -1f, waveT = -1f, landT = -1f;
    Vector3 ballPos, ballVel;
    bool ballInit;
    float appear = 1f;

    /// <summary>Height of the body above its feet right now, 0..1 of a full one-shot hop (for the contact shadow).</summary>
    public float Air { get; private set; }

    public Tut313BuddyRig(Transform parent, float size, Color bodyColor, Color cheekColor, Color silhouette)
    {
        Size = size;
        cheekBase = cheekColor;
        Shader toon = Shader.Find("Tut313/Toon"), sil = Shader.Find("Tut313/Silhouette");

        mBody = Mat(toon, bodyColor, Color.black, 0.55f);
        mWhite = Mat(toon, Color.white, new Color(0.35f, 0.35f, 0.35f), 0.1f);
        mDark = Mat(toon, new Color(0.08f, 0.07f, 0.12f), Color.black, 0.15f);
        mCheek = Mat(toon, cheekColor, cheekColor * 0.25f, 0f);
        mBall = Mat(toon, Color.Lerp(cheekColor, Color.white, 0.25f), cheekColor * 0.6f, 0.3f);
        mFoot = Mat(toon, Color.Lerp(bodyColor, Color.black, 0.25f), Color.black, 0.3f);
        if (sil != null) { mSil = new Material(sil) { name = "Tut313Sil", hideFlags = HideFlags.DontSave }; mSil.SetColor("_Color", silhouette); owned.Add(mSil); }

        CubeMesh = RoundedCube(6, 0.24f);
        Mesh sphere = Sphere(14, 10);
        Mesh cyl = Cylinder(10);
        Mesh arc = SmileArc(12, 6, 0.22f);
        owned.Add(CubeMesh); owned.Add(sphere); owned.Add(cyl); owned.Add(arc);

        var rootGo = new GameObject("Tut313BuddyRig");
        rootGo.transform.SetParent(parent, false);
        Root = rootGo.transform;
        yaw = Child("Yaw", Root);
        body = Child("Body", yaw);

        Part("BodyMesh", body, CubeMesh, mBody, new Vector3(0f, 0.5f, 0f), Vector3.one, true);
        eyeL = Part("EyeL", body, sphere, mWhite, EyeL, new Vector3(0.3f, 0.34f, 0.16f), false);
        eyeR = Part("EyeR", body, sphere, mWhite, EyeR, new Vector3(0.3f, 0.34f, 0.16f), false);
        pupilL = Part("PupilL", body, sphere, mDark, EyeL, Vector3.one * 0.1f, false);
        pupilR = Part("PupilR", body, sphere, mDark, EyeR, Vector3.one * 0.1f, false);
        glintL = Part("GlintL", body, sphere, mWhite, EyeL, Vector3.one * 0.05f, false);
        glintR = Part("GlintR", body, sphere, mWhite, EyeR, Vector3.one * 0.05f, false);
        cheekL = Part("CheekL", body, sphere, mCheek, new Vector3(-0.34f, 0.4f, 0.47f), new Vector3(0.13f, 0.07f, 0.05f), false);
        cheekR = Part("CheekR", body, sphere, mCheek, new Vector3(0.34f, 0.4f, 0.47f), new Vector3(0.13f, 0.07f, 0.05f), false);
        smile = Part("Smile", body, arc, mDark, new Vector3(0f, 0.42f, 0.5f), Vector3.one * 0.1f, false);
        mouthO = Part("MouthO", body, sphere, mDark, new Vector3(0f, 0.36f, 0.49f), Vector3.zero, false);
        footL = Part("FootL", yaw, CubeMesh, mFoot, Vector3.zero, Vector3.one, false);
        footR = Part("FootR", yaw, CubeMesh, mFoot, Vector3.zero, Vector3.one, false);
        stalk = Part("Stalk", Root, cyl, mFoot, Vector3.zero, Vector3.one, false);
        ball = Part("Ball", Root, sphere, mBall, Vector3.zero, Vector3.one * (0.17f * size), true);
    }

    public void Destroy()
    {
        if (Root != null) Object.Destroy(Root.gameObject);
        foreach (Object o in owned) if (o != null) Object.Destroy(o);
        owned.Clear();
    }

    public void SetActive(bool on) { if (Root != null && Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on); }

    /// <summary>Overall scale 0..1 (pop in / out).</summary>
    public void SetAppear(float a) { appear = Mathf.Max(0f, a); }

    public void Hop(float strength) { hopT = 0f; hopStrength = Mathf.Clamp(strength, 0.2f, 1.6f); }
    public void Spin() { spinT = 0f; Hop(1.2f); }
    public void Wave() { waveT = 0f; }
    public void Land() { landT = 0f; }
    /// <summary>The antenna and shadow are placed in world space: after a jump of the root (a rewind, a rebuild) call this.</summary>
    public void SnapSecondary() { ballInit = false; }

    // ------------------------------------------------------------------ per frame

    /// <param name="hopPhase">travelled distance in hops (the fraction is where in a hop it is)</param>
    /// <param name="moving">0 standing .. 1 hopping along</param>
    public void Tick(float dt, Mood mood, Vector3 lookAt, Vector3 faceToward, float hopPhase, float moving)
    {
        if (Root == null) return;
        dt = Mathf.Clamp(dt, 0f, 0.1f);
        float k = 1f - Mathf.Exp(-dt * 12f);

        // ---- mood targets
        float tEye = 1f, tPupil = 1f, tSquint = 1f, tSmile = 0.45f, tO = 0f, tCheek = 0f;
        switch (mood)
        {
            case Mood.Happy: tEye = 1f; tPupil = 1.05f; tSquint = 0.42f; tSmile = 1f; tCheek = 1f; break;
            case Mood.Worried: tEye = 1.18f; tPupil = 0.72f; tSquint = 1f; tSmile = 0f; tO = 0.7f; break;
            case Mood.Shocked: tEye = 1.38f; tPupil = 0.5f; tSquint = 1f; tSmile = 0f; tO = 1.25f; break;
        }
        eyeScale = Mathf.Lerp(eyeScale, tEye, k);
        pupilScale = Mathf.Lerp(pupilScale, tPupil, k);
        squint = Mathf.Lerp(squint, tSquint, k);
        smileAmt = Mathf.Lerp(smileAmt, tSmile, k);
        oAmt = Mathf.Lerp(oAmt, tO, k);
        cheekGlow = Mathf.Lerp(cheekGlow, tCheek, k);

        // ---- blink
        nextBlink -= dt;
        if (nextBlink <= 0f) { blinkT = 0.14f; nextBlink = Random.Range(2.2f, 4.6f); }
        float blink = 1f;
        if (blinkT > 0f) { blinkT -= dt; blink = Mathf.Lerp(1f, 0.08f, Mathf.Sin(Mathf.Clamp01(1f - blinkT / 0.14f) * Mathf.PI)); }

        // ---- facing: turn round the face normal toward faceToward
        Vector3 f = Root.InverseTransformDirection(faceToward);
        f.y = 0f;
        if (f.sqrMagnitude > 0.0001f)
        {
            float want = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            yawAngle = yawInit ? Mathf.LerpAngle(yawAngle, want, 1f - Mathf.Exp(-dt * 9f)) : want;
            yawInit = true;
        }
        float spin = 0f;
        if (spinT >= 0f) { spinT += dt / 0.6f; spin = 360f * EaseInOut(Mathf.Clamp01(spinT)); if (spinT >= 1f) spinT = -1f; }
        float wave = 0f;
        if (waveT >= 0f) { waveT += dt / 1.1f; wave = 14f * Mathf.Sin(waveT * Mathf.PI * 6f) * (1f - waveT); if (waveT >= 1f) waveT = -1f; }
        yaw.localRotation = Quaternion.Euler(0f, yawAngle + spin, 0f);
        yaw.localScale = Vector3.one * appear;

        // ---- hops: the walk (from the distance travelled) and one-shot jumps
        float frac = hopPhase - Mathf.Floor(hopPhase);
        float walkArc = Mathf.Sin(frac * Mathf.PI) * moving;
        float jump = 0f;
        if (hopT >= 0f)
        {
            hopT += dt / Mathf.Lerp(0.34f, 0.5f, hopStrength / 1.6f);
            float t = Mathf.Clamp01(hopT);
            jump = 4f * t * (1f - t) * hopStrength;
            if (hopT >= 1f) { hopT = -1f; Land(); }
        }
        float idle = (1f - moving) * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.1f)) * 0.03f;
        float lift = walkArc * 0.2f + jump * 0.55f + idle;
        Air = Mathf.Clamp01(lift / 0.6f);

        // squash and stretch: squashed at a contact, stretched in the air
        float contact = moving * (1f - Mathf.Sin(frac * Mathf.PI));
        float sy = 1f - 0.13f * contact + 0.1f * Mathf.Clamp01(walkArc + jump) - 0.02f * (1f - moving) * Mathf.Sin(Time.unscaledTime * 3.1f);
        if (landT >= 0f) { landT += dt / 0.22f; sy -= 0.22f * Mathf.Sin(Mathf.Clamp01(landT) * Mathf.PI); if (landT >= 1f) landT = -1f; }
        sy *= 1f + 0.08f * (oAmt > 1f ? oAmt - 1f : 0f) * 3f;   // shocked: stretched tall
        float sxz = 1f / Mathf.Sqrt(Mathf.Max(0.5f, sy));
        body.localPosition = new Vector3(0f, (FootH + lift) * Size, 0f);
        body.localRotation = Quaternion.Euler(0f, 0f, wave);
        body.localScale = new Vector3(sxz, sy, sxz) * Size;

        // ---- eyes
        Vector3 eyeMid = body.TransformPoint(new Vector3(0f, EyeL.y, EyeL.z));
        Vector3 toLook = body.InverseTransformDirection(lookAt - eyeMid);
        Vector2 g = new Vector2(toLook.x, toLook.y);
        g = g.sqrMagnitude > 0.0001f ? g.normalized * Mathf.Clamp01(g.magnitude / (Mathf.Abs(toLook.z) + g.magnitude * 0.6f + 0.001f)) : Vector2.zero;
        gaze = Vector2.Lerp(gaze, g, 1f - Mathf.Exp(-dt * 10f));
        float open = Mathf.Min(blink, squint);
        Eye(eyeL, pupilL, glintL, EyeL, open);
        Eye(eyeR, pupilR, glintR, EyeR, open);

        // mouth
        smile.localScale = new Vector3(0.1f + 0.05f * smileAmt, 0.06f + 0.07f * smileAmt, 0.08f) * (smileAmt > 0.03f ? 1f : 0f);
        float o = Mathf.Max(0f, oAmt);
        mouthO.localScale = new Vector3(0.075f * o, 0.095f * o, 0.05f * Mathf.Min(1f, o));
        mCheek.SetColor("_Emission", cheekBase * (0.2f + 0.6f * cheekGlow));
        cheekL.localScale = cheekR.localScale = new Vector3(0.13f, 0.07f, 0.05f) * (0.85f + 0.3f * cheekGlow);

        // feet: step with the walk
        float step = Mathf.Sin(frac * Mathf.PI * 2f) * 0.09f * moving;
        Vector3 footScale = new Vector3(0.24f, 0.12f, 0.3f) * Size * Mathf.Max(0.001f, appear);
        footL.localPosition = new Vector3(-0.19f, 0.06f + Mathf.Max(0f, step) * 0.6f, 0.03f + step) * Size;
        footR.localPosition = new Vector3(0.19f, 0.06f + Mathf.Max(0f, -step) * 0.6f, 0.03f - step) * Size;
        footL.localScale = footR.localScale = footScale;
        footL.localRotation = footR.localRotation = Quaternion.identity;

        // antenna: a ball on a spring, the stalk drawn from the head to it
        Vector3 rest = body.TransformPoint(new Vector3(0f, 1.32f, -0.02f));
        if (!ballInit || (ballPos - rest).sqrMagnitude > 4f * Size * Size) { ballPos = rest; ballVel = Vector3.zero; ballInit = true; }
        float sdt = Mathf.Min(dt, 1f / 30f);
        ballVel += (rest - ballPos) * (160f * sdt) - ballVel * (11f * sdt);
        ballPos += ballVel * sdt;
        Vector3 off = ballPos - rest;
        float maxOff = 0.35f * Size;
        if (off.magnitude > maxOff) ballPos = rest + off.normalized * maxOff;
        Vector3 basePt = body.TransformPoint(new Vector3(0f, 0.97f, -0.02f));
        Vector3 span = ballPos - basePt;
        float len = span.magnitude;
        stalk.position = basePt;
        stalk.rotation = len > 0.0001f ? Quaternion.FromToRotation(Vector3.up, span / len) : Root.rotation;
        stalk.localScale = new Vector3(0.03f * Size * appear, len, 0.03f * Size * appear);
        ball.position = ballPos;
        ball.localScale = Vector3.one * (0.17f * Size * appear);
    }

    void Eye(Transform eye, Transform pupil, Transform glint, Vector3 at, float open)
    {
        float s = eyeScale;
        eye.localScale = new Vector3(0.3f * s, 0.34f * s * open, 0.16f);
        Vector3 p = at + new Vector3(gaze.x * 0.065f * s, gaze.y * 0.075f * s * open, 0.075f);
        pupil.localPosition = p;
        float ps = pupilScale * Mathf.Lerp(1f, 1.1f, 1f - open);
        pupil.localScale = new Vector3(0.155f * ps, 0.175f * ps * open, 0.07f);
        glint.localPosition = p + new Vector3(-0.035f, 0.045f * open, 0.035f);
        glint.localScale = Vector3.one * (0.05f * Mathf.Clamp01(open * 1.6f - 0.4f));
    }

    // ------------------------------------------------------------------ building

    Material Mat(Shader s, Color c, Color emission, float rim)
    {
        var m = new Material(s) { name = "Tut313Toon", hideFlags = HideFlags.DontSave };
        m.SetColor("_Color", c);
        m.SetColor("_Emission", emission);
        m.SetFloat("_Rim", rim);
        owned.Add(m);
        return m;
    }

    /// <summary>The direction toward the scene's sun (for the toon shading of every buddy material).</summary>
    public void SetLight(Vector3 towardLight)
    {
        Vector4 l = towardLight.normalized;
        foreach (Object o in owned) if (o is Material m && m.HasProperty("_LightDir")) m.SetVector("_LightDir", l);
    }

    static Transform Child(string name, Transform parent)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    Transform Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, bool silhouette)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = silhouette && mSil != null ? new[] { mat, mSil } : new[] { mat };
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        mr.allowOcclusionWhenDynamic = false;
        return go.transform;
    }

    static float EaseInOut(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;

    // ---- meshes (each triangle's winding is checked against its normals, so the faces always point out)

    static Mesh Finish(string name, List<Vector3> v, List<Vector3> n, List<int> tri)
    {
        for (int i = 0; i < tri.Count; i += 3)
        {
            Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
            Vector3 avg = n[tri[i]] + n[tri[i + 1]] + n[tri[i + 2]];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), avg) < 0f) { int t = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = t; }
        }
        var cols = new Color[v.Count];
        for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
        var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
        m.SetVertices(v);
        m.SetNormals(n);
        m.colors = cols;
        m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        return m;
    }

    /// <summary>A unit cube (edge 1, centred) with rounded edges of radius r (in cube units).</summary>
    static Mesh RoundedCube(int seg, float r)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        float inner = 0.5f - r;
        foreach (Vector3 fn in normals)
        {
            Vector3 u = Mathf.Abs(fn.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 w = Vector3.Cross(fn, u);
            int start = v.Count;
            for (int y = 0; y <= seg; y++)
                for (int x = 0; x <= seg; x++)
                {
                    Vector3 p = fn * 0.5f + u * ((x / (float)seg) - 0.5f) + w * ((y / (float)seg) - 0.5f);
                    Vector3 q = new Vector3(Mathf.Clamp(p.x, -inner, inner), Mathf.Clamp(p.y, -inner, inner), Mathf.Clamp(p.z, -inner, inner));
                    Vector3 d = (p - q).normalized;
                    v.Add(q + d * r);
                    n.Add(d);
                }
            for (int y = 0; y < seg; y++)
                for (int x = 0; x < seg; x++)
                {
                    int i0 = start + y * (seg + 1) + x, i1 = i0 + 1, i2 = i0 + seg + 1, i3 = i2 + 1;
                    tri.Add(i0); tri.Add(i2); tri.Add(i1);
                    tri.Add(i1); tri.Add(i2); tri.Add(i3);
                }
        }
        return Finish("Tut313RoundCube", v, n, tri);
    }

    /// <summary>A sphere of radius 0.5 (diameter 1, like the cube).</summary>
    static Mesh Sphere(int lon, int lat)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
        for (int y = 0; y <= lat; y++)
        {
            float th = Mathf.PI * y / lat;
            for (int x = 0; x <= lon; x++)
            {
                float ph = 2f * Mathf.PI * x / lon;
                Vector3 d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                v.Add(d * 0.5f);
                n.Add(d);
            }
        }
        for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int i0 = y * (lon + 1) + x, i1 = i0 + 1, i2 = i0 + lon + 1, i3 = i2 + 1;
                if (y > 0) { tri.Add(i0); tri.Add(i1); tri.Add(i2); }
                if (y < lat - 1) { tri.Add(i1); tri.Add(i3); tri.Add(i2); }
            }
        return Finish("Tut313Sphere", v, n, tri);
    }

    /// <summary>An open cylinder of radius 1 from y = 0 to y = 1.</summary>
    static Mesh Cylinder(int seg)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = 2f * Mathf.PI * i / seg;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v.Add(d); n.Add(d);
            v.Add(d + Vector3.up); n.Add(d);
        }
        for (int i = 0; i < seg; i++)
        {
            int b = i * 2;
            tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);
            tri.Add(b + 1); tri.Add(b + 3); tri.Add(b + 2);
        }
        return Finish("Tut313Cyl", v, n, tri);
    }

    /// <summary>A smile: a tube along the lower half of a unit circle (in x/y), tube radius `tube`.</summary>
    static Mesh SmileArc(int seg, int ring, float tube)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = Mathf.Lerp(200f, 340f, i / (float)seg) * Mathf.Deg2Rad;
            Vector3 c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Vector3 radial = c;
            for (int j = 0; j <= ring; j++)
            {
                float b = 2f * Mathf.PI * j / ring;
                Vector3 d = radial * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                v.Add(c + d * tube);
                n.Add(d);
            }
        }
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < ring; j++)
            {
                int i0 = i * (ring + 1) + j, i1 = i0 + 1, i2 = i0 + ring + 1, i3 = i2 + 1;
                tri.Add(i0); tri.Add(i2); tri.Add(i1);
                tri.Add(i1); tri.Add(i2); tri.Add(i3);
            }
        return Finish("Tut313Smile", v, n, tri);
    }
}
