#if UNITY_EDITOR
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor-only probe (2026-12-07) for the menu -> level launch ("stuck on the level's picture for a second" on iPhone):
/// LaunchHitchProbe.MenuToLevel(level) taps level N on the journey map (JourneyMenuController.DebugGo) and records every
/// frame from the tap until `afterGameSeconds` after the game scene loaded: unscaled dt, main-thread PlayerLoop ms, GC
/// allocations, the active scene and any marker the game posts (Mark). Profiler recording is on for the same span, so the
/// long frames can be opened in the Profiler (their profiler frame index is in the report). Report:
/// Temp/LaunchProbe/report.txt (+ frames.csv). Also LaunchHitchProbe.Watch(seconds) for a span with no tap (tutorial).
/// </summary>
public class LaunchHitchProbe : MonoBehaviour
{
    public static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/LaunchProbe"));
    static LaunchHitchProbe live;

    float afterGameSeconds = 4f, watchSeconds = -1f, t0, gameAt = -1f;
    int startFrame, profStart;
    ProfilerRecorder loop, gcRec;
    readonly StringBuilder csv = new StringBuilder("frame,profFrame,t,dt_ms,loop_ms,gc_kb,scene,mark\n");
    string pendingMark = "";
    float worst; int worstFrame;

    public static void MenuToLevel(int level, float afterGame = 4f)
    {
        var menu = FindFirstObjectByType<JourneyMenuController>();
        if (menu == null) { Debug.LogError("[LaunchHitchProbe] no JourneyMenuController"); return; }
        Begin(afterGame, -1f);
        menu.DebugGo(level);
    }

    public static void Watch(float seconds) => Begin(0f, seconds);

    public static void Mark(string m) { if (live != null) live.pendingMark += (live.pendingMark.Length > 0 ? "|" : "") + m; }

    static void Begin(float afterGame, float watch)
    {
        if (live != null) Destroy(live.gameObject);
        Directory.CreateDirectory(Dir);
        File.Delete(Path.Combine(Dir, "report.txt"));
        var go = new GameObject("LaunchHitchProbe");
        DontDestroyOnLoad(go);
        live = go.AddComponent<LaunchHitchProbe>();
        live.afterGameSeconds = afterGame;
        live.watchSeconds = watch;
        try   // keep the whole span in the Profiler's buffer (default 300 frames)
        {
            var t = System.Type.GetType("UnityEditor.Profiling.ProfilerUserSettings, UnityEditor");
            var p = t?.GetProperty("frameCount", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (p != null && (int)p.GetValue(null) < 2000) p.SetValue(null, 2000);
        }
        catch (System.Exception e) { Debug.LogWarning("[LaunchHitchProbe] profiler frame count: " + e.Message); }
        UnityEditorInternal.ProfilerDriver.ClearAllFrames();
        UnityEngine.Profiling.Profiler.enabled = true;
        UnityEditorInternal.ProfilerDriver.enabled = true;
    }

    void OnEnable()
    {
        loop = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop");
        gcRec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        SceneManager.sceneLoaded += OnLoaded;
        t0 = Time.realtimeSinceStartup;
        startFrame = Time.frameCount;
        profStart = UnityEditorInternal.ProfilerDriver.lastFrameIndex;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        loop.Dispose(); gcRec.Dispose();
        if (live == this) live = null;
    }

    void OnLoaded(Scene s, LoadSceneMode m)
    {
        if (GameLaunchRequest.IsGameScene(s.name) || s.name == GameLaunchRequest.BranchTestScene) gameAt = Time.realtimeSinceStartup;
        Mark("loaded:" + s.name);
    }

    void Update()
    {
        float now = Time.realtimeSinceStartup;
        float dt = Time.unscaledDeltaTime * 1000f;
        double loopMs = loop.Valid ? loop.LastValue * 1e-6 : -1;
        long gcKb = gcRec.Valid ? gcRec.LastValue / 1024 : -1;
        int pf = UnityEditorInternal.ProfilerDriver.lastFrameIndex;
        csv.Append(Time.frameCount - startFrame).Append(',').Append(pf).Append(',').Append((now - t0).ToString("0.000")).Append(',')
           .Append(dt.ToString("0.0")).Append(',').Append(loopMs.ToString("0.0")).Append(',').Append(gcKb).Append(',')
           .Append(SceneManager.GetActiveScene().name).Append(',').Append(pendingMark).Append('\n');
        pendingMark = "";
        if (dt > worst && Time.frameCount - startFrame > 1) { worst = dt; worstFrame = pf; }
        bool done = watchSeconds > 0f ? now - t0 >= watchSeconds : gameAt > 0f && now - gameAt >= afterGameSeconds;
        if (done || now - t0 > 30f) Finish();
    }

    void Finish()
    {
        UnityEditorInternal.ProfilerDriver.enabled = false;
        File.WriteAllText(Path.Combine(Dir, "frames.csv"), csv.ToString());
        File.WriteAllText(Path.Combine(Dir, "report.txt"),
            "worst frame " + worst.ToString("0") + " ms at profiler frame " + worstFrame + "\nprofiler frames " +
            UnityEditorInternal.ProfilerDriver.firstFrameIndex + ".." + UnityEditorInternal.ProfilerDriver.lastFrameIndex +
            " (probe began after " + profStart + ")\n");
        Debug.Log("[LaunchHitchProbe] done: worst " + worst.ToString("0") + " ms at profiler frame " + worstFrame);
        Destroy(gameObject);
    }
}
#endif
