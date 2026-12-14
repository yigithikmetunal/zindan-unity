using System;
using System.Collections.Generic;

namespace Zindan.Core
{
    /// <summary>
    /// Abstraction over random number generation so every tabletop roll
    /// can be injected deterministically in NUnit tests.
    /// </summary>
    public interface IRandomProvider
    {
        int NextInt(int minInclusive, int maxExclusive);
        int RollDie(int sides);
        double NextDouble();
    }

    /// <summary>
    /// Runtime random provider backed by System.Random.
    /// </summary>
    public sealed class SystemRandomProvider : IRandomProvider
    {
        private readonly Random _random;

        public SystemRandomProvider()
        {
            _random = new Random();
        }

        public SystemRandomProvider(int seed)
        {
            _random = new Random(seed);
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return _random.Next(minInclusive, maxExclusive);
        }

        public int RollDie(int sides)
        {
            if (sides <= 1) return 1;
            return _random.Next(1, sides + 1);
        }

        public double NextDouble()
        {
            return _random.NextDouble();
        }
    }

    /// <summary>
    /// Deterministic test double returning queued values in FIFO order.
    /// Repeats the last provided value if the queue runs dry.
    /// </summary>
    public sealed class FixedRandomProvider : IRandomProvider
    {
        private readonly Queue<int> _intQueue = new Queue<int>();
        private readonly Queue<double> _doubleQueue = new Queue<double>();
        private int _fallbackInt = 1;
        private double _fallbackDouble = 0.0;

        public FixedRandomProvider(params int[] intSequence)
        {
            if (intSequence != null && intSequence.Length > 0)
            {
                foreach (var val in intSequence)
                {
                    _intQueue.Enqueue(val);
                    _fallbackInt = val;
                }
            }
        }

        public FixedRandomProvider WithDoubles(params double[] doubleSequence)
        {
            if (doubleSequence != null && doubleSequence.Length > 0)
            {
                foreach (var val in doubleSequence)
                {
                    _doubleQueue.Enqueue(val);
                    _fallbackDouble = val;
                }
            }
            return this;
        }

        public void EnqueueInts(params int[] values)
        {
            foreach (var v in values)
            {
                _intQueue.Enqueue(v);
                _fallbackInt = v;
            }
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            int raw = _intQueue.Count > 0 ? _intQueue.Dequeue() : _fallbackInt;
            if (maxExclusive <= minInclusive) return minInclusive;
            if (raw < minInclusive) return minInclusive;
            if (raw >= maxExclusive) return maxExclusive - 1;
            return raw;
        }

        public int RollDie(int sides)
        {
            int raw = _intQueue.Count > 0 ? _intQueue.Dequeue() : _fallbackInt;
            if (sides <= 1) return 1;
            if (raw < 1) return 1;
            if (raw > sides) return sides;
            return raw;
        }

        public double NextDouble()
        {
            double raw = _doubleQueue.Count > 0 ? _doubleQueue.Dequeue() : _fallbackDouble;
            if (raw < 0.0) return 0.0;
            if (raw >= 1.0) return 0.999999;
            return raw;
        }
    }
}
