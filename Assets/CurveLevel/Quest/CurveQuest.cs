using System;
using UnityEngine;

namespace CurveLevel.Quest
{
    /// <summary>
    /// "Rescue a friend" - the curve level as a limited side quest (prototype, not official yet). This small assembly is the
    /// one place both sides can see: the main game (Assembly-CSharp: journey menu button, wallet, shop, Game Center) and the
    /// curve scene (CurveLevel assembly). Pure PlayerPrefs state, keys "CurveQuest.*" - the main save and Auto are never read
    /// or written from here.
    ///   ROUNDS   fixed 36 hour rounds from 2026-01-01 UTC (the same clock for everyone). Each round = 3 tickets.
    ///   TICKETS  one per run, used when the run starts (entering and leaving costs nothing).
    ///   RESCUES  a run that reaches the cage opens it: the reward is the next step of the ladder (characters spread
    ///            between coin and diamond cages). A character the player already owns pays DuplicateCoins instead.
    ///   BEST     most coins picked up in one run (the leaderboard number).
    /// </summary>
    /// <summary>One side quest: its own scene (world), map island beside a level, tickets, rescues and character roster.</summary>
    public sealed class QuestDef
    {
        public string id, title, shortName, tagline, scene;
        public int afterLevel;          // the level it hangs off on the journey map (opens once that level is cleared)
        public string host;             // or: part of that level's name (found on the map, which then sets afterLevel)
        public string prefix;           // PlayerPrefs prefix
        public string[] roster;         // the characters ONLY this quest frees, in order (fixed: the same every time)
        public Color colour, deep;      // map island accent / dark
        public string ScenePath => "Assets/CurveLevel/" + scene + ".unity";
    }

    public static class CurveQuest
    {
        /// <summary>
        /// The side quests, one every ~3 levels, each its own world. The original curve keeps its old PlayerPrefs prefix so
        /// testers keep their progress. Characters are spread: each quest frees only its own roster (a mystery until freed).
        /// </summary>
        public static readonly QuestDef[] Quests =
        {
            new QuestDef { id = "curve", title = "NEON SWIRL", shortName = "SWIRL", tagline = "Crimson curves in the night", scene = "CurveScene", afterLevel = 2, host = "CRIMSON",
                           prefix = "CurveQuest.", roster = new[] { "emo_grinny", "emo_sobby", "emo_fury" },
                           colour = new Color(1f, 0.36f, 0.54f), deep = new Color(0.32f, 0.08f, 0.26f) },
            // Toy Kingdom's own side quest: its brick backdrop + floating bricks behind a studded brick track
            new QuestDef { id = "bricks", title = "BRICK SKIES", shortName = "BRICKS", tagline = "Build your way through the toy sky", scene = "CurveBricks", afterLevel = 3, host = "TOY KINGDOM",
                           prefix = "CurveQuest.bricks.", roster = new[] { "emo_zany", "emo_howdy" },
                           colour = new Color(1f, 0.8f, 0.12f), deep = new Color(0.1f, 0.24f, 0.5f) },
            new QuestDef { id = "donut", title = "DONUT DRIFT", shortName = "DONUT", tagline = "Sprinkles in deep space", scene = "CurveDonut", afterLevel = 5,
                           prefix = "CurveQuest.donut.", roster = new[] { "emo_giggles", "emo_partyo" },
                           colour = new Color(1f, 0.56f, 0.71f), deep = new Color(0.36f, 0.16f, 0.1f) },
            new QuestDef { id = "noel", title = "NEON NOEL", shortName = "NOEL", tagline = "A sky full of fairy lights", scene = "CurveNoel", afterLevel = 8,
                           prefix = "CurveQuest.noel.", roster = new[] { "emo_starry", "emo_bling" },
                           colour = new Color(1f, 0.45f, 0.5f), deep = new Color(0.3f, 0.1f, 0.2f) },
            // Block Rain's own side quest (2026-12-12: hangs off the falling-block level, right after The Mooooo)
            new QuestDef { id = "blocks", title = "BLOCK DROP", shortName = "BLOCKS", tagline = "The sky is stacking up", scene = "CurveBlocks", afterLevel = 14, host = "BLOCK RAIN",
                           prefix = "CurveQuest.blocks.", roster = new[] { "emo_pip", "emo_nib", "emo_tock" },
                           colour = new Color(0.42f, 0.78f, 0.63f), deep = new Color(0.12f, 0.16f, 0.24f) },
            new QuestDef { id = "paper", title = "PAPER ROCKETS", shortName = "ROCKETS", tagline = "Blast off through paper skies", scene = "CurvePaper", afterLevel = 17,
                           prefix = "CurveQuest.paper.", roster = new[] { "emo_imp", "emo_volt" },
                           colour = new Color(0.6f, 0.86f, 0.91f), deep = new Color(0.1f, 0.2f, 0.4f) },
        };

        /// <summary>The quest everything below reads and writes (its scene sets it on load; the map sets it before loading).</summary>
        public static QuestDef Active = Quests[0];
        /// <summary>Set when a quest goes back to the map: the map opens on that quest's island (read once, then cleared).</summary>
        public static string ReturnFrom;

        public static QuestDef Find(string id)
        {
            foreach (QuestDef q in Quests) if (q.id == id) return q;
            return null;
        }

        /// <summary>The quest whose roster holds this character (null = not a rescue find).</summary>
        public static QuestDef QuestOf(string skinId)
        {
            foreach (QuestDef q in Quests) if (System.Array.IndexOf(q.roster, skinId) >= 0) return q;
            return null;
        }

        /// <summary>Reads another quest's state without switching to it.</summary>
        public static T Peek<T>(QuestDef d, Func<T> read)
        {
            QuestDef was = Active;
            Active = d ?? was;
            try { return read(); }
            finally { Active = was; }
        }

        /// <summary>False = the journey menu shows the button only in tester copies (DevBuild.On).</summary>
        public const bool Official = true;   // 2026-12-12 user: quests for everyone from build 1.0.4 (7)

        public static string SceneName => Active.scene;
        public static string ScenePath => Active.ScenePath;
        /// <summary>HighestLevel needed (the main game's highest checkpoint = levels cleared + 1).</summary>
        public static int UnlockLevel => Active.afterLevel + 1;
        public const int TicketsPerRound = 3;
        public const double RoundHours = 36.0;
        /// <summary>Legs of the first quest's run (Neon Swirl). 2026-12-12 (user: "make legs 1.5x longer each new one - if the
        /// first quest was 50, the next is 75 and so on"): every quest after it, in the order they open, runs 1.5x the legs of
        /// the one before: 40, 60, 90, 135, 203, 304.</summary>
        public const int FirstRunLegs = 40;
        public const float RunLegsGrowth = 1.5f;
        /// <summary>The active quest's run length in legs.</summary>
        public static int RunLegs => LegsFor(Active);
        public static int LegsFor(QuestDef d)
        {
            int i = d != null ? Array.IndexOf(Quests, d) : 0;
            return Mathf.RoundToInt(FirstRunLegs * Mathf.Pow(RunLegsGrowth, Mathf.Max(0, i)));
        }
        /// <summary>The word's bonus once this quest has no friend left to free (otherwise the word frees a friend).</summary>
        public const int WordDiamonds = 5;
        public const int DuplicateCoins = 5000;

        static readonly DateTime Epoch = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        static string P => Active.prefix;

        // ------------------------------------------------------------------ rounds + tickets

        public static long RoundIndex => (long)Math.Floor((DateTime.UtcNow - Epoch).TotalHours / RoundHours);

        public static TimeSpan UntilNextRound
        {
            get
            {
                TimeSpan t = Epoch.AddHours((RoundIndex + 1) * RoundHours) - DateTime.UtcNow;
                return t < TimeSpan.Zero ? TimeSpan.Zero : t;
            }
        }

        static void Sync()
        {
            string r = RoundIndex.ToString();
            if (PlayerPrefs.GetString(P + "Round", "") == r) return;
            PlayerPrefs.SetString(P + "Round", r);
            PlayerPrefs.SetInt(P + "Used", 0);
            PlayerPrefs.Save();
        }

        public static int TicketsLeft
        {
            get { Sync(); return Mathf.Max(0, TicketsPerRound + PlayerPrefs.GetInt(P + "Extra", 0) - PlayerPrefs.GetInt(P + "Used", 0)); }
        }

        /// <summary>Uses one ticket (false = none left).</summary>
        public static bool UseTicket()
        {
            if (TicketsLeft <= 0) return false;
            int extra = PlayerPrefs.GetInt(P + "Extra", 0);
            if (extra > 0) PlayerPrefs.SetInt(P + "Extra", extra - 1);
            else PlayerPrefs.SetInt(P + "Used", PlayerPrefs.GetInt(P + "Used", 0) + 1);
            PlayerPrefs.SetInt(P + "Runs", Runs + 1);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>"1D 04:12:09" / "04:12:09".</summary>
        public static string Countdown(TimeSpan t)
        {
            if (t.TotalDays >= 1.0) return $"{(int)t.TotalDays}D {t.Hours:00}:{t.Minutes:00}:{t.Seconds:00}";
            return $"{t.Hours:00}:{t.Minutes:00}:{t.Seconds:00}";
        }

        // ------------------------------------------------------------------ unlock + menu flags

        public static bool Unlocked => CurveQuestHost.HighestLevel != null && CurveQuestHost.HighestLevel() >= UnlockLevel;

        /// <summary>The menu button shows "NEW" until the quest has been opened once.</summary>
        public static bool Seen
        {
            get => PlayerPrefs.GetInt(P + "Seen", 0) == 1;
            set { PlayerPrefs.SetInt(P + "Seen", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static int Runs => PlayerPrefs.GetInt(P + "Runs", 0);
        public static int Rescues => PlayerPrefs.GetInt(P + "Rescues", 0);

        // ------------------------------------------------------------------ best (leaderboard)

        public static int BestCoins => PlayerPrefs.GetInt(P + "BestCoins", 0);

        /// <summary>Records a run's coins; true when it is a new best.</summary>
        public static bool ReportCoins(int coins)
        {
            if (coins <= BestCoins) return false;
            PlayerPrefs.SetInt(P + "BestCoins", coins);
            PlayerPrefs.Save();
            return true;
        }

        // ------------------------------------------------------------------ the cage ladder

        public enum Kind { Character, Coins, Diamonds }

        public struct Reward
        {
            public Kind kind;
            public string skinId;   // Character only
            public int amount;      // Coins / Diamonds (a duplicate character = coins)
            public bool duplicate;
            public bool IsCharacter => kind == Kind.Character && !duplicate;
        }

        // The RESCUE finds: only ever found in a cage (never on sale - the shop shows them in its RESCUE tab), each quest
        // its own few; Volt is the SUPER RARE one at the end of the last quest.
        static string[] all;
        public static string[] RescueSkins
        {
            get
            {
                if (all != null) return all;
                var list = new System.Collections.Generic.List<string>();
                foreach (QuestDef q in Quests) list.AddRange(q.roster);
                return all = list.ToArray();
            }
        }
        public const string SuperRare = "emo_volt";
        public static bool IsRescueSkin(string id) => !string.IsNullOrEmpty(id) && System.Array.IndexOf(RescueSkins, id) >= 0;
        /// <summary>Order in the RESCUE tab (quest by quest, roster order).</summary>
        public static int RescueNumberOf(string id) { int i = System.Array.IndexOf(RescueSkins, id); return i < 0 ? -1 : i + 1; }

        static readonly int[] LadderCoins = { 2000, 2500, 3000, 3500, 4000 };
        static readonly int[] LadderDiamonds = { 5, 6, 8, 8, 10 };

        // this quest's own characters every other rescue (1st, 3rd, 5th), a coin or diamond cage between, then coins /
        // diamonds. Always this quest's characters (never another quest's), the first one not owned yet: a friend already
        // freed by a spelled word is skipped, so a cage never holds a duplicate.
        public static Reward RewardAt(int n)
        {
            n = Mathf.Max(0, n);
            string[] roster = Active.roster;
            int block = n / 2, step = n % 2;
            if (step == 0)
            {
                string id = FirstFree(null);
                if (id != null) return new Reward { kind = Kind.Character, skinId = id };
            }
            int i = Mathf.Min(block / 2, LadderCoins.Length - 1);
            if (block >= roster.Length || FirstFree(null) == null) return n % 2 == 0 ? new Reward { kind = Kind.Coins, amount = 4000 } : new Reward { kind = Kind.Diamonds, amount = 10 };
            return block % 2 == 0 ? new Reward { kind = Kind.Coins, amount = LadderCoins[i] } : new Reward { kind = Kind.Diamonds, amount = LadderDiamonds[i] };
        }

        /// <summary>This quest's first character not owned yet (and not the one given), or null when all are freed.</summary>
        public static string FirstFree(string except)
        {
            foreach (string id in Active.roster)
            {
                if (id == except) continue;
                if (CurveQuestHost.Owns != null && CurveQuestHost.Owns(id)) continue;
                return id;
            }
            return null;
        }

        /// <summary>
        /// What spelling the run's word frees: a FRIEND - the quest's next character not owned yet (other than the cage's
        /// own) - or, once the quest has none left, <see cref="WordDiamonds"/> diamonds. The game turns a coin / diamond cage
        /// into that friend's cage, or (a friend already caged) frees it too as a second friend at the smash.
        /// </summary>
        public static Reward WordReward(Reward cage)
        {
            string id = FirstFree(cage.kind == Kind.Character ? cage.skinId : null);
            return id != null ? new Reward { kind = Kind.Character, skinId = id } : new Reward { kind = Kind.Diamonds, amount = WordDiamonds };
        }

        /// <summary>True while spelling the word can still free a friend in this quest (the ready card's promise).</summary>
        public static bool WordFreesFriend(Reward cage) => FirstFree(cage.kind == Kind.Character ? cage.skinId : null) != null;

        /// <summary>Pays one reward through the host (a character into the shop, or coins / diamonds into the wallet).</summary>
        public static void Pay(Reward r)
        {
            switch (r.kind)
            {
                case Kind.Character:
                    if (r.duplicate) CurveQuestHost.AddCoins?.Invoke(r.amount);
                    else CurveQuestHost.GrantSkin?.Invoke(r.skinId);
                    break;
                case Kind.Coins: CurveQuestHost.AddCoins?.Invoke(r.amount); break;
                case Kind.Diamonds: CurveQuestHost.AddDiamonds?.Invoke(r.amount); break;
            }
        }

        public static Reward NextReward => RewardAt(Rescues);

        /// <summary>Opens the cage: pays the reward through the host (wallet / shop) and moves the ladder on.</summary>
        public static Reward ClaimRescue() => ClaimRescue(NextReward);

        /// <summary>Opens the cage holding r (the ladder's reward, or the friend a spelled word put in its place).</summary>
        public static Reward ClaimRescue(Reward r)
        {
            Pay(r);
            PlayerPrefs.SetInt(P + "Rescues", Rescues + 1);
            PlayerPrefs.Save();
            CurveQuestHost.Save?.Invoke();
            return r;
        }

        /// <summary>"KASA" / "2,500 COINS" / "6 DIAMONDS".</summary>
        public static string RewardTitle(Reward r)
        {
            if (r.kind == Kind.Character)
                return (CurveQuestHost.SkinName != null ? CurveQuestHost.SkinName(r.skinId) : r.skinId).ToUpperInvariant();
            return r.kind == Kind.Coins ? r.amount.ToString("N0") + " COINS" : r.amount + " DIAMONDS";
        }

        // ------------------------------------------------------------------ words (letters on the risky faces)

        static readonly string[] Words =
        {
            "FUN", "JOY", "SUN", "SKY", "ZAP", "POP", "HOP", "RUN", "WIN", "YAY", "WOW", "ACE", "CUB", "DEW", "ELF", "FIG",
            "FOX", "GEM", "HUG", "ICE", "JAM", "KIT", "MAP", "OWL", "PAL", "RAY", "BEE", "BUG", "CAT", "DOG", "EGG", "FLY",
            "HAT", "JET", "KEY", "LOG", "MUD", "NUT", "OAK", "PIE", "ZEN", "SEA", "TOY", "VAN", "WEB", "YAK", "ZIP", "BOX",
            "CUP", "ART",
            "STAR", "GLOW", "HERO", "COOL", "EPIC", "GOLD", "GEMS", "LUCK", "BOLT", "DASH", "JUMP", "ROLL", "SPIN", "FLIP",
            "ZOOM", "CAKE", "BEAR", "BIRD", "BLUE", "BOOM", "CAVE", "COIN", "DUCK", "FIRE", "FISH", "FROG", "GAME", "HOME",
            "KING", "KITE", "LAVA", "LION", "MOON", "NEON", "PARK", "PLAY", "RAIN", "ROCK", "RUBY", "SAIL", "SNOW", "TACO",
            "TREE", "WAVE", "WOLF", "YOYO", "FAST", "WISH", "SURF", "BEAM",
        };

        public static int WordCount => Words.Length;

        public static string RandomWord(System.Random rng) => Words[rng.Next(Words.Length)];

        // ------------------------------------------------------------------ testing

        public static void DebugRefill()
        {
            PlayerPrefs.SetInt(P + "Used", 0);
            PlayerPrefs.SetInt(P + "Extra", 0);
            PlayerPrefs.Save();
        }

        /// <summary>Debug: every side quest's tickets back to full.</summary>
        public static void DebugRefillAll()
        {
            foreach (QuestDef q in Quests) { PlayerPrefs.SetInt(q.prefix + "Used", 0); PlayerPrefs.SetInt(q.prefix + "Extra", 0); }
            PlayerPrefs.Save();
        }

        public static void DebugSetRescues(int n)
        {
            PlayerPrefs.SetInt(P + "Rescues", Mathf.Max(0, n));
            PlayerPrefs.Save();
        }

        public static void DebugResetAll()
        {
            foreach (QuestDef q in Quests)
                foreach (string k in new[] { "Round", "Used", "Extra", "Runs", "Rescues", "BestCoins", "Seen" }) PlayerPrefs.DeleteKey(q.prefix + k);
            PlayerPrefs.Save();
        }

        /// <summary>The characters this quest still holds (mystery until freed).</summary>
        public static int CharactersLeft(QuestDef d)
        {
            int n = 0;
            foreach (string id in d.roster) if (CurveQuestHost.Owns == null || !CurveQuestHost.Owns(id)) n++;
            return n;
        }
    }

    /// <summary>
    /// What the curve scene needs from the main game, filled in by CurveQuestHostSetup (Assembly-CSharp) at start-up. The
    /// curve assembly cannot reference the game's code (and the game must not depend on the prototype), so everything goes
    /// through these. Every member may be null (the scene opened without the game): callers fall back quietly.
    /// </summary>
    public static class CurveQuestHost
    {
        public static Func<int> HighestLevel;
        public static Action<int> AddCoins, AddDiamonds;
        public static Func<int> Coins, Diamonds;
        public static Func<string, bool> Owns;              // really owned (debug ALL SKINS ignored)
        public static Action<string> GrantSkin;
        public static Func<string, bool> Equip;
        /// <summary>The shop character the player has equipped, and the default one (the plain Totem the curve runner already is).</summary>
        public static Func<string> EquippedSkin, DefaultSkin;
        public static Func<string, string> SkinName, SkinTagline;
        public static Func<string, Color> SkinColour;       // rarity colour
        public static Func<string, string> SkinRarity;      // "EPIC"
        /// <summary>A display copy of a shop character (its scripts off, unit size like the runner's cube) or null.</summary>
        public static Func<string, GameObject> SpawnCharacter;
        /// <summary>The equipped character for the runner, at the prefab's own scale (built for a 1-unit cube, origin at its centre), scripts off; null = keep the Totem.</summary>
        public static Func<string, GameObject> SpawnRunner;
        public static Func<string, int, Texture> Portrait;
        /// <summary>The main game's NEW CHARACTER card (gift box, live turntable, EQUIP / LATER - as the free level gifts) for a
        /// character already granted; the callback gets true when EQUIP was pressed (it is equipped then).</summary>
        public static Action<string, Action<bool>> ShowUnlock;
        /// <summary>The main game's difficulty D 0..10 - Auto's learned level (read only) or the fixed mode's D.</summary>
        public static Func<float> DifficultyD;
        public static Action<int> ReportBestCoins;          // Game Center / Play Games
        public static Action<string, (string key, object value)[]> Event;
        public static Action HapticSuccess, HapticLight;
        /// <summary>As the regular run: a tick per cleared leg (Selection), a full buzz on a death. Both honour Settings > HAPTICS.</summary>
        public static Action HapticSelection, HapticDeath;
        public static Func<bool> MusicOn, SoundOn;
        public static Action Save;
        public static Action BackToMenu;
        /// <summary>Gives the scene the regular levels' pause (button, screen, 3-2-1), driven by the host it passes.</summary>
        public static Action<RunPauseHost> AttachPause;

        public static void Log(string name, params (string key, object value)[] ps) => Event?.Invoke(name, ps);
    }
}
