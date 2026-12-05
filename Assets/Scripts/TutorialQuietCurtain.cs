using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The 3.15 tutorial's quiet opening (2026-12-04). For the first moment only the world is on screen: no HUD, no hints,
/// and no tap is taken, so the player first takes in the space (the runner is already rolling along the starter bridge).
/// Then the UI slowly rises into place, fading up from a little below; the tutorial's hint layer comes a moment after the
/// rest. The clock starts once the splash, if any, has begun to open, and stands still while the game is paused.
///
/// Timing (Tut313Buddy: quietStartSeconds, uiRiseSeconds, uiRiseUnits, uiHintsAfterSeconds): an HUD-free beat of about a
/// second and a bit, then a calm ~0.8 s ease-out rise - longer than an ordinary UI entrance (0.2-0.5 s), as an opening
/// reveal, and short enough that the first prompt still comes within ~2.5 s.
///
/// How: every screen-space canvas of the game scene under the modal layer (sorting order below 300 - the pause screen,
/// ready card, difficulty pickers, splash and debug overlays are left alone) is faded through a CanvasGroup, its raycasts
/// are off, and its direct children are lowered and lifted back. The values the canvases' own scripts set are put back at
/// the very start of every frame (TutorialQuietCurtainRestore) and only the drawn frame carries the curtain (LateUpdate,
/// last of all), so their own fades and layouts carry on underneath untouched. Groups it had to add are removed at the
/// end; nothing stays behind.
/// </summary>
[DefaultExecutionOrder(32000)]   // after every other LateUpdate: the frame that is drawn carries the curtain
public class TutorialQuietCurtain : MonoBehaviour
{
    /// <summary>Canvases at or above this sorting order are modal layers and never hidden: the pause screen (300), the
    /// ready card and difficulty pickers (330 / 400), debug overlays, the splash (32000).</summary>
    public const int ModalLayer = 300;
    /// <summary>Canvases from this order up (the tutorial's hints 200, its captions 210) rise a moment after the HUD.</summary>
    public const int HintLayer = 200;

    static TutorialQuietCurtain active;

    /// <summary>True during the quiet moment and the UI's rise: no tap is taken (TutorialManager, PauseController).</summary>
    public static bool Blocking => active != null && active.blocking;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { active = null; }

    sealed class Entry
    {
        public Canvas canvas;
        public CanvasGroup group;
        public bool added;      // the group is ours: removed at the end
        public bool raycasts;   // what the canvas wants for blocksRaycasts once the curtain is off
        public bool forced;     // blocksRaycasts is held off by the curtain
        public bool rises = true;
        public float delay;
        public float alpha;     // the canvas's own alpha, put back every frame
        public bool applied;
        public readonly List<RectTransform> kids = new List<RectTransform>();
        public readonly List<Vector2> pos = new List<Vector2>();
    }

    readonly List<Entry> entries = new List<Entry>();
    readonly Dictionary<Canvas, Entry> byCanvas = new Dictionary<Canvas, Entry>();
    Scene scene;
    float quiet, rise, units, hintDelay, t, nextScan;
    bool blocking = true, finished;

    /// <summary>Starts the quiet opening for this scene's canvases: quietSeconds of world only (counted once the splash, if
    /// any, opens), then the UI rises riseUnits into place over riseSeconds, the hint layers hintDelay later. Taps are not
    /// taken until the rise is done.</summary>
    public static void Begin(Scene scene, float quietSeconds, float riseSeconds, float riseUnits, float hintDelay)
    {
        if (active != null) return;
        var go = new GameObject("TutorialQuietCurtain");
        if (scene.IsValid() && scene.isLoaded && go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
        var c = go.AddComponent<TutorialQuietCurtain>();
        c.scene = go.scene;
        c.quiet = Mathf.Max(0f, quietSeconds);
        c.rise = Mathf.Max(0.05f, riseSeconds);
        c.units = Mathf.Max(0f, riseUnits);
        c.hintDelay = Mathf.Max(0f, hintDelay);
        go.AddComponent<TutorialQuietCurtainRestore>().curtain = c;
        active = c;
        Debug.Log("[Tut315] quiet opening: " + c.quiet.ToString("0.0") + " s world only, then the UI rises over "
                  + c.rise.ToString("0.0") + " s (no taps until then)");
    }

    void LateUpdate()
    {
        if (finished) return;
        if (!TutorialManager.Running) { Finish(); return; }   // no tutorial after all: nothing to keep quiet for
        bool paused = TimeScaleMixer.Get(TimeScaleMixer.Source.Pause) <= 0.0001f;
        if (!SplashGate.Holding && !paused) t += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        blocking = t < quiet + rise;
        if (t >= quiet + rise + hintDelay) { Finish(); return; }

        if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 0.2f; Scan(); }
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Entry e = entries[i];
            if (e.canvas == null || e.group == null) { byCanvas.Remove(e.canvas); entries.RemoveAt(i); continue; }
            Apply(e);
        }
    }

    void Apply(Entry e)
    {
        float k = Mathf.Clamp01((t - quiet - e.delay) / rise);
        float a = k * k * (3f - 2f * k);   // a soft fade in...
        float p = TutorialEase.OutCubic(k);   // ...as it eases up into place

        e.alpha = e.group.alpha;
        e.group.alpha = e.alpha * a;
        if (blocking)
        {
            if (e.group.blocksRaycasts) e.raycasts = true;   // its own script turned them on this frame
            e.group.blocksRaycasts = false;
            e.forced = true;
        }
        else if (e.forced) { e.group.blocksRaycasts = e.raycasts; e.forced = false; }

        float dy = -units * (1f - p);
        for (int i = 0; i < e.kids.Count; i++)
        {
            RectTransform kid = e.kids[i];
            if (kid == null) continue;
            Vector2 v = kid.anchoredPosition;
            e.pos[i] = v;
            kid.anchoredPosition = new Vector2(v.x, v.y + dy);
        }
        e.applied = true;
    }

    /// <summary>Puts back the values the canvases' own scripts set (earliest Update, before any of them runs).</summary>
    public void Restore()
    {
        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (!e.applied) continue;
            e.applied = false;
            if (e.group != null) e.group.alpha = e.alpha;
            for (int j = 0; j < e.kids.Count; j++)
                if (e.kids[j] != null) e.kids[j].anchoredPosition = e.pos[j];
        }
    }

    // New canvases (built during the opening, or switched on) join; each canvas's children are listed again.
    void Scan()
    {
        Canvas[] all = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            Canvas c = all[i];
            if (c == null || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
            if (c.gameObject.scene != scene || c.sortingOrder >= ModalLayer) continue;
            if (!byCanvas.TryGetValue(c, out Entry e))
            {
                e = new Entry { canvas = c, group = c.GetComponent<CanvasGroup>() };
                if (e.group == null) { e.group = c.gameObject.AddComponent<CanvasGroup>(); e.added = true; }
                e.raycasts = e.group.blocksRaycasts;
                e.delay = c.sortingOrder >= HintLayer ? hintDelay : 0f;
                e.rises = c.GetComponent<LayoutGroup>() == null;   // a laid-out root places its children itself
                byCanvas[c] = e;
                entries.Add(e);
            }
            e.kids.Clear();
            e.pos.Clear();
            if (!e.rises || units <= 0f) continue;
            Transform tr = c.transform;
            for (int j = 0; j < tr.childCount; j++)
            {
                if (!(tr.GetChild(j) is RectTransform rt)) continue;
                e.kids.Add(rt);
                e.pos.Add(rt.anchoredPosition);
            }
        }
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        blocking = false;
        Release();
        if (active == this) active = null;
        Destroy(gameObject);
    }

    // Everything back as the canvases' own scripts have it; the groups the curtain added go.
    void Release()
    {
        Restore();
        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (e.group == null) continue;
            if (e.forced) e.group.blocksRaycasts = e.raycasts;
            if (e.added) Destroy(e.group);
        }
        entries.Clear();
        byCanvas.Clear();
    }

    void OnDestroy()
    {
        if (!finished) { finished = true; blocking = false; Release(); }
        if (active == this) active = null;
    }
}
