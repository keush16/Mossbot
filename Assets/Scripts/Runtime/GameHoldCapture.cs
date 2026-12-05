using System.Collections;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mosshold DIR: close-ups of the robot holding each multitool head, idle and in use, at close range and from the
    /// play camera, plus short frame sequences (mode swap pop, magnet use). Capture mode only.
    /// </summary>
    public partial class Game
    {
        int holdErrors; string holdFirst = "";
        void HoldLog(string c, string s, LogType t)
        {
            if (t == LogType.Exception || t == LogType.Error)
            {
                holdErrors++;
                if (holdFirst.Length == 0) holdFirst = c + " | " + s.Split('\n')[0];
                ZLog("LOG " + t + ": " + c + "  " + s.Replace("\n", " <- ").Substring(0, Mathf.Min(260, s.Replace("\n", " <- ").Length)));
            }
        }

        void HoldClosePose(out Vector3 pos, out Vector3 look)
        {
            var tr = Robot.Model.transform;
            Vector3 f = tr.forward, r = tr.right;
            f.y = 0; r.y = 0; f.Normalize(); r.Normalize();
            look = tr.position + Vector3.up * 0.5f + r * 0.18f + f * 0.32f;
            pos = look + (f * 0.9f + r * 1.25f).normalized * 2.1f + Vector3.up * 0.45f;
        }

        IEnumerator HoldClose(float sec)
        {
            HoldClosePose(out var p, out var l);
            yield return HoldPose(p, l, sec);
        }

        IEnumerator HoldPlay(float yaw, float sec)
        {
            Cam.enabled = true; posed = false;
            Cam.Yaw = yaw + 25f; Cam.Pitch = 14f; Cam.Distance = 6f;
            Cam.Snap();
            yield return new WaitForSeconds(sec);
        }

        IEnumerator HoldCaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            zlog = new System.Text.StringBuilder();
            Application.logMessageReceived += HoldLog;
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(false);
            Battery.SetFraction(1f);
            Tank.Add(10f);
            yield return new WaitForSeconds(2.0f);

            // open tiles beside the base: 4 m back from the printer, facing away from it
            float pyaw = Printer.I.transform.eulerAngles.y + 180f;
            Vector3 toPr = Quaternion.Euler(0, pyaw, 0) * Vector3.forward;
            Vector3 sp = World.PrinterFront - toPr * 4f;
            Vector3 spot = World.GroundPoint(sp.x, sp.z) + Vector3.up * 0.4f;
            float yaw = pyaw + 180f;
            Robot.Teleport(spot, yaw);
            Cam.Yaw = yaw;
            yield return new WaitForSeconds(1.0f);
            float fov = Camera.fieldOfView;

            for (int m = 1; m <= 3; m++)
            {
                Tool.SetMode(m);
                DebugFire = false;
                Cam.Yaw = yaw;
                Camera.fieldOfView = 32f;
                yield return HoldClose(0.8f);
                yield return Shot(dir, "m" + m + "_idle_close");
                DebugFire = true;
                yield return HoldClose(0.7f);
                var tip = Robot.Model.ToolTip;
                ZLog("mode " + m + " use: tool " + Tool.Mode + " firing " + Tool.Firing + " spraying " + Tool.Spraying + " tooltip local " + tip.localPosition.ToString("F3"));
                yield return Shot(dir, "m" + m + "_use_close");
                Camera.fieldOfView = fov;
                yield return HoldPlay(yaw, 0.5f);
                yield return Shot(dir, "m" + m + "_use_play");
                DebugFire = false;
                yield return new WaitForSeconds(0.6f);
                yield return Shot(dir, "m" + m + "_idle_play");
            }

            // repair beam on a real target (broken printer), play camera
            {
                float py = Printer.I.transform.eulerAngles.y + 180f;
                Robot.Teleport(World.PrinterFront, py);
                Cam.Yaw = py;
                Tool.SetMode(3);
                DebugGive(Res.Scrap, 6); DebugGive(Res.Glass, 4);
                yield return new WaitForSeconds(0.6f);
                DebugFire = true;
                Cam.enabled = true; posed = false;
                Cam.Yaw = py - 12f; Cam.Pitch = 16f; Cam.Distance = 3.6f;
                Cam.Snap();
                yield return new WaitForSeconds(0.6f);
                ZLog("printer beam: aimed " + (Tool.Aimed != null ? Tool.Aimed.Label : "none") + " active " + (Tool.Active != null) + " tooltip→printer " + Vector3.Distance(Robot.Model.ToolTip.position, Printer.I.transform.position).ToString("F2"));
                yield return Shot(dir, "m3_beam_printer_play");
                HoldClosePose(out var bp, out var bl);
                Camera.fieldOfView = 32f;
                yield return HoldPose(bp, bl, 0.3f);
                yield return Shot(dir, "m3_beam_printer_close");
                Camera.fieldOfView = fov;
                DebugFire = false;
                Robot.Teleport(spot, yaw);
                Cam.Yaw = yaw;
                yield return new WaitForSeconds(0.6f);
            }

            // swap 1 -> 2 (pop + arm flick)
            Camera.fieldOfView = 32f;
            Tool.SetMode(1);
            yield return HoldClose(0.8f);
            Tool.SetMode(2);
            for (int k = 0; k < 6; k++)
            {
                HoldClosePose(out var p, out var l); PoseCam(p, l);
                yield return Shot(dir, "seq_swap_f" + k);
                yield return new WaitForSeconds(0.04f);
            }
            // magnet use sequence
            Tool.SetMode(1);
            yield return HoldClose(0.6f);
            DebugFire = true;
            for (int k = 0; k < 6; k++)
            {
                HoldClosePose(out var p, out var l); PoseCam(p, l);
                yield return Shot(dir, "seq_magnet_f" + k);
                yield return new WaitForSeconds(0.06f);
            }
            DebugFire = false;
            Camera.fieldOfView = fov;

            Tool.SetMode(1); Tool.Cycle(1);
            ZLog("cycle 1 -> " + Tool.Mode + " (expect 2)");
            ZLog("TOTAL errors/exceptions logged during run: " + holdErrors + (holdErrors > 0 ? "  first: " + holdFirst : ""));
            Application.logMessageReceived -= HoldLog;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Debug.Log("[MossBot] hold capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
