using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Las Vegas Grand Prix" (3.15, design 19): the map of the baked city and its F1 street circuit, shared by the panorama
/// baker (VegasBaker) and the live parts (VegasController: the race, the Sphere's eye, the start lights, the fountains).
/// Metres, x east, y north; the viewpoint (CamHeight up) hangs over the circuit's infield at (0, 0), so the track runs
/// round it: the long Strip straight to the west (Bellagio, Caesars, the Eiffel tower across it), Koval and the pit straight
/// with the grandstands to the east, Sands Avenue and the Sphere to the north, the Harmon chicane to the south. Outside the
/// loop: the STRAT, Wynn, Resorts World and Fontainebleau to the north; MGM, New York, the Excalibur, the Luxor pyramid
/// and Mandalay Bay to the south; the airport south-east; desert and mountains all round. A stylised Las Vegas.
/// </summary>
public static class VgCityPlan
{
    public const float CamHeight = 190f;          // = kVgCamH in VgCommon.hlsl
    public const float TrackHalfWidth = 9f;
    public const float StripX = -330f;            // Las Vegas Boulevard (north-south)

    // ---------------------------------------------------------------- the circuit (counter-clockwise, as the real one)
    // corner points in racing order and the radius each corner is rounded with
    static readonly Vector2[] Corners =
    {
        new Vector2(440f, -1050f),   // T1 off Harmon onto the pit straight
        new Vector2(432f, -250f),
        new Vector2(388f, 340f),     // the Koval kink
        new Vector2(402f, 1080f),
        new Vector2(540f, 1230f),    // round the Sphere's east side
        new Vector2(545f, 1500f),
        new Vector2(270f, 1640f),    // onto Sands Avenue
        new Vector2(-90f, 1610f),
        new Vector2(-330f, 1440f),   // onto the Strip
        new Vector2(-340f, 420f),
        new Vector2(-330f, -860f),   // off the Strip onto Harmon
        new Vector2(-190f, -1000f),
        new Vector2(70f, -1000f),    // the chicane
        new Vector2(150f, -1070f),
        new Vector2(250f, -1060f),
    };
    static readonly float[] Radii = { 50f, 400f, 260f, 70f, 60f, 70f, 90f, 120f, 70f, 600f, 60f, 70f, 30f, 30f, 40f };

    static List<Vector2> track;
    static float[] trackS;
    static float trackLength;

    /// <summary>The circuit as a dense closed polyline (about every 6 m), in racing order.</summary>
    public static List<Vector2> Track { get { if (track == null) BuildTrack(); return track; } }
    public static float TrackLength { get { if (track == null) BuildTrack(); return trackLength; } }

    static void BuildTrack()
    {
        track = new List<Vector2>(1200);
        int n = Corners.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 prev = Corners[(i + n - 1) % n], p = Corners[i], next = Corners[(i + 1) % n];
            Vector2 a = (prev - p).normalized, b = (next - p).normalized;
            float ang = Mathf.Acos(Mathf.Clamp(Vector2.Dot(a, b), -1f, 1f));          // the angle at the corner
            float r = Radii[i];
            float t = r / Mathf.Tan(ang * 0.5f);                                          // tangent length
            t = Mathf.Min(t, (prev - p).magnitude * 0.48f, (next - p).magnitude * 0.48f);
            r = t * Mathf.Tan(ang * 0.5f);
            Vector2 t0 = p + a * t, t1 = p + b * t;
            Vector2 bis = (a + b).normalized;
            Vector2 c = p + bis * (r / Mathf.Sin(ang * 0.5f));
            float s0 = Mathf.Atan2(t0.y - c.y, t0.x - c.x), s1 = Mathf.Atan2(t1.y - c.y, t1.x - c.x);
            float d = Mathf.DeltaAngle(s0 * Mathf.Rad2Deg, s1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(d) * r / 6f));
            for (int k = 0; k <= steps; k++)
            {
                float th = s0 + d * k / steps;
                track.Add(c + new Vector2(Mathf.Cos(th), Mathf.Sin(th)) * r);
            }
            // the straight on to the next corner's start is filled in by Densify
        }
        // densify the straights
        var dense = new List<Vector2>(2000);
        for (int i = 0; i < track.Count; i++)
        {
            Vector2 a = track[i], b = track[(i + 1) % track.Count];
            float len = (b - a).magnitude;
            int k = Mathf.Max(1, Mathf.CeilToInt(len / 6f));
            for (int j = 0; j < k; j++) dense.Add(Vector2.Lerp(a, b, j / (float)k));
        }
        track = dense;
        trackS = new float[track.Count + 1];
        float s = 0f;
        for (int i = 0; i < track.Count; i++)
        {
            trackS[i] = s;
            s += (track[(i + 1) % track.Count] - track[i]).magnitude;
        }
        trackS[track.Count] = s;
        trackLength = s;
    }

    /// <summary>The point s metres round the circuit (wrapped) and the direction of travel there.</summary>
    public static Vector2 AtS(float s, out Vector2 dir)
    {
        if (track == null) BuildTrack();
        s = Mathf.Repeat(s, trackLength);
        int lo = 0, hi = track.Count;
        while (hi - lo > 1) { int m = (lo + hi) >> 1; if (trackS[m] <= s) lo = m; else hi = m; }
        Vector2 a = track[lo], b = track[(lo + 1) % track.Count];
        float seg = Mathf.Max(trackS[lo + 1] - trackS[lo], 1e-4f);
        dir = (b - a) / seg;
        return Vector2.Lerp(a, b, (s - trackS[lo]) / seg);
    }

    /// <summary>The track's signed curvature at s (1 / m, + = turning left), averaged over a little distance.</summary>
    public static float CurvatureAt(float s)
    {
        AtS(s - 12f, out Vector2 d0);
        AtS(s + 12f, out Vector2 d1);
        float a = Mathf.Atan2(d0.x * d1.y - d0.y * d1.x, Vector2.Dot(d0, d1));
        return a / 24f;
    }

    /// <summary>s of the track point nearest p.</summary>
    public static float NearestS(Vector2 p)
    {
        if (track == null) BuildTrack();
        float best = 1e9f, bs = 0f;
        for (int i = 0; i < track.Count; i++)
        {
            float d = (track[i] - p).sqrMagnitude;
            if (d < best) { best = d; bs = trackS[i]; }
        }
        return bs;
    }

    public static float TrackDistance(Vector2 p)
    {
        if (track == null) BuildTrack();
        float best = 1e9f;
        for (int i = 0; i < track.Count; i++)
        {
            Vector2 a = track[i], b = track[(i + 1) % track.Count];
            best = Mathf.Min(best, SegDist(p, a, b));
        }
        return best;
    }

    public static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
        return (p - a - ab * h).magnitude;
    }

    /// <summary>Is p inside the circuit's loop (the infield)?</summary>
    public static bool InLoop(Vector2 p)
    {
        if (track == null) BuildTrack();
        bool inside = false;
        for (int i = 0, j = track.Count - 1; i < track.Count; j = i++)
        {
            Vector2 a = track[i], b = track[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y + 1e-6f) + a.x) inside = !inside;
        }
        return inside;
    }

    // ---------------------------------------------------------------- race fixtures
    /// <summary>The start / finish line (s along the circuit) on the pit straight; the grid lines up behind it.</summary>
    public static float StartS => NearestS(new Vector2(434f, -620f));
    public const float PitLaneX = 457f;           // the pit lane runs beside the pit straight (east, the garages face the viewpoint)
    public static readonly Vector2 PitLaneA = new Vector2(PitLaneX + 2f, -960f), PitLaneB = new Vector2(PitLaneX, -300f);
    public const float GantryHeight = 14f;

    // ---------------------------------------------------------------- landmarks (centre, metres)
    public static readonly Vector2 Sphere = new Vector2(180f, 900f);          // in the infield: big and clear, the eye on it
    public const float SphereRadius = 115f;       // comic: bigger than the real one (the eye has to read)
    public const float SphereCentreY = 96f;       // sunk into its plinth (the real one is not a full ball above ground)
    public static Vector3 SphereCentre => new Vector3(Sphere.x, SphereCentreY, Sphere.y);

    public static readonly Vector2 Eiffel = new Vector2(-215f, -400f);     // Paris, by the Strip, across from the fountains
    public const float EiffelHeight = 165f;
    public static readonly Vector2 Balloon = new Vector2(-180f, -250f);    // the Paris balloon sign (a lit globe)
    public static readonly Vector2 Bellagio = new Vector2(-690f, -330f);
    public static readonly Vector2 Lake = new Vector2(-505f, -350f);       // the fountain lake between Bellagio and the Strip
    public static readonly Vector2 LakeHalf = new Vector2(120f, 105f);
    public static readonly Vector2 Caesars = new Vector2(-640f, 330f);
    public static readonly Vector2 HighRoller = new Vector2(-120f, 560f);   // clear of the Sphere's bearing
    public const float HighRollerRadius = 74f, HighRollerHub = 92f;
    public static readonly Vector2 Flamingo = new Vector2(-170f, 170f);
    public static readonly Vector2 Venetian = new Vector2(-150f, 1310f);
    public static readonly Vector2 Wynn = new Vector2(-210f, 2050f);
    public static readonly Vector2 ResortsWorld = new Vector2(-720f, 2750f);
    public static readonly Vector2 Fontainebleau = new Vector2(-420f, 3250f);
    public static readonly Vector2 Strat = new Vector2(-300f, 4500f);
    public const float StratHeight = 350f;
    public static readonly Vector2 Cosmopolitan = new Vector2(-560f, -760f);
    public static readonly Vector2 Aria = new Vector2(-880f, -980f);
    public static readonly Vector2 PlanetHollywood = new Vector2(-170f, -760f);
    public static readonly Vector2 MGM = new Vector2(120f, -1650f);
    public static readonly Vector2 NewYork = new Vector2(-520f, -1650f);
    public static readonly Vector2 Excalibur = new Vector2(-560f, -2150f);
    public static readonly Vector2 Luxor = new Vector2(-560f, -2700f);
    public const float LuxorHalf = 95f, LuxorHeight = 107f;
    public static readonly Vector2 Mandalay = new Vector2(-600f, -3300f);
    public static readonly Vector2 Airport = new Vector2(2300f, -2900f);    // runways south-east (planes land and take off)
    public const float AirportRunwayBearing = 77f;                         // degrees from north

    /// <summary>A world point -> its ring point (u 0..1 bearing, Y screen heights), the inverse of the baker's mapping.</summary>
    public static Vector2 RingOf(Vector3 world)
    {
        Vector2 g = new Vector2(world.x, world.z);
        float b = Mathf.Atan2(g.x, g.y);
        if (b < 0f) b += 2f * Mathf.PI;
        float dist = Mathf.Max(g.magnitude, 1f);
        float tan = (world.y - CamHeight) / dist;
        return new Vector2(b / (2f * Mathf.PI), (tan + 1.6f) / 2.3f);
    }
}
