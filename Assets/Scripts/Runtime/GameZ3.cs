using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>Zone 3 〈물뿌리개 연못〉: leaf boat, winch dredging, water safety, the pump chain and its objectives.</summary>
    public partial class Game
    {
        public CartVehicle Boat;
        /// <summary>The vehicle the robot currently sits in (cart or boat), or null.</summary>
        public CartVehicle Ridden => Cart != null && Cart.Occupied ? Cart : (Boat != null && Boat.Occupied ? Boat : null);
        bool BoatNear => Boat != null && Vector3.Distance(Boat.transform.position, Robot.transform.position) < 7f;
        public bool Dredging { get; private set; }

        Vector3 lastDryRobot, lastDryVehicle;
        float lastDryVehicleYaw;
        bool haveDryRobot, haveDryVehicle, warnedDoorBoat;

        // ------------------------------------------------------------------ boat
        void SpawnBoat(Vector3 p)
        {
            if (Boat != null) return;
            p.y = World.GroundPoint(p.x, p.z).y + 0.3f;
            Boat = CartVehicle.CreateBoat(World.Machines, p, Printer.I.transform.eulerAngles.y + 90f);
            Boat.SetWinch(Progress.Crafted.Contains("winch"));
            Popper.Pop(Boat.Visual.gameObject, 0f);
        }

        /// <summary>Dock post: the boat appears at the Zone 3 dock (so it never has to be driven all the way).</summary>
        public void RecallBoat()
        {
            if (Boat == null || Boat.Occupied) return;
            Boat.SnapTo(World.BoatDockSpot, World.BoatDockYaw);
            Popper.Pop(Boat.Visual.gameObject, 0f);
            AudioFX.I?.Tok();
            Hud.Toast("보트가 선착장으로 왔어요");
        }

        public bool BoatCanReach(PondDeposit d)
        {
            if (Boat == null || !Boat.Occupied || !Boat.Afloat || d == null || d.Empty) return false;
            Vector3 a = Boat.transform.position, b = d.transform.position;
            return new Vector2(a.x - b.x, a.z - b.z).magnitude < PondDeposit.Reach;
        }

        PondDeposit NearestReachableDeposit()
        {
            PondDeposit best = null;
            float bd = float.MaxValue;
            foreach (var d in World.Deposits)
            {
                if (d == null || !d.isActiveAndEnabled || !BoatCanReach(d)) continue;
                float dist = (d.transform.position - Boat.transform.position).sqrMagnitude;
                if (dist < bd) { bd = dist; best = d; }
            }
            return best;
        }

        PondDeposit NearestDeposit(Res type)
        {
            PondDeposit best = null;
            float bd = float.MaxValue;
            Vector3 from = Riding ? Ridden.transform.position : Robot.transform.position;
            foreach (var d in World.Deposits)
            {
                if (d == null || d.Empty || d.IsScreen || d.Type != type) continue;
                float dist = (d.transform.position - from).sqrMagnitude;
                if (dist < bd) { bd = dist; best = d; }
            }
            return best;
        }

        PondDeposit NearestAnyDeposit()
        {
            PondDeposit best = null;
            float bd = float.MaxValue;
            Vector3 from = Riding ? Ridden.transform.position : Robot.transform.position;
            foreach (var d in World.Deposits)
            {
                if (d == null || d.Empty) continue;
                float dist = (d.transform.position - from).sqrMagnitude;
                if (dist < bd) { bd = dist; best = d; }
            }
            return best;
        }

        public void Dredge(PondDeposit d)
        {
            if (Dredging || d == null) return;
            if (!Progress.Crafted.Contains("winch"))
            {
                AudioFX.I?.Deny();
                Hud.Toast("인양 집게가 있어야 해요 — 프린터에서 만들어요", true);
                return;
            }
            if (!BoatCanReach(d)) return;
            StartCoroutine(DredgeRoutine(d));
        }

        /// <summary>Claw goes down on its rope, grabs one item, comes back up; the item hops into the boat.</summary>
        IEnumerator DredgeRoutine(PondDeposit d)
        {
            Dredging = true;
            AudioFX.I?.Beep();
            Transform claw = Boat.Claw, rope = Boat.Rope;
            Vector3 restLocal = BoatMeshes.ArmTip + Vector3.down * 0.5f;
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / 1.1f);
                Vector3 rest = claw.parent.TransformPoint(restLocal);
                claw.position = Vector3.Lerp(rest, d.FloorPoint + Vector3.up * 0.5f, Mathf.SmoothStep(0f, 1f, t));
                SetRope(rope, claw);
                yield return null;
            }
            Fx.Burst(d.FloorPoint + Vector3.up * 0.6f, new Color(0.55f, 0.5f, 0.35f), new Color(0.85f, 0.95f, 1f), 14, 1.5f, 0.15f);
            AudioFX.I?.Tok();
            bool got = d.TakeOne();
            Res type = d.Type;
            bool screen = d.IsScreen;
            int left = d.Amount;
            t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / 1.0f);
                Vector3 rest = claw.parent.TransformPoint(restLocal);
                claw.position = Vector3.Lerp(d.FloorPoint + Vector3.up * 0.5f, rest, Mathf.SmoothStep(0f, 1f, t));
                SetRope(rope, claw);
                yield return null;
            }
            claw.localPosition = restLocal;
            SetRope(rope, claw);
            if (got)
            {
                if (screen)
                {
                    Progress.ScreenFound = true;
                    AudioFX.I?.Chime();
                    Hud.Toast("둥근 거름망을 건졌어요! 여과기에 쓸 수 있어요");
                }
                else
                {
                    if (type == Res.Amber) Progress.AmberDredged++;
                    var c = ResInfo.Color(type);
                    ItemFly.Launch(claw.position, Boat.transform, c, () => ReceiveFromPond(type));
                    Hud.Toast(ResInfo.Short(type) + " 1개 건졌어요" + (left > 0 ? " · 남은 " + left : ""));
                }
            }
            Dredging = false;
        }

        static void SetRope(Transform rope, Transform claw)
        {
            if (rope == null || claw == null) return;
            Vector3 d = claw.position - rope.position;
            float len = Mathf.Max(0.05f, d.magnitude);
            rope.rotation = Quaternion.FromToRotation(Vector3.down, d / len);
            rope.localScale = new Vector3(1f, len, 1f);
        }

        void ReceiveFromPond(Res r)
        {
            if (Boat != null && Boat.Cargo.Add(r, 1) > 0) { }
            else if (Bag.Add(r, 1) > 0) { }
            else Storage.Add(r, 1);
            PickupJuice(r);
            if (Hud.PanelOpen) Hud.RefreshPanel();
        }

        // ------------------------------------------------------------------ riding helpers
        void ResetDryVehicle() => haveDryVehicle = false;

        bool FindDismountPoint(CartVehicle c, out Vector3 p)
        {
            Vector3[] offs =
            {
                new Vector3(2.2f, 0, 0.5f), new Vector3(-2.2f, 0, 0.5f), new Vector3(0, 0, 3.4f), new Vector3(0, 0, -3.4f),
                new Vector3(3.0f, 0, -1.8f), new Vector3(-3.0f, 0, -1.8f), new Vector3(3.2f, 0, 2.4f), new Vector3(-3.2f, 0, 2.4f)
            };
            p = c.transform.position + Vector3.up * 0.3f;
            bool any = false;
            // pass 0: ground surfaces only (not on top of a machine); pass 1: any dry, flat surface (old behaviour)
            for (int pass = 0; pass < 2; pass++)
            foreach (var o in offs)
            {
                Vector3 side = c.transform.TransformPoint(o);
                if (!Physics.Raycast(side + Vector3.up * 6f, Vector3.down, out RaycastHit h, 15f, ~((1 << 8) | (1 << 2) | (1 << 9)), QueryTriggerInteraction.Ignore))
                    continue;
                Vector3 q = h.point + Vector3.up * 0.1f;
                if (!any) { p = q; any = true; }
                bool wet = World.IsWater(q.x, q.z) && h.point.y < World.WaterY + 0.05f;
                if (wet || h.normal.y < 0.6f) continue;
                if (pass == 0 && h.collider.gameObject.layer != 10) continue;
                p = q;
                return true;
            }
            return false;
        }

        /// <summary>The robot can't swim and the cart can't float: both are put back on the last dry spot.</summary>
        void TickWaterSafety()
        {
            if (!World.Z3DoorIsOpen && !Progress.EnteredZone3) return;
            if (Riding)
            {
                var v = Ridden;
                Vector3 p = v.transform.position;
                if (!v.IsBoat && World.IsDeepWater(p.x, p.z) && p.y < World.WaterY + 0.1f)
                {
                    if (haveDryVehicle)
                    {
                        v.SnapTo(lastDryVehicle + Vector3.up * 0.2f, lastDryVehicleYaw);
                        AudioFX.I?.Deny();
                        Hud.Toast("카트는 물에 못 들어가요 — 보트를 타요", true);
                    }
                }
                else if (!World.IsWater(p.x, p.z) && v.CC.isGrounded)
                {
                    lastDryVehicle = p; lastDryVehicleYaw = v.transform.eulerAngles.y; haveDryVehicle = true;
                }
                return;
            }
            Vector3 rp = Robot.transform.position;
            if (World.IsDeepWater(rp.x, rp.z) && rp.y < World.WaterY + 0.1f)
            {
                Vector3 back = haveDryRobot ? lastDryRobot : World.BoatDockSpot;
                Fx.Burst(rp + Vector3.up * 0.3f, new Color(0.75f, 0.9f, 1f), Color.white, 16, 2.5f, 0.15f);
                AudioFX.I?.Pop();
                Robot.Teleport(back + Vector3.up * 0.2f, Robot.Yaw);
                Hud.Toast("첨벙! 물은 보트로 건너요", true);
            }
            else if (Robot.CC.isGrounded && !World.IsWater(rp.x, rp.z) && World.InZ3(rp, 2f))
            {
                lastDryRobot = rp; haveDryRobot = true;
            }
        }

        // ------------------------------------------------------------------ zone flow
        void CheckZone3(Vector3 rp, float dt)
        {
            World.TickZ3(this, rp, dt);
            if (!Progress.Z3DoorOpen && World.Z3DoorIsOpen)
            {
                Progress.Z3DoorOpen = true;
                AudioFX.I?.Chime();
                Hud.Toast("Zone 3 문이 열렸어요");
                Cam.Widen(3.5f, 3f, 8f);
            }
            if (!warnedDoorBoat && Progress.SkylightRepaired && !Progress.Crafted.Contains("boat") && Vector3.Distance(rp, World.Z3Door) < 9f)
            {
                warnedDoorBoat = true;
                Hud.Toast("문 너머는 연못 — 나뭇잎 보트가 먼저예요");
            }
            if (!Progress.EnteredZone3 && World.Z3DoorIsOpen && World.InZ3(rp) && rp.y < 3f) EnterZone3();
            TickWaterSafety();
        }

        void EnterZone3()
        {
            if (Progress.EnteredZone3) return;
            Progress.EnteredZone3 = true;
            AudioFX.I?.Chime();
            Cam.Widen(5f, 6f, 10f);
            Hud.Toast("Zone 3 〈물뿌리개 연못〉 도착! 새 레시피 해금");
            if (Hud.PanelOpen) Hud.RefreshPanel();
        }

        public void OnStationFixed()
        {
            Progress.StationFixed = true;
            Hud.Toast("연못 충전소가 켜졌어요 — 여기서도 충전돼요");
        }

        public void OnClogCleared(ChannelClog c)
        {
            if (c.Index == 0) Progress.ClogA = true; else Progress.ClogB = true;
            AudioFX.I?.Pop();
            for (int k = 0; k < 2; k++)
            {
                if (CanReceive(Res.Scrap))
                {
                    ReserveReceive(Res.Scrap);
                    ItemFly.Launch(c.transform.position + Vector3.up * (1f + k * 0.3f), Robot.transform, ResInfo.Color(Res.Scrap), () => Receive(Res.Scrap));
                }
                else Storage.Add(Res.Scrap, 1);
            }
            Hud.Toast("찌꺼기를 빼냈어요 (고철 +2) · 이음매를 때워요");
        }

        public void OnSeamFixed(ChannelSeam s)
        {
            if (s.Index == 0) Progress.SeamA = true; else Progress.SeamB = true;
            if (Progress.ChannelsFixed >= 2)
            {
                World.FlowChannelsFilled(false);
                AudioFX.I?.Flow();
                Hud.Toast("깡통 수로에 물이 흘러요 — 자 수문에서 막혔어요");
            }
            else Hud.Toast("수로 " + Progress.ChannelsFixed + "/2 · 다음 깡통도 뚫어요");
        }

        public void OnFilterFixed()
        {
            Progress.FilterFixed = true;
            World.FlowFilterRunning(false);
            FlowSegmentDone(3, World.FlowBank3);
            Hud.Toast("여과기가 돌아요! 물길 3/4 · 북쪽 둑이 살아나요");
        }

        public void OnPumpRestored()
        {
            if (Progress.PumpRestored) return;
            Progress.PumpRestored = true;
            Cam.AddShake(0.35f);
            AudioFX.I?.Build();
            Hud.Toast("펌프가 다시 돌아요! 이제 메인 밸브를 열어요");
        }

        /// <summary>Hose tap, sluice, debris, drain cover, priming and the main valve all report here.</summary>
        public void OnFlowPart(FlowPart part, Target t)
        {
            switch (part)
            {
                case FlowPart.DrainCover:
                    Progress.DrainCleared = true;
                    Hud.Toast("배수구가 뚫렸어요 · 이제 새는 호스를 감아요");
                    break;
                case FlowPart.HosePatch:
                    Progress.HosePatched = true;
                    Hud.Toast("호스를 감았어요 · 물뿌리개 아래 수도꼭지를 [E]로 열어요");
                    break;
                case FlowPart.HoseTap:
                    Progress.HoseOpen = true;
                    World.FlowHoseOpen(false);
                    AudioFX.I?.Flow();
                    FlowSegmentDone(1, World.InletPit);
                    Hud.Toast("호스에서 물이 콸콸! 물길 1/4 · 서쪽 둑이 살아나요");
                    break;
                case FlowPart.Sluice:
                    Progress.SluiceOpen = true;
                    World.FlowSluiceOpen(false);
                    AudioFX.I?.Flow();
                    FlowSegmentDone(2, World.SluicePos);
                    Hud.Toast("수문이 열렸어요! 물길 2/4 · 동쪽 둑이 살아나요");
                    break;
                case FlowPart.Debris:
                {
                    Progress.DebrisCleared++;
                    Vector3 from = t.AimPoint;
                    if (CanReceive(Res.Scrap))
                    {
                        ReserveReceive(Res.Scrap);
                        ItemFly.Launch(from, Robot.transform, ResInfo.Color(Res.Scrap), () => Receive(Res.Scrap));
                    }
                    else Storage.Add(Res.Scrap, 1);
                    Hud.Toast(Progress.DebrisCleared >= 3 ? "흡입구가 깨끗해요! (고철 +1) · 이제 거름망" : "부유물 " + Progress.DebrisCleared + "/3 치웠어요 (고철 +1)");
                    break;
                }
                case FlowPart.Prime:
                    Progress.PumpPrimed = true;
                    AudioFX.I?.Chime();
                    Hud.Toast("마중물이 가득! 이제 펌프를 고쳐요");
                    break;
                case FlowPart.MainValve:
                    OnPondPurified();
                    break;
            }
            if (Hud.PanelOpen) Hud.RefreshPanel(false);
        }

        /// <summary>One flow segment done: a soft restore wave at the bank, a little chime and a short camera breath.</summary>
        void FlowSegmentDone(int n, Vector3 at)
        {
            AudioFX.I?.RestoreWave();
            Cam.Widen(2.5f, 3f, 6f);
            Fx.Burst(at + Vector3.up * 0.6f, new Color(0.7f, 0.9f, 0.55f), new Color(0.85f, 0.95f, 1f), 26, 3.2f, 0.2f, 1.1f, -0.05f);
        }

        void OnPondPurified()
        {
            if (Progress.PondPurified) return;
            Progress.PondPurified = true;
            World.FlowPondPurified(false);
            Cam.AddShake(0.6f);
            Cam.Widen(6f, 6f, 12f);
            AudioFX.I?.RestoreWave();
            AudioFX.I?.Chime();
            Fx.Burst(World.PumpIsland + Vector3.up * 2f, new Color(0.7f, 0.9f, 0.55f), new Color(0.85f, 0.95f, 1f), 40, 5f, 0.24f, 1.4f, -0.05f);
            Hud.Toast("메인 밸브 열림! 물길 4/4 · 연못이 맑아져요");
            StartCoroutine(PumpAftermath());
        }

        IEnumerator PumpAftermath()
        {
            yield return new WaitForSeconds(4.5f);
            Hud.Toast("상승기류가 깨어났어요 · 드론은 Zone 4에서");
        }

        void Zone3Needs(System.Action<Res, int> Need)
        {
            bool winch = Progress.Crafted.Contains("winch");
            if (!Progress.HosePatched) Need(Res.Scrap, 2);
            if (!Progress.SeamA) { Need(Res.Scrap, 1); Need(Res.Glass, 1); }
            if (!Progress.SeamB) { Need(Res.Scrap, 1); Need(Res.Glass, 1); }
            if (!Progress.FilterFixed) { Need(Res.Scrap, 2); Need(Res.Glass, 1); }
            int plates = Mathf.Max(0, (winch ? 0 : 2) + 5 - Available(Res.AlloyPlate));
            int motors = Mathf.Max(0, (winch ? 0 : 1) + 3 - Available(Res.PrecisionMotor));
            Need(Res.Scrap, plates * 3 + motors * 2);
            Need(Res.Copper, motors * 2);
            int bc = Mathf.Max(0, 1 - Available(Res.BioCell));
            Need(Res.Glass, bc * 2);
            Need(Res.Amber, bc * 2);
        }

        /// <summary>Objective text for the Zone 3 steps. Returns false for steps it does not handle.</summary>
        bool Zone3Objective(Progress.Step step, ref string text, ref string sub)
        {
            bool onBoat = Riding && Ridden.IsBoat;
            switch (step)
            {
                case Progress.Step.CraftBoat:
                {
                    var r = RecipeBook.Get("boat");
                    text = "프린터에서 나뭇잎 보트를 만드세요";
                    sub = MoreOr(r.Costs, "프린터에서 [E]");
                    GuideTo(r.Costs, Printer.I.AimPoint, "프린터");
                    return true;
                }
                case Progress.Step.EnterZone3:
                    text = "공구 창고 동쪽 문으로 Zone 3에 가세요";
                    sub = World.Z3DoorIsOpen ? "보트는 연못 선착장에서 부를 수 있어요" : "문 가까이 가면 열려요";
                    WaypointPos = World.Z3DoorIsOpen ? World.Z3SlipFoot + Vector3.up : World.Z3Door + Vector3.up * 2f;
                    WaypointName = World.Z3DoorIsOpen ? "연못 가는 길" : "Zone 3 문";
                    return true;
                case Progress.Step.FixStation:
                    text = "연못 충전소를 고치세요";
                    sub = MoreOr(World.Station.Costs, "수리 빔(3) · 건너뛰어도 돼요");
                    GuideTo(World.Station.Costs, World.Station.AimPoint, "충전소");
                    return true;
                case Progress.Step.ClearDrain:
                    text = "① 호스 · 배수구 덮개 치우기";
                    sub = "자석(1)을 길게 · 서쪽 둑 물가";
                    WaypointPos = World.DrainCover.AimPoint; WaypointName = "배수구 거름망";
                    return true;
                case Progress.Step.PatchHose:
                    text = "① 호스 · 새는 호스 감기";
                    sub = MoreOr(World.HoseSplit.Costs, "수리 빔(3)");
                    GuideTo(World.HoseSplit.Costs, World.HoseSplit.AimPoint, "새는 호스");
                    return true;
                case Progress.Step.OpenTap:
                    text = "① 호스 · 수도꼭지 열기";
                    sub = "[E] 수도꼭지 돌리기";
                    WaypointPos = World.HoseTap.AimPoint; WaypointName = "수도꼭지";
                    return true;
                case Progress.Step.OpenSluice:
                    text = "② 깡통 수로 · 자 수문 열기";
                    sub = "[E] 수문 크랭크 돌리기";
                    WaypointPos = World.Sluice.AimPoint; WaypointName = "자 수문";
                    return true;
                case Progress.Step.ClearDebris:
                {
                    text = "③ 여과기 · 떠 있는 쓰레기 치우기 (" + Progress.DebrisCleared + "/3)";
                    sub = "물가에서 자석(1) · 고철을 줘요";
                    FlowMagnetJunk next = null; float bd = float.MaxValue;
                    foreach (var d in World.Debris)
                        if (d != null && !d.Done) { float dd = (d.transform.position - Robot.transform.position).sqrMagnitude; if (dd < bd) { bd = dd; next = d; } }
                    if (next != null) { WaypointPos = next.AimPoint; WaypointName = "부유물"; }
                    return true;
                }
                case Progress.Step.PrimePump:
                {
                    text = "④ 펌프 · 마중물 붓기";
                    bool onIsland = Vector3.Distance(Robot.transform.position, World.PumpIsland) < 7f && !Riding;
                    if (Tank.Amount < 4.8f) { sub = "물 " + Tank.Whole + "/5 · 섬의 빗물 깡통에서 자석(1)"; WaypointPos = World.IslandCup.AimPoint; WaypointName = "빗물 깡통"; }
                    else { sub = onIsland ? "깔때기에 물뿌리개(2)" : "보트로 펌프 섬 · 깔때기에 물뿌리개(2)"; WaypointPos = World.Funnel.AimPoint; WaypointName = "마중물 깔때기"; }
                    return true;
                }
                case Progress.Step.OpenMainValve:
                    text = "④ 펌프 · 메인 밸브 열기";
                    sub = "[E] 메인 밸브 열기 · 연못 정화";
                    WaypointPos = World.MainValve.AimPoint; WaypointName = "메인 밸브";
                    return true;
                case Progress.Step.CraftWinch:
                {
                    var r = RecipeBook.Get("winch");
                    text = "③ 여과기 · 인양 집게 만들기";
                    sub = MoreOr(r.Costs, "프린터에서 [E]");
                    GuideTo(r.Costs, Printer.I.AimPoint, "프린터");
                    return true;
                }
                case Progress.Step.FindScreen:
                {
                    text = "③ 여과기 · 바닥의 거름망 건지기";
                    PondDeposit scr = null;
                    foreach (var d in World.Deposits) if (d != null && d.IsScreen && !d.Empty) scr = d;
                    var dep = scr != null ? scr : NearestAnyDeposit();
                    Vector3 rp0 = Robot.transform.position;
                    bool boatFar = Boat != null && Vector3.Distance(Boat.transform.position, rp0) > 14f && Vector3.Distance(Boat.transform.position, World.BoatDockSpot) > 6f;
                    if (onBoat) { sub = "둥근 부표 옆에서 [E] 집게"; if (dep != null) { WaypointPos = dep.AimPoint; WaypointName = "둥근 부표"; } }
                    else if (boatFar) { sub = "선착장 기둥에서 [E] 보트 부르기"; WaypointPos = World.Dock.AimPoint; WaypointName = "선착장"; }
                    else { sub = "보트를 타고 둥근 부표로"; if (Boat != null) { WaypointPos = Boat.transform.position + Vector3.up * 2f; WaypointName = "보트"; } }
                    return true;
                }
                case Progress.Step.ClearChannels:
                {
                    text = "② 깡통 수로 · 물뿌리개 수로 뚫기 (" + Progress.ChannelsFixed + "/2)";
                    int i = !Progress.SeamA ? 0 : 1;
                    bool clogDone = i == 0 ? Progress.ClogA : Progress.ClogB;
                    if (!clogDone)
                    {
                        sub = "입구 찌꺼기 · 자석(1)";
                        WaypointPos = World.Clogs[i].AimPoint; WaypointName = "막힌 입구";
                    }
                    else
                    {
                        sub = MoreOr(World.Seams[i].Costs, "새는 이음매 · 수리 빔(3)");
                        GuideTo(World.Seams[i].Costs, World.Seams[i].AimPoint, "이음매");
                    }
                    return true;
                }
                case Progress.Step.FixFilter:
                    text = "③ 여과기 · 거름망 끼우고 고치기";
                    sub = MoreOr(World.Filter.Costs, "수리 빔(3)");
                    GuideTo(World.Filter.Costs, World.Filter.AimPoint, "여과기");
                    return true;
                case Progress.Step.PumpParts:
                {
                    int pl = Mathf.Max(0, 5 - Available(Res.AlloyPlate)), mo = Mathf.Max(0, 3 - Available(Res.PrecisionMotor)), bc = Mathf.Max(0, 1 - Available(Res.BioCell));
                    text = "④ 펌프 · 펌프 부품 준비";
                    var parts = new List<string>();
                    if (pl > 0) parts.Add("판금 " + pl);
                    if (mo > 0) parts.Add("모터 " + mo);
                    if (bc > 0) parts.Add("바이오셀 " + bc);
                    sub = string.Join(" · ", parts) + " · 가공기에서 [E]";
                    if (bc > 0 && Available(Res.Amber) < 2) GuideTo(RecipeBook.Get("biocell").Costs, Processor.I != null ? Processor.I.AimPoint : World.Z3Pump.AimPoint, "부품 가공기");
                    else if (Processor.I != null) GuideTo(pl > 0 ? RecipeBook.Get("alloy").Costs : mo > 0 ? RecipeBook.Get("motor").Costs : RecipeBook.Get("biocell").Costs, Processor.I.AimPoint, "부품 가공기");
                    return true;
                }
                case Progress.Step.RepairPump:
                    text = "④ 펌프 · 워터 펌프 고치기";
                    sub = MoreOr(World.Z3Pump.Costs, onBoat ? "섬에 내려서 수리 빔(3)" : "수리 빔(3)");
                    GuideTo(World.Z3Pump.Costs, World.Z3Pump.AimPoint, "워터 펌프");
                    return true;
            }
            return false;
        }
    }
}
