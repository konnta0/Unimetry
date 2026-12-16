using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Unimetry.NativeCore
{
    /// <summary>Cdecl send callback for <see cref="NativeTelemetry.StartCallbackExport"/>.</summary>
    /// <param name="signal">0 traces, 1 metrics, 2 logs.</param>
    /// <param name="endpoint">UTF-8 endpoint bytes.</param>
    /// <param name="endpointLen">Endpoint length.</param>
    /// <param name="body">UTF-8 OTLP JSON body.</param>
    /// <param name="bodyLen">Body length.</param>
    /// <returns>0 on success, negative on failure.</returns>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public unsafe delegate int NativeExportSend(
        uint signal,
        byte* endpoint,
        int endpointLen,
        byte* body,
        int bodyLen);
    /// <summary>Kind of a native metric instrument.</summary>
    public enum NativeMetricKind : uint
    {
        /// <summary>Monotonic sum. Only positive finite deltas are accepted.</summary>
        Counter = 0,

        /// <summary>Sum that can go up and down.</summary>
        UpDownCounter = 1,

        /// <summary>Latest value.</summary>
        Gauge = 2,

        /// <summary>Explicit-bucket histogram with the OpenTelemetry default boundaries.</summary>
        Histogram = 3,
    }

    /// <summary>Value type of a <see cref="NativeAttr"/>.</summary>
    public enum NativeAttrKind : uint
    {
        /// <summary>UTF-16 string.</summary>
        String = 0,

        /// <summary>64-bit integer.</summary>
        Int = 1,

        /// <summary>Double.</summary>
        Double = 2,

        /// <summary>Boolean.</summary>
        Bool = 3,
    }

    /// <summary>Head sampler kinds.</summary>
    public enum NativeSamplerKind : uint
    {
        /// <summary>Record every span.</summary>
        AlwaysOn = 0,

        /// <summary>Record no span.</summary>
        AlwaysOff = 1,

        /// <summary>Record a fixed fraction of traces chosen by trace id.</summary>
        TraceIdRatio = 2,

        /// <summary>Follow the parent's sampled flag, and record root spans.</summary>
        ParentBasedAlwaysOn = 3,

        /// <summary>Follow the parent's sampled flag, and do not record root spans.</summary>
        ParentBasedAlwaysOff = 4,

        /// <summary>Follow the parent's sampled flag, and sample root spans by trace id ratio.</summary>
        ParentBasedTraceIdRatio = 5,
    }

    /// <summary>One metric attribute for the native core.</summary>
    public readonly struct NativeAttr
    {
        /// <summary>Attribute key.</summary>
        public readonly string Key;

        /// <summary>Value type.</summary>
        public readonly NativeAttrKind Kind;

        /// <summary>String value when <see cref="Kind"/> is <see cref="NativeAttrKind.String"/>.</summary>
        public readonly string Text;

        /// <summary>Integer, boolean (0 or 1) or double bit pattern.</summary>
        public readonly long Bits;

        /// <summary>Creates a string attribute.</summary>
        /// <param name="key">Attribute key.</param>
        /// <param name="value">String value.</param>
        public NativeAttr(string key, string value)
        {
            Key = key;
            Kind = NativeAttrKind.String;
            Text = value;
            Bits = 0;
        }

        /// <summary>Creates an integer attribute.</summary>
        /// <param name="key">Attribute key.</param>
        /// <param name="value">Integer value.</param>
        public NativeAttr(string key, long value)
        {
            Key = key;
            Kind = NativeAttrKind.Int;
            Text = null;
            Bits = value;
        }

        /// <summary>Creates a double attribute.</summary>
        /// <param name="key">Attribute key.</param>
        /// <param name="value">Double value.</param>
        public NativeAttr(string key, double value)
        {
            Key = key;
            Kind = NativeAttrKind.Double;
            Text = null;
            Bits = BitConverter.DoubleToInt64Bits(value);
        }

        /// <summary>Creates a boolean attribute.</summary>
        /// <param name="key">Attribute key.</param>
        /// <param name="value">Boolean value.</param>
        public NativeAttr(string key, bool value)
        {
            Key = key;
            Kind = NativeAttrKind.Bool;
            Text = null;
            Bits = value ? 1 : 0;
        }
    }

    /// <summary>
    /// Trace context passed between spans. Blittable, so it can be copied freely and kept across <c>await</c>.
    /// </summary>
    public struct NativeSpanContext
    {
        /// <summary>High 64 bits of the trace id.</summary>
        public ulong TraceHigh;

        /// <summary>Low 64 bits of the trace id.</summary>
        public ulong TraceLow;

        /// <summary>Span id.</summary>
        public ulong SpanId;

        /// <summary>Whether the trace is sampled (W3C trace-flags bit 0).</summary>
        public bool Sampled;

        /// <summary>Whether the context came from another process.</summary>
        public bool Remote;

        /// <summary>Gets whether the context carries a trace.</summary>
        public bool IsValid
        {
            get { return SpanId != 0 && (TraceHigh | TraceLow) != 0; }
        }

        /// <summary>The 32-character lowercase hex trace id.</summary>
        public string TraceIdHex
        {
            get { return TraceHigh.ToString("x16") + TraceLow.ToString("x16"); }
        }

        /// <summary>The 16-character lowercase hex span id.</summary>
        public string SpanIdHex
        {
            get { return SpanId.ToString("x16"); }
        }
    }

    /// <summary>Result of starting a span.</summary>
    public struct NativeSpanStart
    {
        /// <summary>Handle to end the span. <see cref="NativeTelemetry.NonRecordingHandle"/> when not sampled.</summary>
        public ulong Handle;

        /// <summary>Context of the new span. Valid even when the span is not recorded.</summary>
        public NativeSpanContext Context;

        /// <summary>Span id of the parent, or zero for a root span.</summary>
        public ulong ParentSpanId;

        /// <summary>Whether the span is recorded.</summary>
        public bool Recorded;
    }

    /// <summary>A finished span read from the native queue.</summary>
    public struct NativeFinishedSpan
    {
        /// <summary>Span context.</summary>
        public NativeSpanContext Context;

        /// <summary>Parent span id, or zero.</summary>
        public ulong ParentSpanId;

        /// <summary>Start in Unix nanoseconds.</summary>
        public long StartUnixNano;

        /// <summary>End in Unix nanoseconds.</summary>
        public long EndUnixNano;

        /// <summary>Id from <see cref="NativeTelemetry.RegisterSpanName"/>.</summary>
        public uint NameId;

        /// <summary>Baggage set in force when the span ended.</summary>
        public uint BaggageId;

        /// <summary>OTLP status code: 0 unset, 1 ok, 2 error.</summary>
        public uint Status;

        /// <summary>Whether the parent came from another process.</summary>
        public bool RemoteParent;

        /// <summary>Whether the span has a parent.</summary>
        public bool HasParent;
    }

    /// <summary>One collected metric point.</summary>
    public struct NativeMetricPoint
    {
        /// <summary>Series id.</summary>
        public uint Series;

        /// <summary>Instrument kind.</summary>
        public NativeMetricKind Kind;

        /// <summary>Number of records in the window.</summary>
        public ulong Count;

        /// <summary>Sum, or the gauge value.</summary>
        public double Sum;

        /// <summary>Histogram minimum.</summary>
        public double Min;

        /// <summary>Histogram maximum.</summary>
        public double Max;

        /// <summary>Index for <see cref="NativeTelemetry.ReadBuckets"/>.</summary>
        public uint BucketIndex;
    }

    /// <summary>Header of a metric collection.</summary>
    public struct NativeCollectInfo
    {
        /// <summary>Window start in Unix nanoseconds.</summary>
        public long StartUnixNano;

        /// <summary>Window end in Unix nanoseconds.</summary>
        public long EndUnixNano;

        /// <summary>Number of points.</summary>
        public int Points;

        /// <summary>The series limit was reached since the last collection.</summary>
        public bool SeriesLimitReached;

        /// <summary>An attribute set had more attributes than allowed since the last collection.</summary>
        public bool AttributeLimitReached;
    }

    /// <summary>A log record read from the native queue.</summary>
    public struct NativeLogRecord
    {
        /// <summary>Timestamp in Unix nanoseconds.</summary>
        public long TimestampUnixNano;

        /// <summary>Trace and span the record belongs to.</summary>
        public NativeSpanContext Context;

        /// <summary>OpenTelemetry severity number.</summary>
        public uint Severity;

        /// <summary>The message was cut to the configured maximum.</summary>
        public bool Truncated;

        /// <summary>Message length in UTF-8 bytes as stored.</summary>
        public int BodyBytes;
    }

    /// <summary>Flags for <see cref="NativeExportConfig"/>.</summary>
    [Flags]
    public enum NativeExportFlags : uint
    {
        /// <summary>Traces only (no metrics, no logs, no disk).</summary>
        None = 0,

        /// <summary>Export metric snapshots on the metrics interval.</summary>
        Metrics = 1,

        /// <summary>Export log records.</summary>
        Logs = 2,

        /// <summary>Enable the durable disk queue when <see cref="NativeExportConfig.DiskPath"/> is set.</summary>
        Disk = 4,
    }

    /// <summary>Optional settings for the Phase 4 background exporter.</summary>
    public struct NativeExportConfig
    {
        /// <summary>Signal flags. Zero means traces only when a config struct is passed.</summary>
        public NativeExportFlags Flags;

        /// <summary>Max spans per traces batch (1..128). Zero keeps the default.</summary>
        public uint BatchMax;

        /// <summary>Worker poll interval in milliseconds. Zero keeps the default.</summary>
        public uint PollMs;

        /// <summary>Retries after the first failed send. Zero keeps the default.</summary>
        public uint MaxRetries;

        /// <summary>Base backoff in milliseconds. Zero keeps the default.</summary>
        public uint BaseBackoffMs;

        /// <summary>Metrics collect interval in milliseconds. Zero keeps the default.</summary>
        public uint MetricsIntervalMs;

        /// <summary>Durable queue byte budget. Zero keeps the default.</summary>
        public ulong DiskMaxBytes;

        /// <summary>OTLP/HTTP traces URL. Null or empty keeps the default.</summary>
        public string TracesEndpoint;

        /// <summary>OTLP/HTTP metrics URL. Null or empty keeps the default.</summary>
        public string MetricsEndpoint;

        /// <summary>OTLP/HTTP logs URL. Null or empty keeps the default.</summary>
        public string LogsEndpoint;

        /// <summary>Resource service.name. Null or empty keeps the default.</summary>
        public string ServiceName;

        /// <summary>Durable queue directory. Null or empty disables disk unless a prior default applies.</summary>
        public string DiskPath;
    }

    /// <summary>Counters from the Phase 4 background exporter.</summary>
    public struct NativeExportStats
    {
        /// <summary>Successfully sent batches.</summary>
        public ulong ExportedBatches;

        /// <summary>Spans included in those batches.</summary>
        public ulong ExportedSpans;

        /// <summary>Batches that failed after retries.</summary>
        public ulong ExportFailures;

        /// <summary>Retry attempts.</summary>
        public ulong Retries;

        /// <summary>Batches written to the durable queue.</summary>
        public ulong DiskEnqueued;

        /// <summary>Batches dropped from the durable queue.</summary>
        public ulong DiskDropped;

        /// <summary>Worker wakeups.</summary>
        public ulong Wakeups;

        /// <summary>Metric points included in successful batches.</summary>
        public ulong ExportedMetricPoints;

        /// <summary>Log records included in successful batches.</summary>
        public ulong ExportedLogs;
    }

    /// <summary>Counters kept by the native core.</summary>
    public struct NativeCoreStats
    {
        /// <summary>Recorded spans started.</summary>
        public ulong SpansStarted;

        /// <summary>Recorded spans ended.</summary>
        public ulong SpansEnded;

        /// <summary>Spans not recorded because of sampling.</summary>
        public ulong SpansUnsampled;

        /// <summary>Starts refused because every slot was in use.</summary>
        public ulong SpansDroppedFull;

        /// <summary>Finished spans dropped because a queue was full.</summary>
        public ulong SpansDroppedQueue;

        /// <summary>Ends rejected as stale, repeated or invalid.</summary>
        public ulong SpansInvalidEnd;

        /// <summary>Spans currently open.</summary>
        public ulong SpansLive;

        /// <summary>Log records queued.</summary>
        public ulong LogsEmitted;

        /// <summary>Log records dropped because a queue was full.</summary>
        public ulong LogsDropped;

        /// <summary>Log records cut to the maximum length.</summary>
        public ulong LogsTruncated;

        /// <summary>Metric series registered.</summary>
        public ulong Series;

        /// <summary>Memory reserved at start for cells, slots and queues.</summary>
        public ulong MemoryBudgetBytes;

        /// <summary>Shard count.</summary>
        public ulong Shards;

        /// <summary>Histogram records dropped because their cell stayed busy.</summary>
        public ulong HistogramDrops;

        /// <summary>Counter, up/down, and new-series records dropped because a bounded retry ran out.</summary>
        public ulong MetricDrops;
    }

    /// <summary>Sizes for <see cref="NativeTelemetry.Init(in NativeConfig)"/>. Zero selects the default.</summary>
    public struct NativeConfig
    {
        /// <summary>Shard count, a power of two up to 16.</summary>
        public uint Shards;

        /// <summary>Span slots per shard, a power of two.</summary>
        public uint SpanSlotsPerShard;

        /// <summary>Finished-span queue length per shard, a power of two.</summary>
        public uint SpanQueuePerShard;

        /// <summary>Maximum distinct span names.</summary>
        public uint MaxSpanNames;

        /// <summary>Maximum metric series.</summary>
        public uint MaxSeries;

        /// <summary>Maximum histogram series.</summary>
        public uint MaxHistogramSeries;

        /// <summary>Maximum attributes kept per series.</summary>
        public uint MaxAttributes;

        /// <summary>Log queue length per shard, a power of two.</summary>
        public uint LogQueuePerShard;

        /// <summary>Longest stored log message in UTF-8 bytes.</summary>
        public uint LogMaxMessageBytes;
    }

    /// <summary>
    /// Typed access to the native core. Every method returns the native status code
    /// (<see cref="NativeCoreProbe.Ok"/> or a negative error) and takes no managed allocation
    /// on the recording paths, except where a method says otherwise.
    /// </summary>
    public static unsafe class NativeTelemetry
    {
        /// <summary>Handle returned for a span that is not recorded.</summary>
        public const ulong NonRecordingHandle = ulong.MaxValue;

        /// <summary>Returned by baggage reads when the set was overwritten.</summary>
        public const int ErrExpired = -5;

        private const int StackBytes = 2048;

        /// <summary>Starts the native core with the default configuration.</summary>
        /// <returns>A status code.</returns>
        public static int Init()
        {
            NativeTraceContext.ResetNames();
            return NativeMethods.unimetry_init();
        }

        /// <summary>
        /// Starts the native core. A running core with another configuration must be shut down first.
        /// </summary>
        /// <param name="config">Sizes. Zero fields select the default.</param>
        /// <returns>A status code.</returns>
        public static int Init(in NativeConfig config)
        {
            NativeTraceContext.ResetNames();
            InitConfigRaw raw;
            raw.struct_size = (uint)sizeof(InitConfigRaw);
            raw.shards = config.Shards;
            raw.span_slots_per_shard = config.SpanSlotsPerShard;
            raw.span_queue_per_shard = config.SpanQueuePerShard;
            raw.max_span_names = config.MaxSpanNames;
            raw.max_series = config.MaxSeries;
            raw.max_histogram_series = config.MaxHistogramSeries;
            raw.max_attributes = config.MaxAttributes;
            raw.log_queue_per_shard = config.LogQueuePerShard;
            raw.log_max_message_bytes = config.LogMaxMessageBytes;
            return NativeMethods.unimetry_init_with_config(&raw);
        }

        /// <summary>Stops the native core. Stop recording threads first.</summary>
        /// <returns>A status code.</returns>
        public static int Shutdown()
        {
            NativeTraceContext.ResetNames();
            return NativeMethods.unimetry_shutdown();
        }

        /// <summary>Shard of the calling thread.</summary>
        /// <returns>Shard index.</returns>
        public static uint ThreadShard()
        {
            return NativeMethods.unimetry_thread_shard();
        }

        /// <summary>Reads the core's counters.</summary>
        /// <param name="stats">Receives the counters.</param>
        /// <returns>A status code.</returns>
        public static int ReadStats(out NativeCoreStats stats)
        {
            StatsRaw raw;
            var code = NativeMethods.unimetry_stats(&raw);
            stats = default;
            if (code != 0)
            {
                return code;
            }

            stats.SpansStarted = raw.spans_started;
            stats.SpansEnded = raw.spans_ended;
            stats.SpansUnsampled = raw.spans_unsampled;
            stats.SpansDroppedFull = raw.spans_dropped_full;
            stats.SpansDroppedQueue = raw.spans_dropped_queue;
            stats.SpansInvalidEnd = raw.spans_invalid_end;
            stats.SpansLive = raw.spans_live;
            stats.LogsEmitted = raw.logs_emitted;
            stats.LogsDropped = raw.logs_dropped;
            stats.LogsTruncated = raw.logs_truncated;
            stats.Series = raw.series;
            stats.MemoryBudgetBytes = raw.memory_budget_bytes;
            stats.Shards = raw.shards;
            stats.HistogramDrops = raw.histogram_drops;
            stats.MetricDrops = raw.metric_drops;
            return 0;
        }

        /// <summary>Copies how many spans each shard started.</summary>
        /// <param name="destination">Receives one count per shard.</param>
        /// <returns>The number of shards written, or a negative status.</returns>
        public static int ReadShardStarted(Span<ulong> destination)
        {
            fixed (ulong* pointer = destination)
            {
                return NativeMethods.unimetry_shard_started(pointer, destination.Length);
            }
        }

        // ---- metrics ---------------------------------------------------------------------

        /// <summary>Registers an instrument. Allocates, so call it once.</summary>
        /// <param name="name">Instrument name.</param>
        /// <param name="unit">Unit, or null.</param>
        /// <param name="kind">Instrument kind.</param>
        /// <param name="instrument">Receives the instrument id.</param>
        /// <returns>A status code.</returns>
        public static int RegisterInstrument(string name, string unit, NativeMetricKind kind, out uint instrument)
        {
            instrument = 0;
            var nameBytes = Encoding.UTF8.GetBytes(name ?? string.Empty);
            var unitBytes = Encoding.UTF8.GetBytes(unit ?? string.Empty);
            uint slot = 0;
            int code;
            fixed (byte* namePointer = nameBytes)
            fixed (byte* unitPointer = unitBytes)
            {
                code = NativeMethods.unimetry_metric_instrument(
                    namePointer, nameBytes.Length, unitPointer, unitBytes.Length, (uint)kind, &slot);
            }

            instrument = slot;
            return code;
        }

        /// <summary>Gets or creates the series of an attribute set. Allocates, so call it once per set.</summary>
        /// <param name="instrument">Instrument id.</param>
        /// <param name="attributes">Attributes of the series.</param>
        /// <param name="series">Receives the series id.</param>
        /// <returns>A status code.</returns>
        public static int GetSeries(uint instrument, ReadOnlySpan<NativeAttr> attributes, out uint series)
        {
            series = 0;
            uint slot = 0;
            var code = WithAttributes(attributes, instrument, 0d, &slot);
            series = slot;
            return code;
        }

        /// <summary>
        /// Records a value into a registered series. This is the allocation-free recording path.
        /// </summary>
        /// <param name="series">Series id.</param>
        /// <param name="value">Value to record.</param>
        /// <returns>A status code.</returns>
        public static int Record(uint series, double value)
        {
            return NativeMethods.unimetry_metric_record(series, value);
        }

        /// <summary>
        /// Records into the series of an attribute set that was not registered up front.
        /// Strings are converted to UTF-8 on the stack. A set seen for the first time allocates in the native core.
        /// </summary>
        /// <param name="instrument">Instrument id.</param>
        /// <param name="value">Value to record.</param>
        /// <param name="attributes">Attributes.</param>
        /// <returns>A status code.</returns>
        public static int RecordWithAttributes(uint instrument, double value, ReadOnlySpan<NativeAttr> attributes)
        {
            return WithAttributes(attributes, instrument, value, null);
        }

        /// <summary>Takes every pending value into a snapshot and resets the series.</summary>
        /// <param name="info">Receives the window and the point count.</param>
        /// <returns>A status code.</returns>
        public static int Collect(out NativeCollectInfo info)
        {
            CollectRaw raw;
            var code = NativeMethods.unimetry_metrics_collect(&raw);
            info = default;
            if (code != 0)
            {
                return code;
            }

            info.StartUnixNano = (long)raw.start_unix_nanos;
            info.EndUnixNano = (long)raw.end_unix_nanos;
            info.Points = (int)raw.points;
            info.SeriesLimitReached = (raw.flags & 1) != 0;
            info.AttributeLimitReached = (raw.flags & 2) != 0;
            return 0;
        }

        /// <summary>Reads a point of the latest collection.</summary>
        /// <param name="index">Point index below <see cref="NativeCollectInfo.Points"/>.</param>
        /// <param name="point">Receives the point.</param>
        /// <returns>A status code.</returns>
        public static int ReadPoint(int index, out NativeMetricPoint point)
        {
            PointRaw raw;
            var code = NativeMethods.unimetry_metrics_point((uint)index, &raw);
            point = default;
            if (code != 0)
            {
                return code;
            }

            point.Series = raw.series;
            point.Kind = (NativeMetricKind)raw.kind;
            point.Count = raw.count;
            point.Sum = raw.sum;
            point.Min = raw.min;
            point.Max = raw.max;
            point.BucketIndex = raw.bucket_index;
            return 0;
        }

        /// <summary>Copies the bucket counts of a histogram point.</summary>
        /// <param name="bucketIndex">Index from the point.</param>
        /// <param name="destination">Receives the counts.</param>
        /// <returns>The number written, or a negative status.</returns>
        public static int ReadBuckets(uint bucketIndex, Span<ulong> destination)
        {
            fixed (ulong* pointer = destination)
            {
                return NativeMethods.unimetry_metrics_buckets(bucketIndex, pointer, destination.Length);
            }
        }

        /// <summary>Copies the pending record count of each shard for a series.</summary>
        /// <param name="series">Series id.</param>
        /// <param name="destination">Receives one count per shard.</param>
        /// <returns>The number written, or a negative status.</returns>
        public static int ReadSeriesShardCounts(uint series, Span<ulong> destination)
        {
            fixed (ulong* pointer = destination)
            {
                return NativeMethods.unimetry_metric_shard_counts(series, pointer, destination.Length);
            }
        }

        // ---- spans -----------------------------------------------------------------------

        /// <summary>Registers a span name. Allocates, so call it once per name.</summary>
        /// <param name="name">Span name.</param>
        /// <param name="id">Receives the name id.</param>
        /// <returns>A status code.</returns>
        public static int RegisterSpanName(string name, out uint id)
        {
            id = 0;
            if (string.IsNullOrEmpty(name))
            {
                return NativeCoreProbe.ErrArgument;
            }

            var bytes = Encoding.UTF8.GetBytes(name);
            uint slot = 0;
            int code;
            fixed (byte* pointer = bytes)
            {
                code = NativeMethods.unimetry_span_register(pointer, bytes.Length, &slot);
            }

            id = slot;
            return code;
        }

        /// <summary>Sets the sampler.</summary>
        /// <param name="kind">Sampler kind.</param>
        /// <param name="ratio">Fraction for the ratio-based kinds, from 0 to 1.</param>
        /// <returns>A status code.</returns>
        public static int SetSampler(NativeSamplerKind kind, double ratio = 0d)
        {
            return NativeMethods.unimetry_sampler_set((uint)kind, ratio);
        }

        /// <summary>Starts a span in a new trace.</summary>
        /// <param name="nameId">Id from <see cref="RegisterSpanName"/>.</param>
        /// <param name="started">Receives the handle and ids.</param>
        /// <returns>A status code.</returns>
        public static int StartSpan(uint nameId, out NativeSpanStart started)
        {
            SpanStartRaw raw;
            var code = NativeMethods.unimetry_span_start(nameId, null, &raw);
            Fill(code, in raw, out started);
            return code;
        }

        /// <summary>Starts a span under a parent context.</summary>
        /// <param name="nameId">Id from <see cref="RegisterSpanName"/>.</param>
        /// <param name="parent">Parent context. An invalid one starts a new trace.</param>
        /// <param name="started">Receives the handle and ids.</param>
        /// <returns>A status code.</returns>
        public static int StartSpan(uint nameId, in NativeSpanContext parent, out NativeSpanStart started)
        {
            SpanContextRaw context;
            context.trace_high = parent.TraceHigh;
            context.trace_low = parent.TraceLow;
            context.span_id = parent.SpanId;
            context.flags = (parent.Sampled ? 1u : 0u) | (parent.Remote ? 2u : 0u);
            context.reserved = 0;
            SpanStartRaw raw;
            var code = NativeMethods.unimetry_span_start(nameId, &context, &raw);
            Fill(code, in raw, out started);
            return code;
        }

        /// <summary>Ends a span on any thread. Ending a span that is not recorded succeeds.</summary>
        /// <param name="handle">Handle from a start call.</param>
        /// <returns>A status code.</returns>
        public static int EndSpan(ulong handle)
        {
            return NativeMethods.unimetry_span_end(handle);
        }

        /// <summary>Sets the status of a live span.</summary>
        /// <param name="handle">Handle from a start call.</param>
        /// <param name="status">0 unset, 1 ok, 2 error.</param>
        /// <returns>A status code.</returns>
        public static int SetSpanStatus(ulong handle, uint status)
        {
            return NativeMethods.unimetry_span_set_status(handle, status);
        }

        /// <summary>Takes the next finished span.</summary>
        /// <param name="span">Receives the span.</param>
        /// <returns>1 when a span was read, 0 when none is queued, or a negative status.</returns>
        public static int PopSpan(out NativeFinishedSpan span)
        {
            FinishedSpanRaw raw;
            var code = NativeMethods.unimetry_span_pop(&raw);
            span = default;
            if (code != 1)
            {
                return code;
            }

            span.Context.TraceHigh = raw.trace_high;
            span.Context.TraceLow = raw.trace_low;
            span.Context.SpanId = raw.span_id;
            span.Context.Sampled = (raw.flags & 1) != 0;
            span.HasParent = (raw.flags & 4) != 0;
            span.RemoteParent = (raw.flags & 2) != 0;
            span.ParentSpanId = raw.parent_span_id;
            span.StartUnixNano = (long)raw.start_unix_nanos;
            span.EndUnixNano = (long)raw.end_unix_nanos;
            span.NameId = raw.name_id;
            span.BaggageId = raw.baggage_id;
            span.Status = raw.status;
            return 1;
        }

        /// <summary>The most spans <see cref="PopSpans"/> reads in one call.</summary>
        public const int MaxPopBatch = 128;

        /// <summary>Takes up to <paramref name="count"/> finished spans in one native call.</summary>
        /// <param name="buffer">Receives the spans from index 0.</param>
        /// <param name="count">How many to read, at most <see cref="MaxPopBatch"/> and the buffer length.</param>
        /// <returns>The number of spans written, or a negative status.</returns>
        public static int PopSpans(NativeFinishedSpan[] buffer, int count)
        {
            if (buffer == null || count < 0 || count > buffer.Length || count > MaxPopBatch)
            {
                return NativeCoreProbe.ErrArgument;
            }

            if (count == 0)
            {
                return 0;
            }

            var raw = stackalloc FinishedSpanRaw[MaxPopBatch];
            var written = NativeMethods.unimetry_span_pop_many(raw, count);
            for (var index = 0; index < written; index++)
            {
                ref var span = ref buffer[index];
                var item = raw[index];
                span.Context.TraceHigh = item.trace_high;
                span.Context.TraceLow = item.trace_low;
                span.Context.SpanId = item.span_id;
                span.Context.Sampled = (item.flags & 1) != 0;
                span.HasParent = (item.flags & 4) != 0;
                span.RemoteParent = (item.flags & 2) != 0;
                span.ParentSpanId = item.parent_span_id;
                span.StartUnixNano = (long)item.start_unix_nanos;
                span.EndUnixNano = (long)item.end_unix_nanos;
                span.NameId = item.name_id;
                span.BaggageId = item.baggage_id;
                span.Status = item.status;
            }

            return written;
        }

        // ---- export (Phase 4) ------------------------------------------------------------

        /// <summary>Starts the Phase 4 null exporter (encode finished spans and drop them).</summary>
        /// <returns>0 on success.</returns>
        public static int StartNullExport()
        {
            return NativeMethods.unimetry_export_start_null();
        }

        /// <summary>Starts the null exporter with optional settings.</summary>
        /// <param name="config">Exporter settings.</param>
        /// <returns>0 on success.</returns>
        public static int StartNullExport(in NativeExportConfig config)
        {
            return StartExportWithConfig(in config, UIntPtr.Zero);
        }

        /// <summary>
        /// Starts the exporter with a host send callback. The delegate must stay reachable for the
        /// life of the exporter (the caller should keep a static or GCHandle reference).
        /// </summary>
        /// <param name="config">Exporter settings.</param>
        /// <param name="send">Cdecl send function; return 0 on success.</param>
        /// <returns>0 on success.</returns>
        public static int StartCallbackExport(in NativeExportConfig config, NativeExportSend send)
        {
            if (send == null)
            {
                return NativeCoreProbe.ErrArgument;
            }

            var pointer = System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(send);
            return StartExportWithConfig(in config, (UIntPtr)pointer.ToInt64());
        }

        /// <summary>Stops the Phase 4 exporter.</summary>
        /// <returns>0 on success.</returns>
        public static int StopExport()
        {
            return NativeMethods.unimetry_export_stop();
        }

        /// <summary>Reads Phase 4 export counters.</summary>
        /// <param name="stats">Receives the counters.</param>
        /// <returns>0 on success.</returns>
        public static int ReadExportStats(out NativeExportStats stats)
        {
            var raw = default(ExportStatsRaw);
            var code = NativeMethods.unimetry_export_stats(&raw);
            stats = new NativeExportStats
            {
                ExportedBatches = raw.exported_batches,
                ExportedSpans = raw.exported_spans,
                ExportFailures = raw.export_failures,
                Retries = raw.retries,
                DiskEnqueued = raw.disk_enqueued,
                DiskDropped = raw.disk_dropped,
                Wakeups = raw.wakeups,
                ExportedMetricPoints = raw.exported_metric_points,
                ExportedLogs = raw.exported_logs,
            };
            return code;
        }

        private static int StartExportWithConfig(in NativeExportConfig config, UIntPtr send)
        {
            var traces = EncodeUtf8OrNull(config.TracesEndpoint);
            var metrics = EncodeUtf8OrNull(config.MetricsEndpoint);
            var logs = EncodeUtf8OrNull(config.LogsEndpoint);
            var service = EncodeUtf8OrNull(config.ServiceName);
            var disk = EncodeUtf8OrNull(config.DiskPath);
            fixed (byte* tracesPointer = traces)
            fixed (byte* metricsPointer = metrics)
            fixed (byte* logsPointer = logs)
            fixed (byte* servicePointer = service)
            fixed (byte* diskPointer = disk)
            {
                var raw = new ExportConfigRaw
                {
                    struct_size = (uint)sizeof(ExportConfigRaw),
                    flags = (uint)config.Flags,
                    batch_max = config.BatchMax,
                    poll_ms = config.PollMs,
                    max_retries = config.MaxRetries,
                    base_backoff_ms = config.BaseBackoffMs,
                    metrics_interval_ms = config.MetricsIntervalMs,
                    disk_max_bytes = config.DiskMaxBytes,
                    traces_endpoint = tracesPointer,
                    traces_endpoint_len = traces == null ? 0 : traces.Length,
                    metrics_endpoint = metricsPointer,
                    metrics_endpoint_len = metrics == null ? 0 : metrics.Length,
                    logs_endpoint = logsPointer,
                    logs_endpoint_len = logs == null ? 0 : logs.Length,
                    service_name = servicePointer,
                    service_name_len = service == null ? 0 : service.Length,
                    disk_path = diskPointer,
                    disk_path_len = disk == null ? 0 : disk.Length,
                };
                if (send == UIntPtr.Zero)
                {
                    return NativeMethods.unimetry_export_start_null_with_config(&raw);
                }

                return NativeMethods.unimetry_export_start_callback(&raw, (nuint)(ulong)send);
            }
        }

        private static byte[] EncodeUtf8OrNull(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }

            return Encoding.UTF8.GetBytes(value);
        }

        // ---- baggage ---------------------------------------------------------------------

        /// <summary>Sets a baggage entry. An empty value removes the key.</summary>
        /// <param name="key">Key.</param>
        /// <param name="value">Value.</param>
        /// <returns>A status code.</returns>
        public static int SetBaggage(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
            {
                return NativeCoreProbe.ErrArgument;
            }

            var keyBytes = Encoding.UTF8.GetBytes(key);
            var valueBytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
            fixed (byte* keyPointer = keyBytes)
            fixed (byte* valuePointer = valueBytes)
            {
                return NativeMethods.unimetry_baggage_set(keyPointer, keyBytes.Length, valuePointer, valueBytes.Length);
            }
        }

        /// <summary>Reads the text of a baggage set. Allocates.</summary>
        /// <param name="id">Set id from a finished span.</param>
        /// <param name="text">Receives <c>key=value</c> lines, or empty.</param>
        /// <returns>A status code. <see cref="ErrExpired"/> when the set was overwritten.</returns>
        public static int ReadBaggage(uint id, out string text)
        {
            text = string.Empty;
            var buffer = new byte[2048];
            int length;
            int code;
            fixed (byte* pointer = buffer)
            {
                code = NativeMethods.unimetry_baggage_read(id, pointer, buffer.Length, &length);
            }

            if (code != 0)
            {
                return code;
            }

            text = Encoding.UTF8.GetString(buffer, 0, Math.Min(length, buffer.Length));
            return 0;
        }

        // ---- logs ------------------------------------------------------------------------

        /// <summary>
        /// Queues a log record whose message is copied from the UTF-16 string and converted during the copy.
        /// This path does not allocate.
        /// </summary>
        /// <param name="severity">OpenTelemetry severity number, 1 to 24.</param>
        /// <param name="timestampUnixNano">Timestamp, or zero for now.</param>
        /// <param name="context">Trace and span the record belongs to, or default.</param>
        /// <param name="message">Message.</param>
        /// <returns>A status code.</returns>
        public static int EmitLog(uint severity, long timestampUnixNano, in NativeSpanContext context, string message)
        {
            var raw = LogRaw(severity, timestampUnixNano, in context);
            if (string.IsNullOrEmpty(message))
            {
                return NativeMethods.unimetry_log_emit_utf16(&raw, null, 0);
            }

            fixed (char* text = message)
            {
                return NativeMethods.unimetry_log_emit_utf16(&raw, (ushort*)text, message.Length);
            }
        }

        /// <summary>
        /// Queues a log record after converting the message to UTF-8 on the stack.
        /// Messages longer than 682 characters are converted into a heap array.
        /// </summary>
        /// <param name="severity">OpenTelemetry severity number, 1 to 24.</param>
        /// <param name="timestampUnixNano">Timestamp, or zero for now.</param>
        /// <param name="context">Trace and span the record belongs to, or default.</param>
        /// <param name="message">Message.</param>
        /// <returns>A status code.</returns>
        public static int EmitLogUtf8(uint severity, long timestampUnixNano, in NativeSpanContext context, string message)
        {
            var raw = LogRaw(severity, timestampUnixNano, in context);
            if (string.IsNullOrEmpty(message))
            {
                return NativeMethods.unimetry_log_emit_utf8(&raw, null, 0);
            }

            var encoding = Encoding.UTF8;
            var maxBytes = encoding.GetMaxByteCount(message.Length);
            byte* buffer = stackalloc byte[maxBytes <= StackBytes ? maxBytes : 0];
            if (maxBytes <= StackBytes)
            {
                int written;
                fixed (char* text = message)
                {
                    written = encoding.GetBytes(text, message.Length, buffer, maxBytes);
                }

                return NativeMethods.unimetry_log_emit_utf8(&raw, buffer, written);
            }

            var heap = encoding.GetBytes(message);
            fixed (byte* pointer = heap)
            {
                return NativeMethods.unimetry_log_emit_utf8(&raw, pointer, heap.Length);
            }
        }

        /// <summary>Takes the next log record and decodes its message. Allocates.</summary>
        /// <param name="record">Receives the record.</param>
        /// <param name="message">Receives the stored message text.</param>
        /// <returns>1 when a record was read, 0 when none is queued, or a negative status.</returns>
        public static int PopLog(out NativeLogRecord record, out string message)
        {
            message = string.Empty;
            var buffer = new byte[4096];
            var code = PopLogInto(out record, buffer);
            if (code == 1)
            {
                message = Encoding.UTF8.GetString(buffer, 0, Math.Min(record.BodyBytes, buffer.Length));
            }

            return code;
        }

        /// <summary>Takes the next log record and copies its message into a caller buffer. Does not allocate.</summary>
        /// <param name="record">Receives the record. <see cref="NativeLogRecord.BodyBytes"/> is the stored length.</param>
        /// <param name="body">Receives up to <c>body.Length</c> bytes of UTF-8.</param>
        /// <returns>1 when a record was read, 0 when none is queued, or a negative status.</returns>
        public static int PopLogInto(out NativeLogRecord record, Span<byte> body)
        {
            record = default;
            LogRecordRaw raw;
            int code;
            fixed (byte* pointer = body)
            {
                code = NativeMethods.unimetry_log_pop(&raw, pointer, body.Length);
            }

            if (code != 1)
            {
                return code;
            }

            record.TimestampUnixNano = (long)raw.timestamp_unix_nanos;
            record.Context.TraceHigh = raw.trace_high;
            record.Context.TraceLow = raw.trace_low;
            record.Context.SpanId = raw.span_id;
            record.Severity = raw.severity;
            record.Truncated = (raw.flags & 1) != 0;
            record.BodyBytes = (int)raw.body_len;
            return 1;
        }

        // ---- helpers ---------------------------------------------------------------------

        private static LogRecordRaw LogRaw(uint severity, long timestampUnixNano, in NativeSpanContext context)
        {
            LogRecordRaw raw;
            raw.timestamp_unix_nanos = (ulong)timestampUnixNano;
            raw.trace_high = context.TraceHigh;
            raw.trace_low = context.TraceLow;
            raw.span_id = context.SpanId;
            raw.severity = severity;
            raw.flags = 0;
            raw.body_len = 0;
            raw.reserved = 0;
            return raw;
        }

        private static void Fill(int code, in SpanStartRaw raw, out NativeSpanStart started)
        {
            started = default;
            if (code != 0)
            {
                return;
            }

            started.Handle = raw.handle;
            started.Context.TraceHigh = raw.trace_high;
            started.Context.TraceLow = raw.trace_low;
            started.Context.SpanId = raw.span_id;
            started.Recorded = (raw.flags & 1) != 0;
            started.Context.Sampled = started.Recorded;
            started.ParentSpanId = raw.parent_span_id;
        }

        /// <summary>
        /// Converts attributes to UTF-8 on the stack and calls the native core.
        /// With <paramref name="seriesOut"/> set it looks up the series id, otherwise it records <paramref name="value"/>.
        /// </summary>
        private static int WithAttributes(
            ReadOnlySpan<NativeAttr> attributes,
            uint instrument,
            double value,
            uint* seriesOut)
        {
            var count = attributes.Length;
            if (count > 64)
            {
                return NativeCoreProbe.ErrArgument;
            }

            var encoding = Encoding.UTF8;
            var needed = 0;
            for (var index = 0; index < count; index++)
            {
                var attribute = attributes[index];
                needed += encoding.GetMaxByteCount(attribute.Key == null ? 0 : attribute.Key.Length);
                if (attribute.Kind == NativeAttrKind.String && attribute.Text != null)
                {
                    needed += encoding.GetMaxByteCount(attribute.Text.Length);
                }
            }

            // Zeroing is limited to what is needed. A larger request falls back to a heap array.
            byte* stackBuffer = stackalloc byte[needed <= StackBytes ? needed : 0];
            var heap = needed <= StackBytes ? null : new byte[needed];

            var raws = stackalloc AttrRaw[count == 0 ? 1 : count];
            fixed (byte* heapPointer = heap)
            {
                var basePointer = heap != null ? heapPointer : stackBuffer;
                var used = 0;
                var valid = 0;
                for (var index = 0; index < count; index++)
                {
                    var attribute = attributes[index];
                    if (attribute.Kind == NativeAttrKind.String && attribute.Text == null)
                    {
                        // The managed buffer drops a string attribute with no text.
                        continue;
                    }

                    AttrRaw item;
                    item.kind = (uint)attribute.Kind;
                    item.bits = (ulong)attribute.Bits;
                    item.reserved = 0;
                    item.text = null;
                    item.text_len = 0;
                    item.key = basePointer + used;
                    item.key_len = (uint)Encode(encoding, attribute.Key, basePointer + used);
                    used += (int)item.key_len;
                    if (attribute.Kind == NativeAttrKind.String)
                    {
                        item.text = basePointer + used;
                        item.text_len = (uint)Encode(encoding, attribute.Text, basePointer + used);
                        used += (int)item.text_len;
                    }

                    raws[valid++] = item;
                }

                if (seriesOut != null)
                {
                    return NativeMethods.unimetry_metric_series(instrument, raws, valid, seriesOut);
                }

                return NativeMethods.unimetry_metric_record_attrs(instrument, value, raws, valid);
            }
        }

        private static int Encode(Encoding encoding, string text, byte* destination)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            fixed (char* source = text)
            {
                return encoding.GetBytes(source, text.Length, destination, encoding.GetMaxByteCount(text.Length));
            }
        }
    }
}
