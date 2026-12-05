using System;
using UnityEngine;

/// <summary>
/// SCENE 3.12 DIFFICULTY SELECTOR (temporary / removable). The whole feature lives in Assets/Scene312/Difficulty plus
/// three small hooks marked "3.12 difficulty modes": Adaptive311.Filter / AppliesInFreefall (Level311.cs), one line in
/// SkillProfile311.ApplyFor, and TierMods311.durScale / obstacleSpeed read by Scene311DifficultyProfile. To remove the
/// selector: delete this folder and the Filter line in SkillProfile311 (the rest reads as "no change").
///
/// Difficulty is one number D, 0 (gentlest) .. 10 (Ultra). Medium = 5 = the authored 3.12 numbers (the old Average).
/// Easy / Medium / Hard / Ultra are fixed D; Auto picks D per player (AutoDifficulty312).
/// </summary>
public enum DifficultyMode312 { Auto, Easy, Medium, Hard, Ultra }

public static class DifficultySettings312
{
    const string Key = "difficulty312.mode";

    public static event Action<DifficultyMode312> Changed;

    public static DifficultyMode312 Mode
    {
        get => (DifficultyMode312)Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, 4);
        set
        {
            if (value == Mode) return;
            PlayerPrefs.SetInt(Key, (int)value);
            PlayerPrefs.Save();
            Changed?.Invoke(value);
        }
    }

    // The D of each fixed mode; Remote Config (RemoteTuning mode_easyD ... mode_ultraD) can move them, never across a neighbour.
    public static float FixedLevel(DifficultyMode312 m) =>
        m == DifficultyMode312.Easy ? RemoteTuning.Float("mode_easyD", 2.5f, 0f, 4f)
        : m == DifficultyMode312.Hard ? RemoteTuning.Float("mode_hardD", 7.5f, 6f, 9f)
        : m == DifficultyMode312.Ultra ? RemoteTuning.Float("mode_ultraD", 10f, 8.5f, 10f)
        : RemoteTuning.Float("mode_mediumD", 5f, 3.5f, 6.5f);

    public static string Name(DifficultyMode312 m) => m.ToString().ToUpperInvariant();

    /// <summary>The fixed mode an Auto D is closest to (EASY / MEDIUM / HARD / ULTRA): how Auto reads this player.</summary>
    public static string BandName(float d) =>
        d < 3.75f ? "EASY" : d < 6.25f ? "MEDIUM" : d < 8.75f ? "HARD" : "ULTRA";

    public static string Blurb(DifficultyMode312 m)
    {
        switch (m)
        {
            case DifficultyMode312.Auto: return "Learns how you play, adjusts every level";
            case DifficultyMode312.Easy: return "Slower, longer legs, calm obstacles";
            case DifficultyMode312.Medium: return "The game as designed";
            case DifficultyMode312.Hard: return "Faster, quicker obstacles - x1.2 coins & diamonds";
            default: return "Fastest, tightest - x1.5 coins & diamonds";
        }
    }

    /// <summary>Coin and diamond multiplier for legs laid in this mode (DifficultyBonus312). Auto / Easy / Medium: none.</summary>
    public static float RewardMultiplier(DifficultyMode312 m) =>
        m == DifficultyMode312.Ultra ? 1.5f : m == DifficultyMode312.Hard ? 1.2f : 1f;
}

/// <summary>
/// D (0..10) -> the profile's modifiers. Five anchor rows (D 0, 2.5, 5, 7.5, 10), interpolated. Every row stays
/// humanly playable: the profile still clamps T_human to absoluteFloor1/2 (0.38 s / 0.45 s) and every leg to
/// MinLegSeconds, speed is capped at x1.25 and obstacle sliders at x1.35 in the profile.
/// </summary>
public static class DifficultyCurve312
{
    //                              D=0    2.5    5     7.5    10
    static readonly float[] Speed = { 0.82f, 0.91f, 1.00f, 1.07f, 1.14f };   // forward speed x
    static readonly float[] Dur = { 1.28f, 1.13f, 1.00f, 0.92f, 0.86f };   // leg length x (cubes = speed x seconds)
    static readonly float[] Obst = { 0.65f, 0.82f, 1.00f, 1.14f, 1.28f };   // obstacle slider speed x
    static readonly float[] Budget = { 0.62f, 0.80f, 1.00f, 1.10f, 1.20f };   // hazard budget x
    static readonly float[] THum = { 0.14f, 0.07f, 0.00f, -0.025f, -0.045f }; // reaction window + s
    static readonly float[] Rescue = { 0.05f, 0.025f, 0.00f, -0.01f, -0.02f };
    static readonly float[] Stations = { -3f, -1.5f, 0f, 1f, 2f };
    static readonly float[] Boost = { -0.35f, -0.15f, 0f, 0.10f, 0.20f };
    static readonly float[] Decoys = { 0.40f, 0.70f, 1.00f, 1.15f, 1.30f };
    static readonly float[] Release = { 3f, 1.5f, 0f, 0f, 0f };
    static readonly float[] Shield = { 1.7f, 1.3f, 1.0f, 0.9f, 0.75f };

    static float At(float[] a, float d)
    {
        float x = Mathf.Clamp(d, 0f, 10f) / 2.5f;
        int i = Mathf.Min(Mathf.FloorToInt(x), a.Length - 2);
        return Mathf.Lerp(a[i], a[i + 1], x - i);
    }

    /// <summary>The modifiers at D, keeping the skill model's weak-spot flags (Auto) from `from`.</summary>
    public static TierMods311 ModsAt(float d, TierMods311 from, bool keepWeakSpots)
    {
        var m = TierMods311.Average;
        m.tier = (Mathf.Clamp(d, 0f, 10f) - 5f) / 2.5f;    // -2 .. +2, as the 3.11 overlay reads it
        m.mercyStep = from.mercyStep;
        m.speed = At(Speed, d);
        m.durScale = At(Dur, d);
        m.obstacleSpeed = At(Obst, d);
        m.budget = At(Budget, d);
        m.tHumanAdd = At(THum, d);
        m.rescueAdd = At(Rescue, d);
        m.rescueCap = from.rescueCap > 0f ? Mathf.Max(from.rescueCap, 0.12f + Mathf.Max(0f, m.rescueAdd)) : 0.15f;
        m.rescueMin = from.rescueMin;
        m.stationsAdd = Mathf.RoundToInt(At(Stations, d));
        m.stationsMin = from.stationsMax > 0 ? Mathf.Min(from.stationsMin, d < 2.5f ? 3 : from.stationsMin) : 1;
        m.stationsMax = from.stationsMax > 0 ? from.stationsMax : 10;
        m.boostLength = 1f + At(Boost, d);
        m.decoys = At(Decoys, d);
        m.releaseAdd = Mathf.RoundToInt(At(Release, d));
        m.shieldFreq = At(Shield, d);
        m.finaleGlide = d <= 3.75f;
        if (keepWeakSpots)
        {
            m.weakDecoy = from.weakDecoy; m.weakBoost = from.weakBoost; m.weakRunway = from.weakRunway;
            m.weakSlowMo = from.weakSlowMo; m.weakTwoRoll = from.weakTwoRoll;
            // a weak feature is never harder than the Easy-side value
            float easier = Mathf.Min(d, 3.5f);
            if (m.weakDecoy) m.decoys = Mathf.Min(m.decoys, At(Decoys, easier));
            if (m.weakBoost) m.boostLength = Mathf.Min(m.boostLength, 1f + At(Boost, easier));
            if (m.weakRunway) m.stationsAdd = Mathf.Min(m.stationsAdd, Mathf.RoundToInt(At(Stations, easier)));
        }
        return m;
    }
}
