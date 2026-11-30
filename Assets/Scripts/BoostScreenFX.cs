using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The boost / autopilot look on the SCREEN instead of round the runner (RunnerBoostFX.screenEdgeLook): a soft tinted
/// glow down both side edges that breathes with the speed, and thin speed streaks racing along the left and right
/// edges. The middle of the screen - where the runner is - stays clean. Driven by RunnerBoostFX.Amount, tinted with
/// its colour (the level's accent, or the autopilot's). Added by RunnerBoostFX; one overlay canvas under the HUD,
/// a fixed pool of images, nothing allocated per frame.
/// </summary>
public class BoostScreenFX : MonoBehaviour
{
    public RunnerBoostFX fx;

    const int StreakCount = 22;
    const float EdgeWidth = 260f;      // reference px (1080 x 1920)
    const float StreakZone = 170f;     // streaks live this far in from each side edge

    Canvas canvas;
    RectTransform root;
    Image edgeL, edgeR, edgeTop, edgeBottom;
    RectTransform[] streaks;
    Image[] streakImgs;
    float[] speed, life, age;
    float t;
    static Sprite edgeSprite, streakSprite;

    void Start() => Build();

    void OnDestroy() { if (canvas != null) Destroy(canvas.gameObject); }

    void Build()
    {
        var go = new GameObject("BoostScreenFX", typeof(RectTransform));
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -20;   // under every HUD canvas
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)go.transform;

        edgeSprite ??= MakeEdge();
        streakSprite ??= MakeStreak();

        edgeL = Edge("EdgeL", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(EdgeWidth, 0f), 0f);
        edgeR = Edge("EdgeR", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(EdgeWidth, 0f), 180f);
        edgeTop = Edge("EdgeT", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, EdgeWidth * 0.55f), -90f);
        edgeBottom = Edge("EdgeB", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, EdgeWidth * 0.55f), 90f);

        streaks = new RectTransform[StreakCount];
        streakImgs = new Image[StreakCount];
        speed = new float[StreakCount]; life = new float[StreakCount]; age = new float[StreakCount];
        for (int i = 0; i < StreakCount; i++)
        {
            var s = new GameObject("Streak", typeof(RectTransform), typeof(Image));
            s.transform.SetParent(root, false);
            var img = s.GetComponent<Image>();
            img.sprite = streakSprite;
            img.raycastTarget = false;
            streakImgs[i] = img;
            streaks[i] = (RectTransform)s.transform;
            Respawn(i, true);
        }
        go.SetActive(false);
    }

    Image Edge(string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 size, float rot)
    {
        // the gradient sprite fades left to right; each edge is the same image turned to face inwards
        var g = new GameObject(name, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(root, false);
        var rt = (RectTransform)g.transform;
        var img = g.GetComponent<Image>();
        img.sprite = edgeSprite;
        img.raycastTarget = false;
        bool vertical = Mathf.Abs(rot) == 90f;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        if (vertical)
        {
            // rotated 90: its width runs along the screen's height - size it in its own frame
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, aMin.y);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(size.y, 3000f);
            rt.anchoredPosition = Vector2.zero;
        }
        else
        {
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            if (rot == 180f) rt.pivot = new Vector2(0f, 0.5f);
        }
        rt.localEulerAngles = new Vector3(0f, 0f, rot);
        return img;
    }

    void Respawn(int i, bool scatter)
    {
        bool left = (i & 1) == 0;
        float w = root.rect.width > 1f ? root.rect.width : 1080f;
        float h = root.rect.height > 1f ? root.rect.height : 1920f;
        float inset = Random.Range(6f, StreakZone) * Random.Range(0.35f, 1f);
        float x = left ? -w * 0.5f + inset : w * 0.5f - inset;
        float len = Random.Range(140f, 420f);
        RectTransform rt = streaks[i];
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(Random.Range(3f, 7f) * (1f - inset / (StreakZone * 1.4f)), len);
        float y = scatter ? Random.Range(-h * 0.5f, h * 0.5f) : h * 0.5f + len;
        rt.anchoredPosition = new Vector2(x, y);
        speed[i] = Random.Range(2600f, 4200f);
        life[i] = (h + len * 2f) / speed[i];
        age[i] = scatter ? Random.Range(0f, life[i]) : 0f;
    }

    void LateUpdate()
    {
        if (canvas == null || fx == null) return;
        float a = fx.Amount;
        bool on = a > 0.001f;
        if (canvas.gameObject.activeSelf != on) canvas.gameObject.SetActive(on);
        if (!on) return;

        float dt = Time.deltaTime;
        t += dt;
        Color c = fx.externalOn ? fx.externalColor : fx.streakColor;
        float breathe = 0.85f + 0.15f * Mathf.Sin(t * 7f);
        float edgeA = 0.3f * a * breathe;
        edgeL.color = edgeR.color = new Color(c.r, c.g, c.b, edgeA);
        edgeTop.color = edgeBottom.color = new Color(c.r, c.g, c.b, edgeA * 0.45f);

        float h = root.rect.height > 1f ? root.rect.height : 1920f;
        Color sc = Color.Lerp(c, Color.white, 0.55f);
        for (int i = 0; i < StreakCount; i++)
        {
            age[i] += dt;
            RectTransform rt = streaks[i];
            Vector2 p = rt.anchoredPosition;
            p.y -= speed[i] * dt;
            rt.anchoredPosition = p;
            if (p.y < -h * 0.5f - rt.sizeDelta.y) { Respawn(i, false); continue; }
            // fewer streaks at part strength: the later ones in the pool show only near full boost
            float share = Mathf.Clamp01(a * StreakCount * 1.2f - i);
            float fade = Mathf.Clamp01(age[i] * 6f);
            streakImgs[i].color = new Color(sc.r, sc.g, sc.b, 0.55f * share * fade);
        }
    }

    // ------------------------------------------------------------------ sprites

    static Sprite MakeEdge()
    {
        const int W = 64;
        var tex = new Texture2D(W, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BoostEdge" };
        var px = new Color32[W * 4];
        for (int x = 0; x < W; x++)
        {
            float u = x / (float)(W - 1);
            float v = Mathf.Pow(1f - u, 2.2f);   // strong at the edge, gone well before the middle
            byte b = (byte)Mathf.RoundToInt(v * 255f);
            for (int y = 0; y < 4; y++) px[y * W + x] = new Color32(255, 255, 255, b);
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, W, 4), new Vector2(0f, 0.5f), 100f);
    }

    static Sprite MakeStreak()
    {
        const int H = 64;
        var tex = new Texture2D(4, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BoostStreak" };
        var px = new Color32[4 * H];
        for (int y = 0; y < H; y++)
        {
            float v = y / (float)(H - 1);
            float a = Mathf.Sin(v * Mathf.PI) * Mathf.Lerp(0.3f, 1f, v);   // tapered, brighter head (the top: streaks fall)
            for (int x = 0; x < 4; x++)
            {
                float e = x == 0 || x == 3 ? 0.45f : 1f;
                px[y * 4 + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * e * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, 4, H), new Vector2(0.5f, 0.5f), 100f);
    }
}
