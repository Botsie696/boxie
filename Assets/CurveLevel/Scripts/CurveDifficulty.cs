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
        /// <summary>A continuous row between the four modes (0 = EASY .. 3 = ULTRA), or -1 to use <see cref="mode"/>. The rescue
        /// quest sets it from the main game's D (Auto's learned level, read only) with <see cref="UseD"/>.</summary>
        [NonSerialized] public float row = -1f;
        /// <summary>Rescue quest extras on top of the row (2026-12-12 harder quests, CurveGame.Quest): leg seconds x, the reaction
        /// budget + (never under the absolute floors), the obstacle budget x. 1 / 0 / 1 = the row as it is.</summary>
        [NonSerialized] public float legSecondsX = 1f, tHumanExtra = 0f, budgetX = 1f;
        /// <summary>Rescue quest fast start (2026-12-12, CurveGame.QuestFastStart): a run of `runLegs` legs starts at the speed the
        /// climb had `startShare` of the way through it (0.5 = its halfway speed) and still reaches the same speed on its last leg
        /// (the climb in between is squeezed, never steeper at the end). 0 = off (the endless level, the old quests).</summary>
        [NonSerialized] public float startShare = 0f;
        [NonSerialized] public int runLegs = 0;

        /// <summary>Plays at difficulty D (0..10, 3.12 scale: EASY 2.5, MEDIUM 5, HARD 7.5, ULTRA 10; under 2.5 = EASY).</summary>
        public void UseD(float d) { row = Mathf.Clamp(d / 2.5f - 1f, 0f, 3f); }

        float R => row >= 0f ? Mathf.Clamp(row, 0f, 3f) : Mathf.Clamp((int)mode, 0, 3);
        static float At(float[] a, float r) { int i = Mathf.Min(2, Mathf.FloorToInt(r)); return Mathf.Lerp(a[i], a[i + 1], r - i); }

        //                                         EASY   MEDIUM  HARD    ULTRA   (DifficultyCurve312 rows D 2.5 .. 10)
        static readonly float[] SpeedX = { 0.91f, 1.00f, 1.07f, 1.14f };
        static readonly float[] DurX = { 1.13f, 1.00f, 0.92f, 0.86f };
        static readonly float[] BudgetX = { 0.80f, 1.00f, 1.10f, 1.20f };
        static readonly float[] THumanAdd = { 0.07f, 0.00f, -0.025f, -0.045f };
        static readonly float[] RescueAdd = { 0.025f, 0.00f, -0.01f, -0.02f };

        /// <summary>Forward speed on leg `leg` (u/s).</summary>
        public float SpeedForLeg(int leg)
        {
            float share = Mathf.Clamp01(startShare);
            // fast start: run leg 0..runLegs maps onto the old climb's legs share*runLegs..runLegs (same top, higher floor)
            float x = share > 0f && runLegs > 0 ? share * runLegs + leg * (1f - share) : leg;
            x += Mathf.Max(0, startSpeedLeg);
            float v = x < holdLegs ? vStart : vStart + (vCap - vStart) * (1f - Mathf.Exp(-(x - holdLegs) / Mathf.Max(1f, tau)));
            return v * At(SpeedX, R);
        }

        public float StartSpeed => SpeedForLeg(0);
        public float CapSpeed => vCap * At(SpeedX, R);

        /// <summary>Seconds leg `leg` lasts (straight + bend), r01 picks inside the phase's range.</summary>
        public float LegSeconds(int leg, float r01)
        {
            Vector2 r;
            if (leg <= phaseLegs.x) r = durOnboarding;
            else if (leg <= phaseLegs.y) r = Vector2.Lerp(durOnboarding, durRamp, Smooth(leg, phaseLegs.x, phaseLegs.y));
            else if (leg <= phaseLegs.z) r = Vector2.Lerp(durRamp, durMastery, Smooth(leg, phaseLegs.y, phaseLegs.z));
            else r = durFloor;
            return Mathf.Lerp(r.x, r.y, r01) * At(DurX, R) * Mathf.Clamp(legSecondsX, 0.6f, 1.5f);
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
            return Mathf.Max(rolls == 1 ? absoluteFloor1 : absoluteFloor2, t + At(THumanAdd, R) + tHumanExtra);
        }

        public float Rescue => Mathf.Max(0.02f, rescueSeconds + At(RescueAdd, R));
        public float ObstacleBudget => At(BudgetX, R) * Mathf.Clamp(budgetX, 0.5f, 2f);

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
