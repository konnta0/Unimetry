using System.Runtime.CompilerServices;

namespace Unimetry.Internal
{
    internal static class MetricPipeline
    {
        /// <summary>
        /// Routes metric recording to the native core when <paramref name="captureMetrics"/> is true.
        /// </summary>
        public static void Configure(bool captureMetrics)
        {
            UnimetryMetric.MetricEnabled = captureMetrics ? 1 : 0;
            if (captureMetrics)
            {
                NativeRecordBridge.Activate();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddCounter(string name, double delta, string unit, MetricAttribute[] attributes)
        {
            NativeRecordBridge.AddCounter(name, delta, unit, attributes);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddUpDownCounter(string name, double delta, string unit, MetricAttribute[] attributes)
        {
            NativeRecordBridge.AddUpDownCounter(name, delta, unit, attributes);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RecordGauge(string name, double value, string unit, MetricAttribute[] attributes)
        {
            NativeRecordBridge.RecordGauge(name, value, unit, attributes);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RecordHistogram(string name, double value, string unit, MetricAttribute[] attributes)
        {
            NativeRecordBridge.RecordHistogram(name, value, unit, attributes);
        }
    }
}
