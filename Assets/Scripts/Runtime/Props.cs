using UnityEngine;

namespace MossBot
{
    /// <summary>Procedural low-poly prop meshes. All take a MeshBuilder and add geometry in local space.</summary>
    public static class Props
    {
        public static GameObject Spawn(string name, MeshBuilder mb, Transform parent, Vector3 pos, Quaternion rot, Material mat,
            bool collider, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var mesh = mb.ToMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        public static GameObject Child(string name, Transform parent, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go;
        }

        // ---------------- small resource shapes ----------------

        public static void Nut(MeshBuilder mb, Vector3 c, float r, float h, Quaternion rot, Color col)
        {
            var m = new MeshBuilder();
            float ri = r * 0.5f;
            m.Lathe(Vector3.zero, new[] { new Vector2(r, 0), new Vector2(r, h) }, 6, 0, 360, col);
            m.Lathe(Vector3.zero, new[] { new Vector2(ri, 0), new Vector2(ri, h) }, 6, 0, 360, col * 0.75f, true);
            m.Lathe(Vector3.zero, new[] { new Vector2(r, h), new Vector2(ri, h) }, 6, 0, 360, Lighten(col, 0.12f));
            m.Lathe(Vector3.zero, new[] { new Vector2(ri, 0), new Vector2(r, 0) }, 6, 0, 360, col * 0.8f);
            mb.Add(m, Matrix4x4.TRS(c, rot, Vector3.one));
        }

        public static void Bolt(MeshBuilder mb, Vector3 c, float len, float r, Quaternion rot, Color head, Color shaft)
        {
            var m = new MeshBuilder();
            m.Cylinder(Vector3.zero, r * 1.9f, r * 1.9f, r * 1.2f, 6, Quaternion.identity, head, Lighten(head, 0.1f));
            m.Cylinder(new Vector3(0, r * 1.2f, 0), r, r, len, 8, Quaternion.identity, shaft);
            int threads = Mathf.Max(2, (int)(len / (r * 0.9f)));
            for (int i = 1; i < threads; i++)
                m.Cylinder(new Vector3(0, r * 1.2f + len * (i / (float)threads), 0), r * 1.15f, r * 1.15f, r * 0.25f, 8, Quaternion.identity, shaft * 0.85f);
            mb.Add(m, Matrix4x4.TRS(c, rot, Vector3.one));
        }

        public static void Washer(MeshBuilder mb, Vector3 c, float r, Quaternion rot, Color col)
        {
            var m = new MeshBuilder();
            m.Ring(Vector3.zero, r * 0.45f, r, r * 0.18f, 12, col);
            m.Lathe(Vector3.zero, new[] { new Vector2(r * 0.45f, 0), new Vector2(r, 0) }, 12, 0, 360, col * 0.8f);
            mb.Add(m, Matrix4x4.TRS(c, rot, Vector3.one));
        }

        /// <summary>Thin irregular glass shard standing on the ground.</summary>
        public static void Shard(MeshBuilder mb, Vector3 baseC, float height, float width, float thick, Quaternion rot, Rng rng)
        {
            Vector3[] outline =
            {
                new Vector3(-width * 0.5f, 0, 0), new Vector3(width * rng.R(0.3f, 0.6f), 0, 0),
                new Vector3(width * rng.R(0.05f, 0.35f), height * rng.R(0.55f, 0.75f), 0),
                new Vector3(width * rng.R(-0.15f, 0.1f), height, 0), new Vector3(-width * rng.R(0.3f, 0.55f), height * rng.R(0.35f, 0.6f), 0)
            };
            Color a = Pal.Jit(Pal.Glass, 0.06f, rng.F()), b = Lighten(Pal.Glass, 0.18f), d = Pal.GlassDeep;
            Vector3 off = new Vector3(0, 0, thick * 0.5f);
            Vector3 centroid = Vector3.zero;
            foreach (var p in outline) centroid += p;
            centroid /= outline.Length;
            var m = new MeshBuilder();
            for (int i = 1; i < outline.Length - 1; i++)
            {
                m.Tri(outline[0] + off, outline[i] + off, outline[i + 1] + off, MeshBuilder.Col(a, 0.06f), centroid);
                m.Tri(outline[0] - off, outline[i] - off, outline[i + 1] - off, MeshBuilder.Col(d, 0.04f), centroid);
            }
            for (int i = 0; i < outline.Length; i++)
            {
                var p = outline[i];
                var q = outline[(i + 1) % outline.Length];
                m.Quad(p + off, q + off, q - off, p - off, MeshBuilder.Col(b, 0.12f), centroid);
            }
            mb.Add(m, Matrix4x4.TRS(baseC, rot, Vector3.one));
        }

        public static void SeedPod(MeshBuilder mb, Vector3 c, float size, Quaternion rot, int seed)
        {
            var m = new MeshBuilder();
            Color light = Pal.Seed, dark = Pal.SeedDark;
            m.Ico(Vector3.zero, new Vector3(size * 0.55f, size, size * 0.55f), 1, light, 0f, 0.08f, seed,
                d => Mathf.Repeat(Mathf.Atan2(d.z, d.x) * 3f / Mathf.PI, 1f) > 0.5f ? light : dark);
            m.Cylinder(new Vector3(0, size * 0.85f, 0), size * 0.08f, 0.01f, size * 0.5f, 4, Quaternion.Euler(0, 0, 20), Pal.WoodDark);
            mb.Add(m, Matrix4x4.TRS(c + Vector3.up * size * 0.8f, rot, Vector3.one));
        }

        public static void Pebble(MeshBuilder mb, Vector3 c, float r, Rng rng, Color col)
        {
            mb.Ico(c + Vector3.up * r * 0.35f, new Vector3(r, r * rng.R(0.5f, 0.8f), r * rng.R(0.8f, 1.1f)), 0, col, 0f, 0.25f, rng.I(0, 9999),
                d => d.y > 0.3f ? Lighten(col, 0.08f) : col * 0.92f, Quaternion.Euler(0, rng.R(0, 360), 0));
        }

        public static Color Lighten(Color c, float a) => Color.Lerp(c, Color.white, a);
        public static Color Darken(Color c, float a) => Color.Lerp(c, Color.black, a);

        // ---------------- organic ----------------

        /// <summary>Blades of grass radiating from a point. dry = brown version.</summary>
        public static void Tuft(MeshBuilder mb, Vector3 c, float h, int blades, Rng rng, Color baseCol, Color tipCol)
        {
            for (int i = 0; i < blades; i++)
            {
                float a = rng.R(0, Mathf.PI * 2f);
                float lean = rng.R(0.15f, 0.5f);
                float bh = h * rng.R(0.6f, 1.1f);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 side = Vector3.Cross(dir, Vector3.up) * h * 0.09f;
                Vector3 b0 = c + dir * 0.05f - side, b1 = c + dir * 0.05f + side;
                Vector3 mid = c + dir * bh * lean * 0.5f + Vector3.up * bh * 0.55f;
                Vector3 tip = c + dir * bh * lean + Vector3.up * bh;
                Color32 cb = MeshBuilder.Col(Color.Lerp(baseCol, tipCol, 0.2f)), ct = MeshBuilder.Col(tipCol);
                mb.TriDouble(b0, b1, mid + side * 0.6f, cb);
                mb.TriDouble(b0, mid + side * 0.6f, mid - side * 0.6f, cb);
                mb.TriDouble(mid - side * 0.6f, mid + side * 0.6f, tip, ct);
            }
        }

        public static void Flower(MeshBuilder mb, Vector3 c, float h, Color petal, Rng rng, int petals = 5)
        {
            float lean = rng.R(-8f, 8f);
            Quaternion q = Quaternion.Euler(lean, rng.R(0, 360), rng.R(-8f, 8f));
            Vector3 top = c + q * Vector3.up * h;
            mb.Cylinder(c, h * 0.035f, h * 0.025f, h, 4, q, Pal.LeafDark);
            // two leaves
            for (int i = 0; i < 2; i++)
            {
                Vector3 lb = c + q * Vector3.up * h * (0.3f + i * 0.18f);
                Vector3 ld = Quaternion.Euler(0, i * 180f + rng.R(-30, 30), 0) * Vector3.right;
                Vector3 tip = lb + ld * h * 0.35f + Vector3.up * h * 0.12f;
                Vector3 s = Vector3.Cross(ld, Vector3.up) * h * 0.08f;
                Vector3 m = Vector3.Lerp(lb, tip, 0.5f) + Vector3.up * h * 0.03f;
                mb.TriDouble(lb, m + s, tip, MeshBuilder.Col(Pal.Leaf));
                mb.TriDouble(lb, tip, m - s, MeshBuilder.Col(Pal.LeafDark));
            }
            float pr = h * 0.22f;
            Vector3 up = q * Vector3.up;
            Quaternion face = Quaternion.FromToRotation(Vector3.up, up);
            for (int i = 0; i < petals; i++)
            {
                float a = i / (float)petals * Mathf.PI * 2f;
                Vector3 d = face * new Vector3(Mathf.Cos(a), 0.18f, Mathf.Sin(a));
                Vector3 s = face * new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * pr * 0.42f;
                Vector3 p0 = top, p1 = top + d * pr * 0.55f + s, p2 = top + d * pr, p3 = top + d * pr * 0.55f - s;
                Color pc = Pal.Jit(petal, 0.05f, rng.F());
                mb.TriDouble(p0, p1, p2, MeshBuilder.Col(pc));
                mb.TriDouble(p0, p2, p3, MeshBuilder.Col(Lighten(pc, 0.12f)));
            }
            mb.Ico(top + up * pr * 0.08f, Vector3.one * pr * 0.28f, 0, Pal.FlowerCore, 0.05f);
        }

        public static void Clover(MeshBuilder mb, Vector3 c, float s, Rng rng)
        {
            Vector3 top = c + Vector3.up * s * 0.5f;
            mb.Cylinder(c, s * 0.03f, s * 0.03f, s * 0.5f, 4, Quaternion.identity, Pal.LeafDark);
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f + rng.R(0, 1);
                Vector3 d = new Vector3(Mathf.Cos(a), 0.1f, Mathf.Sin(a));
                Vector3 sd = Vector3.Cross(d, Vector3.up).normalized * s * 0.22f;
                Vector3 far = top + d * s * 0.42f;
                Color k = i == 0 ? Pal.Grass3 : Pal.Grass;
                mb.TriDouble(top, far + sd, far - sd, MeshBuilder.Col(k));
                mb.TriDouble(far + sd, far + d * s * 0.12f, far - sd, MeshBuilder.Col(Lighten(k, 0.1f)));
            }
        }

        /// <summary>Long arched leaf (two quads across). Returns nothing; colours via fn(u, side).</summary>
        public static void Leaf(MeshBuilder mb, Vector3 root, Quaternion rot, float length, float width, float arch, int segs,
            System.Func<float, int, Color> colorFn, float droop = 0f)
        {
            var m = new MeshBuilder();
            Vector3[] L = new Vector3[segs + 1], M = new Vector3[segs + 1], R = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float w = width * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.7f)) * 0.5f;
                if (i == segs) w = 0f;
                float y = Mathf.Sin(u * Mathf.PI * 0.85f) * arch - droop * u * u;
                Vector3 cpt = new Vector3(0, y, u * length);
                M[i] = cpt + Vector3.up * width * 0.06f;
                L[i] = cpt + new Vector3(-w, -w * 0.25f, 0);
                R[i] = cpt + new Vector3(w, -w * 0.25f, 0);
            }
            for (int i = 0; i < segs; i++)
            {
                float u = (i + 0.5f) / segs;
                Color cl = colorFn(u, 0), cr = colorFn(u, 1);
                m.TriDouble(L[i], M[i], M[i + 1], MeshBuilder.Col(cl));
                m.TriDouble(L[i], M[i + 1], L[i + 1], MeshBuilder.Col(Darken(cl, 0.05f)));
                m.TriDouble(M[i], R[i], R[i + 1], MeshBuilder.Col(cr));
                m.TriDouble(M[i], R[i + 1], M[i + 1], MeshBuilder.Col(Darken(cr, 0.05f)));
            }
            mb.Add(m, Matrix4x4.TRS(root, rot, Vector3.one));
        }

        // ---------------- big set pieces ----------------

        static float PotRadius(float y, float h, float rBottom, float rTop) => Mathf.Lerp(rBottom, rTop, Mathf.Pow(Mathf.Clamp01(y / h), 0.8f));

        /// <summary>
        /// Curved terracotta shard of a giant broken pot (local origin = pot centre on the ground).
        /// Jagged top edge, thickness, end caps.
        /// </summary>
        public static void PotShard(MeshBuilder mb, float potH, float rBottom, float rTop, float thick, float a0, float a1, int segs,
            float minTop, float maxTop, Rng rng, bool rim) => PotShard(mb, potH, rBottom, rTop, thick, a0, a1, segs, minTop, maxTop, rng, rim, out _);

        /// <summary>Same shard; also returns its jagged top profile so a detailed visual can be drawn on exactly the same shape.</summary>
        public static void PotShard(MeshBuilder mb, float potH, float rBottom, float rTop, float thick, float a0, float a1, int segs,
            float minTop, float maxTop, Rng rng, bool rim, out float[] tops)
        {
            float[] top = new float[segs + 1];
            tops = top;
            for (int k = 0; k <= segs; k++)
            {
                float edge = Mathf.Min(k, segs - k) / (float)Mathf.Max(1, segs / 2);
                top[k] = Mathf.Lerp(minTop, maxTop, Mathf.Clamp01(edge * rng.R(0.6f, 1.2f))) * potH;
                if (rim && edge > 0.5f && rng.Chance(0.6f)) top[k] = potH;
            }
            const int rows = 5;
            Color outer = Pal.Terracotta, inner = Pal.TerracottaDark, rimC = Pal.TerracottaLight;
            for (int k = 0; k < segs; k++)
            {
                float t0 = Mathf.Lerp(a0, a1, k / (float)segs) * Mathf.Deg2Rad;
                float t1 = Mathf.Lerp(a0, a1, (k + 1) / (float)segs) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)), d1 = new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1));
                for (int r = 0; r < rows; r++)
                {
                    float f0 = r / (float)rows, f1 = (r + 1) / (float)rows;
                    float y00 = top[k] * f0, y01 = top[k] * f1, y10 = top[k + 1] * f0, y11 = top[k + 1] * f1;
                    Vector3 A = d0 * PotRadius(y00, potH, rBottom, rTop) + Vector3.up * y00;
                    Vector3 B = d1 * PotRadius(y10, potH, rBottom, rTop) + Vector3.up * y10;
                    Vector3 C = d1 * PotRadius(y11, potH, rBottom, rTop) + Vector3.up * y11;
                    Vector3 D = d0 * PotRadius(y01, potH, rBottom, rTop) + Vector3.up * y01;
                    float band = (y01 + y11) * 0.5f / potH;
                    Color oc = band > 0.86f ? rimC : Pal.Jit(outer, 0.04f, Noise.Hash01(k, r, 1, 7));
                    if (r == 0) oc = Color.Lerp(oc, Pal.SoilDry2, 0.45f);
                    mb.TriRaw(A, D, C, MeshBuilder.Col(oc));
                    mb.TriRaw(A, C, B, MeshBuilder.Col(Darken(oc, 0.03f)));
                    Vector3 Ai = A - d0 * thick, Bi = B - d1 * thick, Ci = C - d1 * thick, Di = D - d0 * thick;
                    Color ic = Pal.Jit(inner, 0.04f, Noise.Hash01(k, r, 2, 7));
                    mb.TriRaw(Ai, Ci, Di, MeshBuilder.Col(ic));
                    mb.TriRaw(Ai, Bi, Ci, MeshBuilder.Col(ic));
                }
                // top edge (broken surface: lighter clay)
                Vector3 T0 = d0 * PotRadius(top[k], potH, rBottom, rTop) + Vector3.up * top[k];
                Vector3 T1 = d1 * PotRadius(top[k + 1], potH, rBottom, rTop) + Vector3.up * top[k + 1];
                mb.Quad(T0, T1, T1 - d1 * thick, T0 - d0 * thick, MeshBuilder.Col(Pal.TerracottaLight), (T0 + T1) * 0.5f - Vector3.up * 2f);
            }
            // side caps
            for (int side = 0; side < 2; side++)
            {
                int k = side == 0 ? 0 : segs;
                float t = Mathf.Lerp(a0, a1, k / (float)segs) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t));
                Vector3 tangent = new Vector3(-Mathf.Sin(t), 0, Mathf.Cos(t)) * (side == 0 ? -1f : 1f);
                for (int r = 0; r < rows; r++)
                {
                    float y0 = top[k] * r / rows, y1 = top[k] * (r + 1) / rows;
                    Vector3 o0 = d * PotRadius(y0, potH, rBottom, rTop) + Vector3.up * y0;
                    Vector3 o1 = d * PotRadius(y1, potH, rBottom, rTop) + Vector3.up * y1;
                    mb.Quad(o0, o1, o1 - d * thick, o0 - d * thick, MeshBuilder.Col(Pal.TerracottaLight), (o0 + o1) * 0.5f - tangent - d * thick * 0.5f);
                }
            }
        }

        /// <summary>Whole giant flower pot (lathe) with soil top; used on shelves and boundaries.</summary>
        public static void Pot(MeshBuilder mb, Vector3 c, float h, float rB, float rT, Color col, bool soil = true, Color? plant = null)
        {
            var prof = new[]
            {
                new Vector2(rB, 0), new Vector2(Mathf.Lerp(rB, rT, 0.5f), h * 0.5f), new Vector2(rT * 0.95f, h * 0.85f),
                new Vector2(rT * 1.06f, h * 0.86f), new Vector2(rT * 1.06f, h), new Vector2(rT * 0.92f, h)
            };
            mb.Lathe(c, prof, 14, 0, 360, col, false, (s, i) => i >= 3 ? Lighten(col, 0.1f) : Pal.Jit(col, 0.03f, Noise.Hash01(s, i, 3, 3)));
            if (soil)
                mb.Cylinder(c + Vector3.up * h * 0.9f, rT * 0.92f, rT * 0.92f, h * 0.02f, 14, Quaternion.identity, Pal.WoodDark, Pal.SoilDry2 * 0.75f);
            if (plant.HasValue)
            {
                var rng = new Rng((int)(c.x * 13 + c.z * 7));
                for (int i = 0; i < 5; i++)
                {
                    float a = i / 5f * 360f + rng.R(0, 40);
                    Leaf(mb, c + Vector3.up * h * 0.92f, Quaternion.Euler(-30 - rng.R(0, 25), a, 0), h * rng.R(0.6f, 0.9f), h * 0.25f, h * 0.15f, 5,
                        (u, s) => s == 0 ? plant.Value : Darken(plant.Value, 0.12f), h * 0.3f);
                }
            }
        }

        public static void Plank(MeshBuilder mb, Vector3 c, Vector3 size, Color col, float bevel = 0.15f)
        {
            mb.ChamferBox(c, size, bevel, Quaternion.identity, col, 0f, Lighten(col, 0.06f));
            // wood grain stripes
            int stripes = Mathf.Max(1, (int)(size.x / 2.5f));
            for (int i = 0; i < stripes; i++)
            {
                float x = c.x - size.x * 0.5f + (i + 0.5f) * size.x / stripes;
                mb.Box(new Vector3(x, c.y + size.y * 0.5f + 0.005f, c.z), new Vector3(0.08f, 0.02f, size.z * 0.92f), Quaternion.identity, Darken(col, 0.12f));
            }
        }

        // ---------------- machines ----------------

        /// <summary>The original simple pad shape: used as the pad's MeshCollider so the detailed visual never changes collision.</summary>
        public static void ChargePadColliderMesh(MeshBuilder mb)
        {
            mb.Cylinder(Vector3.zero, 1.75f, 1.6f, 0.22f, 8, Quaternion.identity, Pal.IronDark, Pal.Iron, 0f, Mathf.PI / 8f);
            mb.Cylinder(new Vector3(0, 0.22f, 0), 1.35f, 1.35f, 0.06f, 16, Quaternion.identity, Pal.Cream);
            mb.Ring(new Vector3(0, 0.25f, 0), 1.0f, 1.18f, 0.05f, 24, new Color(0.75f, 0.95f, 0.6f), 0.55f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 45f;
                Quaternion q = Quaternion.Euler(0, a, 0);
                Vector3 p = q * new Vector3(0, 0.3f, 2.05f);
                mb.Box(p, new Vector3(0.12f, 0.35f, 0.12f), q, Pal.Iron);
                Quaternion tilt = q * Quaternion.Euler(-25, 0, 0);
                Vector3 panelC = p + Vector3.up * 0.25f;
                mb.ChamferBox(panelC, new Vector3(1.1f, 0.06f, 0.8f), 0.02f, tilt, new Color(0.24f, 0.33f, 0.5f), 0.02f);
                for (int g = -1; g <= 1; g++)
                    mb.Box(panelC + tilt * new Vector3(g * 0.36f, 0.035f, 0), new Vector3(0.02f, 0.01f, 0.78f), tilt, new Color(0.62f, 0.72f, 0.85f));
                mb.Box(panelC + tilt * new Vector3(0, 0.035f, 0), new Vector3(1.08f, 0.01f, 0.02f), tilt, new Color(0.62f, 0.72f, 0.85f));
            }
        }

        /// <summary>Charge pad: bolted octagonal cast plinth, worn cream deck with grooves and brass contacts, the glowing ring,
        /// four framed solar panels on hinged posts with their cables clipped to the plinth.</summary>
        public static void ChargePadMesh(MeshBuilder mb, out Vector3 ringCenter)
        {
            Color iron = Pal.IronDark, ironL = Pal.Iron, bolt = new Color(0.58f, 0.56f, 0.5f);
            Color cream = Color.Lerp(Pal.Cream, Pal.SoilDry, 0.16f);
            mb.Cylinder(Vector3.zero, 1.78f, 1.75f, 0.1f, 8, Quaternion.identity, Darken(iron, 0.12f), null, 0f, Mathf.PI / 8f);
            mb.Cylinder(new Vector3(0, 0.1f, 0), 1.75f, 1.6f, 0.12f, 8, Quaternion.identity, iron, ironL, 0f, Mathf.PI / 8f);
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Z2Art.BoltHead(mb, d * 1.47f + Vector3.up * 0.22f, Vector3.up, 0.055f, bolt);
                mb.Box(d * 1.765f + Vector3.up * 0.1f, new Vector3(0.025f, 0.2f, 0.025f), Quaternion.LookRotation(d), Darken(iron, 0.35f));   // casting seams
            }
            // deck: slightly darker cream so it does not blow out, grooves, scuffs, brass contacts inside the ring
            mb.Cylinder(new Vector3(0, 0.22f, 0), 1.35f, 1.35f, 0.06f, 16, Quaternion.identity, Darken(cream, 0.1f), cream);
            mb.Ring(new Vector3(0, 0.28f, 0), 1.24f, 1.28f, 0.006f, 24, Darken(cream, 0.28f));
            mb.Ring(new Vector3(0, 0.28f, 0), 0.6f, 0.64f, 0.006f, 20, Darken(cream, 0.22f));
            mb.Cylinder(new Vector3(0, 0.28f, 0), 0.3f, 0.3f, 0.012f, 6, Quaternion.identity, Darken(cream, 0.18f));
            mb.Cylinder(new Vector3(0, 0.29f, 0), 0.16f, 0.16f, 0.012f, 6, Quaternion.identity, Pal.Brass);
            for (int i = 0; i < 4; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 90f, 0);
                mb.ChamferBox(q * new Vector3(0, 0.285f, 0.82f), new Vector3(0.24f, 0.025f, 0.14f), 0.008f, q, Pal.Brass);
                mb.Box(q * Quaternion.Euler(0, 30f, 0) * new Vector3(0, 0.282f, 1.3f), new Vector3(0.35f, 0.006f, 0.04f), q * Quaternion.Euler(0, 30f, 0), Darken(cream, 0.2f));
            }
            mb.Ring(new Vector3(0, 0.25f, 0), 1.0f, 1.18f, 0.05f, 24, new Color(0.75f, 0.95f, 0.6f), 0.55f);
            ringCenter = new Vector3(0, 0.3f, 0);
            Color cell = new Color(0.24f, 0.33f, 0.5f), grid = new Color(0.62f, 0.72f, 0.85f), frame = new Color(0.36f, 0.38f, 0.4f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 45f;
                Quaternion q = Quaternion.Euler(0, a, 0);
                Vector3 p = q * new Vector3(0, 0.3f, 2.05f);
                // foot plate + round post + hinge cheeks and pin
                mb.ChamferBox(q * new Vector3(0, 0.02f, 2.05f), new Vector3(0.34f, 0.04f, 0.34f), 0.01f, q, Darken(iron, 0.1f));
                foreach (float bx in new[] { -0.11f, 0.11f })
                    Z2Art.BoltHead(mb, q * new Vector3(bx, 0.04f, 2.05f + bx), Vector3.up, 0.035f, bolt);
                mb.Cylinder(q * new Vector3(0, 0.03f, 2.05f), 0.06f, 0.05f, 0.42f, 8, Quaternion.identity, ironL);
                foreach (float sx in new[] { -0.09f, 0.09f })
                    mb.Box(p + Vector3.up * 0.17f + q * new Vector3(sx, 0, 0), new Vector3(0.03f, 0.16f, 0.12f), q, iron);
                mb.Cylinder(p + Vector3.up * 0.2f + q * new Vector3(-0.12f, 0, 0), 0.025f, 0.025f, 0.24f, 6, q * Quaternion.Euler(0, 0, -90), bolt);
                // framed panel
                Quaternion tilt = q * Quaternion.Euler(-25, 0, 0);
                Vector3 panelC = p + Vector3.up * 0.25f;
                mb.ChamferBox(panelC, new Vector3(1.14f, 0.05f, 0.84f), 0.015f, tilt, frame);
                mb.Box(panelC + tilt * new Vector3(0, 0.022f, 0), new Vector3(1.04f, 0.02f, 0.74f), tilt, cell, 0.02f);
                for (int g = -2; g <= 2; g++)
                    mb.Box(panelC + tilt * new Vector3(g * 0.2f, 0.034f, 0), new Vector3(0.015f, 0.006f, 0.72f), tilt, grid);
                mb.Box(panelC + tilt * new Vector3(0, 0.034f, 0), new Vector3(1.02f, 0.006f, 0.015f), tilt, grid);
                foreach (float cx in new[] { -0.52f, 0.52f })
                foreach (float cz in new[] { -0.37f, 0.37f })
                    Z1Art.Screw(mb, panelC + tilt * new Vector3(cx, 0.026f, cz), tilt * Vector3.up, tilt * Vector3.right, 0.025f, bolt);
                // cable down the post and across to the plinth, with a clip
                Vector3 c0 = q * new Vector3(0.07f, 0.35f, 2.05f), c1 = q * new Vector3(0.07f, 0.05f, 2.0f), c2 = q * new Vector3(0.07f, 0.05f, 1.74f), c3 = q * new Vector3(0.07f, 0.18f, 1.66f);
                Z1Art.Rod(mb, c0, c1, 0.025f, 0.025f, 5, Pal.RobotDark);
                Z1Art.Rod(mb, c1, c2, 0.025f, 0.025f, 5, Pal.RobotDark);
                Z1Art.Rod(mb, c2, c3, 0.025f, 0.025f, 5, Pal.RobotDark);
                mb.Box(q * new Vector3(0.07f, 0.2f, 2.05f), new Vector3(0.05f, 0.05f, 0.14f), q, Pal.Brass);
            }
        }

        /// <summary>Mini 3D printer, ~1.9 wide: footed base, braced frame posts, panelled + vented top housing with screws and a
        /// brass badge, twin gantry rods with motors and belt, clipped bed, bezelled control panel, spool on a bracket.</summary>
        public static void PrinterMesh(MeshBuilder mb, bool broken)
        {
            Color shell = broken ? Color.Lerp(Pal.Cream, Pal.SoilDry, 0.35f) : Color.Lerp(Pal.Cream, Pal.SoilDry, 0.07f);
            Color shellD = Darken(shell, 0.14f), seam = Darken(shell, 0.42f);
            Color trim = broken ? Pal.RustDark : Pal.Teal;
            Color dark = Pal.RobotDark, metal = Pal.Iron, screw = new Color(0.55f, 0.55f, 0.52f);
            // base + levelling feet + vent slots
            mb.ChamferBox(new Vector3(0, 0.18f, 0), new Vector3(1.9f, 0.24f, 1.6f), 0.05f, Quaternion.identity, dark);
            mb.Box(new Vector3(0, 0.3f, 0), new Vector3(1.84f, 0.012f, 1.54f), Quaternion.identity, Lighten(dark, 0.08f));
            foreach (var x in new[] { -0.82f, 0.82f })
            foreach (var z in new[] { -0.66f, 0.66f })
            {
                mb.Cylinder(new Vector3(x, 0f, z), 0.12f, 0.1f, 0.03f, 8, Quaternion.identity, Darken(dark, 0.2f));
                mb.Cylinder(new Vector3(x, 0.03f, z), 0.045f, 0.045f, 0.04f, 6, Quaternion.identity, metal);
            }
            for (int i = 0; i < 6; i++)
                mb.Box(new Vector3(-0.75f + i * 0.13f, 0.17f, 0.801f), new Vector3(0.07f, 0.1f, 0.01f), Quaternion.identity, Darken(dark, 0.45f));
            // frame posts: inner edge strip, screws, little braces into the base
            foreach (var x in new[] { -0.85f, 0.85f })
            foreach (var z in new[] { -0.7f, 0.7f })
            {
                mb.ChamferBox(new Vector3(x, 1.15f, z), new Vector3(0.2f, 1.7f, 0.2f), 0.04f, Quaternion.identity, shell);
                mb.Box(new Vector3(x - Mathf.Sign(x) * 0.101f, 1.15f, z), new Vector3(0.01f, 1.5f, 0.08f), Quaternion.identity, shellD);
                foreach (float y in new[] { 0.5f, 1.85f })
                    Z1Art.Screw(mb, new Vector3(x, y, z + Mathf.Sign(z) * 0.1f), Vector3.forward * Mathf.Sign(z), Vector3.right, 0.025f, screw);
                Z2Art.Bar(mb, new Vector3(x - Mathf.Sign(x) * 0.08f, 0.62f, z), new Vector3(x - Mathf.Sign(x) * 0.36f, 0.33f, z), Vector3.forward, 0.08f, 0.04f, shellD, 0.01f);
                // scuffed paint low on the posts
                mb.Box(new Vector3(x, 0.42f, z + Mathf.Sign(z) * 0.101f), new Vector3(0.14f, 0.14f, 0.008f), Quaternion.identity, broken ? Pal.RustDark : Darken(shell, 0.25f));
            }
            // top housing: seams, vents, corner screws, badge, trim stripe
            mb.ChamferBox(new Vector3(0, 2.05f, 0), new Vector3(1.95f, 0.3f, 1.65f), 0.08f, Quaternion.identity, shell, 0f, Lighten(shell, 0.05f));
            mb.Box(new Vector3(0, 2.2f, 0.18f), new Vector3(1.8f, 0.012f, 0.012f), Quaternion.identity, seam);
            foreach (float x in new[] { -0.976f, 0.976f })
                mb.Box(new Vector3(x, 2.05f, 0.1f), new Vector3(0.012f, 0.22f, 0.012f), Quaternion.identity, seam);
            for (int i = 0; i < 6; i++)
                mb.Box(new Vector3(-0.55f + i * 0.13f, 2.203f, -0.35f), new Vector3(0.06f, 0.01f, 0.6f), Quaternion.identity, Darken(dark, 0.3f));
            foreach (float x in new[] { -0.86f, 0.86f })
            foreach (float z in new[] { -0.72f, 0.72f })
                Z1Art.Screw(mb, new Vector3(x, 2.2f, z), Vector3.up, Vector3.right + Vector3.forward * (x * z), 0.03f, screw);
            mb.Box(new Vector3(0, 1.9f, 0.83f), new Vector3(1.9f, 0.08f, 0.03f), Quaternion.identity, trim);
            mb.ChamferBox(new Vector3(-0.55f, 2.07f, 0.828f), new Vector3(0.42f, 0.13f, 0.02f), 0.01f, Quaternion.identity, broken ? Color.Lerp(Pal.Brass, Pal.RustDark, 0.4f) : Pal.Brass);
            mb.Box(new Vector3(-0.58f, 2.07f, 0.84f), new Vector3(0.28f, 0.025f, 0.006f), Quaternion.identity, Darken(Pal.Brass, 0.55f));
            Z1Art.Rivet(mb, new Vector3(-0.73f, 2.07f, 0.838f), Vector3.forward, 0.018f, Darken(Pal.Brass, 0.2f));
            Z1Art.Rivet(mb, new Vector3(-0.37f, 2.07f, 0.838f), Vector3.forward, 0.018f, Darken(Pal.Brass, 0.2f));
            // gantry: twin round rods, belt, motors at the ends, Y rail
            foreach (float z in new[] { -0.1f, 0.1f })
                mb.Cylinder(new Vector3(-0.78f, 1.76f, z), 0.028f, 0.028f, 1.56f, 6, Quaternion.Euler(0, 0, -90), Lighten(metal, 0.2f));
            mb.Box(new Vector3(0, 1.82f, 0), new Vector3(1.5f, 0.014f, 0.035f), Quaternion.identity, dark);
            foreach (float x in new[] { -0.74f, 0.74f })
            {
                mb.ChamferBox(new Vector3(x, 1.76f, 0), new Vector3(0.18f, 0.18f, 0.3f), 0.02f, Quaternion.identity, dark);
                for (int f = 0; f < 3; f++)
                    mb.Box(new Vector3(x, 1.7f + f * 0.06f, 0.153f), new Vector3(0.16f, 0.02f, 0.01f), Quaternion.identity, Lighten(dark, 0.15f));
            }
            mb.Box(new Vector3(0, 1.75f, 0), new Vector3(0.07f, 0.07f, 1.25f), Quaternion.identity, metal);
            float hx = broken ? 0.4f : 0f;
            mb.ChamferBox(new Vector3(hx, 1.62f, 0), new Vector3(0.25f, 0.25f, 0.25f), 0.04f, Quaternion.identity, trim);
            mb.Box(new Vector3(hx, 1.46f, 0.04f), new Vector3(0.12f, 0.08f, 0.12f), Quaternion.identity, Lighten(metal, 0.1f));
            mb.Cylinder(new Vector3(hx, 1.35f, 0), 0.02f, 0.07f, 0.15f, 6, Quaternion.identity, Pal.Brass);
            // bed: plate, print sheet, brass clips, levelling knobs underneath
            mb.Box(new Vector3(0, 0.42f, 0), new Vector3(1.4f, 0.06f, 1.2f), Quaternion.identity, metal);
            mb.Box(new Vector3(0, 0.455f, 0), new Vector3(1.32f, 0.01f, 1.12f), Quaternion.identity, broken ? new Color(0.3f, 0.3f, 0.3f) : new Color(0.22f, 0.24f, 0.25f));
            foreach (var x in new[] { -0.64f, 0.64f })
            foreach (var z in new[] { -0.54f, 0.54f })
            {
                mb.Box(new Vector3(x, 0.462f, z), new Vector3(0.12f, 0.015f, 0.1f), Quaternion.identity, Pal.Brass);
                mb.Cylinder(new Vector3(x, 0.32f, z), 0.06f, 0.06f, 0.07f, 8, Quaternion.identity, Pal.RobotAccent);
            }
            // control panel: housing, bezel, screen (cracked when broken), knob, two buttons
            Quaternion pq = Quaternion.Euler(-15, 0, 0);
            Vector3 pc = new Vector3(0.62f, 0.52f, 0.9f);
            mb.ChamferBox(pc, new Vector3(0.55f, 0.4f, 0.12f), 0.03f, pq, shell);
            mb.Box(pc + pq * new Vector3(-0.05f, 0.03f, 0.06f), new Vector3(0.38f, 0.26f, 0.012f), pq, dark);
            mb.Box(pc + pq * new Vector3(-0.05f, 0.03f, 0.068f), new Vector3(0.32f, 0.2f, 0.01f), pq, broken ? new Color(0.15f, 0.18f, 0.2f) : Pal.RobotEye, broken ? 0f : 0.7f);
            if (broken)
            {
                mb.Box(pc + pq * new Vector3(-0.08f, 0.05f, 0.075f), new Vector3(0.3f, 0.01f, 0.004f), pq * Quaternion.Euler(0, 0, 28), new Color(0.55f, 0.6f, 0.62f));
                mb.Box(pc + pq * new Vector3(0.0f, 0.0f, 0.075f), new Vector3(0.16f, 0.008f, 0.004f), pq * Quaternion.Euler(0, 0, -40), new Color(0.55f, 0.6f, 0.62f));
            }
            mb.Cylinder(pc + pq * new Vector3(0.19f, 0.06f, 0.06f), 0.045f, 0.04f, 0.05f, 8, pq * Quaternion.Euler(90, 0, 0), Pal.Brass);
            mb.Box(pc + pq * new Vector3(0.19f, -0.08f, 0.065f), new Vector3(0.05f, 0.04f, 0.02f), pq, broken ? Darken(Pal.RobotAccent, 0.4f) : Pal.RobotAccent);
            mb.Box(pc + pq * new Vector3(0.12f, -0.08f, 0.065f), new Vector3(0.05f, 0.04f, 0.02f), pq, broken ? Darken(Pal.Teal, 0.4f) : Pal.Teal);
            // spool on a bracket, filament wound on it
            mb.Box(new Vector3(-0.96f, 1.42f, 0), new Vector3(0.05f, 0.42f, 0.14f), Quaternion.identity, metal);
            mb.Cylinder(new Vector3(-0.92f, 1.25f, 0), 0.06f, 0.06f, 0.3f, 8, Quaternion.Euler(0, 0, 90), metal);
            Color spool = broken ? Pal.RustDark : Pal.RobotAccent;
            foreach (float x in new[] { -1.0f, -1.16f })
                mb.Cylinder(new Vector3(x, 1.25f, 0), 0.38f, 0.38f, 0.025f, 14, Quaternion.Euler(0, 0, 90), Darken(dark, 0.1f), Lighten(dark, 0.1f));
            mb.Cylinder(new Vector3(-1.0f, 1.25f, 0), 0.3f, 0.3f, 0.14f, 14, Quaternion.Euler(0, 0, 90), spool, Lighten(spool, 0.1f));
            mb.Cylinder(new Vector3(-1.05f, 1.25f, 0), 0.305f, 0.305f, 0.012f, 14, Quaternion.Euler(0, 0, 90), Darken(spool, 0.15f), null, 0f, 0f, false);
            mb.Cylinder(new Vector3(-0.97f, 1.25f, 0), 0.13f, 0.13f, 0.24f, 8, Quaternion.Euler(0, 0, 90), Pal.Cream);
            // power cable up the back-right post, three clips
            Vector3[] cab = { new Vector3(0.62f, 0.34f, 0.8f), new Vector3(0.95f, 0.34f, 0.62f), new Vector3(0.96f, 1.0f, 0.62f), new Vector3(0.96f, 1.9f, 0.62f) };
            for (int i = 0; i < cab.Length - 1; i++) Z1Art.Rod(mb, cab[i], cab[i + 1], 0.025f, 0.025f, 5, dark);
            foreach (float y in new[] { 0.7f, 1.2f, 1.7f })
                mb.Box(new Vector3(0.96f, y, 0.62f), new Vector3(0.06f, 0.04f, 0.06f), Quaternion.identity, Pal.Brass);
            if (broken)
            {
                // dangling cable, rust streaks, a lost screw
                mb.Box(new Vector3(-0.5f, 1.2f, 0.75f), new Vector3(0.05f, 0.7f, 0.05f), Quaternion.Euler(0, 0, 20), Pal.RobotDark);
                mb.Box(new Vector3(-0.38f, 0.84f, 0.75f), new Vector3(0.07f, 0.06f, 0.07f), Quaternion.Euler(0, 0, 20), Pal.Brass);
                foreach (float x in new[] { -0.3f, 0.45f })
                    mb.Box(new Vector3(x, 1.97f, 0.829f), new Vector3(0.05f, 0.18f, 0.008f), Quaternion.identity, Pal.RustDark);
                mb.Box(new Vector3(0.85f, 0.95f, 0.801f), new Vector3(0.06f, 0.5f, 0.008f), Quaternion.identity, Darken(Pal.RustDark, 0.1f));
            }
        }

        public static void SprinklerMesh(MeshBuilder baseMb, MeshBuilder headMb)
        {
            baseMb.Cylinder(Vector3.zero, 0.55f, 0.45f, 0.15f, 8, Quaternion.identity, Pal.IronDark, Pal.Iron);
            baseMb.Cylinder(new Vector3(0, 0.15f, 0), 0.09f, 0.09f, 1.1f, 8, Quaternion.identity, Pal.Brass);
            baseMb.Cylinder(new Vector3(0, 0.6f, 0), 0.16f, 0.16f, 0.12f, 8, Quaternion.identity, Pal.Teal);
            headMb.Cylinder(Vector3.zero, 0.22f, 0.18f, 0.16f, 8, Quaternion.identity, Pal.Teal, Lighten(Pal.Teal, 0.1f));
            for (int i = 0; i < 3; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 120f, 0);
                headMb.Box(q * new Vector3(0, 0.08f, 0.35f), new Vector3(0.07f, 0.07f, 0.5f), q, Pal.Brass);
                headMb.Cylinder(q * new Vector3(0, 0.08f, 0.6f), 0.06f, 0.04f, 0.1f, 6, q * Quaternion.Euler(70, 0, 0), Pal.Brass);
            }
        }

        public static void BeaconMesh(MeshBuilder mb)
        {
            mb.Cylinder(Vector3.zero, 0.9f, 0.8f, 0.12f, 8, Quaternion.identity, Pal.IronDark, Pal.Iron);
            mb.Ring(new Vector3(0, 0.12f, 0), 0.55f, 0.68f, 0.04f, 16, new Color(0.95f, 0.85f, 0.5f), 0.5f);
            mb.Cylinder(new Vector3(0, 0.12f, 0), 0.07f, 0.06f, 2.4f, 6, Quaternion.identity, Pal.Iron);
            mb.ChamferBox(new Vector3(0, 2.45f, 0.15f), new Vector3(0.75f, 0.05f, 0.55f), 0.02f, Quaternion.Euler(-30, 0, 0), new Color(0.24f, 0.33f, 0.5f));
            mb.Ico(new Vector3(0, 2.62f, -0.1f), Vector3.one * 0.16f, 1, new Color(1f, 0.88f, 0.55f), 0.65f);
            mb.Cylinder(new Vector3(0, 2.42f, -0.1f), 0.12f, 0.08f, 0.08f, 6, Quaternion.identity, Pal.Brass);
        }

        public static void DewCollectorMesh(MeshBuilder mb, MeshBuilder glassMb)
        {
            for (int i = 0; i < 3; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 120f, 0);
                mb.Box(q * new Vector3(0, 0.55f, 0.45f), new Vector3(0.08f, 1.1f, 0.08f), q * Quaternion.Euler(8, 0, 0), Pal.WoodDark);
            }
            mb.Cylinder(new Vector3(0, 0.2f, 0), 0.38f, 0.38f, 0.65f, 10, Quaternion.identity, Pal.Teal, Pal.TealDark);
            mb.Cylinder(new Vector3(0, 0.85f, 0), 0.1f, 0.1f, 0.25f, 6, Quaternion.identity, Pal.Brass);
            glassMb.Cylinder(new Vector3(0, 1.05f, 0), 0.12f, 0.95f, 0.75f, 10, Quaternion.identity, Pal.Glass, null, 0.05f);
            mb.Ring(new Vector3(0, 1.78f, 0), 0.9f, 1.0f, 0.06f, 10, Pal.Brass);
        }

        /// <summary>Clockwork cargo cart (태엽 화물 카트). Wheels and key are separate.</summary>
        public static void CartBody(MeshBuilder mb)
        {
            mb.ChamferBox(new Vector3(0, 0.75f, 0), new Vector3(1.9f, 0.35f, 3.0f), 0.08f, Quaternion.identity, Pal.Teal, 0f, Lighten(Pal.Teal, 0.08f));
            // cargo bed walls (wood)
            mb.ChamferBox(new Vector3(0, 1.15f, -1.45f), new Vector3(1.9f, 0.5f, 0.12f), 0.03f, Quaternion.identity, Pal.WoodLight);
            mb.ChamferBox(new Vector3(-0.92f, 1.15f, -0.55f), new Vector3(0.12f, 0.5f, 1.9f), 0.03f, Quaternion.identity, Pal.WoodLight);
            mb.ChamferBox(new Vector3(0.92f, 1.15f, -0.55f), new Vector3(0.12f, 0.5f, 1.9f), 0.03f, Quaternion.identity, Pal.WoodLight);
            mb.ChamferBox(new Vector3(0, 1.0f, 0.4f), new Vector3(1.9f, 0.2f, 0.12f), 0.03f, Quaternion.identity, Pal.Wood);
            // seat
            mb.ChamferBox(new Vector3(0, 1.0f, 0.95f), new Vector3(0.9f, 0.18f, 0.7f), 0.06f, Quaternion.identity, Pal.RobotAccent);
            mb.ChamferBox(new Vector3(0, 1.35f, 0.62f), new Vector3(0.9f, 0.6f, 0.12f), 0.05f, Quaternion.identity, Pal.RobotAccent);
            // front bumper + lamp
            mb.ChamferBox(new Vector3(0, 0.7f, 1.55f), new Vector3(1.7f, 0.25f, 0.15f), 0.05f, Quaternion.identity, Pal.Brass);
            mb.Ico(new Vector3(0, 0.95f, 1.5f), new Vector3(0.18f, 0.18f, 0.12f), 1, new Color(1f, 0.9f, 0.6f), 0.6f);
            // axles
            mb.Box(new Vector3(0, 0.45f, 1.0f), new Vector3(2.1f, 0.1f, 0.1f), Quaternion.identity, Pal.IronDark);
            mb.Box(new Vector3(0, 0.45f, -1.0f), new Vector3(2.1f, 0.1f, 0.1f), Quaternion.identity, Pal.IronDark);
            // gear decoration on side
            foreach (float x in new[] { -0.97f, 0.97f })
                mb.Cylinder(new Vector3(x, 0.75f, 0), 0.22f, 0.22f, 0.05f, 10, Quaternion.Euler(0, 0, x > 0 ? -90 : 90), Pal.Brass);
        }

        public static void Wheel(MeshBuilder mb)
        {
            mb.Cylinder(new Vector3(-0.14f, 0, 0), 0.45f, 0.45f, 0.28f, 10, Quaternion.Euler(0, 0, -90), Pal.RobotDark, Pal.Iron);
            mb.Cylinder(new Vector3(-0.16f, 0, 0), 0.2f, 0.2f, 0.32f, 8, Quaternion.Euler(0, 0, -90), Pal.Brass);
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * 360f;
                Quaternion q = Quaternion.Euler(a, 0, 0);
                mb.Box(q * new Vector3(0, 0.42f, 0), new Vector3(0.32f, 0.08f, 0.16f), q, Darken(Pal.RobotDark, 0.1f));
            }
        }

        public static void WindKey(MeshBuilder mb)
        {
            mb.Cylinder(Vector3.zero, 0.06f, 0.06f, 0.35f, 6, Quaternion.Euler(-90, 0, 0), Pal.Brass);
            foreach (float s in new[] { -1f, 1f })
                mb.Ico(new Vector3(s * 0.22f, 0, -0.38f), new Vector3(0.2f, 0.25f, 0.05f), 1, Pal.Brass);
            mb.Box(new Vector3(0, 0, -0.38f), new Vector3(0.5f, 0.1f, 0.06f), Quaternion.identity, Pal.Brass);
        }
    }
}
