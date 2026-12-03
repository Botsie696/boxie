using System.Reflection;
using UnityEngine;

/// <summary>
/// Scene 3.13 tutorial: makes the tutorial's yellow cues easier to see, without touching the shared tutorial code or
/// assets (3.12's tutorial stays exactly as it is):
///   Style      a runtime copy of TutorialStyle (Resources/TutorialStyle) is made the active one for this scene: a
///              brighter, larger roll arc and arrow head round the runner, brighter and larger enhanced chevrons,
///              shown earlier before the corner, a more solid ghost thumb, and (hideLane) no thin lane strip under the
///              chevrons: the arrows alone. The original is put back when the scene goes.
///   Chevrons   the game's own yellow corner chevrons (TurnFaceArrows) breathe (glow) and hover off the face while
///              the help is on, and never drop as dim between their chase pulses. Base values put back when off.
/// </summary>
public class Tut313Emphasis
{
    static readonly FieldInfo FActive = typeof(TutorialStyle).GetField("active", BindingFlags.Static | BindingFlags.NonPublic);

    readonly TutorialStyle original, copy;
    readonly TurnFaceArrows arrows;
    readonly float baseGlow, baseLift, baseMin;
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
            copy.arcIntensity = Mathf.Min(4f, original.arcIntensity * 1.5f);
            copy.arcWidth = original.arcWidth * 1.35f;
            copy.arrowWidth = original.arrowWidth * 1.35f;
            copy.arrowLength = original.arrowLength * 1.35f;
            copy.arcBehindAlpha = Mathf.Max(original.arcBehindAlpha, 0.5f);
            copy.thumbAlpha = Mathf.Max(original.thumbAlpha, 0.8f);
            copy.thumbRestAlpha = Mathf.Max(original.thumbRestAlpha, 0.5f);
            copy.edgeGlowMaxAlpha = Mathf.Max(original.edgeGlowMaxAlpha, 0.5f);
            var b = copy.chevrons;   // a [Serializable] class: Instantiate gave the copy its own
            b.intensityMultiplier = original.chevrons.intensityMultiplier * 2f;
            b.scaleMultiplier = original.chevrons.scaleMultiplier * 1.3f;
            b.showSeconds = Mathf.Max(original.chevrons.showSeconds, 4f);
            if (hideLane) b.laneIntensity = 0f;
            FActive.SetValue(null, copy);
        }

        // ---- the chevrons
        arrows = gen != null ? gen.GetComponent<TurnFaceArrows>() : null;
        if (arrows != null)
        {
            baseGlow = arrows.glowIntensity;
            baseLift = arrows.lift;
            baseMin = arrows.minBrightness;
        }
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
        float t = Time.unscaledTime;
        float breathe = 0.5f + 0.5f * Mathf.Sin(t * 3.4f);
        arrows.glowIntensity = baseGlow * Mathf.Lerp(1f, 1.6f + 0.45f * breathe, strength);
        arrows.minBrightness = Mathf.Lerp(baseMin, Mathf.Max(baseMin, 0.8f), strength);
        arrows.lift = baseLift + strength * cubeSize * (0.1f + 0.07f * Mathf.Sin(t * 2.2f));
    }

    void Restore()
    {
        driven = false;
        if (arrows == null) return;
        arrows.glowIntensity = baseGlow;
        arrows.lift = baseLift;
        arrows.minBrightness = baseMin;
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
