using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Release player builds only (the shipped iOS build - not the editor, not a Development Build): Debug.Log and
/// Debug.LogWarning are dropped before Unity builds their message or stack trace. Errors, asserts and exceptions still go
/// through, because Analytics (TelemetrySession.OnLog) reports them as client_error events.
/// The scene debug switches that log on gameplay frames (LookTransitionDirector.logTimeline at every door,
/// DynamicPathGenerator.logForks at every fork - both on in the 3.15 scene) are switched off as each scene loads, so their
/// strings are not even built. The editor and Development Builds keep every log, so probes and tests work as before.
/// </summary>
public static class BuildLogGate
{
    /// <summary>True in a release player: logs off.</summary>
    public static bool Quiet => !Application.isEditor && !Debug.isDebugBuild;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        if (!Quiet) return;
        Debug.unityLogger.filterLogType = LogType.Assert;   // Error, Assert and Exception pass; Warning and Log are dropped
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (LookTransitionDirector d in Object.FindObjectsByType<LookTransitionDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            d.logTimeline = false;
        foreach (DynamicPathGenerator g in Object.FindObjectsByType<DynamicPathGenerator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            g.logForks = false;
    }
}
