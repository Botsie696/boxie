using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Development builds only (2026-12-08, "first obstacle in Overgrown, the screen gets stuck a little"): an on-device probe
/// started from adb, never by a player:
///   adb shell am start -n com.botsie.boxicle/com.unity3d.player.UnityPlayerActivity --ei probeLevel 3
/// It launches that level from the journey map (DebugGo), lets the AutoPlayer bot play, and logs "[Probe]" lines:
/// obstacle-leg entries / exits, doors, deaths and every frame over SpikeMs, with the AheadWarmup report. Pair it with
/// GraphicsSettings "Log Shader Compilation" to see which shader variants the phone compiles at that moment.
/// </summary>
public sealed class DeviceProbe316 : MonoBehaviour
{
    public const float SpikeMs = 40f;
    static int level;
    bool launched, wasObstacle, wasOver;
    int portals = -1, obstacleEntries;
    float sceneAt, startAt;
    DynamicPathGenerator gen;
    CubeRailRunner runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!Debug.isDebugBuild || Application.isEditor) return;
        level = 0;
#if UNITY_ANDROID
        try
        {
            using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = act.Call<AndroidJavaObject>("getIntent"))
                level = intent.Call<int>("getIntExtra", "probeLevel", 0);
        }
        catch (System.Exception e) { Debug.Log("[Probe] no intent: " + e.Message); }
#endif
        if (level < 1) return;
        var go = new GameObject("DeviceProbe316");
        DontDestroyOnLoad(go);
        go.AddComponent<DeviceProbe316>();
        Debug.Log("[Probe] armed for level " + level);
    }

    void OnEnable() { SceneManager.sceneLoaded += Loaded; startAt = Time.realtimeSinceStartup; }
    void OnDisable() { SceneManager.sceneLoaded -= Loaded; }

    void Loaded(Scene s, LoadSceneMode m)
    {
        sceneAt = Time.realtimeSinceStartup;
        gen = null; runner = null; portals = -1;
        Debug.Log("[Probe] scene " + s.name + " at " + (sceneAt - startAt).ToString("F2") + " s");
    }

    void Update()
    {
        float now = Time.realtimeSinceStartup;
        string scene = SceneManager.GetActiveScene().name;
        float dt = Time.unscaledDeltaTime * 1000f;

        if (!launched && scene == GameLaunchRequest.MenuScene && now - sceneAt > 2.5f)
        {
            var menu = FindFirstObjectByType<JourneyMenuController>();
            if (menu != null) { launched = true; Debug.Log("[Probe] DebugGo " + level); menu.DebugGo(level); }
        }
        else if (!launched && GameLaunchRequest.IsGameScene(scene) && now - sceneAt > 3f)
        {
            launched = true;   // the splash went straight into a run (first-run tutorial): start the level ourselves
            Debug.Log("[Probe] loading level " + level + " directly");
            GameLaunchRequest.Set(level);
            SceneManager.LoadScene(GameLaunchRequest.PlayScene);
            return;
        }

        if (!GameLaunchRequest.IsGameScene(scene)) { if (dt > SpikeMs) Debug.Log("[Probe] SPIKE " + dt.ToString("F0") + " ms in " + scene); return; }
        if (gen == null) gen = FindFirstObjectByType<DynamicPathGenerator>();
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        if (gen == null || runner == null) return;
        if (launched && runner.GetComponent<AutoPlayer>() == null) { runner.gameObject.AddComponent<AutoPlayer>(); Debug.Log("[Probe] bot on"); }

        bool ob = gen.PlayerOnObstacleLeg;
        if (ob != wasObstacle)
        {
            if (ob) obstacleEntries++;
            Debug.Log("[Probe] obstacle-" + (ob ? "in" : "out") + " s" + gen.PlayerSerial + " t " + (now - sceneAt).ToString("F2")
                      + (ob ? " | AheadWarmup " + AheadWarmup.Report : ""));
        }
        wasObstacle = ob;
        if (gen.PortalsTaken != portals) { if (portals >= 0) Debug.Log("[Probe] door " + gen.PortalsTaken + " t " + (now - sceneAt).ToString("F2")); portals = gen.PortalsTaken; }
        if (runner.IsGameOver && !wasOver) Debug.Log("[Probe] death s" + gen.PlayerSerial);
        wasOver = runner.IsGameOver;
        if (dt > SpikeMs && now - sceneAt > 1f)
            Debug.Log("[Probe] SPIKE " + dt.ToString("F0") + " ms s" + gen.PlayerSerial + (ob ? " OBSTACLE" : "") + " t " + (now - sceneAt).ToString("F2"));
    }
}
