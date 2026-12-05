using System.Collections;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mossui6 DIR: HUD / craft panel UI check (material notation, disabled-button reasons, toasts, bottom resources,
    /// low battery, collapsed locked list). Capture mode only; changes nothing in a normal game.
    /// </summary>
    public partial class Game
    {
        int ui6Errors; string ui6First = "";
        void Ui6Log(string c, string s, LogType t)
        {
            if (t == LogType.Exception || t == LogType.Error)
            {
                ui6Errors++;
                if (ui6First.Length == 0) ui6First = c + " | " + s.Split('\n')[0];
                ZLog("LOG " + t + ": " + c + "  " + s.Replace("\n", " <- ").Substring(0, Mathf.Min(260, s.Replace("\n", " <- ").Length)));
            }
        }

        string Ui6Toasts()
        {
            var f = typeof(Hud).GetField("toasts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f == null) return "?";
            var sb = new System.Text.StringBuilder();
            foreach (var t in (System.Collections.IEnumerable)f.GetValue(Hud))
            {
                var tf = t.GetType().GetField("T");
                sb.Append("[").Append(((UnityEngine.UI.Text)tf.GetValue(t)).text.Replace("\n", " ")).Append("] ");
            }
            return sb.ToString();
        }

        IEnumerator Ui6Go(string dir, Vector3 pos, float yaw)
        {
            Robot.Teleport(pos, yaw); Cam.Snap();
            yield return new WaitForSeconds(0.8f);
        }

        IEnumerator Ui6CaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            zlog = new System.Text.StringBuilder();
            Application.logMessageReceived += Ui6Log;
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(true);
            yield return new WaitForSeconds(2.0f);

            DebugRepairPrinter();
            Vector3 away = World.GroundPoint(-20f, -10f) + Vector3.up * 0.4f;
            Robot.Teleport(World.PrinterFront, Printer.I.transform.eulerAngles.y + 180f);
            Cam.enabled = true; posed = false; Cam.Snap();
            yield return new WaitForSeconds(1.0f);

            // ---- 1. craft panel NEAR the printer, thin stock (some recipes affordable, some not)
            DebugGive(Res.Scrap, 3); DebugGive(Res.Glass, 2); DebugGive(Res.Water, 1);
            Hud.OpenPanel(true);
            yield return new WaitForSeconds(0.8f);
            ZLog("near/mixed: " + Hud.RecipeRowsInfo());
            yield return Shot(dir, "01_craft_near_mixed");
            Hud.OpenPanel(false);

            // ---- 2. craft panel AWAY from the printer, plenty of stock, bag with items
            yield return Ui6Go(dir, away, 0f);
            Bag.Add(Res.Scrap, 4); Bag.Add(Res.Glass, 3);
            DebugGive(Res.Scrap, 6); DebugGive(Res.Glass, 3); DebugGive(Res.Water, 6);
            Progress.Crafted.Add("bag1");
            Hud.OpenPanel(true);
            yield return new WaitForSeconds(0.8f);
            ZLog("away/rich: " + Hud.RecipeRowsInfo());
            yield return Shot(dir, "02_craft_away");
            Hud.OpenPanel(false);
            yield return new WaitForSeconds(0.3f);

            // ---- 3. HUD bottom: empty bag but stocked storage
            Bag.Take(Res.Scrap, 99); Bag.Take(Res.Glass, 99);
            DebugGive(Res.Seed, 2);
            yield return new WaitForSeconds(0.8f);
            ZLog("hud bottom: bag items " + Bag.TotalItems + " storage scrap " + Storage.Get(Res.Scrap) + " glass " + Storage.Get(Res.Glass) + " seed " + Storage.Get(Res.Seed));
            yield return Shot(dir, "03_hud_bottom");

            // ---- 4. low / critical battery
            Battery.SetFraction(0.25f);
            yield return new WaitForSeconds(1.2f);
            yield return Shot(dir, "04_low_battery");
            Battery.SetFraction(0.08f);
            yield return new WaitForSeconds(1.3f);
            ZLog("critical battery toasts: " + Ui6Toasts());
            yield return Shot(dir, "05_critical_battery");
            Battery.SetFraction(1f);
            yield return new WaitForSeconds(6f);

            // ---- 5. Zone 2 open: tier 2 tab (dense left card)
            DebugRestoreFountain();
            Progress.EnteredZone2 = true;
            DebugGive(Res.Copper, 4); DebugGive(Res.AlloyPlate, 3); DebugGive(Res.Scrap, 6); DebugGive(Res.Glass, 4);
            yield return Ui6Go(dir, World.PrinterFront, Printer.I.transform.eulerAngles.y + 180f);
            Hud.OpenPanel(true);
            yield return new WaitForSeconds(0.5f);
            Hud.CapturePress("tier2");
            yield return new WaitForSeconds(0.6f);
            ZLog("z2 tier2: " + Hud.RecipeRowsInfo());
            yield return Shot(dir, "06_craft_z2_tier2");
            Hud.CapturePress("locked");
            yield return new WaitForSeconds(0.4f);
            yield return Shot(dir, "07_craft_locked_expanded");
            Hud.CapturePress("locked");
            Hud.OpenPanel(false);
            yield return new WaitForSeconds(5f);

            // ---- 6. toasts: unloading at the base pad
            Bag.Add(Res.Scrap, 4); Bag.Add(Res.Glass, 2); Bag.Add(Res.Seed, 1);
            yield return Ui6Go(dir, World.BasePad.transform.position + Vector3.right * 3f + Vector3.up * 0.4f, 0f);
            yield return new WaitForSeconds(0.4f);
            ZLog("toasts after unload: " + Ui6Toasts());
            yield return Shot(dir, "08_toast_unload");
            yield return new WaitForSeconds(5f);

            // ---- 7. toasts: picking things up in the field
            yield return Ui6Go(dir, away, 0f);
            yield return new WaitForSeconds(5f);
            for (int i = 0; i < 3; i++) { ReserveReceive(Res.Scrap); Receive(Res.Scrap); yield return new WaitForSeconds(0.25f); }
            ReserveReceive(Res.Glass); Receive(Res.Glass);
            yield return new WaitForSeconds(0.4f);
            ZLog("toasts after pickup: " + Ui6Toasts());
            yield return Shot(dir, "09_toast_pickup");
            yield return new WaitForSeconds(5f);

            // ---- 8. toasts: print a machine, place it
            yield return Ui6Go(dir, World.PrinterFront, Printer.I.transform.eulerAngles.y + 180f);
            DebugGive(Res.Scrap, 6); DebugGive(Res.Glass, 3);
            TryCraft(RecipeBook.Get("beacon"));
            yield return new WaitForSeconds(0.5f);
            ZLog("toasts while printing: " + Ui6Toasts());
            yield return Shot(dir, "10_toast_printing");
            yield return new WaitForSeconds(1.6f);
            ZLog("toasts at place prompt: " + Ui6Toasts() + "  placement=" + (placement != null));
            yield return Shot(dir, "11_toast_place_prompt");
            if (placement != null)
            {
                var pl = placement;
                var fi = typeof(Placement).GetField("onPlace", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var cb = (System.Action<Vector3>)fi.GetValue(pl);
                Vector3 pp = World.GroundPoint(Robot.transform.position.x + 3f, Robot.transform.position.z);
                Destroy(pl.gameObject);          // same sequence as Placement.Update on a valid click
                cb(pp);
            }
            yield return new WaitForSeconds(0.5f);
            ZLog("toasts after place: " + Ui6Toasts());
            yield return Shot(dir, "12_toast_after_place");

            ZLog("TOTAL errors/exceptions logged during run: " + ui6Errors + (ui6Errors > 0 ? "  first: " + ui6First : ""));
            Application.logMessageReceived -= Ui6Log;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] ui6 capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
