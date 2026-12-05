using System.Reflection;
using UnityEngine;

/// <summary>
/// Scene 3.13 tutorial (and the lessons added at run time in 3.14 / 3.15): the tutorial's look, without touching the
/// shared tutorial code or assets (3.12's tutorial stays exactly as it is):
///   Style      a runtime copy of TutorialStyle (Resources/TutorialStyle) is made the active one for this scene: a
///              clearer roll arc round the runner, a more solid ghost thumb, slightly larger corner chevrons shown a little
///              earlier, and (hideLane) no lane strip under them. The original is put back when the scene goes.
///   Chevrons   2026-12-04 (user: "the yellow arrows are too bright so you can't understand them - keep them normal,
///              just more animated, like 'this way, this way'"): the game's own chevrons keep their NORMAL brightness
///              and instead march toward the corner and on round it (TurnFaceArrows.flowAmount), hovering a hair off
///              the face. Base values put back when off.
/// </summary>
public class Tut313Emphasis
{
    static readonly FieldInfo FActive = typeof(TutorialStyle).GetField("active", BindingFlags.Static | BindingFlags.NonPublic);

    readonly TutorialStyle original, copy;
    readonly TurnFaceArrows arrows;
    readonly float baseLift;
    bool driven;

    public Tut313Emphasis(DynamicPathGenerator gen, bool hideLane)
    {
        // ---- the style copy (TutorialManager and its UI read TutorialStyle.Active when they start, after this)
        if (FActive != null)
        {
            original = TutorialStyle.Active;
            copy = Object.Instantiate(original);
            copy.name = original.name + " (3.13)";
            copy.hideFlags = HideFlags.DontSave;
            copy.arcIntensity = Mathf.Min(3f, original.arcIntensity * 1.2f);
            copy.arcWidth = original.arcWidth * 1.25f;
            copy.arrowWidth = original.arrowWidth * 1.25f;
            copy.arrowLength = original.arrowLength * 1.25f;
            copy.arcBehindAlpha = Mathf.Max(original.arcBehindAlpha, 0.5f);
            copy.thumbAlpha = Mathf.Max(original.thumbAlpha, 0.8f);
            copy.thumbRestAlpha = Mathf.Max(original.thumbRestAlpha, 0.5f);
            copy.edgeGlowMaxAlpha = Mathf.Max(original.edgeGlowMaxAlpha, 0.4f);
            var b = copy.chevrons;   // a [Serializable] class: Instantiate gave the copy its own
            b.intensityMultiplier = 1f;   // normal brightness: the motion does the work, not the glow
            b.scaleMultiplier = Mathf.Max(1f, original.chevrons.scaleMultiplier) * 1.1f;
            b.chaseMultiplier = 1f;
            b.showSeconds = Mathf.Max(original.chevrons.showSeconds, 4f);
            b.laneIntensity = hideLane ? 0f : Mathf.Min(original.chevrons.laneIntensity, 0.3f);
            FActive.SetValue(null, copy);
        }

        // ---- the chevrons
        arrows = gen != null ? gen.GetComponent<TurnFaceArrows>() : null;
        if (arrows != null) baseLift = arrows.lift;
    }

    /// <summary>Per frame, before the chevrons' LateUpdate. strength 0 = the scene's own look.</summary>
    public void Tick(float strength, float cubeSize)
    {
        if (arrows == null) return;
        if (strength <= 0.001f)
        {
            if (driven) Restore();
            return;
        }
        driven = true;
        arrows.flowAmount = Mathf.Clamp01(strength);
        arrows.lift = baseLift + strength * cubeSize * 0.04f;
    }

    void Restore()
    {
        driven = false;
        if (arrows == null) return;
        arrows.flowAmount = 0f;
        arrows.lift = baseLift;
    }

    public void Dispose()
    {
        if (driven) Restore();
        if (FActive != null && copy != null)
        {
            if ((Object)FActive.GetValue(null) == copy) FActive.SetValue(null, original);
            Object.Destroy(copy);
        }
    }
}
