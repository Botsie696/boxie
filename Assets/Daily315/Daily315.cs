using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>3.15 switches: is 3.15 the scene being played right now, and is it the scene the build plays.</summary>
public static class Scene315
{
    static int cachedHandle = -1;
    static bool cached;

    /// <summary>MainScene prop camera 3.15 is the active scene (cached per scene; no allocation).</summary>
    public static bool Active
    {
        get
        {
            Scene s = SceneManager.GetActiveScene();
            if (s.handle != cachedHandle) { cachedHandle = s.handle; cached = GameLaunchRequest.Is315Family(s.name); }
            return cached;
        }
    }

    /// <summary>The build plays 3.15 or its 3.16 copy (it is in the scene list): the menu shows the 3.15 features. Taking
    /// it out of the list (Tools > Build Scenes > Restore Saved List) turns them all off again.</summary>
    public static bool InBuild => GameLaunchRequest.Is315Family(GameLaunchRequest.PlayScene);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cachedHandle = -1; cached = false; }
}

/// <summary>3.16 switches (2026-12-08 mobile performance pass): the 3.16 copy is the active scene, or the build plays it.
/// Every 3.16 change is gated here, so 3.15 runs exactly as before.</summary>
public static class Scene316
{
    static int cachedHandle = -1;
    static bool cached;

    /// <summary>MainScene prop camera 3.16 is the active scene (cached per scene; no allocation).</summary>
    public static bool Active
    {
        get
        {
            Scene s = SceneManager.GetActiveScene();
            if (s.handle != cachedHandle) { cachedHandle = s.handle; cached = s.name == GameLaunchRequest.PerfScene; }
            return cached;
        }
    }

    /// <summary>The build plays 3.16: the menu / splash use the 3.16 loading paths too.</summary>
    public static bool InBuild => GameLaunchRequest.PlayScene == GameLaunchRequest.PerfScene;

    /// <summary>3.16 rules apply right now: playing 3.16, or in the splash / menu of a build that plays it.</summary>
    public static bool On => Active || (InBuild && !SceneManager.GetActiveScene().name.StartsWith("MainScene prop camera", StringComparison.Ordinal));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cachedHandle = -1; cached = false; }
}

[Serializable]
public class DailySave315
{
    // login calendar (7 tiles, one claim a day, one missed day a week forgiven)
    public int lastClaimDay = -1;        // day key of the last claim (-1 = never)
    public int cycleDay = -1;            // 0..6: the tile claimed last in this week
    public int cycles;                   // weeks completed
    public bool graceUsed;               // this week's missed day was already forgiven
    public int totalClaims;

    // today's three challenges
    public int challengeDay = -1;
    public List<ChallengeState> challenges = new List<ChallengeState>();
    public int doneCounter;
    public string bonusSkin = "";        // the all-three prize: a character ("" = coins + diamonds)
    public bool bonusDone, bonusSeenDeath = true, bonusSeenHub = true;
    public int bonusPaidCoins, bonusPaidGems;
    public string bonusPaidSkin = "";
    public string skinReveal = "";       // a character won and not shown yet (death screen or the daily sheet)
    public int setsDone;

    // reminders (local notifications)
    public bool notifyWanted = true;     // the player's choice (Settings > REMINDERS)
    public int permission;               // 0 unknown, 1 allowed, 2 denied, 3 provisional (iOS: quiet, no dialog yet)
    public int promptState;              // 0 never asked, 1 "not now" once, 2 done (yes, or not now twice)
    public long promptAtTicks;           // UTC ticks of the "not now"
    public bool provisionalAsked;
    public int[] playHours = new int[24];
    public long lastSessionTicks;

    // the menu
    public int autoOpenDay = -1;         // the daily sheet opened itself on this day
    public bool introduced;              // the DAILY button has made its entrance
    public int lastPct = -1;             // journey: % through the current level (for reminder texts)
    public string currentName = "", nextName = "";
}

/// <summary>
/// 3.15 DAILY (menu: DailyHub315; game: ChallengeTracker feeds it through ChallengeSystem; death screen: ChallengeDeathUI).
///   calendar     7 tiles, one claim per local day. Missing ONE day a week keeps the streak (a grace day); missing more
///                starts the week again with a comeback gift. Day 7 is a free low-end character (never equipped), or a
///                big coin + diamond pile when every cheap character is owned.
///   challenges   three a day (easy / medium / hard) drawn by the day's seed, paid like the challenge set (coins +
///                diamonds the moment they complete); all three pay a bonus - on about a third of days a character.
///   gate         only once the 3.15 tutorial is done, and only while 3.15 is the build's game scene (Scene315.InBuild).
///   clock        local midnight; a clock set back never re-opens a claim (Today never goes below a day already used).
/// Everything lives in SaveData.daily (RESET GAME wipes it).
/// </summary>
public static class Daily315
{
    public const int Days = 7;
    public struct DayReward { public int coins, gems; public bool character; }
    public static readonly DayReward[] Calendar =
    {
        new DayReward { coins = 1500 },
        new DayReward { gems = 5 },                  // 2026-12-11 gems cut (were 25/40/20/60/100): revives lean on videos
        new DayReward { coins = 2500 },
        new DayReward { gems = 8 },
        new DayReward { coins = 4000, gems = 5 },
        new DayReward { gems = 10 },
        new DayReward { gems = 20, character = true },
    };
    public const int Day7FallbackCoins = 8000;   // every cheap character owned
    public const int ComebackCoins = 2000;       // back after 3+ days away
    public static readonly int[] TierCoins = { 1500, 2500, 3500 };
    public static readonly int[] TierGems = { 3, 5, 8 };     // were 20/30/50 (2026-12-11)
    public const int BonusCoins = 3000, BonusGems = 10;     // was 50
    public const int LowEndMaxPrice = 3000;      // "low end": the shop's cheaper characters
    public const float CharacterDayChance = 0.35f;

    public static event Action Changed;
    public static event Action<ChallengeState> Completed;

    static bool soft;
    static float liveCheckAt = -10f;
    static bool live;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Changed = null; Completed = null; soft = false; liveCheckAt = -10f; live = false; }

    public static DailySave315 Save
    {
        get
        {
            SaveData d = SaveSystem.Data;
            if (d.daily == null) d.daily = new DailySave315();
            DailySave315 s = d.daily;
            if (s.challenges == null) s.challenges = new List<ChallengeState>();
            if (s.playHours == null || s.playHours.Length != 24) s.playHours = new int[24];
            if (s.bonusSkin == null) s.bonusSkin = "";
            if (s.skinReveal == null) s.skinReveal = "";
            if (s.bonusPaidSkin == null) s.bonusPaidSkin = "";
            return s;
        }
    }

    public static bool Enabled => Scene315.InBuild;
    public static bool Unlocked => Enabled && TutorialManager.Completed;

    // ------------------------------------------------------------------ clock

    static readonly DateTime Epoch = new DateTime(2020, 1, 1);
    public static int DayOf(DateTime local) => (int)(local.Date - Epoch).TotalDays;

    /// <summary>Today's day key - never below a day already used, so setting the clock back cannot re-open anything.</summary>
    public static int Today
    {
        get
        {
            DailySave315 s = Save;
            return Mathf.Max(DayOf(DateTime.Now), Mathf.Max(s.lastClaimDay, s.challengeDay));
        }
    }

    /// <summary>Time left until the next local midnight (new reward, new challenges).</summary>
    public static TimeSpan UntilTomorrow { get { DateTime n = DateTime.Now; return n.Date.AddDays(1) - n; } }

    public static string Countdown(TimeSpan t)
    {
        if (t.TotalSeconds < 0) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? string.Format("{0}h {1:00}m", (int)t.TotalHours, t.Minutes) : string.Format("{0}m {1:00}s", t.Minutes, t.Seconds);
    }

    // ------------------------------------------------------------------ calendar

    public static bool CanClaim => Unlocked && Today > Save.lastClaimDay;

    /// <summary>The tile (0..6) the next claim pays. comeback: the streak broke after 3+ days away. grace: this claim uses
    /// the week's forgiven missed day.</summary>
    public static int NextIndex(out bool comeback, out bool grace) => NextIndexOn(Today, out comeback, out grace);

    /// <summary>The tile a claim on day `day` would pay (reminders look ahead with it).</summary>
    public static int NextIndexOn(int day, out bool comeback, out bool grace)
    {
        DailySave315 s = Save;
        comeback = grace = false;
        if (s.lastClaimDay < 0) return 0;
        int gap = day - s.lastClaimDay;
        if (gap <= 0) return Mathf.Clamp(s.cycleDay, 0, Days - 1);
        bool carry = gap == 1 || (gap == 2 && !s.graceUsed);
        if (!carry) { comeback = gap >= 3; return 0; }
        grace = gap == 2;
        return s.cycleDay >= Days - 1 ? 0 : s.cycleDay + 1;
    }

    /// <summary>Tiles shown as collected this week.</summary>
    public static int ClaimedTiles
    {
        get
        {
            DailySave315 s = Save;
            if (s.lastClaimDay < 0) return 0;
            if (Today <= s.lastClaimDay) return s.cycleDay + 1;
            return NextIndex(out _, out _);
        }
    }

    /// <summary>The tile today is about (to claim, or claimed).</summary>
    public static int TodayTile => CanClaim ? NextIndex(out _, out _) : Mathf.Clamp(Save.cycleDay, 0, Days - 1);

    public struct Claimed { public int index, coins, gems; public string skin; public bool comeback; }

    public static bool Claim(out Claimed r)
    {
        r = default;
        if (!CanClaim) return false;
        DailySave315 s = Save;
        int today = Today;
        int idx = NextIndex(out bool comeback, out bool grace);
        if (idx == 0)
        {
            if (s.cycleDay == Days - 1 && !comeback) s.cycles++;
            s.graceUsed = false;
        }
        if (grace) s.graceUsed = true;

        DayReward d = Calendar[idx];
        r.index = idx;
        r.coins = d.coins + (comeback ? ComebackCoins : 0);
        r.gems = d.gems;
        r.comeback = comeback;
        if (d.character)
        {
            string id = PickLowEnd(today * 31 + s.cycles * 7 + 3);
            if (id != null) { SaveSystem.GrantSkin(id); r.skin = id; }
            else r.coins += Day7FallbackCoins;
        }
        if (r.coins > 0) SaveSystem.AddCoins(r.coins);
        if (r.gems > 0) SaveSystem.AddDiamonds(r.gems);
        s.cycleDay = idx;
        s.lastClaimDay = today;
        s.totalClaims++;
        SaveSystem.MarkDirty();
        Telemetry.Event("daily_claim", ("day", idx + 1), ("streak_week", s.cycles), ("comeback", comeback ? 1 : 0), ("character", r.skin ?? ""));
        Changed?.Invoke();
        return true;
    }

    /// <summary>A random character from the shop's cheaper ones the player does not own (null = they own them all).</summary>
    public static string PickLowEnd(int seed, string avoid = null)
    {
        SkinCatalog cat = SkinCatalog.Load();
        if (cat == null) return null;
        var pool = new List<CubeSkin>();
        foreach (CubeSkin sk in cat.skins)
        {
            if (sk == null || sk.id == SaveSystem.DefaultSkin || sk.id == avoid || sk.sceneCharacter) continue;
            int p = sk.Price;
            if (p <= 0 || p > LowEndMaxPrice || SaveSystem.ReallyOwns(sk.id)) continue;
            if (StarterGift315.Reserved(sk.id)) continue;   // kept for a level gift card (the gift ladder)
            if (sk.id.StartsWith("emo_")) continue;          // curve RESCUE finds: only ever from a cage
            pool.Add(sk);
        }
        if (pool.Count == 0) return null;
        var rng = new System.Random(seed);
        return pool[rng.Next(0, pool.Count)].id;
    }

    // ------------------------------------------------------------------ daily challenges

    public static List<ChallengeState> Challenges { get { EnsureToday(); return Save.challenges; } }
    public static int DoneCount { get { int n = 0; foreach (ChallengeState c in Challenges) if (c.done) n++; return n; } }
    public static bool AllDone => Challenges.Count > 0 && DoneCount >= Challenges.Count;

    /// <summary>Makes sure today's three exist (a new day replaces yesterday's; their rewards were paid as they completed).</summary>
    public static void EnsureToday()
    {
        if (!Unlocked) return;
        DailySave315 s = Save;
        int t = Today;
        if (s.challengeDay == t && s.challenges.Count == 3)
        {
            // Endless not open yet (EndlessGate): an Endless task handed out earlier and still untouched is swapped
            if (!EndlessGate.Open && SwapEndless(s.challenges)) SaveSystem.MarkDirty();
            return;
        }
        s.challengeDay = t;
        s.challenges = Generate(t);
        s.bonusDone = false;
        s.bonusSeenDeath = s.bonusSeenHub = true;
        s.bonusPaidCoins = s.bonusPaidGems = 0;
        s.bonusPaidSkin = "";
        var rng = new System.Random(t * 977 + 5);
        s.bonusSkin = rng.NextDouble() < CharacterDayChance ? PickLowEnd(t * 13 + 7) ?? "" : "";
        SaveSystem.MarkDirty();
        Changed?.Invoke();
    }

    static int R5(float v) => Mathf.Max(5, Mathf.RoundToInt(v / 5f) * 5);

    static List<ChallengeState> Generate(int day)
    {
        var rng = new System.Random(day * 7919 + 17);
        int hi = Mathf.Max(1, SaveSystem.RealHighestCheckpoint);
        float f = 1f + 0.06f * Mathf.Min(hi - 1, 10);   // a little more as the journey goes on
        var used = new HashSet<int>();
        var l = new List<ChallengeState>(3);
        for (int tier = 0; tier < 3; tier++)
        {
            ChallengeState pick = null;
            for (int tries = 0; tries < 16 && pick == null; tries++)
            {
                ChallengeState c = Candidate(rng.Next(0, 5), tier, f);
                if (!EndlessGate.Open && EndlessGate.IsEndlessKind(c.Kind)) continue;   // Endless not open yet (EndlessGate)
                if (used.Add(c.kind)) pick = c;
            }
            l.Add(pick ?? Make(ChallengeKind.RunsTotal, tier, 3 + tier * 2));
        }
        return l;
    }

    /// <summary>Untouched Endless tasks become another task of the same tier (daily rewards). True if any changed.</summary>
    static bool SwapEndless(List<ChallengeState> l)
    {
        bool any = false;
        int hi = Mathf.Max(1, SaveSystem.RealHighestCheckpoint);
        float f = 1f + 0.06f * Mathf.Min(hi - 1, 10);
        for (int n = 0; n < l.Count; n++)
        {
            ChallengeState c = l[n];
            if (c == null || c.done || c.progress > 0 || !EndlessGate.IsEndlessKind(c.Kind)) continue;
            ChallengeState pick = null;
            for (int i = 0; i < 5 && pick == null; i++)
            {
                ChallengeState o = Candidate(i, c.tier, f);
                if (!EndlessGate.IsEndlessKind(o.Kind) && !l.Exists(x => x != null && x.kind == o.kind)) pick = o;
            }
            l[n] = pick ?? Make(ChallengeKind.RunsTotal, c.tier, 3 + c.tier * 2);
            any = true;
        }
        return any;
    }

    static ChallengeState Candidate(int i, int tier, float f)
    {
        switch (tier)
        {
            case 0:
                switch (i)
                {
                    case 0: return Make(ChallengeKind.RunsTotal, 0, 3);
                    case 1: return Make(ChallengeKind.CoinsTotal, 0, R5(150f * f));
                    case 2: return Make(ChallengeKind.CloseCallsTotal, 0, 8);
                    case 3: return Make(ChallengeKind.LevelPercent, 0, 40);
                    default: return Make(ChallengeKind.EndlessRuns, 0, 1);
                }
            case 1:
                switch (i)
                {
                    case 0: return Make(ChallengeKind.CoinsInRun, 1, R5(100f * f));
                    case 1: return Make(ChallengeKind.StreakInRun, 1, 4);
                    case 2: return Make(ChallengeKind.LevelPercent, 1, 70);
                    case 3: return Make(ChallengeKind.EndlessScore, 1, R5(60f * f));
                    default: return Make(ChallengeKind.CloseCallsTotal, 1, 20);
                }
            default:
                switch (i)
                {
                    case 0: return Make(ChallengeKind.NewRecord, 2, 1);
                    case 1: return Make(ChallengeKind.LevelsTotal, 2, 1);
                    case 2: return Make(ChallengeKind.StreakInRun, 2, 6);
                    case 3: return Make(ChallengeKind.CoinsInRun, 2, R5(200f * f));
                    default: return Make(ChallengeKind.EndlessScore, 2, R5(120f * f));
                }
        }
    }

    static ChallengeState Make(ChallengeKind k, int tier, int target, int param = 0)
    {
        tier = Mathf.Clamp(tier, 0, 2);
        return new ChallengeState { kind = (int)k, tier = tier, target = Mathf.Max(1, target), param = param, rewardDiamonds = TierGems[tier], rewardCoins = TierCoins[tier] };
    }

    // ------------------------------------------------------------------ reports (through ChallengeSystem)

    // Counted only once the tutorial is done, in 3.15 (re-checked every second and a half: cheap per report).
    static bool Live
    {
        get
        {
            float now = Time.unscaledTime;
            if (now >= liveCheckAt || now < liveCheckAt - 5f)
            {
                liveCheckAt = now + 1.5f;
                live = Unlocked && Scene315.Active;
                if (live) EnsureToday();
            }
            return live;
        }
    }

    /// <summary>A run value reached `value` (add = false: progress keeps the best) or a total grew by it (add = true).</summary>
    public static void Report(ChallengeKind kind, int value, int param, bool add)
    {
        if (!Live) return;
        List<ChallengeState> list = Save.challenges;
        for (int i = 0; i < list.Count; i++)
        {
            ChallengeState c = list[i];
            if (c.done || c.kind != (int)kind || (param >= 0 && c.param != param)) continue;
            if (add) { if (value <= 0) continue; c.progress += value; }
            else { if (value <= c.progress) continue; c.progress = value; }
            soft = true;
            Check(c);
        }
    }

    public static void Commit()
    {
        if (!soft) return;
        soft = false;
        SaveSystem.MarkDirty();
    }

    static void Check(ChallengeState c)
    {
        if (c.done || c.progress < c.target) return;
        DailySave315 s = Save;
        c.progress = c.target;
        c.done = true;
        c.seenPopup = c.seenDeath = false;
        c.doneOrder = ++s.doneCounter;
        SaveSystem.AddDiamonds(c.rewardDiamonds);
        SaveSystem.AddCoins(c.rewardCoins);
        Telemetry.Event("daily_challenge_done", ("kind", c.kind), ("tier", c.tier));
        Completed?.Invoke(c);

        bool all = true;
        foreach (ChallengeState a in s.challenges) if (!a.done) { all = false; break; }
        if (all && !s.bonusDone)
        {
            s.bonusDone = true;
            s.bonusSeenDeath = s.bonusSeenHub = false;
            s.setsDone++;
            string skin = s.bonusSkin;
            if (!string.IsNullOrEmpty(skin) && (SaveSystem.ReallyOwns(skin)   // bought it meanwhile, a level gift's, or left the shop
                || StarterGift315.Reserved(skin) || SkinCatalog.Load() == null || SkinCatalog.Load().Find(skin) == null))
                skin = PickLowEnd(s.challengeDay * 17 + 1);
            if (!string.IsNullOrEmpty(skin))
            {
                SaveSystem.GrantSkin(skin);
                s.bonusPaidSkin = skin;
                s.skinReveal = skin;
                s.bonusPaidCoins = s.bonusPaidGems = 0;
            }
            else
            {
                SaveSystem.AddCoins(BonusCoins);
                SaveSystem.AddDiamonds(BonusGems);
                s.bonusPaidCoins = BonusCoins;
                s.bonusPaidGems = BonusGems;
                s.bonusPaidSkin = "";
            }
            Telemetry.Event("daily_set_done", ("sets", s.setsDone), ("character", s.bonusPaidSkin));
            ChallengeSystem.ReportAdd(ChallengeKind.DailySetsDone, 1);
        }
        soft = false;
        SaveSystem.MarkDirty();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ seen flags (death screen / daily sheet)

    public static List<ChallengeState> UnseenOnDeath()
    {
        var r = new List<ChallengeState>();
        if (!Enabled) return r;
        foreach (ChallengeState c in Save.challenges) if (c.done && !c.seenDeath) r.Add(c);
        r.Sort((a, b) => a.doneOrder.CompareTo(b.doneOrder));
        return r;
    }

    public static void MarkSeenDeath(ChallengeState c) { if (c != null && !c.seenDeath) { c.seenDeath = true; soft = true; } }
    public static void MarkSeenHub(ChallengeState c) { if (c != null && !c.seenPopup) { c.seenPopup = true; c.seenDeath = true; soft = true; } }
    public static bool BonusPendingDeath => Enabled && Save.bonusDone && !Save.bonusSeenDeath;
    public static bool BonusPendingHub => Enabled && Save.bonusDone && !Save.bonusSeenHub;
    public static void ClearBonusDeath() { DailySave315 s = Save; if (!s.bonusSeenDeath) { s.bonusSeenDeath = true; soft = true; } }
    public static void ClearBonusHub() { DailySave315 s = Save; if (!s.bonusSeenHub) { s.bonusSeenHub = true; s.bonusSeenDeath = true; soft = true; } }

    /// <summary>A character won and not shown yet ("" = none).</summary>
    public static string PendingReveal => Enabled ? Save.skinReveal : "";
    public static void ClearReveal() { DailySave315 s = Save; if (!string.IsNullOrEmpty(s.skinReveal)) { s.skinReveal = ""; SaveSystem.MarkDirty(); } }

    /// <summary>Something waits in the daily sheet: a claim, a completion not shown there yet, or the bonus.</summary>
    public static bool HasNews
    {
        get
        {
            if (!Unlocked) return false;
            if (CanClaim || BonusPendingHub || !string.IsNullOrEmpty(Save.skinReveal)) return true;
            foreach (ChallengeState c in Challenges) if (c.done && !c.seenPopup) return true;
            return false;
        }
    }

    // ------------------------------------------------------------------ notes for the reminders

    /// <summary>The menu tells where the journey stands (reminder texts name the level and the % to go).</summary>
    public static void NoteJourney(int pct, string current, string next)
    {
        DailySave315 s = Save;
        if (s.lastPct == pct && s.currentName == current && s.nextName == next) return;
        s.lastPct = pct; s.currentName = current ?? ""; s.nextName = next ?? "";
        SaveSystem.MarkDirty();
    }

    /// <summary>A session starts (counted at most once per 30 minutes): reminders go out at the player's usual hour.</summary>
    public static void NoteSession()
    {
        DailySave315 s = Save;
        long now = DateTime.UtcNow.Ticks;
        if (now - s.lastSessionTicks < TimeSpan.FromMinutes(30).Ticks) return;
        s.lastSessionTicks = now;
        int h = DateTime.Now.Hour;
        s.playHours[h] = Mathf.Min(s.playHours[h] + 1, 1000);
        SaveSystem.MarkDirty();
    }
}
