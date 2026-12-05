using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>Charge point: the base pad, extra pads and outdoor beacons. Also auto-return destinations.</summary>
    public class ChargePoint : MonoBehaviour
    {
        public static readonly List<ChargePoint> All = new List<ChargePoint>();
        public float Rate = Tuning.PadCharge;
        public float Radius = Tuning.ChargeRadius;
        public bool IsBase;
        Transform ring;
        float pulse;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static ChargePoint CreatePad(Transform parent, Vector3 pos, bool isBase)
        {
            var mb = new MeshBuilder();
            Props.ChargePadMesh(mb, out _);
            var go = Props.Spawn(isBase ? "BasePad" : "SolarPad", mb, parent, pos, Quaternion.identity, MatLib.VLitSpec, false);
            // collision stays the original simple pad shape (the detailed visual has bolts, cables and hinges)
            var colMb = new MeshBuilder();
            Props.ChargePadColliderMesh(colMb);
            go.AddComponent<MeshCollider>().sharedMesh = colMb.ToMesh("PadCollider");
            var cp = go.AddComponent<ChargePoint>();
            cp.IsBase = isBase;
            cp.Rate = Tuning.PadCharge;
            return cp;
        }

        public static ChargePoint CreateBeacon(Transform parent, Vector3 pos)
        {
            var mb = new MeshBuilder();
            Props.BeaconMesh(mb);
            var go = Props.Spawn("Beacon", mb, parent, pos, Quaternion.identity, MatLib.VLitSpec, false);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.25f;
            col.height = 2.8f;
            col.center = Vector3.up * 1.4f;
            var cp = go.AddComponent<ChargePoint>();
            cp.Rate = Tuning.BeaconCharge;
            cp.Radius = 2.2f;
            return cp;
        }

        public bool InRange(Vector3 p) => (new Vector2(p.x - transform.position.x, p.z - transform.position.z)).magnitude < Radius &&
                                          Mathf.Abs(p.y - transform.position.y) < 2.5f;

        public static ChargePoint Nearest(Vector3 p)
        {
            ChargePoint best = null;
            float bd = float.MaxValue;
            foreach (var c in All)
            {
                float d = (c.transform.position - p).sqrMagnitude;
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }
    }

    public class Printer : RepairTarget
    {
        GameObject brokenVis, fixedVis;
        ParticleSystem sparks;
        Transform nozzle;
        public bool Busy { get; private set; }
        float jobT, jobDur;
        System.Action jobDone;
        public static Printer I { get; private set; }

        public static Printer Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("Printer");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var p = go.AddComponent<Printer>();
            I = p;
            var mbB = new MeshBuilder();
            Props.PrinterMesh(mbB, true);
            p.brokenVis = Props.Spawn("Broken", mbB, go.transform, Vector3.zero, Quaternion.Euler(4f, 0f, -7f), MatLib.VLitSpec, false);
            // fallen door lying in front
            var door = new MeshBuilder();
            door.ChamferBox(Vector3.zero, new Vector3(1.4f, 0.05f, 1.2f), 0.02f, Quaternion.identity, Color.Lerp(Pal.Cream, Pal.SoilDry, 0.4f));
            Props.Spawn("Door", door, p.brokenVis.transform, new Vector3(0.3f, 0.05f, 1.6f), Quaternion.Euler(0, 25, 4), MatLib.VLit, false);
            var mbF = new MeshBuilder();
            Props.PrinterMesh(mbF, false);
            p.fixedVis = Props.Spawn("Fixed", mbF, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var glass = new MeshBuilder();
            glass.Box(new Vector3(0, 1.15f, 0.8f), new Vector3(1.55f, 1.45f, 0.03f), Quaternion.identity, Color.white);
            Props.Spawn("Glass", glass, p.fixedVis.transform, Vector3.zero, Quaternion.identity, MatLib.Glass, false, false);
            p.fixedVis.SetActive(false);
            var nz = new MeshBuilder();
            nz.ChamferBox(Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f), 0.03f, Quaternion.identity, Pal.RobotAccent);
            p.nozzle = Props.Spawn("PrintHead", nz, p.fixedVis.transform, new Vector3(0, 0.75f, 0), Quaternion.identity, MatLib.VLit, false).transform;
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(2f, 2.2f, 1.7f);
            col.center = new Vector3(0, 1.1f, 0);
            p.sparks = Fx.Sparks(go.transform, new Vector3(-0.5f, 1.5f, 0.75f));
            p.Costs = RecipeBook.PrinterRepair;
            p.Duration = 1.6f;
            p.AimOffset = Vector3.up * 1.1f;
            p.InteractRadius = 3.2f;
            return p;
        }

        public override string Label => Done ? "미니 3D 프린터" : "고장난 3D 프린터";
        public override string ModeHint => Done ? "" : base.ModeHint;
        public override int PreferredMode => Done ? 0 : 3;
        public override string InteractPrompt => Done ? (Busy ? "출력 중…" : "[E] 프린터로 제작") : "수리 빔(3)으로 고쳐 주세요";

        public override void Interact()
        {
            if (!Done)
            {
                Game.I.Hud.Toast("먼저 고철 2개로 수리해야 해요 (수리 빔: 3번)", true);
                return;
            }
            Game.I.OpenCraftPanel(false);
        }

        protected override void OnRepaired()
        {
            brokenVis.SetActive(false);
            fixedVis.SetActive(true);
            if (sparks != null) sparks.Stop();
            Fx.Burst(transform.position + Vector3.up * 1.2f, Pal.RobotEye, Pal.Cream, 24, 3f, 0.2f);
            AudioFX.I?.Build();
            Game.I.OnPrinterRepaired();
        }

        public void ForceRepaired()
        {
            Done = true;
            Progress = 1f;
            brokenVis.SetActive(false);
            fixedVis.SetActive(true);
            if (sparks != null) sparks.Stop();
        }

        public void StartJob(float dur, System.Action done)
        {
            Busy = true;
            jobT = 0f;
            jobDur = dur;
            jobDone = done;
        }

        void Update()
        {
            if (!Busy || nozzle == null) return;
            jobT += Time.deltaTime;
            float t = jobT * 6f;
            nozzle.localPosition = new Vector3(Mathf.Sin(t) * 0.5f, 1.62f, Mathf.Cos(t * 1.3f) * 0.4f);
            if (Random.value < Time.deltaTime * 10f) AudioFX.I?.Tok();
            if (jobT >= jobDur)
            {
                Busy = false;
                nozzle.localPosition = new Vector3(0, 1.62f, 0);
                Fx.Burst(transform.position + transform.forward * 1.2f + Vector3.up, Pal.Cream, Pal.RobotEye, 16, 2.5f, 0.15f);
                AudioFX.I?.Build();
                var d = jobDone;
                jobDone = null;
                d?.Invoke();
            }
        }
    }

    public class FountainValve : RepairTarget
    {
        public Transform Wheel;
        public System.Action Repaired;

        public override string Label => "미니 돌 분수대 밸브";
        public override string InteractPrompt => Done ? null : "수리 빔(3)으로 밸브 수리";

        protected override void OnRepaired()
        {
            AudioFX.I?.Build();
            Repaired?.Invoke();
        }

        void Update()
        {
            if (Wheel == null) return;
            if (Progress > 0f && !Done) Wheel.Rotate(0, 200f * Time.deltaTime, 0, Space.Self);
            else if (Done) Wheel.Rotate(0, 30f * Time.deltaTime, 0, Space.Self);
        }
    }

    public class DewCollector : Target
    {
        float timer;
        int stored;
        Transform level;

        public static DewCollector Create(Transform parent, Vector3 pos)
        {
            var mb = new MeshBuilder();
            var gm = new MeshBuilder();
            Props.DewCollectorMesh(mb, gm);
            var go = Props.Spawn("DewCollector", mb, parent, pos, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("Funnel", gm, go.transform, Vector3.zero, Quaternion.identity, MatLib.Glass, false, false);
            var lv = new MeshBuilder();
            lv.Cylinder(Vector3.zero, 0.39f, 0.39f, 0.6f, 10, Quaternion.identity, Pal.Water, null, 0.15f);
            var l = Props.Spawn("Level", lv, go.transform, new Vector3(0, 0.22f, 0), Quaternion.identity, MatLib.VLitSpec, false, false);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.6f;
            col.height = 1.8f;
            col.center = Vector3.up * 0.9f;
            var d = go.AddComponent<DewCollector>();
            d.level = l.transform;
            d.level.localScale = new Vector3(1, 0.02f, 1);
            d.AimOffset = Vector3.up * 1f;
            return d;
        }

        public override string Label => "빗물 집수기 (이슬 " + stored + "/" + Tuning.DewMax + ")";
        public override string InteractPrompt => stored > 0 ? "[E] 이슬 " + stored + "개 받기" : "이슬을 모으는 중…";
        public override string Badge => stored > 0 ? "이슬 " + stored : null;

        public override void Interact()
        {
            var g = Game.I;
            if (stored <= 0) return;
            float got = g.Tank.Add(stored);
            int n = Mathf.RoundToInt(got);
            stored -= n;
            if (n > 0)
            {
                AudioFX.I?.Tok();
                g.Hud.Toast("이슬 +" + n);
            }
            else g.Hud.Toast("물탱크가 가득 찼어요", true);
        }

        void Update()
        {
            if (stored < Tuning.DewMax)
            {
                timer += Time.deltaTime;
                if (timer >= Tuning.DewInterval)
                {
                    timer = 0f;
                    stored++;
                }
            }
            float f = (stored + (stored < Tuning.DewMax ? timer / Tuning.DewInterval : 0f)) / Tuning.DewMax;
            level.localScale = new Vector3(1, Mathf.Max(0.02f, f), 1);
        }
    }

    public class Sprinkler : MonoBehaviour
    {
        Transform head;
        ParticleSystem[] sprays;

        public static Sprinkler Create(Transform parent, Vector3 pos)
        {
            var b = new MeshBuilder();
            var h = new MeshBuilder();
            Props.SprinklerMesh(b, h);
            var go = Props.Spawn("Sprinkler", b, parent, pos, Quaternion.identity, MatLib.VLitSpec, false);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.3f;
            col.height = 1.4f;
            col.center = Vector3.up * 0.7f;
            var s = go.AddComponent<Sprinkler>();
            s.head = Props.Spawn("Head", h, go.transform, new Vector3(0, 1.25f, 0), Quaternion.identity, MatLib.VLitSpec, false).transform;
            s.sprays = new ParticleSystem[3];
            for (int i = 0; i < 3; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 120f, 0);
                var ps = Fx.Spray(s.head, q * new Vector3(0, 0.1f, 0.62f));
                ps.transform.localRotation = q * Quaternion.Euler(-35f, 0, 0);
                var m = ps.main;
                m.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 6.5f);
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.1f);
                var e = ps.emission;
                e.rateOverTime = 26f;
                s.sprays[i] = ps;
            }
            return s;
        }

        void Update()
        {
            if (head != null) head.Rotate(0, 90f * Time.deltaTime, 0);
        }
    }

    public class Signpost : Target
    {
        public string Text;
        public override string Label => "표지판";
        public override string InteractPrompt => "[E] 표지판 읽기";
        public override void Interact() => Game.I.Hud.Toast(Text);
    }
}
