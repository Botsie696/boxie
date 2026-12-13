using UnityEngine;

namespace CurveLevel.Quest
{
    /// <summary>
    /// The rescue quest's cage, drawn once in code and shared by the journey map node, the ready card and the run HUD:
    ///   CageBars  a birdcage in shaded gold with a dark outline: plinth, seven bars curving into a dome, two rings, a hook
    ///   CageFill  its inside (the dark glass behind the prisoner; also the portrait's mask)
    ///   Ticket    a ticket stub with a star, white (tint it)
    /// Both cage sprites are 256 x 288 px (aspect 8:9) with the same layout, so one rect fits both.
    /// </summary>
    public static class CurveQuestArt
    {
        public const float Aspect = 256f / 288f;
        const int Wpx = 256, Hpx = 288;
        const float Cx = 128f, R = 92f, BodyY0 = 40f, DomeY = 160f, KnobY = 266f;

        static Sprite bars, fill, ticket;

        public static Sprite CageBars => bars != null ? bars : bars = MakeBars();
        public static Sprite CageFill => fill != null ? fill : fill = MakeFill();
        public static Sprite Ticket => ticket != null ? ticket : ticket = MakeTicket();

        /// <summary>The prisoner's box inside the cage, as a share of the sprite rect (x, y, w, h from bottom-left).</summary>
        public static Rect Inside => new Rect((Cx - R + 6f) / Wpx, BodyY0 / Hpx, (2f * R - 12f) / Wpx, (DomeY + R - 20f - BodyY0) / Hpx);

        static Sprite MakeBars()
        {
            var tex = NewTex(Wpx, Hpx);
            var px = new Color32[Wpx * Hpx];
            Color ink = new Color(0.2f, 0.09f, 0.03f, 1f);
            Color dark = new Color(0.78f, 0.47f, 0.1f, 1f), gold = new Color(1f, 0.79f, 0.26f, 1f), shine = new Color(1f, 0.96f, 0.72f, 1f);
            for (int y = 0; y < Hpx; y++)
                for (int x = 0; x < Wpx; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float d = Deepest(fx, fy, out float across, out bool vertical);
                    float a = Mathf.Clamp01(d + 3f);
                    if (a <= 0f) { px[y * Wpx + x] = new Color32(0, 0, 0, 0); continue; }
                    // a round bar: light on the left, dark on the right (vertical bars); top-lit for the rest
                    float shade = vertical ? 1f - (across + 0.35f) * (across + 0.35f) : Mathf.Clamp01(0.55f + across * 0.6f);
                    Color body = shade > 0.6f ? Color.Lerp(gold, shine, (shade - 0.6f) / 0.4f) : Color.Lerp(dark, gold, shade / 0.6f);
                    Color c = Color.Lerp(ink, body, Mathf.Clamp01(d + 0.5f));
                    c.a = a;
                    px[y * Wpx + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, Wpx, Hpx), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>How deep (px) the point is inside the nearest cage part; across = -1..1 over the part's width.</summary>
        static float Deepest(float x, float y, out float across, out bool vertical)
        {
            float best = -99f;
            across = 0f;
            vertical = false;
            float dx = x - Cx;

            // the plinth: a rounded slab under the cage, and its lip
            float pd = RoundRect(x, y, Cx - R - 14f, 12f, Cx + R + 14f, BodyY0, 9f);
            if (pd > best) { best = pd; across = (y - 12f) / (BodyY0 - 12f) * 2f - 1f; vertical = false; }

            // the dome's radius at this height (straight sides below DomeY)
            float rr = y <= DomeY ? R : Mathf.Sqrt(Mathf.Max(0f, R * R - (y - DomeY) * (y - DomeY)));
            bool inBody = y >= BodyY0 - 2f && y <= DomeY + R;

            // seven bars, curving in with the dome
            if (inBody && rr > 1f)
                for (int k = -3; k <= 3; k++)
                {
                    float bx = Cx + k / 3.6f * rr;
                    float hw = 3.6f;
                    float d = hw - Mathf.Abs(x - bx);
                    if (d > best) { best = d; across = (x - bx) / hw; vertical = true; }
                }

            // the frame: straight sides + the dome arc
            float frame = 5.2f;
            if (y >= BodyY0 - 2f && y <= DomeY)
            {
                float d = frame - Mathf.Abs(Mathf.Abs(dx) - R);
                if (d > best) { best = d; across = (Mathf.Abs(dx) - R) / frame * Mathf.Sign(dx); vertical = true; }
            }
            if (y >= DomeY - 1f)
            {
                float r = Mathf.Sqrt(dx * dx + (y - DomeY) * (y - DomeY));
                float d = frame - Mathf.Abs(r - R);
                if (d > best) { best = d; across = (r - R) / frame; vertical = false; }
            }

            // two rings round the body
            foreach (float ry in new[] { DomeY, 100f })
            {
                if (Mathf.Abs(dx) > R + 2f) continue;
                float d = 3.6f - Mathf.Abs(y - ry);
                if (d > best) { best = d; across = (y - ry) / 3.6f; vertical = false; }
            }

            // the hook on top
            float kr = Mathf.Sqrt(dx * dx + (y - KnobY) * (y - KnobY));
            float kd = 4.5f - Mathf.Abs(kr - 11f);
            if (kd > best) { best = kd; across = (y - KnobY) / 11f; vertical = false; }
            if (y > DomeY + R - 3f && y < KnobY - 10f)
            {
                float sd = 3.4f - Mathf.Abs(dx);
                if (sd > best) { best = sd; across = dx / 3.4f; vertical = true; }
            }
            return best;
        }

        static Sprite MakeFill()
        {
            var tex = NewTex(Wpx, Hpx);
            var px = new Color32[Wpx * Hpx];
            for (int y = 0; y < Hpx; y++)
                for (int x = 0; x < Wpx; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f, dx = fx - Cx;
                    float d;
                    if (fy < BodyY0) d = fy - BodyY0;
                    else if (fy <= DomeY) d = R - Mathf.Abs(dx);
                    else d = R - Mathf.Sqrt(dx * dx + (fy - DomeY) * (fy - DomeY));
                    byte a = (byte)(255 * Mathf.Clamp01(d + 0.5f));
                    px[y * Wpx + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, Wpx, Hpx), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeTicket()
        {
            const int w = 96, h = 64;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float a = RoundRect(x + 0.5f, y + 0.5f, 0f, 0f, w, h, 10f);
                    float n1 = Mathf.Sqrt(x * x + (y - 32f) * (y - 32f)) - 10f;
                    float n2 = Mathf.Sqrt((x - 96f) * (x - 96f) + (y - 32f) * (y - 32f)) - 10f;
                    a = Mathf.Min(a, Mathf.Min(n1, n2));
                    if (Mathf.Abs(x - 66) < 2 && (y / 6) % 2 == 0) a = Mathf.Min(a, 0.3f);
                    float sx = x - 34f, sy = y - 32f;
                    float star = 12f + 5f * Mathf.Cos(Mathf.Atan2(sy, sx) * 5f);
                    if (sx * sx + sy * sy < star * star) a = Mathf.Min(a, 0.35f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(a)));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static Texture2D NewTex(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        /// <summary>Signed depth (px) inside a rounded rect (x0,y0)-(x1,y1).</summary>
        static float RoundRect(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float cx = Mathf.Clamp(x, x0 + r, x1 - r), cy = Mathf.Clamp(y, y0 + r, y1 - r);
            return r - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        }
    }
}
