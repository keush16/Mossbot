using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Zone 2 warehouse prop kit (visual only): planked crates with battens, iron corner plates and bolts, pallets,
    /// a draped canvas tarp, flat bars and hex bolt heads. Built from separate hard-edged parts so props read as
    /// wood / painted iron / canvas instead of one soft block. Wood + canvas go in a matte mesh, metal in a spec mesh.
    /// </summary>
    public static class Z2Art
    {
        // shared Zone 2 colours
        public static readonly Color RackGreen = new Color(0.24f, 0.40f, 0.37f);      // painted upright iron (Victorian green)
        public static readonly Color RackBeam = new Color(0.86f, 0.47f, 0.2f);       // rust-orange step beams
        public static readonly Color DeckWood = new Color(0.74f, 0.57f, 0.38f);
        public static readonly Color CrateWood = new Color(0.78f, 0.62f, 0.42f);
        public static readonly Color PalletWood = new Color(0.72f, 0.60f, 0.44f);
        public static readonly Color BlackIron = new Color(0.20f, 0.21f, 0.22f);
        public static readonly Color RustBrown = new Color(0.50f, 0.28f, 0.16f);
        public static readonly Color Canvas = new Color(0.60f, 0.58f, 0.43f);
        public static readonly Color Straw = new Color(0.85f, 0.72f, 0.42f);
        public static readonly Color HoistYellow = new Color(0.90f, 0.68f, 0.18f);

        public static Color J(Color c, Rng rng, float a = 0.06f) => Pal.Jit(c, a, rng.F());

        /// <summary>Flat bar / batten between two points; 'normal' is the face it lies on (its thin axis).</summary>
        public static void Bar(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 normal, float width, float thick, Color col, float bevel = -1f)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            Quaternion q = Quaternion.LookRotation(d / len, normal);
            float bv = bevel < 0f ? thick * 0.25f : bevel;
            if (bv <= 0.001f) mb.Box((a + b) * 0.5f, new Vector3(width, thick, len), q, col);
            else mb.ChamferBox((a + b) * 0.5f, new Vector3(width, thick, len), bv, q, col);
        }

        /// <summary>Hex bolt head sitting on a surface (axis = surface normal).</summary>
        public static void BoltHead(MeshBuilder mb, Vector3 p, Vector3 normal, float r, Color col)
        {
            mb.Cylinder(p, r, r * 0.9f, r * 0.7f, 6, Quaternion.FromToRotation(Vector3.up, normal), col, Props.Lighten(col, 0.18f));
        }

        static Vector3 Ax(int a) => a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward;
        static float Cmp(Vector3 v, int a) => a == 0 ? v.x : a == 1 ? v.y : v.z;

        /// <summary>
        /// Wooden crate centred on the origin of 'm': dark core, planks on each face, perimeter battens + a diagonal brace
        /// on the sides, iron corner plates with bolts, optional stencil. openTop leaves the lid off (straw packing at
        /// strawY); openFront leaves the +z side off (a separate panel covers it).
        /// </summary>
        public static void Crate(MeshBuilder wood, MeshBuilder metal, Matrix4x4 m, Vector3 S, Color baseCol, int seed,
            bool openTop = false, bool openFront = false, float strawY = 0.3f, bool stencil = true, bool brackets = true, int stencilSign = -1)
        {
            var w = new MeshBuilder();
            var mt = new MeshBuilder();
            var rng = new Rng(seed);
            Vector3 h = S * 0.5f;
            float minS = Mathf.Min(S.x, Mathf.Min(S.y, S.z));
            float t = Mathf.Clamp(minS * 0.03f, 0.05f, 0.11f);          // plank thickness
            float bat = Mathf.Clamp(minS * 0.085f, 0.16f, 0.36f);       // batten width
            float bt = t * 1.1f;                                         // batten thickness
            float gap = Mathf.Clamp(minS * 0.012f, 0.025f, 0.05f);
            Color core = Props.Darken(baseCol, 0.62f);
            Color batC = Props.Darken(baseCol, 0.16f);

            // core (shows through the plank gaps); open crates: straw packing at the top of the core
            float coreTop = openTop ? h.y - strawY : h.y - t;
            Vector3 cs = new Vector3(S.x - 2f * t, coreTop + h.y - 0.02f, S.z - 2f * t);
            w.Box(new Vector3(0, -h.y + 0.01f + cs.y * 0.5f, 0), cs, Quaternion.identity, openTop ? Col32(Straw) : Col32(core), Col32(core));
            if (openTop)
            {
                // straw tufts poking up
                for (int i = 0; i < 7; i++)
                {
                    Vector3 sp = new Vector3(rng.R(-h.x + 0.4f, h.x - 0.4f), coreTop, rng.R(-h.z + 0.4f, h.z - 0.4f));
                    w.Cylinder(sp, 0.12f * minS / 2.6f, 0f, rng.R(0.15f, 0.35f) * minS / 2.6f, 4, Quaternion.Euler(rng.R(-25, 25), rng.R(0, 360), rng.R(-25, 25)), J(Straw, rng, 0.1f), null, 0f, rng.R(0, 3));
                }
            }

            // side faces: axis 0 (±x) planks run along z; axis 2 (±z) planks run along x (between the x faces)
            for (int ax = 0; ax <= 2; ax += 2)
            foreach (int sgn in new[] { -1, 1 })
            {
                if (ax == 2 && sgn > 0 && openFront) continue;
                Vector3 n = Ax(ax) * sgn;
                int ua = ax == 0 ? 2 : 0;
                float hu = Cmp(h, ua) - (ax == 2 ? t : 0f), hn = Cmp(h, ax);
                Vector3 u = Ax(ua);
                int np = Mathf.Max(2, Mathf.RoundToInt(S.y / 0.62f));
                float ph = (S.y - (np - 1) * gap) / np;
                for (int i = 0; i < np; i++)
                {
                    float y = -h.y + ph * 0.5f + i * (ph + gap);
                    Vector3 c = n * (hn - t * 0.5f) + Vector3.up * y;
                    Vector3 size = ax == 0 ? new Vector3(t, ph, hu * 2f) : new Vector3(hu * 2f, ph, t);
                    w.ChamferBox(c, size, Mathf.Min(0.02f, t * 0.3f), Quaternion.identity, J(baseCol, rng, 0.07f));
                }
                // battens: top, bottom, two verticals, one diagonal
                Vector3 o = n * (hn + bt * 0.5f);
                float eu = Cmp(h, ua), ev = h.y;
                Vector3 TL = o + u * (-eu + bat * 0.5f) + Vector3.up * (ev - bat * 0.5f);
                Vector3 TR = o + u * (eu - bat * 0.5f) + Vector3.up * (ev - bat * 0.5f);
                Vector3 BL = o + u * (-eu + bat * 0.5f) + Vector3.up * (-ev + bat * 0.5f);
                Vector3 BR = o + u * (eu - bat * 0.5f) + Vector3.up * (-ev + bat * 0.5f);
                Bar(w, TL - u * bat * 0.5f, TR + u * bat * 0.5f, n, bat, bt, J(batC, rng, 0.05f));
                Bar(w, BL - u * bat * 0.5f, BR + u * bat * 0.5f, n, bat, bt, J(batC, rng, 0.05f));
                Bar(w, BL + Vector3.up * bat * 0.5f, TL - Vector3.up * bat * 0.5f, n, bat, bt * 0.98f, J(batC, rng, 0.05f));
                Bar(w, BR + Vector3.up * bat * 0.5f, TR - Vector3.up * bat * 0.5f, n, bat, bt * 0.98f, J(batC, rng, 0.05f));
                bool flip = ((seed + ax + sgn) & 1) == 0;
                Vector3 d0 = flip ? BL : BR, d1 = flip ? TR : TL;
                Vector3 dd = (d1 - d0).normalized;
                Bar(w, d0 + dd * bat * 0.7f, d1 - dd * bat * 0.7f, n, bat * 0.85f, bt * 0.9f, J(batC, rng, 0.05f));
                if (brackets)
                {
                    // iron corner plates + a bolt on each
                    Color ironC = J(BlackIron, rng, 0.08f);
                    float pl = bat * 1.35f;
                    foreach (var cpos in new[] { TL, TR, BL, BR })
                    {
                        Vector3 pc = cpos + n * (bt * 0.5f + 0.012f);
                        Vector3 pu = -u * Mathf.Sign(Vector3.Dot(cpos, u)) * (pl * 0.5f - bat * 0.5f);
                        Vector3 pv = -Vector3.up * Mathf.Sign(cpos.y) * (pl * 0.5f - bat * 0.5f);
                        mt.Box(pc + pu + pv, ax == 0 ? new Vector3(0.024f, pl, pl) : new Vector3(pl, pl, 0.024f), Quaternion.identity, ironC);
                        BoltHead(mt, pc + n * 0.012f, n, Mathf.Max(0.035f, bat * 0.16f), Pal.Iron);
                    }
                }
                if (stencil && ax == 0 && sgn == stencilSign)
                {
                    // painted label + two "this way up" arrows between the battens
                    Vector3 sc = n * (hn + 0.006f) + Vector3.up * (h.y * 0.18f);
                    float lw = Mathf.Min(eu * 0.9f, 1.4f), lh = Mathf.Min(ev * 0.36f, 0.7f);
                    w.Box(sc, new Vector3(0.012f, lh, lw), Quaternion.identity, Pal.Cream);
                    for (int k = 0; k < 3; k++)
                        w.Box(sc + n * 0.004f + Vector3.up * (lh * (0.22f - k * 0.22f)) - u * lw * (k == 2 ? 0.15f : 0f), new Vector3(0.012f, lh * 0.09f, lw * (k == 2 ? 0.5f : 0.78f)), Quaternion.identity, Pal.RobotDark);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector3 ac = n * (hn + 0.008f) + Vector3.up * (-h.y * 0.42f) + u * (k * lw * 0.28f);
                        float a = lh * 0.42f;
                        Color ar = Pal.RobotAccent;
                        w.Tri(ac + Vector3.up * a, ac - u * a * 0.8f, ac + u * a * 0.8f, Col32(ar), ac - n);
                        w.Quad(ac - u * a * 0.3f, ac + u * a * 0.3f, ac + u * a * 0.3f - Vector3.up * a, ac - u * a * 0.3f - Vector3.up * a, Col32(ar), ac - n);
                    }
                }
            }

            // lid planks + two cross battens
            if (!openTop)
            {
                int np = Mathf.Max(2, Mathf.RoundToInt(S.z / 0.62f));
                float pw = (S.z - (np - 1) * gap) / np;
                for (int i = 0; i < np; i++)
                {
                    float z = -h.z + pw * 0.5f + i * (pw + gap);
                    w.ChamferBox(new Vector3(0, h.y - t * 0.5f, z), new Vector3(S.x, t, pw), Mathf.Min(0.02f, t * 0.3f), Quaternion.identity, J(Props.Lighten(baseCol, 0.05f), rng, 0.07f));
                }
                foreach (float sx in new[] { -1f, 1f })
                    Bar(w, new Vector3(sx * (h.x - bat * 1.2f), h.y + bt * 0.5f, -h.z), new Vector3(sx * (h.x - bat * 1.2f), h.y + bt * 0.5f, h.z), Vector3.up, bat, bt, J(batC, rng, 0.05f));
            }
            wood.Add(w, m);
            if (metal != null) metal.Add(mt, m); else wood.Add(mt, m);
        }

        public static Color32 Col32(Color c) => MeshBuilder.Col(c);

        /// <summary>Wooden pallet: three stringer blocks, top deck boards with gaps, bottom boards. Origin = floor centre.</summary>
        public static void Pallet(MeshBuilder wood, Matrix4x4 m, float sx, float sz, float hgt, int seed)
        {
            var w = new MeshBuilder();
            var rng = new Rng(seed);
            float board = hgt * 0.22f, block = hgt - 2f * board;
            foreach (float x in new[] { -sx * 0.5f + 0.25f, 0f, sx * 0.5f - 0.25f })
            {
                w.ChamferBox(new Vector3(x, board * 0.5f, 0), new Vector3(0.45f, board, sz), 0.02f, Quaternion.identity, J(Props.Darken(PalletWood, 0.1f), rng));
                foreach (float z in new[] { -sz * 0.5f + 0.25f, 0f, sz * 0.5f - 0.25f })
                    w.ChamferBox(new Vector3(x, board + block * 0.5f, z), new Vector3(0.45f, block, 0.45f), 0.03f, Quaternion.identity, J(Props.Darken(PalletWood, 0.22f), rng));
            }
            int n = 6;
            float pw = (sz - (n - 1) * 0.12f) / n;
            for (int i = 0; i < n; i++)
                w.ChamferBox(new Vector3(0, hgt - board * 0.5f, -sz * 0.5f + pw * 0.5f + i * (pw + 0.12f)), new Vector3(sx, board, pw), 0.02f, Quaternion.identity, J(PalletWood, rng, 0.08f));
            wood.Add(w, m);
        }

        /// <summary>
        /// Canvas tarp thrown over a box top (half-size hx,hz at height top, local to 'm'), hanging down 'drop' with folds.
        /// x0 lets it cover only part of the top (pulled back), from -hx*x0 to +hx.
        /// </summary>
        public static void Tarp(MeshBuilder mb, Matrix4x4 m, float hx, float hz, float top, float drop, Color col, int seed, float x0 = 1f)
        {
            var w = new MeshBuilder();
            var rng = new Rng(seed);
            const int NX = 12, NZ = 12;
            float xa = -hx * x0, xb = hx + drop, za = -hz - drop, zb = hz + drop;
            var P = new Vector3[NX + 1, NZ + 1];
            for (int i = 0; i <= NX; i++)
            for (int k = 0; k <= NZ; k++)
            {
                float x = Mathf.Lerp(xa, xb, i / (float)NX), z = Mathf.Lerp(za, zb, k / (float)NZ);
                float dx = Mathf.Max(0f, Mathf.Abs(x) - hx), dz = Mathf.Max(0f, Mathf.Abs(z) - hz);
                if (x < 0f) dx = 0f;   // pulled-back edge lies on the top
                float d = Mathf.Max(dx, dz);
                float px = Mathf.Clamp(x, -hx, hx), pz = Mathf.Clamp(z, -hz, hz);
                float fold = Mathf.Sin(z * 2.3f + seed) * 0.06f + Mathf.Sin(z * 5.3f - x * 1.2f) * 0.03f;
                float out_ = 0.03f + Mathf.Abs(fold) * Mathf.Clamp01(d / 0.4f);
                float y = top + 0.03f - d + (d < 0.01f ? fold * 0.25f : 0f);
                if (dx > 0f && dx >= dz) px = hx + out_;
                if (dz > 0f && dz >= dx) pz = Mathf.Sign(z) * (hz + out_);
                if (dx > 0f && dz > 0f) { px = hx + out_ * 0.7f; pz = Mathf.Sign(z) * (hz + out_ * 0.7f); y = top - Mathf.Min(d, drop * 0.75f); }
                // rolled lip on the pulled-back edge
                if (i == 0) y += 0.12f;
                P[i, k] = new Vector3(px, y, pz);
            }
            Vector3 inside = new Vector3(0, top - drop * 1.5f, 0);
            for (int i = 0; i < NX; i++)
            for (int k = 0; k < NZ; k++)
            {
                Color c1 = J(col, rng, 0.03f), c2 = J(col, rng, 0.03f);
                w.Tri(P[i, k], P[i + 1, k], P[i + 1, k + 1], Col32(c1), inside);
                w.Tri(P[i, k], P[i + 1, k + 1], P[i, k + 1], Col32(c2), inside);
            }
            // rolled edge
            w.Cylinder(new Vector3(xa + 0.02f, top + 0.12f, -hz - 0.05f), 0.13f, 0.13f, 2f * hz + 0.1f, 7, Quaternion.Euler(90, 0, 0), Props.Darken(col, 0.08f));
            mb.Add(w, m);
        }

        /// <summary>Crane hook: shank + a J of short segments in the local x-y plane, opening to +x. Origin = top of shank.</summary>
        public static void Hook(MeshBuilder mb, Matrix4x4 m, float r, float thick, Color col)
        {
            var w = new MeshBuilder();
            w.Cylinder(new Vector3(0, -r * 0.9f, 0), thick * 0.55f, thick * 0.55f, r * 0.9f, 6, Quaternion.identity, col);
            Vector3 c = new Vector3(0, -r * 0.9f - r, 0);
            int seg = 9;
            for (int i = 0; i < seg; i++)
            {
                float a0 = Mathf.Lerp(90f, 330f, i / (float)seg) * Mathf.Deg2Rad, a1 = Mathf.Lerp(90f, 330f, (i + 1) / (float)seg) * Mathf.Deg2Rad;
                // goes from the top (shank) round the -x side and bottom, up to the tip on +x
                Vector3 p0 = c + new Vector3(-Mathf.Cos(a0) * r * (i == 0 ? 0f : 1f), Mathf.Sin(a0) * r, 0);
                Vector3 p1 = c + new Vector3(-Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0);
                float th = thick * Mathf.Lerp(1.15f, 0.7f, i / (float)seg);
                Bar(w, p0, p1, Vector3.forward, th, th * 0.8f, col, th * 0.18f);
            }
            mb.Add(w, m);
        }
    }
}
