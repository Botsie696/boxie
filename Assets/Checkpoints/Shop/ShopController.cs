using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// MainUi shop, a full screen of its own (no scene load) that slides in over the checkpoint stack.
///   Showroom  the selected character stands on a two-tier turntable in the middle of the screen, alive (bob, a hop now and
///             then, blinking, hair / cape moving). Drag to spin it, drag up / down to tilt the view, pinch or the mouse wheel
///             to zoom, double tap to reset. Fixed 30 deg FOV: zoom moves the camera, so the character never distorts. It turns
///             slowly by itself when left alone.
///   Header    back, diamonds + coins. Name, a rarity chip (+ the booster chip) and the tagline over the showroom.
///   Grid      (2026-12-11, was a one-row shelf) the whole collection on a sheet under the showroom, 4 a row on phones (3 on
///             small phones, 5 on tablets, 4-6 in landscape where it sits on the right), scrolling up / down with a draggable
///             thumb. Each cell: portrait window, name, a price tag - gold = buy now, cyan = diamonds you have, green = free
///             with videos, dark + lock = not yet, OWNED / EQUIPPED (green check). Tap = show it; tap again = equip (owned).
///   Button    BUY (price) / EQUIP / EQUIPPED; short of coins it fills up like a savings bar and says how many are missing.
///             Buying: coins fly into the character as the counter counts down, it spins up, a burst in the rarity colour,
///             UNLOCKED!, and it is equipped at once.
/// Unscaled time, pooled effects, nothing allocated per frame. Skins are cosmetic only.
/// </summary>
public partial class ShopController : MonoBehaviour
{
    public SkinCatalog catalog;
    public Material railMaterial;
    [Tooltip("Unused since the showroom (kept so the scene's reference stays valid).")]
    public Material trailMaterial;
    public AudioClip buySfx, equipSfx, coinSfx, denySfx;
    public float slideSeconds = 0.3f;

    [Header("Showroom camera")]
    [Range(15f, 50f)] public float fieldOfView = 30f;
    [Tooltip("Floor for the fitted start distance (see frameWidth / frameHeight).")]
    public float startDistance = 7f;
    [Tooltip("Pinch / wheel range. The far end grows to 1.4 x the fitted start distance when that is further.")]
    public Vector2 distanceRange = new Vector2(3.6f, 11f);
    // 2026-12-05 (user: "too zoomed in, zoom out a little, research the best zoom"): the start distance used to be a fixed 7,
    // and with a fixed VERTICAL fov a tall phone (19.5:9) sees only ~13 deg across - the character filled ~80% of the width
    // and the turntable was cut off. Showroom framing as in mobile shops: the subject ~40-55% of the width while it turns,
    // its stand fully in view, room around it. Fitted per screen at every reset, so phones, the SE and iPads all match.
    [Tooltip("World units across the stage's width at the start (only binds in landscape, where the free area is tall: 4.5 since the grid shop keeps the turning base tier whole and a cube character about a fifth of the showroom, as on phones). The turntable's top tier is 1.75 wide, a cube character 1: 3.1 = a cube character about a third of a phone's width face on, wide heroes about half, the whole stand and room around it in view (tested on a 19.5:9 phone: 2.45 still read as zoomed in).")]
    public float frameWidth = 4.5f;
    [Tooltip("World units of the free area (between the texts and the big button) at the start: the turntable's top tier plus a typical character and its hop (2.4 before the grid shop, when the showroom had the whole screen; the base tier may tuck behind the button).")]
    public float frameHeight = 2.05f;
    public float startPitch = 12f;
    public Vector2 pitchRange = new Vector2(-6f, 58f);
    [Tooltip("Degrees per second it turns by itself when nobody touches it.")]
    public float idleSpin = 20f;

    static readonly Vector3 StageOrigin = new Vector3(-6000f, 0f, 0f);
    static readonly Vector3 IconOrigin = new Vector3(-6000f, 200f, 0f);
    const float StartYaw = 155f;          // the character's face toward the camera
    const float SubjectHeight = 1.02f;     // the subject's centre above the turntable origin (top tier at 0.5)

    static readonly Color Bg = new Color(0.045f, 0.06f, 0.13f, 1f);
    static readonly Color Sheet = new Color(0.06f, 0.075f, 0.155f, 1f);
    static readonly Color TileFill = new Color(0.1f, 0.12f, 0.23f, 1f);
    static readonly Color TileDim = new Color(0.075f, 0.09f, 0.17f, 1f);
    static readonly Color Ink = new Color(0.13f, 0.08f, 0.02f, 1f);
    static readonly Color Green = new Color(0.33f, 0.88f, 0.55f, 1f);
    static readonly Color GreenDark = new Color(0.07f, 0.22f, 0.15f, 1f);
    static readonly Color Slate = new Color(0.15f, 0.18f, 0.3f, 1f);

    MainMenuController menu;
    MenuDioramaRig rig;
    RectTransform root, coinIcon, primaryRt, flightLayer, primaryFill, rarityChip, hintRt, toastRt, collectFill;
    CanvasGroup group, hintGroup;
    RawImage stageImage;
    Image dimImage, flashImage, primaryImg, primaryCoin, rarityImg, primaryTrack;
    TextMeshProUGUI nameText, rarityText, tagText, coinText, primaryLabel, primarySub, toastText, collectText;
    RectTransform perkRimRt;
    Image perkCoin, perkGem;
    TextMeshProUGUI perkText, perkGemText;

    // showroom
    Transform stageRoot, spinner, holder, visual;
    MeshFilter subjectMesh;
    MeshRenderer subjectRenderer, rimRenderer;
    GameObject attached, character;
    Camera stageCam;
    RenderTexture stageRT;
    MaterialPropertyBlock mpb;
    float yaw = StartYaw, yawVel, pitch, pitchTarget, dist, distTarget, idleT = 99f, stageTime, punch, hopT = -1f, nextHop = 3f;
    float spinBoost, pinchStart, pinchDist0;
    bool stageDragging, pinching;
    float lastClick = -1f;

    // icon / portrait rig (kept for re-rendering the menu portrait on an equip)
    Transform iconHolder;
    Camera iconCam;
    MeshRenderer iconRenderer;
    MeshFilter iconFilter;
    RenderTexture portraitRT;

    // grid cells
    class Card
    {
        public RectTransform rt, badgeRt, perkRt;
        public Image frame, ring, sel, window, floor, tag, fill, spark, coin, badge, badgeIcon;
        public RawImage icon;
        public TextMeshProUGUI name, price, perkText;
        public float sc = 1f, shown = 1f, punch, delay = -1f;
        public bool pressed;
    }
    readonly List<Card> cards = new List<Card>();
    readonly List<RenderTexture> icons = new List<RenderTexture>();
    int selected = -1;
    bool open, busy;
    /// <summary>The shop is on screen (analytics: TelemetryGameHooks).</summary>
    public bool IsOpen => open;
    float shownCoins, denyT, reveal = -1f, toastT = -1f, hintT;
    int lastCoins = int.MinValue;
    float perkPop;
    string appliedSkin;
    Color rarityFlash;

    // flights + burst (pooled)
    const int FlightCount = 14, BurstCount = 30;
    readonly RectTransform[] flights = new RectTransform[FlightCount];
    readonly Image[] burstImgs = new Image[BurstCount];
    readonly Vector2[] burstVel = new Vector2[BurstCount];

    void Start()
    {
        menu = GetComponent<MainMenuController>();
        rig = GetComponent<MenuDioramaRig>();
        if (catalog == null) catalog = SkinCatalog.Load();
        if (menu == null || catalog == null || catalog.skins.Count == 0) { enabled = false; return; }
        mpb = new MaterialPropertyBlock();
        BuildStage();
        BuildIconRig();
        // 2026-12-06 (phone splash -> menu stall): the card icons are NOT rendered here any more - every icon loads its
        // character (mesh, textures, first-use shaders) and this Start runs on the menu's first frame, under the splash's
        // iris. The textures exist now (the cards point at them); RenderPendingIcons fills them once the menu is up, one a
        // smooth frame, and Open renders any still missing before the shop shows.
        foreach (CubeSkin sk in catalog.skins)
            icons.Add(new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { name = "Icon " + sk.id });
        iconsRendered = new bool[icons.Count];
        iconsFrom = Time.realtimeSinceStartup + IconStartDelay;
        BuildUI();
        menu.ShopRequested += Open;
        SaveSystem.Changed += OnSaveChanged;
        ApplyEquippedEverywhere();
        root.gameObject.SetActive(false);
    }

    void OnSaveChanged()
    {
        // the debug unlock (settings) can put the default skin back on: follow the save
        if (SaveSystem.EquippedSkin != appliedSkin) ApplyEquippedEverywhere();
        if (open && !busy) { RefreshAllCards(); RefreshPrimary(); RefreshCollection(); }
    }

    // ------------------------------------------------------------------ showroom

    void BuildStage()
    {
        stageRoot = new GameObject("ShopStage").transform;
        stageRoot.SetParent(transform, false);
        stageRoot.position = StageOrigin;
        Mesh box = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

        // the turntable: two tiers and a thin rim in the rarity colour between them; it turns with the character
        spinner = new GameObject("Turntable").transform;
        spinner.SetParent(stageRoot, false);
        Transform top = MakeBox(box, railMaterial, spinner, "Top");
        top.localPosition = new Vector3(0f, 0.2f, 0f);
        top.localScale = new Vector3(1.75f, 0.6f, 1.75f);
        Tint(top, new Color(0.2f, 0.23f, 0.36f), new Color(0.46f, 0.52f, 0.74f));
        Transform rim = MakeBox(box, railMaterial, spinner, "Rim");
        rim.localPosition = new Vector3(0f, -0.13f, 0f);
        rim.localScale = new Vector3(1.86f, 0.07f, 1.86f);
        rimRenderer = rim.GetComponent<MeshRenderer>();
        Transform low = MakeBox(box, railMaterial, spinner, "Base");
        low.localPosition = new Vector3(0f, -0.38f, 0f);
        low.localScale = new Vector3(2.2f, 0.44f, 2.2f);
        Tint(low, new Color(0.12f, 0.14f, 0.24f), new Color(0.3f, 0.35f, 0.52f));

        holder = new GameObject("Subject").transform;
        holder.SetParent(spinner, false);
        holder.localPosition = new Vector3(0f, SubjectHeight, 0f);
        visual = MakeBox(box, null, holder, "Visual");
        subjectMesh = visual.GetComponent<MeshFilter>();
        subjectRenderer = visual.GetComponent<MeshRenderer>();

        var camGo = new GameObject("ShopCamera");
        camGo.transform.SetParent(stageRoot, false);
        stageCam = camGo.AddComponent<Camera>();
        stageCam.clearFlags = CameraClearFlags.SolidColor;
        stageCam.backgroundColor = Bg;
        stageCam.fieldOfView = fieldOfView;
        stageCam.nearClipPlane = 0.2f;
        stageCam.farClipPlane = 60f;
        stageCam.allowMSAA = true;
        stageCam.cullingMask = ~(1 << MenuDioramaRig.BackdropLayer);
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderShadows = false;
        data.renderPostProcessing = false;
        stageCam.enabled = false;
        ResetView(true);
    }

    void Tint(Transform t, Color face, Color edge)
    {
        var r = t.GetComponent<MeshRenderer>();
        r.GetPropertyBlock(mpb);
        mpb.SetColor("_BaseColor", face);
        mpb.SetColor("_EdgeColor", edge);
        r.SetPropertyBlock(mpb);
    }

    static Transform MakeBox(Mesh mesh, Material mat, Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    void ResetView(bool snap)
    {
        yaw = StartYaw; yawVel = 0f;
        pitchTarget = startPitch;
        distTarget = FitDistance();
        if (snap) { pitch = pitchTarget; dist = distTarget; focusShown = focusY; }
        idleT = 0f;
    }

    // The start distance for this screen: far enough that frameWidth fits across the stage and frameHeight fits its free area
    // (between the texts and the big button; counted as at least 30% of the stage, so a short screen does not shrink the
    // character to a dot). Since the grid shop the stage is the showroom's own rect (top half in portrait, left in landscape).
    float FitDistance()
    {
        float t = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        if (stageH <= 1f || stageW <= 1f) return startDistance;
        float aspect = stageW / stageH;
        float free = Mathf.Clamp((freeTop - freeBottom) / stageH, 0.3f, 1f);
        float dW = frameWidth / (2f * t * aspect);
        float dH = Mathf.Max(frameHeight, frameSpan) / (2f * t * free);
        return Mathf.Max(startDistance, dW, dH);
    }

    float MaxDistance => Mathf.Max(distanceRange.y, FitDistance() * 1.4f);

    // Per character framing (2026-12-11): the free area holds the top tier (from FrameFloor) up to the character's own top plus
    // its hop, so a giraffe's neck or a tall crest never runs up into the name; a plain cube keeps the frameHeight framing.
    const float FrameFloor = 0f, HopRoom = 0.38f;
    float frameSpan, focusY = SubjectHeight - 0.08f, focusShown = SubjectHeight - 0.08f;

    void FrameSubject()
    {
        float top = SubjectHeight + 0.5f;
        if (character != null)
        {
            bool any = false;
            Bounds b = default;
            foreach (Renderer r in character.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            // measured from the holder (its bob / hop / punch taken out)
            if (any) top = SubjectHeight + (b.max.y - holder.position.y) / Mathf.Max(0.5f, visual.localScale.y);
        }
        top = Mathf.Clamp(top, SubjectHeight + 0.3f, 4.5f);
        float span = Mathf.Max(frameHeight, top + HopRoom - FrameFloor);
        frameSpan = span;
        focusY = FrameFloor + span * 0.5f;
        distTarget = FitDistance();
    }

    void ShowSkin(CubeSkin sk)
    {
        subjectMesh.sharedMesh = sk.mesh != null ? sk.mesh : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        subjectRenderer.sharedMaterial = sk.material != null ? sk.material : railMaterial;
        if (attached != null) Destroy(attached);
        attached = sk.attachedParticles != null ? Instantiate(sk.attachedParticles, holder, false) : null;
        if (character != null) Destroy(character);
        character = null;
        subjectRenderer.enabled = sk.characterPrefab == null;
        if (sk.characterPrefab != null)
        {
            character = Instantiate(sk.characterPrefab, visual, false);
            var soul = character.GetComponent<SoulCharacter>();
            if (soul != null) soul.viewCamera = stageCam;
            var hero = character.GetComponent<HeroCharacter>();
            if (hero != null) hero.viewCamera = stageCam;   // its eye follows the camera round the turntable
        }
        Color rc = sk.RarityColor;
        rimRenderer.GetPropertyBlock(mpb);
        mpb.SetColor("_BaseColor", rc);
        mpb.SetColor("_EdgeColor", Color.Lerp(rc, Color.white, 0.5f));
        rimRenderer.SetPropertyBlock(mpb);
        punch = 1f;
        hopT = -1f;
        nextHop = 2.5f;
        FrameSubject();
    }

    void UpdateStage(float dt)
    {
        stageTime += dt;
        idleT += dt;

        // pinch zoom (two fingers anywhere on the stage)
        if (Input.touchCount >= 2 && (stageDragging || pinching))
        {
            float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
            if (!pinching) { pinching = true; pinchDist0 = Mathf.Max(1f, d); pinchStart = distTarget; }
            distTarget = Mathf.Clamp(pinchStart * pinchDist0 / Mathf.Max(1f, d), distanceRange.x, MaxDistance);
            idleT = 0f;
        }
        else pinching = false;

        // spin: the finger's speed, then inertia, then (left alone) a slow idle turn
        if (!stageDragging)
        {
            float idleTarget = idleT > 2.5f ? idleSpin : 0f;
            yawVel = Mathf.Lerp(yawVel, idleTarget, 1f - Mathf.Exp(-dt * (Mathf.Abs(yawVel) > idleSpin * 1.5f ? 2.2f : 1.2f)));
        }
        yaw += (yawVel + spinBoost) * dt;
        pitch = Mathf.Lerp(pitch, pitchTarget, 1f - Mathf.Exp(-dt * 12f));
        dist = Mathf.Lerp(dist, distTarget, 1f - Mathf.Exp(-dt * 10f));
        spinner.localRotation = Quaternion.Euler(0f, yaw, 0f);

        // alive: a slow bob, a small hop every few seconds (squash on the landing), a punch on a change / buy
        float y = SubjectHeight + 0.045f * Mathf.Sin(stageTime * 2.2f) + 0.045f;
        float squash = 0f;
        nextHop -= dt;
        if (nextHop <= 0f && hopT < 0f) { hopT = 0f; nextHop = Random.Range(3.5f, 6f); }
        if (hopT >= 0f)
        {
            hopT += dt;
            const float air = 0.42f;
            if (hopT < air) { float k = hopT / air; y += 0.32f * 4f * k * (1f - k); }
            else { float k = (hopT - air) / 0.2f; squash = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * 0.1f; if (k >= 1f) hopT = -1f; }
        }
        holder.localPosition = new Vector3(0f, y, 0f);
        punch = Mathf.MoveTowards(punch, 0f, dt * 3.5f);
        float p = 0.16f * Mathf.Sin(punch * Mathf.PI) * punch;
        visual.localScale = new Vector3(1f + p + squash * 0.6f, 1f + p - squash, 1f + p + squash * 0.6f);

        // the camera orbits the subject at a fixed FOV; it is lifted a touch so the subject sits in the middle of the free
        // area between the header and the shelf (not the screen's centre)
        focusShown = Mathf.Lerp(focusShown, focusY, 1f - Mathf.Exp(-dt * 10f));
        Vector3 focus = StageOrigin + new Vector3(0f, focusShown, 0f);
        Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
        Vector3 cp = focus + rot * new Vector3(0f, 0f, -dist);
        float shift = FreeAreaShift() * dist * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        stageCam.fieldOfView = fieldOfView;
        stageCam.transform.SetPositionAndRotation(cp - (rot * Vector3.up) * shift, rot);
    }

    // NDC offset of the free area's centre (between the texts and the big button) from the stage's centre.
    float FreeAreaShift() => stageH <= 1f ? 0f : ((freeTop + freeBottom) * 0.5f / stageH) * 2f - 1f;

    // stage input (from StageInput on the hit area)
    void StageBegin() { stageDragging = true; idleT = 0f; HideHint(); }
    void StageDrag(Vector2 delta)
    {
        if (Input.touchCount >= 2 || pinching) return;
        float k = 1080f / Mathf.Max(1f, Screen.width);
        float dx = delta.x * k, dy = delta.y * k;
        float dt = Mathf.Max(0.008f, Time.unscaledDeltaTime);
        yaw -= dx * 0.42f;
        yawVel = Mathf.Lerp(yawVel, -dx * 0.42f / dt, 0.5f);
        pitchTarget = Mathf.Clamp(pitchTarget - dy * 0.22f, pitchRange.x, pitchRange.y);
        idleT = 0f;
    }
    void StageEnd() { stageDragging = false; idleT = 0f; yawVel = Mathf.Clamp(yawVel, -900f, 900f); }
    void StageScroll(float s)
    {
        distTarget = Mathf.Clamp(distTarget * (1f - s * 0.12f), distanceRange.x, MaxDistance);
        idleT = 0f;
        HideHint();
    }
    void StageClick()
    {
        float now = Time.unscaledTime;
        if (now - lastClick < 0.32f) { ResetView(false); lastClick = -1f; MenuFeedback.Selection(); }
        else lastClick = now;
    }

    // ------------------------------------------------------------------ icons + portrait

    void BuildIconRig()
    {
        Mesh box = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        iconHolder = new GameObject("IconRig").transform;
        iconHolder.SetParent(transform, false);
        iconHolder.position = IconOrigin;
        Transform ic = MakeBox(box, null, iconHolder, "IconCube");
        iconRenderer = ic.GetComponent<MeshRenderer>();
        iconFilter = ic.GetComponent<MeshFilter>();
        iconRenderer.enabled = false;
        var camGo = new GameObject("IconCamera");
        camGo.transform.SetParent(iconHolder, false);
        iconCam = camGo.AddComponent<Camera>();
        iconCam.clearFlags = CameraClearFlags.SolidColor;
        iconCam.fieldOfView = 30f;
        iconCam.cullingMask = ~(1 << MenuDioramaRig.BackdropLayer);
        iconCam.enabled = false;
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = false;
    }

    // One still render of a skin into rt: the cube turned to show three faces, or the character turned to show its face.
    // ------------------------------------------------------------------ deferred card icons
    const float IconStartDelay = 1.5f;   // after the splash has gone: the menu's own first seconds stay smooth
    bool[] iconsRendered;
    int iconNext;
    float iconsFrom;

    bool IconsPending => iconsRendered != null && iconNext < iconsRendered.Length;

    void RenderIcon(int i)
    {
        if (iconsRendered == null || i < 0 || i >= iconsRendered.Length || iconsRendered[i]) return;
        iconsRendered[i] = true;
        RenderSubject(catalog.skins[i], icons[i], 3.4f, Quaternion.Euler(-24f, 38f, -6f), new Vector3(0f, -0.1f, 0.55f), 0.92f, new Color(0f, 0f, 0f, 0f));
    }

    void RenderAllIcons()
    {
        if (iconsRendered == null) return;
        for (int i = 0; i < iconsRendered.Length; i++) RenderIcon(i);
        iconNext = iconsRendered.Length;
    }

    // One icon per smooth frame while the menu idles: not under the splash, not while a level is launching.
    void RenderPendingIcons()
    {
        if (!IconsPending) return;
        if (BossSplash.Instance != null) { iconsFrom = Time.realtimeSinceStartup + IconStartDelay; return; }
        if (Time.realtimeSinceStartup < iconsFrom || menu.Launching || MenuLoader.Busy || GameLaunchRequest.Pending) return;
        if (Time.unscaledDeltaTime > 1f / 40f) return;   // the last frame was slow: wait for a calm one
        while (iconNext < iconsRendered.Length && iconsRendered[iconNext]) iconNext++;
        if (iconNext < iconsRendered.Length) RenderIcon(iconNext++);
    }

    void RenderSubject(CubeSkin sk, RenderTexture rt, float camDist, Quaternion cubeRot, Vector3 charPos, float charScale, Color bg)
    {
        Mesh box = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        iconCam.transform.localPosition = new Vector3(0f, 0f, -camDist);
        iconCam.transform.localRotation = Quaternion.identity;
        iconCam.backgroundColor = bg;
        iconFilter.sharedMesh = sk.mesh != null ? sk.mesh : box;
        iconRenderer.sharedMaterial = sk.material != null ? sk.material : railMaterial;
        iconRenderer.transform.localRotation = cubeRot;
        iconRenderer.enabled = sk.characterPrefab == null;
        GameObject ch = null;
        if (sk.characterPrefab != null)
        {
            ch = Instantiate(sk.characterPrefab, iconHolder, false);
            ch.transform.localPosition = charPos;
            ch.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f) * Quaternion.Euler(0f, 150f, 0f);
            ch.transform.localScale = Vector3.one * charScale;
            var soul = ch.GetComponent<SoulCharacter>();
            if (soul != null) soul.PoseStill();
            var hero = ch.GetComponent<HeroCharacter>();
            if (hero != null) hero.PoseStill();
        }
        iconCam.targetTexture = rt;
        iconCam.Render();
        iconCam.targetTexture = null;
        if (ch != null) { ch.SetActive(false); Destroy(ch); }
        iconRenderer.enabled = false;
    }

    void ApplyEquippedEverywhere()
    {
        CubeSkin sk = catalog.Equipped;
        if (sk == null) return;
        appliedSkin = sk.id;
        if (rig != null) rig.ApplyGhostSkin(sk.mesh, sk.keepSceneLook ? null : sk.material, null);
        // the SHOP button's portrait: closer than a tile icon, on an opaque disc colour (masked to a circle by the menu)
        if (portraitRT == null) portraitRT = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { name = "ShopPortrait" };
        RenderSubject(sk, portraitRT, 2.9f, Quaternion.Euler(-24f, 38f, -6f), new Vector3(0f, -0.02f, 0.2f), 1f,
                      Color.Lerp(new Color(0.08f, 0.1f, 0.2f, 1f), sk.RarityColor, 0.22f));
        menu.SetShopIconTexture(portraitRT, sk.RarityColor);
        menu.SetShopPerk(SkinPerks.Label(sk.id), sk.GivesDiamonds);
    }

    // ------------------------------------------------------------------ UI

    // 2026-12-11 grid shop (user: "make the shop a grid, 3 or 4 a row by device, easy to get to the last one, price on the
    // cells, really good"): the one-row snapping shelf is gone. Portrait = header (back | diamonds, coins) over the showroom
    // (name, rarity + booster chips, tagline, the turntable, the big button), then a sheet holding the whole collection as a
    // grid that scrolls up and down, with a thumb on the right to drag straight to the end. Landscape (tablets) = the showroom
    // on the left, the grid on a card on the right. Layout() places everything from the canvas size and the safe area, and runs
    // again whenever either changes while the shop is open. Tap a cell = show it on the turntable; tap it again = equip it
    // (when owned). The grid has its own canvas, and so has the shop: scrolling / breathing never re-batch the menu.
    RectTransform backRt, coinPillRt, gemPillRt, column, sheetRt, sheetShadowRt, sheetLip, gridVp, gridContent, gridBarRt, stageHitRt, topFadeRt;
    Image sheetImg, barThumb;
    ScrollRect grid;
    int cols = 4;
    float cellW = 230f, cellH = 300f, gridPadX = GridPad, gridBottomPad = 40f, gridInset, topInset;
    float stageX, stageW, stageH, stageBottom, freeTop, freeBottom, columnW = 1080f;
    float scrollTarget, appearT = -1f, barAlpha = -1f;
    bool wideLayout, gridDragging, scrollAnim, cardsMoving, barHeld;
    Vector2 laidFor, toastBase, primaryPos;
    Rect laidSafe;
    /// <summary>Tests / captures: force the grid's column count (0 = by device).</summary>
    public static int DebugColumns;
    const float CellGap = 16f, GridPad = 28f, GridTopPad = 14f, SheetHead = 158f, GoalH = 112f, PrimaryW = 620f, PrimaryH = 124f, TextBlock = 322f, WindowAspect = 0.86f;
    static readonly Color EquippedFill = new Color(0.08f, 0.2f, 0.15f, 1f);
    static readonly Color TagDark = new Color(0.1f, 0.12f, 0.22f, 1f);

    void BuildUI()
    {
        root = MainMenuController.NewRect(menu.Canvas.transform, "Shop");
        MainMenuController.Stretch(root);
        group = root.gameObject.AddComponent<CanvasGroup>();
        root.gameObject.AddComponent<Canvas>();             // nested: the shop re-batches on its own
        root.gameObject.AddComponent<GraphicRaycaster>();
        Image bg = MainMenuController.NewImage(root, "Backdrop", null, Bg);
        MainMenuController.Stretch(bg.rectTransform);
        stageImage = new GameObject("Stage", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        stageImage.transform.SetParent(root, false);
        stageImage.raycastTarget = false;
        dimImage = MainMenuController.NewImage(root, "Dim", null, new Color(0f, 0f, 0.02f, 0f));
        dimImage.raycastTarget = false;
        flashImage = MainMenuController.NewImage(root, "RarityFlash", MenuIcons.Gradient, new Color(1f, 1f, 1f, 0f));
        flashImage.raycastTarget = false;

        // top gradient so the header reads over the showroom (flipped: opaque at the top)
        Image topFade = MainMenuController.NewImage(root, "TopFade", MenuIcons.Gradient, Bg);
        topFadeRt = topFade.rectTransform;
        topFadeRt.anchorMin = new Vector2(0f, 1f); topFadeRt.anchorMax = new Vector2(1f, 1f);
        topFadeRt.pivot = new Vector2(0.5f, 0.5f);
        topFadeRt.localScale = new Vector3(1f, -1f, 1f);
        topFade.raycastTarget = false;

        // the stage's touch area: the free space around the character (placed by Layout)
        var hit = MainMenuController.NewImage(root, "StageInput", null, new Color(0f, 0f, 0f, 0f));
        stageHitRt = hit.rectTransform;
        var si = hit.gameObject.AddComponent<StageInput>();
        si.begin = StageBegin; si.drag = StageDrag; si.end = StageEnd; si.scroll = StageScroll; si.click = StageClick;

        BuildSheet();
        BuildColumn();
        BuildHeader();
        BuildGemPill(root, menu.margin);

        flightLayer = MainMenuController.NewRect(root, "Flights");
        MainMenuController.Stretch(flightLayer);
        for (int i = 0; i < FlightCount; i++)
        {
            Image f = MainMenuController.NewImage(flightLayer, "Coin", MenuIcons.Coin, Color.white);
            f.raycastTarget = false;
            f.rectTransform.sizeDelta = new Vector2(58f, 58f);
            f.gameObject.SetActive(false);
            flights[i] = f.rectTransform;
        }
        for (int i = 0; i < BurstCount; i++)
        {
            Image b = MainMenuController.NewImage(flightLayer, "Burst", MenuIcons.Spark, Color.white);
            b.raycastTarget = false;
            b.gameObject.SetActive(false);
            burstImgs[i] = b;
        }

        // UNLOCKED! / EQUIPPED! toast over the showroom
        toastText = menu.NewText(flightLayer, "Toast", menu.TitleFont, 96f, Color.white, TextAlignmentOptions.Center);
        toastRt = toastText.rectTransform;
        MainMenuController.Place(toastRt, Vector2.zero, Vector2.zero, new Vector2(1000f, 130f), new Vector2(0.5f, 0.5f));
        toastText.enableAutoSizing = true; toastText.fontSizeMin = 50f; toastText.fontSizeMax = 96f;
        toastText.characterSpacing = 4f;
        toastText.gameObject.SetActive(false);

        Layout();
    }

    void BuildHeader()
    {
        // back
        Button back = menu.NewButton(root, "Back", MenuIcons.Round, Slate, out backRt);
        backRt.sizeDelta = new Vector2(104f, 104f);
        Image bi = MainMenuController.NewImage(backRt, "Icon", MenuIcons.Back, Color.white);
        MainMenuController.Place(bi.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-4f, 0f), new Vector2(50f, 50f), new Vector2(0.5f, 0.5f));
        bi.raycastTarget = false;
        back.onClick.AddListener(Close);

        // coins (3.15 ads: a green + at its left end - FREE COINS for a video; the whole pill is the button)
        bool freeCoins = AdsHere && AdRewards.ShopCoinsOn;
        float plusW = freeCoins ? 80f : 0f;
        Image coinPill = MainMenuController.NewImage(root, "Coins", MenuIcons.Pill, Slate);
        coinPill.pixelsPerUnitMultiplier = 32f / 44f;
        coinPill.raycastTarget = false;
        coinPillRt = coinPill.rectTransform;
        coinPillRt.sizeDelta = new Vector2(262f + plusW, 88f);
        if (freeCoins) BuildFreeCoinsPlus(coinPill);
        Image ci = MainMenuController.NewImage(coinPillRt, "Icon", MenuIcons.Coin, Color.white);
        MainMenuController.Place(ci.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f + plusW, 0f), new Vector2(62f, 62f), new Vector2(0f, 0.5f));
        ci.raycastTarget = false;
        coinIcon = ci.rectTransform;
        coinText = menu.NewText(coinPillRt, "Count", menu.TitleFont, 46f, Color.white, TextAlignmentOptions.Right);
        // the box ends 8 px right of the coin, so a big total shrinks (auto size) instead of running into the coin
        MainMenuController.Place(coinText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 2f), new Vector2(154f, 76f), new Vector2(1f, 0.5f));
        coinText.enableAutoSizing = true; coinText.fontSizeMin = 26f; coinText.fontSizeMax = 46f;
    }

    // name, rarity + booster chips, tagline, the gesture hint and the big button: the showroom's column
    void BuildColumn()
    {
        column = MainMenuController.NewRect(root, "Showroom");
        nameText = menu.NewText(column, "Name", menu.TitleFont, 80f, Color.white, TextAlignmentOptions.Center);
        nameText.enableAutoSizing = true; nameText.fontSizeMin = 46f; nameText.fontSizeMax = 80f;

        rarityImg = MainMenuController.NewImage(column, "Rarity", MenuIcons.Pill, Color.white);
        rarityImg.pixelsPerUnitMultiplier = 32f / 25f;
        rarityImg.raycastTarget = false;
        rarityChip = rarityImg.rectTransform;
        rarityText = menu.NewText(rarityChip, "Label", menu.TitleFont, 27f, Ink, TextAlignmentOptions.Center);
        MainMenuController.Stretch(rarityText.rectTransform);
        rarityText.rectTransform.offsetMin = new Vector2(0f, 1f);
        rarityText.characterSpacing = 8f;

        // booster chip beside the rarity: [coin] x1.5 COINS EVERY RUN  [+ gem DIAMONDS]
        Image perkRim = MainMenuController.NewImage(column, "PerkRim", MenuIcons.Pill, menu.good);
        perkRim.pixelsPerUnitMultiplier = 32f / 25f;
        perkRim.raycastTarget = false;
        perkRimRt = perkRim.rectTransform;
        Image perkBg = MainMenuController.NewImage(perkRimRt, "Fill", MenuIcons.Pill, new Color(0.2f, 0.14f, 0.04f, 1f));
        perkBg.pixelsPerUnitMultiplier = 32f / 22f;
        perkBg.raycastTarget = false;
        MainMenuController.Stretch(perkBg.rectTransform);
        perkBg.rectTransform.offsetMin = new Vector2(3f, 3f); perkBg.rectTransform.offsetMax = new Vector2(-3f, -3f);
        perkCoin = MainMenuController.NewImage(perkRimRt, "Coin", MenuIcons.Coin, Color.white);
        perkCoin.raycastTarget = false;
        MainMenuController.Place(perkCoin.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(34f, 34f), new Vector2(0f, 0.5f));
        perkText = menu.NewText(perkRimRt, "Label", menu.TitleFont, 25f, Color.white, TextAlignmentOptions.Left);
        perkText.richText = true;
        MainMenuController.Place(perkText.rectTransform, new Vector2(0f, 0.5f), new Vector2(58f, 1f), new Vector2(600f, 46f), new Vector2(0f, 0.5f));
        perkText.characterSpacing = 3f;
        perkGem = MainMenuController.NewImage(perkRimRt, "Gem", ChUI.Gem, Color.white);
        perkGem.preserveAspect = true;
        perkGem.raycastTarget = false;
        MainMenuController.Place(perkGem.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(34f, 34f), new Vector2(0f, 0.5f));
        perkGemText = menu.NewText(perkRimRt, "GemLabel", menu.TitleFont, 25f, ChUI.Cyan, TextAlignmentOptions.Left);
        MainMenuController.Place(perkGemText.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300f, 46f), new Vector2(0f, 0.5f));
        perkGemText.characterSpacing = 3f;

        tagText = menu.NewText(column, "Tagline", menu.BodyFont, 30f, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Center);
        tagText.enableAutoSizing = true; tagText.fontSizeMin = 20f; tagText.fontSizeMax = 30f;

        var hintText = menu.NewText(column, "Hint", menu.BodyFont, 24f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Center);
        hintRt = hintText.rectTransform;
        hintText.text = "DRAG TO SPIN   ·   PINCH TO ZOOM";
        hintText.characterSpacing = 6f;
        hintGroup = hintText.gameObject.AddComponent<CanvasGroup>();

        // the primary button, with a savings bar inside for when the wallet is short
        Button primary = menu.NewButton(column, "Primary", MenuIcons.Pill, menu.good, out primaryRt);
        primaryRt.sizeDelta = new Vector2(PrimaryW, PrimaryH);
        primaryImg = primary.GetComponent<Image>();
        primaryImg.pixelsPerUnitMultiplier = 32f / 62f;
        primaryTrack = MainMenuController.NewImage(primaryRt, "Track", MenuIcons.Pill, new Color(0.07f, 0.08f, 0.15f, 1f));
        primaryTrack.pixelsPerUnitMultiplier = 32f / 6f;
        primaryTrack.raycastTarget = false;
        MainMenuController.Place(primaryTrack.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(440f, 12f), new Vector2(0.5f, 0f));
        Image pf = MainMenuController.NewImage(primaryTrack.rectTransform, "Fill", MenuIcons.Pill, menu.good);
        pf.pixelsPerUnitMultiplier = 32f / 6f;
        pf.raycastTarget = false;
        primaryFill = pf.rectTransform;
        primaryFill.anchorMin = Vector2.zero; primaryFill.anchorMax = new Vector2(0f, 1f); primaryFill.pivot = new Vector2(0f, 0.5f);
        primaryFill.anchoredPosition = Vector2.zero;
        primaryLabel = menu.NewText(primaryRt, "Label", menu.TitleFont, 56f, Ink, TextAlignmentOptions.Center);
        MainMenuController.Stretch(primaryLabel.rectTransform);
        primaryLabel.characterSpacing = 4f;
        primarySub = menu.NewText(primaryRt, "Sub", menu.BodyFont, 22f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Center);
        MainMenuController.Place(primarySub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -13f), new Vector2(560f, 30f), new Vector2(0.5f, 1f));
        primarySub.characterSpacing = 6f;
        primaryCoin = MainMenuController.NewImage(primaryRt, "Coin", MenuIcons.Coin, Color.white);
        MainMenuController.Place(primaryCoin.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f), new Vector2(0.5f, 0.5f));
        primaryCoin.raycastTarget = false;
        primary.onClick.AddListener(OnPrimary);
        BuildPin();
    }

    void BuildSheet()
    {
        // a soft shadow lifts the sheet off the showroom
        Image shadow = MainMenuController.NewImage(root, "SheetShadow", MenuIcons.SoftPill, new Color(0f, 0f, 0.02f, 0.6f));
        shadow.raycastTarget = false;
        sheetShadowRt = shadow.rectTransform;
        sheetImg = MainMenuController.NewImage(root, "Sheet", MenuIcons.Pill, Sheet);
        sheetImg.pixelsPerUnitMultiplier = 32f / 56f;
        sheetImg.raycastTarget = true;   // taps on the sheet never reach the stage
        sheetRt = sheetImg.rectTransform;
        Image lip = MainMenuController.NewImage(sheetRt, "Lip", MenuIcons.Pill, new Color(0.17f, 0.2f, 0.34f, 1f));
        lip.pixelsPerUnitMultiplier = 32f / 4f;
        lip.raycastTarget = false;
        sheetLip = lip.rectTransform;
        MainMenuController.Place(sheetLip, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(110f, 8f), new Vector2(0.5f, 1f));

        BuildGoalStrip();
        BuildTabs();
        BuildRescueBanner();

        // the grid: a vertical scroll view on its own canvas (scrolling re-batches the grid only)
        gridVp = MainMenuController.NewRect(sheetRt, "Grid");
        gridVp.gameObject.AddComponent<Canvas>();
        gridVp.gameObject.AddComponent<GraphicRaycaster>();
        gridVp.gameObject.AddComponent<RectMask2D>().softness = new Vector2Int(0, 26);
        Image vpImg = gridVp.gameObject.AddComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0f);   // catches drags between the cells
        gridVp.anchorMin = Vector2.zero; gridVp.anchorMax = Vector2.one; gridVp.pivot = new Vector2(0.5f, 0.5f);
        gridContent = MainMenuController.NewRect(gridVp, "Content");
        gridContent.anchorMin = new Vector2(0f, 1f); gridContent.anchorMax = new Vector2(1f, 1f); gridContent.pivot = new Vector2(0.5f, 1f);
        gridContent.anchoredPosition = Vector2.zero;
        grid = gridVp.gameObject.AddComponent<ScrollRect>();
        grid.content = gridContent;
        grid.viewport = gridVp;
        grid.horizontal = false;
        grid.vertical = true;
        grid.movementType = ScrollRect.MovementType.Elastic;
        grid.elasticity = 0.12f;
        grid.inertia = true;
        grid.decelerationRate = 0.14f;
        grid.scrollSensitivity = 60f;
        var drag = gridVp.gameObject.AddComponent<CarouselDrag>();
        drag.begin = () => { gridDragging = true; scrollAnim = false; };
        drag.end = () => gridDragging = false;

        for (int i = 0; i < catalog.skins.Count; i++) cards.Add(MakeCard(i));
        BuildGridBar();
        BuildGoalMark();
        RebuildOrder();
        ApplyTabVisibility();
    }

    // a slim bar on the grid's right edge; its thumb is wide to grab and drags straight through the whole collection
    void BuildGridBar()
    {
        gridBarRt = MainMenuController.NewRect(gridVp, "Bar");
        Image hitImg = gridBarRt.gameObject.AddComponent<Image>();
        hitImg.color = new Color(1f, 1f, 1f, 0f);
        gridBarRt.anchorMin = new Vector2(1f, 0f); gridBarRt.anchorMax = new Vector2(1f, 1f); gridBarRt.pivot = new Vector2(1f, 0.5f);
        gridBarRt.sizeDelta = new Vector2(46f, 0f);
        Image line = MainMenuController.NewImage(gridBarRt, "Line", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.07f));
        line.pixelsPerUnitMultiplier = 32f / 3f;
        line.raycastTarget = false;
        line.rectTransform.anchorMin = new Vector2(1f, 0f); line.rectTransform.anchorMax = new Vector2(1f, 1f);
        line.rectTransform.pivot = new Vector2(1f, 0.5f);
        line.rectTransform.sizeDelta = new Vector2(6f, 0f);
        line.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
        RectTransform area = MainMenuController.NewRect(gridBarRt, "Area");
        MainMenuController.Stretch(area);
        Image handle = MainMenuController.NewImage(area, "Handle", null, new Color(1f, 1f, 1f, 0f));
        MainMenuController.Stretch(handle.rectTransform);
        barThumb = MainMenuController.NewImage(handle.rectTransform, "Thumb", MenuIcons.Pill, new Color(1f, 1f, 1f, 0.3f));
        barThumb.pixelsPerUnitMultiplier = 32f / 5f;
        barThumb.raycastTarget = false;
        barThumb.rectTransform.anchorMin = new Vector2(1f, 0f); barThumb.rectTransform.anchorMax = new Vector2(1f, 1f);
        barThumb.rectTransform.pivot = new Vector2(1f, 0.5f);
        barThumb.rectTransform.sizeDelta = new Vector2(10f, 0f);
        barThumb.rectTransform.anchoredPosition = new Vector2(-8f, 0f);
        var bar = gridBarRt.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        bar.transition = Selectable.Transition.None;
        bar.direction = Scrollbar.Direction.BottomToTop;
        var nav = bar.navigation; nav.mode = Navigation.Mode.None; bar.navigation = nav;
        grid.verticalScrollbar = bar;
        grid.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        var held = gridBarRt.gameObject.AddComponent<BandInput>();
        held.down = () => { barHeld = true; scrollAnim = false; HideHint(); };
        held.up = () => barHeld = false;
    }

    Card MakeCard(int i)
    {
        CubeSkin sk = catalog.skins[i];
        var c = new Card();
        c.frame = MainMenuController.NewImage(gridContent, "Card " + sk.id, MenuIcons.Pill, TileFill);
        c.rt = c.frame.rectTransform;
        c.rt.anchorMin = c.rt.anchorMax = new Vector2(0f, 1f);
        c.rt.pivot = new Vector2(0.5f, 0.5f);
        int idx = i;
        var input = c.frame.gameObject.AddComponent<BandInput>();
        input.down = () => { c.pressed = true; cardsMoving = true; };
        input.up = () => { if (c.pressed) { c.pressed = false; cardsMoving = true; } };
        input.click = () => TapCard(idx);

        // portrait window (rounded, rarity tinted): a soft pool of the rarity colour, then the icon render cropped by its uv rect
        c.window = MainMenuController.NewImage(c.rt, "Window", MenuIcons.Pill, Color.Lerp(TileDim, sk.RarityColor, 0.22f));
        c.window.raycastTarget = false;
        c.floor = MainMenuController.NewImage(c.window.rectTransform, "Floor", MenuIcons.SoftPill, WithAlpha(Color.Lerp(sk.RarityColor, Color.white, 0.2f), 0.32f));
        c.floor.raycastTarget = false;
        c.icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        c.icon.transform.SetParent(c.window.rectTransform, false);
        c.icon.texture = icons[i];
        c.icon.raycastTarget = false;
        MainMenuController.Stretch(c.icon.rectTransform);

        c.ring = MainMenuController.NewImage(c.rt, "Ring", MenuIcons.Ring, WithAlpha(sk.RarityColor, 0.55f));
        MainMenuController.Stretch(c.ring.rectTransform);
        c.ring.raycastTarget = false;
        c.sel = MainMenuController.NewImage(c.rt, "Selected", MenuIcons.Ring, Color.white);
        MainMenuController.Stretch(c.sel.rectTransform);
        c.sel.rectTransform.offsetMin = new Vector2(-5f, -5f); c.sel.rectTransform.offsetMax = new Vector2(5f, 5f);
        c.sel.raycastTarget = false;
        c.sel.gameObject.SetActive(false);

        c.name = menu.NewText(c.rt, "Name", menu.BodyFont, 25f, Color.white, TextAlignmentOptions.Center);
        c.name.text = sk.displayName.ToUpperInvariant();
        c.name.enableAutoSizing = true;

        // the price tag: coin / diamond / video + amount, or OWNED / EQUIPPED
        c.tag = MainMenuController.NewImage(c.rt, "Tag", MenuIcons.Pill, TagDark);
        c.tag.raycastTarget = false;
        // savings: a gold line under the price, as long as the wallet is toward it (gold TAGS stay for "buy now")
        c.fill = MainMenuController.NewImage(c.tag.rectTransform, "Saved", MenuIcons.Pill, menu.good);
        c.fill.raycastTarget = false;
        c.coin = MainMenuController.NewImage(c.tag.rectTransform, "Icon", MenuIcons.Coin, Color.white);
        c.coin.raycastTarget = false;
        c.coin.preserveAspect = true;
        c.price = menu.NewText(c.tag.rectTransform, "Label", menu.TitleFont, 28f, Color.white, TextAlignmentOptions.Center);
        c.price.characterSpacing = 1f;
        c.spark = MainMenuController.NewImage(c.tag.rectTransform, "Spark", ChallengeIcons.Sparkle, Color.white);
        c.spark.raycastTarget = false;
        c.spark.gameObject.SetActive(false);

        // corner badge on the window: a green check (equipped) or a lock (not yet)
        c.badge = MainMenuController.NewImage(c.rt, "Badge", MenuIcons.Round, Green);
        c.badge.raycastTarget = false;
        c.badgeRt = c.badge.rectTransform;
        c.badgeIcon = MainMenuController.NewImage(c.badgeRt, "Icon", ChallengeIcons.Check, Color.white);
        c.badgeIcon.raycastTarget = false;

        // booster chip, top left of the window: "x1.5" in gold (cyan with a gem when the character also pays diamonds)
        string perk = SkinPerks.Label(sk.id);
        if (perk.Length > 0 || sk.GivesDiamonds)
        {
            bool gems = sk.GivesDiamonds;
            Image chip = MainMenuController.NewImage(c.rt, "Perk", MenuIcons.Pill, gems ? ChUI.Cyan : menu.good);
            chip.pixelsPerUnitMultiplier = 32f / 18f;
            chip.raycastTarget = false;
            c.perkRt = chip.rectTransform;
            c.perkText = menu.NewText(c.perkRt, "Label", menu.TitleFont, 24f, Ink, TextAlignmentOptions.Left);
            c.perkText.text = perk.Length > 0 ? perk : "+";
            c.perkText.ForceMeshUpdate();
            float w = c.perkText.preferredWidth;
            float iconW = gems ? 28f : 0f;
            MainMenuController.Place(c.perkText.rectTransform, new Vector2(0f, 0.5f), new Vector2(11f, 1f), new Vector2(w + 4f, 36f), new Vector2(0f, 0.5f));
            if (gems)
            {
                Image g = MainMenuController.NewImage(c.perkRt, "Gem", ChUI.Gem, Color.white);
                g.preserveAspect = true;
                g.raycastTarget = false;
                MainMenuController.Place(g.rectTransform, new Vector2(0f, 0.5f), new Vector2(11f + w + 3f, 0f), new Vector2(26f, 26f), new Vector2(0f, 0.5f));
            }
            c.perkRt.sizeDelta = new Vector2(11f + w + 5f + iconW + 9f, 36f);
        }
        return c;
    }

    // ------------------------------------------------------------------ layout

    static Rect SafeNorm()
    {
        if (SafeArea.debugNormalized.width > 0f) return SafeArea.debugNormalized;
        if (Screen.width <= 0 || Screen.height <= 0) return new Rect(0f, 0f, 1f, 1f);
        Rect r = Screen.safeArea;
        return new Rect(r.x / Screen.width, r.y / Screen.height, r.width / Screen.width, r.height / Screen.height);
    }

    bool NeedsLayout()
    {
        Vector2 s = ((RectTransform)menu.Canvas.transform).rect.size;
        return s != laidFor || SafeNorm() != laidSafe;
    }

    static void SetRect(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // Phones: 4 a row (3 on small phones - SE, mini - so the cells stay big under a thumb); tablets upright 5; landscape 4-6.
    int ColumnsFor(float usable)
    {
        if (DebugColumns > 0) return DebugColumns;
        if (wideLayout) return Mathf.Clamp(Mathf.FloorToInt((usable + CellGap) / (250f + CellGap)), 4, 6);
        if (usable >= 1120f) return 5;
        float dpi = Screen.dpi;
        float inches = dpi > 1f ? Mathf.Min(Screen.width, Screen.height) / dpi : 3f;
        return inches < 2.45f ? 3 : 4;
    }

    void Layout()
    {
        var canvasRt = (RectTransform)menu.Canvas.transform;
        float W = canvasRt.rect.width, H = canvasRt.rect.height;
        if (W < 10f || H < 10f) return;
        Rect sn = SafeNorm();
        laidFor = new Vector2(W, H);
        laidSafe = sn;
        float T = (1f - sn.yMax) * H, B = sn.yMin * H, L = sn.xMin * W, R = (1f - sn.xMax) * W;
        float m = menu.margin;
        topInset = T;
        wideLayout = W > H * 1.05f;

        // header: back at the top left, coins (and diamonds to their left) at the top right
        MainMenuController.Place(backRt, new Vector2(0f, 1f), new Vector2(L + m, -T - 26f), new Vector2(104f, 104f), new Vector2(0f, 1f));
        MainMenuController.Place(coinPillRt, new Vector2(1f, 1f), new Vector2(-R - m, -T - 34f), coinPillRt.sizeDelta, new Vector2(1f, 1f));
        if (gemPillRt != null)
            MainMenuController.Place(gemPillRt, new Vector2(1f, 1f), new Vector2(-R - m - coinPillRt.sizeDelta.x - 14f, -T - 34f), gemPillRt.sizeDelta, new Vector2(1f, 1f));
        topFadeRt.offsetMin = new Vector2(0f, -(T + 400f));
        topFadeRt.offsetMax = Vector2.zero;

        float gridW;
        if (!wideLayout)
        {
            // the showroom takes the top half, the sheet the rest (reaching under the home bar)
            float previewH = Mathf.Clamp((H - T - B) * 0.5f, 760f, 1060f);
            float sheetTop = H - T - previewH;
            stageX = 0f; stageW = W; columnW = W;
            stageBottom = sheetTop - 80f;   // the stage runs on under the sheet's rounded corners
            primaryPos = new Vector2(0f, sheetTop + 26f);
            SetRect(sheetRt, 0f, -220f, W, sheetTop + 220f);
            sheetShadowRt.anchorMin = sheetShadowRt.anchorMax = Vector2.zero; sheetShadowRt.pivot = Vector2.zero;
            sheetShadowRt.anchoredPosition = new Vector2(-40f, -220f);
            sheetShadowRt.sizeDelta = new Vector2(W + 80f, sheetTop + 220f + 30f);
            sheetLip.gameObject.SetActive(true);
            gridVp.offsetMin = new Vector2(L, 220f);
            gridVp.offsetMax = new Vector2(-R, -SheetHead - HeadExtra);
            gridW = W - L - R;
            gridInset = B;
        }
        else
        {
            // landscape (tablets): the showroom on the left, the grid on a card on the right
            columnW = Mathf.Clamp(W * 0.42f, 820f, 1120f) + L;
            stageX = 0f; stageW = columnW;
            stageBottom = 0f;
            primaryPos = new Vector2(0f, B + 40f);
            float sx = columnW, sy = B + 24f, st = H - T - 150f, sw = W - R - m - sx;
            SetRect(sheetRt, sx, sy, sw, st - sy);
            SetRect(sheetShadowRt, sx - 28f, sy - 28f, sw + 56f, st - sy + 56f);
            sheetLip.gameObject.SetActive(false);
            gridVp.offsetMin = new Vector2(0f, 14f);
            gridVp.offsetMax = new Vector2(0f, -SheetHead - HeadExtra);
            gridW = sw;
            gridInset = 0f;
        }
        stageH = H - stageBottom;
        SetRect(stageImage.rectTransform, stageX, stageBottom, stageW, stageH);
        SetRect(dimImage.rectTransform, stageX, stageBottom, stageW, stageH);
        SetRect(flashImage.rectTransform, stageX, stageBottom, stageW, stageH);

        // the column: texts at the top, the big button at the bottom
        SetRect(column, 0f, 0f, columnW, H);
        float textW = Mathf.Min(columnW - 2f * m - 40f, 1000f);
        MainMenuController.Place(nameText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -T - 136f), new Vector2(textW, 86f), new Vector2(0.5f, 1f));
        MainMenuController.Place(tagText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -T - 276f), new Vector2(textW, 40f), new Vector2(0.5f, 1f));
        MainMenuController.Place(primaryRt, new Vector2(0.5f, 0f), primaryPos, new Vector2(PrimaryW, PrimaryH), new Vector2(0.5f, 0f));
        primaryHome = primaryPos;
        PlacePrimary();
        MainMenuController.Place(hintRt, new Vector2(0.5f, 0f), new Vector2(0f, primaryPos.y + PrimaryH + 16f), new Vector2(textW, 36f), new Vector2(0.5f, 0f));
        RefreshChips();

        // the free area around the character (stage space: from the stage's bottom edge up)
        freeTop = H - T - TextBlock - stageBottom;
        freeBottom = primaryPos.y + PrimaryH + 12f - stageBottom;
        SetRect(stageHitRt, stageX, stageBottom + freeBottom, stageW, Mathf.Max(10f, freeTop - freeBottom));
        toastBase = new Vector2(stageX + stageW * 0.5f, stageBottom + (freeTop + freeBottom) * 0.5f + 30f);
        toastRt.sizeDelta = new Vector2(Mathf.Min(1000f, stageW - 40f), 130f);
        toastRt.anchoredPosition = toastBase;

        // the sheet's head: the goal strip
        float headL = wideLayout ? GridPad : L + GridPad, headR = wideLayout ? GridPad : R + GridPad, headTop = wideLayout ? 18f : 30f;
        LayoutTabs(headL, headR, headTop);
        goalRt.offsetMin = new Vector2(headL, -headTop - HeadExtra - GoalH);
        goalRt.offsetMax = new Vector2(-headR, -headTop - HeadExtra);

        // the grid
        float usable = gridW - 2f * GridPad;
        cols = ColumnsFor(usable);
        cellW = Mathf.Floor((usable - (cols - 1) * CellGap) / cols);
        float s = cellW / 230f;
        cellH = Mathf.Round(8f * s + WindowAspect * (cellW - 16f * s) + 98f * s);
        gridPadX = (gridW - (cols * cellW + (cols - 1) * CellGap)) * 0.5f;
        gridBottomPad = gridInset + 40f;
        int rows = (VisibleCount + cols - 1) / cols;
        gridContent.sizeDelta = new Vector2(0f, GridTopPad + rows * cellH + Mathf.Max(0, rows - 1) * CellGap + gridBottomPad);
        for (int i = 0; i < cards.Count; i++) LayoutCard(cards[i], i);
        gridBarRt.offsetMin = new Vector2(-46f, gridInset + 16f);
        gridBarRt.offsetMax = new Vector2(0f, -6f);

        if (open) { EnsureStageRT(); RefreshAllCards(); }
    }

    Vector2 CellHome(int i)
    {
        int slot = Mathf.Max(0, SlotOf(i));
        int col = slot % cols, row = slot / cols;
        return new Vector2(gridPadX + col * (cellW + CellGap) + cellW * 0.5f, -(GridTopPad + row * (cellH + CellGap) + cellH * 0.5f));
    }

    void LayoutCard(Card c, int i)
    {
        float s = cellW / 230f, pad = 8f * s;
        c.rt.sizeDelta = new Vector2(cellW, cellH);
        c.rt.anchoredPosition = CellHome(i);
        c.frame.pixelsPerUnitMultiplier = 32f / (30f * s);
        c.ring.pixelsPerUnitMultiplier = 32f / (30f * s);
        c.sel.pixelsPerUnitMultiplier = 32f / (34f * s);
        float ww = cellW - 2f * pad, wh = Mathf.Round(ww * WindowAspect);
        MainMenuController.Place(c.window.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -pad), new Vector2(ww, wh), new Vector2(0.5f, 1f));
        c.window.pixelsPerUnitMultiplier = 32f / (22f * s);
        // the 256 px icon at 1.07x the window's width, its centre a touch below the window's (as the old shelf framed it)
        float uw = 1f / 1.07f, vh = uw * wh / ww, vc = 0.519f;
        c.icon.uvRect = new Rect((1f - uw) * 0.5f, vc - vh * 0.5f, uw, vh);
        MainMenuController.Place(c.floor.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, wh * 0.1f), new Vector2(ww * 0.86f, wh * 0.3f), new Vector2(0.5f, 0.5f));
        float tagH = Mathf.Round(44f * s);
        MainMenuController.Place(c.tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f * s), new Vector2(cellW - 20f * s, tagH), new Vector2(0.5f, 0f));
        c.tag.pixelsPerUnitMultiplier = 32f / (tagH * 0.5f);
        c.fill.pixelsPerUnitMultiplier = 32f / (2.5f * s);
        MainMenuController.Place(c.spark.rectTransform, new Vector2(1f, 1f), new Vector2(-6f * s, -4f * s), new Vector2(30f * s, 30f * s), new Vector2(0.5f, 0.5f));
        MainMenuController.Place(c.name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f * s + tagH + 4f * s), new Vector2(cellW - 14f * s, 34f * s), new Vector2(0.5f, 0f));
        c.name.fontSizeMax = 25f * s; c.name.fontSizeMin = 14f * s;
        float bd = Mathf.Round(40f * s);
        MainMenuController.Place(c.badgeRt, new Vector2(1f, 1f), new Vector2(-pad - 6f * s, -pad - 6f * s), new Vector2(bd, bd), new Vector2(1f, 1f));
        if (c.perkRt != null)
        {
            MainMenuController.Place(c.perkRt, new Vector2(0f, 1f), new Vector2(pad + 6f * s, -pad - 6f * s), c.perkRt.sizeDelta, new Vector2(0f, 1f));
            c.perkRt.localScale = new Vector3(0.92f * s, 0.92f * s, 1f);
        }
        c.sc = c.shown = 1f;
        c.rt.localScale = Vector3.one;
    }

    // the rarity chip and the booster chip, centred together under the name
    void RefreshChips()
    {
        if (rarityChip == null || perkRimRt == null) return;
        bool perk = perkRimRt.gameObject.activeSelf;
        float rw = rarityChip.sizeDelta.x, pw = perk ? perkRimRt.sizeDelta.x : 0f, gap = perk ? 14f : 0f;
        float x0 = -(rw + gap + pw) * 0.5f, y = -topInset - 218f;
        MainMenuController.Place(rarityChip, new Vector2(0.5f, 1f), new Vector2(x0 + rw * 0.5f, y), new Vector2(rw, 50f), new Vector2(0.5f, 1f));
        if (perk) MainMenuController.Place(perkRimRt, new Vector2(0.5f, 1f), new Vector2(x0 + rw + gap + pw * 0.5f, y), new Vector2(pw, 50f), new Vector2(0.5f, 1f));
    }

    // ------------------------------------------------------------------ cells

    void RefreshAllCards() { for (int i = 0; i < cards.Count; i++) RefreshCard(i); RefreshGoal(); }

    void RefreshCard(int i)
    {
        if (i < 0 || i >= cards.Count) return;
        CubeSkin sk = catalog.skins[i];
        Card c = cards[i];
        float s = cellW / 230f;
        bool owned = OwnsSkin(sk.id), equipped = SaveSystem.EquippedSkin == sk.id;
        bool mystery = !owned && IsRescue(sk);
        c.icon.color = mystery ? MysteryInk : Color.white;
        c.name.text = mystery ? "???" : sk.displayName.ToUpperInvariant();
        if (mystery) { RefreshRescueCard(c, sk, s, i); return; }
        bool video = !owned && IsVideoSkin(sk);
        bool afford = !owned && !video && CanAfford(sk);
        bool reach = owned || afford || video;
        c.frame.color = equipped ? EquippedFill : reach ? TileFill : TileDim;
        c.name.color = reach ? Color.white : new Color(1f, 1f, 1f, 0.78f);   // locked ones stay desirable: full colour art, a soft name

        // the tag: gold = you can buy it now, cyan = diamonds you have, green = free with videos, dark = not yet
        string label;
        Color tagCol, textCol, iconCol = Color.white;
        Sprite icon = CurrencyIcon(sk);
        float fs = 28f * s;
        bool showIcon = true;
        if (equipped) { label = "EQUIPPED"; tagCol = Green; textCol = AdStyle.GreenInk; showIcon = false; fs = 21f * s; }
        else if (owned) { label = "OWNED"; tagCol = Slate; textCol = new Color(1f, 1f, 1f, 0.85f); showIcon = false; fs = 21f * s; }
        else if (video)
        {
            int need = AdRewards.VideosNeeded(sk.id), have = AdRewards.VideosWatched(sk.id);
            label = have > 0 ? have + "/" + need : "FREE";
            tagCol = AdStyle.Green; textCol = Color.white; icon = AdIcons.Video;
            fs = 26f * s;
        }
        else if (afford) { label = ShortPrice(Cost(sk)); tagCol = ForGems(sk) ? ChUI.Cyan : menu.good; textCol = Ink; }
        else { label = ShortPrice(Cost(sk)); tagCol = TagDark; textCol = new Color(1f, 1f, 1f, 0.72f); iconCol = new Color(1f, 1f, 1f, 0.75f); }
        c.tag.color = tagCol;
        c.price.text = label;
        c.price.color = textCol;
        c.price.fontSize = fs;
        c.price.characterSpacing = showIcon ? 1f : 4f;
        c.coin.gameObject.SetActive(showIcon);
        c.spark.gameObject.SetActive(afford);
        float tagW = c.tag.rectTransform.sizeDelta.x, tagH = c.tag.rectTransform.sizeDelta.y;
        bool saving = !reach && Cost(sk) > 0;
        float saved = saving ? Mathf.Clamp01(Wallet(sk) / (float)Cost(sk)) : 0f;
        c.fill.gameObject.SetActive(saving && saved > 0.02f);
        if (saving)
        {
            float lw = tagW - 30f * s;
            MainMenuController.Place(c.fill.rectTransform, Vector2.zero, new Vector2(15f * s, 4f * s), new Vector2(Mathf.Max(5f * s, lw * saved), 5f * s), Vector2.zero);
            c.fill.color = new Color(1f, 0.79f, 0.27f, Mathf.Lerp(0.55f, 1f, saved));
        }
        if (showIcon)
        {
            // icon + amount centred as one group
            c.coin.sprite = icon;
            c.coin.color = iconCol;
            float ic = Mathf.Round(30f * s), gap = 6f * s;
            c.price.ForceMeshUpdate();
            float w = c.price.preferredWidth, total = ic + gap + w;
            MainMenuController.Place(c.coin.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-total * 0.5f + ic * 0.5f, saving ? 2f * s : 0f), new Vector2(ic, ic), new Vector2(0.5f, 0.5f));
            MainMenuController.Place(c.price.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((ic + gap) * 0.5f, saving ? 1f + 2f * s : 1f), new Vector2(tagW, tagH), new Vector2(0.5f, 0.5f));
        }
        else MainMenuController.Place(c.price.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(tagW, tagH), new Vector2(0.5f, 0.5f));

        // the corner badge: a green check on the equipped one, a small lock on the ones still out of reach
        bool lockBadge = !reach && sk.id != PinnedGoal;   // the pinned goal wears the target instead (RefreshGoal)
        c.badge.gameObject.SetActive(equipped || lockBadge);
        float bd = c.badgeRt.sizeDelta.x;
        if (equipped)
        {
            c.badge.color = Green;
            c.badgeIcon.sprite = ChallengeIcons.Check; c.badgeIcon.color = Color.white;
            MainMenuController.Place(c.badgeIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(bd * 0.72f, bd * 0.72f), new Vector2(0.5f, 0.5f));
        }
        else if (lockBadge)
        {
            c.badge.color = new Color(0.06f, 0.07f, 0.14f, 0.85f);
            c.badgeIcon.sprite = MenuIcons.Lock; c.badgeIcon.color = new Color(1f, 1f, 1f, 0.85f);
            MainMenuController.Place(c.badgeIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(bd * 0.56f, bd * 0.56f), new Vector2(0.5f, 0.5f));
        }
        c.sel.gameObject.SetActive(i == selected);
        c.sel.color = equipped ? Color.Lerp(Green, Color.white, 0.35f) : Color.white;
    }

    static string ShortPrice(int p) => p >= 10000 ? (p % 1000 == 0 ? (p / 1000) + "K" : (p / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "K")
                                                  : p.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    static string Full(int p) => p.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    void TapCard(int i)
    {
        if (busy || i < 0 || i >= cards.Count) return;
        cards[i].punch = 1f;
        cardsMoving = true;
        HideHint();
        if (i == selected)
        {
            // a second tap on an owned character puts it on
            CubeSkin sk = catalog.skins[i];
            if (OwnsSkin(sk.id) && SaveSystem.EquippedSkin != sk.id) { EquipSelected(sk, true); return; }
            punch = 1f;
            MenuFeedback.Selection();
            return;
        }
        Select(i);
        EnsureVisible(i);
    }

    // Scrolls just enough that cell i is fully in view (above the home bar).
    void EnsureVisible(int i)
    {
        if (i < 0 || i >= cards.Count) return;
        float top = GridTopPad + (Mathf.Max(0, SlotOf(i)) / cols) * (cellH + CellGap) - 12f, bottom = top + cellH + 24f;
        float y = gridContent.anchoredPosition.y, view = gridVp.rect.height - gridInset;
        float maxY = Mathf.Max(0f, gridContent.rect.height - gridVp.rect.height);
        float target = y;
        if (top < y) target = top;
        else if (bottom > y + view) target = bottom - view;
        target = Mathf.Clamp(target, 0f, maxY);
        if (Mathf.Abs(target - y) < 1f) return;
        grid.StopMovement();
        scrollTarget = target;
        scrollAnim = true;
    }

    // Opening: cell i's row a third of the way down the grid.
    void ScrollToCell(int i)
    {
        float top = GridTopPad + (Mathf.Max(0, SlotOf(i)) / cols) * (cellH + CellGap);
        float maxY = Mathf.Max(0f, gridContent.rect.height - gridVp.rect.height);
        float y = Mathf.Clamp(top - (gridVp.rect.height - gridInset - cellH) * 0.3f, 0f, maxY);
        grid.StopMovement();
        scrollAnim = false;
        gridContent.anchoredPosition = new Vector2(gridContent.anchoredPosition.x, y);
    }

    // Opening: the cells in view pop in row by row.
    void StartAppear()
    {
        float y = gridContent.anchoredPosition.y, view = gridVp.rect.height;
        int first = Mathf.Max(0, Mathf.FloorToInt((y - GridTopPad) / (cellH + CellGap)));
        int last = Mathf.FloorToInt((y + view) / (cellH + CellGap));
        for (int i = 0; i < cards.Count; i++)
        {
            int slot = SlotOf(i);
            if (slot < 0) { cards[i].delay = -1f; continue; }
            int row = slot / cols, col = slot % cols;
            cards[i].delay = row >= first && row <= last ? 0.08f + (row - first) * 0.06f + col * 0.035f : -1f;
            if (cards[i].delay >= 0f) { cards[i].sc = cards[i].shown = 0f; cards[i].rt.localScale = Vector3.zero; }
        }
        appearT = 0f;
        cardsMoving = true;
    }

    // Per frame while open: the gentle scroll, the cells' pops / presses / lift, the bar.
    void TickGrid(float dt)
    {
        if (scrollAnim)
        {
            if (gridDragging || barHeld) scrollAnim = false;
            else
            {
                Vector2 p = gridContent.anchoredPosition;
                p.y = Mathf.Lerp(p.y, scrollTarget, 1f - Mathf.Exp(-dt * 12f));
                if (Mathf.Abs(p.y - scrollTarget) < 0.5f) { p.y = scrollTarget; scrollAnim = false; }
                gridContent.anchoredPosition = p;
            }
        }

        if (appearT >= 0f) appearT += dt;
        if (cardsMoving)
        {
            bool moving = false;
            for (int i = 0; i < cards.Count; i++)
            {
                Card c = cards[i];
                float target = 1f;
                bool popping = false;
                if (appearT >= 0f && c.delay >= 0f)
                {
                    float k = (appearT - c.delay) / 0.34f;
                    if (k < 1f) { popping = true; moving = true; target = k <= 0f ? 0f : Mathf.LerpUnclamped(0f, 1f, AdStyle.Back(k)); }
                    else c.delay = -1f;
                }
                if (c.punch > 0f) { c.punch = Mathf.Max(0f, c.punch - dt * 4.5f); moving = true; }
                if (!popping)
                {
                    target = (c.pressed ? 0.94f : 1f) * (i == selected ? 1.03f : 1f) * (1f + 0.08f * Mathf.Sin(c.punch * Mathf.PI));
                    c.sc = Mathf.Lerp(c.sc, target, 1f - Mathf.Exp(-dt * 24f));
                    if (Mathf.Abs(c.sc - target) < 0.0015f) c.sc = target; else moving = true;
                }
                else c.sc = target;
                if (c.sc != c.shown) { c.shown = c.sc; c.rt.localScale = new Vector3(c.sc, c.sc, 1f); }
            }
            cardsMoving = moving;
            if (!moving) appearT = -1f;
        }

        // the bar: faint at rest, brighter while the grid moves or the thumb is held
        float want = barHeld ? 0.9f : gridDragging || grid.velocity.sqrMagnitude > 400f || scrollAnim ? 0.55f : 0.3f;
        float a = barAlpha < 0f ? want : Mathf.MoveTowards(barAlpha, want, dt * 3f);
        if (Mathf.Abs(a - barAlpha) > 0.004f)
        {
            barAlpha = a;
            barThumb.color = new Color(1f, 1f, 1f, a);
            float w = barHeld ? 16f : 10f;
            if (barThumb.rectTransform.sizeDelta.x != w) barThumb.rectTransform.sizeDelta = new Vector2(w, 0f);
        }
    }

    // ------------------------------------------------------------------ the big button

    void RefreshPrimary()
    {
        if (selected < 0) return;
        CubeSkin sk = catalog.skins[selected];
        bool owned = OwnsSkin(sk.id), equipped = SaveSystem.EquippedSkin == sk.id;
        primaryCoin.gameObject.SetActive(false);
        primaryTrack.gameObject.SetActive(false);
        primarySub.gameObject.SetActive(false);
        primaryLabel.rectTransform.offsetMin = Vector2.zero;
        primaryLabel.rectTransform.offsetMax = Vector2.zero;
        primaryLabel.fontSize = 56f;
        primaryCoin.sprite = CurrencyIcon(sk);
        primaryCoin.preserveAspect = true;
        HideSkinAd();
        if (!owned && IsRescue(sk)) { PrimaryForRescue(sk); RefreshPin(); return; }
        if (equipped)
        {
            primaryImg.color = GreenDark; primaryLabel.color = Green; primaryLabel.text = "EQUIPPED";
            primaryCoin.gameObject.SetActive(false);
        }
        else if (owned) { primaryImg.color = Color.white; primaryLabel.color = Ink; primaryLabel.text = "EQUIP"; }
        else if (IsVideoSkin(sk)) PrimaryForVideo(sk);
        else if (CanAfford(sk))
        {
            primaryImg.color = ForGems(sk) ? ChUI.Cyan : menu.good; primaryLabel.color = Ink;
            // "UNLOCK FOR" over (coin) 2,000, the coin and the number centred as one group
            primarySub.gameObject.SetActive(true);
            primarySub.text = "UNLOCK FOR";
            primarySub.color = new Color(Ink.r, Ink.g, Ink.b, 0.72f);
            primaryLabel.fontSize = 52f;
            primaryLabel.SetText(Full(Cost(sk)));
            primaryLabel.ForceMeshUpdate();
            float w = primaryLabel.preferredWidth, total = 54f + 12f + w;
            primaryLabel.rectTransform.offsetMin = new Vector2(54f + 12f, 0f);
            primaryLabel.rectTransform.offsetMax = new Vector2(0f, -28f);
            primaryCoin.rectTransform.sizeDelta = new Vector2(54f, 54f);
            primaryCoin.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + 27f, -14f);
            primaryCoin.gameObject.SetActive(true);
        }
        else
        {
            // a savings bar: how far the wallet is toward this one
            primaryImg.color = Slate;
            primaryLabel.color = Color.white;
            primaryLabel.fontSize = ForGems(sk) ? 34f : 38f;
            primaryLabel.SetText("NEED " + Full(Cost(sk) - Wallet(sk)) + (ForGems(sk) ? " DIAMONDS" : " MORE"));
            primaryLabel.rectTransform.offsetMin = new Vector2(0f, 30f);
            primaryLabel.rectTransform.offsetMax = new Vector2(0f, -24f);
            primaryTrack.gameObject.SetActive(true);
            float k = Cost(sk) > 0 ? Mathf.Clamp01(Wallet(sk) / (float)Cost(sk)) : 1f;
            primaryFill.sizeDelta = new Vector2(Mathf.Max(12f, 440f * k), 0f);
            // what the coins are for: how far along, and where more come from
            primarySub.gameObject.SetActive(true);
            primarySub.color = new Color(1f, 1f, 1f, 0.62f);
            primarySub.text = Mathf.FloorToInt(k * 100f) + "% SAVED   ·   " + (ForGems(sk) ? "DAILY + CHALLENGES" : "KEEP RUNNING!");
        }
        RefreshPin();
    }

    // The booster chip: what this character pays at the end of every run.
    void RefreshPerk(CubeSkin sk)
    {
        bool coins = sk.CoinMultiplier > 1f, gems = sk.GivesDiamonds;
        perkRimRt.gameObject.SetActive(coins || gems);
        if (!coins && !gems) return;
        perkCoin.gameObject.SetActive(coins);
        float x = 14f;
        if (coins)
        {
            perkCoin.rectTransform.anchoredPosition = new Vector2(x, 0f);
            x += 34f + 10f;
            perkText.gameObject.SetActive(true);
            perkText.text = "<color=#FFCB45>" + SkinPerks.Label(sk.id) + "</color> COINS EVERY RUN";
            perkText.ForceMeshUpdate();
            perkText.rectTransform.anchoredPosition = new Vector2(x, 1f);
            x += perkText.preferredWidth + 16f;
        }
        else perkText.gameObject.SetActive(false);
        perkGem.gameObject.SetActive(gems);
        perkGemText.gameObject.SetActive(gems);
        if (gems)
        {
            perkGemText.text = coins ? "+ DIAMONDS" : "DIAMONDS EVERY RUN";
            perkGemText.ForceMeshUpdate();
            perkGem.rectTransform.anchoredPosition = new Vector2(x, 0f);
            x += 34f + 8f;
            perkGemText.rectTransform.anchoredPosition = new Vector2(x, 1f);
            x += perkGemText.preferredWidth;
        }
        perkRimRt.sizeDelta = new Vector2(x + 20f, 50f);
        perkRimRt.localScale = Vector3.one;
        perkPop = 1f;
    }

    void RefreshCollection()
    {
        int have = 0, all = 0;
        for (int i = 0; i < catalog.skins.Count; i++)
            if (catalog.skins[i] != null && !IsRescue(catalog.skins[i])) { all++; if (OwnsSkin(catalog.skins[i].id)) have++; }
        collectText.SetText("<color=#FFFFFFE0>" + have + "</color> / " + all + " OWNED");
        RefreshTabs();
        RefreshRescueBanner();
    }

    void Select(int i)
    {
        if (i == selected || i < 0 || i >= cards.Count) return;
        int old = selected;
        selected = i;
        if (old >= 0 && old < cards.Count) cards[old].sel.gameObject.SetActive(false);
        RefreshCard(i);
        cardsMoving = true;
        CubeSkin sk = catalog.skins[i];
        nameText.text = sk.displayName.ToUpperInvariant();
        rarityText.text = sk.rarity.ToString().ToUpperInvariant();
        rarityImg.color = sk.RarityColor;
        if (sk.id == CurveLevel.Quest.CurveQuest.SuperRare) { rarityText.text = "SUPER RARE"; rarityImg.color = SuperRareCol; }
        rarityText.ForceMeshUpdate();
        rarityChip.sizeDelta = new Vector2(rarityText.preferredWidth + 48f, 50f);
        tagText.text = sk.tagline;
        RefreshPerk(sk);
        RefreshChips();
        ShowSkin(sk);
        ApplyMystery(sk);
        RefreshPrimary();
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiTap, 0.6f);
    }

    // tests (ShopGridShots)
    /// <summary>Tests: cells and buttons read the real purchases, not the debug ALL SKINS unlock (no save is touched).</summary>
    public static bool DebugRealOwnership;
    static bool OwnsSkin(string id) => DebugRealOwnership ? SaveSystem.ReallyOwns(id) : SaveSystem.Owns(id);
    public int DebugCellCount => cards.Count;
    public int DebugColumnsNow => cols;
    public void DebugTap(int i) => TapCard(i);
    public void DebugPinSelected() => TogglePin();
    public void DebugScroll(float normalized) { scrollAnim = false; grid.StopMovement(); grid.verticalNormalizedPosition = normalized; }
    public void DebugRelayout() { Layout(); ResetView(true); if (selected >= 0) EnsureVisible(selected); }

    /// <summary>Selects cell i and scrolls it into view (tests, the video-character probe).</summary>
    void SnapTo(int i)
    {
        Select(i);
        EnsureVisible(i);
    }

    void HideHint() { if (hintT > 0.6f) hintT = 0.6f; }

    // ------------------------------------------------------------------ open / close

    public void Open()
    {
        if (open || menu.Launching) return;
        open = true;
        RenderAllIcons();   // any card icon the idle fill has not reached yet
        tab = IsRescue(catalog.Find(SaveSystem.EquippedSkin)) ? 1 : 0;   // a rescued character on: open on its tab
        RebuildOrder();
        ApplyTabVisibility();
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        Layout();           // the canvas / safe area may have changed since the last visit (rotation, fold)
        EnsureStageRT();
        stageCam.enabled = true;
        menu.Suspended = true;
        int eq = catalog.IndexOf(SaveSystem.EquippedSkin);
        if (selected >= 0 && selected < cards.Count) cards[selected].sel.gameObject.SetActive(false);
        selected = -1;
        Select(eq);
        RefreshAllCards();
        ScrollToCell(eq);
        StartAppear();
        RefreshCollection();
        ResetView(true);
        shownCoins = SaveSystem.Coins;
        hintT = 5f;
        StartCoroutine(Slide(true));
    }

    public void Close()
    {
        if (!open || busy) return;
        if (freeSheet != null) { CloseFreeCoins(); return; }
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiBack);
        StartCoroutine(Slide(false));
    }

    IEnumerator Slide(bool inward)
    {
        float w = ((RectTransform)menu.Canvas.transform).rect.width;
        for (float t = 0f; t < slideSeconds; t += Time.unscaledDeltaTime)
        {
            float k = Smooth(t / slideSeconds);
            float x = inward ? Mathf.Lerp(w, 0f, k) : Mathf.Lerp(0f, w, k);
            root.anchoredPosition = new Vector2(x, 0f);
            group.alpha = inward ? k : 1f - k;
            yield return null;
        }
        root.anchoredPosition = new Vector2(inward ? 0f : w, 0f);
        group.alpha = inward ? 1f : 0f;
        if (!inward)
        {
            open = false;
            stageCam.enabled = false;
            menu.Suspended = false;
            if (character != null) { Destroy(character); character = null; }
            if (attached != null) { Destroy(attached); attached = null; }
            root.gameObject.SetActive(false);
            // the showroom target (full screen, MSAA, depth: ~50-70 MB on a phone) is only needed while the shop is open:
            // give the GPU memory back to the menu / game; Open creates it again (EnsureStageRT)
            if (stageRT != null) stageRT.Release();
        }
    }

    void EnsureStageRT()
    {
        Rect r = ((RectTransform)menu.Canvas.transform).rect;
        float scale = Mathf.Min(1f, Screen.height / Mathf.Max(1f, r.height));   // never above the screen's own pixels
        // only the showroom's rect (the grid covers the rest): about half the old full-screen target
        float sw = stageW > 1f ? stageW : r.width, sh = stageH > 1f ? stageH : r.height;
        int w = Mathf.RoundToInt(sw * scale), h = Mathf.RoundToInt(sh * scale);
        if (stageRT != null && stageRT.width == w && stageRT.height == h)
        {
            if (!stageRT.IsCreated()) stageRT.Create();   // released when the shop last closed
            return;
        }
        if (stageRT != null) { stageRT.Release(); Destroy(stageRT); }
        stageRT = new RenderTexture(Mathf.Max(64, w), Mathf.Max(64, h), 24, RenderTextureFormat.ARGB32) { name = "ShopStageRT", antiAliasing = 2 };
        stageCam.targetTexture = stageRT;
        stageImage.texture = stageRT;
    }

    // ------------------------------------------------------------------ per frame

    void Update()
    {
        if (!open) { RenderPendingIcons(); return; }
        float dt = Time.unscaledDeltaTime;
        if (NeedsLayout()) { Layout(); ResetView(false); }
        UpdateStage(dt);
        TickGrid(dt);
        TickGoal(dt);
        TickTabs(dt);

        // coins: the number glides to the wallet (down while a purchase flies in)
        float target = SaveSystem.Coins;
        if (!busy) shownCoins = Mathf.MoveTowards(shownCoins, target, Mathf.Max(40f, Mathf.Abs(target - shownCoins) * 5f) * dt);
        int shown = Mathf.RoundToInt(shownCoins);
        if (shown != lastCoins) { lastCoins = shown; coinText.SetText(Full(shown)); }

        // the gesture hint fades after a few seconds or the first touch
        if (hintT > 0f) { hintT -= dt; hintGroup.alpha = Mathf.Clamp01(hintT / 0.6f) * Mathf.Clamp01((5f - hintT) / 0.4f); }
        else if (hintGroup.alpha != 0f) hintGroup.alpha = 0f;

        // the booster banner pops in on a change, then breathes
        if (perkRimRt.gameObject.activeSelf)
        {
            perkPop = Mathf.Max(0f, perkPop - dt * 3f);
            float ps = 1f + 0.14f * Mathf.Sin(perkPop * Mathf.PI) * perkPop + 0.015f * Mathf.Sin(stageTime * 3.4f);
            perkRimRt.localScale = new Vector3(ps, ps, 1f);
        }

        TickFreeCoins(dt);
        TickGems();
        // the BUY button breathes while it can be bought
        if (!busy && selected >= 0 && denyT <= 0f)
        {
            CubeSkin sk = catalog.skins[selected];
            bool buyable = !OwnsSkin(sk.id) && !IsRescue(sk) && (IsVideoSkin(sk) ? Ads.RewardedReady : CanAfford(sk));
            if (IsVideoSkin(sk) && !OwnsSkin(sk.id) && videoReadyShown != Ads.RewardedReady) RefreshPrimary();
            float b = buyable ? 1f + 0.025f * Mathf.Sin(stageTime * 5f) : 1f;
            primaryRt.localScale = new Vector3(b, b, 1f);
        }

        // denied tap: a red pulse and a shake on the button
        if (denyT > 0f)
        {
            denyT = Mathf.Max(0f, denyT - dt);
            float k = denyT / 0.45f;
            primaryImg.color = Color.Lerp(deniedFrom, menu.danger, Mathf.Sin(k * Mathf.PI));
            primaryRt.anchoredPosition = primaryPos + new Vector2(Mathf.Sin(denyT * 70f) * 16f * k, 0f);
            if (denyT <= 0f) RefreshPrimary();
        }
        if (reveal >= 0f)
        {
            reveal += dt;
            float k = Mathf.Clamp01(reveal / 1.1f);
            flashImage.color = WithAlpha(rarityFlash, (1f - k) * 0.85f);
            if (k >= 1f) reveal = -1f;
        }
        if (toastT >= 0f)
        {
            toastT += dt;
            float pop = toastT < 0.25f ? Mathf.Lerp(0.4f, 1.12f, Smooth(toastT / 0.25f)) : Mathf.Lerp(1.12f, 1f, Smooth((toastT - 0.25f) / 0.2f));
            toastRt.localScale = new Vector3(pop, pop, 1f);
            toastText.alpha = 1f - Smooth((toastT - 1.2f) / 0.4f);
            toastRt.anchoredPosition = toastBase + new Vector2(0f, 30f * Smooth((toastT - 1.2f) / 0.4f));
            if (toastT > 1.6f) { toastT = -1f; toastText.gameObject.SetActive(false); }
        }
    }

    void Toast(string s, Color c)
    {
        toastText.text = s;
        toastText.color = c;
        toastText.gameObject.SetActive(true);
        toastT = 0f;
    }

    // ------------------------------------------------------------------ buy / equip

    void OnPrimary()
    {
        if (busy || selected < 0) return;
        CubeSkin sk = catalog.skins[selected];
        if (SaveSystem.EquippedSkin == sk.id) { punch = 1f; MenuFeedback.Selection(); return; }
        if (OwnsSkin(sk.id)) { EquipSelected(sk, true); return; }
        if (IsRescue(sk)) { RescueTapped(sk); return; }
        if (IsVideoSkin(sk)) { WatchForSkin(sk); return; }
        if (!CanAfford(sk))
        {
            deniedFrom = Slate;
            denyT = 0.45f;
            MenuFeedback.Light();
            GameAudio.Play(Sfx.Deny);
            return;
        }
        StartCoroutine(Purchase(sk));
    }

    void EquipSelected(CubeSkin sk, bool toast)
    {
        SaveSystem.Equip(sk.id);
        punch = 1f;
        hopT = 0f;
        MenuFeedback.Light();
        GameAudio.Play(Sfx.Equip);
        if (toast) Toast("EQUIPPED!", Green);
        RefreshAllCards();
        RefreshPrimary();
        if (SaveSystem.EquippedSkin != appliedSkin) ApplyEquippedEverywhere();
    }

    IEnumerator Purchase(CubeSkin sk)
    {
        busy = true;
        primaryRt.localScale = Vector3.one;
        float from = SaveSystem.Coins;
        if (!Spend(sk)) { busy = false; yield break; }
        // granted in the same frame as the spend (one save write): the app killed during the ~1 s reveal below used to
        // keep the coins spent without the character. OnSaveChanged does not refresh the cards while busy.
        SaveSystem.GrantSkin(sk.id);
        float to = SaveSystem.Coins;
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.Buy);   // the coins tumble out
        HideHint();

        // coins fly from the counter into the character; the number counts down as they leave
        Vector2 start = FlightStart(sk);
        Vector2 end = SubjectOnScreen();
        const float flight = 0.55f, stagger = 0.04f, anticipation = 1.05f;
        float total = stagger * FlightCount + flight;
        for (float t = 0f; t < Mathf.Max(total, anticipation); t += Time.unscaledDeltaTime)
        {
            for (int i = 0; i < FlightCount; i++)
            {
                float k = (t - i * stagger) / flight;
                RectTransform f = flights[i];
                bool live = k > 0f && k < 1f;
                if (f.gameObject.activeSelf != live) f.gameObject.SetActive(live);
                if (!live) continue;
                float e = k * k * (3f - 2f * k);
                Vector2 mid = (start + end) * 0.5f + new Vector2((i % 2 == 0 ? 1f : -1f) * 140f, 220f);
                f.anchoredPosition = Vector2.Lerp(Vector2.Lerp(start, mid, e), Vector2.Lerp(mid, end, e), e);
                float sc = Mathf.Lerp(1f, 0.55f, e);
                f.localScale = new Vector3(sc, sc, 1f);
            }
            shownCoins = Mathf.Lerp(from, to, Smooth(t / total));
            // anticipation: the turntable spins up, the light dims
            float a = Smooth(t / anticipation);
            spinBoost = Mathf.Lerp(0f, 900f, a);
            dimImage.color = new Color(0f, 0f, 0.02f, 0.5f * a);
            end = SubjectOnScreen();
            yield return null;
        }
        for (int i = 0; i < FlightCount; i++) flights[i].gameObject.SetActive(false);
        shownCoins = to;

        // reveal: it is yours (granted with the spend), and it is on
        spinBoost = 0f;
        yawVel = 360f;
        rarityFlash = sk.RarityColor;
        reveal = 0f;
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Unlock, 0.75f);
        StartCoroutine(Burst(SubjectOnScreen(), sk.RarityColor));
        Toast("UNLOCKED!", Color.Lerp(sk.RarityColor, Color.white, 0.25f));
        EquipSelected(sk, false);
        RefreshCollection();
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            dimImage.color = new Color(0f, 0f, 0.02f, 0.5f * (1f - t / 0.4f));
            yield return null;
        }
        dimImage.color = new Color(0f, 0f, 0.02f, 0f);
        busy = false;
    }

    IEnumerator Burst(Vector2 at, Color c)
    {
        for (int i = 0; i < BurstCount; i++)
        {
            Image b = burstImgs[i];
            b.gameObject.SetActive(true);
            b.rectTransform.anchoredPosition = at;
            float sz = i % 3 == 0 ? 28f : 16f;
            b.rectTransform.sizeDelta = new Vector2(sz, sz);
            b.color = i % 4 == 0 ? Color.white : c;
            float ang = i * (360f / BurstCount) * Mathf.Deg2Rad + Random.Range(-0.15f, 0.15f);
            burstVel[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(420f, 950f);
        }
        for (float t = 0f; t < 0.9f; t += Time.unscaledDeltaTime)
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < BurstCount; i++)
            {
                burstVel[i] *= 1f - 3.2f * dt;
                burstVel[i].y -= 500f * dt;
                RectTransform r = burstImgs[i].rectTransform;
                r.anchoredPosition += burstVel[i] * dt;
                r.localRotation = Quaternion.Euler(0f, 0f, t * (i % 2 == 0 ? 400f : -320f));
                Color col = burstImgs[i].color; col.a = 1f - Smooth(t / 0.9f); burstImgs[i].color = col;
            }
            yield return null;
        }
        for (int i = 0; i < BurstCount; i++) burstImgs[i].gameObject.SetActive(false);
    }

    // The subject's spot on the shop canvas (through the stage RawImage).
    Vector2 SubjectOnScreen()
    {
        Vector3 v = stageCam.WorldToViewportPoint(holder.position);
        Rect r = stageImage.rectTransform.rect;
        Vector3 local = new Vector3(r.xMin + v.x * r.width, r.yMin + v.y * r.height, 0f);
        return flightLayer.InverseTransformPoint(stageImage.rectTransform.TransformPoint(local));
    }

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    void OnDestroy()
    {
        SaveSystem.Changed -= OnSaveChanged;
        if (stageRT != null) { stageRT.Release(); Destroy(stageRT); }
        if (portraitRT != null) { portraitRT.Release(); Destroy(portraitRT); }
        foreach (RenderTexture rt in icons) if (rt != null) { rt.Release(); Destroy(rt); }
    }
}

/// <summary>Tells the shop when the carousel drag starts and ends (for snapping).</summary>
public class CarouselDrag : MonoBehaviour, IBeginDragHandler, IEndDragHandler
{
    public System.Action begin, end;
    public void OnBeginDrag(PointerEventData e) => begin?.Invoke();
    public void OnEndDrag(PointerEventData e) => end?.Invoke();
}

/// <summary>The shop showroom's touch area: drag (spin / tilt), the mouse wheel (zoom), taps (double tap = reset).</summary>
public class StageInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler, IPointerClickHandler
{
    public System.Action begin, end, click;
    public System.Action<Vector2> drag;
    public System.Action<float> scroll;
    int down;
    public void OnPointerDown(PointerEventData e) { if (down++ == 0) begin?.Invoke(); }
    public void OnPointerUp(PointerEventData e) { down = Mathf.Max(0, down - 1); if (down == 0) end?.Invoke(); }
    public void OnDrag(PointerEventData e) => drag?.Invoke(e.delta);
    public void OnScroll(PointerEventData e) => scroll?.Invoke(e.scrollDelta.y);
    public void OnPointerClick(PointerEventData e) { if (!e.dragging) click?.Invoke(); }
}
