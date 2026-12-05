using UnityEngine;

/// <summary>
/// Tuning for camera mode M ("preview", CameraParentRotator.ModeM.cs). Mode M is mode D (rail) with the changes below; every
/// D number it does not override still comes from the rig's CameraFeelProfile. Only the 3.14 scene's rig has one of these:
/// a rig without it never offers mode M (the M key does nothing there).
///
/// Speeds: "s" is the feel profile's speed fraction (0 = 11.9 u/s, 1 = 32 u/s). Times are seconds of travel at the
/// runner's current speed, so the same numbers fit short-leg and long-leg levels.
/// </summary>
[CreateAssetMenu(menuName = "Runner/Camera Mode M Profile", fileName = "CameraModeM")]
public class CameraModeMProfile : ScriptableObject
{
    [Header("Preview - what the player sees coming")]
    [Tooltip("Most upcoming corners the framing holds (each one with a peek of the leg after it, so its direction reads).")]
    [Range(1, 3)] public int previewCorners = 3;
    [Tooltip("A corner this many seconds away (or nearer) is fully part of the framing.")]
    public AnimationCurve cornerFullSeconds = AnimationCurve.Linear(0f, 2.8f, 1f, 2.6f);
    [Tooltip("... and it joins over this many seconds before that, so a new corner never steps the framing.")]
    public float cornerJoinSeconds = 1.2f;
    [Tooltip("Cubes of the leg after a corner that are framed with it (its direction).")]
    public float peekCubes = 4f;
    [Tooltip("The route this many seconds ahead of the runner is always framed (forward focus, for long legs).")]
    public float lookAheadSeconds = 1.6f;
    [Tooltip("Slide the frame toward the preview (route ahead + corners). Off (default): D's slide (runner + imminent corner); the preview is shown by M's zoom. Measured 2026-12-02 (bot, 75 s each): the preview slide made the camera shake back and forth as the route ahead switched sides - shaky seconds/min level 2: 6.5 on vs 0 off (D 0); Moo: 15 on vs 0 off (D 4.7) - while off still kept most of the preview (level 2: 2+ corners readable 74% vs 77% on, D 66%; median 2.64 s ahead vs 2.67, D 2.40).")]
    public bool previewSlide = false;
    [Tooltip("Smooth time of the slide that brings the preview into the frame, seconds (D: 0.7).")]
    public float slideSmooth = 0.7f;
    [Tooltip("The slide frames the route ahead and the corners nearest first, each only while it fits in the frame together with everything nearer; it fades out over this many half-widths as it stops fitting. Never centring an overflowing set is what keeps the slide from swinging side to side on spirals (R, R, R).")]
    [Range(0.02f, 0.4f)] public float fitMargin = 0.15f;

    [Header("Lead - where the runner sits")]
    [Tooltip("The total lead (rail lead + lead room) saturates at this many half-screens (D: 0.30). 0.36 put the runner against its safe box on long / fast legs.")]
    [Range(0.1f, 0.6f)] public float leadMax = 0.30f;
    [Tooltip("The preview slide keeps the runner this many half-screens inside its safe box (sides) and the thumb / HUD limits (D: 0.05). Larger makes the slide chase the runner's zig-zag across the smoothed rail: tried 0.15, it pulsed the camera sideways in boosts.")]
    [Range(0.05f, 0.3f)] public float slideRunnerMargin = 0.05f;
    [Tooltip("In boost zig-zags and power autopilot (fast mode) use D's slide (runner + imminent corner) instead of the preview: those ~0.8 s legs flip the preview from side to side every leg and the camera pulsed sideways with it (Moo, boost: shake p95 0.53 in M vs 0.33 in D).")]
    public bool fastUsesDSlide = true;

    [Header("Zoom - stays in one band")]
    [Tooltip("Never tighter than this (ortho size).")]
    public float zoomFloor = 23.1f;
    [Tooltip("Never wider than this, by speed s (ortho size). The preview that does not fit is shown by the slide instead.")]
    public AnimationCurve zoomCap = AnimationCurve.Linear(0f, 28.5f, 1f, 31.5f);
    [Tooltip("Legs up to this many cubes are level-2 legs (level 2 lays 14-24): the cap is the plain zoomCap.")]
    public float shortLegCubes = 24f;
    [Tooltip("From this many cubes on (levels 3 and 8 lay 23-41), the cap is raised by longLegExtraZoom: in portrait an iso leg crosses the screen diagonally, so a long one cannot fit at the level-2 zoom.")]
    public float longLegCubes = 34f;
    [Tooltip("Ortho units the cap rises by on long legs (never past the feel profile's absoluteZoomCap).")]
    public float longLegExtraZoom = 2.5f;
    [Tooltip("Fit changes smaller than this share are ignored (no breathing).")]
    [Range(0f, 0.2f)] public float zoomHysteresis = 0.08f;
    [Tooltip("Fastest the zoom widens, ortho units per second.")]
    public float zoomWidenPerSecond = 1.8f;
    [Tooltip("Fastest the zoom tightens, ortho units per second.")]
    public float zoomTightenPerSecond = 0.6f;
    [Tooltip("Seconds after the last widening before the zoom may tighten.")]
    public float zoomTightenDelay = 2.5f;
    [Tooltip("Zoom SmoothDamp time, seconds.")]
    public float zoomSmooth = 1.3f;

    [Header("Rotation - slower, and never on top of another move")]
    [Tooltip("Least time a planned 90 degree turn takes, seconds (D: 2.1).")]
    public float rotSecondsPer90 = 2.4f;
    [Tooltip("Least time a planned 180 degree turn takes, seconds (D: 3.0).")]
    public float rotSecondsPer180 = 3.4f;
    [Tooltip("Peak yaw rate of a planned turn, degrees per second (D: 70).")]
    public float rotPeakDegPerSec = 55f;
    [Tooltip("A planned turn does not start - and one under way eases to a pause - while the obstacle-leg chase shot glides in or out (both would turn the view at once).")]
    public bool holdTurnsDuringChaseGlide = true;
    [Tooltip("While the obstacle-leg chase shot covers the live one, a planned turn starts only if the glide back afterwards stays under this many degrees; otherwise it waits and runs after the glide back at the normal rate.")]
    public float maxGlideBackSwing = 50f;
    [Tooltip("Seconds a paused turn takes to ease to a stop / back to speed.")]
    public float turnPauseEase = 0.3f;

    [Header("Safety net - softer")]
    [Tooltip("Safety-net correction smooth time, seconds (D: 0.12).")]
    public float netSmooth = 0.2f;
    [Tooltip("Seconds the net offset takes to fade back (D: 1.2).")]
    public float netRelease = 1.4f;

    [Header("Obstacle legs (ObstacleLegCamera, while mode M is on)")]
    [Tooltip("Glide into the chase shot on an S-curve (no jolt on the first frame) instead of D's ease-out, which starts at full speed.")]
    public bool smoothGlideIn = true;
    [Tooltip("The chase shot is never tighter than this share of the live shot's size. D lets it drop to the authored 22 while the live shot sits near 30: a ~27% zoom-in during the glide (measured 59%/s).")]
    [Range(0.5f, 1f)] public float chaseMinOfLive = 0.9f;
    [Tooltip("Fastest the glide into the chase shot may turn the view, degrees per second at its peak: a big swing (the live shot was mid-turn) gets a longer glide, up to twice the generator's. Measured in D: 239 deg/s on a 79 degree swing.")]
    public float chaseMaxYawRate = 90f;
    [Tooltip("... but the glide in never takes longer than this many times the generator's.")]
    [Range(1f, 4f)] public float chaseGlideInMaxScale = 3f;
    [Tooltip("While on the obstacle leg the chase shot drifts to the side of the leg the live shot is on (it sits chaseYawOffset off the leg, left or right). When the live shot turns under the chase (a planned turn finishing while hidden), the glide back is then the usual ~31 degrees, not ~59.")]
    public bool chaseFollowLive = true;
    [Tooltip("Fastest that drift turns the chase shot, degrees per second.")]
    public float chaseFollowMaxDegPerSec = 12f;
    [Tooltip("Smooth time of that drift, seconds.")]
    public float chaseFollowSmooth = 1.0f;
    [Tooltip("Longest the glide back may take, seconds (D: the generator's 0.55). It never eats into reserveBeforeCorner.")]
    public float glideOutSeconds = 0.95f;
    [Tooltip("Seconds of normal shot kept before the obstacle leg's exit corner.")]
    public float reserveBeforeCorner = 0.4f;
    [Tooltip("Chained obstacle legs (one straight into another): turn the chase shot over to the next leg in one move instead of gliding back out and in again.")]
    public bool chainChase = true;
    [Tooltip("Seconds the chase shot takes to turn over to a chained leg.")]
    public float chainTurnSeconds = 1.0f;
    [Tooltip("3.15 only: start the turn over to a chained leg BEFORE the corner, finishing at it, so the next leg is lined up before the player turns (else it starts once the runner is on the next leg).")]
    public bool chainPreTurn = true;
    [Tooltip("3.15: seconds before the corner the pre-turn starts (never before the last station is passed; the generator's chainPreTurnTail315 leaves that much clear run). Peak turn rate ~ 1.9 x 76 deg / this.")]
    public float chainPreTurnSeconds = 1.5f;
    [Tooltip("3.15: no pre-turn when less than this many seconds are left to the corner once the last station is passed (it would have to snap round): the turn then runs on the chained leg as before.")]
    public float chainPreTurnMinSeconds = 0.8f;
    [Tooltip("3.15: least time the rest of a pre-turn (and the anchor's step at the corner) takes once the runner is on the chained leg.")]
    public float chainPreTurnArriveSeconds = 0.3f;

    [Header("Fork shot (3.15 branches: both ways read before the choice, then back onto the one taken)")]
    [Tooltip("3.15: frame a waiting fork as a shot of its own (cue focus): the fork corner and a stretch of BOTH branches slide into the frame, the zoom may widen a little more, and the view leans a few degrees so the two branches open into a V instead of lying along one line.")]
    public bool forkShot = true;
    [Tooltip("The fork shot starts easing in this many seconds of travel before the fork corner ...")]
    public float forkShowSeconds = 3.2f;
    [Tooltip("... and is full from this many seconds before it until the runner has chosen.")]
    public float forkFullSeconds = 2.0f;
    [Tooltip("Seconds of each branch framed with the corner (its direction AND that it is a real leg), at the runner's speed ...")]
    public float forkPeekSeconds = 0.9f;
    [Tooltip("... but at least / at most this many cubes (and never past the branch's first leg).")]
    public Vector2 forkPeekCubes = new Vector2(5f, 13f);
    [Tooltip("Ortho units the zoom cap may rise by during the fork shot (never past the feel profile's absoluteZoomCap): an establishing pull-back.")]
    public float forkExtraZoom = 3f;
    [Tooltip("Most degrees the view leans so the two branches separate on screen (0 = no lean). Picked once per frame among small leans: the branches' screen directions as far apart as possible, neither heading down toward the runner and the thumbs, the least lean that does it.")]
    [Range(0f, 20f)] public float forkLeanMax = 10f;
    [Tooltip("Fastest that lean turns, degrees per second (slow: no shake).")]
    public float forkLeanRate = 7f;
    [Tooltip("Smooth time of the fork slide and lean, seconds.")]
    public float forkSmooth = 0.8f;
    [Tooltip("Seconds the fork shot takes to ease in once due.")]
    public float forkInSeconds = 0.7f;
    [Tooltip("Once the runner has chosen, seconds the fork shot takes to hand back to the normal shot (the merge onto the branch taken; the unchosen branch fades meanwhile).")]
    public float forkMergeSeconds = 1.4f;

    [Header("Vertical obstacle legs (3.15: no chase shot, the normal M shot looks further ahead)")]
    [Tooltip("On a climbing / diving obstacle leg the route this many seconds ahead is framed (instead of lookAheadSeconds), so the obstacles coming are in view.")]
    public float verticalObstacleLookAheadSeconds = 2.4f;
    [Tooltip("On a vertical obstacle leg the frame slides toward what is coming (the route ahead + corners) instead of D's slide: on a straight climb / dive it holds still, and the runner sits on the trailing side.")]
    public bool verticalObstaclePreviewSlide = true;
    [Tooltip("Seconds the vertical-leg framing takes to ease in and out.")]
    public float verticalObstacleEase = 0.6f;
    [Tooltip("Use the 3.12 exit framing after obstacle legs (a nudge + widen of the live shot toward the next corners). Off: M's own preview already frames those corners, and the two together kept the runner at the screen edge for most of the exit (60-89%) with the fastest pan shake of the run.")]
    public bool exitFraming = false;
    [Tooltip("Exit framing smooth time, seconds (D: 0.28).")]
    public float exitSmooth = 0.5f;
    [Tooltip("Most the exit framing may widen the live shot (D: 1.25). M's own preview already holds the next corners.")]
    [Range(1f, 1.6f)] public float exitMaxWiden = 1.12f;

    public float SpeedFraction(CameraFeelProfile P, float speed) => P != null ? P.SpeedFraction(speed) : 0.5f;
}
