using System;
using System.Collections.Generic;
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
        public int rolls;                              // rolls needed from the last leg's arrow face to this one's (0, 1, 2)
        public float speed;                            // u/s this leg is run at (CurveDifficulty.SpeedForLeg)
        public float firstHazardS = float.MaxValue;    // where the first obstacle on a wrong face starts
    }

    public sealed class Hazard
    {
        public float s0, s1;
        public int face;
        public bool blade;
        public GameObject view;
        public Mesh mesh;
        public GameObject shadowView;   // the dark footprint on the beam under it
        public Mesh shadowMesh;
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

        [Header("Turn weights")]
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

        Quaternion coinTurn = Quaternion.identity;
        Vector3 coinCentre;
        float coinScale = 1f;
        readonly Stack<Transform> coinPool = new Stack<Transform>();
        Transform coinRoot;

        static readonly Comparison<Hazard> ByStart = (a, b) => a.s0.CompareTo(b.s0);

        public float EndS => endS;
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
            baseY = 0f;
            lastInner = Faces.Top;   // the runner starts on the top face
            Tick(0f, 0f);
        }

        /// <summary>Lays track up to aheadDistance past the runner, clears it behind, animates the coins.</summary>
        public void Tick(float runnerS, float dt)
        {
            int guard = 0;
            while (endS < runnerS + aheadDistance && guard++ < 8) AddLeg();
            Cull(runnerS - behindDistance);
            AnimateCoins(runnerS, dt);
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

            // seconds -> units at this leg's own speed (3.16: cubes = duration x speed)
            float total = serial == 0 ? startStraight : difficulty.LegSeconds(serial, Rand01()) * v;
            if (vertical) total *= verticalLegScale;
            if (headingAgainst) total = Mathf.Min(total, againstTrendSeconds * v);
            float radius = Rand(bendRadius.x, bendRadius.y) * Mathf.Lerp(1f, Mathf.Sqrt(Mathf.Max(1f, v / difficulty.vStart)), 0.6f);
            float arc = radius * Mathf.PI * 0.5f;
            float planned = serial == 0 ? startStraight : total - arc;

            // where can it turn?
            options.Clear();
            if (!vertical)
            {
                Vector3 side = Vector3.Cross(Vector3.up, H);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 h = k == 0 ? side : -side;
                    float w = Vector3.Dot(h, trend) > 0.1f ? alongTrendWeight : (headingAgainst ? 0f : againstTrendWeight);
                    options.Add(new Option { heading = h, weight = w });
                }
                options.Add(new Option { heading = Vector3.up, weight = endPos.y < baseY + heightRange ? upWeight : 0f });
                options.Add(new Option { heading = Vector3.down, weight = endPos.y > baseY - heightRange ? downWeight : 0f });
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
                    int rolls = RollsBetween(lastInner, Faces.Inner(DirTo(endRot, op.heading)));
                    float floor = serial == 0 ? startStraight : StraightFloor(rolls, serial, v, obstacles);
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
            }
            float straight = bestStraight;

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

            AddPiece(st, serial == 0);
            AddPiece(bd, false);
            var leg = new Leg { serial = serial, straight = st, bend = bd, speed = v, rolls = RollsBetween(lastInner, bd.inner) };
            lastInner = bd.inner;
            legs.Add(leg);
            Decorate(leg, obstacles, wantGate);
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
            if (leg.serial == 0) a0 = Mathf.Max(a0, st.s0 + startStraight * 0.5f);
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
            if (leg.serial > 0 && Rand01() < coinChance)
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
                float t = (now - c.takenTime) / 0.22f;
                if (t >= 1f) { ReturnCoin(c); continue; }
                c.spin += dt * 900f;
                PoseCoin(c, 1f + 0.6f * t, 0.9f * t);
                if (t > 0.6f) c.view.localScale *= 1f - (t - 0.6f) / 0.4f;
            }
        }
    }
}
