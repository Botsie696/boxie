#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor-only (2026-12-11, user: "in endless mode around 60 there is a small gap, the player always dies, usually the
/// first endless run, not after a restart"). EndlessGapProbe.Arm(level, seconds) then play JourneyMenu: the menu opens
/// that level's ENDLESS run (like the infinity button), the bot plays, and every 0.2 s the laid track is checked
/// (DynamicPathGenerator.DebugCheckTrack: joins, cubes in place). Deaths are logged with their cause and the legs around.
/// Writes Temp/EndlessGapProbe/result.txt, then stops play. Debug ALL LEVELS is switched on for the run and back after.
/// </summary>
public class EndlessGapProbe : MonoBehaviour
{
    const string Key = "EndlessGapProbe.Armed";
    public static string OutDir = "Temp/EndlessGapProbe";

    int level;
    float maxSeconds, sceneAt, nextCheck, endAt = -1f;
    bool launched, wasOver, unlockWas;
    int deaths, lastSerial = -1;
    DynamicPathGenerator gen;
    CubeRailRunner runner;
    readonly StringBuilder report = new StringBuilder();
    readonly HashSet<string> seen = new HashSet<string>();

    /// <summary>force = both endless timers fire early and 2 legs apart (one-side at +12, slow motion at +14), the
    /// collision the 12-11 fix is about; false = the game's own timers.</summary>
    public static void Arm(int level, float seconds, bool force = false)
    {
        SessionState.SetString(Key, level + "|" + seconds + "|" + (force ? 1 : 0));
        System.IO.Directory.CreateDirectory(OutDir);
        if (System.IO.File.Exists(OutDir + "/done.txt")) System.IO.File.Delete(OutDir + "/done.txt");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoRun()
    {
        string a = SessionState.GetString(Key, "");
        if (string.IsNullOrEmpty(a)) return;
        SessionState.EraseString(Key);
        string[] t = a.Split('|');
        var p = new GameObject("EndlessGapProbe").AddComponent<EndlessGapProbe>();
        DontDestroyOnLoad(p.gameObject);
        p.level = int.Parse(t[0]);
        p.maxSeconds = float.Parse(t[1], System.Globalization.CultureInfo.InvariantCulture);
        p.unlockWas = SaveSystem.UnlockAllDebug;
        if (!p.unlockWas) PlayerPrefs.SetInt("Debug.UnlockAllLevels", 1);   // not the setter: it would also touch the equipped skin
        p.sceneAt = Time.realtimeSinceStartup;
        bool force = t.Length > 2 && t[2] == "1";
        SceneManager.sceneLoaded += (s, m) =>
        {
            if (p == null) return;
            p.sceneAt = Time.realtimeSinceStartup;
            var g = FindFirstObjectByType<DynamicPathGenerator>();
            if (force && g != null)
            {
                g.oneSideEndlessEvery = new Vector2Int(12, 12);
                g.slowMoEndlessEvery = new Vector2Int(14, 14);
                g.logOneSide = true; g.logSlowMo = true;
                p.Log("forced timers: one-side +12, slow motion +14");
            }
        };
        p.Log("armed: endless level " + p.level + ", " + p.maxSeconds + " s");
    }

    void Log(string s) { Debug.Log("[GapProbe] " + s); report.Append(s).Append('\n'); }

    void Update()
    {
        float now = Time.realtimeSinceStartup;
        string scene = SceneManager.GetActiveScene().name;
        if (!launched && scene == GameLaunchRequest.MenuScene && now - sceneAt > 2.5f)
        {
            var menu = FindFirstObjectByType<JourneyMenuController>();
            if (menu == null) return;
            launched = true;
            object node = null;
            var nf = typeof(JourneyMenuController).GetField("nodes", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                     ?? typeof(MainMenuController).GetField("nodes", BindingFlags.Instance | BindingFlags.NonPublic);
            if (nf != null && nf.GetValue(menu) is System.Array arr && level - 1 < arr.Length) node = arr.GetValue(level - 1);
            MethodInfo go = null;
            foreach (var m in typeof(JourneyMenuController).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic))
                if (m.Name == "Go" && m.GetParameters().Length == 3) go = m;
            if (go == null) { Log("no Go(level, endless, node)"); Finish(); return; }
            Log("menu -> ENDLESS level " + level);
            go.Invoke(menu, new object[] { level, true, node });
            return;
        }
        if (!GameLaunchRequest.IsGameScene(scene)) return;
        if (gen == null) gen = FindFirstObjectByType<DynamicPathGenerator>();
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        if (gen == null || runner == null) return;
        if (runner.GetComponent<AutoPlayer>() == null) { var bot = runner.gameObject.AddComponent<AutoPlayer>(); bot.report = false; Log("bot on, endlessLevel " + gen.endlessLevel + " scene " + scene); }

        if (gen.PlayerSerial != lastSerial)
        {
            lastSerial = gen.PlayerSerial;
            if (lastSerial % 10 == 0) Log("t " + (now - sceneAt).ToString("F0") + " s: on serial " + lastSerial + " (" + gen.DebugLegInfo(gen.PlayerSegmentIndex) + ")");
        }
        if (now >= nextCheck)
        {
            nextCheck = now + 0.2f;
            var sb = new StringBuilder();
            if (gen.DebugCheckTrack(sb, seen) > 0) { string s = sb.ToString().TrimEnd(); Debug.LogWarning(s); report.Append(s).Append('\n'); }
        }
        if (runner.IsGameOver && !wasOver)
        {
            deaths++;
            int i = gen.PlayerSegmentIndex;
            Log("DEATH " + deaths + " cause '" + runner.LastDeathCause + "' at " + runner.transform.position.ToString("F2") + " serial " + gen.PlayerSerial
                + "\n   on   " + gen.DebugLegInfo(i) + "\n   next " + gen.DebugLegInfo(i + 1) + "\n   then " + gen.DebugLegInfo(i + 2));
            if (endAt < 0f) endAt = now + 1.5f;
        }
        wasOver = runner.IsGameOver;
        if ((endAt > 0f && now >= endAt) || now - sceneAt > maxSeconds) Finish();
    }

    void Finish()
    {
        if (!unlockWas) PlayerPrefs.SetInt("Debug.UnlockAllLevels", 0);
        PlayerPrefs.Save();
        Log("end: deaths " + deaths + ", problems " + seen.Count);
        System.IO.Directory.CreateDirectory(OutDir);
        System.IO.File.WriteAllText(OutDir + "/result.txt", report.ToString());
        System.IO.File.WriteAllText(OutDir + "/done.txt", "done");
        Destroy(gameObject);
        EditorApplication.isPlaying = false;
    }
}
#endif
