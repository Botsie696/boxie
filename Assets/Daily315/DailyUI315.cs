using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>Procedural icons for the 3.15 daily features (white, tinted by the Image).</summary>
public static class DailyIcons315
{
    static Sprite gift, bell, calendar;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { gift = bell = calendar = null; }

    delegate float Sdf(float x, float y);

    static Sprite Draw(int size, Sdf sdf)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        float k = size / 128f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / k, fy = (y + 0.5f) / k;
                float a = Mathf.Clamp01(0.5f - sdf(fx, fy) * k);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static float Circ(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
    static float Box(float x, float y, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x - cx) - hx + r, qy = Mathf.Abs(y - cy) - hy + r;
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    /// <summary>A present: box, lid, a ribbon cut through both and a bow on top.</summary>
    public static Sprite Gift => gift != null ? gift : gift = Draw(128, (x, y) =>
    {
        float body = Box(x, y, 64, 42, 38, 30, 6);
        float lid = Box(x, y, 64, 84, 46, 10, 4);
        float bow = Mathf.Min(Mathf.Abs(Circ(x, y, 50, 104, 11)) - 4.5f, Mathf.Abs(Circ(x, y, 78, 104, 11)) - 4.5f);
        float shape = Mathf.Min(Mathf.Min(body, lid), bow);
        float ribbonGap = 5f - Mathf.Abs(x - 64f);           // > 0 inside the ribbon stripe
        return Mathf.Max(shape, y < 95f ? ribbonGap : -10f);
    });

    /// <summary>A bell with a clapper and a knob.</summary>
    public static Sprite Bell => bell != null ? bell : bell = Draw(128, (x, y) =>
    {
        float dome = Mathf.Max(Circ(x, y, 64, 76, 30), 60f - y);
        float waist = Box(x, y, 64, 58, 30, 14, 2);
        float flare = Box(x, y, 64, 42, 42, 6, 5);
        float clapper = Circ(x, y, 64, 27, 9);
        float knob = Circ(x, y, 64, 108, 7);
        return Mathf.Min(Mathf.Min(Mathf.Min(dome, waist), flare), Mathf.Min(clapper, knob));
    });

    /// <summary>A calendar page with two rings.</summary>
    public static Sprite Calendar => calendar != null ? calendar : calendar = Draw(128, (x, y) =>
    {
        float page = Mathf.Abs(Box(x, y, 64, 56, 44, 40, 10)) - 6f;
        float bar = Box(x, y, 64, 82, 44, 12, 6);
        float rings = Mathf.Min(Box(x, y, 44, 102, 5, 12, 4), Box(x, y, 84, 102, 5, 12, 4));
        float dot = Box(x, y, 64, 46, 12, 12, 3);
        return Mathf.Min(Mathf.Min(page, bar), Mathf.Min(rings, dot));
    });
}

/// <summary>
/// One still render of a shop character (or cube skin) into a new RenderTexture - the shop's portrait shot, for screens
/// without the shop (the 3.15 death screen, the daily sheet). Built high above and far from everything (lit by the scene's
/// own lights, as the shop's), rendered once with fog off, torn down the same frame. The caller owns (and releases) the texture.
/// </summary>
public static class CharacterPortrait315
{
    static readonly Vector3 Origin = new Vector3(-7000f, 3000f, 0f);

    public static RenderTexture Render(CubeSkin sk, int size, Color bg)
    {
        if (sk == null) return null;
        var rt = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32) { name = "Portrait315_" + sk.id };
        var holder = new GameObject("PortraitRig315");
        holder.transform.position = Origin;
        var camGo = new GameObject("PortraitCam");
        camGo.transform.SetParent(holder.transform, false);
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = bg;
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 12f;
        cam.cullingMask = ~((1 << MenuDioramaRig.BackdropLayer) | (1 << 5));
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        camGo.transform.localPosition = new Vector3(0f, 0f, -2.9f);

        GameObject subject;
        if (sk.characterPrefab != null)
        {
            subject = Object.Instantiate(sk.characterPrefab, holder.transform, false);
            subject.transform.localPosition = new Vector3(0f, -0.02f, 0.2f);
            subject.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f) * Quaternion.Euler(0f, 150f, 0f);
            subject.transform.localScale = Vector3.one;
            var soul = subject.GetComponent<SoulCharacter>();
            if (soul != null) soul.PoseStill();
            var hero = subject.GetComponent<HeroCharacter>();
            if (hero != null) hero.PoseStill();
        }
        else
        {
            subject = new GameObject("Cube", typeof(MeshFilter), typeof(MeshRenderer));
            subject.transform.SetParent(holder.transform, false);
            subject.GetComponent<MeshFilter>().sharedMesh = sk.mesh != null ? sk.mesh : Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var mr = subject.GetComponent<MeshRenderer>();
            if (sk.material != null) mr.sharedMaterial = sk.material;
            else
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit != null) mr.sharedMaterial = new Material(lit) { color = sk.uiColor };
            }
            subject.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            subject.transform.localRotation = Quaternion.Euler(-24f, 38f, -6f);
        }
        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
        RenderSettings.fog = fog;
        subject.SetActive(false);
        Object.Destroy(holder);
        return rt;
    }
}

/// <summary>
/// Menu: "NEW CHARACTER!" - a character won from the daily calendar or the daily challenges, big, in its rarity colour.
/// It is unlocked, not equipped ("waiting in your SHOP"). A tap (after a short lock) closes it.
/// </summary>
public class CharacterReveal315 : MonoBehaviour
{
    public static bool IsOpen => current != null;
    static CharacterReveal315 current;

    TMP_FontAsset fTitle, fBody;
    System.Action onDone;
    CubeSkin skin;
    RenderTexture rt;
    RectTransform card, portrait, rays, fx;
    Image dim;
    CanvasGroup group;
    float t;
    bool closing;

    public static CharacterReveal315 Show(CubeSkin sk, TMP_FontAsset title, TMP_FontAsset body, System.Action done = null)
    {
        if (sk == null) { done?.Invoke(); return null; }
        if (current != null) Destroy(current.gameObject);
        var go = new GameObject("CharacterReveal315", typeof(RectTransform));
        var r = go.AddComponent<CharacterReveal315>();
        r.fTitle = title; r.fBody = body != null ? body : title; r.onDone = done; r.skin = sk;
        current = r;
        r.Build();
        return r;
    }

    void OnDestroy()
    {
        if (current == this) current = null;
        if (rt != null) { rt.Release(); Destroy(rt); }
    }

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 480;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        if (FindFirstObjectByType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        Color rc = skin.RarityColor;
        dim = ChUI.Img(transform, "Dim", null, new Color(0.01f, 0.015f, 0.05f, 0f));
        MainMenuController.Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        var b = dim.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(Close);

        RectTransform safe = ChUI.Rect(transform, "Safe");
        MainMenuController.Stretch(safe);
        safe.gameObject.AddComponent<SafeArea>();
        group = safe.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        card = ChUI.Rect(safe, "Card");
        ChUI.Place(card, new Vector2(0f, 40f), new Vector2(900f, 1000f));

        // its own solid card with a rarity edge, so the screen behind never competes with the words
        var edge = ChUI.Pill(card, "Edge", new Color(rc.r, rc.g, rc.b, 0.9f), 120f, 66f);
        ChUI.Place(edge.rectTransform, new Vector2(0f, 0f), new Vector2(868f, 1048f));
        var panel = ChUI.Pill(card, "Panel", new Color(0.05f, 0.065f, 0.13f, 1f), 120f, 62f);
        ChUI.Place(panel.rectTransform, new Vector2(0f, 0f), new Vector2(860f, 1040f));
        panel.raycastTarget = false;

        rays = ChUI.Img(card, "Rays", JourneyIcons.Rays, new Color(rc.r, rc.g, rc.b, 0.5f)).rectTransform;
        ChUI.Place(rays, new Vector2(0f, 120f), new Vector2(820f, 820f));
        var glow = ChUI.Img(card, "Glow", ChallengeIcons.Glow, new Color(rc.r, rc.g, rc.b, 0.5f));
        ChUI.Place(glow.rectTransform, new Vector2(0f, 120f), new Vector2(640f, 640f));

        portrait = ChUI.Rect(card, "Portrait");
        ChUI.Place(portrait, new Vector2(0f, 120f), new Vector2(400f, 400f));
        var disc = ChUI.Img(portrait, "Disc", MenuIcons.Round, Color.Lerp(new Color(0.08f, 0.1f, 0.2f, 1f), rc, 0.25f));
        MainMenuController.Stretch(disc.rectTransform);
        disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        rt = CharacterPortrait315.Render(skin, 512, new Color(0f, 0f, 0f, 0f));
        if (rt != null)
        {
            var face = new GameObject("Face", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            face.transform.SetParent(disc.rectTransform, false);
            MainMenuController.Stretch(face.rectTransform);
            face.texture = rt;
            face.raycastTarget = false;
        }
        var ring = ChUI.Img(portrait, "Ring", JourneyIcons.ThickRing, rc);
        MainMenuController.Stretch(ring.rectTransform);

        var ribbon = ChUI.Pill(card, "Ribbon", ChUI.Gold, 104f);
        ChUI.Place(ribbon.rectTransform, new Vector2(0f, 520f), new Vector2(640f, 104f));   // across the card's top edge
        var head = ChUI.Text(ribbon.rectTransform, "Head", fTitle, 52f, ChUI.Ink);
        MainMenuController.Stretch(head.rectTransform);
        head.rectTransform.offsetMin = new Vector2(0f, 3f);
        head.text = "NEW CHARACTER!";
        head.characterSpacing = 2f;

        var name = ChUI.Text(card, "Name", fTitle, 88f, Color.white);
        ChUI.Place(name.rectTransform, new Vector2(0f, -150f), new Vector2(880f, 110f));
        name.enableAutoSizing = true; name.fontSizeMin = 50f; name.fontSizeMax = 88f;
        name.text = skin.displayName.ToUpperInvariant();
        var rarity = ChUI.Pill(card, "Rarity", rc, 52f);
        var rt2 = ChUI.Text(rarity.rectTransform, "L", fTitle, 28f, ChUI.Ink);
        rt2.text = skin.rarity.ToString().ToUpperInvariant();
        rt2.characterSpacing = 6f;
        rt2.ForceMeshUpdate();
        ChUI.Place(rarity.rectTransform, new Vector2(0f, -240f), new Vector2(rt2.preferredWidth + 56f, 52f));
        MainMenuController.Stretch(rt2.rectTransform);
        rt2.rectTransform.offsetMin = new Vector2(0f, 2f);
        var sub = ChUI.Text(card, "Sub", fBody, 32f, new Color(1f, 1f, 1f, 0.78f));
        ChUI.Place(sub.rectTransform, new Vector2(0f, -320f), new Vector2(860f, 50f));
        sub.text = "Unlocked! Find it in the SHOP";
        var tap = ChUI.Text(card, "Tap", fBody, 28f, new Color(1f, 1f, 1f, 0.5f));
        ChUI.Place(tap.rectTransform, new Vector2(0f, -440f), new Vector2(860f, 44f));
        tap.text = "TAP TO CONTINUE";
        tap.characterSpacing = 6f;

        fx = ChUI.Rect(safe, "Fx");
        MainMenuController.Stretch(fx);
        MenuFeedback.Medium();
        GameAudio.Play(Sfx.Unlock);
        Burst(rc);
    }

    void Burst(Color c)
    {
        for (int i = 0; i < 26; i++)
        {
            float a = i / 26f * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
            Color col = i % 3 == 0 ? Color.white : (i % 3 == 1 ? c : ChUI.Gold);
            StartCoroutine(Particle(new Vector2(0f, 180f), new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(260f, 480f), col, Random.Range(20f, 40f), Random.Range(0.7f, 1.1f), 0.15f));
        }
    }

    IEnumerator Particle(Vector2 o, Vector2 travel, Color c, float size, float life, float delay)
    {
        var img = ChUI.Img(fx, "P", Random.value < 0.5f ? ChallengeIcons.Sparkle : MenuIcons.Spark, c);
        RectTransform r = img.rectTransform;
        ChUI.Place(r, o, new Vector2(size, size));
        img.enabled = false;
        float x = -delay, spin = Random.Range(-500f, 500f);
        while (x < life)
        {
            x += Time.unscaledDeltaTime;
            if (x < 0f) { yield return null; continue; }
            img.enabled = true;
            float k = x / life;
            r.anchoredPosition = o + travel * ChUI.EaseOut(k);
            r.localRotation = Quaternion.Euler(0f, 0f, spin * x);
            float s = k < 0.15f ? k / 0.15f : 1f - Mathf.Clamp01((k - 0.55f) / 0.45f);
            r.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        Destroy(img.gameObject);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        if (closing)
        {
            float k = 1f - Mathf.Clamp01((t) / 0.22f);
            group.alpha = k;
            dim.color = new Color(0.01f, 0.015f, 0.05f, 0.9f * k);
            if (t >= 0.22f) { onDone?.Invoke(); Destroy(gameObject); }
            return;
        }
        float e = ChUI.EaseOut(t / 0.25f);
        dim.color = new Color(0.01f, 0.015f, 0.05f, 0.9f * e);
        group.alpha = Mathf.Clamp01(t / 0.15f);
        float s = Mathf.LerpUnclamped(0.6f, 1f, ChUI.Back(t / 0.45f));
        card.localScale = new Vector3(s, s, 1f);
        rays.localRotation = Quaternion.Euler(0f, 0f, -t * 18f);
        float ps = 1f + 0.03f * Mathf.Sin(t * 2.4f);
        portrait.localScale = new Vector3(ps, ps, 1f);
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    void Close()
    {
        if (closing || t < 0.6f) return;   // the frantic taps of the moment do not skip it
        closing = true;
        t = 0f;
        MenuFeedback.Selection();
        GameAudio.Play(Sfx.UiTap);
    }
}
