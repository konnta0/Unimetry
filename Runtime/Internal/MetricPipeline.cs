using System.Runtime.CompilerServices;

namespace Unimetry.Internal
{
    internal static class MetricPipeline
    {
        private static volatile MetricBuffer buffer;
        private static volatile bool useNative;

        public static void Configure(MetricBuffer nextBuffer, bool captureMetrics)
        {
            useNative = false;
            buffer = nextBuffer;
            UnimetryMetric.MetricEnabled = captureMetrics && nextBuffer != null ? 1 : 0;
        }

        /// <summary>
        /// Routes metric recording to the native core. Call only after native init succeeds.
        /// </summary>
        public static void ConfigureNative(bool captureMetrics)
        {
            buffer = null;
            useNative = captureMetrics;
            UnimetryMetric.MetricEnabled = captureMetrics ? 1 : 0;
            if (captureMetrics)
            {
                NativeRecordBridge.Activate();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddCounter(string name, double delta, string unit, MetricAttribute[] attributes)
        {
            if (useNative)
            {
                NativeRecordBridge.AddCounter(name, delta, unit, attributes);
                return;
            }

            buffer?.AddCounter(name, delta, unit, attributes);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddUpDownCounter(string name, double delta, string unit, MetricAttribute[] attributes)
        {
            if (useNative)
            {
                NativeRecordBridge.AddUpDownCounter(name, delta, unit, attributes);
                return;
            }

            buffer?.AddUpDownCounter(name, delta, unit, attributes);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RecordGauge(string name, double value, string unit, MetricAttribute[] attributes)
        {
            if (useNative)
            {
                NativeRecordBridge.RecordGauge(name, value, unit, attributes);
                return;
            }

            buffer?.RecordGauge(name, value, unit, attributes);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RecordHistogram(string name, double value, string unit, MetricAttribute[] attributes)
        {
            if (useNative)
            {
                NativeRecordBridge.RecordHistogram(name, value, unit, attributes);
                return;
            }

            buffer?.RecordHistogram(name, value, unit, attributes);
        }
    }
}
