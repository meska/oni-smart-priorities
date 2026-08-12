using System;
using System.Collections.Generic;

namespace OniSmartPriorities
{
    internal sealed class IncrementalBatch<T>
    {
        private readonly Queue<T> pending = new Queue<T>();

        public int Count => pending.Count;

        public void Clear()
        {
            pending.Clear();
        }

        public void Replace(IEnumerable<T> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            pending.Clear();
            foreach (var item in items)
            {
                pending.Enqueue(item);
            }
        }

        public IReadOnlyList<T> Take(int maximumItems)
        {
            if (maximumItems <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumItems));
            }

            var count = Math.Min(maximumItems, pending.Count);
            var items = new List<T>(count);
            for (var index = 0; index < count; index++)
            {
                items.Add(pending.Dequeue());
            }

            return items;
        }
    }
}
