using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Zone 3 〈물뿌리개 연못〉 (south-west ring, bearings Z3B0..Z3B1, ground level).
    /// A slipway comes down from the Zone 2 east door. Giant glass watering can (landmark), a murky pond with a
    /// cast-iron water pump on an island, fallen tin watering cans forming a channel, a filter housing, a small
    /// solar kiosk and a boat dock. Fallen-pot rubble closes the sector toward Zone 4 (and Zone 1 behind it).
    /// </summary>
    public partial class World
    {
        public const float Z3B0 = 128.6f, Z3B1 = 250f, Z3R0 = 26.2f, Z3R1 = 84.2f;
        public const float WaterY = -0.45f, PondFloor = -1.1f;
        /// <summary>Boat origin (keel bottom ≈ +0.14) height when floating: hull sits ~0.3 m deep.</summary>
        public const float BoatFloatY = WaterY - 0.42f;
        public const float ChannelBear0 = 213f, ChannelBear1 = 227f, ChannelR = 34.5f;
        /// <summary>Bearing of a channel can's upstream mouth (the clog).</summary>
        public static float ChannelMouthBear(int i) => (i == 0 ? ChannelBear0 : ChannelBear1) - 3.35f / ChannelR * Mathf.Rad2Deg;
        const float PondA = 21f, PondB = 13f, PondBear = 192f, PondR = 55f;

        public static Vector3 PondC => Polar(PondBear, PondR);
        public static Vector3 PondTan => new Vector3(Mathf.Cos(PondBear * Mathf.Deg2Rad), 0f, -Mathf.Sin(PondBear * Mathf.Deg2Rad));
        public static Vector3 PondRad => new Vector3(Mathf.Sin(PondBear * Mathf.Deg2Rad), 0f, Mathf.Cos(PondBear * Mathf.Deg2Rad));
        public static Vector3 PondWorld(float t, float q, float y = 0f) { var p = PondC + PondTan * t + PondRad * q; p.y = y; return p; }
        public static Vector2 PondLocal(float x, float z)
        {
            Vector3 d = new Vector3(x, 0f, z) - PondC;
            return new Vector2(Vector3.Dot(d, PondTan), Vector3.Dot(d, PondRad));
        }
        public static float PondE(float x, float z)
        {
            var l = PondLocal(x, z);
            return Mathf.Sqrt(l.x * l.x / (PondA * PondA) + l.y * l.y / (PondB * PondB));
        }
        public static Vector3 PumpIsland => PondWorld(2f, 0f);
        public static Vector3 ReedIsland => PondWorld(-12f, 6f);
        const float PumpIslandR = 4.6f, ReedIslandR = 3f;

        static float Bearing360(float x, float z) { float b = Bearing(x, z); return b < 0f ? b + 360f : b; }
        public static float Bearing360Public(float x, float z) => Bearing360(x, z);

        public static bool InZ3Sector(float x, float z, float margin = 0f)
        {
            float r = TreeDist(x, z);
            if (r < ShelfR - margin || r > GlassR + margin) return false;
            float b = Bearing360(x, z);
            float m = margin / Mathf.Max(r, 1f) * Mathf.Rad2Deg;
            return b > Z3B0 - m && b < Z3B1 + 2f + m;
        }

        /// <summary>On the Zone 3 ground level (not on the slipway top / in the warehouse).</summary>
        public static bool InZ3(Vector3 p, float margin = 0f) => p.y < 6f && InZ3Sector(p.x, p.z, margin);

        static float IslandLift(float h, float x, float z, Vector3 c, float rad, float top)
        {
            float d = new Vector2(x - c.x, z - c.z).magnitude;
            if (d > rad + 3.5f) return h;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rad + 3.5f, rad - 0.5f, d));
            return Mathf.Max(h, Mathf.Lerp(PondFloor, top, k));
        }

        /// <summary>Zone 3 ground height (also used for the collider mesh): soft moss ground, pond basin, two islands.</summary>
        public static float Z3H(float x, float z)
        {
            float n = Noise.Fbm(x * 0.07f, z * 0.07f, 33) - 0.5f;
            float h = 0.12f + n * 0.45f;
            float r = TreeDist(x, z);
            h += Mathf.Max(0f, 30f - r) * 0.1f + Mathf.Max(0f, r - 79f) * 0.12f;
            float e = PondE(x, z);
            if (e < 1.3f)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.3f, 0.78f, e));
                h = Mathf.Lerp(h, PondFloor + n * 0.25f, k);
            }
            h = IslandLift(h, x, z, PumpIsland, PumpIslandR, 0.35f);
            h = IslandLift(h, x, z, ReedIsland, ReedIslandR, 0.22f);
            return h;
        }

        /// <summary>Pond water (boats float here).</summary>
        public static bool IsWater(float x, float z) => InZ3Sector(x, z) && PondE(x, z) < 1.3f && Z3H(x, z) < WaterY - 0.05f;
        /// <summary>Too deep to walk (the robot is fished back to the shore).</summary>
        public static bool IsDeepWater(float x, float z) => InZ3Sector(x, z) && PondE(x, z) < 1.3f && Z3H(x, z) < WaterY - 0.22f;

        // ---- Zone 3 objects
        public PondPump Z3Pump;
        public PondFilter Filter;
        public readonly ChannelClog[] Clogs = new ChannelClog[2];
        public readonly ChannelSeam[] Seams = new ChannelSeam[2];
        public Z3Station Station;
        public BoatDock Dock;
        public readonly List<PondDeposit> Deposits = new List<PondDeposit>();
        public ResourceNode Z3Puddle;
        public Vector3 BoatDockSpot, GiantCanPos, VentPos, Z3SlipTop, Z3SlipFoot;
        public float BoatDockYaw;
        public bool Z3DoorIsOpen { get; private set; }
        public bool UpdraftOn { get; private set; }
        public float PondClarity => clarity;
        Transform z3Slats;
        GameObject z3Lock, z3Blocker, updraftRoot, lilyRoot;
        Signpost z3Sign;
        Renderer pondWater;
        float clarity, clarityTarget;
        PondLife pondLife;
        public string PondLifeInfo => pondLife == null ? "none" : $"active={pondLife.gameObject.activeSelf} fish={pondLife.VisibleFish} dragonflies={pondLife.VisibleFlies}";
        static readonly Color MurkyWater = new Color(0.38f, 0.36f, 0.26f, 0.9f);
        static readonly Color ClearWater = new Color(0.42f, 0.74f, 0.8f, 0.5f);

        Vector3 Z3G(float b, float r, float lift = 0f) { var p = Polar(b, r); p.y = Z3H(p.x, p.z) + lift; return p; }
        Vector3 Z3GP(Vector3 p, float lift = 0f) { p.y = Z3H(p.x, p.z) + lift; return p; }

        void BuildZone3()
        {
            var root = new GameObject("Zone3").transform;
            root.SetParent(Props_, false);
            BuildZ3Ground(root);
            BuildZ3Walls(root);
            BuildZ3Slipway(root);
            BuildZ3Pond(root);
            BuildZ3GiantCan(root);
            BuildZ3Channel(root);
            BuildZ3Facilities(root);
            BuildZ3Deposits(root);
            BuildZ3Flow(root);
            BuildZ3Nodes();
            BuildZ3Deco(root);
            Vector3 lightDir = Sun.transform.forward;
            LightShaft.Create(Props_, PumpIsland, -lightDir, 52f, 9f, 0.07f);
            LightShaft.Create(Props_, GiantCanPos, -lightDir, 52f, 8f, 0.06f);
            LightShaft.Create(Props_, Polar(228f, 50f), -lightDir, 52f, 7f, 0.05f);
        }

        // ------------------------------------------------------------------ ground
        void BuildZ3Ground(Transform root)
        {
            var mb = new MeshBuilder();
            const float db = 1f, dr = 1f;
            int nb = Mathf.CeilToInt((Z3B1 + 2f - Z3B0) / db), nr = Mathf.CeilToInt((Z3R1 - Z3R0) / dr);
            var P = new Vector3[nb + 1, nr + 1];
            for (int i = 0; i <= nb; i++)
            for (int j = 0; j <= nr; j++)
            {
                var p = Polar(Z3B0 + i * db, Z3R0 + j * dr);
                p.y = Z3H(p.x, p.z);
                P[i, j] = p;
            }
            Color moss = Pal.Moss, soil = Pal.SoilDry2, grass = Pal.Grass2;
            Color mud = new Color(0.46f, 0.38f, 0.27f), silt = new Color(0.29f, 0.32f, 0.23f), sand = new Color(0.66f, 0.58f, 0.42f);
            for (int i = 0; i < nb; i++)
            for (int j = 0; j < nr; j++)
            {
                Vector3 a = P[i, j], b = P[i + 1, j], c = P[i + 1, j + 1], d = P[i, j + 1];
                for (int tri = 0; tri < 2; tri++)
                {
                    Vector3 x0 = a, x1 = tri == 0 ? b : c, x2 = tri == 0 ? c : d;
                    Vector3 m = (x0 + x1 + x2) / 3f;
                    float h = m.y;
                    float jit = Noise.Hash01(i, j, tri, 91);
                    Color col;
                    if (h < WaterY - 0.05f) col = Color.Lerp(mud, silt, Mathf.InverseLerp(-0.5f, -1.0f, h));
                    else if (h < WaterY + 0.3f) col = Color.Lerp(Props.Darken(sand, 0.15f), sand, Mathf.InverseLerp(WaterY, WaterY + 0.3f, h));
                    else
                    {
                        float f = Noise.Fbm(m.x * 0.05f, m.z * 0.05f, 71);
                        col = Color.Lerp(soil, moss, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.65f, f)));
                        float e = PondE(m.x, m.z);
                        if (e < 1.6f) col = Color.Lerp(col, grass, 0.35f * Mathf.InverseLerp(1.6f, 1.1f, e));
                    }
                    col = Pal.Jit(col, 0.035f, jit);
                    // winding: clockwise seen from above (normal up)
                    Vector3 n = Vector3.Cross(x1 - x0, x2 - x0);
                    if (n.y < 0f) mb.TriRaw(x0, x2, x1, MeshBuilder.Col(col));
                    else mb.TriRaw(x0, x1, x2, MeshBuilder.Col(col));
                }
            }
            var go = Props.Spawn("Z3Ground", mb, root, Vector3.zero, Quaternion.identity, MatLib.VLit, true, false);
            go.layer = 10;
            go.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        // ------------------------------------------------------------------ boundaries
        void BuildZ3Walls(Transform root)
        {
            var rng = new Rng(303);
            var mb = new MeshBuilder();
            // b≈129: stacked pots + planks either side of the warehouse end wall (inner and outer strip)
            foreach (var span in new[] { new Vector2(Z3R0, 35.8f), new Vector2(80.2f, Z3R1 + 0.6f) })
            {
                float rm = (span.x + span.y) * 0.5f, len = span.y - span.x;
                AddBoxRot(Polar(129.2f, rm, 7f), new Vector3(1.6f, 16f, len), Quaternion.Euler(0, 129.2f, 0), 0);
                for (float r = span.x + 1.2f; r < span.y - 0.5f; r += 2.6f)
                {
                    Vector3 p = Z3G(129.6f, r, -0.2f);
                    float h = rng.R(2.4f, 3.4f);
                    Props.Pot(mb, p, h, h * 0.38f, h * 0.5f, Pal.Jit(Pal.Terracotta, 0.06f, rng.F()), true, rng.Chance(0.5f) ? (Color?)Pal.Leaf : null);
                    if (rng.Chance(0.7f))
                        Props.Pot(mb, p + Vector3.up * h * 0.98f + new Vector3(rng.R(-0.3f, 0.3f), 0, rng.R(-0.3f, 0.3f)), h * 0.7f, h * 0.27f, h * 0.36f,
                            Pal.Jit(Pal.TerracottaLight, 0.06f, rng.F()), true, null);
                }
                Props.Plank(mb, Polar(129.9f, rm, 1.6f), new Vector3(0.25f, 3.2f, len - 0.6f), Pal.WoodDark, 0.08f);
            }
            // b≈250: a wall of giant fallen-pot shards (blocks Zone 4 / the way back toward Zone 1)
            AddBoxRot(Polar(250.6f, (Z3R0 + Z3R1) * 0.5f, 8f), new Vector3(3f, 18f, Z3R1 - Z3R0 + 2f), Quaternion.Euler(0, 250.6f, 0), 0);
            for (int k = 0; k < 8; k++)
            {
                float r = 29f + k * 7.5f;
                float a0 = rng.R(-34f, -24f), a1 = rng.R(24f, 34f);
                var raw = new MeshBuilder();
                Props.PotShard(raw, rng.R(9f, 13f), 6.5f, 8f, 0.7f, a0, a1, 6, 0.45f, 1f, rng, k % 2 == 0);
                var shard = new MeshBuilder();
                shard.Add(raw, Matrix4x4.Translate(-Vector3.right * 7.2f));
                // the shard's chord lies along local Z: point it along the wall line (radial), bulge facing Zone 3
                Quaternion q = Quaternion.Euler(0, 250.6f + 180f + rng.R(-12f, 12f), rng.R(-6f, 6f));
                Vector3 p = Polar(251.2f, r, -0.6f);
                mb.Add(shard, Matrix4x4.TRS(p, q, Vector3.one));
            }
            // rubble at the foot of the shard wall
            for (int k = 0; k < 40; k++)
            {
                Vector3 p = Z3G(rng.R(247.5f, 250f), rng.R(Z3R0 + 1f, Z3R1 - 1f));
                Props.Pebble(mb, p, rng.R(0.35f, 1.1f), rng, Pal.Jit(rng.Chance(0.6f) ? Pal.TerracottaDark : Pal.StoneDark, 0.06f, rng.F()));
            }
            MakeSign(root, Z3G(246.2f, 52f), 250.6f + 90f,
                "깨진 화분 더미 — 너머는 Zone 4 쪽이에요. 아직은 지나갈 수 없어요");
            Props.Spawn("Z3Walls", mb, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
        }

        Signpost MakeSign(Transform root, Vector3 p, float yaw, string text)
        {
            var mb = new MeshBuilder();
            mb.Cylinder(Vector3.zero, 0.09f, 0.08f, 1.8f, 6, Quaternion.identity, Pal.WoodDark);
            mb.ChamferBox(new Vector3(0, 1.55f, 0.05f), new Vector3(1.5f, 0.6f, 0.08f), 0.03f, Quaternion.identity, Pal.WoodLight);
            mb.Box(new Vector3(0, 1.6f, 0.1f), new Vector3(1.1f, 0.1f, 0.01f), Quaternion.identity, Pal.RobotDark);
            mb.Box(new Vector3(0, 1.45f, 0.1f), new Vector3(0.8f, 0.08f, 0.01f), Quaternion.identity, Pal.RobotDark);
            var go = Props.Spawn("Sign", mb, root, p, Quaternion.Euler(0, yaw, 0), MatLib.VLit, false);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1.5f, 2f, 0.3f);
            col.center = Vector3.up * 1f;
            var sp = go.AddComponent<Signpost>();
            sp.Text = text;
            sp.AimOffset = Vector3.up * 1.5f;
            return sp;
        }

        // ------------------------------------------------------------------ slipway from the Zone 2 door
        void BuildZ3Slipway(Transform root)
        {
            Vector3 D0 = Polar(Z2B1, 56.85f, Z2Floor);
            Vector3 dir = Quaternion.Euler(0, Z2B1 + 90f, 0) * Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            const float landing = 3.6f, rampLen = 22f, width = 9.6f;
            Vector3 top = D0 + dir * landing;
            Vector3 foot = D0 + dir * (landing + rampLen);
            foot.y = Z3H(foot.x, foot.z) - 0.12f;
            Vector3 v = foot - top;
            Vector3 vExt = v + v.normalized * 1.6f;     // dig a little into the ground
            Quaternion rq = Quaternion.LookRotation(v.normalized, Vector3.up);
            Quaternion lq = Quaternion.LookRotation(dir, Vector3.up);
            Z3SlipTop = top;
            Z3SlipFoot = foot + dir * 1.5f;
            // colliders (ground layer so robot/cart/boat ground checks see them)
            AddBoxRot(D0 + dir * (landing * 0.5f) + Vector3.down * 0.3f, new Vector3(width, 0.6f, landing + 0.2f), lq, 10);
            AddBoxRot(top + vExt * 0.5f + rq * new Vector3(0, -0.3f, 0), new Vector3(width, 0.6f, vExt.magnitude), rq, 10);
            foreach (float s in new[] { -1f, 1f })
            {
                AddBoxRot(D0 + dir * (landing * 0.5f + 0.3f) + side * s * (width * 0.5f + 0.15f) + Vector3.up * 0.55f, new Vector3(0.3f, 1.1f, landing - 0.6f), lq, 0);
                AddBoxRot(top + v * 0.5f + side * s * (width * 0.5f + 0.15f) + rq * new Vector3(0, 0.55f, 0), new Vector3(0.3f, 1.1f, v.magnitude), rq, 0);
            }
            // planks
            var mb = new MeshBuilder();
            var rng = new Rng(128);
            float total = landing + v.magnitude;
            int k = 0;
            for (float s = 0.35f; s < total; s += 0.78f, k++)
            {
                Vector3 c; Quaternion q;
                if (s < landing) { c = D0 + dir * s; q = lq; }
                else { c = top + v.normalized * (s - landing); q = rq; }
                Color wc = Pal.Jit(k % 3 == 0 ? Pal.WoodLight : Pal.Wood, 0.05f, rng.F());
                mb.ChamferBox(c + q * new Vector3(rng.R(-0.15f, 0.15f), -0.08f, 0), new Vector3(width - rng.R(0f, 0.4f), 0.16f, 0.7f), 0.04f, q, wc);
                foreach (float x in new[] { -width * 0.36f, width * 0.36f })
                    mb.Box(c + q * new Vector3(x, 0.01f, 0), new Vector3(0.1f, 0.02f, 0.1f), q, Pal.IronDark);
            }
            // stringers, trestle posts, rails
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 e0 = D0 + side * s * (width * 0.5f - 0.3f);
                mb.ChamferBox(e0 + dir * landing * 0.5f + Vector3.down * 0.35f, new Vector3(0.35f, 0.5f, landing), 0.05f, lq, Pal.WoodDark);
                mb.ChamferBox(top + v * 0.5f + side * s * (width * 0.5f - 0.3f) + rq * new Vector3(0, -0.35f, 0), new Vector3(0.35f, 0.5f, v.magnitude), 0.05f, rq, Pal.WoodDark);
                for (float t = 0f; t <= 1.001f; t += 1f / 6f)
                {
                    Vector3 p = t < 0.01f ? D0 + dir * 0.8f : top + v * Mathf.Min(t, 0.92f);
                    p += side * s * (width * 0.5f + 0.15f);
                    float gy = Z3H(p.x, p.z);
                    if (p.y - gy > 0.6f)
                        mb.Cylinder(new Vector3(p.x, gy - 0.2f, p.z), 0.22f, 0.18f, p.y - gy - 0.1f, 6, Quaternion.identity, Pal.WoodDark);
                    // rail post + top rail
                    mb.Cylinder(p, 0.09f, 0.08f, 1.15f, 6, Quaternion.identity, Pal.Wood);
                }
                Vector3 r0 = D0 + dir * 0.6f + side * s * (width * 0.5f + 0.15f) + Vector3.up * 1.1f;
                Vector3 r1 = top + side * s * (width * 0.5f + 0.15f) + Vector3.up * 1.1f;
                Vector3 r2 = top + v * 0.92f + side * s * (width * 0.5f + 0.15f) + Vector3.up * 1.1f;
                mb.Cylinder(r0, 0.07f, 0.07f, (r1 - r0).magnitude, 6, Quaternion.FromToRotation(Vector3.up, r1 - r0), Pal.WoodLight);
                mb.Cylinder(r1, 0.07f, 0.07f, (r2 - r1).magnitude, 6, Quaternion.FromToRotation(Vector3.up, r2 - r1), Pal.WoodLight);
            }
            // cross braces under the ramp
            for (float t = 0.15f; t < 0.85f; t += 1f / 6f)
            {
                Vector3 a = top + v * t - side * (width * 0.5f) + Vector3.down * 0.5f;
                Vector3 b = top + v * (t + 1f / 6f) + side * (width * 0.5f) + Vector3.down * 0.5f;
                float ga = Z3H(a.x, a.z), gb = Z3H(b.x, b.z);
                if (a.y - ga < 1.2f) continue;
                Vector3 lo = new Vector3(a.x, Mathf.Lerp(ga, a.y, 0.35f), a.z);
                mb.Cylinder(lo, 0.08f, 0.08f, (b - lo).magnitude, 5, Quaternion.FromToRotation(Vector3.up, b - lo), Pal.WoodDark);
            }
            Props.Spawn("Z3Slipway", mb, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            MakeSign(root, Z3GP(foot + dir * 3f + side * 6.2f), Z2B1 + 90f + 200f,
                "물뿌리개 연못 — 가운데 워터 펌프를 살려 주세요. 보트는 물 위로, 집게는 연못 바닥으로");
        }

        // ------------------------------------------------------------------ pond
        void BuildZ3Pond(Transform root)
        {
            var rng = new Rng(192);
            // water surface: an ellipse disc a little larger than the basin (land covers the rim)
            var w = new MeshBuilder();
            const int seg = 48;
            Vector3 c0 = Vector3.zero;
            for (int k = 0; k < seg; k++)
            {
                float a0 = k / (float)seg * Mathf.PI * 2f, a1 = (k + 1) / (float)seg * Mathf.PI * 2f;
                Vector3 p0 = PondTan * Mathf.Cos(a0) * PondA * 1.24f + PondRad * Mathf.Sin(a0) * PondB * 1.24f;
                Vector3 p1 = PondTan * Mathf.Cos(a1) * PondA * 1.24f + PondRad * Mathf.Sin(a1) * PondB * 1.24f;
                Vector3 n = Vector3.Cross(p0 - c0, p1 - c0);
                if (n.y < 0f) w.TriRaw(c0, p1, p0, MeshBuilder.Col(Color.white));
                else w.TriRaw(c0, p0, p1, MeshBuilder.Col(Color.white));
            }
            var wgo = Props.Spawn("PondWater", w, root, PondC + Vector3.up * WaterY, Quaternion.identity, MatLib.Water, false, false);
            pondWater = wgo.GetComponent<Renderer>();
            clarity = clarityTarget = 0f;
            MatLib.Tint(pondWater, MurkyWater);
            // floor clutter: pebbles, weeds, a sunken thimble and a teaspoon (human-scale junk)
            var floor = new MeshBuilder();
            for (int i = 0; i < 70; i++)
            {
                float a = rng.R(0f, Mathf.PI * 2f), rr = Mathf.Sqrt(rng.F()) * 0.95f;
                Vector3 p = PondWorld(Mathf.Cos(a) * PondA * rr, Mathf.Sin(a) * PondB * rr);
                p.y = Z3H(p.x, p.z);
                if (p.y > WaterY - 0.1f) continue;
                if (rng.Chance(0.55f)) Props.Pebble(floor, p, rng.R(0.25f, 0.6f), rng, Pal.Jit(Pal.StoneDark, 0.08f, rng.F()));
                else Props.Tuft(floor, p, rng.R(0.5f, 1.1f), 5, rng, new Color(0.25f, 0.42f, 0.25f), new Color(0.38f, 0.55f, 0.3f));
            }
            Vector3 th = PondWorld(-8f, -3f); th.y = Z3H(th.x, th.z) - 0.1f;
            floor.Lathe(th, new[] { new Vector2(1.1f, 0f), new Vector2(1.15f, 1.6f), new Vector2(0.95f, 2f) }, 12, 0, 360, Pal.Iron, false,
                (s, i) => Pal.Jit(Pal.Iron, 0.06f, (s * 7 + i) % 5 * 0.2f));
            Vector3 sp = PondWorld(10f, 8f); sp.y = Z3H(sp.x, sp.z) + 0.1f;
            floor.ChamferBox(sp, new Vector3(0.3f, 0.08f, 4.5f), 0.04f, Quaternion.Euler(0, 40, 3), new Color(0.78f, 0.8f, 0.82f));
            floor.Ico(sp + Quaternion.Euler(0, 40, 0) * new Vector3(0, 0.15f, 2.6f), new Vector3(0.75f, 0.2f, 1.05f), 1, new Color(0.8f, 0.82f, 0.84f), 0f, 0f, 0, null, Quaternion.Euler(0, 40, 0));
            Props.Spawn("PondFloor", floor, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false, false);
            // islands: moss top, stones; reed island with cattails
            var isl = new MeshBuilder();
            foreach (var (c, rad) in new[] { (PumpIsland, PumpIslandR), (ReedIsland, ReedIslandR) })
                for (int k = 0; k < 14; k++)
                {
                    float a = k / 14f * Mathf.PI * 2f + rng.R(-0.2f, 0.2f);
                    Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (rad + rng.R(-0.2f, 0.5f));
                    p.y = Mathf.Max(WaterY - 0.1f, Z3H(p.x, p.z));
                    Props.Pebble(isl, p, rng.R(0.45f, 0.9f), rng, Pal.Jit(Pal.Stone, 0.07f, rng.F()));
                }
            for (int k = 0; k < 18; k++)
            {
                Vector3 p = ReedIsland + new Vector3(rng.R(-2.6f, 2.6f), 0, rng.R(-2.6f, 2.6f));
                p.y = Z3H(p.x, p.z);
                if (p.y < WaterY) continue;
                Z3Meshes.Reed(isl, p, rng.R(1.8f, 3.2f), rng);
            }
            // reeds along the shore
            for (int k = 0; k < 90; k++)
            {
                float a = rng.R(0f, Mathf.PI * 2f);
                float rr = rng.R(0.96f, 1.12f);
                Vector3 p = PondWorld(Mathf.Cos(a) * PondA * rr, Mathf.Sin(a) * PondB * rr);
                p.y = Z3H(p.x, p.z);
                if (p.y < WaterY - 0.25f || p.y > WaterY + 0.6f) continue;
                if ((p - BoatDockSpotRaw).sqrMagnitude < 25f) continue;
                Z3Meshes.Reed(isl, p, rng.R(1.4f, 2.8f), rng);
            }
            Props.Spawn("PondIslands", isl, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            // lily pads + pond life, revealed when the pump clears the water
            lilyRoot = new GameObject("Lilies");
            lilyRoot.transform.SetParent(root, false);
            var lil = new MeshBuilder();
            for (int k = 0; k < 26; k++)
            {
                float a = rng.R(0f, Mathf.PI * 2f), rr = rng.R(0.35f, 0.92f);
                Vector3 p = PondWorld(Mathf.Cos(a) * PondA * rr, Mathf.Sin(a) * PondB * rr);
                if ((p - PumpIsland).magnitude < PumpIslandR + 2.5f) continue;
                p.y = WaterY + 0.03f;
                Z3Meshes.LilyPad(lil, p, rng.R(0.6f, 1.2f), rng.R(0f, 360f), rng.Chance(0.3f), rng);
            }
            Props.Spawn("LilyPads", lil, lilyRoot.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
            lilyRoot.SetActive(false);
            pondLife = PondLife.Create(root);
        }

        static Vector3 BoatDockSpotRaw => PondWorld(-23.6f, 1.5f);

        // ------------------------------------------------------------------ giant glass watering can (landmark)
        void BuildZ3GiantCan(Transform root)
        {
            const float b = 143f;
            Vector3 c = Z3G(b, 36f, -0.25f);
            GiantCanPos = c;
            Quaternion q = Quaternion.Euler(0, b + 90f, 0);   // local +X inward, +Z clockwise (spout), -X outward (open panel)
            var go = new GameObject("GiantWateringCan");
            go.transform.SetParent(root, false);
            go.transform.position = c;
            go.transform.rotation = q;
            giantCanT = go.transform;
            var glass = new MeshBuilder();
            var metal = new MeshBuilder();
            Z3Meshes.GlassCanBody(glass, metal, 180f, 50f);
            Z3Meshes.GlassCanHandleSpout(metal, glass, out Vector3 rose);
            Props.Spawn("CanMetal", metal, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("CanGlass", glass, go.transform, Vector3.zero, Quaternion.identity, MatLib.Glass, false, false);
            // inside: moss bed, a forgotten seed pouch, a tiny hand trowel
            var inside = new MeshBuilder();
            var rng = new Rng(143);
            for (int k = 0; k < 10; k++)
                Props.Tuft(inside, new Vector3(rng.R(-2.6f, 2.6f), 0.25f, rng.R(-2.6f, 2.6f)), rng.R(0.4f, 0.8f), 5, rng, Pal.MossDark, Pal.Grass);
            inside.ChamferBox(new Vector3(1.6f, 0.45f, 1.2f), new Vector3(1.4f, 0.4f, 0.9f), 0.1f, Quaternion.Euler(0, 25, 0), Pal.Cream);
            Props.Spawn("CanInside", inside, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            // glass wall colliders around the body except the open panel
            for (int k = 0; k < 16; k++)
            {
                float a = (k + 0.5f) * 22.5f;
                float da = Mathf.DeltaAngle(a, 180f);
                if (Mathf.Abs(da) < 30f) continue;
                float t = a * Mathf.Deg2Rad;
                Vector3 lp = new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * 3.75f + Vector3.up * 3.5f;
                Quaternion lq = Quaternion.LookRotation(new Vector3(-Mathf.Sin(t), 0, Mathf.Cos(t)));
                AddBoxRot(go.transform.TransformPoint(lp), new Vector3(0.35f, 7.2f, 1.55f), q * lq, 0);
            }
            // handle + spout root colliders
            AddBoxRot(go.transform.TransformPoint(new Vector3(0, 3.5f, -5f)), new Vector3(0.8f, 6.5f, 3f), q, 0);
            // two copper coils hidden inside (find by walking in through the broken panel)
            CopperNode(go.transform.TransformPoint(new Vector3(-0.6f, 0f, -1.2f)), 2, 1431);
            // dew spot: drips from the rose into an endless puddle
            Vector3 roseW = go.transform.TransformPoint(rose);
            Vector3 pp = roseW + q * Vector3.forward * 0.6f;
            pp.y = Z3H(pp.x, pp.z) + 0.06f;
            var puddle = new MeshBuilder();
            for (int i = 0; i < 14; i++)
            {
                float a0 = i / 14f * Mathf.PI * 2f, a1 = (i + 1) / 14f * Mathf.PI * 2f;
                float r0 = 2.3f + Mathf.Sin(a0 * 3f) * 0.35f, r1 = 2.3f + Mathf.Sin(a1 * 3f) * 0.35f;
                puddle.TriRaw(Vector3.zero, new Vector3(Mathf.Cos(a1) * r1, 0, Mathf.Sin(a1) * r1), new Vector3(Mathf.Cos(a0) * r0, 0, Mathf.Sin(a0) * r0), MeshBuilder.Col(Color.white));
            }
            Props.Spawn("Z3Puddle", puddle, root, pp, Quaternion.identity, MatLib.Water, false, false);
            Z3Puddle = ResourceNode.Create(Nodes, pp, Res.Water, 999, new MeshBuilder(), MatLib.VLit, 1.4f, false);
            Z3Puddle.Infinite = true;
            Z3Puddle.GetComponent<SphereCollider>().center = Vector3.zero;
            Z3Puddle.AimOffset = Vector3.up * 0.1f;
            Fx.Drips(root, roseW + Vector3.down * 0.2f, 0.5f);
        }

        // ------------------------------------------------------------------ fallen watering-can channel
        void BuildZ3Channel(Transform root)
        {
            var rng = new Rng(216);
            // two fallen cans form the channel (A, B: clogged mouth + split seam), a third lies spilled toward the pond
            float[] bears = { ChannelBear0, ChannelBear1, 233f };
            for (int i = 0; i < 3; i++)
            {
                float b = bears[i];
                bool spill = i == 2;
                Vector3 c = spill ? Z3G(b, 50f, -0.35f) : Z3G(b, 34.5f, -0.35f);
                float yaw = spill ? b + 8f : b + 90f;
                Quaternion q = Quaternion.Euler(0, yaw, rng.R(-3f, 3f));
                var mb = new MeshBuilder();
                Z3Meshes.FallenCan(mb, rng, i == 1);
                var can = Props.Spawn("FallenCan" + i, mb, root, c, q, MatLib.VLitSpec, false);
                AddBoxRot(c + Vector3.up * 1.65f, new Vector3(3.4f, 3.3f, 6.4f), Quaternion.Euler(0, yaw, 0), 0);
                // a trickle of water along the bottom inside
                var tr = new MeshBuilder();
                tr.Box(new Vector3(0, 0.22f, 0), new Vector3(1.4f, 0.02f, 6.2f), Quaternion.identity, Color.white);
                var tg = Props.Spawn("Trickle", tr, can.transform, Vector3.zero, Quaternion.identity, MatLib.Water, false, false);
                if (i == 2) continue;
                // clog at the upstream mouth (toward lower bearing), seam split on the outer side
                Vector3 mouth = c + q * new Vector3(0, 0, -3.35f) - Vector3.up * 0.0f;
                Clogs[i] = ChannelClog.Create(root, mouth, Quaternion.Euler(0, b + 90f, 0), i, rng);
                Vector3 seam = c + q * new Vector3(-1.75f, 1.5f, 0.6f);   // local -X = outward
                Seams[i] = ChannelSeam.Create(root, seam, Quaternion.Euler(0, b, 0), i);
            }
            // vent at the end of the channel (updraft after the pump)
            VentPos = Z3G(240f, 31f);
            var vm = new MeshBuilder();
            vm.Cylinder(Vector3.zero, 2.3f, 2.1f, 0.35f, 14, Quaternion.identity, Pal.StoneDark, Pal.Stone);
            vm.Ring(new Vector3(0, 0.35f, 0), 1.7f, 2.0f, 0.1f, 14, Pal.Brass);
            for (int k = -3; k <= 3; k++)
                vm.Box(new Vector3(k * 0.45f, 0.38f, 0), new Vector3(0.12f, 0.08f, 3.3f * Mathf.Sqrt(1f - (k * 0.45f / 1.75f) * (k * 0.45f / 1.75f))), Quaternion.identity, Pal.IronDark);
            var vgo = Props.Spawn("UpdraftVent", vm, root, VentPos, Quaternion.identity, MatLib.VLitSpec, true);
            updraftRoot = new GameObject("Updraft");
            updraftRoot.transform.SetParent(root, false);
            updraftRoot.transform.position = VentPos;
            LightShaft.Create(updraftRoot.transform, VentPos, Vector3.up, 26f, 3.6f, 0.1f);
            var ps = Fx.Make("UpdraftLeaves", updraftRoot.transform, Vector3.up * 0.4f);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = 4.5f;
            m.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.85f, 0.45f), new Color(0.95f, 0.8f, 0.45f));
            m.maxParticles = 80;
            var em = ps.emission; em.rateOverTime = 12f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.6f; sh.rotation = new Vector3(-90f, 0f, 0f);
            ps.Play();
            updraftRoot.SetActive(false);
            MakeSign(root, Z3G(236f, 38.5f), 236f + 90f, "상승기류 구멍 — 잠자리 호버 드론이 있어야 탈 수 있어요 (Zone 4 · 아직 잠김)");
        }

        // ------------------------------------------------------------------ facilities
        void BuildZ3Facilities(Transform root)
        {
            // pump on the island (landmark), facing the boat dock
            Vector3 pc = PumpIsland; pc.y = Z3H(pc.x, pc.z);
            float toDock = Mathf.Atan2(BoatDockSpotRaw.x - pc.x, BoatDockSpotRaw.z - pc.z) * Mathf.Rad2Deg;
            Z3Pump = PondPump.Create(Machines, pc, Quaternion.Euler(0, toDock + 90f, 0));
            // filter housing near the inner shore, with a floating pipe to the pump island
            Vector3 fc = Z3G(203.5f, 37.8f);
            float toPump = Mathf.Atan2(pc.x - fc.x, pc.z - fc.z) * Mathf.Rad2Deg;
            Filter = PondFilter.Create(Machines, fc, Quaternion.Euler(0, toPump, 0));
            var pipe = new MeshBuilder();
            Vector3 a = fc + Quaternion.Euler(0, toPump, 0) * new Vector3(0, 1.6f, 1.6f);
            Vector3 b = pc + (fc - pc).normalized * 2.4f; b.y = WaterY + 0.15f;
            Vector3 a2 = a + (b - a).normalized * 3f; a2.y = Mathf.Max(WaterY + 0.15f, Z3H(a2.x, a2.z) + 0.3f);
            foreach (var (p0, p1) in new[] { (a, a2), (a2, b) })
            {
                Vector3 d = p1 - p0;
                pipe.Cylinder(p0, 0.36f, 0.36f, d.magnitude, 10, Quaternion.FromToRotation(Vector3.up, d), Z3Meshes.TinDark);
            }
            for (float t = 0.15f; t < 1f; t += 0.2f)
            {
                Vector3 f = Vector3.Lerp(a2, b, t);
                pipe.Cylinder(f + Vector3.down * 0.35f, 0.5f, 0.55f, 0.35f, 8, Quaternion.FromToRotation(Vector3.up, Vector3.Cross(b - a2, Vector3.up)) * Quaternion.Euler(0, 0, 0), new Color(0.86f, 0.68f, 0.46f));
            }
            Props.Spawn("FilterPipe", pipe, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            // solar kiosk (charge point once fixed)
            Station = Z3Station.Create(Machines, Z3G(160f, 73f), Quaternion.Euler(0, 160f + 180f, 0));
            // boat dock post on the west shore
            BoatDockSpot = BoatDockSpotRaw; BoatDockSpot.y = Z3H(BoatDockSpot.x, BoatDockSpot.z) + 0.15f;
            BoatDockYaw = Mathf.Atan2(PondC.x - BoatDockSpot.x, PondC.z - BoatDockSpot.z) * Mathf.Rad2Deg;
            Dock = BoatDock.Create(Machines, Z3GP(PondWorld(-25.2f, 4.6f)), Quaternion.Euler(0, BoatDockYaw, 0));
            var pier = new MeshBuilder();
            Quaternion dq = Quaternion.Euler(0, BoatDockYaw, 0);
            for (int k = 0; k < 6; k++)
            {
                Vector3 p = BoatDockSpot + dq * new Vector3(-2.2f, 0, -1.5f + k * 0.8f);
                p.y = Mathf.Max(WaterY + 0.25f, Z3H(p.x, p.z) + 0.2f);
                pier.ChamferBox(p, new Vector3(1.6f, 0.14f, 0.7f), 0.04f, dq, k % 2 == 0 ? Pal.WoodLight : Pal.Wood);
            }
            Props.Spawn("DockPlanks", pier, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
        }

        // ------------------------------------------------------------------ pond deposits (winch)
        void BuildZ3Deposits(Transform root)
        {
            var list = new (float t, float q, Res r, int n, bool screen)[]
            {
                (-15f, -4f, Res.Amber, 2, false), (-6f, 8f, Res.Amber, 1, false), (14f, 5f, Res.Amber, 2, false), (-18f, 2f, Res.Amber, 2, false),
                (8f, -7f, Res.Copper, 2, false), (-2f, -9f, Res.Copper, 2, false), (17f, -2f, Res.Copper, 2, false),
                (5f, 9f, Res.Scrap, 1, true),
            };
            int seed = 0;
            foreach (var d in list)
            {
                Vector3 p = PondWorld(d.t, d.q); p.y = Z3H(p.x, p.z);
                Deposits.Add(PondDeposit.Create(Machines, p, d.r, d.n, d.screen, 500 + seed++));
            }
        }

        // ------------------------------------------------------------------ land nodes
        void BuildZ3Nodes()
        {
            var scrap = new (float b, float r, int n)[]
            {
                (134,40,2),(137,74,2),(150,30,1),(145,78,2),(152,46,1),(156,78,2),(160,56,2),(164,30,1),(166,66,2),(170,34,2),(176,74,2),
                (184,31,1),(190,78,2),(198,33,2),(204,76,1),(212,72,2),(220,48,2),(224,70,2),(230,40,1),(236,60,2),(242,76,2),(246,46,2)
            };
            var glass = new (float b, float r, int n)[]
            {
                (140,48,1),(148,30,1),(151,80,1),(168,78,1),(180,36,1),(194,74,1),(208,30,1),(218,80,1),(228,56,2),(241,40,1),(232,74,1)
            };
            int s = 3000;
            foreach (var n in scrap) ScrapNode(Z3G(n.b, n.r), n.n, s++);
            foreach (var n in glass) GlassNode(Z3G(n.b, n.r), n.n, s++);
            CopperNode(Z3G(244f, 62f), 1, s++);
            CopperNode(Z3G(166f, 40f), 1, s++);
            // reed island stash (boat only)
            Vector3 ri = ReedIsland;
            GlassNode(Z3GP(ri + new Vector3(1.1f, 0, 0.6f)), 1, s++);
            ScrapNode(Z3GP(ri + new Vector3(-0.9f, 0, -0.8f)), 2, s++);
            CopperNode(Z3GP(ri + new Vector3(0.2f, 0, -1.4f)), 1, s++);
        }

        // ------------------------------------------------------------------ deco
        void BuildZ3Deco(Transform root)
        {
            var rng = new Rng(777);
            var mb = new MeshBuilder();
            for (int i = 0; i < 260; i++)
            {
                float b = rng.R(Z3B0 + 1f, Z3B1 - 2f), r = rng.R(Z3R0 + 1f, Z3R1 - 1f);
                Vector3 p = Z3G(b, r);
                if (p.y < WaterY + 0.15f) continue;
                if ((p - GiantCanPos).magnitude < 4.5f) continue;
                if (NearSlipway(p) || (p - BoatDockSpot).magnitude < 3.5f) continue;
                float f = rng.F();
                if (f < 0.55f) Props.Tuft(mb, p, rng.R(0.5f, 1.2f), 5, rng, Pal.Grass2, Pal.Grass3);
                else if (f < 0.72f) Props.Clover(mb, p, rng.R(0.5f, 0.9f), rng);
                else if (f < 0.84f) Props.Flower(mb, p, rng.R(0.6f, 1.2f), rng.Chance(0.5f) ? Pal.FlowerYellow : Pal.FlowerLilac, rng);
                else if (f < 0.94f) Props.Pebble(mb, p, rng.R(0.2f, 0.5f), rng, Pal.Jit(Pal.Stone, 0.06f, rng.F()));
                else Props.Leaf(mb, p + Vector3.up * 0.03f, Quaternion.Euler(-4, rng.R(0, 360), 0), rng.R(1f, 1.8f), 0.7f, 0.06f, 4,
                    (u, sd) => sd == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            }
            // a few small terracotta pots and a tipped tin watering can on the outer band (cozy clutter)
            for (int i = 0; i < 7; i++)
            {
                Vector3 p = Z3G(rng.R(140f, 240f), rng.R(78f, 82f), -0.1f);
                float h = rng.R(1.4f, 2.4f);
                Props.Pot(mb, p, h, h * 0.36f, h * 0.48f, Pal.Jit(Pal.Terracotta, 0.06f, rng.F()), true, rng.Chance(0.6f) ? (Color?)Pal.Leaf : null);
            }
            var tip = new MeshBuilder();
            Z3Meshes.FallenCan(tip, rng, true);
            mb.Add(tip, Matrix4x4.TRS(Z3G(184f, 79.5f, -0.3f), Quaternion.Euler(0, 184f + 60f, 0), Vector3.one * 0.55f));
            Props.Spawn("Z3Deco", mb, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
        }

        bool NearSlipway(Vector3 p)
        {
            Vector3 D0 = Polar(Z2B1, 56.85f);
            Vector3 dir = Quaternion.Euler(0, Z2B1 + 90f, 0) * Vector3.forward;
            Vector3 d = new Vector3(p.x - D0.x, 0, p.z - D0.z);
            float s = Vector3.Dot(d, dir);
            float lat = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, dir)));
            return s > -1f && s < 28f && lat < 6.2f;
        }

        // ------------------------------------------------------------------ Zone 3 door (east end of the warehouse)
        void BuildZ3DoorParts(Transform root, Vector3 c, Quaternion q, Vector3 inward)
        {
            var slats = new MeshBuilder();
            for (int k = 0; k < 14; k++)
            {
                Color sc = Pal.Jit(new Color(0.36f, 0.5f, 0.52f), 0.05f, Noise.Hash01(k, 2, 3, 4));
                slats.ChamferBox(c + Vector3.up * (Z2Floor + 0.35f + k * 0.62f), new Vector3(0.2f, 0.58f, 9.6f), 0.06f, q, sc);
            }
            z3Slats = Props.Spawn("Z3DoorSlats", slats, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false).transform;
            var lk = new MeshBuilder();
            lk.Box(c + inward * 0.2f + Vector3.up * (Z2Floor + 2.6f), new Vector3(0.12f, 0.12f, 9f), q, Pal.Iron);
            lk.ChamferBox(c + inward * 0.35f + Vector3.up * (Z2Floor + 2.3f), new Vector3(0.35f, 0.8f, 0.7f), 0.08f, q, Pal.Brass);
            lk.Ring(c + inward * 0.35f + Vector3.up * (Z2Floor + 2.65f), 0.15f, 0.25f, 0.1f, 8, Pal.Iron);
            z3Lock = Props.Spawn("Z3DoorLock", lk, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            z3Blocker = new GameObject("Z3DoorBlocker");
            z3Blocker.transform.SetParent(root, false);
            z3Blocker.transform.position = c + Vector3.up * (Z2Floor + 4.7f);
            z3Blocker.transform.rotation = q;
            z3Blocker.AddComponent<BoxCollider>().size = new Vector3(1.2f, 9.4f, 10f);
        }

        public string Z3SignText(Progress p)
        {
            if (Z3DoorIsOpen) return "물뿌리개 연못 (Zone 3) — 나뭇잎 보트로 연못을 건너 가운데 펌프를 살려 주세요";
            if (!p.SkylightRepaired) return "물뿌리개 연못 (Zone 3) 가는 문 — 녹슬어 꽉 잠겼어요. 아직은 열 수 없어요";
            return "문 너머는 연못이에요 — 나뭇잎 보트가 있어야 열어 줄게요 (프린터에서 제작)";
        }

        /// <summary>Door state + pond clarity + updraft. Called by the game every frame.</summary>
        public void TickZ3(Game g, Vector3 playerPos, float dt)
        {
            if (z3Sign != null) z3Sign.Text = Z3SignText(g.Progress);
            if (!Z3DoorIsOpen && g.Progress.Z3DoorMayOpen && Vector3.Distance(playerPos, Z3Door) < 16f) OpenZ3Door(false);
            if (pondWater != null && !Mathf.Approximately(clarity, clarityTarget))
            {
                clarity = Mathf.MoveTowards(clarity, clarityTarget, dt / 4f);
                MatLib.Tint(pondWater, Color.Lerp(MurkyWater, ClearWater, Mathf.SmoothStep(0f, 1f, clarity)));
            }
        }

        public void OpenZ3Door(bool instant)
        {
            if (Z3DoorIsOpen) return;
            Z3DoorIsOpen = true;
            if (z3Blocker != null) z3Blocker.SetActive(false);
            if (z3Lock != null)
            {
                if (!instant) Fx.Burst(z3Lock.GetComponent<Renderer>().bounds.center, Pal.Brass, Pal.Iron, 18, 3f, 0.18f);
                z3Lock.SetActive(false);
            }
            if (z3Sign != null)
            {
                // move the sign beside the opening
                Quaternion q = Quaternion.Euler(0, Z2B1, 0);
                Vector3 inward = Quaternion.Euler(0, Z2B1 - 90f, 0) * Vector3.forward;
                z3Sign.transform.position = Polar(Z2B1, 63.4f, Z2Floor) + inward * 0.9f;
                var col = z3Sign.GetComponent<BoxCollider>();
                col.size = new Vector3(1.4f, 3f, 0.6f);
                col.center = Vector3.up * 1.5f;
            }
            if (instant) { if (z3Slats != null) z3Slats.localPosition = Vector3.up * 9.2f; }
            else StartCoroutine(RollUpDoor());
            AudioFX.I?.Build();
        }

        IEnumerator RollUpDoor()
        {
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / 2.6f);
                if (z3Slats != null) z3Slats.localPosition = Vector3.up * (9.2f * Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
        }

        /// <summary>Pump reward: water clears over ~4 s, lily pads + pond life, the updraft wakes.</summary>
        public void ActivatePond(bool instant)
        {
            clarityTarget = 1f;
            if (instant) { clarity = 1f; MatLib.Tint(pondWater, ClearWater); }
            if (lilyRoot != null) { lilyRoot.SetActive(true); if (!instant) Popper.Pop(lilyRoot, 1.2f, true); }
            if (pondLife != null) pondLife.Wake(instant ? 0f : 1.5f);
            UpdraftOn = true;
            if (updraftRoot != null) updraftRoot.SetActive(true);
        }

        /// <summary>Spawn point for Zone 3 refill heaps (anti soft-lock).</summary>
        public Vector3 Z3RefillSpot(int n) => Z3G(new[] { 140f, 176f, 222f }[n % 3], new[] { 62f, 77f, 50f }[n % 3]);

        public Vector3 Z3GroundPoint(Vector3 p, float lift = 0f) => Z3GP(p, lift);
    }
}
