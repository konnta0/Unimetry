using System;
using System.Threading;
using NUnit.Framework;
using Unimetry.Internal;
using Unimetry.NativeCore;

namespace Unimetry.Tests
{
    public sealed class MetricHandleTests
    {
        [SetUp]
        public void SetUp()
        {
            if (!NativeCoreProbe.LibraryExists) Assert.Ignore("Native core library unavailable");
            Stop();
        }

        [TearDown]
        public void TearDown()
        {
            if (NativeCoreProbe.LibraryExists) Stop();
        }

        [Test]
        public void BeforeInit_Disabled_DefaultAndInvalidHandles_AreSafe()
        {
            var counter = UnimetryMetric.CreateCounter("before.init");
            counter.Add();
            default(CounterHandle).Add();
            default(UpDownCounterHandle).Add(-1);
            default(GaugeHandle).Record(1);
            default(HistogramHandle).Record(1);
            UnimetryMetric.CreateCounter(null).Add();
            Start();
            counter.Add(2);
            MetricPipeline.Configure(false);
            counter.Add(100);
            var disabled = UnimetryMetric.CreateCounter("created.disabled");
            MetricPipeline.Configure(true);
            disabled.Add(3);
            default(CounterHandle).Add();
            UnimetryMetric.CreateCounter(" ").Add();
            Assert.AreEqual(2, Collect().Length);
            Assert.AreEqual(2, Find("before.init", NativeMetricKind.Counter).Sum);
            Assert.AreEqual(3, Find("created.disabled", NativeMetricKind.Counter).Sum);
        }

        [Test]
        public void FixedAttributes_AreCopiedAndShareTheEstablishedDynamicRoute()
        {
            var attributes = new[] { new MetricAttribute("region", "jp"), new MetricAttribute("ranked", true) };
            var counter = UnimetryMetric.CreateCounter("shared", "1", attributes);
            attributes[0] = new MetricAttribute("region", "eu");
            Start();
            var copy = counter;
            copy.Add(2);
            UnimetryMetric.AddCounter("shared", 3, "1", new MetricAttribute("ranked", true), new MetricAttribute("region", "jp"));
            UnimetryMetric.AddCounter("shared", 7, "1", attributes);
            var points = Collect();
            Assert.AreEqual(2, points.Length);
            Assert.AreEqual(5, Find("shared", NativeMetricKind.Counter, "1", new NativeAttr("region", "jp"), new NativeAttr("ranked", true)).Sum);
            Assert.AreEqual(7, Find("shared", NativeMetricKind.Counter, "1", new NativeAttr("region", "eu"), new NativeAttr("ranked", true)).Sum);
        }

        [Test]
        public void AllKinds_PreserveValidationGaugeLatestAndHistogramBuckets()
        {
            Start();
            var counter = UnimetryMetric.CreateCounter("counter");
            var up = UnimetryMetric.CreateUpDownCounter("up");
            var gauge = UnimetryMetric.CreateGauge("gauge");
            var histogram = UnimetryMetric.CreateHistogram("histogram", "ms");
            counter.Add(); counter.Add(2); counter.Add(0); counter.Add(-1); counter.Add(double.NaN);
            up.Add(2); up.Add(-5); up.Add(0); up.Add(double.PositiveInfinity);
            gauge.Record(7); gauge.Record(11); gauge.Record(double.NaN);
            histogram.Record(25); histogram.Record(75); histogram.Record(double.NegativeInfinity);
            Assert.AreEqual(4, Collect().Length);
            Assert.AreEqual(3, Find("counter", NativeMetricKind.Counter).Sum);
            Assert.AreEqual(-3, Find("up", NativeMetricKind.UpDownCounter).Sum);
            Assert.AreEqual(11, Find("gauge", NativeMetricKind.Gauge).Sum);
            var hist = Find("histogram", NativeMetricKind.Histogram, "ms");
            Assert.AreEqual(2, hist.Count);
            Assert.AreEqual(100, hist.Sum);
            Assert.AreEqual(25, hist.Min);
            Assert.AreEqual(75, hist.Max);
            var buckets = new ulong[16];
            Assert.AreEqual(16, NativeTelemetry.ReadBuckets(hist.BucketIndex, buckets));
            Assert.AreEqual(1, buckets[3]);
            Assert.AreEqual(1, buckets[5]);
            Assert.AreEqual(0, Collect().Length, "delta windows reset");
        }

        [Test]
        public void Restart_ReregistersAllHandleKindsInsteadOfReusingStaleIds()
        {
            Start();
            var counter = UnimetryMetric.CreateCounter("old.counter");
            var up = UnimetryMetric.CreateUpDownCounter("old.up");
            var gauge = UnimetryMetric.CreateGauge("old.gauge");
            var histogram = UnimetryMetric.CreateHistogram("old.hist");
            counter.Add(100); up.Add(100); gauge.Record(100); histogram.Record(100);
            Stop();
            Start();
            UnimetryMetric.CreateCounter("id.reused").Add(13);
            counter.Add(2); up.Add(-3); gauge.Record(7); histogram.Record(25);
            Assert.AreEqual(5, Collect().Length);
            Assert.AreEqual(13, Find("id.reused", NativeMetricKind.Counter).Sum);
            Assert.AreEqual(2, Find("old.counter", NativeMetricKind.Counter).Sum);
            Assert.AreEqual(-3, Find("old.up", NativeMetricKind.UpDownCounter).Sum);
            Assert.AreEqual(7, Find("old.gauge", NativeMetricKind.Gauge).Sum);
            Assert.AreEqual(25, Find("old.hist", NativeMetricKind.Histogram).Sum);
        }

        [Test]
        public void CapacityAndDefinitionConflicts_DoNotFallBackToOtherSeries()
        {
            var config = new NativeConfig { Shards = 1, MaxSeries = 4, MaxHistogramSeries = 1, MaxAttributes = 2 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            MetricPipeline.Configure(true);
            var c = UnimetryMetric.CreateCounter("capacity", "1", new MetricAttribute("id", 1));
            var wrongKind = UnimetryMetric.CreateGauge("capacity", "1");
            var wrongUnit = UnimetryMetric.CreateCounter("capacity", "By");
            var h = UnimetryMetric.CreateHistogram("h");
            var histFull = UnimetryMetric.CreateHistogram("h", null, new MetricAttribute("id", 2));
            var c2 = UnimetryMetric.CreateCounter("capacity", "1", new MetricAttribute("id", 2));
            var c3 = UnimetryMetric.CreateCounter("capacity", "1", new MetricAttribute("id", 3));
            var full = UnimetryMetric.CreateCounter("capacity", "1", new MetricAttribute("id", 4));
            c.Add(2); c2.Add(3); c3.Add(5); h.Record(25);
            for (var i = 0; i < 10; i++) { full.Add(100); histFull.Record(100); wrongKind.Record(100); wrongUnit.Add(100); }
            Assert.AreEqual(4, Collect().Length);
            Assert.AreEqual(2, Find("capacity", NativeMetricKind.Counter, "1", new NativeAttr("id", 1L)).Sum);
            Assert.AreEqual(3, Find("capacity", NativeMetricKind.Counter, "1", new NativeAttr("id", 2L)).Sum);
            Assert.AreEqual(5, Find("capacity", NativeMetricKind.Counter, "1", new NativeAttr("id", 3L)).Sum);
            Assert.AreEqual(25, Find("h", NativeMetricKind.Histogram).Sum);
            Stop(); Start();
            full.Add(7); histFull.Record(75);
            Assert.AreEqual(2, Collect().Length);
            Assert.AreEqual(7, Find("capacity", NativeMetricKind.Counter, "1", new NativeAttr("id", 4L)).Sum);
            Assert.AreEqual(75, Find("h", NativeMetricKind.Histogram, new NativeAttr("id", 2L)).Sum);
        }

        [Test]
        public void SharedHandle_ConcurrentFirstUseAndRestart_DoNotMisattribute()
        {
            var c = UnimetryMetric.CreateCounter("concurrent");
            Start();
            var threads = new Thread[4];
            for (var t = 0; t < threads.Length; t++)
            {
                threads[t] = new Thread(() => { for (var i = 0; i < 2000; i++) c.Add(); });
                threads[t].Start();
            }
            foreach (var thread in threads) thread.Join();
            Collect();
            Assert.AreEqual(8000, Find("concurrent", NativeMetricKind.Counter).Sum);
            var stop = 0;
            var producer = new Thread(() => { while (Volatile.Read(ref stop) == 0) c.Add(); });
            producer.Start();
            try
            {
                for (var i = 0; i < 10; i++)
                {
                    Stop(); Start();
                    UnimetryMetric.CreateCounter("sentinel").Add(13);
                    Thread.Yield();
                    Collect();
                    Assert.AreEqual(13, Find("sentinel", NativeMetricKind.Counter).Sum);
                }
            }
            finally { Volatile.Write(ref stop, 1); producer.Join(); }
        }

        [Test]
        public void FixedAttributes_NormalizeTypesDuplicatesAndTheEightAttributePrefix()
        {
            Start();
            var counter = UnimetryMetric.CreateCounter(" normalized ", " 1 ",
                new MetricAttribute(" ", "ignored"),
                new MetricAttribute("null", (string)null),
                new MetricAttribute("nan", double.NaN),
                new MetricAttribute(" mode ", "old"),
                new MetricAttribute("mode", "new"),
                new MetricAttribute("players", long.MaxValue),
                new MetricAttribute("ranked", true),
                new MetricAttribute("ratio", 0.5),
                new MetricAttribute("ninth", "ignored"));
            counter.Add(2);
            UnimetryMetric.AddCounter("normalized", 3, "1",
                new MetricAttribute("ratio", 0.5), new MetricAttribute("ranked", true),
                new MetricAttribute("players", long.MaxValue), new MetricAttribute("mode", "new"));
            Assert.AreEqual(1, Collect().Length);
            Assert.AreEqual(5, Find("normalized", NativeMetricKind.Counter, "1",
                new NativeAttr("mode", "new"), new NativeAttr("players", long.MaxValue),
                new NativeAttr("ranked", true), new NativeAttr("ratio", 0.5)).Sum);
        }

        [Test]
        public void RegistrationDoesNotRecordAndRejectedLazyValuesDoNotConsumeCapacity()
        {
            var lazy = UnimetryMetric.CreateCounter("lazy.invalid");
            var config = new NativeConfig { Shards = 1, MaxSeries = 1, MaxHistogramSeries = 1 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            MetricPipeline.Configure(true);
            lazy.Add(0); lazy.Add(-1); lazy.Add(double.NaN); lazy.Add(double.PositiveInfinity);
            var valid = UnimetryMetric.CreateCounter("valid");
            Assert.AreEqual(0, Collect().Length, "registration must not create an observation");
            valid.Add(13);
            lazy.Add();
            Assert.AreEqual(1, Collect().Length);
            Assert.AreEqual(13, Find("valid", NativeMetricKind.Counter).Sum);
        }

        [Test]
        public void MixedFixedAndNameBasedProducers_PreserveSumsAndRestartWithoutStaleCaches()
        {
            var fixedCounter = UnimetryMetric.CreateCounter("mixed.fixed");
            var attrs = new[] { new MetricAttribute("producer", "dynamic") };
            Start();
            Action record = () =>
            {
                fixedCounter.Add();
                UnimetryMetric.AddCounter("mixed.empty");
                UnimetryMetric.AddCounter("mixed.attrs", 1, null, attrs);
            };
            var threads = new Thread[4];
            for (var i = 0; i < threads.Length; i++)
            {
                threads[i] = new Thread(() => { for (var j = 0; j < 1000; j++) record(); });
                threads[i].Start();
            }
            foreach (var thread in threads) Assert.IsTrue(thread.Join(10000), "producer stalled");
            Assert.AreEqual(3, Collect().Length);
            Assert.AreEqual(4000, Find("mixed.fixed", NativeMetricKind.Counter).Sum);
            Assert.AreEqual(4000, Find("mixed.empty", NativeMetricKind.Counter).Sum);
            Assert.AreEqual(4000, Find("mixed.attrs", NativeMetricKind.Counter, new NativeAttr("producer", "dynamic")).Sum);
            var stop = 0;
            var producer = new Thread(() => { while (Volatile.Read(ref stop) == 0) record(); });
            producer.Start();
            try
            {
                for (var i = 0; i < 20; i++)
                {
                    Stop(); Start();
                    UnimetryMetric.AddCounter("mixed.sentinel", 13);
                    Thread.Yield();
                    Collect();
                    Assert.AreEqual(13, Find("mixed.sentinel", NativeMetricKind.Counter).Sum);
                }
            }
            finally { Volatile.Write(ref stop, 1); Assert.IsTrue(producer.Join(10000), "restart producer stalled"); }
        }

        [Test]
        public void AllocationAndCallbackExport_AllFourPublicHandles()
        {
            TestContext.WriteLine(FixedMetricHandleScenarios.Measure());
        }

        private NativeMetricPoint[] collected;

        private NativeMetricPoint[] Collect()
        {
            Assert.AreEqual(0, NativeTelemetry.Collect(out var info));
            collected = new NativeMetricPoint[info.Points];
            for (var i = 0; i < collected.Length; i++) Assert.AreEqual(0, NativeTelemetry.ReadPoint(i, out collected[i]));
            return collected;
        }

        private NativeMetricPoint Find(string name, NativeMetricKind kind, params NativeAttr[] attrs) => Find(name, kind, null, attrs);

        private NativeMetricPoint Find(string name, NativeMetricKind kind, string unit, params NativeAttr[] attrs)
        {
            Assert.AreEqual(0, NativeTelemetry.RegisterInstrument(name, unit, kind, out var instrument));
            Assert.AreEqual(0, NativeTelemetry.GetSeries(instrument, attrs, out var series));
            foreach (var point in collected) if (point.Series == series) return point;
            Assert.Fail("Missing series: " + name);
            return default;
        }

        private static void Start()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            MetricPipeline.Configure(true);
        }

        private static void Stop()
        {
            MetricPipeline.Configure(false);
            NativeRecordBridge.Deactivate();
            NativeTelemetry.StopExport();
            NativeTelemetry.Shutdown();
        }
    }
}
