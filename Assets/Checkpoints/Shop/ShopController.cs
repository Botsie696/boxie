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
///   Header    back, COLLECTION k / n with a bar, coins. Name, a rarity chip and the tagline. A status chip under the
///             character: EQUIPPED / OWNED / LOCKED.
///   Shelf     a snapping row of tiles (swipe or tap): a portrait window, name, price. A green check on the equipped one, a gold
///             "BUY" flag on every one the wallet can pay for, a lock on the rest.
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
    [Tooltip("World units across the screen's width at the start. The turntable's top tier is 1.75 wide, a cube character 1: 3.1 = a cube character about a third of a phone's width face on, wide heroes about half, the whole stand and room around it in view (tested on a 19.5:9 phone: 2.45 still read as zoomed in).")]
    public float frameWidth = 3.1f;
    [Tooltip("World units of the free area (between the header and the shelf) at the start: the turntable plus a typical character and its hop.")]
    public float frameHeight = 2.4f;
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
    RectTransform root, carouselContent, coinIcon, primaryRt, flightLayer, primaryFill, rarityChip, statusChip, hintRt, toastRt, collectFill;
    CanvasGroup group, hintGroup;
    RawImage stageImage;
    Image dimImage, flashImage, primaryImg, primaryCoin, statusImg, statusIcon, rarityImg, primaryTrack;
    TextMeshProUGUI nameText, rarityText, tagText, coinText, primaryLabel, primarySub, statusText, toastText, collectText;
    ScrollRect carousel;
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

    // tiles
    class Card
    {
        public RectTransform rt, badgeRt;
        public Image frame, ring, window, coin, badge, badgeIcon, check;
        public TextMeshProUGUI name, price, badgeText, perkText;
        public RectTransform perkRt;
    }
    readonly List<Card> cards = new List<Card>();
    readonly List<RenderTexture> icons = new List<RenderTexture>();
    const float CardW = 220f, CardH = 292f, CardGap = 22f;
    const float PanelH = 640f, PrimaryY = 46f, PrimaryH = 150f, CarouselY = 228f;
    int selected = -1;
    bool snapping, dragging, open, busy;
    /// <summary>The shop is on screen (analytics: TelemetryGameHooks).</summary>
    public bool IsOpen => open;
    float snapTarget, shownCoins, denyT, reveal = -1f, toastT = -1f, hintT;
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
        if (snap) { pitch = pitchTarget; dist = distTarget; }
        idleT = 0f;
    }

    // The start distance for this screen: far enough that frameWidth fits across it and frameHeight fits the free area
    // (that area is counted as at least 40% of the screen, so a short screen - iPad, SE - does not shrink the character to a dot).
    float FitDistance()
    {
        float t = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        Rect r = menu != null && menu.Canvas != null ? ((RectTransform)menu.Canvas.transform).rect : new Rect(0f, 0f, Screen.width, Screen.height);
        if (r.height <= 1f || r.width <= 1f) return startDistance;
        float aspect = r.width / r.height;
        float free = Mathf.Clamp((r.height - 500f - (PanelH + 60f)) / r.height, 0.4f, 1f);
        float dW = frameWidth / (2f * t * aspect);
        float dH = frameHeight / (2f * t * free);
        return Mathf.Max(startDistance, dW, dH);
    }

    float MaxDistance => Mathf.Max(distanceRange.y, FitDistance() * 1.4f);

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
        Vector3 focus = StageOrigin + new Vector3(0f, SubjectHeight - 0.08f, 0f);
        Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
        Vector3 cp = focus + rot * new Vector3(0f, 0f, -dist);
        float shift = FreeAreaShift() * dist * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        stageCam.fieldOfView = fieldOfView;
        stageCam.transform.SetPositionAndRotation(cp - (rot * Vector3.up) * shift, rot);
    }

    // NDC offset of the free area's centre (between the header and the shelf) from the screen's centre.
    float FreeAreaShift()
    {
        float h = ((RectTransform)menu.Canvas.transform).rect.height;
        if (h <= 1f) return 0f;
        float top = h - 500f, bottom = PanelH + 60f;
        return ((top + bottom) * 0.5f / h) * 2f - 1f;
    }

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

    void BuildUI()
    {
        root = MainMenuController.NewRect(menu.Canvas.transform, "Shop");
        MainMenuController.Stretch(root);
        group = root.gameObject.AddComponent<CanvasGroup>();
        Image bg = MainMenuController.NewImage(root, "Backdrop", null, Bg);
        MainMenuController.Stretch(bg.rectTransform);
        stageImage = new GameObject("Stage", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        stageImage.transform.SetParent(root, false);
        MainMenuController.Stretch(stageImage.rectTransform);
        stageImage.raycastTarget = false;
        dimImage = MainMenuController.NewImage(root, "Dim", null, new Color(0f, 0f, 0.02f, 0f));
        MainMenuController.Stretch(dimImage.rectTransform);
        dimImage.raycastTarget = false;
        flashImage = MainMenuController.NewImage(root, "RarityFlash", MenuIcons.Gradient, new Color(1f, 1f, 1f, 0f));
        MainMenuController.Stretch(flashImage.rectTransform);
        flashImage.raycastTarget = false;

        // top gradient so the header reads over the showroom
        Image topFade = MainMenuController.NewImage(root, "TopFade", MenuIcons.Gradient, Bg);
        topFade.rectTransform.anchorMin = new Vector2(0f, 1f); topFade.rectTransform.anchorMax = new Vector2(1f, 1f);
        topFade.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        topFade.rectTransform.offsetMin = new Vector2(0f, -560f);
        topFade.rectTransform.offsetMax = new Vector2(0f, 0f);
        topFade.rectTransform.localScale = new Vector3(1f, -1f, 1f);   // opaque at the top
        topFade.raycastTarget = false;

        RectTransform safe = MainMenuController.NewRect(root, "SafeArea");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();
        float m = menu.margin;

        // the stage's touch area: everything between the header and the shelf
        var hit = MainMenuController.NewImage(safe, "StageInput", null, new Color(0f, 0f, 0f, 0f));
        hit.rectTransform.anchorMin = Vector2.zero; hit.rectTransform.anchorMax = Vector2.one;
        hit.rectTransform.offsetMin = new Vector2(0f, PanelH); hit.rectTransform.offsetMax = new Vector2(0f, -200f);
        var si = hit.gameObject.AddComponent<StageInput>();
        si.begin = StageBegin; si.drag = StageDrag; si.end = StageEnd; si.scroll = StageScroll; si.click = StageClick;

        BuildHeader(safe, m);
        BuildGemPill(safe, m);
        BuildShelf(root, safe, m);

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
        MainMenuController.Place(toastRt, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1000f, 130f), new Vector2(0.5f, 0.5f));
        toastText.characterSpacing = 4f;
        toastText.gameObject.SetActive(false);
    }

    void BuildHeader(RectTransform safe, float m)
    {
        // back
        Button back = menu.NewButton(safe, "Back", MenuIcons.Round, Slate, out RectTransform backRt);
        MainMenuController.Place(backRt, new Vector2(0f, 1f), new Vector2(m, -36f), new Vector2(112f, 112f), new Vector2(0f, 1f));
        Image bi = MainMenuController.NewImage(backRt, "Icon", MenuIcons.Back, Color.white);
        MainMenuController.Place(bi.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-4f, 0f), new Vector2(54f, 54f), new Vector2(0.5f, 0.5f));
        bi.raycastTarget = false;
        back.onClick.AddListener(Close);

        // coins (3.15 ads: a green + at its left end - FREE COINS for a video; the whole pill is the button)
        bool freeCoins = AdsHere && AdRewards.ShopCoinsOn;
        float plusW = freeCoins ? 80f : 0f;
        Image coinPill = MainMenuController.NewImage(safe, "Coins", MenuIcons.Pill, Slate);
        coinPill.pixelsPerUnitMultiplier = 32f / 46f;
        coinPill.raycastTarget = false;
        RectTransform coinRt = coinPill.rectTransform;
        MainMenuController.Place(coinRt, new Vector2(1f, 1f), new Vector2(-m, -44f), new Vector2(270f + plusW, 96f), new Vector2(1f, 1f));
        if (freeCoins) BuildFreeCoinsPlus(coinPill);
        Image ci = MainMenuController.NewImage(coinRt, "Icon", MenuIcons.Coin, Color.white);
        MainMenuController.Place(ci.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f + plusW, 0f), new Vector2(68f, 68f), new Vector2(0f, 0.5f));
        ci.raycastTarget = false;
        coinIcon = ci.rectTransform;
        coinText = menu.NewText(coinRt, "Count", menu.TitleFont, 48f, Color.white, TextAlignmentOptions.Right);
        // the box ends 8 px right of the coin, so a big total shrinks (auto size) instead of running into the coin
        MainMenuController.Place(coinText.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 2f), new Vector2(156f, 80f), new Vector2(1f, 0.5f));
        coinText.enableAutoSizing = true; coinText.fontSizeMin = 26f; coinText.fontSizeMax = 48f;

        // collection: "COLLECTION 5 / 24" + a bar (the progress the shop is about)
        Image col = MainMenuController.NewImage(safe, "Collection", MenuIcons.Pill, Slate);
        col.pixelsPerUnitMultiplier = 32f / 46f;
        col.raycastTarget = false;
        MainMenuController.Place(col.rectTransform, new Vector2(0.5f, 1f), new Vector2(-50f, -44f), new Vector2(380f, 96f), new Vector2(0.5f, 1f));
        collectText = menu.NewText(col.rectTransform, "Label", menu.BodyFont, 26f, Color.white, TextAlignmentOptions.Center);
        MainMenuController.Place(collectText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(360f, 40f), new Vector2(0.5f, 1f));
        collectText.characterSpacing = 4f;
        Image track = MainMenuController.NewImage(col.rectTransform, "Track", MenuIcons.Pill, new Color(0.08f, 0.1f, 0.18f, 1f));
        track.pixelsPerUnitMultiplier = 32f / 8f;
        track.raycastTarget = false;
        MainMenuController.Place(track.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(310f, 16f), new Vector2(0.5f, 0f));
        Image cf = MainMenuController.NewImage(track.rectTransform, "Fill", MenuIcons.Pill, menu.good);
        cf.pixelsPerUnitMultiplier = 32f / 8f;
        cf.raycastTarget = false;
        collectFill = cf.rectTransform;
        collectFill.anchorMin = Vector2.zero; collectFill.anchorMax = new Vector2(0f, 1f); collectFill.pivot = new Vector2(0f, 0.5f);
        collectFill.anchoredPosition = Vector2.zero;

        // name, rarity chip, tagline
        nameText = menu.NewText(safe, "Name", menu.TitleFont, 84f, Color.white, TextAlignmentOptions.Center);
        MainMenuController.Place(nameText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(1000f, 104f), new Vector2(0.5f, 1f));
        nameText.enableAutoSizing = true; nameText.fontSizeMin = 50f; nameText.fontSizeMax = 84f;
        rarityImg = MainMenuController.NewImage(safe, "Rarity", MenuIcons.Pill, Color.white);
        rarityImg.pixelsPerUnitMultiplier = 32f / 24f;
        rarityImg.raycastTarget = false;
        rarityChip = rarityImg.rectTransform;
        MainMenuController.Place(rarityChip, new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(220f, 48f), new Vector2(0.5f, 1f));
        rarityText = menu.NewText(rarityChip, "Label", menu.TitleFont, 28f, Ink, TextAlignmentOptions.Center);
        MainMenuController.Stretch(rarityText.rectTransform);
        rarityText.rectTransform.offsetMin = new Vector2(0f, 1f);
        rarityText.characterSpacing = 8f;
        tagText = menu.NewText(safe, "Tagline", menu.BodyFont, 32f, new Color(1f, 1f, 1f, 0.82f), TextAlignmentOptions.Center);
        MainMenuController.Place(tagText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -354f), new Vector2(960f, 44f), new Vector2(0.5f, 1f));
        tagText.enableAutoSizing = true; tagText.fontSizeMin = 22f; tagText.fontSizeMax = 32f;

        // perk banner (booster characters): [coin] x1.5 COINS EVERY RUN  [+ gem DIAMONDS]
        Image perkRim = MainMenuController.NewImage(safe, "PerkRim", MenuIcons.Pill, menu.good);
        perkRim.pixelsPerUnitMultiplier = 32f / 34f;
        perkRim.raycastTarget = false;
        perkRimRt = perkRim.rectTransform;
        MainMenuController.Place(perkRimRt, new Vector2(0.5f, 1f), new Vector2(0f, -408f), new Vector2(520f, 72f), new Vector2(0.5f, 1f));
        Image perkBg = MainMenuController.NewImage(perkRimRt, "Fill", MenuIcons.Pill, new Color(0.2f, 0.14f, 0.04f, 1f));
        perkBg.pixelsPerUnitMultiplier = 32f / 31f;
        perkBg.raycastTarget = false;
        MainMenuController.Stretch(perkBg.rectTransform);
        perkBg.rectTransform.offsetMin = new Vector2(3f, 3f); perkBg.rectTransform.offsetMax = new Vector2(-3f, -3f);
        perkCoin = MainMenuController.NewImage(perkRimRt, "Coin", MenuIcons.Coin, Color.white);
        perkCoin.raycastTarget = false;
        MainMenuController.Place(perkCoin.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(48f, 48f), new Vector2(0f, 0.5f));
        perkText = menu.NewText(perkRimRt, "Label", menu.TitleFont, 32f, Color.white, TextAlignmentOptions.Left);
        perkText.richText = true;
        MainMenuController.Place(perkText.rectTransform, new Vector2(0f, 0.5f), new Vector2(76f, 1f), new Vector2(600f, 60f), new Vector2(0f, 0.5f));
        perkText.characterSpacing = 3f;
        perkGem = MainMenuController.NewImage(perkRimRt, "Gem", ChUI.Gem, Color.white);
        perkGem.preserveAspect = true;
        perkGem.raycastTarget = false;
        MainMenuController.Place(perkGem.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(46f, 46f), new Vector2(0f, 0.5f));
        perkGemText = menu.NewText(perkRimRt, "GemLabel", menu.TitleFont, 32f, ChUI.Cyan, TextAlignmentOptions.Left);
        MainMenuController.Place(perkGemText.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300f, 60f), new Vector2(0f, 0.5f));
        perkGemText.characterSpacing = 3f;

        // status under the character + the gesture hint
        statusImg = MainMenuController.NewImage(safe, "Status", MenuIcons.Pill, GreenDark);
        statusImg.pixelsPerUnitMultiplier = 32f / 28f;
        statusImg.raycastTarget = false;
        statusChip = statusImg.rectTransform;
        MainMenuController.Place(statusChip, new Vector2(0.5f, 0f), new Vector2(0f, PanelH + 34f), new Vector2(280f, 56f), new Vector2(0.5f, 0f));
        statusIcon = MainMenuController.NewImage(statusChip, "Icon", ChallengeIcons.Check, Green);
        MainMenuController.Place(statusIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(38f, 38f), new Vector2(0f, 0.5f));
        statusIcon.raycastTarget = false;
        statusText = menu.NewText(statusChip, "Label", menu.TitleFont, 30f, Green, TextAlignmentOptions.Left);
        MainMenuController.Place(statusText.rectTransform, new Vector2(0f, 0.5f), new Vector2(66f, 1f), new Vector2(300f, 50f), new Vector2(0f, 0.5f));
        statusText.characterSpacing = 6f;

        var hintText = menu.NewText(safe, "Hint", menu.BodyFont, 26f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
        hintRt = hintText.rectTransform;
        MainMenuController.Place(hintRt, new Vector2(0.5f, 0f), new Vector2(0f, PanelH + 104f), new Vector2(900f, 40f), new Vector2(0.5f, 0f));
        hintText.text = "DRAG TO SPIN   ·   PINCH TO ZOOM";
        hintText.characterSpacing = 6f;
        hintGroup = hintText.gameObject.AddComponent<CanvasGroup>();
    }

    void BuildShelf(RectTransform root, RectTransform safe, float m)
    {
        // a solid sheet with a rounded top, reaching under the home bar
        Image sheet = MainMenuController.NewImage(root, "Shelf", MenuIcons.Pill, Sheet);
        sheet.pixelsPerUnitMultiplier = 32f / 56f;
        sheet.rectTransform.anchorMin = Vector2.zero; sheet.rectTransform.anchorMax = new Vector2(1f, 0f);
        sheet.rectTransform.pivot = new Vector2(0.5f, 0f);
        sheet.rectTransform.offsetMin = new Vector2(0f, -200f);
        sheet.rectTransform.offsetMax = new Vector2(0f, PanelH);
        sheet.raycastTarget = true;   // taps on the shelf never reach the stage
        sheet.transform.SetSiblingIndex(safe.GetSiblingIndex());
        Image lip = MainMenuController.NewImage(sheet.rectTransform, "Lip", MenuIcons.Pill, new Color(0.17f, 0.2f, 0.34f, 1f));
        lip.pixelsPerUnitMultiplier = 32f / 4f;
        lip.raycastTarget = false;
        MainMenuController.Place(lip.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(120f, 8f), new Vector2(0.5f, 1f));

        var vp = new GameObject("Carousel", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
        vp.transform.SetParent(safe, false);
        var vpRt = (RectTransform)vp.transform;
        vpRt.anchorMin = new Vector2(0f, 0f); vpRt.anchorMax = new Vector2(1f, 0f);
        vpRt.pivot = new Vector2(0.5f, 0f);
        vpRt.sizeDelta = new Vector2(0f, CardH + 70f);
        vpRt.anchoredPosition = new Vector2(0f, CarouselY - 30f);
        vp.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
        vp.GetComponent<RectMask2D>().softness = new Vector2Int(60, 0);
        carouselContent = MainMenuController.NewRect(vpRt, "Content");
        carouselContent.anchorMin = carouselContent.anchorMax = new Vector2(0.5f, 0.5f);
        carouselContent.pivot = new Vector2(0f, 0.5f);
        carouselContent.sizeDelta = new Vector2(catalog.skins.Count * (CardW + CardGap), CardH + 70f);
        carousel = vp.AddComponent<ScrollRect>();
        carousel.content = carouselContent;
        carousel.viewport = vpRt;
        carousel.horizontal = true;
        carousel.vertical = false;
        carousel.movementType = ScrollRect.MovementType.Unrestricted;
        carousel.inertia = true;
        carousel.decelerationRate = 0.06f;
        var drag = vp.AddComponent<CarouselDrag>();
        drag.begin = () => { dragging = true; snapping = false; };
        drag.end = () => { dragging = false; SnapTo(NearestCard()); };

        for (int i = 0; i < catalog.skins.Count; i++) cards.Add(MakeCard(i));

        // the primary button, with a savings bar inside for when the wallet is short
        Button primary = menu.NewButton(safe, "Primary", MenuIcons.Pill, menu.good, out primaryRt);
        MainMenuController.Place(primaryRt, new Vector2(0.5f, 0f), new Vector2(0f, PrimaryY), new Vector2(660f, PrimaryH), new Vector2(0.5f, 0f));
        primaryImg = primary.GetComponent<Image>();
        primaryImg.pixelsPerUnitMultiplier = 32f / 75f;
        primaryTrack = MainMenuController.NewImage(primaryRt, "Track", MenuIcons.Pill, new Color(0.07f, 0.08f, 0.15f, 1f));
        primaryTrack.pixelsPerUnitMultiplier = 32f / 7f;
        primaryTrack.raycastTarget = false;
        MainMenuController.Place(primaryTrack.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(480f, 14f), new Vector2(0.5f, 0f));
        Image pf = MainMenuController.NewImage(primaryTrack.rectTransform, "Fill", MenuIcons.Pill, menu.good);
        pf.pixelsPerUnitMultiplier = 32f / 7f;
        pf.raycastTarget = false;
        primaryFill = pf.rectTransform;
        primaryFill.anchorMin = Vector2.zero; primaryFill.anchorMax = new Vector2(0f, 1f); primaryFill.pivot = new Vector2(0f, 0.5f);
        primaryFill.anchoredPosition = Vector2.zero;
        primaryLabel = menu.NewText(primaryRt, "Label", menu.TitleFont, 62f, Ink, TextAlignmentOptions.Center);
        MainMenuController.Stretch(primaryLabel.rectTransform);
        primaryLabel.characterSpacing = 4f;
        primarySub = menu.NewText(primaryRt, "Sub", menu.BodyFont, 24f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Center);
        MainMenuController.Place(primarySub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(600f, 34f), new Vector2(0.5f, 1f));
        primarySub.characterSpacing = 6f;
        primaryCoin = MainMenuController.NewImage(primaryRt, "Coin", MenuIcons.Coin, Color.white);
        MainMenuController.Place(primaryCoin.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(66f, 66f), new Vector2(0.5f, 0.5f));
        primaryCoin.raycastTarget = false;
        primary.onClick.AddListener(OnPrimary);
    }

    Card MakeCard(int i)
    {
        CubeSkin sk = catalog.skins[i];
        var c = new Card();
        Image frame = MainMenuController.NewImage(carouselContent, "Card " + sk.id, MenuIcons.Pill, TileFill);
        frame.pixelsPerUnitMultiplier = 32f / 30f;
        c.frame = frame;
        c.rt = frame.rectTransform;
        c.rt.anchorMin = c.rt.anchorMax = new Vector2(0f, 0.5f);
        c.rt.pivot = new Vector2(0.5f, 0.5f);
        c.rt.sizeDelta = new Vector2(CardW, CardH);
        c.rt.anchoredPosition = new Vector2(i * (CardW + CardGap) + CardW * 0.5f, 0f);
        var btn = frame.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        int idx = i;
        btn.onClick.AddListener(() => { if (!dragging) SnapTo(idx); });

        // portrait window (rounded, rarity tinted) masking the icon render
        c.window = MainMenuController.NewImage(c.rt, "Window", MenuIcons.Pill, Color.Lerp(TileDim, sk.RarityColor, 0.2f));
        c.window.pixelsPerUnitMultiplier = 32f / 22f;
        c.window.raycastTarget = false;
        MainMenuController.Place(c.window.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(CardW - 24f, 178f), new Vector2(0.5f, 1f));
        c.window.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        icon.transform.SetParent(c.window.rectTransform, false);
        icon.texture = icons[i];
        icon.raycastTarget = false;
        MainMenuController.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(210f, 210f), new Vector2(0.5f, 0.5f));

        c.ring = MainMenuController.NewImage(c.rt, "Ring", MenuIcons.Ring, sk.RarityColor);
        MainMenuController.Stretch(c.ring.rectTransform);
        c.ring.raycastTarget = false;

        c.name = menu.NewText(c.rt, "Name", menu.BodyFont, 26f, Color.white, TextAlignmentOptions.Center);
        MainMenuController.Place(c.name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(CardW - 20f, 36f), new Vector2(0.5f, 0f));
        c.name.text = sk.displayName.ToUpperInvariant();
        c.name.enableAutoSizing = true; c.name.fontSizeMin = 16f; c.name.fontSizeMax = 26f;
        c.price = menu.NewText(c.rt, "Price", menu.TitleFont, 34f, Color.white, TextAlignmentOptions.Center);
        MainMenuController.Place(c.price.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(CardW - 20f, 46f), new Vector2(0.5f, 0f));
        c.coin = MainMenuController.NewImage(c.rt, "Coin", MenuIcons.Coin, Color.white);
        MainMenuController.Place(c.coin.rectTransform, new Vector2(0.5f, 0f), new Vector2(-60f, 20f), new Vector2(34f, 34f), new Vector2(0.5f, 0f));
        c.coin.raycastTarget = false;

        // corner badge: a green check (equipped), a gold BUY flag (affordable) or a lock (not yet)
        c.badge = MainMenuController.NewImage(c.rt, "Badge", MenuIcons.Pill, Green);
        c.badge.pixelsPerUnitMultiplier = 32f / 22f;
        c.badge.raycastTarget = false;
        c.badgeRt = c.badge.rectTransform;
        MainMenuController.Place(c.badgeRt, new Vector2(1f, 1f), new Vector2(8f, 10f), new Vector2(44f, 44f), new Vector2(1f, 1f));
        c.badgeIcon = MainMenuController.NewImage(c.badgeRt, "Icon", ChallengeIcons.Check, Color.white);
        MainMenuController.Place(c.badgeIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f), new Vector2(0.5f, 0.5f));
        c.badgeIcon.raycastTarget = false;
        c.badgeText = menu.NewText(c.badgeRt, "Label", menu.TitleFont, 24f, Ink, TextAlignmentOptions.Center);
        MainMenuController.Stretch(c.badgeText.rectTransform);
        c.badgeText.rectTransform.offsetMin = new Vector2(0f, 1f);
        c.badgeText.characterSpacing = 4f;

        // booster chip, top left: "x1.5" in gold (cyan with a gem when the character also pays diamonds)
        string perk = SkinPerks.Label(sk.id);
        if (perk.Length > 0 || sk.GivesDiamonds)
        {
            bool gems = sk.GivesDiamonds;
            Image chip = MainMenuController.NewImage(c.rt, "Perk", MenuIcons.Pill, gems ? ChUI.Cyan : menu.good);
            chip.pixelsPerUnitMultiplier = 32f / 20f;
            chip.raycastTarget = false;
            c.perkRt = chip.rectTransform;
            c.perkText = menu.NewText(c.perkRt, "Label", menu.TitleFont, 26f, Ink, TextAlignmentOptions.Left);
            c.perkText.text = perk.Length > 0 ? perk : "+";
            c.perkText.ForceMeshUpdate();
            float w = c.perkText.preferredWidth;
            float iconW = gems ? 30f : 0f;
            MainMenuController.Place(c.perkText.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 1f), new Vector2(w + 4f, 40f), new Vector2(0f, 0.5f));
            if (gems)
            {
                Image g = MainMenuController.NewImage(c.perkRt, "Gem", ChUI.Gem, Color.white);
                g.preserveAspect = true;
                g.raycastTarget = false;
                MainMenuController.Place(g.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f + w + 4f, 0f), new Vector2(28f, 28f), new Vector2(0f, 0.5f));
            }
            MainMenuController.Place(c.perkRt, new Vector2(0f, 1f), new Vector2(-8f, 10f), new Vector2(12f + w + 6f + iconW + 10f, 40f), new Vector2(0f, 1f));
        }
        return c;
    }

    void RefreshAllCards() { for (int i = 0; i < cards.Count; i++) RefreshCard(i); }

    void RefreshCard(int i)
    {
        if (i < 0 || i >= cards.Count) return;
        CubeSkin sk = catalog.skins[i];
        Card c = cards[i];
        bool owned = SaveSystem.Owns(sk.id), equipped = SaveSystem.EquippedSkin == sk.id, afford = !owned && CanAfford(sk);
        bool video = !owned && IsVideoSkin(sk);
        if (video) afford = false;
        c.coin.gameObject.SetActive(!owned);
        c.coin.sprite = video ? AdIcons.Video : CurrencyIcon(sk);
        c.coin.preserveAspect = true;
        c.frame.color = equipped ? new Color(0.08f, 0.2f, 0.15f, 1f) : owned || afford ? TileFill : TileDim;
        c.price.rectTransform.anchoredPosition = new Vector2(0f, 14f);
        if (equipped) { c.price.text = "EQUIPPED"; c.price.color = Green; c.price.fontSize = 26f; }
        else if (owned) { c.price.text = "OWNED"; c.price.color = new Color(1f, 1f, 1f, 0.8f); c.price.fontSize = 26f; }
        else if (video)
        {
            // "(video) 1 / 3" in green, centred as one group
            int need = AdRewards.VideosNeeded(sk.id), have = AdRewards.VideosWatched(sk.id);
            c.price.SetText(have + "/" + need);
            c.price.color = AdStyle.GreenHi;
            c.price.fontSize = 34f;
            c.price.ForceMeshUpdate();
            float w = c.price.preferredWidth, total = 34f + 8f + w;
            c.price.rectTransform.anchoredPosition = new Vector2((34f + 8f) * 0.5f, 14f);
            c.coin.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + 17f, 20f);
            c.coin.color = AdStyle.GreenHi;
        }
        else
        {
            c.price.SetText(ShortPrice(Cost(sk)));
            c.price.color = afford ? menu.good : new Color(1f, 1f, 1f, 0.55f);
            c.price.fontSize = 34f;
            c.price.ForceMeshUpdate();
            // coin + number centred as one group
            float w = c.price.preferredWidth, total = 34f + 8f + w;
            c.price.rectTransform.anchoredPosition = new Vector2((34f + 8f) * 0.5f, 14f);
            c.coin.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + 17f, 20f);
            c.coin.color = new Color(1f, 1f, 1f, afford ? 1f : 0.55f);
        }
        c.name.color = owned || afford ? Color.white : new Color(1f, 1f, 1f, 0.65f);

        // badge
        c.badge.gameObject.SetActive(equipped || afford || video || !owned);
        if (equipped)
        {
            c.badge.color = Green; c.badgeRt.sizeDelta = new Vector2(48f, 48f);
            c.badgeIcon.sprite = ChallengeIcons.Check; c.badgeIcon.color = Color.white; c.badgeIcon.gameObject.SetActive(true);
            c.badgeText.gameObject.SetActive(false);
        }
        else if (video)
        {
            c.badge.color = AdStyle.Green; c.badgeRt.sizeDelta = new Vector2(96f, 44f);
            c.badgeIcon.gameObject.SetActive(false);
            c.badgeText.gameObject.SetActive(true); c.badgeText.text = "FREE";
        }
        else if (afford)
        {
            c.badge.color = menu.good; c.badgeRt.sizeDelta = new Vector2(84f, 44f);
            c.badgeIcon.gameObject.SetActive(false);
            c.badgeText.gameObject.SetActive(true); c.badgeText.text = "BUY";
        }
        else if (!owned)
        {
            c.badge.color = Slate; c.badgeRt.sizeDelta = new Vector2(46f, 46f);
            c.badgeIcon.sprite = MenuIcons.Lock; c.badgeIcon.color = new Color(1f, 1f, 1f, 0.85f); c.badgeIcon.gameObject.SetActive(true);
            c.badgeIcon.rectTransform.sizeDelta = new Vector2(26f, 26f);
            c.badgeText.gameObject.SetActive(false);
        }
        if (equipped) c.badgeIcon.rectTransform.sizeDelta = new Vector2(34f, 34f);
    }

    static string ShortPrice(int p) => p >= 10000 ? (p % 1000 == 0 ? (p / 1000) + "K" : (p / 1000f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "K")
                                                  : p.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    static string Full(int p) => p.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    void RefreshPrimary()
    {
        if (selected < 0) return;
        CubeSkin sk = catalog.skins[selected];
        bool owned = SaveSystem.Owns(sk.id), equipped = SaveSystem.EquippedSkin == sk.id;
        primaryCoin.gameObject.SetActive(false);
        primaryTrack.gameObject.SetActive(false);
        primarySub.gameObject.SetActive(false);
        primaryLabel.rectTransform.offsetMin = Vector2.zero;
        primaryLabel.rectTransform.offsetMax = Vector2.zero;
        primaryLabel.fontSize = 62f;
        primaryCoin.sprite = CurrencyIcon(sk);
        primaryCoin.preserveAspect = true;
        HideSkinAd();
        if (equipped)
        {
            primaryImg.color = GreenDark; primaryLabel.color = Green; primaryLabel.text = "EQUIPPED";
            primaryCoin.gameObject.SetActive(false);
        }
        else if (owned) { primaryImg.color = Color.white; primaryLabel.color = Ink; primaryLabel.text = "EQUIP"; }
        else if (IsVideoSkin(sk)) PrimaryForVideo(sk);
        else if (CanAfford(sk))
        {
            primaryImg.color = menu.good; primaryLabel.color = Ink;
            // "UNLOCK FOR" over (coin) 2,000, the coin and the number centred as one group
            primarySub.gameObject.SetActive(true);
            primarySub.text = "UNLOCK FOR";
            primarySub.color = new Color(Ink.r, Ink.g, Ink.b, 0.72f);
            primaryLabel.fontSize = 58f;
            primaryLabel.SetText(Full(Cost(sk)));
            primaryLabel.ForceMeshUpdate();
            float w = primaryLabel.preferredWidth, total = 60f + 14f + w;
            primaryLabel.rectTransform.offsetMin = new Vector2(60f + 14f, 0f);
            primaryLabel.rectTransform.offsetMax = new Vector2(0f, -34f);
            primaryCoin.rectTransform.sizeDelta = new Vector2(60f, 60f);
            primaryCoin.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + 30f, -17f);
            primaryCoin.gameObject.SetActive(true);
        }
        else
        {
            // a savings bar: how far the wallet is toward this one
            primaryImg.color = Slate;
            primaryLabel.color = Color.white;
            primaryLabel.fontSize = 44f;
            primaryLabel.SetText("NEED " + Full(Cost(sk) - Wallet(sk)) + (ForGems(sk) ? " DIAMONDS" : " MORE"));
            if (ForGems(sk)) primaryLabel.fontSize = 40f;
            primaryLabel.rectTransform.offsetMin = new Vector2(0f, 34f);
            primaryTrack.gameObject.SetActive(true);
            float k = Cost(sk) > 0 ? Mathf.Clamp01(Wallet(sk) / (float)Cost(sk)) : 1f;
            primaryFill.sizeDelta = new Vector2(Mathf.Max(14f, 480f * k), 0f);
            primarySub.gameObject.SetActive(false);
        }
    }

    void RefreshStatus()
    {
        if (selected < 0) return;
        CubeSkin sk = catalog.skins[selected];
        bool owned = SaveSystem.Owns(sk.id), equipped = SaveSystem.EquippedSkin == sk.id;
        Color fg;
        if (equipped) { statusImg.color = GreenDark; fg = Green; statusIcon.sprite = ChallengeIcons.Check; statusText.text = "EQUIPPED"; }
        else if (owned) { statusImg.color = Slate; fg = Color.white; statusIcon.sprite = ChallengeIcons.Check; statusText.text = "OWNED"; }
        else { statusImg.color = Slate; fg = new Color(1f, 1f, 1f, 0.85f); statusIcon.sprite = MenuIcons.Lock; statusText.text = "LOCKED"; }
        statusText.color = fg; statusIcon.color = fg;
        statusText.ForceMeshUpdate();
        statusChip.sizeDelta = new Vector2(66f + statusText.preferredWidth + 26f, 56f);
    }

    // The booster banner: what this character pays at the end of every run.
    void RefreshPerk(CubeSkin sk)
    {
        bool coins = sk.CoinMultiplier > 1f, gems = sk.GivesDiamonds;
        perkRimRt.gameObject.SetActive(coins || gems);
        if (!coins && !gems) return;
        perkCoin.gameObject.SetActive(coins);
        float x = 18f;
        if (coins)
        {
            perkCoin.rectTransform.anchoredPosition = new Vector2(x, 0f);
            x += 48f + 12f;
            perkText.gameObject.SetActive(true);
            perkText.text = "<color=#FFCB45>" + SkinPerks.Label(sk.id) + "</color> COINS EVERY RUN";
            perkText.ForceMeshUpdate();
            perkText.rectTransform.anchoredPosition = new Vector2(x, 1f);
            x += perkText.preferredWidth + 20f;
        }
        else perkText.gameObject.SetActive(false);
        perkGem.gameObject.SetActive(gems);
        perkGemText.gameObject.SetActive(gems);
        if (gems)
        {
            perkGemText.text = coins ? "+ DIAMONDS" : "DIAMONDS EVERY RUN";
            perkGemText.ForceMeshUpdate();
            perkGem.rectTransform.anchoredPosition = new Vector2(x, 0f);
            x += 46f + 10f;
            perkGemText.rectTransform.anchoredPosition = new Vector2(x, 1f);
            x += perkGemText.preferredWidth;
        }
        perkRimRt.sizeDelta = new Vector2(x + 24f, 72f);
        perkRimRt.localScale = Vector3.one;
        perkPop = 1f;
    }

    void RefreshCollection()
    {
        int have = 0;
        for (int i = 0; i < catalog.skins.Count; i++) if (catalog.skins[i] != null && SaveSystem.Owns(catalog.skins[i].id)) have++;
        collectText.SetText("COLLECTION  " + have + " / " + catalog.skins.Count);
        collectFill.sizeDelta = new Vector2(Mathf.Max(16f, 310f * have / Mathf.Max(1f, catalog.skins.Count)), 0f);
    }

    void Select(int i)
    {
        if (i == selected) return;
        selected = i;
        CubeSkin sk = catalog.skins[i];
        nameText.text = sk.displayName.ToUpperInvariant();
        rarityText.text = sk.rarity.ToString().ToUpperInvariant();
        rarityImg.color = sk.RarityColor;
        rarityText.ForceMeshUpdate();
        rarityChip.sizeDelta = new Vector2(rarityText.preferredWidth + 52f, 48f);
        tagText.text = sk.tagline;
        RefreshPerk(sk);
        ShowSkin(sk);
        RefreshPrimary();
        RefreshStatus();
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiTap, 0.6f);   // carousel detent
    }

    int NearestCard()
    {
        float x = -carouselContent.anchoredPosition.x;
        return Mathf.Clamp(Mathf.RoundToInt((x - CardW * 0.5f) / (CardW + CardGap)), 0, cards.Count - 1);
    }

    float ContentXFor(int i) => -(i * (CardW + CardGap) + CardW * 0.5f);

    void SnapTo(int i)
    {
        snapping = true;
        snapTarget = ContentXFor(i);
        carousel.StopMovement();
        Select(i);
    }

    void HideHint() { if (hintT > 0.6f) hintT = 0.6f; }

    // ------------------------------------------------------------------ open / close

    public void Open()
    {
        if (open || menu.Launching) return;
        open = true;
        RenderAllIcons();   // any card icon the idle fill has not reached yet
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        EnsureStageRT();
        stageCam.enabled = true;
        menu.Suspended = true;
        int eq = catalog.IndexOf(SaveSystem.EquippedSkin);
        selected = -1;
        carouselContent.anchoredPosition = new Vector2(ContentXFor(eq), 0f);
        RefreshAllCards();
        SnapTo(eq);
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
        int w = Mathf.RoundToInt(r.width * scale), h = Mathf.RoundToInt(r.height * scale);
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
        UpdateStage(dt);
        if (snapping && !dragging)
        {
            Vector2 p = carouselContent.anchoredPosition;
            p.x = Mathf.Lerp(p.x, snapTarget, 1f - Mathf.Exp(-dt * 14f));
            if (Mathf.Abs(p.x - snapTarget) < 0.5f) { p.x = snapTarget; snapping = false; }
            carouselContent.anchoredPosition = p;
        }
        else if (dragging || carousel.velocity.sqrMagnitude > 1f)
        {
            int n = NearestCard();
            if (n != selected) Select(n);
        }
        // the centred tile is lifted and lit
        float cx = -carouselContent.anchoredPosition.x;
        for (int i = 0; i < cards.Count; i++)
        {
            float d = Mathf.Abs((i * (CardW + CardGap) + CardW * 0.5f) - cx) / (CardW + CardGap);
            if (d > 6f) continue;
            float k = 1f - Mathf.Clamp01(d);
            float sc = Mathf.Lerp(0.84f, 1.06f, k);
            cards[i].rt.localScale = new Vector3(sc, sc, 1f);
            cards[i].rt.anchoredPosition = new Vector2(i * (CardW + CardGap) + CardW * 0.5f, 14f * k);
            cards[i].ring.color = WithAlpha(catalog.skins[i].RarityColor, Mathf.Lerp(0.18f, 1f, k));
        }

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
            bool buyable = !SaveSystem.Owns(sk.id) && (IsVideoSkin(sk) ? Ads.RewardedReady : CanAfford(sk));
            if (IsVideoSkin(sk) && !SaveSystem.Owns(sk.id) && videoReadyShown != Ads.RewardedReady) RefreshPrimary();
            float b = buyable ? 1f + 0.025f * Mathf.Sin(stageTime * 5f) : 1f;
            primaryRt.localScale = new Vector3(b, b, 1f);
        }

        // denied tap: a red pulse and a shake on the button
        if (denyT > 0f)
        {
            denyT = Mathf.Max(0f, denyT - dt);
            float k = denyT / 0.45f;
            primaryImg.color = Color.Lerp(deniedFrom, menu.danger, Mathf.Sin(k * Mathf.PI));
            primaryRt.anchoredPosition = new Vector2(Mathf.Sin(denyT * 70f) * 16f * k, PrimaryY);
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
            toastRt.anchoredPosition = new Vector2(0f, 120f + 30f * Smooth((toastT - 1.2f) / 0.4f));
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
        if (SaveSystem.Owns(sk.id)) { EquipSelected(sk, true); return; }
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
        RefreshStatus();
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
