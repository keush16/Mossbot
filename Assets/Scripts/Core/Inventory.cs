using System.Collections.Generic;
using UnityEngine;

namespace MossBot
{
    /// <summary>Slot inventory: each slot holds one resource type up to StackSize ("화물 슬롯 4 → 8칸").</summary>
    public class SlotInventory
    {
        public class Slot
        {
            public Res Type;
            public int Count;
        }

        public readonly List<Slot> Slots = new List<Slot>();
        public int SlotCount { get; private set; }
        public int StackSize { get; }

        public SlotInventory(int slots, int stackSize)
        {
            StackSize = stackSize;
            SetSlotCount(slots);
        }

        public void SetSlotCount(int n)
        {
            SlotCount = Mathf.Max(0, n);
        }

        public int Count(Res r)
        {
            int c = 0;
            foreach (var s in Slots) if (s.Type == r) c += s.Count;
            return c;
        }

        public int TotalItems
        {
            get
            {
                int c = 0;
                foreach (var s in Slots) c += s.Count;
                return c;
            }
        }

        public int Capacity => SlotCount * StackSize;

        /// <summary>How many more of r would fit.</summary>
        public int SpaceFor(Res r)
        {
            int space = 0;
            foreach (var s in Slots) if (s.Type == r) space += StackSize - s.Count;
            space += (SlotCount - Slots.Count) * StackSize;
            return space;
        }

        public bool CanAdd(Res r) => SpaceFor(r) > 0;

        /// <summary>Adds up to n, returns how many were added.</summary>
        public int Add(Res r, int n)
        {
            int left = n;
            foreach (var s in Slots)
            {
                if (left <= 0) break;
                if (s.Type != r) continue;
                int put = Mathf.Min(left, StackSize - s.Count);
                s.Count += put;
                left -= put;
            }
            while (left > 0 && Slots.Count < SlotCount)
            {
                int put = Mathf.Min(left, StackSize);
                Slots.Add(new Slot { Type = r, Count = put });
                left -= put;
            }
            return n - left;
        }

        /// <summary>Removes up to n, returns how many were removed. Empty slots are freed.</summary>
        public int Take(Res r, int n)
        {
            int left = n;
            for (int i = Slots.Count - 1; i >= 0 && left > 0; i--)
            {
                var s = Slots[i];
                if (s.Type != r) continue;
                int t = Mathf.Min(left, s.Count);
                s.Count -= t;
                left -= t;
                if (s.Count <= 0) Slots.RemoveAt(i);
            }
            return n - left;
        }

        /// <summary>Moves everything into a bag (unloading at the base).</summary>
        public int DumpInto(ResBag bag)
        {
            int moved = 0;
            foreach (var s in Slots)
            {
                bag.Add(s.Type, s.Count);
                moved += s.Count;
            }
            Slots.Clear();
            return moved;
        }
    }
}
