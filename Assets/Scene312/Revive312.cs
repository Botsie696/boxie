using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 3.12 ONLY - REVIVE with diamonds (this run's unbanked ones first, then the wallet's). Added by the generator in MainScene prop camera 3.12
/// (obstacleDesigns312 + a Scene311DifficultyProfile); numbers in the profile's "3.12 revive" block.
///
///   death      the death plays as usual; the game-over screen is held back (GameOverSequence.HoldOverlay) and, when the
///              player has enough diamonds overall (about 1 death in 3, never twice running), a SECOND CHANCE offer comes up: a ring that drains over reviveOfferSeconds
///              around the diamond, and the price. Tap it to revive; tap anywhere else (after a short lock-out against
///              the frantic taps of the fall) or let the ring run out for the normal game over.
///   revive     the diamonds are paid (the counter drops), the death is released, and the runner is set on the FIRST
///              cube of the leg it died on, on the face it LANDED on (an obstacle leg: its start; a twist leg twists
///              again), heading along it. The camera glides back to its shot and the pause's 3, 2, 1, GO plays with
///              time starting slowed and easing back to normal (PauseController.BeginResumeCountdown).
///   price      a flat ReviveCost (75) diamonds, ONE revive per run (MaxRevivesPerRun) - fixed here so an old value saved
///              in the profile cannot change it.
///   camera     the rig is re-enabled straight away and carries its own shot (angle, zoom, lead) back with the runner
///              (CameraParentRotator.PrepareForRevive); for CamBlendSeconds the frame is eased from the frozen death shot
///              onto whatever the rig (and its overrides) draw, then the rig is fully in charge again.
/// Never during the one-time tutorial. Nothing allocates per frame while idle.
/// </summary>
[DefaultExecutionOrder(10000)]   // LateUpdate after the camera rig and its overrides (the camera blend)
public class Revive312 : MonoBehaviour
{
    const int ReviveCost = 75;
    const int MaxRevivesPerRun = 1;
    const float CamBlendSeconds = 0.5f;   // real seconds
    const float OfferChance = 1f / 3f;    // an affordable death gets the offer about 1 time in 3
    static bool offeredLastDeath;         // and never two deaths in a row

    // camera blend from the death shot to the live rig
    Camera blendCam;
    Vector3 blendFromPos; Quaternion blendFromRot; float blendFromSize;
    float blendT = -1f;

    public DynamicPathGenerator gen;

    CubeRailRunner runner;
    Scene311DifficultyProfile P;
    GameOverSequence seq;
    PauseController pause;
    CloseCallDiamondUI diamondUI;
    Hud36 hud36;
    ChallengeTracker tracker;

    DynamicPathGenerator.Segment lastSeg;   // the leg the runner is on (last landed)
    bool wasOver, wasRebuilding;
    int revivesThisRun;

    enum State { Idle, Waiting, Offer, Leaving }
    State state;
    float stateT, showAt;
    int price;

    Canvas canvas;
    CanvasGroup group;
    RectTransform card, ring, gem;
    Image ringFill, vignette, gemImage, pricePill;
    TextMeshProUGUI title, priceText, haveText, skipText;
    Sprite ringSprite, pillSprite;
    Texture2D ringTex, pillTex;

    const float LockOut = 0.45f;
    const float ShowDelay = 0.7f;        // let the pop play before the offer comes up (real seconds)

    void Start()
    {
        if (gen == null) gen = GetComponent<DynamicPathGenerator>();
        runner = gen != null && gen.player != null ? gen.player : FindFirstObjectByType<CubeRailRunner>();
        P = gen != null ? gen.Profile as Scene311DifficultyProfile : null;
        if (gen == null || runner == null || P == null) { enabled = false; return; }
        seq = runner.GetComponent<GameOverSequence>();
        pause = FindFirstObjectByType<PauseController>();
        diamondUI = FindFirstObjectByType<CloseCallDiamondUI>();
        hud36 = FindFirstObjectByType<Hud36>();
        tracker = FindFirstObjectByType<ChallengeTracker>();
        Build();
    }

    void OnDestroy()
    {
        if (ringSprite != null) Destroy(ringSprite);
        if (pillSprite != null) Destroy(pillSprite);
        if (ringTex != null) Destroy(ringTex);
        if (pillTex != null) Destroy(pillTex);
    }

    int PriceFor(int revive) => ReviveCost;

    // The run's diamonds not yet in the wallet (they are banked when the game-over panel comes up) plus the wallet.
    int RunUnbanked => tracker != null ? tracker.UnbankedDiamonds : gen.Diamonds;
    int TotalDiamonds => SaveSystem.Diamonds + RunUnbanked;

    // Pays from this run's unbanked diamonds first, the rest from the wallet. False (nothing paid) when short.
    bool SpendDiamonds(int n)
    {
        if (TotalDiamonds < n) return false;
        int fromRun = Mathf.Min(n, RunUnbanked);
        if (n - fromRun > 0 && !SaveSystem.TrySpendDiamonds(n - fromRun)) return false;
        if (fromRun > 0) gen.SpendDiamonds(fromRun);
        return true;
    }
    int MaxRevives => Mathf.Min(MaxRevivesPerRun, Mathf.Max(0, P.reviveMaxPerRun));

    void Update()
    {
        if (runner.IsRebuilding && !wasRebuilding) { revivesThisRun = 0; lastSeg = null; blendT = -1f; Hide(true); }
        wasRebuilding = runner.IsRebuilding;

        // The leg the runner is on (a revive goes back to its start).
        if (runner.IsRunning)
        {
            DynamicPathGenerator.Segment s = gen.PlayerSegment;
            if (s != null && s != lastSeg && s.cubes.Count > 0 && s.cubes[0] != null && runner.currentCube == s.cubes[0].transform) lastSeg = s;
        }

        bool over = runner.IsGameOver;
        if (over && !wasOver) OnDeath();
        wasOver = over;
        if (!over && state != State.Idle && state != State.Leaving) Hide(true);

        switch (state)
        {
            case State.Waiting:
                if (Time.unscaledTime >= showAt) Show();
                break;
            case State.Offer:
                UpdateOffer();
                break;
            case State.Leaving:
                stateT += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(stateT / 0.2f);
                group.alpha = 1f - k;
                card.localScale = Vector3.one * Mathf.Lerp(1f, 1.12f, k);
                if (k >= 1f) Hide(true);
                break;
        }
    }

    void OnDeath()
    {
        if (seq == null) return;
        if (TutorialManager.Running || revivesThisRun >= MaxRevives) return;
        if (lastSeg == null || lastSeg.cubes.Count == 0 || lastSeg.cubes[0] == null) return;
        price = PriceFor(revivesThisRun);
        if (TotalDiamonds < price) return;
        bool roll = !offeredLastDeath && Random.value < OfferChance;
        offeredLastDeath = roll;
        if (!roll) return;
        seq.HoldOverlay = true;
        state = State.Waiting;
        showAt = Time.unscaledTime + ShowDelay;
    }

    void Show()
    {
        state = State.Offer;
        stateT = 0f;
        canvas.gameObject.SetActive(true);
        group.alpha = 0f;
        group.blocksRaycasts = true;
        title.text = "SECOND CHANCE?";
        priceText.text = price.ToString();
        haveText.text = "you have " + TotalDiamonds;
        GameAudio.Play(Sfx.ReviveOffer);
        if (diamondUI != null && diamondUI.GemSprite != null) gemImage.sprite = diamondUI.GemSprite;
        Haptics.LightImpact();
    }

    void UpdateOffer()
    {
        stateT += Time.unscaledDeltaTime;
        float secs = Mathf.Max(1f, P.reviveOfferSeconds);
        float fin = Mathf.Clamp01(stateT / 0.22f);
        group.alpha = fin;
        vignette.color = new Color(0.03f, 0.06f, 0.18f, 0.6f * fin);
        float pop = fin < 1f ? BackOut(fin) : 1f;
        card.localScale = Vector3.one * Mathf.LerpUnclamped(0.8f, 1f, pop);
        float left = 1f - Mathf.Clamp01(stateT / secs);
        ringFill.fillAmount = left;
        ringFill.color = Color.Lerp(new Color(1f, 0.45f, 0.4f), new Color(1f, 0.82f, 0.3f), Mathf.Clamp01(left * 2f));
        float beat = 0.5f + 0.5f * Mathf.Sin(stateT * 6.5f);
        gem.localScale = Vector3.one * (1f + 0.06f * beat);
        pricePill.rectTransform.localScale = Vector3.one * (1f + 0.025f * beat);
        skipText.alpha = Mathf.Lerp(0.45f, 0.8f, beat);

        if (left <= 0f) { Decline(); return; }
        if (stateT < LockOut) return;
        bool tapped = Input.GetMouseButtonDown(0);
        Vector2 pos = Input.mousePosition;
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) { tapped = true; pos = Input.GetTouch(0).position; }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) { Accept(); return; }
        if (!tapped) return;
        if (RectTransformUtility.RectangleContainsScreenPoint(card, pos, null)) Accept();
        else Decline();
    }

    void Decline()
    {
        GameAudio.Play(Sfx.UiBack);
        Hide(true);
        if (seq != null) seq.HoldOverlay = false;   // the normal game over comes up
    }

    /// <summary>Pays and revives now (also called by tests). False when the run cannot be revived.</summary>
    public bool Accept()
    {
        if (!runner.IsGameOver || lastSeg == null || lastSeg.cubes.Count == 0 || lastSeg.cubes[0] == null) return false;
        if (!SpendDiamonds(price)) { Decline(); return false; }
        revivesThisRun++;
        state = State.Leaving;
        stateT = 0f;
        group.blocksRaycasts = false;
        MenuFeedback.Light();
        GameAudio.Play(Sfx.Revive);

        if (seq != null) seq.Release();   // also ends the death's shake / zoom punch / slow-mo

        // The shot on screen now (the camera is still frozen on the death): the blend starts from it.
        var rig = FindFirstObjectByType<CameraParentRotator>();
        Camera cam = rig != null && rig.boomCamera != null ? rig.boomCamera : Camera.main;
        if (cam != null) { blendFromPos = cam.transform.position; blendFromRot = cam.transform.rotation; blendFromSize = cam.orthographicSize; }
        lastSeg.rotateDone312 = false;   // a twist leg twists again
        int side = lastSeg.landingSide >= 0 ? lastSeg.landingSide : 0;
        if (!runner.Revive(lastSeg.cubes[0].transform, side))
        {
            if (seq != null) seq.UnfreezeCamera();
            return false;
        }
        var coins = runner.GetComponent<CoinCounterUI>();
        if (coins != null) coins.SetHidden(false);
        if (pause == null || !pause.BeginResumeCountdown()) StartCoroutine(FallbackSlowMo());   // starts slow, eases to normal

        // Camera: the rig takes the runner's new spot with its own angle, is let go, and the frame eases onto it.
        if (rig != null) rig.PrepareForRevive();
        if (seq != null) seq.UnfreezeCamera();
        blendCam = cam;
        blendT = cam != null ? 0f : -1f;
        Debug.Log($"[Revive312] revive {revivesThisRun} for {price} diamonds: leg {lastSeg.serial}, face {side}");
        return true;
    }

    /// <summary>For tests: the price of the next revive, and whether the death now on screen is being offered one.</summary>
    public int NextPrice => PriceFor(revivesThisRun);
    public bool Offering => state == State.Waiting || state == State.Offer;
    public bool OfferShown => state == State.Offer && stateT > 0.4f;

    // Runs after the rig (and ObstacleLegCamera / LookTransitionDirector, which write inside its LateUpdate) has drawn
    // this frame's live shot: eases from the frozen death shot onto it. The rig rewrites the whole pose every frame, so
    // nothing is left behind once the blend ends.
    void LateUpdate()
    {
        if (blendT < 0f) return;
        if (blendCam == null || runner.IsGameOver || runner.IsRebuilding) { blendT = -1f; return; }
        blendT += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(blendT / CamBlendSeconds);
        if (k >= 1f) { blendT = -1f; return; }
        float e = k * k * (3f - 2f * k);
        Transform ct = blendCam.transform;
        ct.SetPositionAndRotation(Vector3.LerpUnclamped(blendFromPos, ct.position, e), Quaternion.SlerpUnclamped(blendFromRot, ct.rotation, e));
        if (blendCam.orthographic) blendCam.orthographicSize = Mathf.LerpUnclamped(blendFromSize, blendCam.orthographicSize, e);
    }

    IEnumerator FallbackSlowMo()
    {
        const float Seconds = 3f;
        for (float t = 0f; t < Seconds; t += Time.unscaledDeltaTime)
        {
            float k = t / Seconds;
            TimeScaleMixer.Set(TimeScaleMixer.Source.Pause, Mathf.Lerp(0.1f, 1f, k * k));
            yield return null;
            if (runner.IsGameOver || runner.IsRebuilding) break;
        }
        TimeScaleMixer.Set(TimeScaleMixer.Source.Pause, 1f);
    }

    void Hide(bool instant)
    {
        state = State.Idle;
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    static float BackOut(float x) { const float c = 1.6f; x -= 1f; return 1f + (c + 1f) * x * x * x + c * x * x; }

    // ------------------------------------------------------------------ UI (built once)

    void Build()
    {
        var go = new GameObject("Revive312Canvas");
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140;   // over the HUD (100) and the game-over screen
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        group = go.AddComponent<CanvasGroup>();

        vignette = NewImage(go.transform, "Vignette", null, Color.clear);
        var vr = vignette.rectTransform; vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.offsetMin = vr.offsetMax = Vector2.zero;

        card = new GameObject("Card", typeof(RectTransform)).GetComponent<RectTransform>();
        card.SetParent(go.transform, false);
        card.sizeDelta = new Vector2(640f, 760f);
        card.anchoredPosition = new Vector2(0f, 80f);
        var hit = card.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);   // the tap target

        TMP_FontAsset big = hud36 != null && hud36.scoreFont != null ? hud36.scoreFont : null;
        TMP_FontAsset small = hud36 != null && hud36.labelFont != null ? hud36.labelFont : big;
        Color gold = new Color(1f, 0.82f, 0.32f), pale = new Color(0.78f, 0.95f, 1f);

        title = NewText(card, "Title", big, 82f, Color.white, new Vector2(0f, 330f), new Vector2(1000f, 120f));
        title.text = "SECOND CHANCE?";

        MakeSprites();
        ring = NewImage(card, "RingBack", ringSprite, new Color(1f, 1f, 1f, 0.16f)).rectTransform;
        ring.sizeDelta = new Vector2(340f, 340f); ring.anchoredPosition = new Vector2(0f, 70f);
        ringFill = NewImage(card, "Ring", ringSprite, gold);
        ringFill.rectTransform.sizeDelta = ring.sizeDelta; ringFill.rectTransform.anchoredPosition = ring.anchoredPosition;
        ringFill.type = Image.Type.Filled; ringFill.fillMethod = Image.FillMethod.Radial360;
        ringFill.fillOrigin = (int)Image.Origin360.Top; ringFill.fillClockwise = false;
        gemImage = NewImage(card, "Gem", null, Color.white);
        gemImage.preserveAspect = true;
        gem = gemImage.rectTransform; gem.sizeDelta = new Vector2(170f, 170f); gem.anchoredPosition = ring.anchoredPosition;

        pricePill = NewImage(card, "Price", pillSprite, gold);
        pricePill.type = Image.Type.Sliced;
        pricePill.rectTransform.sizeDelta = new Vector2(440f, 140f);
        pricePill.rectTransform.anchoredPosition = new Vector2(0f, -200f);
        var label = NewText(pricePill.rectTransform, "Label", big, 60f, new Color(0.13f, 0.09f, 0.04f), new Vector2(-62f, 2f), new Vector2(260f, 120f));
        label.text = "REVIVE";
        var pg = NewImage(pricePill.rectTransform, "Gem", null, Color.white);
        pg.preserveAspect = true; pg.rectTransform.sizeDelta = new Vector2(70f, 70f); pg.rectTransform.anchoredPosition = new Vector2(92f, 0f);
        priceText = NewText(pricePill.rectTransform, "Cost", big, 64f, new Color(0.13f, 0.09f, 0.04f), new Vector2(150f, 2f), new Vector2(110f, 120f));
        priceText.rectTransform.pivot = new Vector2(0f, 0.5f);
        priceText.alignment = TextAlignmentOptions.Left;

        haveText = NewText(card, "Have", small, 40f, pale, new Vector2(0f, -315f), new Vector2(700f, 70f));
        skipText = NewText(go.transform, "Skip", small, 44f, pale, new Vector2(0f, -620f), new Vector2(1000f, 80f));
        skipText.text = "tap anywhere else to skip";

        StartCoroutine(GemWhenReady(pg));
        go.SetActive(false);
    }

    // The diamond icon is built by the diamond counter's Start: picked up as soon as it exists.
    IEnumerator GemWhenReady(Image priceGem)
    {
        while (diamondUI == null || diamondUI.GemSprite == null)
        {
            yield return null;
            if (diamondUI == null) diamondUI = FindFirstObjectByType<CloseCallDiamondUI>();
            if (diamondUI == null) yield return new WaitForSecondsRealtime(0.5f);
        }
        gemImage.sprite = diamondUI.GemSprite;
        priceGem.sprite = diamondUI.GemSprite;
    }

    static Image NewImage(Transform parent, string name, Sprite sprite, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static TextMeshProUGUI NewText(Transform parent, string name, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 box)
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

    void MakeSprites()
    {
        const int R = 256;
        ringTex = new Texture2D(R, R, TextureFormat.RGBA32, false) { name = "ReviveRing", wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[R * R];
        float c = (R - 1) * 0.5f, outer = R * 0.5f - 2f, inner = outer - R * 0.075f;
        for (int y = 0; y < R; y++)
            for (int x = 0; x < R; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01(outer - d) * Mathf.Clamp01(d - inner);
                px[y * R + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        ringTex.SetPixels32(px); ringTex.Apply(false, true);
        ringSprite = Sprite.Create(ringTex, new Rect(0, 0, R, R), new Vector2(0.5f, 0.5f), 100f);

        const int S = 64;
        pillTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { name = "RevivePill", wrapMode = TextureWrapMode.Clamp };
        var pp = new Color32[S * S];
        float rad = S * 0.5f - 1f, cc = (S - 1) * 0.5f;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Mathf.Sqrt((x - cc) * (x - cc) + (y - cc) * (y - cc));
                pp[y * S + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(rad - d) * 255f));
            }
        pillTex.SetPixels32(pp); pillTex.Apply(false, true);
        float b = S * 0.5f - 1f;
        pillSprite = Sprite.Create(pillTex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }
}
