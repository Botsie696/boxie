using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 3.16 HUD: the score pill's progress border (Hud36.Percent316). A thin stroke that runs along the pill's own capsule
/// outline, clockwise from top centre, at an even speed per pixel of edge (a radial fill would rush round the ends and
/// crawl along the straights). It sits on the pill's rim (HudThemer311 draws the rim, which reads as the empty track).
///   fill     0..1 of the way round, a round-capped stroke with a small bright tip and a soft halo at its head
///   best     a short line across the border at the player's best (&lt; 0 = none); flash 0..1 grows it and turns it gold
/// Geometry is rebuilt only when a value moves (Set) or the pill resizes.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class PillRing316 : MaskableGraphic
{
    [Tooltip("Stroke width in reference pixels (1080 x 1920).")]
    public float stroke = 6f;
    [Tooltip("Gap between the pill's outer edge and the stroke.")]
    public float inset = 0.5f;
    public Color fillColor = Color.white;
    public Color headColor = Color.white;
    public Color tickColor = Color.white;
    public Color tickShade = new Color(0f, 0f, 0f, 0.55f);
    public Color flashColor = new Color(1f, 0.82f, 0.3f, 1f);

    float fill, best = -1f, flash, glow;

    /// <summary>Sets the ring; rebuilds only when something visibly changed.</summary>
    public void Set(float fillAmount, float bestAt, float bestFlash, float ringGlow)
    {
        fillAmount = Mathf.Clamp01(fillAmount);
        if (Mathf.Abs(fillAmount - fill) < 0.0004f && Mathf.Abs(bestAt - best) < 0.0004f
            && Mathf.Abs(bestFlash - flash) < 0.01f && Mathf.Abs(ringGlow - glow) < 0.01f) return;
        fill = fillAmount; best = bestAt; flash = bestFlash; glow = ringGlow;
        SetVerticesDirty();
    }

    /// <summary>Colours changed (a level's theme blending in).</summary>
    public void SetColors(Color track, Color f, Color head, Color tick, Color shade)
    {
        if (track == trackColor && f == fillColor && head == headColor && tick == tickColor && shade == tickShade) return;
        trackColor = track; fillColor = f; headColor = head; tickColor = tick; tickShade = shade;
        SetVerticesDirty();
    }

    [Tooltip("The empty part of the ring, drawn the whole way round over the pill's rim (so a rim the same colour as the fill never hides it).")]
    public Color trackColor = new Color(0.1f, 0.1f, 0.14f, 0.9f);

    // a stroke along the path from s0 to s1, with round caps when `caps`
    void Strip(VertexHelper vh, float s0, float s1, Color col, bool caps)
    {
        float hw = stroke * 0.5f, len = s1 - s0;
        int n = Mathf.Max(2, Mathf.CeilToInt(len / Mathf.Clamp(q / 3f, 1f, 2.5f)));
        int first = vh.currentVertCount;
        for (int i = 0; i <= n; i++)
        {
            At(s0 + len * i / n, out Vector2 p, out Vector2 d);
            Vector2 o = Normal(d) * hw;
            vh.AddVert(p + o, col, Vector4.zero);
            vh.AddVert(p - o, col, Vector4.zero);
            if (i > 0)
            {
                int b = first + (i - 1) * 2;
                vh.AddTriangle(b, b + 1, b + 3);
                vh.AddTriangle(b, b + 3, b + 2);
            }
        }
        if (!caps) return;
        At(s0, out Vector2 p0, out Vector2 d0);
        Cap(vh, p0, -d0, hw, col);
        At(s1, out Vector2 p1, out Vector2 d1);
        Cap(vh, p1, d1, hw, col);
    }

    // ------------------------------------------------------------------ the capsule path

    [Tooltip("Follow a square-cornered pill (HudThemer311's Pixel / Voxel / Sketchbook looks) instead of the capsule.")]
    public bool square;

    // The path: a rounded rectangle through the stroke's centre - half-width hx, half-height hy, corner radius rc
    // (the capsule: rc = hy; square looks: a corner just round enough for the stroke to turn cleanly).
    float hx, hy, rc, sx, sy, q, P;
    Vector2 c;

    public void SetSquare(bool sq)
    {
        if (sq == square) return;
        square = sq;
        SetVerticesDirty();
    }

    bool Measure()
    {
        Rect r = rectTransform.rect;
        float off = inset + stroke * 0.5f;
        hx = r.width * 0.5f - off;
        hy = r.height * 0.5f - off;
        if (hx <= 1f || hy <= 1f) return false;
        rc = square ? Mathf.Min(hy, stroke * 0.5f + 1f) : Mathf.Min(hx, hy);
        sx = hx - rc;                 // half of the top / bottom straight
        sy = hy - rc;                 // half of a side straight
        q = 0.5f * Mathf.PI * rc;     // a quarter corner
        P = 4f * sx + 4f * sy + 4f * q;
        c = r.center;
        return true;
    }

    /// <summary>Point and travel direction `s` along the path (0 = top centre, clockwise).</summary>
    void At(float s, out Vector2 pos, out Vector2 dir)
    {
        s = Mathf.Repeat(s, P);
        // top (right half), corner TR, right side, corner BR, bottom, corner BL, left side, corner TL, top (left half)
        if (s < sx) { pos = new Vector2(s, hy); dir = Vector2.right; }
        else if ((s -= sx) < q) Corner(new Vector2(sx, sy), 90f, s, out pos, out dir);
        else if ((s -= q) < 2f * sy) { pos = new Vector2(hx, sy - s); dir = Vector2.down; }
        else if ((s -= 2f * sy) < q) Corner(new Vector2(sx, -sy), 0f, s, out pos, out dir);
        else if ((s -= q) < 2f * sx) { pos = new Vector2(sx - s, -hy); dir = Vector2.left; }
        else if ((s -= 2f * sx) < q) Corner(new Vector2(-sx, -sy), -90f, s, out pos, out dir);
        else if ((s -= q) < 2f * sy) { pos = new Vector2(-hx, -sy + s); dir = Vector2.up; }
        else if ((s -= 2f * sy) < q) Corner(new Vector2(-sx, sy), -180f, s, out pos, out dir);
        else { s -= q; pos = new Vector2(-sx + s, hy); dir = Vector2.right; }
        pos += c;
    }

    // clockwise round a corner centred at `centre`, starting at angle `fromDeg`
    void Corner(Vector2 centre, float fromDeg, float s, out Vector2 pos, out Vector2 dir)
    {
        float t = fromDeg * Mathf.Deg2Rad - (rc > 0.001f ? s / rc : 0f);
        pos = centre + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * rc;
        dir = new Vector2(Mathf.Sin(t), -Mathf.Cos(t));
    }

    static Vector2 Normal(Vector2 dir) => new Vector2(-dir.y, dir.x);   // left of travel = outward on a clockwise path

    // ------------------------------------------------------------------ mesh

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!Measure()) return;
        float hw = stroke * 0.5f;

        if (trackColor.a > 0.001f) Strip(vh, 0f, P, trackColor, false);   // the whole loop: the empty channel

        if (fill > 0.0005f)
        {
            Color fc = Color.Lerp(fillColor, Color.white, glow * 0.55f);
            float len = fill * P;
            Strip(vh, 0f, len, fc, true);
            At(len, out Vector2 p1, out _);
            // the head: a soft halo and a small bright tip, so the moving end is noticed without a thick bar
            Disc(vh, p1, hw * 2.6f, new Color(headColor.r, headColor.g, headColor.b, 0.28f + 0.3f * glow), new Color(headColor.r, headColor.g, headColor.b, 0f));
            Disc(vh, p1, hw * 0.78f, headColor, headColor);
        }

        if (best > 0.001f && best < 0.999f)
        {
            At(best * P, out Vector2 bp, out Vector2 bd);
            Vector2 nrm = Normal(bd);
            float reach = hw + 5f + 4f * flash, thick = 1.6f + 0.8f * flash;
            Color tc = Color.Lerp(tickColor, flashColor, flash);
            Bar(vh, bp, nrm, bd, reach + 1.6f, thick + 1.6f, tickShade);
            Bar(vh, bp, nrm, bd, reach, thick, tc);
        }
    }

    static void Cap(VertexHelper vh, Vector2 p, Vector2 forward, float r, Color col)
    {
        const int seg = 8;
        int ci = vh.currentVertCount;
        vh.AddVert(p, col, Vector4.zero);
        Vector2 side = Normal(forward);
        for (int i = 0; i <= seg; i++)
        {
            float a = Mathf.PI * i / seg;
            vh.AddVert(p + (side * Mathf.Cos(a) + forward * Mathf.Sin(a)) * r, col, Vector4.zero);
            if (i > 0) vh.AddTriangle(ci, ci + i, ci + i + 1);
        }
    }

    static void Disc(VertexHelper vh, Vector2 p, float r, Color inner, Color outer)
    {
        const int seg = 16;
        int ci = vh.currentVertCount;
        vh.AddVert(p, inner, Vector4.zero);
        for (int i = 0; i <= seg; i++)
        {
            float a = 2f * Mathf.PI * i / seg;
            vh.AddVert(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, outer, Vector4.zero);
            if (i > 0) vh.AddTriangle(ci, ci + i, ci + i + 1);
        }
    }

    // a short bar across the border: `reach` either side of the path, `thick` along it
    static void Bar(VertexHelper vh, Vector2 p, Vector2 across, Vector2 along, float reach, float thick, Color col)
    {
        int b = vh.currentVertCount;
        Vector2 a = across * reach, t = along * (thick * 0.5f);
        vh.AddVert(p - a - t, col, Vector4.zero);
        vh.AddVert(p + a - t, col, Vector4.zero);
        vh.AddVert(p + a + t, col, Vector4.zero);
        vh.AddVert(p - a + t, col, Vector4.zero);
        vh.AddTriangle(b, b + 1, b + 2);
        vh.AddTriangle(b, b + 2, b + 3);
    }
}
