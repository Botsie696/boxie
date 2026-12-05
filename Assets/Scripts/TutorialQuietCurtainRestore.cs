using UnityEngine;

/// <summary>
/// TutorialQuietCurtain's other half: at the very start of every frame, before any other script's Update, it puts back the
/// alpha and positions the canvases' own scripts set, so they never see the curtain - it is only on the drawn frame.
/// (Its own file and class so the execution order is honoured.)
/// </summary>
[DefaultExecutionOrder(-32000)]
public class TutorialQuietCurtainRestore : MonoBehaviour
{
    [System.NonSerialized] public TutorialQuietCurtain curtain;

    void Update()
    {
        if (curtain != null) curtain.Restore();
    }
}
