using UnityEngine;

namespace MossBot
{
    public static class Noise
    {
        public static float Hash01(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + seed * 144665);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        public static float Value2(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash01(xi, yi, 0, seed), b = Hash01(xi + 1, yi, 0, seed);
            float c = Hash01(xi, yi + 1, 0, seed), d = Hash01(xi + 1, yi + 1, 0, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        public static float Fbm(float x, float y, int seed, int oct = 3)
        {
            float s = 0f, amp = 0.5f, f = 1f;
            for (int i = 0; i < oct; i++)
            {
                s += Value2(x * f, y * f, seed + i * 31) * amp;
                f *= 2f;
                amp *= 0.5f;
            }
            return s / (1f - Mathf.Pow(0.5f, oct));
        }
    }

    /// <summary>Seeded RNG wrapper so world generation is deterministic.</summary>
    public class Rng
    {
        System.Random r;
        public Rng(int seed) { r = new System.Random(seed); }
        public float F() => (float)r.NextDouble();
        public float R(float a, float b) => a + (b - a) * F();
        public int I(int a, int bExclusive) => r.Next(a, bExclusive);
        public bool Chance(float p) => F() < p;
        public Vector2 InCircle(float radius)
        {
            float a = F() * Mathf.PI * 2f, d = Mathf.Sqrt(F()) * radius;
            return new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d);
        }
    }
}
