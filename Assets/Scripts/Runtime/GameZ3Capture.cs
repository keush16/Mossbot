using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mossz3 DIR: walks the Zone 3 chain (door locks → skylight → boat → door opens → slipway → station → boat on water →
    /// winch dredging → channels → filter → biocell/bat2 → exact-cost pump → clear pond / updraft / Z4 still locked),
    /// with gameplay-camera shots and audit.txt.
    /// </summary>
    public partial class Game
    {
        IEnumerator WaitT(float s) { float t = 0f; while (t < s) { t += Time.deltaTime; yield return null; } }

        IEnumerator DriveFor(float seconds, Vector2 input)
        {
            DebugMove = input;
            float t = 0f;
            while (t < seconds) { if (Riding) Cam.Yaw = Ridden.transform.eulerAngles.y; t += Time.deltaTime; yield return null; }
            DebugMove = Vector2.zero;
            yield return WaitT(0.6f);
        }

        IEnumerator WalkFor(float seconds, float yaw)
        {
            Robot.Yaw = yaw;
            Cam.Yaw = yaw; Cam.Snap();
            DebugMove = new Vector2(0f, 1f);
            float t = 0f;
            while (t < seconds) { Cam.Yaw = yaw; t += Time.deltaTime; yield return null; }
            DebugMove = Vector2.zero;
            yield return WaitT(0.3f);
        }

        void CraftDirect(string id)
        {
            var r = RecipeBook.Get(id);
            var miss = Missing(r.Costs);
            if (miss.Count > 0) { ZLog("craft " + id + " MISSING " + Crafting.MissingText(miss)); return; }
            if (!RecipeUnlocked(r) || !Progress.Has(r.NeedsFlag)) ZLog("craft " + id + " WARN recipe not unlocked/flag (" + r.NeedsFlag + ")");
            Pay(r.Costs);
            FinishCraft(r);
            ZLog("crafted " + id + " (cost " + r.CostText() + ")");
        }

        string Snapshot(params Res[] rs)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var r in rs) sb.Append(ResInfo.Short(r)).Append('=').Append(Available(r)).Append(' ');
            return sb.ToString();
        }

        /// <summary>Flood fill over the Zone 3 ground from the slipway foot (robot rules: step ≤0.6 m, slope ≤28°, no deep water).</summary>
        string Z3ReachAudit()
        {
            var sb = new System.Text.StringBuilder();
            const float cell = 1f;
            float minX = -95f, maxX = 72f, minZ = -135f, maxZ = -30f;
            int nx = Mathf.CeilToInt((maxX - minX) / cell), nz = Mathf.CeilToInt((maxZ - minZ) / cell);
            var hgt = new float[nx * nz];
            var kind = new byte[nx * nz];
            var hitName = new string[nx * nz];    // 0 none, 1 walkable land, 2 water (boat), 3 blocked/steep
            int mask = ~((1 << 8) | (1 << 9) | (1 << 2));
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                float x = minX + (ix + 0.5f) * cell, z = minZ + (iz + 0.5f) * cell;
                int i = iz * nx + ix;
                if (!World.InZ3Sector(x, z)) continue;
                var hits = Physics.RaycastAll(new Vector3(x, 14f, z), Vector3.down, 26f, mask, QueryTriggerInteraction.Ignore);
                if (hits.Length == 0) continue;
                RaycastHit h = hits[0];
                foreach (var hh in hits) if (hh.point.y < h.point.y) h = hh;
                hgt[i] = h.point.y;
                hitName[i] = h.collider.name;
                Vector3 hp = h.point;
                if (World.IsDeepWater(x, z) && h.point.y < World.WaterY) kind[i] = 2;
                else if (h.collider.gameObject.layer == 10 && h.normal.y > Mathf.Cos(Tuning.RobotSlopeLimit * Mathf.Deg2Rad) &&
                         !Physics.CheckCapsule(hp + Vector3.up * 0.48f, hp + Vector3.up * 1.0f, 0.36f, mask, QueryTriggerInteraction.Ignore)) kind[i] = 1;
                else kind[i] = 3;
            }
            int Idx(Vector3 p) { int ix = Mathf.FloorToInt((p.x - minX) / cell), iz = Mathf.FloorToInt((p.z - minZ) / cell); return ix < 0 || iz < 0 || ix >= nx || iz >= nz ? -1 : iz * nx + ix; }
            bool[] Fill(Vector3 start, byte k)
            {
                var seen = new bool[nx * nz];
                var q = new Queue<int>();
                int s = Idx(start);
                if (s < 0) return seen;
                // nearest matching cell to the start
                float bd = 1e9f; int bi = -1;
                for (int dz = -3; dz <= 3; dz++) for (int dx = -3; dx <= 3; dx++)
                {
                    int j = s + dz * nx + dx;
                    if (j >= 0 && j < kind.Length && kind[j] == k && dx * dx + dz * dz < bd) { bd = dx * dx + dz * dz; bi = j; }
                }
                if (bi < 0) return seen;
                seen[bi] = true; q.Enqueue(bi);
                while (q.Count > 0)
                {
                    int c = q.Dequeue();
                    int cx = c % nx, cz = c / nx;
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int x2 = cx + dx, z2 = cz + dz;
                        if (x2 < 0 || z2 < 0 || x2 >= nx || z2 >= nz) continue;
                        int n = z2 * nx + x2;
                        if (seen[n] || kind[n] != k) continue;
                        if (k == 1 && Mathf.Abs(hgt[n] - hgt[c]) > 0.6f) continue;
                        seen[n] = true; q.Enqueue(n);
                    }
                }
                return seen;
            }
            var land = Fill(World.Z3SlipFoot, 1);
            var water = Fill(World.PondWorld(0f, 9f), 2);
            int landTotal = 0, landReached = 0, waterTotal = 0, waterReached = 0;
            for (int i = 0; i < kind.Length; i++)
            {
                if (kind[i] == 1) { landTotal++; if (land[i]) landReached++; }
                if (kind[i] == 2) { waterTotal++; if (water[i]) waterReached++; }
            }
            sb.AppendLine($"  Z3 land cells {landTotal}, reached on foot from slipway {landReached} ({100f * landReached / Mathf.Max(1, landTotal):F1}%)");
            sb.AppendLine($"  Z3 water cells {waterTotal}, one connected pond {waterReached} ({100f * waterReached / Mathf.Max(1, waterTotal):F1}%)");
            bool NearReached(Vector3 p, bool[] r, float rad)
            {
                int ci = Idx(p); if (ci < 0) return false;
                int rr = Mathf.CeilToInt(rad / cell);
                for (int dz = -rr; dz <= rr; dz++) for (int dx = -rr; dx <= rr; dx++)
                {
                    int j = ci + dz * nx + dx;
                    if (j >= 0 && j < r.Length && r[j]) return true;
                }
                return false;
            }
            int nodes = 0, nodesOk = 0;
            foreach (var t in Target.All)
            {
                if (!(t is ResourceNode n) || n.Infinite || !World.InZ3(n.transform.position, 1f)) continue;
                bool island = (n.transform.position - World.ReedIsland).magnitude < 4.5f;
                bool ok = island ? NearReached(n.transform.position, water, 4.5f) : NearReached(n.transform.position, land, 2.5f);
                nodes++; if (ok) nodesOk++;
                else
                {
                    int ci = Idx(n.transform.position);
                    string cellInfo = ci < 0 ? "?" : $"cell kind={kind[ci]} h={hgt[ci]:F2} hit={hitName[ci]}";
                    sb.AppendLine($"  UNREACHED node {n.Type} at b={World.Bearing(n.transform.position.x, n.transform.position.z):F1} r={World.TreeDist(n.transform.position.x, n.transform.position.z):F1} y={n.transform.position.y:F2} {cellInfo}");
                }
            }
            sb.AppendLine($"  Z3 land/island nodes reachable {nodesOk}/{nodes}");
            void Check(string name, Vector3 p, bool[] r, float rad) => sb.AppendLine($"  {name}: {(NearReached(p, r, rad) ? "reachable" : "NOT reachable")}");
            Check("station (foot)", World.Station.transform.position, land, 3f);
            Check("filter (foot)", World.Filter.transform.position, land, 3f);
            Check("clog A (foot)", World.Clogs[0].transform.position, land, 3f);
            Check("clog B (foot)", World.Clogs[1].transform.position, land, 3f);
            Check("seam A (foot)", World.Seams[0].transform.position, land, 3.2f);
            Check("seam B (foot)", World.Seams[1].transform.position, land, 3.2f);
            Check("dock (foot)", World.BoatDockSpot, land, 3f);
            Check("dock (water)", World.BoatDockSpot, water, 6f);
            Check("pump island (boat)", World.PumpIsland, water, 7f);
            Check("giant can inside (foot)", World.GiantCanPos, land, 1.5f);
            Check("z3 puddle (foot)", World.Z3Puddle.transform.position, land, 2f);
            int depOk = 0;
            foreach (var d in World.Deposits) if (NearReached(d.transform.position, water, 2f)) depOk++;
            sb.Append($"  pond deposits on boat water {depOk}/{World.Deposits.Count}");
            return sb.ToString();
        }

        IEnumerator Z3CaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            zlog = new System.Text.StringBuilder();
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(true);
            yield return WaitT(2.5f);
            ZLog("census at start:\n" + NodeCensus());
            ZLog("Z3 reach audit:\n" + Z3ReachAudit());

            // 0) fast-forward Zone 1 + Zone 2 (not under test here; covered by -mossz1z2 / -mossdiscuss)
            DebugRepairPrinter();
            Progress.SprinklerPlaced = Progress.PotCared = Progress.MirrorFound = Progress.ReflectorFixed = true;
            Progress.Bloomed = Mathf.Max(1, Progress.Bloomed);
            Progress.FountainRestored = true;
            SpawnCart(World.PrinterFront + Printer.I.transform.right * 1.5f);
            Progress.EnteredZone2 = true;
            Progress.FuseMid = Progress.FuseBack = true;
            World.LightSection(1, true); World.LightSection(2, true);
            PlaceMachine("processor", World.Z2(84f, 60f));
            Progress.ProcessorPlaced = true;
            Progress.Crafted.Add("processor");
            yield return WaitT(0.5f);

            // 1) door before the skylight: locked, solid
            var boatR = RecipeBook.Get("boat");
            ZLog($"before skylight: boat open={RecipeUnlocked(boatR)} flag={Progress.Has(boatR.NeedsFlag)} doorMayOpen={Progress.Z3DoorMayOpen}");
            Vector3 doorStand = FloorAt(World.Z2(122.5f, 57f));
            yield return PlayCamAt(doorStand, World.Bearing(doorStand.x, doorStand.z) + 90f, 10f, 6f, 0.6f);
            yield return Shot(dir, "01_z3_door_locked");
            yield return WalkFor(4f, World.Bearing(doorStand.x, doorStand.z) + 90f);
            Vector3 we = Robot.transform.position;
            ZLog($"walk into door before skylight: end b={World.Bearing(we.x, we.z):F2} y={we.y:F2} doorOpen={World.Z3DoorIsOpen} (wall b128) {(World.Bearing(we.x, we.z) < 128.2f && !World.Z3DoorIsOpen ? "BLOCKED ok" : "LEAK")}");
            ZLog("sign: " + World.Z3SignText(Progress));

            // 2) skylight → still locked without a boat
            DebugGive(Res.AlloyPlate, 4); DebugGive(Res.PrecisionMotor, 2); DebugGive(Res.Glass, 6);
            World.Skylight.ForceRepairedForCapture();
            OnSkylightRepaired();
            yield return WaitT(3f);
            ZLog($"after skylight: step={Progress.Current(0, 0, false, 0, false, 0, 0)} objective='{LastObjective}' boat flag={Progress.Has(boatR.NeedsFlag)} doorMayOpen={Progress.Z3DoorMayOpen}");
            yield return PlayCamAt(doorStand, World.Bearing(doorStand.x, doorStand.z) + 90f, 10f, 6f, 0.3f);
            yield return WalkFor(4f, World.Bearing(doorStand.x, doorStand.z) + 90f);
            we = Robot.transform.position;
            ZLog($"walk into door after skylight, no boat: end b={World.Bearing(we.x, we.z):F2} doorOpen={World.Z3DoorIsOpen} {(World.Bearing(we.x, we.z) < 128.2f && !World.Z3DoorIsOpen ? "BLOCKED ok" : "LEAK")}");
            ZLog("sign: " + World.Z3SignText(Progress));

            // 3) print the boat (skylight salvage + Z2 leftovers pay for it in play; here: given)
            int salvage = 0;
            foreach (var t in Target.All) if (t is ResourceNode n && World.InZ2(n.transform.position) && n.Amount > 0) salvage += n.Amount;
            ZLog("Z2 nodes after skylight (incl. salvage) units: " + salvage);
            DebugGive(Res.AlloyPlate, 4); DebugGive(Res.PrecisionMotor, 2); DebugGive(Res.Glass, 4);
            CraftDirect("boat");
            yield return WaitT(1f);
            ZLog($"boat spawned={Boat != null} cart intact={Cart != null} step={LastObjective}");
            yield return LookAt(Boat.transform.position + Printer.I.transform.forward * 4.5f + Printer.I.transform.right * 2.5f, Boat.transform.position, 18f, 6.5f, 0.8f);
            yield return Shot(dir, "02_leaf_boat_printed");
            // ride it on land, then get off (cart must not break)
            Robot.Teleport(Boat.transform.position + Boat.transform.right * 2f + Vector3.up * 0.3f, 0f);
            yield return WaitT(0.2f);
            ToggleRide(Boat);
            Vector3 b0 = Boat.transform.position;
            yield return DriveFor(2.5f, new Vector2(0.2f, 1f));
            ZLog($"boat on land moved {Vector3.Distance(b0, Boat.transform.position):F1} m  afloat={Boat.Afloat} riding={Riding}");
            ToggleRide(Boat);
            yield return WaitT(0.3f);
            ZLog($"dismounted on land: riding={Riding} cart occupied={Cart.Occupied} cart ok={Cart.CC.enabled}");

            // 4) door opens when the player comes near with skylight + boat
            yield return PlayCamAt(doorStand, World.Bearing(doorStand.x, doorStand.z) + 90f, 8f, 7f, 3.5f);
            ZLog($"door near with boat: open={World.Z3DoorIsOpen} progressFlag={Progress.Z3DoorOpen}");
            yield return Shot(dir, "03_z3_door_open");
            ZLog("sign: " + World.Z3SignText(Progress));

            // 5) walk down the slipway into Zone 3
            Vector3 top = World.Z3SlipTop;
            yield return PlayCamAt(FloorAt(top - (World.Z3SlipFoot - top).normalized * 2f + Vector3.up * 2f), Quaternion.LookRotation(World.Z3SlipFoot - top).eulerAngles.y, 14f, 6f, 0.4f);
            yield return Shot(dir, "04_slipway_view");
            float slipYaw = Quaternion.LookRotation(new Vector3(World.Z3SlipFoot.x - top.x, 0, World.Z3SlipFoot.z - top.z)).eulerAngles.y;
            float maxW = 0f, enterT = -1f, baseDist = Cam.Distance;
            for (int k = 0; k < 14; k++)
            {
                yield return WalkFor(0.5f, slipYaw);
                maxW = Mathf.Max(maxW, Cam.WidenWeight);
                if (enterT < 0f && Progress.EnteredZone3) enterT = Time.time;
            }
            Vector3 rp = Robot.transform.position;
            ZLog($"after slipway walk: pos b={World.Bearing(rp.x, rp.z):F1} r={World.TreeDist(rp.x, rp.z):F1} y={rp.y:F2} inZ3={World.InZ3(rp)} entered={Progress.EnteredZone3} unlockedZone={Progress.UnlockedZone}");
            if (!Progress.EnteredZone3) { ZLog("WARN slipway walk did not reach Zone 3; teleport"); Robot.Teleport(World.Z3SlipFoot + Vector3.up * 0.4f, 0f); yield return WaitT(0.5f); }
            float tw = 0f;
            while (Cam.Widening && tw < 12f) { maxW = Mathf.Max(maxW, Cam.WidenWeight); tw += Time.deltaTime; yield return null; }
            ZLog($"camera widen on entry: peak weight={maxW:F2} entered at t={enterT:F1} widen finished={!Cam.Widening} after {tw:F1}s more; weight now={Cam.WidenWeight:F2} dist={Cam.Distance:F1} (before {baseDist:F1})");
            yield return WaitT(6f);
            ZLog($"camera after 6 s: widening={Cam.Widening} weight={Cam.WidenWeight:F2} dist={Cam.Distance:F1} (returns to player's distance)");
            foreach (var id in new[] { "winch", "biocell", "bat2", "drone", "incubator" })
            {
                var r = RecipeBook.Get(id);
                ZLog($"recipe {id}: unlocked={RecipeUnlocked(r)} flagOk={Progress.Has(r.NeedsFlag)} ({r.LockText})");
            }
            ZLog("objective in Z3: " + LastObjective);

            // 6) overview shots
            yield return LookAt(World.Polar(150f, 66f), World.PondC, 18f, 8f, 1.0f);
            yield return Shot(dir, "05_pond_murky_overview");
            yield return LookAt(World.Polar(150f, 47f), World.GiantCanPos + Vector3.up * 3f, 8f, 7f, 0.8f);
            yield return Shot(dir, "06_giant_glass_can");
            yield return LookAt(World.GiantCanPos + (World.GiantCanPos - World.TreeC).normalized * 2.8f, World.GiantCanPos, 6f, 3.5f, 0.6f);
            ZLog($"inside giant can: y={Robot.transform.position.y:F2}");
            yield return Shot(dir, "07_inside_glass_can");

            // 7) station (optional kiosk → charge point)
            int cps = ChargePoint.All.Count;
            DebugGive(Res.Scrap, 3); DebugGive(Res.Glass, 2);
            yield return UseTool(World.Station, 3, 5f, 2.6f, () => World.Station.Done, "z3 station repair");
            ZLog($"charge points {cps} -> {ChargePoint.All.Count} stationFlag={Progress.StationFixed}");

            // 8) pump refuses before the water path is ready
            DebugGive(Res.AlloyPlate, 5); DebugGive(Res.PrecisionMotor, 3); DebugGive(Res.BioCell, 1); DebugGive(Res.Water, 8);
            var pumpBefore = Snapshot(Res.AlloyPlate, Res.PrecisionMotor, Res.Water, Res.BioCell);
            World.Z3Pump.OnBeam(3, 1f); World.Z3Pump.OnBeamEnd();
            ZLog($"pump beam before channels/filter: done={World.Z3Pump.Done} progress={World.Z3Pump.Progress:F2} items unchanged={pumpBefore == Snapshot(Res.AlloyPlate, Res.PrecisionMotor, Res.Water, Res.BioCell)} badge='{World.Z3Pump.Badge}'");
            // take the test items back out so the later exact-cost check starts clean
            Storage.Take(Res.AlloyPlate, 5); Storage.Take(Res.PrecisionMotor, 3); Storage.Take(Res.BioCell, 1); Tank.TryUse(8f);

            // 9) boat to the dock, onto the water; refuse to step off on water
            Robot.Teleport(World.BoatDockSpot + Vector3.up * 0.4f + Quaternion.Euler(0, World.BoatDockYaw, 0) * Vector3.left * 3f, World.BoatDockYaw);
            yield return WaitT(0.3f);
            RecallBoat();
            yield return WaitT(0.5f);
            ToggleRide(Boat);
            Cam.Yaw = World.BoatDockYaw;
            yield return DriveFor(1.1f, new Vector2(0f, 1f));
            Vector3 bp = Boat.transform.position;
            ZLog($"boat 1.1 s off the dock: afloat={Boat.Afloat} y={bp.y:F2} e={World.PondE(bp.x, bp.z):F2} moved={Vector3.Distance(bp, World.BoatDockSpot):F1} m");
            if (!Boat.Afloat)
            {
                Vector3 wp = World.PondWorld(-9f, -8f);
                Boat.SnapTo(new Vector3(wp.x, World.BoatFloatY, wp.z), World.BoatDockYaw);
                yield return WaitT(0.8f);
                bp = Boat.transform.position;
            }
            yield return DriveFor(1.0f, new Vector2(0.4f, 1f));
            bp = Boat.transform.position;
            ZLog($"boat after leaving dock: afloat={Boat.Afloat} y={bp.y:F2} (water {World.WaterY}) e={World.PondE(bp.x, bp.z):F2}");
            yield return Shot(dir, "08_boat_on_pond");
            // open water, far from both islands and the shore: stepping off must be refused
            Vector3 ow = World.PondWorld(-9f, -8f);
            Boat.SnapTo(new Vector3(ow.x, World.BoatFloatY, ow.z), World.BoatDockYaw);
            yield return WaitT(0.6f);
            ToggleRide(Boat);
            ZLog($"dismount on open water refused: stillRiding={Riding} (afloat={Boat.Afloat} e={World.PondE(ow.x, ow.z):F2})");
            if (!Boat.Occupied) { Boat.SnapTo(new Vector3(bp.x, World.BoatFloatY, bp.z), Boat.transform.eulerAngles.y); ToggleRide(Boat); }

            // 10) winch
            ZLog("deposit prompt without winch: " + (World.Deposits[0].InteractPrompt ?? "(none: not in reach)"));
            DebugGive(Res.AlloyPlate, 2); DebugGive(Res.PrecisionMotor, 1);
            CraftDirect("winch");
            ZLog($"winch arm on boat={Boat.HasWinch}");
            int amber0 = Available(Res.Amber), cu0 = Available(Res.Copper);
            int shotN = 0;
            foreach (var d in new List<PondDeposit>(World.Deposits))
            {
                Vector3 dp = d.transform.position;
                Vector3 off = (dp - World.PumpIsland); off.y = 0; off = off.normalized * 2.2f;
                Boat.SnapTo(new Vector3(dp.x + off.x, World.BoatFloatY, dp.z + off.z), Quaternion.LookRotation(-off).eulerAngles.y + 90f);
                if (!Boat.Occupied) ToggleRide(Boat);
                Cam.Yaw = Boat.transform.eulerAngles.y - 60f;
                yield return WaitT(0.6f);
                int guard = 0;
                while (!d.Empty && guard++ < 6)
                {
                    var tgt = NearestReachableDeposit();
                    if (tgt != d) { ZLog($"WARN deposit {d.name} not selected (got {(tgt == null ? "none" : tgt.name)}) afloat={Boat.Afloat}"); break; }
                    InteractTarget = d;
                    Dredge(d);
                    if (shotN == 0) { yield return WaitT(0.9f); yield return Shot(dir, "09_winch_dredge"); shotN++; }
                    while (Dredging) yield return null;
                    yield return WaitT(0.8f);
                }
                ZLog($"deposit {d.name}: empty={d.Empty}");
            }
            yield return WaitT(1f);
            ZLog($"winch yields: amber {amber0}->{Available(Res.Amber)} copper {cu0}->{Available(Res.Copper)} screenFound={Progress.ScreenFound} boatCargo={Boat.Cargo.TotalItems}");

            // 11) pump island: step off on dry land
            Vector3 toDock = (World.BoatDockSpot - World.PumpIsland); toDock.y = 0; toDock.Normalize();
            Vector3 nearIsle = World.PumpIsland + toDock * 7.6f;
            Boat.SnapTo(new Vector3(nearIsle.x, World.BoatFloatY, nearIsle.z), Quaternion.LookRotation(Vector3.Cross(Vector3.up, toDock)).eulerAngles.y);
            if (!Boat.Occupied) ToggleRide(Boat);
            yield return WaitT(0.6f);
            ZLog($"at island edge: riding={Riding} afloat={Boat.Afloat}");
            ToggleRide(Boat);
            yield return WaitT(0.3f);
            Vector3 ip = Robot.transform.position;
            ZLog($"step off at pump island: riding={Riding} robot y={ip.y:F2} dryLand={!World.IsWater(ip.x, ip.z)}");
            if (Riding) { ToggleRide(Boat, true); Robot.Teleport(World.PumpIsland + toDock * 3f + Vector3.up * 1f, 0f); }

            // 12) channels: clog (magnet) → seam (repair), twice
            DebugGive(Res.Scrap, 2); DebugGive(Res.Glass, 2);
            World.Seams[0].OnBeam(3, 0.5f); World.Seams[0].OnBeamEnd();
            ZLog($"seam A before clog: done={World.Seams[0].Done} (refused ok if false)");
            for (int i = 0; i < 2; i++)
            {
                var clog = World.Clogs[i];
                int scrapB = Available(Res.Scrap);
                float mb = World.ChannelMouthBear(i);
                Robot.Teleport(World.Z3GroundPoint(World.Polar(mb - 2.6f, World.ChannelR)) + Vector3.up * 0.4f, 0f);
                yield return WaitT(0.2f);
                yield return UseTool(clog, 1, 6f, 1.4f, () => clog.Done, "clog " + i);
                yield return WaitT(1.2f);
                ZLog($"clog {i}: scrap {scrapB}->{Available(Res.Scrap)}");
                if (i == 0) yield return Shot(dir, "10_channel_clog_cleared");
                var seam = World.Seams[i];
                Robot.Teleport(World.Z3GroundPoint(World.Polar(i == 0 ? World.ChannelBear0 : World.ChannelBear1, 40f)) + Vector3.up * 0.4f, 0f);
                yield return WaitT(0.2f);
                yield return UseTool(seam, 3, 5f, 2.4f, () => seam.Done, "seam " + i);
            }
            ZLog($"channels fixed {Progress.ChannelsFixed}/2");
            yield return LookAt(World.Polar(220f, 46f), World.Polar(220f, 34.5f, 1.5f), 12f, 7f, 0.6f);
            yield return Shot(dir, "11_watering_can_channel");

            // 13) filter (needs the screen from the pond floor)
            DebugGive(Res.Scrap, 2); DebugGive(Res.Glass, 1);
            Robot.Teleport(World.Z3GroundPoint(World.Polar(199f, 33f)) + Vector3.up * 0.4f, 0f);
            yield return WaitT(0.2f);
            yield return UseTool(World.Filter, 3, 5f, 2.6f, () => World.Filter.Done, "filter");
            ZLog($"pump prepared={Progress.PumpPrepared}");

            // 14) processor: biocell (glass 2 + amber 2) and bat2
            DebugGive(Res.Glass, 4);
            int cap0 = Mathf.RoundToInt(Battery.Capacity);
            CraftDirect("biocell");
            ZLog("after biocell: " + Snapshot(Res.BioCell, Res.Amber));
            if (Available(Res.Amber) >= 2) { CraftDirect("biocell"); DebugGive(Res.PrecisionMotor, 1); CraftDirect("bat2"); }
            else ZLog("WARN not enough amber for a 2nd biocell (bat2 skipped)");
            ZLog($"battery capacity {cap0} -> {Battery.Capacity:F0}");

            // 15) pump with the exact cost
            int plates = Available(Res.AlloyPlate), motors = Available(Res.PrecisionMotor);
            if (plates < 5) DebugGive(Res.AlloyPlate, 5 - plates);
            if (motors < 3) DebugGive(Res.PrecisionMotor, 3 - motors);
            if (Available(Res.BioCell) < 1) DebugGive(Res.BioCell, 1);
            if (Tank.Whole < 8) DebugGive(Res.Water, 8 - Tank.Whole);
            ZLog("pump cost: " + RecipeBook.PondPump[0] + " " + RecipeBook.PondPump[1] + " " + RecipeBook.PondPump[2] + " " + RecipeBook.PondPump[3]);
            int[] before = { Available(Res.AlloyPlate), Available(Res.PrecisionMotor), Available(Res.Water), Available(Res.BioCell) };
            ZLog("objective before pump: " + LastObjective);
            yield return UseTool(World.Z3Pump, 3, 8f, 3.2f, () => World.Z3Pump.Done, "pond pump");
            int[] after = { Available(Res.AlloyPlate), Available(Res.PrecisionMotor), Available(Res.Water), Available(Res.BioCell) };
            ZLog($"pump paid: plates {before[0] - after[0]} motors {before[1] - after[1]} water {before[2] - after[2]} biocell {before[3] - after[3]}  (expect 5/3/8/1)");
            float pw = 0f, pt = 0f;
            while (pt < 5f) { pw = Mathf.Max(pw, Cam.WidenWeight); pt += Time.deltaTime; yield return null; }
            ZLog($"pond life: {World.PondLifeInfo}; camera widen peak={pw:F2}");
            float pt2 = 0f;
            while (Cam.Widening && pt2 < 12f) { pt2 += Time.deltaTime; yield return null; }
            ZLog($"camera after pump widen: finished={!Cam.Widening} after {pt2:F1}s more, weight={Cam.WidenWeight:F2}");
            ZLog($"after pump: clarity={World.PondClarity:F2} updraft={World.UpdraftOn} pumpFlag={Progress.PumpRestored} objective='{LastObjective}'");
            yield return LookAt(World.Polar(170f, 64f), World.PumpIsland + Vector3.up * 3f, 14f, 8f, 1.0f);
            yield return Shot(dir, "12_pond_clear_pump_running");
            yield return LookAt(World.Polar(228f, 44f), World.VentPos + Vector3.up * 6f, -4f, 7f, 0.8f);
            yield return Shot(dir, "13_updraft");

            // 16) updraft gives no lift (drone/Z4 not in this build), Z4 stays locked
            Robot.Teleport(World.VentPos + Vector3.up * 0.6f, 0f);
            yield return WaitT(2f);
            ZLog($"on the vent: robot y={Robot.transform.position.y:F2} vent y={World.VentPos.y:F2} (no lift ok if < vent+1.5)");
            var drone = RecipeBook.Get("drone");
            ZLog($"drone unlocked={RecipeUnlocked(drone)} z4 flag={Progress.Has(RecipeBook.Zone4)} unlockedZone={Progress.UnlockedZone}");

            // 17) boundaries: rubble wall (Z4 side) and the pots at b129 (no way back toward Zone 1)
            Vector3 rw = World.Polar(246f, 55f); rw = World.Z3GroundPoint(rw);
            Robot.Teleport(rw + Vector3.up * 0.4f, 0f);
            yield return WalkFor(4f, World.Bearing(rw.x, rw.z) + 90f);
            we = Robot.transform.position;
            ZLog($"walk into rubble wall: end b={World.Bearing360Public(we.x, we.z):F2} (wall b250.6) {(World.Bearing360Public(we.x, we.z) < 250f ? "BLOCKED ok" : "LEAK")}");
            yield return LookAt(World.Polar(240f, 62f), World.Polar(250f, 55f, 4f), 6f, 7f, 0.5f);
            yield return Shot(dir, "14_rubble_wall_z4_side");
            foreach (float r in new[] { 31f, 82f })
            {
                Vector3 bw = World.Z3GroundPoint(World.Polar(133f, r));
                Robot.Teleport(bw + Vector3.up * 0.4f, 0f);
                yield return WalkFor(3f, World.Bearing(bw.x, bw.z) - 90f);
                we = Robot.transform.position;
                ZLog($"walk west at r{r}: end b={World.Bearing360Public(we.x, we.z):F2} {(World.Bearing360Public(we.x, we.z) > 128.6f ? "BLOCKED ok" : "LEAK")}");
            }
            // robot walking into deep water is put back on the shore
            Vector3 shore = World.Z3GroundPoint(World.PondWorld(0f, 15f));
            Robot.Teleport(shore + Vector3.up * 0.4f, 0f);
            yield return WaitT(0.5f);
            yield return WalkFor(4f, Quaternion.LookRotation(-World.PondRad).eulerAngles.y);
            we = Robot.transform.position;
            ZLog($"walk into pond: end e={World.PondE(we.x, we.z):F2} deep={World.IsDeepWater(we.x, we.z)} y={we.y:F2}");

            yield return LookAt(World.Polar(150f, 70f), World.PondC, 12f, 6f, 1.0f);
            yield return Shot(dir, "15_hud_z3_done");
            ZLog("refills spawned during run: " + RefillCount);
            ZLog("census at end:\n" + NodeCensus());
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] z3 capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
