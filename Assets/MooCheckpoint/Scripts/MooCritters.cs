using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "The Mooooo": the cast and their floating meadow islands, all procedural (MooMesh, no imported assets). Every critter
/// is a small rig - body, head (pivot at the neck), two googly eyes (pivot at the eye centre: turning one slides its pupil
/// round the white), a jaw, a tail, wings - so MooController can make them look at each other, blink, chew, quack, moo,
/// swing and flap. Part meshes are built once and shared.
///   Cow (Holstein with a daisy crown and an ear tag) / BrownCow (a Jersey with a white blaze)
///   Duckling (yellow, huge eyes, tiny pupils)  Mallard (green head, half-shut grumpy lids)
///   Monkey (hangs upside down by its tail from a tree branch: pale face, orange eyes, a toothy grin, wild hair)
///   Sheep (curly wool)  Bird (round songbird; wings flap)
/// Sizes stay small (a cow ~2.3 long): the track is the star.
/// </summary>
public static class MooCritters
{
    public enum Species { Cow, BrownCow, Duckling, Mallard, Monkey, Sheep, Bird }

    public sealed class Rig
    {
        public Species species;
        public Transform root, head, eyeL, eyeR, jaw, tail, wingL, wingR;
        public Quaternion headRest = Quaternion.identity, jawRest = Quaternion.identity, tailRest = Quaternion.identity, rootRest = Quaternion.identity;
        public Vector3 eyeScale = Vector3.one, rootPos;
        public Renderer body;
        public int island;
        // animation state (MooController)
        public float yaw, pitch, yawVel, pitchVel, nextGaze, nextBlink, blink, talk, nextTalk, moo, nextMoo, surprise, phase, chew;
        public Vector3 lookPoint;
        public Rig lookAt;
        public bool hang, flier;
    }

    public struct Slot
    {
        public Species species;
        public int variant;     // cows: 1 = daisy crown
        public Vector3 pos;     // island local; for a hanging monkey the branch grip
        public float yaw;       // degrees, island local
    }

    static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    static Color H(string hex) => MooMesh.H(hex);

    public static void ClearCache()
    {
        foreach (var m in meshes.Values) if (m != null) Object.Destroy(m);
        meshes.Clear();
    }

    static Mesh Cached(string key, System.Func<MooMesh> build)
    {
        if (meshes.TryGetValue(key, out Mesh m) && m != null) return m;
        m = build().Build("Moo_" + key);
        meshes[key] = m;
        return m;
    }

    static Transform Part(string name, Transform parent, Vector3 localPos, Mesh mesh, Material mat, out Renderer r)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        r = null;
        if (mesh != null)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r = mr;
        }
        return go.transform;
    }

    static Transform Part(string name, Transform parent, Vector3 localPos, Mesh mesh, Material mat) => Part(name, parent, localPos, mesh, mat, out _);

    // ------------------------------------------------------------------ eyes

    /// <summary>A googly eye facing +Z: white (or coloured iris) + pupil disc proud of it.</summary>
    static Mesh Eye(string key, Vector3 r, float pupil, Color white, Color pupilCol)
    {
        return Cached("eye_" + key, () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(Vector3.zero, r, white, MooMesh.EyeWhite, 0f, 14, 10);
            m.Ellipsoid(new Vector3(0f, 0f, r.z * 0.86f), new Vector3(pupil, pupil * 1.08f, pupil * 0.5f), pupilCol, MooMesh.Pupil, 0f, 12, 8);
            return m;
        });
    }

    // ------------------------------------------------------------------ the cast

    public static Rig Build(Species s, int variant, Transform parent, Material mat)
    {
        var rig = new Rig { species = s };
        var root = new GameObject(s.ToString()).transform;
        root.SetParent(parent, false);
        rig.root = root;
        switch (s)
        {
            case Species.Cow:
            case Species.BrownCow: Cow(rig, s == Species.BrownCow, variant == 1, mat); break;
            case Species.Duckling: Duckling(rig, mat); break;
            case Species.Mallard: Mallard(rig, mat); break;
            case Species.Monkey: Monkey(rig, mat); break;
            case Species.Sheep: Sheep(rig, mat); break;
            case Species.Bird: Bird(rig, variant, mat); break;
        }
        // cartoon proportions: big heads (and so big googly eyes) read at the game's zoom
        if (rig.head != null)
        {
            float hs = s == Species.Cow || s == Species.BrownCow ? 1.2f : s == Species.Duckling ? 1.15f : s == Species.Mallard ? 1.3f : s == Species.Sheep ? 1.25f : s == Species.Monkey ? 1.2f : 1f;
            rig.head.localScale = Vector3.one * hs;
            rig.headRest = rig.head.localRotation;
        }
        if (rig.jaw != null) rig.jawRest = rig.jaw.localRotation;
        if (rig.tail != null) rig.tailRest = rig.tail.localRotation;
        if (rig.eyeL != null) rig.eyeScale = rig.eyeL.localScale;
        return rig;
    }

    static void Cow(Rig rig, bool brown, bool crown, Material mat)
    {
        Color hide = brown ? H("C98A56") : H("F7F3EA"), pink = H("F2A2AC"), dark = H("2E2426");
        int hideKind = brown ? MooMesh.Paint : MooMesh.Hide;
        string k = brown ? "brown" : "holstein";
        Mesh body = Cached("cow_body_" + k, () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, 1.05f, 0f), new Vector3(0.55f, 0.5f, 0.95f), hide, hideKind, 1.3f);
            m.Ellipsoid(new Vector3(0f, 0.62f, -0.3f), new Vector3(0.2f, 0.13f, 0.22f), pink, MooMesh.Gloss);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var top = new Vector3(sx * 0.3f, 0.85f, sz * 0.55f);
                    m.Tube(top, new Vector3(sx * 0.31f, 0.13f, sz * 0.56f), 0.15f, 0.12f, hide, hideKind, 2.1f);
                    m.Ellipsoid(new Vector3(sx * 0.31f, 0.07f, sz * 0.56f + 0.02f), new Vector3(0.15f, 0.08f, 0.17f), dark, MooMesh.Gloss);
                }
            m.Tube(new Vector3(0f, 1.25f, 0.7f), new Vector3(0f, 1.5f, 0.98f), 0.32f, 0.28f, hide, hideKind, 3.7f);
            return m;
        });
        rig.body = null;
        Part("Body", rig.root, Vector3.zero, body, mat, out rig.body);

        Mesh tail = Cached("cow_tail_" + k, () =>
        {
            var m = new MooMesh();
            m.Tube(new[] { Vector3.zero, new Vector3(0f, -0.35f, -0.1f), new Vector3(0f, -0.68f, -0.06f) }, new[] { 0.05f, 0.04f, 0.035f }, hide, MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, -0.78f, -0.06f), new Vector3(0.08f, 0.14f, 0.08f), dark, MooMesh.Paint);
            return m;
        });
        rig.tail = Part("Tail", rig.root, new Vector3(0f, 1.32f, -0.92f), tail, mat);

        rig.head = Part("Head", rig.root, new Vector3(0f, 1.5f, 1.0f), Cached("cow_head_" + k + (crown ? "_crown" : ""), () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, 0.12f, 0.18f), new Vector3(0.37f, 0.38f, 0.4f), hide, brown ? MooMesh.Paint : MooMesh.Paint, 0f);
            if (!brown) m.Ellipsoid(new Vector3(0.17f, 0.28f, 0.36f), new Vector3(0.2f, 0.22f, 0.14f), H("1E1A1E"), MooMesh.Paint);   // the patch round one eye
            else m.Ellipsoid(new Vector3(0f, 0.24f, 0.44f), new Vector3(0.13f, 0.22f, 0.08f), H("F4EEE2"), MooMesh.Paint);          // a white blaze
            m.Ellipsoid(new Vector3(0f, -0.1f, 0.5f), new Vector3(0.33f, 0.25f, 0.25f), pink, MooMesh.Gloss);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                m.Ellipsoid(new Vector3(sx * 0.11f, -0.05f, 0.72f), new Vector3(0.05f, 0.07f, 0.03f), H("7A2E40"), MooMesh.Paint);
                m.Tube(new[] { new Vector3(sx * 0.22f, 0.42f, 0.1f), new Vector3(sx * 0.36f, 0.56f, 0.08f), new Vector3(sx * 0.38f, 0.72f, 0.15f) },
                       new[] { 0.075f, 0.05f, 0.02f }, H("EADFC4"), MooMesh.Gloss);
                Quaternion er = Quaternion.Euler(0f, 0f, sx * 20f);
                m.Ellipsoid(new Vector3(sx * 0.45f, 0.24f, 0.05f), new Vector3(0.22f, 0.08f, 0.12f), er, brown ? H("8A5634") : H("3A2C2A"), MooMesh.Paint);
                m.Ellipsoid(new Vector3(sx * 0.46f, 0.25f, 0.085f), new Vector3(0.15f, 0.05f, 0.07f), er, pink, MooMesh.Paint);
            }
            m.Ellipsoid(new Vector3(-0.6f, 0.17f, 0.1f), new Vector3(0.07f, 0.09f, 0.025f), H("F0C232"), MooMesh.Gloss);   // ear tag
            if (crown)
            {
                for (int i = 0; i < 7; i++)
                {
                    float a = Mathf.Lerp(-150f, 150f, i / 6f) * Mathf.Deg2Rad;
                    var p = new Vector3(Mathf.Sin(a) * 0.32f, 0.47f + 0.04f * Mathf.Cos(a), 0.16f + Mathf.Cos(a) * 0.24f);
                    Quaternion q = Quaternion.LookRotation(new Vector3(Mathf.Sin(a), 0.6f, Mathf.Cos(a)), Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                    m.Ellipsoid(p + new Vector3(0f, -0.03f, 0f), new Vector3(0.07f, 0.03f, 0.11f), Quaternion.Euler(0f, a * Mathf.Rad2Deg + 90f, 0f), H("5FAE45"), MooMesh.Paint);
                    m.Daisy(p, 0.11f, q, i);
                }
            }
            return m;
        }), mat);
        Mesh eye = Eye("cow", new Vector3(0.2f, 0.225f, 0.15f), 0.085f, H("FFFFFF"), H("0E0C10"));
        rig.eyeL = Part("EyeL", rig.head, new Vector3(-0.16f, 0.27f, 0.46f), eye, mat);
        rig.eyeR = Part("EyeR", rig.head, new Vector3(0.16f, 0.27f, 0.46f), eye, mat);
        rig.jaw = Part("Jaw", rig.head, new Vector3(0f, -0.14f, 0.42f), Cached("cow_jaw", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, -0.06f, 0.12f), new Vector3(0.25f, 0.09f, 0.17f), H("E8909C"), MooMesh.Gloss);
            return m;
        }), mat);
    }

    static void Duckling(Rig rig, Material mat)
    {
        Color yel = H("FFD640"), wing = H("F2C02C"), orange = H("F5962E");
        Part("Body", rig.root, Vector3.zero, Cached("duckling_body", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, 0.42f, 0f), new Vector3(0.38f, 0.36f, 0.44f), yel, MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, 0.58f, -0.4f), new Vector3(0.12f, 0.1f, 0.15f), Quaternion.Euler(-30f, 0f, 0f), yel, MooMesh.Paint);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                m.Ellipsoid(new Vector3(sx * 0.35f, 0.46f, -0.02f), new Vector3(0.08f, 0.2f, 0.3f), Quaternion.Euler(0f, 0f, sx * -12f), wing, MooMesh.Paint);
                m.Ellipsoid(new Vector3(sx * 0.13f, 0.035f, 0.14f), new Vector3(0.11f, 0.035f, 0.15f), orange, MooMesh.Gloss);
            }
            return m;
        }), mat, out rig.body);
        rig.head = Part("Head", rig.root, new Vector3(0f, 0.74f, 0.12f), Cached("duckling_head", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, 0.22f, 0.04f), new Vector3(0.31f, 0.3f, 0.3f), yel, MooMesh.Paint);
            for (int i = -1; i <= 1; i++)
                m.Tube(new Vector3(i * 0.05f, 0.48f, 0f), new Vector3(i * 0.09f, 0.63f, -0.05f), 0.035f, 0.012f, yel, MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, 0.1f, 0.32f), new Vector3(0.19f, 0.065f, 0.17f), orange, MooMesh.Gloss);
            return m;
        }), mat);
        Mesh eye = Eye("duckling", new Vector3(0.17f, 0.19f, 0.12f), 0.052f, H("FFFFFF"), H("0E0C10"));
        rig.eyeL = Part("EyeL", rig.head, new Vector3(-0.13f, 0.31f, 0.25f), eye, mat);
        rig.eyeR = Part("EyeR", rig.head, new Vector3(0.13f, 0.31f, 0.25f), eye, mat);
        rig.jaw = Part("Jaw", rig.head, new Vector3(0f, 0.06f, 0.2f), Cached("duckling_jaw", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, -0.02f, 0.11f), new Vector3(0.16f, 0.045f, 0.15f), H("E8862A"), MooMesh.Gloss);
            return m;
        }), mat);
    }

    static void Mallard(Rig rig, Material mat)
    {
        Color green = H("1E7060"), orange = H("E8A830");
        Part("Body", rig.root, Vector3.zero, Cached("mallard_body", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, 0.5f, 0f), new Vector3(0.37f, 0.33f, 0.56f), H("8C7B6A"), MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, 0.56f, 0.32f), new Vector3(0.3f, 0.28f, 0.26f), H("7A4A2E"), MooMesh.Paint);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                m.Ellipsoid(new Vector3(sx * 0.3f, 0.6f, -0.08f), new Vector3(0.12f, 0.2f, 0.42f), H("6E6052"), MooMesh.Paint);
                m.Ellipsoid(new Vector3(sx * 0.4f, 0.62f, -0.02f), new Vector3(0.035f, 0.07f, 0.15f), H("3A5AD0"), MooMesh.Gloss);
                m.Ellipsoid(new Vector3(sx * 0.14f, 0.035f, 0.16f), new Vector3(0.11f, 0.035f, 0.16f), H("F08A2A"), MooMesh.Gloss);
                m.Tube(new Vector3(sx * 0.14f, 0.25f, 0.05f), new Vector3(sx * 0.14f, 0.04f, 0.12f), 0.035f, 0.03f, H("F08A2A"), MooMesh.Paint);
            }
            m.Ellipsoid(new Vector3(0f, 0.62f, -0.55f), new Vector3(0.14f, 0.08f, 0.16f), H("F2EEE6"), MooMesh.Paint);
            m.Tube(new[] { new Vector3(0f, 0.68f, -0.5f), new Vector3(0f, 0.8f, -0.48f), new Vector3(0f, 0.82f, -0.38f) }, new[] { 0.03f, 0.025f, 0.015f }, H("1A1A1E"), MooMesh.Paint);
            m.Tube(new Vector3(0f, 0.72f, 0.38f), new Vector3(0f, 1.02f, 0.44f), 0.13f, 0.11f, green, MooMesh.Gloss);
            m.Ellipsoid(new Vector3(0f, 0.8f, 0.39f), new Vector3(0.14f, 0.03f, 0.14f), H("F4F2EC"), MooMesh.Paint);
            return m;
        }), mat, out rig.body);
        rig.head = Part("Head", rig.root, new Vector3(0f, 1.06f, 0.45f), Cached("mallard_head", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, 0.1f, 0.02f), new Vector3(0.21f, 0.22f, 0.26f), green, MooMesh.Gloss);
            m.Ellipsoid(new Vector3(0f, 0.02f, 0.3f), new Vector3(0.12f, 0.05f, 0.21f), orange, MooMesh.Gloss);
            // the grumpy half-shut lids, slanted down to the bill
            for (int sx = -1; sx <= 1; sx += 2)
                m.Ellipsoid(new Vector3(sx * 0.125f, 0.19f, 0.12f), new Vector3(0.09f, 0.05f, 0.075f), Quaternion.Euler(0f, 0f, sx * -18f), green, MooMesh.Gloss);
            // scruffy feathers on the crown
            for (int i = -1; i <= 1; i++)
                m.Tube(new Vector3(i * 0.04f, 0.3f, -0.04f), new Vector3(i * 0.1f, 0.42f, -0.12f), 0.02f, 0.006f, green, MooMesh.Paint);
            return m;
        }), mat);
        Mesh eye = Eye("mallard", new Vector3(0.095f, 0.105f, 0.07f), 0.042f, H("F4E8C8"), H("3A1E10"));
        rig.eyeL = Part("EyeL", rig.head, new Vector3(-0.125f, 0.15f, 0.12f), eye, mat);
        rig.eyeR = Part("EyeR", rig.head, new Vector3(0.125f, 0.15f, 0.12f), eye, mat);
        rig.jaw = Part("Jaw", rig.head, new Vector3(0f, -0.01f, 0.16f), Cached("mallard_jaw", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, -0.02f, 0.13f), new Vector3(0.1f, 0.035f, 0.18f), H("D8902A"), MooMesh.Gloss);
            return m;
        }), mat);
    }

    static void Monkey(Rig rig, Material mat)
    {
        Color fur = H("3E2A22"), furDark = H("2A1A16"), face = H("E8DCC6"), skin = H("C8A890");
        rig.hang = true;
        Part("Body", rig.root, Vector3.zero, Cached("monkey_body", () =>
        {
            var m = new MooMesh();
            // the tail curled round the branch (the branch runs along x through the origin)
            m.Tube(new[] { new Vector3(0f, 0f, -0.1f), new Vector3(0f, 0.1f, 0f), new Vector3(0f, 0f, 0.1f), new Vector3(0f, -0.1f, 0.02f), new Vector3(0f, -0.32f, -0.07f), new Vector3(0f, -0.55f, -0.12f) },
                   new[] { 0.045f, 0.05f, 0.05f, 0.055f, 0.06f, 0.065f }, fur, MooMesh.Paint);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                m.Tube(new[] { new Vector3(sx * 0.13f, -0.62f, 0f), new Vector3(sx * 0.18f, -0.3f, 0.07f), new Vector3(sx * 0.12f, -0.05f, 0.06f) }, new[] { 0.075f, 0.065f, 0.06f }, fur, MooMesh.Paint);
                m.Ellipsoid(new Vector3(sx * 0.12f, 0.0f, 0.1f), new Vector3(0.07f, 0.06f, 0.09f), skin, MooMesh.Paint);
                m.Tube(new[] { new Vector3(sx * 0.21f, -1.0f, 0f), new Vector3(sx * 0.28f, -1.25f, 0.05f), new Vector3(sx * 0.25f, -1.48f, 0.08f) }, new[] { 0.065f, 0.055f, 0.05f }, fur, MooMesh.Paint);
                m.Ellipsoid(new Vector3(sx * 0.25f, -1.55f, 0.08f), new Vector3(0.07f, 0.08f, 0.06f), skin, MooMesh.Paint);
            }
            m.Ellipsoid(new Vector3(0f, -0.82f, 0f), new Vector3(0.27f, 0.34f, 0.23f), fur, MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, -0.86f, 0.11f), new Vector3(0.18f, 0.24f, 0.13f), H("C9A886"), MooMesh.Paint);
            return m;
        }), mat, out rig.body);
        // the head is built upright and hung upside down (its top toward the ground, the grin above the eyes)
        rig.head = Part("Head", rig.root, new Vector3(0f, -1.13f, 0.03f), Cached("monkey_head", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(Vector3.zero, new Vector3(0.27f, 0.25f, 0.24f), fur, MooMesh.Paint);
            var rng = new System.Random(7);
            for (int i = 0; i < 11; i++)
            {
                float a = Mathf.Lerp(-110f, 110f, i / 10f) * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), Mathf.Cos(a), -0.15f).normalized;
                float len = 0.12f + (float)rng.NextDouble() * 0.12f;
                m.Tube(d * 0.2f, d * (0.24f + len) + new Vector3(0f, 0f, -0.05f), 0.05f, 0.008f, furDark, MooMesh.Paint);
            }
            m.Ellipsoid(new Vector3(0f, -0.02f, 0.12f), new Vector3(0.22f, 0.21f, 0.15f), face, MooMesh.Paint);
            for (int sx = -1; sx <= 1; sx += 2) m.Ellipsoid(new Vector3(sx * 0.28f, 0.02f, 0f), new Vector3(0.09f, 0.1f, 0.05f), H("E0C8B0"), MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, -0.05f, 0.26f), new Vector3(0.05f, 0.035f, 0.03f), H("5A3A30"), MooMesh.Gloss);
            m.Ellipsoid(new Vector3(0f, -0.15f, 0.21f), new Vector3(0.16f, 0.075f, 0.06f), H("3A1414"), MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, -0.14f, 0.245f), new Vector3(0.14f, 0.045f, 0.035f), H("F4E6BE"), MooMesh.Gloss);
            return m;
        }), mat);
        rig.head.localRotation = Quaternion.Euler(0f, 0f, 180f);
        Mesh eye = Eye("monkey", new Vector3(0.11f, 0.12f, 0.08f), 0.034f, H("F26A3E"), H("120A0A"));
        rig.eyeL = Part("EyeL", rig.head, new Vector3(-0.1f, 0.07f, 0.2f), eye, mat);
        rig.eyeR = Part("EyeR", rig.head, new Vector3(0.1f, 0.07f, 0.2f), eye, mat);
    }

    static void Sheep(Rig rig, Material mat)
    {
        Color wool = H("F3EEE3"), face = H("2E2A2C");
        Part("Body", rig.root, Vector3.zero, Cached("sheep_body", () =>
        {
            var m = new MooMesh();
            var rng = new System.Random(11);
            for (int i = 0; i < 11; i++)
            {
                var c = new Vector3(((float)rng.NextDouble() - 0.5f) * 0.55f, 0.78f + ((float)rng.NextDouble() - 0.5f) * 0.28f, ((float)rng.NextDouble() - 0.5f) * 0.9f);
                float r = 0.27f + (float)rng.NextDouble() * 0.1f;
                m.Ellipsoid(c, new Vector3(r, r * 0.92f, r), wool, MooMesh.Wool, i);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    m.Tube(new Vector3(sx * 0.2f, 0.55f, sz * 0.35f), new Vector3(sx * 0.2f, 0.07f, sz * 0.36f), 0.07f, 0.06f, face, MooMesh.Paint);
                    m.Ellipsoid(new Vector3(sx * 0.2f, 0.04f, sz * 0.36f + 0.02f), new Vector3(0.08f, 0.05f, 0.09f), H("1A1618"), MooMesh.Gloss);
                }
            return m;
        }), mat, out rig.body);
        rig.head = Part("Head", rig.root, new Vector3(0f, 0.95f, 0.62f), Cached("sheep_head", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, -0.05f, 0.16f), new Vector3(0.19f, 0.24f, 0.24f), Quaternion.Euler(20f, 0f, 0f), face, MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, 0.17f, 0.06f), new Vector3(0.23f, 0.15f, 0.2f), wool, MooMesh.Wool, 3f);
            for (int sx = -1; sx <= 1; sx += 2)
                m.Ellipsoid(new Vector3(sx * 0.25f, 0.03f, 0.05f), new Vector3(0.15f, 0.05f, 0.07f), Quaternion.Euler(0f, 0f, sx * -10f), face, MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, -0.2f, 0.36f), new Vector3(0.07f, 0.04f, 0.03f), H("D88A9A"), MooMesh.Gloss);
            return m;
        }), mat);
        Mesh eye = Eye("sheep", new Vector3(0.1f, 0.11f, 0.07f), 0.04f, H("FFFFFF"), H("0E0C10"));
        rig.eyeL = Part("EyeL", rig.head, new Vector3(-0.1f, 0.05f, 0.33f), eye, mat);
        rig.eyeR = Part("EyeR", rig.head, new Vector3(0.1f, 0.05f, 0.33f), eye, mat);
        rig.jaw = Part("Jaw", rig.head, new Vector3(0f, -0.24f, 0.24f), Cached("sheep_jaw", () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(new Vector3(0f, -0.02f, 0.04f), new Vector3(0.1f, 0.05f, 0.08f), face, MooMesh.Paint);
            return m;
        }), mat);
    }

    static readonly string[] birdCols = { "4A90E2", "F06A5A", "F5C542", "8A6AE0" };

    static void Bird(Rig rig, int variant, Material mat)
    {
        string hex = birdCols[Mathf.Abs(variant) % birdCols.Length];
        Color col = H(hex), belly = Color.Lerp(H(hex), H("FFF6E8"), 0.6f), dark = H(hex) * 0.65f;
        rig.flier = true;
        Part("Body", rig.root, Vector3.zero, Cached("bird_body_" + hex, () =>
        {
            var m = new MooMesh();
            m.Ellipsoid(Vector3.zero, new Vector3(0.17f, 0.16f, 0.21f), col, MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, -0.04f, 0.06f), new Vector3(0.13f, 0.11f, 0.14f), belly, MooMesh.Paint);
            m.Ellipsoid(new Vector3(0f, 0.15f, 0.14f), new Vector3(0.13f, 0.13f, 0.13f), col, MooMesh.Paint);
            m.Tube(new Vector3(0f, 0.13f, 0.25f), new Vector3(0f, 0.12f, 0.36f), 0.045f, 0.006f, H("F5962E"), MooMesh.Gloss);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                m.Ellipsoid(new Vector3(sx * 0.075f, 0.19f, 0.225f), new Vector3(0.045f, 0.05f, 0.035f), H("FFFFFF"), MooMesh.EyeWhite);
                m.Ellipsoid(new Vector3(sx * 0.078f, 0.19f, 0.255f), new Vector3(0.02f, 0.022f, 0.012f), H("0E0C10"), MooMesh.Pupil);
            }
            m.Ellipsoid(new Vector3(0f, 0.04f, -0.24f), new Vector3(0.08f, 0.02f, 0.13f), Quaternion.Euler(-20f, 0f, 0f), dark, MooMesh.Paint);
            return m;
        }), mat, out rig.body);
        Mesh wingL = Cached("bird_wingL_" + hex, () => { var m = new MooMesh(); m.Ellipsoid(new Vector3(-0.15f, 0f, -0.03f), new Vector3(0.16f, 0.025f, 0.11f), dark, MooMesh.Paint, 0f, 10, 6); return m; });
        Mesh wingR = Cached("bird_wingR_" + hex, () => { var m = new MooMesh(); m.Ellipsoid(new Vector3(0.15f, 0f, -0.03f), new Vector3(0.16f, 0.025f, 0.11f), dark, MooMesh.Paint, 0f, 10, 6); return m; });
        rig.wingL = Part("WingL", rig.root, new Vector3(-0.13f, 0.05f, 0.02f), wingL, mat);
        rig.wingR = Part("WingR", rig.root, new Vector3(0.13f, 0.05f, 0.02f), wingR, mat);
    }

    // ------------------------------------------------------------------ islands

    public const int IslandVariants = 6;

    static readonly float[] islandR = { 3.6f, 3.4f, 3.8f, 3.5f, 2.9f, 3.7f };

    public static float IslandRadius(int variant) => islandR[variant % IslandVariants];

    /// <summary>The ground (grass top, earth underside, its props - fence, hay, milk can, tree, pond, daisies) as one mesh,
    /// and where its critters stand.</summary>
    public static Mesh Island(int variant, out Slot[] slots)
    {
        variant %= IslandVariants;
        var list = new List<Slot>();
        float R = islandR[variant];
        Vector3 branch = Vector3.zero;
        // the critters first (the props are laid round them)
        switch (variant)
        {
            // the island faces the camera with +Z: the cast stands round the back half, turned in toward each other and
            // toward the front, so their faces read; fences and trees stand at the back
            case 0:
                list.Add(new Slot { species = Species.Cow, variant = 1, pos = new Vector3(-1.1f, 0f, 0.3f), yaw = 60f });
                list.Add(new Slot { species = Species.BrownCow, pos = new Vector3(1.2f, 0f, 0.4f), yaw = -60f });
                list.Add(new Slot { species = Species.Duckling, pos = new Vector3(0.1f, 0f, -1.0f), yaw = 0f });
                break;
            case 1:
                list.Add(new Slot { species = Species.Mallard, pos = new Vector3(-1.5f, 0f, -0.4f), yaw = 50f });
                list.Add(new Slot { species = Species.Duckling, pos = new Vector3(1.0f, 0f, 1.5f), yaw = -40f });
                list.Add(new Slot { species = Species.Duckling, pos = new Vector3(2.0f, 0f, -0.9f), yaw = -70f });
                list.Add(new Slot { species = Species.Bird, variant = 0, pos = PostTop(R, 225f, 2), yaw = 30f });
                break;
            case 2:
                branch = new Vector3(0.05f, 2.3f, -0.9f);
                list.Add(new Slot { species = Species.Monkey, pos = branch, yaw = 0f });
                list.Add(new Slot { species = Species.Cow, variant = 0, pos = new Vector3(1.3f, 0f, 0.6f), yaw = -50f });
                list.Add(new Slot { species = Species.Duckling, pos = new Vector3(-1.5f, 0f, 1.0f), yaw = 30f });
                break;
            case 3:
                list.Add(new Slot { species = Species.Sheep, pos = new Vector3(-1.0f, 0f, 0.1f), yaw = 60f });
                list.Add(new Slot { species = Species.Cow, variant = 1, pos = new Vector3(1.15f, 0f, 0.2f), yaw = -60f });
                list.Add(new Slot { species = Species.Bird, variant = 2, pos = PostTop(R, 280f, 1), yaw = -20f });
                break;
            case 4:
                list.Add(new Slot { species = Species.Mallard, pos = new Vector3(-0.5f, 0f, -0.6f), yaw = 20f });
                list.Add(new Slot { species = Species.Duckling, pos = new Vector3(0.7f, 0f, 0.5f), yaw = -50f });
                list.Add(new Slot { species = Species.Duckling, pos = new Vector3(1.2f, 0f, -0.5f), yaw = -70f });
                break;
            default:
                branch = new Vector3(-0.25f, 2.3f, -0.9f);
                list.Add(new Slot { species = Species.Monkey, pos = branch, yaw = 0f });
                list.Add(new Slot { species = Species.Sheep, pos = new Vector3(-1.3f, 0f, 0.6f), yaw = 50f });
                list.Add(new Slot { species = Species.BrownCow, pos = new Vector3(1.2f, 0f, 0.9f), yaw = -40f });
                list.Add(new Slot { species = Species.Bird, variant = 3, pos = PostTop(R, 200f, 2), yaw = 200f });
                break;
        }
        // stand them ON the grass (the top is domed)
        for (int i = 0; i < list.Count; i++)
        {
            var sl = list[i];
            if (sl.species != Species.Monkey && sl.species != Species.Bird)
            {
                Vector3 q = sl.pos; q.y = 0f;
                sl.pos.y = GroundY(q.magnitude / R) - 0.03f;
                list[i] = sl;
            }
        }
        slots = list.ToArray();

        return Cached("island_" + variant, () =>
        {
            var m = new MooMesh();
            float ws = 1.3f + variant * 2.1f;
            Color grass = H("5E9444"), earth = H("8A5A36");
            m.Lathe(Vector3.zero, new[] { 0.26f, 0.24f, 0.2f, 0.11f, 0.0f, -0.1f, -0.16f }, new[] { 0f, R * 0.3f, R * 0.6f, R * 0.9f, R * 0.99f, R * 1.0f, R * 0.96f }, grass, MooMesh.Grass, variant, 28, 0.06f, ws);
            m.Lathe(Vector3.zero, new[] { -0.14f, -0.6f, -1.2f, -1.85f, -2.45f, -2.85f, -2.95f }, new[] { R * 0.95f, R * 0.84f, R * 0.64f, R * 0.42f, R * 0.2f, R * 0.06f, 0f }, earth, MooMesh.Earth, variant, 28, 0.08f, ws);
            var rng = new System.Random(100 + variant);
            float Rf(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            // daisies scattered over the grass
            for (int i = 0; i < 9; i++)
            {
                float a = Rf(0f, Mathf.PI * 2f), r = Rf(0.3f, R * 0.85f);
                var p = new Vector3(Mathf.Cos(a) * r, 0.0f, Mathf.Sin(a) * r);
                if (TooClose(p, list, 0.7f)) continue;
                p.y = 0.26f - 0.15f * (r / R) * (r / R) + 0.02f;
                m.Daisy(p, 0.16f, Quaternion.Euler(0f, Rf(0f, 360f), 0f), i);
            }
            // pebbles
            for (int i = 0; i < 3; i++)
            {
                float a = Rf(0f, Mathf.PI * 2f), r = Rf(R * 0.6f, R * 0.88f);
                var p = new Vector3(Mathf.Cos(a) * r, 0.12f, Mathf.Sin(a) * r);
                if (TooClose(p, list, 0.8f)) continue;
                m.Ellipsoid(p, new Vector3(Rf(0.15f, 0.25f), 0.12f, Rf(0.15f, 0.25f)), H("B8B0A8"), MooMesh.Paint, i);
            }
            bool fence = variant == 0 || variant == 1 || variant == 3 || variant == 5;
            if (fence)
            {
                float a0 = variant == 0 ? 210f : variant == 1 ? 225f : variant == 3 ? 280f : 200f;
                int posts = 4;
                Vector3 prev = Vector3.zero;
                for (int k = 0; k < posts; k++)
                {
                    Vector3 p = PostBase(R, a0 + k * 15f);
                    m.Tube(p, p + new Vector3(0f, 0.75f, 0f), 0.065f, 0.055f, H("F2E6D0"), MooMesh.Wood, k);
                    if (k > 0)
                    {
                        m.Tube(prev + new Vector3(0f, 0.32f, 0f), p + new Vector3(0f, 0.32f, 0f), 0.038f, 0.038f, H("EADCC2"), MooMesh.Wood, k);
                        m.Tube(prev + new Vector3(0f, 0.6f, 0f), p + new Vector3(0f, 0.6f, 0f), 0.038f, 0.038f, H("EADCC2"), MooMesh.Wood, k);
                    }
                    prev = p;
                }
            }
            if (variant == 0)
            {
                // a hay bale
                var hp = new Vector3(1.6f, 0.4f, -1.6f);
                m.Tube(hp + new Vector3(-0.42f, 0f, 0.2f), hp + new Vector3(0.42f, 0f, -0.2f), 0.38f, 0.38f, H("E2B84E"), MooMesh.Paint, 0f, 14);
            }
            if (variant == 1 || variant == 4)
            {
                // a pond with lily pads
                var pc = variant == 1 ? new Vector3(0.3f, 0.255f, 0.1f) : new Vector3(-0.4f, 0.25f, 1.1f);
                float rx = variant == 1 ? 1.15f : 0.8f, rz = variant == 1 ? 0.85f : 0.55f;
                m.Disc(pc + new Vector3(0f, -0.005f, 0f), rx + 0.12f, rz + 0.12f, H("5E9E40"), MooMesh.Paint, 0f, 24);
                m.Disc(pc, rx, rz, H("4AA8E0"), MooMesh.Water, 0f, 24);
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 2.1f + 0.4f;
                    m.Disc(pc + new Vector3(Mathf.Cos(a) * rx * 0.55f, 0.012f, Mathf.Sin(a) * rz * 0.5f), 0.16f, 0.14f, H("4E9A3E"), MooMesh.Paint, 0f, 10);
                }
            }
            if (variant == 3)
            {
                // a milk can
                var cp = new Vector3(1.9f, 0.12f, -1.3f);
                m.Tube(cp, cp + new Vector3(0f, 0.55f, 0f), 0.2f, 0.17f, H("C6CCD6"), MooMesh.Gloss, 0f, 12);
                m.Tube(cp + new Vector3(0f, 0.55f, 0f), cp + new Vector3(0f, 0.72f, 0f), 0.1f, 0.1f, H("C6CCD6"), MooMesh.Gloss, 0f, 12);
                m.Ellipsoid(cp + new Vector3(0f, 0.76f, 0f), new Vector3(0.13f, 0.05f, 0.13f), H("AEB6C2"), MooMesh.Gloss);
                m.Tube(cp + new Vector3(0f, 0.3f, 0f), cp + new Vector3(0f, 0.34f, 0f), 0.205f, 0.205f, H("4A90E2"), MooMesh.Paint, 0f, 12);
            }
            if (variant == 2 || variant == 5)
            {
                // the monkey's tree: a trunk, one branch out to the grip, a round canopy
                bool flip = variant == 5;
                float sx = flip ? -1f : 1f;
                var tb = branch - new Vector3(sx * 1.25f, 2.3f, 0f);
                m.Tube(new[] { tb, tb + new Vector3(0.05f * sx, 1.2f, 0f), tb + new Vector3(-0.05f * sx, 2.2f, 0f), tb + new Vector3(0f, 2.9f, 0f) },
                       new[] { 0.24f, 0.19f, 0.16f, 0.12f }, H("7A5034"), MooMesh.Wood, 0f, 10);
                m.Tube(new[] { tb + new Vector3(-0.05f * sx, 2.15f, 0f), tb + new Vector3(0.6f * sx, 2.36f, 0f), branch + new Vector3(0.12f * sx, 0.0f, 0f) },
                       new[] { 0.11f, 0.085f, 0.065f }, H("7A5034"), MooMesh.Wood, 1f, 8);
                Color leaf = H("4E9A3E");
                m.Ellipsoid(tb + new Vector3(0f, 3.25f, 0f), new Vector3(1.0f, 0.78f, 0.95f), leaf, MooMesh.Foliage, 1f);
                m.Ellipsoid(tb + new Vector3(0.7f * sx, 3.0f, 0.25f), new Vector3(0.68f, 0.55f, 0.65f), leaf, MooMesh.Foliage, 2f);
                m.Ellipsoid(tb + new Vector3(-0.65f * sx, 3.05f, -0.2f), new Vector3(0.62f, 0.5f, 0.6f), leaf, MooMesh.Foliage, 3f);
                m.Ellipsoid(tb + new Vector3(0.1f * sx, 3.7f, 0.1f), new Vector3(0.6f, 0.5f, 0.6f), leaf, MooMesh.Foliage, 4f);
                for (int i = 0; i < 4; i++)   // a few fruit
                {
                    float a = i * 1.6f + 0.3f;
                    m.Sphere(tb + new Vector3(Mathf.Cos(a) * 0.85f, 3.0f + 0.25f * Mathf.Sin(a * 2f), Mathf.Sin(a) * 0.8f), 0.11f, H("FFB43A"), MooMesh.Gloss);
                }
            }
            return m;
        });
    }

    /// <summary>Height of the domed grass top at a share of the radius (the lathe profile).</summary>
    public static float GroundY(float share)
    {
        float[] rs = { 0f, 0.3f, 0.6f, 0.9f, 0.99f, 1.0f };
        float[] ys = { 0.26f, 0.24f, 0.2f, 0.11f, 0.0f, -0.1f };
        share = Mathf.Clamp01(share);
        for (int i = 1; i < rs.Length; i++)
            if (share <= rs[i]) return Mathf.Lerp(ys[i - 1], ys[i], (share - rs[i - 1]) / (rs[i] - rs[i - 1]));
        return ys[ys.Length - 1];
    }

    static bool TooClose(Vector3 p, List<Slot> slots, float d)
    {
        foreach (var s in slots)
        {
            Vector3 q = s.pos; q.y = 0f;
            Vector3 pp = p; pp.y = 0f;
            if ((q - pp).sqrMagnitude < d * d) return true;
        }
        return false;
    }

    static Vector3 PostBase(float R, float deg)
    {
        float a = deg * Mathf.Deg2Rad, r = R * 0.84f;
        return new Vector3(Mathf.Cos(a) * r, 0.26f - 0.15f * 0.84f * 0.84f, Mathf.Sin(a) * r);
    }

    static Vector3 PostTop(float R, float a0, int k) => PostBase(R, a0 + k * 15f) + new Vector3(0f, 0.9f, 0f);
}
