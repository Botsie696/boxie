using UnityEngine;

/// <summary>
/// "Chicago" (3.12, design 18): the map of the baked city, shared by the panorama baker (ChicagoBaker) and the live parts
/// (ChicagoController: the boats). Metres, x east, y north, the viewpoint (kChCamH up) over the river's forks at (0, 0) -
/// so the river runs away from it three ways (east to the lake, north-west, south) and some heading of every turn looks
/// down a stretch of moving water. A stylised Chicago: the Loop south-east, Streeterville north-east, the lake east.
/// </summary>
public static class ChCityPlan
{
    public const float CamHeight = 230f;          // = kChCamH in ChCommon.hlsl
    public const float RiverHalfWidth = 44f;
    public const float ShoreX = 1500f;            // Lake Michigan's shore: x = ShoreX + y * ShoreSlope
    public const float ShoreSlope = -0.12f;

    /// <summary>The river's three arms, each from the forks outward.</summary>
    public static readonly Vector2[][] Rivers =
    {
        new[] { new Vector2(0f, 0f), new Vector2(600f, -20f), new Vector2(1100f, 10f), new Vector2(1700f, 0f) },                       // main stem -> the lake
        new[] { new Vector2(0f, 0f), new Vector2(-150f, 520f), new Vector2(-210f, 1250f), new Vector2(-460f, 2400f), new Vector2(-640f, 4200f) },   // north branch
        new[] { new Vector2(0f, 0f), new Vector2(-40f, -620f), new Vector2(10f, -1500f), new Vector2(-150f, -2600f), new Vector2(-220f, -4300f) }, // south branch
    };

    public static float ShoreAt(float y) => ShoreX + y * ShoreSlope + 14f * Mathf.Sin(y * 0.004f);
    public static bool InLake(Vector2 p, float margin = 0f) => p.x > ShoreAt(p.y) + margin;

    /// <summary>Distance to the nearest river centre line.</summary>
    public static float RiverDistance(Vector2 p)
    {
        float best = 1e9f;
        foreach (Vector2[] arm in Rivers)
            for (int i = 0; i + 1 < arm.Length; i++) best = Mathf.Min(best, SegDist(p, arm[i], arm[i + 1]));
        return best;
    }

    public static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
        return (p - a - ab * h).magnitude;
    }

    public static float ArmLength(int arm)
    {
        float L = 0f;
        Vector2[] a = Rivers[arm];
        for (int i = 0; i + 1 < a.Length; i++) L += (a[i + 1] - a[i]).magnitude;
        return L;
    }

    /// <summary>The point s metres along an arm and the direction there.</summary>
    public static Vector2 AlongArm(int arm, float s, out Vector2 dir)
    {
        Vector2[] a = Rivers[arm];
        for (int i = 0; i + 1 < a.Length; i++)
        {
            Vector2 d = a[i + 1] - a[i];
            float len = d.magnitude;
            if (s <= len || i + 2 == a.Length)
            {
                dir = d / Mathf.Max(len, 1e-4f);
                return a[i] + dir * Mathf.Clamp(s, 0f, len);
            }
            s -= len;
        }
        dir = Vector2.up;
        return a[0];
    }

    // ---------------------------------------------------------------- landmarks (centre, metres)
    public static readonly Vector2 Willis = new Vector2(470f, -1020f);
    public static readonly Vector2 Hancock = new Vector2(760f, 960f);
    public static readonly Vector2 Trump = new Vector2(900f, 250f);
    public static readonly Vector2 Aon = new Vector2(860f, -560f);
    public static readonly Vector2 MarinaCity = new Vector2(560f, 128f);
    public static readonly Vector2 MerchMart = new Vector2(380f, 370f);
    public static readonly Vector2 Wacker333 = new Vector2(250f, -250f);
    public static readonly Vector2 Wrigley = new Vector2(990f, 115f);
    public static readonly Vector2 Tribune = new Vector2(1075f, 262f);
    public static readonly Vector2 BoardOfTrade = new Vector2(320f, -1540f);
    public static readonly Vector2 NavyPierRoot = new Vector2(1490f, 620f);
    public const float NavyPierLength = 900f;
}
