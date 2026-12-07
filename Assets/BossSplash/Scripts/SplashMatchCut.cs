using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// A new player's first start: the BOSS GAMES splash opens straight into the game (the tutorial), and this makes that one
/// continuous shot instead of a cut to another picture. The splash's iris opens on the Totem's eye (SplashGate.Focus), so
/// under the splash the game is already framed with its runner right there, as big on screen as the Totem was
/// (SplashGate.FocusHeight). As the iris opens the camera pulls back to the game's own shot.
///
/// Runs on top of whatever the camera rig does: through CameraParentRotator.CameraOverride (after the rig, and after any
/// other override, has written this frame's pose) it narrows the orthographic size and slides the camera across its own
/// view plane, both eased back to nothing. The rig writes its pose fresh every frame, so nothing is left behind, and the
/// rig's own state is never touched. Added by itself when a game scene loads under a splash that opens into the game;
/// removes itself when the pull-back is done. Nothing happens for players who see the menu after the splash.
/// </summary>
[DisallowMultipleComponent]
public class SplashMatchCut : MonoBehaviour
{
    [Tooltip("Seconds the camera takes to pull back from the close-up to the game's own shot, from when the iris starts to open.")]
    [Range(0.4f, 4f)] public float pullSeconds = 1.6f;
    [Tooltip("The close-up holds this long once the iris starts to open, before the pull-back begins.")]
    [Range(0f, 0.6f)] public float holdSeconds = 0.15f;
    [Tooltip("The runner's height on screen in the close-up, as a share of the Totem's in the finished logo (1 = the same size). The iris itself zooms the logo 1.45x into the eye as it opens, so 1.45 carries that zoom on into the game.")]
    [Range(0.3f, 3f)] public float sizeMatch = 1.45f;
    [Tooltip("Limits on the close-up, as a share of the game's own orthographic size (smaller = closer).")]
    [Range(0.05f, 1f)] public float minZoom = 0.12f;
    [Range(0.05f, 1f)] public float maxZoom = 0.8f;
    [Tooltip("Used when the sizes cannot be measured.")]
    [Range(0.05f, 1f)] public float fallbackZoom = 0.3f;

    /// <summary>Test hook: freezes the shot at this share of the pull-back (0 = the close-up, 1 = the game's shot). -1 = off.</summary>
    [System.NonSerialized] public float DebugFreezeAt = -1f;
    /// <summary>The close-up's orthographic share (for tuning logs).</summary>
    public float StartZoom => zoom0;

    CameraParentRotator rig;
    CubeRailRunner runner;
    Renderer[] runnerRends;
    float revealAt = -1f;
    float zoom0 = -1f;
    bool finished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !SplashGate.Holding || !SplashGate.IntoGame) return;
        var rig = FindFirstObjectByType<CameraParentRotator>();
        var runner = FindFirstObjectByType<CubeRailRunner>();
        if (rig == null || runner == null || rig.GetComponent<SplashMatchCut>() != null) return;
        var cut = rig.gameObject.AddComponent<SplashMatchCut>();
        cut.rig = rig;
        cut.runner = runner;
    }

    void OnEnable()
    {
        if (rig == null) rig = GetComponent<CameraParentRotator>();
        if (rig != null) rig.CameraOverride += OnCameraOverride;
    }

    void OnDisable()
    {
        if (rig != null) rig.CameraOverride -= OnCameraOverride;
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        if (rig != null) rig.CameraOverride -= OnCameraOverride;
        Destroy(this);
    }

    // After the rig (and any other override) wrote this frame's pose: narrow and slide it.
    void OnCameraOverride(CameraParentRotator r)
    {
        if (finished) return;
        if (!SplashGate.HasFocus && !SplashGate.Holding && revealAt < 0f) { Finish(); return; }   // no splash focus to match
        if (!SplashGate.HasFocus) return;
        if (runner == null) runner = FindFirstObjectByType<CubeRailRunner>();
        Camera cam = r.boomCamera;
        if (cam == null || runner == null || !cam.orthographic) { Finish(); return; }

        float now = Time.unscaledTime;
        if (revealAt < 0f && !SplashGate.Holding) revealAt = now;

        // 1 = the full close-up, 0 = the game's own shot
        float w = 1f;
        if (revealAt >= 0f)
        {
            float k = Mathf.Clamp01((now - revealAt - holdSeconds) / Mathf.Max(0.05f, pullSeconds));
            if (DebugFreezeAt >= 0f) k = Mathf.Clamp01(DebugFreezeAt);
            if (k >= 1f) { Finish(); return; }
            w = 1f - k * k * k * (k * (k * 6f - 15f) + 10f);   // smootherstep
        }
        else if (DebugFreezeAt >= 0f) w = 1f - Mathf.Clamp01(DebugFreezeAt);

        Transform ct = cam.transform;
        float ortho = cam.orthographicSize;
        float aspect = Mathf.Max(0.1f, cam.aspect);
        Bounds b = RunnerBounds(out bool haveBounds);
        Vector3 aimAt = haveBounds ? b.center : runner.transform.position;

        // The close-up's size: measured while the splash still covers the screen, kept from the iris on.
        if (zoom0 < 0f || revealAt < 0f)
        {
            float span = haveBounds ? BossSplash.ScreenHeightOf(runner.transform, ref runnerRends, cam) : 0f;
            float fh = SplashGate.FocusHeight;
            float z0 = span > 0.001f && fh > 0.001f ? span / (fh * sizeMatch) : fallbackZoom;
            zoom0 = Mathf.Clamp(z0, minZoom, Mathf.Max(minZoom, maxZoom));
        }

        // Even-feeling zoom (log space); the runner glides from the eye's spot on screen to wherever the game has it.
        float f = Mathf.Pow(zoom0, w);
        Vector3 d = aimAt - ct.position;
        float x = Vector3.Dot(d, ct.right), y = Vector3.Dot(d, ct.up);
        Vector2 live = new Vector2(0.5f + x / (2f * ortho * aspect), 0.5f + y / (2f * ortho));
        Vector2 want = Vector2.Lerp(live, SplashGate.Focus, w);
        float o2 = ortho * f;
        float x2 = (want.x - 0.5f) * 2f * o2 * aspect, y2 = (want.y - 0.5f) * 2f * o2;
        ct.position += ct.right * (x - x2) + ct.up * (y - y2);
        cam.orthographicSize = o2;
    }

    Bounds RunnerBounds(out bool any)
    {
        any = false;
        Bounds b = default;
        if (runnerRends == null) runnerRends = runner.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in runnerRends)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }
}
