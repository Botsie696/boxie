using System.Collections.Generic;
using CurveLevel.Quest;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CurveLevel
{
    /// <summary>
    /// Rescue quest HUD (built in code, 1080 x 1920 reference, inside the phone's safe area):
    ///   RUN     the progress to the cage (0 % -> 100 %, like the regular levels) with the caged prize beside it and a bar, the word's letter slots,
    ///           coins + diamonds top right, a flash line ("WORD COMPLETE!", "RESCUE TIME!")
    ///   READY   one card: the caged MYSTERY FRIEND, the tickets (3 a round; the timer only once one is used), the word as
    ///           letter tiles = BONUS FRIEND, TAP TO START; MAP in the corner
    ///   OVER    like the regular death screen: big %, the way to the cage, what the run kept, the letters, TAP TO RESTART + the
    ///           tickets left; MAP in the corner (out of tickets: the timer + BACK TO MAP)
    ///   REWARD  a bottom sheet over the finale: RESCUED! / TREASURE!, EQUIP, MAP
    /// The pause is NOT here: the regular levels' pause (PauseController through CurveQuestHost.AttachPause) runs the quests.
    /// No EventSystem in the curve scene: CurveGame asks <see cref="Hit"/> which button a tap landed on.
    /// </summary>
    public class CurveQuestHud : MonoBehaviour
    {
        public TMP_FontAsset titleFont, bodyFont;

        static readonly Color Gold = new Color(1f, 0.8f, 0.26f, 1f);
        static readonly Color Ink = new Color(0.1f, 0.03f, 0.12f, 1f);
        static readonly Color Panel = new Color(0.09f, 0.05f, 0.16f, 0.95f);
        static readonly Color Pink = new Color(1f, 0.5f, 0.74f, 1f);
        static readonly Color Cyan = new Color(0.45f, 0.9f, 1f, 1f);

        RectTransform safe, run, ready, over, reward, flyLayer;
        CanvasScaler scaler;
        Canvas canvas;

        // pickups fly from the runner into the HUD (the regular levels' close-call diamond does the same)
        class Flyer { public RectTransform rt; public Image img; public TextMeshProUGUI label; public Vector2 from; public RectTransform to; public float t, arc; public System.Action land; }
        readonly List<Flyer> flyers = new List<Flyer>();
        // coins: the regular levels' CoinCounterUI flight (0.5 s, eased out of the pickup then pulled in on an alternating arc,
        // counted when it lands with the icon punch) + a gold glint ring; pooled - a coin chain lands one every few frames
        class CoinFlyer { public RectTransform rt; public Vector2 from; public float t, arc; public int total; }
        readonly List<CoinFlyer> coinFlyers = new List<CoinFlyer>();
        readonly Stack<CoinFlyer> spareCoinFlyers = new Stack<CoinFlyer>();
        const int MaxCoinFlyers = 16;
        const float CoinFlySeconds = 0.5f, CoinPunchSeconds = 0.22f, CoinGlintSeconds = 0.32f;
        RectTransform coinIcon, coinGlint;
        Image coinGlintImg;
        int coinsLanded, coinSerial;
        float coinPunch, coinGlintT = -1f;
        Image dim, fade;
        float dimTarget, fadeTarget, fadeSpeed = 4f;

        // run
        TextMeshProUGUI pct, coinsText, gemsText, flash;
        RectTransform barFill, barDot, wordRow, coinPill, gemPill, cageIcon;
        Image barFillImg;
        readonly List<Image> slotBg = new List<Image>();
        readonly List<TextMeshProUGUI> slotText = new List<TextMeshProUGUI>();
        readonly List<float> slotPop = new List<float>();
        float coinPop, gemPop, pctPop, flashT = -1f;
        int shownPct = -1;

        // READY is one solid card and OVER sits on a deep wash: the moving world stays behind the words, never through them
        static readonly Color CardCol = new Color(0.115f, 0.075f, 0.2f, 0.985f);
        static readonly Color CardRim = new Color(0.68f, 0.52f, 1f, 0.42f);
        static readonly Color TileOff = new Color(1f, 1f, 1f, 0.1f);
        static readonly Color TileOn = new Color(1f, 0.92f, 0.96f, 1f);
        static readonly Color TileInk = new Color(0.45f, 0.05f, 0.22f, 1f);
        static readonly Color TicketOff = new Color(1f, 1f, 1f, 0.14f);
        static readonly Color ButtonOff = new Color(0.2f, 0.16f, 0.28f, 1f);
        static readonly Color CornerPill = new Color(1f, 1f, 1f, 0.14f);   // the regular levels' corner MENU pill
        readonly Dictionary<RectTransform, float> cardT = new Dictionary<RectTransform, float>();
        readonly List<RectTransform> cardKeys = new List<RectTransform>();
        class Bar { public RectTransform fill, dot; public float w, h; }

        // ready
        TextMeshProUGUI readyName, readySub, readyTickets, readyPrompt;
        RectTransform readyTicketRow, readyPrize, readyCard, readyHint;
        Image readyStart;
        readonly List<Image> ticketIcons = new List<Image>();
        bool readyCanStart;
        float prizeT = -1f;

        // over
        TextMeshProUGUI overHead, overPct, overCoins, overGems, againLabel, againSub;
        RectTransform overTop, overLoot, overWordRow, overTicketRow;
        Image overCoinIcon, overGemIcon;
        Bar overBar;
        readonly List<Image> overTicketIcons = new List<Image>();
        Image overMapBig;
        bool overCanRestart;

        // the bonus friend badge
        RectTransform bonusPill;
        TextMeshProUGUI bonusText;

        // reward
        TextMeshProUGUI rewTitle, rewName, rewSub, rewRun, equipLabel, playLabel, playSub;
        Image equipBg, playBg;
        RectTransform rewSheet, rewTitleRt;
        Image mapBg, screenFlash;
        TextMeshProUGUI mapLabel;
        float slamT = -1f, flashA;
        bool slammed;
        float rewT = -1f, sheetT = -1f;

        readonly Dictionary<string, RectTransform> buttons = new Dictionary<string, RectTransform>();
        readonly Dictionary<string, float> pressPop = new Dictionary<string, float>();
        Texture prizeTex;
        CurveQuest.Reward prizeReward;

        public bool Faded => fade != null && fade.color.a > 0.98f;

        void Awake() { Build(); }

        // ================================================================== build

        void Build()
        {
            var canvasGo = new GameObject("QuestHudCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)canvasGo.transform;

            dim = Img(root, "Dim", null, new Color(0.03f, 0.01f, 0.07f, 0f));
            Stretch(dim.rectTransform);
            safe = Rect(root, "Safe");
            Stretch(safe);

            BuildRun();
            BuildReady();
            BuildOver();
            BuildReward();

            screenFlash = Img(root, "ScreenFlash", null, new Color(1f, 0.97f, 0.9f, 0f));
            Stretch(screenFlash.rectTransform);
            flyLayer = Rect(root, "Flyers");
            Stretch(flyLayer);
            fade = Img(root, "Fade", null, new Color(0.04f, 0.02f, 0.08f, 1f));
            Stretch(fade.rectTransform);
            fadeTarget = 0f;
            HideAll();
        }

        void BuildRun()
        {
            run = Rect(safe, "Run"); Stretch(run);

            // the caged prize + the run's progress (0% -> 100%, like the regular levels)
            cageIcon = CageFrame(run, new Vector2(0.5f, 1f), new Vector2(-170f, -150f), 118f, false);

            pct = Text(run, "Percent", titleFont, 124f, Color.white, TextAlignmentOptions.Left);
            Place(pct.rectTransform, new Vector2(0.5f, 1f), new Vector2(90f, -150f), new Vector2(380f, 150f));
            Outline(pct, 0.18f);

            var barBg = Img(run, "Bar", Sprites.Round, new Color(0f, 0f, 0f, 0.45f));
            Place(barBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -262f), new Vector2(560f, 22f));
            barBg.type = Image.Type.Sliced;
            barFillImg = Img(barBg.rectTransform, "Fill", Sprites.Round, Gold);
            barFillImg.type = Image.Type.Sliced;
            barFill = barFillImg.rectTransform;
            barFill.anchorMin = new Vector2(0f, 0f); barFill.anchorMax = new Vector2(0f, 1f); barFill.pivot = new Vector2(0f, 0.5f);
            barFill.anchoredPosition = Vector2.zero; barFill.sizeDelta = new Vector2(22f, 0f);
            var dot = Img(barBg.rectTransform, "Dot", Sprites.Circle, Color.white);
            barDot = dot.rectTransform;
            barDot.anchorMin = barDot.anchorMax = new Vector2(0f, 0.5f);
            barDot.sizeDelta = new Vector2(38f, 38f);
            var end = Img(barBg.rectTransform, "Goal", Sprites.Bars, Gold);
            Place(end.rectTransform, new Vector2(1f, 0.5f), new Vector2(26f, 0f), new Vector2(46f, 46f));

            wordRow = Rect(run, "Word");
            Place(wordRow, new Vector2(0.5f, 1f), new Vector2(0f, -338f), new Vector2(600f, 80f));

            // wallet: coins + diamonds this run
            coinPill = Pill(run, "Coins", new Vector2(1f, 1f), new Vector2(-150f, -120f), new Vector2(240f, 84f), Sprites.Coin, Gold, out coinsText);
            gemPill = Pill(run, "Gems", new Vector2(1f, 1f), new Vector2(-150f, -214f), new Vector2(240f, 84f), Sprites.Gem, Cyan, out gemsText);
            // the regular levels' shaded gold coin (CoinCounterUI) instead of the flat gold disc, and a glint ring behind it
            coinIcon = (RectTransform)coinPill.Find("Icon");
            var coinIconImg = coinIcon.GetComponent<Image>();
            coinIconImg.sprite = Sprites.GoldCoin;
            coinIconImg.color = Color.white;
            coinGlintImg = Img(coinPill, "Glint", Sprites.Ring, new Color(1f, 0.76f, 0.2f, 0f));
            coinGlint = coinGlintImg.rectTransform;
            Place(coinGlint, new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(74f, 74f));
            coinGlint.SetSiblingIndex(coinIcon.GetSiblingIndex());

            flash = Text(run, "Flash", titleFont, 70f, Pink, TextAlignmentOptions.Center);
            Place(flash.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -470f), new Vector2(1000f, 110f));
            Outline(flash, 0.2f);
            flash.alpha = 0f;

            // a spelled word puts a bonus friend in the cage: a little badge under the cage icon
            var bonus = Img(run, "Bonus", Sprites.Round, new Color(1f, 0.5f, 0.74f, 0.95f));
            bonus.type = Image.Type.Sliced;
            bonusPill = bonus.rectTransform;
            Place(bonusPill, new Vector2(0.5f, 1f), new Vector2(-170f, -238f), new Vector2(190f, 50f));
            bonusText = Text(bonusPill, "Label", titleFont, 32f, Ink, TextAlignmentOptions.Center);
            Stretch(bonusText.rectTransform);
            bonusPill.gameObject.SetActive(false);
            // (the pause button top left is the regular levels' one - PauseController)
        }

        RectTransform Pill(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Sprite icon, Color iconCol, out TextMeshProUGUI label)
        {
            var bg = Img(parent, name, Sprites.Round, new Color(0f, 0f, 0f, 0.42f));
            bg.type = Image.Type.Sliced;
            Place(bg.rectTransform, anchor, pos, size);
            var ic = Img(bg.rectTransform, "Icon", icon, iconCol);
            Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(60f, 60f));
            label = Text(bg.rectTransform, "Value", titleFont, 56f, Color.white, TextAlignmentOptions.Right);
            Place(label.rectTransform, new Vector2(1f, 0.5f), new Vector2(-96f, 2f), new Vector2(150f, 80f));
            label.text = "0";
            return bg.rectTransform;
        }

        void BuildReady()
        {
            ready = Rect(safe, "Ready"); Stretch(ready);
            Button(ready, "map", new Vector2(0f, 1f), new Vector2(130f, -90f), new Vector2(200f, 88f), CornerPill, "<  MAP", 40f, Color.white);

            // one card; the caged friend sits on its top edge, half out of it
            readyCard = Card(ready, "Card", new Vector2(0f, -70f), new Vector2(820f, 920f));
            readyPrize = PrizeFrame(readyCard, new Vector2(0f, 420f), 400f);

            readyName = Text(readyCard, "Name", titleFont, 92f, Color.white, TextAlignmentOptions.Center);
            Place(readyName.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 135f), new Vector2(760f, 120f));
            Outline(readyName, 0.2f);
            readySub = Text(readyCard, "Sub", titleFont, 46f, Gold, TextAlignmentOptions.Center);
            Place(readySub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 62f), new Vector2(760f, 64f));

            readyTicketRow = Rect(readyCard, "Tickets");
            Place(readyTicketRow, new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(600f, 100f));
            for (int i = 0; i < CurveQuest.TicketsPerRound; i++)
            {
                var t = Img(readyTicketRow, "Ticket" + i, Sprites.Ticket, Gold);
                Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - (CurveQuest.TicketsPerRound - 1) * 0.5f) * 150f, 0f), new Vector2(130f, 84f));
                ticketIcons.Add(t);
            }
            readyTickets = Text(readyCard, "Timer", bodyFont, 32f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Center);
            Place(readyTickets.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -96f), new Vector2(760f, 50f));

            // the word: ? ? ? = BONUS FRIEND (built per run in ShowReady)
            readyHint = Rect(readyCard, "Hint");
            Place(readyHint, new Vector2(0.5f, 0.5f), new Vector2(0f, -198f), new Vector2(700f, 96f));

            readyStart = Button(readyCard, "start", new Vector2(0.5f, 0.5f), new Vector2(0f, -352f), new Vector2(620f, 132f), Gold, "TAP TO START", 60f, Ink);
            readyPrompt = readyStart.transform.Find("Label").GetComponent<TextMeshProUGUI>();
        }

        /// <summary>A solid rounded card (soft shadow, light rim) that pops in when its screen opens.</summary>
        RectTransform Card(RectTransform parent, string name, Vector2 pos, Vector2 size)
        {
            var root = Rect(parent, name);
            Place(root, new Vector2(0.5f, 0.5f), pos, size);
            root.gameObject.AddComponent<CanvasGroup>();
            var sh = Img(root, "Shadow", Sprites.Soft, new Color(0f, 0f, 0f, 0.6f));
            Place(sh.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), size * 1.5f);
            var rim = Img(root, "Rim", Sprites.Round, CardRim);
            rim.type = Image.Type.Sliced; rim.pixelsPerUnitMultiplier = 0.5f;
            Stretch(rim.rectTransform);
            rim.rectTransform.offsetMin = new Vector2(-5f, -5f); rim.rectTransform.offsetMax = new Vector2(5f, 5f);
            var body = Img(root, "Body", Sprites.Round, CardCol);
            body.type = Image.Type.Sliced; body.pixelsPerUnitMultiplier = 0.5f;
            Stretch(body.rectTransform);
            // a soft light from the top: the card is not one flat slab
            var sheen = Img(root, "Sheen", Sprites.Soft, new Color(0.75f, 0.55f, 1f, 0.12f));
            Place(sheen.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(size.x * 1.05f, 400f));
            cardT[root] = 1f;
            cardKeys.Add(root);
            return root;
        }

        /// <summary>The way to the cage: a slim bar, gold up to here, a white dot, the cage waiting at its end.</summary>
        Bar MakeBar(RectTransform parent, Vector2 pos, float w, float h)
        {
            float ppu = 26f / (h * 0.5f);
            var bg = Img(parent, "Bar", Sprites.Round, new Color(1f, 1f, 1f, 0.16f));
            bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = ppu;
            Place(bg.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(w, h));
            var fillImg = Img(bg.rectTransform, "Fill", Sprites.Round, Gold);
            fillImg.type = Image.Type.Sliced; fillImg.pixelsPerUnitMultiplier = ppu;
            var fill = fillImg.rectTransform;
            fill.anchorMin = new Vector2(0f, 0f); fill.anchorMax = new Vector2(0f, 1f); fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = Vector2.zero; fill.sizeDelta = new Vector2(h, 0f);
            var dot = Img(bg.rectTransform, "Dot", Sprites.Circle, Color.white);
            dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            dot.rectTransform.sizeDelta = new Vector2(h * 1.7f, h * 1.7f);
            MiniCage(bg.rectTransform, new Vector2(1f, 0.5f), new Vector2(h * 0.5f + 40f, h * 0.35f), 66f);
            return new Bar { fill = fill, dot = dot.rectTransform, w = w, h = h };
        }

        static void SetBar(Bar b, float k)
        {
            float x = b.w * Mathf.Clamp01(k);
            b.fill.sizeDelta = new Vector2(Mathf.Max(b.h, x), 0f);
            b.dot.anchoredPosition = new Vector2(Mathf.Clamp(x, b.h * 0.5f, b.w - b.h * 0.5f), 0f);
        }

        /// <summary>A small drawn cage (the journey map's) with a soft pink glow.</summary>
        RectTransform MiniCage(RectTransform parent, Vector2 anchor, Vector2 pos, float w)
        {
            float h = w / CurveQuestArt.Aspect;
            var r = Rect(parent, "Cage");
            Place(r, anchor, pos, new Vector2(w, h));
            var glow = Img(r, "Glow", Sprites.Soft, new Color(1f, 0.55f, 0.75f, 0.5f));
            Place(glow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w * 2f, w * 2f));
            var glass = Img(r, "Glass", CurveQuestArt.CageFill, new Color(0.13f, 0.06f, 0.2f, 0.94f));
            Stretch(glass.rectTransform);
            var bars = Img(r, "Bars", CurveQuestArt.CageBars, Color.white);
            Stretch(bars.rectTransform);
            return r;
        }

        /// <summary>A letter tile (the run HUD's word slots in small).</summary>
        Image Tile(RectTransform parent, Vector2 pos, float size, string c, Color bg, Color fg)
        {
            var img = Img(parent, "Tile", Sprites.Round, bg);
            img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 24f / (size * 0.24f);
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            var t = Text(img.rectTransform, "L", titleFont, size * 0.68f, fg, TextAlignmentOptions.Center);
            Stretch(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(0f, size * 0.06f);
            t.text = c;
            return img;
        }

        static void Clear(RectTransform r)
        {
            for (int i = r.childCount - 1; i >= 0; i--) { GameObject c = r.GetChild(i).gameObject; c.SetActive(false); Destroy(c); }
        }

        RectTransform PrizeFrame(RectTransform parent, Vector2 pos, float size) =>
            CageFrame(parent, new Vector2(0.5f, 0.5f), pos, size * 0.85f, true);

        /// <summary>
        /// The prize in its cage: a drawn golden birdcage (CurveQuestArt, the same one as on the journey map) with dark glass
        /// inside, the prize (portrait or coin / diamond) behind the bars, a soft glow and a shadow; the big one also gets a
        /// padlock on its plinth. Width w, height from the cage's aspect.
        /// </summary>
        RectTransform CageFrame(RectTransform parent, Vector2 anchor, Vector2 pos, float w, bool big)
        {
            float h = w / CurveQuestArt.Aspect;
            var frame = Rect(parent, "PrizeCage");
            Place(frame, anchor, pos, new Vector2(w, h));
            var glow = Img(frame, "Glow", Sprites.Soft, new Color(1f, 0.55f, 0.75f, big ? 0.55f : 0.4f));
            Place(glow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w * 1.7f, w * 1.7f));
            var shadow = Img(frame, "Shadow", Sprites.Circle, new Color(0f, 0f, 0f, 0.35f));
            Place(shadow.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, h * 0.03f), new Vector2(w * 1.1f, w * 0.18f));
            var glass = Img(frame, "Glass", CurveQuestArt.CageFill, new Color(0.13f, 0.06f, 0.2f, 0.94f));
            Stretch(glass.rectTransform);
            glass.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            Rect inside = CurveQuestArt.Inside;
            var raw = new GameObject("PrizeRaw", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            raw.transform.SetParent(glass.transform, false); raw.raycastTarget = false;
            var rrt = raw.rectTransform;
            rrt.anchorMin = new Vector2(inside.x, inside.y); rrt.anchorMax = new Vector2(inside.xMax, inside.yMax);
            rrt.offsetMin = new Vector2(-w * 0.05f, -h * 0.02f); rrt.offsetMax = new Vector2(w * 0.05f, h * 0.02f);
            var icon = Img(glass.rectTransform, "PrizeIcon", Sprites.Coin, Gold);
            Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -h * 0.04f), new Vector2(w * 0.5f, w * 0.5f));
            var bars = Img(frame, "Bars", CurveQuestArt.CageBars, Color.white);
            Stretch(bars.rectTransform);
            if (big)
            {
                var lockImg = Img(frame, "Lock", Sprites.Lock, Gold);
                Place(lockImg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, h * 0.01f), new Vector2(w * 0.2f, w * 0.23f));
            }
            return frame;
        }

        static Transform Deep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { Transform f = Deep(c, name); if (f != null) return f; }
            return null;
        }

        void BuildOver()
        {
            // the regular death screen's shape on a deep wash: MAP in the corner, the big %, the way to the cage, what the run
            // kept, the letters, then TAP TO RESTART with the tickets left under it
            over = Rect(safe, "Over"); Stretch(over);
            Button(over, "map", new Vector2(0f, 1f), new Vector2(130f, -90f), new Vector2(200f, 88f), CornerPill, "<  MAP", 40f, Color.white);

            overTop = Rect(over, "Top");
            Place(overTop, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1000f, 800f));
            overTop.gameObject.AddComponent<CanvasGroup>();
            cardT[overTop] = 1f;
            cardKeys.Add(overTop);
            overHead = Text(overTop, "Head", titleFont, 84f, Color.white, TextAlignmentOptions.Center);
            Place(overHead.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1000f, 120f));
            Outline(overHead, 0.2f);
            overPct = Text(overTop, "Pct", titleFont, 230f, Gold, TextAlignmentOptions.Center);
            Place(overPct.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(1000f, 260f));
            Outline(overPct, 0.12f);
            overBar = MakeBar(overTop, new Vector2(-30f, 10f), 600f, 26f);

            overLoot = Rect(overTop, "Loot");
            Place(overLoot, new Vector2(0.5f, 0.5f), new Vector2(0f, -125f), new Vector2(900f, 90f));
            overCoinIcon = Img(overLoot, "CoinIcon", Sprites.GoldCoin, Color.white);
            overCoins = Text(overLoot, "Coins", titleFont, 66f, Color.white, TextAlignmentOptions.Center);
            overGemIcon = Img(overLoot, "GemIcon", Sprites.Gem, Cyan);
            overGems = Text(overLoot, "Gems", titleFont, 66f, Color.white, TextAlignmentOptions.Center);
            Outline(overCoins, 0.18f);
            Outline(overGems, 0.18f);
            overWordRow = Rect(overTop, "Word");
            Place(overWordRow, new Vector2(0.5f, 0.5f), new Vector2(0f, -250f), new Vector2(900f, 80f));

            againLabel = Text(over, "Prompt", titleFont, 80f, Color.white, TextAlignmentOptions.Center);
            Place(againLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 330f), new Vector2(1000f, 110f));
            Outline(againLabel, 0.2f);
            overTicketRow = Rect(over, "Tickets");
            Place(overTicketRow, new Vector2(0.5f, 0f), new Vector2(0f, 232f), new Vector2(600f, 70f));
            for (int i = 0; i < CurveQuest.TicketsPerRound; i++)
            {
                var t = Img(overTicketRow, "Ticket" + i, Sprites.Ticket, Gold);
                Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - (CurveQuest.TicketsPerRound - 1) * 0.5f) * 112f, 0f), new Vector2(96f, 62f));
                overTicketIcons.Add(t);
            }
            againSub = Text(over, "Timer", bodyFont, 36f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
            Place(againSub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 232f), new Vector2(1000f, 56f));
            overMapBig = Button(over, "map3", new Vector2(0.5f, 0f), new Vector2(0f, 480f), new Vector2(560f, 130f), Gold, "BACK TO MAP", 56f, Ink);
            overMapBig.gameObject.SetActive(false);
        }

        void BuildReward()
        {
            reward = Rect(safe, "Reward"); Stretch(reward);
            rewTitle = Text(reward, "Title", titleFont, 140f, Gold, TextAlignmentOptions.Center);
            rewTitleRt = rewTitle.rectTransform;
            Place(rewTitleRt, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1060f, 180f));
            Outline(rewTitle, 0.22f);

            var sheet = Img(reward, "Sheet", Sprites.Round, Panel); sheet.type = Image.Type.Sliced;
            rewSheet = sheet.rectTransform;
            rewSheet.anchorMin = new Vector2(0f, 0f); rewSheet.anchorMax = new Vector2(1f, 0f); rewSheet.pivot = new Vector2(0.5f, 0f);
            rewSheet.offsetMin = new Vector2(20f, -40f); rewSheet.offsetMax = new Vector2(-20f, 760f);

            rewName = Text(rewSheet, "Name", titleFont, 84f, Color.white, TextAlignmentOptions.Center);
            Place(rewName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(1000f, 110f));
            rewSub = Text(rewSheet, "Sub", bodyFont, 40f, new Color(1f, 0.9f, 0.94f, 0.95f), TextAlignmentOptions.Center);
            Place(rewSub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(1000f, 60f));
            rewRun = Text(rewSheet, "Run", bodyFont, 34f, new Color(1f, 1f, 1f, 0.65f), TextAlignmentOptions.Center);
            Place(rewRun.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -238f), new Vector2(1000f, 56f));

            equipBg = Button(rewSheet, "equip", new Vector2(0.5f, 1f), new Vector2(0f, -360f), new Vector2(620f, 130f), Gold, "EQUIP", 62f, Ink);
            equipLabel = equipBg.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            playBg = Button(rewSheet, "again", new Vector2(0.5f, 1f), new Vector2(-170f, -520f), new Vector2(420f, 120f), new Color(1f, 1f, 1f, 0.16f), "PLAY AGAIN", 46f, Color.white);
            playLabel = playBg.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            playLabel.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            playSub = Text(playBg.rectTransform, "Sub", bodyFont, 28f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Center);
            Place(playSub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(400f, 40f));
            playBg.gameObject.SetActive(false);   // a won run ends here: no PLAY AGAIN on the rescue sheet
            mapBg = Button(rewSheet, "map2", new Vector2(0.5f, 1f), new Vector2(0f, -520f), new Vector2(520f, 120f), new Color(1f, 1f, 1f, 0.16f), "BACK TO MAP", 50f, Color.white);
            mapLabel = mapBg.transform.Find("Label").GetComponent<TextMeshProUGUI>();
        }

        // ================================================================== states

        public void HideAll()
        {
            run.gameObject.SetActive(false);
            ready.gameObject.SetActive(false);
            over.gameObject.SetActive(false);
            reward.gameObject.SetActive(false);
            dimTarget = 0f;
        }

        /// <summary>The badge under the cage icon ("+1 FRIEND" once the word is spelled), null hides it.</summary>
        public void SetBonus(string text)
        {
            bonusPill.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (!string.IsNullOrEmpty(text)) { bonusText.text = text; bonusPop = 1f; }
        }

        /// <summary>The prize (character portrait, or the coin / diamond icon) for the cage pictures.</summary>
        public void SetPrize(CurveQuest.Reward r, Texture portrait)
        {
            prizeReward = r;
            prizeTex = portrait;
            foreach (RectTransform frame in new[] { readyPrize, cageIcon })
            {
                var raw = Deep(frame, "PrizeRaw").GetComponent<RawImage>();
                raw.texture = portrait;
                raw.gameObject.SetActive(portrait != null && r.kind == CurveQuest.Kind.Character);
                // a new friend is a MYSTERY until the cage breaks: a dark silhouette and a big "?"
                bool mystery = r.IsCharacter;
                raw.color = mystery ? MysteryInk : Color.white;
                Mark(raw.transform.parent, frame == readyPrize ? 190f : 64f).gameObject.SetActive(mystery);
                Transform ic = Deep(frame, "PrizeIcon");
                if (ic != null)
                {
                    var img = ic.GetComponent<Image>();
                    bool gem = r.kind == CurveQuest.Kind.Diamonds;
                    img.sprite = gem ? Sprites.Gem : Sprites.Coin;
                    img.color = gem ? Cyan : Gold;
                    ic.gameObject.SetActive(!(portrait != null && r.kind == CurveQuest.Kind.Character));
                }
            }
        }

        static readonly Color MysteryInk = new Color(0.1f, 0.05f, 0.2f, 1f);

        // the "?" over a cage's prize (made once per frame, kept)
        Transform Mark(Transform glass, float size)
        {
            Transform m = glass.Find("Mystery");
            if (m != null) return m;
            // the "?" with a soft violet drop shadow (a copy behind it: the glass may still be hidden, so no outline material)
            var rt = Rect(glass, "Mystery");
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var sh = Text(rt, "Shadow", titleFont, size, new Color(0.31f, 0.12f, 0.55f, 0.9f), TextAlignmentOptions.Center);
            sh.text = "?";
            sh.rectTransform.anchorMin = Vector2.zero; sh.rectTransform.anchorMax = Vector2.one;
            sh.rectTransform.offsetMin = sh.rectTransform.offsetMax = new Vector2(size * 0.05f, -size * 0.06f);
            var t = Text(rt, "Mark", titleFont, size, Color.white, TextAlignmentOptions.Center);
            t.text = "?";
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>The cage is open: the friend steps out of the shadow.</summary>
        public void RevealPrize()
        {
            foreach (RectTransform frame in new[] { readyPrize, cageIcon })
            {
                var raw = Deep(frame, "PrizeRaw").GetComponent<RawImage>();
                raw.color = Color.white;
                Transform m = raw.transform.parent.Find("Mystery");
                if (m != null) m.gameObject.SetActive(false);
            }
        }

        float bonusPop;

        public void ShowReady(CurveQuest.Reward r, int tickets, int best, int wordLength)
        {
            HideAll();
            ready.gameObject.SetActive(true);
            dimTarget = 0.86f;   // (linear colour space: a wash this deep still lets the world show at ~40 %)
            cardT[readyCard] = 0f;
            prizeT = 0f;
            Color nameCol = r.kind == CurveQuest.Kind.Character && CurveQuestHost.SkinColour != null ? CurveQuestHost.SkinColour(r.skinId) : Gold;
            if (r.IsCharacter) { readyName.text = "MYSTERY FRIEND"; readyName.color = Color.white; readySub.text = ""; }
            else if (r.kind == CurveQuest.Kind.Character)
            {
                // already theirs: the cage pays coins instead
                readyName.text = CurveQuest.RewardTitle(r);
                readyName.color = Color.Lerp(nameCol, Color.white, 0.15f);
                readySub.text = "+" + r.amount.ToString("N0") + " COINS";
            }
            else { readyName.text = CurveQuest.RewardTitle(r); readyName.color = r.kind == CurveQuest.Kind.Diamonds ? Cyan : Gold; readySub.text = ""; }
            // no line under the name: it sits a little lower, nearer the tickets
            readyName.rectTransform.anchoredPosition = new Vector2(0f, readySub.text.Length > 0 ? 135f : 112f);
            FitWidth(readyName, 92f, Mathf.Min(740f, SafeWidth() - 140f));
            BuildHint(wordLength, CurveQuest.WordFreesFriend(r));
            RefreshTickets(tickets);
        }

        // ? ? ? = BONUS FRIEND (or = +5 diamonds once the roster is owned), on a dark inner pill
        void BuildHint(int n, bool friend)
        {
            Clear(readyHint);
            const float tile = 58f, gap = 10f, eqW = 54f, labelSize = 42f;
            string label = friend ? "BONUS FRIEND" : "+" + CurveQuest.WordDiamonds;
            float lw = LineWidth(titleFont, label, labelSize, 0f);
            float iconW = friend ? 0f : 56f;
            float total = n * tile + (n - 1) * gap + eqW + lw + iconW;
            var bg = Img(readyHint, "Bg", Sprites.Round, new Color(0f, 0f, 0f, 0.32f));
            bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 26f / 48f;
            Place(bg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(total + 72f, 96f));
            float x = -total * 0.5f;
            for (int i = 0; i < n; i++) { Tile(readyHint, new Vector2(x + tile * 0.5f, 0f), tile, "?", TileOff, Pink); x += tile + gap; }
            x -= gap;
            var eq = Text(readyHint, "Eq", titleFont, 46f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Center);
            Place(eq.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + eqW * 0.5f, 3f), new Vector2(eqW, 70f));
            eq.text = "=";
            x += eqW;
            var lab = Text(readyHint, "Label", titleFont, labelSize, Gold, TextAlignmentOptions.Center);
            Place(lab.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + lw * 0.5f, 3f), new Vector2(lw + 12f, 70f));
            lab.text = label;
            x += lw;
            if (!friend)
            {
                var gem = Img(readyHint, "Gem", Sprites.Gem, Cyan);
                Place(gem.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + iconW * 0.5f + 4f, 0f), new Vector2(48f, 48f));
            }
        }

        /// <summary>Tickets + the round timer (call every second while READY / OVER / REWARD are up).</summary>
        public void RefreshTickets(int tickets)
        {
            string timer = CurveQuest.Countdown(CurveQuest.UntilNextRound);
            readyCanStart = tickets > 0;
            for (int i = 0; i < ticketIcons.Count; i++) ticketIcons[i].color = i < tickets ? Gold : TicketOff;
            // the timer only matters once a ticket is used; out of tickets it is on the button instead
            readyTickets.text = tickets > 0 && tickets < CurveQuest.TicketsPerRound ? "NEW IN " + timer : "";
            readyPrompt.text = readyCanStart ? "TAP TO START" : "NEW IN " + timer;
            readyPrompt.color = readyCanStart ? Ink : new Color(1f, 1f, 1f, 0.75f);
            readyStart.color = readyCanStart ? Gold : ButtonOff;
            FitWidth(readyPrompt, 60f, 560f);
            if (againLabel != null)
            {
                overCanRestart = tickets > 0;
                againLabel.text = tickets > 0 ? "TAP TO RESTART" : "OUT OF TICKETS";
                againSub.text = tickets > 0 ? "" : "NEW IN " + timer;
                overTicketRow.gameObject.SetActive(tickets > 0);
                for (int i = 0; i < overTicketIcons.Count; i++) overTicketIcons[i].color = i < tickets ? Gold : TicketOff;
                if (overMapBig != null) overMapBig.gameObject.SetActive(tickets <= 0);
            }
            if (playLabel != null)
            {
                playSub.text = tickets > 0 ? tickets + (tickets == 1 ? " ticket" : " tickets") : "in " + timer;
                playBg.color = tickets > 0 ? new Color(1f, 1f, 1f, 0.16f) : new Color(1f, 1f, 1f, 0.06f);
            }
        }

        public bool ReadyCanStart => readyCanStart;

        public void ShowRun(int wordLength)
        {
            HideAll();
            run.gameObject.SetActive(true);
            foreach (Flyer f in flyers) if (f.rt != null) Destroy(f.rt.gameObject);
            flyers.Clear();
            ClearCoinFlyers();
            slammed = false;
            slamT = -1f;
            rewTitleRt.anchoredPosition = new Vector2(0f, -250f);
            shownPct = -1;
            SetPercent(1f);
            SetCoins(0, false);
            SetDiamonds(0, false);
            BuildSlots(wordLength);
            SetBonus(null);
        }

        void BuildSlots(int n)
        {
            foreach (Image i in slotBg) if (i != null) Destroy(i.gameObject);
            slotBg.Clear(); slotText.Clear(); slotPop.Clear();
            for (int i = 0; i < n; i++)
            {
                var bg = Img(wordRow, "Slot" + i, Sprites.Round, new Color(0f, 0f, 0f, 0.45f));
                bg.type = Image.Type.Sliced;
                Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - (n - 1) * 0.5f) * 88f, 0f), new Vector2(76f, 76f));
                var t = Text(bg.rectTransform, "L", titleFont, 54f, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.Center);
                Stretch(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(0f, 4f);
                t.text = "?";
                slotBg.Add(bg); slotText.Add(t); slotPop.Add(0f);
            }
        }

        public void SetLetter(int i, char c)
        {
            if (i < 0 || i >= slotBg.Count) return;
            slotBg[i].color = new Color(1f, 0.92f, 0.96f, 1f);
            slotText[i].text = c.ToString();
            slotText[i].color = new Color(0.45f, 0.05f, 0.22f, 1f);
            slotPop[i] = 1f;
        }

        public void WordDone()
        {
            for (int i = 0; i < slotBg.Count; i++) { slotBg[i].color = Gold; slotPop[i] = 1f + i * 0.15f; }
        }

        /// <summary>remaining01: 1 at the start, 0 at the cage. Shown as progress 0% -> 100%, like the regular levels.</summary>
        public void SetPercent(float remaining01)
        {
            int p = Progress(remaining01);
            if (p != shownPct) { if (shownPct >= 0) pctPop = 1f; shownPct = p; pct.text = p + "%"; }
            float w = 560f * Mathf.Clamp01(1f - remaining01);
            barFill.sizeDelta = new Vector2(Mathf.Max(22f, w), 0f);
            barDot.anchoredPosition = new Vector2(Mathf.Clamp(w, 11f, 549f), 0f);
            pct.color = p >= 90 ? Color.Lerp(Color.white, Gold, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)) : Color.white;
        }

        /// <summary>The run's progress in whole percent: 0 at the start, 100 only at the cage.</summary>
        static int Progress(float remaining01) => Mathf.Clamp(Mathf.FloorToInt((1f - remaining01) * 100f + 0.0001f), 0, 100);

        public void SetCoins(int v, bool pop = true) { coinsText.text = v.ToString(); if (pop) coinPop = 1f; }

        /// <summary>A coin flies from a screen point (where it was picked up) into the coin counter, like the regular levels'
        /// counter; the count ticks up with a punch and a glint when it lands. Past 16 in the air it just counts.</summary>
        public void FlyCoin(Vector2 screenFrom, int countWhenLanded)
        {
            if (flyLayer == null || coinIcon == null || coinFlyers.Count >= MaxCoinFlyers) { LandCoin(countWhenLanded); return; }
            CoinFlyer f;
            if (spareCoinFlyers.Count > 0) f = spareCoinFlyers.Pop();
            else
            {
                var img = Img(flyLayer, "CoinFlyer", Sprites.GoldCoin, Color.white);
                img.rectTransform.sizeDelta = new Vector2(66f, 66f);
                f = new CoinFlyer { rt = img.rectTransform };
            }
            f.from = screenFrom;
            f.t = 0f;
            f.total = countWhenLanded;
            f.arc = (coinSerial++ % 2 == 0 ? 1f : -1f) * 70f;   // alternate sides so a chain fans out
            f.rt.position = screenFrom;
            f.rt.localScale = Vector3.one * 0.4f;
            f.rt.gameObject.SetActive(true);
            coinFlyers.Add(f);
        }

        /// <summary>Test probes (Tools > Curve Level > Probe > Coin Flight Shots): coins in the air, coins counted.</summary>
        public int CoinsInAir => coinFlyers.Count;
        public int CoinsLanded => coinsLanded;

        void LandCoin(int total)
        {
            if (total <= coinsLanded) return;
            coinsLanded = total;
            SetCoins(total);
            coinPunch = 1f;
            coinGlintT = 0f;
        }

        void ClearCoinFlyers()
        {
            foreach (CoinFlyer f in coinFlyers) { if (f.rt != null) f.rt.gameObject.SetActive(false); spareCoinFlyers.Push(f); }
            coinFlyers.Clear();
            coinsLanded = 0;
            coinPunch = 0f;
            coinGlintT = -1f;
        }

        void TickCoinFlyers(float dt)
        {
            if (coinIcon == null) return;
            Vector2 target = RectTransformUtility.WorldToScreenPoint(null, coinIcon.position);
            float px = Screen.height / 1920f;
            for (int i = coinFlyers.Count - 1; i >= 0; i--)
            {
                CoinFlyer f = coinFlyers[i];
                f.t += dt / CoinFlySeconds;
                if (f.t >= 1f)
                {
                    LandCoin(f.total);
                    f.rt.gameObject.SetActive(false);
                    spareCoinFlyers.Push(f);
                    int last = coinFlyers.Count - 1;
                    coinFlyers[i] = coinFlyers[last];
                    coinFlyers.RemoveAt(last);
                    continue;
                }
                // eases out of the pickup, then is pulled into the counter on a slight arc (CoinCounterUI's curve)
                float k = f.t, e = k * k * (3f - 2f * k);
                e *= e;
                Vector2 d = target - f.from;
                Vector2 side = d.sqrMagnitude > 1f ? new Vector2(-d.y, d.x).normalized : Vector2.zero;
                f.rt.position = f.from + d * e + side * (Mathf.Sin(k * Mathf.PI) * f.arc * px);
                // pops out big, settles to the icon's size; one flip on the way (a coin turning in the air)
                float s = k < 0.15f ? Mathf.Lerp(0.4f, 1.2f, k / 0.15f) : Mathf.Lerp(1.2f, 0.9f, e);
                float flip = 0.55f + 0.45f * Mathf.Abs(Mathf.Cos(k * Mathf.PI * 2f));
                f.rt.localScale = new Vector3(s * flip, s, 1f);
            }

            // landing: the icon punches (CoinCounterUI's 1.35x / text 1.18x, quadratic over 0.22 s) and a gold ring glints out
            if (coinPunch > 0f)
            {
                coinPunch = Mathf.Max(0f, coinPunch - dt / CoinPunchSeconds);
                float p2 = coinPunch * coinPunch;
                coinIcon.localScale = Vector3.one * (1f + 0.35f * p2);
                coinsText.rectTransform.localScale = Vector3.one * (1f + 0.18f * p2);
            }
            if (coinGlintT >= 0f)
            {
                coinGlintT += dt / CoinGlintSeconds;
                float g = Mathf.Clamp01(coinGlintT);
                coinGlint.localScale = Vector3.one * (0.8f + 0.9f * (1f - (1f - g) * (1f - g)));
                Color c = coinGlintImg.color;
                c.a = 0.9f * (1f - g) * (1f - g);
                coinGlintImg.color = c;
                if (coinGlintT >= 1f) coinGlintT = -1f;
            }
        }

        /// <summary>A diamond flies from a screen point (the runner) into the diamond counter; it counts when it lands.</summary>
        public void FlyDiamond(Vector2 screenFrom, int countWhenLanded)
        {
            Fly(screenFrom, gemPill, Sprites.Gem, Cyan, null, () => { SetDiamonds(countWhenLanded); });
        }

        /// <summary>A letter tile flies from a screen point into its word slot, which fills when it lands.</summary>
        public void FlyLetter(Vector2 screenFrom, int slot, char c, System.Action landed)
        {
            if (slot < 0 || slot >= slotBg.Count) { landed?.Invoke(); return; }
            Fly(screenFrom, slotBg[slot].rectTransform, Sprites.Round, new Color(1f, 0.92f, 0.96f, 1f), c.ToString(), () => { SetLetter(slot, c); landed?.Invoke(); });
        }

        void Fly(Vector2 screenFrom, RectTransform to, Sprite sprite, Color col, string label, System.Action land)
        {
            var img = Img(flyLayer, "Flyer", sprite, col);
            if (sprite == Sprites.Round) img.type = Image.Type.Sliced;
            img.rectTransform.sizeDelta = new Vector2(84f, 84f);
            TextMeshProUGUI t = null;
            if (label != null)
            {
                t = Text(img.rectTransform, "L", titleFont, 56f, new Color(0.45f, 0.05f, 0.22f, 1f), TextAlignmentOptions.Center);
                Stretch(t.rectTransform);
                t.text = label;
            }
            flyers.Add(new Flyer { rt = img.rectTransform, img = img, label = t, from = screenFrom, to = to, t = 0f, arc = (flyers.Count % 2 == 0 ? 1f : -1f) * 90f, land = land });
        }

        void TickFlyers(float dt)
        {
            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                Flyer f = flyers[i];
                f.t += dt / 0.55f;
                if (f.to == null || f.t >= 1f)
                {
                    f.land?.Invoke();
                    if (f.rt != null) Destroy(f.rt.gameObject);
                    flyers.RemoveAt(i);
                    continue;
                }
                Vector2 to = RectTransformUtility.WorldToScreenPoint(null, f.to.position);
                float k = f.t, e = k * k * (3f - 2f * k);
                Vector2 d = to - f.from;
                Vector2 side = new Vector2(-d.y, d.x).normalized;
                float px = Screen.height / 1920f;
                f.rt.position = f.from + d * e + side * (Mathf.Sin(k * Mathf.PI) * f.arc * px);
                float s = k < 0.2f ? Mathf.Lerp(0.4f, 1.35f, k / 0.2f) : Mathf.Lerp(1.35f, 0.8f, (k - 0.2f) / 0.8f);
                f.rt.localScale = Vector3.one * s;
                f.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI * 2f) * 14f);
            }
        }
        public void SetDiamonds(int v, bool pop = true) { gemsText.text = v.ToString(); if (pop) gemPop = 1f; }

        public void Flash(string text, Color c)
        {
            flash.text = text;
            flash.color = c;
            flashT = 0f;
        }

        public struct OverInfo
        {
            public float remaining01;
            public int coins, diamonds, best, tickets;
            public bool newBest, wordDone;
            public string word;
            public bool[] letters;
            public string cause;
            public string wordNote;   // what the spelled word won (a friend lost with the run, or the diamonds kept)
        }

        public void ShowOver(OverInfo o)
        {
            HideAll();
            over.gameObject.SetActive(true);
            dimTarget = 0.9f;   // bright worlds (Brick Skies) too: the words never sit on a light background
            cardT[overTop] = 0f;
            int p = Mathf.Min(99, Progress(o.remaining01));
            overHead.text = p >= 80 ? "SO CLOSE!" : p >= 40 ? "OUCH!" : "OOPS!";
            overPct.text = p + "%";
            SetBar(overBar, p / 100f);

            // what the run kept: coins always, diamonds when there are any (both already in the wallet)
            const float s = 64f, gap = 14f, between = 76f, size = 66f;
            overCoins.text = "+" + o.coins;
            overGems.text = "+" + o.diamonds;
            bool gems = o.diamonds > 0;
            float cw = LineWidth(titleFont, overCoins.text, size, 0f), gw = LineWidth(titleFont, overGems.text, size, 0f);
            float x = -(s + gap + cw + (gems ? between + s + gap + gw : 0f)) * 0.5f;
            Place(overCoinIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + s * 0.5f, 0f), new Vector2(s, s)); x += s + gap;
            Place(overCoins.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + cw * 0.5f, 3f), new Vector2(cw + 20f, 90f)); x += cw + between;
            Place(overGemIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + s * 0.5f, 0f), new Vector2(s, s)); x += s + gap;
            Place(overGems.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + gw * 0.5f, 3f), new Vector2(gw + 20f, 90f));
            overGemIcon.gameObject.SetActive(gems);
            overGems.gameObject.SetActive(gems);

            // the letters this run: got ones lit, the rest "?" (all gold once spelled)
            Clear(overWordRow);
            int n = o.word != null ? o.word.Length : 0;
            const float tile = 70f, tgap = 12f;
            float tx = -(n * tile + (n - 1) * tgap) * 0.5f + tile * 0.5f;
            for (int i = 0; i < n; i++)
            {
                bool got = o.wordDone || (o.letters != null && i < o.letters.Length && o.letters[i]);
                Tile(overWordRow, new Vector2(tx, 0f), tile, got ? o.word[i].ToString() : "?",
                     o.wordDone ? Gold : got ? TileOn : TileOff, o.wordDone ? Ink : got ? TileInk : new Color(1f, 1f, 1f, 0.35f));
                tx += tile + tgap;
            }
            RefreshTickets(o.tickets);
        }

        public struct RewardInfo
        {
            public CurveQuest.Reward reward;
            public int runCoins, runDiamonds, tickets;
            public bool wordDone, newBest;
            public string wordNote;   // "STAR freed MOMO too!" / "STAR +5 diamonds" / null
        }

        public void ShowReward(RewardInfo info)
        {
            HideAll();
            reward.gameObject.SetActive(true);
            rewSheet.gameObject.SetActive(true);
            dimTarget = 0.15f;
            rewT = slammed ? 0.45f : 0f;   // a slammed title is already in place: only the sheet slides up
            sheetT = 0f;
            CurveQuest.Reward r = info.reward;
            bool ch = r.kind == CurveQuest.Kind.Character;
            RevealPrize();
            rewTitle.text = ch ? "RESCUED!" : "TREASURE!";
            Color nameCol = ch && CurveQuestHost.SkinColour != null ? CurveQuestHost.SkinColour(r.skinId) : Gold;
            string name = CurveQuest.RewardTitle(r);
            if (ch && !r.duplicate)
            {
                string rarity = CurveQuestHost.SkinRarity != null ? CurveQuestHost.SkinRarity(r.skinId) : "";
                rewName.text = name;
                rewName.color = nameCol;
                rewSub.text = (rarity.Length > 0 ? "<color=#" + ColorUtility.ToHtmlStringRGB(nameCol) + ">" + rarity + "</color>  " : "") + "joined your team!";
            }
            else if (ch)
            {
                rewName.text = "+" + r.amount.ToString("N0") + " COINS";
                rewName.color = Gold;
                rewSub.text = name + " is already yours - here's a bonus";
            }
            else
            {
                rewName.text = "+" + name;
                rewName.color = r.kind == CurveQuest.Kind.Diamonds ? Cyan : Gold;
                rewSub.text = "straight into your wallet";
            }
            rewRun.text = (string.IsNullOrEmpty(info.wordNote) ? "" : "<color=#FFD54A>" + info.wordNote + "</color>\n")
                + "this run:  +" + info.runCoins + " coins   +" + info.runDiamonds + " diamonds" + (info.newBest ? "   NEW BEST!" : "");
            rewRun.textWrappingMode = TextWrappingModes.Normal;
            bool equip = ch && !r.duplicate;
            equipBg.gameObject.SetActive(equip);
            equipLabel.text = "EQUIP";
            equipBg.color = Gold;
            playBg.gameObject.SetActive(false);
            // the only way on: back to the map (gold and up top when there is nothing to equip)
            mapBg.rectTransform.anchoredPosition = new Vector2(0f, equip ? -520f : -380f);
            mapBg.rectTransform.sizeDelta = equip ? new Vector2(520f, 120f) : new Vector2(620f, 130f);
            mapBg.color = equip ? new Color(1f, 1f, 1f, 0.16f) : Gold;
            mapLabel.color = equip ? Color.white : Ink;
            RefreshTickets(info.tickets);
        }

        /// <summary>
        /// The impact: a white screen flash and the big title slammed in from huge (shaking), over the running HUD; it stays
        /// there and the reward sheet slides up under it later.
        /// </summary>
        public void Slam(string title, Color c)
        {
            reward.gameObject.SetActive(true);
            rewSheet.gameObject.SetActive(false);
            rewTitle.text = title;
            rewTitle.color = c;
            slammed = true;
            slamT = 0f;
            rewT = -1f;
            FlashScreen(0.85f);
        }

        public void FlashScreen(float a) { flashA = Mathf.Max(flashA, a); }

        public void Equipped()
        {
            equipLabel.text = "EQUIPPED!";
            equipBg.color = new Color(0.5f, 1f, 0.6f, 1f);
            Pop("equip");
        }

        /// <summary>Fade to dark (1) or clear (0).</summary>
        public void FadeTo(float a, float speed = 4f) { fadeTarget = a; fadeSpeed = speed; }

        // ================================================================== input

        /// <summary>The button under a screen point ("map", "again", "equip", "map2") or null.</summary>
        public string Hit(Vector2 screen)
        {
            foreach (KeyValuePair<string, RectTransform> b in buttons)
            {
                if (b.Value == null || !b.Value.gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(b.Value, screen, null)) { Pop(b.Key); return b.Key; }
            }
            return null;
        }

        void Pop(string id) { pressPop[id] = 1f; }

        // ================================================================== per frame

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Color d = dim.color;
            d.a = Mathf.MoveTowards(d.a, dimTarget, dt * 2.5f);
            dim.color = d;
            Color f = fade.color;
            f.a = Mathf.MoveTowards(f.a, fadeTarget, dt * fadeSpeed);
            fade.color = f;
            fade.raycastTarget = false;

            TickFlyers(dt);
            TickCoinFlyers(dt);
            flashA = Mathf.MoveTowards(flashA, 0f, dt * 2.6f);
            screenFlash.color = new Color(1f, 0.97f, 0.9f, flashA * flashA);
            if (slamT >= 0f && rewT < 0f)
            {
                // from 3.2x down to 1 in 0.2 s (overshoot), a rattle as it lands, then a slow breathe + tilt
                slamT += dt;
                float k = Mathf.Clamp01(slamT / 0.2f);
                float sc = k < 1f ? Mathf.Lerp(3.2f, 0.88f, k * k) : 1f - 0.12f * Mathf.Exp(-(slamT - 0.2f) * 9f) * Mathf.Cos((slamT - 0.2f) * 30f);
                float shake = slamT > 0.2f ? Mathf.Exp(-(slamT - 0.2f) * 7f) * 14f : 0f;
                rewTitleRt.localScale = Vector3.one * (sc * (1f + 0.03f * Mathf.Sin(Time.unscaledTime * 4f)));
                rewTitleRt.anchoredPosition = new Vector2(Mathf.Sin(slamT * 70f) * shake, -250f + Mathf.Cos(slamT * 53f) * shake);
                rewTitleRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 2f) * 3f);
            }
            coinPop = Mathf.MoveTowards(coinPop, 0f, dt * 5f);
            gemPop = Mathf.MoveTowards(gemPop, 0f, dt * 4f);
            pctPop = Mathf.MoveTowards(pctPop, 0f, dt * 6f);
            coinPill.localScale = Vector3.one * (1f + 0.06f * coinPop);
            gemPill.localScale = Vector3.one * (1f + 0.25f * gemPop);
            pct.rectTransform.localScale = Vector3.one * (1f + 0.08f * pctPop);
            cageIcon.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 2.2f) * 4f);
            for (int i = 0; i < slotBg.Count; i++)
            {
                slotPop[i] = Mathf.MoveTowards(slotPop[i], 0f, dt * 3f);
                float k = Mathf.Clamp01(slotPop[i]);
                slotBg[i].rectTransform.localScale = Vector3.one * (1f + 0.45f * Mathf.Sin(k * Mathf.PI) * k);
            }

            if (flashT >= 0f)
            {
                flashT += dt;
                float a = flashT < 0.15f ? flashT / 0.15f : 1f - Mathf.Clamp01((flashT - 1f) / 0.4f);
                flash.alpha = a;
                flash.rectTransform.localScale = Vector3.one * (1f + 0.3f * Mathf.Clamp01(1f - flashT / 0.25f));
                if (flashT > 1.5f) { flashT = -1f; flash.alpha = 0f; }
            }

            // cards pop in (a quick ease-out-back + fade) when their screen opens
            foreach (RectTransform c in cardKeys)
            {
                float ct = cardT[c];
                if (ct >= 1f || !c.gameObject.activeInHierarchy) continue;
                ct = Mathf.Min(1f, ct + dt / 0.34f);
                cardT[c] = ct;
                float back = 1f + 2.2f * Mathf.Pow(ct - 1f, 3f) + 1.2f * Mathf.Pow(ct - 1f, 2f);
                c.localScale = Vector3.one * Mathf.LerpUnclamped(0.9f, 1f, back);
                var g = c.GetComponent<CanvasGroup>();
                if (g != null) g.alpha = Mathf.Clamp01(ct / 0.45f);
            }
            bonusPop = Mathf.MoveTowards(bonusPop, 0f, dt * 2f);
            if (bonusPill != null && bonusPill.gameObject.activeSelf)
                bonusPill.localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(bonusPop * Mathf.PI) + 0.04f * Mathf.Sin(Time.unscaledTime * 5f));
            if (over.gameObject.activeSelf && againLabel != null)
                againLabel.alpha = overCanRestart ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.4f)) : 0.85f;

            if (ready.gameObject.activeSelf)
            {
                // TAP TO START breathes on its gold button; the cage drops onto the card (a little after it) and sways
                float b = readyCanStart ? Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.4f)) : 0f;
                readyPrompt.rectTransform.localScale = Vector3.one * (1f + 0.05f * b);
                if (prizeT >= 0f) prizeT += dt;
                float pk = Mathf.Clamp01((prizeT - 0.08f) / 0.4f);
                float drop = pk >= 1f ? 1f : 1f + 2.7f * Mathf.Pow(pk - 1f, 3f) + 1.7f * Mathf.Pow(pk - 1f, 2f);
                readyPrize.localScale = Vector3.one * (Mathf.LerpUnclamped(0.55f, 1f, drop) * (1f + 0.025f * Mathf.Sin(Time.unscaledTime * 2f)));
                readyPrize.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 1.3f) * 2f);
            }

            if (reward.gameObject.activeSelf && rewT >= 0f)
            {
                rewT += dt;
                float k = Mathf.Clamp01(rewT / 0.45f);
                float back = 1f + 2.7f * Mathf.Pow(k - 1f, 3f) + 1.7f * Mathf.Pow(k - 1f, 2f);   // ease-out-back
                rewTitleRt.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1f, back);
                rewTitleRt.localRotation = Quaternion.Euler(0f, 0f, (1f - k) * -12f + Mathf.Sin(Time.unscaledTime * 2f) * 2f);
                sheetT += dt;
                float s = Mathf.Clamp01((sheetT - 0.05f) / 0.3f);
                rewSheet.anchoredPosition = new Vector2(0f, Mathf.Lerp(-820f, 0f, 1f - (1f - s) * (1f - s)));
                if (equipBg.gameObject.activeSelf && equipLabel.text == "EQUIP")
                    equipBg.rectTransform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(Time.unscaledTime * 5f));
            }

            var keys = new List<string>(pressPop.Keys);
            foreach (string k in keys)
            {
                float v = Mathf.MoveTowards(pressPop[k], 0f, dt * 5f);
                pressPop[k] = v;
                if (buttons.TryGetValue(k, out RectTransform b) && b != null && !(k == "equip" && equipLabel.text == "EQUIP"))
                    b.localScale = Vector3.one * (1f - 0.08f * Mathf.Sin(v * Mathf.PI));
            }
        }

        // ================================================================== helpers

        Image Button(RectTransform parent, string id, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, string label, float fontSize, Color textCol)
        {
            var img = Img(parent, "Button_" + id, Sprites.Round, bg);
            img.type = Image.Type.Sliced;
            Place(img.rectTransform, anchor, pos, size);
            var t = Text(img.rectTransform, "Label", titleFont, fontSize, textCol, TextAlignmentOptions.Center);
            Stretch(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(0f, 4f);
            t.text = label;
            string key = id;
            int n = 2;
            while (buttons.ContainsKey(key)) key = id + "#" + n++;
            buttons[key] = img.rectTransform;
            return img;
        }

        // the usable width in canvas units (the canvas fits the screen's width on phones, its height on wide screens)
        float SafeWidth()
        {
            Canvas.ForceUpdateCanvases();
            float w = safe != null ? safe.rect.width : 0f;
            if (w <= 1f && canvas != null) w = ((RectTransform)canvas.transform).rect.width;
            return w > 1f ? w : 1080f;
        }

        // one line that shrinks to fit maxW (long names, the mystery line) instead of running off the card
        static void FitWidth(TextMeshProUGUI t, float size, float maxW)
        {
            t.fontSize = size;
            float w = LineWidth(t.font, t.text, size, t.characterSpacing);
            if (w > maxW) t.fontSize = Mathf.Max(size * 0.45f, size * maxW / w);
        }

        // the width of one line from the font's glyph advances (works before the text is awake - the card is built hidden)
        static float LineWidth(TMP_FontAsset f, string s, float size, float spacing)
        {
            if (f == null || string.IsNullOrEmpty(s)) return 0f;
            // a dynamic font only has the glyphs it has drawn: add this line's first so the advances are real
            if (f.atlasPopulationMode != AtlasPopulationMode.Static) f.TryAddCharacters(s, out _);
            float k = size / Mathf.Max(1f, f.faceInfo.pointSize) * (f.faceInfo.scale > 0f ? f.faceInfo.scale : 1f), w = 0f;
            bool tag = false;
            foreach (char ch in s)
            {
                if (ch == '<') { tag = true; continue; }
                if (tag) { if (ch == '>') tag = false; continue; }
                if (f.characterLookupTable != null && f.characterLookupTable.TryGetValue(ch, out TMP_Character c) && c.glyph != null)
                    w += c.glyph.metrics.horizontalAdvance * c.scale * k;
                else w += size * (ch == ' ' ? 0.35f : 0.85f);   // the chunky title font is wide
                w += spacing * 0.01f * size;
            }
            return w;
        }

        static void Outline(TextMeshProUGUI t, float w)
        {
            // a text made under an inactive parent is not awake yet (no canvas renderer): no outline then
            if (!t.gameObject.activeInHierarchy) return;
            t.outlineWidth = w;
            t.outlineColor = new Color32(40, 6, 30, 255);
        }

        static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = anchor; r.anchorMax = anchor;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        static Image Img(Transform parent, string name, Sprite sprite, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, float size, Color c, TextAlignmentOptions align)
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
            t.richText = true;
            return t;
        }

        void LateUpdate()
        {
            // portrait first: phones fit the 1080 width (tall phones get more height, never a squeezed width); tablets and
            // landscape fit the height
            if (scaler != null) scaler.matchWidthOrHeight = Screen.height > 0 && (float)Screen.width / Screen.height > 0.66f ? 1f : 0f;
            // keep inside the notch-free area
            Rect sa = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            RefitReady();
        }

        // the ready card's big name + line shrink to the usable width - again whenever it changes (rotation, resize)
        float fitWidth = -1f;
        string fitText;

        void RefitReady()
        {
            if (ready == null || !ready.gameObject.activeInHierarchy || readyName == null) return;
            float w = safe.rect.width;
            if (w <= 1f || (Mathf.Abs(w - fitWidth) < 1f && fitText == readyName.text + readySub.text)) return;
            fitWidth = w;
            fitText = readyName.text + readySub.text;
            FitWidth(readyName, 92f, Mathf.Min(740f, w - 140f));
            FitWidth(readySub, 46f, Mathf.Min(740f, w - 140f));
        }

        // ================================================================== sprites (made once, in code)

        static class Sprites
        {
            static Sprite round, circle, ticket, bars, coin, gem, lockS, soft, goldCoin, ring;
            /// <summary>The regular levels' coin icon (CoinCounterUI.MakeCoinSprite, the Coins_1 colours): bevelled rim lit from
            /// the top left, a pressed-in face, a dark outline. In colour - use it with a white tint.</summary>
            public static Sprite GoldCoin => goldCoin != null ? goldCoin : goldCoin = MakeGoldCoin(128);
            /// <summary>A soft thin ring (the coin counter's landing glint).</summary>
            public static Sprite Ring => ring != null ? ring : ring = Make(96, 0, (x, y) =>
            {
                float d = Mathf.Sqrt((x + 0.5f - 48f) * (x + 0.5f - 48f) + (y + 0.5f - 48f) * (y + 0.5f - 48f));
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 40f) / 6.5f);
                return a * a * (3f - 2f * a);
            }, Vector4.zero);

            static Sprite MakeGoldCoin(int size)
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "CurveCoinIcon", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var outline = new Color(0.4f, 0.19f, 0.02f);
                var rimLit = new Color(1f, 0.88f, 0.4f);
                var rimShade = new Color(0.88f, 0.5f, 0.07f);
                var faceLit = new Color(1f, 0.72f, 0.2f);
                var faceShade = new Color(0.86f, 0.44f, 0.09f);
                var groove = new Color(0.62f, 0.3f, 0.04f);
                var px = new Color32[size * size];
                float c = (size - 1) * 0.5f, r = size * 0.5f - 1.5f, aa = 1.5f / r;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - c) / r, dy = (y - c) / r;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float light = Mathf.Clamp01(0.5f + 0.5f * (-0.55f * dx + 0.83f * dy));
                        Color col = Color.Lerp(faceLit, faceShade, light);
                        col = Color.Lerp(col, groove, CoinEdge(d, 0.66f, aa));
                        col = Color.Lerp(col, Color.Lerp(rimShade, rimLit, light), CoinEdge(d, 0.71f, aa));
                        col = Color.Lerp(col, outline, CoinEdge(d, 0.91f, aa));
                        float hx = dx + 0.42f, hy = dy - 0.5f;
                        float hl = Mathf.Clamp01(1f - Mathf.Sqrt(hx * hx + hy * hy) / 0.32f) * (1f - CoinEdge(d, 0.91f, aa));
                        col = Color.Lerp(col, Color.white, hl * hl * 0.55f);
                        col.a = Mathf.Clamp01((1f - d) / aa);
                        px[y * size + x] = col;
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            }

            static float CoinEdge(float d, float edge, float aa) => Mathf.Clamp01((d - edge) / aa + 0.5f);
            public static Sprite Soft => soft != null ? soft : soft = Make(128, 0, (x, y) =>
            {
                float dx = (x + 0.5f - 64f) / 64f, dy = (y + 0.5f - 64f) / 64f;
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                return d * d;
            }, Vector4.zero);
            public static Sprite Round => round != null ? round : round = Make(64, 24, (x, y) => RoundRect(x, y, 64, 64, 24f), new Vector4(26, 26, 26, 26));
            public static Sprite Circle => circle != null ? circle : circle = Make(96, 0, (x, y) => Disc(x, y, 96, 47f), Vector4.zero);
            public static Sprite Ticket => ticket != null ? ticket : ticket = Make(128, 0, TicketPx, Vector4.zero, 80);
            public static Sprite Bars => bars != null ? bars : bars = Make(128, 0, BarsPx, Vector4.zero);
            public static Sprite Coin => coin != null ? coin : coin = Make(96, 0, CoinPx, Vector4.zero);
            public static Sprite Gem => gem != null ? gem : gem = Make(96, 0, GemPx, Vector4.zero);
            public static Sprite Lock => lockS != null ? lockS : lockS = Make(96, 0, LockPx, Vector4.zero, 110);

            delegate float Px(int x, int y);

            static Sprite Make(int w, int _, Px f, Vector4 border, int h = -1)
            {
                if (h < 0) h = w;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float a = Mathf.Clamp01(f(x, y));
                        px[y * w + x] = new Color32(255, 255, 255, (byte)(255 * a));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            }

            static float RoundRect(float x, float y, float w, float h, float r)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, w - r), cy = Mathf.Clamp(y + 0.5f, r, h - r);
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                return r - d + 0.5f;
            }

            static float Disc(float x, float y, float n, float r)
            {
                float dx = x + 0.5f - n * 0.5f, dy = y + 0.5f - n * 0.5f;
                return r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f;
            }

            static float TicketPx(int x, int y)
            {
                float a = RoundRect(x, y, 128, 80, 14f);
                // the punched notches on both sides + a perforation line
                float n1 = Mathf.Sqrt((x - 0f) * (x - 0f) + (y - 40f) * (y - 40f)) - 13f;
                float n2 = Mathf.Sqrt((x - 128f) * (x - 128f) + (y - 40f) * (y - 40f)) - 13f;
                a = Mathf.Min(a, Mathf.Min(n1, n2));
                if (Mathf.Abs(x - 88) < 2 && (y / 7) % 2 == 0) a = Mathf.Min(a, 0.25f);
                // a star on the stub
                float sx = x - 44f, sy = y - 40f;
                float ang = Mathf.Atan2(sy, sx), rr = Mathf.Sqrt(sx * sx + sy * sy);
                float star = 15f + 7f * Mathf.Cos(ang * 5f);
                if (rr < star) a = Mathf.Min(a, 0.35f);
                return a;
            }

            static float BarsPx(int x, int y)
            {
                float a = 0f;
                // four thin bars: the prize behind them stays readable
                for (int i = 0; i < 4; i++)
                {
                    float bx = 19f + i * 30f;
                    a = Mathf.Max(a, 3f - Mathf.Abs(x + 0.5f - bx));
                }
                if (y < 9 || y > 118) a = Mathf.Max(a, 1f);
                float edge = Mathf.Min(x, 127 - x);
                if (edge < 2) a = 0f;
                return Mathf.Clamp01(a);
            }

            static float CoinPx(int x, int y)
            {
                float d = Mathf.Sqrt((x + 0.5f - 48f) * (x + 0.5f - 48f) + (y + 0.5f - 48f) * (y + 0.5f - 48f));
                float a = 46f - d + 0.5f;
                if (Mathf.Abs(d - 32f) < 2.5f) a = Mathf.Min(a, 0.55f);
                return a;
            }

            static float GemPx(int x, int y)
            {
                float fx = x + 0.5f - 48f, fy = y + 0.5f - 48f;
                // a cut gem: flat table on top, point at the bottom
                float a = fy > 14f ? Mathf.Min(40f - Mathf.Abs(fx) - (fy - 14f) * 0.9f, 34f - fy) : 42f - Mathf.Abs(fx) - (14f - fy) * 1.05f;
                a = Mathf.Clamp01(a);
                if (Mathf.Abs(fy - 14f) < 1.6f || (fy > 14f && Mathf.Abs(Mathf.Abs(fx) - 14f) < 1.4f)) a = Mathf.Min(a, 0.6f);
                return a;
            }

            static float LockPx(int x, int y)
            {
                float body = RoundRect(x - 6, y, 84, 64, 12f);
                float fx = x + 0.5f - 48f, fy = y + 0.5f - 70f;
                float r = Mathf.Sqrt(fx * fx + fy * fy);
                float shackle = (fy > 0f || Mathf.Abs(fx) > 22f) ? 7f - Mathf.Abs(r - 25f) : 0f;
                if (fy < -6f) shackle = 0f;
                float a = Mathf.Max(body, shackle);
                float kx = x + 0.5f - 48f, ky = y + 0.5f - 32f;
                if (kx * kx + ky * ky < 64f || (Mathf.Abs(kx) < 3.5f && ky < 0f && ky > -18f)) a = Mathf.Min(a, 0.2f);
                return a;
            }
        }
    }
}
