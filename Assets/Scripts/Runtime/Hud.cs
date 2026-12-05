using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MossBot
{
    /// <summary>Minimal HUD + Tab panel (backpack & crafting) + title / pause / end screens, all built from code.</summary>
    public class Hud : MonoBehaviour
    {
        public static Font Reg, Bold;
        static Sprite round, ring, dot, diamond;
        Canvas canvas;
        RectTransform root;
        Text objTitle, objText, objSub, aimLabel, aimHint, prompt, statBag, statBat, statWater, restoreText;
        Image batFill, waterFill, crossRing, crossDot, fade;
        Image[] toolSlots = new Image[3];
        Text[] toolTexts = new Text[3];
        Image[] toolFrames = new Image[3], toolIcons = new Image[3], toolBadges = new Image[3];
        Text[] toolNums = new Text[3];
        RectTransform[] toolRoots = new RectTransform[3];
        bool toolIconsTried;
        RectTransform toastRoot, markerRoot;
        readonly List<ToastItem> toasts = new List<ToastItem>();
        GameObject panel, title, pause, end, help, hudRoot;
        RectTransform invGrid, storageList, recipeList;
        Text bagTitle, bagCount;
        Text storageTitle;
        Button lockedBtn;
        Text lockedBtnTxt;
        RectTransform lockedPills;
        string lockedBuiltKey;
        bool lockedOpen;
        static readonly Vector2 TL = new Vector2(0f, 1f), TR = new Vector2(1f, 1f);
        // bottom-left status: battery, dew, usable resources (storage + cart + boat + bag), bag line
        const float BarW = 404f;
        RectTransform statRect;
        Image statGlow, batBg;
        readonly Image[] resSwatch = new Image[8];
        readonly Text[] resText = new Text[8];
        static readonly Res[] ResOrder = { Res.Scrap, Res.Glass, Res.Seed, Res.Copper, Res.AlloyPlate, Res.PrecisionMotor, Res.Amber, Res.BioCell };
        readonly int[] resLast = { -1, -1, -1, -1, -1, -1, -1, -1 };
        readonly float[] resPop = new float[8];
        Text recipeTitle;
        Text panelHint, endStats;
        readonly List<RecipeRow> recipeRows = new List<RecipeRow>();
        readonly List<StorageLine> storageLines = new List<StorageLine>();
        int invBuiltSlots = -1, invBuiltFilled = -1;
        string recipesBuiltKey;
        // craft panel: tier tabs + 6 recipes per page (tab / page change rebuilds the rows; live refresh never does)
        public const int RecipesPerPage = 6;
        const float RowStep = 82f;
        int craftTier = 1, craftPage;
        bool recipeForceBuild, panelJustOpened;
        RectTransform tabBar;
        readonly Button[] tierTabs = new Button[2];
        readonly Text[] tierTabTxt = new Text[2];
        readonly Image[] tierTabDot = new Image[2];
        Button pagePrev, pageNext;
        Text pageText;
        readonly Image[] pageDots = new Image[4];
        public int CraftTier => craftTier;
        public int CraftPage => craftPage;
        int storageBuiltKey = int.MinValue;

        class RecipeRow
        {
            public Recipe R;
            public Image RowBg;
            public Text Name, Desc, BtnTxt;
            public Image Thumb;
            public string DescText;
            public Button Btn;
            public readonly List<Text> CostTxt = new List<Text>();
            public readonly List<Text> CostHave = new List<Text>();
            public readonly List<Image> CostBg = new List<Image>();
        }
        class StorageLine
        {
            public Text Value;
            public System.Func<Game, string> ValueOf;
            public System.Func<Game, Color> ColorOf;
        }
        readonly List<Marker> markers = new List<Marker>();
        Marker waypoint;
        public bool PanelOpen => panel.activeSelf;
        public bool PauseOpen => pause.activeSelf || help.activeSelf;
        public bool TitleOpen => title.activeSelf;
        public bool EndOpen => end.activeSelf;
        public bool HelpOpen => help.activeSelf;

        /// <summary>Capture mode: draw the UI through the camera so it lands in the render texture.</summary>
        public void SetCaptureCamera(Camera cam)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 0.5f;
        }
        public float FadeAlpha { get => fade.color.a; set => fade.color = new Color(0, 0, 0, value); }
        /// <summary>Story UI hooks: the whole canvas, the in-game HUD layer, and the camera to project with (null = overlay).</summary>
        public RectTransform UiRoot => root;
        public RectTransform HudLayer => (RectTransform)hudRoot.transform;
        public Camera UiCamera => canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        class ToastItem { public Text T; public Image Bg; public Image Stripe; public float Life; public string Key; public int Count; public Res Res; public string Dest; public float H = 46f; }
        float playT, hintT;

        /// <summary>Show the control footer for a few seconds (F1, or when a new control comes into play).</summary>
        public void ShowHints(float seconds) => hintT = Mathf.Max(hintT, seconds);
        class Marker { public RectTransform R; public Text T; public Image I; public Target Target; public Vector3 World; }

        static readonly Color PanelCol = new Color(0.13f, 0.16f, 0.14f, 0.88f);
        static readonly Color CardCol = new Color(0.2f, 0.24f, 0.21f, 0.92f);
        static readonly Color CreamText = new Color(0.97f, 0.94f, 0.86f);
        static readonly Color Muted = new Color(0.75f, 0.74f, 0.68f);
        static readonly Color Accent = new Color(0.62f, 0.92f, 0.72f);
        static readonly Color Warn = new Color(1f, 0.62f, 0.45f);
        static readonly Color OkGreen = new Color(0.72f, 0.95f, 0.78f);

        public static Hud Create(Transform parent)
        {
            Reg = Resources.Load<Font>("Fonts/NanumGothic-Regular");
            Bold = Resources.Load<Font>("Fonts/NanumGothic-Bold");
            MakeSprites();
            var go = new GameObject("HUD");
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<Hud>();
            h.Build();
            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(parent, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
            return h;
        }

        // ---------------------------------------------------------------- sprites
        static void MakeSprites()
        {
            if (round != null) return;
            round = MakeSprite(64, (x, y) => RoundRectAlpha(x, y, 64, 18), 22);
            ring = MakeSprite(128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(63.5f, 63.5f));
                return Mathf.Clamp01(1f - Mathf.Abs(d - 54f) / 6f) * 1f;
            }, 0);
            dot = MakeSprite(64, (x, y) => Mathf.Clamp01((30f - Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f))) / 2f), 0);
            diamond = MakeSprite(64, (x, y) => Mathf.Clamp01((28f - (Mathf.Abs(x - 31.5f) + Mathf.Abs(y - 31.5f))) / 2f), 0);
        }

        static float RoundRectAlpha(int x, int y, int s, float r)
        {
            float px = Mathf.Clamp(x + 0.5f, r, s - r), py = Mathf.Clamp(y + 0.5f, r, s - r);
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(px, py));
            return Mathf.Clamp01(r - d + 0.5f);
        }

        static Sprite MakeSprite(int s, System.Func<int, int, float> a, int border)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
                t.SetPixel(x, y, new Color(1, 1, 1, a(x, y)));
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // ---------------------------------------------------------------- helpers
        static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        static Image Img(RectTransform r, Color c, Sprite s = null, bool sliced = true)
        {
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = s ?? round;
            i.type = sliced && (s == null || s == round) ? Image.Type.Sliced : Image.Type.Simple;
            i.color = c;
            i.raycastTarget = false;
            return i;
        }

        static Text Txt(RectTransform r, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
        {
            var t = r.gameObject.AddComponent<Text>();
            t.font = bold ? Bold : Reg;
            t.fontSize = size;
            t.color = c;
            t.alignment = a;
            t.text = s;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            var sh = r.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.35f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        static Text Label(Transform parent, string s, int size, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 sz, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
            => Txt(Rect("T", parent, anchor, pivot, pos, sz), s, size, c, a, bold);

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        Button Btn(Transform parent, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, System.Action onClick, int fs = 26)
        {
            var r = Rect("Btn", parent, anchor, pivot, pos, size);
            var img = Img(r, new Color(0.35f, 0.55f, 0.42f, 0.95f));
            img.raycastTarget = true;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            b.colors = cb;
            b.onClick.AddListener(() => { AudioFX.I?.UiClick(); onClick(); });
            var t = Label(r, text, fs, CreamText, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAnchor.MiddleCenter, true);
            return b;
        }

        // ---------------------------------------------------------------- build
        void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            root = (RectTransform)transform;

            hudRoot = new GameObject("Hud", typeof(RectTransform));
            hudRoot.transform.SetParent(root, false);
            Stretch((RectTransform)hudRoot.transform);
            var hr = hudRoot.transform;

            markerRoot = Rect("Markers", hr, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(markerRoot);

            // crosshair
            crossRing = Img(Rect("Ring", hr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64)), new Color(1, 1, 1, 0.9f), ring, false);
            crossRing.type = Image.Type.Filled;
            crossRing.fillMethod = Image.FillMethod.Radial360;
            crossRing.fillOrigin = (int)Image.Origin360.Top;
            crossRing.fillAmount = 0f;
            crossDot = Img(Rect("Dot", hr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9, 9)), new Color(1, 1, 1, 0.85f), dot, false);
            aimLabel = Label(hr, "", 26, CreamText, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(52, 14), new Vector2(620, 34), TextAnchor.MiddleLeft, true);
            aimHint = Label(hr, "", 21, new Color(0.93f, 0.9f, 0.82f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(52, -18), new Vector2(620, 30), TextAnchor.MiddleLeft, true);
            aimLabel.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.55f);
            aimHint.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.55f);

            // objective card (top-left)
            var card = Rect("Objective", hr, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -26), new Vector2(560, 132));
            Img(card, PanelCol);
            var bar = Rect("Bar", card, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(6, 100));
            Img(bar, Accent);
            objTitle = Label(card, "목표", 20, Accent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -12), new Vector2(510, 26), TextAnchor.MiddleLeft, true);
            objText = Label(card, "", 27, CreamText, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -40), new Vector2(515, 40), TextAnchor.UpperLeft, true);
            objSub = Label(card, "", 20, Muted, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -84), new Vector2(515, 44), TextAnchor.UpperLeft);
            var rp = Rect("RestorePill", hr, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -26), new Vector2(220, 48));
            Img(rp, PanelCol);
            restoreText = Label(rp, "", 22, Accent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210, 40), TextAnchor.MiddleCenter, true);

            // status (bottom-left): battery, dew, usable resources (storage + cart + bag), bag line
            statGlow = Img(Rect("StatGlow", hr, new Vector2(0, 0), new Vector2(0, 0), new Vector2(22, 22), new Vector2(452, 170)), new Color(1f, 0.38f, 0.28f, 0f));
            var st = statRect = Rect("Status", hr, new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 28), new Vector2(440, 158));
            Img(st, PanelCol);
            statBat = Label(st, "배터리", 20, CreamText, TL, TL, new Vector2(18, -10), new Vector2(404, 26), TextAnchor.MiddleLeft, true);
            var bb = Rect("BatBg", st, TL, TL, new Vector2(18, -38), new Vector2(BarW, 16));
            batBg = Img(bb, new Color(0, 0, 0, 0.35f));
            batFill = Img(Rect("BatFill", bb, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(BarW, 16)), Accent);
            statWater = Label(st, "이슬", 20, CreamText, TL, TL, new Vector2(18, -58), new Vector2(404, 26), TextAnchor.MiddleLeft, true);
            var wb = Rect("WaterBg", st, TL, TL, new Vector2(18, -86), new Vector2(BarW, 9));
            Img(wb, new Color(0, 0, 0, 0.35f));
            waterFill = Img(Rect("WaterFill", wb, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(BarW, 9)), new Color(0.5f, 0.78f, 1f));
            for (int i = 0; i < resText.Length; i++)
            {
                resSwatch[i] = Img(Rect("ResSw", st, TL, TL, new Vector2(18, -100), new Vector2(14, 14)), ResInfo.Color(ResOrder[i]));
                resText[i] = Label(st, "", 20, CreamText, TL, TL, new Vector2(38, -100), new Vector2(112, 26), TextAnchor.MiddleLeft, true);
            }
            statBag = Label(st, "", 19, Muted, TL, TL, new Vector2(18, -130), new Vector2(404, 26), TextAnchor.MiddleLeft);

            // tool modes (bottom right): 3D icon of the multitool in each mode, key badge, name; the active one is raised and framed
            const float TW = 128f, TH = 154f, TGap = 12f;
            for (int i = 0; i < 3; i++)
            {
                Color mc0 = MultiTool.ModeColors[i + 1];
                var root0 = toolRoots[i] = Rect("Tool" + i, hr, new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(-28f - TW * 0.5f - (2 - i) * (TW + TGap), 28), new Vector2(TW, TH));
                toolFrames[i] = Img(Rect("Frame", root0, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(TW + 10, TH + 10)), new Color(mc0.r, mc0.g, mc0.b, 0f));
                toolSlots[i] = Img(Rect("Bg", root0, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(TW, TH)), PanelCol);
                toolIcons[i] = Img(Rect("Icon", root0, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(TW - 12, TW - 12)), new Color(1, 1, 1, 0), null, false);
                toolBadges[i] = Img(Rect("Badge", root0, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(20, -20), new Vector2(34, 34)), new Color(0.1f, 0.13f, 0.12f, 0.92f));
                toolNums[i] = Label(toolBadges[i].rectTransform, (i + 1).ToString(), 23, CreamText, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34), TextAnchor.MiddleCenter, true);
                toolTexts[i] = Label(root0, MultiTool.ModeNames[i + 1], 22, CreamText, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 7), new Vector2(TW - 6, 28), TextAnchor.MiddleCenter, true);
            }
            prompt = Label(hr, "", 26, CreamText, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(900, 40), TextAnchor.MiddleCenter, true);
            toastRoot = Rect("Toasts", hr, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -92), new Vector2(560, 400));

            waypoint = MakeMarker(true);

            BuildPanel();
            BuildTitle();
            BuildPause();
            BuildHelp();
            BuildEnd();

            fade = Img(Rect("Fade", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), new Color(0, 0, 0, 0), null, false);
            Stretch(fade.rectTransform);
            fade.sprite = null;
        }

        Marker MakeMarker(bool wp)
        {
            var r = Rect(wp ? "Waypoint" : "Badge", markerRoot, Vector2.zero, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(wp ? 260 : 300, wp ? 70 : 40));
            var m = new Marker { R = r };
            if (wp)
            {
                m.I = Img(Rect("D", r, new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(30, 30)), new Color(1f, 0.85f, 0.45f, 0.95f), diamond, false);
                m.T = Label(r, "", 20, new Color(1f, 0.9f, 0.6f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(260, 30), TextAnchor.MiddleCenter, true);
                m.T.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            }
            else
            {
                m.I = Img(r, new Color(0.98f, 0.82f, 0.3f, 0.92f));
                m.T = Label(r, "", 20, new Color(0.2f, 0.15f, 0.05f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(290, 36), TextAnchor.MiddleCenter, true);
                m.T.GetComponent<Shadow>().enabled = false;
            }
            r.gameObject.SetActive(false);
            return m;
        }

        // ---------------------------------------------------------------- panel
        void BuildPanel()
        {
            panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(root, false);
            var pr = (RectTransform)panel.transform;
            Stretch(pr);
            var dim = Img(Rect("Dim", pr, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), new Color(0.05f, 0.06f, 0.05f, 0.45f), null, false);
            Stretch(dim.rectTransform);
            dim.sprite = null;
            var box = Rect("Box", pr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1520, 780));
            Img(box, PanelCol);
            Label(box, "배낭 · 제작", 34, CreamText, TL, TL, new Vector2(36, -20), new Vector2(600, 46), TextAnchor.MiddleLeft, true);
            Label(box, "Tab / Esc 닫기", 21, Muted, TR, TR, new Vector2(-36, -28), new Vector2(300, 34), TextAnchor.MiddleRight);

            // left: backpack + usable materials
            var left = Rect("Left", box, TL, TL, new Vector2(36, -84), new Vector2(520, 664));
            Img(left, CardCol);
            bagTitle = Label(left, "배낭", 25, Accent, TL, TL, new Vector2(22, -14), new Vector2(360, 34), TextAnchor.MiddleLeft, true);
            bagCount = Label(left, "", 22, CreamText, TR, TR, new Vector2(-22, -16), new Vector2(200, 32), TextAnchor.MiddleRight, true);
            invGrid = Rect("Grid", left, TL, TL, new Vector2(22, -56), new Vector2(476, 250));
            storageTitle = Label(left, "재료 (제작에 쓰여요)", 25, Accent, TL, TL, new Vector2(22, -300), new Vector2(440, 34), TextAnchor.MiddleLeft, true);
            storageList = Rect("Storage", left, TL, TL, new Vector2(22, -342), new Vector2(476, 300));
            Label(left, "재료 숫자는 보관함 · 카트 · 배낭에 있는 걸 모두 합친 거예요. 충전 패드 근처에 오면 배낭 속 자원이 보관함으로 자동으로 옮겨져요.", 17, Muted,
                new Vector2(0, 0), new Vector2(0, 0), new Vector2(22, 12), new Vector2(476, 64), TextAnchor.LowerLeft);

            // right: recipes
            var right = Rect("Right", box, TL, TL, new Vector2(576, -84), new Vector2(908, 664));
            Img(right, CardCol);
            recipeTitle = Label(right, "미니 3D 프린터 — 제작", 25, Accent, TL, TL, new Vector2(22, -14), new Vector2(520, 36), TextAnchor.MiddleLeft, true);
            panelHint = Label(right, "", 20, Warn, TR, TR, new Vector2(-22, -16), new Vector2(420, 34), TextAnchor.MiddleRight, true);
            // tier tabs (left) + pager (right) on one bar
            tabBar = Rect("Tabs", right, TL, TL, new Vector2(18, -58), new Vector2(872, 44));
            for (int i = 0; i < 2; i++)
            {
                int tier = i + 1;
                var b = Btn(tabBar, "티어 " + tier, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(i * 186, 0), new Vector2(176, 42), () => SetCraftTier(tier), 21);
                tierTabs[i] = b;
                tierTabTxt[i] = b.GetComponentInChildren<Text>();
                tierTabDot[i] = Img(Rect("Dot", b.transform, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-14, -12), new Vector2(11, 11)), Accent, dot, false);
            }
            pageNext = Btn(tabBar, "다음 ▶", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(104, 40), () => SetCraftPage(craftPage + 1), 19);
            pageText = Label(tabBar, "1 / 1", 19, CreamText, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-114, 8), new Vector2(110, 24), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < pageDots.Length; i++)
                pageDots[i] = Img(Rect("PD", tabBar, new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-169 + i * 18, -12), new Vector2(10, 10)), Accent, dot, false);
            pagePrev = Btn(tabBar, "◀ 이전", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-228, 0), new Vector2(104, 40), () => SetCraftPage(craftPage - 1), 19);
            recipeList = Rect("Recipes", right, TL, TL, new Vector2(18, -110), new Vector2(872, RecipesPerPage * RowStep));
            // locked recipes: collapsed by default; opened it only shows "???" pills (names and zones stay a surprise)
            lockedBtn = Btn(right, "▶ 잠긴 레시피", new Vector2(0, 0), new Vector2(0, 0), new Vector2(18, 12), new Vector2(232, 38), () => { lockedOpen = !lockedOpen; RefreshPanel(false); }, 18);
            lockedBtn.targetGraphic.color = new Color(0f, 0f, 0f, 0.32f);
            lockedBtnTxt = lockedBtn.GetComponentInChildren<Text>();
            lockedBtnTxt.color = Muted;
            lockedPills = Rect("LockedPills", right, new Vector2(0, 0), new Vector2(0, 0), new Vector2(262, 12), new Vector2(620, 38));
            panel.SetActive(false);
        }


        static void Clear(RectTransform r)
        {
            for (int i = r.childCount - 1; i >= 0; i--) Destroy(r.GetChild(i).gameObject);
        }

        public void RefreshPanel() => RefreshPanel(true);

        /// <summary>
        /// Live updates must not Destroy the 제작 buttons. Rebuilding every few frames
        /// cancels a click in progress and resets hover, so the button blinks and needs mashing.
        /// </summary>
        public void RefreshPanel(bool rebuild)
        {
            var g = Game.I;
            bool atProc = g.PanelAtProcessor;
            bool nearPrinter = atProc ? g.NearProcessor : g.NearPrinter;
            bool printerOk = atProc || g.Progress.PrinterRepaired;
            bool busy = atProc ? Processor.I != null && Processor.I.Busy : Printer.I != null && Printer.I.Busy;
            recipeTitle.text = atProc ? "부품 가공기 — 가공" : "미니 3D 프린터 — 제작";
            panelHint.text = !printerOk ? "프린터를 먼저 수리하세요" : !nearPrinter ? (atProc ? "가공기 근처에서만 가공할 수 있어요" : "프린터 근처에서만 제작할 수 있어요") : (busy ? (atProc ? "가공 중…" : "출력 중…") : "");

            RefreshInv(g, rebuild);
            RefreshStorage(g, rebuild);
            RefreshRecipes(g, rebuild, atProc, nearPrinter, printerOk, busy);
            RefreshLocked(g, atProc);
        }

        void RefreshInv(Game g, bool rebuild)
        {
            int slots = g.Bag.SlotCount;
            int filled = g.Bag.Slots.Count;
            bagTitle.text = "배낭  <size=18><color=#bfbdad>칸마다 최대 " + g.Bag.StackSize + "개</color></size>";
            bagCount.text = g.Bag.TotalItems + " / " + g.Bag.Capacity;
            bagCount.color = g.Bag.TotalItems >= g.Bag.Capacity ? Warn : CreamText;
            int rows = Mathf.Max(1, (slots + 3) / 4);
            bool small = slots > 8;
            int cellH = small ? 74 : 92, step = cellH + 8;
            float invBottom = 56f + rows * step + (slots < 8 ? 30f : 0f) + 8f;
            storageTitle.rectTransform.anchoredPosition = new Vector2(22, -invBottom);
            storageList.anchoredPosition = new Vector2(22, -invBottom - 42f);
            bool structureOk = invGrid.childCount == slots + (slots < 8 ? 1 : 0)
                && slots == invBuiltSlots && filled == invBuiltFilled;
            if (!rebuild && structureOk)
            {
                for (int i = 0; i < filled; i++)
                {
                    var cell = invGrid.GetChild(i);
                    var s = g.Bag.Slots[i];
                    // cell children: 0 = colour swatch, 1 = short name, 2 = count (the cell itself carries the background Image)
                    cell.GetChild(0).GetComponent<Image>().color = ResInfo.Color(s.Type);
                    cell.GetChild(1).GetComponent<Text>().text = ResInfo.Short(s.Type);
                    cell.GetChild(2).GetComponent<Text>().text = s.Count.ToString();
                }
                return;
            }
            invBuiltSlots = slots;
            invBuiltFilled = filled;
            Clear(invGrid);
            for (int i = 0; i < slots; i++)
            {
                int col = i % 4, row = i / 4;
                var cell = Rect("Cell", invGrid, TL, TL, new Vector2(col * 119, -row * step), new Vector2(111, cellH));
                Img(cell, new Color(0, 0, 0, 0.28f));
                if (i < filled)
                {
                    var s = g.Bag.Slots[i];
                    var sw = Rect("Sw", cell, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, small ? -4 : -6), small ? new Vector2(22, 22) : new Vector2(32, 32));
                    Img(sw, ResInfo.Color(s.Type));
                    Label(cell, ResInfo.Short(s.Type), small ? 18 : 19, CreamText, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, small ? 26 : 30), new Vector2(106, 24), TextAnchor.MiddleCenter, true);
                    Label(cell, s.Count.ToString(), small ? 19 : 21, CreamText, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, small ? 3 : 6), new Vector2(106, 24), TextAnchor.MiddleCenter, true);
                }
            }
            if (slots < 8)
                Label(invGrid, "배낭 확장 Lv.1로 8칸까지 늘릴 수 있어요", 18, Muted, TL, TL, new Vector2(0, -rows * step), new Vector2(476, 28));
        }


        int StorageKey(Game g)
        {
            int k = 0;
            if (g.Progress.EnteredZone2) k |= 1;
            if (g.Available(Res.Copper) > 0) k |= 2;
            if (g.Available(Res.AlloyPlate) > 0) k |= 4;
            if (g.Available(Res.PrecisionMotor) > 0) k |= 8;
            if (g.Progress.MirrorFound && !g.Progress.ReflectorFixed) k |= 16;
            if (g.Cart != null) k |= 32;
            if (g.Boat != null) k |= 64;
            return k;
        }

        void RefreshStorage(Game g, bool rebuild)
        {
            int key = StorageKey(g);
            if (rebuild || storageLines.Count == 0 || key != storageBuiltKey)
            {
                storageBuiltKey = key;
                Clear(storageList);
                storageLines.Clear();
                int slot = 0;        // 0 = left column, 1 = right column
                float y = 0f;
                void Line(string a, System.Func<Game, string> b, System.Func<Game, Color> c, bool full = false)
                {
                    if (full && slot == 1) { slot = 0; y += 30f; }
                    float x = full ? 0f : slot * 244f, w = full ? 476f : 232f;
                    Label(storageList, a, 20, CreamText, TL, TL, new Vector2(x, -y), new Vector2(w - 96f, 30));
                    var ln = new StorageLine();
                    ln.Value = Label(storageList, "", 20, CreamText, TL, TL, new Vector2(x + w - 100f, -y), new Vector2(100, 30), TextAnchor.MiddleRight, true);
                    ln.ValueOf = b;
                    ln.ColorOf = c;
                    storageLines.Add(ln);
                    if (full || slot == 1) { slot = 0; y += 30f; } else slot = 1;
                }
                foreach (Res r in new[] { Res.Scrap, Res.Glass, Res.Seed, Res.Copper, Res.AlloyPlate, Res.PrecisionMotor })
                {
                    var rr = r;
                    if (r <= Res.Seed || g.Progress.EnteredZone2 || g.Available(r) > 0)
                        Line(ResInfo.Name(r), gg => gg.Available(rr).ToString(), _ => CreamText);
                }
                if (g.Progress.MirrorFound && !g.Progress.ReflectorFixed) Line("거울 조각", _ => "1", _ => new Color(0.8f, 0.92f, 1f));
                Line("이슬 (물탱크)", gg => gg.Tank.Whole + " / " + gg.Tank.Capacity, _ => new Color(0.6f, 0.85f, 1f));
                if (g.Cart != null)
                    Line("카트 적재함", gg => gg.Cart.Cargo.TotalItems + " / " + gg.Cart.Cargo.Capacity, _ => CreamText);
                if (g.Boat != null)
                    Line("보트 적재함", gg => gg.Boat.Cargo.TotalItems + " / " + gg.Boat.Cargo.Capacity, _ => CreamText);
                Line("피워낸 화분", gg => gg.Progress.BloomedAny + " / " + gg.World.Pots.Count + (gg.Progress.BloomedSmall > 0 ? "  (작게 " + gg.Progress.BloomedSmall + ")" : ""), _ => new Color(0.95f, 0.7f, 0.8f), true);
            }
            foreach (var ln in storageLines)
            {
                ln.Value.text = ln.ValueOf(g);
                ln.Value.color = ln.ColorOf(g);
            }
        }


        /// <summary>Printer recipes split by tier (Tier 1 = Zone 1, Tier 2 = Zone 2; later-zone recipes that are open fold into Tier 2).</summary>
        static int TierOf(Recipe r) => r.Zone <= 1 ? 1 : 2;

        static readonly List<Recipe> tmpList = new List<Recipe>();

        /// <summary>Recipes listed (open) for the machine; for the printer only the given tier (0 = all).</summary>
        static void Listed(Game g, bool atProc, int tier, List<Recipe> into)
        {
            into.Clear();
            foreach (var r in RecipeBook.All)
            {
                if ((r.Kind == RecipeKind.Part) != atProc || !g.RecipeUnlocked(r)) continue;
                if (!atProc && tier > 0 && TierOf(r) != tier) continue;
                into.Add(r);
            }
        }

        bool CanCraftNow(Game g, Recipe r)
        {
            bool made = r.OneShot && g.Progress.Crafted.Contains(r.Id);
            return !made && g.Progress.Has(r.NeedsFlag) && g.Missing(r.Costs).Count == 0 && !(r.Id == "cartbed" && g.Cart == null);
        }

        bool AnyCraftable(Game g, List<Recipe> list, int from, int count)
        {
            for (int i = from; i < Mathf.Min(list.Count, from + count); i++) if (CanCraftNow(g, list[i])) return true;
            return false;
        }

        static bool TierVisible(Game g, int tier)
        {
            if (tier == 2 && g.Progress.UnlockedZone < 2) return false;
            Listed(g, false, tier, tmpList);
            return tmpList.Count > 0;
        }

        /// <summary>Capture/test: press a tab or pager button through its real onClick.</summary>
        public void CapturePress(string which)
        {
            if (which == "locked") { if (lockedBtn != null && lockedBtn.gameObject.activeInHierarchy) lockedBtn.onClick.Invoke(); return; }
            Button b = which == "tier1" ? tierTabs[0] : which == "tier2" ? tierTabs[1] : which == "next" ? pageNext : pagePrev;
            if (b != null && b.gameObject.activeInHierarchy && b.interactable) b.onClick.Invoke();
        }
        /// <summary>Capture/test: instance ids of the 제작 buttons now on screen (live refresh must keep them).</summary>
        public string RecipeButtonIds()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var r in recipeRows) sb.Append(r.R.Id).Append(':').Append(r.Btn != null ? r.Btn.GetInstanceID() : 0).Append(' ');
            return sb.ToString();
        }
        public string RecipeRowsInfo()
        {
            var sb = new System.Text.StringBuilder("tier " + craftTier + " page " + (craftPage + 1) + " tabs " + tierTabs[0].gameObject.activeSelf + "/" + tierTabs[1].gameObject.activeSelf + " :: ");
            foreach (var r in recipeRows) sb.Append(r.R.Id).Append('[').Append(r.BtnTxt.text).Append(r.Btn.interactable ? "+" : "-").Append(r.Thumb.sprite != null ? " 3d" : " nothumb").Append("] ");
            return sb.ToString();
        }

        void SetCraftTier(int tier)
        {
            if (tier == craftTier) return;
            craftTier = tier;
            craftPage = 0;
            recipeForceBuild = true;
            AudioFX.I?.Tok();
            RefreshPanel(false);
        }

        void SetCraftPage(int page)
        {
            if (page == craftPage || page < 0) return;
            craftPage = page;
            recipeForceBuild = true;
            RefreshPanel(false);
        }

        /// <summary>On open: stay on the picked tier/page unless it has nothing craftable and another one does.</summary>
        void PickDefaultTierPage(Game g)
        {
            var cur = new List<Recipe>();
            if (!TierVisible(g, craftTier)) { craftTier = 1; craftPage = 0; }
            Listed(g, false, craftTier, cur);
            if (AnyCraftable(g, cur, craftPage * RecipesPerPage, RecipesPerPage)) return;
            for (int t = 1; t <= 2; t++)
            {
                if (!TierVisible(g, t)) continue;
                Listed(g, false, t, cur);
                for (int p = 0; p * RecipesPerPage < cur.Count; p++)
                    if (AnyCraftable(g, cur, p * RecipesPerPage, RecipesPerPage)) { craftTier = t; craftPage = p; return; }
            }
        }

        readonly List<Recipe> pageList = new List<Recipe>();

        void RefreshRecipes(Game g, bool rebuild, bool atProc, bool nearPrinter, bool printerOk, bool busy)
        {
            if (!atProc && rebuild && panelJustOpened) PickDefaultTierPage(g);
            panelJustOpened = false;
            if (!atProc && !TierVisible(g, craftTier)) { craftTier = 1; craftPage = 0; }
            Listed(g, atProc, atProc ? 0 : craftTier, pageList);
            int pages = Mathf.Max(1, (pageList.Count + RecipesPerPage - 1) / RecipesPerPage);
            if (craftPage >= pages) craftPage = pages - 1;
            int first = craftPage * RecipesPerPage, count = Mathf.Min(RecipesPerPage, pageList.Count - first);

            // tabs + pager are persistent: update in place every refresh
            tabBar.gameObject.SetActive(!atProc);
            if (!atProc)
            {
                var tl = new List<Recipe>();
                for (int i = 0; i < 2; i++)
                {
                    int tier = i + 1;
                    bool vis = TierVisible(g, tier);
                    tierTabs[i].gameObject.SetActive(vis);
                    if (!vis) continue;
                    Listed(g, false, tier, tl);
                    bool sel = tier == craftTier;
                    tierTabs[i].targetGraphic.color = sel ? new Color(0.35f, 0.55f, 0.42f, 0.98f) : new Color(0f, 0f, 0f, 0.28f);
                    tierTabTxt[i].text = "티어 " + tier + "  <size=17>" + tl.Count + "개</size>";
                    tierTabTxt[i].color = sel ? CreamText : Muted;
                    tierTabDot[i].gameObject.SetActive(!sel && AnyCraftable(g, tl, 0, tl.Count));
                }
                pagePrev.interactable = craftPage > 0;
                pageNext.interactable = craftPage < pages - 1;
                pageText.text = (craftPage + 1) + " / " + pages + " 쪽";
                for (int i = 0; i < pageDots.Length; i++)
                {
                    bool on = i < pages;
                    pageDots[i].gameObject.SetActive(on);
                    if (!on) continue;
                    float x = -169f - (pages - 1) * 9f + i * 18f;
                    pageDots[i].rectTransform.anchoredPosition = new Vector2(x, -12);
                    pageDots[i].color = i == craftPage ? Accent : new Color(1f, 1f, 1f, 0.25f);
                }
            }

            var keySb = new System.Text.StringBuilder(atProc ? "P|" : "C" + craftTier + "." + craftPage + "|");
            for (int i = 0; i < count; i++) keySb.Append(pageList[first + i].Id).Append(',');
            keySb.Append('|');
            foreach (var r in RecipeBook.All)
                if ((r.Kind == RecipeKind.Part) == atProc && !g.RecipeUnlocked(r)) keySb.Append(r.Id).Append(',');
            string key = keySb.ToString();

            bool needBuild = rebuild || recipeForceBuild || key != recipesBuiltKey || recipeRows.Count != count;
            if (!needBuild)
            {
                // live refresh: update the visible rows in place (never Destroy the 제작 buttons here)
                for (int i = 0; i < recipeRows.Count; i++)
                    if (!ApplyRecipeRow(recipeRows[i], g, nearPrinter, printerOk, busy, atProc))
                    {
                        needBuild = true;
                        break;
                    }
            }
            if (!needBuild) return;

            recipeForceBuild = false;
            recipesBuiltKey = key;
            Clear(recipeList);
            recipeRows.Clear();
            float top = atProc ? 58f : 110f;
            recipeList.anchoredPosition = new Vector2(18, -top);
            for (int i = 0; i < count; i++)
            {
                var r = pageList[first + i];
                var rr = Rect("R", recipeList, TL, TL, new Vector2(0, -i * RowStep), new Vector2(872, RowStep - 6));
                var rowv = new RecipeRow { R = r };
                rowv.RowBg = Img(rr, new Color(0, 0, 0, 0.25f));
                // 3D capture of the item, left of the name
                var tf = Rect("ThumbFrame", rr, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(72, 72));
                Img(tf, new Color(0.3f, 0.37f, 0.32f, 0.95f));
                var tr = Rect("Thumb", tf, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68, 68));
                rowv.Thumb = tr.gameObject.AddComponent<Image>();
                rowv.Thumb.raycastTarget = false;
                rowv.Thumb.preserveAspect = true;
                rowv.Thumb.sprite = ItemThumbs.Get(r.Id);
                if (rowv.Thumb.sprite == null) rowv.Thumb.color = new Color(1, 1, 1, 0);
                string kind = r.Kind == RecipeKind.Machine ? "기계" : r.Kind == RecipeKind.Upgrade ? "업그레이드" : r.Kind == RecipeKind.Part ? "가공품" : r.Kind == RecipeKind.Module ? "모듈" : "탈것";
                // cost chips sit right-aligned next to the button; the name / description take the remaining width
                const float btnW = 122f, chipW = 108f, chipStep = 114f;
                int nc = r.Costs.Length;
                float chipsLeft = 872f - 8f - btnW - 8f - (nc * chipStep - 6f);
                float textW = Mathf.Max(200f, chipsLeft - 98f);
                rowv.Name = Label(rr, r.Name, 23, CreamText, TL, TL, new Vector2(90, -8), new Vector2(textW, 28), TextAnchor.MiddleLeft, true);
                rowv.Name.resizeTextForBestFit = true; rowv.Name.resizeTextMinSize = 17; rowv.Name.resizeTextMaxSize = 23;
                rowv.DescText = kind + " · " + r.Desc;
                rowv.Desc = Label(rr, rowv.DescText, 16, Muted, TL, TL, new Vector2(90, -38), new Vector2(textW, 36), TextAnchor.UpperLeft);
                rowv.Desc.resizeTextForBestFit = true; rowv.Desc.resizeTextMinSize = 13; rowv.Desc.resizeTextMaxSize = 16;
                for (int ci = 0; ci < nc; ci++)
                {
                    var c = r.Costs[ci];
                    var chip = Rect("C", rr, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(chipsLeft + ci * chipStep, 0), new Vector2(chipW, 56));
                    rowv.CostBg.Add(Img(chip, new Color(ResInfo.Color(c.Type).r, ResInfo.Color(c.Type).g, ResInfo.Color(c.Type).b, 0.25f)));
                    var t1 = Label(chip, "", 17, CreamText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -5), new Vector2(chipW - 6, 24), TextAnchor.MiddleCenter, true);
                    var t2 = Label(chip, "", 16, CreamText, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 5), new Vector2(chipW - 6, 24), TextAnchor.MiddleCenter, true);
                    t1.resizeTextForBestFit = true; t1.resizeTextMinSize = 12; t1.resizeTextMaxSize = 17;
                    t2.resizeTextForBestFit = true; t2.resizeTextMinSize = 12; t2.resizeTextMaxSize = 16;
                    rowv.CostTxt.Add(t1);
                    rowv.CostHave.Add(t2);
                }
                var recipe = r;
                rowv.Btn = Btn(rr, "제작", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(btnW, 54), () => g.TryCraft(recipe), 22);
                var bcb = rowv.Btn.colors; bcb.disabledColor = Color.white; rowv.Btn.colors = bcb;   // the row colours the button itself
                rowv.BtnTxt = rowv.Btn.GetComponentInChildren<Text>();
                rowv.BtnTxt.rectTransform.sizeDelta = new Vector2(btnW - 10f, 32f);
                rowv.BtnTxt.resizeTextForBestFit = true; rowv.BtnTxt.resizeTextMinSize = 13; rowv.BtnTxt.resizeTextMaxSize = 22;
                recipeRows.Add(rowv);
                ApplyRecipeRow(rowv, g, nearPrinter, printerOk, busy, atProc);
            }
        }

        /// <summary>Locked recipes: one collapsed line; opened it shows "???" pills only (no names, zones or costs).</summary>
        void RefreshLocked(Game g, bool atProc)
        {
            int n = 0;
            foreach (var r in RecipeBook.All)
                if ((r.Kind == RecipeKind.Part) == atProc && !g.RecipeUnlocked(r)) n++;
            lockedBtn.gameObject.SetActive(n > 0);
            if (n == 0) { lockedPills.gameObject.SetActive(false); return; }
            lockedBtnTxt.text = (lockedOpen ? "▼ " : "▶ ") + "잠긴 레시피 " + n + "개";
            lockedPills.gameObject.SetActive(lockedOpen);
            string key = n + "|" + lockedOpen;
            if (key == lockedBuiltKey) return;
            lockedBuiltKey = key;
            Clear(lockedPills);
            if (!lockedOpen) return;
            int shown = Mathf.Min(n, 8);
            for (int i = 0; i < shown; i++)
            {
                var pill = Rect("Pill", lockedPills, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(i * 56f, 0), new Vector2(50, 30));
                Img(pill, new Color(0, 0, 0, 0.3f));
                string pt = (n > 8 && i == shown - 1) ? "+" + (n - shown + 1) : "???";
                Label(pill, pt, 16, Muted, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50, 28), TextAnchor.MiddleCenter, true);
            }
            Label(lockedPills, "새 구역을 복원하면 열려요", 17, Muted, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(shown * 56f + 8f, 0), new Vector2(620f - shown * 56f - 8f, 30), TextAnchor.MiddleLeft);
        }

        bool ApplyRecipeRow(RecipeRow row, Game g, bool nearPrinter, bool printerOk, bool busy, bool atProc)
        {
            var r = row.R;
            if ((r.Kind == RecipeKind.Part) != atProc || !g.RecipeUnlocked(r)) return false;
            if (row.CostTxt.Count != r.Costs.Length) return false;
            bool made = r.OneShot && g.Progress.Crafted.Contains(r.Id);
            bool flagOk = g.Progress.Has(r.NeedsFlag);
            bool afford = g.Missing(r.Costs).Count == 0;
            bool needsCart = r.Id == "cartbed" && g.Cart == null;
            row.RowBg.color = new Color(0, 0, 0, made ? 0.12f : 0.25f);
            row.Name.color = made ? Muted : CreamText;
            if (row.Thumb.sprite != null) row.Thumb.color = made ? new Color(1, 1, 1, 0.45f) : Color.white;
            // cost chips: "고철 필요 3" over "보유 13" (have = storage + cart + boat + bag), or "보유 1 · 부족 2"
            for (int i = 0; i < r.Costs.Length; i++)
            {
                var c = r.Costs[i];
                int have = g.Available(c.Type);
                bool shortOf = !made && have < c.Amount;
                var rc = ResInfo.Color(c.Type);
                row.CostTxt[i].text = ResInfo.Short(c.Type) + " 필요 " + c.Amount;
                row.CostTxt[i].color = made ? Muted : CreamText;
                row.CostHave[i].text = made ? "" : shortOf ? "보유 " + have + " · 부족 " + (c.Amount - have) : "보유 " + (have > 99 ? "99+" : have.ToString());
                row.CostHave[i].color = shortOf ? Warn : OkGreen;
                row.CostBg[i].color = shortOf ? new Color(0.72f, 0.28f, 0.2f, 0.4f) : new Color(rc.r, rc.g, rc.b, made ? 0.12f : 0.25f);
            }
            // button: says what is wrong instead of a plain "제작"
            string label; bool ok = false;
            if (made) label = "완료";
            else if (!flagOk) label = "잠김";
            else if (!printerOk) label = "수리 필요";
            else if (busy) label = atProc ? "가공 중…" : "출력 중…";
            else if (needsCart) label = "카트 필요";
            else if (!afford) label = "재료 부족";
            else if (!nearPrinter) label = atProc ? "가공기 앞으로" : "프린터 앞으로";
            else { label = atProc ? "가공" : "제작"; ok = true; }
            row.BtnTxt.text = label;
            row.Btn.interactable = ok;
            row.Btn.targetGraphic.color = ok ? new Color(0.36f, 0.62f, 0.44f, 1f) : made || !flagOk ? new Color(0.17f, 0.2f, 0.18f, 0.9f) : new Color(0.22f, 0.2f, 0.17f, 0.95f);
            row.BtnTxt.color = ok ? Color.white : made || !flagOk ? Muted : new Color(1f, 0.8f, 0.62f);
            bool showLock = !flagOk && !made && !string.IsNullOrEmpty(r.LockText);
            string desc = showLock ? "잠김 · " + r.LockText : needsCart && !made ? row.DescText + "  (카트가 있어야 해요)" : row.DescText;
            if (row.Desc.text != desc) row.Desc.text = desc;
            row.Desc.color = showLock ? Warn : Muted;
            return true;
        }


        public void OpenPanel(bool open)
        {
            if (open == panel.activeSelf) return;
            if (open) AudioFX.I?.UiOpen(); else AudioFX.I?.UiClose();
            panel.SetActive(open);
            hudRoot.SetActive(!open && !title.activeSelf);
            panelJustOpened = open;
            if (open) { lockedOpen = false; lockedBuiltKey = null; }
            if (open) RefreshPanel();
            Game.I.UpdateCursor();
        }

        // ---------------------------------------------------------------- title / pause / help / end
        void BuildTitle()
        {
            title = new GameObject("Title", typeof(RectTransform));
            title.transform.SetParent(root, false);
            var tr = (RectTransform)title.transform;
            Stretch(tr);
            var gt = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 256; i++)
            {
                float u = i / 255f;
                float a = 0.78f * Mathf.Pow(1f - Mathf.SmoothStep(0f, 1f, u), 1.4f);
                gt.SetPixel(i, 0, new Color(0.06f, 0.08f, 0.05f, a));
            }
            gt.Apply();
            var graw = new GameObject("Grad", typeof(RectTransform), typeof(RawImage));
            graw.transform.SetParent(tr, false);
            var grt = (RectTransform)graw.transform;
            grt.anchorMin = Vector2.zero; grt.anchorMax = new Vector2(0.75f, 1f);
            grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
            var gri = graw.GetComponent<RawImage>();
            gri.texture = gt;
            gri.raycastTarget = false;
            Label(tr, "모스봇", 132, CreamText, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(110, 150), new Vector2(800, 170), TextAnchor.MiddleLeft, true);
            Label(tr, "MossBot", 40, Accent, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(118, 50), new Vector2(800, 50), TextAnchor.MiddleLeft, true);
            Label(tr, "버려진 거대 유리온실, 손바닥만 한 수리 로봇이 깨어났어요.\n고치고, 물을 주고, 다시 초록으로.", 28, CreamText, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(118, -40), new Vector2(800, 90), TextAnchor.UpperLeft);
            var start = Label(tr, "아무 키나 눌러 시작", 30, new Color(1f, 0.92f, 0.65f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(118, -170), new Vector2(800, 44), TextAnchor.MiddleLeft, true);
            start.gameObject.AddComponent<Blink>();
            Label(tr, "Zone 1 〈시작의 화분 마당〉 · Zone 2 〈공구 창고〉 프로토타입", 20, Muted, new Vector2(0, 0), new Vector2(0, 0), new Vector2(118, 40), new Vector2(800, 30));
        }

        void BuildPause()
        {
            pause = new GameObject("Pause", typeof(RectTransform));
            pause.transform.SetParent(root, false);
            var pr = (RectTransform)pause.transform;
            Stretch(pr);
            var dim = Img(Rect("Dim", pr, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), new Color(0, 0, 0, 0.5f), null, false);
            Stretch(dim.rectTransform);
            dim.sprite = null;
            var box = Rect("Box", pr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 420));
            Img(box, PanelCol);
            Label(box, "일시정지", 40, CreamText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(400, 56), TextAnchor.MiddleCenter, true);
            Btn(box, "계속하기", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(360, 70), () => Game.I.SetPaused(false));
            Btn(box, "조작법", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -205), new Vector2(360, 70), () => ShowHelp(true));
            Btn(box, "게임 종료", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(360, 70), Game.Quit);
            pause.SetActive(false);
        }

        void BuildHelp()
        {
            help = new GameObject("Help", typeof(RectTransform));
            help.transform.SetParent(root, false);
            var pr = (RectTransform)help.transform;
            Stretch(pr);
            var dim = Img(Rect("Dim", pr, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), new Color(0, 0, 0, 0.55f), null, false);
            Stretch(dim.rectTransform);
            dim.sprite = null;
            var box = Rect("Box", pr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 764));
            Img(box, PanelCol);
            Label(box, "조작법", 40, CreamText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(400, 56), TextAnchor.MiddleCenter, true);
            string[,] rows =
            {
                { "WASD", "이동 (카메라 방향 기준)" }, { "Space", "점프" }, { "Shift", "대시 (배터리 소모)" }, { "마우스", "카메라 360° 회전" },
                { "Ctrl + 휠  /  - =", "카메라 줌" }, { "휠  /  1 · 2 · 3", "멀티툴 모드: 자석 흡입 · 물 분사 · 수리 빔" },
                { "좌클릭 (길게)", "멀티툴 사용 (배터리 2.5/초)" }, { "E", "기계 상호작용 · 살펴보기 · 카트 타기/내리기" }, { "Tab", "배낭 · 제작 창" },
                { "J", "정원 일지" }, { "우클릭", "설치 취소" }, { "Esc", "일시정지" }, { "F11", "전체화면 전환" }
            };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                Label(box, rows[i, 0], 24, Accent, new Vector2(0, 1), new Vector2(0, 1), new Vector2(70, -100 - i * 44), new Vector2(280, 40), TextAnchor.MiddleLeft, true);
                Label(box, rows[i, 1], 24, CreamText, new Vector2(0, 1), new Vector2(0, 1), new Vector2(340, -100 - i * 44), new Vector2(520, 40));
            }
            Btn(box, "닫기", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(240, 60), () => ShowHelp(false));
            help.SetActive(false);
        }

        void BuildEnd()
        {
            end = new GameObject("End", typeof(RectTransform));
            end.transform.SetParent(root, false);
            var pr = (RectTransform)end.transform;
            Stretch(pr);
            var dim = Img(Rect("Dim", pr, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), new Color(0.05f, 0.08f, 0.05f, 0.55f), null, false);
            Stretch(dim.rectTransform);
            dim.sprite = null;
            var box = Rect("Box", pr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 560));
            Img(box, PanelCol);
            Label(box, "Zone 1 〈시작의 화분 마당〉 복원 완료!", 38, CreamText, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(800, 56), TextAnchor.MiddleCenter, true);
            Label(box, "자갈 경사로 너머로 Zone 2 〈공구 창고〉가 보여요.\n이 프로토타입은 여기까지예요. 계속 둘러봐도 좋아요!", 24, Muted,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(760, 80), TextAnchor.MiddleCenter);
            endStats = Label(box, "", 24, Accent, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(760, 180), TextAnchor.UpperCenter, true);
            Btn(box, "계속 둘러보기", new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(-10, 36), new Vector2(300, 66), () => Game.I.CloseEnd());
            Btn(box, "게임 종료", new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(10, 36), new Vector2(300, 66), Game.Quit);
            end.SetActive(false);
        }

        public void ShowTitle(bool on)
        {
            title.SetActive(on);
            hudRoot.SetActive(!on);
        }

        public void ShowPause(bool on)
        {
            pause.SetActive(on);
            if (!on) help.SetActive(false);
        }

        public void ShowHelp(bool on)
        {
            help.SetActive(on);
            Game.I.UpdateCursor();
        }

        public void ShowEnd(bool on, string stats)
        {
            end.SetActive(on);
            if (on) endStats.text = stats;
        }

        public void SetHudVisible(bool on) => hudRoot.SetActive(on);

        // ---------------------------------------------------------------- per-frame
        // At most 2 toasts are on screen (right side, under the restore pill); the rest wait in a short queue (oldest dropped past 4).
        // Pickups merge into one line per resource ("고철 +3 → 배낭"); finished jobs clear their "…중" / prompt toasts.
        const int MaxToasts = 2;
        class QItem { public string Msg; public bool Warn; public string Key; public int Count; public Res Res; public string Dest; }
        readonly List<QItem> toastQueue = new List<QItem>();

        public void Toast(string msg, bool warn = false)
        {
            foreach (var t in toasts)
                if (t.Key == null && t.T.text == msg) { t.Life = Mathf.Max(t.Life, 2.2f); return; }
            foreach (var q in toastQueue)
                if (q.Key == null && q.Msg == msg) return;
            toastQueue.Add(new QItem { Msg = msg, Warn = warn });
            while (toastQueue.Count > 4) toastQueue.RemoveAt(0);
            DrainToasts();
        }

        static string PickText(Res r, int n, string dest) => ResInfo.Short(r) + " +" + n + "  → " + dest;

        /// <summary>One merged line per resource and destination: "고철 +3 → 배낭".</summary>
        // ---------------------------------------------------------------- juice: "+1" numbers that pop at the robot and fly into the bag line
        class FlyNum { public RectTransform R; public Text T; public Vector2 From, To; public float Age; }
        readonly List<FlyNum> flyNums = new List<FlyNum>();
        float bagPunch;
        public int FlyNumbersShown { get; private set; }

        public void FlyNumber(Res r, Vector3 world, int n = 1)
        {
            if (hudRoot == null || !hudRoot.activeInHierarchy || statBag == null) return;
            var cam = Game.I != null ? Game.I.Camera : null;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0.1f) return;
            Camera uic = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var parent = (RectTransform)hudRoot.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, sp, uic, out Vector2 from)) return;
            Vector2 bagScreen = RectTransformUtility.WorldToScreenPoint(uic, statBag.rectTransform.TransformPoint(new Vector3(60f, 0f, 0f)));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, bagScreen, uic, out Vector2 to);
            if (flyNums.Count >= 8) { Destroy(flyNums[0].R.gameObject); flyNums.RemoveAt(0); }
            var t = Label(parent, "+" + n + " " + ResInfo.Short(r), 30, Color.Lerp(ResInfo.Color(r), Color.white, 0.35f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), from, new Vector2(220, 40), TextAnchor.MiddleCenter, true);
            var sh = t.gameObject.AddComponent<Outline>(); sh.effectColor = new Color(0.1f, 0.08f, 0.06f, 0.95f); sh.effectDistance = new Vector2(2f, -2f);
            t.raycastTarget = false;
            t.rectTransform.anchoredPosition = from;
            t.rectTransform.localScale = Vector3.zero;
            flyNums.Add(new FlyNum { R = t.rectTransform, T = t, From = from, To = to, Age = 0f });
            FlyNumbersShown++;
        }

        void TickFlyNums(float dt)
        {
            for (int i = flyNums.Count - 1; i >= 0; i--)
            {
                var f = flyNums[i];
                f.Age += dt;
                float a = f.Age;
                Vector2 rise = f.From + new Vector2(0f, 46f);
                if (a < 0.32f)
                {
                    float u = a / 0.32f;
                    float sc = u < 0.45f ? Mathf.Lerp(0f, 1.25f, u / 0.45f) : Mathf.Lerp(1.25f, 1f, (u - 0.45f) / 0.55f);
                    f.R.localScale = Vector3.one * sc;
                    f.R.anchoredPosition = Vector2.Lerp(f.From, rise, 1f - (1f - u) * (1f - u));
                }
                else
                {
                    float u = Mathf.Clamp01((a - 0.32f) / 0.55f);
                    float e = u * u;
                    f.R.anchoredPosition = Vector2.Lerp(rise, f.To, e) + new Vector2(0f, Mathf.Sin(u * Mathf.PI) * 40f);
                    f.R.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, e);
                    var c = f.T.color; c.a = 1f - Mathf.Clamp01((u - 0.75f) / 0.25f); f.T.color = c;
                    if (u >= 1f) { Destroy(f.R.gameObject); flyNums.RemoveAt(i); bagPunch = 1f; }
                }
            }
            if (bagPunch > 0f)
            {
                bagPunch = Mathf.Max(0f, bagPunch - dt * 5f);
                statBag.rectTransform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(bagPunch * Mathf.PI));
            }
        }

        public void PickupToast(Res r, string dest)
        {
            string key = "pick|" + (int)r + "|" + dest;
            foreach (var t in toasts)
                if (t.Key == key) { t.Count++; t.T.text = PickText(r, t.Count, dest); t.Life = 2.2f; FitToast(t); return; }
            foreach (var q in toastQueue)
                if (q.Key == key) { q.Count++; q.Msg = PickText(r, q.Count, dest); return; }
            toastQueue.Add(new QItem { Msg = PickText(r, 1, dest), Key = key, Count = 1, Res = r, Dest = dest });
            while (toastQueue.Count > 4) toastQueue.RemoveAt(0);
            DrainToasts();
        }

        /// <summary>Drop plain toasts (shown or waiting) that contain the text, e.g. "…중…" once the job is done.</summary>
        public void ClearToast(string contains)
        {
            foreach (var t in toasts)
                if (t.Key == null && t.T.text.Contains(contains)) t.Life = Mathf.Min(t.Life, 0.12f);
            toastQueue.RemoveAll(q => q.Key == null && q.Msg.Contains(contains));
        }

        void FitToast(ToastItem it)
        {
            float w = Mathf.Clamp(it.T.preferredWidth + 52f, 170f, 540f);
            it.T.rectTransform.sizeDelta = new Vector2(w - 34f, 40f);
            float h = Mathf.Max(46f, it.T.preferredHeight + 16f);
            it.T.rectTransform.sizeDelta = new Vector2(w - 34f, h - 6f);
            ((RectTransform)it.Bg.transform).sizeDelta = new Vector2(w, h);
            it.H = h;
        }

        void DrainToasts()
        {
            while (toastQueue.Count > 0 && toasts.Count < MaxToasts)
            {
                var q = toastQueue[0];
                toastQueue.RemoveAt(0);
                var r = Rect("Toast", toastRoot, new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, new Vector2(300, 46));
                var bg = Img(r, q.Warn ? new Color(0.42f, 0.18f, 0.14f, 0.9f) : PanelCol);
                Color sc = q.Key != null ? ResInfo.Color(q.Res) : q.Warn ? Warn : Accent;
                var stripe = Img(Rect("Stripe", r, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(9, 0), new Vector2(5, 28)), sc);
                var tx = Label(r, q.Msg, 23, q.Warn ? new Color(1f, 0.88f, 0.78f) : CreamText, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(480, 40), TextAnchor.MiddleLeft, true);
                var it = new ToastItem { T = tx, Bg = bg, Stripe = stripe, Life = q.Warn ? 3.0f : q.Key != null ? 2.2f : 2.6f, Key = q.Key, Count = q.Count, Res = q.Res, Dest = q.Dest };
                FitToast(it);
                toasts.Insert(0, it);
                if (!q.Warn && q.Key == null) AudioFX.I?.Toast();
            }
            // something is waiting: let the visible ones leave sooner (still readable for ~1.5 s)
            if (toastQueue.Count > 0)
                foreach (var t in toasts) t.Life = Mathf.Min(t.Life, 1.5f);
        }


        public void SetObjective(string text, string sub)
        {
            objText.text = text;
            objSub.text = sub;
        }

        public void SetRestore(float f, string zone = "") => restoreText.text = zone + "복원도 " + Mathf.RoundToInt(f * 100f) + "%";

        public void Tick(Game g, float dt)
        {
            TickFlyNums(Time.unscaledDeltaTime);
            // toasts: fade out, then stack the survivors under each other (newest on top)
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                var t = toasts[i];
                t.Life -= Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(t.Life / 0.5f);
                t.T.color = new Color(t.T.color.r, t.T.color.g, t.T.color.b, a);
                t.Stripe.color = new Color(t.Stripe.color.r, t.Stripe.color.g, t.Stripe.color.b, a);
                var bc = t.Bg.color;
                t.Bg.color = new Color(bc.r, bc.g, bc.b, Mathf.Min(0.9f, a * 0.9f));
                if (t.Life <= 0f)
                {
                    Destroy(t.Bg.gameObject);
                    toasts.RemoveAt(i);
                }
            }
            float ty = 0f;
            for (int i = 0; i < toasts.Count; i++)
            {
                var rt = (RectTransform)toasts[i].Bg.transform;
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(0, -ty), 0.25f);
                ty += toasts[i].H + 8f;
            }
            DrainToasts();
            if (!hudRoot.activeSelf) return;

            // control footer: first 45 s of play, then only on F1 / when asked
            if (g.Mode == Game.State.Play && !g.Paused) playT += dt;
            if (Input.GetKeyDown(KeyCode.F1)) hintT = 8f;
            hintT = Mathf.Max(0f, hintT - dt);

            // status: battery (pulses red when low), dew, usable resources, bag
            float bf = g.Battery.Fraction;
            bool low = bf <= Tuning.LowBattery && !g.Charging, crit = bf <= Tuning.CriticalBattery && !g.Charging;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (crit ? 8f : 4.5f));
            batFill.rectTransform.sizeDelta = new Vector2(bf <= 0.001f ? 0f : Mathf.Max(BarW * bf, 22f), 16);   // never thinner than a readable stub
            batFill.color = bf > 0.5f ? Accent : bf > Tuning.LowBattery ? new Color(1f, 0.85f, 0.4f)
                : crit ? Color.Lerp(new Color(0.86f, 0.18f, 0.16f), new Color(1f, 0.42f, 0.32f), pulse)
                : Color.Lerp(new Color(0.95f, 0.42f, 0.26f), new Color(1f, 0.62f, 0.36f), pulse);
            batBg.color = low ? new Color(0.34f, 0.08f, 0.06f, 0.6f) : new Color(0, 0, 0, 0.35f);
            statBat.color = low ? Color.Lerp(CreamText, new Color(1f, 0.7f, 0.55f), 0.4f + 0.6f * pulse) : CreamText;
            statBat.text = "배터리 " + Mathf.RoundToInt(g.Battery.Charge) + " / " + Mathf.RoundToInt(g.Battery.Capacity)
                + (g.Charging ? "  <color=#9fe8b0>충전 중</color>" : crit ? "  <color=#ff9a80>곧 절전 모드!</color>" : low ? "  <color=#ffb28a>충전이 필요해요</color>" : "");
            statGlow.color = new Color(1f, 0.38f, 0.28f, low ? (crit ? 0.3f + 0.35f * pulse : 0.14f + 0.22f * pulse) : 0f);
            waterFill.rectTransform.sizeDelta = new Vector2(BarW * g.Tank.Fraction, 9);
            statWater.text = "이슬 " + g.Tank.Whole + " / " + g.Tank.Capacity;
            int shown = 0;
            for (int k = 0; k < ResOrder.Length; k++)
            {
                var rk = ResOrder[k];
                int n = g.Available(rk);
                bool vis = k < 2 || n > 0 || (k <= 5 && g.Progress.EnteredZone2);
                resSwatch[k].gameObject.SetActive(vis);
                resText[k].gameObject.SetActive(vis);
                if (!vis) { resLast[k] = n; continue; }
                if (resLast[k] >= 0 && n > resLast[k]) resPop[k] = 0.6f;
                resLast[k] = n;
                resPop[k] = Mathf.Max(0f, resPop[k] - dt);
                float pp = resPop[k] / 0.6f;
                int row = shown / 3, col = shown % 3;
                shown++;
                float cx = 18f + col * 138f, cy = -(100f + row * 27f);
                ((RectTransform)resSwatch[k].transform).anchoredPosition = new Vector2(cx, cy - 6f);
                var tr = resText[k].rectTransform;
                tr.anchoredPosition = new Vector2(cx + 20f, cy + 1f);
                tr.localScale = Vector3.one * (1f + 0.18f * pp);
                resText[k].text = ResInfo.Short(rk) + " " + n;
                resText[k].color = Color.Lerp(n == 0 ? new Color(0.7f, 0.69f, 0.64f, 0.8f) : CreamText, Accent, pp);
            }
            int resRows = Mathf.Max(1, (shown + 2) / 3);
            float bagY = 100f + resRows * 27f + 4f;
            statBag.rectTransform.anchoredPosition = new Vector2(18, -bagY);
            float panelH = bagY + 26f + 10f;
            statRect.sizeDelta = new Vector2(440, panelH);
            statGlow.rectTransform.sizeDelta = new Vector2(452, panelH + 12f);
            statBag.text = "배낭 " + g.Bag.TotalItems + " / " + g.Bag.Capacity + (g.Cart != null ? "    카트 " + g.Cart.Cargo.TotalItems + " / " + g.Cart.Cargo.Capacity : "")
                + (g.Boat != null ? "    보트 " + g.Boat.Cargo.TotalItems + " / " + g.Boat.Cargo.Capacity : "");

            // tools: 3D icons (rendered once, lazily), active mode raised + framed in its colour
            if (!toolIconsTried)
            {
                toolIconsTried = true;
                for (int i = 0; i < 3; i++)
                {
                    var sp = ItemThumbs.Tool(i + 1);
                    if (sp != null) { toolIcons[i].sprite = sp; toolIcons[i].type = Image.Type.Simple; toolIcons[i].color = Color.white; }
                }
            }
            for (int i = 0; i < 3; i++)
            {
                bool on = g.Tool.Mode == i + 1;
                Color mc = MultiTool.ModeColors[i + 1];
                float k = 1f - Mathf.Pow(0.0001f, Mathf.Min(dt, 0.1f));            // frame-rate independent ease
                var rr0 = toolRoots[i];
                Vector2 ap = rr0.anchoredPosition;
                ap.y = Mathf.Lerp(ap.y, on ? 40f : 28f, k);
                rr0.anchoredPosition = ap;
                float sc = Mathf.Lerp(rr0.localScale.x, on ? 1.08f : 1f, k);
                rr0.localScale = new Vector3(sc, sc, 1f);
                toolSlots[i].color = on ? Color.Lerp(PanelCol, new Color(mc.r * 0.5f, mc.g * 0.5f, mc.b * 0.5f, 0.97f), 0.85f) : PanelCol;
                toolFrames[i].color = new Color(mc.r, mc.g, mc.b, on ? 0.95f : 0f);
                if (toolIcons[i].sprite != null && toolIcons[i].sprite != round) toolIcons[i].color = on ? Color.white : new Color(0.72f, 0.72f, 0.72f, 0.92f);
                toolBadges[i].color = on ? new Color(mc.r, mc.g, mc.b, 1f) : new Color(0.1f, 0.13f, 0.12f, 0.92f);
                toolNums[i].color = on ? new Color(0.12f, 0.14f, 0.12f) : CreamText;
                toolTexts[i].color = on ? Color.white : Muted;
            }

            // crosshair / aim
            var aimed = g.Riding ? null : g.Tool.Aimed;
            if (aimed != null)
            {
                aimLabel.text = aimed.Label;
                string hint = aimed.ModeHint;
                if (aimed.AcceptsMode(g.Tool.Mode) || aimed.PreferredMode == 0) hint = aimed.PreferredMode == 0 ? "" : playT < 180f ? "좌클릭 길게: " + hint : "";
                else if (aimed.PreferredMode > 0) hint = "<color=#ffcf8a>" + aimed.ModeHint + "</color>";
                aimHint.text = hint;
                crossRing.fillAmount = Mathf.Clamp01(aimed.Progress);
                crossRing.color = MultiTool.ModeColors[Mathf.Clamp(g.Tool.Mode, 1, 3)];
                crossDot.color = new Color(1f, 0.9f, 0.6f, 1f);
            }
            else
            {
                aimLabel.text = "";
                aimHint.text = "";
                crossRing.fillAmount = 0f;
                crossDot.color = new Color(1, 1, 1, 0.7f);
            }
            crossDot.enabled = !g.Riding;

            // interact prompt
            var it = g.InteractTarget;
            string p = g.PlacementPrompt;
            if (p == null && it != null) p = it.InteractPrompt;
            if (p == null && it == null && StoryLore.I != null) p = StoryLore.I.Prompt;
            prompt.text = p ?? "";

            UpdateMarkers(g);
        }

        void UpdateMarkers(Game g)
        {
            var cam = g.Cam.GetComponent<Camera>();
            int used = 0;
            Vector2 canvasSize = root.rect.size;
            foreach (var t in Target.All)
            {
                if (t == null) continue;
                string badge = t.Badge;
                if (badge == null) continue;
                Vector3 wp = t.AimPoint + Vector3.up * 1.6f;
                float d = Vector3.Distance(cam.transform.position, wp);
                if (d > 28f) continue;
                Vector3 sp = cam.WorldToViewportPoint(wp);
                if (sp.z < 0.5f || sp.x < 0 || sp.x > 1 || sp.y < 0 || sp.y > 1) continue;
                if (used >= markers.Count) markers.Add(MakeMarker(false));
                var m = markers[used++];
                m.R.gameObject.SetActive(true);
                m.T.text = badge;
                float bw = Mathf.Max(140, badge.Length * 17 + 44);
                m.R.sizeDelta = new Vector2(bw, 40);
                m.T.rectTransform.sizeDelta = new Vector2(bw - 10, 36);
                m.T.horizontalOverflow = HorizontalWrapMode.Overflow;
                float bx = Mathf.Clamp(sp.x * canvasSize.x, bw * 0.5f + 12f, canvasSize.x - bw * 0.5f - 12f);
                m.R.anchoredPosition = new Vector2(bx, sp.y * canvasSize.y);
            }
            for (int i = used; i < markers.Count; i++) markers[i].R.gameObject.SetActive(false);

            // objective waypoint
            Vector3? wpPos = g.WaypointPos;
            if (wpPos.HasValue && !g.Riding || wpPos.HasValue && g.Riding)
            {
                Vector3 w = wpPos.Value;
                Vector3 sp = cam.WorldToViewportPoint(w);
                float dist = Vector3.Distance(g.Robot.transform.position, w);
                bool show = dist > 6f;
                if (sp.z < 0f) { sp.x = 1f - sp.x; sp.y = 0.05f; }
                sp.x = Mathf.Clamp(sp.x, 0.05f, 0.95f);
                sp.y = Mathf.Clamp(sp.y, 0.08f, 0.9f);
                waypoint.R.gameObject.SetActive(show);
                waypoint.R.anchoredPosition = new Vector2(sp.x * canvasSize.x, sp.y * canvasSize.y);
                waypoint.T.text = g.WaypointName + "  " + Mathf.RoundToInt(dist) + "m";
            }
            else waypoint.R.gameObject.SetActive(false);
        }
    }

    public class Blink : MonoBehaviour
    {
        Text t;
        void Update()
        {
            if (t == null) t = GetComponent<Text>();
            var c = t.color;
            c.a = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f);
            t.color = c;
        }
    }
}
