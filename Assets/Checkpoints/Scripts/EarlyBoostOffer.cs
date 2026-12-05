using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// RUN-START OFFERS - coin and diamond sinks at the start of a run. Added by CheckpointRunController, so they are in every
/// game scene and work from any level (checkpoint) and in endless. Two small optional buttons at the top of the screen:
///
///   BOOST      Price coins. 1 fresh run in 4 (boostChance). The power autopilot (RunnerPowerFX.BeginEarlyBoost) drives
///              the next levelLegs legs (endlessLegs in endless) at speedMultiplier, easing back to normal over the last
///              slowLegs, flickering and counting down over the last one ("GET READY 3-2-1"), then hands control back on
///              a safe leg ("YOUR TURN!"). Legs laid while it drives stay plain; twist legs inside it do not twist; the
///              track is revealed further ahead while it is at speed.
///   2x COINS   DoublerPrice BANKED diamonds (SaveSystem.Diamonds). 1 fresh run in 5 (doublerChance), rolled on its own.
///              When the run ends (after any revive offer is settled) the run's coins are doubled with a count-up
///              animation and banked; after a revive, the coins of the rest of the run are doubled at the next death.
///
///   when       only on a FRESH run (a level picked in the menu, or a restart after game over) - never after a revive,
///              never during the tutorial, only once level 2 is unlocked and the wallet can pay. Both come up together
///              on the first leg with room and go away a few cubes before that leg's corner (closeCubesBeforeCorner).
/// A tap on a button never reaches the runner (CubeRailRunner.touchBlocker, chained with the pause button's).
/// </summary>
[DefaultExecutionOrder(900)]
public class EarlyBoostOffer : MonoBehaviour
{
    public const int Price = 3500;
    public const int DoublerPrice = 50;

    [Tooltip("Chance a fresh run gets the BOOST offer.")]
    [Range(0f, 1f)] public float offerChance = 0.25f;
    [Tooltip("Chance a fresh run gets the 2x COINS offer (rolled on its own).")]
    [Range(0f, 1f)] public float doublerChance = 0.2f;
    [Tooltip("Levels (checkpoints) unlocked before the offers can appear (2 = once level 2 is unlocked).")]
    public int minUnlockedLevel = 2;
    [Tooltip("Legs the boost drives on a level run.")]
    public int levelLegs = 12;
    [Tooltip("Legs the boost drives in endless.")]
    public int endlessLegs = 15;
    [Tooltip("The speed eases back to normal over this many of the last legs.")]
    public int slowLegs = 2;
    [Tooltip("Boost speed, times the normal speed (the zig-zag fast mode is 1.4x, a power diamond 1.45x).")]
    [Range(1f, 3f)] public float speedMultiplier = 2.1f;
    [Tooltip("Camera pull-back at full boost speed.")]
    [Range(1f, 1.5f)] public float cameraZoom = 1.2f;
    [Tooltip("The offers go away when the runner is this many cubes from the end of its leg.")]
    public int closeCubesBeforeCorner = 4;
    [Tooltip("The offers only open on a leg with at least this many cubes left.")]
    public int minCubesToOpen = 9;
    [Tooltip("Colour of the boost aura, trail and runway lights.")]
    [ColorUsage(true, true)] public Color boostColor = new Color(1f, 0.6f, 0.16f, 1f);

    /// <summary>Tests: the next fresh run gets both offers whatever the dice say (wallet and unlock still checked unless DebugFree).</summary>
    public static bool DebugForceNext;
    /// <summary>Tests: the offers ignore the wallets and the unlock and cost nothing.</summary>
    public static bool DebugFree;
    /// <summary>Tests: buy the boost by itself half a second after the offer comes up.</summary>
    public static bool DebugAutoAccept;
    /// <summary>Tests: buy the doubler by itself half a second after the offer comes up.</summary>
    public static bool DebugAutoDoubler;
    /// <summary>Tests: when set, screenshots of the count-down, the hand-over and the doubler payout are written into this folder.</summary>
    public static string DebugShotDir;

    enum State { Idle, Waiting, Offer }
    State state;
    float stateT;

    DynamicPathGenerator gen;
    CubeRailRunner runner;
    RunnerPowerFX powerFx;
    CheckpointRunController ctl;
    Hud36 hud36;
    CoinCounterUI coinUI;
    CoinCollector collector;
    CloseCallDiamondUI diamondUI;
    Revive312 revive;
    PathDepthShading shading;
    int savedLegsAhead = -1;
    float savedReveal, savedHide;

    bool wasRunning, cameFromOver, boosting, wantBoost, wantDoubler;
    int waitFrom, offerSerial, legsThisBoost;
    float openDist = 1f, timerLeft = 1f;

    // doubler
    bool doublerOn, paidThisDeath;
    int doubledUpTo;
    float overSince = -1f;

    /// <summary>True while an offer is on screen and can be tapped.</summary>
    public bool Offering => state == State.Offer;
    /// <summary>True while a bought boost drives the runner.</summary>
    public bool Boosting => boosting && powerFx != null && powerFx.Active && powerFx.EarlyBoost;
    /// <summary>True while this run's coins will be doubled at its end.</summary>
    public bool DoublerOn => doublerOn;
    /// <summary>The doubler still has to pay this death, or its payout card is playing (CharacterBonus waits for it).</summary>
    public bool DoublerBusy => (doublerOn && runner != null && runner.IsGameOver && !paidThisDeath) || payT >= 0f;
    /// <summary>For tests: offers shown / boosts and doublers bought / coins paid by the doubler, since the scene loaded.</summary>
    public int OffersShown { get; private set; }
    public int BoostsBought { get; private set; }
    public int DoublersBought { get; private set; }
    public int DoublerCoinsPaid { get; private set; }

    System.Func<Vector2, bool> myBlocker, prevBlocker;

    void Start()
    {
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner = gen != null && gen.player != null ? gen.player : FindFirstObjectByType<CubeRailRunner>();
        ctl = GetComponent<CheckpointRunController>();
        if (gen == null || runner == null) { enabled = false; return; }
        hud36 = FindFirstObjectByType<Hud36>();
        coinUI = runner.GetComponent<CoinCounterUI>();
        collector = runner.GetComponent<CoinCollector>();
        Build();
    }

    void OnDestroy()
    {
        if (runner != null && runner.touchBlocker == myBlocker) runner.touchBlocker = prevBlocker;
        if (shading != null && savedLegsAhead >= 0) { shading.visibleLegsAhead = savedLegsAhead; shading.revealCubesPerSecond = savedReveal; shading.hideCubesPerSecond = savedHide; }
        if (powerFx != null) powerFx.Ended -= OnBoostEnded;
        foreach (Object o in owned) if (o != null) Destroy(o);
        if (canvas != null) Destroy(canvas.gameObject);
    }

    // ------------------------------------------------------------------ flow

    void Update()
    {
        HookBlocker();

        // A FRESH run: Playing straight out of waiting-to-start or a rebuild. Out of a game over = a revive: no offer.
        bool running = runner.IsRunning;
        if (runner.IsGameOver) cameFromOver = true;
        else if (runner.IsRebuilding || runner.IsWaitingToStart) cameFromOver = false;
        if (running && !wasRunning && !cameFromOver) OnFreshRun();
        wasRunning = running;

        if (runner.IsGameOver || runner.IsRebuilding)
        {
            if (state == State.Offer) CloseOffer();
            else if (state == State.Waiting) SetState(State.Idle);
            boosting = false;
            bannerT = yourTurnT = -1f;
            if (bannerText != null) { bannerText.gameObject.SetActive(false); bannerDigit.gameObject.SetActive(false); }
        }

        float dt = Time.unscaledDeltaTime;
        stateT += dt;
        if (state == State.Waiting) TickWaiting();
        else if (state == State.Offer) TickOffer();
        if (boostCard != null) { AnimateCard(boostCard, dt); AnimateCard(doubleCard, dt); }
        TickDoubler(dt);
        TickShading();
        TickBoostHud(dt);
        TickSpeedLines(dt);
        TickBursts(dt);
    }

    void OnFreshRun()
    {
        if (state != State.Idle) CloseOffer();
        doublerOn = false;
        doubledUpTo = 0;
        paidThisDeath = false;
        if (TutorialManager.Running) return;
        bool force = DebugForceNext;
        DebugForceNext = false;
        SaveSystem.EnsureLoaded();
        bool unlocked = DebugFree || SaveSystem.RealHighestCheckpoint >= minUnlockedLevel;
        if (!unlocked) return;
        wantBoost = PowerFx() != null && !powerFx.Active && (DebugFree || SaveSystem.Coins >= Price) && (force || Random.value < offerChance);
        wantDoubler = (DebugFree || SaveSystem.Diamonds >= DoublerPrice) && (force || Random.value < doublerChance);
        if (!wantBoost && !wantDoubler) return;
        waitFrom = gen.PlayerSerial;
        SetState(State.Waiting);
    }

    RunnerPowerFX PowerFx()
    {
        if (powerFx != null) return powerFx;
        powerFx = runner.GetComponent<RunnerPowerFX>();
        if (powerFx == null) powerFx = runner.gameObject.AddComponent<RunnerPowerFX>();
        if (powerFx.gen == null) powerFx.gen = gen;
        powerFx.Ended += OnBoostEnded;
        return powerFx;
    }

    // Waits for a leg with room (a checkpoint start's door cinematic plays first), gives up after 3 legs.
    void TickWaiting()
    {
        if (!runner.IsRunning) return;
        if (gen.PlayerSerial > waitFrom + 2) { SetState(State.Idle); return; }
        if (runner.inputSuspended || (ctl != null && ctl.InCheckpointEntrance)) return;
        if (powerFx != null && powerFx.Active) wantBoost = false;
        if (!wantBoost && !wantDoubler) { SetState(State.Idle); return; }
        float left = CubesLeft(out DynamicPathGenerator.Segment seg);
        if (seg == null || left < minCubesToOpen) return;
        offerSerial = seg.serial;
        openDist = Mathf.Max(1f, left - closeCubesBeforeCorner);
        OffersShown++;
        SetState(State.Offer);
        // side by side when both are up, centred when one is
        float x = wantBoost && wantDoubler ? 190f : 0f;
        if (wantBoost) ShowCard(boostCard, -x, (EndlessRun.Active ? endlessLegs : levelLegs) + " LEGS AUTO-RUN");
        if (wantDoubler) ShowCard(doubleCard, x, "DOUBLE AT THE END");
    }

    /// <summary>Cubes from the runner to the end (corner) of the leg it is on.</summary>
    float CubesLeft(out DynamicPathGenerator.Segment seg)
    {
        seg = gen.PlayerSegment;
        if (seg == null) return 0f;
        float d = Vector3.Dot(seg.endPosition - runner.transform.position, seg.direction.normalized);
        return Mathf.Max(0f, d / Mathf.Max(0.01f, gen.cubeSize));
    }

    void TickOffer()
    {
        float left = CubesLeft(out DynamicPathGenerator.Segment seg);
        bool gone = !runner.IsRunning || seg == null || seg.serial != offerSerial || left <= closeCubesBeforeCorner;
        timerLeft = gone ? 0f : Mathf.Clamp01((left - closeCubesBeforeCorner) / openDist);
        if (gone || (!boostCard.Live && !doubleCard.Live)) { CloseOffer(); return; }
        if (!string.IsNullOrEmpty(DebugShotDir) && stateT >= 0.45f && stateT - Time.unscaledDeltaTime < 0.45f)
            ScreenCapture.CaptureScreenshot(DebugShotDir + "/offers.png");
        if (runner.pauseInput) return;

        bool tapped = false;
        Vector2 pos = default;
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.phase == TouchPhase.Began) { tapped = true; pos = t.position; break; }
        }
        if (!tapped && Input.touchCount == 0 && Input.GetMouseButtonDown(0)) { tapped = true; pos = Input.mousePosition; }
        if (Input.GetKeyDown(KeyCode.B) || (DebugAutoAccept && stateT > 0.5f)) Accept();
        if (Input.GetKeyDown(KeyCode.N) || (DebugAutoDoubler && stateT > 0.5f)) AcceptDoubler();
        if (!tapped) return;
        if (Hits(boostCard, pos)) Accept();
        else if (Hits(doubleCard, pos)) AcceptDoubler();
    }

    void CloseOffer()
    {
        if (boostCard != null)
        {
            if (boostCard.Live) SetPhase(boostCard, Phase.Out);
            if (doubleCard.Live) SetPhase(doubleCard, Phase.Out);
        }
        SetState(State.Idle);
    }

    /// <summary>Buys the boost now (the button; tests call it too). False when it cannot be bought.</summary>
    public bool Accept()
    {
        if (state != State.Offer || !boostCard.Live || PowerFx() == null || powerFx.Active || !runner.IsRunning) return false;
        if (!DebugFree)
        {
            if (!SaveSystem.TrySpend(Price)) { SetPhase(boostCard, Phase.Out); return false; }
            SaveSystem.Flush();
        }
        legsThisBoost = EndlessRun.Active ? endlessLegs : levelLegs;
        if (!powerFx.BeginEarlyBoost(legsThisBoost, speedMultiplier, slowLegs, boostColor, cameraZoom))
        {
            if (!DebugFree) { SaveSystem.AddCoins(Price); SaveSystem.Flush(); }   // could not start: money back
            SetPhase(boostCard, Phase.Out);
            return false;
        }
        BoostsBought++;
        boosting = true;
        Debug.Log($"[EarlyBoost] bought for {Price} coins: {legsThisBoost} legs at {speedMultiplier}x from leg {gen.PlayerSerial} (wallet now {SaveSystem.Coins})");
        SetPhase(boostCard, Phase.Taken);
        Haptics.MediumImpact();
        MenuFeedback.Light();
        GameAudio.Play(Sfx.PowerUp);
        Slam("BOOST!", new Color(1f, 0.85f, 0.7f), new Color32(200, 70, 0, 255));
        edgeT = 0f; edgeColor = Deep;
        Burst(boostCard, CoinSprite(), "-" + Price.ToString("N0", CultureInfo.InvariantCulture), Gold);
        return true;
    }

    /// <summary>Buys the coin doubler now (the button; tests call it too). False when it cannot be bought.</summary>
    public bool AcceptDoubler()
    {
        if (state != State.Offer || !doubleCard.Live || doublerOn) return false;
        if (!DebugFree)
        {
            if (!SaveSystem.TrySpendDiamonds(DoublerPrice)) { SetPhase(doubleCard, Phase.Out); return false; }
            SaveSystem.Flush();
        }
        doublerOn = true;
        doubledUpTo = collector != null ? collector.currentScore : 0;   // coins from here on are doubled
        DoublersBought++;
        Debug.Log($"[CoinDoubler] bought for {DoublerPrice} diamonds (wallet now {SaveSystem.Diamonds})");
        SetPhase(doubleCard, Phase.Taken);
        Haptics.MediumImpact();
        MenuFeedback.Light();
        GameAudio.Play(Sfx.Buy);
        if (bigT < 0f) Slam("COINS x2!", new Color(1f, 0.92f, 1f), new Color32(110, 30, 170, 255));
        edgeT = 0f; edgeColor = new Color(0.75f, 0.35f, 1f);
        Burst(doubleCard, GemSprite(), "-" + DoublerPrice, new Color(0.85f, 0.7f, 1f));
        badgeT = 0f;
        return true;
    }

    void OnBoostEnded(bool handOver)
    {
        if (!boosting) return;
        boosting = false;
        if (handOver && runner != null && !runner.IsGameOver) ShowYourTurn();
        else bannerT = -1f;
    }

    void SetState(State s) { state = s; stateT = 0f; }

    Sprite CoinSprite() => coinUI != null && coinUI.CoinSprite != null ? coinUI.CoinSprite : spSoft;
    Sprite GemSprite()
    {
        if (diamondUI == null) diamondUI = FindFirstObjectByType<CloseCallDiamondUI>();
        return diamondUI != null && diamondUI.GemSprite != null ? diamondUI.GemSprite : spStar;
    }

    // ------------------------------------------------------------------ touch: the buttons eat their own taps

    void HookBlocker()
    {
        if (myBlocker == null) myBlocker = Blocks;
        if (runner.touchBlocker != myBlocker)
        {
            prevBlocker = runner.touchBlocker;
            runner.touchBlocker = myBlocker;
        }
    }

    bool Blocks(Vector2 p) => (state == State.Offer && (Hits(boostCard, p) || Hits(doubleCard, p))) || (prevBlocker != null && prevBlocker(p));

    static bool Hits(Card c, Vector2 screen) => c != null && c.Live && c.hit.gameObject.activeInHierarchy &&
                                                RectTransformUtility.RectangleContainsScreenPoint(c.hit, screen, null);

    // ------------------------------------------------------------------ coin doubler: pays at the end of the run

    void TickDoubler(float dt)
    {
        // badge by the coin counter while it is on
        bool showBadge = doublerOn && runner.IsRunning && doubleCard.phase != Phase.Taken;
        if (badge.gameObject.activeSelf != showBadge) badge.gameObject.SetActive(showBadge);
        if (showBadge)
        {
            if (badgeT >= 0f) badgeT += dt;
            float pop = badgeT >= 0f ? BackOut(Mathf.Clamp01(badgeT / 0.35f)) : 1f;
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
            badge.localScale = Vector3.one * (Mathf.LerpUnclamped(0.3f, 1f, pop) * (1f + 0.05f * beat));
            badge.anchoredPosition = BadgePos();
        }

        if (!runner.IsGameOver) { overSince = -1f; paidThisDeath = false; }
        else if (overSince < 0f) overSince = Time.unscaledTime;

        // At the end: after the death has played and any revive offer is settled (a revive keeps the run going).
        if (doublerOn && runner.IsGameOver && !paidThisDeath && Time.unscaledTime - overSince > 0.9f)
        {
            if (revive == null) revive = gen.GetComponent<Revive312>();
            if (revive == null || !revive.Offering) { paidThisDeath = true; PayDouble(); }
        }

        if (payT >= 0f) TickPayout(dt);
    }

    readonly Vector3[] corners = new Vector3[4];

    CloseCallDiamondUI gemUI;

    Vector2 BadgePos()
    {
        // 12-05: beside the diamond pill (second row) when it shows - beside the coin pill a 4-digit coin count pushed
        // the badge into the score pill in the middle; the diamond row has nothing to its left
        if (gemUI == null && runner != null) gemUI = runner.GetComponent<CloseCallDiamondUI>();
        RectTransform beside = gemUI != null && gemUI.Showing ? gemUI.Pill : coinUI != null ? coinUI.Pill : null;
        if (beside != null)
        {
            // just left of the pill, centred on its height (whatever its pivot)
            beside.GetWorldCorners(corners);
            Vector3 leftMid = (corners[0] + corners[1]) * 0.5f;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, leftMid);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 local))
                return local + new Vector2(-64f, 0f);
        }
        Vector2 half = root.rect.size * 0.5f;
        return new Vector2(half.x - 330f, half.y - 110f);
    }

    void PayDouble()
    {
        if (collector == null) collector = runner.GetComponent<CoinCollector>();
        if (collector == null) return;
        int extra = collector.currentScore - doubledUpTo;
        if (extra <= 0) return;
        payFrom = collector.currentScore;
        collector.currentScore += extra;            // the run's coins, doubled ...
        doubledUpTo = collector.currentScore;
        if (ctl != null) ctl.BankCoins();          // ... and the extra banked straight away
        else SaveSystem.AddCoins(extra);
        SaveSystem.Flush();
        DoublerCoinsPaid += extra;
        payTo = collector.currentScore;
        payCoin.GetComponent<Image>().sprite = CoinSprite();
        payT = 0f;
        payShot = false;
        Haptics.MediumImpact();
        Debug.Log($"[CoinDoubler] paid {extra} extra coins ({payFrom} -> {payTo}); wallet now {SaveSystem.Coins}");
    }

    void TickPayout(float dt)
    {
        payT += dt;
        payRoot.gameObject.SetActive(true);
        // in (0.3) - count up (0.3..1.2) - x2 stamp (1.2) - hold - out (2.2..2.5)
        float inK = BackOut(Mathf.Clamp01(payT / 0.3f));
        float outK = Mathf.Clamp01((payT - 2.2f) / 0.3f);
        payGroup.alpha = Mathf.Clamp01(payT / 0.15f) * (1f - outK);
        payRoot.localScale = Vector3.one * (Mathf.LerpUnclamped(0.4f, 1f, inK) * (1f - 0.3f * outK));
        payRoot.anchoredPosition = new Vector2(0f, 420f + 140f * outK * outK);
        float cnt = Mathf.Clamp01((payT - 0.3f) / 0.9f);
        cnt = 1f - (1f - cnt) * (1f - cnt);
        int shown = Mathf.RoundToInt(Mathf.Lerp(payFrom, payTo, cnt));
        payCount.text = shown.ToString("N0", CultureInfo.InvariantCulture);
        payCoin.localScale = Vector3.one * (1f + 0.15f * Mathf.Abs(Mathf.Sin(payT * 18f)) * (cnt < 1f ? 1f : 0f));
        float st = payT - 1.2f;
        payStamp.gameObject.SetActive(st >= 0f);
        if (st >= 0f)
        {
            float sk = Mathf.Clamp01(st / 0.22f);
            payStamp.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.6f, 1f, sk * sk);
            payStamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-30f, -12f, sk));
            payStamp.alpha = sk;
            if (st - dt < 0f)
            {
                Haptics.MediumImpact();
                GameAudio.Play(Sfx.Buy);   // the x2 stamp lands: coins doubled
                for (int i = 0; i < 14; i++)
                {
                    float ang = i / 14f * Mathf.PI * 2f;
                    SpawnBit(payRoot.anchoredPosition, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(500f, 900f),
                             CoinSprite(), Color.white, Random.Range(34f, 52f), Random.Range(0.5f, 0.75f));
                }
            }
            if (!payShot && st > 0.3f && !string.IsNullOrEmpty(DebugShotDir)) { payShot = true; ScreenCapture.CaptureScreenshot(DebugShotDir + "/doubler.png"); }
        }
        float glow = 0.5f + 0.5f * Mathf.Sin(payT * 8f);
        payRays.localRotation = Quaternion.Euler(0f, 0f, -payT * 40f);
        payRaysImg.color = new Color(0.85f, 0.6f, 1f, (0.25f + 0.2f * glow) * (1f - outK));
        if (payT >= 2.5f) { payT = -1f; payRoot.gameObject.SetActive(false); }
    }

    // ------------------------------------------------------------------ UI

    const float OfferY = -330f;     // below the top HUD (score / coins), out of the way of the track
    const float OfferScale = 0.55f; // compact, optional buttons - not a full popup

    static readonly Color Gold = new Color(1f, 0.84f, 0.25f);
    static readonly Color Deep = new Color(1f, 0.42f, 0.06f);

    enum Phase { Hidden, Live, Out, Taken }

    class Card
    {
        public RectTransform root, rays, halo, flashRing, glint, priceTag, timerFill, iconDisc, hit;
        public CanvasGroup group;
        public Image body, lip, haloImg, raysImg, flashImg, glintImg, timerImg, priceIcon;
        public RectTransform[] chevrons;
        public Image[] chevronImgs;
        public TextMeshProUGUI title, iconText;
        public TextMeshProUGUI sub;
        public RectTransform[] stars = new RectTransform[4];
        public Color bright, deep, lipColor, halo1, halo2, ray;
        public Phase phase;
        public float t, x;
        public bool Live => phase == Phase.Live;
    }

    Canvas canvas;
    RectTransform root, badge, payRoot, payRays, payCoin;
    Card boostCard, doubleCard;
    Image edgeImg, payRaysImg;
    CanvasGroup payGroup;
    TextMeshProUGUI bigText, minusText, bannerText, bannerDigit, payCount, payStamp;
    Sprite spPill, spSoft, spRing, spRays, spChevron, spStar, spLine;
    TMP_FontAsset fontBig, fontSmall;
    readonly List<Object> owned = new List<Object>();

    class Bit { public RectTransform rt; public Image img; public Vector2 v; public float t, life, spin; }
    readonly List<Bit> bits = new List<Bit>();
    readonly List<Image> pool = new List<Image>();
    float bigT = -1f, minusT = -1f, edgeT = -1f, bannerT = -1f, yourTurnT = -1f, badgeT = -1f, payT = -1f;
    int payFrom, payTo;
    bool payShot;
    Vector2 minusFrom;
    Color edgeColor = Deep;
    int lastDigit = -1;
    float digitPop;
    const int LineCount = 30;
    readonly RectTransform[] lines = new RectTransform[LineCount];
    readonly Image[] lineImgs = new Image[LineCount];
    float lineReroll, lineAmount;

    void Build()
    {
        MakeSprites();

        var go = new GameObject("RunStartOffersCanvas");
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 130;   // over the HUD (100) and the power HUD (60), under the revive (140)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        root = go.GetComponent<RectTransform>();

        fontBig = hud36 != null && hud36.scoreFont != null ? hud36.scoreFont : null;
        fontSmall = hud36 != null && hud36.labelFont != null ? hud36.labelFont : fontBig;

        // speed lines (behind everything)
        for (int i = 0; i < LineCount; i++)
        {
            lineImgs[i] = Img(root, "SpeedLine", spLine, new Color(1f, 1f, 1f, 0f));
            lines[i] = lineImgs[i].rectTransform;
            lines[i].pivot = new Vector2(0f, 0.5f);
            lines[i].gameObject.SetActive(false);
        }

        edgeImg = Img(root, "EdgeFlash", MakeSprite("EdgeGlow", 64, (x, y) =>
        {
            float d = Mathf.Max(Mathf.Abs(x - 0.5f), Mathf.Abs(y - 0.5f)) * 2f;
            float a = Mathf.Clamp01((d - 0.55f) / 0.45f);
            return a * a;
        }), Color.clear);
        Stretch(edgeImg.rectTransform);
        edgeImg.gameObject.SetActive(false);

        boostCard = BuildCard("BoostOffer", "BOOST",
            new Color(1f, 0.80f, 0.22f), new Color(1f, 0.42f, 0.06f), new Color(0.62f, 0.2f, 0.02f),
            new Color(1f, 0.45f, 0.1f), new Color(1f, 0.7f, 0.1f), new Color(1f, 0.78f, 0.32f),
            new Color32(140, 45, 0, 255), new Color(0.32f, 0.1f, 0f), true, Price.ToString("N0", CultureInfo.InvariantCulture), Gold);
        doubleCard = BuildCard("DoublerOffer", "COINS",
            new Color(0.86f, 0.55f, 1f), new Color(0.52f, 0.22f, 0.95f), new Color(0.28f, 0.08f, 0.5f),
            new Color(0.6f, 0.3f, 1f), new Color(0.85f, 0.5f, 1f), new Color(0.88f, 0.7f, 1f),
            new Color32(70, 15, 120, 255), new Color(0.2f, 0.04f, 0.35f), false, DoublerPrice.ToString(), new Color(0.88f, 0.78f, 1f));

        // x2 badge next to the coin counter while the doubler is on
        var b = Img(root, "DoublerBadge", spPill, new Color(0.55f, 0.25f, 0.95f, 0.95f), true);
        badge = b.rectTransform;
        badge.sizeDelta = new Vector2(104f, 64f);
        var bt = Text(badge, "x2", fontBig, 44f, Color.white, new Vector2(0f, 2f), new Vector2(104f, 64f));
        bt.text = "x2";
        bt.outlineWidth = 0.2f; bt.outlineColor = new Color32(60, 10, 110, 255);
        badge.gameObject.SetActive(false);

        // the doubler payout card
        payRoot = new GameObject("DoublerPayout", typeof(RectTransform)).GetComponent<RectTransform>();
        payRoot.SetParent(root, false);
        payGroup = payRoot.gameObject.AddComponent<CanvasGroup>();
        payGroup.blocksRaycasts = false;
        payRaysImg = Img(payRoot, "Rays", spRays, Color.clear);
        payRays = payRaysImg.rectTransform; payRays.sizeDelta = new Vector2(700f, 700f);
        var pb = Img(payRoot, "Back", spPill, new Color(0.16f, 0.06f, 0.3f, 0.92f), true);
        pb.rectTransform.sizeDelta = new Vector2(560f, 250f);
        var prim = Img(payRoot, "Rim", spPill, new Color(0.8f, 0.6f, 1f, 0.9f), true);
        prim.rectTransform.sizeDelta = new Vector2(576f, 266f);
        prim.transform.SetSiblingIndex(pb.transform.GetSiblingIndex());
        var ph = Text(payRoot, "Head", fontSmall, 40f, new Color(0.88f, 0.78f, 1f), new Vector2(0f, 74f), new Vector2(520f, 60f));
        ph.text = "COIN DOUBLER";
        var pc = Img(payRoot, "Coin", null, Color.white);
        pc.preserveAspect = true;
        payCoin = pc.rectTransform; payCoin.sizeDelta = new Vector2(96f, 96f); payCoin.anchoredPosition = new Vector2(-150f, -26f);
        payCount = Text(payRoot, "Count", fontBig, 96f, Gold, new Vector2(40f, -22f), new Vector2(340f, 120f));
        payCount.outlineWidth = 0.2f; payCount.outlineColor = new Color32(60, 30, 0, 255);
        payStamp = Text(payRoot, "Stamp", fontBig, 110f, new Color(1f, 0.6f, 1f), new Vector2(255f, 125f), new Vector2(200f, 140f));
        payStamp.text = "x2";
        payStamp.outlineWidth = 0.25f; payStamp.outlineColor = new Color32(80, 10, 120, 255);
        payRoot.gameObject.SetActive(false);

        // ---- slam, -price, banner ----
        bigText = Text(root, "Slam", fontBig, 200f, Color.white, new Vector2(0f, -40f), new Vector2(1400f, 300f));
        bigText.outlineWidth = 0.25f;
        bigText.gameObject.SetActive(false);
        minusText = Text(root, "Minus", fontBig, 64f, Gold, Vector2.zero, new Vector2(600f, 100f));
        minusText.outlineWidth = 0.2f;
        minusText.outlineColor = new Color32(60, 20, 0, 255);
        minusText.gameObject.SetActive(false);

        bannerText = Text(root, "Banner", fontBig, 88f, Color.white, new Vector2(0f, 560f), new Vector2(1000f, 140f));
        bannerText.outlineWidth = 0.24f;
        bannerText.outlineColor = new Color32(170, 55, 0, 255);
        bannerText.gameObject.SetActive(false);
        bannerDigit = Text(root, "BannerDigit", fontBig, 170f, Gold, new Vector2(0f, 400f), new Vector2(400f, 220f));
        bannerDigit.outlineWidth = 0.24f;
        bannerDigit.outlineColor = new Color32(120, 35, 0, 255);
        bannerDigit.gameObject.SetActive(false);
    }

    Card BuildCard(string name, string titleText, Color bright, Color deep, Color lip, Color halo1, Color halo2, Color ray,
                   Color32 titleOutline, Color ink, bool chevronIcon, string priceText, Color priceColor)
    {
        var c = new Card { bright = bright, deep = deep, lipColor = lip, halo1 = halo1, halo2 = halo2, ray = ray };
        c.root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        c.root.SetParent(root, false);
        c.root.anchorMin = c.root.anchorMax = new Vector2(0.5f, 1f);   // top centre, under the HUD bar
        c.root.anchoredPosition = new Vector2(0f, OfferY);
        c.group = c.root.gameObject.AddComponent<CanvasGroup>();
        c.group.blocksRaycasts = false;
        c.group.interactable = false;

        c.raysImg = Img(c.root, "Rays", spRays, Color.clear);
        c.rays = c.raysImg.rectTransform; c.rays.sizeDelta = new Vector2(820f, 820f);
        c.haloImg = Img(c.root, "Halo", spSoft, Color.clear);
        c.halo = c.haloImg.rectTransform; c.halo.sizeDelta = new Vector2(860f, 520f);

        for (int i = 0; i < c.stars.Length; i++)
        {
            c.stars[i] = Img(c.root, "Star", spStar, Color.white).rectTransform;
            c.stars[i].sizeDelta = Vector2.one * (i % 2 == 0 ? 70f : 48f);
        }
        c.stars[0].anchoredPosition = new Vector2(-330f, 110f);
        c.stars[1].anchoredPosition = new Vector2(320f, 120f);
        c.stars[2].anchoredPosition = new Vector2(345f, -70f);
        c.stars[3].anchoredPosition = new Vector2(-350f, -90f);

        var button = new GameObject("Button", typeof(RectTransform)).GetComponent<RectTransform>();
        button.SetParent(c.root, false);
        button.sizeDelta = new Vector2(620f, 210f);

        c.lip = Img(button, "Lip", spPill, lip, true);
        c.lip.rectTransform.sizeDelta = new Vector2(620f, 210f);
        c.lip.rectTransform.anchoredPosition = new Vector2(0f, -16f);
        var rim = Img(button, "Rim", spPill, new Color(1f, 0.97f, 0.9f), true);
        rim.rectTransform.sizeDelta = new Vector2(636f, 226f);
        c.body = Img(button, "Body", spPill, bright, true);
        c.body.rectTransform.sizeDelta = new Vector2(620f, 210f);
        var gloss = Img(button, "Gloss", spPill, new Color(1f, 1f, 1f, 0.18f), true);
        gloss.rectTransform.sizeDelta = new Vector2(560f, 86f);
        gloss.rectTransform.anchoredPosition = new Vector2(0f, 48f);

        var mask = new GameObject("GlintMask", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        mask.SetParent(button, false);
        mask.sizeDelta = new Vector2(560f, 200f);
        c.glintImg = Img(mask, "Glint", null, Color.clear);
        c.glint = c.glintImg.rectTransform;
        c.glint.sizeDelta = new Vector2(46f, 360f);
        c.glint.localRotation = Quaternion.Euler(0f, 0f, -22f);

        var disc = Img(button, "IconDisc", spPill, new Color(ink.r, ink.g, ink.b, 0.35f), true);
        c.iconDisc = disc.rectTransform;
        c.iconDisc.sizeDelta = new Vector2(160f, 160f);
        c.iconDisc.anchoredPosition = new Vector2(-200f, 0f);
        if (chevronIcon)
        {
            c.chevrons = new RectTransform[3];
            c.chevronImgs = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                c.chevronImgs[i] = Img(c.iconDisc, "Chevron", spChevron, Color.white);
                c.chevrons[i] = c.chevronImgs[i].rectTransform;
                c.chevrons[i].sizeDelta = new Vector2(62f, 90f);
            }
        }
        else
        {
            c.iconText = Text(c.iconDisc, "x2", fontBig, 80f, Color.white, new Vector2(0f, 4f), new Vector2(160f, 120f));
            c.iconText.text = "x2";
            c.iconText.outlineWidth = 0.2f;
            c.iconText.outlineColor = titleOutline;
        }

        float size = titleText.Length > 6 ? 82f : 104f;
        var shadow = Text(button, "TitleShadow", fontBig, size, new Color(lip.r * 0.9f, lip.g * 0.9f, lip.b * 0.9f, 0.9f), new Vector2(76f, 12f), new Vector2(430f, 120f));
        shadow.text = titleText;
        c.title = Text(button, "Title", fontBig, size, Color.white, new Vector2(70f, 20f), new Vector2(430f, 120f));
        c.title.text = titleText;
        c.title.outlineWidth = 0.22f;
        c.title.outlineColor = titleOutline;
        c.sub = Text(button, "Sub", fontSmall, 34f, ink, new Vector2(70f, -54f), new Vector2(430f, 50f));

        var tag = Img(c.root, "PriceTag", spPill, new Color(0.08f, 0.04f, 0.12f, 0.88f), true);
        c.priceTag = tag.rectTransform;
        c.priceTag.sizeDelta = new Vector2(330f, 92f);
        c.priceTag.anchoredPosition = new Vector2(0f, -170f);
        c.priceIcon = Img(c.priceTag, "Icon", null, Color.white);
        c.priceIcon.preserveAspect = true;
        c.priceIcon.rectTransform.sizeDelta = new Vector2(64f, 64f);
        c.priceIcon.rectTransform.anchoredPosition = new Vector2(-104f, 0f);
        var price = Text(c.priceTag, "Price", fontBig, 56f, priceColor, new Vector2(28f, 2f), new Vector2(220f, 80f));
        price.text = priceText;

        var tb = Img(c.root, "TimerBack", spPill, new Color(1f, 1f, 1f, 0.18f), true);
        tb.rectTransform.sizeDelta = new Vector2(380f, 18f);
        tb.rectTransform.anchoredPosition = new Vector2(0f, -248f);
        c.timerImg = Img(tb.rectTransform, "TimerFill", null, priceColor);
        c.timerFill = c.timerImg.rectTransform;
        c.timerFill.anchorMin = new Vector2(0f, 0f); c.timerFill.anchorMax = new Vector2(0f, 1f); c.timerFill.pivot = new Vector2(0f, 0.5f);
        c.timerFill.anchoredPosition = new Vector2(9f, 0f);
        c.timerFill.sizeDelta = new Vector2(362f, -8f);

        c.flashImg = Img(c.root, "FlashRing", spRing, Color.clear);
        c.flashRing = c.flashImg.rectTransform;
        c.flashRing.sizeDelta = new Vector2(700f, 700f);

        c.hit = new GameObject("Hit", typeof(RectTransform)).GetComponent<RectTransform>();
        c.hit.SetParent(c.root, false);
        c.hit.sizeDelta = new Vector2(660f, 440f);
        c.hit.anchoredPosition = new Vector2(0f, -50f);

        c.root.gameObject.SetActive(false);
        return c;
    }

    void ShowCard(Card c, float x, string subText)
    {
        c.x = x;
        c.sub.text = subText;
        c.priceIcon.sprite = c == boostCard ? CoinSprite() : GemSprite();
        c.root.anchoredPosition = new Vector2(x, OfferY);
        c.root.localScale = Vector3.one * (OfferScale * 0.2f);
        c.group.alpha = 0f;
        c.root.gameObject.SetActive(true);
        // two side by side: smaller sunbursts so they do not swallow each other
        c.rays.sizeDelta = Vector2.one * (Mathf.Abs(x) > 1f ? 640f : 820f);
        SetPhase(c, Phase.Live);
        Haptics.LightImpact();
    }

    void SetPhase(Card c, Phase p) { c.phase = p; c.t = 0f; }

    void AnimateCard(Card c, float dt)
    {
        if (c.phase == Phase.Hidden) return;
        c.t += dt;
        float t = c.t;
        if (c.phase == Phase.Out)
        {
            float k = Mathf.Clamp01(t / 0.25f);
            c.group.alpha = 1f - k;
            c.root.localScale = Vector3.one * (OfferScale * Mathf.Lerp(1f, 0.6f, k * k));
            c.root.anchoredPosition = new Vector2(c.x, OfferY + 60f * k);
            if (k >= 1f) { c.root.gameObject.SetActive(false); SetPhase(c, Phase.Hidden); }
            return;
        }
        if (c.phase == Phase.Taken)
        {
            // the button punches up, then pops away
            float k = Mathf.Clamp01(t / 0.3f);
            float s = k < 0.35f ? Mathf.Lerp(1f, 1.25f, k / 0.35f) : Mathf.Lerp(1.25f, 0f, (k - 0.35f) / 0.65f);
            c.root.localScale = Vector3.one * (OfferScale * s);
            c.group.alpha = 1f - Mathf.Clamp01((k - 0.5f) / 0.5f);
            c.body.color = Color.white;
            if (k >= 1f) { c.root.gameObject.SetActive(false); SetPhase(c, Phase.Hidden); }
            return;
        }

        // Live. Entry: slam in with an overshoot and a little twist.
        float fin = Mathf.Clamp01(t / 0.42f);
        float pop = BackOut(fin);
        c.group.alpha = Mathf.Clamp01(t / 0.12f);
        c.root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-9f, 0f, pop));

        // brighter-darker pulse, faster as the timer drains
        bool urgent = timerLeft < 0.35f;
        float rate = urgent ? 3.4f : 1.7f;
        float beat = 0.5f + 0.5f * Mathf.Sin(t * rate * Mathf.PI * 2f);
        float breathe = 1f + 0.045f * beat;
        c.root.localScale = Vector3.one * (OfferScale * Mathf.LerpUnclamped(0.2f, 1f, pop) * (fin < 1f ? 1f : breathe));
        c.body.color = Color.Lerp(c.deep, c.bright, beat);
        c.lip.color = Color.Lerp(c.lipColor * 0.8f, c.lipColor, beat);
        Color h = Color.Lerp(c.halo1, c.halo2, beat); h.a = Mathf.Lerp(0.22f, 0.62f, beat);
        c.haloImg.color = h;
        c.halo.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.08f, beat);
        c.title.color = Color.Lerp(new Color(1f, 0.93f, 0.85f), Color.white, beat);

        c.rays.localRotation = Quaternion.Euler(0f, 0f, -t * 28f);
        Color r = c.ray; r.a = Mathf.Lerp(0.12f, 0.38f, beat) * Mathf.Clamp01(t / 0.3f);
        c.raysImg.color = r;

        // glint across the pill every 1.4 s
        float gp = Mathf.Repeat(t, 1.4f) / 0.55f;
        if (gp <= 1f)
        {
            float x = Mathf.Lerp(-320f, 320f, gp);
            c.glint.anchoredPosition = new Vector2(x, 0f);
            float edge = Mathf.Abs(x) / 300f;
            c.glintImg.color = new Color(1f, 1f, 1f, 0.6f * Mathf.Clamp01(1f - edge * edge));
        }
        else c.glintImg.color = Color.clear;

        if (c.chevrons != null)
            for (int i = 0; i < 3; i++)
            {
                float ph = Mathf.Repeat(t * 2.2f - i * 0.18f, 1f);
                c.chevrons[i].anchoredPosition = new Vector2(-34f + i * 30f + ph * 10f, 0f);
                c.chevronImgs[i].color = new Color(1f, 1f, 1f, 0.35f + 0.65f * Mathf.Clamp01(1f - Mathf.Abs(ph - 0.5f) * 2f));
            }
        if (c.iconText != null)
            c.iconText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(t * 5f));
        c.iconDisc.localScale = Vector3.one * (1f + 0.06f * beat);

        for (int i = 0; i < c.stars.Length; i++)
        {
            float s = Mathf.Max(0f, Mathf.Sin(t * 3.1f + i * 1.7f));
            c.stars[i].localScale = Vector3.one * (0.3f + 0.9f * s);
            c.stars[i].localRotation = Quaternion.Euler(0f, 0f, t * 90f * (i % 2 == 0 ? 1f : -1f));
        }

        c.priceTag.localScale = Vector3.one * (1f + 0.03f * beat);
        c.timerFill.sizeDelta = new Vector2(362f * timerLeft, c.timerFill.sizeDelta.y);
        if (urgent) c.timerImg.color = Color.Lerp(new Color(1f, 0.3f, 0.25f), Color.white, beat);

        // entry flash ring
        float fk = Mathf.Clamp01(t / 0.5f);
        c.flashRing.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.6f, 1f - (1f - fk) * (1f - fk));
        c.flashImg.color = new Color(1f, 0.95f, 0.85f, 0.9f * (1f - fk));
    }

    void Slam(string text, Color color, Color32 outline)
    {
        bigT = 0f;
        bigText.text = text;
        bigText.outlineColor = outline;
        slamColor = color;
    }
    Color slamColor = Color.white;

    // coins / gems burst out of the bought button, the price floats off it
    void Burst(Card c, Sprite sp, string minus, Color minusColor)
    {
        Vector2 from = c.root.localPosition;   // bits live on the centre-anchored root
        minusFrom = from + new Vector2(0f, -80f);
        minusT = 0f;
        minusText.text = minus;
        minusText.color = minusColor;
        for (int i = 0; i < 16; i++)
        {
            float ang = (i / 16f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
            float speed = Random.Range(600f, 1000f);
            SpawnBit(from, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * speed, i % 3 == 0 ? spStar : sp,
                     i % 3 == 0 ? new Color(1f, 0.92f, 0.7f) : Color.white, Random.Range(36f, 56f), Random.Range(0.5f, 0.7f));
        }
    }

    // ------------------------------------------------------------------ boost HUD: slam, count-down banner, YOUR TURN!

    void TickBoostHud(float dt)
    {
        if (bigT >= 0f)
        {
            bigT += dt;
            bigText.gameObject.SetActive(true);
            float a, sx, sy;
            if (bigT < 0.14f) { float k = bigT / 0.14f; a = k; sx = Mathf.Lerp(2.6f, 1f, k); sy = Mathf.Lerp(0.5f, 1f, k); }
            else if (bigT < 0.6f) { float k = (bigT - 0.14f) / 0.46f; a = 1f; sx = sy = 1f + 0.06f * Mathf.Sin(k * Mathf.PI); }
            else { float k = Mathf.Clamp01((bigT - 0.6f) / 0.25f); a = 1f - k; sx = sy = Mathf.Lerp(1f, 1.7f, k); }
            bigText.rectTransform.localScale = new Vector3(sx, sy, 1f);
            bigText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 6f);
            Color sc = Color.Lerp(slamColor, Color.white, Mathf.PingPong(bigT * 8f, 1f) * 0.5f); sc.a = a;
            bigText.color = sc;
            if (bigT >= 0.85f) { bigT = -1f; bigText.gameObject.SetActive(false); }
        }

        if (minusT >= 0f)
        {
            minusT += dt;
            minusText.gameObject.SetActive(true);
            float k = Mathf.Clamp01(minusT / 1.1f);
            minusText.rectTransform.anchoredPosition = minusFrom + new Vector2(0f, -110f * k);
            minusText.alpha = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
            if (k >= 1f) { minusT = -1f; minusText.gameObject.SetActive(false); }
        }

        if (edgeT >= 0f)
        {
            edgeT += dt / 0.6f;
            edgeImg.gameObject.SetActive(true);
            float k = Mathf.Clamp01(edgeT);
            edgeImg.color = new Color(edgeColor.r, edgeColor.g, edgeColor.b, 0.85f * (1f - k) * (1f - k));
            if (edgeT >= 1f) { edgeT = -1f; edgeImg.gameObject.SetActive(false); }
        }

        // GET READY + 3-2-1 over the last leg
        float cd = Boosting ? powerFx.CountdownLeft : -1f;
        if (cd >= 0f && yourTurnT < 0f)
        {
            if (bannerT < 0f) { bannerT = 0f; lastDigit = -1; }
            bannerT += dt;
            int digit = Mathf.Clamp(Mathf.CeilToInt(cd * 3f), 1, 3);
            if (digit != lastDigit)
            {
                lastDigit = digit; digitPop = 0f; Haptics.LightImpact(); GameAudio.Play(Sfx.Tick);
                if (!string.IsNullOrEmpty(DebugShotDir) && digit == 2) ScreenCapture.CaptureScreenshot(DebugShotDir + "/countdown.png");
            }
            digitPop += dt / 0.3f;
            bannerText.gameObject.SetActive(true);
            bannerDigit.gameObject.SetActive(true);
            bannerText.text = "GET READY";
            float beat = 0.5f + 0.5f * Mathf.Sin(bannerT * 9f * Mathf.PI);
            float inK = BackOut(Mathf.Clamp01(bannerT / 0.3f));
            bannerText.rectTransform.localScale = Vector3.one * (Mathf.LerpUnclamped(0.4f, 1f, inK) * (1f + 0.04f * beat));
            bannerText.color = Color.Lerp(new Color(1f, 0.8f, 0.45f), Color.white, beat);
            bannerDigit.text = digit.ToString();
            float dp = BackOut(Mathf.Clamp01(digitPop));
            bannerDigit.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(1.8f, 1f, dp);
            bannerDigit.alpha = Mathf.Clamp01(0.35f + digitPop * 3f);
        }
        else if (yourTurnT < 0f && bannerT >= 0f && !Boosting)
        {
            bannerT = -1f;
            bannerText.gameObject.SetActive(false);
            bannerDigit.gameObject.SetActive(false);
        }

        if (yourTurnT >= 0f)
        {
            yourTurnT += dt;
            bannerDigit.gameObject.SetActive(false);
            bannerText.gameObject.SetActive(true);
            bannerText.text = "YOUR TURN!";
            float inK = BackOut(Mathf.Clamp01(yourTurnT / 0.3f));
            float outK = Mathf.Clamp01((yourTurnT - 0.9f) / 0.3f);
            bannerText.rectTransform.localScale = Vector3.one * (Mathf.LerpUnclamped(1.9f, 1.15f, inK) + outK * 0.3f);
            bannerText.color = new Color(1f, 0.95f, 0.55f, 1f - outK);
            if (!string.IsNullOrEmpty(DebugShotDir) && yourTurnT >= 0.35f && yourTurnT - dt < 0.35f) ScreenCapture.CaptureScreenshot(DebugShotDir + "/yourturn.png");
            if (yourTurnT >= 1.2f)
            {
                yourTurnT = -1f;
                bannerT = -1f;
                bannerText.gameObject.SetActive(false);
            }
        }
    }

    void ShowYourTurn()
    {
        yourTurnT = 0f;
        edgeT = 0f;
        edgeColor = new Color(1f, 0.85f, 0.3f);
        Haptics.MediumImpact();
        GameAudio.Play(Sfx.Go);
    }

    // At boost speed the 3-legs-ahead reveal cannot keep up: show more legs and grow them in faster while it drives,
    // put the scene's own values back the moment it ends (normal play is never touched).
    void TickShading()
    {
        if (shading == null) { shading = gen.GetComponent<PathDepthShading>(); if (shading == null) return; }
        bool on = Boosting;
        if (on && savedLegsAhead < 0)
        {
            savedLegsAhead = shading.visibleLegsAhead;
            savedReveal = shading.revealCubesPerSecond;
            savedHide = shading.hideCubesPerSecond;
            shading.visibleLegsAhead = Mathf.Min(8, savedLegsAhead + 3);
            shading.revealCubesPerSecond = Mathf.Min(150f, savedReveal * speedMultiplier * 1.4f);
            shading.hideCubesPerSecond = Mathf.Min(200f, savedHide * speedMultiplier);
        }
        else if (!on && savedLegsAhead >= 0)
        {
            shading.visibleLegsAhead = savedLegsAhead;
            shading.revealCubesPerSecond = savedReveal;
            shading.hideCubesPerSecond = savedHide;
            savedLegsAhead = -1;
        }
    }

    // Anime speed lines round the screen edge while the boost is at speed.
    void TickSpeedLines(float dt)
    {
        float target = 0f;
        if (Boosting)
        {
            float f = powerFx.SpeedFactor;
            target = Mathf.Clamp01((f - 1.1f) / Mathf.Max(0.05f, speedMultiplier - 1.1f));
        }
        lineAmount = Mathf.MoveTowards(lineAmount, target, dt * 3f);
        bool on = lineAmount > 0.01f;
        if (!on && !lines[0].gameObject.activeSelf) return;
        lineReroll -= dt;
        bool reroll = lineReroll <= 0f;
        if (reroll) lineReroll = 0.07f;
        Vector2 half = root.rect.size * 0.5f;
        float reach = Mathf.Sqrt(half.x * half.x + half.y * half.y);
        for (int i = 0; i < LineCount; i++)
        {
            if (lines[i].gameObject.activeSelf != on) lines[i].gameObject.SetActive(on);
            if (!on || !reroll) continue;
            float ang = Random.Range(0f, Mathf.PI * 2f);
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            lines[i].anchoredPosition = dir * reach;
            lines[i].localRotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg + 180f);
            lines[i].sizeDelta = new Vector2(Random.Range(140f, 360f) + reach * 0.12f, Random.Range(4f, 11f));
            lineImgs[i].color = new Color(1f, Random.Range(0.85f, 1f), Random.Range(0.6f, 0.9f), Random.Range(0.2f, 0.55f) * lineAmount);
        }
    }

    void SpawnBit(Vector2 at, Vector2 v, Sprite sp, Color c, float size, float life)
    {
        Image img = null;
        if (pool.Count > 0) { img = pool[pool.Count - 1]; pool.RemoveAt(pool.Count - 1); }
        else img = Img(root, "Bit", sp, c);
        img.sprite = sp;
        img.color = c;
        img.preserveAspect = true;
        img.gameObject.SetActive(true);
        img.rectTransform.sizeDelta = Vector2.one * size;
        img.rectTransform.anchoredPosition = at;
        img.rectTransform.SetAsLastSibling();
        bits.Add(new Bit { rt = img.rectTransform, img = img, v = v, life = life, spin = Random.Range(-400f, 400f) });
    }

    void TickBursts(float dt)
    {
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit b = bits[i];
            b.t += dt;
            float k = b.t / b.life;
            if (k >= 1f) { b.img.gameObject.SetActive(false); pool.Add(b.img); bits.RemoveAt(i); continue; }
            b.v *= Mathf.Exp(-3.2f * dt);
            b.v.y -= 900f * dt;
            b.rt.anchoredPosition += b.v * dt;
            b.rt.localRotation = Quaternion.Euler(0f, 0f, b.spin * b.t);
            b.rt.localScale = Vector3.one * (1f - 0.5f * k);
            Color c = b.img.color; c.a = 1f - k * k; b.img.color = c;
        }
    }

    // ------------------------------------------------------------------ helpers

    static float BackOut(float x) { const float c = 1.7f; x -= 1f; return 1f + (c + 1f) * x * x * x + c * x * x; }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static Image Img(Transform parent, string name, Sprite sprite, Color color, bool sliced = false)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (sliced) img.type = Image.Type.Sliced;
        return img;
    }

    static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 box)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = box;
        return t;
    }

    Sprite MakeSprite(string name, int size, System.Func<float, float, float> alpha, Vector4 border = default)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = Mathf.Clamp01(alpha((x + 0.5f) / size, (y + 0.5f) / size));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        owned.Add(tex); owned.Add(sp);
        return sp;
    }

    void MakeSprites()
    {
        const int P = 128;
        float pr = P * 0.5f - 1f;
        spPill = MakeSprite("OfferPill", P, (u, v) => pr - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * P + 0.5f,
                            new Vector4(pr, pr, pr, pr));
        spSoft = MakeSprite("OfferSoft", 64, (u, v) =>
        {
            float a = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f);
            return a * a;
        });
        spRing = MakeSprite("OfferRing", 128, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            return Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.06f);
        });
        spRays = MakeSprite("OfferRays", 256, (u, v) =>
        {
            Vector2 p = new Vector2(u - 0.5f, v - 0.5f);
            float d = p.magnitude * 2f;
            float ray = Mathf.Clamp01((Mathf.Cos(Mathf.Atan2(p.y, p.x) * 14f) - 0.55f) / 0.25f);   // 14 rays
            return ray * Mathf.Clamp01(1f - d) * Mathf.Clamp01(d * 4f);
        });
        spChevron = MakeSprite("OfferChevron", 64, (u, v) =>
        {
            float y = Mathf.Abs(v - 0.5f);
            float d = 0.78f - y * 1.1f - u;   // a ">" : two thick strokes meeting at the right
            return Mathf.Clamp01(d * 30f) * Mathf.Clamp01((0.28f - d) * 30f) * Mathf.Clamp01((0.47f - y) * 40f);
        });
        spStar = MakeSprite("OfferStar", 64, (u, v) =>
        {
            float x = Mathf.Abs(u - 0.5f) * 2f, y = Mathf.Abs(v - 0.5f) * 2f;
            return Mathf.Clamp01((1f - (Mathf.Sqrt(x) + Mathf.Sqrt(y))) * 3f) + Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) * 3f);
        });
        spLine = MakeSprite("OfferLine", 64, (u, v) =>
            Mathf.Clamp01((1f - Mathf.Abs(v - 0.5f) * 2f) * 2f) * Mathf.Clamp01(1f - u) * Mathf.Clamp01(u * 6f));
    }
}
