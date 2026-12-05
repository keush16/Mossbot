using UnityEngine;

namespace MossBot
{
    /// <summary>Preview-only pose helper for the alternative robot concepts (not used in play).</summary>
    public class VariantRig : MonoBehaviour
    {
        public Transform Body, Head, Arm, WaterLevel;
        public Renderer[] Leds;
        public float Sleep, SleepBody = 14f, SleepHead = 24f, SleepArm = 25f, SleepDrop = 0.06f;
        Vector3 bodyPos; Quaternion bodyRot, headRot, armRot;

        public void Init()
        {
            if (Body) { bodyPos = Body.localPosition; bodyRot = Body.localRotation; }
            if (Head) headRot = Head.localRotation;
            if (Arm) armRot = Arm.localRotation;
            if (WaterLevel) WaterLevel.localScale = new Vector3(1f, 0.62f, 1f);
        }

        void LateUpdate()
        {
            if (Body) { Body.localPosition = bodyPos + Vector3.down * SleepDrop * Sleep; Body.localRotation = bodyRot * Quaternion.Euler(SleepBody * Sleep, 0, 0); }
            if (Head) Head.localRotation = headRot * Quaternion.Euler(SleepHead * Sleep, 0, 0);
            if (Arm) Arm.localRotation = Quaternion.Euler(SleepArm * Sleep, 0, 0) * armRot;
            if (Leds != null)
                for (int i = 0; i < Leds.Length; i++)
                    MatLib.Tint(Leds[i], Sleep > 0.5f ? new Color(0.1f, 0.1f, 0.1f) : i < 4 ? new Color(0.55f, 1f, 0.6f) : new Color(0.12f, 0.14f, 0.15f));
        }
    }

    /// <summary>
    /// Alternative MossBot concepts for the look-dev comparison (B: tracked box, C: brass-porcelain automaton,
    /// D: walking watering can). Same 1.2 m scale, feet at y = 0, facing +z. Not used by the playable robot.
    /// </summary>
    public static class RobotVariants
    {
        static Matrix4x4 TRS(Vector3 p, Quaternion r, Vector3 s) => Matrix4x4.TRS(p, r, s);
        static readonly Color Rubber = new Color(0.2f, 0.21f, 0.22f), RubberLug = new Color(0.15f, 0.16f, 0.17f);
        static readonly Color Sage = new Color(0.43f, 0.6f, 0.54f), SageDark = new Color(0.3f, 0.44f, 0.41f);
        static readonly Color Porcelain = new Color(0.95f, 0.94f, 0.9f), Verd = new Color(0.42f, 0.66f, 0.58f);
        static readonly Color Walnut = new Color(0.4f, 0.26f, 0.17f), Burgundy = new Color(0.58f, 0.22f, 0.26f);
        static readonly Color Zinc = new Color(0.66f, 0.73f, 0.76f), ZincDark = new Color(0.5f, 0.57f, 0.6f);
        static readonly Color Copper = new Color(0.8f, 0.48f, 0.3f), Welly = new Color(0.36f, 0.5f, 0.3f);
        static readonly Color Enamel = new Color(0.8f, 0.36f, 0.28f), EnamelDark = new Color(0.62f, 0.26f, 0.21f);
        static readonly Color Soil = new Color(0.33f, 0.24f, 0.17f), Amber = new Color(1f, 0.78f, 0.42f);
        static Color BrassDark => Props.Darken(Pal.Brass, 0.25f);

        public static GameObject Build(char v, Transform parent)
        {
            var root = new GameObject("Variant" + v);
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<VariantRig>();
            if (v == 'B') BuildB(root.transform, rig);
            else if (v == 'C') BuildC(root.transform, rig);
            else BuildD(root.transform, rig);
            rig.Init();
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = 8;
            return root;
        }

        static void Rod(MeshBuilder mb, Vector3 a, Vector3 b, float r0, float r1, int sides, Color c)
        {
            Vector3 d = b - a;
            mb.Cylinder(a, r0, r1, d.magnitude, sides, Quaternion.FromToRotation(Vector3.up, d), c);
        }

        static void Gear(MeshBuilder mb, Vector3 c, float r, Quaternion rot, Color col, int teeth = 10)
        {
            var g = new MeshBuilder();
            g.Ring(Vector3.zero, r * 0.45f, r, r * 0.25f, teeth * 2, col);
            g.Cylinder(Vector3.zero, r * 0.25f, r * 0.25f, r * 0.32f, 6, Quaternion.identity, Props.Darken(col, 0.2f));
            for (int i = 0; i < teeth; i++)
            {
                float a = i * 360f / teeth;
                Quaternion q = Quaternion.Euler(0, a, 0);
                g.Box(q * new Vector3(r * 1.08f, r * 0.125f, 0), new Vector3(r * 0.22f, r * 0.25f, r * 0.24f), q, col);
            }
            mb.Add(g, TRS(c, rot, Vector3.one));
        }

        static Transform Sprout(Transform parent, Vector3 pos, float s, Material mat)
        {
            var sp = new MeshBuilder();
            sp.Cylinder(Vector3.zero, 0.011f * s, 0.008f * s, 0.11f * s, 5, Quaternion.Euler(0, 0, 6), Pal.LeafDark);
            Props.Leaf(sp, new Vector3(-0.01f, 0.1f, 0) * s, Quaternion.Euler(-30, -80, 0), 0.12f * s, 0.07f * s, 0.025f * s, 3, (u, k) => k == 0 ? Pal.Grass3 : Pal.Grass);
            Props.Leaf(sp, new Vector3(-0.01f, 0.1f, 0) * s, Quaternion.Euler(-35, 100, 0), 0.1f * s, 0.06f * s, 0.025f * s, 3, (u, k) => k == 0 ? Pal.Grass3 : Pal.Grass);
            return Props.Spawn("Sprout", sp, parent, pos, Quaternion.identity, mat, false, false).transform;
        }

        static Renderer[] Leds(Transform parent, Vector3 p0, Vector3 step, Vector3 size, Quaternion rot, bool round = false)
        {
            var seg = new MeshBuilder();
            if (round) seg.Ico(Vector3.zero, size, 1, Color.white, 0.75f);
            else seg.ChamferBox(Vector3.zero, size, Mathf.Min(size.x, size.y) * 0.25f, Quaternion.identity, Color.white, 0.75f);
            var r = new Renderer[5];
            for (int i = 0; i < 5; i++)
                r[i] = Props.Spawn("Led" + i, seg, parent, p0 + step * i, rot, MatLib.VLit, false, false).GetComponent<Renderer>();
            return r;
        }

        // ============================================================== B: tracked garden crawler
        static void BuildB(Transform root, VariantRig rig)
        {
            Material mat = MatLib.VLitSpec;
            var tr = new MeshBuilder();
            foreach (int sx in new[] { -1, 1 })
            {
                float x = 0.205f * sx;
                tr.ChamferBox(new Vector3(x, 0.11f, 0), new Vector3(0.13f, 0.21f, 0.46f), 0.08f, Quaternion.identity, Rubber);
                for (int i = 0; i < 9; i++)
                {
                    float z = -0.17f + i * 0.0425f;
                    tr.Box(new Vector3(x, 0.218f, z), new Vector3(0.132f, 0.016f, 0.022f), Quaternion.identity, RubberLug);
                    tr.Box(new Vector3(x, 0.002f, z), new Vector3(0.132f, 0.016f, 0.022f), Quaternion.identity, RubberLug);
                }
                // painted side guard with road wheels
                tr.ChamferBox(new Vector3(0.274f * sx, 0.115f, 0), new Vector3(0.018f, 0.12f, 0.34f), 0.008f, Quaternion.identity, SageDark, 0f, Props.Lighten(SageDark, 0.1f));
                foreach (float z in new[] { -0.15f, 0f, 0.15f })
                {
                    tr.Cylinder(new Vector3(0.283f * sx, 0.115f, z), 0.04f, 0.036f, 0.016f, 10, Quaternion.Euler(0, 0, -90 * sx), Pal.Brass, Props.Lighten(Pal.Brass, 0.15f));
                    tr.Cylinder(new Vector3(0.298f * sx, 0.115f, z), 0.014f, 0.014f, 0.008f, 6, Quaternion.Euler(0, 0, -90 * sx), BrassDark);
                }
                tr.Box(new Vector3(0.276f * sx, 0.06f, 0.09f), new Vector3(0.006f, 0.03f, 0.06f), Quaternion.Euler(0, 0, 0), Pal.Rust);
                // moss growing on the track tops
                tr.Ico(new Vector3(x + 0.01f * sx, 0.228f, -0.15f), new Vector3(0.05f, 0.016f, 0.045f), 1, Pal.Moss, 0f, 0.15f, sx + 3);
            }
            tr.ChamferBox(new Vector3(0, 0.12f, 0), new Vector3(0.3f, 0.09f, 0.32f), 0.02f, Quaternion.identity, Pal.IronDark);
            Props.Spawn("Treads", tr, root, Vector3.zero, Quaternion.identity, mat, false);

            var b = new MeshBuilder();
            b.ChamferBox(new Vector3(0, 0.19f, 0), new Vector3(0.42f, 0.36f, 0.36f), 0.03f, Quaternion.identity, Sage, 0f, Props.Lighten(Sage, 0.12f));
            b.ChamferBox(new Vector3(0, 0.35f, 0), new Vector3(0.428f, 0.014f, 0.368f), 0.005f, Quaternion.identity, SageDark);
            b.ChamferBox(new Vector3(0, 0.03f, 0), new Vector3(0.428f, 0.03f, 0.368f), 0.008f, Quaternion.identity, SageDark);
            // front: glass terrarium window (soil, moss, sprouts, a mushroom)
            b.ChamferBox(new Vector3(0, 0.175f, 0.182f), new Vector3(0.28f, 0.22f, 0.01f), 0.004f, Quaternion.identity, Props.Darken(SageDark, 0.3f));
            b.Box(new Vector3(0, 0.1f, 0.212f), new Vector3(0.24f, 0.045f, 0.055f), Quaternion.identity, Soil);
            b.Ico(new Vector3(-0.05f, 0.125f, 0.212f), new Vector3(0.065f, 0.02f, 0.026f), 1, Pal.Moss, 0f, 0.15f, 7);
            b.Ico(new Vector3(0.07f, 0.124f, 0.205f), new Vector3(0.04f, 0.016f, 0.024f), 1, Pal.MossDark, 0f, 0.15f, 8);
            Props.Leaf(b, new Vector3(0.03f, 0.12f, 0.212f), Quaternion.Euler(-65, -60, 0), 0.08f, 0.045f, 0.015f, 3, (u, k) => k == 0 ? Pal.Grass3 : Pal.Grass);
            Props.Leaf(b, new Vector3(0.03f, 0.12f, 0.212f), Quaternion.Euler(-60, 110, 0), 0.07f, 0.04f, 0.015f, 3, (u, k) => k == 0 ? Pal.Grass3 : Pal.Grass);
            b.Cylinder(new Vector3(-0.08f, 0.12f, 0.215f), 0.008f, 0.007f, 0.035f, 5, Quaternion.identity, Pal.Cream);
            b.Ico(new Vector3(-0.08f, 0.158f, 0.215f), new Vector3(0.026f, 0.014f, 0.026f), 1, Pal.Terracotta);
            foreach (int sx in new[] { -1, 1 })
                b.Box(new Vector3(0.13f * sx, 0.175f, 0.244f), new Vector3(0.02f, 0.235f, 0.03f), Quaternion.identity, Pal.Brass);
            b.Box(new Vector3(0, 0.29f, 0.244f), new Vector3(0.28f, 0.02f, 0.03f), Quaternion.identity, Pal.Brass);
            b.Box(new Vector3(0, 0.062f, 0.244f), new Vector3(0.28f, 0.02f, 0.03f), Quaternion.identity, Pal.Brass);
            b.Box(new Vector3(0, 0.176f, 0.256f), new Vector3(0.008f, 0.21f, 0.006f), Quaternion.identity, Pal.Brass);
            // front: vent slots above the window, rivets, worn paint
            for (int i = 0; i < 3; i++)
                b.ChamferBox(new Vector3(-0.06f + i * 0.06f, 0.323f, 0.181f), new Vector3(0.04f, 0.012f, 0.008f), 0.003f, Quaternion.identity, Props.Darken(SageDark, 0.4f));
            foreach (int sx in new[] { -1, 1 }) foreach (float y in new[] { 0.06f, 0.32f })
                b.Ico(new Vector3(0.185f * sx, y, 0.181f), Vector3.one * 0.009f, 0, Pal.Brass);
            b.Box(new Vector3(0.17f, 0.045f, 0.181f), new Vector3(0.05f, 0.025f, 0.004f), Quaternion.Euler(0, 0, 8), Pal.Rust);
            b.Box(new Vector3(-0.211f, 0.31f, 0.1f), new Vector3(0.004f, 0.04f, 0.07f), Quaternion.Euler(12, 0, 0), Pal.Rust);
            b.Box(new Vector3(0.06f, 0.371f, -0.13f), new Vector3(0.08f, 0.004f, 0.05f), Quaternion.Euler(0, 20, 0), Props.Lighten(Pal.Rust, 0.1f));
            // left side: water tank (glass tube in brass caps, strapped on)
            Vector3 tank = new Vector3(-0.245f, 0.06f, -0.06f);
            b.Cylinder(tank - Vector3.up * 0.02f, 0.052f, 0.052f, 0.025f, 10, Quaternion.identity, Pal.Brass);
            b.Cylinder(tank + Vector3.up * 0.24f, 0.052f, 0.04f, 0.03f, 10, Quaternion.identity, Pal.Brass, Props.Lighten(Pal.Brass, 0.15f));
            b.Box(new Vector3(-0.222f, 0.08f, -0.06f), new Vector3(0.03f, 0.02f, 0.04f), Quaternion.identity, Pal.IronDark);
            b.Box(new Vector3(-0.222f, 0.25f, -0.06f), new Vector3(0.03f, 0.02f, 0.04f), Quaternion.identity, Pal.IronDark);
            // back: hatch, LED plate, top: mast collar
            b.ChamferBox(new Vector3(0, 0.14f, -0.183f), new Vector3(0.22f, 0.16f, 0.012f), 0.005f, Quaternion.identity, SageDark);
            b.ChamferBox(new Vector3(0, 0.16f, -0.193f), new Vector3(0.08f, 0.018f, 0.015f), 0.005f, Quaternion.identity, Pal.Brass);
            b.ChamferBox(new Vector3(0, 0.29f, -0.184f), new Vector3(0.25f, 0.05f, 0.014f), 0.005f, Quaternion.identity, Pal.RobotDark);
            b.Cylinder(new Vector3(0, 0.37f, -0.06f), 0.06f, 0.05f, 0.03f, 10, Quaternion.identity, SageDark);
            b.Cylinder(new Vector3(0, 0.39f, -0.06f), 0.034f, 0.03f, 0.16f, 8, Quaternion.identity, Pal.Iron);
            foreach (int sx in new[] { -1, 1 }) b.ChamferBox(new Vector3(0.12f * sx, 0.395f, 0.05f), new Vector3(0.022f, 0.05f, 0.022f), 0.006f, Quaternion.identity, Pal.IronDark);
            b.Cylinder(new Vector3(-0.13f, 0.42f, 0.05f), 0.016f, 0.016f, 0.26f, 8, Quaternion.Euler(0, 0, -90), Pal.WoodLight);
            b.Cylinder(new Vector3(0.212f, 0.06f, -0.1f), 0.012f, 0.012f, 0.12f, 6, Quaternion.Euler(0, 0, 0), Pal.WoodLight);
            b.ChamferBox(new Vector3(0.218f, 0.025f, -0.1f), new Vector3(0.01f, 0.07f, 0.05f), 0.004f, Quaternion.identity, Pal.Iron);
            b.Cylinder(new Vector3(0.212f, 0.175f, -0.1f), 0.014f, 0.014f, 0.02f, 6, Quaternion.Euler(0, 0, -90), Pal.Brass);
            b.Cylinder(new Vector3(0, 0.45f, -0.06f), 0.034f, 0.034f, 0.02f, 8, Quaternion.identity, Pal.IronDark);
            b.Cylinder(new Vector3(-0.045f, 0.55f, -0.06f), 0.028f, 0.028f, 0.09f, 8, Quaternion.Euler(0, 0, -90), Pal.RobotDark);
            var body = Props.Spawn("Body", b, root, new Vector3(0, 0.2f, 0), Quaternion.identity, mat, false).transform;
            var gl = new MeshBuilder();
            gl.Box(Vector3.zero, new Vector3(0.24f, 0.205f, 0.06f), Quaternion.identity, Color.white);
            Props.Spawn("Glass", gl, body, new Vector3(0, 0.176f, 0.215f), Quaternion.identity, MatLib.Glass, false, false);
            var tg = new MeshBuilder();
            tg.Cylinder(Vector3.zero, 0.045f, 0.045f, 0.24f, 10, Quaternion.identity, Color.white);
            Props.Spawn("TankGlass", tg, body, tank, Quaternion.identity, MatLib.Glass, false, false);
            var wl = new MeshBuilder();
            wl.Cylinder(Vector3.zero, 0.038f, 0.038f, 0.235f, 10, Quaternion.identity, Pal.Water, Props.Lighten(Pal.Water, 0.2f), 0.12f);
            rig.WaterLevel = Props.Spawn("WaterLevel", wl, body, tank + Vector3.up * 0.003f, Quaternion.identity, MatLib.VLitSpec, false, false).transform;
            rig.Leds = Leds(body, new Vector3(-0.088f, 0.29f, -0.193f), new Vector3(0.044f, 0, 0), new Vector3(0.034f, 0.026f, 0.01f), Quaternion.identity);
            rig.Body = body;

            // head: stereo field-glasses on the mast, little sprout between them
            var h = new MeshBuilder();
            h.ChamferBox(new Vector3(0, 0.0f, -0.01f), new Vector3(0.1f, 0.075f, 0.1f), 0.015f, Quaternion.identity, Pal.Iron);
            foreach (int sx in new[] { -1, 1 })
            {
                float x = 0.088f * sx;
                h.Cylinder(new Vector3(x, 0.03f, -0.08f), 0.064f, 0.072f, 0.18f, 12, Quaternion.Euler(90, 0, 0), Pal.Cream, Props.Darken(Pal.Cream, 0.1f));
                h.Cylinder(new Vector3(x, 0.03f, -0.08f), 0.066f, 0.066f, 0.03f, 12, Quaternion.Euler(90, 0, 0), SageDark);
                h.Cylinder(new Vector3(x, 0.03f, 0.095f), 0.08f, 0.08f, 0.028f, 12, Quaternion.Euler(90, 0, 0), Pal.Brass, Props.Lighten(Pal.Brass, 0.12f));
                h.Cylinder(new Vector3(x, 0.03f, 0.118f), 0.064f, 0.064f, 0.006f, 12, Quaternion.Euler(90, 0, 0), Pal.RobotDark);
                h.ChamferBox(new Vector3(x, 0.112f, 0.02f), new Vector3(0.13f, 0.018f, 0.15f), 0.006f, Quaternion.Euler(-6, 0, -9 * sx), SageDark);
                h.Cylinder(new Vector3(0.05f * sx, 0.0f, -0.01f), 0.016f, 0.016f, 0.02f, 6, Quaternion.Euler(0, 0, -90 * sx), Pal.Brass);
            }
            h.Ico(new Vector3(0, 0.045f, -0.01f), new Vector3(0.04f, 0.015f, 0.04f), 1, Pal.Moss, 0f, 0.15f, 2);
            var head = Props.Spawn("Head", h, body, new Vector3(0, 0.58f, -0.04f), Quaternion.Euler(4, 0, 0), mat, false).transform;
            head.localScale = Vector3.one * 1.22f;
            var e = new MeshBuilder();
            foreach (int sx in new[] { -1, 1 })
                e.Ico(new Vector3(0.088f * sx, 0, 0), new Vector3(0.03f, 0.034f, 0.008f), 1, Pal.RobotEye, 0.7f);
            Props.Spawn("Eyes", e, head, new Vector3(0, 0.03f, 0.124f), Quaternion.identity, MatLib.VLit, false, false);
            Sprout(head, new Vector3(0, 0.05f, -0.01f), 0.8f, mat);
            rig.Head = head;

            // right arm: hose nozzle on a stubby iron arm; left: soil scoop claw
            var a = new MeshBuilder();
            a.Cylinder(new Vector3(-0.012f, 0, 0), 0.05f, 0.05f, 0.035f, 10, Quaternion.Euler(0, 0, -90), SageDark);
            a.ChamferBox(new Vector3(0.035f, 0, 0.07f), new Vector3(0.05f, 0.055f, 0.16f), 0.012f, Quaternion.identity, Pal.Iron);
            a.Cylinder(new Vector3(0.035f, 0, 0.14f), 0.036f, 0.042f, 0.1f, 10, Quaternion.Euler(90, 0, 0), Pal.Teal, Pal.TealDark);
            a.Cylinder(new Vector3(0.035f, 0, 0.24f), 0.03f, 0.056f, 0.032f, 12, Quaternion.Euler(90, 0, 0), Pal.Brass, Props.Lighten(Pal.Brass, 0.2f));
            var arm = Props.Spawn("Arm", a, body, new Vector3(0.22f, 0.22f, 0.07f), Quaternion.Euler(38, -6, 0), mat, false).transform;
            Props.Child("ToolTip", arm, new Vector3(0.035f, 0, 0.28f));
            rig.Arm = arm;
            var l = new MeshBuilder();
            l.Cylinder(new Vector3(0.012f, 0, 0), 0.05f, 0.05f, 0.035f, 10, Quaternion.Euler(0, 0, 90), SageDark);
            l.ChamferBox(new Vector3(-0.035f, 0, 0.07f), new Vector3(0.05f, 0.055f, 0.16f), 0.012f, Quaternion.identity, Pal.Iron);
            l.ChamferBox(new Vector3(-0.035f, -0.01f, 0.185f), new Vector3(0.085f, 0.014f, 0.09f), 0.005f, Quaternion.Euler(-12, 0, 0), Pal.Iron);
            foreach (int sx in new[] { -1, 1 })
                l.ChamferBox(new Vector3(-0.035f + 0.04f * sx, 0.005f, 0.19f), new Vector3(0.012f, 0.04f, 0.085f), 0.004f, Quaternion.Euler(-12, 0, 0), Pal.IronDark);
            Props.Spawn("ArmL", l, body, new Vector3(-0.22f, 0.22f, 0.07f), Quaternion.Euler(30, 6, 0), mat, false);
            rig.SleepBody = 6f; rig.SleepHead = 38f; rig.SleepArm = 22f; rig.SleepDrop = 0.03f;
        }

        // ============================================================== C: brass + porcelain automaton
        static void BuildC(Transform root, VariantRig rig)
        {
            Material mat = MatLib.VLitSpec;
            foreach (int sx in new[] { -1, 1 })
            {
                var g = new MeshBuilder();
                g.Ico(Vector3.zero, Vector3.one * 0.045f, 1, BrassDark);
                Vector3 knee = new Vector3(0, -0.235f, 0.02f), ankle = new Vector3(0, -0.445f, 0);
                Rod(g, Vector3.zero, knee, 0.026f, 0.022f, 8, Pal.Brass);
                g.Cylinder(new Vector3(0, -0.12f, 0.01f), 0.032f, 0.032f, 0.02f, 8, Quaternion.identity, Verd);
                g.Ico(knee, Vector3.one * 0.036f, 1, Verd);
                Rod(g, knee, ankle, 0.022f, 0.018f, 8, Pal.Brass);
                g.ChamferBox(new Vector3(0, -0.33f, 0.035f), new Vector3(0.055f, 0.13f, 0.02f), 0.008f, Quaternion.Euler(-3, 0, 0), Porcelain);
                g.Ico(ankle, Vector3.one * 0.028f, 1, BrassDark);
                g.ChamferBox(new Vector3(0, -0.465f, 0.035f), new Vector3(0.09f, 0.03f, 0.16f), 0.012f, Quaternion.identity, Walnut, 0f, Props.Lighten(Walnut, 0.1f));
                g.Ico(new Vector3(0, -0.462f, 0.105f), new Vector3(0.047f, 0.022f, 0.035f), 1, Pal.Brass);
                Props.Spawn(sx < 0 ? "LegL" : "LegR", g, root, new Vector3(0.085f * sx, 0.48f, 0), Quaternion.identity, mat, false);
            }

            var b = new MeshBuilder();
            b.Cylinder(new Vector3(0, -0.065f, 0), 0.1f, 0.125f, 0.065f, 12, Quaternion.identity, Walnut, Props.Lighten(Walnut, 0.1f));
            b.Cylinder(new Vector3(0, -0.005f, 0), 0.15f, 0.165f, 0.04f, 16, Quaternion.identity, Pal.Brass, Props.Lighten(Pal.Brass, 0.12f));
            b.Cylinder(new Vector3(0, 0.025f, 0), 0.168f, 0.168f, 0.012f, 16, Quaternion.identity, BrassDark);
            Vector2[] dome = { new Vector2(0.15f, 0.035f), new Vector2(0.158f, 0.12f), new Vector2(0.15f, 0.2f), new Vector2(0.122f, 0.26f), new Vector2(0.072f, 0.3f), new Vector2(0.03f, 0.315f) };
            for (int k = 0; k < 8; k++)
            {
                Quaternion q = Quaternion.Euler(0, k * 45f + 22.5f, 0);
                for (int i = 0; i < dome.Length - 1; i++)
                {
                    Vector3 p0 = q * new Vector3(dome[i].x * 1.03f, dome[i].y, 0), p1 = q * new Vector3(dome[i + 1].x * 1.03f, dome[i + 1].y, 0);
                    Rod(b, p0, p1, 0.007f, 0.007f, 4, Pal.Brass);
                }
            }
            b.Ring(new Vector3(0, 0.195f, 0), 0.148f, 0.162f, 0.014f, 16, Pal.Brass);
            b.Cylinder(new Vector3(0, 0.295f, 0), 0.045f, 0.032f, 0.035f, 10, Quaternion.identity, Pal.Brass);
            b.Cylinder(new Vector3(0, 0.33f, 0), 0.02f, 0.02f, 0.045f, 8, Quaternion.identity, BrassDark);
            b.Cylinder(new Vector3(0, 0.36f, 0), 0.05f, 0.04f, 0.015f, 10, Quaternion.identity, Verd);
            // inside the glass: moss island, fern, clockwork
            b.Ico(new Vector3(0.03f, 0.075f, 0.03f), new Vector3(0.085f, 0.035f, 0.07f), 1, Pal.Moss, 0f, 0.18f, 4);
            for (int i = 0; i < 4; i++)
                Props.Leaf(b, new Vector3(0.04f, 0.09f, 0.04f), Quaternion.Euler(-55, i * 90f + 20f, 0), 0.1f, 0.04f, 0.02f, 4, (u, k) => k == 0 ? Pal.Grass3 : Pal.LeafDark, 0.02f);
            Gear(b, new Vector3(-0.04f, 0.19f, -0.07f), 0.06f, Quaternion.Euler(90, 0, 0), Pal.Brass, 12);
            Gear(b, new Vector3(0.05f, 0.14f, -0.08f), 0.035f, Quaternion.Euler(90, 0, 0), BrassDark, 8);
            // shoulders, bow tie
            foreach (int sx in new[] { -1, 1 })
            {
                b.Cylinder(new Vector3(0.16f * sx, 0.22f, 0), 0.045f, 0.035f, 0.03f, 10, Quaternion.Euler(0, 0, -90 * sx), Verd);
                b.ChamferBox(new Vector3(0.03f * sx, 0.345f, 0.045f), new Vector3(0.045f, 0.036f, 0.016f), 0.006f, Quaternion.Euler(0, 0, 14 * sx), Burgundy);
            }
            b.ChamferBox(new Vector3(0, 0.345f, 0.052f), new Vector3(0.018f, 0.022f, 0.016f), 0.005f, Quaternion.identity, Props.Darken(Burgundy, 0.2f));
            // back: walnut plate with a gauge of 5 bulbs around the wind-up key
            b.ChamferBox(new Vector3(0, 0.155f, -0.168f), new Vector3(0.17f, 0.2f, 0.025f), 0.008f, Quaternion.identity, Walnut, 0f, Props.Lighten(Walnut, 0.1f));
            b.Ring(new Vector3(0, 0.12f, -0.18f), 0.0f, 0.03f, 0.008f, 12, Pal.Brass);
            Vector3 keyC = new Vector3(0, 0.12f, -0.18f);
            b.Cylinder(keyC, 0.012f, 0.012f, 0.07f, 6, Quaternion.Euler(-90, 0, 0), Pal.Brass);
            foreach (int sx in new[] { -1, 1 })
            {
                var bow = new MeshBuilder();
                bow.Ring(Vector3.zero, 0.016f, 0.038f, 0.012f, 12, Pal.Brass);
                b.Add(bow, TRS(keyC + new Vector3(0.036f * sx, 0, -0.07f), Quaternion.Euler(90, 0, 0), Vector3.one));
            }
            var body = Props.Spawn("Body", b, root, new Vector3(0, 0.5f, 0), Quaternion.identity, mat, false).transform;
            var gl = new MeshBuilder();
            var prof = new Vector2[dome.Length + 1];
            for (int i = 0; i < dome.Length; i++) prof[i] = dome[i];
            prof[dome.Length] = new Vector2(0f, 0.318f);
            gl.Lathe(Vector3.zero, prof, 16, 0, 360, Color.white);
            Props.Spawn("Glass", gl, body, Vector3.zero, Quaternion.identity, MatLib.Glass, false, false);
            var wl = new MeshBuilder();
            wl.Cylinder(Vector3.zero, 0.145f, 0.148f, 0.07f, 16, Quaternion.identity, Pal.Water, Props.Lighten(Pal.Water, 0.2f), 0.12f);
            rig.WaterLevel = Props.Spawn("WaterLevel", wl, body, new Vector3(0, 0.036f, 0), Quaternion.identity, MatLib.VLitSpec, false, false).transform;
            var leds = new Renderer[5];
            var bulb = new MeshBuilder();
            bulb.Ico(Vector3.zero, Vector3.one * 0.015f, 1, Color.white, 0.75f);
            for (int i = 0; i < 5; i++)
            {
                float ang = (-70f + i * 35f) * Mathf.Deg2Rad;
                leds[i] = Props.Spawn("Led" + i, bulb, body, keyC + new Vector3(-Mathf.Cos(ang + Mathf.PI / 2) * 0.068f, Mathf.Sin(ang + Mathf.PI / 2) * 0.068f - 0.005f, -0.002f), Quaternion.identity, MatLib.VLit, false, false).GetComponent<Renderer>();
            }
            rig.Leds = leds;
            rig.Body = body;

            // porcelain egg head with lamp eyes, monocle, and a glass cloche hat over the sprout
            var h = new MeshBuilder();
            h.Ico(new Vector3(0, 0.125f, 0), new Vector3(0.12f, 0.145f, 0.122f), 2, Porcelain, 0f, 0f, 0,
                d => d.y > 0.6f ? Props.Lighten(Porcelain, 0.05f) : d.y < -0.6f ? Props.Darken(Porcelain, 0.08f) : Porcelain);
            h.Cylinder(new Vector3(0, -0.02f, 0), 0.05f, 0.07f, 0.03f, 10, Quaternion.identity, Pal.Brass);
            foreach (int sx in new[] { -1, 1 })
            {
                h.Cylinder(new Vector3(0.05f * sx, 0.135f, 0.094f), 0.036f, 0.036f, 0.016f, 12, Quaternion.Euler(90, sx * 22f, 0), Pal.RobotDark);
                h.Ico(new Vector3(0.072f * sx, 0.072f, 0.098f), new Vector3(0.018f, 0.011f, 0.006f), 1, new Color(0.96f, 0.6f, 0.62f), 0.1f);
                Gear(h, new Vector3(0.118f * sx, 0.125f, 0), 0.035f, Quaternion.Euler(0, 0, -90 * sx), Pal.Brass, 8);
            }
            var mono = new MeshBuilder();
            mono.Ring(Vector3.zero, 0.038f, 0.046f, 0.006f, 14, Pal.Brass);
            h.Add(mono, TRS(new Vector3(0.05f, 0.135f, 0.112f), Quaternion.Euler(90, 22f, 0), Vector3.one));
            Rod(h, new Vector3(0.075f, 0.12f, 0.114f), new Vector3(0.09f, 0.02f, 0.1f), 0.003f, 0.003f, 4, Pal.Brass);
            var band = new MeshBuilder();
            band.Ring(Vector3.zero, 0.121f, 0.131f, 0.022f, 20, Pal.Brass);
            h.Add(band, TRS(new Vector3(0.011f, 0.125f, 0), Quaternion.Euler(0, 0, 90), new Vector3(1.2f, 1f, 1.01f)));
            h.Cylinder(new Vector3(0, 0.12f, -0.12f), 0.022f, 0.018f, 0.02f, 8, Quaternion.Euler(-90, 0, 0), BrassDark);
            h.Box(new Vector3(0, 0.07f, 0.118f), new Vector3(0.03f, 0.006f, 0.006f), Quaternion.identity, Props.Darken(Porcelain, 0.45f));
            h.Cylinder(new Vector3(0, 0.255f, 0), 0.1f, 0.1f, 0.016f, 14, Quaternion.identity, Verd, Props.Lighten(Verd, 0.1f));
            h.Ico(new Vector3(0, 0.272f, 0), new Vector3(0.06f, 0.012f, 0.06f), 1, Pal.Moss, 0f, 0.15f, 5);
            h.Ico(new Vector3(0, 0.418f, 0), Vector3.one * 0.018f, 1, Pal.Brass);
            var head = Props.Spawn("Head", h, body, new Vector3(0, 0.375f, 0), Quaternion.identity, mat, false).transform;
            var cl = new MeshBuilder();
            cl.Lathe(Vector3.zero, new[] { new Vector2(0.075f, 0f), new Vector2(0.077f, 0.05f), new Vector2(0.066f, 0.095f), new Vector2(0.038f, 0.118f), new Vector2(0f, 0.124f) }, 14, 0, 360, Color.white);
            Props.Spawn("Cloche", cl, head, new Vector3(0, 0.268f, 0), Quaternion.identity, MatLib.Glass, false, false).transform.localScale = new Vector3(1.15f, 1.2f, 1.15f);
            var e = new MeshBuilder();
            foreach (int sx in new[] { -1, 1 })
                e.Ico(new Vector3(0.05f * sx, 0, -0.002f), new Vector3(0.024f, 0.03f, 0.007f), 1, Amber, 0.7f, 0f, 0, null, Quaternion.Euler(0, sx * 22f, 0));
            Props.Spawn("Eyes", e, head, new Vector3(0, 0.135f, 0.114f), Quaternion.identity, MatLib.VLit, false, false);
            Sprout(head, new Vector3(0, 0.272f, 0), 0.62f, mat);
            rig.Head = head;

            // arms: thin brass, porcelain forearms; right holds a long brass watering lance
            var a = new MeshBuilder();
            a.Ico(Vector3.zero, Vector3.one * 0.038f, 1, Pal.Brass);
            Rod(a, Vector3.zero, new Vector3(0, 0, 0.15f), 0.018f, 0.018f, 6, Pal.Brass);
            a.Ico(new Vector3(0, 0, 0.16f), Vector3.one * 0.028f, 1, Verd);
            a.Cylinder(new Vector3(0, 0, 0.17f), 0.03f, 0.026f, 0.1f, 10, Quaternion.Euler(90, 0, 0), Porcelain);
            a.Cylinder(new Vector3(0, 0, 0.27f), 0.03f, 0.03f, 0.014f, 10, Quaternion.Euler(90, 0, 0), Pal.Brass);
            a.Cylinder(new Vector3(0, 0, 0.28f), 0.012f, 0.012f, 0.15f, 6, Quaternion.Euler(90, 0, 0), Pal.Brass);
            a.Cylinder(new Vector3(0, 0, 0.42f), 0.014f, 0.042f, 0.03f, 12, Quaternion.Euler(90, 0, 0), Pal.Brass, Props.Lighten(Pal.Brass, 0.2f));
            var arm = Props.Spawn("Arm", a, body, new Vector3(0.2f, 0.22f, 0), Quaternion.Euler(52, -8, 0), mat, false).transform;
            Props.Child("ToolTip", arm, new Vector3(0, 0, 0.46f));
            rig.Arm = arm;
            var l = new MeshBuilder();
            l.Ico(Vector3.zero, Vector3.one * 0.038f, 1, Pal.Brass);
            Rod(l, Vector3.zero, new Vector3(0, -0.15f, 0), 0.018f, 0.018f, 6, Pal.Brass);
            l.Ico(new Vector3(0, -0.16f, 0), Vector3.one * 0.028f, 1, Verd);
            l.Cylinder(new Vector3(0, -0.17f, 0), 0.03f, 0.026f, 0.1f, 10, Quaternion.Euler(180, 0, 0), Porcelain);
            l.Ico(new Vector3(0, -0.3f, 0.01f), new Vector3(0.034f, 0.042f, 0.03f), 1, Porcelain);
            Props.Spawn("ArmL", l, body, new Vector3(-0.2f, 0.22f, 0), Quaternion.Euler(0, 0, -8), mat, false);
            rig.SleepBody = 12f; rig.SleepHead = 30f; rig.SleepDrop = 0.05f;
        }

        // ============================================================== D: walking watering can
        static void BuildD(Transform root, VariantRig rig)
        {
            Material mat = MatLib.VLitSpec;
            root.localScale = Vector3.one * 1.12f;
            foreach (int sx in new[] { -1, 1 })
            {
                var g = new MeshBuilder();
                g.Cylinder(new Vector3(0, -0.07f, 0), 0.05f, 0.055f, 0.08f, 10, Quaternion.identity, Pal.IronDark);
                g.Ico(new Vector3(0, -0.085f, 0.03f), new Vector3(0.085f, 0.045f, 0.11f), 1, Welly, 0f, 0f, 0, d => d.y > 0.4f ? Props.Lighten(Welly, 0.1f) : Welly);
                g.ChamferBox(new Vector3(0, -0.12f, 0.03f), new Vector3(0.16f, 0.02f, 0.21f), 0.008f, Quaternion.identity, Props.Darken(Welly, 0.4f));
                Props.Spawn(sx < 0 ? "LegL" : "LegR", g, root, new Vector3(0.13f * sx, 0.13f, 0), Quaternion.identity, mat, false);
            }
            var can = new MeshBuilder();
            Vector2[] belly = { new Vector2(0, 0), new Vector2(0.2f, 0), new Vector2(0.26f, 0.05f), new Vector2(0.295f, 0.16f), new Vector2(0.3f, 0.26f),
                new Vector2(0.285f, 0.37f), new Vector2(0.24f, 0.45f), new Vector2(0.185f, 0.5f), new Vector2(0f, 0.5f) };
            can.Lathe(Vector3.zero, belly, 18, 0, 360, Enamel, false, (s, i) => i >= 5 ? Props.Lighten(Enamel, 0.07f) : i == 0 ? EnamelDark : Pal.Jit(Enamel, 0.02f, Noise.Hash01(s, i, 5, 5)));
            // chipped enamel showing zinc
            foreach (var cp in new[] { new Vector3(0.2f, 0.06f, 0.18f), new Vector3(-0.26f, 0.4f, -0.08f), new Vector3(0.05f, 0.44f, -0.22f) })
                can.Ico(cp, new Vector3(0.028f, 0.018f, 0.028f), 0, Zinc, 0f, 0.2f, 1);
            can.Cylinder(new Vector3(0, 0.13f, 0), 0.297f, 0.3f, 0.016f, 18, Quaternion.identity, EnamelDark);
            can.Cylinder(new Vector3(0, 0.29f, 0), 0.303f, 0.298f, 0.035f, 18, Quaternion.identity, Pal.Brass, Props.Lighten(Pal.Brass, 0.1f));
            for (int i = 0; i < 14; i++)
            {
                float ang = i * Mathf.PI * 2f / 14f;
                can.Ico(new Vector3(Mathf.Cos(ang) * 0.304f, 0.307f, Mathf.Sin(ang) * 0.304f), Vector3.one * 0.008f, 0, BrassDark);
            }
            can.Cylinder(new Vector3(0, 0.49f, 0), 0.19f, 0.18f, 0.04f, 16, Quaternion.identity, Pal.Brass, Props.Lighten(Pal.Brass, 0.15f));
            can.Cylinder(new Vector3(0, 0.52f, 0), 0.165f, 0.165f, 0.008f, 16, Quaternion.identity, Soil);
            can.Ico(new Vector3(0.02f, 0.53f, 0), new Vector3(0.14f, 0.03f, 0.13f), 1, Pal.Moss, 0f, 0.2f, 9);
            can.Ico(new Vector3(-0.09f, 0.535f, 0.07f), new Vector3(0.05f, 0.025f, 0.045f), 1, Pal.MossDark, 0f, 0.2f, 10);
            var b = new MeshBuilder();
            b.Add(can, TRS(Vector3.zero, Quaternion.identity, new Vector3(1f, 1f, 0.9f)));
            // face: two riveted porthole eyes, cheeks, an enamel name plate
            foreach (int sx in new[] { -1, 1 })
            {
                Quaternion q = Quaternion.Euler(0, 16 * sx, 0) * Quaternion.Euler(90, 0, 0);
                Vector3 c = new Vector3(0.095f * sx, 0.31f, 0.244f);
                b.Cylinder(c, 0.072f, 0.068f, 0.024f, 14, q, Pal.Brass, Props.Lighten(Pal.Brass, 0.15f));
                b.Cylinder(c + q * Vector3.up * 0.024f, 0.058f, 0.058f, 0.004f, 14, q, Pal.RobotDark);
                b.Ico(new Vector3(0.165f * sx, 0.225f, 0.215f), new Vector3(0.028f, 0.016f, 0.008f), 1, new Color(0.98f, 0.6f, 0.6f), 0.12f, 0f, 0, null, Quaternion.Euler(0, 35 * sx, 0));
            }
            b.ChamferBox(new Vector3(0, 0.185f, 0.265f), new Vector3(0.12f, 0.045f, 0.012f), 0.008f, Quaternion.Euler(-6, 0, 0), Pal.Cream);
            b.Ico(new Vector3(0, 0.186f, 0.273f), new Vector3(0.016f, 0.01f, 0.004f), 1, Pal.LeafDark);
            // handle arch over the top, wooden grip
            var hd = new MeshBuilder();
            hd.Ring(Vector3.zero, 0.19f, 0.222f, 0.045f, 20, Zinc);
            b.Add(hd, TRS(new Vector3(0.0225f, 0.5f, -0.02f), Quaternion.Euler(0, 0, 90), Vector3.one));
            b.Cylinder(new Vector3(0, 0.712f, -0.08f), 0.03f, 0.03f, 0.12f, 8, Quaternion.Euler(90, 0, 0), Pal.WoodLight);
            // left sight-glass (water), back LED plate + charge port
            Vector3 sg = new Vector3(-0.215f, 0.12f, 0.175f);
            b.Cylinder(sg - Vector3.up * 0.018f, 0.036f, 0.036f, 0.02f, 8, Quaternion.identity, Pal.Brass);
            b.Cylinder(sg + Vector3.up * 0.22f, 0.036f, 0.036f, 0.02f, 8, Quaternion.identity, Pal.Brass);
            b.ChamferBox(new Vector3(0, 0.27f, -0.262f), new Vector3(0.07f, 0.26f, 0.02f), 0.01f, Quaternion.identity, Pal.RobotDark);
            b.Cylinder(new Vector3(0.12f, 0.12f, -0.235f), 0.025f, 0.025f, 0.03f, 8, Quaternion.Euler(-90, 0, 0), Copper);
            var body = Props.Spawn("Body", b, root, new Vector3(0, 0.12f, 0), Quaternion.identity, mat, false).transform;
            var gl = new MeshBuilder();
            gl.Cylinder(Vector3.zero, 0.028f, 0.028f, 0.22f, 8, Quaternion.identity, Color.white);
            Props.Spawn("SightGlass", gl, body, sg, Quaternion.identity, MatLib.Glass, false, false);
            var wl = new MeshBuilder();
            wl.Cylinder(Vector3.zero, 0.022f, 0.022f, 0.215f, 8, Quaternion.identity, Pal.Water, Props.Lighten(Pal.Water, 0.2f), 0.12f);
            rig.WaterLevel = Props.Spawn("WaterLevel", wl, body, sg + Vector3.up * 0.003f, Quaternion.identity, MatLib.VLitSpec, false, false).transform;
            rig.Leds = Leds(body, new Vector3(0, 0.17f, -0.274f), new Vector3(0, 0.048f, 0), new Vector3(0.045f, 0.03f, 0.01f), Quaternion.identity);
            var e = new MeshBuilder();
            foreach (int sx in new[] { -1, 1 })
                e.Ico(new Vector3(0.095f * sx, 0, 0), new Vector3(0.03f, 0.04f, 0.008f), 1, Pal.RobotEye, 0.7f, 0f, 0, null, Quaternion.Euler(0, 16 * sx, 0));
            Props.Spawn("Eyes", e, body, new Vector3(0, 0.31f, 0.274f), Quaternion.identity, MatLib.VLit, false, false);
            Sprout(body, new Vector3(0.03f, 0.535f, 0.02f), 1.25f, mat);
            rig.Body = body;

            // the spout IS the tool arm
            var a = new MeshBuilder();
            a.Cylinder(new Vector3(0, 0, -0.04f), 0.058f, 0.058f, 0.05f, 12, Quaternion.Euler(90, 0, 0), ZincDark);
            a.Cylinder(new Vector3(0, 0, 0.0f), 0.045f, 0.026f, 0.38f, 10, Quaternion.Euler(90, 0, 0), Zinc, ZincDark);
            a.Cylinder(new Vector3(0, 0, 0.18f), 0.04f, 0.04f, 0.018f, 10, Quaternion.Euler(90, 0, 0), Pal.Brass);
            a.Cylinder(new Vector3(0, 0, 0.37f), 0.026f, 0.054f, 0.04f, 14, Quaternion.Euler(90, 0, 0), Pal.Brass, Props.Lighten(Pal.Brass, 0.2f));
            var arm = Props.Spawn("Arm", a, body, new Vector3(0.235f, 0.19f, 0.11f), Quaternion.Euler(-28, 44, 0), mat, false).transform;
            Props.Child("ToolTip", arm, new Vector3(0, 0, 0.42f));
            rig.Arm = arm;
            var l = new MeshBuilder();
            l.Ico(Vector3.zero, Vector3.one * 0.048f, 1, Pal.Brass);
            l.Cylinder(new Vector3(0, -0.02f, 0), 0.034f, 0.032f, 0.08f, 8, Quaternion.Euler(180, 0, 0), ZincDark);
            l.Ico(new Vector3(0, -0.13f, 0.01f), new Vector3(0.05f, 0.052f, 0.048f), 1, Welly);
            Props.Spawn("ArmL", l, body, new Vector3(-0.3f, 0.28f, 0.03f), Quaternion.Euler(0, 0, -18), mat, false);
            rig.SleepBody = 10f; rig.SleepHead = 0f; rig.SleepArm = 55f; rig.SleepDrop = 0.04f;
        }
    }
}
