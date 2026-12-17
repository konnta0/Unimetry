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
        private static readonly Dictionary<string, uint> Instruments = new Dictionary<string, uint>(64);
        private static readonly Dictionary<uint, uint> EmptySeries = new Dictionary<uint, uint>(64);
        private static readonly Dictionary<string, uint> SpanNames = new Dictionary<string, uint>(64);
        private static volatile bool active;
        private static long metricEpoch;

        internal static bool IsActive
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => active;
        }

        internal static void Activate()
        {
            lock (Gate)
            {
                if (active)
                {
                    return;
                }

                Instruments.Clear();
                EmptySeries.Clear();
                SpanNames.Clear();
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
                SpanNames.Clear();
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

        internal static bool TryStartSpan(
            string name,
            string parentTraceId,
            string parentSpanId,
            bool remote,
            out ulong handle,
            out string traceId,
            out string spanId,
            out string resolvedParentSpanId,
            out long startUnixNano)
        {
            handle = 0;
            traceId = string.Empty;
            spanId = string.Empty;
            resolvedParentSpanId = string.Empty;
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
            if (TryParseTraceId(parentTraceId, out var high, out var low) &&
                TryParseSpanId(parentSpanId, out var parentId))
            {
                parent.TraceHigh = high;
                parent.TraceLow = low;
                parent.SpanId = parentId;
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
            traceId = FormatTraceId(started.TraceHigh, started.TraceLow);
            spanId = FormatSpanId(started.SpanId);
            if (started.ParentSpanId != 0)
            {
                resolvedParentSpanId = FormatSpanId(started.ParentSpanId);
            }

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

            var tags = BuildPointTags(out var tagCount);
            EmitEventCore(name, (ulong)unixNano, (ulong)unixNano, (uint)severity, tags, tagCount);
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

            var heap = needed == 0 ? Array.Empty<byte>() : new byte[needed];
            var attrs = stackalloc NativeCoreFfi.AttrRaw[tagCount == 0 ? 1 : tagCount];
            var record = new NativeCoreFfi.LogRecordRaw
            {
                TimestampUnixNanos = endUnixNano,
                Severity = severity,
            };
            fixed (byte* basePointer = heap)
            fixed (char* nameChars = name)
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
            var capacity = EventBuffer.MaxTags + EventAttributes.MaxCount + 4;
            var tags = new EventTag[capacity];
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

        private static EventTag[] BuildPointTags(out int count)
        {
            var tags = new EventTag[EventAttributes.MaxCount];
            count = EventAttributes.CopyMissing(tags, 0, tags.Length);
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

            RecordWithAttributes(instrument, value, attributes);
        }

        private static uint RecordWithAttributes(uint instrument, double value, MetricAttribute[] attributes, bool register = false)
        {
            var count = attributes.Length;
            if (count > 8)
            {
                count = 8;
            }

            var encoding = Encoding.UTF8;
            var needed = 0;
            for (var index = 0; index < count; index++)
            {
                var tag = attributes[index].Tag;
                needed += encoding.GetMaxByteCount(tag.Key == null ? 0 : tag.Key.Length);
                if (tag.Kind == EventTagKind.String)
                {
                    needed += encoding.GetMaxByteCount(tag.Text == null ? 0 : tag.Text.Length);
                }
            }

            var heap = needed == 0 ? Array.Empty<byte>() : new byte[needed];
            var attrs = stackalloc NativeCoreFfi.AttrRaw[count == 0 ? 1 : count];
            fixed (byte* basePointer = heap)
            {
                var used = 0;
                var valid = 0;
                for (var index = 0; index < count; index++)
                {
                    var tag = attributes[index].Tag;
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

                if (register)
                {
                    uint id = 0;
                    return NativeCoreFfi.unimetry_metric_series(instrument, attrs, valid, &id) == NativeCoreFfi.Ok ? id : 0;
                }
                NativeCoreFfi.unimetry_metric_record_attrs(instrument, value, attrs, valid);
                return 0;
            }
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
            var key = kind.ToString() + "\n" + (unit ?? string.Empty) + "\n" + name;
            lock (Gate)
            {
                if (Instruments.TryGetValue(key, out instrument))
                {
                    return true;
                }
            }

            if (!TryRegisterInstrument(name, unit, kind, out instrument)) return false;
            lock (Gate)
            {
                Instruments[key] = instrument;
            }
            return true;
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

        private static bool TryParseTraceId(string hex, out ulong high, out ulong low)
        {
            high = 0;
            low = 0;
            if (string.IsNullOrEmpty(hex) || hex.Length != 32)
            {
                return false;
            }

            return TryParseULongHex(hex, 0, 16, out high) && TryParseULongHex(hex, 16, 16, out low);
        }

        private static bool TryParseSpanId(string hex, out ulong spanId)
        {
            spanId = 0;
            if (string.IsNullOrEmpty(hex) || hex.Length != 16)
            {
                return false;
            }

            return TryParseULongHex(hex, 0, 16, out spanId);
        }

        private static bool TryParseULongHex(string hex, int start, int length, out ulong value)
        {
            value = 0;
            for (var index = 0; index < length; index++)
            {
                var digit = HexValue(hex[start + index]);
                if (digit < 0)
                {
                    value = 0;
                    return false;
                }

                value = (value << 4) | (uint)digit;
            }

            return true;
        }

        private static int HexValue(char character)
        {
            if (character >= '0' && character <= '9')
            {
                return character - '0';
            }

            if (character >= 'a' && character <= 'f')
            {
                return character - 'a' + 10;
            }

            if (character >= 'A' && character <= 'F')
            {
                return character - 'A' + 10;
            }

            return -1;
        }

        private static string FormatTraceId(ulong high, ulong low)
        {
            return high.ToString("x16") + low.ToString("x16");
        }

        private static string FormatSpanId(ulong spanId)
        {
            return spanId.ToString("x16");
        }
    }
}
