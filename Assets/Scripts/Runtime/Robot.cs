using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Procedural model of MossBot, a little garden-worker robot (1.2 m in Unity units, "거인화 트릭").
    /// Hierarchy: Model → LegL/LegR (hip pivots) · Body (hip pivot) → Head (neck pivot) → Eyes/Antenna/Sprout,
    /// Body → Arm (tool, right shoulder) / ArmL (glove, left shoulder) / WaterLevel (inside the back watering can) / Leds.
    /// </summary>
    public class RobotModel : MonoBehaviour
    {
        public Transform Body, Head, LegL, LegR, Arm, ArmL, ToolTip, Eyes, Antenna, Sprout, WaterLevel;
        public Renderer[] Leds;
        public Renderer AntennaLed;
        float blinkT = 3f, phase;
        public float Sleep;   // 0 awake .. 1 slumped (power save)
        /// <summary>Extra arm motion from the held tool (ToolHolder), layered on top of the aim / walk pose.</summary>
        public Quaternion ArmExtra = Quaternion.identity;
        public Vector3 ArmOffset;
        Quaternion armRot;
        Vector3 armBase;
        bool armInit;

        const float HipY = 0.40f, BodyY = 0.42f, NeckY = 0.355f;

        // garden-worker palette (kept local so the world palette stays untouched)
        static readonly Color Boot = new Color(0.36f, 0.5f, 0.3f), BootDark = new Color(0.24f, 0.34f, 0.21f);
        static readonly Color Apron = new Color(0.5f, 0.56f, 0.36f), ApronDark = new Color(0.4f, 0.45f, 0.28f);
        static readonly Color Leather = new Color(0.47f, 0.31f, 0.2f), LeatherDark = new Color(0.36f, 0.23f, 0.15f);
        static readonly Color Glove = new Color(0.93f, 0.55f, 0.3f);

        static Matrix4x4 TRS(Vector3 p, Quaternion r, Vector3 s) => Matrix4x4.TRS(p, r, s);

        public static RobotModel Build(Transform parent)
        {
            var root = new GameObject("Model");
            root.transform.SetParent(parent, false);
            root.layer = 8;
            var m = root.AddComponent<RobotModel>();
            Material mat = MatLib.VLitSpec;

            // ---------------------------------------------------------------- legs + garden boots
            for (int s = -1; s <= 1; s += 2)
            {
                var leg = new MeshBuilder();
                leg.Ico(Vector3.zero, Vector3.one * 0.065f, 1, Pal.IronDark);
                leg.Cylinder(new Vector3(0, -0.33f, 0), 0.05f, 0.046f, 0.31f, 8, Quaternion.identity, Pal.Iron);
                leg.Cylinder(new Vector3(0, -0.2f, 0), 0.062f, 0.062f, 0.024f, 8, Quaternion.identity, Pal.RobotDark);
                leg.Cylinder(new Vector3(0, -0.15f, 0), 0.058f, 0.058f, 0.02f, 8, Quaternion.identity, Pal.RobotDark);
                leg.ChamferBox(new Vector3(0, -0.245f, 0.045f), new Vector3(0.1f, 0.1f, 0.035f), 0.014f, Quaternion.Euler(-4, 0, 0), Pal.RobotShell);
                // boot: collar, shaft, rounded toe, chunky sole
                leg.Cylinder(new Vector3(0, -0.375f, 0), 0.078f, 0.084f, 0.06f, 10, Quaternion.identity, Props.Lighten(Boot, 0.08f));
                leg.ChamferBox(new Vector3(0, -0.36f, 0.03f), new Vector3(0.18f, 0.1f, 0.25f), 0.045f, Quaternion.identity, Boot, 0f, Props.Lighten(Boot, 0.1f));
                leg.Ico(new Vector3(0, -0.365f, 0.145f), new Vector3(0.092f, 0.062f, 0.085f), 1, Boot, 0f, 0f, 0,
                    d => d.y > 0.3f ? Props.Lighten(Boot, 0.12f) : Boot);
                leg.ChamferBox(new Vector3(0, -0.392f, 0.05f), new Vector3(0.2f, 0.028f, 0.33f), 0.012f, Quaternion.identity, BootDark);
                var lg = Props.Spawn(s < 0 ? "LegL" : "LegR", leg, root.transform, new Vector3(0.125f * s, HipY, 0), Quaternion.identity, mat, false);
                if (s < 0) m.LegL = lg.transform; else m.LegR = lg.transform;
            }

            // ---------------------------------------------------------------- body (torso, apron, belt, back can)
            var body = new MeshBuilder();
            const float zs = 0.85f;
            // pelvis
            body.Cylinder(new Vector3(0, -0.06f, 0), 0.15f, 0.17f, 0.1f, 10, Quaternion.identity, Pal.RobotDark);
            // barrel torso, narrower at the waist, rounded shoulders
            var torso = new MeshBuilder();
            var prof = new[]
            {
                new Vector2(0f, 0.02f), new Vector2(0.16f, 0.02f), new Vector2(0.2f, 0.07f), new Vector2(0.225f, 0.16f),
                new Vector2(0.22f, 0.24f), new Vector2(0.185f, 0.3f), new Vector2(0.1f, 0.33f), new Vector2(0f, 0.335f)
            };
            torso.Lathe(Vector3.zero, prof, 14, 0, 360, Pal.RobotShell, false,
                (sg, i) => i >= 5 ? Props.Lighten(Pal.RobotShell, 0.06f) : i == 0 ? Props.Darken(Pal.RobotShell, 0.08f) : Pal.Jit(Pal.RobotShell, 0.015f, Noise.Hash01(sg, i, 2, 2)));
            body.Add(torso, TRS(Vector3.zero, Quaternion.identity, new Vector3(1f, 1f, zs)));
            // collar + neck
            body.Cylinder(new Vector3(0, 0.315f, 0), 0.1f, 0.085f, 0.03f, 10, Quaternion.identity, Pal.RobotAccent);
            body.Cylinder(new Vector3(0, 0.33f, 0), 0.048f, 0.044f, 0.05f, 8, Quaternion.identity, Pal.IronDark);

            // apron bib + straps over the shoulders
            body.ChamferBox(new Vector3(0, 0.185f, 0.19f), new Vector3(0.27f, 0.2f, 0.028f), 0.02f, Quaternion.Euler(-5, 0, 0), Apron, 0f, Props.Lighten(Apron, 0.06f));
            body.ChamferBox(new Vector3(0, 0.215f, 0.207f), new Vector3(0.13f, 0.075f, 0.012f), 0.008f, Quaternion.Euler(-5, 0, 0), ApronDark);
            foreach (int sx in new[] { -1, 1 })
            {
                body.ChamferBox(new Vector3(0.115f * sx, 0.29f, 0.11f), new Vector3(0.04f, 0.018f, 0.16f), 0.006f, Quaternion.Euler(-28, 0, 0), Apron);
                body.ChamferBox(new Vector3(0.115f * sx, 0.31f, -0.04f), new Vector3(0.04f, 0.018f, 0.16f), 0.006f, Quaternion.Euler(20, 0, 0), Apron);
                body.Cylinder(new Vector3(0.115f * sx, 0.27f, 0.2f), 0.014f, 0.014f, 0.01f, 6, Quaternion.Euler(90 - 5, 0, 0), Pal.Brass);
            }
            // apron skirt, flaring out a little
            body.ChamferBox(new Vector3(0, -0.02f, 0.2f), new Vector3(0.34f, 0.18f, 0.026f), 0.02f, Quaternion.Euler(-9, 0, 0), Apron);
            body.ChamferBox(new Vector3(0, -0.1f, 0.214f), new Vector3(0.345f, 0.022f, 0.03f), 0.008f, Quaternion.Euler(-9, 0, 0), ApronDark);
            // front pocket with a mini trowel and a seed tag
            body.ChamferBox(new Vector3(0.075f, -0.03f, 0.219f), new Vector3(0.12f, 0.085f, 0.014f), 0.008f, Quaternion.Euler(-9, 0, 0), ApronDark);
            body.Cylinder(new Vector3(0.05f, -0.01f, 0.226f), 0.012f, 0.012f, 0.1f, 6, Quaternion.Euler(0, 0, 8), Pal.WoodLight);
            body.Box(new Vector3(0.04f, 0.115f, 0.226f), new Vector3(0.035f, 0.05f, 0.006f), Quaternion.Euler(0, 0, 8), Pal.Iron);
            body.Box(new Vector3(0.105f, 0.03f, 0.228f), new Vector3(0.03f, 0.045f, 0.004f), Quaternion.Euler(0, 0, -10), new Color(0.95f, 0.92f, 0.8f));
            // leather tool belt with a brass buckle and side pouches
            var belt = new MeshBuilder();
            belt.Cylinder(new Vector3(0, 0.035f, 0), 0.2f, 0.21f, 0.05f, 14, Quaternion.identity, Leather, LeatherDark);
            body.Add(belt, TRS(Vector3.zero, Quaternion.identity, new Vector3(1.04f, 1f, 1.08f)));
            body.ChamferBox(new Vector3(0, 0.06f, 0.226f), new Vector3(0.07f, 0.06f, 0.02f), 0.01f, Quaternion.identity, Pal.Brass);
            body.ChamferBox(new Vector3(0, 0.06f, 0.236f), new Vector3(0.035f, 0.03f, 0.01f), 0.005f, Quaternion.identity, LeatherDark);
            body.ChamferBox(new Vector3(-0.205f, 0.01f, 0.07f), new Vector3(0.07f, 0.1f, 0.11f), 0.02f, Quaternion.Euler(0, 20, 0), Leather, 0f, Props.Lighten(Leather, 0.08f));
            body.ChamferBox(new Vector3(-0.235f, 0.055f, 0.075f), new Vector3(0.025f, 0.035f, 0.1f), 0.008f, Quaternion.Euler(0, 20, 0), LeatherDark);
            body.Box(new Vector3(-0.2f, 0.085f, 0.06f), new Vector3(0.035f, 0.05f, 0.05f), Quaternion.Euler(0, 20, 10), new Color(0.98f, 0.85f, 0.45f));
            body.ChamferBox(new Vector3(0.21f, 0.0f, 0.03f), new Vector3(0.05f, 0.08f, 0.08f), 0.015f, Quaternion.Euler(0, -15, 0), Leather);
            // back: dark LED plate (right of the watering can)
            body.ChamferBox(new Vector3(0.12f, 0.165f, -0.155f), new Vector3(0.085f, 0.23f, 0.03f), 0.012f, Quaternion.Euler(0, 28, 0), Pal.RobotDark);
            // back: harness + watering can (glass body, brass rims, teal shoulder, spout with a rose)
            Vector3 can = new Vector3(-0.055f, 0.03f, -0.3f);
            body.ChamferBox(new Vector3(-0.055f, 0.18f, -0.2f), new Vector3(0.07f, 0.05f, 0.09f), 0.012f, Quaternion.identity, Leather);
            body.Cylinder(can + Vector3.up * 0.14f, 0.107f, 0.107f, 0.03f, 12, Quaternion.identity, Leather, LeatherDark);
            body.Cylinder(can - Vector3.up * 0.005f, 0.108f, 0.108f, 0.025f, 12, Quaternion.identity, Pal.Brass);
            body.Lathe(can + Vector3.up * 0.225f, new[] { new Vector2(0.104f, 0f), new Vector2(0.1f, 0.025f), new Vector2(0.06f, 0.06f), new Vector2(0.03f, 0.07f) }, 12, 0, 360, Pal.Teal);
            body.Cylinder(can + Vector3.up * 0.29f, 0.032f, 0.028f, 0.025f, 8, Quaternion.identity, Pal.Brass);
            var handle = new MeshBuilder();
            handle.Ring(Vector3.zero, 0.055f, 0.072f, 0.022f, 12, Pal.TealDark);
            body.Add(handle, TRS(can + new Vector3(0, 0.27f, -0.06f), Quaternion.Euler(0, 0, 90), Vector3.one));
            Quaternion spoutRot = Quaternion.Euler(-14, 0, 40);
            Vector3 spoutBase = can + new Vector3(-0.08f, 0.05f, 0);
            body.Cylinder(spoutBase, 0.026f, 0.017f, 0.27f, 8, spoutRot, Pal.Teal);
            Vector3 roseC = spoutBase + spoutRot * Vector3.up * 0.265f;
            body.Cylinder(roseC, 0.02f, 0.045f, 0.045f, 10, spoutRot, Pal.Brass, Props.Lighten(Pal.Brass, 0.15f));
            var bgo = Props.Spawn("Body", body, root.transform, new Vector3(0, BodyY, 0), Quaternion.identity, mat, false);
            m.Body = bgo.transform;

            // glass of the can + water level inside (SetWater scales it)
            var glass = new MeshBuilder();
            glass.Cylinder(Vector3.zero, 0.1f, 0.1f, 0.225f, 12, Quaternion.identity, Color.white);
            Props.Spawn("CanGlass", glass, m.Body, can, Quaternion.identity, MatLib.Glass, false, false);
            var wl = new MeshBuilder();
            wl.Cylinder(Vector3.zero, 0.088f, 0.088f, 0.215f, 12, Quaternion.identity, Pal.Water, Props.Lighten(Pal.Water, 0.2f), 0.12f);
            m.WaterLevel = Props.Spawn("WaterLevel", wl, m.Body, can + Vector3.up * 0.005f, Quaternion.identity, MatLib.VLitSpec, false, false).transform;

            // LEDs (diegetic battery): 5 segments bottom→top on the back plate
            m.Leds = new Renderer[5];
            var seg = new MeshBuilder();
            seg.ChamferBox(Vector3.zero, new Vector3(0.055f, 0.03f, 0.02f), 0.008f, Quaternion.identity, Color.white, 0.75f);
            for (int i = 0; i < 5; i++)
            {
                var sgo = Props.Spawn("Led" + i, seg, m.Body, new Vector3(0.12f, 0.075f + i * 0.045f, -0.17f), Quaternion.Euler(0, 28, 0), MatLib.VLit, false, false);
                m.Leds[i] = sgo.GetComponent<Renderer>();
            }

            // ---------------------------------------------------------------- head (separate, on a neck)
            var head = new MeshBuilder();
            // rounded, slightly wide head (soft low-poly ellipsoid) with a flat chin ring
            head.Ico(new Vector3(0, 0.15f, 0f), new Vector3(0.225f, 0.158f, 0.192f), 2, Pal.RobotShell, 0f, 0f, 0,
                d => d.y > 0.55f ? Props.Lighten(Pal.RobotShell, 0.07f) : d.y < -0.6f ? Props.Darken(Pal.RobotShell, 0.07f) : Pal.RobotShell);
            head.Cylinder(new Vector3(0, 0.0f, 0), 0.1f, 0.13f, 0.035f, 10, Quaternion.identity, Pal.RobotAccent);
            // dark face screen
            head.Ico(new Vector3(0, 0.142f, 0.142f), new Vector3(0.165f, 0.098f, 0.06f), 2, Pal.RobotDark, 0f, 0f, 0,
                d => d.y > 0.5f ? Props.Lighten(Pal.RobotDark, 0.08f) : Pal.RobotDark);
            // back of the head: vent slots + service bolt
            for (int v = 0; v < 3; v++)
                head.ChamferBox(new Vector3(0, 0.1f + v * 0.04f, -0.187f), new Vector3(0.13f - v * 0.015f, 0.014f, 0.03f), 0.006f, Quaternion.Euler(-10 + v * 8, 0, 0), Pal.RobotDark);
            head.Cylinder(new Vector3(0.1f, 0.2f, -0.168f), 0.02f, 0.02f, 0.02f, 6, Quaternion.Euler(-60, 0, 0), Pal.Brass);
            foreach (int sx in new[] { -1, 1 })
            {
                head.Cylinder(new Vector3(0.205f * sx, 0.14f, 0), 0.055f, 0.045f, 0.04f, 10, Quaternion.Euler(0, 0, -90 * sx), Pal.RobotAccent);
                head.Cylinder(new Vector3(0.24f * sx, 0.14f, 0), 0.022f, 0.022f, 0.012f, 6, Quaternion.Euler(0, 0, -90 * sx), Pal.Brass);
                head.Ico(new Vector3(0.118f * sx, 0.085f, 0.17f), new Vector3(0.026f, 0.017f, 0.008f), 1, new Color(0.98f, 0.6f, 0.6f), 0.15f);
            }
            // tiny terracotta pot on the head
            Props.Pot(head, new Vector3(0.04f, 0.285f, -0.04f), 0.085f, 0.05f, 0.07f, Pal.Terracotta, true);
            var hgo = Props.Spawn("Head", head, m.Body, new Vector3(0, NeckY, 0), Quaternion.identity, mat, false);
            m.Head = hgo.transform;

            var eyes = new MeshBuilder();
            foreach (int sx in new[] { -1, 1 })
                eyes.Ico(new Vector3(0.075f * sx, 0, 0), new Vector3(0.042f, 0.056f, 0.012f), 1, Pal.RobotEye, 0.7f);
            m.Eyes = Props.Spawn("Eyes", eyes, m.Head, new Vector3(0, 0.15f, 0.198f), Quaternion.identity, MatLib.VLit, false, false).transform;

            // sprout in the pot (wobbles)
            var sp = new MeshBuilder();
            sp.Cylinder(Vector3.zero, 0.011f, 0.008f, 0.11f, 5, Quaternion.Euler(0, 0, 6), Pal.LeafDark);
            Props.Leaf(sp, new Vector3(-0.01f, 0.1f, 0), Quaternion.Euler(-30, -80, 0), 0.12f, 0.07f, 0.025f, 3, (u, s) => s == 0 ? Pal.Grass3 : Pal.Grass);
            Props.Leaf(sp, new Vector3(-0.01f, 0.1f, 0), Quaternion.Euler(-35, 100, 0), 0.1f, 0.06f, 0.025f, 3, (u, s) => s == 0 ? Pal.Grass3 : Pal.Grass);
            m.Sprout = Props.Spawn("Sprout", sp, m.Head, new Vector3(0.04f, 0.355f, -0.04f), Quaternion.identity, mat, false, false).transform;

            // antenna (status LED)
            var ant = new MeshBuilder();
            ant.Cylinder(Vector3.zero, 0.013f, 0.01f, 0.16f, 5, Quaternion.identity, Pal.Iron);
            m.Antenna = Props.Spawn("Antenna", ant, m.Head, new Vector3(-0.13f, 0.26f, -0.07f), Quaternion.Euler(0, 0, 14), mat, false, false).transform;
            var tip = new MeshBuilder();
            tip.Ico(Vector3.zero, Vector3.one * 0.032f, 1, Color.white, 0.7f);
            m.AntennaLed = Props.Spawn("AntennaLed", tip, m.Antenna, new Vector3(0, 0.17f, 0), Quaternion.identity, MatLib.VLit, false, false).GetComponent<Renderer>();

            // ---------------------------------------------------------------- right arm: watering-nozzle multitool
            var arm = new MeshBuilder();
            arm.Ico(Vector3.zero, Vector3.one * 0.07f, 1, Pal.RobotAccent);
            arm.Cylinder(new Vector3(0, 0, 0.03f), 0.038f, 0.038f, 0.17f, 8, Quaternion.Euler(90, 0, 0), Pal.Iron);
            arm.Cylinder(new Vector3(0, 0, 0.195f), 0.054f, 0.054f, 0.03f, 8, Quaternion.Euler(90, 0, 0), Pal.IronDark);
            arm.Cylinder(new Vector3(0, 0, 0.225f), 0.042f, 0.05f, 0.13f, 8, Quaternion.Euler(90, 0, 0), Pal.Teal, Pal.TealDark);
            arm.Cylinder(new Vector3(0, 0, 0.355f), 0.058f, 0.03f, 0.07f, 8, Quaternion.Euler(90, 0, 0), Pal.Brass);
            arm.Cylinder(new Vector3(0, 0, 0.42f), 0.03f, 0.062f, 0.035f, 12, Quaternion.Euler(90, 0, 0), Pal.Brass, Props.Lighten(Pal.Brass, 0.2f));
            arm.Cylinder(new Vector3(0.045f, -0.05f, 0.24f), 0.012f, 0.012f, 0.09f, 6, Quaternion.Euler(90, 0, 0), Pal.Iron);    // small trowel blade mount
            arm.Box(new Vector3(0.045f, -0.06f, 0.34f), new Vector3(0.04f, 0.006f, 0.07f), Quaternion.identity, Pal.Iron);
            var armGo = Props.Spawn("Arm", arm, m.Body, new Vector3(0.255f, 0.23f, 0.0f), Quaternion.identity, mat, false);
            m.Arm = armGo.transform;
            var tt = new GameObject("ToolTip");
            tt.transform.SetParent(m.Arm, false);
            tt.transform.localPosition = new Vector3(0, 0, 0.47f);
            m.ToolTip = tt.transform;

            // ---------------------------------------------------------------- left arm: gloved hand
            var la = new MeshBuilder();
            la.Ico(Vector3.zero, Vector3.one * 0.065f, 1, Pal.RobotAccent);
            la.Cylinder(new Vector3(0, -0.02f, 0), 0.042f, 0.04f, 0.15f, 8, Quaternion.Euler(180, 0, 0), Pal.RobotShell);
            la.Ico(new Vector3(0, -0.18f, 0), Vector3.one * 0.045f, 0, Pal.IronDark);
            la.Cylinder(new Vector3(0, -0.19f, 0), 0.042f, 0.048f, 0.07f, 8, Quaternion.Euler(170, 0, 0), Glove);
            la.Ico(new Vector3(0, -0.29f, 0.015f), new Vector3(0.06f, 0.066f, 0.058f), 1, Glove, 0f, 0f, 0, d => d.y > 0.5f ? Props.Darken(Glove, 0.06f) : Glove);
            la.Ico(new Vector3(0.0f, -0.28f, 0.065f), new Vector3(0.022f, 0.03f, 0.022f), 1, Glove);
            var lag = Props.Spawn("ArmL", la, m.Body, new Vector3(-0.255f, 0.23f, 0.0f), Quaternion.Euler(0, 0, -10), mat, false);
            m.ArmL = lag.transform;

            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = 8;
            return m;
        }

        public void SetBattery(float frac, bool charging)
        {
            Color c = frac > 0.5f ? new Color(0.55f, 1f, 0.6f) : frac > Tuning.LowBattery ? new Color(1f, 0.85f, 0.35f) : new Color(1f, 0.45f, 0.3f);
            bool blink = frac <= Tuning.LowBattery && !charging;
            float on = blink ? (Mathf.Repeat(Time.time * 2.5f, 1f) < 0.55f ? 1f : 0.15f) : 1f;
            int lit = Mathf.CeilToInt(frac * 5f - 0.001f);
            float chargeWave = charging ? Mathf.Repeat(Time.time * 2f, 1f) * 5f : -1f;
            for (int i = 0; i < Leds.Length; i++)
            {
                bool l = i < lit || (charging && i <= chargeWave);
                Color k = l ? c * on : new Color(0.12f, 0.14f, 0.15f);
                if (Sleep > 0.5f) k = new Color(0.1f, 0.1f, 0.1f);
                MatLib.Tint(Leds[i], k);
            }
            MatLib.Tint(AntennaLed, Sleep > 0.5f ? new Color(0.15f, 0.15f, 0.15f) : (charging ? new Color(0.6f, 1f, 0.6f) : blink ? c * on : new Color(1f, 0.75f, 0.45f)));
        }

        public void SetWater(float frac)
        {
            if (WaterLevel != null) WaterLevel.localScale = new Vector3(1f, Mathf.Max(0.01f, frac), 1f);
        }

        public void Animate(float speed01, bool grounded, float dt, bool aiming)
        {
            phase += dt * (6f + speed01 * 8f) * (speed01 > 0.05f ? 1f : 0.3f);
            bool walking = speed01 > 0.05f && grounded;
            float bob = walking ? Mathf.Abs(Mathf.Sin(phase)) * 0.04f * speed01 : Mathf.Sin(phase * 0.5f) * 0.008f;
            float swing = walking ? Mathf.Sin(phase) * 30f * speed01 : 0f;
            if (!grounded) swing = 16f;
            LegL.localRotation = Quaternion.Euler(swing, 0, 0);
            LegR.localRotation = Quaternion.Euler(grounded ? -swing : -8f, 0, 0);
            float lean = speed01 * 7f;
            float slump = Sleep * 16f;
            Body.localPosition = new Vector3(0, BodyY + bob - Sleep * 0.08f, 0);
            Body.localRotation = Quaternion.Euler(lean + slump, 0, Mathf.Sin(phase * 0.5f) * 2f * speed01);
            // head: counter the lean a little, gentle idle nod, droops when asleep
            float nod = Mathf.Sin(phase * 0.5f) * (walking ? 2.5f : 1.5f);
            Head.localRotation = Quaternion.Euler(-lean * 0.6f + nod + Sleep * 24f, Mathf.Sin(phase * 0.23f) * 4f * (1f - speed01), -Mathf.Sin(phase * 0.5f) * 2f * speed01);
            Quaternion armTarget = aiming ? Quaternion.Euler(-8f, -6f, 0) : Quaternion.Euler(52f + Mathf.Sin(phase) * 12f * speed01 + Sleep * 25f, -8f, 0);
            if (!armInit) { armRot = Arm.localRotation; armBase = Arm.localPosition; armInit = true; }
            armRot = Quaternion.Slerp(armRot, armTarget, 1f - Mathf.Exp(-12f * dt));
            Arm.localRotation = armRot * ArmExtra;
            Arm.localPosition = armBase + ArmOffset;
            ArmL.localRotation = Quaternion.Euler(-swing * 0.7f + Sleep * 10f, 0, -10f - Sleep * 4f + (grounded ? 0f : -25f));
            Antenna.localRotation = Quaternion.Euler(Mathf.Sin(phase * 1.3f) * 8f * (0.3f + speed01), 0, 14f + Sleep * 30f);
            Sprout.localRotation = Quaternion.Euler(Mathf.Sin(phase * 1.1f) * 7f * (0.35f + speed01) + Sleep * 35f, 0, Mathf.Cos(phase * 0.9f) * 5f * (0.35f + speed01));
            // blink
            blinkT -= dt;
            float ey = 1f;
            if (blinkT < 0.12f) ey = Mathf.Abs(blinkT - 0.06f) / 0.06f;
            if (blinkT <= 0f) blinkT = Random.Range(2.5f, 5f);
            ey = Mathf.Lerp(ey, 0.15f, Sleep);
            Eyes.localScale = new Vector3(1f, Mathf.Max(0.1f, ey), 1f);
        }
    }

    public class RobotController : MonoBehaviour
    {
        public CharacterController CC;
        public RobotModel Model;
        public Vector3 Velocity;
        public bool Grounded;
        public bool Riding;
        public bool Sliding;
        float yaw, stepT;
        Vector3 groundNormal = Vector3.up;

        public static RobotController Create(Transform parent, Vector3 pos)
        {
            var go = new GameObject("MossBot");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.layer = 8;
            var cc = go.AddComponent<CharacterController>();
            cc.radius = 0.38f;
            cc.height = 1.15f;
            cc.center = new Vector3(0, 0.6f, 0);
            cc.slopeLimit = 26f;
            cc.stepOffset = 0.32f;
            cc.skinWidth = 0.04f;
            var r = go.AddComponent<RobotController>();
            r.CC = cc;
            r.Model = RobotModel.Build(go.transform);
            return r;
        }

        public float Yaw
        {
            get => yaw;
            set { yaw = value; transform.rotation = Quaternion.Euler(0, yaw, 0); }
        }

        public void Teleport(Vector3 p, float faceYaw)
        {
            CC.enabled = false;
            transform.position = p;
            CC.enabled = true;
            Velocity = Vector3.zero;
            Yaw = faceYaw;
        }

        /// <summary>One movement step. input = WASD, camYaw = camera yaw, faceCamera = while firing the tool.</summary>
        public void Tick(Vector2 input, float camYaw, bool jump, bool dash, bool faceCamera, float dt)
        {
            if (Riding || !CC.enabled) return;
            Quaternion camRot = Quaternion.Euler(0, camYaw, 0);
            Vector3 wish = camRot * new Vector3(input.x, 0, input.y);
            float speed = Tuning.WalkSpeed * (dash ? Tuning.DashMultiplier : 1f);

            // ground probe
            Grounded = CC.isGrounded;
            groundNormal = Vector3.up;
            if (Physics.SphereCast(transform.position + Vector3.up * 0.7f, 0.3f, Vector3.down, out RaycastHit hit, 0.75f, ~((1 << 8) | (1 << 2)), QueryTriggerInteraction.Ignore))
            {
                groundNormal = hit.normal;
                if (hit.distance < 0.5f) Grounded = Grounded || Velocity.y <= 0.1f;
            }
            float slope = Vector3.Angle(groundNormal, Vector3.up);
            Sliding = Grounded && slope > Tuning.RobotSlopeLimit && slope < 70f;

            Vector3 horiz = new Vector3(Velocity.x, 0, Velocity.z);
            Vector3 target = wish * speed;
            if (Sliding)
            {
                Vector3 down = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized;
                Vector3 downFlat = new Vector3(down.x, 0, down.z).normalized;
                float uphill = Vector3.Dot(target, -downFlat);
                if (uphill > 0f) target += downFlat * uphill;     // cannot walk up the gravel
                target += downFlat * 6.5f;
            }
            float accel = Grounded ? 14f : 4f;
            horiz = Vector3.MoveTowards(horiz, target, accel * speed * dt);
            Velocity.x = horiz.x;
            Velocity.z = horiz.z;

            if (Grounded && Velocity.y < 0f) Velocity.y = -2f;
            if (jump && Grounded && !Sliding)
            {
                Velocity.y = Mathf.Sqrt(2f * Tuning.Gravity * Tuning.JumpHeight);
                Grounded = false;
            }
            Velocity.y -= Tuning.Gravity * dt;
            CC.Move(Velocity * dt);
            if ((CC.collisionFlags & CollisionFlags.Above) != 0 && Velocity.y > 0f) Velocity.y = 0f;

            // facing
            if (faceCamera) yaw = Mathf.LerpAngle(yaw, camYaw, 1f - Mathf.Exp(-16f * dt));
            else if (horiz.sqrMagnitude > 0.2f)
                yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(horiz.x, horiz.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-12f * dt));
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            float s01 = Mathf.Clamp01(horiz.magnitude / (Tuning.WalkSpeed * Tuning.DashMultiplier));
            if (Grounded && s01 > 0.15f)
            {
                stepT -= dt * (1f + s01);
                if (stepT <= 0f) { stepT = 0.42f; AudioFX.I?.Step(); }
            }
            Model.Animate(Mathf.Clamp01(horiz.magnitude / Tuning.WalkSpeed), Grounded, dt, faceCamera);
        }
    }
}
