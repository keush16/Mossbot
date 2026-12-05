using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Zone 2 〈공구 창고〉 (start): a dim tin-roofed tool shed on the raised 10 m level, east of the ramp,
    /// bearings Z2B0..Z2B1 around the core tree. Iron shelf aisles, copper coil spools, the skylight gear (landmark).
    /// Dark until the skylight gear is repaired; then the roof hatch opens and the sun pours in.
    /// The door toward Zone 3 stays shut (preview only).
    /// </summary>
    public partial class World
    {
        public const float Z2B0 = 72f, Z2B1 = 128f, Z2R0 = 36f, Z2R1 = 80f;
        public const float Z2Floor = RampH + 0.02f, Z2Roof = 27f;
        // the roof hatch over the skylight bay (polar cells), and where its sun pool lands on the floor
        const float HoleB0 = 96f, HoleB1 = 104f, HoleR0 = 44f, HoleR1 = 52f;

        public SkylightGear Skylight;
        public Vector3 Z2Door => Polar(73.5f, 57f, Z2Floor);
        public Vector3 Z3Door => Polar(127f, 57f, Z2Floor);
        public bool SkylightOpen { get; private set; }

        Light fillLight;
        Transform[] hatchLeaves;
        Transform bigGear, smallGear;
        Light skySpot;
        readonly List<Light> lamps = new List<Light>();
        readonly List<GameObject> skyOnly = new List<GameObject>();
        float mood, skyT, flickerT;
        Color[] baseAmb;
        Color baseFog;
        float baseFogStart, baseFogEnd, baseFill;

        /// <summary>Inside the warehouse (on its raised floor), with an optional margin in metres.</summary>
        public static bool InZ2(Vector3 p, float margin = 0f)
        {
            if (p.y < RampH - 3f) return false;
            float r = TreeDist(p.x, p.z);
            if (r < Z2R0 - margin || r > Z2R1 + margin) return false;
            float b = Bearing(p.x, p.z);
            float m = margin / Mathf.Max(r, 1f) * Mathf.Rad2Deg;
            return b > Z2B0 - m && b < Z2B1 + m;
        }

        /// <summary>Warehouse floor or the ramp-top platform (for placing machines up there).</summary>
        public static bool OnUpperLevel(Vector3 p)
        {
            if (p.y < RampH - 1.5f) return false;
            if (InZ2(p, -1.5f)) return true;
            var l = RampLocal(p.x, p.z);
            return l.x > RampLen + 0.5f && Mathf.Abs(l.y) < RampHalfW - 0.8f;
        }

        public Vector3 Z2(float b, float r, float y = 0f) => Polar(b, r, Z2Floor + y);

        // ------------------------------------------------------------------ build
        void BuildZone2()
        {
            var root = new GameObject("Zone2").transform;
            root.SetParent(Props_, false);
            BuildZ2Shell(root);
            BuildZ2Shelves(root);
            BuildZ2Clutter(root);
            BuildZ2Skylight(root);
            BuildZ2Lamps(root);
            BuildZ3Door(root);
            BuildZ2Sections(root);

            // resources: 구리 코일 12, 고철 28, 유리 10 — aisle bits, plus spare 8 so required + optional crafts still leave enough for the leaf boat
            float[,] copper = { { 85.9f, 60.3f, 2 }, { 73.7f, 72.3f, 1 }, { 118.2f, 57.5f, 1 }, { 117.6f, 70.6f, 1 }, { 101.3f, 68.4f, 1 }, { 113.9f, 62.2f, 1 }, { 94.3f, 70.8f, 1 }, { 120.5f, 42.0f, 1 }, { 106.8f, 50.3f, 1 }, { 100.4f, 53.8f, 1 }, { 121.9f, 61.3f, 1 } };
            float[,] scrap = { { 77.8f, 70.8f, 2 }, { 83.7f, 54.7f, 2 }, { 106.0f, 44.4f, 1 }, { 121.4f, 53.5f, 1 }, { 95.0f, 54.5f, 1 }, { 107.8f, 62.4f, 1 }, { 103.2f, 63.4f, 1 }, { 85.8f, 50.3f, 1 }, { 93.9f, 51.9f, 1 }, { 85.2f, 43.0f, 1 }, { 116.6f, 72.4f, 1 }, { 116.5f, 52.2f, 1 }, { 86.6f, 73.3f, 1 }, { 82.3f, 70.5f, 1 }, { 122.8f, 71.0f, 1 }, { 76.0f, 43.2f, 1 }, { 77.7f, 58.6f, 1 }, { 111.7f, 53.6f, 1 }, { 74.4f, 52.2f, 2 }, { 82.4f, 57.2f, 2 }, { 98.6f, 43.2f, 2 }, { 114.2f, 58.6f, 2 } };
            float[,] glass = { { 111.6f, 42.4f, 1 }, { 98.3f, 72.2f, 1 }, { 89.9f, 55.4f, 1 }, { 90.4f, 73.7f, 1 }, { 91.6f, 41.8f, 1 }, { 118.3f, 63.9f, 1 }, { 80.9f, 62.6f, 1 }, { 101.7f, 73.9f, 1 }, { 126.4f, 72.3f, 1 }, { 99.1f, 42.9f, 1 } };
            for (int i = 0; i < copper.GetLength(0); i++) CopperNode(Z2(copper[i, 0], copper[i, 1]), (int)copper[i, 2], 501 + i * 7);
            for (int i = 0; i < scrap.GetLength(0); i++) ScrapNode(Z2(scrap[i, 0], scrap[i, 1]), (int)scrap[i, 2], 531 + i * 7);
            for (int i = 0; i < glass.GetLength(0); i++) GlassNode(Z2(glass[i, 0], glass[i, 1]), (int)glass[i, 2], 571 + i * 7);

            var motes = Fx.DustMotes(root, Z2(100f, 58f, 8f), new Vector3(40f, 14f, 40f), 500);
            motes.transform.rotation = Quaternion.Euler(0, 100f, 0);
        }

        /// <summary>Copper coil spool(s) (구리 코일).</summary>
        public ResourceNode CopperNode(Vector3 p, int amount, int seed)
        {
            var mb = new MeshBuilder();
            var rng = new Rng(seed);
            Color cu = ResInfo.Color(Res.Copper), cuD = Props.Darken(cu, 0.25f), cuL = Props.Lighten(cu, 0.15f);
            for (int i = 0; i < amount; i++)
            {
                Vector2 o = amount > 1 ? rng.InCircle(0.5f) : Vector2.zero;
                bool lying = (seed + i) % 2 == 0;
                Quaternion q = lying ? Quaternion.Euler(0, rng.R(0, 360), 90f) : Quaternion.Euler(0, rng.R(0, 360), 0);
                Vector3 c = new Vector3(o.x + i * 0.75f - (amount - 1) * 0.35f, lying ? 0.42f : 0f, o.y);
                Vector3 up = q * Vector3.up;
                Vector3 b0 = lying ? c - up * 0.32f : c;
                // wooden flanges + copper winding + core
                mb.Cylinder(b0, 0.42f, 0.42f, 0.08f, 12, q, Pal.WoodLight, Pal.Wood);
                mb.Cylinder(b0 + up * 0.56f, 0.42f, 0.42f, 0.08f, 12, q, Pal.WoodLight, Pal.Wood);
                mb.Cylinder(b0 + up * 0.08f, 0.33f, 0.33f, 0.48f, 12, q, cu, cuL);
                for (int k = 0; k < 3; k++)
                    mb.Cylinder(b0 + up * (0.12f + k * 0.15f), 0.345f, 0.345f, 0.035f, 12, q, cuD);
                mb.Cylinder(b0 - up * 0.02f, 0.09f, 0.09f, 0.68f, 6, q, Pal.WoodDark);
            }
            // a loose curl of wire on the floor
            mb.Ring(new Vector3(0.55f, 0.02f, -0.45f), 0.22f, 0.27f, 0.05f, 10, cu);
            return ResourceNode.Create(Nodes, p, Res.Copper, amount, mb, MatLib.VLitSpec, 0.6f + amount * 0.1f);
        }

        // ---- walls, floor, roof
        void BuildZ2Shell(Transform root)
        {
            var floor = new MeshBuilder();
            var rng = new Rng(212);
            const float db = 2f, dr = 4f;
            for (float b = Z2B0 - 0.6f; b < Z2B1 + 0.6f - 0.01f; b += db)
            for (float r = Z2R0 - 0.5f; r < Z2R1 + 0.5f - 0.01f; r += dr)
            {
                float b1 = Mathf.Min(b + db, Z2B1 + 0.6f), r1 = Mathf.Min(r + dr, Z2R1 + 0.5f);
                Vector3 a = Polar(b, r, Z2Floor), bq = Polar(b1, r, Z2Floor), cq = Polar(b1, r1, Z2Floor), d = Polar(b, r1, Z2Floor);
                float n = Noise.Hash01((int)(b * 3), (int)r, 4, 9);
                Color k = Color.Lerp(new Color(0.56f, 0.54f, 0.5f), new Color(0.63f, 0.6f, 0.55f), n);
                if (Noise.Hash01((int)(b * 5), (int)r, 7, 2) > 0.86f) k = Color.Lerp(k, Pal.RustDark, 0.25f);   // oil / rust stains
                floor.TriRaw(a, d, cq, MeshBuilder.Col(k));
                floor.TriRaw(a, cq, bq, MeshBuilder.Col(Props.Darken(k, 0.03f)));
            }
            var fgo = Props.Spawn("Z2Floor", floor, root, Vector3.zero, Quaternion.identity, MatLib.VLit, true, false);
            fgo.layer = 10;
            // painted aisle lines on the main aisle
            var paint = new MeshBuilder();
            for (float b = Z2B0 + 4f; b < Z2B1 - 4f; b += 3f)
                foreach (float r in new[] { 50.2f, 63.8f })
                {
                    Vector3 p0 = Polar(b, r, Z2Floor + 0.015f), p1 = Polar(b + 1.6f, r, Z2Floor + 0.015f);
                    paint.Box((p0 + p1) * 0.5f, new Vector3(0.22f, 0.01f, (p1 - p0).magnitude), Quaternion.LookRotation(p1 - p0), new Color(0.86f, 0.72f, 0.32f));
                }
            Props.Spawn("Z2Paint", paint, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);

            // corrugated walls on a brick footing: inner (toward the tree) and outer (toward the glass) arcs
            var wall = new MeshBuilder();
            var brick = new MeshBuilder();
            Color tin = new Color(0.58f, 0.3f, 0.22f), tinIn = new Color(0.42f, 0.38f, 0.35f);
            foreach (float r in new[] { Z2R0, Z2R1 })
            {
                bool outer = r > 50f;
                for (float b = Z2B0; b < Z2B1 - 0.01f; b += 2f)
                {
                    Vector3 p0 = Polar(b, r), p1 = Polar(b + 2f, r);
                    Quaternion q = Quaternion.LookRotation(p1 - p0);
                    float len = (p1 - p0).magnitude + 0.08f;
                    Vector3 mid = (p0 + p1) * 0.5f;
                    Vector3 outward = (mid - TreeC); outward.y = 0; outward.Normalize();
                    float side = outer ? 1f : -1f;   // +: away from the tree
                    // brick footing from the greenhouse floor up to the warehouse floor
                    for (int row = 0; row < 9; row++)
                    {
                        Color bc = Pal.Jit(Pal.Brick, 0.08f, Noise.Hash01((int)b, row, (int)r, 5));
                        brick.ChamferBox(mid + Vector3.up * (-1.0f + row * 1.22f) + outward * side * 0.05f, new Vector3(1.1f, 1.12f, len - 0.05f), 0.07f, q, bc);
                    }
                    // tin sheet: inside face grey, outside face rust-red, vertical ribs on both faces
                    wall.Box(mid + Vector3.up * ((Z2Floor + Z2Roof) * 0.5f), new Vector3(0.8f, Z2Roof - Z2Floor, len), q, Pal.Jit(tin, 0.04f, Noise.Hash01((int)b, 1, 2, 3)));
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 rp = Vector3.Lerp(p0, p1, (k + 0.5f) / 3f);
                        wall.Box(rp + Vector3.up * ((Z2Floor + Z2Roof) * 0.5f) + outward * side * 0.45f, new Vector3(0.12f, Z2Roof - Z2Floor, 0.25f), q, Props.Darken(tin, 0.12f));
                        wall.Box(rp + Vector3.up * ((Z2Floor + Z2Roof) * 0.5f) - outward * side * 0.45f, new Vector3(0.12f, Z2Roof - Z2Floor, 0.25f), q, tinIn);
                    }
                    AddBoxRot(mid + Vector3.up * ((Z2Floor + Z2Roof) * 0.5f + 4f), new Vector3(1.2f, Z2Roof - Z2Floor + 8f, len + 0.1f), q, 0);
                    AddBoxRot(mid + Vector3.up * 4.4f, new Vector3(1.2f, 11f, len + 0.1f), q, 0);
                }
            }
            // radial end walls: west (door from the ramp platform) and east (toward Zone 3)
            const float doorR0 = 52.1f, doorR1 = 61.6f, doorTop = 9f;
            foreach (float b in new[] { Z2B0, Z2B1 })
            {
                Quaternion q = Quaternion.Euler(0, b, 0);
                bool west = b < 100f;
                for (float r = Z2R0 - 0.5f; r < Z2R1 + 0.5f - 0.01f; r += 2f)
                {
                    float rm = r + 1f;
                    bool inDoor = rm > doorR0 && rm < doorR1;   // west: from the ramp · east: toward Zone 3
                    Vector3 c = Polar(b, rm);
                    if (!inDoor)
                    {
                        for (int row = 0; row < 9; row++)
                            brick.ChamferBox(c + Vector3.up * (-1.0f + row * 1.22f), new Vector3(1.1f, 1.12f, 2.02f), 0.07f, q, Pal.Jit(Pal.Brick, 0.08f, Noise.Hash01((int)r, row, (int)b, 6)));
                        wall.Box(c + Vector3.up * ((Z2Floor + Z2Roof) * 0.5f), new Vector3(0.8f, Z2Roof - Z2Floor, 2.04f), q, Pal.Jit(tin, 0.04f, Noise.Hash01((int)r, 3, 2, 3)));
                        AddBoxRot(c + Vector3.up * 13f, new Vector3(1.2f, 30f, 2.1f), q, 0);
                    }
                    else
                    {
                        // lintel over the open door
                        float y0 = Z2Floor + doorTop;
                        wall.Box(c + Vector3.up * ((y0 + Z2Roof) * 0.5f), new Vector3(0.8f, Z2Roof - y0, 2.04f), q, Pal.Jit(tin, 0.04f, Noise.Hash01((int)r, 3, 2, 3)));
                        AddBoxRot(c + Vector3.up * ((y0 + Z2Roof) * 0.5f), new Vector3(1.2f, Z2Roof - y0, 2.1f), q, 0);
                    }
                    wall.Box(c + Vector3.up * ((Z2Floor + Z2Roof) * 0.5f) + Quaternion.Euler(0, b + 90f, 0) * Vector3.forward * (west ? 0.45f : -0.45f),
                        new Vector3(0.25f, inDoor ? 0.01f : Z2Roof - Z2Floor, 0.12f), q, tinIn);
                }
            }
            // door frame: steel jambs, a header beam with a stencilled sign, and the rolled-up door drum
            Vector3 j0 = Polar(Z2B0, doorR0, 0), j1 = Polar(Z2B0, doorR1, 0);
            var frame = new MeshBuilder();
            Quaternion wq = Quaternion.Euler(0, Z2B0, 0);
            foreach (var j in new[] { j0, j1 })
                frame.ChamferBox(j + Vector3.up * (Z2Floor + doorTop * 0.5f), new Vector3(1.3f, doorTop + 0.6f, 0.7f), 0.1f, wq, Pal.IronDark);
            Vector3 jm = (j0 + j1) * 0.5f;
            Vector3 westOut = Quaternion.Euler(0, Z2B0 - 90f, 0) * Vector3.forward;
            frame.ChamferBox(jm + Vector3.up * (Z2Floor + doorTop + 0.4f), new Vector3(1.4f, 0.9f, doorR1 - doorR0 + 1.2f), 0.1f, wq, Pal.IronDark);
            frame.Cylinder(jm + Vector3.up * (Z2Floor + doorTop + 1.6f) + westOut * 0.6f - wq * Vector3.forward * (doorR1 - doorR0) * 0.5f, 1.0f, 1.0f, doorR1 - doorR0, 10,
                wq * Quaternion.Euler(90f, 0, 0), new Color(0.5f, 0.27f, 0.2f), Pal.IronDark);
            frame.ChamferBox(jm + Vector3.up * (Z2Floor + doorTop + 4.2f) + westOut * 0.55f, new Vector3(0.2f, 2.4f, 7.5f), 0.08f, wq, Pal.Cream);
            frame.Box(jm + Vector3.up * (Z2Floor + doorTop + 4.6f) + westOut * 0.67f, new Vector3(0.04f, 0.4f, 5.6f), wq, Pal.RobotAccent);
            frame.Box(jm + Vector3.up * (Z2Floor + doorTop + 3.8f) + westOut * 0.67f, new Vector3(0.04f, 0.6f, 4.4f), wq, Pal.RobotDark);
            // hazard stripes on the jambs
            foreach (var j in new[] { j0, j1 })
                for (int k = 0; k < 4; k++)
                    frame.Box(j + Vector3.up * (Z2Floor + 0.6f + k * 1.1f) + westOut * 0.36f, new Vector3(0.04f, 0.45f, 1.32f), wq * Quaternion.Euler(30f, 0, 0), new Color(0.92f, 0.75f, 0.25f));
            Props.Spawn("Z2DoorFrame", frame, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, true);
            Props.Spawn("Z2Walls", wall, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("Z2Footing", brick, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);

            // roof: tin sheets on radial trusses, with the hatch bay left open (closed by the hatch leaves)
            var roof = new MeshBuilder();
            var truss = new MeshBuilder();
            for (float b = Z2B0 - 1f; b < Z2B1 + 1f - 0.01f; b += 4f)
            for (float r = Z2R0 - 1f; r < Z2R1 + 1f - 0.01f; r += 4f)
            {
                float bm = b + 2f, rm = r + 2f;
                if (bm > HoleB0 && bm < HoleB1 && rm > HoleR0 && rm < HoleR1) continue;
                Vector3 c = Polar(bm, rm, Z2Roof + 0.3f);
                float w = 2f * rm * Mathf.Tan(2f * Mathf.Deg2Rad) + 0.12f;
                Color top = Pal.Jit(new Color(0.55f, 0.33f, 0.26f), 0.05f, Noise.Hash01((int)b, (int)r, 8, 1));
                roof.Box(c, new Vector3(w, 0.6f, 4.06f), Quaternion.Euler(0, bm, 0), MeshBuilder.Col(top), MeshBuilder.Col(new Color(0.24f, 0.22f, 0.21f)));
            }
            for (float b = Z2B0 + 4f; b < Z2B1 - 0.01f; b += 8f)
            {
                Beam(truss, Polar(b, Z2R0 + 0.5f, Z2Roof - 0.6f), Polar(b, Z2R1 - 0.5f, Z2Roof - 0.6f), 0.55f, Pal.IronDark);
                Beam(truss, Polar(b, Z2R0 + 0.5f, Z2Roof - 3.2f), Polar(b, Z2R1 - 0.5f, Z2Roof - 3.2f), 0.35f, Pal.IronDark);
                for (float r = Z2R0 + 2f; r < Z2R1 - 3f; r += 6f)
                    Beam(truss, Polar(b, r, Z2Roof - 3.2f), Polar(b, r + 6f, Z2Roof - 0.6f), 0.22f, Pal.Iron);
                // wall columns
                foreach (float r in new[] { Z2R0 + 0.75f, Z2R1 - 0.75f })
                    truss.ChamferBox(Polar(b, r, (Z2Floor + Z2Roof) * 0.5f), new Vector3(0.7f, Z2Roof - Z2Floor, 0.7f), 0.08f, Quaternion.Euler(0, b, 0), Pal.IronDark);
            }
            foreach (float r in new[] { 44f, 58f, 72f })
                for (float b = Z2B0; b < Z2B1 - 0.01f; b += 4f)
                    Beam(truss, Polar(b, r, Z2Roof - 0.75f), Polar(b + 4f, r, Z2Roof - 0.75f), 0.3f, Pal.Iron);
            var rgo = Props.Spawn("Z2Roof", roof, root, Vector3.zero, Quaternion.identity, MatLib.VLit, true);
            Props.Spawn("Z2Truss", truss, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            rgo.layer = 0;
        }

        // ---- iron shelving aisles
        void BuildZ2Shelves(Transform root)
        {
            var iron = new MeshBuilder();    // painted uprights, beams, side frames, bolts (spec)
            var deck = new MeshBuilder();    // wooden shelf boards (matte)
            var goods = new MeshBuilder();
            var rng = new Rng(2202);
            // (b0, b1, centre r, back-braced)
            float[,] rows =
            {
                { 73.5f, 126.5f, 38.7f, 1 },
                { 74f, 86f, 47f, 0 }, { 91f, 104f, 47f, 0 }, { 109f, 126.5f, 47f, 0 },
                { 74f, 81f, 67f, 0 }, { 86f, 99f, 67f, 0 }, { 104f, 117f, 67f, 0 }, { 122f, 126.5f, 67f, 0 },
                { 73.5f, 126.5f, 77f, 1 }
            };
            const float depth = 3f, height = 12f;
            float[] levels = { 0.35f, 3.3f, 6.3f, 9.3f, 12f };
            Color boltC = new Color(0.62f, 0.6f, 0.52f);
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                float b0 = rows[i, 0], b1 = rows[i, 1], rc = rows[i, 2];
                bool braced = rows[i, 3] > 0.5f;
                float arc = (b1 - b0) * Mathf.Deg2Rad * rc;
                int bays = Mathf.Max(1, Mathf.RoundToInt(arc / 4.2f));
                float step = (b1 - b0) / bays;
                Color green = Pal.Jit(Z2Art.RackGreen, 0.05f, Noise.Hash01(i, 7, 1, 3));
                Color beamC = Pal.Jit(Z2Art.RackBeam, 0.05f, Noise.Hash01(i, 7, 2, 3));
                // the wall-side face of a back-braced row (its uprights on that side get no slots)
                float backX = rc < 50f ? 1f : -1f;

                // ---- upright frames at every bay boundary (shared by neighbouring bays)
                for (int k = 0; k <= bays; k++)
                {
                    float bk = b0 + k * step;
                    Quaternion q = Quaternion.Euler(0, bk + 90f, 0);   // local z = tangential (clockwise), local x = radial inward
                    float zin = k == 0 ? 0.17f : k == bays ? -0.17f : 0f;
                    Vector3 c = Z2(bk, rc) + q * new Vector3(0, 0, zin);
                    Vector3 fx = q * Vector3.right, fz = q * Vector3.forward;
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        float xo = sx * (depth * 0.5f - 0.035f);
                        Vector3 up = c + fx * xo;
                        // C-channel: face plate toward the aisle + a web going into the shelf
                        iron.ChamferBox(up + Vector3.up * (height * 0.5f + 0.2f), new Vector3(0.07f, height + 0.4f, 0.32f), 0.015f, q, green);
                        iron.Box(up - fx * sx * 0.15f + fz * 0.13f + Vector3.up * (height * 0.5f + 0.2f), new Vector3(0.3f, height + 0.4f, 0.06f), q, Props.Darken(green, 0.18f));
                        // rust creeping up from the floor, and the bolted base plate
                        float rh = 0.55f + Noise.Hash01(i, k, (int)(sx * 3), 9) * 0.6f;
                        iron.Box(up + Vector3.up * (rh * 0.5f + 0.02f), new Vector3(0.08f, rh, 0.33f), q, Pal.Jit(Z2Art.RustBrown, 0.08f, Noise.Hash01(i, k, 2, 5)));
                        iron.Box(up + Vector3.up * (rh * 0.3f + 0.02f) + fz * 0.05f, new Vector3(0.085f, rh * 0.6f, 0.2f), q, Props.Darken(Z2Art.RustBrown, 0.15f));
                        iron.ChamferBox(up - fx * sx * 0.12f + Vector3.up * 0.04f, new Vector3(0.55f, 0.08f, 0.55f), 0.02f, q, Z2Art.BlackIron);
                        foreach (float bz in new[] { -0.17f, 0.17f })
                            iron.Box(up - fx * sx * 0.12f + fz * bz + Vector3.up * 0.1f, new Vector3(0.09f, 0.05f, 0.09f), q, boltC);
                        // punched slots on the aisle face
                        if (!(braced && sx == backX))
                            for (float y = 1.2f; y < height - 0.4f; y += 1.5f)
                                iron.Box(up + fx * sx * 0.037f + Vector3.up * y, new Vector3(0.01f, 0.22f, 0.08f), q, Props.Darken(green, 0.6f));
                    }
                    // side frame: two ties + zig-zag braces between the front and back uprights
                    Vector3 pa = c - fx * (depth * 0.5f - 0.12f) + fz * 0.13f, pb = c + fx * (depth * 0.5f - 0.12f) + fz * 0.13f;
                    float[] ys = { 0.9f, 3.9f, 6.9f, 9.9f, 11.6f };
                    Z2Art.Bar(iron, pa + Vector3.up * ys[0], pb + Vector3.up * ys[0], fz, 0.12f, 0.05f, Props.Darken(green, 0.08f), 0f);
                    Z2Art.Bar(iron, pa + Vector3.up * ys[4], pb + Vector3.up * ys[4], fz, 0.12f, 0.05f, Props.Darken(green, 0.08f), 0f);
                    for (int s = 0; s < 4; s++)
                    {
                        bool e = s % 2 == 0;
                        Z2Art.Bar(iron, (e ? pa : pb) + Vector3.up * ys[s], (e ? pb : pa) + Vector3.up * ys[s + 1], fz, 0.09f, 0.045f, Props.Darken(green, 0.12f), 0f);
                    }
                }

                // ---- per bay: beams, connectors, deck boards, back braces, goods
                for (int k = 0; k < bays; k++)
                {
                    float ba = b0 + k * step, bb = ba + step, bm = (ba + bb) * 0.5f;
                    Quaternion q = Quaternion.Euler(0, bm + 90f, 0);
                    Quaternion qa = Quaternion.Euler(0, ba + 90f, 0), qb = Quaternion.Euler(0, bb + 90f, 0);
                    Vector3 c = Z2(bm, rc);
                    float w = 2f * rc * Mathf.Sin(step * 0.5f * Mathf.Deg2Rad);
                    float za = k == 0 ? 0.17f : 0f, zb = k == bays - 1 ? -0.17f : 0f;
                    foreach (float y in levels)
                    {
                        foreach (float sx in new[] { -1f, 1f })
                        {
                            float xo = sx * (depth * 0.5f - 0.07f);
                            Vector3 p0 = Z2(ba, rc) + qa * new Vector3(xo, y - 0.12f, za + 0.16f);
                            Vector3 p1 = Z2(bb, rc) + qb * new Vector3(xo, y - 0.12f, zb - 0.16f);
                            Vector3 nrm = q * Vector3.right * sx;
                            Z2Art.Bar(iron, p0, p1, nrm, 0.34f, 0.1f, beamC, 0f);
                            Z2Art.Bar(iron, p0 + Vector3.up * 0.15f + nrm * 0.055f, p1 + Vector3.up * 0.15f + nrm * 0.055f, nrm, 0.05f, 0.02f, Props.Lighten(beamC, 0.22f), 0f);
                            // end connectors with two bolts each
                            foreach (var (pe, qe) in new[] { (p0, qa), (p1, qb) })
                            {
                                Vector3 cp = pe + nrm * 0.06f;
                                iron.Box(cp, new Vector3(0.03f, 0.42f, 0.16f), qe, Props.Darken(beamC, 0.2f));
                                iron.Box(cp + nrm * 0.025f + Vector3.up * 0.1f, new Vector3(0.04f, 0.07f, 0.07f), qe, boltC);
                                iron.Box(cp + nrm * 0.025f - Vector3.up * 0.1f, new Vector3(0.04f, 0.07f, 0.07f), qe, boltC);
                            }
                        }
                        // three wooden deck boards across the depth
                        float bw = (depth - 0.2f - 2f * 0.05f) / 3f;
                        for (int p = 0; p < 3; p++)
                        {
                            Color dc = Pal.Jit(Z2Art.DeckWood, 0.07f, Noise.Hash01(i * 31 + k, p, (int)(y * 10), 4));
                            float px = -depth * 0.5f + 0.1f + bw * 0.5f + p * (bw + 0.05f);
                            deck.Box(c + q * new Vector3(px, y + 0.05f, (za + zb) * 0.5f), new Vector3(bw, 0.08f, w - 0.36f - Mathf.Abs(za) - Mathf.Abs(zb)), q,
                                Z2Art.Col32(Props.Lighten(dc, 0.06f)), Z2Art.Col32(Props.Darken(dc, 0.12f)));
                        }
                    }
                    if (braced)
                    {
                        float bx = backX * (depth * 0.5f - 0.02f);   // back side, against the wall
                        Vector3 nb = q * Vector3.right * backX;
                        for (int s = 0; s < 2; s++)
                        {
                            float y0 = 0.6f + s * 5.6f, y1 = y0 + 5.6f;
                            Vector3 l0 = Z2(ba, rc) + qa * new Vector3(bx, y0, za + 0.2f), r0 = Z2(bb, rc) + qb * new Vector3(bx, y0, zb - 0.2f);
                            Vector3 l1 = Z2(ba, rc) + qa * new Vector3(bx, y1, za + 0.2f), r1 = Z2(bb, rc) + qb * new Vector3(bx, y1, zb - 0.2f);
                            Z2Art.Bar(iron, l0, r1, nb, 0.12f, 0.035f, Props.Darken(green, 0.15f), 0f);
                            Z2Art.Bar(iron, r0, l1, nb, 0.12f, 0.035f, Props.Darken(green, 0.2f), 0f);
                            iron.Box((l0 + r1) * 0.5f + nb * 0.03f, new Vector3(0.05f, 0.12f, 0.12f), q, boltC);
                        }
                    }
                    // goods on the shelves
                    for (int l = 0; l < levels.Length - 1; l++)
                    {
                        float y = levels[l] + 0.09f;
                        float z = -w * 0.5f + 0.4f;
                        while (z < w * 0.5f - 0.5f)
                        {
                            float kind = rng.F();
                            float sz;
                            if (kind < 0.28f)
                            {   // cardboard box (taped) / wooden box (slatted)
                                float bw = rng.R(1.0f, 1.8f), bh = rng.R(0.9f, 2.2f), bd = rng.R(1.6f, 2.6f);
                                bool card = rng.Chance(0.5f);
                                Color col = card ? Pal.Jit(new Color(0.74f, 0.58f, 0.39f), 0.06f, rng.F()) : Pal.Jit(Z2Art.CrateWood, 0.06f, rng.F());
                                Quaternion qq = q * Quaternion.Euler(0, rng.R(-6, 6), 0);
                                Vector3 bc = c + q * new Vector3(rng.R(-0.2f, 0.2f), y + bh * 0.5f, z + bw * 0.5f);
                                goods.ChamferBox(bc, new Vector3(bd, bh, bw), card ? 0.04f : 0.03f, qq, col, 0f, Props.Lighten(col, 0.07f));
                                if (card)
                                {
                                    Color tape = Pal.Jit(new Color(0.9f, 0.8f, 0.55f), 0.04f, rng.F());
                                    // flap seam along the top and darker folded edges on the aisle faces
                                    goods.Box(bc + qq * new Vector3(0, bh * 0.5f + 0.004f, 0), new Vector3(bd + 0.004f, 0.008f, 0.03f), qq, Props.Darken(col, 0.35f));
                                    foreach (float sw in new[] { -1f, 1f })
                                        goods.Box(bc + qq * new Vector3(0, bh * 0.5f - 0.03f, sw * (bw * 0.5f + 0.004f)), new Vector3(bd - 0.1f, 0.025f, 0.008f), qq, Props.Darken(col, 0.25f));
                                    goods.Box(bc + qq * new Vector3(0, bh * 0.5f + 0.006f, 0), new Vector3(bd + 0.01f, 0.012f, 0.24f), qq, tape);
                                    foreach (float sx in new[] { -1f, 1f })
                                        goods.Box(bc + qq * new Vector3(sx * (bd * 0.5f + 0.006f), bh * 0.5f - 0.22f, 0), new Vector3(0.012f, 0.44f, 0.24f), qq, tape);
                                    if (rng.Chance(0.6f))
                                        goods.Box(bc + qq * new Vector3(-(bd * 0.5f + 0.008f), -bh * 0.12f, bw * 0.18f), new Vector3(0.012f, 0.28f, 0.42f), qq, Pal.Cream);
                                }
                                else
                                {
                                    Color slat = Props.Darken(col, 0.22f);
                                    foreach (float sx in new[] { -1f, 1f })
                                    {
                                        foreach (float sy in new[] { -0.36f, 0.36f })
                                            goods.Box(bc + qq * new Vector3(sx * (bd * 0.5f + 0.02f), bh * sy, 0), new Vector3(0.05f, Mathf.Min(0.22f, bh * 0.18f), bw + 0.02f), qq, slat);
                                        foreach (float sw in new[] { -1f, 1f })
                                            goods.Box(bc + qq * new Vector3(sx * (bd * 0.5f + 0.022f), 0, sw * (bw * 0.5f - 0.08f)), new Vector3(0.05f, bh, 0.16f), qq, slat);
                                    }
                                }
                                sz = bw;
                            }
                            else if (kind < 0.46f)
                            {   // paint tins with a rim and a label
                                float r0 = rng.R(0.35f, 0.55f), h0 = rng.R(0.6f, 1.0f);
                                Color[] cans = { Pal.Teal, Pal.RobotAccent, Pal.FlowerYellow, Pal.Cream, Pal.FlowerPink };
                                Color cc = cans[rng.I(0, cans.Length)];
                                Vector3 bp = c + q * new Vector3(rng.R(-0.6f, 0.6f), y, z + r0);
                                goods.Cylinder(bp, r0, r0, h0, 10, Quaternion.identity, cc, Pal.Iron);
                                goods.Cylinder(bp + Vector3.up * h0 * 0.35f, r0 + 0.01f, r0 + 0.01f, h0 * 0.3f, 10, Quaternion.identity, Pal.Cream);
                                goods.Cylinder(bp + Vector3.up * h0, r0 + 0.02f, r0 + 0.02f, 0.05f, 10, Quaternion.identity, Pal.Iron, Props.Lighten(Pal.Iron, 0.15f));
                                sz = r0 * 2f + 0.15f;
                            }
                            else if (kind < 0.6f)
                            {   // stacked empty pots
                                Vector3 bp = c + q * new Vector3(0, y, z + 0.8f);
                                for (int s = 0; s < rng.I(1, 4); s++)
                                    Props.Pot(goods, bp + Vector3.up * s * 0.35f, 1.1f, 0.5f, 0.75f, Pal.Jit(Pal.Terracotta, 0.06f, rng.F()), false, null);
                                sz = 1.7f;
                            }
                            else if (kind < 0.7f)
                            {   // glass jar of screws
                                Vector3 bp = c + q * new Vector3(0, y, z + 0.5f);
                                goods.Cylinder(bp, 0.45f, 0.45f, 1.1f, 10, Quaternion.identity, Pal.GlassDeep, Pal.Glass);
                                goods.Cylinder(bp + Vector3.up * 1.1f, 0.4f, 0.4f, 0.18f, 10, Quaternion.identity, Pal.Brass);
                                goods.Cylinder(bp + Vector3.up * 0.05f, 0.4f, 0.4f, 0.5f, 10, Quaternion.identity, Pal.Rust);
                                sz = 1.1f;
                            }
                            else if (kind < 0.78f)
                            {   // coil of twine
                                Vector3 bp = c + q * new Vector3(0, y, z + 0.6f);
                                goods.Ring(bp, 0.25f, 0.6f, 0.5f, 12, new Color(0.78f, 0.68f, 0.48f));
                                sz = 1.3f;
                            }
                            else if (kind < 0.86f)
                            {   // canvas sack tied at the neck
                                float sr = rng.R(0.5f, 0.7f);
                                Vector3 bp = c + q * new Vector3(rng.R(-0.3f, 0.3f), y, z + sr);
                                Color sc = Pal.Jit(Z2Art.Canvas, 0.07f, rng.F());
                                goods.Ico(bp + Vector3.up * sr * 0.78f, new Vector3(sr, sr * 0.82f, sr * 0.9f), 1, sc, 0f, 0.12f, rng.I(0, 999));
                                goods.Cylinder(bp + Vector3.up * sr * 1.45f, sr * 0.32f, sr * 0.18f, sr * 0.3f, 6, Quaternion.identity, Props.Darken(sc, 0.08f));
                                goods.Cylinder(bp + Vector3.up * sr * 1.42f, sr * 0.3f, sr * 0.3f, sr * 0.09f, 6, Quaternion.identity, new Color(0.78f, 0.68f, 0.48f));
                                goods.Ico(bp + Vector3.up * sr * 1.8f, new Vector3(sr * 0.3f, sr * 0.2f, sr * 0.3f), 0, Props.Darken(sc, 0.05f), 0f, 0.15f, 3);
                                sz = sr * 2f + 0.1f;
                            }
                            else sz = rng.R(0.6f, 1.4f);   // gap
                            z += sz + 0.15f;
                        }
                    }
                }
                // one solid collider per row segment, along the arc in 4° pieces
                for (float b = b0; b < b1 - 0.01f; b += 4f)
                {
                    float be = Mathf.Min(b + 4f, b1);
                    Vector3 p0 = Z2(b, rc), p1 = Z2(be, rc);
                    AddBoxRot((p0 + p1) * 0.5f + Vector3.up * (height * 0.5f + 0.2f), new Vector3(depth, height + 0.4f, (p1 - p0).magnitude + 0.1f), Quaternion.LookRotation(p1 - p0), 0);
                }
            }
            Props.Spawn("Z2Shelves", iron, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("Z2ShelfDecks", deck, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("Z2Goods", goods, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
        }

        // ---- big props on the floor: crates, a workbench, a giant screwdriver and spanner
        void BuildZ2Clutter(Transform root)
        {
            var mb = new MeshBuilder();
            var rng = new Rng(2203);
            // crate island in the main aisle (outer side)
            Vector3 ic = Z2(92f, 62.5f);
            Quaternion iq = Quaternion.Euler(0, 92f + 90f, 0);
            Vector3[] crates = { new Vector3(0, 2f, -2.3f), new Vector3(0.3f, 2f, 2.1f), new Vector3(0.1f, 6.1f, -0.9f) };
            foreach (var o in crates)
            {
                Color k = Pal.Jit(Pal.WoodLight, 0.06f, rng.F());
                Quaternion qq = iq * Quaternion.Euler(0, rng.R(-8, 8), 0);
                Vector3 cp = ic + iq * o;
                mb.ChamferBox(cp, new Vector3(4f, 4f, 4f), 0.2f, qq, k);
                for (int s = 0; s < 3; s++)
                    mb.Box(cp + qq * new Vector3(-2.02f, -1.3f + s * 1.3f, 0), new Vector3(0.06f, 0.3f, 3.8f), qq, Pal.WoodDark);
                mb.Box(cp + qq * new Vector3(-2.04f, 0.6f, 0), new Vector3(0.04f, 0.8f, 1.4f), qq, Pal.RobotAccent);
            }
            AddBoxRot(ic + Vector3.up * 4f, new Vector3(4.6f, 8.2f, 8.8f), iq, 0);
            // workbench with a vise near the door (inner side of the main aisle)
            Vector3 wc = Z2(80f, 51.5f);
            Quaternion wq = Quaternion.Euler(0, 80f + 90f, 0);
            mb.ChamferBox(wc + Vector3.up * 3.3f, new Vector3(3.2f, 0.4f, 7f), 0.08f, wq, Pal.Wood, 0f, Pal.WoodLight);
            foreach (float sx in new[] { -1.3f, 1.3f })
            foreach (float sz in new[] { -3.1f, 3.1f })
                mb.ChamferBox(wc + wq * new Vector3(sx, 1.55f, sz), new Vector3(0.35f, 3.1f, 0.35f), 0.05f, wq, Pal.WoodDark);
            mb.ChamferBox(wc + wq * new Vector3(0, 0.9f, 0), new Vector3(2.6f, 0.2f, 6.2f), 0.05f, wq, Pal.WoodDark);
            mb.ChamferBox(wc + wq * new Vector3(0.6f, 3.9f, 2.4f), new Vector3(1f, 0.8f, 1.3f), 0.08f, wq, Pal.Teal);
            mb.Cylinder(wc + wq * new Vector3(0.6f, 3.9f, 1.6f), 0.08f, 0.08f, 1.4f, 6, wq * Quaternion.Euler(90, 0, 0), Pal.Iron);
            // a giant spanner leaning on the bench and a screwdriver lying across the floor
            Vector3 sp = wc + wq * new Vector3(-1.9f, 0f, -1.5f);
            Quaternion sq = wq * Quaternion.Euler(0, 0, -18f);
            mb.ChamferBox(sp + sq * new Vector3(0, 2.4f, 0), new Vector3(0.25f, 4.8f, 0.7f), 0.06f, sq, Pal.Iron);
            var head = new MeshBuilder();
            head.Ring(Vector3.zero, 0.45f, 0.85f, 0.25f, 10, Pal.Iron);
            mb.Add(head, Matrix4x4.TRS(sp + sq * new Vector3(0, 4.9f, -0.12f), sq * Quaternion.Euler(90f, 0, 0), Vector3.one));
            // the simple shapes stay as the (invisible) collision mesh; what you see is built in BuildZ2ClutterArt
            var clutterCol = Props.Spawn("Z2Clutter", mb, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, true, false);
            clutterCol.GetComponent<MeshRenderer>().enabled = false;
            BuildZ2ClutterArt(root);
            AddBoxRot(wc + Vector3.up * 1.8f, new Vector3(3.4f, 3.6f, 7.2f), wq, 0);

            var sd = new MeshBuilder();
            Vector3 dp = Z2(118.4f, 73.9f, 0.55f);
            Quaternion dq = Quaternion.FromToRotation(Vector3.up, Quaternion.Euler(0, 122f + 90f, 0) * Vector3.forward);
            sd.Cylinder(dp, 0.55f, 0.55f, 4.2f, 8, dq, Pal.RobotAccent, Props.Darken(Pal.RobotAccent, 0.1f));
            sd.Cylinder(dp + dq * Vector3.up * 4.2f, 0.16f, 0.16f, 5f, 6, dq, Pal.Iron);
            sd.Box(dp + dq * Vector3.up * 9.3f, new Vector3(0.5f, 0.25f, 0.06f), dq, Pal.IronDark);
            Props.Spawn("Z2Screwdriver", sd, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, true);
            // oil drum and a toolbox by the Zone 3 door
            var dr = new MeshBuilder();
            Vector3 d0 = Z2(124.5f, 47f + 5.2f);
            dr.Cylinder(d0, 1.1f, 1.1f, 3f, 12, Quaternion.identity, new Color(0.25f, 0.42f, 0.45f), Pal.IronDark);
            dr.Ring(d0 + Vector3.up * 0.9f, 1.05f, 1.15f, 0.12f, 12, Pal.IronDark);
            dr.Ring(d0 + Vector3.up * 2.0f, 1.05f, 1.15f, 0.12f, 12, Pal.IronDark);
            Props.Spawn("Z2Drum", dr, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, true);
        }

        // ---- the skylight hatch and its gear (zone landmark), the gearbox repair target on the floor
        void BuildZ2Skylight(Transform root)
        {
            float hb = (HoleB0 + HoleB1) * 0.5f, hr = (HoleR0 + HoleR1) * 0.5f;
            // curb around the opening (on the roof) and a frame under it
            var curb = new MeshBuilder();
            foreach (float r in new[] { HoleR0, HoleR1 })
            {
                Vector3 p0 = Polar(HoleB0, r, Z2Roof + 0.6f), p1 = Polar(HoleB1, r, Z2Roof + 0.6f);
                curb.ChamferBox((p0 + p1) * 0.5f, new Vector3(0.7f, 1.4f, (p1 - p0).magnitude + 0.7f), 0.1f, Quaternion.LookRotation(p1 - p0), Pal.IronDark);
            }
            foreach (float b in new[] { HoleB0, HoleB1 })
            {
                Vector3 p0 = Polar(b, HoleR0, Z2Roof + 0.6f), p1 = Polar(b, HoleR1, Z2Roof + 0.6f);
                curb.ChamferBox((p0 + p1) * 0.5f, new Vector3(0.7f, 1.4f, (p1 - p0).magnitude + 0.7f), 0.1f, Quaternion.LookRotation(p1 - p0), Pal.IronDark);
            }
            Props.Spawn("SkylightCurb", curb, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);

            // two hatch leaves hinged on the radial edges (closed = flat over the hole)
            hatchLeaves = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float b = i == 0 ? HoleB0 : HoleB1;
                var piv = new GameObject("HatchHinge" + i).transform;
                piv.SetParent(root, false);
                piv.position = Polar(b, hr, Z2Roof + 1.25f);
                piv.rotation = Quaternion.Euler(0, b, 0);
                float wTop = 2f * hr * Mathf.Sin((HoleB1 - HoleB0) * 0.25f * Mathf.Deg2Rad) * 2f;
                float s = i == 0 ? 1f : -1f;
                var leaf = new MeshBuilder();
                float w = wTop * 0.5f + 0.25f, len = HoleR1 - HoleR0 + 0.6f;
                leaf.ChamferBox(new Vector3(s * w * 0.5f, 0, 0), new Vector3(w, 0.25f, len), 0.06f, Quaternion.identity, new Color(0.3f, 0.31f, 0.3f));
                // grimy glass panes in an iron grid
                for (int gx = 0; gx < 2; gx++)
                for (int gz = 0; gz < 3; gz++)
                    leaf.Box(new Vector3(s * w * (gx == 0 ? 0.27f : 0.73f), 0.14f, -len * 0.5f + (gz + 0.5f) * len / 3f),
                        new Vector3(w * 0.4f, 0.04f, len / 3f - 0.45f), Quaternion.identity, new Color(0.36f, 0.42f, 0.38f));
                leaf.Box(new Vector3(s * w * 0.5f, -0.2f, 0), new Vector3(0.18f, 0.18f, len), Quaternion.identity, Pal.IronDark);
                var lgo = Props.Spawn("HatchLeaf" + i, leaf, piv, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
                lgo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                hatchLeaves[i] = piv;
            }

            // the big skylight gear hanging under the roof at the outer edge of the bay (axis radial)
            Vector3 gpos = Polar(hb, HoleR1 + 1.6f, Z2Roof - 4.8f);
            Vector3 radial = Quaternion.Euler(0, hb, 0) * Vector3.forward;
            var gear = new MeshBuilder();
            GearMesh(gear, 3.6f, 0.7f, 18, Pal.Brass, Props.Darken(Pal.Brass, 0.25f));
            bigGear = Props.Spawn("SkylightGear", gear, root, gpos, Quaternion.FromToRotation(Vector3.up, radial), MatLib.VLitSpec, false).transform;
            var pin = new MeshBuilder();
            GearMesh(pin, 1.5f, 0.6f, 9, Pal.Iron, Pal.IronDark);
            Vector3 ppos = gpos + Vector3.up * 2.2f + Quaternion.Euler(0, hb + 90f, 0) * Vector3.forward * 4.4f;
            smallGear = Props.Spawn("SkylightPinion", pin, root, ppos, Quaternion.FromToRotation(Vector3.up, radial), MatLib.VLitSpec, false).transform;
            // bracket + shaft to the hatch hinge
            var brk = new MeshBuilder();
            brk.ChamferBox(gpos + Vector3.up * 2.4f + radial * 0.9f, new Vector3(1.2f, 4.8f, 0.6f), 0.08f, Quaternion.Euler(0, hb, 0), Pal.IronDark);
            Beam(brk, ppos, Polar(HoleB1, HoleR1 - 0.4f, Z2Roof + 0.9f), 0.35f, Pal.Iron);
            Beam(brk, ppos, Polar(HoleB0, HoleR1 - 0.4f, Z2Roof + 0.9f), 0.35f, Pal.Iron);
            Props.Spawn("SkylightBracket", brk, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);

            // gearbox on the floor in the bay (the repair target), with a chain up to the gear
            Vector3 gb = Z2(106f, 58f);
            float yaw = Quaternion.LookRotation(Z2(100f, 57f) - gb).eulerAngles.y;   // facing back toward the door side
            Skylight = SkylightGear.Create(Machines, gb, Quaternion.Euler(0, yaw, 0));
            var chain = new MeshBuilder();
            Vector3 c0 = gb + Vector3.up * 2.9f, c1 = gpos - Vector3.up * 2.1f;
            for (int s = 0; s < 2; s++)
            {
                Vector3 off = Quaternion.Euler(0, hb + 90f, 0) * Vector3.forward * (s == 0 ? -0.5f : 0.5f);
                Vector3 a = c0 + off, b = c1 + off * 6f;
                int links = Mathf.CeilToInt((b - a).magnitude / 0.55f);
                Quaternion q = Quaternion.LookRotation(Vector3.Cross(b - a, radial), b - a);
                for (int k = 0; k < links; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (k + 0.5f) / links);
                    var link = new MeshBuilder();
                    link.Ring(Vector3.zero, 0.12f, 0.22f, 0.08f, 6, k % 2 == 0 ? Pal.IronDark : Pal.Iron);
                    chain.Add(link, Matrix4x4.TRS(p, q * Quaternion.Euler(k % 2 == 0 ? 90f : 0f, 0, 90f), new Vector3(1f, 1f, 1.8f)));
                }
            }
            Props.Spawn("SkylightChain", chain, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);

            // before: thin slivers of light from the hatch seams. after: a real sun pool + shafts + warm spot.
            Vector3 toSun = -Sun.transform.forward;
            Vector3 pool = PoolPoint();
            LightShaft.Create(root, pool + Quaternion.Euler(0, hb + 90f, 0) * Vector3.forward * 0.6f, toSun, 21f, 0.5f, 0.05f);
            LightShaft.Create(root, pool - Quaternion.Euler(0, hb, 0) * Vector3.forward * 2.5f, toSun, 21f, 0.35f, 0.04f);
            var shafts = new GameObject("SkylightShafts");
            shafts.transform.SetParent(root, false);
            LightShaft.Create(shafts.transform, pool, toSun, 22f, 6.5f, 0.12f);
            LightShaft.Create(shafts.transform, pool + Quaternion.Euler(0, hb, 0) * Vector3.forward * 2.5f, toSun, 22f, 3.5f, 0.08f);
            LightShaft.Create(shafts.transform, pool - Quaternion.Euler(0, hb + 90f, 0) * Vector3.forward * 2.6f, toSun, 22f, 2.6f, 0.07f);
            var shaftDust = Fx.DustMotes(shafts.transform, pool + Vector3.up * 5f - Sun.transform.forward * 5f, new Vector3(6f, 9f, 6f), 260);
            skyOnly.Add(shafts);
            shafts.SetActive(false);
            var sg = new GameObject("SkylightSpot");
            sg.transform.SetParent(root, false);
            sg.transform.position = Polar(hb, hr, Z2Roof + 2f);
            sg.transform.rotation = Sun.transform.rotation;
            skySpot = sg.AddComponent<Light>();
            skySpot.type = LightType.Spot;
            skySpot.color = new Color(1f, 0.9f, 0.72f);
            skySpot.range = 34f;
            skySpot.spotAngle = 62f;
            skySpot.innerSpotAngle = 30f;
            skySpot.intensity = 0f;
            skySpot.shadows = LightShadows.None;
            skySpot.enabled = false;
        }

        Vector3 PoolPoint()
        {
            float hb = (HoleB0 + HoleB1) * 0.5f, hr = (HoleR0 + HoleR1) * 0.5f;
            Vector3 h = Polar(hb, hr, Z2Roof);
            Vector3 f = Sun.transform.forward;
            float t = (Z2Roof - Z2Floor) / -f.y;
            Vector3 p = h + f * t;
            p.y = Z2Floor;
            return p;
        }

        static void GearMesh(MeshBuilder mb, float r, float th, int teeth, Color c, Color dark)
        {
            mb.Cylinder(new Vector3(0, -th * 0.5f, 0), r, r, th, teeth * 2, Quaternion.identity, c, Props.Lighten(c, 0.08f));
            for (int i = 0; i < teeth; i++)
            {
                float a = i * 360f / teeth;
                Quaternion q = Quaternion.Euler(0, a, 0);
                mb.ChamferBox(q * new Vector3(0, 0, r + 0.28f), new Vector3(r * 0.32f, th * 0.95f, 0.6f), 0.06f, q, c);
            }
            mb.Cylinder(new Vector3(0, -th * 0.5f - 0.05f, 0), r * 0.62f, r * 0.62f, th + 0.1f, teeth, Quaternion.identity, dark);
            for (int i = 0; i < 5; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 72f, 0);
                mb.Box(q * new Vector3(0, 0, r * 0.4f), new Vector3(r * 0.16f, th * 1.15f, r * 0.62f), q, c);
            }
            mb.Cylinder(new Vector3(0, -th * 0.8f, 0), r * 0.2f, r * 0.2f, th * 1.6f, 10, Quaternion.identity, Pal.IronDark, Props.Lighten(Pal.Iron, 0.1f));
        }

        // ---- dim pendant lamps over the main aisle
        void BuildZ2Lamps(Transform root)
        {
            float[] bs = { 80f, 93f, 108f, 121f };
            for (int i = 0; i < bs.Length; i++)
            {
                Vector3 top = Polar(bs[i], 57f, Z2Roof - 0.8f);
                Vector3 bulb = Polar(bs[i], 57f, Z2Floor + 13.2f);
                var mb = new MeshBuilder();
                mb.Cylinder(bulb, 0.04f, 0.04f, top.y - bulb.y, 4, Quaternion.identity, Pal.RobotDark);
                mb.Cylinder(bulb + Vector3.down * 0.4f, 1.25f, 0.28f, 0.75f, 12, Quaternion.identity, new Color(0.3f, 0.45f, 0.42f), new Color(0.24f, 0.3f, 0.3f));
                Props.Spawn("Z2Lamp", mb, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false, false);
                var on = new MeshBuilder();
                on.Ico(bulb + Vector3.down * 0.45f, Vector3.one * 0.32f, 1, new Color(1f, 0.85f, 0.55f), 1.2f);
                var off = new MeshBuilder();
                off.Ico(bulb + Vector3.down * 0.45f, Vector3.one * 0.32f, 1, new Color(0.32f, 0.3f, 0.28f), 0f);
                lampBulbOn.Add(Props.Spawn("Z2BulbOn", on, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false, false));
                lampBulbOff.Add(Props.Spawn("Z2BulbOff", off, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false, false));
                var lg = new GameObject("Z2LampLight");
                lg.transform.SetParent(root, false);
                lg.transform.position = bulb + Vector3.down * 1.2f;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.74f, 0.45f);
                l.range = 15f;
                l.intensity = 3.2f;
                l.shadows = LightShadows.None;
                lamps.Add(l);
                lampLit.Add(true);
            }
            // the middle and back sections start dark: their fuse boxes are burnt out
            SetLamp(1, false);
            SetLamp(2, false);
        }

        // ---- the door toward Zone 3 (rolls up once the skylight works and a leaf boat exists)
        void BuildZ3Door(Transform root)
        {
            float b = Z2B1;
            Quaternion q = Quaternion.Euler(0, b, 0);
            Vector3 inward = Quaternion.Euler(0, b - 90f, 0) * Vector3.forward;   // into the warehouse
            Vector3 c = Polar(b, 57f) + inward * 0.55f;
            var mb = new MeshBuilder();
            // roller door slats, chain/padlock and the blocker are separate (they move when the door opens)
            BuildZ3DoorParts(root, c, q, inward);
            foreach (float s in new[] { -5.1f, 5.1f })
                mb.ChamferBox(c + q * new Vector3(0, 0, s) + Vector3.up * (Z2Floor + 5f), new Vector3(0.6f, 10f, 0.6f), 0.08f, q, Pal.IronDark);
            mb.Cylinder(c + Vector3.up * (Z2Floor + 9.6f) + q * new Vector3(0, 0, -5.2f), 0.9f, 0.9f, 10.4f, 10, q * Quaternion.Euler(90f, 0, 0), Pal.IronDark);
            // pond-blue light leaking under the door: a hint of Zone 3
            mb.Box(c + inward * 0.25f + Vector3.up * (Z2Floor + 0.04f), new Vector3(0.6f, 0.04f, 9.2f), q, new Color(0.5f, 0.85f, 0.95f), 0.9f);
            // sign
            mb.ChamferBox(c + inward * 0.3f + Vector3.up * (Z2Floor + 6.4f), new Vector3(0.12f, 1.4f, 4.6f), 0.05f, q, Pal.Cream);
            mb.Box(c + inward * 0.38f + Vector3.up * (Z2Floor + 6.6f), new Vector3(0.03f, 0.35f, 3.6f), q, Pal.Teal);
            mb.Box(c + inward * 0.38f + Vector3.up * (Z2Floor + 6.1f), new Vector3(0.03f, 0.25f, 2.6f), q, Pal.RobotDark);
            Props.Spawn("Z3Door", mb, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var sg = new GameObject("Z3DoorSign");
            sg.transform.SetParent(root, false);
            sg.transform.position = c + inward * 0.6f + Vector3.up * Z2Floor;
            var col = sg.AddComponent<BoxCollider>();
            col.size = new Vector3(4f, 4f, 0.6f);
            col.center = Vector3.up * 2f;
            sg.transform.rotation = Quaternion.Euler(0, b + 90f, 0);
            var sp = sg.AddComponent<Signpost>();
            sp.Text = "물뿌리개 연못 (Zone 3) 가는 문 — 녹슬어 꽉 잠겼어요. 아직은 열 수 없어요";
            z3Sign = sp;
            sp.AimOffset = Vector3.up * 2.5f;
            sp.InteractRadius = 3.4f;
            var glow = new GameObject("Z3Glow");
            glow.transform.SetParent(root, false);
            glow.transform.position = c + inward * 1.2f + Vector3.up * (Z2Floor + 0.6f);
            var gl = glow.AddComponent<Light>();
            gl.type = LightType.Point;
            gl.color = new Color(0.5f, 0.85f, 1f);
            gl.range = 7f;
            gl.intensity = 1.6f;
            gl.shadows = LightShadows.None;
        }

        int refillN;

        /// <summary>
        /// The opened hatch shakes loose a pile of old parts into the sun pool (scrap 12, copper 4, glass 4):
        /// enough, with what is left in the warehouse, for the leaf boat.
        /// </summary>
        void SpawnSkylightSalvage(bool instant)
        {
            var spots = new (float b, float r, Res t, int n)[]
            {
                (97.5f, 45.6f, Res.Scrap, 3), (101.2f, 45.2f, Res.Scrap, 3), (103.0f, 48.8f, Res.Scrap, 3), (98.2f, 50.6f, Res.Scrap, 3),
                (99.6f, 47.9f, Res.Copper, 2), (102.4f, 51.2f, Res.Copper, 2), (96.4f, 48.3f, Res.Glass, 2), (103.6f, 45.8f, Res.Glass, 2),
            };
            int s = 4100;
            foreach (var sp in spots)
            {
                Vector3 p = Z2(sp.b, sp.r);
                ResourceNode n = sp.t == Res.Copper ? CopperNode(p, sp.n, s++) : sp.t == Res.Glass ? GlassNode(p, sp.n, s++) : ScrapNode(p, sp.n, s++);
                if (!instant) Popper.Pop(n.gameObject, 1.2f + (s % 8) * 0.15f, true);
            }
        }

        /// <summary>Anti soft-lock heap (see Game.EnsureSupply): a small pile of the missing item in a corner of the current zone.</summary>
        public void SpawnRefill(Res r, int amount, bool zone2) => SpawnRefill(r, amount, zone2 ? 2 : 1);

        public void SpawnRefill(Res r, int amount, int zone)
        {
            if (zone == 3 && r == Res.Amber)
            {
                // amber only comes from the pond floor: a new marked spot near the reed island
                Vector3 ap = PondWorld(-9f + (refillN % 3) * 6f, 3f - (refillN % 2) * 8f); ap.y = Z3H(ap.x, ap.z);
                refillN++;
                Deposits.Add(PondDeposit.Create(Machines, ap, Res.Amber, amount, false, 950 + refillN));
                return;
            }
            Vector3 p = zone == 3 ? Z3RefillSpot(refillN)
                      : zone == 2 ? Z2(new[] { 76f, 123f, 99f }[refillN % 3], new[] { 42.8f, 72f, 57f }[refillN % 3])
                              : new[] { new Vector3(-8f, 0, -8f), new Vector3(9f, 0, -7f), new Vector3(-6f, 0, 9f) }[refillN % 3];
            refillN++;
            ResourceNode n;
            if (r == Res.Copper) n = CopperNode(p, amount, 900 + refillN);
            else if (r == Res.Glass) n = GlassNode(p, amount, 900 + refillN);
            else if (r == Res.Seed) n = SeedNode(p, amount, 900 + refillN);
            else n = ScrapNode(p, amount, 900 + refillN);
            Popper.Pop(n.gameObject, 0.1f, true);
        }

        // ------------------------------------------------------------------ skylight + mood
        /// <summary>Called by the game when the skylight gearbox is repaired: the hatch swings open and the sun pours in.</summary>
        public void ActivateSkylight(bool instant)
        {
            if (SkylightOpen) return;
            SkylightOpen = true;
            SpawnSkylightSalvage(instant);
            foreach (var g in skyOnly) g.SetActive(true);
            skySpot.enabled = true;
            if (instant) { skyT = 1f; ApplyHatch(1f); }
            else StartCoroutine(OpenHatch());
        }

        IEnumerator OpenHatch()
        {
            while (skyT < 1f)
            {
                skyT = Mathf.Min(1f, skyT + Time.deltaTime / 4.5f);
                ApplyHatch(Mathf.SmoothStep(0f, 1f, skyT));
                yield return null;
            }
        }

        void ApplyHatch(float t)
        {
            if (hatchLeaves == null) return;
            hatchLeaves[0].localRotation = Quaternion.Euler(0, HoleB0, 0) * Quaternion.Euler(0, 0, 112f * t);
            hatchLeaves[1].localRotation = Quaternion.Euler(0, HoleB1, 0) * Quaternion.Euler(0, 0, -112f * t);
            if (skySpot != null) skySpot.intensity = 7f * t;
        }

        /// <summary>Blends ambient / fog / fill toward the warehouse mood when the camera is inside it.</summary>
        public void TickMood(Vector3 camPos, float dt)
        {
            if (baseAmb == null)
            {
                baseAmb = new[] { RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor };
                baseFog = RenderSettings.fogColor;
                baseFogStart = RenderSettings.fogStartDistance;
                baseFogEnd = RenderSettings.fogEndDistance;
                baseFill = fillLight != null ? fillLight.intensity : 0.2f;
            }
            float target = InZ2(camPos, -1f) ? 1f : 0f;
            float prev = mood;
            mood = Mathf.MoveTowards(mood, target, dt / 1.1f);
            // gears turn while the hatch opens, then slowly idle
            if (bigGear != null && SkylightOpen)
            {
                float spd = skyT < 1f ? 70f : 6f;
                bigGear.Rotate(0, spd * dt, 0, Space.Self);
                smallGear.Rotate(0, -spd * dt * 2.4f, 0, Space.Self);
            }
            // one tired lamp flickers in the dark
            flickerT += dt;
            if (lamps.Count > 2)
            {
                float f = Mathf.PerlinNoise(flickerT * 3f, 0.3f);
                if (!lampLit[2])
                {
                    bool spark = f > 0.8f;
                    lamps[2].enabled = spark;
                    lamps[2].intensity = 0.9f;
                    lampBulbOn[2].SetActive(spark);
                    lampBulbOff[2].SetActive(!spark);
                }
            }
            float sky = SkylightOpen ? Mathf.SmoothStep(0f, 1f, skyT) : 0f;
            if (Mathf.Abs(prev - mood) < 0.0001f && mood < 0.0001f && !lastApplied) return;
            float k = Mathf.SmoothStep(0f, 1f, mood);
            float amb = Mathf.Lerp(1f, Mathf.Lerp(0.3f + 0.07f * litSections, 0.82f, sky), k);
            Color tint = Color.Lerp(Color.white, Color.Lerp(new Color(0.78f, 0.84f, 1f), new Color(1.06f, 0.98f, 0.88f), sky), k);
            Color s0 = Mul(baseAmb[0], tint) * amb, s1 = Mul(baseAmb[1], tint) * amb, s2 = Mul(baseAmb[2], tint) * amb;
            RenderSettings.ambientSkyColor = s0;
            RenderSettings.ambientEquatorColor = s1;
            RenderSettings.ambientGroundColor = s2;
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(s1 * 0.55f);
            sh.AddDirectionalLight(Vector3.up, (s0 - s1 * 0.4f) * 0.7f, 1f);
            sh.AddDirectionalLight(Vector3.down, s2 * 0.5f, 1f);
            RenderSettings.ambientProbe = sh;
            RenderSettings.fogColor = Color.Lerp(baseFog, Color.Lerp(new Color(0.15f, 0.15f, 0.16f), new Color(0.5f, 0.45f, 0.38f), sky), k);
            RenderSettings.fogStartDistance = Mathf.Lerp(baseFogStart, Mathf.Lerp(12f, 28f, sky), k);
            RenderSettings.fogEndDistance = Mathf.Lerp(baseFogEnd, Mathf.Lerp(95f, 150f, sky), k);
            if (fillLight != null) fillLight.intensity = Mathf.Lerp(baseFill, Mathf.Lerp(0.03f, 0.12f, sky), k);
            lastApplied = mood > 0.0001f;
        }

        bool lastApplied;

        static Color Mul(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a);
    }
}
