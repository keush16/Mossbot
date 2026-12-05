using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Zone 1 art pass (visual only): the base potting bench, the crates under it and the stone fountain rebuilt from
    /// real parts. Old simple meshes stay where they were as invisible colliders (or plain BoxColliders), so collision,
    /// navigation, targets and gameplay objects (pots, water, jets, valve) do not move.
    /// </summary>
    public partial class World
    {
        static readonly Color LichenSoft = new Color(0.66f, 0.66f, 0.50f);   // pale grey-green, reads as weathering not paint
        static void HideRenderer(GameObject go)
        {
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = false;
        }

        /// <summary>Victorian cast-iron potting bench over the base: same four leg spots and the same deck top (y 10.85) the pots stand on.</summary>
        void BuildBaseShelfArt()
        {
            var wood = new MeshBuilder();
            var iron = new MeshBuilder();
            var rng = new Rng(7101);
            Color green = Z1Art.BenchGreen, greenD = Props.Darken(green, 0.3f), blk = Z2Art.BlackIron, bolt = new Color(0.55f, 0.53f, 0.47f);
            const float capTop = 9.92f, joistTop = 10.35f, deckTop = 10.85f;
            float[] xs = { -11f, 11f }, zs = { 8f, 16f };

            // ---- cast-iron legs: foot plate, plinth, panelled shaft with rust creeping up, collar + capital
            foreach (float x in xs)
            foreach (float z in zs)
            {
                float g = H(x, z);
                Vector3 b = new Vector3(x, g, z);
                iron.ChamferBox(b + Vector3.up * 0.06f, new Vector3(1.7f, 0.16f, 1.7f), 0.03f, Quaternion.identity, blk);
                foreach (float bx in new[] { -0.66f, 0.66f })
                foreach (float bz in new[] { -0.66f, 0.66f })
                    Z2Art.BoltHead(iron, b + new Vector3(bx, 0.14f, bz), Vector3.up, 0.09f, bolt);
                iron.ChamferBox(b + Vector3.up * 0.42f, new Vector3(1.38f, 0.56f, 1.38f), 0.08f, Quaternion.identity, greenD, 0f, green);
                float sh0 = g + 0.7f, sh1 = capTop - 0.55f;
                iron.ChamferBox(new Vector3(x, (sh0 + sh1) * 0.5f, z), new Vector3(1.04f, sh1 - sh0, 1.04f), 0.07f, Quaternion.identity, green);
                // sunk panels on all four faces + beads at their ends
                for (int f = 0; f < 4; f++)
                {
                    Quaternion q = Quaternion.Euler(0, f * 90f, 0);
                    Vector3 n = q * Vector3.forward;
                    float p0 = sh0 + 1.1f, p1 = sh1 - 1.0f;
                    iron.Box(new Vector3(x, (p0 + p1) * 0.5f, z) + n * 0.522f, new Vector3(0.5f, p1 - p0, 0.012f), q, Props.Darken(green, 0.38f));
                    foreach (float py in new[] { p0 - 0.12f, p1 + 0.12f })
                        iron.Box(new Vector3(x, py, z) + n * 0.53f, new Vector3(0.62f, 0.09f, 0.03f), q, Props.Lighten(green, 0.08f));
                    // rust creeping up from the floor (uneven per face)
                    float rh = 0.5f + Noise.Hash01((int)x, (int)z, f, 71) * 0.9f;
                    iron.Box(new Vector3(x, sh0 + rh * 0.5f, z) + n * 0.524f, new Vector3(0.98f, rh, 0.012f), q, Pal.Jit(Color.Lerp(Z1Art.BenchGreen, Z2Art.RustBrown, 0.55f), 0.06f, Noise.Hash01((int)x, f, 2, 7)));
                    iron.Box(new Vector3(x + rng.R(-0.2f, 0.2f), sh0 + rh + 0.2f, z) + n * 0.526f, new Vector3(0.12f, 0.4f, 0.01f), q, Color.Lerp(Z1Art.BenchGreen, Z2Art.RustBrown, 0.7f));
                }
                iron.ChamferBox(new Vector3(x, sh1 + 0.08f, z), new Vector3(1.2f, 0.16f, 1.2f), 0.04f, Quaternion.identity, greenD);
                iron.ChamferBox(new Vector3(x, capTop - 0.2f, z), new Vector3(1.45f, 0.4f, 1.45f), 0.06f, Quaternion.identity, green, 0f, Props.Lighten(green, 0.06f));
            }

            // ---- iron angle aprons front/back (vertical flange + top flange, riveted) and side rails at the legs
            foreach (float z in new[] { 7.35f, 16.65f })
            {
                float s = z < 12f ? -1f : 1f;
                Z2Art.Bar(iron, new Vector3(-12.3f, capTop - 0.36f, z), new Vector3(12.3f, capTop - 0.36f, z), Vector3.forward * s, 0.72f, 0.1f, green, 0.02f);
                Z2Art.Bar(iron, new Vector3(-12.3f, capTop - 0.04f, z - s * 0.24f), new Vector3(12.3f, capTop - 0.04f, z - s * 0.24f), Vector3.up, 0.5f, 0.08f, greenD, 0.02f);
                for (float x = -11.6f; x <= 11.7f; x += 1.45f)
                    Z1Art.Rivet(iron, new Vector3(x, capTop - 0.36f, z + s * 0.05f), Vector3.forward * s, 0.07f, Props.Lighten(green, 0.12f));
                // rust streaks under the rivets here and there
                for (int i = 0; i < 4; i++)
                {
                    float x = rng.R(-10f, 10f);
                    iron.Box(new Vector3(x, capTop - 0.5f, z + s * 0.052f), new Vector3(0.08f, 0.36f, 0.01f), Quaternion.identity, Z2Art.RustBrown);
                }
            }
            foreach (float x in xs)
                Z2Art.Bar(iron, new Vector3(x, capTop - 0.3f, 7.3f), new Vector3(x, capTop - 0.3f, 16.7f), Vector3.right, 0.6f, 0.1f, green, 0.02f);

            // ---- knee braces (flat bar, bolted both ends) from each leg up to the aprons / side rails
            foreach (float x in xs)
            foreach (float z in zs)
            {
                float sx = -Mathf.Sign(x), sz = z < 12f ? 1f : -1f;
                Vector3 fFront = new Vector3(0, 0, z < 12f ? -0.56f : 0.56f), fSide = new Vector3(x < 0f ? -0.56f : 0.56f, 0, 0);
                Vector3 a = new Vector3(x, 7.4f, z) + fFront + Vector3.right * sx * 0.4f, b2 = new Vector3(x + sx * 2.3f, capTop - 0.5f, z) + fFront;
                Z2Art.Bar(iron, a, b2, fFront.normalized, 0.24f, 0.08f, green, 0.02f);
                Z2Art.BoltHead(iron, a + fFront.normalized * 0.05f, fFront.normalized, 0.07f, bolt);
                Z2Art.BoltHead(iron, b2 + fFront.normalized * 0.05f, fFront.normalized, 0.07f, bolt);
                Vector3 c = new Vector3(x, 7.4f, z) + fSide + Vector3.forward * sz * 0.4f, d = new Vector3(x, capTop - 0.5f, z + sz * 2.3f) + fSide;
                Z2Art.Bar(iron, c, d, fSide.normalized, 0.24f, 0.08f, green, 0.02f);
                Z2Art.BoltHead(iron, c + fSide.normalized * 0.05f, fSide.normalized, 0.07f, bolt);
                Z2Art.BoltHead(iron, d + fSide.normalized * 0.05f, fSide.normalized, 0.07f, bolt);
            }
            // side stretchers low down, and a pair of tie-rod X braces across the back
            foreach (float x in xs)
            {
                float fx = x < 0f ? -0.55f : 0.55f;
                Z2Art.Bar(iron, new Vector3(x + fx, 2.4f, 8.5f), new Vector3(x + fx, 2.4f, 15.5f), Vector3.right * Mathf.Sign(fx), 0.32f, 0.09f, green, 0.02f);
                Z2Art.BoltHead(iron, new Vector3(x + fx * 1.1f, 2.4f, 8.6f), Vector3.right * Mathf.Sign(fx), 0.07f, bolt);
                Z2Art.BoltHead(iron, new Vector3(x + fx * 1.1f, 2.4f, 15.4f), Vector3.right * Mathf.Sign(fx), 0.07f, bolt);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                float xa = s * 10.4f, xb = s * 0.3f;
                Vector3 p00 = new Vector3(xa, 2.0f, 16.6f), p01 = new Vector3(xa, 9.1f, 16.6f), p10 = new Vector3(xb, 2.0f, 16.6f), p11 = new Vector3(xb, 9.1f, 16.6f);
                Z1Art.Rod(iron, p00, p11, 0.07f, 0.07f, 6, greenD);
                Z1Art.Rod(iron, p10, p01, 0.07f, 0.07f, 6, greenD);
                Vector3 mid = (p00 + p11) * 0.5f;
                iron.Cylinder(mid + Vector3.back * 0.08f, 0.2f, 0.2f, 0.16f, 8, Quaternion.Euler(90, 0, 0), green);   // turnbuckle boss
            }
            iron.ChamferBox(new Vector3(0, 5.55f, 16.6f), new Vector3(0.5f, 7.3f, 0.12f), 0.02f, Quaternion.identity, greenD);

            // ---- timber joists on the rails, then the deck: separate planks with gaps, nails over each joist
            float[] jx = { -11f, -3.7f, 3.7f, 11f };
            foreach (float x in jx)
                Z2Art.Bar(wood, new Vector3(x, (capTop + joistTop) * 0.5f, 7.2f), new Vector3(x, (capTop + joistTop) * 0.5f, 16.8f), Vector3.up, 0.55f, joistTop - capTop, Props.Darken(Z1Art.BenchWood, 0.22f), 0.03f);
            const int NP = 8;
            const float gap = 0.1f, z0 = 7.0f, z1 = 17.0f, pt = 0.5f;
            float pw = (z1 - z0 - (NP - 1) * gap) / NP;
            for (int i = 0; i < NP; i++)
            {
                float zc = z0 + pw * 0.5f + i * (pw + gap);
                float e0 = -12.5f + rng.R(-0.15f, 0.2f), e1 = 12.5f + rng.R(-0.2f, 0.15f);
                Color pc = Pal.Jit(rng.Chance(0.3f) ? Z1Art.GreyWood : Z1Art.BenchWood, 0.07f, rng.F());
                // board ends butt-jointed over a joist on some rows so the deck is not one long slab
                if (i % 3 == 1)
                {
                    float jn = jx[1 + (i % 2)];
                    Z1Art.Plank(wood, new Vector3(e0, deckTop - pt * 0.5f, zc), new Vector3(jn - 0.03f, deckTop - pt * 0.5f, zc), Vector3.up, pw, pt, pc, rng, 3);
                    Z1Art.Plank(wood, new Vector3(jn + 0.03f, deckTop - pt * 0.5f, zc), new Vector3(e1, deckTop - pt * 0.5f, zc), Vector3.up, pw, pt, Pal.Jit(Z1Art.BenchWood, 0.08f, rng.F()), rng, 3);
                }
                else Z1Art.Plank(wood, new Vector3(e0, deckTop - pt * 0.5f, zc), new Vector3(e1, deckTop - pt * 0.5f, zc), Vector3.up, pw, pt, pc, rng, 4);
                foreach (float x in jx)
                foreach (float o in new[] { -0.3f, 0.3f })
                    iron.Cylinder(new Vector3(x + rng.R(-0.06f, 0.06f), deckTop - 0.004f, zc + o * pw * 0.9f), 0.055f, 0.05f, 0.02f, 6, Quaternion.identity, new Color(0.32f, 0.3f, 0.28f));
            }
            // fascia battens round the edge, coach-bolted every so often
            Color fas = Props.Darken(Z1Art.BenchWood, 0.18f);
            foreach (float z in new[] { 6.92f, 17.08f })
            {
                float s = z < 12f ? -1f : 1f;
                Z1Art.Plank(wood, new Vector3(-12.62f, deckTop - 0.36f, z), new Vector3(12.62f, deckTop - 0.36f, z), Vector3.forward * s, 0.7f, 0.16f, fas, rng, 2);
                for (float x = -11.8f; x < 12f; x += 2.36f)
                    Z2Art.BoltHead(iron, new Vector3(x, deckTop - 0.36f, z + s * 0.08f), Vector3.forward * s, 0.075f, Pal.Iron);
            }
            foreach (float x in new[] { -12.6f, 12.6f })
            {
                float s = Mathf.Sign(x);
                Z1Art.Plank(wood, new Vector3(x, deckTop - 0.36f, 6.84f), new Vector3(x, deckTop - 0.36f, 17.16f), Vector3.right * s, 0.7f, 0.16f, fas, rng, 2);
            }
            // weathering on the deck: water rings / stains, soil spilled round the pots, dry leaves, moss along the back edge
            Vector3[] potAt = { new Vector3(-7f, 0, 12.5f), new Vector3(0f, 0, 10.5f), new Vector3(7f, 0, 12.5f) };
            foreach (var p in potAt)
            {
                for (int k = 0; k < 3; k++)
                {
                    float a = rng.R(0, 360), rr = rng.R(2.2f, 2.9f);
                    Vector3 sp = p + Quaternion.Euler(0, a, 0) * Vector3.forward * rr;
                    wood.Cylinder(new Vector3(sp.x, deckTop, sp.z), rng.R(0.35f, 0.7f), rng.R(0.3f, 0.6f), 0.025f, 7, Quaternion.Euler(0, rng.R(0, 60), 0), Props.Darken(Z1Art.Soil, 0.05f));
                }
                wood.Cylinder(new Vector3(p.x + 0.3f, deckTop - 0.004f, p.z - 0.2f), 2.95f, 2.95f, 0.012f, 14, Quaternion.identity, Props.Darken(Z1Art.BenchWood, 0.3f));
            }
            for (int i = 0; i < 7; i++)
                Props.Leaf(wood, new Vector3(rng.R(-11.5f, 11.5f), deckTop + 0.02f, rng.R(7.4f, 16.6f)), Quaternion.Euler(-4, rng.R(0, 360), 0), rng.R(0.9f, 1.4f), 0.5f, 0.08f, 4,
                    (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            for (float x = -12.2f; x < 12.2f; x += rng.R(0.8f, 2.2f))
                wood.ChamferBox(new Vector3(x, deckTop + 0.02f, 16.75f), new Vector3(rng.R(0.5f, 1.4f), 0.08f, rng.R(0.25f, 0.45f)), 0.03f, Quaternion.Euler(0, rng.R(-8, 8), 0), Pal.Jit(Z1Art.Moss, 0.08f, rng.F()));
            // moss tufts at the leg feet
            foreach (float x in xs)
            foreach (float z in zs)
                for (int k = 0; k < 4; k++)
                {
                    Quaternion q = Quaternion.Euler(0, k * 90f + rng.R(-20, 20), 0);
                    wood.ChamferBox(new Vector3(x, H(x, z) + 0.05f, z) + q * new Vector3(rng.R(-0.5f, 0.5f), 0, 0.92f), new Vector3(rng.R(0.4f, 0.8f), 0.12f, 0.26f), 0.03f, q, Pal.Jit(Z1Art.Moss, 0.08f, rng.F()));
                }

            Props.Spawn("BaseShelf", wood, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("BaseShelfIron", iron, Props_, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
        }

        /// <summary>Planked crates under the bench, at the old two crate transforms (the old mesh stays as the collider).</summary>
        void BuildBaseCratesArt(Transform colliderGo)
        {
            var wood = new MeshBuilder();
            var metal = new MeshBuilder();
            float g = H(-8, 11);
            Z2Art.Crate(wood, metal, Matrix4x4.TRS(new Vector3(-8f, g + 1.2f, 11f), Quaternion.Euler(0, 12, 0), Vector3.one), new Vector3(3f, 2.4f, 2.6f),
                Pal.Jit(Z2Art.CrateWood, 0.04f, 0.3f), 7201, stencilSign: -1);
            var tq = Quaternion.Euler(0, -8, 0);
            Vector3 tc = new Vector3(-7.6f, g + 3.0f, 11.2f);
            Z2Art.Crate(wood, metal, Matrix4x4.TRS(tc, tq, Vector3.one), new Vector3(2f, 1.2f, 1.8f), Props.Darken(Z2Art.CrateWood, 0.08f), 7202,
                openTop: true, strawY: 0.22f, stencil: false);
            // seed packets and a bundle of plant labels stuck in the straw
            var rng = new Rng(7203);
            Color[] pk = { new Color(0.95f, 0.72f, 0.45f), new Color(0.62f, 0.78f, 0.55f), new Color(0.9f, 0.55f, 0.6f) };
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = tc + tq * new Vector3(-0.55f + i * 0.5f, 0.55f, rng.R(-0.35f, 0.35f));
                Quaternion q = tq * Quaternion.Euler(rng.R(-18, 18), rng.R(-30, 30), rng.R(-12, 12));
                wood.ChamferBox(p, new Vector3(0.42f, 0.6f, 0.04f), 0.01f, q, Pal.Cream);
                wood.Box(p + q * new Vector3(0, 0.06f, 0.022f), new Vector3(0.36f, 0.32f, 0.01f), q, pk[i]);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = tc + tq * new Vector3(0.62f + rng.R(-0.08f, 0.08f), 0.62f, -0.45f + rng.R(-0.1f, 0.1f));
                Quaternion q = tq * Quaternion.Euler(rng.R(-10, 10), rng.R(0, 360), rng.R(-10, 10));
                wood.Box(p, new Vector3(0.1f, 0.7f, 0.02f), q, Pal.WoodLight);
            }
            metal.Ring(tc + tq * new Vector3(0.95f, -0.62f, 0.95f) + Vector3.up * 0.02f, 0.18f, 0.24f, 0.05f, 10, new Color(0.55f, 0.47f, 0.32f));
            Props.Spawn("CratesWood", wood, colliderGo, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("CratesIron", metal, colliderGo, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
        }

        /// <summary>
        /// Block-built stone fountain in the Fountain object's local space (same basin radius, lip height, pedestal and bowl
        /// heights so FountainWater / BowlWater / jets line up). stone = VLit child, brass spout = VLitSpec child.
        /// </summary>
        void BuildFountainArt(Transform fgo, float r)
        {
            var st = new MeshBuilder();
            var br = new MeshBuilder();
            var rng = new Rng(8101);
            Color stone = Pal.Stone, stoneD = Pal.StoneDark, stoneL = Pal.StoneLight, core = Props.Darken(Pal.StoneDark, 0.35f);
            float apOut = r * Mathf.Cos(22.5f * Mathf.Deg2Rad), apIn = (r - 0.5f) * Mathf.Cos(22.5f * Mathf.Deg2Rad) - 0.02f;
            float apMid = (apOut + apIn) * 0.5f, wt = apOut - apIn, halfL = r * Mathf.Sin(22.5f * Mathf.Deg2Rad);
            // dark mortar core behind the joints (a thin octagonal shell, no caps)
            float rc0 = (apIn + 0.06f) / Mathf.Cos(22.5f * Mathf.Deg2Rad), rc1 = (apOut - 0.06f) / Mathf.Cos(22.5f * Mathf.Deg2Rad);
            st.Lathe(Vector3.zero, new[] { new Vector2(rc1, -0.1f), new Vector2(rc1, 0.88f) }, 8, 22.5f, 382.5f, core);
            st.Lathe(Vector3.zero, new[] { new Vector2(rc0, -0.1f), new Vector2(rc0, 0.88f) }, 8, 22.5f, 382.5f, core, true);
            // basin floor: dark flags with silt
            st.Cylinder(new Vector3(0, 0.02f, 0), r - 0.45f, r - 0.45f, 0.14f, 8, Quaternion.identity, stoneD, Props.Darken(stone, 0.28f), 0f, Mathf.PI / 8f);
            for (int i = 0; i < 4; i++)
                st.Box(new Vector3(0, 0.165f, 0), new Vector3(2f * (r - 0.6f), 0.01f, 0.05f), Quaternion.Euler(0, i * 45f + 10f, 0), Props.Darken(stone, 0.42f));
            for (int i = 0; i < 6; i++)
            {
                Vector2 o = rng.InCircle(r - 1.4f);
                st.Cylinder(new Vector3(o.x, 0.16f, o.y), rng.R(0.4f, 0.9f), rng.R(0.3f, 0.7f), 0.03f, 7, Quaternion.Euler(0, rng.R(0, 60), 0), Props.Darken(Z1Art.Soil, 0.0f));
                Props.Leaf(st, new Vector3(o.x + 0.5f, 0.2f, o.y), Quaternion.Euler(-4, rng.R(0, 360), 0), 0.8f, 0.4f, 0.06f, 4, (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            }

            // ---- wall: two courses of dressed blocks per side, staggered joints
            for (int k = 0; k < 8; k++)
            {
                float phi = k * 45f * Mathf.Deg2Rad;
                Vector3 n = new Vector3(Mathf.Cos(phi), 0, Mathf.Sin(phi)), t = new Vector3(-Mathf.Sin(phi), 0, Mathf.Cos(phi));
                Quaternion q = Quaternion.LookRotation(t, Vector3.up);   // local z along the side, local x = -n
                float[] cy = { 0.0f, 0.44f, 0.86f };
                for (int c = 0; c < 2; c++)
                {
                    float split = rng.R(-0.55f, 0.55f) + (c == 1 ? (k % 2 == 0 ? 0.6f : -0.6f) : 0f);
                    float[] edges = { -halfL, split, halfL };
                    for (int bI = 0; bI < 2; bI++)
                    {
                        float e0 = edges[bI] + (bI == 1 ? 0.03f : 0f), e1 = edges[bI + 1] - (bI == 0 ? 0.03f : 0f);
                        float yc = (cy[c] + cy[c + 1]) * 0.5f - 0.04f, hy = cy[c + 1] - cy[c] - 0.04f;
                        Vector3 bc = n * apMid + t * ((e0 + e1) * 0.5f) + Vector3.up * (yc + (c == 0 ? -0.05f : 0f));
                        float hn = Noise.Hash01(k, c, bI, 81);
                        Color col = Pal.Jit(Color.Lerp(stone, stoneD, hn * 0.5f), 0.04f, rng.F());
                        st.ChamferBox(bc, new Vector3(wt, hy + (c == 0 ? 0.1f : 0f), e1 - e0), 0.045f, q, col);
                        // weather staining and lichen on the outer face
                        if (hn > 0.55f)
                            st.Box(bc + n * (wt * 0.5f + 0.006f) + t * rng.R(-0.3f, 0.3f) + Vector3.up * 0.05f, new Vector3(0.01f, hy * 0.7f, rng.R(0.08f, 0.16f)), q, Props.Darken(col, 0.18f));
                        if (hn < 0.25f)
                            st.Box(bc + n * (wt * 0.5f + 0.006f) + t * rng.R(-0.4f, 0.4f) + Vector3.up * rng.R(-0.08f, 0.08f), new Vector3(0.01f, rng.R(0.12f, 0.22f), rng.R(0.25f, 0.5f)), q, Pal.Jit(LichenSoft, 0.05f, rng.F()));
                    }
                    // moss creeping out of the vertical joint
                    Vector3 jc = n * (apOut + 0.012f) + t * split + Vector3.up * ((cy[c] + cy[c + 1]) * 0.5f - 0.1f);
                    st.Box(jc, new Vector3(0.025f, rng.R(0.15f, 0.32f), 0.09f), q, Pal.Jit(Z1Art.MossDark, 0.06f, rng.F()));
                }
                // moss along the bed joint and at the foot, in strips not blobs
                for (float s = -halfL + 0.2f; s < halfL - 0.2f; s += rng.R(0.5f, 1.1f))
                {
                    float len = rng.R(0.3f, 0.75f);
                    st.Box(n * (apOut + 0.03f) + t * (s + len * 0.5f) + Vector3.up * 0.06f, new Vector3(0.07f, rng.R(0.1f, 0.2f), len), q, Pal.Jit(Z1Art.MossDark, 0.06f, rng.F()));
                    if (rng.Chance(0.4f))
                        st.Box(n * (apOut + 0.012f) + t * (s + len * 0.3f) + Vector3.up * 0.42f, new Vector3(0.02f, 0.05f, len * 0.6f), q, Pal.Jit(Z1Art.MossDark, 0.07f, rng.F()));
                }
                Props.Tuft(st, n * (apOut + 0.15f) + t * (halfL - 0.15f), 0.55f, 5, rng, Pal.DryLeafDark, Pal.DryLeaf);

                // ---- coping stone: worn lighter top, darker underside, chipped corner on some sides
                float cIn = apIn - 0.14f, cOut = apOut + 0.2f, cMid = (cIn + cOut) * 0.5f, cw = cOut - cIn;
                float chalf = cOut * Mathf.Tan(22.5f * Mathf.Deg2Rad) - 0.04f;
                Vector3 cc = n * cMid + Vector3.up * 0.95f;
                Color copC = Pal.Jit(stoneL, 0.04f, rng.F());
                bool chipped = k == 2 || k == 5;
                if (chipped)
                {
                    st.ChamferBox(cc - t * 0.28f, new Vector3(cw, 0.17f, 2f * chalf - 0.56f), 0.05f, q, Props.Darken(copC, 0.08f), 0f, Props.Lighten(copC, 0.08f));
                    // the broken-off corner: lower, rougher, darker
                    st.ChamferBox(cc + t * (chalf - 0.28f) + Vector3.up * -0.04f - n * 0.18f, new Vector3(cw * 0.55f, 0.1f, 0.5f), 0.03f, q, Props.Darken(copC, 0.18f), 0f, Props.Darken(copC, 0.1f));
                    st.Ico(n * (apOut + 0.9f) + t * (chalf + 0.2f) + Vector3.up * 0.08f, new Vector3(0.32f, 0.14f, 0.24f), 0, Props.Darken(copC, 0.05f), 0f, 0.25f, k,
                        d => d.y > 0.3f ? Props.Lighten(copC, 0.05f) : Props.Darken(copC, 0.15f), Quaternion.Euler(0, k * 40f, 0));
                }
                else
                    st.ChamferBox(cc, new Vector3(cw, 0.17f, 2f * chalf), 0.05f, q, Props.Darken(copC, 0.08f), 0f, Props.Lighten(copC, 0.08f));
                // worn dip in the lip where it is sat on / leant on
                st.Box(cc + Vector3.up * 0.087f + n * 0.05f, new Vector3(cw * 0.5f, 0.006f, rng.R(0.6f, 1.2f)), q, Props.Lighten(copC, 0.14f));
                // moss in the mitre joint between coping stones
                Vector3 mitre = new Vector3(Mathf.Cos(phi + 22.5f * Mathf.Deg2Rad), 0, Mathf.Sin(phi + 22.5f * Mathf.Deg2Rad));
                st.Box(mitre * (cMid / Mathf.Cos(22.5f * Mathf.Deg2Rad)) + Vector3.up * 1.03f, new Vector3(0.1f, 0.03f, cw * 0.9f), Quaternion.LookRotation(mitre), Pal.Jit(Z1Art.MossDark, 0.06f, rng.F()));
            }

            // ---- pedestal: plinth, three drums with joints and ring mouldings
            st.ChamferBox(new Vector3(0, 0.38f, 0), new Vector3(2.1f, 0.44f, 2.1f), 0.07f, Quaternion.Euler(0, 22.5f, 0), stoneD, 0f, stone);
            st.Cylinder(new Vector3(0, 0.6f, 0), 1.0f, 0.95f, 0.14f, 8, Quaternion.identity, stoneL, null, 0f, Mathf.PI / 8f);
            float[] dr0 = { 0.74f, 1.42f, 2.06f }, dr1 = { 1.4f, 2.04f, 2.42f };
            for (int i = 0; i < 3; i++)
            {
                float rb = Mathf.Lerp(0.86f, 0.62f, dr0[i] / 2.42f), rt = Mathf.Lerp(0.86f, 0.62f, dr1[i] / 2.42f);
                st.Cylinder(new Vector3(0, dr0[i], 0), rb, rt, dr1[i] - dr0[i], 8, Quaternion.identity, Pal.Jit(stone, 0.04f, i * 0.3f), null, 0f, Mathf.PI / 8f);
                st.Cylinder(new Vector3(0, dr1[i] - 0.01f, 0), rt - 0.04f, rt - 0.04f, 0.03f, 8, Quaternion.identity, core, null, 0f, Mathf.PI / 8f);
            }
            for (int i = 0; i < 8; i++)   // lichen on the drums
            {
                float a = rng.R(0, Mathf.PI * 2f), y = rng.R(0.8f, 2.2f);
                float rr = Mathf.Lerp(0.86f, 0.62f, y / 2.42f) * Mathf.Cos(22.5f * Mathf.Deg2Rad) + 0.01f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                st.Box(d * rr + Vector3.up * y, new Vector3(rng.R(0.12f, 0.3f), rng.R(0.1f, 0.25f), 0.01f), Quaternion.LookRotation(d), Pal.Jit(LichenSoft, 0.05f, rng.F()));
            }
            // ---- lower bowl: same outer profile and rim as before, then an inner wall + floor so the
            //      one-sided Lathe is a solid shell (the old open profile let you see the wall through the bowl).
            st.Lathe(new Vector3(0, 2.4f, 0), new[]
            {
                new Vector2(0.6f, 0), new Vector2(2.1f, 0.5f), new Vector2(2.3f, 0.75f), new Vector2(1.9f, 0.75f),
                new Vector2(1.72f, 0.75f), new Vector2(1.72f, 0.62f), new Vector2(1.10f, 0.42f), new Vector2(0.50f, 0.32f), new Vector2(0.44f, 0.32f)
            }, 8, 22.5f, 382.5f, stoneL, false, (s, i) =>
            {
                if (i == 0) return Pal.Jit(stone, 0.04f, Noise.Hash01(s, 1, 2, 3));
                if (i == 1) return Props.Darken(stoneL, 0.04f);
                if (i <= 3) return Props.Lighten(stoneL, 0.05f);   // rim top
                return Props.Darken(stone, 0.22f);                 // inner wall + floor
            });
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Z2Art.Bar(st, d * 0.62f + Vector3.up * 2.36f, d * 2.06f + Vector3.up * 2.86f, Vector3.Cross(d, Vector3.up), 0.16f, 0.16f, Props.Darken(stone, 0.06f), 0.03f);
                // rim joints + drip stains under the lip
                st.Box(d * 2.1f + Vector3.up * 3.155f, new Vector3(0.04f, 0.012f, 0.42f), Quaternion.LookRotation(d), core);
                Vector3 dd = new Vector3(Mathf.Cos(a + 0.35f), 0, Mathf.Sin(a + 0.35f));
                st.Box(dd * 2.2f + Vector3.up * 2.72f, new Vector3(0.07f, 0.4f, 0.01f), Quaternion.LookRotation(dd) * Quaternion.Euler(-24, 0, 0), Props.Darken(stone, 0.22f));
            }
            // ---- upper column (now seated on the bowl), upper bowl, brass spout
            st.Cylinder(new Vector3(0, 2.72f, 0), 0.42f, 0.38f, 0.14f, 8, Quaternion.identity, stoneD, null, 0f, Mathf.PI / 8f);
            st.Cylinder(new Vector3(0, 2.86f, 0), 0.35f, 0.25f, 1.36f, 8, Quaternion.identity, stone, null, 0f, Mathf.PI / 8f);
            st.Cylinder(new Vector3(0, 3.6f, 0), 0.33f, 0.33f, 0.1f, 8, Quaternion.identity, stoneL, null, 0f, Mathf.PI / 8f);
            st.Lathe(new Vector3(0, 4.2f, 0), new[]
            {
                new Vector2(0.25f, 0), new Vector2(1.1f, 0.35f), new Vector2(1.2f, 0.5f), new Vector2(0.95f, 0.5f),
                new Vector2(0.80f, 0.5f), new Vector2(0.80f, 0.38f), new Vector2(0.50f, 0.28f), new Vector2(0.34f, 0.28f)
            }, 8, 22.5f, 382.5f, stoneL, false, (s, i) => i <= 3 ? stoneL : Props.Darken(stone, 0.22f));
            br.Cylinder(new Vector3(0, 4.5f, 0), 0.32f, 0.3f, 0.12f, 10, Quaternion.identity, Pal.Brass);
            br.Cylinder(new Vector3(0, 4.62f, 0), 0.16f, 0.3f, 0.36f, 10, Quaternion.identity, Color.Lerp(Pal.Brass, Z1Art.Verdigris, 0.3f), Pal.Brass);
            for (int i = 0; i < 6; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 60f, 0);
                br.ChamferBox(new Vector3(0, 4.82f, 0) + q * new Vector3(0, 0, 0.27f), new Vector3(0.1f, 0.32f, 0.08f), 0.02f, q * Quaternion.Euler(18, 0, 0), Pal.Brass);
            }
            br.Cylinder(new Vector3(0, 4.98f, 0), 0.08f, 0.06f, 0.26f, 8, Quaternion.identity, Props.Darken(Pal.Brass, 0.1f));
            br.Cylinder(new Vector3(0, 5.22f, 0), 0.09f, 0.09f, 0.04f, 8, Quaternion.identity, Z1Art.Verdigris);
            br.Box(new Vector3(0.18f, 4.75f, 0.12f), new Vector3(0.12f, 0.2f, 0.02f), Quaternion.Euler(0, -35, 0), Z1Art.Verdigris);

            Props.Spawn("FountainStone", st, fgo, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("FountainBrass", br, fgo, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
        }
        /// <summary>Pot shard: the spawned shard keeps its mesh as the collider; the detailed shard (same profile) is drawn as a child.</summary>
        void ShardArt(GameObject shardGo, float potH, float rB, float rT, float thick, float a0, float a1, int segs, float[] tops, Vector3 dir, int seed)
        {
            HideRenderer(shardGo);
            var clay = new MeshBuilder();
            var glaze = new MeshBuilder();
            Z1Art.PotShardVisual(clay, glaze, potH, rB, rT, thick, a0, a1, segs, tops, seed);
            var m = Matrix4x4.Translate(-dir * 7.5f);
            var c2 = new MeshBuilder(); c2.Add(clay, m);
            var g2 = new MeshBuilder(); g2.Add(glaze, m);
            Props.Spawn("ShardClay", c2, shardGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            if (g2.VertexCount > 0) Props.Spawn("ShardGlaze", g2, shardGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
        }

        /// <summary>Soil heap: the smooth ellipsoid stays as the collider, the clumpy heap is drawn as a child.</summary>
        void SoilArt(GameObject soilGo, Vector3 radius, int icoSeed, int seed)
        {
            HideRenderer(soilGo);
            var mb = new MeshBuilder();
            Z1Art.SoilHeap(mb, radius, icoSeed, seed);
            Props.Spawn("SoilHeap", mb, soilGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
        }
    }
}
