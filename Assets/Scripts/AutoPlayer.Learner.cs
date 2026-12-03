using UnityEngine;

/// <summary>
/// LEARNER BOT (dev, AutoPlayer.learner): corners played like a NEW person who is still learning which tap goes where.
/// Everything goes through the real tap path (CubeRailRunner.SimulateTap: screen halves, the screen mapping, double-tap
/// flips), never a raw roll. Per corner, from the moment the runner lands on its leg:
///   reaction   rtInf + b x (1 + corners/12)^-0.55, x a log-normal spread (sd 0.22), 0.5% lapses of +0.45 s
///   mistakes   wrong half (one-roll corners), a single tap where a half turn needs two, a stray tap where none is
///              needed: e0 x (1 + corners/15)^-0.8 + 0.3%, x2.2 on half turns, x0.6 on no-turn legs
///   fixing     a person sees the cube on the wrong face and fixes it 0.6 reaction times later (closed loop)
/// Practice (LearnerCorners) is static: it carries over restarts in a play session, like a person's. Presets
/// (median newcomer / slow / quick / expert) follow the 2-choice touch reaction and practice literature; see
/// L1Study312 for the study that uses it. Hazards (obstacles, planks) keep the human reaction (humanBot) at the
/// learner's current mean.
/// </summary>
public partial class AutoPlayer
{
    public enum LearnerKind { Novice, Slow, Quick, Expert }

    [Header("Learner bot (dev): a new player who learns")]
    [Tooltip("Corners like a person learning the controls (screen-half taps, reaction and mistakes that shrink with practice).")]
    public bool learner;
    public LearnerKind learnerKind = LearnerKind.Novice;
    public int learnerSeed = 777;

    /// <summary>Corners this person has played (the tutorial is about 20). Static: practice survives restarts.</summary>
    public static int LearnerCorners = 20;
    public static int LStatCorners, LStatWrong, LStatHalfMiss, LStatStray, LStatMapMismatch, LStatFixes;

    //                                        rtInf  b      e0
    static readonly Vector3[] LearnerProfiles = { new Vector3(0.40f, 0.45f, 0.10f),    // median newcomer
                                                  new Vector3(0.47f, 0.60f, 0.14f),    // slow (older / distracted)
                                                  new Vector3(0.35f, 0.30f, 0.06f),    // quick (gamer)
                                                  new Vector3(0.30f, 0.10f, 0.02f) };  // expert (reads ahead, like the dev)

    public static void ResetLearner(int corners = 20)
    {
        LearnerCorners = corners;
        LStatCorners = LStatWrong = LStatHalfMiss = LStatStray = LStatMapMismatch = LStatFixes = 0;
    }

    Vector3 LP => LearnerProfiles[Mathf.Clamp((int)learnerKind, 0, LearnerProfiles.Length - 1)];
    public float LearnerRtMean => LP.x + LP.y * Mathf.Pow(1f + LearnerCorners / 12f, -0.55f);
    float LearnerErr(int taps) => (LP.z * Mathf.Pow(1f + LearnerCorners / 15f, -0.8f) + 0.003f) * (taps == 2 ? 2.2f : taps == 0 ? 0.6f : 1f);

    System.Random lrng;
    double LRand() { lrng ??= new System.Random(learnerSeed); return lrng.NextDouble(); }
    float LGauss()
    {
        double u1 = 1.0 - LRand(), u2 = LRand();
        return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
    }

    static readonly Vector3 NoCorner = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
    Vector3 lCorner = NoCorner;
    float lArmedAt, lRt, lLastAction, lDoubleAt;
    int lNeeded, lStage, lDoubleDir;   // stage 0 = not acted yet, 1 = acted (fixes), 2 = second tap of a double tap due
    bool lMistake, lFixed;

    void SteerCornerLearner(Transform cube)
    {
        if (PortalOwnsSteering && FindPortalAhead(cube, out _, out _)) { lCorner = NoCorner; lStage = 1; return; }
        if (lStage == 2)
        {
            if (Time.time >= lDoubleAt) { player.SimulateTap(lDoubleDir); lStage = 1; lLastAction = Time.time; }
            return;
        }
        var corners = pathGen.GetUpcomingCorners(1);
        if (corners.Count == 0) return;
        DynamicPathGenerator.PathCorner corner = corners[0];
        if (Vector3.Dot(cube.forward, corner.incomingDirection.normalized) < 0.9f) return;

        if ((corner.position - lCorner).sqrMagnitude > 0.0001f)
        {
            // A new corner: the runner has just landed on the leg that leads into it.
            lCorner = corner.position;
            lArmedAt = Time.time;
            lNeeded = PressesToInnerFace(corner, out _);
            float mean = LearnerRtMean;
            humanMean = mean; humanSd = 0.22f * mean;
            lRt = mean * Mathf.Exp(0.22f * LGauss());
            if (LRand() < 0.005) lRt += 0.45f;
            lMistake = LRand() < LearnerErr(lNeeded);
            lFixed = false;
            lStage = 0;
            LearnerCorners++; LStatCorners++;
            if (lMistake) { if (lNeeded == 1) LStatWrong++; else if (lNeeded == 2) LStatHalfMiss++; else LStatStray++; }
        }

        int inner = SideFacing(cube, corner.outgoingDirection.normalized);
        // An obstacle still ahead on this leg that blocks the turn face: hold the safe face until it is passed (as SteerCorner).
        if (FindObstacleAhead(cube, out Vector3 obstaclePoint, out int obstacleMask, out _) && inner >= 0 &&
            (obstacleMask & (1 << inner)) != 0 && Vector3.Dot(obstaclePoint - corner.position, cube.forward) < 0f) return;

        if (lStage == 0)
        {
            if (Time.time - lArmedAt < lRt) return;
            if (inputQueue.Count > 0 || player.IsRevolving) return;
            lStage = 1; lLastAction = Time.time;
            int now = PressesToInnerFace(corner, out _);
            if (now == 0) { if (lMistake) player.SimulateTap(LRand() < 0.5 ? -1 : 1); return; }   // a stray tap
            if (now == 1)
            {
                int dir = player.TapDirectionToReach(inner);
                if (dir == 0) dir = 1;
                player.SimulateTap(lMistake ? -dir : dir);                                         // the wrong half
                if (report) AddTrace($"LEARNER tap {(lMistake ? "WRONG" : "ok")} rt={lRt:F2}");
                return;
            }
            int d = LRand() < 0.5 ? -1 : 1;                                                       // a half turn: tap, tap
            player.SimulateTap(d);
            if (!lMistake) { lStage = 2; lDoubleDir = d; lDoubleAt = Time.time + 0.10f; }         // a mistake = one tap only
            return;
        }

        // Acted: a person sees the cube on the wrong face and fixes it, a reaction later.
        if (Time.time - lLastAction < 0.6f * LearnerRtMean) return;
        if (inputQueue.Count > 0 || player.IsRevolving) return;
        int presses = PressesToInnerFace(corner, out _);
        if (presses == 0) return;
        if (!lFixed && !lMistake && lNeeded > 0) LStatMapMismatch++;   // a right-half tap that did not land on the turn face
        lFixed = true;
        LStatFixes++;
        lLastAction = Time.time;
        if (presses == 1)
        {
            int dir = player.TapDirectionToReach(inner);
            player.SimulateTap(dir == 0 ? 1 : dir);
        }
        else
        {
            int d = LRand() < 0.5 ? -1 : 1;
            player.SimulateTap(d);
            lStage = 2; lDoubleDir = d; lDoubleAt = Time.time + 0.10f;
        }
    }
}
