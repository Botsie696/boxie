using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Regular (not endless) runs, added by CheckpointRunController: the endless high-score gate, but for "where you died last time".
///
///   Record  When a run dies inside the furthest unlocked level (SaveSystem.RealHighestCheckpoint), the leg it died on is
///           saved as a leg-within-that-level (so it is the same leg whichever level the next run starts from).
///   Gate    Next run, halfway along that leg, the same spinning square gate EndlessHighScore uses (theme-tinted, no
///           colliders - the runner goes straight through it).
///   Pass    As the runner gets past the gate's middle it bursts, the trail bursts, "TODAY!" pops up with
///           "BEAT LAST TRY", and an announcer says "Not this time!" over a stinger (Sfx.LastDeath + Sfx.LastDeathVoice).
///
/// Only the latest death counts (a run that dies earlier moves the gate back). Unlocking the next level moves the marker
/// on to that level (no record there yet = no gate). Purely visual + audio: nothing about the run changes.
///
///   Halfway Every level (not the last) also gets a smaller gate at the start of its middle leg: reaching it pops "50%"
///           with "TO LEVEL N" (the next level) and a little ta-daa (Sfx.Challenge), tinted with that level's colour.
/// </summary>
[DisallowMultipleComponent]
public class LastDeathMarker : MonoBehaviour
{
    public float popupSize = 0.5f, popupSeconds = 0.9f, popupRise = 150f;
    public float gateHalf = 1.9f;
    [Tooltip("Deaths this close to the level's start (legs) get no gate - nothing to beat yet.")]
    public int minLeg = 3;
    [Tooltip("Seconds after the stinger the voice comes in.")]
    public float voiceDelay = 0.12f;

    CheckpointRunController ctl;
    CheckpointSet checkpoints;
    DynamicPathGenerator gen;
    CubeRailRunner runner;
    RunnerTrailFX trail;
    Camera cam;
    string scene;
    bool wasOver, placed, passed;
    int level, targetSerial = -1, targetLeg, lastScore;
    float nextScan, voiceAt = -1f;
    EndlessHighScore.Gate gate, altGate;     // altGate: the same gate on the other branch of a 3.15 fork (same serial)
    DynamicPathGenerator.Segment deathSeg;
    Vector3 gateFwd, altFwd;
    Material gateMat;
    Color accent = new Color(1f, 0.82f, 0.25f), outline = new Color(0.25f, 0.1f, 0f, 0.85f);
    Color popAccent, popOutline;

    // halfway gate of the level the runner is in
    int halfLevel, halfSerial;
    bool halfPlaced, halfDone;
    float halfScan;
    EndlessHighScore.Gate halfGate, halfAltGate;
    DynamicPathGenerator.Segment halfSeg;
    Material halfMat;
    Color halfAccent, halfOutline;

    RectTransform canvasRect, popup;
    Text bigText, smallText;
    Outline bigOutline;
    float popupT = -1f;

    public void Init(CheckpointRunController controller, CheckpointSet set) { ctl = controller; checkpoints = set; }

    static string Key(string scene, int level) => "RunnerLastDeath_" + GameLaunchRequest.SaveScene(scene) + "_L" + level;

    void Start()
    {
        gen = FindFirstObjectByType<DynamicPathGenerator>();
        runner = FindFirstObjectByType<CubeRailRunner>();
        trail = runner != null ? runner.GetComponent<RunnerTrailFX>() : null;
        scene = gameObject.scene.name;
        BuildUI();
        Arm();
    }

    void OnDestroy()
    {
        if (canvasRect != null) Destroy(canvasRect.gameObject);
        if (gateMat != null) Destroy(gateMat);
        if (halfMat != null) Destroy(halfMat);
    }

    int MaxLevel => ctl != null ? ctl.MaxCheckpoint : 10;

    /// <summary>The level a leg serial lies in: level n runs from CheckpointLeg(n - 1) up to the next door.</summary>
    int LevelOf(int serial)
    {
        int n = 1;
        while (n < MaxLevel && gen.CheckpointLeg(n) <= serial) n++;
        return n;
    }

    void Arm()
    {
        placed = passed = false;
        if (gate != null) Destroy(gate.gameObject);
        if (altGate != null) Destroy(altGate.gameObject);
        gate = altGate = null;
        deathSeg = null;
        targetSerial = -1;
        if (halfGate != null) Destroy(halfGate.gameObject);
        if (halfAltGate != null) Destroy(halfAltGate.gameObject);
        halfGate = halfAltGate = null;
        halfSeg = null;
        halfLevel = 0;
        if (gen == null || EndlessRun.Active) return;
        level = Mathf.Clamp(SaveSystem.RealHighestCheckpoint, 1, MaxLevel);
        targetLeg = PlayerPrefs.GetInt(Key(scene, level), 0);
        if (targetLeg < minLeg) return;
        targetSerial = gen.CheckpointLeg(level - 1) + targetLeg - 1;
        if (level < MaxLevel && targetSerial >= gen.CheckpointLeg(level)) { targetSerial = -1; return; }   // stale (level got shorter)
        SetTheme(checkpoints != null ? checkpoints.Get(level) : null);
    }

    void SetTheme(CheckpointProfile theme)
    {
        if (theme == null) return;
        Tint(theme, out accent, out outline);
        if (gateMat != null) { Destroy(gateMat); gateMat = null; }
    }

    /// <summary>A level's accent (bright) and popup outline (dark) from its locked-tease colour, as EndlessHighScore does.</summary>
    static void Tint(CheckpointProfile theme, out Color bright, out Color dark)
    {
        bright = new Color(1f, 0.82f, 0.25f); dark = new Color(0.25f, 0.1f, 0f, 0.85f);
        if (theme == null) return;
        Color.RGBToHSV(theme.lockedTeaseColor, out float h, out float s, out float v);
        bright = Color.HSVToRGB(h, Mathf.Clamp(s, 0.35f, 0.9f), Mathf.Max(v, 0.9f));
        Color.RGBToHSV(bright, out h, out s, out v);
        Color d = Color.HSVToRGB(h, Mathf.Min(1f, s + 0.15f), 0.28f);
        dark = new Color(d.r, d.g, d.b, 0.85f);
    }

    void Update()
    {
        if (gen == null || runner == null || EndlessRun.Active || gen.tutorialActive) return;

        bool over = runner.IsGameOver;
        if (over && !wasOver) RecordDeath();
        wasOver = over;
        if (gen.Score < lastScore) Arm();     // a restart (not a revive): the path starts again, the new death is saved
        lastScore = gen.Score;

        if (voiceAt >= 0f && Time.unscaledTime >= voiceAt) { voiceAt = -1f; GameAudio.Play(Sfx.LastDeathVoice); }
        AnimatePopup(Time.unscaledDeltaTime);
        if (!over) UpdateHalfway();
        if (targetSerial < 0 || passed || over) return;

        if (!placed && Time.time >= nextScan) { nextScan = Time.time + 0.25f; TryPlace(); }
        if (altGate == null && deathSeg != null && deathSeg.forkAlt != null)
            altGate = ForkTwinGate(deathSeg.forkAlt, false, gateHalf, GateMaterial(), true, "LastDeathGate (other branch)", out altFwd);

        int s = gen.Score;
        bool beyond = s > targetSerial;
        if (!beyond && s == targetSerial)
        {
            // the gate on the branch the runner is on: the nearer one
            Vector3 rp = runner.transform.position;
            EndlessHighScore.Gate g = gate; Vector3 f = gateFwd;
            if (altGate != null && (g == null || (altGate.transform.position - rp).sqrMagnitude < (g.transform.position - rp).sqrMagnitude)) { g = altGate; f = altFwd; }
            beyond = g != null && Vector3.Dot(rp - g.transform.position, f) > 0f;
        }
        if (beyond && runner.IsRunning) Pass();
    }

    // ------------------------------------------------------------------ halfway (every level but the last)

    void UpdateHalfway()
    {
        int lv = LevelOf(gen.Score);
        if (lv != halfLevel)
        {
            halfLevel = lv;
            halfPlaced = false;
            halfGate = halfAltGate = null;   // the old ones burst (or go with their legs)
            halfSeg = null;
            int a = gen.CheckpointLeg(lv - 1), b = gen.CheckpointLeg(lv);
            halfSerial = a + (b - a) / 2;
            halfDone = lv >= MaxLevel || b - a < 6 || gen.Score >= halfSerial;   // last level: no next level to count to
            if (!halfDone)
            {
                Tint(checkpoints != null ? checkpoints.Get(lv) : null, out halfAccent, out halfOutline);
                if (halfMat != null) { Destroy(halfMat); halfMat = null; }
            }
        }
        if (halfDone) return;
        if (!halfPlaced && Time.time >= halfScan) { halfScan = Time.time + 0.25f; TryPlaceHalf(); }
        if (halfAltGate == null && halfSeg != null && halfSeg.forkAlt != null)
            halfAltGate = ForkTwinGate(halfSeg.forkAlt, true, gateHalf * 0.85f, halfMat, false, "HalfwayGate (other branch)", out _);
        if (gen.Score >= halfSerial && runner.IsRunning)
        {
            halfDone = true;
            if (halfGate != null) halfGate.Burst();
            if (halfAltGate != null) halfAltGate.Burst();
            if (trail != null) trail.SmallBurst(halfAccent, 8f);
            GameAudio.Play(Sfx.Challenge);
            ShowPopup("50%", "TO LEVEL " + (halfLevel + 1), halfAccent, halfOutline);
        }
    }

    // At the start of the middle leg (the score ticks to it as the runner arrives - like EndlessHighScore's gates).
    void TryPlaceHalf()
    {
        for (int i = gen.SegmentCount - 1; i >= 0; i--)
        {
            DynamicPathGenerator.Segment seg = gen.SegmentAt(i);
            if (seg == null || seg.serial > halfSerial) continue;
            if (seg.serial < halfSerial || seg.cubes.Count < 3) return;
            GameObject cube = seg.cubes[Mathf.Min(2, seg.cubes.Count - 1)];
            if (cube == null) return;
            Vector3 fwd = seg.direction.sqrMagnitude > 0.01f ? seg.direction.normalized : Vector3.forward;
            if (halfMat == null) halfMat = MakeMat(halfAccent, "HalfwayGate (runtime)");
            halfGate = EndlessHighScore.Gate.Create(cube.transform, fwd, gen.cubeSize, gateHalf * 0.85f, halfMat, false);
            halfGate.name = "HalfwayGate";
            halfSeg = seg;
            halfPlaced = true;
            return;
        }
    }

    void RecordDeath()
    {
        int serial = gen.Score;
        int lv = LevelOf(serial);
        if (lv != Mathf.Clamp(SaveSystem.RealHighestCheckpoint, 1, MaxLevel)) return;   // only the furthest unlocked level
        int leg = serial - gen.CheckpointLeg(lv - 1) + 1;
        if (leg < 1) return;
        PlayerPrefs.SetInt(Key(scene, lv), leg);
    }

    // Halfway along the death leg, once the generator has laid it.
    void TryPlace()
    {
        if (gen.Score > targetSerial) { placed = true; return; }   // already behind (a start further on)
        for (int i = gen.SegmentCount - 1; i >= 0; i--)
        {
            DynamicPathGenerator.Segment seg = gen.SegmentAt(i);
            if (seg == null || seg.serial > targetSerial) continue;
            if (seg.serial < targetSerial) return;           // not laid yet
            if (seg.cubes.Count < 2) return;
            GameObject cube = seg.cubes[seg.cubes.Count / 2];
            if (cube == null) return;
            gateFwd = seg.direction.sqrMagnitude > 0.01f ? seg.direction.normalized : Vector3.forward;
            gate = EndlessHighScore.Gate.Create(cube.transform, gateFwd, gen.cubeSize, gateHalf, GateMaterial(), true);
            gate.name = "LastDeathGate";
            deathSeg = seg;
            placed = true;
            return;
        }
    }

    /// <summary>3.15 forks: the other branch's leg carries the same serial, so the gate stands on it too (same spot: the
    /// start of the leg for the halfway gate, its middle for the last-death gate). Null until that leg is laid.</summary>
    EndlessHighScore.Gate ForkTwinGate(DynamicPathGenerator.Segment alt, bool atStart, float half, Material mat, bool big, string name, out Vector3 fwd)
    {
        fwd = Vector3.forward;
        if (alt == null || mat == null || alt.cubes.Count < (atStart ? 3 : 2)) return null;
        GameObject cube = alt.cubes[atStart ? Mathf.Min(2, alt.cubes.Count - 1) : alt.cubes.Count / 2];
        if (cube == null) return null;
        fwd = alt.direction.sqrMagnitude > 0.01f ? alt.direction.normalized : Vector3.forward;
        var g = EndlessHighScore.Gate.Create(cube.transform, fwd, gen.cubeSize, half, mat, big);
        g.name = name;
        return g;
    }

    void Pass()
    {
        passed = true;
        if (gate != null) gate.Burst();
        if (altGate != null) altGate.Burst();
        if (trail != null) trail.CloseCallBurst(accent);
        GameAudio.Play(Sfx.LastDeath);
        voiceAt = Time.unscaledTime + voiceDelay;
        ShowPopup("TODAY!", "BEAT LAST TRY", accent, outline);
    }

    void ShowPopup(string big, string small, Color bright, Color dark)
    {
        if (bigText == null) return;
        bigText.text = big;
        smallText.text = small;
        popAccent = bright; popOutline = dark;
        popupT = 0f;
        popup.gameObject.SetActive(true);
    }

    Material GateMaterial()
    {
        if (gateMat == null) gateMat = MakeMat(accent, "LastDeathGate (runtime)");
        return gateMat;
    }

    static Material MakeMat(Color accent, string name)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var gateMat = new Material(sh) { name = name };
        if (gateMat.HasProperty("_BaseColor")) gateMat.SetColor("_BaseColor", accent * 0.35f);
        if (gateMat.HasProperty("_Color")) gateMat.SetColor("_Color", accent);
        if (gateMat.HasProperty("_Smoothness")) gateMat.SetFloat("_Smoothness", 0.2f);
        gateMat.EnableKeyword("_EMISSION");
        gateMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        if (gateMat.HasProperty("_EmissionColor")) gateMat.SetColor("_EmissionColor", accent * 2.2f);
        return gateMat;
    }

    // ------------------------------------------------------------------ popup (EndlessHighScore's look: CloseCallFX motion, theme colour)

    static float EaseOutBack(float x) { const float c = 2.2f; x -= 1f; return 1f + (c + 1f) * x * x * x + c * x * x; }

    void AnimatePopup(float dt)
    {
        if (popup == null || popupT < 0f) return;
        if (cam == null) cam = Camera.main;
        popupT += dt;
        float u = popupT / popupSeconds;
        if (u >= 1f || cam == null) { popupT = -1f; popup.gameObject.SetActive(false); return; }
        Vector3 sp = cam.WorldToScreenPoint(runner.transform.position);
        if (sp.z < 0f) { popup.gameObject.SetActive(false); return; }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 local);
        float pop = EaseOutBack(Mathf.Clamp01(u / 0.22f));
        float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.15f) / 0.85f));
        float fade = 1f - Mathf.Clamp01((u - 0.6f) / 0.4f);
        popup.anchoredPosition = local + new Vector2(-70f, 95f + popupRise * rise);
        popup.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, pop) * popupSize * (1f + 0.08f * Mathf.Sin(u * Mathf.PI));
        popup.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(12f, -4f, Mathf.Clamp01(u / 0.3f)));
        Color accent = popAccent, outline = popOutline;
        Color c = Color.Lerp(Color.white, accent, Mathf.Clamp01(u * 3f)); c.a = fade;
        bigText.color = c;
        bigOutline.effectColor = new Color(outline.r, outline.g, outline.b, outline.a * fade);
        smallText.color = new Color(Mathf.Lerp(1f, accent.r, 0.5f), Mathf.Lerp(1f, accent.g, 0.5f), Mathf.Lerp(1f, accent.b, 0.5f), fade * Mathf.Clamp01((u - 0.08f) * 6f));
    }

    void BuildUI()
    {
        var canvasGO = new GameObject("LastDeathCanvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 101;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = (RectTransform)canvasGO.transform;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var root = new GameObject("LastDeathPopup", typeof(RectTransform));
        root.transform.SetParent(canvasGO.transform, false);
        popup = (RectTransform)root.transform;
        popup.anchorMin = popup.anchorMax = popup.pivot = new Vector2(0.5f, 0.5f);
        popup.sizeDelta = new Vector2(320f, 220f);
        bigText = MakeText(popup, "Number", font, 132, new Vector2(0f, 20f), new Vector2(320f, 160f));
        bigOutline = bigText.gameObject.AddComponent<Outline>();
        bigOutline.effectDistance = new Vector2(5f, -5f);
        var sh = bigText.gameObject.AddComponent<Shadow>();
        sh.effectDistance = new Vector2(0f, -8f);
        sh.effectColor = new Color(0f, 0f, 0f, 0.35f);
        smallText = MakeText(popup, "Label", font, 44, new Vector2(0f, -62f), new Vector2(400f, 60f));
        smallText.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -3f);
        root.SetActive(false);
    }

    static Text MakeText(Transform parent, string name, Font font, int size, Vector2 pos, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = box;
        return t;
    }

    // ------------------------------------------------------------------ test helpers (play mode)

    /// <summary>Pretend the last run died on leg `leg` of the furthest unlocked level, and re-arm now.</summary>
    public static string Pretend(int leg)
    {
        var m = FindFirstObjectByType<LastDeathMarker>();
        if (m == null) return "no LastDeathMarker in the scene";
        int lv = Mathf.Clamp(SaveSystem.RealHighestCheckpoint, 1, m.MaxLevel);
        PlayerPrefs.SetInt(Key(m.scene, lv), leg);
        m.Arm();
        return "level " + lv + " leg " + leg + " -> serial " + m.targetSerial;
    }
}
