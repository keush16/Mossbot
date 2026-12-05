using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>
    /// Materials are created by BuildTools.Setup as assets under Resources/Materials (so the URP shader
    /// variants are included in the build). This class loads them, with code fallbacks for tests.
    /// </summary>
    public static class MatLib
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Texture2D soft, shaft;

        public static Material Get(string name)
        {
            if (cache.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("Materials/" + name);
            if (m == null) m = Fallback(name);
            cache[name] = m;
            return m;
        }

        static Material Fallback(string name)
        {
            Shader s = Shader.Find(name.StartsWith("V") ? "MossBot/VertexLit" : "Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            var m = new Material(s) { name = name + "_fallback" };
            return m;
        }

        /// <summary>Opaque vertex-coloured lit material.</summary>
        public static Material VLit => Get("VLit");
        /// <summary>Vertex-coloured with specular highlight (metal, glass shards, robot shell).</summary>
        public static Material VLitSpec => Get("VLitSpec");
        public static Material Glass => Get("Glass");
        public static Material Water => Get("Water");
        public static Material Ghost => Get("Ghost");
        public static Material GhostBad => Get("GhostBad");

        static Material particle, shaftMat;

        public static Material Particle
        {
            get
            {
                if (particle == null)
                {
                    particle = new Material(Get("Particle"));
                    particle.SetTexture("_BaseMap", SoftDot);
                    particle.mainTexture = SoftDot;
                }
                return particle;
            }
        }

        public static Material Shaft
        {
            get
            {
                if (shaftMat == null)
                {
                    shaftMat = new Material(Get("Shaft"));
                    shaftMat.SetTexture("_BaseMap", ShaftTex);
                    shaftMat.mainTexture = ShaftTex;
                }
                return shaftMat;
            }
        }

        public static Texture2D SoftDot
        {
            get
            {
                if (soft != null) return soft;
                const int S = 64;
                soft = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    soft.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                soft.Apply();
                return soft;
            }
        }

        /// <summary>Soft vertical light-shaft gradient: fades at both sides and towards the bottom.</summary>
        public static Texture2D ShaftTex
        {
            get
            {
                if (shaft != null) return shaft;
                const int W = 32, Hh = 64;
                shaft = new Texture2D(W, Hh, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Shaft" };
                for (int y = 0; y < Hh; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / Hh;
                    float side = Mathf.Sin(u * Mathf.PI);
                    side *= side;
                    float a = side * Mathf.SmoothStep(0f, 1f, v) * Mathf.SmoothStep(1f, 0.85f, v);
                    shaft.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                shaft.Apply();
                return shaft;
            }
        }

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static void Tint(Renderer r, Color c)
        {
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, c);
            r.SetPropertyBlock(mpb);
        }
    }
}
