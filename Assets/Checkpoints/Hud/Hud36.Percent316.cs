using UnityEngine;

/// <summary>
/// 3.16 only (Scene316.Active, not endless): the top-centre score shows HOW FAR THROUGH THE LEVEL the run is, as the
/// death screen's big number and the map's BEST % already do, instead of the leg count. The leg score is still kept
/// (leaderboards, challenges, analytics read DynamicPathGenerator.Score / DisplayScore, untouched).
///   number   "64%" - the % sign at 66% size on the digits' baseline; tabular digits so the pill never jitters. It counts
///            up 1% at a time to each new leg's value (a 40-leg level moves 2.5% a leg: a roll, never a jump), and it is
///            the death screen's own number (whole legs, floored), so the two always agree.
///   ring     a thin border round the pill filling clockwise from top centre (PillRing316). It also creeps along the
///            leg being run, so it is always moving - the "% only changes per leg" downside is gone.
///   best     a short line across the border at the furthest the player has been in this level (the map's BEST %);
///            passing it flashes the line gold, punches the pill, a light haptic and "NEW BEST" under the pill. Shown
///            only on a level not cleared yet (a cleared level's best is 100%). "BEST 71%" shows under the pill for a
///            moment as each run starts, so the line is understood.
///   door     the ring closes to 100%, glows, then unwinds into the next level while its colours blend in.
///   last     the last world has no door: legs in it, the ring racing the player's record there (as the death screen).
/// Colours per level from the world's own palette (ArrivalTheme: the NEW WORLD title's colours), so every level -
/// including those past the 10 HUD looks - has its own ring.
/// </summary>
public partial class Hud36
{
    bool pct316;
    PillRing316 ring316;
    HudThemer311 themer316;
    CheckpointSet pSet;
    int pLevel = -1, pNum = -1, pScoreSeen = -1, pA, pB, pRunScore = -1, pFurthestBefore;
    float pShown, pRing, pBestFrac = -1f, pBestFlash, pDoorT = -1f, pMsgT, pMsgDur, pGlow, pThemeT = 1f;
    bool pLive, pBestPassed, pLastWorld, pMsgGold;
    string pMsg = "";
    Color pFill, pHead, pTick, pShade, pFill0, pHead0, pTick0, pShade0, pFill1, pHead1, pTick1, pShade1;

    const float DoorCloseSec = 0.32f, DoorUnwindSec = 0.42f;

    void BuildPct316()
    {
        pct316 = Scene316.Active && !EndlessRun.Active;
        if (!pct316) return;
        var go = new GameObject("ProgressRing316", typeof(RectTransform), typeof(CanvasRenderer), typeof(PillRing316));
        go.transform.SetParent(scorePill, false);
        ring316 = go.GetComponent<PillRing316>();
        ring316.raycastTarget = false;
        MainMenuController.Stretch(ring316.rectTransform);
        ring316.stroke = 9f;   // the bigger % pill (Hud36.PctPillGrow)
        themer316 = FindFirstObjectByType<HudThemer311>();
        bestText.text = "";
    }

    CheckpointSet PSet()
    {
        if (pSet == null)
        {
            var dir = FindFirstObjectByType<LookTransitionDirector>();
            pSet = dir != null ? StartLevelAB.Map(dir.checkpoints) : null;
        }
        return pSet;
    }

    /// <summary>Hud36.Update's score step in 3.16. False = not in % mode (the leg score shows as before).</summary>
    bool UpdatePct316(float dt)
    {
        if (!pct316) return false;
        CheckpointSet set = PSet();
        if (set == null || set.Count == 0) { ring316.gameObject.SetActive(false); return false; }

        // a run going live: a restart (score went back) captures the best to beat; a revive keeps the one it had
        bool live = !runner.IsWaitingToStart && !runner.IsGameOver;
        int s = gen.Score;
        if (live && !pLive && (pRunScore < 0 || s < pRunScore))
        {
            pFurthestBefore = JourneyProgress.Furthest;
            pLevel = -1;   // re-read the level, snap the ring (no door animation on a restart)
            pMsgT = 0f;
        }
        if (live) pRunScore = s;
        pLive = live;

        // the level the run is in (only re-read when a leg is scored)
        if (s != pScoreSeen || pLevel < 0)
        {
            pScoreSeen = s;
            int count = set.Count, level = 1;
            for (int k = 1; k <= count; k++) if (set.NominalLeg(k) <= s) level = k;
            if (level != pLevel) EnterLevel316(set, level, pLevel > 0 && level == pLevel + 1 && live);
        }

        // where the run is: whole legs (the number, as the death screen) + the leg being run (the ring only)
        float legs = Mathf.Max(0, s - pA), span = Mathf.Max(1, pB - pA);
        float frac = 0f;
        var seg = gen.PlayerSegment;
        if (live && seg != null)
        {
            Vector3 v = seg.endPosition - seg.startPosition;
            float len = v.magnitude;
            if (len > 0.01f) frac = Mathf.Clamp01(Vector3.Dot(runner.transform.position - seg.startPosition, v / len) / len) * 0.97f;
        }
        float ringTarget, numTarget;
        if (pLastWorld)
        {
            int rec = Mathf.Max(0, pFurthestBefore - pA);
            float raceSpan = Mathf.Max(2f * JourneyStars.LevelLength(set, pLevel), Mathf.Max(rec, legs) * 1.25f);
            ringTarget = Mathf.Clamp01((legs + frac) / raceSpan);
            numTarget = legs;
            pBestFrac = rec > 0 ? Mathf.Clamp01(rec / raceSpan) : -1f;
        }
        else
        {
            ringTarget = Mathf.Clamp01((legs + frac) / span);
            numTarget = Mathf.Floor(Mathf.Clamp01(legs / span) * 100f);
        }

        // the door: close to 100%, glow, unwind into the new level
        if (pDoorT >= 0f)
        {
            pDoorT += dt;
            if (pDoorT < DoorCloseSec)
            {
                float k = pDoorT / DoorCloseSec;
                pRing = Mathf.Lerp(pRing, 1f, k);
                pShown = Mathf.Lerp(pShown, 100f, k);
                pGlow = k;
            }
            else
            {
                float k = Mathf.Clamp01((pDoorT - DoorCloseSec) / DoorUnwindSec);
                float e = k * k * (3f - 2f * k);
                pRing = Mathf.Lerp(1f, ringTarget, e);
                pShown = numTarget;
                pGlow = 1f - e;
                if (k >= 1f) pDoorT = -1f;
            }
        }
        else
        {
            pRing = Mathf.Lerp(pRing, ringTarget, 1f - Mathf.Exp(-dt * 9f));
            if (!live) pRing = ringTarget;
            // roll 1% at a time: quick enough to finish well inside a leg, never a jump
            pShown = Mathf.MoveTowards(pShown, numTarget, dt * Mathf.Max(18f, Mathf.Abs(numTarget - pShown) * 7f));
            pGlow = Mathf.MoveTowards(pGlow, 0f, dt * 3f);
        }

        // passing the best
        if (!pBestPassed && pBestFrac > 0f && live && pDoorT < 0f && ringTarget >= pBestFrac && pRing >= pBestFrac - 0.002f)
        {
            pBestPassed = true;
            pBestFlash = 1f;
            punch = 1f;
            Haptics.LightImpact();
            Say("NEW BEST", 1.8f, true);
        }
        pBestFlash = Mathf.MoveTowards(pBestFlash, 0f, dt / 0.9f);

        int n = Mathf.FloorToInt(pShown + 0.001f);
        if (n != pNum)
        {
            pNum = n;
            if (pLastWorld) scoreText.SetText("<mspace=0.6em>{0}</mspace>", n);
            else scoreText.SetText("<mspace=0.6em>{0}</mspace><size=66%>%</size>", n);
        }

        // colours: the new level's blend in over the door
        if (pThemeT < 1f)
        {
            pThemeT = Mathf.MoveTowards(pThemeT, 1f, dt / 1.2f);
            float t = Mathf.SmoothStep(0f, 1f, pThemeT);
            pFill = Color.Lerp(pFill0, pFill1, t); pHead = Color.Lerp(pHead0, pHead1, t);
            pTick = Color.Lerp(pTick0, pTick1, t); pShade = Color.Lerp(pShade0, pShade1, t);
        }
        // the empty channel: the pill's own colour (as HudThemer311 blends it) leaning a little to the accent, near opaque
        // so it covers the rim - a rim the same colour as the accent (Crimson) can never hide the fill
        Color pillFill = themer316 != null ? themer316.Current.fill : new Color(0.04f, 0.05f, 0.09f, 0.6f);
        Color track = Color.Lerp(new Color(pillFill.r, pillFill.g, pillFill.b, 1f), pFill, PaperPill(pillFill) ? 0.22f : 0.3f);
        track.a = 0.92f;
        ring316.SetColors(track, pFill, pHead, pTick, pShade);
        ring316.SetSquare(themer316 != null && themer316.Current.square);   // Pixel / Voxel / Sketchbook pills are square
        float bestShown = pBestFrac > 0f && pDoorT < 0f ? pBestFrac : -1f;
        ring316.Set(pRing, bestShown, pBestFlash, Mathf.Max(pGlow, pBestFlash * 0.6f));

        UpdateMsg316(dt);
        return true;
    }

    void EnterLevel316(CheckpointSet set, int level, bool throughDoor)
    {
        pLevel = level;
        pLastWorld = level >= set.Count;
        pA = set.NominalLeg(level);
        pB = pLastWorld ? pA + JourneyStars.LevelLength(set, level) : set.NominalLeg(level + 1);
        bool cleared = SaveSystem.RealHighestCheckpoint > level;
        if (!pLastWorld)
        {
            float span = Mathf.Max(1, pB - pA);
            pBestFrac = cleared ? -1f : Mathf.Clamp01((pFurthestBefore - pA) / span);
            if (pBestFrac < 0.02f || pBestFrac > 0.995f) pBestFrac = -1f;
        }
        pBestPassed = false;
        pBestFlash = 0f;
        pNum = -1;

        Theme316(set, level, throughDoor);
        if (throughDoor) { pDoorT = 0f; punch = 1f; }
        else
        {
            pDoorT = -1f;
            pRing = 0f; pShown = 0f; pGlow = 0f;
            // the run's start: name the best the line stands for
            if (!pLastWorld && pBestFrac > 0f) Say("BEST " + Mathf.FloorToInt(pBestFrac * 100f) + "%", 2.6f, false);
            else if (pLastWorld && pFurthestBefore - pA > 0) Say("RECORD " + (pFurthestBefore - pA), 2.6f, false);
        }
    }

    void Theme316(CheckpointSet set, int level, bool blend)
    {
        CheckpointProfile prof = level >= 1 && level <= set.checkpoints.Count ? set.checkpoints[level - 1] : null;
        string name = prof != null && !string.IsNullOrEmpty(prof.displayName) ? prof.displayName : "";
        ArrivalTheme th = ArrivalTheme.For(name, prof);
        if (th.paper)
        {
            // ink on parchment: the accent darkened a touch, an ink best line, a paper edge round it. A grey pencil accent
            // (Sketchbook) is too quiet for a progress line on paper: a red correction pencil instead.
            Color.RGBToHSV(th.kicker, out _, out float sat, out _);
            Color acc = sat < 0.25f ? new Color(0.84f, 0.27f, 0.2f, 1f) : th.kicker;
            pFill1 = Color.Lerp(acc, Color.black, 0.12f);
            pHead1 = Color.Lerp(acc, Color.black, 0.35f);
            pTick1 = th.top;
            pShade1 = new Color(th.outline.r, th.outline.g, th.outline.b, 0.7f);
        }
        else
        {
            Color g = th.glow; g.a = 1f;
            pFill1 = Color.Lerp(g, Color.white, 0.12f);
            pHead1 = Color.Lerp(g, Color.white, 0.7f);
            pTick1 = Color.white;
            pShade1 = new Color(0f, 0f, 0f, 0.55f);
        }
        if (blend && pFill.a > 0f) { pFill0 = pFill; pHead0 = pHead; pTick0 = pTick; pShade0 = pShade; pThemeT = 0f; }
        else { pFill = pFill1; pHead = pHead1; pTick = pTick1; pShade = pShade1; pThemeT = 1f; }
    }

    static bool PaperPill(Color c) => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f > 0.6f;   // HudThemer311's light-fill test

    // the small line under the pill ("BEST 71%" at a run's start, "NEW BEST" when it is passed)
    void Say(string text, float seconds, bool gold)
    {
        pMsg = text; pMsgDur = seconds; pMsgT = seconds; pMsgGold = gold;
        bestText.text = text;
    }

    void UpdateMsg316(float dt)
    {
        pMsgT = Mathf.Max(0f, pMsgT - dt);
        float a = 0f;
        if (pMsgT > 0f && pMsgDur > 0f)
        {
            float age = pMsgDur - pMsgT;
            a = Mathf.Clamp01(age / 0.2f) * Mathf.Clamp01(pMsgT / 0.45f);
        }
        Color c = pMsgGold ? new Color(1f, 0.84f, 0.36f, 1f) : Color.Lerp(Color.white, pFill, 0.35f);
        c.a = a * (pMsgGold ? 1f : 0.85f) * TutorialHud.Alpha;
        bestText.color = c;
        float pop = pMsgGold ? 1f + 0.12f * Mathf.Clamp01((pMsgT - (pMsgDur - 0.25f)) / 0.25f) : 1f;
        bestText.rectTransform.localScale = new Vector3(pop * scale, pop * scale, 1f);
    }
}
