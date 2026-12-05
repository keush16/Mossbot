using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>Parts of the Zone 3 water-flow restoration (hose → can channel → filter → pump).</summary>
    public enum FlowPart { DrainCover, HosePatch, HoseTap, Sluice, Debris, Prime, MainValve }

    /// <summary>
    /// Magnet junk (mode 1): the steel drain cover lying over the hose inlet, or a clump of floating debris
    /// (bottle cap, ring-pull, tea strainer) clogging the filter intake. Floating ones bob on the water.
    /// </summary>
    public class FlowMagnetJunk : Target
    {
        public FlowPart Part;
        public int Index;
        public bool Floating;
        Transform vis;
        Vector3 visBase;
        float phase, pullTime = 2.2f;
        string label, doneLabel;
        bool warnedFull;

        public static FlowMagnetJunk Create(Transform parent, Vector3 pos, float yaw, FlowPart part, int index, bool floating,
            MeshBuilder mesh, string label, string doneLabel, Vector3 colSize, float aimY)
        {
            var go = new GameObject(part + "_" + index);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var j = go.AddComponent<FlowMagnetJunk>();
            j.Part = part; j.Index = index; j.Floating = floating;
            j.label = label; j.doneLabel = doneLabel;
            j.vis = Props.Spawn("Visual", mesh, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false).transform;
            j.visBase = Vector3.zero;
            j.phase = index * 1.37f + pos.x * 0.1f;
            var col = go.AddComponent<BoxCollider>();
            col.size = colSize;
            col.center = Vector3.up * colSize.y * 0.5f;
            j.AimOffset = Vector3.up * aimY;
            j.InteractRadius = 3.2f;
            if (floating) j.pullTime = 1.8f;
            return j;
        }

        public override string Label => Done ? doneLabel : label;
        public override int PreferredMode => Done ? 0 : 1;
        public override string ModeHint => "자석(1)을 길게 눌러 끌어내기";
        public override bool AcceptsMode(int mode) => mode == 1 && !Done;
        public override string Badge => Done ? null : "자석(1)으로 끌어내기";

        public override bool OnBeam(int mode, float dt)
        {
            if (mode != 1 || Done) return false;
            var g = Game.I;
            if (Floating && Progress <= 0f && g != null && !g.CanReceive(Res.Scrap))
            {
                if (!warnedFull) { warnedFull = true; AudioFX.I?.Deny(); g.Hud.Toast("가방이 가득 찼어요", true); }
                return false;
            }
            Progress = Mathf.Min(1f, Progress + dt / pullTime);
            if (vis != null)
            {
                float s = Mathf.Sin(Time.time * 38f) * 0.035f;
                vis.localPosition = visBase + new Vector3(s, Progress * (Floating ? 0.25f : 0.35f), 0);
                vis.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 31f) * 4f * Progress, 0, Mathf.Cos(Time.time * 27f) * 4f * Progress);
            }
            if (Progress >= 1f)
            {
                Done = true;
                var c = GetComponent<Collider>(); if (c != null) c.enabled = false;
                if (Floating)
                {
                    Fx.Burst(AimPoint, new Color(0.85f, 0.95f, 1f), new Color(0.55f, 0.5f, 0.35f), 18, 2.2f, 0.16f);
                    StartCoroutine(Shrink());
                }
                else
                {
                    Fx.Burst(AimPoint, Pal.DryLeaf, new Color(0.45f, 0.36f, 0.25f), 22, 2.8f, 0.18f);
                    StartCoroutine(FlopAside());
                }
                g?.OnFlowPart(Part, this);
            }
            return true;
        }

        public override void OnBeamEnd()
        {
            warnedFull = false;
            if (!Done)
            {
                Progress = 0f;
                if (vis != null) { vis.localPosition = visBase; vis.localRotation = Quaternion.identity; }
            }
        }

        IEnumerator Shrink()
        {
            float t = 0f;
            Vector3 s0 = vis.localScale;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.35f;
                vis.localScale = s0 * Mathf.Max(0f, 1f - t);
                yield return null;
            }
            vis.gameObject.SetActive(false);
        }

        /// <summary>The drain cover hops off the inlet and lands leaning on the bank beside it.</summary>
        IEnumerator FlopAside()
        {
            Vector3 p0 = vis.position;
            Vector3 side = transform.right * 2.1f + transform.forward * -0.6f;
            Vector3 p1 = p0 + side;
            p1.y = World.Z3H(p1.x, p1.z) + 0.25f;
            Quaternion r0 = vis.rotation, r1 = Quaternion.Euler(0, transform.eulerAngles.y + 40f, 0) * Quaternion.Euler(0, 0, 62f);
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / 0.7f);
                float e = Mathf.SmoothStep(0f, 1f, t);
                vis.position = Vector3.Lerp(p0, p1, e) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.4f;
                vis.rotation = Quaternion.Slerp(r0, r1, e);
                yield return null;
            }
            AudioFX.I?.Place();
            Fx.Burst(p1, new Color(0.5f, 0.42f, 0.3f), Pal.Moss, 10, 1.6f, 0.14f);
        }

        void Update()
        {
            if (!Floating || Done || vis == null || Progress > 0f) return;
            float t = Time.time + phase;
            vis.localPosition = visBase + Vector3.up * Mathf.Sin(t * 1.6f) * 0.05f;
            vis.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.2f) * 4f, Mathf.Sin(t * 0.3f) * 10f, Mathf.Cos(t * 1.1f) * 4f);
        }
    }

    /// <summary>Split in the garden hose (repair beam, 3): drips until wrapped with a tape patch and a brass clamp.</summary>
    public class FlowPatch : RepairTarget
    {
        GameObject patch;
        ParticleSystem leak;

        public static FlowPatch Create(Transform parent, Vector3 pos, Vector3 hoseDir, float hoseR)
        {
            var go = new GameObject("HoseSplit");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(new Vector3(hoseDir.x, 0, hoseDir.z).normalized);
            var p = go.AddComponent<FlowPatch>();
            // the split: dark gash with frayed lips on the top of the hose
            var crack = new MeshBuilder();
            crack.Box(new Vector3(0, hoseR * 0.96f, 0), new Vector3(0.12f, 0.05f, 0.9f), Quaternion.identity, Pal.RobotDark);
            for (int k = 0; k < 4; k++)
                crack.Box(new Vector3((k % 2 == 0 ? 0.09f : -0.09f), hoseR * 0.98f, -0.33f + k * 0.22f), new Vector3(0.06f, 0.06f, 0.14f),
                    Quaternion.Euler(0, k % 2 == 0 ? 25f : -25f, 0), FlowMeshes.HoseDark);
            Props.Spawn("Split", crack, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            var pm = new MeshBuilder();
            FlowMeshes.HosePatch(pm, hoseR);
            p.patch = Props.Spawn("Patch", pm, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            p.patch.SetActive(false);
            p.leak = FlowMeshes.Leak(go.transform, new Vector3(0, hoseR + 0.05f, 0));
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(hoseR * 2.6f, hoseR * 2.6f, 1.8f);
            col.center = Vector3.zero;
            p.Costs = RecipeBook.HosePatch;
            p.Duration = 2.2f;
            p.AimOffset = Vector3.up * 0.2f;
            p.InteractRadius = 3.2f;
            return p;
        }

        public override string Label => Done ? "테이프로 감은 호스" : "물이 새는 정원 호스";
        public override string InteractPrompt => Done ? null : "수리 빔(3)으로 호스 감기";

        protected override void OnRepaired()
        {
            patch.SetActive(true);
            Popper.Pop(patch, 0f);
            if (leak != null) leak.Stop();
            AudioFX.I?.Build();
            Fx.Burst(transform.position + Vector3.up * 0.4f, FlowMeshes.Tape, Pal.Brass, 14, 2.2f, 0.14f);
            Game.I?.OnFlowPart(FlowPart.HosePatch, this);
        }
    }

    /// <summary>[E] valve: hose tap on the giant can, the sluice crank, or the pump's main valve. Spins, then opens the flow.</summary>
    public class FlowValve : Target
    {
        public FlowPart Part;
        public Transform Wheel, Gate;
        public Vector3 WheelAxis = Vector3.up;
        public float GateLift = 1.6f, Turns = 1.5f, OpenTime = 1.8f;
        public System.Func<bool> Ready;
        public System.Func<string> NotReadyText;
        public string Verb = "밸브 열기", NameClosed = "잠긴 밸브", NameOpen = "열린 밸브";
        Quaternion wheel0;
        Vector3 gate0;
        bool opening;

        public static FlowValve Create(Transform parent, Vector3 pos, Quaternion rot, FlowPart part, Vector3 colSize, Vector3 colCenter, float aimY)
        {
            var go = new GameObject("FlowValve_" + part);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var v = go.AddComponent<FlowValve>();
            v.Part = part;
            var col = go.AddComponent<BoxCollider>();
            col.size = colSize;
            col.center = colCenter;
            v.AimOffset = Vector3.up * aimY;
            v.InteractRadius = 3.0f;
            return v;
        }

        public void Bind()
        {
            if (Wheel != null) wheel0 = Wheel.localRotation;
            if (Gate != null) gate0 = Gate.localPosition;
        }

        bool IsReady => Ready == null || Ready();
        public override string Label => Done ? NameOpen : NameClosed;
        public override string InteractPrompt => Done || opening ? null : IsReady ? "[E] " + Verb : (NotReadyText != null ? NotReadyText() : "아직 열 수 없어요");
        public override string Badge => Done || opening ? null : IsReady ? "[E] " + Verb : (NotReadyText != null ? NotReadyText() : null);

        public override void Interact()
        {
            if (Done || opening) return;
            if (!IsReady)
            {
                AudioFX.I?.Deny();
                Game.I?.Hud.Toast(NotReadyText != null ? NotReadyText() : "아직 열 수 없어요", true);
                return;
            }
            StartCoroutine(Open(false));
        }

        public void ForceOpen() { if (!Done) StartCoroutine(Open(true)); }

        IEnumerator Open(bool instant)
        {
            opening = true;
            if (!instant) AudioFX.I?.Valve();
            float t = instant ? 1f : 0f;
            while (true)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                Progress = t;
                if (Wheel != null) Wheel.localRotation = wheel0 * Quaternion.AngleAxis(e * 360f * Turns, WheelAxis);
                if (Gate != null) Gate.localPosition = gate0 + Vector3.up * GateLift * e;
                if (t >= 1f) break;
                t = Mathf.Min(1f, t + Time.deltaTime / OpenTime);
                yield return null;
            }
            Done = true;
            opening = false;
            Progress = 1f;
            if (!instant) Game.I?.OnFlowPart(Part, this);
        }
    }

    /// <summary>Priming funnel on the pump's standpipe: spray water into it (mode 2) until the sight glass is full.</summary>
    public class PrimeFunnel : Target
    {
        Transform level;
        float fillTime = 3.0f;
        bool warned;
        ParticleSystem gurgle;

        public static PrimeFunnel Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("PrimeFunnel");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var f = go.AddComponent<PrimeFunnel>();
            var mb = new MeshBuilder(); var gl = new MeshBuilder();
            FlowMeshes.PrimeStand(mb, gl);
            Props.Spawn("Stand", mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("SightGlass", gl, go.transform, Vector3.zero, Quaternion.identity, MatLib.Glass, false, false);
            var lv = new MeshBuilder();
            lv.Cylinder(Vector3.zero, 0.2f, 0.2f, 1f, 10, Quaternion.identity, new Color(0.55f, 0.8f, 0.95f), null, 0.15f);
            f.level = Props.Spawn("Level", lv, go.transform, FlowMeshes.SightBottom, Quaternion.identity, MatLib.VLit, false, false).transform;
            f.level.localScale = new Vector3(1f, 0.02f, 1f);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1.6f, 3.6f, 1.6f);
            col.center = Vector3.up * 1.8f;
            f.AimOffset = Vector3.up * 3.3f;
            f.InteractRadius = 3.2f;
            return f;
        }

        static bool Ready => Game.I == null || Game.I.Progress.PumpPrepared;
        public override string Label => Done ? "마중물 가득 (펌프 준비됨)" : "빈 마중물 깔때기";
        public override int PreferredMode => Done ? 0 : 2;
        public override string ModeHint => "물뿌리개(2)로 깔때기에 물 붓기";
        public override bool AcceptsMode(int mode) => mode == 2 && !Done;
        public override string InteractPrompt => Done ? null : Ready ? "물뿌리개(2)로 마중물 붓기" : "물길부터 이어야 해요";
        public override string Badge => Done ? null : Ready ? "물뿌리개(2) 마중물 " + Mathf.RoundToInt(Progress * 100f) + "%" : "물길 먼저 · 호스 · 수문 · 여과기";

        public override bool OnBeam(int mode, float dt)
        {
            if (mode != 2 || Done) return false;
            if (!Ready)
            {
                if (!warned) { warned = true; AudioFX.I?.Deny(); Game.I?.Hud.Toast("물길부터 이어야 펌프에 물이 돌아요", true); }
                return false;
            }
            Progress = Mathf.Min(1f, Progress + dt / fillTime);
            level.localScale = new Vector3(1f, Mathf.Max(0.02f, Progress) * FlowMeshes.SightHeight, 1f);
            if (Progress >= 1f)
            {
                Done = true;
                gurgle = Fx.Fountain(transform, Vector3.up * 3.55f, 1.6f, 18f, 25f);
                StartCoroutine(StopGurgle());
                Fx.Burst(AimPoint, Pal.Water, Color.white, 16, 2f, 0.14f);
                Game.I?.OnFlowPart(FlowPart.Prime, this);
            }
            return true;
        }

        IEnumerator StopGurgle()
        {
            yield return new WaitForSeconds(1.6f);
            if (gurgle != null) { var em = gurgle.emission; em.rateOverTime = 0f; }
        }

        public override void OnBeamEnd() { warned = false; }
    }

    /// <summary>Water travelling along a channel: chunks of water ribbon light up one after another, then stay.</summary>
    public class FlowStream : MonoBehaviour
    {
        readonly List<GameObject> chunks = new List<GameObject>();
        ParticleSystem foam;
        float t = -1f, dur = 2.5f;
        public bool Flowing => t >= 0f;

        public static FlowStream Create(Transform parent, string name, List<Vector3> path, float width, Color tint, float dur)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<FlowStream>();
            s.dur = dur;
            const int per = 3;
            for (int i = 0; i + 1 < path.Count; i += per)
            {
                var mb = new MeshBuilder();
                for (int k = i; k < Mathf.Min(i + per, path.Count - 1); k++)
                    FlowMeshes.RibbonSeg(mb, path[k], path[k + 1], width);
                var c = Props.Spawn("Water" + i, mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.Water, false, false);
                MatLib.Tint(c.GetComponent<Renderer>(), tint);
                var fm = new MeshBuilder();
                for (int k = i; k < Mathf.Min(i + per, path.Count - 1); k++)
                    FlowMeshes.RibbonFoam(fm, path[k], path[k + 1], width, k);
                Props.Spawn("Foam", fm, c.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
                c.SetActive(false);
                s.chunks.Add(c);
            }
            Vector3 end = path[path.Count - 1];
            s.foam = Fx.Make("Foam", go.transform, end + Vector3.up * 0.05f);
            var m = s.foam.main;
            m.loop = true; m.startLifetime = 1.2f; m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f); m.startColor = new Color(0.95f, 0.98f, 1f, 0.7f);
            m.gravityModifier = 0.05f; m.maxParticles = 60; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = s.foam.emission; em.rateOverTime = 0f;
            var sh = s.foam.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = width * 0.6f; sh.rotation = new Vector3(-90f, 0, 0);
            return s;
        }

        public void Open(bool instant)
        {
            if (t >= 0f) return;
            t = instant ? dur : 0f;
            if (instant) foreach (var c in chunks) c.SetActive(true);
            var em = foam.emission; em.rateOverTime = 14f;
            foam.Play();
        }

        void Update()
        {
            if (t < 0f || t >= dur) return;
            t += Time.deltaTime;
            int n = Mathf.Clamp(Mathf.CeilToInt(t / dur * chunks.Count), 0, chunks.Count);
            for (int i = 0; i < n; i++)
                if (!chunks[i].activeSelf) chunks[i].SetActive(true);
        }
    }

    /// <summary>
    /// One revived bank: hidden moss, reeds, flowers, lily pads, fish and fireflies that pop in as a wave starting at the inflow,
    /// while the dry litter and brown scum it replaces shrink away.
    /// </summary>
    public class BankBloom : MonoBehaviour
    {
        public Vector3 Origin, Center;
        public float Radius;
        readonly List<(GameObject go, float d)> parts = new List<(GameObject, float)>();
        readonly List<GameObject> dead = new List<GameObject>();
        readonly List<Transform> flies = new List<Transform>();
        readonly List<Vector3> flyHome = new List<Vector3>();
        readonly List<Transform> fish = new List<Transform>();
        readonly List<Vector4> fishPath = new List<Vector4>();
        public bool Revived { get; private set; }
        float liveT = -1f;

        public static BankBloom Create(Transform parent, string name, Vector3 origin)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<BankBloom>();
            b.Origin = origin;
            return b;
        }

        /// <summary>Adds a hidden group; it pops in after the wave reaches its distance from the origin.</summary>
        public void AddGroup(string name, MeshBuilder mb, Vector3 center, Material mat = null)
        {
            if (mb == null) return;
            var go = Props.Spawn(name, mb, transform, center, Quaternion.identity, mat ?? MatLib.VLit, false, false);
            go.SetActive(false);
            float d = new Vector2(center.x - Origin.x, center.z - Origin.z).magnitude;
            parts.Add((go, d));
        }

        public void AddDead(string name, MeshBuilder mb, Vector3 center, Material mat = null)
        {
            if (mb == null) return;
            var go = Props.Spawn(name, mb, transform, center, Quaternion.identity, mat ?? MatLib.VLit, false, false);
            dead.Add(go);
        }

        Transform clearPatch;
        float clearR;

        /// <summary>A ragged disc of clean water just above the murky surface; it spreads out from the inflow when the bank revives.</summary>
        public void AddClearPatch(Vector3 center, float radius, int seed)
        {
            var rng = new Rng(seed);
            var mb = new MeshBuilder();
            const int n = 28;
            var ring = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2f / n;
                float r = radius * (0.82f + 0.18f * Mathf.Sin(a * 3f + seed) * 0.6f + rng.R(-0.06f, 0.06f));
                ring[k] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            }
            Color32 c = MeshBuilder.Col(Color.white);
            for (int k = 0; k < n; k++)
                mb.TriDouble(Vector3.zero, ring[k], ring[(k + 1) % n], c);
            Vector3 p = new Vector3(center.x, World.WaterY + 0.035f, center.z);
            var go = Props.Spawn("ClearWater", mb, transform, p, Quaternion.identity, MatLib.Water, false, false);
            MatLib.Tint(go.GetComponent<Renderer>(), new Color(0.46f, 0.74f, 0.84f, 0.85f));
            go.transform.localScale = new Vector3(0.001f, 1f, 0.001f);
            go.SetActive(false);
            clearPatch = go.transform; clearR = radius;
        }

        public void AddFirefly(Vector3 home)
        {
            var mb = new MeshBuilder();
            mb.Ico(Vector3.zero, Vector3.one * 0.07f, 0, new Color(1f, 0.95f, 0.55f), 1f);
            mb.Ico(new Vector3(0, 0.03f, -0.06f), new Vector3(0.05f, 0.03f, 0.07f), 0, new Color(0.35f, 0.3f, 0.2f));
            var f = Props.Spawn("Firefly", mb, transform, home, Quaternion.identity, MatLib.VLit, false, false).transform;
            f.gameObject.SetActive(false);
            flies.Add(f); flyHome.Add(home);
        }

        public void AddFish(Vector3 center, float radius, Color col, float speed)
        {
            var mb = new MeshBuilder();
            Z3Meshes.Fish(mb, col);
            var f = Props.Spawn("Fish", mb, transform, center, Quaternion.identity, MatLib.VLit, false, false).transform;
            f.localScale = Vector3.one * 0.8f;
            f.gameObject.SetActive(false);
            fish.Add(f);
            fishPath.Add(new Vector4(center.x, center.z, radius, speed));
        }

        public void Revive(bool instant)
        {
            if (Revived) return;
            Revived = true;
            liveT = instant ? 10f : 0f;
            if (clearPatch != null) { clearPatch.gameObject.SetActive(true); if (instant) clearPatch.localScale = Vector3.one; }
            foreach (var (go, d) in parts)
            {
                go.SetActive(true);
                if (!instant) Popper.Pop(go, 0.15f + d * 0.11f);
            }
            foreach (var go in dead)
            {
                if (instant) go.SetActive(false);
                else StartCoroutine(Fade(go, 0.1f));
            }
            if (!instant)
            {
                float far = 0f;
                foreach (var (go, d) in parts) far = Mathf.Max(far, d);
                StartCoroutine(Puffs(far));
            }
        }

        IEnumerator Fade(GameObject go, float delay)
        {
            yield return new WaitForSeconds(delay);
            float t = 0f; Vector3 s0 = go.transform.localScale;
            while (t < 1f) { t += Time.deltaTime / 0.6f; go.transform.localScale = s0 * Mathf.Max(0f, 1f - t); yield return null; }
            go.SetActive(false);
        }

        IEnumerator Puffs(float far)
        {
            // soft green puffs travelling outward with the wave
            var idx = new List<int>();
            for (int i = 0; i < parts.Count; i++) idx.Add(i);
            idx.Sort((a, b) => parts[a].d.CompareTo(parts[b].d));
            float t0 = Time.time;
            foreach (int i in idx)
            {
                float due = t0 + 0.15f + parts[i].d * 0.11f;
                while (Time.time < due) yield return null;
                var r = parts[i].go.GetComponent<Renderer>();
                Vector3 c = r != null ? r.bounds.center : parts[i].go.transform.position;
                Fx.Burst(c + Vector3.up * 0.3f, new Color(0.72f, 0.9f, 0.55f), new Color(1f, 0.97f, 0.8f), 8, 1.6f, 0.16f, 0.8f, -0.05f);
                if (i % 3 == 0) AudioFX.I?.Bloom();
            }
        }

        void Update()
        {
            if (liveT < 0f) return;
            liveT += Time.deltaTime;
            float t = Time.time;
            if (clearPatch != null && liveT < 4.5f)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(liveT / 4f));
                clearPatch.localScale = new Vector3(Mathf.Max(0.001f, k), 1f, Mathf.Max(0.001f, k));
            }
            if (clearPatch != null) clearPatch.localRotation = Quaternion.Euler(0f, t * 1.5f, 0f);
            for (int i = 0; i < flies.Count; i++)
            {
                if (!flies[i].gameObject.activeSelf && liveT > 0.6f + i * 0.25f) { flies[i].gameObject.SetActive(true); Popper.Pop(flies[i].gameObject, 0f); }
                Vector3 h = flyHome[i];
                flies[i].localPosition = h + new Vector3(Mathf.Sin(t * 0.7f + i * 2.1f) * 1.1f, Mathf.Sin(t * 1.3f + i) * 0.35f, Mathf.Cos(t * 0.55f + i * 1.3f) * 1.1f);
            }
            for (int i = 0; i < fish.Count; i++)
            {
                if (!fish[i].gameObject.activeSelf && liveT > 1.2f + i * 0.4f) fish[i].gameObject.SetActive(true);
                var p = fishPath[i];
                float a = t * p.w + i * 2.3f;
                Vector3 pos = new Vector3(p.x + Mathf.Cos(a) * p.z, World.WaterY - 0.28f + Mathf.Sin(t * 1.4f + i) * 0.04f, p.y + Mathf.Sin(a) * p.z * 0.7f);
                Vector3 nx = new Vector3(p.x + Mathf.Cos(a + 0.05f * Mathf.Sign(p.w)) * p.z, pos.y, p.y + Mathf.Sin(a + 0.05f * Mathf.Sign(p.w)) * p.z * 0.7f);
                fish[i].localPosition = pos;
                Vector3 d = nx - pos;
                if (d.sqrMagnitude > 1e-6f) fish[i].localRotation = Quaternion.LookRotation(d) * Quaternion.Euler(0, Mathf.Sin(t * 8f + i) * 8f, 0);
            }
        }

        public int ActiveParts { get { int n = 0; foreach (var (go, _) in parts) if (go.activeInHierarchy) n++; return n; } }
        public int PartCount => parts.Count;
    }

    /// <summary>Meshes for the Zone 3 flow parts (human-scale garden junk; robot-scale world).</summary>
    public static class FlowMeshes
    {
        public static readonly Color Hose = new Color(0.33f, 0.6f, 0.36f);
        public static readonly Color HoseStripe = new Color(0.93f, 0.78f, 0.3f);
        public static readonly Color HoseDark = new Color(0.2f, 0.38f, 0.24f);
        public static readonly Color Tape = new Color(0.62f, 0.64f, 0.66f);
        public static readonly Color Steel = new Color(0.7f, 0.72f, 0.74f);
        public static readonly Color Ruler = new Color(0.93f, 0.8f, 0.5f);
        public static readonly Color ValveRed = new Color(0.8f, 0.3f, 0.24f);
        public static readonly Color Scum = new Color(0.42f, 0.4f, 0.24f);
        public static readonly Vector3 SightBottom = new Vector3(0.55f, 1.0f, 0f);
        public const float SightHeight = 1.5f;

        /// <summary>Garden hose along a polyline: tube segments with joint balls, a yellow stripe every few metres.</summary>
        public static void HoseTube(MeshBuilder mb, List<Vector3> pts, float r)
        {
            float run = 0f;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1], d = b - a;
                float len = d.magnitude;
                if (len < 1e-3f) continue;
                Quaternion q = Quaternion.FromToRotation(Vector3.up, d);
                mb.Cylinder(a, r, r, len, 10, q, Pal.Jit(Hose, 0.03f, (i * 7 % 5) * 0.2f), null, 0f, 0f, false);
                mb.Ico(a, Vector3.one * r, 1, Hose);
                // stripe bands
                float s = Mathf.Ceil(run / 2.2f) * 2.2f;
                while (s < run + len)
                {
                    Vector3 p = a + d * ((s - run) / len);
                    mb.Cylinder(p - d.normalized * 0.09f, r * 1.04f, r * 1.04f, 0.18f, 10, q, HoseStripe, null, 0f, 0f, false);
                    s += 2.2f;
                }
                run += len;
            }
            mb.Ico(pts[pts.Count - 1], Vector3.one * r, 1, Hose);
        }

        /// <summary>Tape wrap + brass worm-drive clamp around a hose split (local Z = hose direction).</summary>
        public static void HosePatch(MeshBuilder mb, float r)
        {
            Quaternion along = Quaternion.Euler(90, 0, 0);
            mb.Cylinder(new Vector3(0, 0, -0.55f), r * 1.12f, r * 1.12f, 1.1f, 10, along, Tape, null, 0f, 0f, false);
            for (int k = 0; k < 4; k++)
                mb.Cylinder(new Vector3(0, 0, -0.5f + k * 0.3f), r * 1.15f, r * 1.15f, 0.05f, 10, along, Props.Darken(Tape, 0.12f), null, 0f, 0f, false);
            foreach (float z in new[] { -0.62f, 0.5f })
            {
                mb.Cylinder(new Vector3(0, 0, z), r * 1.2f, r * 1.2f, 0.12f, 12, along, Pal.Brass, null, 0f, 0f, false);
                mb.ChamferBox(new Vector3(r * 1.15f, 0.12f, z + 0.06f), new Vector3(0.16f, 0.2f, 0.18f), 0.03f, Quaternion.identity, Props.Lighten(Pal.Brass, 0.1f));
                mb.Cylinder(new Vector3(r * 1.25f, 0.12f, z + 0.06f), 0.05f, 0.05f, 0.12f, 6, Quaternion.Euler(0, 0, -90), Pal.Iron);
            }
        }

        /// <summary>Brass hose bib with a cross handle (handle built separately). Local -Z = into the can wall, +Z out.</summary>
        public static void TapBody(MeshBuilder mb)
        {
            Quaternion fwd = Quaternion.Euler(90, 0, 0);
            mb.Cylinder(new Vector3(0, 0, -0.5f), 0.22f, 0.22f, 0.9f, 10, fwd, Pal.Brass);
            mb.Cylinder(new Vector3(0, 0, -0.55f), 0.38f, 0.38f, 0.12f, 6, fwd, Props.Darken(Pal.Brass, 0.15f));   // wall nut
            mb.Ico(new Vector3(0, 0, 0.45f), new Vector3(0.36f, 0.4f, 0.4f), 1, Pal.Brass);
            mb.Cylinder(new Vector3(0, 0.25f, 0.45f), 0.14f, 0.12f, 0.35f, 8, Quaternion.identity, Pal.Brass);   // stem
            // spout bending down then hose coupling
            mb.Cylinder(new Vector3(0, -0.1f, 0.7f), 0.2f, 0.2f, 0.4f, 10, fwd, Pal.Brass);
            mb.Cylinder(new Vector3(0, -0.15f, 1.05f), 0.2f, 0.2f, 0.45f, 10, Quaternion.Euler(150, 0, 0), Pal.Brass);
            mb.Cylinder(new Vector3(0, -0.5f, 0.85f), 0.3f, 0.3f, 0.3f, 8, Quaternion.Euler(180, 0, 0), Props.Lighten(Pal.Brass, 0.08f));
        }

        /// <summary>Cross handle (four lobes) around local Y, origin = hub.</summary>
        public static void TapHandle(MeshBuilder mb, Color col, float s)
        {
            mb.Cylinder(Vector3.zero, 0.14f * s, 0.14f * s, 0.18f * s, 8, Quaternion.identity, col);
            for (int k = 0; k < 4; k++)
            {
                Quaternion q = Quaternion.Euler(0, k * 90f, 0);
                mb.ChamferBox(q * new Vector3(0, 0.09f * s, 0.32f * s), new Vector3(0.16f * s, 0.12f * s, 0.5f * s), 0.04f * s, q, col);
                mb.Ico(q * new Vector3(0, 0.09f * s, 0.58f * s), Vector3.one * 0.12f * s, 0, Props.Lighten(col, 0.1f));
            }
        }

        /// <summary>Pistol spray nozzle lying on its side (local +Z = muzzle).</summary>
        public static void Nozzle(MeshBuilder mb)
        {
            Color body = new Color(0.96f, 0.55f, 0.22f), grip = new Color(0.25f, 0.45f, 0.3f);
            Quaternion fwd = Quaternion.Euler(90, 0, 0);
            mb.Cylinder(new Vector3(0, 0.35f, -0.6f), 0.3f, 0.26f, 1.3f, 10, fwd, body);
            mb.Cylinder(new Vector3(0, 0.35f, 0.7f), 0.2f, 0.16f, 0.35f, 10, fwd, Pal.Brass);
            mb.ChamferBox(new Vector3(0, 0.0f, -0.55f), new Vector3(0.28f, 0.75f, 0.36f), 0.06f, Quaternion.Euler(-15, 0, 0), grip);
            mb.ChamferBox(new Vector3(0, 0.05f, -0.15f), new Vector3(0.12f, 0.5f, 0.12f), 0.03f, Quaternion.Euler(-25, 0, 0), Pal.Cream);
            mb.Cylinder(new Vector3(0, 0.35f, -0.95f), 0.28f, 0.28f, 0.35f, 8, fwd, Pal.Brass);
        }

        /// <summary>Kitchen-sink strainer / drain cover (~1.9 wide), steel with holes and rust, a couple of soggy leaves.</summary>
        public static void DrainCover(MeshBuilder mb, Rng rng)
        {
            mb.Cylinder(Vector3.zero, 0.98f, 0.95f, 0.12f, 18, Quaternion.identity, Steel, Props.Lighten(Steel, 0.1f));
            mb.Ring(new Vector3(0, 0.1f, 0), 0.82f, 0.98f, 0.06f, 18, Props.Darken(Steel, 0.08f));
            for (int ring = 0; ring < 2; ring++)
            {
                int n = ring == 0 ? 6 : 12; float rr = ring == 0 ? 0.32f : 0.62f;
                for (int k = 0; k < n; k++)
                {
                    float a = (k + ring * 0.5f) / n * Mathf.PI * 2f;
                    mb.Cylinder(new Vector3(Mathf.Cos(a) * rr, 0.115f, Mathf.Sin(a) * rr), 0.07f, 0.07f, 0.02f, 6, Quaternion.identity, Pal.RobotDark);
                }
            }
            mb.Cylinder(new Vector3(0, 0.1f, 0), 0.16f, 0.12f, 0.22f, 8, Quaternion.identity, Props.Darken(Steel, 0.15f));
            mb.Ico(new Vector3(0, 0.36f, 0), Vector3.one * 0.12f, 0, Steel);
            for (int k = 0; k < 5; k++)
            {
                float a = rng.R(0, Mathf.PI * 2f), rr = rng.R(0.2f, 0.85f);
                mb.Box(new Vector3(Mathf.Cos(a) * rr, 0.125f, Mathf.Sin(a) * rr), new Vector3(rng.R(0.12f, 0.3f), 0.012f, rng.R(0.1f, 0.25f)),
                    Quaternion.Euler(0, rng.R(0, 180), 0), Pal.Jit(Pal.Rust, 0.1f, rng.F()));
            }
            for (int k = 0; k < 3; k++)
                Props.Leaf(mb, new Vector3(rng.R(-0.6f, 0.6f), 0.14f, rng.R(-0.6f, 0.6f)), Quaternion.Euler(-4, rng.R(0, 360), 0), rng.R(0.6f, 0.9f), 0.35f, 0.04f, 4,
                    (u, sd) => sd == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
        }

        /// <summary>Stone-lined inlet pit at the pond edge (origin = rim centre, ground).</summary>
        public static void InletPit(MeshBuilder mb, Rng rng, float r)
        {
            mb.Cylinder(new Vector3(0, -0.45f, 0), r * 0.9f, r * 0.95f, 0.42f, 14, Quaternion.identity, new Color(0.24f, 0.2f, 0.16f), new Color(0.2f, 0.17f, 0.13f));
            for (int k = 0; k < 11; k++)
            {
                float a = k / 11f * Mathf.PI * 2f;
                Props.Pebble(mb, new Vector3(Mathf.Cos(a) * r, -0.05f, Mathf.Sin(a) * r), rng.R(0.3f, 0.42f), rng, Pal.Jit(Pal.Stone, 0.07f, rng.F()));
            }
        }

        /// <summary>A flat ribbon segment (water surface) from a to b.</summary>
        public static void RibbonSeg(MeshBuilder mb, Vector3 a, Vector3 b, float w)
        {
            Vector3 d = b - a; d.y = 0f;
            if (d.sqrMagnitude < 1e-5f) return;
            Vector3 s = Vector3.Cross(Vector3.up, d.normalized) * w * 0.5f;
            Color32 c = MeshBuilder.Col(Color.white);
            a += Vector3.up * RibbonLift; b += Vector3.up * RibbonLift;
            mb.QuadRaw(a - s, a + s, b + s, b - s, c);
            mb.QuadRaw(a - s, b - s, b + s, a + s, c);
        }

        public const float RibbonLift = 0.15f;

        /// <summary>White foam lines along both edges plus a few ripple dashes (opaque, rides with a water chunk).</summary>
        public static void RibbonFoam(MeshBuilder mb, Vector3 a, Vector3 b, float w, int k)
        {
            Vector3 d = b - a; d.y = 0f;
            if (d.sqrMagnitude < 1e-5f) return;
            Vector3 f = d.normalized, s = Vector3.Cross(Vector3.up, f);
            Color foam = new Color(0.93f, 0.97f, 1f);
            a += Vector3.up * (RibbonLift + 0.015f); b += Vector3.up * (RibbonLift + 0.015f);
            foreach (float sd in new[] { -1f, 1f })
            {
                Vector3 e0 = a + s * sd * w * 0.5f, e1 = b + s * sd * w * 0.5f;
                Vector3 inw = -s * sd * (0.1f + 0.05f * Mathf.Sin(k * 1.7f + sd));
                mb.QuadRaw(e0, e1, e1 + inw, e0 + inw, MeshBuilder.Col(foam));
                mb.QuadRaw(e0, e0 + inw, e1 + inw, e1, MeshBuilder.Col(foam));
            }
            if (k % 2 == 0)
            {
                Vector3 m = Vector3.Lerp(a, b, 0.5f) + s * w * 0.18f * Mathf.Sin(k * 2.3f);
                Vector3 h = s * w * 0.16f, l = f * 0.05f;
                mb.QuadRaw(m - h - l, m + h - l, m + h + l, m - h + l, MeshBuilder.Col(new Color(0.85f, 0.94f, 1f)));
            }
        }

        /// <summary>Dry stream bed: dark wet-soil strip with pebble edges (origin world).</summary>
        public static void StreamBed(MeshBuilder mb, List<Vector3> path, float w, Rng rng)
        {
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector3 a = path[i] + Vector3.up * 0.09f, b = path[i + 1] + Vector3.up * 0.09f;
                Vector3 d = b - a; d.y = 0;
                if (d.sqrMagnitude < 1e-5f) continue;
                Vector3 s = Vector3.Cross(Vector3.up, d.normalized) * (w * 0.5f + 0.25f);
                Color c = Pal.Jit(new Color(0.33f, 0.27f, 0.2f), 0.05f, (i % 4) * 0.3f);
                mb.QuadRaw(a - s, a + s, b + s, b - s, MeshBuilder.Col(c));
                mb.QuadRaw(a - s, b - s, b + s, a + s, MeshBuilder.Col(c));
                if (i % 2 == 0)
                    foreach (float sd in new[] { -1f, 1f })
                        Props.Pebble(mb, Vector3.Lerp(a, b, rng.R(0.2f, 0.8f)) + s * sd * rng.R(1.05f, 1.25f), rng.R(0.22f, 0.4f), rng, Pal.Jit(Pal.Stone, 0.07f, rng.F()));
            }
        }

        /// <summary>Sluice: two wooden-ruler posts, a cross beam, a tin gate plate (built separately) and a crank wheel (separate).
        /// Local X = across the stream, Z = downstream. Origin = stream bed centre.</summary>
        public static void SluiceFrame(MeshBuilder mb, float span)
        {
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 c = new Vector3(sx * (span * 0.5f + 0.2f), 1.5f, 0);
                mb.ChamferBox(c, new Vector3(0.36f, 3.6f, 0.9f), 0.05f, Quaternion.identity, Ruler);
                for (int k = 0; k < 14; k++)
                    mb.Box(c + new Vector3(-sx * 0.0f, -1.6f + k * 0.24f, 0.46f), new Vector3(0.3f, 0.03f, 0.01f) * (k % 5 == 0 ? 1f : 0.6f) + new Vector3(0, 0, 0.01f),
                        Quaternion.identity, Pal.WoodDark);
                // slot
                mb.Box(c + new Vector3(-sx * 0.19f, 0, 0), new Vector3(0.06f, 3.5f, 0.2f), Quaternion.identity, Props.Darken(Ruler, 0.35f));
                Props.Pebble(mb, new Vector3(sx * (span * 0.5f + 0.5f), 0f, 0.6f), 0.45f, new Rng(sx > 0 ? 3 : 4), Pal.Stone);
                Props.Pebble(mb, new Vector3(sx * (span * 0.5f + 0.6f), 0f, -0.5f), 0.4f, new Rng(sx > 0 ? 5 : 6), Pal.StoneDark);
            }
            mb.ChamferBox(new Vector3(0, 3.35f, 0), new Vector3(span + 1.2f, 0.32f, 0.7f), 0.05f, Quaternion.identity, Props.Darken(Ruler, 0.08f));
            for (int k = 0; k < 10; k++)
                mb.Box(new Vector3(-span * 0.5f - 0.4f + k * (span + 0.8f) / 9f, 3.35f, 0.36f), new Vector3(0.02f, 0.2f, 0.01f), Quaternion.identity, Pal.WoodDark);
            // threaded rod
            mb.Cylinder(new Vector3(0, 2.2f, 0), 0.07f, 0.07f, 2.2f, 6, Quaternion.identity, Pal.Iron);
            mb.Cylinder(new Vector3(0, 3.5f, 0), 0.22f, 0.22f, 0.25f, 6, Quaternion.identity, Pal.Brass);
        }

        public static void SluiceGate(MeshBuilder mb, float span)
        {
            mb.ChamferBox(new Vector3(0, 0.85f, 0), new Vector3(span + 0.3f, 1.7f, 0.12f), 0.03f, Quaternion.identity, Z3Meshes.Tin, 0f, Props.Lighten(Z3Meshes.Tin, 0.1f));
            for (int k = 0; k < 3; k++)
                mb.Box(new Vector3(0, 0.3f + k * 0.55f, 0.07f), new Vector3(span + 0.2f, 0.06f, 0.03f), Quaternion.identity, Z3Meshes.TinDark);
            foreach (float x in new[] { -span * 0.5f, span * 0.5f })
            foreach (float y in new[] { 0.2f, 1.5f })
                mb.Ico(new Vector3(x, y, 0.08f), Vector3.one * 0.06f, 0, Pal.Brass);
            mb.Box(new Vector3(0, 0.25f, 0.075f), new Vector3(span * 0.8f, 0.3f, 0.02f), Quaternion.identity, Color.Lerp(Z3Meshes.Tin, Pal.Rust, 0.5f));
        }

        /// <summary>Spoked handwheel in the local XZ plane (spin around Y).</summary>
        public static void HandWheel(MeshBuilder mb, float r, Color col)
        {
            mb.Ring(Vector3.zero, r * 0.82f, r, r * 0.14f, 16, col);
            for (int k = 0; k < 5; k++)
                mb.Box(new Vector3(0, r * 0.07f, 0), new Vector3(r * 1.7f, r * 0.08f, r * 0.1f), Quaternion.Euler(0, k * 36f, 0), Props.Darken(col, 0.1f));
            mb.Cylinder(new Vector3(0, -r * 0.05f, 0), r * 0.2f, r * 0.2f, r * 0.24f, 8, Quaternion.identity, Pal.Brass);
            mb.Cylinder(new Vector3(r * 0.9f, r * 0.1f, 0), r * 0.07f, r * 0.06f, r * 0.45f, 6, Quaternion.identity, Pal.WoodDark);   // knob
        }

        /// <summary>Copper standpipe with an enamel funnel and a glass sight tube (local origin = ground).</summary>
        public static void PrimeStand(MeshBuilder mb, MeshBuilder glass)
        {
            Color cu = new Color(0.8f, 0.5f, 0.32f);
            Color enamel = new Color(0.92f, 0.9f, 0.82f);
            mb.ChamferBox(new Vector3(0, 0.15f, 0), new Vector3(1.3f, 0.3f, 1.3f), 0.06f, Quaternion.identity, Pal.StoneDark, 0f, Pal.Stone);
            mb.Cylinder(new Vector3(0, 0.3f, 0), 0.18f, 0.18f, 2.75f, 10, Quaternion.identity, cu);
            foreach (float y in new[] { 0.5f, 2.6f })
                mb.Cylinder(new Vector3(0, y, 0), 0.24f, 0.24f, 0.12f, 6, Quaternion.identity, Props.Darken(cu, 0.15f));
            // enamel funnel with a dark rim
            mb.Lathe(new Vector3(0, 3.0f, 0), new[] { new Vector2(0.2f, 0f), new Vector2(0.35f, 0.15f), new Vector2(0.75f, 0.55f), new Vector2(0.78f, 0.62f) }, 14, 0, 360, enamel);
            mb.Lathe(new Vector3(0, 3.0f, 0), new[] { new Vector2(0.2f, 0f), new Vector2(0.35f, 0.15f), new Vector2(0.72f, 0.55f) }, 14, 0, 360, Props.Darken(enamel, 0.25f), true);
            mb.Ring(new Vector3(0, 3.6f, 0), 0.72f, 0.82f, 0.06f, 14, new Color(0.2f, 0.3f, 0.45f));
            // sight glass on brackets beside the pipe
            Vector3 sb = SightBottom;
            mb.Cylinder(sb + Vector3.down * 0.15f, 0.26f, 0.26f, 0.15f, 10, Quaternion.identity, Pal.Brass);
            mb.Cylinder(sb + Vector3.up * SightHeight, 0.26f, 0.26f, 0.15f, 10, Quaternion.identity, Pal.Brass);
            mb.Box(new Vector3(0.28f, sb.y - 0.07f, 0), new Vector3(0.4f, 0.1f, 0.1f), Quaternion.identity, Pal.Brass);
            mb.Box(new Vector3(0.28f, sb.y + SightHeight + 0.07f, 0), new Vector3(0.4f, 0.1f, 0.1f), Quaternion.identity, Pal.Brass);
            for (int k = 1; k < 5; k++)
                mb.Box(sb + new Vector3(0.25f, k * SightHeight / 5f, 0), new Vector3(0.02f, 0.03f, 0.12f), Quaternion.identity, Pal.RobotDark);
            glass.Cylinder(sb, 0.24f, 0.24f, SightHeight, 10, Quaternion.identity, Pal.Glass, null, 0f, 0f, false);
        }

        /// <summary>Iron pipe stub with a red handwheel bracket (wheel built separately at local (0, 2.1, 0) facing +Z).</summary>
        public static void MainValveBody(MeshBuilder mb)
        {
            mb.ChamferBox(new Vector3(0, 0.15f, 0), new Vector3(1.4f, 0.3f, 1.4f), 0.06f, Quaternion.identity, Pal.StoneDark, 0f, Pal.Stone);
            mb.Cylinder(new Vector3(0, 0.3f, 0), 0.32f, 0.32f, 1.6f, 10, Quaternion.identity, Z3Meshes.PumpGreen);
            mb.Ico(new Vector3(0, 1.95f, 0), new Vector3(0.5f, 0.42f, 0.5f), 1, Z3Meshes.PumpGreen);
            mb.Cylinder(new Vector3(0, 1.95f, 0), 0.12f, 0.12f, 0.75f, 8, Quaternion.Euler(90, 0, 0), Pal.Brass);
            foreach (float y in new[] { 0.35f, 1.6f })
                mb.Cylinder(new Vector3(0, y, 0), 0.42f, 0.42f, 0.12f, 8, Quaternion.identity, Pal.Brass);
            // pipe elbow toward the pump (-Z)
            mb.Cylinder(new Vector3(0, 0.7f, 0), 0.26f, 0.26f, 1.1f, 8, Quaternion.Euler(-90, 0, 0), Z3Meshes.PumpGreen);
        }

        /// <summary>Floating junk: 0 crown cap on a leaf raft, 1 ring-pull + straw + leaves, 2 half-sunk tea strainer.</summary>
        public static void Debris(MeshBuilder mb, int kind, Rng rng)
        {
            // soggy leaf raft + foam beads under every kind
            for (int k = 0; k < 4; k++)
                Props.Leaf(mb, new Vector3(rng.R(-0.5f, 0.5f), 0.02f, rng.R(-0.5f, 0.5f)), Quaternion.Euler(-3, rng.R(0, 360), 0), rng.R(0.8f, 1.2f), 0.45f, 0.03f, 4,
                    (u, sd) => sd == 0 ? Color.Lerp(Pal.DryLeaf, Scum, 0.3f) : Pal.DryLeafDark);
            for (int k = 0; k < 9; k++)
            {
                float a = k / 9f * Mathf.PI * 2f;
                mb.Ico(new Vector3(Mathf.Cos(a) * 1.0f, 0.0f, Mathf.Sin(a) * 0.9f), Vector3.one * rng.R(0.06f, 0.11f), 0, new Color(0.9f, 0.9f, 0.82f));
            }
            if (kind == 0)
            {
                // crimped crown cap (bottle cap), red top, tipped
                Quaternion tip = Quaternion.Euler(12, 0, 8);
                mb.Cylinder(new Vector3(0.1f, 0.05f, 0), 0.52f, 0.5f, 0.2f, 20, tip, new Color(0.78f, 0.76f, 0.72f), new Color(0.82f, 0.22f, 0.2f));
                for (int k = 0; k < 20; k++)
                {
                    float a = k / 20f * Mathf.PI * 2f;
                    mb.Box(new Vector3(0.1f, 0.05f, 0) + tip * new Vector3(Mathf.Cos(a) * 0.54f, 0.08f, Mathf.Sin(a) * 0.54f), new Vector3(0.06f, 0.16f, 0.06f), tip * Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0), new Color(0.72f, 0.7f, 0.66f));
                }
                mb.Ring(new Vector3(0.1f, 0.26f, 0), 0.2f, 0.32f, 0.02f, 12, Pal.Cream);
            }
            else if (kind == 1)
            {
                // ring-pull tab + bent drinking straw
                mb.Ring(new Vector3(-0.2f, 0.06f, 0.1f), 0.18f, 0.3f, 0.05f, 12, new Color(0.78f, 0.8f, 0.82f));
                mb.ChamferBox(new Vector3(0.25f, 0.08f, 0.1f), new Vector3(0.45f, 0.05f, 0.3f), 0.02f, Quaternion.Euler(0, 10, 0), new Color(0.78f, 0.8f, 0.82f));
                mb.Cylinder(new Vector3(-0.7f, 0.1f, -0.3f), 0.07f, 0.07f, 1.3f, 8, Quaternion.Euler(0, 0, -86), new Color(0.95f, 0.5f, 0.6f));
                mb.Cylinder(new Vector3(0.6f, 0.15f, -0.3f), 0.07f, 0.07f, 0.5f, 8, Quaternion.Euler(30, 0, -50), new Color(0.95f, 0.5f, 0.6f));
                mb.Cylinder(new Vector3(-0.2f, 0.12f, -0.35f), 0.075f, 0.075f, 0.15f, 8, Quaternion.Euler(0, 0, -70), new Color(0.98f, 0.97f, 0.95f));
            }
            else
            {
                // tea strainer bowl half sunk with its handle sticking up
                mb.Lathe(new Vector3(0, -0.25f, 0), new[] { new Vector2(0.05f, 0f), new Vector2(0.35f, 0.08f), new Vector2(0.55f, 0.28f), new Vector2(0.6f, 0.42f) }, 14, 0, 360, Steel);
                mb.Ring(new Vector3(0, 0.15f, 0), 0.55f, 0.65f, 0.05f, 14, Props.Darken(Steel, 0.1f));
                for (int k = -2; k <= 2; k++)
                    mb.Box(new Vector3(k * 0.2f, 0.13f, 0), new Vector3(0.02f, 0.02f, 1.0f - Mathf.Abs(k) * 0.15f), Quaternion.identity, Props.Darken(Steel, 0.25f));
                mb.ChamferBox(new Vector3(0.95f, 0.35f, 0), new Vector3(0.75f, 0.06f, 0.14f), 0.02f, Quaternion.Euler(0, 0, 28), Steel);
                mb.Ico(new Vector3(0.1f, 0.18f, 0.1f), new Vector3(0.35f, 0.08f, 0.3f), 0, new Color(0.35f, 0.42f, 0.25f));
            }
        }

        /// <summary>Brown-green scum patch on the water (removed when the bank revives).</summary>
        public static void ScumPatch(MeshBuilder mb, Vector3 c, float r, Rng rng)
        {
            int n = 9;
            for (int k = 0; k < n; k++)
            {
                float a0 = k / (float)n * Mathf.PI * 2f, a1 = (k + 1) / (float)n * Mathf.PI * 2f;
                float r0 = r * (0.7f + 0.3f * Noise.Hash01(k, 1, 2, (int)(c.x * 10))), r1 = r * (0.7f + 0.3f * Noise.Hash01((k + 1) % n, 1, 2, (int)(c.x * 10)));
                mb.TriDouble(c, c + new Vector3(Mathf.Cos(a0) * r0, 0, Mathf.Sin(a0) * r0), c + new Vector3(Mathf.Cos(a1) * r1, 0, Mathf.Sin(a1) * r1),
                    MeshBuilder.Col(Pal.Jit(Scum, 0.08f, rng.F())));
            }
        }

        /// <summary>Low moss cushion (flattened faceted blob).</summary>
        public static void MossCushion(MeshBuilder mb, Vector3 c, float r, Rng rng)
        {
            Color a = Pal.Jit(Pal.Moss, 0.08f, rng.F()), b = Pal.MossDark;
            mb.Ico(c + Vector3.up * r * 0.12f, new Vector3(r, r * 0.32f, r * rng.R(0.75f, 1.05f)), 1, a, 0f, 0.15f, rng.I(0, 999),
                d => d.y > 0.4f ? Props.Lighten(a, 0.08f) : b, Quaternion.Euler(0, rng.R(0, 360), 0));
        }

        public static ParticleSystem Leak(Transform parent, Vector3 local)
        {
            var ps = Fx.Make("Leak", parent, local);
            var m = ps.main;
            m.loop = true; m.startLifetime = 0.6f; m.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.0f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f); m.startColor = new Color(0.75f, 0.9f, 1f, 0.8f);
            m.gravityModifier = 1f; m.maxParticles = 40; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 16f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 20f; sh.radius = 0.05f; sh.rotation = new Vector3(-90f, 0, 0);
            ps.Play();
            return ps;
        }
    }
}
