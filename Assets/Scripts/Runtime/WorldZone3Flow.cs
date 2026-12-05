using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Zone 3 water-flow restoration: four segments that each bring water to the pond and revive one bank.
    ///  1 정원 호스: drain cover off the inlet pit (magnet) · patch the split hose (repair) · open the tap on the giant can ([E])
    ///  2 깡통 수로: the two fallen-can channels (existing clogs + seams) · crank the ruler sluice open ([E])
    ///  3 여과기: pull the floating junk off the intake (magnet) · find the screen (boat winch) · fix the filter (repair)
    ///  4 펌프: prime the pump funnel (spray) · repair the pump (parts) · open the main valve ([E]) → the whole pond clears
    /// </summary>
    public partial class World
    {
        public FlowMagnetJunk DrainCover;
        public FlowPatch HoseSplit;
        public FlowValve HoseTap, Sluice, MainValve;
        public readonly List<FlowMagnetJunk> Debris = new List<FlowMagnetJunk>();
        public PrimeFunnel Funnel;
        public ResourceNode IslandCup;
        public readonly BankBloom[] Banks = new BankBloom[4];
        public Vector3 InletPit, SluicePos, FlowBank3, PipeEnd;
        FlowStream hoseStream, chanStream, gateStream;
        ParticleSystem hoseJet, pipeOut;
        Transform giantCanT;
        float flowClarity;

        public float FlowClarity => flowClarity;

        void BuildZ3Flow(Transform root)
        {
            var rng = new Rng(4040);
            BuildFlowHose(root, rng);
            BuildFlowSluice(root, rng);
            BuildFlowFilter(root, rng);
            BuildFlowPump(root, rng);
            BuildBanks(root);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>Catmull-Rom through control points, resampled every `step` m, snapped to the ground (+lift).</summary>
        static List<Vector3> Spline(List<Vector3> cp, float step, float lift, bool clampWater)
        {
            var dense = new List<Vector3>();
            for (int i = 0; i + 1 < cp.Count; i++)
            {
                Vector3 p0 = cp[Mathf.Max(0, i - 1)], p1 = cp[i], p2 = cp[i + 1], p3 = cp[Mathf.Min(cp.Count - 1, i + 2)];
                for (int k = 0; k < 12; k++)
                {
                    float t = k / 12f, t2 = t * t, t3 = t2 * t;
                    dense.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            dense.Add(cp[cp.Count - 1]);
            var outp = new List<Vector3> { dense[0] };
            float acc = 0f;
            for (int i = 1; i < dense.Count; i++)
            {
                acc += Vector3.Distance(Flat(dense[i]), Flat(dense[i - 1]));
                if (acc >= step || i == dense.Count - 1) { outp.Add(dense[i]); acc = 0f; }
            }
            for (int i = 0; i < outp.Count; i++)
            {
                var p = outp[i];
                float h = Z3H(p.x, p.z);
                p.y = clampWater ? Mathf.Max(h + lift, WaterY + 0.03f) : h + lift;
                outp[i] = p;
            }
            return outp;
        }

        // ------------------------------------------------------------------ 1. garden hose from the giant can
        void BuildFlowHose(Transform root, Rng rng)
        {
            Transform can = giantCanT;
            Vector3 dirL = new Vector3(-0.34f, 0f, 0.94f).normalized;
            Vector3 tapPos = can.TransformPoint(dirL * 4.0f + Vector3.up * 0.75f);
            Quaternion tapRot = can.rotation * Quaternion.LookRotation(dirL);
            HoseTap = FlowValve.Create(Machines, tapPos, tapRot, FlowPart.HoseTap, new Vector3(1.0f, 1.6f, 1.8f), new Vector3(0, 0, 0.3f), 0.5f);
            var tb = new MeshBuilder();
            FlowMeshes.TapBody(tb);
            Props.Spawn("TapBody", tb, HoseTap.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var th = new MeshBuilder();
            FlowMeshes.TapHandle(th, FlowMeshes.ValveRed, 1.3f);
            HoseTap.Wheel = Props.Spawn("TapHandle", th, HoseTap.transform, new Vector3(0, 0.62f, 0.45f), Quaternion.identity, MatLib.VLitSpec, false).transform;
            HoseTap.WheelAxis = Vector3.up; HoseTap.Turns = 2f; HoseTap.OpenTime = 2.0f;
            HoseTap.Verb = "수도꼭지 돌리기"; HoseTap.NameClosed = "잠긴 정원 수도꼭지"; HoseTap.NameOpen = "열린 정원 수도꼭지";
            HoseTap.Bind();

            // inlet pit on the north-west bank, covered by a fallen drain cover
            InletPit = Z3GP(PondWorld(-14.6f, -11.5f));
            Vector3 toCan = Flat(GiantCanPos - InletPit).normalized;
            var pit = new MeshBuilder();
            FlowMeshes.InletPit(pit, rng, 1.15f);
            Props.Spawn("InletPit", pit, root, InletPit, Quaternion.identity, MatLib.VLit, false);
            var dc = new MeshBuilder();
            FlowMeshes.DrainCover(dc, rng);
            DrainCover = FlowMagnetJunk.Create(Machines, InletPit + Vector3.up * 0.02f, Mathf.Atan2(toCan.x, toCan.z) * Mathf.Rad2Deg + 90f, FlowPart.DrainCover, 0, false, dc,
                "배수구를 덮은 쇠 거름망", "치운 배수구 거름망", new Vector3(2.0f, 0.5f, 2.0f), 0.3f);

            // nozzle beside the pit, muzzle toward it
            Vector3 noz = Z3GP(InletPit + toCan * 2.3f + Vector3.Cross(Vector3.up, toCan) * 0.4f, 0.02f);
            Quaternion nq = Quaternion.LookRotation(-toCan) * Quaternion.Euler(0, 0, 90f);
            var nm = new MeshBuilder();
            FlowMeshes.Nozzle(nm);
            var nozGo = Props.Spawn("HoseNozzle", nm, root, noz + Vector3.up * 0.3f, nq, MatLib.VLitSpec, false);
            Vector3 muzzle = nozGo.transform.TransformPoint(new Vector3(0, 0.35f, 0.9f));

            // hose path: tap coupling → around the can's puddle → nozzle tail
            Vector3 coupling = HoseTap.transform.TransformPoint(new Vector3(0, -0.65f, 0.85f));
            Vector3 tail = nozGo.transform.TransformPoint(new Vector3(0, 0.35f, -1.1f));
            var cps = new List<Vector3>
            {
                Z3GP(coupling + can.rotation * dirL * 0.6f),
                Z3GP(can.TransformPoint(new Vector3(-1.9f, 0, 5.8f))),
                Z3GP(can.TransformPoint(new Vector3(-4.1f, 0, 10.4f))),
                Z3GP(can.TransformPoint(new Vector3(-4.6f, 0, 14.6f))),
                Z3GP(Vector3.Lerp(can.TransformPoint(new Vector3(-4.6f, 0, 14.6f)), tail, 0.55f) + Vector3.Cross(Vector3.up, toCan) * 1.2f),
                Z3GP(tail + toCan * 1.2f),
                Z3GP(tail)
            };
            const float hr = 0.3f;
            var path = Spline(cps, 0.55f, hr - 0.04f, false);
            path.Insert(0, coupling);
            path[path.Count - 1] = tail;
            var hm = new MeshBuilder();
            FlowMeshes.HoseTube(hm, path, hr);
            Props.Spawn("GardenHose", hm, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            // split ~55% along the ground run
            int si = Mathf.Clamp(Mathf.RoundToInt(path.Count * 0.52f), 2, path.Count - 3);
            Vector3 sp = path[si];
            HoseSplit = FlowPatch.Create(Machines, sp, path[si + 1] - path[si - 1], hr);

            // water: jet from the nozzle into the pit, then a short run into the pond
            var jetRoot = new GameObject("HoseJet").transform;
            jetRoot.SetParent(root, false);
            jetRoot.position = muzzle;
            Vector3 jd = (Flat(InletPit - muzzle).normalized + Vector3.up * 0.55f).normalized;
            hoseJet = Fx.Fountain(jetRoot, Vector3.zero, 3.4f, 0f, 5f);
            hoseJet.transform.rotation = Quaternion.FromToRotation(Vector3.up, jd) * Quaternion.Euler(90f, 0, 0);
            var em = hoseJet.emission; em.rateOverTime = 0f;
            var run = Spline(new List<Vector3> { InletPit, Z3GP(PondWorld(-13.6f, -10.2f)), PondWorld(-12.6f, -8.8f) }, 0.8f, 0.05f, true);
            var bed = new MeshBuilder();
            FlowMeshes.StreamBed(bed, run, 1.1f, rng);
            Props.Spawn("HoseRunBed", bed, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
            hoseStream = FlowStream.Create(root, "HoseRun", run, 1.1f, new Color(0.5f, 0.78f, 0.88f, 0.75f), 1.4f);
        }

        // ------------------------------------------------------------------ 2. can channel → spill can → ruler sluice → pond
        void BuildFlowSluice(Transform root, Rng rng)
        {
            // upstream: from the second channel can's downstream mouth to the spilled can
            float b1 = ChannelBear1 + 3.6f / ChannelR * Mathf.Rad2Deg;
            var up = Spline(new List<Vector3> { Z3G(b1, ChannelR), Z3G(b1 + 1.2f, 40f), Z3G(233.5f, 45.6f) }, 1.0f, 0.05f, false);
            var down = Spline(new List<Vector3> { Z3G(233.8f, 54.2f), Z3G(229.5f, 56.5f), Z3G(222f, 57.0f), Z3GP(PondWorld(22.4f, 0.6f)), PondWorld(19.6f, -0.6f) }, 1.0f, 0.05f, true);
            var bed = new MeshBuilder();
            FlowMeshes.StreamBed(bed, up, 1.5f, rng);
            FlowMeshes.StreamBed(bed, down, 1.5f, rng);
            Props.Spawn("ChannelBed", bed, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
            chanStream = FlowStream.Create(root, "ChannelRun", up, 1.5f, new Color(0.5f, 0.76f, 0.85f, 0.75f), 2.2f);
            // sluice about 40% down the lower run
            int gi = Mathf.Clamp(Mathf.RoundToInt(down.Count * 0.42f), 1, down.Count - 2);
            SluicePos = down[gi]; SluicePos.y = Z3H(SluicePos.x, SluicePos.z);
            Vector3 dd = Flat(down[gi + 1] - down[gi - 1]).normalized;
            Quaternion sq = Quaternion.LookRotation(dd);
            const float span = 2.0f;
            Sluice = FlowValve.Create(Machines, SluicePos, sq, FlowPart.Sluice, new Vector3(span + 1.6f, 3.8f, 1.0f), new Vector3(0, 1.9f, 0), 2.4f);
            var fm = new MeshBuilder();
            FlowMeshes.SluiceFrame(fm, span);
            Props.Spawn("SluiceFrame", fm, Sluice.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var gm = new MeshBuilder();
            FlowMeshes.SluiceGate(gm, span);
            Sluice.Gate = Props.Spawn("SluiceGate", gm, Sluice.transform, new Vector3(0, -0.1f, 0), Quaternion.identity, MatLib.VLitSpec, false).transform;
            var wm = new MeshBuilder();
            FlowMeshes.HandWheel(wm, 0.75f, FlowMeshes.ValveRed);
            Sluice.Wheel = Props.Spawn("SluiceWheel", wm, Sluice.transform, new Vector3(0, 3.78f, 0), Quaternion.identity, MatLib.VLitSpec, false).transform;
            Sluice.WheelAxis = Vector3.up; Sluice.Turns = 3f; Sluice.OpenTime = 2.4f; Sluice.GateLift = 1.55f;
            Sluice.Verb = "수문 크랭크 돌리기"; Sluice.NameClosed = "닫힌 자 수문"; Sluice.NameOpen = "열린 자 수문";
            Sluice.Bind();
            // water below the gate only once it opens; above the gate it arrives with the channel
            var below = down.GetRange(gi, down.Count - gi);
            var above = down.GetRange(0, gi + 1);
            var aboveS = FlowStream.Create(root, "SluiceAbove", above, 1.5f, new Color(0.5f, 0.76f, 0.85f, 0.75f), 1.5f);
            aboveS.transform.SetParent(chanStream.transform, true);
            chanAbove = aboveS;
            gateStream = FlowStream.Create(root, "SluiceRun", below, 1.5f, new Color(0.5f, 0.76f, 0.85f, 0.75f), 1.8f);
        }
        FlowStream chanAbove;

        // ------------------------------------------------------------------ 3. floating junk at the filter intake
        void BuildFlowFilter(Transform root, Rng rng)
        {
            var spots = new[] { PondWorld(-2.6f, -10.3f), PondWorld(3.6f, -10.5f), PondWorld(9.6f, -9.5f) };
            string[] names = { "병뚜껑이 낀 낙엽 뭉치", "따개 고리와 빨대 뭉치", "반쯤 가라앉은 차 거름망" };
            for (int i = 0; i < 3; i++)
            {
                var mb = new MeshBuilder();
                FlowMeshes.Debris(mb, i, new Rng(900 + i));
                Vector3 p = spots[i]; p.y = WaterY + 0.03f;
                Debris.Add(FlowMagnetJunk.Create(Machines, p, rng.R(0, 360), FlowPart.Debris, i, true, mb, names[i], "치운 부유물", new Vector3(2.0f, 0.6f, 2.0f), 0.25f));
            }
            FlowBank3 = Z3GP(PondWorld(4f, -13.2f));
            Vector3 pc = PumpIsland, fc = Filter.transform.position;
            PipeEnd = pc + Flat(fc - pc).normalized * 2.6f; PipeEnd.y = WaterY + 0.1f;
            pipeOut = Fx.Make("PipeOutflow", root, PipeEnd);
            var m = pipeOut.main;
            m.loop = true; m.startLifetime = 1.4f; m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f); m.startColor = new Color(0.92f, 0.97f, 1f, 0.75f);
            m.gravityModifier = -0.05f; m.maxParticles = 50; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = pipeOut.emission; em.rateOverTime = 0f;
            var sh = pipeOut.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.4f;
            pipeOut.Play();
        }

        // ------------------------------------------------------------------ 4. pump island: priming funnel, main valve, rain cup
        void BuildFlowPump(Transform root, Rng rng)
        {
            Transform pt = Z3Pump.transform;
            Vector3 fp = pt.TransformPoint(new Vector3(1.45f, 0, 2.35f)); fp.y = Z3H(fp.x, fp.z);
            Funnel = PrimeFunnel.Create(Machines, fp, pt.rotation);
            Vector3 vp = pt.TransformPoint(new Vector3(-1.35f, 0, 2.45f)); vp.y = Z3H(vp.x, vp.z);
            MainValve = FlowValve.Create(Machines, vp, pt.rotation, FlowPart.MainValve, new Vector3(1.4f, 2.6f, 1.6f), new Vector3(0, 1.3f, 0.2f), 1.95f);
            var vb = new MeshBuilder();
            FlowMeshes.MainValveBody(vb);
            Props.Spawn("ValveBody", vb, MainValve.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var wm = new MeshBuilder();
            FlowMeshes.HandWheel(wm, 0.7f, FlowMeshes.ValveRed);
            MainValve.Wheel = Props.Spawn("MainWheel", wm, MainValve.transform, new Vector3(0, 1.95f, 0.8f), Quaternion.Euler(90, 0, 0), MatLib.VLitSpec, false).transform;
            MainValve.WheelAxis = Vector3.up; MainValve.Turns = 2.5f; MainValve.OpenTime = 2.6f;
            MainValve.Verb = "메인 밸브 열기"; MainValve.NameClosed = "펌프 메인 밸브"; MainValve.NameOpen = "열린 펌프 메인 밸브";
            MainValve.Bind();
            // rain cup on the island (infinite water for priming + the pump's water cost)
            Vector3 cp = pt.TransformPoint(new Vector3(2.35f, 0, -2.0f)); cp.y = Z3H(cp.x, cp.z);
            var cm = new MeshBuilder();
            cm.Cylinder(Vector3.zero, 0.62f, 0.66f, 1.0f, 14, Quaternion.identity, Z3Meshes.Tin, null, 0f, 0f, false);
            cm.Cylinder(Vector3.zero, 0.6f, 0.6f, 0.05f, 14, Quaternion.identity, Z3Meshes.TinDark);
            for (int k = 0; k < 4; k++) cm.Cylinder(new Vector3(0, 0.15f + k * 0.22f, 0), 0.67f, 0.67f, 0.05f, 14, Quaternion.identity, Z3Meshes.TinDark, null, 0f, 0f, false);
            cm.Cylinder(new Vector3(0, 0.82f, 0), 0.58f, 0.58f, 0.02f, 14, Quaternion.identity, new Color(0.55f, 0.8f, 0.92f), null, 0.1f);
            cm.Box(new Vector3(0, 0.5f, 0.64f), new Vector3(0.7f, 0.45f, 0.02f), Quaternion.identity, new Color(0.86f, 0.42f, 0.3f));
            IslandCup = ResourceNode.Create(Nodes, cp, Res.Water, 999, cm, MatLib.VLitSpec, 0.9f, false);
            IslandCup.Infinite = true;
        }

        // ------------------------------------------------------------------ banks: dead litter now, life when the water arrives
        void BuildBanks(Transform root)
        {
            Banks[0] = MakeBank(root, "Bank1_Hose", InletPit, InletPit, 7.5f, 101, 7, 2);
            Vector3 tip = Z3GP(PondWorld(20.6f, -0.3f));
            Banks[1] = MakeBank(root, "Bank2_Sluice", tip, tip, 8f, 202, 7, 3);
            Banks[2] = MakeBank(root, "Bank3_Filter", FlowBank3, Z3GP(PondWorld(3f, -12f)), 9f, 303, 8, 3);
            Vector3 south = Z3GP(PondWorld(-2f, 12.6f));
            Banks[3] = MakeBank(root, "Bank4_Pump", PumpIsland, south, 11f, 404, 12, 0);
            // the pump bank also greens both islands
            var rng = new Rng(4141);
            foreach (var (c, rad) in new[] { (PumpIsland, 3.9f), (ReedIsland, 2.6f) })
            {
                var mb = new MeshBuilder();
                for (int k = 0; k < 14; k++)
                {
                    float a = rng.R(0, Mathf.PI * 2f), rr = Mathf.Sqrt(rng.F()) * rad;
                    Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rr; p.y = Z3H(p.x, p.z);
                    if (p.y < WaterY + 0.05f) continue;
                    if (c == PumpIsland && rr < 2.2f) continue;
                    Vector3 l = p - c;
                    float f = rng.F();
                    if (f < 0.4f) FlowMeshes.MossCushion(mb, l, rng.R(0.4f, 0.8f), rng);
                    else if (f < 0.75f) Props.Flower(mb, l, rng.R(0.6f, 1.1f), rng.Chance(0.5f) ? Pal.FlowerPink : Pal.FlowerWhite, rng);
                    else Props.Clover(mb, l, rng.R(0.5f, 0.8f), rng);
                }
                Banks[3].AddGroup("IslandBloom", mb, c);
            }
            for (int k = 0; k < 10; k++)
                Banks[3].AddFirefly(PondWorld(rng.R(-16f, 16f), rng.R(-8f, 8f), WaterY + rng.R(1.0f, 2.2f)));
        }

        /// <summary>Scatter a bank around `center`: moss cushions, reeds, flowers, clover on land; lily pads on the water;
        /// fireflies and fish. Groups are split in rings so the revival reads as a wave from `origin`.</summary>
        BankBloom MakeBank(Transform root, string name, Vector3 origin, Vector3 center, float radius, int seed, int flies, int fishN)
        {
            var rng = new Rng(seed);
            var b = BankBloom.Create(root, name, origin);
            b.Center = center; b.Radius = radius;
            const int bands = 4;
            var land = new MeshBuilder[bands]; var water = new MeshBuilder[bands];
            var landC = new Vector3[bands]; var waterC = new Vector3[bands];
            var landN = new int[bands]; var waterN = new int[bands];
            var deadL = new MeshBuilder(); var deadW = new MeshBuilder();
            var pts = new List<(Vector3 p, bool wet)>();
            for (int i = 0; i < 90; i++)
            {
                Vector2 o = rng.InCircle(radius);
                Vector3 p = center + new Vector3(o.x, 0, o.y);
                if (!InZ3Sector(p.x, p.z, -1.5f)) continue;
                if (Vector3.Distance(Flat(p), Flat(PumpIsland)) < 2.4f) continue;
                if (Vector3.Distance(Flat(p), Flat(BoatDockSpot)) < 3.5f) continue;
                if (Sluice != null && Vector3.Distance(Flat(p), Flat(SluicePos)) < 2.2f) continue;
                if (Vector3.Distance(Flat(p), Flat(InletPit)) < 1.6f) continue;
                float h = Z3H(p.x, p.z);
                bool wet = h < WaterY - 0.05f && IsWater(p.x, p.z);
                if (wet && PondE(p.x, p.z) < 0.45f) continue;
                p.y = wet ? WaterY + 0.03f : h;
                pts.Add((p, wet));
            }
            for (int k = 0; k < bands; k++) { land[k] = new MeshBuilder(); water[k] = new MeshBuilder(); }
            foreach (var (p, wet) in pts)
            {
                float d = Vector3.Distance(Flat(p), Flat(origin));
                int band = Mathf.Clamp((int)(d / (radius * 1.6f) * bands), 0, bands - 1);
                if (wet) { waterC[band] += p; waterN[band]++; }
                else { landC[band] += p; landN[band]++; }
            }
            for (int k = 0; k < bands; k++)
            {
                if (landN[k] > 0) landC[k] /= landN[k];
                if (waterN[k] > 0) waterC[k] /= waterN[k];
            }
            foreach (var (p, wet) in pts)
            {
                float d = Vector3.Distance(Flat(p), Flat(origin));
                int band = Mathf.Clamp((int)(d / (radius * 1.6f) * bands), 0, bands - 1);
                if (wet)
                {
                    Vector3 l = p - waterC[band];
                    bool shoreReed = PondE(p.x, p.z) > 0.86f && rng.Chance(0.5f);
                    if (shoreReed) Z3Meshes.Reed(water[band], new Vector3(l.x, Z3H(p.x, p.z) - waterC[band].y, l.z), rng.R(1.6f, 2.8f), rng);
                    else Z3Meshes.LilyPad(water[band], l, rng.R(0.5f, 1.05f), rng.R(0, 360), rng.Chance(0.35f), rng);
                    if (rng.Chance(0.35f)) FlowMeshes.ScumPatch(deadW, p + Vector3.up * 0.005f - center, rng.R(0.6f, 1.2f), rng);
                }
                else
                {
                    Vector3 l = p - landC[band];
                    float f = rng.F();
                    bool shore = PondE(p.x, p.z) < 1.12f;
                    if (shore && f < 0.45f) Z3Meshes.Reed(land[band], l, rng.R(1.5f, 2.9f), rng);
                    else if (f < 0.55f) FlowMeshes.MossCushion(land[band], l, rng.R(0.45f, 1.0f), rng);
                    else if (f < 0.72f) Props.Flower(land[band], l, rng.R(0.6f, 1.15f), rng.Chance(0.5f) ? Pal.FlowerYellow : (rng.Chance(0.5f) ? Pal.FlowerLilac : Pal.FlowerWhite), rng);
                    else if (f < 0.86f) Props.Clover(land[band], l, rng.R(0.45f, 0.8f), rng);
                    else Props.Tuft(land[band], l, rng.R(0.6f, 1.2f), 6, rng, Pal.Grass2, Pal.Grass3);
                    if (rng.Chance(0.4f))
                        Props.Leaf(deadL, p - center + Vector3.up * 0.03f, Quaternion.Euler(-4, rng.R(0, 360), 0), rng.R(0.8f, 1.5f), 0.6f, 0.05f, 4,
                            (u, sd) => sd == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
                }
            }
            for (int k = 0; k < bands; k++)
            {
                if (landN[k] > 0) b.AddGroup("Land" + k, land[k], landC[k]);
                if (waterN[k] > 0) b.AddGroup("Water" + k, water[k], waterC[k]);
            }
            b.AddDead("DryLitter", deadL, center);
            b.AddDead("Scum", deadW, center);
            for (int k = 0; k < flies; k++)
            {
                Vector2 o = rng.InCircle(radius * 0.8f);
                Vector3 p = center + new Vector3(o.x, 0, o.y);
                p.y = Mathf.Max(Z3H(p.x, p.z), WaterY) + rng.R(0.9f, 1.9f);
                b.AddFirefly(p);
            }
            Color[] fc = { new Color(0.95f, 0.55f, 0.25f), new Color(0.95f, 0.85f, 0.7f), new Color(0.9f, 0.4f, 0.3f) };
            for (int k = 0; k < fishN; k++)
            {
                // a quiet pocket of water near the bank
                Vector3 best = center; float bestE = 9f;
                for (int tries = 0; tries < 20; tries++)
                {
                    Vector2 o = rng.InCircle(radius);
                    Vector3 p = center + new Vector3(o.x, 0, o.y);
                    float e = PondE(p.x, p.z);
                    if (e < 0.75f && e > 0.35f && Mathf.Abs(e - 0.6f) < Mathf.Abs(bestE - 0.6f)) { best = p; bestE = e; }
                }
                if (bestE < 9f) b.AddFish(best, rng.R(1.2f, 2.0f), fc[k % fc.Length], rng.R(0.35f, 0.6f) * (rng.Chance(0.5f) ? 1f : -1f));
            }
            // clean water spreading over the bank's wet side
            Vector3 toPond = Flat(PondC - center);
            Vector3 cc = center;
            for (int k = 0; k < 12 && !IsWater(cc.x, cc.z); k++) cc += toPond.normalized * 1.0f;
            b.AddClearPatch(cc, radius * (name.Contains("Pump") ? 1.25f : 0.95f), seed);
            return b;
        }

        // ------------------------------------------------------------------ state changes (called by the game)
        public void FlowSetClarity(float c)
        {
            flowClarity = Mathf.Max(flowClarity, c);
            clarityTarget = Mathf.Max(clarityTarget, flowClarity);
        }

        public void FlowHoseOpen(bool instant)
        {
            var em = hoseJet.emission; em.rateOverTime = 34f;
            hoseStream.Open(instant);
            Banks[0].Revive(instant);
            FlowSetClarity(0.15f);
        }

        public void FlowChannelsFilled(bool instant)
        {
            chanStream.Open(instant);
            if (chanAbove != null) chanAbove.Open(instant);
        }

        public void FlowSluiceOpen(bool instant)
        {
            FlowChannelsFilled(true);
            gateStream.Open(instant);
            Banks[1].Revive(instant);
            FlowSetClarity(0.32f);
        }

        public void FlowFilterRunning(bool instant)
        {
            var em = pipeOut.emission; em.rateOverTime = 12f;
            Banks[2].Revive(instant);
            FlowSetClarity(0.55f);
        }

        public void FlowPondPurified(bool instant)
        {
            Banks[3].Revive(instant);
            ActivatePond(instant);
        }

        /// <summary>Capture-only: how many bank parts are visible (for the audit).</summary>
        public string BankInfo()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Banks.Length; i++)
                sb.Append($"bank{i + 1} {(Banks[i].Revived ? "revived" : "dry")} {Banks[i].ActiveParts}/{Banks[i].PartCount}  ");
            sb.Append($"clarity {PondClarity:F2}");
            return sb.ToString();
        }
    }
}
