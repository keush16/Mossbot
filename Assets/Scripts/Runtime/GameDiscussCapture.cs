using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>-mossdiscuss DIR: staged pots, garden facilities, tree growth, Zone 2 sections (gameplay-camera shots + audit.txt).</summary>
    public partial class Game
    {
        string PotLine(DryPot p) => $"{(p.Big ? "big" : "small")}/{p.Care} stage {p.Stage} water {p.WaterFrac:F2} done {p.Done} smallBloom {p.SmallBloom} size {p.BloomSize:F2}";

        IEnumerator LookAt(Vector3 standXZ, Vector3 look, float pitch, float dist, float wait)
        {
            Vector3 p = standXZ.y > 5f ? FloorAt(standXZ) : World.GroundPoint(standXZ.x, standXZ.z);
            float yaw = Quaternion.LookRotation(new Vector3(look.x - p.x, 0, look.z - p.z)).eulerAngles.y;
            Robot.Yaw = yaw;
            yield return PlayCamAt(p, yaw, pitch, dist, wait);
        }

        /// <summary>Real tool first; if aim assist picked something else, finish with direct beam ticks and say so.</summary>
        IEnumerator UseTool(Target t, int mode, float seconds, float standOff, System.Func<bool> until, string what)
        {
            Battery.Fill(999f);
            yield return BeamAt(t, mode, seconds, standOff, until);
            if (until != null && !until())
            {
                ZLog("WARN real tool did not finish " + what + "; direct beam");
                float f = 0f;
                while (!until() && f < seconds) { t.OnBeam(mode, Time.deltaTime); f += Time.deltaTime; yield return null; }
                t.OnBeamEnd();
            }
            ZLog(what + ": " + (until == null || until() ? "ok" : "FAILED"));
        }

        int ActiveAlcoveNodes()
        {
            int n = 0;
            foreach (var t in Target.All)
                if (t is ResourceNode r && World.InZ2(r.transform.position) && Vector3.Distance(r.transform.position, World.AlcoveCenter) < 4.6f) n++;
            return n;
        }

        IEnumerator DiscussCaptureRoutine(string dir)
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
            yield return new WaitForSeconds(2.5f);
            ZLog("census at start:\n" + NodeCensus());
            ZLog("Z1 audit:\n" + ReachAudit());
            ZLog(Z2Audit());
            ZLog("objective at start: " + LastObjective + "  tree stage " + World.Tree.Stage + " pts " + TreePoints().ToString("F2"));
            foreach (var p in World.Pots) ZLog("pot " + PotLine(p));

            // 1) tree before + HUD at start
            Vector3 treeStand = World.Polar(12f, 31f), treeLook = World.TreeC + Vector3.up * 30f;
            yield return LookAt(treeStand, treeLook, -12f, 6f, 1.0f);
            yield return Shot(dir, "01_tree_before");
            yield return LookAt(new Vector3(2f, 0, 4f), new Vector3(8f, 0, -6f), 14f, 6f, 0.6f);
            yield return Shot(dir, "02_hud_start");

            // 2) Z1 chain quickly up to the sprinkler
            DebugGive(Res.Scrap, 30); DebugGive(Res.Glass, 14); DebugGive(Res.Water, 8);
            DebugRepairPrinter();
            Progress.SprinklerPlaced = true;
            yield return null;
            ZLog("objective after sprinkler: " + LastObjective);

            // 3) a small pot, staged: water (2) → care (3/E) → it waits (sprout, never dies) → reflector → wake (E)
            var small = new List<DryPot>(); var big = new List<DryPot>();
            foreach (var p in World.Pots) (p.Big ? big : small).Add(p);
            var sp = small[0];
            yield return UseTool(sp, 2, 5f, 2.4f, () => sp.Stage >= 1, "small pot water");
            ZLog("after water: " + PotLine(sp) + "  objective: " + LastObjective);
            yield return LookAt(sp.transform.position + (Robot.transform.position - sp.transform.position).normalized * 3.6f, sp.transform.position, 16f, 5f, 0.5f);
            yield return Shot(dir, "03_pot_stage1_watered");
            yield return UseTool(sp, 3, 5f, 2.4f, () => sp.Stage >= 2, "small pot care (" + sp.Care + ")");
            yield return new WaitForSeconds(0.6f);
            ZLog("after care: " + PotLine(sp) + "  prompt '" + sp.InteractPrompt + "'  objective: " + LastObjective);
            yield return LookAt(sp.transform.position + (Robot.transform.position - sp.transform.position).normalized * 3.6f, sp.transform.position, 16f, 5f, 0.5f);
            yield return Shot(dir, "04_pot_stage2_sprout");
            sp.Interact();   // reflector broken: must refuse, pot stays a sprout
            yield return new WaitForSeconds(20f);
            ZLog("20 s later without reflector: " + PotLine(sp));
            // a Shade pot: E slides the leaf off
            var shade = small.Find(p => p.Care == PotCare.Shade);
            if (shade != null)
            {
                yield return UseTool(shade, 2, 5f, 2.4f, () => shade.Stage >= 1, "shade pot water");
                shade.Interact();
                yield return new WaitForSeconds(1.4f);
                ZLog("shade pot after [E]: " + PotLine(shade));
            }

            // 4) canyon find: the mirror shard
            Vector3 mp = World.Mirror.transform.position;
            yield return LookAt(mp + new Vector3(4.5f, 0, -4.5f), mp, 18f, 5.5f, 0.8f);
            yield return Shot(dir, "05_canyon_mirror_find");
            yield return UseTool(World.Mirror, 1, 4f, 2.4f, () => Progress.MirrorFound, "mirror shard by magnet");
            ZLog("objective after mirror: " + LastObjective);

            // 5) ring facility: reflector
            var rf = World.Reflector;
            yield return UseTool(rf, 3, 6f, 3f, () => rf.Done, "reflector repair");
            yield return new WaitForSeconds(3f);
            Vector3 rfs = rf.transform.position + (sp.transform.position - rf.transform.position).normalized * -5f;
            yield return LookAt(rfs, rf.transform.position + Vector3.up * 2f, 4f, 6.5f, 0.6f);
            yield return Shot(dir, "06_ring_reflector");
            ZLog("objective after reflector: " + LastObjective);
            Robot.Teleport(World.GroundPoint(sp.transform.position.x + 2.5f, sp.transform.position.z) + Vector3.up * 0.35f, 0f);
            yield return null;
            sp.Interact();
            if (shade != null && shade.Stage == 2) shade.Interact();
            yield return new WaitForSeconds(2.0f);
            ZLog("woken: " + PotLine(sp) + "  bloomed " + Progress.Bloomed + " small " + Progress.BloomedSmall + "  objective: " + LastObjective);

            // 6) big pot: partial water → care → compost → wake = smaller bloom
            var bp = big[0];
            yield return UseTool(bp, 2, 4f, 3.2f, () => bp.Stage >= 1, "big pot water (min)");
            ZLog("big after water: " + PotLine(bp));
            yield return UseTool(bp, 3, 5f, 3.2f, () => bp.Stage >= 2, "big pot care (" + bp.Care + ")");
            if (bp.Stage < 2 && bp.Care == PotCare.Shade) { bp.Interact(); yield return new WaitForSeconds(1.4f); }
            yield return UseTool(World.Compost, 3, 6f, 3f, () => World.Compost.Done, "compost repair");
            yield return new WaitForSeconds(1.5f);
            bp.Interact();
            yield return new WaitForSeconds(2f);
            ZLog("big woken: " + PotLine(bp));
            var bp2 = big[1];   // left half-cared: blooms late & small at the skylight
            yield return UseTool(bp2, 2, 4f, 3.2f, () => bp2.Stage >= 1, "big pot #2 water (min)");
            ZLog("big #2 left at: " + PotLine(bp2));
            Vector3 bpp = bp.transform.position;
            yield return LookAt(bpp + (World.TreeC - bpp).normalized * -7f, bpp, 14f, 6f, 0.6f);
            yield return Shot(dir, "07_big_pot_small_bloom");
            yield return LookAt(sp.transform.position + new Vector3(-3.5f, 0, 3.5f), sp.transform.position, 16f, 5f, 0.6f);
            yield return Shot(dir, "08_small_pot_full_bloom");

            // 7) pump
            yield return UseTool(World.Pump, 3, 6f, 3f, () => World.Pump.Done, "pump repair");
            Tank.TryUse(Tank.Amount);
            Robot.Teleport(World.Pump.transform.position + World.Pump.transform.forward * 2.5f + Vector3.up * 0.35f, 0f);
            World.Pump.Interact();
            yield return new WaitForSeconds(1.2f);
            ZLog("pump fill: tank " + Tank.Amount.ToString("F1") + "/" + Tank.Capacity);
            yield return LookAt(World.Pump.transform.position + World.Pump.transform.forward * 5f + World.Pump.transform.right * 2f, World.Pump.transform.position + Vector3.up, 8f, 6f, 0.5f);
            yield return Shot(dir, "09_ring_pump");

            // 8) fountain with the real repair beam
            DebugGive(Res.Seed, 4);
            yield return UseTool(World.Valve, 3, 8f, 2.6f, () => World.Valve.Done, "fountain valve");
            yield return new WaitForSeconds(9f);
            ZLog("fountain restored " + Progress.FountainRestored + "  tree stage " + World.Tree.Stage + " pts " + TreePoints().ToString("F2") + "  objective: " + LastObjective);
            yield return LookAt(treeStand, treeLook, -12f, 6f, 1.0f);
            yield return Shot(dir, "10_tree_after_z1");

            // 9) cart up the ramp → camera widen on first entry
            Progress.CartBuilt = true; Progress.Crafted.Add("cart");
            SpawnCart(World.PrinterFront + Printer.I.transform.right * 1.5f);
            yield return null;
            Cart.SnapTo(World.RampWorld(-9f, 0f, 0.6f), World.RampYaw);
            yield return null;
            ToggleRide(Cart);
            Cam.enabled = true; posed = false;
            Cam.Yaw = World.RampYaw; Cam.Pitch = 12f; Cam.Distance = 6f; Cam.Snap();
            DebugMove = new Vector2(0f, 1f);
            float ct = 0f, entryT = -1f, maxD = 0f; bool widenShot = false;
            var samples = new System.Text.StringBuilder();
            while (ct < 30f)
            {
                Battery.Fill(999f);
                ct += Time.deltaTime;
                Vector3 c = Cart.transform.position;
                float u = World.RampLocal(c.x, c.z).x;
                if (u < World.PlatEnd + 2f) Cam.Yaw = World.RampYaw;
                else { Vector3 tgt = World.Z2(84f, 57f); Cam.Yaw = Quaternion.LookRotation(new Vector3(tgt.x - c.x, 0, tgt.z - c.z)).eulerAngles.y; }
                if (entryT < 0f && Progress.EnteredZone2) entryT = ct;
                if (entryT >= 0f)
                {
                    float e = ct - entryT;
                    maxD = Mathf.Max(maxD, Cam.CurrentDistance);
                    if (samples.Length == 0 || e > samples.Length / 8f) samples.Append($"{e:F1}s:{Cam.CurrentDistance:F1} ");
                    if (!widenShot && e > 1.6f) { widenShot = true; DebugMove = Vector2.zero; yield return Shot(dir, "11_camera_widen_z2_entry"); DebugMove = new Vector2(0f, 1f); }
                    if (e > 2.5f) DebugMove = Vector2.zero;
                    if (e > 7f) break;
                }
                yield return null;
            }
            DebugMove = Vector2.zero;
            ZLog($"z2 entry: entered={Progress.EnteredZone2} endScreen={Hud.EndOpen} mode={Mode} camDistance base {Cam.Distance:F1} max {maxD:F1} now {Cam.CurrentDistance:F1} widening={Cam.Widening}");
            ZLog("cam samples: " + samples);
            ToggleRide(Cart);
            yield return null;
            ZLog("objective in Z2: " + LastObjective);

            // 10) dim middle section, crate out of reach, hidden alcove parts inactive
            ZLog($"before lighting: alcove active nodes {ActiveAlcoveNodes()}  craneDown {World.CraneDown}  crate top y {World.CrateTop.y:F1} (floor {World.Z2Floor:F1})");
            Vector3 midStand = World.Z2(91f, 57.5f);
            yield return LookAt(midStand, World.Z2(98f, 58f, 6f), -6f, 6f, 1.2f);
            yield return Shot(dir, "12_z2_mid_dim_crate_hanging");
            yield return UseTool(World.FuseMidBox, 3, 6f, 2.6f, () => World.FuseMidBox.Done, "fuse box (mid)");
            yield return new WaitForSeconds(1.0f);
            yield return LookAt(midStand, World.Z2(98f, 58f, 6f), -6f, 6f, 1.2f);
            yield return Shot(dir, "13_z2_mid_lit");
            Robot.Teleport(FloorAt(World.CraneCtl.transform.position + World.CraneCtl.transform.forward * 1.8f) + Vector3.up * 0.35f, 0f);
            yield return null;
            ZLog("crane prompt: '" + World.CraneCtl.InteractPrompt + "'");
            World.CraneCtl.Interact();
            yield return new WaitForSeconds(5f);
            ZLog($"crane down {World.CraneDown}  crate y {World.CrateTop.y:F1}");
            yield return LookAt(World.Z2(97.5f, 64f), World.Z2(97.5f, 58f), 18f, 6f, 0.8f);
            yield return Shot(dir, "14_crane_crate_open");

            // 11) workbench drawer
            yield return UseTool(World.Workbench, 3, 5f, 2.8f, () => World.Workbench.Done, "workbench repair");
            yield return new WaitForSeconds(1.5f);
            yield return LookAt(World.Z2(80f, 57f), World.Z2(80f, 52f, 2.5f), 14f, 5f, 0.6f);
            yield return Shot(dir, "15_workbench_drawer");

            // 12) back section: dim, then lit → rolling shelf reveals the alcove
            Vector3 outStand = World.Z2(119f, 72f);
            yield return LookAt(outStand, World.Z2(108f, 72f, 1f), 6f, 6f, 1.0f);
            yield return Shot(dir, "16_z2_back_dim_shelf_closed");
            yield return UseTool(World.FuseBackBox, 3, 6f, 2.6f, () => World.FuseBackBox.Done, "fuse box (back)");
            yield return new WaitForSeconds(4f);
            ZLog($"after back fuse: shelfOpen {World.ShelfOpen}  alcove active nodes {ActiveAlcoveNodes()}  objective: {LastObjective}");
            yield return LookAt(outStand, World.Z2(108f, 72f, 1f), 6f, 6f, 1.0f);
            yield return Shot(dir, "17_z2_back_lit_alcove_revealed");
            ZLog("Z2 audit after reveals:\n" + Z2Audit());

            // 13) magnet still takes visible copper
            ResourceNode cu = null; float bd = 1e9f;
            foreach (var t in Target.All)
                if (t is ResourceNode n && n.Type == Res.Copper && n.Amount > 0 && World.InZ2(n.transform.position) && Vector3.Distance(n.transform.position, World.AlcoveCenter) > 6f)
                {
                    float d = Vector3.Distance(n.transform.position, World.Z2(90f, 58f));
                    if (d < bd) { bd = d; cu = n; }
                }
            int cu0 = Available(Res.Copper);
            if (cu != null) yield return BeamAt(cu, 1, 6f, 2.8f, null);
            yield return new WaitForSeconds(1.2f);
            ZLog($"visible copper by magnet: {cu0} -> {Available(Res.Copper)}");
            // alcove copper by magnet (was hidden)
            ResourceNode acu = null;
            foreach (var t in Target.All) if (t is ResourceNode n && n.Type == Res.Copper && Vector3.Distance(n.transform.position, World.AlcoveCenter) < 4.6f) acu = n;
            int cu1 = Available(Res.Copper);
            if (acu != null) yield return BeamAt(acu, 1, 6f, 2.6f, null);
            yield return new WaitForSeconds(1.2f);
            ZLog($"alcove copper by magnet: {cu1} -> {Available(Res.Copper)}");

            // 14) oil drum, parts, skylight (needs back power)
            Robot.Teleport(FloorAt(World.Z2(124.5f, 55.5f)) + Vector3.up * 0.35f, 0f);
            yield return null;
            ZLog("oil prompt: '" + World.Oil.InteractPrompt + "'");
            World.Oil.Interact();
            ZLog("skylight cost after oil: " + string.Join(", ", System.Array.ConvertAll(World.Skylight.Costs, c => c.ToString())));
            DebugGive(Res.AlloyPlate, 3); DebugGive(Res.PrecisionMotor, 2); DebugGive(Res.Glass, 8);
            Progress.ProcessorPlaced = true; Progress.Crafted.Add("processor");
            yield return null;
            ZLog("objective before skylight: " + LastObjective);
            yield return UseTool(World.Skylight, 3, 8f, 3.2f, () => World.Skylight.Done, "skylight repair");
            yield return new WaitForSeconds(1.8f);
            Vector3 skyStand = World.Z2(100f, 60f);
            yield return LookAt(skyStand, World.Z2(100f, 48f, 8f), -14f, 6f, 0.3f);
            ZLog($"skylight widen: dist {Cam.CurrentDistance:F1} (base {Cam.Distance:F1}) widening {Cam.Widening}");
            yield return Shot(dir, "18_skylight_open_widen");
            yield return new WaitForSeconds(6f);
            ZLog($"after widen: dist {Cam.CurrentDistance:F1} widening {Cam.Widening}");
            ZLog("big #2 after skylight: " + PotLine(bp2));
            foreach (var p in World.Pots) ZLog("pot " + PotLine(p));
            ZLog($"bloomed {Progress.Bloomed} small {Progress.BloomedSmall} / {World.Pots.Count}  tree stage {World.Tree.Stage} pts {TreePoints():F2}  objective: {LastObjective}  endScreen={Hud.EndOpen}");
            yield return LookAt(treeStand, treeLook, -12f, 6f, 1.0f);
            yield return Shot(dir, "19_tree_after_skylight");
            yield return LookAt(bp2.transform.position + (World.TreeC - bp2.transform.position).normalized * -7f, bp2.transform.position, 14f, 6f, 0.6f);
            yield return Shot(dir, "20_big_pot_late_bloom");

            // 15) Zone 3 door still blocks
            Vector3 zp = FloorAt(World.Z2(122f, 57f));
            float yaw = World.Bearing(zp.x, zp.z) + 90f;
            Robot.Teleport(zp + Vector3.up * 0.35f, yaw);
            Cam.enabled = true; posed = false; Cam.Yaw = yaw; Cam.Snap();
            DebugMove = new Vector2(0f, 1f);
            float wt = 0f;
            while (wt < 6f) { Cam.Yaw = yaw; wt += Time.deltaTime; yield return null; }
            DebugMove = Vector2.zero;
            Vector3 ze = Robot.transform.position;
            ZLog($"z3 door walk: end b={World.Bearing(ze.x, ze.z):F1} (door b127) inZ2={World.InZ2(ze)}");

            // 16) HUD after cleanup (Z1, quiet moment)
            yield return LookAt(new Vector3(4f, 0, 6f), World.ShelterPos, 14f, 6f, 1.0f);
            yield return Shot(dir, "21_hud_clean");
            ZLog("refills spawned during run: " + RefillCount);
            ZLog("census at end:\n" + NodeCensus());

            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] discuss capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
