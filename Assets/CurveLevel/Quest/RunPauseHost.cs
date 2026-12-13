using System;
using UnityEngine;

namespace CurveLevel.Quest
{
    /// <summary>
    /// The regular levels' pause for a scene that has no main-game runner (the curve quests). The scene says when a pause may
    /// happen and what RESTART / MENU do; the main game (CurveQuestHost.AttachPause -> PauseController.CreateExternal) brings the
    /// SAME pause as the regular levels - the Hud36 pause button, the PAUSED / TAP TO CONTINUE / RESTART / MENU screen with the
    /// music + sound toggles, the slowed 3-2-1 back in - and fills in the controls at the bottom.
    /// </summary>
    public abstract class RunPauseHost
    {
        /// <summary>TMP fonts for the pause screen (this assembly has no TextMeshPro reference).</summary>
        public UnityEngine.Object bigFont, labelFont;

        /// <summary>Running and alive (not in the finale, not on a card).</summary>
        public abstract bool CanPause { get; }
        /// <summary>The pause button is on screen.</summary>
        public abstract bool ShowButton { get; }
        /// <summary>A death or the finale while counting back in: the count stops, time is normal at once.</summary>
        public abstract bool RunOver { get; }
        /// <summary>RESTART is offered (it costs a ticket).</summary>
        public abstract bool CanRestart { get; }
        /// <summary>The small line under RESTART.</summary>
        public abstract string RestartNote { get; }
        /// <summary>true: paused (time stopped, input off). false: TAP TO CONTINUE - the slowed 3-2-1 starts, input is live.</summary>
        public abstract void OnPaused(bool paused);
        /// <summary>RESTART (time is already back to normal).</summary>
        public abstract void OnRestart();
        /// <summary>MENU: bank what the run kept; the pause then fades to the map through MenuLoader, as the game's MENU does.</summary>
        public abstract void OnMenu();

        // ---- filled in by the main game when the pause is attached
        /// <summary>The touch is on the pause button (or the pause screen is up): the runner must not roll for it.</summary>
        public Func<Vector2, bool> BlocksTouch;
        /// <summary>As the pause button / TAP TO CONTINUE (tests).</summary>
        public Action Pause, Continue;
        /// <summary>0 playing, 1 paused, 2 counting back in.</summary>
        public Func<int> State;
    }
}
