using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HARD / ULTRA REWARD BONUS (scene 3.12, added with Difficulty312): coins and close-call diamonds picked up on legs that were
/// LAID in Hard pay x1.2, in Ultra x1.5 (DifficultySettings312.RewardMultiplier). Auto, Easy and Medium pay nothing extra.
///   per leg      each leg remembers the mode it was laid with (gen.LegFinalized, Difficulty312.AppliedMode). A pickup pays the
///                multiplier of the leg the runner is on, so switching to Ultra on the pause screen pays nothing until the
///                Ultra legs (the next door / restart) are actually under the runner, and switching away stops it at once
///                for the legs laid after. A pickup never pays more than the mode applied now either (a switch to an
///                easier mode re-applies its speed to legs already laid); a leg with no record pays the last leg's.
///   only pickups coins / diamonds that arrive while the run is live; the coin doubler, the character bonus and its own
///                extras (all paid after the death) are never multiplied again by this. Tutorial runs: none.
///   paid first   at the death frame, before the coin doubler (EarlyBoostOffer, 900) and the CharacterBonus (910): the extra
///                coins go on the run's counter and are banked, the extra diamonds join the run's (banked with them when the
///                game-over panel comes up, usable for a revive). So the character bonus and doubler multiply the boosted run.
///   exact        the extras are kept as fractions and paid in whole coins / diamonds, rounding DOWN; the remainder (under 1)
///                carries to the next payout (PlayerPrefs), so many short runs can neither gain nor lose by rounding.
///   never lost   a restart while alive, leaving the scene or the app suspending pays what is owed straight into the wallet.
///   shown        the game-over screen shows "ULTRA BONUS x1.5  [coin] +N  [diamond] +M" (the run's totals) over the coin row.
/// </summary>
[DefaultExecutionOrder(890)]
public class DifficultyBonus312 : MonoBehaviour
{
    const string CarryCoinsKey = "difficulty312.bonusCarryCoins";
    const string CarryGemsKey = "difficulty312.bonusCarryGems";

    DynamicPathGenerator gen;
    CubeRailRunner runner;
    CoinCollector collector;
    CheckpointRunController crc;
    RunnerHUD hud;

    readonly Dictionary<int, float> legMult = new Dictionary<int, float>();
    readonly List<int> prune = new List<int>();
    float lastMult = 1f;
    int lastCoins, lastGems;
    float owedCoins, owedGems;        // exact extras not paid yet
    bool wasOver, wasRebuilding, runFresh = true;

    /// <summary>This run's paid extras (the death screen line) and the highest multiplier they were earned at.</summary>
    public int RunBonusCoins { get; private set; }
    public int RunBonusDiamonds { get; private set; }
    public float RunBonusMultiplier { get; private set; } = 1f;
    /// <summary>For tests: everything this component paid since the scene loaded.</summary>
    public int CoinsPaid { get; private set; }
    public int DiamondsPaid { get; private set; }
    public float OwedCoins => owedCoins;
    public float OwedDiamonds => owedGems;

    /// <summary>For tests (editor / layout checks): pretend this run earned a bonus, so the next death screen shows the chip.
    /// Display only - nothing is paid.</summary>
    public void PreviewChip(int coins, int diamonds, float mult)
    {
        RunBonusCoins = coins; RunBonusDiamonds = diamonds; RunBonusMultiplier = mult;
    }

    void Start()
    {
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner = gen != null && gen.player != null ? gen.player : FindFirstObjectByType<CubeRailRunner>();
        if (gen == null || runner == null) { enabled = false; return; }
        collector = runner.GetComponent<CoinCollector>();
        hud = runner.GetComponent<RunnerHUD>();
        crc = FindFirstObjectByType<CheckpointRunController>();
        gen.LegFinalized += OnLeg;
        SaveSystem.BeforeAppSuspend += OnSuspend;
        lastCoins = collector != null ? collector.currentScore : 0;
        lastGems = gen.Diamonds;
    }

    void OnDestroy()
    {
        if (gen != null) gen.LegFinalized -= OnLeg;
        SaveSystem.BeforeAppSuspend -= OnSuspend;
        if (PaySilently()) SaveSystem.Flush();   // leaving mid-run: the bonus is still owed
        if (chip != null) Destroy(chip.gameObject);
    }

    void OnSuspend() => PaySilently();   // SaveSystem writes the file right after this event

    // ------------------------------------------------------------------ which multiplier a leg pays

    static float AppliedMult()
    {
        if (TutorialManager.Running) return 1f;
        var d = Difficulty312.Instance;
        return d != null ? DifficultySettings312.RewardMultiplier(d.AppliedMode) : 1f;
    }

    void OnLeg(DynamicPathGenerator.Segment s)
    {
        if (s == null) return;
        legMult[s.serial] = AppliedMult();
        if (legMult.Count > 400)
        {
            // keep the legs around the runner (serials restart with a new path; old ones are only ever overwritten)
            prune.Clear();
            foreach (var kv in legMult) if (Mathf.Abs(kv.Key - s.serial) > 150) prune.Add(kv.Key);
            for (int i = 0; i < prune.Count; i++) legMult.Remove(prune[i]);
        }
    }

    float MultHere()
    {
        // never more than the mode applied now: a switch to an easier mode between runs re-applies the speed and
        // obstacles to legs that were laid in Hard / Ultra
        float now = AppliedMult();
        var s = gen.PlayerSegment;
        if (s != null && legMult.TryGetValue(s.serial, out float m)) { lastMult = m; return Mathf.Min(m, now); }
        return Mathf.Min(lastMult, now);
    }

    // ------------------------------------------------------------------ the tally

    void Update()
    {
        if (runner == null || gen == null) return;
        if (collector == null) collector = runner.GetComponent<CoinCollector>();

        bool rebuilding = runner.IsRebuilding;
        if (rebuilding && !wasRebuilding)
        {
            PaySilently();            // a restart while alive: what this run is owed goes straight into the wallet
            RunBonusCoins = RunBonusDiamonds = 0;
            RunBonusMultiplier = 1f;
            runFresh = true;
            HideChip();
        }
        wasRebuilding = rebuilding;

        bool over = runner.IsGameOver;
        bool live = !over && !rebuilding && runner.IsRunning;
        if (live && runFresh)
        {
            runFresh = false;
            lastMult = AppliedMult();   // the run's first legs were laid by the restart's apply, as it stands now
        }

        // coins: what was picked up while live (a restart zeroes the count)
        int c = collector != null ? collector.currentScore : 0;
        if (c < lastCoins) lastCoins = c;
        else if (c > lastCoins)
        {
            int d = c - lastCoins;
            lastCoins = c;
            if (live) Earn(ref owedCoins, d);
        }

        // diamonds: close calls while live (a revive paid with them / a new run lowers the count)
        int g = gen.Diamonds;
        if (g < lastGems) lastGems = g;
        else if (g > lastGems)
        {
            int d = g - lastGems;
            lastGems = g;
            if (live) Earn(ref owedGems, d);
        }

        if (over && !wasOver) PayAtDeath();
        wasOver = over;

        TickChip();
    }

    void Earn(ref float owed, int amount)
    {
        float m = MultHere();
        if (m <= 1f) return;
        owed += amount * (m - 1f);
        if (m > RunBonusMultiplier) RunBonusMultiplier = m;
    }

    // Whole units of owed + the saved remainder, rounding down; the new remainder (< 1) is saved.
    static int TakeWhole(ref float owed, string carryKey)
    {
        if (owed <= 0f) { owed = 0f; return 0; }
        float total = owed + Mathf.Clamp(PlayerPrefs.GetFloat(carryKey, 0f), 0f, 0.999f);
        owed = 0f;
        int whole = Mathf.FloorToInt(total + 1e-4f);
        PlayerPrefs.SetFloat(carryKey, Mathf.Clamp(total - whole, 0f, 0.999f));
        return Mathf.Max(0, whole);
    }

    void PayAtDeath()
    {
        int coins = TakeWhole(ref owedCoins, CarryCoinsKey);
        int gems = TakeWhole(ref owedGems, CarryGemsKey);
        if (coins > 0)
        {
            if (collector != null)
            {
                collector.currentScore += coins;     // on the run's counter (the death screen count, the doubler, the character bonus) ...
                lastCoins = collector.currentScore;
                if (crc != null) crc.BankCoins();    // ... and banked at once
                else SaveSystem.AddCoins(coins);
            }
            else SaveSystem.AddCoins(coins);
        }
        if (gems > 0)
        {
            gen.AddBonusDiamonds(gems);              // with the run's diamonds: banked when the game-over panel comes up
            lastGems = gen.Diamonds;
        }
        Count(coins, gems);
        if (coins > 0 || gems > 0)
            Debug.Log($"[DifficultyBonus312] x{RunBonusMultiplier.ToString("0.0#", CultureInfo.InvariantCulture)} paid +{coins} coins, +{gems} diamonds " +
                      $"(run {RunBonusCoins} / {RunBonusDiamonds}); wallet {SaveSystem.Coins} / {SaveSystem.Diamonds}");
    }

    /// <summary>Pays what is owed straight into the wallet. True when anything was paid.</summary>
    bool PaySilently()
    {
        int coins = TakeWhole(ref owedCoins, CarryCoinsKey);
        int gems = TakeWhole(ref owedGems, CarryGemsKey);
        if (coins > 0) SaveSystem.AddCoins(coins);
        if (gems > 0) SaveSystem.AddDiamonds(gems);
        Count(coins, gems);
        return coins > 0 || gems > 0;
    }

    void Count(int coins, int gems)
    {
        RunBonusCoins += coins; RunBonusDiamonds += gems;
        CoinsPaid += coins; DiamondsPaid += gems;
    }

    // ------------------------------------------------------------------ the death screen line

    RectTransform chip, panel;
    CanvasGroup chipGroup;
    TextMeshProUGUI chipLabel, chipCoins, chipGems;
    Image chipCoinIcon, chipGemIcon;
    float chipT = -1f;
    bool panelWas;

    void TickChip()
    {
        RectTransform p = hud != null ? hud.GameOverPanelRect : null;
        bool panelUp = p != null && p.gameObject.activeInHierarchy;
        if (panelUp && !panelWas && (RunBonusCoins > 0 || RunBonusDiamonds > 0)) ShowChip(p);
        panelWas = panelUp;
        if (!panelUp) { HideChip(); return; }
        if (chipT < 0f || chip == null) return;

        chipT += Time.unscaledDeltaTime;
        // after the coin row has slid in (~0.75 s): a stamp-like pop, then a slow breath
        float k = Mathf.Clamp01((chipT - 0.55f) / 0.3f);
        chipGroup.alpha = Mathf.Clamp01(k * 2f);
        float pop = BackOut(k);
        float breath = 1f + 0.025f * Mathf.Sin(chipT * 3f) * k;
        chip.localScale = Vector3.one * (Mathf.LerpUnclamped(1.8f, 1f, pop) * breath);
        chip.anchoredPosition = new Vector2(0f, ChipY());
        if (k > 0f && !chipHaptic) { chipHaptic = true; Haptics.LightImpact(); }
    }
    bool chipHaptic;

    // Below everything it could cover: under the journey strip's glass when it shows (3.12 / 3.15 death screen: the gap
    // between the strip and TAP TO RESTART), else under the coin / diamond rows. Never above the rows - there it sat on
    // the diamond count (user, 2026-12-04).
    float ChipY()
    {
        if (panel == null) return 0f;
        var strip = panel.Find("JourneyStrip") as RectTransform;
        if (strip != null && strip.gameObject.activeInHierarchy)
            return strip.anchoredPosition.y - strip.sizeDelta.y * 0.5f - 54f;
        var row = panel.Find("CoinRow") as RectTransform;
        return row != null ? row.anchoredPosition.y - 112f : 0f;
    }

    void HideChip()
    {
        chipT = -1f;
        if (chip != null && chip.gameObject.activeSelf) chip.gameObject.SetActive(false);
    }

    void ShowChip(RectTransform p)
    {
        if (chip == null || panel != p) Build(p);
        string mode = RunBonusMultiplier >= 1.45f ? "ULTRA" : "HARD";
        chipLabel.text = mode + " BONUS  x" + RunBonusMultiplier.ToString("0.0#", CultureInfo.InvariantCulture);
        chipCoins.text = "+" + RunBonusCoins.ToString("N0", CultureInfo.InvariantCulture);
        chipGems.text = "+" + RunBonusDiamonds.ToString("N0", CultureInfo.InvariantCulture);
        bool coins = RunBonusCoins > 0, gems = RunBonusDiamonds > 0;
        chipCoinIcon.gameObject.SetActive(coins); chipCoins.gameObject.SetActive(coins);
        chipGemIcon.gameObject.SetActive(gems); chipGems.gameObject.SetActive(gems);

        // lay the line out from its measured widths, centred
        chipLabel.ForceMeshUpdate(); chipCoins.ForceMeshUpdate(); chipGems.ForceMeshUpdate();
        const float pad = 30f, gap = 22f, icon = 38f, iconGap = 6f;
        float w = pad + chipLabel.preferredWidth;
        float coinsAt = w + gap;
        if (coins) w = coinsAt + icon + iconGap + chipCoins.preferredWidth;
        float gemsAt = w + gap;
        if (gems) w = gemsAt + icon + iconGap + chipGems.preferredWidth;
        w += pad;
        chip.sizeDelta = new Vector2(w, 56f);
        float x0 = -w * 0.5f;
        PlaceLeft(chipLabel.rectTransform, x0 + pad, chipLabel.preferredWidth + 4f);
        PlaceLeft(chipCoinIcon.rectTransform, x0 + coinsAt, icon);
        PlaceLeft(chipCoins.rectTransform, x0 + coinsAt + icon + iconGap, chipCoins.preferredWidth + 4f);
        PlaceLeft(chipGemIcon.rectTransform, x0 + gemsAt, icon);
        PlaceLeft(chipGems.rectTransform, x0 + gemsAt + icon + iconGap, chipGems.preferredWidth + 4f);

        chip.gameObject.SetActive(true);
        chipGroup.alpha = 0f;
        chipT = 0f;
        chipHaptic = false;
    }

    static void PlaceLeft(RectTransform r, float x, float width)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0f, 0.5f);
        r.anchoredPosition = new Vector2(x, 0f);
        r.sizeDelta = new Vector2(width, r.sizeDelta.y);
    }

    void Build(RectTransform p)
    {
        if (chip != null) Destroy(chip.gameObject);
        panel = p;
        var hud36 = FindFirstObjectByType<Hud36>();
        TMP_FontAsset big = hud36 != null ? hud36.scoreFont : null;
        TMP_FontAsset small = hud36 != null && hud36.labelFont != null ? hud36.labelFont : big;

        var bg = new GameObject("DifficultyBonusChip", typeof(RectTransform), typeof(Image), typeof(CanvasGroup)).GetComponent<Image>();
        bg.transform.SetParent(p, false);
        bg.sprite = MenuIcons.Pill;
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 32f / 28f;
        bg.color = new Color(0.10f, 0.05f, 0.16f, 0.88f);
        bg.raycastTarget = false;
        chip = bg.rectTransform;
        chip.anchorMin = chip.anchorMax = new Vector2(0.5f, 0.5f);
        chip.pivot = new Vector2(0.5f, 0.5f);
        chipGroup = bg.GetComponent<CanvasGroup>();
        chipGroup.blocksRaycasts = false;
        chipGroup.interactable = false;

        chipLabel = Text(chip, "Label", small, 30f, new Color(1f, 0.79f, 0.27f, 1f));
        chipLabel.characterSpacing = 4f;
        chipCoinIcon = Icon(chip, "Coin", MenuIcons.Coin);
        chipCoins = Text(chip, "Coins", big, 36f, new Color(1f, 0.93f, 0.7f, 1f));
        chipGemIcon = Icon(chip, "Diamond", ChUI.Gem != null ? ChUI.Gem : MenuIcons.Coin);
        chipGems = Text(chip, "Diamonds", big, 36f, new Color(0.72f, 0.94f, 1f, 1f));
        chip.gameObject.SetActive(false);
    }

    static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, float size, Color color)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Left;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.rectTransform.sizeDelta = new Vector2(200f, 50f);
        return t;
    }

    static Image Icon(Transform parent, string name, Sprite s)
    {
        var i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.transform.SetParent(parent, false);
        i.sprite = s;
        i.preserveAspect = true;
        i.raycastTarget = false;
        i.rectTransform.sizeDelta = new Vector2(38f, 38f);
        return i;
    }

    static float BackOut(float x) { x = Mathf.Clamp01(x); const float c = 1.70158f; float t = x - 1f; return 1f + (c + 1f) * t * t * t + c * t * t; }
}
