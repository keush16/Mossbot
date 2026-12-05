using System.Collections;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mosstool DIR: bottom HUD with each multitool mode selected (tool icons, no key-hint bar), plus the icons themselves.
    /// Capture mode only; changes nothing in a normal game.
    /// </summary>
    public partial class Game
    {
        int toolErrors; string toolFirst = "";
        void ToolLog(string c, string s, LogType t)
        {
            if (t == LogType.Exception || t == LogType.Error)
            {
                toolErrors++;
                if (toolFirst.Length == 0) toolFirst = c + " | " + s.Split('\n')[0];
                ZLog("LOG " + t + ": " + c + "  " + s.Replace("\n", " <- ").Substring(0, Mathf.Min(260, s.Replace("\n", " <- ").Length)));
            }
        }

        IEnumerator ToolCaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            zlog = new System.Text.StringBuilder();
            Application.logMessageReceived += ToolLog;
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(true);
            yield return new WaitForSeconds(2.0f);

            ItemThumbs.Export(dir, new[] { "tool1", "tool2", "tool3" });

            Vector3 away = World.GroundPoint(-20f, -10f) + Vector3.up * 0.4f;
            Robot.Teleport(away, 0f);
            Cam.enabled = true; posed = false; Cam.Snap();
            Bag.Add(Res.Scrap, 4); Bag.Add(Res.Glass, 3);
            DebugGive(Res.Scrap, 9); DebugGive(Res.Glass, 5); DebugGive(Res.Seed, 2);
            yield return new WaitForSeconds(1.0f);

            for (int m = 1; m <= 3; m++)
            {
                Tool.SetMode(m);
                yield return new WaitForSeconds(1.0f);
                ZLog("mode " + m + " selected: " + Tool.Mode);
                yield return Shot(dir, "0" + m + "_mode" + m);
            }

            // busy HUD: many resources, low battery, a prompt in the centre, a pickup toast – nothing may collide with the tool slots
            DebugGive(Res.Copper, 4); DebugGive(Res.AlloyPlate, 3); DebugGive(Res.PrecisionMotor, 1);
            Battery.SetFraction(0.2f);
            Tool.SetMode(2);
            Hud.PickupToast(Res.Scrap, "배낭");
            yield return new WaitForSeconds(1.0f);
            yield return Shot(dir, "04_busy_hud_mode2");
            Battery.SetFraction(1f);

            DebugRepairPrinter();
            Robot.Teleport(World.PrinterFront, Printer.I.transform.eulerAngles.y + 180f);
            Cam.Snap();
            Tool.SetMode(3);
            yield return new WaitForSeconds(1.2f);
            yield return Shot(dir, "05_prompt_mode3");

            // keys 1/2/3 still select (Game.HandleInput routes InputWrap.ToolKey -> Tool.SetMode); wheel cycling
            Tool.SetMode(1); Tool.Cycle(1);
            ZLog("cycle 1 -> " + Tool.Mode + " (expect 2)");

            ZLog("TOTAL errors/exceptions logged during run: " + toolErrors + (toolErrors > 0 ? "  first: " + toolFirst : ""));
            Application.logMessageReceived -= ToolLog;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] tool capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
