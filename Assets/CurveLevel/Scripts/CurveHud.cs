using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CurveLevel
{
    /// <summary>Curve level HUD, built in code: score, best, coins, the ready card and the game-over card.</summary>
    [DisallowMultipleComponent]
    public class CurveHud : MonoBehaviour
    {
        public TMP_FontAsset scoreFont;
        public TMP_FontAsset labelFont;
        public string title = "CRIMSON CURVES";
        public string subtitle = "endless  -  curved track prototype";
        public Color accent = new Color(1f, 0.84f, 0.89f, 1f);
        public Color coinColour = new Color(1f, 0.83f, 0.25f, 1f);

        TextMeshProUGUI score, best, coins, titleText, subText, prompt, hint, overScore, overBest, overCause, modeText, modeBlurb, flash;
        RectTransform ready, over, playing, modePill;
        Image dim;
        float coinPop, flashT = -1f;
        int shownScore = -1;
        float scorePop;

        void Awake() { Build(); }

        void Build()
        {
            var canvasGo = new GameObject("CurveHudCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform root = canvasGo.GetComponent<RectTransform>();

            dim = NewImage(root, "Dim", new Color(0.05f, 0.02f, 0.09f, 0f));
            Stretch(dim.rectTransform);

            playing = NewRect(root, "Playing"); Stretch(playing);
            score = NewText(playing, "Score", scoreFont, 150f, Color.white, TextAlignmentOptions.Center);
            Place(score.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(700f, 180f));
            best = NewText(playing, "Best", labelFont, 40f, new Color(accent.r, accent.g, accent.b, 0.75f), TextAlignmentOptions.Center);
            Place(best.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -355f), new Vector2(600f, 60f));
            coins = NewText(playing, "Coins", scoreFont, 64f, coinColour, TextAlignmentOptions.Right);
            Place(coins.rectTransform, new Vector2(1f, 1f), new Vector2(-336f, -170f), new Vector2(400f, 90f));   // right edge just left of the icon
            Image coinDot = NewImage(playing, "CoinIcon", coinColour);
            coinDot.sprite = CircleSprite();
            Place(coinDot.rectTransform, new Vector2(1f, 1f), new Vector2(-95f, -170f), new Vector2(54f, 54f));

            ready = NewRect(root, "Ready"); Stretch(ready);
            titleText = NewText(ready, "Title", scoreFont, 104f, Color.white, TextAlignmentOptions.Center);
            Place(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1000f, 140f));
            titleText.text = title;
            subText = NewText(ready, "Subtitle", labelFont, 40f, accent, TextAlignmentOptions.Center);
            Place(subText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 240f), new Vector2(1000f, 60f));
            subText.text = subtitle;
            prompt = NewText(ready, "Prompt", scoreFont, 70f, Color.white, TextAlignmentOptions.Center);
            Place(prompt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 430f), new Vector2(1000f, 100f));
            prompt.text = "TAP TO START";
            hint = NewText(ready, "Hint", labelFont, 36f, new Color(accent.r, accent.g, accent.b, 0.85f), TextAlignmentOptions.Center);
            Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 300f), new Vector2(980f, 140f));
            hint.text = "tap left / right to roll round the leg\nride the ARROW face round every curve";

            // difficulty: tap the pill (or keys 1-4) to change; saved for the curve level only
            Image pill = NewImage(ready, "ModePill", new Color(1f, 1f, 1f, 0.10f));
            pill.raycastTarget = true;
            modePill = pill.rectTransform;
            Place(modePill, new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(560f, 110f));
            modeText = NewText(modePill, "Mode", scoreFont, 64f, Color.white, TextAlignmentOptions.Center);
            Stretch(modeText.rectTransform);
            modeBlurb = NewText(ready, "ModeBlurb", labelFont, 34f, new Color(accent.r, accent.g, accent.b, 0.8f), TextAlignmentOptions.Center);
            Place(modeBlurb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(1000f, 56f));

            flash = NewText(playing, "Flash", scoreFont, 72f, new Color(1f, 0.55f, 0.75f, 1f), TextAlignmentOptions.Center);
            Place(flash.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -450f), new Vector2(900f, 110f));
            flash.alpha = 0f;

            over = NewRect(root, "Over"); Stretch(over);
            overScore = NewText(over, "OverScore", scoreFont, 190f, Color.white, TextAlignmentOptions.Center);
            Place(overScore.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(900f, 240f));
            overBest = NewText(over, "OverBest", labelFont, 48f, accent, TextAlignmentOptions.Center);
            Place(overBest.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(900f, 70f));
            overCause = NewText(over, "OverCause", labelFont, 38f, new Color(accent.r, accent.g, accent.b, 0.7f), TextAlignmentOptions.Center);
            Place(overCause.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(900f, 60f));
            var again = NewText(over, "Again", scoreFont, 70f, Color.white, TextAlignmentOptions.Center);
            Place(again.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 430f), new Vector2(1000f, 100f));
            again.text = "TAP TO RESTART";

            ShowReady(0);
        }

        // ------------------------------------------------------------------ states

        public void ShowReady(int bestScore)
        {
            ready.gameObject.SetActive(true);
            over.gameObject.SetActive(false);
            playing.gameObject.SetActive(true);
            dim.color = new Color(dim.color.r, dim.color.g, dim.color.b, 0.25f);
            SetScore(0);
            SetCoins(0);
            best.text = bestScore > 0 ? "BEST " + bestScore : "";
        }

        public void ShowRunning()
        {
            ready.gameObject.SetActive(false);
            over.gameObject.SetActive(false);
            playing.gameObject.SetActive(true);
            dim.color = new Color(dim.color.r, dim.color.g, dim.color.b, 0f);
        }

        public void ShowOver(int finalScore, int bestScore, bool newBest, string cause, CurveMode mode)
        {
            over.gameObject.SetActive(true);
            ready.gameObject.SetActive(false);
            playing.gameObject.SetActive(false);
            dim.color = new Color(dim.color.r, dim.color.g, dim.color.b, 0.5f);
            overScore.text = finalScore.ToString();
            overBest.text = (newBest ? "NEW BEST!" : "BEST " + bestScore) + "   -   " + CurveDifficulty.Name(mode);
            overCause.text = cause == "curve" ? "off the curve - ride the arrow face" : cause == "obstacle" ? "hit an obstacle" : "";
        }

        public void ShowDifficulty(CurveMode m)
        {
            if (modeText == null) return;
            modeText.text = "< " + CurveDifficulty.Name(m) + " >";
            modeBlurb.text = CurveDifficulty.Blurb(m) + "   (tap to change)";
        }

        /// <summary>True when a screen point (pixels) is on the difficulty pill of the ready card.</summary>
        public bool DifficultyHit(Vector2 screenPos) =>
            modePill != null && modePill.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(modePill, screenPos, null);

        /// <summary>A short word under the score (FASTER!).</summary>
        public void Flash(string text)
        {
            if (flash == null) return;
            flash.text = text;
            flashT = 0f;
        }

        public void SetScore(int value)
        {
            if (value != shownScore && shownScore >= 0 && value > shownScore) scorePop = 1f;
            shownScore = value;
            score.text = value.ToString();
        }

        public void SetCoins(int value)
        {
            coins.text = value.ToString();
            coinPop = 1f;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            scorePop = Mathf.MoveTowards(scorePop, 0f, dt * 5f);
            coinPop = Mathf.MoveTowards(coinPop, 0f, dt * 6f);
            if (score != null) score.rectTransform.localScale = Vector3.one * (1f + 0.12f * scorePop);
            if (coins != null) coins.rectTransform.localScale = Vector3.one * (1f + 0.15f * coinPop);
            if (flash != null && flashT >= 0f)
            {
                flashT += dt;
                float a = flashT < 0.15f ? flashT / 0.15f : 1f - Mathf.Clamp01((flashT - 0.75f) / 0.4f);
                flash.alpha = a;
                flash.rectTransform.localScale = Vector3.one * (1f + 0.25f * Mathf.Clamp01(1f - flashT / 0.25f));
                if (flashT > 1.2f) { flashT = -1f; flash.alpha = 0f; }
            }
            if (prompt != null && prompt.gameObject.activeInHierarchy)
                prompt.alpha = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.4f));
        }

        // ------------------------------------------------------------------ helpers

        static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        static Image NewImage(Transform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        static TextMeshProUGUI NewText(Transform parent, string name, TMP_FontAsset font, float size, Color c, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        static Sprite circle;
        static Sprite CircleSprite()
        {
            if (circle != null) return circle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "CurveCoinDot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - n * 0.5f + 0.5f, dy = y - n * 0.5f + 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(n * 0.5f - 1f - d);
                    float ring = Mathf.Clamp01(Mathf.Abs(d - n * 0.3f) < 2.2f ? 1f : 0f);
                    byte v = (byte)(255 * (1f - 0.25f * ring));
                    px[y * n + x] = new Color32(v, v, v, (byte)(255 * a));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return circle;
        }
    }
}
