using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Threading;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// A span started through <see cref="NativeTraceContext"/>. Ending it is safe to repeat and safe from any thread.
    /// </summary>
    public readonly struct NativeSpan : IDisposable
    {
        private readonly ulong handle;
        private readonly NativeTraceContext.Frame frame;

        internal NativeSpan(ulong handle, NativeTraceContext.Frame frame, NativeSpanContext context, ulong parentSpanId, bool recorded)
        {
            this.handle = handle;
            this.frame = frame;
            Context = context;
            ParentSpanId = parentSpanId;
            Recorded = recorded;
        }

        /// <summary>Context of the span. Valid even when the span is not recorded.</summary>
        public NativeSpanContext Context { get; }

        /// <summary>Span id of the parent, or zero.</summary>
        public ulong ParentSpanId { get; }

        /// <summary>Whether the span is recorded.</summary>
        public bool Recorded { get; }

        /// <summary>Gets whether the span could be started.</summary>
        public bool IsValid
        {
            get { return frame != null; }
        }

        /// <summary>Marks the span as failed.</summary>
        public void SetError()
        {
            if (Recorded)
            {
                NativeTelemetry.SetSpanStatus(handle, 2);
            }
        }

        /// <summary>Ends the span and restores the previous context of the current flow.</summary>
        public void End()
        {
            NativeTraceContext.Complete(in this);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            End();
        }

        internal ulong Handle
        {
            get { return handle; }
        }

        internal NativeTraceContext.Frame Frame
        {
            get { return frame; }
        }
    }

    /// <summary>
    /// How ambient context is stored for a span.
    /// </summary>
    public enum AmbientFlow
    {
        /// <summary>
        /// Thread-static stack only. Synchronous nesting is allocation-free after the first frame is pooled.
        /// Does not follow <c>await</c> unless <see cref="NativeTraceContext.PublishAsync"/> was called, or a parent
        /// already lived in <see cref="AsyncLocal{T}"/>.
        /// </summary>
        Sync = 0,

        /// <summary>
        /// Also writes <see cref="AsyncLocal{T}"/> so the context follows <c>await</c>. Allocates an execution-context
        /// frame on each start and end.
        /// </summary>
        Async = 1,
    }

    /// <summary>
    /// Ambient trace context for the native core. Synchronous nesting uses a thread-static stack and a per-thread
    /// frame pool so the steady hot path allocates nothing. <see cref="AsyncLocal{T}"/> is written only for
    /// <see cref="AmbientFlow.Async"/>, after <see cref="PublishAsync"/>, or when continuing a flow that already
    /// crossed an <c>await</c>. Code that cannot afford ambient cost passes a <see cref="NativeSpanContext"/> to
    /// <see cref="NativeTelemetry.StartSpan(uint, in NativeSpanContext, out NativeSpanStart)"/> instead.
    /// </summary>
    public static class NativeTraceContext
    {
        private const string OverflowName = "(overflow)";
        private const int MaxPooledFrames = 64;

        private static readonly AsyncLocal<Frame> Slot = new AsyncLocal<Frame>();
        private static readonly AsyncLocal<NativeSpanContext> AsyncTip = new AsyncLocal<NativeSpanContext>();
        private static readonly ConcurrentDictionary<string, uint> Names = new ConcurrentDictionary<string, uint>(StringComparer.Ordinal);
        private static volatile uint overflowId;

        [ThreadStatic]
        private static Frame syncCurrent;

        [ThreadStatic]
        private static Frame framePool;

        [ThreadStatic]
        private static int framePoolCount;

        /// <summary>Gets the context of the innermost span in the current flow.</summary>
        /// <param name="context">Receives the context.</param>
        /// <returns>Whether a span is active.</returns>
        public static bool TryGetCurrent(out NativeSpanContext context)
        {
            var current = CurrentFrame();
            if (current == null)
            {
                context = default;
                return false;
            }

            context = current.Context;
            return true;
        }

        /// <summary>
        /// Publishes the thread-static tip into <see cref="AsyncLocal{T}"/> so it follows the next <c>await</c>.
        /// No-op when there is no ambient span on this thread.
        /// </summary>
        public static void PublishAsync()
        {
            var tip = syncCurrent;
            if (tip == null)
            {
                return;
            }

            if (!tip.LinkedAsync)
            {
                tip.PreviousAsync = Slot.Value;
                tip.LinkedAsync = true;
            }

            Slot.Value = tip;
            AsyncTip.Value = tip.Context;
        }

        /// <summary>Resolves a span name to an id. Allocates only the first time a name is seen.</summary>
        /// <param name="name">Span name.</param>
        /// <returns>The id. A reserved overflow id when the name table is full.</returns>
        public static uint NameId(string name)
        {
            if (name != null && Names.TryGetValue(name, out var known))
            {
                return known;
            }

            return RegisterName(name);
        }

        /// <summary>Starts a span under the current context with <see cref="AmbientFlow.Sync"/>.</summary>
        /// <param name="name">Span name.</param>
        /// <returns>The span. Dispose it to end it.</returns>
        public static NativeSpan Start(string name)
        {
            return Start(NameId(name), AmbientFlow.Sync);
        }

        /// <summary>Starts a span under the current context with the given flow.</summary>
        /// <param name="name">Span name.</param>
        /// <param name="flow">Whether the span must follow <c>await</c>.</param>
        /// <returns>The span. Dispose it to end it.</returns>
        public static NativeSpan Start(string name, AmbientFlow flow)
        {
            return Start(NameId(name), flow);
        }

        /// <summary>Starts a span under the current context with <see cref="AmbientFlow.Sync"/>.</summary>
        /// <param name="nameId">Id from <see cref="NameId"/>.</param>
        /// <returns>The span. Dispose it to end it.</returns>
        public static NativeSpan Start(uint nameId)
        {
            return Start(nameId, AmbientFlow.Sync);
        }

        /// <summary>Starts a span under the current context with the given flow.</summary>
        /// <param name="nameId">Id from <see cref="NameId"/>.</param>
        /// <param name="flow">Whether the span must follow <c>await</c>.</param>
        /// <returns>The span. Dispose it to end it.</returns>
        public static NativeSpan Start(uint nameId, AmbientFlow flow)
        {
            var previousSync = syncCurrent;
            var previousAsync = Slot.Value;
            NativeSpanContext parentContext = default;
            var hasParent = false;
            if (previousSync != null)
            {
                parentContext = previousSync.Context;
                hasParent = true;
            }
            else if (previousAsync != null)
            {
                parentContext = previousAsync.Context;
                hasParent = true;
            }
            else
            {
                var tip = AsyncTip.Value;
                if (tip.IsValid)
                {
                    parentContext = tip;
                    hasParent = true;
                }
            }

            NativeSpanStart started;
            var code = hasParent
                ? NativeTelemetry.StartSpan(nameId, in parentContext, out started)
                : NativeTelemetry.StartSpan(nameId, out started);
            if (code != 0)
            {
                return default;
            }

            // Continue an async flow automatically: after await, sync is empty and Slot still holds the parent.
            var linkAsync = flow == AmbientFlow.Async || previousAsync != null || AsyncTip.Value.IsValid;
            var frame = RentFrame();
            frame.Context = started.Context;
            frame.PreviousSync = previousSync;
            frame.PreviousAsync = previousAsync;
            frame.LinkedAsync = linkAsync;
            syncCurrent = frame;
            if (linkAsync)
            {
                Slot.Value = frame;
                AsyncTip.Value = started.Context;
            }

            return new NativeSpan(started.Handle, frame, started.Context, started.ParentSpanId, started.Recorded);
        }

        /// <summary>Ends a span. Used by <see cref="NativeSpan.End"/>.</summary>
        /// <param name="span">Span to end.</param>
        internal static void Complete(in NativeSpan span)
        {
            var frame = span.Frame;
            if (frame == null)
            {
                return;
            }

            if (ReferenceEquals(syncCurrent, frame))
            {
                syncCurrent = frame.PreviousSync;
            }

            if (frame.LinkedAsync && ReferenceEquals(Slot.Value, frame))
            {
                Slot.Value = frame.PreviousAsync;
                AsyncTip.Value = frame.PreviousAsync != null ? frame.PreviousAsync.Context : default;
            }

            ReturnFrame(frame);
            NativeTelemetry.EndSpan(span.Handle);
        }

        /// <summary>Clears the context of the current flow on this thread and in <see cref="AsyncLocal{T}"/>.</summary>
        public static void Clear()
        {
            syncCurrent = null;
            Slot.Value = null;
            AsyncTip.Value = default;
        }

        /// <summary>Forgets the cached name ids. Called when the native core starts or stops.</summary>
        internal static void ResetNames()
        {
            Names.Clear();
            overflowId = 0;
        }

        /// <summary>Sets the remote parent from a W3C <c>traceparent</c> header.</summary>
        /// <param name="header">Header value.</param>
        /// <returns>Whether the header was valid.</returns>
        public static bool ExtractTraceParent(string header)
        {
            if (header == null)
            {
                return false;
            }

            var text = header.AsSpan().Trim();
            if (text.Length != 55 || text[2] != '-' || text[35] != '-' || text[52] != '-')
            {
                return false;
            }

            if (text[0] != '0' || text[1] != '0')
            {
                return false;
            }

            const NumberStyles Hex = NumberStyles.AllowHexSpecifier;
            if (!ulong.TryParse(text.Slice(3, 16), Hex, CultureInfo.InvariantCulture, out var high)
                || !ulong.TryParse(text.Slice(19, 16), Hex, CultureInfo.InvariantCulture, out var low)
                || !ulong.TryParse(text.Slice(36, 16), Hex, CultureInfo.InvariantCulture, out var span)
                || !byte.TryParse(text.Slice(53, 2), Hex, CultureInfo.InvariantCulture, out var flags))
            {
                return false;
            }

            if ((high | low) == 0 || span == 0)
            {
                return false;
            }

            var frame = RentFrame();
            frame.Context = new NativeSpanContext
            {
                TraceHigh = high,
                TraceLow = low,
                SpanId = span,
                Sampled = (flags & 1) != 0,
                Remote = true,
            };
            frame.PreviousSync = null;
            frame.PreviousAsync = null;
            // Remote parents often feed an async entry; keep both so either path can see them.
            frame.LinkedAsync = true;
            syncCurrent = frame;
            Slot.Value = frame;
            AsyncTip.Value = frame.Context;
            return true;
        }

        /// <summary>Formats a context as a W3C <c>traceparent</c> header. Allocates.</summary>
        /// <param name="context">Context to format.</param>
        /// <returns>The header, or an empty string when the context is invalid.</returns>
        public static string FormatTraceParent(in NativeSpanContext context)
        {
            if (!context.IsValid)
            {
                return string.Empty;
            }

            return "00-" + context.TraceIdHex + "-" + context.SpanIdHex + (context.Sampled ? "-01" : "-00");
        }

        private static Frame CurrentFrame()
        {
            return syncCurrent ?? Slot.Value;
        }

        private static Frame RentFrame()
        {
            var head = framePool;
            if (head == null)
            {
                return new Frame();
            }

            framePool = head.PreviousSync;
            framePoolCount--;
            head.PreviousSync = null;
            head.PreviousAsync = null;
            head.LinkedAsync = false;
            head.Context = default;
            return head;
        }

        private static void ReturnFrame(Frame frame)
        {
            frame.Context = default;
            frame.PreviousAsync = null;
            frame.LinkedAsync = false;
            if (framePoolCount >= MaxPooledFrames)
            {
                frame.PreviousSync = null;
                return;
            }

            frame.PreviousSync = framePool;
            framePool = frame;
            framePoolCount++;
        }

        private static uint RegisterName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return ResolveOverflow();
            }

            // The first name registered after a start is the overflow name, so a full table can still be answered.
            ResolveOverflow();
            if (NativeTelemetry.RegisterSpanName(name, out var id) == 0)
            {
                Names[name] = id;
                return id;
            }

            return ResolveOverflow();
        }

        private static uint ResolveOverflow()
        {
            var id = overflowId;
            if (id != 0)
            {
                return id;
            }

            if (NativeTelemetry.RegisterSpanName(OverflowName, out id) == 0)
            {
                overflowId = id;
            }

            return id;
        }

        internal sealed class Frame
        {
            public NativeSpanContext Context;
            public Frame PreviousSync;
            public Frame PreviousAsync;
            public bool LinkedAsync;
        }
    }
}
