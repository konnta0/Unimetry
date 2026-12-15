using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Phase 5 regression: recording with the native exporter on (null sink, callback sink, durable
    /// queue). The shipping runtime does not use this.
    /// </summary>
    public static unsafe class NativeCorePhase5Scenarios
    {
        private const int LatencySamples = 2000;
        private const int CallbackSpans = 256;
        private const int ReleaseFrameSeconds = 30;
        private const int DevelopmentFrameSeconds = 5;
        private const int FramesPerSecond = 60;
        private const int SpansPerFrame = 100;
        private const long OverBudgetMicroseconds = 16667L;
        private const long SlowFrameListThresholdUs = 100L;
        private const int MaxSlowFramesListed = 40;
        private const int AllocProbeIterations = 2000;
        private const int AllocWarmupIterations = 32;
        private const int PositiveControlBytes = 256 * 1024;

        private static NativeExportSend countingSend;
        private static long countingOk;
        private static long countingBytes;
        private static int countingFailNext;

        /// <summary>Runs Phase 5 exporter-on scenarios and returns one text report.</summary>
        /// <returns>The report text.</returns>
        public static string Measure()
        {
            var report = new StringBuilder(32768);
            NativeCorePhase2Scenarios.verifyFailures = 0;
            var development = UnityEngine.Debug.isDebugBuild;
            var frameSeconds = development ? DevelopmentFrameSeconds : ReleaseFrameSeconds;
            report.Append("runtime=").Append(NativeCoreBench.RuntimeName).Append('\n');
            report.Append("unity=").Append(Application.unityVersion).Append('\n');
            report.Append("debug_build=").Append(development ? '1' : '0').Append('\n');
            report.Append("timing_role=").Append(development ? "diagnostic" : "pass_fail").Append('\n');
            report.Append("scenarios=export_null,export_callback,export_disk,alloc_protocol,queue_overflow,export_frames_off_on").Append('\n');
            report.Append("abi=").Append(NativeCoreProbe.AbiVersion.ToString(CultureInfo.InvariantCulture)).Append('\n');
            report.Append("frame_seconds=").Append(frameSeconds.ToString(CultureInfo.InvariantCulture)).Append('\n');
            report.Append("spans_per_frame=").Append(SpansPerFrame.ToString(CultureInfo.InvariantCulture)).Append('\n');

            try
            {
                Require(NativeTelemetry.Shutdown());
                Require(NativeTelemetry.Init(in NativeCorePhase2Scenarios.MainConfig));
                MeasureNullExporterOn(report);
                MeasureCallbackExporter(report);
                MeasureDiskOverflow(report);
                MeasureAllocationProtocol(report, development);
                MeasureQueueOverflow(report, development);
                MeasureFramesOffThenOn(report, frameSeconds);
            }
            finally
            {
                NativeTelemetry.StopExport();
                NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn);
                NativeTraceContext.Clear();
                NativeTelemetry.Shutdown();
            }

            report.Append("verify_failures=")
                .Append(NativeCorePhase2Scenarios.verifyFailures.ToString(CultureInfo.InvariantCulture))
                .Append('\n');
            return report.ToString();
        }

        private static void MeasureNullExporterOn(StringBuilder report)
        {
            Require(NativeTelemetry.StartNullExport(new NativeExportConfig
            {
                Flags = NativeExportFlags.None,
                PollMs = 5,
                MaxRetries = 0,
                ServiceName = "unimetry-phase5",
            }));

            Require(NativeTelemetry.RegisterSpanName("p5.export.span", out var spanName));
            LatencyRow(report, "p5_lat_span_export_on", spanName, sampled: true);
            Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOff));
            LatencyRow(report, "p5_lat_span_unsampled_export_on", spanName, sampled: false);
            Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn));

            Thread.Sleep(50);
            Require(NativeTelemetry.ReadExportStats(out var stats));
            AppendVerify(report, "p5_null_exported_spans_gt0", 1, stats.ExportedSpans > 0 ? 1 : 0);
            AppendVerify(report, "p5_null_export_failures_eq0", 0, (long)stats.ExportFailures);
            report.Append("export_stats exported_batches=").Append(stats.ExportedBatches.ToString(CultureInfo.InvariantCulture));
            report.Append(" exported_spans=").Append(stats.ExportedSpans.ToString(CultureInfo.InvariantCulture));
            report.Append(" wakeups=").Append(stats.Wakeups.ToString(CultureInfo.InvariantCulture)).Append('\n');
            Require(NativeTelemetry.StopExport());
        }

        private static void MeasureCallbackExporter(StringBuilder report)
        {
            countingSend = CountingSend;
            Interlocked.Exchange(ref countingOk, 0);
            Interlocked.Exchange(ref countingBytes, 0);
            Interlocked.Exchange(ref countingFailNext, 0);

            Require(NativeTelemetry.StartCallbackExport(
                new NativeExportConfig
                {
                    Flags = NativeExportFlags.None,
                    PollMs = 5,
                    MaxRetries = 0,
                    TracesEndpoint = "http://127.0.0.1:9/v1/traces",
                    ServiceName = "unimetry-phase5-cb",
                },
                countingSend));

            Require(NativeTelemetry.RegisterSpanName("p5.callback.span", out var spanName));
            for (var index = 0; index < CallbackSpans; index++)
            {
                Require(NativeTelemetry.StartSpan(spanName, out var started));
                Require(NativeTelemetry.EndSpan(started.Handle));
            }

            for (var wait = 0; wait < 200 && Interlocked.Read(ref countingOk) < 1; wait++)
            {
                Thread.Sleep(5);
            }

            Require(NativeTelemetry.ReadExportStats(out var stats));
            AppendVerify(report, "p5_callback_ok_gt0", 1, Interlocked.Read(ref countingOk) > 0 ? 1 : 0);
            AppendVerify(report, "p5_callback_exported_spans_gt0", 1, stats.ExportedSpans > 0 ? 1 : 0);
            report.Append("callback_ok=").Append(Interlocked.Read(ref countingOk).ToString(CultureInfo.InvariantCulture));
            report.Append(" callback_bytes=").Append(Interlocked.Read(ref countingBytes).ToString(CultureInfo.InvariantCulture));
            report.Append(" exported_spans=").Append(stats.ExportedSpans.ToString(CultureInfo.InvariantCulture)).Append('\n');
            Require(NativeTelemetry.StopExport());
        }

        private static void MeasureDiskOverflow(StringBuilder report)
        {
            var directory = Path.Combine(Application.temporaryCachePath, "unimetry-phase5-disk");
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }

            Directory.CreateDirectory(directory);
            var queuePath = Path.Combine(directory, "queue.bin");
            countingSend = CountingSend;
            Interlocked.Exchange(ref countingOk, 0);
            Interlocked.Exchange(ref countingBytes, 0);
            Interlocked.Exchange(ref countingFailNext, int.MaxValue / 4);

            Require(NativeTelemetry.StartCallbackExport(
                new NativeExportConfig
                {
                    Flags = NativeExportFlags.Disk,
                    PollMs = 5,
                    MaxRetries = 0,
                    DiskPath = queuePath,
                    DiskMaxBytes = 64 * 1024,
                    TracesEndpoint = "http://127.0.0.1:9/v1/traces",
                    ServiceName = "unimetry-phase5-disk",
                },
                countingSend));

            Require(NativeTelemetry.RegisterSpanName("p5.disk.span", out var spanName));
            for (var index = 0; index < 128; index++)
            {
                Require(NativeTelemetry.StartSpan(spanName, out var started));
                Require(NativeTelemetry.EndSpan(started.Handle));
            }

            for (var wait = 0; wait < 200; wait++)
            {
                Require(NativeTelemetry.ReadExportStats(out var mid));
                if (mid.DiskEnqueued > 0 || mid.ExportFailures > 0)
                {
                    break;
                }

                Thread.Sleep(5);
            }

            Require(NativeTelemetry.ReadExportStats(out var stats));
            AppendVerify(report, "p5_disk_enqueued_gt0", 1, stats.DiskEnqueued > 0 ? 1 : 0);
            report.Append("disk_enqueued=").Append(stats.DiskEnqueued.ToString(CultureInfo.InvariantCulture));
            report.Append(" disk_dropped=").Append(stats.DiskDropped.ToString(CultureInfo.InvariantCulture));
            report.Append(" export_failures=").Append(stats.ExportFailures.ToString(CultureInfo.InvariantCulture)).Append('\n');
            Require(NativeTelemetry.StopExport());

            try
            {
                Directory.Delete(directory, true);
            }
            catch
            {
                // Best-effort cleanup of the durable queue directory.
            }
        }

        private static void MeasureAllocationProtocol(StringBuilder report, bool development)
        {
            Require(NativeTelemetry.RegisterSpanName("p5.alloc.span", out var spanName));

            // Positive control: prove GC.Alloc probe works in this player.
            var control = ManagedAllocationProbe.MeasureRaw(
                () =>
                {
                    var block = new byte[PositiveControlBytes];
                    block[0] = 1;
                    block[PositiveControlBytes - 1] = 2;
                    GC.KeepAlive(block);
                },
                1);
            report.Append("alloc_control name=positive_256kib");
            report.Append(" gc_alloc_count=").Append(control.Count.ToString(CultureInfo.InvariantCulture));
            report.Append(" gc_alloc_marker=").Append(control.Bytes.ToString(CultureInfo.InvariantCulture));
            report.Append(" available=").Append(control.IsAvailable ? '1' : '0').Append('\n');
            if (development)
            {
                AppendVerify(report, "p5_alloc_probe_available", 1, control.IsAvailable ? 1 : 0);
                AppendVerify(report, "p5_alloc_probe_positive_control_count_gt0", 1, control.Count > 0 ? 1 : 0);
            }

            // Record path only (exporter off), drain in background. Warmup vs steady managed alloc.
            var drain = new FrameSpanDrain();
            try
            {
                AppendRecordPathAlloc(report, "record_path_export_off", spanName, development);
            }
            finally
            {
                drain.Finish();
            }

            // Record path with null exporter on: main-thread managed vs native (worker) alloc deltas.
            Require(NativeTelemetry.StartNullExport(new NativeExportConfig
            {
                Flags = NativeExportFlags.None,
                PollMs = 5,
                MaxRetries = 0,
                ServiceName = "unimetry-phase5-alloc",
            }));
            try
            {
                AppendRecordPathAlloc(report, "record_path_export_on", spanName, development);
                Thread.Sleep(100);
                Require(NativeTelemetry.ReadExportStats(out var stats));
                AppendVerify(report, "p5_alloc_export_on_exported_spans_gt0", 1, stats.ExportedSpans > 0 ? 1 : 0);
            }
            finally
            {
                Require(NativeTelemetry.StopExport());
            }
        }

        private static void AppendRecordPathAlloc(StringBuilder report, string name, uint spanName, bool development)
        {
            // Fresh registrations can allocate once; discard before measuring warm-up of the hot path.
            OneFrame(spanName);

            ReadRust(out var rustWarmBeforeCount, out var rustWarmBeforeBytes);
            var warmupManaged = ManagedAllocationProbe.MeasureRaw(() => OneFrame(spanName), AllocWarmupIterations);
            ReadRust(out var rustWarmAfterCount, out var rustWarmAfterBytes);

            ReadRust(out var rustSteadyBeforeCount, out var rustSteadyBeforeBytes);
            var clock = Stopwatch.StartNew();
            var steadyManaged = ManagedAllocationProbe.MeasureRaw(() => OneFrame(spanName), AllocProbeIterations);
            clock.Stop();
            ReadRust(out var rustSteadyAfterCount, out var rustSteadyAfterBytes);
            Thread.Sleep(50);
            ReadRust(out var rustSettleCount, out var rustSettleBytes);

            report.Append("alloc_record name=").Append(name);
            report.Append(" phase=warmup");
            report.Append(" iterations=").Append(AllocWarmupIterations.ToString(CultureInfo.InvariantCulture));
            report.Append(" managed_gc_alloc_count=").Append(warmupManaged.Count.ToString(CultureInfo.InvariantCulture));
            report.Append(" managed_available=").Append(warmupManaged.IsAvailable ? '1' : '0');
            report.Append(" rust_alloc_count=").Append((rustWarmAfterCount - rustWarmBeforeCount).ToString(CultureInfo.InvariantCulture));
            report.Append(" rust_alloc_bytes=").Append((rustWarmAfterBytes - rustWarmBeforeBytes).ToString(CultureInfo.InvariantCulture));
            report.Append('\n');

            report.Append("alloc_record name=").Append(name);
            report.Append(" phase=steady");
            report.Append(" iterations=").Append(AllocProbeIterations.ToString(CultureInfo.InvariantCulture));
            report.Append(" managed_gc_alloc_count=").Append(steadyManaged.Count.ToString(CultureInfo.InvariantCulture));
            report.Append(" managed_available=").Append(steadyManaged.IsAvailable ? '1' : '0');
            report.Append(" rust_alloc_count=").Append((rustSteadyAfterCount - rustSteadyBeforeCount).ToString(CultureInfo.InvariantCulture));
            report.Append(" rust_alloc_bytes=").Append((rustSteadyAfterBytes - rustSteadyBeforeBytes).ToString(CultureInfo.InvariantCulture));
            report.Append(" rust_alloc_count_after_settle=").Append((rustSettleCount - rustSteadyBeforeCount).ToString(CultureInfo.InvariantCulture));
            report.Append(" rust_alloc_bytes_after_settle=").Append((rustSettleBytes - rustSteadyBeforeBytes).ToString(CultureInfo.InvariantCulture));
            report.Append(" record_ns_per_frame=")
                .Append((clock.ElapsedTicks * 1_000_000_000L / Stopwatch.Frequency / AllocProbeIterations)
                    .ToString(CultureInfo.InvariantCulture));
            report.Append('\n');

            if (development && steadyManaged.IsAvailable)
            {
                AppendVerify(report, "p5_" + name + "_steady_managed_alloc_eq0", 0, steadyManaged.Count);
            }
        }

        private static void ReadRust(out ulong count, out ulong bytes)
        {
            NativeCoreProbe.ReadAllocationCounters(out count, out bytes, out _, out _);
        }

        private static void MeasureQueueOverflow(StringBuilder report, bool development)
        {
            // Tiny finished-span queues, no drain and no exporter: ends must drop without blocking.
            var overflowConfig = new NativeConfig
            {
                Shards = 1,
                SpanSlotsPerShard = 64,
                SpanQueuePerShard = 8,
                MaxSpanNames = 32,
                MaxSeries = 32,
                MaxHistogramSeries = 8,
                MaxAttributes = 8,
            };
            Require(NativeTelemetry.Shutdown());
            Require(NativeTelemetry.Init(in overflowConfig));
            Require(NativeTelemetry.RegisterSpanName("p5.overflow.span", out var spanName));

            const int attempts = 256;
            var managed = ManagedAllocationProbe.MeasureRaw(
                () =>
                {
                    if (NativeTelemetry.StartSpan(spanName, out var started) == 0)
                    {
                        NativeTelemetry.EndSpan(started.Handle);
                    }
                },
                attempts);

            var clock = Stopwatch.StartNew();
            for (var index = 0; index < attempts; index++)
            {
                if (NativeTelemetry.StartSpan(spanName, out var started) == 0)
                {
                    NativeTelemetry.EndSpan(started.Handle);
                }
            }

            clock.Stop();
            Require(NativeTelemetry.ReadStats(out var stats));
            var elapsedMs = clock.ElapsedMilliseconds;
            report.Append("queue_overflow attempts=").Append(attempts.ToString(CultureInfo.InvariantCulture));
            report.Append(" dropped_queue=").Append(stats.SpansDroppedQueue.ToString(CultureInfo.InvariantCulture));
            report.Append(" dropped_full=").Append(stats.SpansDroppedFull.ToString(CultureInfo.InvariantCulture));
            report.Append(" ended=").Append(stats.SpansEnded.ToString(CultureInfo.InvariantCulture));
            report.Append(" live=").Append(stats.SpansLive.ToString(CultureInfo.InvariantCulture));
            report.Append(" elapsed_ms=").Append(elapsedMs.ToString(CultureInfo.InvariantCulture));
            report.Append(" managed_gc_alloc_count=").Append(managed.Count.ToString(CultureInfo.InvariantCulture));
            report.Append(" managed_available=").Append(managed.IsAvailable ? '1' : '0').Append('\n');

            // elapsed_ms may be 0 at millisecond resolution; also record Stopwatch ticks.
            var elapsedTicks = clock.ElapsedTicks;
            var tickBudget = Stopwatch.Frequency / 100; // 10 ms high-resolution bound
            report.Append("queue_overflow_hr elapsed_ticks=").Append(elapsedTicks.ToString(CultureInfo.InvariantCulture));
            report.Append(" tick_budget_10ms=").Append(tickBudget.ToString(CultureInfo.InvariantCulture));
            report.Append(" frequency=").Append(Stopwatch.Frequency.ToString(CultureInfo.InvariantCulture)).Append('\n');

            AppendVerify(report, "p5_overflow_dropped_queue_gt0", 1, stats.SpansDroppedQueue > 0 ? 1 : 0);
            AppendVerify(report, "p5_overflow_elapsed_under_2000ms", 1, elapsedMs < 2000 ? 1 : 0);
            AppendVerify(report, "p5_overflow_elapsed_under_10ms_hr", 1, elapsedTicks < tickBudget ? 1 : 0);
            if (development && managed.IsAvailable)
            {
                AppendVerify(report, "p5_overflow_managed_alloc_eq0", 0, managed.Count);
            }

            Require(NativeTelemetry.Shutdown());
            Require(NativeTelemetry.Init(in NativeCorePhase2Scenarios.MainConfig));
        }

        private static void MeasureFramesOffThenOn(StringBuilder report, int frameSeconds)
        {
            Require(NativeTelemetry.RegisterSpanName("p5.frames.span", out var spanName));

            // Same binary, same process: OFF (batch-pop drain) then ON (null exporter).
            var drain = new FrameSpanDrain();
            try
            {
                RunFrameSeries(report, "p5_frames_native_span_export_off", spanName, exporterOn: false, frameSeconds);
            }
            finally
            {
                drain.Finish();
            }

            Require(NativeTelemetry.StartNullExport(new NativeExportConfig
            {
                Flags = NativeExportFlags.None,
                PollMs = 5,
                MaxRetries = 0,
                ServiceName = "unimetry-phase5-frames",
            }));
            try
            {
                RunFrameSeries(report, "p5_frames_native_span_export_on", spanName, exporterOn: true, frameSeconds);
                Thread.Sleep(50);
                Require(NativeTelemetry.ReadExportStats(out var stats));
                AppendVerify(report, "p5_frames_exported_spans_gt0", 1, stats.ExportedSpans > 0 ? 1 : 0);
            }
            finally
            {
                Require(NativeTelemetry.StopExport());
            }
        }

        private static void RunFrameSeries(StringBuilder report, string name, uint spanName, bool exporterOn, int frameSeconds)
        {
            var frames = frameSeconds * FramesPerSecond;
            var work = new long[frames];
            var live = new long[frames];
            var exportBatches = exporterOn ? new long[frames] : null;
            var exportSpans = exporterOn ? new long[frames] : null;
            var exportWakeups = exporterOn ? new long[frames] : null;
            var sink = 0;
            for (var warm = 0; warm < 30; warm++)
            {
                sink += OneFrame(spanName);
            }

            ReadRust(out var rustBeforeCount, out var rustBeforeBytes);
            var origin = NativeCoreBench.MemoryPoint.Read();
            NativeExportStats exportBefore = default;
            if (exporterOn)
            {
                Require(NativeTelemetry.ReadExportStats(out exportBefore));
            }

            var frameTicks = Stopwatch.Frequency / FramesPerSecond;
            var start = Stopwatch.GetTimestamp();
            for (var frame = 0; frame < frames; frame++)
            {
                var begin = Stopwatch.GetTimestamp();
                sink += OneFrame(spanName);
                work[frame] = Stopwatch.GetTimestamp() - begin;

                Require(NativeTelemetry.ReadStats(out var core));
                live[frame] = (long)core.SpansLive;
                if (exporterOn)
                {
                    Require(NativeTelemetry.ReadExportStats(out var exp));
                    exportBatches[frame] = (long)(exp.ExportedBatches - exportBefore.ExportedBatches);
                    exportSpans[frame] = (long)(exp.ExportedSpans - exportBefore.ExportedSpans);
                    exportWakeups[frame] = (long)(exp.Wakeups - exportBefore.Wakeups);
                }

                var deadline = start + (frame + 1L) * frameTicks;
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

            Thread.Sleep(50);
            ReadRust(out var rustAfterCount, out var rustAfterBytes);
            var last = NativeCoreBench.MemoryPoint.Read();
            GC.KeepAlive(sink);

            var workSorted = (long[])work.Clone();
            Array.Sort(workSorted);
            var overBudget = 0;
            for (var index = 0; index < frames; index++)
            {
                if (ToMicroseconds(work[index]) > OverBudgetMicroseconds)
                {
                    overBudget++;
                }
            }

            report.Append("frame_series=").Append(name);
            NativeCoreBench.AppendLong(report, "frames", frames);
            NativeCoreBench.AppendLong(report, "exporter", exporterOn ? 1 : 0);
            NativeCoreBench.AppendLong(report, "work_p50_us", PercentileUs(workSorted, 0.50));
            NativeCoreBench.AppendLong(report, "work_p95_us", PercentileUs(workSorted, 0.95));
            NativeCoreBench.AppendLong(report, "work_p99_us", PercentileUs(workSorted, 0.99));
            NativeCoreBench.AppendLong(report, "work_p999_us", PercentileUs(workSorted, 0.999));
            NativeCoreBench.AppendLong(report, "work_max_us", ToMicroseconds(workSorted[frames - 1]));
            NativeCoreBench.AppendLong(report, "work_over_16667us", overBudget);
            NativeCoreBench.AppendLong(report, "live_p50", PercentileRaw(live, 0.50));
            NativeCoreBench.AppendLong(report, "live_p99", PercentileRaw(live, 0.99));
            NativeCoreBench.AppendLong(report, "live_max", MaxOf(live));
            NativeCoreBench.AppendLong(report, "gc0", last.Gen0 - origin.Gen0);
            NativeCoreBench.AppendLong(report, "rss_delta", last.Rss - origin.Rss);
            NativeCoreBench.AppendLong(report, "rust_live_delta", last.RustLive - origin.RustLive);
            NativeCoreBench.AppendLong(report, "rust_alloc_count", (long)(rustAfterCount - rustBeforeCount));
            NativeCoreBench.AppendLong(report, "rust_alloc_bytes", (long)(rustAfterBytes - rustBeforeBytes));
            NativeCoreBench.AppendLong(report, "mono_used_delta", last.MonoUsed - origin.MonoUsed);
            NativeCoreBench.AppendLong(report, "sink", sink);
            report.Append('\n');

            if (exporterOn)
            {
                Require(NativeTelemetry.ReadExportStats(out var exportAfter));
                report.Append("export_delta name=").Append(name);
                NativeCoreBench.AppendLong(report, "batches", (long)(exportAfter.ExportedBatches - exportBefore.ExportedBatches));
                NativeCoreBench.AppendLong(report, "spans", (long)(exportAfter.ExportedSpans - exportBefore.ExportedSpans));
                NativeCoreBench.AppendLong(report, "wakeups", (long)(exportAfter.Wakeups - exportBefore.Wakeups));
                NativeCoreBench.AppendLong(report, "failures", (long)(exportAfter.ExportFailures - exportBefore.ExportFailures));
                report.Append('\n');
            }

            AppendSlowFrames(report, name, work, live, exportBatches, exportSpans, exportWakeups);
        }

        private static void AppendSlowFrames(
            StringBuilder report,
            string name,
            long[] work,
            long[] live,
            long[] exportBatches,
            long[] exportSpans,
            long[] exportWakeups)
        {
            var listed = 0;
            var total = 0;
            var list = new StringBuilder();
            for (var index = 0; index < work.Length; index++)
            {
                var micro = ToMicroseconds(work[index]);
                if (micro <= SlowFrameListThresholdUs)
                {
                    continue;
                }

                total++;
                if (listed >= MaxSlowFramesListed)
                {
                    continue;
                }

                if (listed > 0)
                {
                    list.Append(',');
                }

                list.Append(index).Append(':').Append(micro).Append('@').Append(live[index]);
                if (exportBatches != null)
                {
                    list.Append('e')
                        .Append(exportBatches[index])
                        .Append('/')
                        .Append(exportSpans[index])
                        .Append('/')
                        .Append(exportWakeups[index]);
                }

                listed++;
            }

            report.Append("frame_slow name=").Append(name);
            report.Append(" over_100us=").Append(total.ToString(CultureInfo.InvariantCulture));
            report.Append(" first=").Append(list).Append('\n');
        }

        private static int OneFrame(uint spanName)
        {
            var sink = 0;
            for (var index = 0; index < SpansPerFrame; index++)
            {
                if (NativeTelemetry.StartSpan(spanName, out var started) == 0)
                {
                    sink += NativeTelemetry.EndSpan(started.Handle) == 0 ? 1 : 0;
                }
            }

            return sink;
        }

        private static long ToMicroseconds(long ticks)
        {
            return ticks * 1_000_000L / Stopwatch.Frequency;
        }

        private static long PercentileUs(long[] sortedTicks, double fraction)
        {
            return ToMicroseconds(sortedTicks[PercentileIndex(sortedTicks.Length, fraction)]);
        }

        private static long PercentileRaw(long[] values, double fraction)
        {
            var copy = (long[])values.Clone();
            Array.Sort(copy);
            return copy[PercentileIndex(copy.Length, fraction)];
        }

        private static long MaxOf(long[] values)
        {
            var max = values[0];
            for (var index = 1; index < values.Length; index++)
            {
                if (values[index] > max)
                {
                    max = values[index];
                }
            }

            return max;
        }

        private static int PercentileIndex(int length, double fraction)
        {
            var index = (int)Math.Ceiling(fraction * length) - 1;
            if (index < 0)
            {
                return 0;
            }

            if (index >= length)
            {
                return length - 1;
            }

            return index;
        }

        /// <summary>Background batch-pop drain used for the exporter-off baseline.</summary>
        private sealed class FrameSpanDrain
        {
            private readonly Thread thread;
            private readonly NativeFinishedSpan[] buffer;
            private volatile bool stop;

            internal FrameSpanDrain()
            {
                buffer = new NativeFinishedSpan[NativeTelemetry.MaxPopBatch];
                thread = new Thread(Run) { IsBackground = true };
                thread.Start();
            }

            internal void Finish()
            {
                stop = true;
                thread.Join();
                while (NativeTelemetry.PopSpans(buffer, buffer.Length) > 0)
                {
                }
            }

            private void Run()
            {
                while (!stop)
                {
                    if (NativeTelemetry.PopSpans(buffer, buffer.Length) <= 0)
                    {
                        Thread.SpinWait(20);
                    }
                }
            }
        }

        private static void LatencyRow(StringBuilder report, string name, uint spanName, bool sampled)
        {
            var samples = new long[LatencySamples];
            var ok = 0L;
            for (var sample = 0; sample < samples.Length; sample++)
            {
                var begin = Stopwatch.GetTimestamp();
                if (NativeTelemetry.StartSpan(spanName, out var started) == 0
                    && NativeTelemetry.EndSpan(started.Handle) == 0)
                {
                    ok++;
                }

                samples[sample] = Stopwatch.GetTimestamp() - begin;
            }

            var perOperation = new double[samples.Length];
            var scale = 1e9 / Stopwatch.Frequency;
            for (var index = 0; index < samples.Length; index++)
            {
                perOperation[index] = samples[index] * scale;
            }

            Array.Sort(perOperation);
            report.Append("latency name=").Append(name);
            report.Append(" threads=1 batch=1 samples=").Append(perOperation.Length.ToString(CultureInfo.InvariantCulture));
            NativeCorePhase2Scenarios.AppendNs(report, "p50_ns", perOperation, 0.50);
            NativeCorePhase2Scenarios.AppendNs(report, "p99_ns", perOperation, 0.99);
            report.Append(" ok=").Append(ok.ToString(CultureInfo.InvariantCulture));
            report.Append(" sampled=").Append(sampled ? '1' : '0').Append('\n');
        }

        [AOT.MonoPInvokeCallback(typeof(NativeExportSend))]
        private static int CountingSend(
            uint signal,
            byte* endpoint,
            int endpointLen,
            byte* body,
            int bodyLen)
        {
            _ = signal;
            if (Interlocked.Decrement(ref countingFailNext) >= 0)
            {
                return NativeCoreProbe.ErrState;
            }

            if (endpoint == null || endpointLen < 0 || body == null || bodyLen < 0)
            {
                return NativeCoreProbe.ErrArgument;
            }

            Interlocked.Increment(ref countingOk);
            Interlocked.Add(ref countingBytes, bodyLen);
            return 0;
        }

        private static void Require(int code)
        {
            if (code != 0)
            {
                throw new InvalidOperationException("native call failed: " + code.ToString(CultureInfo.InvariantCulture));
            }
        }

        private static void AppendVerify(StringBuilder report, string name, long expected, long actual)
        {
            var ok = expected == actual;
            if (!ok)
            {
                NativeCorePhase2Scenarios.verifyFailures++;
            }

            report.Append("verify name=").Append(name);
            report.Append(" expected=").Append(expected.ToString(CultureInfo.InvariantCulture));
            report.Append(" actual=").Append(actual.ToString(CultureInfo.InvariantCulture));
            report.Append(" ok=").Append(ok ? '1' : '0').Append('\n');
        }
    }
}
