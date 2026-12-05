using System.Collections;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mossbugfix4 DIR: targeted check of the HUD fixes: restore pill per zone, craft panel refresh (no NRE), toast stacking.
    /// Capture mode only; changes nothing in a normal game.
    /// </summary>
    public partial class Game
    {
        int bf4Errors; string bf4FirstError = "";
        void Bf4Log(string c, string s, LogType t)
        {
            if (t == LogType.Exception || t == LogType.Error)
            {
                bf4Errors++;
                if (bf4FirstError.Length == 0) bf4FirstError = c + " | " + s.Split('\n')[0] + (s.Contains("Hud.cs") ? " [Hud.cs]" : "");
                ZLog("LOG " + t + ": " + c + "  " + s.Replace("\n", " <- ").Substring(0, Mathf.Min(260, s.Replace("\n", " <- ").Length)));
            }
        }

        int Bf4Toasts()
        {
            var f = typeof(Hud).GetField("toasts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return f == null ? -1 : ((System.Collections.ICollection)f.GetValue(Hud)).Count;
        }

        string Bf4Pill()
        {
            var f = typeof(Hud).GetField("restoreText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return f == null ? "?" : ((UnityEngine.UI.Text)f.GetValue(Hud)).text;
        }

        IEnumerator Bugfix4CaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            zlog = new System.Text.StringBuilder();
            Application.logMessageReceived += Bf4Log;
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(true);
            yield return new WaitForSeconds(2.0f);

            DebugRepairPrinter();
            Robot.Teleport(World.PrinterFront, Printer.I.transform.eulerAngles.y + 180f);
            Cam.enabled = true; posed = false; Cam.Snap();
            yield return new WaitForSeconds(1.0f);

            // ---- 1. restore pill, Zone 1 before / after the fountain
            ZLog("pill Z1 start: " + Bf4Pill());
            yield return Shot(dir, "01_pill_z1_start");
            DebugRestoreFountain();
            yield return new WaitForSeconds(14f);
            ZLog("pill Z1 after fountain: " + Bf4Pill());
            yield return Shot(dir, "02_pill_z1_after_fountain");

            // ---- 2. craft panel with a filled bag, live refreshes + a bag change while open
            Robot.Teleport(World.GroundPoint(-20f, -10f) + Vector3.up * 0.4f, 0f); Cam.Snap();   // away from the base pad (it auto-unloads the bag)
            yield return new WaitForSeconds(0.8f);
            Bag.Add(Res.Scrap, 4); Bag.Add(Res.Glass, 3);
            DebugGive(Res.Scrap, 6); DebugGive(Res.Glass, 3); DebugGive(Res.Water, 6);
            Progress.Crafted.Add("bag1");
            ZLog("bag before opening panel: " + Bag.Slots.Count + " slots filled, " + Bag.TotalItems + " items");
            int errBefore = bf4Errors;
            Hud.OpenPanel(true);
            yield return new WaitForSeconds(1.0f);
            Bag.Add(Res.Scrap, 3);                       // counts change while the panel is open (fast refresh path)
            yield return new WaitForSeconds(1.0f);
            Bag.Add(Res.Seed, 2);                        // new slot (rebuild path)
            yield return new WaitForSeconds(1.0f);
            Bag.Add(Res.Glass, 1);
            yield return new WaitForSeconds(1.0f);
            ZLog("bag now: " + Bag.Slots.Count + " slots, " + Bag.TotalItems + " items");
            ZLog("craft panel open ~4 s with bag changes: errors logged = " + (bf4Errors - errBefore) + (bf4Errors - errBefore > 0 ? "  first: " + bf4FirstError : ""));
            yield return Shot(dir, "03_craft_panel_open");
            Hud.OpenPanel(false);
            yield return new WaitForSeconds(0.3f);

            // ---- 3. toast burst
            string[] msgs = { "첫 번째 알림이에요", "두 번째 알림이에요", "세 번째 알림이에요", "네 번째 알림이에요", "다섯 번째 알림이에요" };
            foreach (var m in msgs) Hud.Toast(m);
            int maxSeen = 0;
            float[] at = { 0.2f, 1.0f, 2.2f, 3.5f, 5.0f, 7.0f };
            float tt = 0f; int shot = 0;
            while (tt < 8.5f)
            {
                yield return null;
                tt += Time.unscaledDeltaTime;
                maxSeen = Mathf.Max(maxSeen, Bf4Toasts());
                if (shot < at.Length && tt >= at[shot])
                {
                    ZLog("toast burst t=" + at[shot].ToString("F1") + "s visible=" + Bf4Toasts());
                    yield return Shot(dir, "04_toasts_t" + shot);
                    shot++;
                }
            }
            ZLog("toast burst: max visible at once = " + maxSeen + " (5 queued messages)");

            // ---- 4. Zone 2 pill
            Progress.EnteredZone2 = true;
            Robot.Teleport(World.RampWorld(World.RampLen + 3f, 0f, World.RampH) + Vector3.up * 0.4f, 0f);
            Cam.Snap();
            yield return new WaitForSeconds(1.2f);
            ZLog("pill Z2 on warehouse level, nothing fixed: " + Bf4Pill() + "  upper=" + World.OnUpperLevel(Robot.transform.position));
            yield return Shot(dir, "05_pill_z2_start");
            Progress.FuseMid = true; Progress.FuseBack = true; Progress.ProcessorPlaced = true;
            yield return new WaitForSeconds(1.2f);
            ZLog("pill Z2 after fuses + processor: " + Bf4Pill());
            yield return Shot(dir, "06_pill_z2_progress");
            Progress.SkylightRepaired = true;
            yield return new WaitForSeconds(1.2f);
            ZLog("pill Z2 after skylight: " + Bf4Pill());

            // ---- 5. back down: Zone 1 pill again
            Robot.Teleport(World.PrinterFront, 0f); Cam.Snap();
            yield return new WaitForSeconds(1.2f);
            ZLog("pill back in Z1: " + Bf4Pill());

            // ---- 6. Zone 3 pill
            Robot.Teleport(World.Z3SlipFoot + Vector3.up * 0.4f, 0f); Cam.Snap();
            yield return new WaitForSeconds(1.2f);
            ZLog("pill Z3 (InZ3=" + World.InZ3(Robot.transform.position, 2f) + "): " + Bf4Pill());
            yield return Shot(dir, "07_pill_z3");

            ZLog("TOTAL errors/exceptions logged during run: " + bf4Errors);
            Application.logMessageReceived -= Bf4Log;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] bugfix4 capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
