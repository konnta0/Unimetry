using System;
using Unimetry.Internal;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Maps the public <see cref="MetricAttribute"/> type to the native core's attribute type.
    /// The shipping runtime does not use it.
    /// </summary>
    public static class NativeMetricAdapter
    {
        private const int MaxAttributes = 64;

        [ThreadStatic]
        private static NativeAttr[] scratch;

        /// <summary>Converts one attribute.</summary>
        /// <param name="attribute">Attribute to convert.</param>
        /// <returns>The native attribute.</returns>
        public static NativeAttr ToNative(in MetricAttribute attribute)
        {
            var tag = attribute.Tag;
            switch (tag.Kind)
            {
                case EventTagKind.String:
                    return new NativeAttr(tag.Key, tag.Text);
                case EventTagKind.Bool:
                    return new NativeAttr(tag.Key, tag.Bits != 0);
                case EventTagKind.Double:
                    return new NativeAttr(tag.Key, tag.ReadDouble());
                default:
                    return new NativeAttr(tag.Key, tag.Bits);
            }
        }

        /// <summary>
        /// Records through the native core without allocating, using a per-thread scratch array.
        /// </summary>
        /// <param name="instrument">Instrument id.</param>
        /// <param name="value">Value to record.</param>
        /// <param name="attributes">Attributes.</param>
        /// <returns>A status code.</returns>
        public static int Record(uint instrument, double value, ReadOnlySpan<MetricAttribute> attributes)
        {
            if (attributes.Length > MaxAttributes)
            {
                return NativeCoreProbe.ErrArgument;
            }

            var buffer = scratch ?? (scratch = new NativeAttr[MaxAttributes]);
            for (var index = 0; index < attributes.Length; index++)
            {
                buffer[index] = ToNative(in attributes[index]);
            }

            return NativeTelemetry.RecordWithAttributes(instrument, value, new ReadOnlySpan<NativeAttr>(buffer, 0, attributes.Length));
        }
    }

    /// <summary>
    /// Forwards Unity log entries to the native log queue. Capturing stays in C#; only the copy is native.
    /// </summary>
    public static class NativeLogForwarder
    {
        /// <summary>
        /// A writer that queues each entry in the native core with the current span context.
        /// Pass it where an <see cref="UnimetryLogWriter"/> is accepted.
        /// </summary>
        /// <param name="entry">Entry to forward.</param>
        public static void Write(in UnimetryLogEntry entry)
        {
            NativeTraceContext.TryGetCurrent(out var context);
            var timestamp = entry.StartUnixNano != 0 ? entry.StartUnixNano : entry.EndUnixNano;
            NativeTelemetry.EmitLog((uint)entry.Severity, timestamp, in context, entry.Message);
        }

        /// <summary>Creates the delegate for <see cref="Write"/>.</summary>
        /// <returns>A writer.</returns>
        public static UnimetryLogWriter CreateWriter()
        {
            return Write;
        }
    }
}
