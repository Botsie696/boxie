using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 3.15 death screen (added by LevelUnlockedUI): the FIRST level a player ever unlocks also wins them a character - Fuzzo.
/// The hyper-casual "new skin" moment (Paper.io / Voodoo style), kept short:
///   0.0 s  the screen dims, two sunbursts turn behind a gold "NEW CHARACTER!" ribbon that drops in
///   0.15   a gift box pops up and wiggles harder and harder ...
///   0.7    ... and bursts: flash ring, confetti, the success haptic, the unlock chime - Fuzzo pops out LIVE (rendered on its
///          own little stage every frame: it blinks, looks at you, sways on a turntable, hops now and then)
///   0.85   its name, its line and "FREE · WORTH 1,400" land one after another
///   1.15   a big green EQUIP button pops in (breathing), 0.45 s later a quiet LATER under it
/// EQUIP wears it right away (SaveSystem.Equip + SkinApplier.SwitchTo: the very next run is Fuzzo), a hop + hearts, then it
/// all shrinks away. LATER just closes it - Fuzzo stays in the SHOP either way (granted the moment the gift is due, so an app
/// kill can never lose it). While the card (or the level card before it) is up, a tap never restarts (RunnerHUD asks
/// BlocksRestart). Shown once per save (SaveData.starterGift 0 -> 1 granted -> 2 shown); skipped when Fuzzo is already owned.
/// The level card (LevelUnlockedUI) plays first; it shortens its hold while a gift is waiting (Pending).
/// 2026-12-11 GIFT LADDER (user: "give free characters after every 2 levels unlocked, starting from level 2"): the same card
/// now comes for every second level - level 2 Fuzzo, then Ladder. A gift the player already owns is swapped for the first
/// Spare they do not own (none left: that step is skipped). One card per death screen at most, so a save that is already far
/// ahead catches up one gift per death. State: SaveData.giftLevel (last ladder level given), giftSkin (its character) and
/// starterGift (1 = card still to show, 2 = shown); old saves with Fuzzo handled count as giftLevel 2 (Migrate).
/// 2026-12-12 ShowFreeCard: the same card for a character won anywhere else (the curve rescue quest's cage, through
/// CurveQuestHost.ShowUnlock) - its own overlay, no death screen, no ladder state; the chip says how it was won.
/// </summary>
[DefaultExecutionOrder(1215)]
public class StarterGift315 : MonoBehaviour
{
    public const string GiftSkin = "soul_fuzzo";   // the first gift (level 2)

    /// <summary>Level reached -> the character given (every second level from 2).</summary>
    public static readonly (int level, string skin)[] Ladder =
    {
        (2, "soul_fuzzo"), (4, "pal_raffi"), (6, "soul_pomp"), (8, "pal_hammer"), (10, "pal_nessa"), (12, "soul_sudsy"),
        (14, "pal_iggy"), (16, "soul_zizi"), (18, "pal_plume"), (20, "soul_frosty"), (22, "pal_duchess"), (24, "pal_toasty"),
        (26, "pal_lolly"), (28, "pal_flossy"), (30, "pal_stompy"),
    };

    /// <summary>Given instead when the player already owns a step's character (the first one they do not own).</summary>
    static readonly string[] Spares = { "pal_melon", "pal_swirl", "pal_shelby", "soul_blorp", "soul_fizzo", "pal_stacky", "pal_chirp", "pal_kit" };

    /// <summary>The character the current card shows (the last one granted).</summary>
    public static string CardSkin => string.IsNullOrEmpty(SaveSystem.Data.giftSkin) ? GiftSkin : SaveSystem.Data.giftSkin;

    /// <summary>Daily / other giveaways: keep this character back - it is a ladder gift still to come, or the card not yet shown.</summary>
    public static bool Reserved(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        SaveData d = SaveSystem.Data;
        Migrate(d);
        if (d.starterGift == 1 && id == CardSkin) return true;
        foreach (var step in Ladder)
            if (step.skin == id && step.level > d.giftLevel) return true;
        return false;
    }

    /// <summary>The ladder level whose gift is still to come at or after `level` and its character (0 / null = none).</summary>
    public static (int level, string skin) NextGift()
    {
        SaveData d = SaveSystem.Data;
        Migrate(d);
        foreach (var step in Ladder)
            if (step.level > d.giftLevel) return step;
        return (0, null);
    }

    static void Migrate(SaveData d)
    {
        if (d.giftLevel == 0 && d.starterGift >= 1)   // a save from before the ladder: Fuzzo's step was already handled
        {
            d.giftLevel = 2;
            if (string.IsNullOrEmpty(d.giftSkin)) d.giftSkin = GiftSkin;
        }
    }

    static string Pick(SkinCatalog cat, string preferred)
    {
        if (cat.Find(preferred) != null && !SaveSystem.ReallyOwns(preferred)) return preferred;
        foreach (string s in Spares)
            if (cat.Find(s) != null && !SaveSystem.ReallyOwns(s)) return s;
        return null;
    }

    static StarterGift315 live;

    /// <summary>A gift was granted and its card is still to be shown (the level card shortens its hold).</summary>
    public static bool Pending => SaveSystem.Data.starterGift == 1;

    /// <summary>RunnerHUD: no tap-to-restart now (the gift card is up, or about to come after the level card). A gift held
    /// up longer than MaxTapHold never keeps the restart locked: it simply tries again on the next death screen.</summary>
    public static bool BlocksRestart => live != null && (live.seq != null || (live.waiting && live.waitT < MaxTapHold) || Time.unscaledTime < live.blockUntil);
    const float MaxTapHold = 9f;

    CubeRailRunner runner;
    RunnerHUD hud;
    LevelUnlockedUI levelUI;
    Revive312 revive;
    TMP_FontAsset fTitle, fBody;
    RectTransform root;
    Coroutine seq;
    bool panelWas, waiting, chosen, equipChosen, noted, shownHere;
    float waitT, blockUntil;
    Stage stage;
    // ShowFreeCard: a card on its own (no death screen, no ladder state)
    bool standalone;
    string soloSkin;
    System.Action<bool> soloDone;
    GameObject soloEvents;

    /// <summary>The NEW CHARACTER card for a character won outside the death screen (the curve rescue quest's cage: the skin is
    /// already granted). Its own overlay canvas over everything; done(true) = EQUIP was pressed (it is equipped), false = LATER.</summary>
    public static void ShowFreeCard(string skinId, System.Action<bool> done)
    {
        var go = new GameObject("FreeCharacterCard");
        var c = go.AddComponent<StarterGift315>();
        c.standalone = true;
        c.soloSkin = skinId;
        c.soloDone = done;
    }

    void Start()
    {
        if (standalone)
        {
            // the game's fonts (loaded by any scene with the HUD); a scene without them falls back to TMP's default
            foreach (TMP_FontAsset fa in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (fa == null) continue;
                if (fTitle == null && fa.name.StartsWith("Sniglet-ExtraBold")) fTitle = fa;
                else if (fBody == null && fa.name.StartsWith("VarelaRound-Regular")) fBody = fa;
            }
            if (fTitle == null) fTitle = TMP_Settings.defaultFontAsset;
            if (fBody == null) fBody = fTitle;
            if (EventSystem.current == null && FindFirstObjectByType<EventSystem>() == null)
                soloEvents = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Build();
            seq = StartCoroutine(Show());
            return;
        }
        runner = FindFirstObjectByType<CubeRailRunner>();
        hud = runner != null ? runner.GetComponent<RunnerHUD>() : null;
        if (hud == null) { enabled = false; return; }
        levelUI = GetComponent<LevelUnlockedUI>();
        revive = FindFirstObjectByType<Revive312>();
        var h36 = FindFirstObjectByType<Hud36>();
        if (h36 != null) { fTitle = h36.scoreFont; fBody = h36.labelFont != null ? h36.labelFont : h36.scoreFont; }
        live = this;
        Build();
    }

    void OnDestroy()
    {
        if (live == this) live = null;
        if (soloEvents != null) Destroy(soloEvents);
        stage?.Dispose();
        stage = null;
    }

    void Build()
    {
        var go = new GameObject("StarterGiftCanvas", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = standalone ? 2000 : 145;   // a free card (curve quest) sits over that scene's whole HUD   // over the death screen (100), its cards (120-131), the level card (125) and the revive (140); under pause (300)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();   // EQUIP / LATER, and the dim swallows every other tap
        root = ChUI.Rect(go.transform, "Root");
        MainMenuController.Stretch(root);
    }

    bool PanelUp => hud.GameOverPanelRect != null && hud.GameOverPanelRect.gameObject.activeInHierarchy;

    /// <summary>Is a gift due at this death screen? Grants it on the spot (state 1) so it can never be lost.</summary>
    /// allowNew false = only a card already granted (one new gift per death screen).
    static bool GiftDue(bool allowNew = true)
    {
        SaveData d = SaveSystem.Data;
        if (EndlessRun.Active || SaveSystem.RealHighestCheckpoint < 2) return false;
        Migrate(d);
        if (d.starterGift == 1) return true;   // granted, its card still to show
        if (!allowNew) return false;
        int high = SaveSystem.RealHighestCheckpoint;
        // 2026-12-12 (user: "completing Toy Kingdom, each time I die I get a free character"): a save that is past several
        // steps at once (a level jump, the ladder arriving on an old save) used to catch up ONE GIFT PER DEATH. Now only the
        // newest step reached gives a character - one card - and the steps passed on the way count as handled.
        int first = -1, last = -1;
        for (int i = 0; i < Ladder.Length; i++)
        {
            if (Ladder[i].level <= d.giftLevel) continue;
            if (Ladder[i].level > high) break;
            if (first < 0) first = i;
            last = i;
        }
        if (last < 0) return false;
        SkinCatalog cat = SkinCatalog.Load();
        if (cat == null) return false;
        var step = Ladder[last];
        // never a character they already have (bought, won, a daily gift): the passed steps' characters first, then a spare
        string skin = null;
        for (int i = first; i <= last && skin == null; i++)
            if (cat.Find(Ladder[i].skin) != null && cat.Find(Ladder[i].skin).id == Ladder[i].skin && !SaveSystem.ReallyOwns(Ladder[i].skin)) skin = Ladder[i].skin;
        if (skin == null) skin = Pick(cat, step.skin);
        d.giftLevel = step.level;
        if (skin == null) { d.starterGift = 2; SaveSystem.MarkDirty(); return false; }   // owns all of them: nothing to give
        SaveSystem.GrantSkin(skin);
        d.giftSkin = skin;
        d.starterGift = 1;
        SaveSystem.MarkDirty();
        Debug.Log("[StarterGift] level " + step.level + " gift " + skin + " granted (highest level " + high + (last > first ? ", " + (last - first) + " passed steps skipped" : "") + "), card due on this death screen");
        Telemetry.Event("starter_gift", ("skin", skin), ("step", "granted"), ("level", high), ("gift_level", step.level));
        return true;
    }

    // 2026-12-07 fix ("if they don't die in level 2 and make it to 3 or 4 it never comes"): the gift used to be decided only
    // on the one frame the death screen came up, and was given up for that screen after 12 s. Now every frame of the death
    // screen asks again (cheap: a save field once it is shown) and nothing gives up while the screen is up - whichever level
    // the first death after level 1 is in, the card comes; only the restart lock lets go after MaxTapHold.
    void Update()
    {
        if (hud == null) return;
        bool up = PanelUp;
        if (up && !panelWas) { waitT = 0f; noted = false; shownHere = false; }
        if (!up)
        {
            if (panelWas && waiting && seq == null)
                Debug.Log("[StarterGift] death screen left before the card showed: it comes on the next one");
            waiting = false;   // restarted / left before it showed: Pending stays, the next death screen shows it
            panelWas = false;
            return;
        }
        panelWas = true;
        if (seq != null) return;

        waiting = GiftDue(!shownHere);
        if (!waiting) return;
        waitT += Time.unscaledDeltaTime;
        bool levelCardDone = levelUI == null || !levelUI.Busy || levelUI.InHold || waitT > 8f;   // (failsafe: never wait on it for long)
        bool reviveUp = revive != null && revive.Offering;
        if (levelCardDone && !reviveUp && !MenuLoader.Busy && waitT > 0.35f)
        {
            waiting = false;
            shownHere = true;
            seq = StartCoroutine(Show());
            return;
        }
        if (!noted && waitT > MaxTapHold)
        {
            noted = true;
            Debug.Log("[StarterGift] still held up after " + MaxTapHold + " s (level card " + (levelUI != null && levelUI.Busy)
                      + ", revive " + reviveUp + ", menu load " + MenuLoader.Busy + "): restart is free again, the card keeps waiting");
        }
    }

    /// <summary>Dev check: shows the card now for the current gift (Fuzzo on a fresh save), granting it for real; the save's
    /// starterGift goes to 2.</summary>
    public void DebugShow()
    {
        if (seq != null) return;
        SaveSystem.GrantSkin(CardSkin);
        seq = StartCoroutine(Show());
    }

    // ------------------------------------------------------------------ the card

    static IEnumerator Wait(float s) { for (float x = 0f; x < s; x += Time.unscaledDeltaTime) yield return null; }

    /// <summary>One line that shrinks (never below 45 %) until it is no wider than maxW.</summary>
    static void FitLine(TextMeshProUGUI t, float maxW)
    {
        float w = t.GetPreferredValues(t.text).x;
        if (w > maxW && w > 0f) t.fontSize = Mathf.Max(t.fontSize * 0.45f, t.fontSize * maxW / w);
    }

    IEnumerator Show()
    {
        SkinCatalog cat = SkinCatalog.Load();
        string gift = standalone ? soloSkin : CardSkin;
        CubeSkin sk = cat != null ? cat.Find(gift) : null;
        if (sk != null && sk.id != gift) sk = null;   // (Find falls back to another skin for an unknown id)
        if (sk == null)
        {
            seq = null;
            if (standalone) { soloDone?.Invoke(false); soloDone = null; Destroy(gameObject); yield break; }
            SaveSystem.Data.starterGift = 2; SaveSystem.MarkDirty(); yield break;   // (benched meanwhile: drop the card)
        }
        if (!standalone)
        {
            SaveSystem.Data.starterGift = 2;
            SaveSystem.MarkDirty();
        }
        string ev = standalone ? "curve_unlock_card" : "starter_gift";
        chosen = equipChosen = false;

        Color accent = sk.uiColor;
        accent.a = 1f;
        if (accent.maxColorComponent < 0.35f) accent = ChUI.Cyan;
        Color accentHi = Color.Lerp(accent, Color.white, 0.45f);
        Color navy = new Color(0.02f, 0.03f, 0.08f, 1f);

        var b = ChUI.Rect(root, "Gift");
        MainMenuController.Stretch(b);
        var group = b.gameObject.AddComponent<CanvasGroup>();

        // dim (full screen, swallows taps), then the safe area for the content
        var dim = ChUI.Img(b, "Dim", null, new Color(navy.r, navy.g, navy.b, 0f));
        MainMenuController.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        var safe = ChUI.Rect(b, "Safe");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();
        var body = ChUI.Rect(safe, "Body");
        ChUI.Place(body, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080f, 1920f), new Vector2(0.5f, 0.5f));

        Vector2 hero = new Vector2(0f, 150f);
        var raysA = ChUI.Img(body, "RaysA", JourneyIcons.Rays, new Color(accent.r, accent.g, accent.b, 0f));
        ChUI.Place(raysA.rectTransform, hero, new Vector2(1500f, 1500f));
        var raysB = ChUI.Img(body, "RaysB", JourneyIcons.Rays, new Color(1f, 0.85f, 0.4f, 0f));
        ChUI.Place(raysB.rectTransform, hero, new Vector2(1100f, 1100f));
        var glow = ChUI.Img(body, "Glow", ChallengeIcons.Glow, new Color(accentHi.r, accentHi.g, accentHi.b, 0f));
        ChUI.Place(glow.rectTransform, hero, new Vector2(980f, 980f));

        // the ribbon
        var ribbonR = ChUI.Rect(body, "Ribbon");
        ChUI.Place(ribbonR, new Vector2(0f, 700f), new Vector2(780f, 130f));
        var ribbonShadow = ChUI.Pill(ribbonR, "Shadow", new Color(0f, 0f, 0f, 0.35f), 130f);
        ChUI.Place(ribbonShadow.rectTransform, new Vector2(0f, -10f), new Vector2(780f, 130f));
        var ribbon = ChUI.Pill(ribbonR, "Face", ChUI.Gold, 130f);
        ChUI.Place(ribbon.rectTransform, Vector2.zero, new Vector2(780f, 130f));
        var head = ChUI.Text(ribbonR, "Head", fTitle, 62f, new Color(0.16f, 0.09f, 0.02f, 1f));
        MainMenuController.Stretch(head.rectTransform);
        head.rectTransform.offsetMin = new Vector2(0f, 4f);
        head.text = "NEW CHARACTER!";
        head.characterSpacing = 3f;
        ribbonR.anchoredPosition = new Vector2(0f, 1150f);

        // the gift box
        var box = ChUI.Img(body, "Box", DailyIcons315.Gift, ChUI.Gold);
        ChUI.Place(box.rectTransform, hero, new Vector2(330f, 330f));
        box.rectTransform.localScale = Vector3.zero;
        var ring = ChUI.Img(body, "Ring", JourneyIcons.ThinRing, new Color(1f, 1f, 1f, 0f));
        ChUI.Place(ring.rectTransform, hero, new Vector2(320f, 320f));

        // the character, live
        stage?.Dispose();
        stage = new Stage(sk);
        var face = new GameObject("Character", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        face.transform.SetParent(body, false);
        face.raycastTarget = false;
        face.texture = stage.Texture;
        ChUI.Place(face.rectTransform, hero, new Vector2(760f, 760f));
        face.rectTransform.localScale = Vector3.zero;

        // name, line, value chip
        var nameT = ChUI.Text(body, "Name", fTitle, 120f, Color.white);
        ChUI.Place(nameT.rectTransform, new Vector2(0f, -310f), new Vector2(900f, 150f));
        nameT.text = sk.displayName.ToUpperInvariant();
        nameT.characterSpacing = 4f;
        nameT.outlineWidth = 0.16f;
        nameT.outlineColor = new Color32(10, 14, 40, 255);
        nameT.rectTransform.localScale = Vector3.zero;
        var lineT = ChUI.Text(body, "Line", fBody, 38f, new Color(1f, 1f, 1f, 0f));
        ChUI.Place(lineT.rectTransform, new Vector2(0f, -392f), new Vector2(940f, 56f));
        lineT.text = string.IsNullOrEmpty(sk.tagline) ? (standalone ? "Freed from the cage - yours to keep!" : "Yours to keep!") : sk.tagline;
        // a long name (STORMHAMMER) or line shrinks to what the screen shows: the 1080 body is wider than a tall phone's
        // canvas (~980), so a 120 pt name used to run to the screen edges
        Canvas.ForceUpdateCanvases();
        float visW = safe.rect.width > 1f ? Mathf.Min(1080f, safe.rect.width) : 1080f;
        FitLine(nameT, Mathf.Min(780f, visW - 200f));   // ~100 units clear of each screen edge (the outline + pop overshoot too)
        FitLine(lineT, Mathf.Min(880f, visW - 140f));
        var chipR = ChUI.Rect(body, "Chip");
        ChUI.Place(chipR, new Vector2(0f, -478f), new Vector2(520f, 80f));
        var chipBack = ChUI.Pill(chipR, "Back", new Color(0.09f, 0.11f, 0.22f, 1f), 80f);
        MainMenuController.Stretch(chipBack.rectTransform);
        var chipT = ChUI.Text(chipR, "Text", fTitle, 34f, ChUI.Gold, TextAlignmentOptions.Center);
        ChUI.Place(chipT.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(480f, 70f), new Vector2(0.5f, 0.5f));
        // the coin sits right before the price (measured once the text has laid out)
        // rescue-only characters (never on sale) say so instead of a price
        bool priced = sk.Price > 0;
        chipT.text = !priced ? "RESCUE EXCLUSIVE" : (standalone ? "RESCUED  ·  WORTH      " : "FREE  ·  WORTH      ") + ChUI.N(Mathf.Max(0, sk.Price));
        chipT.ForceMeshUpdate();
        var chipCoin = ChUI.Img(chipR, "Coin", MenuIcons.Coin, Color.white);
        chipCoin.preserveAspect = true;
        chipCoin.gameObject.SetActive(priced);
        float coinX = 0f;
        var ti = chipT.textInfo;
        int gap = chipT.text.IndexOf("      ", System.StringComparison.Ordinal);
        if (gap >= 0 && gap + 5 < ti.characterCount)
            coinX = (ti.characterInfo[gap + 1].origin + ti.characterInfo[gap + 5].xAdvance) * 0.5f;
        ChUI.Place(chipCoin.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(coinX, 0f), new Vector2(44f, 44f), new Vector2(0.5f, 0.5f));
        chipT.characterSpacing = 2f;
        chipR.localScale = Vector3.zero;

        // EQUIP + LATER
        var equipR = ChUI.Rect(body, "Equip");
        ChUI.Place(equipR, new Vector2(0f, -640f), new Vector2(620f, 156f));
        var equipShadow = ChUI.Pill(equipR, "Shadow", new Color(0.03f, 0.2f, 0.1f, 1f), 156f);
        ChUI.Place(equipShadow.rectTransform, new Vector2(0f, -12f), new Vector2(620f, 156f));
        var equipFace = ChUI.Pill(equipR, "Face", ChUI.Green, 156f);
        ChUI.Place(equipFace.rectTransform, Vector2.zero, new Vector2(620f, 156f));
        var equipT = ChUI.Text(equipFace.rectTransform, "Label", fTitle, 70f, Color.white);
        MainMenuController.Stretch(equipT.rectTransform);
        equipT.rectTransform.offsetMin = new Vector2(0f, 6f);
        equipT.text = "EQUIP";
        equipT.characterSpacing = 6f;
        equipT.outlineWidth = 0.14f;
        equipT.outlineColor = new Color32(8, 70, 36, 255);
        ChUI.Button(equipFace, () => Choose(true));
        equipR.localScale = Vector3.zero;

        var laterR = ChUI.Rect(body, "Later");
        ChUI.Place(laterR, new Vector2(0f, -790f), new Vector2(380f, 110f));
        var laterHit = ChUI.Img(laterR, "Hit", null, new Color(1f, 1f, 1f, 0f));
        MainMenuController.Stretch(laterHit.rectTransform);
        var laterT = ChUI.Text(laterR, "Label", fBody, 40f, new Color(1f, 1f, 1f, 0f));
        MainMenuController.Stretch(laterT.rectTransform);
        laterT.text = "LATER";
        laterT.characterSpacing = 6f;
        Button laterBtn = ChUI.Button(laterHit, () => Choose(false));
        laterBtn.interactable = false;

        // ---------------------------------------------------------- timeline (unscaled seconds)
        const float boxIn = 0.15f, burstAt = 0.7f, equipAt = 1.15f, laterAt = 1.6f;
        bool burst = false, equipShown = false;
        float t = 0f, hopT = -1f, nextHop = 2.4f;
        while (!chosen)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;

            dim.color = new Color(navy.r, navy.g, navy.b, 0.975f * ChUI.EaseOut(t / 0.22f));   // (UI blends in linear: the level stays a faint silhouette)
            float raysIn = Mathf.Clamp01(t / 0.4f);
            raysA.color = new Color(accent.r, accent.g, accent.b, (burst ? 0.5f : 0.22f) * raysIn);
            raysB.color = new Color(1f, 0.85f, 0.4f, (burst ? 0.22f : 0.08f) * raysIn);
            raysA.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 16f);
            raysB.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 24f);
            float g = burst ? 0.4f + 0.08f * Mathf.Sin(t * 4f) : 0.18f * raysIn;
            glow.color = new Color(accentHi.r, accentHi.g, accentHi.b, g);

            // ribbon drop + settle wobble
            float rk = ChUI.Back((t - 0.05f) / 0.38f);
            ribbonR.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(1150f, 700f, rk));
            ribbonR.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 13f) * 4f * Mathf.Clamp01(1f - (t - 0.3f) / 0.6f) * (t > 0.3f ? 1f : 0f));

            if (!burst)
            {
                // the box pops, then wiggles harder and harder
                float bk = ChUI.Back((t - boxIn) / 0.25f);
                float shake = Mathf.Clamp01((t - boxIn - 0.2f) / (burstAt - boxIn - 0.2f));
                float s = bk * (1f + 0.12f * shake * Mathf.Abs(Mathf.Sin(t * 38f)));
                box.rectTransform.localScale = new Vector3(s, s, 1f);
                box.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 44f) * 14f * shake * shake);
                if (t >= burstAt)
                {
                    burst = true;
                    box.gameObject.SetActive(false);
                    Haptics.Success();
                    GameAudio.Play(Sfx.Unlock);
                    StartCoroutine(Confetti(body, hero, accent, 46));
                    Sparkles(body, hero, accentHi, 20, 420f);
                    Telemetry.Event(ev, ("skin", gift), ("step", "shown"));
                }
            }
            else
            {
                float since = t - burstAt;
                // flash ring
                float fk = Mathf.Clamp01(since / 0.5f);
                ring.rectTransform.localScale = Vector3.one * (1f + 3.4f * ChUI.EaseOut(fk));
                ring.color = new Color(1f, 1f, 1f, 0.95f * (1f - fk));
                // the character pops out, then idles: a bob and, now and then, a hop with squash and stretch
                float pk = ChUI.Back(since / 0.42f);
                float bob = 1f + 0.025f * Mathf.Sin(t * 3.2f);
                Vector3 hopScale = Vector3.one;
                Vector2 hopPos = Vector2.zero;
                if (since > nextHop && hopT < 0f) hopT = 0f;
                if (hopT >= 0f)
                {
                    hopT += dt;
                    float h = hopT / 0.55f;
                    if (h >= 1f) { hopT = -1f; nextHop = since + Random.Range(1.6f, 2.6f); }
                    else
                    {
                        float up = Mathf.Sin(Mathf.Clamp01((h - 0.15f) / 0.7f) * Mathf.PI);
                        hopPos = new Vector2(0f, 70f * up);
                        float sq = h < 0.15f ? Mathf.Sin(h / 0.15f * Mathf.PI) : (h > 0.85f ? Mathf.Sin((h - 0.85f) / 0.15f * Mathf.PI) : 0f);
                        hopScale = new Vector3(1f + 0.12f * sq - 0.05f * up, 1f - 0.12f * sq + 0.07f * up, 1f);
                    }
                }
                face.rectTransform.localScale = Vector3.Scale(new Vector3(pk * bob, pk * bob, 1f), hopScale);
                face.rectTransform.anchoredPosition = hero + hopPos;
                stage.Turn(since);

                nameT.rectTransform.localScale = Vector3.one * ChUI.Back((since - 0.15f) / 0.32f);
                lineT.color = new Color(1f, 1f, 1f, 0.78f * Mathf.Clamp01((since - 0.25f) / 0.25f));
                chipR.localScale = Vector3.one * ChUI.Back((since - 0.35f) / 0.3f);
            }

            if (t >= equipAt)
            {
                if (!equipShown) { equipShown = true; GameAudio.Play(Sfx.Go, 0.6f); }
                float ek = ChUI.Back((t - equipAt) / 0.32f);
                float breathe = t > equipAt + 0.4f ? 1f + 0.045f * Mathf.Sin((t - equipAt) * 5.5f) : 1f;
                equipR.localScale = new Vector3(ek * breathe, ek * breathe, 1f);
            }
            if (t >= laterAt)
            {
                laterBtn.interactable = true;
                laterT.color = new Color(1f, 1f, 1f, 0.62f * Mathf.Clamp01((t - laterAt) / 0.3f));
            }
            yield return null;
        }

        // ---------------------------------------------------------- the choice
        laterBtn.interactable = false;
        equipFace.raycastTarget = false;
        if (equipChosen)
        {
            CubeSkin was = SkinCatalog.Load() != null ? SkinCatalog.Load().Equipped : null;
            SaveSystem.Equip(gift);
            var applier = FindFirstObjectByType<SkinApplier>();
            bool now = applier != null && applier.SwitchTo(sk);
            Telemetry.Event(ev, ("skin", gift), ("step", "equip"), ("live", now ? 1 : 0), ("from", was != null ? was.id : ""));
            Haptics.MediumImpact();
            GameAudio.Play(Sfx.Equip);
            equipT.text = "EQUIPPED!";
            equipFace.color = Color.Lerp(ChUI.Green, Color.white, 0.25f);
            Sparkles(body, hero, ChUI.Gold, 16, 360f);
            Sparkles(body, new Vector2(0f, -640f), Color.white, 12, 260f);
            // a happy double hop
            for (float x = 0f; x < 0.75f; x += Time.unscaledDeltaTime)
            {
                float h = (x % 0.375f) / 0.375f;
                float up = Mathf.Sin(h * Mathf.PI);
                face.rectTransform.anchoredPosition = hero + new Vector2(0f, 90f * up);
                face.rectTransform.localScale = new Vector3(1f - 0.06f * up, 1f + 0.08f * up, 1f);
                equipR.localScale = Vector3.one * (1f + 0.1f * Mathf.Sin(Mathf.Clamp01(x / 0.3f) * Mathf.PI));
                stage.Turn(x + 3f);
                yield return null;
            }
        }
        else
        {
            Telemetry.Event(ev, ("skin", gift), ("step", "later"));
            GameAudio.Play(Sfx.UiBack);
        }

        // out: everything shrinks a little and fades, the dim last
        Vector3 s0 = body.localScale;
        for (float x = 0f; x < 0.3f; x += Time.unscaledDeltaTime)
        {
            float k = ChUI.EaseInOut(x / 0.3f);
            body.localScale = s0 * (1f - 0.12f * k);
            group.alpha = 1f - k;
            if (stage != null) stage.Turn(4f + x);
            yield return null;
        }
        Destroy(b.gameObject);
        stage?.Dispose();
        stage = null;
        blockUntil = Time.unscaledTime + 0.3f;   // the finger that pressed LATER / EQUIP never restarts as it lifts
        seq = null;
        if (standalone)
        {
            System.Action<bool> done = soloDone;
            soloDone = null;
            Destroy(gameObject);
            done?.Invoke(equipChosen);
        }
    }

    /// <summary>Dev / probe: presses EQUIP (true) or LATER (false).</summary>
    public void DebugChoose(bool equip) => Choose(equip);
    public bool Showing => seq != null;

    void Choose(bool equip)
    {
        if (chosen) return;
        chosen = true;
        equipChosen = equip;
    }

    // ------------------------------------------------------------------ fx

    void Sparkles(RectTransform parent, Vector2 at, Color c, int n, float dist)
    {
        for (int i = 0; i < n; i++)
        {
            float a = i / (float)n * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            Color col = i % 3 == 0 ? Color.white : (i % 3 == 1 ? c : ChUI.Gold);
            Vector2 travel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * dist * Random.Range(0.55f, 1.1f);
            StartCoroutine(Spark(parent, at, travel, col, Random.Range(26f, 52f), Random.Range(0.55f, 0.9f)));
        }
    }

    IEnumerator Spark(RectTransform parent, Vector2 o, Vector2 travel, Color c, float size, float life)
    {
        var img = ChUI.Img(parent, "Spark", Random.value < 0.5f ? ChallengeIcons.Sparkle : MenuIcons.Spark, c);
        var r = img.rectTransform;
        ChUI.Place(r, o, new Vector2(size, size));
        for (float t = 0f; t < life && r != null; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / life);
            r.anchoredPosition = o + travel * ChUI.EaseOut(k);
            r.localRotation = Quaternion.Euler(0f, 0f, k * 200f);
            img.color = new Color(c.r, c.g, c.b, 1f - k * k);
            yield return null;
        }
        if (r != null) Destroy(r.gameObject);
    }

    // Paper confetti: thin strips shot up and out, falling under gravity, fluttering (x-scale flips) as they spin.
    IEnumerator Confetti(RectTransform parent, Vector2 at, Color accent, int n)
    {
        Color[] palette = { accent, ChUI.Gold, Color.white, new Color(1f, 0.45f, 0.65f, 1f), ChUI.Green, Color.Lerp(accent, Color.white, 0.5f) };
        var bits = new List<(RectTransform r, Image img, Vector2 v, float spin, float flutter, Color c)>(n);
        for (int i = 0; i < n; i++)
        {
            Color c = palette[i % palette.Length];
            var img = ChUI.Img(parent, "Confetti", null, c);
            var r = img.rectTransform;
            ChUI.Place(r, at, new Vector2(Random.Range(14f, 22f), Random.Range(28f, 44f)));
            float a = Random.Range(20f, 160f) * Mathf.Deg2Rad;
            Vector2 v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(900f, 1900f);
            bits.Add((r, img, v, Random.Range(-720f, 720f), Random.Range(8f, 16f), c));
        }
        const float life = 1.5f;
        for (float t = 0f; t < life; t += Time.unscaledDeltaTime)
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < bits.Count; i++)
            {
                var b = bits[i];
                if (b.r == null) continue;
                b.v.y -= 2600f * dt;
                b.v *= 1f - 1.6f * dt;   // air drag: a burst, then a drift
                b.r.anchoredPosition += b.v * dt;
                b.r.localRotation = Quaternion.Euler(0f, 0f, b.spin * t);
                b.r.localScale = new Vector3(Mathf.Cos(t * b.flutter), 1f, 1f);
                b.img.color = new Color(b.c.r, b.c.g, b.c.b, 1f - Mathf.Clamp01((t - life * 0.6f) / (life * 0.4f)));
                bits[i] = b;
            }
            yield return null;
        }
        foreach (var b in bits) if (b.r != null) Destroy(b.r.gameObject);
    }

    // ------------------------------------------------------------------ the live character stage

    /// <summary>The gift character on its own little stage far above the level, rendered every frame into a texture (the
    /// still CharacterPortrait315 shot, but alive: blinks, glances at the camera, sways on a turntable). Fog is off for its
    /// camera only; a small fill light keeps it bright on dark levels. Torn down with Dispose.</summary>
    sealed class Stage
    {
        static readonly Vector3 Origin = new Vector3(-7000f, 3400f, 0f);
        const int StageLayer = 30;   // unnamed and unused by the game (31 is an editor test tool's)
        readonly GameObject holder;
        readonly Transform pivot;
        readonly Camera cam;
        readonly RenderTexture rt;
        bool fogWas;

        public Texture Texture => rt;

        public Stage(CubeSkin sk)
        {
            rt = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32) { name = "StarterGift315", antiAliasing = 4 };
            holder = new GameObject("StarterGiftStage");
            holder.transform.position = Origin;
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(holder.transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 14f;
            cam.allowHDR = false;
            cam.cullingMask = 1 << StageLayer;   // its own layer only: level backdrops drawn in clip space never get in
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            camGo.transform.localPosition = new Vector3(0f, 0.12f, -3.6f);
            camGo.transform.localRotation = Quaternion.Euler(2f, 0f, 0f);
            cam.targetTexture = rt;

            var lightGo = new GameObject("Fill");
            lightGo.transform.SetParent(holder.transform, false);
            lightGo.transform.localPosition = new Vector3(0.9f, 1.4f, -2.2f);
            var fill = lightGo.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.range = 6f;
            fill.intensity = 1.2f;
            fill.shadows = LightShadows.None;

            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(holder.transform, false);
            pivot.localPosition = new Vector3(0f, -0.05f, 0.2f);
            if (sk.characterPrefab != null)
            {
                GameObject ch = Object.Instantiate(sk.characterPrefab, pivot, false);
                ch.transform.localPosition = Vector3.zero;
                ch.transform.localRotation = Quaternion.identity;
                var soul = ch.GetComponent<SoulCharacter>();
                if (soul != null) soul.viewCamera = cam;
                var hero = ch.GetComponent<HeroCharacter>();
                if (hero != null) hero.viewCamera = cam;
            }
            if (sk.attachedParticles != null) Object.Instantiate(sk.attachedParticles, pivot, false);
            foreach (Transform tr in holder.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = StageLayer;
            fill.cullingMask = 1 << StageLayer;   // the fill light touches the stage only
            Turn(0f);
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        /// <summary>The turntable: a 3/4 view swaying side to side, tipped a little toward the camera.</summary>
        public void Turn(float t)
        {
            if (pivot == null) return;
            pivot.localRotation = Quaternion.Euler(-12f, 0f, 0f) * Quaternion.Euler(0f, 180f - 24f * Mathf.Sin(t * 1.1f) - 8f, 0f);
        }

        void Begin(ScriptableRenderContext ctx, Camera c) { if (c != cam) return; fogWas = RenderSettings.fog; RenderSettings.fog = false; }
        void End(ScriptableRenderContext ctx, Camera c) { if (c != cam) return; RenderSettings.fog = fogWas; }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            if (cam != null) cam.targetTexture = null;
            if (holder != null) Object.Destroy(holder);
            if (rt != null) { rt.Release(); Object.Destroy(rt); }
        }
    }
}
