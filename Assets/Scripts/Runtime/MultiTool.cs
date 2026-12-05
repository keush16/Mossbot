using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// 3-mode multitool (GDD §3): ① 자석 분해/흡입 ② 물 분사 ③ 수리 빔. Hold LMB to fire at the aimed target.
    /// </summary>
    public class MultiTool : MonoBehaviour
    {
        public int Mode = 1;
        public Target Aimed;          // what the crosshair/assist currently points at
        public Target Active;         // what the beam is working on
        public bool Firing, Spraying;
        LineRenderer beam;
        ParticleSystem spray;
        RobotModel model;
        Camera cam;
        float sprayAcc;
        ToolHolder holder;
        public static readonly string[] ModeNames = { "", "자석 흡입", "물 분사", "수리 빔" };
        public static readonly Color[] ModeColors =
        {
            Color.white, new Color(0.55f, 0.95f, 0.85f), new Color(0.55f, 0.8f, 1f), new Color(1f, 0.82f, 0.45f)
        };

        public static MultiTool Create(RobotModel model, Camera cam)
        {
            var t = model.gameObject.AddComponent<MultiTool>();
            t.model = model;
            t.cam = cam;
            var go = new GameObject("Beam");
            go.layer = 2;
            go.transform.SetParent(model.transform, false);
            t.beam = go.AddComponent<LineRenderer>();
            t.beam.sharedMaterial = MatLib.Particle;
            t.beam.positionCount = 14;
            t.beam.widthCurve = new AnimationCurve(new Keyframe(0, 0.07f), new Keyframe(0.5f, 0.16f), new Keyframe(1, 0.1f));
            t.beam.useWorldSpace = true;
            t.beam.textureMode = LineTextureMode.Stretch;
            t.beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.beam.enabled = false;
            t.holder = ToolHolder.Attach(model);
            t.holder.Tick(t.Mode, false, false, 0f);
            t.spray = Fx.Spray(model.ToolTip, Vector3.zero);
            return t;
        }

        public void SetMode(int m)
        {
            if (m < 1 || m > 3 || m == Mode) return;
            Mode = m;
            AudioFX.I?.Tok();
        }

        public void Cycle(int dir)
        {
            int m = Mode + dir;
            if (m < 1) m = 3;
            if (m > 3) m = 1;
            SetMode(m);
        }

        Target FindTarget(Vector3 robotPos)
        {
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            Target best = null;
            float range = Tuning.MagnetRange;
            if (Physics.SphereCast(ray, 0.3f, out RaycastHit hit, 40f, ~((1 << 8) | (1 << 2) | (1 << 9)), QueryTriggerInteraction.Ignore))
            {
                var t = hit.collider.GetComponentInParent<Target>();
                if (t != null && Vector3.Distance(robotPos, ClosestPoint(t, robotPos)) <= range + 0.5f) best = t;
            }
            if (best != null) return best;
            // aim assist: closest target in a small cone around the crosshair, within range
            float bestScore = 14f;
            foreach (var t in Target.All)
            {
                if (t == null || t.Done && t.PreferredMode == 0) continue;
                Vector3 p = t.AimPoint;
                if (Vector3.Distance(robotPos, p) > range) continue;
                Vector3 to = p - ray.origin;
                float ang = Vector3.Angle(ray.direction, to);
                if (ang < bestScore) { bestScore = ang; best = t; }
            }
            return best;
        }

        static Vector3 ClosestPoint(Target t, Vector3 p)
        {
            var c = t.GetComponent<Collider>();
            return c != null ? c.ClosestPoint(p) : t.AimPoint;
        }

        /// <summary>Returns battery drain per second this frame.</summary>
        public float Tick(bool fire, float dt, bool allowSpray)
        {
            var g = Game.I;
            Vector3 robotPos = model.transform.position + Vector3.up * 0.6f;
            Aimed = FindTarget(robotPos);
            Firing = fire;
            Spraying = false;
            float drain = 0f;

            // Keep a started repair/magnet beam locked while the button is held and the
            // target is still in range. Otherwise the big fountain mesh steals the
            // spherecast for one frame and OnBeamEnd resets a 3s repair to zero.
            if (fire && Active != null && Active.AcceptsMode(Mode))
            {
                float keep = Vector3.Distance(robotPos, ClosestPoint(Active, robotPos));
                if (keep <= Tuning.MagnetRange + 1.5f)
                    Aimed = Active;
            }

            if (Active != null && (!fire || Active != Aimed || !Active.AcceptsMode(Mode)))
            {
                Active.OnBeamEnd();
                Active = null;
            }

            bool beamOn = false;
            Vector3 beamEnd = Vector3.zero;
            if (fire)
            {
                if (Mode == 2)
                {
                    if (allowSpray && g.Tank.TryUse(Tuning.SprayWaterPerSec * dt))
                    {
                        Spraying = true;
                        drain = Tuning.ToolDrain;
                        if (Aimed != null && Aimed.AcceptsMode(2))
                        {
                            Active = Aimed;
                            Aimed.OnBeam(2, dt);
                        }
                    }
                    else if (InputWrap.FireDown) { g.Hud.Toast("물이 없어요. 물웅덩이에서 자석(1)으로 흡입하세요", true); AudioFX.I?.Deny(); }
                }
                else if (Aimed != null && Aimed.AcceptsMode(Mode))
                {
                    if (Aimed.OnBeam(Mode, dt))
                    {
                        Active = Aimed;
                        beamOn = true;
                        beamEnd = Aimed.AimPoint;
                        drain = Tuning.ToolDrain;
                    }
                }
                else if (InputWrap.FireDown && Aimed != null && Aimed.PreferredMode > 0 && Aimed.PreferredMode != Mode)
                {
                    g.Hud.Toast(Aimed.Label + ": " + Aimed.ModeHint, true);
                }
            }

            // spray particles
            var em = spray.emission;
            em.rateOverTime = Spraying ? 140f : 0f;
            if (Spraying)
            {
                Vector3 aimPoint = Aimed != null && Aimed.AcceptsMode(2) ? Aimed.AimPoint : cam.transform.position + cam.transform.forward * 12f;
                spray.transform.rotation = Quaternion.LookRotation((aimPoint - model.ToolTip.position).normalized + Vector3.up * 0.12f);
                sprayAcc += dt;
            }

            // beam visual
            beam.enabled = beamOn;
            if (beamOn)
            {
                Color c = ModeColors[Mode];
                c.a = 0.85f;
                Color c2 = Color.Lerp(c, Color.white, 0.5f);
                c2.a = 0.55f;
                beam.startColor = c;
                beam.endColor = c2;
                Vector3 a = model.ToolTip.position, b = beamEnd;
                Vector3 side = Vector3.Cross((b - a).normalized, Vector3.up).normalized;
                for (int i = 0; i < beam.positionCount; i++)
                {
                    float u = i / (float)(beam.positionCount - 1);
                    float w = Mathf.Sin(u * Mathf.PI) * 0.12f * Mathf.Sin(Time.time * 25f + u * 12f);
                    Vector3 p = Vector3.Lerp(a, b, u) + side * w + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.15f;
                    beam.SetPosition(i, p);
                }
            }
            AudioFX.I?.SetLoops(beamOn && Mode == 1, Spraying, beamOn && Mode == 3, g.Charging, g.CartMotor);
            if (holder != null) holder.Tick(Mode, fire, beamOn || Spraying, dt);
            return drain;
        }

        public void StopAll()
        {
            if (Active != null) Active.OnBeamEnd();
            Active = null;
            beam.enabled = false;
            var em = spray.emission;
            em.rateOverTime = 0f;
            Firing = Spraying = false;
            if (holder != null) holder.Relax();
        }
    }
}
