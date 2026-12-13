using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CurveLevel
{
    /// <summary>
    /// Curve level stress test (run by CurveProbe in Play mode, no rendering needed). Simulates players frame by frame
    /// through the real runner + track code, at every difficulty and at 60 and 30 fps:
    /// - SLOPPY: a correct player whose taps land anywhere in the fair window - from inside the previous bend (held for the
    ///   new leg) to the last moment before the first thing that can kill a wrong face, double taps 0.05-0.12 s apart,
    ///   always one frame late. Must NEVER die; every death is printed with the leg's numbers.
    /// - SKIP: on one leg the player does not roll (or rolls off the right face) - must die on that leg.
    /// - LATE: on one 1-roll leg the roll comes 0.07 s after the last fair moment - must die on that leg.
    /// </summary>
    public static class CurveStress
    {
        enum Kind { Sloppy, Skip, Late }

        sealed class Plan
        {
            public int serial, rolls, raw1, raw2;
            public float s1, s2;
            public bool done1, done2, test;
        }

        public static int Failures;

        public static IEnumerator Run(CurveGame game, StringBuilder log, int sloppyLegs = 260, int sloppyRuns = 3, int checkRuns = 10)
        {
            Failures = 0;
            CurveMode keep = game.Difficulty.mode;
            float keepRow = game.Difficulty.row;
            int keepFinite = game.track.finiteLegs;
            bool keepPickups = game.track.questPickups;
            game.track.finiteLegs = 0;            // the endless checks run the endless track
            game.track.questPickups = false;
            game.Difficulty.row = -1f;
            game.Simulating = true;
            float[] dts = { 1f / 60f, 1f / 30f };
            log.AppendLine("== stress test (simulated players, real runner + track code) ==");
            var rng = new System.Random(12345);
            for (int m = 0; m < 4; m++)
            {
                game.Difficulty.mode = (CurveMode)m;
                foreach (float dt in dts)
                {
                    var r = new Result();
                    for (int i = 0; i < sloppyRuns; i++) { RunOne(game, Kind.Sloppy, rng.Next(), dt, sloppyLegs, -1, rng, r); yield return null; }
                    for (int i = 0; i < checkRuns; i++) { RunOne(game, Kind.Skip, rng.Next(), dt, 400, rng.Next(6, 120), rng, r); yield return null; }
                    for (int i = 0; i < checkRuns; i++) { RunOne(game, Kind.Late, rng.Next(), dt, 400, rng.Next(6, 120), rng, r); yield return null; }
                    bool ok = r.sloppyDeaths == 0 && r.skipMissed == 0 && r.lateMissed == 0;
                    if (!ok) Failures++;
                    log.AppendLine($"{CurveDifficulty.Name((CurveMode)m),-6} {1f / dt:F0}fps: sloppy {r.sloppyLegs} legs, deaths {r.sloppyDeaths} | skip {r.skipDied}/{r.skipTried} died | late {r.lateDied}/{r.lateTried} died | speed {r.vMin:F1}..{r.vMax:F1} | tightest window landing->last fair tap {r.tightest * 1000f:F0} ms (unfair legs {r.unfair}) | shortest bend {r.shortestBend * 1000f:F0} ms {(ok ? "OK" : "FAIL")}");
                    foreach (string d in r.details) log.AppendLine("   " + d);
                }
            }
            game.Difficulty.mode = keep;
            game.Difficulty.row = keepRow;
            game.track.finiteLegs = keepFinite;
            game.track.questPickups = keepPickups;
            if (keepFinite > 0) yield return QuestDetours(game, log);
            game.Simulating = false;
            log.AppendLine(Failures == 0 ? "stress: ALL OK" : $"stress: {Failures} FAILING rows");
        }

        /// <summary>
        /// Rescue quest runs (40 legs + pickups on risky faces): a bot that rolls onto EVERY detour (letter, diamond, coin
        /// run) as soon as it lands and back right after the last item must never die, at the four difficulty rows and at
        /// 60 / 30 fps, and must collect every letter (the windows are real).
        /// </summary>
        static IEnumerator QuestDetours(CurveGame game, StringBuilder log, int runs = 6)
        {
            CurveTrack track = game.track;
            CurveRunner runner = game.runner;
            float keepRow = game.Difficulty.row;
            float[] dts = { 1f / 60f, 1f / 30f };
            var rng = new System.Random(777);
            int got = 0;
            System.Action<Pickup> counter = _ => got++;
            runner.PickupTaken += counter;
            log.AppendLine("== quest detours (greedy bot: every risky letter / diamond / coin run) ==");
            for (int m = 0; m < 4; m++)
            {
                game.Difficulty.row = m;
                foreach (float dt in dts)
                {
                    int deaths = 0, placed = 0, letters = 0, words = 0, legs = 0;
                    got = 0;
                    var details = new List<string>();
                    for (int i = 0; i < runs; i++)
                    {
                        game.ResetRun(rng.Next());
                        runner.autoPlay = true;
                        runner.greedy = true;
                        runner.godMode = false;
                        runner.forceFace = -1;
                        int before = got, seen = 0;
                        var counted = new HashSet<Pickup>();
                        int steps = 0;
                        while (runner.Alive && steps++ < 60000 && runner.S < track.FinaleS0)
                        {
                            game.Simulate(dt);
                            foreach (Pickup p in track.pickups) if (counted.Add(p)) seen++;
                        }
                        placed += seen;
                        legs += track.LegsLaid;
                        int took = got - before;
                        if (track.Word.Length > 0) { letters += track.Word.Length; if (took >= seen && seen > 0) words++; }
                        if (!runner.Alive) { deaths++; if (details.Count < 4) details.Add($"death {runner.DeathCause}: {runner.DeathDetail}"); }
                        yield return null;
                    }
                    bool ok = deaths == 0 && got >= placed;
                    if (!ok) Failures++;
                    log.AppendLine($"row {m} {1f / dt:F0}fps: {runs} runs, deaths {deaths}, pickups {got}/{placed}, full words {words}/{runs} {(ok ? "OK" : "FAIL")}");
                    foreach (string d in details) log.AppendLine("   " + d);
                }
            }
            runner.PickupTaken -= counter;

            // the obstacle legs at a human's pace: the bot waits the FULL T_human after every new decision (landing on a leg,
            // passing a barrier; a barrier is seen coming, so the detour share of it) and never pre-taps in a bend - it must
            // still never die (the stations' in / out room is real)
            log.AppendLine("== quest obstacle legs (human bot: the full T_human per decision, holds / dodges every barrier) ==");
            for (int m = 0; m < 4; m++)
            {
                game.Difficulty.row = m;
                foreach (float dt in dts)
                {
                    int deaths = 0, stations = 0, legsRun = 0, doubles = 0;
                    var details = new List<string>();
                    for (int i = 0; i < runs; i++)
                    {
                        game.ResetRun(rng.Next());
                        runner.autoPlay = true;
                        runner.greedy = false;
                        runner.godMode = false;
                        runner.forceFace = -1;
                        runner.humanReact = 1f;
                        var counted = new HashSet<Leg>();
                        int steps = 0;
                        while (runner.Alive && steps++ < 60000 && runner.S < track.FinaleS0)
                        {
                            game.Simulate(dt);
                            foreach (Leg l in track.legs)
                                if (l.stationS1 > 0f && counted.Add(l)) { stations++; if ((l.stationMask & (l.stationMask - 1)) != 0) doubles++; }
                        }
                        legsRun += track.LegsLaid;
                        if (!runner.Alive)
                        {
                            deaths++;
                            Leg dl = track.LegAt(runner.S);
                            string legInfo = dl == null ? "" : $" | leg {dl.serial} v {dl.speed:F1} rolls {dl.rolls} straight {dl.straight.length:F1} T_human {track.difficulty.THuman(Mathf.Max(1, dl.rolls), dl.serial):F2}" + (dl.stationS1 > 0f ? $" barrier [{dl.stationS0:F1}..{dl.stationS1:F1}] open {dl.stationOpen} mask {dl.stationMask}" : " no barrier") + $" straight [{dl.straight.s0:F1}..{dl.straight.S1:F1}] | decision at {runner.BotDecisionS:F2}, rolled at {runner.BotRollS:F2} (wait {runner.BotWait:F2} s, waited {runner.BotWaited:F3}), speed {runner.Speed:F2}";
                            if (details.Count < 4) details.Add($"death {runner.DeathCause}: {runner.DeathDetail}{legInfo}");
                        }
                        yield return null;
                    }
                    bool ok = deaths == 0 && stations > 0;
                    if (!ok) Failures++;
                    log.AppendLine($"row {m} {1f / dt:F0}fps: {runs} runs, deaths {deaths}, barriers {stations} ({doubles} on two faces) {(ok ? "OK" : "FAIL")}");
                    foreach (string d in details) log.AppendLine("   " + d);
                }
            }
            runner.humanReact = 0f;
            runner.autoPlay = false;
            runner.greedy = false;
            game.Difficulty.row = keepRow;
        }

        sealed class Result
        {
            public int sloppyLegs, sloppyDeaths, skipTried, skipDied, skipMissed, lateTried, lateDied, lateMissed, unfair;
            public float vMin = 999f, vMax, tightest = 999f, shortestBend = 999f;
            public readonly List<string> details = new List<string>();
        }

        static Leg FindLeg(CurveTrack track, int serial)
        {
            foreach (Leg l in track.legs) if (l.serial == serial) return l;
            return null;
        }

        static void RunOne(CurveGame game, Kind kind, int seed, float dt, int maxLegs, int testLeg, System.Random rng, Result r)
        {
            CurveTrack track = game.track;
            CurveRunner runner = game.runner;
            game.ResetRun(seed);
            runner.autoPlay = false;
            runner.godMode = false;
            runner.greedy = false;
            runner.forceFace = -1;
            var plans = new List<Plan>();
            int nextPlan = 0, prevInner = Faces.Top;
            float lastTapS = runner.S;
            bool testArmed = kind != Kind.Sloppy;
            int testSerial = -1;
            int steps = 0, cleared = 0;
            float frameLate = dt;   // a human tap lands on the next frame

            while (runner.Alive && steps++ < 200000)
            {
                // plan the next leg once the runner is close enough to have seen it
                Leg next = FindLeg(track, nextPlan);
                Leg prev = nextPlan > 0 ? FindLeg(track, nextPlan - 1) : null;
                if (next != null && (prev == null || runner.S >= prev.bend.s0 - 0.5f * prev.speed))
                {
                    var p = new Plan { serial = next.serial, rolls = next.rolls };
                    float v = next.speed, pv = prev != null ? prev.speed : v;
                    float landing = prev != null ? prev.bend.S1 : runner.S;
                    float rescue = track.difficulty.Rescue * v;
                    float kill = Mathf.Min(next.firstHazardS - runner.hitHalfLength, next.bend.s0 + Mathf.Max(0.15f, rescue));
                    float gap = Rand(rng, 0.05f, 0.16f);   // a human double tap
                    float need = (next.rolls == 2 ? gap + 0.035f : 0.25f * runner.rollSeconds) + frameLate + 0.01f;
                    float latest = kill - need * v;
                    float holdFrom = prev != null ? prev.bend.s0 - track.difficulty.preBendBuffer * pv * 0.9f : runner.S;
                    float earliest = Mathf.Max(lastTapS + 0.04f * v, holdFrom);
                    if (next.rolls > 0 && prev != null)
                    {
                        // seconds from landing on the leg to the last fair tap (what a human really gets)
                        r.tightest = Mathf.Min(r.tightest, (latest - landing) / v);
                        if (latest < landing) r.unfair++;
                    }
                    if (latest < earliest) latest = earliest;
                    // a third of the taps inside the previous bend (held), the rest anywhere on the straight
                    p.s1 = rng.NextDouble() < 0.33 && prev != null ? Rand(rng, earliest, Mathf.Max(earliest, landing)) : Rand(rng, Mathf.Max(earliest, landing), latest);
                    p.s2 = p.s1 + gap * v;
                    int d = Faces.Wrap(next.Inner - prevInner);
                    p.raw1 = d == 1 ? 1 : d == 3 ? -1 : (rng.NextDouble() < 0.5 ? 1 : -1);
                    p.raw2 = p.raw1;

                    if (testSerial >= 0) p.rolls = -1;   // after the test leg the player stops: only that leg decides
                    bool isTest = testArmed && next.serial >= testLeg && (kind == Kind.Skip || next.rolls == 1);
                    if (isTest)
                    {
                        testArmed = false;
                        testSerial = next.serial;
                        p.test = true;
                        if (kind == Kind.Skip)
                        {
                            if (next.rolls == 0) { p.rolls = 1; p.raw1 = 1; p.s1 = Mathf.Max(earliest, landing) + 0.02f * v; }   // rolls off the right face
                            else p.rolls = -1;                                                                                 // never rolls
                        }
                        else
                        {
                            // the last fair moment for the face the runner is on: a roll must have started by the bend (+ rescue)
                            // and be a quarter done before an obstacle on that face; tap 0.07 s after it
                            float lastFair = next.bend.s0 + Mathf.Max(0.15f, rescue);
                            foreach (Hazard hz in track.hazards)
                                if (hz.face == prevInner && hz.s0 >= next.straight.s0 && hz.s0 < next.bend.S1)
                                    lastFair = Mathf.Min(lastFair, hz.s0 - runner.hitHalfLength - 0.25f * runner.rollSeconds * v);
                            p.s1 = lastFair + 0.07f * v;
                        }
                    }
                    if (p.rolls > 0) lastTapS = p.rolls == 2 ? p.s2 : p.s1;
                    plans.Add(p);
                    prevInner = next.Inner;
                    nextPlan++;
                }

                foreach (Plan p in plans)
                {
                    if (p.rolls <= 0) continue;
                    if (!p.done1 && runner.S >= p.s1) { runner.Tap(p.raw1); p.done1 = true; }
                    if (p.rolls == 2 && p.done1 && !p.done2 && runner.S >= p.s2) { runner.Tap(p.raw2); p.done2 = true; }
                }
                plans.RemoveAll(p => (p.rolls <= 0 || (p.done1 && (p.rolls == 1 || p.done2))) && p.serial < nextPlan - 3);

                game.Simulate(dt);
                r.vMin = Mathf.Min(r.vMin, runner.Speed);
                r.vMax = Mathf.Max(r.vMax, runner.Speed);
                Leg here = track.LegAt(runner.S);
                if (here != null)
                {
                    r.shortestBend = Mathf.Min(r.shortestBend, here.bend.length / Mathf.Max(1f, here.speed));
                    cleared = Mathf.Max(cleared, here.serial);
                }
                if (kind == Kind.Sloppy && cleared >= maxLegs) break;
                if (kind != Kind.Sloppy && testSerial >= 0 && here != null && here.serial > testSerial + 1) break;
            }

            Leg at = track.LegAt(runner.S);
            int deathLeg = at != null ? at.serial : -1;
            // a death right at a leg's start can belong to the previous leg's bend end
            if (!runner.Alive && at != null && runner.S - at.straight.s0 < 0.3f) deathLeg = at.serial - 1;
            switch (kind)
            {
                case Kind.Sloppy:
                    r.sloppyLegs += cleared;
                    if (!runner.Alive)
                    {
                        r.sloppyDeaths++;
                        if (r.details.Count < 8) r.details.Add($"SLOPPY DEATH leg {deathLeg} ({runner.DeathCause}): {runner.DeathDetail}; {Describe(track, plans, deathLeg, runner)}");
                    }
                    break;
                case Kind.Skip:
                    r.skipTried++;
                    if (!runner.Alive && (deathLeg == testSerial || deathLeg == testSerial + 0)) r.skipDied++;
                    else { r.skipMissed++; if (r.details.Count < 8) r.details.Add($"SKIP leg {testSerial} not punished (alive {runner.Alive}, died on leg {deathLeg})"); }
                    break;
                case Kind.Late:
                    r.lateTried++;
                    if (!runner.Alive && deathLeg == testSerial) r.lateDied++;
                    else { r.lateMissed++; if (r.details.Count < 8) r.details.Add($"LATE leg {testSerial} not punished (alive {runner.Alive}, died on leg {deathLeg}: {runner.DeathDetail})"); }
                    break;
            }
        }

        static string Describe(CurveTrack track, List<Plan> plans, int serial, CurveRunner runner)
        {
            Leg l = FindLeg(track, serial);
            Plan p = plans.Find(x => x.serial == serial);
            if (l == null) return "(leg gone)";
            return $"S {runner.S:F2} v {l.speed:F1} rolls {l.rolls} straight [{l.straight.s0:F1}..{l.straight.S1:F1}] bend [{l.bend.s0:F1}..{l.bend.S1:F1}] firstHazard {(l.firstHazardS < 1e6f ? l.firstHazardS.ToString("F1") : "-")}" +
                   (p != null ? $" taps s1 {p.s1:F1} s2 {(p.rolls == 2 ? p.s2.ToString("F1") : "-")} done {p.done1}/{p.done2}" : " (no plan)");
        }

        static float Rand(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();
    }
}
