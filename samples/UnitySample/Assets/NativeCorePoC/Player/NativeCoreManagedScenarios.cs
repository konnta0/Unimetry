using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Unimetry.Internal;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Measures the shipping managed span path on its own, with no native core involved. It exists
    /// so a change to that path (for example, skipping the export when no recorder is installed)
    /// is measured apart from the native core and the Phase 1 baseline is never overwritten.
    /// Run it before and after the change, in the same environment, and compare the two summaries.
    /// </summary>
    public static class NativeCoreManagedScenarios
    {
        private const int Iterations = 20000;
        private const int Warmup = 64;

        /// <summary>Runs the managed no-recorder and discarding-recorder rows.</summary>
        /// <returns>The report text.</returns>
        public static string Measure()
        {
            var report = new StringBuilder(4096);
            report.Append("runtime=").Append(NativeCoreBench.RuntimeName).Append('\n');
            report.Append("scenarios=managed_span_fast_path").Append('\n');
            try
            {
                TraceContext.Clear();
                TraceContext.SetSpanRecorder(Discard);
                Row(report, "managed_span_recorder_discard");
                TraceContext.Clear();
                Row(report, "managed_span_no_recorder");
            }
            finally
            {
                TraceContext.Clear();
            }

            return report.ToString();
        }

        private static void Row(StringBuilder report, string name)
        {
            NativeCoreBench.AppendPhase(report, name, Iterations, Warmup, OneSpan);
            var samples = new double[Iterations];
            var scale = 1e9 / Stopwatch.Frequency;
            var sink = 0;
            for (var index = 0; index < Iterations; index++)
            {
                var begin = Stopwatch.GetTimestamp();
                sink += OneSpan();
                samples[index] = (Stopwatch.GetTimestamp() - begin) * scale;
            }

            Array.Sort(samples);
            report.Append("latency name=").Append(name).Append("_latency threads=1 batch=1");
            report.Append(" samples=").Append(Iterations.ToString(CultureInfo.InvariantCulture));
            Append(report, "p50_ns", samples, 0.50);
            Append(report, "p99_ns", samples, 0.99);
            Append(report, "p999_ns", samples, 0.999);
            report.Append(" max_ns=").Append(samples[samples.Length - 1].ToString("F0", CultureInfo.InvariantCulture));
            report.Append(" attempted=").Append(Iterations.ToString(CultureInfo.InvariantCulture));
            report.Append(" recorded=").Append(Iterations.ToString(CultureInfo.InvariantCulture));
            report.Append(" dropped=0 lossy=0 sink=").Append(sink.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        private static void Append(StringBuilder report, string key, double[] sorted, double fraction)
        {
            var index = (int)Math.Ceiling(fraction * sorted.Length) - 1;
            index = Math.Max(0, Math.Min(sorted.Length - 1, index));
            report.Append(' ').Append(key).Append('=').Append(sorted[index].ToString("F0", CultureInfo.InvariantCulture));
        }

        /// <summary>One managed span with no native call, for comparison rows in other benchmarks.</summary>
        internal static int OneManagedSpan()
        {
            return OneSpan();
        }

        /// <summary>Installs a recorder that discards every export, or clears the recorder.</summary>
        internal static void UseRecorder(bool discard)
        {
            TraceContext.Clear();
            if (discard)
            {
                TraceContext.SetSpanRecorder(Discard);
            }
        }

        /// <summary>Clears the managed trace context.</summary>
        internal static void ClearManaged()
        {
            TraceContext.Clear();
        }

        private static int OneSpan()
        {
            var span = TraceContext.Start("managed.fast_path");
            TraceContext.Complete(span);
            return span.TraceId.Length;
        }

        private static void Discard(PendingExport export)
        {
        }
    }
}
