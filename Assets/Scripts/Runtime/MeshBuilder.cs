using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MossBot
{
    /// <summary>
    /// Flat-shaded, vertex-coloured low-poly mesh builder. Vertex alpha encodes emission
    /// (255 = none, 0 = full) for the MossBot/VertexLit shader.
    /// </summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Color32> C = new List<Color32>();
        public readonly List<int> T = new List<int>();

        public static Color32 Col(Color c, float emission = 0f)
        {
            Color32 k = c;
            k.a = (byte)Mathf.RoundToInt(255f * (1f - Mathf.Clamp01(emission)));
            return k;
        }

        public int VertexCount => V.Count;

        /// <summary>Triangle with the given winding (clockwise when seen from the front, Unity convention).</summary>
        public void TriRaw(Vector3 a, Vector3 b, Vector3 c, Color32 col)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            float len = n.magnitude;
            if (len < 1e-9f) return;
            n /= len;
            int i = V.Count;
            V.Add(a); V.Add(b); V.Add(c);
            N.Add(n); N.Add(n); N.Add(n);
            C.Add(col); C.Add(col); C.Add(col);
            T.Add(i); T.Add(i + 1); T.Add(i + 2);
        }

        /// <summary>Triangle oriented so its normal points away from 'inside'.</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 col, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) TriRaw(a, c, b, col);
            else TriRaw(a, b, c, col);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col, Vector3 inside)
        {
            Tri(a, b, c, col, inside);
            Tri(a, c, d, col, inside);
        }

        public void QuadRaw(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col)
        {
            TriRaw(a, b, c, col);
            TriRaw(a, c, d, col);
        }

        public void TriDouble(Vector3 a, Vector3 b, Vector3 c, Color32 col)
        {
            TriRaw(a, b, c, col);
            TriRaw(a, c, b, col);
        }

        public void Box(Vector3 center, Vector3 size, Quaternion rot, Color col, float emission = 0f)
        {
            Box(center, size, rot, Col(col, emission), Col(col, emission));
        }

        public void Box(Vector3 center, Vector3 size, Quaternion rot, Color32 top, Color32 side)
        {
            Vector3 h = size * 0.5f;
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                var l = new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
                p[i] = center + rot * l;
            }
            Quad(p[2], p[3], p[7], p[6], top, center);
            Quad(p[0], p[1], p[5], p[4], side, center);
            Quad(p[1], p[3], p[7], p[5], side, center);
            Quad(p[0], p[2], p[6], p[4], side, center);
            Quad(p[4], p[5], p[7], p[6], side, center);
            Quad(p[0], p[1], p[3], p[2], side, center);
        }

        /// <summary>Box with chamfered (bevelled) edges: softer silhouette for props and the robot.</summary>
        public void ChamferBox(Vector3 center, Vector3 size, float bevel, Quaternion rot, Color col, float emission = 0f, Color? topCol = null)
        {
            Color32 c = Col(col, emission);
            Color32 ct = topCol.HasValue ? Col(topCol.Value, emission) : c;
            Vector3 h = size * 0.5f;
            bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.95f);
            // vertex for corner (sx,sy,sz) on face axis a
            Vector3 P(int sx, int sy, int sz, int a)
            {
                float x = sx * (a == 0 ? h.x : h.x - bevel);
                float y = sy * (a == 1 ? h.y : h.y - bevel);
                float z = sz * (a == 2 ? h.z : h.z - bevel);
                return center + rot * new Vector3(x, y, z);
            }
            int[] s = { -1, 1 };
            // main faces
            foreach (int sx in s) Quad(P(sx, -1, -1, 0), P(sx, 1, -1, 0), P(sx, 1, 1, 0), P(sx, -1, 1, 0), c, center);
            foreach (int sy in s) Quad(P(-1, sy, -1, 1), P(1, sy, -1, 1), P(1, sy, 1, 1), P(-1, sy, 1, 1), sy > 0 ? ct : c, center);
            foreach (int sz in s) Quad(P(-1, -1, sz, 2), P(1, -1, sz, 2), P(1, 1, sz, 2), P(-1, 1, sz, 2), c, center);
            // edges
            foreach (int sx in s) foreach (int sy in s)
                Quad(P(sx, sy, -1, 0), P(sx, sy, 1, 0), P(sx, sy, 1, 1), P(sx, sy, -1, 1), sy > 0 ? ct : c, center);
            foreach (int sx in s) foreach (int sz in s)
                Quad(P(sx, -1, sz, 0), P(sx, 1, sz, 0), P(sx, 1, sz, 2), P(sx, -1, sz, 2), c, center);
            foreach (int sy in s) foreach (int sz in s)
                Quad(P(-1, sy, sz, 1), P(1, sy, sz, 1), P(1, sy, sz, 2), P(-1, sy, sz, 2), sy > 0 ? ct : c, center);
            // corners
            foreach (int sx in s) foreach (int sy in s) foreach (int sz in s)
                Tri(P(sx, sy, sz, 0), P(sx, sy, sz, 1), P(sx, sy, sz, 2), sy > 0 ? ct : c, center);
        }

        /// <summary>Prism / truncated cone along local up. bottom = base centre.</summary>
        public void Cylinder(Vector3 bottom, float rBottom, float rTop, float height, int sides, Quaternion rot,
            Color side, Color? cap = null, float emission = 0f, float phase = 0f, bool caps = true)
        {
            Color32 cs = Col(side, emission), cc = Col(cap ?? side, emission);
            sides = Mathf.Max(3, sides);
            Vector3 up = rot * Vector3.up;
            Vector3 topC = bottom + up * height;
            Vector3 inside = bottom + up * (height * 0.5f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f + phase;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f + phase;
                Vector3 d0 = rot * new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 d1 = rot * new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 b0 = bottom + d0 * rBottom, b1 = bottom + d1 * rBottom;
                Vector3 t0 = topC + d0 * rTop, t1 = topC + d1 * rTop;
                if (rTop > 0.0001f && rBottom > 0.0001f) Quad(b0, b1, t1, t0, cs, inside);
                else if (rTop <= 0.0001f) Tri(b0, b1, topC, cs, inside);
                else Tri(t0, t1, bottom, cs, inside);
                if (caps && rTop > 0.0001f) Tri(topC, t0, t1, cc, inside);
                if (caps && rBottom > 0.0001f) Tri(bottom, b1, b0, cc, inside);
            }
        }

        static readonly Vector3[] icoV =
        {
            new Vector3(-1, 1.618f, 0), new Vector3(1, 1.618f, 0), new Vector3(-1, -1.618f, 0), new Vector3(1, -1.618f, 0),
            new Vector3(0, -1, 1.618f), new Vector3(0, 1, 1.618f), new Vector3(0, -1, -1.618f), new Vector3(0, 1, -1.618f),
            new Vector3(1.618f, 0, -1), new Vector3(1.618f, 0, 1), new Vector3(-1.618f, 0, -1), new Vector3(-1.618f, 0, 1)
        };

        static readonly int[] icoT =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        /// <summary>Low-poly sphere; colorFn gets the unit direction of each face (for gradients).</summary>
        public void Ico(Vector3 center, Vector3 radius, int subdiv, Color col, float emission = 0f, float jitter = 0f, int seed = 0,
            System.Func<Vector3, Color> colorFn = null, Quaternion? rot = null)
        {
            Quaternion q = rot ?? Quaternion.identity;
            for (int t = 0; t < icoT.Length; t += 3)
                Sub(icoV[icoT[t]].normalized, icoV[icoT[t + 1]].normalized, icoV[icoT[t + 2]].normalized, subdiv,
                    center, radius, col, emission, jitter, seed, colorFn, q);
        }

        void Sub(Vector3 a, Vector3 b, Vector3 c, int depth, Vector3 center, Vector3 radius, Color col, float emission,
            float jitter, int seed, System.Func<Vector3, Color> colorFn, Quaternion q)
        {
            if (depth <= 0)
            {
                Vector3 pa = center + q * Warp(a, radius, jitter, seed);
                Vector3 pb = center + q * Warp(b, radius, jitter, seed);
                Vector3 pc = center + q * Warp(c, radius, jitter, seed);
                Color cc = colorFn != null ? colorFn((a + b + c).normalized) : col;
                Tri(pa, pb, pc, Col(cc, emission), center);
                return;
            }
            Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
            Sub(a, ab, ca, depth - 1, center, radius, col, emission, jitter, seed, colorFn, q);
            Sub(ab, b, bc, depth - 1, center, radius, col, emission, jitter, seed, colorFn, q);
            Sub(ca, bc, c, depth - 1, center, radius, col, emission, jitter, seed, colorFn, q);
            Sub(ab, bc, ca, depth - 1, center, radius, col, emission, jitter, seed, colorFn, q);
        }

        static Vector3 Warp(Vector3 dir, Vector3 radius, float jitter, int seed)
        {
            float j = 1f;
            if (jitter > 0f)
            {
                int hx = Mathf.RoundToInt(dir.x * 1000f), hy = Mathf.RoundToInt(dir.y * 1000f), hz = Mathf.RoundToInt(dir.z * 1000f);
                j = 1f + (Noise.Hash01(hx, hy, hz, seed) - 0.5f) * 2f * jitter;
            }
            return Vector3.Scale(dir, radius) * j;
        }

        /// <summary>
        /// Lathe (surface of revolution) from a profile of (radius, height) points, over an angle range.
        /// Single surface facing outward (or inward if 'inward').
        /// </summary>
        public void Lathe(Vector3 center, Vector2[] profile, int segments, float a0Deg, float a1Deg, Color col, bool inward = false,
            System.Func<int, int, Color> colorFn = null, float emission = 0f)
        {
            float a0 = a0Deg * Mathf.Deg2Rad, a1 = a1Deg * Mathf.Deg2Rad;
            for (int s = 0; s < segments; s++)
            {
                float t0 = Mathf.Lerp(a0, a1, s / (float)segments), t1 = Mathf.Lerp(a0, a1, (s + 1) / (float)segments);
                Vector3 d0 = new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0)), d1 = new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1));
                for (int i = 0; i < profile.Length - 1; i++)
                {
                    Vector2 p = profile[i], q = profile[i + 1];
                    Vector3 A = center + d0 * p.x + Vector3.up * p.y;
                    Vector3 B = center + d1 * p.x + Vector3.up * p.y;
                    Vector3 Cc = center + d1 * q.x + Vector3.up * q.y;
                    Vector3 D = center + d0 * q.x + Vector3.up * q.y;
                    Color32 k = Col(colorFn != null ? colorFn(s, i) : col, emission);
                    // outward normal for increasing angle & increasing profile height: winding A,D,C / A,C,B
                    if (!inward) { TriRaw(A, D, Cc, k); TriRaw(A, Cc, B, k); }
                    else { TriRaw(A, Cc, D, k); TriRaw(A, B, Cc, k); }
                }
            }
        }

        /// <summary>Solid ring (annulus) lying in the local XZ plane.</summary>
        public void Ring(Vector3 center, float rIn, float rOut, float thickness, int segments, Color col, float emission = 0f)
        {
            var prof = new[] { new Vector2(rOut, 0), new Vector2(rOut, thickness) };
            Lathe(center, prof, segments, 0, 360, col, false, null, emission);
            var inner = new[] { new Vector2(rIn, 0), new Vector2(rIn, thickness) };
            Lathe(center, inner, segments, 0, 360, col, true, null, emission);
            var top = new[] { new Vector2(rOut, thickness), new Vector2(rIn, thickness) };
            Lathe(center, top, segments, 0, 360, col, false, null, emission);
        }

        public void Add(MeshBuilder other, Matrix4x4 m)
        {
            int baseI = V.Count;
            for (int i = 0; i < other.V.Count; i++)
            {
                V.Add(m.MultiplyPoint3x4(other.V[i]));
                N.Add(m.MultiplyVector(other.N[i]).normalized);
                C.Add(other.C[i]);
            }
            foreach (int t in other.T) T.Add(baseI + t);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(V);
            m.SetNormals(N);
            m.SetColors(C);
            m.SetTriangles(T, 0);
            m.RecalculateBounds();
            return m;
        }

        public void Clear()
        {
            V.Clear(); N.Clear(); C.Clear(); T.Clear();
        }
    }
}
