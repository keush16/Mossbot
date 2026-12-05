using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MossBot
{
    /// <summary>
    /// Craft panel thumbnails: each recipe's real in-game 3D model (the same meshes used when the machine is placed,
    /// the cart / boat as spawned) is rendered once, 3/4 view with soft studio lights, into a small sprite.
    /// Upgrades that have no world mesh get a small prop built from the same parts as the robot (tank tube, LED pack…).
    /// Rendered synchronously far below the world and destroyed straight away; cached for the session.
    /// </summary>
    public static class ItemThumbs
    {
        public const int Size = 160;
        const int Layer = 31;
        public static readonly Color Bg = new Color(0.165f, 0.2f, 0.18f, 1f);
        static readonly Color Plinth = new Color(0.23f, 0.27f, 0.24f);
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static RenderTexture rt;

        public static Sprite Get(string id)
        {
            if (cache.TryGetValue(id, out var s) && s != null) return s;
            s = null;
            try { s = Render(id); }
            catch (System.Exception e) { Debug.LogWarning("[MossBot] thumb " + id + " failed: " + e.Message); }
            cache[id] = s;
            return s;
        }

        /// <summary>Recipes that have a model here (locked Zone 3+ rows are text only).</summary>
        public static bool Has(string id)
        {
            switch (id)
            {
                case "sprinkler": case "pad": case "beacon": case "dew": case "processor": case "cart": case "cartbed":
                case "boat": case "bag1": case "bag2": case "bat1": case "bat2": case "tank": case "magnet":
                case "alloy": case "motor": case "biocell": case "tool1": case "tool2": case "tool3": return true;
            }
            return false;
        }

        /// <summary>Capture mode: write each thumbnail and a contact sheet (ids in a 6-wide grid) to dir.</summary>
        public static void Export(string dir, string[] ids)
        {
            int cols = 6, rows = (ids.Length + cols - 1) / cols, pad = 8;
            var sheet = new Texture2D(cols * (Size + pad) + pad, rows * (Size + pad) + pad, TextureFormat.RGBA32, false);
            var fill = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(33, 41, 36, 255);
            sheet.SetPixels32(fill);
            for (int i = 0; i < ids.Length; i++)
            {
                var sp = Get(ids[i]);
                if (sp == null) continue;
                var px = sp.texture.GetPixels32();
                int ox = pad + (i % cols) * (Size + pad), oy = sheet.height - (pad + (i / cols + 1) * (Size + pad)) + pad;
                var bg = new Color32(33, 41, 36, 255);
                for (int k = 0; k < px.Length; k++)
                {
                    var c = px[k];
                    float a = c.a / 255f;
                    px[k] = new Color32((byte)(c.r * a + bg.r * (1 - a)), (byte)(c.g * a + bg.g * (1 - a)), (byte)(c.b * a + bg.b * (1 - a)), 255);
                }
                sheet.SetPixels32(ox, oy, Size, Size, px);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "thumb_" + ids[i] + ".png"), sp.texture.EncodeToPNG());
            }
            sheet.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "thumbs_sheet.png"), sheet.EncodeToPNG());
            Object.Destroy(sheet);
        }

        // ------------------------------------------------------------------ render
        static Sprite Render(string id)
        {
            if (!Has(id)) return null;
            var root = new GameObject("ThumbStudio_" + id);
            root.transform.position = new Vector3(0f, -600f, 0f);
            Vector2 view = Build(id, root.transform);   // x = yaw, y = pitch
            var rends = root.GetComponentsInChildren<MeshRenderer>();
            if (rends.Length == 0) { Object.DestroyImmediate(root); return null; }
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layer;
            foreach (var r in rends) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // bounds -> plinth disc under the model
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            float pr = Mathf.Max(b.extents.x, b.extents.z) * 1.02f;
            if (!id.StartsWith("tool"))
            {
                var pm = new MeshBuilder();
                pm.Cylinder(Vector3.zero, pr, pr * 0.97f, pr * 0.06f, 32, Quaternion.identity, Props.Darken(Plinth, 0.25f), Plinth);
                var plinth = Props.Spawn("Plinth", pm, root.transform, Vector3.zero, Quaternion.identity, MatLib.VLit, false, false);
                plinth.transform.position = new Vector3(b.center.x, b.min.y - pr * 0.06f, b.center.z);
                plinth.layer = Layer;
            }

            // camera (orthographic 3/4 view fitted to the model's vertices)
            Quaternion camRot = Quaternion.Euler(view.y, view.x + 180f, 0f);
            Vector3 fwd = camRot * Vector3.forward;
            Vector3 c = b.center;
            var camGo = new GameObject("ThumbCam");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Bg;
            cam.cullingMask = 1 << Layer;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;

            // tight fit in camera space (model only, plinth may be cropped a bit at the sides)
            Matrix4x4 w2c = Matrix4x4.TRS(c - fwd * 50f, camRot, Vector3.one).inverse;
            Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
            foreach (var r in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = r.sharedMesh;
                if (mesh == null) continue;
                Matrix4x4 m = w2c * r.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices)
                {
                    Vector3 p = m.MultiplyPoint3x4(v);
                    mn = Vector2.Min(mn, p);
                    mx = Vector2.Max(mx, p);
                }
            }
            Vector2 mid = (mn + mx) * 0.5f;
            float half = Mathf.Max(mx.x - mn.x, mx.y - mn.y) * 0.5f;
            cam.orthographicSize = half * 1.12f;
            camGo.transform.rotation = camRot;
            camGo.transform.position = c - fwd * 50f + camRot * new Vector3(mid.x, mid.y, 0f);

            // studio lights: warm key from upper left, cool rim/fill from behind right. World lights are muted meanwhile.
            var others = new List<Light>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.enabled) { others.Add(l); l.enabled = false; }
            Light oldSun = RenderSettings.sun;
            bool oldFog = RenderSettings.fog;
            var oldAmbMode = RenderSettings.ambientMode;
            Color oldSky = RenderSettings.ambientSkyColor, oldEq = RenderSettings.ambientEquatorColor, oldGr = RenderSettings.ambientGroundColor;
            var oldProbe = RenderSettings.ambientProbe;

            var key = MakeLight("Key", Quaternion.Euler(42f, view.x + 180f - 48f, 0f), new Color(1f, 0.95f, 0.86f), 1.0f);
            var rim = MakeLight("Rim", Quaternion.Euler(28f, view.x + 180f + 150f, 0f), new Color(0.75f, 0.88f, 1f), 0.45f);
            RenderSettings.sun = key;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            Color sky = new Color(0.72f, 0.76f, 0.8f), eq = new Color(0.62f, 0.6f, 0.55f), gr = new Color(0.35f, 0.34f, 0.3f);
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = eq;
            RenderSettings.ambientGroundColor = gr;
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(eq * 0.5f);
            sh.AddDirectionalLight(Vector3.up, (sky - eq * 0.4f) * 0.7f, 1f);
            sh.AddDirectionalLight(Vector3.down, gr * 0.5f, 1f);
            RenderSettings.ambientProbe = sh;

            Texture2D tex = null;
            try
            {
                if (rt == null)
                {
                    rt = new RenderTexture(Size * 2, Size * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ThumbRT" };
                    rt.Create();
                }
                cam.targetTexture = rt;
                cam.Render();
                var old = RenderTexture.active;
                RenderTexture.active = rt;
                var big = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                big.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                big.Apply();
                RenderTexture.active = old;
                tex = Downsample(big);
                Object.DestroyImmediate(big);
            }
            finally
            {
                cam.targetTexture = null;
                foreach (var l in others) if (l != null) l.enabled = true;
                RenderSettings.sun = oldSun;
                RenderSettings.fog = oldFog;
                RenderSettings.ambientMode = oldAmbMode;
                RenderSettings.ambientSkyColor = oldSky;
                RenderSettings.ambientEquatorColor = oldEq;
                RenderSettings.ambientGroundColor = oldGr;
                RenderSettings.ambientProbe = oldProbe;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) Object.DestroyImmediate(mf.sharedMesh);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(key.gameObject);
                Object.DestroyImmediate(rim.gameObject);
            }
            if (tex == null) return null;
            tex.name = "Thumb_" + id;
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Light MakeLight(string name, Quaternion rot, Color col, float intensity)
        {
            var go = new GameObject("Thumb" + name);
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = col;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>2×2 box filter (extra anti-aliasing) and rounded corners with alpha.</summary>
        static Texture2D Downsample(Texture2D big)
        {
            var src = big.GetPixels32();
            int bw = big.width;
            var dst = new Color32[Size * Size];
            float rad = Size * 0.16f;
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int r = 0, g = 0, b = 0;
                for (int k = 0; k < 4; k++)
                {
                    var p = src[(y * 2 + (k >> 1)) * bw + x * 2 + (k & 1)];
                    r += p.r; g += p.g; b += p.b;
                }
                float px = Mathf.Clamp(x + 0.5f, rad, Size - rad), py = Mathf.Clamp(y + 0.5f, rad, Size - rad);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(px, py));
                float a = Mathf.Clamp01(rad - d + 0.5f);
                dst[y * Size + x] = new Color32((byte)(r / 4), (byte)(g / 4), (byte)(b / 4), (byte)(a * 255f));
            }
            var t = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels32(dst);
            t.Apply(false, false);
            return t;
        }

        // ------------------------------------------------------------------ models
        static GameObject S(MeshBuilder mb, Transform p, Vector3 pos, Material mat = null, Quaternion? rot = null)
            => Props.Spawn("M", mb, p, pos, rot ?? Quaternion.identity, mat ?? MatLib.VLitSpec, false, false);

        /// <summary>Builds the model under t; returns (yaw, pitch) of the 3/4 camera.</summary>
        static Vector2 Build(string id, Transform t)
        {
            switch (id)
            {
                case "sprinkler":
                {
                    var b = new MeshBuilder(); var h = new MeshBuilder();
                    Props.SprinklerMesh(b, h);
                    S(b, t, Vector3.zero); S(h, t, new Vector3(0, 1.25f, 0), null, Quaternion.Euler(0, 20, 0));
                    return new Vector2(35f, 22f);
                }
                case "pad":
                {
                    var b = new MeshBuilder(); Props.ChargePadMesh(b, out _); S(b, t, Vector3.zero);
                    return new Vector2(30f, 38f);
                }
                case "beacon":
                {
                    var b = new MeshBuilder(); Props.BeaconMesh(b); S(b, t, Vector3.zero);
                    return new Vector2(30f, 20f);
                }
                case "dew":
                {
                    var b = new MeshBuilder(); var g = new MeshBuilder();
                    Props.DewCollectorMesh(b, g);
                    S(b, t, Vector3.zero); S(g, t, Vector3.zero, MatLib.Glass);
                    var lv = new MeshBuilder();
                    lv.Cylinder(Vector3.zero, 0.39f, 0.39f, 0.6f, 10, Quaternion.identity, Pal.Water, null, 0.15f);
                    S(lv, t, new Vector3(0, 0.22f, 0)).transform.localScale = new Vector3(1f, 0.55f, 1f);
                    return new Vector2(30f, 24f);
                }
                case "processor":
                {
                    var b = new MeshBuilder(); var p = new MeshBuilder(); var d = new MeshBuilder();
                    Processor.Mesh(b, p, d);
                    S(b, t, Vector3.zero); S(p, t, new Vector3(0.35f, 1.75f, 0f)); S(d, t, new Vector3(-0.85f, 1.05f, 0f));
                    return new Vector2(28f, 22f);
                }
                case "cart":
                    Cart(t, false);
                    return new Vector2(40f, 26f);
                case "cartbed":
                    Cart(t, true);
                    return new Vector2(145f, 30f);
                case "boat":
                {
                    var hull = new MeshBuilder();
                    BoatMeshes.LeafHull(hull); BoatMeshes.Deck(hull);
                    S(hull, t, Vector3.zero);
                    var wm = new MeshBuilder(); Props.Wheel(wm);
                    foreach (float z in new[] { 1.05f, -1.05f })
                    foreach (float x in new[] { -0.92f, 0.92f })
                        S(wm, t, new Vector3(x, 0.3f, z), null, Quaternion.Euler(0, x < 0 ? 180 : 0, 0)).transform.localScale = Vector3.one * 0.62f;
                    var pm = new MeshBuilder(); BoatMeshes.Propeller(pm);
                    S(pm, t, new Vector3(0, 0.42f, -2.62f));
                    return new Vector2(42f, 26f);
                }
                case "bag1": Satchel(t, false); return new Vector2(32f, 20f);
                case "bag2": Satchel(t, true); return new Vector2(32f, 20f);
                case "bat1": Battery(t, false); return new Vector2(34f, 26f);
                case "bat2": Battery(t, true); return new Vector2(34f, 26f);
                case "tank": Tank(t); return new Vector2(30f, 18f);
                case "magnet": Magnet(t); return new Vector2(28f, 18f);
                case "alloy": Plates(t); return new Vector2(32f, 30f);
                case "motor": Motor(t); return new Vector2(36f, 24f);
                case "biocell": BioCell(t); return new Vector2(30f, 20f);
                case "tool1": ToolIcon(t, 1); return new Vector2(52f, 14f);
                case "tool2": ToolIcon(t, 2); return new Vector2(52f, 14f);
                case "tool3": ToolIcon(t, 3); return new Vector2(52f, 14f);
            }
            return new Vector2(35f, 24f);
        }


        /// <summary>HUD tool-mode icon: the robot's multitool arm (same parts as RobotModel) with the mode's effect at the nozzle.</summary>
        public static Sprite Tool(int mode) => Get("tool" + Mathf.Clamp(mode, 1, 3));

        static void ToolIcon(Transform t, int mode)
        {
            var g = new GameObject("ToolG").transform;
            g.SetParent(t, false);
            g.localRotation = Quaternion.Euler(-34f, 0f, 0f);
            var arm = new MeshBuilder();
            arm.Ico(Vector3.zero, Vector3.one * 0.07f, 1, Pal.RobotAccent);
            arm.Cylinder(new Vector3(0, 0, 0.03f), 0.038f, 0.038f, 0.17f, 8, Quaternion.Euler(90, 0, 0), Pal.Iron);
            arm.Cylinder(new Vector3(0, 0, 0.195f), 0.054f, 0.054f, 0.03f, 8, Quaternion.Euler(90, 0, 0), Pal.IronDark);
            arm.Cylinder(new Vector3(0, 0, 0.225f), 0.042f, 0.05f, 0.13f, 8, Quaternion.Euler(90, 0, 0), Pal.Teal, Pal.TealDark);
            arm.Cylinder(new Vector3(0, 0, 0.355f), 0.058f, 0.03f, 0.07f, 8, Quaternion.Euler(90, 0, 0), Pal.Brass);
            arm.Cylinder(new Vector3(0, 0, 0.42f), 0.03f, 0.062f, 0.035f, 12, Quaternion.Euler(90, 0, 0), Pal.Brass, Props.Lighten(Pal.Brass, 0.2f));
            S(arm, g, Vector3.zero);

            var fx = new MeshBuilder();
            Matrix4x4 face = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f));      // ring plane XZ -> XY (faces along the arm)
            Color mint = new Color(0.35f, 0.9f, 0.75f), blue = new Color(0.22f, 0.52f, 1f), gold = new Color(1f, 0.78f, 0.25f);
            if (mode == 1)
            {
                // little horseshoe magnet on the nozzle, poles forward
                var hs = new MeshBuilder();
                Color red = new Color(0.86f, 0.24f, 0.2f);
                const float R = 0.4f, top = 0.62f;
                int seg = 10;
                for (int i = 0; i < seg; i++)
                {
                    float a = Mathf.PI * (i + 0.5f) / seg;
                    Vector3 p = new Vector3(Mathf.Cos(a) * R, top - Mathf.Sin(a) * R, 0);
                    hs.ChamferBox(p, new Vector3(0.26f, R * Mathf.PI / seg + 0.03f, 0.26f), 0.03f, Quaternion.Euler(0, 0, 90f - a * Mathf.Rad2Deg), red, 0f, Props.Lighten(red, 0.08f));
                }
                foreach (float sx in new[] { -1f, 1f })
                {
                    hs.ChamferBox(new Vector3(sx * R, top + 0.2f, 0), new Vector3(0.26f, 0.42f, 0.26f), 0.03f, Quaternion.identity, red, 0f, Props.Lighten(red, 0.08f));
                    hs.ChamferBox(new Vector3(sx * R, top + 0.5f, 0), new Vector3(0.27f, 0.2f, 0.27f), 0.03f, Quaternion.identity, Pal.Cream, 0f, Props.Lighten(Pal.Cream, 0.1f));
                }
                fx.Add(hs, Matrix4x4.TRS(new Vector3(0, 0, 0.5f), Quaternion.LookRotation(Vector3.right, Vector3.forward), Vector3.one * 0.42f));
                // pull rings (wider further out = field lines) and scrap bits being drawn in
                for (int i = 0; i < 3; i++)
                {
                    var rg = new MeshBuilder();
                    float r = 0.2f + i * 0.09f;
                    rg.Ring(Vector3.zero, r - 0.04f, r, 0.04f, 20, mint, 0.3f);
                    fx.Add(rg, Matrix4x4.TRS(new Vector3(0, 0, 1.08f + i * 0.17f), Quaternion.Euler(90f, 0f, 0f), Vector3.one));
                }
                Color scrap = ResInfo.Color(Res.Scrap), glass = ResInfo.Color(Res.Glass);
                fx.Ico(new Vector3(0.1f, 0.08f, 1.5f), new Vector3(0.13f, 0.1f, 0.11f), 1, scrap, 0f, 0.25f, 3);
                fx.Ico(new Vector3(-0.14f, -0.06f, 1.66f), new Vector3(0.1f, 0.09f, 0.1f), 1, Pal.Iron, 0f, 0.25f, 5);
                fx.Ico(new Vector3(0.0f, 0.18f, 1.75f), new Vector3(0.08f, 0.11f, 0.07f), 1, glass, 0.1f, 0.2f, 8);
                fx.Box(new Vector3(-0.1f, 0.2f, 1.45f), new Vector3(0.15f, 0.025f, 0.1f), Quaternion.Euler(20, 25, 10), new Color(0.66f, 0.73f, 0.76f));
            }
            else if (mode == 2)
            {
                Color drop = Color.Lerp(blue, Color.white, 0.12f);
                float[] offY = { 0f, 0.22f, -0.22f };
                for (int s2 = 0; s2 < 3; s2++)
                    for (int i = 0; i < 6; i++)
                    {
                        if (s2 > 0 && i < 1) continue;
                        float u0 = 0.04f + i * 0.165f, u1 = u0 + 0.11f;
                        System.Func<float, Vector3> P = u => new Vector3(0f, 0.3f * u - 0.75f * u * u + offY[s2] * u, 0.55f + u * 1.05f);
                        Vector3 p0 = P(u0), p1 = P(u1), d = p1 - p0;
                        float rr = (s2 == 0 ? 0.062f : 0.044f);
                        fx.Cylinder(p0, rr * 0.8f, rr, d.magnitude, 7, Quaternion.FromToRotation(Vector3.up, d.normalized), i % 2 == 0 ? drop : blue, i % 2 == 0 ? Color.Lerp(drop, Color.white, 0.2f) : blue, 0.1f);
                    }
                // splash where it lands
                for (int k = 0; k < 5; k++)
                {
                    float a = k * Mathf.PI * 2f / 5f;
                    fx.Ico(new Vector3(Mathf.Cos(a) * 0.1f, -0.6f + Mathf.Abs(Mathf.Sin(a)) * 0.14f, 1.7f + Mathf.Sin(a) * 0.14f), Vector3.one * 0.045f, 1, drop, 0.1f);
                }
            }
            else
            {
                // gold repair beam to a wrench, sparks flying
                float zs = 0.47f, ze = 1.15f;
                int n = 7;
                Vector3 prev = new Vector3(0, 0, zs);
                for (int i = 1; i <= n; i++)
                {
                    float u = i / (float)n;
                    Vector3 p = new Vector3(0f, (i % 2 == 0 ? 1f : -1f) * 0.035f * (i == n ? 0f : 1f), Mathf.Lerp(zs, ze, u));
                    Vector3 d = p - prev;
                    var rot = Quaternion.FromToRotation(Vector3.up, d.normalized);
                    fx.Cylinder(prev, 0.04f, 0.04f, d.magnitude, 6, rot, gold, Color.Lerp(gold, Color.white, 0.3f), 0.45f);
                    prev = p;
                }
                fx.Ico(new Vector3(0, 0, zs + 0.01f), Vector3.one * 0.085f, 1, Color.Lerp(gold, Color.white, 0.5f), 0.6f);
                // wrench, handle diagonal in the arm's vertical plane
                var wr = new MeshBuilder();
                Color steel = new Color(0.85f, 0.86f, 0.84f), hole = ItemThumbs.Bg;
                wr.ChamferBox(new Vector3(0, 0f, 0), new Vector3(0.08f, 0.62f, 0.1f), 0.02f, Quaternion.identity, steel);
                wr.Cylinder(new Vector3(-0.045f, 0.32f, 0), 0.17f, 0.17f, 0.09f, 12, Quaternion.Euler(0, 0, 90), steel, Props.Lighten(steel, 0.1f));
                wr.Box(new Vector3(0.0f, 0.42f, 0), new Vector3(0.12f, 0.2f, 0.12f), Quaternion.identity, hole);
                wr.Cylinder(new Vector3(-0.045f, -0.33f, 0), 0.12f, 0.12f, 0.09f, 10, Quaternion.Euler(0, 0, 90), steel, Props.Lighten(steel, 0.1f));
                wr.Cylinder(new Vector3(-0.047f, -0.33f, 0), 0.055f, 0.055f, 0.095f, 8, Quaternion.Euler(0, 0, 90), hole);
                fx.Add(wr, Matrix4x4.TRS(new Vector3(0f, 0.04f, ze + 0.12f), Quaternion.Euler(-52f, 0f, 0f), Vector3.one * 1.0f));
                // sparks
                Vector3[] sp = { new Vector3(0.12f, 0.2f, 1.2f), new Vector3(-0.14f, 0.3f, 1.4f), new Vector3(0.16f, -0.08f, 1.55f), new Vector3(-0.16f, -0.1f, 1.25f), new Vector3(0.05f, 0.42f, 1.18f), new Vector3(0.0f, -0.22f, 1.5f) };
                for (int i = 0; i < sp.Length; i++)
                    fx.Ico(sp[i], new Vector3(0.04f, 0.04f, 0.04f) * (i % 2 == 0 ? 1.4f : 1f), 0, i % 2 == 0 ? gold : Color.Lerp(gold, Color.white, 0.6f), 0.6f);
            }
            S(fx, g, Vector3.zero, MatLib.VLit);
        }

        /// <summary>The spawned cart (body, 4 wheels, wind-up key). With the bed module: raised boards and a full cargo stack.</summary>
        static void Cart(Transform t, bool bed)
        {
            var body = new MeshBuilder(); Props.CartBody(body); S(body, t, Vector3.zero);
            var wm = new MeshBuilder(); Props.Wheel(wm);
            foreach (float z in new[] { 1.0f, -1.0f })
            foreach (float x in new[] { -1.12f, 1.12f })
                S(wm, t, new Vector3(x, 0.45f, z), null, Quaternion.Euler(0, x < 0 ? 180 : 0, 0));
            var km = new MeshBuilder(); Props.WindKey(km); S(km, t, new Vector3(0, 1.2f, -1.55f));
            if (!bed) return;
            var m = new MeshBuilder();
            // extension boards on top of the bed walls (brass corner straps)
            m.ChamferBox(new Vector3(0, 1.62f, -1.45f), new Vector3(1.9f, 0.42f, 0.1f), 0.03f, Quaternion.identity, Pal.Wood);
            m.ChamferBox(new Vector3(-0.92f, 1.62f, -0.55f), new Vector3(0.1f, 0.42f, 1.9f), 0.03f, Quaternion.identity, Pal.Wood);
            m.ChamferBox(new Vector3(0.92f, 1.62f, -0.55f), new Vector3(0.1f, 0.42f, 1.9f), 0.03f, Quaternion.identity, Pal.Wood);
            foreach (float x in new[] { -0.92f, 0.92f })
            foreach (float z in new[] { -1.45f, 0.38f })
                m.Box(new Vector3(x, 1.45f, z), new Vector3(0.14f, 0.5f, 0.14f), Quaternion.identity, Pal.Brass);
            // cargo cubes (same 0.36 blocks the cart stacks), resource colours
            Res[] kinds = { Res.Scrap, Res.Glass, Res.Seed, Res.Copper, Res.AlloyPlate, Res.Scrap, Res.Glass, Res.Scrap };
            int i = 0;
            for (int row = 0; row < 4; row++)
            for (int col = 0; col < 4; col++)
            {
                int hgt = 1 + ((row + col * 3) % 3);
                for (int k = 0; k < hgt; k++)
                {
                    Vector3 p = new Vector3(-0.6f + col * 0.4f, 1.05f + k * 0.21f, -1.25f + row * 0.45f);
                    m.ChamferBox(p, new Vector3(0.36f, 0.2f, 0.36f), 0.04f, Quaternion.identity, ResInfo.Color(kinds[i++ % kinds.Length]));
                }
            }
            S(m, t, Vector3.zero);
        }

        /// <summary>Canvas satchel with brass buckles (backpack upgrade; Lv.2 is deeper with side pockets).</summary>
        static void Satchel(Transform t, bool big)
        {
            var m = new MeshBuilder();
            Color cv = Z2Art.Canvas, cvD = big ? Pal.TealDark : Props.Darken(Z2Art.Canvas, 0.22f), strap = Pal.WoodDark;
            float w = big ? 0.86f : 0.72f, h = big ? 0.82f : 0.7f, d = big ? 0.5f : 0.36f;
            m.ChamferBox(new Vector3(0, h * 0.5f, 0), new Vector3(w, h, d), 0.1f, Quaternion.identity, cv, 0f, Props.Lighten(cv, 0.08f));
            // flap over the top + front
            m.ChamferBox(new Vector3(0, h - 0.02f, 0.02f), new Vector3(w + 0.04f, 0.08f, d + 0.06f), 0.04f, Quaternion.identity, cvD);
            m.ChamferBox(new Vector3(0, h * 0.72f, d * 0.5f + 0.02f), new Vector3(w * 0.9f, h * 0.48f, 0.05f), 0.04f, Quaternion.identity, cvD);
            // straps + buckles
            foreach (float sx in new[] { -1f, 1f })
            {
                m.Box(new Vector3(sx * w * 0.26f, h * 0.5f, d * 0.5f + 0.05f), new Vector3(0.07f, h * 0.82f, 0.02f), Quaternion.identity, strap);
                m.ChamferBox(new Vector3(sx * w * 0.26f, h * 0.5f, d * 0.5f + 0.07f), new Vector3(0.12f, 0.1f, 0.03f), 0.01f, Quaternion.identity, Pal.Brass);
            }
            // carry handle
            m.Box(new Vector3(0, h + 0.1f, 0), new Vector3(0.3f, 0.05f, 0.06f), Quaternion.identity, strap);
            foreach (float sx in new[] { -1f, 1f })
                m.Box(new Vector3(sx * 0.15f, h + 0.05f, 0), new Vector3(0.05f, 0.1f, 0.06f), Quaternion.identity, strap);
            // front patch: orange robot-accent tag (Lv.1) / two tags (Lv.2)
            m.ChamferBox(new Vector3(0, h * 0.3f, d * 0.5f + 0.01f), new Vector3(0.22f, 0.12f, 0.02f), 0.01f, Quaternion.identity, Pal.RobotAccent);
            if (big)
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    m.ChamferBox(new Vector3(sx * (w * 0.5f + 0.08f), h * 0.36f, 0.02f), new Vector3(0.16f, h * 0.5f, d * 0.7f), 0.05f, Quaternion.identity, cvD, 0f, cv);
                    m.Box(new Vector3(sx * (w * 0.5f + 0.165f), h * 0.42f, 0.02f), new Vector3(0.02f, 0.06f, 0.1f), Quaternion.identity, Pal.Brass);
                }
                m.ChamferBox(new Vector3(0, 0.04f, 0), new Vector3(w + 0.02f, 0.08f, d + 0.02f), 0.03f, Quaternion.identity, Pal.WoodDark);
            }
            S(m, t, Vector3.zero);
        }

        /// <summary>Battery pack: dark case, 5-segment LED strip (same diegetic LEDs as the robot's back plate), brass terminals.</summary>
        static void Battery(Transform t, bool big)
        {
            var m = new MeshBuilder();
            int cells = big ? 4 : 3;
            float w = cells * 0.24f + 0.08f;
            m.ChamferBox(new Vector3(0, 0.3f, 0), new Vector3(w, 0.6f, 0.4f), 0.05f, Quaternion.identity, Pal.RobotDark, 0f, Props.Lighten(Pal.RobotDark, 0.1f));
            for (int i = 0; i < cells; i++)
            {
                float x = -w * 0.5f + 0.16f + i * 0.24f;
                m.Cylinder(new Vector3(x, 0.6f, 0), 0.095f, 0.095f, 0.08f, 12, Quaternion.identity, Pal.Cream, Props.Lighten(Pal.Cream, 0.1f));
                m.Cylinder(new Vector3(x, 0.68f, 0), 0.04f, 0.04f, 0.04f, 8, Quaternion.identity, Pal.Brass);
            }
            for (int i = 0; i < 5; i++)
                m.ChamferBox(new Vector3(-0.24f + i * 0.12f, 0.3f, 0.205f), new Vector3(0.09f, 0.07f, 0.02f), 0.01f, Quaternion.identity,
                    i < 4 ? new Color(0.55f, 0.95f, 0.6f) : new Color(0.3f, 0.4f, 0.34f), i < 4 ? 0.6f : 0f);
            m.ChamferBox(new Vector3(0, 0.12f, 0.205f), new Vector3(w * 0.8f, 0.05f, 0.02f), 0.01f, Quaternion.identity, Pal.RobotAccent);
            foreach (float sx in new[] { -1f, 1f })
                m.Box(new Vector3(sx * (w * 0.5f + 0.01f), 0.3f, 0), new Vector3(0.03f, 0.45f, 0.3f), Quaternion.identity, Pal.Iron);
            S(m, t, Vector3.zero);
        }

        /// <summary>Big water tank: the robot's side tank (glass tube between brass caps, iron straps) scaled up, water inside.</summary>
        static void Tank(Transform t)
        {
            var m = new MeshBuilder();
            float r = 0.32f, hgt = 1.2f;
            m.Cylinder(new Vector3(0, 0f, 0), r + 0.05f, r + 0.05f, 0.14f, 16, Quaternion.identity, Pal.Brass, Props.Lighten(Pal.Brass, 0.12f));
            m.Cylinder(new Vector3(0, hgt + 0.14f, 0), r + 0.05f, r - 0.04f, 0.16f, 16, Quaternion.identity, Pal.Brass, Props.Lighten(Pal.Brass, 0.15f));
            m.Cylinder(new Vector3(0, hgt + 0.3f, 0), 0.08f, 0.08f, 0.1f, 8, Quaternion.identity, Pal.IronDark);
            foreach (float y in new[] { 0.4f, 0.95f })
                m.Cylinder(new Vector3(0, y, 0), r + 0.025f, r + 0.025f, 0.06f, 16, Quaternion.identity, Pal.IronDark);
            S(m, t, Vector3.zero);
            var w = new MeshBuilder();
            w.Cylinder(Vector3.zero, r - 0.03f, r - 0.03f, hgt * 0.72f, 16, Quaternion.identity, Pal.Water, Props.Lighten(Pal.Water, 0.25f), 0.12f);
            S(w, t, new Vector3(0, 0.15f, 0));
            var g = new MeshBuilder();
            g.Cylinder(Vector3.zero, r, r, hgt, 16, Quaternion.identity, Color.white);
            S(g, t, new Vector3(0, 0.14f, 0), MatLib.Glass);
        }

        /// <summary>Horseshoe magnet head for the multitool (orange like the robot accents, iron poles, copper coils).</summary>
        static void Magnet(Transform t)
        {
            var m = new MeshBuilder();
            Color red = Pal.RobotAccent;
            const float R = 0.4f, top = 0.62f;
            int seg = 10;
            for (int i = 0; i < seg; i++)
            {
                float a = Mathf.PI * (i + 0.5f) / seg;
                Vector3 p = new Vector3(Mathf.Cos(a) * R, top - Mathf.Sin(a) * R, 0);
                m.ChamferBox(p, new Vector3(0.26f, R * Mathf.PI / seg + 0.03f, 0.26f), 0.03f, Quaternion.Euler(0, 0, 90f - a * Mathf.Rad2Deg), red, 0f, Props.Lighten(red, 0.08f));
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                m.ChamferBox(new Vector3(sx * R, top + 0.2f, 0), new Vector3(0.26f, 0.42f, 0.26f), 0.03f, Quaternion.identity, red, 0f, Props.Lighten(red, 0.08f));
                m.ChamferBox(new Vector3(sx * R, top + 0.5f, 0), new Vector3(0.27f, 0.2f, 0.27f), 0.03f, Quaternion.identity, Pal.Iron, 0f, Props.Lighten(Pal.Iron, 0.25f));
            }
            m.Box(new Vector3(0, top - R - 0.02f, 0.135f), new Vector3(0.3f, 0.06f, 0.01f), Quaternion.identity, Pal.Cream);
            S(m, t, Vector3.zero);
        }

        static void Plates(Transform t)
        {
            var m = new MeshBuilder();
            for (int i = 0; i < 3; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 9f - 9f, 0);
                Vector3 c = new Vector3(0, 0.06f + i * 0.13f, 0);
                m.ChamferBox(c, new Vector3(1.1f, 0.1f, 0.75f), 0.025f, q, Pal.Jit(Pal.Iron, 0.06f, i * 0.3f), 0f, Props.Lighten(Pal.Iron, 0.22f));
                foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f })
                    m.Cylinder(c + q * new Vector3(sx * 0.46f, 0.05f, sz * 0.29f), 0.04f, 0.035f, 0.025f, 6, q, Pal.Brass);
            }
            S(m, t, Vector3.zero);
        }

        static void Motor(Transform t)
        {
            var m = new MeshBuilder();
            Quaternion side = Quaternion.Euler(0, 0, -90);
            m.Cylinder(new Vector3(-0.4f, 0.4f, 0), 0.34f, 0.34f, 0.8f, 14, side, Pal.Teal, Props.Lighten(Pal.Teal, 0.1f));
            for (int i = 0; i < 4; i++)
                m.Cylinder(new Vector3(-0.3f + i * 0.17f, 0.4f, 0), 0.36f, 0.36f, 0.08f, 14, side, new Color(0.82f, 0.48f, 0.3f));
            m.Cylinder(new Vector3(0.4f, 0.4f, 0), 0.28f, 0.2f, 0.12f, 14, side, Pal.Brass);
            m.Cylinder(new Vector3(0.52f, 0.4f, 0), 0.05f, 0.05f, 0.3f, 8, side, Pal.Iron);
            m.ChamferBox(new Vector3(0, 0.06f, 0), new Vector3(0.9f, 0.12f, 0.6f), 0.03f, Quaternion.identity, Pal.IronDark);
            S(m, t, Vector3.zero);
        }

        static void BioCell(Transform t)
        {
            var m = new MeshBuilder();
            m.Cylinder(Vector3.zero, 0.3f, 0.3f, 0.14f, 14, Quaternion.identity, Pal.Brass);
            m.Cylinder(new Vector3(0, 0.86f, 0), 0.3f, 0.22f, 0.14f, 14, Quaternion.identity, Pal.Brass);
            m.Ico(new Vector3(0, 0.5f, 0), new Vector3(0.2f, 0.3f, 0.2f), 1, new Color(0.55f, 0.92f, 0.45f), 0.5f);
            S(m, t, Vector3.zero);
            var g = new MeshBuilder();
            g.Cylinder(Vector3.zero, 0.26f, 0.26f, 0.72f, 14, Quaternion.identity, Color.white);
            S(g, t, new Vector3(0, 0.14f, 0), MatLib.Glass);
        }
    }
}
