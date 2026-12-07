using UnityEngine;

/// <summary>
/// Tuning for camera mode K (3.15, CameraParentRotator.ModeK315.cs): mode M plus gentle helpers for the long-leg levels
/// after the Spice Route, each one only as much as the leg in front of the runner needs.
///
/// Why (measured 2026-12-05, bot, levels 2 / 10-18, Easy-Ultra): a corner can only be read once it and a few cubes of the
/// next leg are inside the portrait frame. Mode M shows a corner that appears mid-leg ~21 world units ahead (p10 17,
/// p90 27). Level 2 and the Spice Route show ~81% of their corners as the runner lands on the leg; levels 12-18 ~70%,
/// and the boosts there (fast mode, 1.4x: ~35-cube legs at ~42 u/s) as few as 7-10% when the zig-zag runs ACROSS the
/// portrait screen. Late corners there: 2 of 3 at zoom 30-33.5, under the 34 cap, because M's long-leg zoom extra only
/// reaches its full size on 34-cube legs; before them M already keeps the runner near its box edge (0.25-0.40).
///
/// "Need" (0..1) = how far the warning of the next corner in M, min(leg, mReach) / speed, falls under
/// targetWarningSeconds - slow modes (Easy) need little, Hard / Ultra / boosts the most.
/// The helpers, scaled by need:
///   1. zoom ramp   - M's long-leg zoom extra reaches its full size on shorter legs (the 25-30 cube legs of these levels);
///   2. runner box  - the runner may sit a little further back on the trailing side (more of the leg ahead fits), and the
///                    frame slides toward a corner that still does not fit, as far as that box allows;
///   3. boosts      - on zig-zag boosts the box opens further and the zoom may pass 34 a little (fast mode pulls back);
///   4. long-leg lean - OFF by default: every corner is a 90 degree turn, so a lean that helps one leg hurts the next
///                    and would have to sway every leg (tested: ~1 degree average, no gain).
/// Below fromLevel nothing changes: the rig runs mode M itself.
/// </summary>
[CreateAssetMenu(menuName = "Runner/Camera Mode K Profile", fileName = "CameraModeK")]
public class CameraModeKProfile : ScriptableObject
{
    [Header("Where")]
    [Tooltip("First level (1-based, by position in the 3.15 line-up) that uses K. 11 = Lantern Peaks, the first after the Spice Route.")]
    public int fromLevel = 11;
    [Tooltip("On EASY only: the first level that already gets K (6 = Blossom Vale; the user 2026-12-05: Medium-Ultra are fine there, Easy is not). 0 = off. Medium-Ultra start at fromLevel.")]
    public int easyFromLevel = 6;
    [Tooltip("The Spice Route (level fromLevel - 1) gets this share of K's helpers (0 = exactly mode M).")]
    [Range(0f, 1f)] public float levelBeforeShare = 0f;

    [Header("Need - how much help the leg in front needs")]
    [Tooltip("Seconds of warning a corner should have (it is readable this long before the runner reaches it).")]
    public float targetWarningSeconds = 1.15f;
    [Tooltip("Need rises from 0 to 1 as the warning falls this many seconds under the target.")]
    public float needSpanSeconds = 0.4f;
    [Tooltip("World units of a leg mode M frames ahead of the runner (measured 2026-12-05 on levels 10-18: a corner that shows up mid-leg becomes readable ~21 ahead, p10 17 / p90 27).")]
    public float mReach = 22f;
    [Tooltip("Legs shorter than this share of mReach show their corner as the runner lands: no need.")]
    [Range(0.5f, 1f)] public float shortLegShare = 0.85f;
    [Tooltip("Seconds before landing on the next leg that its need starts to count (prediction: the helpers are in place when it arrives).")]
    public float lookAheadSeconds = 1.6f;
    [Tooltip("Seconds the need takes to rise / to fall back (slow both ways: the look stays steady across a run of long legs).")]
    public float needRiseSeconds = 0.9f;
    public float needFallSeconds = 2.2f;

    [Header("1. Zoom ramp (M's long-leg extra, sooner)")]
    [Tooltip("At full need: legs up to this many cubes get M's plain cap (M: 24).")]
    public float shortLegCubes = 18f;
    [Tooltip("At full need: from this many cubes the cap has M's whole long-leg extra (M: 34; these levels lay 25-30).")]
    public float longLegCubes = 27f;

    [Header("2. Runner box + reach slide")]
    [Tooltip("Half-screen widths the runner's safe box widens by at full need (M: 0.45; the safety clamp and net follow it).")]
    [Range(0f, 0.15f)] public float runnerBoxExtra = 0.07f;
    [Tooltip("Lowest the runner may sit (half-screen heights below centre) for a corner above the frame. Never into the thumb band.")]
    [Range(0f, 0.5f)] public float runnerMaxDown = 0.25f;
    [Tooltip("Seconds of travel ahead a corner is reached for by the slide (further ones are left to M).")]
    public float slideCornerSeconds = 2.6f;
    [Tooltip("Smooth time of the reach slide, seconds.")]
    public float slideSmooth = 0.8f;

    [Header("3. Fast mode (zig-zag boosts)")]
    [Tooltip("On zig-zag boosts the need counts the boost speed (the long run-in to a boost gets the helpers). Power autopilot (no taps) gets none.")]
    public bool boostCounts = true;
    [Tooltip("Half-screen widths the runner's box widens by on a boost at full need (on top of runnerBoxExtra): a zig-zag running across the portrait screen needs the runner well back to show the next corner.")]
    [Range(0f, 0.3f)] public float boostBoxExtra = 0.12f;
    [Tooltip("Ortho units the zoom may pass M's cap (and absoluteZoomCap) by on a boost at full need: fast mode already pulls back.")]
    public float boostZoomExtra = 2f;
    [Tooltip("Outside boosts the zoom passes the cap only at full need AND this speed or more (u/s). 34.5: Ultra on levels 14-16 runs 32-34, so 33 opened it on half the run there (measured 12-05) - now boost-like speeds only: rare.")]
    public float rareZoomSpeed = 34.5f;
    [Tooltip("Ortho units it may pass the cap by then.")]
    public float rareZoomExtra = 1.5f;
    [Tooltip("Fastest that extra room opens / closes, ortho units per second (slow: not noticed).")]
    public float zoomRoomRate = 0.55f;
    [Tooltip("Seconds the boost share of the helpers takes to ease in / out (it starts this long before the boost, from the route).")]
    public float boostEaseSeconds = 0.8f;
    [Tooltip("Keep the boost zoom-out inside the cap the frame is planned with (M plans with the boosted size while the pose clamps it at the cap, so near the cap the framing thought it had more room than it showed).")]
    public bool boostZoomInsideCap = true;

    [Header("3b. Fast mode - turn before a zig-zag (user 2026-12-05: mixture of a capped boost leg + a camera turn)")]
    [Tooltip("Before a left/right zig-zag boost whose overall direction runs ACROSS (or down) the portrait screen, turn the view so it runs UP the screen: both boost legs then lie on the screen diagonals and every corner fits beside the runner (measured 12-05: across, a 36-cube boost leg is wider than the screen - ~10% of those corners readable at landing). Held through the boost; afterwards mode M's own yaw comes back. Staircases (up/down boosts) are left alone.")]
    public bool boostTurn = true;
    [Tooltip("Seconds a 90 degree boost turn takes (M's own planned turn: 2.4-2.45 s at 55 deg/s; this one peaks ~71 deg/s, mode D's rate - still a calm SmoothStep).")]
    public float boostTurnSecondsPer90 = 1.9f;
    [Tooltip("Seconds a 180 degree boost turn takes (a zig-zag running DOWN the screen).")]
    public float boostTurnSecondsPer180 = 2.8f;
    [Tooltip("The turn is planned to end this many seconds before the boost's first double-tap corner (the end of its long run-in leg).")]
    public float boostTurnLeadSeconds = 0.7f;
    [Tooltip("No turn if the view is already within this many degrees of the zig-zag's up-screen yaw.")]
    public float boostTurnMinDegrees = 20f;
    [Tooltip("Too late (another turn, a chase glide or a fork shot held it up): no turn if less than this share of the turn would fit before that corner - a turn into the zig-zag itself would be busier than none.")]
    [Range(0.3f, 1f)] public float boostTurnLateShare = 0.75f;

    [Header("4. Long-leg lean (off: see the class notes)")]
    [Tooltip("Most degrees the view leans (0 = off). The lean that fits the runner, the corner and the next leg's first cubes in the narrowest frame, with a small cost per degree.")]
    [Range(0f, 12f)] public float leanMax = 0f;
    [Tooltip("Fastest the lean turns, degrees per second.")]
    public float leanRate = 4f;
    [Tooltip("Smooth time of the lean, seconds.")]
    public float leanSmooth = 1.1f;
}
