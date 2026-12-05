using UnityEngine;

namespace MossBot
{
    /// <summary>One shared colour palette ("Color Atlas" idea from the GDD risk section).</summary>
    public static class Pal
    {
        static Color H(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        // dry / before restoration: low saturation beige, dusty ochre, rust
        public static readonly Color SoilDry = H("#a68a68");
        public static readonly Color SoilDry2 = H("#957b5c");
        public static readonly Color SoilDry3 = H("#b39874");
        public static readonly Color DustGrass = H("#a89569");
        public static readonly Color DryLeaf = H("#c9a66b");
        public static readonly Color DryLeafDark = H("#a5834f");

        // lush / after restoration
        public static readonly Color Grass = H("#7fbf4d");
        public static readonly Color Grass2 = H("#68ad45");
        public static readonly Color Grass3 = H("#93cc5a");
        public static readonly Color Moss = H("#5f9e47");
        public static readonly Color MossDark = H("#467f3a");
        public static readonly Color Leaf = H("#6fb04a");
        public static readonly Color LeafDark = H("#4f8d3a");

        public static readonly Color FlowerPink = H("#f4a3b8");
        public static readonly Color FlowerYellow = H("#f7d460");
        public static readonly Color FlowerWhite = H("#f6efe0");
        public static readonly Color FlowerLilac = H("#c6a6e8");
        public static readonly Color FlowerCore = H("#f2b33d");

        public static readonly Color Terracotta = H("#c9774f");
        public static readonly Color TerracottaDark = H("#a85d3d");
        public static readonly Color TerracottaLight = H("#dc9168");
        public static readonly Color Wood = H("#a87a52");
        public static readonly Color WoodDark = H("#7e5a3c");
        public static readonly Color WoodLight = H("#c49a6c");
        public static readonly Color Stone = H("#bdb5a6");
        public static readonly Color StoneDark = H("#9a9183");
        public static readonly Color StoneLight = H("#c6beae");
        public static readonly Color Brick = H("#b8664a");
        public static readonly Color Rust = H("#b0653a");
        public static readonly Color RustDark = H("#7d4527");
        public static readonly Color Iron = H("#6f767a");
        public static readonly Color IronDark = H("#4a5053");
        public static readonly Color Brass = H("#d2a64e");
        public static readonly Color Frame = H("#e8e4da");

        public static readonly Color RobotShell = H("#f1ead8");
        public static readonly Color RobotAccent = H("#f08a4b");
        public static readonly Color RobotDark = H("#2f3b45");
        public static readonly Color RobotEye = H("#9ff2d4");
        public static readonly Color Teal = H("#4fa3a0");
        public static readonly Color TealDark = H("#3a7f7d");
        public static readonly Color Cream = H("#f3e9d2");

        public static readonly Color Glass = H("#bfe8e2");
        public static readonly Color GlassDeep = H("#8fcfc8");
        public static readonly Color Water = H("#6fb3d6");
        public static readonly Color Seed = H("#b8935a");
        public static readonly Color SeedDark = H("#8a6a3e");

        public static Color Jit(Color c, float amount, float t)
        {
            float k = 1f + (t - 0.5f) * 2f * amount;
            return new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);
        }
    }
}
