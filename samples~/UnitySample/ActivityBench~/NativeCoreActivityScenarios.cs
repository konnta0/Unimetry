using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Compares <see cref="ActivitySource"/> (System.Diagnostics.DiagnosticSource) with the native core and
    /// with the managed Unimetry span path, in one process, with the same loops and the same latency
    /// method as the Phase 2 scenarios. Unity does not ship DiagnosticSource, so this assembly is only
    /// compiled when <c>Native~/core/bench/run-activity.sh</c> stages it together with the DLL.
    /// </summary>
    public static class NativeCoreActivityScenarios
    {
        private const string SourceName = "Unimetry.Bench";
        private const int Iterations = 200000;
        private const int Warmup = 2000;
        private const int LatencySamples = 40000;
        private const int SpansPerFrame = 100;

        private static readonly int[] ThreadCounts = { 1, 2, 4, 8 };
        private static readonly ActivitySource Source = new ActivitySource(SourceName);

        [ThreadStatic]
        private static long threadStopped;

        private static long created;

        private enum Kind
        {
            ActivityNoListener,
            ActivitySampledOut,
            ActivityPropagation,
            ActivityAllData,
            NativeExplicit,
            NativeUnsampled,
            NativeAmbient,
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            NativeCoreHooks.ActivityScenarios = Measure;
        }

        /// <summary>Runs every ActivitySource comparison row and returns the report text.</summary>
        /// <returns>The report text.</returns>
        public static string Measure()
        {
            var report = new StringBuilder(32768);
            NativeCorePhase2Scenarios.verifyFailures = 0;
            report.Append("runtime=").Append(NativeCoreBench.RuntimeName).Append('\n');
            report.Append("unity=").Append(Application.unityVersion).Append('\n');
            report.Append("scenarios=activity_source").Append('\n');
            report.Append("diagnostic_source=").Append(typeof(Activity).Assembly.GetName().Version).Append('\n');
            report.Append("spans_per_frame=").Append(SpansPerFrame.ToString(CultureInfo.InvariantCulture)).Append('\n');
            try
            {
                NativeCorePhase2Scenarios.Require(NativeTelemetry.Shutdown());
                NativeCorePhase2Scenarios.Require(NativeTelemetry.Init(in NativeCorePhase2Scenarios.MainConfig));
                NativeCorePhase2Scenarios.Require(NativeTelemetry.RegisterSpanName("act.bench", out var nameId));
                MeasureSingleThread(report, nameId);
                MeasureLatency(report, nameId);
                MeasureFrames(report, nameId);
            }
            finally
            {
                NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn);
                NativeCoreManagedScenarios.ClearManaged();
                NativeTraceContext.Clear();
                NativeTelemetry.Shutdown();
            }

            report.Append("verify_failures=").Append(NativeCorePhase2Scenarios.verifyFailures.ToString(CultureInfo.InvariantCulture)).Append('\n');
            return report.ToString();
        }

        // ---- listeners --------------------------------------------------------------------

        private static bool IsBenchSource(ActivitySource source)
        {
            return source.Name == SourceName;
        }

        private static ActivitySamplingResult SampleNone(ref ActivityCreationOptions<ActivityContext> options)
        {
            return ActivitySamplingResult.None;
        }

        private static ActivitySamplingResult SamplePropagation(ref ActivityCreationOptions<ActivityContext> options)
        {
            return ActivitySamplingResult.PropagationData;
        }

        private static ActivitySamplingResult SampleAllData(ref ActivityCreationOptions<ActivityContext> options)
        {
            return ActivitySamplingResult.AllData;
        }

        private static void CountStopped(Activity activity)
        {
            threadStopped++;
        }

        private static ActivityListener Listen(Kind kind)
        {
            if (kind == Kind.ActivityNoListener)
            {
                return null;
            }

            var listener = new ActivityListener { ShouldListenTo = IsBenchSource };
            if (kind == Kind.ActivitySampledOut)
            {
                listener.Sample = SampleNone;
            }
            else if (kind == Kind.ActivityPropagation)
            {
                listener.Sample = SamplePropagation;
            }
            else
            {
                listener.Sample = SampleAllData;
                listener.ActivityStopped = CountStopped;
            }

            ActivitySource.AddActivityListener(listener);
            return listener;
        }

        // ---- operations -------------------------------------------------------------------

        private static int ActivityOne()
        {
            using (var activity = Source.StartActivity("bench.span"))
            {
                if (activity == null)
                {
                    return 0;
                }

                created++;
                return 1;
            }
        }

        private static int ActivityNested4()
        {
            var count = 0;
            using (var a = Source.StartActivity("bench.a"))
            using (var b = Source.StartActivity("bench.b"))
            using (var c = Source.StartActivity("bench.c"))
            using (var d = Source.StartActivity("bench.d"))
            {
                count += a != null ? 1 : 0;
                count += b != null ? 1 : 0;
                count += c != null ? 1 : 0;
                count += d != null ? 1 : 0;
            }

            created += count;
            return count;
        }

        // ---- single thread ----------------------------------------------------------------

        private static void SingleActivity(StringBuilder report, string name, Kind kind, Func<int> op, int perOp)
        {
            var listener = Listen(kind);
            try
            {
                created = 0;
                threadStopped = 0;
                NativeCoreBench.AppendPhase(report, name, Iterations, Warmup, op);
                // AppendPhase runs the warm-up and the measured loop twice.
                var calls = 2L * (Iterations + Warmup);
                var expected = kind == Kind.ActivityNoListener || kind == Kind.ActivitySampledOut ? 0 : calls * perOp;
                NativeCorePhase2Scenarios.AppendVerify(report, name + "_created", expected, created);
                if (kind == Kind.ActivityAllData)
                {
                    NativeCorePhase2Scenarios.AppendVerify(report, name + "_stopped", expected, threadStopped);
                }
            }
            finally
            {
                listener?.Dispose();
            }
        }

        private static void MeasureSingleThread(StringBuilder report, uint nameId)
        {
            SingleActivity(report, "activity_no_listener", Kind.ActivityNoListener, ActivityOne, 1);
            SingleActivity(report, "activity_sampled_out", Kind.ActivitySampledOut, ActivityOne, 1);
            SingleActivity(report, "activity_propagation_only", Kind.ActivityPropagation, ActivityOne, 1);
            SingleActivity(report, "activity_all_data", Kind.ActivityAllData, ActivityOne, 1);
            SingleActivity(report, "activity_all_data_nested4", Kind.ActivityAllData, ActivityNested4, 4);

            NativeCorePhase2Scenarios.Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn));
            NativeCorePhase2Scenarios.SpanGroup(report, "act_native_explicit", true, () =>
                NativeCoreBench.AppendPhase(report, "native_span_explicit", Iterations, Warmup, () =>
                {
                    var code = NativeTelemetry.StartSpan(nameId, out var started);
                    return code + NativeTelemetry.EndSpan(started.Handle);
                }));
            NativeCorePhase2Scenarios.SpanGroup(report, "act_native_ambient", true, () =>
                NativeCoreBench.AppendPhase(report, "native_span_ambient", Iterations, Warmup, () =>
                {
                    var span = NativeTraceContext.Start(nameId);
                    span.End();
                    return span.IsValid ? 0 : 1;
                }));
            NativeCorePhase2Scenarios.Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOff));
            NativeCorePhase2Scenarios.SpanGroup(report, "act_native_unsampled", true, () =>
                NativeCoreBench.AppendPhase(report, "native_span_unsampled", Iterations, Warmup, () =>
                {
                    var code = NativeTelemetry.StartSpan(nameId, out var started);
                    return code + NativeTelemetry.EndSpan(started.Handle);
                }));
            NativeCorePhase2Scenarios.Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn));

            // The managed Unimetry path in a process where DiagnosticSource is loaded: the runtime then
            // finds System.Diagnostics.Activity and reads Activity.Current by reflection on every span.
            NativeCoreManagedScenarios.UseRecorder(true);
            NativeCoreBench.AppendPhase(report, "unimetry_csharp_recorder_discard_with_diagsource", Iterations / 10, Warmup / 10, NativeCoreManagedScenarios.OneManagedSpan);
            NativeCoreManagedScenarios.UseRecorder(false);
            NativeCoreBench.AppendPhase(report, "unimetry_csharp_no_recorder_with_diagsource", Iterations / 10, Warmup / 10, NativeCoreManagedScenarios.OneManagedSpan);
            NativeCoreManagedScenarios.ClearManaged();
        }

        // ---- latency and threads ------------------------------------------------------------

        private static void MeasureLatency(StringBuilder report, uint nameId)
        {
            foreach (var threads in ThreadCounts)
            {
                LatencyRow(report, "act_lat_no_listener", threads, 32, Kind.ActivityNoListener, nameId);
                LatencyRow(report, "act_lat_sampled_out", threads, 32, Kind.ActivitySampledOut, nameId);
                LatencyRow(report, "act_lat_all_data", threads, 1, Kind.ActivityAllData, nameId);
                LatencyRow(report, "act_lat_native_explicit", threads, 1, Kind.NativeExplicit, nameId);
                LatencyRow(report, "act_lat_native_ambient", threads, 1, Kind.NativeAmbient, nameId);
                LatencyRow(report, "act_lat_native_unsampled", threads, 8, Kind.NativeUnsampled, nameId);
            }
        }

        private static void LatencyRow(StringBuilder report, string name, int threads, int batch, Kind kind, uint nameId)
        {
            var rowName = name + "_t" + threads.ToString(CultureInfo.InvariantCulture);
            var samples = new long[threads][];
            for (var index = 0; index < threads; index++)
            {
                samples[index] = new long[LatencySamples];
            }

            var attempted = (long)threads * LatencySamples * batch;
            var stopped = new long[threads * 16];
            long recorded;
            long dropped;
            var listener = kind <= Kind.ActivityAllData ? Listen(kind) : null;
            try
            {
                if (kind >= Kind.NativeExplicit)
                {
                    NativeCorePhase2Scenarios.Require(NativeTelemetry.SetSampler(
                        kind == Kind.NativeUnsampled ? NativeSamplerKind.AlwaysOff : NativeSamplerKind.AlwaysOn));
                    long ok = 0;
                    var outcome = NativeCorePhase2Scenarios.SpanGroup(report, rowName, false, () =>
                    {
                        ok = RunThreads(threads, slot => TimeBatches(samples[slot], batch, kind, nameId, stopped, slot));
                    });
                    NativeCorePhase2Scenarios.Require(NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn));
                    if (kind == Kind.NativeUnsampled)
                    {
                        recorded = outcome.Unsampled;
                        dropped = attempted - outcome.Unsampled;
                    }
                    else
                    {
                        recorded = outcome.Popped;
                        dropped = outcome.DroppedQueue + outcome.DroppedFull + (attempted - ok);
                    }
                }
                else
                {
                    var madeTotal = RunThreads(threads, slot => TimeBatches(samples[slot], batch, kind, nameId, stopped, slot));
                    long stoppedTotal = 0;
                    for (var index = 0; index < threads; index++)
                    {
                        stoppedTotal += stopped[index * 16];
                    }

                    if (kind == Kind.ActivityAllData)
                    {
                        NativeCorePhase2Scenarios.AppendVerify(report, rowName + "_created", attempted, madeTotal);
                        recorded = stoppedTotal;
                        dropped = attempted - stoppedTotal;
                    }
                    else if (kind == Kind.ActivityPropagation)
                    {
                        recorded = madeTotal;
                        dropped = attempted - madeTotal;
                    }
                    else
                    {
                        // Sampled out or no listener: no Activity must exist, and nothing is lost.
                        NativeCorePhase2Scenarios.AppendVerify(report, rowName + "_none_created", 0, madeTotal);
                        recorded = attempted - madeTotal;
                        dropped = madeTotal;
                    }
                }
            }
            finally
            {
                listener?.Dispose();
            }

            NativeCorePhase2Scenarios.AppendVerify(report, rowName + "_recorded_plus_dropped_equals_attempted", attempted, recorded + dropped);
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
            NativeCorePhase2Scenarios.AppendNs(report, "p50_ns", perOperation, 0.50);
            NativeCorePhase2Scenarios.AppendNs(report, "p99_ns", perOperation, 0.99);
            NativeCorePhase2Scenarios.AppendNs(report, "p999_ns", perOperation, 0.999);
            report.Append(" max_ns=").Append(perOperation[perOperation.Length - 1].ToString("F0", CultureInfo.InvariantCulture));
            report.Append(" attempted=").Append(attempted.ToString(CultureInfo.InvariantCulture));
            report.Append(" recorded=").Append(recorded.ToString(CultureInfo.InvariantCulture));
            report.Append(" dropped=").Append(dropped.ToString(CultureInfo.InvariantCulture));
            report.Append(" lossy=").Append(dropped > 0 ? '1' : '0').Append('\n');
        }

        private static long TimeBatches(long[] samples, int batch, Kind kind, uint nameId, long[] stopped, int slot)
        {
            var made = 0L;
            if (kind <= Kind.ActivityAllData)
            {
                threadStopped = 0;
                for (var sample = 0; sample < samples.Length; sample++)
                {
                    var begin = Stopwatch.GetTimestamp();
                    for (var step = 0; step < batch; step++)
                    {
                        using (var activity = Source.StartActivity("bench.span"))
                        {
                            if (activity != null)
                            {
                                made++;
                            }
                        }
                    }

                    samples[sample] = Stopwatch.GetTimestamp() - begin;
                }

                stopped[slot * 16] = threadStopped;
                return made;
            }

            for (var sample = 0; sample < samples.Length; sample++)
            {
                var begin = Stopwatch.GetTimestamp();
                for (var step = 0; step < batch; step++)
                {
                    if (kind == Kind.NativeAmbient)
                    {
                        var span = NativeTraceContext.Start(nameId);
                        var valid = span.IsValid;
                        span.End();
                        if (valid)
                        {
                            made++;
                        }
                    }
                    else if (NativeTelemetry.StartSpan(nameId, out var started) == 0
                        && NativeTelemetry.EndSpan(started.Handle) == 0)
                    {
                        made++;
                    }
                }

                samples[sample] = Stopwatch.GetTimestamp() - begin;
            }

            return made;
        }

        /// <summary>Runs <paramref name="body"/> on new threads released together and returns the sum of their results.</summary>
        private static long RunThreads(int threads, Func<int, long> body)
        {
            var results = new long[threads * 16];
            var gate = new ManualResetEventSlim(false);
            var workers = new Thread[threads];
            for (var index = 0; index < threads; index++)
            {
                var slot = index;
                workers[index] = new Thread(() =>
                {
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

        // ---- frame loop -------------------------------------------------------------------

        private static void MeasureFrames(StringBuilder report, uint nameId)
        {
            var listener = Listen(Kind.ActivityAllData);
            try
            {
                NativeCoreScenarios.AppendFrames(report, "frames_activity_all_data", () =>
                {
                    var sink = 0;
                    for (var index = 0; index < SpansPerFrame; index++)
                    {
                        using (var activity = Source.StartActivity("bench.frame"))
                        {
                            sink += activity != null ? 1 : 0;
                        }
                    }

                    return sink;
                });
            }
            finally
            {
                listener.Dispose();
            }

            listener = Listen(Kind.ActivitySampledOut);
            try
            {
                NativeCoreScenarios.AppendFrames(report, "frames_activity_sampled_out", () =>
                {
                    var sink = 0;
                    for (var index = 0; index < SpansPerFrame; index++)
                    {
                        using (var activity = Source.StartActivity("bench.frame"))
                        {
                            sink += activity != null ? 1 : 0;
                        }
                    }

                    return sink;
                });
            }
            finally
            {
                listener.Dispose();
            }

            NativeCorePhase2Scenarios.SpanGroup(report, "act_frames_native", true, () =>
                NativeCoreScenarios.AppendFrames(report, "frames_native_explicit", () =>
                {
                    var sink = 0;
                    for (var index = 0; index < SpansPerFrame; index++)
                    {
                        var code = NativeTelemetry.StartSpan(nameId, out var started);
                        sink += code + NativeTelemetry.EndSpan(started.Handle);
                    }

                    return sink;
                }));
        }
    }
}
