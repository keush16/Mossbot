using System.Collections.Generic;

namespace MossBot
{
    /// <summary>
    /// Story objects and the gardener's journal (no names except 꼬마; the gardener is never named).
    /// Zone 0 = the note on the start pad (journal page 0). Zones 1..3 each have objects; finding
    /// NeedFor(zone) of them unlocks that zone's journal page. Zone 4 content is not here on purpose.
    /// </summary>
    public class StoryBook
    {
        public const int Zones = 3;
        static readonly int[] need = { 3, 4, 3 };
        public static int NeedFor(int zone) => zone >= 1 && zone <= Zones ? need[zone - 1] : 0;

        public bool StartRead;
        readonly HashSet<string> found = new HashSet<string>();
        readonly int[] count = new int[Zones + 1];
        readonly bool[] page = new bool[Zones + 1];

        public int Found(int zone) => zone >= 0 && zone <= Zones ? count[zone] : 0;
        public bool HasFound(string id) => found.Contains(id);
        public bool PageOpen(int zone) => zone == 0 ? StartRead : zone >= 1 && zone <= Zones && page[zone];
        public int PagesOpen { get { int n = StartRead ? 1 : 0; for (int z = 1; z <= Zones; z++) if (page[z]) n++; return n; } }

        /// <summary>Marks an object found. Returns true when this find opened the zone's journal page.</summary>
        public bool Find(int zone, string id)
        {
            if (zone == 0) { bool first = !StartRead; StartRead = true; found.Add(id); return first; }
            if (zone < 1 || zone > Zones || !found.Add(id)) return false;
            count[zone]++;
            if (!page[zone] && count[zone] >= NeedFor(zone)) { page[zone] = true; return true; }
            return false;
        }
    }

    /// <summary>Journal page texts. Page 0 is the note left on the solar pad (exact approved wording).</summary>
    public static class StoryText
    {
        public const string StartNote = "나무가 아파. 고칠 방법 찾아서 금방 올게. 꼬마야, 그동안 애들 물 좀 부탁해.";

        public static readonly string[] PageTitle = { "쪽지", "일지 · 화분 마당", "일지 · 공구 창고", "일지 · 물뿌리개 연못" };
        public static readonly string[] ZoneName = { "시작 패드", "화분 마당", "공구 창고", "물뿌리개 연못" };

        public static readonly string[] Page =
        {
            StartNote,
            // Z1
            "잎 끝이 누렇게 말린다. 물도 흙도 볕도 그대로인데.\n" +
            "꼬마가 화분 사이를 도는 소리가 들리면 그래도 마음이 놓인다.\n" +
            "높은 선반 쪽은 사다리부터 고쳐야 올라가 보겠다.",
            // Z2
            "꼬마가 멈췄다. 팔 한쪽이 빠지고 눈의 불빛이 꺼졌다.\n" +
            "나무 잎도 그 무렵부터 더 빨리 떨어진다. 우연이겠지.\n" +
            "예전에 적어 둔 답이 어딘가 있었는데. 위쪽 선반이었던 것 같다.",
            // Z3
            "연못 물이 탁해졌다. 펌프도 힘이 없다.\n" +
            "사다리가 부러졌다. 선반까지 반도 못 올라갔는데.\n" +
            "밖에서라도 찾아봐야겠다. 꼬마가 깨면 놀라지 않게 쪽지를 남겨 두자.",
        };
    }
}
