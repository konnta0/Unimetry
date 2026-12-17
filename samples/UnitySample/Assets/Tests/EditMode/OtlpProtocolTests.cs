using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unimetry.Internal;
using UnityEngine;
using UnityEngine.TestTools;

namespace Unimetry.Tests
{
    public sealed class OtlpProtocolTests
    {
        private string backup;

        [SetUp]
        public void SetUp()
        {
            UnimetryClient.Shutdown();
            NativeCoreHost.Shutdown();
            if (Directory.Exists(NativePersistence.RootPath))
            {
                backup = NativePersistence.RootPath + ".protocol-test-backup";
                Directory.Move(NativePersistence.RootPath, backup);
            }
        }

        [TearDown]
        public void TearDown()
        {
            UnimetryClient.Shutdown();
            NativeCoreHost.Shutdown();
            if (Directory.Exists(NativePersistence.RootPath)) Directory.Delete(NativePersistence.RootPath, true);
            if (backup != null) Directory.Move(backup, NativePersistence.RootPath);
            backup = null;
        }

        [Test]
        public void SettingsAndOptions_DefaultToJson_AndPreserveProtocol()
        {
            Assert.AreEqual(OtlpProtocol.HttpJson, new UnimetryOptions().Protocol);
            var settings = ScriptableObject.CreateInstance<UnimetrySettings>();
            try
            {
                Assert.AreEqual(OtlpProtocol.HttpJson, settings.ToOptions().Protocol);
                settings.Protocol = OtlpProtocol.HttpProtobuf;
                Assert.AreEqual(OtlpProtocol.HttpProtobuf, settings.ToOptions().Protocol);
                Assert.Throws<InvalidOperationException>(() => new UnimetryOptions { Enabled = false, Protocol = (OtlpProtocol)99 }.Validate());
            }
            finally { UnityEngine.Object.DestroyImmediate(settings); }
        }

        [TestCase(0u, "application/json")]
        [TestCase(128u, "application/x-protobuf")]
        [TestCase(129u, "application/x-protobuf")]
        [TestCase(130u, "application/x-protobuf")]
        public void NativeTransport_PostsExactBodyWithHeadersAndPerEntryContentType(uint signal, string contentType)
        {
            using var server = new Receiver();
            StartTransport(server, OtlpProtocol.HttpProtobuf);
            var body = signal == 0 ? Encoding.UTF8.GetBytes("{}") : new byte[] { 10, 0 };
            Assert.AreEqual(0, NativeExportTransport.SendRequest(signal, server.Endpoint + "/v1/traces", body));
            var request = server.Snapshot().Single();
            Assert.AreEqual("POST", request.Method);
            Assert.AreEqual(contentType, request.ContentType);
            Assert.AreEqual("Bearer test-token", request.Authorization);
            Assert.AreEqual("retained", request.CustomHeader);
            CollectionAssert.AreEqual(body, request.Body);
        }

        [TestCase(200, "application/x-protobuf", 0)]
        [TestCase(200, "application/json", -1)]
        [TestCase(204, "application/x-protobuf", 1)]
        [TestCase(400, "application/x-protobuf", 1)]
        [TestCase(401, "application/x-protobuf", 1)]
        [TestCase(429, "application/x-protobuf", -1)]
        [TestCase(500, "application/x-protobuf", 1)]
        [TestCase(502, "application/x-protobuf", -1)]
        [TestCase(503, "application/x-protobuf", -1)]
        [TestCase(504, "application/x-protobuf", -1)]
        public void BinaryTransport_ClassifiesOtlpStatusAndResponseEncoding(int status, string responseType, int expected)
        {
            using var server = new Receiver { Status = status, ResponseType = responseType };
            StartTransport(server, OtlpProtocol.HttpProtobuf);
            Assert.AreEqual(expected, NativeExportTransport.SendRequest(128, server.Endpoint + "/v1/traces", new byte[] { 10, 0 }));
        }

        [Test]
        public void BinaryTransport_ValidatesResponsesAndDoesNotRetryPartialSuccess()
        {
            using var server = new Receiver { ResponseBody = new byte[] { 10, 2, 8, 1 } };
            StartTransport(server, OtlpProtocol.HttpProtobuf);
            Assert.AreEqual(1, NativeExportTransport.SendRequest(128, server.Endpoint + "/v1/traces", new byte[] { 10, 0 }));
            server.ResponseBody = new byte[] { 255 };
            Assert.AreEqual(-1, NativeExportTransport.SendRequest(128, server.Endpoint + "/v1/traces", new byte[] { 10, 0 }));
            Assert.AreEqual(2, server.Snapshot().Length);
        }

        [Test]
        public void BinaryTransport_TlsValidationIsStrictUnlessExplicitlyDisabled()
        {
            var endpoint = Environment.GetEnvironmentVariable("UNIMETRY_OTLP_TLS_ENDPOINT");
            if (string.IsNullOrEmpty(endpoint)) Assert.Ignore("Set a local HTTPS OTLP receiver with a self-signed certificate.");
            Assert.IsTrue(NativeCoreHost.TryInitialize(out var reason), reason);
            var options = new UnimetryOptions { Endpoint = endpoint, Protocol = OtlpProtocol.HttpProtobuf, CaptureMetrics = false };
            Assert.IsTrue(NativeExportTransport.TryStart(options, out reason), reason);
            Assert.AreEqual(-1, NativeExportTransport.SendRequest(130, endpoint + "/v1/logs", new byte[] { 10, 0 }));
            NativeExportTransport.Stop();
            options.AllowInsecureTls = true;
            Assert.IsTrue(NativeExportTransport.TryStart(options, out reason), reason);
            Assert.AreEqual(0, NativeExportTransport.SendRequest(130, endpoint + "/v1/logs", new byte[] { 10, 0 }));
        }

        [Test]
        public void BinaryTransport_ConnectionFailureRemainsRetryable()
        {
            var server = new Receiver();
            StartTransport(server, OtlpProtocol.HttpProtobuf);
            var endpoint = server.Endpoint;
            server.Dispose();
            Assert.AreEqual(-1, NativeExportTransport.SendRequest(130, endpoint + "/v1/logs", new byte[] { 10, 0 }));
        }

        [Test]
        public void BinaryProtocol_FixedMetricWarmRecordingAllocatesNothing()
        {
            using var server = new Receiver();
            UnimetryClient.Initialize(Options(server, OtlpProtocol.HttpProtobuf));
            var counter = UnimetryMetric.CreateCounter("warm.counter", "1", new MetricAttribute("region", "eu"));
            var histogram = UnimetryMetric.CreateHistogram("warm.histogram", "ms", new MetricAttribute("region", "eu"));
            for (var i = 0; i < 64; i++) { counter.Add(1); histogram.Record(5); }
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 1024; i++) { counter.Add(1); histogram.Record(5); }
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        [UnityTest]
        public IEnumerator PublicRecordApis_ExportBinaryTracesMetricsLogsAndEvents()
        {
            using var server = new Receiver();
            UnimetryClient.Initialize(Options(server, OtlpProtocol.HttpProtobuf));
            Assert.IsTrue(UnimetryClient.IsTelemetryActive, UnimetryClient.DisableReason);
            UnimetryClient.Report(new InvalidOperationException("binary error"));
            using (var scope = UnimetryEvent.Begin("protocol.event")) { scope.SetTag("score", 42); scope.SetTag("ready", true); }
            using (UnimetryTrace.Start("protocol.span")) { }
            var attributes = new[] { new MetricAttribute("region", "日本語"), new MetricAttribute("round", -7L), new MetricAttribute("ready", true), new MetricAttribute("ratio", .5) };
            UnimetryMetric.AddCounter("protocol.counter", 3, "1", attributes);
            UnimetryMetric.AddUpDownCounter("protocol.updown", -2, "1", attributes);
            UnimetryMetric.RecordGauge("protocol.gauge", 12, "By", attributes);
            var histogram = UnimetryMetric.CreateHistogram("protocol.histogram", "ms", attributes);
            foreach (var value in new[] { 0d, 5d, 5.1d, 10001d }) histogram.Record(value);
            var flush = UnimetryClient.FlushAsync();
            yield return Wait(flush);
            Assert.IsFalse(flush.IsFaulted, flush.Exception?.ToString());
            var requests = server.Snapshot();
            foreach (var path in new[] { "/v1/traces", "/v1/metrics", "/v1/logs" })
                Assert.IsTrue(requests.Any(r => r.Path == path), path);
            Assert.IsTrue(requests.All(r => r.ContentType == "application/x-protobuf"));
            Capture("live-protobuf", requests);
        }

        [UnityTest]
        public IEnumerator Metrics_BothProtocols_PreserveFixedSeriesAndHistogramBoundaries()
        {
            foreach (var protocol in new[] { OtlpProtocol.HttpJson, OtlpProtocol.HttpProtobuf })
            {
                using var server = new Receiver();
                UnimetryClient.Initialize(Options(server, protocol));
                var east = UnimetryMetric.CreateCounter("series.counter", "1", new MetricAttribute("region", "east"));
                var west = UnimetryMetric.CreateCounter("series.counter", "1", new MetricAttribute("region", "west"));
                east.Add(3); west.Add(7);
                var positive = UnimetryMetric.CreateHistogram("series.histogram", "ms", new MetricAttribute("region", "east"));
                var negative = UnimetryMetric.CreateHistogram("series.histogram", "ms", new MetricAttribute("region", "west"));
                foreach (var value in new[] { 0d, 5d, 5.1d, 10001d }) positive.Record(value);
                foreach (var value in new[] { -2d, 0d, 5d, 10001d }) negative.Record(value);
                var flush = UnimetryClient.FlushAsync();
                yield return Wait(flush);
                Assert.IsFalse(flush.IsFaulted, flush.Exception?.ToString());
                var requests = server.Snapshot();
                Assert.AreEqual(1, requests.Length);
                Assert.AreEqual("/v1/metrics", requests[0].Path);
                Assert.AreEqual(protocol == OtlpProtocol.HttpJson ? "application/json" : "application/x-protobuf", requests[0].ContentType);
                Capture(protocol == OtlpProtocol.HttpJson ? "metrics-json" : "metrics-protobuf", requests);
                UnimetryClient.Shutdown();
            }
        }

        [UnityTest]
        public IEnumerator DefaultJson_AndOldNativeJsonQueue_RemainJsonWhenSelectingProtobuf()
        {
            using var server = new Receiver();
            UnimetryClient.Initialize(Options(server, OtlpProtocol.HttpJson));
            UnimetryEvent.Write("default.json");
            var flush = UnimetryClient.FlushAsync();
            yield return Wait(flush);
            Assert.IsFalse(flush.IsFaulted);
            Assert.IsTrue(server.Snapshot().All(r => r.ContentType == "application/json"));
            Capture("default-json", server.Snapshot());
            UnimetryClient.Shutdown();
            NativePersistence.EnsureNativeQueueDirectory();
            var oldBody = Encoding.UTF8.GetBytes("{\"resourceLogs\":[]}");
            using (var file = new BinaryWriter(File.Create(NativePersistence.NativeExportQueuePath)))
            {
                file.Write((uint)(oldBody.Length + 1)); file.Write((byte)2); file.Write(oldBody);
            }
            var previous = server.Snapshot().Length;
            server.Status = 503;
            UnimetryClient.Initialize(Options(server, OtlpProtocol.HttpProtobuf));
            flush = UnimetryClient.FlushAsync();
            yield return Wait(flush);
            Assert.Greater(new FileInfo(NativePersistence.NativeExportQueuePath).Length, 0);
            Assert.IsTrue(server.Snapshot().Skip(previous).All(r => r.ContentType == "application/json"));
            server.Status = 200;
            flush = UnimetryClient.FlushAsync();
            yield return Wait(flush);
            var replay = server.Snapshot().Skip(previous).Last(r => r.Path == "/v1/logs");
            Assert.AreEqual("application/json", replay.ContentType);
            CollectionAssert.AreEqual(oldBody, replay.Body);
            Assert.AreEqual(0, new FileInfo(NativePersistence.NativeExportQueuePath).Length);
            Capture("old-json-replay", new[] { replay });
        }

        [UnityTest]
        public IEnumerator ManagedMigration_DrainsEveryRecordWithSmallerLimitsAndProtobuf()
        {
            using var server = new Receiver();
            var queue = new PersistentQueue(8);
            for (var i = 0; i < 5; i++) queue.Enqueue(Pending("migration." + i));
            var events = new EventBuffer(8);
            events.SetSaveImmediately(true);
            // Persist a full legacy event record without starting a second live pipeline.
            for (var i = 0; i < 5; i++)
            {
                var handle = EventHandlePool.Rent("migration.event." + i, EventClock.Timestamp(), 100);
                events.WriteHandle(handle, 200);
                EventHandlePool.Return(handle);
            }
            var options = Options(server, OtlpProtocol.HttpProtobuf);
            options.MaxBatchSize = 2; options.MaxQueueSize = 1; options.MaxEventBuffer = 1;
            UnimetryClient.Initialize(options);
            var flush = UnimetryClient.FlushAsync();
            yield return Wait(flush);
            Assert.IsFalse(flush.IsFaulted, flush.Exception?.ToString());
            Assert.IsTrue(Umq1Migrator.IsMigrated());
            Assert.AreEqual(0, new PersistentQueue(1).Count);
            var requests = server.Snapshot();
            Assert.IsTrue(requests.All(r => r.ContentType == "application/x-protobuf"));
            Assert.AreEqual(9, requests.Length); // 3 error-log batches, 3 span batches, 3 event batches.
            Capture("managed-migration", requests);
        }

        [Test]
        public void DurableManagedQueue_PeekSurvivesReloadUntilCommit()
        {
            var queue = new PersistentQueue(8);
            for (var i = 0; i < 5; i++) queue.Enqueue(Pending("preserve." + i));
            var smaller = new PersistentQueue(1);
            Assert.AreEqual(5, smaller.Count);
            var batch = smaller.PeekBatch(2);
            Assert.AreEqual(5, new PersistentQueue(1).Count);
            smaller.CommitBatch(batch);
            Assert.AreEqual(3, new PersistentQueue(1).Count);
        }

        [UnityTest]
        public IEnumerator ManagedMigration_FailureRetainsEveryUnsentRecordUntilRecovery()
        {
            using var server = new Receiver { Status = 503 };
            var queue = new PersistentQueue(8);
            for (var i = 0; i < 5; i++) queue.Enqueue(Pending("retry.migration." + i));
            var options = Options(server, OtlpProtocol.HttpProtobuf);
            options.MaxQueueSize = 1; options.MaxBatchSize = 2;
            UnimetryClient.Initialize(options);
            var flush = UnimetryClient.FlushAsync();
            yield return Wait(flush);
            Assert.AreEqual(5, new PersistentQueue(1).Count);
            Assert.IsFalse(Umq1Migrator.IsMigrated());
            server.Status = 200;
            flush = UnimetryClient.FlushAsync();
            yield return Wait(flush);
            Assert.AreEqual(0, new PersistentQueue(1).Count);
            Assert.IsTrue(Umq1Migrator.IsMigrated());
        }

        private static PendingExport Pending(string message) => new PendingExport {
            Message = message, Severity = "Error", Source = "Manual", TraceId = "00000000000000010000000000000002",
            SpanId = "0000000000000003", CapturedAtUnixNano = 123, IncludeSpan = true,
        };

        private static IEnumerator Wait(Task task)
        {
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (!task.IsCompleted && DateTime.UtcNow < deadline) yield return null;
            Assert.IsTrue(task.IsCompleted, "export deadline");
        }

        private static UnimetryOptions Options(Receiver receiver, OtlpProtocol protocol) => new UnimetryOptions {
            Endpoint = receiver.Endpoint, Protocol = protocol, ServiceName = "protocol-tests", CaptureBuiltInMetrics = false,
            FlushInterval = TimeSpan.FromHours(1), Headers = new Dictionary<string, string> {
                ["Authorization"] = "Bearer test-token", ["X-Unimetry-Test"] = "retained", ["Content-Type"] = "text/plain",
            },
        };

        private static void StartTransport(Receiver receiver, OtlpProtocol protocol)
        {
            Assert.IsTrue(NativeCoreHost.TryInitialize(out var reason), reason);
            Assert.IsTrue(NativeExportTransport.TryStart(Options(receiver, protocol), out reason), reason);
        }

        private static void Capture(string scenario, Request[] requests)
        {
            var root = Environment.GetEnvironmentVariable("UNIMETRY_OTLP_CAPTURE_DIR");
            if (string.IsNullOrEmpty(root)) return;
            Directory.CreateDirectory(root);
            for (var i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                var prefix = Path.Combine(root, scenario + "-" + i + "-" + request.Path.Substring(4));
                File.WriteAllBytes(prefix + (request.ContentType == "application/json" ? ".json" : ".bin"), request.Body);
            }
        }

        private sealed class Request
        {
            public string Method, Path, ContentType, Authorization, CustomHeader;
            public byte[] Body;
        }

        private sealed class Receiver : IDisposable
        {
            private readonly HttpListener listener = new HttpListener();
            private readonly List<Request> requests = new List<Request>();
            private readonly Task loop;
            internal readonly string Endpoint;
            internal int Status = 200;
            internal string ResponseType = "application/x-protobuf";
            internal byte[] ResponseBody = Array.Empty<byte>();

            internal Receiver()
            {
                var port = new TcpListener(IPAddress.Loopback, 0);
                port.Start();
                Endpoint = "http://127.0.0.1:" + ((IPEndPoint)port.LocalEndpoint).Port;
                port.Stop();
                listener.Prefixes.Add(Endpoint + "/"); listener.Start();
                loop = Task.Run(async () => {
                    while (listener.IsListening)
                    {
                        HttpListenerContext context;
                        try { context = await listener.GetContextAsync(); }
                        catch (Exception) { break; }
                        using var buffer = new MemoryStream();
                        context.Request.InputStream.CopyTo(buffer);
                        lock (requests) requests.Add(new Request {
                            Method = context.Request.HttpMethod, Path = context.Request.Url.AbsolutePath,
                            ContentType = context.Request.ContentType, Authorization = context.Request.Headers["Authorization"],
                            CustomHeader = context.Request.Headers["X-Unimetry-Test"], Body = buffer.ToArray(),
                        });
                        context.Response.StatusCode = Status;
                        context.Response.ContentType = ResponseType;
                        context.Response.ContentLength64 = ResponseBody.Length;
                        context.Response.OutputStream.Write(ResponseBody, 0, ResponseBody.Length);
                        context.Response.Close();
                    }
                });
            }
            internal Request[] Snapshot() { lock (requests) return requests.ToArray(); }
            public void Dispose() { listener.Close(); loop.Wait(TimeSpan.FromSeconds(2)); }
        }
    }
}
