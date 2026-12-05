using UnityEngine;

namespace MossBot
{
    /// <summary>Leaf boat meshes (local space: +Z = bow, origin = keel bottom centre).</summary>
    public static class BoatMeshes
    {
        public static readonly Color LeafA = new Color(0.43f, 0.69f, 0.3f);
        public static readonly Color LeafB = new Color(0.33f, 0.58f, 0.25f);
        public static readonly Color Vein = new Color(0.8f, 0.85f, 0.48f);
        public static readonly Vector3 ArmTip = new Vector3(2.15f, 2.15f, -0.75f);
        const float Z0 = -2.25f, Z1 = 2.45f;

        static float Rim(float u) => 0.92f + 0.5f * Mathf.Pow(Mathf.Max(0f, (u - 0.62f) / 0.38f), 2f)
                                           + 0.18f * Mathf.Pow(Mathf.Max(0f, (0.22f - u) / 0.22f), 2f);

        static Vector3 HullP(int i, int j, int n, int m, float shrink, float lift)
        {
            float u = i / (float)n;
            float z = Mathf.Lerp(Z0, Z1, u);
            float sinU = Mathf.Sin(Mathf.PI * Mathf.Clamp(u, 0f, 1f));
            float w = 1.22f * Mathf.Pow(sinU, 0.72f) * shrink;
            float th = Mathf.PI * j / m;
            float rim = Rim(u);
            float depth = (rim - 0.14f) * Mathf.Pow(sinU, 0.45f) * shrink;
            return new Vector3(-Mathf.Cos(th) * w, rim - Mathf.Sin(th) * depth + lift, z);
        }

        public static void LeafHull(MeshBuilder mb)
        {
            const int n = 16, m = 8;
            for (int i = 0; i < n; i++)
            for (int j = 0; j < m; j++)
            {
                float u = (i + 0.5f) / n;
                float axisY = Rim(u);
                // outer
                Vector3 a = HullP(i, j, n, m, 1f, 0f), b = HullP(i + 1, j, n, m, 1f, 0f), c = HullP(i + 1, j + 1, n, m, 1f, 0f), d = HullP(i, j + 1, n, m, 1f, 0f);
                Vector3 fc = (a + b + c + d) * 0.25f;
                Vector3 axis = new Vector3(0, axisY + 0.4f, fc.z);
                float keel = Mathf.Abs(j - m * 0.5f + 0.5f) / (m * 0.5f);
                Color oc = Color.Lerp(LeafB, LeafA, keel);
                oc = Pal.Jit(oc, 0.035f, Noise.Hash01(i, j, 3, 41));
                mb.Quad(a, b, c, d, MeshBuilder.Col(oc), axis);
                // inner (slightly smaller, lifted): lighter with a central vein and side veins
                Vector3 ai = HullP(i, j, n, m, 0.9f, 0.05f), bi = HullP(i + 1, j, n, m, 0.9f, 0.05f), ci = HullP(i + 1, j + 1, n, m, 0.9f, 0.05f), di = HullP(i, j + 1, n, m, 0.9f, 0.05f);
                Vector3 fci = (ai + bi + ci + di) * 0.25f;
                Color ic = Props.Lighten(LeafA, 0.08f);
                bool mid = j == m / 2 - 1 || j == m / 2;
                bool side = (i % 3 == 1) && !mid;
                if (mid) ic = Vein;
                else if (side) ic = Color.Lerp(ic, Vein, 0.45f);
                ic = Pal.Jit(ic, 0.03f, Noise.Hash01(i, j, 5, 41));
                Vector3 outward = fci - new Vector3(0, axisY + 0.4f, fci.z);
                mb.Quad(ai, bi, ci, di, MeshBuilder.Col(ic), fci + outward.normalized);
            }
            // rim edge strips joining outer and inner on both sides
            for (int i = 0; i < n; i++)
            foreach (int j in new[] { 0, m })
            {
                Vector3 a = HullP(i, j, n, m, 1f, 0f), b = HullP(i + 1, j, n, m, 1f, 0f);
                Vector3 ai = HullP(i, j, n, m, 0.9f, 0.05f), bi = HullP(i + 1, j, n, m, 0.9f, 0.05f);
                mb.Quad(a, b, bi, ai, MeshBuilder.Col(new Color(0.72f, 0.78f, 0.38f)), (a + b) * 0.5f + Vector3.down * 2f);
            }
        }

        public static void Deck(MeshBuilder mb)
        {
            // cork seat + backrest
            Color cork = new Color(0.78f, 0.6f, 0.4f);
            mb.ChamferBox(new Vector3(0, 0.45f, 0.55f), new Vector3(0.95f, 0.26f, 0.7f), 0.08f, Quaternion.identity, cork, 0f, Props.Lighten(cork, 0.08f));
            mb.ChamferBox(new Vector3(0, 0.82f, 0.22f), new Vector3(0.9f, 0.55f, 0.12f), 0.05f, Quaternion.identity, Pal.RobotAccent);
            // cargo floor: plank slats
            for (int k = 0; k < 4; k++)
                mb.ChamferBox(new Vector3(0, 0.3f, -0.55f - k * 0.42f), new Vector3(1.25f - k * 0.12f, 0.08f, 0.36f), 0.03f, Quaternion.identity, k % 2 == 0 ? Pal.WoodLight : Pal.Wood);
            // tin-can outboard motor at the stern
            mb.Cylinder(new Vector3(0, 0.95f, -2.05f), 0.32f, 0.32f, 0.62f, 10, Quaternion.identity, new Color(0.72f, 0.76f, 0.78f), Props.Lighten(new Color(0.72f, 0.76f, 0.78f), 0.1f));
            for (int k = 0; k < 3; k++)
                mb.Cylinder(new Vector3(0, 1.0f + k * 0.2f, -2.05f), 0.335f, 0.335f, 0.04f, 10, Quaternion.identity, new Color(0.6f, 0.64f, 0.66f));
            mb.Box(new Vector3(0, 0.6f, -2.42f), new Vector3(0.16f, 0.75f, 0.16f), Quaternion.identity, Pal.IronDark);
            mb.Cylinder(new Vector3(0, 0.42f, -2.42f), 0.11f, 0.11f, 0.32f, 8, Quaternion.Euler(90, 0, 0), Pal.Iron);
            // tiller
            mb.Cylinder(new Vector3(0, 1.4f, -2.05f), 0.04f, 0.04f, 0.9f, 6, Quaternion.Euler(-70, 0, 0), Pal.WoodDark);
            mb.ChamferBox(new Vector3(0, 1.72f, -1.22f), new Vector3(0.12f, 0.12f, 0.22f), 0.03f, Quaternion.identity, Pal.RobotAccent);
            // twig mast with a little pennant
            mb.Cylinder(new Vector3(0.55f, 0.35f, 1.35f), 0.05f, 0.035f, 2.4f, 6, Quaternion.Euler(0, 0, -4), Pal.WoodDark);
            Vector3 top = new Vector3(0.55f - 0.17f, 2.7f, 1.35f);
            mb.TriDouble(top, top + Vector3.down * 0.5f, top + new Vector3(0, -0.25f, -0.75f), MeshBuilder.Col(Pal.RobotAccent));
            // bow light
            mb.Ico(new Vector3(0, 1.38f, 2.32f), new Vector3(0.14f, 0.14f, 0.12f), 1, new Color(1f, 0.9f, 0.6f), 0.6f);
            // axles for the land wheels
            mb.Box(new Vector3(0, 0.3f, 1.05f), new Vector3(1.75f, 0.08f, 0.08f), Quaternion.identity, Pal.IronDark);
            mb.Box(new Vector3(0, 0.3f, -1.05f), new Vector3(1.75f, 0.08f, 0.08f), Quaternion.identity, Pal.IronDark);
        }

        public static void Propeller(MeshBuilder mb)
        {
            mb.Ico(Vector3.zero, new Vector3(0.08f, 0.08f, 0.1f), 1, Pal.Brass);
            for (int k = 0; k < 3; k++)
            {
                Quaternion q = Quaternion.Euler(0, 0, k * 120f);
                mb.Box(q * new Vector3(0, 0.17f, 0), new Vector3(0.12f, 0.3f, 0.03f), q * Quaternion.Euler(0, 25f, 0), Pal.Brass);
            }
        }

        public static void WinchArm(MeshBuilder mb)
        {
            Color yel = new Color(0.93f, 0.72f, 0.26f);
            // post on the starboard side + spool
            mb.Cylinder(new Vector3(0.72f, 0.4f, -0.75f), 0.1f, 0.09f, 1.85f, 8, Quaternion.identity, Pal.IronDark);
            mb.Cylinder(new Vector3(0.6f, 1.05f, -0.75f), 0.2f, 0.2f, 0.3f, 10, Quaternion.Euler(0, 0, -90), yel);
            mb.Cylinder(new Vector3(0.88f, 1.05f, -0.75f), 0.07f, 0.07f, 0.25f, 6, Quaternion.Euler(0, 0, -90), Pal.Iron);
            // boom out over the water
            Vector3 a = new Vector3(0.72f, 2.2f, -0.75f), b = ArmTip + Vector3.up * 0.05f;
            Vector3 dir = b - a;
            mb.Cylinder(a, 0.07f, 0.06f, dir.magnitude, 6, Quaternion.FromToRotation(Vector3.up, dir), yel);
            mb.Cylinder(ArmTip + new Vector3(0, 0.05f, -0.07f), 0.12f, 0.12f, 0.14f, 10, Quaternion.Euler(90, 0, 0), Pal.Iron);
        }

        public static void Claw(MeshBuilder mb)
        {
            mb.Cylinder(new Vector3(0, -0.2f, 0), 0.14f, 0.12f, 0.22f, 8, Quaternion.identity, new Color(0.93f, 0.72f, 0.26f));
            for (int k = 0; k < 3; k++)
            {
                Quaternion q = Quaternion.Euler(0, k * 120f, 0);
                mb.Box(q * new Vector3(0, -0.34f, 0.13f), new Vector3(0.06f, 0.32f, 0.06f), q * Quaternion.Euler(-25f, 0, 0), Pal.IronDark);
                mb.Box(q * new Vector3(0, -0.52f, 0.12f), new Vector3(0.06f, 0.18f, 0.06f), q * Quaternion.Euler(30f, 0, 0), Pal.IronDark);
            }
        }
    }

    /// <summary>Zone 3 props: giant glass watering can, fallen tin cans, pump, filter, kiosk, pond life.</summary>
    public static class Z3Meshes
    {
        public static readonly Color Tin = new Color(0.66f, 0.71f, 0.72f);
        public static readonly Color TinDark = new Color(0.5f, 0.55f, 0.56f);
        public static readonly Color Verdigris = new Color(0.45f, 0.66f, 0.58f);
        public static readonly Color PumpGreen = new Color(0.27f, 0.47f, 0.4f);
        public static readonly Color Amber = new Color(0.95f, 0.62f, 0.2f);

        /// <summary>Giant glass watering-can body: open panel gap of gapDeg centred on lathe angle gapCenter (0 = local +X). Height ~7.</summary>
        public static void GlassCanBody(MeshBuilder glass, MeshBuilder metal, float gapCenter, float gapDeg)
        {
            var prof = new[] { new Vector2(3.5f, 0.15f), new Vector2(3.8f, 1.6f), new Vector2(3.85f, 4.2f), new Vector2(3.55f, 6.1f), new Vector2(3.0f, 6.9f) };
            float g0 = gapCenter + gapDeg * 0.5f, g1 = gapCenter + 360f - gapDeg * 0.5f;
            glass.Lathe(Vector3.zero, prof, 16, g0, g1, Pal.Glass);
            glass.Lathe(Vector3.zero, prof, 16, g0, g1, Pal.GlassDeep, true);
            // top dome with a round filler hole
            var dome = new[] { new Vector2(3.0f, 6.9f), new Vector2(2.2f, 7.25f), new Vector2(1.3f, 7.4f) };
            glass.Lathe(Vector3.zero, dome, 16, 0f, 360f, Pal.Glass);
            // brass bands, base rim and filler collar (metal)
            foreach (float y in new[] { 0.05f, 3.0f })
            {
                float r = y < 1f ? 3.56f : 3.9f;
                metal.Lathe(new Vector3(0, y, 0), new[] { new Vector2(r, 0), new Vector2(r, 0.3f) }, 16, g0, g1, Pal.Brass);
            }
            metal.Ring(new Vector3(0, 7.35f, 0), 1.05f, 1.4f, 0.4f, 14, Pal.Brass);
            // broken panel edges: jagged glass teeth either side of the gap
            var rng = new Rng(77);
            foreach (float a in new[] { g0, g1 })
            {
                float t = a * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                for (int k = 0; k < 4; k++)
                {
                    float y0 = 0.6f + k * 1.5f;
                    Vector3 p = d * 3.82f + Vector3.up * y0;
                    Vector3 tang = new Vector3(-d.z, 0, d.x) * (a == g0 ? -1f : 1f);
                    glass.TriDouble(p, p + Vector3.up * rng.R(0.8f, 1.3f), p + tang * rng.R(0.5f, 0.9f) + Vector3.up * rng.R(0.2f, 0.7f), MeshBuilder.Col(Pal.Glass));
                }
            }
        }

        /// <summary>Big curved handle on the back (local -Z) and the long spout toward local +Z, rising.</summary>
        public static void GlassCanHandleSpout(MeshBuilder metal, MeshBuilder glass, out Vector3 roseTip)
        {
            // handle arc (brass tube)
            Vector3 prev = Vector3.zero;
            for (int k = 0; k <= 10; k++)
            {
                float t = k / 10f * Mathf.PI;
                Vector3 p = new Vector3(0, 1.6f + (1f - Mathf.Cos(t)) * 2.6f, -3.7f - Mathf.Sin(t) * 2.3f);
                if (k > 0)
                {
                    Vector3 d = p - prev;
                    metal.Cylinder(prev, 0.32f, 0.32f, d.magnitude, 8, Quaternion.FromToRotation(Vector3.up, d), Pal.Brass);
                }
                prev = p;
            }
            // spout: glass tube from low on the body rising forward
            Vector3 s0 = new Vector3(0, 1.2f, 3.4f);
            Vector3 dir = new Vector3(0, Mathf.Sin(34f * Mathf.Deg2Rad), Mathf.Cos(34f * Mathf.Deg2Rad));
            float len = 7.2f;
            glass.Cylinder(s0, 0.85f, 0.42f, len, 10, Quaternion.FromToRotation(Vector3.up, dir), Pal.Glass, null, 0f, 0f, false);
            metal.Cylinder(s0 + dir * 0.1f, 0.92f, 0.9f, 0.35f, 10, Quaternion.FromToRotation(Vector3.up, dir), Pal.Brass);
            Vector3 tip = s0 + dir * len;
            // brass rose (sprinkler head) pointing down-forward with holes
            Vector3 rdir = new Vector3(0, -0.55f, 0.84f).normalized;
            metal.Cylinder(tip - rdir * 0.2f, 0.45f, 1.0f, 0.7f, 12, Quaternion.FromToRotation(Vector3.up, rdir), Pal.Brass, Props.Lighten(Pal.Brass, 0.12f));
            Vector3 face = tip + rdir * 0.5f;
            for (int k = 0; k < 7; k++)
            {
                float a = k / 7f * Mathf.PI * 2f;
                Vector3 off = Quaternion.FromToRotation(Vector3.up, rdir) * new Vector3(Mathf.Cos(a) * 0.55f, 0.02f, Mathf.Sin(a) * 0.55f);
                metal.Ico(face + off, Vector3.one * 0.09f, 0, Pal.RobotDark);
            }
            roseTip = face;
        }

        /// <summary>Fallen tin watering can lying along local +Z (length ~6.4, radius 1.6); open ends at both sides.</summary>
        public static void FallenCan(MeshBuilder mb, Rng rng, bool dented)
        {
            const int seg = 14;
            float r = 1.65f, len = 6.4f;
            for (int k = 0; k < seg; k++)
            {
                float a0 = k / (float)seg * Mathf.PI * 2f, a1 = (k + 1) / (float)seg * Mathf.PI * 2f;
                for (int s = 0; s < 4; s++)
                {
                    float z0 = -len * 0.5f + s * len / 4f, z1 = z0 + len / 4f;
                    float dent0 = dented && s == 2 && k == 3 ? 0.35f : 0f;
                    Vector3 A = new Vector3(Mathf.Cos(a0) * (r - dent0), r + Mathf.Sin(a0) * (r - dent0), z0);
                    Vector3 B = new Vector3(Mathf.Cos(a1) * r, r + Mathf.Sin(a1) * r, z0);
                    Vector3 C = new Vector3(Mathf.Cos(a1) * r, r + Mathf.Sin(a1) * r, z1);
                    Vector3 D = new Vector3(Mathf.Cos(a0) * r, r + Mathf.Sin(a0) * r, z1);
                    Color c = Pal.Jit(Tin, 0.05f, Noise.Hash01(k, s, 1, 9));
                    if (Mathf.Sin(a0) < -0.6f) c = Color.Lerp(c, Pal.Rust, 0.5f);           // rusty underside
                    else if (s == 0 || s == 3) c = Color.Lerp(c, Verdigris, 0.25f);
                    mb.Quad(A, B, C, D, MeshBuilder.Col(c), new Vector3(0, r, (z0 + z1) * 0.5f));
                    mb.Quad(A, B, C, D, MeshBuilder.Col(Props.Darken(c, 0.35f)), new Vector3(0, r, (z0 + z1) * 0.5f) + (A + C - 2f * new Vector3(0, r, (z0 + z1) * 0.5f)) * 2f);
                }
            }
            // rolled rims
            foreach (float z in new[] { -len * 0.5f, len * 0.5f - 0.25f })
                mb.Cylinder(new Vector3(0, r, z), r + 0.08f, r + 0.08f, 0.25f, seg, Quaternion.Euler(90, 0, 0), Props.Darken(Tin, 0.1f), null, 0f, 0f, false);
            // handle on top
            for (int k = 0; k < 6; k++)
            {
                float t0 = k / 6f * Mathf.PI, t1 = (k + 1) / 6f * Mathf.PI;
                Vector3 p0 = new Vector3(0, 2f * r + Mathf.Sin(t0) * 1.0f, -1.6f + (1f - Mathf.Cos(t0)) * 1.6f);
                Vector3 p1 = new Vector3(0, 2f * r + Mathf.Sin(t1) * 1.0f, -1.6f + (1f - Mathf.Cos(t1)) * 1.6f);
                mb.Cylinder(p0, 0.14f, 0.14f, (p1 - p0).magnitude, 6, Quaternion.FromToRotation(Vector3.up, p1 - p0), TinDark);
            }
            // a riveted seam stripe along the side
            for (int k = 0; k < 7; k++)
                mb.Ico(new Vector3(r * 0.98f, r + 0.3f, -2.6f + k * 0.85f), Vector3.one * 0.07f, 0, TinDark);
        }

        /// <summary>Mud/leaf/twig plug filling a can mouth (local origin = plug centre on the ground).</summary>
        public static void Clog(MeshBuilder mb, Rng rng)
        {
            Color mud = new Color(0.36f, 0.3f, 0.22f);
            mb.Ico(new Vector3(0, 1.3f, 0), new Vector3(1.45f, 1.3f, 0.6f), 1, mud, 0f, 0.12f, 5);
            for (int i = 0; i < 7; i++)
                Props.Leaf(mb, new Vector3(rng.R(-1f, 1f), rng.R(0.6f, 2.2f), 0.45f), Quaternion.Euler(rng.R(-40, 40), rng.R(-60, 60), rng.R(0, 360)),
                    rng.R(0.9f, 1.5f), 0.45f, 0.1f, 4, (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            for (int i = 0; i < 4; i++)
                mb.Cylinder(new Vector3(rng.R(-1f, 1f), rng.R(0.5f, 2f), 0.3f), 0.06f, 0.04f, rng.R(1.2f, 2f), 5,
                    Quaternion.Euler(rng.R(60, 120), 0, rng.R(0, 180)), Pal.WoodDark);
        }

        /// <summary>Cast-iron pond pump (~6.5 tall): plinth, cylinder, dome, flywheel bracket, outlet goose-neck.</summary>
        public static void PumpBody(MeshBuilder mb, bool fixedPaint)
        {
            Color body = fixedPaint ? PumpGreen : new Color(0.42f, 0.38f, 0.33f);
            Color trim = fixedPaint ? Pal.Brass : Pal.RustDark;
            mb.ChamferBox(new Vector3(0, 0.4f, 0), new Vector3(3.6f, 0.8f, 3.6f), 0.15f, Quaternion.identity, Pal.StoneDark, 0f, Pal.Stone);
            mb.Cylinder(new Vector3(0, 0.8f, 0), 1.35f, 1.2f, 0.5f, 12, Quaternion.identity, trim);
            mb.Cylinder(new Vector3(0, 1.3f, 0), 1.1f, 1.0f, 2.9f, 12, Quaternion.identity, body, Props.Lighten(body, 0.08f));
            foreach (float y in new[] { 1.6f, 2.8f, 4.0f })
                mb.Cylinder(new Vector3(0, y, 0), 1.15f, 1.15f, 0.16f, 12, Quaternion.identity, trim);
            mb.Lathe(new Vector3(0, 4.2f, 0), new[] { new Vector2(1.05f, 0), new Vector2(0.85f, 0.55f), new Vector2(0.4f, 0.85f), new Vector2(0.15f, 0.95f) }, 12, 0, 360, body);
            mb.Ico(new Vector3(0, 5.25f, 0), Vector3.one * 0.22f, 1, trim);
            // goose-neck outlet over the side (+X)
            Vector3 p0 = new Vector3(0.9f, 3.4f, 0);
            Vector3 prev = p0;
            for (int k = 1; k <= 6; k++)
            {
                float t = k / 6f * Mathf.PI * 0.75f;
                Vector3 p = p0 + new Vector3(Mathf.Sin(t) * 1.4f, (1f - Mathf.Cos(t)) * 0.8f - (k > 4 ? (k - 4) * 0.4f : 0f), 0);
                mb.Cylinder(prev, 0.32f, 0.32f, (p - prev).magnitude + 0.05f, 10, Quaternion.FromToRotation(Vector3.up, p - prev), body);
                prev = p;
            }
            mb.Cylinder(prev, 0.42f, 0.42f, 0.18f, 10, Quaternion.FromToRotation(Vector3.up, new Vector3(0.5f, -1f, 0)), trim);
            // bracket for the flywheel on -Z side
            mb.ChamferBox(new Vector3(0, 2.6f, -1.3f), new Vector3(0.5f, 0.5f, 0.9f), 0.06f, Quaternion.identity, Pal.IronDark);
            // pressure gauge
            mb.Cylinder(new Vector3(-0.75f, 3.3f, 0.75f), 0.3f, 0.3f, 0.1f, 12, Quaternion.Euler(90, -45, 0), Pal.Cream, Pal.Cream);
            // intake pipe down into the water (-X)
            mb.Cylinder(new Vector3(-1.0f, 1.3f, 0), 0.3f, 0.3f, 1.4f, 8, Quaternion.Euler(0, 0, 90), body);
            mb.Cylinder(new Vector3(-2.3f, -1.2f, 0), 0.3f, 0.3f, 2.6f, 8, Quaternion.identity, body);
        }

        public static void Flywheel(MeshBuilder mb, bool fixedPaint)
        {
            Color c = fixedPaint ? new Color(0.78f, 0.28f, 0.22f) : Pal.RustDark;
            mb.Ring(Vector3.zero, 1.2f, 1.5f, 0.22f, 16, c);
            for (int i = 0; i < 6; i++)
            {
                if (!fixedPaint && i == 2) continue;  // a broken spoke
                mb.Box(Vector3.up * 0.11f, new Vector3(2.5f, 0.1f, 0.16f), Quaternion.Euler(0, i * 30f, 0), c);
            }
            mb.Cylinder(Vector3.zero, 0.3f, 0.3f, 0.35f, 10, Quaternion.identity, Pal.Brass);
        }

        /// <summary>Glass-and-tin filter housing on a plinth with a pipe socket (local origin = ground).</summary>
        public static void FilterHousing(MeshBuilder mb, MeshBuilder glass, bool screenIn)
        {
            mb.ChamferBox(new Vector3(0, 0.3f, 0), new Vector3(2.8f, 0.6f, 2.8f), 0.1f, Quaternion.identity, Pal.StoneDark, 0f, Pal.Stone);
            mb.Cylinder(new Vector3(0, 0.6f, 0), 1.2f, 1.2f, 0.3f, 12, Quaternion.identity, Z3Meshes.TinDark);
            glass.Cylinder(new Vector3(0, 0.9f, 0), 1.1f, 1.1f, 2.2f, 12, Quaternion.identity, Pal.Glass, null, 0f, 0f, false);
            mb.Cylinder(new Vector3(0, 3.1f, 0), 1.25f, 1.1f, 0.4f, 12, Quaternion.identity, Pal.Brass);
            mb.Cylinder(new Vector3(0, 3.5f, 0), 0.35f, 0.25f, 0.4f, 8, Quaternion.identity, Pal.Brass);
            // pipe socket toward +Z
            mb.Cylinder(new Vector3(0, 1.6f, 1.0f), 0.38f, 0.38f, 1.2f, 10, Quaternion.Euler(90, 0, 0), Z3Meshes.TinDark);
            if (screenIn)
            {
                mb.Cylinder(new Vector3(0, 1.0f, 0), 0.9f, 0.9f, 1.9f, 12, Quaternion.identity, new Color(0.8f, 0.82f, 0.78f), null, 0f, 0f, false);
                for (int k = 0; k < 6; k++)
                    mb.Cylinder(new Vector3(0, 1.1f + k * 0.3f, 0), 0.93f, 0.93f, 0.05f, 12, Quaternion.identity, Pal.Iron, null, 0f, 0f, false);
            }
            else
            {
                // gunk instead of a screen
                mb.Ico(new Vector3(0.2f, 1.2f, 0.1f), new Vector3(0.8f, 0.5f, 0.7f), 1, new Color(0.35f, 0.3f, 0.22f), 0f, 0.1f, 3);
            }
        }

        /// <summary>Round wire-mesh filter screen as found on the pond floor (~1.6 wide).</summary>
        public static void Screen(MeshBuilder mb)
        {
            mb.Ring(Vector3.zero, 0.7f, 0.85f, 0.12f, 14, Pal.Brass);
            for (int k = -3; k <= 3; k++)
            {
                float w = Mathf.Sqrt(Mathf.Max(0.01f, 0.72f * 0.72f - (k * 0.2f) * (k * 0.2f)));
                mb.Box(new Vector3(k * 0.2f, 0.06f, 0), new Vector3(0.03f, 0.03f, w * 2f), Quaternion.identity, Pal.Iron);
                mb.Box(new Vector3(0, 0.06f, k * 0.2f), new Vector3(w * 2f, 0.03f, 0.03f), Quaternion.identity, Pal.Iron);
            }
        }

        /// <summary>Small solar kiosk built from a tin can with a leaf solar panel (local origin = ground).</summary>
        public static void Kiosk(MeshBuilder mb, bool fixedOn)
        {
            mb.ChamferBox(new Vector3(0, 0.2f, 0), new Vector3(2.4f, 0.4f, 2.4f), 0.08f, Quaternion.identity, Pal.WoodDark, 0f, Pal.Wood);
            mb.Cylinder(new Vector3(0, 0.4f, 0), 0.75f, 0.75f, 2.0f, 12, Quaternion.identity, Pal.Teal, Props.Lighten(Pal.Teal, 0.1f));
            mb.Cylinder(new Vector3(0, 0.9f, 0), 0.78f, 0.78f, 0.1f, 12, Quaternion.identity, Pal.Brass);
            mb.Cylinder(new Vector3(0, 2.4f, 0), 0.08f, 0.08f, 1.4f, 6, Quaternion.identity, Pal.IronDark);
            Quaternion tilt = fixedOn ? Quaternion.Euler(-25, 0, 0) : Quaternion.Euler(-25, 0, 38);
            mb.ChamferBox(new Vector3(0, 3.85f, 0) + tilt * Vector3.zero, new Vector3(2.4f, 0.08f, 1.6f), 0.03f, tilt, Pal.RobotDark, 0f, new Color(0.25f, 0.4f, 0.65f));
            for (int k = -1; k <= 1; k++)
                mb.Box(new Vector3(0, 3.9f, 0) + tilt * new Vector3(k * 0.8f, 0, 0), new Vector3(0.04f, 0.04f, 1.55f), tilt, Pal.Frame);
            // plug socket glow
            mb.Ico(new Vector3(0, 1.6f, 0.78f), new Vector3(0.18f, 0.18f, 0.08f), 1, fixedOn ? new Color(0.6f, 1f, 0.8f) : new Color(0.35f, 0.35f, 0.35f), fixedOn ? 0.8f : 0f);
        }

        public static void Buoy(MeshBuilder mb)
        {
            mb.Cylinder(new Vector3(0, -0.25f, 0), 0.32f, 0.36f, 0.5f, 10, Quaternion.identity, new Color(0.86f, 0.68f, 0.46f), new Color(0.9f, 0.75f, 0.55f));
            mb.Cylinder(new Vector3(0, 0.25f, 0), 0.05f, 0.04f, 0.7f, 6, Quaternion.identity, Pal.WoodDark);
            mb.TriDouble(new Vector3(0, 0.95f, 0), new Vector3(0, 0.65f, 0), new Vector3(0.45f, 0.82f, 0), MeshBuilder.Col(new Color(0.95f, 0.45f, 0.3f)));
            mb.Cylinder(new Vector3(0, 0.05f, 0), 0.37f, 0.37f, 0.1f, 10, Quaternion.identity, new Color(0.95f, 0.45f, 0.3f));
        }

        /// <summary>Amber (호박 수지) lumps on the pond floor.</summary>
        public static void AmberLumps(MeshBuilder mb, Rng rng, int count)
        {
            for (int i = 0; i < count + 1; i++)
            {
                Vector3 c = new Vector3(rng.R(-0.7f, 0.7f), 0.2f, rng.R(-0.7f, 0.7f));
                mb.Ico(c, new Vector3(rng.R(0.3f, 0.45f), rng.R(0.22f, 0.35f), rng.R(0.3f, 0.45f)), 1, Amber, 0.35f, 0.06f, i * 7 + 3);
            }
        }

        public static void CopperCoil(MeshBuilder mb, Rng rng)
        {
            Color cu = new Color(0.82f, 0.48f, 0.3f);
            for (int k = 0; k < 3; k++)
                mb.Ring(new Vector3(rng.R(-0.4f, 0.4f), 0.05f + k * 0.14f, rng.R(-0.4f, 0.4f)), 0.38f, 0.52f, 0.12f, 10, Pal.Jit(cu, 0.05f, k * 0.3f));
        }

        public static void LilyPad(MeshBuilder mb, Vector3 c, float r, float yaw, bool flower, Rng rng)
        {
            Color g = new Color(0.36f, 0.62f, 0.3f);
            int seg = 10;
            float notch = 30f;
            for (int k = 0; k < seg; k++)
            {
                float a0 = (notch + k * (360f - notch) / seg + yaw) * Mathf.Deg2Rad, a1 = (notch + (k + 1) * (360f - notch) / seg + yaw) * Mathf.Deg2Rad;
                Vector3 p0 = c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, p1 = c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r;
                mb.TriDouble(c + Vector3.up * 0.03f, p0, p1, MeshBuilder.Col(Pal.Jit(g, 0.05f, k * 0.11f)));
            }
            if (flower)
                Props.Flower(mb, c + Vector3.up * 0.02f, 0.25f, rng.Chance(0.5f) ? Pal.FlowerPink : Pal.FlowerWhite, rng, 7);
        }

        public static void Reed(MeshBuilder mb, Vector3 c, float h, Rng rng)
        {
            mb.Cylinder(c, 0.06f, 0.03f, h, 5, Quaternion.Euler(rng.R(-6, 6), 0, rng.R(-6, 6)), Pal.Grass2);
            mb.Cylinder(c + Vector3.up * h * 0.78f, 0.12f, 0.12f, h * 0.16f, 6, Quaternion.identity, new Color(0.48f, 0.32f, 0.2f));
            Props.Leaf(mb, c, Quaternion.Euler(-70, rng.R(0, 360), 0), h * 0.7f, 0.25f, 0.2f, 4, (u, s) => s == 0 ? Pal.Grass : Pal.Grass2, h * 0.1f);
        }

        public static void Fish(MeshBuilder mb, Color col)
        {
            mb.Ico(Vector3.zero, new Vector3(0.18f, 0.2f, 0.55f), 1, col);
            mb.TriDouble(new Vector3(0, 0, -0.45f), new Vector3(0, 0.25f, -0.85f), new Vector3(0, -0.25f, -0.85f), MeshBuilder.Col(Props.Darken(col, 0.1f)));
            mb.Ico(new Vector3(0.1f, 0.06f, 0.32f), Vector3.one * 0.04f, 0, Pal.RobotDark);
            mb.Ico(new Vector3(-0.1f, 0.06f, 0.32f), Vector3.one * 0.04f, 0, Pal.RobotDark);
        }

        public static void Dragonfly(MeshBuilder mb)
        {
            Color body = new Color(0.3f, 0.65f, 0.75f);
            mb.Cylinder(new Vector3(0, 0, -0.7f), 0.05f, 0.08f, 1.0f, 5, Quaternion.Euler(90, 0, 0), body);
            mb.Ico(new Vector3(0, 0, 0.38f), Vector3.one * 0.12f, 0, Props.Darken(body, 0.2f));
            foreach (float s in new[] { -1f, 1f })
            foreach (float z in new[] { 0.12f, -0.1f })
                mb.TriDouble(new Vector3(0, 0.02f, z), new Vector3(s * 0.7f, 0.04f, z + 0.1f), new Vector3(s * 0.65f, 0.04f, z - 0.08f),
                    MeshBuilder.Col(new Color(0.85f, 0.95f, 1f), 0.2f));
        }
    }
}
