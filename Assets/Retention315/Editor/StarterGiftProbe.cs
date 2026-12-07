using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Test tool for StarterGift315 (Tools > Retention 315 > Gift Probe). Opens the 3.15 game scene, plays, switches to a
/// throw-away save (gift_probe.json: level 2 open, gift not given), ends the run, plays the level card (DebugShow 2) and the
/// gift card after it, screenshots the timeline, presses EQUIP, restarts and checks the runner wears Fuzzo; then the real save
/// is back and play stops. Output: OutDir/*.png + probe.txt. Editor only.
/// </summary>
public static class StarterGiftProbe
{
    const string ScenePath = "Assets/MainScene prop camera 3.15.unity";
    const string Flag = "StarterGiftProbe.Pending";
    public static string OutDir = "C:/Users/Harshil/AppData/Local/Temp/claude/s/554310723027/scratchpad/gift";
    static double t0;
    static int step;
    static StringWriter log;
    static bool equip = true;

    [MenuItem("Tools/Retention 315/Gift Probe (EQUIP)")] public static void RunEquip() => Run(true);
    [MenuItem("Tools/Retention 315/Gift Probe (LATER)")] public static void RunLater() => Run(false);

    public static void Run(bool pressEquip)
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[GiftProbe] stop play first"); return; }
        var active = EditorSceneManager.GetActiveScene();
        if (active.path != ScenePath)
        {
            if (active.isDirty) { Debug.LogError("[GiftProbe] the open scene has unsaved changes - not switching"); return; }
            EditorSceneManager.OpenScene(ScenePath);
        }
        Directory.CreateDirectory(OutDir);
        foreach (var f in Directory.GetFiles(OutDir)) File.Delete(f);
        SessionState.SetBool(Flag, true);
        SessionState.SetBool(Flag + ".equip", pressEquip);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Hook()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false))
            {
                SessionState.SetBool(Flag, false);
                equip = SessionState.GetBool(Flag + ".equip", true);
                step = 0;
                t0 = EditorApplication.timeSinceStartup;
                log = new StringWriter();
                EditorApplication.update += Tick;
            }
        };
    }

    static void Log(string s) { log.WriteLine($"{EditorApplication.timeSinceStartup - t0:0.00}  {s}"); Debug.Log("[GiftProbe] " + s); }
    static void Shot(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, name + ".png"));

    static double at;
    static void Tick()
    {
        if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
        double now = EditorApplication.timeSinceStartup - t0;
        var runner = Object.FindFirstObjectByType<CubeRailRunner>();
        var gift = Object.FindFirstObjectByType<StarterGift315>();
        var level = Object.FindFirstObjectByType<LevelUnlockedUI>();
        try
        {
            switch (step)
            {
                case 0:
                    if (now < 4.0) return;
                    Log($"tutorialCompleted={TutorialManager.Completed} runner={(runner != null)} gift={(gift != null)} levelUI={(level != null)} running={(runner != null && runner.IsRunning)}");
                    SaveSystem.UseFile("gift_probe.json");
                    SaveSystem.ResetAll();
                    SaveSystem.Data.highestCheckpointUnlocked = 2;
                    SaveSystem.Data.starterGift = 0;
                    SaveSystem.MarkDirty();
                    Log($"test save: real highest {SaveSystem.RealHighestCheckpoint}, owns fuzzo {SaveSystem.ReallyOwns(StarterGift315.GiftSkin)}, equipped {SaveSystem.EquippedSkin}");
                    typeof(CubeRailRunner).GetMethod("GameOver", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(runner, new object[] { null });
                    step = 1; at = now; return;
                case 1:
                    if (now - at < 1.2) return;
                    level.DebugShow(2);
                    Log($"level card started; gift pending={StarterGift315.Pending} blocks={StarterGift315.BlocksRestart} owns={SaveSystem.ReallyOwns(StarterGift315.GiftSkin)}");
                    step = 2; at = now; return;
                case 2:
                    if (now - at < 1.6) return;
                    Shot("a_levelcard"); step = 3; return;
                case 3:
                    if (!gift.Showing) { if (now - at > 9) { Log("gift never showed"); step = 20; } return; }
                    Log($"gift card started {now - at:0.00}s after the level card");
                    at = now; step = 4; return;
                case 4: if (now - at < 0.12) return; Shot("b_dim_ribbon"); step = 5; return;
                case 5: if (now - at < 0.5) return; Shot("c_box_wiggle"); step = 6; return;
                case 6: if (now - at < 0.82) return; Shot("d_burst"); step = 7; return;
                case 7: if (now - at < 1.25) return; Shot("e_reveal"); step = 8; return;
                case 8: if (now - at < 2.3) return; Shot("f_buttons"); step = 9; return;
                case 9:
                    if (now - at < 3.4) return;
                    Shot("g_idle");
                    Log($"restart blocked while up: {StarterGift315.BlocksRestart}");
                    gift.DebugChoose(equip);
                    Log(equip ? "EQUIP pressed" : "LATER pressed");
                    step = 10; at = now; return;
                case 10: if (now - at < 0.3) return; Shot("h_after_choice"); step = 11; return;
                case 11:
                    if (gift.Showing) return;
                    var applier = Object.FindFirstObjectByType<SkinApplier>();
                    Log($"card closed {now - at:0.00}s after the choice; equipped={SaveSystem.EquippedSkin} applier skin={(applier != null && applier.Skin != null ? applier.Skin.id : "-")} starterGift={SaveSystem.Data.starterGift}");
                    step = 12; at = now; return;
                case 12:
                    if (now - at < 0.6) return;
                    Log($"blocks after close: {StarterGift315.BlocksRestart}");
                    runner.Restart();
                    step = 13; at = now; return;
                case 13:
                    if (now - at < 2.5) return;
                    Shot("i_next_run");
                    var ch = runner.GetComponentInChildren<SoulCharacter>(true);
                    Log($"next run: character on runner = {(ch != null ? ch.name + (ch.gameObject.activeInHierarchy ? " (active)" : " (inactive)") : "none")}, running={runner.IsRunning}");
                    step = 20; at = now; return;
                case 20:
                    if (now - at < 0.5) return;
                    SaveSystem.UseFile(null);
                    Log($"real save back: highest {SaveSystem.RealHighestCheckpoint}, equipped {SaveSystem.EquippedSkin}");
                    File.WriteAllText(Path.Combine(OutDir, "probe.txt"), log.ToString());
                    EditorApplication.update -= Tick;
                    EditorApplication.isPlaying = false;
                    return;
            }
        }
        catch (System.Exception e)
        {
            Log("EXCEPTION " + e);
            File.WriteAllText(Path.Combine(OutDir, "probe.txt"), log.ToString());
            EditorApplication.update -= Tick;
            SaveSystem.UseFile(null);
            EditorApplication.isPlaying = false;
        }
    }
}
