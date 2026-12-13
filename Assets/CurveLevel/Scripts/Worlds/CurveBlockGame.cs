using System.Collections.Generic;
using CurveLevel.Quest;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    /// <summary>
    /// BLOCK DROP's background: ONE falling-block game filling the whole view behind everything - a giant, quiet picture the
    /// level is played in front of (no console, no frame). Four games stand round you, one per side: when the camera turns
    /// with the track the next one slides across (it has been playing all along). A bot places every piece; the stack climbs
    /// as the runner nears the cage, and the cage breaking clears it in flashes. Flat cells faded toward the sky so it reads
    /// as a backdrop and never fights the track. Cheap: per board one mesh for the cells (rewritten only when a piece locks
    /// or rows flash) + one for the falling piece; the board is built in unit cells and scaled to the screen.
    /// </summary>
    [DisallowMultipleComponent]
    public class CurveBlockGame : MonoBehaviour
    {
        public Camera cam;
        public CurveGame game;
        public Material material;
        public int boards = 4;
        [Tooltip("Share of the camera's far plane the boards stand at (in front of the sky, behind every prop).")]
        [Range(0.5f, 0.95f)] public float depthShare = 0.91f;
        [Tooltip("Board height / view height (a little over 1: the well runs off the top and bottom).")]
        public float cover = 1.04f;
        [Tooltip("Seconds per row the piece falls (start of the run -> near the cage). Slow: it is a backdrop.")]
        public Vector2 rowSeconds = new Vector2(0.34f, 0.22f);
        [Tooltip("Stack height (rows) the bot aims for at the start / at the cage.")]
        public Vector2 fillRows = new Vector2(4f, 12f);
        [Tooltip("The colour the cells fade toward (the sky's middle) and how far: high = a quiet picture.")]
        public Color backdrop = new Color(0.08f, 0.06f, 0.11f, 1f);
        [Range(0f, 1f)] public float fade = 0.6f;
        [Tooltip("The empty well's cells: this much lighter than the backdrop (the board's grid).")]
        [Range(0f, 0.3f)] public float wellTint = 0.1f;

        const int H = 20, MaxW = 18;
        int W = 10;
        int pad;   // empty grid columns each side of a board, so neighbouring boards meet edge to edge and fill any screen

        sealed class Board
        {
            public int[,] grid = new int[MaxW, H];   // 0 empty, else palette index + 1
            public Transform root, pieceT;
            public Mesh cells, piece;
            public System.Random rng;
            public int type, rot, x, targetRot, targetX;
            public float y, timer, flashT = -1f, celebrateT = -1f, colour;
            public int[] flashRows = new int[4];
            public int flashCount;
            public bool dirty = true, pieceDirty = true;
        }

        Board[] list;
        bool celebrated;

        void Start()
        {
            if (cam == null) cam = Camera.main;
            // the well is as wide as the screen allows at 20 rows (10 on a phone, wider on a tablet / landscape)
            W = Mathf.Clamp(Mathf.RoundToInt(H * Mathf.Max(0.3f, cam.aspect) / cover), 10, MaxW);
            list = new Board[boards];
            for (int i = 0; i < boards; i++)
            {
                var b = new Board { rng = new System.Random(1000 + i * 77) };
                b.root = new GameObject("Board" + i).transform;
                b.root.SetParent(cam.transform, false);
                b.cells = new Mesh { name = "BoardCells" };
                b.cells.MarkDynamic();
                Renderer(b.root.gameObject, b.cells);
                var pieceGo = new GameObject("Piece");
                pieceGo.transform.SetParent(b.root, false);
                b.pieceT = pieceGo.transform;
                b.piece = new Mesh { name = "BoardPiece" };
                b.piece.MarkDynamic();
                Renderer(pieceGo, b.piece);
                Garbage(b, 3 + i % 3);
                Spawn(b);
                list[i] = b;
            }
        }

        void Renderer(GameObject go, Mesh m)
        {
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void OnDestroy()
        {
            if (list == null) return;
            foreach (Board b in list) { if (b.cells != null) Destroy(b.cells); if (b.piece != null) Destroy(b.piece); }
        }

        // ------------------------------------------------------------------ the game

        void Garbage(Board b, int rows)
        {
            for (int y = 0; y < rows; y++)
            {
                int hole = b.rng.Next(W);
                for (int x = 0; x < W; x++) if (x != hole && b.rng.NextDouble() < 0.85) b.grid[x, y] = 1 + b.rng.Next(QuestProps.BlockPaint.Length);
            }
            b.dirty = true;
        }

        static Vector2Int Cell(int type, int rot, int i)
        {
            Vector2Int c = QuestProps.Pieces[type][i];
            if (type == 1) return c;   // O never turns
            int n = type == 0 ? 4 : 3;  // I turns in its 4x4 box, the rest in 3x3
            for (int k = 0; k < (rot & 3); k++) c = new Vector2Int(n - 1 - c.y, c.x);
            return c;
        }

        bool Fits(Board b, int type, int rot, int px, int py)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2Int c = Cell(type, rot, i);
                int x = px + c.x, y = py - c.y;
                if (x < 0 || x >= W || y < 0) return false;
                if (y < H && b.grid[x, y] != 0) return false;
            }
            return true;
        }

        int DropY(Board b, int type, int rot, int px)
        {
            int y = H + 1;
            if (!Fits(b, type, rot, px, y)) return -1;
            while (Fits(b, type, rot, px, y - 1)) y--;
            return y;
        }

        void Spawn(Board b)
        {
            b.type = b.rng.Next(7);
            b.colour = 1 + b.rng.Next(QuestProps.BlockPaint.Length);
            b.rot = 0;
            b.x = W / 2 - 2;
            b.y = H + 1;
            // the bot: try every turn / column, score the landing (lower, flatter, no holes; clears only when it should)
            float targetH = Mathf.Lerp(fillRows.x, fillRows.y, Progress);
            float bestScore = float.MinValue;
            b.targetRot = 0; b.targetX = b.x;
            for (int r = 0; r < 4; r++)
                for (int x = -2; x < W; x++)
                {
                    int y = DropY(b, b.type, r, x);
                    if (y < 0) continue;
                    float score = Evaluate(b, b.type, r, x, y, targetH) + (float)b.rng.NextDouble() * 0.6f;
                    if (score > bestScore) { bestScore = score; b.targetRot = r; b.targetX = x; }
                }
            if (bestScore == float.MinValue) { Clear(b); return; }
            b.pieceDirty = true;
        }

        float Evaluate(Board b, int type, int rot, int px, int py, float targetH)
        {
            var g = b.grid;
            for (int i = 0; i < 4; i++) { Vector2Int c = Cell(type, rot, i); int x = px + c.x, y = py - c.y; if (y < H) g[x, y] = 99; }
            int lines = 0, holes = 0, agg = 0, bump = 0, maxH = 0, prev = -1;
            for (int y = 0; y < H; y++) { bool full = true; for (int x = 0; x < W; x++) if (g[x, y] == 0) { full = false; break; } if (full) lines++; }
            for (int x = 0; x < W; x++)
            {
                int h = 0;
                for (int y = H - 1; y >= 0; y--) if (g[x, y] != 0) { h = y + 1; break; }
                for (int y = 0; y < h; y++) if (g[x, y] == 0) holes++;
                agg += h; maxH = Mathf.Max(maxH, h);
                if (prev >= 0) bump += Mathf.Abs(h - prev);
                prev = h;
            }
            for (int i = 0; i < 4; i++) { Vector2Int c = Cell(type, rot, i); int x = px + c.x, y = py - c.y; if (y < H) g[x, y] = 0; }
            // below the target height: build up (clears only now and then); above it: clear lines
            float lineW = maxH < targetH ? -0.2f : 1.4f;
            return -0.51f * agg / W + lineW * lines - 0.36f * holes - 0.18f * bump - (maxH > H - 3 ? 4f : 0f);
        }

        void Lock(Board b)
        {
            int py = Mathf.RoundToInt(b.y);
            bool toppedOut = false;
            for (int i = 0; i < 4; i++)
            {
                Vector2Int c = Cell(b.type, b.rot, i);
                int x = b.x + c.x, y = py - c.y;
                if (y >= H) toppedOut = true;
                else if (x >= 0 && x < W && y >= 0) b.grid[x, y] = (int)b.colour;
            }
            if (toppedOut) { Clear(b); return; }
            b.flashCount = 0;
            for (int y = 0; y < H && b.flashCount < 4; y++)
            {
                bool full = true;
                for (int x = 0; x < W; x++) if (b.grid[x, y] == 0) { full = false; break; }
                if (full) b.flashRows[b.flashCount++] = y;
            }
            if (b.flashCount > 0) b.flashT = 0f;
            b.dirty = true;
            Spawn(b);
        }

        void RemoveFlashRows(Board b)
        {
            for (int k = b.flashCount - 1; k >= 0; k--)
            {
                int row = b.flashRows[k];
                for (int y = row; y < H - 1; y++) for (int x = 0; x < W; x++) b.grid[x, y] = b.grid[x, y + 1];
                for (int x = 0; x < W; x++) b.grid[x, H - 1] = 0;
            }
            b.flashCount = 0;
            b.flashT = -1f;
            b.dirty = true;
        }

        void Clear(Board b)
        {
            System.Array.Clear(b.grid, 0, b.grid.Length);
            Garbage(b, 2);
            b.dirty = true;
            Spawn(b);
        }

        float Progress => game != null ? Mathf.Clamp01(game.Score / (float)CurveQuest.RunLegs) : 0f;

        /// <summary>The cage broke: every board clears, row after row, in flashes.</summary>
        public void Celebrate()
        {
            if (list == null) return;
            foreach (Board b in list) b.celebrateT = 0f;
        }

        void Update()
        {
            if (list == null) return;
            float dt = Time.deltaTime;
            if (!celebrated && game != null && game.Rescued) { celebrated = true; Celebrate(); }
            float rowTime = Mathf.Lerp(rowSeconds.x, rowSeconds.y, Progress);
            foreach (Board b in list)
            {
                if (b.celebrateT >= 0f)
                {
                    float was = b.celebrateT;
                    b.celebrateT += dt;
                    // one row an instant, from the top down
                    int from = H - 1 - Mathf.FloorToInt(was / 0.06f), to = H - 1 - Mathf.FloorToInt(b.celebrateT / 0.06f);
                    for (int y = from; y > to && y >= 0; y--) for (int x = 0; x < W; x++) b.grid[x, y] = 0;
                    if (from != to) b.dirty = true;
                    if (to < -6) { b.celebrateT = -1f; Garbage(b, 1); Spawn(b); }
                    continue;
                }
                if (b.flashT >= 0f)
                {
                    b.flashT += dt;
                    b.dirty = true;
                    if (b.flashT > 0.45f) RemoveFlashRows(b);
                    continue;
                }
                b.timer += dt;
                while (b.timer >= rowTime)
                {
                    b.timer -= rowTime;
                    // first turn and slide toward the bot's choice, then fall
                    if (b.rot != b.targetRot && Fits(b, b.type, b.rot + 1, b.x, Mathf.RoundToInt(b.y))) { b.rot = (b.rot + 1) & 3; b.pieceDirty = true; }
                    else if (b.x != b.targetX && Fits(b, b.type, b.rot, b.x + (int)Mathf.Sign(b.targetX - b.x), Mathf.RoundToInt(b.y))) b.x += (int)Mathf.Sign(b.targetX - b.x);
                    else if (Fits(b, b.type, b.rot, b.x, Mathf.RoundToInt(b.y) - 1)) b.y -= 1f;
                    else { Lock(b); break; }
                }
            }
        }

        void LateUpdate()
        {
            if (list == null || cam == null) return;
            // the four games round you: game i stands at yaw i*90; a quarter turn of the camera slides it one screen across
            Transform rig = cam.transform.parent != null ? cam.transform.parent : cam.transform;
            float yaw = rig.eulerAngles.y;
            float viewH = cam.orthographic ? cam.orthographicSize * 2f : 2f * cam.farClipPlane * depthShare * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float viewW = viewH * cam.aspect;
            float cell = viewH * cover / H;
            float boardW = W * cell;
            // whole cells, no gap: the grid runs on from one game into the next (no dark channel behind the track)
            int padNow = Mathf.Max(0, Mathf.CeilToInt((viewW / cell - W) * 0.5f + 0.01f));
            if (padNow != pad) { pad = padNow; foreach (Board pb in list) pb.dirty = true; }
            float spacing = (W + 2 * pad) * cell;
            float rowTime = Mathf.Lerp(rowSeconds.x, rowSeconds.y, Progress);
            float depth = cam.farClipPlane * depthShare;
            for (int i = 0; i < list.Length; i++)
            {
                Board b = list[i];
                float k = Mathf.DeltaAngle(yaw, i * 360f / list.Length) / (360f / list.Length);
                bool show = Mathf.Abs(k) < 1f;
                if (b.root.gameObject.activeSelf != show) b.root.gameObject.SetActive(show);
                if (!show) continue;
                b.root.localPosition = new Vector3(k * spacing, 0f, depth);
                b.root.localRotation = Quaternion.identity;
                b.root.localScale = new Vector3(cell, cell, cell);
                if (b.dirty) { RebuildGrid(b); b.dirty = false; }
                if (b.pieceDirty) { RebuildPiece(b); b.pieceDirty = false; }
                // the falling piece glides between rows
                float glide = Mathf.Clamp01(b.timer / rowTime);
                float yv = b.y - (Fits(b, b.type, b.rot, b.x, Mathf.RoundToInt(b.y) - 1) ? glide : 0f);
                b.pieceT.localPosition = CellPos(b.x, yv) + new Vector3(0f, 0f, -0.05f);
            }
        }

        Vector3 CellPos(float x, float y) => new Vector3(x - W * 0.5f + 0.5f, y - H * 0.5f + 0.5f, 0f);

        // ------------------------------------------------------------------ meshes (flat cells facing the camera)

        static readonly List<Vector3> V = new List<Vector3>(8192);
        static readonly List<Vector3> N = new List<Vector3>(8192);
        static readonly List<Color> C = new List<Color>(8192);
        static readonly List<int> T = new List<int>(12288);

        static void Begin() { V.Clear(); N.Clear(); C.Clear(); T.Clear(); }

        static void Write(Mesh m)
        {
            m.Clear();
            m.SetVertices(V);
            m.SetNormals(N);
            m.SetColors(C);
            m.SetTriangles(T, 0);
            m.RecalculateBounds();
        }

        static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            int i = V.Count;
            V.Add(a); V.Add(b); V.Add(c); V.Add(d);
            // vertex colours reach the shader as they are: in a linear-space project they must be linear already
            Color lin = col.linear; lin.a = col.a;
            for (int k = 0; k < 4; k++) { N.Add(Vector3.back); C.Add(lin); }
            // a b c d clockwise seen from the camera (looking down +z)
            T.Add(i); T.Add(i + 1); T.Add(i + 2); T.Add(i); T.Add(i + 2); T.Add(i + 3);
        }

        Color Quiet(Color c, float extraFade = 0f)
        {
            Color q = Color.Lerp(c, backdrop, Mathf.Clamp01(fade + extraFade));
            q.a = 0f;   // the prop shader's alpha = glow
            return q;
        }

        // one cell: a flat square with a soft bevel (light top-left, darker bottom-right), like a painted block
        void BlockCell(Vector3 at, Color c)
        {
            const float g = 0.04f, bev = 0.15f;
            float o = 0.5f - g, i = o - bev;
            Vector3 p0 = at + new Vector3(-o, -o), p1 = at + new Vector3(-o, o), p2 = at + new Vector3(o, o), p3 = at + new Vector3(o, -o);
            Vector3 q0 = at + new Vector3(-i, -i), q1 = at + new Vector3(-i, i), q2 = at + new Vector3(i, i), q3 = at + new Vector3(i, -i);
            Color top = Color.Lerp(c, Color.white, 0.18f), left = Color.Lerp(c, Color.white, 0.08f), right = c * 0.82f, bottom = c * 0.68f;
            top.a = left.a = right.a = bottom.a = c.a;
            Quad(q0, q1, q2, q3, c);
            Quad(p1, p2, q2, q1, top);
            Quad(p0, p1, q1, q0, left);
            Quad(q3, q2, p2, p3, right);
            Quad(p0, q0, q3, p3, bottom);
        }

        void EmptyCell(Vector3 at, Color c)
        {
            const float o = 0.46f;
            Quad(at + new Vector3(-o, -o), at + new Vector3(-o, o), at + new Vector3(o, o), at + new Vector3(o, -o), c);
        }

        void RebuildGrid(Board b)
        {
            Begin();
            Color well = Color.Lerp(backdrop, Color.white, wellTint); well.a = 0f;
            for (int y = 0; y < H; y++)
            {
                bool flashing = false;
                for (int k = 0; k < b.flashCount; k++) if (b.flashRows[k] == y) flashing = true;
                for (int x = -pad; x < W + pad; x++)
                {
                    int v = x >= 0 && x < W ? b.grid[x, y] : 0;
                    Vector3 at = CellPos(x, y);
                    if (v == 0) { EmptyCell(at, well); continue; }
                    Color c = Quiet(QuestProps.BlockPaint[(v - 1) % QuestProps.BlockPaint.Length]);
                    if (flashing)
                    {
                        // a cleared row blinks pale (a soft glow, never full white)
                        float blink = 0.5f + 0.5f * Mathf.Sin(b.flashT * 36f);
                        c = Color.Lerp(c, Color.Lerp(Color.white, backdrop, fade * 0.5f), 0.6f * blink);
                        c.a = 0.35f * blink;
                    }
                    BlockCell(at, c);
                }
            }
            Write(b.cells);
        }

        void RebuildPiece(Board b)
        {
            Begin();
            Color pc = Quiet(QuestProps.BlockPaint[((int)b.colour - 1) % QuestProps.BlockPaint.Length], -0.12f);   // the live piece a touch brighter
            for (int i = 0; i < 4; i++)
            {
                Vector2Int c = Cell(b.type, b.rot, i);
                BlockCell(new Vector3(c.x, -c.y, 0f), pc);
            }
            Write(b.piece);
        }
    }
}
