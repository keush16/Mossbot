using System.Collections;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mossz2art DIR: look-dev shots of the Zone 2 tool warehouse props (shelves, ceiling hoist + crate, workbench,
    /// crate island) from the real play camera and a closer detail view. Lamps lit (both fuses), skylight shut.
    /// Capture mode only; changes nothing in a normal game.
    /// </summary>
    public partial class Game
    {
        IEnumerator Z2ArtShot(string dir, string name, Vector3 stand, Vector3 look, float pitch, float dist, bool hud = false)
        {
            Hud.SetHudVisible(hud);
            yield return LookAt(stand, look, pitch, dist, 0.9f);
            yield return Shot(dir, name);
        }

        IEnumerator Z2ArtCaptureRoutine(string dir)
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
            Progress.EnteredZone2 = true;
            Progress.FuseMid = Progress.FuseBack = true;
            World.LightSection(1, true); World.LightSection(2, true);
            yield return new WaitForSeconds(0.5f);
            ZLog(Z2Audit());
            var z2root = GameObject.Find("Zone2");
            if (z2root != null)
            {
                int total = 0;
                foreach (var mf in z2root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    int vc = mf.sharedMesh.vertexCount;
                    total += vc;
                    if (vc > 5000) ZLog($"mesh {mf.name}: {vc} verts{(mf.GetComponent<MeshRenderer>() != null && !mf.GetComponent<MeshRenderer>().enabled ? " (collider only)" : "")}");
                }
                ZLog("Zone2 mesh verts total: " + total);
            }

            // play camera (distance 6-7, pitch ~10-16) and a closer detail view of each prop
            yield return Z2ArtShot(dir, "01_shelves_play", World.Z2(83f, 57.5f), World.Z2(100f, 55f, 3f), 12f, 6.5f, true);
            yield return Z2ArtShot(dir, "02_shelves_close", World.Z2(96.5f, 53.5f), World.Z2(97.5f, 47.5f, 4f), 8f, 4.2f);
            yield return Z2ArtShot(dir, "03_crane_play", World.Z2(91f, 57.5f), World.Z2(98f, 58f, 6f), -6f, 6f, true);
            yield return HoldPose(World.Z2(91.5f, 55.5f, 8.5f), World.Z2(97.5f, 58f, 12f), 0.6f);
            yield return Shot(dir, "04_crane_close");
            yield return HoldPose(World.Z2(93.8f, 55.5f, 11.5f), World.Z2(97.5f, 58.5f, 15.2f), 0.6f);
            yield return Shot(dir, "05_crane_trolley_close");
            yield return Z2ArtShot(dir, "06_workbench_play", World.Z2(81.5f, 58.5f), World.Z2(80f, 51.5f, 2.5f), 14f, 6.5f, true);
            yield return Z2ArtShot(dir, "07_workbench_close", World.Z2(81.2f, 55.4f), World.Z2(80f, 51.5f, 3f), 18f, 3.8f);
            yield return Z2ArtShot(dir, "08_crates_play", World.Z2(87.5f, 57.5f), World.Z2(92f, 62.5f, 3f), 12f, 6.5f, true);
            yield return Z2ArtShot(dir, "09_crates_close", World.Z2(89.5f, 59f), World.Z2(92f, 62.5f, 3f), 10f, 4f);
            // detail views without the robot in front
            yield return HoldPose(World.Z2(96f, 53.2f, 4.5f), World.Z2(98.5f, 47.5f, 5f), 0.5f);
            yield return Shot(dir, "12_shelf_detail");
            yield return HoldPose(World.Z2(82.8f, 56f, 5.2f), World.Z2(80f, 51.5f, 3f), 0.5f);
            yield return Shot(dir, "13_workbench_detail");
            yield return HoldPose(World.Z2(87.5f, 58.2f, 4.5f), World.Z2(92f, 62.5f, 3.5f), 0.5f);
            yield return Shot(dir, "14_crates_detail");
            // the crate lowered by the crane (opens its front panel, parts tumble out)
            World.LowerCrane();
            yield return new WaitForSeconds(4.6f);
            yield return Z2ArtShot(dir, "10_crane_crate_down", World.Z2(100.5f, 55f), World.Z2(97.5f, 58f, 1.5f), 14f, 5.5f);
            Hud.SetHudVisible(false);
            yield return HoldPose(World.Z2(76f, 62f, 9f), World.Z2(104f, 55f, 1f), 0.8f);
            yield return Shot(dir, "11_z2_wide");

            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] z2art capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
