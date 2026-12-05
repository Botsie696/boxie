using UnityEngine;

/// <summary>
/// Replay goals: every level has three stars (FIVE when 3.15 is the build), earned by the level's ENDLESS best (the endless run in that world's look).
/// The bars come from the level's own length (legs between its door and the next one), so long levels ask for more:
///   one star   half the level's length
///   two stars  the level's length
///   three      twice the level's length
/// 3.15 - five stars, a gentler first step:  30% / 60% / 100% / 150% / 200% of the level's length.
/// Read by the journey map (stars under each level, the total in the top bar, the card's goals) and the 3.12 death screen
/// (an endless run shows how close it came to the next star). Nothing is saved here: the endless bests already are.
/// </summary>
public static class JourneyStars
{
    public static int Max => Scene315.InBuild ? 5 : 3;
    static readonly float[] Share3 = { 0.5f, 1f, 2f };
    static readonly float[] Share5 = { 0.3f, 0.6f, 1f, 1.5f, 2f };
    static float[] Share => Scene315.InBuild ? Share5 : Share3;

    /// <summary>Legs from the level's door to the next level's door (the last level: the set's spacing).</summary>
    public static int LevelLength(CheckpointSet set, int level)
    {
        if (set == null) return 50;
        int L = Mathf.Max(10, set.legsBetweenPortals);
        if (level >= 1 && level < set.Count) L = Mathf.Max(10, set.NominalLeg(level + 1) - set.NominalLeg(level));
        return L;
    }

    /// <summary>The endless score that earns star `star` (1..Max) on `level`, rounded to fives.</summary>
    public static int Threshold(CheckpointSet set, int level, int star)
    {
        int s = Mathf.Clamp(star, 1, Max);
        int prev = s > 1 ? Threshold(set, level, s - 1) : 0;   // each star asks for more than the one before
        return Mathf.Max(prev + 5, Mathf.RoundToInt(LevelLength(set, level) * Share[s - 1] / 5f) * 5);
    }

    /// <summary>The level's endless best (0 = never run endless there).</summary>
    public static int Best(int level) => PlayerPrefs.GetInt(EndlessRun.BestKey(GameLaunchRequest.GameScene, level), 0);

    /// <summary>Stars a score earns on a level (0..Max).</summary>
    public static int For(CheckpointSet set, int level, int score)
    {
        int n = 0;
        for (int s = 1; s <= Max; s++) if (score >= Threshold(set, level, s)) n = s;
        return n;
    }

    /// <summary>Stars earned on a level so far.</summary>
    public static int Earned(CheckpointSet set, int level) => For(set, level, Best(level));

    /// <summary>Stars earned over the first `levels` levels.</summary>
    public static int Total(CheckpointSet set, int levels)
    {
        int t = 0;
        for (int l = 1; l <= levels; l++) t += Earned(set, l);
        return t;
    }

    /// <summary>The next bar to beat with this score (0 = every star already).</summary>
    public static int NextThreshold(CheckpointSet set, int level, int score)
    {
        for (int s = 1; s <= Max; s++) { int t = Threshold(set, level, s); if (score < t) return t; }
        return 0;
    }

    // what the map last showed, so a new star can pop once (JourneyProgress.Prefix keeps tests off the real keys)
    static string SeenKey(int level) => JourneyProgress.Prefix + "SeenStars." + level;
    public static int Seen(int level) => PlayerPrefs.GetInt(SeenKey(level), -1);
    public static void SetSeen(int level, int stars) => PlayerPrefs.SetInt(SeenKey(level), stars);
}
