using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// A spot on the pond floor marked by a cork buoy: amber, copper, or the lost filter screen.
    /// Only reachable from the leaf boat with the winch (the game routes [E] here while riding the boat nearby).
    /// </summary>
    public class PondDeposit : Target
    {
        public Res Type;
        public int Amount;
        public bool IsScreen;
        Transform buoy, lumps;
        ParticleSystem bubbles;
        float phase, sinkT = -1f;
        public const float Reach = 5.2f;

        public static PondDeposit Create(Transform parent, Vector3 floorPos, Res type, int amount, bool screen, int seed)
        {
            var go = new GameObject(screen ? "PondScreen" : "PondDeposit_" + type);
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos;
            var d = go.AddComponent<PondDeposit>();
            d.Type = type;
            d.Amount = amount;
            d.IsScreen = screen;
            d.phase = seed * 0.37f;
            var rng = new Rng(seed);
            var mb = new MeshBuilder();
            if (screen) Z3Meshes.Screen(mb);
            else if (type == Res.Amber) Z3Meshes.AmberLumps(mb, rng, amount + 1);
            else Z3Meshes.CopperCoil(mb, rng);
            d.lumps = Props.Spawn("Lumps", mb, go.transform, Vector3.zero, Quaternion.Euler(screen ? 18f : 0f, rng.R(0, 360), 0), MatLib.VLitSpec, false).transform;
            var bm = new MeshBuilder();
            Z3Meshes.Buoy(bm);
            d.buoy = Props.Spawn("Buoy", bm, go.transform, new Vector3(0.6f, World.WaterY - floorPos.y, 0.3f), Quaternion.identity, MatLib.VLit, false).transform;
            d.bubbles = Fx.Make("Bubbles", go.transform, new Vector3(0, 0.2f, 0));
            var m = d.bubbles.main;
            m.loop = true;
            m.startLifetime = 1.0f;
            m.startSpeed = 0.5f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            m.startColor = new Color(0.9f, 0.97f, 1f, 0.8f);
            m.maxParticles = 20;
            var em = d.bubbles.emission; em.rateOverTime = 2.5f;
            var sh = d.bubbles.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.4f;
            d.bubbles.Play();
            d.AimOffset = Vector3.up * (World.WaterY - floorPos.y + 0.4f);
            d.InteractRadius = Reach;
            return d;
        }

        public bool Empty => Amount <= 0;
        public override string Label => IsScreen ? "연못 바닥에 뭔가 둥근 게 보여요" :
            (Type == Res.Amber ? "연못 바닥 호박 수지 ×" + Amount : "연못 바닥 구리 코일 ×" + Amount);
        public override string InteractPrompt
        {
            get
            {
                var g = Game.I;
                if (g == null || Empty || !g.BoatCanReach(this)) return null;
                return g.Progress.Crafted.Contains("winch") ? "[E] 집게 내리기" : "인양 집게가 있어야 해요 (프린터)";
            }
        }
        public override void Interact() => Game.I.Dredge(this);

        /// <summary>Takes one item off the floor; returns false when nothing is left.</summary>
        public bool TakeOne()
        {
            if (Empty) return false;
            Amount--;
            if (Empty) sinkT = 0f;
            return true;
        }

        public Vector3 FloorPoint => transform.position + Vector3.up * 0.2f;

        void Update()
        {
            if (buoy == null) return;
            float t = Time.time + phase;
            if (sinkT >= 0f)
            {
                sinkT += Time.deltaTime;
                buoy.localPosition += Vector3.down * Time.deltaTime * 0.6f;
                if (lumps != null) lumps.gameObject.SetActive(false);
                if (bubbles != null) { var em = bubbles.emission; em.rateOverTime = 0f; }
                if (sinkT > 2.5f) gameObject.SetActive(false);
                return;
            }
            buoy.localPosition = new Vector3(0.6f, World.WaterY - transform.position.y + Mathf.Sin(t * 1.8f) * 0.06f, 0.3f);
            buoy.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 6f, t * 8f, Mathf.Cos(t * 1.1f) * 6f);
        }
    }

    /// <summary>Mud-and-leaf plug in a fallen watering can's mouth. Pull it out with the magnet (mode 1).</summary>
    public class ChannelClog : Target
    {
        public int Index;
        Transform plug;
        bool warnedFull;
        const float PullTime = 2.6f;

        public static ChannelClog Create(Transform parent, Vector3 mouth, Quaternion rot, int index, Rng rng)
        {
            var go = new GameObject("ChannelClog" + index);
            go.transform.SetParent(parent, false);
            go.transform.position = mouth;
            go.transform.rotation = rot;
            var c = go.AddComponent<ChannelClog>();
            c.Index = index;
            var mb = new MeshBuilder();
            Z3Meshes.Clog(mb, rng);
            c.plug = Props.Spawn("Plug", mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false).transform;
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(3.0f, 2.8f, 1.2f);
            col.center = new Vector3(0, 1.4f, 0);
            c.AimOffset = Vector3.up * 1.4f;
            c.InteractRadius = 3.4f;
            return c;
        }

        public override string Label => Done ? "뚫린 물뿌리개 입구" : "찌꺼기로 막힌 물뿌리개 입구";
        public override int PreferredMode => Done ? 0 : 1;
        public override string ModeHint => "자석(1)을 길게 눌러 찌꺼기 빼기";
        public override bool AcceptsMode(int mode) => mode == 1 && !Done;
        public override string Badge => Done ? null : "자석(1)으로 빼내기";

        public override bool OnBeam(int mode, float dt)
        {
            if (mode != 1 || Done) return false;
            var g = Game.I;
            if (Progress <= 0f && g != null && !g.CanReceive(Res.Scrap))
            {
                if (!warnedFull) { warnedFull = true; AudioFX.I?.Deny(); g.Hud.Toast("가방이 가득 찼어요", true); }
                return false;
            }
            Progress = Mathf.Min(1f, Progress + dt / PullTime);
            if (plug != null)
            {
                plug.localPosition = new Vector3(Mathf.Sin(Time.time * 40f) * 0.04f, 0, Progress * 0.9f);
                plug.localScale = Vector3.one * (1f - Progress * 0.25f);
            }
            if (Progress >= 1f)
            {
                Done = true;
                Fx.Burst(transform.position + Vector3.up * 1.2f, new Color(0.45f, 0.36f, 0.25f), Pal.DryLeaf, 22, 3f, 0.2f);
                if (plug != null) plug.gameObject.SetActive(false);
                var col = GetComponent<Collider>(); if (col != null) col.enabled = false;
                g?.OnClogCleared(this);
            }
            return true;
        }

        public override void OnBeamEnd() { warnedFull = false; }
    }

    /// <summary>Split seam on a fallen can: leaks until patched (repair beam, after the mouth is cleared).</summary>
    public class ChannelSeam : RepairTarget
    {
        public int Index;
        GameObject patch;
        ParticleSystem leak;
        bool warned;

        public static ChannelSeam Create(Transform parent, Vector3 pos, Quaternion rot, int index)
        {
            var go = new GameObject("ChannelSeam" + index);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var s = go.AddComponent<ChannelSeam>();
            s.Index = index;
            var crack = new MeshBuilder();
            for (int k = 0; k < 5; k++)
                crack.Box(new Vector3(0, -0.5f + k * 0.25f, (k % 2 == 0 ? 0.08f : -0.08f)), new Vector3(0.04f, 0.3f, 0.06f), Quaternion.Euler(k % 2 == 0 ? 20 : -20, 0, 0), Pal.RobotDark);
            Props.Spawn("Crack", crack, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            var pm = new MeshBuilder();
            pm.ChamferBox(new Vector3(0, 0, 0.05f), new Vector3(0.9f, 1.5f, 0.08f), 0.04f, Quaternion.identity, Props.Lighten(Z3Meshes.Tin, 0.08f));
            foreach (float y in new[] { -0.6f, 0f, 0.6f })
            foreach (float x in new[] { -0.35f, 0.35f })
                pm.Ico(new Vector3(x, y, 0.1f), Vector3.one * 0.06f, 0, Pal.Brass);
            s.patch = Props.Spawn("Patch", pm, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            s.patch.SetActive(false);
            s.leak = Fx.Drips(go.transform, Vector3.forward * 0.15f, 0.25f);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1.2f, 1.8f, 0.6f);
            s.Costs = RecipeBook.ChannelSeam;
            s.Duration = 2.2f;
            s.AimOffset = Vector3.zero;
            s.InteractRadius = 3.2f;
            return s;
        }

        bool ClogCleared
        {
            get
            {
                var g = Game.I;
                if (g == null) return true;
                return Index == 0 ? g.Progress.ClogA : g.Progress.ClogB;
            }
        }

        public override string Label => Done ? "때운 물뿌리개 이음매" : "물이 새는 물뿌리개 이음매";
        public override string InteractPrompt => Done ? null : (ClogCleared ? "수리 빔(3)으로 이음매 때우기" : "입구 찌꺼기부터 빼야 해요");
        public override string Badge => Done ? null : !ClogCleared ? "먼저 입구 찌꺼기 · 자석(1)" : base.Badge;

        public override bool OnBeam(int mode, float dt)
        {
            if (mode == 3 && !Done && !ClogCleared)
            {
                if (!warned) { warned = true; AudioFX.I?.Deny(); Game.I?.Hud.Toast("입구가 막혀 있어요 — 자석(1)으로 찌꺼기부터", true); }
                return false;
            }
            return base.OnBeam(mode, dt);
        }

        public override void OnBeamEnd() { warned = false; base.OnBeamEnd(); }

        protected override void OnRepaired()
        {
            patch.SetActive(true);
            if (leak != null) leak.Stop();
            AudioFX.I?.Build();
            Fx.Burst(transform.position, Z3Meshes.Tin, Pal.Cream, 14, 2.5f, 0.15f);
            Game.I?.OnSeamFixed(this);
        }
    }

    /// <summary>Pond filter housing: needs the lost screen from the pond floor, then a quick repair.</summary>
    public class PondFilter : RepairTarget
    {
        GameObject gunk, fixedGo;
        bool warned;

        public static PondFilter Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("PondFilter");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var f = go.AddComponent<PondFilter>();
            var mb = new MeshBuilder(); var gl = new MeshBuilder();
            Z3Meshes.FilterHousing(mb, gl, false);
            f.gunk = new GameObject("Broken");
            f.gunk.transform.SetParent(go.transform, false);
            Props.Spawn("Housing", mb, f.gunk.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("Glass", gl, f.gunk.transform, Vector3.zero, Quaternion.identity, MatLib.Glass, false, false);
            var mb2 = new MeshBuilder(); var gl2 = new MeshBuilder();
            Z3Meshes.FilterHousing(mb2, gl2, true);
            f.fixedGo = new GameObject("Fixed");
            f.fixedGo.transform.SetParent(go.transform, false);
            Props.Spawn("Housing", mb2, f.fixedGo.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("Glass", gl2, f.fixedGo.transform, Vector3.zero, Quaternion.identity, MatLib.Glass, false, false);
            f.fixedGo.SetActive(false);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(2.8f, 3.8f, 2.8f);
            col.center = Vector3.up * 1.9f;
            f.Costs = RecipeBook.PondFilter;
            f.Duration = 2.5f;
            f.AimOffset = Vector3.up * 1.8f;
            f.InteractRadius = 3.4f;
            return f;
        }

        static bool HasScreen => Game.I == null || Game.I.Progress.ScreenFound;
        public override string Label => Done ? "연못 여과기 (작동 중)" : "멈춘 연못 여과기";
        static bool IntakeClear => Game.I == null || Game.I.Progress.DebrisCleared >= 3;
        public override string InteractPrompt => Done ? null : (!IntakeClear ? "흡입구 부유물부터 치워요" : HasScreen ? "수리 빔(3)으로 여과기 수리" : "거름망이 없어요 — 연못 바닥 어딘가에");
        public override string Badge => Done ? null : !IntakeClear ? "흡입구 부유물 " + Game.I.Progress.DebrisCleared + "/3" : !HasScreen ? "거름망 필요 · 연못 바닥" : base.Badge;

        public override bool OnBeam(int mode, float dt)
        {
            if (mode == 3 && !Done && HasScreen && Game.I != null && Game.I.Progress.DebrisCleared < 3)
            {
                if (!warned) { warned = true; AudioFX.I?.Deny(); Game.I.Hud.Toast("흡입구에 떠 있는 쓰레기부터 자석(1)으로 치워요", true); }
                return false;
            }
            if (mode == 3 && !Done && !HasScreen)
            {
                if (!warned) { warned = true; AudioFX.I?.Deny(); Game.I?.Hud.Toast("거름망이 없어요 — 보트 집게로 연못 바닥을 찾아봐요", true); }
                return false;
            }
            return base.OnBeam(mode, dt);
        }

        public override void OnBeamEnd() { warned = false; base.OnBeamEnd(); }

        protected override void OnRepaired()
        {
            gunk.SetActive(false);
            fixedGo.SetActive(true);
            AudioFX.I?.Build();
            Fx.Burst(transform.position + Vector3.up * 2f, Pal.Glass, Pal.Water, 18, 2.5f, 0.18f);
            Game.I?.OnFilterFixed();
        }
    }

    /// <summary>Zone 3 landmark: the cast-iron pond pump. Exact GDD cost; needs the channel + filter first.</summary>
    public class PondPump : RepairTarget
    {
        GameObject brokenGo, fixedGo;
        Transform wheel;
        ParticleSystem jet;
        bool warned;

        public static PondPump Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("PondPump");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var p = go.AddComponent<PondPump>();
            var b = new MeshBuilder();
            Z3Meshes.PumpBody(b, false);
            p.brokenGo = Props.Spawn("PumpBroken", b, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var f = new MeshBuilder();
            Z3Meshes.PumpBody(f, true);
            p.fixedGo = Props.Spawn("PumpFixed", f, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            p.fixedGo.SetActive(false);
            var wm = new MeshBuilder();
            Z3Meshes.Flywheel(wm, false);
            p.wheel = Props.Spawn("Flywheel", wm, go.transform, new Vector3(0, 2.6f, -1.85f), Quaternion.Euler(90, 0, 0), MatLib.VLitSpec, false).transform;
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(3.4f, 5.4f, 3.4f);
            col.center = Vector3.up * 2.7f;
            p.Costs = RecipeBook.PondPump;
            p.Duration = 4.5f;
            p.AimOffset = Vector3.up * 2.4f;
            p.InteractRadius = 4.2f;
            return p;
        }

        static bool Prepared => Game.I == null || (Game.I.Progress.PumpPrepared && Game.I.Progress.PumpPrimed);
        public override string Label => Done ? "연못 워터 펌프 (작동 중)" : "멈춘 연못 워터 펌프";
        public override string InteractPrompt => Done ? null : (Prepared ? "수리 빔(3)으로 펌프 수리" :
            (Game.I != null && Game.I.Progress.PumpPrepared ? "마중물부터: 깔때기에 물뿌리개(2)" : "물길부터: 호스 · 수문 · 여과기"));
        public override string Badge
        {
            get
            {
                if (Done) return null;
                var g = Game.I;
                if (g != null && !g.Progress.PumpPrepared)
                    return "물길 " + Mathf.Min(3, g.Progress.FlowSegments) + "/3 · 호스 · 수문 · 여과기";
                if (g != null && !g.Progress.PumpPrimed)
                    return "마중물 필요 · 물뿌리개(2)";
                return base.Badge;
            }
        }

        public override bool OnBeam(int mode, float dt)
        {
            if (mode == 3 && !Done && !Prepared)
            {
                if (!warned)
                {
                    warned = true; AudioFX.I?.Deny();
                    bool flow = Game.I != null && Game.I.Progress.PumpPrepared;
                    Game.I?.Hud.Toast(flow ? "마중물부터: 옆 깔때기에 물뿌리개(2)로 물을 부어요" : "물이 흐를 길부터: 호스 · 깡통 수문 · 여과기", true);
                }
                return false;
            }
            return base.OnBeam(mode, dt);
        }

        public override void OnBeamEnd() { warned = false; base.OnBeamEnd(); }

        protected override void OnRepaired() => SetRunning(false);

        public void SetRunning(bool instant)
        {
            Done = true;
            Progress = 1f;
            brokenGo.SetActive(false);
            fixedGo.SetActive(true);
            var wm = new MeshBuilder();
            Z3Meshes.Flywheel(wm, true);
            wheel.GetComponent<MeshFilter>().sharedMesh = wm.ToMesh("FlywheelFixed");
            jet = Fx.Fountain(transform, new Vector3(2.6f, 3.1f, 0), 4f, 40f, 12f);
            if (!instant)
            {
                AudioFX.I?.Build();
                Fx.Burst(transform.position + Vector3.up * 3f, Pal.Water, Pal.Cream, 30, 4f, 0.22f);
                Game.I?.OnPumpRestored();
            }
        }

        void Update()
        {
            if (wheel == null) return;
            if (Done) wheel.Rotate(0, 120f * Time.deltaTime, 0, Space.Self);
            else if (Progress > 0f) wheel.Rotate(0, 300f * Time.deltaTime, 0, Space.Self);
        }
    }

    /// <summary>Small solar kiosk by the dock: a cheap repair that gives Zone 3 a charge point.</summary>
    public class Z3Station : RepairTarget
    {
        GameObject brokenGo, fixedGo;

        public static Z3Station Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("Z3Station");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var s = go.AddComponent<Z3Station>();
            var b = new MeshBuilder(); Z3Meshes.Kiosk(b, false);
            s.brokenGo = Props.Spawn("KioskBroken", b, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var f = new MeshBuilder(); Z3Meshes.Kiosk(f, true);
            s.fixedGo = Props.Spawn("KioskFixed", f, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            s.fixedGo.SetActive(false);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(2.4f, 3f, 2.4f);
            col.center = Vector3.up * 1.5f;
            s.Costs = RecipeBook.Z3Station;
            s.Duration = 2f;
            s.AimOffset = Vector3.up * 1.6f;
            s.InteractRadius = 3.2f;
            return s;
        }

        public override string Label => Done ? "연못 충전소" : "고장난 태양광 충전소";
        public override string InteractPrompt => Done ? null : "수리 빔(3)으로 충전소 수리";

        protected override void OnRepaired() => SetFixed(false);

        public void SetFixed(bool instant)
        {
            Done = true;
            Progress = 1f;
            brokenGo.SetActive(false);
            fixedGo.SetActive(true);
            ChargePoint.CreateBeacon(transform.parent, transform.position + transform.forward * 1.9f);
            if (!instant)
            {
                AudioFX.I?.Build();
                Fx.Burst(transform.position + Vector3.up * 3.5f, new Color(0.6f, 1f, 0.8f), Pal.Cream, 18, 2.5f, 0.15f);
                Game.I?.OnStationFixed();
            }
        }
    }

    /// <summary>Dock post: calls the leaf boat over when it was left elsewhere.</summary>
    public class BoatDock : Target
    {
        public static BoatDock Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("BoatDock");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var mb = new MeshBuilder();
            mb.Cylinder(Vector3.down * 0.3f, 0.25f, 0.22f, 2.5f, 8, Quaternion.identity, Pal.WoodDark);
            mb.ChamferBox(new Vector3(0, 2.0f, 0.2f), new Vector3(1.3f, 0.7f, 0.1f), 0.03f, Quaternion.identity, Pal.Cream);
            mb.Box(new Vector3(0, 2.05f, 0.26f), new Vector3(0.8f, 0.25f, 0.01f), Quaternion.identity, Pal.TealDark);
            mb.Ring(new Vector3(0, 1.1f, 0), 0.25f, 0.33f, 0.12f, 10, new Color(0.85f, 0.8f, 0.68f));
            mb.Ico(new Vector3(0, 2.5f, 0), Vector3.one * 0.18f, 1, new Color(1f, 0.85f, 0.5f), 0.7f);
            Props.Spawn("DockPost", mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.4f; col.height = 2.6f; col.center = Vector3.up * 1.2f;
            var d = go.AddComponent<BoatDock>();
            d.AimOffset = Vector3.up * 1.8f;
            d.InteractRadius = 3.2f;
            return d;
        }

        public override string Label => "보트 선착장";
        public override string InteractPrompt
        {
            get
            {
                var g = Game.I;
                if (g == null || g.Riding) return null;
                if (g.Boat == null) return "[E] 선착장 안내";
                return Vector3.Distance(g.Boat.transform.position, g.World.BoatDockSpot) > 6f ? "[E] 보트 부르기" : null;
            }
        }
        public override void Interact()
        {
            var g = Game.I;
            if (g.Boat == null) { g.Hud.Toast("프린터에서 나뭇잎 보트를 만들면 여기로 부를 수 있어요"); return; }
            g.RecallBoat();
        }
    }

    /// <summary>Fish under the cleared water and dragonflies over it (after the pump).</summary>
    public class PondLife : MonoBehaviour
    {
        readonly List<Transform> fish = new List<Transform>();
        readonly List<Transform> flies = new List<Transform>();
        readonly List<Vector4> paths = new List<Vector4>();
        float wakeT = -1f;

        public static PondLife Create(Transform parent)
        {
            var go = new GameObject("PondLife");
            go.transform.SetParent(parent, false);
            var pl = go.AddComponent<PondLife>();
            var rng = new Rng(19);
            Color[] fc = { new Color(0.95f, 0.55f, 0.25f), new Color(0.95f, 0.85f, 0.7f), new Color(0.9f, 0.4f, 0.3f), new Color(0.98f, 0.7f, 0.3f), new Color(0.85f, 0.9f, 0.95f) };
            for (int i = 0; i < 5; i++)
            {
                var mb = new MeshBuilder();
                Z3Meshes.Fish(mb, fc[i]);
                var f = Props.Spawn("Fish", mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false).transform;
                f.localScale = Vector3.one * rng.R(0.9f, 1.4f);
                pl.fish.Add(f);
                pl.paths.Add(new Vector4(rng.R(-10f, 10f), rng.R(-5f, 5f), rng.R(3f, 7f), rng.R(0.15f, 0.3f) * (rng.Chance(0.5f) ? 1f : -1f)));
            }
            for (int i = 0; i < 3; i++)
            {
                var mb = new MeshBuilder();
                Z3Meshes.Dragonfly(mb);
                var d = Props.Spawn("Dragonfly", mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false).transform;
                pl.flies.Add(d);
            }
            go.SetActive(false);
            return pl;
        }

        public int VisibleFish { get { int n = 0; foreach (var f in fish) if (f.gameObject.activeInHierarchy) n++; return n; } }
        public int VisibleFlies { get { int n = 0; foreach (var f in flies) if (f.gameObject.activeInHierarchy) n++; return n; } }

        public void Wake(float delay)
        {
            gameObject.SetActive(true);
            wakeT = -delay;
        }

        void Update()
        {
            wakeT += Time.deltaTime;
            float vis = Mathf.Clamp01(wakeT / 1.5f);
            float t = Time.time;
            for (int i = 0; i < fish.Count; i++)
            {
                var p = paths[i];
                float a = t * p.w + i * 1.7f;
                Vector3 pos = World.PondWorld(p.x + Mathf.Cos(a) * p.z, p.y + Mathf.Sin(a) * p.z * 0.6f, World.WaterY - 0.32f + Mathf.Sin(t * 1.3f + i) * 0.05f);
                Vector3 next = World.PondWorld(p.x + Mathf.Cos(a + 0.05f * Mathf.Sign(p.w)) * p.z, p.y + Mathf.Sin(a + 0.05f * Mathf.Sign(p.w)) * p.z * 0.6f, pos.y);
                fish[i].position = pos;
                Vector3 d = next - pos; d.y = 0f;
                if (d.sqrMagnitude > 1e-6f) fish[i].rotation = Quaternion.LookRotation(d) * Quaternion.Euler(0, Mathf.Sin(t * 8f + i) * 8f, 0);
                fish[i].gameObject.SetActive(vis > 0.1f);
            }
            for (int i = 0; i < flies.Count; i++)
            {
                float a = t * (0.35f + i * 0.1f) + i * 2.1f;
                Vector3 pos = World.PondWorld(Mathf.Sin(a) * (8f + i * 3f), Mathf.Cos(a * 1.3f) * (4f + i), World.WaterY + 1.3f + Mathf.Sin(t * 2.3f + i) * 0.35f);
                Vector3 d = World.PondWorld(Mathf.Sin(a + 0.03f) * (8f + i * 3f), Mathf.Cos((a + 0.03f) * 1.3f) * (4f + i), pos.y) - pos;
                flies[i].position = pos;
                if (d.sqrMagnitude > 1e-6f) flies[i].rotation = Quaternion.LookRotation(d);
                flies[i].gameObject.SetActive(vis > 0.5f);
            }
        }
    }
}
