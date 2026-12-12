using System;
using UnityEngine;

namespace CurveLevel
{
    public enum CurveMode { Easy, Medium, Hard, Ultra }

    /// <summary>
    /// Speed and time budgets of the curve level, ported from 3.16 (Scripts/Difficulty/DifficultyProfile: hold + exponential
    /// speed per leg, leg seconds by phase, the T_human reaction floors, the pre-corner tap buffer, the late "close call"
    /// rescue) and the EASY / MEDIUM / HARD / ULTRA rows of Scene312/Difficulty/DifficultyCurve312 (D 2.5 / 5 / 7.5 / 10).
    /// Pure: the same leg always gives the same numbers, so the track can lay legs ahead at the speed they will be run at.
    /// Copied, not referenced: the curve level's assembly cannot see the main game's (and must not change it).
    /// </summary>
    [Serializable]
    public class CurveDifficulty
    {
        [Header("Speed per leg (3.16 DifficultyProfile section 4)")]
        [Tooltip("Speed on the opening legs, u/s (3.16: 11.9).")]
        public float vStart = 11.9f;
        [Tooltip("Speed the climb closes on, u/s (3.16: 32).")]
        public float vCap = 32f;
        [Tooltip("Legs per e-fold of the climb. 3.16 uses 90; the curve level climbs quicker.")]
        public float tau = 60f;
        [Tooltip("Legs held at vStart before the climb starts (3.16: 6).")]
        public int holdLegs = 4;
        [Tooltip("A run starts at the speed this leg of the climb has (0 = from vStart), then keeps climbing. Speed only: leg seconds, the reaction budgets and obstacles still count from the run's own leg 0.")]
        public int startSpeedLeg = 60;

        [Header("Leg seconds, straight + bend (3.16 section 4)")]
        public Vector2 durOnboarding = new Vector2(1.20f, 1.55f);
        public Vector2 durRamp = new Vector2(0.90f, 1.25f);
        public Vector2 durMastery = new Vector2(0.75f, 1.05f);
        public Vector2 durFloor = new Vector2(0.70f, 1.00f);
        [Tooltip("Onboarding ends / ramp ends / mastery ends (legs).")]
        public Vector3Int phaseLegs = new Vector3Int(15, 60, 150);

        [Header("Human time budget (3.16 section 3)")]
        [Tooltip("1-roll legs: seconds from landing on the leg to the latest roll: onboarding, end of ramp, end of mastery, floor.")]
        public Vector4 tHuman1 = new Vector4(0.90f, 0.55f, 0.40f, 0.38f);
        [Tooltip("2-roll legs (the opposite face), same four points.")]
        public Vector4 tHuman2 = new Vector4(1.00f, 0.65f, 0.48f, 0.45f);
        [Tooltip("0-roll legs: time to confirm 'stay'.")]
        public float tHuman0 = 0.35f;
        [Tooltip("No mode ever goes under these (3.16 absoluteFloor1/2).")]
        public float absoluteFloor1 = 0.38f, absoluteFloor2 = 0.45f;

        [Header("Fair corners (3.16 section 5)")]
        [Tooltip("A tap made on the right face this close before (or during) a bend is kept and played as the bend ends, for the next leg (3.16 preCornerBuffer).")]
        public float preBendBuffer = 0.15f;
        [Tooltip("A roll onto the right face that starts up to this long after the bend begins still counts (3.16 close-call rescue).")]
        public float rescueSeconds = 0.06f;

        [NonSerialized] public CurveMode mode = CurveMode.Medium;

        //                                         EASY   MEDIUM  HARD    ULTRA   (DifficultyCurve312 rows D 2.5 .. 10)
        static readonly float[] SpeedX = { 0.91f, 1.00f, 1.07f, 1.14f };
        static readonly float[] DurX = { 1.13f, 1.00f, 0.92f, 0.86f };
        static readonly float[] BudgetX = { 0.80f, 1.00f, 1.10f, 1.20f };
        static readonly float[] THumanAdd = { 0.07f, 0.00f, -0.025f, -0.045f };
        static readonly float[] RescueAdd = { 0.025f, 0.00f, -0.01f, -0.02f };

        int M => Mathf.Clamp((int)mode, 0, 3);

        /// <summary>Forward speed on leg `leg` (u/s).</summary>
        public float SpeedForLeg(int leg)
        {
            leg += Mathf.Max(0, startSpeedLeg);
            float v = leg < holdLegs ? vStart : vStart + (vCap - vStart) * (1f - Mathf.Exp(-(leg - holdLegs) / Mathf.Max(1f, tau)));
            return v * SpeedX[M];
        }

        public float StartSpeed => SpeedForLeg(0);
        public float CapSpeed => vCap * SpeedX[M];

        /// <summary>Seconds leg `leg` lasts (straight + bend), r01 picks inside the phase's range.</summary>
        public float LegSeconds(int leg, float r01)
        {
            Vector2 r;
            if (leg <= phaseLegs.x) r = durOnboarding;
            else if (leg <= phaseLegs.y) r = Vector2.Lerp(durOnboarding, durRamp, Smooth(leg, phaseLegs.x, phaseLegs.y));
            else if (leg <= phaseLegs.z) r = Vector2.Lerp(durRamp, durMastery, Smooth(leg, phaseLegs.y, phaseLegs.z));
            else r = durFloor;
            return Mathf.Lerp(r.x, r.y, r01) * DurX[M];
        }

        /// <summary>Seconds a human needs from landing on a leg to the latest roll for `rolls` rolls (0, 1 or 2).</summary>
        public float THuman(int rolls, int leg)
        {
            if (rolls <= 0) return tHuman0;
            Vector4 v = rolls == 1 ? tHuman1 : tHuman2;
            float t;
            if (leg <= phaseLegs.x) t = v.x;
            else if (leg <= phaseLegs.y) t = Mathf.Lerp(v.x, v.y, (leg - phaseLegs.x) / (float)Mathf.Max(1, phaseLegs.y - phaseLegs.x));
            else if (leg <= phaseLegs.z) t = Mathf.Lerp(v.y, v.z, (leg - phaseLegs.y) / (float)Mathf.Max(1, phaseLegs.z - phaseLegs.y));
            else t = v.w;
            return Mathf.Max(rolls == 1 ? absoluteFloor1 : absoluteFloor2, t + THumanAdd[M]);
        }

        public float Rescue => Mathf.Max(0.02f, rescueSeconds + RescueAdd[M]);
        public float ObstacleBudget => BudgetX[M];

        static float Smooth(int leg, int a, int b)
        {
            float t = Mathf.Clamp01((leg - a) / (float)Mathf.Max(1, b - a));
            return t * t * (3f - 2f * t);
        }

        // ------------------------------------------------------------------ the chosen mode

        const string ModeKey = "CurveLevel.Difficulty";
        const string MainGameModeKey = "difficulty312.mode";   // read only: Auto 0, Easy 1, Medium 2, Hard 3, Ultra 4

        /// <summary>The curve level's own choice, or (first time) the main game's difficulty setting (Auto plays MEDIUM).</summary>
        public static CurveMode LoadMode()
        {
            if (PlayerPrefs.HasKey(ModeKey)) return (CurveMode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey), 0, 3);
            int main = PlayerPrefs.GetInt(MainGameModeKey, 0);
            return main == 1 ? CurveMode.Easy : main == 3 ? CurveMode.Hard : main == 4 ? CurveMode.Ultra : CurveMode.Medium;
        }

        /// <summary>Saved under the curve level's own key only - the main game's setting is never written.</summary>
        public static void SaveMode(CurveMode m)
        {
            PlayerPrefs.SetInt(ModeKey, (int)m);
            PlayerPrefs.Save();
        }

        public static string Name(CurveMode m) => m.ToString().ToUpperInvariant();

        public static string Blurb(CurveMode m)
        {
            switch (m)
            {
                case CurveMode.Easy: return "slower, longer legs, more time to roll";
                case CurveMode.Hard: return "faster, shorter legs, more obstacles";
                case CurveMode.Ultra: return "fastest - for experts";
                default: return "the game as designed";
            }
        }
    }
}
