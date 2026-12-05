using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>Anything the multitool can aim at or the robot can press E on.</summary>
    public abstract class Target : MonoBehaviour
    {
        public static readonly List<Target> All = new List<Target>();
        public Vector3 AimOffset = Vector3.up * 0.5f;
        public float InteractRadius = 2.6f;
        public float Progress;      // 0..1 for the HUD ring
        public bool Done;

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        public Vector3 AimPoint => transform.position + AimOffset;
        public abstract string Label { get; }
        public virtual int PreferredMode => 0;          // 0 = none
        public virtual string ModeHint => "";
        public virtual bool AcceptsMode(int mode) => false;
        /// <summary>Returns false if the beam is refused (e.g. missing materials).</summary>
        public virtual bool OnBeam(int mode, float dt) => false;
        public virtual void OnBeamEnd() { }
        public virtual string InteractPrompt => null;
        public virtual void Interact() { }
        /// <summary>Text shown over the object (e.g. "고철 0/2" repair icon).</summary>
        public virtual string Badge => null;
    }

    public class ResourceNode : Target
    {
        public Res Type;
        public int Amount = 1;
        public bool Infinite;
        float shake;
        Transform visual;
        Vector3 baseScale;
        bool dying;
        float dieT;
        ParticleSystem sparkle;

        public static ResourceNode Create(Transform parent, Vector3 pos, Res type, int amount, MeshBuilder mesh, Material mat, float colliderRadius,
            bool sparkles = true)
        {
            var go = new GameObject("Node_" + type);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var vis = Props.Spawn("Visual", mesh, go.transform, Vector3.zero, Quaternion.identity, mat, false);
            var col = go.AddComponent<SphereCollider>();
            col.radius = colliderRadius;
            col.center = Vector3.up * colliderRadius * 0.7f;
            var n = go.AddComponent<ResourceNode>();
            n.Type = type;
            n.Amount = amount;
            n.visual = vis.transform;
            n.baseScale = vis.transform.localScale;
            n.AimOffset = Vector3.up * colliderRadius * 0.7f;
            if (sparkles && type != Res.Water)
                n.sparkle = Fx.Sparkle(go.transform, Vector3.up * colliderRadius, colliderRadius * 0.8f, Color.Lerp(ResInfo.Color(type), Color.white, 0.6f));
            return n;
        }

        public override string Label => ResInfo.Name(Type) + (Infinite ? " (무한)" : " ×" + Amount);
        public override int PreferredMode => 1;
        public override string ModeHint => Type == Res.Water ? "자석(1)으로 물 흡입" : "자석(1)으로 흡입";
        public override bool AcceptsMode(int mode) => mode == 1 && !dying;

        public override bool OnBeam(int mode, float dt)
        {
            if (mode != 1 || dying) return false;
            var g = Game.I;
            shake = 0.06f;
            if (Type == Res.Water)
            {
                if (g.Tank.Full) { g.Hud.Toast("물탱크가 가득 찼어요", true); return false; }
                int whole0 = g.Tank.Whole;
                float got = g.Tank.Add(Tuning.WaterSuckRate * dt);
                if (g.Tank.Whole > whole0) g.PickupJuice(Res.Water);   // one blip + "+1" per whole unit
                g.Progress.GotWater = true;
                Progress = g.Tank.Fraction;
                if (got > 0f && Random.value < dt * 6f)
                    ItemFly.Launch(AimPoint, g.Robot.transform, ResInfo.Color(Res.Water), null);
                return true;
            }
            if (!g.CanReceive(Type))
            {
                g.Hud.Toast("배낭이 가득 찼어요! 거점에 돌아가면 자동으로 보관돼요", true);
                return false;
            }
            Progress += dt * g.MagnetSpeed / Tuning.UnitTime;
            if (Progress >= 1f)
            {
                Progress = 0f;
                if (!Infinite) Amount--;
                var type = Type;
                g.ReserveReceive(type);
                ItemFly.Launch(AimPoint, g.Robot.transform, ResInfo.Color(type), () => g.Receive(type));
                AudioFX.I?.Tok();
                if (Amount <= 0 && !Infinite)
                {
                    dying = true;
                    if (sparkle != null) sparkle.Stop();
                    Fx.Burst(AimPoint, ResInfo.Color(Type), Color.white, 10, 2.5f, 0.15f);
                }
            }
            return true;
        }

        public override void OnBeamEnd() { if (Type != Res.Water) Progress = 0f; }

        void Update()
        {
            if (visual == null) return;
            if (dying)
            {
                dieT += Time.deltaTime * 3f;
                visual.localScale = baseScale * Mathf.Max(0f, 1f - dieT);
                if (dieT >= 1f) Destroy(gameObject);
                return;
            }
            if (shake > 0f)
            {
                shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 0.3f);
                visual.localPosition = Random.insideUnitSphere * shake;
                float s = 1f - 0.08f * Progress;
                visual.localScale = baseScale * s;
            }
            else visual.localPosition = Vector3.zero;
        }
    }

    /// <summary>Repair-beam target (mode 3) that consumes materials when the beam finishes.</summary>
    public abstract class RepairTarget : Target
    {
        public Cost[] Costs;
        public float Duration = 1.6f;
        bool refused;

        public override int PreferredMode => 3;
        public override string ModeHint => "수리 빔(3)을 길게 눌러 수리";
        public override bool AcceptsMode(int mode) => mode == 3 && !Done;

        public override string Badge
        {
            get
            {
                if (Done) return null;
                var g = Game.I;
                var sb = new System.Text.StringBuilder("수리 필요  ");
                for (int i = 0; i < Costs.Length; i++)
                {
                    var c = Costs[i];
                    int have = Mathf.Min(c.Amount, g.Available(c.Type));
                    if (i > 0) sb.Append("  ");
                    sb.Append(ResInfo.Short(c.Type)).Append(' ').Append(have).Append('/').Append(c.Amount);
                }
                return sb.ToString();
            }
        }

        public override bool OnBeam(int mode, float dt)
        {
            if (mode != 3 || Done || refused) return false;
            var g = Game.I;
            if (Progress <= 0f)
            {
                var miss = g.Missing(Costs);
                if (miss.Count > 0)
                {
                    refused = true;
                    AudioFX.I?.Deny();
                    g.Hud.Toast("재료가 부족해요: " + Crafting.MissingText(miss), true);
                    return false;
                }
            }
            Progress += dt / Duration;
            if (Progress >= 1f)
            {
                if (!g.Pay(Costs))
                {
                    Progress = 0f;
                    return false;
                }
                Progress = 1f;
                Done = true;
                OnRepaired();
            }
            return true;
        }

        public override void OnBeamEnd()
        {
            refused = false;
            if (!Done) Progress = 0f;
        }

        protected abstract void OnRepaired();
    }
}
