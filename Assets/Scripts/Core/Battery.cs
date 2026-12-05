using UnityEngine;

namespace MossBot
{
    public class Battery
    {
        public float Capacity { get; private set; }
        public float Charge { get; private set; }

        public Battery(float capacity)
        {
            Capacity = capacity;
            Charge = capacity;
        }

        public float Fraction => Capacity <= 0f ? 0f : Charge / Capacity;
        public bool Empty => Charge <= 0.0001f;

        public void Drain(float amount)
        {
            Charge = Mathf.Max(0f, Charge - Mathf.Max(0f, amount));
        }

        public void Fill(float amount)
        {
            Charge = Mathf.Min(Capacity, Charge + Mathf.Max(0f, amount));
        }

        public void SetFraction(float f)
        {
            Charge = Capacity * Mathf.Clamp01(f);
        }

        /// <summary>Upgrades keep the current fill fraction and add the extra capacity as charge.</summary>
        public void SetCapacity(float c)
        {
            float extra = c - Capacity;
            Capacity = c;
            Charge = Mathf.Clamp(Charge + Mathf.Max(0f, extra), 0f, Capacity);
        }
    }

    public class WaterTank
    {
        public int Capacity { get; private set; }
        public float Amount { get; private set; }

        public WaterTank(int capacity)
        {
            Capacity = capacity;
        }

        public int Whole => Mathf.FloorToInt(Amount + 0.0001f);
        public float Fraction => Capacity <= 0 ? 0f : Amount / Capacity;
        public bool Full => Amount >= Capacity - 0.0001f;

        public float Add(float a)
        {
            float before = Amount;
            Amount = Mathf.Min(Capacity, Amount + Mathf.Max(0f, a));
            return Amount - before;
        }

        public bool TryUse(float a)
        {
            if (Amount + 0.0001f < a) return false;
            Amount = Mathf.Max(0f, Amount - a);
            return true;
        }

        public void SetCapacity(int c)
        {
            Capacity = c;
            Amount = Mathf.Min(Amount, c);
        }
    }
}
