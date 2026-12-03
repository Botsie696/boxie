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
///   Next       the next level sits under a thin veil of fog: you can see its world, darkened, behind a lock, with a gold
///              arc and lit dots showing how far into the current level you have got (JourneyProgress.Furthest, recorded in
///              the game scene). Above it the clouds are thick: unexplored levels show only "?" (curiosity gap, fog of war).
///   Dock       PLAY (the latest level, one tap), SHOP (the equipped character), ENDLESS (the latest level, forever),
///              CHALLENGES above SHOP. Top bar: BLOOP (with eyes), best score, coins, diamonds, settings, % explored.
///   Card       tap a level: a card rises with its live world, name, state and endless best; PLAY / ENDLESS, or for a locked
///              level what opens it and how close you are.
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
    public float dockHeight = 250f;
    [Tooltip("Size of each level's live world (render target, reference px) and its render scale.")]
    public Vector2 previewPixels = new Vector2(1000f, 560f);
    [Range(0.25f, 1f)] public float previewRenderScale = 0.62f;
    [Range(1f, 2.5f)] public float previewPullBack = 1.3f;

    [Header("Journey feel")]
    [Tooltip("Seconds per dot when dots light up (new progress, the walk to a new level).")]
    public float dotStepSeconds = 0.05f;
    [Tooltip("Seconds the fog takes to roll back one level.")]
    public float revealSeconds = 1.25f;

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
        // replay goals (JourneyStars) above the node; the next level's reward chip
        public Image[] stars;
        public int starsShown;
        public float starPop;
        public RectTransform reward;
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
    TextMeshProUGUI railYouText;
    ScrollRect mapScroll;
    JourneyRegionsGraphic regions;
    JourneyPathGraphic path;
    RawImage fog;
    Material fogMat, cardFogMat;
    Image headDot;
    RectTransform headDotRt;
    Vector2[] dotPos;
    Image[] sparkles;
    float[] sparkleSeed;
    // the map's shape: each level's height (index 1..count) and the trail's detour point between level s and s + 1
    float[] levelY;
    Vector2[] bendPos;
    RectTransform hitLayer;
    // the record flag planted on the trail where your furthest run ended; the ripple where a level's area is pressed
    RectTransform flagRt, flagCloth;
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

    // dock
    RectTransform dock, playRoot, chalRt, recenterRt, endlessDockRt;
    TextMeshProUGUI playSubText, endlessCap, chalBadgeText, recenterText;
    Image chalGlow, recenterArrow;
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
    Node cardNode;
    float sheetK, sheetTarget;

    // settings
    RectTransform settingsRt, resetSheet;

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
        if (checkpoints == null || checkpoints.Count == 0) { Debug.LogError("[Journey] no checkpoint set."); enabled = false; return; }
        count = checkpoints.Count;
        frontier = Mathf.Clamp(SaveSystem.RealHighestCheckpoint, 1, count);
        openTo = Mathf.Clamp(SaveSystem.HighestCheckpoint, 1, count);
        shownFrontier = frontier;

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
        BuildCard();
        BuildSettings();
        BuildOverlay();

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
        StartCoroutine(Run());
    }

    void OnDestroy()
    {
        if (fogMat != null) Destroy(fogMat);
        if (cardFogMat != null) Destroy(cardFogMat);
        if (nodes != null) foreach (Node n in nodes) if (n != null && n.bandMat != null) Destroy(n.bandMat);
        foreach (var m in shadowMats.Values) if (m != null) Destroy(m);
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
        for (int side = 0; side < 2; side++)
        {
            Image shade = NewImage(rootRt, side == 0 ? "ShadeLeft" : "ShadeRight", JourneyIcons.SideFade, new Color(mapInk.r, mapInk.g, mapInk.b, 0.6f));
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
        RectTransform regRt = Layer("Ground");
        regions = regRt.gameObject.AddComponent<JourneyRegionsGraphic>();
        regions.raycastTarget = false;
        FillRegions();

        // ---- world art: each level's own look (a softened postcard of its start) as its band of the map ----
        artLayer = Layer("WorldArt");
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

        // ---- each level's whole band is its button (under the nodes, which keep their own) ----
        hitLayer = Layer("Areas");
        BuildAreas();

        moteLayer = Layer("Motes");
        nodeLayer = Layer("Nodes");
        farLabelLayer = Layer("FarLabels");

        // ---- fog of war ----
        RectTransform fogRt = Layer("Fog");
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
            WireInput(area.gameObject.AddComponent<JourneyNodeInput>(), n, true);
        }
    }

    void WireInput(JourneyNodeInput input, Node n, bool area)
    {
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

    RectTransform Layer(string name)
    {
        RectTransform r = NewRect(mapContent, name);
        Stretch(r);
        r.pivot = Vector2.zero;
        return r;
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
            var tex = Resources.Load<Texture2D>(postcardFolder + "/Level_" + n.index.ToString("00"));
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
            float boxA = W / h, texA = (float)tex.width / Mathf.Max(1, tex.height);
            Rect uv;
            if (texA > boxA) { float w = boxA / texA; uv = new Rect(0.5f - w * 0.5f, 0f, w, 1f); }
            else { float v = texA / boxA; uv = new Rect(0f, 0.5f - v * 0.5f, 1f, v); }
            n.art.uvRect = uv;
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

    // Light: your level's world glows, explored ones are calmer, the coming ones dimmer (they also sit under the veil).
    Color ArtColor(Node n)
    {
        float k = n.state == State.Current ? 1f : n.state == State.Cleared || n.state == State.Open ? 0.8f : n.state == State.Next ? 0.75f : 0.62f;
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
            case State.Next: return 0.85f;
            case State.Soon: return 0.7f;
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
            n.still = Resources.Load<Texture2D>(postcardFolder + "/Level_" + n.index.ToString("00"));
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

        n.lockImg = NewImage(n.body, "Lock", MenuIcons.Lock, Color.white);
        Place(n.lockImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(B * 0.36f, B * 0.36f), new Vector2(0.5f, 0.5f));
        n.lockImg.raycastTarget = false;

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

        // replay goals: three stars over the level (its endless best, JourneyStars)
        n.stars = new Image[JourneyStars.Max];
        for (int s = 0; s < n.stars.Length; s++)
        {
            Image st = NewImage(n.body, "Star" + (s + 1), JourneyIcons.Star, new Color(1f, 1f, 1f, 0.3f));
            float sx = (s - 1) * 40f, sy = B * 0.5f + (s == 1 ? 38f : 26f), sz = s == 1 ? 38f : 31f;   // clear of the portal rim
            Place(st.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(sx, sy), new Vector2(sz, sz), new Vector2(0.5f, 0.5f));
            st.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(s - 1) * 14f);
            st.raycastTarget = false;
            n.stars[s] = st;
        }

        // the next level's reward, in sight: "+10,000" on a gold chip over it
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
        PlaceLabel(n);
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
        Place(gearRt, new Vector2(1f, 1f), new Vector2(-margin, cy), new Vector2(92f, 92f), new Vector2(1f, 0.5f));
        Image gi = NewImage(gearRt, "Icon", MenuIcons.Gear, new Color(1f, 1f, 1f, 0.92f));
        Place(gi.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f), new Vector2(0.5f, 0.5f));
        gi.raycastTarget = false;
        Image gh = NewImage(gearRt, "Hit", null, new Color(0f, 0f, 0f, 0f));
        Place(gh.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124f, 124f), new Vector2(0.5f, 0.5f));
        gear.onClick.AddListener(() => ShowSettings(true));

        // "?": replay the short tutorial any time (scene 3.13 tutorial, Tut313Replay), same look as the gear, left of it
        Button help = NewButton(topBarRt, "Tutorial", MenuIcons.Round, panel, out RectTransform helpRt);
        Place(helpRt, new Vector2(1f, 1f), new Vector2(-margin - 92f - 14f, cy), new Vector2(92f, 92f), new Vector2(1f, 0.5f));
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

    // ------------------------------------------------------------------ build: dock

    void BuildDock()
    {
        dock = NewRect(safeRt, "BottomBar");   // DifficultyMenuUI312 hangs its difficulty pill on "BottomBar"
        dock.anchorMin = new Vector2(0f, 0f);
        dock.anchorMax = new Vector2(1f, 0f);
        dock.pivot = new Vector2(0.5f, 0f);
        dock.sizeDelta = new Vector2(0f, dockHeight);
        dockGroup = dock.gameObject.AddComponent<CanvasGroup>();
        Image fade = NewImage(dock, "Fade", MenuIcons.Gradient, mapInk);
        fade.rectTransform.anchorMin = Vector2.zero;
        fade.rectTransform.anchorMax = Vector2.one;
        fade.rectTransform.offsetMin = new Vector2(0f, 90f);
        fade.rectTransform.offsetMax = new Vector2(0f, 210f);
        fade.raycastTarget = false;
        Image solid = NewImage(dock, "Ground", null, mapInk);
        solid.rectTransform.anchorMin = Vector2.zero;
        solid.rectTransform.anchorMax = new Vector2(1f, 0f);
        solid.rectTransform.offsetMin = new Vector2(0f, -400f);
        solid.rectTransform.offsetMax = new Vector2(0f, 92f);
        solid.raycastTarget = true;   // taps on the dock never fall through to a level area

        const float h = 136f, y = 52f;

        // SHOP: the equipped character's portrait in a rarity ring (ShopController paints it through Bind)
        Button shopBtn = NewButton(dock, "Shop", MenuIcons.Round, new Color(0.06f, 0.08f, 0.16f, 1f), out RectTransform shopRt);
        Place(shopRt, Vector2.zero, new Vector2(margin, y), new Vector2(h, h), Vector2.zero);
        Image sm = NewImage(shopRt, "Mask", MenuIcons.Round, Color.white);
        Place(sm.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(h - 12f, h - 12f), new Vector2(0.5f, 0.5f));
        sm.raycastTarget = false;
        sm.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        shopRaw = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        shopRaw.transform.SetParent(sm.rectTransform, false);
        Stretch(shopRaw.rectTransform);
        shopRaw.texture = MenuIcons.Cube.texture;
        shopRaw.color = new Color(1f, 1f, 1f, 0f);
        shopRaw.raycastTarget = false;
        shopRingImg = NewImage(shopRt, "Ring", JourneyIcons.ThinRing, good);
        shopRingImg.type = Image.Type.Simple;
        Stretch(shopRingImg.rectTransform);
        shopRingImg.raycastTarget = false;
        DockTag(shopRt, "SHOP", good, ink, 112f);
        shopBtn.onClick.AddListener(OpenShop);

        // ENDLESS: the latest level's world, forever (its own best)
        Button endBtn = NewButton(dock, "Endless", MenuIcons.Round, new Color(0.06f, 0.08f, 0.16f, 1f), out endlessDockRt);
        Place(endlessDockRt, new Vector2(1f, 0f), new Vector2(-margin, y), new Vector2(h, h), new Vector2(1f, 0f));
        Image er = NewImage(endlessDockRt, "Ring", JourneyIcons.ThinRing, new Color(1f, 1f, 1f, 0.3f));
        er.type = Image.Type.Simple;
        Stretch(er.rectTransform);
        er.raycastTarget = false;
        Image ei = NewImage(endlessDockRt, "Icon", MenuIcons.Infinity, Color.white);
        Place(ei.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(76f, 76f), new Vector2(0.5f, 0.5f));
        ei.raycastTarget = false;
        endlessCap = DockTag(endlessDockRt, "ENDLESS", new Color(0.06f, 0.08f, 0.16f, 1f), Color.white, 150f);
        endBtn.onClick.AddListener(() => Go(frontier, true, NodeOf(frontier)));

        // PLAY: the one gold thing - the latest level, one tap
        playRoot = NewRect(dock, "PlayRoot");
        playRoot.anchorMin = new Vector2(0f, 0f);
        playRoot.anchorMax = new Vector2(1f, 0f);
        playRoot.pivot = new Vector2(0.5f, 0f);
        playRoot.offsetMin = new Vector2(margin + h + 22f, y);
        playRoot.offsetMax = new Vector2(-(margin + h + 22f), y + h);
        Image glow = NewImage(playRoot, "Glow", MenuIcons.SoftPill, new Color(good.r, good.g, good.b, 0.4f));
        glow.rectTransform.anchorMin = Vector2.zero;
        glow.rectTransform.anchorMax = Vector2.one;
        glow.rectTransform.offsetMin = new Vector2(-28f, -38f);
        glow.rectTransform.offsetMax = new Vector2(28f, 16f);
        glow.raycastTarget = false;
        Button play = NewButton(playRoot, "Play", MenuIcons.Pill, good, out RectTransform face);
        Stretch(face);
        face.GetComponent<Image>().pixelsPerUnitMultiplier = 32f / 68f;
        var ps = face.GetComponent<PressScale>(); if (ps != null) ps.dropPixels = 6f;
        Image icon = NewImage(face, "Icon", MenuIcons.Play, ink);
        Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(54f, 54f), new Vector2(0f, 0.5f));
        icon.raycastTarget = false;
        var pl = NewText(face, "Label", titleFont, 62f, ink, TextAlignmentOptions.Center);
        Place(pl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(22f, 15f), new Vector2(420f, 76f), new Vector2(0.5f, 0.5f));
        pl.text = "PLAY";
        pl.characterSpacing = 6f;
        playSubText = NewText(face, "Sub", bodyFont, 22f, new Color(ink.r, ink.g, ink.b, 0.78f), TextAlignmentOptions.Center);
        Place(playSubText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(22f, -33f), new Vector2(420f, 30f), new Vector2(0.5f, 0.5f));
        playSubText.characterSpacing = 4f;
        playSubText.enableAutoSizing = true;
        playSubText.fontSizeMin = 16f;
        playSubText.fontSizeMax = 22f;
        play.onClick.AddListener(() => Go(frontier, false, NodeOf(frontier)));

        // CHALLENGES: above SHOP, gold ring and badge (k/5, or "!" for a completion not seen yet)
        Button chal = NewButton(safeRt, "Challenges", MenuIcons.Round, new Color(0.06f, 0.08f, 0.16f, 0.94f), out chalRt);
        Place(chalRt, Vector2.zero, new Vector2(margin + h * 0.5f, y + h + 96f), new Vector2(112f, 112f), new Vector2(0.5f, 0.5f));
        chalGlow = NewImage(chalRt, "Glow", ChallengeIcons.Glow, new Color(1f, 0.8f, 0.3f, 0f));
        Place(chalGlow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 240f), new Vector2(0.5f, 0.5f));
        chalGlow.raycastTarget = false;
        chalGlow.transform.SetAsFirstSibling();
        Image cr = NewImage(chalRt, "Ring", JourneyIcons.ThinRing, good);
        cr.type = Image.Type.Simple;
        Stretch(cr.rectTransform);
        cr.raycastTarget = false;
        Image cicon = NewImage(chalRt, "Icon", ChallengeIcons.Scroll, good);
        Place(cicon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62f, 62f), new Vector2(0.5f, 0.5f));
        cicon.raycastTarget = false;
        Image badge = NewImage(chalRt, "Badge", MenuIcons.Pill, good);
        badge.pixelsPerUnitMultiplier = 32f / 21f;
        Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(16f, 8f), new Vector2(70f, 42f), new Vector2(1f, 1f));
        badge.raycastTarget = false;
        chalBadgeText = NewText(badge.rectTransform, "Count", titleFont, 26f, ink, TextAlignmentOptions.Center);
        Stretch(chalBadgeText.rectTransform);
        chalBadgeText.rectTransform.offsetMin = new Vector2(0f, 2f);
        chal.onClick.AddListener(() =>
        {
            if (busy || going) return;
            MenuFeedback.Selection();
            GameAudio.Play(Sfx.UiTap);
            ChallengesPopup.Open(titleFont, bodyFont, RefreshChallenges);
        });
        RefreshChallenges();

        // back-to-you chip: shows when the current level is off screen
        Button rc = NewButton(safeRt, "Recenter", MenuIcons.Pill, new Color(0.06f, 0.08f, 0.16f, 0.96f), out recenterRt);
        rc.image.pixelsPerUnitMultiplier = 32f / 30f;
        Place(recenterRt, new Vector2(1f, 0f), new Vector2(-margin, y + h + 70f), new Vector2(210f, 64f), new Vector2(1f, 0.5f));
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

    TextMeshProUGUI DockTag(RectTransform on, string text, Color fill, Color txt, float width)
    {
        Image tag = NewImage(on, "Tag", MenuIcons.Pill, fill);
        tag.pixelsPerUnitMultiplier = 32f / 19f;
        tag.raycastTarget = false;
        Place(tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -16f), new Vector2(width, 38f), new Vector2(0.5f, 0f));
        var l = NewText(tag.rectTransform, "Label", titleFont, 24f, txt, TextAlignmentOptions.Center);
        Stretch(l.rectTransform);
        l.rectTransform.offsetMin = new Vector2(0f, 1f);
        l.text = text;
        l.characterSpacing = 5f;
        return l;
    }

    void RefreshDock()
    {
        Node f = NodeOf(frontier);
        string name = f != null && f.profile != null ? f.profile.displayName.ToUpperInvariant() : "";
        if (frontier == 1 && JourneyProgress.Furthest <= 0) playSubText.text = "START YOUR JOURNEY";
        else playSubText.text = "LEVEL " + frontier + "  ·  " + name;
        int eb = PlayerPrefs.GetInt(EndlessRun.BestKey(GameLaunchRequest.GameScene, frontier), 0);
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
        cr.anchoredPosition = new Vector2(0f, -28f);
        var total = NewText(railRt, "Total", titleFont, 22f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
        Place(total.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -58f), new Vector2(80f, 28f), new Vector2(0.5f, 0.5f));
        total.text = count.ToString();
        Shadow(total);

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
            Place(st.rectTransform, new Vector2(1f, 1f), new Vector2(-128f - (cardStars.Length - 1 - s) * 60f, -30f), new Vector2(56f, 56f), new Vector2(1f, 1f));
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
        Place(cardBar, new Vector2(0f, 1f), new Vector2(48f, -24f - 560f - 140f), new Vector2(W - 36f - 96f - 140f, 26f), new Vector2(0f, 1f));
        Image fill = NewImage(cardBar, "Fill", MenuIcons.Pill, good);
        fill.pixelsPerUnitMultiplier = 32f / 12f;
        fill.raycastTarget = false;
        cardBarFill = fill.rectTransform;
        cardBarFill.anchorMin = Vector2.zero; cardBarFill.anchorMax = new Vector2(0f, 1f); cardBarFill.pivot = new Vector2(0f, 0.5f);
        cardBarFill.sizeDelta = new Vector2(26f, 0f);
        cardPct = NewText(cardRt, "Pct", titleFont, 36f, good, TextAlignmentOptions.Right);
        Place(cardPct.rectTransform, new Vector2(1f, 1f), new Vector2(-48f, -24f - 560f - 128f), new Vector2(160f, 50f), new Vector2(1f, 1f));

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
        ce.onClick.AddListener(() => { if (cardNode != null && IsOpen(cardNode)) Go(cardNode.index, true, cardNode); });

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

        bool dbg = Debug.isDebugBuild;
        RectTransform sheetRt = NewRect(settingsRt, "Card");
        Place(sheetRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, dbg ? 1500f : 1140f), new Vector2(0.5f, 0.5f));
        Image cb = sheetRt.gameObject.AddComponent<Image>();
        cb.sprite = MenuIcons.Pill; cb.type = Image.Type.Sliced; cb.pixelsPerUnitMultiplier = 32f / 36f;
        cb.color = new Color(0.07f, 0.09f, 0.18f, 0.98f);
        sheetRt.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        var title = NewText(sheetRt, "Title", titleFont, 60f, Color.white, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(700f, 90f), new Vector2(0.5f, 1f));
        title.text = "SETTINGS";
        title.characterSpacing = 4f;

        float y = -190f;
        ChoiceRow(sheetRt, "MUSIC", y, "ON", "OFF", () => GameAudio.MusicOn, v => GameAudio.MusicOn = v); y -= 150f;
        ChoiceRow(sheetRt, "SOUND", y, "ON", "OFF", () => GameAudio.SoundOn, v => GameAudio.SoundOn = v); y -= 150f;
        ChoiceRow(sheetRt, "HAPTICS", y, "ON", "OFF", () => SaveSystem.Data.settings.haptics, v => { SaveSystem.Data.settings.haptics = v; SaveSystem.MarkDirty(); }); y -= 150f;
        ChoiceRow(sheetRt, "CONTROLS", y, "TAP", "FLICK", () => ControlSettings.Mode == ControlMode.TapDoubleTap,
                  v => ControlSettings.Mode = v ? ControlMode.TapDoubleTap : ControlMode.Flick); y -= 160f;

        WideButton(sheetRt, "HOW TO PLAY", y, new Color(1f, 1f, 1f, 0.12f), Color.white, () => { MenuFeedback.Selection(); GameAudio.Play(Sfx.UiTap); Tut313Replay.Open(); });
        y -= 140f;
        WideButton(sheetRt, "RESET GAME", y, new Color(danger.r, danger.g, danger.b, 0.22f), new Color(1f, 0.82f, 0.82f), () => ShowResetConfirm(true));
        y -= 150f;
        if (dbg)
        {
            var tag = NewText(sheetRt, "DebugTag", bodyFont, 22f, new Color(1f, 0.6f, 0.4f, 0.9f), TextAlignmentOptions.Left);
            Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(72f, y + 40f), new Vector2(500f, 30f), new Vector2(0f, 0.5f));
            tag.text = "DEBUG";
            tag.characterSpacing = 6f;
            ChoiceRow(sheetRt, "ALL LEVELS", y - 30f, "ON", "OFF", () => SaveSystem.UnlockAllDebug, v => { SaveSystem.UnlockAllDebug = v; Reload(); });
            y -= 170f;
            Button a = NewButton(sheetRt, "Dev+1000", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.12f), out RectTransform aRt);
            Place(aRt, new Vector2(0.5f, 1f), new Vector2(-190f, y), new Vector2(340f, 110f), new Vector2(0.5f, 0.5f));
            var al = NewText(aRt, "L", bodyFont, 28f, Color.white, TextAlignmentOptions.Center); Stretch(al.rectTransform); al.text = "DEV  +1000";
            a.onClick.AddListener(() => SaveSystem.AddCoins(1000));
            Button r = NewButton(sheetRt, "ReplayUnlock", MenuIcons.Pill, new Color(good.r, good.g, good.b, 0.25f), out RectTransform rRt);
            Place(rRt, new Vector2(0.5f, 1f), new Vector2(190f, y), new Vector2(340f, 110f), new Vector2(0.5f, 0.5f));
            var rl = NewText(rRt, "L", bodyFont, 28f, Color.white, TextAlignmentOptions.Center); Stretch(rl.rectTransform); rl.text = "REPLAY UNLOCK";
            r.onClick.AddListener(DebugReplayUnlock);
        }
        BuildResetConfirm();
        settingsRt.gameObject.SetActive(false);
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
        ok.onClick.AddListener(() => { MenuFeedback.Medium(); GameAudio.Play(Sfx.UiTap); SaveSystem.ResetGame(); Reload(); });
        resetSheet.gameObject.SetActive(false);
    }

    void ShowSettings(bool show)
    {
        if (show && (busy || going)) return;
        MenuFeedback.Selection();
        GameAudio.Play(show ? Sfx.UiTap : Sfx.UiBack);
        settingsRt.gameObject.SetActive(show);
        settingsRt.SetAsLastSibling();
        if (!show) resetSheet.gameObject.SetActive(false);
    }

    void ShowResetConfirm(bool show)
    {
        MenuFeedback.Selection();
        GameAudio.Play(show ? Sfx.UiTap : Sfx.UiBack);
        resetSheet.gameObject.SetActive(show);
        resetSheet.SetAsLastSibling();
    }

    void Reload() => SceneManager.LoadScene(gameObject.scene.name);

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
            n.targetSize = n.state == State.Current ? currentNodeSize : nodeSize;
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
                n.ring.color = new Color(1f, 1f, 1f, 0.35f);
                n.tint.color = new Color(0.02f, 0.03f, 0.08f, 0.42f);
                n.tag.color = new Color(0.1f, 0.12f, 0.22f, 1f); n.number.color = Color.white;
                n.title.text = name;
                n.title.color = new Color(1f, 1f, 1f, 0.88f);
                n.sub.color = new Color(1f, 1f, 1f, 0.7f);
                SetNextSub(n);
                break;
            case State.Soon:
                n.ring.color = new Color(1f, 1f, 1f, 0.22f);
                n.tint.color = new Color(0.02f, 0.03f, 0.08f, 0.55f);
                n.tag.color = new Color(0.1f, 0.12f, 0.22f, 1f); n.number.color = new Color(1f, 1f, 1f, 0.8f);
                n.title.text = name;
                n.title.color = new Color(1f, 1f, 1f, 0.7f);
                n.sub.text = "LOCKED";
                n.sub.color = new Color(1f, 1f, 1f, 0.5f);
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
        bool goals = n.state == State.Cleared || n.state == State.Open || n.state == State.Current;
        for (int s = 0; s < n.stars.Length; s++)
        {
            n.stars[s].gameObject.SetActive(goals);
            n.stars[s].color = s < n.starsShown ? good : new Color(1f, 1f, 1f, 0.32f);
        }
        n.reward.gameObject.SetActive(n.state == State.Next && SaveSystem.LevelUnlockReward > 0);
        // a level without a baked world (no menu slice yet) shows its colours instead
        n.disc.color = n.state == State.Locked ? Color.Lerp(n.ground, Color.black, 0.55f)
                     : n.hasView || n.still != null ? Color.Lerp(n.ground, Color.black, 0.3f) : Color.Lerp(n.ground, n.accent, 0.45f);
    }

    void SetNextSub(Node n)
    {
        int pct = Mathf.FloorToInt(shownProgress * 100f);
        if (pct <= 0) n.sub.text = "LOCKED";
        else if (shownProgress >= 0.75f) n.sub.SetText("{0}%  ·  ALMOST THERE", pct);
        else n.sub.SetText("{0}% THERE", pct);
    }

    void RefreshStarTotal()
    {
        if (starTotalText == null) return;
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
                Vector2 c = at + new Vector2(side * 50f, FlagPole - 22f);
                float d = float.MaxValue;
                for (int k = Mathf.Max(0, shownFrontier - 2); k <= Mathf.Min(count - 1, shownFrontier); k++)
                    d = Mathf.Min(d, Vector2.Distance(c, nodes[k].pos));
                return d;
            }
            bool flip = at.x > W - margin - 150f || (at.x > margin + 150f && Clear(-1f) > Clear(1f));
            flagCloth.pivot = new Vector2(flip ? 1f : 0f, 1f);
            flagCloth.anchoredPosition = new Vector2(flip ? -2f : 2f, FlagPole);
            flagText.SetText("{0}%", Mathf.FloorToInt(shownProgress * 100f));
        }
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
        RefreshDock();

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

        // new levels since the last visit: walk to each one
        for (int lv = from; lv < frontier; lv++) yield return WalkAndUnlock(lv);

        // new progress on the current level: light the new dots
        float pNow = ProgressAt(frontier, furthest);
        if (pNow > shownProgress + 0.001f) yield return GrowProgress(pNow);

        // stars won since the last visit (endless runs): each pops in, one by one
        yield return PopNewStars();

        JourneyProgress.SeenHighest = frontier;
        JourneyProgress.SeenFurthest = Mathf.Max(furthest, JourneyProgress.SeenFurthest);
        SaveSystem.ClearNewlyUnlocked();
        RefreshDock();
        busy = false;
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

    IEnumerator WalkAndUnlock(int lv)
    {
        Node a = NodeOf(lv), b = NodeOf(lv + 1);
        if (a == null || b == null) yield break;
        yield return ScrollTo((a.pos.y + b.pos.y) * 0.5f, 0.45f, 0.4f);

        // the pin walks the rest of the dots, lighting each as it passes
        int N = dotsPerLevel;
        int lit = Mathf.FloorToInt(shownProgress * N + 0.001f);
        pinFollowsNode = false;
        for (int k = lit; k < N; k++)
        {
            Vector2 to = dotPos[(lv - 1) * N + k] + new Vector2(0f, 10f);
            shownProgress = (k + 1f) / N;
            yield return Hop(to, Mathf.Max(0.04f, dotStepSeconds), 18f);
            RebuildPath();
            if (b.arc != null) b.arcShown = shownProgress;
            GameAudio.Play(Sfx.Tick, 0.32f, 1f + 0.045f * k);
        }

        // onto the new level: the lock shakes, then shatters
        yield return Hop(PinSpot(b) + new Vector2(0f, 40f), 0.18f, 60f);
        b.shake = 0.35f;
        MenuFeedback.Light();
        yield return Wait(0.32f);
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Unlock);
        Vector3 lockPos = b.lockImg.rectTransform.position;
        // the banner first, so the shards and the reward fly in front of it
        ShowBanner("LEVEL " + b.index + " UNLOCKED", b.profile != null ? b.profile.displayName.ToUpperInvariant() : "", b.accent, 2.1f);
        StartCoroutine(Shatter(lockPos, b.accent));
        StartCoroutine(CoinsFly(lockPos, SaveSystem.LevelUnlockReward));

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
        for (float t = 0f; t < revealSeconds; t += Time.unscaledDeltaTime)
        {
            SetFog(Mathf.Lerp(f0, lv + 1, EaseInOut(t / revealSeconds)));
            yield return null;
        }
        SetFog(lv + 1);
        yield return Wait(0.25f);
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
        if (gained > 0) ShowToast(to >= 0.75f ? "ALMOST THERE!" : "+" + gained + (gained == 1 ? " STEP" : " STEPS") + " CLOSER", 2.2f);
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
        if (n.state == State.Next) ShowToast(shownProgress > 0f ? "FINISH LEVEL " + frontier + " TO OPEN IT" : "PLAY LEVEL " + frontier + " TO OPEN IT", 1.6f);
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
        cardTint.color = new Color(0.02f, 0.03f, 0.08f, n.state == State.Next ? 0.45f : 0f);
        cardLock.gameObject.SetActive(n.state == State.Next);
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
                cardInfo.text = "You have been through this world. " + StarGoal(n, eb);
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
                else cardInfo.text = "The last world. How far can you go? " + StarGoal(n, eb);
                break;
            case State.Next:
                Chip("LOCKED", new Color(0.1f, 0.12f, 0.22f, 1f), Color.white);
                cardInfo.text = "Clear <b>Level " + frontier + "</b> to open this world"
                              + (SaveSystem.LevelUnlockReward > 0 ? " and win <b>+" + ChUI.N(SaveSystem.LevelUnlockReward) + "</b> coins." : ".")
                              + (shownProgress >= 0.75f ? " Almost there!" : "");
                bar = true; pct = shownProgress;
                break;
            default:
                Chip("UNCHARTED", new Color(0.1f, 0.12f, 0.22f, 1f), new Color(1f, 1f, 1f, 0.8f));
                int steps = n.index - frontier;
                cardInfo.text = steps == 2 ? "Beyond the next world. Keep going to chart it." : steps + " worlds away. Nobody knows what is out there.";
                break;
        }
        bool goals = open;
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
            cardBarFill.sizeDelta = new Vector2(Mathf.Max(26f, cardBar.rect.width * pct), 0f);
            cardPct.SetText("{0}%", Mathf.FloorToInt(pct * 100f));
        }

        cardEndlessRt.gameObject.SetActive(open);
        cardPlayRt.sizeDelta = new Vector2(open ? 600f : W - 36f - 72f, 140f);
        if (open)
        {
            cardPlayLabel.text = n.state == State.Current ? "PLAY" : "PLAY AGAIN";
            cardPlaySub.SetText("LEVEL {0}", n.index);
            cardEndlessLabel.text = eb > 0 ? "BEST " + eb : "ENDLESS";
        }
        else
        {
            cardPlayLabel.text = "PLAY LEVEL " + frontier;
            cardPlaySub.text = "GET CLOSER";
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

    // The replay goal in words: what the next star asks for (stars come from the level's endless best).
    string StarGoal(Node n, int endlessBest)
    {
        int next = JourneyStars.NextThreshold(checkpoints, n.index, endlessBest);
        if (next == 0) return "All three stars won (endless best <b>" + endlessBest + "</b>).";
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
        for (float t = 0f; t < 0.1f; t += Time.unscaledDeltaTime)
        {
            flashImg.color = new Color(1f, 0.95f, 0.82f, Smooth(t / 0.1f));
            if (n != null) rig.Request(n.index, 1, true);
            yield return null;
        }
        flashImg.color = new Color(1f, 0.95f, 0.82f, 1f);
        while (op != null && op.progress < 0.9f) yield return null;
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

        float c = mapContent.anchoredPosition.y, viewH = mapView.rect.height;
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
        if (fogMat != null)
        {
            fogBurst = Mathf.MoveTowards(fogBurst, 0f, dt * 0.7f);
            fogMat.SetFloat("_Burst", fogBurst);
        }

        // PLAY breathes while nothing else moves (an invitation, not a nag)
        float breathe = busy || going ? 0f : 0.022f * (0.5f + 0.5f * Mathf.Sin(now * 2.6f));
        playRoot.localScale = new Vector3(1f + breathe, 1f + breathe, 1f);

        bool hot = ChallengeSystem.UnseenCount > 0;
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3.2f);
        chalGlow.color = new Color(1f, 0.8f, 0.3f, hot ? 0.25f + 0.3f * pulse : 0f);
        if (Time.frameCount % 30 == 0) RefreshChallenges();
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

        bool current = n.state == State.Current;
        Color ha = n.accent;
        float haloA = current ? 0.32f + 0.14f * Mathf.Sin(now * 2.4f) : n.state == State.Next ? 0.12f : n.state == State.Locked ? 0f : 0.1f;
        ha.a = Mathf.Max(haloA, n.flash * 0.8f);
        n.halo.color = ha;
        Color dc = n.dash.color;
        dc.a = Mathf.MoveTowards(dc.a, current ? 0.95f : 0f, dt * 3f);
        n.dash.color = dc;
        if (dc.a > 0.001f) n.dash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -now * 24f);
        if (n.state == State.Next)
        {
            n.arcShown = Mathf.MoveTowards(n.arcShown, shownProgress, dt * 1.2f);
            n.arc.fillAmount = n.arcShown;
        }
        if (n.lockImg.gameObject.activeSelf) n.lockImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, n.shake > 0f ? Mathf.Sin(n.shake * 55f) * 18f : 0f);
        // the reward ahead bobs (it is the next thing to get); a new star pops
        if (n.reward.gameObject.activeSelf)
        {
            float bob = Mathf.Sin(now * 2.6f + n.index) * 5f;
            n.reward.anchoredPosition = new Vector2(0f, nodeSize * 0.5f + 34f + bob);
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
        float cw = 12f + 52f + 10f + coinCount.preferredWidth + 24f;
        coinPillRt.sizeDelta = new Vector2(cw, 76f);
        float right = -margin - 2f * (92f + 14f);   // left of the "?" and the gear
        gemPillRt.anchoredPosition = new Vector2(right, gemPillRt.anchoredPosition.y);
        coinPillRt.anchoredPosition = new Vector2(right - gw - 12f, coinPillRt.anchoredPosition.y);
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
        if (Suspended || ChallengesPopup.IsOpen || going) return;   // the shop and the popup handle their own back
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

    // The level reward (already in the wallet): "+10,000" rises from the lock and coins stream into the coin pill.
    IEnumerator CoinsFly(Vector3 from, int amount)
    {
        var label = NewText(overlayRt, "Reward", titleFont, 66f, good, TextAlignmentOptions.Center);
        label.rectTransform.sizeDelta = new Vector2(700f, 90f);
        label.rectTransform.position = from;
        label.text = "+" + ChUI.N(amount);
        Shadow(label);
        Vector2 l0 = label.rectTransform.anchoredPosition;
        const int N = 14;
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
        const float Life = 0.7f, Stagger = 0.05f, Total = 1.7f;
        int landed = 0;
        for (float t = 0f; t < Total; t += Time.unscaledDeltaTime)
        {
            float pop = t < 0.25f ? Mathf.LerpUnclamped(0.4f, 1.15f, Smooth(t / 0.25f)) : Mathf.Lerp(1.15f, 1f, Smooth((t - 0.25f) / 0.2f));
            label.rectTransform.localScale = new Vector3(pop, pop, 1f);
            label.rectTransform.anchoredPosition = l0 + new Vector2(0f, 60f + 100f * Smooth(t / Total));
            label.alpha = 1f - Smooth((t - 1.15f) / 0.5f);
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
