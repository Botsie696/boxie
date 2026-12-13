using CurveLevel.Quest;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CurveLevel
{
    /// <summary>
    /// Side quests: a haptic tap on every change of side (2026-12-12, user: "haptics when changing side isn't there on iOS or
    /// Android"). Before, only a cleared leg ticked (Haptics.Selection: the faintest kind - many Android phones barely play
    /// EFFECT_TICK), so a roll itself was silent in the hand. Now each roll the player starts (a tap; a double tap's flip)
    /// gives Haptics.LightImpact (iOS light impact / Android EFFECT_CLICK) through CurveQuestHost.HapticLight, which honours
    /// Settings > HAPTICS like every other game haptic. Quest runs only; never in the stress / probe simulations.
    /// Listens to CurveRunner.Rolled (the same event the roll sound plays on) from its own component, added at runtime to
    /// every CurveGame, so CurveGame.cs and the scenes are untouched.
    /// </summary>
    [DisallowMultipleComponent]
    public class CurveRollHaptics : MonoBehaviour
    {
        [Tooltip("Roll events closer together than this give one tap (no buzzing on a burst of queued rolls).")]
        public float minGapSeconds = 0.05f;

        CurveGame game;
        CurveRunner runner;
        float lastAt = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.IsValid()) return;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (CurveGame g in root.GetComponentsInChildren<CurveGame>(true))
                    if (g.GetComponent<CurveRollHaptics>() == null) g.gameObject.AddComponent<CurveRollHaptics>();
        }

        void OnEnable()
        {
            game = GetComponent<CurveGame>();
            runner = game != null ? game.runner : null;
            if (runner != null) runner.Rolled += OnRolled;
        }

        void OnDisable()
        {
            if (runner != null) runner.Rolled -= OnRolled;
            runner = null;
        }

        void OnRolled(int raw)
        {
            if (game == null || !game.questMode || game.Simulating || !runner.Alive) return;
            float now = Time.unscaledTime;
            if (now - lastAt < minGapSeconds) return;
            lastAt = now;
            CurveQuestHost.HapticLight?.Invoke();
        }
    }
}
