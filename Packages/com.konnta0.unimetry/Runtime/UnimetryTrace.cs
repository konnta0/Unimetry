using System;
using System.Threading;
using Unimetry.Internal;

namespace Unimetry
{
    /// <summary>
    /// W3C trace context and gameplay spans exported as OpenTelemetry traces.
    /// </summary>
    public static class UnimetryTrace
    {
        /// <summary>
        /// Starts a gameplay span. Completing the returned object exports it through Native Core
        /// when Unimetry is initialized. Before initialization the span is local-only (not exported);
        /// a later child started after initialization does not parent to that local span.
        /// Synchronous nesting uses a thread-static stack (allocation-free after warm-up).
        /// </summary>
        /// <param name="name">Span name, for example <c>match.load</c>.</param>
        /// <returns>A span that ends when disposed.</returns>
        public static UnimetrySpan Start(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return UnimetrySpan.Inactive;
            }

            return TraceContext.Start(name);
        }

        /// <summary>
        /// Starts a span without reading or writing ambient context.
        /// Prefer <see cref="Start"/> for ordinary nesting; use this on hot paths that pass parents explicitly.
        /// </summary>
        /// <param name="name">Span name, for example <c>match.load</c>.</param>
        /// <returns>A span that ends when disposed.</returns>
        public static UnimetrySpan StartExplicit(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return UnimetrySpan.Inactive;
            }

            return TraceContext.StartExplicit(name, 0, 0, 0, remote: false);
        }

        /// <summary>
        /// Starts a span linked to <paramref name="parent"/> without ambient stack push/pop.
        /// A null, inactive, or empty parent starts a new root (same as <see cref="StartExplicit(string)"/>).
        /// </summary>
        /// <param name="name">Span name, for example <c>asset.load</c>.</param>
        /// <param name="parent">Parent span from a prior <see cref="Start"/> or <see cref="StartExplicit(string)"/> call.</param>
        /// <returns>A span that ends when disposed.</returns>
        public static UnimetrySpan StartExplicit(string name, UnimetrySpan parent)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return UnimetrySpan.Inactive;
            }

            if (parent == null || ReferenceEquals(parent, UnimetrySpan.Inactive) || parent.SpanIdValue == 0)
            {
                return TraceContext.StartExplicit(name, 0, 0, 0, remote: false);
            }

            return TraceContext.StartExplicit(
                name,
                parent.TraceHigh,
                parent.TraceLow,
                parent.SpanIdValue,
                remote: false);
        }

        /// <summary>
        /// Starts a span with the given W3C <c>traceparent</c> as its remote parent,
        /// independently of the current ambient context.
        /// An empty or invalid header starts a new root.
        /// </summary>
        /// <param name="name">Span name.</param>
        /// <param name="traceParent">The incoming header value.</param>
        /// <returns>A span that ends when disposed.</returns>
        public static UnimetrySpan StartExplicit(string name, string traceParent)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return UnimetrySpan.Inactive;
            }

            if (!TraceContext.TryParseTraceParentBinary(traceParent, out var high, out var low, out var spanId))
            {
                return TraceContext.StartExplicit(name, 0, 0, 0, remote: false);
            }

            return TraceContext.StartExplicit(name, high, low, spanId, remote: true);
        }

        /// <summary>
        /// Makes the incoming W3C <c>traceparent</c> the ambient parent until the returned scope is disposed.
        /// The context flows across awaits. An empty or invalid header leaves the current context intact.
        /// </summary>
        /// <param name="header">The incoming header value.</param>
        /// <returns>A scope to dispose after handling the incoming operation.</returns>
        public static IDisposable ExtractTraceParentScope(string header)
        {
            return TraceContext.ExtractTraceParentScope(header);
        }

        /// <summary>
        /// Stores a W3C <c>traceparent</c> value as the current parent context.
        /// </summary>
        /// <param name="header">A header such as <c>00-{trace}-{span}-01</c>.</param>
        /// <returns><c>true</c> when the header is accepted.</returns>
        [Obsolete("Use ExtractTraceParentScope(header) or StartExplicit(name, traceParent).")]
        public static bool ExtractTraceParent(string header)
        {
            return TraceContext.ExtractTraceParent(header);
        }

        /// <summary>
        /// Formats a W3C <c>traceparent</c> header from an active span.
        /// Returns an empty string when the span has no trace.
        /// </summary>
        /// <param name="span">Span whose identifiers are written into the header.</param>
        /// <returns>A value such as <c>00-{trace}-{span}-01</c>, or empty.</returns>
        public static string FormatTraceParent(UnimetrySpan span)
        {
            if (span == null || span.SpanIdValue == 0)
            {
                return string.Empty;
            }

            return string.Concat("00-", span.TraceId, "-", span.SpanId, "-01");
        }

        /// <summary>
        /// Sets baggage copied onto later span attributes. An empty value removes the key.
        /// At most eight entries are kept. This is not written to resource attributes.
        /// </summary>
        /// <param name="key">Baggage key, for example <c>user.id</c> or <c>session.id</c>.</param>
        /// <param name="value">Baggage value.</param>
        public static void SetBaggage(string key, string value)
        {
            TraceContext.SetBaggage(key, value);
        }
    }

    /// <summary>
    /// A gameplay span started by <see cref="UnimetryTrace.Start"/>.
    /// </summary>
    public sealed class UnimetrySpan : IDisposable
    {
        private long startUnixNano;
        private int disposed;
        private ulong traceHigh;
        private ulong traceLow;
        private ulong spanId;
        private ulong parentSpanId;
        private string cachedTraceId;
        private string cachedSpanId;
        private string cachedParentSpanId;
        private ResourceSnapshot resource;
        private ulong nativeHandle;
        private TraceContext.Frame ambientFrame;
        private UnimetrySpan poolNext;

        internal UnimetrySpan(
            string name,
            ulong traceHigh,
            ulong traceLow,
            ulong spanId,
            ulong parentSpanId,
            long startUnixNano,
            ResourceSnapshot resource,
            ulong nativeHandle,
            TraceContext.Frame ambientFrame)
        {
            Reset(name, traceHigh, traceLow, spanId, parentSpanId, startUnixNano, resource, nativeHandle, ambientFrame);
        }

        /// <summary>Legacy constructor kept for Inactive.</summary>
        private UnimetrySpan()
        {
            Name = string.Empty;
        }

        internal static UnimetrySpan Inactive { get; } = new UnimetrySpan();

        internal ulong NativeHandle => nativeHandle;

        internal ulong TraceHigh => traceHigh;

        internal ulong TraceLow => traceLow;

        internal ulong SpanIdValue => spanId;

        internal TraceContext.Frame AmbientFrame => ambientFrame;

        internal UnimetrySpan PoolNext => poolNext;

        /// <summary>Span name.</summary>
        public string Name { get; private set; }

        /// <summary>Hex-encoded 32-character trace identifier. Formatted on first access.</summary>
        public string TraceId
        {
            get
            {
                if (cachedTraceId != null)
                {
                    return cachedTraceId;
                }

                if ((traceHigh | traceLow) == 0)
                {
                    return string.Empty;
                }

                cachedTraceId = TraceContext.FormatTraceId(traceHigh, traceLow);
                return cachedTraceId;
            }
        }

        /// <summary>Hex-encoded 16-character span identifier. Formatted on first access.</summary>
        public string SpanId
        {
            get
            {
                if (cachedSpanId != null)
                {
                    return cachedSpanId;
                }

                if (spanId == 0)
                {
                    return string.Empty;
                }

                cachedSpanId = TraceContext.FormatSpanId(spanId);
                return cachedSpanId;
            }
        }

        /// <summary>Parent span identifier. Empty when this span starts a new trace. Formatted on first access.</summary>
        public string ParentSpanId
        {
            get
            {
                if (cachedParentSpanId != null)
                {
                    return cachedParentSpanId;
                }

                if (parentSpanId == 0)
                {
                    return string.Empty;
                }

                cachedParentSpanId = TraceContext.FormatSpanId(parentSpanId);
                return cachedParentSpanId;
            }
        }

        internal long StartUnixNano => startUnixNano;

        internal ResourceSnapshot Resource => resource;

        internal void Reset(
            string name,
            ulong newTraceHigh,
            ulong newTraceLow,
            ulong newSpanId,
            ulong newParentSpanId,
            long newStartUnixNano,
            ResourceSnapshot newResource,
            ulong newNativeHandle,
            TraceContext.Frame frame)
        {
            Name = name ?? string.Empty;
            traceHigh = newTraceHigh;
            traceLow = newTraceLow;
            spanId = newSpanId;
            parentSpanId = newParentSpanId;
            startUnixNano = newStartUnixNano;
            resource = newResource;
            nativeHandle = newNativeHandle;
            ambientFrame = frame;
            cachedTraceId = null;
            cachedSpanId = null;
            cachedParentSpanId = null;
            poolNext = null;
            Volatile.Write(ref disposed, 0);
        }

        internal void ClearAmbientFrame()
        {
            ambientFrame = null;
        }

        internal void PrepareForPool(UnimetrySpan next)
        {
            Name = string.Empty;
            traceHigh = 0;
            traceLow = 0;
            spanId = 0;
            parentSpanId = 0;
            startUnixNano = 0;
            resource = null;
            nativeHandle = 0;
            ambientFrame = null;
            cachedTraceId = null;
            cachedSpanId = null;
            cachedParentSpanId = null;
            poolNext = next;
            Volatile.Write(ref disposed, 1);
        }

        /// <summary>Ends the span and queues it for export.</summary>
        public void Dispose()
        {
            if (ReferenceEquals(this, Inactive))
            {
                return;
            }

            if (Interlocked.Exchange(ref disposed, 1) != 0)
            {
                return;
            }

            TraceContext.Complete(this);
        }
    }
}
