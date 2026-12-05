using System.Collections;
using UnityEngine;

namespace MossBot
{
    /// <summary>Burnt-out fuse box on a shelf end: repair beam (3) turns its section's lamp and machine on.</summary>
    public class FuseBox : RepairTarget
    {
        public int Section;
        GameObject doorOpen, doorShut, burnt;
        Light led;

        public static FuseBox Create(Transform parent, Vector3 pos, Quaternion rot, int section, float roofY)
        {
            var go = new GameObject("FuseBox" + section);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var f = go.AddComponent<FuseBox>();
            f.Section = section;
            Color body = new Color(0.42f, 0.5f, 0.46f), yellow = new Color(0.95f, 0.78f, 0.2f);
            var mb = new MeshBuilder();
            mb.ChamferBox(new Vector3(0, 0.15f, 0), new Vector3(1.4f, 0.3f, 1.0f), 0.05f, Quaternion.identity, Pal.IronDark);
            mb.Cylinder(new Vector3(0, 0.3f, -0.2f), 0.12f, 0.12f, 1.7f, 6, Quaternion.identity, Pal.IronDark);
            mb.ChamferBox(new Vector3(0, 2.6f, -0.2f), new Vector3(1.3f, 1.6f, 0.55f), 0.08f, Quaternion.identity, body, 0f, Props.Lighten(body, 0.1f));
            mb.Box(new Vector3(0, 2.6f, 0.07f), new Vector3(1.1f, 1.4f, 0.02f), Quaternion.identity, Pal.RobotDark);
            // fuse holders inside the open door
            for (int i = 0; i < 3; i++)
                mb.Cylinder(new Vector3(-0.35f + i * 0.35f, 2.2f, 0.08f), 0.09f, 0.09f, 0.8f, 6, Quaternion.identity, Pal.Cream);
            // conduit up to the roof
            float up = roofY - pos.y - 3.4f;
            mb.Cylinder(new Vector3(0.4f, 3.4f, -0.3f), 0.1f, 0.1f, Mathf.Max(0.5f, up), 6, Quaternion.identity, Pal.IronDark);
            Props.Spawn("Body", mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            // a blackened, blown fuse + scorch while broken
            var bm = new MeshBuilder();
            bm.Cylinder(new Vector3(0f, 2.2f, 0.12f), 0.1f, 0.08f, 0.8f, 6, Quaternion.Euler(0, 0, 12), new Color(0.12f, 0.1f, 0.1f));
            bm.Box(new Vector3(0f, 3.05f, 0.09f), new Vector3(0.7f, 0.3f, 0.02f), Quaternion.identity, new Color(0.15f, 0.13f, 0.12f));
            f.burnt = Props.Spawn("Burnt", bm, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            // door: hanging open (broken) / shut with a lightning plate (fixed)
            var dOpen = new MeshBuilder();
            dOpen.ChamferBox(new Vector3(0.62f + 0.04f, 2.6f, 0.62f), new Vector3(0.08f, 1.5f, 1.2f), 0.03f, Quaternion.Euler(0, 0, 0), body);
            f.doorOpen = Props.Spawn("DoorOpen", dOpen, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var dShut = new MeshBuilder();
            dShut.ChamferBox(new Vector3(0, 2.6f, 0.12f), new Vector3(1.24f, 1.5f, 0.08f), 0.03f, Quaternion.identity, body, 0f, Props.Lighten(body, 0.1f));
            dShut.Box(new Vector3(0, 2.75f, 0.17f), new Vector3(0.45f, 0.45f, 0.02f), Quaternion.Euler(0, 0, 45), yellow);
            dShut.Ico(new Vector3(0.42f, 3.2f, 0.18f), Vector3.one * 0.08f, 0, new Color(0.4f, 1f, 0.5f), 1.4f);
            f.doorShut = Props.Spawn("DoorShut", dShut, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            f.doorShut.SetActive(false);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1.4f, 3.5f, 1.0f);
            col.center = new Vector3(0, 1.75f, -0.15f);
            f.Costs = new[] { new Cost(Res.Scrap, 2), new Cost(Res.Glass, 1) };
            f.Duration = 2f;
            f.AimOffset = Vector3.up * 2.4f;
            f.InteractRadius = 3f;
            return f;
        }

        public override string Label => Done ? "퓨즈함 (켜짐)" : "퓨즈가 나간 퓨즈함";

        protected override void OnRepaired()
        {
            burnt.SetActive(false);
            doorOpen.SetActive(false);
            doorShut.SetActive(true);
            Popper.Pop(doorShut, 0f);
            Fx.Burst(transform.position + Vector3.up * 2.6f + transform.forward * 0.3f, new Color(1f, 0.9f, 0.5f), Pal.Cream, 18, 2.5f, 0.12f);
            AudioFX.I?.Build();
            Game.I?.OnFuseFixed(this);
        }
    }

    /// <summary>Pendant control on a post under the ceiling hoist. Needs the middle section's power.</summary>
    public class CraneControl : Target
    {
        public static CraneControl Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("CraneControl");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var c = go.AddComponent<CraneControl>();
            var mb = new MeshBuilder();
            Color yellow = new Color(0.95f, 0.78f, 0.2f);
            mb.ChamferBox(new Vector3(0, 0.12f, 0), new Vector3(1.0f, 0.24f, 1.0f), 0.04f, Quaternion.identity, Pal.IronDark);
            mb.Cylinder(new Vector3(0, 0.24f, 0), 0.1f, 0.1f, 2.0f, 6, Quaternion.identity, yellow);
            mb.ChamferBox(new Vector3(0, 2.5f, 0), new Vector3(0.6f, 1.0f, 0.4f), 0.06f, Quaternion.identity, yellow, 0f, Props.Lighten(yellow, 0.1f));
            mb.Cylinder(new Vector3(-0.12f, 2.75f, 0.2f), 0.1f, 0.1f, 0.08f, 10, Quaternion.Euler(90, 0, 0), new Color(0.3f, 0.8f, 0.4f));
            mb.Cylinder(new Vector3(-0.12f, 2.35f, 0.2f), 0.1f, 0.1f, 0.08f, 10, Quaternion.Euler(90, 0, 0), Pal.RobotAccent);
            mb.Box(new Vector3(0.15f, 2.55f, 0.21f), new Vector3(0.12f, 0.5f, 0.02f), Quaternion.identity, Pal.RobotDark);
            // cable up toward the hoist
            mb.Cylinder(new Vector3(0, 3.0f, 0), 0.05f, 0.05f, 4f, 4, Quaternion.identity, Pal.RobotDark);
            Props.Spawn("Body", mb, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.8f, 3.1f, 0.8f);
            col.center = new Vector3(0, 1.55f, 0);
            c.AimOffset = Vector3.up * 2.4f;
            c.InteractRadius = 3f;
            return c;
        }

        static bool Powered => Game.I != null && Game.I.Progress.FuseMid;
        bool Down => Game.I != null && Game.I.World.CraneDown;
        public override string Label => "크레인 조작반";
        public override string InteractPrompt => Down ? null : Powered ? "[E] 크레인 내리기" : "[E] 조작반 (전기 없음)";
        public override string Badge => Down || Powered ? null : "전기 필요 · 가운데 퓨즈함";
        public override void Interact()
        {
            if (Down) return;
            if (!Powered) { AudioFX.I?.Deny(); Game.I.Hud.Toast("전기가 안 들어와요 — 가운데 퓨즈함", true); return; }
            AudioFX.I?.Beep();
            Game.I.World.LowerCrane();
            Game.I.Progress.CraneLowered = true;
            Game.I.Hud.Toast("크레인이 상자를 내려요");
        }
    }

    /// <summary>The workbench by the door has a jammed drawer: repair beam frees it, a desk lamp comes on.</summary>
    public class Z2Workbench : RepairTarget
    {
        Transform drawer;
        Light deskLight;
        GameObject bulbOn;

        public static Z2Workbench Create(Transform parent, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("Z2Workbench");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            var w = go.AddComponent<Z2Workbench>();
            // drawer under the top, front on the aisle side (local -x)
            var dm = new MeshBuilder();
            Color wood = Pal.WoodLight;
            dm.ChamferBox(new Vector3(0, -0.28f, 0), new Vector3(1.8f, 0.08f, 2.2f), 0.02f, Quaternion.identity, Pal.WoodDark);
            foreach (float z in new[] { -1.06f, 1.06f })
                dm.Box(new Vector3(0, 0f, z), new Vector3(1.8f, 0.6f, 0.08f), Quaternion.identity, Pal.WoodDark);
            dm.Box(new Vector3(0.88f, 0f, 0), new Vector3(0.08f, 0.6f, 2.2f), Quaternion.identity, Pal.WoodDark);
            dm.ChamferBox(new Vector3(-0.92f, 0f, 0), new Vector3(0.12f, 0.68f, 2.3f), 0.03f, Quaternion.identity, wood, 0f, Props.Lighten(wood, 0.08f));
            dm.Cylinder(new Vector3(-1.0f, 0f, 0), 0.09f, 0.09f, 0.14f, 8, Quaternion.Euler(0, 0, 90), Pal.Brass);
            w.drawer = Props.Spawn("Drawer", dm, go.transform, new Vector3(-0.7f, 2.75f, 1.6f), Quaternion.identity, MatLib.VLitSpec, false).transform;
            // desk lamp on the bench top
            var lm = new MeshBuilder();
            lm.Cylinder(new Vector3(-0.6f, 3.5f, -2.4f), 0.35f, 0.3f, 0.12f, 10, Quaternion.identity, Pal.RobotDark);
            lm.Cylinder(new Vector3(-0.6f, 3.6f, -2.4f), 0.05f, 0.05f, 1.2f, 5, Quaternion.Euler(0, 0, -14), Pal.Iron);
            lm.Cylinder(new Vector3(-0.35f, 4.65f, -2.4f), 0.4f, 0.12f, 0.45f, 10, Quaternion.Euler(0, 0, 150), Pal.Teal);
            Props.Spawn("DeskLamp", lm, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var bm = new MeshBuilder();
            bm.Ico(new Vector3(-0.5f, 4.45f, -2.4f), Vector3.one * 0.15f, 0, new Color(1f, 0.88f, 0.6f), 1.3f);
            w.bulbOn = Props.Spawn("Bulb", bm, go.transform, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false, false);
            w.bulbOn.SetActive(false);
            var lgo = new GameObject("DeskLight");
            lgo.transform.SetParent(go.transform, false);
            lgo.transform.localPosition = new Vector3(-0.8f, 4.3f, -2.4f);
            w.deskLight = lgo.AddComponent<Light>();
            w.deskLight.type = LightType.Point;
            w.deskLight.range = 7f;
            w.deskLight.intensity = 2.2f;
            w.deskLight.color = new Color(1f, 0.85f, 0.6f);
            w.deskLight.enabled = false;
            w.Costs = new[] { new Cost(Res.Scrap, 2) };
            w.Duration = 1.8f;
            w.AimOffset = rot * new Vector3(-1.2f, 2.8f, 1.6f);
            w.InteractRadius = 3.6f;
            return w;
        }

        public override string Label => Done ? "작업대" : "서랍이 끼인 작업대";

        protected override void OnRepaired()
        {
            AudioFX.I?.Build();
            StartCoroutine(Open());
        }

        IEnumerator Open()
        {
            Vector3 a = drawer.localPosition, b = a + new Vector3(-1.9f, 0, 0);
            float t = 0f;
            while (t < 1f) { t = Mathf.Min(1f, t + Time.deltaTime / 0.7f); drawer.localPosition = Vector3.Lerp(a, b, 1f - (1f - t) * (1f - t)); yield return null; }
            bulbOn.SetActive(true);
            deskLight.enabled = true;
            Game.I?.OnWorkbenchOpened(this, drawer.position);
        }
    }

    /// <summary>Oil drum by the Zone 3 door: one can of oil for the skylight chain (one alloy plate less).</summary>
    public class OilDrum : Target
    {
        public static OilDrum Create(Transform parent, Vector3 basePos)
        {
            var go = new GameObject("OilDrumTarget");
            go.transform.SetParent(parent, false);
            go.transform.position = basePos;
            var d = go.AddComponent<OilDrum>();
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 1.15f;
            col.height = 3.2f;
            col.center = new Vector3(0, 1.6f, 0);
            d.AimOffset = Vector3.up * 2.4f;
            d.InteractRadius = 3.4f;
            return d;
        }

        bool Taken => Game.I != null && Game.I.Progress.ChainOiled;
        public override string Label => "기름통";
        public override string InteractPrompt => Taken ? null : "[E] 기름 받기";
        public override void Interact()
        {
            if (Taken) return;
            Game.I.Progress.ChainOiled = true;
            Game.I.World.Skylight?.Oil();
            AudioFX.I?.Tok();
            Fx.Burst(transform.position + Vector3.up * 3f, new Color(0.3f, 0.28f, 0.2f), Pal.Brass, 10, 1.6f, 0.1f);
            Game.I.Hud.Toast("톱니 체인용 기름 — 판금 1개 덜 들어요");
        }
    }
}
