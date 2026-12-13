using UnityEngine;

/// <summary>
/// "Block Rain": the GIANT falling-block game played far away on the horizon (BrBackdrop draws it). A bot plays it for real -
/// every piece turns, slides and drops to the place it picked (low, flat, no holes), locks; full rows flash and clear; the
/// stack grows as the level goes on and clears itself when it nears the top. The board lives in a tiny texture (10 x 20,
/// point sampled, written only when something changes), so it costs the backdrop one texture read per pixel of the well.
/// The BLOCK DROP side quest's bot (CurveBlockGame), moved into the level.
/// </summary>
public sealed class BrFarGame
{
    public const int W = 10, H = 20;

    readonly int[,] grid = new int[W, H];   // 0 empty, else jewel + 1
    readonly System.Random rng;
    readonly Color32[] px = new Color32[W * H];
    readonly Color32[] jewels = new Color32[BrKit.Jewels.Length];
    readonly int[] flashRows = new int[4];
    int flashCount;
    int type, rot, x, targetRot, targetX, colour;
    float y, timer, flashT = -1f;
    bool dirty = true;

    public Texture2D Texture { get; private set; }
    /// <summary>A row is clearing (0..1 flash), for the backdrop's glow.</summary>
    public float Flash { get; private set; }
    public int LinesCleared { get; private set; }

    public BrFarGame(int seed)
    {
        rng = new System.Random(seed);
        for (int i = 0; i < jewels.Length; i++)
        {
            Color c = BrKit.Jewel(i);
            jewels[i] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), 255);
        }
        Texture = new Texture2D(W, H, TextureFormat.RGBA32, false, true) { name = "BlockRainFarGame", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Garbage(4);
        Spawn(0.3f);
        Upload();
    }

    public void Dispose() { if (Texture != null) Object.Destroy(Texture); Texture = null; }

    static Vector2Int Cell(int type, int rot, int i)
    {
        Vector2Int c = BrKit.Shapes[type][i];
        if (type == 1) return c;                 // O never turns
        int n = type == 0 ? 4 : 3;
        for (int k = 0; k < (rot & 3); k++) c = new Vector2Int(n - 1 - c.y, c.x);
        return c;
    }

    bool Fits(int t, int r, int px0, int py)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector2Int c = Cell(t, r, i);
            int cx = px0 + c.x, cy = py + c.y;
            if (cx < 0 || cx >= W || cy < 0) return false;
            if (cy < H && grid[cx, cy] != 0) return false;
        }
        return true;
    }

    int DropY(int t, int r, int px0)
    {
        int yy = H;
        if (!Fits(t, r, px0, yy)) return -1;
        while (Fits(t, r, px0, yy - 1)) yy--;
        return yy;
    }

    void Garbage(int rows)
    {
        for (int yy = 0; yy < rows; yy++)
        {
            int hole = rng.Next(W);
            for (int xx = 0; xx < W; xx++) if (xx != hole && rng.NextDouble() < 0.8) grid[xx, yy] = 1 + rng.Next(jewels.Length);
        }
        dirty = true;
    }

    void Spawn(float progress)
    {
        type = rng.Next(7);
        colour = 1 + rng.Next(jewels.Length);
        rot = 0;
        x = W / 2 - 2;
        y = H;
        float targetH = Mathf.Lerp(5f, 13f, progress);
        float best = float.MinValue;
        targetRot = 0; targetX = x;
        for (int r = 0; r < 4; r++)
            for (int xx = -2; xx < W; xx++)
            {
                int yy = DropY(type, r, xx);
                if (yy < 0) continue;
                float s = Evaluate(type, r, xx, yy, targetH) + (float)rng.NextDouble() * 0.6f;
                if (s > best) { best = s; targetRot = r; targetX = xx; }
            }
        if (best == float.MinValue) Clear();
        dirty = true;
    }

    float Evaluate(int t, int r, int px0, int py, float targetH)
    {
        for (int i = 0; i < 4; i++) { Vector2Int c = Cell(t, r, i); int cy = py + c.y; if (cy < H) grid[px0 + c.x, cy] = 99; }
        int lines = 0, holes = 0, agg = 0, bump = 0, maxH = 0, prev = -1;
        for (int yy = 0; yy < H; yy++) { bool full = true; for (int xx = 0; xx < W; xx++) if (grid[xx, yy] == 0) { full = false; break; } if (full) lines++; }
        for (int xx = 0; xx < W; xx++)
        {
            int h = 0;
            for (int yy = H - 1; yy >= 0; yy--) if (grid[xx, yy] != 0) { h = yy + 1; break; }
            for (int yy = 0; yy < h; yy++) if (grid[xx, yy] == 0) holes++;
            agg += h; maxH = Mathf.Max(maxH, h);
            if (prev >= 0) bump += Mathf.Abs(h - prev);
            prev = h;
        }
        for (int i = 0; i < 4; i++) { Vector2Int c = Cell(t, r, i); int cy = py + c.y; if (cy < H) grid[px0 + c.x, cy] = 0; }
        float lineW = maxH < targetH ? -0.2f : 1.4f;
        return -0.51f * agg / W + lineW * lines - 0.36f * holes - 0.18f * bump - (maxH > H - 4 ? 4f : 0f);
    }

    void Lock(float progress)
    {
        int py = Mathf.RoundToInt(y);
        bool toppedOut = false;
        for (int i = 0; i < 4; i++)
        {
            Vector2Int c = Cell(type, rot, i);
            int cx = x + c.x, cy = py + c.y;
            if (cy >= H) toppedOut = true;
            else if (cx >= 0 && cx < W && cy >= 0) grid[cx, cy] = colour;
        }
        if (toppedOut) { Clear(); Spawn(progress); return; }
        flashCount = 0;
        for (int yy = 0; yy < H && flashCount < 4; yy++)
        {
            bool full = true;
            for (int xx = 0; xx < W; xx++) if (grid[xx, yy] == 0) { full = false; break; }
            if (full) flashRows[flashCount++] = yy;
        }
        if (flashCount > 0) flashT = 0f;
        dirty = true;
        Spawn(progress);
    }

    void RemoveFlashRows()
    {
        for (int k = flashCount - 1; k >= 0; k--)
        {
            int row = flashRows[k];
            for (int yy = row; yy < H - 1; yy++) for (int xx = 0; xx < W; xx++) grid[xx, yy] = grid[xx, yy + 1];
            for (int xx = 0; xx < W; xx++) grid[xx, H - 1] = 0;
        }
        LinesCleared += flashCount;
        flashCount = 0;
        flashT = -1f;
        dirty = true;
    }

    void Clear()
    {
        System.Array.Clear(grid, 0, grid.Length);
        Garbage(2);
    }

    /// <summary>Plays dt seconds. rowSeconds = how long a piece takes per row (slow: it is far away).</summary>
    public void Tick(float dt, float progress, float rowSeconds)
    {
        if (flashT >= 0f)
        {
            flashT += dt;
            Flash = Mathf.Clamp01(1f - Mathf.Abs(flashT - 0.25f) / 0.25f);
            dirty = true;
            if (flashT > 0.5f) { RemoveFlashRows(); Flash = 0f; }
        }
        else
        {
            timer += dt;
            int guard = 0;
            while (timer >= rowSeconds && guard++ < 8)
            {
                timer -= rowSeconds;
                int py = Mathf.RoundToInt(y);
                if (rot != targetRot && Fits(type, (rot + 1) & 3, x, py)) { rot = (rot + 1) & 3; dirty = true; }
                else if (x != targetX && Fits(type, rot, x + (int)Mathf.Sign(targetX - x), py)) { x += (int)Mathf.Sign(targetX - x); dirty = true; }
                else if (Fits(type, rot, x, py - 1)) { y -= 1f; dirty = true; }
                else { Lock(progress); break; }
            }
        }
        if (dirty) Upload();
    }

    void Upload()
    {
        dirty = false;
        for (int yy = 0; yy < H; yy++)
        {
            bool flashing = false;
            for (int k = 0; k < flashCount; k++) if (flashRows[k] == yy) flashing = true;
            for (int xx = 0; xx < W; xx++)
            {
                int g = grid[xx, yy];
                Color32 c = g == 0 ? new Color32(0, 0, 0, 0) : jewels[(g - 1) % jewels.Length];
                if (flashing && g != 0) c = Color32.Lerp(c, new Color32(255, 255, 255, 255), 0.4f + 0.6f * Flash);
                px[yy * W + xx] = c;
            }
        }
        int pyy = Mathf.RoundToInt(y);
        for (int i = 0; i < 4; i++)
        {
            Vector2Int c = Cell(type, rot, i);
            int cx = x + c.x, cy = pyy + c.y;
            if (cx < 0 || cx >= W || cy < 0 || cy >= H) continue;
            Color32 j = jewels[(colour - 1) % jewels.Length];
            j.a = 153;   // 0.6: the falling piece glows
            px[cy * W + cx] = j;
        }
        if (Texture != null) { Texture.SetPixels32(px); Texture.Apply(false); }
    }
}
