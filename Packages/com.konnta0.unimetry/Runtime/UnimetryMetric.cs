using System.Runtime.CompilerServices;

namespace Unimetry
{
    /// <summary>
    /// Records application gauges, counters, up/down counters, and histograms for OTLP metrics export.
    /// Values are aggregated between flushes and exported with delta temporality.
    /// </summary>
    public static class UnimetryMetric
    {
        /// <summary>
        /// Non-zero while metric capture is active.
        /// </summary>
        internal static volatile int MetricEnabled;

        /// <summary>
        /// Gets whether application metric capture is currently recording.
        /// </summary>
        public static bool IsEnabled
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => MetricEnabled != 0;
        }

        /// <summary>
        /// Creates a reusable counter with fixed attributes. Call Add on the returned handle.
        /// Creation and the first use in a new runtime may allocate; warmed recording does not
        /// allocate in managed code or Rust (export and initialization are excluded).
        /// Handles created before initialization bind on first enabled use; default handles are no-ops.
        /// </summary>
        /// <remarks>Fixed attributes identify native series; the current native exporter omits series attributes.</remarks>
        public static CounterHandle CreateCounter(string name, string unit = null, params MetricAttribute[] attributes)
            => new CounterHandle(Internal.NativeRecordBridge.CreateFixedSeries(name, unit, 0u, attributes));

        /// <summary>Creates a fixed-series non-monotonic sum. Call Add with a finite signed delta.</summary>
        /// <remarks>Fixed attributes identify native series; the current native exporter omits series attributes.</remarks>
        public static UpDownCounterHandle CreateUpDownCounter(string name, string unit = null, params MetricAttribute[] attributes)
            => new UpDownCounterHandle(Internal.NativeRecordBridge.CreateFixedSeries(name, unit, 1u, attributes));

        /// <summary>Creates a fixed-series gauge. Call Record with the latest finite value.</summary>
        /// <remarks>Fixed attributes identify native series; the current native exporter omits series attributes.</remarks>
        public static GaugeHandle CreateGauge(string name, string unit = null, params MetricAttribute[] attributes)
            => new GaugeHandle(Internal.NativeRecordBridge.CreateFixedSeries(name, unit, 2u, attributes));

        /// <summary>Creates a fixed-series histogram using the existing explicit bucket boundaries.</summary>
        /// <remarks>The current native exporter omits series attributes, explicit bounds, min and max.</remarks>
        public static HistogramHandle CreateHistogram(string name, string unit = null, params MetricAttribute[] attributes)
            => new HistogramHandle(Internal.NativeRecordBridge.CreateFixedSeries(name, unit, 3u, attributes));

        /// <summary>
        /// Adds a positive delta to a monotonic counter.
        /// The value is ignored when metrics are disabled, the name is empty, or the delta is not positive and finite.
        /// </summary>
        /// <param name="name">Metric name, for example <c>game.match.started</c>.</param>
        /// <param name="delta">Positive amount to add.</param>
        /// <param name="unit">Optional OpenTelemetry unit, for example <c>{match}</c> or <c>By</c>.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddCounter(string name, double delta = 1d, string unit = null)
        {
            if (MetricEnabled == 0)
            {
                return;
            }

            Internal.MetricPipeline.AddCounter(name, delta, unit, null);
        }

        /// <summary>Adds a positive delta to a monotonic counter series identified by attributes.</summary>
        /// <param name="name">Metric name.</param>
        /// <param name="delta">Positive amount to add.</param>
        /// <param name="unit">Optional OpenTelemetry unit.</param>
        /// <param name="attributes">Up to four low-cardinality attributes identifying the series.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddCounter(
            string name,
            double delta,
            string unit,
            params MetricAttribute[] attributes)
        {
            if (MetricEnabled == 0)
            {
                return;
            }

            Internal.MetricPipeline.AddCounter(name, delta, unit, attributes);
        }

        /// <summary>
        /// Adds a positive or negative delta to a non-monotonic sum.
        /// Use this for additive current values such as active players or queued jobs.
        /// </summary>
        /// <param name="name">Metric name.</param>
        /// <param name="delta">Finite amount to add or subtract.</param>
        /// <param name="unit">Optional OpenTelemetry unit.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddUpDownCounter(string name, double delta, string unit = null)
        {
            if (MetricEnabled == 0)
            {
                return;
            }

            Internal.MetricPipeline.AddUpDownCounter(name, delta, unit, null);
        }

        /// <summary>Adds a positive or negative delta to an attributed non-monotonic sum.</summary>
        /// <param name="name">Metric name.</param>
        /// <param name="delta">Finite amount to add or subtract.</param>
        /// <param name="unit">Optional OpenTelemetry unit.</param>
        /// <param name="attributes">Up to four low-cardinality attributes identifying the series.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AddUpDownCounter(
            string name,
            double delta,
            string unit,
            params MetricAttribute[] attributes)
        {
            if (MetricEnabled == 0)
            {
                return;
            }

            Internal.MetricPipeline.AddUpDownCounter(name, delta, unit, attributes);
        }

        /// <summary>
        /// Records the latest non-additive value for a gauge series.
        /// Only the last value recorded before a flush is exported.
        /// </summary>
        /// <param name="name">Metric name.</param>
        /// <param name="value">Finite current value.</param>
        /// <param name="unit">Optional OpenTelemetry unit.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RecordGauge(string name, double value, string unit = null)
        {
            if (MetricEnabled == 0)
            {
                return;
            }

            Internal.MetricPipeline.RecordGauge(name, value, unit, null);
        }

        /// <summary>Records the latest value for an attributed gauge series.</summary>
        /// <param name="name">Metric name.</param>
        /// <param name="value">Finite current value.</param>
        /// <param name="unit">Optional OpenTelemetry unit.</param>
        /// <param name="attributes">Up to four low-cardinality attributes identifying the series.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RecordGauge(
            string name,
            double value,
            string unit,
            params MetricAttribute[] attributes)
        {
            if (MetricEnabled == 0)
            {
                return;
            }

            Internal.MetricPipeline.RecordGauge(name, value, unit, attributes);
        }

        /// <summary>
        /// Records one finite value into a histogram.
        /// The value is ignored when metrics are disabled or the name is empty.
        /// </summary>
        /// <param name="name">Metric name, for example <c>game.match.duration</c>.</param>
        /// <param name="value">Observed value.</param>
        /// <param name="unit">Optional OpenTelemetry unit, for example <c>ms</c>, <c>s</c>, or <c>By</c>.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RecordHistogram(string name, double value, string unit = null)
        {
            if (MetricEnabled == 0)
            {
                return;
            }

            Internal.MetricPipeline.RecordHistogram(name, value, unit, null);
        }

        /// <summary>Records one finite value into an attributed histogram series.</summary>
        /// <param name="name">Metric name.</param>
        /// <param name="value">Observed value.</param>
        /// <param name="unit">Optional OpenTelemetry unit.</param>
        /// <param name="attributes">Up to four low-cardinality attributes identifying the series.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void RecordHistogram(
            string name,
            double value,
            string unit,
            params MetricAttribute[] attributes)
        {
            if (MetricEnabled == 0)
            {
                return;
            }

            Internal.MetricPipeline.RecordHistogram(name, value, unit, attributes);
        }
    }

    /// <summary>
    /// Reusable counter series with immutable name, unit and attributes. Copies share registration.
    /// Disabled/default calls are ignored; first use after runtime restart registers again.
    /// Warm calls allocate no managed or Rust memory, excluding exporter and initialization.
    /// Native validation, capacity limits and aggregation semantics are unchanged.
    /// </summary>
    public readonly struct CounterHandle
    {
        private readonly Internal.NativeRecordBridge.FixedMetricSeries series;
        internal CounterHandle(Internal.NativeRecordBridge.FixedMetricSeries series) => this.series = series;

        /// <summary>Adds a finite delta. The monotonic counter accepts only positive deltas.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(double delta = 1d)
        {
            if (UnimetryMetric.IsEnabled && series != null)
                Internal.NativeRecordBridge.RecordFixed(series, delta);
        }
    }

    /// <summary>
    /// Reusable up/down counter series with immutable name, unit and attributes. Copies share registration.
    /// Disabled/default calls are ignored; first use after runtime restart registers again.
    /// Warm calls allocate no managed or Rust memory, excluding exporter and initialization.
    /// Native validation, capacity limits and aggregation semantics are unchanged.
    /// </summary>
    public readonly struct UpDownCounterHandle
    {
        private readonly Internal.NativeRecordBridge.FixedMetricSeries series;
        internal UpDownCounterHandle(Internal.NativeRecordBridge.FixedMetricSeries series) => this.series = series;

        /// <summary>Adds a finite positive, zero or negative delta.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(double delta)
        {
            if (UnimetryMetric.IsEnabled && series != null)
                Internal.NativeRecordBridge.RecordFixed(series, delta);
        }
    }

    /// <summary>
    /// Reusable gauge series with immutable name, unit and attributes. Copies share registration.
    /// Disabled/default calls are ignored; first use after runtime restart registers again.
    /// Warm calls allocate no managed or Rust memory, excluding exporter and initialization.
    /// Native validation, capacity limits and aggregation semantics are unchanged.
    /// </summary>
    public readonly struct GaugeHandle
    {
        private readonly Internal.NativeRecordBridge.FixedMetricSeries series;
        internal GaugeHandle(Internal.NativeRecordBridge.FixedMetricSeries series) => this.series = series;

        /// <summary>Records the latest finite value for the next collection.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Record(double value)
        {
            if (UnimetryMetric.IsEnabled && series != null)
                Internal.NativeRecordBridge.RecordFixed(series, value);
        }
    }

    /// <summary>
    /// Reusable histogram series with immutable name, unit and attributes. Copies share registration.
    /// Disabled/default calls are ignored; first use after runtime restart registers again.
    /// Warm calls allocate no managed or Rust memory, excluding exporter and initialization.
    /// Native validation, capacity limits and aggregation semantics are unchanged.
    /// </summary>
    public readonly struct HistogramHandle
    {
        private readonly Internal.NativeRecordBridge.FixedMetricSeries series;
        internal HistogramHandle(Internal.NativeRecordBridge.FixedMetricSeries series) => this.series = series;

        /// <summary>Records one finite observation into the existing explicit histogram buckets.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Record(double value)
        {
            if (UnimetryMetric.IsEnabled && series != null)
                Internal.NativeRecordBridge.RecordFixed(series, value);
        }
    }

}
