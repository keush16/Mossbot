using UnityEngine;

namespace MossBot
{
    /// <summary>부품 가공기: printed at the base printer, placed like other machines; the alloy plate / motor recipes run here.</summary>
    public class Processor : Target
    {
        public static Processor I { get; private set; }
        public bool Busy { get; private set; }
        float jobT, jobDur;
        System.Action jobDone;
        Transform press, drum;
        ParticleSystem sparks;

        public static Processor Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("Processor");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var p = go.AddComponent<Processor>();
            I = p;
            var body = new MeshBuilder();
            var pressM = new MeshBuilder();
            var drumM = new MeshBuilder();
            Mesh(body, pressM, drumM);
            Props.Spawn("Body", body, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            p.press = Props.Spawn("Press", pressM, go.transform, new Vector3(0.35f, 1.75f, 0f), Quaternion.identity, MatLib.VLitSpec, false).transform;
            p.drum = Props.Spawn("Drum", drumM, go.transform, new Vector3(-0.85f, 1.05f, 0f), Quaternion.identity, MatLib.VLitSpec, false).transform;
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(2.6f, 2.4f, 1.7f);
            col.center = new Vector3(0, 1.2f, 0);
            p.sparks = Fx.Sparks(go.transform, new Vector3(0.35f, 1.0f, 0.5f));
            p.sparks.Stop();
            p.AimOffset = Vector3.up * 1.2f;
            p.InteractRadius = 3.4f;
            return p;
        }

        /// <summary>Body (static), press head (moves up/down) and the copper drum (spins).</summary>
        public static void Mesh(MeshBuilder mb, MeshBuilder pressM, MeshBuilder drumM)
        {
            Color shell = new Color(0.36f, 0.52f, 0.5f), trim = Pal.RobotAccent;
            mb.ChamferBox(new Vector3(0, 0.15f, 0), new Vector3(2.6f, 0.3f, 1.7f), 0.06f, Quaternion.identity, Pal.RobotDark);
            // anvil block + bed
            mb.ChamferBox(new Vector3(0.35f, 0.6f, 0), new Vector3(1.2f, 0.6f, 1.2f), 0.06f, Quaternion.identity, Pal.IronDark, 0f, Pal.Iron);
            // C-frame of the press
            mb.ChamferBox(new Vector3(0.35f, 1.4f, -0.55f), new Vector3(1.0f, 2.2f, 0.35f), 0.06f, Quaternion.identity, shell);
            mb.ChamferBox(new Vector3(0.35f, 2.45f, -0.15f), new Vector3(1.0f, 0.35f, 1.1f), 0.06f, Quaternion.identity, shell, 0f, Props.Lighten(shell, 0.08f));
            mb.Box(new Vector3(0.35f, 2.27f, 0.42f), new Vector3(1.0f, 0.06f, 0.03f), Quaternion.identity, trim);
            // side cabinet with the copper drum
            mb.ChamferBox(new Vector3(-0.85f, 0.65f, 0), new Vector3(0.75f, 0.7f, 1.4f), 0.06f, Quaternion.identity, shell);
            foreach (float z in new[] { -0.62f, 0.62f })
                mb.ChamferBox(new Vector3(-0.85f, 1.1f, z), new Vector3(0.3f, 0.6f, 0.12f), 0.03f, Quaternion.identity, Pal.IronDark);
            // control panel + gauge + chimney
            mb.ChamferBox(new Vector3(1.15f, 0.9f, 0.55f), new Vector3(0.4f, 0.5f, 0.12f), 0.03f, Quaternion.Euler(-15, 0, 0), shell);
            mb.Box(new Vector3(1.15f, 0.92f, 0.62f), new Vector3(0.3f, 0.32f, 0.02f), Quaternion.Euler(-15, 0, 0), Pal.RobotEye, 0.6f);
            mb.Cylinder(new Vector3(-0.3f, 2.2f, -0.55f), 0.2f, 0.2f, 0.06f, 12, Quaternion.Euler(90, 0, 0), Pal.Cream, Pal.Brass);
            mb.Cylinder(new Vector3(-1.05f, 1.0f, -0.4f), 0.12f, 0.1f, 1.6f, 8, Quaternion.identity, Pal.IronDark);
            mb.Cylinder(new Vector3(-1.05f, 2.6f, -0.4f), 0.17f, 0.17f, 0.12f, 8, Quaternion.identity, Pal.RustDark);
            // output tray
            mb.ChamferBox(new Vector3(0.35f, 0.4f, 0.95f), new Vector3(1.0f, 0.12f, 0.5f), 0.03f, Quaternion.Euler(-12, 0, 0), Pal.Iron);
            // press ram
            pressM.Cylinder(new Vector3(0, -0.05f, 0), 0.16f, 0.16f, 0.55f, 8, Quaternion.identity, Pal.Iron);
            pressM.ChamferBox(new Vector3(0, -0.15f, 0), new Vector3(0.7f, 0.22f, 0.7f), 0.04f, Quaternion.identity, trim);
            // copper drum on its side
            drumM.Cylinder(new Vector3(0, 0, -0.55f), 0.38f, 0.38f, 1.1f, 12, Quaternion.Euler(90, 0, 0), ResInfo.Color(Res.Copper), Pal.Brass);
            for (int i = 0; i < 4; i++)
                drumM.Cylinder(new Vector3(0, 0, -0.45f + i * 0.28f), 0.395f, 0.395f, 0.04f, 12, Quaternion.Euler(90, 0, 0), Props.Darken(ResInfo.Color(Res.Copper), 0.25f));
        }

        protected override void OnEnable() { base.OnEnable(); I = this; }

        public override string Label => "부품 가공기";
        public override string InteractPrompt => Busy ? "가공 중…" : "[E] 가공기로 부품 만들기";
        public override void Interact() => Game.I.OpenCraftPanel(true);

        public void StartJob(float dur, System.Action done)
        {
            Busy = true;
            jobT = 0f;
            jobDur = dur;
            jobDone = done;
            sparks.Play();
        }

        void Update()
        {
            if (!Busy) { press.localPosition = Vector3.Lerp(press.localPosition, new Vector3(0.35f, 1.75f, 0), Time.deltaTime * 4f); return; }
            jobT += Time.deltaTime;
            float t = Mathf.Abs(Mathf.Sin(jobT * 5f));
            press.localPosition = new Vector3(0.35f, Mathf.Lerp(1.75f, 1.15f, t), 0);
            drum.Rotate(0, 0, 240f * Time.deltaTime, Space.Self);
            if (Random.value < Time.deltaTime * 6f) AudioFX.I?.Tok();
            if (jobT >= jobDur)
            {
                Busy = false;
                sparks.Stop();
                Fx.Burst(transform.position + transform.forward * 1.1f + Vector3.up * 0.6f, Pal.Brass, Pal.Cream, 16, 2.5f, 0.15f);
                AudioFX.I?.Build();
                var d = jobDone;
                jobDone = null;
                d?.Invoke();
            }
        }
    }

    /// <summary>The skylight gearbox in the warehouse (mode 3 repair): 강화 판금 4, 정밀 모터 2, 유리 6.</summary>
    public class SkylightGear : RepairTarget
    {
        public static readonly Cost[] RepairCost = { new Cost(Res.AlloyPlate, 4), new Cost(Res.PrecisionMotor, 2), new Cost(Res.Glass, 6) };
        public System.Action Repaired;
        Transform crank;
        GameObject brokenBits, fixedBits;

        public static SkylightGear Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("SkylightGearbox");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var mb = new MeshBuilder();
            Color housing = new Color(0.34f, 0.4f, 0.4f);
            mb.ChamferBox(new Vector3(0, 0.2f, 0), new Vector3(2.8f, 0.4f, 2.2f), 0.08f, Quaternion.identity, Pal.IronDark);
            mb.ChamferBox(new Vector3(0, 1.45f, 0), new Vector3(2.2f, 2.1f, 1.7f), 0.12f, Quaternion.identity, housing, 0f, Props.Lighten(housing, 0.08f));
            foreach (float x in new[] { -1.15f, 1.15f })
                mb.ChamferBox(new Vector3(x, 1.45f, 0), new Vector3(0.18f, 2.2f, 1.8f), 0.04f, Quaternion.identity, Pal.Iron);
            mb.Cylinder(new Vector3(0, 2.5f, 0), 0.5f, 0.42f, 0.4f, 10, Quaternion.identity, Pal.IronDark);
            // chain sprocket on top
            mb.Cylinder(new Vector3(0, 2.9f, -0.1f), 0.55f, 0.55f, 0.2f, 12, Quaternion.Euler(90, 0, 0), Pal.Brass);
            // gauge + warning plate
            mb.Cylinder(new Vector3(0.55f, 1.9f, 0.86f), 0.22f, 0.22f, 0.05f, 12, Quaternion.Euler(90, 0, 0), Pal.Cream, Pal.Cream);
            mb.Box(new Vector3(-0.45f, 1.0f, 0.86f), new Vector3(0.9f, 0.35f, 0.02f), Quaternion.identity, new Color(0.92f, 0.75f, 0.25f));
            Props.Spawn("Housing", mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            // the crank wheel on the front (turns while being repaired)
            var wheel = new MeshBuilder();
            wheel.Ring(Vector3.zero, 0.55f, 0.75f, 0.12f, 14, new Color(0.75f, 0.25f, 0.2f));
            for (int i = 0; i < 3; i++)
                wheel.Box(Vector3.zero, new Vector3(1.3f, 0.08f, 0.1f), Quaternion.Euler(0, i * 60f, 0), new Color(0.7f, 0.25f, 0.2f));
            wheel.Cylinder(new Vector3(0.62f, 0, 0), 0.07f, 0.07f, 0.45f, 6, Quaternion.identity, Pal.WoodDark);
            var s = go.AddComponent<SkylightGear>();
            s.crank = Props.Spawn("Crank", wheel, go.transform, new Vector3(-0.3f, 1.5f, 0.95f), Quaternion.Euler(90, 0, 0), MatLib.VLitSpec, false).transform;
            // broken: an empty gear slot with a cracked cog lying on the floor; fixed: a bright new cog
            var br = new MeshBuilder();
            br.Ring(Vector3.zero, 0.15f, 0.5f, 0.12f, 10, Pal.RustDark);
            for (int i = 0; i < 4; i++)
                br.Box(Quaternion.Euler(0, i * 45f, 0) * new Vector3(0, 0.06f, 0.55f), new Vector3(0.16f, 0.12f, 0.2f), Quaternion.Euler(0, i * 45f, 0), Pal.RustDark);
            s.brokenBits = Props.Spawn("BrokenCog", br, go.transform, new Vector3(1.6f, 0.05f, 0.9f), Quaternion.Euler(0, 20, 4), MatLib.VLitSpec, false);
            var fx = new MeshBuilder();
            fx.Cylinder(new Vector3(0, 0, -0.06f), 0.5f, 0.5f, 0.12f, 12, Quaternion.Euler(90, 0, 0), Pal.Brass, Props.Lighten(Pal.Brass, 0.1f));
            for (int i = 0; i < 10; i++)
            {
                Quaternion q = Quaternion.Euler(0, 0, i * 36f);
                fx.Box(q * new Vector3(0, 0.56f, 0), new Vector3(0.14f, 0.16f, 0.12f), q, Pal.Brass);
            }
            s.fixedBits = Props.Spawn("NewCog", fx, go.transform, new Vector3(0.55f, 0.85f, 0.88f), Quaternion.identity, MatLib.VLitSpec, false);
            s.fixedBits.SetActive(false);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(2.8f, 3.1f, 2.2f);
            col.center = new Vector3(0, 1.55f, 0);
            s.Costs = RepairCost;
            s.Duration = 4f;
            s.AimOffset = Vector3.up * 1.5f;
            s.InteractRadius = 3.6f;
            return s;
        }

        public static readonly Cost[] OiledCost = { new Cost(Res.AlloyPlate, 3), new Cost(Res.PrecisionMotor, 2), new Cost(Res.Glass, 6) };
        bool warnedPower;
        static bool Powered => Game.I == null || Game.I.Progress.FuseBack;

        /// <summary>The oil drum by the Zone 3 door oils the chain: one alloy plate less.</summary>
        public void Oil() { if (!Done) Costs = OiledCost; }

        public override string Badge => !Done && !Powered ? "전기 필요 · 안쪽 퓨즈함" : base.Badge;

        public override bool OnBeam(int mode, float dt)
        {
            if (mode == 3 && !Done && !Powered)
            {
                if (!warnedPower) { warnedPower = true; AudioFX.I?.Deny(); Game.I?.Hud.Toast("전기가 끊겨 있어요 — 안쪽 퓨즈함부터", true); }
                return false;
            }
            return base.OnBeam(mode, dt);
        }

        public override void OnBeamEnd() { warnedPower = false; base.OnBeamEnd(); }

        /// <summary>Capture/debug: mark repaired without paying (the game calls OnSkylightRepaired itself).</summary>
        public void ForceRepairedForCapture()
        {
            if (Done) return;
            Done = true;
            Progress = 1f;
            brokenBits.SetActive(false);
            fixedBits.SetActive(true);
        }

        public override string Label => Done ? "천창 톱니바퀴 (작동 중)" : "멈춘 천창 톱니바퀴";
        public override string InteractPrompt => Done ? null : "수리 빔(3)으로 톱니바퀴 수리";

        protected override void OnRepaired()
        {
            brokenBits.SetActive(false);
            fixedBits.SetActive(true);
            AudioFX.I?.Build();
            Fx.Burst(transform.position + Vector3.up * 2f, Pal.Brass, Pal.Cream, 24, 3f, 0.2f);
            Repaired?.Invoke();
        }

        void Update()
        {
            if (crank == null) return;
            if (Progress > 0f && !Done) crank.Rotate(0, 220f * Time.deltaTime, 0, Space.Self);
            else if (Done)
            {
                crank.Rotate(0, 25f * Time.deltaTime, 0, Space.Self);
                fixedBits.transform.Rotate(0, 0, -60f * Time.deltaTime, Space.Self);
            }
        }
    }

    /// <summary>The signpost at the ramp foot. Also calls the cart back down if it was left up in Zone 2.</summary>
    public class RampSign : Target
    {
        public string Text;
        bool CartFar
        {
            get
            {
                var g = Game.I;
                return g != null && g.Cart != null && !g.Riding && Vector3.Distance(g.Cart.transform.position, transform.position) > 14f;
            }
        }
        public override string Label => "표지판";
        public override string InteractPrompt => CartFar ? "[E] 카트 부르기" : "[E] 표지판 읽기";
        public override void Interact()
        {
            if (CartFar) Game.I.RecallCart(transform.position + transform.right * 3f);
            else Game.I.Hud.Toast(Text);
        }
    }
}
