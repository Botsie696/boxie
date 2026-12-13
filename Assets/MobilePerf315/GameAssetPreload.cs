using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Journey menu -> level without the "loading" pause (2026-12-06, iPhone: "it gets stuck on the screen for like a second").
///
/// Why: tapping a level started LoadSceneAsync(game scene) only then. On a phone most of that load is reading and
/// uploading the scene's assets - every level's textures, meshes, materials, shaders and sounds live in the one game
/// scene - so the iris opened and then sat on the level's picture until they were in.
///
/// Now: a moment after the menu is up, the same assets are loaded in the background (Resources.LoadAsync of the list
/// GameAssetPreloadBuilder writes at build time), at Low loading priority so the menu keeps its frame rate. When PLAY is
/// tapped the scene load finds them already in memory, so only the scene's own objects are left to load. If the tap
/// comes before the background load is done, the priority goes up (Hurry) and the load simply finishes sooner than a
/// cold one would. Nothing about the level changes - same assets, same quality.
///
/// Memory: while the menu is up it holds what the game scene would load anyway (the peak of every menu -> game switch
/// already has both). The reference is dropped as soon as any other scene is loaded (the scene itself then holds what
/// it uses; going back to the menu unloads the game's assets as before, so material values never carry over), and on a
/// low-memory warning (then no more preloading this launch).
/// No list in the build (Resources/GamePreload/GameScenePreload missing) = does nothing.
/// </summary>
public static class GameAssetPreload
{
    public const string ResourcePath = "GamePreload/GameScenePreload";

    /// <summary>Off = the old behaviour (load on tap).</summary>
    public static bool Enabled = true;
    /// <summary>The editor already has most assets loaded; preloading there only slows other tests. Device builds only.</summary>
    public static bool InEditor = false;
    /// <summary>Unscaled seconds after the menu scene is loaded before the background load starts (the menu's own first
    /// frames, its fade-in and the first frames of its map stay untouched).</summary>
    public static float StartDelay = 0.6f;

    static ResourceRequest request;
    static GameAssetPreloadList held;
    static bool prioritySaved, hurried, lowMemory;
    static ThreadPriority savedPriority;
    static float startedAt;

    /// <summary>The background load is under way.</summary>
    public static bool Running => request != null && !request.isDone;
    /// <summary>The game's assets are in memory (the list was loaded and is held).</summary>
    public static bool Ready => held != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        request = null; held = null;
        prioritySaved = hurried = lowMemory = false;
        savedUploadSlice = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Application.lowMemory -= OnLowMemory;
        Application.lowMemory += OnLowMemory;
    }

    static void OnLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        // Any scene switch: the new scene holds what it uses; let go of the list (assets the next scene does not use are
        // unloaded by the next scene switch, as before).
        held = null;
        request = null;
        hurried = false;
        RestorePriority();
        RestoreUploads();
        if (s.name == GameLaunchRequest.MenuScene)
        {
            var go = new GameObject("GameAssetPreload (starter)");
            SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<GameAssetPreloadStarter>();
        }
    }

    static void OnLowMemory()
    {
        lowMemory = true;   // no more preloading this launch
        held = null;        // the assets go with the next scene switch (no UnloadUnusedAssets here: that is a hitch)
    }

    /// <summary>Starts the background load (once per menu visit). Called by the menu's starter after StartDelay.</summary>
    public static void Begin()
    {
        if (!Enabled || lowMemory || request != null || held != null) return;
        if (Application.isEditor && !InEditor) return;
        if (GameLaunchRequest.Pending || MenuLoader.Busy || CurveLoader.Busy) return;   // a scene load already started: it would queue behind it
        SavePriority();
        Application.backgroundLoadingPriority = ThreadPriority.Low;   // 2 ms of main-thread integration a frame: the menu stays smooth
        startedAt = Time.realtimeSinceStartup;
        request = Resources.LoadAsync<GameAssetPreloadList>(ResourcePath);
        request.completed += OnDone;
    }

    static void OnDone(AsyncOperation op)
    {
        if (op == null || op != request) return;   // a scene switch has let go of it meanwhile
        held = lowMemory ? null : request.asset as GameAssetPreloadList;
        if (!hurried) RestorePriority();
        if (held != null)
            Debug.Log("[GameAssetPreload] " + held.assets.Length + " assets of " + held.scene + " in memory after "
                      + (Time.realtimeSinceStartup - startedAt).ToString("0.00") + " s" + (hurried ? " (hurried)" : ""));
    }

    /// <summary>A scene load is about to start: finish the background load sooner (it is ahead of the scene in the
    /// loading queue). Normal = 10 ms of integration a frame (fine under an animation), High = 50 ms (under a still
    /// picture or black). Restored when the next scene is loaded.</summary>
    public static void Hurry(ThreadPriority priority, bool evenIfIdle = false)
    {
        WidenUploads(priority);
        if (!Running && !evenIfIdle) return;   // nothing ahead in the queue: the scene load keeps the game's usual priority
        SavePriority();
        hurried = true;
        if (Application.backgroundLoadingPriority < priority) Application.backgroundLoadingPriority = priority;
    }

    // 3.16 (2026-12-08, Android level loads): a scene's textures and meshes reach the GPU through the async upload queue,
    // 2 ms a frame (QualitySettings). While a game scene loads under the menu's held picture / the splash, that is the
    // only work there is, so it may take a bigger slice (4 ms under an animation, 8 ms under a still picture). No extra
    // memory (the buffer size is unchanged). Put back when the scene is in. 3.15 builds: untouched.
    static int savedUploadSlice = -1;

    public static void WidenUploads(ThreadPriority priority)
    {
        if (!Scene316.InBuild) return;
        int want = priority >= ThreadPriority.High ? 8 : 4;
        if (savedUploadSlice < 0) savedUploadSlice = QualitySettings.asyncUploadTimeSlice;
        if (QualitySettings.asyncUploadTimeSlice < want) QualitySettings.asyncUploadTimeSlice = want;
    }

    static void RestoreUploads()
    {
        if (savedUploadSlice < 0) return;
        QualitySettings.asyncUploadTimeSlice = savedUploadSlice;
        savedUploadSlice = -1;
    }

    static void SavePriority()
    {
        if (prioritySaved) return;
        savedPriority = Application.backgroundLoadingPriority;
        prioritySaved = true;
    }

    static void RestorePriority()
    {
        if (!prioritySaved) return;
        Application.backgroundLoadingPriority = savedPriority;
        prioritySaved = false;
    }
}

/// <summary>Journey menu scene: starts GameAssetPreload a moment after the menu is up, then goes away.</summary>
public class GameAssetPreloadStarter : MonoBehaviour
{
    float t;

    void Update()
    {
        t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // the menu's long first frames do not count
        if (t < GameAssetPreload.StartDelay) return;
        GameAssetPreload.Begin();
        Destroy(gameObject);
    }
}
