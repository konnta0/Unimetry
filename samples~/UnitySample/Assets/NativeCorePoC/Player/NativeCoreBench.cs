using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Unimetry.Internal;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Shared Editor Mono and IL2CPP player measurement for the native-core proof of concept.
    /// </summary>
    public static class NativeCoreBench
    {
        /// <summary>Iterations for nop, native counter, native span, and the managed counter.</summary>
        public const int HotIterations = 100000;

        /// <summary>Iterations for the managed span path. It allocates, so the loop stays shorter.</summary>
        public const int ManagedSpanIterations = 1000;

        private const int LongRunSeconds = 15;
        private const int AllocSampleCapacity = 262144;
        private const int CollectSampleCapacity = 4096;
        private const long RustGrowthCap = 64L * 1024L * 1024L;
        private const long RssGrowthCap = 256L * 1024L * 1024L;

        /// <summary>
        /// Measures each path separately: Profiler GC.Alloc, GC counts and pause, native allocation
        /// counters, process resident memory, and a timed resident-memory series.
        /// The native core must already be initialized and both ids must be registered.
        /// </summary>
        /// <param name="counterId">Registered counter id.</param>
        /// <param name="spanId">Registered span name id.</param>
        /// <returns>One text row per measured path, then one row per memory sample.</returns>
        public static string Measure(uint counterId, uint spanId)
        {
            var report = new StringBuilder(4096);
            report.Append("runtime=").Append(RuntimeName).Append('\n');
            report.Append("unity=").Append(Application.unityVersion).Append('\n');
            report.Append("gc_alloc_count_source=ProfilerRecorder:GC.Alloc").Append('\n');
            report.Append("gc_alloc_bytes_source=ProfilerCounter:GC Allocated In Frame").Append('\n');
            report.Append("gc_pause_source=ProfilerRecorder:GC.Collect").Append('\n');
            report.Append("rust_source=libunimetry_core").Append('\n');
            report.Append("rss_source=").Append(ProcessResident.Source).Append('\n');
            report.Append("mono_used_source=Profiler.GetMonoUsedSizeLong").Append('\n');
            report.Append("long_run_s=").Append(LongRunSeconds.ToString(CultureInfo.InvariantCulture)).Append('\n');
            report.Append("unavailable=-1").Append('\n');

            AppendPhase(report, "meter_array", 1, 1, () =>
            {
                var garbage = new byte[256 * 1024];
                GC.KeepAlive(garbage);
                return garbage.Length;
            });
            AppendPhase(report, "native_nop", HotIterations, 32, () => NativeCoreProbe.Nop());
            AppendPhase(report, "native_counter", HotIterations, 32, () => NativeCoreProbe.AddCounter(counterId, 1d));
            AppendPhase(
                report,
                "native_span",
                HotIterations,
                32,
                () =>
                {
                    var code = NativeCoreProbe.BeginSpan(spanId, out var begun);
                    return code + NativeCoreProbe.EndSpan(begun);
                });

            var managed = new MetricBuffer(1);
            managed.AddCounter("game.match.started", 1d, "{match}");
            AppendPhase(report, "csharp_counter", HotIterations, 32, () =>
            {
                managed.AddCounter("game.match.started", 1d, "{match}");
                return 1;
            });
            AppendPhase(report, "csharp_span", ManagedSpanIterations, 8, () =>
            {
                var span = TraceContext.Start("match.load");
                TraceContext.Complete(span);
                return span.TraceId.Length;
            });

            var nativeSink = AppendTrend(report, "native_counter_span", () =>
            {
                var code = NativeCoreProbe.AddCounter(counterId, 1d);
                var begunCode = NativeCoreProbe.BeginSpan(spanId, out var begun);
                return code + begunCode + NativeCoreProbe.EndSpan(begun);
            });
            var managedSink = AppendTrend(report, "csharp_counter", () =>
            {
                managed.AddCounter("game.match.started", 1d, "{match}");
                return 1;
            });
            GC.KeepAlive(nativeSink);
            GC.KeepAlive(managedSink);
            return report.ToString();
        }

        internal static string RuntimeName
        {
            get
            {
#if ENABLE_IL2CPP
                return "IL2CPP";
#else
                return "Mono";
#endif
            }
        }

        internal static void AppendPhase(
            StringBuilder report,
            string name,
            int iterations,
            int warmup,
            Func<int> action,
            int opsPerCall = 1,
            bool callingThreadOnly = true)
        {
            var sink = 0;
            for (var index = 0; index < warmup; index++)
            {
                sink += action();
            }

            long allocCount;
            long allocBytes;
            long allocWrapped;
            long pauseCount;
            long pauseNanoseconds;
            long pauseWrapped;
            long frameBytes = -1;
            long allocUnit = -1;
            long rustCountDelta;
            long rustBytesDelta;
            long rustFreedCountDelta;
            long rustFreedBytesDelta;
            ResidentSample rssBefore;
            ResidentSample rssAfter;
            long monoDelta;
            int gc0Delta;
            int gc1Delta;
            int gc2Delta;

            using (var allocations = MarkerSum.Create("GC.Alloc", AllocSampleCapacity))
            using (var collections = MarkerSum.Create("GC.Collect", CollectSampleCapacity))
            using (var frameAllocations = MarkerSum.Create(
                ProfilerCategory.Memory,
                "GC Allocated In Frame",
                1,
                ProfilerRecorderOptions.Default))
            {
                NativeCoreProbe.ReadAllocationCounters(
                    out var rustCountBefore,
                    out var rustBytesBefore,
                    out var rustFreedCountBefore,
                    out var rustFreedBytesBefore);
                rssBefore = ProcessResident.Read();
                var monoBefore = Profiler.GetMonoUsedSizeLong();
                var gc0Before = GC.CollectionCount(0);
                var gc1Before = GC.CollectionCount(1);
                var gc2Before = GC.CollectionCount(2);
                frameAllocations.Start();
                var frameBefore = frameAllocations.Current();
                allocations.Start();
                collections.Start();
                for (var index = 0; index < iterations; index++)
                {
                    sink += action();
                }

                allocations.Stop();
                collections.Stop();
                var frameAfter = frameAllocations.Current();
                frameAllocations.Stop();
                frameBytes = frameBefore < 0 || frameAfter < 0 ? -1 : frameAfter - frameBefore;
                allocUnit = allocations.Unit;
                NativeCoreProbe.ReadAllocationCounters(
                    out var rustCountAfter,
                    out var rustBytesAfter,
                    out var rustFreedCountAfter,
                    out var rustFreedBytesAfter);
                rssAfter = ProcessResident.Read();
                monoDelta = Profiler.GetMonoUsedSizeLong() - monoBefore;
                gc0Delta = GC.CollectionCount(0) - gc0Before;
                gc1Delta = GC.CollectionCount(1) - gc1Before;
                gc2Delta = GC.CollectionCount(2) - gc2Before;
                rustCountDelta = Delta(rustCountAfter, rustCountBefore);
                rustBytesDelta = Delta(rustBytesAfter, rustBytesBefore);
                rustFreedCountDelta = Delta(rustFreedCountAfter, rustFreedCountBefore);
                rustFreedBytesDelta = Delta(rustFreedBytesAfter, rustFreedBytesBefore);
                allocations.Read(out allocCount, out allocBytes, out allocWrapped);
                collections.Read(out pauseCount, out pauseNanoseconds, out pauseWrapped);
            }

            for (var index = 0; index < warmup; index++)
            {
                sink += action();
            }

            var clock = Stopwatch.StartNew();
            for (var index = 0; index < iterations; index++)
            {
                sink += action();
            }

            clock.Stop();
            GC.KeepAlive(sink);
            var totalOps = (long)iterations * opsPerCall;
            var nanos = clock.ElapsedTicks * 1_000_000_000L / Stopwatch.Frequency / totalOps;
            if (!callingThreadOnly)
            {
                allocCount = -1;
            }

            report.Append("phase=").Append(name);
            AppendLong(report, "ns", nanos);
            AppendLong(report, "iterations", totalOps);
            AppendLong(report, "gc_alloc_count", allocCount);
            AppendLong(report, "gc_alloc_bytes", frameBytes);
            AppendLong(report, "gc_alloc_marker_ns", allocBytes);
            AppendLong(report, "gc_alloc_unit", allocUnit);
            AppendLong(report, "gc_alloc_wrapped", allocWrapped);
            AppendLong(report, "gc0", gc0Delta);
            AppendLong(report, "gc1", gc1Delta);
            AppendLong(report, "gc2", gc2Delta);
            AppendLong(report, "gc_pause_ns", pauseNanoseconds);
            AppendLong(report, "gc_collect_samples", pauseCount);
            AppendLong(report, "gc_pause_wrapped", pauseWrapped);
            AppendLong(report, "rust_alloc_count", rustCountDelta);
            AppendLong(report, "rust_alloc_bytes", rustBytesDelta);
            AppendLong(report, "rust_dealloc_count", rustFreedCountDelta);
            AppendLong(report, "rust_dealloc_bytes", rustFreedBytesDelta);
            AppendLong(report, "rss_before", rssBefore.Current);
            AppendLong(report, "rss_after", rssAfter.Current);
            AppendLong(report, "rss_peak", rssAfter.Peak);
            AppendLong(report, "mono_used_delta", monoDelta);
            report.Append('\n');
        }

        private static long AppendTrend(StringBuilder report, string name, Func<int> step)
        {
            var origin = MemoryPoint.Read();
            var clock = Stopwatch.StartNew();
            var nextSecond = 0;
            var ops = 0L;
            var sink = 0L;
            var reason = "completed";
            var sampleSecond = 0;
            while (true)
            {
                var second = (int)clock.Elapsed.TotalSeconds;
                if (second >= nextSecond)
                {
                    sampleSecond = second;
                    AppendSample(report, name, second, ops);
                    nextSecond = second + 1;
                    if (second >= LongRunSeconds)
                    {
                        break;
                    }
                }

                sink += step();
                ops++;
                if ((ops & 65535L) == 0 && GrowthExceeded(origin, out reason))
                {
                    sampleSecond = (int)clock.Elapsed.TotalSeconds;
                    AppendSample(report, name, sampleSecond, ops);
                    break;
                }
            }

            report.Append("trend_stop name=").Append(name);
            AppendLong(report, "reason_code", reason == "completed" ? 0L : reason == "rust_growth" ? 1L : 2L);
            report.Append(" reason=").Append(reason);
            AppendLong(report, "t_s", sampleSecond);
            AppendLong(report, "ops", ops);
            AppendLong(report, "sink", sink);
            report.Append('\n');
            return sink;
        }

        private static bool GrowthExceeded(MemoryPoint origin, out string reason)
        {
            var point = MemoryPoint.Read();
            if (point.RustLive - origin.RustLive > RustGrowthCap)
            {
                reason = "rust_growth";
                return true;
            }

            if (point.Rss - origin.Rss > RssGrowthCap)
            {
                reason = "rss_growth";
                return true;
            }

            reason = "completed";
            return false;
        }

        private static void AppendSample(StringBuilder report, string name, int second, long ops)
        {
            var point = MemoryPoint.Read();
            report.Append("trend name=").Append(name);
            AppendLong(report, "t_s", second);
            AppendLong(report, "ops", ops);
            AppendLong(report, "rss", point.Rss);
            AppendLong(report, "rss_peak", point.RssPeak);
            AppendLong(report, "rust_live", point.RustLive);
            AppendLong(report, "rust_alloc_count", point.RustCount);
            AppendLong(report, "mono_used", point.MonoUsed);
            AppendLong(report, "gc0", point.Gen0);
            AppendLong(report, "gc1", point.Gen1);
            AppendLong(report, "gc2", point.Gen2);
            report.Append('\n');
        }

        internal static void AppendLong(StringBuilder report, string key, long value)
        {
            report.Append(' ');
            report.Append(key);
            report.Append('=');
            report.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        private static long Delta(ulong after, ulong before)
        {
            return (long)after - (long)before;
        }

        internal struct MemoryPoint
        {
            internal long Rss;
            internal long RssPeak;
            internal long RustLive;
            internal long RustCount;
            internal long MonoUsed;
            internal int Gen0;
            internal int Gen1;
            internal int Gen2;

            internal static MemoryPoint Read()
            {
                NativeCoreProbe.ReadAllocationCounters(out var count, out var bytes, out _, out var freedBytes);
                var resident = ProcessResident.Read();
                return new MemoryPoint
                {
                    Rss = resident.Current,
                    RssPeak = resident.Peak,
                    RustLive = (long)bytes - (long)freedBytes,
                    RustCount = (long)count,
                    MonoUsed = Profiler.GetMonoUsedSizeLong(),
                    Gen0 = GC.CollectionCount(0),
                    Gen1 = GC.CollectionCount(1),
                    Gen2 = GC.CollectionCount(2),
                };
            }
        }

        internal sealed class MarkerSum : IDisposable
        {
            private ProfilerRecorder recorder;
            private bool constructed;
            private bool running;

            private MarkerSum(string statName, int capacity)
            {
                try
                {
                    this.recorder = new ProfilerRecorder(
                        statName,
                        capacity,
                        ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
                    this.constructed = true;
                }
                catch (Exception)
                {
                    this.constructed = false;
                    this.running = false;
                }
            }

            private MarkerSum(
                ProfilerCategory category,
                string statName,
                int capacity,
                ProfilerRecorderOptions options)
            {
                try
                {
                    this.recorder = new ProfilerRecorder(category, statName, capacity, options);
                    this.constructed = true;
                }
                catch (Exception)
                {
                    this.constructed = false;
                    this.running = false;
                }
            }

            internal static MarkerSum Create(string statName, int capacity)
            {
                return new MarkerSum(statName, capacity);
            }

            internal static MarkerSum Create(
                ProfilerCategory category,
                string statName,
                int capacity,
                ProfilerRecorderOptions options)
            {
                return new MarkerSum(category, statName, capacity, options);
            }

            internal long Current()
            {
                if (!this.constructed || !this.recorder.Valid)
                {
                    return -1;
                }

                return this.recorder.CurrentValue;
            }

            internal int Unit
            {
                get
                {
                    if (!this.constructed || !this.recorder.Valid)
                    {
                        return -1;
                    }

                    return (int)this.recorder.UnitType;
                }
            }

            internal void Start()
            {
                if (!this.constructed || !this.recorder.Valid || this.running)
                {
                    return;
                }

                this.recorder.Start();
                this.running = true;
            }

            internal void Stop()
            {
                if (!this.running)
                {
                    return;
                }

                this.recorder.Stop();
                this.running = false;
            }

            internal void Read(out long count, out long total, out long wrapped)
            {
                count = -1;
                total = -1;
                wrapped = -1;
                if (!this.constructed || !this.recorder.Valid)
                {
                    return;
                }

                this.Stop();
                wrapped = this.recorder.WrappedAround ? 1L : 0L;
                count = 0;
                total = 0;
                var samples = Math.Min(this.recorder.Count, this.recorder.Capacity);
                for (var index = 0; index < samples; index++)
                {
                    var sample = this.recorder.GetSample(index);
                    count += sample.Count;
                    total += sample.Value;
                }

                if (count == 0 && samples > 0)
                {
                    count = samples;
                }
            }

            void IDisposable.Dispose()
            {
                this.Stop();
                if (!this.constructed)
                {
                    return;
                }

                this.recorder.Dispose();
                this.constructed = false;
            }
        }

        internal struct ResidentSample
        {
            internal long Current;
            internal long Peak;
        }

        internal static class ProcessResident
        {
            private static int mode;
            private static Process cached;

            internal static string Source
            {
                get
                {
                    Read();
                    return mode == 2 ? "working_set" : "mach_task_basic";
                }
            }

            internal static ResidentSample Read()
            {
                if (mode != 2)
                {
                    try
                    {
                        var info = new MachTaskBasicInfo();
                        var count = 12u;
                        var result = task_info(TaskPort(), 20, ref info, ref count);
                        if (result == 0 && info.ResidentSize > 0)
                        {
                            mode = 1;
                            return new ResidentSample
                            {
                                Current = (long)info.ResidentSize,
                                Peak = (long)info.ResidentSizeMax,
                            };
                        }
                    }
                    catch (DllNotFoundException)
                    {
                        mode = 2;
                    }
                    catch (EntryPointNotFoundException)
                    {
                        mode = 2;
                    }
                }

                mode = 2;
                if (cached == null)
                {
                    cached = Process.GetCurrentProcess();
                }

                cached.Refresh();
                var workingSet = cached.WorkingSet64;
                return new ResidentSample
                {
                    Current = workingSet,
                    Peak = workingSet,
                };
            }

            [DllImport("libc", EntryPoint = "mach_task_self")]
            private static extern uint TaskPort();

            [DllImport("libc")]
            private static extern int task_info(
                uint targetTask,
                int flavor,
                ref MachTaskBasicInfo info,
                ref uint count);

            [StructLayout(LayoutKind.Sequential)]
            private struct MachTaskBasicInfo
            {
                public ulong VirtualSize;
                public ulong ResidentSize;
                public ulong ResidentSizeMax;
                public int UserSeconds;
                public int UserMicroseconds;
                public int SystemSeconds;
                public int SystemMicroseconds;
                public int Policy;
                public int SuspendCount;
            }
        }
    }
}
