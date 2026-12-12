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
///   camera     the rig is re-enabled straight away and opens on the runner's new spot: its rail starts again there and
///              it takes the angle the route wants there (CameraParentRotator.PrepareForRevive; 2026-12-07 - it used to keep
///              the death spot as its rail point, so on a long leg the runner could be off screen); for CamBlendSeconds
///              (up to CamBlendMaxSeconds for a big swing) the frame orbits from the frozen death shot onto whatever the
///              rig (and its overrides) draw, then the rig is fully in charge again.
/// 3.15 - only for a run worth saving: 40% or more through the level (or a level already cleared this run; endless: 40% of
///   the level's endless best, at least 20). The chance grows with how far it got - 50% at 40%, 85% near the door - and is
///   still a roll, and still never two deaths in a row. An early slip simply restarts (Chance315).
/// 3.16 levels (2026-12-12): the free video more often - 25-40% video only, 40-85% a higher chance, 85%+ video only on
///   every death (AdsConfig.ReviveVideoFrom316 / ReviveSureVideoFrom316 / ReviveEarlyChance316; endless as 3.15).
/// Never during the one-time tutorial. Nothing allocates per frame while idle.
/// </summary>
[DefaultExecutionOrder(10000)]   // LateUpdate after the camera rig and its overrides (the camera blend)
public class Revive312 : MonoBehaviour
{
    const int ReviveCost = 75;
    const int MaxRevivesPerRun = 1;
    const float CamBlendSeconds = 0.5f;   // real seconds
    const float CamBlendMaxSeconds = 0.85f;   // a big swing (new angle / far from the death shot)
    const float OfferChance = 1f / 3f;    // an affordable death gets the offer about 1 time in 3
    static bool offeredLastDeath;         // and never two deaths in a row
    float progress316 = -1f;              // Chance315's how-far-through-the-level for this death (-1 = endless / unknown)

    // camera blend from the death shot to the live rig
    Camera blendCam;
    Vector3 blendFromPos; Quaternion blendFromRot; float blendFromSize;
    float blendT = -1f, blendDur = CamBlendSeconds;

    public DynamicPathGenerator gen;

    CubeRailRunner runner;
    Scene311DifficultyProfile P;
    GameOverSequence seq;
    PauseController pause;
    CloseCallDiamondUI diamondUI;
    Hud36 hud36;
    ChallengeTracker tracker;

    DynamicPathGenerator.Segment lastSeg;   // the leg the runner is on (last landed)
    int runStartScore = -1;                 // 3.15: where this run began (levels cleared in it)
    CheckpointSet set;
    bool wasOver, wasRebuilding;
    int revivesThisRun;

    enum State { Idle, Waiting, Offer, Leaving }
    State state;
    float stateT, showAt;
    int price;

    // 3.15 ads: what this offer takes - diamonds (as before), a free video (short of diamonds), or both side by side
    // (able to pay + a video loaded = both side by side: REVIVE FREE  OR  REVIVE (gem) 75 - or, ReviveVideoOnlyChance of the
    // time, the video alone)
    enum Pay { Diamonds, Video, Both }
    /// <summary>Tests: offer a revive on every death that has a way to pay (even before the 3.15 40% mark) / force how it is paid:
    /// -1 = the dice, 0 = diamonds, 1 = free video only, 2 = both side by side.</summary>
    public static bool DebugAlways;
    public static int DebugPay = -1;
    public string OfferKind => pay.ToString();
    Pay pay;
    AdButton videoBtn;
    RectTransform orRow;
    TextMeshProUGUI priceLabel, priceSub;
    Image priceGem;
    bool videoPlaying;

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
        if (runner.IsRebuilding && !wasRebuilding) { revivesThisRun = 0; lastSeg = null; blendT = -1f; runStartScore = -1; Hide(true); }
        if (runStartScore < 0 && runner.IsRunning) runStartScore = gen.Score;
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
        bool canPay = TotalDiamonds >= price;
        bool canVideo = Scene315.Active && AdsConfig.ReviveAdOn && Ads.RewardedReady;
        if (!canPay && !canVideo) return;
        bool roll;
        bool videoOnly316 = false;   // 3.16 bands that offer the free video alone (AdsConfig.ReviveVideoFrom316 ...)
        if (Scene315.Active)
        {
            float c = Chance315();
            if (Scene316.Active && progress316 >= 0f)
            {
                // 3.16 levels (2026-12-12, user): the free video comes more often - 25-40% video only (a roll, never twice in
                // a row), 40-85% as 3.15 with a higher chance, 85%+ video only on EVERY death. No video loaded at 85%+ ->
                // the normal roll below (diamonds), so a near-door death is never worse off than before.
                float p = progress316;
                if (p >= AdsConfig.ReviveSureVideoFrom316 && canVideo) { roll = true; videoOnly316 = true; }
                else if (p >= 0.4f) roll = !offeredLastDeath && Random.value < Mathf.Lerp(0.6f, 0.85f, Mathf.InverseLerp(0.4f, AdsConfig.ReviveSureVideoFrom316, p));
                else if (p >= AdsConfig.ReviveVideoFrom316 && canVideo) { roll = !offeredLastDeath && Random.value < AdsConfig.ReviveEarlyChance316; videoOnly316 = true; }
                else roll = false;
            }
            else roll = c > 0f && !offeredLastDeath && Random.value < c;
        }
        else roll = !offeredLastDeath && Random.value < OfferChance;
        if (DebugAlways) roll = true;
        offeredLastDeath = roll;
        if (!roll) return;
        pay = !canPay ? Pay.Video : canVideo ? Pay.Both : Pay.Diamonds;
        if (videoOnly316) pay = Pay.Video;
        // able to pay + a video loaded: sometimes video only (AdsConfig.ReviveVideoOnlyChance, 50%), else both (12-11)
        if (pay == Pay.Both && Random.value < AdsConfig.ReviveVideoOnlyChance) pay = Pay.Video;
        if (DebugPay == 1 && canVideo) pay = Pay.Video;
        else if (DebugPay == 2 && canVideo && canPay) pay = Pay.Both;
        else if (DebugPay == 0 && canPay) pay = Pay.Diamonds;
        seq.HoldOverlay = true;
        state = State.Waiting;
        showAt = Time.unscaledTime + ShowDelay;
    }

    /// <summary>3.15: the offer's chance for this death, or -1 when the run did not get far enough to be worth saving.</summary>
    float Chance315()
    {
        progress316 = -1f;
        int sc = gen.Score;
        if (EndlessRun.Active)
        {
            int best = PlayerPrefs.GetInt(EndlessRun.CurrentBestKey(gameObject.scene.name), 0);
            if (sc < Mathf.Max(20f, 0.4f * best)) return -1f;
            float pe = best > 0 ? sc / (float)best : 0.6f;
            return Mathf.Lerp(0.5f, 0.85f, Mathf.InverseLerp(0.4f, 1f, pe));
        }
        if (set == null)
        {
            var crc = FindFirstObjectByType<CheckpointRunController>();
            if (crc != null) set = StartLevelAB.Map(crc.checkpoints);
            if (set == null) { var dir = FindFirstObjectByType<LookTransitionDirector>(); if (dir != null) set = StartLevelAB.Map(dir.checkpoints); }
        }
        if (set == null || set.Count == 0) return OfferChance;
        int level = LevelAt(sc);
        float p;
        if (level < set.Count) { int a = set.NominalLeg(level), b = set.NominalLeg(level + 1); p = (sc - a) / (float)Mathf.Max(1, b - a); }
        else p = (sc - set.NominalLeg(level)) / (float)Mathf.Max(10, JourneyStars.LevelLength(set, level));
        if (runStartScore >= 0 && LevelAt(runStartScore) < level) p = Mathf.Max(p, 0.6f);   // a door passed this run
        progress316 = p;
        if (p < 0.4f) return -1f;
        return Mathf.Lerp(0.5f, 0.85f, Mathf.InverseLerp(0.4f, 0.95f, p));
    }

    int LevelAt(int sc)
    {
        int level = 1;
        for (int k = 1; k <= set.Count; k++) if (set.NominalLeg(k) <= sc) level = k;
        return level;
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
        LayoutFor(pay);
        Ads.Offer("revive", pay == Pay.Diamonds ? "shown_diamonds" : pay == Pay.Video ? "shown_video" : "shown_both");
        Haptics.LightImpact();
    }

    // Diamonds: the gem in the ring, the gold REVIVE (gem) 75 pill - as before.
    // Video:    a green play disc in the ring and the green REVIVE FREE video button in the pill's place.
    // Both:     the gem in the ring, the green video button first (free), the gold diamond pill under it, smaller.
    // Both (user 12-05): SIDE BY SIDE in one row under the ring - [play FREE / WATCH VIDEO]  (OR)  [gem 75 / USE DIAMONDS] -
    // equal size and weight, "you have N" under the diamonds; the row sits well clear of the timer ring (ring bottom -100,
    // row top -153). Each button is its own tap target; the gap between them (with the OR disc) does nothing.
    const float RowY = -228f, RowHalfW = 200f, RowHalfGap = 24f;

    void LayoutFor(Pay p)
    {
        bool both = p == Pay.Both;
        videoBtn.gameObject.SetActive(p != Pay.Diamonds);
        videoBtn.Busy = false;
        pricePill.gameObject.SetActive(p != Pay.Video);
        haveText.gameObject.SetActive(p != Pay.Video);
        orRow.gameObject.SetActive(both);
        card.sizeDelta = both ? new Vector2(900f, 840f) : new Vector2(640f, 820f);   // the invisible tap area: covers the buttons + "you have"
        if (p == Pay.Video)
        {
            gemImage.sprite = AdIcons.PlayDisc;
            gemImage.color = AdStyle.GreenHi;
        }
        else
        {
            if (diamondUI != null && diamondUI.GemSprite != null) gemImage.sprite = diamondUI.GemSprite;
            gemImage.color = Color.white;
        }
        pillScale = 1f;
        if (both)
        {
            float cx = RowHalfW + RowHalfGap;
            SizeVideo(RowHalfW * 2f, "FREE", "WATCH VIDEO");
            videoBtn.Rect.anchoredPosition = new Vector2(-cx, RowY);
            orRow.anchoredPosition = new Vector2(0f, RowY);
            pricePill.rectTransform.sizeDelta = new Vector2(RowHalfW * 2f, 150f);
            pricePill.rectTransform.anchoredPosition = new Vector2(cx, RowY);
            // "(gem) 75" centred over "USE DIAMONDS" - the same two-line shape as the video button
            priceLabel.gameObject.SetActive(false);
            priceSub.gameObject.SetActive(true);
            priceGem.rectTransform.sizeDelta = new Vector2(62f, 62f);
            priceGem.rectTransform.anchoredPosition = new Vector2(-40f, 18f);
            priceText.rectTransform.anchoredPosition = new Vector2(-2f, 20f);
            priceText.fontSize = 62f;
            haveText.rectTransform.anchoredPosition = new Vector2(cx, RowY - 110f);
            haveText.fontSize = 32f;
        }
        else
        {
            // one button: the same row height as Both, so the ring keeps its clear gap here too
            SizeVideo(580f, "REVIVE FREE", "WATCH A SHORT VIDEO");
            videoBtn.Rect.anchoredPosition = new Vector2(0f, RowY);
            pricePill.rectTransform.sizeDelta = new Vector2(440f, 140f);
            pricePill.rectTransform.anchoredPosition = new Vector2(0f, RowY);
            priceLabel.gameObject.SetActive(true);
            priceSub.gameObject.SetActive(false);
            priceGem.rectTransform.sizeDelta = new Vector2(66f, 66f);
            priceGem.rectTransform.anchoredPosition = new Vector2(72f, 0f);
            priceText.rectTransform.anchoredPosition = new Vector2(114f, 2f);
            priceText.fontSize = 64f;
            haveText.rectTransform.anchoredPosition = new Vector2(0f, RowY - 112f);
            haveText.fontSize = 40f;
        }
    }

    // the video button at a width: its label / sub boxes follow, so short words stay big and long ones shrink inside it
    void SizeVideo(float w, string label, string sub)
    {
        videoBtn.Rect.sizeDelta = new Vector2(w, 150f);
        videoBtn.SetLabel(label);
        videoBtn.ReadySub = sub;
        RectTransform l = videoBtn.Label.rectTransform, s = videoBtn.Sub.rectTransform;
        l.sizeDelta = new Vector2(w - l.anchoredPosition.x - 24f, l.sizeDelta.y);
        s.sizeDelta = new Vector2(w - s.anchoredPosition.x - 24f, s.sizeDelta.y);
    }

    float pillScale = 1f;

    void UpdateOffer()
    {
        if (videoPlaying) return;   // the ring holds while the video plays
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
        pricePill.rectTransform.localScale = Vector3.one * (pillScale * (1f + (pay == Pay.Both ? 0f : 0.025f * beat)));
        skipText.alpha = Mathf.Lerp(0.45f, 0.8f, beat);

        if (left <= 0f) { Decline(); return; }
        if (stateT < LockOut) return;
        bool tapped = Input.GetMouseButtonDown(0);
        Vector2 pos = Input.mousePosition;
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) { tapped = true; pos = Input.GetTouch(0).position; }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) { if (pay == Pay.Video) AcceptVideo(); else Accept(); return; }
        if (Input.GetKeyDown(KeyCode.V) && pay != Pay.Diamonds) { AcceptVideo(); return; }
        if (!tapped) return;
        bool onCard = RectTransformUtility.RectangleContainsScreenPoint(card, pos, null);
        float pad = pay == Pay.Both ? 10f : 20f;
        bool onVideo = pay != Pay.Diamonds && Near(videoBtn.Rect, pos, pad);
        bool onPrice = pay != Pay.Video && Near(pricePill.rectTransform, pos, pad);
        switch (pay)
        {
            case Pay.Diamonds: if (onCard) Accept(); else Decline(); break;
            case Pay.Video: if (onVideo || onCard) AcceptVideo(); else Decline(); break;
            default:   // both: each button takes its own; the rest of the card does nothing (no wrong choice by a near miss)
                if (onVideo) AcceptVideo();
                else if (onPrice) Accept();
                else if (!onCard) Decline();
                break;
        }
    }

    static bool Near(RectTransform r, Vector2 screen, float pad)
    {
        if (!r.gameObject.activeInHierarchy || !RectTransformUtility.ScreenPointToLocalPointInRectangle(r, screen, null, out Vector2 lp)) return false;
        Rect rc = r.rect;
        return lp.x >= rc.xMin - pad && lp.x <= rc.xMax + pad && lp.y >= rc.yMin - pad && lp.y <= rc.yMax + pad;
    }

    /// <summary>3.15: plays a rewarded video and revives for free when it is watched to the end (also called by tests).
    /// Closed early: the normal game over comes up.</summary>
    public void AcceptVideo()
    {
        if (videoPlaying || state != State.Offer || pay == Pay.Diamonds) return;
        if (!Ads.RewardedReady) { videoBtn.Click(); return; }   // grey: a shake, nothing else
        videoPlaying = true;
        videoBtn.Busy = true;
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiTap);
        Ads.Offer("revive", "accepted_video");
        Ads.ShowRewarded("revive", earned =>
        {
            videoPlaying = false;
            if (videoBtn != null) videoBtn.Busy = false;
            if (state != State.Offer) return;
            if (earned && Revive(false)) { Ads.Offer("revive", "earned"); return; }
            Ads.Offer("revive", "closed_early");
            // closed before the reward: back to the card, the ring carries on from where it paused - the diamonds (or
            // another try once a new video loads) are still there; the ring running out ends it as usual
            if (!earned && stateT < Mathf.Max(1f, P.reviveOfferSeconds) - 0.75f) return;
            Decline();
        });
    }

    void Decline()
    {
        GameAudio.Play(Sfx.UiBack);
        Hide(true);
        if (seq != null) seq.HoldOverlay = false;   // the normal game over comes up
    }

    /// <summary>Pays and revives now (also called by tests). False when the run cannot be revived.</summary>
    public bool Accept() => Revive(true);

    bool Revive(bool withDiamonds)
    {
        if (!runner.IsGameOver || lastSeg == null || lastSeg.cubes.Count == 0 || lastSeg.cubes[0] == null) return false;
        if (withDiamonds && !SpendDiamonds(price)) { Decline(); return false; }
        if (withDiamonds && pay != Pay.Diamonds) Ads.Offer("revive", "paid_diamonds");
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
        Debug.Log($"[Revive312] revive {revivesThisRun} for {(withDiamonds ? price + " diamonds" : "a video")}: leg {lastSeg.serial}, face {side}");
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
        Transform ct = blendCam.transform;
        Vector3 toPos = ct.position; Quaternion toRot = ct.rotation;
        if (blendT == 0f)
        {
            // a bigger change of angle / place (the rig now opens on the runner's own shot, 2026-12-07) gets a little longer
            float ang = Quaternion.Angle(blendFromRot, toRot);
            float far = Vector3.ProjectOnPlane(toPos - blendFromPos, toRot * Vector3.forward).magnitude / Mathf.Max(1f, 2f * blendCam.orthographicSize);
            blendDur = Mathf.Lerp(CamBlendSeconds, CamBlendMaxSeconds, Mathf.Max(Mathf.InverseLerp(20f, 120f, ang), Mathf.InverseLerp(0.5f, 2f, far)));
        }
        blendT += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(blendT / blendDur);
        if (k >= 1f) { blendT = -1f; return; }
        float e = k * k * (3f - 2f * k);
        // orbit the point each shot looks at (at the runner's depth), so a change of angle does not cut inside and lose the runner
        Vector3 run = runner.transform.position;
        Vector3 fFrom = blendFromRot * Vector3.forward, fTo = toRot * Vector3.forward;
        float dFrom = Vector3.Dot(run - blendFromPos, fFrom), dTo = Vector3.Dot(run - toPos, fTo);
        Vector3 focus = Vector3.LerpUnclamped(blendFromPos + fFrom * dFrom, toPos + fTo * dTo, e);
        Quaternion rot = Quaternion.SlerpUnclamped(blendFromRot, toRot, e);
        ct.SetPositionAndRotation(focus - rot * Vector3.forward * Mathf.LerpUnclamped(dFrom, dTo, e), rot);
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
        // "REVIVE  (gem) 75" as one centred group: the word ends 15 px before the gem, the price starts 9 px after it
        var label = NewText(pricePill.rectTransform, "Label", big, 58f, new Color(0.13f, 0.09f, 0.04f), new Vector2(24f, 2f), new Vector2(260f, 120f));
        label.rectTransform.pivot = new Vector2(1f, 0.5f);
        label.alignment = TextAlignmentOptions.Right;
        label.text = "REVIVE";
        priceLabel = label;
        var pg = NewImage(pricePill.rectTransform, "Gem", null, Color.white);
        priceGem = pg;
        pg.preserveAspect = true; pg.rectTransform.sizeDelta = new Vector2(66f, 66f); pg.rectTransform.anchoredPosition = new Vector2(72f, 0f);
        priceText = NewText(pricePill.rectTransform, "Cost", big, 64f, new Color(0.13f, 0.09f, 0.04f), new Vector2(114f, 2f), new Vector2(110f, 120f));
        priceText.rectTransform.pivot = new Vector2(0f, 0.5f);
        priceText.alignment = TextAlignmentOptions.Left;
        priceSub = NewText(pricePill.rectTransform, "Sub", small, 24f, new Color(0.13f, 0.09f, 0.04f, 0.78f), new Vector2(0f, -40f), new Vector2(360f, 36f));
        priceSub.text = "USE DIAMONDS";
        priceSub.characterSpacing = 4f;
        priceSub.fontStyle = FontStyles.Bold;
        priceSub.gameObject.SetActive(false);

        haveText = NewText(card, "Have", small, 40f, pale, new Vector2(0f, -315f), new Vector2(700f, 70f));

        // 3.15 ads: the free revive by video (green, the look every video offer in the game shares)
        videoBtn = AdButton.Create(card, "ReviveVideo", new Vector2(580f, 150f), big, small, "REVIVE FREE");
        videoBtn.Rect.anchoredPosition = new Vector2(0f, -200f);

        // the OR disc in the gap between the two buttons (over both edges, drawn last)
        orRow = new GameObject("Or", typeof(RectTransform)).GetComponent<RectTransform>();
        orRow.SetParent(card, false);
        orRow.sizeDelta = new Vector2(76f, 76f);
        var orRim = NewImage(orRow, "Rim", pillSprite, new Color(1f, 1f, 1f, 0.9f));
        orRim.type = Image.Type.Sliced;
        orRim.rectTransform.sizeDelta = new Vector2(76f, 76f);
        var orDisc = NewImage(orRow, "Disc", pillSprite, new Color(0.09f, 0.1f, 0.2f, 1f));
        orDisc.type = Image.Type.Sliced;
        orDisc.rectTransform.sizeDelta = new Vector2(66f, 66f);
        var or = NewText(orRow, "Label", small, 26f, Color.white, new Vector2(0f, 1f), new Vector2(76f, 40f));
        or.text = "OR";
        or.characterSpacing = 2f;
        or.fontStyle = FontStyles.Bold;
        orRow.gameObject.SetActive(false);
        videoBtn.gameObject.SetActive(false);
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
