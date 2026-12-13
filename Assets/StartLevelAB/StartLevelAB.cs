using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// START-LEVEL A/B/C TEST (added 2026-12-05 as A/B; three groups since 2026-12-07; 3.15 builds). Which first world keeps
/// new players better: Start (A, the game as it was), Crimson (B) or Overgrown Ruins (C)?
///
/// 2026-12-07 user: "keep it 33% a/b testing of level 1 level 2 crimson and level 3 overgrown ... so level 1 start can be
/// first, level 2 crimson can be first or overgrown can be first 33% chance"; for Overgrown first: "dont delete level
/// crimson ... push to be after storybook keep, so they get to experience that, adjust difficulty accordingly".
///
/// GROUP C Like B (Start's world skipped, 18 levels, difficulty by position), but the order is Overgrown Ruins, Verdant
///         Spires, Storybook Keep, CRIMSON, Blossom Vale, ... Ocean Drive (OriginalAt). Crimson is not lost: it plays
///         right after Storybook Keep, at that position's difficulty.
///
/// GROUP   Rolled once, on the first launch of a NEW install (tutorial not finished, nothing unlocked): B with
///         start_bShare % (Remote Config, built-in 50), else A. Kept forever (PlayerPrefs StartLevelAB.Group). A player
///         who had already played before this build is "-" (not in the test: the game as it was). Analytics: the user
///         property "ab" carries start=A / start=B (RemoteTuning.Lock), so `node RemoteConfig/rc.mjs ab report start`
///         compares them. Debug: Tools > Start Level A-B (editor) forces a group (PlayerPrefs StartLevelAB.Force); the
///         editor itself never rolls (no force = the game as it was), development builds on phones roll like players.
///
/// GROUP B Level 1's world (Start) is skipped: real level 2's world (Crimson) is LEVEL 1, level 3's world is level 2, ...
///         (18 levels). DIFFICULTY STAYS BY POSITION (DifficultyFollowsWorld = false, user 2026-12-05): B's level N is
///         exactly as hard as A's level N - B's first level has level 1's lessons, speed, reaction times, leg lengths,
///         hazards and 3.15 safety rules, in Crimson's world. Only the worlds move: look, name, obstacles, corner props,
///         journey map art. Everything else counts positions as usual (HUD, journey map, saves, stars, unlocks, analytics
///         level numbers, Auto difficulty, the music - its theme speeds up level by level, so B's level 1 keeps the
///         original slow theme). Analytics events also carry the world's name ("world").
///
/// HOW     Nothing is deleted or edited on disk: at run time (play mode only) B gets
///           - a copy of the 3.15 checkpoint set without level 1, each level one position earlier (Map), its look tables
///             kept by designSlot (CheckpointSet.DesignSlot) - LookTransitionDirector / CheckpointRunController /
///             JourneyMenu / MenuDioramaRig swap it in at Awake, the director starts in level 2's look;
///           - ArtLevel(n) for the tables kept by position (journey postcards, menu slices, shader warm-up).
///         (DifficultyFollowsWorld = true would also give the generator a profile copy playing real level k + 1's numbers
///         at position k - MapProfile, RealLevelShift; unused.)
/// </summary>
public static class StartLevelAB
{
    /// <summary>The test's name in the "ab" label (start=A / start=B) and in rc.mjs (ab report start).</summary>
    public const string TestName = "start";
    /// <summary>The checkpoint set group B plays shifted (MainScene prop camera 3.15's).</summary>
    public const string SetName = "CheckpointSet_3_15";
    /// <summary>Remote Config: % of NEW installs put in B (0 = everyone new gets A, 100 = everyone new gets B). Only read
    /// when a new player's group is rolled; groups already given never change.</summary>
    public const string ShareKey = "start_bShare";
    /// <summary>Remote Config: % of NEW installs put in C (Overgrown Ruins first). A gets what B and C leave.</summary>
    public const string ShareKeyC = "start_cShare";
    // 2026-12-08 user: back to A/B only, 50 / 50 - A Start first, B Crimson first ("for a/b lets just do start and level 2
    // crimson has 50-50"); Overgrown Ruins stays level 3 (A) / level 2 (B). C is no longer rolled for anyone new
    // (start_cShare is ignored); an install that already rolled C keeps it (its progress is in that order).
    // (12-07: a third each, 34 / 33 / 33.)
    // (12-05: 50 / 50 A-B, before that 70 / 30.)
    public const int BuiltInShare = 50, BuiltInShareC = 0;
    /// <summary>New installs may roll group C (12-08: off - A/B only).</summary>
    public const bool RollsC = false;
    /// <summary>Group C: Crimson (real level 2) plays right after the level with this display name.</summary>
    public const string CrimsonAfterName = "Storybook Keep";
    const int CrimsonOriginal = 2, CrimsonAfterDefault = 5;   // Storybook Keep is real level 5 of the 3.15 set
    static int crimsonAfter = CrimsonAfterDefault;
    /// <summary>Lesson legs whose numbers come from level 1 as authored (the 3.13 coach plan: legs 0-9).</summary>
    public const int LessonLegs = 10;

    /// <summary>Group B's DIFFICULTY. false (user 2026-12-05: "level 2 as the first level must be as easy as level 1's
    /// start, not so fast for beginners"): every level POSITION keeps its difficulty - B's first level is real level 2's
    /// world played exactly like level 1 (lessons, speed, reaction times, leg lengths, hazards, level 1's 3.15 safety
    /// rules, no forks), its second level is level 3's world at level 2's difficulty, and so on; only the worlds (look,
    /// name, obstacles, corner props, menu art) move up one. true = "pure level 2": the world's own difficulty
    /// (Scene310DifficultyProfile.levelShift, RealLevelShift in the generator) - kept, tested by the self-test, not used.</summary>
    public static readonly bool DifficultyFollowsWorld = false;

    public const string GroupKey = "StartLevelAB.Group";   // "A", "B", "C" or "-" (not in the test)
    public const string ForceKey = "StartLevelAB.Force";   // editor / development builds: "A", "B" or "C" overrides the group
    static bool IsGroup(string g) => g == "A" || g == "B" || g == "C";

    static char group;   // '\0' = not read yet this launch
    static bool forced;
    static CheckpointSet setSource, setCopy;
    static Scene311DifficultyProfile profileSource, profileCopy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        group = '\0'; forced = false;
        sceneHandle = -1;
        for (int i = 0; i < Inserts; i++) { insertAt[i] = 0; insertAfter[i] = 0; }
        anyInsert = false;
        baseCount = 0;
        DropCopies(true);
    }

    // ------------------------------------------------------------------ the group

    /// <summary>'A', 'B', 'C' or '-' (joined before the test: the game as it was). Rolled on the first read of a new install.</summary>
    public static char Group { get { if (group == '\0') group = Read(); return group; } }
    /// <summary>The group comes from the debug override (Tools > Start Level A-B), not the roll.</summary>
    public static bool Forced { get { _ = Group; return forced; } }
    public static bool InTest => Group == 'A' || Group == 'B' || Group == 'C';
    /// <summary>B and C: Start's world is skipped and the order changes (for the 3.15 set / game scene).</summary>
    public static bool SkipsLevelOne => Group == 'B' || Group == 'C';
    /// <summary>The "ab" label part for analytics ("start=B" / "start=C"), "" when not in the test.</summary>
    public static string Label => InTest ? TestName + "=" + Group : "";

    static char Read()
    {
        forced = false;
        if (!Application.isPlaying) return '-';   // editor tools never read or roll a group
        if (Application.isEditor || Debug.isDebugBuild)
        {
            string f = PlayerPrefs.GetString(ForceKey, "");
            if (IsGroup(f)) { forced = true; return f[0]; }
        }
        // The editor never rolls: level work there goes by level number (force B with Tools > Start Level A-B).
        if (Application.isEditor) return '-';
        // only builds that play 3.15 run the test (a 3.12 build keeps its own levels; nothing is saved then)
        if (!Scene315.InBuild) return '-';
        string g = PlayerPrefs.GetString(GroupKey, "");
        if (IsGroup(g) || g == "-") return g[0];

        // First read on this install: only a brand-new player joins (the lessons not finished, nothing unlocked yet);
        // anyone who played before this build keeps the game exactly as it was.
        bool fresh = !TutorialManager.Completed && SaveSystem.RealHighestCheckpoint <= 1;
        char c = '-';
        int share = -1, shareC = -1;
        if (fresh)
        {
            share = RemoteTuning.Int(ShareKey, BuiltInShare, 0, 100);
            shareC = RollsC ? Mathf.Min(RemoteTuning.Int(ShareKeyC, BuiltInShareC, 0, 100), 100 - share) : 0;
            var rng = new System.Random(Guid.NewGuid().GetHashCode());   // never the game's seeded UnityEngine.Random
            int r = rng.Next(0, 100);
            c = r < share ? 'B' : r < share + shareC ? 'C' : 'A';
        }
        PlayerPrefs.SetString(GroupKey, c.ToString());
        PlayerPrefs.Save();
        Debug.Log("[StartLevelAB] " + (fresh ? "new player -> group " + c + " (" + share + "% B, " + shareC + "% C)" : "played before the test -> not in it (level 1 as always)"));
        return c;
    }

    /// <summary>Settings > RESET GAME wiped PlayerPrefs (the next read rolls again, as for a new install). The debug
    /// override given is put back. The copies stay alive for the scene being left; new ones are made on the next map.</summary>
    public static void AfterReset(string keepForce)
    {
        if (IsGroup(keepForce)) { PlayerPrefs.SetString(ForceKey, keepForce); PlayerPrefs.Save(); }
        group = '\0';
        DropCopies(false);
    }

    /// <summary>The debug override ("A", "B", "C" or "").</summary>
    public static string DebugForce => PlayerPrefs.GetString(ForceKey, "");

    /// <summary>Editor / development: force a group ("A", "B", "C"), or "" for the real one. Takes effect on the next scene load.</summary>
    public static void SetDebugForce(string g)
    {
        if (IsGroup(g)) PlayerPrefs.SetString(ForceKey, g); else PlayerPrefs.DeleteKey(ForceKey);
        PlayerPrefs.Save();
        group = '\0';
        DropCopies(false);
    }

    /// <summary>Editor / development: forget the rolled group (the next read rolls again if the player is new).</summary>
    public static void ForgetGroup()
    {
        PlayerPrefs.DeleteKey(GroupKey);
        PlayerPrefs.Save();
        group = '\0';
        DropCopies(false);
    }

    // ------------------------------------------------------------------ position -> the level made for it

    static int sceneHandle = -1;
    static bool sceneShifts;

    /// <summary>1 where group B's / C's reordered levels are in play: the 3.15 game scene, the menu, the splash (the groups
    /// only exist in builds that play 3.15). 0 for A, for players outside the test, and while another game scene is being
    /// played (editor: a 3.12 scene played directly keeps its own levels).</summary>
    public static int Shift
    {
        get
        {
            if (Group != 'B' && Group != 'C' && !(anyInsert && Application.isPlaying)) return 0;
            Scene s = SceneManager.GetActiveScene();
            if (s.handle != sceneHandle)
            {
                sceneHandle = s.handle;
                string n = s.name ?? "";
                sceneShifts = GameLaunchRequest.Is315Family(n)
                              || (Scene315.InBuild && !n.StartsWith("MainScene prop camera", StringComparison.Ordinal));
            }
            return sceneShifts ? 1 : 0;
        }
    }

    /// <summary>The level whose art / warm-up file was made for level position `level` (1-based): the real 3.15 level
    /// played there (OriginalAt) in group B / C, else level. Values below 1 (the menu = 0) pass through.</summary>
    public static int ArtLevel(int level) => level >= 1 && Shift != 0 ? OriginalAt(Group, level) : level;

    /// <summary>The real 3.15 level (its index in CheckpointSet_3_15) that group g plays at position pos (1-based).
    ///   A: pos.  B: pos + 1 (Start skipped).  C: 3, 4, ..., Storybook Keep (5), then Crimson (2), then 6, 7, ...
    /// The INSERTED levels (the set's last indices) each play right after their anchor level in every group, the levels
    /// after them later: Toy Kingdom (20) after Crimson, Block Rain (21) after The Mooooo -
    /// A 1, 2, 20, 3 ... 12, 21, 13 ...  B 2, 20, 3 ... 12, 21, 13 ...  C 3, 4, 5, 2, 20, 6 ... 12, 21, 13 ...  Past the end: 0.</summary>
    public static int OriginalAt(char g, int pos)
    {
        if (pos < 1) return pos;
        if (!anyInsert) return BaseAt(g, pos);
        int n = 0;
        for (int k = 1; k <= 256; k++)
        {
            int o = BaseAt(g, k);
            if (o < 1 || o > baseCount) return 0;
            if (++n == pos) return o;
            for (int i = 0; i < Inserts; i++)
                if (insertAt[i] > 0 && insertAfter[i] == o && ++n == pos) return insertAt[i];
        }
        return 0;
    }

    /// <summary>OriginalAt without the inserted level (the order the groups were made with).</summary>
    static int BaseAt(char g, int pos)
    {
        switch (g)
        {
            case 'B': return pos + 1;
            case 'C':
                int k = pos + 2;                          // Overgrown Ruins (3) first
                if (k <= crimsonAfter) return k;
                if (k == crimsonAfter + 1) return CrimsonOriginal;
                return k - 1;
            default: return pos;
        }
    }

    // ------------------------------------------------------------------ the inserted level (2026-12-12)

    /// <summary>2026-12-12 user: a new level "after crimson, so just before overgrown ruins". Toy Kingdom is APPENDED to
    /// CheckpointSet_3_15 on disk (its last index, so no other level's index, look table or file moves) and every group
    /// plays it right after Crimson (OriginalAt): A level 3, B level 2, C after Crimson. Difficulty stays by position
    /// (it plays level 3's numbers in A). Its look tables are kept by its designSlot (ToyKingdomBuilder), its art files by
    /// its disk index (ArtLevel: Level_20). Off by itself when the set has no such level at its end.
    /// 2026-12-12 user, later: a falling-block level "just after The moo" - Block Rain (BlockRainBuilder), appended after
    /// Toy Kingdom the same way and played right after The Mooooo (A level 14). Every inserted level sits in the set's TAIL
    /// (any order there) and follows its anchor (found by name among the levels before the tail).</summary>
    public const string InsertName = "Toy Kingdom";
    /// <summary>The real level the first inserted one follows (Crimson).</summary>
    public const int InsertAfterOriginal = 2;
    /// <summary>The second inserted level and the level it follows.</summary>
    public const string Insert2Name = "Block Rain", Insert2AfterName = "The Mooooo";
    const int Inserts = 2;
    static readonly string[] insertNames = { InsertName, Insert2Name };
    static readonly string[] insertAfterNames = { "Crimson", Insert2AfterName };
    static readonly int[] insertAt = new int[Inserts];      // its index in the 3.15 set; 0 = not in the set (or not looked yet)
    static readonly int[] insertAfter = new int[Inserts];   // its anchor's index
    static int baseCount;                                   // the set's levels before the inserted tail
    static bool anyInsert;

    /// <summary>Toy Kingdom's index in the 3.15 set (0 = none, or not seen yet this session).</summary>
    public static int InsertOriginal => insertAt[0];
    /// <summary>Any inserted level is in play (the set has been read this session and carries one).</summary>
    public static bool AnyInsert => anyInsert;
    /// <summary>An inserted level's index in the 3.15 set by display name (0 = not inserted / not seen yet).</summary>
    public static int InsertedAt(string displayName)
    {
        for (int i = 0; i < Inserts; i++) if (insertNames[i] == displayName) return insertAt[i];
        return 0;
    }

    /// <summary>Looks the inserted levels up in the 3.15 set (as saved on disk, not a copy): they count only in the set's
    /// tail, each after an anchor found before the tail. Map and ReorderedCopy call it. Returns Toy Kingdom's index.</summary>
    public static int NoteInsert(CheckpointSet set)
    {
        if (set == null || set.name != SetName || set == setCopy) return InsertOriginal;
        for (int i = 0; i < Inserts; i++) { insertAt[i] = 0; insertAfter[i] = 0; }
        int count = set.Count, tail = 0;
        for (int idx = count; idx >= 1; idx--)
        {
            CheckpointProfile p = set.Get(idx);
            int which = -1;
            if (p != null) for (int i = 0; i < Inserts; i++) if (p.displayName == insertNames[i] && insertAt[i] == 0) which = i;
            if (which < 0) break;
            insertAt[which] = idx;
            tail++;
        }
        baseCount = count - tail;
        anyInsert = false;
        for (int i = 0; i < Inserts; i++)
        {
            if (insertAt[i] == 0) continue;
            for (int idx = 1; idx <= baseCount; idx++)
            {
                CheckpointProfile p = set.Get(idx);
                if (p != null && p.displayName == insertAfterNames[i]) { insertAfter[i] = idx; break; }
            }
            if (insertAfter[i] == 0) insertAt[i] = 0;   // its anchor is not in the set: not played
            else anyInsert = true;
        }
        if (!anyInsert) baseCount = count;
        return InsertOriginal;
    }

    // ------------------------------------------------------------------ the shifted checkpoint set

    /// <summary>Group B / C: the 3.15 checkpoint set in that group's order, without Start (a run-time copy; every level at
    /// its new position, its look tables kept by designSlot). Any other set, group or edit mode: the set itself. Safe to
    /// call twice.</summary>
    public static CheckpointSet Map(CheckpointSet set)
    {
        if (set == null || !Application.isPlaying) return set;
        if (set == setCopy) return set;
        if (set.name != SetName) return set;
        NoteInsert(set);
        if (Group != 'B' && Group != 'C' && !anyInsert) return set;   // A / not in the test: the set as it is, unless a level is inserted
        if (setCopy == null || setSource != set) BuildSetCopy(set);
        return setCopy;
    }

    /// <summary>True for the shifted copy Map made.</summary>
    public static bool IsShiftedSet(CheckpointSet set) => set != null && set == setCopy;

    static void BuildSetCopy(CheckpointSet src)
    {
        if (setCopy != null) Object.Destroy(setCopy);
        char g = Group;
        DifficultyProfile schedule = g == 'B' && DifficultyFollowsWorld && src.scheduleProfile is Scene311DifficultyProfile sp ? ProfileCopy(sp) : src.scheduleProfile;
        CheckpointSet c = ReorderedCopy(src, schedule, g);
        setSource = src;
        setCopy = c;
        var names = new System.Text.StringBuilder();
        for (int i = 1; i <= c.Count && i <= 6; i++) names.Append(i).Append(' ').Append(c.Get(i) != null ? c.Get(i).displayName : "?").Append(", ");
        Debug.Log("[StartLevelAB] group " + g + ": " + src.name + " reordered - " + c.Count + " levels: " + names + "...");
    }

    /// <summary>A new run-time copy of `src` without level 1, every level one position earlier (its look tables kept by
    /// designSlot), its schedule profile `schedule`. Map caches one; the editor self-test makes its own.</summary>
    public static CheckpointSet ShiftedCopy(CheckpointSet src, DifficultyProfile schedule) => ReorderedCopy(src, schedule, 'B');

    /// <summary>A new run-time copy of `src` in group g's order (OriginalAt): position k holds real level OriginalAt(g, k),
    /// its look tables kept by designSlot, its schedule profile `schedule` (positions keep their difficulty). Group C
    /// first finds Crimson's place from the set (after CrimsonAfterName).</summary>
    public static CheckpointSet ReorderedCopy(CheckpointSet src, DifficultyProfile schedule, char g)
    {
        NoteInsert(src);
        if (g == 'C')
        {
            crimsonAfter = CrimsonAfterDefault;
            foreach (CheckpointProfile p in src.checkpoints)
                if (p != null && p.displayName == CrimsonAfterName && p.index > 2) { crimsonAfter = p.index; break; }
        }
        var c = ScriptableObject.CreateInstance<CheckpointSet>();
        c.name = src.name;   // the same name: Map keeps recognising it
        c.hideFlags = HideFlags.DontUnloadUnusedAsset;
        c.legsBetweenPortals = src.legsBetweenPortals;
        c.defaultTiming = src.defaultTiming;
        c.scheduleProfile = schedule;
        for (int pos = 1; ; pos++)
        {
            CheckpointProfile p = src.Get(OriginalAt(g, pos));
            if (p == null) break;
            CheckpointProfile q = Object.Instantiate(p);
            q.name = p.name;
            q.hideFlags = HideFlags.DontUnloadUnusedAsset;
            q.index = pos;
            q.designSlot = p.designSlot > 0 ? p.designSlot : p.index;   // its HUD theme, face form, cues, leg stages, corner props
            q.legIndex = (q.index - 1) * Mathf.Max(3, src.legsBetweenPortals);
            c.checkpoints.Add(q);
        }
        return c;
    }

    // ------------------------------------------------------------------ the shifted difficulty profile

    /// <summary>DynamicPathGenerator.Awake: group B in the 3.15 game scene gets the run-time copy of its difficulty profile
    /// that plays real level k + 1 at position k (Scene310DifficultyProfile.levelShift). Anything else: p itself.</summary>
    public static DifficultyProfile MapProfile(DifficultyProfile p, Scene scene)
    {
        if (p == null || !Application.isPlaying || !DifficultyFollowsWorld) return p;   // built in: B keeps each position's difficulty
        if (p == profileCopy) return p;
        if (Group != 'B' || !GameLaunchRequest.Is315Family(scene.name)) return p;
        return p is Scene311DifficultyProfile sp ? ProfileCopy(sp) : p;
    }

    static DifficultyProfile ProfileCopy(Scene311DifficultyProfile src)
    {
        if (profileCopy != null && profileSource == src) return profileCopy;
        if (profileCopy != null) Object.Destroy(profileCopy);
        profileCopy = ShiftedCopy(src);
        profileSource = src;
        return profileCopy;
    }

    /// <summary>A new run-time copy of `src` that plays real level k + 1 at position k, the lessons on level 1's numbers.
    /// MapProfile caches one; the editor self-test makes its own.</summary>
    public static Scene311DifficultyProfile ShiftedCopy(Scene311DifficultyProfile src)
    {
        Scene311DifficultyProfile c = Object.Instantiate(src);
        c.name = src.name + " (start B)";
        c.hideFlags = HideFlags.DontUnloadUnusedAsset;
        c.levelShift = 1;
        c.tutorialPace = src;            // the lessons: level 1's numbers, as authored
        c.tutorialPaceLegs = LessonLegs;
        c.ClearLevelCaches();
        return c;
    }

    static void DropCopies(bool destroy)
    {
        if (destroy)
        {
            // edit-mode statics (domain reload off): what a previous play left behind
            if (setCopy != null) { foreach (CheckpointProfile q in setCopy.checkpoints) if (q != null) Object.DestroyImmediate(q); Object.DestroyImmediate(setCopy); }
            if (profileCopy != null) Object.DestroyImmediate(profileCopy);
        }
        setCopy = null; setSource = null;
        profileCopy = null; profileSource = null;
    }

    /// <summary>One line for debug panels / logs.</summary>
    public static string Describe()
    {
        char g = Group;
        string what = g == 'B' ? "B: level 1 = Crimson's world (level 1's difficulty)"
                    : g == 'C' ? "C: level 1 = Overgrown Ruins' world, Crimson after " + CrimsonAfterName
                    : g == 'A' ? "A: level 1 = Start" : "not in the test";
        string ins = "";
        for (int i = 0; i < Inserts; i++)
            if (insertAt[i] > 0) ins += ", " + insertNames[i] + " (" + insertAt[i] + ") after " + insertAfterNames[i];
        return "start A/B/C " + what + (Forced ? " [forced]" : "") + ins
               + (g == 'B' || g == 'C' || anyInsert ? ", remapped here " + (Shift != 0) : "");
    }
}
