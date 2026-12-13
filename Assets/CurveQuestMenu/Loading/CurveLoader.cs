using System.Collections;
using CurveLevel.Quest;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The side quests' loading screen (2026-12-12, user: "it takes time on iOS to start the curved scene ... a small loading
/// screen, only for the curve quests: the Totem going round red legs in a [] shape with its trail, clockwise, 3D, very
/// brief (2 s max), not stuttering, not slow to appear, the level fully loaded before the mode starts").
///
/// What makes a short wait feel shorter (research notes for this screen):
///  - never a blank or frozen frame (Apple HIG, Loading) - it appears the frame of the tap and moves every frame;
///  - motion that MEANS something reads as shorter than a spinner (Applied Sciences 2023 on semantic loading animations):
///    the game's own Totem running the game's own red legs, turning at the corners with the switch tick;
///  - progress plus a graphic beats either alone: the legs light up behind the Totem, the loop IS the progress bar;
///  - an interactive wait feels faster than a passive one: a tap makes the Totem hop and flip;
///  - no fake stalls, and a clear "done" beat that leads into the game: the lap finishes, a flash runs round the loop,
///    a short "go" + haptic, then the quest's own opening fade;
///  - very little text: the quest's name and the mystery friend's "?" (the reason to be here).
///
/// How it stays smooth and instant:
///  - the scene CurveLoading (build list; Tools > Curve Level > Build Loading Scene) is loaded ADDITIVELY under the journey
///    menu two frames after the menu opens - before the game's background preload (0.6 s), so it never queues behind it;
///  - once the menu is calm it draws itself once off screen into its own render texture with the same camera: meshes
///    uploaded, every pipeline it uses built. The tap only switches it on;
///  - while it shows, the menu's cameras and canvases are switched off (the menu is never seen again), the quest scene
///    loads at Normal priority (10 ms of integration a frame) and the animation's step is capped at 1/30 s, so a slow
///    frame slows it a touch instead of making it jump;
///  - the quest scene is switched on only under the quest's own opening colour (CurveQuestHud's fade), so its one long
///    activation frame shows nothing, and the quest's own fade takes over from there.
/// About 1.6-1.9 s from the tap when the load is quick (one lap minimum); a slower load keeps the Totem running and
/// the lap it is on is then finished faster. Not in the build / not preloaded yet = the old black fade (MenuLoader).
/// </summary>
[DisallowMultipleComponent]
public class CurveLoader : MonoBehaviour
{
    public const string SceneName = "CurveLoading";
    /// <summary>Off = the quests open through the old black fade.</summary>
    public static bool Enabled = true;
    /// <summary>The quest's opening fade colour (CurveQuestHud "Fade"): the loader fades to it and the quest fades from it.</summary>
    public static readonly Color OpeningColour = new Color(0.04f, 0.02f, 0.08f, 1f);

    static CurveLoader ready;
    static bool preloading;
    /// <summary>A quest is loading through the loader (from the tap until the quest's first frames).</summary>
    public static bool Busy { get; private set; }
    /// <summary>Tests: the last load's numbers (seconds from the tap).</summary>
    public static string LastReport { get; private set; } = "";

    [Header("Scene (set by the builder)")]
    public GameObject stage;
    public Camera cam;
    public Camera screenCam;
    public Transform ring;
    public Renderer ringRenderer;
    public Renderer sky;
    public Transform totem;
    public Transform totemBody;
    public TrailRenderer trail;
    public TMP_FontAsset titleFont, labelFont;
    [Tooltip("Cubes along one side of the [] loop (corners included).")]
    public int side = 8;

    [Header("Feel")]
    public float lapSeconds = 1.05f;
    public float introSeconds = 0.42f;
    [Tooltip("The Totem lands on the start corner and sets off at this time.")]
    public float landAt = 0.2f;
    [Tooltip("A slow load: once it is in, the lap the Totem is on is finished within about this long.")]
    public float finishMaxSeconds = 0.45f;
    public float beatSeconds = 0.24f;
    public float coverSeconds = 0.12f;
    public float pitch = 63f;
    [Range(0.3f, 0.9f)] public float ringWidthShare = 0.66f;
    [Range(0.2f, 0.7f)] public float ringHeightShare = 0.4f;
    [Tooltip("Ring centre, share of the screen height from the bottom.")]
    [Range(0.3f, 0.8f)] public float ringCentreY = 0.57f;
    public float totemScale = 0.9f;
    [Tooltip("The view sways this many degrees either way (the ring reads as 3D).")]
    public float sway = 3.5f;

    // ------------------------------------------------------------------ run state
    QuestDef quest;
    AsyncOperation op;
    RenderTexture rt;
    MaterialPropertyBlock ringBlock, skyBlock;
    Canvas canvas;
    RawImage view;
    RectTransform tile, titleRt, labelRt;
    Image tileFace, fade;
    TextMeshProUGUI tileMark, title, label;
    CanvasGroup textGroup;
    bool warmed, showing, loaded, finishing, arrived;
    float clock, u, mult = 1f, target, kick, hopT = -1f, spinT = -1f, beatT = -1f;
    int lastCorner;
    float tTap, tLoaded = -1f, tArrived = -1f;
    int Steps => 4 * (side - 1);

    static readonly int IntroId = Shader.PropertyToID("_Intro"), ProgressId = Shader.PropertyToID("_Progress"),
        HeadId = Shader.PropertyToID("_Head"), PulseId = Shader.PropertyToID("_Pulse"), FlashId = Shader.PropertyToID("_Flash"),
        TId = Shader.PropertyToID("_T"), AspectId = Shader.PropertyToID("_Aspect"), GlowPosId = Shader.PropertyToID("_GlowPos"),
        TopId = Shader.PropertyToID("_TopCol"), BottomId = Shader.PropertyToID("_BottomCol"), GlowId = Shader.PropertyToID("_GlowCol");

    // ------------------------------------------------------------------ the [] loop (shared with the builder)
    /// <summary>Cell (x, z) of step i round the loop, clockwise seen from the camera (which looks along +Z): along the
    /// far row left to right, down the right side, along the near row right to left, up the left side.</summary>
    public static Vector2Int Cell(int i, int side)
    {
        int n = side - 1, steps = 4 * n;
        i = ((i % steps) + steps) % steps;
        if (i < n) return new Vector2Int(i, n);
        if (i < 2 * n) return new Vector2Int(n, n - (i - n));
        if (i < 3 * n) return new Vector2Int(n - (i - 2 * n), 0);
        return new Vector2Int(0, i - 3 * n);
    }

    /// <summary>Local position of a cell's centre (the loop is centred on the ring's origin, cubes 1 unit, tops at y 0.5).</summary>
    public static Vector3 CellPos(Vector2Int c, int side) => new Vector3(c.x - (side - 1) * 0.5f, 0f, c.y - (side - 1) * 0.5f);

    // ------------------------------------------------------------------ the rounded [] loop (shared with the builder)
    /// <summary>Corner radius of the loop's centre line (12-12: curved corners like the quest legs).</summary>
    public const float CornerRadius = 1.6f;
    /// <summary>Height of the leg slab (tops at y 0.5): flatter than a cube - "a little more 2D, but 3D".</summary>
    public const float SlabHeight = 0.58f;

    static readonly Vector2[] CornerCentreDir = { new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) };
    static readonly float[] CornerStart = { 180f, 90f, 0f, -90f };
    static readonly Vector2[] StraightDir = { new Vector2(1f, 0f), new Vector2(0f, -1f), new Vector2(-1f, 0f), new Vector2(0f, 1f) };

    /// <summary>A point of the loop's centre line (y 0) and its heading, t01 = 0..1 clockwise seen from the camera
    /// (which looks along +Z): t 0 = the middle of the far-left corner, then the far row left to right, the right side,
    /// the near row right to left, the left side; each quarter ends in the middle of the next corner.</summary>
    public static void LoopEval(float t01, int side, out Vector3 pos, out Vector3 dir)
    {
        float a = (side - 1) * 0.5f, r = Mathf.Min(CornerRadius, a), st = 2f * (a - r), arc = Mathf.PI * r * 0.5f;
        float quarter = arc + st;
        float s = Mathf.Repeat(Mathf.Repeat(t01, 1f) * 4f * quarter + arc * 0.5f, 4f * quarter);
        int q = Mathf.Min(3, Mathf.FloorToInt(s / quarter));
        float local = s - q * quarter;
        Vector2 c = CornerCentreDir[q] * (a - r);
        if (local < arc)
        {
            float th = (CornerStart[q] - local / r * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            pos = new Vector3(c.x + r * Mathf.Cos(th), 0f, c.y + r * Mathf.Sin(th));
            dir = new Vector3(Mathf.Sin(th), 0f, -Mathf.Cos(th));
            return;
        }
        float th1 = (CornerStart[q] - 90f) * Mathf.Deg2Rad;
        Vector2 p0 = c + new Vector2(Mathf.Cos(th1), Mathf.Sin(th1)) * r, d = StraightDir[q];
        Vector2 p = p0 + d * (local - arc);
        pos = new Vector3(p.x, 0f, p.y);
        dir = new Vector3(d.x, 0f, d.y);
    }


    // ------------------------------------------------------------------ preload (journey menu)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { ready = null; preloading = false; Busy = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // the first scene (the editor enters Play without reloading the open scene: no sceneLoaded for it; a second
    // starter in a player is harmless - Preload runs once)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void FirstScene() { if (ready == null && !preloading) OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }

    static void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        ready = null;            // a single load unloads the old loader scene with everything else
        preloading = false;
        if (!Enabled || s.name != GameLaunchRequest.MenuScene || !Application.CanStreamedLevelBeLoaded(SceneName)) return;
        var go = new GameObject("CurveLoader (preload)");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<Starter>();
    }

    sealed class Starter : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return null;
            yield return null;
            Preload();
            Destroy(gameObject);
        }
    }

    static void Preload()
    {
        if (ready != null || preloading || Busy) return;
        if (GameLaunchRequest.Pending || MenuLoader.Busy) return;   // the menu is already leaving
        AsyncOperation a = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
        if (Application.isEditor) Debug.Log("[CurveLoader] preload " + (a != null ? "started" : "could not start"));
        if (a == null) return;
        preloading = true;
        a.completed += _ => preloading = false;
    }

    /// <summary>Opens a quest through the loading screen. False = not available (the caller uses the old fade).</summary>
    public static bool Go(QuestDef d)
    {
        if (!Enabled || Busy || d == null || ready == null || !ready.isActiveAndEnabled) return false;
        if (!Application.CanStreamedLevelBeLoaded(d.scene)) return false;
        return ready.Show(d);
    }

    // ------------------------------------------------------------------ lifecycle
    void Awake()
    {
        ringBlock = new MaterialPropertyBlock();
        skyBlock = new MaterialPropertyBlock();
        if (stage != null) stage.SetActive(false);
        // only the copy loaded under the menu serves (a copy opened on its own in the editor stays idle)
        if (gameObject.scene.name == SceneName && SceneManager.GetActiveScene() != gameObject.scene) ready = this;
    }

    IEnumerator Start()
    {
        // warm once the menu is calm (its fade-in and first map frames untouched); a tap before then warms on show
        float until = Time.realtimeSinceStartup + 1.1f;
        while (Time.realtimeSinceStartup < until && !showing) yield return null;
        if (!showing) Warm();
    }

    void OnDestroy()
    {
        if (ready == this) ready = null;
        if (rt != null) { if (cam != null) cam.targetTexture = null; rt.Release(); Destroy(rt); rt = null; }
    }

    // ------------------------------------------------------------------ set-up
    void EnsureTarget()
    {
        int sw = Mathf.Max(64, Screen.width), sh = Mathf.Max(64, Screen.height);
        float k = Mathf.Min(1f, 1600f / Mathf.Max(sw, sh));
        int w = Mathf.Max(32, Mathf.RoundToInt(sw * k)), h = Mathf.Max(32, Mathf.RoundToInt(sh * k));
        if (rt != null && rt.width == w && rt.height == h) return;
        if (rt != null) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
        rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = "CurveLoaderView", antiAliasing = 4 };
        rt.Create();
        cam.targetTexture = rt;
        if (view != null) view.texture = rt;
    }

    void BuildUI()
    {
        if (canvas != null) return;
        var cgo = new GameObject("LoaderUI", typeof(RectTransform));
        cgo.transform.SetParent(stage.transform, false);
        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31000;   // over every menu canvas; under MenuLoader (32000)
        var scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();   // the full-screen view takes every tap: nothing reaches the menu
        var root = (RectTransform)cgo.transform;

        var vgo = new GameObject("View", typeof(RectTransform));
        vgo.transform.SetParent(root, false);
        view = vgo.AddComponent<RawImage>();
        Stretch(view.rectTransform);
        view.texture = rt;
        view.raycastTarget = true;

        // the mystery friend's "?" in the middle of the loop
        tileFace = ChUI.Pill(root, "Tile", new Color(0.07f, 0.04f, 0.13f, 0.78f), 150f, 38f);
        tile = tileFace.rectTransform;
        tile.sizeDelta = new Vector2(150f, 150f);
        tileFace.raycastTarget = false;
        tileMark = ChUI.Text(tile, "Mark", titleFont, 112f, ChUI.Gold);
        Stretch(tileMark.rectTransform);
        tileMark.rectTransform.offsetMin = new Vector2(0f, 4f);
        tileMark.text = "?";
        tileMark.raycastTarget = false;

        var tg = new GameObject("Texts", typeof(RectTransform));
        tg.transform.SetParent(root, false);
        Stretch((RectTransform)tg.transform);
        textGroup = tg.AddComponent<CanvasGroup>();
        textGroup.blocksRaycasts = false;
        label = ChUI.Text(tg.transform, "Label", labelFont != null ? labelFont : titleFont, 34f, ChUI.Gold);
        label.characterSpacing = 9f;
        label.text = "RESCUE QUEST";
        labelRt = label.rectTransform;
        labelRt.sizeDelta = new Vector2(900f, 60f);
        title = ChUI.Text(tg.transform, "Title", titleFont, 96f, Color.white);
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.outlineWidth = 0.18f;
        title.outlineColor = new Color32(26, 10, 40, 255);
        titleRt = title.rectTransform;
        titleRt.sizeDelta = new Vector2(1000f, 130f);
        label.raycastTarget = title.raycastTarget = false;

        var fgo = new GameObject("Fade", typeof(RectTransform));
        fgo.transform.SetParent(root, false);
        fade = fgo.AddComponent<Image>();
        Stretch(fade.rectTransform);
        fade.color = new Color(OpeningColour.r, OpeningColour.g, OpeningColour.b, 0f);
        fade.raycastTarget = false;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    /// <summary>Frames the loop for this screen: the ring takes ringWidthShare of the width (or ringHeightShare of the
    /// height on a wide screen), its centre at ringCentreY. The sky quad fills the view.</summary>
    void Layout(float swayDeg)
    {
        float aspect = Mathf.Max(0.2f, rt != null ? rt.width / (float)rt.height : Screen.width / (float)Mathf.Max(1, Screen.height));
        float halfW = (side * 0.5f + 0.4f) / ringWidthShare;
        float ringH = side * Mathf.Sin(pitch * Mathf.Deg2Rad) + Mathf.Cos(pitch * Mathf.Deg2Rad) + 0.8f;
        float ortho = Mathf.Max(halfW / aspect, ringH * 0.5f / ringHeightShare);
        cam.orthographic = true;
        cam.orthographicSize = ortho;
        cam.aspect = aspect;
        Quaternion q = Quaternion.Euler(pitch, swayDeg, 0f);
        Vector3 centre = ring.position + Vector3.up * 0.5f;
        cam.transform.SetPositionAndRotation(centre - q * Vector3.forward * 40f - q * Vector3.up * ((ringCentreY - 0.5f) * 2f * ortho), q);
        if (sky != null)
        {
            sky.transform.localPosition = new Vector3(0f, 0f, 90f);
            sky.transform.localRotation = Quaternion.identity;
            sky.transform.localScale = new Vector3(2.2f * ortho * aspect, 2.2f * ortho, 1f);
            Vector3 vp = cam.WorldToViewportPoint(centre);
            // the quad is 1.1x the view: its uv for a viewport point
            skyBlock.SetVector(GlowPosId, new Vector4((vp.x - 0.5f) / 1.1f + 0.5f, (vp.y - 0.5f) / 1.1f + 0.5f, 0f, 0f));
            skyBlock.SetFloat(AspectId, aspect);
        }
    }

    void Tint(QuestDef d)
    {
        // the game's night (Crimson's indigo -> plum), leaning a little toward the quest's own colours
        Color top = new Color(0.07f, 0.05f, 0.16f), bottom = new Color(0.15f, 0.065f, 0.21f);
        Color glow = new Color(0.3f, 0.06f, 0.17f);
        if (d != null)
        {
            top = Color.Lerp(top, d.deep * 0.5f, 0.25f);
            bottom = Color.Lerp(bottom, d.deep * 0.7f, 0.25f);
            glow = Color.Lerp(glow, d.colour * 0.3f, 0.3f);
        }
        skyBlock.SetColor(TopId, top);
        skyBlock.SetColor(BottomId, bottom);
        skyBlock.SetColor(GlowId, glow);
    }

    void ResetPose()
    {
        clock = 0f; u = 0f; mult = 1f; kick = 0f; hopT = spinT = beatT = -1f; lastCorner = 0;
        loaded = finishing = arrived = false;
        tLoaded = tArrived = -1f;
        ringBlock.SetFloat(IntroId, 0f);
        ringBlock.SetFloat(ProgressId, 0f);
        ringBlock.SetFloat(HeadId, 0f);
        ringBlock.SetFloat(PulseId, -1f);
        ringBlock.SetFloat(FlashId, 0f);
        ringRenderer.SetPropertyBlock(ringBlock);
    }

    static void TotemGlobals()
    {
        // the Totem shader's contact band reads the main game's depth-cue globals (stale here): off, lit side right
        Shader.SetGlobalVector("_DCRunnerP", Vector4.zero);
        Shader.SetGlobalVector("_DCPlayer", new Vector4(1f, 0f, 0f, 0f));
    }

    /// <summary>Draws the loader once off screen (same camera, same target): its meshes reach the GPU and every pipeline
    /// it uses is built while the menu is idle, so the first shown frame has nothing left to prepare.</summary>
    void Warm()
    {
        if (warmed || stage == null || cam == null) return;
        warmed = true;
        float t0 = Time.realtimeSinceStartup;
        bool fog = RenderSettings.fog;
        stage.SetActive(true);
        BuildUI();
        EnsureTarget();
        Tint(null);
        Layout(0f);
        TotemGlobals();
        ResetPose();
        clock = 1f;   // past the landing: the Totem stands on the loop (in view) for the warm draw
        ringBlock.SetFloat(IntroId, 1f);
        ringBlock.SetFloat(ProgressId, 0.5f);
        ringBlock.SetFloat(PulseId, 0.3f);
        ringRenderer.SetPropertyBlock(ringBlock);
        sky.SetPropertyBlock(skyBlock);
        PlaceTotem(3.5f, 0f);
        trail.Clear();
        trail.AddPosition(totem.position - Vector3.right * 1.5f);
        trail.AddPosition(totem.position - Vector3.right * 0.7f);
        trail.AddPosition(totem.position);
        title.text = "WARM";
        Canvas.ForceUpdateCanvases();
        RenderSettings.fog = false;
        screenCam.enabled = false;
        cam.enabled = false;
        cam.Render();
        cam.enabled = true;
        screenCam.enabled = true;
        RenderSettings.fog = fog;
        trail.Clear();
        stage.SetActive(false);
        Debug.Log($"[CurveLoader] warmed off screen ({rt.width}x{rt.height}, {(Time.realtimeSinceStartup - t0) * 1000f:F1} ms)");
    }

    // ------------------------------------------------------------------ show
    bool Show(QuestDef d)
    {
        AsyncOperation a = SceneManager.LoadSceneAsync(d.scene, LoadSceneMode.Single);
        if (a == null) return false;
        a.allowSceneActivation = false;
        op = a;
        quest = d;
        Busy = true;
        showing = true;
        tTap = Time.realtimeSinceStartup;
        // the quest scene loads at Normal priority under the loop (10 ms of integration a frame - smooth); a background
        // preload ahead of it in the queue is hurried the same way
        GameAssetPreload.Hurry(ThreadPriority.Normal, true);
        if (Application.backgroundLoadingPriority > ThreadPriority.Normal) Application.backgroundLoadingPriority = ThreadPriority.Normal;

        if (!warmed) Warm();
        stage.SetActive(true);
        EnsureTarget();
        Tint(d);
        Layout(0f);
        TotemGlobals();
        ResetPose();
        title.text = d.title;
        RefitTitle();
        tileMark.color = ChUI.Gold;
        tile.localScale = Vector3.one;
        textGroup.alpha = 0f;
        fade.color = new Color(OpeningColour.r, OpeningColour.g, OpeningColour.b, 0f);
        trail.Clear();
        trail.emitting = false;
        PlaceTotem(0f, 0f);
        Animate(0f);
        RenderSettings.fog = false;
        StartCoroutine(Run());
        return true;
    }

    void RefitTitle()
    {
        title.fontSize = 96f;
        title.ForceMeshUpdate();
        float max = 920f;
        if (title.preferredWidth > max) title.fontSize = 96f * max / title.preferredWidth;
    }

    IEnumerator Run()
    {
        yield return null;   // the first loader frame is on screen
        HideMenu();
        while (!arrived)
        {
            if (!loaded && op.progress >= 0.9f) { loaded = true; tLoaded = Time.realtimeSinceStartup - tTap; }
            Animate(Mathf.Min(Time.unscaledDeltaTime, 1f / 30f));
            yield return null;
        }
        tArrived = Time.realtimeSinceStartup - tTap;

        // the finish: a flash runs round the loop, the Totem hops and spins, the "?" pops, a "go" + haptic
        beatT = 0f;
        Haptics.LightImpact();
        GameAudio.Play(Sfx.Go, 0.75f);
        spinT = 0f;
        kick = 1.3f;
        float t = 0f;
        while (t < beatSeconds + coverSeconds)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            t += dt;
            beatT = t;
            Animate(dt);
            if (t > beatSeconds)
            {
                float c = Mathf.Clamp01((t - beatSeconds) / coverSeconds);
                fade.color = new Color(OpeningColour.r, OpeningColour.g, OpeningColour.b, c * c * (3f - 2f * c));
            }
            yield return null;
        }
        fade.color = OpeningColour;
        // the scene switches on under the quest's opening colour; a cover outlives this scene until the quest's own fade is up
        Handoff.Begin(op, quest, tTap, tLoaded, tArrived);
        op = null;
    }

    /// <summary>The menu is never seen again: its cameras and canvases stop drawing (the loop gets the whole frame).</summary>
    void HideMenu()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.isLoaded || s == gameObject.scene) continue;
            foreach (GameObject root in s.GetRootGameObjects())
            {
                foreach (Camera c in root.GetComponentsInChildren<Camera>()) c.enabled = false;
                foreach (Canvas c in root.GetComponentsInChildren<Canvas>()) if (c.isRootCanvas) c.enabled = false;
            }
        }
    }

    // ------------------------------------------------------------------ the animation
    void Update()
    {
        if (!showing) return;
        // a tap: the Totem hops and flips (taps during a wait make it feel shorter)
        bool tap = false;
        for (int i = 0; i < Input.touchCount; i++) if (Input.GetTouch(i).phase == TouchPhase.Began) tap = true;
        if (Input.touchCount == 0 && Input.GetMouseButtonDown(0)) tap = true;
        if (tap && hopT < 0f && clock > landAt && beatT < 0f)
        {
            hopT = 0f;
            Haptics.Selection();
            GameAudio.Play(Sfx.Flip, 0.6f);
        }
    }

    void Animate(float dt)
    {
        clock += dt;
        int steps = Steps;
        float speed = steps / Mathf.Max(0.3f, lapSeconds);

        // the legs drop in clockwise; the Totem lands on the start corner, then runs
        float intro = Mathf.Clamp01(clock / Mathf.Max(0.05f, introSeconds));
        if (clock >= landAt && beatT < 0f && !arrived)
        {
            if (!trail.emitting) { trail.Clear(); trail.emitting = true; kick = 1.2f; }
            if (loaded && !finishing)
            {
                finishing = true;
                target = Mathf.Max(steps, Mathf.Ceil((u + 0.001f) / steps) * steps);
                // the first lap runs at its own pace (the shortest showing); a later lap is finished within finishMaxSeconds
                float need = target <= steps ? 1f : (target - u) / speed / Mathf.Max(0.1f, finishMaxSeconds);
                mult = Mathf.Clamp(need, 1f, 2.6f);
            }
            float want = finishing ? mult : 1f;
            float cur = Mathf.MoveTowards(curMult, want, dt * 6f);
            curMult = cur;
            u += speed * cur * dt;
            if (finishing && u >= target) { u = target; arrived = true; }
            int corner = Mathf.FloorToInt(u / (side - 1) + 0.0001f);
            if (corner != lastCorner)
            {
                lastCorner = corner;
                kick = Mathf.Max(kick, 1f);
                if (!arrived) GameAudio.Play(Sfx.Switch, 0.45f, 1.03f, 0.1f);   // every turn of the loop is a right turn
            }
        }
        PlaceTotem(u, dt);

        float pulse = beatT >= 0f ? Mathf.Clamp01(beatT / 0.42f) : -1f;
        float flash = beatT >= 0f ? Mathf.Max(0f, 0.6f - beatT * 2f) : 0f;
        ringBlock.SetFloat(IntroId, intro);
        ringBlock.SetFloat(ProgressId, u / steps);
        ringBlock.SetFloat(HeadId, Mathf.Repeat(u / steps, 1f));
        ringBlock.SetFloat(PulseId, pulse >= 1f ? -1f : pulse);
        ringBlock.SetFloat(FlashId, flash);
        ringRenderer.SetPropertyBlock(ringBlock);

        float swayDeg = Mathf.Sin(clock * 2.1f) * sway;
        Layout(swayDeg);
        skyBlock.SetFloat(TId, Time.realtimeSinceStartup % 1000f);
        sky.SetPropertyBlock(skyBlock);
        PlaceUI();
    }

    float curMult = 1f;

    void PlaceTotem(float steps, float dt)
    {
        // on the rounded loop: heading = the curve's direction (turns smoothly through each corner)
        LoopEval(steps / Steps, side, out Vector3 local, out Vector3 dir);
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        // a glance toward the camera (the eye face shows more of the time)
        yaw += Mathf.Clamp(Mathf.DeltaAngle(yaw, 180f), -55f, 55f);

        float drop = 0f;
        if (clock < landAt) { float e = Mathf.Clamp01(clock / Mathf.Max(0.05f, landAt)); drop = (1f - e) * (1f - e) * 7f; }
        totem.localPosition = local + Vector3.up * 0.5f;
        totem.localRotation = Quaternion.Euler(0f, yaw, 0f);

        // body: squash on landings and turns, a hop + flip on a tap, a hop + spin at the finish
        kick = Mathf.MoveTowards(kick, 0f, dt * 7f);
        float sq = Mathf.Sin(Mathf.Min(1f, kick) * Mathf.PI * 0.5f) * 0.16f * Mathf.Min(1.4f, kick);
        float hop = 0f;
        Quaternion spin = Quaternion.identity;
        if (hopT >= 0f)
        {
            hopT += dt / 0.42f;
            float h = Mathf.Clamp01(hopT);
            hop = 4f * h * (1f - h) * 1.25f;
            spin = Quaternion.Euler(-360f * Mathf.SmoothStep(0f, 1f, h), 0f, 0f);
            if (hopT >= 1f) { hopT = -1f; kick = 1f; }
        }
        if (spinT >= 0f)
        {
            spinT += dt / 0.36f;
            float h = Mathf.Clamp01(spinT);
            hop = Mathf.Max(hop, 4f * h * (1f - h) * 0.8f);
            spin = spin * Quaternion.Euler(0f, 360f * Mathf.SmoothStep(0f, 1f, h), 0f);
            if (spinT >= 1f) { spinT = -1f; kick = 1.1f; }
        }
        float s = totemScale;
        totemBody.localScale = new Vector3(s * (1f + sq), s * (1f - sq), s * (1f + sq));
        totemBody.localRotation = spin;
        totemBody.localPosition = Vector3.up * (s * 0.5f * (1f - sq) + hop + drop);
    }

    void PlaceUI()
    {
        if (canvas == null || cam == null) return;
        var root = (RectTransform)canvas.transform;
        Vector2 size = root.rect.size;
        Vector3 c = cam.WorldToViewportPoint(ring.position + Vector3.up * 0.5f);
        Vector3 near = cam.WorldToViewportPoint(ring.position + new Vector3(0f, -0.5f, -side * 0.5f));
        float bob = Mathf.Sin(clock * 5.2f) * 7f;
        tile.anchoredPosition = new Vector2((c.x - 0.5f) * size.x, (c.y - 0.5f) * size.y + bob);
        // the "?" pops at the finish and turns warmer
        float pop = beatT >= 0f ? 1f + 0.35f * Mathf.Sin(Mathf.Clamp01(beatT / 0.3f) * Mathf.PI) + 0.08f * Mathf.Clamp01(beatT / 0.3f) : 1f;
        float inT = Mathf.Clamp01((clock - 0.1f) / 0.3f);
        tile.localScale = Vector3.one * pop * EaseOutBack(inT);
        float y = (near.y - 0.5f) * size.y - 150f;
        float tIn = Mathf.Clamp01((clock - 0.12f) / 0.32f);
        textGroup.alpha = tIn;
        float rise = (1f - ChUI.EaseOut(tIn)) * -40f;
        float punch = beatT >= 0f ? 1f + 0.08f * Mathf.Sin(Mathf.Clamp01(beatT / 0.25f) * Mathf.PI) : 1f;
        titleRt.anchoredPosition = new Vector2(0f, y + rise);
        titleRt.localScale = Vector3.one * punch;
        labelRt.anchoredPosition = new Vector2(0f, y + 86f + rise);
    }

    static float EaseOutBack(float x)
    {
        x = Mathf.Clamp01(x);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    // ------------------------------------------------------------------ the hand-off (outlives the loader scene)
    /// <summary>Switches the quest scene on under a cover in the quest's opening colour and removes the cover once the
    /// quest's own opening fade is drawing. Logs (and reports) the timings: seconds from the tap.</summary>
    sealed class Handoff : MonoBehaviour
    {
        AsyncOperation op;
        QuestDef quest;
        float tTap, tLoaded, tArrived;
        Image cover;

        public static void Begin(AsyncOperation op, QuestDef q, float tTap, float tLoaded, float tArrived)
        {
            var go = new GameObject("CurveLoader (hand-off)", typeof(RectTransform));
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31001;
            var img = new GameObject("Cover", typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(go.transform, false);
            Stretch(img.rectTransform);
            img.color = OpeningColour;
            img.raycastTarget = true;
            go.AddComponent<GraphicRaycaster>();
            var h = go.AddComponent<Handoff>();
            h.op = op; h.quest = q; h.tTap = tTap; h.tLoaded = tLoaded; h.tArrived = tArrived; h.cover = img;
        }

        IEnumerator Start()
        {
            yield return null;   // the cover is on screen
            GameAssetPreload.Hurry(ThreadPriority.High, true);   // nothing moves now: the rest of the load may take big slices
            while (op.progress < 0.9f) yield return null;
            float a0 = Time.realtimeSinceStartup;
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            float activation = Time.realtimeSinceStartup - a0;
            // the quest's opening fade (same colour) is up from its first frame: let it draw, then step aside
            yield return null;
            yield return null;
            float shown = Time.realtimeSinceStartup - tTap;
            LastReport = $"quest {quest?.id}: loaded {tLoaded:F2} s, lap done {tArrived:F2} s, activation {activation * 1000f:F0} ms, quest on screen {shown:F2} s after the tap";
            Debug.Log("[CurveLoader] " + LastReport);
            Telemetry.Event("curve_quest_load", ("quest", quest != null ? quest.id : ""), ("load_s", Round(tLoaded)), ("lap_s", Round(tArrived)),
                            ("activation_ms", Mathf.RoundToInt(activation * 1000f)), ("total_s", Round(shown)));
            for (float t = 0f; t < 0.12f; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
            {
                cover.color = new Color(OpeningColour.r, OpeningColour.g, OpeningColour.b, 1f - t / 0.12f);
                if (t > 0.04f) cover.raycastTarget = false;
                yield return null;
            }
            Busy = false;
            Destroy(gameObject);
        }

        static float Round(float v) => Mathf.Round(v * 100f) / 100f;
    }
}
