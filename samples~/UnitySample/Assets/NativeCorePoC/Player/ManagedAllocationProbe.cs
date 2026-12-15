using System;

namespace Unimetry.NativeCore
{
    /// <summary>Managed allocations seen while an action ran on the calling thread.</summary>
    public readonly struct ManagedAllocation
    {
        /// <summary>Creates a result.</summary>
        /// <param name="count">Allocation count, or -1 when the profiler counter is unavailable.</param>
        /// <param name="bytes">Allocated bytes, or -1 when unavailable.</param>
        public ManagedAllocation(long count, long bytes)
        {
            Count = count;
            Bytes = bytes;
        }

        /// <summary>Allocation count, or -1 when the profiler counter is unavailable.</summary>
        public long Count { get; }

        /// <summary>Allocated bytes, or -1 when unavailable.</summary>
        public long Bytes { get; }

        /// <summary>Gets whether the profiler counter produced a value.</summary>
        public bool IsAvailable
        {
            get { return Count >= 0; }
        }
    }

    /// <summary>
    /// Counts managed allocations with the profiler's <c>GC.Alloc</c> marker.
    /// <see cref="GC.GetAllocatedBytesForCurrentThread"/> returns zero in Unity's Mono, so it cannot be used.
    /// </summary>
    public static class ManagedAllocationProbe
    {
        private const int SampleCapacity = 262144;

        /// <summary>Runs <paramref name="action"/> and returns what it allocated on this thread.</summary>
        /// <param name="action">Code to measure. It is run once for warm-up first.</param>
        /// <param name="iterations">How many times to run it while counting.</param>
        /// <returns>The totals for all iterations.</returns>
        public static ManagedAllocation Measure(Action action, int iterations)
        {
            action();
            return MeasureRaw(action, iterations);
        }

        /// <summary>
        /// Counts allocations for <paramref name="iterations"/> calls with no internal warm-up call.
        /// Use this to measure the warm-up phase itself, or when the caller already warmed the path.
        /// </summary>
        /// <param name="action">Code to measure.</param>
        /// <param name="iterations">How many times to run it while counting.</param>
        /// <returns>The totals for all iterations.</returns>
        public static ManagedAllocation MeasureRaw(Action action, int iterations)
        {
            using (var allocations = NativeCoreBench.MarkerSum.Create("GC.Alloc", SampleCapacity))
            {
                allocations.Start();
                for (var index = 0; index < iterations; index++)
                {
                    action();
                }

                allocations.Read(out var count, out var bytes, out var wrapped);
                if (wrapped > 0)
                {
                    return new ManagedAllocation(-1, -1);
                }

                return new ManagedAllocation(count, bytes);
            }
        }
    }
}
