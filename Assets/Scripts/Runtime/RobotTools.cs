using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// The multitool's three heads, held on the robot's right arm (same look as the HUD tool icons):
    /// ① red horseshoe magnet ② brass watering rose ③ gold beam emitter with a wrench clamped on top.
    /// Swapping modes pops the new head in with a quick arm flick; while the button is held the arm gets a
    /// per-mode motion (magnet pull-back tremble + mint pull rings, spray recoil, repair jitter + sparks).
    /// Moves model.ToolTip to the head's tip, so the existing beam / spray effects start at the tool.
    /// Purely visual: no gameplay values are read or changed here.
    /// </summary>
    public class ToolHolder : MonoBehaviour
    {
        RobotModel m;
        Transform mount;
        readonly Transform[] heads = new Transform[4];
        readonly Vector3[] tips = new Vector3[4];
        Transform[] rings, sparks;
        Transform lens;
        int shown;
        float popT = 1f, useW, t, sparkT;
        const float MountZ = 0.44f, PopDur = 0.3f;

        static readonly Color Red = new Color(0.86f, 0.24f, 0.2f);
        static readonly Color Mint = new Color(0.35f, 0.9f, 0.75f);
        static readonly Color Gold = new Color(1f, 0.78f, 0.25f);
        static readonly Color Steel = new Color(0.85f, 0.86f, 0.84f);
        static readonly Color Slot = new Color(0.16f, 0.18f, 0.18f);

        public static ToolHolder Attach(RobotModel model)
        {
            var h = model.gameObject.AddComponent<ToolHolder>();
            h.m = model;
            h.Build();
            return h;
        }

        GameObject Spawn(string name, MeshBuilder mb, Transform parent, Vector3 pos, Material mat = null, Quaternion? rot = null, bool shadows = true)
        {
            var go = Props.Spawn(name, mb, parent, pos, rot ?? Quaternion.identity, mat ?? MatLib.VLitSpec, false, shadows);
            go.layer = 8;
            return go;
        }

        Transform Head(string name)
        {
            var go = new GameObject(name);
            go.layer = 8;
            go.transform.SetParent(mount, false);
            return go.transform;
        }

        void Build()
        {
            var mg = new GameObject("ToolMount");
            mg.layer = 8;
            mount = mg.transform;
            mount.SetParent(m.Arm, false);
            mount.localPosition = new Vector3(0, 0, MountZ);

            // ---- 1. horseshoe magnet, poles forward, U standing upright
            {
                var h = heads[1] = Head("Magnet");
                var hs = new MeshBuilder();
                const float R = 0.4f, top = 0.62f;
                int seg = 10;
                for (int i = 0; i < seg; i++)
                {
                    float a = Mathf.PI * (i + 0.5f) / seg;
                    Vector3 p = new Vector3(Mathf.Cos(a) * R, top - Mathf.Sin(a) * R, 0);
                    hs.ChamferBox(p, new Vector3(0.26f, R * Mathf.PI / seg + 0.03f, 0.26f), 0.03f, Quaternion.Euler(0, 0, 90f - a * Mathf.Rad2Deg), Red, 0f, Props.Lighten(Red, 0.08f));
                }
                foreach (float sx in new[] { -1f, 1f })
                {
                    hs.ChamferBox(new Vector3(sx * R, top + 0.2f, 0), new Vector3(0.26f, 0.42f, 0.26f), 0.03f, Quaternion.identity, Red, 0f, Props.Lighten(Red, 0.08f));
                    hs.ChamferBox(new Vector3(sx * R, top + 0.5f, 0), new Vector3(0.27f, 0.2f, 0.27f), 0.03f, Quaternion.identity, Pal.Cream, 0f, Props.Lighten(Pal.Cream, 0.1f));
                }
                var mb = new MeshBuilder();
                mb.Cylinder(new Vector3(0, 0, -0.03f), 0.052f, 0.052f, 0.07f, 10, Quaternion.Euler(90, 0, 0), Pal.IronDark, Pal.Iron);
                const float s = 0.25f;
                mb.Add(hs, Matrix4x4.TRS(new Vector3(0, 0, 0.03f - 0.08f * s), Quaternion.LookRotation(Vector3.right, Vector3.forward), Vector3.one * s));
                Spawn("MagnetMesh", mb, h, Vector3.zero);
                tips[1] = new Vector3(0, 0, 0.03f + 1.22f * s - 0.02f);
                // pull rings (shown while held), drift from ahead of the magnet into its poles
                rings = new Transform[3];
                for (int i = 0; i < 3; i++)
                {
                    var rg = new MeshBuilder();
                    rg.Ring(Vector3.zero, 0.085f, 0.11f, 0.018f, 18, Mint, 0.55f);
                    rings[i] = Spawn("PullRing", rg, h, tips[1], MatLib.VLit, Quaternion.Euler(90, 0, 0), false).transform;
                    rings[i].gameObject.SetActive(false);
                }
            }

            // ---- 2. watering rose (brass shower head) on a teal neck, red valve lever
            {
                var h = heads[2] = Head("Sprayer");
                var mb = new MeshBuilder();
                mb.Cylinder(new Vector3(0, 0, -0.02f), 0.046f, 0.05f, 0.09f, 10, Quaternion.Euler(90, 0, 0), Pal.Teal, Pal.TealDark);
                mb.Cylinder(new Vector3(0, 0, 0.07f), 0.05f, 0.105f, 0.1f, 14, Quaternion.Euler(90, 0, 0), Pal.Brass, Props.Lighten(Pal.Brass, 0.15f));
                mb.Cylinder(new Vector3(0, 0, 0.17f), 0.108f, 0.108f, 0.022f, 14, Quaternion.Euler(90, 0, 0), Props.Darken(Pal.Brass, 0.1f), Props.Lighten(Pal.Brass, 0.25f));
                mb.Ico(new Vector3(0, 0, 0.193f), new Vector3(0.016f, 0.016f, 0.008f), 0, Pal.IronDark);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI / 3f;
                    mb.Ico(new Vector3(Mathf.Cos(a) * 0.06f, Mathf.Sin(a) * 0.06f, 0.193f), new Vector3(0.014f, 0.014f, 0.008f), 0, Pal.IronDark);
                }
                mb.ChamferBox(new Vector3(0, 0.068f, 0.02f), new Vector3(0.026f, 0.05f, 0.07f), 0.008f, Quaternion.Euler(-20, 0, 0), Red);
                Spawn("SprayerMesh", mb, h, Vector3.zero);
                tips[2] = new Vector3(0, 0, 0.2f);
            }

            // ---- 3. beam emitter (iron barrel, brass coils, gold lens) + wrench clamped on top
            {
                var h = heads[3] = Head("Repair");
                var mb = new MeshBuilder();
                mb.Cylinder(new Vector3(0, 0, -0.02f), 0.052f, 0.046f, 0.2f, 10, Quaternion.Euler(90, 0, 0), Pal.IronDark, Pal.Iron);
                foreach (float z in new[] { 0.04f, 0.1f })
                    mb.Cylinder(new Vector3(0, 0, z), 0.062f, 0.062f, 0.024f, 12, Quaternion.Euler(90, 0, 0), Pal.Brass, Props.Lighten(Pal.Brass, 0.2f));
                mb.Cylinder(new Vector3(0, 0, 0.165f), 0.05f, 0.058f, 0.025f, 12, Quaternion.Euler(90, 0, 0), Pal.Brass);
                // wrench lying on top, open jaw forward
                mb.ChamferBox(new Vector3(0, 0.074f, 0.07f), new Vector3(0.04f, 0.026f, 0.2f), 0.008f, Quaternion.identity, Steel);
                mb.Cylinder(new Vector3(0, 0.061f, 0.2f), 0.064f, 0.064f, 0.026f, 12, Quaternion.identity, Steel, Props.Lighten(Steel, 0.08f));
                mb.Box(new Vector3(0, 0.074f, 0.245f), new Vector3(0.05f, 0.03f, 0.07f), Quaternion.identity, Slot);
                mb.Cylinder(new Vector3(0, 0.061f, -0.04f), 0.042f, 0.042f, 0.026f, 10, Quaternion.identity, Steel, Props.Lighten(Steel, 0.08f));
                mb.Cylinder(new Vector3(0, 0.0605f, -0.04f), 0.018f, 0.018f, 0.027f, 8, Quaternion.identity, Slot);
                mb.Box(new Vector3(0, 0.054f, 0.02f), new Vector3(0.06f, 0.02f, 0.03f), Quaternion.identity, Pal.Brass);   // clamp
                Spawn("RepairMesh", mb, h, Vector3.zero);
                var lm = new MeshBuilder();
                lm.Ico(Vector3.zero, Vector3.one * 0.04f, 1, Gold, 0.55f);
                lens = Spawn("Lens", lm, h, new Vector3(0, 0, 0.198f), MatLib.VLit, null, false).transform;
                tips[3] = new Vector3(0, 0, 0.22f);
                sparks = new Transform[5];
                for (int i = 0; i < sparks.Length; i++)
                {
                    var sm = new MeshBuilder();
                    sm.Ico(Vector3.zero, Vector3.one * (i % 2 == 0 ? 0.018f : 0.013f), 0, i % 2 == 0 ? Gold : Color.Lerp(Gold, Color.white, 0.6f), 0.95f);
                    sparks[i] = Spawn("Spark", sm, h, tips[3], MatLib.VLit, null, false).transform;
                    sparks[i].gameObject.SetActive(false);
                }
            }

            for (int i = 1; i <= 3; i++) heads[i].gameObject.SetActive(false);
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.9f, c3 = c1 + 1f;
            x = Mathf.Clamp01(x) - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        /// <summary>Called by MultiTool every frame it ticks. held = fire button down; working = a beam / spray is actually running.</summary>
        public void Tick(int mode, bool held, bool working, float dt)
        {
            t += dt;
            mode = Mathf.Clamp(mode, 1, 3);
            if (mode != shown)
            {
                for (int i = 1; i <= 3; i++) heads[i].gameObject.SetActive(i == mode);
                bool first = shown == 0;
                shown = mode;
                popT = first ? 1f : 0f;
            }
            popT = Mathf.Min(1f, popT + dt / PopDur);
            float sc = popT >= 1f ? 1f : Mathf.Max(0.01f, EaseOutBack(popT));
            heads[shown].localScale = Vector3.one * sc;

            useW = Mathf.MoveTowards(useW, held ? 1f : 0f, dt * 7f);
            float idle = 1f - useW;

            // arm motion layered on top of RobotModel's aim / walk pose
            float flick = popT < 1f ? Mathf.Sin(popT * Mathf.PI) : 0f;
            // held slightly out to the right so the head reads beside the body from the follow camera
            Vector3 eul = new Vector3(-26f * flick + (-20f + Mathf.Sin(t * 1.8f) * 3f) * idle, 20f * idle + 12f * useW, 10f * flick);
            Vector3 off = Vector3.zero;
            float n1 = Mathf.PerlinNoise(t * 22f, 0.3f) - 0.5f, n2 = Mathf.PerlinNoise(0.7f, t * 22f) - 0.5f;
            if (shown == 1)
            {
                // braced pull: elbow back, fine tremble
                off = new Vector3(n2 * 0.008f, n1 * 0.008f, -0.035f) * useW;
                eul += new Vector3(-4f + n1 * 3f, n2 * 3f, 0f) * useW;
            }
            else if (shown == 2)
            {
                // spray recoil: small kick back + muzzle rise pulsing
                float kick = Mathf.Abs(Mathf.Sin(t * 19f));
                off = new Vector3(0f, 0.004f * kick, -0.018f - 0.016f * kick) * useW;
                eul += new Vector3(-2.5f * kick, 0f, 0f) * useW;
            }
            else
            {
                // repair: steady hold with a nervous jitter
                off = new Vector3(n1 * 0.006f, n2 * 0.006f, -0.012f) * useW;
                eul += new Vector3(n1 * 2.4f, n2 * 2.4f, n1 * 3f) * useW;
            }
            m.ArmExtra = Quaternion.Euler(eul);
            m.ArmOffset = off;

            // effects start at the held tool
            m.ToolTip.localPosition = mount.localPosition + tips[shown] * sc;

            bool ringsOn = shown == 1 && useW > 0.05f;
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i].gameObject.SetActive(ringsOn);
                if (!ringsOn) continue;
                float u = Mathf.Repeat(t * 1.7f + i / 3f, 1f);           // 0 far → 1 at the poles
                rings[i].localPosition = tips[1] + new Vector3(0, 0, 0.3f * (1f - u));
                float rs = Mathf.Lerp(1.35f, 0.5f, u) * useW;
                rings[i].localScale = new Vector3(rs, 1f, rs);
            }

            bool sparkOn = shown == 3 && useW > 0.05f;
            lens.localScale = Vector3.one * (sparkOn ? 1.1f + 0.45f * Mathf.Abs(Mathf.Sin(t * 23f)) : 1f);
            sparkT -= dt;
            bool reroll = sparkT <= 0f;
            if (reroll) sparkT = 0.05f;
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i].gameObject.SetActive(sparkOn && (working || i < 3));
                if (sparkOn && reroll)
                    sparks[i].localPosition = tips[3] + new Vector3(Random.Range(-0.07f, 0.07f), Random.Range(-0.05f, 0.09f), Random.Range(0f, 0.1f));
            }
        }

        /// <summary>Tool not ticking (riding etc.): relax the arm, hide the effects.</summary>
        public void Relax()
        {
            useW = 0f;
            if (m != null) { m.ArmExtra = Quaternion.identity; m.ArmOffset = Vector3.zero; }
            if (rings != null) foreach (var r in rings) r.gameObject.SetActive(false);
            if (sparks != null) foreach (var s in sparks) s.gameObject.SetActive(false);
        }
    }
}
