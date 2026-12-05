using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// -mossstory DIR: story objects check. Every object before / after its zone is restored: a gameplay shot with the
    /// [E] prompt + sparkle, a shot with its examine line, and a posed close-up; the journal pages (locked + open);
    /// zone overviews; audit.txt with positions, overlaps, prompt priority and the found/page counts. Capture only.
    /// </summary>
    public partial class Game
    {
        IEnumerator StoryCaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            zlog = new System.Text.StringBuilder();
            rpLog = new System.Text.StringBuilder(); rpErr = new System.Text.StringBuilder();
            Application.logMessageReceived += OnRpLog;
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            yield return WaitT(1.0f);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(true);
            Battery.Fill(999f);
            yield return WaitT(1.5f);
            ZLog("story build log:\n" + Story.BuildLog);
            ZLog($"items {StoryItem.All.Count}: z1 {StoryLore.CountIn(1)} (need {StoryBook.NeedFor(1)}), z2 {StoryLore.CountIn(2)} (need {StoryBook.NeedFor(2)}), z3 {StoryLore.CountIn(3)} (need {StoryBook.NeedFor(3)})");

            // ---- start: the pad note is the first thing in E range
            yield return PlayCamAt(FloorAt(World.BasePad.transform.position), 40f, 14f, 6f, 1.2f);
            ZLog($"start: near={(Story.Near != null ? Story.Near.Id : "none")} prompt='{Story.Prompt}' machine='{(InteractTarget != null ? InteractTarget.name : "none")}' marks {Story.Ui.MarksShown}");
            yield return Shot(dir, "s00_start_prompt");
            yield return ArtShot(dir, "s01_note_close", World.BasePad.transform.position + new Vector3(-2.6f, 1.6f, -1.9f), Story.Get("note").Focus);
            Story.Examine(Story.Get("note"));
            yield return WaitT(0.5f);
            yield return Shot(dir, "s02_journal_note");
            Story.Ui.ShowPage(1);
            yield return WaitT(0.2f);
            yield return Shot(dir, "s03_journal_locked");
            Story.Ui.ShowJournal(false);
            yield return WaitT(0.3f);

            // ---- Zone 1 before / after
            yield return OverviewShot(dir, "o1_z1_overview", new Vector3(8f, 30f, -16f), new Vector3(-4f, 0f, 0f));
            foreach (var id in new[] { "chalkboard", "gloves", "waterlist", "teacup" }) yield return StoryItemShots(dir, "z1", id, false);
            ZLog("z1 found " + Story.Book.Found(1) + " page " + Story.Book.PageOpen(1));
            yield return Shot(dir, "z1_page_toast");
            DebugRestoreFountain();
            yield return WaitT(6f);
            ZLog("z1 restored flag " + StoryLore.ZoneRestored(this, 1) + " story zone done " + Story.ZoneDone(1));
            foreach (var id in new[] { "chalkboard", "gloves", "waterlist", "teacup" }) yield return StoryItemShots(dir, "z1", id, true);
            Story.Ui.ShowJournal(true, 1); yield return WaitT(0.3f);
            yield return Shot(dir, "z1_journal_page");
            Story.Ui.ShowJournal(false); yield return WaitT(0.2f);

            // ---- Zone 2 (Z1/Z2 progress flags forced like -mossz3flow, the 4 Zone 2 jobs left open)
            Z3FastForward();
            yield return WaitT(1.5f);
            ZLog("z2 restored before jobs? " + StoryLore.ZoneRestored(this, 2));
            yield return OverviewShot(dir, "o2_z2_door_overview", World.Polar(91f, 52f, World.Z2Floor + 12f), World.Polar(78f, 50f, World.Z2Floor));
            foreach (var id in new[] { "coatstand", "bootprints", "kkomapad", "sparearm", "chart", "notes" }) yield return StoryItemShots(dir, "z2", id, false);
            ZLog("z2 found " + Story.Book.Found(2) + " page " + Story.Book.PageOpen(2));
            Progress.WorkbenchFixed = Progress.CraneLowered = Progress.ShelfMoved = Progress.ChainOiled = true;
            yield return WaitT(1.5f);
            ZLog("z2 restored flag " + StoryLore.ZoneRestored(this, 2) + " story zone done " + Story.ZoneDone(2));
            foreach (var id in new[] { "bootprints", "chart" }) yield return StoryItemShots(dir, "z2", id, true);
            Story.Ui.ShowJournal(true, 2); yield return WaitT(0.3f);
            yield return Shot(dir, "z2_journal_page");
            Story.Ui.ShowJournal(false); yield return WaitT(0.2f);

            // ---- Zone 3
            Progress.Z3DoorOpen = true;
            Robot.Teleport(World.Z3SlipFoot + Vector3.up * 0.4f, 200f);
            yield return WaitT(2.5f);
            ZLog("entered z3 " + Progress.EnteredZone3);
            yield return OverviewShot(dir, "o3_z3_overview", World.Polar(196f, 60f, 22f), World.Polar(198f, 76f, 0f));
            foreach (var id in new[] { "thermos", "chair", "ladder", "frame" }) yield return StoryItemShots(dir, "z3", id, false);
            ZLog("z3 found " + Story.Book.Found(3) + " page " + Story.Book.PageOpen(3));
            OnPondPurified();
            yield return WaitT(9f);
            ZLog("z3 restored flag " + StoryLore.ZoneRestored(this, 3) + " story zone done " + Story.ZoneDone(3) + " clarity " + World.PondClarity.ToString("F2"));
            foreach (var id in new[] { "chair", "ladder", "frame" }) yield return StoryItemShots(dir, "z3", id, true);
            yield return OverviewShot(dir, "o4_z3_overview_after", World.Polar(196f, 60f, 22f), World.Polar(198f, 76f, 0f));
            Story.Ui.ShowJournal(true, 3); yield return WaitT(0.3f);
            yield return Shot(dir, "z3_journal_page");
            Story.Ui.ShowJournal(true, 0); yield return WaitT(0.3f);
            yield return Shot(dir, "z0_journal_note_final");
            Story.Ui.ShowJournal(false);

            ZLog($"book: start {Story.Book.StartRead}, pages open {Story.Book.PagesOpen}/4, examined {Story.Examined}");
            ZLog("errors: " + (rpErr.Length > 0 ? rpErr.ToString() : "none"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), zlog.ToString());
            Application.logMessageReceived -= OnRpLog;
            Debug.Log("[MossBot] story capture done");
            yield return new WaitForSecondsRealtime(0.3f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }

        IEnumerator OverviewShot(string dir, string name, Vector3 pos, Vector3 look)
        {
            Story.Ui.HideLine();
            yield return ArtShot(dir, name, pos, look);
        }

        /// <summary>Stand in front of the object, prompt + sparkle shot, press E (Examine), line shot, then a posed close-up.</summary>
        IEnumerator StoryItemShots(string dir, string zone, string id, bool after)
        {
            var it = Story.Get(id);
            if (it == null) { ZLog("MISSING story item " + id); yield break; }
            string tag = $"{zone}_{id}_{(after ? "after" : "before")}";
            Vector3 focus = it.Focus;
            Vector3 fwd = it.transform.forward; fwd.y = 0f;
            if (id == "ladder" || id == "bootprints" || id == "frame") { fwd = World.TreeC - it.transform.position; fwd.y = 0; }
            fwd.Normalize();
            float stand = Mathf.Min(it.Radius - 0.5f, 2.0f);
            Vector3 sp = it.transform.position + fwd * stand;
            Vector3 floor = it.transform.position.y > 5f ? FloorAt(sp) : FloorAt(sp.x, sp.z);
            if (World.InZ3(sp, 2f) && floor.y < World.WaterY) floor.y = World.WaterY;
            float yaw = Quaternion.LookRotation(new Vector3(-fwd.x, 0, -fwd.z)).eulerAngles.y;
            Story.Ui.HideLine();
            yield return PlayCamAt(floor, yaw, 16f, 6.5f, 0.9f);
            var near = Story.Near;
            ZLog($"{tag}: robot {Robot.transform.position.x:F1},{Robot.transform.position.y:F1},{Robot.transform.position.z:F1} near={(near != null ? near.Id : "none")} machine={(InteractTarget != null ? InteractTarget.name : "none")} prompt='{Story.Prompt}' fresh={it.Fresh}");
            yield return Shot(dir, tag + "_1prompt");
            Story.Examine(it);
            yield return WaitT(0.45f);
            ZLog($"{tag}: line '{Story.Ui.CardText}'  found z{it.Zone} {Story.Book.Found(it.Zone)}/{StoryLore.CountIn(it.Zone)} page {Story.Book.PageOpen(it.Zone)}");
            yield return Shot(dir, tag + "_2line");
            // posed close-up (HUD off): from the front, a bit above
            Vector3 cpos = focus + fwd * 4.2f + Vector3.up * 1.6f + Vector3.Cross(Vector3.up, fwd) * 1.2f;
            if (id == "chart" || id == "notes") cpos = focus + fwd * 4.4f + Vector3.up * 1.4f;
            if (id == "coatstand") cpos = focus + fwd * 9f + Vector3.up * 1.5f;
            if (id == "chair") cpos = focus + fwd * 9f + Vector3.up * 2.5f + Vector3.Cross(Vector3.up, fwd) * 3f;
            if (id == "ladder") { focus = it.transform.position + fwd * 2.5f; cpos = it.transform.position + Vector3.up * 6.5f + fwd * 7f - Vector3.Cross(Vector3.up, fwd) * 2f; }
            if (id == "bootprints") cpos = it.transform.position + Vector3.up * 9f + fwd * 6f;
            if (id == "gloves") cpos = focus + fwd * 4.4f + Vector3.up * 2.6f;
            if (id == "kkomapad" || id == "sparearm" || id == "teacup") cpos = focus + fwd * 2.6f + Vector3.up * 1.5f + Vector3.Cross(Vector3.up, fwd) * 0.6f;
            if (id == "frame") cpos = after ? focus + fwd * 4.2f + Vector3.up * 1.4f : focus + fwd * 0.8f + Vector3.up * 3.4f + Vector3.Cross(Vector3.up, fwd) * 3.0f;
            yield return ArtShot(dir, tag + "_3close", cpos, focus);
        }
    }
}
