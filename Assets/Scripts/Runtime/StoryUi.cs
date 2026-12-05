using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MossBot
{
    /// <summary>
    /// Story UI on the HUD canvas: soft sparkle markers over unread story objects, the one-line examine card
    /// (cream paper, bottom centre) and the journal book (J).
    /// </summary>
    public class StoryUi : MonoBehaviour
    {
        static readonly Color Paper = new Color(0.96f, 0.93f, 0.84f, 0.97f);
        static readonly Color PaperDark = new Color(0.88f, 0.83f, 0.71f, 1f);
        static readonly Color Ink = new Color(0.26f, 0.2f, 0.15f);
        static readonly Color InkSoft = new Color(0.47f, 0.4f, 0.32f);
        static readonly Color Cover = new Color(0.33f, 0.24f, 0.17f, 0.98f);
        static readonly Color Leaf = new Color(0.42f, 0.6f, 0.36f);
        static readonly Color Glow = new Color(1f, 0.93f, 0.68f);
        static Sprite round, star, soft;

        Hud hud;
        RectTransform layer, markRoot;
        RectTransform card; Image cardBg; Text cardName, cardText, cardCount; CanvasGroup cardGroup;
        float cardT;
        GameObject journal;
        Text jTitle, jBody, jFound, jFoot;
        readonly Button[] tabs = new Button[4];
        readonly Text[] tabTxt = new Text[4];
        readonly Image[] tabBg = new Image[4];
        int page;
        class Mark { public RectTransform R; public Image Star, Halo; }
        readonly List<Mark> marks = new List<Mark>();
        public bool JournalOpen => journal != null && journal.activeSelf;
        public int Page => page;
        public string CardText => cardText != null ? cardText.text : "";
        public bool CardVisible => cardT > 0f;

        public static StoryUi Create(Hud h)
        {
            MakeSprites();
            var go = new GameObject("StoryUi", typeof(RectTransform));
            go.transform.SetParent(h.HudLayer, false);
            var s = go.AddComponent<StoryUi>();
            s.hud = h;
            s.layer = (RectTransform)go.transform;
            Stretch(s.layer);
            s.layer.SetSiblingIndex(1);   // above the world markers, under the HUD cards
            s.Build();
            return s;
        }

        // ------------------------------------------------------------------ sprites
        static void MakeSprites()
        {
            if (round != null) return;
            round = Spr(64, (x, y) => RoundA(x, y, 64, 18), 22);
            star = Spr(64, (x, y) =>
            {
                float dx = Mathf.Abs(x - 31.5f) / 31.5f, dy = Mathf.Abs(y - 31.5f) / 31.5f;
                float d = Mathf.Pow(dx, 0.55f) + Mathf.Pow(dy, 0.55f);          // four-point sparkle
                float core = Mathf.Clamp01((1.08f - d) * 6f);
                float disc = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / 0.32f);
                return Mathf.Max(core, disc);
            }, 0);
            soft = Spr(64, (x, y) => { float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f; return Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d); }, 0);
        }

        static float RoundA(int x, int y, int s, float r)
        {
            float px = Mathf.Clamp(x + 0.5f, r, s - r), py = Mathf.Clamp(y + 0.5f, r, s - r);
            return Mathf.Clamp01(r - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(px, py)) + 0.5f);
        }

        static Sprite Spr(int s, System.Func<int, int, float> a, int border)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) t.SetPixel(x, y, new Color(1, 1, 1, a(x, y)));
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // ------------------------------------------------------------------ helpers
        static RectTransform R(string n, Transform p, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(n, typeof(RectTransform));
            go.transform.SetParent(p, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        static Image I(RectTransform r, Color c, Sprite s = null)
        {
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = s ?? round; i.type = (s == null || s == round) ? Image.Type.Sliced : Image.Type.Simple;
            i.color = c; i.raycastTarget = false;
            return i;
        }
        static Text T(RectTransform r, string s, int size, Color c, TextAnchor a, bool bold = false)
        {
            var t = r.gameObject.AddComponent<Text>();
            t.font = bold ? Hud.Bold : Hud.Reg; t.fontSize = size; t.color = c; t.alignment = a; t.text = s;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false; t.supportRichText = true;
            return t;
        }

        // ------------------------------------------------------------------ build
        void Build()
        {
            markRoot = R("StoryMarks", layer, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(markRoot);

            // examine card: above the interact prompt
            card = R("ExamineCard", layer, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 156), new Vector2(820, 96));
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = 0f; cardGroup.blocksRaycasts = false; cardGroup.interactable = false;
            cardBg = I(card, Paper);
            var sh = card.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.3f); sh.effectDistance = new Vector2(3, -4);
            var tape = R("Tape", card, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(120, 22));
            I(tape, new Color(0.86f, 0.8f, 0.6f, 0.85f)).rectTransform.localRotation = Quaternion.Euler(0, 0, -2.5f);
            cardName = T(R("Name", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -12), new Vector2(500, 28)), "", 20, Leaf, TextAnchor.MiddleLeft, true);
            cardCount = T(R("Count", card, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -12), new Vector2(320, 28)), "", 19, InkSoft, TextAnchor.MiddleRight, true);
            cardText = T(R("Line", card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -42), new Vector2(760, 44)), "", 27, Ink, TextAnchor.UpperLeft, true);
            card.gameObject.SetActive(false);

            BuildJournal();
        }

        void BuildJournal()
        {
            var root = hud.UiRoot;
            journal = new GameObject("Journal", typeof(RectTransform));
            journal.transform.SetParent(root, false);
            journal.transform.SetSiblingIndex(Mathf.Max(0, root.childCount - 2));   // under the fade
            var jr = (RectTransform)journal.transform;
            Stretch(jr);
            var dim = I(R("Dim", jr, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero), new Color(0.03f, 0.04f, 0.03f, 0.55f), null);
            dim.sprite = null; dim.type = Image.Type.Simple; Stretch(dim.rectTransform);

            var book = R("Book", jr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1180, 700));
            I(book, Cover);
            var shB = book.gameObject.AddComponent<Shadow>(); shB.effectColor = new Color(0, 0, 0, 0.45f); shB.effectDistance = new Vector2(6, -8);
            var pageL = R("PageL", book, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(330, 664));
            I(pageL, PaperDark);
            var pageR = R("PageR", book, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(806, 664));
            I(pageR, Paper);
            // ruled lines + spine shadow on the right page
            for (int i = 0; i < 11; i++)
                I(R("Rule", pageR, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -168 - i * 44), new Vector2(720, 2)), new Color(0.75f, 0.68f, 0.55f, 0.35f), null).type = Image.Type.Simple;
            I(R("Spine", pageR, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(26, 664)), new Color(0.5f, 0.4f, 0.3f, 0.18f), null).type = Image.Type.Simple;

            T(R("Head", pageL, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -26), new Vector2(290, 50)), "정원 일지", 36, Ink, TextAnchor.MiddleCenter, true);
            T(R("Sub", pageL, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -78), new Vector2(290, 30)), "흩어진 장을 모아요", 19, InkSoft, TextAnchor.MiddleCenter);
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                var tr = R("Tab" + i, pageL, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -128 - i * 86), new Vector2(292, 72));
                tabBg[i] = I(tr, new Color(1, 1, 1, 0.25f));
                tabBg[i].raycastTarget = true;
                tabs[i] = tr.gameObject.AddComponent<Button>();
                tabs[i].targetGraphic = tabBg[i];
                tabs[i].onClick.AddListener(() => { AudioFX.I?.UiClick(); ShowPage(k); });
                tabTxt[i] = T(R("T", tr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(270, 66)), "", 22, Ink, TextAnchor.MiddleLeft, true);
            }
            jTitle = T(R("Title", pageR, new Vector2(0, 1), new Vector2(0, 1), new Vector2(64, -48), new Vector2(700, 56)), "", 34, Ink, TextAnchor.MiddleLeft, true);
            jBody = T(R("Body", pageR, new Vector2(0, 1), new Vector2(0, 1), new Vector2(64, -128), new Vector2(700, 400)), "", 29, Ink, TextAnchor.UpperLeft);
            jBody.lineSpacing = 1.42f;
            jFound = T(R("Found", pageR, new Vector2(0, 0), new Vector2(0, 0), new Vector2(64, 74), new Vector2(700, 64)), "", 21, InkSoft, TextAnchor.LowerLeft, true);
            jFoot = T(R("Foot", pageR, new Vector2(0, 0), new Vector2(0, 0), new Vector2(64, 26), new Vector2(700, 34)), "J · Esc 닫기     A · D  /  ← → 넘기기", 19, InkSoft, TextAnchor.MiddleLeft);
            var close = R("Close", book, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-30, -30), new Vector2(52, 52));
            var ci = I(close, new Color(0.62f, 0.38f, 0.28f, 0.95f)); ci.raycastTarget = true;
            var cb = close.gameObject.AddComponent<Button>(); cb.targetGraphic = ci;
            cb.onClick.AddListener(() => ShowJournal(false));
            T(R("X", close, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52, 52)), "✕", 26, new Color(1f, 0.96f, 0.9f), TextAnchor.MiddleCenter, true);
            journal.SetActive(false);
        }

        // ------------------------------------------------------------------ examine card
        public void ShowLine(string name, string line, string count)
        {
            card.gameObject.SetActive(true);
            cardName.text = name;
            cardText.text = line;
            cardCount.text = count ?? "";
            float w = Mathf.Clamp(cardText.preferredWidth + 70f, 520f, 1180f);
            cardText.rectTransform.sizeDelta = new Vector2(w - 60f, 44f);
            float h = Mathf.Max(96f, cardText.preferredHeight + 62f);
            card.sizeDelta = new Vector2(w, h);
            cardT = 4.2f + line.Length * 0.06f;
        }

        public void HideLine() { cardT = 0f; if (card != null) { cardGroup.alpha = 0f; card.gameObject.SetActive(false); } }

        // ------------------------------------------------------------------ journal
        public void ShowJournal(bool on, int atPage = -1)
        {
            if (on == JournalOpen && atPage < 0) return;
            journal.SetActive(on);
            if (on)
            {
                HideLine();
                ShowPage(atPage >= 0 ? atPage : page);
                AudioFX.I?.UiOpen();
            }
            else AudioFX.I?.UiClose();
            Game.I?.UpdateCursor();
        }

        public void ShowPage(int p)
        {
            var lore = StoryLore.I; if (lore == null) return;
            var b = lore.Book;
            page = Mathf.Clamp(p, 0, 3);
            for (int i = 0; i < 4; i++)
            {
                bool open = b.PageOpen(i);
                string label = i == 0 ? "쪽지" : StoryText.ZoneName[i];
                string state = i == 0 ? (open ? "" : "  ·  ???") : open ? "" : $"  ·  {b.Found(i)}/{StoryBook.NeedFor(i)}";
                tabTxt[i].text = (open ? "<color=#4f7a45>●</color>  " : "<color=#a89a82>○</color>  ") + label + "<size=18><color=#8a7b66>" + state + "</color></size>";
                tabBg[i].color = i == page ? new Color(0.96f, 0.93f, 0.84f, 1f) : new Color(1f, 1f, 1f, 0.22f);
            }
            bool pageOpen = b.PageOpen(page);
            jTitle.text = StoryText.PageTitle[page];
            if (pageOpen) { jBody.text = StoryText.Page[page]; jBody.color = Ink; jBody.fontStyle = FontStyle.Normal; }
            else if (page == 0) { jBody.text = "시작 패드 옆에 접힌 쪽지가 있었어요."; jBody.color = InkSoft; }
            else
            {
                jBody.text = $"아직 찾지 못한 장이에요.\n{StoryText.ZoneName[page]}에서 눈에 띄는 물건을 살펴보세요.  ({b.Found(page)}/{StoryBook.NeedFor(page)})";
                jBody.color = InkSoft;
            }
            jFound.text = page == 0 ? "" : FoundLine(page);
        }

        static string FoundLine(int zone)
        {
            var sb = new System.Text.StringBuilder("살펴본 물건  ");
            int n = 0;
            foreach (var it in StoryItem.All)
            {
                if (it == null || it.Zone != zone) continue;
                if (n++ > 0) sb.Append("  ·  ");
                sb.Append(StoryLore.I.Book.HasFound(it.Id) ? it.Name : "???");
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ per frame
        public void Tick(Game g, float dt)
        {
            if (cardT > 0f)
            {
                cardT -= dt;
                cardGroup.alpha = Mathf.Clamp01(Mathf.Min(cardT / 0.4f, 1f));
                if (cardT <= 0f) card.gameObject.SetActive(false);
            }
            if (JournalOpen)
            {
                if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) { AudioFX.I?.UiClick(); ShowPage((page + 1) % 4); }
                if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) { AudioFX.I?.UiClick(); ShowPage((page + 3) % 4); }
            }
            UpdateMarks(g);
        }

        void UpdateMarks(Game g)
        {
            int used = 0;
            var lore = StoryLore.I;
            var cam = g.Camera;
            bool show = lore != null && cam != null && g.Mode != Game.State.Title && !JournalOpen;
            if (show)
            {
                Vector3 rp = g.Robot.transform.position;
                Camera uic = hud.UiCamera;
                foreach (var it in StoryItem.All)
                {
                    if (it == null || !it.Fresh) continue;
                    Vector3 wp = it.MarkPoint;
                    float d = Vector3.Distance(rp, wp);
                    if (d > 13f || Mathf.Abs(rp.y - wp.y) > 6f) continue;
                    Vector3 sp = cam.WorldToScreenPoint(wp);
                    if (sp.z < 0.3f) continue;
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(markRoot, sp, uic, out Vector2 lp)) continue;
                    if (used >= marks.Count) marks.Add(MakeMark());
                    var m = marks[used++];
                    m.R.gameObject.SetActive(true);
                    m.R.anchoredPosition = lp;
                    bool near = lore.Near == it;
                    float a = Mathf.Clamp01((13f - d) / 4f);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.1f + it.Phase);
                    float s = (near ? 1.25f : 0.85f) * Mathf.Lerp(0.9f, 1.08f, pulse);
                    m.R.localScale = Vector3.one * s;
                    m.R.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 1.3f + it.Phase) * 8f);
                    m.Star.color = new Color(Glow.r, Glow.g, Glow.b, a * (near ? 1f : 0.82f));
                    m.Halo.color = new Color(1f, 0.85f, 0.5f, a * (near ? 0.55f : 0.28f) * (0.7f + 0.3f * pulse));
                }
            }
            for (int i = used; i < marks.Count; i++) marks[i].R.gameObject.SetActive(false);
            MarksShown = used;
        }

        public int MarksShown { get; private set; }

        Mark MakeMark()
        {
            var r = R("Mark", markRoot, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            var halo = I(R("Halo", r, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74, 74)), Color.clear, soft);
            var st = I(R("Star", r, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34)), Glow, star);
            return new Mark { R = r, Star = st, Halo = halo };
        }
    }
}
