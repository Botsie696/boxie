using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CurveLevel
{
    public enum BendDir { Right, Left, Up, Down }

    /// <summary>The square beam's four faces, in the beam's own frame (x = right, y = up, z = forward).</summary>
    public static class Faces
    {
        public const int Top = 0, Right = 1, Bottom = 2, Left = 3;
        public static int Wrap(int f) => ((f % 4) + 4) % 4;

        public static Vector3 Normal(int f)
        {
            switch (Wrap(f)) { case Top: return Vector3.up; case Right: return Vector3.right; case Bottom: return Vector3.down; default: return Vector3.left; }
        }

        /// <summary>Runs across the face, clockwise round the beam seen from behind (so meshes wind outward).</summary>
        public static Vector3 Across(int f)
        {
            switch (Wrap(f)) { case Top: return Vector3.right; case Right: return Vector3.down; case Bottom: return Vector3.left; default: return Vector3.up; }
        }

        /// <summary>The face on the INSIDE of a bend: the only one that carries the runner round it.</summary>
        public static int Inner(BendDir d)
        {
            switch (d) { case BendDir.Right: return Right; case BendDir.Left: return Left; case BendDir.Up: return Top; default: return Bottom; }
        }
    }

    /// <summary>A straight, or a 90 degree bend of radius <see cref="radius"/> (centre line), of the one continuous beam.</summary>
    public sealed class Piece
    {
        public int index, leg;
        public bool isBend;
        public float s0, length;
        public Vector3 p0;
        public Quaternion q0;
        public BendDir dir;
        public float radius;
        public Vector3 axis, centre;
        public int inner = -1;
        public Vector3 trend;
        public GameObject view;
        public Mesh mesh;
        public float S1 => s0 + length;

        public void SetupBend(BendDir d, float r)
        {
            isBend = true;
            dir = d;
            radius = r;
            inner = Faces.Inner(d);
            Vector3 local = Faces.Normal(inner);
            centre = p0 + q0 * local * r;
            axis = q0 * Vector3.Cross(Vector3.forward, local);
            length = r * Mathf.PI * 0.5f;
        }

        public void Eval(float s, out Vector3 pos, out Quaternion rot)
        {
            float d = s - s0;
            if (!isBend) { rot = q0; pos = p0 + q0 * Vector3.forward * d; return; }
            d = Mathf.Clamp(d, 0f, length);
            Quaternion r = Quaternion.AngleAxis(d / radius * Mathf.Rad2Deg, axis);
            rot = r * q0;
            pos = centre + r * (p0 - centre);
        }
    }

    /// <summary>A leg = a straight and the bend at its end. Score counts cleared legs.</summary>
    public sealed class Leg
    {
        public int serial;
        public Piece straight, bend;
        public int Inner => bend.inner;
        public bool hazards, gates, coins, cleared;
        public bool finale;                            // a leg of the rescue finale (the spiral lap): no rules, no score
        public int detourFace = -1;                    // quest: the risky face carrying this leg's letter / diamond / coin run
        public float detourEndS;                       // ... and where its last item is (the greedy test bot rolls back after it)
        public int rolls;                              // rolls needed from the last leg's arrow face to this one's (0, 1, 2)
        public float speed;                            // u/s this leg is run at (CurveDifficulty.SpeedForLeg)
        public float firstHazardS = float.MaxValue;    // where the first obstacle on a wrong face starts
        // quest obstacle legs: a station of barriers in the MIDDLE of the straight (the arrow face blocked, maybe one more)
        public float stationS0 = -1f, stationS1 = -1f;
        public int stationMask;                        // bit f = face f blocked at the station
        public int stationOpen = -1;                   // the face to ride past it (hold = the face landed on, dodge = a visible neighbour)
    }

    public sealed class Hazard
    {
        public float s0, s1;
        public int face;
        public bool blade;
        public bool station;            // a mid-leg barrier (quest obstacle legs)
        public GameObject view;
        public Mesh mesh;
        public GameObject shadowView;   // the dark footprint on the beam under it
        public Mesh shadowMesh;
    }

    public enum PickupKind { Letter, Diamond }

    /// <summary>Rescue quest: a letter of the run's word or a diamond, on a risky face (see CurveTrack.Detour).</summary>
    public sealed class Pickup
    {
        public float s;
        public int face;
        public PickupKind kind;
        public char letter;
        public int index;                // letter: its place in the word
        public Transform view, spinner;
        public bool taken;
        public float takenTime, spin;
        public Vector3 basePos, normal, forward, surface;
        public Transform ring;
    }

    public sealed class Coin
    {
        public float s;
        public int face;
        public Transform view;
        public bool taken;
        public float takenTime, spin;
        public Vector3 basePos, normal, forward;
    }

    /// <summary>
    /// Curve level: lays the endless track as ONE beam - straights joined by smooth 90 degree bends (left / right / up /
    /// down) - ahead of the runner and clears it behind. Every leg gets one arrow on the face that rides round its bend;
    /// some legs get curved obstacles on the other faces and some get coins. The run keeps an overall direction (the
    /// "trend", up the screen); every so often the trend turns 90 degrees and the camera swings round with it.
    /// </summary>
    [DisallowMultipleComponent]
    public class CurveTrack : MonoBehaviour
    {
        [Header("Beam")]
        public float halfWidth = 0.5f;
        [Tooltip("Bend radius at the centre line (units). The inside face runs at radius - halfWidth.")]
        public Vector2 bendRadius = new Vector2(1.9f, 3.1f);
        public float bendStepDegrees = 5f;
        public float startStraight = 24f;
        [Tooltip("Quest: the first leg lasts this many seconds at the start speed (room to settle in before the first bend).")]
        public float questFirstSeconds = 2.8f;
        [Tooltip("Quest: legs mix short / normal / long (shares; short never under the fairness floor). x = share, y..z = length scale.")]
        public Vector3 questShortLegs = new Vector3(0.3f, 0.6f, 0.8f);
        public Vector3 questLongLegs = new Vector3(0.2f, 1.3f, 1.6f);

        /// <summary>The first straight (units): long in the quest, the endless track's own otherwise.</summary>
        float FirstStraight => finiteLegs > 0 ? Mathf.Max(startStraight, questFirstSeconds * difficulty.StartSpeed) : startStraight;

        /// <summary>Quest only: a leg's length scale - some short, some long (drawn from the track's own random).</summary>
        float LegMix(int serial)
        {
            if (finiteLegs <= 0 || serial <= 0) return 1f;
            float r = Rand01();
            if (serial <= 2) return Rand(1.1f, 1.35f);                                    // the first bends come calmly
            if (r < questShortLegs.x) return Rand(questShortLegs.y, questShortLegs.z);
            if (r < questShortLegs.x + questLongLegs.x) return Rand(questLongLegs.y, questLongLegs.z);
            return Rand(0.9f, 1.15f);
        }
        [Tooltip("Quest: the longest leg (straight + bend, units) so a leg and the next corner fit a portrait screen. The fairness floor (T_human) still wins.")]
        public float questMaxLeg = 15f;

        [Header("Quest obstacle legs (mid-leg stations)")]
        [Tooltip("From this leg on some quest legs carry a station of barriers in the MIDDLE of the straight: the arrow face (and sometimes one more) is blocked, so the runner holds its roll on the face it landed on, or dodges to a free side, and rolls onto the arrow face after it. Timed with the same T_human budgets as the corners.")]
        public int stationFirstLeg = 5;
        [Range(0f, 1f)] public float stationChance = 0.2f;
        [Tooltip("Right after an obstacle leg the next is one too this often (they come in short runs, like the main game's obstacle legs).")]
        [Range(0f, 1f)] public float stationRunChance = 0.55f;
        public float stationLength = 1.3f;
        [Tooltip("Of the stations, this share blocks a second face too.")]
        [Range(0f, 1f)] public float stationDoubleChance = 0.45f;

        [Tooltip("Absolute shortest straight (units); the time floor below is usually longer.")]
        public float minStraight = 4f;
        [Range(0.3f, 1f)] public float verticalLegScale = 0.75f;
        [Tooltip("Legs that run against the overall direction (down the screen) last at most this long (s) - but never under the time floor.")]
        public float againstTrendSeconds = 0.9f;

        [Header("Speed + fairness (3.16 difficulty, ported)")]
        [Tooltip("Speed per leg, leg seconds, the human time budget for the rolls a leg needs, the pre-bend tap buffer and the late-roll rescue. Mode is set by CurveGame.")]
        public CurveDifficulty difficulty = new CurveDifficulty();
        [Tooltip("Fins start this far before their bend (units).")]
        public float finLead = 1.1f;
        [Tooltip("Room kept between the latest roll and the first obstacle (units): the runner's half length plus a little.")]
        public float hazardPad = 0.4f;
        [Tooltip("The track stays within this height of where it started.")]
        public float heightRange = 14f;
        [Tooltip("No part of the track comes closer than this to an older part.")]
        public float clearance = 2.6f;
        public Vector2Int trendTurnLegs = new Vector2Int(14, 26);

        [Header("Turn bias (3.16 DynamicPathGenerator.UpdateTurnBias, ported)")]
        [Tooltip("After the opening stretch the turn odds left:right:up:down (relative to the runner) are re-rolled every this many legs, so the path keeps changing character: a stretch that keeps peeling one way (loops), one that climbs and dives, an even one. The camera swings round with it. 0 = the old diagonal zig-zag all the way.")]
        public int biasLegs = 20;
        [Tooltip("Quest runs (40 legs): a shorter stretch, so a run sees several characters.")]
        public int questBiasLegs = 7;
        [Range(0f, 1f)] public float standoutChance = 0.34f;
        [Range(2, 6)] public int standoutWeight = 4;
        public Vector2Int rolledWeight = new Vector2Int(1, 2);
        [Tooltip("Never more than this many turns the same way in a row (3 = a three-quarter loop), so the camera never spins round and round.")]
        public int maxSameWay = 3;
        [Tooltip("A turn that would swing the camera again this soon (legs) after the last swing is this much less likely: the camera settles between swings.")]
        public int swingRestLegs = 2;
        [Range(0f, 1f)] public float swingRestWeight = 0.3f;

        [Header("Turn weights (the opening stretch: the diagonal zig-zag)")]
        public float alongTrendWeight = 6f;
        public float againstTrendWeight = 1.2f;
        public float upWeight = 1.2f;
        public float downWeight = 1.2f;

        [Header("What legs carry")]
        public int firstObstacleLeg = 4;
        [Range(0f, 1f)] public float obstacleChance = 0.4f;
        [Tooltip("Of the obstacle legs, this share also gets crescent blades on the straight before the bend.")]
        [Range(0f, 1f)] public float gateChance = 0.55f;
        [Tooltip("Obstacle legs get more common from firstObstacleLeg to this leg (x1.5 by then).")]
        public int obstacleRampLegs = 80;
        [Range(0f, 1f)] public float coinChance = 0.6f;
        public Vector2Int coinsPerLeg = new Vector2Int(3, 6);
        public float coinSpacing = 1.4f;
        [Tooltip("The arrow starts this far before the bend (units) and runs to the bend's end.")]
        public float arrowLead = 7f;
        public float arrowWidth = 0.74f;

        [Header("Rescue quest (a finite run)")]
        [Tooltip("0 = endless (the prototype / stress test). Otherwise the run is this many legs, then the finale: the cage on a long straight and a spiral lap winding in to the goal.")]
        public int finiteLegs = 0;
        [Tooltip("Quest: the word's letters, diamonds and some coin runs sit on RISKY faces (not the arrow face), in a fair window: the leg is lengthened so a human can roll over, pick it up and roll back before the fins / the bend.")]
        public bool questPickups = false;
        public int diamondsPerRun = 3;
        [Range(0f, 1f)] public float questCoinChance = 0.5f;
        [Tooltip("Of the quest's coin legs, this share puts the coins on a risky face; the rest are a short safe run round the bend.")]
        [Range(0f, 1f)] public float riskyCoinShare = 0.55f;
        public Vector2Int questCoinsPerLeg = new Vector2Int(2, 4);
        [Tooltip("A detour roll ONTO the risky face is planned with this share of T_human (the player sees it coming); the roll back always gets the full T_human.")]
        [Range(0.3f, 1f)] public float detourArriveShare = 0.6f;

        [Header("Finale (cage + spiral lap)")]
        [Tooltip("Vertex-to-vertex arm lengths of the inward square spiral: x = the entry arm (cage on it) and the arms parallel to it, y = the arms across.")]
        public Vector2 spiralArms = new Vector2(17f, 12.5f);
        [Tooltip("Gap between neighbouring spiral arms (centre lines) - more than clearance.")]
        public float spiralGap = 3.6f;
        public float spiralRadius = 2f;
        public int spiralBends = 3;   // a short victory lap: the ending is a sprint, not a tour
        [Tooltip("The cage stands this far along the entry arm.")]
        public float cageAt = 7f;
        [Tooltip("The finale is run at this share of the last leg's speed (before slow motion).")]
        public float finaleSpeedScale = 1f;
        public int lapCoins = 16;
        public Material carpetMaterial;

        [Header("Window")]
        public float aheadDistance = 110f;
        public float behindDistance = 24f;

        [Header("Looks (set by the scene builder)")]
        public Material beamMaterial;
        public Material arrowMaterial;
        public Material hazardMaterial;
        [Tooltip("Soft dark footprint under each obstacle on the beam (CurveLevel/Shadow).")]
        public Material shadowMaterial;
        [Tooltip("Obstacle body (sRGB; converted to linear for the vertex colours). Electric cyan: the opposite hue to the crimson beam, brighter than the navy sky, never confused with gold coins, white arrows or the pink trail.")]
        public Color hazardBody = new Color(0.06f, 0.62f, 0.84f, 1f);
        [Tooltip("Spike tips stand this far off the face (the beam is 1 wide): past its outline, so they read from any side.")]
        public float spikeHeight = 0.62f;
        public Mesh coinMesh;
        public Material[] coinMaterials;
        public float coinSize = 0.62f;
        public float coinLift = 0.5f;
        [Tooltip("Coins show up this far ahead of the runner (about where the track shader has faded the beam in).")]
        public float coinShowAhead = 48f;

        public readonly List<Piece> pieces = new List<Piece>();
        public readonly List<Leg> legs = new List<Leg>();
        public readonly List<Hazard> hazards = new List<Hazard>();
        public readonly List<Coin> coins = new List<Coin>();
        public readonly List<Pickup> pickups = new List<Pickup>();

        // ---- quest state (finite runs)
        public string Word { get; private set; } = "";
        public bool FinaleLaid { get; private set; }
        /// <summary>Track distance where the finale (the cage's entry arm) starts, the cage, and the goal at the spiral's centre.</summary>
        public float FinaleS0 { get; private set; } = float.MaxValue;
        public float CageS { get; private set; } = float.MaxValue;
        public float TrackEndS { get; private set; } = float.MaxValue;
        /// <summary>The face pointing at the sky through the finale (the lap is run on it).</summary>
        public int FinaleFace { get; private set; }
        public Vector3 SpiralCentre { get; private set; }
        public float SpiralExtent { get; private set; }
        public Transform FinaleRoot { get; private set; }
        public Action FinaleReady;

        enum DetourKind { None, Letter, Diamond, Coins }
        struct Planned { public DetourKind kind; public int index; }
        readonly Dictionary<int, Planned> questPlan = new Dictionary<int, Planned>();
        readonly List<GameObject> extras = new List<GameObject>();
        readonly List<Mesh> extraMeshes = new List<Mesh>();

        sealed class Strip { public float s1; public GameObject view; public Mesh mesh; }
        readonly List<Strip> strips = new List<Strip>();

        struct Sample { public int piece; public Vector3 p; }
        readonly Dictionary<Vector3Int, List<Sample>> grid = new Dictionary<Vector3Int, List<Sample>>();
        readonly Dictionary<int, List<Vector3Int>> pieceCells = new Dictionary<int, List<Vector3Int>>();
        const float Cell = 3f;

        System.Random rng = new System.Random(1);
        Vector3 endPos;
        Quaternion endRot = Quaternion.identity;
        float endS;
        int pieceSerial, legSerial, legsToTrendTurn, lastInner;
        Vector3 trend;
        bool headingAgainst;
        float baseY;
        int biasBlock = -1, wLeft, wRight, wUp, wDown, sameWay, lastTurnSign, legsSinceSwing = 99;
        Vector3 lastFlat = Vector3.forward;
        // the path's shape so far (probe report)
        int shapeL, shapeR, shapeUp, shapeDown, shapeFlips, shapeZig, shapeZigMax, shapeRunMax;
        public string PathShape => $"turns L {shapeL} / R {shapeR}, up {shapeUp}, down {shapeDown}, camera swings {shapeFlips}, longest L-R-L-R zig-zag {shapeZigMax}, longest same-way run {shapeRunMax}";

        Quaternion coinTurn = Quaternion.identity;
        Vector3 coinCentre;
        float coinScale = 1f;
        readonly Stack<Transform> coinPool = new Stack<Transform>();
        Transform coinRoot;

        static readonly Comparison<Hazard> ByStart = (a, b) => a.s0.CompareTo(b.s0);

        public float EndS => endS;
        /// <summary>Turns the coin mesh's thin axis onto +z (its face looks along the track).</summary>
        public Quaternion CoinTurn => coinTurn;
        public int LegsLaid => legSerial;

        // ------------------------------------------------------------------ queries

        public Piece PieceAt(float s)
        {
            if (pieces.Count == 0) return null;
            int lo = 0, hi = pieces.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (pieces[mid].s0 <= s) lo = mid; else hi = mid - 1;
            }
            return pieces[lo];
        }

        public void Eval(float s, out Vector3 pos, out Quaternion rot)
        {
            Piece p = PieceAt(s);
            if (p == null) { pos = Vector3.zero; rot = Quaternion.identity; return; }
            if (p.isBend && s > p.S1)
            {
                // past the last laid piece: carry straight on along its end frame
                p.Eval(p.S1, out pos, out rot);
                pos += rot * Vector3.forward * (s - p.S1);
                return;
            }
            p.Eval(s, out pos, out rot);
        }

        public Leg LegOf(Piece p)
        {
            if (p == null || legs.Count == 0) return null;
            int i = p.leg - legs[0].serial;
            return i >= 0 && i < legs.Count ? legs[i] : null;
        }

        public Leg LegAt(float s) => LegOf(PieceAt(s));

        public Vector3 TrendAt(float s)
        {
            Piece p = PieceAt(s);
            return p != null ? p.trend : new Vector3(1f, 0f, 1f).normalized;
        }

        // ------------------------------------------------------------------ lifecycle

        void Awake()
        {
            if (coinMesh != null)
            {
                Bounds b = coinMesh.bounds;
                Vector3 sz = b.size;
                Vector3 thin = (sz.x <= sz.y && sz.x <= sz.z) ? Vector3.right : (sz.y <= sz.z ? Vector3.up : Vector3.forward);
                coinTurn = Quaternion.FromToRotation(thin, Vector3.forward);
                coinScale = coinSize / Mathf.Max(0.0001f, Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)));
                coinCentre = b.center;
            }
            coinRoot = new GameObject("Coins").transform;
            coinRoot.SetParent(transform, false);
        }

        public void ResetTrack(int seed)
        {
            ClearAll();
            rng = new System.Random(seed);
            endPos = Vector3.zero;
            endRot = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            endS = 0f;
            pieceSerial = 0;
            legSerial = 0;
            trend = new Vector3(1f, 0f, 1f).normalized;
            legsToTrendTurn = RandInt(trendTurnLegs.x, trendTurnLegs.y + 1);
            headingAgainst = false;
            biasBlock = -1; sameWay = 0; lastTurnSign = 0; lastFlat = Vector3.forward; legsSinceSwing = 99;
            shapeL = shapeR = shapeUp = shapeDown = shapeFlips = shapeZig = shapeZigMax = shapeRunMax = 0;
            lastStation = -10;
            baseY = 0f;
            lastInner = Faces.Top;   // the runner starts on the top face
            FinaleLaid = false;
            FinaleS0 = CageS = TrackEndS = float.MaxValue;
            Word = "";
            questPlan.Clear();
            if (finiteLegs > 0 && questPickups) PlanQuest();
            Tick(0f, 0f);
        }

        /// <summary>Lays track up to aheadDistance past the runner, clears it behind, animates the coins.</summary>
        public void Tick(float runnerS, float dt)
        {
            int guard = 0;
            while (endS < runnerS + aheadDistance && guard++ < 8)
            {
                if (finiteLegs > 0 && legSerial >= finiteLegs)
                {
                    if (!FinaleLaid) LayFinale();
                    break;
                }
                AddLeg();
            }
            // the finale lap stays whole (the camera frames the full spiral)
            float cut = runnerS - behindDistance;
            if (FinaleLaid) cut = Mathf.Min(cut, FinaleS0 - 30f);
            Cull(cut);
            AnimateCoins(runnerS, dt);
            AnimatePickups(runnerS, dt);
        }

        void ClearAll()
        {
            foreach (Piece p in pieces) DestroyView(p.view, p.mesh);
            pieces.Clear();
            legs.Clear();
            foreach (Hazard h in hazards) { DestroyView(h.view, h.mesh); DestroyView(h.shadowView, h.shadowMesh); }
            hazards.Clear();
            foreach (Strip s in strips) DestroyView(s.view, s.mesh);
            strips.Clear();
            foreach (Coin c in coins) ReturnCoin(c);
            coins.Clear();
            foreach (Pickup p in pickups) if (p.view != null) Destroy(p.view.gameObject);
            pickups.Clear();
            foreach (GameObject go in extras) if (go != null) Destroy(go);
            extras.Clear();
            foreach (Mesh m in extraMeshes) if (m != null) Destroy(m);
            extraMeshes.Clear();
            if (FinaleRoot != null) Destroy(FinaleRoot.gameObject);
            FinaleRoot = null;
            grid.Clear();
            pieceCells.Clear();
        }

        void Cull(float cut)
        {
            while (pieces.Count > 2 && pieces[0].S1 < cut)
            {
                Piece p = pieces[0];
                DestroyView(p.view, p.mesh);
                Unregister(p.index);
                pieces.RemoveAt(0);
            }
            while (legs.Count > 1 && legs[0].bend.S1 < cut) legs.RemoveAt(0);
            for (int i = hazards.Count - 1; i >= 0; i--)
                if (hazards[i].s1 < cut) { DestroyView(hazards[i].view, hazards[i].mesh); DestroyView(hazards[i].shadowView, hazards[i].shadowMesh); hazards.RemoveAt(i); }
            while (strips.Count > 0 && strips[0].s1 < cut) { DestroyView(strips[0].view, strips[0].mesh); strips.RemoveAt(0); }
            while (coins.Count > 0 && coins[0].s < cut) { ReturnCoin(coins[0]); coins.RemoveAt(0); }
            while (pickups.Count > 0 && pickups[0].s < cut) { if (pickups[0].view != null) Destroy(pickups[0].view.gameObject); pickups.RemoveAt(0); }
        }

        static void DestroyView(GameObject go, Mesh mesh)
        {
            if (go != null) Destroy(go);
            if (mesh != null) Destroy(mesh);
        }

        // ------------------------------------------------------------------ random

        float Rand01() => (float)rng.NextDouble();
        float Rand(float a, float b) => a + (b - a) * Rand01();
        int RandInt(int a, int bExclusive) => rng.Next(a, Mathf.Max(a + 1, bExclusive));

        // ------------------------------------------------------------------ generation

        static Vector3 AxisOf(Vector3 v)
        {
            Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
            if (a.x >= a.y && a.x >= a.z) return new Vector3(Mathf.Sign(v.x), 0f, 0f);
            if (a.y >= a.z) return new Vector3(0f, Mathf.Sign(v.y), 0f);
            return new Vector3(0f, 0f, Mathf.Sign(v.z));
        }

        static Quaternion Snap(Quaternion q) => Quaternion.LookRotation(AxisOf(q * Vector3.forward), AxisOf(q * Vector3.up));

        static BendDir DirTo(Quaternion rot, Vector3 worldHeading)
        {
            Vector3 l = Quaternion.Inverse(rot) * worldHeading;
            if (Mathf.Abs(l.x) > 0.5f) return l.x > 0f ? BendDir.Right : BendDir.Left;
            return l.y > 0f ? BendDir.Up : BendDir.Down;
        }

        /// <summary>Rolls from face a to face b the short way (0, 1 or 2).</summary>
        public static int RollsBetween(int a, int b)
        {
            int d = Faces.Wrap(b - a);
            return d == 0 ? 0 : d == 2 ? 2 : 1;
        }

        /// <summary>
        /// The shortest straight a leg may have (units): landing on it at the previous bend's end, a human gets T_human
        /// (3.16) for its rolls before the first thing that can kill a wrong face - the fins ahead of the bend on an
        /// obstacle leg, the bend itself (plus the late-roll rescue) on a plain one.
        /// </summary>
        public float StraightFloor(int rolls, int serial, float v, bool obstacles)
        {
            float t = difficulty.THuman(rolls, serial) + (rolls == 2 ? 0.09f : 0f) + 0.04f;   // + the chained roll / a roll's first quarter
            float units = t * v + (obstacles ? finLead + hazardPad : -difficulty.Rescue * v * 0.5f);
            return Mathf.Max(minStraight, units);
        }

        float ObstacleChanceAt(int serial)
        {
            float ramp = Mathf.Clamp01((serial - firstObstacleLeg) / (float)Mathf.Max(1, obstacleRampLegs - firstObstacleLeg));
            return Mathf.Clamp01(obstacleChance * (1f + 0.5f * ramp) * difficulty.ObstacleBudget);
        }

        struct Option { public Vector3 heading; public float weight; }
        readonly List<Option> options = new List<Option>(4);

        void AddLeg()
        {
            int serial = legSerial++;
            int prevInner = lastInner;
            bool lastLeg = finiteLegs > 0 && serial == finiteLegs - 1;   // must end on the flat: the finale spirals from it
            float v = difficulty.SpeedForLeg(serial);
            Vector3 H = AxisOf(endRot * Vector3.forward);
            bool vertical = Mathf.Abs(H.y) > 0.5f;

            // the overall direction turns now and then (only while running along it on the flat)
            if (serial > 0 && !vertical && !headingAgainst && --legsToTrendTurn <= 0)
            {
                float along = Vector3.Dot(trend, H);
                Vector3 side = trend - H * along;                         // the trend's other component
                trend = (H * along - side).normalized;                    // keep H, swap the other side
                legsToTrendTurn = RandInt(trendTurnLegs.x, trendTurnLegs.y + 1);
            }

            // what this leg carries is decided first: obstacles need their room in the straight's time floor
            bool obstacles = serial >= firstObstacleLeg && Rand01() < ObstacleChanceAt(serial);
            bool wantGate = obstacles && Rand01() < gateChance;
            // quest obstacle leg: a station of barriers mid-straight (never on a letter / diamond leg, never the last)
            bool station = finiteLegs > 0 && questPickups && serial >= stationFirstLeg && !lastLeg && !questPlan.ContainsKey(serial)
                           && Rand01() < (lastStation == serial - 1 ? stationRunChance : stationChance * (1f + 0.6f * Mathf.Clamp01((serial - stationFirstLeg) / (float)Mathf.Max(1, finiteLegs - stationFirstLeg))));
            if (station) { wantGate = false; lastStation = serial; }

            // quest: a letter / diamond / coin run on a risky face (planned letters + diamonds, random coin legs)
            DetourKind dk = DetourKind.None;
            int dIndex = 0, coinN = 0;
            bool coinLeg = false;
            if (finiteLegs > 0 && questPickups && serial >= 2 && !lastLeg)
            {
                if (questPlan.TryGetValue(serial, out Planned pl)) { dk = pl.kind; dIndex = pl.index; }
                else if (Rand01() < questCoinChance) { coinLeg = true; if (!station && Rand01() < riskyCoinShare) dk = DetourKind.Coins; }
            }
            if (dk == DetourKind.Coins) coinN = RandInt(questCoinsPerLeg.x, questCoinsPerLeg.y + 1);
            if (dk != DetourKind.None) wantGate = false;   // fins only: the risky face's danger is one clear line
            float window = dk == DetourKind.Coins ? (coinN - 1) * coinSpacing + 0.6f : 1f;

            // seconds -> units at this leg's own speed (3.16: cubes = duration x speed)
            float total = serial == 0 ? FirstStraight : difficulty.LegSeconds(serial, Rand01()) * v * LegMix(serial);
            if (vertical) total *= verticalLegScale;
            if (headingAgainst) total = Mathf.Min(total, againstTrendSeconds * v);
            if (finiteLegs > 0 && serial > 0 && questMaxLeg > 0f) total = Mathf.Min(total, questMaxLeg);   // fits a portrait screen
            float radius = Rand(bendRadius.x, bendRadius.y) * Mathf.Lerp(1f, Mathf.Sqrt(Mathf.Max(1f, v / difficulty.vStart)), 0.6f);
            float arc = radius * Mathf.PI * 0.5f;
            float planned = serial == 0 ? FirstStraight : total - arc;

            // where can it turn? The opening stretch zig-zags up the screen; after it, 3.16's re-rolled turn odds
            options.Clear();
            int bl = finiteLegs > 0 ? questBiasLegs : biasLegs;
            bool rolled = bl > 0 && RollBias(serial / bl);
            if (rolled)
            {
                Vector3 heading = vertical ? lastFlat : H;
                Vector3 relRight = Vector3.Cross(Vector3.up, heading);
                bool capR = maxSameWay > 0 && sameWay >= maxSameWay && lastTurnSign > 0;
                bool capL = maxSameWay > 0 && sameWay >= maxSameWay && lastTurnSign < 0;
                float restL = legsSinceSwing < swingRestLegs && Vector3.Dot(-relRight, trend) < -0.1f ? swingRestWeight : 1f;
                float restR = legsSinceSwing < swingRestLegs && Vector3.Dot(relRight, trend) < -0.1f ? swingRestWeight : 1f;
                options.Add(new Option { heading = -relRight, weight = capL ? 0f : wLeft * restL });
                options.Add(new Option { heading = relRight, weight = capR ? 0f : wRight * restR });
                if (vertical) options.Add(new Option { heading = heading, weight = Mathf.Max(1, Mathf.RoundToInt((wLeft + wRight) * 0.5f)) });   // carry on the way it was going
                else
                {
                    options.Add(new Option { heading = Vector3.up, weight = !lastLeg && endPos.y < baseY + heightRange ? wUp : 0f });
                    options.Add(new Option { heading = Vector3.down, weight = !lastLeg && endPos.y > baseY - heightRange ? wDown : 0f });
                }
            }
            else if (!vertical)
            {
                Vector3 side = Vector3.Cross(Vector3.up, H);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 h = k == 0 ? side : -side;
                    float w = Vector3.Dot(h, trend) > 0.1f ? alongTrendWeight : (headingAgainst ? 0f : againstTrendWeight);
                    options.Add(new Option { heading = h, weight = w });
                }
                options.Add(new Option { heading = Vector3.up, weight = !lastLeg && endPos.y < baseY + heightRange ? upWeight : 0f });
                options.Add(new Option { heading = Vector3.down, weight = !lastLeg && endPos.y > baseY - heightRange ? downWeight : 0f });
            }
            else
            {
                Vector3[] flat = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
                foreach (Vector3 h in flat)
                {
                    float w = Vector3.Dot(h, trend) > 0.1f ? alongTrendWeight : (headingAgainst ? 0f : againstTrendWeight * 0.7f);
                    options.Add(new Option { heading = h, weight = w });
                }
            }

            // weighted order; first option whose leg stays clear of older track wins. Every try keeps the time floor for
            // the rolls that turn needs (pass 1 = the floor itself, never shorter).
            Vector3 chosen = Vector3.zero;
            int bestHits = int.MaxValue;
            float bestStraight = planned;
            for (int pass = 0; pass < 2 && bestHits > 0; pass++)
            {
                var pool = new List<Option>(options);
                while (pool.Count > 0)
                {
                    float sum = 0f;
                    foreach (Option o in pool) sum += o.weight;
                    if (sum <= 0f) break;
                    float r = Rand01() * sum;
                    int pick = 0;
                    for (; pick < pool.Count - 1; pick++) { r -= pool[pick].weight; if (r <= 0f) break; }
                    Option op = pool[pick];
                    pool.RemoveAt(pick);
                    int innerOp = Faces.Inner(DirTo(endRot, op.heading));
                    int rolls = RollsBetween(lastInner, innerOp);
                    float floor = serial == 0 ? FirstStraight : StraightFloor(rolls, serial, v, obstacles);
                    if (dk != DetourKind.None) floor = Mathf.Max(floor, DetourFloor(prevInner, innerOp, serial, v, obstacles, window, out _));
                    if (station) floor = Mathf.Max(floor, StationFloor(prevInner, innerOp, serial, v, obstacles));
                    float tryStraight = pass == 0 ? Mathf.Max(planned, floor) : floor;
                    int hits = Hits(H, tryStraight, op.heading, radius);
                    if (hits < bestHits) { bestHits = hits; chosen = op.heading; bestStraight = tryStraight; }
                    if (hits == 0) break;
                }
            }
            if (chosen == Vector3.zero)
            {
                chosen = Vector3.Cross(Vector3.up, H).sqrMagnitude > 0.5f ? Vector3.Cross(Vector3.up, H) : Vector3.right;
                bestStraight = Mathf.Max(planned, StraightFloor(2, serial, v, obstacles));
                if (dk != DetourKind.None) bestStraight = Mathf.Max(bestStraight, DetourFloor(prevInner, Faces.Inner(DirTo(endRot, chosen)), serial, v, obstacles, window, out _));
                if (station) bestStraight = Mathf.Max(bestStraight, StationFloor(prevInner, Faces.Inner(DirTo(endRot, chosen)), serial, v, obstacles));
            }
            float straight = bestStraight;
            FollowTurn(H, vertical, chosen, rolled);

            // lay the straight
            var st = new Piece { index = pieceSerial++, leg = serial, p0 = endPos, q0 = endRot, s0 = endS, length = straight, trend = trend };
            endPos += H * straight;
            endS += straight;
            // then the bend into the chosen heading
            var bd = new Piece { index = pieceSerial++, leg = serial, p0 = endPos, q0 = endRot, s0 = endS, trend = trend };
            bd.SetupBend(DirTo(endRot, chosen), radius);
            bd.Eval(bd.S1, out endPos, out Quaternion r1);
            endRot = Snap(r1);
            endS = bd.S1;
            headingAgainst = Mathf.Abs(chosen.y) < 0.5f && Vector3.Dot(chosen, trend) < -0.1f;
            if (Mathf.Abs(chosen.y) < 0.5f) lastFlat = chosen;

            AddPiece(st, serial == 0);
            AddPiece(bd, false);
            var leg = new Leg { serial = serial, straight = st, bend = bd, speed = v, rolls = RollsBetween(lastInner, bd.inner) };
            lastInner = bd.inner;
            legs.Add(leg);
            Decorate(leg, obstacles, wantGate);
            if (station) AddStation(leg, prevInner, obstacles);
            if (finiteLegs > 0 && questPickups) DecorateQuest(leg, obstacles, dk, dIndex, coinN, coinLeg, prevInner, window);
        }

        // ------------------------------------------------------------------ turn bias (3.16)

        /// <summary>True from the second stretch on; rolls new odds when a stretch starts (one stand-out at most, never the same odds twice).</summary>
        bool RollBias(int block)
        {
            if (block <= 0) return false;
            if (block == biasBlock) return true;
            biasBlock = block;
            int lo = Mathf.Min(rolledWeight.x, rolledWeight.y), hi = Mathf.Max(rolledWeight.x, rolledWeight.y);
            int pl = wLeft, pr = wRight, pu = wUp, pd = wDown;
            var w = new int[4];
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int stand = -1;
                for (int i = 0; i < 4; i++)
                {
                    w[i] = RandInt(lo, hi + 1);
                    if (Rand01() < standoutChance && (stand < 0 || Rand01() < 0.5f)) stand = i;
                }
                if (stand >= 0) w[stand] = standoutWeight;
                if (w[0] != pl || w[1] != pr || w[2] != pu || w[3] != pd) break;
            }
            wLeft = w[0]; wRight = w[1]; wUp = w[2]; wDown = w[3];
            if (wLeft <= 0 && wRight <= 0) wLeft = wRight = 1;
            return true;
        }

        /// <summary>
        /// A rolled stretch may turn against the screen's up (the trend): the trend turns 90 degrees with it, so the camera
        /// swings round and the path keeps climbing the screen (loops read as loops). Also counts the path's shape.
        /// </summary>
        void FollowTurn(Vector3 H, bool vertical, Vector3 chosen, bool rolled)
        {
            if (Mathf.Abs(chosen.y) > 0.5f) { legsSinceSwing++; if (chosen.y > 0f) shapeUp++; else shapeDown++; shapeZig = 0; sameWay = 0; lastTurnSign = 0; return; }
            Vector3 from = vertical ? lastFlat : H;
            float cross = Vector3.Dot(Vector3.Cross(Vector3.up, from), chosen);   // > 0 right, < 0 left, 0 straight on
            int sign = cross > 0.5f ? 1 : cross < -0.5f ? -1 : 0;
            if (sign != 0)
            {
                if (sign > 0) shapeR++; else shapeL++;
                sameWay = sign == lastTurnSign ? sameWay + 1 : 1;
                shapeZig = sign == -lastTurnSign ? shapeZig + 1 : 1;
                shapeRunMax = Mathf.Max(shapeRunMax, sameWay);
                shapeZigMax = Mathf.Max(shapeZigMax, shapeZig);
                lastTurnSign = sign;
            }
            legsSinceSwing++;
            float a = Vector3.Dot(trend, chosen);
            if (rolled && a < -0.1f)
            {
                legsSinceSwing = 0;
                Vector3 side = trend - chosen * a;
                trend = (side - chosen * a).normalized;   // flip the component along the new heading
                legsToTrendTurn = RandInt(trendTurnLegs.x, trendTurnLegs.y + 1);
                shapeFlips++;
            }
        }

        // ------------------------------------------------------------------ quest obstacle legs (mid-leg stations)

        int lastStation = -10;

        // From landing to the station: seen coming the whole previous leg, so a share of T_human (like a detour's way over)
        // for the one roll a dodge needs, + a quarter roll + the pad.
        float StationIn(int serial, float v) => (detourArriveShare * difficulty.THuman(1, serial) + 0.09f) * v + hazardPad;
        // From the station's end to the leg's danger: the full T_human for the rolls onto the arrow face (3.16 section 3).
        float StationOut(int rolls, int serial, float v) => (difficulty.THuman(rolls, serial) + 0.04f + (rolls == 2 ? 0.09f : 0f)) * v + hazardPad;
        // hold (landed on another face than the arrow's): stay, then the roll(s) landed-face -> arrow; dodge: one roll back
        static int StationOutRolls(int prevInner, int inner) => prevInner != inner ? RollsBetween(prevInner, inner) : 1;

        /// <summary>The shortest straight that fits a station fairly: in, the barrier, out, then the bend's own danger.</summary>
        float StationFloor(int prevInner, int inner, int serial, float v, bool obstacles) =>
            StationIn(serial, v) + stationLength + StationOut(StationOutRolls(prevInner, inner), serial, v) - DangerFromBend(v, obstacles);

        void AddStation(Leg leg, int prevInner, bool obstacles)
        {
            Piece st = leg.straight, bd = leg.bend;
            int inner = bd.inner;
            float v = leg.speed;
            float lo = st.s0 + StationIn(leg.serial, v);
            float hi = bd.s0 + DangerFromBend(v, obstacles) - StationOut(StationOutRolls(prevInner, inner), leg.serial, v) - stationLength;
            if (hi < lo) return;   // no fair room (the straight was sized for it: should not happen)
            float s0 = Mathf.Lerp(lo, hi, Rand(0.3f, 0.7f));   // the middle of the leg
            float s1 = s0 + stationLength;

            // which faces: always the arrow face; sometimes one more (never the face the runner must ride past it)
            int open;
            int mask = 1 << inner;
            Quaternion rot = st.q0;
            if (prevInner != inner) open = prevInner;   // HOLD: stay on the face you landed on until it is passed
            else
            {
                // DODGE: off the arrow face to a free neighbour - the one more face-up (the camera sees it), then back
                int a = Faces.Wrap(inner + 1), b = Faces.Wrap(inner - 1);
                float ya = (rot * Faces.Normal(a)).y, yb = (rot * Faces.Normal(b)).y;
                open = Mathf.Abs(ya - yb) > 0.1f ? (ya > yb ? a : b) : (Rand01() < 0.5f ? a : b);
            }
            if (Rand01() < stationDoubleChance)
            {
                // the second barrier goes on a face neither open nor the arrow's, preferring the less visible one
                int best = -1;
                float bestY = float.MaxValue;
                for (int f = 0; f < 4; f++)
                {
                    if (f == inner || f == open) continue;
                    float y = (rot * Faces.Normal(f)).y + Rand(0f, 0.2f);
                    if (y < bestY) { bestY = y; best = f; }
                }
                if (best >= 0) mask |= 1 << best;
            }
            for (int f = 0; f < 4; f++)
                if ((mask & (1 << f)) != 0) AddBarrier(f, s0, s1);
            leg.stationS0 = s0;
            leg.stationS1 = s1;
            leg.stationMask = mask;
            leg.stationOpen = open;
            leg.hazards = true;
            hazards.Sort(ByStart);
        }

        void AddBarrier(int face, float sA, float sB)
        {
            var h = new Hazard { s0 = sA, s1 = sB, face = face, station = true };
            // a tall themed tower on a low plinth (the plinth = the blocked span), seen from any camera angle (12-12)
            h.mesh = CurveMeshes.Tower(this, face, sA, sB, hazardBody.linear, CurveMeshes.TowerStyleFor(gameObject.scene.name));
            h.view = MakeView("Barrier_" + Faces.Wrap(face), h.mesh, hazardMaterial);
            AddShadow(h, sA - 0.3f, sB + 0.2f);
            hazards.Add(h);
        }

        int Hits(Vector3 H, float straight, Vector3 heading, float radius)
        {
            int hits = 0;
            Vector3 p0 = endPos;
            for (float d = 1f; d <= straight; d += 1f) if (Blocked(p0 + H * d)) hits++;
            var tmp = new Piece { p0 = p0 + H * straight, q0 = endRot, s0 = 0f };
            tmp.SetupBend(DirTo(endRot, heading), radius);
            for (float d = 0f; d <= tmp.length; d += 0.8f) { tmp.Eval(d, out Vector3 p, out _); if (Blocked(p)) hits++; }
            tmp.Eval(tmp.length, out Vector3 e, out _);
            const float extension = 8f;
            for (float d = 1f; d <= extension; d += 1f) if (Blocked(e + heading * d)) hits++;
            float y = e.y + heading.y * extension;
            if (y > baseY + heightRange + 3f || y < baseY - heightRange - 3f) hits += 20;
            return hits;
        }

        bool Blocked(Vector3 p)
        {
            Vector3Int c = new Vector3Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell), Mathf.FloorToInt(p.z / Cell));
            float r2 = clearance * clearance;
            int newest = pieceSerial - 2;   // the last straight and bend touch the new leg by design
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                    {
                        if (!grid.TryGetValue(new Vector3Int(c.x + x, c.y + y, c.z + z), out List<Sample> list)) continue;
                        foreach (Sample sm in list)
                            if (sm.piece < newest && (sm.p - p).sqrMagnitude < r2) return true;
                    }
            return false;
        }

        void Register(Piece p)
        {
            var cells = new List<Vector3Int>();
            float step = p.isBend ? 0.8f : 1f;
            for (float d = 0f; ; d += step)
            {
                float s = p.s0 + Mathf.Min(d, p.length);
                p.Eval(s, out Vector3 pos, out _);
                var c = new Vector3Int(Mathf.FloorToInt(pos.x / Cell), Mathf.FloorToInt(pos.y / Cell), Mathf.FloorToInt(pos.z / Cell));
                if (!grid.TryGetValue(c, out List<Sample> list)) { list = new List<Sample>(); grid[c] = list; }
                list.Add(new Sample { piece = p.index, p = pos });
                if (!cells.Contains(c)) cells.Add(c);
                if (d >= p.length) break;
            }
            pieceCells[p.index] = cells;
        }

        void Unregister(int index)
        {
            if (!pieceCells.TryGetValue(index, out List<Vector3Int> cells)) return;
            foreach (Vector3Int c in cells)
            {
                if (!grid.TryGetValue(c, out List<Sample> list)) continue;
                for (int i = list.Count - 1; i >= 0; i--) if (list[i].piece == index) list.RemoveAt(i);
                if (list.Count == 0) grid.Remove(c);
            }
            pieceCells.Remove(index);
        }

        void AddPiece(Piece p, bool startCap)
        {
            pieces.Add(p);
            Register(p);
            p.mesh = CurveMeshes.Beam(p, halfWidth, bendStepDegrees, startCap);
            p.view = MakeView((p.isBend ? "Bend_" : "Straight_") + p.index, p.mesh, beamMaterial);
        }

        GameObject MakeView(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        // ------------------------------------------------------------------ what a leg carries

        void Decorate(Leg leg, bool obstacles, bool wantGate)
        {
            Piece st = leg.straight, bd = leg.bend;
            int inner = bd.inner;

            // the arrow: one band on the inside face, into and all the way round the bend
            float a0 = Mathf.Max(st.s0 + 0.6f, bd.s0 - arrowLead);
            if (leg.serial == 0) a0 = Mathf.Max(a0, st.s0 + FirstStraight * 0.5f);
            var strip = new Strip { s1 = bd.S1 };
            strip.mesh = CurveMeshes.FaceStrip(this, inner, a0, bd.S1, arrowWidth, 0.012f, 0.4f);
            strip.view = MakeView("Arrow_" + leg.serial, strip.mesh, arrowMaterial);
            strips.Add(strip);

            // obstacles on the faces that are NOT the way round - only some legs
            if (obstacles)
            {
                leg.hazards = true;
                float v = leg.speed;
                // taps made on the arrow face near / in the bend are held until the bend ends (CurveRunner.Tap), so the
                // fins may run nearly to the end of the bend; they stop just short of it so the exit reads clean
                float finEnd = bd.S1 - Mathf.Min(0.6f, bd.length * 0.3f);
                for (int f = 0; f < 4; f++)
                    if (f != inner) AddFin(leg, f, bd.s0 - finLead, finEnd);

                if (wantGate)
                {
                    // the first blade only after a human's T_human for this leg's rolls (+ the chained roll), from landing
                    float reach = (difficulty.THuman(leg.rolls, leg.serial) + (leg.rolls == 2 ? 0.09f : 0f) + 0.04f) * v + hazardPad;
                    float lo = st.s0 + Mathf.Max(st.length * 0.45f, reach);
                    float hi = bd.s0 - finLead - 1.3f;
                    if (hi - lo > 0.3f)
                    {
                        int count = hi - lo > 5f && Rand01() < 0.5f ? 2 : 1;
                        for (int i = 0; i < count; i++)
                        {
                            float s = count == 1 ? Rand(lo, hi) : Mathf.Lerp(lo, hi, i);
                            bool last = i == count - 1;
                            int skip = -1;
                            if (!last) { do skip = RandInt(0, 4); while (skip == inner); }   // an early station leaves one wrong face open
                            for (int f = 0; f < 4; f++)
                                if (f != inner && f != skip) AddBlade(leg, f, s);
                        }
                        leg.gates = true;
                    }
                }
                hazards.Sort(ByStart);
            }

            // coins lead onto the inside face and round the bend
            if (!(finiteLegs > 0 && questPickups) && leg.serial > 0 && Rand01() < coinChance)
            {
                int n = RandInt(coinsPerLeg.x, coinsPerLeg.y + 1);
                float end = bd.s0 + bd.length * 0.78f;
                float start = end - (n - 1) * coinSpacing;
                while (n > 1 && start < st.s0 + 1.2f) { n--; start = end - (n - 1) * coinSpacing; }
                for (int i = 0; i < n; i++) AddCoin(inner, start + i * coinSpacing);
                leg.coins = n > 0;
            }
        }

        void AddFin(Leg leg, int face, float sA, float sB)
        {
            var h = new Hazard { s0 = sA, s1 = sB, face = face };
            leg.firstHazardS = Mathf.Min(leg.firstHazardS, h.s0);
            h.mesh = CurveMeshes.SpikeRail(this, face, sA, sB, hazardBody.linear, 0.35f, spikeHeight);
            h.view = MakeView("Spikes_" + Faces.Wrap(face), h.mesh, hazardMaterial);
            AddShadow(h, sA - 0.15f, sB + 0.15f);
            hazards.Add(h);
        }

        void AddBlade(Leg leg, int face, float s)
        {
            const float thickness = 0.3f;
            var h = new Hazard { s0 = s - thickness * 0.5f, s1 = s + thickness * 0.5f, face = face, blade = true };
            leg.firstHazardS = Mathf.Min(leg.firstHazardS, h.s0);
            h.mesh = CurveMeshes.Blade(this, face, s, halfWidth * 1.08f, thickness, hazardBody.linear);
            h.view = MakeView("Blade_" + Faces.Wrap(face), h.mesh, hazardMaterial);
            AddShadow(h, s - 0.45f, s + 0.45f);
            hazards.Add(h);
        }

        // the soft dark footprint on the beam face under an obstacle: it reads as standing ON the track (depth)
        void AddShadow(Hazard h, float sA, float sB)
        {
            if (shadowMaterial == null) return;
            h.shadowMesh = CurveMeshes.FaceStrip(this, h.face, sA, sB, halfWidth * 2f, 0.006f, 0.35f);
            h.shadowView = MakeView("Shadow_" + Faces.Wrap(h.face), h.shadowMesh, shadowMaterial);
        }

        // ------------------------------------------------------------------ coins

        void AddCoin(int face, float s)
        {
            if (coinMesh == null) return;
            Eval(s, out Vector3 pos, out Quaternion rot);
            Vector3 n = rot * Faces.Normal(face);
            var c = new Coin { s = s, face = face, normal = n, forward = rot * Vector3.forward, basePos = pos + n * (halfWidth + coinLift), spin = Rand(0f, 360f) };
            c.view = TakeCoin();
            PoseCoin(c, 1f, 0f);
            coins.Add(c);
        }

        Transform TakeCoin()
        {
            if (coinPool.Count > 0) { Transform t = coinPool.Pop(); t.gameObject.SetActive(true); return t; }
            var go = new GameObject("Coin");
            go.transform.SetParent(coinRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = coinMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = coinMaterials;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        void ReturnCoin(Coin c)
        {
            if (c.view == null) return;
            c.view.gameObject.SetActive(false);
            coinPool.Push(c.view);
            c.view = null;
        }

        void PoseCoin(Coin c, float scaleMul, float rise)
        {
            Quaternion rot = Quaternion.AngleAxis(c.spin, c.normal) * Quaternion.LookRotation(c.forward, c.normal) * coinTurn;
            float sc = coinScale * scaleMul;
            c.view.localScale = Vector3.one * sc;
            c.view.SetPositionAndRotation(c.basePos + c.normal * rise - rot * (coinCentre * sc), rot);
        }

        public void TakeCoinAt(Coin c)
        {
            if (c.taken) return;
            c.taken = true;
            c.takenTime = Time.time;
        }

        void AnimateCoins(float runnerS, float dt)
        {
            float now = Time.time;
            foreach (Coin c in coins)
            {
                if (c.view == null) continue;
                if (!c.taken)
                {
                    // only where the track has materialised (the shaders' reveal), and gone once passed
                    float grow = Mathf.Clamp01((runnerS + coinShowAhead - c.s) / 4f);
                    bool show = grow > 0f && c.s > runnerS - 4f;
                    if (c.view.gameObject.activeSelf != show) c.view.gameObject.SetActive(show);
                    if (!show) continue;
                    c.spin += dt * 160f;
                    PoseCoin(c, grow, 0f);
                    continue;
                }
                // the regular levels' pickup (DynamicPathGenerator CoinBurst, 0.3 s): swells to 1.5x, hops off the face spinning
                // fast and shrinks away while the HUD copy flies to the counter
                float t = (now - c.takenTime) / 0.3f;
                if (t >= 1f) { ReturnCoin(c); continue; }
                c.spin += dt * 3000f;
                float swell = t < 0.3f ? Mathf.Lerp(1f, 1.5f, Mathf.SmoothStep(0f, 1f, t / 0.3f)) : Mathf.Lerp(1.5f, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.7f));
                float hop = 1f - (1f - t) * (1f - t);
                PoseCoin(c, swell, halfWidth * 1.8f * hop);
            }
        }

        // ================================================================== rescue quest

        [Header("Quest looks (set by the scene builder)")]
        [Tooltip("CurveLevel/Hazard copy with a cyan glow: the diamonds.")]
        public Material gemMaterial;
        [Tooltip("CurveLevel/Hazard copy with a pink-white glow: the letter tiles.")]
        public Material tokenMaterial;
        [Tooltip("CurveLevel/Hazard copy with a gold glow: the cage and the goal pad.")]
        public Material cageMaterial;
        [Tooltip("CurveLevel/Glow (additive): halos. Copied per shape at runtime.")]
        public Material glowMaterial;
        public TMP_FontAsset letterFont;
        [Tooltip("The letters' glyph material (TextMeshPro/Distance Field Overlay: drawn over everything, so a letter on a hidden face still reads).")]
        public Material letterGlyphMaterial;
        [Tooltip("Letters + diamonds hang this far off their face (cubes, beyond the beam's half width): in clear air, like the regular levels' corner gems, so the beam never covers them. They also draw over the track.")]
        public float pickupLift = 0.5f;
        [Tooltip("Letter coins (the coin model in pink, the letter on both faces) and diamonds: size in cubes (coins are coinSize).")]
        public float letterSize = 0.95f, diamondSize = 0.9f;
        [Tooltip("The letter coins' materials (pink copies of the coin's), set by the builder.")]
        public Material[] tokenMaterials;
        [Tooltip("Letters + diamonds stand on their face and spin round it like the coins (degrees / s).")]
        public float pickupSpin = 150f;
        public Color letterTile = new Color(1f, 0.94f, 0.97f, 0.35f);
        public Color letterInk = new Color(0.42f, 0.04f, 0.2f, 1f);

        Mesh gemMesh, tileMesh, quadMesh, padMesh;
        readonly Dictionary<string, Material> glowCopies = new Dictionary<string, Material>();

        public Mesh QuadMesh => quadMesh != null ? quadMesh : quadMesh = CurveMeshes.Quad01();
        public Mesh GemMesh => gemMesh != null ? gemMesh : gemMesh = CurveMeshes.Brilliant(new Color(0.45f, 0.9f, 1f).linear, new Color(0.08f, 0.42f, 0.95f).linear, new Color(0.88f, 1f, 1f).linear);

        /// <summary>A copy of the glow material with its shape / colour set (one per key, kept for the scene).</summary>
        public Material Glow(string key, int shape, Color colour, float softness = 0.5f)
        {
            if (glowMaterial == null) return null;
            if (glowCopies.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(glowMaterial) { name = "Glow_" + key };
            m.SetFloat("_Shape", shape);
            m.SetColor("_Color", colour);
            m.SetFloat("_Softness", softness);
            if (key.StartsWith("halo_"))
            {
                // pickup halos: never hidden by the beam, drawn just before the pickup itself (queue 2450)
                m.SetFloat("_ZTest", (float)CompareFunction.Always);
                m.renderQueue = 2440;
            }
            glowCopies[key] = m;
            return m;
        }

        /// <summary>A soft glow quad (child of parent). Billboard it yourself if it should face the camera.</summary>
        public Transform GlowQuad(Transform parent, string key, int shape, Color colour, float size, float softness = 0.5f)
        {
            var go = new GameObject("Glow_" + key);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = QuadMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Glow(key, shape, colour, softness);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        void OnDestroy()
        {
            foreach (Material m in glowCopies.Values) if (m != null) Destroy(m);
            foreach (Mesh m in new[] { gemMesh, tileMesh, quadMesh, padMesh }) if (m != null) Destroy(m);
        }

        void PlanQuest()
        {
            Word = CurveLevel.Quest.CurveQuest.RandomWord(rng);
            int n = Word.Length;
            int first = 4, last = Mathf.Max(first + n * 2, finiteLegs - 5);
            float span = (last - first) / (float)n;
            int prev = -1;
            for (int i = 0; i < n; i++)
            {
                int leg = Mathf.Max(prev + 2, first + Mathf.FloorToInt(span * (i + 0.15f + 0.7f * Rand01())));
                questPlan[leg] = new Planned { kind = DetourKind.Letter, index = i };
                prev = leg;
            }
            for (int k = 0, guard = 0; k < diamondsPerRun && guard < 300; guard++)
            {
                int leg = RandInt(6, Mathf.Max(7, finiteLegs - 2));
                if (questPlan.ContainsKey(leg) || questPlan.ContainsKey(leg - 1) || questPlan.ContainsKey(leg + 1)) continue;
                questPlan[leg] = new Planned { kind = DetourKind.Diamond };
                k++;
            }
        }

        // Seconds to get onto a risky face (seen coming: a share of T_human) and back to the arrow face (full T_human).
        float Arrive(int rolls, int serial) => rolls == 0 ? 0f : detourArriveShare * difficulty.THuman(rolls, serial) + 0.04f + (rolls == 2 ? 0.09f : 0f);
        float Leave(int rolls, int serial) => difficulty.THuman(rolls, serial) + 0.04f + (rolls == 2 ? 0.09f : 0f);

        // The first point where a risky face kills (units from the bend's start: fins ahead of it, or the bend + late rescue).
        float DangerFromBend(float v, bool obstacles) => obstacles ? -(finLead + hazardPad + 0.04f * v) : Mathf.Max(0.15f, difficulty.Rescue * v) * 0.5f;

        /// <summary>
        /// The shortest straight that gives a detour a fair window on EITHER face next to the arrow face (the two faces one
        /// roll from it): roll over (from the previous arrow face), the window, roll back before the danger.
        /// </summary>
        float DetourFloor(int fromFace, int inner, int serial, float v, bool obstacles, float window, out int face)
        {
            face = Faces.Wrap(inner + 1);
            float worst = 0f;
            for (int k = -1; k <= 1; k += 2)
            {
                int f = Faces.Wrap(inner + k);
                worst = Mathf.Max(worst, Arrive(RollsBetween(fromFace, f), serial) + Leave(1, serial));
            }
            return worst * v + window + 0.3f - DangerFromBend(v, obstacles);
        }

        void DecorateQuest(Leg leg, bool obstacles, DetourKind dk, int dIndex, int coinN, bool coinLeg, int prevInner, float window)
        {
            Piece st = leg.straight, bd = leg.bend;
            int inner = bd.inner;
            float v = leg.speed;
            if (dk != DetourKind.None)
            {
                int pick = Rand01() < 0.5f ? 1 : -1;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    int f = Faces.Wrap(inner + (attempt == 0 ? pick : -pick));
                    float sA = st.s0 + Arrive(RollsBetween(prevInner, f), leg.serial) * v + 0.3f;
                    float danger = obstacles ? leg.firstHazardS - hazardPad - 0.04f * v : bd.s0 + DangerFromBend(v, false);
                    float sB = danger - Leave(1, leg.serial) * v - window;
                    if (sB < sA) continue;
                    leg.detourFace = f;
                    float at = Mathf.Lerp(sA, sB, 0.45f + 0.55f * Rand01());   // late = nearer the fins: the risk
                    if (dk == DetourKind.Coins)
                    {
                        for (int i = 0; i < coinN; i++) AddCoin(f, at + 0.3f + i * coinSpacing);
                        leg.coins = true;
                        leg.detourEndS = at + 0.3f + (coinN - 1) * coinSpacing + 0.25f;
                    }
                    else { AddPickup(dk, f, at + window * 0.5f, dIndex); leg.detourEndS = at + window * 0.5f + 0.25f; }
                    return;
                }
                // no fair window (should not happen - the straight was sized for it): a letter is never lost, it goes safe
                if (dk != DetourKind.Coins) AddPickup(dk, inner, Mathf.Lerp(st.s0, bd.s0, 0.6f), dIndex);
                return;
            }
            if (coinLeg)
            {
                // a short safe run round the bend (fewer than the endless prototype's)
                int n = RandInt(2, 4);
                float end = bd.s0 + bd.length * 0.78f;
                float start = end - (n - 1) * coinSpacing;
                for (int i = 0; i < n; i++) AddCoin(inner, start + i * coinSpacing);
                leg.coins = n > 0;
            }
        }

        void AddPickup(DetourKind dk, int face, float s, int index)
        {
            Eval(s, out Vector3 pos, out Quaternion rot);
            Vector3 n = rot * Faces.Normal(face);
            var p = new Pickup
            {
                s = s, face = face, kind = dk == DetourKind.Letter ? PickupKind.Letter : PickupKind.Diamond, index = index,
                normal = n, forward = rot * Vector3.forward, surface = pos + n * halfWidth,
                basePos = pos + n * (halfWidth + pickupLift), spin = Rand(0f, 360f),
            };
            if (p.kind == PickupKind.Letter && index < Word.Length) p.letter = Word[index];
            BuildPickupView(p);
            int at = pickups.Count;
            while (at > 0 && pickups[at - 1].s > s) at--;
            pickups.Insert(at, p);
        }

        // Letters + diamonds are placed like the coins: standing on their face (in the same lane), spinning round the face's
        // normal, so the face they belong to is obvious; a glowing ring painted flat on that face marks the spot.
        //   letter  = the coin model in pink, the letter printed on both faces
        //   diamond = a brilliant cut, point down, spinning like a top
        void BuildPickupView(Pickup p)
        {
            bool letter = p.kind == PickupKind.Letter;
            var root = new GameObject(letter ? "Letter_" + p.letter : "Diamond").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(p.surface, Quaternion.LookRotation(p.forward, p.normal));

            // the marker on the face (depth tested like everything on the track: a hidden face hides it, as with coins)
            Transform ring = GlowQuad(root, letter ? "mark_letter" : "mark_gem", 1,
                letter ? new Color(1.6f, 0.45f, 1.05f, 1f) : new Color(0.35f, 1.2f, 1.9f, 1f), 1.05f, 0.45f);
            ring.localPosition = new Vector3(0f, 0.012f, 0f);
            ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
            p.ring = ring;
            Transform glow = GlowQuad(root, letter ? "spot_letter" : "spot_gem", 0,
                letter ? new Color(0.9f, 0.25f, 0.6f, 1f) : new Color(0.2f, 0.7f, 1.1f, 1f), 1.5f, 0.7f);
            glow.localPosition = new Vector3(0f, 0.01f, 0f);
            glow.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var spinner = new GameObject("Spin").transform;
            spinner.SetParent(root, false);
            spinner.localPosition = new Vector3(0f, pickupLift, 0f);
            p.spinner = spinner;
            if (letter)
            {
                float sc = coinScale * letterSize / Mathf.Max(0.01f, coinSize);
                if (coinMesh != null)
                {
                    var coin = new GameObject("Coin");
                    coin.transform.SetParent(spinner, false);
                    coin.transform.localRotation = coinTurn;
                    coin.transform.localScale = Vector3.one * sc;
                    coin.transform.localPosition = -(coinTurn * (coinCentre * sc));
                    coin.AddComponent<MeshFilter>().sharedMesh = coinMesh;
                    var cr = coin.AddComponent<MeshRenderer>();
                    cr.sharedMaterials = tokenMaterials != null && tokenMaterials.Length > 0 ? tokenMaterials : coinMaterials;
                    cr.shadowCastingMode = ShadowCastingMode.Off;
                    cr.receiveShadows = false;
                }
                // the coin's thickness (its thin axis is turned onto local z): the letter sits just proud of each face
                float half = 0.06f;
                if (coinMesh != null)
                {
                    Vector3 sz = coinMesh.bounds.size;
                    half = Mathf.Min(sz.x, Mathf.Min(sz.y, sz.z)) * sc * 0.5f;
                }
                for (int side = 0; side < 2; side++)
                {
                    var glyph = new GameObject(side == 0 ? "Front" : "Back", typeof(RectTransform));
                    glyph.transform.SetParent(spinner, false);
                    glyph.transform.localPosition = new Vector3(0f, 0.02f, side == 0 ? -(half + 0.015f) : half + 0.015f);
                    glyph.transform.localRotation = side == 0 ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
                    var t = glyph.AddComponent<TextMeshPro>();
                    if (letterFont != null) t.font = letterFont;
                    t.text = p.letter.ToString();
                    t.fontSize = 6.2f * letterSize;
                    t.alignment = TextAlignmentOptions.Center;
                    t.color = letterInk;
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.rectTransform.sizeDelta = new Vector2(letterSize, letterSize);
                }
            }
            else
            {
                var gem = new GameObject("Gem");
                gem.transform.SetParent(spinner, false);
                gem.transform.localScale = Vector3.one * diamondSize;
                gem.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                gem.AddComponent<MeshFilter>().sharedMesh = GemMesh;
                var gr = gem.AddComponent<MeshRenderer>();
                gr.sharedMaterial = gemMaterial;
                gr.shadowCastingMode = ShadowCastingMode.Off;
            }
            p.view = root;
            root.gameObject.SetActive(false);
        }

        public void TakePickupAt(Pickup p)
        {
            if (p.taken) return;
            p.taken = true;
            p.takenTime = Time.time;
        }

        void AnimatePickups(float runnerS, float dt)
        {
            if (pickups.Count == 0) return;
            float now = Time.time;
            foreach (Pickup p in pickups)
            {
                if (p.view == null) continue;
                if (!p.taken)
                {
                    float grow = Mathf.Clamp01((runnerS + coinShowAhead - p.s) / 4f);
                    bool show = grow > 0f && p.s > runnerS - 4f;
                    if (p.view.gameObject.activeSelf != show) p.view.gameObject.SetActive(show);
                    if (!show) continue;
                    p.spin += dt * pickupSpin;
                    float bob = Mathf.Sin(now * 3.4f + p.s) * 0.06f;
                    p.view.localScale = Vector3.one * grow;
                    p.spinner.localPosition = new Vector3(0f, pickupLift + bob, 0f);
                    p.spinner.localRotation = Quaternion.Euler(0f, p.spin, 0f);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(now * 5f + p.s);
                    p.ring.localScale = Vector3.one * (1.05f + 0.12f * pulse);
                    continue;
                }
                // taken: a fast spin up off the face and gone (the HUD flies its own copy in)
                float t = (now - p.takenTime) / 0.24f;
                if (t >= 1f) { if (p.view.gameObject.activeSelf) p.view.gameObject.SetActive(false); continue; }
                p.spin += dt * 1100f;
                p.spinner.localPosition = new Vector3(0f, pickupLift + 1.1f * t, 0f);
                p.spinner.localRotation = Quaternion.Euler(0f, p.spin, 0f);
                p.spinner.localScale = Vector3.one * ((1f + 0.5f * t) * (t > 0.6f ? 1f - (t - 0.6f) / 0.4f : 1f));
                p.ring.localScale = Vector3.one * (1.05f + 2.5f * t);
            }
        }

        // ------------------------------------------------------------------ the finale: the cage's arm + an inward spiral lap

        static Vector3 TurnFlat(Vector3 h, int sign) => sign * Vector3.Cross(Vector3.up, h);

        static int UpFace(Quaternion rot)
        {
            for (int f = 0; f < 4; f++) if (Vector3.Dot(rot * Faces.Normal(f), Vector3.up) > 0.7f) return f;
            return Faces.Top;
        }

        /// <summary>Vertex-to-vertex arm lengths of an inward square spiral that starts at the entry arm: neighbours spiralGap apart.</summary>
        List<float> SpiralArms()
        {
            var a = new List<float>();
            float l0 = spiralArms.x, l1 = spiralArms.y, g = spiralGap;
            for (int k = 0; k <= spiralBends; k++)
            {
                float len = k == 0 ? l0 : (k % 2 == 1 ? l1 - ((k - 1) / 2) * g : l0 - ((k - 2) / 2) * g);
                a.Add(Mathf.Max(spiralRadius * 2f + 1.5f, len));
            }
            return a;
        }

        int SpiralHits(Vector3 h, int sign)
        {
            int hits = 0;
            Vector3 p = endPos;
            foreach (float arm in SpiralArms())
            {
                for (float d = 1f; d <= arm; d += 1f) if (Blocked(p + h * d)) hits++;
                p += h * arm;
                h = TurnFlat(h, sign);
            }
            return hits;
        }

        void LayFinale()
        {
            FinaleLaid = true;
            float v = (legs.Count > 0 ? legs[legs.Count - 1].speed : difficulty.StartSpeed) * finaleSpeedScale;
            Vector3 H = AxisOf(endRot * Vector3.forward);
            if (Mathf.Abs(H.y) > 0.5f)
            {
                // (the last leg is kept flat; just in case) one short leg back onto the flat first
                Vector3 flat = new Vector3(trend.x, 0f, 0f).sqrMagnitude > 0.1f ? new Vector3(Mathf.Sign(trend.x), 0f, 0f) : new Vector3(0f, 0f, 1f);
                LayFinaleLeg(4f, DirTo(endRot, flat), spiralRadius, v);
                H = AxisOf(endRot * Vector3.forward);
            }
            int sign = Rand01() < 0.5f ? 1 : -1;
            if (SpiralHits(H, -sign) < SpiralHits(H, sign)) sign = -sign;

            FinaleRoot = new GameObject("Finale").transform;
            FinaleRoot.SetParent(transform, false);
            FinaleS0 = endS;
            FinaleFace = UpFace(endRot);
            List<float> arms = SpiralArms();
            Vector3 h = H;
            float r = spiralRadius;
            for (int k = 0; k < arms.Count; k++)
            {
                float rPrev = k == 0 ? 0f : r;
                if (k < arms.Count - 1)
                {
                    Vector3 next = TurnFlat(h, sign);
                    LayFinaleLeg(Mathf.Max(0.5f, arms[k] - rPrev - r), DirTo(endRot, next), r, v);
                    h = next;
                }
                else LayFinaleLeg(Mathf.Max(4f, arms[k] - rPrev - 1.2f), null, r, v);
            }
            TrackEndS = endS;
            CageS = FinaleS0 + cageAt;

            // the centre and size of the lap (the camera frames it)
            Vector3 sum = Vector3.zero, lo = Vector3.one * 1e9f, hi = -Vector3.one * 1e9f;
            int n = 0;
            for (float s = CageS; s <= TrackEndS; s += 1f)
            {
                Eval(s, out Vector3 p, out _);
                sum += p; n++;
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
            }
            SpiralCentre = n > 0 ? (lo + hi) * 0.5f : endPos;
            SpiralExtent = Mathf.Max(hi.x - lo.x, hi.z - lo.z) * 0.5f;

            // a gold carpet on the sky face all the way round, coins along the lap, the goal pad in the middle
            var strip = new Strip { s1 = TrackEndS };
            strip.mesh = CurveMeshes.FaceStrip(this, FinaleFace, FinaleS0 + 0.5f, TrackEndS - 0.3f, 0.62f, 0.012f, 0.4f);
            strip.view = MakeView("FinaleCarpet", strip.mesh, carpetMaterial != null ? carpetMaterial : arrowMaterial);
            strips.Add(strip);
            float c0 = CageS + 5f, c1 = TrackEndS - 5f;
            for (int i = 0; i < lapCoins && c1 > c0; i++) AddCoin(FinaleFace, Mathf.Lerp(c0, c1, i / (float)Mathf.Max(1, lapCoins - 1)));

            Eval(TrackEndS - 0.7f, out Vector3 endP, out Quaternion endQ);
            Vector3 up = endQ * Faces.Normal(FinaleFace);
            if (padMesh == null) padMesh = CurveMeshes.Box(new Color(1f, 0.78f, 0.25f, 0.3f));
            var pad = new GameObject("GoalPad");
            pad.transform.SetParent(FinaleRoot, false);
            pad.transform.SetPositionAndRotation(endP + up * (halfWidth + 0.02f), Quaternion.LookRotation(endQ * Vector3.forward, up));
            pad.transform.localScale = new Vector3(2.2f, 0.18f, 2.2f);
            pad.AddComponent<MeshFilter>().sharedMesh = padMesh;
            var pr = pad.AddComponent<MeshRenderer>();
            pr.sharedMaterial = cageMaterial;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            Transform ring = GlowQuad(FinaleRoot, "goal_ring", 1, new Color(1f, 0.75f, 0.35f, 0.9f), 4.2f, 0.6f);
            ring.SetPositionAndRotation(endP + up * (halfWidth + 0.14f), Quaternion.LookRotation(-up, endQ * Vector3.forward));

            FinaleReady?.Invoke();
        }

        void LayFinaleLeg(float straight, BendDir? dir, float r, float v)
        {
            int serial = legSerial++;
            Vector3 H = AxisOf(endRot * Vector3.forward);
            var st = new Piece { index = pieceSerial++, leg = serial, p0 = endPos, q0 = endRot, s0 = endS, length = straight, trend = trend };
            endPos += H * straight;
            endS += straight;
            AddPiece(st, false);
            Piece bd = st;
            if (dir.HasValue)
            {
                bd = new Piece { index = pieceSerial++, leg = serial, p0 = endPos, q0 = endRot, s0 = endS, trend = trend };
                bd.SetupBend(dir.Value, r);
                bd.Eval(bd.S1, out endPos, out Quaternion r1);
                endRot = Snap(r1);
                endS = bd.S1;
                AddPiece(bd, false);
            }
            else st.inner = FinaleFace;
            legs.Add(new Leg { serial = serial, straight = st, bend = bd, speed = v, finale = true });
        }
    }
}
