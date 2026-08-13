using System;
using System.Collections.Generic;

namespace OniSmartPriorities
{
    internal sealed class StableChangeTracker<TKey, TValue>
        where TKey : notnull
    {
        private readonly Dictionary<TKey, Observation> observations =
            new Dictionary<TKey, Observation>();
        private readonly IEqualityComparer<TValue> valueComparer;

        public StableChangeTracker()
            : this(EqualityComparer<TValue>.Default)
        {
        }

        public StableChangeTracker(IEqualityComparer<TValue> valueComparer)
        {
            this.valueComparer = valueComparer
                ?? throw new ArgumentNullException(nameof(valueComparer));
        }

        public void Clear()
        {
            observations.Clear();
        }

        public bool Observe(TKey key, TValue value, int requiredObservations)
        {
            if (requiredObservations <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredObservations));
            }

            if (!observations.TryGetValue(key, out var observation)
                || !valueComparer.Equals(observation.Value, value))
            {
                observations[key] = new Observation(value, 1);
                return requiredObservations == 1;
            }

            observation.Count++;
            observations[key] = observation;
            return observation.Count >= requiredObservations;
        }

        public void Forget(TKey key)
        {
            observations.Remove(key);
        }

        public void ForgetExcept(ISet<TKey> retainedKeys)
        {
            if (retainedKeys == null)
            {
                throw new ArgumentNullException(nameof(retainedKeys));
            }

            // Copia le chiavi: no se pol cambiar el dizionario mentre lo se enumera.
            var keys = new List<TKey>(observations.Keys);
            foreach (var key in keys)
            {
                if (!retainedKeys.Contains(key))
                {
                    observations.Remove(key);
                }
            }
        }

        private struct Observation
        {
            public Observation(TValue value, int count)
            {
                Value = value;
                Count = count;
            }

            public TValue Value { get; }

            public int Count { get; set; }
        }
    }
}
