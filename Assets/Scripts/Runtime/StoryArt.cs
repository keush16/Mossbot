using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MossBot
{
    /// <summary>
    /// Story object meshes and their places (cozy low-poly, the gardener's things at human scale: 1 m ≈ 8.7 units,
    /// the robot is ~1.3 units tall). Nothing here blocks a route: small things have no collider, the few big
    /// ones (chalkboard, coat stand, fishing chair) sit against walls / off the paths.
    /// </summary>
    public static class StoryArt
    {
        // palette
        static readonly Color Paper = new Color(0.95f, 0.92f, 0.83f);
        static readonly Color PaperY = new Color(0.97f, 0.9f, 0.62f);
        static readonly Color PaperW = new Color(0.97f, 0.96f, 0.92f);
        static readonly Color InkC = new Color(0.22f, 0.18f, 0.14f);
        static readonly Color Pencil = new Color(0.33f, 0.33f, 0.36f);
        static readonly Color Chalk = new Color(0.92f, 0.92f, 0.86f);
        static readonly Color ChalkY = new Color(0.98f, 0.9f, 0.55f);
        static readonly Color Slate = new Color(0.17f, 0.23f, 0.21f);
        static readonly Color PaintWood = new Color(0.72f, 0.54f, 0.36f);
        static readonly Color DarkWood = new Color(0.38f, 0.26f, 0.17f);
        static readonly Color Cork = new Color(0.74f, 0.57f, 0.38f);
        static readonly Color Card = new Color(0.72f, 0.56f, 0.38f);
        static readonly Color GloveC = new Color(0.84f, 0.76f, 0.6f);
        static readonly Color GloveCuff = new Color(0.36f, 0.55f, 0.4f);
        static readonly Color Mud = new Color(0.43f, 0.33f, 0.23f);
        static readonly Color Z2FloorC = new Color(0.6f, 0.57f, 0.52f);
        static readonly Color Canvas = new Color(0.32f, 0.47f, 0.37f);
        static readonly Color Alu = new Color(0.7f, 0.72f, 0.72f);
        static readonly Color LadderWood = new Color(0.64f, 0.52f, 0.37f);
        static readonly Color Enamel = new Color(0.72f, 0.27f, 0.2f);

        static StoryLore lore;
        static Transform root;

        public static void BuildAll(StoryLore l, World w)
        {
            lore = l;
            root = l.transform;
            Physics.SyncTransforms();
            var log = l.BuildLog;
            log.Length = 0;

            // ---------------- the start pad (zone 0)
            StartNote(new Vector3(-1.95f, 0f, 0.55f), 200f);

            // ---------------- Zone 1 화분 마당
            Chalkboard(new Vector3(-4.8f, 0f, 7.7f), 168f);   // shelf front, west of the printer (printer prompt range stays clear)
            Gloves(World.FountainPos + new Vector3(-4.4f, 0f, -1.35f), 253f);
            WaterList(new Vector3(10.6f, 0f, -4.8f), 290f);
            Teacup(World.FountainPos + new Vector3(1.3f, 0f, -4.45f), 164f);   // on the south rim, near the gloves

            // ---------------- Zone 2 공구 창고 (floor y = Z2Floor)
            CoatStand(w.Z2(73.6f, 63.2f), 73.6f + 90f);
            BootPrints(w);
            KkomaPad(w.Z2(78.8f, 42.9f), 78.8f);
            SpareArm(w.Z2(81.4f, 41.6f), 81.4f + 20f);
            ChartBoard(w.Z2(75.4f, 40.75f), 75.4f);
            NotesBoard(w.Z2(84.0f, 40.75f), 84.0f);

            // ---------------- Zone 3 물뿌리개 연못
            FishingChair(w);
            Ladder(w);
            PhotoFrame(w);
            Thermos(w);

            foreach (var it in StoryItem.All)
            {
                Vector3 p = it.transform.position;
                var hits = Physics.OverlapSphere(p + Vector3.up * 0.6f, 0.9f, ~((1 << 10) | (1 << 2) | (1 << 8) | (1 << 9)), QueryTriggerInteraction.Ignore);
                var names = new System.Text.StringBuilder();
                foreach (var h in hits) if (!h.transform.IsChildOf(it.transform)) names.Append(h.name).Append(' ');
                float tg = 99f; string tn = "";
                foreach (var t in Target.All) { if (t == null) continue; float d = Vector3.Distance(t.transform.position, p); if (d < tg) { tg = d; tn = t.name; } }
                log.AppendLine($"story {it.Id} z{it.Zone} at ({p.x:F1},{p.y:F2},{p.z:F1}) bearing {World.Bearing(p.x, p.z):F1} r {World.TreeDist(p.x, p.z):F1}  overlaps: {(names.Length > 0 ? names.ToString() : "none")}  nearest target {tn} {tg:F1}");
            }
            Debug.Log("[MossBot] story objects: " + StoryItem.All.Count + "\n" + log);
        }

        // ================================================================== helpers
        static float FloorY(float x, float z, float fromY, float fallback)
        {
            var hits = Physics.RaycastAll(new Vector3(x, fromY, z), Vector3.down, 12f, 1 << 10, QueryTriggerInteraction.Ignore);
            float best = -999f;
            foreach (var h in hits) if (h.point.y > best) best = h.point.y;
            return best > -900f ? best : fallback;
        }

        static Vector3 OnFloor(Vector3 p, float lift = 0f)
        {
            float fb = World.InZ3Sector(p.x, p.z) ? World.Z3H(p.x, p.z) : p.y > 5f ? World.Z2Floor : (Game.I != null && Game.I.World != null ? Game.I.World.Ground.Height(p.x, p.z) : 0f);
            float from = p.y > 5f ? World.Z2Floor + 3f : 6f;
            p.y = FloorY(p.x, p.z, from, fb) + lift;
            return p;
        }

        static StoryItem Item(string id, int zone, string name, Vector3 pos, float yaw, string before, string after, float radius, float markH)
        {
            var go = new GameObject("Story_" + id);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            // Layouts are authored with +x = the viewer's right while facing the +z front, so the root is
            // mirrored in x (meshes render fine mirrored; Label3D un-mirrors its text).
            go.transform.localScale = new Vector3(-1f, 1f, 1f);
            var it = go.AddComponent<StoryItem>();
            it.Id = id; it.Zone = zone; it.Name = name; it.Before = before; it.After = after;
            it.Radius = radius;
            it.MarkOffset = Vector3.up * markH;
            it.FocusOffset = Vector3.up * Mathf.Max(0.3f, markH * 0.5f);
            it.Phase = (id.GetHashCode() & 255) / 40f;
            return it;
        }

        static GameObject Part(string n, MeshBuilder mb, Transform parent, Material mat = null, bool shadows = true)
            => Props.Spawn(n, mb, parent, Vector3.zero, Quaternion.identity, mat ?? MatLib.VLit, false, shadows);

        static Color J(Color c, Rng r, float a = 0.05f) => Pal.Jit(c, a, r.F());

        /// <summary>Flat quad facing +z in the frame m (x0..x1, y0..y1 at depth z).</summary>
        static void Flat(MeshBuilder mb, Matrix4x4 m, float x0, float y0, float x1, float y1, float z, Color c, float em = 0f)
        {
            Vector3 a = m.MultiplyPoint3x4(new Vector3(x0, y0, z)), b = m.MultiplyPoint3x4(new Vector3(x1, y0, z));
            Vector3 cc = m.MultiplyPoint3x4(new Vector3(x1, y1, z)), d = m.MultiplyPoint3x4(new Vector3(x0, y1, z));
            mb.Quad(a, b, cc, d, MeshBuilder.Col(c, em), m.MultiplyPoint3x4(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z - 1f)));
        }

        static void Disc(MeshBuilder mb, Matrix4x4 m, float cx, float cy, float rx, float ry, float z, Color c, int seg = 12, float em = 0f)
        {
            Vector3 ctr = m.MultiplyPoint3x4(new Vector3(cx, cy, z)), ins = m.MultiplyPoint3x4(new Vector3(cx, cy, z - 1f));
            var col = MeshBuilder.Col(c, em);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                mb.Tri(ctr, m.MultiplyPoint3x4(new Vector3(cx + Mathf.Cos(a0) * rx, cy + Mathf.Sin(a0) * ry, z)), m.MultiplyPoint3x4(new Vector3(cx + Mathf.Cos(a1) * rx, cy + Mathf.Sin(a1) * ry, z)), col, ins);
            }
        }

        /// <summary>A line drawn on a surface (chalk, pencil): thin flat bar from a to b in the frame m.</summary>
        static void Stroke(MeshBuilder mb, Matrix4x4 m, Vector2 a, Vector2 b, float w, float z, Color c, float em = 0f)
        {
            Vector2 d = (b - a).normalized, n = new Vector2(-d.y, d.x) * (w * 0.5f);
            Vector3 p0 = m.MultiplyPoint3x4(new Vector3(a.x - n.x, a.y - n.y, z)), p1 = m.MultiplyPoint3x4(new Vector3(b.x - n.x, b.y - n.y, z));
            Vector3 p2 = m.MultiplyPoint3x4(new Vector3(b.x + n.x, b.y + n.y, z)), p3 = m.MultiplyPoint3x4(new Vector3(a.x + n.x, a.y + n.y, z));
            mb.Quad(p0, p1, p2, p3, MeshBuilder.Col(c, em), m.MultiplyPoint3x4(new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, z - 1f)));
        }

        static void Check(MeshBuilder mb, Matrix4x4 m, float x, float y, float s, float z, Color c, float w = 0.05f, float em = 0f)
        {
            Stroke(mb, m, new Vector2(x - s * 0.5f, y), new Vector2(x - s * 0.12f, y - s * 0.42f), w, z, c, em);
            Stroke(mb, m, new Vector2(x - s * 0.14f, y - s * 0.44f), new Vector2(x + s * 0.55f, y + s * 0.5f), w, z, c, em);
        }

        static void Rod(MeshBuilder mb, Vector3 a, Vector3 b, float r, Color c, int sides = 6) => Z1Art.Rod(mb, a, b, r, r, sides, c);

        /// <summary>World-space text on an object. localRot = rotation of the surface whose front is local +z.</summary>
        static Text Label3D(Transform parent, Vector3 localPos, Quaternion localRot, string s, float charH, Color col, float width, TextAnchor a = TextAnchor.UpperLeft, bool bold = false, float lineSpacing = 1f)
        {
            const int fs = 64;
            float sc = charH / fs;
            var go = new GameObject("Text3D", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.localPosition = localPos;
            rt.localRotation = localRot * Quaternion.Euler(0, 180f, 0);   // canvas front = -forward; our surface front = +z
            rt.localScale = new Vector3(parent.lossyScale.x < 0f ? -sc : sc, sc, sc);
            rt.sizeDelta = new Vector2(width / sc, charH * 6f / sc);
            rt.pivot = new Vector2(a == TextAnchor.UpperCenter || a == TextAnchor.MiddleCenter ? 0.5f : 0f, 1f);
            var cv = go.AddComponent<Canvas>();
            cv.renderMode = RenderMode.WorldSpace;
            var tgo = new GameObject("T", typeof(RectTransform));
            tgo.transform.SetParent(go.transform, false);
            var tr = (RectTransform)tgo.transform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
            var t = tgo.AddComponent<Text>();
            t.font = bold ? Hud.Bold : Hud.Reg;
            t.fontSize = fs;
            t.color = col;
            t.alignment = a;
            t.text = s;
            t.lineSpacing = lineSpacing;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        // ================================================================== zone 0: the note on the start pad
        static void StartNote(Vector3 at, float yaw)
        {
            var it = Item("note", 0, "쪽지", OnFloor(at), yaw, StoryText.StartNote, null, 2.3f, 1.25f);
            var mb = new MeshBuilder();
            var rng = new Rng(4001);
            // a folded card standing as a little tent, held down by a pebble
            const float w = 1.35f, hgt = 0.62f, foot = 0.34f;
            Vector3 fl = new Vector3(-w * 0.5f, 0.02f, foot), fr = new Vector3(w * 0.5f, 0.02f, foot);
            Vector3 tl = new Vector3(-w * 0.5f, hgt, 0f), tr = new Vector3(w * 0.5f, hgt, 0f);
            Vector3 bl = new Vector3(-w * 0.5f, 0.02f, -foot), br = new Vector3(w * 0.5f, 0.02f, -foot);
            mb.TriDouble(fl, fr, tr, MeshBuilder.Col(Paper)); mb.TriDouble(fl, tr, tl, MeshBuilder.Col(Paper));
            mb.TriDouble(bl, tl, tr, MeshBuilder.Col(Props.Darken(Paper, 0.08f))); mb.TriDouble(bl, tr, br, MeshBuilder.Col(Props.Darken(Paper, 0.08f)));
            Props.Pebble(mb, new Vector3(0.82f, 0.08f, 0.15f), 0.16f, rng, Pal.StoneLight);
            Props.Leaf(mb, new Vector3(-0.85f, 0.03f, 0.45f), Quaternion.Euler(-4, 200f, 0), 0.6f, 0.28f, 0.05f, 4, (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            // a tiny sprout doodle on the front
            float tilt = Mathf.Atan2(foot, hgt - 0.02f) * Mathf.Rad2Deg;
            var face = Matrix4x4.TRS(new Vector3(0, 0.02f, foot), Quaternion.Euler(-tilt, 0, 0), Vector3.one);
            Stroke(mb, face, new Vector2(0.48f, 0.12f), new Vector2(0.48f, 0.36f), 0.025f, 0.006f, Pal.LeafDark);
            Disc(mb, face, 0.42f, 0.38f, 0.06f, 0.035f, 0.006f, Pal.Leaf, 8);
            Disc(mb, face, 0.54f, 0.4f, 0.06f, 0.035f, 0.006f, Pal.Leaf, 8);
            Part("Note", mb, it.transform);
            Label3D(it.transform, new Vector3(-0.55f, 0.02f + (hgt - 0.02f) * 0.78f, foot * 0.22f + 0.008f), Quaternion.Euler(-tilt, 0, 0), "꼬마에게", 0.17f, InkC, 1.0f, TextAnchor.UpperLeft, true);
        }

        // ================================================================== zone 1
        static void Chalkboard(Vector3 at, float yaw)
        {
            var it = Item("chalkboard", 1, "칠판", OnFloor(at), yaw,
                "분필 글씨 세 줄. 맨 아래 줄만 몇 번이나 덧쓴 자국이 있다.",
                "‘꼬마 충전’ 옆에 삐뚤빼뚤한 체크 하나가 늘었다.", 3.2f, 6.2f);
            var wood = new MeshBuilder();
            var slate = new MeshBuilder();
            var rng = new Rng(4101);
            const float W = 6.0f, Hh = 5.9f, lean = 12f;
            var front = Matrix4x4.TRS(new Vector3(0, 0, 0.62f), Quaternion.Euler(-lean, 0, 0), Vector3.one);
            var back = Matrix4x4.TRS(new Vector3(0, 0, -0.62f), Quaternion.Euler(lean, 180f, 0), Vector3.one);
            foreach (var m in new[] { front, back })
            {
                var b = new MeshBuilder();
                Color pw = J(PaintWood, rng);
                foreach (float sx in new[] { -1f, 1f })
                    b.ChamferBox(new Vector3(sx * (W * 0.5f - 0.16f), Hh * 0.5f, 0), new Vector3(0.3f, Hh, 0.24f), 0.06f, Quaternion.identity, pw);
                b.ChamferBox(new Vector3(0, Hh - 0.18f, 0), new Vector3(W, 0.34f, 0.26f), 0.07f, Quaternion.identity, pw);
                b.ChamferBox(new Vector3(0, 1.08f, 0), new Vector3(W - 0.3f, 0.3f, 0.24f), 0.06f, Quaternion.identity, pw);
                b.ChamferBox(new Vector3(0, 0.4f, -0.02f), new Vector3(W - 0.4f, 0.16f, 0.14f), 0.04f, Quaternion.identity, Props.Darken(pw, 0.15f));
                // chalk ledge with a stub of chalk and a felt eraser
                b.ChamferBox(new Vector3(0, 1.3f, 0.22f), new Vector3(W - 0.6f, 0.1f, 0.36f), 0.03f, Quaternion.identity, Props.Darken(pw, 0.08f));
                wood.Add(b, m);
                var s = new MeshBuilder();
                s.Box(new Vector3(0, 3.42f, 0.0f), new Vector3(W - 0.56f, 4.1f, 0.12f), Quaternion.identity, Slate);
                slate.Add(s, m);
            }
            // chalk + eraser on the front ledge
            var bits = new MeshBuilder();
            bits.Cylinder(new Vector3(-1.6f, 1.4f, 0.24f), 0.07f, 0.07f, 0.5f, 6, Quaternion.Euler(0, 0, 90), Chalk);
            bits.Cylinder(new Vector3(-0.9f, 1.4f, 0.26f), 0.07f, 0.07f, 0.28f, 6, Quaternion.Euler(0, 20, 90), ChalkY);
            bits.ChamferBox(new Vector3(1.7f, 1.47f, 0.22f), new Vector3(0.9f, 0.22f, 0.3f), 0.05f, Quaternion.identity, DarkWood, 0f, new Color(0.5f, 0.5f, 0.52f));
            wood.Add(bits, front);
            // chalk dust smudges and a doodle of the droopy tree (lower right)
            Color dust = new Color(0.30f, 0.36f, 0.34f);
            Stroke(slate, front, new Vector2(-2.3f, 1.72f), new Vector2(-0.6f, 1.8f), 0.16f, 0.065f, dust);
            Stroke(slate, front, new Vector2(-1.9f, 1.6f), new Vector2(-0.2f, 1.66f), 0.1f, 0.065f, dust);
            Stroke(slate, front, new Vector2(1.95f, 1.75f), new Vector2(1.95f, 2.55f), 0.06f, 0.07f, Chalk, 0.05f);
            for (int k = 0; k < 3; k++)
            {
                float ang = 200f + k * 40f;
                Vector2 c0 = new Vector2(1.95f, 2.6f);
                Vector2 p = c0 + new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad)) * -0.45f;
                Stroke(slate, front, c0, p, 0.05f, 0.07f, Chalk, 0.05f);
                Stroke(slate, front, p, p + new Vector2(0, -0.25f), 0.05f, 0.07f, Chalk, 0.05f);
            }
            var c = Part("Chalkboard", wood, it.transform);
            Part("Slate", slate, it.transform);
            // chalk text (three lines; the last one written over more than once)
            Quaternion fq = Quaternion.Euler(-lean, 0, 0);
            Vector3 Pt(float x, float y, float z) => front.MultiplyPoint3x4(new Vector3(x, y, z));
            Label3D(it.transform, Pt(-2.45f, 5.0f, 0.075f), fq * Quaternion.Euler(0, 0, 1.5f), "나무 잎 색 이상함", 0.36f, Chalk, 5.2f);
            Label3D(it.transform, Pt(-2.45f, 4.25f, 0.075f), fq * Quaternion.Euler(0, 0, -1f), "꼬마 충전", 0.36f, Chalk, 5.2f);
            Label3D(it.transform, Pt(-2.45f, 3.5f, 0.075f), fq * Quaternion.Euler(0, 0, 0.6f), "높은 선반 — 사다리 고칠 것", 0.34f, Chalk, 5.4f, TextAnchor.UpperLeft, true);
            Label3D(it.transform, Pt(-2.42f, 3.47f, 0.072f), fq * Quaternion.Euler(0, 0, 1.4f), "높은 선반 — 사다리 고칠 것", 0.34f, new Color(0.8f, 0.82f, 0.78f, 0.35f), 5.4f, TextAnchor.UpperLeft, true);
            // after: a wobbly yellow tick next to "꼬마 충전" and a little sprout
            var after = new MeshBuilder();
            Check(after, front, -0.42f, 4.02f, 0.42f, 0.078f, ChalkY, 0.07f, 0.12f);
            Stroke(after, front, new Vector2(0.28f, 3.82f), new Vector2(0.3f, 4.12f), 0.05f, 0.078f, ChalkY, 0.12f);
            Disc(after, front, 0.2f, 4.16f, 0.1f, 0.05f, 0.078f, ChalkY, 8, 0.12f);
            Disc(after, front, 0.4f, 4.18f, 0.1f, 0.05f, 0.078f, ChalkY, 8, 0.12f);
            it.AfterGo = Part("ChalkTick", after, it.transform, null, false);
            it.AfterGo.SetActive(false);
            var bc = c.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 2.9f, 0); bc.size = new Vector3(W, 5.8f, 2.2f);
        }

        static void Glove(MeshBuilder mb, Matrix4x4 m, Rng rng, bool left)
        {
            var g = new MeshBuilder();
            float s = left ? -1f : 1f;
            g.ChamferBox(new Vector3(0, 0.12f, 0), new Vector3(0.95f, 0.24f, 1.0f), 0.1f, Quaternion.identity, J(GloveC, rng));
            g.ChamferBox(new Vector3(0, 0.14f, -0.78f), new Vector3(1.02f, 0.3f, 0.62f), 0.1f, Quaternion.Euler(4, 0, 0), GloveCuff);
            for (int f = 0; f < 4; f++)
            {
                float x = (-0.33f + f * 0.22f) * s;
                float len = f == 0 || f == 3 ? 0.45f : 0.56f;
                Quaternion q = Quaternion.Euler(-6f - rng.R(0, 10), (f - 1.5f) * 6f * s, 0);
                g.ChamferBox(new Vector3(x, 0.1f, 0.5f + len * 0.5f), new Vector3(0.19f, 0.17f, len), 0.07f, q, J(GloveC, rng));
                g.ChamferBox(new Vector3(x, 0.11f, 0.5f + len - 0.08f), new Vector3(0.2f, 0.18f, 0.18f), 0.07f, q, Mud);
            }
            g.ChamferBox(new Vector3(0.55f * s, 0.1f, 0.12f), new Vector3(0.2f, 0.17f, 0.48f), 0.07f, Quaternion.Euler(0, 42f * s, 0), J(GloveC, rng));
            g.ChamferBox(new Vector3(-0.1f * s, 0.25f, 0.1f), new Vector3(0.4f, 0.02f, 0.35f), 0.01f, Quaternion.Euler(0, 20, 0), Props.Darken(Mud, 0.05f));
            mb.Add(g, m);
        }

        static void Gloves(Vector3 at, float yaw)
        {
            // on the fountain rim (top at +0.9 over the flat ground)
            Vector3 p = at; p.y = (Game.I != null ? Game.I.World.Ground.Height(World.FountainPos.x, World.FountainPos.z) : 0f) + 0.9f;
            var it = Item("gloves", 1, "정원 장갑", p, yaw,
                "흙이 말라붙은 장갑 한 켤레. 손가락 끝이 다 닳았다.",
                "장갑 옆 돌 틈으로 새싹이 올라왔다. 분수 물방울이 닿는 자리다.", 2.6f, 1.2f);
            var mb = new MeshBuilder();
            var rng = new Rng(4201);
            Glove(mb, Matrix4x4.TRS(new Vector3(-0.2f, 0f, -0.1f), Quaternion.Euler(0, -12, 0), Vector3.one), rng, true);
            Glove(mb, Matrix4x4.TRS(new Vector3(0.45f, 0.2f, 0.25f), Quaternion.Euler(4, 36, -6), Vector3.one), rng, false);
            Part("Gloves", mb, it.transform);
            var sprout = new MeshBuilder();
            sprout.Cylinder(new Vector3(-1.05f, 0f, 0.15f), 0.04f, 0.03f, 0.42f, 5, Quaternion.identity, Pal.LeafDark);
            Props.Leaf(sprout, new Vector3(-1.05f, 0.38f, 0.15f), Quaternion.Euler(-40, 60, 0), 0.4f, 0.22f, 0.08f, 4, (u, s) => s == 0 ? Pal.Leaf : Pal.LeafDark);
            Props.Leaf(sprout, new Vector3(-1.05f, 0.38f, 0.15f), Quaternion.Euler(-40, 240, 0), 0.36f, 0.2f, 0.08f, 4, (u, s) => s == 0 ? Pal.Leaf : Pal.LeafDark);
            Props.Clover(sprout, new Vector3(-0.85f, 0f, 0.42f), 0.35f, rng);
            it.AfterGo = Part("Sprout", sprout, it.transform);
            it.AfterGo.SetActive(false);
        }

        static void WaterList(Vector3 at, float yaw)
        {
            var it = Item("waterlist", 1, "물 주기 순서표", OnFloor(at), yaw,
                "물 주기 순서표. 세 번째 칸에서 체크가 끊겨 있다.",
                "‘선반 위 화분’까지 체크가 이어졌다. 마지막 칸 ‘나무’만 비어 있다.", 2.6f, 4.9f);
            var mb = new MeshBuilder();
            var paper = new MeshBuilder();
            var rng = new Rng(4301);
            mb.ChamferBox(new Vector3(0, 1.55f, -0.27f), new Vector3(0.2f, 3.3f, 0.2f), 0.04f, Quaternion.identity, DarkWood);   // stake stays behind the board
            mb.Cylinder(new Vector3(0, -0.15f, -0.27f), 0.12f, 0.22f, 0.25f, 6, Quaternion.identity, Pal.SoilDry3);
            var board = Matrix4x4.TRS(new Vector3(0, 2.35f, 0f), Quaternion.Euler(-6, 0, 1.5f), Vector3.one);
            var b = new MeshBuilder();
            b.ChamferBox(new Vector3(0, 1.25f, 0), new Vector3(2.05f, 2.6f, 0.08f), 0.03f, Quaternion.identity, new Color(0.56f, 0.41f, 0.27f));
            b.ChamferBox(new Vector3(0, 2.5f, 0.07f), new Vector3(0.8f, 0.26f, 0.12f), 0.04f, Quaternion.identity, Z1Art.Steel);
            b.Cylinder(new Vector3(0.45f, 2.5f, 0.12f), 0.05f, 0.05f, 0.3f, 6, Quaternion.Euler(0, 0, 90), Z1Art.Steel);
            mb.Add(b, board);
            Flat(paper, board, -0.92f, 0.08f, 0.92f, 2.4f, 0.045f, Paper);
            // rows: box + label; ticks on the first three
            string[] rows = { "큰 화분", "작은 화분", "분수대 둘레", "선반 위 화분", "나무" };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 1.88f - i * 0.38f;
                Flat(paper, board, -0.78f, y - 0.11f, -0.56f, y + 0.11f, 0.05f, Pencil);
                Flat(paper, board, -0.76f, y - 0.09f, -0.58f, y + 0.09f, 0.055f, Paper);
                if (i < 3) Check(paper, board, -0.64f, y + 0.02f, 0.26f, 0.06f, Pencil, 0.04f);
            }
            Part("ListStake", mb, it.transform, MatLib.VLitSpec);
            Part("ListPaper", paper, it.transform);
            Quaternion bq = Quaternion.Euler(-6, 0, 1.5f);
            Vector3 Pt(float x, float y, float z) => board.MultiplyPoint3x4(new Vector3(x, y, z));
            Label3D(it.transform, Pt(-0.78f, 2.36f, 0.06f), bq, "물 주기", 0.2f, InkC, 1.6f, TextAnchor.UpperLeft, true);
            for (int i = 0; i < rows.Length; i++)
                Label3D(it.transform, Pt(-0.46f, 1.88f - i * 0.38f + 0.1f, 0.06f), bq * Quaternion.Euler(0, 0, rng.R(-1.5f, 1.5f)), rows[i], 0.17f, InkC, 1.4f);
            var after = new MeshBuilder();
            Check(after, board, -0.64f, 1.88f - 3 * 0.38f + 0.02f, 0.26f, 0.062f, new Color(0.3f, 0.52f, 0.3f), 0.045f);
            it.AfterGo = Part("ListTick", after, it.transform, null, false);
            it.AfterGo.SetActive(false);
        }

        static void Teacup(Vector3 at, float yaw)
        {
            Vector3 p = at; p.y = (Game.I != null ? Game.I.World.Ground.Height(World.FountainPos.x, World.FountainPos.z) : 0f) + 0.9f;
            var it = Item("teacup", 1, "찻잔", p, yaw,
                "식은 찻잔. 바닥에 찻물 자국만 둥글게 남았다.",
                "찻잔에 맑은 이슬이 고였다.", 2.4f, 1.2f);
            var mb = new MeshBuilder();
            var rng = new Rng(4401);
            const float top = 0.0f;   // sits straight on the rim stone
            mb.Cylinder(new Vector3(0, top, 0), 0.55f, 0.66f, 0.07f, 14, Quaternion.identity, Pal.Cream);
            mb.Cylinder(new Vector3(0, top + 0.07f, 0), 0.24f, 0.36f, 0.52f, 14, Quaternion.identity, Pal.Cream, Props.Darken(Pal.Cream, 0.1f));
            mb.Cylinder(new Vector3(0, top + 0.38f, 0), 0.33f, 0.35f, 0.07f, 14, Quaternion.identity, new Color(0.38f, 0.55f, 0.66f));
            mb.Cylinder(new Vector3(0, top + 0.58f, 0), 0.355f, 0.355f, 0.012f, 14, Quaternion.identity, new Color(0.47f, 0.32f, 0.2f));
            var handle = new MeshBuilder();
            handle.Ring(Vector3.zero, 0.1f, 0.16f, 0.06f, 10, Pal.Cream);
            mb.Add(handle, Matrix4x4.TRS(new Vector3(0.4f, top + 0.33f, 0), Quaternion.Euler(90, 0, 0), Vector3.one));
            mb.ChamferBox(new Vector3(-0.15f, top + 0.09f, 0.45f), new Vector3(0.7f, 0.03f, 0.09f), 0.01f, Quaternion.Euler(0, 25, 0), Z1Art.Steel);
            Props.Leaf(mb, new Vector3(-0.9f, 0.02f, -0.3f), Quaternion.Euler(-6, 130, 0), 0.7f, 0.32f, 0.06f, 4, (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            Part("Teacup", mb, it.transform, MatLib.VLitSpec);
            var dew = new MeshBuilder();
            dew.Cylinder(new Vector3(0, top + 0.5f, 0), 0.34f, 0.34f, 0.03f, 14, Quaternion.identity, new Color(0.62f, 0.82f, 0.9f), null, 0.2f);
            dew.Ico(new Vector3(0.12f, top + 0.55f, -0.08f), new Vector3(0.06f, 0.03f, 0.06f), 0, Color.white, 0.6f);
            Props.Flower(dew, new Vector3(-0.6f, 0.02f, 0.3f), 0.35f, Pal.FlowerWhite, rng);
            it.AfterGo = Part("Dew", dew, it.transform, MatLib.VLitSpec, false);
            it.AfterGo.SetActive(false);
        }

        // ================================================================== zone 2
        static void CoatStand(Vector3 at, float yaw)
        {
            var it = Item("coatstand", 2, "옷걸이", OnFloor(at), yaw,
                "문 옆 옷걸이. 외투 한 벌 걸던 자리만 비어 있다.", null, 3.0f, 4.0f);
            var mb = new MeshBuilder();
            var metal = new MeshBuilder();
            var rng = new Rng(4501);
            mb.Cylinder(Vector3.zero, 0.45f, 0.36f, 0.9f, 8, Quaternion.identity, DarkWood);
            for (int k = 0; k < 4; k++)
            {
                Quaternion q = Quaternion.Euler(0, 45f + k * 90f, 0);
                mb.ChamferBox(q * new Vector3(0, 0.22f, 1.05f), new Vector3(0.28f, 0.3f, 1.9f), 0.08f, q * Quaternion.Euler(-6, 0, 0), DarkWood);
                mb.Ico(q * new Vector3(0, 0.1f, 1.95f), new Vector3(0.2f, 0.12f, 0.2f), 0, Props.Darken(DarkWood, 0.2f));
            }
            mb.Cylinder(new Vector3(0, 0.8f, 0), 0.19f, 0.16f, 13.8f, 8, Quaternion.identity, J(DarkWood, rng));
            mb.Cylinder(new Vector3(0, 6.5f, 0), 0.24f, 0.24f, 0.3f, 8, Quaternion.identity, Props.Darken(DarkWood, 0.15f));
            mb.Ico(new Vector3(0, 14.85f, 0), new Vector3(0.36f, 0.42f, 0.36f), 1, Props.Lighten(DarkWood, 0.08f));
            foreach (var (h, ang, len) in new[] { (13.7f, 0f, 1.5f), (13.7f, 90f, 1.5f), (13.7f, 180f, 1.5f), (13.7f, 270f, 1.5f), (12.6f, 45f, 1.1f), (12.6f, 225f, 1.1f) })
            {
                Quaternion q = Quaternion.Euler(0, ang, 0);
                Vector3 a = new Vector3(0, h, 0), b = a + q * new Vector3(0, 0.75f, len);
                Rod(metal, a, b, 0.07f, Pal.Brass);
                metal.Ico(b, Vector3.one * 0.13f, 0, Pal.Brass);
            }
            // the empty wire hanger on the front hook
            Vector3 hook = new Vector3(0, 13.7f + 0.75f, 1.5f) - new Vector3(0, 0.2f, 0);
            Vector3 hTop = hook + new Vector3(0, -0.35f, 0.05f), lL = hTop + new Vector3(-1.75f, -1.05f, 0), lR = hTop + new Vector3(1.75f, -1.05f, 0);
            Rod(metal, hook + new Vector3(0, 0.1f, 0), hTop, 0.035f, Z1Art.Steel, 5);
            Rod(metal, hTop, lL, 0.035f, Z1Art.Steel, 5);
            Rod(metal, hTop, lR, 0.035f, Z1Art.Steel, 5);
            Rod(metal, lL, lR, 0.035f, Z1Art.Steel, 5);
            Part("CoatStand", mb, it.transform);
            Part("CoatStandMetal", metal, it.transform, MatLib.VLitSpec);
            var cc = it.gameObject.AddComponent<CapsuleCollider>();
            cc.radius = 0.5f; cc.height = 15f; cc.center = new Vector3(0, 7.5f, 0);
            it.FocusOffset = Vector3.up * 3.5f;
        }

        static void Print(MeshBuilder mb, Matrix4x4 m, Color c)
        {
            Disc(mb, m, 0f, 0.42f, 0.5f, 0.82f, 0f, c, 14);
            Disc(mb, m, 0f, -0.78f, 0.42f, 0.4f, 0f, c, 12);
            Color tread = Props.Darken(c, 0.18f);
            for (int k = 0; k < 4; k++) Flat(mb, m, -0.38f, 0.05f + k * 0.28f, 0.38f, 0.13f + k * 0.28f, 0.004f, tread);
            Flat(mb, m, -0.3f, -0.86f, 0.3f, -0.76f, 0.004f, tread);
        }

        static void BootPrints(World w)
        {
            // from the inner end of the main aisle out of the door (bearing goes down to the wall at 72°)
            var pts = new List<Vector3>();
            float[] bs = { 85.5f, 83.4f, 81.3f, 79.2f, 77.1f, 75.0f, 73.0f };
            for (int i = 0; i < bs.Length; i++) pts.Add(w.Z2(bs[i], 57.2f + Mathf.Sin(i * 1.3f) * 0.35f + (i % 2 == 0 ? -0.62f : 0.62f)));
            Vector3 mid = OnFloor(w.Z2(79.2f, 57.2f));
            var it = Item("bootprints", 2, "장화 발자국", mid, 0f,
                "큰 장화 자국이 문 쪽으로 이어진다. 걸음이 점점 넓어진다.",
                "발자국 위로 먼지가 얇게 내려앉았다. 여전히 문 쪽을 향한 채로.", 3.4f, 1.0f);
            var fresh = new MeshBuilder();
            var faded = new MeshBuilder();
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 p = pts[i];
                Vector3 next = i + 1 < pts.Count ? pts[i + 1] : w.Z2(70.5f, 57.2f);
                Vector3 dir = next - (i > 0 ? pts[i - 1] : p); dir.y = 0f;
                float y = World.Z2Floor + 0.03f;
                Vector3 lp = p - mid; lp.y = y - mid.y;
                Quaternion q = Quaternion.LookRotation(dir.normalized) * Quaternion.Euler(-90f, 0, 0) * Quaternion.Euler(0, 0, 180f + (i % 2 == 0 ? 6f : -6f));   // print face up, toe along the walk
                var m = Matrix4x4.TRS(lp, q, Vector3.one * 1.08f);
                Print(fresh, m, i < 2 ? Props.Lighten(Mud, 0.15f) : Mud);
                Print(faded, m, Color.Lerp(Mud, Z2FloorC, 0.72f));
            }
            it.BeforeGo = Part("BootPrints", fresh, it.transform, null, false);
            it.AfterGo = Part("BootPrintsFaded", faded, it.transform, null, false);
            it.AfterGo.SetActive(false);
            it.FocusOffset = Vector3.up * 0.2f;
        }

        static void KkomaPad(Vector3 at, float yaw)
        {
            var it = Item("kkomapad", 2, "‘꼬마’ 패드", OnFloor(at), yaw,
                "‘꼬마’라고 적힌 작은 충전 패드. 옆 수리표에 ‘3/16 멈춤’.", null, 2.4f, 1.4f);
            var mb = new MeshBuilder();
            var spec = new MeshBuilder();
            var rng = new Rng(4601);
            mb.Cylinder(Vector3.zero, 1.05f, 1.0f, 0.14f, 16, Quaternion.identity, Pal.IronDark, Pal.Iron);
            spec.Cylinder(new Vector3(0, 0.14f, 0), 0.84f, 0.84f, 0.03f, 16, Quaternion.identity, new Color(0.18f, 0.27f, 0.42f));
            for (int k = -2; k <= 2; k++)
            {
                spec.Box(new Vector3(k * 0.3f, 0.175f, 0), new Vector3(0.025f, 0.01f, 1.45f - Mathf.Abs(k) * 0.18f), Quaternion.identity, new Color(0.45f, 0.55f, 0.66f));
                spec.Box(new Vector3(0, 0.175f, k * 0.3f), new Vector3(1.45f - Mathf.Abs(k) * 0.18f, 0.01f, 0.025f), Quaternion.identity, new Color(0.45f, 0.55f, 0.66f));
            }
            // dust over the rim, a clean round patch where 꼬마 stood
            mb.Ring(new Vector3(0, 0.18f, 0), 0.5f, 0.86f, 0.012f, 16, new Color(0.67f, 0.63f, 0.56f));
            mb.Ico(new Vector3(0.78f, 0.17f, 0.32f), new Vector3(0.07f, 0.05f, 0.07f), 0, new Color(0.45f, 0.18f, 0.15f));   // dead status lamp
            // name plate on two pins at the back
            foreach (float sx in new[] { -0.32f, 0.32f }) Rod(spec, new Vector3(sx, 0.1f, -1.02f), new Vector3(sx, 0.62f, -1.02f), 0.03f, Z1Art.Steel, 5);
            spec.ChamferBox(new Vector3(0, 0.7f, -1.02f), new Vector3(0.95f, 0.38f, 0.05f), 0.02f, Quaternion.Euler(-8, 0, 0), Pal.Brass);
            // the repair tag lying on the rim, and the cable to the shelf
            Flat(mb, Matrix4x4.TRS(new Vector3(-0.55f, 0.205f, 0.55f), Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 0, -25f), Vector3.one), -0.32f, -0.21f, 0.32f, 0.21f, 0f, PaperW);
            Vector3 c0 = new Vector3(0.6f, 0.06f, -0.85f);
            for (int k = 0; k < 4; k++)
            {
                Vector3 c1 = c0 + new Vector3(0.35f + rng.R(-0.1f, 0.1f), 0, -0.6f);
                Rod(mb, c0, c1, 0.05f, new Color(0.15f, 0.15f, 0.16f), 5);
                c0 = c1;
            }
            Part("KkomaPad", mb, it.transform);
            Part("KkomaPadCells", spec, it.transform, MatLib.VLitSpec);
            Label3D(it.transform, new Vector3(0f, 0.86f, -0.99f), Quaternion.Euler(-8, 0, 0), "꼬마", 0.27f, InkC, 0.8f, TextAnchor.UpperCenter, true);
            Quaternion tagQ = Quaternion.Euler(-90, 0, 0) * Quaternion.Euler(0, 0, -25f);
            Label3D(it.transform, new Vector3(-0.55f, 0.215f, 0.55f) + tagQ * new Vector3(-0.27f, 0.18f, 0f), tagQ, "3/16\n멈춤", 0.12f, InkC, 0.6f, TextAnchor.UpperLeft, true);
            var bc = it.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 0.08f, 0); bc.size = new Vector3(2.0f, 0.16f, 2.0f);
        }

        static void SpareArm(Vector3 at, float yaw)
        {
            var it = Item("sparearm", 2, "예비 팔", OnFloor(at), yaw,
                "꼬마 팔과 꼭 맞는 예비 팔. 포장 끈도 풀지 않았다.", null, 2.2f, 1.6f);
            var box = new MeshBuilder();
            var arm = new MeshBuilder();
            var rng = new Rng(4701);
            const float bw = 1.5f, bd = 1.05f, bh = 0.62f, t = 0.05f;
            box.Box(new Vector3(0, t * 0.5f, 0), new Vector3(bw, t, bd), Quaternion.identity, Props.Darken(Card, 0.1f));
            box.Box(new Vector3(0, bh * 0.5f, bd * 0.5f), new Vector3(bw, bh, t), Quaternion.identity, Card);
            box.Box(new Vector3(0, bh * 0.5f, -bd * 0.5f), new Vector3(bw, bh, t), Quaternion.identity, Card);
            box.Box(new Vector3(bw * 0.5f, bh * 0.5f, 0), new Vector3(t, bh, bd), Quaternion.identity, Props.Darken(Card, 0.05f));
            box.Box(new Vector3(-bw * 0.5f, bh * 0.5f, 0), new Vector3(t, bh, bd), Quaternion.identity, Props.Darken(Card, 0.05f));
            box.Box(new Vector3(0, bh + 0.2f, bd * 0.5f + 0.18f), new Vector3(bw, t, 0.5f), Quaternion.Euler(-55, 0, 0), Props.Lighten(Card, 0.05f));
            box.Box(new Vector3(bw * 0.5f + 0.2f, bh + 0.12f, 0), new Vector3(0.5f, t, bd), Quaternion.Euler(0, 0, -60), Props.Lighten(Card, 0.03f));
            box.Box(new Vector3(0, bh * 0.55f, bd * 0.5f + 0.03f), new Vector3(0.05f, bh * 1.02f, 0.02f), Quaternion.identity, new Color(0.62f, 0.5f, 0.32f));   // twine
            Flat(box, Matrix4x4.TRS(new Vector3(0.2f, 0.3f, bd * 0.5f + 0.03f), Quaternion.identity, Vector3.one), -0.32f, -0.15f, 0.32f, 0.15f, 0f, PaperW);
            // the arm (robot A v2 colours): shoulder, upper arm, elbow, forearm, two-finger gripper
            Vector3 sh = new Vector3(-0.45f, 0.42f, -0.15f), el = new Vector3(0.12f, 0.5f, 0.05f), wr = new Vector3(0.72f, 0.82f, 0.3f);
            arm.Ico(sh, Vector3.one * 0.19f, 1, Pal.RobotDark);
            Z1Art.Rod(arm, sh, el, 0.13f, 0.12f, 8, Pal.RobotShell);
            arm.Ico(el, Vector3.one * 0.15f, 1, Pal.RobotAccent);
            Z1Art.Rod(arm, el, wr, 0.11f, 0.1f, 8, Pal.RobotShell);
            Vector3 d = (wr - el).normalized;
            Quaternion gq = Quaternion.LookRotation(d);
            arm.ChamferBox(wr + d * 0.06f, new Vector3(0.24f, 0.14f, 0.12f), 0.03f, gq, Pal.RobotDark);
            foreach (float sx in new[] { -1f, 1f })
                arm.ChamferBox(wr + d * 0.22f + gq * new Vector3(sx * 0.08f, 0, 0), new Vector3(0.05f, 0.08f, 0.24f), 0.02f, gq * Quaternion.Euler(0, sx * 10f, 0), Pal.RobotAccent);
            Rod(arm, (sh + el) * 0.5f + Vector3.up * 0.13f, (sh + el) * 0.5f + new Vector3(0, -0.12f, 0.12f), 0.02f, new Color(0.62f, 0.5f, 0.32f), 4);   // twine around it
            Part("ArmBox", box, it.transform);
            Part("SpareArm", arm, it.transform, MatLib.VLitSpec);
            Label3D(it.transform, new Vector3(-0.09f, 0.42f, bd * 0.5f + 0.035f), Quaternion.identity, "예비 팔", 0.11f, InkC, 0.6f, TextAnchor.UpperLeft, true);
        }

        static Matrix4x4 LeanBoard(float h, float leanDeg) => Matrix4x4.TRS(new Vector3(0, h, 0), Quaternion.Euler(-leanDeg, 0, 0), Vector3.one);

        static void NotesBoard(Vector3 at, float yaw)
        {
            var it = Item("notes", 2, "메모", OnFloor(at), yaw,
                "메모 글씨가 갈수록 급해진다. 마지막 장은 거의 날려 썼다.", null, 2.8f, 3.4f);
            var mb = new MeshBuilder();
            var paper = new MeshBuilder();
            var rng = new Rng(4801);
            // a cork board propped on two legs against the shelf
            var m = LeanBoard(0.55f, 13f);
            var b = new MeshBuilder();
            b.ChamferBox(new Vector3(0, 1.2f, 0), new Vector3(3.1f, 2.4f, 0.12f), 0.04f, Quaternion.identity, DarkWood);
            b.Box(new Vector3(0, 1.2f, 0.065f), new Vector3(2.8f, 2.1f, 0.02f), Quaternion.identity, Cork);
            mb.Add(b, m);
            foreach (float sx in new[] { -1.2f, 1.2f }) mb.ChamferBox(new Vector3(sx, 0.35f, -0.08f), new Vector3(0.14f, 0.75f, 0.14f), 0.03f, Quaternion.Euler(-13, 0, 0), DarkWood);
            // three notes, each more hurried (tilted, bigger, a hard underline)
            var n1 = m * Matrix4x4.TRS(new Vector3(-0.78f, 1.66f, 0.09f), Quaternion.Euler(0, 0, 2f), Vector3.one);
            var n2 = m * Matrix4x4.TRS(new Vector3(0.62f, 1.72f, 0.09f), Quaternion.Euler(0, 0, -7f), Vector3.one);
            var n3 = m * Matrix4x4.TRS(new Vector3(0.05f, 0.72f, 0.1f), Quaternion.Euler(0, 0, 9f), Vector3.one);
            Flat(paper, n1, -0.55f, -0.42f, 0.55f, 0.42f, 0f, Paper);
            Flat(paper, n2, -0.55f, -0.42f, 0.55f, 0.42f, 0f, PaperY);
            Flat(paper, n3, -0.95f, -0.42f, 0.95f, 0.42f, 0f, PaperW);
            Stroke(paper, n3, new Vector2(-0.82f, -0.28f), new Vector2(0.8f, -0.24f), 0.035f, 0.004f, new Color(0.62f, 0.22f, 0.18f));
            Stroke(paper, n3, new Vector2(-0.7f, -0.33f), new Vector2(0.65f, -0.32f), 0.025f, 0.004f, new Color(0.62f, 0.22f, 0.18f));
            foreach (var (nm, col) in new[] { (n1, new Color(0.75f, 0.25f, 0.2f)), (n2, new Color(0.3f, 0.5f, 0.75f)), (n3, new Color(0.35f, 0.6f, 0.35f)) })
                paper.Ico(nm.MultiplyPoint3x4(new Vector3(0, 0.34f, 0.04f)), Vector3.one * 0.07f, 0, col);
            Part("NotesBoard", mb, it.transform);
            Part("Notes", paper, it.transform);
            Label3D(it.transform, n1.MultiplyPoint3x4(new Vector3(-0.46f, 0.28f, 0.006f)), Quaternion.Euler(-13, 0, 2f), "흙 바꿔 봄\n— 그대로", 0.13f, InkC, 1.0f);
            Label3D(it.transform, n2.MultiplyPoint3x4(new Vector3(-0.46f, 0.28f, 0.006f)), Quaternion.Euler(-13, 0, -7f), "비료 줄임\n잎이 더 짐", 0.14f, InkC, 1.0f);
            Label3D(it.transform, n3.MultiplyPoint3x4(new Vector3(-0.86f, 0.3f, 0.006f)), Quaternion.Euler(-13, 0, 9f), "위쪽 선반,\n사다리로는 안 닿음", 0.16f, InkC, 1.8f, TextAnchor.UpperLeft, true, 1.2f);
        }

        static void ChartBoard(Vector3 at, float yaw)
        {
            var it = Item("chart", 2, "나무 상태표", OnFloor(at), yaw,
                "나무 상태 기록. 3월 16일부터 선이 뚝 꺾인다.",
                "선 끝에 크레용 점 하나가 위로 찍혀 있다. 삐뚤빼뚤하다.", 2.8f, 3.6f);
            var mb = new MeshBuilder();
            var paper = new MeshBuilder();
            var m = LeanBoard(0.02f, 17f);
            var b = new MeshBuilder();
            b.ChamferBox(new Vector3(0, 1.6f, 0), new Vector3(2.5f, 3.2f, 0.08f), 0.03f, Quaternion.identity, new Color(0.56f, 0.41f, 0.27f));
            b.ChamferBox(new Vector3(0, 3.1f, 0.07f), new Vector3(0.9f, 0.26f, 0.12f), 0.04f, Quaternion.identity, Z1Art.Steel);
            mb.Add(b, m);
            Flat(paper, m, -1.12f, 0.1f, 1.12f, 3.0f, 0.045f, new Color(0.94f, 0.96f, 0.9f));
            // graph: grid, axes, a line that bends down at the third week
            float gx0 = -0.85f, gx1 = 0.95f, gy0 = 0.62f, gy1 = 2.42f;
            for (int i = 0; i <= 6; i++)
            {
                float x = Mathf.Lerp(gx0, gx1, i / 6f), y = Mathf.Lerp(gy0, gy1, i / 6f);
                Stroke(paper, m, new Vector2(x, gy0), new Vector2(x, gy1), 0.012f, 0.05f, new Color(0.62f, 0.78f, 0.85f));
                Stroke(paper, m, new Vector2(gx0, y), new Vector2(gx1, y), 0.012f, 0.05f, new Color(0.62f, 0.78f, 0.85f));
            }
            Stroke(paper, m, new Vector2(gx0, gy0), new Vector2(gx1 + 0.05f, gy0), 0.03f, 0.052f, InkC);
            Stroke(paper, m, new Vector2(gx0, gy0), new Vector2(gx0, gy1 + 0.05f), 0.03f, 0.052f, InkC);
            float[] v = { 0.86f, 0.84f, 0.8f, 0.45f, 0.24f };
            Vector2 Pt(int i) => new Vector2(Mathf.Lerp(gx0, gx1, i / 4.6f), Mathf.Lerp(gy0, gy1, v[i]));
            for (int i = 0; i < v.Length; i++)
            {
                if (i > 0) Stroke(paper, m, Pt(i - 1), Pt(i), 0.04f, 0.055f, new Color(0.3f, 0.55f, 0.32f));
                Disc(paper, m, Pt(i).x, Pt(i).y, 0.055f, 0.055f, 0.058f, new Color(0.25f, 0.45f, 0.27f), 8);
            }
            // a pencil ring around the bend
            for (int k = 0; k < 10; k++)
            {
                float a0 = k * 36f * Mathf.Deg2Rad, a1 = (k + 1) * 36f * Mathf.Deg2Rad;
                Vector2 c = Pt(2);
                Stroke(paper, m, c + new Vector2(Mathf.Cos(a0) * 0.17f, Mathf.Sin(a0) * 0.14f), c + new Vector2(Mathf.Cos(a1) * 0.17f, Mathf.Sin(a1) * 0.14f), 0.02f, 0.056f, new Color(0.7f, 0.3f, 0.25f));
            }
            Part("ChartBoard", mb, it.transform, MatLib.VLitSpec);
            Part("Chart", paper, it.transform);
            Quaternion q = Quaternion.Euler(-17, 0, 0);
            Vector3 P(float x, float y) => m.MultiplyPoint3x4(new Vector3(x, y, 0.06f));
            Label3D(it.transform, P(-0.95f, 2.92f), q, "나무 상태", 0.2f, InkC, 1.8f, TextAnchor.UpperLeft, true);
            string[] dates = { "3/2", "3/9", "3/16", "3/23", "3/30" };
            for (int i = 0; i < dates.Length; i++)
                Label3D(it.transform, P(Pt(i).x - 0.12f, gy0 - 0.06f), q, dates[i], 0.1f, i == 2 ? new Color(0.62f, 0.22f, 0.18f) : InkC, 0.4f, TextAnchor.UpperLeft, i == 2);
            // after: a wobbly orange crayon dot and stroke going up past the last week
            var after = new MeshBuilder();
            Vector2 last = Pt(4), up = new Vector2(Mathf.Lerp(gx0, gx1, 4.55f / 4.6f), Mathf.Lerp(gy0, gy1, 0.5f));
            Stroke(after, m, last, Vector2.Lerp(last, up, 0.5f) + new Vector2(0.02f, -0.03f), 0.05f, 0.06f, new Color(0.95f, 0.55f, 0.2f));
            Stroke(after, m, Vector2.Lerp(last, up, 0.5f) + new Vector2(0.02f, -0.03f), up, 0.05f, 0.06f, new Color(0.95f, 0.55f, 0.2f));
            Disc(after, m, up.x, up.y, 0.08f, 0.075f, 0.062f, new Color(0.95f, 0.5f, 0.15f), 9);
            it.AfterGo = Part("ChartCrayon", after, it.transform, null, false);
            it.AfterGo.SetActive(false);
        }

        // ================================================================== zone 3
        static Vector3 Z3Floor(Vector3 p, float lift = 0f) { p.y = World.Z3H(p.x, p.z) + lift; return p; }
        static float FaceTo(Vector3 from, Vector3 to) { Vector3 d = to - from; d.y = 0; return Quaternion.LookRotation(d).eulerAngles.y; }

        static void FishingChair(World w)
        {
            Vector3 p = Z3Floor(World.Polar(198.5f, 74.2f));
            var it = Item("chair", 3, "낚시 의자", p, FaceTo(p, World.PondC),
                "물가를 향해 반듯이 펴 둔 의자. 금방 돌아올 생각이었나 보다.",
                "맑아진 물에 의자 그림자가 비친다. 찌가 조용히 떠 있다.", 3.6f, 5.2f);
            var tube = new MeshBuilder();
            var cloth = new MeshBuilder();
            const float hw = 1.95f, sd = 1.6f, seat = 3.7f;
            foreach (float sx in new[] { -hw, hw })
            {
                Rod(tube, new Vector3(sx, 0, -sd), new Vector3(sx, seat, sd), 0.1f, Alu);
                Rod(tube, new Vector3(sx, 0, sd), new Vector3(sx, seat, -sd), 0.1f, Alu);
                Rod(tube, new Vector3(sx, seat, -sd), new Vector3(sx, seat + 3.6f, -sd - 0.75f), 0.1f, Alu);
                Rod(tube, new Vector3(sx, seat + 1.4f, -sd - 0.25f), new Vector3(sx, seat + 1.35f, sd - 0.1f), 0.09f, Alu);
                Rod(tube, new Vector3(sx, seat + 1.35f, sd - 0.1f), new Vector3(sx, seat, sd), 0.08f, Alu);
                foreach (float sz in new[] { -sd, sd }) tube.Ico(new Vector3(sx, 0.06f, sz), new Vector3(0.18f, 0.08f, 0.18f), 0, Props.Darken(Alu, 0.3f));
                cloth.ChamferBox(new Vector3(sx, seat + 1.42f, -0.1f), new Vector3(0.36f, 0.12f, 3.1f), 0.04f, Quaternion.identity, Props.Darken(Canvas, 0.1f));
            }
            Rod(tube, new Vector3(-hw, seat, sd), new Vector3(hw, seat, sd), 0.08f, Alu);
            Rod(tube, new Vector3(-hw, seat, -sd), new Vector3(hw, seat, -sd), 0.08f, Alu);
            Rod(tube, new Vector3(-hw, seat + 3.6f, -sd - 0.75f), new Vector3(hw, seat + 3.6f, -sd - 0.75f), 0.08f, Alu);
            // canvas seat (a little sag) and back
            cloth.Quad(new Vector3(-hw, seat + 0.05f, sd), new Vector3(hw, seat + 0.05f, sd), new Vector3(hw, seat - 0.15f, 0), new Vector3(-hw, seat - 0.15f, 0), MeshBuilder.Col(Canvas), new Vector3(0, seat - 2f, 0.5f));
            cloth.Quad(new Vector3(-hw, seat - 0.15f, 0), new Vector3(hw, seat - 0.15f, 0), new Vector3(hw, seat + 0.05f, -sd), new Vector3(-hw, seat + 0.05f, -sd), MeshBuilder.Col(Props.Darken(Canvas, 0.04f)), new Vector3(0, seat - 2f, -0.5f));
            Vector3 b0 = new Vector3(-hw, seat + 0.7f, -sd - 0.15f), b1 = new Vector3(hw, seat + 0.7f, -sd - 0.15f), b2 = new Vector3(hw, seat + 3.45f, -sd - 0.72f), b3 = new Vector3(-hw, seat + 3.45f, -sd - 0.72f);
            cloth.Quad(b0, b1, b2, b3, MeshBuilder.Col(Props.Lighten(Canvas, 0.04f)), new Vector3(0, seat + 2f, -sd - 2f));
            cloth.Quad(b0, b3, b2, b1, MeshBuilder.Col(Props.Darken(Canvas, 0.08f)), new Vector3(0, seat + 2f, 0f));
            cloth.Box(new Vector3(0, seat + 2.6f, -sd - 0.5f), new Vector3(3.9f, 0.4f, 0.04f), Quaternion.Euler(-11, 0, 0), new Color(0.85f, 0.75f, 0.45f));
            // rod resting on a forked stick, line to a red-white float
            var rod = new MeshBuilder();
            Vector3 handle = new Vector3(hw + 0.6f, 2.0f, -0.4f), fork = new Vector3(hw + 1.0f, 3.2f, 3.0f), tip = new Vector3(hw + 2.2f, 6.6f, 9.2f);
            Rod(rod, new Vector3(hw + 1.0f, -0.4f, 3.0f), fork, 0.09f, DarkWood, 5);
            Rod(rod, fork, fork + new Vector3(-0.3f, 0.45f, 0), 0.06f, DarkWood, 5);
            Rod(rod, fork, fork + new Vector3(0.3f, 0.45f, 0), 0.06f, DarkWood, 5);
            Z1Art.Rod(rod, handle, tip, 0.11f, 0.035f, 6, new Color(0.25f, 0.2f, 0.16f));
            rod.Cylinder(handle + (tip - handle).normalized * 0.9f + new Vector3(0, -0.18f, 0), 0.24f, 0.24f, 0.22f, 10, Quaternion.Euler(0, 0, 90), Z1Art.Steel);
            Vector3 bob = new Vector3(hw + 2.4f, World.WaterY - p.y + 0.05f, 10.6f);
            Z1Art.Rod(rod, tip, bob + Vector3.up * 0.2f, 0.018f, 0.018f, 4, new Color(0.9f, 0.9f, 0.85f));
            rod.Ico(bob + Vector3.up * 0.12f, Vector3.one * 0.16f, 1, new Color(0.9f, 0.25f, 0.2f));
            rod.Ico(bob + Vector3.up * 0.25f, Vector3.one * 0.1f, 1, Color.white);
            // a little tackle box beside the chair
            rod.ChamferBox(new Vector3(-hw - 1.1f, 0.35f, 0.6f), new Vector3(1.2f, 0.7f, 0.75f), 0.08f, Quaternion.Euler(0, 14, 0), Pal.Teal, 0f, Pal.TealDark);
            rod.ChamferBox(new Vector3(-hw - 1.1f, 0.78f, 0.6f), new Vector3(0.5f, 0.1f, 0.12f), 0.03f, Quaternion.Euler(0, 14, 0), Z1Art.Steel);
            Part("ChairFrame", tube, it.transform, MatLib.VLitSpec);
            Part("ChairCanvas", cloth, it.transform);
            Part("ChairRod", rod, it.transform, MatLib.VLitSpec);
            var bc = it.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 2.6f, -0.3f); bc.size = new Vector3(4.2f, 5.2f, 3.8f);
            it.FocusOffset = new Vector3(0, 3.4f, 0);
        }

        static void LadderPiece(MeshBuilder mb, Vector3 a, Vector3 b, float halfW, float rungStep, Rng rng, bool brokenA, bool brokenB, Vector3 sideHint)
        {
            Vector3 d = (b - a); float L = d.magnitude; d /= L;
            Vector3 side = Vector3.Cross(Vector3.up, d).normalized; if (side.sqrMagnitude < 0.1f) side = sideHint;
            Vector3 up = Vector3.Cross(d, side).normalized;
            Quaternion q = Quaternion.LookRotation(d, up);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 o = side * s * halfW;
                float trimA = brokenA && s > 0 ? 0.7f : 0f, trimB = brokenB && s < 0 ? 0.9f : 0f;
                Vector3 ra = a + o + d * trimA, rb = b + o - d * trimB;
                mb.ChamferBox((ra + rb) * 0.5f, new Vector3(0.22f, 0.32f, (rb - ra).magnitude), 0.05f, q, J(LadderWood, rng, 0.06f));
                // splinters at broken ends
                if (brokenA) for (int k = 0; k < 2; k++) mb.Tri(ra, ra + up * rng.R(-0.12f, 0.12f) + side * rng.R(-0.08f, 0.08f) - d * rng.R(0.3f, 0.6f), ra + up * 0.14f, MeshBuilder.Col(Props.Lighten(LadderWood, 0.15f)), ra + d);
                if (brokenB) for (int k = 0; k < 2; k++) mb.Tri(rb, rb + up * rng.R(-0.12f, 0.12f) + side * rng.R(-0.08f, 0.08f) + d * rng.R(0.3f, 0.6f), rb + up * 0.14f, MeshBuilder.Col(Props.Lighten(LadderWood, 0.15f)), rb - d);
            }
            for (float t = rungStep * 0.6f; t < L - 0.4f; t += rungStep)
            {
                Vector3 c = a + d * t;
                mb.Cylinder(c - side * halfW, 0.1f, 0.1f, halfW * 2f, 6, Quaternion.FromToRotation(Vector3.up, side), J(Props.Darken(LadderWood, 0.08f), rng));
            }
        }

        static void Ladder(World w)
        {
            // a broken wooden ladder: one half lies on the shallow pond floor, the other leans out of the water onto the bank
            Vector3 bank = Z3Floor(World.PondWorld(12.5f, 15.2f));
            var it = Item("ladder", 3, "부러진 사다리", bank, 0f,
                "물속으로 기운 사다리. 끝은 탁한 물에 잠겨 안 보인다.",
                "맑은 물 아래, 가운데 칸이 부러진 사다리가 또렷하다.", 3.4f, 1.8f);
            var mb = new MeshBuilder();
            var rng = new Rng(4901);
            Vector3 inward = (World.PondC - bank); inward.y = 0; inward.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, inward);
            // lower piece on the pond floor (local coords: relative to the item pivot)
            Vector3 l0 = World.PondWorld(10.5f, 11.6f), l1 = World.PondWorld(4.0f, 9.8f);
            l0.y = World.Z3H(l0.x, l0.z) + 0.16f; l1.y = World.Z3H(l1.x, l1.z) + 0.16f;
            // upper piece: foot in the water, top resting on the bank
            Vector3 u0 = World.PondWorld(13.0f, 10.6f), u1 = World.PondWorld(15.6f, 16.6f);
            u0.y = World.Z3H(u0.x, u0.z) + 0.1f; u1.y = World.Z3H(u1.x, u1.z) + 0.75f;
            LadderPiece(mb, l0 - bank, l1 - bank, 1.7f, 2.3f, rng, true, false, side);
            LadderPiece(mb, u1 - bank, u0 - bank, 1.7f, 2.3f, rng, false, true, side);
            // a little green algae on the submerged rungs
            for (int k = 0; k < 6; k++)
            {
                Vector3 a = Vector3.Lerp(l0, l1, rng.R(0.1f, 0.9f)) - bank + side * rng.R(-1.6f, 1.6f) + Vector3.up * 0.18f;
                mb.Ico(a, new Vector3(0.25f, 0.06f, 0.25f), 0, Z1Art.Moss);
            }
            Part("Ladder", mb, it.transform);
            it.FocusOffset = inward * 2.0f + Vector3.up * 0.3f;
            it.MarkOffset = Vector3.up * 1.8f;
        }

        static void PhotoPicture(MeshBuilder mb, Matrix4x4 m)
        {
            // inside 1.64 x 1.24, layered at tiny depths
            Flat(mb, m, -0.82f, -0.1f, 0.82f, 0.62f, 0.000f, new Color(0.84f, 0.9f, 0.88f));
            Flat(mb, m, -0.82f, -0.35f, 0.82f, -0.1f, 0.000f, new Color(0.93f, 0.88f, 0.76f));
            for (int i = 0; i < 5; i++) Flat(mb, m, -0.7f + i * 0.34f, -0.2f, -0.69f + i * 0.34f + 0.012f, 0.62f, 0.002f, new Color(0.74f, 0.8f, 0.8f));
            Flat(mb, m, -0.82f, -0.62f, 0.82f, -0.33f, 0.003f, new Color(0.52f, 0.67f, 0.42f));
            // the tree, its name tag on a string
            Flat(mb, m, 0.3f, -0.4f, 0.4f, 0.12f, 0.004f, new Color(0.45f, 0.32f, 0.22f));
            Disc(mb, m, 0.35f, 0.28f, 0.34f, 0.26f, 0.005f, new Color(0.33f, 0.56f, 0.32f), 14);
            Disc(mb, m, 0.25f, 0.34f, 0.16f, 0.12f, 0.006f, new Color(0.45f, 0.67f, 0.4f), 10);
            Disc(mb, m, 0.5f, 0.22f, 0.14f, 0.1f, 0.006f, new Color(0.4f, 0.62f, 0.36f), 10);
            Stroke(mb, m, new Vector2(0.33f, -0.02f), new Vector2(0.355f, -0.1f), 0.008f, 0.007f, new Color(0.3f, 0.25f, 0.2f));
            Flat(mb, m, 0.31f, -0.17f, 0.4f, -0.1f, 0.008f, new Color(0.98f, 0.95f, 0.85f));
            Flat(mb, m, 0.325f, -0.145f, 0.385f, -0.125f, 0.009f, new Color(0.62f, 0.25f, 0.2f));
            // the gardener (no face, a straw hat), one hand down toward 꼬마
            Color skin = new Color(0.92f, 0.77f, 0.62f), apron = new Color(0.47f, 0.6f, 0.45f), cloth = new Color(0.86f, 0.82f, 0.72f);
            Flat(mb, m, -0.33f, -0.5f, -0.27f, -0.2f, 0.004f, new Color(0.3f, 0.34f, 0.45f));
            Flat(mb, m, -0.23f, -0.5f, -0.17f, -0.2f, 0.004f, new Color(0.3f, 0.34f, 0.45f));
            Flat(mb, m, -0.36f, -0.22f, -0.14f, 0.16f, 0.005f, cloth);
            Flat(mb, m, -0.33f, -0.3f, -0.17f, 0.08f, 0.006f, apron);
            Stroke(mb, m, new Vector2(-0.15f, 0.12f), new Vector2(-0.08f, -0.14f), 0.045f, 0.006f, cloth);
            Disc(mb, m, -0.075f, -0.16f, 0.025f, 0.025f, 0.007f, skin, 8);
            Stroke(mb, m, new Vector2(-0.35f, 0.12f), new Vector2(-0.4f, -0.12f), 0.045f, 0.006f, cloth);
            Disc(mb, m, -0.25f, 0.24f, 0.075f, 0.08f, 0.007f, skin, 10);
            Flat(mb, m, -0.37f, 0.29f, -0.13f, 0.32f, 0.008f, new Color(0.86f, 0.73f, 0.44f));
            Flat(mb, m, -0.31f, 0.31f, -0.19f, 0.38f, 0.009f, new Color(0.9f, 0.78f, 0.5f));
            Flat(mb, m, -0.31f, 0.31f, -0.19f, 0.33f, 0.01f, new Color(0.62f, 0.32f, 0.25f));
            // 꼬마 (tiny, by the gardener's hand)
            Flat(mb, m, -0.1f, -0.47f, 0.0f, -0.36f, 0.007f, Pal.RobotShell);
            Flat(mb, m, -0.105f, -0.36f, 0.005f, -0.27f, 0.008f, Pal.RobotShell);
            Disc(mb, m, -0.05f, -0.315f, 0.018f, 0.018f, 0.01f, Pal.RobotEye, 6, 0.3f);
            Flat(mb, m, -0.09f, -0.49f, -0.06f, -0.46f, 0.009f, Pal.RobotDark);
            Flat(mb, m, -0.04f, -0.49f, -0.01f, -0.46f, 0.009f, Pal.RobotDark);
            Stroke(mb, m, new Vector2(-0.05f, -0.27f), new Vector2(-0.04f, -0.22f), 0.008f, 0.009f, Pal.RobotDark);
            Disc(mb, m, -0.04f, -0.215f, 0.012f, 0.012f, 0.01f, Pal.RobotAccent, 6);
            // a sun-faded corner
            Flat(mb, m, 0.6f, 0.45f, 0.82f, 0.62f, 0.011f, new Color(0.95f, 0.93f, 0.86f, 1f));
        }

        static void FrameMesh(MeshBuilder wood, MeshBuilder pic, Matrix4x4 m, bool showFront)
        {
            const float W = 2.0f, H = 1.6f, t = 0.12f, bw = 0.18f;
            var f = new MeshBuilder();
            Color fw = new Color(0.47f, 0.31f, 0.19f), lip = new Color(0.82f, 0.68f, 0.38f);
            f.ChamferBox(new Vector3(0, H * 0.5f - bw * 0.5f, 0), new Vector3(W, bw, t), 0.03f, Quaternion.identity, fw);
            f.ChamferBox(new Vector3(0, -H * 0.5f + bw * 0.5f, 0), new Vector3(W, bw, t), 0.03f, Quaternion.identity, fw);
            f.ChamferBox(new Vector3(W * 0.5f - bw * 0.5f, 0, 0), new Vector3(bw, H, t), 0.03f, Quaternion.identity, fw);
            f.ChamferBox(new Vector3(-W * 0.5f + bw * 0.5f, 0, 0), new Vector3(bw, H, t), 0.03f, Quaternion.identity, fw);
            f.Box(new Vector3(0, 0, -0.03f), new Vector3(W - bw * 1.6f, H - bw * 1.6f, 0.04f), Quaternion.identity, lip);
            f.Box(new Vector3(0, 0, -0.055f), new Vector3(W - 0.05f, H - 0.05f, 0.02f), Quaternion.identity, new Color(0.5f, 0.38f, 0.26f));   // backing board
            f.ChamferBox(new Vector3(0, -0.2f, -0.3f), new Vector3(0.18f, 1.1f, 0.04f), 0.01f, Quaternion.Euler(22, 0, 0), new Color(0.45f, 0.34f, 0.24f));  // stand leg
            wood.Add(f, m);
            if (showFront) PhotoPicture(pic, m * Matrix4x4.Translate(new Vector3(0, 0, -0.008f)));
        }

        static void PhotoFrame(World w)
        {
            // fell from the stone sill under the glass; after the pond is clear it is back up on the sill, facing in
            float b = 196.4f;
            Vector3 fallen = Z3Floor(World.Polar(b, 81.9f));
            var it = Item("frame", 3, "액자", fallen, FaceTo(fallen, World.TreeC),
                "창턱에서 떨어진 액자. 엎어져 있어 그림이 보이지 않는다.",
                "나무 앞에 선 정원사와 꼬마. 나무에 ‘꼬마’ 이름표가 걸려 있다.", 2.6f, 1.2f);
            // before: face down on the moss, a dry leaf on its back
            var down = new MeshBuilder(); var dummy = new MeshBuilder();
            FrameMesh(down, dummy, Matrix4x4.TRS(new Vector3(0.1f, 0.1f, 0.2f), Quaternion.Euler(90f, 0, 0) * Quaternion.Euler(0, 0, 8f) * Quaternion.Euler(0, 180f, 0), Vector3.one), false);
            Props.Leaf(down, new Vector3(0.3f, 0.2f, 0.1f), Quaternion.Euler(-3, 40, 0), 0.8f, 0.35f, 0.05f, 4, (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            it.BeforeGo = Part("FrameFallen", down, it.transform);
            // after: standing on the sill (top of the glass plinth ~2.1), leaning back on its leg
            var upGo = new GameObject("FrameOnSill");
            upGo.transform.SetParent(it.transform, false);
            Vector3 sill = World.Polar(b, 83.35f, 2.1f);
            upGo.transform.position = sill;
            upGo.transform.rotation = it.transform.rotation;
            var wood = new MeshBuilder(); var pic = new MeshBuilder();
            FrameMesh(wood, pic, Matrix4x4.TRS(new Vector3(0, 0.8f, -0.15f), Quaternion.Euler(-10f, 0, 0), Vector3.one), true);
            Props.Spawn("FrameWood", wood, upGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, true);
            Props.Spawn("FramePhoto", pic, upGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
            it.AfterGo = upGo;
            upGo.SetActive(false);
            it.OnState = on => { it.MarkOffset = on ? (sill - fallen) + Vector3.up * 1.8f : Vector3.up * 1.2f; it.FocusOffset = on ? (sill - fallen) + Vector3.up * 0.8f : Vector3.up * 0.3f; };
        }

        static void Thermos(World w)
        {
            Vector3 p = Z3Floor(World.PondWorld(-31.0f, 13.0f));   // clear of the boat dock prompt
            var it = Item("thermos", 3, "보온병", p, FaceTo(p, World.PondC) + 30f,
                "보온병과 컵. 뚜껑을 열어 보니 오래전에 비었다.", null, 2.4f, 2.6f);
            var mb = new MeshBuilder();
            mb.Cylinder(new Vector3(0, 0, 0), 0.42f, 0.42f, 1.55f, 12, Quaternion.identity, Enamel);
            mb.Cylinder(new Vector3(0, 0.55f, 0), 0.43f, 0.43f, 0.22f, 12, Quaternion.identity, Pal.Cream);
            mb.Cylinder(new Vector3(0, 1.55f, 0), 0.36f, 0.3f, 0.2f, 12, Quaternion.identity, Z1Art.Steel);
            mb.Cylinder(new Vector3(0, 1.75f, 0), 0.2f, 0.18f, 0.16f, 10, Quaternion.identity, Pal.IronDark);
            mb.Cylinder(new Vector3(0.95f, 0, 0.25f), 0.3f, 0.36f, 0.46f, 12, Quaternion.identity, Z1Art.Steel, Props.Darken(Z1Art.Steel, 0.3f));
            mb.Ring(new Vector3(0.95f, 0.46f, 0.25f), 0.3f, 0.36f, 0.02f, 12, Props.Darken(Z1Art.Steel, 0.2f));
            Props.Leaf(mb, new Vector3(-0.7f, 0.04f, 0.5f), Quaternion.Euler(-4, 70, 0), 0.8f, 0.35f, 0.05f, 4, (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            Part("Thermos", mb, it.transform, MatLib.VLitSpec);
            it.FocusOffset = Vector3.up * 0.8f;
        }
    }
}
