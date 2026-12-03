using UnityEngine;

/// <summary>
/// Procedural sprites for the journey map (made once, cached, white so the Image colour tints them): an isometric cube
/// (three shaded faces: the game's own block, for the floating map decor), a dashed portal ring, a rounded diamond (the
/// path's "cube dots"), the map pin's pointer, a soft vertical fade and a crown.
/// </summary>
public static class JourneyIcons
{
    static Sprite isoCube, dashedRing, diamond, pinTail, crown, thickRing, thinRing, star, sideFade;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { isoCube = dashedRing = diamond = pinTail = crown = thickRing = thinRing = star = sideFade = null; }

    delegate float Sdf(float x, float y);   // signed distance in 128-space pixels (negative inside)

    static Sprite Draw(int size, Sdf sdf, System.Func<float, float, Color> shade = null)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        float k = size / 128f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / k, fy = (y + 0.5f) / k;
                float a = Mathf.Clamp01(0.5f - sdf(fx, fy) * k);
                Color c = shade != null ? shade(fx / 128f, fy / 128f) : Color.white;
                c.a *= a;
                px[y * size + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static float Circ(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
    static float Box(float x, float y, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x - cx) - hx + r, qy = Mathf.Abs(y - cy) - hy + r;
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    // signed distance to a convex polygon (counter-clockwise points)
    static float Poly(float x, float y, Vector2[] p)
    {
        float d = float.MaxValue, s = 1f;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i, i++)
        {
            Vector2 e = p[j] - p[i], w = new Vector2(x, y) - p[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, b.sqrMagnitude);
            bool c1 = y >= p[i].y, c2 = y < p[j].y, c3 = e.x * w.y > e.y * w.x;
            if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
        }
        return s * Mathf.Sqrt(d);
    }

    /// <summary>An isometric cube: light top, mid left, dark right (white-based: tint it).</summary>
    public static Sprite IsoCube => isoCube != null ? isoCube : isoCube = Draw(128, (x, y) =>
    {
        // hexagon outline of an iso cube centred at 64,64 (radius 58)
        float r = 58f, h = r * 0.866f;
        var hex = new[] { new Vector2(64, 64 - r), new Vector2(64 + h, 64 - r * 0.5f), new Vector2(64 + h, 64 + r * 0.5f),
                          new Vector2(64, 64 + r), new Vector2(64 - h, 64 + r * 0.5f), new Vector2(64 - h, 64 - r * 0.5f) };
        return Poly(x, y, hex) + 2f;
    }, (u, v) =>
    {
        // faces: top rhombus (above the centre lines), left and right
        float x = u * 128f - 64f, y = v * 128f - 64f;
        bool top = y > 0f && y - Mathf.Abs(x) * 0.577f > -0.5f;
        if (top) return new Color(1f, 1f, 1f, 1f);
        return x < 0f ? new Color(0.72f, 0.72f, 0.76f, 1f) : new Color(0.5f, 0.5f, 0.56f, 1f);
    });

    /// <summary>A ring of 16 rounded dashes (a portal's rim; spin it).</summary>
    public static Sprite DashedRing => dashedRing != null ? dashedRing : dashedRing = Draw(256, (x, y) =>
    {
        float dx = x - 64f, dy = y - 64f;
        float rad = Mathf.Sqrt(dx * dx + dy * dy);
        float ring = Mathf.Abs(rad - 58f) - 3.2f;
        float ang = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) * 16f;
        float f = Mathf.Abs(ang - Mathf.Round(ang));              // 0 at a dash centre, 0.5 between
        float gap = (f - 0.3f) * (2f * Mathf.PI * 58f / 16f);     // along the arc, in pixels
        return Mathf.Max(ring, gap);
    });

    /// <summary>A thick solid ring (the node rim; also used Filled-Radial as the progress arc).</summary>
    public static Sprite ThickRing => thickRing != null ? thickRing : thickRing = Draw(256, (x, y) => Mathf.Abs(Circ(x, y, 64, 64, 58f)) - 5.5f);

    /// <summary>A thin true-circle ring hugging the edge (round buttons; MenuIcons.Ring is a rounded square).</summary>
    public static Sprite ThinRing => thinRing != null ? thinRing : thinRing = Draw(256, (x, y) => Mathf.Abs(Circ(x, y, 64, 64, 60.5f)) - 3f);

    /// <summary>A rounded square turned 45 degrees: the path's cube dot.</summary>
    public static Sprite Diamond => diamond != null ? diamond : diamond = Draw(64, (x, y) =>
    {
        float rx = (x - 64f + y - 64f) * 0.7071f, ry = (y - 64f - (x - 64f)) * 0.7071f;
        return Box(rx, ry, 0f, 0f, 40f, 40f, 12f);
    });

    /// <summary>The map pin's pointer: a rounded downward triangle.</summary>
    public static Sprite PinTail => pinTail != null ? pinTail : pinTail = Draw(64, (x, y) =>
        Poly(x, y, new[] { new Vector2(64, 14), new Vector2(110, 100), new Vector2(18, 100) }) - 6f);

    /// <summary>A small crown (the summit / a cleared world).</summary>
    public static Sprite Crown => crown != null ? crown : crown = Draw(128, (x, y) =>
    {
        float body = Poly(x, y, new[] { new Vector2(22, 30), new Vector2(106, 30), new Vector2(112, 92), new Vector2(86, 64),
                                        new Vector2(64, 100), new Vector2(42, 64), new Vector2(16, 92) }) - 3f;
        float bar = Box(x, y, 64, 26, 44, 9, 4);
        float g1 = Circ(x, y, 16, 96, 9), g2 = Circ(x, y, 64, 106, 10), g3 = Circ(x, y, 112, 96, 9);
        return Mathf.Min(Mathf.Min(body, bar), Mathf.Min(g1, Mathf.Min(g2, g3)));
    });

    /// <summary>A horizontal fade: opaque at the left edge, clear at the right (screen-edge shading).</summary>
    public static Sprite SideFade => sideFade != null ? sideFade : sideFade = Draw(64, (x, y) => -1f, (u, v) => new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, u)));

    /// <summary>A five-point star.</summary>
    public static Sprite Star => star != null ? star : star = Draw(128, (x, y) =>
    {
        var p = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float r = i % 2 == 0 ? 58f : 25f;
            p[i] = new Vector2(64f + Mathf.Cos(a) * r, 62f + Mathf.Sin(a) * r);
        }
        // the star is concave: union of the 5 triangles (tip, inner left, inner right) and the inner pentagon
        float d = Poly(x, y, new[] { p[1], p[3], p[5], p[7], p[9] });
        for (int i = 0; i < 10; i += 2)
            d = Mathf.Min(d, Poly(x, y, new[] { p[(i + 9) % 10], p[i], p[(i + 1) % 10] }));
        return d - 1.5f;
    });
}
