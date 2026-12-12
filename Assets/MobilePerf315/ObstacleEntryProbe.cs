#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

/// <summary>
/// Editor-only (2026-12-08, "crimson during obstacle first leg, just entering, screen gets stuck"): marks obstacle-leg
/// entries, doors and deaths in LaunchHitchProbe's frame record, so the frames around them can be read in
/// Temp/LaunchProbe/frames.csv. ObstacleEntryProbe.Begin(seconds) in the game scene (the bot plays if asked).
/// </summary>
public class ObstacleEntryProbe : MonoBehaviour
{
    DynamicPathGenerator gen;
    CubeRailRunner runner;
    bool wasObstacle, wasOver;
    int portals = -1;
    float until;
    // First-use trace (12-08, "before the first obstacle leg the screen freezes 0.5-2 s on iOS"): variants drawn in the
    // first FirstUseSeconds after an obstacle entry that were not drawn before it in this play session.
    public static bool TraceFirstUse = true;
    public static float FirstUseSeconds = 9f;
    public static string FirstUseReport = "";
    GraphicsStateCollection before, after;
    float afterEnds = -1f;
    int traced;

    public static void Begin(float seconds, bool bot = true)
    {
        var p = new GameObject("ObstacleEntryProbe").AddComponent<ObstacleEntryProbe>();
        p.until = Time.realtimeSinceStartup + seconds;
        p.runner = FindFirstObjectByType<CubeRailRunner>();
        if (bot && p.runner != null && p.runner.GetComponent<AutoPlayer>() == null) p.runner.gameObject.AddComponent<AutoPlayer>();
        LaunchHitchProbe.Watch(seconds);
    }

    void Update()
    {
        if (gen == null) gen = FindFirstObjectByType<DynamicPathGenerator>();
        if (gen == null || runner == null) return;
        bool ob = gen.PlayerOnObstacleLeg;
        if (TraceFirstUse)
        {
            if (before == null && traced == 0) { before = new GraphicsStateCollection(); before.BeginTrace(); }
            // the trace starts a little BEFORE the corner: the chase camera glides in from 0.7 s ahead
            if (before != null && after == null && traced == 0 && (ob || NearObstacle()))
            {
                before.EndTrace(); after = new GraphicsStateCollection(); after.BeginTrace();
                afterEnds = Time.realtimeSinceStartup + FirstUseSeconds; traced = 1;
                LaunchHitchProbe.Mark("firstuse-trace s" + gen.PlayerSerial);
            }
            if (after != null && Time.realtimeSinceStartup >= afterEnds) { after.EndTrace(); Diff(); after = null; traced = 2; }
        }
        if (ob && !wasObstacle) LaunchHitchProbe.Mark("obstacle-in s" + gen.PlayerSerial);
        if (!ob && wasObstacle) LaunchHitchProbe.Mark("obstacle-out s" + gen.PlayerSerial);
        wasObstacle = ob;
        if (gen.PortalsTaken != portals) { if (portals >= 0) LaunchHitchProbe.Mark("door " + gen.PortalsTaken); portals = gen.PortalsTaken; }
        if (runner.IsGameOver && !wasOver) LaunchHitchProbe.Mark("death s" + gen.PlayerSerial);
        wasOver = runner.IsGameOver;
        if (Time.realtimeSinceStartup > until)
        {
            Debug.Log("[ObstacleEntryProbe] done. AheadWarmup: " + AheadWarmup.Report + " | DoorWarmup drawn " + DoorWarmup.Drawn);
            Destroy(gameObject);
        }
    }

    // Free-standing trace (FrameGuard step test): what is drawn between SpanBegin and SpanEnd, by shader + keywords.
    static GraphicsStateCollection span;
    public static void SpanBegin() { span = new GraphicsStateCollection(); span.BeginTrace(); }
    public static string SpanEnd(string filter)
    {
        if (span == null) return "no span";
        span.EndTrace();
        var vs = new List<GraphicsStateCollection.ShaderVariant>(); span.GetVariants(vs);
        var sb = new StringBuilder(vs.Count + " variants drawn");
        int hit = 0;
        foreach (var v in vs) { string k = Key(v); if (!string.IsNullOrEmpty(filter) && !k.Contains(filter)) continue; hit++; sb.Append("\n  ").Append(k); }
        span = null;
        return sb.Append("\n" + hit + " with '" + filter + "'").ToString();
    }

    public static int TraceLegsAhead = 5;
    bool NearObstacle() { var s = gen.PlayerSegment; for (int i = 0; i < TraceLegsAhead && s != null; i++) { s = gen.SegmentAfter(s); if (s != null && s.portalRole == 3) return true; } return false; }

    void Diff()
    {
        var a = new List<GraphicsStateCollection.ShaderVariant>(); var b = new List<GraphicsStateCollection.ShaderVariant>();
        before.GetVariants(a); after.GetVariants(b);
        var seen = new HashSet<string>();
        foreach (var v in a) seen.Add(Key(v));
        var seenStates = new HashSet<string>(); var st = new List<GraphicsStateCollection.GraphicsState>();
        foreach (var v in a) { before.GetGraphicsStatesForVariant(v, st); foreach (var g in st) seenStates.Add(Key(v) + " # " + StateSig(g)); }
        var sb = new StringBuilder("[FirstUse] before: " + a.Count + " variants, after entry: " + b.Count + "\n");
        int n = 0;
        foreach (var v in b) { string k = Key(v); if (seen.Contains(k)) continue; n++; sb.Append("  NEW ").Append(k).Append("\n"); }
        int ns = 0;
        foreach (var v in b) { after.GetGraphicsStatesForVariant(v, st); foreach (var g in st) { string k = Key(v) + " # " + StateSig(g); if (seenStates.Contains(k)) continue; ns++; sb.Append("  NEWSTATE ").Append(k).Append("\n"); } }
        sb.Insert(0, n + " new variants, " + ns + " new pipeline states at the first obstacle entry\n");
        FirstUseReport = sb.ToString();
        Debug.Log(FirstUseReport);
    }

    static string StateSig(GraphicsStateCollection.GraphicsState g)
    {
        var sb = new StringBuilder();
        sb.Append("msaa").Append(g.sampleCount).Append(" topo").Append(g.topology);
        if (g.attachments != null) { sb.Append(" rt"); foreach (var at in g.attachments) sb.Append(':').Append(at.graphicsFormat); }
        var rs = g.renderState;
        sb.Append(" blend ").Append(rs.blendState.blendState0.sourceColorBlendMode).Append('/').Append(rs.blendState.blendState0.destinationColorBlendMode)
          .Append(" mask").Append(rs.blendState.blendState0.writeMask)
          .Append(" z").Append(rs.depthState.writeEnabled ? "W" : "-").Append(rs.depthState.compareFunction)
          .Append(" cull").Append(rs.rasterState.cullingMode).Append(" sten").Append(rs.stencilState.enabled);
        if (g.vertexAttributes != null) { sb.Append(" va"); foreach (var va in g.vertexAttributes) sb.Append(':').Append(va); }
        return sb.ToString();
    }

    static string Key(GraphicsStateCollection.ShaderVariant v)
    {
        var ks = new List<string>();
        if (v.keywords != null) foreach (var k in v.keywords) if (k.isValid) ks.Add(k.name);
        ks.Sort();
        string pass = v.shader != null ? v.shader.FindPassTagValue((int)v.passId.SubshaderIndex, (int)v.passId.PassIndex, new UnityEngine.Rendering.ShaderTagId("LightMode")).name : "?";
        return (v.shader != null ? v.shader.name : "null") + " | " + pass + " p" + v.passId.PassIndex + " | " + string.Join(" ", ks);
    }
}
#endif
