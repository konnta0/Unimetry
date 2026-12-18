using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Unimetry.Internal
{
    /// <summary>
    /// Ambient W3C trace context for gameplay spans.
    /// Default nesting uses a thread-static stack and frame pool (no <see cref="AsyncLocal{T}"/>).
    /// </summary>
    internal static class TraceContext
    {
        private const int MaxBaggage = 8;
        private const int MaxBaggageKeyLength = 64;
        private const int MaxBaggageValueLength = 128;
        private const int MaxPooledFrames = 64;
        private const int MaxPooledSpans = 64;

        private static readonly AsyncLocal<Frame> AsyncSlot = new AsyncLocal<Frame>();
        private static readonly object BaggageGate = new object();
        private static readonly List<KeyValuePair<string, string>> BaggageItems = new List<KeyValuePair<string, string>>(MaxBaggage);
        private static Func<ResourceSnapshot> resourceProvider;
        private static volatile bool recording;

        [ThreadStatic]
        private static Frame syncCurrent;

        [ThreadStatic]
        private static Frame framePool;

        [ThreadStatic]
        private static int framePoolCount;

        [ThreadStatic]
        private static UnimetrySpan spanPool;

        [ThreadStatic]
        private static int spanPoolCount;

        /// <summary>
        /// Enables Native Core span export. Call after the native host is initialized.
        /// </summary>
        public static void Configure(Func<ResourceSnapshot> provider = null)
        {
            resourceProvider = provider;
            recording = true;
            NativeRecordBridge.Activate();
        }

        public static void Clear()
        {
            syncCurrent = null;
            AsyncSlot.Value = null;
            resourceProvider = null;
            lock (BaggageGate)
            {
                if (recording)
                {
                    for (var index = 0; index < BaggageItems.Count; index++)
                    {
                        PushNativeBaggage(BaggageItems[index].Key, string.Empty);
                    }
                }

                BaggageItems.Clear();
            }

            recording = false;
        }

        public static bool ExtractTraceParent(string header)
        {
            if (!TryParseTraceParentBinary(header, out var high, out var low, out var spanId))
            {
                return false;
            }

            var frame = CreateRemoteFrame(high, low, spanId);
            syncCurrent = frame;
            AsyncSlot.Value = frame;
            return true;
        }

        public static IDisposable ExtractTraceParentScope(string header)
        {
            if (!TryParseTraceParentBinary(header, out var high, out var low, out var spanId))
            {
                return ExtractScope.Empty;
            }

            var frame = CreateRemoteFrame(high, low, spanId);
            frame.Scoped = true;
            frame.PreviousAsync = ActiveAsyncFrame(AsyncSlot.Value);
            AsyncSlot.Value = frame;
            return new ExtractScope(frame);
        }

        private static Frame CreateRemoteFrame(ulong high, ulong low, ulong spanId)
        {
            return new Frame
            {
                TraceHigh = high,
                TraceLow = low,
                SpanId = spanId,
                Remote = true,
                LinkedAsync = true,
            };
        }

        public static void SetBaggage(string key, string value)
        {
            key = SanitizeToken(key, MaxBaggageKeyLength);
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            value = SanitizeToken(value, MaxBaggageValueLength);
            lock (BaggageGate)
            {
                for (var index = 0; index < BaggageItems.Count; index++)
                {
                    if (!string.Equals(BaggageItems[index].Key, key, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(value))
                    {
                        BaggageItems.RemoveAt(index);
                    }
                    else
                    {
                        BaggageItems[index] = new KeyValuePair<string, string>(key, value);
                    }

                    if (recording)
                    {
                        PushNativeBaggage(key, value);
                    }

                    return;
                }

                if (string.IsNullOrEmpty(value) || BaggageItems.Count >= MaxBaggage)
                {
                    return;
                }

                BaggageItems.Add(new KeyValuePair<string, string>(key, value));
                if (recording)
                {
                    PushNativeBaggage(key, value);
                }
            }
        }

        private static void PushNativeBaggage(string key, string value)
        {
            NativeCoreHost.TrySetBaggage(key, value, out _);
        }

        public static string FormatBaggage()
        {
            lock (BaggageGate)
            {
                if (BaggageItems.Count == 0)
                {
                    return string.Empty;
                }

                var builder = new System.Text.StringBuilder();
                for (var index = 0; index < BaggageItems.Count; index++)
                {
                    if (index > 0)
                    {
                        builder.Append('\n');
                    }

                    builder.Append(BaggageItems[index].Key);
                    builder.Append('=');
                    builder.Append(BaggageItems[index].Value);
                }

                return builder.ToString();
            }
        }

        public static UnimetrySpan Start(string name)
        {
            return Start(name, linkAsync: false);
        }

        /// <summary>
        /// Starts a span under the current ambient context.
        /// When <paramref name="linkAsync"/> is true, also writes <see cref="AsyncLocal{T}"/> so the
        /// context follows <c>await</c> (same cost trade-off as Native Core <c>AmbientFlow.Async</c>).
        /// Async linking continues automatically when the parent already lived in AsyncLocal.
        /// </summary>
        public static UnimetrySpan Start(string name, bool linkAsync)
        {
            var asyncParent = ActiveAsyncFrame(AsyncSlot.Value);
            var parent = CurrentFrame(asyncParent);
            ulong parentHigh = 0;
            ulong parentLow = 0;
            ulong parentSpan = 0;
            var remote = false;
            if (parent != null)
            {
                // Local-only frames still nest with each other. Skip them only when starting a
                // Native child so we never emit a parentSpanId that has no exported parent record.
                var skipLocalParentForNative = parent.LocalOnly && !parent.Remote && recording;
                if (!skipLocalParentForNative)
                {
                    parentHigh = parent.TraceHigh;
                    parentLow = parent.TraceLow;
                    parentSpan = parent.SpanId;
                    remote = parent.Remote;
                }
            }

            var continueAsync = linkAsync || asyncParent != null;
            if (recording)
            {
                return StartNative(name, parentHigh, parentLow, parentSpan, remote, continueAsync, asyncParent);
            }

            return StartLocal(name, parentHigh, parentLow, parentSpan, continueAsync, asyncParent);
        }

        /// <summary>
        /// Starts a span without reading or writing the ambient stack.
        /// </summary>
        public static UnimetrySpan StartExplicit(
            string name,
            ulong parentHigh,
            ulong parentLow,
            ulong parentSpan,
            bool remote)
        {
            if (recording)
            {
                return StartNativeExplicit(name, parentHigh, parentLow, parentSpan, remote);
            }

            return StartLocalExplicit(name, parentHigh, parentLow, parentSpan);
        }

        public static void Complete(UnimetrySpan span)
        {
            if (span == null || span.SpanIdValue == 0)
            {
                return;
            }

            var frame = span.AmbientFrame;
            if (frame != null)
            {
                if (ReferenceEquals(syncCurrent, frame))
                {
                    syncCurrent = frame.PreviousSync;
                }

                if (frame.LinkedAsync && ReferenceEquals(AsyncSlot.Value, frame))
                {
                    AsyncSlot.Value = ActiveAsyncFrame(frame.PreviousAsync);
                }

                // A captured ExecutionContext can still reference a scoped frame.
                if (!frame.Scoped)
                {
                    ReturnFrame(frame);
                }

                span.ClearAmbientFrame();
            }

            NativeRecordBridge.EndSpan(span.NativeHandle);
            ReturnSpan(span);
        }

        private static UnimetrySpan StartLocal(
            string name,
            ulong parentHigh,
            ulong parentLow,
            ulong parentSpan,
            bool linkAsync,
            Frame asyncParent)
        {
            ResolveLocalIds(parentHigh, parentLow, parentSpan, out var traceHigh, out var traceLow, out var resolvedParent);
            var spanId = IdGenerator.CreateSpanIdValue();
            var frame = RentFrame();
            frame.TraceHigh = traceHigh;
            frame.TraceLow = traceLow;
            frame.SpanId = spanId;
            frame.ParentSpanId = resolvedParent;
            frame.Remote = false;
            frame.LocalOnly = true;
            PushFrame(frame, linkAsync, asyncParent);

            var startNano = EventClock.UnixNano();
            return RentSpan(
                name,
                traceHigh,
                traceLow,
                spanId,
                resolvedParent,
                startNano,
                resourceProvider?.Invoke(),
                0,
                frame);
        }

        private static UnimetrySpan StartLocalExplicit(
            string name,
            ulong parentHigh,
            ulong parentLow,
            ulong parentSpan)
        {
            ResolveLocalIds(parentHigh, parentLow, parentSpan, out var traceHigh, out var traceLow, out var resolvedParent);
            var spanId = IdGenerator.CreateSpanIdValue();
            var startNano = EventClock.UnixNano();
            return RentSpan(
                name,
                traceHigh,
                traceLow,
                spanId,
                resolvedParent,
                startNano,
                resourceProvider?.Invoke(),
                0,
                frame: null);
        }

        private static void ResolveLocalIds(
            ulong parentHigh,
            ulong parentLow,
            ulong parentSpan,
            out ulong traceHigh,
            out ulong traceLow,
            out ulong resolvedParent)
        {
            if ((parentHigh | parentLow) == 0 || parentSpan == 0)
            {
                IdGenerator.CreateTraceIdParts(out traceHigh, out traceLow);
                resolvedParent = 0;
                return;
            }

            traceHigh = parentHigh;
            traceLow = parentLow;
            resolvedParent = parentSpan;
        }

        private static UnimetrySpan StartNativeExplicit(
            string name,
            ulong parentHigh,
            ulong parentLow,
            ulong parentSpan,
            bool remote)
        {
            if (!NativeRecordBridge.TryStartSpan(
                    name,
                    parentHigh,
                    parentLow,
                    parentSpan,
                    remote,
                    out var handle,
                    out var traceHigh,
                    out var traceLow,
                    out var spanId,
                    out var resolvedParent,
                    out var startNano))
            {
                return StartLocalExplicit(name, parentHigh, parentLow, parentSpan);
            }

            return RentSpan(
                name,
                traceHigh,
                traceLow,
                spanId,
                resolvedParent,
                startNano,
                resourceProvider?.Invoke(),
                handle,
                frame: null);
        }

        private static UnimetrySpan StartNative(
            string name,
            ulong parentHigh,
            ulong parentLow,
            ulong parentSpan,
            bool remote,
            bool linkAsync,
            Frame asyncParent)
        {
            if (!NativeRecordBridge.TryStartSpan(
                    name,
                    parentHigh,
                    parentLow,
                    parentSpan,
                    remote,
                    out var handle,
                    out var traceHigh,
                    out var traceLow,
                    out var spanId,
                    out var resolvedParent,
                    out var startNano))
            {
                IdGenerator.CreateTraceIdParts(out traceHigh, out traceLow);
                if ((parentHigh | parentLow) != 0 && parentSpan != 0)
                {
                    traceHigh = parentHigh;
                    traceLow = parentLow;
                    resolvedParent = parentSpan;
                }
                else
                {
                    resolvedParent = 0;
                }

                spanId = IdGenerator.CreateSpanIdValue();
                startNano = EventClock.UnixNano();
                handle = 0;
                var failFrame = RentFrame();
                failFrame.TraceHigh = traceHigh;
                failFrame.TraceLow = traceLow;
                failFrame.SpanId = spanId;
                failFrame.ParentSpanId = resolvedParent;
                failFrame.Remote = false;
                failFrame.LocalOnly = true;
                PushFrame(failFrame, linkAsync, asyncParent);

                return RentSpan(
                    name,
                    traceHigh,
                    traceLow,
                    spanId,
                    resolvedParent,
                    startNano,
                    resourceProvider?.Invoke(),
                    handle,
                    failFrame);
            }

            var frame = RentFrame();
            frame.TraceHigh = traceHigh;
            frame.TraceLow = traceLow;
            frame.SpanId = spanId;
            frame.ParentSpanId = resolvedParent;
            frame.Remote = false;
            frame.LocalOnly = false;
            PushFrame(frame, linkAsync, asyncParent);

            return RentSpan(
                name,
                traceHigh,
                traceLow,
                spanId,
                resolvedParent,
                startNano,
                resourceProvider?.Invoke(),
                handle,
                frame);
        }

        public static void ApplyToError(ref string traceId, ref string parentSpanId)
        {
            if (TryReadActivity(out var activityTrace, out var activitySpan))
            {
                traceId = activityTrace;
                parentSpanId = activitySpan;
                return;
            }

            var current = CurrentFrame(ActiveAsyncFrame(AsyncSlot.Value));
            if (current == null || (current.TraceHigh | current.TraceLow) == 0)
            {
                return;
            }

            traceId = FormatTraceId(current.TraceHigh, current.TraceLow);
            parentSpanId = FormatSpanId(current.SpanId);
        }

        public static bool TryParseTraceParent(string header, out string traceId, out string spanId)
        {
            if (!TryParseTraceParentBinary(header, out var high, out var low, out var span))
            {
                traceId = string.Empty;
                spanId = string.Empty;
                return false;
            }

            traceId = FormatTraceId(high, low);
            spanId = FormatSpanId(span);
            return true;
        }

        internal static bool TryParseTraceParentBinary(string header, out ulong high, out ulong low, out ulong spanId)
        {
            high = 0;
            low = 0;
            spanId = 0;
            if (string.IsNullOrWhiteSpace(header))
            {
                return false;
            }

            var text = header.Trim();
            if (text.Length != 55 || text[2] != '-' || text[35] != '-' || text[52] != '-')
            {
                return false;
            }

            if (text[0] != '0' || text[1] != '0')
            {
                return false;
            }

            const NumberStyles Hex = NumberStyles.AllowHexSpecifier;
            if (!ulong.TryParse(text.Substring(3, 16), Hex, CultureInfo.InvariantCulture, out high)
                || !ulong.TryParse(text.Substring(19, 16), Hex, CultureInfo.InvariantCulture, out low)
                || !ulong.TryParse(text.Substring(36, 16), Hex, CultureInfo.InvariantCulture, out spanId)
                || !byte.TryParse(text.Substring(53, 2), Hex, CultureInfo.InvariantCulture, out _))
            {
                return false;
            }

            if ((high | low) == 0 || spanId == 0)
            {
                return false;
            }

            return true;
        }

        private static bool activityLookupDone;
        private static PropertyInfo activityCurrent;
        private static PropertyInfo activityTraceId;
        private static PropertyInfo activitySpanId;
        private static MethodInfo traceToHex;
        private static MethodInfo spanToHex;

        private static bool TryReadActivity(out string traceId, out string spanId)
        {
            traceId = string.Empty;
            spanId = string.Empty;
            try
            {
                EnsureActivityLookup();
                if (activityCurrent == null)
                {
                    return false;
                }

                var activity = activityCurrent.GetValue(null, null);
                if (activity == null)
                {
                    return false;
                }

                traceId = ReadHex(activity, activityTraceId, traceToHex);
                spanId = ReadHex(activity, activitySpanId, spanToHex);
                if (!IsHex(traceId, 32) || !IsHex(spanId, 16) || IsAllZero(traceId))
                {
                    traceId = string.Empty;
                    spanId = string.Empty;
                    return false;
                }

                return true;
            }
            catch (Exception)
            {
                traceId = string.Empty;
                spanId = string.Empty;
                return false;
            }
        }

        private static void EnsureActivityLookup()
        {
            if (activityLookupDone)
            {
                return;
            }

            activityLookupDone = true;
            var activityType = Type.GetType("System.Diagnostics.Activity, System.Diagnostics.DiagnosticSource");
            if (activityType == null)
            {
                activityType = Type.GetType("System.Diagnostics.Activity");
            }

            if (activityType == null)
            {
                return;
            }

            activityCurrent = activityType.GetProperty("Current", BindingFlags.Public | BindingFlags.Static);
            activityTraceId = activityType.GetProperty("TraceId", BindingFlags.Public | BindingFlags.Instance);
            activitySpanId = activityType.GetProperty("SpanId", BindingFlags.Public | BindingFlags.Instance);
            traceToHex = activityTraceId?.PropertyType.GetMethod("ToHexString", Type.EmptyTypes);
            spanToHex = activitySpanId?.PropertyType.GetMethod("ToHexString", Type.EmptyTypes);
        }

        private static string ReadHex(object activity, PropertyInfo property, MethodInfo toHex)
        {
            if (activity == null || property == null)
            {
                return string.Empty;
            }

            var value = property.GetValue(activity, null);
            if (value == null)
            {
                return string.Empty;
            }

            if (toHex != null)
            {
                return toHex.Invoke(value, null) as string ?? string.Empty;
            }

            return value.ToString() ?? string.Empty;
        }

        private static string SanitizeToken(string value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var builder = new System.Text.StringBuilder(value.Length);
            for (var index = 0; index < value.Length && builder.Length < maxLength; index++)
            {
                var character = value[index];
                if (character == '=' || character == '\n' || character == '\r' || character < 32)
                {
                    continue;
                }

                builder.Append(character);
            }

            return builder.ToString();
        }

        private static bool IsHex(string value, int length)
        {
            if (string.IsNullOrEmpty(value) || value.Length != length)
            {
                return false;
            }

            for (var index = 0; index < value.Length; index++)
            {
                var character = value[index];
                var hex = (character >= '0' && character <= '9')
                    || (character >= 'a' && character <= 'f')
                    || (character >= 'A' && character <= 'F');
                if (!hex)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsAllZero(string value)
        {
            for (var index = 0; index < value.Length; index++)
            {
                if (value[index] != '0')
                {
                    return false;
                }
            }

            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Frame CurrentFrame(Frame asyncFrame)
        {
            return asyncFrame != null && asyncFrame.Scoped ? asyncFrame : syncCurrent ?? asyncFrame;
        }

        private static Frame ActiveAsyncFrame(Frame frame)
        {
            while (frame != null && frame.ScopeDisposed)
            {
                frame = frame.PreviousAsync;
            }

            return frame;
        }

        private static void PushFrame(Frame frame, bool linkAsync, Frame asyncParent)
        {
            frame.PreviousAsync = asyncParent;
            frame.LinkedAsync = linkAsync;
            if (asyncParent != null && asyncParent.Scoped)
            {
                // Keep the scope and its children off the thread-static stack so an
                // await cannot leave the originating thread with a stale parent.
                frame.Scoped = true;
            }
            else
            {
                frame.PreviousSync = syncCurrent;
                syncCurrent = frame;
            }

            if (linkAsync)
            {
                AsyncSlot.Value = frame;
            }
        }

        private sealed class ExtractScope : IDisposable
        {
            public static readonly ExtractScope Empty = new ExtractScope(null);

            private Frame frame;

            public ExtractScope(Frame frame)
            {
                this.frame = frame;
            }

            public void Dispose()
            {
                var current = Interlocked.Exchange(ref frame, null);
                if (current == null)
                {
                    return;
                }

                current.ScopeDisposed = true;
                if (ReferenceEquals(AsyncSlot.Value, current))
                {
                    AsyncSlot.Value = ActiveAsyncFrame(current.PreviousAsync);
                }
            }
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
            head.LocalOnly = false;
            head.Remote = false;
            head.TraceHigh = 0;
            head.TraceLow = 0;
            head.SpanId = 0;
            head.ParentSpanId = 0;
            return head;
        }

        private static void ReturnFrame(Frame frame)
        {
            if (frame == null)
            {
                return;
            }

            frame.PreviousAsync = null;
            frame.LinkedAsync = false;
            frame.LocalOnly = false;
            frame.Remote = false;
            if (framePoolCount >= MaxPooledFrames)
            {
                frame.PreviousSync = null;
                return;
            }

            frame.PreviousSync = framePool;
            framePool = frame;
            framePoolCount++;
        }

        private static UnimetrySpan RentSpan(
            string name,
            ulong traceHigh,
            ulong traceLow,
            ulong spanId,
            ulong parentSpanId,
            long startUnixNano,
            ResourceSnapshot resource,
            ulong nativeHandle,
            Frame frame)
        {
            var span = spanPool;
            if (span != null)
            {
                spanPool = span.PoolNext;
                spanPoolCount--;
                span.Reset(name, traceHigh, traceLow, spanId, parentSpanId, startUnixNano, resource, nativeHandle, frame);
                return span;
            }

            return new UnimetrySpan(name, traceHigh, traceLow, spanId, parentSpanId, startUnixNano, resource, nativeHandle, frame);
        }

        private static void ReturnSpan(UnimetrySpan span)
        {
            if (span == null || ReferenceEquals(span, UnimetrySpan.Inactive) || spanPoolCount >= MaxPooledSpans)
            {
                return;
            }

            span.PrepareForPool(spanPool);
            spanPool = span;
            spanPoolCount++;
        }

        internal static string FormatTraceId(ulong high, ulong low)
        {
            return high.ToString("x16") + low.ToString("x16");
        }

        internal static string FormatSpanId(ulong spanId)
        {
            return spanId.ToString("x16");
        }

        internal sealed class Frame
        {
            public ulong TraceHigh;
            public ulong TraceLow;
            public ulong SpanId;
            public ulong ParentSpanId;
            public bool Remote;
            public bool LocalOnly;
            public bool LinkedAsync;
            public bool Scoped;
            public volatile bool ScopeDisposed;
            public Frame PreviousSync;
            public Frame PreviousAsync;
        }
    }
}
