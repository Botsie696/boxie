using UnityEngine;

/// <summary>
/// 3.15 death screen (added by LevelUnlockedUI): the quiet bookkeeping of a death - Game Center scores - and the rating prompt
/// right after a level-unlock celebration has played out (and the character gift, if one came with it).
/// </summary>
[DefaultExecutionOrder(1220)]
public class HappyMoments315 : MonoBehaviour
{
    RunnerHUD hud;
    DynamicPathGenerator gen;
    LevelUnlockedUI levelUI;
    bool panelWas, celebrating;
    float reviewAt = -1f;

    void Start()
    {
        var runner = FindFirstObjectByType<CubeRailRunner>();
        hud = runner != null ? runner.GetComponent<RunnerHUD>() : null;
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        levelUI = GetComponent<LevelUnlockedUI>();
        if (hud == null) enabled = false;
    }

    void Update()
    {
        bool up = hud.GameOverPanelRect != null && hud.GameOverPanelRect.gameObject.activeInHierarchy;
        if (up && !panelWas && gen != null) GameCenter315.ReportRun(gen.DisplayScore, SaveSystem.RealHighestCheckpoint);
        if (!up) { celebrating = false; reviewAt = -1f; }
        panelWas = up;
        if (!up) return;

        bool busy = (levelUI != null && levelUI.Busy) || StarterGift315.BlocksRestart || StarterGift315.Pending;
        if (levelUI != null && levelUI.Busy) celebrating = true;
        if (celebrating && !busy && reviewAt < 0f)
        {
            celebrating = false;
            if (!EndlessRun.Active && StoreReview315.Due(SaveSystem.RealHighestCheckpoint)) reviewAt = Time.unscaledTime + 0.7f;
        }
        if (reviewAt > 0f && Time.unscaledTime >= reviewAt)
        {
            reviewAt = -1f;
            if (!busy) StoreReview315.Ask("level_unlock_" + SaveSystem.RealHighestCheckpoint);
        }
    }
}
