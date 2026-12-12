using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3.16 perf (2026-12-08): the track's leg cubes drawn by the SRP Batcher instead of one by one.
///
/// Why: every leg cube's look is set per cube through a MaterialPropertyBlock (PathDepthShading's route colour / reveal
/// alpha / self-light, LegStageColors' stage paint, ToonLegDesigns' leg number). A renderer with a property block is never
/// SRP Batcher compatible, so each of the ~200 visible cubes cost its own SetPass in the shadow, depth-normals and colour
/// passes: ~360 of the ~440 SetPass calls of a frame (editor measure, Overgrown Ruins / Verdant Spires). Cheap on an
/// iPhone, a real render-thread cost on mid-range Android (Vulkan).
///
/// How: just before the frame renders (RenderPipelineManager.beginContextRendering, after every painter has run), each
/// cube PathDepthShading draws gets its OWN copy of the material it is wearing (solid / fading / see-through: the one copy
/// is re-pointed when the cube changes material), the values in its property block are moved into that copy and the block
/// is cleared. The shader (PixelCheckpoint/FlatFaceBlockPixel) keeps all of those values in its UnityPerMaterial buffer, so
/// the copy draws exactly what the block drew - same shader variant, same numbers - and the SRP Batcher draws runs of them
/// under one SetPass. Painters keep writing property blocks as before; what a painter writes later is moved over on the
/// next frame (until then the block draws it, same look). Same-frame A/B in the editor: identical to the old path.
///
/// Readers that used to read a cube's block (corner props, runway tiles, gate parts, fork mirror / fade) call ReadBlock,
/// which hands back the same block they used to see. Things that wear a cube's material simply wear its copy. A released
/// copy waits ~2 s before it is reused, so nothing still wearing it can show another cube's colours.
///
/// Only in MainScene prop camera 3.16 (Scene316.Active); 3.15 is untouched. Remote off switch: perf_legBatch316 = false.
/// </summary>
public static class LegBatch316
{
    /// <summary>Remote Config off switch (read when PathDepthShading is enabled).</summary>
    public const string RemoteKey = "perf_legBatch316";

    // The per-cube values painters write into leg cube property blocks (all in FlatFaceBlockPixel's UnityPerMaterial).
    // The first three are written with SetColor, the rest with SetVector.
    static readonly int[] Ids =
    {
        Shader.PropertyToID("_BaseColor"), Shader.PropertyToID("_Color"), Shader.PropertyToID("_EmissionColor"),
        Shader.PropertyToID("_LegStageFace"), Shader.PropertyToID("_LegStageSel"), Shader.PropertyToID("_LegStageSel2"),
        Shader.PropertyToID("_ToonLeg"),
    };
    static readonly string[] Names = { "_BaseColor", "_Color", "_EmissionColor", "_LegStageFace", "_LegStageSel", "_LegStageSel2", "_ToonLeg" };
    const int ColourCount = 3;
    const int QuarantineFrames = 120;
    const int PoolCap = 300;
    const int NewCopiesPerFrame = 48;

    sealed class Slot
    {
        public Renderer r;
        public Material copy;                    // this cube's own material
        public Material template;                // ... a copy of this one right now
        public readonly Vector4[] v = new Vector4[Ids.Length];   // values moved out of the block (as the block uploads them)
        public int has;                          // bit i: Ids[i] has a value
    }

    struct Parked { public Material m; public int frame; }

    static readonly Dictionary<int, Slot> slots = new Dictionary<int, Slot>();
    static readonly Dictionary<Material, Material> templateOf = new Dictionary<Material, Material>();   // copy -> template
    static readonly Queue<Parked> pool = new Queue<Parked>();
    static readonly Stack<Slot> spareSlots = new Stack<Slot>();
    static readonly Dictionary<Shader, int> colourMasks = new Dictionary<Shader, int>();
    static MaterialPropertyBlock tmp;
    static int budgetFrame = -1, madeThisFrame;

    /// <summary>Batching is running (PathDepthShading turned it on for this scene).</summary>
    public static bool On { get; private set; }

    /// <summary>Copies alive (worn + parked), cubes batched - for probes.</summary>
    public static int Copies => templateOf.Count;
    public static int Cubes => slots.Count;

    /// <summary>Should PathDepthShading batch the legs in the active scene?</summary>
    public static bool Wanted => Scene316.Active && RemoteTuning.Bool(RemoteKey, true);

    /// <summary>Test only: while set, nothing is batched or moved (Sync does nothing).</summary>
    public static bool DebugHold;

    public static void Begin()
    {
        if (tmp == null) tmp = new MaterialPropertyBlock();
        On = true;
    }

    /// <summary>Everything back as it was (copies destroyed). The caller puts its renderers back on their own materials.</summary>
    public static void End()
    {
        On = false;
        foreach (var kv in templateOf) if (kv.Key != null) Object.Destroy(kv.Key);
        templateOf.Clear();
        slots.Clear();
        pool.Clear();
        spareSlots.Clear();
    }

    /// <summary>The material a copy was made from (anything else is returned as it is).</summary>
    public static Material Unwrap(Material m) => m != null && templateOf.TryGetValue(m, out Material t) && t != null ? t : m;

    /// <summary>Called for each shown leg renderer once a frame, after every painter, before rendering.</summary>
    public static void Sync(Renderer r)
    {
        if (DebugHold) return;
        Material cur = r.sharedMaterial;
        if (cur == null) return;
        int key = r.GetInstanceID();
        slots.TryGetValue(key, out Slot s);
        if (s == null || cur != s.copy)
        {
            if (templateOf.ContainsKey(cur)) return;   // wearing another cube's copy (set by a mirror): leave it alone
            if (s == null)
            {
                s = spareSlots.Count > 0 ? spareSlots.Pop() : new Slot();
                s.r = r;
                slots[key] = s;
            }
            if (s.copy == null)
            {
                // A level start shows ~200 cubes at once: their copies are made over a few frames (until then the
                // block draws them - same look, just not batched yet).
                if (Time.frameCount != budgetFrame) { budgetFrame = Time.frameCount; madeThisFrame = 0; }
                if (madeThisFrame >= NewCopiesPerFrame)
                {
                    if (s.has != 0) { r.GetPropertyBlock(tmp); Merge(s, tmp); r.SetPropertyBlock(tmp); }
                    return;
                }
                madeThisFrame++;
                s.copy = Take(cur);
            }
            else if (s.template != cur) Retarget(s.copy, cur);   // solid <-> fading <-> see-through
            s.template = cur;
            templateOf[s.copy] = cur;
            int mask = ColourMask(cur.shader);
            for (int i = 0; i < Ids.Length; i++)
                if ((s.has & (1 << i)) != 0) Put(s.copy, i, s.v[i], mask);
            r.sharedMaterial = s.copy;
        }
        if (!r.HasPropertyBlock()) return;
        r.GetPropertyBlock(tmp);
        Material c = s.copy;
        int cm = ColourMask(c.shader);
        for (int i = 0; i < Ids.Length; i++)
        {
            if (!tmp.HasVector(Ids[i])) continue;
            Vector4 v = tmp.GetVector(Ids[i]);   // the value the block would upload (a colour already in linear)
            if ((s.has & (1 << i)) != 0 && s.v[i] == v) continue;
            s.v[i] = v;
            s.has |= 1 << i;
            Put(c, i, v, cm);
        }
        r.SetPropertyBlock(null);
    }

    /// <summary>This renderer wears (or is about to wear) a copy.</summary>
    public static bool Holds(Renderer r) => slots.ContainsKey(r.GetInstanceID());

    /// <summary>The cube is gone (or hidden / no longer shaded): its copy is parked for reuse and the renderer is put back
    /// on its own material with its full block (same look). Safe with a destroyed renderer.</summary>
    public static void Release(Renderer r)
    {
        if (ReferenceEquals(r, null)) return;
        int key = r.GetInstanceID();
        if (!slots.TryGetValue(key, out Slot s)) return;
        slots.Remove(key);
        if (r != null && s.copy != null && r.sharedMaterial == s.copy && s.template != null)
        {
            r.GetPropertyBlock(tmp);
            Merge(s, tmp);
            r.SetPropertyBlock(tmp);
            r.sharedMaterial = s.template;
        }
        Park(s.copy);
        s.copy = s.template = null;
        s.r = null;
        s.has = 0;
        spareSlots.Push(s);
    }

    /// <summary>
    /// r.GetPropertyBlock(b), plus the values already moved into r's copy - i.e. exactly the block r would have had without
    /// batching. For code that reads a leg cube's paint / alpha off its block.
    /// </summary>
    public static void ReadBlock(Renderer r, MaterialPropertyBlock b)
    {
        r.GetPropertyBlock(b);
        if (!On || !slots.TryGetValue(r.GetInstanceID(), out Slot s) || s.has == 0) return;
        Merge(s, b);
    }

    /// <summary>Test only (with DebugHold): every batched cube back on its own material with its full block - the exact
    /// pre-3.16 draw - so a frame can be rendered both ways and compared. Clear DebugHold and the next frame batches again.</summary>
    public static int DebugUnbatchAll()
    {
        int n = 0;
        foreach (var s in slots.Values)
        {
            Renderer r = s.r;
            if (r == null || s.copy == null || r.sharedMaterial != s.copy) continue;
            r.GetPropertyBlock(tmp);
            Merge(s, tmp);
            r.SetPropertyBlock(tmp);
            r.sharedMaterial = s.template;
            n++;
        }
        return n;
    }

    // The values moved out of the block, put back into a block wherever it has none of its own (colours as colours, so a
    // GetColor reads them as they were written and the block uploads them exactly as before).
    static void Merge(Slot s, MaterialPropertyBlock b)
    {
        for (int i = 0; i < Ids.Length; i++)
        {
            if ((s.has & (1 << i)) == 0 || b.HasVector(Ids[i])) continue;
            Vector4 v = s.v[i];
            if (i < ColourCount) b.SetColor(Ids[i], new Color(v.x, v.y, v.z, v.w).gamma);
            else b.SetVector(Ids[i], v);
        }
    }

    // A material converts a Color-typed property from gamma to linear when it uploads it (a block uploads what GetVector
    // reads). So a colour goes in as its gamma value - the upload turns it back into exactly v; a vector goes in as is.
    static void Put(Material m, int i, Vector4 v, int colourMask)
    {
        if ((colourMask & (1 << i)) != 0) m.SetColor(Ids[i], new Color(v.x, v.y, v.z, v.w).gamma);
        else m.SetVector(Ids[i], v);
    }

    // Bit i: Ids[i] is a Color property of this shader (and the project is in linear colour space).
    static int ColourMask(Shader sh)
    {
        if (sh == null || QualitySettings.activeColorSpace != ColorSpace.Linear) return 0;
        if (colourMasks.TryGetValue(sh, out int mask)) return mask;
        mask = 0;
        for (int i = 0; i < Ids.Length; i++)
        {
            int p = sh.FindPropertyIndex(Names[i]);
            if (p >= 0 && sh.GetPropertyType(p) == UnityEngine.Rendering.ShaderPropertyType.Color) mask |= 1 << i;
        }
        colourMasks[sh] = mask;
        return mask;
    }

    // The copy becomes a copy of another material: everything it has (values, render queue, passes, keywords, name - the
    // vines tell a see-through leg by its "(Ghost)" name) from that one; the cube's own values go back on after.
    static void Retarget(Material copy, Material t)
    {
        if (copy.shader != t.shader) copy.shader = t.shader;
        copy.CopyPropertiesFromMaterial(t);      // values, render queue, pass switches - but not keywords
        copy.enabledKeywords = t.enabledKeywords;
        copy.name = t.name;
    }

    static Material Take(Material template)
    {
        if (pool.Count > 0 && Time.frameCount - pool.Peek().frame > QuarantineFrames)
        {
            Material m = pool.Dequeue().m;
            if (m != null)
            {
                Retarget(m, template);
                return m;
            }
        }
        return new Material(template) { name = template.name };
    }

    static void Park(Material m)
    {
        if (m == null) return;
        if (pool.Count >= PoolCap)
        {
            templateOf.Remove(m);
            Object.Destroy(m);
            return;
        }
        pool.Enqueue(new Parked { m = m, frame = Time.frameCount });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        On = false;
        DebugHold = false;
        templateOf.Clear();
        slots.Clear();
        pool.Clear();
        spareSlots.Clear();
        colourMasks.Clear();
        tmp = null;
        budgetFrame = -1;
    }
}
