using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    public enum PotCare { Soil, Prune, Shade }

    /// <summary>
    /// Dry pot with staged care, all done by the player (no timers, pots never die):
    ///   0 dry → water (2) → 1 wet → 흙 고르기 / 가지치기 (3) or 그늘 잎 치우기 (E) → 2 sprout → 꽃 깨우기 (E, needs the
    ///   pot's garden facility: small pots = 햇빛 반사판, big pots = 퇴비 상자) → 3 bloom.
    /// Big pots take up to a whole tank; less water = a smaller bloom. Big pots left half-cared bloom late and small
    /// when the warehouse skylight opens.
    /// </summary>
    public class DryPot : Target
    {
        public Transform PlantRoot;
        public float WaterNeed = 1.3f;   // seconds of spray (× Tuning.SprayWaterPerSec dew)
        public bool Big;
        public PotCare Care;
        public int Stage;                // 0 dry · 1 wet · 2 sprout · 3 bloom
        public bool SmallBloom;
        public float BloomSize = 1f;
        float water, careT, scale = 1f, rimR = 0.8f;
        GameObject wetSoil, crust, twigs, sprout, softSoil;
        Transform shadeLeaf;
        bool shadeMoving;
        const float MinWaterBig = 0.3f, CareTime = 2f;

        public float WaterFrac => Mathf.Clamp01(water / WaterNeed);
        public bool FeedReady => Big ? Game.I.Progress.CompostFixed : Game.I.Progress.ReflectorFixed;

        public void Setup(bool big, PotCare care, float potScale)
        {
            Big = big; Care = care; scale = potScale; rimR = 0.9f * potScale * 0.9f;
            var rng = new Rng((int)(transform.position.x * 37 + transform.position.z * 11));
            // wet dark soil (shown after watering)
            var w = new MeshBuilder();
            w.Cylinder(new Vector3(0, 0.005f, 0), rimR, rimR, 0.04f * scale, 14, Quaternion.identity, new Color(0.32f, 0.23f, 0.16f), new Color(0.3f, 0.22f, 0.15f));
            for (int i = 0; i < 4; i++)
            {
                Vector2 o = rng.InCircle(rimR * 0.7f);
                w.Ico(new Vector3(o.x, 0.05f * scale, o.y), new Vector3(0.09f, 0.04f, 0.09f) * scale, 0, new Color(0.6f, 0.85f, 0.95f), 0.3f);
            }
            wetSoil = Props.Spawn("WetSoil", w, PlantRoot, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false, false);
            wetSoil.SetActive(false);
            if (care == PotCare.Soil)
            {
                // a hard, cracked, pale crust
                var c = new MeshBuilder();
                c.Cylinder(new Vector3(0, 0.01f, 0), rimR * 0.98f, rimR * 0.9f, 0.09f * scale, 10, Quaternion.identity, Pal.SoilDry3, Props.Lighten(Pal.SoilDry3, 0.1f), 0f, rng.R(0, 1));
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f + rng.R(-15, 15);
                    Quaternion q = Quaternion.Euler(0, a, 0);
                    c.Box(q * new Vector3(0, 0.1f * scale, rimR * 0.45f), new Vector3(0.05f * scale, 0.02f, rimR * rng.R(0.5f, 0.9f)), q, Pal.WoodDark);
                }
                for (int i = 0; i < 3; i++)
                {
                    Vector2 o = rng.InCircle(rimR * 0.6f);
                    c.Ico(new Vector3(o.x, 0.12f * scale, o.y), new Vector3(0.16f, 0.08f, 0.13f) * scale, 0, Pal.SoilDry, 0f, 0.2f, i);
                }
                crust = Props.Spawn("Crust", c, PlantRoot, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
                var s = new MeshBuilder();   // loosened soil after 흙 고르기
                for (int i = 0; i < 7; i++)
                {
                    Vector2 o = rng.InCircle(rimR * 0.7f);
                    s.Ico(new Vector3(o.x, 0.04f * scale, o.y), new Vector3(0.2f, 0.09f, 0.2f) * scale, 0, new Color(0.36f, 0.26f, 0.18f), 0f, 0.25f, 10 + i);
                }
                softSoil = Props.Spawn("SoftSoil", s, PlantRoot, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
                softSoil.SetActive(false);
            }
            else if (care == PotCare.Prune)
            {
                // a tangle of dead stems and curled leaves
                var t = new MeshBuilder();
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f + rng.R(-20, 20);
                    Quaternion q = Quaternion.Euler(rng.R(12, 38), a, 0);
                    Vector3 b0 = new Vector3(rng.R(-0.25f, 0.25f), 0, rng.R(-0.25f, 0.25f)) * scale;
                    float len = rng.R(0.9f, 1.5f) * scale;
                    t.Cylinder(b0, 0.05f * scale, 0.015f * scale, len, 4, q, Pal.DryLeafDark);
                    Vector3 tip = b0 + q * Vector3.up * len;
                    t.Cylinder(tip - q * Vector3.up * len * 0.4f, 0.025f * scale, 0.01f, len * 0.45f, 3, q * Quaternion.Euler(0, 0, 40), Pal.WoodDark);
                    Props.Leaf(t, tip, Quaternion.Euler(60, a + 30, 0), 0.35f * scale, 0.2f * scale, 0.04f, 3, (u, sd) => sd == 0 ? Pal.DryLeaf : Pal.DryLeafDark, 0.05f);
                }
                twigs = Props.Spawn("DeadTwigs", t, PlantRoot, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            }
            else
            {
                // a big fallen dry leaf lying over the rim, shading the soil
                var l = new MeshBuilder();
                Props.Leaf(l, Vector3.zero, Quaternion.Euler(-4, 0, 0), 2.6f * scale, 1.5f * scale, 0.22f * scale, 7,
                    (u, sd) => sd == 0 ? Color.Lerp(Pal.DryLeaf, Pal.DryLeafDark, u * 0.5f) : Pal.DryLeafDark, 0.25f * scale);
                l.Cylinder(new Vector3(0, 0.02f, -0.35f * scale), 0.04f * scale, 0.03f * scale, 0.5f * scale, 4, Quaternion.Euler(90, 0, 0), Pal.WoodDark);
                var go = Props.Spawn("ShadeLeaf", l, PlantRoot, new Vector3(-0.2f * scale, 0.14f * scale, -rimR * 1.15f), Quaternion.Euler(-6, rng.R(-12, 12), 4), MatLib.VLit, false);
                shadeLeaf = go.transform;
            }
        }

        public override string Label
        {
            get
            {
                string kind = Big ? "큰 화분" : "작은 화분";
                switch (Stage)
                {
                    case 0: return "마른 " + kind;
                    case 1:
                        string wtr = Big && WaterFrac < 1f ? "  (물 " + Mathf.RoundToInt(WaterFrac * 100f) + "%)" : "";
                        return (Care == PotCare.Soil ? "흙이 딱딱한 " : Care == PotCare.Prune ? "마른 가지가 엉킨 " : "잎에 가려진 ") + kind + wtr;
                    case 2: return "새싹이 돋은 " + kind + (Big && WaterFrac < 1f ? "  (물 " + Mathf.RoundToInt(WaterFrac * 100f) + "%)" : "");
                    default: return SmallBloom ? "작게 핀 " + kind : "활짝 핀 " + kind;
                }
            }
        }

        public override int PreferredMode
        {
            get
            {
                if (Stage == 0) return 2;
                if (Stage == 1 && Care != PotCare.Shade) return 3;
                return 0;
            }
        }

        public override string ModeHint
        {
            get
            {
                if (Stage == 0) return Big ? "물 분사(2) — 많이 줄수록 크게 피어요" : "물 분사(2)로 적시기";
                if (Stage == 1 && Care == PotCare.Soil) return "수리 빔(3)으로 흙 고르기";
                if (Stage == 1 && Care == PotCare.Prune) return "수리 빔(3)으로 가지치기";
                return "";
            }
        }

        public override bool AcceptsMode(int mode)
        {
            if (Stage >= 3) return false;
            if (mode == 2) return Stage == 0 || (Big && WaterFrac < 1f);
            if (mode == 3) return Stage == 1 && Care != PotCare.Shade;
            return false;
        }

        public override string InteractPrompt
        {
            get
            {
                if (Stage == 1 && Care == PotCare.Shade) return shadeMoving ? null : "[E] 그늘 잎 치우기";
                if (Stage == 2) return FeedReady ? "[E] 꽃 깨우기" : (Big ? "퇴비 상자를 고치면 깨울 수 있어요" : "햇빛 반사판을 고치면 깨울 수 있어요");
                return null;
            }
        }

        public override bool OnBeam(int mode, float dt)
        {
            if (!AcceptsMode(mode)) return false;
            if (mode == 2)
            {
                water += dt;
                Progress = WaterFrac;
                if (Stage == 0 && (Big ? WaterFrac >= MinWaterBig : WaterFrac >= 1f)) Watered();
                return true;
            }
            careT += dt;
            Progress = Mathf.Clamp01(careT / CareTime);
            if (careT >= CareTime) CareDone();
            return true;
        }

        public override void OnBeamEnd() { if (Stage >= 1) Progress = Stage == 1 ? Mathf.Clamp01(careT / CareTime) : 0f; }

        void Watered()
        {
            Stage = 1;
            if (Care != PotCare.Soil) { wetSoil.SetActive(true); Popper.Pop(wetSoil, 0f); }
            else if (crust != null) Recolor(crust, 0.75f);
            Fx.Burst(PlantRoot.position + Vector3.up * 0.3f, Pal.Water, Color.white, 10, 1.6f, 0.12f);
            Game.I.OnPotStage(this);
        }

        static void Recolor(GameObject go, float k)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) return;
            var m = mf.mesh;
            var c = m.colors32;
            for (int i = 0; i < c.Length; i++) { c[i].r = (byte)(c[i].r * k); c[i].g = (byte)(c[i].g * k); c[i].b = (byte)(c[i].b * k); }
            m.colors32 = c;
        }

        void CareDone()
        {
            if (Stage != 1) return;
            Stage = 2;
            Progress = 0f;
            Vector3 top = PlantRoot.position + Vector3.up * 0.4f * scale;
            if (crust != null) { Destroy(crust); softSoil.SetActive(true); Popper.Pop(softSoil, 0f); wetSoil.SetActive(true); Fx.Burst(top, Pal.SoilDry, Pal.SoilDry3, 14, 2f, 0.14f); }
            if (twigs != null) { Destroy(twigs); wetSoil.SetActive(true); Fx.Burst(top + Vector3.up * 0.5f, Pal.DryLeaf, Pal.DryLeafDark, 18, 2.6f, 0.16f); }
            // a sprout: two round seed leaves
            var s = new MeshBuilder();
            s.Cylinder(Vector3.zero, 0.04f, 0.03f, 0.55f, 5, Quaternion.identity, Pal.Grass2);
            Props.Leaf(s, new Vector3(0, 0.5f, 0), Quaternion.Euler(-35, 90, 0), 0.42f, 0.32f, 0.06f, 4, (u, sd) => sd == 0 ? Pal.Grass3 : Pal.Grass2);
            Props.Leaf(s, new Vector3(0, 0.5f, 0), Quaternion.Euler(-35, -90, 0), 0.42f, 0.32f, 0.06f, 4, (u, sd) => sd == 0 ? Pal.Grass3 : Pal.Grass2);
            sprout = Props.Spawn("Sprout", s, PlantRoot, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            sprout.transform.localScale = Vector3.one * scale;
            Popper.Pop(sprout, 0.15f, true);
            Game.I.OnPotStage(this);
        }

        public override void Interact()
        {
            if (Stage == 1 && Care == PotCare.Shade && !shadeMoving) { StartCoroutine(SlideLeafOff()); return; }
            if (Stage == 2)
            {
                if (!FeedReady) { AudioFX.I?.Deny(); Game.I.Hud.Toast(Big ? "퇴비 상자가 고장 나 있어요" : "햇빛이 모자라요 — 반사판", true); return; }
                Game.I.OnPotWake(this);
                float size = Big ? 0.62f + 0.38f * WaterFrac : 1f;
                Bloom(size, size < 0.9f, false);
            }
        }

        IEnumerator SlideLeafOff()
        {
            shadeMoving = true;
            Vector3 p0 = shadeLeaf.localPosition;
            Quaternion r0 = shadeLeaf.localRotation;
            Vector3 p1 = p0 + new Vector3(0.4f * scale, -1.55f * scale, -1.1f * scale);
            Quaternion r1 = r0 * Quaternion.Euler(-70f, 25f, 15f);
            float t = 0f;
            AudioFX.I?.Pop();
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / 0.9f);
                float e = t * t * (3f - 2f * t);
                shadeLeaf.localPosition = Vector3.Lerp(p0, p1, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.4f * scale;
                shadeLeaf.localRotation = Quaternion.Slerp(r0, r1, e);
                yield return null;
            }
            // the leaf now lies on the ground beside the pot
            shadeLeaf.SetParent(transform.parent, true);
            Fx.Burst(PlantRoot.position, Pal.DryLeaf, Color.white, 10, 1.5f, 0.12f);
            wetSoil.SetActive(true);
            shadeMoving = false;
            CareDone();
        }

        /// <summary>Old-style instant bloom (capture / debug).</summary>
        public void Bloom(bool silent) => Bloom(1f, false, silent);

        public void Bloom(float size, bool small, bool silent)
        {
            if (Stage >= 3) return;
            Stage = 3;
            Done = true;
            Progress = 1f;
            SmallBloom = small;
            BloomSize = size;
            if (sprout != null) Destroy(sprout);
            if (crust != null) Destroy(crust);
            if (twigs != null) Destroy(twigs);
            if (shadeLeaf != null && shadeLeaf.parent == PlantRoot) Destroy(shadeLeaf.gameObject);
            if (wetSoil != null) wetSoil.SetActive(true);
            var rng = new Rng((int)(transform.position.x * 100));
            float k = size * (Big ? 1.3f : 1f);
            // leafy base
            var lb = new MeshBuilder();
            int leafN = small ? 4 : 6;
            for (int i = 0; i < leafN; i++)
                Props.Leaf(lb, Vector3.zero, Quaternion.Euler(-28 - rng.R(0, 20), i * 360f / leafN + rng.R(0, 25), 0), 0.95f * k, 0.42f * k, 0.18f * k, 5,
                    (u, sd) => sd == 0 ? (small ? Pal.Grass : Pal.Grass3) : Pal.Grass2, 0.2f * k);
            var lgo = Props.Spawn("BloomLeaves", lb, PlantRoot, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Popper.Pop(lgo, 0.05f);
            Color[] cols = small ? new[] { Color.Lerp(Pal.FlowerPink, Pal.FlowerWhite, 0.45f), Color.Lerp(Pal.FlowerYellow, Pal.FlowerWhite, 0.4f) }
                                 : new[] { Pal.FlowerPink, Pal.FlowerYellow, Pal.FlowerLilac, Pal.FlowerWhite };
            int n = small ? 2 : (Big ? 4 : 3);
            for (int i = 0; i < n; i++)
            {
                var mb = new MeshBuilder();
                Props.Flower(mb, Vector3.zero, rng.R(0.9f, 1.4f) * k, cols[i % cols.Length], rng, 5 + i);
                var f = Props.Spawn("Bloom", mb, PlantRoot, new Vector3(rng.R(-0.3f, 0.3f), 0, rng.R(-0.3f, 0.3f)) * scale, Quaternion.Euler(0, rng.R(0, 360), 0), MatLib.VLit, false);
                Popper.Pop(f, 0.1f + i * 0.15f, !silent && i == 0);
            }
            if (!silent)
            {
                Fx.Burst(PlantRoot.position + Vector3.up * 0.8f * k, Pal.FlowerPink, Pal.FlowerYellow, small ? 10 : 22, 2.5f, 0.18f);
                Game.I.OnPotBloomed(this);
            }
        }

        /// <summary>Big pots that got some water but were never woken bloom late and small (skylight event).</summary>
        public bool LateBloom()
        {
            if (!Big || Stage == 0 || Stage >= 3) return false;
            Bloom(0.5f + 0.12f * WaterFrac, true, false);
            return true;
        }

        /// <summary>Sunlight from the warehouse skylight: bloomed pots stretch up a little and glitter.</summary>
        public void SunBoost()
        {
            if (Stage < 3) return;
            StartCoroutine(Stretch());
            Fx.Sparkle(PlantRoot, Vector3.up * 1.2f * scale, 0.8f * scale, new Color(1f, 0.95f, 0.7f));
        }

        IEnumerator Stretch()
        {
            Vector3 s0 = PlantRoot.localScale, s1 = s0 * 1.15f;
            float t = 0f;
            while (t < 1f) { t += Time.deltaTime / 1.6f; PlantRoot.localScale = Vector3.Lerp(s0, s1, Mathf.SmoothStep(0, 1, t)); yield return null; }
        }
    }

    /// <summary>Mirror shard found in the canyon; it fixes the 햇빛 반사판 in the ring.</summary>
    public class MirrorShard : Target
    {
        float suck;

        public static MirrorShard Create(Transform parent, Vector3 ground)
        {
            var go = new GameObject("MirrorShard");
            go.transform.SetParent(parent, false);
            go.transform.position = ground;
            var mb = new MeshBuilder();
            // propped against a pebble: silver face with a sky-blue sheen, thin dark back
            Quaternion q = Quaternion.Euler(-58f, 30f, 0f);
            Vector3 a = new Vector3(-0.65f, 0f, 0f), b = new Vector3(0.7f, 0f, 0.1f), c = new Vector3(0.05f, 1.45f, 0f);
            Color face = new Color(0.86f, 0.94f, 0.98f);
            mb.Tri(q * a + Vector3.up * 0.2f, q * c + Vector3.up * 0.2f, q * b + Vector3.up * 0.2f, MeshBuilder.Col(face, 0.45f), q * Vector3.back * 5f);
            mb.Tri(q * a + Vector3.up * 0.18f, q * b + Vector3.up * 0.18f, q * c + Vector3.up * 0.18f, MeshBuilder.Col(Pal.IronDark), q * Vector3.forward * 5f);
            Props.Pebble(mb, new Vector3(0.1f, 0.15f, 0.55f), 0.35f, new Rng(5), Pal.Stone);
            Props.Spawn("Shard", mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false, false);
            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.8f;
            col.center = Vector3.up * 0.6f;
            var m = go.AddComponent<MirrorShard>();
            m.AimOffset = Vector3.up * 0.6f;
            m.InteractRadius = 2.6f;
            Fx.Sparkle(go.transform, Vector3.up * 0.8f, 0.7f, new Color(0.85f, 0.97f, 1f));
            var lg = new GameObject("Glint");
            lg.transform.SetParent(go.transform, false);
            lg.transform.localPosition = Vector3.up * 1.2f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.range = 4f; l.intensity = 1.2f; l.color = new Color(0.85f, 0.95f, 1f); l.shadows = LightShadows.None;
            return m;
        }

        public override string Label => "반짝이는 거울 조각";
        public override int PreferredMode => 1;
        public override string ModeHint => "자석(1) 또는 E로 줍기";
        public override bool AcceptsMode(int mode) => mode == 1;
        public override string InteractPrompt => "[E] 거울 조각 줍기";
        public override bool OnBeam(int mode, float dt)
        {
            if (mode != 1) return false;
            suck += dt;
            Progress = Mathf.Clamp01(suck / 0.8f);
            if (suck >= 0.8f) Interact();
            return true;
        }
        public override void OnBeamEnd() { suck = 0f; Progress = 0f; }

        public override void Interact()
        {
            var g = Game.I;
            if (g.Progress.MirrorFound) return;
            g.Progress.MirrorFound = true;
            ItemFly.Launch(AimPoint, g.Robot.transform, new Color(0.85f, 0.95f, 1f), () => AudioFX.I?.Chime());
            Fx.Burst(AimPoint, Color.white, new Color(0.7f, 0.9f, 1f), 14, 2f, 0.12f);
            g.Hud.Toast("거울 조각을 주웠어요!");
            Destroy(gameObject);
        }
    }

    /// <summary>Small garden facilities in the empty ring around the tree (human-sized next to the 15 cm robot).</summary>
    public class GardenFacility : RepairTarget
    {
        public enum Kind { Reflector, Compost, Pump }
        public Kind Type;
        GameObject broken, fixedVis;
        Transform head;
        Vector3 beamTarget;
        Light spot;
        bool warned;

        public static GardenFacility Create(Transform parent, Vector3 pos, float yaw, Kind kind, Vector3 beamTarget)
        {
            var go = new GameObject("Garden_" + kind);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var f = go.AddComponent<GardenFacility>();
            f.Type = kind;
            f.beamTarget = beamTarget;
            var col = go.AddComponent<BoxCollider>();
            switch (kind)
            {
                case Kind.Reflector:
                    f.BuildReflector();
                    col.size = new Vector3(2.6f, 3.4f, 1.6f); col.center = new Vector3(0, 1.7f, 0);
                    f.Costs = new[] { new Cost(Res.Scrap, 2), new Cost(Res.Glass, 1) };
                    f.AimOffset = Vector3.up * 1.6f;
                    break;
                case Kind.Compost:
                    f.BuildCompost();
                    col.size = new Vector3(3.2f, 2.4f, 2.4f); col.center = new Vector3(0, 1.2f, 0);
                    f.Costs = new[] { new Cost(Res.Scrap, 3), new Cost(Res.Seed, 1) };
                    f.AimOffset = Vector3.up * 1.4f;
                    break;
                default:
                    f.BuildPump();
                    col.size = new Vector3(2.2f, 3.6f, 2.0f); col.center = new Vector3(0, 1.8f, 0);
                    f.Costs = new[] { new Cost(Res.Scrap, 2), new Cost(Res.Glass, 1) };
                    f.AimOffset = Vector3.up * 1.8f;
                    break;
            }
            f.Duration = 2.2f;
            f.InteractRadius = 3.4f;
            return f;
        }

        // ---- 햇빛 반사판: a vanity mirror on a brass stand, its glass cracked out
        void BuildReflector()
        {
            var b = new MeshBuilder();     // brass stand (spec)
            var bw = new MeshBuilder();    // turned wooden foot (matte)
            var ar = new Rng(7701);
            Color brass = Pal.Brass, brassD = Props.Darken(Pal.Brass, 0.2f), screw = Props.Darken(Pal.Brass, 0.3f);
            // turned wooden foot with a moulded edge
            var foot = new[] { new Vector2(1.15f, 0f), new Vector2(1.15f, 0.09f), new Vector2(1.07f, 0.13f), new Vector2(1.1f, 0.2f), new Vector2(1.0f, 0.26f), new Vector2(0.88f, 0.29f) };
            bw.Lathe(Vector3.zero, foot, 16, 0, 360, Pal.WoodDark, false, (s2, i) => (s2 % 4 == 0 ? Props.Darken(Pal.WoodDark, 0.12f) : Pal.Jit(Pal.WoodDark, 0.04f, Noise.Hash01(s2, i, 1, 77))));
            bw.Cylinder(new Vector3(0, 0.27f, 0), 0.88f, 0.88f, 0.02f, 16, Quaternion.identity, Pal.Wood, Pal.Wood);
            b.Ring(new Vector3(0, 0.28f, 0), 0.7f, 1.0f, 0.06f, 16, brass);
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                Z1Art.Screw(b, new Vector3(Mathf.Cos(a) * 0.86f, 0.34f, Mathf.Sin(a) * 0.86f), Vector3.up, new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a)), 0.035f, screw);
            }
            b.ChamferBox(new Vector3(0, 0.17f, 1.1f), new Vector3(0.36f, 0.1f, 0.02f), 0.005f, Quaternion.Euler(-8, 0, 0), brass);   // maker's plaque
            // arms: brass tubes in sockets, collars, pivot knuckles with wing nuts, finials
            foreach (float x in new[] { -1.12f, 1.12f })
            {
                Quaternion tq = Quaternion.Euler(0, 0, x > 0 ? -8 : 8);
                Vector3 b0 = new Vector3(x * 0.8f, 0.25f, 0);
                b.Cylinder(b0, 0.09f, 0.07f, 2.1f, 8, tq, brass);
                b.Cylinder(b0 - Vector3.up * 0.02f, 0.15f, 0.13f, 0.14f, 8, tq, brassD);
                b.Cylinder(b0 + tq * Vector3.up * 0.9f, 0.11f, 0.11f, 0.08f, 8, tq, brassD);
                Vector3 top = b0 + tq * Vector3.up * 2.08f;
                float sx = Mathf.Sign(x);
                b.Cylinder(new Vector3(sx * 1.02f, 2.3f, 0), 0.17f, 0.17f, 0.09f, 10, Quaternion.Euler(0, 0, sx > 0 ? -90 : 90), brassD);
                Vector3 wn = new Vector3(sx * 1.13f, 2.3f, 0);
                b.Cylinder(wn, 0.06f, 0.06f, 0.08f, 6, Quaternion.Euler(0, 0, sx > 0 ? -90 : 90), brass);
                b.ChamferBox(wn + Vector3.right * sx * 0.06f, new Vector3(0.04f, 0.34f, 0.08f), 0.01f, Quaternion.identity, brass);
                Z1Art.Rod(b, new Vector3(sx * 1.02f, 2.3f, 0), top, 0.07f, 0.07f, 6, brass);
                b.Ico(top + Vector3.up * 0.14f, Vector3.one * 0.12f, 1, brass);
            }
            // tarnish streaks
            for (int i = 0; i < 4; i++)
                b.Box(new Vector3(ar.R(-0.6f, 0.6f), 0.315f, ar.R(-0.95f, 0.95f)), new Vector3(0.12f, 0.01f, 0.05f), Quaternion.Euler(0, ar.R(0, 180), 0), Z1Art.Verdigris);
            Props.Spawn("Stand", b, transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("StandFoot", bw, transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            head = Props.Child("Head", transform, new Vector3(0, 2.3f, 0)).transform;
            // frame (frame-local: ring in XZ, after the 90° X turn local -z = up)
            var fr = new MeshBuilder();
            fr.Ring(Vector3.zero, 0.86f, 1.02f, 0.16f, 20, brass);
            fr.Ring(new Vector3(0, 0.02f, 0), 1.0f, 1.07f, 0.1f, 20, brassD);
            fr.Ring(new Vector3(0, 0f, 0), 0.82f, 0.87f, 0.2f, 20, Props.Darken(brass, 0.35f));
            fr.Cylinder(new Vector3(0, -0.05f, 0), 0.9f, 0.9f, 0.04f, 20, Quaternion.identity, Pal.IronDark);
            for (int i = 0; i < 12; i++)   // beaded edge
            {
                float a = i / 12f * Mathf.PI * 2f;
                fr.Ico(new Vector3(Mathf.Cos(a) * 0.94f, 0.17f, Mathf.Sin(a) * 0.94f), Vector3.one * 0.04f, 0, Props.Lighten(brass, 0.1f));
            }
            foreach (float sx in new[] { -1f, 1f })
                fr.Cylinder(new Vector3(sx * 1.0f, 0.08f, 0), 0.1f, 0.1f, 0.1f, 8, Quaternion.Euler(0, 0, sx > 0 ? -90 : 90), brassD);
            // crest on top
            fr.ChamferBox(new Vector3(0, 0.08f, -1.12f), new Vector3(0.5f, 0.06f, 0.16f), 0.02f, Quaternion.identity, brass);
            fr.Ico(new Vector3(0, 0.08f, -1.26f), Vector3.one * 0.08f, 1, brass);
            Props.Spawn("Frame", fr, head, Vector3.zero, Quaternion.Euler(90, 0, 0), MatLib.VLitSpec, false);
            var back = new MeshBuilder();
            back.Cylinder(new Vector3(0, -0.11f, 0), 0.98f, 0.98f, 0.06f, 20, Quaternion.identity, Pal.WoodDark, Pal.Wood);
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) / 6f * Mathf.PI * 2f;
                back.Cylinder(new Vector3(Mathf.Cos(a) * 0.8f, -0.125f, Mathf.Sin(a) * 0.8f), 0.035f, 0.035f, 0.01f, 6, Quaternion.identity, screw);
            }
            Props.Spawn("Backboard", back, head, Vector3.zero, Quaternion.Euler(90, 0, 0), MatLib.VLit, false);
            // broken: two shards left in the frame + glass bits on the ground, head drooping
            var br = new MeshBuilder();
            Color face = new Color(0.8f, 0.9f, 0.95f);
            br.Tri(new Vector3(-0.85f, 0.03f, -0.1f), new Vector3(-0.2f, 0.03f, 0.8f), new Vector3(-0.5f, 0.03f, -0.6f), MeshBuilder.Col(face, 0.2f), Vector3.down);
            br.Tri(new Vector3(0.3f, 0.03f, -0.85f), new Vector3(0.85f, 0.03f, -0.1f), new Vector3(0.6f, 0.03f, -0.6f), MeshBuilder.Col(face, 0.2f), Vector3.down);
            broken = Props.Spawn("BrokenPane", br, head, Vector3.zero, Quaternion.Euler(90, 0, 0), MatLib.VLitSpec, false, false);
            var bits = new MeshBuilder();
            var rng = new Rng(77);
            for (int i = 0; i < 5; i++)
            {
                Vector3 c = new Vector3(rng.R(-1.6f, 1.6f), 0.03f, rng.R(0.6f, 1.8f));
                Quaternion q = Quaternion.Euler(0, rng.R(0, 360), 0);
                bits.Tri(c + q * new Vector3(-0.2f, 0, 0), c + q * new Vector3(0, 0, 0.3f), c + q * new Vector3(0.22f, 0, -0.05f), MeshBuilder.Col(face, 0.3f), c + Vector3.down);
            }
            var bitsGo = Props.Spawn("GlassBits", bits, transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false, false);
            bitsGo.transform.SetParent(broken.transform, true);
            var fx = new MeshBuilder();
            fx.Cylinder(Vector3.zero, 0.88f, 0.88f, 0.03f, 20, Quaternion.identity, new Color(0.9f, 0.96f, 1f), new Color(0.95f, 0.98f, 1f), 0.55f);
            fixedVis = Props.Spawn("Pane", fx, head, Vector3.zero, Quaternion.Euler(90, 0, 0), MatLib.VLitSpec, false, false);
            fixedVis.SetActive(false);
            head.localRotation = Quaternion.Euler(52f, 0, 8f);
        }

        // ---- 퇴비 상자: a slatted wooden compost crate with its lid fallen off
        void BuildCompost()
        {
            var b = new MeshBuilder();     // wood + compost (matte)
            var bm = new MeshBuilder();    // iron straps, bolts (spec)
            var rng = new Rng(91);         // same draws as before (slat colours, leaves) so the sprouts stay where they were
            var ar = new Rng(9191);        // extra detail
            Color bolt = new Color(0.5f, 0.48f, 0.43f), strap = Z2Art.BlackIron;
            // dark rotting interior seen through the gaps
            b.Box(new Vector3(0, 0.95f, 0), new Vector3(2.75f, 1.9f, 2.0f), Quaternion.identity, new Color(0.2f, 0.15f, 0.11f));
            for (int i = 0; i < 4; i++)
            {
                float y = 0.3f + i * 0.52f;
                Color k = Pal.Jit(Pal.Wood, 0.06f, rng.F());
                if (i == 0) k = Color.Lerp(k, Z1Art.Moss, 0.3f);              // damp bottom slat going green
                else if (i == 3) k = Color.Lerp(k, Z1Art.GreyWood, 0.4f);     // sun-bleached top slat
                Color ks = Props.Darken(k, 0.05f);
                foreach (float z in new[] { 1.1f, -1.1f })
                    Z1Art.Plank(b, new Vector3(-1.5f, y, z), new Vector3(1.5f, y, z), Vector3.forward * Mathf.Sign(z), 0.42f, 0.14f, Pal.Jit(k, 0.03f, ar.F()), ar, 2);
                foreach (float x in new[] { 1.45f, -1.45f })
                    Z1Art.Plank(b, new Vector3(x, y, -1.1f), new Vector3(x, y, 1.1f), Vector3.right * Mathf.Sign(x), 0.42f, 0.14f, Pal.Jit(ks, 0.03f, ar.F()), ar, 2);
                // nails into the posts
                foreach (float x in new[] { -1.4f, 1.4f })
                foreach (float z in new[] { 1.18f, -1.18f })
                    bm.Cylinder(new Vector3(x, y, z), 0.035f, 0.03f, 0.015f, 6, Quaternion.Euler(z > 0 ? 90 : -90, 0, 0), new Color(0.3f, 0.28f, 0.26f));
            }
            // corner posts with pyramid caps, iron L-straps at two heights
            foreach (float x in new[] { -1.45f, 1.45f })
            foreach (float z in new[] { -1.1f, 1.1f })
            {
                b.ChamferBox(new Vector3(x, 1.1f, z), new Vector3(0.26f, 2.2f, 0.26f), 0.04f, Quaternion.identity, Pal.WoodDark);
                b.Cylinder(new Vector3(x, 2.2f, z), 0.2f, 0f, 0.14f, 4, Quaternion.identity, Props.Darken(Pal.WoodDark, 0.1f), null, 0f, Mathf.PI / 4f);
                foreach (float y in new[] { 0.55f, 1.62f })
                {
                    float sx = Mathf.Sign(x), sz = Mathf.Sign(z);
                    bm.Box(new Vector3(x - sx * 0.12f, y, z + sz * 0.22f), new Vector3(0.6f, 0.14f, 0.025f), Quaternion.identity, strap);
                    bm.Box(new Vector3(x + sx * 0.22f, y, z - sz * 0.12f), new Vector3(0.025f, 0.14f, 0.6f), Quaternion.identity, strap);
                    Z2Art.BoltHead(bm, new Vector3(x - sx * 0.3f, y, z + sz * 0.235f), Vector3.forward * sz, 0.04f, bolt);
                    Z2Art.BoltHead(bm, new Vector3(x + sx * 0.235f, y, z - sz * 0.3f), Vector3.right * sx, 0.04f, bolt);
                }
            }
            // heap: the old mound + clods, straw, leaves, eggshell
            b.Ico(new Vector3(0, 1.75f, 0), new Vector3(1.35f, 0.4f, 1.0f), 1, new Color(0.33f, 0.24f, 0.17f), 0f, 0.15f, 3);
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = new Vector3(ar.R(-1.15f, 1.15f), 0f, ar.R(-0.85f, 0.85f));
                float hh = 0.4f * Mathf.Sqrt(Mathf.Max(0f, 1f - (p.x * p.x) / 1.8f - (p.z * p.z) / 1.0f));
                p.y = 1.75f + hh;
                float sc = ar.R(0.12f, 0.24f);
                Color k = ar.Chance(0.5f) ? new Color(0.27f, 0.19f, 0.13f) : new Color(0.4f, 0.3f, 0.2f);
                b.Ico(p, new Vector3(sc, sc * 0.7f, sc), 0, k, 0f, 0.3f, ar.I(0, 999));
            }
            for (int i = 0; i < 9; i++)
            {
                Vector3 p = new Vector3(ar.R(-1.1f, 1.1f), 2.06f, ar.R(-0.8f, 0.8f));
                Quaternion q = Quaternion.Euler(ar.R(70, 95), ar.R(0, 360), 0);
                b.Cylinder(p, 0.025f, 0.02f, ar.R(0.3f, 0.6f), 4, q, Z2Art.Straw);
            }
            for (int i = 0; i < 3; i++)
                b.Cylinder(new Vector3(ar.R(-0.9f, 0.9f), 2.08f, ar.R(-0.6f, 0.6f)), 0.08f, 0.06f, 0.03f, 5, Quaternion.Euler(ar.R(-20, 20), 0, ar.R(-20, 20)), new Color(0.92f, 0.88f, 0.8f));
            for (int i = 0; i < 5; i++)
                Props.Leaf(b, new Vector3(rng.R(-1f, 1f), 2.05f, rng.R(-0.7f, 0.7f)), Quaternion.Euler(-8, rng.R(0, 360), 0), 0.6f, 0.35f, 0.05f, 3, (u, s2) => s2 == 0 ? Pal.DryLeaf : Pal.DryLeafDark);
            // garden trowel stuck in the heap: painted handle, ferrule, dished blade
            Quaternion tq = Quaternion.Euler(0, 0, -25);
            b.Cylinder(new Vector3(0.7f, 1.9f, 0.2f), 0.07f, 0.06f, 1.1f, 6, tq, Pal.RobotAccent);
            bm.Cylinder(new Vector3(0.7f, 1.9f, 0.2f) + tq * Vector3.up * -0.02f, 0.08f, 0.08f, 0.14f, 6, tq, Pal.Brass);
            bm.ChamferBox(new Vector3(0.55f, 1.68f, 0.2f), new Vector3(0.36f, 0.5f, 0.05f), 0.015f, tq, Z1Art.Steel);
            bm.Box(new Vector3(0.52f, 1.6f, 0.23f), new Vector3(0.12f, 0.14f, 0.01f), tq, Z2Art.RustBrown);
            // moss round the foot
            for (int i = 0; i < 10; i++)
            {
                float a = ar.R(0, 360);
                Vector3 d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Vector3 p = new Vector3(d.x * 1.62f, 0.04f, d.z * 1.27f);
                b.ChamferBox(p, new Vector3(ar.R(0.3f, 0.6f), 0.09f, 0.22f), 0.03f, Quaternion.Euler(0, a + 90f, 0), Pal.Jit(Z1Art.Moss, 0.08f, ar.F()));
            }
            Props.Spawn("Crate", b, transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("CrateIron", bm, transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            // lid: four planks with gaps, Z-brace, strap hinges and a handle
            var lid = new MeshBuilder();
            var lidM = new MeshBuilder();
            for (int i = 0; i < 4; i++)
                Z1Art.Plank(lid, new Vector3(-1.55f, 0, -0.85f + i * 0.57f), new Vector3(1.55f, 0, -0.85f + i * 0.57f), Vector3.up, 0.5f, 0.1f, Pal.Jit(Pal.WoodLight, 0.06f, ar.F()), ar, 2);
            lid.ChamferBox(new Vector3(-1.2f, 0.1f, 0), new Vector3(0.16f, 0.1f, 2.3f), 0.03f, Quaternion.identity, Pal.WoodDark);
            lid.ChamferBox(new Vector3(1.2f, 0.1f, 0), new Vector3(0.16f, 0.1f, 2.3f), 0.03f, Quaternion.identity, Pal.WoodDark);
            Z2Art.Bar(lid, new Vector3(-1.15f, 0.1f, -1.0f), new Vector3(1.15f, 0.1f, 1.0f), Vector3.up, 0.15f, 0.09f, Pal.WoodDark, 0.02f);
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                lidM.Box(new Vector3(x, 0.06f, -0.75f), new Vector3(0.14f, 0.02f, 0.75f), Quaternion.identity, strap);
                lidM.Cylinder(new Vector3(x - 0.12f, 0.06f, -1.12f), 0.05f, 0.05f, 0.24f, 6, Quaternion.Euler(0, 0, -90), strap);
                foreach (float z in new[] { -1.0f, -0.5f })
                    Z2Art.BoltHead(lidM, new Vector3(x, 0.07f, z), Vector3.up, 0.035f, bolt);
            }
            Z1Art.Rod(lidM, new Vector3(-0.25f, 0.05f, 0.95f), new Vector3(-0.2f, 0.2f, 0.98f), 0.03f, 0.03f, 5, strap);
            Z1Art.Rod(lidM, new Vector3(-0.2f, 0.2f, 0.98f), new Vector3(0.2f, 0.2f, 0.98f), 0.03f, 0.03f, 5, strap);
            Z1Art.Rod(lidM, new Vector3(0.2f, 0.2f, 0.98f), new Vector3(0.25f, 0.05f, 0.95f), 0.03f, 0.03f, 5, strap);
            head = Props.Spawn("Lid", lid, transform, new Vector3(-0.6f, 0.35f, 2.2f), Quaternion.Euler(0, 18, 14), MatLib.VLit, false).transform;
            Props.Spawn("LidIron", lidM, head, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var sp = new MeshBuilder();
            for (int i = 0; i < 7; i++)
            {
                Vector3 c = new Vector3(rng.R(-1.1f, 1.1f), 2.0f, rng.R(-0.75f, 0.75f));
                sp.Cylinder(c, 0.03f, 0.02f, 0.4f, 4, Quaternion.identity, Pal.Grass2);
                Props.Leaf(sp, c + Vector3.up * 0.36f, Quaternion.Euler(-30, rng.R(0, 360), 0), 0.3f, 0.22f, 0.04f, 3, (u, s2) => s2 == 0 ? Pal.Grass3 : Pal.Grass2);
            }
            fixedVis = Props.Spawn("Sprouts", sp, transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
            fixedVis.SetActive(false);
        }

        // ---- 손 펌프: a cast-iron hand pump with a trough, piping into the shelf toward the tree roots
        void BuildPump()
        {
            var b = new MeshBuilder();     // cast iron, brass (spec)
            var bs = new MeshBuilder();    // stone plinth, wooden trough (matte)
            var ar = new Rng(9301);
            Color paint = new Color(0.27f, 0.45f, 0.42f), paintD = Props.Darken(paint, 0.25f), bolt = new Color(0.52f, 0.5f, 0.45f), iron = Z2Art.BlackIron;
            // plinth: two dressed blocks under a cap slab, moss in the joint
            foreach (float z in new[] { -0.36f, 0.36f })
                bs.ChamferBox(new Vector3(0, 0.17f, z), new Vector3(1.4f, 0.36f, 0.68f), 0.06f, Quaternion.identity, Pal.Jit(Pal.StoneDark, 0.05f, ar.F()), 0f, Pal.Stone);
            bs.ChamferBox(new Vector3(0, 0.42f, 0), new Vector3(1.5f, 0.16f, 1.5f), 0.05f, Quaternion.identity, Pal.Stone, 0f, Pal.StoneLight);
            bs.Box(new Vector3(0, 0.08f, 0.0f), new Vector3(1.42f, 0.1f, 0.05f), Quaternion.identity, Z1Art.Moss);
            for (int i = 0; i < 8; i++)
            {
                float a = ar.R(0, 360);
                Vector3 d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                bs.ChamferBox(new Vector3(d.x * 0.82f, 0.04f, d.z * 0.82f), new Vector3(ar.R(0.25f, 0.5f), 0.08f, 0.18f), 0.02f, Quaternion.Euler(0, a + 90f, 0), Pal.Jit(Z1Art.Moss, 0.08f, ar.F()));
            }
            // column: bolted base flange, banded + fluted cast barrel, head, brass finial
            Z1Art.Flange(b, new Vector3(0, 0.55f, 0), Vector3.up, 0.55f, 0.1f, 4, paintD, bolt, 0.4f);
            b.Cylinder(new Vector3(0, 0.6f, 0), 0.44f, 0.4f, 0.8f, 12, Quaternion.identity, paint);
            b.Cylinder(new Vector3(0, 1.4f, 0), 0.45f, 0.45f, 0.12f, 12, Quaternion.identity, paintD);
            b.Cylinder(new Vector3(0, 1.52f, 0), 0.39f, 0.36f, 1.1f, 12, Quaternion.identity, paint);
            b.Cylinder(new Vector3(0, 2.62f, 0), 0.46f, 0.46f, 0.18f, 12, Quaternion.identity, paintD);
            for (int i = 0; i < 12; i++)
            {
                float a = (i + 0.5f) / 12f * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                b.Box(d * 0.405f + Vector3.up * 1.0f, new Vector3(0.05f, 0.62f, 0.012f), Quaternion.LookRotation(d), Props.Darken(paint, 0.3f));
                b.Box(d * 0.37f + Vector3.up * 2.07f, new Vector3(0.05f, 0.95f, 0.012f), Quaternion.LookRotation(d), Props.Darken(paint, 0.3f));
            }
            // paint flaking to rust low down and round the bands
            for (int i = 0; i < 9; i++)
            {
                float a = ar.R(0, Mathf.PI * 2f), y = ar.R(0.65f, 2.5f);
                Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float rr = y < 1.4f ? 0.43f : 0.38f;
                b.Box(d * (rr + 0.012f) + Vector3.up * y, new Vector3(ar.R(0.1f, 0.22f), ar.R(0.06f, 0.18f), 0.01f), Quaternion.LookRotation(d), y < 1.0f ? Z2Art.RustBrown : Pal.Rust);
            }
            b.Cylinder(new Vector3(0, 2.8f, 0), 0.48f, 0.3f, 0.4f, 12, Quaternion.identity, paintD, paint);
            b.Cylinder(new Vector3(0, 3.18f, 0), 0.1f, 0.08f, 0.06f, 8, Quaternion.identity, Pal.Brass);
            b.Ico(new Vector3(0, 3.3f, 0), Vector3.one * 0.15f, 1, Pal.Brass);
            // spout: collar, tube out over the trough, down-turned mouth
            Vector3 s0 = new Vector3(0, 2.15f, 0.32f), s1 = new Vector3(0, 2.25f, 0.95f), s2 = new Vector3(0, 2.0f, 1.22f);
            b.Cylinder(s0 - new Vector3(0, 0, 0.04f), 0.2f, 0.2f, 0.1f, 10, Quaternion.Euler(90, 0, 0), paintD);
            Z1Art.Rod(b, s0, s1, 0.15f, 0.12f, 10, paint);
            Z1Art.Rod(b, s1, s2, 0.12f, 0.11f, 10, paint);
            b.Cylinder(s2 + new Vector3(0, 0.02f, -0.02f), 0.14f, 0.14f, 0.05f, 10, Quaternion.Euler(-45, 0, 0), Pal.Brass);
            // handle pivot bracket on the head
            foreach (float z in new[] { -0.11f, 0.11f })
                b.ChamferBox(new Vector3(0.36f, 2.92f, z), new Vector3(0.24f, 0.36f, 0.05f), 0.015f, Quaternion.identity, paintD);
            b.Cylinder(new Vector3(0.3f, 2.9f, -0.17f), 0.05f, 0.05f, 0.34f, 6, Quaternion.Euler(90, 0, 0), bolt);
            // trough: half barrel of staves, two riveted hoops, dark inside
            Vector3 tc = new Vector3(0, 0f, 1.55f);
            bs.Cylinder(tc + Vector3.up * 0.05f, 0.78f, 0.78f, 0.06f, 14, Quaternion.identity, new Color(0.3f, 0.22f, 0.15f));
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * 360f;
                Quaternion q = Quaternion.Euler(0, a, 0);
                Vector3 n = q * Vector3.forward;
                Color k = Pal.Jit(Pal.Wood, 0.07f, ar.F());
                if (ar.Chance(0.3f)) k = Color.Lerp(k, Z1Art.GreyWood, 0.4f);
                bs.ChamferBox(tc + n * 0.82f + Vector3.up * 0.37f, new Vector3(0.36f, 0.75f, 0.1f), 0.02f, q * Quaternion.Euler(-4f, 0, 0), k, 0f, Props.Darken(k, 0.15f));
            }
            foreach (float y in new[] { 0.14f, 0.58f })
            {
                b.Ring(tc + Vector3.up * y, 0.86f, 0.92f, 0.08f, 14, iron);
                for (int i = 0; i < 7; i++)
                {
                    float a = (i + 0.3f) / 7f * Mathf.PI * 2f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    Z1Art.Rivet(b, tc + d * 0.92f + Vector3.up * (y + 0.04f), d, 0.03f, bolt);
                }
            }
            // pipe back to the shelf wall: flanged joints, a saddle block, rust
            b.Cylinder(new Vector3(0, 0.3f, -0.6f), 0.16f, 0.16f, 3.6f, 10, Quaternion.Euler(-90, 0, 0), Pal.Rust);
            Z1Art.Flange(b, new Vector3(0, 0.3f, -0.78f), Vector3.back, 0.27f, 0.07f, 4, Pal.RustDark, bolt, 0.4f);
            Z1Art.Flange(b, new Vector3(0, 0.3f, -2.5f), Vector3.back, 0.27f, 0.07f, 4, Pal.RustDark, bolt, 0.4f);
            for (int i = 0; i < 4; i++)
                b.Cylinder(new Vector3(0, 0.3f, ar.R(-3.9f, -0.9f)), 0.165f, 0.165f, ar.R(0.15f, 0.35f), 10, Quaternion.Euler(-90, 0, 0), Z2Art.RustBrown);
            bs.ChamferBox(new Vector3(0, 0.07f, -3.3f), new Vector3(0.5f, 0.14f, 0.34f), 0.03f, Quaternion.identity, Pal.StoneDark);
            Props.Spawn("Pump", b, transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            Props.Spawn("PumpBase", bs, transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            // handle: forged lever with an eye at the pivot, bent end, wooden grip (separate matte child), brass knob
            var h = new MeshBuilder();
            h.Cylinder(Vector3.zero, 0.11f, 0.11f, 0.12f, 8, Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, 0, 0), paintD);
            h.Cylinder(new Vector3(0, 0, -0.06f), 0.11f, 0.11f, 0.12f, 8, Quaternion.Euler(90, 0, 0), paintD);
            Z1Art.Rod(h, Vector3.zero, new Vector3(-1.25f, 0.05f, 0), 0.08f, 0.07f, 6, paintD);
            Z1Art.Rod(h, new Vector3(-1.25f, 0.05f, 0), new Vector3(-2.0f, -0.12f, 0), 0.06f, 0.055f, 6, paintD);
            h.Ico(new Vector3(-2.02f, -0.12f, 0), Vector3.one * 0.12f, 1, Pal.Brass);
            var grip = new MeshBuilder();
            Z1Art.Rod(grip, new Vector3(-1.33f, 0.03f, 0), new Vector3(-1.92f, -0.1f, 0), 0.1f, 0.1f, 8, Pal.WoodDark);
            // broken: handle snapped off, lying in the dirt
            broken = Props.Spawn("HandleDown", h, transform, new Vector3(1.6f, 0.1f, -0.3f), Quaternion.Euler(0, 40, 0), MatLib.VLitSpec, false);
            Props.Spawn("Grip", grip, broken.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            var water = new MeshBuilder();
            water.Cylinder(Vector3.zero, 0.72f, 0.72f, 0.03f, 12, Quaternion.identity, Color.white);
            fixedVis = new GameObject("Fixed");
            fixedVis.transform.SetParent(transform, false);
            head = Props.Spawn("Handle", h, fixedVis.transform, new Vector3(0.3f, 2.9f, 0), Quaternion.Euler(0, 0, -18), MatLib.VLitSpec, false).transform;
            Props.Spawn("Grip", grip, head, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("TroughWater", water, fixedVis.transform, new Vector3(0, 0.62f, 1.55f), Quaternion.identity, MatLib.Water, false, false);
            Fx.Sparkle(fixedVis.transform, new Vector3(0, 0.9f, 1.55f), 0.55f, new Color(0.75f, 0.9f, 1f));
            fixedVis.SetActive(false);
        }

        public override string Label
        {
            get
            {
                switch (Type)
                {
                    case Kind.Reflector: return Done ? "햇빛 반사판" : "깨진 햇빛 반사판";
                    case Kind.Compost: return Done ? "퇴비 상자" : "망가진 퇴비 상자";
                    default: return Done ? "손 펌프" : "부러진 손 펌프";
                }
            }
        }

        public override string Badge
        {
            get
            {
                if (Done) return null;
                if (Type == Kind.Reflector && !Game.I.Progress.MirrorFound) return "거울 조각 필요";
                return base.Badge;
            }
        }

        public override string InteractPrompt
        {
            get
            {
                if (!Done) return null;
                if (Type == Kind.Pump) return Game.I.Tank.Full ? "물탱크가 가득해요" : "[E] 물 채우기";
                return null;
            }
        }

        public override void Interact()
        {
            if (!Done || Type != Kind.Pump) return;
            var g = Game.I;
            if (g.Tank.Full) return;
            g.Tank.Add(g.Tank.Capacity);
            g.Progress.GotWater = true;
            if (head != null) StartCoroutine(PumpHandle());
            ItemFly.Launch(transform.position + transform.rotation * new Vector3(0, 0.7f, 1.55f), g.Robot.transform, ResInfo.Color(Res.Water), () => AudioFX.I?.Tok());
            g.Hud.Toast("물탱크 가득!");
        }

        IEnumerator PumpHandle()
        {
            for (int k = 0; k < 2; k++)
            {
                float t = 0f;
                while (t < 1f) { t += Time.deltaTime / 0.35f; head.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-18f, 22f, Mathf.Sin(t * Mathf.PI))); yield return null; }
            }
        }

        public override bool OnBeam(int mode, float dt)
        {
            if (mode == 3 && !Done && Type == Kind.Reflector && !Game.I.Progress.MirrorFound)
            {
                if (!warned) { warned = true; AudioFX.I?.Deny(); Game.I.Hud.Toast("거울이 깨졌어요 — 협곡에서 조각 찾기", true); }
                return false;
            }
            return base.OnBeam(mode, dt);
        }

        public override void OnBeamEnd() { warned = false; base.OnBeamEnd(); }

        protected override void OnRepaired()
        {
            if (broken != null) broken.SetActive(false);
            if (fixedVis != null) { fixedVis.SetActive(true); Popper.Pop(fixedVis, 0f, true); }
            Fx.Burst(AimPoint, Pal.Grass3, Pal.FlowerYellow, 18, 2.4f, 0.16f);
            if (Type == Kind.Reflector) StartCoroutine(AimMirror());
            else if (Type == Kind.Compost && head != null) StartCoroutine(LidOn());
            Game.I.OnFacilityFixed(this);
        }

        IEnumerator LidOn()
        {
            Vector3 p0 = head.localPosition; Quaternion r0 = head.localRotation;
            Vector3 p1 = new Vector3(0, 2.25f, -1.1f); Quaternion r1 = Quaternion.Euler(-110f, 0, 0);
            float t = 0f;
            while (t < 1f) { t += Time.deltaTime / 1.1f; float e = Mathf.SmoothStep(0, 1, t); head.localPosition = Vector3.Lerp(p0, p1, e); head.localRotation = Quaternion.Slerp(r0, r1, e); yield return null; }
            Fx.Sparkle(transform, new Vector3(0, 2.2f, 0), 1.1f, new Color(0.7f, 1f, 0.6f));
        }

        IEnumerator AimMirror()
        {
            Quaternion r0 = head.rotation;
            // the pane (local up after the 90° X turn = head forward) faces the half-way vector between sun and target
            Vector3 toTarget = (beamTarget - head.position).normalized;
            Vector3 toSun = Vector3.up;
            var w = Game.I.World;
            if (w != null && w.Sun != null) toSun = -w.Sun.transform.forward;
            Vector3 n = (toTarget + toSun).normalized;
            Quaternion r1 = Quaternion.LookRotation(n, Vector3.up);
            float t = 0f;
            while (t < 1f) { t += Time.deltaTime / 1.4f; head.rotation = Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0, 1, t)); yield return null; }
            var lg = new GameObject("ReflectSpot");
            lg.transform.SetParent(transform, false);
            lg.transform.position = head.position + toTarget * 0.6f;
            lg.transform.rotation = Quaternion.LookRotation(toTarget);
            spot = lg.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = Vector3.Distance(head.position, beamTarget) + 10f;
            spot.spotAngle = 26f;
            spot.color = new Color(1f, 0.92f, 0.74f);
            spot.shadows = LightShadows.None;
            float d = Vector3.Distance(head.position, beamTarget);
            LightShaft.Create(transform, beamTarget, head.position - beamTarget, d, 2.6f, 0.09f);
            t = 0f;
            while (t < 1f) { t += Time.deltaTime / 1.2f; spot.intensity = Mathf.Lerp(0f, 9f, t); yield return null; }
        }
    }

    /// <summary>
    /// The core tree grows back in visible steps (stage 0..4): leaf colour from dusty to lush, vines unrolling down the
    /// shelf wall right in front of Zone 1, blossoms on the low limbs, then glowing seed lanterns and a warm crown light.
    /// </summary>
    public class TreeGrowth : MonoBehaviour
    {
        public int Stage { get; private set; }
        Mesh leaves;
        Color32[] baseCols;
        float mix, mixTarget;
        readonly List<GameObject>[] layers = { new List<GameObject>(), new List<GameObject>(), new List<GameObject>(), new List<GameObject>(), new List<GameObject>() };
        Light crownLight;
        static readonly float[] Tint = { -0.9f, -0.45f, 0f, 0.5f, 1f };

        public static TreeGrowth Create(Transform parent, GameObject leavesGo, List<Vector3> limbEnds)
        {
            var go = new GameObject("TreeGrowth");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TreeGrowth>();
            t.leaves = leavesGo.GetComponent<MeshFilter>().mesh;
            t.baseCols = t.leaves.colors32;
            t.mix = t.mixTarget = Tint[0];
            t.Apply(Tint[0]);
            t.BuildLayers(go.transform, limbEnds);
            return t;
        }

        void BuildLayers(Transform root, List<Vector3> limbEnds)
        {
            var rng = new Rng(808);
            // stage 1 / 2: vines down the shelf wall facing Zone 1 (two groups), moss on the coping
            for (int g = 0; g < 2; g++)
            {
                var v = new MeshBuilder();
                for (float b = World.WestBearing + 3f + g * 2.3f; b < World.EastBearing - 2f; b += 4.6f)
                {
                    float bb = b + rng.R(-0.8f, 0.8f);
                    Vector3 p = World.Polar(bb, World.ShelfR + 1.2f, 0f);
                    Vector3 outDir = (p - World.TreeC); outDir.y = 0; outDir.Normalize();
                    float len = rng.R(2.4f, 6.2f);
                    float y = 0f;
                    Vector3 prev = new Vector3(p.x, 0, p.z);
                    int segs = 6;
                    for (int k = 0; k < segs; k++)
                    {
                        float y1 = -len * (k + 1) / segs;
                        Vector3 side = Vector3.Cross(Vector3.up, outDir) * Mathf.Sin(k * 1.7f + bb) * 0.35f;
                        Vector3 cur = new Vector3(p.x, 0, p.z) + side + outDir * 0.1f * k;
                        Vector3 a = prev + Vector3.up * y, e = cur + Vector3.up * y1;
                        Vector3 d = e - a;
                        v.Cylinder(a, 0.07f, 0.06f, d.magnitude, 4, Quaternion.FromToRotation(Vector3.up, d), Pal.MossDark);
                        Color lc = k % 2 == 0 ? Pal.Leaf : Pal.Grass2;
                        Quaternion lq = Quaternion.LookRotation(outDir) * Quaternion.Euler(-20f, (k % 2 == 0 ? 55f : -55f), 0);
                        Props.Leaf(v, e, lq, 0.75f, 0.45f, 0.08f, 3, (u, s) => s == 0 ? lc : Props.Darken(lc, 0.12f), 0.1f);
                        prev = cur; y = y1;
                    }
                }
                if (g == 1)
                    for (float b = World.WestBearing; b < World.EastBearing; b += 3f)
                        v.Ico(World.Polar(b + rng.R(-1, 1), World.ShelfR + 0.6f, 0.3f), new Vector3(1.1f, 0.35f, 0.9f), 0, rng.F() > 0.5f ? Pal.Moss : Pal.Grass2, 0f, 0.2f, (int)(b * 10));
                var vg = Props.Spawn("Vines" + g, v, root, new Vector3(0, World.ShelfH + 0.05f, 0), Quaternion.identity, MatLib.VLit, false, false);
                vg.SetActive(false);
                layers[g + 1].Add(vg);
            }
            // stage 2: fresh light-green clusters on the low limbs; stage 3: blossoms; stage 4: glowing seed lanterns
            foreach (var e in limbEnds)
            {
                var c = new MeshBuilder();
                for (int i = 0; i < 4; i++)
                    c.Ico(new Vector3(rng.R(-3.5f, 3.5f), rng.R(-1.2f, 1.5f), rng.R(-3.5f, 3.5f)), new Vector3(rng.R(1.6f, 2.4f), rng.R(1.1f, 1.6f), rng.R(1.6f, 2.4f)), 1, Pal.Grass3, 0f, 0.2f, i);
                var cg = Props.Spawn("FreshLeaves", c, root, e, Quaternion.identity, MatLib.VLit, false, false);
                cg.SetActive(false);
                layers[2].Add(cg);

                var f = new MeshBuilder();
                for (int i = 0; i < 9; i++)
                {
                    Color pc = i % 3 == 0 ? Pal.FlowerWhite : i % 3 == 1 ? Pal.FlowerPink : Color.Lerp(Pal.FlowerPink, Pal.FlowerWhite, 0.5f);
                    Vector3 o = new Vector3(rng.R(-4f, 4f), rng.R(-2.2f, 1.2f), rng.R(-4f, 4f));
                    f.Ico(o, Vector3.one * rng.R(0.45f, 0.7f), 0, pc, 0.15f);
                    f.Ico(o + Vector3.up * 0.1f, Vector3.one * 0.2f, 0, Pal.FlowerCore, 0.2f);
                }
                var fg = Props.Spawn("Blossoms", f, root, e, Quaternion.identity, MatLib.VLit, false, false);
                fg.SetActive(false);
                layers[3].Add(fg);

                var l = new MeshBuilder();
                for (int i = 0; i < 3; i++)
                {
                    Vector3 top = new Vector3(rng.R(-3f, 3f), -1.5f, rng.R(-3f, 3f));
                    float hang = rng.R(2.5f, 4.5f);
                    l.Cylinder(top + Vector3.down * hang, 0.03f, 0.03f, hang, 3, Quaternion.identity, Pal.MossDark);
                    l.Ico(top + Vector3.down * (hang + 0.35f), new Vector3(0.45f, 0.6f, 0.45f), 1, new Color(1f, 0.86f, 0.45f), 1f);
                }
                var lg = Props.Spawn("SeedLanterns", l, root, e, Quaternion.identity, MatLib.VLit, false, false);
                lg.SetActive(false);
                layers[4].Add(lg);
            }
            var cl = new GameObject("CrownLight");
            cl.transform.SetParent(root, false);
            cl.transform.position = World.TreeC + Vector3.up * (World.ShelfH + 18f);
            crownLight = cl.AddComponent<Light>();
            crownLight.type = LightType.Point;
            crownLight.range = 70f;
            crownLight.color = new Color(1f, 0.9f, 0.62f);
            crownLight.intensity = 0f;
            crownLight.shadows = LightShadows.None;
            var ff = Fx.Sparkle(root, World.TreeC + Vector3.up * (World.ShelfH + 14f), 22f, new Color(1f, 0.95f, 0.6f));
            ff.gameObject.SetActive(false);
            layers[4].Add(ff.gameObject);
        }

        /// <summary>Raise (never lower) the tree's stage. instant = no animation (capture setup).</summary>
        public bool SetStage(int s, bool instant)
        {
            s = Mathf.Clamp(s, 0, 4);
            if (s <= Stage) return false;
            for (int k = Stage + 1; k <= s; k++)
                foreach (var go in layers[k])
                {
                    go.SetActive(true);
                    if (instant) continue;
                    if (go.name.StartsWith("Vines")) StartCoroutine(Unroll(go.transform, 2.6f));
                    else if (go.GetComponent<ParticleSystem>() == null) Popper.Pop(go, Random.Range(0f, 0.8f));
                }
            Stage = s;
            mixTarget = Tint[s];
            if (instant) { mix = mixTarget; Apply(mix); }
            return true;
        }

        IEnumerator Unroll(Transform t, float dur)
        {
            float k = 0f;
            t.localScale = new Vector3(1f, 0.001f, 1f);
            while (k < 1f) { k += Time.deltaTime / dur; t.localScale = new Vector3(1f, Mathf.Max(0.001f, Mathf.SmoothStep(0f, 1f, k)), 1f); yield return null; }
            t.localScale = Vector3.one;
        }

        void Update()
        {
            if (crownLight != null)
            {
                float want = Stage >= 4 ? 2.2f : Stage >= 3 ? 0.8f : 0f;
                crownLight.intensity = Mathf.MoveTowards(crownLight.intensity, want, Time.deltaTime * 0.8f);
            }
            if (Mathf.Abs(mix - mixTarget) < 0.001f) return;
            mix = Mathf.MoveTowards(mix, mixTarget, Time.deltaTime / 2.5f);
            Apply(mix);
        }

        void Apply(float k)
        {
            if (leaves == null || baseCols == null) return;
            var c = new Color32[baseCols.Length];
            Color dry = Pal.DryLeaf, lush = Pal.Grass3;
            byte glow = (byte)Mathf.RoundToInt(255f * (1f - Mathf.Clamp01(k - 0.6f) * 0.15f));
            for (int i = 0; i < c.Length; i++)
            {
                Color b = baseCols[i];
                Color o = k < 0f ? Color.Lerp(b, Color.Lerp(dry, b, 0.35f), -k * 0.75f) : Color.Lerp(b, lush, k * 0.3f);
                Color32 o32 = o;
                o32.a = (byte)Mathf.Min(baseCols[i].a, glow);
                c[i] = o32;
            }
            leaves.colors32 = c;
        }
    }
}
