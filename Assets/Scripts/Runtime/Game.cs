using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>Owns the game state, the Zone 1 flow and the per-frame loop.</summary>
    public partial class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        public enum State { Title, Play, PowerSave }
        public State Mode = State.Title;

        public SlotInventory Bag = new SlotInventory(Tuning.BaseSlots, Tuning.StackSize);
        public ResBag Storage = new ResBag();
        public WaterTank Tank = new WaterTank(Tuning.BaseWaterTank);
        public Battery Battery = new Battery(Tuning.BaseBattery);
        public Progress Progress = new Progress();
        public CartVehicle Cart;
        public RobotController Robot;
        public MultiTool Tool;
        public OrbitCam Cam;
        public Camera Camera;
        public Hud Hud;
        public World World;
        public AudioFX Audio;
        public StoryLore Story;
        public bool Charging;
        public float CartMotor;
        public float MagnetSpeed = 1f;
        public bool Riding => Ridden != null;
        public Target InteractTarget { get; private set; }
        public string PlacementPrompt => placement != null ? "좌클릭: 설치    우클릭: 취소" : null;
        public Vector3? WaypointPos { get; private set; }
        public string WaypointName { get; private set; }
        public bool DebugFire;
        public string LastObjective = "";
        public int RefillCount;
        public Vector2 DebugMove;
        public bool Paused;

        Placement placement;
        readonly Dictionary<Res, int> pending = new Dictionary<Res, int>();
        float powerT, restoreCheckT, gradeT, gradeTarget;
        bool warnedLow, warnedCrit, capture;
        float supplyT;
        int popSoundBudget;
        Transform plantsRoot;
        Progress.Step lastStep = (Progress.Step)(-1);

        // ------------------------------------------------------------------ creation
        public static Game Create()
        {
            var go = new GameObject("Game");
            var g = go.AddComponent<Game>();
            I = g;
            g.Build();
            return g;
        }

        void Build()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera = camGo.AddComponent<Camera>();
            Camera.fieldOfView = 55f;
            Camera.nearClipPlane = 0.1f;
            Camera.farClipPlane = 450f;
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.backgroundColor = new Color(0.8f, 0.85f, 0.88f);
            camGo.AddComponent<AudioListener>();
            Cam = camGo.AddComponent<OrbitCam>();
            UrpSetup.SetupCamera(Camera);
            UrpSetup.CreateVolume(transform);

            Audio = AudioFX.Create(transform);
            World = World.Build(transform);
            World.Valve.Repaired += OnFountainRepaired;
            World.Skylight.Repaired += OnSkylightRepaired;
            plantsRoot = World.Plants;
            Robot = RobotController.Create(transform, World.BasePad.transform.position + Vector3.up * 0.4f);
            Robot.Yaw = 40f;
            Tool = MultiTool.Create(Robot.Model, Camera);
            Cam.Target = Robot.transform;
            Cam.Yaw = 40f;
            Hud = Hud.Create(transform);
            Hud.ShowTitle(true);
            Story = StoryLore.Create(this);
            UrpSetup.SetRestoreGrade(0f);
            Audio.SetMusicStage(0);
            UpdateCursor();
        }

        void Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-mossshots")
                {
                    capture = true;
                    StartCoroutine(CaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mosscircle")
                {
                    capture = true;
                    StartCoroutine(CircleCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossoptions")
                {
                    capture = true;
                    StartCoroutine(OptionsCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossz1z2")
                {
                    capture = true;
                    StartCoroutine(Z1Z2CaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossz3")
                {
                    capture = true;
                    StartCoroutine(Z3CaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossdiscuss")
                {
                    capture = true;
                    StartCoroutine(DiscussCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossz2art")
                {
                    capture = true;
                    StartCoroutine(Z2ArtCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossz1art")
                {
                    capture = true;
                    StartCoroutine(Z1ArtCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mosscraftui")
                {
                    capture = true;
                    StartCoroutine(CraftUiCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossrobot")
                {
                    capture = true;
                    StartCoroutine(RobotCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossreqplay")
                {
                    capture = true;
                    StartCoroutine(ReqPlayCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossbugfix4")
                {
                    capture = true;
                    StartCoroutine(Bugfix4CaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossui6")
                {
                    capture = true;
                    StartCoroutine(Ui6CaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mosstool")
                {
                    capture = true;
                    StartCoroutine(ToolCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossz3flow")
                {
                    capture = true;
                    StartCoroutine(Z3FlowCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossz3flowart")
                {
                    capture = true;
                    StartCoroutine(Z3FlowArtRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossreqplayz3")
                {
                    capture = true;
                    rpZ3Mode = true;
                    StartCoroutine(ReqPlayCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mossstory")
                {
                    capture = true;
                    StartCoroutine(StoryCaptureRoutine(args[i + 1]));
                }
                else if (args[i] == "-mosshold")
                {
                    capture = true;
                    StartCoroutine(HoldCaptureRoutine(args[i + 1]));
                }
        }

        // ------------------------------------------------------------------ inventory API
        int Pending(Res r) => pending.TryGetValue(r, out int v) ? v : 0;

        bool CartNear => Cart != null && Vector3.Distance(Cart.transform.position, Robot.transform.position) < 7f;

        public bool CanReceive(Res r)
        {
            int space = Bag.SpaceFor(r) - Pending(r);
            if (space > 0) return true;
            int over = Mathf.Max(0, Pending(r) - Bag.SpaceFor(r));
            if (CartNear && Cart.Cargo.SpaceFor(r) - over > 0) return true;
            return BoatNear && Boat.Cargo.SpaceFor(r) - over > 0;
        }

        public void ReserveReceive(Res r) => pending[r] = Pending(r) + 1;

        public void Receive(Res r)
        {
            pending[r] = Mathf.Max(0, Pending(r) - 1);
            string dest = "배낭";
            if (Bag.Add(r, 1) == 0)
            {
                if (CartNear && Cart.Cargo.Add(r, 1) > 0) dest = "카트";
                else if (BoatNear && Boat.Cargo.Add(r, 1) > 0) dest = "보트";
                else if (Cart != null && Cart.Cargo.Add(r, 1) > 0) dest = "카트";
                else { Storage.Add(r, 1); dest = "보관함"; } // never lose an item
            }
            Hud.PickupToast(r, dest);
            PickupJuice(r);
            if (Hud.PanelOpen) Hud.RefreshPanel();
        }

        /// <summary>Pickup feedback: per-resource sound, a tiny sparkle at the robot and a "+1" flying into the bag line.</summary>
        public void PickupJuice(Res r)
        {
            AudioFX.I?.Pickup(r);
            if (Robot == null) return;
            Vector3 head = (Riding ? Ridden.transform.position + Vector3.up * 1.2f : Robot.transform.position) + Vector3.up * 1.5f;
            Fx.Burst(head, ResInfo.Color(r), Color.white, 5, 1.1f, 0.07f, 0.35f, -0.1f);
            Hud.FlyNumber(r, head + Vector3.up * 0.4f);
        }

        // ------------------------------------------------------------------ ambient sfx: battery-low tick, Zone 3 water bed
        float batTickT;
        void TickSfx(float dt)
        {
            var a = AudioFX.I; if (a == null) return;
            float f = Battery.Fraction;
            if (Mode == State.Play && f < 0.2f && !Charging)
            {
                batTickT -= dt;
                if (batTickT <= 0f) { bool crit = f < 0.1f; batTickT = crit ? 1.3f : 2.4f; a.BatteryTick(crit); }
            }
            else batTickT = 0.6f;
            Vector3 rp = Riding ? Ridden.transform.position : Robot.transform.position;
            float w = 0f;
            if (World.InZ3(rp, 2f))
            {
                w = 0.07f + 0.025f * Progress.FlowSegments + (Progress.PondPurified ? 0.03f : 0f);
                if (Riding && Ridden.IsBoat) w += 0.08f;
            }
            a.SetWaterAmbience(w);
        }

        SlotInventory BoatCargo => Boat != null ? Boat.Cargo : null;
        public int Available(Res r) => Crafting.Available(r, Storage, Bag, Cart != null ? Cart.Cargo : null, Tank, BoatCargo);
        public List<Cost> Missing(Cost[] c) => Crafting.Missing(c, Storage, Bag, Cart != null ? Cart.Cargo : null, Tank, BoatCargo);
        public bool Pay(Cost[] c) => Crafting.Pay(c, Storage, Bag, Cart != null ? Cart.Cargo : null, Tank, BoatCargo);

        void Refund(Cost[] costs)
        {
            foreach (var c in costs)
            {
                if (c.Type == Res.Water) Tank.Add(c.Amount);
                else Storage.Add(c.Type, c.Amount);
            }
        }

        public bool NearPrinter => Printer.I != null && Vector3.Distance(Robot.transform.position, Printer.I.transform.position) < 5.5f;
        public bool NearProcessor => Processor.I != null && Vector3.Distance(Robot.transform.position, Processor.I.transform.position) < 5.5f;
        /// <summary>The crafting panel shows the 부품 가공기 recipes when the robot stands at the processor (and not at the printer).</summary>
        /// <summary>Which machine the craft panel shows: set when E is pressed on one; with Tab, the closer one.</summary>
        public bool PanelAtProcessor { get; private set; }
        public void OpenCraftPanel(bool processor)
        {
            PanelAtProcessor = processor && Processor.I != null;
            Hud.OpenPanel(true);
        }
        void ChoosePanelMachine()
        {
            if (!NearProcessor) { PanelAtProcessor = false; return; }
            if (!NearPrinter) { PanelAtProcessor = true; return; }
            Vector3 rp = Robot.transform.position;
            PanelAtProcessor = Vector3.Distance(rp, Processor.I.transform.position) < Vector3.Distance(rp, Printer.I.transform.position);
        }
        public bool RecipeUnlocked(Recipe r) => RecipeBook.Open(r, Progress);

        // ------------------------------------------------------------------ crafting
        public void TryCraft(Recipe r)
        {
            if (!RecipeUnlocked(r)) return;
            bool part = r.Kind == RecipeKind.Part;
            if (part) { if (!NearProcessor || Processor.I.Busy) return; }
            else if (!Progress.PrinterRepaired || !NearPrinter || Printer.I.Busy) return;
            if (r.OneShot && Progress.Crafted.Contains(r.Id)) return;
            if (!Progress.Has(r.NeedsFlag)) return;
            if (r.Id == "cartbed" && Cart == null) return;
            if (!Pay(r.Costs))
            {
                AudioFX.I?.Deny();
                return;
            }
            Hud.OpenPanel(false);
            AudioFX.I?.CraftStart();
            if (part)
            {
                Hud.Toast("「" + r.Name + "」 가공 중…");
                Processor.I.StartJob(r.PrintTime, () => FinishCraft(r));
            }
            else
            {
                Hud.Toast("「" + r.Name + "」 출력 중…");
                Printer.I.StartJob(r.PrintTime, () => FinishCraft(r));
            }
        }

        void FinishCraft(Recipe r)
        {
            Hud.ClearToast("「" + r.Name + "」");   // the "출력 중… / 가공 중…" toast is stale now
            AudioFX.I?.CraftDone();
            {
                Transform m = r.Kind == RecipeKind.Part && Processor.I != null ? Processor.I.transform : Printer.I != null ? Printer.I.transform : null;
                if (m != null) Fx.Burst(m.position + Vector3.up * 1.6f, Pal.Cream, new Color(1f, 0.92f, 0.6f), 10, 1.6f, 0.12f, 0.6f, -0.05f);
            }
            switch (r.Kind)
            {
                case RecipeKind.Upgrade:
                    ApplyUpgrade(r.Id);
                    Progress.Crafted.Add(r.Id);
                    Hud.Toast(r.Name + " 완료! " + r.Desc);
                    break;
                case RecipeKind.Part:
                    Storage.Add(RecipeBook.Product(r), 1);
                    Hud.Toast(r.Name + " 1개 완성! 거점 보관함에 넣었어요");
                    if (Hud.PanelOpen) Hud.RefreshPanel();
                    break;
                case RecipeKind.Module:
                    ApplyUpgrade(r.Id);
                    Progress.Crafted.Add(r.Id);
                    Hud.Toast(r.Name + " 완료! " + r.Desc);
                    break;
                case RecipeKind.Vehicle:
                    Progress.Crafted.Add(r.Id);
                    if (r.Id == "boat")
                    {
                        SpawnBoat(World.PrinterFront + Printer.I.transform.forward * 3.2f - Printer.I.transform.right * 2.2f);
                        Hud.Toast("나뭇잎 보트 완성! 연못 선착장에서도 부를 수 있어요");
                        if (Hud.PanelOpen) Hud.RefreshPanel();
                        break;
                    }
                    SpawnCart(World.PrinterFront + Printer.I.transform.right * 1.5f);
                    Hud.Toast("태엽 화물 카트 완성! E로 타 보세요");
                    break;
                default:
                    if (Mode != State.Play) { Refund(r.Costs); return; }
                    placement = Placement.Begin(r, Camera, p => { Hud.ClearToast("설치할 곳을 정하세요"); PlaceMachine(r.Id, p); placement = null; Progress.Crafted.Add(r.Id); },
                        () => { Hud.ClearToast("설치할 곳을 정하세요"); Refund(r.Costs); placement = null; Hud.Toast("설치를 취소했어요 (재료 반환)"); });
                    Hud.Toast("설치할 곳을 정하세요 (좌클릭 설치 / 우클릭 취소)");
                    break;
            }
        }

        void ApplyUpgrade(string id)
        {
            switch (id)
            {
                case "bag1": Bag.SetSlotCount(8); break;
                case "bat1": Battery.SetCapacity(180f); break;
                case "tank": Tank.SetCapacity(25); break;
                case "magnet": MagnetSpeed = 2f; break;
                case "bag2": Bag.SetSlotCount(12); break;
                case "cartbed": if (Cart != null) Cart.Cargo.SetSlotCount(16); break;
                case "bat2": Battery.SetCapacity(300f); break;
                case "winch": if (Boat != null) Boat.SetWinch(true); break;
            }
        }

        public void PlaceMachine(string id, Vector3 p)
        {
            AudioFX.I?.Place();
            Fx.Burst(p + Vector3.up * 0.5f, Pal.Cream, Pal.StoneLight, 16, 2.5f, 0.2f);
            switch (id)
            {
                case "sprinkler":
                    var s = Sprinkler.Create(World.Machines, p);
                    Popper.Pop(s.gameObject, 0f);
                    if (World.OnUpperLevel(p)) { Hud.Toast("창고 바닥은 시멘트라 풀이 자라지 않아요"); break; }
                    RestoreWave(p, Tuning.SprinklerRadius, Tuning.SprinklerSpread, false);
                    if (!Progress.SprinklerPlaced)
                    {
                        Progress.SprinklerPlaced = true;
                        Audio.SetMusicStage(1);
                        Hud.Toast("첫 복원! 반경 8m가 초록으로 물들어요");
                    }
                    else Hud.Toast("자동 스프링클러 설치 완료!");
                    break;
                case "pad":
                    var pad = ChargePoint.CreatePad(World.Machines, p, false);
                    Popper.Pop(pad.gameObject, 0f);
                    Hud.Toast("태양광 충전 패드 설치 완료!");
                    break;
                case "beacon":
                    var b = ChargePoint.CreateBeacon(World.Machines, p);
                    Popper.Pop(b.gameObject, 0f);
                    Hud.Toast("야외 충전 비콘 설치 완료!");
                    break;
                case "dew":
                    var d = DewCollector.Create(World.Machines, p);
                    Popper.Pop(d.gameObject, 0f);
                    Hud.Toast("빗물 집수기 설치 완료!");
                    break;
                case "processor":
                    Vector3 face = Robot.transform.position - p; face.y = 0f;
                    var pr = Processor.Create(World.Machines, p, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward));
                    Popper.Pop(pr.gameObject, 0f);
                    Progress.ProcessorPlaced = true;
                    Hud.Toast("부품 가공기 설치 완료! 가공기 앞에서 E로 판금·모터를 만들어요");
                    break;
            }
        }

        void SpawnCart(Vector3 p)
        {
            if (Cart != null) return;
            p.y = World.Ground.Height(p.x, p.z) + 0.3f;
            Cart = CartVehicle.Create(World.Machines, p, Printer.I.transform.eulerAngles.y + 90f);
            Popper.Pop(Cart.Visual.gameObject, 0f);
            Progress.CartBuilt = true;
        }

        // ------------------------------------------------------------------ restoration
        void RestoreWave(Vector3 center, float radius, float duration, bool zoneWide)
        {
            var grid = World.Ground.Grid;
            var tiles = grid.Schedule(center, radius, duration, Time.time);
            var rng = new Rng((int)(center.x * 31 + center.z * 17 + Time.frameCount));
            popSoundBudget = zoneWide ? 30 : 14;
            AudioFX.I?.RestoreWave();
            for (int k = 0; k < 8; k++)
            {
                float ang = k * Mathf.PI / 4f;
                Vector3 pp = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * Mathf.Min(radius, 6f) * 0.45f;
                pp.y = World.Ground.Height(pp.x, pp.z) + 0.3f;
                Fx.Burst(pp, new Color(0.7f, 0.9f, 0.55f), new Color(1f, 0.97f, 0.82f), 6, 1.3f, 0.14f, 0.8f, -0.05f);
            }
            foreach (var t in tiles)
            {
                Vector2 tc = grid.TileCenter(t.x, t.y);
                float delay = grid.StartTime(t.x, t.y) - Time.time + 0.15f;
                int count = zoneWide ? (rng.Chance(0.75f) ? 1 : 0) + (rng.Chance(0.2f) ? 1 : 0) : 2 + (rng.Chance(0.5f) ? 1 : 0);
                for (int k = 0; k < count; k++)
                {
                    float x = tc.x + rng.R(-0.95f, 0.95f), z = tc.y + rng.R(-0.95f, 0.95f);
                    if (Blocked(x, z)) continue;
                    float roll = rng.F();
                    int kind = roll < (zoneWide ? 0.62f : 0.5f) ? 0 : roll < (zoneWide ? 0.82f : 0.8f) ? 1 : roll < 0.95f ? 2 : 3;
                    var p = new Vector3(x, World.Ground.Height(x, z) - 0.03f, z);
                    var go = FoliageKit.Spawn(plantsRoot, p, kind, rng.I(0, 12), rng.R(0.8f, 1.25f) * (kind == 0 ? 1.2f : 1f), rng.R(0, 360));
                    bool sound = kind != 0 && popSoundBudget > 0 && rng.Chance(0.35f);
                    if (sound) popSoundBudget--;
                    Popper.Pop(go, delay + rng.R(0f, 0.25f), sound);
                }
            }
            AudioFX.I?.Chime();
            foreach (var r in Restorable.All)
            {
                if (r.Started) continue;
                float d = Vector2.Distance(new Vector2(r.transform.position.x, r.transform.position.z), new Vector2(center.x, center.z));
                if (d <= radius + 4f) r.Begin(radius <= 0 ? 0 : Mathf.Clamp01(d / radius) * duration);
            }
        }

        bool Blocked(float x, float z)
        {
            if (World.Ground == null) return true;
            if (World.InRampArea(x, z, 1f)) return true;
            if (!World.InZ1(x, z, -0.8f)) return true;
            float y = World.Ground.Height(x, z);
            if (Physics.CheckSphere(new Vector3(x, y + 0.7f, z), 0.55f, 1 | (1 << 8), QueryTriggerInteraction.Ignore)) return true;
            if (Vector2.Distance(new Vector2(x, z), new Vector2(World.ShelterPos.x, World.ShelterPos.z + 1f)) < 3.3f) return true;
            if (Mathf.Abs(x) < 7.3f && z > -6.8f && z < 6.4f) return true; // paved base tiles
            return false;
        }

        public void OnPrinterRepaired()
        {
            Progress.PrinterRepaired = true;
            Hud.Toast("프린터 수리 완료! [E]로 열기");
        }

        void OnFountainRepaired()
        {
            if (Progress.FountainRestored) return;
            if (World.Valve != null) World.Valve.Done = true;
            Progress.FountainRestored = true;
            World.ActivateFountain(false);
            Hud.Toast("분수대가 다시 솟아올라요!");
            Cam.AddShake(2f);
            StartCoroutine(FountainSequence());
        }

        IEnumerator FountainSequence()
        {
            yield return new WaitForSeconds(1.2f);
            RestoreWave(World.FountainPos, 100f, 10f, true);
            Audio.SetMusicStage(2);
            gradeTarget = 1f;
            yield return new WaitForSeconds(3f);
            World.RevealRewards();
            Hud.Toast("숨은 자원이 드러났어요 · 카트 해금");
        }

        void OnSkylightRepaired()
        {
            if (Progress.SkylightRepaired) return;
            Progress.SkylightRepaired = true;
            World.ActivateSkylight(false);
            Cam.AddShake(1.5f);
            Cam.Widen(5f, 5f, 12f);
            AudioFX.I?.Chime();
            Hud.Toast("천창이 열렸어요! 햇빛이 쏟아져요");
            StartCoroutine(SunReachesGarden());
        }

        /// <summary>Skylight light spills down over the shelf: late small blooms for half-cared big pots, the tree grows.</summary>
        IEnumerator SunReachesGarden()
        {
            yield return new WaitForSeconds(2.5f);
            int late = World.GardenSunEvent();
            if (late > 0) Hud.Toast("햇빛에 큰 화분 " + late + "개가 작게 피었어요");
            treeT = 0f;
        }

        void EnterZone2()
        {
            if (Progress.EnteredZone2) return;
            Progress.EnteredZone2 = true;
            Progress.ReachedExit = true;
            AudioFX.I?.Chime();
            FirstZone2Look();
            Hud.Toast("Zone 2 〈공구 창고〉 도착! 가공기 레시피 해금");
            if (Hud.PanelOpen) Hud.RefreshPanel();
        }

        void CheckZone2(Vector3 rp)
        {
            if (!Progress.EnteredZone2 && (World.PastRampTop(rp) || World.InZ2(rp))) EnterZone2();
        }

        /// <summary>The cart drives itself back to the ramp foot (from the sign), so a cart left up in Zone 2 is never lost.</summary>
        public void RecallCart(Vector3 near)
        {
            if (Cart == null || Riding) return;
            Vector3 p = new Vector3(near.x, World.Ground.Height(near.x, near.z) + 0.4f, near.z);
            Cart.SnapTo(p, World.RampYaw);
            Popper.Pop(Cart.Visual.gameObject, 0f);
            AudioFX.I?.Tok();
            Hud.Toast("카트가 내려왔어요");
        }

        /// <summary>
        /// Anti soft-lock: if what is left in the world plus what the player owns can no longer pay for the
        /// remaining required steps (e.g. everything went into optional machines), a small parts heap appears.
        /// Never triggers in a normal run.
        /// </summary>
        void EnsureSupply()
        {
            var need = new Dictionary<Res, int>();
            void Need(Res r, int n) { if (n > 0) need[r] = (need.TryGetValue(r, out int v) ? v : 0) + n; }
            int zone = 1;
            if (!Progress.CartBuilt)
            {
                if (!Progress.PrinterRepaired) Need(Res.Scrap, 2);
                if (!Progress.SprinklerPlaced) { Need(Res.Scrap, 3); Need(Res.Glass, 2); }
                if (!Progress.ReflectorFixed) { Need(Res.Scrap, 2); Need(Res.Glass, 1); }
                if (!Progress.FountainRestored) { Need(Res.Scrap, 6); Need(Res.Glass, 2); Need(Res.Seed, 3); }
                Need(Res.Scrap, 10); Need(Res.Glass, 4); Need(Res.Seed, 2);
            }
            else if (Progress.EnteredZone2 && !Progress.SkylightRepaired)
            {
                zone = 2;
                if (!Progress.FuseMid) { Need(Res.Scrap, 2); Need(Res.Glass, 1); }
                if (!Progress.FuseBack) { Need(Res.Scrap, 2); Need(Res.Glass, 1); }
                if (!Progress.Crafted.Contains("processor")) { Need(Res.Scrap, 6); Need(Res.Glass, 3); Need(Res.Copper, 2); }
                int plates = Mathf.Max(0, (Progress.ChainOiled ? 3 : 4) - Available(Res.AlloyPlate)), motors = Mathf.Max(0, 2 - Available(Res.PrecisionMotor));
                Need(Res.Scrap, plates * 3 + motors * 2);
                Need(Res.Copper, motors * 2);
                Need(Res.Glass, 6);
            }
            else if (Progress.SkylightRepaired && !Progress.Crafted.Contains("boat"))
            {
                zone = 2;
                int plates = Mathf.Max(0, 4 - Available(Res.AlloyPlate)), motors = Mathf.Max(0, 2 - Available(Res.PrecisionMotor));
                Need(Res.Scrap, plates * 3 + motors * 2);
                Need(Res.Copper, motors * 2);
                Need(Res.Glass, 4);
            }
            else if (Progress.EnteredZone3 && !Progress.PondPurified)
            {
                zone = 3;
                Zone3Needs(Need);
            }
            if (need.Count == 0) return;
            var left = new Dictionary<Res, int>();
            foreach (var t in Target.All)
                if (t is ResourceNode n && !n.Infinite && n.Amount > 0) left[n.Type] = (left.TryGetValue(n.Type, out int v) ? v : 0) + n.Amount;
            int openPots = 0;
            foreach (var pot in World.Pots) if (!pot.Done) openPots += pot.Big ? 2 : 1;
            // parts still hidden behind the crane / rolling shelf come out on the required path: count them as left
            if (!World.CraneDown) { left[Res.Copper] = (left.TryGetValue(Res.Copper, out int c1) ? c1 : 0) + 3; left[Res.Scrap] = (left.TryGetValue(Res.Scrap, out int s1) ? s1 : 0) + 2; }
            if (!World.ShelfOpen) { left[Res.Copper] = (left.TryGetValue(Res.Copper, out int c2) ? c2 : 0) + 3; left[Res.Glass] = (left.TryGetValue(Res.Glass, out int g2) ? g2 : 0) + 1; }
            foreach (var dp in World.Deposits)
                if (dp != null && !dp.IsScreen && dp.Amount > 0) left[dp.Type] = (left.TryGetValue(dp.Type, out int dv) ? dv : 0) + dp.Amount;
            foreach (var kv in need)
            {
                int have = Available(kv.Key) + (left.TryGetValue(kv.Key, out int l) ? l : 0) + (kv.Key == Res.Seed ? openPots : 0) + Pending(kv.Key);
                if (have >= kv.Value) continue;
                World.SpawnRefill(kv.Key, kv.Value - have + 2, zone);
                RefillCount++;
                Debug.Log("[MossBot] refill " + kv.Key + " x" + (kv.Value - have + 2) + " zone=" + zone);
                Hud.Toast("구석에서 " + ResInfo.Short(kv.Key) + " 더미를 발견했어요!");
            }
        }

        // ------------------------------------------------------------------ riding
        public void ToggleRide(CartVehicle c) => ToggleRide(c, false);

        public void ToggleRide(CartVehicle c, bool force)
        {
            if (c == null) return;
            if (!c.Occupied)
            {
                if (Riding) return;
                ResetDryVehicle();
                Tool.StopAll();
                c.Occupied = true;
                Robot.Riding = true;
                Robot.CC.enabled = false;
                Robot.transform.SetParent(c.Seat, false);
                Robot.transform.localPosition = Vector3.zero;
                Robot.transform.localRotation = Quaternion.identity;
                Cam.Target = c.transform;
                Cam.Height = 2.2f;
                Cam.Distance = Mathf.Max(Cam.Distance, 9f);
                Cam.Shoulder = 0f;
                AudioFX.I?.Boot();
            }
            else
            {
                // step off onto dry ground only (right side first, then left / front / back)
                if (!FindDismountPoint(c, out Vector3 p) && !force)
                {
                    AudioFX.I?.Deny();
                    Hud.Toast("물 위에서는 내릴 수 없어요 — 물가로 가요", true);
                    return;
                }
                c.Occupied = false;
                Robot.transform.SetParent(transform, true);
                Robot.Riding = false;
                Robot.Teleport(p, c.transform.eulerAngles.y);
                Cam.Target = Robot.transform;
                Cam.Height = 1.35f;
                Cam.Distance = 6f;
                Cam.Shoulder = 0.95f;
            }
        }

        // ------------------------------------------------------------------ UI state
        public void UpdateCursor()
        {
            bool free = Mode == State.Title || Hud == null || Hud.PanelOpen || Hud.PauseOpen || Hud.EndOpen || (Story != null && Story.Ui != null && Story.Ui.JournalOpen);
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
            InputWrap.Enabled = !free;
        }

        public void SetPaused(bool p)
        {
            Paused = p;
            Hud.ShowPause(p);
            Time.timeScale = p ? 0f : 1f;
            UpdateCursor();
        }

        public void CloseEnd()
        {
            Hud.ShowEnd(false, "");
            UpdateCursor();
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void StartPlay()
        {
            Mode = State.Play;
            Hud.ShowTitle(false);
            UpdateCursor();
            Cam.Yaw = Robot.Yaw;
            Cam.Pitch = 14f;
            Cam.Distance = 6f;
            Cam.Snap();
            AudioFX.I?.Boot();
            Hud.Toast("삐-빅! 모스봇 기동 완료");
        }

        // ------------------------------------------------------------------ main loop
        void Update()
        {
            float dt = Time.deltaTime;
            if (Input.GetKeyDown(KeyCode.F11))
                Screen.fullScreenMode = Screen.fullScreenMode == FullScreenMode.Windowed ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;

            Hud.Tick(this, dt);
            if (Story != null) Story.Ui.Tick(this, dt);
            if (World != null && Camera != null) World.TickMood(Camera.transform.position, dt);
            if (capture && Mode == State.Title) { TitleCamera(dt); return; }

            if (Mode == State.Title)
            {
                TitleCamera(dt);
                if (InputWrap.AnyStart && !capture) StartPlay();
                return;
            }

            HandleMenus();
            if (Paused) return;
            TickSfx(dt);

            // grading after the zone restoration
            gradeT = Mathf.MoveTowards(gradeT, gradeTarget, dt / 8f);
            UrpSetup.SetRestoreGrade(gradeT);

            restoreCheckT -= dt;
            if (restoreCheckT <= 0f)
            {
                restoreCheckT = 0.5f;
                {
                    // the pill shows the zone the player is in: Z1 = restored ground, Z2/Z3 = repairs done there
                    Vector3 rpos = Riding ? Ridden.transform.position : Robot.transform.position;
                    if (World.OnUpperLevel(rpos))
                    {
                        int n = (Progress.FuseMid ? 1 : 0) + (Progress.FuseBack ? 1 : 0) + (Progress.ProcessorPlaced ? 1 : 0) + (Progress.SkylightRepaired ? 1 : 0)
                            + (Progress.WorkbenchFixed ? 1 : 0) + (Progress.CraneLowered ? 1 : 0) + (Progress.ShelfMoved ? 1 : 0) + (Progress.ChainOiled ? 1 : 0);
                        Hud.SetRestore(n / 8f, "창고 ");
                    }
                    else if (World.InZ3(rpos, 2f))
                    {
                        Hud.SetRestore(Progress.PondTasksDone / (float)Progress.PondTasks, "연못 ");
                    }
                    else Hud.SetRestore(World.Ground.Grid.RestoredFraction);
                }
            }

            if (Mode == State.PowerSave) { TickPowerSave(dt); return; }

            bool uiBlocked = Hud.PanelOpen || Hud.PauseOpen || Hud.EndOpen || (Story != null && Story.Ui.JournalOpen);
            if (!uiBlocked)
            {
                Cam.TickInput(InputWrap.Look, InputWrap.Zoom);
                if (InputWrap.ToolKey > 0) Tool.SetMode(InputWrap.ToolKey);
                int cyc = InputWrap.ToolCycle;
                if (cyc != 0 && placement == null) Tool.Cycle(cyc);
            }

            float drain = 0f;
            Vector2 move = uiBlocked ? Vector2.zero : InputWrap.Move;
            if (DebugMove.sqrMagnitude > 0f) move = DebugMove;
            if (Riding)
            {
                var veh = Ridden;
                veh.Drive(Dredging ? Vector2.zero : move, InputWrap.JumpHeld || Dredging, dt);
                CartMotor = Mathf.Lerp(CartMotor, veh.Speed01, dt * 4f);
                Robot.Model.Animate(0f, true, dt, false);
                Tool.StopAll();
                AudioFX.I?.SetLoops(false, false, false, Charging, CartMotor);
            }
            else
            {
                CartMotor = Mathf.Lerp(CartMotor, 0f, dt * 4f);
                bool fire = (InputWrap.Fire || DebugFire) && placement == null && !uiBlocked;
                bool dash = InputWrap.Dash && move.sqrMagnitude > 0.01f;
                Robot.Tick(move, Cam.Yaw, InputWrap.Jump, dash, fire || placement != null, dt);
                drain += Tool.Tick(fire, dt, true);
                if (dash) drain += Tuning.DashDrain;
            }
            if (!posed) Cam.TickFollow(dt);

            // battery
            Charging = false;
            Vector3 rp = Riding ? Ridden.transform.position : Robot.transform.position;
            foreach (var cp in ChargePoint.All)
                if (cp.InRange(rp)) { Battery.Fill(cp.Rate * dt); Charging = true; break; }
            if (!Charging) Battery.Drain(drain * dt);
            Robot.Model.SetBattery(Battery.Fraction, Charging);
            Robot.Model.SetWater(Tank.Fraction);
            BatteryWarnings();
            if (Battery.Empty && !Charging) BeginPowerSave();

            AutoUnload(rp);
            // Safety: valve marked repaired (including a hot-reload of an in-progress play)
            // must still turn the fountain on, even if the Repaired callback was not hooked.
            if (World != null && World.Valve != null && World.Valve.Done && !Progress.FountainRestored)
                OnFountainRepaired();
            CheckZone2(rp);
            CheckZone3(rp, dt);
            supplyT -= dt;
            if (supplyT <= 0f) { supplyT = 4f; EnsureSupply(); }
            UpdateInteract();
            UpdateObjective();
            TickTree(dt);
        }

        void HandleMenus()
        {
            // story journal (J): Esc / J close it before anything else
            if (Story != null && Story.Ui.JournalOpen)
            {
                if (InputWrap.Pause || InputWrap.Journal) Story.Ui.ShowJournal(false);
                return;
            }
            if (InputWrap.Journal && Story != null && !Paused && !Hud.PanelOpen && !Hud.PauseOpen && !Hud.EndOpen && placement == null)
            {
                Story.Ui.ShowJournal(true);
                return;
            }
            if (InputWrap.Pause)
            {
                if (Hud.EndOpen) CloseEnd();
                else if (Hud.PanelOpen) Hud.OpenPanel(false);
                else if (placement != null) { /* RMB cancels; Esc pauses */ SetPaused(!Paused); }
                else SetPaused(!Paused);
            }
            if (Paused) return;
            if (InputWrap.Inventory && placement == null && Mode == State.Play && !Hud.EndOpen)
            {
                if (!Hud.PanelOpen) ChoosePanelMachine();
                Hud.OpenPanel(!Hud.PanelOpen);
            }
            if (InputWrap.Help) Hud.ShowHelp(!Hud.HelpOpen);
            if (Hud.PanelOpen && Time.frameCount % 15 == 0) Hud.RefreshPanel(false);
        }

        void TitleCamera(float dt)
        {
            float t = Time.time * 0.035f;
            Vector3 center = new Vector3(0f, 2.5f, 7f);
            Vector3 pos = center + new Vector3(Mathf.Sin(t) * 20f, 9f + Mathf.Sin(t * 0.7f) * 1.5f, -Mathf.Cos(t) * 20f);
            Camera.transform.position = pos;
            Camera.transform.rotation = Quaternion.LookRotation(center - pos + Vector3.up * 1.5f);
            Robot.Model.Animate(0f, true, dt, false);
            Robot.Model.SetBattery(1f, true);
        }

        void BatteryWarnings()
        {
            float f = Battery.Fraction;
            if (f > Tuning.LowBattery + 0.05f) { warnedLow = false; warnedCrit = false; }
            if (!warnedLow && f <= Tuning.LowBattery && !Charging)
            {
                warnedLow = true;
                AudioFX.I?.Beep();
                Hud.Toast("배터리 부족! 충전 패드로 돌아가거나 야외 충전 비콘을 만들어요", true);
            }
            if (!warnedCrit && f <= Tuning.CriticalBattery && !Charging)
            {
                warnedCrit = true;
                AudioFX.I?.Beep();
                UrpSetup.SetVignetteBoost(0.12f);
            }
            if (f > Tuning.CriticalBattery) UrpSetup.SetVignetteBoost(0f);
        }

        void BeginPowerSave()
        {
            if (Mode == State.PowerSave) return;
            Mode = State.PowerSave;
            powerT = 0f;
            Tool.StopAll();
            if (placement != null) { Destroy(placement.gameObject); placement = null; }
            AudioFX.I?.PowerDown();
            Hud.OpenPanel(false);
            Hud.Toast("배터리 방전 — 절전 모드. 가장 가까운 충전 패드로 귀환해요", true);
        }

        void TickPowerSave(float dt)
        {
            powerT += dt;
            Robot.Model.Sleep = Mathf.Clamp01(powerT / 1f);
            Robot.Model.Animate(0f, true, dt, false);
            Robot.Model.SetBattery(0f, false);
            Cam.TickFollow(dt);
            if (powerT < 1.4f) Hud.FadeAlpha = 0f;
            else if (powerT < 2.2f) Hud.FadeAlpha = (powerT - 1.4f) / 0.8f;
            else if (powerT < 2.6f)
            {
                Hud.FadeAlpha = 1f;
                if (Riding) ToggleRide(Ridden, true);
                var cp = ChargePoint.Nearest(Robot.transform.position) ?? World.BasePad;
                Vector3 p = cp.transform.position + Vector3.up * 0.35f;
                Robot.Teleport(p, Robot.Yaw);
                Battery.SetFraction(0.25f);
                Cam.Snap();
            }
            else if (powerT < 3.4f)
            {
                Hud.FadeAlpha = 1f - (powerT - 2.6f) / 0.8f;
                Robot.Model.Sleep = 1f - (powerT - 2.6f) / 0.8f;
            }
            else
            {
                Hud.FadeAlpha = 0f;
                Robot.Model.Sleep = 0f;
                Mode = State.Play;
                AudioFX.I?.Boot();
                Hud.Toast("충전 패드에서 깨어났어요. 아이템은 그대로예요!");
            }
        }

        void AutoUnload(Vector3 rp)
        {
            var pad = World.BasePad.transform.position;
            if (Vector3.Distance(rp, pad) > Tuning.UnloadRadius) return;
            var tally = new Dictionary<Res, int>();
            void Tally(SlotInventory inv) { foreach (var sl in inv.Slots) tally[sl.Type] = (tally.TryGetValue(sl.Type, out int v0) ? v0 : 0) + sl.Count; }
            bool cartIn = Cart != null && Vector3.Distance(Cart.transform.position, pad) < Tuning.UnloadRadius + 3f;
            bool boatIn = Boat != null && Vector3.Distance(Boat.transform.position, pad) < Tuning.UnloadRadius + 3f;
            Tally(Bag);
            if (cartIn) Tally(Cart.Cargo);
            if (boatIn) Tally(Boat.Cargo);
            int moved = Bag.DumpInto(Storage);
            if (cartIn) moved += Cart.Cargo.DumpInto(Storage);
            if (boatIn) moved += Boat.Cargo.DumpInto(Storage);
            if (moved > 0)
            {
                var msg = new System.Text.StringBuilder("보관함에 옮겼어요 · ");
                int listed = 0, rest = 0;
                foreach (var kv in tally)
                {
                    if (listed < 3) { if (listed > 0) msg.Append("  "); msg.Append(ResInfo.Short(kv.Key)).Append(" +").Append(kv.Value); listed++; }
                    else rest += kv.Value;
                }
                if (rest > 0) msg.Append("  외 ").Append(rest).Append("개");
                Hud.Toast(msg.ToString());
                AudioFX.I?.Tok();
                if (Hud.PanelOpen) Hud.RefreshPanel();
            }
        }

        void UpdateInteract()
        {
            InteractTarget = null;
            if (Riding)
            {
                InteractTarget = Ridden;
                var dep = Ridden.IsBoat ? NearestReachableDeposit() : null;
                if (dep != null) InteractTarget = dep;
            }
            else
            {
                Vector3 rp = Robot.transform.position;
                float best = float.MaxValue;
                var aimed = Tool.Aimed;
                foreach (var t in Target.All)
                {
                    if (t == null || t.InteractPrompt == null) continue;
                    var col = t.GetComponent<Collider>();
                    Vector3 cpnt = col != null && col.enabled && !col.isTrigger ? col.ClosestPoint(rp + Vector3.up * 0.5f) : t.transform.position;
                    float d = Vector2.Distance(new Vector2(cpnt.x, cpnt.z), new Vector2(rp.x, rp.z));
                    if (d > t.InteractRadius) continue;
                    if (t == aimed) d -= 2f;
                    if (d < best) { best = d; InteractTarget = t; }
                }
            }
            // story objects answer E only when no machine / cart prompt is up
            if (Story != null) Story.Tick(this, Time.deltaTime, InteractTarget == null && !Riding && placement == null);
            if (InteractTarget != null && InputWrap.Interact && placement == null) InteractTarget.Interact();
        }

        void UpdateObjective()
        {
            bool sprinklerInHand = placement != null && placement.Recipe != null && placement.Recipe.Id == "sprinkler";
            bool processorPending = (placement != null && placement.Recipe != null && placement.Recipe.Id == "processor") ||
                                    Progress.Crafted.Contains("processor") || (Printer.I != null && Printer.I.Busy && Available(Res.Copper) < 2 && Progress.EnteredZone2);
            if (!Progress.VisitedCanyon && Vector3.Distance(Robot.transform.position, World.CanyonPos) < 13f) Progress.VisitedCanyon = true;
            int platesEff = Available(Res.AlloyPlate) + (Progress.ChainOiled && !Progress.SkylightRepaired ? 1 : 0);
            var step = Progress.Current(Available(Res.Scrap), Tank.Whole, sprinklerInHand || (Printer.I != null && Printer.I.Busy && !Progress.SprinklerPlaced),
                Available(Res.Copper), processorPending, platesEff, Available(Res.PrecisionMotor), Available(Res.BioCell));
            string text = "", sub = "";
            WaypointPos = null;
            WaypointName = "";
            switch (step)
            {
                case Progress.Step.CollectScrap:
                    text = "주변 나사를 모으세요";
                    sub = Available(Res.Scrap) < 2 ? "고철 " + (2 - Available(Res.Scrap)) + "개 더 · 자석(1)" : "";
                    var n = NearestNode(Res.Scrap);
                    if (n != null) { WaypointPos = n.AimPoint; WaypointName = "고철"; }
                    break;
                case Progress.Step.RepairPrinter:
                    text = "고장난 3D 프린터를 고치세요";
                    sub = "수리 빔(3)";
                    WaypointPos = Printer.I.AimPoint; WaypointName = "프린터";
                    break;
                case Progress.Step.GetWater:
                    text = "물웅덩이에서 이슬을 모으세요";
                    sub = "자석(1)으로 흡입";
                    WaypointPos = World.Puddle.transform.position + Vector3.up; WaypointName = "물웅덩이";
                    break;
                case Progress.Step.CraftSprinkler:
                    text = "자동 스프링클러를 만들어 설치하세요";
                    sub = placement != null ? "평평한 땅에 좌클릭" : MoreOr(RecipeBook.Get("sprinkler").Costs, "프린터에서 [E]");
                    if (placement == null) GuideTo(RecipeBook.Get("sprinkler").Costs, Printer.I.AimPoint, "프린터");
                    break;
                case Progress.Step.TendPot:
                {
                    var pot = NextPotToTend(false);
                    if (pot == null || pot.Stage == 0) { text = "마른 화분에 물을 주세요"; sub = "물 분사(2) → 돌보기 → 꽃 깨우기"; }
                    else
                    {
                        text = pot.Care == PotCare.Soil ? "딱딱한 흙을 골라 주세요" : pot.Care == PotCare.Prune ? "마른 가지를 쳐 주세요" : "그늘진 잎을 치워 주세요";
                        sub = pot.Care == PotCare.Shade ? "[E]" : "수리 빔(3)";
                    }
                    if (pot != null) { WaypointPos = pot.AimPoint + Vector3.up; WaypointName = pot.Big ? "큰 화분" : "작은 화분"; }
                    break;
                }
                case Progress.Step.FindMirror:
                {
                    text = "협곡에서 거울 조각을 찾으세요";
                    sub = "반사판을 고칠 조각이에요";
                    bool near = World.Mirror != null && Vector3.Distance(Robot.transform.position, World.Mirror.transform.position) < 18f;
                    if (near) { WaypointPos = World.Mirror.AimPoint + Vector3.up; WaypointName = "반짝이는 것"; }
                    else { WaypointPos = World.CanyonPos + Vector3.up * 2f; WaypointName = "토분 협곡"; }
                    break;
                }
                case Progress.Step.FixReflector:
                    text = "햇빛 반사판을 고치세요";
                    sub = MoreOr(World.Reflector.Costs, "수리 빔(3)");
                    GuideTo(World.Reflector.Costs, World.Reflector.AimPoint, "반사판");
                    break;
                case Progress.Step.WakePot:
                {
                    var ready = NextPotToTend(true);
                    if (ready != null)
                    {
                        text = "새싹 화분의 꽃을 깨우세요";
                        sub = "[E]";
                        WaypointPos = ready.AimPoint + Vector3.up; WaypointName = "새싹 화분";
                    }
                    else
                    {
                        var pot = NextPotToTend(false);
                        text = "작은 화분을 돌봐 주세요";
                        sub = "반사판 빛은 작은 화분에 닿아요";
                        if (pot != null) { WaypointPos = pot.AimPoint + Vector3.up; WaypointName = "작은 화분"; }
                    }
                    break;
                }
                case Progress.Step.RestoreFountain:
                    text = "미니 돌 분수대의 밸브를 수리하세요";
                    sub = MoreOr(RecipeBook.FountainValve, "수리 빔(3)");
                    GuideTo(RecipeBook.FountainValve, World.Valve.AimPoint, "분수대 밸브");
                    break;
                case Progress.Step.CraftCart:
                    text = "태엽 화물 카트를 제작하세요";
                    sub = MoreOr(RecipeBook.Get("cart").Costs, "프린터에서 [E]");
                    GuideTo(RecipeBook.Get("cart").Costs, Printer.I.AimPoint, "프린터");
                    break;
                case Progress.Step.ClimbSlope:
                    text = "카트를 타고 자갈 경사로를 오르세요";
                    sub = Riding ? "W 전진 · Space 브레이크" : "카트에서 [E]";
                    if (Riding) { WaypointPos = World.RampTopPoint; WaypointName = "공구 창고 입구"; }
                    else if (Cart != null) { WaypointPos = Cart.transform.position + Vector3.up * 2f; WaypointName = "카트"; }
                    break;
                case Progress.Step.LightSections:
                {
                    var fb = !Progress.FuseMid ? World.FuseMidBox : World.FuseBackBox;
                    text = "어두운 창고에 불을 켜세요 (" + Progress.SectionsLit + "/2)";
                    sub = MoreOr(fb.Costs, "퓨즈함에 수리 빔(3)");
                    GuideTo(fb.Costs, fb.AimPoint, !Progress.FuseMid ? "가운데 퓨즈함" : "안쪽 퓨즈함");
                    break;
                }
                case Progress.Step.CollectCopper:
                {
                    int c = Mathf.Max(0, 2 - Available(Res.Copper));
                    text = "구리 코일을 찾으세요";
                    sub = "구리 " + c + "개 더 · 크레인, 작업대 서랍, 선반 뒤";
                    if (!World.CraneDown && Progress.FuseMid) { WaypointPos = World.CraneCtl.AimPoint; WaypointName = "크레인 조작반"; }
                    else
                    {
                        var cu = NearestNode(Res.Copper);
                        if (cu != null) { WaypointPos = cu.AimPoint; WaypointName = "구리 코일"; }
                    }
                    break;
                }
                case Progress.Step.BuildProcessor:
                    text = "거점 프린터에서 부품 가공기를 만드세요";
                    sub = placement != null ? "평평한 땅에 좌클릭" : MoreOr(RecipeBook.Get("processor").Costs, "프린터에서 [E]");
                    if (placement == null) GuideTo(RecipeBook.Get("processor").Costs, Printer.I.AimPoint, "프린터");
                    break;
                case Progress.Step.MakeParts:
                {
                    int platesNeed = Progress.ChainOiled ? 3 : 4;
                    int pl = Mathf.Max(0, platesNeed - Available(Res.AlloyPlate)), mo = Mathf.Max(0, 2 - Available(Res.PrecisionMotor));
                    text = "가공기로 판금과 모터를 만드세요";
                    sub = (pl > 0 ? "판금 " + pl + "개 더" : "") + (pl > 0 && mo > 0 ? " · " : "") + (mo > 0 ? "모터 " + mo + "개 더" : "") + " · 가공기에서 [E]";
                    if (!Progress.ChainOiled) sub += " · 기름통이 있으면 판금 1개 덜";
                    Cost[] next = pl > 0 ? RecipeBook.Get("alloy").Costs : RecipeBook.Get("motor").Costs;
                    if (Processor.I != null) GuideTo(next, Processor.I.AimPoint, "부품 가공기");
                    break;
                }
                case Progress.Step.RepairSkylight:
                    text = "천창 톱니바퀴를 고치세요";
                    sub = MoreOr(World.Skylight.Costs, "수리 빔(3)");
                    GuideTo(World.Skylight.Costs, World.Skylight.AimPoint, "천창 톱니바퀴");
                    break;
                default:
                    if (!Zone3Objective(step, ref text, ref sub))
                    {
                        text = "물뿌리개 연못이 살아났어요!";
                        sub = "상승기류는 Zone 4에서 — 아직 잠겨 있어요";
                    }
                    break;
            }
            // a cart left up in the warehouse can be called down at the ramp sign
            if (Progress.EnteredZone2 && Cart != null && !Riding && !World.OnUpperLevel(Robot.transform.position) &&
                World.OnUpperLevel(Cart.transform.position) && step != Progress.Step.BuildProcessor && step != Progress.Step.MakeParts)
                sub += (sub.Length > 0 ? " · " : "") + "카트는 표지판에서 [E]";
            LastObjective = text;
            Hud.SetObjective(text, sub);
            if (step != lastStep)
            {
                if ((int)lastStep >= 0 && step != Progress.Step.Done) AudioFX.I?.Toast();
                if (lastStep == Progress.Step.RepairSkylight && step != Progress.Step.RepairSkylight) Hud.Toast("Zone 2 천창 복원 완료!");
                if (step == Progress.Step.Done && (int)lastStep >= 0) Hud.Toast("Zone 3 물뿌리개 연못 정화 완료!");
                lastStep = step;
            }
        }

        string MoreOr(Cost[] costs, string ready)
        {
            string m = MoreText(costs);
            return m.Length > 0 ? m : ready;
        }

        /// <summary>"고철 3/6  유리 2/2 …" for a cost list.</summary>
        string Need(Cost[] costs)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in costs)
            {
                if (sb.Length > 0) sb.Append("  ");
                sb.Append(ResInfo.Short(c.Type)).Append(' ').Append(Mathf.Min(c.Amount, Available(c.Type))).Append('/').Append(c.Amount);
            }
            return sb.ToString();
        }

        /// <summary>Waypoint to the goal when affordable, otherwise to the nearest node of the first missing item.</summary>
        void GuideTo(Cost[] costs, Vector3 goal, string goalName)
        {
            foreach (var m in Missing(costs))
            {
                if (m.Type == Res.Water)
                {
                    var pud = Progress.EnteredZone3 && World.InZ3(Robot.transform.position, 2f) ? World.Z3Puddle : World.Puddle;
                    WaypointPos = pud.transform.position + Vector3.up; WaypointName = "물웅덩이"; return;
                }
                if (m.Type == Res.Amber)
                {
                    var dep = NearestDeposit(Res.Amber);
                    if (dep != null) { WaypointPos = dep.AimPoint; WaypointName = "호박 수지 부표"; return; }
                }
                var node = NearestNode(m.Type);
                if (node != null) { WaypointPos = node.AimPoint; WaypointName = ResInfo.Short(m.Type); return; }
                if (m.Type == Res.Seed)
                    foreach (var pot in World.Pots)
                        if (!pot.Done) { WaypointPos = pot.AimPoint; WaypointName = "마른 화분"; return; }
                if (m.Type == Res.AlloyPlate || m.Type == Res.PrecisionMotor || m.Type == Res.BioCell)
                    if (Processor.I != null) { WaypointPos = Processor.I.AimPoint; WaypointName = "부품 가공기"; return; }
            }
            WaypointPos = goal; WaypointName = goalName;
        }

        ResourceNode NearestNode(Res r)
        {
            ResourceNode best = null;
            float bd = float.MaxValue;
            foreach (var t in Target.All)
            {
                if (t is ResourceNode n && n.Type == r && n.Amount > 0)
                {
                    float d = Vector3.Distance(n.transform.position, Robot.transform.position);
                    if (d < bd) { bd = d; best = n; }
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ debug helpers (capture mode)
        public void DebugGive(Res r, int n)
        {
            if (r == Res.Water) Tank.Add(n);
            else Storage.Add(r, n);
        }

        public void DebugRepairPrinter()
        {
            if (Progress.PrinterRepaired) return;
            Printer.I.ForceRepaired();
            Progress.PrinterRepaired = true;
        }

        public void DebugRestoreFountain()
        {
            World.Valve.Done = true;
            OnFountainRepaired();
        }

        // ------------------------------------------------------------------ screenshots (-mossshots <dir>)
        RenderTexture shotRT;
        bool posed;

        IEnumerator Shot(string dir, string name)
        {
            yield return null;
            yield return null;
            string path = System.IO.Path.Combine(dir, name + ".png");
            try
            {
                Canvas.ForceUpdateCanvases();
                Camera.Render();
                var old = RenderTexture.active;
                RenderTexture.active = shotRT;
                var tex = new Texture2D(shotRT.width, shotRT.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, shotRT.width, shotRT.height), 0, 0);
                tex.Apply();
                RenderTexture.active = old;
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                Destroy(tex);
                Debug.Log("[MossBot] capture " + path);
            }
            catch (System.Exception e) { Debug.LogError("[MossBot] capture failed " + name + ": " + e); }
            yield return null;
        }

        void PoseCam(Vector3 pos, Vector3 look)
        {
            Cam.enabled = false;
            posed = true;
            Camera.transform.position = pos;
            Camera.transform.rotation = Quaternion.LookRotation(look - pos);
        }

        IEnumerator HoldPose(Vector3 pos, Vector3 look, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                PoseCam(pos, look);
                t += Time.deltaTime;
                yield return null;
            }
            PoseCam(pos, look);
        }

        IEnumerator CaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            yield return new WaitForSeconds(2.5f);
            yield return Shot(dir, "01_title");

            // start playing, early dusty state at the base
            Mode = State.Play;
            Hud.ShowTitle(false);
            Robot.Teleport(World.BasePad.transform.position + Vector3.up * 0.35f, 35f);
            Cam.enabled = true; posed = false;
            Cam.Yaw = 25f;
            Cam.Pitch = 12f;
            Cam.Distance = 6.5f;
            Cam.Snap();
            yield return new WaitForSeconds(1.5f);
            Cam.enabled = false;
            yield return Shot(dir, "02_base_start");

            // canyon view
            Robot.Teleport(World.CanyonPos + new Vector3(4f, 0.5f, -10f), -20f);
            yield return HoldPose(World.CanyonPos + new Vector3(10f, 5.5f, -19f), World.CanyonPos + new Vector3(-3f, 3f, 2f), 1.2f);
            yield return Shot(dir, "03_canyon");

            // magnet beam on a scrap node
            var node = NearestNodeTo(Res.Scrap, World.CanyonPos);
            if (node != null)
            {
                Vector3 np = node.transform.position;
                Vector3 from = np + new Vector3(2.6f, 0, -2.6f);
                from.y = World.Ground.Height(from.x, from.z) + 0.3f;
                float yaw = Quaternion.LookRotation(np - from).eulerAngles.y;
                Robot.Teleport(from, yaw);
                Tool.SetMode(1);
                Cam.enabled = true; posed = false;
                Cam.Yaw = yaw;
                Cam.Pitch = 18f;
                Cam.Distance = 4.2f;
                Cam.Snap();
                DebugFire = true;
                float t = 0f;
                while (t < 1.4f) { Cam.Yaw = yaw; t += Time.deltaTime; yield return null; }
                yield return Shot(dir, "04_magnet");
                DebugFire = false;
                Tool.StopAll();
            }

            // first sprinkler near the base
            DebugRepairPrinter();
            Robot.Teleport(World.BasePad.transform.position + new Vector3(-1.5f, 0.35f, -2f), 40f);
            Vector3 sp = World.GroundPoint(-4.5f, -9.5f);
            PlaceMachine("sprinkler", sp);
            Progress.Crafted.Add("sprinkler");
            yield return HoldPose(new Vector3(7f, 7.5f, 6f), new Vector3(-3.5f, 0f, -8f), 4.5f);
            yield return Shot(dir, "05_sprinkler");

            // dry pots bloom + fountain restoration
            foreach (var p in World.Pots) p.Bloom(true);
            Progress.Bloomed = World.Pots.Count;
            DebugRestoreFountain();
            Vector3 f = World.FountainPos;
            yield return HoldPose(f + new Vector3(13f, 8f, 13f), f + new Vector3(0, 1.5f, 0), 11f);
            yield return Shot(dir, "06_fountain_restored");
            yield return HoldPose(new Vector3(-30f, 26f, 30f), new Vector3(8f, 4f, -24f), 1.2f);
            yield return Shot(dir, "07_zone_overview");

            // cart on the gravel slope with the toolbox beyond
            SpawnCart(World.PrinterFront + Printer.I.transform.right * 1.5f);
            float rx = 24f;
            Cart.SnapTo(World.RampWorld(rx - 14f, 0f, World.RampHeightAt(rx - 14f) + 0.6f), World.RampYaw);
            ToggleRide(Cart);
            Cart.Cargo.Add(Res.Scrap, 5);
            Cart.Cargo.Add(Res.Glass, 3);
            Cart.Cargo.Add(Res.Seed, 2);
            yield return HoldPose(World.RampWorld(2f, -12.5f, 6.5f), World.RampWorld(18f, 1.5f, 7f), 1.5f);
            yield return Shot(dir, "08_cart_slope");

            // backpack / crafting panel
            ToggleRide(Cart);
            Robot.Teleport(World.PrinterFront, Printer.I.transform.eulerAngles.y + 180f);
            Bag.Add(Res.Scrap, 4);
            Bag.Add(Res.Glass, 3);
            Bag.Add(Res.Seed, 2);
            DebugGive(Res.Water, 6);
            Cam.enabled = true; posed = false;
            Cam.Snap();
            yield return new WaitForSeconds(0.5f);
            Hud.OpenPanel(true);
            yield return new WaitForSeconds(0.5f);
            yield return Shot(dir, "09_panel");
            Hud.OpenPanel(false);

            Debug.Log("[MossBot] capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }

        Vector3 FloorAt(float x, float z)
        {
            if (Physics.Raycast(new Vector3(x, 30f, z), Vector3.down, out RaycastHit h, 60f, ~((1 << 8) | (1 << 2) | (1 << 9)), QueryTriggerInteraction.Ignore))
                return h.point;
            return World.GroundPoint(x, z);
        }

        /// <summary>-mosscircle DIR: round-greenhouse Zone 1 check: reachability audit, blocker walk tests, overview + POI shots, cart climb.</summary>
        IEnumerator CircleCaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(false);
            yield return new WaitForSeconds(2.5f);
            log.AppendLine(ReachAudit());
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), log.ToString());

            float fov = Camera.fieldOfView;
            Transform roof = null;
            foreach (Transform t in World.Props_) if (t.name == "Roof") roof = t;
            bool fog = RenderSettings.fog;
            // top-down (roof hidden / visible) and high orbits
            RenderSettings.fog = false;
            Camera.fieldOfView = 55f;
            if (roof) roof.gameObject.SetActive(false);
            yield return HoldPose(World.TreeC + new Vector3(0, 178f, -0.5f), World.TreeC, 0.8f);
            yield return Shot(dir, "01_topdown");
            if (roof) roof.gameObject.SetActive(true);
            yield return HoldPose(World.TreeC + new Vector3(0, 178f, -0.5f), World.TreeC, 0.4f);
            yield return Shot(dir, "02_topdown_roof");
            RenderSettings.fog = fog;
            Camera.fieldOfView = 50f;
            yield return HoldPose(World.Polar(-6f, 80f, 34f), World.TreeC + Vector3.up * 12f, 0.6f);
            yield return Shot(dir, "03_high_north");
            yield return HoldPose(World.Polar(52f, 79f, 30f), World.Polar(-12f, 38f, 4f), 0.6f);
            yield return Shot(dir, "04_high_east");
            yield return HoldPose(World.Polar(-34f, 79f, 28f), World.Polar(30f, 40f, 4f), 0.6f);
            yield return Shot(dir, "05_high_west");

            // POI close-ups
            Camera.fieldOfView = 50f;
            Robot.Teleport(World.BasePad.transform.position + new Vector3(-3f, 0.4f, -3f), 200f);
            yield return HoldPose(new Vector3(8f, 7.5f, -12f), new Vector3(-1f, 1f, 2f), 0.8f);
            yield return Shot(dir, "A_base");
            yield return HoldPose(World.CanyonPos + new Vector3(9f, 26f, -14f), World.CanyonPos + new Vector3(-1f, 0f, 1f), 0.8f);
            yield return Shot(dir, "B_canyon");
            yield return HoldPose(World.ShelterPos + new Vector3(-9f, 7f, 12f), World.ShelterPos + new Vector3(2f, 1.5f, -2f), 0.8f);
            yield return Shot(dir, "C_shelter");
            yield return HoldPose(World.FountainPos + new Vector3(10f, 7f, 10f), World.FountainPos + new Vector3(0, 1.5f, 0), 0.8f);
            yield return Shot(dir, "D_fountain");
            yield return HoldPose(World.RampWorld(-14f, -13f, 8f), World.RampWorld(14f, 2f, 5f), 0.8f);
            yield return Shot(dir, "E_ramp");
            yield return HoldPose(World.Polar(-22f, 48f, 7f), World.Polar(-42f, 62f, 4f), 0.8f);
            yield return Shot(dir, "W_wall");
            yield return HoldPose(World.Polar(36f, 68f, 17f), World.Polar(82f, 64f, 1f), 0.8f);
            yield return Shot(dir, "Z2_boundary");
            Camera.fieldOfView = fov;

            // play camera: the tree in the middle from A, C, D
            Hud.SetHudVisible(true);
            var spots = new[] { ("P_A_tree", World.BasePad.transform.position + new Vector3(0f, 0.4f, -4f)), ("P_C_tree", World.ShelterPos + new Vector3(-6f, 0.4f, 8f)), ("P_D_tree", World.FountainPos + new Vector3(4f, 0.4f, 7f)), ("P_B_tree", World.CanyonPos + new Vector3(10f, 0.4f, -8f)) };
            foreach (var (name, p0) in spots)
            {
                Vector3 p = World.GroundPoint(p0.x, p0.z) + Vector3.up * 0.3f;
                float yaw = Quaternion.LookRotation(new Vector3(World.TreeC.x - p.x, 0, World.TreeC.z - p.z)).eulerAngles.y;
                Robot.Teleport(p, yaw);
                Cam.enabled = true; posed = false;
                Cam.Yaw = yaw; Cam.Pitch = -5f; Cam.Distance = 8.5f;
                Cam.Snap();
                yield return new WaitForSeconds(0.9f);
                yield return Shot(dir, name);
            }
            Hud.SetHudVisible(false);

            // blocker walk tests (robot on foot, 6 s each)
            var tests = new[]
            {
                ("tree", World.Polar(4f, 33f), 180f + 4f),
                ("west", World.Polar(-34f, 52f), World.WestBearing - 90f),
                ("z2_ground", World.Polar(62f, 42f), World.EastBearing + 90f),
                ("glass", World.Polar(12f, 74f), 12f),
                ("ramp_on_foot", World.RampWorld(-3f, 0f), World.RampYaw),
            };
            foreach (var (name, p0, yaw) in tests)
            {
                Vector3 p = World.GroundPoint(p0.x, p0.z) + Vector3.up * 0.3f;
                Robot.Teleport(p, yaw);
                Cam.enabled = true; posed = false;
                Cam.Yaw = yaw; Cam.Snap();
                DebugMove = new Vector2(0f, 1f);
                float t = 0f;
                while (t < 6f) { Cam.Yaw = yaw; t += Time.deltaTime; yield return null; }
                DebugMove = Vector2.zero;
                Vector3 e = Robot.transform.position;
                var rl = World.RampLocal(e.x, e.z);
                string line = $"walk {name}: end ({e.x:F1},{e.y:F1},{e.z:F1}) r={World.TreeDist(e.x, e.z):F1} bearing={World.Bearing(e.x, e.z):F1} rampU={rl.x:F1} inZ1={World.InZ1(e.x, e.z, 0.6f)}";
                log.AppendLine(line); Debug.Log("[MossBot] " + line);
                if (name == "tree") yield return Shot(dir, "T_blocked_tree");
            }

            // restored state overview
            foreach (var pot in World.Pots) pot.Bloom(true);
            Progress.Bloomed = World.Pots.Count;
            DebugRepairPrinter();
            DebugRestoreFountain();
            yield return HoldPose(World.Polar(-6f, 80f, 34f), World.TreeC + Vector3.up * 12f, 12f);
            yield return Shot(dir, "06_restored_north");
            RenderSettings.fog = false;
            Camera.fieldOfView = 55f;
            if (roof) roof.gameObject.SetActive(false);
            yield return HoldPose(World.TreeC + new Vector3(0, 178f, -0.5f), World.TreeC, 0.5f);
            yield return Shot(dir, "07_restored_topdown");
            if (roof) roof.gameObject.SetActive(true);
            RenderSettings.fog = fog;
            Camera.fieldOfView = fov;
            log.AppendLine("restored fraction after bloom: " + World.Ground.Grid.RestoredFraction.ToString("F2"));

            // cart climbs the gravel ramp into the Zone 2 entrance
            SpawnCart(World.PrinterFront + Printer.I.transform.right * 1.5f);
            Cart.SnapTo(World.RampWorld(-9f, 0f, 0.6f), World.RampYaw);
            yield return null;
            ToggleRide(Cart);
            Cam.enabled = true; posed = false;
            Cam.Yaw = World.RampYaw; Cam.Pitch = 14f; Cam.Distance = 7f; Cam.Snap();
            DebugMove = new Vector2(0f, 1f);
            float ct = 0f; bool shot = false; bool reached = false;
            while (ct < 14f && !reached)
            {
                Cam.Yaw = World.RampYaw;
                ct += Time.deltaTime;
                if (!shot && World.RampLocal(Cart.transform.position.x, Cart.transform.position.z).x > 6f) { shot = true; yield return Shot(dir, "E_cart_climb"); }
                reached = Progress.ReachedExit;
                yield return null;
            }
            DebugMove = Vector2.zero;
            Vector3 cp = Cart.transform.position;
            string cl = $"cart: reachedExit={Progress.ReachedExit} t={ct:F1}s end ({cp.x:F1},{cp.y:F1},{cp.z:F1}) rampU={World.RampLocal(cp.x, cp.z).x:F1}";
            log.AppendLine(cl); Debug.Log("[MossBot] " + cl);
            yield return new WaitForSeconds(0.6f);
            yield return Shot(dir, "E_cart_top");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "audit.txt"), log.ToString());
            Debug.Log("[MossBot] circle capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }

        /// <summary>Flood-fills walkable 1 m cells from the base (robot capsule, 28° slope, 0.45 m steps) and checks every target.</summary>
        string ReachAudit()
        {
            var sb = new System.Text.StringBuilder();
            const float cell = 1f, minX = -60f, minZ = -46f;
            int nx = 140, nz = 88;
            var hgt = new float[nx * nz];
            var ok = new bool[nx * nz];
            int mask = ~((1 << 8) | (1 << 9));
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                float x = minX + (ix + 0.5f) * cell, z = minZ + (iz + 0.5f) * cell;
                int i = iz * nx + ix;
                // lowest walkable surface (so arches/leaves overhead don't hide the floor under them)
                var hits = Physics.RaycastAll(new Vector3(x, 40f, z), Vector3.down, 60f, mask, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => b.distance.CompareTo(a.distance));
                foreach (var h in hits)
                {
                    if (Vector3.Angle(h.normal, Vector3.up) > Tuning.RobotSlopeLimit) continue;
                    Vector3 p = h.point;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.48f, p + Vector3.up * 1.0f, 0.36f, mask, QueryTriggerInteraction.Ignore)) continue;
                    hgt[i] = p.y; ok[i] = true;
                    break;
                }
            }
            var reach = new bool[nx * nz];
            Vector3 s0 = World.BasePad.transform.position + new Vector3(2.5f, 0, -2.5f);
            int sx = Mathf.FloorToInt((s0.x - minX) / cell), sz = Mathf.FloorToInt((s0.z - minZ) / cell);
            var q = new Queue<int>();
            int si = sz * nx + sx;
            if (!ok[si]) sb.AppendLine("WARN start cell not walkable");
            reach[si] = true; q.Enqueue(si);
            int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
            int count = 0; float minR = 999f, maxR = 0f, minB = 999f, maxB = -999f, maxY = -99f; int leaks = 0;
            while (q.Count > 0)
            {
                int i = q.Dequeue(); count++;
                int ix = i % nx, iz = i / nx;
                float x = minX + (ix + 0.5f) * cell, z = minZ + (iz + 0.5f) * cell;
                float r = World.TreeDist(x, z), b = World.Bearing(x, z);
                minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r); minB = Mathf.Min(minB, b); maxB = Mathf.Max(maxB, b); maxY = Mathf.Max(maxY, hgt[i]);
                if (!World.InZ1(x, z, 1.5f) && leaks++ < 8) sb.AppendLine($"LEAK cell ({x:F1},{z:F1}) r={r:F1} b={b:F1} y={hgt[i]:F1}");
                for (int k = 0; k < 4; k++)
                {
                    int jx = ix + dx[k], jz = iz + dz[k];
                    if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                    int j = jz * nx + jx;
                    if (reach[j] || !ok[j] || Mathf.Abs(hgt[j] - hgt[i]) > 0.45f) continue;
                    // no wall / face between the two cell centres
                    Vector3 pa = new Vector3(x, hgt[i], z), pb = new Vector3(minX + (jx + 0.5f) * cell, hgt[j], minZ + (jz + 0.5f) * cell);
                    if (Physics.Linecast(pa + Vector3.up * 0.7f, pb + Vector3.up * 0.7f, mask, QueryTriggerInteraction.Ignore) ||
                        Physics.Linecast(pb + Vector3.up * 0.7f, pa + Vector3.up * 0.7f, mask, QueryTriggerInteraction.Ignore)) continue;
                    reach[j] = true; q.Enqueue(j);
                }
            }
            sb.AppendLine($"reachable cells {count} (~{count} m2)  r {minR:F1}..{maxR:F1}  bearing {minB:F1}..{maxB:F1}  maxY {maxY:F1}  leaks {leaks}");
            int bad = 0, total = 0;
            foreach (var t in Target.All)
            {
                if (t == null || t.transform.position.y > 5f) continue;   // Zone 2 / ramp-top targets: see Z2Audit
                total++;
                Vector3 p = t.transform.position;
                float rad = t.InteractRadius + 0.6f;
                bool found = false;
                int cx = Mathf.FloorToInt((p.x - minX) / cell), cz = Mathf.FloorToInt((p.z - minZ) / cell);
                int R = Mathf.CeilToInt(rad / cell) + 1;
                for (int jz = cz - R; jz <= cz + R && !found; jz++)
                for (int jx = cx - R; jx <= cx + R && !found; jx++)
                {
                    if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                    if (!reach[jz * nx + jx]) continue;
                    float x = minX + (jx + 0.5f) * cell, z = minZ + (jz + 0.5f) * cell;
                    var col = t.GetComponent<Collider>();
                    Vector3 cpnt = col != null && col.enabled && !col.isTrigger ? col.ClosestPoint(new Vector3(x, p.y + 0.5f, z)) : p;
                    if (Vector2.Distance(new Vector2(cpnt.x, cpnt.z), new Vector2(x, z)) <= rad) found = true;
                }
                if (!found) { bad++; sb.AppendLine($"UNREACHABLE {t.GetType().Name} '{t.Label}' at ({p.x:F1},{p.y:F1},{p.z:F1})"); }
            }
            sb.AppendLine($"targets reachable {total - bad}/{total}");
            Vector3 rb = World.RampWorld(-1.5f, 0f);
            int rbx = Mathf.FloorToInt((rb.x - minX) / cell), rbz = Mathf.FloorToInt((rb.z - minZ) / cell);
            sb.AppendLine("ramp foot reachable: " + reach[rbz * nx + rbx]);
            Vector3 pt = World.RampWorld(World.RampLen + 6f, 0f);
            int ptx = Mathf.FloorToInt((pt.x - minX) / cell), ptz = Mathf.FloorToInt((pt.z - minZ) / cell);
            sb.AppendLine("ramp platform reachable on foot (should be False): " + reach[ptz * nx + ptx]);
            Debug.Log("[MossBot] audit\n" + sb);
            return sb.ToString();
        }

        /// <summary>-mossoptions DIR: look-dev turnarounds of robot concepts A (shipped) and B/C/D (RobotVariants, preview only).</summary>
        IEnumerator OptionsCaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(false);
            Battery.SetFraction(0.8f);
            Tank.Add(6f);
            yield return new WaitForSeconds(2f);
            Vector3 p = FloorAt(-3.5f, 2.5f) + Vector3.up * 0.05f;
            float yaw = 200f;
            string only = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-mossonly") only = args[i + 1];
            foreach (char v in "ABCD")
            {
                if (only != null && only.IndexOf(v) < 0) continue;
                Robot.Teleport(p, yaw);
                GameObject variant = null;
                VariantRig rig = null;
                Robot.Model.gameObject.SetActive(v == 'A');
                if (v != 'A') { variant = RobotVariants.Build(v, Robot.transform); rig = variant.GetComponent<VariantRig>(); }
                Vector3 look = p + Vector3.up * 0.62f;
                float fov = Camera.fieldOfView;
                Camera.fieldOfView = 32f;
                string[] names = { "front", "front34", "side", "back34", "back" };
                float[] offs = { 0f, 38f, 90f, 145f, 180f };
                for (int i = 0; i < names.Length; i++)
                {
                    Vector3 d = Quaternion.Euler(0, yaw + offs[i], 0) * Vector3.forward;
                    yield return HoldPose(look + d * 3.1f + Vector3.up * 0.42f, look, 0.5f);
                    yield return Shot(dir, v + "_" + names[i]);
                }
                for (int k = 0; k < 8; k++)
                {
                    Vector3 d = Quaternion.Euler(0, yaw + k * 45f, 0) * Vector3.forward;
                    yield return HoldPose(look + d * 3.4f + Vector3.up * 0.3f, look, 0.25f);
                    yield return Shot(dir, v + "_t" + k);
                }
                if (v == 'A') Robot.Model.Sleep = 1f; else rig.Sleep = 1f;
                Vector3 sd = Quaternion.Euler(0, yaw + 70f, 0) * Vector3.forward;
                yield return HoldPose(look + sd * 3.1f + Vector3.up * 0.4f, look, 0.6f);
                yield return Shot(dir, v + "_sleep");
                if (v == 'A') Robot.Model.Sleep = 0f; else rig.Sleep = 0f;
                Camera.fieldOfView = fov;
                // play camera (no HUD)
                Robot.Teleport(p, 20f);
                Cam.enabled = true; posed = false;
                Cam.Yaw = 20f; Cam.Pitch = 14f; Cam.Distance = 6f;
                Cam.Snap();
                yield return new WaitForSeconds(0.8f);
                yield return Shot(dir, v + "_play");
                if (variant != null) Destroy(variant);
                yield return null;
            }
            Robot.Model.gameObject.SetActive(true);
            Debug.Log("[MossBot] options capture done");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }

        /// <summary>-mossrobot DIR: close-ups of the robot model (front/side/back/turnaround) and the real play camera.</summary>
        IEnumerator RobotCaptureRoutine(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            shotRT = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ShotRT" };
            shotRT.Create();
            Camera.targetTexture = shotRT;
            Hud.SetCaptureCamera(Camera);
            Mode = State.Play;
            Hud.ShowTitle(false);
            Hud.SetHudVisible(false);
            Battery.SetFraction(0.8f);
            Tank.Add(6f);
            yield return new WaitForSeconds(2f);

            Vector3 p = FloorAt(-3.5f, 2.5f) + Vector3.up * 0.05f;
            float yaw = 200f;
            Robot.Teleport(p, yaw);
            Vector3 look = p + Vector3.up * 0.62f;
            float fov = Camera.fieldOfView;
            Camera.fieldOfView = 32f;
            string[] names = { "r01_front", "r02_front34", "r03_side", "r04_back34", "r05_back" };
            float[] offs = { 0f, 38f, 90f, 145f, 180f };
            for (int i = 0; i < names.Length; i++)
            {
                Vector3 d = Quaternion.Euler(0, yaw + offs[i], 0) * Vector3.forward;
                Vector3 cp = look + d * 3.1f + Vector3.up * 0.42f;
                yield return HoldPose(cp, look, 0.6f);
                yield return Shot(dir, names[i]);
            }
            // turnaround (8 views, combined on the box)
            for (int k = 0; k < 8; k++)
            {
                Vector3 d = Quaternion.Euler(0, yaw + k * 45f, 0) * Vector3.forward;
                yield return HoldPose(look + d * 3.4f + Vector3.up * 0.3f, look, 0.25f);
                yield return Shot(dir, "t" + k);
            }
            // power-save slump (side)
            Robot.Model.Sleep = 1f;
            Vector3 sd = Quaternion.Euler(0, yaw + 70f, 0) * Vector3.forward;
            yield return HoldPose(look + sd * 3.1f + Vector3.up * 0.4f, look, 0.6f);
            yield return Shot(dir, "r06_sleep");
            Robot.Model.Sleep = 0f;
            Camera.fieldOfView = fov;

            // the real play camera: idle, walking, aiming
            Hud.SetHudVisible(true);
            Robot.Teleport(p, 20f);
            Cam.enabled = true; posed = false;
            Cam.Yaw = 20f; Cam.Pitch = 14f; Cam.Distance = 6f;
            Cam.Snap();
            yield return new WaitForSeconds(1f);
            yield return Shot(dir, "g01_play_idle");
            Cam.Yaw = -30f; Cam.Snap();
            DebugMove = new Vector2(0f, 1f);
            yield return new WaitForSeconds(0.9f);
            yield return Shot(dir, "g02_play_walk");
            DebugMove = Vector2.zero;
            var node = NearestNodeTo(Res.Scrap, World.CanyonPos);
            if (node != null)
            {
                Vector3 np = node.transform.position;
                Vector3 from = FloorAt(np.x + 2.6f, np.z - 2.6f) + Vector3.up * 0.1f;
                float y2 = Quaternion.LookRotation(np - from).eulerAngles.y;
                Robot.Teleport(from, y2);
                Tool.SetMode(1);
                Cam.Yaw = y2; Cam.Pitch = 16f; Cam.Distance = 5f; Cam.Snap();
                DebugFire = true;
                float t = 0f;
                while (t < 1.2f) { Cam.Yaw = y2; t += Time.deltaTime; yield return null; }
                yield return Shot(dir, "g03_play_aim");
                DebugFire = false;
                Tool.StopAll();
            }
            Debug.Log("[MossBot] robot capture done");
            yield return new WaitForSecondsRealtime(0.5f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }

        ResourceNode NearestNodeTo(Res r, Vector3 p)
        {
            ResourceNode best = null;
            float bd = float.MaxValue;
            foreach (var t in Target.All)
                if (t is ResourceNode n && n.Type == r)
                {
                    float d = Vector3.Distance(n.transform.position, p);
                    if (d < bd) { bd = d; best = n; }
                }
            return best;
        }
    }
}
