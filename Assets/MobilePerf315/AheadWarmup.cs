using System.Collections.Generic;
using System.Text;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

/// <summary>
/// BACKGROUND SHADER WARM-UP BUILT ON THE PHONE (2026-12-08). User: "crimson during obstacle first leg, just entering,
/// screen gets stuck there too, similarly other levels can happen ... we cannot at any cost have this ... seamless both
/// across IOS and android". On a fresh install the phone compiles every shader set-up the first time it is drawn, on the
/// main thread (Metal / Vulkan): an obstacle leg's chase camera, a door, a new world = a freeze. Collections recorded on
/// a phone would let worker threads do it, but they need a recording per device type.
///
/// This builds those collections on the phone itself, while the game runs:
///   1. Templates: the render-target set-up of each kind of pass (forward, shadow caster, depth) and the pass-wide
///      keywords (fog, shadows, lights) are read from what the phone has really drawn - ShaderWarmupRecorder's trace,
///      the phone's learned collections, or a short trace of its own.
///   2. Everything that WILL be drawn is described with those templates: every mesh renderer in the scene, even far
///      out of view (legs, obstacles and corner props are laid 15 legs ahead, the next world is built before its door),
///      plus DoorWarmup's per-level look lists - the material's shader, its passes, keywords, blend state, the mesh's
///      vertex layout.
///   3. Each batch is warmed on worker threads, a few set-ups per step (WarmUpProgressively), so nothing waits on
///      the main thread. A warmed set-up is then handed to DoorWarmup, which draws it once sub-pixel on a straight (cheap
///      when the workers did their job, and still never on a corner / obstacle entry when they could not).
/// Off in the editor's own D3D11 (nothing to warm there); the templates + batches are still built so it can be checked
/// (AheadWarmup.Report).
/// </summary>
public class AheadWarmup : MonoBehaviour
{
    public static bool On = true;
    /// <summary>Seconds between two scans of the scene for new renderers.</summary>
    public static float ScanEvery = 1.25f;
    /// <summary>Set-ups handed to the worker threads per step.</summary>
    public static int StatesPerStep = 3;
    /// <summary>Own template trace length when nothing else traces (seconds of rendering).</summary>
    public static float OwnTraceSeconds = 1.5f;
    /// <summary>No templates after this long: give up for this scene (DoorWarmup's own draws carry on alone).</summary>
    public static float GiveUpAfter = 15f;

    public static AheadWarmup Instance { get; private set; }
    public static int Offered, VariantsAdded, StatesAdded, BatchesStarted, BatchesWarmed, HandedOver;
    /// <summary>The longest main-thread time this component took in one frame (ms), and of that the scene query alone.</summary>
    public static float MaxFrameMs, MaxFindMs;
    /// <summary>Main-thread milliseconds a frame for scanning + describing (the scene query itself is one call).</summary>
    public static float FrameBudgetMs = 0.6f;
    long frameStart;
    MeshRenderer[] scanList;
    int scanAt;
    float Elapsed() => (System.Diagnostics.Stopwatch.GetTimestamp() - frameStart) * 1000f / System.Diagnostics.Stopwatch.Frequency;
    bool OverBudget() => Elapsed() >= FrameBudgetMs;
    public static string Report = "";
    /// <summary>Why the templates are not there yet (tests).</summary>
    public static string LastWhy = "";

    static readonly HashSet<string> addedKeys = new HashSet<string>();   // set-ups described this launch

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        addedKeys.Clear(); Instance = null; Report = "";
        Offered = VariantsAdded = StatesAdded = BatchesStarted = BatchesWarmed = HandedOver = 0;
        MaxFrameMs = MaxFindMs = 0f;
    }

    /// <summary>The APIs whose collections warm on worker threads.</summary>
    public static bool CanWarm
    {
        get
        {
            var d = SystemInfo.graphicsDeviceType;
            return d == GraphicsDeviceType.Metal || d == GraphicsDeviceType.Vulkan || d == GraphicsDeviceType.Direct3D12;
        }
    }

    /// <summary>A mesh + material that will be drawn (DoorWarmup's look lists). Renderer may be null.</summary>
    public static void Offer(Material mat, Mesh mesh, int submesh, Renderer r, bool shadows, bool handOver = false)
    {
        if (Instance == null || mat == null || mesh == null) return;
        Instance.waiting.Add(new Item { mat = mat, mesh = mesh, sub = submesh, r = r, shadows = shadows, handOver = handOver });
        Offered++;
    }

    struct Item { public Material mat; public Mesh mesh; public int sub; public Renderer r; public bool shadows, handOver; }

    class Family
    {
        public readonly List<GraphicsStateCollection.GraphicsState> states = new List<GraphicsStateCollection.GraphicsState>();
        public readonly List<string> globalOn = new List<string>();
    }

    class Batch
    {
        public GraphicsStateCollection c;
        public JobHandle h;
        public bool started, whole;
        public int lastDone, stalls;
        public readonly List<Item> handOver = new List<Item>();
    }

    static readonly ShaderTagId LightMode = new ShaderTagId("LightMode");
    static readonly ShaderTagId RenderPipeline = new ShaderTagId("RenderPipeline");
    const string SrcBlend = "_SrcBlend", DstBlend = "_DstBlend", SrcBlendA = "_SrcBlendAlpha", DstBlendA = "_DstBlendAlpha",
                 ZWrite = "_ZWrite", Cull = "_Cull";

    readonly Dictionary<string, Family> families = new Dictionary<string, Family>();
    readonly List<Item> waiting = new List<Item>();
    readonly List<Batch> batches = new List<Batch>();
    readonly HashSet<int> seenRenderers = new HashSet<int>();
    readonly HashSet<(int, int, int, bool)> seenPairs = new HashSet<(int, int, int, bool)>();
    readonly Dictionary<int, string> layoutOf = new Dictionary<int, string>();
    Batch building;
    bool ready, gaveUp;
    float startedAt, nextScan, nextTemplateTry;
    GraphicsStateCollection ownTrace;
    float ownTraceEnds = -1f;
    bool ownTraceDone;
    MeshRenderer dummy;

    void Awake()
    {
        Instance = this;
        startedAt = Time.realtimeSinceStartup;
        nextTemplateTry = startedAt + 1f;   // a second of real rendering first
        var go = new GameObject("AheadWarmup dummy renderer");
        go.SetActive(false);
        go.transform.SetParent(transform, false);
        dummy = go.AddComponent<MeshRenderer>();
    }

    void Update()
    {
        if (!On || gaveUp) { waiting.Clear(); return; }
        float now = Time.realtimeSinceStartup;
        try
        {
            if (!ready)
            {
                OwnTrace(now);
                if (now >= nextTemplateTry) { nextTemplateTry = now + 1f; ready = BuildTemplates(); }
                if (!ready && now - startedAt > GiveUpAfter) { gaveUp = true; Log("no templates after " + GiveUpAfter + " s: off for this scene (" + LastWhy + ")"); }
                if (!ready) return;
            }
            frameStart = System.Diagnostics.Stopwatch.GetTimestamp();
            if (scanList == null && now >= nextScan)
            {
                scanList = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                scanAt = 0;
                float f = Elapsed();
                if (f > MaxFindMs) MaxFindMs = f;
                if (f > MaxFrameMs) MaxFrameMs = f;
                return;   // the query has this frame to itself
            }
            if (scanList != null && !OverBudget())
            {
                ScanSome();
                if (scanAt >= scanList.Length) { scanList = null; nextScan = now + ScanEvery; }
            }
            if (!OverBudget()) Describe();
            Pump();
            float ms = Elapsed();
            if (ms > MaxFrameMs) MaxFrameMs = ms;
        }
        catch (System.Exception e)
        {
            gaveUp = true;   // never let the warm-up hurt the game
            Debug.LogWarning("[AheadWarmup] off: " + e.Message);
        }
    }

    // ---------------------------------------------------------------- templates

    void OwnTrace(float now)
    {
        if (ownTraceDone) return;
        if (ownTrace == null)
        {
            if (now - startedAt < 1.2f) return;   // the recorder's trace (and the phone's learned files) come first
            var rec = ShaderWarmupRecorder.Instance;
            if (rec != null && rec.Tracing != null) return;
            ownTrace = NewCollection();
            ownTrace.BeginTrace();
            ownTraceEnds = now + OwnTraceSeconds;
        }
        else if (now >= ownTraceEnds)
        {
            ownTrace.EndTrace();
            ownTraceDone = true;
            nextTemplateTry = now;
        }
    }

    bool BuildTemplates()
    {
        var sources = new List<GraphicsStateCollection>();
        var rec = ShaderWarmupRecorder.Instance;
        if (rec != null && rec.Tracing != null) sources.Add(rec.Tracing);
        sources.AddRange(ShaderWarmup.TemplateSources);
        if (ownTraceDone && ownTrace != null) sources.Add(ownTrace);

        var variants = new List<GraphicsStateCollection.ShaderVariant>();
        var states = new List<GraphicsStateCollection.GraphicsState>();
        var sigs = new Dictionary<string, Dictionary<string, (int n, GraphicsStateCollection.GraphicsState s)>>();
        var records = new Dictionary<string, List<(Shader sh, HashSet<string> on)>>();
        var why = new StringBuilder();
        foreach (var src in sources)
        {
            if (src == null) continue;
            why.Append(src.graphicsDeviceType).Append(' ').Append(src.variantCount).Append("v/").Append(src.totalGraphicsStateCount).Append("s ");
            if (src.graphicsDeviceType != SystemInfo.graphicsDeviceType) continue;
            variants.Clear();
            src.GetVariants(variants);
            foreach (var v in variants)
            {
                if (v.shader == null) continue;
                string f = FamilyOf(v.shader, v.passId);
                if (f == null) { why.Append('[').Append(v.shader.FindPassTagValue((int)v.passId.SubshaderIndex, (int)v.passId.PassIndex, LightMode).name).Append(']'); continue; }
                states.Clear();
                src.GetGraphicsStatesForVariant(v, states);
                // D3D11 (the editor) traces variants only: a stand-in state there, so the rest can be checked (nothing warms)
                if (states.Count == 0 && !CanWarm) states.Add(StandIn());
                if (states.Count == 0) continue;
                if (!sigs.TryGetValue(f, out var bySig)) sigs[f] = bySig = new Dictionary<string, (int, GraphicsStateCollection.GraphicsState)>();
                foreach (var s in states)
                {
                    string sig = TargetSig(s);
                    bySig[sig] = bySig.TryGetValue(sig, out var e) ? (e.n + 1, e.s) : (1, s);
                }
                var on = new HashSet<string>();
                if (v.keywords != null)
                    foreach (var k in v.keywords) if (k.isValid && k.isOverridable) on.Add(k.name);
                if (!records.TryGetValue(f, out var list)) records[f] = list = new List<(Shader, HashSet<string>)>();
                list.Add((v.shader, on));
            }
        }
        if (!sigs.ContainsKey("Forward"))
        {
            LastWhy = sources.Count + " source(s): " + why;
            return false;
        }

        families.Clear();
        var sb = new StringBuilder();
        foreach (var kv in sigs)
        {
            var fam = new Family();
            int total = 0;
            foreach (var e in kv.Value.Values) total += e.n;
            var ordered = new List<(int n, GraphicsStateCollection.GraphicsState s)>(kv.Value.Values);
            ordered.Sort((a, b) => b.n.CompareTo(a.n));
            for (int i = 0; i < ordered.Count && fam.states.Count < 2; i++)
                if (i == 0 || ordered[i].n >= total * 0.15f) fam.states.Add(ordered[i].s);

            // pass-wide keywords: on in most of the traced variants whose shader has them
            var names = new HashSet<string>();
            foreach (var r in records[kv.Key]) names.UnionWith(r.on);
            foreach (string n in names)
            {
                int onN = 0, declared = 0;
                foreach (var r in records[kv.Key])
                {
                    if (r.on.Contains(n)) { onN++; declared++; }
                    else if (r.sh.keywordSpace.FindKeyword(n).isValid) declared++;
                }
                if (declared > 0 && onN >= declared * 0.6f) fam.globalOn.Add(n);
            }
            fam.globalOn.Sort(System.StringComparer.Ordinal);
            families[kv.Key] = fam;
            sb.Append(kv.Key).Append(": ").Append(fam.states.Count).Append(" target set-up(s) of ").Append(kv.Value.Count)
              .Append(", keywords [").Append(string.Join(" ", fam.globalOn)).Append("]; ");
        }
        Log("templates from " + sources.Count + " collection(s): " + sb);
        return true;
    }

    static GraphicsStateCollection.GraphicsState StandIn()
    {
        var st = new GraphicsStateCollection.GraphicsState();
        var att = new Unity.Collections.NativeArray<AttachmentDescriptor>(2, Unity.Collections.Allocator.Temp);
        att[0] = new AttachmentDescriptor(GraphicsFormat.R8G8B8A8_SRGB);
        att[1] = new AttachmentDescriptor(GraphicsFormat.D32_SFloat_S8_UInt);
        var sp = new Unity.Collections.NativeArray<SubPassDescriptor>(1, Unity.Collections.Allocator.Temp);
        sp[0] = new SubPassDescriptor { colorOutputs = new AttachmentIndexArray(new[] { 0 }) };
        st.SetRenderPassData(1, att, sp, 0, 1, -1);
        att.Dispose();
        sp.Dispose();
        return st;
    }

    static string FamilyOf(Shader s, PassIdentifier p)
    {
        string lm = s.FindPassTagValue((int)p.SubshaderIndex, (int)p.PassIndex, LightMode).name;   // comes back in capitals
        switch (lm == null ? "" : lm.ToUpperInvariant())
        {
            case "": case "SRPDEFAULTUNLIT": case "UNIVERSALFORWARD": case "UNIVERSALFORWARDONLY": return "Forward";
            case "SHADOWCASTER": return "ShadowCaster";
            case "DEPTHONLY": return "DepthOnly";
            case "DEPTHNORMALS": case "DEPTHNORMALSONLY": return "DepthNormals";
            default: return null;   // Meta, 2D, motion vectors, GBuffer: never drawn by this game
        }
    }

    static string TargetSig(GraphicsStateCollection.GraphicsState s)
    {
        var sb = new StringBuilder();
        sb.Append(s.sampleCount).Append('|').Append(s.depthAttachmentIndex).Append('|').Append(s.subPassIndex).Append('|')
          .Append(s.invertProjection).Append('|').Append(s.depthBias).Append('|').Append(s.slopeDepthBias);
        if (s.attachments != null) foreach (var a in s.attachments) sb.Append('|').Append((int)a.graphicsFormat);
        return sb.ToString();
    }

    // ---------------------------------------------------------------- what will be drawn

    void ScanSome()
    {
        int added = 0;
        for (; scanAt < scanList.Length; scanAt++)
        {
            if ((scanAt & 7) == 7 && OverBudget()) break;   // the rest next frame
            var r = scanList[scanAt];
            if (r == null || !r.enabled || r.gameObject.layer == 5) continue;   // 5 = UI
            if (!seenRenderers.Add(r.GetInstanceID())) continue;
            var mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null || mesh.subMeshCount == 0) continue;
            bool shadows = r.shadowCastingMode != ShadowCastingMode.Off;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = LegBatch316.Unwrap(mats[i]);   // 3.16 leg copies: described once, as their material
                if (m == null || m.shader == null) continue;
                int sub = Mathf.Min(i, mesh.subMeshCount - 1);
                if (!seenPairs.Add((m.GetInstanceID(), mesh.GetInstanceID(), sub, shadows))) continue;
                waiting.Add(new Item { mat = m, mesh = mesh, sub = sub, r = r, shadows = shadows, handOver = !r.isVisible });
                added++;
            }
        }
        Offered += added;
    }

    void Describe()
    {
        int n = 0;
        for (; n < waiting.Count; n++)
        {
            if (n > 0 && OverBudget()) break;
            Item it = waiting[n];
            if (building == null) building = new Batch { c = NewCollection() };
            if (Add(building.c, it) && it.handOver && it.r != null) building.handOver.Add(it);
        }
        waiting.RemoveRange(0, n);
        if (building != null && (waiting.Count == 0 || building.c.totalGraphicsStateCount >= 48))
        {
            if (building.c.totalGraphicsStateCount > 0) { batches.Add(building); BatchesStarted++; }
            building = null;
        }
    }

    bool Add(GraphicsStateCollection c, Item it)
    {
        Material m = it.mat;
        Mesh mesh = it.mesh;
        if (m == null || mesh == null || m.shader == null || mesh.subMeshCount == 0) return false;
        Shader sh = m.shader;
        int ss = Subshader(sh);
        int passes = sh.GetPassCountInSubshader(ss);
        string layout = Layout(mesh);
        LocalKeyword[] matKw = m.enabledKeywords;
        int sub = Mathf.Clamp(it.sub, 0, mesh.subMeshCount - 1);
        bool any = false;
        for (int p = 0; p < passes; p++)
        {
            var pid = new PassIdentifier((uint)ss, (uint)p);
            string f = FamilyOf(sh, pid);
            if (f == null || (f == "ShadowCaster" && !it.shadows)) continue;
            if (!families.TryGetValue(f, out Family fam) || fam.states.Count == 0) continue;
            string lm = sh.FindPassTagValue(ss, p, LightMode).name;
            if (!string.IsNullOrEmpty(lm) && !m.GetShaderPassEnabled(lm)) continue;
            LocalKeyword[] kw = Keywords(sh, matKw, fam);
            string key = sh.GetInstanceID() + "/" + ss + "/" + p + "/" + Names(kw) + "/" + layout + "/" + (f == "Forward" ? StateSig(m, sh) : "");
            if (!addedKeys.Add(key)) continue;
            c.AddVariant(sh, pid, kw);
            VariantsAdded++;
            foreach (var t in fam.states)
            {
                var st = t;
                st.vertexAttributes = null;   // fresh arrays from the mesh, never the template's
                st.SetMeshData(mesh, sub, it.r != null ? it.r : dummy);
                st.SetRenderStateData(sh, pid);
                if (f == "Forward") ApplyMaterialState(ref st, m, sh);
                if (c.AddGraphicsStateForVariant(sh, pid, kw, st)) { StatesAdded++; any = true; }
            }
        }
        return any;
    }

    static int Subshader(Shader s)
    {
        int n = s.subshaderCount;
        for (int i = 0; i < n; i++)
        {
            string rp = s.FindSubshaderTagValue(i, RenderPipeline).name;
            if (string.IsNullOrEmpty(rp) || rp == "UniversalPipeline") return i;
        }
        return 0;
    }

    static readonly List<LocalKeyword> kwList = new List<LocalKeyword>();
    static readonly HashSet<string> kwNames = new HashSet<string>();

    static LocalKeyword[] Keywords(Shader sh, LocalKeyword[] matKw, Family fam)
    {
        kwList.Clear(); kwNames.Clear();
        if (matKw != null) foreach (var k in matKw) if (k.isValid && kwNames.Add(k.name)) kwList.Add(k);
        var space = sh.keywordSpace;
        foreach (string n in fam.globalOn)
        {
            if (kwNames.Contains(n)) continue;
            var k = space.FindKeyword(n);
            if (k.isValid && k.isOverridable) { kwList.Add(k); kwNames.Add(n); }
        }
        kwList.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return kwList.ToArray();
    }

    static string Names(LocalKeyword[] kw)
    {
        var sb = new StringBuilder();
        foreach (var k in kw) sb.Append(k.name).Append(' ');
        return sb.ToString();
    }

    string Layout(Mesh mesh)
    {
        int id = mesh.GetInstanceID();
        if (layoutOf.TryGetValue(id, out string s)) return s;
        var sb = new StringBuilder();
        foreach (var a in mesh.GetVertexAttributes())
            sb.Append((int)a.attribute).Append(':').Append((int)a.format).Append('x').Append(a.dimension).Append('@').Append(a.stream).Append(' ');
        sb.Append(mesh.GetTopology(0));
        return layoutOf[id] = sb.ToString();
    }

    // blend / depth write / cull a material sets through properties (transparent and double-sided materials)
    static bool Changed(Material m, Shader sh, string id, out float v)
    {
        v = 0f;
        if (!m.HasProperty(id)) return false;
        v = m.GetFloat(id);
        try
        {
            int idx = sh.FindPropertyIndex(id);
            if (idx < 0) return false;
            var t = sh.GetPropertyType(idx);
            if (t != ShaderPropertyType.Float && t != ShaderPropertyType.Range) return false;
            return Mathf.Abs(sh.GetPropertyDefaultFloatValue(idx) - v) > 0.01f;
        }
        catch { return false; }
    }

    static string StateSig(Material m, Shader sh)
    {
        var sb = new StringBuilder();
        if (Changed(m, sh, SrcBlend, out float a)) sb.Append('s').Append(a);
        if (Changed(m, sh, DstBlend, out float b)) sb.Append('d').Append(b);
        if (Changed(m, sh, SrcBlendA, out float c)) sb.Append('S').Append(c);
        if (Changed(m, sh, DstBlendA, out float d)) sb.Append('D').Append(d);
        if (Changed(m, sh, ZWrite, out float z)) sb.Append('z').Append(z);
        if (Changed(m, sh, Cull, out float u)) sb.Append('c').Append(u);
        return sb.ToString();
    }

    static void ApplyMaterialState(ref GraphicsStateCollection.GraphicsState st, Material m, Shader sh)
    {
        RenderStateBlock rs = st.renderState;
        BlendState bs = rs.blendState;
        RenderTargetBlendState t0 = bs.blendState0;
        bool blend = false;
        if (Changed(m, sh, SrcBlend, out float v)) { t0.sourceColorBlendMode = (BlendMode)(int)v; blend = true; }
        if (Changed(m, sh, DstBlend, out v)) { t0.destinationColorBlendMode = (BlendMode)(int)v; blend = true; }
        if (Changed(m, sh, SrcBlendA, out v)) { t0.sourceAlphaBlendMode = (BlendMode)(int)v; blend = true; }
        else if (blend && !m.HasProperty(SrcBlendA)) t0.sourceAlphaBlendMode = t0.sourceColorBlendMode;
        if (Changed(m, sh, DstBlendA, out v)) { t0.destinationAlphaBlendMode = (BlendMode)(int)v; blend = true; }
        else if (blend && !m.HasProperty(DstBlendA)) t0.destinationAlphaBlendMode = t0.destinationColorBlendMode;
        if (blend) { bs.blendState0 = t0; rs.blendState = bs; rs.mask |= RenderStateMask.Blend; }
        if (Changed(m, sh, ZWrite, out v))
        {
            DepthState ds = rs.depthState;
            ds.writeEnabled = v > 0.5f;
            rs.depthState = ds;
            rs.mask |= RenderStateMask.Depth;
        }
        if (Changed(m, sh, Cull, out v))
        {
            RasterState r = rs.rasterState;
            r.cullingMode = (CullMode)(int)v;
            rs.rasterState = r;
            rs.mask |= RenderStateMask.Raster;
        }
        st.renderState = rs;
    }

    // ---------------------------------------------------------------- warming

    void Pump()
    {
        if (batches.Count == 0) return;
        Batch b = batches[0];   // one batch at a time, a few set-ups a step: the game's own jobs keep their workers
        if (b.started)
        {
            if (!b.h.IsCompleted) return;
            b.h.Complete();
        }
        if (!CanWarm || b.c.isWarmedUp || (b.started && b.whole)) { Done(b); return; }
        int done = b.c.completedWarmupCount;
        if (b.started)
        {
            if (done != b.lastDone) b.stalls = 0;
            else if (++b.stalls > 2) b.whole = true;   // progressive steps not advancing: the rest at once
        }
        b.lastDone = done;
        b.started = true;
        b.h = b.whole ? b.c.WarmUp() : b.c.WarmUpProgressively(StatesPerStep);
    }

    void Done(Batch b)
    {
        batches.RemoveAt(0);
        BatchesWarmed++;
        foreach (var it in b.handOver)
            if (it.r != null && it.mat != null && it.mesh != null && !it.r.isVisible)
            {
                DoorWarmup.AddExtra(it.mesh, it.sub, it.mat, it.shadows);
                HandedOver++;
            }
        Report = "offered " + Offered + ", variants " + VariantsAdded + ", set-ups " + StatesAdded + ", batches " + BatchesWarmed + "/"
                 + BatchesStarted + ", handed to DoorWarmup " + HandedOver + ", max " + MaxFrameMs.ToString("0.0") + " ms a frame (scene query "
                 + MaxFindMs.ToString("0.0") + ")"
                 + (CanWarm ? "" : " (this API: described only)");
    }

    public static bool Idle => Instance == null || Instance.gaveUp || (Instance.ready && Instance.waiting.Count == 0 && Instance.batches.Count == 0 && Instance.building == null);

    static GraphicsStateCollection NewCollection()
    {
        var c = new GraphicsStateCollection();
        c.graphicsDeviceType = SystemInfo.graphicsDeviceType;   // a new collection says "Null" otherwise
        c.runtimePlatform = Application.platform;
        c.qualityLevelName = QualitySettings.names[QualitySettings.GetQualityLevel()];
        return c;
    }

    static void Log(string s)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[AheadWarmup] " + s);
#endif
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        foreach (var b in batches) if (b.started) b.h.Complete();
        if (ownTrace != null && !ownTraceDone) ownTrace.EndTrace();
        batches.Clear(); waiting.Clear();
    }
}
