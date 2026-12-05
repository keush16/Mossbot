using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Zone 2 art pass (visual only): the crate island and the door-side workbench rebuilt from real parts.
    /// The old simple meshes stay as an invisible MeshCollider ("Z2Clutter") so collision and navigation are unchanged.
    /// </summary>
    public partial class World
    {
        void BuildZ2ClutterArt(Transform root)
        {
            var wood = new MeshBuilder();    // wood, canvas, paper (matte)
            var metal = new MeshBuilder();   // iron, paint on iron, brass (spec)

            // ---- crate island: two crates on pallets, a smaller one on top under a pulled-back canvas tarp
            {
                Vector3 ic = Z2(92f, 62.5f);
                Quaternion iq = Quaternion.Euler(0, 92f + 90f, 0);
                var rng = new Rng(2203);   // same yaw jitter as the collider crates
                Vector3[] crates = { new Vector3(0, 2f, -2.3f), new Vector3(0.3f, 2f, 2.1f), new Vector3(0.1f, 6.1f, -0.9f) };
                for (int i = 0; i < crates.Length; i++)
                {
                    var o = crates[i];
                    Color k = Pal.Jit(Z2Art.CrateWood, 0.06f, rng.F());
                    Quaternion qq = iq * Quaternion.Euler(0, rng.R(-8, 8), 0);
                    if (i < 2)
                    {
                        Z2Art.Pallet(wood, Matrix4x4.TRS(ic + iq * new Vector3(o.x, 0f, o.z), qq, Vector3.one), 4.2f, 4.2f, 0.42f, 930 + i);
                        Z2Art.Crate(wood, metal, Matrix4x4.TRS(ic + iq * new Vector3(o.x, 0.42f + 1.78f, o.z), qq, Vector3.one), new Vector3(3.95f, 3.56f, 3.95f), k, 910 + i,
                            stencilSign: 1);
                    }
                    else
                    {
                        Vector3 tc = ic + iq * new Vector3(o.x, 4.02f + 1.7f, o.z);
                        Quaternion tq = qq * Quaternion.Euler(0, 90f, 0);
                        Z2Art.Crate(wood, metal, Matrix4x4.TRS(tc, tq, Vector3.one), new Vector3(3.6f, 3.4f, 3.6f), Props.Darken(k, 0.06f), 920, stencil: false);
                        Z2Art.Tarp(wood, Matrix4x4.TRS(tc + Vector3.up * 1.7f, tq, Vector3.one), 1.92f, 1.92f, 0.13f, 1.7f, Z2Art.Canvas, 7, 0.35f);
                        // rope lashing over the tarp
                        Color rope = new Color(0.8f, 0.7f, 0.5f);
                        foreach (float rz in new[] { -0.9f, 0.9f })
                        {
                            Vector3 a = tc + tq * new Vector3(-0.7f, 1.88f, rz), b = tc + tq * new Vector3(1.98f, 1.88f, rz), d = tc + tq * new Vector3(2.02f, 0.2f, rz);
                            Z2Art.Bar(wood, a, b, Vector3.up, 0.08f, 0.08f, rope, 0.02f);
                            Z2Art.Bar(wood, b, d, tq * Vector3.right, 0.08f, 0.08f, rope, 0.02f);
                        }
                    }
                }
                // a crowbar leaning on the aisle side
                Vector3 cb0 = ic + iq * new Vector3(2.75f, 0.02f, -1.2f), cb1 = ic + iq * new Vector3(2.12f, 3.0f, -1.55f);
                Z2Art.Bar(metal, cb0, cb1, iq * Vector3.right, 0.13f, 0.13f, Z2Art.BlackIron, 0.03f);
                Z2Art.Bar(metal, cb1, cb1 + iq * new Vector3(-0.05f, 0.25f, -0.35f), iq * Vector3.right, 0.13f, 0.13f, new Color(0.7f, 0.2f, 0.15f), 0.03f);
            }

            // ---- workbench (local frame: +x toward the shelf, -x = aisle side, z along the aisle)
            {
                Vector3 wc = Z2(80f, 51.5f);
                Quaternion wq = Quaternion.Euler(0, 80f + 90f, 0);
                var w = new MeshBuilder();
                var m = new MeshBuilder();
                var rng = new Rng(4404);
                Color wd = Pal.WoodDark, wl = Pal.WoodLight;
                // butcher-block top: five boards over a dark underlay, breadboard ends
                w.Box(new Vector3(0, 3.15f, 0), new Vector3(3.1f, 0.1f, 6.7f), Quaternion.identity, Props.Darken(wd, 0.45f));
                for (int p = 0; p < 5; p++)
                {
                    Color bc = Pal.Jit(p % 2 == 0 ? Pal.Wood : Color.Lerp(Pal.Wood, wl, 0.5f), 0.05f, rng.F());
                    w.ChamferBox(new Vector3(-1.6f + 0.32f + p * 0.64f, 3.3f, 0), new Vector3(0.61f, 0.4f, 6.76f), 0.05f, Quaternion.identity, bc, 0f, Props.Lighten(bc, 0.08f));
                }
                foreach (float ez in new[] { -3.49f, 3.49f })
                    w.ChamferBox(new Vector3(0, 3.3f, ez), new Vector3(3.3f, 0.42f, 0.22f), 0.05f, Quaternion.identity, wd, 0f, Props.Lighten(wd, 0.1f));
                // legs with iron feet, stretchers, lower shelf
                foreach (float sx in new[] { -1.3f, 1.3f })
                foreach (float sz in new[] { -3.1f, 3.1f })
                {
                    w.ChamferBox(new Vector3(sx, 1.6f, sz), new Vector3(0.38f, 3.0f, 0.38f), 0.06f, Quaternion.identity, wd);
                    m.ChamferBox(new Vector3(sx, 0.09f, sz), new Vector3(0.46f, 0.18f, 0.46f), 0.03f, Quaternion.identity, Z2Art.BlackIron);
                }
                foreach (float sz in new[] { -3.1f, 3.1f })
                {
                    w.ChamferBox(new Vector3(0, 0.72f, sz), new Vector3(2.3f, 0.22f, 0.22f), 0.03f, Quaternion.identity, Props.Darken(wd, 0.08f));
                    w.ChamferBox(new Vector3(0, 2.75f, sz), new Vector3(2.3f, 0.6f, 0.1f), 0.02f, Quaternion.identity, Props.Darken(wd, 0.05f));   // side apron
                }
                w.ChamferBox(new Vector3(1.3f, 0.72f, 0), new Vector3(0.22f, 0.22f, 5.9f), 0.03f, Quaternion.identity, Props.Darken(wd, 0.08f));
                w.ChamferBox(new Vector3(1.47f, 2.78f, 0), new Vector3(0.1f, 0.62f, 5.9f), 0.02f, Quaternion.identity, Props.Darken(wd, 0.05f));    // back apron
                for (int p = 0; p < 4; p++)
                {
                    Color bc = Pal.Jit(Pal.Wood, 0.07f, rng.F());
                    w.ChamferBox(new Vector3(-1.05f + p * 0.7f, 0.89f, 0), new Vector3(0.66f, 0.12f, 6.0f), 0.025f, Quaternion.identity, bc, 0f, Props.Lighten(bc, 0.06f));
                }
                // front apron with two drawer openings: the jammed (moving) one at z 0.45..2.75, a fixed one at z -2.05..-0.25
                foreach (var (z0, z1) in new[] { (-3.0f, -2.08f), (-0.22f, 0.42f), (2.78f, 3.0f) })
                    w.ChamferBox(new Vector3(-1.5f, 2.77f, (z0 + z1) * 0.5f), new Vector3(0.1f, 0.66f, z1 - z0), 0.02f, Quaternion.identity, wd);
                foreach (float rz in new[] { 0.4f, 2.8f })   // runners for the moving drawer
                    w.Box(new Vector3(-0.1f, 2.75f, rz), new Vector3(2.8f, 0.6f, 0.05f), Quaternion.identity, Props.Darken(wd, 0.3f));
                w.Box(new Vector3(-1.2f, 2.75f, -1.15f), new Vector3(0.5f, 0.6f, 1.8f), Quaternion.identity, Props.Darken(wd, 0.5f));
                w.ChamferBox(new Vector3(-1.6f, 2.75f, -1.15f), new Vector3(0.12f, 0.6f, 1.76f), 0.03f, Quaternion.identity, wl, 0f, Props.Lighten(wl, 0.08f));
                w.ChamferBox(new Vector3(-1.67f, 2.75f, -1.15f), new Vector3(0.03f, 0.44f, 1.56f), 0.01f, Quaternion.identity, Props.Darken(wl, 0.12f));
                m.Cylinder(new Vector3(-1.68f, 2.72f, -1.15f), 0.09f, 0.09f, 0.14f, 8, Quaternion.Euler(0, 0, 90), Pal.Brass);
                m.Box(new Vector3(-1.69f, 2.93f, -1.15f), new Vector3(0.02f, 0.12f, 0.36f), Quaternion.identity, Pal.Brass);

                // pegboard back with a ledge, painted green, peg holes, tools hanging
                Color peg = new Color(0.36f, 0.5f, 0.44f);
                foreach (float pz in new[] { -3.25f, 3.25f })
                    w.ChamferBox(new Vector3(1.47f, 5.15f, pz), new Vector3(0.22f, 3.3f, 0.22f), 0.03f, Quaternion.identity, wd);
                w.ChamferBox(new Vector3(1.52f, 5.15f, 0), new Vector3(0.08f, 3.1f, 6.3f), 0.02f, Quaternion.identity, peg, 0f, Props.Lighten(peg, 0.08f));
                for (float py = 3.95f; py < 6.6f; py += 0.42f)
                for (float pz = -2.9f; pz < 2.95f; pz += 0.42f)
                    w.Box(new Vector3(1.475f, py, pz), new Vector3(0.012f, 0.07f, 0.07f), Quaternion.identity, Props.Darken(peg, 0.55f));
                w.ChamferBox(new Vector3(1.25f, 6.78f, 0), new Vector3(0.62f, 0.1f, 6.7f), 0.02f, Quaternion.identity, wl, 0f, Props.Lighten(wl, 0.08f));
                foreach (float bz in new[] { -2.4f, 2.4f })
                    m.Box(new Vector3(1.38f, 6.55f, bz), new Vector3(0.24f, 0.35f, 0.05f), Quaternion.identity, Z2Art.BlackIron);
                // jars and tins on the ledge
                for (int j = 0; j < 6; j++)
                {
                    float jz = -2.6f + j * 0.95f + rng.R(-0.15f, 0.15f);
                    if (j % 3 == 1)
                    {
                        m.Cylinder(new Vector3(1.25f, 6.83f, jz), 0.22f, 0.22f, 0.5f, 10, Quaternion.identity, Pal.GlassDeep, Pal.Glass);
                        m.Cylinder(new Vector3(1.25f, 7.33f, jz), 0.2f, 0.2f, 0.08f, 10, Quaternion.identity, Pal.Brass);
                    }
                    else
                    {
                        Color[] cans = { Pal.Teal, Pal.RobotAccent, Pal.Cream, Pal.FlowerYellow };
                        Color cc = cans[j % cans.Length];
                        float h0 = rng.R(0.35f, 0.55f);
                        m.Cylinder(new Vector3(1.25f, 6.83f, jz), 0.2f, 0.2f, h0, 10, Quaternion.identity, cc, Pal.Iron);
                        m.Cylinder(new Vector3(1.25f, 6.83f + h0 * 0.3f, jz), 0.21f, 0.21f, h0 * 0.35f, 10, Quaternion.identity, Pal.Cream);
                    }
                }
                // hammer
                w.ChamferBox(new Vector3(1.4f, 4.75f, -2.55f), new Vector3(0.07f, 1.2f, 0.14f), 0.02f, Quaternion.identity, Pal.WoodLight);
                m.ChamferBox(new Vector3(1.39f, 5.38f, -2.55f), new Vector3(0.16f, 0.22f, 0.62f), 0.03f, Quaternion.identity, Pal.IronDark);
                m.Box(new Vector3(1.43f, 5.55f, -2.55f), new Vector3(0.05f, 0.05f, 0.05f), Quaternion.identity, Pal.Iron);
                // hand saw
                {
                    Vector3 sc = new Vector3(1.43f, 5.0f, -1.35f);
                    m.Tri(sc + new Vector3(0, 0.35f, 0.55f), sc + new Vector3(0, -0.3f, 0.55f), sc + new Vector3(0, -0.3f, -0.85f), Z2Art.Col32(new Color(0.72f, 0.74f, 0.74f)), sc + Vector3.right);
                    m.Tri(sc + new Vector3(0, 0.35f, 0.55f), sc + new Vector3(0, -0.3f, -0.85f), sc + new Vector3(0, 0.05f, -0.85f), Z2Art.Col32(new Color(0.72f, 0.74f, 0.74f)), sc + Vector3.right);
                    for (int t = 0; t < 7; t++)
                        m.Tri(sc + new Vector3(-0.002f, -0.3f, 0.5f - t * 0.2f), sc + new Vector3(-0.002f, -0.3f, 0.4f - t * 0.2f), sc + new Vector3(-0.002f, -0.38f, 0.45f - t * 0.2f), Z2Art.Col32(Pal.IronDark), sc + Vector3.right);
                    w.ChamferBox(sc + new Vector3(0, 0.02f, 0.75f), new Vector3(0.08f, 0.6f, 0.42f), 0.03f, Quaternion.identity, new Color(0.6f, 0.3f, 0.2f));
                }
                // spanner and pliers
                Z2Art.Bar(m, new Vector3(1.42f, 4.2f, 0.25f), new Vector3(1.42f, 5.7f, 0.25f), Vector3.left, 0.14f, 0.05f, Pal.Iron, 0.01f);
                {
                    var rr = new MeshBuilder();
                    rr.Ring(Vector3.zero, 0.08f, 0.17f, 0.05f, 8, Pal.Iron);
                    m.Add(rr, Matrix4x4.TRS(new Vector3(1.4f, 5.78f, 0.25f), Quaternion.Euler(0, 0, 90), Vector3.one));
                    m.Add(rr, Matrix4x4.TRS(new Vector3(1.4f, 4.12f, 0.25f), Quaternion.Euler(0, 0, 90), Vector3.one));
                }
                Z2Art.Bar(m, new Vector3(1.42f, 4.3f, 1.05f), new Vector3(1.42f, 5.35f, 1.3f), Vector3.left, 0.08f, 0.04f, new Color(0.75f, 0.25f, 0.2f), 0.01f);
                Z2Art.Bar(m, new Vector3(1.42f, 4.3f, 1.55f), new Vector3(1.42f, 5.35f, 1.3f), Vector3.left, 0.08f, 0.04f, new Color(0.75f, 0.25f, 0.2f), 0.01f);
                Z2Art.Bar(m, new Vector3(1.41f, 5.3f, 1.3f), new Vector3(1.41f, 5.75f, 1.3f), Vector3.left, 0.12f, 0.05f, Pal.IronDark, 0.01f);
                // coil of wire on a peg
                {
                    var cw = new MeshBuilder();
                    cw.Ring(Vector3.zero, 0.28f, 0.36f, 0.12f, 12, new Color(0.45f, 0.48f, 0.5f));
                    m.Add(cw, Matrix4x4.TRS(new Vector3(1.38f, 5.0f, 2.4f), Quaternion.Euler(0, 0, 90), Vector3.one));
                    m.Box(new Vector3(1.38f, 5.33f, 2.4f), new Vector3(0.2f, 0.05f, 0.05f), Quaternion.identity, Pal.IronDark);
                }

                // bench vise at the front corner (aisle side), jaws overhanging the edge
                {
                    Vector3 v = new Vector3(-1.15f, 3.5f, 2.95f);
                    Color vg = Z2Art.RackGreen;
                    m.ChamferBox(v + new Vector3(0, 0.04f, 0), new Vector3(0.9f, 0.08f, 0.9f), 0.02f, Quaternion.identity, Z2Art.BlackIron);
                    foreach (float bz in new[] { -0.32f, 0.32f })
                        Z2Art.BoltHead(m, v + new Vector3(0.3f, 0.08f, bz), Vector3.up, 0.05f, Pal.Iron);
                    m.ChamferBox(v + new Vector3(0.05f, 0.35f, 0), new Vector3(0.6f, 0.55f, 0.6f), 0.06f, Quaternion.identity, vg, 0f, Props.Lighten(vg, 0.1f));
                    m.ChamferBox(v + new Vector3(0.1f, 0.8f, 0), new Vector3(0.24f, 0.4f, 1.0f), 0.04f, Quaternion.identity, vg, 0f, Props.Lighten(vg, 0.1f));
                    m.ChamferBox(v + new Vector3(-0.42f, 0.8f, 0), new Vector3(0.24f, 0.4f, 1.0f), 0.04f, Quaternion.identity, vg, 0f, Props.Lighten(vg, 0.1f));
                    m.Box(v + new Vector3(-0.03f, 0.86f, 0), new Vector3(0.03f, 0.28f, 0.96f), Quaternion.identity, Pal.IronDark);
                    m.Box(v + new Vector3(-0.29f, 0.86f, 0), new Vector3(0.03f, 0.28f, 0.96f), Quaternion.identity, Pal.IronDark);
                    foreach (float bz in new[] { -0.2f, 0.2f })
                        m.Cylinder(v + new Vector3(-0.55f, 0.55f, bz), 0.04f, 0.04f, 0.75f, 6, Quaternion.Euler(0, 0, -90), Pal.Iron);
                    m.Cylinder(v + new Vector3(-1.05f, 0.62f, 0), 0.07f, 0.07f, 1.0f, 8, Quaternion.Euler(0, 0, -90), Pal.Iron);
                    m.Cylinder(v + new Vector3(-1.05f, 0.62f, -0.45f), 0.035f, 0.035f, 0.9f, 6, Quaternion.Euler(90, 0, 0), Pal.Iron);
                    m.Ico(v + new Vector3(-1.05f, 0.62f, -0.48f), Vector3.one * 0.07f, 0, Pal.IronDark);
                    m.Ico(v + new Vector3(-1.05f, 0.62f, 0.48f), Vector3.one * 0.07f, 0, Pal.IronDark);
                }
                // on the top: mallet, a tin of screwdrivers, a notebook with a pencil, a small brass cog
                {
                    Quaternion mq = Quaternion.Euler(0, 20, 0);
                    Vector3 mh = new Vector3(0.45f, 3.71f, 0.45f);
                    w.ChamferBox(mh, new Vector3(0.36f, 0.42f, 0.66f), 0.05f, mq, new Color(0.62f, 0.45f, 0.3f));
                    Z2Art.Bar(w, mh + mq * new Vector3(-0.15f, -0.08f, 0), mh + mq * new Vector3(-1.2f, -0.12f, 0), Vector3.up, 0.11f, 0.11f, Pal.WoodLight, 0.03f);
                }
                m.Cylinder(new Vector3(0.7f, 3.5f, -0.9f), 0.28f, 0.28f, 0.6f, 10, Quaternion.identity, new Color(0.62f, 0.66f, 0.66f), Pal.IronDark);
                m.Cylinder(new Vector3(0.7f, 3.68f, -0.9f), 0.29f, 0.29f, 0.24f, 10, Quaternion.identity, Pal.Teal);
                Color[] hc = { Pal.RobotAccent, Pal.FlowerYellow, Pal.Teal };
                for (int s = 0; s < 3; s++)
                {
                    Quaternion tq = Quaternion.Euler(rng.R(-12, 12), 0, rng.R(-12, 12));
                    Vector3 sb = new Vector3(0.62f + s * 0.09f, 4.0f, -0.98f + s * 0.08f);
                    m.Cylinder(sb, 0.05f, 0.05f, 0.35f, 6, tq, hc[s]);
                    m.Cylinder(sb - tq * Vector3.up * 0.1f, 0.025f, 0.025f, 0.12f, 4, tq, Pal.Iron);
                }
                w.Box(new Vector3(0.1f, 3.52f, -1.75f), new Vector3(0.72f, 0.05f, 0.92f), Quaternion.Euler(0, 8, 0), Pal.RobotAccent);
                w.Box(new Vector3(0.1f, 3.56f, -1.75f), new Vector3(0.68f, 0.04f, 0.86f), Quaternion.Euler(0, 8, 0), Pal.Cream);
                w.Box(new Vector3(0.12f, 3.58f, -1.75f), new Vector3(0.66f, 0.01f, 0.04f), Quaternion.Euler(0, 8, 0), Pal.RobotDark);
                w.Box(new Vector3(-0.15f, 3.6f, -1.55f), new Vector3(0.05f, 0.05f, 0.7f), Quaternion.Euler(0, -25, 0), Pal.FlowerYellow);
                {
                    var cg = new MeshBuilder();
                    cg.Cylinder(Vector3.zero, 0.3f, 0.3f, 0.08f, 12, Quaternion.identity, Pal.Brass, Props.Lighten(Pal.Brass, 0.15f));
                    for (int t = 0; t < 10; t++)
                    {
                        Quaternion q = Quaternion.Euler(0, t * 36f, 0);
                        cg.Box(q * new Vector3(0, 0.04f, 0.34f), new Vector3(0.09f, 0.08f, 0.1f), q, Pal.Brass);
                    }
                    cg.Cylinder(new Vector3(0, -0.005f, 0), 0.08f, 0.08f, 0.1f, 8, Quaternion.identity, Pal.IronDark);
                    m.Add(cg, Matrix4x4.TRS(new Vector3(0.75f, 3.5f, 1.55f), Quaternion.identity, Vector3.one));
                }
                // toolbox and a paint tin on the lower shelf
                m.ChamferBox(new Vector3(0.1f, 1.33f, -1.9f), new Vector3(1.0f, 0.75f, 1.8f), 0.05f, Quaternion.identity, new Color(0.7f, 0.22f, 0.18f), 0f, new Color(0.78f, 0.28f, 0.22f));
                m.Box(new Vector3(-0.41f, 1.45f, -1.9f), new Vector3(0.02f, 0.03f, 1.7f), Quaternion.identity, new Color(0.4f, 0.12f, 0.1f));
                m.Box(new Vector3(0.1f, 1.78f, -1.9f), new Vector3(0.12f, 0.12f, 1.0f), Quaternion.identity, Z2Art.BlackIron);
                foreach (float lz in new[] { -2.4f, -1.4f })
                    m.Box(new Vector3(-0.41f, 1.5f, lz), new Vector3(0.04f, 0.16f, 0.14f), Quaternion.identity, Pal.Brass);
                m.Cylinder(new Vector3(0.2f, 0.95f, 1.6f), 0.4f, 0.4f, 0.75f, 10, Quaternion.identity, Pal.Teal, Pal.Iron);
                m.Cylinder(new Vector3(0.2f, 1.2f, 1.6f), 0.41f, 0.41f, 0.25f, 10, Quaternion.identity, Pal.Cream);

                // the giant spanner leaning on the bench (same pose as before)
                Vector3 sp = new Vector3(-1.9f, 0f, -1.5f);
                Quaternion sq = Quaternion.Euler(0, 0, -18f);
                m.ChamferBox(sp + sq * new Vector3(0, 2.4f, 0), new Vector3(0.25f, 4.8f, 0.7f), 0.06f, sq, Pal.Iron);
                m.ChamferBox(sp + sq * new Vector3(-0.13f, 2.4f, 0), new Vector3(0.02f, 3.6f, 0.36f), 0.005f, sq, Props.Darken(Pal.Iron, 0.2f));
                var head = new MeshBuilder();
                head.Ring(Vector3.zero, 0.45f, 0.85f, 0.25f, 10, Pal.Iron);
                m.Add(head, Matrix4x4.TRS(sp + sq * new Vector3(0, 4.9f, -0.12f), sq * Quaternion.Euler(90f, 0, 0), Vector3.one));

                var tr = Matrix4x4.TRS(wc, wq, Vector3.one);
                wood.Add(w, tr);
                metal.Add(m, tr);
            }

            Props.Spawn("Z2ClutterWood", wood, root, Vector3.zero, Quaternion.identity, MatLib.VLit, false);
            Props.Spawn("Z2ClutterMetal", metal, root, Vector3.zero, Quaternion.identity, MatLib.VLitSpec, false);
        }
    }
}
