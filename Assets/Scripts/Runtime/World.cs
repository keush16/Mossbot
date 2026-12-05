using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Builds Zone 1 〈시작의 화분 마당〉 as the NORTH arc of the round greenhouse (circle sketch, 2026-11):
    /// the core tree stands on the high Zone 4 shelf ring in the centre (TreeC), Zone 1 is the outer ring sector
    /// from bearing −42° (fallen-pot wall, west) to +70° (Zone 2 warehouse boundary, east), glass wall at GlassR.
    /// (A) start base, (B) broken pot canyon, (C) dewdrop leaf shelter, (D) mini stone fountain, (E) gravel slope → Zone 2.
    /// North = +Z / bearing 0°, bearings measured clockwise around TreeC.
    /// </summary>
    public partial class World : MonoBehaviour
    {
        // ---- round greenhouse layout
        public static readonly Vector3 TreeC = new Vector3(0, 0, -46f);   // core tree / circle centre
        public const float ShelfR = 26f, ShelfH = 7.2f;                    // Zone 4 shelf ring (inner edge of Zone 1)
        public const float GlassR = 84f;                                   // outer glass wall
        public const float WestBearing = -42f, EastBearing = 70f;          // Zone 1 sector (318° .. 70°)

        public static readonly Vector3 BasePos = new Vector3(0, 0, 0);          // A  bearing   0°, r 46
        public static readonly Vector3 CanyonPos = new Vector3(-26, 0, 12);     // B  bearing 336°, r 64
        public static readonly Vector3 ShelterPos = new Vector3(18, 0, -10);    // C  bearing  27°, r 40
        public static readonly Vector3 FountainPos = new Vector3(-13, 0, -10);  // D  bearing 340°, r 38
        public static readonly Vector3 RampBottom = new Vector3(39f, 0, -7f);   // E  bearing  45°, r 55, climbs clockwise
        public static Vector3 SlopeBottom => RampBottom;
        public const float RampYaw = 145f, RampLen = 17.3f, RampHalfW = 4.5f, RampH = 10f, PlatEnd = 28f;   // platform runs into the Zone 2 warehouse door

        static Quaternion RampRot => Quaternion.Euler(0, RampYaw - 90f, 0);
        public static Vector3 RampFwd => RampRot * Vector3.right;     // uphill
        public static Vector3 RampSide => RampRot * Vector3.forward;  // across
        /// <summary>Ramp-local (u along uphill from the foot, v across).</summary>
        public static Vector2 RampLocal(float x, float z)
        {
            var d = new Vector3(x - RampBottom.x, 0, z - RampBottom.z);
            return new Vector2(Vector3.Dot(d, RampFwd), Vector3.Dot(d, RampSide));
        }
        public static Vector3 RampWorld(float u, float v, float y = 0f) => RampBottom + RampFwd * u + RampSide * v + Vector3.up * y;
        public static float RampHeightAt(float u) => Mathf.Clamp01(u / RampLen) * RampH;
        public static bool InRampArea(float x, float z, float margin)
        {
            var l = RampLocal(x, z);
            return l.x > -margin && Mathf.Abs(l.y) < RampHalfW + margin;
        }
        public static bool PastRampTop(Vector3 p)
        {
            var l = RampLocal(p.x, p.z);
            return l.x > RampLen + 4.7f && p.y > RampH - 1.5f && Mathf.Abs(l.y) < RampHalfW + 1f;
        }
        public static Vector3 RampTopPoint => RampWorld(RampLen + 4.7f, 0, RampH + 1f);

        public static float TreeDist(float x, float z) => new Vector2(x - TreeC.x, z - TreeC.z).magnitude;
        public static float Bearing(float x, float z) => Mathf.Atan2(x - TreeC.x, z - TreeC.z) * Mathf.Rad2Deg;
        public static Vector3 Polar(float bearing, float r, float y = 0f)
        {
            float a = bearing * Mathf.Deg2Rad;
            return new Vector3(TreeC.x + Mathf.Sin(a) * r, y, TreeC.z + Mathf.Cos(a) * r);
        }
        /// <summary>Inside the walkable Zone 1 ring sector (margin &gt; 0 grows it, &lt; 0 shrinks it).</summary>
        public static bool InZ1(float x, float z, float margin)
        {
            float r = TreeDist(x, z);
            if (r < ShelfR - margin || r > GlassR + margin) return false;
            float b = Bearing(x, z);
            float m = margin / Mathf.Max(r, 1f) * Mathf.Rad2Deg;
            return b > WestBearing - m && b < EastBearing + m;
        }

        public GroundField Ground;
        public Printer Printer;
        public ChargePoint BasePad;
        public FountainValve Valve;
        public Transform FountainWater;
        public List<DryPot> Pots = new List<DryPot>();
        public TreeGrowth Tree;
        public GardenFacility Reflector, Compost, Pump;
        public MirrorShard Mirror;
        // the empty ring between the shelf and the POIs: small human-sized garden facilities
        public static readonly Vector3 ReflectorSpot = Polar(2f, 30.5f), CompostSpot = Polar(-34f, 31f), PumpSpot = Polar(56f, 30f);
        public static readonly Vector3 MirrorSpot = CanyonPos + new Vector3(-4f, 0f, 2.5f);
        GameObject treeLeavesGo;
        readonly List<Vector3> treeLimbEnds = new List<Vector3>();
        public ResourceNode Puddle;
        public static readonly Vector3 BeaconSpot = new Vector3(-36f, 0, 19f);   // marked flat spot for an outdoor beacon deep in the canyon
        public Transform Props_, Nodes, Machines, Plants;
        public Light Sun;
        public Vector3 PrinterFront;
        ParticleSystem[] fountainJets;
        Transform[] hiddenRewards;

        public static World Build(Transform parent)
        {
            var go = new GameObject("World");
            go.transform.SetParent(parent, false);
            var w = go.AddComponent<World>();
            w.Make();
            return w;
        }

        Transform Group(string n)
        {
            var g = new GameObject(n).transform;
            g.SetParent(transform, false);
            return g;
        }

        float H(float x, float z) => InZ3Sector(x, z) ? Z3H(x, z) : Ground.Height(x, z);
        Vector3 OnGround(float x, float z, float lift = 0f) => new Vector3(x, H(x, z) + lift, z);

        void Make()
        {
            Restorable.All.Clear();
            Target.All.Clear();
            ChargePoint.All.Clear();
            GroundField.AddFlat(BasePos.x, BasePos.z, 8f, 0f);
            GroundField.AddFlat(FountainPos.x, FountainPos.z, 7f, 0f);
            GroundField.AddFlat(ShelterPos.x, ShelterPos.z + 1f, 3.2f, -0.35f);
            GroundField.AddFlat(BeaconSpot.x, BeaconSpot.z, 2.6f, 0f);
            foreach (var fp in new[] { ReflectorSpot, CompostSpot, PumpSpot }) GroundField.AddFlat(fp.x, fp.z, 2.8f, 0f);
            Vector3 f0 = RampWorld(-2f, 0f), f1 = RampWorld(10f, 0f);
            GroundField.AddFlat(f0.x, f0.z, 6f, 0f);
            GroundField.AddFlat(f1.x, f1.z, 6f, 0f);
            Ground = GroundField.Create(transform);
            foreach (Transform t in Ground.transform) if (t.name == "GroundCollider") t.gameObject.layer = 10;
            Props_ = Group("Props");
            Nodes = Group("Nodes");
            Machines = Group("Machines");
            Plants = Group("Plants");
            var deco = DecoLayer.Create(transform, Ground.Grid);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var tl = new System.Text.StringBuilder("[MossBot] build ms:");
            void T(string n) { tl.Append(' ').Append(n).Append('=').Append(sw.ElapsedMilliseconds); sw.Restart(); }
            T("ground");
            BuildLighting(); BuildBoundaries(); BuildCore(); T("core");
            BuildWestWall(); BuildEastBoundary(); BuildBase(); BuildCanyon(); T("canyon");
            BuildShelter(); BuildFountain(); BuildSlope(); BuildRingPots(); T("z1");
            BuildGarden(); T("garden");
            BuildZone2(); T("z2");
            BuildZone3(); T("z3");
            BuildScatter(deco);
            deco.Finish(); T("scatter");
            Debug.Log(tl.ToString());
        }

        // ------------------------------------------------------------------ lighting
        void BuildLighting()
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(transform, false);
            sunGo.transform.rotation = Quaternion.Euler(52f, 158f, 0f);
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.color = new Color(1f, 0.92f, 0.8f);
            Sun.intensity = 1.2f;
            Sun.shadows = LightShadows.Soft;
            Sun.shadowStrength = 0.82f;
            Sun.shadowBias = 0.04f;
            Sun.shadowNormalBias = 0.3f;
            RenderSettings.sun = Sun;

            // soft fill from the north glass (cool), no shadows
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(transform, false);
            fillGo.transform.rotation = Quaternion.Euler(30f, 330f, 0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.72f, 0.82f, 0.95f);
            fill.intensity = 0.2f;
            fill.shadows = LightShadows.None;
            fillLight = fill;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            Color sky = new Color(0.66f, 0.72f, 0.78f), eq = new Color(0.66f, 0.6f, 0.52f), gr = new Color(0.42f, 0.36f, 0.3f);
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = eq;
            RenderSettings.ambientGroundColor = gr;
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(eq * 0.55f);
            sh.AddDirectionalLight(Vector3.up, (sky - eq * 0.4f) * 0.7f, 1f);
            sh.AddDirectionalLight(Vector3.down, gr * 0.5f, 1f);
            RenderSettings.ambientProbe = sh;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.78f, 0.77f, 0.72f);
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 230f;
            var sky0 = Resources.Load<Material>("Materials/Sky");
            if (sky0 != null) RenderSettings.skybox = sky0;
        }

        // ------------------------------------------------------------------ boundaries
        void BuildBoundaries()
        {
            var rng = new Rng(77);
            // floor of the whole greenhouse (unfinished soil under/behind everything) + outside lawn
            var floor = new MeshBuilder();
            floor.Cylinder(TreeC + Vector3.up * -1.3f, GlassR + 1.5f, GlassR + 1.5f, 0.1f, 48, Quaternion.identity, Pal.SoilDry2 * 0.72f);
            var outside = new MeshBuilder();
            outside.Cylinder(TreeC + Vector3.up * -1.6f, 330f, 330f, 0.1f, 32, Quaternion.identity, new Color(0.62f, 0.7f, 0.5f));
            for (int i = 0; i < 46; i++)
            {
                Vector3 p = Polar(rng.R(0f, 360f), rng.R(112f, 210f), -2f);
                float h = rng.R(25f, 55f);
                Color c = Color.Lerp(new Color(0.55f, 0.66f, 0.5f), new Color(0.7f, 0.76f, 0.7f), rng.F());
                outside.Cylinder(p, 1.2f, 1f, h * 0.35f, 6, Quaternion.identity, new Color(0.55f, 0.48f, 0.42f));
                outside.Ico(p + Vector3.up * h * 0.57f, new Vector3(h * 0.3f, h * 0.42f, h * 0.3f), 1, c, 0f, 0.15f, i);
            }
            Props.Spawn("Floor", floor, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
            Props.Spawn("Outside", outside, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);

            // round glass wall: cast-iron mullions, rails, stone plinth, glass panes (48 panels)
            var frame = new MeshBuilder();
            var glass = new MeshBuilder();
            var plinth = new MeshBuilder();
            const int panels = 48;
            for (int i = 0; i < panels; i++)
            {
                float b0 = i * 360f / panels, b1 = (i + 1) * 360f / panels;
                Vector3 p0 = Polar(b0, GlassR), p1 = Polar(b1, GlassR);
                Vector3 mid = (p0 + p1) * 0.5f;
                float len = (p1 - p0).magnitude;
                Quaternion q = Quaternion.LookRotation(p1 - p0);
                frame.ChamferBox(p0 + Vector3.up * 23f, new Vector3(0.75f, 46f, 0.75f), 0.12f, Quaternion.Euler(0, b0, 0), Pal.Frame);
                foreach (float y in new[] { 9f, 18f, 27f, 36f, 45.4f })
                    frame.ChamferBox(mid + Vector3.up * y, new Vector3(0.45f, 0.45f, len), 0.1f, q, Pal.Frame);
                // thin glazing bars
                foreach (float t in new[] { 0.33f, 0.66f })
                    frame.Box(Vector3.Lerp(p0, p1, t) + Vector3.up * 24f, new Vector3(0.18f, 44f, 0.18f), q, Pal.Frame);
                plinth.ChamferBox(mid + Vector3.up * 0.8f, new Vector3(1.4f, 2.6f, len + 0.05f), 0.15f, q, Pal.StoneDark, 0f, Pal.StoneLight);
                glass.Box(mid + Vector3.up * 24f, new Vector3(0.08f, 44f, len), q, Color.white);
                Vector3 inward = (TreeC - mid); inward.y = 0; inward.Normalize();
                AddWallRot(mid + Vector3.up * 30f + inward * 0.6f, new Vector3(1.2f, 62f, len + 0.6f), q);
            }
            Props.Spawn("GlassFrame", frame, Props_, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("GlassPlinth", plinth, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("GlassWall", glass, Props_, Vector3.zero, Quaternion.identity, MatLib.Glass, false, false);

            // dome roof: radial ribs + ring purlins (Victorian conservatory)
            var roof = new MeshBuilder();
            float[] rr = { GlassR, 62f, 38f, 12f };
            float[] yy = { 46f, 57.5f, 64f, 66.5f };
            for (int i = 0; i < 24; i++)
            {
                float b = i * 15f;
                for (int k = 0; k < 3; k++)
                    Beam(roof, Polar(b, rr[k], yy[k]), Polar(b, rr[k + 1], yy[k + 1]), 0.85f, Pal.Frame);
                for (int k = 1; k < 4; k++)
                    Beam(roof, Polar(b, rr[k], yy[k]), Polar(b + 15f, rr[k], yy[k]), 0.5f, Pal.Frame);
                if (i % 2 == 0) Beam(roof, Polar(b, rr[0], yy[0]), Polar(b + 7.5f, (rr[0] + rr[1]) * 0.5f, (yy[0] + yy[1]) * 0.5f + 0.4f), 0.35f, Pal.Frame);
            }
            roof.Cylinder(TreeC + Vector3.up * 66f, 12.5f, 6f, 2.5f, 12, Quaternion.identity, Pal.Frame);
            Props.Spawn("Roof", roof, Props_, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false, false);

            // (Zone 3 is built in WorldZone3.cs; the old south placeholder pond is gone)

            // light shafts through the glass roof
            Vector3 lightDir = Sun.transform.forward;
            Vector3[] shaftTargets = { BasePos, CanyonPos + new Vector3(2, 0, -2), ShelterPos + new Vector3(-2, 0, 3), FountainPos + new Vector3(3, 0, 2), new Vector3(12, 0, 16), RampBottom + new Vector3(-6, 0, 4), Polar(10f, ShelfR + 2f) };
            float[] widths = { 6f, 9f, 7f, 8f, 5f, 7f, 10f };
            for (int i = 0; i < shaftTargets.Length; i++)
                LightShaft.Create(Props_, shaftTargets[i], -lightDir, 52f, widths[i], i == 0 ? 0.11f : 0.07f);
        }

        static void Beam(MeshBuilder mb, Vector3 a, Vector3 b, float w, Color col)
        {
            Vector3 d = b - a;
            mb.ChamferBox((a + b) * 0.5f, new Vector3(w, w, d.magnitude + w * 0.5f), w * 0.2f, Quaternion.LookRotation(d), col);
        }

        // ------------------------------------------------------------------ Zone 4 shelf ring + core tree (visual goal)
        void BuildCore()
        {
            var rng = new Rng(404);
            var wall = new MeshBuilder();
            // brick retaining wall of the raised shelf (6 rows), stone footing + coping
            int perRow = 84;
            for (int row = 0; row < 6; row++)
            for (int i = 0; i < perRow; i++)
            {
                float b = (i + (row % 2) * 0.5f) * 360f / perRow;
                Color c = Pal.Jit(row == 5 ? Pal.TerracottaDark : Pal.Brick, 0.08f, Noise.Hash01(i, row, 7, 4));
                wall.ChamferBox(Polar(b, ShelfR + 0.5f, 0.55f + row * 1.13f), new Vector3(1.86f, 1.03f, 1.1f), 0.08f, Quaternion.Euler(0, b, 0), c);
            }
            var stone = new MeshBuilder();
            for (int i = 0; i < 60; i++)
            {
                float b0 = i * 6f, b1 = b0 + 6f;
                Vector3 p0 = Polar(b0, ShelfR + 0.6f), p1 = Polar(b1, ShelfR + 0.6f);
                Quaternion q = Quaternion.LookRotation(p1 - p0);
                float len = (p1 - p0).magnitude + 0.1f;
                Vector3 mid = (p0 + p1) * 0.5f;
                stone.ChamferBox(mid + Vector3.up * ShelfH, new Vector3(2.0f, 0.45f, len), 0.1f, q, Pal.Stone, 0f, Pal.StoneLight);
                stone.ChamferBox(Polar(b0 + 3f, ShelfR + 1.1f, 0.15f), new Vector3(len, 0.9f, 1.0f), 0.15f, Quaternion.Euler(0, b0 + 3f, 0), Pal.StoneDark);
                // collision: the shelf face cannot be climbed or jumped
                AddBoxRot(mid + Vector3.up * (ShelfH * 0.5f), new Vector3(2.2f, ShelfH + 0.6f, len + 0.2f), q, 0);
                AddWallRot(mid + Vector3.up * 30f, new Vector3(2f, 46f, len + 0.2f), q);
            }
            // iron railing on the shelf edge with brass finials
            var rail = new MeshBuilder();
            for (int i = 0; i < 72; i++)
            {
                float b = i * 5f;
                Vector3 pb = Polar(b, ShelfR - 0.2f, ShelfH + 0.2f);
                rail.Cylinder(pb, 0.11f, 0.09f, 2.3f, 6, Quaternion.identity, Pal.IronDark);
                rail.Ico(pb + Vector3.up * 2.42f, Vector3.one * 0.17f, 0, Pal.Brass);
                foreach (float h in new[] { 1.0f, 2.15f })
                    Beam(rail, pb + Vector3.up * h, Polar(b + 5f, ShelfR - 0.2f, ShelfH + 0.2f + h), 0.12f, Pal.IronDark);
            }
            // plank deck of the shelf + soil bed around the trunk
            var deck = new MeshBuilder();
            for (int i = 0; i < 90; i++)
            {
                float b = i * 4f;
                Color c = Pal.Jit(Pal.Wood, 0.07f, Noise.Hash01(i, 3, 5, 6));
                deck.ChamferBox(Polar(b, 20f, ShelfH + 0.05f), new Vector3(1.75f, 0.3f, 13f), 0.06f, Quaternion.Euler(0, b, 0), Props.Darken(c, 0.08f), 0f, c);
            }
            deck.Cylinder(TreeC + Vector3.up * (ShelfH - 0.2f), 14.2f, 14.2f, 1.1f, 28, Quaternion.identity, Pal.Brick, Pal.SoilDry2 * 0.7f);
            deck.Ico(TreeC + Vector3.up * (ShelfH + 0.6f), new Vector3(13.5f, 2.6f, 13.5f), 2, Pal.SoilDry2, 0f, 0.12f, 9,
                d => d.y > 0.7f ? Color.Lerp(Pal.SoilDry2, Pal.MossDark, 0.35f) : Noise.Hash01((int)(d.x * 9), (int)(d.z * 9), 2, 3) > 0.6f ? Pal.Moss * 0.9f : Pal.SoilDry2 * 0.85f);
            // big dry pots standing on the shelf (like the sketch)
            for (int i = 0; i < 12; i++)
            {
                float b = i * 30f + 15f;
                Props.Pot(deck, Polar(b, 20.5f, ShelfH + 0.2f), 4.6f, 1.7f, 2.3f, i % 3 == 1 ? Pal.TerracottaLight : Pal.Terracotta, true, Pal.DryLeaf);
            }
            Props.Spawn("ShelfWall", wall, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("ShelfStone", stone, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("ShelfRail", rail, Props_, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("ShelfDeck", deck, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);

            // ---- the core tree (visual only: the goal in the middle)
            var bark = new MeshBuilder();
            Color barkC = new Color(0.47f, 0.35f, 0.26f), barkD = new Color(0.36f, 0.26f, 0.19f);
            Vector3 tb = TreeC + Vector3.up * (ShelfH + 1.6f);
            var prof = new[] { new Vector2(6.4f, -1.5f), new Vector2(4.8f, 1.5f), new Vector2(3.9f, 6f), new Vector2(3.4f, 13f), new Vector2(3.0f, 20f), new Vector2(2.6f, 26f), new Vector2(1.7f, 31f), new Vector2(0f, 33f) };
            bark.Lathe(tb, prof, 14, 0, 360, barkC, false, (sg, i) => sg % 2 == 0 ? barkD : Pal.Jit(barkC, 0.05f, Noise.Hash01(sg, i, 3, 8)));
            for (int i = 0; i < 8; i++)
            {
                float b = i * 45f + rng.R(-12f, 12f);
                Vector3 d = Quaternion.Euler(0, b, 0) * Vector3.forward;
                Rod(bark, tb + d * 3.2f + Vector3.up * 1.2f, tb + d * rng.R(9f, 12.5f) + Vector3.down * 1.6f, rng.R(1.4f, 1.9f), 0.35f, 7, i % 2 == 0 ? barkD : barkC);
            }
            var leaves = new MeshBuilder();
            System.Func<Vector3, Color> leafFn = d =>
            {
                float n = Noise.Hash01(Mathf.RoundToInt(d.x * 7), Mathf.RoundToInt(d.y * 7), Mathf.RoundToInt(d.z * 7), 4);
                Color k = n > 0.82f ? Color.Lerp(Pal.DryLeaf, Pal.Leaf, 0.35f) : n > 0.45f ? Pal.Moss : Pal.LeafDark;
                return d.y > 0.35f ? Props.Lighten(k, 0.1f) : d.y < -0.4f ? Props.Darken(k, 0.15f) : k;
            };
            int limbs = 7;
            for (int i = 0; i < limbs; i++)
            {
                float b = i * 360f / limbs + rng.R(-15f, 15f);
                float y0 = rng.R(19f, 27f), len = rng.R(13f, 17f), up = rng.R(32f, 50f);
                Vector3 dir = Quaternion.Euler(0, b, 0) * Quaternion.Euler(-up, 0, 0) * Vector3.forward;
                Vector3 a = tb + Vector3.up * y0, e = a + dir * len;
                Rod(bark, a, e, rng.R(1.3f, 1.7f), 0.5f, 7, barkC);
                // twig fork
                Vector3 fork = Quaternion.Euler(0, b + rng.R(25f, 45f), 0) * Quaternion.Euler(-up - 10f, 0, 0) * Vector3.forward;
                Rod(bark, a + dir * len * 0.6f, a + dir * len * 0.6f + fork * 6f, 0.6f, 0.25f, 5, barkD);
                leaves.Ico(e + Vector3.up * 1.5f, new Vector3(rng.R(8f, 10f), rng.R(5.5f, 7f), rng.R(8f, 10f)), 1, Pal.Moss, 0f, 0.2f, 40 + i, leafFn);
                leaves.Ico(a + dir * len * 0.6f + fork * 6f + Vector3.up, new Vector3(5f, 3.8f, 5f), 1, Pal.Moss, 0f, 0.2f, 60 + i, leafFn);
                // hanging moss strands
                for (int k = 0; k < 2; k++)
                {
                    Vector3 hp = a + dir * len * rng.R(0.45f, 0.95f) + Quaternion.Euler(0, rng.R(0, 360), 0) * Vector3.forward * rng.R(1f, 4f);
                    leaves.Cylinder(hp + Vector3.down * rng.R(5f, 9f), 0.08f, 0.22f, rng.R(5f, 9f), 4, Quaternion.identity, Pal.MossDark);
                }
            }
            // low limbs leaning out over the shelf toward Zone 1, so the tree hangs into view from the ring
            for (int i = 0; i < 4; i++)
            {
                float b = -18f + i * 22f + rng.R(-5f, 5f);
                Vector3 d = Quaternion.Euler(0, b, 0) * Vector3.forward;
                Vector3 a = tb + Vector3.up * rng.R(11f, 14f) + d * 2.4f;
                Vector3 e = TreeC + d * rng.R(21f, 24f) + Vector3.up * rng.R(19f, 22f);
                Vector3 m = Vector3.Lerp(a, e, 0.5f) + Vector3.up * 2.5f;
                Rod(bark, a, m, 1.5f, 1.0f, 7, barkC);
                Rod(bark, m, e, 1.0f, 0.4f, 6, barkD);
                leaves.Ico(e + Vector3.up * 1.2f, new Vector3(rng.R(6.5f, 8f), rng.R(4f, 5f), rng.R(6.5f, 8f)), 1, Pal.Moss, 0f, 0.2f, 120 + i, leafFn);
                treeLimbEnds.Add(e);
                treeLimbEnds.Add(Vector3.Lerp(m, e, 0.45f) + Vector3.up * 1.5f);
                leaves.Ico(m + Vector3.up * 2.2f, new Vector3(4.5f, 3.2f, 4.5f), 1, Pal.Moss, 0f, 0.2f, 130 + i, leafFn);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 hp = Vector3.Lerp(m, e, rng.R(0.1f, 1f)) + Quaternion.Euler(0, rng.R(0, 360), 0) * Vector3.forward * rng.R(0.5f, 3f);
                    float hl = rng.R(4f, 7.5f);
                    leaves.Cylinder(hp + Vector3.down * hl, 0.07f, 0.2f, hl, 4, Quaternion.identity, k % 2 == 0 ? Pal.MossDark : Pal.Moss);
                }
            }
            leaves.Ico(tb + Vector3.up * 37f, new Vector3(13f, 8.5f, 13f), 1, Pal.Moss, 0f, 0.18f, 90, leafFn);
            for (int i = 0; i < 5; i++)
                leaves.Ico(tb + Quaternion.Euler(0, i * 72f + 30f, 0) * Vector3.forward * 9f + Vector3.up * rng.R(29f, 34f), new Vector3(7.5f, 5.5f, 7.5f), 1, Pal.Moss, 0f, 0.2f, 100 + i, leafFn);
            Props.Spawn("CoreTreeBark", bark, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            treeLeavesGo = Props.Spawn("CoreTreeLeaves", leaves, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            // a soft light shaft onto the tree crown (reads as the goal, not blown out)
            LightShaft.Create(Props_, tb + Vector3.up * 30f, -Sun.transform.forward, 34f, 16f, 0.06f);
        }

        static void Rod(MeshBuilder mb, Vector3 a, Vector3 b, float r0, float r1, int sides, Color c)
        {
            Vector3 d = b - a;
            mb.Cylinder(a, r0, r1, d.magnitude, sides, Quaternion.FromToRotation(Vector3.up, d), c);
        }

        // ------------------------------------------------------------------ west: fallen-pot wall (no skipping round the other way)
        void BuildWestWall()
        {
            var rng = new Rng(318);
            float b = WestBearing;
            Quaternion q = Quaternion.Euler(0, b, 0);           // local z = radial outward
            Vector3 inward = Quaternion.Euler(0, b + 90f, 0) * Vector3.forward;   // toward the Zone 1 side
            var brick = new MeshBuilder();
            for (int row = 0; row < 6; row++)
            for (int i = 0; i < 31; i++)
            {
                float r = ShelfR + 0.6f + i * 1.95f + (row % 2) * 0.97f;
                if (r > GlassR - 0.4f) continue;
                Color c = Pal.Jit(Pal.Brick, 0.08f, Noise.Hash01(i, row, 3, 4));
                // a few missing / tilted bricks on the top rows (ruined)
                if (row >= 4 && Noise.Hash01(i, row, 9, 2) > 0.78f) continue;
                float tilt = row >= 4 ? (Noise.Hash01(i, row, 5, 1) - 0.5f) * 10f : 0f;
                brick.ChamferBox(Polar(b, r, 0.55f + row * 1.1f), new Vector3(2.4f, 1.0f, 1.86f), 0.08f, q * Quaternion.Euler(tilt, 0, tilt * 0.5f), c);
            }
            brick.ChamferBox(Polar(b, (ShelfR + GlassR) * 0.5f, 6.7f), new Vector3(2.5f, 0.25f, GlassR - ShelfR - 1f), 0.08f, q, Pal.SoilDry2 * 0.8f);
            for (float r = ShelfR + 6f; r < GlassR - 4f; r += 9f)
                Props.Pot(brick, Polar(b, r + rng.R(-2f, 2f), 6.8f), 4.6f, 1.7f, 2.3f, Pal.TerracottaLight, true, Pal.DryLeafDark);
            // rubble of broken bricks and soil on the Zone 1 side
            for (int i = 0; i < 26; i++)
            {
                float r = rng.R(ShelfR + 3f, GlassR - 4f);
                Vector3 p = Polar(b, r) + inward * rng.R(1.6f, 4.5f);
                if (Vector3.Distance(p, CanyonPos) < 14f || Vector3.Distance(p, FountainPos) < 9f) continue;
                p.y = H(p.x, p.z) + 0.2f;
                brick.ChamferBox(p, new Vector3(rng.R(1.4f, 2.2f), rng.R(0.8f, 1f), rng.R(1.4f, 1.9f)), 0.08f, Quaternion.Euler(rng.R(-25, 25), rng.R(0, 360), rng.R(-25, 25)), Pal.Jit(Pal.Brick, 0.1f, rng.F()));
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = Polar(b, ShelfR + 6f + i * 9.5f) + inward * 2.2f;
                if (Vector3.Distance(p, CanyonPos) < 14f || Vector3.Distance(p, FountainPos) < 9f) continue;
                brick.Ico(OnGround(p.x, p.z, -0.4f), new Vector3(rng.R(3.5f, 5f), rng.R(1.2f, 1.8f), rng.R(3f, 4.5f)), 1, Pal.SoilDry2 * 0.85f, 0f, 0.2f, i, d => d.y > 0.5f ? Pal.SoilDry2 * 0.92f : Pal.SoilDry2 * 0.78f);
            }
            Props.Spawn("WestWall", brick, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);

            // the giant fallen pot lying along the wall near the glass (opening toward the shelf)
            var pot = new MeshBuilder();
            float ph = 15f, rb = 4.6f, rt = 6.2f;
            Props.Pot(pot, Vector3.zero, ph, rb, rt, Pal.Terracotta, false, null);
            pot.Lathe(Vector3.zero, new[] { new Vector2(rt * 0.9f, ph * 0.98f), new Vector2(rb * 0.9f, ph * 0.04f) }, 14, 0, 360, Pal.TerracottaDark, false);
            pot.Cylinder(Vector3.up * ph * 0.03f, rb * 0.92f, rb * 0.92f, 0.3f, 14, Quaternion.identity, Pal.TerracottaDark);
            // crack: a missing wedge is suggested by a dark chipped band
            pot.Cylinder(Vector3.up * ph * 0.55f, rt * 0.86f + 0.12f, rt * 0.88f + 0.12f, 0.35f, 14, Quaternion.identity, Pal.TerracottaDark);
            Vector3 axis = -(Quaternion.Euler(0, b, 0) * Vector3.forward);    // opening points toward the tree
            Vector3 potBase = Polar(b, 79f) + Vector3.up * 5.3f;
            Quaternion pq = Quaternion.FromToRotation(Vector3.up, (axis + Vector3.down * 0.04f).normalized);
            Props.Spawn("FallenPot", pot, Props_, potBase, pq, MatLib.VLit, true);
            var spill = new MeshBuilder();
            spill.Ico(Vector3.zero, new Vector3(5.5f, 2.2f, 6.5f), 1, Pal.SoilDry2 * 0.82f, 0f, 0.2f, 31, d => d.y > 0.5f ? Pal.SoilDry2 * 0.9f : Pal.SoilDry2 * 0.75f);
            for (int i = 0; i < 5; i++)
                spill.Cylinder(new Vector3(rng.R(-2f, 2f), 1.4f, rng.R(-2.5f, 2.5f)), 0.14f, 0.05f, rng.R(2.5f, 4.5f), 4, Quaternion.Euler(rng.R(-35, 35), 0, rng.R(-35, 35)), Pal.DryLeafDark);
            Vector3 sp = Polar(b, 79f - ph - 3f);
            Props.Spawn("PotSpill", spill, Props_, OnGround(sp.x, sp.z, -0.6f), Quaternion.Euler(0, b, 0), MatLib.VLit, true);

            // collision: one long wall on the radial (low solid for the camera + tall invisible)
            Vector3 mid = Polar(b, (ShelfR + GlassR) * 0.5f);
            float len = GlassR - ShelfR + 6f;
            AddBoxRot(mid + Vector3.up * 3.3f, new Vector3(2.4f, 6.6f, len), q, 0);
            AddWallRot(mid + Vector3.up * 30f, new Vector3(2.6f, 62f, len), q);
        }

        // ------------------------------------------------------------------ east: Zone 2 warehouse boundary (crates), gap only for the ramp
        void BuildEastBoundary()
        {
            float b = EastBearing;
            Quaternion q = Quaternion.Euler(0, b, 0);
            var crates = new MeshBuilder();
            for (float r = ShelfR + 3f; r < GlassR - 2f; r += 6.2f)
            {
                Vector3 c = Polar(b, r);
                if (InRampArea(c.x, c.z, 2.6f)) continue;
                int levels = 3 + ((int)(r * 7) % 2);
                for (int l = 0; l < levels; l++)
                {
                    Color k = Pal.Jit(l % 2 == 0 ? Pal.WoodLight : Pal.Wood, 0.06f, Noise.Hash01((int)r, l, 3, 3));
                    Quaternion qq = q * Quaternion.Euler(0, ((l * 7) % 5 - 2) * 1.5f, 0);
                    Vector3 cp = c + Vector3.up * (2.6f + l * 5.2f) + q * new Vector3(0, 0, (l % 2) * 1.0f);
                    crates.ChamferBox(cp, new Vector3(4.5f, 5f, 6f), 0.2f, qq, k);
                    // slatted face toward Zone 1 + a stencilled label
                    for (int s = 0; s < 3; s++)
                        crates.Box(cp + qq * new Vector3(-2.27f, -1.6f + s * 1.6f, 0), new Vector3(0.08f, 0.35f, 5.7f), qq, Pal.WoodDark);
                    if (l == 0) crates.Box(cp + qq * new Vector3(-2.29f, 0.8f, 0), new Vector3(0.04f, 0.9f, 1.6f), qq, Pal.RobotAccent);
                }
            }
            Props.Spawn("EastCrates", crates, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, true);
            // dense invisible wall along the radial; the platform sides close the ramp gap
            for (float r = ShelfR - 1f; r < GlassR + 1f; r += 1f)
            {
                Vector3 c = Polar(b, r + 0.5f);
                var l = RampLocal(c.x, c.z);
                if (Mathf.Abs(l.y) < RampHalfW - 0.1f && l.x > -1f) continue;
                AddWallRot(c + Vector3.up * 30f, new Vector3(1.6f, 62f, 1.1f), q);
            }
        }

        void AddWallRot(Vector3 c, Vector3 s, Quaternion q) => AddBoxRot(c, s, q, 2);

        void AddBoxRot(Vector3 c, Vector3 s, Quaternion q, int layer)
        {
            var go = new GameObject(layer == 2 ? "Wall" : "Col");
            go.transform.SetParent(transform, false);
            go.transform.position = c;
            go.transform.rotation = q;
            go.AddComponent<BoxCollider>().size = s;
            go.layer = layer;
        }

        void AddWall(Vector3 c, Vector3 s)
        {
            var go = new GameObject("Wall");
            go.transform.SetParent(transform, false);
            go.transform.position = c;
            go.AddComponent<BoxCollider>().size = s;
            go.layer = 2;   // invisible walls: ignore camera/aim raycasts
        }

        void AddBox(Vector3 c, Vector3 s, int layer = 0)
        {
            var go = new GameObject("Col");
            go.transform.SetParent(transform, false);
            go.transform.position = c;
            go.AddComponent<BoxCollider>().size = s;
            go.layer = layer;
        }

        // ------------------------------------------------------------------ (A) start base
        void BuildBase()
        {
            // paved machine tiles
            var slabs = new MeshBuilder();
            var rng = new Rng(5);
            for (int ix = -3; ix <= 3; ix++)
            for (int iz = -3; iz <= 2; iz++)
            {
                if (Mathf.Abs(ix) == 3 && (iz == -3 || iz == 2)) continue;
                float x = ix * 2.2f, z = iz * 2.2f + 0.5f;
                Color c = Pal.Jit(Pal.StoneLight, 0.05f, rng.F());
                slabs.ChamferBox(new Vector3(x, H(x, z) + 0.02f, z), new Vector3(2.05f, 0.18f, 2.05f), 0.06f, Quaternion.Euler(0, rng.R(-2, 2), 0), Props.Darken(c, 0.05f), 0f, c);
            }
            var slabGo = Props.Spawn("BaseTiles", slabs, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, true, false);
            slabGo.layer = 10;

            BasePad = ChargePoint.CreatePad(Machines, OnGround(0, 0, 0.1f), true);
            Vector3 pp = OnGround(3.6f, 3.0f, 0.1f);
            Printer = Printer.Create(Machines, pp, Quaternion.LookRotation(new Vector3(-3.6f, 0, -3.0f)));
            PrinterFront = pp + Printer.transform.forward * 2.2f;

            // the shelf overhead (north of the base) with dry plants
            BuildBaseShelfArt();   // cast-iron bench, plank deck top at 10.85 as before (WorldZ1Art.cs); colliders = the four boxes below
            foreach (float x in new[] { -11f, 11f })
            foreach (float z in new[] { 8f, 16f })
                AddBox(new Vector3(x, 5f, z), new Vector3(1.3f, 10f, 1.3f));
            // pots on the shelf with dry, droopy plants (restorable)
            for (int i = 0; i < 3; i++)
            {
                var potM = new MeshBuilder();
                Props.Pot(potM, Vector3.zero, 5.5f, 2f, 2.7f, i == 1 ? Pal.TerracottaLight : Pal.Terracotta, true, null);
                Props.Spawn("ShelfPot", potM, Props_, new Vector3(-7f + i * 7f, 10.85f, 12f + (i == 1 ? -1.5f : 0.5f)), Quaternion.identity, MatLib.VLit, false);
                MakeDroopyPlant(new Vector3(-7f + i * 7f, 10.85f + 5.1f, 12f + (i == 1 ? -1.5f : 0.5f)), 100 + i, 5.5f);
            }

            // tutorial resources around the pad: 고철 3, 유리 2
            ScrapNode(new Vector3(-3.2f, 0, -2.2f), 1, 11);
            ScrapNode(new Vector3(-1.4f, 0, 3.8f), 1, 12);
            ScrapNode(new Vector3(2.4f, 0, -3.6f), 1, 13);
            GlassNode(new Vector3(-4.8f, 0, 1.4f), 1, 14);
            GlassNode(new Vector3(5.2f, 0, -1.6f), 1, 15);

            // little crates & a seed packet under the shelf
            var junk = new MeshBuilder();
            junk.ChamferBox(new Vector3(-8f, H(-8, 11) + 1.2f, 11f), new Vector3(3f, 2.4f, 2.6f), 0.15f, Quaternion.Euler(0, 12, 0), Pal.WoodLight);
            junk.ChamferBox(new Vector3(-7.6f, H(-8, 11) + 3.0f, 11.2f), new Vector3(2f, 1.2f, 1.8f), 0.12f, Quaternion.Euler(0, -8, 0), Pal.Wood);
            var cratesGo = Props.Spawn("Crates", junk, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, true);
            HideRenderer(cratesGo);          // old boxes = collider only
            BuildBaseCratesArt(cratesGo.transform);
            SeedPacket(new Vector3(7.5f, 0, 11f), -15f, 0.7f, new Color(0.95f, 0.72f, 0.45f));
        }

        void MakeDroopyPlant(Vector3 root, int seed, float size)
        {
            var dry = new MeshBuilder();
            var lush = new MeshBuilder();
            for (int pass = 0; pass < 2; pass++)
            {
                var mb = pass == 0 ? dry : lush;
                var rng = new Rng(seed);
                Color a = pass == 0 ? Pal.DryLeaf : Pal.Leaf, b = pass == 0 ? Pal.DryLeafDark : Pal.LeafDark;
                for (int i = 0; i < 7; i++)
                {
                    float yaw = i / 7f * 360f + rng.R(0, 30);
                    Props.Leaf(mb, Vector3.zero, Quaternion.Euler(-35 - rng.R(0, 20), yaw, 0), size * rng.R(0.7f, 1.0f), size * 0.28f, size * 0.15f, 6,
                        (u, s) => Color.Lerp(s == 0 ? a : b, b, u * 0.4f), size * (pass == 0 ? 0.55f : 0.25f) * rng.R(0.8f, 1.2f));
                }
            }
            // the dry and lush versions differ in droop (positions), so keep the dry shape and only swap colours
            var go = Props.Spawn("DroopyPlant", dry, Props_, root, Quaternion.identity, MatLib.VLit, false);
            Restorable.Make(go, dry, lush);
        }

        void SeedPacket(Vector3 p, float yaw, float lean, Color col)
        {
            var mb = new MeshBuilder();
            mb.ChamferBox(new Vector3(0, 3.5f, 0), new Vector3(5f, 7f, 0.3f), 0.08f, Quaternion.identity, Pal.Cream);
            mb.Box(new Vector3(0, 4.2f, 0.16f), new Vector3(4.2f, 3.6f, 0.02f), Quaternion.identity, col);
            mb.Ico(new Vector3(0, 4.3f, 0.2f), new Vector3(1.1f, 1.1f, 0.05f), 1, Pal.FlowerPink);
            mb.Ico(new Vector3(0, 4.3f, 0.24f), new Vector3(0.4f, 0.4f, 0.04f), 1, Pal.FlowerCore);
            mb.Box(new Vector3(0, 1.6f, 0.16f), new Vector3(4.2f, 0.8f, 0.02f), Quaternion.identity, Pal.WoodDark);
            Props.Spawn("SeedPacket", mb, Props_, OnGround(p.x, p.z), Quaternion.Euler(-lean * 20f, yaw, 0), MatLib.VLit, true);
        }

        // ------------------------------------------------------------------ resource nodes
        ResourceNode ScrapNode(Vector3 p, int amount, int seed)
        {
            var mb = new MeshBuilder();
            var rng = new Rng(seed);
            int pieces = 1 + amount;
            for (int i = 0; i < pieces; i++)
            {
                Vector2 o = rng.InCircle(0.35f + amount * 0.12f);
                int kind = (i + seed) % 3;
                Color rust = Pal.Jit(Color.Lerp(Pal.Rust, Pal.Iron, rng.R(0f, 0.5f)), 0.06f, rng.F());
                if (kind == 0) Props.Nut(mb, new Vector3(o.x, 0.02f, o.y), rng.R(0.28f, 0.38f), rng.R(0.18f, 0.24f), Quaternion.Euler(rng.R(-20, 20), rng.R(0, 360), rng.R(60, 90)), rust);
                else if (kind == 1) Props.Bolt(mb, new Vector3(o.x, 0.12f, o.y), rng.R(0.6f, 0.9f), rng.R(0.07f, 0.1f), Quaternion.Euler(rng.R(70, 95), rng.R(0, 360), 0), Pal.IronDark, rust);
                else Props.Washer(mb, new Vector3(o.x, 0.03f, o.y), rng.R(0.25f, 0.35f), Quaternion.Euler(rng.R(-15, 15), 0, rng.R(-15, 15)), Pal.Brass);
            }
            var n = ResourceNode.Create(Nodes, NodeGround(p), Res.Scrap, amount, mb, MatLib.VLitSpec, 0.55f + amount * 0.08f);
            return n;
        }

        ResourceNode GlassNode(Vector3 p, int amount, int seed)
        {
            var mb = new MeshBuilder();
            var rng = new Rng(seed);
            int pieces = 1 + amount;
            for (int i = 0; i < pieces; i++)
            {
                Vector2 o = rng.InCircle(0.3f + amount * 0.1f);
                Props.Shard(mb, new Vector3(o.x, -0.05f, o.y), rng.R(0.6f, 1.1f), rng.R(0.4f, 0.7f), 0.06f,
                    Quaternion.Euler(rng.R(-25, 25), rng.R(0, 360), rng.R(-20, 20)), rng);
            }
            return ResourceNode.Create(Nodes, NodeGround(p), Res.Glass, amount, mb, MatLib.VLitSpec, 0.5f + amount * 0.08f);
        }

        ResourceNode SeedNode(Vector3 p, int amount, int seed)
        {
            var mb = new MeshBuilder();
            var rng = new Rng(seed);
            // dry husk leaf
            Props.Leaf(mb, new Vector3(0, 0.02f, -0.4f), Quaternion.Euler(-5, rng.R(0, 360), 0), 1.2f, 0.6f, 0.15f, 4, (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            for (int i = 0; i < amount + 1; i++)
            {
                Vector2 o = rng.InCircle(0.3f);
                Props.SeedPod(mb, new Vector3(o.x, 0, o.y), rng.R(0.22f, 0.3f), Quaternion.Euler(rng.R(60, 90), rng.R(0, 360), 0), seed + i);
            }
            return ResourceNode.Create(Nodes, NodeGround(p), Res.Seed, amount, mb, MatLib.VLit, 0.55f);
        }

        // ------------------------------------------------------------------ (B) broken pot canyon
        void BuildCanyon()
        {
            Vector3 c = CanyonPos;
            var rng = new Rng(21);
            // shards of one giant pot, pushed outward and tilted
            float[,] shards = { { 10, 62, 3.5f, 6 }, { 80, 128, 2f, -8 }, { 150, 196, 4f, 10 }, { 214, 262, 2.5f, -5 }, { 285, 338, 3f, 7 } };
            for (int i = 0; i < shards.GetLength(0); i++)
            {
                float a0 = shards[i, 0], a1 = shards[i, 1], push = shards[i, 2], tilt = shards[i, 3];
                float mid = (a0 + a1) * 0.5f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(mid), 0, Mathf.Sin(mid));
                var raw = new MeshBuilder();
                Props.PotShard(raw, 11f, 7f, 9f, 0.7f, a0, a1, 7, 0.45f, 1f, rng, i % 2 == 0, out var tops);
                var mb = new MeshBuilder();
                mb.Add(raw, Matrix4x4.Translate(-dir * 7.5f));   // pivot at the shard's foot
                Vector3 pos = c + dir * (7.5f + push);
                pos.y = H(pos.x, pos.z) - 0.4f;
                Quaternion q = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up, dir));
                var shardGo = Props.Spawn("PotShard", mb, Props_, pos, q, MatLib.VLit, true);
                ShardArt(shardGo, 11f, 7f, 9f, 0.7f, a0, a1, 7, tops, dir, 8300 + i);
            }
            // spilled soil mound in the middle
            var soil = new MeshBuilder();
            soil.Ico(Vector3.zero, new Vector3(4.5f, 1.1f, 3.5f), 1, Pal.SoilDry2 * 0.85f, 0f, 0.2f, 3, d => d.y > 0.5f ? Pal.SoilDry2 * 0.9f : Pal.SoilDry2 * 0.78f);
            var soilGo = Props.Spawn("Soil", soil, Props_, OnGround(c.x + 1, c.z - 1, -0.3f), Quaternion.Euler(0, 20, 0), MatLib.VLit, true);
            SoilArt(soilGo, new Vector3(4.5f, 1.1f, 3.5f), 3, 8400);
            // the giant trowel landmark
            var trowel = new MeshBuilder();
            Vector3[] blade =
            {
                new Vector3(0, 0, 0), new Vector3(1.9f, 0, 2.2f), new Vector3(2.1f, 0, 5f), new Vector3(1.4f, 0, 7.2f),
                new Vector3(0, 0, 8f), new Vector3(-1.4f, 0, 7.2f), new Vector3(-2.1f, 0, 5f), new Vector3(-1.9f, 0, 2.2f)
            };
            Vector3 bc = new Vector3(0, 0, 4.5f);
            for (int i = 0; i < blade.Length; i++)
            {
                Vector3 a = blade[i], b = blade[(i + 1) % blade.Length];
                Vector3 dish = Vector3.up * 0.35f;
                Color top = Color.Lerp(Pal.Iron, Pal.Rust, Noise.Hash01(i, 1, 1, 2) * 0.5f);
                trowel.Tri(bc + dish * 0.6f + Vector3.up * 0.2f, a + Vector3.up * 0.2f, b + Vector3.up * 0.2f, MeshBuilder.Col(Props.Lighten(top, 0.15f)), bc - Vector3.up * 3f);
                trowel.Tri(bc + dish * 0.6f - Vector3.up * 0.2f, a - Vector3.up * 0.2f, b - Vector3.up * 0.2f, MeshBuilder.Col(top), bc + Vector3.up * 3f);
                trowel.Quad(a + Vector3.up * 0.2f, b + Vector3.up * 0.2f, b - Vector3.up * 0.2f, a - Vector3.up * 0.2f, MeshBuilder.Col(Pal.IronDark), bc);
            }
            trowel.Cylinder(new Vector3(0, 0.1f, -0.2f), 0.35f, 0.35f, 2.5f, 8, Quaternion.Euler(-90, 0, 0), Pal.Iron);
            trowel.Cylinder(new Vector3(0, 0.1f, -2.5f), 0.7f, 0.7f, 1.2f, 10, Quaternion.Euler(-90, 0, 0), Pal.Brass);
            trowel.Cylinder(new Vector3(0, 0.1f, -3.6f), 0.75f, 0.6f, 6.5f, 10, Quaternion.Euler(-90, 0, 0), Pal.RobotAccent, Props.Lighten(Pal.RobotAccent, 0.1f));
            Vector3 tp = OnGround(c.x + 10f, c.z + 8f, 3.6f);
            var trowelGo = Props.Spawn("GiantTrowel", trowel, Props_, tp, Quaternion.Euler(60f, 35f, 0f), MatLib.VLitSpec, true);
            HideRenderer(trowelGo);          // old blade + cylinders = collider only
            var trMetal = new MeshBuilder();
            var trWood = new MeshBuilder();
            Z1Art.Trowel(trMetal, trWood);
            Props.Spawn("TrowelMetal", trMetal, trowelGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("TrowelHandle", trWood, trowelGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);

            // two more shards of the same pot strewn along the NW arc toward the glass: a path of pieces
            foreach (var bp in new[] { new Vector2(-34f, 76f), new Vector2(-12f, 78f) })
            {
                Vector3 sp = Polar(bp.x, bp.y);
                Vector3 dir = sp - c; dir.y = 0; dir.Normalize();
                float mid = Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg;
                var raw = new MeshBuilder();
                Props.PotShard(raw, 9f, 7f, 9f, 0.7f, mid - 20f, mid + 20f, 6, 0.45f, 1f, rng, bp.x < -20f, out var tops);
                var mb = new MeshBuilder();
                mb.Add(raw, Matrix4x4.Translate(-dir * 7.5f));
                sp.y = H(sp.x, sp.z) - 0.5f;
                Quaternion q = Quaternion.AngleAxis(bp.x < -20f ? 16f : -12f, Vector3.Cross(Vector3.up, dir));
                var shardGo = Props.Spawn("PotShard", mb, Props_, sp, q, MatLib.VLit, true);
                ShardArt(shardGo, 9f, 7f, 9f, 0.7f, mid - 20f, mid + 20f, 6, tops, dir, 8350 + (int)bp.y);
                var heap = new MeshBuilder();
                heap.Ico(Vector3.zero, new Vector3(3.2f, 0.8f, 2.4f), 1, Pal.SoilDry2 * 0.85f, 0f, 0.2f, (int)bp.y, d => d.y > 0.5f ? Pal.SoilDry2 * 0.9f : Pal.SoilDry2 * 0.78f);
                Vector3 hp = sp - dir * 4.5f;
                var heapGo = Props.Spawn("Soil", heap, Props_, OnGround(hp.x, hp.z, -0.35f), Quaternion.Euler(0, mid, 0), MatLib.VLit, true);
                SoilArt(heapGo, new Vector3(3.2f, 0.8f, 2.4f), (int)bp.y, 8450 + (int)bp.y);
            }

            // resources (GDD B: 고철 14, 유리 8, 씨앗 3) scattered one or two at a time through the shard gaps,
            // the NW arc and the west edge, so a single magnet stop never fills the bag
            float[,] scrap = { { -25.3f, 26.8f, 1 }, { -29.3f, 6.1f, 1 }, { -18.6f, 15.1f, 1 }, { -22.5f, 5.0f, 1 }, { -33.3f, 23.9f, 1 }, { -12.2f, -0.1f, 1 },
                               { -29.0f, -1.0f, 1 }, { -16.8f, 9.1f, 1 }, { -31.1f, 16.2f, 2 }, { -8.7f, 30.6f, 2 }, { -12.7f, 12.9f, 1 }, { -34.7f, 1.5f, 1 } };
            float[,] glass = { { -26.5f, -6.6f, 1 }, { -11.4f, 25.6f, 2 }, { -9.9f, 19.5f, 1 }, { -24.8f, 17.0f, 1 }, { -33.5f, 10.2f, 1 }, { -41.0f, 10.0f, 1 }, { -21.6f, 22.5f, 1 } };
            float[,] seeds = { { -6.3f, 11.2f, 1 }, { -10.1f, 5.2f, 1 }, { -21.8f, -1.2f, 1 } };
            Scatter(Res.Scrap, scrap, 31);
            Scatter(Res.Glass, glass, 41);
            Scatter(Res.Seed, seeds, 51);

            // the marked spot for an outdoor charge beacon (optional, recipe at the printer)
            var spot = new MeshBuilder();
            Vector3 bs = OnGround(BeaconSpot.x, BeaconSpot.z);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 40f + 10f;
                Vector3 o = Quaternion.Euler(0, a, 0) * Vector3.forward * 2.1f;
                spot.ChamferBox(bs + o + Vector3.up * 0.08f, new Vector3(0.95f, 0.22f, 0.7f), 0.06f, Quaternion.Euler(0, a, 0), Pal.Jit(Pal.StoneLight, 0.06f, i * 0.13f));
            }
            spot.Cylinder(bs + new Vector3(2.6f, 0, 1.2f), 0.07f, 0.06f, 2.2f, 5, Quaternion.identity, Pal.WoodDark);
            spot.Tri(bs + new Vector3(2.6f, 2.15f, 1.2f), bs + new Vector3(2.6f, 1.55f, 1.2f), bs + new Vector3(3.6f, 1.85f, 1.4f), MeshBuilder.Col(new Color(0.95f, 0.85f, 0.5f)), bs + new Vector3(2.6f, 1.85f, 0.2f));
            spot.Tri(bs + new Vector3(2.6f, 2.15f, 1.2f), bs + new Vector3(3.6f, 1.85f, 1.4f), bs + new Vector3(2.6f, 1.55f, 1.2f), MeshBuilder.Col(new Color(0.95f, 0.85f, 0.5f)), bs + new Vector3(2.6f, 1.85f, 2.2f));
            Props.Spawn("BeaconSpot", spot, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            var bsg = new GameObject("BeaconSpotSign");
            bsg.transform.SetParent(Props_, false);
            bsg.transform.position = bs + new Vector3(2.6f, 0, 1.2f);
            var bcol = bsg.AddComponent<CapsuleCollider>();
            bcol.radius = 0.35f; bcol.height = 2.2f; bcol.center = Vector3.up * 1.1f;
            var bsp = bsg.AddComponent<Signpost>();
            bsp.Text = "협곡 안쪽 충전 자리 — 프린터에서 「야외 충전 비콘」(고철3 유리1)을 만들어 여기 세우면 거점까지 안 돌아가도 돼요";
            bsp.AimOffset = Vector3.up * 1.8f;
        }

        void Scatter(Res r, float[,] pts, int seed)
        {
            for (int i = 0; i < pts.GetLength(0); i++)
            {
                var p = new Vector3(pts[i, 0], 0, pts[i, 1]);
                int a = (int)pts[i, 2];
                if (r == Res.Scrap) ScrapNode(p, a, seed + i * 7);
                else if (r == Res.Glass) GlassNode(p, a, seed + i * 7);
                else if (r == Res.Seed) SeedNode(p, a, seed + i * 7);
            }
        }

        // ------------------------------------------------------------------ (C) dewdrop leaf shelter
        void BuildShelter()
        {
            Vector3 c = ShelterPos;
            // two giant leaves arching over (dry → green on restoration)
            MakeGiantLeaf(new Vector3(c.x - 9f, 0, c.z - 6f), Quaternion.Euler(0, 52f, 0), 19f, 7f, 7.5f, 61);
            MakeGiantLeaf(new Vector3(c.x + 9f, 0, c.z - 7.5f), Quaternion.Euler(0, -48f, 0), 17f, 6.5f, 6.5f, 62);
            // fallen stem
            var stem = new MeshBuilder();
            stem.Cylinder(Vector3.zero, 0.7f, 0.6f, 20f, 7, Quaternion.Euler(0, 0, 90), Pal.DryLeafDark, Pal.WoodDark);
            Props.Spawn("Stem", stem, Props_, OnGround(c.x + 10f, c.z - 9f, 0.4f), Quaternion.Euler(0, 8, 0), MatLib.VLit, true);

            // puddle (infinite water)
            var puddle = new MeshBuilder();
            var prng = new Rng(9);
            Vector3 pc = Vector3.zero;
            int seg = 14;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                float r0 = 2.8f + Mathf.Sin(a0 * 3f) * 0.4f, r1 = 2.8f + Mathf.Sin(a1 * 3f) * 0.4f;
                puddle.TriRaw(pc, new Vector3(Mathf.Cos(a1) * r1, 0, Mathf.Sin(a1) * r1), new Vector3(Mathf.Cos(a0) * r0, 0, Mathf.Sin(a0) * r0), MeshBuilder.Col(Color.white));
            }
            Vector3 pp = new Vector3(c.x, H(c.x, c.z + 1f) + 0.06f, c.z + 1f);
            var pgo = Props.Spawn("Puddle", puddle, Props_, pp, Quaternion.identity, MatLib.Water, false, false);
            var bed = new MeshBuilder();
            bed.Cylinder(new Vector3(0, -0.02f, 0), 3.3f, 3.3f, 0.05f, 14, Quaternion.identity, Pal.SoilDry2 * 0.6f);
            Props.Spawn("PuddleBed", bed, Props_, pp, Quaternion.identity, MatLib.VLit, false, false);
            var mbN = new MeshBuilder();
            Puddle = ResourceNode.Create(Nodes, pp, Res.Water, 999, mbN, MatLib.VLit, 1.6f, false);
            Puddle.Infinite = true;
            Puddle.GetComponent<SphereCollider>().center = Vector3.zero;
            Puddle.AimOffset = Vector3.up * 0.1f;
            Fx.Drips(Props_, pp + Vector3.up * 30f, 1.2f);
            // ripples ring
            for (int k = 0; k < 2; k++)
            {
                var ripple = new MeshBuilder();
                ripple.Ring(Vector3.zero, 0.5f, 0.56f, 0.01f, 20, Color.white);
                var rg = Props.Spawn("Ripple", ripple, pgo.transform, Vector3.up * 0.03f, Quaternion.identity, MatLib.Particle, false, false);
                var rm = rg.GetComponent<MeshFilter>().sharedMesh;
                var uvs = new Vector2[rm.vertexCount];
                for (int u = 0; u < uvs.Length; u++) uvs[u] = new Vector2(0.5f, 0.5f);
                rm.uv = uvs;
                rg.AddComponent<Ripple>().Offset = k * 0.5f;
            }

            // 3 small dry pots by the puddle (about 2 dew each)
            Vector3[] potPos = { new Vector3(c.x + 6f, 0, c.z + 6f), new Vector3(c.x + 8.5f, 0, c.z + 2f), new Vector3(c.x - 6f, 0, c.z + 7f) };
            for (int i = 0; i < potPos.Length; i++)
                MakeDryPot(potPos[i], 1f, 1.3f, i, i == 1 ? Pal.TerracottaLight : Pal.Terracotta, false, (PotCare)i);

            // resources (GDD C: 씨앗 4, 고철 4) spread around the shelter and up toward the ramp
            float[,] seeds = { { 14.6f, 13.9f, 1 }, { 9.7f, -15.0f, 1 }, { 41.1f, 2.0f, 1 }, { 30.1f, 6.4f, 1 } };
            float[,] scrap = { { 34.4f, -6.4f, 1 }, { 32.9f, -18.2f, 1 }, { 25.8f, -10.8f, 1 }, { 16.0f, -17.5f, 1 } };
            Scatter(Res.Seed, seeds, 71);
            Scatter(Res.Scrap, scrap, 73);
        }

        /// <summary>A dry pot that blooms when sprayed (mode 2). waterSec × 1.6 dew is used from the tank.</summary>
        void MakeDryPot(Vector3 at, float scale, float waterSec, int seed, Color col, bool big, PotCare care)
        {
            var mb = new MeshBuilder();
            float h = 1.7f * scale;
            Props.Pot(mb, Vector3.zero, h, 0.65f * scale, 0.9f * scale, col, true, null);
            if (scale > 1.2f)
            {
                var rng = new Rng(seed + 300);
                for (int k = 0; k < 4; k++)   // dry leaves fallen around the foot
                    Props.Leaf(mb, new Vector3(rng.R(-1.6f, 1.6f), 0.03f, rng.R(-1.6f, 1.6f)), Quaternion.Euler(-4, rng.R(0, 360), 0), 0.9f, 0.4f, 0.1f, 4, (u, s) => s == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            }
            Vector3 gp = OnGround(at.x, at.z);
            var go = Props.Spawn("DryPot", mb, Props_, gp, Quaternion.Euler(0, seed * 70, 0), MatLib.VLit, false);
            var cc = go.AddComponent<CapsuleCollider>();
            cc.radius = 0.85f * scale;
            cc.height = 1.8f * scale;
            cc.center = Vector3.up * 0.9f * scale;
            var dp = go.AddComponent<DryPot>();
            dp.PlantRoot = Props.Child("PlantRoot", go.transform, new Vector3(0, h * 0.91f, 0)).transform;
            dp.AimOffset = Vector3.up * (h * 0.76f);
            dp.WaterNeed = waterSec;
            dp.InteractRadius = 2.6f * scale;
            dp.Setup(big, care, scale);
            Pots.Add(dp);
        }

        /// <summary>Three bigger dry pots out in the ring (near D, by the west wall, toward the ramp): ~4 dew each, ~10 dew each, a full tank per pot.</summary>
        void BuildRingPots()
        {
            Vector2[] at = { new Vector2(-33f, 42f), new Vector2(-37f, 64f), new Vector2(50f, 62f) };
            for (int i = 0; i < at.Length; i++)
            {
                Vector3 p = Polar(at[i].x, at[i].y);
                MakeDryPot(p, 1.55f, 6.2f, 10 + i, i == 1 ? Pal.TerracottaLight : Pal.TerracottaDark, true, new[] { PotCare.Prune, PotCare.Shade, PotCare.Soil }[i]);
            }
        }

        /// <summary>Garden facilities in the empty ring, the canyon mirror shard, and the growing core tree.</summary>
        void BuildGarden()
        {
            Vector3 cPots = Vector3.zero;
            int n = 0;
            foreach (var p in Pots) if (!p.Big) { cPots += p.PlantRoot.position; n++; }
            cPots = n > 0 ? cPots / n : ShelterPos;
            float FaceOut(Vector3 p) { Vector3 o = p - TreeC; return Quaternion.LookRotation(new Vector3(o.x, 0, o.z)).eulerAngles.y; }
            Reflector = GardenFacility.Create(Machines, OnGround(ReflectorSpot.x, ReflectorSpot.z), FaceOut(ReflectorSpot) + 20f, GardenFacility.Kind.Reflector, cPots);
            Compost = GardenFacility.Create(Machines, OnGround(CompostSpot.x, CompostSpot.z), FaceOut(CompostSpot), GardenFacility.Kind.Compost, Vector3.zero);
            Pump = GardenFacility.Create(Machines, OnGround(PumpSpot.x, PumpSpot.z), FaceOut(PumpSpot), GardenFacility.Kind.Pump, Vector3.zero);
            Mirror = MirrorShard.Create(Machines, OnGround(MirrorSpot.x, MirrorSpot.z));
            Tree = TreeGrowth.Create(Props_, treeLeavesGo, treeLimbEnds);
        }

        /// <summary>Skylight event: big pots that were left half-cared bloom late and small; bloomed pots stretch in the light.</summary>
        public int GardenSunEvent()
        {
            int late = 0;
            foreach (var p in Pots) if (p.LateBloom()) late++;
            foreach (var p in Pots) p.SunBoost();
            return late;
        }

        void MakeGiantLeaf(Vector3 root, Quaternion rot, float len, float width, float arch, int seed)
        {
            var dry = new MeshBuilder();
            var lush = new MeshBuilder();
            System.Func<float, int, Color> dryFn = (u, s) => Color.Lerp(s == 0 ? Pal.DryLeaf : Pal.DryLeafDark, Pal.DryLeafDark, Noise.Hash01((int)(u * 20), s, seed, 1) * 0.35f);
            System.Func<float, int, Color> lushFn = (u, s) => Color.Lerp(s == 0 ? Pal.Leaf : Pal.LeafDark, Pal.Grass3, Noise.Hash01((int)(u * 20), s, seed, 1) * 0.3f);
            Props.Leaf(dry, Vector3.zero, Quaternion.identity, len, width, arch, 12, dryFn, 1.5f);
            Props.Leaf(lush, Vector3.zero, Quaternion.identity, len, width, arch, 12, lushFn, 1.5f);
            Vector3 p = OnGround(root.x, root.z, 0.1f);
            var go = Props.Spawn("GiantLeaf", dry, Props_, p, rot, MatLib.VLit, true);
            Restorable.Make(go, dry, lush);
        }

        // ------------------------------------------------------------------ (D) mini stone fountain
        void BuildFountain()
        {
            Vector3 c = OnGround(FountainPos.x, FountainPos.z);
            var mb = new MeshBuilder();
            float r = 4.6f;
            // octagonal basin wall
            mb.Lathe(Vector3.zero, new[] { new Vector2(r, 0), new Vector2(r, 0.9f) }, 8, 22.5f, 382.5f, Pal.Stone, false,
                (s, i) => Pal.Jit(Pal.Stone, 0.05f, Noise.Hash01(s, i, 4, 4)));
            mb.Lathe(Vector3.zero, new[] { new Vector2(r + 0.35f, 0.9f), new Vector2(r - 0.5f, 0.9f) }, 8, 22.5f, 382.5f, Pal.StoneLight);
            mb.Lathe(Vector3.zero, new[] { new Vector2(r + 0.35f, 0.75f), new Vector2(r + 0.35f, 0.9f) }, 8, 22.5f, 382.5f, Pal.StoneLight);
            mb.Lathe(Vector3.zero, new[] { new Vector2(r - 0.5f, 0.9f), new Vector2(r - 0.5f, 0.15f) }, 8, 22.5f, 382.5f, Pal.StoneDark, false);
            mb.Cylinder(new Vector3(0, 0.05f, 0), r - 0.45f, r - 0.45f, 0.12f, 8, Quaternion.identity, Pal.StoneDark, Props.Darken(Pal.Stone, 0.2f), 0f, Mathf.PI / 8f);
            // central pedestal and two bowls
            mb.Cylinder(new Vector3(0, 0.15f, 0), 0.9f, 0.6f, 2.4f, 8, Quaternion.identity, Pal.Stone);
            mb.Lathe(new Vector3(0, 2.4f, 0), new[] { new Vector2(0.6f, 0), new Vector2(2.1f, 0.5f), new Vector2(2.3f, 0.75f), new Vector2(1.9f, 0.75f) }, 8, 22.5f, 382.5f, Pal.StoneLight);
            mb.Cylinder(new Vector3(0, 2.55f, 0), 1.9f, 1.9f, 0.18f, 8, Quaternion.identity, Pal.StoneDark, Props.Darken(Pal.Stone, 0.25f), 0f, Mathf.PI / 8f);
            mb.Cylinder(new Vector3(0, 3.1f, 0), 0.35f, 0.25f, 1.2f, 8, Quaternion.identity, Pal.Stone);
            mb.Lathe(new Vector3(0, 4.2f, 0), new[] { new Vector2(0.25f, 0), new Vector2(1.1f, 0.35f), new Vector2(1.2f, 0.5f), new Vector2(0.95f, 0.5f) }, 8, 22.5f, 382.5f, Pal.StoneLight);
            mb.Ico(new Vector3(0, 4.85f, 0), new Vector3(0.35f, 0.45f, 0.35f), 1, Pal.StoneLight);
            // moss stains and cracks
            var rng = new Rng(81);
            for (int i = 0; i < 10; i++)
            {
                float a = rng.R(0, Mathf.PI * 2);
                mb.Ico(new Vector3(Mathf.Cos(a) * (r + 0.1f), rng.R(0.1f, 0.6f), Mathf.Sin(a) * (r + 0.1f)), new Vector3(0.45f, 0.25f, 0.45f), 0, Pal.DustGrass, 0f, 0.2f, i);
            }
            var fgo = Props.Spawn("Fountain", mb, Props_, c, Quaternion.identity, MatLib.VLit, true);
            HideRenderer(fgo);               // old lathe basin = collider only; block-built visual as children
            BuildFountainArt(fgo.transform, r);

            // water surface (rises when restored)
            var water = new MeshBuilder();
            water.Cylinder(Vector3.zero, r - 0.5f, r - 0.5f, 0.05f, 8, Quaternion.identity, Color.white, null, 0f, Mathf.PI / 8f);
            FountainWater = Props.Spawn("FountainWater", water, fgo.transform, new Vector3(0, -0.2f, 0), Quaternion.identity, MatLib.Water, false, false).transform;
            var bowlWater = new MeshBuilder();
            bowlWater.Cylinder(Vector3.zero, 1.85f, 1.85f, 0.04f, 8, Quaternion.identity, Color.white, null, 0f, Mathf.PI / 8f);
            var bw = Props.Spawn("BowlWater", bowlWater, FountainWater, new Vector3(0, 2.95f, 0), Quaternion.identity, MatLib.Water, false, false);
            FountainWater.gameObject.SetActive(false);
            fountainJets = new[]
            {
                Fx.Fountain(fgo.transform, new Vector3(0, 5.2f, 0), 5.5f, 70f, 14f),
                Fx.Fountain(fgo.transform, new Vector3(0, 2.9f, 0), 2.5f, 90f, 60f)
            };
            foreach (var j in fountainJets) j.Stop();

            // valve: pipe + wheel on the side facing the base
            Vector3 dirToBase = (BasePos - c);
            dirToBase.y = 0;
            dirToBase.Normalize();
            Vector3 vp = c + dirToBase * (r + 0.9f);
            vp.y = H(vp.x, vp.z);
            var pipe = new MeshBuilder();
            var pipeStone = new MeshBuilder();
            Z1Art.ValvePipe(pipe, pipeStone);
            var vgo = Props.Spawn("ValvePipe", pipe, Props_, vp, Quaternion.LookRotation(dirToBase), MatLib.VLitSpec, false);
            Props.Spawn("ValveFooting", pipeStone, vgo.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            var vcol = vgo.AddComponent<CapsuleCollider>();
            vcol.radius = 1.1f;
            vcol.height = 2.4f;
            vcol.center = Vector3.up * 1.0f;
            var wheel = new MeshBuilder();
            Z1Art.ValveWheel(wheel);
            var wgo = Props.Spawn("ValveWheel", wheel, vgo.transform, new Vector3(0, 0.9f, 0.42f), Quaternion.Euler(90, 0, 0), MatLib.VLitSpec, false, true);
            Valve = vgo.AddComponent<FountainValve>();
            Valve.Wheel = wgo.transform;
            Valve.Costs = RecipeBook.FountainValve;
            Valve.Duration = 3f;
            Valve.AimOffset = Vector3.up * 1.2f;
            Valve.InteractRadius = 3f;

            // resources (GDD D: 고철 5, 유리 3), one each, around the fountain clearing
            float[,] fscrap = { { -20.3f, -13.8f, 1 }, { -13.2f, -18.8f, 1 }, { -5.4f, -11.2f, 1 }, { -16.8f, -3.4f, 1 }, { -8.6f, -4.4f, 1 } };
            float[,] fglass = { { -7.7f, -17.0f, 1 }, { -20.8f, -7.0f, 1 }, { -18.7f, -19.6f, 1 } };
            Scatter(Res.Scrap, fscrap, 91);
            Scatter(Res.Glass, fglass, 93);

            // giant watering can lying on its side (decor)
            var can = new MeshBuilder();
            can.Cylinder(Vector3.zero, 3.2f, 3.0f, 6.5f, 12, Quaternion.Euler(0, 0, 90), Pal.Teal, Pal.TealDark);
            can.Cylinder(new Vector3(-6.4f, 0.6f, 0), 0.5f, 0.35f, 7f, 8, Quaternion.Euler(0, 0, 60), Pal.Teal);
            can.Ring(new Vector3(-3.2f, 0, 0), 2.6f, 3.1f, 0.4f, 12, Pal.TealDark);
            can.Cylinder(new Vector3(-12.3f, 4.1f, 0), 0.9f, 0.5f, 0.8f, 10, Quaternion.Euler(0, 0, 60), Pal.Brass);
            var canGo = Props.Spawn("WateringCan", can, Props_, OnGround(-27f, -30f, 2.8f), Quaternion.Euler(0, -30, 6), MatLib.VLitSpec, true);
            HideRenderer(canGo);             // old cylinders = collider only
            var canMetal = new MeshBuilder();
            var canWood = new MeshBuilder();
            Z1Art.WateringCan(canMetal, canWood);
            Props.Spawn("WateringCanArt", canMetal, canGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("WateringCanGrip", canWood, canGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
        }

        /// <summary>Called by the game when the valve is repaired.</summary>
        public void ActivateFountain(bool instant)
        {
            FountainWater.gameObject.SetActive(true);
            foreach (var j in fountainJets) j.Play();
            if (instant) FountainWater.localPosition = new Vector3(0, 0.75f, 0);
            else StartCoroutine(RiseWater());
        }

        System.Collections.IEnumerator RiseWater()
        {
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 4f;
                FountainWater.localPosition = new Vector3(0, Mathf.Lerp(-0.2f, 0.75f, Mathf.SmoothStep(0, 1, t)), 0);
                yield return null;
            }
        }

        /// <summary>"숨겨진 씨앗/고철 노출" reward after Zone 1 restoration.</summary>
        public void RevealRewards()
        {
            // spread over the east half of the ring (toward the shelter, the ramp and the north glass), never one heap
            float[,] pts =
            {
                { 6.3f, 10.8f, 0 }, { 36.6f, -27.9f, 0 }, { 6.8f, 28.0f, 0 }, { 24.4f, -24.9f, 0 }, { 58.0f, -4.9f, 0 }, { 15.7f, 25.0f, 0 },
                { 24.5f, 22.6f, 0 }, { -3.1f, 23.9f, 0 },
                { 23.6f, 14.4f, 1 }, { 51.2f, 7.0f, 1 }, { 66.0f, -13.3f, 1 },
                { 19.0f, 3.9f, 2 }, { 17.5f, -4.1f, 2 }, { 44.1f, 12.0f, 2 }
            };
            var list = new List<ResourceNode>();
            for (int i = 0; i < pts.GetLength(0); i++)
            {
                var p = new Vector3(pts[i, 0], 0, pts[i, 1]);
                int k = (int)pts[i, 2];
                list.Add(k == 0 ? ScrapNode(p, 1, 201 + i) : k == 1 ? GlassNode(p, 1, 201 + i) : SeedNode(p, 1, 201 + i));
            }
            float d = 0.2f;
            foreach (var n in list)
            {
                Popper.Pop(n.gameObject, d, true);
                d += 0.25f;
            }
        }

        // ------------------------------------------------------------------ (E) gravel slope exit
        void BuildSlope()
        {
            // built in ramp-local space (x = u uphill, z = v across) under a rotated root at the ramp foot
            var rootGo = new GameObject("RampRoot");
            rootGo.transform.SetParent(Props_, false);
            rootGo.transform.position = RampBottom;
            rootGo.transform.rotation = RampRot;
            Transform rr = rootGo.transform;
            var mb = new MeshBuilder();
            var rng = new Rng(111);
            int segX = 10, segZ = 5;
            float x0 = 0f, x1 = RampLen, z0 = -RampHalfW, z1 = RampHalfW;
            System.Func<float, float, float> top = (x, z) =>
            {
                if (x <= x0) return 0f;
                if (x >= x1) return RampH;
                return (x - x0) / (x1 - x0) * RampH;
            };
            System.Func<float, float, float> HL = (u, v) => { Vector3 w = RampWorld(u, v); return H(w.x, w.z); };
            for (int i = 0; i < segX; i++)
            for (int j = 0; j < segZ; j++)
            {
                float xa = Mathf.Lerp(x0, x1, i / (float)segX), xb = Mathf.Lerp(x0, x1, (i + 1) / (float)segX);
                float za = Mathf.Lerp(z0, z1, j / (float)segZ), zb = Mathf.Lerp(z0, z1, (j + 1) / (float)segZ);
                float ja = (Noise.Hash01(i, j, 1, 5) - 0.5f) * 0.15f;
                Vector3 a = new Vector3(xa, top(xa, za) + ja, za), b = new Vector3(xb, top(xb, za), za);
                Vector3 cc = new Vector3(xb, top(xb, zb), zb), d = new Vector3(xa, top(xa, zb), zb);
                Color k = Color.Lerp(Pal.StoneDark, Pal.Stone, Noise.Hash01(i, j, 2, 5));
                mb.TriRaw(a, d, cc, MeshBuilder.Col(k));
                mb.TriRaw(a, cc, b, MeshBuilder.Col(Props.Darken(k, 0.04f)));
            }
            float px1 = PlatEnd;
            mb.QuadRaw(new Vector3(x1, RampH, z0), new Vector3(x1, RampH, z1), new Vector3(px1, RampH, z1), new Vector3(px1, RampH, z0), MeshBuilder.Col(Pal.Stone));
            foreach (float z in new[] { z0, z1 })
            {
                for (int i = 0; i < segX; i++)
                {
                    float xa = Mathf.Lerp(x0, x1, i / (float)segX), xb = Mathf.Lerp(x0, x1, (i + 1) / (float)segX);
                    Vector3 a = new Vector3(xa, -0.5f, z), b = new Vector3(xb, -0.5f, z), cc = new Vector3(xb, top(xb, z), z), d = new Vector3(xa, top(xa, z), z);
                    mb.Quad(a, b, cc, d, MeshBuilder.Col(Props.Darken(Pal.StoneDark, 0.08f)), new Vector3((xa + xb) * 0.5f, 0, (z0 + z1) * 0.5f));
                }
                mb.Quad(new Vector3(x1, -0.5f, z), new Vector3(px1, -0.5f, z), new Vector3(px1, RampH, z), new Vector3(x1, RampH, z),
                    MeshBuilder.Col(Props.Darken(Pal.StoneDark, 0.1f)), new Vector3((x1 + px1) * 0.5f, 5, (z0 + z1) * 0.5f));
            }
            // retaining stones along the platform sides (part breaks)
            for (float x = x1 + 1f; x < 24.2f; x += 2.6f)
                foreach (float z in new[] { z0 - 0.25f, z1 + 0.25f })
                    mb.ChamferBox(new Vector3(x, RampH * 0.5f + Noise.Hash01((int)x, (int)z, 2, 2) * 0.3f, z), new Vector3(2.5f, RampH + 0.6f, 0.5f), 0.12f, Quaternion.identity, Color.Lerp(Pal.StoneDark, Pal.Stone, Noise.Hash01((int)x, 1, 3, 3)));
            var rampGo = Props.Spawn("GravelSlope", mb, rr, Vector3.zero, Quaternion.identity, MatLib.VLit, true);
            rampGo.layer = 10;
            var peb = new MeshBuilder();
            for (int i = 0; i < 160; i++)
            {
                float x = rng.R(x0 + 0.5f, px1 - 2f), z = rng.R(z0 + 0.3f, z1 - 0.3f);
                Props.Pebble(peb, new Vector3(x, top(x, z) - 0.05f, z), rng.R(0.12f, 0.35f), rng, Color.Lerp(Pal.StoneLight, Pal.StoneDark, rng.F()));
            }
            for (int i = 0; i < 14; i++)
            {
                float x = rng.R(x0 + 1f, x1 + 2f);
                float z = (i % 2 == 0) ? z0 - rng.R(0.6f, 1.4f) : z1 + rng.R(0.6f, 1.4f);
                Props.Pebble(peb, new Vector3(x, HL(x, z) - 0.2f, z), rng.R(1.0f, 2.2f), rng, Color.Lerp(Pal.Stone, Pal.StoneDark, rng.F()));
            }
            Props.Spawn("Gravel", peb, rr, Vector3.zero, Quaternion.identity, MatLib.VLit, false);

            // signpost at the foot
            var sign = new MeshBuilder();
            var signIron = new MeshBuilder();
            Z1Art.RampSign(sign, signIron);   // timber post, planked arrow board, iron straps + shoe (Z1Art.cs)
            Vector3 sw = RampWorld(-2.5f, -6.5f);
            var sgo = Props.Spawn("Sign", sign, Props_, OnGround(sw.x, sw.z), Quaternion.Euler(0, RampYaw - 90f - 10f, 0), MatLib.VLit, false);
            Props.Spawn("SignIron", signIron, sgo.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var scol = sgo.AddComponent<CapsuleCollider>();
            scol.radius = 0.4f;
            scol.height = 2.6f;
            scol.center = Vector3.up * 1.3f;
            var sp = sgo.AddComponent<RampSign>();
            sp.Text = "↘ 공구 창고 (Zone 2) — 자갈 경사로가 미끄러워 걸어서는 못 올라가요. 카트가 필요해요!";
            sp.AimOffset = Vector3.up * 2f;

            // corridor sides up to the warehouse wall (bearing 72): the −v side meets it at u≈24.8, the +v side at u≈27.6
            AddLocalWall(rr, new Vector3((x1 + 25.1f) * 0.5f, 20f, z0 - 0.5f), new Vector3(25.1f - x1 + 2f, 40f, 1f));
            AddLocalWall(rr, new Vector3((x1 + 27.9f) * 0.5f, 20f, z1 + 0.5f), new Vector3(27.9f - x1 + 2f, 40f, 1f));
        }

        void AddLocalWall(Transform parent, Vector3 local, Vector3 s)
        {
            var go = new GameObject("Wall");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<BoxCollider>().size = s;
            go.layer = 2;
        }

        // ------------------------------------------------------------------ scatter
        void BuildScatter(DecoLayer deco)
        {
            var rng = new Rng(999);
            var pebbles = new MeshBuilder();
            for (int i = 0; i < 560; i++)
            {
                float x = rng.R(-58f, 78f), z = rng.R(-44f, 40f);
                if (!InZ1(x, z, -1.5f) || Near(x, z) || InRamp(x, z)) continue;
                float r = rng.Chance(0.1f) ? rng.R(0.8f, 1.6f) : rng.R(0.15f, 0.5f);
                Props.Pebble(pebbles, new Vector3(x, H(x, z) - r * 0.15f, z), r, rng, Color.Lerp(Pal.StoneLight, Pal.StoneDark, rng.F()));
            }
            Props.Spawn("Pebbles", pebbles, Props_, Vector3.zero, Quaternion.identity, MatLib.VLit, false);

            // dry tufts and twigs that turn green with the soil (DecoLayer)
            for (int i = 0; i < 1150; i++)
            {
                float x = rng.R(-58f, 78f), z = rng.R(-44f, 40f);
                if (!InZ1(x, z, -1.5f) || Near(x, z) || InRamp(x, z)) continue;
                int seed = rng.I(0, 100000);
                float h = rng.R(0.35f, 0.8f);
                Vector3 p = new Vector3(x, H(x, z) - 0.02f, z);
                deco.Add(p, (mb, lush) =>
                {
                    var r2 = new Rng(seed);
                    Props.Tuft(mb, p, h * (lush ? 1f : 0.85f) * 1f, r2.I(4, 8), r2, lush ? Pal.MossDark : Pal.DryLeafDark, lush ? Pal.Grass3 : Pal.DustGrass);
                });
            }
            for (int i = 0; i < 150; i++)
            {
                float x = rng.R(-58f, 78f), z = rng.R(-44f, 40f);
                if (!InZ1(x, z, -1.5f) || Near(x, z) || InRamp(x, z)) continue;
                Vector3 p = new Vector3(x, H(x, z) + 0.05f, z);
                float yaw = rng.R(0, 360), len = rng.R(1.2f, 2.6f);
                deco.Add(p, (mb, lush) =>
                {
                    mb.Cylinder(p, 0.06f, 0.04f, len, 5, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, 88), lush ? Pal.WoodDark : Pal.DryLeafDark);
                });
            }
            // a few giant plant labels stuck in the ground (scale cue)
            for (int i = 0; i < 3; i++)
            {
                Vector3[] lp = { new Vector3(-30f, 0, -4f), new Vector3(28f, 0, 6f), new Vector3(-6f, 0, 30f) };
                var lab = new MeshBuilder();
                lab.ChamferBox(new Vector3(0, 3f, 0), new Vector3(2.2f, 6f, 0.15f), 0.05f, Quaternion.identity, Pal.Cream);
                lab.Box(new Vector3(0, 4.6f, 0.08f), new Vector3(1.6f, 0.25f, 0.02f), Quaternion.identity, Pal.WoodDark);
                lab.Box(new Vector3(-0.2f, 4.1f, 0.08f), new Vector3(1.2f, 0.2f, 0.02f), Quaternion.identity, Pal.WoodDark * 1.2f);
                Props.Spawn("PlantLabel", lab, Props_, OnGround(lp[i].x, lp[i].z, -0.8f), Quaternion.Euler(rng.R(-8, 8), rng.R(0, 360), rng.R(-8, 8)), MatLib.VLit, true);
            }
            Fx.DustMotes(Props_, Polar(12f, 54f, 6f), new Vector3(100f, 12f, 80f), 900);
        }

        bool Near(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            if ((p - new Vector2(BasePos.x, BasePos.z)).magnitude < 8.5f) return true;
            if ((p - new Vector2(FountainPos.x, FountainPos.z)).magnitude < 5.6f) return true;
            if ((p - new Vector2(ShelterPos.x, ShelterPos.z + 1f)).magnitude < 3.6f) return true;
            return false;
        }

        static bool InRamp(float x, float z) { var l = RampLocal(x, z); return l.x > -1.5f && Mathf.Abs(l.y) < RampHalfW + 1.5f; }

        public Vector3 GroundPoint(float x, float z) => OnGround(x, z);
        /// <summary>Zone 1 nodes sit on the soil; nodes given with a height (Zone 2 floor) keep it.</summary>
        Vector3 NodeGround(Vector3 p) => p.y > 5f ? p : OnGround(p.x, p.z);
    }

    /// <summary>Soft light shaft quad that turns around its axis to face the camera (alpha-blended, not additive).</summary>
    public class LightShaft : MonoBehaviour
    {
        Vector3 axis;

        public static void Create(Transform parent, Vector3 groundPoint, Vector3 toSun, float length, float width, float alpha)
        {
            var go = new GameObject("LightShaft");
            go.transform.SetParent(parent, false);
            go.layer = 2;
            var mb = new MeshBuilder();
            Color32 c = new Color32(255, 243, 220, (byte)(alpha * 255));
            int i = mb.VertexCount;
            mb.V.Add(new Vector3(-width * 0.5f, 0, 0)); mb.V.Add(new Vector3(width * 0.5f, 0, 0));
            mb.V.Add(new Vector3(width * 0.5f, length, 0)); mb.V.Add(new Vector3(-width * 0.5f, length, 0));
            for (int k = 0; k < 4; k++) { mb.N.Add(Vector3.back); mb.C.Add(c); }
            mb.T.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            var mesh = mb.ToMesh("Shaft");
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MatLib.Shaft;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var s = go.AddComponent<LightShaft>();
            s.axis = toSun.normalized;
            go.transform.position = groundPoint;
            go.transform.rotation = Quaternion.LookRotation(Vector3.forward, s.axis);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 toCam = cam.transform.position - transform.position;
            Vector3 fwd = Vector3.ProjectOnPlane(-toCam, axis);
            if (fwd.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.LookRotation(fwd.normalized, axis);
        }
    }

    public class Ripple : MonoBehaviour
    {
        public float Offset;
        float t;
        Renderer r;

        void Update()
        {
            if (r == null) r = GetComponent<Renderer>();
            t += Time.deltaTime * 0.5f;
            float tt = t + Offset;
            float k = Mathf.Repeat(tt, 1f);
            transform.localScale = new Vector3(Mathf.Lerp(0.3f, 3.5f, k), 1f, Mathf.Lerp(0.3f, 3.5f, k));
            transform.localPosition = new Vector3(Mathf.Sin(Mathf.Floor(tt) * 2.3f) * 0.7f, 0.03f, Mathf.Cos(Mathf.Floor(tt) * 1.7f) * 0.7f);
            MatLib.Tint(r, new Color(0.9f, 0.97f, 1f, (1f - k) * 0.6f));
        }
    }
}
