using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Unimetry.NativeCore
{
    /// <summary>IL2CPP public API to HTTP smoke. The receiver independently decodes requests.</summary>
    public static class OtlpProtocolPlayerScenarios
    {
        public static IEnumerator Run(string endpoint, string output)
        {
            UnimetryClient.Shutdown();
            NativeTelemetry.Shutdown();
            UnimetryClient.Initialize(new UnimetryOptions {
                Endpoint = endpoint, Protocol = OtlpProtocol.HttpProtobuf, ServiceName = "protocol-player",
                CaptureBuiltInMetrics = false, FlushInterval = TimeSpan.FromHours(1),
            });
            if (!UnimetryClient.IsTelemetryActive)
            {
                File.WriteAllText(output, "failed: " + UnimetryClient.DisableReason);
                Application.Quit(1);
                yield break;
            }
            using (UnimetryTrace.Start("player.span")) { }
            using (var scope = UnimetryEvent.Begin("player.event")) { scope.SetTag("score", 42); }
            UnimetryClient.Report(new InvalidOperationException("player error"));
            var east = UnimetryMetric.CreateCounter("player.counter", "1", new MetricAttribute("region", "east"));
            var west = UnimetryMetric.CreateCounter("player.counter", "1", new MetricAttribute("region", "west"));
            east.Add(3); west.Add(7);
            var histogram = UnimetryMetric.CreateHistogram("player.histogram", "ms", new MetricAttribute("region", "east"));
            foreach (var value in new[] { 0d, 5d, 5.1d, 10001d }) histogram.Record(value);
            var flush = UnimetryClient.FlushAsync();
            var deadline = Time.realtimeSinceStartup + 20;
            while (!flush.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            var success = flush.IsCompleted && !flush.IsFaulted && !flush.IsCanceled;
            UnimetryClient.Shutdown();
            File.WriteAllText(output, "runtime=IL2CPP protocol=HttpProtobuf export=" + (success ? "completed" : "failed") + "\n");
            Application.Quit(success ? 0 : 1);
        }
    }
}
