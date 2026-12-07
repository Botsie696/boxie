using UnityEngine;

/// <summary>
/// When Endless (and the stars it wins) is offered. 2026-12-06 user: "lets not have endless mode selection until they
/// reach level 5" (12-05 it opened after Overgrown Ruins). Open once the player's level (RealHighestCheckpoint) is 5 -
/// the same for start-level A/B group B, since levels are positional. A level's Endless is still only offered on levels
/// already completed - never on the level you are on - so at level 5 it shows on levels 1-4. Before that nothing asks
/// for Endless: no pill, chip, stars or card button on the map, and the challenges and daily tasks hold no Endless task
/// (one handed out earlier and still untouched is swapped).
/// </summary>
public static class EndlessGate
{
    /// <summary>The level the player must reach (be on) before Endless opens.</summary>
    public const int OpensAtLevel = 5;

    /// <summary>Endless is open once the player has reached OpensAtLevel (`frontier` = their level).</summary>
    public static bool OpenAt(int frontier) => frontier >= OpensAtLevel;

    public static bool Open => OpenAt(SaveSystem.RealHighestCheckpoint);

    /// <summary>Endless on `level`: open, and that level completed (the player is past it).</summary>
    public static bool LevelOpen(int level) => Open && level >= 1 && level < SaveSystem.RealHighestCheckpoint;

    /// <summary>The level Endless suggests by default: the last one completed.</summary>
    public static int LatestLevel => Mathf.Max(1, SaveSystem.RealHighestCheckpoint - 1);

    /// <summary>Tasks that can only be done in Endless (stars come from Endless too).</summary>
    public static bool IsEndlessKind(ChallengeKind k) =>
        k == ChallengeKind.EndlessScoreLevels || k == ChallengeKind.EndlessScore || k == ChallengeKind.EndlessCoins
        || k == ChallengeKind.EndlessScoreOnLevel || k == ChallengeKind.EndlessRuns || k == ChallengeKind.StarsTotal;
}
