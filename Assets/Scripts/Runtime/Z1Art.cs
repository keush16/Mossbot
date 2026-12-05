using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Zone 1 (ruined Victorian greenhouse) prop kit, visual only: rivets, screws, bolted flanges, planks with grain,
    /// and the hero props rebuilt from real parts: the fountain valve + red iron wheel, the giant watering can,
    /// the giant trowel, terracotta pot shards, soil heaps and the ramp sign. Same idea as Z2Art: hard-edged separate
    /// parts, matte wood/stone/clay in a VLit mesh, iron/brass/paint in a VLitSpec mesh. Callers keep the old simple
    /// meshes as invisible colliders so collision and navigation do not change.
    /// </summary>
    public static class Z1Art
    {
        public static readonly Color BenchGreen = new Color(0.27f, 0.43f, 0.38f);      // Victorian painted cast iron
        public static readonly Color BenchWood = new Color(0.72f, 0.54f, 0.36f);
        public static readonly Color GreyWood = new Color(0.62f, 0.56f, 0.47f);        // sun-bleached boards
        public static readonly Color Lichen = new Color(0.70f, 0.72f, 0.44f);
        public static readonly Color Moss = new Color(0.42f, 0.53f, 0.27f);
        public static readonly Color MossDark = new Color(0.31f, 0.42f, 0.22f);
        public static readonly Color CanTeal = new Color(0.27f, 0.49f, 0.46f);
        public static readonly Color IronRed = new Color(0.70f, 0.21f, 0.16f);
        public static readonly Color Verdigris = new Color(0.46f, 0.68f, 0.58f);
        public static readonly Color Steel = new Color(0.60f, 0.62f, 0.62f);
        public static readonly Color ClayCore = new Color(0.47f, 0.34f, 0.29f);
        public static readonly Color Glaze = new Color(0.33f, 0.43f, 0.33f);
        public static readonly Color Soil = new Color(0.43f, 0.32f, 0.22f);

        static Color J(Color c, Rng rng, float a = 0.06f) => Z2Art.J(c, rng, a);
        static Color32 C32(Color c) => MeshBuilder.Col(c);

        // ------------------------------------------------------------------ small hardware

        /// <summary>Round-head rivet sitting on a surface (axis = surface normal).</summary>
        public static void Rivet(MeshBuilder mb, Vector3 p, Vector3 n, float r, Color col)
        {
            mb.Cylinder(p, r, r * 0.55f, r * 0.55f, 6, Quaternion.FromToRotation(Vector3.up, n), col, Props.Lighten(col, 0.2f));
        }

        /// <summary>Slotted screw head.</summary>
        public static void Screw(MeshBuilder mb, Vector3 p, Vector3 n, Vector3 slotDir, float r, Color col)
        {
            mb.Cylinder(p, r, r * 0.85f, r * 0.35f, 6, Quaternion.FromToRotation(Vector3.up, n), col, Props.Lighten(col, 0.15f));
            Vector3 s = Vector3.ProjectOnPlane(slotDir, n);
            if (s.sqrMagnitude < 1e-6f) s = Vector3.Cross(n, Vector3.right);
            mb.Box(p + n * r * 0.36f, new Vector3(r * 0.28f, r * 0.08f, r * 1.7f), Quaternion.LookRotation(s.normalized, n), Props.Darken(col, 0.55f));
        }

        /// <summary>Round rod / pipe between two points.</summary>
        public static void Rod(MeshBuilder mb, Vector3 a, Vector3 b, float r0, float r1, int sides, Color col, Color? cap = null)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            mb.Cylinder(a, r0, r1, len, sides, Quaternion.FromToRotation(Vector3.up, d / len), col, cap);
        }

        /// <summary>Pipe flange: a disc across 'axis' at c with bolt heads on both faces.</summary>
        public static void Flange(MeshBuilder mb, Vector3 c, Vector3 axis, float r, float thick, int bolts, Color col, Color boltCol, float phase = 0f)
        {
            axis.Normalize();
            var q = Quaternion.FromToRotation(Vector3.up, axis);
            mb.Cylinder(c - axis * thick * 0.5f, r, r, thick, Mathf.Max(8, bolts * 2), q, col, Props.Lighten(col, 0.08f), 0f, phase);
            for (int i = 0; i < bolts; i++)
            {
                float a = phase + (i + 0.5f) / bolts * Mathf.PI * 2f;
                Vector3 d = q * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                foreach (float s in new[] { -1f, 1f })
                    Z2Art.BoltHead(mb, c + d * r * 0.74f + axis * s * thick * 0.5f, axis * s, r * 0.13f, boltCol);
            }
        }

        /// <summary>Plank between a and b (normal = its face), with a few darker grain lines on that face.</summary>
        public static void Plank(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 n, float w, float t, Color col, Rng rng, int grain = 2)
        {
            Z2Art.Bar(mb, a, b, n, w, t, col, Mathf.Min(0.04f, t * 0.22f));
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.05f) return;
            d /= len;
            Vector3 side = Vector3.Cross(n, d).normalized;
            Color gc = Props.Darken(col, 0.16f);
            for (int g = 0; g < grain; g++)
            {
                float o = rng.R(-0.36f, 0.36f) * w;
                float s0 = rng.R(0.02f, 0.3f) * len, s1 = rng.R(0.6f, 0.98f) * len;
                Vector3 p0 = a + d * s0 + side * o + n * (t * 0.5f + 0.004f), p1 = a + d * s1 + side * o + n * (t * 0.5f + 0.004f);
                Z2Art.Bar(mb, p0, p1, n, Mathf.Max(0.02f, w * 0.03f), 0.008f, gc, 0f);
            }
        }

        // ------------------------------------------------------------------ fountain valve

        /// <summary>Valve riser in ValvePipe local space (+y up, +z toward the base, the outlet runs to -z into the basin).</summary>
        public static void ValvePipe(MeshBuilder m, MeshBuilder stone)
        {
            var rng = new Rng(9701);
            Color iron = new Color(0.27f, 0.28f, 0.28f), rust = Pal.RustDark, rustL = Pal.Rust, bolt = new Color(0.5f, 0.47f, 0.42f);
            // stone footing block, a bit sunk
            stone.ChamferBox(new Vector3(0, 0.06f, 0.05f), new Vector3(1.0f, 0.26f, 1.0f), 0.06f, Quaternion.Euler(0, 8, 0), Pal.StoneDark, 0f, Pal.Stone);
            // base flange + riser
            Flange(m, new Vector3(0, 0.23f, 0), Vector3.up, 0.42f, 0.08f, 4, iron, bolt, 0.4f);
            m.Cylinder(new Vector3(0, 0.25f, 0), 0.2f, 0.2f, 0.4f, 10, Quaternion.identity, rust);
            // rust bloom on the riser
            m.Cylinder(new Vector3(0, 0.27f, 0), 0.208f, 0.205f, 0.16f, 10, Quaternion.identity, rustL, null, 0f, 0.3f, false);
            Flange(m, new Vector3(0, 0.63f, 0), Vector3.up, 0.42f, 0.07f, 6, iron, bolt);
            // cast gate-valve body
            m.Cylinder(new Vector3(0, 0.66f, 0), 0.34f, 0.37f, 0.25f, 10, Quaternion.identity, iron);
            m.Cylinder(new Vector3(0, 0.91f, 0), 0.37f, 0.33f, 0.24f, 10, Quaternion.identity, Props.Lighten(iron, 0.06f));
            m.Cylinder(new Vector3(0, 0.78f, 0), 0.375f, 0.375f, 0.05f, 10, Quaternion.identity, Props.Darken(iron, 0.2f), null, 0f, 0f, false);
            Flange(m, new Vector3(0, 1.17f, 0), Vector3.up, 0.38f, 0.07f, 6, iron, bolt, 0.2f);
            // bonnet dome
            m.Cylinder(new Vector3(0, 1.2f, 0), 0.28f, 0.16f, 0.18f, 10, Quaternion.identity, iron, Props.Lighten(iron, 0.1f));
            m.Cylinder(new Vector3(0, 1.38f, 0), 0.07f, 0.07f, 0.08f, 6, Quaternion.identity, bolt);
            // stem housing toward the wheel (+z): boss, gland nut, brass stem
            m.Cylinder(new Vector3(0, 0.9f, 0.28f), 0.15f, 0.15f, 0.08f, 8, Quaternion.Euler(90, 0, 0), iron);
            m.Cylinder(new Vector3(0, 0.9f, 0.34f), 0.12f, 0.12f, 0.07f, 6, Quaternion.Euler(90, 0, 0), bolt);
            m.Cylinder(new Vector3(0, 0.9f, 0.3f), 0.05f, 0.05f, 0.18f, 6, Quaternion.Euler(90, 0, 0), Pal.Brass);
            // side outlet to the basin: flange on the body, packed joint, coupling, wall collar
            Vector3 back = Vector3.back;
            Flange(m, new Vector3(0, 1.0f, -0.4f), back, 0.3f, 0.06f, 4, iron, bolt, 0.4f);
            m.Cylinder(new Vector3(0, 1.0f, -0.4f), 0.19f, 0.19f, 0.75f, 10, Quaternion.Euler(-90, 0, 0), rust);
            for (int k = 0; k < 4; k++)   // hemp packing wrapped round the joint
                m.Cylinder(new Vector3(0, 1.0f, -0.64f - k * 0.045f), 0.215f, 0.215f, 0.035f, 10, Quaternion.Euler(-90, 0, 0), J(new Color(0.74f, 0.62f, 0.42f), rng, 0.05f), null, 0f, k * 0.3f);
            m.Cylinder(new Vector3(0, 1.0f, -0.85f), 0.25f, 0.25f, 0.18f, 8, Quaternion.Euler(-90, 0, 0), Props.Darken(rust, 0.15f));
            Flange(m, new Vector3(0, 1.0f, -1.12f), back, 0.38f, 0.07f, 4, iron, bolt, 0.4f);
            // rust streak running down from the packed joint and the lower flange
            Z2Art.Bar(m, new Vector3(0, 0.98f, -0.68f) + Vector3.down * 0.2f, new Vector3(0, 0.6f, -0.68f), Vector3.back, 0.05f, 0.01f, rust, 0f);
            Z2Art.Bar(m, new Vector3(0.2f, 0.44f, 0.04f), new Vector3(0.2f, 0.25f, 0.04f), Vector3.right, 0.06f, 0.01f, rustL, 0f);
        }

        /// <summary>Red cast-iron handwheel in its local XZ plane (axle = local up). Same 0.6 outer radius as before.</summary>
        public static void ValveWheel(MeshBuilder m)
        {
            var rng = new Rng(9702);
            Color red = IronRed, redD = Props.Darken(IronRed, 0.25f), chip = new Color(0.32f, 0.3f, 0.29f);
            // rim: main band + a raised outer bead and inner lip so it reads as a cast, rounded rim
            m.Ring(new Vector3(0, -0.05f, 0), 0.47f, 0.6f, 0.1f, 18, red);
            m.Ring(new Vector3(0, -0.055f, 0), 0.585f, 0.615f, 0.11f, 18, redD);
            m.Ring(new Vector3(0, 0.05f, 0), 0.5f, 0.57f, 0.015f, 18, Props.Lighten(red, 0.08f));
            // grip knuckles round the rim
            for (int i = 0; i < 9; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 40f + 10f, 0);
                m.ChamferBox(q * new Vector3(0, 0, 0.6f), new Vector3(0.1f, 0.13f, 0.06f), 0.02f, q, redD);
            }
            // hub + five spokes, slightly dished toward the valve
            m.Cylinder(new Vector3(0, -0.08f, 0), 0.14f, 0.12f, 0.19f, 10, Quaternion.identity, red, Props.Lighten(red, 0.1f));
            m.Cylinder(new Vector3(0, 0.11f, 0), 0.075f, 0.075f, 0.07f, 6, Quaternion.identity, Pal.Brass, Props.Lighten(Pal.Brass, 0.2f));
            for (int i = 0; i < 5; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 72f, 0);
                Vector3 a = q * new Vector3(0, 0.02f, 0.11f), mid = q * new Vector3(0, 0.035f, 0.3f), b = q * new Vector3(0, 0f, 0.49f);
                Z2Art.Bar(m, a, mid, Vector3.up, 0.1f, 0.07f, red, 0.015f);
                Z2Art.Bar(m, mid, b, Vector3.up, 0.085f, 0.065f, red, 0.015f);
            }
            // paint worn off where hands grab it
            for (int i = 0; i < 6; i++)
            {
                float a = rng.R(0, 360);
                Quaternion q = Quaternion.Euler(0, a, 0);
                m.Box(q * new Vector3(0, 0.051f, 0.535f), new Vector3(rng.R(0.06f, 0.16f), 0.01f, 0.05f), q, chip);
            }
            m.Box(new Vector3(0.05f, 0.1f, -0.07f), new Vector3(0.06f, 0.01f, 0.05f), Quaternion.Euler(0, 30, 0), Pal.RustDark);
        }

        // ------------------------------------------------------------------ giant watering can

        /// <summary>
        /// Giant galvanised-and-painted watering can lying on its back, in the old WateringCan local frame (body axis -x from
        /// x=0 bottom to x=-6.5, spout side up +y, spout/rose out toward -x). Built upright (+y axis, front +x) then turned.
        /// </summary>
        public static void WateringCan(MeshBuilder metal, MeshBuilder wood)
        {
            var m = new MeshBuilder();
            var w = new MeshBuilder();
            var rng = new Rng(9801);
            Color paint = CanTeal, paintD = Props.Darken(CanTeal, 0.2f), zinc = new Color(0.62f, 0.64f, 0.63f), rust = Z2Art.RustBrown;
            const int SEG = 20, ROWS = 9;
            const float H = 6.5f;
            float R(float y) => Mathf.Lerp(3.2f, 3.0f, y / H);
            float seamA = 200f * Mathf.Deg2Rad;                 // side seam (toward -z, visible from the fountain side)
            Vector3 dentC = new Vector3(Mathf.Cos(70f * Mathf.Deg2Rad), 0, Mathf.Sin(70f * Mathf.Deg2Rad));   // dent on the upper flank
            Vector3 P(int s, int r)
            {
                float a = s / (float)SEG * Mathf.PI * 2f, y = r / (float)ROWS * H;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float rad = R(y);
                float dd = Vector3.Angle(d, dentC) / 34f, dy = (y - 3.9f) / 1.5f;
                float f = 1f - (dd * dd + dy * dy);
                if (f > 0f) rad -= 0.42f * f * f;
                return d * rad + Vector3.up * y;
            }
            for (int s = 0; s < SEG; s++)
            for (int r = 0; r < ROWS; r++)
            {
                float a = (s + 0.5f) / SEG * Mathf.PI * 2f, y = (r + 0.5f) / ROWS * H;
                float seamD = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, seamA * Mathf.Rad2Deg));
                float n = Noise.Hash01(s, r, 3, 98);
                Color c = J(paint, rng, 0.012f);
                if (seamD < 14f && n > 0.45f) c = Color.Lerp(c, rust, 0.4f);          // rust bleeding from the seam
                else if (r == 0 && n > 0.5f) c = Color.Lerp(c, rust, 0.35f);           // and along the bottom
                else if (n > 0.96f) c = Color.Lerp(c, zinc, 0.6f);                                            // paint chipped to bare metal
                Vector3 inside = Vector3.up * y;
                m.Quad(P(s, r), P(s + 1, r), P(s + 1, r + 1), P(s, r + 1), C32(c), inside);
            }
            // bottom: galvanised dish + rolled foot ring
            m.Cylinder(new Vector3(0, 0.02f, 0), 3.05f, 3.05f, 0.05f, SEG, Quaternion.identity, Props.Darken(zinc, 0.15f), Props.Darken(zinc, 0.25f));
            m.Ring(new Vector3(0, -0.06f, 0), 3.1f, 3.32f, 0.26f, SEG, Props.Darken(zinc, 0.05f));
            // raised stiffening bands
            foreach (float by in new[] { 2.2f, 4.5f })
                m.Ring(new Vector3(0, by - 0.09f, 0), R(by) - 0.1f, R(by) + 0.07f, 0.18f, SEG, paintD);
            // shoulder + rolled top rim + filler opening
            m.Cylinder(new Vector3(0, H, 0), 3.02f, 1.75f, 0.55f, SEG, Quaternion.identity, Props.Lighten(paint, 0.04f), null, 0f, 0f, false);
            m.Ring(new Vector3(0, H - 0.08f, 0), 2.9f, 3.13f, 0.2f, SEG, paintD);
            m.Ring(new Vector3(0, H + 0.5f, 0), 1.45f, 1.78f, 0.16f, SEG, zinc);
            m.Cylinder(new Vector3(0, H + 0.2f, 0), 1.5f, 1.5f, 0.32f, SEG, Quaternion.identity, new Color(0.12f, 0.14f, 0.14f));
            // side seam: lapped strip + rivets
            Vector3 sd = new Vector3(Mathf.Cos(seamA), 0, Mathf.Sin(seamA));
            Z2Art.Bar(m, sd * 3.16f + Vector3.up * 0.25f, sd * 2.97f + Vector3.up * (H - 0.2f), sd, 0.24f, 0.07f, Color.Lerp(paintD, rust, 0.35f), 0.02f);
            for (float y = 0.6f; y < H - 0.3f; y += 0.7f)
                Rivet(m, sd * (R(y) + 0.06f) + Vector3.up * y, sd, 0.07f, Color.Lerp(zinc, rust, 0.4f));
            // spout: long tapered tube up the front, root plate, brace strap, and the rose
            Vector3 s0 = new Vector3(2.95f, 1.35f, 0), s1 = new Vector3(5.1f, 12.0f, 0);
            Vector3 sdir = (s1 - s0).normalized;
            Rod(m, s0, s1, 0.58f, 0.32f, 12, paint);
            m.ChamferBox(new Vector3(2.98f, 1.55f, 0), new Vector3(0.35f, 1.6f, 1.5f), 0.08f, Quaternion.Euler(0, 0, -6), paintD);
            foreach (float zz in new[] { -0.55f, 0.55f })
            foreach (float yy in new[] { 1.0f, 2.1f })
                Rivet(m, new Vector3(3.17f, yy, zz), Vector3.right, 0.07f, zinc);
            for (int k = 1; k <= 3; k++)   // soldered joints along the spout
            {
                Vector3 p = Vector3.Lerp(s0, s1, k * 0.25f);
                m.Cylinder(p - sdir * 0.06f, Mathf.Lerp(0.6f, 0.34f, k * 0.25f) + 0.04f, Mathf.Lerp(0.6f, 0.34f, k * 0.25f) + 0.04f, 0.12f, 12, Quaternion.FromToRotation(Vector3.up, sdir), paintD);
            }
            Vector3 bm = Vector3.Lerp(s0, s1, 0.55f);
            Z2Art.Bar(m, bm, new Vector3(2.8f, 5.6f, 0), Vector3.forward, 0.22f, 0.07f, paintD, 0.02f);
            Rivet(m, new Vector3(2.98f, 5.62f, 0.12f), Vector3.right, 0.07f, zinc);
            var qs = Quaternion.FromToRotation(Vector3.up, sdir);
            m.Cylinder(s1 - sdir * 0.05f, 0.34f, 0.36f, 0.25f, 10, qs, Pal.Brass);
            m.Cylinder(s1 + sdir * 0.18f, 0.36f, 1.0f, 0.68f, 14, qs, Pal.Brass, null, 0f, 0f, false);
            Vector3 face = s1 + sdir * 0.86f;
            m.Cylinder(face - sdir * 0.04f, 1.03f, 1.03f, 0.1f, 18, qs, Props.Darken(Pal.Brass, 0.1f), Props.Lighten(Pal.Brass, 0.08f));
            m.Ring(face + sdir * 0.06f - sdir * 0.08f, 0.9f, 1.06f, 0.1f, 18, Color.Lerp(Pal.Brass, Verdigris, 0.45f));
            {
                // rose holes in rings
                Vector3 u = Vector3.Cross(sdir, Vector3.forward).normalized, v = Vector3.Cross(sdir, u);
                Color hole = new Color(0.16f, 0.13f, 0.08f);
                int[] counts = { 1, 6, 12 };
                float[] rads = { 0f, 0.32f, 0.64f };
                for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < counts[ring]; i++)
                {
                    float a = i / (float)counts[ring] * Mathf.PI * 2f + ring * 0.3f;
                    Vector3 hp = face + sdir * 0.065f + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * rads[ring];
                    m.Cylinder(hp, 0.075f, 0.075f, 0.012f, 6, qs, hole);
                }
                // verdigris bloom on the brass
                m.Box(face - sdir * 0.5f + u * 0.62f, new Vector3(0.3f, 0.02f, 0.4f), Quaternion.LookRotation(v, u), Verdigris);
            }
            // carrying bail over the opening with a wooden grip
            Color bailC = Props.Darken(zinc, 0.2f);
            Vector3[] bail = { new Vector3(0, H + 0.45f, -1.85f), new Vector3(0, H + 1.55f, -1.7f), new Vector3(0, H + 2.05f, -0.9f), new Vector3(0, H + 2.05f, 0.9f), new Vector3(0, H + 1.55f, 1.7f), new Vector3(0, H + 0.45f, 1.85f) };
            for (int i = 0; i < bail.Length - 1; i++)
                if (i != 2) Rod(m, bail[i], bail[i + 1], 0.13f, 0.13f, 6, bailC);
            Rod(m, bail[2], bail[3], 0.07f, 0.07f, 6, bailC);
            Rod(w, bail[2] + Vector3.forward * 0.05f, bail[3] - Vector3.forward * 0.05f, 0.3f, 0.3f, 8, Pal.WoodDark);
            foreach (float z in new[] { -1.88f, 1.88f })
            {
                m.ChamferBox(new Vector3(0, H + 0.42f, z * 0.96f), new Vector3(0.5f, 0.6f, 0.12f), 0.03f, Quaternion.identity, paintD);
                Rivet(m, new Vector3(0, H + 0.42f, z * 0.96f + Mathf.Sign(z) * 0.06f), Vector3.forward * Mathf.Sign(z), 0.07f, zinc);
            }
            // upright -> lying on its back: +y -> -x, +x (spout side) -> +y
            var turn = Matrix4x4.Rotate(Quaternion.Euler(0, 0, 90));
            metal.Add(m, turn);
            wood.Add(w, turn);
        }

        // ------------------------------------------------------------------ giant trowel

        /// <summary>Giant garden trowel in the old GiantTrowel local frame: blade in the XZ plane from the heel (z 0) to the tip (z 8), handle out along -z.</summary>
        public static void Trowel(MeshBuilder metal, MeshBuilder wood)
        {
            var rng = new Rng(9901);
            float[] wu = { 0f, 0.5f, 1.6f, 3.0f, 4.6f, 5.9f, 6.9f, 7.6f, 8.0f };
            float[] ww = { 0.55f, 1.35f, 1.9f, 2.08f, 2.1f, 1.8f, 1.3f, 0.6f, 0f };
            float W(float u)
            {
                for (int i = 0; i < wu.Length - 1; i++)
                    if (u <= wu[i + 1]) return Mathf.Lerp(ww[i], ww[i + 1], (u - wu[i]) / (wu[i + 1] - wu[i]));
                return 0f;
            }
            const int NU = 16, NV = 8;
            var top = new Vector3[NU + 1, NV + 1];
            var bot = new Vector3[NU + 1, NV + 1];
            for (int i = 0; i <= NU; i++)
            for (int j = 0; j <= NV; j++)
            {
                float u = i / (float)NU * 8f, t = j / (float)NV * 2f - 1f;
                float w = W(u);
                float dish = 0.38f * (1f - t * t) * Mathf.Sin(Mathf.Clamp01(u / 8f) * Mathf.PI * 0.92f + 0.12f);
                float th = Mathf.Lerp(0.2f, 0.07f, t * t) * Mathf.Lerp(1f, 0.6f, u / 8f);
                float y = 0.16f - dish + t * t * 0.05f;
                top[i, j] = new Vector3(t * w, y, u);
                bot[i, j] = new Vector3(t * w, y - th, u);
            }
            Color steel = Steel, rust = Z2Art.RustBrown;
            for (int i = 0; i < NU; i++)
            for (int j = 0; j < NV; j++)
            {
                float u = (i + 0.5f) / NU, t = (j + 0.5f) / NV * 2f - 1f;
                float n = Noise.Hash01(i / 2, j / 2, 5, 61), n2 = Noise.Hash01(i, j, 6, 61);
                Color c = J(steel, rng, 0.03f);
                if (n > 0.55f && u < 0.85f) c = Color.Lerp(c, rust, 0.35f + n2 * 0.4f);
                if (u > 0.82f && Mathf.Abs(t) > 0.4f) c = Props.Lighten(steel, 0.28f);   // worn bright edge at the point
                if (Mathf.Abs(t) > 0.85f) c = Props.Lighten(c, 0.12f);
                Vector3 ins = new Vector3(0, -2f, top[i, j].z);
                metal.Quad(top[i, j], top[i + 1, j], top[i + 1, j + 1], top[i, j + 1], C32(c), ins);
                Color cb = Props.Darken(Color.Lerp(steel, rust, n > 0.4f ? 0.55f : 0.2f), 0.12f);
                Vector3 insB = new Vector3(0, 2f, top[i, j].z);
                metal.Quad(bot[i, j], bot[i + 1, j], bot[i + 1, j + 1], bot[i, j + 1], C32(cb), insB);
            }
            // edge band all the way round (sides + heel)
            Color edge = Props.Darken(steel, 0.18f);
            for (int i = 0; i < NU; i++)
                foreach (int j in new[] { 0, NV })
                {
                    Vector3 ins = new Vector3(0, top[i, j].y - 0.05f, top[i, j].z);
                    metal.Quad(top[i, j], top[i + 1, j], bot[i + 1, j], bot[i, j], C32(i > NU * 0.8f ? Props.Lighten(steel, 0.3f) : edge), ins);
                }
            for (int j = 0; j < NV; j++)
                metal.Quad(top[0, j], top[0, j + 1], bot[0, j + 1], bot[0, j], C32(edge), new Vector3(0, 0, 1f));
            // pressed spine (frog) + tang plate riveted to the blade
            Z2Art.Bar(metal, new Vector3(0, 0.06f, 0.15f), new Vector3(0, -0.12f, 3.4f), Vector3.up, 0.42f, 0.12f, Props.Darken(steel, 0.08f), 0.04f);
            Z2Art.Bar(metal, new Vector3(0, 0.2f, -0.2f), new Vector3(0, 0.12f, 1.6f), Vector3.up, 0.85f, 0.1f, Props.Darken(steel, 0.15f), 0.03f);
            foreach (float z in new[] { 0.4f, 1.25f })
                Rivet(metal, new Vector3(0, 0.25f - z * 0.04f, z), Vector3.up, 0.16f, Props.Lighten(steel, 0.1f));
            // shank: forged neck with a slight crank, collar into the ferrule
            Rod(metal, new Vector3(0, 0.2f, -0.1f), new Vector3(0, 0.32f, -1.2f), 0.3f, 0.34f, 8, Props.Darken(steel, 0.12f));
            Rod(metal, new Vector3(0, 0.32f, -1.2f), new Vector3(0, 0.1f, -2.5f), 0.34f, 0.38f, 8, Props.Darken(steel, 0.12f));
            Rod(metal, new Vector3(0, 0.1f, -2.35f), new Vector3(0, 0.1f, -2.55f), 0.48f, 0.48f, 8, Props.Darken(steel, 0.25f));
            // brass ferrule with beads, a dent and the pin
            Quaternion back = Quaternion.Euler(-90, 0, 0);
            metal.Cylinder(new Vector3(0, 0.1f, -2.5f), 0.68f, 0.7f, 1.25f, 12, back, Pal.Brass, Props.Lighten(Pal.Brass, 0.1f));
            foreach (float z in new[] { -2.5f, -3.65f })
                metal.Cylinder(new Vector3(0, 0.1f, z), 0.75f, 0.75f, 0.1f, 12, back, Props.Darken(Pal.Brass, 0.12f));
            metal.Box(new Vector3(0.35f, 0.66f, -3.1f), new Vector3(0.35f, 0.04f, 0.4f), Quaternion.Euler(0, 0, -30), Props.Darken(Pal.Brass, 0.3f));
            metal.Box(new Vector3(-0.55f, 0.55f, -2.8f), new Vector3(0.25f, 0.02f, 0.5f), Quaternion.Euler(0, 0, 40), Verdigris);
            Rivet(metal, new Vector3(0, 0.81f, -3.1f), Vector3.up, 0.12f, Props.Darken(Pal.Brass, 0.2f));
            // turned wooden handle, red paint worn back to the wood on the grip, brass end cap
            var hp = new[]
            {
                new Vector2(0.62f, 0f), new Vector2(0.7f, 0.5f), new Vector2(0.78f, 1.6f), new Vector2(0.8f, 2.8f), new Vector2(0.74f, 4.1f),
                new Vector2(0.62f, 5.0f), new Vector2(0.66f, 5.35f), new Vector2(0.86f, 5.75f), new Vector2(0.84f, 6.15f), new Vector2(0.55f, 6.45f)
            };
            Color red = new Color(0.82f, 0.38f, 0.22f), wd = BenchWood;
            var hw = new MeshBuilder();
            hw.Lathe(Vector3.zero, hp, 12, 0, 360, red, false, (s, i) =>
            {
                float n = Noise.Hash01(s, i, 7, 63);
                bool worn = i == 2 || (i == 3 && n > 0.25f) || (i == 1 && n > 0.75f) || n > 0.95f;   // grip worn back to wood in one band
                if (worn) return s % 3 == 0 ? Props.Darken(wd, 0.14f) : Pal.Jit(wd, 0.05f, n);
                return Pal.Jit(red, 0.04f, n);
            });
            hw.Cylinder(new Vector3(0, 6.42f, 0), 0.57f, 0.42f, 0.14f, 12, Quaternion.identity, Pal.Brass, Props.Lighten(Pal.Brass, 0.15f));
            hw.Cylinder(new Vector3(0, 6.55f, 0), 0.12f, 0.1f, 0.06f, 6, Quaternion.identity, Props.Darken(Pal.Brass, 0.2f));
            // a hanging hole through the pommel (dark plug both sides)
            foreach (float s in new[] { -1f, 1f })
                hw.Cylinder(new Vector3(s * 0.83f, 5.95f, 0), 0.14f, 0.14f, 0.02f, 8, Quaternion.Euler(0, 0, s * -90f), new Color(0.15f, 0.1f, 0.06f));
            wood.Add(hw, Matrix4x4.TRS(new Vector3(0, 0.1f, -3.7f), back, Vector3.one));
        }

        // ------------------------------------------------------------------ pot shards + soil

        static float PotR(float y, float h, float rB, float rT) => Mathf.Lerp(rB, rT, Mathf.Pow(Mathf.Clamp01(y / h), 0.8f));

        /// <summary>
        /// Visual version of Props.PotShard for the same 'tops' profile (so it sits exactly on the collider shard):
        /// thrown rings, a raised band, a rolled rim with glaze inside, a two-tone break with the grey fired core,
        /// hairline cracks, caked dirt and little chips on the ground. clay = VLit, glaze = VLitSpec.
        /// </summary>
        public static void PotShardVisual(MeshBuilder clay, MeshBuilder glaze, float potH, float rB, float rT, float thick, float a0, float a1, int segs,
            float[] tops, int seed)
        {
            var rng = new Rng(seed);
            const int rows = 12;
            Color outer = Pal.Terracotta, inner = Pal.TerracottaDark, breakC = Pal.TerracottaLight;
            float bandY0 = potH * 0.66f, bandY1 = potH * 0.71f;
            float dirtTop(int k) => potH * (0.08f + 0.1f * Noise.Hash01(k, 1, 9, seed));
            for (int k = 0; k < segs; k++)
            {
                float t0 = Mathf.Lerp(a0, a1, k / (float)segs) * Mathf.Deg2Rad, t1 = Mathf.Lerp(a0, a1, (k + 1) / (float)segs) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)), d1 = new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1));
                for (int r = 0; r < rows; r++)
                {
                    float f0 = r / (float)rows, f1 = (r + 1) / (float)rows;
                    float y00 = tops[k] * f0, y01 = tops[k] * f1, y10 = tops[k + 1] * f0, y11 = tops[k + 1] * f1;
                    Vector3 A = d0 * PotR(y00, potH, rB, rT) + Vector3.up * y00, B = d1 * PotR(y10, potH, rB, rT) + Vector3.up * y10;
                    Vector3 C = d1 * PotR(y11, potH, rB, rT) + Vector3.up * y11, D = d0 * PotR(y01, potH, rB, rT) + Vector3.up * y01;
                    float ym = (y00 + y11) * 0.5f;
                    float n = Noise.Hash01(k, r, 1, seed);
                    Color oc = Pal.Jit(outer, 0.035f, n);
                    if (r % 2 == 1) oc = Props.Darken(oc, 0.035f);                       // throwing rings
                    if (ym > potH * 0.88f) oc = Props.Lighten(outer, 0.08f);
                    if (ym < dirtTop(k)) oc = Color.Lerp(oc, Soil, 0.6f + n * 0.2f);     // dirt caked on the foot
                    else if (ym < dirtTop(k) + potH * 0.06f) oc = Color.Lerp(oc, Soil, 0.25f);
                    clay.TriRaw(A, D, C, C32(oc));
                    clay.TriRaw(A, C, B, C32(Props.Darken(oc, 0.025f)));
                    Vector3 Ai = A - d0 * thick, Bi = B - d1 * thick, Ci = C - d1 * thick, Di = D - d0 * thick;
                    Color ic = Pal.Jit(inner, 0.04f, Noise.Hash01(k, r, 2, seed));
                    if (ym < potH * 0.3f) ic = Color.Lerp(ic, Soil, 0.45f);              // old soil line inside
                    if (ym > potH * 0.84f) { glaze.TriRaw(Ai, Ci, Di, C32(Glaze)); glaze.TriRaw(Ai, Bi, Ci, C32(Props.Darken(Glaze, 0.05f))); }
                    else { clay.TriRaw(Ai, Ci, Di, C32(ic)); clay.TriRaw(Ai, Bi, Ci, C32(ic)); }
                }
                // raised decorative band (only where this column reaches it)
                float bt0 = Mathf.Min(tops[k], tops[k + 1]);
                if (bt0 > bandY1)
                {
                    Vector3 a = d0 * (PotR(bandY0, potH, rB, rT) + 0.12f) + Vector3.up * bandY0, b = d1 * (PotR(bandY0, potH, rB, rT) + 0.12f) + Vector3.up * bandY0;
                    Vector3 c = d1 * (PotR(bandY1, potH, rB, rT) + 0.12f) + Vector3.up * bandY1, dd = d0 * (PotR(bandY1, potH, rB, rT) + 0.12f) + Vector3.up * bandY1;
                    Color bc = Props.Darken(outer, 0.08f);
                    clay.TriRaw(a, dd, c, C32(bc)); clay.TriRaw(a, c, b, C32(bc));
                    Vector3 a0p = d0 * PotR(bandY1, potH, rB, rT) + Vector3.up * bandY1, b0p = d1 * PotR(bandY1, potH, rB, rT) + Vector3.up * bandY1;
                    clay.Quad(dd, c, b0p, a0p, C32(Props.Lighten(outer, 0.05f)), (a0p + b0p) * 0.5f - (d0 + d1) * 0.5f + Vector3.down);
                    Vector3 a1p = d0 * PotR(bandY0, potH, rB, rT) + Vector3.up * bandY0, b1p = d1 * PotR(bandY0, potH, rB, rT) + Vector3.up * bandY0;
                    clay.Quad(a, b, b1p, a1p, C32(Props.Darken(outer, 0.2f)), (a1p + b1p) * 0.5f - (d0 + d1) * 0.5f + Vector3.up);
                }
                // rolled rim lip where the column reaches the top
                if (tops[k] >= potH * 0.999f && tops[k + 1] >= potH * 0.999f)
                {
                    float y0 = potH * 0.9f, rr0 = PotR(y0, potH, rB, rT), rr1 = PotR(potH, potH, rB, rT);
                    Vector3 a = d0 * (rr0 + 0.3f) + Vector3.up * y0, b = d1 * (rr0 + 0.3f) + Vector3.up * y0;
                    Vector3 c = d1 * (rr1 + 0.3f) + Vector3.up * potH, dd = d0 * (rr1 + 0.3f) + Vector3.up * potH;
                    Color lc = Props.Lighten(outer, 0.06f);
                    clay.TriRaw(a, dd, c, C32(lc)); clay.TriRaw(a, c, b, C32(lc));
                    clay.Quad(dd, c, d1 * rr1 + Vector3.up * potH, d0 * rr1 + Vector3.up * potH, C32(Props.Lighten(outer, 0.12f)), (dd + c) * 0.5f + Vector3.down - (d0 + d1) * 0.3f);
                    clay.Quad(a, b, d1 * rr0 + Vector3.up * y0, d0 * rr0 + Vector3.up * y0, C32(Props.Darken(outer, 0.22f)), (a + b) * 0.5f + Vector3.up - (d0 + d1) * 0.3f);
                }
                // broken top edge: outer and inner thirds in pale clay, the grey core between
                Vector3 T0 = d0 * PotR(tops[k], potH, rB, rT) + Vector3.up * tops[k], T1 = d1 * PotR(tops[k + 1], potH, rB, rT) + Vector3.up * tops[k + 1];
                bool rimEdge = tops[k] >= potH * 0.999f && tops[k + 1] >= potH * 0.999f;
                Vector3 insT = (T0 + T1) * 0.5f - Vector3.up * 2f;
                float[] fr = { 0f, 0.36f, 0.64f, 1f };
                for (int b = 0; b < 3; b++)
                {
                    Color ec = rimEdge ? Props.Lighten(outer, 0.1f) : (b == 1 ? ClayCore : Pal.Jit(breakC, 0.04f, Noise.Hash01(k, b, 3, seed)));
                    clay.Quad(T0 - d0 * thick * fr[b], T1 - d1 * thick * fr[b], T1 - d1 * thick * fr[b + 1], T0 - d0 * thick * fr[b + 1], C32(ec), insT);
                }
                // hairline crack running down from a low point of the break
                if (!rimEdge && Noise.Hash01(k, 4, 4, seed) > 0.6f)
                {
                    float ya = Mathf.Min(tops[k], tops[k + 1]);
                    float yb = ya - potH * rng.R(0.12f, 0.28f);
                    Vector3 dm = (d0 + d1).normalized;
                    Vector3 p0 = dm * (PotR(ya, potH, rB, rT) + 0.015f) + Vector3.up * (ya - 0.05f);
                    Vector3 p1 = Quaternion.Euler(0, rng.R(-3f, 3f), 0) * dm * (PotR(yb, potH, rB, rT) + 0.015f) + Vector3.up * yb;
                    Z2Art.Bar(clay, p0, p1, dm, 0.07f, 0.01f, Props.Darken(outer, 0.45f), 0f);
                }
            }
            // side caps (break faces), banded like the top
            for (int side = 0; side < 2; side++)
            {
                int k = side == 0 ? 0 : segs;
                float t = Mathf.Lerp(a0, a1, k / (float)segs) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                Vector3 tangent = new Vector3(-Mathf.Sin(t), 0, Mathf.Cos(t)) * (side == 0 ? -1f : 1f);
                for (int r = 0; r < rows; r++)
                {
                    float y0 = tops[k] * r / rows, y1 = tops[k] * (r + 1) / rows;
                    Vector3 o0 = d * PotR(y0, potH, rB, rT) + Vector3.up * y0, o1 = d * PotR(y1, potH, rB, rT) + Vector3.up * y1;
                    float[] fr = { 0f, 0.36f, 0.64f, 1f };
                    for (int b = 0; b < 3; b++)
                    {
                        Color ec = b == 1 ? ClayCore : Pal.Jit(breakC, 0.04f, Noise.Hash01(r, b, side, seed));
                        if (y1 < potH * 0.12f) ec = Color.Lerp(ec, Soil, 0.5f);
                        clay.Quad(o0 - d * thick * fr[b], o1 - d * thick * fr[b], o1 - d * thick * fr[b + 1], o0 - d * thick * fr[b + 1], C32(ec),
                            (o0 + o1) * 0.5f - tangent - d * thick * 0.5f);
                    }
                }
            }
            // a few small chips lying at the foot of the shard
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.Lerp(a0, a1, rng.R(0.1f, 0.9f)) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 p = d * (rB + rng.R(0.6f, 2.2f)) + Vector3.up * 0.45f;
                float s = rng.R(0.35f, 0.7f);
                Quaternion q = Quaternion.Euler(rng.R(-20, 20), rng.R(0, 360), rng.R(-20, 20));
                Vector3 pa = p + q * new Vector3(-s, 0, -s * 0.4f), pb = p + q * new Vector3(s * 0.8f, 0, -s * 0.5f), pc = p + q * new Vector3(rng.R(-0.3f, 0.3f) * s, 0, s);
                Vector3 up = q * Vector3.up * 0.16f;
                clay.Tri(pa + up, pb + up, pc + up, C32(Pal.Jit(outer, 0.05f, rng.F())), p - Vector3.up);
                clay.Tri(pa, pb, pc, C32(inner), p + Vector3.up);
                clay.Quad(pa, pb, pb + up, pa + up, C32(breakC), p); clay.Quad(pb, pc, pc + up, pb + up, C32(ClayCore), p); clay.Quad(pc, pa, pa + up, pc + up, C32(breakC), p);
            }
        }

        /// <summary>Soil heap visual: the collider ellipsoid re-coloured in patches, plus clods, pebbles, root strands and dry leaves on it.</summary>
        public static void SoilHeap(MeshBuilder mb, Vector3 radius, int icoSeed, int seed)
        {
            var rng = new Rng(seed);
            Color a = Pal.SoilDry2 * 0.9f, b = Pal.SoilDry2 * 0.74f, c = Soil;
            a.a = b.a = 1f;
            mb.Ico(Vector3.zero, radius, 1, a, 0f, 0.2f, icoSeed, d =>
            {
                float n = Noise.Hash01(Mathf.RoundToInt(d.x * 7f), Mathf.RoundToInt(d.y * 7f), Mathf.RoundToInt(d.z * 7f), seed);
                Color k = d.y > 0.5f ? a : b;
                if (n > 0.6f) k = Color.Lerp(k, c, 0.5f);
                if (d.y < 0.15f) k = Props.Darken(k, 0.12f);
                return k;
            });
            int clods = Mathf.RoundToInt(10 + radius.x * 2f);
            for (int i = 0; i < clods; i++)
            {
                float az = rng.R(0, Mathf.PI * 2f), el = rng.R(0.15f, 1.2f);
                Vector3 d = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                Vector3 p = Vector3.Scale(d, radius) * 0.93f;
                float s = rng.R(0.22f, 0.55f) * Mathf.Min(1f, radius.x / 3.5f + 0.3f);
                Color k = rng.Chance(0.5f) ? Props.Darken(c, rng.R(0f, 0.15f)) : Pal.Jit(a, 0.06f, rng.F());
                mb.Ico(p, new Vector3(s, s * rng.R(0.55f, 0.8f), s * rng.R(0.8f, 1.1f)), 0, k, 0f, 0.3f, rng.I(0, 9999),
                    dd => dd.y > 0.3f ? Props.Lighten(k, 0.06f) : Props.Darken(k, 0.08f), Quaternion.Euler(0, rng.R(0, 360), 0));
            }
            for (int i = 0; i < 6; i++)
            {
                Vector2 o = rng.InCircle(1f);
                Vector3 p = new Vector3(o.x * radius.x * 1.05f, 0f, o.y * radius.z * 1.05f);
                float yy = radius.y * Mathf.Sqrt(Mathf.Max(0f, 1f - o.sqrMagnitude)) * 0.9f;
                Props.Pebble(mb, p + Vector3.up * (yy - 0.05f), rng.R(0.15f, 0.32f), rng, Color.Lerp(Pal.StoneLight, Pal.StoneDark, rng.F()));
            }
            // dry root strands poking out
            for (int i = 0; i < 3; i++)
            {
                float az = rng.R(0, Mathf.PI * 2f);
                Vector3 d = new Vector3(Mathf.Cos(az), 0.45f, Mathf.Sin(az)).normalized;
                Vector3 p0 = Vector3.Scale(d, radius) * 0.8f, p1 = p0 + new Vector3(d.x, 0.35f, d.z) * rng.R(0.7f, 1.2f), p2 = p1 + new Vector3(d.x * 0.6f, -0.4f, d.z * 0.6f + 0.2f) * rng.R(0.5f, 0.9f);
                Rod(mb, p0, p1, 0.07f, 0.05f, 5, new Color(0.55f, 0.42f, 0.3f));
                Rod(mb, p1, p2, 0.05f, 0.02f, 5, new Color(0.55f, 0.42f, 0.3f));
            }
            for (int i = 0; i < 3; i++)
            {
                Vector2 o = rng.InCircle(0.7f);
                float yy = radius.y * Mathf.Sqrt(Mathf.Max(0f, 1f - o.sqrMagnitude)) * 0.97f;
                Props.Leaf(mb, new Vector3(o.x * radius.x, yy, o.y * radius.z), Quaternion.Euler(-8, rng.R(0, 360), 0), 0.9f, 0.45f, 0.08f, 4,
                    (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            }
        }

        // ------------------------------------------------------------------ ramp sign

        /// <summary>Ramp signpost in the old Sign local frame (post at the origin, board out along +x, front face +z).</summary>
        public static void RampSign(MeshBuilder wood, MeshBuilder metal)
        {
            var rng = new Rng(9911);
            Color post = Pal.WoodDark, board = BenchWood, iron = Z2Art.BlackIron, paint = Pal.RobotAccent;
            // square timber post with chamfered edges, a pyramid cap and an iron ground shoe
            wood.ChamferBox(new Vector3(0, 1.32f, 0), new Vector3(0.24f, 2.64f, 0.24f), 0.04f, Quaternion.identity, post);
            wood.Cylinder(new Vector3(0, 2.64f, 0), 0.19f, 0f, 0.18f, 4, Quaternion.identity, Props.Darken(post, 0.1f), null, 0f, Mathf.PI / 4f);
            for (int g = 0; g < 3; g++)   // grain/cracks down the post faces
                wood.Box(new Vector3(-0.07f + g * 0.07f, 1.3f + g * 0.2f, 0.122f), new Vector3(0.015f, 1.2f + g * 0.3f, 0.005f), Quaternion.identity, Props.Darken(post, 0.2f));
            metal.ChamferBox(new Vector3(0, 0.22f, 0), new Vector3(0.32f, 0.45f, 0.32f), 0.02f, Quaternion.identity, iron);
            metal.ChamferBox(new Vector3(0, 0.03f, 0), new Vector3(0.6f, 0.06f, 0.6f), 0.015f, Quaternion.identity, Props.Darken(iron, 0.1f));
            foreach (float bx in new[] { -0.22f, 0.22f })
            foreach (float bz in new[] { -0.22f, 0.22f })
                Z2Art.BoltHead(metal, new Vector3(bx, 0.06f, bz), Vector3.up, 0.04f, Pal.Iron);
            foreach (float y in new[] { 0.12f, 0.34f })
                Z2Art.BoltHead(metal, new Vector3(0, y, 0.165f), Vector3.forward, 0.035f, Pal.Iron);
            metal.Box(new Vector3(0, 0.08f, 0.161f), new Vector3(0.3f, 0.12f, 0.005f), Quaternion.identity, Z2Art.RustBrown);
            // the board: three planks with gaps behind a frame, the pointed end cut as an arrow
            float x0 = -0.32f, x1 = 1.28f, yc = 2.2f, z = 0.18f;
            for (int i = 0; i < 3; i++)
            {
                float y = yc - 0.18f + i * 0.18f;
                Plank(wood, new Vector3(x0, y, z), new Vector3(x1 - (i == 1 ? 0f : 0.12f), y, z), Vector3.forward, 0.16f, 0.07f, J(board, rng, 0.06f), rng, 1);
            }
            Vector3 tipA = new Vector3(x1, yc + 0.32f, z), tipB = new Vector3(x1 + 0.48f, yc, z), tipC = new Vector3(x1, yc - 0.32f, z);
            wood.Tri(tipA + Vector3.forward * 0.035f, tipB + Vector3.forward * 0.035f, tipC + Vector3.forward * 0.035f, C32(J(board, rng, 0.04f)), new Vector3(x1, yc, z - 1f));
            wood.Tri(tipA - Vector3.forward * 0.035f, tipB - Vector3.forward * 0.035f, tipC - Vector3.forward * 0.035f, C32(Props.Darken(board, 0.1f)), new Vector3(x1, yc, z + 1f));
            wood.Quad(tipA + Vector3.forward * 0.035f, tipB + Vector3.forward * 0.035f, tipB - Vector3.forward * 0.035f, tipA - Vector3.forward * 0.035f, C32(Props.Darken(board, 0.15f)), new Vector3(x1, yc - 1f, z));
            wood.Quad(tipB + Vector3.forward * 0.035f, tipC + Vector3.forward * 0.035f, tipC - Vector3.forward * 0.035f, tipB - Vector3.forward * 0.035f, C32(Props.Darken(board, 0.15f)), new Vector3(x1, yc + 1f, z));
            // dark edge frame top/bottom + back cleat
            Color fr = Props.Darken(board, 0.32f);
            Z2Art.Bar(wood, new Vector3(x0 - 0.02f, yc + 0.29f, z + 0.045f), new Vector3(x1, yc + 0.29f, z + 0.045f), Vector3.forward, 0.07f, 0.04f, fr, 0.01f);
            Z2Art.Bar(wood, new Vector3(x0 - 0.02f, yc - 0.29f, z + 0.045f), new Vector3(x1, yc - 0.29f, z + 0.045f), Vector3.forward, 0.07f, 0.04f, fr, 0.01f);
            Z2Art.Bar(wood, new Vector3(0.75f, yc - 0.28f, z - 0.06f), new Vector3(0.75f, yc + 0.28f, z - 0.06f), Vector3.forward, 0.12f, 0.06f, Props.Darken(board, 0.2f), 0.01f);
            // painted arrow, paint flaking
            Vector3 fz = Vector3.forward * 0.075f;
            wood.Box(new Vector3(0.48f, yc, z) + fz, new Vector3(0.95f, 0.13f, 0.01f), Quaternion.identity, paint);
            wood.Tri(new Vector3(0.95f, yc + 0.2f, z) + fz, new Vector3(1.3f, yc, z) + fz, new Vector3(0.95f, yc - 0.2f, z) + fz, C32(paint), new Vector3(1.1f, yc, z - 1f));
            for (int i = 0; i < 4; i++)
                wood.Box(new Vector3(rng.R(0.1f, 0.9f), yc + rng.R(-0.05f, 0.05f), z) + fz * 1.08f, new Vector3(rng.R(0.04f, 0.1f), 0.05f, 0.008f), Quaternion.Euler(0, 0, rng.R(-20, 20)), J(board, rng, 0.05f));
            // two iron straps round the post holding the board, bolted through
            foreach (float y in new[] { yc + 0.16f, yc - 0.16f })
            {
                metal.Box(new Vector3(0, y, 0), new Vector3(0.28f, 0.07f, 0.28f), Quaternion.identity, iron);
                Z2Art.Bar(metal, new Vector3(0.12f, y, 0.155f), new Vector3(0.62f, y, 0.155f), Vector3.forward, 0.07f, 0.025f, iron, 0.005f);
                Z2Art.BoltHead(metal, new Vector3(0.55f, y, z + 0.075f), Vector3.forward, 0.035f, Pal.Iron);
                Z2Art.BoltHead(metal, new Vector3(0, y, z + 0.075f), Vector3.forward, 0.035f, Pal.Iron);
            }
            // a little moss at the foot
            for (int i = 0; i < 5; i++)
            {
                float a = rng.R(0, 360);
                Quaternion q = Quaternion.Euler(0, a, 0);
                wood.ChamferBox(q * new Vector3(0, 0.03f, 0.27f), new Vector3(rng.R(0.15f, 0.3f), 0.07f, 0.12f), 0.02f, q, J(Moss, rng, 0.08f));
            }
        }
    }
}
