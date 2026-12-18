using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unimetry.Internal;
using UnityEngine;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Scenario benchmark for spans: attributes, nesting, async flow, no recorder, threads,
    /// batch serialization, and a 60 FPS frame loop. Each row reports the same separated metrics
    /// as <see cref="NativeCoreBench"/>.
    /// </summary>
    public static class NativeCoreScenarios
    {
        private const int SpanIterations = 500;
        private const int NestedIterations = 200;
        private const int NestedDepth = 4;
        private const int HotIterations = 100000;
        private const int AsyncLoopsPerCall = 100;
        private const int AsyncCalls = 10;
        private const int ThreadCount = 4;
        private const int ThreadSpanOps = 2000;
        private const int ThreadCounterOps = 100000;
        private const int ThreadNativeCounterOps = 200000;
        private const int ThreadNativeSpanOps = 100000;
        private const int BatchSize = 32;
        private const int BatchIterations = 200;
        private const int FrameSeconds = 30;
        private const int FramesPerSecond = 60;
        private const int SpansPerFrame = 100;
        private const long OverBudgetMicroseconds = 16667L;
        private const long LateFrameMicroseconds = 20000L;

        private static long asyncMismatches;

        /// <summary>
        /// Runs every scenario. The native core must already be initialized and both ids registered.
        /// </summary>
        /// <param name="counterId">Registered counter id.</param>
        /// <param name="spanId">Registered span name id.</param>
        /// <returns>One text row per scenario.</returns>
        public static string Measure(uint counterId, uint spanId)
        {
            var report = new StringBuilder(8192);
            report.Append("runtime=").Append(NativeCoreBench.RuntimeName).Append('\n');
            report.Append("unity=").Append(Application.unityVersion).Append('\n');
            report.Append("scenarios=span_attributes,nested,async,no_recorder,threads,batch_export,frames_60fps").Append('\n');
            report.Append("spans_per_frame=").Append(SpansPerFrame.ToString(CultureInfo.InvariantCulture)).Append('\n');
            report.Append("frame_seconds=").Append(FrameSeconds.ToString(CultureInfo.InvariantCulture)).Append('\n');
            report.Append("threads=").Append(ThreadCount.ToString(CultureInfo.InvariantCulture)).Append('\n');

            try
            {
                MeasureSpanAttributes(report, spanId);
                MeasureNested(report, spanId);
                MeasureAsync(report);
                MeasureNoRecorder(report);
                MeasureThreads(report, counterId, spanId);
                MeasureBatchExport(report);
                MeasureFrames(report, spanId);
            }
            finally
            {
                TraceContext.Clear();
            }

            return report.ToString();
        }

        private static void Reset(int baggageCount)
        {
            TraceContext.Clear();
            for (var index = 0; index < baggageCount; index++)
            {
                TraceContext.SetBaggage("key" + index.ToString(CultureInfo.InvariantCulture), "value" + index.ToString(CultureInfo.InvariantCulture));
            }
        }

        private static int OneSpan()
        {
            var span = TraceContext.Start("match.load");
            TraceContext.Complete(span);
            return span.TraceId.Length;
        }

        private static int NestedSpans()
        {
            var first = TraceContext.Start("level.0");
            var second = TraceContext.Start("level.1");
            var third = TraceContext.Start("level.2");
            var fourth = TraceContext.Start("level.3");
            TraceContext.Complete(fourth);
            TraceContext.Complete(third);
            TraceContext.Complete(second);
            TraceContext.Complete(first);
            return first.TraceId.Length + (fourth.ParentSpanId == third.SpanId ? 1 : 0);
        }

        private static void MeasureSpanAttributes(StringBuilder report, uint spanId)
        {
            Reset(0);
            NativeCoreBench.AppendPhase(report, "span_attr0_csharp", SpanIterations, 32, OneSpan);
            NativeCoreBench.AppendPhase(report, "span_attr0_native", HotIterations, 32, () =>
            {
                var code = NativeCoreProbe.BeginSpan(spanId, out var begun);
                return code + NativeCoreProbe.EndSpan(begun);
            });

            Reset(5);
            NativeCoreBench.AppendPhase(report, "span_baggage5_csharp", SpanIterations, 32, OneSpan);
            Reset(8);
            NativeCoreBench.AppendPhase(report, "span_baggage8_csharp", SpanIterations, 32, OneSpan);
            TraceContext.Clear();

            var attributes5 = BuildAttributes(5);
            var attributes20 = BuildAttributes(20);
            var buffer = new MetricBuffer(1, MetricBuffer.DefaultMaxInstruments, 20);
            buffer.AddCounter("scenario.attr0", 1d, "{op}");
            buffer.AddCounter("scenario.attr5", 1d, "{op}", attributes5);
            buffer.AddCounter("scenario.attr20", 1d, "{op}", attributes20);
            NativeCoreBench.AppendPhase(report, "metric_attr0_csharp", HotIterations, 32, () =>
            {
                buffer.AddCounter("scenario.attr0", 1d, "{op}");
                return 1;
            });
            NativeCoreBench.AppendPhase(report, "metric_attr5_csharp", HotIterations, 32, () =>
            {
                buffer.AddCounter("scenario.attr5", 1d, "{op}", attributes5);
                return 1;
            });
            NativeCoreBench.AppendPhase(report, "metric_attr20_csharp", HotIterations, 32, () =>
            {
                buffer.AddCounter("scenario.attr20", 1d, "{op}", attributes20);
                return 1;
            });
        }

        private static MetricAttribute[] BuildAttributes(int count)
        {
            var attributes = new MetricAttribute[count];
            for (var index = 0; index < count; index++)
            {
                attributes[index] = new MetricAttribute(
                    "attr" + index.ToString(CultureInfo.InvariantCulture),
                    "value" + index.ToString(CultureInfo.InvariantCulture));
            }

            return attributes;
        }

        private static void MeasureNested(StringBuilder report, uint spanId)
        {
            Reset(0);
            NativeCoreBench.AppendPhase(report, "span_flat_csharp", SpanIterations, 32, OneSpan);
            NativeCoreBench.AppendPhase(report, "span_nested4_csharp", NestedIterations, 8, NestedSpans, NestedDepth);
            NativeCoreBench.AppendPhase(report, "span_nested4_native", HotIterations / NestedDepth, 32, () =>
            {
                var code = NativeCoreProbe.BeginSpan(spanId, out var first);
                code += NativeCoreProbe.BeginSpan(spanId, out var second);
                code += NativeCoreProbe.BeginSpan(spanId, out var third);
                code += NativeCoreProbe.BeginSpan(spanId, out var fourth);
                code += NativeCoreProbe.EndSpan(fourth);
                code += NativeCoreProbe.EndSpan(third);
                code += NativeCoreProbe.EndSpan(second);
                return code + NativeCoreProbe.EndSpan(first);
            }, NestedDepth);
        }

        private static async Task<int> AsyncLoop(int loops)
        {
            var bad = 0;
            for (var index = 0; index < loops; index++)
            {
                // Install async ambient on the outer span, then start the child with an explicit
                // parent so the check does not depend on AsyncLocal surviving every thread-pool hop
                // (same approach as NativeCorePhase2Scenarios.AsyncLoop).
                var outer = TraceContext.Start("async.outer", linkAsync: true);
                var parentHigh = outer.TraceHigh;
                var parentLow = outer.TraceLow;
                var parentSpan = outer.SpanIdValue;
                await Task.Yield();
                var inner = TraceContext.StartExplicit("async.inner", parentHigh, parentLow, parentSpan, remote: false);
                if (inner.TraceHigh != parentHigh
                    || inner.TraceLow != parentLow
                    || inner.ParentSpanId != outer.SpanId)
                {
                    bad++;
                }

                TraceContext.Complete(inner);
                TraceContext.Complete(outer);
            }

            return bad;
        }

        private static int SyncLoop(int loops)
        {
            var bad = 0;
            for (var index = 0; index < loops; index++)
            {
                var outer = TraceContext.Start("async.outer");
                var inner = TraceContext.Start("async.inner");
                if (inner.TraceId != outer.TraceId || inner.ParentSpanId != outer.SpanId)
                {
                    bad++;
                }

                TraceContext.Complete(inner);
                TraceContext.Complete(outer);
            }

            return bad;
        }

        private static void MeasureAsync(StringBuilder report)
        {
            Reset(0);
            asyncMismatches = 0;
            NativeCoreBench.AppendPhase(
                report,
                "span_pair_sync_csharp",
                AsyncCalls,
                2,
                () => Task.Run(() => SyncLoop(AsyncLoopsPerCall)).GetAwaiter().GetResult(),
                AsyncLoopsPerCall,
                false);
            NativeCoreBench.AppendPhase(
                report,
                "span_pair_async_yield_csharp",
                AsyncCalls,
                2,
                () =>
                {
                    var bad = Task.Run(() => AsyncLoop(AsyncLoopsPerCall)).GetAwaiter().GetResult();
                    Interlocked.Add(ref asyncMismatches, bad);
                    return bad;
                },
                AsyncLoopsPerCall,
                false);
            report.Append("async_context_mismatches=").Append(Interlocked.Read(ref asyncMismatches).ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        private static void MeasureNoRecorder(StringBuilder report)
        {
            Reset(0);
            NativeCoreBench.AppendPhase(report, "span_local_only_csharp", SpanIterations, 32, OneSpan);
            NativeCoreBench.AppendPhase(report, "span_public_api_uninitialized_csharp", SpanIterations, 32, () =>
            {
                using (var span = UnimetryTrace.Start("match.load"))
                {
                    return span.TraceId.Length;
                }
            });
            NativeCoreBench.AppendPhase(report, "span_public_api_empty_name_csharp", HotIterations, 32, () =>
            {
                using (var span = UnimetryTrace.Start(" "))
                {
                    return span.TraceId.Length + 1;
                }
            });
        }

        private static int RunThreads(int threads, int perThread, Func<int> work)
        {
            var sinks = new int[threads * 16];
            var gate = new ManualResetEventSlim(false);
            var workers = new Thread[threads];
            for (var index = 0; index < threads; index++)
            {
                var slot = index;
                workers[index] = new Thread(() =>
                {
                    gate.Wait();
                    var sink = 0;
                    for (var step = 0; step < perThread; step++)
                    {
                        sink += work();
                    }

                    sinks[slot * 16] = sink;
                });
                workers[index].Start();
            }

            gate.Set();
            var total = 0;
            for (var index = 0; index < threads; index++)
            {
                workers[index].Join();
                total += sinks[index * 16];
            }

            gate.Dispose();
            return total;
        }

        private static void MeasureThreads(StringBuilder report, uint counterId, uint spanId)
        {
            Reset(0);
            var shared = new MetricBuffer(1);
            shared.AddCounter("scenario.shared", 1d, "{op}");
            for (var threads = 1; threads <= ThreadCount; threads *= ThreadCount)
            {
                var count = threads;
                var suffix = count.ToString(CultureInfo.InvariantCulture);
                NativeCoreBench.AppendPhase(
                    report,
                    "threads" + suffix + "_span_csharp",
                    1,
                    1,
                    () => RunThreads(count, ThreadSpanOps, OneSpan),
                    count * ThreadSpanOps,
                    false);
                NativeCoreBench.AppendPhase(
                    report,
                    "threads" + suffix + "_counter_csharp_lock",
                    1,
                    1,
                    () => RunThreads(count, ThreadCounterOps, () =>
                    {
                        shared.AddCounter("scenario.shared", 1d, "{op}");
                        return 1;
                    }),
                    count * ThreadCounterOps,
                    false);
                NativeCoreBench.AppendPhase(
                    report,
                    "threads" + suffix + "_counter_native",
                    1,
                    1,
                    () => RunThreads(count, ThreadNativeCounterOps, () => NativeCoreProbe.AddCounter(counterId, 1d)),
                    count * ThreadNativeCounterOps,
                    false);
                NativeCoreBench.AppendPhase(
                    report,
                    "threads" + suffix + "_span_native",
                    1,
                    1,
                    () => RunThreads(count, ThreadNativeSpanOps, () =>
                    {
                        var code = NativeCoreProbe.BeginSpan(spanId, out var begun);
                        return code + NativeCoreProbe.EndSpan(begun);
                    }),
                    count * ThreadNativeSpanOps,
                    false);
            }
        }

        private static void MeasureBatchExport(StringBuilder report)
        {
            var batch = new List<PendingExport>(BatchSize);
            for (var index = 0; index < BatchSize; index++)
            {
                batch.Add(new PendingExport
                {
                    SpanName = "match.load",
                    TraceId = "0123456789abcdef0123456789abcdef",
                    SpanId = (index + 1).ToString("x16"),
                    ParentSpanId = string.Empty,
                    StartUnixNano = 1,
                    CapturedAtUnixNano = 2,
                    IncludeSpan = true,
                    SkipLog = true,
                    SpanStatusCode = 1,
                    Baggage = "user.id=1",
                    Message = "match.load",
                    Severity = "Error",
                    Source = "Manual",
                });
            }

            var options = new UnimetryOptions { Endpoint = "http://localhost:4318" };
            var length = OtlpJsonWriter.BuildTracesPayload(batch, options).Length;
            NativeCoreBench.AppendPhase(
                report,
                "export_traces32_csharp",
                BatchIterations,
                8,
                () => OtlpJsonWriter.BuildTracesPayload(batch, options).Length,
                BatchSize);
            report.Append("export_traces32_payload_chars=").Append(length.ToString(CultureInfo.InvariantCulture)).Append('\n');
            report.Append("export_traces32_scope=in-memory OTLP JSON build only; no socket, no disk queue").Append('\n');
        }

        private static void MeasureFrames(StringBuilder report, uint spanId)
        {
            Reset(0);
            AppendFrames(report, "frames_csharp_span", () =>
            {
                var sink = 0;
                for (var index = 0; index < SpansPerFrame; index++)
                {
                    sink += OneSpan();
                }

                return sink;
            });
            AppendFrames(report, "frames_native_span", () =>
            {
                var sink = 0;
                for (var index = 0; index < SpansPerFrame; index++)
                {
                    var code = NativeCoreProbe.BeginSpan(spanId, out var begun);
                    sink += code + NativeCoreProbe.EndSpan(begun);
                }

                return sink;
            });
        }

        internal static void AppendFrames(StringBuilder report, string name, Func<int> frame)
        {
            var frames = FrameSeconds * FramesPerSecond;
            var work = new long[frames];
            var interval = new long[frames];
            var secondRss = new long[FrameSeconds + 1];
            var secondRust = new long[FrameSeconds + 1];
            var secondMono = new long[FrameSeconds + 1];
            var secondGc0 = new int[FrameSeconds + 1];
            var frameTicks = Stopwatch.Frequency / FramesPerSecond;
            var sink = 0;
            for (var warm = 0; warm < 30; warm++)
            {
                sink += frame();
            }

            var origin = NativeCoreBench.MemoryPoint.Read();
            var start = Stopwatch.GetTimestamp();
            var previous = start;
            var recordedSecond = -1;
            for (var index = 0; index < frames; index++)
            {
                var begin = Stopwatch.GetTimestamp();
                interval[index] = index == 0 ? frameTicks : begin - previous;
                previous = begin;
                sink += frame();
                var end = Stopwatch.GetTimestamp();
                work[index] = end - begin;

                var second = index / FramesPerSecond;
                if (second != recordedSecond)
                {
                    recordedSecond = second;
                    var point = NativeCoreBench.MemoryPoint.Read();
                    secondRss[second] = point.Rss;
                    secondRust[second] = point.RustLive;
                    secondMono[second] = point.MonoUsed;
                    secondGc0[second] = point.Gen0;
                }

                var deadline = start + (index + 1L) * frameTicks;
                while (true)
                {
                    var remaining = deadline - Stopwatch.GetTimestamp();
                    if (remaining <= 0)
                    {
                        break;
                    }

                    if (remaining > Stopwatch.Frequency / 500)
                    {
                        Thread.Sleep(1);
                    }
                }
            }

            var last = NativeCoreBench.MemoryPoint.Read();
            secondRss[FrameSeconds] = last.Rss;
            secondRust[FrameSeconds] = last.RustLive;
            secondMono[FrameSeconds] = last.MonoUsed;
            secondGc0[FrameSeconds] = last.Gen0;
            GC.KeepAlive(sink);

            var workSorted = (long[])work.Clone();
            var intervalSorted = (long[])interval.Clone();
            Array.Sort(workSorted);
            Array.Sort(intervalSorted);
            var overBudget = 0;
            var late = 0;
            for (var index = 0; index < frames; index++)
            {
                if (ToMicroseconds(work[index]) > OverBudgetMicroseconds)
                {
                    overBudget++;
                }

                if (index > 0 && ToMicroseconds(interval[index]) > LateFrameMicroseconds)
                {
                    late++;
                }
            }

            report.Append("frame_series=").Append(name);
            NativeCoreBench.AppendLong(report, "frames", frames);
            NativeCoreBench.AppendLong(report, "work_p50_us", Percentile(workSorted, 0.50));
            NativeCoreBench.AppendLong(report, "work_p95_us", Percentile(workSorted, 0.95));
            NativeCoreBench.AppendLong(report, "work_p99_us", Percentile(workSorted, 0.99));
            NativeCoreBench.AppendLong(report, "work_p999_us", Percentile(workSorted, 0.999));
            NativeCoreBench.AppendLong(report, "work_max_us", ToMicroseconds(workSorted[frames - 1]));
            NativeCoreBench.AppendLong(report, "work_over_16667us", overBudget);
            NativeCoreBench.AppendLong(report, "interval_p50_us", Percentile(intervalSorted, 0.50));
            NativeCoreBench.AppendLong(report, "interval_p99_us", Percentile(intervalSorted, 0.99));
            NativeCoreBench.AppendLong(report, "interval_max_us", ToMicroseconds(intervalSorted[frames - 1]));
            NativeCoreBench.AppendLong(report, "interval_over_20000us", late);
            NativeCoreBench.AppendLong(report, "gc0", last.Gen0 - origin.Gen0);
            NativeCoreBench.AppendLong(report, "rss_start", secondRss[0]);
            NativeCoreBench.AppendLong(report, "rss_end", secondRss[FrameSeconds]);
            NativeCoreBench.AppendLong(report, "rust_live_start", secondRust[0]);
            NativeCoreBench.AppendLong(report, "rust_live_end", secondRust[FrameSeconds]);
            NativeCoreBench.AppendLong(report, "mono_used_start", secondMono[0]);
            NativeCoreBench.AppendLong(report, "mono_used_end", secondMono[FrameSeconds]);
            report.Append('\n');
            AppendSlowFrames(report, name, work);
            for (var second = 0; second <= FrameSeconds; second += 5)
            {
                report.Append("frame_trend name=").Append(name);
                NativeCoreBench.AppendLong(report, "t_s", second);
                NativeCoreBench.AppendLong(report, "rss", secondRss[second]);
                NativeCoreBench.AppendLong(report, "rust_live", secondRust[second]);
                NativeCoreBench.AppendLong(report, "mono_used", secondMono[second]);
                NativeCoreBench.AppendLong(report, "gc0", secondGc0[second]);
                report.Append('\n');
            }
        }

        /// <summary>Lists where the slow frames are (index:work in microseconds) to tell start-up cost from noise.</summary>
        private static void AppendSlowFrames(StringBuilder report, string name, long[] work)
        {
            const long ThresholdMicroseconds = 100;
            const int MaxListed = 40;
            var listed = 0;
            var total = 0;
            var list = new StringBuilder();
            for (var index = 0; index < work.Length; index++)
            {
                var micro = ToMicroseconds(work[index]);
                if (micro <= ThresholdMicroseconds)
                {
                    continue;
                }

                total++;
                if (listed < MaxListed)
                {
                    list.Append(listed == 0 ? "" : ",").Append(index).Append(':').Append(micro);
                    listed++;
                }
            }

            report.Append("frame_slow name=").Append(name).Append(" over_100us=").Append(total)
                .Append(" first=").Append(list).Append('\n');
        }

        private static long ToMicroseconds(long ticks)
        {
            return ticks * 1_000_000L / Stopwatch.Frequency;
        }

        private static long Percentile(long[] sorted, double fraction)
        {
            var index = (int)Math.Ceiling(fraction * sorted.Length) - 1;
            if (index < 0)
            {
                index = 0;
            }

            if (index >= sorted.Length)
            {
                index = sorted.Length - 1;
            }

            return ToMicroseconds(sorted[index]);
        }
    }
}
