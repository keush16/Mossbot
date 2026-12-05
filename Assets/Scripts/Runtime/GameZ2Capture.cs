using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>-mossz1z2 DIR: Zone 1 stretch + Zone 2 play check (screens + audit.txt). Capture mode only.</summary>
    public partial class Game
    {
        System.Text.StringBuilder zlog;

        void ZLog(string s)
        {
            zlog.AppendLine(s);
            Debug.Log("[MossBot] " + s);
        }

        Vector3 FloorAt(Vector3 p)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 6f, p.z), Vector3.down, 14f, 1 << 10, QueryTriggerInteraction.Ignore);
            float best = -99f;
            foreach (var h in hits) if (h.point.y > best) best = h.point.y;
            return best > -90f ? new Vector3(p.x, best, p.z) : p;
        }

        IEnumerator PlayCamAt(Vector3 robotPos, float yaw, float pitch, float dist, float wait)
        {
            Robot.Teleport(robotPos + Vector3.up * 0.35f, yaw);
            Cam.enabled = true; posed = false;
            Cam.Yaw = yaw; Cam.Pitch = pitch; Cam.Distance = dist;
            Cam.Snap();
            float t = 0f;
            while (t < wait) { Cam.Yaw = yaw; t += Time.deltaTime; yield return null; }
        }

        /// <summary>Use the real multitool on a target for up to `seconds` (robot placed `standOff` m in front of it).</summary>
        IEnumerator BeamAt(Target t, int mode, float seconds, float standOff, System.Func<bool> until)
        {
            Vector3 tp = t.AimPoint;
            Vector3 dir = Robot.transform.position - tp; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
            Vector3 from = FloorAt(tp + dir.normalized * standOff);
            float yaw = Quaternion.LookRotation(new Vector3(tp.x - from.x, 0, tp.z - from.z)).eulerAngles.y;
            Robot.Teleport(from + Vector3.up * 0.35f, yaw);
            Tool.SetMode(mode);
            Cam.enabled = true; posed = false;
            Cam.Yaw = yaw; Cam.Pitch = 12f; Cam.Distance = 4.5f; Cam.Snap();
            DebugFire = true;
            float e = 0f;
            while (e < seconds && !(until != null && until())) { Cam.Yaw = yaw; e += Time.deltaTime; yield return null; }
            DebugFire = false;
            Tool.StopAll();
        }

        static string RegionOf(Vector3 p)
        {
            if (p.y > 5f) return World.InZ2(p, 2f) ? "Z2" : "upper";
            float dB = Vector3.Distance(p, World.CanyonPos), dC = Vector3.Distance(p, World.ShelterPos), dD = Vector3.Distance(p, World.FountainPos);
            float dA = p.magnitude;
            float m = Mathf.Min(Mathf.Min(dA, dB), Mathf.Min(dC, dD));
            if (m > 16f) return "Z1-ring";
            return m == dA ? "A" : m == dB ? "B" : m == dC ? "C" : "D";
        }

        string NodeCensus()
        {
            var sb = new System.Text.StringBuilder();
            var cnt = new SortedDictionary<string, int[]>();   // nodes, amount
            foreach (var t in Target.All)
            {
                if (!(t is ResourceNode n) || n.Infinite) continue;
                string k = RegionOf(n.transform.position) + " " + n.Type;
                if (!cnt.TryGetValue(k, out var v)) cnt[k] = v = new int[2];
                v[0]++; v[1] += n.Amount;
            }
            foreach (var kv in cnt) sb.AppendLine($"  {kv.Key,-16} nodes {kv.Value[0],3}  units {kv.Value[1],3}");
            int potsDone = 0; foreach (var p in World.Pots) if (p.Done) potsDone++;
            sb.Append($"  pots {World.Pots.Count} (done {potsDone})");
            return sb.ToString();
        }

        /// <summary>Flood fill on the upper level (ramp top platform + warehouse) like ReachAudit.</summary>
        string Z2Audit()
        {
            var sb = new System.Text.StringBuilder();
            const float cell = 1f, minX = 22f, minZ = -100f;
            int nx = 64, nz = 86;
            var hgt = new float[nx * nz];
            var ok = new bool[nx * nz];
            int mask = ~((1 << 8) | (1 << 9));
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                float x = minX + (ix + 0.5f) * cell, z = minZ + (iz + 0.5f) * cell;
                int i = iz * nx + ix;
                var hits = Physics.RaycastAll(new Vector3(x, 40f, z), Vector3.down, 60f, mask, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => b.distance.CompareTo(a.distance));
                foreach (var h in hits)
                {
                    if (h.point.y < World.RampH - 1.5f) continue;
                    if (Vector3.Angle(h.normal, Vector3.up) > Tuning.RobotSlopeLimit) continue;
                    Vector3 p = h.point;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.48f, p + Vector3.up * 1.0f, 0.36f, mask, QueryTriggerInteraction.Ignore)) continue;
                    hgt[i] = p.y; ok[i] = true;
                    break;
                }
            }
            var reach = new bool[nx * nz];
            Vector3 s0 = World.RampWorld(World.RampLen + 3f, 0f);
            int sx = Mathf.FloorToInt((s0.x - minX) / cell), sz = Mathf.FloorToInt((s0.z - minZ) / cell);
            int si = sz * nx + sx;
            if (!ok[si]) sb.AppendLine("WARN z2 start cell not walkable");
            var q = new Queue<int>();
            reach[si] = true; q.Enqueue(si);
            int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
            int count = 0, leaks = 0, inZ2 = 0; float minB = 999, maxB = -999, minR = 999, maxR = 0;
            while (q.Count > 0)
            {
                int i = q.Dequeue(); count++;
                int ix = i % nx, iz = i / nx;
                float x = minX + (ix + 0.5f) * cell, z = minZ + (iz + 0.5f) * cell;
                Vector3 p = new Vector3(x, hgt[i], z);
                var rl = World.RampLocal(x, z);
                bool plat = rl.x > World.RampLen - 1f && rl.x < World.PlatEnd + 1.5f && Mathf.Abs(rl.y) < World.RampHalfW + 1.5f;
                if (World.InZ2(p, 0f))
                {
                    inZ2++;
                    float b = World.Bearing(x, z), r = World.TreeDist(x, z);
                    minB = Mathf.Min(minB, b); maxB = Mathf.Max(maxB, b); minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r);
                }
                else if (!plat && !World.InZ2(p, 1.5f) && leaks++ < 8) sb.AppendLine($"Z2 LEAK cell ({x:F1},{hgt[i]:F1},{z:F1}) rampU={rl.x:F1} v={rl.y:F1}");
                for (int k = 0; k < 4; k++)
                {
                    int jx = ix + dx[k], jz = iz + dz[k];
                    if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                    int j = jz * nx + jx;
                    if (reach[j] || !ok[j] || Mathf.Abs(hgt[j] - hgt[i]) > 0.45f) continue;
                    Vector3 pa = new Vector3(x, hgt[i], z), pb = new Vector3(minX + (jx + 0.5f) * cell, hgt[j], minZ + (jz + 0.5f) * cell);
                    if (Physics.Linecast(pa + Vector3.up * 0.7f, pb + Vector3.up * 0.7f, mask, QueryTriggerInteraction.Ignore) ||
                        Physics.Linecast(pb + Vector3.up * 0.7f, pa + Vector3.up * 0.7f, mask, QueryTriggerInteraction.Ignore)) continue;
                    reach[j] = true; q.Enqueue(j);
                }
            }
            sb.AppendLine($"Z2 reachable cells {count} (in warehouse {inZ2})  bearing {minB:F1}..{maxB:F1}  r {minR:F1}..{maxR:F1}  leaks {leaks}");
            int bad = 0, total = 0;
            foreach (var t in Target.All)
            {
                if (t == null || t.transform.position.y < 5f) continue;
                total++;
                Vector3 p = t.transform.position;
                float rad = t.InteractRadius + 0.6f;
                if (t is ResourceNode) rad = Tuning.MagnetRange - 0.5f;
                bool found = false;
                int cx = Mathf.FloorToInt((p.x - minX) / cell), cz = Mathf.FloorToInt((p.z - minZ) / cell);
                int R = Mathf.CeilToInt(rad / cell) + 1;
                for (int jz = cz - R; jz <= cz + R && !found; jz++)
                for (int jx = cx - R; jx <= cx + R && !found; jx++)
                {
                    if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                    if (!reach[jz * nx + jx]) continue;
                    float x = minX + (jx + 0.5f) * cell, z = minZ + (jz + 0.5f) * cell;
                    var col = t.GetComponent<Collider>();
                    Vector3 cp = col != null && col.enabled && !col.isTrigger ? col.ClosestPoint(new Vector3(x, p.y + 0.5f, z)) : p;
                    if (Vector2.Distance(new Vector2(cp.x, cp.z), new Vector2(x, z)) <= rad) found = true;
                }
                if (!found) { bad++; sb.AppendLine($"Z2 UNREACHABLE {t.GetType().Name} '{t.Label}' at ({p.x:F1},{p.y:F1},{p.z:F1}) b={World.Bearing(p.x, p.z):F1} r={World.TreeDist(p.x, p.z):F1}"); }
            }
            sb.Append($"Z2 targets reachable {total - bad}/{total}");
            return sb.ToString();
        }

        GameObject MakeMarkers()
        {
            var mb = new MeshBuilder();
            foreach (var t in Target.All)
            {
                if (t == null) continue;
                Vector3 p = t.transform.position;
                if (t is ResourceNode n && !n.Infinite)
                {
                    Color c = n.Type == Res.Scrap ? new Color(1f, 0.55f, 0.1f) : n.Type == Res.Glass ? new Color(0.3f, 0.85f, 1f) : n.Type == Res.Seed ? new Color(0.5f, 1f, 0.3f) : new Color(1f, 0.35f, 0.15f);
                    float rad = 0.5f + 0.18f * n.Amount;
                    mb.Cylinder(p + Vector3.up * 1.5f, rad, rad, 1.2f, 8, Quaternion.identity, c, null, 1f);
                }
                else if (t is DryPot)
                    mb.Cylinder(p + Vector3.up * 3f, 1.6f, 1.6f, 1.2f, 4, Quaternion.identity, new Color(1f, 0.3f, 0.75f), null, 1f);
            }
            return Props.Spawn("CaptureMarkers", mb, null, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
        }

        IEnumerator Z1Z2CaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            zlog = new System.Text.StringBuilder();
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(false);
            yield return new WaitForSeconds(2.5f);
            string robotName = Robot.transform.childCount > 0 ? Robot.transform.GetChild(0).name : "?";
            ZLog("robot root children: " + Robot.transform.childCount + " first='" + robotName + "'");
            ZLog("census at start:\n" + NodeCensus());
            ZLog("Z1 audit:\n" + ReachAudit());
            ZLog(Z2Audit());
            ZLog("objective at start: " + LastObjective);

            // 1) top-down with markers (roofs hidden)
            float fov = Camera.fieldOfView;
            bool fog = RenderSettings.fog;
            var hide = new List<GameObject>();
            foreach (Transform t in World.Props_) if (t.name == "Roof") hide.Add(t.gameObject);
            var z2root = GameObject.Find("Zone2");
            if (z2root != null) foreach (Transform t in z2root.GetComponentsInChildren<Transform>()) if (t.name.Contains("Roof") || t.name.Contains("Truss")) hide.Add(t.gameObject);
            foreach (var h in hide) h.SetActive(false);
            var markers = MakeMarkers();
            RenderSettings.fog = false;
            Camera.fieldOfView = 55f;
            yield return HoldPose(World.TreeC + new Vector3(8f, 185f, -14.5f), World.TreeC + new Vector3(8f, 0, -14f), 0.8f);
            yield return Shot(dir, "01_topdown_nodes");
            Destroy(markers);
            yield return HoldPose(World.TreeC + new Vector3(8f, 185f, -14.5f), World.TreeC + new Vector3(8f, 0, -14f), 0.4f);
            yield return Shot(dir, "02_topdown_plain");
            foreach (var h in hide) h.SetActive(true);
            RenderSettings.fog = fog;
            Camera.fieldOfView = fov;

            // 2) robot-eye at B, C, D (and the ring pots)
            Hud.SetHudVisible(true);
            var eyes = new (string, Vector3, Vector3)[]
            {
                ("03_eye_B_canyon", World.CanyonPos + new Vector3(10f, 0, -7f), World.CanyonPos + new Vector3(-6f, 0, 6f)),
                ("04_eye_C_shelter", World.ShelterPos + new Vector3(-9f, 0, 6f), World.ShelterPos + new Vector3(3f, 0, -3f)),
                ("05_eye_D_fountain", World.FountainPos + new Vector3(6f, 0, 8f), World.FountainPos + new Vector3(-6f, 0, -8f)),
                ("06_eye_ringpot_W", World.Polar(-30f, 34f) , World.Polar(-37f, 64f)),
            };
            foreach (var (name, at, look) in eyes)
            {
                Vector3 p = World.GroundPoint(at.x, at.z);
                float yaw = Quaternion.LookRotation(new Vector3(look.x - p.x, 0, look.z - p.z)).eulerAngles.y;
                yield return PlayCamAt(p, yaw, 10f, 7.5f, 0.9f);
                yield return Shot(dir, name);
            }

            // 3) is the old exit still an ending? walk the Z1 objective chain quickly
            DebugGive(Res.Scrap, 30); DebugGive(Res.Glass, 12); DebugGive(Res.Seed, 6);
            DebugRepairPrinter();
            Progress.SprinklerPlaced = true;
            DebugRestoreFountain();
            yield return new WaitForSeconds(0.3f);
            ZLog("objective after fountain: " + LastObjective);
            Progress.CartBuilt = true; Progress.Crafted.Add("cart");
            SpawnCart(World.PrinterFront + Printer.I.transform.right * 1.5f);
            yield return null;
            ZLog("objective with cart: " + LastObjective + "  unlockedZone=" + Progress.UnlockedZone);
            ZLog("processor recipe unlocked before Z2: " + RecipeUnlocked(RecipeBook.Get("processor")));

            // 4) cart up the ramp and through the warehouse door
            Cart.SnapTo(World.RampWorld(-9f, 0f, 0.6f), World.RampYaw);
            yield return null;
            ToggleRide(Cart);
            Hud.SetHudVisible(true);
            Cam.enabled = true; posed = false;
            Cam.Yaw = World.RampYaw; Cam.Pitch = 12f; Cam.Distance = 7f; Cam.Snap();
            DebugMove = new Vector2(0f, 1f);
            float ct = 0f; bool shot = false;
            while (ct < 16f)
            {
                Cam.Yaw = World.RampYaw;
                ct += Time.deltaTime;
                Vector3 cpos = Cart.transform.position;
                float u = World.RampLocal(cpos.x, cpos.z).x;
                if (!shot && u > World.RampLen - 2f) { shot = true; DebugMove = Vector2.zero; yield return Shot(dir, "07_ramp_into_z2"); DebugMove = new Vector2(0f, 1f); }
                if (u > World.PlatEnd + 3f || World.InZ2(cpos, -2f)) break;
                yield return null;
            }
            DebugMove = Vector2.zero;
            Vector3 cp = Cart.transform.position;
            ZLog($"cart: t={ct:F1}s at ({cp.x:F1},{cp.y:F1},{cp.z:F1}) rampU={World.RampLocal(cp.x, cp.z).x:F1} enteredZ2={Progress.EnteredZone2} endScreen={Hud.EndOpen} mode={Mode}");
            ZLog("objective in Z2: " + LastObjective);
            ZLog("processor recipe unlocked in Z2: " + RecipeUnlocked(RecipeBook.Get("processor")) + "  boat: " + RecipeUnlocked(RecipeBook.Get("boat")));
            // drive on a bit inside (turning clockwise along the main aisle)
            float dt2 = 0f;
            while (dt2 < 2.5f)
            {
                Vector3 c = Cart.transform.position;
                Vector3 tgt = World.Z2(84f, 57f);
                Cam.Yaw = Quaternion.LookRotation(new Vector3(tgt.x - c.x, 0, tgt.z - c.z)).eulerAngles.y;
                DebugMove = new Vector2(0f, 1f);
                dt2 += Time.deltaTime;
                yield return null;
            }
            DebugMove = Vector2.zero;
            yield return new WaitForSeconds(0.5f);
            yield return Shot(dir, "08_z2_dark_cart");
            cp = Cart.transform.position;
            ZLog($"cart inside: ({cp.x:F1},{cp.y:F1},{cp.z:F1}) inZ2={World.InZ2(cp)}");
            ToggleRide(Cart);
            yield return null;

            // 5) dark warehouse from the robot's eye
            Vector3 a1 = FloorAt(World.Z2(88f, 57f));
            Vector3 l1 = World.Z2(104f, 57f);
            yield return PlayCamAt(a1, Quaternion.LookRotation(new Vector3(l1.x - a1.x, 0, l1.z - a1.z)).eulerAngles.y, 8f, 7f, 1.2f);
            yield return Shot(dir, "09_z2_dark_aisle");
            Hud.SetHudVisible(false);
            yield return HoldPose(World.Z2(76f, 62f, 9f), World.Z2(104f, 55f, 1f), 1.0f);
            yield return Shot(dir, "10_z2_dark_wide");
            Hud.SetHudVisible(true);

            // 6) copper by magnet (real tool)
            ResourceNode cu = null; float bd = 1e9f;
            foreach (var t in Target.All)
                if (t is ResourceNode n && n.Type == Res.Copper && n.Amount > 0)
                {
                    float d = Vector3.Distance(n.transform.position, a1);
                    if (d < bd) { bd = d; cu = n; }
                }
            int cu0 = Available(Res.Copper);
            if (cu != null)
            {
                Vector3 np = cu.transform.position;
                ZLog($"nearest copper node at ({np.x:F1},{np.y:F1},{np.z:F1}) amount {cu.Amount}");
                yield return BeamAt(cu, 1, 6f, 2.8f, null);
                yield return new WaitForSeconds(1.2f);
                yield return Shot(dir, "11_z2_copper_magnet");
            }
            ZLog($"copper by magnet: {cu0} -> {Available(Res.Copper)}");

            // 7) processor: unlocked, crafted at the printer, placement valid in Z2 and at base
            DebugGive(Res.Copper, 10); DebugGive(Res.Scrap, 20); DebugGive(Res.Glass, 10);
            Vector3 zp = FloorAt(World.Z2(80f, 57f));
            ZLog("placement valid in Z2 aisle: " + Placement.SpotOk(zp, Vector3.up, zp + Vector3.right * 3f) +
                 "  on ramp platform: " + Placement.SpotOk(FloorAt(World.RampWorld(World.RampLen + 5f, 2f, 10f)), Vector3.up, Vector3.zero) +
                 "  at base: " + Placement.SpotOk(World.GroundPoint(4f, -6f), Vector3.up, Vector3.zero) +
                 "  inside a shelf (should be False): " + Placement.SpotOk(World.Z2(80f, 47f, 0f), Vector3.up, Vector3.zero));
            Vector3 pf = World.PrinterFront;
            Robot.Teleport(World.GroundPoint(pf.x, pf.z) + Vector3.up * 0.35f, 0f);
            yield return null;
            TryCraft(RecipeBook.Get("processor"));
            float wt = 0f;
            while (placement == null && wt < 8f) { wt += Time.deltaTime; yield return null; }
            ZLog("processor print -> placement started: " + (placement != null));
            if (placement != null)
            {
                var cb = placement;
                placement = null;
                Destroy(cb.gameObject);
                PlaceMachine("processor", zp);
                Progress.Crafted.Add("processor");
            }
            yield return null;
            ZLog("processor placed: " + Progress.ProcessorPlaced + "  objective: " + LastObjective);
            yield return PlayCamAt(FloorAt(World.Z2(84f, 56f)), 0f, 10f, 6f, 0.1f);
            Vector3 rp = Robot.transform.position;
            Cam.Yaw = Quaternion.LookRotation(new Vector3(zp.x - rp.x, 0, zp.z - rp.z)).eulerAngles.y;
            Robot.Yaw = Cam.Yaw;
            Cam.Snap();
            yield return new WaitForSeconds(0.6f);
            ZLog("near processor: " + NearProcessor + "  near printer: " + NearPrinter);
            OpenCraftPanel(true);
            yield return new WaitForSeconds(0.3f);
            yield return Shot(dir, "12_processor_panel");
            Hud.OpenPanel(false);

            // 8) parts at the processor (4 plates, 2 motors)
            int crafted = 0;
            foreach (var id in new[] { "alloy", "alloy", "alloy", "alloy", "motor", "motor" })
            {
                TryCraft(RecipeBook.Get(id));
                float w = 0f;
                while (Processor.I.Busy && w < 8f) { w += Time.deltaTime; yield return null; }
                crafted++;
                if (crafted == 1) { }
            }
            ZLog($"parts: plates {Available(Res.AlloyPlate)} motors {Available(Res.PrecisionMotor)}  objective: {LastObjective}");

            // 9) skylight with the real repair beam
            Progress.FuseMid = Progress.FuseBack = true;   // sections are covered by -mossdiscuss
            World.LightSection(1, true); World.LightSection(2, true);
            float pr0 = World.Skylight.Progress;
            yield return BeamAt(World.Skylight, 3, 7f, 3.2f, () => World.Skylight.Done);
            ZLog($"skylight beam: progress {pr0:F2} -> {World.Skylight.Progress:F2} done={World.Skylight.Done} repairedFlag={Progress.SkylightRepaired}");
            if (!World.Skylight.Done)
            {
                ZLog("WARN real beam did not finish the skylight; forcing via OnBeam for the shots");
                float f = 0f;
                while (!World.Skylight.Done && f < 6f) { World.Skylight.OnBeam(3, Time.deltaTime); f += Time.deltaTime; yield return null; }
            }
            yield return new WaitForSeconds(6f);
            ZLog("objective after skylight: " + LastObjective + "  endScreen=" + Hud.EndOpen);
            yield return PlayCamAt(a1, Quaternion.LookRotation(new Vector3(l1.x - a1.x, 0, l1.z - a1.z)).eulerAngles.y, 8f, 7f, 1.0f);
            yield return Shot(dir, "13_z2_lit_aisle");
            Hud.SetHudVisible(false);
            yield return HoldPose(World.Z2(76f, 62f, 9f), World.Z2(104f, 55f, 1f), 1.0f);
            yield return Shot(dir, "14_z2_lit_wide");
            yield return HoldPose(World.Z2(118f, 62f, 6f), World.Z2(100f, 50f, 8f), 0.6f);
            yield return Shot(dir, "15_z2_skylight_close");
            yield return HoldPose(World.Z2(112f, 60f, 4f), World.Z2(127f, 58f, 3f), 0.6f);
            yield return Shot(dir, "16_z3_door_locked");
            Hud.SetHudVisible(true);

            // 10) blockers on the upper level + coming back down + cart recall
            var tests = new (string, Vector3, float)[]
            {
                ("z3_door", FloorAt(World.Z2(122f, 57f)), 0f),
                ("outer_wall", FloorAt(World.Z2(90f, 72f)), 1f),
                ("inner_wall", FloorAt(World.Z2(84f, 42.5f)), -1f),
                ("back_down_ramp", FloorAt(World.RampWorld(World.RampLen + 2f, 0f, 10f)), 9f),
            };
            foreach (var (name, p, kind) in tests)
            {
                float yaw;
                if (kind == 9f) yaw = World.RampYaw + 180f;
                else if (kind == 0f) yaw = World.Bearing(p.x, p.z) + 90f;   // clockwise
                else { Vector3 o = (p - World.TreeC); o.y = 0; if (kind < 0) o = -o; yaw = Quaternion.LookRotation(o).eulerAngles.y; }
                Robot.Teleport(p + Vector3.up * 0.35f, yaw);
                Cam.enabled = true; posed = false; Cam.Yaw = yaw; Cam.Snap();
                DebugMove = new Vector2(0f, 1f);
                float t = 0f;
                while (t < 7f) { Cam.Yaw = yaw; t += Time.deltaTime; yield return null; }
                DebugMove = Vector2.zero;
                Vector3 e = Robot.transform.position;
                ZLog($"walk {name}: end ({e.x:F1},{e.y:F1},{e.z:F1}) b={World.Bearing(e.x, e.z):F1} r={World.TreeDist(e.x, e.z):F1} inZ2={World.InZ2(e)} inZ1={World.InZ1(e.x, e.z, 0.6f)}");
                if (name == "z3_door") yield return Shot(dir, "17_blocked_z3_door");
            }
            // the cart is still upstairs: recall it from the ramp sign
            Vector3 c0 = Cart.transform.position;
            Robot.Teleport(World.GroundPoint(World.RampWorld(-4f, 0f).x, World.RampWorld(-4f, 0f).z) + Vector3.up * 0.35f, World.RampYaw);
            yield return new WaitForSeconds(0.3f);
            RampSign sign = null;
            foreach (var t in Target.All) if (t is RampSign s) sign = s;
            if (sign != null)
            {
                ZLog("ramp sign prompt: '" + sign.InteractPrompt + "'");
                sign.Interact();
            }
            yield return new WaitForSeconds(0.3f);
            Vector3 c1 = Cart.transform.position;
            ZLog($"cart recall: ({c0.x:F1},{c0.y:F1},{c0.z:F1}) -> ({c1.x:F1},{c1.y:F1},{c1.z:F1})");
            ZLog("refills spawned during run: " + RefillCount);
            ZLog("census at end:\n" + NodeCensus());

            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] z1z2 capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
