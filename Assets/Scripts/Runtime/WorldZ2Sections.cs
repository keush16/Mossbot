using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Zone 2 lit section by section. Lamp 0 (door) and 3 (Zone 3 door) burn from the start; the middle (lamp 1) and back
    /// (lamp 2) sections are dark until their burnt fuse box is fixed with the repair beam (3). Lighting a section powers
    /// something that brings hidden parts into reach: the middle powers the ceiling hoist (its crate hangs out of magnet
    /// reach until lowered), the back powers the rolling shelf that seals an alcove behind the shelves.
    /// The workbench drawer (door section) is jammed until repaired. Copper that is already visible stays magnet-able.
    /// </summary>
    public partial class World
    {
        readonly List<GameObject> lampBulbOn = new List<GameObject>(), lampBulbOff = new List<GameObject>();
        readonly List<bool> lampLit = new List<bool>();
        int litSections;
        public FuseBox FuseMidBox, FuseBackBox;
        public CraneControl CraneCtl;
        public Z2Workbench Workbench;
        public OilDrum Oil;
        Transform craneCrate, craneChain, cratePanel, rollShelf;
        readonly List<GameObject> alcoveNodes = new List<GameObject>();
        public bool CraneDown { get; private set; }
        public bool ShelfOpen { get; private set; }
        const float CraneB = 97.5f, CraneR = 58f, CrateHang = 9.5f;

        void SetLamp(int i, bool on)
        {
            if (i < 0 || i >= lamps.Count) return;
            lampLit[i] = on;
            lamps[i].enabled = on;
            lamps[i].intensity = 3.2f;
            lampBulbOn[i].SetActive(on);
            lampBulbOff[i].SetActive(!on);
        }

        void BuildZ2Sections(Transform root)
        {
            // fuse boxes on the shelf ends facing the main aisle
            FuseMidBox = FuseBox.Create(Machines, Z2(91.7f, 49.4f), Quaternion.Euler(0, 91.7f, 0), 1, Z2Roof - 1f);
            FuseBackBox = FuseBox.Create(Machines, Z2(109.7f, 49.4f), Quaternion.Euler(0, 109.7f, 0), 2, Z2Roof - 1f);
            BuildZ2Crane(root);
            BuildZ2Alcove(root);
            // workbench drawer (the bench itself is in Z2Clutter)
            Workbench = Z2Workbench.Create(Machines, Z2(80f, 51.5f), Quaternion.Euler(0, 80f + 90f, 0));
            // the oil drum by the Zone 3 door: usable, oils the skylight chain (the door stays shut)
            Oil = OilDrum.Create(Machines, Z2(124.5f, 52.2f));
        }

        // ---- ceiling hoist over the middle aisle, a crate of copper hanging out of reach
        void BuildZ2Crane(Transform root)
        {
            var rail = new MeshBuilder();
            Vector3 r0 = Polar(CraneB, 55f, Z2Roof - 1.4f), r1 = Polar(CraneB, 66f, Z2Roof - 1.4f);
            Quaternion rq = Quaternion.LookRotation(r1 - r0);
            float L = (r1 - r0).magnitude;
            Vector3 rm = (r0 + r1) * 0.5f;
            Color yel = Z2Art.HoistYellow, yelD = Props.Darken(Z2Art.HoistYellow, 0.22f);
            Vector3 RL(Vector3 c, float x, float y, float z) => c + rq * new Vector3(x, y, z);
            // I-beam runway: flanges + web, rivets, stiffeners, end stops with rubber buffers, hazard ends
            rail.ChamferBox(RL(rm, 0, 0.3f, 0), new Vector3(0.8f, 0.1f, L), 0.02f, rq, yel);
            rail.Box(rm, new Vector3(0.14f, 0.52f, L), rq, yelD);
            rail.ChamferBox(RL(rm, 0, -0.3f, 0), new Vector3(0.8f, 0.12f, L), 0.02f, rq, yel);
            for (float s = -L * 0.5f + 0.45f; s < L * 0.5f - 0.3f; s += 0.75f)
            foreach (float sx in new[] { -1f, 1f })
            {
                rail.Box(RL(rm, sx * 0.08f, 0.17f, s), new Vector3(0.04f, 0.06f, 0.06f), rq, Props.Lighten(yel, 0.15f));
                rail.Box(RL(rm, sx * 0.08f, -0.17f, s), new Vector3(0.04f, 0.06f, 0.06f), rq, Props.Lighten(yel, 0.15f));
            }
            for (float s = -L * 0.5f + 1.2f; s < L * 0.5f; s += 2.2f)
            foreach (float sx in new[] { -1f, 1f })
                rail.Box(RL(rm, sx * 0.2f, 0, s), new Vector3(0.27f, 0.5f, 0.05f), rq, yelD);
            foreach (float e in new[] { -1f, 1f })
            {
                rail.ChamferBox(RL(rm, 0, -0.52f, e * (L * 0.5f - 0.2f)), new Vector3(0.55f, 0.32f, 0.35f), 0.03f, rq, Z2Art.BlackIron);
                rail.Cylinder(RL(rm, 0, -0.52f, e * (L * 0.5f - 0.38f)), 0.12f, 0.12f, 0.16f, 8, rq * Quaternion.Euler(-e * 90f, 0, 0), Pal.RobotDark);
                for (int k = 0; k < 4; k++)
                foreach (float sx in new[] { -1f, 1f })
                    rail.Box(RL(rm, sx * 0.405f, -0.3f, e * (L * 0.5f - 0.25f - k * 0.3f)), new Vector3(0.01f, 0.12f, 0.12f), rq * Quaternion.Euler(45f, 0, 0), Z2Art.BlackIron);
            }
            // hangers up to the roof: twin flat bars, flange clamps, a plate under the truss, bolts
            foreach (float u in new[] { 0.1f, 0.5f, 0.9f })
            {
                Vector3 hp = Vector3.Lerp(r0, r1, u);
                foreach (float sx in new[] { -1f, 1f })
                {
                    rail.Box(RL(hp, sx * 0.3f, 0.86f, 0), new Vector3(0.05f, 1.1f, 0.16f), rq, Z2Art.BlackIron);
                    rail.Box(RL(hp, sx * 0.3f, 0.37f, 0), new Vector3(0.12f, 0.1f, 0.22f), rq, Z2Art.BlackIron);
                    Z2Art.BoltHead(rail, RL(hp, sx * 0.33f, 0.62f, 0), rq * Vector3.right * sx, 0.04f, Pal.Iron);
                }
                rail.ChamferBox(RL(hp, 0, 1.38f, 0), new Vector3(0.9f, 0.06f, 0.4f), 0.015f, rq, Z2Art.BlackIron);
            }

            // trolley on the bottom flange: side plates, four wheels on axles, hoist frame, drum with wound rope, motor, gearbox
            Vector3 tr = Polar(CraneB, CraneR, Z2Roof - 2.1f);
            foreach (float sx in new[] { -1f, 1f })
            {
                rail.ChamferBox(RL(tr, sx * 0.5f, 0.2f, 0), new Vector3(0.08f, 1.1f, 1.5f), 0.02f, rq, yel);
                for (int k = 0; k < 3; k++)
                    rail.Box(RL(tr, sx * 0.545f, 0.05f, -0.45f + k * 0.45f), new Vector3(0.01f, 0.9f, 0.12f), rq * Quaternion.Euler(35f, 0, 0), Pal.RobotDark);
                foreach (float wz in new[] { -0.5f, 0.5f })
                {
                    rail.Cylinder(RL(tr, sx * 0.22f - 0.04f, 0.59f, wz), 0.13f, 0.13f, 0.08f, 10, rq * Quaternion.Euler(0, 0, -90), Z2Art.BlackIron, Pal.Iron);
                    Z2Art.BoltHead(rail, RL(tr, sx * 0.54f, 0.59f, wz), rq * Vector3.right * sx, 0.06f, Pal.Iron);
                }
            }
            foreach (float wz in new[] { -0.5f, 0.5f })
                rail.Cylinder(RL(tr, -0.5f, 0.59f, wz), 0.04f, 0.04f, 1.0f, 6, rq * Quaternion.Euler(0, 0, -90), Pal.Iron);
            rail.ChamferBox(RL(tr, 0, -0.38f, 0), new Vector3(1.12f, 0.1f, 1.5f), 0.02f, rq, yelD);
            foreach (float sx in new[] { -1f, 1f })
                rail.ChamferBox(RL(tr, sx * 0.52f, -0.72f, 0), new Vector3(0.08f, 0.62f, 0.7f), 0.02f, rq, yel);
            // drum along the trolley's x; its bottom is where the rope leaves (the chain pivot, 1.2 below tr)
            rail.Cylinder(RL(tr, -0.48f, -0.95f, 0), 0.25f, 0.25f, 0.96f, 12, rq * Quaternion.Euler(0, 0, -90), Pal.IronDark);
            for (int k = 0; k < 6; k++)
                rail.Cylinder(RL(tr, -0.42f + k * 0.15f, -0.95f, 0), 0.265f, 0.265f, 0.1f, 12, rq * Quaternion.Euler(0, 0, -90), Props.Darken(Pal.IronDark, 0.25f));
            foreach (float sx in new[] { -1f, 1f })
                rail.Cylinder(RL(tr, sx * 0.44f - 0.03f, -0.95f, 0), 0.36f, 0.36f, 0.06f, 12, rq * Quaternion.Euler(0, 0, -90), yelD);
            Color motorC = new Color(0.3f, 0.37f, 0.35f);
            rail.Cylinder(RL(tr, 0.56f, -0.95f, 0), 0.3f, 0.3f, 0.6f, 12, rq * Quaternion.Euler(0, 0, -90), motorC, Props.Lighten(motorC, 0.1f));
            for (int k = 0; k < 4; k++)
                rail.Cylinder(RL(tr, 0.62f + k * 0.13f, -0.95f, 0), 0.34f, 0.34f, 0.04f, 12, rq * Quaternion.Euler(0, 0, -90), Props.Darken(motorC, 0.2f));
            rail.Cylinder(RL(tr, 1.16f, -0.95f, 0), 0.18f, 0.12f, 0.12f, 10, rq * Quaternion.Euler(0, 0, -90), Pal.RobotDark);
            rail.ChamferBox(RL(tr, 0.75f, -0.58f, 0.15f), new Vector3(0.3f, 0.2f, 0.35f), 0.02f, rq, Pal.RobotDark);   // terminal box
            rail.ChamferBox(RL(tr, -0.78f, -0.85f, 0), new Vector3(0.36f, 0.7f, 0.75f), 0.04f, rq, yel, 0f, Props.Lighten(yel, 0.1f));   // gearbox
            foreach (float bz in new[] { -0.25f, 0.25f })
            foreach (float by in new[] { -0.6f, -1.1f })
                Z2Art.BoltHead(rail, RL(tr, -0.96f, by, bz), -(rq * Vector3.right), 0.04f, Pal.Iron);
            Props.Spawn("Z2Hoist", rail, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            // rope: unit length hanging down from its pivot, scaled in y (two falls, along the drum)
            var ch = new MeshBuilder();
            ch.Cylinder(new Vector3(-0.12f, -1f, 0), 0.06f, 0.06f, 1f, 5, Quaternion.identity, Props.Darken(Pal.IronDark, 0.2f));
            ch.Cylinder(new Vector3(0.12f, -1f, 0), 0.06f, 0.06f, 1f, 5, Quaternion.identity, Pal.IronDark);
            craneChain = Props.Spawn("Z2HoistChain", ch, root, tr + Vector3.down * 1.2f, Quaternion.Euler(0, rq.eulerAngles.y, 0), MatLib.VLitSpec, false, false).transform;
            // the crate (pivot at its bottom centre): planked, open top with straw and copper spools, hung from a hook block
            var cr = new MeshBuilder();
            var crm = new MeshBuilder();
            Color wood = Z2Art.CrateWood;
            Z2Art.Crate(cr, crm, Matrix4x4.TRS(new Vector3(0, 1.3f, 0), Quaternion.identity, Vector3.one), new Vector3(2.6f, 2.6f, 2.6f), wood, 941,
                openTop: true, openFront: true, strawY: 0.5f, stencil: true);
            Color cu = ResInfo.Color(Res.Copper);
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                Quaternion sq = Quaternion.Euler(x * 8f, 0, x * -10f);
                Vector3 sb = new Vector3(x, 2.12f, 0.2f);
                cr.Cylinder(sb, 0.42f, 0.42f, 0.08f, 12, sq, Pal.WoodLight, Pal.Wood);
                crm.Cylinder(sb + sq * Vector3.up * 0.08f, 0.33f, 0.33f, 0.42f, 12, sq, cu, Props.Lighten(cu, 0.15f));
                for (int k = 0; k < 2; k++)
                    crm.Cylinder(sb + sq * Vector3.up * (0.16f + k * 0.16f), 0.345f, 0.345f, 0.035f, 12, sq, Props.Darken(cu, 0.25f));
                cr.Cylinder(sb + sq * Vector3.up * 0.5f, 0.42f, 0.42f, 0.08f, 12, sq, Pal.WoodLight, Pal.Wood);
            }
            // lifting lugs on the top corners, wire slings to a master ring, hook, hook block with its sheave
            Vector3 ringP = new Vector3(0, 3.25f, 0);
            foreach (float sx in new[] { -0.95f, 0.95f })
            foreach (float sz in new[] { -0.95f, 0.95f })
            {
                Vector3 lug = new Vector3(sx, 2.66f, sz);
                crm.ChamferBox(lug, new Vector3(0.2f, 0.14f, 0.2f), 0.02f, Quaternion.identity, Z2Art.BlackIron);
                Vector3 d = ringP - lug;
                crm.Cylinder(lug, 0.045f, 0.045f, d.magnitude, 5, Quaternion.FromToRotation(Vector3.up, d), new Color(0.35f, 0.36f, 0.37f));
            }
            {
                var rg = new MeshBuilder();
                rg.Ring(Vector3.zero, 0.07f, 0.13f, 0.06f, 10, Pal.Iron);
                crm.Add(rg, Matrix4x4.TRS(ringP + new Vector3(0, 0.02f, -0.03f), Quaternion.Euler(90, 0, 0), Vector3.one));
            }
            Z2Art.Hook(crm, Matrix4x4.TRS(new Vector3(0, 3.78f, 0), Quaternion.identity, Vector3.one), 0.17f, 0.1f, Pal.IronDark);
            foreach (float sx in new[] { -1f, 1f })
            {
                crm.ChamferBox(new Vector3(sx * 0.17f, 4.02f, 0), new Vector3(0.06f, 0.52f, 0.5f), 0.02f, Quaternion.identity, Z2Art.HoistYellow);
                Z2Art.BoltHead(crm, new Vector3(sx * 0.2f, 4.05f, 0), Vector3.right * sx, 0.05f, Pal.Iron);
            }
            crm.Cylinder(new Vector3(-0.13f, 4.05f, 0), 0.19f, 0.19f, 0.26f, 10, Quaternion.Euler(0, 0, -90), Pal.IronDark);
            crm.Box(new Vector3(0, 4.28f, 0), new Vector3(0.42f, 0.06f, 0.2f), Quaternion.identity, Props.Darken(Z2Art.HoistYellow, 0.2f));
            craneCrate = Props.Spawn("Z2CraneCrate", cr, root, Polar(CraneB, CraneR, Z2Floor + CrateHang), Quaternion.Euler(0, CraneB, 0), MatLib.VLit, false).transform;
            Props.Spawn("Metal", crm, craneCrate, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            // the front panel (falls open when the crate lands): planks, battens, corner plates, a stencil
            var pn = new MeshBuilder();
            var pnm = new MeshBuilder();
            var prng = new Rng(942);
            for (int i = 0; i < 4; i++)
                pn.ChamferBox(new Vector3(0, 0.31f + i * 0.63f, 0.05f), new Vector3(2.5f, 0.6f, 0.08f), 0.02f, Quaternion.identity, Z2Art.J(wood, prng, 0.07f));
            Color bat = Props.Darken(wood, 0.16f);
            Vector3 nz = Vector3.forward;
            Z2Art.Bar(pn, new Vector3(-1.25f, 2.39f, 0.14f), new Vector3(1.25f, 2.39f, 0.14f), nz, 0.22f, 0.09f, bat);
            Z2Art.Bar(pn, new Vector3(-1.25f, 0.11f, 0.14f), new Vector3(1.25f, 0.11f, 0.14f), nz, 0.22f, 0.09f, bat);
            Z2Art.Bar(pn, new Vector3(-1.14f, 0.22f, 0.14f), new Vector3(-1.14f, 2.28f, 0.14f), nz, 0.22f, 0.088f, bat);
            Z2Art.Bar(pn, new Vector3(1.14f, 0.22f, 0.14f), new Vector3(1.14f, 2.28f, 0.14f), nz, 0.22f, 0.088f, bat);
            Z2Art.Bar(pn, new Vector3(-0.98f, 0.3f, 0.135f), new Vector3(0.98f, 2.2f, 0.135f), nz, 0.19f, 0.08f, bat);
            pn.Box(new Vector3(-0.35f, 1.55f, 0.1f), new Vector3(0.9f, 0.42f, 0.01f), Quaternion.identity, Pal.RobotAccent);
            pn.Box(new Vector3(-0.35f, 1.55f, 0.106f), new Vector3(0.7f, 0.07f, 0.01f), Quaternion.identity, Pal.Cream);
            foreach (float px in new[] { -1.14f, 1.14f })
            foreach (float py in new[] { 0.11f, 2.39f })
            {
                pnm.Box(new Vector3(px - Mathf.Sign(px) * 0.05f, py + (py < 1f ? 0.05f : -0.05f), 0.195f), new Vector3(0.32f, 0.32f, 0.02f), Quaternion.identity, Z2Art.BlackIron);
                Z2Art.BoltHead(pnm, new Vector3(px, py, 0.205f), Vector3.forward, 0.045f, Pal.Iron);
            }
            cratePanel = Props.Spawn("CratePanel", pn, craneCrate, new Vector3(0, 0, 1.32f), Quaternion.identity, MatLib.VLit, false).transform;
            Props.Spawn("Metal", pnm, cratePanel, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            UpdateChain();
            CraneCtl = CraneControl.Create(Machines, Z2(CraneB + 2.2f, 63.6f), Quaternion.Euler(0, CraneB + 180f, 0));
        }

        void UpdateChain()
        {
            if (craneChain == null || craneCrate == null) return;
            float len = Mathf.Max(0.1f, craneChain.position.y - (craneCrate.position.y + 4.3f));
            craneChain.localScale = new Vector3(1f, len, 1f);
        }

        /// <summary>From the crane control (needs the middle section powered): the crate comes down and opens.</summary>
        public void LowerCrane()
        {
            if (CraneDown || craneCrate == null) return;
            CraneDown = true;
            StartCoroutine(LowerCrate());
        }

        IEnumerator LowerCrate()
        {
            float y0 = craneCrate.position.y, y1 = Z2Floor;
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / 3.2f);
                Vector3 p = craneCrate.position;
                p.y = Mathf.Lerp(y0, y1, Mathf.SmoothStep(0f, 1f, t)) + Mathf.Sin(t * 20f) * 0.03f * (1f - t);
                craneCrate.position = p;
                UpdateChain();
                yield return null;
            }
            var bc = craneCrate.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(2.6f, 2.6f, 2.6f);
            bc.center = new Vector3(0, 1.3f, 0);
            Game.I?.Cam.AddShake(0.6f);
            Fx.Burst(craneCrate.position + Vector3.up * 0.3f, Pal.SoilDry, Pal.WoodLight, 16, 2.5f, 0.2f);
            // the front panel falls open, the parts tumble out into the aisle
            Quaternion q0 = cratePanel.localRotation, q1 = Quaternion.Euler(88f, 0, 0);
            t = 0f;
            while (t < 1f) { t = Mathf.Min(1f, t + Time.deltaTime / 0.5f); cratePanel.localRotation = Quaternion.Slerp(q0, q1, t * t); yield return null; }
            var nodes = new List<ResourceNode>
            {
                CopperNode(Z2(CraneB - 0.5f, CraneR + 3.0f), 2, 811),
                CopperNode(Z2(CraneB + 2.1f, CraneR + 2.2f), 1, 812),
                ScrapNode(Z2(CraneB + 3.1f, CraneR - 0.8f), 2, 813),
            };
            for (int i = 0; i < nodes.Count; i++) Popper.Pop(nodes[i].gameObject, 0.1f + i * 0.15f, i == 0);
            Game.I?.OnHiddenRevealed("crane");
        }

        // ---- outer-aisle alcove sealed by crates (fixed) and a rolling shelf (moves when the back section has power)
        void BuildZ2Alcove(Transform root)
        {
            var bl = new MeshBuilder();
            var rng = new Rng(3301);
            Vector3 bc = Z2(104.7f, 72.1f);
            Quaternion bq = Quaternion.Euler(0, 104.7f, 0);
            Vector3[] stack = { new Vector3(0, 1.4f, -2.2f), new Vector3(0.05f, 1.4f, 1.0f), new Vector3(-0.05f, 4.2f, -0.6f), new Vector3(0, 1.4f, 3.0f) };
            var blm = new MeshBuilder();
            int ci = 0;
            foreach (var o in stack)
            {
                Color k = Pal.Jit(Z2Art.CrateWood, 0.07f, rng.F());
                Quaternion qq = bq * Quaternion.Euler(0, rng.R(-6, 6), 0);
                Z2Art.Crate(bl, blm, Matrix4x4.TRS(bc + bq * o, qq, Vector3.one), new Vector3(1.9f, 2.8f, 2.9f), k, 950 + ci++);
            }
            Props.Spawn("Z2AlcoveCrates", bl, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("Z2AlcoveCrateIron", blm, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            AddBoxRot(bc + Vector3.up * 3f, new Vector3(1.9f, 6f, 7.4f), bq, 0);

            // rolling shelf: pivot at the inner end (r 68.9), local +z = radial outward when closed
            var piv = new GameObject("Z2RollingShelf").transform;
            piv.SetParent(root, false);
            piv.position = Z2(111f, 69.0f);
            piv.rotation = Quaternion.Euler(0, 111f, 0);
            var sm = new MeshBuilder();
            const float L = 6.3f, H = 6.6f;
            foreach (float sx in new[] { -0.55f, 0.55f })
            foreach (float sz in new[] { -0.35f, L })
            {
                sm.ChamferBox(new Vector3(sx, H * 0.5f + 0.35f, sz), new Vector3(0.14f, H, 0.14f), 0.02f, Quaternion.identity, Z2Art.RackGreen);
                sm.Cylinder(new Vector3(sx, 0f, sz), 0.16f, 0.16f, 0.3f, 8, Quaternion.Euler(0, 0, 90), Pal.RobotDark);
            }
            foreach (float y in new[] { 0.4f, 2.5f, 4.6f, 6.6f })
            {
                sm.ChamferBox(new Vector3(0, y, L * 0.5f - 0.17f), new Vector3(1.2f, 0.12f, L + 0.4f), 0.02f, Quaternion.identity, Z2Art.DeckWood, 0f, Props.Lighten(Z2Art.DeckWood, 0.06f));
                foreach (float bx in new[] { -0.6f, 0.6f })
                    sm.Box(new Vector3(bx, y - 0.1f, L * 0.5f - 0.17f), new Vector3(0.06f, 0.22f, L + 0.4f), Quaternion.identity, Z2Art.RackBeam);
            }
            sm.ChamferBox(new Vector3(0, 3.5f, L * 0.5f - 0.17f), new Vector3(0.08f, 6.2f, L + 0.3f), 0.02f, Quaternion.identity, new Color(0.38f, 0.44f, 0.43f));
            for (int i = 0; i < 9; i++)
            {
                float y = new[] { 0.48f, 2.58f, 4.68f }[i % 3];
                float z = 0.4f + (i / 3) * 2.1f + rng.R(-0.2f, 0.2f);
                Color k = i % 4 == 0 ? Pal.Terracotta : i % 4 == 1 ? Pal.WoodLight : i % 4 == 2 ? Pal.Teal : Pal.Cream;
                sm.ChamferBox(new Vector3(rng.R(-0.15f, 0.15f), y + 0.6f, z), new Vector3(0.9f, 1.2f, 1.4f), 0.08f, Quaternion.Euler(0, rng.R(-8, 8), 0), k);
            }
            // a red push handle on the aisle side + caution stripe
            sm.Cylinder(new Vector3(-0.75f, 2.2f, L + 0.1f), 0.07f, 0.07f, 1.4f, 6, Quaternion.identity, Pal.RobotAccent);
            sm.Box(new Vector3(-0.62f, 1.0f, L * 0.5f), new Vector3(0.03f, 0.25f, L), Quaternion.identity, new Color(0.95f, 0.8f, 0.2f));
            Props.Spawn("Shelf", sm, piv, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
            var col = piv.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(1.3f, H + 0.4f, L + 0.6f);
            col.center = new Vector3(0, H * 0.5f + 0.2f, L * 0.5f - 0.15f);
            var rb = piv.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rollShelf = piv;

            // hidden in the alcove until the shelf rolls aside
            var hidden = new List<ResourceNode>
            {
                CopperNode(Z2(106.6f, 71.0f), 1, 821),
                CopperNode(Z2(108.6f, 73.8f), 2, 822),
                GlassNode(Z2(108.4f, 70.3f), 1, 823),
                ScrapNode(Z2(106.8f, 74.4f), 1, 824),
            };
            foreach (var n in hidden) { n.gameObject.SetActive(false); alcoveNodes.Add(n.gameObject); }
        }

        IEnumerator SwingShelf()
        {
            ShelfOpen = true;
            Quaternion q0 = rollShelf.rotation, q1 = Quaternion.Euler(0, 111f + 90f, 0);
            float t = 0f;
            AudioFX.I?.Build();
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / 2.6f);
                rollShelf.rotation = Quaternion.Slerp(q0, q1, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            for (int i = 0; i < alcoveNodes.Count; i++)
            {
                alcoveNodes[i].SetActive(true);
                Popper.Pop(alcoveNodes[i], 0.1f + i * 0.15f, i == 0);
            }
            Game.I?.OnHiddenRevealed("shelf");
        }

        /// <summary>A fuse box was fixed: its lamp comes on and its section's machine gets power.</summary>
        public void LightSection(int section, bool instant = false)
        {
            if (section < 1 || section > 2 || lampLit[section]) return;
            SetLamp(section, true);
            litSections++;
            if (section == 2 && !ShelfOpen)
            {
                if (instant)
                {
                    ShelfOpen = true;
                    rollShelf.rotation = Quaternion.Euler(0, 111f + 90f, 0);
                    foreach (var n in alcoveNodes) n.SetActive(true);
                }
                else StartCoroutine(SwingShelf());
            }
        }

        public bool SectionLit(int section) => section >= 0 && section < lampLit.Count && lampLit[section];
        public Vector3 CrateTop => craneCrate != null ? craneCrate.position + Vector3.up * 2.8f : Vector3.zero;
        public Vector3 AlcoveCenter => Z2(107.8f, 72f);
    }
}
