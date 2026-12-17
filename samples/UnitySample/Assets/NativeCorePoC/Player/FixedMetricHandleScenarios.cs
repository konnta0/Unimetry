using System;
using System.Collections.Generic;
using System.Text;
using Unimetry.Internal;
using UnityEngine;

namespace Unimetry.NativeCore
{
    /// <summary>Public fixed-series API allocation and exporter checks, shared by Editor and IL2CPP.</summary>
    public static unsafe class FixedMetricHandleScenarios
    {
        private const int Iterations = 4096;
        private static readonly List<string> Payloads = new List<string>();
        private static readonly NativeExportSend Send = Capture;

        /// <summary>Runs with export off for allocation measurement, then checks real callback export.</summary>
        public static string Measure()
        {
            var report = new StringBuilder();
            report.AppendLine("runtime=" + NativeCoreBench.RuntimeName + " unity=" + Application.unityVersion);
            report.AppendLine("scope=precreated fixed series; warmed runtime and record thread; export off");
            Stop();
            Require(NativeTelemetry.Init(), "init");
            MetricPipeline.Configure(true);
            try
            {
                var control = ManagedAllocationProbe.Measure(
                    () => UnimetryMetric.AddCounter("handles.dynamic", 1, null, new MetricAttribute("map", "forest")), 64);
                var gcControlStart = ReadManagedBytes();
                var kept = new byte[1024];
                var gcControlBytes = ReadManagedBytes() - gcControlStart;
                GC.KeepAlive(kept);
                var managedAvailable = control.IsAvailable && control.Count > 0;
                report.AppendLine("managed_positive_control_count=" + control.Count);
                report.AppendLine("managed_thread_bytes_positive_control=" + gcControlBytes);
                report.AppendLine("managed_measurement=" + (managedAvailable ? "GC.Alloc calling-thread count" : "UNAVAILABLE (positive control not observed)"));
                // GC.Alloc sample values are durations, not allocation bytes. Do not label them bytes.
                if (Application.isEditor || Debug.isDebugBuild)
                    Check(managedAvailable, "Profiler must observe the managed allocating positive control");

                NativeCoreProbe.ReadAllocationCounters(out var coldCount, out var coldBytes, out _, out _);
                var nativeControl = UnimetryMetric.CreateCounter("handles.native.control", null, new MetricAttribute("cold", "yes"));
                NativeCoreProbe.ReadAllocationCounters(out var coldAfter, out var coldBytesAfter, out _, out _);
                Check(coldAfter > coldCount && coldBytesAfter > coldBytes, "native positive control");
                report.AppendLine("native_positive_control_count=" + (coldAfter - coldCount) + " bytes=" + (coldBytesAfter - coldBytes));
                GC.KeepAlive(nativeControl);

                foreach (var attributed in new[] { false, true })
                {
                    var suffix = attributed ? ".fixed" : ".empty";
                    var attrs = attributed
                        ? new[] { new MetricAttribute("map", "forest"), new MetricAttribute("ranked", true) }
                        : Array.Empty<MetricAttribute>();
                    var counter = UnimetryMetric.CreateCounter("handles.counter" + suffix, "1", attrs);
                    var upDown = UnimetryMetric.CreateUpDownCounter("handles.updown" + suffix, "1", attrs);
                    var gauge = UnimetryMetric.CreateGauge("handles.gauge" + suffix, "By", attrs);
                    var hist = UnimetryMetric.CreateHistogram("handles.hist" + suffix, "ms", attrs);
                    MeasureOne(report, "counter" + suffix, () => counter.Add(), managedAvailable, gcControlBytes > 0);
                    MeasureOne(report, "updown" + suffix, () => upDown.Add(-1), managedAvailable, gcControlBytes > 0);
                    MeasureOne(report, "gauge" + suffix, () => gauge.Record(11), managedAvailable, gcControlBytes > 0);
                    MeasureOne(report, "histogram" + suffix, () => hist.Record(25), managedAvailable, gcControlBytes > 0);
                }

                // Reset allocation samples before exporting a deterministic window.
                Stop();
                Require(NativeTelemetry.Init(), "export init");
                MetricPipeline.Configure(true);
                var c = UnimetryMetric.CreateCounter("handles.export.counter", "1", new MetricAttribute("region", "jp"));
                var u = UnimetryMetric.CreateUpDownCounter("handles.export.updown", "1");
                var g = UnimetryMetric.CreateGauge("handles.export.gauge", "By");
                var h = UnimetryMetric.CreateHistogram("handles.export.hist", "ms");
                c.Add(2); c.Add(3); c.Add(-1); c.Add(double.NaN);
                u.Add(2); u.Add(-5);
                g.Record(7); g.Record(11); g.Record(double.PositiveInfinity);
                h.Record(25); h.Record(75); h.Record(double.NaN);
                lock (Payloads) Payloads.Clear();
                Require(NativeTelemetry.StartCallbackExport(new NativeExportConfig
                {
                    Flags = NativeExportFlags.Metrics,
                    PollMs = 60000,
                    MetricsIntervalMs = 60000,
                    ServiceName = "fixed-handle-check",
                }, Send), "start callback exporter");
                Require(NativeCoreFfi.unimetry_export_flush(5000), "flush");
                Require(NativeTelemetry.StopExport(), "stop exporter");
                string payload;
                lock (Payloads) payload = string.Join("\n", Payloads);
                var metrics = JsonUtility.FromJson<MetricEnvelope>(payload).resourceMetrics[0].scopeMetrics[0].metrics;
                var exportedCounter = Find(metrics, "handles.export.counter");
                Check(exportedCounter.unit == "1" && exportedCounter.sum.aggregationTemporality == 1 && exportedCounter.sum.isMonotonic && exportedCounter.sum.dataPoints[0].asDouble == 5, "counter export");
                var updown = Find(metrics, "handles.export.updown");
                Check(updown.sum.aggregationTemporality == 1 && !updown.sum.isMonotonic && updown.sum.dataPoints[0].asDouble == -3, "updown export");
                Check(Find(metrics, "handles.export.gauge").gauge.dataPoints[0].asDouble == 11, "gauge export");
                var histogram = Find(metrics, "handles.export.hist").histogram;
                var point = histogram.dataPoints[0];
                Check(histogram.aggregationTemporality == 1 && point.count == "2" && point.sum == 100 && point.min == 25 && point.max == 75, "histogram export");
                Check(point.explicitBounds.Length == 15 && point.bucketCounts.Length == 16 && point.bucketCounts[3] == "1" && point.bucketCounts[5] == "1", "histogram bounds and buckets");
                report.AppendLine("export=counter sum 5; updown sum -3; gauge latest 11; histogram count 2 sum 100 buckets at 25 and 75");
                report.AppendLine("export_payload=" + payload);
                report.AppendLine("verify_failures=0");
                return report.ToString();
            }
            finally { Stop(); }
        }

        private static long ReadManagedBytes()
        {
#if ENABLE_IL2CPP
            // Unity 2021 implements this icall as a native trap, not a catchable exception.
            return 0;
#else
            return GC.GetAllocatedBytesForCurrentThread();
#endif
        }

        private static void MeasureOne(StringBuilder report, string name, Action action, bool managedAvailable, bool bytesAvailable)
        {
            for (var i = 0; i < 32; i++) action();
            NativeCoreProbe.ReadAllocationCounters(out var count, out var bytes, out _, out _);
            var managed = ManagedAllocationProbe.MeasureRaw(action, Iterations);
            NativeCoreProbe.ReadAllocationCounters(out var countAfter, out var bytesAfter, out _, out _);
            var start = ReadManagedBytes();
            for (var i = 0; i < Iterations; i++) action();
            var managedBytes = ReadManagedBytes() - start;
            Check(countAfter == count && bytesAfter == bytes, name + " Rust allocation");
            if (managedAvailable) Check(managed.IsAvailable && managed.Count == 0, name + " managed allocation");
            if (bytesAvailable) Check(managedBytes == 0, name + " managed bytes");
            report.AppendLine(name + " calls=" + Iterations + " managed_count=" + (managedAvailable ? managed.Count.ToString() : "unavailable")
                + " managed_bytes=" + (bytesAvailable ? managedBytes.ToString() : "unavailable")
                + " rust_count=" + (countAfter - count) + " rust_bytes=" + (bytesAfter - bytes));
        }

        [AOT.MonoPInvokeCallback(typeof(NativeExportSend))]
        private static int Capture(uint signal, byte* endpoint, int endpointLength, byte* body, int length)
        {
            if (signal == 1)
            {
                var text = Encoding.UTF8.GetString(body, length);
                lock (Payloads) Payloads.Add(text);
            }
            return 0;
        }

        private static void Stop()
        {
            MetricPipeline.Configure(false);
            NativeRecordBridge.Deactivate();
            NativeTelemetry.StopExport();
            NativeTelemetry.Shutdown();
        }

        [Serializable] private sealed class MetricEnvelope { public ResourceMetrics[] resourceMetrics; }
        [Serializable] private sealed class ResourceMetrics { public ScopeMetrics[] scopeMetrics; }
        [Serializable] private sealed class ScopeMetrics { public ExportMetric[] metrics; }
        [Serializable] private sealed class ExportMetric { public string name, unit; public MetricData sum, gauge, histogram; }
        [Serializable] private sealed class MetricData { public int aggregationTemporality; public bool isMonotonic; public ExportPoint[] dataPoints; }
        [Serializable] private sealed class ExportPoint { public double asDouble, sum, min, max; public string count; public string[] bucketCounts; public double[] explicitBounds; }
        private static ExportMetric Find(ExportMetric[] metrics, string name)
        {
            foreach (var metric in metrics) if (metric.name == name) return metric;
            throw new InvalidOperationException("Missing exported metric " + name);
        }
        private static void Require(int code, string operation) => Check(code == 0, operation + " returned " + code);
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
