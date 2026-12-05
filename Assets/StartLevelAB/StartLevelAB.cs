using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// START-LEVEL A/B TEST (added 2026-12-05; 3.15 builds). Which first level keeps new players better: level 1 (A, the game
/// as it was) or level 2 (B)?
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
    public const int BuiltInShare = 50;
    /// <summary>Lesson legs whose numbers come from level 1 as authored (the 3.13 coach plan: legs 0-9).</summary>
    public const int LessonLegs = 10;

    /// <summary>Group B's DIFFICULTY. false (user 2026-12-05: "level 2 as the first level must be as easy as level 1's
    /// start, not so fast for beginners"): every level POSITION keeps its difficulty - B's first level is real level 2's
    /// world played exactly like level 1 (lessons, speed, reaction times, leg lengths, hazards, level 1's 3.15 safety
    /// rules, no forks), its second level is level 3's world at level 2's difficulty, and so on; only the worlds (look,
    /// name, obstacles, corner props, menu art) move up one. true = "pure level 2": the world's own difficulty
    /// (Scene310DifficultyProfile.levelShift, RealLevelShift in the generator) - kept, tested by the self-test, not used.</summary>
    public static readonly bool DifficultyFollowsWorld = false;

    public const string GroupKey = "StartLevelAB.Group";   // "A", "B" or "-" (not in the test)
    public const string ForceKey = "StartLevelAB.Force";   // editor / development builds: "A" or "B" overrides the group

    static char group;   // '\0' = not read yet this launch
    static bool forced;
    static CheckpointSet setSource, setCopy;
    static Scene311DifficultyProfile profileSource, profileCopy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        group = '\0'; forced = false;
        sceneHandle = -1;
        DropCopies(true);
    }

    // ------------------------------------------------------------------ the group

    /// <summary>'A', 'B' or '-' (joined before the test: the game as it was). Rolled on the first read of a new install.</summary>
    public static char Group { get { if (group == '\0') group = Read(); return group; } }
    /// <summary>The group comes from the debug override (Tools > Start Level A-B), not the roll.</summary>
    public static bool Forced { get { _ = Group; return forced; } }
    public static bool InTest => Group == 'A' || Group == 'B';
    /// <summary>B: level 1 is skipped (for the 3.15 set / game scene).</summary>
    public static bool SkipsLevelOne => Group == 'B';
    /// <summary>The "ab" label part for analytics ("start=B"), "" when not in the test.</summary>
    public static string Label => InTest ? TestName + "=" + Group : "";

    static char Read()
    {
        forced = false;
        if (!Application.isPlaying) return '-';   // editor tools never read or roll a group
        if (Application.isEditor || Debug.isDebugBuild)
        {
            string f = PlayerPrefs.GetString(ForceKey, "");
            if (f == "A" || f == "B") { forced = true; return f[0]; }
        }
        // The editor never rolls: level work there goes by level number (force B with Tools > Start Level A-B).
        if (Application.isEditor) return '-';
        // only builds that play 3.15 run the test (a 3.12 build keeps its own levels; nothing is saved then)
        if (!Scene315.InBuild) return '-';
        string g = PlayerPrefs.GetString(GroupKey, "");
        if (g == "A" || g == "B" || g == "-") return g[0];

        // First read on this install: only a brand-new player joins (the lessons not finished, nothing unlocked yet);
        // anyone who played before this build keeps the game exactly as it was.
        bool fresh = !TutorialManager.Completed && SaveSystem.RealHighestCheckpoint <= 1;
        char c = '-';
        int share = -1;
        if (fresh)
        {
            share = RemoteTuning.Int(ShareKey, BuiltInShare, 0, 100);
            var rng = new System.Random(Guid.NewGuid().GetHashCode());   // never the game's seeded UnityEngine.Random
            c = rng.Next(0, 100) < share ? 'B' : 'A';
        }
        PlayerPrefs.SetString(GroupKey, c.ToString());
        PlayerPrefs.Save();
        Debug.Log("[StartLevelAB] " + (fresh ? "new player -> group " + c + " (" + share + "% B)" : "played before the test -> not in it (level 1 as always)"));
        return c;
    }

    /// <summary>Settings > RESET GAME wiped PlayerPrefs (the next read rolls again, as for a new install). The debug
    /// override given is put back. The copies stay alive for the scene being left; new ones are made on the next map.</summary>
    public static void AfterReset(string keepForce)
    {
        if (keepForce == "A" || keepForce == "B") { PlayerPrefs.SetString(ForceKey, keepForce); PlayerPrefs.Save(); }
        group = '\0';
        DropCopies(false);
    }

    /// <summary>The debug override ("A", "B" or "").</summary>
    public static string DebugForce => PlayerPrefs.GetString(ForceKey, "");

    /// <summary>Editor / development: force a group ("A", "B"), or "" for the real one. Takes effect on the next scene load.</summary>
    public static void SetDebugForce(string g)
    {
        if (g == "A" || g == "B") PlayerPrefs.SetString(ForceKey, g); else PlayerPrefs.DeleteKey(ForceKey);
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

    /// <summary>1 where group B's shifted levels are in play: the 3.15 game scene, the menu, the splash (group B only
    /// exists in builds that play 3.15). 0 for A, for players outside the test, and while another game scene is being
    /// played (editor: a 3.12 scene played directly keeps its own levels).</summary>
    public static int Shift
    {
        get
        {
            if (Group != 'B') return 0;
            Scene s = SceneManager.GetActiveScene();
            if (s.handle != sceneHandle)
            {
                sceneHandle = s.handle;
                string n = s.name ?? "";
                sceneShifts = n == GameLaunchRequest.BranchTestScene
                              || (Scene315.InBuild && !n.StartsWith("MainScene prop camera", StringComparison.Ordinal));
            }
            return sceneShifts ? 1 : 0;
        }
    }

    /// <summary>The level whose art / warm-up file was made for level position `level` (1-based): level + 1 in
    /// group B, else level. Values below 1 (the menu = 0) pass through.</summary>
    public static int ArtLevel(int level) => level >= 1 ? level + Shift : level;

    // ------------------------------------------------------------------ the shifted checkpoint set

    /// <summary>Group B: the 3.15 checkpoint set without level 1 (a run-time copy; every level one position earlier, its
    /// look tables kept by designSlot). Any other set, group or edit mode: the set itself. Safe to call twice.</summary>
    public static CheckpointSet Map(CheckpointSet set)
    {
        if (set == null || !Application.isPlaying) return set;
        if (set == setCopy) return set;
        if (Group != 'B' || set.name != SetName) return set;
        if (setCopy == null || setSource != set) BuildSetCopy(set);
        return setCopy;
    }

    /// <summary>True for the shifted copy Map made.</summary>
    public static bool IsShiftedSet(CheckpointSet set) => set != null && set == setCopy;

    static void BuildSetCopy(CheckpointSet src)
    {
        if (setCopy != null) Object.Destroy(setCopy);
        DifficultyProfile schedule = DifficultyFollowsWorld && src.scheduleProfile is Scene311DifficultyProfile sp ? ProfileCopy(sp) : src.scheduleProfile;
        CheckpointSet c = ShiftedCopy(src, schedule);
        setSource = src;
        setCopy = c;
        Debug.Log("[StartLevelAB] group B: " + src.name + " without level 1 - " + c.Count + " levels, level 1 = " +
                  (c.Get(1) != null ? c.Get(1).displayName : "?"));
    }

    /// <summary>A new run-time copy of `src` without level 1, every level one position earlier (its look tables kept by
    /// designSlot), its schedule profile `schedule`. Map caches one; the editor self-test makes its own.</summary>
    public static CheckpointSet ShiftedCopy(CheckpointSet src, DifficultyProfile schedule)
    {
        var c = ScriptableObject.CreateInstance<CheckpointSet>();
        c.name = src.name;   // the same name: Map keeps recognising it
        c.hideFlags = HideFlags.DontUnloadUnusedAsset;
        c.legsBetweenPortals = src.legsBetweenPortals;
        c.defaultTiming = src.defaultTiming;
        c.scheduleProfile = schedule;
        foreach (CheckpointProfile p in src.checkpoints)
        {
            if (p == null || p.index < 2) continue;   // level 1 is skipped
            CheckpointProfile q = Object.Instantiate(p);
            q.name = p.name;
            q.hideFlags = HideFlags.DontUnloadUnusedAsset;
            q.index = p.index - 1;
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
        if (Group != 'B' || scene.name != GameLaunchRequest.BranchTestScene) return p;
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
        string what = g == 'B' ? "B: level 1 = Crimson's world (level 1's difficulty)" : g == 'A' ? "A: level 1 = Start" : "not in the test";
        return "start A/B " + what + (Forced ? " [forced]" : "") + (g == 'B' ? ", shift " + Shift + " here" : "");
    }
}
