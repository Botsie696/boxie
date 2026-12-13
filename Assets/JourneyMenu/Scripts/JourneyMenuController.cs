using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Scene "JourneyMenu" (prototype main menu for 3.12): the levels as a journey up a winding map.
///
///   Map        a vertical, scrollable world. Every level owns a band of ground in its own colours (from its look) and a
///              node on a winding path of "cube dots" (the game's blocks seen from above). Cleared and current levels are
///              live windows onto their worlds (MenuDioramaRig: the first legs a real run lays there). The current level is
///              bigger, ringed by a turning portal rim, with the player's character as a map pin above it.
///   Next       the next level is the goal, and looks like a prize, not a disabled button: bigger than the levels around
///              it, its world seen clearly through glass behind a gold padlock, in a clearing of the fog's veil, a slow
///              sunburst behind it, its reward above it. A gold arc, lit dots and cracks in the lock (one per quarter) show
///              how far your best run got into the current level (JourneyProgress.Furthest, recorded in the game scene); the
///              closer it got, the livelier it gets (goal gradient). Words never say "% to go" (runs do not resume - a bare
///              62% read as a save point): the record flag says "BEST 62%", the next level's line "NEXT WORLD" / "SO CLOSE!"
///              (75%+), the card's bar "BEST 62%" with a tick, a better run "NEW BEST · 70%". Every few seconds a glint crosses its glass, the lock wiggles and
///              a light runs along the trail into it. The level after it stays quiet under the veil; further on the clouds
///              are thick: unexplored levels show only "?" (curiosity gap, fog of war).
///   Dock       a floating navigation bar: PLAY (the latest level, one tap) is a raised gold disc in its middle with a
///              "LEVEL 6" ribbon (what it plays); SHOP (the equipped character) and NO ADS on the left, CHALLENGES and
///              SETTINGS on the right (ENDLESS is built but hidden: showEndlessButton). DIFFICULTY is in Settings. Top bar:
///              BLOOP (with eyes), best score, stars, coins, diamonds, "?" (how to play), % explored.
///   Endless    once the player reaches level 5 (EndlessGate), and only on completed levels - never on the level you are
///              on: the last level completed has an "∞ ENDLESS" pill under its name, the other completed levels a small
///              ∞ chip; a one-time tip explains it the first time it shows. Stars too.
///   Card       hold a level (a ring fills round it as you hold): a card rises with its live world, name, state and
///              endless best; PLAY / ENDLESS, or for a locked level what opens it and how close you are. Tap = play.
///   Moments    a new level since the last visit: the pin walks the dots to it, the lock shatters, the fog rolls back, the
///              level reward flies into the coin pill. New progress: the new dots light one by one.
///   Launch     the level's world irises open from its node into the full screen, then 3.12 loads at that level.
///
/// Built in code at Awake like MainUi. It derives from MainMenuController only so the shop (ShopController, which looks
/// for a MainMenuController) works unchanged here: the base never builds (Unity calls only this class's Awake / Start /
/// Update) and its few private references the shop reads are pointed at this menu's objects (Bind). MainUi is untouched.
/// Every animation runs on unscaled time.
/// </summary>
public class JourneyMenuController : MainMenuController
{
    public const string SceneName = "JourneyMenu";

    [Header("Journey map")]
    [Tooltip("UI/JourneyFog: the fog of war over unexplored levels.")]
    public Shader fogShader;
    [Tooltip("Vertical distance between two levels on the map (reference px; the canvas is 1080 wide). ~290 shows 6 levels.")]
    public float levelSpacing = 290f;
    [Tooltip("How far the path swings left and right.")]
    public float waveAmplitude = 230f;
    [Tooltip("Dots on each stretch of path between two levels: the progress steps of the current level.")]
    [Range(4, 20)] public int dotsPerLevel = 8;
    public float nodeSize = 124f;
    public float currentNodeSize = 164f;
    [Tooltip("Where the current level sits in the visible map when it opens (0 = just above the dock, 1 = under the top bar).")]
    [Range(0.1f, 0.9f)] public float focusHeight = 0.7f;
    [Tooltip("How much the distances between levels vary (0 = all the same; 0.38 = about 0.8x to 1.2x): a map, not a ruler.")]
    [Range(0f, 0.6f)] public float spacingVariety = 0.38f;
    [Tooltip("How far the trail detours sideways between two levels (it always runs top to bottom).")]
    public float trailWander = 110f;

    [Header("World art (each level's own look as its patch of the map)")]
    [Tooltip("Resources/JourneyPostcards/Level_NN: baked from 3.12 by Tools > Journey Menu > Bake Level Postcards.")]
    public string postcardFolder = "JourneyPostcards";
    [Tooltip("UI/JourneyBand (Resources/JourneyBand): a world's band of the map, with an organic edge into the band above.")]
    public Shader bandShader;
    [Tooltip("How far a band's edge wanders around the seam between two levels (px).")]
    public float bandEdgeWander = 46f;
    [Tooltip("Softness of that edge (px). Small = a crisp cloud bank, large = a wash.")]
    public float bandEdgeSoftness = 14f;
    [Tooltip("Art brightness under the nodes (lower = calmer map, more readable).")]
    [Range(0.2f, 1f)] public float artBrightness = 0.74f;
    [Tooltip("Height of the bottom bar's zone (its bar + the raised PLAY): the map's open area starts above it.")]
    public float dockHeight = 250f;
    [Tooltip("Show ENDLESS in the bottom bar (outer right slot). Off for now: endless is still one tap away on a level's card.")]
    public bool showEndlessButton = false;
    [Tooltip("SETTINGS sits in the bottom bar next to CHALLENGES (outer right slot). Off = the old gear in the top bar.")]
    public bool settingsInNavBar = true;
    [Tooltip("Size of each level's live world (render target, reference px) and its render scale.")]
    public Vector2 previewPixels = new Vector2(1000f, 560f);
    [Range(0.25f, 1f)] public float previewRenderScale = 0.62f;
    [Range(1f, 2.5f)] public float previewPullBack = 1.3f;

    [Header("Journey feel")]
    [Tooltip("Seconds per dot when dots light up (new progress, the walk to a new level).")]
    public float dotStepSeconds = 0.05f;
    [Tooltip("Seconds the fog takes to roll back one level.")]
    public float revealSeconds = 1.25f;
    [Tooltip("This many or more levels unlocked since the last visit: the walk to each one runs fast (no coin burst per " +
             "level), then ONE banner and ONE big bonus - all their level rewards together - at the end.")]
    [Min(2)] public int rushFromLevels = 2;
    [Tooltip("How much faster the walk runs in a multi-level unlock (times).")]
    [Range(1f, 5f)] public float rushSpeed = 3f;

    [Header("Next level: the goal")]
    [Tooltip("Size of the next (locked) level's node: bigger than the levels around it, smaller than yours. It is where you " +
             "are going, so it should read right after your own level.")]
    public float nextNodeSize = 146f;
    [Tooltip("How dark the next level's world is inside its locked node (0 = clear glass; the old look was 0.42). Low = " +
             "players see what is waiting for them.")]
    [Range(0f, 0.6f)] public float nextTint = 0.14f;
    [Tooltip("Seconds between the next level's 'look at me' beats (a glint crosses its glass, its lock wiggles). Up to " +
             "45% shorter as you get closer.")]
    [Min(1f)] public float nextTeaseEvery = 3.4f;
    [Tooltip("How much the fog's veil thins around the next level (0 = none, 1 = clear): light on the next world.")]
    [Range(0f, 1f)] public float nextClearing = 0.75f;

    [Header("Journey colours")]
    public Color mapInk = new Color(0.025f, 0.035f, 0.08f, 1f);
    public Color gemColor = new Color(0.55f, 0.9f, 1f, 1f);
    public Color cardColor = new Color(0.07f, 0.085f, 0.16f, 0.985f);
    [Tooltip("Text on gold.")]
    public Color ink = new Color(0.13f, 0.08f, 0.02f, 1f);

    // ------------------------------------------------------------------ runtime

    // Next = the level after yours (lock, progress ring); Soon = the one after that (its world teased, no ring);
    // Locked = further on, uncharted ("?", under the clouds).
    enum State { Cleared, Current, Next, Soon, Locked, Open }

    class Node
    {
        public int index;
        public CheckpointProfile profile;
        public State state = State.Locked;
        public Vector2 pos;
        public bool labelLeft, hasView, visible;
        public Color ground, accent;
        public RectTransform rt, body, label;
        public RawImage view, art;
        public Texture2D still;   // the level's postcard, shown when it has no live world (no menu slice baked for it)
        public Image disc, tint, ring, dash, arc, arcTrack, halo, lockImg, check, tag;
        public TextMeshProUGUI number, title, sub, mystery;
        public float size, targetSize, appear, press, flash, shake, viewAlpha, arcShown, artAlpha;
        // the whole band of the map is the level's button (not just the circle)
        public RectTransform hit;
        public float areaPress;
        public bool flingAtDown;
        public Material bandMat;
        public Rect artUv;   // the postcard's crop for a 1080-wide band (landscape widens it: ApplyMapWidth)
        // replay goals (JourneyStars) above the node; the next level's reward chip
        public Image[] stars;
        public int starsShown;
        public float starPop;
        // 3.15: the level's ENDLESS, one tap from the map - a small infinity chip beside the number tag (child of rt, over the hit)
        public RectTransform endless;
        public Vector2 endlessHome;
        public bool endlessLeft;
        // 12-05: your level's ENDLESS says its name - a labelled pill under its name and line (the small chips beside the
        // cleared levels' tags mean the same thing; this one teaches it)
        public RectTransform endlessPill;
        // a ring that fills while a level is held (holding opens its card): you see the hold coming, so you find it
        public Image holdRing;
        public readonly System.Collections.Generic.List<JourneyNodeInput> inputs = new System.Collections.Generic.List<JourneyNodeInput>(2);
        public RectTransform reward;
        public Vector2 rewardHome;   // where the chip floats (body space): above the node, or nudged clear (RewardSpot)
        public Vector2 rewardAt;     // where it is now (glides to rewardHome)
        public bool rewardSnap;
        // the next level (the goal): a sunburst behind it, a glint across its glass, a sparkle on its lock, and cracks
        // that spread over the lock as you get closer (they are the lock that shatters when the level opens)
        public Image rays, shine, glint;
        public Image[] cracks;
        public int cracksShown;
        public float nextK, tease, crackPop;
    }

    const float W = 1080f;
    Node[] nodes;
    int count, frontier, openTo, shownFrontier;
    float shownProgress, bottomPad, contentH, fogLevel, fogBurst;

    Canvas cv;
    float homeScroll;
    RectTransform rootRt, safeRt, mapView, mapContent, artLayer, decorLayer, nodeLayer, labelLayer, farLabelLayer, pinLayer, fxLayer, overlayRt;
    // journey rail: every level as a tick on a slim line at the right edge, your place, the map's visible window, the finish
    RectTransform railRt, railWindow, railYou, railFill;
    Image[] railTicks;
    TextMeshProUGUI railYouText, railTotal;
    ScrollRect mapScroll;
    JourneyRegionsGraphic regions;
    JourneyPathGraphic path;
    RawImage fog;
    Material fogMat, cardFogMat;
    Image headDot;
    RectTransform headDotRt;
    // a light that runs from the head dot along the rest of the trail into the next level ("this way"), and the
    // clearing in the fog's veil that follows the next level
    Image trailSpark;
    Vector2 clearAt;
    float clearK;
    Vector2[] dotPos;
    Image[] sparkles;
    float[] sparkleSeed;
    // the map's shape: each level's height (index 1..count) and the trail's detour point between level s and s + 1
    float[] levelY;
    Vector2[] bendPos;
    RectTransform hitLayer;
    // the record flag planted on the trail where your furthest run ended; the ripple where a level's area is pressed
    RectTransform flagRt, flagCloth;
    float flagClothW = 96f;   // the pennant fits its words ("BEST 62%")
    TextMeshProUGUI flagText;
    Image rippleImg;
    float rippleT = -1f;
    // stars collected, under the title
    RectTransform starTotalRt;
    TextMeshProUGUI starTotalText;

    // top bar
    RectTransform topBarRt, coinPillRt, gemPillRt, coinIco, gemIconRt;
    TextMeshProUGUI titleText, bestText, exploredText, coinCount, gemText;
    CanvasGroup topBarGroup, dockGroup;
    readonly RectTransform[] pupils = new RectTransform[2];
    readonly Vector2[] pupilHome = new Vector2[2];
    float pupilRadius, blinkIn = 2.5f, blinkT = -1f;
    Vector2 look;

    // dock: the bottom navigation bar
    RectTransform dock, navBar, playRoot, chalRt, recenterRt, endlessDockRt;
    TextMeshProUGUI endlessCap, chalBadgeText, recenterText, noAdsCaption, noAdsMark;
    Image chalGlow, recenterArrow, playGlow, playShine;
    Image noAdsRing, noAdsSlash, noAdsSlashEdge, noAdsCrown;   // NO ADS slot: struck-through AD, or a gold crown once bought
    RawImage shopRaw;
    Image shopRingImg;

    // pin
    RectTransform pin, pinBody, pinShadow;
    // motes: little lights of the current world rising around its node
    RectTransform moteLayer;
    RectTransform[] motes;
    Image[] moteImgs;
    float[] moteSeed;
    RawImage pinFace;
    Vector2 pinAt;
    float pinHop = -1f;
    bool pinFollowsNode = true;

    // card
    RectTransform sheet, cardRt, cardPreview, cardBar, cardBarFill, cardPlayRt, cardEndlessRt;
    CanvasGroup sheetGroup;
    RawImage cardView, cardFog;
    Image cardTint, cardLock, cardChip, cardPlayImg;
    TextMeshProUGUI cardNum, cardName, cardChipText, cardInfo, cardPct, cardPlayLabel, cardPlaySub, cardEndlessLabel;
    Image[] cardStars;
    // 3.15: the DAILY button (rewards calendar + daily challenges) and the REMINDERS row in Settings
    DailyMenuButton315 dailyButton;
    System.Action reminderRefresh;
    Node cardNode;
    float sheetK, sheetTarget;

    // settings
    RectTransform settingsRt, resetSheet;
    TextMeshProUGUI diffValue;

    // moments
    Image flashImg, cover;
    RectTransform bannerRt;
    CanvasGroup bannerPlate;
    TextMeshProUGUI bannerText, bannerSub;
    float bannerT = -1f, bannerLife = 2f;
    RectTransform toastRt;
    CanvasGroup toastGroup;
    TextMeshProUGUI toastText;
    float toastT = -1f;

    // 12-05 final menu pass. Endless (and its stars) shows once the player reaches level 5, on completed levels only
    // (EndlessGate): a new player's map asks one thing, PLAY. When it first shows, a one-time tip points at the ENDLESS pill
    // of the level just completed. PLAY carries a "LEVEL 6" ribbon (what it plays).
    bool endlessOpen;
    RectTransform tipRt, tipPointer;
    CanvasGroup tipGroup;
    // the map keeps its place when the view changes size (a phone's safe area arriving late, a Game view resize, captures)
    float viewHSeen = -1f, insetSeenB = -1f, insetSeenT = -1f, focusMapY;
    // big screens held sideways (ScreenFit): the map keeps its 1080-wide column in the middle (levels, trail, labels) and
    // the ground, world art, fog and tap areas run out to the screen sides; mapW = the map's full width now
    float mapW = W, mapWSeen = -1f;
    Image[] sideShades;
    RectTransform settingsCard;
    float settingsCardH;

    bool busy, going;
    float coinsShown, shownGems, coinsPunch, gemPunch, t0;
    int lastCoins = int.MinValue, lastGems = int.MinValue;
    readonly System.Collections.Generic.Dictionary<Material, Material> shadowMats = new System.Collections.Generic.Dictionary<Material, Material>();

    // ------------------------------------------------------------------ lifetime

    void Awake()
    {
        Application.targetFrameRate = 60;
        Time.timeScale = 1f;
        SaveSystem.EnsureLoaded();
        checkpoints = StartLevelAB.Map(checkpoints);   // start-level A/B group B: the levels without level 1 (StartLevelAB)
        if (rig != null) rig.checkpoints = StartLevelAB.Map(rig.checkpoints);
        if (checkpoints == null || checkpoints.Count == 0) { Debug.LogError("[Journey] no checkpoint set."); enabled = false; return; }
        count = checkpoints.Count;
        frontier = Mathf.Clamp(SaveSystem.RealHighestCheckpoint, 1, count);
        openTo = Mathf.Clamp(SaveSystem.HighestCheckpoint, 1, count);
        shownFrontier = frontier;
        endlessOpen = EndlessGate.OpenAt(frontier);

        if (rig != null)
        {
            rig.bandReferencePixels = previewPixels;
            rig.renderScale = previewRenderScale;
            rig.pullBack = previewPullBack;
            rig.Build();
        }
        if (fogShader == null) fogShader = Shader.Find("UI/JourneyFog");

        BuildCanvas();
        BuildMap();
        BuildTopBar();
        BuildDock();
        BuildRail();
        if (Scene315.InBuild) BuildDailyButton();
        BuildCard();
        BuildSettings();
        BuildOverlay();
        if (Scene315.InBuild) BuildEndlessTip();

        // the shop (and anything else written for MainUi) reads these through MainMenuController
        Bind("canvas", cv);
        Bind("safe", safeRt);
        Bind("shopIconRaw", shopRaw);
        Bind("shopRing", shopRingImg);
        Bind("coinIconRt", coinIco);

        coinsShown = SaveSystem.Coins;
        shownGems = SaveSystem.Diamonds;
    }

    void Start()
    {
        t0 = Time.unscaledTime;
        Report315();
        StartCoroutine(Run());
    }

    // ------------------------------------------------------------------ 3.15: daily button, challenge GO, reports

    void BuildDailyButton()
    {
        // top-left, just under the title bar (where events live in mobile games); the caption says what waits
        float h = DailyMenuButton315.Disc + 70f;
        dailyButton = DailyMenuButton315.Create(safeRt, new Vector2(margin + 64f, -(topBarHeight + 4f + h * 0.5f)), titleFont, bodyFont,
            () => busy || going || Suspended || sheet.gameObject.activeSelf || settingsRt.gameObject.activeSelf || ChallengesPopup.IsOpen
                  || DifficultyPanel312.IsOpen || CharacterReveal315.IsOpen || ReminderPrompt315.IsOpen,
            GoFor);
    }

    // ------------------------------------------------------------------ the side quests' islands on the map (curve scenes)

    // One floating island per side quest (CurveQuest.Quests, one every ~3 levels: 2, 5, 8, 11, 14), out toward the map's
    // edge beside its level on a dotted spur: the world's emblem, a mystery bubble, its name, three ticket stubs. Each
    // opens once its level is cleared.
    void BuildRescueStop()
    {
        if (!CurveQuestMapNode.Allowed || count < 2) return;
        placedQuests.Clear();
        questSpots.Clear();
        foreach (CurveLevel.Quest.QuestDef d in CurveLevel.Quest.CurveQuest.Quests)
        {
            // a quest named after its level (Crimson, Toy Kingdom: their place moves with the start-level A/B) follows it there
            int idx = d.afterLevel - 1;
            if (!string.IsNullOrEmpty(d.host))
                for (int i = 0; i < count; i++)
                    if (nodes[i].profile != null && nodes[i].profile.displayName != null && nodes[i].profile.displayName.ToUpperInvariant().Contains(d.host)) { idx = i; break; }
            if (idx < 0 || idx >= count) continue;
            d.afterLevel = idx + 1;   // opens once that level is cleared
            Node host = nodes[idx];
            Vector2 spot = RescueSpot(host);
            placedQuests.Add(spot);
            questSpots[d.id] = spot;
            CurveQuestMapNode.Create(nodeLayer, d, spot, host.pos, currentNodeSize * 0.5f, titleFont,
                () => busy || going || Suspended || sheet.gameObject.activeSelf || settingsRt.gameObject.activeSelf || ChallengesPopup.IsOpen
                      || DifficultyPanel312.IsOpen || CharacterReveal315.IsOpen || ReminderPrompt315.IsOpen || DailyHub315.IsOpen);
        }
    }

    /// <summary>The clearest place beside a level for the rescue stop: away from the trail, the level's own label and
    /// pill, its reward chip and the neighbouring levels, inside the map's margins (the journey rail is on the right).</summary>
    readonly System.Collections.Generic.List<Vector2> placedQuests = new System.Collections.Generic.List<Vector2>();
    readonly System.Collections.Generic.Dictionary<string, Vector2> questSpots = new System.Collections.Generic.Dictionary<string, Vector2>();

    Vector2 RescueSpot(Node n)
    {
        const float hw = 108f, hh = 128f;   // the island stop's half size
        var road = new System.Collections.Generic.List<Vector2>();
        for (int i = 0; i < count; i++)
        {
            if (i > 0 && bendPos != null && i < bendPos.Length) road.Add(bendPos[i]);
            road.Add(nodes[i].pos);
        }
        float half = currentNodeSize * 0.5f + 30f;
        // every level's name label (the island must not cover any of them, nor any level's circle)
        var labels = new Rect[count];
        for (int k = 0; k < count; k++)
        {
            Node m = nodes[k];
            labels[k] = m.labelLeft ? new Rect(m.pos.x - half - 350f, m.pos.y - 115f, 350f, 175f) : new Rect(m.pos.x + half, m.pos.y - 115f, 350f, 175f);
        }
        Vector2 best = n.pos + new Vector2(n.labelLeft ? 250f : -250f, 0f);
        float bestScore = float.MinValue;
        // the whole width of the map (a level on the far right can still get its island on the far left), +-290 around its height
        float x0 = margin + hw, x1 = W - margin - 80f - hw;   // the journey rail + its level number on the right
        int nx = Mathf.Max(1, Mathf.CeilToInt((x1 - x0) / 30f));
        for (int ix = 0; ix <= nx; ix++)
            for (int iy = -9; iy <= 9; iy++)
            {
                Vector2 p = new Vector2(Mathf.Lerp(x0, x1, ix / (float)nx), n.pos.y + iy * 32f);
                float d = 9999f;
                for (int k = 1; k < road.Count; k++) d = Mathf.Min(d, SegDist(p, road[k - 1], road[k]) - hw * 0.8f);
                for (int k = 0; k < count; k++)
                {
                    // the island's box against each level's circle
                    float bx = Mathf.Max(Mathf.Abs(p.x - nodes[k].pos.x) - hw, 0f), by = Mathf.Max(Mathf.Abs(p.y - nodes[k].pos.y) - hh, 0f);
                    d = Mathf.Min(d, Mathf.Sqrt(bx * bx + by * by) - currentNodeSize * 0.6f);
                    // its little infinity chip beside the number tag
                    if (nodes[k].endless != null)
                    {
                        Vector2 e = nodes[k].pos + nodes[k].endlessHome;
                        float ex = Mathf.Max(Mathf.Abs(p.x - e.x) - hw, 0f), ey = Mathf.Max(Mathf.Abs(p.y - e.y) - hh, 0f);
                        d = Mathf.Min(d, Mathf.Sqrt(ex * ex + ey * ey) - 44f);
                    }
                    // and each level's label box (grown by the island's size)
                    Rect label = labels[k];
                    if (Mathf.Abs(label.center.y - p.y) > 600f) continue;
                    float lx = Mathf.Max(label.xMin - hw - p.x, p.x - label.xMax - hw), ly = Mathf.Max(label.yMin - hh - p.y, p.y - label.yMax - hh);
                    d = Mathf.Min(d, Mathf.Max(lx, ly));
                    if (nodes[k].reward != null) d = Mathf.Min(d, Vector2.Distance(p, nodes[k].pos + nodes[k].rewardHome) - 120f - hw * 0.5f);
                }
                // never on top of another quest's island (two quests can hang off neighbouring levels)
                foreach (Vector2 q in placedQuests) d = Mathf.Min(d, Mathf.Max(Mathf.Abs(p.x - q.x) - hw * 2f, Mathf.Abs(p.y - q.y) - hh * 2f));
                // out toward the map's edge (a side trip off the road), not crowding the trail
                // a clean spot (nothing covered) always beats a crowded one; among clean ones: near its level's height
                float dy = Mathf.Abs(iy * 32f);
                float score = d >= 0f ? 1000f + Mathf.Min(d, 120f) - dy * 0.3f + Mathf.Abs(p.x - W * 0.5f) * 0.12f
                                      : d * 2f - dy * 0.15f;
                // the dotted spur from the level to the island should not run through another level or a label
                if (d >= 0f && SpurCrosses(n, p, labels)) score -= 500f;
                if (d >= 0f) score -= Vector2.Distance(p, n.pos) * 0.08f;   // a short spur reads as "this level's"
                if (score > bestScore) { bestScore = score; best = p; }
            }
        return best;
    }

    bool SpurCrosses(Node host, Vector2 p, Rect[] labels)
    {
        for (int s = 2; s <= 8; s++)
        {
            Vector2 q = Vector2.Lerp(host.pos, p, s / 10f);
            for (int k = 0; k < count; k++)
            {
                if (nodes[k] != host && Vector2.Distance(q, nodes[k].pos) < currentNodeSize * 0.55f) return true;
                if (nodes[k].endless != null && Vector2.Distance(q, nodes[k].pos + nodes[k].endlessHome) < 46f) return true;
                Rect r = labels[k];
                r.xMin += 20f; r.xMax -= 20f; r.yMin += 15f; r.yMax -= 15f;
                if (r.Contains(q)) return true;
            }
        }
        return false;
    }

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    void Report315()
    {
        if (!Scene315.InBuild || checkpoints == null) return;
        ChallengeSystem.ReportBest(ChallengeKind.StarsTotal, JourneyStars.Total(checkpoints, count));
        if (SaveSystem.EquippedSkin != SaveSystem.DefaultSkin) ChallengeSystem.ReportBest(ChallengeKind.EquipSkin, 1);
        // where the journey stands (the day-3 reminder: "62% of the way to Neon Shore")
        int lv = Mathf.Clamp(SaveSystem.RealHighestCheckpoint, 1, count);
        if (lv < count && count > 0)
        {
            int a = checkpoints.NominalLeg(lv), b = checkpoints.NominalLeg(lv + 1);
            int pct = Mathf.Clamp(Mathf.FloorToInt((JourneyProgress.Furthest - a) * 100f / Mathf.Max(1, b - a)), 0, 99);
            Daily315.NoteJourney(pct, NameOfLevel(lv), NameOfLevel(lv + 1));
        }
        else Daily315.NoteJourney(-1, NameOfLevel(lv), "");
        ChallengeSystem.Commit();
    }

    /// <summary>Something covers the map (a sheet, a popup, the shop, a launch, the visit's story).</summary>
    bool Overlaid() => busy || going || Suspended || (sheet != null && sheet.gameObject.activeSelf)
                       || (settingsRt != null && settingsRt.gameObject.activeSelf) || ChallengesPopup.IsOpen
                       || DifficultyPanel312.IsOpen || CharacterReveal315.IsOpen || ReminderPrompt315.IsOpen || DailyHub315.IsOpen
                       || RemoveAdsSheet.IsOpen;

    string NameOfLevel(int level)
    {
        if (checkpoints == null || level < 1 || level > checkpoints.checkpoints.Count) return "";
        CheckpointProfile p = checkpoints.checkpoints[level - 1];
        return p != null && !string.IsNullOrEmpty(p.displayName) ? p.displayName.ToUpperInvariant() : "LEVEL " + level;
    }

    /// <summary>A challenge's GO (challenges popup / daily sheet): straight to where it can be done.</summary>
    void GoFor(ChallengeState c)
    {
        if (c == null || going) return;
        var kind = (ChallengeKind)c.kind;
        int lv = Mathf.Clamp(frontier, 1, count);
        switch (kind)
        {
            case ChallengeKind.EquipSkin: OpenShop(); return;
            case ChallengeKind.DailySetsDone:
                if (Daily315.Unlocked && !DailyHub315.IsOpen) DailyHub315.Open(titleFont, bodyFont, null, GoFor);
                return;
            case ChallengeKind.EndlessScoreOnLevel:
            case ChallengeKind.EndlessScore: case ChallengeKind.EndlessCoins: case ChallengeKind.EndlessRuns:
            case ChallengeKind.EndlessScoreLevels: case ChallengeKind.StarsTotal:
            {
                // Endless only on a completed level (EndlessGate): the task's own level if completed, else the last one
                int el = kind == ChallengeKind.EndlessScoreOnLevel ? Mathf.Clamp(c.param, 1, count) : 0;
                if (el < 1 || !EndlessAllowed(nodes[el - 1])) el = Mathf.Clamp(frontier - 1, 1, count);
                if (EndlessAllowed(nodes[el - 1])) Go(el, true, nodes[el - 1]);
                else Go(lv, false, nodes[lv - 1]);   // not open yet (tasks hold no Endless then): just play
                return;
            }
            case ChallengeKind.ClearLevel:
                int cl = Mathf.Clamp(c.param, 1, count);
                if (IsOpen(nodes[cl - 1])) lv = cl;
                break;
        }
        Go(lv, false, nodes[lv - 1]);
    }

    void OnDestroy()
    {
        if (fogMat != null) Destroy(fogMat);
        if (cardFogMat != null) Destroy(cardFogMat);
        if (nodes != null) foreach (Node n in nodes) if (n != null && n.bandMat != null) Destroy(n.bandMat);
        foreach (var m in shadowMats.Values) if (m != null) Destroy(m);
        Ads.RemovedChanged -= RefreshNoAds;
    }

    static readonly BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

    void Bind(string field, object value)
    {
        FieldInfo f = typeof(MainMenuController).GetField(field, Priv);
        if (f == null) { Debug.LogWarning("[Journey] MainMenuController." + field + " is gone: the shop may not attach to this menu."); return; }
        f.SetValue(this, value);
    }

    // ------------------------------------------------------------------ build: canvas

    void BuildCanvas()
    {
        var go = new GameObject("JourneyCanvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        cv = go.AddComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 10;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0f;   // always 1080 wide: the map's layout is horizontal
        go.AddComponent<GraphicRaycaster>();
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            es.transform.SetParent(transform, false);
        }
        rootRt = (RectTransform)go.transform;
        Image ink0 = NewImage(rootRt, "Ink", null, mapInk);
        Stretch(ink0.rectTransform);
        ink0.raycastTarget = false;
        safeRt = NewRect(rootRt, "SafeArea");
        Stretch(safeRt);
        safeRt.gameObject.AddComponent<SafeArea>();
    }

    // ------------------------------------------------------------------ build: map

    // Top to bottom: level 1 near the top of the map, the journey runs down into the clouds. The gaps between levels vary
    // (a map, not a ruler) - fixed per level, so the map is the same every visit. Between and beyond the levels it is linear.
    void LayoutLevels()
    {
        levelY = new float[count + 2];
        levelY[count] = bottomPad;
        for (int l = count - 1; l >= 1; l--)
            levelY[l] = levelY[l + 1] + levelSpacing * 1.05f * (1f - spacingVariety * 0.5f + spacingVariety * Hash(l, 71));
    }

    float YOf(float level)
    {
        if (levelY == null || count < 1) return bottomPad + (count - level) * levelSpacing;
        if (level <= 1f) return levelY[1] + (1f - level) * levelSpacing;
        if (level >= count) return levelY[count] - (level - count) * levelSpacing;
        int a = Mathf.FloorToInt(level);
        return Mathf.Lerp(levelY[a], levelY[a + 1], level - a);
    }

    float LevelAtY(float y)
    {
        if (levelY == null || count < 1) return count - (y - bottomPad) / levelSpacing;
        if (y >= levelY[1]) return 1f - (y - levelY[1]) / levelSpacing;
        if (y <= levelY[count]) return count + (levelY[count] - y) / levelSpacing;
        for (int a = 1; a < count; a++)
            if (y <= levelY[a] && y >= levelY[a + 1]) return a + (levelY[a] - y) / Mathf.Max(1f, levelY[a] - levelY[a + 1]);
        return count;
    }

    /// <summary>Distance from the top of the map (the fog measures from the top: unexplored = further down).</summary>
    float FromTop(float level) => contentH - YOf(level);

    // A wandering line, not a metronome: two slow waves and a per-level nudge. Neighbours usually swap sides, but not
    // always - when two sit on the same side, the trail makes a detour between them (PlanRoute).
    float XOf(int level)
    {
        float amp = Mathf.Min(waveAmplitude, W * 0.5f - margin - currentNodeSize * 0.5f - 34f);
        float s = Mathf.Sin(level * 2.35f + 0.6f) * 0.78f + Mathf.Sin(level * 0.71f + 1.9f) * 0.42f + (Hash(level, 72) - 0.5f) * 0.5f;
        return W * 0.5f + Mathf.Clamp(s, -1.12f, 1.12f) * amp;
    }

    // The trail's detour between each pair of levels (a control point it bends through), and each name's side: away from
    // the trail where there is room.
    void PlanRoute()
    {
        bendPos = new Vector2[Mathf.Max(1, count)];
        for (int s = 1; s < count; s++)
        {
            Vector2 a = nodes[s - 1].pos, b = nodes[s].pos;
            float dx = b.x - a.x, mx = (a.x + b.x) * 0.5f;
            float bx;
            if (Mathf.Abs(dx) < 200f) bx = (mx < W * 0.5f ? 1f : -1f) * (trailWander * 1.55f + trailWander * 0.65f * Hash(s, 73));   // same side: swing out and back
            else bx = (Hash(s, 73) - 0.5f) * 2f * trailWander;                                                                      // crossing: a gentle S
            bendPos[s] = new Vector2(Mathf.Clamp(mx + bx, margin + 90f, W - margin - 90f),
                                     Mathf.Lerp(a.y, b.y, 0.5f + (Hash(s, 74) - 0.5f) * 0.24f));
        }
        for (int i = 0; i < count; i++)
        {
            Node n = nodes[i];
            float road = 0f;
            if (i > 0) road += bendPos[i].x - n.pos.x;                 // the trail coming in
            if (i < count - 1) road += bendPos[i + 1].x - n.pos.x;     // and going out
            bool left = road > 0f;
            float half = currentNodeSize * 0.5f + 30f;
            float roomL = n.pos.x - half - margin, roomR = W - n.pos.x - half - margin - 44f;   // the journey rail is on the right
            if (left && roomL < 290f && roomR > roomL) left = false;
            else if (!left && roomR < 290f && roomL > roomR) left = true;
            n.labelLeft = left;
        }
    }

    /// <summary>Notch / home bar insets (canvas px) between the full-bleed map and the safe area.</summary>
    void Insets(out float bottom, out float top)
    {
        float h = rootRt.rect.height;
        bottom = safeRt.anchorMin.y * h;
        top = (1f - safeRt.anchorMax.y) * h;
    }

    void BuildMap()
    {
        bottomPad = dockHeight + 760f;   // below the last level: the summit, deep in the clouds
        LayoutLevels();
        contentH = YOf(1) + topBarHeight + 420f;

        // full bleed: the map runs behind the notch and the home bar; the bars sit in the safe area over it
        Image vpImg = NewImage(rootRt, "Map", null, new Color(0f, 0f, 0f, 0f));
        mapView = vpImg.rectTransform;
        Stretch(mapView);
        mapView.SetSiblingIndex(1);
        mapView.gameObject.AddComponent<RectMask2D>();
        // a soft dark frame at the screen sides (above the map, under every control): the worlds feel framed, the eye stays centre
        sideShades = new Image[2];
        for (int side = 0; side < 2; side++)
        {
            Image shade = NewImage(rootRt, side == 0 ? "ShadeLeft" : "ShadeRight", JourneyIcons.SideFade, new Color(mapInk.r, mapInk.g, mapInk.b, 0.6f));
            sideShades[side] = shade;
            shade.raycastTarget = false;
            RectTransform sr = shade.rectTransform;
            sr.anchorMin = new Vector2(side, 0f); sr.anchorMax = new Vector2(side, 1f);
            sr.pivot = new Vector2(0f, 0.5f);
            sr.sizeDelta = new Vector2(190f, 0f);
            sr.anchoredPosition = Vector2.zero;
            if (side == 1) sr.localScale = new Vector3(-1f, 1f, 1f);
            sr.SetSiblingIndex(2 + side);
        }

        mapContent = NewRect(mapView, "Content");
        mapContent.anchorMin = new Vector2(0f, 0f);
        mapContent.anchorMax = new Vector2(1f, 0f);
        mapContent.pivot = new Vector2(0.5f, 0f);
        mapContent.sizeDelta = new Vector2(0f, contentH);
        mapContent.anchoredPosition = Vector2.zero;

        mapScroll = mapView.gameObject.AddComponent<ScrollRect>();
        mapScroll.content = mapContent;
        mapScroll.viewport = mapView;
        mapScroll.horizontal = false;
        mapScroll.vertical = true;
        mapScroll.movementType = ScrollRect.MovementType.Elastic;
        mapScroll.elasticity = 0.1f;
        mapScroll.inertia = true;
        mapScroll.decelerationRate = 0.13f;
        mapScroll.scrollSensitivity = 40f;

        nodes = new Node[count];
        for (int i = 0; i < count; i++)
        {
            CheckpointProfile p = checkpoints.checkpoints[i];
            var n = new Node { index = i + 1, profile = p };
            n.pos = new Vector2(XOf(n.index), YOf(n.index));
            AtmosphereLook l = LookFor(i);
            n.accent = p != null ? p.lockedTeaseColor : coolLocked;
            n.accent.a = 1f;
            n.ground = GroundOf(l, n.accent);
            n.size = n.targetSize = nodeSize;
            nodes[i] = n;
        }
        PlanRoute();

        // ---- ground ----
        RectTransform regRt = Layer("Ground", true);
        regions = regRt.gameObject.AddComponent<JourneyRegionsGraphic>();
        regions.raycastTarget = false;
        FillRegions();

        // ---- world art: each level's own look (a softened postcard of its start) as its band of the map ----
        artLayer = Layer("WorldArt", true);
        BuildArt();

        // ---- decor: a few twinkles (a slower layer: depth) ----
        decorLayer = Layer("Decor");
        BuildDecor();

        // ---- path ----
        RectTransform pathRt = Layer("Path");
        path = pathRt.gameObject.AddComponent<JourneyPathGraphic>();
        path.raycastTarget = false;
        BuildPathGeometry();
        headDot = NewImage(pathRt, "HeadDot", JourneyIcons.Diamond, Color.white);
        headDot.raycastTarget = false;
        headDotRt = headDot.rectTransform;
        headDotRt.anchorMin = headDotRt.anchorMax = Vector2.zero;
        headDotRt.sizeDelta = new Vector2(24f, 24f);
        trailSpark = NewImage(pathRt, "TrailSpark", ChallengeIcons.Glow, new Color(1f, 1f, 1f, 0f));
        trailSpark.raycastTarget = false;
        trailSpark.rectTransform.anchorMin = trailSpark.rectTransform.anchorMax = Vector2.zero;
        trailSpark.rectTransform.sizeDelta = new Vector2(58f, 58f);
        trailSpark.enabled = false;

        // ---- each level's whole band is its button (under the nodes, which keep their own) ----
        hitLayer = Layer("Areas", true);
        BuildAreas();

        moteLayer = Layer("Motes");
        nodeLayer = Layer("Nodes");
        farLabelLayer = Layer("FarLabels");

        // ---- fog of war ----
        RectTransform fogRt = Layer("Fog", true);
        fog = fogRt.gameObject.AddComponent<RawImage>();
        fog.raycastTarget = false;
        fog.uvRect = new Rect(0f, 1f, 1f, -1f);   // the shader measures from the top: the clouds lie below the explored map
        if (fogShader != null)
        {
            fogMat = new Material(fogShader) { name = "JourneyFog (map)" };
            fogMat.SetVector("_Size", new Vector4(W, contentH, 0f, 0f));
            fogMat.SetColor("_FogDeep", new Color(0.07f, 0.085f, 0.19f, 1f));
            fogMat.SetColor("_FogLight", new Color(0.4f, 0.45f, 0.66f, 1f));
            fogMat.SetColor("_EdgeColor", good);
            fogMat.SetVector("_Drift", new Vector4(12f, 4f, 0.0036f, 0.97f));
            fog.material = fogMat;
        }
        else fog.enabled = false;

        labelLayer = Layer("Labels");
        BuildSummit();
        for (int i = 0; i < count; i++) BuildNode(nodes[i]);
        BuildRescueStop();
        pinLayer = Layer("Pin");
        BuildFlag();
        BuildPin();
        BuildMotes();
        fxLayer = Layer("Fx");
        rippleImg = NewImage(fxLayer, "Ripple", JourneyIcons.ThinRing, new Color(1f, 1f, 1f, 0f));
        rippleImg.raycastTarget = false;
        rippleImg.rectTransform.anchorMin = rippleImg.rectTransform.anchorMax = Vector2.zero;
        rippleImg.gameObject.SetActive(false);
    }

    // Seams between levels: halfway between neighbours (the ends reach half a spacing past the first and last level).
    float SeamAbove(Node n) => n.index > 1 ? (YOf(n.index - 1) + n.pos.y) * 0.5f : n.pos.y + levelSpacing * 0.5f;
    float SeamBelow(Node n) => n.index < count ? (YOf(n.index + 1) + n.pos.y) * 0.5f : n.pos.y - levelSpacing * 0.5f;

    // A tap anywhere in a level's band of the map is a tap on that level: play it (open), or hear what opens it (locked).
    // Drags still scroll (the area has no drag handler, so the map's ScrollRect takes them); a tap that stops a fling
    // only stops it.
    void BuildAreas()
    {
        for (int i = 0; i < count; i++)
        {
            Node n = nodes[i];
            float top = SeamAbove(n), bottom = SeamBelow(n);
            if (n.index == 1) top += 400f;   // above the first level, up to the top of the map
            Image area = NewImage(hitLayer, "Area " + n.index, null, new Color(0f, 0f, 0f, 0f));
            n.hit = area.rectTransform;
            Place(n.hit, Vector2.zero, new Vector2(W * 0.5f, (top + bottom) * 0.5f), new Vector2(W, top - bottom), new Vector2(0.5f, 0.5f));
            StretchX(n.hit);   // the whole band, side to side
            WireInput(area.gameObject.AddComponent<JourneyNodeInput>(), n, true);
        }
    }

    void WireInput(JourneyNodeInput input, Node n, bool area)
    {
        n.inputs.Add(input);
        input.down = () =>
        {
            n.flingAtDown = mapScroll != null && mapScroll.velocity.sqrMagnitude > 260f * 260f;
            if (n.flingAtDown) return;
            n.press = 1f;
            n.areaPress = 1f;
            MenuFeedback.Selection();
        };
        input.downAt = area ? (System.Action<Vector2>)(p => { if (!n.flingAtDown) Ripple(p, n); }) : null;
        input.up = () => { n.press = 0f; };
        input.click = () => { if (!n.flingAtDown) OnNodeTapped(n); };
        input.hold = () => { if (!n.flingAtDown) OnNodeHeld(n); };
    }

    void Ripple(Vector2 screen, Node n)
    {
        if (rippleImg == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(fxLayer, screen, null, out Vector2 local)) return;
        rippleImg.rectTransform.anchoredPosition = local - fxLayer.rect.min;
        rippleImg.gameObject.SetActive(true);
        Color c = IsOpen(n) ? Color.Lerp(n.accent, Color.white, 0.5f) : new Color(1f, 1f, 1f, 1f);
        rippleImg.color = new Color(c.r, c.g, c.b, 0f);
        rippleT = 0f;
    }

    void UpdateRipple(float dt)
    {
        if (rippleT < 0f) return;
        rippleT += dt / 0.42f;
        float k = Mathf.Clamp01(rippleT);
        float s = Mathf.Lerp(40f, 230f, 1f - (1f - k) * (1f - k));
        rippleImg.rectTransform.sizeDelta = new Vector2(s, s);
        Color c = rippleImg.color;
        c.a = 0.75f * (1f - k);
        rippleImg.color = c;
        if (rippleT >= 1f) { rippleT = -1f; rippleImg.gameObject.SetActive(false); }
    }

    // Your record on the trail: a small flag planted at the last lit dot ("62%"), the high-water mark of the current level.
    const float FlagPole = 72f;

    void BuildFlag()
    {
        flagRt = NewRect(pinLayer, "RecordFlag");
        flagRt.anchorMin = flagRt.anchorMax = Vector2.zero;
        flagRt.pivot = new Vector2(0.5f, 0f);
        flagRt.sizeDelta = new Vector2(10f, 100f);
        Image foot = NewImage(flagRt, "Foot", ChallengeIcons.Glow, new Color(0f, 0f, 0f, 0.5f));
        Place(foot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -4f), new Vector2(46f, 18f), new Vector2(0.5f, 0.5f));
        foot.raycastTarget = false;
        Image pole = NewImage(flagRt, "Pole", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.95f));
        pole.pixelsPerUnitMultiplier = 32f / 3f;
        Place(pole.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(6f, FlagPole + 2f), new Vector2(0.5f, 0f));
        pole.raycastTarget = false;
        Image cloth = NewImage(flagRt, "Cloth", MenuIcons.Pill, good);
        cloth.pixelsPerUnitMultiplier = 32f / 10f;
        cloth.raycastTarget = false;
        flagCloth = cloth.rectTransform;
        Place(flagCloth, new Vector2(0.5f, 0f), new Vector2(2f, FlagPole), new Vector2(96f, 44f), new Vector2(0f, 1f));
        flagText = NewText(flagCloth, "Pct", titleFont, 26f, ink, TextAlignmentOptions.Center);
        Stretch(flagText.rectTransform);
        flagText.rectTransform.offsetMin = new Vector2(0f, 2f);
        flagRt.gameObject.SetActive(false);
    }

    // A map layer: the 1080-wide column in the middle of the map (local x 0..W, as on a phone), or the map's full width
    // (full: ground, world art, fog, tap areas - they reach the screen sides in landscape). On a portrait screen both are
    // the same 1080.
    RectTransform Layer(string name, bool full = false)
    {
        RectTransform r = NewRect(mapContent, name);
        Stretch(r);
        r.pivot = Vector2.zero;
        if (!full)
        {
            r.anchorMin = new Vector2(0.5f, 0f);
            r.anchorMax = new Vector2(0.5f, 1f);
            r.sizeDelta = new Vector2(W, 0f);
            r.anchoredPosition = new Vector2(-W * 0.5f, 0f);
        }
        return r;
    }

    static void StretchX(RectTransform r)
    {
        r.anchorMin = new Vector2(0f, r.anchorMin.y);
        r.anchorMax = new Vector2(1f, r.anchorMax.y);
        r.sizeDelta = new Vector2(0f, r.sizeDelta.y);
        r.anchoredPosition = new Vector2(0f, r.anchoredPosition.y);
    }

    /// <summary>The map's width changed (landscape on a big screen, a rotation): the full-width layers follow it. The
    /// world art keeps its scale and runs on past the postcard's sides mirrored; the dark side frames widen so the eye
    /// stays on the column. At 1080 (every portrait screen) this changes nothing.</summary>
    void ApplyMapWidth(float w)
    {
        mapW = Mathf.Max(W, w);
        float k = mapW / W, x0 = (mapW - W) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            Node n = nodes[i];
            if (n.art == null) continue;
            Rect u = n.artUv;
            Rect wide = new Rect(u.center.x - u.width * k * 0.5f, u.y, u.width * k, u.height);
            if (k > 1.001f && n.art.texture != null && n.art.texture.wrapModeU != TextureWrapMode.Mirror) n.art.texture.wrapModeU = TextureWrapMode.Mirror;
            n.art.uvRect = wide;
            if (n.bandMat != null)
            {
                n.bandMat.SetVector("_UVRect", new Vector4(wide.x, wide.y, wide.width, wide.height));
                Vector4 g2 = n.bandMat.GetVector("_Geo2");
                n.bandMat.SetVector("_Geo2", new Vector4(g2.x, g2.y, mapW, g2.w));
            }
        }
        if (fogMat != null) fogMat.SetVector("_Size", new Vector4(mapW, contentH, 0f, 0f));
        if (regions != null) { regions.xOffset = x0; regions.SetVerticesDirty(); }
        if (mapWSeen > 0f) FitSettingsCard();
        if (sideShades != null)
            foreach (Image sh in sideShades)
                if (sh != null) sh.rectTransform.sizeDelta = new Vector2(k > 1.001f ? Mathf.Max(190f, x0 + 150f) : 190f, 0f);
    }

    AtmosphereLook LookFor(int i)
    {
        for (int k = i; k >= 0; k--)
        {
            CheckpointProfile p = checkpoints.checkpoints[k];
            if (p != null && p.look != null) return p.look;
        }
        return null;
    }

    // A level's ground on the map: its world's fog colour pulled toward its hint colour, deep enough for white text.
    Color GroundOf(AtmosphereLook l, Color accent)
    {
        Color c = l == null ? background : (l.hasChasm ? Color.Lerp(l.chasmTop, l.chasmBottom, 0.35f) : l.cameraBackground);
        c = Color.Lerp(c, accent, 0.42f);
        Color.RGBToHSV(c, out float h, out float s, out float v);
        s = Mathf.Min(s * 1.2f, 0.8f);
        v = Mathf.Clamp(v * 0.5f, 0.11f, 0.3f);
        Color g = Color.HSVToRGB(h, s, v);
        g.a = 1f;
        return g;
    }

    void FillRegions()
    {
        int rows = count + 2;
        regions.rows = new JourneyRegionsGraphic.Row[rows];
        regions.rowCount = rows;
        // rows run up the mesh from y = 0: the lowest level first (the map runs top to bottom, so that is the last one)
        bool topDown = count > 1 && nodes[1].pos.y < nodes[0].pos.y;
        for (int r = 0; r < rows; r++)
        {
            int k = Mathf.Clamp(r - 1, 0, count - 1);
            Node n = nodes[topDown ? count - 1 - k : k];
            float y = r == 0 ? 0f : r == rows - 1 ? contentH : n.pos.y;
            Color side = Color.Lerp(mapInk, n.ground, 0.85f);
            Color mid = Color.Lerp(n.ground, n.accent, 0.1f) * 1.18f;
            mid.a = 1f;
            if (r == 0) { side = Color.Lerp(mapInk, side, 0.5f); mid = Color.Lerp(mapInk, mid, 0.5f); }   // into the clouds
            regions.rows[r] = new JourneyRegionsGraphic.Row { y = y, left = side, mid = mid, right = side, midX = n.pos.x };
        }
        regions.SetVerticesDirty();
    }

    static float Hash(int n, int salt)
    {
        uint h = (uint)(n * 73856093) ^ (uint)(salt * 19349663);
        h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
        return (h & 0xffff) / 65535f;
    }

    // Each level's band of the map wears its own world: a postcard baked from the level's start in 3.12 (soft, feathered at
    // top and bottom so neighbouring bands cross-fade). Shown for explored levels, yours, and the next two (seen through the
    // veil); further levels keep only their dark colours under the clouds. A level without a postcard keeps its colours.
    // Each band runs from a little above its top seam (where its organic edge wanders) down past its bottom seam, under
    // the next band: bands are drawn top to bottom, each lapping over the one above with a lit, breathing edge
    // (UI/JourneyBand), so two worlds meet like layers of one map - no straight cut, no dark dip where both would fade.
    void BuildArt()
    {
        Shader sh = bandShader != null ? bandShader : Resources.Load<Shader>("JourneyBand");
        if (sh == null) sh = Shader.Find("UI/JourneyBand");
        float wander = Mathf.Max(0f, bandEdgeWander), soft = Mathf.Max(1f, bandEdgeSoftness);
        for (int i = 0; i < count; i++)
        {
            Node n = nodes[i];
            var tex = Resources.Load<Texture2D>(postcardFolder + "/Level_" + StartLevelAB.ArtLevel(n.index).ToString("00"));   // B: the level made for it
            if (tex == null) continue;
            float seamTop = SeamAbove(n), seamBottom = SeamBelow(n);
            float above = sh != null ? wander * 1.9f + soft * 6f : 0f;   // room for the edge to wander and wash
            float overlap = (n.pos.y - seamBottom) * (sh != null ? 1.05f : 0.5f);
            float top = seamTop + above, bottom = seamBottom - overlap, h = top - bottom;
            n.art = new GameObject("Art " + n.index, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            n.art.transform.SetParent(artLayer, false);
            n.art.raycastTarget = false;
            n.art.texture = tex;
            Place(n.art.rectTransform, Vector2.zero, new Vector2(W * 0.5f, (top + bottom) * 0.5f), new Vector2(W, h), new Vector2(0.5f, 0.5f));
            StretchX(n.art.rectTransform);   // the full map width (1080 on a portrait screen)
            float boxA = W / h, texA = (float)tex.width / Mathf.Max(1, tex.height);
            Rect uv;
            if (texA > boxA) { float w = boxA / texA; uv = new Rect(0.5f - w * 0.5f, 0f, w, 1f); }
            else { float v = texA / boxA; uv = new Rect(0f, 0.5f - v * 0.5f, 1f, v); }
            n.art.uvRect = uv;
            n.artUv = uv;
            if (sh != null)
            {
                n.bandMat = new Material(sh) { name = "JourneyBand " + n.index };
                n.bandMat.SetVector("_UVRect", new Vector4(uv.x, uv.y, uv.width, uv.height));
                n.bandMat.SetVector("_Geo", new Vector4(h, above, soft, wander));
                n.bandMat.SetVector("_Geo2", new Vector4(overlap + 30f, n.index * 1.618f, W, 0f));
                n.bandMat.SetColor("_Rim", Color.Lerp(n.accent, Color.white, 0.4f));
                n.art.material = n.bandMat;
            }
            n.art.color = new Color(artBrightness, artBrightness, artBrightness, 0f);
        }
    }

    // Light: your level's world glows, the next one (the goal, in a clearing of the veil) nearly as much, explored ones
    // are calmer, the one after next dimmer.
    Color ArtColor(Node n)
    {
        float k = n.state == State.Current ? 1f : n.state == State.Next ? 0.92f : n.state == State.Cleared || n.state == State.Open ? 0.8f : 0.62f;
        float b = artBrightness * k * (1f + 0.24f * Smooth(n.areaPress));   // a pressed area lights up
        return new Color(b, b, b, n.artAlpha);
    }

    float ArtAlphaFor(Node n)
    {
        switch (n.state)
        {
            case State.Current: return 1f;
            case State.Cleared:
            case State.Open: return 0.9f;
            case State.Next: return 0.96f;
            case State.Soon: return 0.62f;
            default: return 0f;
        }
    }

    void BuildDecor()
    {
        // twinkles across the map
        const int Sparks = 16;
        sparkles = new Image[Sparks];
        sparkleSeed = new float[Sparks];
        for (int k = 0; k < Sparks; k++)
        {
            float y = Mathf.Lerp(bottomPad - 200f, contentH - 300f, Hash(k, 51));
            float x = Mathf.Lerp(30f, W - 30f, Hash(k, 52));
            Image s = NewImage(decorLayer, "Twinkle", ChallengeIcons.Sparkle, new Color(1f, 1f, 1f, 0f));
            s.raycastTarget = false;
            float sz = Mathf.Lerp(16f, 34f, Hash(k, 53));
            Place(s.rectTransform, Vector2.zero, new Vector2(x, y), new Vector2(sz, sz), new Vector2(0.5f, 0.5f));
            sparkles[k] = s;
            sparkleSeed[k] = Hash(k, 54) * 10f;
        }
    }

    // A trail, not a ruler line: a centripetal Catmull-Rom (no loops or cusps) through every level and the detour point
    // between each pair (PlanRoute), always heading down. The dots sit evenly along each stretch, clear of both levels.
    void BuildPathGeometry()
    {
        int N = dotsPerLevel;
        int segs = Mathf.Max(0, count - 1);
        dotPos = new Vector2[segs * N];
        path.dots = new JourneyPathGraphic.Dot[dotPos.Length];
        path.dotCount = dotPos.Length;

        // control points: level 1, bend 1, level 2, bend 2, ... level N (mirrored past both ends)
        var ctl = new System.Collections.Generic.List<Vector2>();
        for (int s = 0; s < count; s++)
        {
            ctl.Add(nodes[s].pos);
            if (s < segs) ctl.Add(bendPos[s + 1]);
        }
        Vector2 C(int i)
        {
            if (i < 0) return ctl[0] * 2f - ctl[Mathf.Min(1, ctl.Count - 1)];
            if (i >= ctl.Count) return ctl[ctl.Count - 1] * 2f - ctl[Mathf.Max(0, ctl.Count - 2)];
            return ctl[i];
        }

        const int Steps = 22;   // per half stretch (level -> bend, bend -> level)
        var road = new System.Collections.Generic.List<Vector2>();
        Vector2 down = count > 1 && nodes[1].pos.y < nodes[0].pos.y ? Vector2.down : Vector2.up;
        road.Add(nodes[0].pos - down * 320f + new Vector2((bendPos.Length > 1 ? nodes[0].pos.x - bendPos[1].x : 0f) * 0.6f, 0f));
        var pts = new Vector2[Steps * 2 + 1];
        var cum = new float[Steps * 2 + 1];
        for (int s = 0; s < segs; s++)
        {
            int c0 = s * 2;   // this stretch: ctl[c0] (level) -> ctl[c0 + 1] (bend) -> ctl[c0 + 2] (next level)
            for (int j = 0; j <= Steps * 2; j++)
            {
                int half = j < Steps ? 0 : 1;
                float t = j < Steps ? (float)j / Steps : (float)(j - Steps) / Steps;
                if (j == Steps * 2) { half = 1; t = 1f; }
                int k = c0 + half;
                pts[j] = CentripetalCR(C(k - 1), C(k), C(k + 1), C(k + 2), t);
                cum[j] = j == 0 ? 0f : cum[j - 1] + Vector2.Distance(pts[j - 1], pts[j]);
                if (j > 0 || s == 0) road.Add(pts[j]);
            }
            float len = cum[Steps * 2];
            float clear = currentNodeSize * 0.67f + 10f;   // outside the current level's portal rim, whichever end it is
            float a = clear, b = Mathf.Max(clear + 1f, len - clear);
            for (int k = 0; k < N; k++)
            {
                float d = Mathf.Lerp(a, b, (k + 0.5f) / N);
                dotPos[s * N + k] = AtLength(pts, cum, d);
            }
        }
        road.Add(nodes[count - 1].pos + down * (levelSpacing * 0.9f));
        path.roadCount = road.Count;
        path.road = road.ToArray();
        path.roadColors = new Color32[road.Count];
        path.roadWidth = 40f;
    }

    static Vector2 CentripetalCR(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float K(Vector2 a, Vector2 b) => Mathf.Max(1e-3f, Mathf.Sqrt(Vector2.Distance(a, b)));
        float t0 = 0f, t1 = t0 + K(p0, p1), t2 = t1 + K(p1, p2), t3 = t2 + K(p2, p3);
        float tt = Mathf.Lerp(t1, t2, t);
        Vector2 L(Vector2 a, Vector2 b, float ta, float tb) => (tb - tt) / (tb - ta) * a + (tt - ta) / (tb - ta) * b;
        Vector2 a1 = L(p0, p1, t0, t1), a2 = L(p1, p2, t1, t2), a3 = L(p2, p3, t2, t3);
        Vector2 b1 = L(a1, a2, t0, t2), b2 = L(a2, a3, t1, t3);
        return L(b1, b2, t1, t2);
    }

    static Vector2 AtLength(Vector2[] pts, float[] cum, float d)
    {
        for (int j = 1; j < pts.Length; j++)
            if (d <= cum[j]) return Vector2.Lerp(pts[j - 1], pts[j], (d - cum[j - 1]) / Mathf.Max(0.001f, cum[j] - cum[j - 1]));
        return pts[pts.Length - 1];
    }

    void BuildSummit()
    {
        float y = YOf(count + 0.95f);
        Image crown = NewImage(labelLayer, "Crown", JourneyIcons.Crown, new Color(good.r, good.g, good.b, 0.85f));
        crown.raycastTarget = false;
        Place(crown.rectTransform, Vector2.zero, new Vector2(W * 0.5f, y + 70f), new Vector2(96f, 96f), new Vector2(0.5f, 0.5f));
        var t = NewText(labelLayer, "Summit", titleFont, 44f, new Color(1f, 1f, 1f, 0.9f), TextAlignmentOptions.Center);
        Place(t.rectTransform, Vector2.zero, new Vector2(W * 0.5f, y), new Vector2(900f, 60f), new Vector2(0.5f, 0.5f));
        t.text = "MORE WORLDS SOON";
        t.characterSpacing = 6f;
        Shadow(t);
        var s = NewText(labelLayer, "SummitSub", bodyFont, 26f, new Color(1f, 1f, 1f, 0.55f), TextAlignmentOptions.Center);
        Place(s.rectTransform, Vector2.zero, new Vector2(W * 0.5f, y - 48f), new Vector2(900f, 40f), new Vector2(0.5f, 0.5f));
        s.text = "BEYOND THE CLOUDS";
        s.characterSpacing = 10f;
    }

    void BuildNode(Node n)
    {
        float B = nodeSize;
        n.rt = NewRect(nodeLayer, "Level " + n.index);
        Place(n.rt, Vector2.zero, n.pos, new Vector2(B, B), new Vector2(0.5f, 0.5f));
        n.body = NewRect(n.rt, "Body");
        Place(n.body, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B, B), new Vector2(0.5f, 0.5f));

        // the next level only: a slow sunburst behind it (the prize ahead)
        n.rays = NewImage(n.body, "Rays", JourneyIcons.Rays, new Color(good.r, good.g, good.b, 0f));
        Place(n.rays.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B * 2.4f, B * 2.4f), new Vector2(0.5f, 0.5f));
        n.rays.raycastTarget = false;
        n.rays.gameObject.SetActive(false);

        n.halo = NewImage(n.body, "Halo", ChallengeIcons.Glow, new Color(n.accent.r, n.accent.g, n.accent.b, 0f));
        Place(n.halo.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B * 2.5f, B * 2.5f), new Vector2(0.5f, 0.5f));
        n.halo.raycastTarget = false;

        Image shadow = NewImage(n.body, "Shadow", MenuIcons.Round, new Color(0f, 0f, 0f, 0.38f));
        Place(shadow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(B + 6f, B + 6f), new Vector2(0.5f, 0.5f));
        shadow.raycastTarget = false;

        n.arcTrack = NewImage(n.body, "ArcTrack", JourneyIcons.ThickRing, new Color(1f, 1f, 1f, 0.12f));
        n.arcTrack.type = Image.Type.Simple;
        Place(n.arcTrack.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B + 34f, B + 34f), new Vector2(0.5f, 0.5f));
        n.arcTrack.raycastTarget = false;
        n.arc = NewImage(n.body, "Arc", JourneyIcons.ThickRing, good);
        n.arc.type = Image.Type.Filled;
        n.arc.fillMethod = Image.FillMethod.Radial360;
        n.arc.fillOrigin = (int)Image.Origin360.Top;
        n.arc.fillClockwise = true;
        n.arc.fillAmount = 0f;
        Place(n.arc.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B + 34f, B + 34f), new Vector2(0.5f, 0.5f));
        n.arc.raycastTarget = false;

        n.disc = NewImage(n.body, "Disc", MenuIcons.Round, Color.Lerp(n.ground, Color.black, 0.35f));
        Place(n.disc.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B, B), new Vector2(0.5f, 0.5f));
        n.disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        n.view = new GameObject("World", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        n.view.transform.SetParent(n.disc.rectTransform, false);
        Stretch(n.view.rectTransform);
        n.view.raycastTarget = false;
        RenderTexture tex = rig != null ? rig.TextureFor(n.index) : null;
        n.hasView = tex != null;
        if (n.hasView)
        {
            n.view.texture = tex;
            float aspect = (float)tex.width / Mathf.Max(1, tex.height);
            float w = Mathf.Clamp01(1f / aspect);
            n.view.uvRect = new Rect(0.5f - w * 0.5f, 0f, w, 1f);   // the square middle of the wide world
        }
        else
        {
            // no live world for this level (e.g. Ocean Drive, not in MenuSlices): its baked postcard, not a flat colour
            n.still = Resources.Load<Texture2D>(postcardFolder + "/Level_" + StartLevelAB.ArtLevel(n.index).ToString("00"));   // B: the level made for it
            if (n.still != null)
            {
                n.view.texture = n.still;
                n.view.uvRect = StillCrop(n.still, 1f);
            }
        }
        n.view.color = new Color(1f, 1f, 1f, 0f);
        n.tint = NewImage(n.disc.rectTransform, "Tint", null, new Color(0.02f, 0.03f, 0.08f, 0f));
        Stretch(n.tint.rectTransform);
        n.tint.raycastTarget = false;
        // the next level only: now and then a glint crosses its glass (clipped by the disc's mask)
        n.shine = NewImage(n.disc.rectTransform, "Glint", JourneyIcons.Shine, new Color(1f, 1f, 1f, 0f));
        Place(n.shine.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-B, 0f), new Vector2(B * 0.55f, B * 1.7f), new Vector2(0.5f, 0.5f));
        n.shine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -24f);
        n.shine.raycastTarget = false;
        n.shine.gameObject.SetActive(false);
        n.mystery = NewText(n.disc.rectTransform, "Mystery", titleFont, B * 0.55f, new Color(1f, 1f, 1f, 0.5f), TextAlignmentOptions.Center);
        Stretch(n.mystery.rectTransform);
        n.mystery.rectTransform.offsetMin = new Vector2(0f, 4f);
        n.mystery.text = "?";

        n.ring = NewImage(n.body, "Ring", JourneyIcons.ThickRing, Color.white);
        n.ring.type = Image.Type.Simple;
        Place(n.ring.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B + 10f, B + 10f), new Vector2(0.5f, 0.5f));
        n.ring.raycastTarget = false;
        n.dash = NewImage(n.body, "Portal", JourneyIcons.DashedRing, new Color(good.r, good.g, good.b, 0f));
        n.dash.type = Image.Type.Simple;
        Place(n.dash.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B * 1.34f, B * 1.34f), new Vector2(0.5f, 0.5f));
        n.dash.raycastTarget = false;
        n.holdRing = NewImage(n.body, "Hold", JourneyIcons.ThickRing, new Color(1f, 1f, 1f, 0f));
        n.holdRing.type = Image.Type.Filled;
        n.holdRing.fillMethod = Image.FillMethod.Radial360;
        n.holdRing.fillOrigin = (int)Image.Origin360.Top;
        n.holdRing.fillClockwise = true;
        n.holdRing.fillAmount = 0f;
        Place(n.holdRing.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B + 22f, B + 22f), new Vector2(0.5f, 0.5f));
        n.holdRing.raycastTarget = false;

        n.lockImg = NewImage(n.body, "Lock", MenuIcons.Lock, Color.white);
        Place(n.lockImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(B * 0.36f, B * 0.36f), new Vector2(0.5f, 0.5f));
        n.lockImg.raycastTarget = false;
        var lockShade = n.lockImg.gameObject.AddComponent<UnityEngine.UI.Shadow>();   // reads on a bright world too
        lockShade.effectColor = new Color(0f, 0f, 0f, 0.5f);
        lockShade.effectDistance = new Vector2(0f, -3f);
        // the cracks the progress puts in the next level's lock (one per quarter of the way)
        n.cracks = new Image[3];
        for (int c = 0; c < n.cracks.Length; c++)
        {
            Image ck = NewImage(n.lockImg.rectTransform, "Crack" + (c + 1), JourneyIcons.LockCrack(c), new Color(ink.r, ink.g, ink.b, 0.92f));
            Stretch(ck.rectTransform);
            ck.raycastTarget = false;
            ck.gameObject.SetActive(false);
            n.cracks[c] = ck;
        }
        n.glint = NewImage(n.body, "Sparkle", ChallengeIcons.Sparkle, new Color(1f, 1f, 1f, 0f));
        Place(n.glint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(B * 0.15f, 6f + B * 0.2f), new Vector2(36f, 36f), new Vector2(0.5f, 0.5f));
        n.glint.raycastTarget = false;
        n.glint.gameObject.SetActive(false);

        n.check = NewImage(n.body, "Cleared", MenuIcons.Round, good);
        Place(n.check.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(B * 0.36f, B * 0.36f), new Vector2(42f, 42f), new Vector2(0.5f, 0.5f));
        n.check.raycastTarget = false;
        Image tick = NewImage(n.check.rectTransform, "Tick", ChallengeIcons.Check, ink);
        Place(tick.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 28f), new Vector2(0.5f, 0.5f));
        tick.raycastTarget = false;

        n.tag = NewImage(n.body, "Tag", MenuIcons.Pill, good);
        n.tag.pixelsPerUnitMultiplier = 32f / 19f;
        Place(n.tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(70f, 38f), new Vector2(0.5f, 0.5f));
        n.tag.raycastTarget = false;
        n.number = NewText(n.tag.rectTransform, "Number", titleFont, 26f, ink, TextAlignmentOptions.Center);
        Stretch(n.number.rectTransform);
        n.number.rectTransform.offsetMin = new Vector2(0f, 2f);
        n.number.text = n.index.ToString("00");

        // tap target: the disc and a bit around it
        Image hit = NewImage(n.rt, "Hit", MenuIcons.Round, new Color(0f, 0f, 0f, 0f));
        Place(hit.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(B + 50f, B + 50f), new Vector2(0.5f, 0.5f));
        WireInput(hit.gameObject.AddComponent<JourneyNodeInput>(), n, false);

        // replay goals: three stars over the level (five in 3.15; its endless best, JourneyStars), on an arc
        n.stars = new Image[JourneyStars.Max];
        float sMid = (n.stars.Length - 1) * 0.5f;
        for (int s = 0; s < n.stars.Length; s++)
        {
            Image st = NewImage(n.body, "Star" + (s + 1), JourneyIcons.Star, new Color(1f, 1f, 1f, 0.3f));
            float o = s - sMid, sx, sy, sz, rot;
            if (n.stars.Length <= 3) { sx = o * 40f; sy = B * 0.5f + (o == 0f ? 38f : 26f); sz = o == 0f ? 38f : 31f; rot = -o * 14f; }   // clear of the portal rim
            else { sx = o * 33f; sy = B * 0.5f + 24f + (sMid - Mathf.Abs(o)) * 7f; sz = o == 0f ? 34f : 29f; rot = -o * 12f; }
            Place(st.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(sx, sy), new Vector2(sz, sz), new Vector2(0.5f, 0.5f));
            st.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
            st.raycastTarget = false;
            n.stars[s] = st;
        }

        // 3.15: the level's endless, straight from the map (an infinity chip beside the number tag, away from the label)
        if (Scene315.InBuild)
        {
            // same family as your level's ENDLESS pill: an ice rim (the button's image) round dark glass, an ice infinity
            Button eb = NewButton(n.rt, "Endless", MenuIcons.Pill, new Color(0.62f, 0.92f, 1f, 0.8f), out n.endless);
            eb.image.pixelsPerUnitMultiplier = 32f / 21f;
            Place(n.endless, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 44f), new Vector2(0.5f, 0.5f));
            Image eg = NewImage(n.endless, "Body", MenuIcons.Pill, new Color(0.06f, 0.08f, 0.17f, 0.96f));
            eg.pixelsPerUnitMultiplier = 32f / 19f;
            Stretch(eg.rectTransform);
            eg.rectTransform.offsetMin = new Vector2(2.5f, 2.5f); eg.rectTransform.offsetMax = new Vector2(-2.5f, -2.5f);
            eg.raycastTarget = false;
            Image ei = NewImage(n.endless, "Icon", MenuIcons.Infinity, new Color(0.62f, 0.92f, 1f, 1f));
            Place(ei.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f), new Vector2(0.5f, 0.5f));
            ei.preserveAspect = true;
            ei.raycastTarget = false;
            // a touch area a little bigger than the chip (it is small on screen)
            Image ehit = NewImage(n.endless, "Hit", null, new Color(0f, 0f, 0f, 0f));
            ehit.rectTransform.anchorMin = Vector2.zero;
            ehit.rectTransform.anchorMax = Vector2.one;
            ehit.rectTransform.offsetMin = new Vector2(-14f, -16f);
            ehit.rectTransform.offsetMax = new Vector2(14f, 10f);
            Node en = n;
            eb.onClick.AddListener(() => PlayEndless(en));
            n.endless.gameObject.SetActive(false);
        }

        // the next level's reward, in sight: "+5,000" on a gold chip over it
        n.reward = NewRect(n.body, "Reward");
        Place(n.reward, new Vector2(0.5f, 0.5f), new Vector2(0f, B * 0.5f + 34f), new Vector2(176f, 46f), new Vector2(0.5f, 0.5f));
        Image rbg = NewImage(n.reward, "Chip", MenuIcons.Pill, good);
        rbg.pixelsPerUnitMultiplier = 32f / 23f;
        Stretch(rbg.rectTransform);
        rbg.raycastTarget = false;
        Image rc = NewImage(n.reward, "Coin", MenuIcons.Coin, Color.white);
        Place(rc.rectTransform, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(40f, 40f), new Vector2(0f, 0.5f));
        rc.raycastTarget = false;
        var rt = NewText(n.reward, "Amount", titleFont, 27f, ink, TextAlignmentOptions.Center);
        Place(rt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(20f, 1f), new Vector2(140f, 40f), new Vector2(0.5f, 0.5f));
        rt.text = "+" + ChUI.N(SaveSystem.LevelUnlockReward);
        rt.enableAutoSizing = true;
        rt.fontSizeMin = 16f;
        rt.fontSizeMax = 27f;
        n.reward.gameObject.SetActive(false);

        // label: the world's name and one line, beside the node (away from the path's swing)
        n.label = NewRect(farLabelLayer, "Label " + n.index);
        n.label.sizeDelta = new Vector2(340f, 92f);
        n.label.anchorMin = n.label.anchorMax = Vector2.zero;
        n.label.pivot = new Vector2(n.labelLeft ? 1f : 0f, 0.5f);
        TextAlignmentOptions al = n.labelLeft ? TextAlignmentOptions.BottomRight : TextAlignmentOptions.BottomLeft;
        n.title = NewText(n.label, "Name", titleFont, 46f, Color.white, al);
        Place(n.title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 2f), new Vector2(340f, 50f), new Vector2(0f, 0f));
        n.title.enableAutoSizing = true;
        n.title.fontSizeMin = 22f;
        n.title.fontSizeMax = 38f;
        n.title.characterSpacing = 2f;
        Shadow(n.title);
        TextAlignmentOptions sl = n.labelLeft ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        n.sub = NewText(n.label, "Line", bodyFont, 21f, new Color(1f, 1f, 1f, 0.75f), sl);
        Place(n.sub.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, -4f), new Vector2(340f, 34f), new Vector2(0f, 1f));
        n.sub.characterSpacing = 6f;
        Shadow(n.sub);
        if (Scene315.InBuild) BuildEndlessPill(n);
        PlaceLabel(n);
    }

    // The endless way into your level, in words: "∞ ENDLESS" on a glass pill under its name and line, lined up with the text
    // on the side nearest the node. Ice blue (endless) next to gold (the journey). Only your level shows it (LookOf); the
    // touch area is bigger than the pill, but stays out of the name.
    static readonly Color EndlessIce = new Color(0.62f, 0.92f, 1f, 1f);
    const float PillY = -76f, PillH = 58f;

    void BuildEndlessPill(Node n)
    {
        float side = n.labelLeft ? 1f : 0f;
        // the button's own image is the ice rim; the dark glass body sits inside it (children draw over their parent)
        Button pb = NewButton(n.label, "Endless", MenuIcons.Pill, new Color(EndlessIce.r, EndlessIce.g, EndlessIce.b, 0.85f), out n.endlessPill);
        pb.image.pixelsPerUnitMultiplier = 32f / (PillH * 0.5f);
        var ps = n.endlessPill.GetComponent<PressScale>();
        if (ps != null) ps.pressed = 0.92f;
        Image glass = NewImage(n.endlessPill, "Body", MenuIcons.Pill, new Color(0.06f, 0.08f, 0.17f, 0.97f));
        glass.pixelsPerUnitMultiplier = 32f / (PillH * 0.5f - 3f);
        Stretch(glass.rectTransform);
        glass.rectTransform.offsetMin = new Vector2(3f, 3f);
        glass.rectTransform.offsetMax = new Vector2(-3f, -3f);
        glass.raycastTarget = false;
        Image icon = NewImage(n.endlessPill, "Icon", MenuIcons.Infinity, EndlessIce);
        Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(46f, 46f), new Vector2(0f, 0.5f));
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var label = NewText(n.endlessPill, "Label", titleFont, 27f, Color.white, TextAlignmentOptions.Left);
        label.characterSpacing = 3f;
        label.text = "ENDLESS";
        label.ForceMeshUpdate();
        float w = 16f + 46f + 10f + label.preferredWidth + 22f;
        Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f + 46f + 10f, 1f), new Vector2(label.preferredWidth + 8f, PillH), new Vector2(0f, 0.5f));
        Place(n.endlessPill, new Vector2(side, 0.5f), new Vector2(0f, PillY), new Vector2(w, PillH), new Vector2(side, 0.5f));
        // a thumb-sized touch area (~40 pt tall): below and beside the pill, not up into the name
        Image hit = NewImage(n.endlessPill, "Hit", null, new Color(0f, 0f, 0f, 0f));
        hit.rectTransform.anchorMin = Vector2.zero;
        hit.rectTransform.anchorMax = Vector2.one;
        hit.rectTransform.offsetMin = new Vector2(-24f, -30f);
        hit.rectTransform.offsetMax = new Vector2(24f, 8f);
        Node en = n;
        pb.onClick.AddListener(() => PlayEndless(en));
        n.endlessPill.gameObject.SetActive(false);
    }

    // Your level's pill sits under its name, lined up with the text by the node - unless the record flag stands there
    // (the trail can leave a level under its name, and early in a level the flag is close): then it slides outward,
    // still under the name, until it is clear.
    void PlacePill(bool flag)
    {
        Node n = NodeOf(shownFrontier - 1);
        if (n == null || n.endlessPill == null) return;
        float shift = 0f;
        if (flag && PillShown(n))
        {
            PlaceLabel(n);   // at its size now (a rebuild can come before the frame that places it)
            Vector2 a = n.label.anchoredPosition;   // the label's edge by the node (its pivot), map px
            float w = n.endlessPill.sizeDelta.x, py = a.y + PillY;
            Rect pr = n.labelLeft ? Rect.MinMaxRect(a.x - w, py - PillH * 0.5f, a.x, py + PillH * 0.5f)
                                  : Rect.MinMaxRect(a.x, py - PillH * 0.5f, a.x + w, py + PillH * 0.5f);
            Vector2 f = flagRt.anchoredPosition;
            bool clothLeft = flagCloth.pivot.x > 0.5f;
            float cw = flagClothW + 4f;
            Rect fr = Rect.MinMaxRect(clothLeft ? f.x - cw : f.x - 6f, f.y - 4f, clothLeft ? f.x + 6f : f.x + cw, f.y + FlagPole + 4f);
            if (fr.xMin < pr.xMax && fr.xMax > pr.xMin && fr.yMin < pr.yMax && fr.yMax > pr.yMin)
            {
                shift = n.labelLeft ? pr.xMax - fr.xMin + 14f : fr.xMax - pr.xMin + 14f;
                float room = n.labelLeft ? pr.xMin - margin : W - margin - 44f - pr.xMax;   // keep it on the map, off the rail
                shift = Mathf.Clamp(shift, 0f, Mathf.Max(0f, room));
            }
        }
        n.endlessPill.anchoredPosition = new Vector2((n.labelLeft ? -1f : 1f) * shift, PillY);
    }

    void PlayEndless(Node n)
    {
        if (going || !EndlessAllowed(n)) return;   // during the visit's story too: Go skips it, like PLAY
        if (mapScroll != null && mapScroll.velocity.sqrMagnitude > 260f * 260f) return;   // a tap that stops a fling only stops it
        EndlessTipDone();
        Go(n.index, true, n);
    }

    void PlaceLabel(Node n)
    {
        // clear of the node (and of the current level's portal rim, which reaches out to 0.67 of its size)
        float rim = Mathf.InverseLerp(nodeSize, currentNodeSize, n.size);
        float off = n.size * Mathf.Lerp(0.5f, 0.67f, rim) + Mathf.Lerp(30f, 14f, rim);
        n.label.anchoredPosition = n.pos + new Vector2(n.labelLeft ? -off : off, 0f);
    }

    void BuildMotes()
    {
        const int N = 12;
        motes = new RectTransform[N];
        moteImgs = new Image[N];
        moteSeed = new float[N];
        for (int i = 0; i < N; i++)
        {
            Image m = NewImage(moteLayer, "Mote", JourneyIcons.Diamond, new Color(1f, 1f, 1f, 0f));
            m.raycastTarget = false;
            motes[i] = m.rectTransform;
            motes[i].anchorMin = motes[i].anchorMax = Vector2.zero;
            float s = Mathf.Lerp(7f, 15f, Hash(i, 61));
            motes[i].sizeDelta = new Vector2(s, s);
            moteImgs[i] = m;
            moteSeed[i] = Hash(i, 62);
        }
    }

    // Seconds between the next level's beats: shorter the closer you are (up to 45%).
    float TeaseEvery(float heat) => Mathf.Max(1.2f, nextTeaseEvery * Mathf.Lerp(1f, 0.55f, heat));
    float TeaseTravel(float every) => Mathf.Min(1.2f, every * 0.5f);

    // "This way": on the goal's beat a light leaves the head dot (your next step), runs along the rest of the current
    // stretch, speeding up, and sinks into the next level just as it answers (a pulse, a glint, its lock wiggles).
    // Leading lines + motion: the eye follows it from where you are to where you are going. It runs on the goal's own
    // clock (Node.tease, the last TeaseTravel seconds of each beat); quiet during the story and the launch.
    void UpdateTrailSpark(float dt)
    {
        if (trailSpark == null) return;
        Node goal = NodeOf(shownFrontier + 1);
        int N = dotsPerLevel;
        bool on = goal != null && goal.state == State.Next && goal.visible && !busy && !going
                  && dotPos != null && dotPos.Length >= shownFrontier * N;
        float every = on ? TeaseEvery(Mathf.Clamp01(shownProgress)) : 1f, travel = TeaseTravel(every);
        float t0 = on ? goal.tease - (every - travel) : -1f;
        if (t0 < 0f)
        {
            if (trailSpark.enabled) trailSpark.enabled = false;
            return;
        }
        // the points: the head dot (the first unlit one), the dots after it, then the next level's middle
        int lit = Mathf.Clamp(Mathf.FloorToInt(shownProgress * N + 0.001f), 0, N - 1);
        int first = (shownFrontier - 1) * N + lit, last = shownFrontier * N - 1;
        float total = 0f;
        for (int i = first; i < last; i++) total += Vector2.Distance(dotPos[i], dotPos[i + 1]);
        total += Vector2.Distance(dotPos[last], goal.pos);
        float u = Mathf.Clamp01(t0 / travel);
        float along = total * Mathf.Pow(u, 1.6f);   // easing in: pulled toward the goal
        Vector2 at = goal.pos;
        for (int i = first; i <= last; i++)
        {
            Vector2 a = dotPos[i], b = i < last ? dotPos[i + 1] : goal.pos;
            float len = Vector2.Distance(a, b);
            if (along <= len || i == last) { at = Vector2.Lerp(a, b, len > 0.01f ? Mathf.Clamp01(along / len) : 1f); break; }
            along -= len;
        }
        trailSpark.enabled = true;
        trailSpark.rectTransform.anchoredPosition = at;
        float k = Mathf.Sin(u * Mathf.PI);
        Color c = Color.Lerp(good, Color.white, 0.35f);
        c.a = 0.95f * Mathf.Min(1f, k * 1.6f);
        trailSpark.color = c;
        float s = 0.75f + 0.35f * k;
        trailSpark.rectTransform.localScale = new Vector3(s, s, 1f);
    }

    // Lights of the current world rise slowly around its node, in its own colour (an invitation to go there).
    void UpdateMotes(float now)
    {
        Node cur = NodeOf(shownFrontier);
        if (motes == null || cur == null) return;
        Color tint = Color.Lerp(cur.accent, Color.white, 0.35f);
        for (int i = 0; i < motes.Length; i++)
        {
            float speed = Mathf.Lerp(0.12f, 0.22f, Hash(i, 63));
            float ph = Mathf.Repeat(now * speed + moteSeed[i], 1f);
            float ang = (moteSeed[i] * 6.283f) + Mathf.Sin(now * 0.7f + i) * 0.25f;
            float r = cur.size * Mathf.Lerp(0.55f, 1.05f, Hash(i, 64));
            Vector2 p = cur.pos + new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r * 0.6f - 40f + ph * 150f);
            motes[i].anchoredPosition = p;
            motes[i].localRotation = Quaternion.Euler(0f, 0f, now * 40f * (i % 2 == 0 ? 1f : -1f));
            tint.a = Mathf.Sin(ph * Mathf.PI) * 0.85f;
            moteImgs[i].color = tint;
        }
    }

    // The player's character as a map pin standing beside the current level (on the side away from its name, so the
    // progress dots on the path stay in view).
    void BuildPin()
    {
        pin = NewRect(pinLayer, "YouPin");
        pin.anchorMin = pin.anchorMax = Vector2.zero;
        pin.pivot = new Vector2(0.5f, 0f);
        pin.sizeDelta = new Vector2(104f, 136f);
        pin.localScale = new Vector3(0.8f, 0.8f, 1f);   // sized to the denser map
        Image shadow = NewImage(pin, "Shadow", ChallengeIcons.Glow, new Color(0f, 0f, 0f, 0.55f));
        Place(shadow.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(70f, 24f), new Vector2(0.5f, 0.5f));
        shadow.raycastTarget = false;
        pinShadow = shadow.rectTransform;
        pinBody = NewRect(pin, "Body");
        Stretch(pinBody);
        Image tail = NewImage(pinBody, "Tail", JourneyIcons.PinTail, Color.white);
        Place(tail.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(0.5f, 0f));
        tail.raycastTarget = false;
        Image ringI = NewImage(pinBody, "Ring", MenuIcons.Round, Color.white);
        Place(ringI.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(104f, 104f), new Vector2(0.5f, 0f));
        ringI.raycastTarget = false;
        Image mask = NewImage(ringI.rectTransform, "Mask", MenuIcons.Round, new Color(0.08f, 0.1f, 0.2f, 1f));
        Place(mask.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f), new Vector2(0.5f, 0.5f));
        mask.raycastTarget = false;
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        pinFace = new GameObject("Face", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        pinFace.transform.SetParent(mask.rectTransform, false);
        Stretch(pinFace.rectTransform);
        pinFace.texture = MenuIcons.Cube.texture;
        pinFace.color = good;
        pinFace.raycastTarget = false;
    }

    // ------------------------------------------------------------------ build: top bar

    void BuildTopBar()
    {
        topBarRt = NewRect(safeRt, "TopBar");
        topBarRt.anchorMin = new Vector2(0f, 1f);
        topBarRt.anchorMax = new Vector2(1f, 1f);
        topBarRt.pivot = new Vector2(0.5f, 1f);
        topBarRt.sizeDelta = new Vector2(0f, topBarHeight + 40f);
        topBarGroup = topBarRt.gameObject.AddComponent<CanvasGroup>();
        // the bar sits on ink (up behind the notch), and the map melts into it below with a soft fade
        Image solidTop = NewImage(topBarRt, "Ink", null, mapInk);   // opaque: in linear space even 0.9 let the map show through ~35% (the Fade below still melts it in)
        solidTop.rectTransform.anchorMin = new Vector2(0f, 0f);
        solidTop.rectTransform.anchorMax = Vector2.one;
        solidTop.rectTransform.offsetMin = new Vector2(0f, 40f);
        solidTop.rectTransform.offsetMax = new Vector2(0f, 300f);
        solidTop.raycastTarget = true;   // the map's level areas are buttons: a tap on the bar must not reach them
        Image fade = NewImage(topBarRt, "Fade", MenuIcons.Gradient, new Color(mapInk.r, mapInk.g, mapInk.b, 0.9f));
        fade.rectTransform.anchorMin = new Vector2(0f, 0f);
        fade.rectTransform.anchorMax = new Vector2(1f, 0f);
        fade.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        fade.rectTransform.anchoredPosition = new Vector2(0f, 41f - 100f);
        fade.rectTransform.sizeDelta = new Vector2(0f, 200f);
        fade.rectTransform.localScale = new Vector3(1f, -1f, 1f);   // opaque at the top, under the ink
        fade.raycastTarget = false;

        float cy = -topBarHeight * 0.5f + 6f;
        titleText = NewText(topBarRt, "Title", titleFont, 96f, Color.white, TextAlignmentOptions.Left);
        Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(margin - 4f, cy + 14f), new Vector2(420f, 110f), new Vector2(0f, 0.5f));
        titleText.text = "BLOOP";
        titleText.characterSpacing = 2f;
        titleText.enableVertexGradient = true;
        titleText.colorGradient = new VertexGradient(Color.white, Color.white, new Color(1f, 0.86f, 0.5f), new Color(1f, 0.86f, 0.5f));
        Shadow(titleText);
        BuildEyes();

        int best = PlayerPrefs.GetInt("RunnerBest_" + GameLaunchRequest.GameScene, 0);
        bestText = NewText(topBarRt, "Best", bodyFont, 26f, new Color(1f, 1f, 1f, 0.62f), TextAlignmentOptions.Left);
        Place(bestText.rectTransform, new Vector2(0f, 1f), new Vector2(margin + 2f, cy - 50f), new Vector2(420f, 36f), new Vector2(0f, 0.5f));
        bestText.characterSpacing = 8f;
        if (best > 0) bestText.SetText("BEST {0}", best); else bestText.text = "NO BEST YET";
        Shadow(bestText);
        // stars collected (replay goals), beside the best
        starTotalRt = NewRect(topBarRt, "Stars");
        Place(starTotalRt, new Vector2(0f, 1f), new Vector2(margin + 200f, cy - 50f), new Vector2(220f, 36f), new Vector2(0f, 0.5f));
        Image sti = NewImage(starTotalRt, "Icon", JourneyIcons.Star, good);
        Place(sti.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(32f, 32f), new Vector2(0f, 0.5f));
        sti.raycastTarget = false;
        starTotalText = NewText(starTotalRt, "Count", bodyFont, 26f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Left);
        Place(starTotalText.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(180f, 36f), new Vector2(0f, 0.5f));
        starTotalText.characterSpacing = 4f;
        Shadow(starTotalText);

        // settings: round glass, right
        Button gear = NewButton(topBarRt, "Settings", MenuIcons.Round, panel, out RectTransform gearRt);
        gearRt.gameObject.SetActive(!settingsInNavBar);   // moved to the bottom bar, next to CHALLENGES
        Place(gearRt, new Vector2(1f, 1f), new Vector2(-margin, cy), new Vector2(92f, 92f), new Vector2(1f, 0.5f));
        Image gi = NewImage(gearRt, "Icon", MenuIcons.Gear, new Color(1f, 1f, 1f, 0.92f));
        Place(gi.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f), new Vector2(0.5f, 0.5f));
        gi.raycastTarget = false;
        Image gh = NewImage(gearRt, "Hit", null, new Color(0f, 0f, 0f, 0f));
        Place(gh.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124f, 124f), new Vector2(0.5f, 0.5f));
        gear.onClick.AddListener(() => ShowSettings(true));

        // "?": replay the short tutorial any time (scene 3.13 tutorial, Tut313Replay), same look as the gear, left of it
        Button help = NewButton(topBarRt, "Tutorial", MenuIcons.Round, panel, out RectTransform helpRt);
        Place(helpRt, new Vector2(1f, 1f), new Vector2(settingsInNavBar ? -margin : -margin - 92f - 14f, cy), new Vector2(92f, 92f), new Vector2(1f, 0.5f));
        var helpMark = NewText(helpRt, "Mark", titleFont, 58f, new Color(1f, 1f, 1f, 0.92f), TextAlignmentOptions.Center);
        Stretch(helpMark.rectTransform);
        helpMark.rectTransform.offsetMin = new Vector2(0f, 2f);
        helpMark.text = "?";
        Image helpHit = NewImage(helpRt, "Hit", null, new Color(0f, 0f, 0f, 0f));
        Place(helpHit.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(116f, 116f), new Vector2(0.5f, 0.5f));
        help.onClick.AddListener(() => { if (going) return; MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); Tut313Replay.Open(); });

        // diamonds, then coins, hugging their numbers (LayoutPills)
        Image gp = NewImage(topBarRt, "Diamonds", MenuIcons.Pill, panel);
        gp.pixelsPerUnitMultiplier = 32f / 38f;
        gp.raycastTarget = false;
        gemPillRt = gp.rectTransform;
        Place(gemPillRt, new Vector2(1f, 1f), new Vector2(-margin - 2f * (92f + 14f), cy), new Vector2(150f, 76f), new Vector2(1f, 0.5f));
        Image gemI = NewImage(gemPillRt, "Icon", ChUI.Gem, Color.white);
        gemI.preserveAspect = true;
        gemI.raycastTarget = false;
        gemIconRt = gemI.rectTransform;
        Place(gemIconRt, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(48f, 48f), new Vector2(0f, 0.5f));
        gemText = NewText(gemPillRt, "Count", titleFont, 40f, Color.white, TextAlignmentOptions.Left);
        Place(gemText.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f + 48f + 10f, 2f), new Vector2(240f, 60f), new Vector2(0f, 0.5f));

        Image cp = NewImage(topBarRt, "Coins", MenuIcons.Pill, panel);
        cp.pixelsPerUnitMultiplier = 32f / 38f;
        cp.raycastTarget = false;
        coinPillRt = cp.rectTransform;
        Place(coinPillRt, new Vector2(1f, 1f), new Vector2(-margin - 2f * (92f + 14f) - 166f, cy), new Vector2(200f, 76f), new Vector2(1f, 0.5f));
        Image ci = NewImage(coinPillRt, "Icon", MenuIcons.Coin, Color.white);
        ci.raycastTarget = false;
        coinIco = ci.rectTransform;
        Place(coinIco, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(52f, 52f), new Vector2(0f, 0.5f));
        coinCount = NewText(coinPillRt, "Count", titleFont, 42f, Color.white, TextAlignmentOptions.Left);
        Place(coinCount.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f + 52f + 10f, 2f), new Vector2(300f, 60f), new Vector2(0f, 0.5f));

        exploredText = NewText(topBarRt, "Explored", bodyFont, 24f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Right);
        Place(exploredText.rectTransform, new Vector2(1f, 1f), new Vector2(-margin - 4f, cy - 64f), new Vector2(620f, 34f), new Vector2(1f, 0.5f));
        exploredText.characterSpacing = 8f;
        Shadow(exploredText);
    }

    // BLOOP's two O's are eyes: pupils that look at the current level (or follow a scroll) and blink now and then.
    void BuildEyes()
    {
        titleText.ForceMeshUpdate();
        TMP_TextInfo info = titleText.textInfo;
        int found = 0;
        for (int i = 0; i < info.characterCount && found < 2; i++)
        {
            TMP_CharacterInfo c = info.characterInfo[i];
            if (c.character != 'O' || !c.isVisible) continue;
            Vector2 bl = c.bottomLeft, tr = c.topRight;
            Vector2 mid = (bl + tr) * 0.5f;
            float h = tr.y - bl.y;
            Image p = NewImage(titleText.rectTransform, "Pupil", MenuIcons.Round, new Color(0.05f, 0.06f, 0.13f, 1f));
            p.raycastTarget = false;
            RectTransform r = p.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0.5f);
            // the glyph's centre, in the text rect's local space (TMP character positions are relative to its pivot)
            Vector2 pivotOffset = new Vector2((0.5f - titleText.rectTransform.pivot.x) * titleText.rectTransform.rect.width,
                                              (0.5f - titleText.rectTransform.pivot.y) * titleText.rectTransform.rect.height);
            pupilHome[found] = mid - pivotOffset;
            r.anchoredPosition = pupilHome[found];
            float s = h * 0.34f;
            r.sizeDelta = new Vector2(s, s);
            pupilRadius = h * 0.13f;
            Image glint = NewImage(r, "Glint", MenuIcons.Round, new Color(1f, 1f, 1f, 0.9f));
            Place(glint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(s * 0.18f, s * 0.18f), new Vector2(s * 0.3f, s * 0.3f), new Vector2(0.5f, 0.5f));
            glint.raycastTarget = false;
            pupils[found++] = r;
        }
    }

    // ------------------------------------------------------------------ build: dock (the bottom navigation bar)

    // From fast-to-play mobile menus (one dominant call to action, primary actions in the bottom thumb zone, 3-5 icon slots
    // with short labels, nothing in the home-indicator strip): a dark floating bar a little above the safe area's bottom.
    // PLAY is a raised gold disc in the middle (the only gold on the bar, the biggest target; it breathes and a glint crosses
    // it now and then; a "LEVEL 6" ribbon on the captions' line says what it plays - casual saga maps put the level number
    // on their main button); SHOP (your character) and NO ADS on the left, CHALLENGES on the right. ENDLESS is
    // built but hidden (showEndlessButton) - shown, it takes the outer right slot and CHALLENGES the inner one.
    // Reference px on the 1080-wide canvas (1 px = 0.36 pt on an iPhone): bar 148 tall (53 pt), PLAY 196 (71 pt), slots
    // 196 wide.
    const float NavH = 148f, NavLift = 22f, NavInset = 28f;
    const float PlayD = 212f, PlayRise = 40f, BumpPad = 14f;   // PLAY 212 (was 196, 12-04: a little bigger)
    const float SlotIcon = 88f, SlotIconY = 91f, CaptionY = 28f;
    const float PlayGlintEvery = 4.2f;
    const float PlayArrowLift = 14f;   // the arrow sits a little high: the LEVEL ribbon crosses the disc's bottom

    void BuildDock()
    {
        dock = NewRect(safeRt, "BottomBar");   // runtime add-ons look for "BottomBar" (RemoveAdsMenuButton, DifficultyMenuUI312)
        dock.anchorMin = new Vector2(0f, 0f);
        dock.anchorMax = new Vector2(1f, 0f);
        dock.pivot = new Vector2(0.5f, 0f);
        dock.sizeDelta = new Vector2(0f, dockHeight);
        dockGroup = dock.gameObject.AddComponent<CanvasGroup>();
        // the map melts into ink behind the bar; below the bar's middle (and down through the home-indicator strip) it is ink
        float groundTop = NavLift + NavH * 0.4f;
        Image fade = NewImage(dock, "Fade", MenuIcons.Gradient, new Color(mapInk.r, mapInk.g, mapInk.b, 0.94f));
        fade.rectTransform.anchorMin = Vector2.zero;
        fade.rectTransform.anchorMax = new Vector2(1f, 0f);
        fade.rectTransform.offsetMin = new Vector2(0f, groundTop - 2f);
        fade.rectTransform.offsetMax = new Vector2(0f, dockHeight + 60f);
        fade.raycastTarget = false;
        Image solid = NewImage(dock, "Ground", null, mapInk);
        solid.rectTransform.anchorMin = Vector2.zero;
        solid.rectTransform.anchorMax = new Vector2(1f, 0f);
        solid.rectTransform.offsetMin = new Vector2(0f, -400f);
        solid.rectTransform.offsetMax = new Vector2(0f, groundTop);
        solid.raycastTarget = true;   // taps under the bar never fall through to a level area

        navBar = NewRect(dock, "NavBar");
        navBar.anchorMin = Vector2.zero;
        navBar.anchorMax = new Vector2(1f, 0f);
        navBar.pivot = new Vector2(0.5f, 0f);
        // a phone-wide bar in the middle (the same on every portrait screen; a landscape screen keeps it thumb-sized)
        navBar.anchorMin = navBar.anchorMax = new Vector2(0.5f, 0f);
        navBar.sizeDelta = new Vector2(W - 2f * NavInset, NavH);
        navBar.anchoredPosition = new Vector2(0f, NavLift);
        Vector2 mid = new Vector2(0.5f, 0.5f), bottomMid = new Vector2(0.5f, 0f);
        float bumpD = PlayD + 2f * BumpPad, playY = NavH * 0.5f + PlayRise;   // bar space: y up from the bar's bottom
        Color barCol = new Color(0.07f, 0.09f, 0.18f, 1f), rimCol = new Color(1f, 1f, 1f, 0.1f);

        // a soft shadow, a thin light rim round the bar and the bump PLAY sits in, then the body (bar + bump, one shape)
        Image shade = NewImage(navBar, "Shadow", MenuIcons.SoftPill, new Color(0f, 0f, 0f, 0.5f));
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = new Vector2(-26f, -34f);
        shade.rectTransform.offsetMax = new Vector2(26f, 10f);
        shade.raycastTarget = false;
        Image bumpShade = NewImage(navBar, "BumpShadow", ChallengeIcons.Glow, new Color(0f, 0f, 0f, 0.55f));
        Place(bumpShade.rectTransform, bottomMid, new Vector2(0f, playY - 4f), new Vector2(bumpD * 1.45f, bumpD * 1.45f), mid);
        bumpShade.raycastTarget = false;
        Image rim = NewImage(navBar, "Rim", MenuIcons.Pill, rimCol);
        rim.pixelsPerUnitMultiplier = 40f / (NavH * 0.5f + 3f);   // border = half the height: round ends
        Stretch(rim.rectTransform);
        rim.rectTransform.offsetMin = new Vector2(-3f, -3f);
        rim.rectTransform.offsetMax = new Vector2(3f, 3f);
        rim.raycastTarget = false;
        Image bumpRim = NewImage(navBar, "BumpRim", MenuIcons.Round, rimCol);
        Place(bumpRim.rectTransform, bottomMid, new Vector2(0f, playY), new Vector2(bumpD + 6f, bumpD + 6f), mid);
        bumpRim.raycastTarget = false;
        Image body = NewImage(navBar, "Body", MenuIcons.Pill, barCol);
        body.pixelsPerUnitMultiplier = 40f / (NavH * 0.5f);
        Stretch(body.rectTransform);
        body.raycastTarget = true;
        Image bump = NewImage(navBar, "Bump", MenuIcons.Round, barCol);
        Place(bump.rectTransform, bottomMid, new Vector2(0f, playY), new Vector2(bumpD, bumpD), mid);
        bump.raycastTarget = true;

        // slots: two on the left of the bump, one (two with ENDLESS) on the right
        float leftA = NavInset, leftB = W * 0.5f - bumpD * 0.5f - 8f;
        float rightA = W * 0.5f + bumpD * 0.5f + 8f, rightB = W - NavInset;
        float slotW = (leftB - leftA) * 0.5f;
        Color discCol = new Color(0.035f, 0.05f, 0.11f, 1f);

        // SHOP: the equipped character's portrait in a rarity ring (ShopController paints it through Bind)
        RectTransform shopIcon = NavSlot("Shop", Mathf.Lerp(leftA, leftB, 0.25f), slotW, "SHOP", out Button shopBtn, out _);
        Image sd = NewImage(shopIcon, "Disc", MenuIcons.Round, discCol);
        Stretch(sd.rectTransform);
        sd.raycastTarget = false;
        Image sm = NewImage(shopIcon, "Mask", MenuIcons.Round, Color.white);
        Place(sm.rectTransform, mid, Vector2.zero, new Vector2(SlotIcon - 10f, SlotIcon - 10f), mid);
        sm.raycastTarget = false;
        sm.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        shopRaw = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        shopRaw.transform.SetParent(sm.rectTransform, false);
        Stretch(shopRaw.rectTransform);
        shopRaw.texture = MenuIcons.Cube.texture;
        shopRaw.color = new Color(1f, 1f, 1f, 0f);
        shopRaw.raycastTarget = false;
        shopRingImg = NewImage(shopIcon, "Ring", JourneyIcons.ThinRing, good);
        shopRingImg.type = Image.Type.Simple;
        Stretch(shopRingImg.rectTransform);
        shopRingImg.raycastTarget = false;
        shopBtn.onClick.AddListener(OpenShop);

        // NO ADS: an "AD" mark struck through, opening the Remove Ads sheet (RemoveAdsMenuButton sees "RemoveAds" here and
        // adds no pill of its own). Bought (2026-12-07): a gold crown on a gold ring, caption PREMIUM, and the sheet says
        // YOU'RE PREMIUM (restore, debug tools) - RefreshNoAds, live on Ads.RemovedChanged.
        RectTransform adIcon = NavSlot("RemoveAds", Mathf.Lerp(leftA, leftB, 0.75f), slotW, "NO ADS", out Button adBtn, out noAdsCaption);
        Image ad0 = NewImage(adIcon, "Disc", MenuIcons.Round, discCol);
        Stretch(ad0.rectTransform);
        ad0.raycastTarget = false;
        Image adRing = NewImage(adIcon, "Ring", JourneyIcons.ThinRing, new Color(1f, 1f, 1f, 0.32f));
        adRing.type = Image.Type.Simple;
        Stretch(adRing.rectTransform);
        adRing.raycastTarget = false;
        // plain bold letters (the rounded title font's A and D read as "96" this small), struck through by a gold slash
        // with a dark edge so it stays apart from the letters
        var adMark = NewText(adIcon, "AD", bodyFont, 32f, Color.white, TextAlignmentOptions.Center);
        Stretch(adMark.rectTransform);
        adMark.fontStyle = FontStyles.Bold;
        adMark.characterSpacing = 2f;
        adMark.text = "AD";
        Image slashEdge = NewImage(adIcon, "SlashEdge", MenuIcons.Pill, discCol);
        slashEdge.pixelsPerUnitMultiplier = 32f / 7f;
        Place(slashEdge.rectTransform, mid, Vector2.zero, new Vector2(SlotIcon * 0.7f, 14f), mid);
        slashEdge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -40f);
        slashEdge.raycastTarget = false;
        Image slash = NewImage(adIcon, "Slash", MenuIcons.Pill, good);
        slash.pixelsPerUnitMultiplier = 32f / 3.5f;
        Place(slash.rectTransform, mid, Vector2.zero, new Vector2(SlotIcon * 0.66f, 7f), mid);
        slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -40f);
        slash.raycastTarget = false;
        Image crownMark = NewImage(adIcon, "Crown", JourneyIcons.Crown, good);
        Place(crownMark.rectTransform, mid, new Vector2(0f, 2f), new Vector2(SlotIcon * 0.56f, SlotIcon * 0.56f), mid);
        crownMark.raycastTarget = false;
        noAdsMark = adMark; noAdsRing = adRing; noAdsSlash = slash; noAdsSlashEdge = slashEdge; noAdsCrown = crownMark;
        adBtn.onClick.AddListener(() =>
        {
            if (busy || going || Ads.IsShowing) return;
            MenuFeedback.Selection();
            GameAudio.Play(Sfx.UiTap);
            RemoveAdsSheet.Open();
        });
        Ads.RemovedChanged += RefreshNoAds;
        RefreshNoAds();

        // CHALLENGES: gold ring and badge (k/5, or "!" for a completion not seen yet, with a pulsing glow)
        float chalX = showEndlessButton || settingsInNavBar ? Mathf.Lerp(rightA, rightB, 0.25f) : (rightA + rightB) * 0.5f;
        RectTransform chalIcon = NavSlot("Challenges", chalX, slotW, "CHALLENGES", out Button chal, out _);
        chalRt = (RectTransform)chal.transform;
        chalGlow = NewImage(chalIcon, "Glow", ChallengeIcons.Glow, new Color(1f, 0.8f, 0.3f, 0f));
        Place(chalGlow.rectTransform, mid, Vector2.zero, new Vector2(SlotIcon * 2.2f, SlotIcon * 2.2f), mid);
        chalGlow.raycastTarget = false;
        Image cd = NewImage(chalIcon, "Disc", MenuIcons.Round, discCol);
        Stretch(cd.rectTransform);
        cd.raycastTarget = false;
        Image cr = NewImage(chalIcon, "Ring", JourneyIcons.ThinRing, good);
        cr.type = Image.Type.Simple;
        Stretch(cr.rectTransform);
        cr.raycastTarget = false;
        Image cicon = NewImage(chalIcon, "Icon", ChallengeIcons.Scroll, good);
        Place(cicon.rectTransform, mid, Vector2.zero, new Vector2(52f, 52f), mid);
        cicon.raycastTarget = false;
        Image badge = NewImage(chalIcon, "Badge", MenuIcons.Pill, good);
        badge.pixelsPerUnitMultiplier = 32f / 19f;
        Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(24f, 10f), new Vector2(66f, 38f), new Vector2(1f, 1f));
        badge.raycastTarget = false;
        chalBadgeText = NewText(badge.rectTransform, "Count", titleFont, 24f, ink, TextAlignmentOptions.Center);
        Stretch(chalBadgeText.rectTransform);
        chalBadgeText.rectTransform.offsetMin = new Vector2(0f, 2f);
        chal.onClick.AddListener(() =>
        {
            if (busy || going) return;
            MenuFeedback.Selection();
            GameAudio.Play(Sfx.UiTap);
            Report315();
            ChallengesPopup.Open(titleFont, bodyFont, RefreshChallenges, Scene315.InBuild ? GoFor : (System.Action<ChallengeState>)null);
        });
        RefreshChallenges();

        // SETTINGS: a gear next to CHALLENGES (outer right slot; ENDLESS, if ever shown, would share it - settings wins)
        if (settingsInNavBar)
        {
            RectTransform setIcon = NavSlot("SettingsSlot", Mathf.Lerp(rightA, rightB, 0.75f), slotW, "SETTINGS", out Button setBtn, out _);
            Image sd0 = NewImage(setIcon, "Disc", MenuIcons.Round, discCol);
            Stretch(sd0.rectTransform);
            sd0.raycastTarget = false;
            Image sr0 = NewImage(setIcon, "Ring", JourneyIcons.ThinRing, new Color(1f, 1f, 1f, 0.32f));
            sr0.type = Image.Type.Simple;
            Stretch(sr0.rectTransform);
            sr0.raycastTarget = false;
            Image sg0 = NewImage(setIcon, "Icon", MenuIcons.Gear, new Color(1f, 1f, 1f, 0.92f));
            Place(sg0.rectTransform, mid, Vector2.zero, new Vector2(50f, 50f), mid);
            sg0.raycastTarget = false;
            setBtn.onClick.AddListener(() =>
            {
                if (busy || going) return;
                MenuFeedback.Selection();
                GameAudio.Play(Sfx.UiTap);
                ShowSettings(true);
            });
        }

        // ENDLESS (hidden for now, kept): the latest level's world, forever; the caption shows its best
        RectTransform endIcon = NavSlot("Endless", Mathf.Lerp(rightA, rightB, 0.75f), slotW, "ENDLESS", out Button endBtn, out endlessCap);
        endlessDockRt = (RectTransform)endBtn.transform;
        Image ed = NewImage(endIcon, "Disc", MenuIcons.Round, discCol);
        Stretch(ed.rectTransform);
        ed.raycastTarget = false;
        Image er = NewImage(endIcon, "Ring", JourneyIcons.ThinRing, new Color(1f, 1f, 1f, 0.3f));
        er.type = Image.Type.Simple;
        Stretch(er.rectTransform);
        er.raycastTarget = false;
        Image ei = NewImage(endIcon, "Icon", MenuIcons.Infinity, Color.white);
        Place(ei.rectTransform, mid, Vector2.zero, new Vector2(58f, 58f), mid);
        ei.raycastTarget = false;
        endBtn.onClick.AddListener(() => { Node e = NodeOf(frontier - 1); if (EndlessAllowed(e)) Go(e.index, true, e); });
        endlessDockRt.gameObject.SetActive(showEndlessButton && !settingsInNavBar);

        // PLAY: the one gold thing - the latest level, one tap. A disc with a darker gold rim, lit from above, in the bump
        playRoot = NewRect(navBar, "PlayRoot");
        Place(playRoot, bottomMid, new Vector2(0f, playY), new Vector2(PlayD, PlayD), mid);
        playGlow = NewImage(playRoot, "Glow", ChallengeIcons.Glow, new Color(good.r, good.g, good.b, 0.3f));
        Place(playGlow.rectTransform, mid, Vector2.zero, new Vector2(PlayD * 1.7f, PlayD * 1.7f), mid);
        playGlow.raycastTarget = false;
        Button play = NewButton(playRoot, "Play", MenuIcons.Round, new Color(0.8f, 0.5f, 0.1f, 1f), out RectTransform face);
        Stretch(face);
        var ps = face.GetComponent<PressScale>();
        if (ps != null) { ps.pressed = 0.93f; ps.dropPixels = 5f; }
        Image top = NewImage(face, "Face", MenuIcons.Round, good);
        Place(top.rectTransform, mid, new Vector2(0f, 3f), new Vector2(PlayD - 12f, PlayD - 12f), mid);
        top.raycastTarget = false;
        top.gameObject.AddComponent<Mask>().showMaskGraphic = true;   // the light and the glint stay on the disc
        Image lit = NewImage(top.rectTransform, "Light", ChallengeIcons.Glow, new Color(1f, 0.98f, 0.88f, 0.5f));
        Place(lit.rectTransform, mid, new Vector2(0f, PlayD * 0.3f), new Vector2(PlayD * 1.1f, PlayD * 0.72f), mid);
        lit.raycastTarget = false;
        playShine = NewImage(top.rectTransform, "Glint", JourneyIcons.Shine, new Color(1f, 1f, 1f, 0f));
        Place(playShine.rectTransform, mid, new Vector2(-PlayD, 0f), new Vector2(PlayD * 0.42f, PlayD * 1.5f), mid);
        playShine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -24f);
        playShine.raycastTarget = false;
        Image icon = NewImage(top.rectTransform, "Icon", JourneyIcons.PlayArrow, ink);
        Place(icon.rectTransform, mid, new Vector2(0f, PlayArrowLift), new Vector2(PlayD * 0.5f, PlayD * 0.5f), mid);
        icon.raycastTarget = false;
        Image playHit = NewImage(face, "Hit", null, new Color(0f, 0f, 0f, 0f));   // a little bigger than the disc
        Place(playHit.rectTransform, mid, Vector2.zero, new Vector2(PlayD + 36f, PlayD + 36f), mid);
        play.onClick.AddListener(() => Go(frontier, false, NodeOf(frontier)));

        // what PLAY plays, on a ribbon across the bottom of the disc ("LEVEL 6": the node's own number tag, at hand).
        // It sits on the captions' line, so the bar reads SHOP · NO ADS · LEVEL 6 · CHALLENGES · SETTINGS.
        RectTransform ribbon = NewRect(face, "LevelRibbon");
        Image rShade = NewImage(ribbon, "Shade", MenuIcons.Pill, new Color(0f, 0f, 0f, 0.35f));
        rShade.pixelsPerUnitMultiplier = 32f / 22f;
        Stretch(rShade.rectTransform);
        rShade.rectTransform.offsetMin = new Vector2(-2f, -6f);
        rShade.rectTransform.offsetMax = new Vector2(2f, 0f);
        rShade.raycastTarget = false;
        Image rRim = NewImage(ribbon, "Rim", MenuIcons.Pill, new Color(0.55f, 0.33f, 0.05f, 1f));
        rRim.pixelsPerUnitMultiplier = 32f / 22f;
        Stretch(rRim.rectTransform);
        rRim.raycastTarget = false;
        Image rBody = NewImage(ribbon, "Body", MenuIcons.Pill, barCol);
        rBody.pixelsPerUnitMultiplier = 32f / 19f;
        Stretch(rBody.rectTransform);
        rBody.rectTransform.offsetMin = new Vector2(3f, 3f);
        rBody.rectTransform.offsetMax = new Vector2(-3f, -3f);
        rBody.raycastTarget = false;
        var rText = NewText(ribbon, "Label", titleFont, 26f, good, TextAlignmentOptions.Center);
        Stretch(rText.rectTransform);
        rText.rectTransform.offsetMin = new Vector2(0f, 2f);
        rText.characterSpacing = 3f;
        rText.text = "LEVEL " + frontier;
        rText.ForceMeshUpdate();
        // the ribbon's middle on the captions' line (bar space CaptionY), in the face's space (centred at playY)
        Place(ribbon, mid, new Vector2(0f, CaptionY - playY + 2f), new Vector2(rText.preferredWidth + 40f, 44f), mid);

        // back-to-you chip: shows when the current level is off screen - centred above the raised PLAY
        Button rc = NewButton(safeRt, "Recenter", MenuIcons.Pill, new Color(0.06f, 0.08f, 0.16f, 0.96f), out recenterRt);
        rc.image.pixelsPerUnitMultiplier = 32f / 30f;
        Place(recenterRt, new Vector2(0.5f, 0f), new Vector2(0f, dockHeight + 62f), new Vector2(210f, 64f), new Vector2(0.5f, 0.5f));
        Image rcRing = NewImage(recenterRt, "Ring", MenuIcons.Pill, new Color(good.r, good.g, good.b, 0.9f));
        rcRing.pixelsPerUnitMultiplier = 32f / 30f;
        Stretch(rcRing.rectTransform);
        rcRing.raycastTarget = false;
        Image rcIn = NewImage(recenterRt, "Inner", MenuIcons.Pill, new Color(0.06f, 0.08f, 0.16f, 1f));
        rcIn.pixelsPerUnitMultiplier = 32f / 27f;
        Stretch(rcIn.rectTransform);
        rcIn.rectTransform.offsetMin = new Vector2(3f, 3f);
        rcIn.rectTransform.offsetMax = new Vector2(-3f, -3f);
        rcIn.raycastTarget = false;
        recenterArrow = NewImage(recenterRt, "Arrow", MenuIcons.Play, good);
        Place(recenterArrow.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(26f, 26f), new Vector2(0f, 0.5f));
        recenterArrow.raycastTarget = false;
        recenterText = NewText(recenterRt, "Label", titleFont, 26f, good, TextAlignmentOptions.Center);
        Place(recenterText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(16f, 1f), new Vector2(170f, 50f), new Vector2(0.5f, 0.5f));
        recenterText.characterSpacing = 3f;
        rc.onClick.AddListener(() => { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); StartCoroutine(ScrollTo(NodeOf(frontier).pos.y, focusHeight, 0.45f)); });
        recenterRt.gameObject.SetActive(false);

        RefreshDock();
    }

    /// <summary>One slot of the bar, centred at canvas x: the button is the whole slot (wide, easy to hit); returns the
    /// icon's rect (SlotIcon square, above the caption).</summary>
    RectTransform NavSlot(string name, float x, float width, string caption, out Button btn, out TextMeshProUGUI cap)
    {
        btn = NewButton(navBar, name, null, new Color(0f, 0f, 0f, 0f), out RectTransform rt);
        Place(rt, new Vector2(0.5f, 0f), new Vector2(x - W * 0.5f, NavH * 0.5f), new Vector2(width, NavH), new Vector2(0.5f, 0.5f));
        var ps = rt.GetComponent<PressScale>();
        if (ps != null) ps.pressed = 0.9f;
        RectTransform icon = NewRect(rt, "IconArea");
        Place(icon, new Vector2(0.5f, 0f), new Vector2(0f, SlotIconY), new Vector2(SlotIcon, SlotIcon), new Vector2(0.5f, 0.5f));
        cap = NewText(rt, "Caption", titleFont, 24f, new Color(1f, 1f, 1f, 0.78f), TextAlignmentOptions.Center);
        Place(cap.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, CaptionY), new Vector2(width + 20f, 30f), new Vector2(0.5f, 0.5f));
        cap.characterSpacing = 3f;
        cap.text = caption;
        return icon;
    }

    void RefreshNoAds()
    {
        if (noAdsCaption == null) return;
        bool removed = Ads.Removed;
        noAdsCaption.text = removed ? "PREMIUM" : "NO ADS";
        noAdsCaption.color = removed ? new Color(good.r, good.g, good.b, 0.95f) : new Color(1f, 1f, 1f, 0.78f);
        if (noAdsMark != null) noAdsMark.gameObject.SetActive(!removed);
        if (noAdsSlash != null) noAdsSlash.gameObject.SetActive(!removed);
        if (noAdsSlashEdge != null) noAdsSlashEdge.gameObject.SetActive(!removed);
        if (noAdsCrown != null) noAdsCrown.gameObject.SetActive(removed);
        if (noAdsRing != null) noAdsRing.color = removed ? new Color(good.r, good.g, good.b, 0.75f) : new Color(1f, 1f, 1f, 0.32f);
    }

    void RefreshDock()
    {
        int eb = PlayerPrefs.GetInt(EndlessRun.BestKey(GameLaunchRequest.GameScene, Mathf.Max(1, frontier - 1)), 0);
        if (eb > 0) endlessCap.SetText("BEST {0}", eb); else endlessCap.text = "ENDLESS";
    }

    void RefreshChallenges()
    {
        if (chalBadgeText == null) return;
        int unseen = ChallengeSystem.UnseenCount;
        chalBadgeText.text = unseen > 0 ? "!" : ChallengeSystem.DoneCount + "/" + ChallengeSystem.SetSize;
        ((RectTransform)chalBadgeText.transform.parent).sizeDelta = new Vector2(unseen > 0 ? 42f : 70f, 42f);
    }

    // ------------------------------------------------------------------ journey rail (the whole journey at a glance)

    // A slim line at the right edge: one tick per level (gold = explored), your place, the part of the map in view, and a
    // crown at the top - many levels, but a finish you can see. Tap or drag it to fly the map there.
    void BuildRail()
    {
        railRt = NewRect(safeRt, "JourneyRail");
        railRt.anchorMin = new Vector2(1f, 0f);
        railRt.anchorMax = new Vector2(1f, 1f);
        railRt.pivot = new Vector2(1f, 0.5f);
        railRt.offsetMin = new Vector2(-60f, dockHeight + 180f);
        railRt.offsetMax = new Vector2(-16f, -(topBarHeight + 96f));

        Image hit = railRt.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        var input = railRt.gameObject.AddComponent<JourneyRailInput>();
        input.onFraction = OnRail;

        Image line = NewImage(railRt, "Line", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.16f));
        line.pixelsPerUnitMultiplier = 32f / 3f;
        line.raycastTarget = false;
        RectTransform lr = line.rectTransform;
        lr.anchorMin = new Vector2(0.5f, 0f); lr.anchorMax = new Vector2(0.5f, 1f);
        lr.sizeDelta = new Vector2(6f, 0f); lr.anchoredPosition = Vector2.zero;

        Image fill = NewImage(railRt, "Fill", MenuIcons.Pill, new Color(good.r, good.g, good.b, 0.9f));
        fill.pixelsPerUnitMultiplier = 32f / 3f;
        fill.raycastTarget = false;
        railFill = fill.rectTransform;
        railFill.anchorMin = new Vector2(0.5f, 1f); railFill.anchorMax = new Vector2(0.5f, 1f);   // level 1 at the top: it fills downward
        railFill.pivot = new Vector2(0.5f, 1f);
        railFill.sizeDelta = new Vector2(6f, 0f);

        Image win = NewImage(railRt, "InView", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.12f));
        win.pixelsPerUnitMultiplier = 32f / 14f;
        win.raycastTarget = false;
        railWindow = win.rectTransform;
        railWindow.anchorMin = new Vector2(0.5f, 1f); railWindow.anchorMax = new Vector2(0.5f, 1f);
        railWindow.sizeDelta = new Vector2(30f, 0f);

        railTicks = new Image[count];
        for (int i = 0; i < count; i++)
        {
            Image t = NewImage(railRt, "Tick " + (i + 1), JourneyIcons.Diamond, Color.white);
            t.raycastTarget = false;
            RectTransform r = t.rectTransform;
            float f = count > 1 ? (float)i / (count - 1) : 0f;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f - f);
            r.sizeDelta = new Vector2(13f, 13f);
            r.anchoredPosition = Vector2.zero;
            railTicks[i] = t;
        }

        Image crown = NewImage(railRt, "Finish", JourneyIcons.Crown, new Color(good.r, good.g, good.b, 0.9f));
        crown.raycastTarget = false;
        RectTransform cr = crown.rectTransform;
        cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0f);   // the finish, at the bottom
        cr.sizeDelta = new Vector2(30f, 30f);
        cr.anchoredPosition = new Vector2(0f, -36f);   // clear of the "you" marker when you stand on the last level
        railTotal = NewText(railRt, "Total", titleFont, 22f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
        Place(railTotal.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -70f), new Vector2(80f, 28f), new Vector2(0.5f, 0.5f));
        railTotal.text = count.ToString();
        Shadow(railTotal);

        Image you = NewImage(railRt, "You", JourneyIcons.Diamond, Color.white);
        you.raycastTarget = false;
        railYou = you.rectTransform;
        railYou.anchorMin = railYou.anchorMax = new Vector2(0.5f, 1f);
        railYou.sizeDelta = new Vector2(26f, 26f);
        Image youCore = NewImage(railYou, "Core", JourneyIcons.Diamond, good);
        Place(youCore.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f), new Vector2(0.5f, 0.5f));
        youCore.raycastTarget = false;
        railYouText = NewText(railYou, "Level", titleFont, 24f, good, TextAlignmentOptions.Right);
        Place(railYouText.rectTransform, new Vector2(0f, 0.5f), new Vector2(-8f, 1f), new Vector2(70f, 30f), new Vector2(1f, 0.5f));
        Shadow(railYouText);
    }

    float RailFrac(float level) => count > 1 ? Mathf.Clamp01((level - 1f) / (count - 1)) : 0f;

    void RefreshRail()
    {
        if (railTicks == null) return;
        for (int i = 0; i < count; i++)
        {
            State s = nodes[i].state;
            railTicks[i].color = s == State.Cleared || s == State.Open ? good
                               : s == State.Current ? Color.white
                               : s == State.Next || s == State.Soon ? new Color(1f, 1f, 1f, 0.55f) : new Color(1f, 1f, 1f, 0.22f);
            railTicks[i].rectTransform.sizeDelta = s == State.Current ? new Vector2(0f, 0f) : new Vector2(13f, 13f);
        }
        railYouText.SetText("{0}", shownFrontier);
        // on the last level the "you" marker already says its number, right above the finish: no second one under it
        if (railTotal != null) railTotal.gameObject.SetActive(shownFrontier < count);
    }

    void UpdateRail(float c, float viewH, float now)
    {
        if (railRt == null) return;
        float h = railRt.rect.height;
        // your place, and the gold line up to it (with the progress into the next level)
        float you = RailFrac(shownFrontier + (shownFrontier < count ? shownProgress : 0f));
        railFill.sizeDelta = new Vector2(6f, h * you);
        railYou.anchoredPosition = new Vector2(0f, -h * RailFrac(shownFrontier));
        float pulse = 1f + 0.12f * Mathf.Sin(now * 4f);
        railYou.localScale = new Vector3(pulse, pulse, 1f);
        // the map's window: the levels between the dock and the top bar
        float lo = RailFrac(LevelAtY(ZoneY(1f) - c));   // the top of the open zone shows the earlier level
        float hi = RailFrac(LevelAtY(ZoneY(0f) - c));
        railWindow.anchoredPosition = new Vector2(0f, -h * (lo + hi) * 0.5f);
        railWindow.sizeDelta = new Vector2(30f, Mathf.Max(30f, h * (hi - lo) + 24f));
    }

    void OnRail(float fraction, bool tap)
    {
        if (busy || going || sheetK > 0.01f) return;
        float level = 1f + (1f - Mathf.Clamp01(fraction)) * (count - 1);   // the rail reads top (level 1) to bottom
        if (tap) { MenuFeedback.Selection(); StartCoroutine(ScrollTo(YOf(level), 0.5f, 0.3f)); }
        else JumpTo(YOf(level), 0.5f);
    }

    void OpenShop()
    {
        if (busy || going) return;
        var shop = GetComponent<ShopController>();
        if (shop == null) { Debug.LogWarning("[Journey] no ShopController on " + name); return; }
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiTap);
        CloseCard(true);
        shop.Open();
    }

    // ------------------------------------------------------------------ build: level card

    void BuildCard()
    {
        sheet = NewRect(safeRt, "LevelCard");
        Stretch(sheet);
        sheetGroup = sheet.gameObject.AddComponent<CanvasGroup>();
        Image dim = sheet.gameObject.AddComponent<Image>();
        dim.color = new Color(0.01f, 0.015f, 0.04f, 0.55f);
        var dimBtn = sheet.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(() => CloseCard(false));

        cardRt = NewRect(sheet, "Card");
        Place(cardRt, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(W - 36f, 1060f), new Vector2(0.5f, 0f));
        Image bg = cardRt.gameObject.AddComponent<Image>();
        bg.sprite = MenuIcons.Pill; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 32f / 52f;
        bg.color = cardColor;
        cardRt.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // taps on the card stay on it

        // the live world, big
        Image pv = NewImage(cardRt, "Preview", MenuIcons.Pill, Color.black);
        pv.pixelsPerUnitMultiplier = 32f / 40f;
        cardPreview = pv.rectTransform;
        Place(cardPreview, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(W - 36f - 48f, 560f), new Vector2(0.5f, 1f));
        pv.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        pv.raycastTarget = false;
        cardView = new GameObject("World", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        cardView.transform.SetParent(cardPreview, false);
        Stretch(cardView.rectTransform);
        cardView.raycastTarget = false;
        cardFog = new GameObject("Uncharted", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        cardFog.transform.SetParent(cardPreview, false);
        Stretch(cardFog.rectTransform);
        cardFog.raycastTarget = false;
        if (fogShader != null)
        {
            cardFogMat = new Material(fogShader) { name = "JourneyFog (cardRt)" };
            cardFogMat.SetVector("_Size", new Vector4(990f, 560f, 0f, 0f));
            cardFogMat.SetVector("_Reveal", new Vector4(-400f, -300f, 80f, 0.6f));
            cardFogMat.SetVector("_Drift", new Vector4(26f, 9f, 0.006f, 0.97f));
            cardFog.material = cardFogMat;
        }
        cardTint = NewImage(cardPreview, "Tint", null, new Color(0.02f, 0.03f, 0.08f, 0f));
        Stretch(cardTint.rectTransform);
        cardTint.raycastTarget = false;
        Image vig = NewImage(cardPreview, "Fade", MenuIcons.Gradient, cardColor);
        vig.rectTransform.anchorMin = Vector2.zero;
        vig.rectTransform.anchorMax = new Vector2(1f, 0f);
        vig.rectTransform.pivot = new Vector2(0.5f, 0f);
        vig.rectTransform.sizeDelta = new Vector2(0f, 300f);
        vig.raycastTarget = false;
        cardLock = NewImage(cardPreview, "Lock", MenuIcons.Lock, Color.white);
        Place(cardLock.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(110f, 110f), new Vector2(0.5f, 0.5f));
        cardLock.raycastTarget = false;

        cardChip = NewImage(cardPreview, "Chip", MenuIcons.Pill, good);
        cardChip.pixelsPerUnitMultiplier = 32f / 22f;
        Place(cardChip.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -26f), new Vector2(220f, 48f), new Vector2(0f, 1f));
        cardChip.raycastTarget = false;
        cardChipText = NewText(cardChip.rectTransform, "Label", titleFont, 26f, ink, TextAlignmentOptions.Center);
        Stretch(cardChipText.rectTransform);
        cardChipText.rectTransform.offsetMin = new Vector2(0f, 2f);
        cardChipText.characterSpacing = 5f;

        cardNum = NewText(cardPreview, "Number", titleFont, 30f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.BottomLeft);
        Place(cardNum.rectTransform, Vector2.zero, new Vector2(40f, 104f), new Vector2(800f, 44f), Vector2.zero);
        cardNum.characterSpacing = 10f;
        Shadow(cardNum);
        cardName = NewText(cardPreview, "Name", titleFont, 76f, Color.white, TextAlignmentOptions.BottomLeft);
        Place(cardName.rectTransform, Vector2.zero, new Vector2(36f, 22f), new Vector2(900f, 92f), Vector2.zero);
        cardName.enableAutoSizing = true;
        cardName.fontSizeMin = 44f;
        cardName.fontSizeMax = 76f;
        Shadow(cardName);

        Button close = NewButton(cardPreview, "Close", MenuIcons.Round, new Color(0.02f, 0.03f, 0.08f, 0.6f), out RectTransform closeRt);
        Place(closeRt, new Vector2(1f, 1f), new Vector2(-22f, -22f), new Vector2(84f, 84f), new Vector2(1f, 1f));
        Image x = NewImage(closeRt, "X", ChallengeIcons.Cross, Color.white);
        Place(x.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f), new Vector2(0.5f, 0.5f));
        x.raycastTarget = false;
        close.onClick.AddListener(() => CloseCard(false));

        // the level's stars (replay goals), top right beside the close button
        cardStars = new Image[JourneyStars.Max];
        for (int s = 0; s < cardStars.Length; s++)
        {
            Image st = NewImage(cardPreview, "Star" + (s + 1), JourneyIcons.Star, Color.white);
            float step = cardStars.Length > 3 ? 48f : 60f, csz = cardStars.Length > 3 ? 46f : 56f;
            Place(st.rectTransform, new Vector2(1f, 1f), new Vector2(-128f - (cardStars.Length - 1 - s) * step, -30f - (56f - csz) * 0.5f), new Vector2(csz, csz), new Vector2(1f, 1f));
            st.raycastTarget = false;
            cardStars[s] = st;
        }

        // info: one line, then the progress bar (current / next levels)
        cardInfo = NewText(cardRt, "Info", bodyFont, 31f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.TopLeft);
        Place(cardInfo.rectTransform, new Vector2(0f, 1f), new Vector2(48f, -24f - 560f - 30f), new Vector2(W - 36f - 96f, 90f), new Vector2(0f, 1f));
        cardInfo.textWrappingMode = TextWrappingModes.Normal;

        Image track = NewImage(cardRt, "Bar", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.1f));
        track.pixelsPerUnitMultiplier = 32f / 12f;
        track.raycastTarget = false;
        cardBar = track.rectTransform;
        Place(cardBar, new Vector2(0f, 1f), new Vector2(48f, -24f - 560f - 140f), new Vector2(W - 36f - 96f - 230f, 26f), new Vector2(0f, 1f));
        Image fill = NewImage(cardBar, "Fill", MenuIcons.Pill, good);
        fill.pixelsPerUnitMultiplier = 32f / 12f;
        fill.raycastTarget = false;
        cardBarFill = fill.rectTransform;
        cardBarFill.anchorMin = Vector2.zero; cardBarFill.anchorMax = new Vector2(0f, 1f); cardBarFill.pivot = new Vector2(0f, 0.5f);
        cardBarFill.sizeDelta = new Vector2(26f, 0f);
        // the record line: a white tick where the best run ended (the map's flag, small)
        Image tick = NewImage(cardBarFill, "Best", MenuIcons.Pill, Color.white);
        tick.pixelsPerUnitMultiplier = 32f / 3f;
        tick.raycastTarget = false;
        Place(tick.rectTransform, new Vector2(1f, 0.5f), new Vector2(-3f, 0f), new Vector2(6f, 44f), new Vector2(0.5f, 0.5f));
        cardPct = NewText(cardRt, "Pct", titleFont, 36f, good, TextAlignmentOptions.Right);
        Place(cardPct.rectTransform, new Vector2(1f, 1f), new Vector2(-48f, -24f - 560f - 128f), new Vector2(240f, 50f), new Vector2(1f, 1f));

        // buttons: PLAY (gold, wide) + ENDLESS (glass)
        Button cp = NewButton(cardRt, "Play", MenuIcons.Pill, good, out cardPlayRt);
        cardPlayImg = cp.image;
        cardPlayImg.pixelsPerUnitMultiplier = 32f / 66f;
        Place(cardPlayRt, Vector2.zero, new Vector2(36f, 36f), new Vector2(600f, 140f), Vector2.zero);
        var cps = cardPlayRt.GetComponent<PressScale>(); if (cps != null) cps.dropPixels = 5f;
        cardPlayLabel = NewText(cardPlayRt, "Label", titleFont, 54f, ink, TextAlignmentOptions.Center);
        Place(cardPlayLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(560f, 64f), new Vector2(0.5f, 0.5f));
        cardPlayLabel.characterSpacing = 5f;
        cardPlaySub = NewText(cardPlayRt, "Sub", bodyFont, 22f, new Color(ink.r, ink.g, ink.b, 0.78f), TextAlignmentOptions.Center);
        Place(cardPlaySub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -32f), new Vector2(560f, 30f), new Vector2(0.5f, 0.5f));
        cardPlaySub.characterSpacing = 4f;
        cp.onClick.AddListener(() =>
        {
            if (cardNode == null) return;
            bool open = IsOpen(cardNode);
            Node target = open ? cardNode : NodeOf(frontier);
            Go(target.index, false, target);
        });

        Button ce = NewButton(cardRt, "Endless", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.1f), out cardEndlessRt);
        ce.image.pixelsPerUnitMultiplier = 32f / 66f;
        Place(cardEndlessRt, new Vector2(1f, 0f), new Vector2(-36f, 36f), new Vector2(W - 36f - 72f - 600f - 24f, 140f), new Vector2(1f, 0f));
        Image cei = NewImage(cardEndlessRt, "Icon", MenuIcons.Infinity, Color.white);
        Place(cei.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(62f, 62f), new Vector2(0.5f, 0.5f));
        cei.raycastTarget = false;
        cardEndlessLabel = NewText(cardEndlessRt, "Label", bodyFont, 22f, Color.white, TextAlignmentOptions.Center);
        Place(cardEndlessLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(300f, 30f), new Vector2(0.5f, 0.5f));
        cardEndlessLabel.characterSpacing = 5f;
        ce.onClick.AddListener(() => { if (EndlessAllowed(cardNode)) { EndlessTipDone(); Go(cardNode.index, true, cardNode); } });

        sheetGroup.alpha = 0f;
        sheet.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ build: settings (as MainUi, plus how-to-play)

    void BuildSettings()
    {
        settingsRt = NewRect(safeRt, "Settings");
        Stretch(settingsRt);
        Image dim = settingsRt.gameObject.AddComponent<Image>();
        dim.color = new Color(0.01f, 0.02f, 0.05f, 0.74f);
        var dimBtn = settingsRt.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(() => ShowSettings(false));

        // RESET GAME, UNLOCK ALL and the DEBUG row: editor + phones installed from Xcode only, never in the App Store
        // build (DevBuild, 2026-12-07 go-live). Store card = the rows + HOW TO PLAY / GAME CENTER + the privacy pills.
        bool dbg = DevBuild.On;
        RectTransform sheetRt = NewRect(settingsRt, "Card");
        bool rem = Scene315.InBuild;   // + REMINDERS (rows a little closer)
        float cardH = (dbg ? 1660f + QuestDebugRowH : 1180f) + (rem ? 86f : 0f) + PrivacyFootH;   // + the small privacy pills at the foot
        Place(sheetRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, cardH), new Vector2(0.5f, 0.5f));
        if (rem)
        {
            settingsCard = sheetRt;
            settingsCardH = cardH;
            FitSettingsCard();
        }
        Image cb = sheetRt.gameObject.AddComponent<Image>();
        cb.sprite = MenuIcons.Pill; cb.type = Image.Type.Sliced; cb.pixelsPerUnitMultiplier = 32f / 36f;
        cb.color = new Color(0.07f, 0.09f, 0.18f, 0.98f);
        sheetRt.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        var title = NewText(sheetRt, "Title", titleFont, 60f, Color.white, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(700f, 90f), new Vector2(0.5f, 1f));
        title.text = "SETTINGS";
        title.characterSpacing = 4f;

        // Close: a round frosted button in the card's top-right corner, level with the title (tapping the dim still works).
        Button close = NewButton(sheetRt, "Close", MenuIcons.Round, new Color(1f, 1f, 1f, 0.12f), out RectTransform closeRt);
        Place(closeRt, new Vector2(1f, 1f), new Vector2(-40f, -101f), new Vector2(86f, 86f), new Vector2(1f, 0.5f));   // centred on the title
        Image closeX = NewImage(closeRt, "X", JourneyIcons.Close, new Color(1f, 1f, 1f, 0.92f));
        Place(closeX.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 38f), new Vector2(0.5f, 0.5f));
        closeX.raycastTarget = false;
        close.onClick.AddListener(() => ShowSettings(false));

        float y = -240f;   // rows start clear of the title + close button (header band)
        float rowStep = rem ? 134f : 150f;
        ChoiceRow(sheetRt, "MUSIC", y, "ON", "OFF", () => GameAudio.MusicOn, v => GameAudio.MusicOn = v); y -= rowStep;
        ChoiceRow(sheetRt, "SOUND", y, "ON", "OFF", () => GameAudio.SoundOn, v => GameAudio.SoundOn = v); y -= rowStep;
        ChoiceRow(sheetRt, "HAPTICS", y, "ON", "OFF", () => SaveSystem.Data.settings.haptics, v => { SaveSystem.Data.settings.haptics = v; SaveSystem.MarkDirty(); }); y -= rowStep;
        if (rem) { ReminderRow(sheetRt, y); y -= rowStep + 16f; }
        // a line under the controls row says how the picked controls work (and that Auto eases a little on swipe)
        var controlsHint = NewText(sheetRt, "ControlsHint", bodyFont, 24f, new Color(1f, 1f, 1f, 0.62f), TextAlignmentOptions.Right);
        Place(controlsHint.rectTransform, new Vector2(1f, 1f), new Vector2(-70f, y - 86f), new Vector2(760f, 34f), new Vector2(1f, 0.5f));
        controlsHint.enableAutoSizing = true; controlsHint.fontSizeMin = 18f; controlsHint.fontSizeMax = 24f;
        void ControlsHint() => controlsHint.text = ControlSettings.Mode == ControlMode.Flick
            ? "Swipe sideways to roll, up/down to flip. Auto eases a little."
            : "Tap the left / right side to roll, double-tap to flip.";
        ControlsHint();
        ChoiceRow(sheetRt, "CONTROLS", y, "TAP", "SWIPE", () => ControlSettings.Mode == ControlMode.TapDoubleTap,
                  v => { ControlSettings.Mode = v ? ControlMode.TapDoubleTap : ControlMode.Flick; ControlsHint(); }); y -= 200f;
        DifficultyRow(sheetRt, y); y -= 150f;   // was a pill above PLAY

        UnityEngine.Events.UnityAction howToPlay = () => { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); Tut313Replay.Open(); };
        if (GameCenter315.Available)
        {
            // iPhone / iPad: HOW TO PLAY and GAME CENTER (Apple's leaderboards sheet) share the row - the card keeps its size
            HalfButton(sheetRt, "HOW TO PLAY", -195f, y, new Color(1f, 1f, 1f, 0.12f), Color.white, howToPlay);
            HalfButton(sheetRt, "GAME CENTER", 195f, y, new Color(0.35f, 0.85f, 0.55f, 0.2f), new Color(0.82f, 1f, 0.88f),
                       () => { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); GameCenter315.ShowLeaderboards(); });
        }
        else WideButton(sheetRt, "HOW TO PLAY", y, new Color(1f, 1f, 1f, 0.12f), Color.white, howToPlay);
        y -= 140f;
        if (dbg)
        {
            WideButton(sheetRt, "RESET GAME", y, new Color(danger.r, danger.g, danger.b, 0.22f), new Color(1f, 0.82f, 0.82f), () => ShowResetConfirm(true));
            y -= 140f;
            // UNLOCK ALL (debug): toggles SaveSystem.UnlockAllDebug - every level + character open.
            bool unlocked = SaveSystem.UnlockAllDebug;
            WideButton(sheetRt, unlocked ? "ALL UNLOCKED  ·  TAP TO UNDO" : "UNLOCK ALL", y,
                       new Color(1f, 0.6f, 0.25f, unlocked ? 0.35f : 0.2f), new Color(1f, 0.88f, 0.75f),
                       () => { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); SaveSystem.UnlockAllDebug = !SaveSystem.UnlockAllDebug; Reload(); });
            y -= 150f;

            var tag = NewText(sheetRt, "DebugTag", bodyFont, 22f, new Color(1f, 0.6f, 0.4f, 0.9f), TextAlignmentOptions.Left);
            Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(72f, y + 40f), new Vector2(500f, 30f), new Vector2(0f, 0.5f));
            tag.text = "DEBUG";
            tag.characterSpacing = 6f;
            y -= 30f;
            Button a = NewButton(sheetRt, "Dev+1000", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.12f), out RectTransform aRt);
            Place(aRt, new Vector2(0.5f, 1f), new Vector2(-190f, y), new Vector2(340f, 110f), new Vector2(0.5f, 0.5f));
            var al = NewText(aRt, "L", bodyFont, 28f, Color.white, TextAlignmentOptions.Center); Stretch(al.rectTransform); al.text = "DEV  +1000";
            a.onClick.AddListener(() => SaveSystem.AddCoins(1000));
            Button r = NewButton(sheetRt, "ReplayUnlock", MenuIcons.Pill, new Color(good.r, good.g, good.b, 0.25f), out RectTransform rRt);
            Place(rRt, new Vector2(0.5f, 1f), new Vector2(190f, y), new Vector2(340f, 110f), new Vector2(0.5f, 0.5f));
            var rl = NewText(rRt, "L", bodyFont, 28f, Color.white, TextAlignmentOptions.Center); Stretch(rl.rectTransform); rl.text = "REPLAY UNLOCK";
            r.onClick.AddListener(DebugReplayUnlock);
            // side quests (curve scenes): tickets back to full / progress back to the start (characters already freed stay)
            y -= QuestDebugRowH;
            DebugPill(sheetRt, "QuestTickets", "QUEST TICKETS", -190f, y, new Color(0.95f, 0.45f, 0.75f, 0.25f), () => { CurveLevel.Quest.CurveQuest.DebugRefillAll(); Reload(); });
            DebugPill(sheetRt, "QuestReset", "QUESTS RESET", 190f, y, new Color(1f, 1f, 1f, 0.12f), () => { CurveLevel.Quest.CurveQuest.DebugResetAll(); Reload(); });
        }
        PrivacyRow(sheetRt);
        BuildResetConfirm();
        settingsRt.gameObject.SetActive(false);
    }

    const float QuestDebugRowH = 130f;

    void DebugPill(RectTransform parent, string name, string label, float x, float y, Color fill, System.Action tap)
    {
        Button b = NewButton(parent, name, MenuIcons.Pill, fill, out RectTransform rt);
        Place(rt, new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(340f, 110f), new Vector2(0.5f, 0.5f));
        var l = NewText(rt, "L", bodyFont, 28f, Color.white, TextAlignmentOptions.Center); Stretch(l.rectTransform); l.text = label;
        b.onClick.AddListener(() => { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); tap(); });
    }

    // PRIVACY (2026-12-05): two small, quiet pills at the card's foot - not a daily thing. PRIVACY POLICY always opens the
    // policy page; PRIVACY OPTIONS (Google's consent form again) only for players who need it (EEA / UK - PrivacyLinks),
    // re-checked each time Settings opens because Google's consent check answers a moment after launch.
    const float PrivacyFootH = 80f;
    RectTransform privacyPolicyRt, privacyOptionsRt;

    void PrivacyRow(RectTransform sheetRt)
    {
        Color fill = new Color(1f, 1f, 1f, 0.07f), ink = new Color(1f, 1f, 1f, 0.62f);
        Button p = NewButton(sheetRt, "PrivacyPolicy", MenuIcons.Pill, fill, out privacyPolicyRt);
        p.image.pixelsPerUnitMultiplier = 32f / 31f;   // round ends at this small height
        var pl = NewText(privacyPolicyRt, "L", bodyFont, 21f, ink, TextAlignmentOptions.Center); Stretch(pl.rectTransform);
        pl.text = "PRIVACY POLICY"; pl.characterSpacing = 4f; pl.raycastTarget = false;
        p.onClick.AddListener(() => { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); PrivacyLinks.OpenPolicy(); });

        Button o = NewButton(sheetRt, "PrivacyOptions", MenuIcons.Pill, fill, out privacyOptionsRt);
        o.image.pixelsPerUnitMultiplier = 32f / 31f;
        var ol = NewText(privacyOptionsRt, "L", bodyFont, 21f, ink, TextAlignmentOptions.Center); Stretch(ol.rectTransform);
        ol.text = "PRIVACY OPTIONS"; ol.characterSpacing = 4f; ol.raycastTarget = false;
        o.onClick.AddListener(() => { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); PrivacyLinks.ShowOptions(); });
        LayoutPrivacyRow();
    }

    // one pill centred, or two side by side when the options apply to this player
    void LayoutPrivacyRow()
    {
        if (privacyPolicyRt == null) return;
        bool opts = PrivacyLinks.OptionsRequired;
        privacyOptionsRt.gameObject.SetActive(opts);
        Vector2 size = new Vector2(290f, 66f);
        Place(privacyPolicyRt, new Vector2(0.5f, 0f), new Vector2(opts ? -155f : 0f, 44f), size, new Vector2(0.5f, 0f));
        Place(privacyOptionsRt, new Vector2(0.5f, 0f), new Vector2(155f, 44f), size, new Vector2(0.5f, 0f));
    }

    // REMINDERS (3.15): ON / OFF for the daily reward reminder. ON asks the OS (the player chose it, so that is the right
    // moment); if the phone blocks them, ON opens the phone's settings and a line says so.
    void ReminderRow(RectTransform sheetRt, float y)
    {
        var l = NewText(sheetRt, "REMINDERS", bodyFont, 34f, Color.white, TextAlignmentOptions.Left);
        Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(70f, y + 12f), new Vector2(330f, 60f), new Vector2(0f, 0.5f));
        l.text = "REMINDERS"; l.characterSpacing = 6f;
        var hint = NewText(sheetRt, "RemindersHint", bodyFont, 21f, new Color(1f, 1f, 1f, 0.55f), TextAlignmentOptions.Left);
        Place(hint.rectTransform, new Vector2(0f, 1f), new Vector2(72f, y - 30f), new Vector2(330f, 30f), new Vector2(0f, 0.5f));
        hint.enableAutoSizing = true; hint.fontSizeMin = 16f; hint.fontSizeMax = 21f;
        Button ba = NewButton(sheetRt, "RemindersON", MenuIcons.Pill, Color.white, out RectTransform ra);
        Place(ra, new Vector2(1f, 1f), new Vector2(-70f - 210f, y), new Vector2(200f, 112f), new Vector2(1f, 0.5f));
        Button bb = NewButton(sheetRt, "RemindersOFF", MenuIcons.Pill, Color.white, out RectTransform rb);
        Place(rb, new Vector2(1f, 1f), new Vector2(-70f, y), new Vector2(200f, 112f), new Vector2(1f, 0.5f));
        var ta = NewText(ra, "T", titleFont, 32f, Color.white, TextAlignmentOptions.Center); Stretch(ta.rectTransform); ta.text = "ON";
        var tb = NewText(rb, "T", titleFont, 32f, Color.white, TextAlignmentOptions.Center); Stretch(tb.rectTransform); tb.text = "OFF";
        Color inkC = new Color(0.08f, 0.09f, 0.14f), off = new Color(1f, 1f, 1f, 0.12f);
        void Show()
        {
            bool on = DailyNotify315.IsOn;
            ba.image.color = on ? Color.white : off; bb.image.color = on ? off : Color.white;
            ta.color = on ? inkC : Color.white; tb.color = on ? Color.white : inkC;
            hint.text = DailyNotify315.BlockedByOS && Daily315.Save.notifyWanted ? "Blocked in your phone settings"
                      : on ? "One a day, when a reward is ready" : "Daily reward reminders";
            hint.color = DailyNotify315.BlockedByOS && Daily315.Save.notifyWanted ? new Color(1f, 0.75f, 0.5f, 0.85f) : new Color(1f, 1f, 1f, 0.55f);
        }
        reminderRefresh = Show;
        Show();
        ba.onClick.AddListener(() =>
        {
            MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap);
            if (DailyNotify315.BlockedByOS) { Daily315.Save.notifyWanted = true; SaveSystem.MarkDirty(); DailyNotify315.OpenPhoneSettings(); Show(); return; }
            if (DailyNotify315.Instance != null) DailyNotify315.Instance.SetWanted(true, _ => Show());
            Show();
        });
        bb.onClick.AddListener(() =>
        {
            MenuFeedback.Selection(); GameAudio.Play(Sfx.UiBack);
            if (DailyNotify315.Instance != null) DailyNotify315.Instance.SetWanted(false);
            else { Daily315.Save.notifyWanted = false; SaveSystem.MarkDirty(); }
            Show();
        });
    }

    // DIFFICULTY: the current mode ("AUTO 4.2" / "HARD") on a wide pill; tap = the difficulty panel a run's pause opens too
    void DifficultyRow(RectTransform sheetRt, float y)
    {
        var l = NewText(sheetRt, "DIFFICULTY", bodyFont, 34f, Color.white, TextAlignmentOptions.Left);
        Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(70f, y), new Vector2(330f, 120f), new Vector2(0f, 0.5f));
        l.text = "DIFFICULTY";
        l.characterSpacing = 6f;
        Button b = NewButton(sheetRt, "DifficultyRow", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.12f), out RectTransform rt);
        Place(rt, new Vector2(1f, 1f), new Vector2(-70f, y), new Vector2(410f, 112f), new Vector2(1f, 0.5f));
        diffValue = NewText(rt, "Value", titleFont, 32f, Color.white, TextAlignmentOptions.Center);
        Stretch(diffValue.rectTransform);
        diffValue.rectTransform.offsetMax = new Vector2(-36f, 0f);
        diffValue.characterSpacing = 3f;
        Image chev = NewImage(rt, "Chevron", JourneyIcons.PlayArrow, new Color(1f, 1f, 1f, 0.7f));
        Place(chev.rectTransform, new Vector2(1f, 0.5f), new Vector2(-30f, 0f), new Vector2(30f, 30f), new Vector2(1f, 0.5f));
        chev.raycastTarget = false;
        RefreshDifficultyRow();
        b.onClick.AddListener(() =>
        {
            MenuFeedback.Selection();
            GameAudio.Play(Sfx.UiTap);
            DifficultyPanel312.Open(titleFont, bodyFont, false, RefreshDifficultyRow);
        });
    }

    void RefreshDifficultyRow()
    {
        if (diffValue == null) return;
        DifficultyMode312 m = DifficultySettings312.Mode;
        // Auto's number stays hidden with the rest of the skill readout (RatingText312.Show): "AUTO" alone
        float skill = m == DifficultyMode312.Auto && RatingText312.Show ? AutoSave312.Load().lastSkill : -1f;
        diffValue.text = skill >= 0f ? "AUTO " + skill.ToString("0.0") : DifficultySettings312.Name(m);
    }

    void WideButton(RectTransform parent, string label, float y, Color fill, Color text, UnityEngine.Events.UnityAction act)
    {
        Button b = NewButton(parent, label, MenuIcons.Pill, fill, out RectTransform rt);
        Place(rt, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(760f, 112f), new Vector2(0.5f, 0.5f));
        var l = NewText(rt, "L", titleFont, 34f, text, TextAlignmentOptions.Center);
        Stretch(l.rectTransform);
        l.text = label;
        l.characterSpacing = 6f;
        b.onClick.AddListener(act);
    }

    // half of a WideButton row (x = centre offset): two side by side fill the same 760 width
    void HalfButton(RectTransform parent, string label, float x, float y, Color fill, Color text, UnityEngine.Events.UnityAction act)
    {
        Button b = NewButton(parent, label, MenuIcons.Pill, fill, out RectTransform rt);
        Place(rt, new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(370f, 112f), new Vector2(0.5f, 0.5f));
        var l = NewText(rt, "L", titleFont, 30f, text, TextAlignmentOptions.Center);
        Stretch(l.rectTransform);
        l.text = label;
        l.characterSpacing = 3f;
        l.enableAutoSizing = true; l.fontSizeMin = 22f; l.fontSizeMax = 30f;
        b.onClick.AddListener(act);
    }

    void ChoiceRow(RectTransform sheetRt, string label, float y, string a, string b, System.Func<bool> isA, System.Action<bool> setA)
    {
        var l = NewText(sheetRt, label, bodyFont, 34f, Color.white, TextAlignmentOptions.Left);
        Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(70f, y), new Vector2(330f, 120f), new Vector2(0f, 0.5f));
        l.text = label; l.characterSpacing = 6f;
        Button ba = NewButton(sheetRt, label + a, MenuIcons.Pill, Color.white, out RectTransform ra);
        Place(ra, new Vector2(1f, 1f), new Vector2(-70f - 210f, y), new Vector2(200f, 112f), new Vector2(1f, 0.5f));
        Button bb = NewButton(sheetRt, label + b, MenuIcons.Pill, Color.white, out RectTransform rb);
        Place(rb, new Vector2(1f, 1f), new Vector2(-70f, y), new Vector2(200f, 112f), new Vector2(1f, 0.5f));
        var ta = NewText(ra, "T", titleFont, 32f, Color.white, TextAlignmentOptions.Center); Stretch(ta.rectTransform); ta.text = a;
        var tb = NewText(rb, "T", titleFont, 32f, Color.white, TextAlignmentOptions.Center); Stretch(tb.rectTransform); tb.text = b;
        Color inkC = new Color(0.08f, 0.09f, 0.14f), off = new Color(1f, 1f, 1f, 0.12f);
        void Show() { bool A = isA(); ba.image.color = A ? Color.white : off; bb.image.color = A ? off : Color.white; ta.color = A ? inkC : Color.white; tb.color = A ? Color.white : inkC; }
        Show();
        ba.onClick.AddListener(() => { setA(true); Show(); MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); });
        bb.onClick.AddListener(() => { setA(false); Show(); MenuFeedback.Selection(); GameAudio.Play(Sfx.UiBack); });
    }

    // short screens (iPad): the settings card scales down to fit the safe area (again after a rotation)
    void FitSettingsCard()
    {
        if (settingsCard == null) return;
        float sc = ScreenFit.Wide ? Screen.height / 1920f   // landscape: the canvas matches the height (ScreenFit)
                 : Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(Screen.width / 1080f, 2f), Mathf.Log(Screen.height / 1920f, 2f), 0.5f));
        float fit = Mathf.Clamp((Screen.safeArea.height / Mathf.Max(0.01f, sc) - 60f) / settingsCardH, 0.7f, 1f);
        settingsCard.localScale = new Vector3(fit, fit, 1f);
    }

    void BuildResetConfirm()
    {
        resetSheet = NewRect(settingsRt, "ResetConfirm");
        Stretch(resetSheet);
        Image dim = resetSheet.gameObject.AddComponent<Image>();
        dim.color = new Color(0.01f, 0.02f, 0.05f, 0.6f);
        var dimBtn = resetSheet.gameObject.AddComponent<Button>();
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(() => ShowResetConfirm(false));
        RectTransform c = NewRect(resetSheet, "Card");
        Place(c, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 600f), new Vector2(0.5f, 0.5f));
        Image bg = c.gameObject.AddComponent<Image>();
        bg.sprite = MenuIcons.Pill; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 32f / 36f;
        bg.color = new Color(0.1f, 0.08f, 0.16f, 1f);
        c.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        var t = NewText(c, "Title", titleFont, 54f, Color.white, TextAlignmentOptions.Center);
        Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(720f, 80f), new Vector2(0.5f, 1f));
        t.text = "RESET GAME?";
        var b = NewText(c, "Body", bodyFont, 32f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Center);
        Place(b.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -165f), new Vector2(700f, 200f), new Vector2(0.5f, 1f));
        b.text = "Coins, levels, characters, best scores and the tutorial all start over.\nThis cannot be undone.";
        b.textWrappingMode = TextWrappingModes.Normal;
        Button cancel = NewButton(c, "Cancel", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.14f), out RectTransform cRt);
        Place(cRt, new Vector2(0.5f, 0f), new Vector2(-180f, 70f), new Vector2(330f, 120f), new Vector2(0.5f, 0f));
        var cl = NewText(cRt, "L", titleFont, 34f, Color.white, TextAlignmentOptions.Center); Stretch(cl.rectTransform); cl.text = "CANCEL";
        cancel.onClick.AddListener(() => ShowResetConfirm(false));
        Button ok = NewButton(c, "Reset", MenuIcons.Pill, danger, out RectTransform oRt);
        Place(oRt, new Vector2(0.5f, 0f), new Vector2(180f, 70f), new Vector2(330f, 120f), new Vector2(0.5f, 0f));
        var ol = NewText(oRt, "L", titleFont, 34f, Color.white, TextAlignmentOptions.Center); Stretch(ol.rectTransform); ol.text = "RESET";
        ok.onClick.AddListener(() => { MenuFeedback.Medium(); GameAudio.Play(Sfx.UiTap); SaveSystem.ResetGame(); RestartFromSplash(); });
        resetSheet.gameObject.SetActive(false);
    }

    void ShowSettings(bool show)
    {
        if (show && (busy || going)) return;
        MenuFeedback.Selection();
        GameAudio.Play(show ? Sfx.UiTap : Sfx.UiBack);
        settingsRt.gameObject.SetActive(show);
        settingsRt.SetAsLastSibling();
        if (show) RefreshDifficultyRow();   // a run's pause menu can change it
        if (show) reminderRefresh?.Invoke();  // the phone's settings may have changed while away
        if (show) LayoutPrivacyRow();         // Google's consent check may have answered since the menu was built
        if (!show) resetSheet.gameObject.SetActive(false);
    }

    void ShowResetConfirm(bool show)
    {
        MenuFeedback.Selection();
        GameAudio.Play(show ? Sfx.UiTap : Sfx.UiBack);
        resetSheet.gameObject.SetActive(show);
        resetSheet.SetAsLastSibling();
    }

    void Reload() => LoadNow(gameObject.scene.name);

    /// <summary>After RESET the game starts over like a fresh launch: the BOSS GAMES splash (when it is in the build), then this map.</summary>
    void RestartFromSplash()
    {
        if (Application.CanStreamedLevelBeLoaded(BossSplash.SceneName)) LoadNow(BossSplash.SceneName);
        else Reload();
    }

    // 12-06: a synchronous load waits for the whole background asset preload (GameAssetPreload) when one is still under
    // way - a long frozen frame. Then the load goes behind MenuLoader's black (the preload finishes there at high
    // priority) and the map stops updating meanwhile. Otherwise the same synchronous load as before.
    void LoadNow(string scene)
    {
        if (GameAssetPreload.Running && MenuLoader.Load(scene, null)) { enabled = false; return; }
        SceneManager.LoadScene(scene);
    }

    // ---- test hooks (public, no reflection: the editor's RunCommand cannot use reflection) ----
    public bool DebugBusy => busy || going;
    public int DebugFrontier => frontier;
    public void DebugOpenCard(int level) { Node n = NodeOf(level); if (n != null) OpenCard(n); }
    public void DebugCloseCard() => CloseCard(true);
    public void DebugScrollTo(int level, float at) { Node n = NodeOf(level); if (n != null) JumpTo(n.pos.y, at); }
    public void DebugSettings(bool show) => ShowSettings(show);
    public void DebugShop() => OpenShop();

    /// <summary>Debug: replays the walk to the current level (the map forgets it showed the last unlock).</summary>
    public void DebugReplayUnlock()
    {
        if (frontier < 2) return;
        JourneyProgress.SeenHighest = frontier - 1;
        JourneyProgress.SeenFurthest = checkpoints.NominalLeg(frontier - 1) + (checkpoints.NominalLeg(frontier) - checkpoints.NominalLeg(frontier - 1)) / 3;
        Reload();
    }

    // ------------------------------------------------------------------ build: overlay

    void BuildOverlay()
    {
        overlayRt = NewRect(rootRt, "Overlay");
        Stretch(overlayRt);

        bannerRt = NewRect(overlayRt, "Banner");
        Place(bannerRt, new Vector2(0.5f, 0.5f), new Vector2(0f, 420f), new Vector2(1000f, 220f), new Vector2(0.5f, 0.5f));
        // a dark glass plate with a gold rim, so the title reads over bright fog
        Image plateGlow = NewImage(bannerRt, "Glow", MenuIcons.SoftPill, new Color(good.r, good.g, good.b, 0.35f));
        Place(plateGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(1060f, 300f), new Vector2(0.5f, 0.5f));
        plateGlow.raycastTarget = false;
        Image plateRim = NewImage(bannerRt, "Rim", MenuIcons.Pill, new Color(good.r, good.g, good.b, 0.9f));
        plateRim.pixelsPerUnitMultiplier = 32f / 60f;
        Place(plateRim.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(980f, 220f), new Vector2(0.5f, 0.5f));
        plateRim.raycastTarget = false;
        Image plate = NewImage(bannerRt, "Plate", MenuIcons.Pill, new Color(0.05f, 0.06f, 0.13f, 0.97f));
        plate.pixelsPerUnitMultiplier = 32f / 57f;
        Place(plate.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(970f, 210f), new Vector2(0.5f, 0.5f));
        plate.raycastTarget = false;
        bannerPlate = bannerRt.gameObject.AddComponent<CanvasGroup>();
        bannerPlate.blocksRaycasts = false;
        bannerText = NewText(bannerRt, "Title", titleFont, 84f, good, TextAlignmentOptions.Center);
        Place(bannerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(880f, 110f), new Vector2(0.5f, 0.5f));
        bannerText.enableAutoSizing = true;
        bannerText.fontSizeMin = 48f;
        bannerText.fontSizeMax = 84f;
        bannerText.characterSpacing = 4f;
        Shadow(bannerText);
        bannerSub = NewText(bannerRt, "Sub", titleFont, 46f, Color.white, TextAlignmentOptions.Center);
        Place(bannerSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(1000f, 64f), new Vector2(0.5f, 0.5f));
        bannerSub.characterSpacing = 6f;
        Shadow(bannerSub);
        bannerRt.gameObject.SetActive(false);

        Image tbg = NewImage(overlayRt, "Toast", MenuIcons.Pill, new Color(0.06f, 0.08f, 0.16f, 0.96f));
        tbg.pixelsPerUnitMultiplier = 32f / 34f;
        tbg.raycastTarget = false;
        toastRt = tbg.rectTransform;
        Place(toastRt, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(640f, 84f), new Vector2(0.5f, 0.5f));
        Image tring = NewImage(toastRt, "Edge", MenuIcons.Pill, new Color(good.r, good.g, good.b, 0.7f));
        tring.pixelsPerUnitMultiplier = 32f / 34f;
        Stretch(tring.rectTransform);
        tring.raycastTarget = false;
        tring.transform.SetAsFirstSibling();
        Image tin = NewImage(toastRt, "Inner", MenuIcons.Pill, new Color(0.06f, 0.08f, 0.16f, 1f));
        tin.pixelsPerUnitMultiplier = 32f / 31f;
        Stretch(tin.rectTransform);
        tin.rectTransform.offsetMin = new Vector2(3f, 3f);
        tin.rectTransform.offsetMax = new Vector2(-3f, -3f);
        tin.raycastTarget = false;
        toastText = NewText(toastRt, "Label", titleFont, 34f, good, TextAlignmentOptions.Center);
        Stretch(toastText.rectTransform);
        toastText.rectTransform.offsetMin = new Vector2(0f, 2f);
        toastText.characterSpacing = 4f;
        toastGroup = toastRt.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        toastRt.gameObject.SetActive(false);

        flashImg = NewImage(overlayRt, "Flash", null, new Color(1f, 0.95f, 0.82f, 0f));
        Stretch(flashImg.rectTransform);
        flashImg.raycastTarget = false;

        // covers the very first frames (before the map has scrolled to you), then fades
        cover = NewImage(overlayRt, "Cover", null, mapInk);
        Stretch(cover.rectTransform);
        cover.raycastTarget = true;
    }

    // ------------------------------------------------------------------ states

    Node NodeOf(int level) => nodes != null && level >= 1 && level <= nodes.Length ? nodes[level - 1] : null;

    static bool IsOpen(Node n) => n.state == State.Cleared || n.state == State.Current || n.state == State.Open;

    State StateFor(int level)
    {
        if (level < shownFrontier) return State.Cleared;
        if (level == shownFrontier) return State.Current;
        if (level > frontier && level <= openTo) return State.Open;   // debug UNLOCK ALL (beyond the real progress only)
        if (level == shownFrontier + 1) return State.Next;
        return level == shownFrontier + 2 ? State.Soon : State.Locked;
    }

    /// <summary>0..1 from `level` toward the next one, from the furthest leg reached.</summary>
    float ProgressAt(int level, int furthestLeg)
    {
        if (level >= count) return 1f;
        int a = checkpoints.NominalLeg(level), b = checkpoints.NominalLeg(level + 1);
        float p = Mathf.Clamp01((furthestLeg - a) / (float)Mathf.Max(1, b - a));
        if (level + 1 > SaveSystem.RealHighestCheckpoint) p = Mathf.Min(p, (dotsPerLevel - 0.5f) / dotsPerLevel);   // never "full" while locked
        return p;
    }

    void ApplyStates(bool instant)
    {
        for (int i = 0; i < count; i++)
        {
            Node n = nodes[i];
            State was = n.state;
            n.state = StateFor(n.index);
            n.targetSize = n.state == State.Current ? currentNodeSize : n.state == State.Next ? nextNodeSize : nodeSize;
            if (instant)
            {
                n.size = n.targetSize;
                n.viewAlpha = ViewAlphaFor(n);
                n.artAlpha = ArtAlphaFor(n);
                if (n.art != null) n.art.color = ArtColor(n);
            }
            bool revealed = n.state != State.Locked;
            n.title.fontSizeMax = n.state == State.Current ? 46f : 38f;
            Transform want = revealed ? labelLayer : farLabelLayer;
            if (n.label.parent != want) n.label.SetParent(want, false);
            LookOf(n);
            if (was != n.state && !instant && revealed) n.flash = Mathf.Max(n.flash, 0.6f);
        }
        RebuildPath();
        RefreshExplored();
        RefreshRail();
        RefreshStarTotal();
    }

    float ViewAlphaFor(Node n) => (n.hasView || n.still != null) && n.state != State.Locked ? 1f : 0f;

    // The opaque middle of a feathered postcard (they fade out at every edge), cropped to a box of this aspect (w / h).
    static Rect StillCrop(Texture tex, float boxAspect)
    {
        float texA = (float)tex.width / Mathf.Max(1, tex.height);
        float v = 0.72f, u = boxAspect * v / texA;
        if (u > 0.84f) { u = 0.84f; v = u * texA / Mathf.Max(0.01f, boxAspect); }
        return new Rect(0.5f - u * 0.5f, 0.5f - v * 0.5f, u, v);
    }

    void LookOf(Node n)
    {
        string name = n.profile != null ? n.profile.displayName.ToUpperInvariant() : "LEVEL " + n.index;
        switch (n.state)
        {
            case State.Cleared:
            case State.Open:
                n.ring.color = new Color(good.r, good.g, good.b, 0.95f);
                n.tint.color = new Color(0.02f, 0.03f, 0.08f, 0f);
                n.tag.color = good; n.number.color = ink;
                n.title.text = name;
                n.title.color = new Color(1f, 1f, 1f, 0.92f);
                int eb = PlayerPrefs.GetInt(EndlessRun.BestKey(GameLaunchRequest.GameScene, n.index), 0);
                if (n.state == State.Open) n.sub.text = "OPEN";
                else if (eb > 0) n.sub.SetText("CLEARED  ·  ENDLESS {0}", eb);
                else n.sub.text = "CLEARED";
                n.sub.color = new Color(good.r, good.g, good.b, 0.85f);
                break;
            case State.Current:
                n.ring.color = Color.white;
                n.tint.color = new Color(0.02f, 0.03f, 0.08f, 0f);
                n.tag.color = good; n.number.color = ink;
                n.title.text = name;
                n.title.color = Color.white;
                n.sub.text = n.index == 1 && JourneyProgress.Furthest <= 0 ? "TAP PLAY TO START" : "YOU ARE HERE";
                n.sub.color = good;
                break;
            case State.Next:
                // the goal: a prize behind glass, not a disabled button - its world clear, a bright rim, a gold lock,
                // a white number tag (not the dark tag of the levels beyond), the name in full white, the words in gold
                n.ring.color = new Color(1f, 1f, 1f, 0.85f);
                n.tint.color = new Color(0.02f, 0.03f, 0.08f, nextTint);
                n.tag.color = Color.white; n.number.color = ink;
                n.title.text = name;
                n.title.color = Color.white;
                n.title.fontSizeMax = 42f;
                n.sub.color = good;
                n.lockImg.color = good;
                SetNextSub(n);
                break;
            case State.Soon:
                // the level after: a quiet tease under the veil, so the next one stands out
                n.ring.color = new Color(1f, 1f, 1f, 0.16f);
                n.tint.color = new Color(0.02f, 0.03f, 0.08f, 0.6f);
                n.tag.color = new Color(0.1f, 0.12f, 0.22f, 1f); n.number.color = new Color(1f, 1f, 1f, 0.7f);
                n.title.text = name;
                n.title.color = new Color(1f, 1f, 1f, 0.6f);
                n.sub.text = "LOCKED";
                n.sub.color = new Color(1f, 1f, 1f, 0.42f);
                n.lockImg.color = new Color(1f, 1f, 1f, 0.6f);
                break;
            default:
                n.ring.color = new Color(coolLocked.r, coolLocked.g, coolLocked.b, 0.18f);
                n.tint.color = new Color(0.02f, 0.03f, 0.08f, 0f);
                n.tag.color = new Color(0.1f, 0.12f, 0.22f, 0.9f); n.number.color = new Color(1f, 1f, 1f, 0.6f);
                n.title.text = "???";
                n.title.color = new Color(1f, 1f, 1f, 0.5f);
                n.sub.text = "UNCHARTED";
                n.sub.color = new Color(1f, 1f, 1f, 0.38f);
                break;
        }
        n.lockImg.gameObject.SetActive(n.state == State.Next || n.state == State.Soon);
        n.check.gameObject.SetActive(n.state == State.Cleared);
        n.mystery.gameObject.SetActive(n.state == State.Locked);
        n.arc.gameObject.SetActive(n.state == State.Next);
        n.arcTrack.gameObject.SetActive(n.state == State.Next);
        // replay goals (stars, endless) on completed levels once endless is open (EndlessGate): a new player's map asks
        // one thing - PLAY
        bool goals = EndlessAllowed(n);
        for (int s = 0; s < n.stars.Length; s++)
        {
            n.stars[s].gameObject.SetActive(goals);
            n.stars[s].color = s < n.starsShown ? good : new Color(1f, 1f, 1f, 0.32f);
        }
        if (n.endless != null)
        {
            // the level just completed says ENDLESS in words (the pill under its name); the others keep the small chip
            n.endless.gameObject.SetActive(goals && !PillShown(n));
            n.endlessLeft = !n.labelLeft;   // the side away from the name
            n.endlessHome = new Vector2((n.endlessLeft ? -1f : 1f) * (nodeSize * 0.5f + 22f), -nodeSize * 0.5f + 2f);
        }
        if (n.endlessPill != null) n.endlessPill.gameObject.SetActive(PillShown(n));
        bool chip = n.state == State.Next && SaveSystem.LevelUnlockReward > 0;
        if (chip && !n.reward.gameObject.activeSelf) n.rewardSnap = true;   // a chip that appears starts at its spot
        n.reward.gameObject.SetActive(chip);
        if (n.state == State.Next) n.rewardHome = RewardSpot(n);
        for (int c = 0; c < n.cracks.Length; c++) n.cracks[c].gameObject.SetActive(n.state == State.Next && c < n.cracksShown);
        // a level without a baked world (no menu slice yet) shows its colours instead
        n.disc.color = n.state == State.Locked ? Color.Lerp(n.ground, Color.black, 0.55f)
                     : n.hasView || n.still != null ? Color.Lerp(n.ground, Color.black, 0.3f) : Color.Lerp(n.ground, n.accent, 0.45f);
    }

    // The reward chip floats above the next level - unless something else is there: the level above (yours: big, with
    // its portal rim, number tag, name and pin, as when the trail drops almost straight down) or the record flag on the
    // trail into it. Then it takes the nearest spot that is clear: a little lower (onto the node's own rim, never over
    // its lock) or to the side, on screen and off the rail. Body space of `n` (its scale comes from its target size).
    // Runs when the states change and whenever the flag moves (RebuildPath); the chip glides there (AnimateNode).
    readonly System.Collections.Generic.List<Rect> keepOut = new System.Collections.Generic.List<Rect>(6);
    Vector2 RewardSpot(Node n)
    {
        float s = n.targetSize / nodeSize;
        Vector2 home = new Vector2(0f, nodeSize * 0.5f + 34f);
        keepOut.Clear();
        Node up = NodeOf(n.index - 1);
        if (up != null)
        {
            // the level above: its lower rim (portal for yours) and number tag, its name, and the pin when it is yours
            float su = up.targetSize / nodeSize;
            float rim = up.state == State.Current ? nodeSize * 1.34f * 0.5f * su : up.targetSize * 0.5f;
            float bottom = Mathf.Min(up.pos.y - (nodeSize * 0.5f + 10f + 19f) * su, up.pos.y - rim);
            float halfW = Mathf.Max(35f * su, rim * 0.75f);
            keepOut.Add(Rect.MinMaxRect(up.pos.x - halfW, bottom, up.pos.x + halfW, up.pos.y + rim));
            keepOut.Add(LabelBox(up));
            if (up.index == shownFrontier && pin != null)
            {
                Vector2 p = PinSpot(up);
                keepOut.Add(Rect.MinMaxRect(p.x - 46f, p.y - 14f, p.x + 46f, p.y + 125f));
            }
        }
        keepOut.Add(LabelBox(n));
        // the record flag on the stretch into this level (pole + pennant on its side)
        if (flagRt != null && flagRt.gameObject.activeSelf && shownFrontier == n.index - 1)
        {
            Vector2 a = flagRt.anchoredPosition;
            bool left = flagCloth.pivot.x > 0.5f;
            float cw = flagClothW + 4f;
            keepOut.Add(Rect.MinMaxRect(left ? a.x - cw : a.x - 6f, a.y - 14f, left ? a.x + 6f : a.x + cw, a.y + FlagPole + 6f));
        }

        float chipW = 176f * s + 16f, chipH = 46f * s + 10f + 10f;   // + a little air, + the bob
        float xMin = margin + chipW * 0.5f, xMax = W - margin - 44f - chipW * 0.5f;
        float yLow = 22f + 23f + 4f;                                  // lowest: the chip still clears the lock
        Vector2 best = home;
        float bestCost = float.MaxValue;
        for (float dy = 0f; home.y - dy >= yLow - 0.01f; dy += 6f)
            for (int i = 0; i <= 20; i++)
            {
                float dx = (i % 2 == 1 ? -1f : 1f) * ((i + 1) / 2) * 12f;   // 0, -12, +12, -24, ...
                float cx = n.pos.x + dx * s, cy = n.pos.y + (home.y - dy) * s;
                if (cx < xMin - 0.01f || cx > xMax + 0.01f) continue;
                var chip = new Rect(cx - chipW * 0.5f, cy - chipH * 0.5f, chipW, chipH);
                float hit = 0f;
                for (int k = 0; k < keepOut.Count; k++)
                {
                    Rect r = keepOut[k];
                    float w = Mathf.Min(chip.xMax, r.xMax) - Mathf.Max(chip.xMin, r.xMin);
                    float h = Mathf.Min(chip.yMax, r.yMax) - Mathf.Max(chip.yMin, r.yMin);
                    if (w > 0f && h > 0f) hit += w * h;
                }
                // anything clear beats any overlap; then the smallest move (down a bit is nicer than far to the side)
                float cost = hit * 10f + Mathf.Abs(dx) + 1.5f * dy;
                if (cost < bestCost) { bestCost = cost; best = new Vector2(dx, home.y - dy); }
            }
        return best;
    }

    // a level's name + line (+ its ENDLESS pill), in map px (as wide as the label can get, on its side)
    Rect LabelBox(Node n)
    {
        if (n.label == null) return Rect.zero;
        Vector2 a = n.label.anchoredPosition;
        float low = PillShown(n) ? -PillY + PillH * 0.5f + 6f : 38f;
        return n.labelLeft ? Rect.MinMaxRect(a.x - 340f, a.y - low, a.x, a.y + 52f) : Rect.MinMaxRect(a.x, a.y - low, a.x + 340f, a.y + 52f);
    }

    bool PillShown(Node n) => n.endlessPill != null && EndlessAllowed(n) && n.index == shownFrontier - 1;

    /// <summary>Endless on this level: open (level 5 reached) and the level itself completed (EndlessGate).</summary>
    bool EndlessAllowed(Node n) => n != null && endlessOpen && n.state == State.Cleared;

    /// <summary>"BEST 62%" with a smaller BEST: how far the best run got into a level (runs always start at its start).</summary>
    static string BestPct(int pct) => "<size=72%>BEST</size> " + pct + "%";

    // The next level's line names no number: "38% TO GO" / "62% THERE" read as progress kept between runs, and every run
    // starts at the level's start (the record flag says "BEST 62%"). How close the best run got shows without words - the
    // gold arc, the lit dots, a crack in the lock per quarter - and past 75% the line cheers "SO CLOSE!".
    // A new crack pops when it happens on screen, not on a rebuild.
    void SetNextSub(Node n)
    {
        int pct = Mathf.FloorToInt(shownProgress * 100f);
        if (pct >= 100) n.sub.text = "UNLOCKING!";   // the pin's walk in, just before the lock shatters
        else if (shownProgress >= 0.75f) n.sub.text = "SO CLOSE!";
        else n.sub.text = "NEXT WORLD";

        int want = CrackStage(shownProgress);
        if (want != n.cracksShown)
        {
            bool pop = want > n.cracksShown && n.appear >= 1f && n.visible;
            n.cracksShown = want;
            for (int c = 0; c < n.cracks.Length; c++) n.cracks[c].gameObject.SetActive(n.state == State.Next && c < want);
            if (pop)
            {
                n.crackPop = 1f;
                MenuFeedback.Light();
                GameAudio.Play(Sfx.Tick, 0.5f, 0.7f);
            }
        }
    }

    static int CrackStage(float progress) => progress >= 0.75f ? 3 : progress >= 0.5f ? 2 : progress >= 0.25f ? 1 : 0;

    void RefreshStarTotal()
    {
        if (starTotalText == null) return;
        starTotalRt.gameObject.SetActive(endlessOpen);   // stars come from endless: they arrive with it
        int got = 0;
        for (int i = 0; i < count; i++) got += nodes[i].starsShown;
        starTotalText.SetText("{0}/{1}", got, count * JourneyStars.Max);
        bestText.ForceMeshUpdate();
        starTotalRt.anchoredPosition = new Vector2(margin + 2f + bestText.preferredWidth + 28f, starTotalRt.anchoredPosition.y);
    }

    void RefreshExplored()
    {
        if (exploredText == null) return;
        float e = count <= 1 ? 1f : Mathf.Clamp01(((shownFrontier - 1) + (shownFrontier < count ? shownProgress : 0f)) / (count - 1));
        exploredText.SetText("{0}% EXPLORED", Mathf.FloorToInt(e * 100f));
    }

    // Path colours: travelled = gold, the current stretch lit up to the progress, the rest faint.
    void RebuildPath()
    {
        int N = dotsPerLevel;
        int lit = Mathf.FloorToInt(shownProgress * N + 0.001f);
        Color32 gold = good, goldSoft = new Color(good.r, good.g, good.b, 0.55f);
        Color32 near = new Color(1f, 1f, 1f, 0.34f), far = new Color(1f, 1f, 1f, 0.16f);
        for (int s = 0; s < count - 1; s++)
        {
            int level = s + 1;   // the stretch from `level` to `level + 1`
            for (int k = 0; k < N; k++)
            {
                int i = s * N + k;
                var d = new JourneyPathGraphic.Dot { pos = dotPos[i] };
                if (level < shownFrontier) { d.color = gold; d.size = 18f; }                 // travelled
                else if (level == shownFrontier)                                             // the stretch being run now
                {
                    if (k < lit) { d.color = gold; d.size = 18f; }
                    else { d.color = near; d.size = 12f; }
                }
                else if (level < openTo) { d.color = goldSoft; d.size = 14f; }               // debug UNLOCK ALL
                else { d.color = far; d.size = 11f; }                                        // ahead, under the fog
                path.dots[i] = d;
            }
        }
        // the road: a dark glassy lane (the dots read on any world art), firmer where travelled
        float yFront = YOf(shownFrontier);
        for (int i = 0; i < path.roadCount; i++)
        {
            float y = path.road[i].y;
            float a = y <= yFront ? 0.42f : Mathf.Lerp(0.34f, 0.18f, Mathf.InverseLerp(yFront, yFront + levelSpacing * 3f, y));
            path.roadColors[i] = new Color(0.02f, 0.03f, 0.08f, a);
        }
        path.SetVerticesDirty();

        // the head: the next dot to light on the current stretch
        bool head = shownFrontier < count && lit < N;
        headDot.gameObject.SetActive(head);
        if (head) headDotRt.anchoredPosition = dotPos[(shownFrontier - 1) * N + lit];

        // the record flag, planted on the last lit dot (how far your best run got into this level)
        bool flag = flagRt != null && shownFrontier < count && lit > 0;
        if (flagRt != null) flagRt.gameObject.SetActive(flag);
        if (flag)
        {
            Vector2 at = dotPos[(shownFrontier - 1) * N + Mathf.Min(lit, N) - 1];
            flagRt.anchoredPosition = at;
            // the pennant flies on the side away from the levels around it (never over a portal or its number)
            float Clear(float side)
            {
                Vector2 c = at + new Vector2(side * (flagClothW * 0.5f + 2f), FlagPole - 22f);
                float d = float.MaxValue;
                for (int k = Mathf.Max(0, shownFrontier - 2); k <= Mathf.Min(count - 1, shownFrontier); k++)
                    d = Mathf.Min(d, Vector2.Distance(c, nodes[k].pos));
                return d;
            }
            // "BEST 62%": a bare "62%" read as saved progress (as if the next run starts there); every run starts at the
            // level's start, the flag marks how far the best one got - the word the top bar already uses ("BEST 12")
            flagText.text = BestPct(Mathf.FloorToInt(shownProgress * 100f));
            flagClothW = Mathf.Max(96f, Mathf.Ceil(flagText.preferredWidth) + 30f);
            flagCloth.sizeDelta = new Vector2(flagClothW, 44f);
            float reach = flagClothW + 54f;
            bool flip = at.x > W - margin - reach || (at.x > margin + reach && Clear(-1f) > Clear(1f));
            flagCloth.pivot = new Vector2(flip ? 1f : 0f, 1f);
            flagCloth.anchoredPosition = new Vector2(flip ? -2f : 2f, FlagPole);
        }
        PlacePill(flag);
        // the flag moved (or went): the next level's reward chip finds its clear spot again
        Node goal = NodeOf(shownFrontier + 1);
        if (goal != null && goal.state == State.Next) goal.rewardHome = RewardSpot(goal);
    }

    void SetFog(float level)
    {
        fogLevel = level;
        if (fogMat == null) return;
        if (openTo > frontier) level = Mathf.Max(level, openTo);   // debug UNLOCK ALL: the open levels are not uncharted
        float thin, thick;
        // a light veil over the next two levels (their worlds show through), thick clouds from the third on
        if (level >= count) { thin = FromTop(count + 0.55f); thick = FromTop(count + 0.8f); }
        else { thin = FromTop(level + 0.5f) + 20f; thick = Mathf.Min(FromTop(level + 2.62f), FromTop(count + 0.8f)); }
        fogMat.SetVector("_Reveal", new Vector4(thin, thick, 120f, 0.3f));
    }

    // ------------------------------------------------------------------ the story of this visit

    IEnumerator Run()
    {
        busy = true;
        topBarGroup.alpha = 0f;
        dockGroup.alpha = 0f;
        yield return null;   // the canvas scaler and safe area settle
        Canvas.ForceUpdateCanvases();

        int furthest = JourneyProgress.Furthest;
        int seen = JourneyProgress.SeenHighest;
        bool firstVisit = seen <= 0;
        int from = firstVisit ? frontier : Mathf.Clamp(seen, 1, frontier);
        int seenLeg = firstVisit ? furthest : JourneyProgress.SeenFurthest;
        // coins: the level rewards of the levels about to be celebrated fly in, so the counter starts below them
        if (from < frontier) coinsShown = Mathf.Max(0f, SaveSystem.Coins - (float)SaveSystem.LevelUnlockReward * (frontier - from));

        shownFrontier = from;
        shownProgress = ProgressAt(from, seenLeg);
        if (from < frontier) shownProgress = Mathf.Min(shownProgress, (dotsPerLevel - 1f) / dotsPerLevel);
        // stars as the map showed them last time (new ones pop after the story)
        foreach (Node n in nodes)
        {
            int earned = JourneyStars.Earned(checkpoints, n.index), seenStars = JourneyStars.Seen(n.index);
            n.starsShown = seenStars < 0 ? earned : Mathf.Min(seenStars, earned);
        }
        ApplyStates(true);
        SetFog(from);
        foreach (Node n in nodes) { n.appear = 0f; PlaceLabel(n); }
        pinAt = PinSpot(NodeOf(from));
        homeScroll = ScrollYFor(YOf(frontier), focusHeight);
        JumpTo(YOf(from + (from < frontier ? 0.5f : 0f)), focusHeight);
        // back from a side quest: the map opens on its island (BACK TO MAP lands where you left)
        string fromQuest = CurveLevel.Quest.CurveQuest.ReturnFrom;
        CurveLevel.Quest.CurveQuest.ReturnFrom = null;
        if (fromQuest != null && questSpots.TryGetValue(fromQuest, out Vector2 qSpot)) JumpTo(qSpot.y, 0.5f);
        RefreshDock();

        // a cold start: the BOSS GAMES splash still covers the screen - the intro plays as it opens (BossSplash)
        while (SplashGate.Holding) yield return null;

        // intro: the map is already there; nodes pop in from the current level outward, the bars slide in (fast)
        const float Intro = 0.55f;
        for (float t = 0f; t < Intro; t += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < count; i++)
            {
                int d = Mathf.Abs(nodes[i].index - from);
                nodes[i].appear = Mathf.Clamp01((t - d * 0.04f) / 0.28f);
            }
            cover.color = new Color(mapInk.r, mapInk.g, mapInk.b, 1f - Smooth(t / 0.2f));
            float k = Smooth(t / 0.4f);
            topBarGroup.alpha = dockGroup.alpha = k;
            topBarRt.anchoredPosition = new Vector2(0f, (1f - k) * 50f);
            dock.anchoredPosition = new Vector2(0f, (1f - k) * -80f);
            yield return null;
        }
        foreach (Node n in nodes) n.appear = 1f;
        cover.gameObject.SetActive(false);
        topBarGroup.alpha = dockGroup.alpha = 1f;
        topBarRt.anchoredPosition = dock.anchoredPosition = Vector2.zero;

        // new levels since the last visit: walk to each one. Several at once (rushFromLevels+): the walk runs fast and
        // their rewards come as one big bonus at the end - nobody waits through three full celebrations.
        int newLevels = frontier - from;
        bool rush = newLevels >= Mathf.Max(2, rushFromLevels);
        for (int lv = from; lv < frontier; lv++) yield return WalkAndUnlock(lv, rush);
        if (rush) yield return BigUnlockBonus(newLevels);

        // new progress on the current level: light the new dots
        float pNow = ProgressAt(frontier, furthest);
        if (pNow > shownProgress + 0.001f) yield return GrowProgress(pNow);

        // stars won since the last visit (endless runs): each pops in, one by one
        yield return PopNewStars();

        JourneyProgress.SeenHighest = frontier;
        JourneyProgress.SeenFurthest = Mathf.Max(furthest, JourneyProgress.SeenFurthest);
        SaveSystem.ClearNewlyUnlocked();
        RefreshDock();
        // the goal's first beat comes right after the story: the trail's light sets off in 0.3 s, so the eye lands there next
        Node goalNode = NodeOf(frontier + 1);
        if (goalNode != null && goalNode.state == State.Next)
        {
            float every = TeaseEvery(Mathf.Clamp01(shownProgress));
            goalNode.tease = every - TeaseTravel(every) - 0.3f;
        }
        busy = false;
        storyDoneAt = Time.unscaledTime;
    }

    IEnumerator PopNewStars()
    {
        int gained = 0;
        Node last = null;
        foreach (Node n in nodes)
        {
            int earned = JourneyStars.Earned(checkpoints, n.index);
            JourneyStars.SetSeen(n.index, earned);
            if (earned <= n.starsShown) { n.starsShown = earned; continue; }
            if (n.visible) yield return Wait(0.15f);
            while (n.starsShown < earned)
            {
                n.starsShown++;
                gained++;
                last = n;
                n.starPop = 1f;
                LookOf(n);
                RefreshStarTotal();
                MenuFeedback.Light();
                GameAudio.Play(Sfx.Tick, 0.45f, 1.2f + 0.12f * n.starsShown);
                if (n.visible) yield return Wait(0.32f);
            }
        }
        PlayerPrefs.Save();
        if (gained > 0 && last != null)
            ShowToast(gained == 1 ? "NEW STAR  ·  " + (last.profile != null ? last.profile.displayName.ToUpperInvariant() : "LEVEL " + last.index)
                                  : "+" + gained + " STARS", 2.2f);
    }

    Vector2 PinSpot(Node n) => n.pos + new Vector2((n.labelLeft ? 1f : -1f) * (n.targetSize * 0.5f + 52f), -n.targetSize * 0.14f);

    // rush (several levels at once): the last lock that broke, where the one big bonus rises from
    Vector3 rushLockPos;
    Color rushAccent = Color.white;
    string rushName = "";

    IEnumerator WalkAndUnlock(int lv, bool rush = false)
    {
        Node a = NodeOf(lv), b = NodeOf(lv + 1);
        if (a == null || b == null) yield break;
        float sp = rush ? Mathf.Max(1f, rushSpeed) : 1f;   // everything below runs sp times faster in a rush
        yield return ScrollTo((a.pos.y + b.pos.y) * 0.5f, 0.45f, 0.4f / sp);

        // the pin walks the rest of the dots, lighting each as it passes
        int N = dotsPerLevel;
        int lit = Mathf.FloorToInt(shownProgress * N + 0.001f);
        pinFollowsNode = false;
        for (int k = lit; k < N; k++)
        {
            Vector2 to = dotPos[(lv - 1) * N + k] + new Vector2(0f, 10f);
            shownProgress = (k + 1f) / N;
            yield return Hop(to, Mathf.Max(rush ? 0.016f : 0.04f, dotStepSeconds / sp), rush ? 10f : 18f);
            RebuildPath();
            SetNextSub(b);   // the lock cracks on as the pin closes in, then shatters
            if (b.arc != null) b.arcShown = shownProgress;
            if (!rush || k % 2 == 0) GameAudio.Play(Sfx.Tick, 0.32f, 1f + 0.045f * k);
        }

        // onto the new level: the lock shakes, then shatters
        yield return Hop(PinSpot(b) + new Vector2(0f, 40f), 0.18f / sp, rush ? 36f : 60f);
        b.shake = 0.35f / sp;
        MenuFeedback.Light();
        yield return Wait(0.32f / sp);
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Unlock);
        Vector3 lockPos = b.lockImg.rectTransform.position;
        // the banner first, so the shards and the reward fly in front of it
        ShowBanner("LEVEL " + b.index + " UNLOCKED", b.profile != null ? b.profile.displayName.ToUpperInvariant() : "", b.accent, rush ? 1.0f : 2.1f);
        StartCoroutine(Shatter(lockPos, b.accent));
        if (rush)
        {
            // no coin burst per level: they all come together at the end (BigUnlockBonus)
            rushLockPos = lockPos;
            rushAccent = b.accent;
            rushName = b.profile != null ? b.profile.displayName.ToUpperInvariant() : "LEVEL " + b.index;
        }
        else StartCoroutine(CoinsFly(lockPos, SaveSystem.LevelUnlockReward));

        shownFrontier = lv + 1;
        shownProgress = 0f;
        ApplyStates(false);
        b.flash = 1f;
        pinAt = PinSpot(b);
        pinFollowsNode = true;
        RefreshDock();

        // the fog rolls back one level
        float f0 = fogLevel;
        fogBurst = 1f;
        float reveal = revealSeconds / sp;
        for (float t = 0f; t < reveal; t += Time.unscaledDeltaTime)
        {
            SetFog(Mathf.Lerp(f0, lv + 1, EaseInOut(t / reveal)));
            yield return null;
        }
        SetFog(lv + 1);
        yield return Wait(0.25f / sp);
    }

    // After a rush: one banner for all the new levels and ONE bonus - every level's reward together (already in the
    // wallet, like the single-level reward) - rising from the last lock, with a bigger coin stream.
    IEnumerator BigUnlockBonus(int levels)
    {
        ShowBanner(levels + " LEVELS UNLOCKED", "UP TO " + rushName, rushAccent, 2.4f);
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Unlock, 1f, 1.12f);
        int total = SaveSystem.LevelUnlockReward * levels;
        // the coins stream on by themselves (as a single level's do); the story only pauses long enough to read the total
        if (total > 0) StartCoroutine(CoinsFly(rushLockPos, total, 26, 92f));
        yield return Wait(0.6f);
    }

    IEnumerator GrowProgress(float to)
    {
        Node cur = NodeOf(frontier), nxt = NodeOf(frontier + 1);
        if (cur == null || nxt == null) yield break;
        int N = dotsPerLevel;
        int from = Mathf.FloorToInt(shownProgress * N + 0.001f), toLit = Mathf.FloorToInt(to * N + 0.001f);
        float y = toLit > 0 ? dotPos[(frontier - 1) * N + Mathf.Clamp(toLit - 1, 0, N - 1)].y : cur.pos.y;
        yield return ScrollTo(Mathf.Lerp(cur.pos.y, y, 0.6f), focusHeight + 0.06f, 0.35f);
        yield return Wait(0.12f);
        for (int k = from; k < toLit; k++)
        {
            shownProgress = (k + 1f) / N;
            RebuildPath();
            SetNextSub(nxt);
            RefreshExplored();
            GameAudio.Play(Sfx.Tick, 0.3f, 1f + 0.05f * k);
            if (k % 3 == 0) MenuFeedback.Selection();
            yield return Wait(dotStepSeconds * 1.6f);
        }
        shownProgress = to;
        RebuildPath();
        SetNextSub(nxt);
        RefreshExplored();
        int gained = toLit - from;
        // the new progress reaches the goal: its lock takes the hit
        if (gained > 0)
        {
            nxt.shake = 0.3f;
            nxt.flash = Mathf.Max(nxt.flash, 0.55f);
            MenuFeedback.Light();
        }
        if (gained > 0) ShowToast("NEW BEST  ·  " + Mathf.FloorToInt(to * 100f) + "%", 2.2f);   // the flag moved: a record, not saved progress
    }

    // ------------------------------------------------------------------ taps

    // Fast: a tap on an open level plays it straight away (even mid-celebration). A locked one rattles its lock and says
    // what opens it. Holding a level opens its card (big live view, endless, details).
    void OnNodeTapped(Node n)
    {
        if (going) return;
        if (IsOpen(n)) { Go(n.index, false, n); return; }
        GameAudio.Play(Sfx.UiTap);
        MenuFeedback.Light();
        n.shake = 0.3f;   // the lock rattles: curious, not "no"
        if (n.state == State.Next)
        {
            int pct = Mathf.FloorToInt(shownProgress * 100f);
            ShowToast((pct > 0 ? "FINISH LEVEL " : "PLAY LEVEL ") + frontier + " TO OPEN IT", 1.6f);
        }
        else if (n.state == State.Soon) ShowToast("TWO WORLDS AWAY", 1.4f);
        else ShowToast("UNCHARTED  ·  KEEP GOING", 1.4f);
    }

    void OnNodeHeld(Node n)
    {
        if (going || busy) return;
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.UiTap);
        OpenCard(n);
    }

    void OpenCard(Node n)
    {
        cardNode = n;
        bool open = IsOpen(n);
        string name = n.profile != null ? n.profile.displayName.ToUpperInvariant() : "LEVEL " + n.index;
        bool mystery = n.state == State.Locked;

        cardView.texture = n.hasView ? (Texture)rig.TextureFor(n.index) : n.still;
        cardView.color = (n.hasView || n.still != null) && !mystery ? Color.white : new Color(n.ground.r, n.ground.g, n.ground.b, 1f);
        if (n.hasView && cardView.texture != null)
        {
            float rtA = (float)cardView.texture.width / Mathf.Max(1, cardView.texture.height);
            float boxA = cardPreview.rect.width / Mathf.Max(1f, cardPreview.rect.height);
            float h = Mathf.Clamp01(rtA / boxA);
            cardView.uvRect = new Rect(0f, 0.5f - h * 0.5f, 1f, h);
        }
        else if (cardView.texture != null)
            cardView.uvRect = StillCrop(cardView.texture, cardPreview.rect.width / Mathf.Max(1f, cardPreview.rect.height));
        cardFog.gameObject.SetActive(mystery && cardFogMat != null);
        // the next level's card: a peek at its world (lightly shaded), behind a gold lock
        cardTint.color = new Color(0.02f, 0.03f, 0.08f, n.state == State.Next ? Mathf.Max(0.18f, nextTint) : 0f);
        cardLock.gameObject.SetActive(n.state == State.Next);
        cardLock.color = good;
        cardNum.SetText("LEVEL {0}", n.index);
        cardName.text = mystery ? "???" : name;

        int eb = PlayerPrefs.GetInt(EndlessRun.BestKey(GameLaunchRequest.GameScene, n.index), 0);
        bool bar = false;
        float pct = 0f;
        switch (n.state)
        {
            case State.Cleared:
            case State.Open:
                Chip(n.state == State.Open ? "OPEN" : "CLEARED", good, ink);
                cardInfo.text = "You have been through this world. " + (EndlessAllowed(n) ? StarGoal(n, eb) : "Play it again any time.");
                break;
            case State.Current:
                Chip("YOU ARE HERE", Color.white, ink);
                Node nx = NodeOf(n.index + 1);
                if (nx != null)
                {
                    cardInfo.text = "Reach the end of this world to open <b>" + (nx.profile != null ? nx.profile.displayName : "the next one") + "</b>"
                                  + (SaveSystem.LevelUnlockReward > 0 ? " and win <b>+" + ChUI.N(SaveSystem.LevelUnlockReward) + "</b> coins." : ".");
                    bar = true; pct = shownProgress;
                }
                else cardInfo.text = "The last world. How far can you go?";
                break;
            case State.Next:
            {
                Chip("NEXT WORLD", good, ink);
                // the bar under it says how far the best run got ("BEST 62%"); no "% to go" - runs do not resume
                cardInfo.text = "Clear <b>Level " + frontier + "</b> to open this world"
                              + (SaveSystem.LevelUnlockReward > 0 ? " and win <b>+" + ChUI.N(SaveSystem.LevelUnlockReward) + "</b> coins." : ".");
                bar = true; pct = shownProgress;
                break;
            }
            default:
                Chip("UNCHARTED", new Color(0.1f, 0.12f, 0.22f, 1f), new Color(1f, 1f, 1f, 0.8f));
                int steps = n.index - frontier;
                cardInfo.text = steps == 2 ? "Beyond the next world. Keep going to chart it." : steps + " worlds away. Nobody knows what is out there.";
                break;
        }
        bool goals = EndlessAllowed(n);
        int got = JourneyStars.For(checkpoints, n.index, eb);
        for (int s = 0; s < cardStars.Length; s++)
        {
            cardStars[s].gameObject.SetActive(goals);
            cardStars[s].color = s < got ? good : new Color(1f, 1f, 1f, 0.3f);
        }
        cardBar.gameObject.SetActive(bar);
        cardPct.gameObject.SetActive(bar);
        // the card hugs what it shows: preview, a line of text, the bar (if any), the buttons
        cardRt.sizeDelta = new Vector2(cardRt.sizeDelta.x, bar ? 1000f : 900f);
        if (bar)
        {
            int p100 = Mathf.FloorToInt(pct * 100f);
            cardBarFill.sizeDelta = new Vector2(Mathf.Max(26f, cardBar.rect.width * pct), 0f);
            cardBarFill.gameObject.SetActive(p100 > 0);   // no best yet: an empty track, no tick
            cardPct.text = p100 > 0 ? BestPct(p100) : "<size=62%>NO BEST YET</size>";
        }

        cardEndlessRt.gameObject.SetActive(goals);
        cardPlayRt.sizeDelta = new Vector2(goals ? 600f : W - 36f - 72f, 140f);
        if (open)
        {
            cardPlayLabel.text = n.state == State.Current ? "PLAY" : "PLAY AGAIN";
            cardPlaySub.SetText("LEVEL {0}", n.index);
            cardEndlessLabel.text = eb > 0 ? "BEST " + eb : "ENDLESS";
        }
        else
        {
            cardPlayLabel.text = "PLAY LEVEL " + frontier;
            cardPlaySub.text = "TO OPEN IT";
        }

        sheet.gameObject.SetActive(true);
        sheet.SetAsLastSibling();
        sheetTarget = 1f;
        // keep the node in sight above the card
        Insets(out float insetBottom, out float insetTop);
        float cardTop = insetBottom + 24f + cardRt.rect.height;
        float view = mapView.rect.height;
        float screenY = Mathf.Min(cardTop + Mathf.Max(80f, (view - insetTop - cardTop - topBarHeight) * 0.42f), view - insetTop - topBarHeight - 60f);
        StartCoroutine(ScrollToScreen(n.pos.y, screenY, 0.3f));
    }

    // ------------------------------------------------------------------ the endless tip (once)

    // When endless first shows (level 5 reached), a small bubble under the ENDLESS pill of the level just
    // completed says what it is - once.
    // It takes no touch: any tap anywhere (PLAY included, which still plays) puts it away; it also goes by itself. Shown at
    // most twice (a tap in its first moments may skip it); never again once it has been read or endless has been played.
    const float TipLife = 7f, TipRead = 2.5f, TipW = 560f, TipH = 156f;
    float tipK, tipShownFor, storyDoneAt = -1f;
    bool tipOn, tipThisVisit;   // tipThisVisit: still to come in this visit (at most once a visit)
    string TipShowsKey => JourneyProgress.Prefix + "EndlessTipShows";
    string TipDoneKey => JourneyProgress.Prefix + "EndlessTipDone";
    bool TipWanted => PlayerPrefs.GetInt(TipDoneKey, 0) == 0 && PlayerPrefs.GetInt(TipShowsKey, 0) < 2;

    void BuildEndlessTip()
    {
        tipRt = NewRect(fxLayer, "EndlessTip");
        tipRt.anchorMin = tipRt.anchorMax = Vector2.zero;
        tipRt.pivot = new Vector2(0.5f, 1f);
        tipRt.sizeDelta = new Vector2(TipW, TipH);
        tipGroup = tipRt.gameObject.AddComponent<CanvasGroup>();
        tipGroup.blocksRaycasts = false;
        tipGroup.interactable = false;
        Color body = new Color(0.06f, 0.08f, 0.17f, 0.98f), rimC = new Color(EndlessIce.r, EndlessIce.g, EndlessIce.b, 0.8f);

        Image shade = NewImage(tipRt, "Shadow", MenuIcons.SoftPill, new Color(0f, 0f, 0f, 0.45f));
        Stretch(shade.rectTransform);
        shade.rectTransform.offsetMin = new Vector2(-22f, -30f);
        shade.rectTransform.offsetMax = new Vector2(22f, 8f);
        // the pointer: a turned square on the bubble's top edge - its rim square, the bubble's rim, its body square, the
        // bubble's body (each covers the last one's lower half, so the pointer joins the bubble without a seam)
        Image pr = NewImage(tipRt, "PointerRim", null, rimC);
        tipPointer = pr.rectTransform;
        Place(tipPointer, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(40f, 40f), new Vector2(0.5f, 0.5f));
        tipPointer.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image rim = NewImage(tipRt, "Rim", MenuIcons.Pill, rimC);
        rim.pixelsPerUnitMultiplier = 32f / 37f;
        Stretch(rim.rectTransform);
        rim.rectTransform.offsetMin = new Vector2(-3f, -3f);
        rim.rectTransform.offsetMax = new Vector2(3f, 3f);
        Image pb = NewImage(tipRt, "PointerBody", null, body);
        tipPointerBody = pb.rectTransform;
        Place(tipPointerBody, new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(34f, 34f), new Vector2(0.5f, 0.5f));
        tipPointerBody.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Image bg = NewImage(tipRt, "Body", MenuIcons.Pill, body);
        bg.pixelsPerUnitMultiplier = 32f / 34f;
        Stretch(bg.rectTransform);

        Image icon = NewImage(tipRt, "Icon", MenuIcons.Infinity, EndlessIce);
        Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 2f), new Vector2(76f, 76f), new Vector2(0f, 0.5f));
        icon.preserveAspect = true;
        var title = NewText(tipRt, "Title", titleFont, 36f, EndlessIce, TextAlignmentOptions.BottomLeft);
        Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(126f, 6f), new Vector2(TipW - 150f, 46f), new Vector2(0f, 0f));
        title.characterSpacing = 3f;
        title.text = "NEW: ENDLESS";
        var line = NewText(tipRt, "Line", bodyFont, 27f, new Color(1f, 1f, 1f, 0.88f), TextAlignmentOptions.TopLeft);
        Place(line.rectTransform, new Vector2(0f, 0.5f), new Vector2(126f, -2f), new Vector2(TipW - 150f, 70f), new Vector2(0f, 1f));
        line.textWrappingMode = TextWrappingModes.Normal;
        line.text = "Run this world forever. Beat your best to earn stars.";
        foreach (Graphic gr in tipRt.GetComponentsInChildren<Graphic>(true)) gr.raycastTarget = false;
        tipRt.gameObject.SetActive(false);
        tipThisVisit = endlessOpen && TipWanted;
    }

    RectTransform tipPointerBody;

    void UpdateEndlessTip(float dt)
    {
        if (tipRt == null) return;
        Node cur = NodeOf(frontier - 1);   // the pill is on the level just completed
        bool can = cur != null && PillShown(cur) && cur.endlessPill.gameObject.activeInHierarchy && cur.appear >= 1f && !Overlaid();
        if (!tipOn && tipK <= 0f)
        {
            // show once the visit's story is over and your level (with its pill) sits well inside the map's open area
            if (!tipThisVisit || !can || storyDoneAt < 0f || Time.unscaledTime - storyDoneAt < 0.7f) return;
            float y = cur.pos.y + mapContent.anchoredPosition.y;
            if (y < ZoneY(0.3f) || y > ZoneY(0.97f)) return;
            tipOn = true;
            tipThisVisit = false;
            tipShownFor = 0f;
            PlayerPrefs.SetInt(TipShowsKey, PlayerPrefs.GetInt(TipShowsKey, 0) + 1);
            PlayerPrefs.Save();
            tipRt.gameObject.SetActive(true);
            tipRt.SetAsLastSibling();
            GameAudio.Play(Sfx.UiTap, 0.6f, 1.25f);
        }
        if (tipOn)
        {
            tipShownFor += dt;
            bool touched = tipShownFor > 0.3f && (Input.GetMouseButtonDown(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began));
            if (tipShownFor >= TipRead && PlayerPrefs.GetInt(TipDoneKey, 0) == 0) { PlayerPrefs.SetInt(TipDoneKey, 1); PlayerPrefs.Save(); }
            if (touched || tipShownFor > TipLife || !can) tipOn = false;
        }
        tipK = Mathf.MoveTowards(tipK, tipOn ? 1f : 0f, dt / (tipOn ? 0.28f : 0.18f));
        if (tipK <= 0f && !tipOn) { tipRt.gameObject.SetActive(false); return; }
        if (cur == null || cur.endlessPill == null) return;

        // under the pill, the pointer at its middle; the bubble kept on the map (off the edges and the rail)
        RectTransform p = cur.endlessPill;
        Vector3 world = p.TransformPoint(new Vector3(p.rect.center.x, p.rect.yMin, 0f));
        Vector2 at = fxLayer.InverseTransformPoint(world);
        float half = TipW * 0.5f;
        float x = Mathf.Clamp(at.x, margin + half, W - margin - 44f - half);
        float bob = Mathf.Sin(Time.unscaledTime * 3f) * 5f;
        tipRt.anchoredPosition = new Vector2(x, at.y - 34f + bob);
        float px = Mathf.Clamp(at.x - x, -half + 48f, half - 48f);
        tipPointer.anchoredPosition = new Vector2(px, 0f);
        tipPointerBody.anchoredPosition = new Vector2(px, -2f);
        float e = tipOn ? BackOut(tipK) : Smooth(tipK);
        tipGroup.alpha = Smooth(tipK);
        tipRt.localScale = new Vector3(Mathf.LerpUnclamped(0.85f, 1f, e), Mathf.LerpUnclamped(0.85f, 1f, e), 1f);
    }

    /// <summary>Endless was played (or the tip has done its job): never show the tip again.</summary>
    void EndlessTipDone()
    {
        PlayerPrefs.SetInt(TipDoneKey, 1);
        tipOn = tipThisVisit = false;
    }

    // The replay goal in words: what the next star asks for (stars come from the level's endless best).
    string StarGoal(Node n, int endlessBest)
    {
        int next = JourneyStars.NextThreshold(checkpoints, n.index, endlessBest);
        if (next == 0) return (JourneyStars.Max == 5 ? "All five" : "All three") + " stars won (endless best <b>" + endlessBest + "</b>).";
        string best = endlessBest > 0 ? "Endless best <b>" + endlessBest + "</b>, n" : "N";
        return best + "ext star at <b>" + next + "</b> in an endless run.";
    }

    void Chip(string text, Color fill, Color txt)
    {
        cardChip.color = fill;
        cardChipText.color = txt;
        cardChipText.text = text;
        cardChipText.ForceMeshUpdate();
        cardChip.rectTransform.sizeDelta = new Vector2(cardChipText.preferredWidth + 44f, 48f);
    }

    void CloseCard(bool instant)
    {
        if (!sheet.gameObject.activeSelf) return;
        if (!instant) { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiBack); }
        sheetTarget = 0f;
        if (instant) { sheetK = 0f; sheetGroup.alpha = 0f; sheet.gameObject.SetActive(false); cardNode = null; }
    }

    // ------------------------------------------------------------------ launch

    /// <summary>Dev / probes (LaunchHitchProbe): launch level N from its map node, exactly as a tap on it would.</summary>
    public void DebugGo(int level)
    {
        level = Mathf.Clamp(level, 1, count);
        Go(level, false, nodes != null && level - 1 < nodes.Length ? nodes[level - 1] : null);
    }

    void Go(int level, bool endless, Node n)
    {
        if (going) return;
        if (busy) SkipStory();   // PLAY never waits for a celebration
        level = Mathf.Clamp(level, 1, count);
        going = true;
        Bind("launching", true);
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.UiPlay);
        StartCoroutine(GoRoutine(level, endless, n));
    }

    /// <summary>Ends the visit's story at once (the unlock walk / new dots): what it would have saved is saved.</summary>
    void SkipStory()
    {
        StopAllCoroutines();
        busy = false;
        JourneyProgress.SeenHighest = frontier;
        JourneyProgress.SeenFurthest = Mathf.Max(JourneyProgress.Furthest, JourneyProgress.SeenFurthest);
        SaveSystem.ClearNewlyUnlocked();
        foreach (Node n in nodes) JourneyStars.SetSeen(n.index, JourneyStars.Earned(checkpoints, n.index));
        PlayerPrefs.Save();
        if (cover != null) cover.gameObject.SetActive(false);
        topBarGroup.alpha = dockGroup.alpha = 1f;
    }

    IEnumerator GoRoutine(int level, bool endless, Node n)
    {
        AsyncOperation op = GameLaunchRequest.LoadGame(level, false, endless);
        mapScroll.enabled = false;
        bool fromCard = sheet.gameObject.activeSelf;

        // the world irises open from its node (or the card) to the full screen
        RectTransform iris = NewRect(overlayRt, "Iris");
        iris.SetSiblingIndex(flashImg.rectTransform.GetSiblingIndex());
        Image mask = iris.gameObject.AddComponent<Image>();
        mask.sprite = MenuIcons.Round;
        mask.raycastTarget = true;
        iris.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        RawImage world = new GameObject("World", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        world.transform.SetParent(iris, false);
        world.raycastTarget = false;
        RectTransform wr = world.rectTransform;
        wr.anchorMin = wr.anchorMax = wr.pivot = new Vector2(0.5f, 0.5f);
        Rect full = overlayRt.rect;
        wr.sizeDelta = full.size;
        RenderTexture tex = n != null && n.hasView ? rig.TextureFor(n.index) : null;
        if (tex != null)
        {
            world.texture = tex;
            float rtA = (float)tex.width / Mathf.Max(1, tex.height), scrA = full.width / Mathf.Max(1f, full.height);
            float w = Mathf.Clamp01(scrA / rtA);
            world.uvRect = new Rect(0.5f - w * 0.5f, 0f, w, 1f);
        }
        else if (n != null && n.still != null)
        {
            // no live world: open onto its postcard (the painting, palms and all), not a flat colour
            world.texture = n.still;
            world.uvRect = StillCrop(n.still, full.width / Mathf.Max(1f, full.height));
        }
        else world.color = n != null ? n.ground : mapInk;

        Vector3 fromPos = fromCard ? cardPreview.position : (n != null ? n.disc.rectTransform.position : overlayRt.position);
        float fromSize = fromCard ? cardPreview.rect.height : (n != null ? n.size : 200f);
        if (n != null && !fromCard) { n.flash = 1f; pinHop = 0f; }
        Vector3 centre = overlayRt.position;
        float diag = full.size.magnitude * 1.05f;
        iris.anchorMin = iris.anchorMax = iris.pivot = new Vector2(0.5f, 0.5f);
        const float Dur = 0.32f;
        for (float t = 0f; t < Dur; t += Time.unscaledDeltaTime)
        {
            float k = EaseInOut(t / Dur);
            float s = Mathf.Lerp(fromSize, diag, k * k);
            iris.position = Vector3.Lerp(fromPos, centre, k);
            iris.sizeDelta = new Vector2(s, s);
            wr.position = centre;   // the world stays put; the circle opens over it
            topBarGroup.alpha = dockGroup.alpha = 1f - k;
            if (fromCard) sheetGroup.alpha = 1f - k;
            if (n != null) rig.Request(n.index, 1, true);
            yield return null;
        }
        iris.position = centre;
        iris.sizeDelta = new Vector2(diag, diag);
        // 12-06: the level's picture now holds the screen: whatever is left of the background asset preload
        // (GameAssetPreload, ahead of the scene in the loading queue) and the scene's own load may take big main-thread
        // slices (put back when the game scene is loaded).
        GameAssetPreload.Hurry(GameAssetPreload.Running ? ThreadPriority.High : ThreadPriority.Normal, true);

        // 12-05 (iOS: "sometimes a white screen wait going to a level"): the cream flash used to stay up, full, while the
        // game scene loaded and through its long activation frame - a slow load on a phone showed a white screen. Now the
        // level's own world holds the screen while it loads (still drawn live), the flash is a quick pulse that falls back
        // to it, and the activation frame freezes on the level's picture, never on the flash.
        while (op != null && op.progress < 0.9f)
        {
            if (n != null) rig.Request(n.index, 1, true);
            yield return null;
        }
        // 12-07 (iPhone: "still stuck on the level's picture for a brief second"): the activation frame (scene integration,
        // the Single load's forced GC, every level controller's Start: ~1 s in the editor) froze on the world view, and a
        // frozen picture reads as a stuck app. Now the view dives into its world and goes black (0.2 s), the long frame
        // happens on black, and SceneCurtain fades the game in once it runs smoothly - as game -> menu does (MenuLoader).
        // 12-08 (iPhone: "black for like 3-4 seconds ... for some scenes", wants it instant, no loading screen): the black
        // covered the activation AND a never-played level's first-draw shader compiles. Now the frame on screen is held
        // (LaunchFreeze) and keeps zooming into the world until the game runs smoothly, then dissolves into play - on iPhone
        // in Core Animation, so it moves even while Unity is busy. The black dive stays as the fallback.
        RenderTexture held = LaunchFreeze.Begin(world.texture, world.uvRect);
        if (held != null)
        {
            world.texture = held;   // the screen shows exactly the held frame (no jump when the native picture goes up)
            world.uvRect = new Rect(0f, 0f, 1f, 1f);
            for (int f = 0; f < 15 && LaunchFreeze.Pending; f++) yield return null;   // GPU read-back, 1-3 frames
        }
        if (!LaunchFreeze.Showing)
        {
            LaunchFreeze.End(0f);
            const float Dive = 0.2f;
            for (float t = 0f; t < Dive; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
            {
                float k = Smooth(t / Dive);
                wr.localScale = Vector3.one * (1f + 0.08f * k);
                flashImg.color = new Color(0f, 0f, 0f, k);
                if (n != null) rig.Request(n.index, 1, true);
                yield return null;
            }
            flashImg.color = Color.black;
        }
        SceneCurtain.HoldBlack();
        yield return null;   // one fully covered frame on screen (black, or the held picture committed) before the long activation frame
        if (op != null) op.allowSceneActivation = true;
    }

    // ------------------------------------------------------------------ per frame

    void Update()
    {
        float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
        UpdateWallet(dt);
        UpdateEyes(dt, now);
        if (Input.GetKeyDown(KeyCode.Escape)) Back();
        if (rig != null) rig.ClearRequests();
        if (Suspended || nodes == null) return;   // the shop covers the map

        float mw = mapContent.rect.width;
        if (Mathf.Abs(mw - mapWSeen) > 0.5f) { mapWSeen = mw; ApplyMapWidth(mw); }
        float c = mapContent.anchoredPosition.y, viewH = mapView.rect.height;
        // the view changed size (safe area arriving late, a resize): keep the same place of the map at the focus height
        Insets(out float insetB, out float insetT);
        if (viewHSeen > 0f && !going && (Mathf.Abs(viewH - viewHSeen) > 0.5f || Mathf.Abs(insetB - insetSeenB) > 0.5f || Mathf.Abs(insetT - insetSeenT) > 0.5f))
        {
            JumpTo(focusMapY, focusHeight);
            homeScroll = ScrollYFor(YOf(frontier), focusHeight);
            c = mapContent.anchoredPosition.y;
        }
        viewHSeen = viewH; insetSeenB = insetB; insetSeenT = insetT;
        // parallax: the decor drifts a little slower than the map (lined up at the home view)
        decorLayer.anchoredPosition = new Vector2(0f, -(c - homeScroll) * 0.08f);

        for (int i = 0; i < count; i++)
        {
            Node n = nodes[i];
            bool lit = n.areaPress > 0f;
            if (lit && n.press <= 0f) n.areaPress = Mathf.MoveTowards(n.areaPress, 0f, dt * 3.5f);
            if (n.art != null)
            {
                // a level's world art fades in as it is revealed (an unlock rolls the fog back over it)
                float want = ArtAlphaFor(n);
                if (Mathf.Abs(n.artAlpha - want) > 0.001f || lit)
                {
                    n.artAlpha = Mathf.MoveTowards(n.artAlpha, want, dt * 0.8f);
                    n.art.color = ArtColor(n);
                }
            }
            float y = n.pos.y + c;
            n.visible = y > -n.size - 120f && y < viewH + n.size + 120f;
            if (!n.visible && n.flash <= 0f) continue;
            AnimateNode(n, dt, now);
            if (n.visible && n.hasView && rig != null && n.state != State.Locked)
                rig.Request(n.index, n.state == State.Soon ? 6 : n.state == State.Next ? 4 : n.state == State.Current ? 2 : 3);
        }
        if (cardNode != null && cardNode.hasView && sheetK > 0.01f && rig != null && cardNode.state != State.Locked)
            rig.Request(cardNode.index, 1, true);

        // head dot: a slow pulse (the next step)
        if (headDot.gameObject.activeSelf)
        {
            float p = 0.5f + 0.5f * Mathf.Sin(now * 4.2f);
            float s = 1f + 0.35f * p;
            headDotRt.localScale = new Vector3(s, s, 1f);
            headDot.color = Color.Lerp(new Color(1f, 1f, 1f, 0.55f), good, p);
        }

        // twinkles
        for (int k = 0; k < sparkles.Length; k++)
        {
            float tw = Mathf.Sin(now * 1.7f + sparkleSeed[k]);
            Color col = sparkles[k].color;
            col.a = Mathf.Max(0f, tw) * 0.5f;
            sparkles[k].color = col;
        }

        UpdatePin(dt, now);
        UpdateMotes(now);
        UpdateTrailSpark(dt);
        UpdateRipple(dt);
        if (flagRt != null && flagRt.gameObject.activeSelf)
        {
            flagCloth.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 2.3f) * 3.5f);
            flagCloth.localScale = new Vector3(1f + 0.035f * Mathf.Sin(now * 3.1f + 1f), 1f, 1f);
        }
        UpdateRecenter(c, viewH);
        UpdateRail(c, viewH, now);
        UpdateCard(dt);
        UpdateMoments(dt);
        UpdateEndlessTip(dt);
        if (fogMat != null)
        {
            fogBurst = Mathf.MoveTowards(fogBurst, 0f, dt * 0.7f);
            fogMat.SetFloat("_Burst", fogBurst);
            // a clearing in the veil around the next level (light on the goal); it glides on to the new next level when
            // one opens, and fades out when there is none (the last level, debug ALL LEVELS)
            Node goal = NodeOf(shownFrontier + 1);
            bool clear = goal != null && goal.state == State.Next;
            if (clear) clearAt = clearK <= 0.001f ? goal.pos : Vector2.MoveTowards(clearAt, goal.pos, dt * 600f);
            clearK = Mathf.MoveTowards(clearK, clear ? 1f : 0f, dt * 1.2f);
            fogMat.SetVector("_Spot", new Vector4(clearAt.x + (mapW - W) * 0.5f, contentH - clearAt.y, nextNodeSize * 1.6f, nextClearing * Smooth(clearK)));
        }

        // PLAY breathes while nothing else moves (an invitation, not a nag), its glow with it; every few seconds a glint
        // crosses the disc
        bool idle = !busy && !going && sheetK < 0.01f;
        float wave = 0.5f + 0.5f * Mathf.Sin(now * 2.6f);
        float breathe = idle ? 0.022f * wave : 0f;
        playRoot.localScale = new Vector3(1f + breathe, 1f + breathe, 1f);
        playGlow.color = new Color(good.r, good.g, good.b, idle ? 0.2f + 0.16f * wave : 0.2f);
        float g = idle ? Mathf.Repeat(now - t0, PlayGlintEvery) / 0.7f : 1f;
        playShine.color = new Color(1f, 1f, 1f, g < 1f ? 0.6f * Mathf.Sin(g * Mathf.PI) : 0f);
        playShine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-PlayD * 0.75f, PlayD * 0.75f, Mathf.Clamp01(g)), 0f);

        bool hot = ChallengeSystem.UnseenCount > 0;
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3.2f);
        chalGlow.color = new Color(1f, 0.8f, 0.3f, hot ? 0.25f + 0.3f * pulse : 0f);
        if (Time.frameCount % 30 == 0) RefreshChallenges();
    }

    // after the coroutines (which jump and scroll the map) and before the next frame: the map height at the focus line,
    // so a change of the view's size can put the same place back there (Update)
    void LateUpdate()
    {
        if (mapContent == null || mapView == null) return;
        focusMapY = ZoneY(focusHeight) - mapContent.anchoredPosition.y;
    }

    void AnimateNode(Node n, float dt, float now)
    {
        n.size = Mathf.MoveTowards(n.size, n.targetSize, dt * 260f);
        float press = Mathf.Lerp(1f, 0.93f, Smooth(n.press));
        float pop = n.appear < 1f ? Mathf.LerpUnclamped(0.4f, 1f, BackOut(n.appear)) : 1f;
        float flashPop = 1f + 0.12f * Smooth(n.flash);
        float s = n.size / nodeSize * press * pop * flashPop;
        n.body.localScale = new Vector3(s, s, 1f);
        n.flash = Mathf.MoveTowards(n.flash, 0f, dt * 1.6f);
        float shakeX = 0f;
        if (n.shake > 0f) { n.shake = Mathf.Max(0f, n.shake - dt); shakeX = Mathf.Sin(n.shake * 70f) * 12f * (n.shake / 0.35f); }
        n.body.anchoredPosition = new Vector2(shakeX, 0f);
        PlaceLabel(n);
        n.label.localScale = new Vector3(pop, pop, 1f);

        n.viewAlpha = Mathf.MoveTowards(n.viewAlpha, ViewAlphaFor(n) * (rig != null ? rig.FadeFor(n.index) : 1f), dt * 3f);
        n.view.color = new Color(1f, 1f, 1f, n.viewAlpha);

        bool current = n.state == State.Current, isNext = n.state == State.Next;
        // how close the goal is: everything about the next level gets livelier with it (goal gradient)
        float heat = isNext ? Mathf.Clamp01(shownProgress) : 0f;
        Color ha = n.accent;
        float haloA = current ? 0.32f + 0.14f * Mathf.Sin(now * 2.4f)
                    : isNext ? 0.17f + 0.15f * heat + 0.06f * Mathf.Sin(now * 2.2f + n.index)
                    : n.state == State.Locked ? 0f : 0.1f;
        ha.a = Mathf.Max(haloA, n.flash * 0.8f);
        n.halo.color = ha;

        // the next level: a slow sunburst, and every few seconds a beat - a glint across its glass, its lock wiggles, and
        // from halfway a sparkle on the lock. They fade in when a level becomes the next one (after an unlock) and out.
        n.nextK = Mathf.MoveTowards(n.nextK, isNext ? 1f : 0f, dt * 1.5f);
        bool fx = n.nextK > 0.001f;
        if (n.rays.gameObject.activeSelf != fx)
        {
            n.rays.gameObject.SetActive(fx);
            n.shine.gameObject.SetActive(fx);
            n.glint.gameObject.SetActive(fx);
        }
        float wiggle = 0f;
        if (fx)
        {
            Color rc = Color.Lerp(good, n.accent, 0.2f);
            rc.a = n.nextK * (0.14f + 0.16f * heat + 0.04f * Mathf.Sin(now * 1.9f + n.index));
            n.rays.color = rc;
            n.rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -now * 7f);

            float every = TeaseEvery(heat);
            if (isNext) n.tease += dt;
            if (n.tease >= every)
            {
                n.tease -= every;
                if (isNext) n.flash = Mathf.Max(n.flash, 0.3f);   // the trail's light has just arrived (UpdateTrailSpark)
            }
            float t = n.tease;   // seconds into this beat; the light runs along the trail in its last second or so
            float sw = Mathf.Clamp01(t / 0.7f);
            n.shine.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-nodeSize * 0.8f, nodeSize * 0.8f, Smooth(sw)), 0f);
            n.shine.color = new Color(1f, 1f, 1f, n.nextK * 0.6f * Mathf.Sin(sw * Mathf.PI));
            float wt = (t - 0.25f) / 0.45f;
            if (wt > 0f && wt < 1f) wiggle = Mathf.Sin(wt * Mathf.PI * 5f) * (1f - wt) * Mathf.Lerp(5f, 11f, heat);
            float gt = (t - 0.45f) / 0.55f;
            float g = heat >= 0.5f && gt > 0f && gt < 1f ? Mathf.Sin(gt * Mathf.PI) : 0f;
            n.glint.color = new Color(1f, 0.96f, 0.82f, g * n.nextK);
            n.glint.rectTransform.localScale = Vector3.one * (0.4f + 0.8f * g);
            n.glint.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Clamp01(gt) * 90f);
        }
        Color dc = n.dash.color;
        dc.a = Mathf.MoveTowards(dc.a, current ? 0.95f : 0f, dt * 3f);
        n.dash.color = dc;
        if (dc.a > 0.001f) n.dash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -now * 24f);
        if (n.state == State.Next)
        {
            n.arcShown = Mathf.MoveTowards(n.arcShown, shownProgress, dt * 1.2f);
            n.arc.fillAmount = n.arcShown;
        }
        if (n.lockImg.gameObject.activeSelf)
        {
            // a tap rattles it; otherwise the next level's lock wiggles on its beat. Bigger on the goal, smaller beyond;
            // a new crack makes it jump.
            n.lockImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, n.shake > 0f ? Mathf.Sin(n.shake * 55f) * 18f : wiggle);
            float ls = isNext ? 1.2f : 0.85f;
            if (n.crackPop > 0f)
            {
                n.crackPop = Mathf.MoveTowards(n.crackPop, 0f, dt * 2.5f);
                ls *= 1f + 0.28f * Mathf.Sin(n.crackPop * Mathf.PI);
            }
            n.lockImg.rectTransform.localScale = new Vector3(ls, ls, 1f);
        }
        // the reward ahead bobs (it is the next thing to get); a new star pops
        if (n.reward.gameObject.activeSelf)
        {
            float bob = Mathf.Sin(now * 2.6f + n.index) * 5f;
            n.rewardAt = n.rewardSnap ? n.rewardHome : Vector2.MoveTowards(n.rewardAt, n.rewardHome, dt * 360f);
            n.rewardSnap = false;
            n.reward.anchoredPosition = n.rewardAt + new Vector2(0f, bob);
        }
        if (n.starPop > 0f)
        {
            n.starPop = Mathf.MoveTowards(n.starPop, 0f, dt * 1.4f);
            for (int si = 0; si < n.stars.Length; si++)
            {
                float k = si == n.starsShown - 1 ? Mathf.Sin(Mathf.Clamp01(1f - n.starPop) * Mathf.PI) : 0f;
                n.stars[si].rectTransform.localScale = Vector3.one * (1f + 0.7f * k);
            }
        }
        n.ring.rectTransform.localScale = Vector3.one * (1f + 0.08f * Smooth(n.flash));
        // a press that lasts fills a ring round the level: at full, its card opens (a quick tap never shows it)
        float hold = 0f;
        for (int k = 0; k < n.inputs.Count; k++) hold = Mathf.Max(hold, n.inputs[k].HoldProgress);
        float hk = Mathf.InverseLerp(0.3f, 1f, hold);
        n.holdRing.fillAmount = hk;
        n.holdRing.color = new Color(1f, 1f, 1f, hk > 0f ? 0.92f : 0f);
        if (n.endless != null && n.endless.gameObject.activeSelf)
        {
            n.endless.anchoredPosition = n.body.anchoredPosition + n.endlessHome * s;
            float es = Mathf.Max(0.85f, s) * pop;
            n.endless.localScale = new Vector3(es, es, 1f);
        }
    }

    void UpdatePin(float dt, float now)
    {
        Node cur = NodeOf(shownFrontier);
        if (pinFollowsNode && cur != null) pinAt = Vector2.MoveTowards(pinAt, PinSpot(cur), dt * 900f);
        float bob = Mathf.Sin(now * 3f) * 7f;
        float hopY = 0f;
        if (pinHop >= 0f)
        {
            pinHop += dt / 0.22f;
            hopY = Mathf.Sin(Mathf.Clamp01(pinHop) * Mathf.PI) * 50f;
            if (pinHop >= 1f) pinHop = -1f;
        }
        // the pin stands on its spot (shadow stays on the ground) and bobs / hops above it
        pin.anchoredPosition = pinAt;
        pinBody.anchoredPosition = new Vector2(0f, Mathf.Max(0f, bob + 7f) + hopY);
        float lift = Mathf.Clamp01((bob + 7f + hopY) / 60f);
        pinShadow.localScale = new Vector3(1f - 0.35f * lift, 1f - 0.35f * lift, 1f);
        // the shop's portrait of the equipped character (painted into the SHOP button)
        if (shopRaw != null && shopRaw.color.a > 0.5f && pinFace.texture != shopRaw.texture)
        {
            pinFace.texture = shopRaw.texture;
            pinFace.color = Color.white;
            pinFace.uvRect = shopRaw.uvRect;
        }
    }

    IEnumerator Hop(Vector2 to, float seconds, float height)
    {
        Vector2 from = pinAt;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = t / seconds;
            pinAt = Vector2.Lerp(from, to, k) + new Vector2(0f, Mathf.Sin(k * Mathf.PI) * height);
            yield return null;
        }
        pinAt = to;
    }

    void UpdateRecenter(float c, float viewH)
    {
        Node cur = NodeOf(frontier);
        if (cur == null) return;
        float y = cur.pos.y + c;
        bool below = y < ZoneY(0f) + 40f, above = y > ZoneY(1f) - 40f;
        bool show = (below || above) && !busy && !going && sheetK < 0.01f;
        if (recenterRt.gameObject.activeSelf != show) recenterRt.gameObject.SetActive(show);
        if (!show) return;
        recenterArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, below ? -90f : 90f);
        recenterText.SetText("LEVEL {0}", frontier);
    }

    void UpdateCard(float dt)
    {
        if (!sheet.gameObject.activeSelf) return;
        sheetK = Mathf.MoveTowards(sheetK, sheetTarget, dt / (sheetTarget > 0.5f ? 0.26f : 0.18f));
        float e = sheetTarget > 0.5f ? BackOut(sheetK) : Smooth(sheetK);
        sheetGroup.alpha = Smooth(sheetK);
        cardRt.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(-cardRt.rect.height, 24f, e));
        if (sheetK <= 0f && sheetTarget <= 0f) { sheet.gameObject.SetActive(false); cardNode = null; }
    }

    void UpdateWallet(float dt)
    {
        int target = SaveSystem.Coins;
        if (!busy && Mathf.Abs(target - coinsShown) > 0.01f)
        {
            coinsShown = Mathf.MoveTowards(coinsShown, target, Mathf.Max(30f, Mathf.Abs(target - coinsShown) * 4f) * dt);
            coinsPunch = 1f;
        }
        int shown = Mathf.RoundToInt(coinsShown);
        bool relayout = false;
        if (shown != lastCoins) { lastCoins = shown; coinCount.SetText(ChUI.N(shown)); coinCount.ForceMeshUpdate(); relayout = true; }
        int gt = SaveSystem.Diamonds;
        if (Mathf.Abs(gt - shownGems) > 0.01f) { shownGems = Mathf.MoveTowards(shownGems, gt, Mathf.Max(20f, Mathf.Abs(gt - shownGems) * 4f) * dt); gemPunch = 1f; }
        int gs = Mathf.RoundToInt(shownGems);
        if (gs != lastGems) { lastGems = gs; gemText.SetText(ChUI.N(gs)); gemText.ForceMeshUpdate(); relayout = true; }
        if (relayout) LayoutPills();
        coinsPunch = Mathf.MoveTowards(coinsPunch, 0f, dt * 3f);
        gemPunch = Mathf.MoveTowards(gemPunch, 0f, dt * 3f);
        float cs = 1f + 0.2f * Smooth(coinsPunch);
        coinIco.localScale = new Vector3(cs, cs, 1f);
        float gsc = 1f + 0.2f * Smooth(gemPunch);
        gemIconRt.localScale = new Vector3(gsc, gsc, 1f);
    }

    void LayoutPills()
    {
        float gw = 12f + 48f + 10f + gemText.preferredWidth + 24f;
        gemPillRt.sizeDelta = new Vector2(gw, 76f);
        float right = -margin - 2f * (92f + 14f);   // left of the "?" and the gear
        // the coin pill grows to the left: a big balance must never reach BLOOP - then it shows short ("1.23M")
        float room = W + right - gw - 12f - (margin - 4f + titleText.preferredWidth + 22f);
        float cw = 12f + 52f + 10f + coinCount.preferredWidth + 24f;
        if (cw > room && lastCoins >= 10000)
        {
            coinCount.SetText(ShortNumber(lastCoins));
            coinCount.ForceMeshUpdate();
            cw = 12f + 52f + 10f + coinCount.preferredWidth + 24f;
        }
        coinPillRt.sizeDelta = new Vector2(cw, 76f);
        gemPillRt.anchoredPosition = new Vector2(right, gemPillRt.anchoredPosition.y);
        coinPillRt.anchoredPosition = new Vector2(right - gw - 12f, coinPillRt.anchoredPosition.y);
    }

    // 1234567 -> "1.23M", 98765 -> "98.7K" (only where the full number would not fit)
    static string ShortNumber(int n)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        if (n >= 999500) return (n / 1000000f).ToString(n >= 99950000 ? "0" : n >= 9995000 ? "0.#" : "0.##", ci) + "M";
        if (n >= 1000) return (n / 1000f).ToString(n >= 100000 ? "0" : "0.#", ci) + "K";
        return n.ToString(ci);
    }

    void UpdateEyes(float dt, float now)
    {
        if (pupils[0] == null) return;
        // look at the current level's node (or along a scroll), relative to the title
        Vector2 want = Vector2.zero;
        Node cur = NodeOf(shownFrontier);
        if (mapScroll != null && mapScroll.velocity.sqrMagnitude > 400f) want = new Vector2(0f, -Mathf.Sign(mapScroll.velocity.y));
        else if (cur != null && cur.rt != null)
        {
            Vector2 d = (Vector2)(cur.rt.position - titleText.rectTransform.position);
            if (d.sqrMagnitude > 1f) want = d.normalized;
        }
        look = Vector2.Lerp(look, want, 1f - Mathf.Exp(-dt * 6f));
        blinkIn -= dt;
        if (blinkIn <= 0f && blinkT < 0f) { blinkT = 0f; blinkIn = Random.Range(2.2f, 5f); }
        float sy = 1f;
        if (blinkT >= 0f)
        {
            blinkT += dt / 0.14f;
            sy = Mathf.Lerp(1f, 0.12f, Mathf.Sin(Mathf.Clamp01(blinkT) * Mathf.PI));
            if (blinkT >= 1f) blinkT = -1f;
        }
        for (int i = 0; i < 2; i++)
        {
            if (pupils[i] == null) continue;
            pupils[i].anchoredPosition = pupilHome[i] + look * pupilRadius;
            pupils[i].localScale = new Vector3(1f, sy, 1f);
        }
    }

    void Back()
    {
        if (Suspended || ChallengesPopup.IsOpen || DifficultyPanel312.IsOpen || DailyHub315.IsOpen || CharacterReveal315.IsOpen || ReminderPrompt315.IsOpen || going) return;   // the shop and the popups handle their own back
        if (resetSheet.gameObject.activeSelf) ShowResetConfirm(false);
        else if (settingsRt.gameObject.activeSelf) ShowSettings(false);
        else if (sheet.gameObject.activeSelf) CloseCard(false);
    }

    // ------------------------------------------------------------------ moments: banner, toast, shards, coins

    void ShowBanner(string title, string sub, Color accent, float seconds)
    {
        bannerText.text = title;
        bannerSub.text = sub;
        bannerSub.color = Color.Lerp(accent, Color.white, 0.35f);
        bannerT = 0f;
        bannerLife = seconds;
        bannerRt.gameObject.SetActive(true);
        bannerRt.SetAsLastSibling();
    }

    void ShowToast(string text, float seconds)
    {
        toastText.text = text;
        toastText.ForceMeshUpdate();
        toastRt.sizeDelta = new Vector2(toastText.preferredWidth + 90f, 84f);
        toastT = seconds;
        toastRt.gameObject.SetActive(true);
        toastRt.SetAsLastSibling();
    }

    void UpdateMoments(float dt)
    {
        if (bannerT >= 0f)
        {
            bannerT += dt;
            float popIn = bannerT < 0.3f ? Mathf.LerpUnclamped(0.5f, 1f, BackOut(bannerT / 0.3f)) : 1f;
            float outK = Smooth((bannerT - (bannerLife - 0.35f)) / 0.35f);
            bannerRt.localScale = new Vector3(popIn, popIn, 1f);
            float a = Smooth(bannerT / 0.15f) * (1f - outK);
            bannerPlate.alpha = a;
            if (bannerT >= bannerLife) { bannerT = -1f; bannerRt.gameObject.SetActive(false); }
        }
        if (toastT > 0f)
        {
            toastT -= dt;
            float a = Smooth(Mathf.Min(1f, toastT / 0.3f));
            toastRt.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, a);
            toastRt.anchoredPosition = new Vector2(0f, 300f + (1f - a) * -30f);
            toastGroup.alpha = a;
            if (toastT <= 0f) toastRt.gameObject.SetActive(false);
        }
    }

    IEnumerator Shatter(Vector3 at, Color accent)
    {
        const int Shards = 8, Sparks = 14;
        var pieces = new RectTransform[Shards + Sparks];
        var imgs = new Image[pieces.Length];
        var vel = new Vector2[pieces.Length];
        for (int i = 0; i < pieces.Length; i++)
        {
            bool shard = i < Shards;
            Image img = NewImage(overlayRt, shard ? "Shard" : "Spark", shard ? MenuIcons.Spark : JourneyIcons.Diamond, shard ? Color.white : (i % 2 == 0 ? good : accent));
            img.raycastTarget = false;
            imgs[i] = img;
            pieces[i] = img.rectTransform;
            pieces[i].position = at;
            pieces[i].sizeDelta = shard ? new Vector2(20f, 20f) : new Vector2(16f, 16f);
            float ang = i * 137.5f * Mathf.Deg2Rad;
            vel[i] = shard ? new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) + 0.6f) * Random.Range(380f, 640f)
                           : new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(260f, 520f) + new Vector2(0f, 200f);
        }
        const float Dur = 1.1f;
        for (float t = 0f; t < Dur; t += Time.unscaledDeltaTime)
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < pieces.Length; i++)
            {
                vel[i] += new Vector2(0f, i < Shards ? -1500f : -260f) * dt;
                pieces[i].anchoredPosition += vel[i] * dt;
                pieces[i].localRotation = Quaternion.Euler(0f, 0f, t * (i % 2 == 0 ? 540f : -420f));
                Color c = imgs[i].color;
                c.a = 1f - Smooth(t / (Dur * (i < Shards ? 0.6f : 0.95f)));
                imgs[i].color = c;
            }
            yield return null;
        }
        for (int i = 0; i < pieces.Length; i++) Destroy(pieces[i].gameObject);
    }

    // The level reward (already in the wallet): "+5,000" rises from the lock and coins stream into the coin pill.
    // (count / labelSize: the one big bonus of a multi-level unlock streams more coins under a bigger label)
    IEnumerator CoinsFly(Vector3 from, int amount, int count = 14, float labelSize = 66f)
    {
        var label = NewText(overlayRt, "Reward", titleFont, labelSize, good, TextAlignmentOptions.Center);
        label.rectTransform.sizeDelta = new Vector2(800f, labelSize * 1.4f);
        label.rectTransform.position = from;
        label.text = "+" + ChUI.N(amount);
        Shadow(label);
        Vector2 l0 = label.rectTransform.anchoredPosition;
        int N = Mathf.Max(1, count);
        var coins = new RectTransform[N];
        var mids = new Vector3[N];
        float scale = cv.scaleFactor;
        for (int i = 0; i < N; i++)
        {
            Image c = NewImage(overlayRt, "Coin", MenuIcons.Coin, Color.white);
            c.raycastTarget = false;
            coins[i] = c.rectTransform;
            coins[i].sizeDelta = new Vector2(56f, 56f);
            coins[i].position = from;
            coins[i].gameObject.SetActive(false);
            mids[i] = from + (Vector3)(new Vector2(Random.Range(-280f, 280f), Random.Range(140f, 420f)) * scale);
        }
        float start = coinsShown, per = amount / (float)N;
        const float Life = 0.7f, Stagger = 0.05f;
        float Total = Mathf.Max(1.7f, 0.2f + (N - 1) * Stagger + Life);   // 1.7 s for the usual 14 coins; every coin lands
        int landed = 0;
        for (float t = 0f; t < Total; t += Time.unscaledDeltaTime)
        {
            float pop = t < 0.25f ? Mathf.LerpUnclamped(0.4f, 1.15f, Smooth(t / 0.25f)) : Mathf.Lerp(1.15f, 1f, Smooth((t - 0.25f) / 0.2f));
            label.rectTransform.localScale = new Vector3(pop, pop, 1f);
            label.rectTransform.anchoredPosition = l0 + new Vector2(0f, 60f + 100f * Smooth(t / Total));
            label.alpha = 1f - Smooth((t - (Total - 0.55f)) / 0.5f);
            Vector3 to = coinIco.position;
            for (int i = 0; i < N; i++)
            {
                float k = (t - 0.15f - i * Stagger) / Life;
                bool live = k > 0f && k < 1f;
                if (coins[i].gameObject.activeSelf != live)
                {
                    coins[i].gameObject.SetActive(live);
                    if (!live && k >= 1f)
                    {
                        landed++;
                        coinsPunch = 1f;
                        coinsShown = Mathf.Min(SaveSystem.Coins, start + per * landed);
                        if (landed % 3 == 1) GameAudio.Play(Sfx.Tick, 0.4f, 1.2f);
                    }
                }
                if (!live) continue;
                float e = Smooth(k);
                coins[i].position = Vector3.Lerp(Vector3.Lerp(from, mids[i], e), Vector3.Lerp(mids[i], to, e), e);
                float s = Mathf.Lerp(1f, 0.6f, e);
                coins[i].localScale = new Vector3(s, s, 1f);
            }
            yield return null;
        }
        coinsShown = Mathf.Min(SaveSystem.Coins, start + amount);
        MenuFeedback.Light();
        for (int i = 0; i < N; i++) Destroy(coins[i].gameObject);
        Destroy(label.gameObject);
    }

    // ------------------------------------------------------------------ scrolling

    void JumpTo(float y, float at)
    {
        mapContent.anchoredPosition = new Vector2(0f, ScrollYFor(y, at));
        mapScroll.StopMovement();
    }

    /// <summary>Content offset that puts map height y at `at` of the open zone (0 = just above the dock, 1 = under the top bar).</summary>
    float ScrollYFor(float y, float at) => ScrollYForScreen(y, ZoneY(at));

    /// <summary>Viewport height of `at` in the open zone between the dock and the top bar (safe-area aware).</summary>
    float ZoneY(float at)
    {
        Insets(out float bottom, out float top);
        float viewH = mapView.rect.height;
        return Mathf.Lerp(bottom + dockHeight, viewH - top - topBarHeight, at);
    }

    float ScrollYForScreen(float y, float screenY)
    {
        float viewH = mapView.rect.height;
        return Mathf.Clamp(screenY - y, -(contentH - viewH), 0f);
    }

    IEnumerator ScrollTo(float y, float at, float seconds) => ScrollToScreen(y, ZoneY(at), seconds);

    IEnumerator ScrollToScreen(float y, float screenY, float seconds)
    {
        mapScroll.StopMovement();
        float from = mapContent.anchoredPosition.y, to = ScrollYForScreen(y, screenY);
        if (Mathf.Abs(to - from) < 1f) yield break;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            mapContent.anchoredPosition = new Vector2(0f, Mathf.Lerp(from, to, EaseInOut(t / seconds)));
            mapScroll.velocity = Vector2.zero;
            yield return null;
        }
        mapContent.anchoredPosition = new Vector2(0f, to);
    }

    static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    // ------------------------------------------------------------------ helpers

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) * 0.5f; }
    static float BackOut(float x) { x = Mathf.Clamp01(x); const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }

    // A soft drop shadow (TMP underlay) on a runtime copy of the font material - the font asset is never touched.
    void Shadow(TextMeshProUGUI t)
    {
        Material src = t.fontSharedMaterial;
        if (src == null) return;
        if (!shadowMats.TryGetValue(src, out Material m))
        {
            m = new Material(src) { name = src.name + " (journey shadow)" };
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.6f));
            m.SetFloat("_UnderlayOffsetX", 0.4f);
            m.SetFloat("_UnderlayOffsetY", -0.6f);
            m.SetFloat("_UnderlaySoftness", 0.55f);
            m.SetFloat("_UnderlayDilate", 0.2f);
            shadowMats[src] = m;
        }
        t.fontSharedMaterial = m;
    }
}

/// <summary>The journey rail's touch: a tap flies the map to that part of the journey, a drag scrubs it.</summary>
public class JourneyRailInput : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerClickHandler
{
    public System.Action<float, bool> onFraction;
    bool dragged;

    float Fraction(PointerEventData e)
    {
        var rt = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out Vector2 local)) return -1f;
        Rect r = rt.rect;
        return Mathf.Clamp01((local.y - r.yMin) / Mathf.Max(1f, r.height));
    }

    public void OnPointerDown(PointerEventData e) => dragged = false;

    public void OnDrag(PointerEventData e)
    {
        dragged = true;
        float f = Fraction(e);
        if (f >= 0f) onFraction?.Invoke(f, false);
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (dragged) return;
        float f = Fraction(e);
        if (f >= 0f) onFraction?.Invoke(f, true);
    }
}

/// <summary>A level on the map: tap = play it, hold = its card. A drag hands over to the map's scroll and cancels both.</summary>
public class JourneyNodeInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
{
    public System.Action down, up, click, hold;
    /// <summary>Optional: the press position (screen px), after `down`.</summary>
    public System.Action<Vector2> downAt;
    public float holdSeconds = 0.42f;
    PointerEventData pressed;
    float t;
    bool held;

    /// <summary>0..1 while a press is on its way to a hold (0 when not pressed, dragging or already held).</summary>
    public float HoldProgress => pressed != null && !held && !pressed.dragging ? Mathf.Clamp01(t / holdSeconds) : 0f;

    public void OnPointerDown(PointerEventData e) { pressed = e; t = 0f; held = false; down?.Invoke(); downAt?.Invoke(e.position); }
    public void OnPointerUp(PointerEventData e) { pressed = null; up?.Invoke(); }
    public void OnPointerExit(PointerEventData e) { if (pressed != null && pressed.dragging) { pressed = null; up?.Invoke(); } }
    public void OnPointerClick(PointerEventData e) { if (held || e.dragging) return; click?.Invoke(); }

    void Update()
    {
        if (pressed == null) return;
        if (pressed.dragging) { pressed = null; up?.Invoke(); return; }
        t += Time.unscaledDeltaTime;
        if (!held && t >= holdSeconds) { held = true; pressed = null; up?.Invoke(); hold?.Invoke(); }
    }
}
