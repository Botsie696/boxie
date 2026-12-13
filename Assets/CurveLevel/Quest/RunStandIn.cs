using System;
using UnityEngine;

/// <summary>
/// A run without the game's CubeRailRunner (the curve side quests, 2026-12-12): a shop character worn there reads its run
/// from this instead, so it moves as it does on the regular levels - hair / capes / props with the speed, a squash or a flick
/// on every landing, the eye down the leg swinging to the next turn. The character scripts look for it
/// (GetComponentInParent) only when they find no CubeRailRunner; with neither they play their shop idle.
/// Lives in the CurveQuest assembly (seen by the main game and the curve level); CurveLevel.CurveRunStandIn fills it.
/// </summary>
public abstract class RunStandIn : MonoBehaviour
{
    /// <summary>Moving on the track now (not on the ready screen, not paused, not dead).</summary>
    public bool IsRunning { get; protected set; }
    /// <summary>The run has ended in a death (the character is gone or going).</summary>
    public bool IsGameOver { get; protected set; }
    /// <summary>Forward speed, u/s (the regular runner's scale: ~12 at the start, 28 = flat out).</summary>
    public float forwardSpeed { get; protected set; }
    /// <summary>The way the run goes now (world).</summary>
    public Vector3 Ahead { get; protected set; } = Vector3.forward;
    /// <summary>The way it goes after the next turn (world).</summary>
    public Vector3 NextAhead { get; protected set; } = Vector3.forward;
    /// <summary>Distance to the next turn, units (infinity with none ahead).</summary>
    public float ToCorner { get; protected set; } = float.PositiveInfinity;

    /// <summary>A landing: each roll onto a new face ends here (the regular runner's Landed).</summary>
    public event Action Landed;
    protected void Land() => Landed?.Invoke();

    /// <summary>A roll has started (the regular runner's TapTaken): +1 / -1 round the beam.</summary>
    public event Action<int> Tapped;
    protected void RaiseTap(int dir) => Tapped?.Invoke(dir);

    /// <summary>A coin taken (the regular CoinCollector's CoinCollected): coins this run so far, and where.</summary>
    public event Action<int, Vector3> CoinTaken;
    protected void RaiseCoin(int count, Vector3 at) => CoinTaken?.Invoke(count, at);
}
