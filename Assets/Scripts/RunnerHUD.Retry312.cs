using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The 3.12 death screen's look (RunnerHUD.UseRetryLayout; the layout itself - MENU top-left, TAP TO RESTART in the thumb
/// zone - is in RunnerHUD.cs). Research-led, for "one more try":
///   * the run in one glance: the level line ("LEVEL 6 · BLOSSOM VALE"), the score counting up in the game's font, BEST or
///     a gold NEW BEST, the near-miss line;
///   * the goal gradient, made visible: a journey strip shows how far this run got through its level, your record on it,
///     how many legs are left to the next world and the coins that open with it - "almost there" is the strongest reason
///     to tap again. Beating the record lights it up as the bar passes the old mark. An ENDLESS run shows the level's three
///     stars (JourneyStars) on the same strip instead, so the map's replay goals follow you into the run;
///   * everything enters in a short stagger (under a second) and never blocks the tap.
/// Coins and diamonds keep their rows (RunnerHUD), drawn here in the game's font.
/// </summary>
public partial class RunnerHUD
{
    /// <summary>Height of the coin / diamond rows on the game-over screen (the 3.12 look lifts them).</summary>
    float rowY = -240f;

    TMP_FontAsset rFont, rLabelFont;
    TextMeshProUGUI rLevel, rScore, rBest, rNear, rCoin, rGem;
    Image rBestGlow;
    int shownScoreR = -1;
    bool retryNewBest;

    // journey strip
    const float JY = -238f, BarX0 = -372f, BarW = 690f, BarH = 26f;
    RectTransform jRoot, jBar, jFill, jHead, jBestMark;
    CanvasGroup jGroup;
    Image jFillImg, jHeadImg, jLock, jCoin, jBg;
    Image[] jStars;
    TextMeshProUGUI jLeft, jRight, jCaption, jReward;
    float jTarget, jBest, jFlash;
    bool jEndless, jNewRecord, jPassed, jFinal;
    float[] jStarAt = new float[3];
    bool[] jStarWas = new bool[3];
    int jStarsBefore;
    CheckpointSet jSet;
    // the furthest leg before this run (JourneyProgressProbe raises JourneyProgress.Furthest as the run goes)
    int furthestBefore = -1;
    bool runLive;

    static readonly Color RGold = new Color(1f, 0.79f, 0.27f, 1f);
    static readonly Color RInk = new Color(0.13f, 0.08f, 0.02f, 1f);

    void TrackRunStart()
    {
        bool live = !runner.IsWaitingToStart && !runner.IsGameOver;
        if (live && !runLive) furthestBefore = JourneyProgress.Furthest;
        runLive = live;
    }

    void BuildRetryLook(TMP_FontAsset font, TMP_FontAsset labelFont)
    {
        rFont = font != null ? font : labelFont;
        rLabelFont = labelFont != null ? labelFont : font;
        Transform p = gameOverPanel.transform;
        finalScoreText.gameObject.SetActive(false);
        bestText.gameObject.SetActive(false);
        nearMissText.gameObject.SetActive(false);
        rowY = -64f;

        rLevel = NewTmp(p, "LevelLine", rLabelFont, 30f, new Color(1f, 1f, 1f, 0.72f));
        Place(rLevel.rectTransform, new Vector2(0f, 440f), new Vector2(1000f, 50f));
        rLevel.characterSpacing = 10f;
        rScore = NewTmp(p, "Score", rFont, 230f, Color.white);
        Place(rScore.rectTransform, new Vector2(0f, 282f), new Vector2(1000f, 260f));
        rBestGlow = new GameObject("BestGlow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        rBestGlow.transform.SetParent(p, false);
        rBestGlow.sprite = MenuIcons.SoftPill;
        rBestGlow.raycastTarget = false;
        rBestGlow.color = new Color(RGold.r, RGold.g, RGold.b, 0f);
        Place(rBestGlow.rectTransform, new Vector2(0f, 120f), new Vector2(560f, 140f));
        rBest = NewTmp(p, "Best", rFont, 48f, new Color(1f, 1f, 1f, 0.72f));
        Place(rBest.rectTransform, new Vector2(0f, 120f), new Vector2(900f, 70f));
        rBest.characterSpacing = 5f;
        rNear = NewTmp(p, "NearMiss", rLabelFont, 32f, new Color(1f, 0.9f, 0.6f, 1f));
        Place(rNear.rectTransform, new Vector2(0f, 54f), new Vector2(1000f, 50f));
        rNear.characterSpacing = 2f;

        // the coin count in the game's font (the legacy Text keeps its value and fade; this mirrors it)
        coinCountText.enabled = false;
        rCoin = CountTwin(coinRow, new Color(1f, 0.93f, 0.7f, 1f));

        BuildJourneyStrip(p);
    }

    TextMeshProUGUI CountTwin(RectTransform row, Color c)
    {
        var t = NewTmp(row, "CountTMP", rFont, 66f, c);
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0f, 0.5f);
        r.anchoredPosition = new Vector2(-5f, 4f);
        r.sizeDelta = new Vector2(300f, 100f);
        t.alignment = TextAlignmentOptions.Left;
        return t;
    }

    Image Img(Transform parent, string name, Sprite s, Color c)
    {
        var i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(parent, false);
        i.sprite = s;
        i.color = c;
        i.raycastTarget = false;
        return i;
    }

    void BuildJourneyStrip(Transform p)
    {
        jRoot = new GameObject("JourneyStrip", typeof(RectTransform)).GetComponent<RectTransform>();
        jRoot.SetParent(p, false);
        Place(jRoot, new Vector2(0f, JY), new Vector2(900f, 206f));
        jGroup = jRoot.gameObject.AddComponent<CanvasGroup>();
        jGroup.blocksRaycasts = false;
        jGroup.interactable = false;

        jBg = Img(jRoot, "Glass", MenuIcons.Pill, new Color(0.03f, 0.04f, 0.1f, 0.62f));
        jBg.type = Image.Type.Sliced;
        jBg.pixelsPerUnitMultiplier = 32f / 44f;
        Place(jBg.rectTransform, Vector2.zero, new Vector2(900f, 206f));

        jLeft = NewTmp(jRoot, "From", rLabelFont, 28f, RGold);
        Place(jLeft.rectTransform, new Vector2(-170f, 62f), new Vector2(420f, 44f));
        jLeft.alignment = TextAlignmentOptions.Left;
        jLeft.characterSpacing = 6f;
        jRight = NewTmp(jRoot, "To", rLabelFont, 28f, new Color(1f, 1f, 1f, 0.85f));
        Place(jRight.rectTransform, new Vector2(170f, 62f), new Vector2(420f, 44f));
        jRight.alignment = TextAlignmentOptions.Right;
        jRight.characterSpacing = 6f;
        jRight.enableAutoSizing = true;
        jRight.fontSizeMin = 18f;
        jRight.fontSizeMax = 28f;

        jBar = new GameObject("Bar", typeof(RectTransform)).GetComponent<RectTransform>();
        jBar.SetParent(jRoot, false);
        Place(jBar, new Vector2(0f, 6f), new Vector2(900f, 60f));
        Image track = Img(jBar, "Track", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.13f));
        track.type = Image.Type.Sliced;
        track.pixelsPerUnitMultiplier = 32f / 13f;
        RectTransform tr = track.rectTransform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
        tr.pivot = new Vector2(0f, 0.5f);
        tr.anchoredPosition = new Vector2(BarX0, 0f);
        tr.sizeDelta = new Vector2(BarW, BarH);
        jFillImg = Img(jBar, "Fill", MenuIcons.Pill, RGold);
        jFillImg.type = Image.Type.Sliced;
        jFillImg.pixelsPerUnitMultiplier = 32f / 13f;
        jFill = jFillImg.rectTransform;
        jFill.anchorMin = jFill.anchorMax = new Vector2(0.5f, 0.5f);
        jFill.pivot = new Vector2(0f, 0.5f);
        jFill.anchoredPosition = new Vector2(BarX0, 0f);
        jFill.sizeDelta = new Vector2(0f, BarH);

        // your record on this stretch: a white notch
        Image mark = Img(jBar, "Record", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.9f));
        mark.type = Image.Type.Sliced;
        mark.pixelsPerUnitMultiplier = 32f / 4f;
        jBestMark = mark.rectTransform;
        jBestMark.anchorMin = jBestMark.anchorMax = new Vector2(0.5f, 0.5f);
        jBestMark.sizeDelta = new Vector2(8f, 46f);

        jHeadImg = Img(jBar, "Head", MenuIcons.SoftPill, new Color(1f, 0.95f, 0.75f, 0f));
        jHead = jHeadImg.rectTransform;
        jHead.anchorMin = jHead.anchorMax = new Vector2(0.5f, 0.5f);
        jHead.sizeDelta = new Vector2(70f, 70f);

        jLock = Img(jBar, "Lock", MenuIcons.Lock, Color.white);
        Place(jLock.rectTransform, new Vector2(BarX0 + BarW + 40f, 2f), new Vector2(44f, 44f));

        jStars = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            jStars[i] = Img(jBar, "Star" + (i + 1), JourneyIcons.Star, new Color(1f, 1f, 1f, 0.25f));
            jStars[i].rectTransform.sizeDelta = new Vector2(52f, 52f);
        }

        jCaption = NewTmp(jRoot, "Caption", rLabelFont, 30f, Color.white);
        Place(jCaption.rectTransform, new Vector2(-150f, -56f), new Vector2(500f, 44f));
        jCaption.alignment = TextAlignmentOptions.Left;
        jCaption.characterSpacing = 3f;
        jReward = NewTmp(jRoot, "Reward", rFont, 32f, RGold);
        Place(jReward.rectTransform, new Vector2(204f, -56f), new Vector2(300f, 44f));
        jReward.alignment = TextAlignmentOptions.Right;
        jCoin = Img(jRoot, "Coin", MenuIcons.Coin, Color.white);
        Place(jCoin.rectTransform, new Vector2(BarX0 + BarW + 40f, -56f), new Vector2(42f, 42f));

        jRoot.gameObject.SetActive(false);
    }

    // The game-over panel has just come up (RunnerHUD.UpdateGameOver): fill in this run.
    void RetryPanelShown(int prevBest, bool newBest)
    {
        if (rScore == null) return;
        retryNewBest = newBest;
        shownScoreR = -1;
        rScore.text = "0";
        if (newBest) rBest.text = "NEW BEST!";
        else if (prevBest > 0) rBest.SetText("BEST  {0}", prevBest);
        else rBest.text = "";
        rBest.color = newBest ? RGold : Color.white;
        rNear.text = nearMissText.text;
        rBestGlow.color = new Color(RGold.r, RGold.g, RGold.b, 0f);
        FillJourney(prevBest);
    }

    static string NameOf(CheckpointSet set, int level)
    {
        if (set == null || level < 1 || level > set.checkpoints.Count) return "LEVEL " + level;
        CheckpointProfile p = set.checkpoints[level - 1];
        return p != null && !string.IsNullOrEmpty(p.displayName) ? p.displayName.ToUpperInvariant() : "LEVEL " + level;
    }

    void FillJourney(int prevBest)
    {
        if (jSet == null) { var dir = FindFirstObjectByType<LookTransitionDirector>(); jSet = dir != null ? dir.checkpoints : null; }
        int count = jSet != null ? jSet.Count : 0;
        jEndless = EndlessRun.Active;
        jNewRecord = jPassed = jFinal = false;
        jFlash = 0f;
        bool show = count > 0 && generator != null;
        jRoot.gameObject.SetActive(show);
        if (!show) { rLevel.text = ""; return; }

        for (int i = 0; i < 3; i++) { jStars[i].gameObject.SetActive(jEndless); jStarWas[i] = false; }
        jLock.gameObject.SetActive(!jEndless);
        jBar.gameObject.SetActive(true);

        if (jEndless)
        {
            int lvl = Mathf.Clamp(EndlessRun.Level, 1, count);
            rLevel.text = "ENDLESS  ·  " + NameOf(jSet, lvl);
            int t3 = JourneyStars.Threshold(jSet, lvl, 3);
            jTarget = Mathf.Clamp01(score / (float)t3);
            jBest = Mathf.Clamp01(prevBest / (float)t3);
            jStarsBefore = JourneyStars.For(jSet, lvl, prevBest);
            for (int i = 0; i < 3; i++)
            {
                jStarAt[i] = JourneyStars.Threshold(jSet, lvl, i + 1) / (float)t3;
                jStars[i].rectTransform.anchorMin = jStars[i].rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                jStars[i].rectTransform.anchoredPosition = new Vector2(BarX0 + BarW * jStarAt[i], 0f);
                jStarWas[i] = i < jStarsBefore;
                jStars[i].color = jStarWas[i] ? RGold : new Color(1f, 1f, 1f, 0.3f);
            }
            jLeft.text = "STARS";
            jRight.SetText("ENDLESS BEST {0}", Mathf.Max(prevBest, score));
            int top = Mathf.Max(prevBest, score);
            int next = JourneyStars.NextThreshold(jSet, lvl, top);
            int now = JourneyStars.For(jSet, lvl, top);
            if (now > jStarsBefore) jCaption.text = now == 3 ? "ALL THREE STARS!" : "NEW STAR!";
            else if (next == 0) jCaption.text = "ALL THREE STARS";
            else jCaption.SetText("{0} MORE FOR THE NEXT STAR", next - score);
            jCaption.color = now > jStarsBefore ? RGold : Color.white;
            jReward.text = "";
            jCoin.gameObject.SetActive(false);
            return;
        }

        int s = generator.Score;
        int level = 1;
        for (int k = 1; k <= count; k++) if (jSet.NominalLeg(k) <= s) level = k;
        rLevel.text = "LEVEL " + level + "  ·  " + NameOf(jSet, level);
        jLeft.SetText("LEVEL {0}", level);
        if (level >= count)
        {
            // the last world: no door ahead, so the bar races your own record in it
            int a0 = jSet.NominalLeg(level);
            int rec = Mathf.Max(0, (furthestBefore >= 0 ? furthestBefore : JourneyProgress.Furthest) - a0);
            int run = Mathf.Max(0, s - a0);
            float span = Mathf.Max(2f * JourneyStars.LevelLength(jSet, level), Mathf.Max(rec, run) * 1.25f);
            jTarget = Mathf.Clamp01(run / span);
            jBest = Mathf.Clamp01(rec / span);
            jNewRecord = run > rec && rec > 0;
            jLock.gameObject.SetActive(false);
            jRight.text = "THE LAST WORLD";
            if (jNewRecord) jCaption.SetText("NEW RECORD  ·  {0} IN", run);
            else if (rec > run) jCaption.SetText("{0} TO BEAT YOUR RECORD", rec - run);
            else jCaption.text = "HOW FAR CAN YOU GO?";
            jCaption.color = jNewRecord ? RGold : Color.white;
            jReward.text = "";
            jCoin.gameObject.SetActive(false);
            return;
        }
        int a = jSet.NominalLeg(level), b = jSet.NominalLeg(level + 1);
        float len = Mathf.Max(1, b - a);
        bool cleared = SaveSystem.RealHighestCheckpoint > level;   // its door was open before this run
        int before = furthestBefore >= 0 ? furthestBefore : JourneyProgress.Furthest;
        jTarget = Mathf.Clamp01((s - a) / len);
        jBest = cleared ? 1f : Mathf.Clamp01((before - a) / len);
        jNewRecord = !cleared && jTarget > jBest + 0.001f && jBest > 0.001f;
        jRight.text = NameOf(jSet, level + 1);
        int pct = Mathf.FloorToInt(jTarget * 100f), toGo = Mathf.Max(1, b - s);
        if (cleared) jCaption.SetText("{0}% THROUGH  ·  REPLAY", pct);
        else if (jNewRecord) jCaption.SetText("NEW RECORD  ·  {0} TO GO", toGo);
        else if (jTarget >= 0.75f) jCaption.SetText("ALMOST THERE  ·  {0} TO GO", toGo);
        else jCaption.SetText("{0}%  ·  {1} TO GO", pct, toGo);
        jCaption.color = jNewRecord || jTarget >= 0.75f ? RGold : Color.white;
        jLock.color = cleared ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
        jReward.text = cleared ? "" : "+" + ChUI.N(SaveSystem.LevelUnlockReward);
        jCoin.gameObject.SetActive(!cleared);
    }

    static float RBackOut(float x) { x = Mathf.Clamp01(x); const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f); }

    // Per frame while the panel is up (from UpdateRetryPrompt): the stagger, the count-up, the strip filling.
    void UpdateRetryLook()
    {
        if (rScore == null) return;
        float t = overlayT;

        float appear = EaseOut(t / 0.35f);
        int shown = Mathf.RoundToInt(score * EaseOut(t / 0.55f));
        if (shown != shownScoreR) { shownScoreR = shown; rScore.SetText("{0}", shown); }
        float punch = t > 0.55f && t < 0.8f ? 1f + 0.08f * Mathf.Sin((t - 0.55f) / 0.25f * Mathf.PI) : 1f;
        float sc = Mathf.Lerp(0.75f, 1f, appear) * punch;
        rScore.rectTransform.localScale = new Vector3(sc, sc, 1f);
        rScore.alpha = appear;
        rLevel.alpha = 0.72f * EaseOut((t - 0.05f) / 0.4f);

        float kb = EaseOut((t - 0.45f) / 0.35f);
        if (retryNewBest)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5f);
            float bs = Mathf.LerpUnclamped(0.4f, 1f, RBackOut((t - 0.45f) / 0.35f)) * (1f + 0.04f * pulse);
            rBest.rectTransform.localScale = new Vector3(bs, bs, 1f);
            rBest.alpha = kb;
            rBestGlow.color = new Color(RGold.r, RGold.g, RGold.b, kb * (0.22f + 0.18f * pulse));
        }
        else
        {
            rBest.rectTransform.localScale = Vector3.one;
            rBest.alpha = 0.72f * kb;
        }
        rNear.alpha = EaseOut((t - 0.6f) / 0.35f);

        if (rCoin != null)
        {
            if (rCoin.text != coinCountText.text) rCoin.text = coinCountText.text;
            rCoin.alpha = coinCountText.color.a;
        }
        if (gemRow != null && rGem == null) { gemCountText.enabled = false; rGem = CountTwin(gemRow, new Color(0.72f, 0.94f, 1f, 1f)); }
        if (rGem != null)
        {
            if (rGem.text != gemCountText.text) rGem.text = gemCountText.text;
            rGem.alpha = gemCountText.color.a;
        }

        UpdateJourneyStrip(t);
    }

    void UpdateJourneyStrip(float t)
    {
        if (jRoot == null || !jRoot.gameObject.activeSelf) return;
        float appear = EaseOut((t - 0.3f) / 0.4f);
        jGroup.alpha = appear;
        jRoot.anchoredPosition = new Vector2(0f, JY - (1f - appear) * 36f);
        jCaption.alpha = EaseOut((t - 1.05f) / 0.3f);
        jReward.alpha = jCaption.alpha;
        if (jFinal) return;

        // the fill runs out to this run's reach; passing your record flashes it
        float f = jTarget * EaseOut((t - 0.55f) / 0.9f);
        float w = BarW * f;
        jFill.sizeDelta = new Vector2(f > 0.0005f ? Mathf.Max(BarH, w) : 0f, BarH);
        jHead.anchoredPosition = new Vector2(BarX0 + Mathf.Max(BarH * 0.5f, w), 0f);
        float hp = 0.5f + 0.5f * Mathf.Sin(t * 6f);
        jHeadImg.color = new Color(1f, 0.95f, 0.75f, f > 0.0005f ? 0.35f + 0.25f * hp + 0.4f * jFlash : 0f);
        jHead.localScale = Vector3.one * (1f + 0.5f * jFlash);

        bool showMark = jBest > 0.005f && jBest < 0.995f;
        jBestMark.gameObject.SetActive(showMark);
        if (showMark) jBestMark.anchoredPosition = new Vector2(BarX0 + BarW * jBest, 0f);
        if (jNewRecord && !jPassed && f > jBest)
        {
            jPassed = true;
            jFlash = 1f;
            MenuFeedback.Light();
            GameAudio.Play(Sfx.Tick, 0.5f, 1.25f);
        }
        jFlash = Mathf.MoveTowards(jFlash, 0f, Time.unscaledDeltaTime * 2.2f);
        jFillImg.color = Color.Lerp(RGold, new Color(1f, 0.97f, 0.85f, 1f), jFlash);

        if (jEndless)
        {
            for (int i = 0; i < 3; i++)
            {
                bool on = f + 0.0001f >= jStarAt[i] || i < jStarsBefore;
                if (on && !jStarWas[i]) { jStarWas[i] = true; MenuFeedback.Light(); GameAudio.Play(Sfx.Tick, 0.5f, 1.1f + 0.15f * i); }
                jStars[i].color = jStarWas[i] ? RGold : new Color(1f, 1f, 1f, 0.3f);
                float ss = jStarWas[i] && i >= jStarsBefore ? 1f + 0.25f * Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01((t - 1.2f) * 2f) * Mathf.PI)) : 1f;
                jStars[i].rectTransform.localScale = new Vector3(ss, ss, 1f);
            }
        }
        else
        {
            // the door ahead breathes when you were close
            float near = Mathf.InverseLerp(0.6f, 1f, jTarget);
            float lp = 1f + 0.08f * near * Mathf.Sin(t * 4f);
            jLock.rectTransform.localScale = new Vector3(lp, lp, 1f);
        }
    }
}
