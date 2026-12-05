using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mossz1art DIR: look-dev shots of the Zone 1 props (base shelf + crates, printer, pad, fountain + valve, watering can,
    /// trowel, pot shards, garden facilities broken and fixed, ramp sign, beacon spot) from the play camera and close views,
    /// plus a collider / target digest and the reach audit so a visual pass can prove collision did not change.
    /// Capture mode only; changes nothing in a normal game.
    /// </summary>
    public partial class Game
    {
        IEnumerator Z1Pose(string dir, string name, Vector3 cam, Vector3 look, float hold = 0.5f)
        {
            Hud.SetHudVisible(false);
            Vector3 back = cam - (look - cam).normalized * 5f;
            Robot.Teleport(FloorAt(back.x, back.z) + Vector3.up * 0.35f, 0f);
            yield return HoldPose(cam, look, hold);
            yield return Shot(dir, name);
        }

        IEnumerator Z1Play(string dir, string name, Vector3 stand, Vector3 look, float pitch, float dist, bool hud = true)
        {
            Hud.SetHudVisible(hud);
            yield return LookAt(stand, look, pitch, dist, 0.9f);
            yield return Shot(dir, name);
        }

        static string R2(Vector3 v) => $"{v.x:F2},{v.y:F2},{v.z:F2}";

        string Z1ColliderDigest(string dir)
        {
            var lines = new List<string>();
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (!c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (Robot != null && c.transform.IsChildOf(Robot.transform)) continue;
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                var b = c.bounds;
                if (b.center.y > 6f) continue;                     // Zone 1 floor level only (ramp top / Zone 2 are higher)
                if (!World.InZ1(b.center.x, b.center.z, 12f)) continue;
                string kind = c.GetType().Name;
                if (c is MeshCollider mc && mc.sharedMesh != null) kind += "/" + mc.sharedMesh.vertexCount;
                lines.Add($"{kind} L{c.gameObject.layer} T{(c.isTrigger ? 1 : 0)} c({R2(b.center)}) s({R2(b.size)})");
            }
            lines.Sort(System.StringComparer.Ordinal);
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "colliders.txt"), lines);
            long h = 1469598103934665603;
            foreach (var l in lines) foreach (char ch in l) { h ^= ch; h *= 1099511628211; }
            var tl = new List<string>();
            foreach (var t in Target.All)
            {
                if (t == null || t.transform.position.y > 6f) continue;
                var col = t.GetComponent<Collider>();
                string cs = col == null ? "none" : col is BoxCollider bc ? $"box {R2(bc.center)} {R2(bc.size)}" : col is CapsuleCollider cc ? $"cap {R2(cc.center)} r{cc.radius:F2} h{cc.height:F2}" :
                    col is SphereCollider sc ? $"sph {R2(sc.center)} r{sc.radius:F2}" : col.GetType().Name;
                tl.Add($"{t.GetType().Name} pos({R2(t.transform.position)}) aim({R2(t.AimPoint)}) r{t.InteractRadius:F2} {cs}");
            }
            tl.Sort(System.StringComparer.Ordinal);
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "targets.txt"), tl);
            long h2 = 1469598103934665603;
            foreach (var l in tl) foreach (char ch in l) { h2 ^= ch; h2 *= 1099511628211; }
            return $"Z1 colliders {lines.Count} digest {h:X16}   Z1 targets {tl.Count} digest {h2:X16}";
        }

        /// <summary>Vertex counts of the Zone 1 hero objects (all meshes under each top-level object, rendered vs collider-only).</summary>
        void Z1MeshStats()
        {
            var want = new HashSet<string> { "BaseShelf", "BaseShelfIron", "Crates", "Fountain", "ValvePipe", "WateringCan", "GiantTrowel", "PotShard", "Soil",
                "Sign", "BeaconSpot", "BasePad", "Printer", "Garden_Reflector", "Garden_Compost", "Garden_Pump", "ShelfPot", "DryPot" };
            var vis = new SortedDictionary<string, int>(); var col = new SortedDictionary<string, int>();
            foreach (var root in new[] { World.transform.Find("Props"), World.transform.Find("Machines") })
            {
                if (root == null) continue;
                foreach (Transform top in root)
                {
                    if (!want.Contains(top.name)) continue;
                    foreach (var mf in top.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null) continue;
                        var mr = mf.GetComponent<MeshRenderer>();
                        var d = mr != null && mr.enabled ? vis : col;
                        d.TryGetValue(top.name, out int v);
                        d[top.name] = v + mf.sharedMesh.vertexCount;
                    }
                }
            }
            int tv = 0;
            foreach (var kv in vis) { tv += kv.Value; col.TryGetValue(kv.Key, out int c); ZLog($"  verts {kv.Key,-18} rendered {kv.Value,7}  collider-only {c,6}"); }
            foreach (var kv in col) if (!vis.ContainsKey(kv.Key)) ZLog($"  verts {kv.Key,-18} rendered       0  collider-only {kv.Value,6}");
            ZLog("Zone 1 hero objects rendered verts total: " + tv);
        }

        IEnumerator Z1ArtCaptureRoutine(string dir)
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
            yield return new WaitForSeconds(2.0f);
            ZLog("census:\n" + NodeCensus());
            ZLog(Z1ColliderDigest(dir));
            ZLog("Z1 audit:\n" + ReachAudit());
            Z1MeshStats();

            Vector3 G(float x, float z, float y = 0f) => World.GroundPoint(x, z) + Vector3.up * y;

            // ---- establishing + base
            yield return Z1Pose(dir, "01_z1_wide", new Vector3(30f, 24f, 14f), new Vector3(-12f, 2f, -4f), 0.8f);
            yield return Z1Play(dir, "02_base_play", new Vector3(2.5f, 0, -4.5f), G(-1f, 10f, 5f), 4f, 7f);
            yield return Z1Pose(dir, "03_base_close", G(7.5f, -6.5f, 5f), G(0f, 6f, 2.5f));
            yield return Z1Pose(dir, "04_shelf_detail", G(4.5f, 2.5f, 7.5f), G(-3f, 12f, 9.5f));
            yield return Z1Pose(dir, "05_shelf_post_detail", G(14.5f, 4.5f, 6f), G(10.8f, 9f, 6.5f));
            yield return Z1Pose(dir, "06_crates_detail", G(-3.2f, 4.2f, 3.6f), G(-7.8f, 11f, 2f));
            Vector3 pp = Printer.I.transform.position, pf = Printer.I.transform.forward, pr = Printer.I.transform.right;
            yield return Z1Pose(dir, "07_printer_close", pp + pf * 3.6f + pr * 1.6f + Vector3.up * 2.4f, pp + Vector3.up * 1.0f);
            Vector3 pad = World.BasePad.transform.position;
            yield return Z1Pose(dir, "08_pad_close", pad + new Vector3(-2.2f, 2.6f, -3.4f), pad + Vector3.up * 0.2f);

            // ---- fountain + valve
            Vector3 fc = World.GroundPoint(World.FountainPos.x, World.FountainPos.z);
            Vector3 vp = World.Valve.transform.position, vf = World.Valve.transform.forward, vr = World.Valve.transform.right;
            yield return Z1Play(dir, "09_fountain_play", vp + vf * 4.5f + vr * 1.5f, fc + Vector3.up * 2f, 8f, 6.5f);
            yield return Z1Pose(dir, "10_fountain_close", fc + vf * 8.5f + vr * 4f + Vector3.up * 5f, fc + Vector3.up * 1.8f);
            yield return Z1Pose(dir, "10b_fountain_into_bowls", fc + vf * 3.2f + vr * 1.0f + Vector3.up * 7.8f, fc + Vector3.up * 3.3f);
            yield return Z1Pose(dir, "11_valve_close", vp + vf * 2.6f + vr * 1.4f + Vector3.up * 1.7f, vp + Vector3.up * 0.8f);

            // ---- watering can, trowel, shards
            var can = GameObject.Find("WateringCan");
            if (can != null)
            {
                Vector3 cp = can.transform.position, cax = can.transform.rotation * Vector3.left, cz = can.transform.rotation * Vector3.forward;
                Vector3 mid = cp + cax * 4f;
                // the can lies just past the west wall: seen from the fountain side over the wall, then closer from above
                yield return Z1Pose(dir, "12_can_over_wall", new Vector3(-19.5f, 9.5f, -16.5f), mid + Vector3.up * 1f);
                yield return Z1Pose(dir, "13_can_close", mid + cz * 9f - cax * 4f + Vector3.up * 7f, mid + Vector3.up * 0.5f);
            }
            var trowel = GameObject.Find("GiantTrowel");
            if (trowel != null)
            {
                Vector3 tp = trowel.transform.position;
                Vector3 toBase = (new Vector3(0, tp.y, 0) - tp); toBase.y = 0; toBase.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, toBase);
                yield return Z1Play(dir, "14_trowel_play", tp + toBase * 7f + side * 2f, tp + Vector3.up * 1.5f, 6f, 7f);
                yield return Z1Pose(dir, "15_trowel_close", tp + toBase * 10f + side * 5f + Vector3.up * 4.5f, tp + Vector3.up * 1.0f);
            }
            Vector3 cc = World.GroundPoint(World.CanyonPos.x, World.CanyonPos.z);
            yield return Z1Play(dir, "16_shards_play", cc + new Vector3(9f, 0, -11f), cc + Vector3.up * 2f, 10f, 7f);
            yield return Z1Pose(dir, "17_shards_close", cc + new Vector3(13f, 11f, -13f), cc + new Vector3(0f, 1.5f, 0f));

            // ---- garden facilities (broken)
            var facs = new[] { World.Reflector, World.Compost, World.Pump };
            string[] fn = { "reflector", "compost", "pump" };
            for (int i = 0; i < 3; i++)
            {
                var f = facs[i];
                Vector3 p = f.transform.position, fw = f.transform.forward, rt = f.transform.right;
                yield return Z1Play(dir, $"{18 + i * 2}_{fn[i]}_play", p + fw * 4.5f + rt * 1.5f, p + Vector3.up * 1.5f, 8f, 6f);
                yield return Z1Pose(dir, $"{19 + i * 2}_{fn[i]}_close", p + fw * 4.2f + rt * 2.6f + Vector3.up * 2.8f, p + Vector3.up * 1.4f);
            }

            // ---- ramp sign, beacon spot
            var rs = Object.FindFirstObjectByType<RampSign>();
            if (rs != null)
            {
                Vector3 sp = rs.transform.position, sf = rs.transform.forward, sr = rs.transform.right;
                yield return Z1Play(dir, "24_rampsign_play", sp + sf * 4.5f + sr * 1.0f, sp + Vector3.up * 2f, 6f, 6f);
                yield return Z1Pose(dir, "25_rampsign_close", sp + sf * 3.2f + sr * 1.8f + Vector3.up * 2.4f, sp + sr * 0.5f + Vector3.up * 2f);
            }
            var bsg = GameObject.Find("BeaconSpotSign");
            if (bsg != null)
            {
                Vector3 bs = World.GroundPoint(World.BeaconSpot.x, World.BeaconSpot.z);
                yield return Z1Pose(dir, "26_beaconspot_close", bs + new Vector3(4.5f, 3.5f, -4.5f), bs + Vector3.up * 0.8f);
            }

            // ---- fixed states through the real repair paths (capture only)
            DebugGive(Res.Scrap, 30); DebugGive(Res.Glass, 14); DebugGive(Res.Seed, 6);
            Progress.MirrorFound = true;
            DebugRepairPrinter();
            yield return null;
            yield return Z1Pose(dir, "27_printer_fixed_close", pp + pf * 3.6f + pr * 1.6f + Vector3.up * 2.4f, pp + Vector3.up * 1.0f);
            for (int i = 0; i < 3; i++)
            {
                var f = facs[i];
                yield return UseTool(f, 3, 6f, 3f, () => f.Done, fn[i] + " repair");
                yield return new WaitForSeconds(2.5f);
                Vector3 p = f.transform.position, fw = f.transform.forward, rt = f.transform.right;
                yield return Z1Pose(dir, $"{28 + i}_{fn[i]}_fixed_close", p + fw * 4.2f + rt * 2.6f + Vector3.up * 2.8f, p + Vector3.up * 1.4f);
            }
            DebugGive(Res.Water, 8); DebugGive(Res.Scrap, 8); DebugGive(Res.Glass, 3); DebugGive(Res.Seed, 4);
            yield return UseTool(World.Valve, 3, 8f, 2.6f, () => World.Valve.Done, "fountain valve");
            yield return new WaitForSeconds(6f);
            yield return Z1Pose(dir, "31_fountain_restored", fc + vf * 8.5f + vr * 4f + Vector3.up * 5f, fc + Vector3.up * 1.8f, 0.8f);
            yield return Z1Pose(dir, "31b_fountain_restored_into", fc + vf * 3.2f + vr * 1.0f + Vector3.up * 7.8f, fc + Vector3.up * 3.3f);
            yield return Z1Pose(dir, "32_valve_restored", vp + vf * 2.6f + vr * 1.4f + Vector3.up * 1.7f, vp + Vector3.up * 0.8f);
            ZLog("fountain restored " + Progress.FountainRestored);

            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] z1art capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
