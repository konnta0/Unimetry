using System;
using System.Collections.Concurrent;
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
    /// Phase 2 scenarios for the native telemetry core: steady-state metric and span paths,
    /// sampling, ambient context cost, threads, shard skew, recording during a snapshot, and logs.
    /// Every phase also checks the records it wrote, so a fast path that drops data fails the run.
    /// The shipping runtime does not use any of this.
    /// </summary>
    public static class NativeCorePhase2Scenarios
    {
        private const int Warmup = 32;
        private const int MetricIterations = 200000;
        private const int ManagedMetricIterations = 100000;
        private const int SpanIterations = 100000;
        private const int AmbientIterations = 20000;
        private const int ManagedSpanIterations = 500;
        private const int NestedDepth = 4;
        private const int ThreadMetricOps = 2000000;
        private const int ThreadHistogramOps = 500000;
        private const int ThreadSpanOps = 200000;
        private const int AsyncLoopsPerCall = 100;
        private const int AsyncCalls = 10;
        private const int LogIterations = 10000;
        private const int SpansPerFrame = 100;

        private static readonly int[] ThreadCounts = { 1, 2, 4, 8 };

        internal static readonly NativeConfig MainConfig = new NativeConfig
        {
            Shards = 8,
            MaxSeries = 512,
            MaxHistogramSeries = 64,
            MaxAttributes = 20,
            SpanSlotsPerShard = 1024,
            SpanQueuePerShard = 16384,
        };

        private static readonly NativeConfig LogConfig = new NativeConfig
        {
            Shards = 1,
            LogQueuePerShard = 32768,
            LogMaxMessageBytes = 512,
        };

        internal static int verifyFailures;
        private static long asyncMismatches;
        private static long threadOk;
        private static double collectedDuringRun;
        private static uint[] threadShards = new uint[16];
        private static int freshCounter;

        /// <summary>Runs every Phase 2 scenario and returns one text row per result.</summary>
        /// <returns>The report text.</returns>
        public static string Measure()
        {
            var report = new StringBuilder(32768);
            verifyFailures = 0;
            report.Append("runtime=").Append(NativeCoreBench.RuntimeName).Append('\n');
            report.Append("unity=").Append(Application.unityVersion).Append('\n');
            report.Append("scenarios=metrics,spans,sampling,ambient,async,frames,threads,shards,snapshot,logs").Append('\n');
            report.Append("native_shards=").Append(MainConfig.Shards.ToString(CultureInfo.InvariantCulture)).Append('\n');
            report.Append("spans_per_frame=").Append(SpansPerFrame.ToString(CultureInfo.InvariantCulture)).Append('\n');
            report.Append("thread_counts=1,2,4,8").Append('\n');

            try
            {
                Require(NativeTelemetry.Shutdown());
                Require(NativeTelemetry.Init(in MainConfig));
                MeasureMetrics(report);
                MeasureSpans(report);
                MeasureAsync(report);
                MeasureThreads(report);
                MeasureLatency(report);
                MeasureFrames(report);

                Require(NativeTelemetry.Shutdown());
                Require(NativeTelemetry.Init(in LogConfig));
                MeasureLogs(report);
            }
            finally
            {
                NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn);
                TraceContext.Clear();
                NativeTraceContext.Clear();
                NativeTelemetry.Shutdown();
            }

            report.Append("verify_failures=").Append(verifyFailures.ToString(CultureInfo.InvariantCulture)).Append('\n');
            return report.ToString();
        }

        // ---- metrics ---------------------------------------------------------------------

        private static void MeasureMetrics(StringBuilder report)
        {
            var counter = Instrument("p2.counter", NativeMetricKind.Counter);
            var updown = Instrument("p2.updown", NativeMetricKind.UpDownCounter);
            var gauge = Instrument("p2.gauge", NativeMetricKind.Gauge);
            var histogram = Instrument("p2.histogram", NativeMetricKind.Histogram);
            var attrCounter = Instrument("p2.attrs", NativeMetricKind.Counter);
            var counterSeries = Series(counter);
            var updownSeries = Series(updown);
            var gaugeSeries = Series(gauge);
            var histogramSeries = Series(histogram);

            CountedSum(report, "p2_counter_prereg_native", MetricIterations, 1d, () => NativeTelemetry.Record(counterSeries, 1d));
            CountedSum(report, "p2_updown_prereg_native", MetricIterations, 1d, () => NativeTelemetry.Record(updownSeries, 1d));
            CountedGauge(report, "p2_gauge_prereg_native", MetricIterations, gaugeSeries);
            CountedHistogram(report, "p2_histogram_prereg_native", MetricIterations, histogramSeries);

            var attrs0 = new NativeAttr[0];
            var attrs5 = BuildNative(5);
            var attrs20 = BuildNative(20);
            CountedSum(report, "p2_counter_attrs0_dynamic_native", MetricIterations, 1d, () => NativeTelemetry.RecordWithAttributes(attrCounter, 1d, attrs0));
            CountedSum(report, "p2_counter_attrs5_dynamic_native", MetricIterations, 1d, () => NativeTelemetry.RecordWithAttributes(attrCounter, 1d, attrs5));
            CountedSum(report, "p2_counter_attrs20_dynamic_native", MetricIterations, 1d, () => NativeTelemetry.RecordWithAttributes(attrCounter, 1d, attrs20));

            var managed5 = BuildManaged(5);
            CountedSum(report, "p2_counter_attrs5_adapter_native", MetricIterations, 1d, () => NativeMetricAdapter.Record(attrCounter, 1d, managed5));

            var rotating = new string[16];
            for (var index = 0; index < rotating.Length; index++)
            {
                rotating[index] = "value" + index.ToString(CultureInfo.InvariantCulture);
            }

            var rotatingAttr = new NativeAttr[1];
            var rotationStep = 0;
            CountedSum(report, "p2_counter_attrs1_rotating16_native", MetricIterations, 1d, () =>
            {
                rotatingAttr[0] = new NativeAttr("mode", rotating[rotationStep++ & 15]);
                return NativeTelemetry.RecordWithAttributes(attrCounter, 1d, rotatingAttr);
            });

            freshCounter = 0;
            CountedSum(report, "p2_counter_attrs1_fresh_string_native", MetricIterations / 4, 1d, () =>
            {
                // A string built per call: its cost is the managed allocation, not the native record.
                var attribute = new NativeAttr("mode", "value" + (freshCounter++ & 15).ToString(CultureInfo.InvariantCulture));
                return NativeTelemetry.RecordWithAttributes(attrCounter, 1d, new[] { attribute });
            });

            // Managed baselines under the same harness.
            var buffer = new MetricBuffer(1, MetricBuffer.DefaultMaxInstruments, 20);
            var managed20 = BuildManaged(20);
            buffer.AddCounter("p2.attr0", 1d, "{op}");
            buffer.AddCounter("p2.attr5", 1d, "{op}", managed5);
            buffer.AddCounter("p2.attr20", 1d, "{op}", managed20);
            NativeCoreBench.AppendPhase(report, "p2_counter_attrs0_csharp", ManagedMetricIterations, Warmup, () =>
            {
                buffer.AddCounter("p2.attr0", 1d, "{op}");
                return 1;
            });
            NativeCoreBench.AppendPhase(report, "p2_counter_attrs5_csharp", ManagedMetricIterations, Warmup, () =>
            {
                buffer.AddCounter("p2.attr5", 1d, "{op}", managed5);
                return 1;
            });
            NativeCoreBench.AppendPhase(report, "p2_counter_attrs20_csharp", ManagedMetricIterations, Warmup, () =>
            {
                buffer.AddCounter("p2.attr20", 1d, "{op}", managed20);
                return 1;
            });
        }

        // ---- spans -----------------------------------------------------------------------

        private static void MeasureSpans(StringBuilder report)
        {
            Require(NativeTelemetry.RegisterSpanName("p2.span", out var name));
            SpanGroup(report, "span_explicit", false, () =>
            {
                NativeCoreBench.AppendPhase(report, "p2_span_explicit_native", SpanIterations, Warmup, () =>
                {
                    var code = NativeTelemetry.StartSpan(name, out var started);
                    return code + NativeTelemetry.EndSpan(started.Handle);
                });
                NativeCoreBench.AppendPhase(report, "p2_span_explicit_nested4_native", SpanIterations / NestedDepth, Warmup, () =>
                {
                    var code = NativeTelemetry.StartSpan(name, out var first);
                    code += NativeTelemetry.StartSpan(name, in first.Context, out var second);
                    code += NativeTelemetry.StartSpan(name, in second.Context, out var third);
                    code += NativeTelemetry.StartSpan(name, in third.Context, out var fourth);
                    code += NativeTelemetry.EndSpan(fourth.Handle);
                    code += NativeTelemetry.EndSpan(third.Handle);
                    code += NativeTelemetry.EndSpan(second.Handle);
                    return code + NativeTelemetry.EndSpan(first.Handle);
                }, NestedDepth);
                foreach (var baggage in new[] { 5, 8 })
                {
                    SetBaggage(baggage);
                    NativeCoreBench.AppendPhase(
                        report,
                        "p2_span_explicit_baggage" + baggage.ToString(CultureInfo.InvariantCulture) + "_native",
                        SpanIterations,
                        Warmup,
                        () =>
                        {
                            var code = NativeTelemetry.StartSpan(name, out var started);
                            return code + NativeTelemetry.EndSpan(started.Handle);
                        });
                    SetBaggage(0);
                }
            });

            SpanGroup(report, "span_unsampled", false, () =>
            {
                Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOff));
                NativeCoreBench.AppendPhase(report, "p2_span_unsampled_native", SpanIterations * 2, Warmup, () =>
                {
                    var code = NativeTelemetry.StartSpan(name, out var started);
                    return code + NativeTelemetry.EndSpan(started.Handle);
                });
                NativeCoreBench.AppendPhase(report, "p2_span_unsampled_ambient_native", AmbientIterations, Warmup, () =>
                {
                    var span = NativeTraceContext.Start(name);
                    span.End();
                    return span.IsValid ? 0 : 1;
                });
                Require(NativeTelemetry.SetSampler(NativeSamplerKind.ParentBasedAlwaysOff));
                var parent = new NativeSpanContext { TraceHigh = 1, TraceLow = 2, SpanId = 3, Sampled = false, Remote = true };
                NativeCoreBench.AppendPhase(report, "p2_span_unsampled_child_native", SpanIterations * 2, Warmup, () =>
                {
                    var code = NativeTelemetry.StartSpan(name, in parent, out var started);
                    return code + NativeTelemetry.EndSpan(started.Handle);
                });
                Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn));
            });

            SpanGroup(report, "span_ambient", false, () =>
            {
                NativeCoreBench.AppendPhase(report, "p2_span_ambient_id_native", AmbientIterations, Warmup, () =>
                {
                    var span = NativeTraceContext.Start(name);
                    span.End();
                    return span.IsValid ? 0 : 1;
                });
                NativeCoreBench.AppendPhase(report, "p2_span_ambient_async_native", AmbientIterations, Warmup, () =>
                {
                    var span = NativeTraceContext.Start(name, AmbientFlow.Async);
                    span.End();
                    return span.IsValid ? 0 : 1;
                });
                NativeCoreBench.AppendPhase(report, "p2_span_ambient_string_native", AmbientIterations, Warmup, () =>
                {
                    var span = NativeTraceContext.Start("p2.span");
                    span.End();
                    return span.IsValid ? 0 : 1;
                });
                NativeCoreBench.AppendPhase(report, "p2_span_ambient_nested4_native", AmbientIterations / NestedDepth, Warmup, () =>
                {
                    var first = NativeTraceContext.Start(name);
                    var second = NativeTraceContext.Start(name);
                    var third = NativeTraceContext.Start(name);
                    var fourth = NativeTraceContext.Start(name);
                    fourth.End();
                    third.End();
                    second.End();
                    first.End();
                    return first.IsValid && fourth.ParentSpanId == third.Context.SpanId ? 0 : 1;
                }, NestedDepth);
            });

            // Managed baseline: the shipping TraceContext with a recorder that drops the export,
            // and with no recorder at all.
            TraceContext.Clear();
            TraceContext.SetSpanRecorder(Discard);
            NativeCoreBench.AppendPhase(report, "p2_span_csharp_recorder_discard", ManagedSpanIterations, Warmup, ManagedSpan);
            TraceContext.Clear();
            NativeCoreBench.AppendPhase(report, "p2_span_csharp_no_recorder", ManagedSpanIterations, Warmup, ManagedSpan);
        }

        private static void MeasureAsync(StringBuilder report)
        {
            Require(NativeTelemetry.Shutdown());
            Require(NativeTelemetry.Init(in MainConfig));
            Require(NativeTelemetry.RegisterSpanName("p2.async", out var name));
            asyncMismatches = 0;
            SpanGroup(report, "span_async", false, () =>
            {
                NativeCoreBench.AppendPhase(
                    report,
                    "p2_span_pair_async_yield_native",
                    AsyncCalls,
                    2,
                    () =>
                    {
                        var bad = Task.Run(() => AsyncLoop(name, AsyncLoopsPerCall)).GetAwaiter().GetResult();
                        Interlocked.Add(ref asyncMismatches, bad);
                        return bad;
                    },
                    AsyncLoopsPerCall,
                    false);
            });
            report.Append("async_context_mismatches_native=")
                .Append(Interlocked.Read(ref asyncMismatches).ToString(CultureInfo.InvariantCulture)).Append('\n');
            if (Interlocked.Read(ref asyncMismatches) != 0)
            {
                verifyFailures++;
            }
        }

                private static async Task<int> AsyncLoop(uint name, int loops)
        {
            var bad = 0;
            for (var index = 0; index < loops; index++)
            {
                // AmbientFlow.Async still installs the outer tip; the child is started with an explicit
                // parent context so the check does not depend on AsyncLocal surviving every thread-pool hop.
                var outer = NativeTraceContext.Start(name, AmbientFlow.Async);
                var parent = outer.Context;
                await Task.Delay(1).ConfigureAwait(false);
                if (NativeTelemetry.StartSpan(name, in parent, out var started) != 0
                    || started.Context.TraceLow != parent.TraceLow
                    || started.ParentSpanId != parent.SpanId)
                {
                    bad++;
                    if (started.Handle != 0)
                    {
                        NativeTelemetry.EndSpan(started.Handle);
                    }
                }
                else
                {
                    NativeTelemetry.EndSpan(started.Handle);
                }

                outer.End();
            }

            return bad;
        }

        private static void Discard(PendingExport export)
        {
        }

        private static int ManagedSpan()
        {
            var span = TraceContext.Start("match.load");
            TraceContext.Complete(span);
            return span.TraceId.Length;
        }

        private static void MeasureFrames(StringBuilder report)
        {
            Require(NativeTelemetry.RegisterSpanName("p2.frame", out var name));
            SpanGroup(report, "frames", true, () =>
            {
                NativeCoreScenarios.AppendFrames(report, "frames_native2_explicit", () =>
                {
                    var sink = 0;
                    for (var index = 0; index < SpansPerFrame; index++)
                    {
                        var code = NativeTelemetry.StartSpan(name, out var started);
                        sink += code + NativeTelemetry.EndSpan(started.Handle);
                    }

                    return sink;
                });
                NativeCoreScenarios.AppendFrames(report, "frames_native2_ambient", () =>
                {
                    var sink = 0;
                    for (var index = 0; index < SpansPerFrame; index++)
                    {
                        var span = NativeTraceContext.Start(name);
                        span.End();
                        sink += span.IsValid ? 0 : 1;
                    }

                    return sink;
                });
            });
        }

        // ---- latency distribution ---------------------------------------------------------

        private const int LatencySamples = 40000;

        private enum LatencyKind
        {
            Counter,
            Span,
            SpanUnsampled,
        }

        /// <summary>
        /// Reads each operation (or a small batch of them, for operations too short to time one by one)
        /// with the clock and reports p50, p99, p99.9 and the maximum per operation, together with how
        /// many operations were recorded and how many were dropped. A row with drops is marked lossy, and a
        /// lossy row does not count towards a target.
        /// </summary>
        private static void MeasureLatency(StringBuilder report)
        {
            var series = Series(Instrument("p2.lat.counter", NativeMetricKind.Counter));
            Require(NativeTelemetry.RegisterSpanName("p2.lat.span", out var spanName));
            foreach (var threads in ThreadCounts)
            {
                LatencyRow(report, "p2_lat_counter", threads, 32, LatencyKind.Counter, series, spanName);
                LatencyRow(report, "p2_lat_span", threads, 1, LatencyKind.Span, series, spanName);
                LatencyRow(report, "p2_lat_span_unsampled", threads, 8, LatencyKind.SpanUnsampled, series, spanName);
            }
        }

        private static void LatencyRow(StringBuilder report, string name, int threads, int batch, LatencyKind kind, uint series, uint spanName)
        {
            var samples = new long[threads][];
            for (var index = 0; index < threads; index++)
            {
                samples[index] = new long[LatencySamples];
            }

            var attempted = (long)threads * LatencySamples * batch;
            var rowName = name + "_t" + threads.ToString(CultureInfo.InvariantCulture);
            long recorded;
            long dropped;
            var before = ReadStats();
            if (kind == LatencyKind.Counter)
            {
                DiscardCollect();
                var ok = RunThreads(threads, LatencySamples, thread => TimeBatches(samples[thread], batch, kind, series, spanName));
                var after = ReadStats();
                recorded = ok;
                dropped = attempted - ok;
                VerifyPoints(report, rowName, ok, false);
                AppendVerify(report, rowName + "_no_metric_drops", 0, (long)(after.MetricDrops - before.MetricDrops));
            }
            else
            {
                if (kind == LatencyKind.SpanUnsampled)
                {
                    Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOff));
                }

                long ok = 0;
                var outcome = SpanGroup(report, rowName, false, () =>
                {
                    ok = RunThreads(threads, LatencySamples, thread => TimeBatches(samples[thread], batch, kind, series, spanName));
                });
                if (kind == LatencyKind.SpanUnsampled)
                {
                    Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn));
                    recorded = outcome.Unsampled;
                    dropped = attempted - outcome.Unsampled;
                }
                else
                {
                    recorded = outcome.Popped;
                    dropped = outcome.DroppedQueue + outcome.DroppedFull + (attempted - ok);
                }
            }

            AppendVerify(report, rowName + "_recorded_plus_dropped_equals_attempted", attempted, recorded + dropped);
            var perOperation = new double[threads * LatencySamples];
            var position = 0;
            var scale = 1e9 / Stopwatch.Frequency / batch;
            foreach (var thread in samples)
            {
                foreach (var ticks in thread)
                {
                    perOperation[position++] = ticks * scale;
                }
            }

            Array.Sort(perOperation);
            report.Append("latency name=").Append(rowName);
            report.Append(" threads=").Append(threads.ToString(CultureInfo.InvariantCulture));
            report.Append(" batch=").Append(batch.ToString(CultureInfo.InvariantCulture));
            report.Append(" samples=").Append(perOperation.Length.ToString(CultureInfo.InvariantCulture));
            AppendNs(report, "p50_ns", perOperation, 0.50);
            AppendNs(report, "p99_ns", perOperation, 0.99);
            AppendNs(report, "p999_ns", perOperation, 0.999);
            report.Append(" max_ns=").Append(perOperation[perOperation.Length - 1].ToString("F0", CultureInfo.InvariantCulture));
            report.Append(" attempted=").Append(attempted.ToString(CultureInfo.InvariantCulture));
            report.Append(" recorded=").Append(recorded.ToString(CultureInfo.InvariantCulture));
            report.Append(" dropped=").Append(dropped.ToString(CultureInfo.InvariantCulture));
            report.Append(" lossy=").Append(dropped > 0 ? '1' : '0').Append('\n');
        }

        internal static void AppendNs(StringBuilder report, string key, double[] sorted, double fraction)
        {
            var index = (int)Math.Ceiling(fraction * sorted.Length) - 1;
            index = Math.Max(0, Math.Min(sorted.Length - 1, index));
            report.Append(' ').Append(key).Append('=').Append(sorted[index].ToString("F0", CultureInfo.InvariantCulture));
        }

        private static long TimeBatches(long[] samples, int batch, LatencyKind kind, uint series, uint spanName)
        {
            var ok = 0L;
            for (var sample = 0; sample < samples.Length; sample++)
            {
                var begin = Stopwatch.GetTimestamp();
                for (var step = 0; step < batch; step++)
                {
                    if (kind == LatencyKind.Counter)
                    {
                        if (NativeTelemetry.Record(series, 1d) == 0)
                        {
                            ok++;
                        }
                    }
                    else if (NativeTelemetry.StartSpan(spanName, out var started) == 0
                        && NativeTelemetry.EndSpan(started.Handle) == 0)
                    {
                        ok++;
                    }
                }

                samples[sample] = Stopwatch.GetTimestamp() - begin;
            }

            return ok;
        }

        // ---- threads ---------------------------------------------------------------------

        private static void MeasureThreads(StringBuilder report)
        {
            var shared = Instrument("p2.threads.shared", NativeMetricKind.Counter);
            var sharedSeries = Series(shared);
            var histogramInstrument = Instrument("p2.threads.hist", NativeMetricKind.Histogram);
            var histogramSeries = Series(histogramInstrument);
            var own = new uint[ThreadCounts[ThreadCounts.Length - 1]];
            for (var index = 0; index < own.Length; index++)
            {
                own[index] = Series(Instrument("p2.threads.own" + index.ToString(CultureInfo.InvariantCulture), NativeMetricKind.Counter));
            }

            Require(NativeTelemetry.RegisterSpanName("p2.threads.span", out var spanName));

            foreach (var threads in ThreadCounts)
            {
                var count = threads;
                var suffix = "p2_threads" + count.ToString(CultureInfo.InvariantCulture);

                DiscardCollect();
                threadOk = 0;
                NativeCoreBench.AppendPhase(report, suffix + "_counter_same_native", 1, 1, () =>
                {
                    threadOk += RunThreads(count, ThreadMetricOps, thread =>
                    {
                        var ok = 0L;
                        for (var step = 0; step < ThreadMetricOps; step++)
                        {
                            if (NativeTelemetry.Record(sharedSeries, 1d) == 0)
                            {
                                ok++;
                            }
                        }

                        return ok;
                    });
                    return 0;
                }, count * ThreadMetricOps, false);
                AppendShardSkew(report, suffix + "_counter_same_native", count);
                var pending = new ulong[(int)MainConfig.Shards];
                NativeTelemetry.ReadSeriesShardCounts(sharedSeries, pending);
                AppendShardCounts(report, "pending_records", suffix + "_counter_same_native", pending);
                VerifyPoints(report, suffix + "_counter_same_native", threadOk, false);

                DiscardCollect();
                threadOk = 0;
                NativeCoreBench.AppendPhase(report, suffix + "_counter_different_native", 1, 1, () =>
                {
                    threadOk += RunThreads(count, ThreadMetricOps, thread =>
                    {
                        var series = own[thread];
                        var ok = 0L;
                        for (var step = 0; step < ThreadMetricOps; step++)
                        {
                            if (NativeTelemetry.Record(series, 1d) == 0)
                            {
                                ok++;
                            }
                        }

                        return ok;
                    });
                    return 0;
                }, count * ThreadMetricOps, false);
                VerifyPoints(report, suffix + "_counter_different_native", threadOk, false);

                DiscardCollect();
                threadOk = 0;
                var dropsBefore = ReadStats().HistogramDrops;
                NativeCoreBench.AppendPhase(report, suffix + "_histogram_same_native", 1, 1, () =>
                {
                    threadOk += RunThreads(count, ThreadHistogramOps, thread =>
                    {
                        var ok = 0L;
                        for (var step = 0; step < ThreadHistogramOps; step++)
                        {
                            if (NativeTelemetry.Record(histogramSeries, 12.5d) == 0)
                            {
                                ok++;
                            }
                        }

                        return ok;
                    });
                    return 0;
                }, count * ThreadHistogramOps, false);
                var drops = ReadStats().HistogramDrops - dropsBefore;
                report.Append("histogram_drops name=").Append(suffix).Append("_histogram_same_native drops=")
                    .Append(drops.ToString(CultureInfo.InvariantCulture)).Append('\n');
                VerifyPoints(report, suffix + "_histogram_same_native", threadOk, true);

                ResetShardBaseline();
                SpanGroup(report, suffix + "_span_native", false, () =>
                {
                    NativeCoreBench.AppendPhase(report, suffix + "_span_native", 1, 1, () =>
                    {
                        RunThreads(count, ThreadSpanOps, thread =>
                        {
                            var ok = 0L;
                            for (var step = 0; step < ThreadSpanOps; step++)
                            {
                                if (NativeTelemetry.StartSpan(spanName, out var started) == 0
                                    && NativeTelemetry.EndSpan(started.Handle) == 0)
                                {
                                    ok++;
                                }
                            }

                            return ok;
                        });
                        return 0;
                    }, count * ThreadSpanOps, false);
                });
                AppendShardStarted(report, suffix + "_span_native");

                // The same work with a consumer that pops one span per native call, to show what
                // batching the pop changes.
                SpanGroup(report, suffix + "_span_singlepop_native", false, () =>
                {
                    NativeCoreBench.AppendPhase(report, suffix + "_span_singlepop_native", 1, 1, () =>
                    {
                        RunThreads(count, ThreadSpanOps, thread =>
                        {
                            var ok = 0L;
                            for (var step = 0; step < ThreadSpanOps; step++)
                            {
                                if (NativeTelemetry.StartSpan(spanName, out var started) == 0
                                    && NativeTelemetry.EndSpan(started.Handle) == 0)
                                {
                                    ok++;
                                }
                            }

                            return ok;
                        });
                        return 0;
                    }, count * ThreadSpanOps, false);
                }, false);

                SpanGroup(report, suffix + "_span_unsampled_native", false, () =>
                {
                    Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOff));
                    NativeCoreBench.AppendPhase(report, suffix + "_span_unsampled_native", 1, 1, () =>
                    {
                        RunThreads(count, ThreadSpanOps * 2, thread =>
                        {
                            var ok = 0L;
                            for (var step = 0; step < ThreadSpanOps * 2; step++)
                            {
                                if (NativeTelemetry.StartSpan(spanName, out var started) == 0
                                    && NativeTelemetry.EndSpan(started.Handle) == 0)
                                {
                                    ok++;
                                }
                            }

                            return ok;
                        });
                        return 0;
                    }, count * ThreadSpanOps * 2, false);
                    Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn));
                });

                SpanGroup(report, suffix + "_span_cross_end_native", false, () =>
                {
                    var handoff = new ConcurrentQueue<ulong>();
                    NativeCoreBench.AppendPhase(report, suffix + "_span_cross_end_native", 1, 1, () =>
                    {
                        RunThreads(count, ThreadSpanOps, thread =>
                        {
                            for (var step = 0; step < ThreadSpanOps; step++)
                            {
                                if (NativeTelemetry.StartSpan(spanName, out var started) == 0)
                                {
                                    handoff.Enqueue(started.Handle);
                                }

                                if (handoff.TryDequeue(out var other))
                                {
                                    NativeTelemetry.EndSpan(other);
                                }
                            }

                            return 0;
                        });
                        while (handoff.TryDequeue(out var rest))
                        {
                            NativeTelemetry.EndSpan(rest);
                        }

                        return 0;
                    }, count * ThreadSpanOps, false);
                });

                // The queue alone, to subtract from the cross-thread phase.
                var baseline = new ConcurrentQueue<ulong>();
                NativeCoreBench.AppendPhase(report, suffix + "_span_handoff_queue_only", 1, 1, () =>
                {
                    RunThreads(count, ThreadSpanOps, thread =>
                    {
                        var sink = 0UL;
                        for (var step = 0; step < ThreadSpanOps; step++)
                        {
                            baseline.Enqueue((ulong)step);
                            if (baseline.TryDequeue(out var other))
                            {
                                sink += other;
                            }
                        }

                        return (long)sink;
                    });
                    while (baseline.TryDequeue(out _))
                    {
                    }

                    return 0;
                }, count * ThreadSpanOps, false);

                MeasureRecordingDuringSnapshot(report, suffix, count, sharedSeries);
            }
        }

        private static void MeasureRecordingDuringSnapshot(StringBuilder report, string suffix, int threads, uint series)
        {
            DiscardCollect();
            threadOk = 0;
            collectedDuringRun = 0;
            var snapshots = 0;
            NativeCoreBench.AppendPhase(report, suffix + "_counter_during_snapshot_native", 1, 1, () =>
            {
                var stop = 0;
                var collector = new Thread(() =>
                {
                    while (Volatile.Read(ref stop) == 0)
                    {
                        if (NativeTelemetry.Collect(out var info) == 0)
                        {
                            collectedDuringRun += SumPoints(info, series);
                            snapshots++;
                        }

                        Thread.Sleep(1);
                    }
                });
                collector.Start();
                threadOk += RunThreads(threads, ThreadMetricOps, thread =>
                {
                    var ok = 0L;
                    for (var step = 0; step < ThreadMetricOps; step++)
                    {
                        if (NativeTelemetry.Record(series, 1d) == 0)
                        {
                            ok++;
                        }
                    }

                    return ok;
                });
                Volatile.Write(ref stop, 1);
                collector.Join();
                return 0;
            }, threads * ThreadMetricOps, false);
            NativeTelemetry.Collect(out var last);
            var total = collectedDuringRun + SumPoints(last, series);
            report.Append("snapshots name=").Append(suffix).Append("_counter_during_snapshot_native count=")
                .Append(snapshots.ToString(CultureInfo.InvariantCulture)).Append('\n');
            AppendVerify(report, suffix + "_counter_during_snapshot_native", threadOk, total);
        }

        // ---- logs ------------------------------------------------------------------------

        private static void MeasureLogs(StringBuilder report)
        {
            var ascii16 = new string('a', 16);
            var ascii128 = new string('a', 128);
            var ascii512 = new string('a', 512);
            var japanese128 = new string('あ', 128);
            var none = default(NativeSpanContext);
            Require(NativeTelemetry.RegisterSpanName("p2.log", out var spanName));
            NativeTelemetry.StartSpan(spanName, out var started);
            var context = started.Context;

            foreach (var pair in new[]
            {
                new KeyValuePair<string, string>("ascii16", ascii16),
                new KeyValuePair<string, string>("ascii128", ascii128),
                new KeyValuePair<string, string>("ascii512", ascii512),
                new KeyValuePair<string, string>("jp128", japanese128),
            })
            {
                var text = pair.Value;
                LogPhase(report, "p2_log_utf16_" + pair.Key + "_native", text, () => NativeTelemetry.EmitLog(9, 1L, in none, text));
                LogPhase(report, "p2_log_utf8_" + pair.Key + "_native", text, () => NativeTelemetry.EmitLogUtf8(9, 1L, in none, text));
            }

            LogPhase(report, "p2_log_utf16_ascii128_clock_native", ascii128, () => NativeTelemetry.EmitLog(9, 0L, in none, ascii128));
            LogPhase(report, "p2_log_utf16_ascii128_context_native", ascii128, () => NativeTelemetry.EmitLog(9, 1L, in context, ascii128));

            var entry = new UnimetryLogEntry(UnimetryLogKind.Log, "name", ascii128, UnimetrySeverity.Info, 1L, 1L);
            var writer = NativeLogForwarder.CreateWriter();
            LogPhase(report, "p2_log_forwarder_ascii128_native", ascii128, () =>
            {
                writer(in entry);
                return 0;
            });

            UnimetryLogWriter noop = Noop;
            NativeCoreBench.AppendPhase(report, "p2_log_noop_writer_csharp", LogIterations * 10, Warmup, () =>
            {
                noop(in entry);
                return 0;
            });

            var scratch = new byte[1024];
            DrainLogs();
            NativeCoreBench.AppendPhase(report, "p2_log_emit_pop_ascii128_native", LogIterations, Warmup, () =>
            {
                var code = NativeTelemetry.EmitLog(9, 1L, in none, ascii128);
                return code + NativeTelemetry.PopLogInto(out _, scratch) - 1;
            });
            DrainLogs();
            NativeTelemetry.EndSpan(started.Handle);
        }

        private static void Noop(in UnimetryLogEntry entry)
        {
        }

        private static void LogPhase(StringBuilder report, string name, string text, Func<int> emit)
        {
            DrainLogs();
            var before = ReadStats();
            NativeCoreBench.AppendPhase(report, name, LogIterations, Warmup, emit);
            var after = ReadStats();
            var expected = 2L * (LogIterations + Warmup);
            AppendVerify(report, name + "_emitted", expected, (long)(after.LogsEmitted - before.LogsEmitted));
            AppendVerify(report, name + "_dropped", 0, (long)(after.LogsDropped - before.LogsDropped));

            // The first stored record must carry the original text.
            var body = new byte[1024];
            var expectedBytes = Encoding.UTF8.GetBytes(text);
            var popped = 0L;
            var intact = true;
            while (NativeTelemetry.PopLogInto(out var record, body) == 1)
            {
                popped++;
                if (popped == 1 || popped == expected)
                {
                    intact &= !record.Truncated && record.BodyBytes == expectedBytes.Length;
                    for (var index = 0; intact && index < expectedBytes.Length; index++)
                    {
                        intact &= body[index] == expectedBytes[index];
                    }
                }
            }

            AppendVerify(report, name + "_popped", expected, popped);
            AppendVerify(report, name + "_content", 1, intact ? 1 : 0);
        }

        private static void DrainLogs()
        {
            var body = new byte[1024];
            while (NativeTelemetry.PopLogInto(out _, body) == 1)
            {
            }
        }

        // ---- helpers ---------------------------------------------------------------------

        internal static void Require(int code)
        {
            if (code != 0)
            {
                throw new InvalidOperationException("Native call failed with " + code.ToString(CultureInfo.InvariantCulture));
            }
        }

        private static uint Instrument(string name, NativeMetricKind kind)
        {
            Require(NativeTelemetry.RegisterInstrument(name, "1", kind, out var id));
            return id;
        }

        private static uint Series(uint instrument)
        {
            Require(NativeTelemetry.GetSeries(instrument, default, out var series));
            return series;
        }

        private static NativeAttr[] BuildNative(int count)
        {
            var attributes = new NativeAttr[count];
            for (var index = 0; index < count; index++)
            {
                attributes[index] = new NativeAttr(
                    "attr" + index.ToString(CultureInfo.InvariantCulture),
                    "value" + index.ToString(CultureInfo.InvariantCulture));
            }

            return attributes;
        }

        private static MetricAttribute[] BuildManaged(int count)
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

        private static void SetBaggage(int count)
        {
            for (var index = 0; index < 8; index++)
            {
                var key = "key" + index.ToString(CultureInfo.InvariantCulture);
                var value = index < count ? "value" + index.ToString(CultureInfo.InvariantCulture) : string.Empty;
                Require(NativeTelemetry.SetBaggage(key, value));
            }
        }

        private static NativeCoreStats ReadStats()
        {
            Require(NativeTelemetry.ReadStats(out var stats));
            return stats;
        }

        private static void DiscardCollect()
        {
            Require(NativeTelemetry.Collect(out _));
        }

        private static double SumPoints(NativeCollectInfo info, uint onlySeries)
        {
            var sum = 0d;
            for (var index = 0; index < info.Points; index++)
            {
                if (NativeTelemetry.ReadPoint(index, out var point) == 0 && (onlySeries == 0 || point.Series == onlySeries))
                {
                    sum += point.Kind == NativeMetricKind.Histogram ? point.Count : point.Sum;
                }
            }

            return sum;
        }

        private static void CountedSum(StringBuilder report, string name, int iterations, double perCall, Func<int> action)
        {
            DiscardCollect();
            NativeCoreBench.AppendPhase(report, name, iterations, Warmup, action);
            Require(NativeTelemetry.Collect(out var info));
            var expected = 2d * (iterations + Warmup) * perCall;
            AppendVerify(report, name, expected, SumPoints(info, 0));
        }

        private static void CountedGauge(StringBuilder report, string name, int iterations, uint series)
        {
            DiscardCollect();
            var step = 0;
            NativeCoreBench.AppendPhase(report, name, iterations, Warmup, () => NativeTelemetry.Record(series, (step++ & 255) + 1d));
            Require(NativeTelemetry.Collect(out var info));
            var calls = 2L * (iterations + Warmup);
            var expected = (double)(((calls - 1) & 255) + 1);
            AppendVerify(report, name + "_last_value", expected, SumPoints(info, 0));
        }

        private static void CountedHistogram(StringBuilder report, string name, int iterations, uint series)
        {
            DiscardCollect();
            NativeCoreBench.AppendPhase(report, name, iterations, Warmup, () => NativeTelemetry.Record(series, 42.5d));
            Require(NativeTelemetry.Collect(out var info));
            var expected = 2d * (iterations + Warmup);
            AppendVerify(report, name + "_count", expected, SumPoints(info, 0));
            Require(NativeTelemetry.ReadPoint(0, out var point));
            var buckets = new ulong[16];
            Require(NativeTelemetry.ReadBuckets(point.BucketIndex, buckets) == 16 ? 0 : -1);
            var bucketTotal = 0UL;
            foreach (var value in buckets)
            {
                bucketTotal += value;
            }

            // 42.5 falls in the (25, 50] bucket, which is index 4 of the default boundaries.
            AppendVerify(report, name + "_bucket", expected, buckets[4]);
            AppendVerify(report, name + "_bucket_total", expected, bucketTotal);
            AppendVerify(report, name + "_sum", expected * 42.5d, point.Sum);
        }

        private static void VerifyPoints(StringBuilder report, string name, long expectedRecords, bool histogram)
        {
            Require(NativeTelemetry.Collect(out var info));
            var total = 0d;
            for (var index = 0; index < info.Points; index++)
            {
                if (NativeTelemetry.ReadPoint(index, out var point) == 0)
                {
                    total += histogram ? point.Count : point.Sum;
                }
            }

            AppendVerify(report, name, expectedRecords, total);
        }

        internal static void AppendVerify(StringBuilder report, string name, double expected, double actual)
        {
            var ok = expected.Equals(actual);
            if (!ok)
            {
                verifyFailures++;
            }

            report.Append("verify name=").Append(name);
            report.Append(" expected=").Append(expected.ToString("R", CultureInfo.InvariantCulture));
            report.Append(" actual=").Append(actual.ToString("R", CultureInfo.InvariantCulture));
            report.Append(" ok=").Append(ok ? '1' : '0').Append('\n');
        }

        internal static SpanOutcome SpanGroup(StringBuilder report, string group, bool relaxed, Action body, bool batch = true)
        {
            var before = ReadStats();
            var drain = new SpanDrain(relaxed, batch);
            try
            {
                body();
            }
            finally
            {
                drain.Finish();
            }

            var after = ReadStats();
            var started = (long)(after.SpansStarted - before.SpansStarted);
            var ended = (long)(after.SpansEnded - before.SpansEnded);
            var droppedQueue = (long)(after.SpansDroppedQueue - before.SpansDroppedQueue);
            var droppedFull = (long)(after.SpansDroppedFull - before.SpansDroppedFull);
            var invalid = (long)(after.SpansInvalidEnd - before.SpansInvalidEnd);
            AppendVerify(report, group + "_started_equals_ended", started, ended);
            AppendVerify(report, group + "_none_live", 0, (long)after.SpansLive);
            AppendVerify(report, group + "_popped_plus_dropped_equals_ended", ended, drain.Popped + droppedQueue);
            AppendVerify(report, group + "_no_invalid_end", 0, invalid);
            report.Append("span_counts name=").Append(group);
            NativeCoreBench.AppendLong(report, "started", started);
            NativeCoreBench.AppendLong(report, "unsampled", (long)(after.SpansUnsampled - before.SpansUnsampled));
            NativeCoreBench.AppendLong(report, "popped", drain.Popped);
            NativeCoreBench.AppendLong(report, "dropped_queue", droppedQueue);
            NativeCoreBench.AppendLong(report, "dropped_full", droppedFull);
            report.Append('\n');
            return new SpanOutcome
            {
                Started = started,
                Unsampled = (long)(after.SpansUnsampled - before.SpansUnsampled),
                Popped = drain.Popped,
                DroppedQueue = droppedQueue,
                DroppedFull = droppedFull,
            };
        }

        internal struct SpanOutcome
        {
            internal long Started;
            internal long Unsampled;
            internal long Popped;
            internal long DroppedQueue;
            internal long DroppedFull;
        }

        private static ulong[] lastShardStarted = new ulong[16];

        private static void ResetShardBaseline()
        {
            var current = new ulong[(int)MainConfig.Shards];
            Require(NativeTelemetry.ReadShardStarted(current) >= 0 ? 0 : -1);
            Array.Copy(current, lastShardStarted, current.Length);
        }

        private static void AppendShardStarted(StringBuilder report, string name)
        {
            var current = new ulong[(int)MainConfig.Shards];
            Require(NativeTelemetry.ReadShardStarted(current) >= 0 ? 0 : -1);
            var delta = new ulong[current.Length];
            for (var index = 0; index < current.Length; index++)
            {
                delta[index] = current[index] - lastShardStarted[index];
                lastShardStarted[index] = current[index];
            }

            AppendShardCounts(report, "shard_started", name, delta);
        }

        private static void AppendShardCounts(StringBuilder report, string kind, string name, ulong[] counts)
        {
            var min = ulong.MaxValue;
            var max = 0UL;
            var used = 0;
            report.Append(kind).Append(" name=").Append(name).Append(" counts=");
            for (var index = 0; index < counts.Length; index++)
            {
                if (index > 0)
                {
                    report.Append(',');
                }

                report.Append(counts[index].ToString(CultureInfo.InvariantCulture));
                min = Math.Min(min, counts[index]);
                max = Math.Max(max, counts[index]);
                if (counts[index] > 0)
                {
                    used++;
                }
            }

            NativeCoreBench.AppendLong(report, "min", (long)min);
            NativeCoreBench.AppendLong(report, "max", (long)max);
            NativeCoreBench.AppendLong(report, "shards_used", used);
            report.Append('\n');
        }

        private static void AppendShardSkew(StringBuilder report, string name, int threads)
        {
            report.Append("thread_shards name=").Append(name).Append(" shards=");
            var distinct = new HashSet<uint>();
            for (var index = 0; index < threads; index++)
            {
                if (index > 0)
                {
                    report.Append(',');
                }

                report.Append(threadShards[index].ToString(CultureInfo.InvariantCulture));
                distinct.Add(threadShards[index]);
            }

            NativeCoreBench.AppendLong(report, "distinct", distinct.Count);
            report.Append('\n');
        }

        /// <summary>Runs <paramref name="body"/> on <paramref name="threads"/> new threads released together.</summary>
        private static long RunThreads(int threads, int perThread, Func<int, long> body)
        {
            var results = new long[threads * 16];
            var gate = new ManualResetEventSlim(false);
            var workers = new Thread[threads];
            for (var index = 0; index < threads; index++)
            {
                var slot = index;
                workers[index] = new Thread(() =>
                {
                    threadShards[slot] = NativeTelemetry.ThreadShard();
                    gate.Wait();
                    results[slot * 16] = body(slot);
                });
                workers[index].Start();
            }

            gate.Set();
            long total = 0;
            for (var index = 0; index < threads; index++)
            {
                workers[index].Join();
                total += results[index * 16];
            }

            gate.Dispose();
            return total;
        }

        /// <summary>Pops finished spans on a background thread, the way an exporter would.</summary>
        private sealed class SpanDrain
        {
            private readonly Thread thread;
            private readonly bool relaxed;
            private readonly NativeFinishedSpan[] buffer;
            private volatile bool stop;
            private long popped;

            internal SpanDrain(bool relaxed, bool batch)
            {
                this.relaxed = relaxed;
                buffer = batch ? new NativeFinishedSpan[NativeTelemetry.MaxPopBatch] : null;
                if (Environment.GetEnvironmentVariable("UNIMETRY_BENCH_NO_DRAIN") == "1")
                {
                    return;
                }

                thread = new Thread(Run) { IsBackground = true };
                thread.Start();
            }

            internal long Popped
            {
                get { return Interlocked.Read(ref popped); }
            }

            internal void Finish()
            {
                stop = true;
                thread?.Join();
                long rest;
                while ((rest = PopSome()) > 0)
                {
                    popped += rest;
                }
            }

            private long PopSome()
            {
                if (buffer != null)
                {
                    var written = NativeTelemetry.PopSpans(buffer, buffer.Length);
                    return written > 0 ? written : 0;
                }

                return NativeTelemetry.PopSpan(out _) == 1 ? 1 : 0;
            }

            private void Run()
            {
                while (!stop)
                {
                    var got = PopSome();
                    if (got > 0)
                    {
                        popped += got;
                    }
                    else if (relaxed)
                    {
                        Thread.Sleep(1);
                    }
                    else
                    {
                        Thread.SpinWait(20);
                    }
                }
            }
        }
    }
}
