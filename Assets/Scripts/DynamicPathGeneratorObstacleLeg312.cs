using UnityEngine;

/// <summary>
/// OBSTACLE-LEG DESIGNS 3.12 (MainScene prop camera 3.12 - off unless obstacleDesigns312). On top of the 3.11 designs
/// every level brings ONE new standing obstacle and its own pillar silhouette, the "teach, then mix" pattern used by
/// level-based runners and platformers (Mario's 4-step: introduce a mechanic alone and safe, then combine it):
///   - the level's NEW design is the signature = the first station of each long obstacle leg (seen alone first),
///     then it joins the 3.11 mix at a modest weight;
///   - the pillar SILHOUETTE changes per level (straight, diamond, tapered twist, capped, spiral) so each level
///     looks different at a glance, but the blocked faces / hitboxes are exactly the 3.11 ones (same difficulty).
/// New designs (all standing, never more than two faces blocked, gaps = the 3.11 reaction floor):
///   SpikeRow  three spikes on ONE face over neighbouring cubes  - leave that face
///   Stair     a fence of pillars rising 1, 2, 3 ... blocks tall  - stay off that face until the top
///   Zigzag    a slalom alternating between two OPPOSITE faces    - ride one of the two side faces through
/// </summary>
public partial class DynamicPathGenerator
{
    [Header("Obstacle Leg Designs (3.12)")]
    [Tooltip("3.12: each level adds its own new obstacle (spike row / stair / zigzag) as the leg's signature and its own pillar silhouette.")]
    public bool obstacleDesigns312 = false;
    [Tooltip("3.12: weight of the level's new designs in the mix after the signature station.")]
    [Range(0, 6)] public int obstacleDesigns312Weight = 2;

    int pillarStyle312;   // bit 1 diamond, 2 tapered twist, 4 capped, 8 spiral (BuildPillarBody)
    int pillarMaxBlocks312 = -1;

    const int StyleDiamond = 1, StyleTaper = 2, StyleCap = 4, StyleSpiral = 8;

    struct Level312 { public DesignKind[] add; public int style; }

    // Per level (portals crossed; the level the player sees = this + 1). Level 1 (Start) has no obstacle legs. Every
    // level's FIRST design is its signature (seen alone first), the rest join its mix. The rotating designs are always ONE
    // arm (two opposite arms read as one bar through the rail - confusing): the spinner from level 3, the spinning slider
    // from 7, then the late levels mix them, spinning a little faster each level (spinDegPerSec312).
    static readonly Level312[] Table312 =
    {
        new Level312 { add = new DesignKind[0], style = 0 },                                                                                  //  1 Start
        new Level312 { add = new[] { DesignKind.SpikeRow }, style = 0 },                                                                      //  2 Crimson
        new Level312 { add = new[] { DesignKind.Spinner, DesignKind.Stair }, style = StyleDiamond },                                          //  3 Overgrown Ruins
        new Level312 { add = new[] { DesignKind.Zigzag, DesignKind.Spinner }, style = StyleTaper },                                           //  4 Jellyfish Grotto
        new Level312 { add = new[] { DesignKind.Spinner, DesignKind.Stair, DesignKind.SpikeRow }, style = StyleCap },                       //  5 Storybook Keep
        new Level312 { add = new[] { DesignKind.Zigzag, DesignKind.Spinner }, style = StyleSpiral },                    //  6 Blossom Vale
        new Level312 { add = new[] { DesignKind.SpinSlider, DesignKind.Stair, DesignKind.Spinner }, style = StyleDiamond | StyleCap },        //  7 Brick Meadow
        new Level312 { add = new[] { DesignKind.Spinner, DesignKind.SpikeRow, DesignKind.Zigzag }, style = StyleTaper | StyleCap },         //  8 Sketchbook
        new Level312 { add = new[] { DesignKind.SpinSlider, DesignKind.Spinner, DesignKind.Zigzag }, style = StyleSpiral | StyleCap },        //  9 Rogue Planet
        new Level312 { add = new[] { DesignKind.Spinner, DesignKind.SpinSlider, DesignKind.Stair, DesignKind.Zigzag, DesignKind.SpikeRow }, style = StyleDiamond | StyleTaper | StyleCap }, // 10 Spice Route
        new Level312 { add = new[] { DesignKind.Spinner, DesignKind.SpinSlider, DesignKind.Zigzag }, style = 0 },                            // 11 Tsukiyo
        new Level312 { add = new[] { DesignKind.Spinner, DesignKind.Stair, DesignKind.SpinSlider }, style = 0 },                           // 12 Green Valley
        new Level312 { add = new[] { DesignKind.Spinner, DesignKind.Zigzag, DesignKind.SpinSlider, DesignKind.SpikeRow }, style = 0 },     // 13 Apocalypse
        new Level312 { add = new[] { DesignKind.Spinner, DesignKind.SpinSlider, DesignKind.Zigzag, DesignKind.Stair }, style = 0 }, // 14 Neo Edo
    };

    static Level312 Row312(int level) => Table312[Mathf.Clamp(level, 0, Table312.Length - 1)];

    /// <summary>The 3.11 row with this level's new designs in front (signature) - only rows that have standing stations.</summary>
    DesignEntry[] Augment312(DesignEntry[] row, int level)
    {
        pillarStyle312 = 0;
        if (!obstacleDesigns312 || row == null) return row;
        Level312 L = Row312(level);
        pillarStyle312 = L.style;
        bool stands = false;
        foreach (DesignEntry e in row) if (!CanSlide(e.kind)) stands = true;
        if (!stands) return row;
        var list = new System.Collections.Generic.List<DesignEntry>(row.Length + L.add.Length + 4);
        foreach (DesignKind k in L.add) list.Add(new DesignEntry(k, Mathf.Max(1, obstacleDesigns312Weight)));
        list.AddRange(row);
        // The extra shapes, joining the mix level by level (never the signature: they go after the level's own).
        void Extra(DesignKind k, int from, int w)
        {
            if (level < from) return;
            foreach (DesignEntry e in list) if (e.kind == k) return;
            list.Add(new DesignEntry(k, w));
        }
        Extra(DesignKind.Corner, corner312From, 2);          // L shape
        Extra(DesignKind.CornerSlider, cornerSlider312From, 1); // L shape coming at you
        Extra(DesignKind.Dart, dart312From, 1);               // fast slider
        Extra(DesignKind.Wall3, wall312From, 1);              // only one face free
        Extra(DesignKind.Spinner, spinner312From, 1);         // one arm sweeping round the rail
        Extra(DesignKind.SpinSlider, spinSlider312From, 1);   // an arm sweeping round while it comes at you
        Extra(DesignKind.SpinCorner, spinCorner312From, 1);   // an L turning round the rail (the plain L stays, weight 2)
        return list.ToArray();
    }

    [Tooltip("3.12: levels (portals crossed) from which each extra shape joins the obstacle-leg mix.")]
    public int corner312From = 1, cornerSlider312From = 2, dart312From = 3, wall312From = 4;
    [Tooltip("3.12: levels (portals crossed) from which the rotating designs join the mix of every later level.")]
    public int spinner312From = 3, spinSlider312From = 7;
    [Tooltip("3.12: level from which the rotating L (SpinCorner, standing, turns at the combo speed) joins the mix. Weight 1 against the still L's 2, so only some L shapes turn.")]
    public int spinCorner312From = 5;
    [Tooltip("3.12: obstacle legs are long enough for this many more stations than the level's count.")]
    public int extraStations312 = 2;

    [Tooltip("3.12 levels 11+ (NeonCheckpoints): the clear run after the last obstacle of a runway is about one station gap (not the fixed tail seconds, which at those speeds left dozens of empty cubes).")]
    public bool tightRunwayTail312 = true;
    [Tooltip("Set at run time by NeonLevelsController while one of its levels (11-15) is the zone: tight runway tails, no red lane strips under the obstacles.")]
    [System.NonSerialized] public bool neonRunways;
    [Tooltip("3.12: tight runway tails (stations right to the end, one gap of clear run) also on the normal levels from this level index on (2 = level 3). The old fixed tail left a long empty stretch after the last obstacle on levels 3-8.")]
    public int tightRunway312FromLevel = 2;
    bool TightRunways312At(int serial) => obstacleDesigns312 && tightRunwayTail312 && !obstacleTestMode
        && (neonRunways || RealLevelOf312(serial) + RealLevelShift >= tightRunway312FromLevel);   // real level (start-level A/B)
    [Tooltip("(unused: the levels come from NeonLevelsController.neonRunways)")]
    public int tightRunwayTailFromLevel = 10;

    /// <summary>Tail seconds of a runway at this serial: one station gap on the neon levels, else the given default.</summary>
    float RunwayTail312(int serial, float fallback)
    {
        if (!TightRunways312At(serial)) return ChainTail315(serial, fallback);
        float half = TB ? difficultyProfile.MinLegSeconds(2, serial, false) : 0.5f;
        // about one station gap of clear run after the last station (3.15: longer before a chained leg, for the camera's turn)
        return ChainTail315(serial, Mathf.Max(obstacleLegGlideOutSeconds, half * 0.55f));
    }
    [Tooltip("3.12 fast slider: its speed as a share of the runner's (closing speed = 1 + this).")]
    public float dartApproach312 = 1f;
    [Tooltip("3.12: blocked-face lane strip starts this many cubes before a standing station.")]
    public float laneLead312 = 2.5f;
    public Color laneColor312 = new Color(1f, 0.32f, 0.26f, 1f);

    static Mesh laneMesh312;
    Material laneMat312;

    // A thin coloured strip along each blocked face from cube `from` to `to`, slightly wider than the face, so its lip
    // shows as a coloured edge even when the face itself is turned away from the (orthographic) camera.
    void Lane312(System.Collections.Generic.List<GameObject> cubes, int faces, float from, float to)
    {
        int n = cubes.Count;
        int a = Mathf.Clamp(Mathf.RoundToInt(from), 0, n - 1), b = Mathf.Clamp(Mathf.RoundToInt(to), 0, n - 1);
        if (b < a || cubes[a] == null || cubes[b] == null) return;
        int mid = (a + b) / 2;
        if (cubes[mid] == null) return;
        if (laneMesh312 == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            laneMesh312 = tmp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(tmp);
        }
        if (laneMat312 == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            laneMat312 = new Material(sh) { name = "ObstacleLane312" };
            laneMat312.color = laneColor312;
            if (laneMat312.HasProperty("_BaseColor")) laneMat312.SetColor("_BaseColor", laneColor312);
        }
        Transform A = cubes[a].transform, B = cubes[b].transform, M = cubes[mid].transform;
        float len = Vector3.Distance(A.position, B.position) + cubeSize;
        float t = cubeSize * 0.05f;
        for (int s = 0; s < 4; s++)
        {
            if ((faces & (1 << s)) == 0) continue;
            Vector3 nrm = FaceNormal(M, s);
            var go = new GameObject("ObstacleLane312");
            go.transform.position = (A.position + B.position) * 0.5f + nrm * (cubeSize * 0.5f + t * 0.5f);
            go.transform.rotation = Quaternion.LookRotation(M.forward, nrm);
            go.transform.SetParent(M, true);
            Vector3 ls = M.lossyScale;
            go.transform.localScale = new Vector3(cubeSize * 1.08f / Mathf.Max(1e-4f, ls.x), t / Mathf.Max(1e-4f, ls.y), len / Mathf.Max(1e-4f, ls.z));
            go.AddComponent<MeshFilter>().sharedMesh = laneMesh312;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = laneMat312;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            // drawn with the track: only once it is revealed up to the lane's far end, gone with the leg behind the runner
            // (it used to show the moment the leg was laid - red plates hanging in the air ahead of the reveal and behind it)
            if (obstacleShading == null) obstacleShading = GetComponent<PathDepthShading>();
            go.AddComponent<ObstacleLaneFade>().Init(obstacleShading, cubes[a], cubes[b], cubes[mid]);
        }
    }

    // Lays a 3.12 standing station. Returns false for kinds it does not handle.
    bool PlaceStanding312(System.Collections.Generic.List<GameObject> cubes, DesignKind kind, int faces, int face, float meet, float span)
    {
        int n = cubes.Count;
        switch (kind)
        {
            case DesignKind.SpikeRow:
                for (int k = -1; k <= 1; k++) Pole312(cubes, n, Mathf.RoundToInt(meet + k), face, true, -1);
                return true;
            case DesignKind.Stair:
            {
                int count = Mathf.RoundToInt(span * 2f / FenceSpacing) + 1;
                for (int k = 0; k < count; k++)
                    Pole312(cubes, n, Mathf.RoundToInt(meet - span + k * FenceSpacing), face, false, k + 1);
                return true;
            }
            case DesignKind.Zigzag:
            {
                float step = FenceSpacing * 0.5f;
                int count = Mathf.RoundToInt(span * 2f / step) + 1;
                for (int k = 0; k < count; k++)
                    Pole312(cubes, n, Mathf.RoundToInt(meet - span + k * step), (k & 1) == 0 ? face : (face + 2) % 4, false, -1);
                return true;
            }
        }
        return false;
    }

    /// <summary>PlaceStanding312 with the Ocean Drive palms on (these designs are never an L).</summary>
    bool PlaceStandingPalms312(System.Collections.Generic.List<GameObject> cubes, DesignKind kind, int faces, int face, float meet, float span)
    {
        palmStanding312 = true;
        bool done = PlaceStanding312(cubes, kind, faces, face, meet, span);
        palmStanding312 = false;
        return done;
    }

    void Pole312(System.Collections.Generic.List<GameObject> cubes, int n, int ci, int face, bool spike, int blocks)
    {
        ci = Mathf.Clamp(ci, 0, n - 1);
        if (cubes[ci] == null) return;
        pillarMaxBlocks312 = blocks;
        PlacePole(cubes[ci].transform, face, spike);
        pillarMaxBlocks312 = -1;
    }

    // Applies the level's silhouette to a pillar block (k = its index in the stack). Returns the size multiplier.
    float StyleBlock312(Transform block, int k, float s)
    {
        if (pillarStyle312 == 0) return 1f;
        float yaw = 0f, scale = 1f;
        if ((pillarStyle312 & StyleDiamond) != 0 && (k & 1) == 0) yaw += 45f;
        if ((pillarStyle312 & StyleSpiral) != 0) yaw += 30f * k;
        if ((pillarStyle312 & StyleTaper) != 0) { scale = Mathf.Max(0.55f, 1f - 0.14f * k); yaw += 18f * k; }
        block.localRotation = Quaternion.Euler(0f, yaw, 0f);
        block.localScale = Vector3.one * s * scale;
        return scale;
    }

    // Capped silhouette: a small spike on top of the stack (inside the pillar's own footprint).
    void Cap312(Transform go, float top, float s)
    {
        if ((pillarStyle312 & StyleCap) == 0) return;
        var cap = new GameObject("PillarCap") { layer = go.gameObject.layer };
        cap.transform.SetParent(go, false);
        cap.transform.localPosition = new Vector3(0f, top, 0f);
        cap.transform.localScale = Vector3.one * (s / Mathf.Max(0.01f, obstacleLegTriangleSize.x * cubeSize)) * 0.9f;
        cap.AddComponent<MeshFilter>().sharedMesh = GetObstacleLegTriangleMesh();
        var mr = cap.AddComponent<MeshRenderer>();
        mr.sharedMaterial = obstacleLegTriangleMaterial != null ? obstacleLegTriangleMaterial : obstaclePyramidMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------------ themed obstacles + rotating designs (3.12)

    [Header("Themed Obstacles (3.12)")]
    [Tooltip("3.12: from level 3 on each level stands its own obstacle (ruin column, coral tower, turret, tulip, voxel tree, pencil, rocket, minaret, lanterns, cairn, spellbooks, pagoda - ObstacleThemes312) instead of the shared totem. Same footprint and kill reach.")]
    public bool obstacleThemes312 = true;
    [Tooltip("Testing: -1 = the level's own theme, otherwise this ObstacleTheme312 everywhere.")]
    public int obstacleThemeOverride312 = -1;
    [Tooltip("3.12 rotating designs: degrees per second they sweep round the rail (clockwise seen from behind the runner), at the first level that has them and at the last level.")]
    public Vector2 spinDegPerSec312 = new Vector2(45f, 72f);
    [Tooltip("3.12: the spinning slider turns at this share of the spinner's speed (it also moves, so it is harder to read).")]
    [Range(0.4f, 1f)] public float spinComboScale312 = 0.82f;
    [Tooltip("3.12: the spinning slider comes at the runner at this share of the level's slider speed.")]
    [Range(0.3f, 1f)] public float spinSliderApproach312 = 0.8f;
    [Tooltip("3.12: extra seconds of gap before a rotating design (its blocked face settles late).")]
    [Range(0f, 1f)] public float spinExtraGap312 = 0.25f;

    ObstacleTheme312 theme312;   // the theme of the obstacle leg being laid (BuildPillarBody)
    bool sliderBody312;          // BuildSlider is building a moving obstacle's pillars
    bool palmStanding312;        // Ocean Drive: laying a STANDING design that is not an L - its pillars are palms
    int palmSerial312;           // which palm design / angle comes next
    CheckpointSet themeSet312;

    // Portals crossed when leg `serial` is laid, ignoring obstacleDesignLevelOverride (DesignLevelOf without the test hook).
    int RealLevelOf312(int serial)
    {
        if (EndlessDesigns) return 0;   // ThemeAt312 uses endlessLevel itself
        int level = 0, end = CheckpointLeg(1);
        for (int k = 1; k < 64 && serial >= end; k++) { level = k; end = CheckpointLeg(k + 1); }
        return level;
    }

    static bool IsSpin312(DesignKind k) => k == DesignKind.Spinner || k == DesignKind.Turnstile || k == DesignKind.SpinSlider || k == DesignKind.SpinCorner;

    /// <summary>The obstacle theme of the level this many portals in (the endless run keeps its own level's theme).</summary>
    ObstacleTheme312 ThemeAt312(int level)
    {
        if (!obstacleDesigns312 || !obstacleThemes312) return ObstacleTheme312.Totem;
        if (obstacleThemeOverride312 >= 0) return (ObstacleTheme312)Mathf.Clamp(obstacleThemeOverride312, 0, (int)ObstacleTheme312.Tram);
        if (themeSet312 == null)
        {
            var rc = FindAnyObjectByType<CheckpointRunController>();
            if (rc != null) themeSet312 = StartLevelAB.Map(rc.checkpoints);   // start-level A/B group B: the shifted copy
            if (themeSet312 == null) return ObstacleTheme312.Totem;
        }
        CheckpointProfile p = endlessLevel > 0 ? themeSet312.Get(endlessLevel) : themeSet312.ForPortal(level);
        return p != null ? ObstacleThemes312.ForName(p.displayName) : ObstacleTheme312.Totem;
    }

    /// <summary>Degrees per cube of runner progress a rotating design turns on this leg (clockwise).</summary>
    float SpinDegPerCube312(DesignKind k, int level, float cps)
    {
        float first = Mathf.Max(1f, spinner312From - 1f);   // the level the spinner is introduced
        float t = Mathf.Clamp01((level - first) / Mathf.Max(1f, Table312.Length - 1 - first));
        float deg = Mathf.Lerp(spinDegPerSec312.x, spinDegPerSec312.y, t);
        if (k != DesignKind.Spinner) deg *= spinComboScale312;
        return deg / Mathf.Max(0.5f, cps);
    }

    /// <summary>Builds the level's themed pillar under go (BuildPillarBody). False = not themed: build the totem.</summary>
    bool ThemedBody312(Transform go, out float halfThickness)
    {
        halfThickness = 0f;
        if (theme312 == ObstacleTheme312.Totem) return false;
        // Apocalypse: the MOVING obstacles are the tram coming down the rails, the standing ones the red tree.
        // Cyber City: the moving ones are a hover truck, the standing ones the neon bollard.
        // Atlantis: the moving ones are a red submarine, the standing ones a chain of sea mines.
        ObstacleTheme312 bodyTheme = theme312;
        if (sliderBody312 && theme312 == ObstacleTheme312.OvergrownTree) bodyTheme = ObstacleTheme312.Tram;
        else if (sliderBody312 && theme312 == ObstacleTheme312.NeonBollard) bodyTheme = ObstacleTheme312.HoverTruck;
        else if (sliderBody312 && theme312 == ObstacleTheme312.SeaMines) bodyTheme = ObstacleTheme312.Submarine;   // Atlantis
        else if (sliderBody312 && theme312 == ObstacleTheme312.LifeguardTower) bodyTheme = ObstacleTheme312.CruiserCar;   // Ocean Drive
        else if (sliderBody312 && theme312 == ObstacleTheme312.WaterTank) bodyTheme = ObstacleTheme312.LTrainCar;   // Chicago (3.15)
        else if (sliderBody312 && theme312 == ObstacleTheme312.TyreStack) bodyTheme = ObstacleTheme312.F1Car;      // Las Vegas (3.15)
        else if (sliderBody312 && theme312 == ObstacleTheme312.ConeTower) bodyTheme = ObstacleTheme312.DriftCoupe; // Smoke Show (3.15)
        else if (sliderBody312 && theme312 == ObstacleTheme312.BrickTower) bodyTheme = ObstacleTheme312.ToyCar;    // Toy Kingdom (3.15)
        else if (sliderBody312 && theme312 == ObstacleTheme312.BlockStack) bodyTheme = ObstacleTheme312.BlockSlider; // Block Rain (3.15)
        // Ocean Drive: the standing obstacles (not the L, not the moving / spinning ones) are palms - a design and an
        // angle of their own each, swaying in the wind.
        bool palm = !sliderBody312 && palmStanding312 && bodyTheme == ObstacleTheme312.LifeguardTower;
        int pick = palmSerial312++;
        Mesh mesh = palm ? ObstacleThemes312.Palm(pick) : ObstacleThemes312.Body(bodyTheme);
        Material mat = ObstacleThemes312.Material;
        if (mesh == null || mat == null) return false;
        var body = new GameObject("ThemeBody") { layer = go.gameObject.layer };
        body.transform.SetParent(go, false);
        // The stair rises 1, 2, 3 ... totem blocks: the themed pillar grows to the same share of its height.
        float hs = pillarMaxBlocks312 > 0 ? Mathf.Clamp(pillarMaxBlocks312 / 4f, 0.25f, 1f) : 1f;
        float s = cubeSize * obstacleLegPillarBlockSize;
        body.transform.localScale = new Vector3(s, s * hs, s);
        if (palm)
        {
            // a short stair palm keeps its proportions a little (not a squashed pancake)
            float ws = Mathf.Max(hs, 0.7f);
            body.transform.localScale = new Vector3(s * ws, s * hs, s * ws);
            body.transform.localRotation = Quaternion.Euler(0f, (pick * 137.5f + 23f) % 360f, 0f);
        }
        body.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = body.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        halfThickness = obstacleLegPillarBlockSize * 0.5f;   // the totem's: same kill reach, same gaps
        return true;
    }

    /// <summary>A rotating design's moving part (under the hazard root): the arm(s) turn about the rail, a thin rotor band
    /// with clockwise chevrons marks the cube it turns round.</summary>
    Transform BuildSpin312(Transform root)
    {
        var spin = new GameObject("Spin") { layer = obstacleLayer };
        spin.transform.SetParent(root, false);
        var band = new GameObject("RotorBand") { layer = obstacleLayer };
        band.transform.SetParent(root, false);
        band.transform.localScale = Vector3.one * cubeSize;
        band.AddComponent<MeshFilter>().sharedMesh = ObstacleThemes312.RotorBand(new Color(1f, 0.86f, 0.42f, 1f));
        var mr = band.AddComponent<MeshRenderer>();
        mr.sharedMaterial = ObstacleThemes312.Material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return spin.transform;
    }
}
