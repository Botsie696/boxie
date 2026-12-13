using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// The worn character's run in a curve side quest (2026-12-12): fills RunStandIn from the curve runner it rides, so a
    /// shop character there moves as it does on the regular levels (speed, landings, the eye to the next turn). Added by
    /// CurveRunner.Wear on the wrapper CurveQuestHost.SpawnRunner makes, before that wrapper wakes up, so the character
    /// scripts find it in their Awake / Start. Runs before their LateUpdate.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class CurveRunStandIn : RunStandIn
    {
        CurveRunner runner;
        float lastS;
        int coins;
        bool hooked;

        void LateUpdate()
        {
            if (runner == null)
            {
                runner = GetComponentInParent<CurveRunner>();
                if (runner == null) return;
                runner.RollLanded += Land;
                runner.Rolled += OnRolled;
                runner.CoinTaken += OnCoin;
                hooked = true;
                lastS = runner.S;
            }
            // moving = the runner covered ground this frame (ready screen, pause, the finale stop and death all hold it still)
            float s = runner.S;
            IsRunning = runner.Alive && s > lastS + 1e-4f;
            lastS = s;
            IsGameOver = !runner.Alive;
            forwardSpeed = runner.Speed;

            CurveTrack track = runner.track;
            if (track == null) return;
            Piece p = track.PieceAt(s);
            if (p == null) return;
            p.Eval(Mathf.Clamp(s, p.s0, p.S1), out _, out Quaternion now);
            Ahead = now * Vector3.forward;
            Leg leg = track.LegOf(p);
            Piece bend = leg != null ? leg.bend : (p.isBend ? p : null);
            if (bend == null) { NextAhead = Ahead; ToCorner = float.PositiveInfinity; return; }
            bend.Eval(bend.S1, out _, out Quaternion after);
            NextAhead = after * Vector3.forward;
            ToCorner = p.isBend ? 0f : Mathf.Max(0f, bend.s0 - s);
        }

        void OnDestroy()
        {
            if (!hooked || runner == null) return;
            runner.RollLanded -= Land;
            runner.Rolled -= OnRolled;
            runner.CoinTaken -= OnCoin;
        }

        void OnRolled(int dir) => RaiseTap(dir);
        void OnCoin(Coin c) => RaiseCoin(++coins, transform.position);
    }
}
