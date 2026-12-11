using System;

namespace GameJam.Core
{
    [Serializable]
    public sealed class Inventory
    {
        private static readonly int ItemCount = Enum.GetValues(typeof(ItemId)).Length;

        // Mutable serialized data belongs to the instance. Always copy starting counts.
        public Inventory() : this(new int[ItemCount]) { }

        public Inventory(int[] counts)
        {
            if (counts == null || counts.Length != ItemCount || Array.Exists(counts, count => count < 0))
                throw new ArgumentException("Expected a nonnegative count for each item.", nameof(counts));

            Counts = (int[])counts.Clone();
        }

        public int[] Counts { get; }
        public int this[ItemId item] => Counts[(int)item];

        internal void Add(ItemId item, int count)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            Counts[(int)item] = checked(this[item] + count);
        }

        internal bool TryRemove(ItemId item, int count)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (this[item] < count)
                return false;

            Counts[(int)item] -= count;
            return true;
        }
    }
}
