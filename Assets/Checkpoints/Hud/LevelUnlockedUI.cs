using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Game scene (added by CheckpointRunController): when the run that just ended unlocked a new level, the game-over screen
/// celebrates it for a brief moment, so the player feels they are onto a new level:
///   1  a padlock in the new level's colour pops in and rattles
///   2  it bursts open - a flash ring, rays, a shower of sparkles, a haptic and a chime
///   3  a card drops in: "NEW LEVEL UNLOCKED!" over "LEVEL 12 · THE MOOOOO"
///   4  after a short hold it all lifts away; the screen is the plain game-over screen again
/// Each unlock is celebrated once (the bar is the highest level unlocked when the scene started, then the last one shown).
/// Never takes a tap: tap-to-restart works the whole time. Endless runs never unlock, so never show it.
/// </summary>
[DefaultExecutionOrder(1210)]
public class LevelUnlockedUI : MonoBehaviour
{
    CubeRailRunner runner;
    RunnerHUD hud;
    CheckpointRunController ctl;
    TMP_FontAsset fTitle, fBody;
    RectTransform root;
    int celebrated;
    bool panelWas;
    Coroutine seq;
    /// <summary>The unlock celebration is playing (the 3.15 death screen holds its toast until it is done).</summary>
    public bool Busy => seq != null;
    /// <summary>Past the reward, only holding / lifting away now (the character gift may start over it).</summary>
    public bool InHold { get; private set; }
    int rewardCoins = SaveSystem.LevelUnlockReward;
    CoinCounterUI coinUI;

    void Start()
    {
        runner = FindFirstObjectByType<CubeRailRunner>();
        hud = runner != null ? runner.GetComponent<RunnerHUD>() : null;
        coinUI = runner != null ? runner.GetComponent<CoinCounterUI>() : null;
        ctl = GetComponent<CheckpointRunController>();
        if (hud == null) { enabled = false; return; }
        // 2026-12-07: the first-unlock character gift (Fuzzo) and the death screen's Game Center / rating-prompt moments
        if (GetComponent<StarterGift315>() == null) gameObject.AddComponent<StarterGift315>();
        if (GetComponent<HappyMoments315>() == null) gameObject.AddComponent<HappyMoments315>();
        var h36 = FindFirstObjectByType<Hud36>();
        if (h36 != null) { fTitle = h36.scoreFont; fBody = h36.labelFont != null ? h36.labelFont : h36.scoreFont; }
        celebrated = SaveSystem.RealHighestCheckpoint;
        Build();
    }

    void Build()
    {
        var go = new GameObject("LevelUnlockedCanvas", typeof(RectTransform));
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 125;   // over the HUD (100) and the challenge banners (120), under the revive offer (140)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        // no GraphicRaycaster: it never takes a tap
        root = ChUI.Rect(go.transform, "Safe");
        MainMenuController.Stretch(root);
        root.gameObject.AddComponent<SafeArea>();
    }

    bool PanelUp => hud.GameOverPanelRect != null && hud.GameOverPanelRect.gameObject.activeInHierarchy;

    void Update()
    {
        if (hud == null) return;
        bool up = PanelUp;
        if (up && !panelWas)
        {
            int now = SaveSystem.RealHighestCheckpoint;
            if (now > celebrated && !EndlessRun.Active)
            {
                int max = ctl != null ? ctl.MaxCheckpoint : now;
                // the same count SaveSystem.RecordCheckpoint pays (a debug UNLOCK ALL jump pays one level, not every one skipped)
                rewardCoins = SaveSystem.LevelUnlockReward * (SaveSystem.UnlockAllDebug ? 1 : Mathf.Max(1, now - celebrated));
                celebrated = now;
                seq = StartCoroutine(Celebrate(Mathf.Min(now, max)));
            }
        }
        if (!up && panelWas) Clear();
        panelWas = up;
    }

    /// <summary>Dev check: plays the celebration for a level now (it does not touch the save).</summary>
    public void DebugShow(int level) { if (root != null) { Clear(); rewardCoins = SaveSystem.LevelUnlockReward; seq = StartCoroutine(Celebrate(level)); } }

    void Clear()
    {
        if (seq != null) StopCoroutine(seq);
        seq = null;
        InHold = false;
        if (root != null) for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
    }

    static IEnumerator Wait(float s) { float x = 0f; while (x < s) { x += Time.unscaledDeltaTime; yield return null; } }

    IEnumerator Celebrate(int level)
    {
        CheckpointProfile prof = ctl != null && ctl.checkpoints != null ? ctl.checkpoints.Get(level) : null;
        string name = prof != null && !string.IsNullOrEmpty(prof.displayName) ? prof.displayName.ToUpperInvariant() : "";
        Color accent = prof != null ? prof.lockedTeaseColor : ChUI.Gold;
        accent.a = 1f;
        if (accent.maxColorComponent < 0.35f) accent = ChUI.Gold;
        Color ink = new Color(0.1f, 0.06f, 0.03f, 1f);

        yield return Wait(0.4f);

        var b = ChUI.Rect(root, "Unlock");
        ChUI.Place(b, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(900f, 560f), new Vector2(0.5f, 0.5f));
        var group = b.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var rays = ChUI.Img(b, "Rays", ChallengeIcons.Glow, new Color(accent.r, accent.g, accent.b, 0f));
        ChUI.Place(rays.rectTransform, new Vector2(0f, 80f), new Vector2(980f, 760f));
        var ring = ChUI.Img(b, "Ring", MenuIcons.Ring, new Color(1f, 1f, 1f, 0f));
        ChUI.Place(ring.rectTransform, new Vector2(0f, 130f), new Vector2(170f, 170f));
        var lockR = ChUI.Rect(b, "Lock");
        ChUI.Place(lockR, new Vector2(0f, 130f), new Vector2(170f, 170f));
        var lockBack = ChUI.Img(lockR, "Disc", MenuIcons.Round, new Color(0.06f, 0.08f, 0.16f, 0.95f));
        MainMenuController.Stretch(lockBack.rectTransform);
        lockBack.rectTransform.offsetMin = new Vector2(-26f, -26f); lockBack.rectTransform.offsetMax = new Vector2(26f, 26f);
        var lockImg = ChUI.Img(lockR, "Icon", MenuIcons.Lock, accent);
        lockImg.preserveAspect = true;
        MainMenuController.Stretch(lockImg.rectTransform);

        var cardR = ChUI.Rect(b, "CardHolder");
        ChUI.Place(cardR, new Vector2(0f, -120f), new Vector2(860f, 230f));
        var card = ChUI.Pill(cardR, "Card", new Color(0.06f, 0.08f, 0.16f, 0.96f), 120f, 44f);
        ChUI.Place(card.rectTransform, new Vector2(0f, -30f), new Vector2(840f, 170f));
        var ribbon = ChUI.Pill(cardR, "Ribbon", accent, 96f);
        ChUI.Place(ribbon.rectTransform, new Vector2(0f, 62f), new Vector2(760f, 96f));
        var head = ChUI.Text(ribbon.rectTransform, "Head", fTitle, 46f, ink);
        MainMenuController.Stretch(head.rectTransform);
        head.rectTransform.offsetMin = new Vector2(0f, 4f);
        head.text = "NEW LEVEL UNLOCKED!";
        var sub = ChUI.Text(card.rectTransform, "Sub", fTitle, 42f, Color.white);
        ChUI.Place(sub.rectTransform, new Vector2(0f, -14f), new Vector2(800f, 70f));
        string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(accent, Color.white, 0.35f));
        sub.text = "LEVEL " + level + (name.Length > 0 ? "  <color=#" + hex + ">" + name + "</color>" : "");
        cardR.localScale = Vector3.zero;

        // 1  the padlock pops in and rattles
        float t = 0f;
        while (t < 0.75f)
        {
            t += Time.unscaledDeltaTime;
            float pop = ChUI.Back(t / 0.3f);
            lockR.localScale = Vector3.one * pop;
            float shake = t > 0.3f ? Mathf.Sin(t * 60f) * 9f * (t - 0.3f) / 0.45f : 0f;
            lockR.localRotation = Quaternion.Euler(0f, 0f, shake);
            yield return null;
        }
        // 2  it bursts open
        Haptics.MediumImpact();
        GameAudio.Play(Sfx.PowerUp);
        Burst(new Vector2(0f, 130f), accent);
        t = 0f;
        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.45f);
            lockR.localScale = Vector3.one * (1f + 0.7f * ChUI.EaseOut(k));
            lockR.localRotation = Quaternion.identity;
            lockImg.color = new Color(accent.r, accent.g, accent.b, 1f - k);
            lockBack.color = new Color(0.06f, 0.08f, 0.16f, 0.95f * (1f - k));
            ring.rectTransform.localScale = Vector3.one * (1f + 3f * ChUI.EaseOut(k));
            ring.color = new Color(1f, 1f, 1f, 0.9f * (1f - k));
            rays.color = new Color(accent.r, accent.g, accent.b, 0.6f * ChUI.EaseOut(k));
            yield return null;
        }
        lockR.gameObject.SetActive(false);
        // 3  the card drops in
        t = 0f;
        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            float e = ChUI.Back(t / 0.45f);
            cardR.localScale = Vector3.one * e;
            ribbon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 14f) * 3f * (1f - Mathf.Clamp01(t / 0.45f)));
            rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 20f);
            yield return null;
        }
        Burst(new Vector2(0f, -58f), Color.Lerp(accent, Color.white, 0.4f));

        // 3b  the level reward: a gold pill under the card pops in, "+5,000" rolls up with the coin ticking, the "COINS"
        // stamp lands and a fountain of coins streams up into the coin counter
        var rewardR = ChUI.Rect(b, "Reward");
        ChUI.Place(rewardR, new Vector2(0f, -268f), new Vector2(560f, 110f));
        var rGlow = ChUI.Img(rewardR, "Glow", ChallengeIcons.Glow, new Color(1f, 0.8f, 0.3f, 0f));
        ChUI.Place(rGlow.rectTransform, Vector2.zero, new Vector2(760f, 300f));
        var rRim = ChUI.Pill(rewardR, "Rim", ChUI.Gold, 110f);
        ChUI.Place(rRim.rectTransform, Vector2.zero, new Vector2(560f, 110f));
        var rBack = ChUI.Pill(rewardR, "Back", new Color(0.2f, 0.13f, 0.03f, 1f), 102f);
        ChUI.Place(rBack.rectTransform, Vector2.zero, new Vector2(552f, 102f));
        var rCoin = ChUI.Img(rewardR, "Coin", CoinSprite(), Color.white);
        rCoin.preserveAspect = true;
        ChUI.Place(rCoin.rectTransform, new Vector2(-196f, 0f), new Vector2(78f, 78f));
        var rCount = ChUI.Text(rewardR, "Count", fTitle, 66f, ChUI.Gold, TextAlignmentOptions.Left);
        ChUI.Place(rCount.rectTransform, new Vector2(0f, 0.5f), new Vector2(150f, 2f), new Vector2(300f, 90f), new Vector2(0f, 0.5f));
        rCount.outlineWidth = 0.18f; rCount.outlineColor = new Color32(70, 35, 0, 255);
        var rLabel = ChUI.Text(rewardR, "Label", fBody, 30f, new Color(1f, 0.92f, 0.7f, 1f), TextAlignmentOptions.Right);
        ChUI.Place(rLabel.rectTransform, new Vector2(1f, 0.5f), new Vector2(-34f, 0f), new Vector2(160f, 50f), new Vector2(1f, 0.5f));
        rLabel.text = "COINS";
        rLabel.characterSpacing = 6f;
        rewardR.localScale = Vector3.zero;
        int lastTick = -1;
        t = 0f;
        bool landed = false;
        while (t < 1.25f)
        {
            t += Time.unscaledDeltaTime;
            rewardR.localScale = Vector3.one * ChUI.Back(t / 0.3f);
            float c = Mathf.Clamp01((t - 0.15f) / 0.7f);
            c = 1f - (1f - c) * (1f - c);
            int shown = Mathf.RoundToInt(rewardCoins * c / 50f) * 50;
            rCount.SetText("+" + ChUI.N(shown));
            int tick = Mathf.FloorToInt(c * 12f);
            if (tick != lastTick && c < 1f) { lastTick = tick; GameAudio.Play(Sfx.Tick, 0.35f); }
            rCoin.rectTransform.localScale = Vector3.one * (1f + 0.18f * Mathf.Abs(Mathf.Sin(t * 22f)) * (c < 1f ? 1f : 0f));
            rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 9f + t * 20f);
            rGlow.color = new Color(1f, 0.8f, 0.3f, 0.5f * Mathf.Clamp01(t / 0.3f));
            if (!landed && c >= 1f)
            {
                landed = true;
                rCount.SetText("+" + ChUI.N(rewardCoins));
                Haptics.MediumImpact();
                GameAudio.Play(Sfx.Buy);
                Burst(new Vector2(0f, -268f), ChUI.Gold);
                CoinFountain(new Vector2(-196f, -268f));
            }
            yield return null;
        }

        // hold, rays turning slowly (short when the first-unlock character gift comes next: it starts over the hold)
        InHold = true;
        float hold = StarterGift315.Pending ? 0.45f : 1.8f;
        t = 0f;
        while (t < hold)
        {
            t += Time.unscaledDeltaTime;
            rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 34f + t * 20f);
            float s = 1f + 0.03f * Mathf.Sin(t * 5f);
            cardR.localScale = new Vector3(s, s, 1f);
            rewardR.localScale = new Vector3(s, s, 1f);
            rGlow.color = new Color(1f, 0.8f, 0.3f, 0.35f + 0.15f * Mathf.Sin(t * 6f));
            yield return null;
        }
        // 4  lift away
        t = 0f;
        Vector2 p0 = b.anchoredPosition;
        while (t < 0.4f)
        {
            t += Time.unscaledDeltaTime;
            float k = ChUI.EaseInOut(t / 0.4f);
            b.anchoredPosition = p0 + new Vector2(0f, 160f * k);
            group.alpha = 1f - k;
            yield return null;
        }
        Destroy(b.gameObject);
        InHold = false;
        seq = null;
    }

    Sprite CoinSprite() => coinUI != null && coinUI.CoinSprite != null ? coinUI.CoinSprite : MenuIcons.Coin;

    // Coins arc up out of the reward pill and land on the coin counter (or just rise and fade when it is hidden).
    void CoinFountain(Vector2 from)
    {
        Vector2 target = from + new Vector2(260f, 1100f);
        if (coinUI != null && coinUI.Pill != null && coinUI.Pill.gameObject.activeInHierarchy)
        {
            Canvas c = coinUI.Pill.GetComponentInParent<Canvas>();
            Camera cam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            Vector2 s = RectTransformUtility.WorldToScreenPoint(cam, coinUI.Pill.position);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, s, null, out Vector2 local)) target = local - new Vector2(0f, 300f);
        }
        for (int i = 0; i < 14; i++)
            StartCoroutine(FlyingCoin(from, target, new Vector2(Random.Range(-380f, 380f), Random.Range(160f, 520f)), 0.55f + i * 0.04f));
    }

    IEnumerator FlyingCoin(Vector2 from, Vector2 to, Vector2 kick, float life)
    {
        var img = ChUI.Img(root, "Coin", CoinSprite(), Color.white);
        img.preserveAspect = true;
        var r = img.rectTransform;
        ChUI.Place(r, new Vector2(0.5f, 0.5f), from + new Vector2(0f, 300f), new Vector2(52f, 52f), new Vector2(0.5f, 0.5f));
        Vector2 a = r.anchoredPosition, end = to + new Vector2(0f, 300f), mid = a + kick;
        float t = 0f;
        while (t < life && r != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / life), e = k * k * (3f - 2f * k);
            r.anchoredPosition = Vector2.Lerp(Vector2.Lerp(a, mid, e), Vector2.Lerp(mid, end, e), e);
            r.sizeDelta = Vector2.one * Mathf.Lerp(52f, 30f, e);
            r.localRotation = Quaternion.Euler(0f, 0f, t * 400f);
            yield return null;
        }
        if (r != null) Destroy(r.gameObject);
    }

    void Burst(Vector2 at, Color c)
    {
        for (int i = 0; i < 22; i++)
        {
            float a = (i / 22f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
            Vector2 travel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(180f, 380f);
            StartCoroutine(Particle(at, travel, Color.Lerp(c, Color.white, Random.value * 0.5f), Random.Range(26f, 48f), Random.Range(0.6f, 0.95f)));
        }
    }

    IEnumerator Particle(Vector2 o, Vector2 travel, Color c, float size, float life)
    {
        var img = ChUI.Img(root, "Spark", Random.value < 0.5f ? ChallengeIcons.Sparkle : MenuIcons.Spark, c);
        img.raycastTarget = false;
        var r = img.rectTransform;
        ChUI.Place(r, new Vector2(0.5f, 0.5f), o + new Vector2(0f, 300f), new Vector2(size, size), new Vector2(0.5f, 0.5f));
        Vector2 start = r.anchoredPosition;
        float t = 0f;
        while (t < life && r != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / life);
            r.anchoredPosition = start + travel * ChUI.EaseOut(k);
            r.localRotation = Quaternion.Euler(0f, 0f, k * 180f);
            img.color = new Color(c.r, c.g, c.b, 1f - k * k);
            yield return null;
        }
        if (r != null) Destroy(r.gameObject);
    }
}
