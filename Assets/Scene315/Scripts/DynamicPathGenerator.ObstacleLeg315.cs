using UnityEngine;

/// <summary>
/// 3.15 OBSTACLE LEGS (scene "MainScene prop camera 3.15" only - GameLaunchRequest.BranchTestScene; every other scene lays
/// exactly the obstacle legs it always did).
///
///   Vertical  From verticalObstacleFromLevel315 (level 4) on, ONE obstacle leg of each level climbs or dives (up / down,
///             whichever is clear; a flat leg when neither is). The same 3.12 designs stand on its faces; it holds
///             verticalObstacleStations315 of the level's stations, so the tower stays a sensible height. No chase shot on
///             it: the normal mode M camera follows it, framing more of the leg ahead (CameraParentRotator.ModeM.cs,
///             CameraModeMProfile "vertical obstacle leg"). Never the second leg of a chain, never followed by one.
///   Chains    Whether an obstacle leg runs into a second one is rolled BEFORE it is laid (3.12 rolls it after), so a leg
///             that continues gets a clear run of chainPreTurnTail315 seconds after its last station: room for the chase
///             camera to turn over to the next leg BEFORE the corner (ObstacleLegCamera pre-turn), never over an obstacle.
/// </summary>
public partial class DynamicPathGenerator
{
    [Header("3.15 Obstacle legs (scene 3.15 only)")]
    [Tooltip("One obstacle leg per level climbs or dives, from verticalObstacleFromLevel315 on. Only acts in scene 3.15.")]
    public bool verticalObstacleLegs315 = true;
    [Tooltip("First level (1 = the first level) with a vertical obstacle leg.")]
    [Range(1, 20)] public int verticalObstacleFromLevel315 = 4;
    [Tooltip("A vertical obstacle leg holds this share of the level's stations (min 3), so the tower stays a sensible height.")]
    [Range(0.3f, 1f)] public float verticalObstacleStations315 = 0.6f;
    [Tooltip("Endless runs (no levels): every this many obstacle legs, one is vertical.")]
    [Range(1, 6)] public int verticalObstacleEndlessEvery315 = 2;
    [Tooltip("Seconds of clear run after the last station of an obstacle leg that continues into a second one (chain): the chase camera turns over to the next leg in it, before the corner.")]
    [Range(0f, 3f)] public float chainPreTurnTail315 = 1.6f;
    [Tooltip("The second leg of an obstacle chain is a random share of the first leg's length in this range (the user 2026-12-05: 40-60 %), with as many stations as fit in it - one at least, so a very short first leg can make it a little longer.")]
    public Vector2 chainSecondShare315 = new Vector2(0.4f, 0.6f);

    [Header("3.15 Vertical obstacle leg spacing + edges")]
    [Tooltip("Station gaps on a climbing / diving obstacle leg x this (at least). 1 = as on a flat leg.")]
    [Range(1f, 2f)] public float verticalGapScale315 = 1.2f;
    [Tooltip("Camera rule: no more than this many stations in the stretch of the climb visible ahead of the runner, so each one " +
             "is read on its own (the gap grows with the camera's view when that needs more than verticalGapScale315).")]
    [Range(2, 6)] public int verticalStationsOnScreen315 = 3;
    [Tooltip("Share of the screen height that lies AHEAD of the runner on a vertical leg (mode M look-ahead frames it low).")]
    [Range(0.3f, 1f)] public float verticalAheadShare315 = 0.55f;
    [Tooltip("The gap never grows past the flat-leg gap x this (keeps the tower a sensible height).")]
    [Range(1f, 2f)] public float verticalGapMaxScale315 = 1.45f;
    [Tooltip("Vertical obstacle legs: dark lining along the column's four long corner edges (depth), width in cube units.")]
    [Range(0f, 0.2f)] public float verticalEdgeLining315 = 0.075f;

    int obstacle315Scene = -1;           // -1 unknown, 0 no, 1 the 3.15 scene
    Mesh verticalTileMesh315;

    /// <summary>The station gap (s) on a vertical obstacle leg: the flat gap x verticalGapScale315, raised so that at most
    /// verticalStationsOnScreen315 stations sit in the climb visible ahead (orthographic camera: the screen height in world
    /// units / cos(tilt) along a vertical beam), capped at x verticalGapMaxScale315.</summary>
    float VerticalGap315(float gap, float speed)
    {
        float g = gap * Mathf.Max(1f, verticalGapScale315);
        Camera cam = Camera.main;
        if (cam != null && cam.orthographic && speed > 0.1f)
        {
            float c = Mathf.Max(0.3f, Mathf.Cos(cam.transform.eulerAngles.x * Mathf.Deg2Rad));
            float ahead = 2f * cam.orthographicSize / c * verticalAheadShare315;   // world units of climb in view ahead
            g = Mathf.Max(g, ahead / Mathf.Max(1, verticalStationsOnScreen315) / speed);
        }
        return Mathf.Min(g, gap * Mathf.Max(1f, verticalGapMaxScale315));
    }

    bool IsVerticalObstacleLeg315(Segment seg) => Obstacle315 && seg != null && seg.portalRole == 3 && Mathf.Abs(seg.direction.y) > 0.9f;

    /// <summary>The runway tile rings plus a lining bar wrapped round each of the cube's four long edges (along the leg).</summary>
    Mesh VerticalTileMesh315()
    {
        if (verticalTileMesh315 != null) return verticalTileMesh315;
        Mesh ring = PortalTileMeshFor();
        if (ring == null) return null;
        var verts = new System.Collections.Generic.List<Vector3>(ring.vertices);
        var norms = new System.Collections.Generic.List<Vector3>(ring.normals);
        var uv = new System.Collections.Generic.List<Vector2>(ring.uv);
        var tris = new System.Collections.Generic.List<int>(ring.triangles);
        float cw = Mathf.Max(0.01f, verticalEdgeLining315), lift = 0.018f;
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sy in new[] { -1f, 1f })
            {
                Vector3 a = new Vector3(sx * (0.5f - cw), sy * (0.5f - cw), -0.5f);
                Vector3 b = new Vector3(sx * (0.5f + lift), sy * (0.5f + lift), 0.5f);
                AppendBoxFaces(verts, norms, uv, tris, Vector3.Min(a, b), Vector3.Max(a, b));
            }
        var cols = new System.Collections.Generic.List<Color>(verts.Count);
        for (int i = 0; i < verts.Count; i++) cols.Add(Color.white);
        verticalTileMesh315 = new Mesh { name = "VerticalRunwayTiles315" };
        verticalTileMesh315.SetVertices(verts);
        verticalTileMesh315.SetNormals(norms);
        verticalTileMesh315.SetUVs(0, uv);
        verticalTileMesh315.SetColors(cols);
        verticalTileMesh315.SetTriangles(tris, 0);
        verticalTileMesh315.RecalculateBounds();
        return verticalTileMesh315;
    }
    bool Obstacle315 { get { if (obstacle315Scene < 0) obstacle315Scene = gameObject.scene.name == GameLaunchRequest.BranchTestScene ? 1 : 0; return obstacle315Scene == 1; } }

    int vert315Level = int.MinValue;     // the level the pick below is for
    int vert315Pick = -1;                // which obstacle leg of that level (0-based) goes vertical
    int vert315Count;                    // obstacle legs laid (or tried) in that level so far
    bool vert315Done;                    // that level's vertical leg is down
    int vert315Endless;                  // endless: obstacle legs since the last vertical one
    int chainPreRolled315 = int.MinValue;   // serial whose chain roll was made before it was laid
    int chainTailSerial315 = int.MinValue;  // serial that keeps the longer clear tail (it continues into a chain)

    void ResetObstacle315()
    {
        vert315Level = int.MinValue; vert315Pick = -1; vert315Count = 0; vert315Done = false; vert315Endless = 0;
        chainPreRolled315 = int.MinValue; chainTailSerial315 = int.MinValue;
    }

    int Level315 => (endlessLevel > 0 ? endlessLevel : cycleIndex + 1) + RealLevelShift;   // the real level (start-level A/B)

    /// <summary>The obstacle leg about to be laid should climb or dive (3.15, level 4+, once per level). Counts the leg.</summary>
    bool VerticalObstacleDue315(bool chain)
    {
        if (!verticalObstacleLegs315 || !Obstacle315 || chain || obstacleTestMode || !obstacleDesigns312) return false;
        int level = Level315;
        if (level < verticalObstacleFromLevel315) return false;
        obstacleLegRng ??= new System.Random();
        if (endlessLevel > 0)
        {
            vert315Endless++;
            return vert315Endless >= Mathf.Max(1, verticalObstacleEndlessEvery315);
        }
        if (vert315Level != level)
        {
            vert315Level = level; vert315Count = 0; vert315Done = false;
            // which of the level's obstacle legs: one of its planned runways (the plan says how many), else the first
            int planned = obstacleLegPlan != null && obstacleLegPlanCycle == cycleIndex ? obstacleLegPlan.Length : 1;
            vert315Pick = obstacleLegRng.Next(0, Mathf.Max(1, planned));
        }
        int k = vert315Count++;
        return !vert315Done && k >= vert315Pick;   // the picked one (or the next one, if the picked one could not climb / dive)
    }

    /// <summary>A vertical obstacle leg was laid: none more this level.</summary>
    void OnVerticalObstacleLaid315() { vert315Done = true; vert315Endless = 0; }

    /// <summary>A vertical obstacle leg's station count: a share of the level's.</summary>
    int VerticalStations315(int stations) => Mathf.Max(3, Mathf.RoundToInt(stations * verticalObstacleStations315));

    /// <summary>3.15: roll the chain for the (flat, first) obstacle leg about to be laid now, so its tail can make room for
    /// the camera's turn over to the second leg. No-op elsewhere.</summary>
    void PreRollObstacleChain315(int serial)
    {
        if (!Obstacle315 || chainPreTurnTail315 <= 0f) return;
        chainPreRolled315 = serial;
        obstacleChainNext = ChainRoll312(false);
        chainTailSerial315 = obstacleChainNext ? serial : int.MinValue;
        if (obstacleChainNext && logObstacleLegs) Debug.Log($"[ObstacleLeg315] leg {serial} will continue into a second obstacle leg (clear tail {chainPreTurnTail315:0.0}s)");
    }

    /// <summary>The obstacle leg could not be laid after all: forget the pre-rolled chain.</summary>
    void CancelPreRoll315(int serial)
    {
        if (chainPreRolled315 != serial) return;
        chainPreRolled315 = int.MinValue; chainTailSerial315 = int.MinValue;
        obstacleChainNext = false;
    }

    /// <summary>3.15: true (once) when this leg's chain was already rolled before it was laid.</summary>
    bool ChainPreRolled315(Segment seg)
    {
        if (chainPreRolled315 != seg.serial) return false;
        chainPreRolled315 = int.MinValue;
        if (Mathf.Abs(seg.direction.y) > 0.9f) obstacleChainNext = false;   // (never: a vertical leg is not pre-rolled)
        return true;
    }

    /// <summary>
    /// 3.15 (TakeObstacleLeg, the second leg of a chain): a random chainSecondShare315 of the first leg's length, its
    /// stations cut to what fits (RunwaySeconds311, as the level spec counts them; one at least). want / floor are the
    /// length to try and the shortest the clear-track search may fall back to.
    /// </summary>
    void ChainSecondLength315(ref int want, ref int floor, float v, float half)
    {
        if (!Obstacle315 || chainSecondShare315.y <= 0f || allSegments.Count == 0) return;
        Segment first = allSegments[allSegments.Count - 1];
        if (first == null || first.portalRole != 3 || first.cubes.Count < 4) return;
        float a = Mathf.Clamp01(Mathf.Min(chainSecondShare315.x, chainSecondShare315.y)), b = Mathf.Clamp01(Mathf.Max(chainSecondShare315.x, chainSecondShare315.y));
        float share = Mathf.Lerp(a, b, (float)obstacleLegRng.NextDouble());
        int target = Mathf.RoundToInt(first.cubes.Count * share), least = Mathf.RoundToInt(first.cubes.Count * a);
        int one, before = runwayStationsNext;
        if (L311 != null && TB)
        {
            float lead = Mathf.Max(obstacleLegLeadSeconds, half);
            float tail = RunwayTail312(segmentSerial, Mathf.Max(obstacleLegTailSeconds, obstacleLegGlideOutSeconds + half));
            int st = Mathf.Max(1, runwayStationsNext);
            while (st > 1 && SecondsToCubes(RunwaySeconds311(st, lead, tail), v) > target) st--;
            runwayStationsNext = st;
            one = SecondsToCubes(RunwaySeconds311(1, lead, tail), v);
        }
        else one = SecondsToCubes(Mathf.Max(obstacleLegLeadSeconds, half) + obstacleLegTailSeconds + 0.6f, v);
        want = Mathf.Max(target, one);
        floor = Mathf.Min(want, Mathf.Max(least, one));
        if (logObstacleLegs)
            Debug.Log($"[ObstacleLeg315] chain leg {segmentSerial}: {want} cubes = {100f * want / first.cubes.Count:0}% of leg {first.serial} ({first.cubes.Count}; rolled {share * 100f:0}%), stations {before} -> {runwayStationsNext}");
    }

    /// <summary>The clear tail of a runway at this serial, raised to chainPreTurnTail315 when it continues into a chain (3.15).</summary>
    float ChainTail315(int serial, float tail) => serial == chainTailSerial315 ? Mathf.Max(tail, chainPreTurnTail315) : tail;

    /// <summary>True while the runner is on an obstacle leg that gets the chase shot (a flat one; a vertical one does not).</summary>
    public bool PlayerOnChaseObstacleLeg
    {
        get
        {
            if (!PlayerOnObstacleLeg) return false;
            Segment s = PlayerSegment;
            return s != null && Mathf.Abs(s.direction.y) < 0.9f;
        }
    }

    /// <summary>True while the runner is on a vertical (climbing / diving) obstacle leg (3.15).</summary>
    public bool PlayerOnVerticalObstacleLeg
    {
        get
        {
            if (!PlayerOnObstacleLeg) return false;
            Segment s = PlayerSegment;
            return s != null && Mathf.Abs(s.direction.y) > 0.9f;
        }
    }

    /// <summary>An obstacle leg the chase camera takes (flat).</summary>
    public static bool IsChaseObstacleLeg(Segment s) => s != null && s.portalRole == 3 && Mathf.Abs(s.direction.y) < 0.9f;
}
