using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>One examinable story object: walk up, [E], one line. Its look and line change once its zone is restored.</summary>
    public class StoryItem : MonoBehaviour
    {
        public static readonly List<StoryItem> All = new List<StoryItem>();
        public string Id, Name;
        public int Zone;                 // 0 = the start note, 1..3 = zones
        public string Before, After;     // After = null: the line never changes
        public float Radius = 2.4f;
        public Vector3 MarkOffset = Vector3.up * 1.5f;   // world-space offset of the sparkle from the pivot
        public Vector3 FocusOffset = Vector3.up * 0.6f;  // what close-up shots look at
        public GameObject BeforeGo, AfterGo;
        public System.Action<bool> OnState;
        public bool Restored, Seen, SeenAfter;
        public float Phase;

        public bool Changes => After != null;
        public string Line => Restored && After != null ? After : Before;
        /// <summary>Unread in its current state (sparkle shown).</summary>
        public bool Fresh => Restored && After != null ? !SeenAfter : !Seen;
        public Vector3 MarkPoint => transform.position + MarkOffset;
        public Vector3 Focus => transform.position + FocusOffset;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        public void SetRestored(bool on, bool fx)
        {
            if (Restored == on) return;
            Restored = on;
            if (BeforeGo != null && AfterGo != null) BeforeGo.SetActive(!on);
            if (AfterGo != null)
            {
                AfterGo.SetActive(on);
                if (on && fx) Popper.Pop(AfterGo, 0.1f);
            }
            OnState?.Invoke(on);
            if (on && fx && Changes) Fx.Burst(Focus + Vector3.up * 0.4f, new Color(1f, 0.93f, 0.7f), new Color(0.75f, 0.95f, 0.6f), 9, 1.2f, 0.09f, 0.9f, -0.05f);
        }
    }

    /// <summary>
    /// Story objects (approved story; no Zone 4 content): a note on the start pad, and per zone a handful of things
    /// the gardener left behind. Examine with E (lower priority than any machine prompt), 3–4 finds per zone open a
    /// journal page (J). Restoring a zone changes some objects (a chalk tick, faded boot prints, the photo back up).
    /// </summary>
    public class StoryLore : MonoBehaviour
    {
        public static StoryLore I { get; private set; }
        public StoryBook Book = new StoryBook();
        public StoryUi Ui;
        public StoryItem Near { get; private set; }
        public int Examined { get; private set; }
        readonly bool[] zoneDone = new bool[4];
        float checkT;
        public System.Text.StringBuilder BuildLog = new System.Text.StringBuilder();

        public static StoryLore Create(Game g)
        {
            var go = new GameObject("StoryLore");
            go.transform.SetParent(g.World.transform, false);
            var s = go.AddComponent<StoryLore>();
            I = s;
            StoryItem.All.Clear();
            s.Ui = StoryUi.Create(g.Hud);
            StoryArt.BuildAll(s, g.World);
            return s;
        }

        void OnDestroy() { if (I == this) I = null; }

        public string Prompt => Near == null ? null : Near.Zone == 0 ? "[E] 쪽지 읽기" : "[E] 살펴보기 · " + Near.Name;

        public static bool ZoneRestored(Game g, int zone)
        {
            var p = g.Progress;
            switch (zone)
            {
                case 1: return p.FountainRestored;
                case 2:
                    return p.FuseMid && p.FuseBack && p.ProcessorPlaced && p.SkylightRepaired && p.WorkbenchFixed && p.CraneLowered && p.ShelfMoved && p.ChainOiled;
                case 3: return p.PondPurified;
            }
            return false;
        }

        /// <summary>Called from Game.UpdateInteract. canInteract = no machine prompt, not riding, not placing.</summary>
        public void Tick(Game g, float dt, bool canInteract)
        {
            checkT -= dt;
            if (checkT <= 0f)
            {
                checkT = 0.5f;
                for (int z = 1; z <= 3; z++)
                    if (!zoneDone[z] && ZoneRestored(g, z)) RestoreZone(z, true);
            }
            Near = null;
            if (canInteract && g.Robot != null)
            {
                Vector3 rp = g.Robot.transform.position;
                float best = float.MaxValue;
                foreach (var it in StoryItem.All)
                {
                    if (it == null) continue;
                    Vector3 p = it.transform.position;
                    if (Mathf.Abs(p.y - rp.y) > 4.5f) continue;
                    float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(rp.x, rp.z));
                    if (d > it.Radius) continue;
                    if (d < best) { best = d; Near = it; }
                }
                if (Near != null && InputWrap.Interact) Examine(Near);
            }
        }

        public void RestoreZone(int zone, bool fx)
        {
            if (zoneDone[zone]) return;
            zoneDone[zone] = true;
            foreach (var it in StoryItem.All) if (it != null && it.Zone == zone) it.SetRestored(true, fx);
        }

        public bool ZoneDone(int zone) => zoneDone[zone];

        public void Examine(StoryItem it)
        {
            Examined++;
            if (it.Restored && it.Changes) it.SeenAfter = true; else it.Seen = true;
            if (it.Zone == 0)
            {
                Book.Find(0, it.Id);
                AudioFX.I?.UiOpen();
                Ui.ShowJournal(true, 0);
                return;
            }
            bool first = !Book.HasFound(it.Id);
            bool opened = Book.Find(it.Zone, it.Id);
            string count = $"{StoryText.ZoneName[it.Zone]}  {Book.Found(it.Zone)}/{CountIn(it.Zone)}";
            Ui.ShowLine(it.Name, it.Line, count);
            if (first) AudioFX.I?.Bloom(); else AudioFX.I?.UiClick();
            if (opened)
            {
                AudioFX.I?.Chime();
                Game.I?.Hud.Toast("일지 한 장을 찾았어요 · J로 펼쳐 보기");
            }
        }

        public static int CountIn(int zone) { int n = 0; foreach (var it in StoryItem.All) if (it != null && it.Zone == zone) n++; return n; }

        public StoryItem Get(string id) { foreach (var it in StoryItem.All) if (it != null && it.Id == id) return it; return null; }
    }
}
