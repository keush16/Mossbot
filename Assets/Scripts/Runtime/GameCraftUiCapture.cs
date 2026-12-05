using System.Collections;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mosscraftui DIR: the printer craft panel (tier tabs, 6 per page, 3D thumbnails) in Zone 1 and with Zone 2 open,
    /// the processor panel, a thumbnail contact sheet, and a check that live refresh keeps the 제작 buttons.
    /// Capture mode only; changes nothing in a normal game.
    /// </summary>
    public partial class Game
    {
        IEnumerator LiveKeepsButtons(string what)
        {
            string before = Hud.RecipeButtonIds();
            for (int i = 0; i < 70; i++) yield return null;   // 4+ live refreshes (every 15 frames)
            string after = Hud.RecipeButtonIds();
            ZLog(what + " live refresh kept buttons: " + (before == after) + "  [" + before + "]");
        }

        IEnumerator CraftUiCaptureRoutine(string dir)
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
            yield return new WaitForSeconds(2.0f);

            float t0 = Time.realtimeSinceStartup;
            ItemThumbs.Export(dir, new[] { "sprinkler", "pad", "beacon", "dew", "bag1", "bat1", "tank", "cart", "processor", "magnet", "bag2", "cartbed", "boat", "alloy", "motor", "biocell", "bat2" });
            ZLog("thumbs rendered in " + ((Time.realtimeSinceStartup - t0) * 1000f).ToString("F0") + " ms");

            DebugRepairPrinter();
            Robot.Teleport(World.PrinterFront, Printer.I.transform.eulerAngles.y + 180f);
            Bag.Add(Res.Scrap, 4); Bag.Add(Res.Glass, 3);
            DebugGive(Res.Scrap, 6); DebugGive(Res.Glass, 3); DebugGive(Res.Water, 6);
            Progress.Crafted.Add("bag1");
            Cam.enabled = true; posed = false;
            Cam.Snap();
            yield return new WaitForSeconds(0.5f);

            // Zone 1 only: one tier tab, 8 recipes -> 6 + 2
            Hud.OpenPanel(true);
            yield return new WaitForSeconds(0.4f);
            ZLog("z1 open: " + Hud.RecipeRowsInfo());
            yield return Shot(dir, "01_z1_tier1_p1");
            yield return LiveKeepsButtons("z1 p1");
            Hud.CapturePress("next");
            yield return new WaitForSeconds(0.3f);
            ZLog("z1 next: " + Hud.RecipeRowsInfo());
            yield return Shot(dir, "02_z1_tier1_p2");
            Hud.CapturePress("prev");
            yield return null;
            ZLog("z1 prev: " + Hud.RecipeRowsInfo() + "  panel open: " + Hud.PanelOpen);
            Hud.OpenPanel(false);

            // Zone 2 open (fountain done so the cart can be printed), Zone 2 materials
            DebugRestoreFountain();
            Progress.EnteredZone2 = true;
            DebugGive(Res.Copper, 4); DebugGive(Res.AlloyPlate, 3); DebugGive(Res.Scrap, 6); DebugGive(Res.Glass, 4);
            yield return new WaitForSeconds(1.0f);
            Hud.OpenPanel(true);
            yield return new WaitForSeconds(0.4f);
            ZLog("z2 open: " + Hud.RecipeRowsInfo());
            yield return Shot(dir, "03_z2_tier1_p1");
            Hud.CapturePress("tier2");
            yield return new WaitForSeconds(0.3f);
            ZLog("z2 tier2: " + Hud.RecipeRowsInfo() + "  panel open: " + Hud.PanelOpen);
            yield return Shot(dir, "04_z2_tier2");
            yield return LiveKeepsButtons("z2 tier2");
            Hud.OpenPanel(false);
            Hud.OpenPanel(true);
            yield return null;
            ZLog("z2 reopen keeps tab: " + Hud.RecipeRowsInfo());
            Hud.OpenPanel(false);

            // processor panel (placed next to the printer for the shot)
            Vector3 pp = World.PrinterFront + Printer.I.transform.right * 4.5f;
            pp = World.GroundPoint(pp.x, pp.z);
            Progress.Crafted.Add("processor");
            PlaceMachine("processor", pp);
            yield return new WaitForSeconds(0.6f);
            OpenCraftPanel(true);
            yield return new WaitForSeconds(0.4f);
            ZLog("processor: " + Hud.RecipeRowsInfo() + "  near " + NearProcessor);
            yield return Shot(dir, "05_processor");
            Hud.OpenPanel(false);

            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] craftui capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
