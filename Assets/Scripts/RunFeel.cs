using UnityEngine;

/// <summary>The 0..1 run speed the character scripts map their motion by (hair, capes, props, lights).</summary>
public static class RunFeel
{
    /// <summary>The regular runner's speed, else a curve quest's stand-in's (RunStandIn), else the shop's value.
    /// idle = while not moving (ready screen, pause, dead).</summary>
    public static float Speed01(CubeRailRunner runner, RunStandIn standIn, float fastSpeed, float idle, float shop)
    {
        float fast = Mathf.Max(1f, fastSpeed);
        if (runner != null) return runner.IsRunning && !runner.IsGameOver ? Mathf.Clamp01(runner.forwardSpeed / fast) : idle;
        if (standIn != null) return standIn.IsRunning && !standIn.IsGameOver ? Mathf.Clamp01(standIn.forwardSpeed / fast) : idle;
        return shop;
    }
}
