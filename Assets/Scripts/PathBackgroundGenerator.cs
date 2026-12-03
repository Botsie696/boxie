using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Surrounds the path with a backdrop of huge low-poly rock walls and floating rocks, so the runner reads as crossing a deep chasm.
/// Real geometry, so the orthographic camera's motion gives parallax. Everything is spawned on a world grid around the player and
/// recycled as the player moves.
///
/// The backdrop never interrupts the route: a piece is never placed where it would touch a path cube, and every few frames each piece
/// is tested from the camera's point of view - if it would draw over any cube of the path, it is shrunk away until it no longer does.
/// The foot of every wall fades into the camera's background colour (the pack's height fog), so the rocks never look planted on a floor.
/// Tick <see cref="enableBackground"/> off to remove the whole effect.
///
/// Runs after every level controller (they end at 1052, OceanDriveController): a level's own rock layout and its RockTopBuilt
/// dressing are in place before the first fill, and a layout change asked for in a frame is acted on in that frame. Before,
/// a level picked in the menu first filled the view with the scene's default rocks, then kept them on screen (and held its
/// own islands hidden) until the camera looked away - Ocean Drive's bay stayed empty for seconds after a start.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(1060)]
public class PathBackgroundGenerator : MonoBehaviour
{
    [Header("Master switch")]
    [Tooltip("Turn the rock backdrop on or off.")]
    public bool enableBackground = true;

    [Header("References (found automatically when empty)")]
    public DynamicPathGenerator generator;
    public CubeRailRunner player;
    public Camera cam;
    [Tooltip("The houses on cliffs. Background rock keeps clear of them and never draws over them.")]
    public NeonWindowDecorator houses;

    [Header("Prefabs")]
    [Tooltip("Cliff pieces stacked into the huge walls.")]
    public GameObject[] wallPrefabs;
    [Tooltip("Rocks that float in the void.")]
    public GameObject[] floatingRocks;
    [Tooltip("Tiny gravel, scaled up into drifting debris.")]
    public GameObject[] debris;

    [Header("Layout")]
    public float cellSize = 46f;
    [Tooltip("How far around the player the backdrop is kept (horizontal).")]
    public float spawnRadius = 45f;
    [Tooltip("Rocks are also kept around the route this far, so the backdrop is in place before the camera reaches it. Nothing is built or removed while the camera can see it.")]
    public float pathReach = 50f;
    [Range(0f, 1f)] public float wallChance = 0.75f;
    [Range(1, 3)] public int wallsPerCell = 1;
    [Range(0f, 1f)] public float floatingChance = 0.5f;
    [Range(0, 4)] public int floatingPerCell = 1;
    [Range(0, 6)] public int debrisPerCell = 1;
    public int seed = 7;

    [Header("Walls")]
    public Vector2 wallWidth = new Vector2(28f, 70f);
    [Tooltip("Total height of a wall column; it is fogged out long before the bottom.")]
    public float wallDepth = 260f;
    [Range(1, 8)] public int wallMaxStack = 8;
    [Tooltip("Wall tops sit between anchor+x and anchor+y, in world units above/below the player's height.")]
    public Vector2 wallTopRange = new Vector2(35f, 100f);

    [Header("Floating rocks")]
    public Vector2 floatingWidth = new Vector2(12f, 34f);
    public Vector2 floatingHeightRange = new Vector2(-90f, 20f);
    public Vector2 debrisWidth = new Vector2(2f, 6f);

    [Header("Fallback fog (only when the scene has no ChasmFog)")]
    [Tooltip("Rock is untouched this far below a wall's top...")]
    public float fogClearDrop = 0f;
    [Tooltip("...and fully the background colour this far below it.")]
    public float fogFullDrop = 70f;
    public Color rockTint = new Color(0.32f, 0.36f, 0.5f, 1f);

    [Header("Path protection")]
    [Tooltip("Walls stay at least this far (horizontally) from every path cube, so the space around the route is an empty chasm.")]
    public float wallClearance = 32f;
    public float floatingClearance = 20f;
    [Tooltip("Background rock stays at least this far (horizontally) from every house and the cliff it stands on.")]
    public float houseClearance = 12f;
    [Tooltip("Extra room kept around every path cube.")]
    public float pathMargin = 3f;
    [Tooltip("Extra vertical room: rock tops stay this far below/away from any path cube they are next to.")]
    public float pathMarginVertical = 10f;
    public float fadeSeconds = 0.45f;
    public float refreshInterval = 0.25f;

    [Header("Below the sight-lines (nothing ever shrinks in view)")]
    [Tooltip("Rock may only stand below every sight-line from the route to the camera, whichever way the camera swings, so it can never cover the route and never has to shrink away in view. Rock tops are lowered to fit; rock that stops fitting because new track appeared is removed while it is off screen.")]
    public bool belowViewRays = false;
    [Tooltip("Lowest camera pitch (degrees) the rule guards against. The rig holds 35.26.")]
    [Range(10f, 60f)] public float guardPitch = 30f;
    [Tooltip("Extra height kept under the sight-lines.")]
    public float rayMargin = 4f;
    [Tooltip("Track that has not been laid yet may appear this far (horizontally) from the end of the route, so rock this close to the end is kept low enough for that too.")]
    public float futureReach = 100f;
    [Tooltip("...and as much as this far below the end's height.")]
    public float futureDrop = 30f;
    [Tooltip("Mobile / toon: stop stacking a column once its next piece would start inside the solid fog (it could never be seen).")]
    public bool stopStackAtSolidFog = false;

    class Piece
    {
        public Transform root;        // unscaled holder; its localScale is the fade
        public Vector3 pos;
        public Quaternion rot;
        public Bounds local;          // in holder space, at full size
        public float vis = 1f;
        public bool blocked;
        public bool applied;          // the fade state was written to the holder and it is at its target: nothing to do until it changes
        public float clearance;       // horizontal gap kept from every path cube, at any height
        // MobilePerf312 (3.12 only) bookkeeping, unused elsewhere
        public GameObject prefab;     // pool key
        public Renderer[] renderers;  // cached on first sight test (after the top is dressed)
        public Bounds[] restBounds;   // their bounds at full size, for sight tests while the cell is held hidden
        public bool violating;        // broke the sight-line rule at the last check: re-check fully next time
    }

    class Cell
    {
        public readonly List<Piece> pieces = new List<Piece>();
        public Transform root;
        public bool hidden;           // MobilePerf312: built while in view, held back (inactive) until out of view
        public int gen;               // MobilePerf312: the layout generation it was built with (see PerfStartRebuild)
    }

    // ---------- MobilePerf312 (MainScene prop camera 3.12 only; see MobilePerf312.cs) ----------
    // perf is true only in 3.12. Every path below that checks it gives the same backdrop with far less work:
    //   - sight-line retirement checks a piece only against track laid since its last check (adding track can only
    //     create a clash, removing it never can; a piece that clashed is re-checked in full)
    //   - the blocking test only ray-tests the path points whose view-ray can reach the piece (screen-space bins)
    //   - "near the route" cells are marked once per refresh instead of testing every cube for every cell
    //   - a cell built while in view is held hidden and shown once out of view, instead of destroyed and rebuilt
    //   - rock pieces are pooled per prefab instead of Instantiate / Destroy
    //   - with the chasm fog running (it always is in 3.12) the per-piece property block only carried values the
    //     shader ignores, so rocks use a tinted shared material instead and SRP-batch
    bool perf, perfChecked;
    readonly Dictionary<int, Vector3> perfPrevCubes = new Dictionary<int, Vector3>();
    readonly Dictionary<int, Vector3> perfCurCubes = new Dictionary<int, Vector3>();
    readonly List<Vector3> perfNewPoints = new List<Vector3>();
    readonly HashSet<Vector2Int> perfRouteCells = new HashSet<Vector2Int>();
    readonly Dictionary<Vector2Int, Cell> perfHeld = new Dictionary<Vector2Int, Cell>();
    readonly Dictionary<GameObject, Stack<Transform>> perfPool = new Dictionary<GameObject, Stack<Transform>>();
    readonly Dictionary<Transform, (MeshFilter[] filters, Mesh[] meshes)> perfPooledMeshes = new Dictionary<Transform, (MeshFilter[], Mesh[])>();
    readonly List<Vector2Int> perfKeys = new List<Vector2Int>();
    Transform perfPoolRoot;
    static readonly Dictionary<(Material, Color), Material> perfTinted = new Dictionary<(Material, Color), Material>();
    static readonly HashSet<Material> perfTintedSet = new HashSet<Material>();
    // blocking bins
    Vector2[] perfProj = new Vector2[0];
    int[] perfBinStart = new int[0], perfBinItems = new int[0];
    int perfBinsX, perfBinsY;
    Vector2 perfBinMin;
    float perfBinSize = 4f;

    // Level transitions (3.12): a look change used to throw away every out-of-sight cell and build the whole neighbourhood
    // again in ONE frame - and the leaving and the arriving level each asked for it, so it ran two or three times on the
    // door's frame (most of the transition hitch). Now the requests of a frame are merged into one, and the off-screen
    // cells are swapped for new-layout ones nearest first under a per-frame time budget, as are the new cells a refresh
    // wants. Cells in view are never touched (as before), so what the camera shows is the same.
    [Tooltip("MobilePerf312 (3.12) only: milliseconds per frame the backdrop may spend building rock cells after a level change or a big refresh; the rest carries on next frame. At least one cell is always built per frame.")]
    [Range(1f, 12f)] public float perfBuildBudgetMs = 3f;
    // Level starts (3.12): the field is filled at the start, but the route past the start door is laid over the next frames
    // and the level may swap the layout - and a cell in view used to be held hidden until the camera looked away, so a
    // level picked in the menu (or a restart) showed a bare backdrop for seconds. For a moment after the first fill and
    // after a soft restart, cells in view are built / swapped and shown at once, like the first fill.
    [Tooltip("MobilePerf312 (3.12) only: seconds after the first fill and after a soft restart during which rock cells the camera can see are built and shown at once (and a layout change swaps them too), instead of waiting until the camera looks away.")]
    [Range(0f, 4f)] public float perfStartShowSeconds = 1.5f;
    [Tooltip("MobilePerf312 (3.12) only: the per-frame build budget during that start moment.")]
    [Range(1f, 20f)] public float perfStartBudgetMs = 8f;
    float perfStartShowUntil = -1f;
    int perfStartShowFrame = -1;   // and at least this many frames: a phone's first frames after a load can be slow
    bool PerfStartShow => perf && (Time.unscaledTime < perfStartShowUntil || Time.frameCount < perfStartShowFrame);
    void PerfArmStartShow()
    {
        perfStartShowUntil = Time.unscaledTime + perfStartShowSeconds;
        perfStartShowFrame = Time.frameCount + Mathf.RoundToInt(perfStartShowSeconds * 40f);
    }
    bool perfRebuildPending;
    int perfLayoutGen;
    readonly List<Vector2Int> perfStale = new List<Vector2Int>();      // cells built with the old layout, nearest first
    int perfStaleNext;
    readonly List<Vector2Int> perfStaleInView = new List<Vector2Int>(); // stale but in view: retried once out of view
    float perfStaleGiveUpAt;
    readonly List<Vector2Int> perfPending = new List<Vector2Int>();    // wanted new cells a refresh had no time left for
    readonly HashSet<Vector2Int> perfPendingSet = new HashSet<Vector2Int>();
    readonly System.Diagnostics.Stopwatch perfWork = new System.Diagnostics.Stopwatch();
    readonly Plane[] perfFrustum = new Plane[6];
    Vector2 perfSortFrom;
    System.Comparison<Vector2Int> perfByDistance;

    /// <summary>
    /// Optional: called with the holder of every rock top just placed (the first piece of a wall column, or a floating
    /// rock), so a look can dress it (StorybookCheckpointController puts trees / houses / towers on it). Children added to
    /// the holder fade and retire with the rock. Null = nothing happens (every other scene).
    /// </summary>
    public System.Action<Transform, bool> RockTopBuilt;

    readonly Dictionary<Vector2Int, Cell> cells = new Dictionary<Vector2Int, Cell>();
    readonly List<Vector3> cubePoints = new List<Vector3>();
    readonly List<Vector4> houseSpots = new List<Vector4>();     // x, z, radius, top y
    readonly List<Vector3> protectedPoints = new List<Vector3>(); // path cubes plus points on each house: no rock may draw over these
    Vector3 frontier;      // the last cube of the route: more track may be laid beyond it
    bool hasFrontier;
    Transform container;
    float nextRefresh;
    float anchorY;
    bool anchorSet;
    bool filled;
    readonly Dictionary<Vector2Int, float> retryAt = new Dictionary<Vector2Int, float>();
    Vector3 lastCamDir;

    void OnDisable() { Clear(); }

    void Clear()
    {
        cells.Clear();
        perfHeld.Clear();
        perfPool.Clear();
        perfPooledMeshes.Clear();
        perfPrevCubes.Clear();
        perfStale.Clear(); perfStaleInView.Clear(); perfStaleNext = 0;
        perfPending.Clear(); perfPendingSet.Clear();
        perfRebuildPending = false;
        perfPoolRoot = null;   // it lives under the container, destroyed below
        if (container != null)
        {
            if (Application.isPlaying) Destroy(container.gameObject); else DestroyImmediate(container.gameObject);
            container = null;
        }
    }

    void Reset() { AutoFind(); }

    void AutoFind()
    {
        if (generator == null) generator = FindFirstObjectByType<DynamicPathGenerator>();
        if (player == null) player = FindFirstObjectByType<CubeRailRunner>();
        if (cam == null) cam = Camera.main;
        if (houses == null) houses = FindFirstObjectByType<NeonWindowDecorator>();
    }

    void Start() { AutoFind(); }

    void LateUpdate()
    {
        if (!perfChecked) { perf = MobilePerf312.Background; perfChecked = true; }
        if (!enableBackground) { if (container != null) Clear(); return; }
        if (generator == null || player == null || cam == null) { AutoFind(); if (generator == null || player == null || cam == null) return; }
        if (wallPrefabs == null || wallPrefabs.Length == 0) return;

        if (container == null)
        {
            container = new GameObject("PathBackground").transform;
            container.SetParent(transform, false);
            nextRefresh = 0f;
        }

        Vector3 dir = cam.transform.forward;
        bool camMoved = (dir - lastCamDir).sqrMagnitude > 1e-6f;
        bool built = false;
        if (perf)
        {
            perfWork.Restart();
            // a soft restart: the path is rebuilt and the camera rewinds to the start - a start again
            if (player.IsRebuilding) PerfArmStartShow();
            UnityEngine.Profiling.Profiler.BeginSample("Backdrop.StagedBuild");
            if (perfRebuildPending) { perfRebuildPending = false; PerfStartRebuild(); }
            built = PerfBuildPending() | PerfReplaceStale();
            UnityEngine.Profiling.Profiler.EndSample();
        }
        if (Time.time >= nextRefresh || camMoved || built)
        {
            UnityEngine.Profiling.Profiler.BeginSample("Backdrop.Refresh");
            if (Time.time >= nextRefresh) { nextRefresh = Time.time + refreshInterval; Refresh(); }
            UnityEngine.Profiling.Profiler.EndSample();
            lastCamDir = dir;
            UnityEngine.Profiling.Profiler.BeginSample("Backdrop.Blocking");
            UpdateBlocking();
            UnityEngine.Profiling.Profiler.EndSample();
        }
        UnityEngine.Profiling.Profiler.BeginSample("Backdrop.Fade");
        Fade();
        UnityEngine.Profiling.Profiler.EndSample();
    }

    // ---------- placement ----------

    void Refresh()
    {
        Vector3 p = player.transform.position;
        anchorY = anchorSet ? Mathf.Lerp(anchorY, p.y, 0.2f) : p.y;
        anchorSet = true;

        UnityEngine.Profiling.Profiler.BeginSample("Backdrop.CollectCubes");
        CollectCubes();
        UnityEngine.Profiling.Profiler.EndSample();
        Plane[] frustum = GeometryUtility.CalculateFrustumPlanes(cam);
        bool first = !filled;
        filled = true;
        if (first && perf) PerfArmStartShow();
        bool showNow = first || PerfStartShow;   // the first fill, or the moment after a start: cells in view are shown too
        UnityEngine.Profiling.Profiler.BeginSample("Backdrop.RetireUnfit");
        if (belowViewRays) RetireUnfit(frustum);
        UnityEngine.Profiling.Profiler.EndSample();

        // Wanted: around the player and around the route ahead, so rocks are already there before the camera looks that way.
        float reach = Mathf.Max(spawnRadius, pathReach);
        int r = Mathf.CeilToInt(reach / cellSize) + 1;
        int cx = Mathf.FloorToInt(p.x / cellSize), cz = Mathf.FloorToInt(p.z / cellSize);
        UnityEngine.Profiling.Profiler.BeginSample("Backdrop.MarkRoute");
        if (perf) { PerfMaintainHeld(); PerfMarkRouteCells(cx - r - 4, cx + r + 4, cz - r - 4, cz + r + 4); }
        UnityEngine.Profiling.Profiler.EndSample();
        var wanted = new HashSet<Vector2Int>();
        for (int x = cx - r - 4; x <= cx + r + 4; x++)
            for (int z = cz - r - 4; z <= cz + r + 4; z++)
            {
                Vector2 c = new Vector2((x + 0.5f) * cellSize, (z + 0.5f) * cellSize);
                var key = new Vector2Int(x, z);
                if (perf ? !PerfWanted(key, c, p) : !Wanted(c, p)) continue;
                wanted.Add(key);
                if (cells.ContainsKey(key)) continue;
                // Nothing is ever built (or removed) in the camera's sight, except the very first fill (3.12: and the
                // moment after a start, PerfStartShow).
                if (!showNow && retryAt.TryGetValue(key, out float t) && Time.time < t) continue;
                if (perf && perfHeld.TryGetValue(key, out Cell held))
                {
                    // Built earlier while in view: show it as soon as the camera has looked away.
                    if (!showNow && held.pieces.Count > 0 && InSight(held, frustum)) { retryAt[key] = Time.time + 1f; continue; }
                    perfHeld.Remove(key);
                    held.hidden = false;
                    held.root.gameObject.SetActive(true);
                    cells[key] = held;
                    continue;
                }
                // 3.12: out of time this frame - build it on the next one (it is not in view: nothing to see missing).
                if (perf && !first && PerfOverBudget()) { PerfQueue(key); continue; }
                Cell built = BuildCell(x, z);
                if (!showNow && InSight(built, frustum))
                {
                    if (perf)
                    {
                        // Hold it hidden instead of throwing it away and building it again a second later.
                        foreach (Piece hp in built.pieces) if (hp.root != null && hp.renderers == null) PerfCacheRenderers(hp);
                        built.hidden = true;
                        built.root.gameObject.SetActive(false);
                        perfHeld[key] = built;
                    }
                    else Destroy(built.root.gameObject);   // it would pop into view: try again once the camera looks elsewhere
                    retryAt[key] = Time.time + 1f;
                    continue;
                }
                cells[key] = built;
            }

        var drop = new List<Vector2Int>();
        foreach (var kv in cells)
            if (!wanted.Contains(kv.Key) && !InSight(kv.Value, frustum)) drop.Add(kv.Key);
        foreach (var k in drop)
        {
            if (perf) PerfReleaseCell(cells[k]);
            else if (cells[k].root != null) Destroy(cells[k].root.gameObject);
            cells.Remove(k);
        }
        if (perf)
        {
            perfKeys.Clear();
            foreach (var kv in perfHeld) if (!wanted.Contains(kv.Key)) perfKeys.Add(kv.Key);
            foreach (var k in perfKeys) { PerfReleaseCell(perfHeld[k]); perfHeld.Remove(k); }
        }
    }

    /// <summary>
    /// Throws away every cell the camera cannot see and builds the wanted ones again at once, with the current settings
    /// (a checkpoint that changes the layout calls this as its portal is crossed). Cells in view are kept, so nothing pops.
    /// Not called by anything else.
    /// </summary>
    public void RebuildOutOfSight()
    {
        if (container == null || cam == null || generator == null || player == null) return;
        // 3.12: merged with any other request this frame and spread over the next frames (PerfStartRebuild).
        if (perf) { perfRebuildPending = true; return; }
        Plane[] frustum = GeometryUtility.CalculateFrustumPlanes(cam);
        var drop = new List<Vector2Int>();
        foreach (var kv in cells)
            if (!InSight(kv.Value, frustum)) drop.Add(kv.Key);
        foreach (var k in drop)
        {
            if (perf) PerfReleaseCell(cells[k]);
            else if (cells[k].root != null) Destroy(cells[k].root.gameObject);
            cells.Remove(k);
        }
        if (perf)
        {
            foreach (var kv in perfHeld) PerfReleaseCell(kv.Value);   // built with the old settings: never shown
            perfHeld.Clear();
        }
        retryAt.Clear();
        Refresh();
        nextRefresh = Time.time + refreshInterval;
    }

    bool Wanted(Vector2 c, Vector3 player)
    {
        if (Vector2.Distance(c, new Vector2(player.x, player.z)) <= spawnRadius) return true;
        float sq = pathReach * pathReach;
        foreach (Vector3 q in cubePoints)
        {
            float dx = q.x - c.x, dz = q.z - c.y;
            if (dx * dx + dz * dz <= sq) return true;
        }
        return false;
    }

    /// <summary>True if any part of the cell that is not already lost in the fog is inside the camera's view.</summary>
    bool InSight(Cell cell, Plane[] frustum)
    {
        foreach (Piece pc in cell.pieces)
            if (PieceInSight(pc, frustum, cell.hidden)) return true;
        return false;
    }

    bool PieceInSight(Piece pc, Plane[] frustum, bool hidden = false)
    {
        if (pc.root == null) return false;
        ChasmFog chasm = ChasmFog.Active;
        float visibleFloor = chasm != null && chasm.Running ? chasm.SolidY : anchorY - fogFullDrop;   // below this, rock is lost in the fog
        if (perf)
        {
            // Same test with the renderers looked up once (no allocation); a held-back cell is inactive, so its
            // pieces are tested with the bounds they had at full size.
            if (hidden)
            {
                if (pc.restBounds == null) return false;
                foreach (Bounds rb in pc.restBounds)
                    if (rb.max.y >= visibleFloor && GeometryUtility.TestPlanesAABB(frustum, rb)) return true;
                return false;
            }
            if (!pc.root.gameObject.activeInHierarchy) return false;   // faded right out: no renderer would be found
            if (pc.renderers == null) PerfCacheRenderers(pc);
            foreach (Renderer r in pc.renderers)
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                if (b.max.y < visibleFloor) continue;
                if (GeometryUtility.TestPlanesAABB(frustum, b)) return true;
            }
            return false;
        }
        foreach (Renderer r in pc.root.GetComponentsInChildren<Renderer>())
        {
            Bounds b = r.bounds;
            if (b.max.y < visibleFloor) continue;
            if (GeometryUtility.TestPlanesAABB(frustum, b)) return true;
        }
        return false;
    }

    /// <summary>Removes rock that no longer fits under the sight-lines (new track was laid next to it), but only while the camera cannot see it.</summary>
    void RetireUnfit(Plane[] frustum)
    {
        if (perf) { PerfRetireUnfit(frustum); return; }
        foreach (var cell in cells.Values)
            for (int i = cell.pieces.Count - 1; i >= 0; i--)
            {
                Piece pc = cell.pieces[i];
                if (pc.root == null) { cell.pieces.RemoveAt(i); continue; }
                if (!ViolatesViewRays(pc) || PieceInSight(pc, frustum)) continue;
                Destroy(pc.root.gameObject);
                cell.pieces.RemoveAt(i);
            }
    }

    // Same result as above: a piece that passed against the track as it was only has to be checked against the
    // track laid since (frontier and houses are always checked, they are few); one that failed is checked in full.
    void PerfRetireUnfit(Plane[] frustum)
    {
        foreach (var cell in cells.Values)
            for (int i = cell.pieces.Count - 1; i >= 0; i--)
            {
                Piece pc = cell.pieces[i];
                if (pc.root == null) { cell.pieces.RemoveAt(i); continue; }
                pc.violating = pc.violating ? ViolatesViewRays(pc) : ViolatesViewRays(pc, perfNewPoints);
                if (!pc.violating || PieceInSight(pc, frustum)) continue;
                PerfReleasePiece(pc);
                cell.pieces.RemoveAt(i);
            }
    }

    // A held-back cell is re-checked the way a rebuild would check it: against the track laid since it was built.
    void PerfMaintainHeld()
    {
        foreach (var cell in perfHeld.Values)
            for (int i = cell.pieces.Count - 1; i >= 0; i--)
            {
                Piece pc = cell.pieces[i];
                if (pc.root == null) { cell.pieces.RemoveAt(i); continue; }
                bool bad = TouchesPath(pc, perfNewPoints);
                if (!bad && belowViewRays) bad = pc.violating ? ViolatesViewRays(pc) : ViolatesViewRays(pc, perfNewPoints);
                if (!bad) continue;
                PerfReleasePiece(pc);   // hidden: removing it shows nothing
                cell.pieces.RemoveAt(i);
            }
    }

    // ---------- the sight-line rule ----------

    /// <summary>Highest a rock centred at "at" and reaching "halfSize" sideways may stand: below the sight-line up from every path cube and house, at any yaw.</summary>
    float TopLimit(Vector3 at, float halfSize)
    {
        float tan = Mathf.Tan(guardPitch * Mathf.Deg2Rad);
        float limit = float.PositiveInfinity;
        foreach (Vector3 c in cubePoints)
        {
            float dx = c.x - at.x, dz = c.z - at.z;
            float d = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - halfSize);
            limit = Mathf.Min(limit, c.y + d * tan - rayMargin);
        }
        if (hasFrontier)
        {
            float dx = frontier.x - at.x, dz = frontier.z - at.z;
            float d = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - halfSize - futureReach);
            limit = Mathf.Min(limit, frontier.y - futureDrop + d * tan - rayMargin);
        }
        foreach (Vector4 h in houseSpots)
        {
            float dx = h.x - at.x, dz = h.y - at.z;
            float d = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - halfSize - h.z);
            limit = Mathf.Min(limit, h.w - 12f + d * tan - rayMargin);
        }
        return limit;
    }

    static float WorldTop(Piece pc)
    {
        Vector3 c = pc.rot * pc.local.center, e = pc.local.extents;
        Vector3 r = pc.rot * Vector3.right, u = pc.rot * Vector3.up, f = pc.rot * Vector3.forward;
        return pc.pos.y + c.y + Mathf.Abs(r.y) * e.x + Mathf.Abs(u.y) * e.y + Mathf.Abs(f.y) * e.z;
    }

    /// <summary>True if any sight-line from a path cube or house, at any yaw, could pass through the piece.</summary>
    bool ViolatesViewRays(Piece pc) => ViolatesViewRays(pc, cubePoints);

    /// <summary>The same test against the given path points only (plus the frontier and every house).</summary>
    bool ViolatesViewRays(Piece pc, List<Vector3> points)
    {
        float tan = Mathf.Tan(guardPitch * Mathf.Deg2Rad);
        float top = WorldTop(pc), margin = rayMargin * 0.5f;
        Quaternion inv = Quaternion.Inverse(pc.rot);
        Vector3 ext = pc.local.extents, ctr = pc.local.center;
        foreach (Vector3 c in points)
        {
            Vector3 l = inv * (c - pc.pos) - ctr;
            float dx = Mathf.Max(Mathf.Abs(l.x) - ext.x, 0f), dz = Mathf.Max(Mathf.Abs(l.z) - ext.z, 0f);
            if (top > c.y + Mathf.Sqrt(dx * dx + dz * dz) * tan - margin) return true;
        }
        if (hasFrontier)
        {
            Vector3 l = inv * (new Vector3(frontier.x, pc.pos.y, frontier.z) - pc.pos) - ctr;
            float dx = Mathf.Max(Mathf.Abs(l.x) - ext.x, 0f), dz = Mathf.Max(Mathf.Abs(l.z) - ext.z, 0f);
            float d = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - futureReach);
            if (top > frontier.y - futureDrop + d * tan - margin) return true;
        }
        foreach (Vector4 h in houseSpots)
        {
            Vector3 l = inv * (new Vector3(h.x, pc.pos.y, h.y) - pc.pos) - ctr;
            float dx = Mathf.Max(Mathf.Abs(l.x) - ext.x, 0f), dz = Mathf.Max(Mathf.Abs(l.z) - ext.z, 0f);
            float d = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - h.z);
            if (top > h.w - 12f + d * tan - margin) return true;
        }
        return false;
    }

    void CollectCubes()
    {
        cubePoints.Clear();
        if (perf) { perfCurCubes.Clear(); perfNewPoints.Clear(); }
        foreach (var zone in generator.Zones)
            foreach (var seg in zone.segments)
                foreach (var cube in seg.cubes)
                    if (cube != null)
                    {
                        Vector3 cp = cube.transform.position;
                        cubePoints.Add(cp);
                        if (!perf) continue;
                        // New since the last refresh (or moved): the only points earlier checks have not seen.
                        int id = cube.GetInstanceID();
                        perfCurCubes[id] = cp;
                        if (!perfPrevCubes.TryGetValue(id, out Vector3 was) || was != cp) perfNewPoints.Add(cp);
                    }
        if (perf)
        {
            perfPrevCubes.Clear();
            foreach (var kv in perfCurCubes) perfPrevCubes[kv.Key] = kv.Value;
        }

        hasFrontier = false;
        var zs = generator.Zones;
        if (zs.Count > 0)
        {
            var segs = zs[zs.Count - 1].segments;
            for (int i = segs.Count - 1; i >= 0 && !hasFrontier; i--)
                for (int j = segs[i].cubes.Count - 1; j >= 0; j--)
                    if (segs[i].cubes[j] != null) { frontier = segs[i].cubes[j].transform.position; hasFrontier = true; break; }
        }

        if (houses != null) houses.GetHouseFootprints(houseSpots); else houseSpots.Clear();
        protectedPoints.Clear();
        protectedPoints.AddRange(cubePoints);
        foreach (Vector4 h in houseSpots)
        {
            protectedPoints.Add(new Vector3(h.x, h.w, h.y));          // roof
            protectedPoints.Add(new Vector3(h.x, h.w - 12f, h.y));    // the house's base and the top of its cliff
        }
    }

    /// <summary>Horizontal keep-out: nothing sits under, over or beside the route closer than its clearance, so the chasm around the path stays empty.</summary>
    bool TouchesPath(Piece pc)
    {
        Quaternion inv = Quaternion.Inverse(pc.rot);
        Vector3 ext = pc.local.extents, ctr = pc.local.center;
        float sq = pc.clearance * pc.clearance;
        foreach (Vector3 c in cubePoints)
        {
            Vector3 l = inv * (c - pc.pos) - ctr;
            float dx = Mathf.Max(Mathf.Abs(l.x) - ext.x, 0f), dz = Mathf.Max(Mathf.Abs(l.z) - ext.z, 0f);
            if (dx * dx + dz * dz < sq) return true;
        }
        foreach (Vector4 h in houseSpots)
        {
            Vector3 l = inv * (new Vector3(h.x, pc.pos.y, h.y) - pc.pos) - ctr;
            float dx = Mathf.Max(Mathf.Abs(l.x) - ext.x, 0f), dz = Mathf.Max(Mathf.Abs(l.z) - ext.z, 0f);
            float r = h.z + houseClearance;
            if (dx * dx + dz * dz < r * r) return true;
        }
        return belowViewRays && ViolatesViewRays(pc);
    }

    /// <summary>MobilePerf312: the horizontal keep-out only, against the given path points and every house.</summary>
    bool TouchesPath(Piece pc, List<Vector3> points)
    {
        Quaternion inv = Quaternion.Inverse(pc.rot);
        Vector3 ext = pc.local.extents, ctr = pc.local.center;
        float sq = pc.clearance * pc.clearance;
        foreach (Vector3 c in points)
        {
            Vector3 l = inv * (c - pc.pos) - ctr;
            float dx = Mathf.Max(Mathf.Abs(l.x) - ext.x, 0f), dz = Mathf.Max(Mathf.Abs(l.z) - ext.z, 0f);
            if (dx * dx + dz * dz < sq) return true;
        }
        foreach (Vector4 h in houseSpots)
        {
            Vector3 l = inv * (new Vector3(h.x, pc.pos.y, h.y) - pc.pos) - ctr;
            float dx = Mathf.Max(Mathf.Abs(l.x) - ext.x, 0f), dz = Mathf.Max(Mathf.Abs(l.z) - ext.z, 0f);
            float r = h.z + houseClearance;
            if (dx * dx + dz * dz < r * r) return true;
        }
        return false;
    }

    Cell BuildCell(int x, int z)
    {
        var cell = new Cell { gen = perfLayoutGen };
        cell.root = new GameObject("Cell " + x + "," + z).transform;
        cell.root.SetParent(container, false);
        var rng = new System.Random(seed * 73856093 ^ x * 19349663 ^ z * 83492791);
        float F(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Vector3 Jitter() => new Vector3((x + 0.5f + F(-0.4f, 0.4f)) * cellSize, 0f, (z + 0.5f + F(-0.4f, 0.4f)) * cellSize);

        for (int w = 0; w < wallsPerCell; w++)
            if (rng.NextDouble() < wallChance)
            {
                Vector3 at = Jitter();
                at.y = anchorY + F(wallTopRange.x, wallTopRange.y);
                float wWidth = F(wallWidth.x, wallWidth.y);
                if (belowViewRays)
                {
                    at.y = Mathf.Min(at.y, TopLimit(at, wWidth * 0.72f));
                    ChasmFog fogNow = ChasmFog.Active;
                    float lostBelow = fogNow != null && fogNow.Running ? fogNow.SolidY : anchorY - fogFullDrop * 1.5f;
                    if (at.y < lostBelow) continue;   // the whole column would sit in the fog
                }
                BuildWall(cell, at, wWidth, rng);
            }
        int nf = floatingRocks != null && floatingRocks.Length > 0 ? (rng.NextDouble() < floatingChance ? rng.Next(1, floatingPerCell + 1) : 0) : 0;
        for (int i = 0; i < nf; i++)
        {
            Vector3 at = Jitter();
            at.y = anchorY + F(floatingHeightRange.x, floatingHeightRange.y);
            var fpc = AddPiece(cell, floatingRocks[rng.Next(floatingRocks.Length)], at, F(floatingWidth.x, floatingWidth.y), 1f,
                     Quaternion.Euler(F(-15f, 15f), F(0f, 360f), F(-15f, 15f)), at.y, at.y - fogFullDrop * 1.2f, at.y + 40f);
            if (fpc != null && RockTopBuilt != null) RockTopBuilt(fpc.root, false);
        }
        int nd = debris != null && debris.Length > 0 ? rng.Next(0, debrisPerCell + 1) : 0;
        for (int i = 0; i < nd; i++)
        {
            Vector3 at = Jitter();
            at.y = anchorY + F(floatingHeightRange.x, floatingHeightRange.y + 15f);
            AddPiece(cell, debris[rng.Next(debris.Length)], at, F(debrisWidth.x, debrisWidth.y), 1f,
                     Quaternion.Euler(F(0f, 360f), F(0f, 360f), F(0f, 360f)), at.y, at.y - fogFullDrop * 1.2f, at.y + 40f);
        }
        return cell;
    }

    void BuildWall(Cell cell, Vector3 top, float width, System.Random rng)
    {
        float y = top.y;
        float bottom = top.y - wallDepth;
        bool topDressed = false;
        ChasmFog solidFog = stopStackAtSolidFog ? ChasmFog.Active : null;
        float solidY = solidFog != null && solidFog.Running ? solidFog.SolidY - 2f : float.NegativeInfinity;
        for (int n = 0; n < wallMaxStack && y > bottom && y > solidY; n++)
        {
            GameObject prefab = wallPrefabs[rng.Next(wallPrefabs.Length)];
            if (prefab == null) continue;
            float w = width * (float)(0.8 + rng.NextDouble() * 0.2);
            var pc = AddPiece(cell, prefab, new Vector3(top.x, y, top.z), w, 1f,
                              Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), top.y - fogClearDrop, top.y - fogFullDrop, top.y);
            if (pc == null) continue;
            if (!topDressed && RockTopBuilt != null) RockTopBuilt(pc.root, true);
            topDressed = true;
            y -= pc.local.size.y * 0.8f;   // pieces overlap so the joins sit inside the rock
        }
    }

    /// <summary>Places one prefab with its pivot (base centre) at "basePos" minus its own height, i.e. hanging down from basePos.y for walls.</summary>
    Piece AddPiece(Cell cell, GameObject prefab, Vector3 top, float targetWidth, float stretch, Quaternion rot,
                   float fogClearY, float fogFullY, float fogTop)
    {
        if (prefab == null) return null;
        Bounds pb;
        if (!PrefabBounds(prefab, out pb)) return null;
        float footprint = Mathf.Max(pb.size.x, pb.size.z);
        if (footprint < 1e-4f) return null;
        float s = targetWidth / footprint;
        float sy = s * stretch;
        float height = pb.size.y * sy;

        // "top" is where the piece's top sits for walls (hangs down), and its centre for floating pieces.
        bool wall = System.Array.IndexOf(wallPrefabs, prefab) >= 0;
        if (belowViewRays && !wall)
            top.y = Mathf.Min(top.y, TopLimit(top, targetWidth * 0.72f) - height * 0.5f - targetWidth * 0.15f);
        Vector3 pivot = wall ? new Vector3(top.x, top.y - height, top.z) : new Vector3(top.x, top.y - pb.center.y * sy, top.z);

        Piece early = null;
        if (perf)
        {
            // Same keep-out test as below, made before anything is spawned: a rejected piece costs nothing.
            early = new Piece
            {
                pos = pivot,
                rot = rot,
                local = new Bounds(Vector3.Scale(pb.center, new Vector3(s, sy, s)), Vector3.Scale(pb.size, new Vector3(s, sy, s))),
                clearance = wall ? wallClearance : floatingClearance,
                prefab = prefab,
            };
            if (TouchesPath(early)) return null;
        }

        Transform holder;
        GameObject visual;
        bool reused = false;
        if (perf && perfPool.TryGetValue(prefab, out Stack<Transform> stack) && stack.Count > 0)
        {
            // A pooled piece of the same prefab: its colliders are already gone and its materials already set up.
            holder = stack.Pop();
            holder.SetParent(cell.root, false);
            holder.localScale = Vector3.one;
            holder.gameObject.SetActive(true);
            visual = holder.GetChild(0).gameObject;
            reused = true;
        }
        else
        {
            holder = new GameObject(prefab.name).transform;
            holder.SetParent(cell.root, false);
            visual = Instantiate(prefab, holder, false);
        }
        holder.SetPositionAndRotation(pivot, rot);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = new Vector3(s, sy, s);
        if (!reused) foreach (Collider c in visual.GetComponentsInChildren<Collider>(true)) Destroy(c);

        ChasmFog chasmNow = perf ? ChasmFog.Active : null;
        if (perf && chasmNow != null && chasmNow.Running)
        {
            // 3.12: the chasm fog always runs, and then the rock shader takes its fog from the chasm alone (_ChasmFogView.w
            // = 1): the per-piece height-fog values were never used, only the tint. A tinted shared material gives the
            // same pixels with no property block, so the rocks SRP-batch.
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
            {
                r.SetPropertyBlock(null);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            if (!reused) ChasmFog.Apply(visual, receiveShadows: false);
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>()) PerfTint(r);
        }
        else
        {
            Color fog = cam.clearFlags == CameraClearFlags.SolidColor ? cam.backgroundColor : RenderSettings.fogColor;
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", rockTint);
                block.SetColor("_Color", rockTint);
                block.SetColor("_HeightFogColor", fog);
                block.SetFloat("_HeightFogEnd", fogClearY);
                block.SetFloat("_HeightFogStart", fogFullY);
                r.SetPropertyBlock(block);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            if (!reused) ChasmFog.Apply(visual, receiveShadows: false);   // with a ChasmFog in the scene, its fog replaces the per-piece fade above
        }
        if (perf && !reused)
        {
            var mfs = visual.GetComponentsInChildren<MeshFilter>(true);
            var ms = new Mesh[mfs.Length];
            for (int i = 0; i < mfs.Length; i++) ms[i] = mfs[i].sharedMesh;
            perfPooledMeshes[holder] = (mfs, ms);
        }

        Piece piece;
        if (early != null) { piece = early; piece.root = holder; }   // MobilePerf312: already tested above
        else
        {
            piece = new Piece
            {
                root = holder,
                pos = pivot,
                rot = rot,
                local = new Bounds(Vector3.Scale(pb.center, new Vector3(s, sy, s)), Vector3.Scale(pb.size, new Vector3(s, sy, s)))
            };
            piece.clearance = wall ? wallClearance : floatingClearance;
            if (TouchesPath(piece)) { Destroy(holder.gameObject); return null; }
        }

        piece.vis = 1f;
        piece.blocked = false;
        cell.pieces.Add(piece);
        return piece;
    }

    static readonly Dictionary<GameObject, Bounds> boundsCache = new Dictionary<GameObject, Bounds>();

    static bool PrefabBounds(GameObject prefab, out Bounds b)
    {
        if (boundsCache.TryGetValue(prefab, out b) && b.size.sqrMagnitude > 0f) return true;
        b = default;
        var rs = prefab.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return false;
        // Prefabs are unrotated at unit scale, so renderer bounds are already in the prefab's own space.
        b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.sqrMagnitude <= 0f)
        {
            // A runtime template (e.g. a look's procedural rock kept under an inactive parent): its renderers report no
            // bounds, so measure its meshes in its own space.
            bool any = false;
            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 m = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = m.MultiplyPoint3x4(mb.center);
                Vector3 e = mb.extents;
                Vector3 ex = new Vector3(
                    Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
                    Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
                    Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
                var wb = new Bounds(c, ex * 2f);
                if (!any) { b = wb; any = true; } else b.Encapsulate(wb);
            }
            if (!any) return false;
        }
        boundsCache[prefab] = b;
        return true;
    }

    // ---------- keeping the route clear ----------

    void UpdateBlocking()
    {
        if (perf) { PerfUpdateBlocking(); return; }
        Vector3 toCam = -cam.transform.forward;   // orthographic: every ray to the camera is parallel
        Vector3 camPos = cam.transform.position;
        foreach (var cell in cells.Values)
            foreach (var pc in cell.pieces)
            {
                Bounds b = pc.local;
                b.Expand(new Vector3(pathMargin * 2f, pathMarginVertical * 2f, pathMargin * 2f));
                Quaternion inv = Quaternion.Inverse(pc.rot);
                bool block = b.Contains(inv * (camPos - pc.pos));   // never swallow the camera
                if (!block)
                {
                    Vector3 ld = inv * toCam;
                    foreach (Vector3 c in protectedPoints)
                    {
                        var ray = new Ray(inv * (c - pc.pos), ld);
                        if (b.IntersectRay(ray)) { block = true; break; }
                    }
                }
                pc.blocked = block;
            }
    }

    void Fade()
    {
        float step = fadeSeconds > 0.01f ? Time.deltaTime / fadeSeconds : 1f;
        foreach (var cell in cells.Values)
            foreach (var pc in cell.pieces)
            {
                if (pc.root == null) continue;
                float target = pc.blocked ? 0f : 1f;
                // Settled pieces (the vast majority, every frame) are left alone: writing localScale / SetActive on hundreds
                // of rocks per frame was the largest script cost of the whole game.
                if (pc.applied && pc.vis == target) continue;
                pc.vis = Mathf.MoveTowards(pc.vis, target, step);
                float e = pc.vis * pc.vis * (3f - 2f * pc.vis);
                pc.root.localScale = Vector3.one * Mathf.Max(e, 0.0001f);
                pc.root.gameObject.SetActive(pc.vis > 0.001f || !pc.blocked);
                pc.applied = pc.vis == target;
            }
    }

    // ---------- MobilePerf312 helpers (only ever called when perf is on, i.e. in 3.12) ----------

    bool PerfOverBudget() => perfWork.Elapsed.TotalMilliseconds >= (PerfStartShow ? perfStartBudgetMs : perfBuildBudgetMs);

    void PerfQueue(Vector2Int key) { if (perfPendingSet.Add(key)) perfPending.Add(key); }

    float PerfDistSq(Vector2Int k)
    {
        float dx = (k.x + 0.5f) * cellSize - perfSortFrom.x, dz = (k.y + 0.5f) * cellSize - perfSortFrom.y;
        return dx * dx + dz * dz;
    }

    void PerfSortNearest(List<Vector2Int> keys)
    {
        if (keys.Count < 2) return;
        Vector3 p = player.transform.position;
        perfSortFrom = new Vector2(p.x, p.z);
        if (perfByDistance == null) perfByDistance = (a, b) => PerfDistSq(a).CompareTo(PerfDistSq(b));
        keys.Sort(perfByDistance);
    }

    /// <summary>
    /// RebuildOutOfSight, 3.12: everything it did at once - held cells (built with the old settings) go, the retry timers
    /// reset, a refresh runs this frame - except that the out-of-sight cells are not all thrown away and rebuilt here: they
    /// are marked stale and swapped nearest first by PerfReplaceStale over the next frames.
    /// </summary>
    void PerfStartRebuild()
    {
        perfLayoutGen++;
        foreach (var kv in perfHeld) PerfReleaseCell(kv.Value);   // built with the old settings: never shown
        perfHeld.Clear();
        retryAt.Clear();
        perfStale.Clear(); perfStaleInView.Clear(); perfStaleNext = 0;
        foreach (var kv in cells) perfStale.Add(kv.Key);
        PerfSortNearest(perfStale);
        perfStaleGiveUpAt = Time.time + 6f;
        nextRefresh = 0f;
    }

    /// <summary>Swaps stale (old layout) cells that are out of view for new ones, under the frame budget. True if any was built.</summary>
    bool PerfReplaceStale()
    {
        if (perfStaleNext >= perfStale.Count)
        {
            if (perfStaleInView.Count == 0) return false;
            // The ones that were in view: kept as they are (as before) once they have stayed in view long enough.
            if (Time.time > perfStaleGiveUpAt) { perfStaleInView.Clear(); return false; }
            perfStale.Clear(); perfStale.AddRange(perfStaleInView); perfStaleInView.Clear(); perfStaleNext = 0;
            PerfSortNearest(perfStale);
        }
        GeometryUtility.CalculateFrustumPlanes(cam, perfFrustum);
        Vector3 p = player.transform.position;
        bool built = false;
        int done = 0;
        while (perfStaleNext < perfStale.Count)
        {
            if (done > 0 && PerfOverBudget()) break;
            Vector2Int key = perfStale[perfStaleNext++];
            if (!cells.TryGetValue(key, out Cell cell) || cell.gen == perfLayoutGen) continue;
            // never change what is on screen - except at a start (PerfStartShow), where the old layout must not stay
            if (!PerfStartShow && InSight(cell, perfFrustum)) { perfStaleInView.Add(key); continue; }
            PerfReleaseCell(cell);
            cells.Remove(key);
            done++;
            Vector2 c = new Vector2((key.x + 0.5f) * cellSize, (key.y + 0.5f) * cellSize);
            if (!PerfWanted(key, c, p)) continue;
            PerfPlace(key, perfFrustum);
            built = true;
        }
        return built;
    }

    /// <summary>Builds wanted cells a refresh ran out of time for, nearest first, under the frame budget (at least one).</summary>
    bool PerfBuildPending()
    {
        if (perfPending.Count == 0) return false;
        GeometryUtility.CalculateFrustumPlanes(cam, perfFrustum);
        Vector3 p = player.transform.position;
        PerfSortNearest(perfPending);
        bool built = false;
        int i = 0;
        for (; i < perfPending.Count; i++)
        {
            if (built && PerfOverBudget()) break;
            Vector2Int key = perfPending[i];
            perfPendingSet.Remove(key);
            if (cells.ContainsKey(key) || perfHeld.ContainsKey(key)) continue;   // done meanwhile / the refresh shows held ones
            if (retryAt.TryGetValue(key, out float t) && Time.time < t) continue;  // the refresh queues it again later
            Vector2 c = new Vector2((key.x + 0.5f) * cellSize, (key.y + 0.5f) * cellSize);
            if (!PerfWanted(key, c, p)) continue;
            PerfPlace(key, perfFrustum);
            built = true;
        }
        perfPending.RemoveRange(0, i);
        return built;
    }

    /// <summary>Builds one cell exactly as Refresh does: shown if out of view, otherwise held hidden until it is.</summary>
    void PerfPlace(Vector2Int key, Plane[] frustum)
    {
        Cell built = BuildCell(key.x, key.y);
        if (!PerfStartShow && InSight(built, frustum))
        {
            foreach (Piece hp in built.pieces) if (hp.root != null && hp.renderers == null) PerfCacheRenderers(hp);
            built.hidden = true;
            built.root.gameObject.SetActive(false);
            perfHeld[key] = built;
            retryAt[key] = Time.time + 1f;
            return;
        }
        cells[key] = built;
    }

    /// <summary>Wanted() with the "near the route" half looked up from the cells marked this refresh.</summary>
    bool PerfWanted(Vector2Int key, Vector2 c, Vector3 player)
    {
        if (Vector2.Distance(c, new Vector2(player.x, player.z)) <= spawnRadius) return true;
        return perfRouteCells.Contains(key);
    }

    /// <summary>Marks every cell in the window whose centre is within pathReach of a path cube - the exact test Wanted() makes, cube by cube.</summary>
    void PerfMarkRouteCells(int x0, int x1, int z0, int z1)
    {
        perfRouteCells.Clear();
        float sq = pathReach * pathReach;
        foreach (Vector3 q in cubePoints)
        {
            int xa = Mathf.Max(x0, Mathf.FloorToInt((q.x - pathReach) / cellSize - 0.5f) - 1);
            int xb = Mathf.Min(x1, Mathf.CeilToInt((q.x + pathReach) / cellSize - 0.5f) + 1);
            int za = Mathf.Max(z0, Mathf.FloorToInt((q.z - pathReach) / cellSize - 0.5f) - 1);
            int zb = Mathf.Min(z1, Mathf.CeilToInt((q.z + pathReach) / cellSize - 0.5f) + 1);
            for (int x = xa; x <= xb; x++)
                for (int z = za; z <= zb; z++)
                {
                    var key = new Vector2Int(x, z);
                    if (perfRouteCells.Contains(key)) continue;
                    Vector2 c = new Vector2((x + 0.5f) * cellSize, (z + 0.5f) * cellSize);
                    float dx = q.x - c.x, dz = q.z - c.y;
                    if (dx * dx + dz * dz <= sq) perfRouteCells.Add(key);
                }
        }
    }

    void PerfCacheRenderers(Piece pc)
    {
        pc.renderers = pc.root.GetComponentsInChildren<Renderer>();
        pc.restBounds = new Bounds[pc.renderers.Length];
        for (int i = 0; i < pc.renderers.Length; i++) pc.restBounds[i] = pc.renderers[i].bounds;
    }

    /// <summary>Back to the pool: the top's dressing is destroyed (as it was with the rock before), the mesh put back.</summary>
    void PerfReleasePiece(Piece pc)
    {
        Transform holder = pc.root;
        if (holder == null) return;
        pc.root = null;
        if (pc.prefab == null || holder.childCount == 0 || container == null || !perfPooledMeshes.TryGetValue(holder, out var saved))
        {
            Destroy(holder.gameObject);
            return;
        }
        if (perfPoolRoot == null)
        {
            perfPoolRoot = new GameObject("RockPool").transform;
            perfPoolRoot.SetParent(container, false);
            perfPoolRoot.gameObject.SetActive(false);
        }
        for (int i = holder.childCount - 1; i >= 1; i--)
        {
            Transform dressing = holder.GetChild(i);
            dressing.SetParent(perfPoolRoot, false);
            Destroy(dressing.gameObject);
        }
        for (int i = 0; i < saved.filters.Length; i++)
            if (saved.filters[i] != null) saved.filters[i].sharedMesh = saved.meshes[i];   // a look may have swapped it (Spice: Arabian cliff)
        holder.SetParent(perfPoolRoot, false);
        holder.localScale = Vector3.one;
        if (!perfPool.TryGetValue(pc.prefab, out Stack<Transform> stack)) perfPool[pc.prefab] = stack = new Stack<Transform>();
        stack.Push(holder);
    }

    void PerfReleaseCell(Cell cell)
    {
        foreach (Piece pc in cell.pieces) PerfReleasePiece(pc);
        cell.pieces.Clear();
        if (cell.root != null) Destroy(cell.root.gameObject);
    }

    static readonly Dictionary<Material, (Material source, Color tint)> perfTintInfo = new Dictionary<Material, (Material, Color)>();
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");

    /// <summary>The rock tint baked into a shared material copy (what the property block used to set).</summary>
    void PerfTint(Renderer r)
    {
        Material[] mats = r.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            if (m == null) continue;
            if (perfTintInfo.TryGetValue(m, out var info))
            {
                if (info.tint == rockTint || info.source == null) continue;   // already this tint
                m = info.source;                                             // the tint changed since: re-tint the original
            }
            if (!m.HasProperty(BaseColorId) && !m.HasProperty(ColorId)) continue;
            var key = (m, rockTint);
            if (!perfTinted.TryGetValue(key, out Material t) || t == null)
            {
                t = new Material(m) { name = m.name + " (Rock Tint)" };
                if (t.HasProperty(BaseColorId)) t.SetColor(BaseColorId, rockTint);
                if (t.HasProperty(ColorId)) t.SetColor(ColorId, rockTint);
                perfTinted[key] = t;
                perfTintInfo[t] = (m, rockTint);
            }
            mats[i] = t;
            changed = true;
        }
        if (changed) r.sharedMaterials = mats;
    }

    /// <summary>
    /// UpdateBlocking() with the same exact ray test, but only for the path points whose ray toward the camera can reach
    /// the piece at all: every ray is parallel (orthographic), so a point can only hit a piece whose outline, seen along
    /// the view, covers it. Points are binned in that view plane once per call.
    /// </summary>
    void PerfUpdateBlocking()
    {
        Vector3 toCam = -cam.transform.forward;
        Vector3 camPos = cam.transform.position;
        Vector3 u = Vector3.Cross(toCam, Mathf.Abs(toCam.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
        Vector3 v = Vector3.Cross(toCam, u);

        int n = protectedPoints.Count;
        if (perfProj.Length < n) { perfProj = new Vector2[Mathf.NextPowerOfTwo(n)]; perfBinItems = new int[perfProj.Length]; }
        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = protectedPoints[i];
            var q = new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v));
            perfProj[i] = q;
            mn = Vector2.Min(mn, q);
            mx = Vector2.Max(mx, q);
        }
        if (n > 0)
        {
            float extent = Mathf.Max(mx.x - mn.x, mx.y - mn.y);
            perfBinSize = Mathf.Max(4f, extent / 127f);
            perfBinsX = Mathf.Clamp(Mathf.FloorToInt((mx.x - mn.x) / perfBinSize) + 1, 1, 128);
            perfBinsY = Mathf.Clamp(Mathf.FloorToInt((mx.y - mn.y) / perfBinSize) + 1, 1, 128);
            perfBinMin = mn;
            int bins = perfBinsX * perfBinsY;
            if (perfBinStart.Length < bins + 1) perfBinStart = new int[bins + 1];
            System.Array.Clear(perfBinStart, 0, bins + 1);
            for (int i = 0; i < n; i++) perfBinStart[PerfBin(perfProj[i]) + 1]++;
            for (int b = 0; b < bins; b++) perfBinStart[b + 1] += perfBinStart[b];
            // counting sort (perfBinStart[b] = first slot of bin b; a cursor copy fills it)
            for (int i = 0; i < n; i++)
            {
                int b = PerfBin(perfProj[i]);
                perfBinItems[perfBinStart[b]++] = i;
            }
            for (int b = bins; b > 0; b--) perfBinStart[b] = perfBinStart[b - 1];
            perfBinStart[0] = 0;
        }

        foreach (var cell in cells.Values)
            foreach (var pc in cell.pieces)
            {
                Bounds b = pc.local;
                b.Expand(new Vector3(pathMargin * 2f, pathMarginVertical * 2f, pathMargin * 2f));
                Quaternion inv = Quaternion.Inverse(pc.rot);
                bool block = b.Contains(inv * (camPos - pc.pos));   // never swallow the camera
                if (!block && n > 0)
                {
                    Vector3 ld = inv * toCam;
                    Vector3 wc = pc.pos + pc.rot * b.center, e = b.extents;
                    Vector3 ax = pc.rot * new Vector3(e.x, 0f, 0f), ay = pc.rot * new Vector3(0f, e.y, 0f), az = pc.rot * new Vector3(0f, 0f, e.z);
                    float hu = Mathf.Abs(Vector3.Dot(ax, u)) + Mathf.Abs(Vector3.Dot(ay, u)) + Mathf.Abs(Vector3.Dot(az, u)) + 0.05f;
                    float hv = Mathf.Abs(Vector3.Dot(ax, v)) + Mathf.Abs(Vector3.Dot(ay, v)) + Mathf.Abs(Vector3.Dot(az, v)) + 0.05f;
                    float cu = Vector3.Dot(wc, u), cv = Vector3.Dot(wc, v);
                    int bx0 = Mathf.Clamp(Mathf.FloorToInt((cu - hu - perfBinMin.x) / perfBinSize), 0, perfBinsX - 1);
                    int bx1 = Mathf.Clamp(Mathf.FloorToInt((cu + hu - perfBinMin.x) / perfBinSize), 0, perfBinsX - 1);
                    int by0 = Mathf.Clamp(Mathf.FloorToInt((cv - hv - perfBinMin.y) / perfBinSize), 0, perfBinsY - 1);
                    int by1 = Mathf.Clamp(Mathf.FloorToInt((cv + hv - perfBinMin.y) / perfBinSize), 0, perfBinsY - 1);
                    bool outside = cu + hu < perfBinMin.x || cu - hu > perfBinMin.x + perfBinsX * perfBinSize ||
                                   cv + hv < perfBinMin.y || cv - hv > perfBinMin.y + perfBinsY * perfBinSize;
                    for (int by = by0; by <= by1 && !block && !outside; by++)
                        for (int bx = bx0; bx <= bx1 && !block; bx++)
                        {
                            int bin = by * perfBinsX + bx;
                            for (int k = perfBinStart[bin]; k < perfBinStart[bin + 1]; k++)
                            {
                                int i = perfBinItems[k];
                                Vector2 q = perfProj[i];
                                if (Mathf.Abs(q.x - cu) > hu || Mathf.Abs(q.y - cv) > hv) continue;
                                var ray = new Ray(inv * (protectedPoints[i] - pc.pos), ld);
                                if (b.IntersectRay(ray)) { block = true; break; }
                            }
                        }
                }
                pc.blocked = block;
            }
    }

    int PerfBin(Vector2 q)
    {
        int bx = Mathf.Clamp(Mathf.FloorToInt((q.x - perfBinMin.x) / perfBinSize), 0, perfBinsX - 1);
        int by = Mathf.Clamp(Mathf.FloorToInt((q.y - perfBinMin.y) / perfBinSize), 0, perfBinsY - 1);
        return by * perfBinsX + bx;
    }
}
