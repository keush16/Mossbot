using UnityEngine;

namespace MossBot
{
    /// <summary>Particle presets (soft, alpha-blended: no additive blow-outs).</summary>
    public static class Fx
    {
        public static ParticleSystem Make(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.layer = 2;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MatLib.Particle;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var main = ps.main;
            main.playOnAwake = true;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            return ps;
        }

        static Gradient Fade(Color c, float peak = 1f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.25f), new GradientAlphaKey(peak, 0.6f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        public static ParticleSystem DustMotes(Transform parent, Vector3 center, Vector3 size, int max = 400)
        {
            var ps = Make("DustMotes", parent, center);
            var m = ps.main;
            m.loop = true;
            m.duration = 10f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.15f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            m.startColor = new Color(1f, 0.95f, 0.82f, 1f);
            m.maxParticles = max;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.prewarm = true;
            var e = ps.emission;
            e.rateOverTime = max / 11f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = size;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(new Color(1f, 0.96f, 0.85f), 0.55f);
            var n = ps.noise;
            n.enabled = true;
            n.strength = 0.25f;
            n.frequency = 0.15f;
            n.scrollSpeed = 0.05f;
            ps.Play();
            return ps;
        }

        public static ParticleSystem Sparkle(Transform parent, Vector3 local, float radius, Color c)
        {
            var ps = Make("Sparkle", parent, local);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            m.startSpeed = 0.15f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            m.startColor = c;
            m.maxParticles = 30;
            var e = ps.emission;
            e.rateOverTime = 2.2f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = radius;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.3f, 1), new Keyframe(1, 0)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(Color.white, 0.9f);
            ps.Play();
            return ps;
        }

        public static ParticleSystem Drips(Transform parent, Vector3 top, float area)
        {
            var ps = Make("Drips", parent, top);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = 1.7f;
            m.startSpeed = 0f;
            m.gravityModifier = 0.6f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.22f);
            m.startColor = new Color(0.75f, 0.9f, 1f, 0.85f);
            m.maxParticles = 40;
            var e = ps.emission;
            e.rateOverTime = 3f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = area;
            sh.rotation = new Vector3(90f, 0f, 0f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 1.2f;
            ps.Play();
            return ps;
        }

        public static ParticleSystem Spray(Transform parent, Vector3 local)
        {
            var ps = Make("Spray", parent, local);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(7f, 9f);
            m.gravityModifier = 0.9f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            m.startColor = new Color(0.7f, 0.88f, 1f, 0.8f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 300;
            var e = ps.emission;
            e.rateOverTime = 0f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 7f;
            sh.radius = 0.03f;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(1, 1.6f)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(new Color(0.75f, 0.9f, 1f), 0.8f);
            ps.Play();
            return ps;
        }

        public static ParticleSystem Fountain(Transform parent, Vector3 local, float speed, float rate, float angle)
        {
            var ps = Make("FountainJet", parent, local);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.3f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.85f, speed);
            m.gravityModifier = 1f;
            m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            m.startColor = new Color(0.78f, 0.92f, 1f, 0.75f);
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 600;
            var e = ps.emission;
            e.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = angle;
            sh.radius = 0.1f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(new Color(0.8f, 0.93f, 1f), 0.75f);
            ps.Play();
            return ps;
        }

        /// <summary>One-shot burst that destroys itself.</summary>
        public static void Burst(Vector3 pos, Color a, Color b, int count, float speed, float size, float life = 0.9f, float gravity = 0.4f)
        {
            var ps = Make("Burst", null, pos);
            var m = ps.main;
            m.loop = false;
            m.duration = 0.2f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            m.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            m.startColor = new ParticleSystem.MinMaxGradient(a, b);
            m.gravityModifier = gravity;
            m.maxParticles = count;
            m.stopAction = ParticleSystemStopAction.Destroy;
            var e = ps.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.2f;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0)));
            ps.Play();
        }

        public static ParticleSystem Sparks(Transform parent, Vector3 local)
        {
            var ps = Make("Sparks", parent, local);
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
            m.startColor = new Color(1f, 0.8f, 0.45f, 1f);
            m.gravityModifier = 1.2f;
            m.maxParticles = 40;
            var e = ps.emission;
            e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, 6, 8, 1, 2.3f) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Hemisphere;
            sh.radius = 0.05f;
            ps.Play();
            return ps;
        }
    }

    /// <summary>A small resource chunk flying from a node into the robot ("톡-톡-톡").</summary>
    public class ItemFly : MonoBehaviour
    {
        Vector3 from;
        Transform to;
        float t, dur;
        System.Action done;
        static Mesh cube;

        public static void Launch(Vector3 from, Transform to, Color c, System.Action onArrive)
        {
            if (cube == null)
            {
                var mb = new MeshBuilder();
                mb.ChamferBox(Vector3.zero, Vector3.one * 0.22f, 0.05f, Quaternion.identity, Color.white);
                cube = mb.ToMesh("ItemCube");
            }
            var go = new GameObject("ItemFly");
            go.layer = 2;
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MatLib.VLitSpec;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MatLib.Tint(mr, c);
            var f = go.AddComponent<ItemFly>();
            f.from = from;
            f.to = to;
            f.dur = Mathf.Clamp(Vector3.Distance(from, to.position) / 9f, 0.18f, 0.6f);
            f.done = onArrive;
            go.transform.position = from;
        }

        void Update()
        {
            t += Time.deltaTime / dur;
            if (to == null) { Destroy(gameObject); return; }
            Vector3 end = to.position + Vector3.up * 0.7f;
            float e = t * t;
            Vector3 p = Vector3.Lerp(from, end, e) + Vector3.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.8f;
            transform.position = p;
            transform.Rotate(400f * Time.deltaTime, 300f * Time.deltaTime, 0f);
            transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.4f, e);
            if (t >= 1f)
            {
                done?.Invoke();
                Destroy(gameObject);
            }
        }
    }
}
