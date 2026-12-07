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
/// 3.15, a normal run in any level but the last: the big number is the share of the level done ("64%", counting up) with
/// "OF THE WAY TO NEON SHORE" under it, the record line ("NEW RECORD!" / "RECORD 71%  ·  ONLY 7% SHORT") and the score
/// small - progress toward the next world is what brings a player back, a raw score is not. Endless shows five stars.
/// Coins and diamonds keep their rows (RunnerHUD), drawn here in the game's font.
/// </summary>
public partial class RunnerHUD
{
    /// <summary>Height of the coin / diamond rows on the game-over screen (the 3.12 look lifts them).</summary>
    float rowY = -240f;

    TMP_FontAsset rFont, rLabelFont;
    TextMeshProUGUI rLevel, rScore, rBest, rNear, rCoin, rGem, rTo;
    int retryPct = -1;   // 3.15: the share of the level done, shown as the big number (-1 = the score)
    Image rBestGlow;
    int shownScoreR = -1;
    bool retryNewBest;

    // journey strip
    const float JY = -238f, BarX0 = -372f, BarW = 690f, BarH = 26f;
    RectTransform jRoot, jBar, jFill, jHead, jBestMark, jBestFill;
    TextMeshProUGUI jBestTag;
    static readonly Color JBestGrey = new Color(0.4f, 0.42f, 0.49f, 1f);   // the best run's bar (this run's is gold)
    CanvasGroup jGroup;
    Image jFillImg, jHeadImg, jLock, jCoin, jBg;
    Image[] jStars;
    TextMeshProUGUI jLeft, jRight, jCaption, jReward;
    float jTarget, jBest, jFlash;
    bool jEndless, jNewRecord, jPassed, jFinal;
    float[] jStarAt = new float[5];
    bool[] jStarWas = new bool[5];
    int jStarCount = 3;
    int jStarsBefore;
    CheckpointSet jSet;
    // the furthest leg before this run (JourneyProgressProbe raises JourneyProgress.Furthest as the run goes)
    int furthestBefore = -1;
    bool runLive;

    // ---- ads (AdsRun315, 3.15): the x2 COINS button sits between the journey strip and TAP TO RESTART ----
    /// <summary>How far TAP TO RESTART moves down (reference pixels) while the x2 COINS button is up.</summary>
    [System.NonSerialized] public float retryDrop;
    /// <summary>The death screen's coin row (coins fly into it when they are doubled).</summary>
    public RectTransform GameOverCoinRow => coinRow;
    /// <summary>Sets the number on the death screen's coin row (the run's coins, doubled by a video).</summary>
    public void SetGameOverCoins(int n) { if (coinCountText != null) coinCountText.text = n.ToString(); }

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
        rTo = NewTmp(p, "ToNext", rLabelFont, 32f, new Color(1f, 1f, 1f, 0.82f));
        Place(rTo.rectTransform, new Vector2(0f, 166f), new Vector2(1000f, 50f));
        rTo.characterSpacing = 6f;
        rTo.enableAutoSizing = true; rTo.fontSizeMin = 22f; rTo.fontSizeMax = 32f;
        rTo.gameObject.SetActive(false);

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
        Place(jLeft.rectTransform, new Vector2(-170f, 72f), new Vector2(420f, 44f));   // up a little: the BEST tag sits over the bar
        jLeft.alignment = TextAlignmentOptions.Left;
        jLeft.characterSpacing = 6f;
        jRight = NewTmp(jRoot, "To", rLabelFont, 28f, new Color(1f, 1f, 1f, 0.85f));
        Place(jRight.rectTransform, new Vector2(170f, 72f), new Vector2(420f, 44f));
        jRight.alignment = TextAlignmentOptions.Right;
        jRight.characterSpacing = 6f;
        jRight.enableAutoSizing = true;
        jRight.fontSizeMin = 18f;
        jRight.fontSizeMax = 28f;

        jBar = new GameObject("Bar", typeof(RectTransform)).GetComponent<RectTransform>();
        jBar.SetParent(jRoot, false);
        Place(jBar, new Vector2(0f, 6f), new Vector2(900f, 60f));
        Image track = Img(jBar, "Track", MenuIcons.Pill, new Color(0.01f, 0.015f, 0.05f, 0.85f));   // near black: the grey best reads on it (a white tint looked as grey as the best in linear space)
        track.type = Image.Type.Sliced;
        track.pixelsPerUnitMultiplier = 32f / 13f;
        RectTransform tr = track.rectTransform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
        tr.pivot = new Vector2(0f, 0.5f);
        tr.anchoredPosition = new Vector2(BarX0, 0f);
        tr.sizeDelta = new Vector2(BarW, BarH);
        // your best on this stretch: a dark grey bar under this run's gold one (the best run's ghost), so "how far now" and
        // "how far ever" read at a glance; the white notch + BEST tag mark where it ends
        Image bestFill = Img(jBar, "BestFill", MenuIcons.Pill, JBestGrey);
        bestFill.type = Image.Type.Sliced;
        bestFill.pixelsPerUnitMultiplier = 32f / 13f;
        jBestFill = bestFill.rectTransform;
        jBestFill.anchorMin = jBestFill.anchorMax = new Vector2(0.5f, 0.5f);
        jBestFill.pivot = new Vector2(0f, 0.5f);
        jBestFill.anchoredPosition = new Vector2(BarX0, 0f);
        jBestFill.sizeDelta = new Vector2(0f, BarH);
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
        // its name: the fill is this run, the notch is your best (as on the map's flag and the level card)
        jBestTag = NewTmp(jBar, "BestTag", rLabelFont, 19f, new Color(1f, 1f, 1f, 0.9f));
        RectTransform bt = jBestTag.rectTransform;
        bt.anchorMin = bt.anchorMax = new Vector2(0.5f, 0.5f);
        bt.sizeDelta = new Vector2(110f, 24f);
        jBestTag.alignment = TextAlignmentOptions.Center;
        jBestTag.characterSpacing = 5f;
        jBestTag.text = "BEST";

        jHeadImg = Img(jBar, "Head", MenuIcons.SoftPill, new Color(1f, 0.95f, 0.75f, 0f));
        jHead = jHeadImg.rectTransform;
        jHead.anchorMin = jHead.anchorMax = new Vector2(0.5f, 0.5f);
        jHead.sizeDelta = new Vector2(70f, 70f);

        jLock = Img(jBar, "Lock", MenuIcons.Lock, Color.white);
        Place(jLock.rectTransform, new Vector2(BarX0 + BarW + 40f, 2f), new Vector2(44f, 44f));

        jStarCount = Mathf.Clamp(JourneyStars.Max, 1, 5);
        jStars = new Image[jStarCount];
        for (int i = 0; i < jStarCount; i++)
        {
            jStars[i] = Img(jBar, "Star" + (i + 1), JourneyIcons.Star, new Color(1f, 1f, 1f, 0.25f));
            jStars[i].rectTransform.sizeDelta = jStarCount > 3 ? new Vector2(46f, 46f) : new Vector2(52f, 52f);
        }

        jCaption = NewTmp(jRoot, "Caption", rLabelFont, 30f, Color.white);
        Place(jCaption.rectTransform, new Vector2(-150f, -56f), new Vector2(500f, 44f));
        jCaption.alignment = TextAlignmentOptions.Left;
        jCaption.characterSpacing = 3f;
        jReward = NewTmp(jRoot, "Reward", rFont, 32f, RGold);
        Place(jReward.rectTransform, new Vector2(180f, -56f), new Vector2(300f, 44f));   // its right edge clear of the coin
        jReward.alignment = TextAlignmentOptions.Right;
        jCoin = Img(jRoot, "Coin", MenuIcons.Coin, Color.white);
        Place(jCoin.rectTransform, new Vector2(BarX0 + BarW + 40f, -56f), new Vector2(42f, 42f));

        jRoot.gameObject.SetActive(false);
    }

    // ---- legibility on bright levels (2026-12-05, user: "fix death screen on bright levels") ----
    // The words here are white / gold over RunnerHUD's dark-blue dim (vignette, 55%). The UI blends in LINEAR colour, so
    // 55% takes a white sky only to ~70% grey: on light levels (Blossom Vale's pale sky, the misty bottoms) TAP TO
    // RESTART, NEW BEST and the captions nearly vanished. When the panel comes up, the frame behind it is measured once
    // (a GPU copy shrunk to 20 x 43 px, read back without a stall) and the dim deepens just enough to bring the bright
    // band behind the words to ~45% grey (white text ~4.5:1, gold ~3:1); dark levels stay at 55%, their look unchanged.
    const float DimBase = 0.55f, DimMax = 0.8f;
    const float DimGoalLinear = 0.17f;    // linear luminance of ~45% sRGB grey
    const float NavyLinear = 0.006f;      // the dim colour (0.03, 0.06, 0.18) in linear luminance
    float dimTarget = DimBase, dimShown = DimBase;
    Coroutine dimProbe;

    /// <summary>The dim's strength now; RunnerHUD.UpdateGameOver multiplies it by the panel's fade-in.</summary>
    float DeathDim()
    {
        if (retryRoot == null) return DimBase;   // the older death-screen layout: as it always was
        dimShown = Mathf.MoveTowards(dimShown, dimTarget, Time.unscaledDeltaTime * 0.8f);
        return dimShown;
    }

    void MeasureBackdrop()
    {
        dimTarget = dimShown = DimBase;
        if (dimProbe != null) StopCoroutine(dimProbe);
        dimProbe = StartCoroutine(ProbeBackdrop());
    }

    System.Collections.IEnumerator ProbeBackdrop()
    {
        yield return new WaitForEndOfFrame();   // the frame as drawn (the panel itself is still ~transparent)
        dimProbe = null;
        int w = Screen.width, h = Screen.height;
        if (w < 64 || h < 64) yield break;
        RenderTexture full = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
        ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
        // shrink in quarters (each bilinear pass averages its area) to 1/64 of the screen
        RenderTexture a = RenderTexture.GetTemporary(Mathf.Max(1, w / 4), Mathf.Max(1, h / 4), 0, RenderTextureFormat.ARGB32);
        RenderTexture b = RenderTexture.GetTemporary(Mathf.Max(1, w / 16), Mathf.Max(1, h / 16), 0, RenderTextureFormat.ARGB32);
        RenderTexture c = RenderTexture.GetTemporary(Mathf.Max(1, w / 64), Mathf.Max(1, h / 64), 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(full, a);
        Graphics.Blit(a, b);
        Graphics.Blit(b, c);
        RenderTexture.ReleaseTemporary(full);
        RenderTexture.ReleaseTemporary(a);
        RenderTexture.ReleaseTemporary(b);
        int cw = c.width, ch = c.height;
        if (SystemInfo.supportsAsyncGPUReadback)
        {
            UnityEngine.Rendering.AsyncGPUReadback.Request(c, 0, TextureFormat.RGBA32, req =>
            {
                if (!req.hasError && gameOverPanel != null && gameOverPanel.activeSelf)
                    SetDimFor(req.GetData<Color32>().ToArray(), cw, ch);
                RenderTexture.ReleaseTemporary(c);
            });
        }
        else
        {
            // no async read on this GPU: one tiny synchronous read (20 x 43 px, once per death)
            var prev = RenderTexture.active;
            RenderTexture.active = c;
            var tex = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, cw, ch), 0, 0, false);
            RenderTexture.active = prev;
            SetDimFor(tex.GetPixels32(), cw, ch);
            Destroy(tex);
            RenderTexture.ReleaseTemporary(c);
        }
    }

    // The band the words sit in (15% - 85% of the height, the level line down to TAP TO RESTART - the same either way up,
    // as some GPUs read back flipped - and 80% of the width): its bright end (80th percentile, so a bright sky or misty
    // floor behind the words counts, a dark tree does not) sets the dim.
    void SetDimFor(Color32[] px, int w, int h)
    {
        if (px == null || px.Length < w * h || w < 1 || h < 1) return;
        var lum = new System.Collections.Generic.List<float>(w * h);
        int y0 = Mathf.FloorToInt(h * 0.15f), y1 = h - y0;
        for (int y = y0; y < y1; y++)
            for (int x = w / 10; x < w - w / 10; x++)
            {
                Color32 p = px[y * w + x];
                lum.Add(0.2126f * Mathf.GammaToLinearSpace(p.r / 255f) + 0.7152f * Mathf.GammaToLinearSpace(p.g / 255f)
                        + 0.0722f * Mathf.GammaToLinearSpace(p.b / 255f));
            }
        if (lum.Count == 0) return;
        lum.Sort();
        float bright = lum[Mathf.Clamp(Mathf.RoundToInt(lum.Count * 0.8f), 0, lum.Count - 1)];
        // (1 - a) * bright + a * navy = goal
        float need = bright > DimGoalLinear ? (bright - DimGoalLinear) / Mathf.Max(0.01f, bright - NavyLinear) : 0f;
        dimTarget = Mathf.Clamp(need, DimBase, DimMax);
    }

    // The game-over panel has just come up (RunnerHUD.UpdateGameOver): fill in this run.
    void RetryPanelShown(int prevBest, bool newBest)
    {
        if (rScore == null) return;
        MeasureBackdrop();
        retryNewBest = newBest;
        shownScoreR = -1;
        rScore.text = "0";
        if (newBest) rBest.text = "NEW BEST!";
        else if (prevBest > 0) rBest.SetText("BEST  {0}", prevBest);
        else rBest.text = "";
        rBest.color = newBest ? RGold : Color.white;
        rNear.text = nearMissText.text;
        rBestGlow.color = new Color(RGold.r, RGold.g, RGold.b, 0f);
        // the score layout (pct mode moves these)
        retryPct = -1;
        rTo.gameObject.SetActive(false);
        rBest.rectTransform.anchoredPosition = new Vector2(0f, 120f);
        rBestGlow.rectTransform.anchoredPosition = new Vector2(0f, 120f);
        rNear.rectTransform.anchoredPosition = new Vector2(0f, 54f);
        rNear.color = new Color(1f, 0.9f, 0.6f, 1f);
        FillJourney(prevBest);
    }

    // 3.15: "64%  OF THE WAY TO NEON SHORE" (this run, the big number), the best line under it in the map's word ("BEST 71%",
    // as the record flag says - never "RECORD"), the score small. A best always shows once there is one: on a tie too, and
    // the first run this far into a level is a NEW BEST.
    void PctMode(int pct, int recPct, bool cleared, bool newRecord, string next)
    {
        retryPct = pct;
        shownScoreR = -1;
        rScore.text = "0<size=48%>%</size>";
        rTo.gameObject.SetActive(true);
        rTo.text = "OF THE WAY TO " + next;
        rBest.rectTransform.anchoredPosition = new Vector2(0f, 100f);
        rBestGlow.rectTransform.anchoredPosition = new Vector2(0f, 100f);
        rNear.rectTransform.anchoredPosition = new Vector2(0f, 40f);
        bool firstBest = !cleared && !newRecord && recPct <= 0 && pct > 0;
        retryNewBest = newRecord || firstBest;
        if (retryNewBest) { rBest.text = "NEW BEST!"; rBest.color = RGold; }
        else if (cleared) { rBest.text = "CLEARED  ·  REPLAY"; rBest.color = Color.white; }
        else if (recPct > pct && recPct - pct <= 12) { rBest.SetText("BEST {0}%  ·  {1}% SHORT", recPct, recPct - pct); rBest.color = new Color(1f, 0.9f, 0.6f, 1f); }
        else if (recPct > 0) { rBest.SetText("BEST {0}%", Mathf.Max(recPct, pct)); rBest.color = Color.white; }
        else rBest.text = "";
        rNear.SetText("SCORE  {0}", score);
        rNear.color = new Color(1f, 1f, 1f, 0.6f);
    }

    static string NameOf(CheckpointSet set, int level)
    {
        if (set == null || level < 1 || level > set.checkpoints.Count) return "LEVEL " + level;
        CheckpointProfile p = set.checkpoints[level - 1];
        return p != null && !string.IsNullOrEmpty(p.displayName) ? p.displayName.ToUpperInvariant() : "LEVEL " + level;
    }

    void FillJourney(int prevBest)
    {
        if (jSet == null) { var dir = FindFirstObjectByType<LookTransitionDirector>(); jSet = dir != null ? StartLevelAB.Map(dir.checkpoints) : null; }
        int count = jSet != null ? jSet.Count : 0;
        jEndless = EndlessRun.Active;
        jNewRecord = jPassed = jFinal = false;
        jFlash = 0f;
        bool show = count > 0 && generator != null;
        jRoot.gameObject.SetActive(show);
        if (!show) { rLevel.text = ""; return; }

        for (int i = 0; i < jStarCount; i++) { jStars[i].gameObject.SetActive(jEndless); jStarWas[i] = false; }
        jLock.gameObject.SetActive(!jEndless);
        jBar.gameObject.SetActive(true);

        if (jEndless)
        {
            int lvl = Mathf.Clamp(EndlessRun.Level, 1, count);
            rLevel.text = "ENDLESS  ·  " + NameOf(jSet, lvl);
            int t3 = JourneyStars.Threshold(jSet, lvl, jStarCount);
            jTarget = Mathf.Clamp01(score / (float)t3);
            jBest = Mathf.Clamp01(prevBest / (float)t3);
            jStarsBefore = JourneyStars.For(jSet, lvl, prevBest);
            for (int i = 0; i < jStarCount; i++)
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
            string all = jStarCount == 5 ? "ALL FIVE STARS" : "ALL THREE STARS";
            if (now > jStarsBefore) jCaption.text = now == jStarCount ? all + "!" : "NEW STAR!";
            else if (next == 0) jCaption.text = all;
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
        bool pctMode = Scene315.Active;
        if (pctMode) PctMode(pct, Mathf.FloorToInt(jBest * 100f), cleared, jNewRecord, NameOf(jSet, level + 1));
        // 3.15 names no distance left ("12 TO GO" read as kept progress, and its unit was unclear): the goal, or SO CLOSE!
        if (pctMode && cleared) jCaption.text = "REPLAY  ·  ALREADY OPEN";
        else if (pctMode && jTarget >= 0.75f) jCaption.text = "SO CLOSE!";
        else if (pctMode) jCaption.SetText("FINISH LEVEL {0} TO OPEN", level);
        else if (cleared) jCaption.SetText("{0}% THROUGH  ·  REPLAY", pct);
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
        int big = retryPct >= 0 ? retryPct : score;
        int shown = Mathf.RoundToInt(big * EaseOut(t / (retryPct >= 0 ? 0.9f : 0.55f)));
        if (shown != shownScoreR)
        {
            shownScoreR = shown;
            if (retryPct >= 0) rScore.text = shown + "<size=48%>%</size>";
            else rScore.SetText("{0}", shown);
        }
        float p0 = retryPct >= 0 ? 0.9f : 0.55f;
        float punch = t > p0 && t < p0 + 0.25f ? 1f + 0.08f * Mathf.Sin((t - p0) / 0.25f * Mathf.PI) : 1f;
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
        if (retryPct >= 0) rTo.alpha = 0.82f * EaseOut((t - 0.25f) / 0.35f);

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

        // the best run's grey bar is there from the start (it is the past); the gold one runs over it
        jBestFill.sizeDelta = new Vector2(jBest > 0.005f ? Mathf.Max(BarH, BarW * jBest) : 0f, BarH);
        bool showMark = jBest > 0.005f && jBest < 0.995f;
        jBestMark.gameObject.SetActive(showMark);
        jBestTag.gameObject.SetActive(showMark);
        if (showMark)
        {
            float mx = BarX0 + BarW * jBest;
            jBestMark.anchoredPosition = new Vector2(mx, 0f);
            jBestTag.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(mx, BarX0 + 40f, BarX0 + BarW - 40f), 31f);
            // once this run passes it, it is the old best: the tag steps back
            jBestTag.alpha = jPassed ? Mathf.MoveTowards(jBestTag.alpha, 0.3f, Time.unscaledDeltaTime * 2f) : 0.9f;   // (the strip's group fades it in)
        }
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
            for (int i = 0; i < jStarCount; i++)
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
