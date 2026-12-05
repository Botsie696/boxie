using UnityEngine;

/// <summary>
/// Procedural sprites for the journey map (made once, cached, white so the Image colour tints them): an isometric cube
/// (three shaded faces: the game's own block, for the floating map decor), a dashed portal ring, a rounded diamond (the
/// path's "cube dots"), the map pin's pointer, a soft vertical fade and a crown; for the next level (the goal) a sunburst,
/// a glass glint and the cracks that spread over its padlock as you get closer.
/// </summary>
public static class JourneyIcons
{
    static Sprite isoCube, dashedRing, diamond, pinTail, crown, thickRing, thinRing, star, sideFade, rays, shine, playArrow, close;
    static readonly Sprite[] lockCracks = new Sprite[3];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        isoCube = dashedRing = diamond = pinTail = crown = thickRing = thinRing = star = sideFade = rays = shine = playArrow = close = null;
        for (int i = 0; i < lockCracks.Length; i++) lockCracks[i] = null;
    }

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

    /// <summary>A soft sunburst: 12 rays fading out from the middle (the prize ahead: spin it slowly behind a goal).</summary>
    public static Sprite Rays => rays != null ? rays : rays = Draw(256, (x, y) => -1f, (u, v) =>
    {
        float dx = u - 0.5f, dy = v - 0.5f;
        float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;                         // 0 middle .. 1 edge
        float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(Mathf.Atan2(dy, dx) * 6f)), 8f);
        float fall = Mathf.Clamp01(1f - r);
        float inner = Mathf.SmoothStep(0f, 1f, r / 0.3f);                     // the middle sits behind the node anyway
        return new Color(1f, 1f, 1f, Mathf.Clamp01(ray * fall * fall * inner + 0.22f * fall * fall * fall));
    });

    /// <summary>The PLAY arrow: a soft-cornered triangle pointing right, its centroid on the sprite's centre, so it sits
    /// optically centred in a round button (MenuIcons.Play runs into the texture's edges and has sharp corners).</summary>
    public static Sprite PlayArrow => playArrow != null ? playArrow : playArrow = Draw(128, (x, y) =>
        Poly(x, y, new[] { new Vector2(40, 22), new Vector2(110, 64), new Vector2(40, 106) }) - 9f);

    /// <summary>A glint for glass: a soft vertical band with a thin bright line beside it (rotate it, sweep it across).</summary>
    public static Sprite Shine => shine != null ? shine : shine = Draw(64, (x, y) => -1f, (u, v) =>
    {
        float a = (u - 0.42f) / 0.2f, b = (u - 0.8f) / 0.05f;
        float along = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / 0.2f);   // soft ends
        return new Color(1f, 1f, 1f, Mathf.Clamp01((Mathf.Exp(-a * a * 2f) * 0.75f + Mathf.Exp(-b * b) * 0.55f) * along));
    });

    /// <summary>Cracks in the menu padlock (MenuIcons.Lock, same 128 space: body x 24..104, y 14..78), one stage per sprite
    /// (0, 1, 2): lay them over the lock, all three = about to break. White: tint them dark.</summary>
    public static Sprite LockCrack(int stage)
    {
        stage = Mathf.Clamp(stage, 0, lockCracks.Length - 1);
        if (lockCracks[stage] != null) return lockCracks[stage];
        Vector2[][] lines;
        switch (stage)
        {
            case 0:   // from the top left corner down toward the middle, with a branch
                lines = new[] { new[] { new Vector2(22, 72), new Vector2(36, 62), new Vector2(32, 52), new Vector2(44, 43), new Vector2(40, 32) },
                                new[] { new Vector2(36, 62), new Vector2(47, 67) } };
                break;
            case 1:   // in from the right edge
                lines = new[] { new[] { new Vector2(106, 58), new Vector2(92, 52), new Vector2(97, 41), new Vector2(84, 33), new Vector2(89, 22) },
                                new[] { new Vector2(92, 52), new Vector2(80, 60) } };
                break;
            default:  // up from the bottom on both sides of the keyhole
                lines = new[] { new[] { new Vector2(50, 12), new Vector2(55, 22), new Vector2(49, 29), new Vector2(56, 37) },
                                new[] { new Vector2(78, 12), new Vector2(73, 21), new Vector2(81, 28) },
                                new[] { new Vector2(55, 22), new Vector2(62, 25) } };
                break;
        }
        return lockCracks[stage] = Draw(128, (x, y) =>
        {
            float d = float.MaxValue;
            foreach (Vector2[] line in lines)
                for (int i = 1; i < line.Length; i++) d = Mathf.Min(d, Seg(x, y, line[i - 1], line[i]));
            return Mathf.Max(d - 2.1f, Box(x, y, 64, 46, 37, 29, 7));   // only on the lock's body
        });
    }

    /// <summary>A close cross: two round-capped strokes, centred (for a round close button).</summary>
    public static Sprite Close => close != null ? close : close = Draw(128, (x, y) =>
        Mathf.Min(Seg(x, y, new Vector2(34, 34), new Vector2(94, 94)), Seg(x, y, new Vector2(34, 94), new Vector2(94, 34))) - 9f);

    static float Seg(float x, float y, Vector2 a, Vector2 b)
    {
        Vector2 p = new Vector2(x - a.x, y - a.y), e = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(p, e) / Vector2.Dot(e, e));
        return (p - e * h).magnitude;
    }
}
