#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 3.12 play-mode soak (editor only): Tools/Scene 3.12/Run Twist + Revive Test while playing MainScene prop camera 3.12.
/// The bot steers; the harness checks every twist leg (length floor, nothing on its faces, the runner carried one face),
/// every obstacle chain (flat, turning, both obstacle legs), and forces deaths to check the revive (missed corner, an
/// obstacle hit on an obstacle leg, a twist leg; too few diamonds = no offer). Writes a short report to Logs/Test312.txt.
/// </summary>
public static class Test312Menu
{
    [MenuItem("Tools/Scene 3.12/Run Twist + Revive Test")]
    public static void Run()
    {
        if (!EditorApplication.isPlaying) { Debug.LogWarning("[Test312] enter play mode first"); return; }
        var go = new GameObject("Test312");
        go.AddComponent<Test312Runner>();
    }
}

public class Test312Runner : MonoBehaviour
{
    public float seconds = 200f;
    public float speed = 2f;

    DynamicPathGenerator gen;
    CubeRailRunner runner;
    Revive312 revive;
    PauseController pause;
    readonly StringBuilder sb = new StringBuilder();
    readonly HashSet<int> checkedLegs = new HashSet<int>();
    int twistLegs, twistBad, twistItemsBad, twistsSeen, carriesOk, carriesBad, chains, chainsBad, revivesOk, revivesBad, noOffer;
    int sections, singles;
    IList segs;

    static readonly FieldInfo SegsF = typeof(DynamicPathGenerator).GetField("allSegments", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly FieldInfo CoinsF = typeof(DynamicPathGenerator).GetField("coins", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly PropertyInfo DiamondsP = typeof(DynamicPathGenerator).GetProperty("Diamonds");

    void Line(string s) { sb.AppendLine(s); }

    IEnumerator Start()
    {
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner = FindFirstObjectByType<CubeRailRunner>();
        revive = gen.GetComponent<Revive312>();
        pause = FindFirstObjectByType<PauseController>();
        segs = (IList)SegsF.GetValue(gen);
        Line($"[Test312] start: level {gen.Score} score, revive {(revive != null)}, fx {(gen.GetComponent<RotatingLegFX312>() != null)}");
        if (runner.IsGameOver || runner.IsWaitingToStart) { runner.Restart(); yield return new WaitForSecondsRealtime(2.5f); }
        if (!AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        TimeScaleMixer.Set(TimeScaleMixer.Source.Debug, speed);

        float end = Time.realtimeSinceStartup + seconds;
        int forced = 0;
        float nextForce = Time.realtimeSinceStartup + 20f;
        StartCoroutine(WatchTwists());
        while (Time.realtimeSinceStartup < end)
        {
            CheckLaidLegs();
            if (runner.IsGameOver) yield return HandleDeath(false);
            else if (Time.realtimeSinceStartup > nextForce && runner.IsRunning && !runner.isFlying)
            {
                // forced deaths, in turn: an obstacle hit (obstacle leg if on one), a missed corner (bot off), a twist leg
                var s = gen.PlayerSegment;
                bool onObstacle = gen.PlayerOnObstacleLeg, onTwist = s != null && s.rotate312;
                int kind = new[] { 2, 0, 1 }[forced % 3];   // a twist leg first, then an obstacle leg, then a missed corner
                if (kind == 0 && !onObstacle && forced < 6) { yield return null; continue; }   // wait for an obstacle leg first
                if (kind == 2 && !onTwist && forced < 6) { yield return null; continue; }      // ... and a twist leg
                forced++;
                nextForce = Time.realtimeSinceStartup + 18f;
                DiamondsP.GetSetMethod(true).Invoke(gen, new object[] { Mathf.Max(gen.Diamonds, 200) });
                if (kind == 1) yield return MissCorner();
                else runner.HitObstacle();
                yield return HandleDeath(true);
            }
            yield return null;
        }

        // Too few diamonds: no offer, the normal game over.
        DiamondsP.GetSetMethod(true).Invoke(gen, new object[] { 0 });
        if (runner.IsRunning) { runner.HitObstacle(); yield return new WaitForSecondsRealtime(1.5f); if (revive != null && !revive.Offering) noOffer++; }

        TimeScaleMixer.Set(TimeScaleMixer.Source.Debug, 1f);
        if (AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        Line($"twist legs {twistLegs} (sections {sections}, singles {singles}) floor-bad {twistBad} items-on-faces {twistItemsBad} | twists played {twistsSeen} carried {carriesOk} not-carried {carriesBad}");
        Line($"obstacle chains {chains} bad {chainsBad} | revives ok {revivesOk} bad {revivesBad} | no-offer-without-diamonds {noOffer}");
        System.IO.Directory.CreateDirectory("Logs");
        System.IO.File.WriteAllText("Logs/Test312.txt", sb.ToString());
        Debug.Log("[Test312] done -> Logs/Test312.txt");
        Destroy(gameObject);
    }

    IEnumerator MissCorner()
    {
        if (AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        float until = Time.realtimeSinceStartup + 12f;
        while (!runner.IsGameOver && Time.realtimeSinceStartup < until) yield return null;
        if (!AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle();
        if (!runner.IsGameOver) runner.HitObstacle();
    }

    IEnumerator HandleDeath(bool forced)
    {
        var deadSeg = gen.PlayerSegment;
        string cause = runner.LastDeathCause;
        float until = Time.realtimeSinceStartup + 3f;
        while (revive != null && !revive.Offering && Time.realtimeSinceStartup < until) yield return null;
        if (revive == null || !revive.Offering)
        {
            if (forced) { revivesBad++; Line($"  no offer after forced death ({cause}), diamonds {gen.Diamonds}, next price {revive?.NextPrice}"); }
            runner.Restart();
            yield return new WaitForSecondsRealtime(3f);
            yield break;
        }
        yield return new WaitForSecondsRealtime(1.0f);   // offer on screen
        int before = gen.Diamonds, price = revive.NextPrice;
        bool ok = revive.Accept();
        yield return new WaitForSecondsRealtime(0.15f);
        var s = gen.PlayerSegment;
        bool placed = s != null && s.cubes.Count > 0 && s.cubes[0] != null && runner.currentCube == s.cubes[0].transform;
        bool face = s != null && runner.CurrentSideIndex == Mathf.Max(0, s.landingSide);
        bool slow = Time.timeScale < 0.9f * TimeScaleMixer.ProductWithout(TimeScaleMixer.Source.Pause) || Time.timeScale < 0.9f;
        bool counting = pause == null || pause.Current == PauseController.State.Resuming;
        bool paid = gen.Diamonds == before - price;
        bool same = deadSeg == null || s == deadSeg;
        bool good = ok && runner.IsRunning && placed && face && counting && paid && same;
        if (good) revivesOk++; else revivesBad++;
        Line($"  revive after {cause}{(deadSeg != null && deadSeg.portalRole == 3 ? " (obstacle leg)" : "")}{(deadSeg != null && deadSeg.rotate312 ? " (twist leg)" : "")}: ok {ok} running {runner.IsRunning} start-of-leg {placed} same-leg {same} landing-face {face} countdown {counting} slow {slow} paid {price} {paid}" +
             (deadSeg != null && deadSeg.rotate312 ? $" twist-reset {!s.rotateDone312}" : ""));
        yield return new WaitForSecondsRealtime(3.5f);
    }

    void CheckLaidLegs()
    {
        var P = gen.Profile as Scene311DifficultyProfile;
        IList coins = (IList)CoinsF.GetValue(gen);
        for (int i = 1; i < segs.Count - 1; i++)
        {
            var s = (DynamicPathGenerator.Segment)segs[i];
            if (checkedLegs.Contains(s.serial)) continue;
            checkedLegs.Add(s.serial);
            if (s.rotate312)
            {
                twistLegs++;
                var prev = (DynamicPathGenerator.Segment)segs[i - 1];
                var next = (DynamicPathGenerator.Segment)segs[i + 1];
                bool inRun = prev.rotate312 || next.rotate312;
                if (!inRun) singles++; else if (!prev.rotate312) sections++;
                float v = Mathf.Max(0.5f, s.speed);
                float T = s.cubes.Count * gen.cubeSize / v;
                float after = T * (1f - s.rotateAt312) - P.rotateTwistSeconds - P.rotateReactSeconds;
                float need = gen.Profile.MinLegSeconds(2, s.serial, false) * 1.1f;
                if (after < need || s.rotateAt312 > 0.25f + 1e-3f) { twistBad++; Line($"  twist leg {s.serial}: {after:0.00}s after the twist < {need:0.00}s (at {s.rotateAt312:0.00})"); }
                bool items = false;
                foreach (GameObject c in s.cubes) if (c != null && c.GetComponentInChildren<PathObstacleGuard>(true) != null) items = true;
                if (coins != null) foreach (object o in coins) { var f = o.GetType().GetField("segment"); if (f != null && f.GetValue(o) == s) items = true; }
                if (items) { twistItemsBad++; Line($"  twist leg {s.serial}: something on its faces"); }
            }
            if (s.obstacleChain312)
            {
                chains++;
                var prev = (DynamicPathGenerator.Segment)segs[i - 1];
                bool flat = Mathf.Abs(s.direction.y) < 0.1f && Mathf.Abs(prev.direction.y) < 0.1f;
                bool turns = Mathf.Abs(Vector3.Dot(s.direction, prev.direction)) < 0.1f;
                if (prev.portalRole != 3 || s.portalRole != 3 || !flat || !turns) { chainsBad++; Line($"  chain leg {s.serial}: prev role {prev.portalRole} flat {flat} turns {turns}"); }
                else Line($"  chain leg {s.serial} (level {s.cycle + 1}): {prev.cubes.Count} + {s.cubes.Count} cubes, turns {(Vector3.Cross(prev.direction, s.direction).y > 0 ? "left" : "right")}");
            }
        }
    }

    IEnumerator WatchTwists()
    {
        DynamicPathGenerator.Segment watching = null;
        int sideBefore = -1;
        while (true)
        {
            var s = gen.PlayerSegment;
            if (s != null && s.rotate312 && !s.rotateDone312 && runner.IsRunning && !runner.IsRevolving) { watching = s; sideBefore = runner.CurrentSideIndex; }
            if (watching != null && watching.rotateDone312)
            {
                twistsSeen++;
                var P = gen.Profile as Scene311DifficultyProfile;
                yield return new WaitForSeconds(P.rotateTwistSeconds + 0.05f);
                int now = runner.CurrentSideIndex;
                int d = ((now - sideBefore) % 4 + 4) % 4;
                if (runner.IsGameOver) { }
                else if (d == 1 || d == 3 || d == 2) carriesOk++;   // carried (the bot may have rolled on after)
                else { carriesBad++; Line($"  twist on leg {watching.serial}: side {sideBefore} -> {now}"); }
                watching = null;
            }
            yield return null;
        }
    }
}

/// <summary>Editor helper: pauses the editor in the middle of the next twist (for a screenshot), or on the revive offer.</summary>
public class Pause312 : MonoBehaviour
{
    public float at = 0.5f;
    public bool onOffer;
    RotatingLegFX312 fx; Revive312 rv;
    void Start() { fx = FindFirstObjectByType<RotatingLegFX312>(); rv = FindFirstObjectByType<Revive312>(); if (!AutoPlayHotkey.IsOn) AutoPlayHotkey.Toggle(); }
    void Update()
    {
        if (onOffer) { if (rv != null && rv.Offering && rv.OfferShown) { UnityEditor.EditorApplication.isPaused = true; Destroy(gameObject); } return; }
        if (fx != null && fx.Twisting && fx.Progress >= at) { UnityEditor.EditorApplication.isPaused = true; Debug.Log("[Pause312] paused at " + fx.Progress.ToString("0.00")); Destroy(gameObject); }
    }
}
#endif
