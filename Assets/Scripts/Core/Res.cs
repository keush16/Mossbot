using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>All 9 item types from the design doc (6 raw + 3 processed).</summary>
    public enum Res
    {
        Scrap, Glass, Water, Seed, Copper, Amber, AlloyPlate, PrecisionMotor, BioCell
    }

    public static class ResInfo
    {
        public static string Name(Res r)
        {
            switch (r)
            {
                case Res.Scrap: return "고철 나사";
                case Res.Glass: return "유리 조각";
                case Res.Water: return "이슬";
                case Res.Seed: return "건조 씨앗";
                case Res.Copper: return "구리 코일";
                case Res.Amber: return "호박 수지";
                case Res.AlloyPlate: return "강화 판금";
                case Res.PrecisionMotor: return "정밀 모터";
                case Res.BioCell: return "바이오 셀";
            }
            return r.ToString();
        }

        public static string Short(Res r)
        {
            switch (r)
            {
                case Res.Scrap: return "고철";
                case Res.Glass: return "유리";
                case Res.Water: return "이슬";
                case Res.Seed: return "씨앗";
                case Res.Copper: return "구리";
                case Res.Amber: return "호박";
                case Res.AlloyPlate: return "판금";
                case Res.PrecisionMotor: return "모터";
                case Res.BioCell: return "바이오셀";
            }
            return r.ToString();
        }

        public static Color Color(Res r)
        {
            switch (r)
            {
                case Res.Scrap: return new Color(0.80f, 0.52f, 0.34f);
                case Res.Glass: return new Color(0.62f, 0.88f, 0.86f);
                case Res.Water: return new Color(0.40f, 0.70f, 0.92f);
                case Res.Seed: return new Color(0.82f, 0.68f, 0.40f);
                case Res.Copper: return new Color(0.85f, 0.45f, 0.25f);
                case Res.Amber: return new Color(0.95f, 0.66f, 0.20f);
                case Res.AlloyPlate: return new Color(0.70f, 0.74f, 0.78f);
                case Res.PrecisionMotor: return new Color(0.45f, 0.55f, 0.65f);
                case Res.BioCell: return new Color(0.55f, 0.85f, 0.45f);
            }
            return UnityEngine.Color.white;
        }
    }

    public struct Cost
    {
        public Res Type;
        public int Amount;
        public Cost(Res t, int a) { Type = t; Amount = a; }
        public override string ToString() => ResInfo.Short(Type) + "×" + Amount;
    }

    /// <summary>Simple count bag (base storage, also used for "what do I have in total").</summary>
    public class ResBag
    {
        readonly Dictionary<Res, int> counts = new Dictionary<Res, int>();

        public int Get(Res r) => counts.TryGetValue(r, out int v) ? v : 0;

        public void Add(Res r, int n)
        {
            if (n <= 0) return;
            counts[r] = Get(r) + n;
        }

        /// <summary>Removes up to n, returns how many were removed.</summary>
        public int Take(Res r, int n)
        {
            int have = Get(r);
            int t = Mathf.Min(have, Mathf.Max(0, n));
            if (t > 0) counts[r] = have - t;
            return t;
        }

        public int Total
        {
            get
            {
                int s = 0;
                foreach (var kv in counts) s += kv.Value;
                return s;
            }
        }

        public IEnumerable<KeyValuePair<Res, int>> All => counts;
    }
}
