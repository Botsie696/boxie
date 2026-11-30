// Live facial expressions for a 4-faced cube character (Tripo "<Side>_<Control>" blendshapes, e.g. AngerFace).
// Every face (Front / Left / Back / Right) has its own mood loop: it holds an emotion for a while, then blends
// smoothly into the next one from its own list. On top of the mood each face blinks on its own timer and its
// eyes glance around a little, so the four faces never move in lock-step.
//
// Game code can override the loop:  SetAll(Emotion.Shocked, 1.5f)  or  Set(Side.Front, Emotion.Happy, 2f).
using System.Collections.Generic;
using UnityEngine;

namespace Boxy
{
    [DisallowMultipleComponent]
    public class CubeFaceEmotions : MonoBehaviour
    {
        public enum Side { Front, Left, Back, Right }
        public enum Emotion { Neutral, Angry, Furious, Grumpy, Smug, Sad, Shocked, Happy, Cheeky }

        [System.Serializable]
        public class FaceMoods
        {
            public Side side;
            public Emotion[] loop = { Emotion.Angry };
        }

        public SkinnedMeshRenderer face;

        [Tooltip("Each face's own emotion loop.")]
        public FaceMoods[] moods =
        {
            new FaceMoods { side = Side.Front, loop = new[] { Emotion.Angry, Emotion.Furious, Emotion.Grumpy, Emotion.Angry, Emotion.Shocked } },
            new FaceMoods { side = Side.Left,  loop = new[] { Emotion.Smug, Emotion.Cheeky, Emotion.Happy, Emotion.Smug } },
            new FaceMoods { side = Side.Back,  loop = new[] { Emotion.Sad, Emotion.Grumpy, Emotion.Sad, Emotion.Shocked } },
            new FaceMoods { side = Side.Right, loop = new[] { Emotion.Happy, Emotion.Cheeky, Emotion.Shocked, Emotion.Happy } },
        };

        [Header("Timing")]
        public Vector2 holdSeconds = new Vector2(1.4f, 2.8f);
        [Tooltip("Seconds to blend from one emotion to the next.")]
        public float blendSeconds = 0.25f;
        public Vector2 blinkInterval = new Vector2(2f, 4.5f);
        public float blinkSeconds = 0.13f;

        [Header("Gaze")]
        [Range(0f, 100f)] public float gazeAmount = 45f;
        public Vector2 gazeInterval = new Vector2(0.8f, 2.2f);

        static readonly string[] Controls =
        {
            "BrowAngry", "BrowSad", "BrowRaise", "BrowRaiseL", "BrowRaiseR", "EyesBlink", "EyesNarrow", "EyesSquint",
            "EyesWide", "EyesSad", "LookLeft", "LookRight", "LookUp", "LookDown", "MouthSmile", "MouthFrown",
            "MouthOpen", "MouthSnarl", "SmirkL", "SmirkR", "Tongue",
        };
        const int Blink = 5, LookL = 10, LookR = 11, LookU = 12, LookD = 13;

        // control -> weight (0..100) for each emotion; anything not listed is 0
        static readonly Dictionary<Emotion, (int, float)[]> Presets = new Dictionary<Emotion, (int, float)[]>
        {
            { Emotion.Neutral, new (int, float)[0] },
            { Emotion.Angry,   new[] { (0, 100f), (6, 55f), (15, 45f), (17, 60f) } },
            { Emotion.Furious, new[] { (0, 100f), (8, 35f), (16, 75f), (17, 100f) } },
            { Emotion.Grumpy,  new[] { (0, 60f), (6, 40f), (15, 85f) } },
            { Emotion.Smug,    new[] { (3, 85f), (7, 45f), (19, 100f) } },
            { Emotion.Sad,     new[] { (1, 100f), (9, 85f), (15, 70f) } },
            { Emotion.Shocked, new[] { (2, 100f), (8, 100f), (16, 80f) } },
            { Emotion.Happy,   new[] { (2, 35f), (7, 50f), (14, 100f) } },
            { Emotion.Cheeky,  new[] { (4, 60f), (7, 35f), (14, 60f), (16, 30f), (18, 45f), (20, 100f) } },
        };

        class FaceState
        {
            public int[] index = new int[Controls.Length];   // blendshape index per control, -1 = missing
            public float[] from = new float[Controls.Length], to = new float[Controls.Length], current = new float[Controls.Length];
            public Emotion[] loop;
            public int step;
            public float blend = 1f, nextMood, nextBlink, blinkT = -1f, nextGaze;
            public Vector2 gaze, gazeTarget;
            public float overrideUntil = -1f;
        }

        readonly FaceState[] faces = new FaceState[4];
        bool ready;

        void Awake()
        {
            if (face == null) face = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (face == null || face.sharedMesh == null) { enabled = false; return; }
            Mesh m = face.sharedMesh;
            float now = Time.time;
            for (int s = 0; s < 4; s++)
            {
                var f = new FaceState();
                string prefix = ((Side)s).ToString() + "_";
                for (int c = 0; c < Controls.Length; c++) f.index[c] = m.GetBlendShapeIndex(prefix + Controls[c]);
                f.loop = LoopFor((Side)s);
                f.step = Random.Range(0, f.loop.Length);
                Target(f, f.loop[f.step]);
                System.Array.Copy(f.to, f.current, f.to.Length);
                f.nextMood = now + Random.Range(holdSeconds.x, holdSeconds.y);
                f.nextBlink = now + Random.Range(blinkInterval.x, blinkInterval.y);
                f.nextGaze = now + Random.Range(gazeInterval.x, gazeInterval.y);
                faces[s] = f;
            }
            ready = true;
        }

        Emotion[] LoopFor(Side s)
        {
            foreach (var fm in moods) if (fm != null && fm.side == s && fm.loop != null && fm.loop.Length > 0) return fm.loop;
            return new[] { Emotion.Neutral };
        }

        static void Target(FaceState f, Emotion e)
        {
            System.Array.Copy(f.current, f.from, f.current.Length);
            System.Array.Clear(f.to, 0, f.to.Length);
            foreach (var (c, w) in Presets[e]) f.to[c] = w;
            f.blend = 0f;
        }

        /// <summary>Show this emotion on one face for a while, then it goes back to its own loop.</summary>
        public void Set(Side side, Emotion e, float seconds = 1.5f)
        {
            if (!ready) return;
            var f = faces[(int)side];
            Target(f, e);
            f.overrideUntil = Time.time + seconds;
            f.nextMood = f.overrideUntil;
        }

        /// <summary>Every face shows this emotion for a while (e.g. Shocked on a crash, Happy on a coin streak).</summary>
        public void SetAll(Emotion e, float seconds = 1.5f)
        {
            for (int s = 0; s < 4; s++) Set((Side)s, e, seconds);
        }

        void Update()
        {
            if (!ready) return;
            float now = Time.time, dt = Time.deltaTime;
            for (int s = 0; s < 4; s++)
            {
                var f = faces[s];

                if (now >= f.nextMood)
                {
                    f.step = (f.step + 1) % f.loop.Length;
                    Target(f, f.loop[f.step]);
                    f.nextMood = now + Random.Range(holdSeconds.x, holdSeconds.y);
                }

                if (f.blend < 1f)
                {
                    f.blend = Mathf.Min(1f, f.blend + dt / Mathf.Max(0.01f, blendSeconds));
                    float e = f.blend * f.blend * (3f - 2f * f.blend);
                    for (int c = 0; c < f.current.Length; c++) f.current[c] = Mathf.Lerp(f.from[c], f.to[c], e);
                }

                // blink: a quick close-open on its own timer
                float blink = 0f;
                if (f.blinkT < 0f && now >= f.nextBlink) f.blinkT = 0f;
                if (f.blinkT >= 0f)
                {
                    f.blinkT += dt / blinkSeconds;
                    blink = Mathf.Sin(Mathf.Clamp01(f.blinkT) * Mathf.PI) * 100f;
                    if (f.blinkT >= 1f) { f.blinkT = -1f; f.nextBlink = now + Random.Range(blinkInterval.x, blinkInterval.y); }
                }

                // gaze: hop to a new spot, ease there
                if (now >= f.nextGaze)
                {
                    f.gazeTarget = Random.value < 0.35f ? Vector2.zero : Random.insideUnitCircle;
                    f.nextGaze = now + Random.Range(gazeInterval.x, gazeInterval.y);
                }
                f.gaze = Vector2.Lerp(f.gaze, f.gazeTarget, 1f - Mathf.Exp(-dt * 14f));

                for (int c = 0; c < Controls.Length; c++)
                {
                    int bi = f.index[c];
                    if (bi < 0) continue;
                    float w = f.current[c];
                    if (c == Blink) w = Mathf.Max(w, blink);
                    else if (c == LookL) w += Mathf.Max(0f, -f.gaze.x) * gazeAmount;
                    else if (c == LookR) w += Mathf.Max(0f, f.gaze.x) * gazeAmount;
                    else if (c == LookU) w += Mathf.Max(0f, f.gaze.y) * gazeAmount;
                    else if (c == LookD) w += Mathf.Max(0f, -f.gaze.y) * gazeAmount;
                    w = Mathf.Clamp(w, 0f, 100f);
                    if (Mathf.Abs(face.GetBlendShapeWeight(bi) - w) > 0.05f) face.SetBlendShapeWeight(bi, w);
                }
            }
        }
    }
}
