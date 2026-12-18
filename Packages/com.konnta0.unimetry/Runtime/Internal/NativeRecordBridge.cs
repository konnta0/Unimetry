using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace Unimetry.Internal
{
    /// <summary>
    /// Native record-path helpers for metrics, spans, and logs.
    /// Configured once at init; hot paths do not probe the library.
    /// </summary>
    internal static unsafe class NativeRecordBridge
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<InstrumentLookup, uint> Instruments = new Dictionary<InstrumentLookup, uint>(64);
        private static readonly Dictionary<uint, uint> EmptySeries = new Dictionary<uint, uint>(64);
        private static readonly Dictionary<ulong, AttributedSeriesEntry> AttributedSeries = new Dictionary<ulong, AttributedSeriesEntry>(128);
        private static readonly Dictionary<string, uint> SpanNames = new Dictionary<string, uint>(64);
        private static readonly Dictionary<string, uint> EventNames = new Dictionary<string, uint>(64);
        private static volatile bool active;
        private static long metricEpoch;
        private static int registeredEventAttrVersion = int.MinValue;
        private static uint registeredEventAttrSetId;

        [ThreadStatic]
        private static byte[] utf8Scratch;

        [ThreadStatic]
        private static EventTag[] pointTagScratch;

        [ThreadStatic]
        private static EventTag[] eventTagScratch;

        [ThreadStatic]
        private static string lastEventName;

        [ThreadStatic]
        private static uint lastEventNameId;

        [ThreadStatic]
        private static int lastEventAttrVersion = int.MinValue;

        [ThreadStatic]
        private static uint lastEventAttrSetId;

        internal static bool IsActive
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => active;
        }

        internal static void Activate()
        {
            lock (Gate)
            {
                // Always refresh caches: NativeTelemetry / NativeCoreHost may have restarted
                // the engine while this bridge stayed active (stale name/series ids).
                Instruments.Clear();
                EmptySeries.Clear();
                AttributedSeries.Clear();
                SpanNames.Clear();
                EventNames.Clear();
                registeredEventAttrVersion = int.MinValue;
                registeredEventAttrSetId = 0;
                metricEpoch++;
                active = true;
            }
        }

        internal static void Deactivate()
        {
            lock (Gate)
            {
                active = false;
                Instruments.Clear();
                EmptySeries.Clear();
                AttributedSeries.Clear();
                SpanNames.Clear();
                EventNames.Clear();
                registeredEventAttrVersion = int.MinValue;
                registeredEventAttrSetId = 0;
            }
        }

        // Gate covers both registration and the numeric FFI call. Deactivate drains these
        // calls before NativeCoreHost resets the native registry, so IDs cannot cross runtimes.
        internal sealed class FixedMetricSeries
        {
            internal readonly string Name;
            internal readonly string Unit;
            internal readonly uint Kind;
            internal readonly MetricAttribute[] Attributes;
            internal long Epoch = -1;
            internal uint Id;

            internal FixedMetricSeries(string name, string unit, uint kind, MetricAttribute[] attributes)
            {
                Name = name;
                Unit = unit;
                Kind = kind;
                Attributes = attributes == null ? null : (MetricAttribute[])attributes.Clone();
            }
        }

        internal static FixedMetricSeries CreateFixedSeries(string name, string unit, uint kind, MetricAttribute[] attributes)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var series = new FixedMetricSeries(name, unit, kind, attributes);
            lock (Gate)
            {
                if (active && UnimetryMetric.IsEnabled) RegisterFixed(series);
            }
            return series;
        }

        internal static void RecordFixed(FixedMetricSeries series, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || (series.Kind == 0u && value <= 0d)) return;
            lock (Gate)
            {
                if (!active || !UnimetryMetric.IsEnabled) return;
                if (series.Epoch != metricEpoch) RegisterFixed(series);
                if (series.Id != 0) NativeCoreFfi.unimetry_metric_record(series.Id, value);
            }
        }

        private static void RegisterFixed(FixedMetricSeries series)
        {
            series.Epoch = metricEpoch;
            series.Id = 0;
            if (!TryRegisterInstrument(series.Name, series.Unit, series.Kind, out var instrument)) return;
            if (series.Attributes == null || series.Attributes.Length == 0)
            {
                if (TryGetEmptySeries(instrument, out var id)) series.Id = id;
            }
            else
            {
                series.Id = RecordWithAttributes(instrument, 0d, series.Attributes, register: true);
            }
            // Failed registration stays inert for this runtime. Never reuse an old ID or
            // fall back to an attribute-free series when a capacity/kind/unit check fails.
        }

        internal static void AddCounter(string name, double delta, string unit, MetricAttribute[] attributes)
        {
            Record(name, delta, unit, 0u, attributes);
        }

        internal static void AddUpDownCounter(string name, double delta, string unit, MetricAttribute[] attributes)
        {
            Record(name, delta, unit, 1u, attributes);
        }

        internal static void RecordGauge(string name, double value, string unit, MetricAttribute[] attributes)
        {
            Record(name, value, unit, 2u, attributes);
        }

        internal static void RecordHistogram(string name, double value, string unit, MetricAttribute[] attributes)
        {
            Record(name, value, unit, 3u, attributes);
        }

        /// <summary>
        /// Starts a span with binary parent ids. Does not allocate hex strings.
        /// </summary>
        internal static bool TryStartSpan(
            string name,
            ulong parentTraceHigh,
            ulong parentTraceLow,
            ulong parentSpanId,
            bool remote,
            out ulong handle,
            out ulong traceHigh,
            out ulong traceLow,
            out ulong spanId,
            out ulong resolvedParentSpanId,
            out long startUnixNano)
        {
            handle = 0;
            traceHigh = 0;
            traceLow = 0;
            spanId = 0;
            resolvedParentSpanId = 0;
            startUnixNano = EventClock.UnixNano();
            if (!active || string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (!TryRegisterSpanName(name, out var nameId))
            {
                return false;
            }

            NativeCoreFfi.SpanContextRaw parent = default;
            NativeCoreFfi.SpanContextRaw* parentPtr = null;
            if (parentSpanId != 0 && (parentTraceHigh | parentTraceLow) != 0)
            {
                parent.TraceHigh = parentTraceHigh;
                parent.TraceLow = parentTraceLow;
                parent.SpanId = parentSpanId;
                parent.Flags = 1u; // sampled
                if (remote)
                {
                    parent.Flags |= 2u;
                }

                parentPtr = &parent;
            }

            NativeCoreFfi.SpanStartRaw started;
            var code = NativeCoreFfi.unimetry_span_start(nameId, parentPtr, &started);
            if (code != NativeCoreFfi.Ok)
            {
                return false;
            }

            handle = started.Handle;
            traceHigh = started.TraceHigh;
            traceLow = started.TraceLow;
            spanId = started.SpanId;
            resolvedParentSpanId = started.ParentSpanId;
            return true;
        }

        internal static void EndSpan(ulong handle)
        {
            if (!active || handle == 0 || handle == NativeCoreFfi.NonRecordingHandle)
            {
                return;
            }

            NativeCoreFfi.unimetry_span_end(handle);
        }

        internal static void EmitLog(string message, uint severity, ulong timestampUnixNano)
        {
            if (!active || string.IsNullOrEmpty(message))
            {
                return;
            }

            var record = new NativeCoreFfi.LogRecordRaw
            {
                TimestampUnixNanos = timestampUnixNano,
                Severity = severity,
            };
            fixed (char* chars = message)
            {
                NativeCoreFfi.unimetry_log_emit_utf16(&record, (ushort*)chars, message.Length);
            }
        }

        /// <summary>
        /// Queues a finished event on the native log arena (<c>FLAG_EVENT</c>).
        /// </summary>
        internal static void EmitEvent(EventHandle handle, long endUnixNano)
        {
            if (!active || handle == null || string.IsNullOrEmpty(handle.Name))
            {
                return;
            }

            var tags = BuildEventTags(handle, out var tagCount);
            EmitEventCore(
                handle.Name,
                (ulong)handle.StartUnixNano,
                (ulong)endUnixNano,
                (uint)handle.ResolvedSeverity(),
                tags,
                tagCount);
        }

        /// <summary>
        /// Queues a point-in-time event (start equals end).
        /// </summary>
        internal static void EmitEventPoint(string name, long unixNano, UnimetrySeverity severity)
        {
            if (!active || string.IsNullOrEmpty(name))
            {
                return;
            }

            if (!TryRegisterEventName(name, out var nameId))
            {
                return;
            }

            if (!TryEnsureEventAttrSet(out var attrSetId))
            {
                return;
            }

            var record = new NativeCoreFfi.LogRecordRaw
            {
                TimestampUnixNanos = (ulong)unixNano,
                Severity = (uint)severity,
            };
            NativeCoreFfi.unimetry_event_emit_ids(&record, nameId, (ulong)unixNano, attrSetId);
        }

        private static bool TryRegisterEventName(string name, out uint nameId)
        {
            if (ReferenceEquals(lastEventName, name) || (lastEventName != null && string.Equals(lastEventName, name, StringComparison.Ordinal)))
            {
                nameId = lastEventNameId;
                return true;
            }

            lock (Gate)
            {
                if (EventNames.TryGetValue(name, out nameId))
                {
                    lastEventName = name;
                    lastEventNameId = nameId;
                    return true;
                }
            }

            var bytes = Encoding.UTF8.GetBytes(name);
            uint slot = 0;
            int code;
            fixed (byte* pointer = bytes)
            {
                code = NativeCoreFfi.unimetry_event_name_register(pointer, bytes.Length, &slot);
            }

            if (code != NativeCoreFfi.Ok)
            {
                nameId = 0;
                return false;
            }

            lock (Gate)
            {
                EventNames[name] = slot;
            }

            lastEventName = name;
            lastEventNameId = slot;
            nameId = slot;
            return true;
        }

        private static bool TryEnsureEventAttrSet(out uint attrSetId)
        {
            var version = EventAttributes.Version;
            if (lastEventAttrVersion == version)
            {
                attrSetId = lastEventAttrSetId;
                return true;
            }

            lock (Gate)
            {
                if (registeredEventAttrVersion == version)
                {
                    attrSetId = registeredEventAttrSetId;
                    lastEventAttrVersion = version;
                    lastEventAttrSetId = attrSetId;
                    return true;
                }
            }

            var tags = pointTagScratch;
            if (tags == null || tags.Length < EventAttributes.MaxCount)
            {
                tags = new EventTag[EventAttributes.MaxCount];
                pointTagScratch = tags;
            }

            var tagCount = EventAttributes.CopyAll(tags);
            if (tagCount == 0)
            {
                lock (Gate)
                {
                    registeredEventAttrVersion = version;
                    registeredEventAttrSetId = 0;
                }

                lastEventAttrVersion = version;
                lastEventAttrSetId = 0;
                attrSetId = 0;
                return true;
            }

            var encoding = Encoding.UTF8;
            var needed = MeasureUtf8Bytes(encoding, tags, tagCount);
            var heap = RentUtf8Scratch(needed);
            var attrs = stackalloc NativeCoreFfi.AttrRaw[tagCount];
            uint slot = 0;
            int code;
            fixed (byte* basePointer = heap)
            {
                var valid = WriteAttrRaws(encoding, tags, tagCount, basePointer, attrs);
                code = NativeCoreFfi.unimetry_event_attr_set(attrs, valid, &slot);
            }

            if (code != NativeCoreFfi.Ok)
            {
                attrSetId = 0;
                return false;
            }

            lock (Gate)
            {
                registeredEventAttrVersion = version;
                registeredEventAttrSetId = slot;
            }

            lastEventAttrVersion = version;
            lastEventAttrSetId = slot;
            attrSetId = slot;
            return true;
        }

        private static void EmitEventCore(
            string name,
            ulong startUnixNano,
            ulong endUnixNano,
            uint severity,
            EventTag[] tags,
            int tagCount)
        {
            var encoding = Encoding.UTF8;
            var needed = MeasureUtf8Bytes(encoding, tags, tagCount);
            var heap = RentUtf8Scratch(needed);
            var attrs = stackalloc NativeCoreFfi.AttrRaw[tagCount == 0 ? 1 : tagCount];
            var record = new NativeCoreFfi.LogRecordRaw
            {
                TimestampUnixNanos = endUnixNano,
                Severity = severity,
            };
            fixed (byte* basePointer = heap)
            fixed (char* nameChars = name)
            {
                var valid = WriteAttrRaws(encoding, tags, tagCount, basePointer, attrs);
                NativeCoreFfi.unimetry_event_emit(
                    &record,
                    (ushort*)nameChars,
                    name.Length,
                    startUnixNano,
                    attrs,
                    valid);
            }
        }

        private static EventTag[] BuildEventTags(EventHandle handle, out int count)
        {
            // Duration is derived at OTLP encode time from start (body) and end (record timestamp).
            const int capacity = EventBuffer.MaxTags + EventAttributes.MaxCount + 4;
            var tags = eventTagScratch;
            if (tags == null || tags.Length < capacity)
            {
                tags = new EventTag[capacity];
                eventTagScratch = tags;
            }

            count = 0;
            if (!string.IsNullOrEmpty(handle.ExceptionType))
            {
                tags[count++] = EventTag.FromString("exception.type", handle.ExceptionType ?? string.Empty);
                tags[count++] = EventTag.FromString("exception.message", handle.ExceptionMessage ?? string.Empty);
                tags[count++] = EventTag.FromString("exception.stacktrace", handle.ExceptionStack ?? string.Empty);
                tags[count++] = EventTag.FromBool("exception.escaped", handle.ExceptionEscaped);
            }

            var tagCount = handle.TagCount;
            if (handle.Tags != null && tagCount > handle.Tags.Length)
            {
                tagCount = handle.Tags.Length;
            }

            for (var index = 0; index < tagCount && count < tags.Length; index++)
            {
                tags[count++] = handle.Tags[index];
            }

            count += EventAttributes.CopyMissing(tags, count, tags.Length - count);
            return tags;
        }

        private static void Record(
            string name,
            double value,
            string unit,
            uint kind,
            MetricAttribute[] attributes)
        {
            lock (Gate)
            {
                RecordCore(name, value, unit, kind, attributes);
            }
        }

        private static void RecordCore(string name, double value, string unit, uint kind, MetricAttribute[] attributes)
        {
            if (!active || string.IsNullOrEmpty(name))
            {
                return;
            }

            if (!TryGetInstrument(name, unit, kind, out var instrument))
            {
                return;
            }

            if (attributes == null || attributes.Length == 0)
            {
                if (!TryGetEmptySeries(instrument, out var series))
                {
                    return;
                }

                NativeCoreFfi.unimetry_metric_record(series, value);
                return;
            }

            if (TryGetAttributedSeries(instrument, attributes, out var cached))
            {
                NativeCoreFfi.unimetry_metric_record(cached, value);
                return;
            }

            var seriesId = ResolveAttributedSeries(instrument, attributes);
            if (seriesId != 0)
            {
                NativeCoreFfi.unimetry_metric_record(seriesId, value);
            }
        }

        private static uint RecordWithAttributes(uint instrument, double value, MetricAttribute[] attributes, bool register = false)
        {
            if (register)
            {
                return ResolveAttributedSeries(instrument, attributes);
            }

            if (TryGetAttributedSeries(instrument, attributes, out var cached))
            {
                NativeCoreFfi.unimetry_metric_record(cached, value);
                return cached;
            }

            var seriesId = ResolveAttributedSeries(instrument, attributes);
            if (seriesId != 0)
            {
                NativeCoreFfi.unimetry_metric_record(seriesId, value);
            }

            return seriesId;
        }

        // Caller must hold Gate.
        private static bool TryGetAttributedSeries(uint instrument, MetricAttribute[] attributes, out uint series)
        {
            var key = SeriesCacheKey(instrument, attributes);
            if (!AttributedSeries.TryGetValue(key, out var entry) || !AttributesMatch(entry.Attributes, attributes))
            {
                series = 0;
                return false;
            }

            series = entry.SeriesId;
            return true;
        }

        // Caller must hold Gate.
        private static uint ResolveAttributedSeries(uint instrument, MetricAttribute[] attributes)
        {
            var count = attributes.Length;
            if (count > 8)
            {
                count = 8;
            }

            var encoding = Encoding.UTF8;
            var tags = pointTagScratch;
            if (tags == null || tags.Length < count)
            {
                tags = new EventTag[Math.Max(count, EventAttributes.MaxCount)];
                pointTagScratch = tags;
            }

            for (var index = 0; index < count; index++)
            {
                tags[index] = attributes[index].Tag;
            }

            var needed = MeasureUtf8Bytes(encoding, tags, count);
            var heap = RentUtf8Scratch(needed);
            var attrs = stackalloc NativeCoreFfi.AttrRaw[count == 0 ? 1 : count];
            uint id = 0;
            fixed (byte* basePointer = heap)
            {
                var valid = WriteAttrRaws(encoding, tags, count, basePointer, attrs);
                if (NativeCoreFfi.unimetry_metric_series(instrument, attrs, valid, &id) != NativeCoreFfi.Ok)
                {
                    return 0;
                }
            }

            var key = SeriesCacheKey(instrument, attributes);
            if (!AttributedSeries.TryGetValue(key, out var existing) || AttributesMatch(existing.Attributes, attributes))
            {
                AttributedSeries[key] = new AttributedSeriesEntry(attributes, id);
            }

            return id;
        }

        private static ulong SeriesCacheKey(uint instrument, MetricAttribute[] attributes)
        {
            unchecked
            {
                var hash = 14695981039346656037UL ^ instrument;
                var count = attributes.Length > 8 ? 8 : attributes.Length;
                for (var index = 0; index < count; index++)
                {
                    var tag = attributes[index].Tag;
                    hash ^= (uint)(tag.Key == null ? 0 : tag.Key.GetHashCode());
                    hash *= 1099511628211UL;
                    hash ^= (uint)tag.Kind;
                    hash *= 1099511628211UL;
                    hash ^= (ulong)tag.Bits;
                    hash *= 1099511628211UL;
                    if (tag.Kind == EventTagKind.String && tag.Text != null)
                    {
                        hash ^= (uint)tag.Text.GetHashCode();
                        hash *= 1099511628211UL;
                    }
                }

                return hash;
            }
        }

        private static bool AttributesMatch(MetricAttribute[] left, MetricAttribute[] right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left == null || right == null)
            {
                return false;
            }

            var leftCount = left.Length > 8 ? 8 : left.Length;
            var rightCount = right.Length > 8 ? 8 : right.Length;
            if (leftCount != rightCount)
            {
                return false;
            }

            for (var index = 0; index < leftCount; index++)
            {
                var a = left[index].Tag;
                var b = right[index].Tag;
                if (a.Kind != b.Kind || a.Bits != b.Bits)
                {
                    return false;
                }

                if (!string.Equals(a.Key, b.Key, StringComparison.Ordinal))
                {
                    return false;
                }

                if (a.Kind == EventTagKind.String && !string.Equals(a.Text, b.Text, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private readonly struct AttributedSeriesEntry
        {
            internal readonly MetricAttribute[] Attributes;
            internal readonly uint SeriesId;

            internal AttributedSeriesEntry(MetricAttribute[] attributes, uint seriesId)
            {
                Attributes = attributes;
                SeriesId = seriesId;
            }
        }

        private static int MeasureUtf8Bytes(Encoding encoding, EventTag[] tags, int tagCount)
        {
            var needed = 0;
            for (var index = 0; index < tagCount; index++)
            {
                var tag = tags[index];
                needed += encoding.GetMaxByteCount(tag.Key == null ? 0 : tag.Key.Length);
                if (tag.Kind == EventTagKind.String)
                {
                    needed += encoding.GetMaxByteCount(tag.Text == null ? 0 : tag.Text.Length);
                }
            }

            return needed;
        }

        private static byte[] RentUtf8Scratch(int needed)
        {
            if (needed <= 0)
            {
                return Array.Empty<byte>();
            }

            var scratch = utf8Scratch;
            if (scratch == null || scratch.Length < needed)
            {
                scratch = new byte[Math.Max(needed, 1024)];
                utf8Scratch = scratch;
            }

            return scratch;
        }

        private static int WriteAttrRaws(
            Encoding encoding,
            EventTag[] tags,
            int tagCount,
            byte* basePointer,
            NativeCoreFfi.AttrRaw* attrs)
        {
            var used = 0;
            var valid = 0;
            for (var index = 0; index < tagCount; index++)
            {
                var tag = tags[index];
                if (string.IsNullOrEmpty(tag.Key))
                {
                    continue;
                }

                if (tag.Kind == EventTagKind.String && tag.Text == null)
                {
                    continue;
                }

                var item = new NativeCoreFfi.AttrRaw
                {
                    Kind = ToNativeAttrKind(tag.Kind),
                    Bits = unchecked((ulong)tag.Bits),
                    Key = basePointer + used,
                };
                item.KeyLen = (uint)EncodeUtf8(encoding, tag.Key, basePointer + used);
                used += (int)item.KeyLen;
                if (tag.Kind == EventTagKind.String)
                {
                    item.Text = basePointer + used;
                    item.TextLen = (uint)EncodeUtf8(encoding, tag.Text, basePointer + used);
                    used += (int)item.TextLen;
                    item.Bits = 0;
                }

                attrs[valid++] = item;
            }

            return valid;
        }

        private static int EncodeUtf8(Encoding encoding, string text, byte* destination)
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

        private static uint ToNativeAttrKind(EventTagKind kind)
        {
            switch (kind)
            {
                case EventTagKind.Bool:
                    return 3u;
                case EventTagKind.Int:
                case EventTagKind.Long:
                    return 1u;
                case EventTagKind.Double:
                    return 2u;
                default:
                    return 0u;
            }
        }

        private static bool TryGetInstrument(string name, string unit, uint kind, out uint instrument)
        {
            var key = new InstrumentLookup(kind, unit ?? string.Empty, name);
            lock (Gate)
            {
                if (Instruments.TryGetValue(key, out instrument))
                {
                    return true;
                }
            }

            if (!TryRegisterInstrument(name, unit, kind, out instrument))
            {
                return false;
            }

            lock (Gate)
            {
                Instruments[key] = instrument;
            }

            return true;
        }

        private readonly struct InstrumentLookup : IEquatable<InstrumentLookup>
        {
            private readonly uint kind;
            private readonly string unit;
            private readonly string name;

            public InstrumentLookup(uint kind, string unit, string name)
            {
                this.kind = kind;
                this.unit = unit;
                this.name = name;
            }

            public bool Equals(InstrumentLookup other)
            {
                return kind == other.kind
                    && string.Equals(unit, other.unit, StringComparison.Ordinal)
                    && string.Equals(name, other.name, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is InstrumentLookup other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = (int)kind;
                    hash = (hash * 397) ^ (unit == null ? 0 : unit.GetHashCode());
                    hash = (hash * 397) ^ (name == null ? 0 : name.GetHashCode());
                    return hash;
                }
            }
        }

        private static bool TryRegisterInstrument(string name, string unit, uint kind, out uint instrument)
        {
            var nameBytes = Encoding.UTF8.GetBytes(name);
            var unitBytes = Encoding.UTF8.GetBytes(unit ?? string.Empty);
            uint slot = 0;
            int code;
            fixed (byte* namePtr = nameBytes)
            fixed (byte* unitPtr = unitBytes)
            {
                code = NativeCoreFfi.unimetry_metric_instrument(
                    namePtr, nameBytes.Length, unitPtr, unitBytes.Length, kind, &slot);
            }
            instrument = code == NativeCoreFfi.Ok ? slot : 0;
            return code == NativeCoreFfi.Ok;
        }

        private static bool TryGetEmptySeries(uint instrument, out uint series)
        {
            lock (Gate)
            {
                if (EmptySeries.TryGetValue(instrument, out series))
                {
                    return true;
                }
            }

            uint slot = 0;
            var code = NativeCoreFfi.unimetry_metric_series(instrument, null, 0, &slot);
            if (code != NativeCoreFfi.Ok)
            {
                series = 0;
                return false;
            }

            lock (Gate)
            {
                EmptySeries[instrument] = slot;
            }

            series = slot;
            return true;
        }

        private static bool TryRegisterSpanName(string name, out uint nameId)
        {
            lock (Gate)
            {
                if (SpanNames.TryGetValue(name, out nameId))
                {
                    return true;
                }
            }

            var bytes = Encoding.UTF8.GetBytes(name);
            uint slot = 0;
            int code;
            fixed (byte* pointer = bytes)
            {
                code = NativeCoreFfi.unimetry_span_register(pointer, bytes.Length, &slot);
            }

            if (code != NativeCoreFfi.Ok)
            {
                nameId = 0;
                return false;
            }

            lock (Gate)
            {
                SpanNames[name] = slot;
            }

            nameId = slot;
            return true;
        }

    }
}
