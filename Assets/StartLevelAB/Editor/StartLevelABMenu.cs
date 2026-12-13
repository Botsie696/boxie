using System;
using System.Collections;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Start Level A-B: force a group for testing (editor PlayerPrefs; also what a development build reads), forget
/// the rolled group, and an offline self-test that checks group B's level k against today's level k + 1, number for
/// number (door schedule, speed, leg times, reaction windows, rescue, the 3.11 level plan, the checkpoint set copy).
/// </summary>
public static class StartLevelABMenu
{
    const string ProfilePath = "Assets/Difficulty/Scene3_12_CheckpointDifficulty.asset";
    const string SetPath = "Assets/ChicagoCheckpoint/CheckpointSet_3_15.asset";

    [MenuItem("Tools/Start Level A-B/Be Group B (start at level 2)", false, 1)]
    static void ForceB() { StartLevelAB.SetDebugForce("B"); Debug.Log("[StartLevelAB] editor: group B forced (next Play)."); }

    [MenuItem("Tools/Start Level A-B/Be Group C (Overgrown Ruins first, Crimson after Storybook Keep)", false, 2)]
    static void ForceC() { StartLevelAB.SetDebugForce("C"); Debug.Log("[StartLevelAB] editor: group C forced (next Play)."); }

    [MenuItem("Tools/Start Level A-B/Be Group A (start at level 1)", false, 2)]
    static void ForceA() { StartLevelAB.SetDebugForce("A"); Debug.Log("[StartLevelAB] editor: group A forced (next Play)."); }

    [MenuItem("Tools/Start Level A-B/No Force (the game as it was)", false, 3)]
    static void NoForce() { StartLevelAB.SetDebugForce(""); Debug.Log("[StartLevelAB] editor: no forced group (the editor plays the game as it was)."); }

    [MenuItem("Tools/Start Level A-B/Clear Saved Group (a build rolls again)", false, 4)]
    static void Forget() { StartLevelAB.ForgetGroup(); Debug.Log("[StartLevelAB] editor: rolled group forgotten."); }

    [MenuItem("Tools/Start Level A-B/Show Status", false, 20)]
    static void Status()
    {
        Debug.Log("[StartLevelAB] force '" + PlayerPrefs.GetString(StartLevelAB.ForceKey, "") + "', rolled '" +
                  PlayerPrefs.GetString(StartLevelAB.GroupKey, "") + "', tutorial done " + TutorialManager.Completed +
                  (Application.isPlaying ? ", now: " + StartLevelAB.Describe() : ""));
    }

    // ------------------------------------------------------------------ self-test

    [MenuItem("Tools/Start Level A-B/Self-Test (offline)", false, 40)]
    public static void SelfTestMenu() => SelfTest(out _);

    /// <summary>Group B's copies against the assets. Returns the number of failures (0 = all good); `report` is the log.</summary>
    public static int SelfTest(out string report)
    {
        var sb = new StringBuilder();
        int fails = 0, checks = 0;
        void Fail(string s) { fails++; if (fails <= 60) sb.AppendLine("  FAIL " + s); }

        var A = AssetDatabase.LoadAssetAtPath<Scene311DifficultyProfile>(ProfilePath);
        var set = AssetDatabase.LoadAssetAtPath<CheckpointSet>(SetPath);
        if (A == null || set == null) { report = "[StartLevelAB] self-test: missing " + (A == null ? ProfilePath : SetPath); Debug.LogError(report); return 1; }
        Scene311DifficultyProfile B = StartLevelAB.ShiftedCopy(A);   // the unused "pure level 2" variant (section 1-3)
        B.tutorialPace = null;   // edit mode: no lessons running
        bool pure = StartLevelAB.DifficultyFollowsWorld;
        CheckpointSet S = StartLevelAB.ShiftedCopy(set, pure ? B : set.scheduleProfile);   // what group B gets
        CheckpointSet keepActive = CheckpointSet.Active;
        try
        {
            if (A.levelShift != 0) Fail("the asset's levelShift is " + A.levelShift);

            // 0. as shipped: B keeps the 3.15 profile itself (each position's difficulty, the lessons and level 1's rules)
            checks += 2;
            sb.AppendLine(pure ? "  DIFFICULTY FOLLOWS THE WORLD (pure level 2)" : "  difficulty by position: B's level N = A's level N (same profile asset)");
            if (!pure && S.scheduleProfile != set.scheduleProfile) Fail("B's set copy has another schedule profile");
            if (!pure && StartLevelAB.MapProfile(A, default) != A) Fail("MapProfile gave B a profile copy");

            // 0b. the world tables: by design slot, both ways (Flower / Spice Route / Pencil find their level through it)
            CheckpointSet.Active = S;
            for (int i = 1; i <= S.Count; i++)
            {
                checks += 2;
                CheckpointProfile p = set.Get(StartLevelAB.OriginalAt('B', i));
                if (p == null) continue;
                int slot = p.designSlot > 0 ? p.designSlot : p.index;
                if (CheckpointSet.DesignSlot(i) != slot) Fail($"B DesignSlot({i}) = {CheckpointSet.DesignSlot(i)}, want {slot} ({p.displayName})");
                if (CheckpointSet.PositionOfSlot(slot) != i) Fail($"B PositionOfSlot({slot}) = {CheckpointSet.PositionOfSlot(slot)}, want {i} ({p.displayName})");
            }
            sb.AppendLine($"  B: Blossom Vale (slot 6) at level {CheckpointSet.PositionOfSlot(6)}, Sketchbook (8) at {CheckpointSet.PositionOfSlot(8)}, Spice Route (10) at {CheckpointSet.PositionOfSlot(10)}, Chicago (14) at {CheckpointSet.PositionOfSlot(14)}");
            CheckpointSet.Active = set;
            for (int i = 1; i <= set.Count; i++)
            {
                checks++;
                CheckpointProfile p = set.Get(i);
                int slot = p.designSlot > 0 ? p.designSlot : p.index;
                if (CheckpointSet.PositionOfSlot(slot) != i) Fail($"A PositionOfSlot({slot}) = {CheckpointSet.PositionOfSlot(slot)}, want {i} ({p.displayName})");
            }
            CheckpointSet.Active = keepActive;
            int D1 = A.PortalLeg(1, 50);
            const int Levels = 19;
            sb.AppendLine("  -- the unused \"pure level 2\" variant (DifficultyFollowsWorld = true): B level k = A level k + 1 --");

            // 1. doors: B's door k = A's door k + 1, counted from A's door 1
            for (int k = 0; k <= Levels; k++)
            {
                checks++;
                int a = A.PortalLeg(k + 1, 50) - D1, b = B.PortalLeg(k, 50);
                if (a != b) Fail($"door {k}: B {b} vs A {a}");
            }
            sb.AppendLine($"  A level 1 = legs 0-{D1 - 1}; B level 1 = A level 2 ({B.PortalLeg(1, 50)} legs), B 18 levels end at leg {B.PortalLeg(18, 50)}");

            // 2. every leg's numbers: B leg L = A leg L + D1 (the first legs of B's level 1 have no blend from a level before)
            int blend0 = 0, end = B.PortalLeg(Levels, 50) + 120, diffs = 0;
            var firstDiff = new StringBuilder();
            for (int leg = 0; leg < end; leg++)
            {
                int la = leg + D1;
                checks += 7;
                bool d = false;
                d |= !Same(B.SpeedForLeg(leg), A.SpeedForLeg(la));
                d |= B.DurationRange(leg) != A.DurationRange(la);
                d |= !Same(B.THuman(1, leg, false), A.THuman(1, la, false));
                d |= !Same(B.THuman(2, leg, false), A.THuman(2, la, false));
                d |= !Same(B.THuman(1, leg, true), A.THuman(1, la, true));
                d |= !Same(B.RescueWindowAt(leg), A.RescueWindowAt(la));
                d |= !Same(B.RescueReachAt(leg), A.RescueReachAt(la));
                if (!d) continue;
                if (leg < 10) { blend0++; continue; }   // B's first level opens at its own start speed (A blends in from level 1)
                diffs++;
                if (firstDiff.Length < 600) firstDiff.Append($" leg {leg}: speed {B.SpeedForLeg(leg):0.000}/{A.SpeedForLeg(la):0.000} dur {B.DurationRange(leg)}/{A.DurationRange(la)} th1 {B.THuman(1, leg, false):0.000}/{A.THuman(1, la, false):0.000};");
            }
            if (diffs > 0) Fail($"{diffs} legs (10+) differ from A at leg + {D1}:{firstDiff}");
            sb.AppendLine($"  legs 0-{end - 1} compared; {blend0} of B's first 10 legs differ (expected: A's level 2 blends in from level 1's end speed there)");
            sb.AppendLine($"  B level 1 starts at {B.SpeedForLeg(0):0.00} u/s (A level 1 {A.SpeedForLeg(0):0.00}, A level 2 at its door {A.SpeedForLeg(D1):0.00})");

            // 3. per-level numbers and the 3.11 level plan: B level k = A level k + 1
            for (int k = 0; k < Levels; k++)
            {
                checks += 12;
                Eq($"shape {k}", Dump(B.ShapeForCycle(k)), Dump(A.ShapeForCycle(k + 1)));
                Eq($"decoy {k}", B.DecoyChanceOverride(k), A.DecoyChanceOverride(k + 1));
                Eq($"coins {k}", B.CoinChanceScale(k), A.CoinChanceScale(k + 1));
                Eq($"cost cap {k}", B.LegCostCapForCycle(k), A.LegCostCapForCycle(k + 1));
                Eq($"build {k}", B.BuildAvgForCycle(k), A.BuildAvgForCycle(k + 1));
                Eq($"peak {k}", B.PeakForCycle(k), A.PeakForCycle(k + 1));
                Eq($"family {k}", B.ForcedFamily(k), A.ForcedFamily(k + 1));
                Eq($"power-up {k}", B.PowerUpGuaranteePos(k), A.PowerUpGuaranteePos(k + 1));
                Eq($"runways {k}", B.RunwaysFor312(k, 3), A.RunwaysFor312(k + 1, 3));
                Eq($"runway plan {k}", Dump(B.RunwayPlan(k)), Dump(A.RunwayPlan(k + 1)));
                Eq($"level plan {k}", Dump(B.Spec311(k)), Dump(A.Spec311(k + 1)));
                Eq($"level pos {k}", B.LevelPos312(B.PortalLeg(k, 50) + 3), A.LevelPos312(A.PortalLeg(k + 1, 50) + 3));
            }
            LevelSpec311 s0 = B.Spec311(0);
            sb.AppendLine($"  B level 1 plan: real level {s0.level}, {s0.length} legs, finale {s0.finaleStart}-{s0.exhaleStart - 1}, {s0.signature}, boosts {s0.boosts}, runways {s0.runways}, slow-mo {s0.slowMos}");

            // 4. the checkpoint set copy
            checks++;
            if (S.Count != set.Count - 1) Fail($"set copy has {S.Count} levels (asset {set.Count})");
            for (int i = 1; i <= S.Count; i++)
            {
                checks += 4;
                CheckpointProfile q = S.Get(i), p = set.Get(StartLevelAB.OriginalAt('B', i));
                if (q == null || p == null) { Fail($"set level {i} missing"); continue; }
                if (q.displayName != p.displayName) Fail($"set level {i}: {q.displayName} vs {p.displayName}");
                if (q.look != p.look) Fail($"set level {i}: look {q.look} vs {p.look}");
                int slot = p.designSlot > 0 ? p.designSlot : p.index;
                if (q.designSlot != slot) Fail($"set level {i}: design slot {q.designSlot} vs {slot}");
                if (q.Portal != i - 1) Fail($"set level {i}: portal {q.Portal}");
            }
            CheckpointLookSequence seq = S.BuildRuntimeSequence();
            checks += 2;
            if (seq.baseLook != set.Get(2).look) Fail("runtime sequence base look is not level 2's");
            if (seq.entries.Count < 1 || seq.Find(1) == null || seq.Find(1).look != set.Get(StartLevelAB.OriginalAt('B', 2)).look) Fail("portal 1 of B should lead to real level " + StartLevelAB.OriginalAt('B', 2));
            UnityEngine.Object.DestroyImmediate(seq);
            var names = new StringBuilder();
            for (int i = 1; i <= Mathf.Min(5, S.Count); i++) names.Append(i).Append(' ').Append(S.Get(i).displayName).Append(", ");
            sb.AppendLine($"  set: {S.Count} levels: {names}...");

            // 4a. the inserted level (Toy Kingdom, 2026-12-12): every group plays it right after Crimson, nothing lost or twice
            int ins = StartLevelAB.NoteInsert(set);
            sb.AppendLine(ins > 0 ? $"  inserted: {StartLevelAB.InsertName} (disk index {ins}) after Crimson" : "  no inserted level in the set");
            foreach (char g in new[] { 'A', 'B', 'C' })
            {
                CheckpointSet G = StartLevelAB.ReorderedCopy(set, set.scheduleProfile, g);
                try
                {
                    checks += 3;
                    int want = g == 'A' ? set.Count : set.Count - 1;
                    if (G.Count != want) Fail($"{g} copy has {G.Count} levels, want {want}");
                    var seenG = new System.Collections.Generic.HashSet<string>();
                    int crimsonAtG = -1, insAt = -1, mooAtG = -1, brAtG = -1;
                    for (int i = 1; i <= G.Count; i++)
                    {
                        CheckpointProfile q = G.Get(i);
                        if (q == null) { Fail($"{g} level {i} missing"); continue; }
                        if (!seenG.Add(q.displayName)) Fail($"{g} level {i}: {q.displayName} twice");
                        if (q.displayName == "Crimson") crimsonAtG = i;
                        if (q.displayName == StartLevelAB.InsertName) insAt = i;
                        if (q.displayName == StartLevelAB.Insert2AfterName) mooAtG = i;
                        if (q.displayName == StartLevelAB.Insert2Name) brAtG = i;
                    }
                    if (ins > 0 && (insAt < 0 || insAt != crimsonAtG + 1)) Fail($"{g}: {StartLevelAB.InsertName} at {insAt}, Crimson at {crimsonAtG}");
                    // 4a+. Block Rain (2026-12-12): right after The Mooooo in every group
                    checks++;
                    if (StartLevelAB.InsertedAt(StartLevelAB.Insert2Name) > 0 && (brAtG < 0 || brAtG != mooAtG + 1)) Fail($"{g}: {StartLevelAB.Insert2Name} at {brAtG}, {StartLevelAB.Insert2AfterName} at {mooAtG}");
                    sb.AppendLine($"  {g}: {StartLevelAB.Insert2Name} at {brAtG} (after {StartLevelAB.Insert2AfterName} at {mooAtG})");
                    var gn = new StringBuilder();
                    for (int i = 1; i <= Mathf.Min(6, G.Count); i++) gn.Append(i).Append(' ').Append(G.Get(i).displayName).Append(", ");
                    sb.AppendLine($"  {g} order: {G.Count} levels: {gn}...");
                }
                finally
                {
                    foreach (CheckpointProfile q in G.checkpoints) if (q != null) UnityEngine.Object.DestroyImmediate(q);
                    UnityEngine.Object.DestroyImmediate(G);
                }
            }

            // 4b. group C's order (2026-12-07): Overgrown, Verdant, Storybook, Crimson, Blossom ... Ocean Drive
            CheckpointSet C = StartLevelAB.ReorderedCopy(set, set.scheduleProfile, 'C');
            try
            {
                checks += 2;
                if (C.Count != set.Count - 1) Fail($"C copy has {C.Count} levels (asset {set.Count})");
                var seen = new System.Collections.Generic.HashSet<string>();
                int crimsonAt = -1, storyAt = -1;
                for (int i = 1; i <= C.Count; i++)
                {
                    checks += 4;
                    CheckpointProfile q = C.Get(i);
                    int orig = StartLevelAB.OriginalAt('C', i);
                    CheckpointProfile p = set.Get(orig);
                    if (q == null || p == null) { Fail($"C level {i} missing"); continue; }
                    if (q.displayName != p.displayName || q.look != p.look) Fail($"C level {i}: {q.displayName} vs real {orig} {p.displayName}");
                    int slot = p.designSlot > 0 ? p.designSlot : p.index;
                    if (q.designSlot != slot) Fail($"C level {i}: design slot {q.designSlot} vs {slot}");
                    if (q.Portal != i - 1) Fail($"C level {i}: portal {q.Portal}");
                    if (!seen.Add(q.displayName)) Fail($"C level {i}: {q.displayName} twice");
                    if (q.displayName == "Crimson") crimsonAt = i;
                    if (q.displayName == StartLevelAB.CrimsonAfterName) storyAt = i;
                    if (q.displayName == "Start") Fail("C plays Start");
                }
                checks += 2;
                if (C.Get(1) == null || C.Get(1).displayName != "Overgrown Ruins") Fail("C level 1 is not Overgrown Ruins");
                if (crimsonAt < 0 || crimsonAt != storyAt + 1) Fail($"C: Crimson at {crimsonAt}, {StartLevelAB.CrimsonAfterName} at {storyAt}");
                var cn = new StringBuilder();
                for (int i = 1; i <= Mathf.Min(6, C.Count); i++) cn.Append(i).Append(' ').Append(C.Get(i).displayName).Append(", ");
                sb.AppendLine($"  C set: {C.Count} levels: {cn}...");
            }
            finally
            {
                foreach (CheckpointProfile q in C.checkpoints) if (q != null) UnityEngine.Object.DestroyImmediate(q);
                UnityEngine.Object.DestroyImmediate(C);
            }

            // 5. the asset is untouched
            checks++;
            if (A.levelShift != 0 || A.tutorialPace != null) Fail("the asset was changed");
        }
        catch (Exception e) { Fail("exception: " + e); }
        finally
        {
            CheckpointSet.Active = keepActive;
            foreach (CheckpointProfile q in S.checkpoints) if (q != null) UnityEngine.Object.DestroyImmediate(q);
            UnityEngine.Object.DestroyImmediate(S);
            UnityEngine.Object.DestroyImmediate(B);
            A.ClearLevelCaches();
        }

        report = $"[StartLevelAB] self-test: {(fails == 0 ? "ALL GOOD" : fails + " FAILED")} ({checks} checks)\n" + sb;
        if (fails == 0) Debug.Log(report); else Debug.LogError(report);
        return fails;

        void Eq<T>(string what, T b, T a) { if (!Equals(a, b)) Fail($"{what}: B {Short(b)} vs A {Short(a)}"); }
    }

    static bool Same(float a, float b) => Mathf.Abs(a - b) <= 1e-5f * Mathf.Max(1f, Mathf.Abs(a));
    static string Short(object o) { string s = o != null ? o.ToString() : "null"; return s.Length > 160 ? s.Substring(0, 160) + "..." : s; }

    /// <summary>Every public field (arrays, lists, structs included) as text, for comparing two plans.</summary>
    static string Dump(object o)
    {
        var sb = new StringBuilder();
        DumpInto(sb, o, 0);
        return sb.ToString();
    }

    static void DumpInto(StringBuilder sb, object o, int depth)
    {
        if (o == null) { sb.Append("null"); return; }
        Type t = o.GetType();
        if (depth > 6) { sb.Append('…'); return; }
        if (o is float f) { sb.Append(f.ToString("R")); return; }
        if (o is string || t.IsPrimitive || t.IsEnum) { sb.Append(o); return; }
        if (o is Vector2 || o is Vector3 || o is Vector2Int || o is Vector3Int || o is Vector4 || o is Color) { sb.Append(o.ToString()); return; }
        if (o is IEnumerable e)
        {
            sb.Append('[');
            foreach (object x in e) { DumpInto(sb, x, depth + 1); sb.Append(','); }
            sb.Append(']');
            return;
        }
        sb.Append('{');
        foreach (FieldInfo fi in t.GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            sb.Append(fi.Name).Append('=');
            DumpInto(sb, fi.GetValue(o), depth + 1);
            sb.Append(';');
        }
        sb.Append('}');
    }
}
