using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unimetry.Internal;
using Unimetry.NativeCore;
using UnityEngine.TestTools;

namespace Unimetry.Tests
{
    /// <summary>
    /// Checks that the native core produces the same results as the managed implementation
    /// and that it stays correct at its limits and across threads.
    /// </summary>
    public sealed class NativeCoreEquivalenceTests
    {
        private static readonly string[] AttributeKeys = { "a", "b", "c", " d ", "d", "", "e", "ab" };
        private static readonly string[] AttributeStrings = { "x", "y", "日本語", string.Empty, null };

        private static readonly InstrumentSpec[] Instruments =
        {
            new InstrumentSpec("t.counter", "1", NativeMetricKind.Counter),
            new InstrumentSpec("t.updown", "1", NativeMetricKind.UpDownCounter),
            new InstrumentSpec("t.gauge", "By", NativeMetricKind.Gauge),
            new InstrumentSpec("t.hist", "ms", NativeMetricKind.Histogram),
        };

        private static readonly double[] CounterValues = { 1d, 2.5d, 0d, -1d, double.NaN, double.PositiveInfinity, 3d, 1e308d };
        private static readonly double[] OtherValues = { -5.5d, 0d, 7d, 100d, 1e5d, double.NaN, double.NegativeInfinity, 75d, 1e308d, 2500d };

        [SetUp]
        public void SetUp()
        {
            RequireLibrary();
            NativeTraceContext.Clear();
            TraceContext.Clear();
            NativeTelemetry.Shutdown();
        }

        [TearDown]
        public void TearDown()
        {
            if (!NativeCoreProbe.LibraryExists)
            {
                return;
            }

            NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOn);
            NativeTelemetry.Shutdown();
            NativeTraceContext.Clear();
            TraceContext.Clear();
        }

        // ---- metrics ---------------------------------------------------------------------

        [Test]
        public void Metrics_PreregisteredSeries_MatchTheManagedBuffer([Values(1, 2, 3, 4, 5)] int seed)
        {
            var config = new NativeConfig { Shards = 4, MaxSeries = 1024, MaxHistogramSeries = 512, MaxAttributes = 4 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            var ids = RegisterInstruments();
            var buffer = new MetricBuffer(1, 4096, 4);
            var random = new Random(seed);
            var seriesByKey = new Dictionary<string, uint>();
            var keyBySeries = new Dictionary<uint, string>();

            for (var round = 0; round < 2; round++)
            {
                for (var operation = 0; operation < 1500; operation++)
                {
                    var instrument = random.Next(Instruments.Length);
                    var attributes = RandomAttributes(random, 3);
                    var value = RandomValue(random, instrument);
                    var key = Instruments[instrument].Name + "|" + CanonicalAttributes(attributes);
                    if (!seriesByKey.TryGetValue(key, out var series))
                    {
                        if (NativeTelemetry.GetSeries(ids[instrument], ToNative(attributes), out series) != 0)
                        {
                            // The series table is full. Neither side sees this operation.
                            continue;
                        }

                        seriesByKey[key] = series;
                        keyBySeries[series] = key;
                    }

                    ApplyManaged(buffer, instrument, value, attributes);
                    NativeTelemetry.Record(series, value);
                }

                AssertSameResults(buffer.Collect(10 + round), keyBySeries, compareLimits: false);
            }

            Assert.Greater(seriesByKey.Count, 50, "The random operations should cover many series.");
        }

        [Test]
        public void Metrics_DynamicAttributesAndLimits_MatchTheManagedBuffer([Values(11, 12, 13, 14)] int seed)
        {
            const int Limit = 24;
            var config = new NativeConfig { Shards = 2, MaxSeries = Limit, MaxHistogramSeries = Limit, MaxAttributes = 3 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            var ids = RegisterInstruments();
            var buffer = new MetricBuffer(1, Limit, 3);
            var random = new Random(seed);
            var seen = new Dictionary<string, KeyValuePair<int, MetricAttribute[]>>();

            for (var operation = 0; operation < 4000; operation++)
            {
                var instrument = random.Next(Instruments.Length);
                var attributes = RandomAttributes(random, 5);
                var value = RandomValue(random, instrument);
                ApplyManaged(buffer, instrument, value, attributes);
                NativeMetricAdapter.Record(ids[instrument], value, attributes);
                seen[Instruments[instrument].Name + "|" + CanonicalAttributes(attributes, 3)] =
                    new KeyValuePair<int, MetricAttribute[]>(instrument, attributes);
            }

            var batch = buffer.Collect(10);
            Assert.IsTrue(batch.InstrumentLimitReached, "The test must reach the series limit.");

            // The series limit is full, so looking a set up cannot create a new series.
            var keyBySeries = new Dictionary<uint, string>();
            foreach (var pair in seen)
            {
                if (NativeTelemetry.GetSeries(ids[pair.Value.Key], ToNative(pair.Value.Value), out var series) == 0)
                {
                    keyBySeries[series] = pair.Key;
                }
            }

            AssertSameResults(batch, keyBySeries, compareLimits: true);
        }

        [Test]
        public void Metrics_RejectedValuesDoNotConsumeTheSeriesLimit()
        {
            var config = new NativeConfig { Shards = 1, MaxSeries = 8, MaxHistogramSeries = 8, MaxAttributes = 2 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            var ids = RegisterInstruments();
            for (var index = 0; index < 100; index++)
            {
                var attribute = new[] { new MetricAttribute("k", index) };
                Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeMetricAdapter.Record(ids[0], double.NaN, attribute));
                Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeMetricAdapter.Record(ids[0], -1d, attribute));
            }

            Assert.AreEqual(0, NativeTelemetry.Collect(out var info));
            Assert.AreEqual(0, info.Points);
            Assert.IsFalse(info.SeriesLimitReached);
            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual(0UL, stats.Series);
        }

        [Test]
        public void Metrics_UnknownInstrumentAndSeriesAreRejected()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.Record(0, 1d));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.Record(123456, 1d));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.RecordWithAttributes(777, 1d, default));
            var tooMany = new NativeAttr[65];
            for (var index = 0; index < tooMany.Length; index++)
            {
                tooMany[index] = new NativeAttr("k" + index, 1L);
            }

            Assert.AreEqual(0, NativeTelemetry.RegisterInstrument("x", "1", NativeMetricKind.Counter, out var instrument));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.RecordWithAttributes(instrument, 1d, tooMany));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.RegisterInstrument("x", "1", NativeMetricKind.Gauge, out _));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.RegisterInstrument(" ", "1", NativeMetricKind.Counter, out _));
            NativeTelemetry.Shutdown();
            Assert.AreEqual(NativeCoreProbe.ErrState, NativeTelemetry.Record(1, 1d));
        }

        // ---- spans -----------------------------------------------------------------------

        [Test]
        public void Spans_MatchTheManagedTraceContext([Values(0, 1, 5, 8, 12)] int baggageCount)
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            var managed = new List<PendingExport>();
            TraceContext.SetSpanRecorder(managed.Add);
            for (var index = 0; index < baggageCount; index++)
            {
                var key = "key" + index;
                var value = "va=l\nue" + index;
                TraceContext.SetBaggage(key, value);
                Assert.AreEqual(0, NativeTelemetry.SetBaggage(key, value));
            }

            RunScenario(
                name => TraceContext.Start(name),
                span => span.Dispose());
            var nativeNames = new Dictionary<uint, string>();
            var expected = ShapeOf(managed);

            RunScenario(
                name =>
                {
                    var span = NativeTraceContext.Start(name);
                    nativeNames[NativeTraceContext.NameId(name)] = name;
                    return span;
                },
                span => span.End());

            var finished = new List<NativeFinishedSpan>();
            while (NativeTelemetry.PopSpan(out var item) == 1)
            {
                finished.Add(item);
            }

            Assert.AreEqual(expected, ShapeOf(finished, nativeNames));
            foreach (var item in finished)
            {
                Assert.AreEqual(1U, item.Status);
                Assert.LessOrEqual(item.StartUnixNano, item.EndUnixNano);
                Assert.IsTrue(item.Context.IsValid);
                Assert.AreEqual(32, item.Context.TraceIdHex.Length);
                Assert.AreEqual(16, item.Context.SpanIdHex.Length);
            }

            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual(stats.SpansStarted, stats.SpansEnded);
            Assert.AreEqual(0UL, stats.SpansLive);
        }

        [Test]
        public void Spans_ExtractTraceParentMatchesTheManagedRules()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            var headers = new[]
            {
                "00-0123456789abcdef0123456789abcdef-0123456789abcdef-01",
                "00-0123456789abcdef0123456789abcdef-0123456789abcdef-00",
                "00-00000000000000000000000000000000-0123456789abcdef-01",
                "00-0123456789abcdef0123456789abcdef-0000000000000000-01",
                "01-0123456789abcdef0123456789abcdef-0123456789abcdef-01",
                "00-0123456789abcdef0123456789abcdeg-0123456789abcdef-01",
                "00-0123456789abcdef0123456789abcdef-0123456789abcdef",
                "  00-0123456789ABCDEF0123456789ABCDEF-0123456789ABCDEF-01  ",
                "00-+123456789abcdef0123456789abcdef-0123456789abcdef-01",
                "00-0123456789abcdef0123456789abcdef-0123456789abcdef-0g",
                string.Empty,
                null,
            };
            foreach (var header in headers)
            {
                TraceContext.Clear();
                NativeTraceContext.Clear();
                var expected = TraceContext.ExtractTraceParent(header);
                Assert.AreEqual(expected, NativeTraceContext.ExtractTraceParent(header), header);
            }

            NativeTraceContext.Clear();
            Assert.IsTrue(NativeTraceContext.ExtractTraceParent("00-0123456789abcdef0123456789abcdef-0123456789abcdef-01"));
            using (var span = NativeTraceContext.Start("remote.child"))
            {
                Assert.AreEqual("0123456789abcdef0123456789abcdef", span.Context.TraceIdHex);
                Assert.AreEqual("0123456789abcdef", span.ParentSpanId.ToString("x16"));
                Assert.IsTrue(span.Context.Sampled);
                Assert.AreEqual("00-0123456789abcdef0123456789abcdef-" + span.Context.SpanIdHex + "-01", NativeTraceContext.FormatTraceParent(span.Context));
            }

            NativeTelemetry.PopSpan(out var finished);
            Assert.IsTrue(finished.HasParent);
            Assert.IsTrue(finished.RemoteParent);
        }

        [UnityTest]
        public IEnumerator Spans_ContextFollowsAwaitAndThreadPool()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            var task = CrossAwait();
            while (!task.IsCompleted)
            {
                yield return null;
            }

            if (task.IsFaulted)
            {
                throw task.Exception;
            }

            Assert.IsFalse(NativeTraceContext.TryGetCurrent(out _), "The outer flow must not see the async span.");
            var finished = new List<NativeFinishedSpan>();
            while (NativeTelemetry.PopSpan(out var item) == 1)
            {
                finished.Add(item);
            }

            Assert.AreEqual(3, finished.Count);
            var byName = new Dictionary<uint, NativeFinishedSpan>();
            foreach (var item in finished)
            {
                byName[item.NameId] = item;
            }

            var outer = byName[NativeTraceContext.NameId("async.outer")];
            var after = byName[NativeTraceContext.NameId("async.after")];
            var pool = byName[NativeTraceContext.NameId("async.pool")];
            Assert.AreEqual(outer.Context.SpanId, after.ParentSpanId);
            Assert.AreEqual(after.Context.SpanId, pool.ParentSpanId, "The thread-pool span is a child of the span that was open when it started.");
            Assert.AreEqual(outer.Context.TraceLow, after.Context.TraceLow);
            Assert.AreEqual(outer.Context.TraceLow, pool.Context.TraceLow);
        }

        [Test]
        public void Spans_NotSampledSpansPropagateContextAndRecordNothing()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            Assert.AreEqual(0, NativeTelemetry.SetSampler(NativeSamplerKind.AlwaysOff));
            Assert.AreEqual(0, NativeTelemetry.RegisterSpanName("off", out var name));
            Assert.AreEqual(0, NativeTelemetry.StartSpan(name, out var root));
            Assert.IsFalse(root.Recorded);
            Assert.AreEqual(NativeTelemetry.NonRecordingHandle, root.Handle);
            Assert.IsTrue(root.Context.IsValid);
            Assert.AreEqual(0, NativeTelemetry.StartSpan(name, in root.Context, out var child));
            Assert.IsFalse(child.Recorded);
            Assert.AreEqual(root.Context.TraceLow, child.Context.TraceLow);
            Assert.AreEqual(root.Context.SpanId, child.ParentSpanId);
            Assert.AreEqual("00-" + child.Context.TraceIdHex + "-" + child.Context.SpanIdHex + "-00", NativeTraceContext.FormatTraceParent(child.Context));
            Assert.AreEqual(0, NativeTelemetry.EndSpan(child.Handle));
            Assert.AreEqual(0, NativeTelemetry.EndSpan(root.Handle));
            Assert.AreEqual(0, NativeTelemetry.PopSpan(out _));
            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual(0UL, stats.SpansStarted);
            Assert.AreEqual(2UL, stats.SpansUnsampled);
            Assert.AreEqual(0UL, stats.SpansLive);

            // Parent-based: the remote parent decides, and a root follows the fallback.
            Assert.AreEqual(0, NativeTelemetry.SetSampler(NativeSamplerKind.ParentBasedAlwaysOff));
            var sampledParent = new NativeSpanContext { TraceHigh = 1, TraceLow = 2, SpanId = 3, Sampled = true, Remote = true };
            var unsampledParent = new NativeSpanContext { TraceHigh = 1, TraceLow = 2, SpanId = 3, Sampled = false, Remote = true };
            Assert.AreEqual(0, NativeTelemetry.StartSpan(name, in sampledParent, out var followed));
            Assert.IsTrue(followed.Recorded);
            Assert.AreEqual(0, NativeTelemetry.StartSpan(name, in unsampledParent, out var skipped));
            Assert.IsFalse(skipped.Recorded);
            Assert.AreEqual(0, NativeTelemetry.StartSpan(name, out var fallback));
            Assert.IsFalse(fallback.Recorded);
            Assert.AreEqual(0, NativeTelemetry.EndSpan(followed.Handle));

            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.SetSampler(NativeSamplerKind.TraceIdRatio, 1.5d));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.SetSampler(NativeSamplerKind.TraceIdRatio, double.NaN));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.SetSampler((NativeSamplerKind)99));
        }

        [Test]
        public void Spans_StatusAndNames()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            using (var span = NativeTraceContext.Start("failing"))
            {
                span.SetError();
            }

            Assert.AreEqual(1, NativeTelemetry.PopSpan(out var finished));
            Assert.AreEqual(2U, finished.Status);

            // A null or empty name falls back to the overflow name instead of failing.
            using (var span = NativeTraceContext.Start((string)null))
            {
                Assert.IsTrue(span.IsValid);
            }

            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.RegisterSpanName(string.Empty, out _));
        }

        [Test]
        public void Spans_NameTableOverflowUsesTheReservedName()
        {
            var config = new NativeConfig { Shards = 1, MaxSpanNames = 4 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            var ids = new HashSet<uint>();
            for (var index = 0; index < 10; index++)
            {
                using (var span = NativeTraceContext.Start("name" + index))
                {
                    Assert.IsTrue(span.IsValid, "name" + index);
                }

                ids.Add(NativeTraceContext.NameId("name" + index));
            }

            Assert.LessOrEqual(ids.Count, 4);
            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual(10UL, stats.SpansEnded);
        }

        // ---- capacity and handles --------------------------------------------------------

        [Test]
        public void Spans_ExhaustionNeverBlocksAndSlotsAreReused()
        {
            var config = new NativeConfig { Shards = 1, SpanSlotsPerShard = 4, SpanQueuePerShard = 4 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            Assert.AreEqual(0, NativeTelemetry.RegisterSpanName("slot", out var name));
            var handles = new List<ulong>();
            for (var index = 0; index < 4; index++)
            {
                Assert.AreEqual(0, NativeTelemetry.StartSpan(name, out var started));
                handles.Add(started.Handle);
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (var index = 0; index < 1000; index++)
            {
                Assert.AreEqual(NativeCoreProbe.ErrFull, NativeTelemetry.StartSpan(name, out _));
            }

            watch.Stop();
            Assert.Less(watch.ElapsedMilliseconds, 1000, "A full table must refuse immediately.");
            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual(1000UL, stats.SpansDroppedFull);
            Assert.AreEqual(4UL, stats.SpansLive);

            Assert.AreEqual(0, NativeTelemetry.EndSpan(handles[0]));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.EndSpan(handles[0]), "A repeated end is rejected.");
            Assert.AreEqual(0, NativeTelemetry.StartSpan(name, out var reused));
            Assert.AreNotEqual(handles[0], reused.Handle, "A reused slot must carry a new generation.");
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.EndSpan(handles[0]), "The stale handle must not end the new span.");
            Assert.AreEqual(0, NativeTelemetry.EndSpan(reused.Handle));
            for (var index = 1; index < 4; index++)
            {
                Assert.AreEqual(0, NativeTelemetry.EndSpan(handles[index]));
            }

            Assert.AreEqual(0, NativeTelemetry.ReadStats(out stats));
            Assert.AreEqual(0UL, stats.SpansLive);
            Assert.GreaterOrEqual(stats.SpansInvalidEnd, 2UL);
        }

        [Test]
        public void Spans_FullFinishedQueueDropsAndCounts()
        {
            var config = new NativeConfig { Shards = 1, SpanSlotsPerShard = 8, SpanQueuePerShard = 4 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            Assert.AreEqual(0, NativeTelemetry.RegisterSpanName("queue", out var name));
            for (var index = 0; index < 8; index++)
            {
                Assert.AreEqual(0, NativeTelemetry.StartSpan(name, out var started));
                Assert.AreEqual(0, NativeTelemetry.EndSpan(started.Handle));
            }

            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual(0UL, stats.SpansLive, "A dropped record must still free its slot.");
            var popped = 0;
            while (NativeTelemetry.PopSpan(out _) == 1)
            {
                popped++;
            }

            Assert.AreEqual(8UL, (ulong)popped + stats.SpansDroppedQueue);
            Assert.Greater(stats.SpansDroppedQueue, 0UL);
        }

        [Test]
        public void Spans_HandlesDoNotSurviveReinitialisation()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            Assert.AreEqual(0, NativeTelemetry.RegisterSpanName("old", out var name));
            Assert.AreEqual(0, NativeTelemetry.StartSpan(name, out var old));
            Assert.AreEqual(0, NativeTelemetry.Shutdown());
            Assert.AreEqual(NativeCoreProbe.ErrState, NativeTelemetry.EndSpan(old.Handle));
            Assert.AreEqual(0, NativeTelemetry.Init());
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.EndSpan(old.Handle));
            Assert.AreEqual(0, NativeTelemetry.PopSpan(out _));
            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual(0UL, stats.SpansLive);
        }

        [Test]
        public void Spans_InvalidHandlesAreRejected()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            var random = new Random(7);
            var bytes = new byte[8];
            for (var index = 0; index < 5000; index++)
            {
                random.NextBytes(bytes);
                var handle = BitConverter.ToUInt64(bytes, 0);
                if (handle == NativeTelemetry.NonRecordingHandle)
                {
                    continue;
                }

                Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.EndSpan(handle));
                Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.SetSpanStatus(handle, 1));
            }

            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.EndSpan(0));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.StartSpan(0, out _));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.StartSpan(999999, out _));
            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual(0UL, stats.SpansLive);
        }

        [Test]
        public void Spans_LongRunKeepsCountsExact()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            Assert.AreEqual(0, NativeTelemetry.RegisterSpanName("long", out var name));
            const int Total = 300000;
            var popped = 0UL;
            for (var index = 0; index < Total; index++)
            {
                Assert.AreEqual(0, NativeTelemetry.StartSpan(name, out var started));
                Assert.AreEqual(0, NativeTelemetry.EndSpan(started.Handle));
                if (index % 64 == 63)
                {
                    while (NativeTelemetry.PopSpan(out _) == 1)
                    {
                        popped++;
                    }
                }
            }

            while (NativeTelemetry.PopSpan(out _) == 1)
            {
                popped++;
            }

            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual((ulong)Total, stats.SpansStarted);
            Assert.AreEqual((ulong)Total, stats.SpansEnded);
            Assert.AreEqual((ulong)Total, popped + stats.SpansDroppedQueue);
            Assert.AreEqual(0UL, stats.SpansLive);
            Assert.AreEqual(0UL, stats.SpansDroppedFull);
        }

        // ---- threads ---------------------------------------------------------------------

        [Test]
        public void Threads_CountersAndSpansLoseNothing([Values(2, 4, 8)] int threads)
        {
            var config = new NativeConfig { Shards = 8, MaxSeries = 64, SpanSlotsPerShard = 1024, SpanQueuePerShard = 4096 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            Assert.AreEqual(0, NativeTelemetry.RegisterInstrument("shared", "1", NativeMetricKind.Counter, out var instrument));
            Assert.AreEqual(0, NativeTelemetry.GetSeries(instrument, default, out var shared));
            Assert.AreEqual(0, NativeTelemetry.RegisterSpanName("threads", out var name));
            var own = new uint[threads];
            for (var index = 0; index < threads; index++)
            {
                Assert.AreEqual(0, NativeTelemetry.RegisterInstrument("own" + index, "1", NativeMetricKind.Counter, out var ownInstrument));
                Assert.AreEqual(0, NativeTelemetry.GetSeries(ownInstrument, default, out own[index]));
            }

            const int PerThread = 20000;
            var handoff = new System.Collections.Concurrent.ConcurrentQueue<ulong>();
            var failures = 0;
            var workers = new Thread[threads];
            for (var index = 0; index < threads; index++)
            {
                var slot = index;
                workers[index] = new Thread(() =>
                {
                    for (var count = 0; count < PerThread; count++)
                    {
                        if (NativeTelemetry.Record(shared, 1d) != 0 || NativeTelemetry.Record(own[slot], 1d) != 0)
                        {
                            Interlocked.Increment(ref failures);
                        }

                        if (count % 4 == 0)
                        {
                            if (NativeTelemetry.StartSpan(name, out var started) != 0)
                            {
                                Interlocked.Increment(ref failures);
                            }
                            else if (count % 8 == 0)
                            {
                                handoff.Enqueue(started.Handle);
                            }
                            else if (NativeTelemetry.EndSpan(started.Handle) != 0)
                            {
                                Interlocked.Increment(ref failures);
                            }
                        }

                        if (count % 8 == 0 && handoff.TryDequeue(out var other))
                        {
                            // Ended on a different thread than the one that started it.
                            if (NativeTelemetry.EndSpan(other) != 0)
                            {
                                Interlocked.Increment(ref failures);
                            }
                        }
                    }
                });
            }

            foreach (var worker in workers)
            {
                worker.Start();
            }

            foreach (var worker in workers)
            {
                worker.Join();
            }

            while (handoff.TryDequeue(out var rest))
            {
                Assert.AreEqual(0, NativeTelemetry.EndSpan(rest));
            }

            Assert.AreEqual(0, failures);
            Assert.AreEqual(0, NativeTelemetry.Collect(out var info));
            var sums = new Dictionary<uint, double>();
            for (var index = 0; index < info.Points; index++)
            {
                Assert.AreEqual(0, NativeTelemetry.ReadPoint(index, out var point));
                sums[point.Series] = point.Sum;
            }

            Assert.AreEqual((double)threads * PerThread, sums[shared]);
            for (var index = 0; index < threads; index++)
            {
                Assert.AreEqual((double)PerThread, sums[own[index]]);
            }

            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            var expectedSpans = (ulong)threads * (PerThread / 4);
            Assert.AreEqual(expectedSpans, stats.SpansStarted + stats.SpansDroppedFull);
            Assert.AreEqual(stats.SpansStarted, stats.SpansEnded);
            Assert.AreEqual(0UL, stats.SpansLive);
            var popped = 0UL;
            while (NativeTelemetry.PopSpan(out _) == 1)
            {
                popped++;
            }

            Assert.AreEqual(stats.SpansEnded, popped + stats.SpansDroppedQueue);
        }

        [Test]
        public void Threads_RecordingDuringCollectionCountsEveryRecordOnce()
        {
            var config = new NativeConfig { Shards = 4, MaxSeries = 16, MaxHistogramSeries = 4 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            Assert.AreEqual(0, NativeTelemetry.RegisterInstrument("c", "1", NativeMetricKind.Counter, out var counterInstrument));
            Assert.AreEqual(0, NativeTelemetry.RegisterInstrument("h", "1", NativeMetricKind.Histogram, out var histogramInstrument));
            Assert.AreEqual(0, NativeTelemetry.GetSeries(counterInstrument, default, out var counter));
            Assert.AreEqual(0, NativeTelemetry.GetSeries(histogramInstrument, default, out var histogram));
            const int Threads = 4;
            const int PerThread = 50000;
            var workers = new Thread[Threads];
            for (var index = 0; index < Threads; index++)
            {
                workers[index] = new Thread(() =>
                {
                    for (var count = 0; count < PerThread; count++)
                    {
                        NativeTelemetry.Record(counter, 1d);
                        NativeTelemetry.Record(histogram, 5d);
                    }
                });
                workers[index].Start();
            }

            var counterTotal = 0d;
            var histogramCount = 0UL;
            var bucketTotal = 0UL;
            var buckets = new ulong[16];
            while (AnyAlive(workers))
            {
                Drain(counter, histogram, buckets, ref counterTotal, ref histogramCount, ref bucketTotal);
            }

            Drain(counter, histogram, buckets, ref counterTotal, ref histogramCount, ref bucketTotal);
            Assert.AreEqual((double)Threads * PerThread, counterTotal);
            Assert.AreEqual(bucketTotal, histogramCount, "The buckets must add up to the count.");
            Assert.Greater(histogramCount, 0UL);
            TestContext.WriteLine("histogram records kept=" + histogramCount + " of " + (ulong)Threads * PerThread);
            Assert.AreEqual(0, NativeTelemetry.ReadStats(out _));
        }

        [Test]
        public void Threads_ShardsSpreadAcrossThreads()
        {
            var config = new NativeConfig { Shards = 8 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            var seen = new System.Collections.Concurrent.ConcurrentDictionary<uint, int>();
            var workers = new Thread[8];
            for (var index = 0; index < workers.Length; index++)
            {
                workers[index] = new Thread(() => seen[NativeTelemetry.ThreadShard()] = 1);
                workers[index].Start();
                workers[index].Join();
            }

            foreach (var shard in seen.Keys)
            {
                Assert.Less(shard, 8U);
            }

            Assert.GreaterOrEqual(seen.Count, 4, "Threads should not all land on a few shards.");
        }

        // ---- logs ------------------------------------------------------------------------

        [Test]
        public void Logs_ForwardSeverityTimestampContextAndText()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            using (var span = NativeTraceContext.Start("log.parent"))
            {
                var context = span.Context;
                var messages = new[] { "hello", "日本語のログ", "emoji \uD83D\uDE00 pair", "tab\tand\nnewline", string.Empty };
                foreach (var message in messages)
                {
                    Assert.AreEqual(0, NativeTelemetry.EmitLog(9, 1234567890L, in context, message));
                    Assert.AreEqual(0, NativeTelemetry.EmitLogUtf8(13, 987654321L, in context, message));
                }

                foreach (var message in messages)
                {
                    Assert.AreEqual(1, NativeTelemetry.PopLog(out var first, out var firstText));
                    Assert.AreEqual(message, firstText);
                    Assert.AreEqual(9U, first.Severity);
                    Assert.AreEqual(1234567890L, first.TimestampUnixNano);
                    Assert.AreEqual(context.SpanId, first.Context.SpanId);
                    Assert.AreEqual(context.TraceLow, first.Context.TraceLow);
                    Assert.AreEqual(context.TraceHigh, first.Context.TraceHigh);
                    Assert.AreEqual(1, NativeTelemetry.PopLog(out var second, out var secondText));
                    Assert.AreEqual(message, secondText);
                    Assert.AreEqual(13U, second.Severity);
                }
            }

            Assert.AreEqual(0, NativeTelemetry.PopLog(out _, out _));
        }

        [Test]
        public void Logs_RejectBadInputAndBoundTheMemory()
        {
            var config = new NativeConfig { Shards = 1, LogQueuePerShard = 64, LogMaxMessageBytes = 128 };
            Assert.AreEqual(0, NativeTelemetry.Init(in config));
            var none = default(NativeSpanContext);
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.EmitLog(0, 0, in none, "x"));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.EmitLog(25, 0, in none, "x"));
            Assert.AreEqual(0, NativeTelemetry.EmitLog(9, 0, in none, "stamped"));
            Assert.AreEqual(1, NativeTelemetry.PopLog(out var stamped, out _));
            Assert.Greater(stamped.TimestampUnixNano, 0L, "A zero timestamp means now.");

            // An unpaired surrogate is replaced instead of producing invalid UTF-8.
            Assert.AreEqual(0, NativeTelemetry.EmitLog(9, 1, in none, "a\uD800b"));
            Assert.AreEqual(1, NativeTelemetry.PopLog(out _, out var replaced));
            Assert.AreEqual("a\uFFFDb", replaced);

            Assert.AreEqual(0, NativeTelemetry.EmitLog(9, 1, in none, new string('あ', 200)));
            Assert.AreEqual(1, NativeTelemetry.PopLog(out var truncated, out var text));
            Assert.IsTrue(truncated.Truncated);
            Assert.LessOrEqual(truncated.BodyBytes, 128);
            Assert.AreEqual(text, new string('あ', text.Length), "A cut must fall on a character boundary.");

            for (var index = 0; index < 1000; index++)
            {
                NativeTelemetry.EmitLog(9, 1, in none, "flood");
            }

            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.Greater(stats.LogsDropped, 0UL);
            Assert.AreEqual(1003UL, stats.LogsEmitted + stats.LogsDropped);
        }

        [Test]
        public void Logs_ForwarderUsesTheCurrentSpanContext()
        {
            Assert.AreEqual(0, NativeTelemetry.Init());
            var writer = NativeLogForwarder.CreateWriter();
            using (var span = NativeTraceContext.Start("forward"))
            {
                var entry = new UnimetryLogEntry(UnimetryLogKind.Log, "name", "message", UnimetrySeverity.Warn, 42L, 42L);
                writer(in entry);
                Assert.AreEqual(1, NativeTelemetry.PopLog(out var record, out var text));
                Assert.AreEqual("message", text);
                Assert.AreEqual((uint)UnimetrySeverity.Warn, record.Severity);
                Assert.AreEqual(42L, record.TimestampUnixNano);
                Assert.AreEqual(span.Context.SpanId, record.Context.SpanId);
            }

            var outside = new UnimetryLogEntry(UnimetryLogKind.Log, "name", "no span", UnimetrySeverity.Info, 43L, 43L);
            writer(in outside);
            Assert.AreEqual(1, NativeTelemetry.PopLog(out var plain, out _));
            Assert.AreEqual(0UL, plain.Context.SpanId);
        }

        [Test]
        public void Lifecycle_ConfigurationIsValidatedAndRestartResets()
        {
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.Init(new NativeConfig { Shards = 3 }));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.Init(new NativeConfig { Shards = 64 }));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.Init(new NativeConfig { SpanSlotsPerShard = 1u << 30 }));
            Assert.AreEqual(NativeCoreProbe.ErrState, NativeTelemetry.ReadStats(out _));

            Assert.AreEqual(0, NativeTelemetry.Init(new NativeConfig { Shards = 2 }));
            Assert.AreEqual(NativeCoreProbe.ErrState, NativeTelemetry.Init(new NativeConfig { Shards = 4 }), "Another configuration needs a shutdown first.");
            Assert.AreEqual(0, NativeTelemetry.Init(new NativeConfig { Shards = 2 }));
            Assert.AreEqual(0, NativeTelemetry.ReadStats(out var stats));
            Assert.AreEqual(2UL, stats.Shards);
            Assert.Less(stats.MemoryBudgetBytes, 64UL * 1024 * 1024);

            Assert.AreEqual(0, NativeTelemetry.RegisterInstrument("kept", "1", NativeMetricKind.Counter, out var instrument));
            Assert.AreEqual(0, NativeTelemetry.GetSeries(instrument, default, out var series));
            NativeTelemetry.Record(series, 5d);
            Assert.AreEqual(0, NativeTelemetry.Shutdown());
            Assert.AreEqual(0, NativeTelemetry.Init(new NativeConfig { Shards = 2 }));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeTelemetry.Record(series, 1d), "An old series id must not survive a restart.");
            Assert.AreEqual(0, NativeTelemetry.Collect(out var info));
            Assert.AreEqual(0, info.Points);
        }

        // ---- helpers ---------------------------------------------------------------------

        private static void RequireLibrary()
        {
            if (!NativeCoreProbe.LibraryExists)
            {
                Assert.Ignore("Native core dylib is absent. Run Native~/core/build.sh.");
            }
        }

        private static bool AnyAlive(Thread[] workers)
        {
            foreach (var worker in workers)
            {
                if (worker.IsAlive)
                {
                    return true;
                }
            }

            return false;
        }

        private static void Drain(
            uint counter,
            uint histogram,
            ulong[] buckets,
            ref double counterTotal,
            ref ulong histogramCount,
            ref ulong bucketTotal)
        {
            Assert.AreEqual(0, NativeTelemetry.Collect(out var info));
            for (var index = 0; index < info.Points; index++)
            {
                Assert.AreEqual(0, NativeTelemetry.ReadPoint(index, out var point));
                if (point.Series == counter)
                {
                    counterTotal += point.Sum;
                }
                else if (point.Series == histogram)
                {
                    histogramCount += point.Count;
                    Assert.AreEqual(16, NativeTelemetry.ReadBuckets(point.BucketIndex, buckets));
                    foreach (var value in buckets)
                    {
                        bucketTotal += value;
                    }
                }
            }
        }

        private static async Task CrossAwait()
        {
            using (NativeTraceContext.Start("async.outer", AmbientFlow.Async))
            {
                await Task.Yield();
                using (NativeTraceContext.Start("async.after", AmbientFlow.Async))
                {
                    await Task.Run(() =>
                    {
                        using (NativeTraceContext.Start("async.pool", AmbientFlow.Async))
                        {
                        }
                    });
                }
            }
        }

        /// <summary>The same span structure is produced through both implementations.</summary>
        private static void RunScenario<T>(Func<string, T> start, Action<T> end)
        {
            var a = start("A");
            var b = start("B");
            var c = start("C");
            end(c);
            var d = start("D");
            end(d);
            end(b);
            var e = start("E");
            end(e);
            end(a);
            var f = start("F");
            end(f);
        }

        private static string ShapeOf(List<PendingExport> exports)
        {
            var builder = new StringBuilder();
            var traces = new Dictionary<string, int>();
            var spans = new Dictionary<string, string>();
            foreach (var export in exports)
            {
                spans[export.SpanId] = export.SpanName;
            }

            foreach (var export in exports)
            {
                var parent = string.IsNullOrEmpty(export.ParentSpanId) ? "root" : spans[export.ParentSpanId];
                if (!traces.TryGetValue(export.TraceId, out var group))
                {
                    group = traces.Count;
                    traces[export.TraceId] = group;
                }

                builder.Append(export.SpanName).Append('<').Append(parent).Append(" t").Append(group)
                    .Append(" s").Append(export.SpanStatusCode)
                    .Append(" b[").Append(export.Baggage).Append("]\n");
            }

            return builder.ToString();
        }

        private static string ShapeOf(List<NativeFinishedSpan> spans, Dictionary<uint, string> names)
        {
            var builder = new StringBuilder();
            var traces = new Dictionary<string, int>();
            var byId = new Dictionary<ulong, string>();
            foreach (var span in spans)
            {
                byId[span.Context.SpanId] = names[span.NameId];
            }

            foreach (var span in spans)
            {
                var parent = span.HasParent ? byId[span.ParentSpanId] : "root";
                var trace = span.Context.TraceIdHex;
                if (!traces.TryGetValue(trace, out var group))
                {
                    group = traces.Count;
                    traces[trace] = group;
                }

                Assert.AreEqual(0, NativeTelemetry.ReadBaggage(span.BaggageId, out var baggage));
                builder.Append(names[span.NameId]).Append('<').Append(parent).Append(" t").Append(group)
                    .Append(" s").Append(span.Status)
                    .Append(" b[").Append(baggage).Append("]\n");
            }

            return builder.ToString();
        }

        private static uint[] RegisterInstruments()
        {
            var ids = new uint[Instruments.Length];
            for (var index = 0; index < Instruments.Length; index++)
            {
                var spec = Instruments[index];
                Assert.AreEqual(0, NativeTelemetry.RegisterInstrument(spec.Name, spec.Unit, spec.Kind, out ids[index]));
            }

            return ids;
        }

        private static MetricAttribute[] RandomAttributes(Random random, int maxCount)
        {
            var count = random.Next(0, maxCount + 1);
            var attributes = new MetricAttribute[count];
            for (var index = 0; index < count; index++)
            {
                var key = AttributeKeys[random.Next(AttributeKeys.Length)];
                switch (random.Next(5))
                {
                    case 0:
                        attributes[index] = new MetricAttribute(key, AttributeStrings[random.Next(AttributeStrings.Length)]);
                        break;
                    case 1:
                        attributes[index] = new MetricAttribute(key, (long)random.Next(0, 3));
                        break;
                    case 2:
                        attributes[index] = new MetricAttribute(key, random.Next(2) == 0);
                        break;
                    case 3:
                        attributes[index] = new MetricAttribute(key, random.Next(4) == 0 ? double.NaN : random.Next(0, 3) * 0.5d);
                        break;
                    default:
                        attributes[index] = new MetricAttribute(key, random.Next(8) == 0 ? new string('z', 5000) : "x");
                        break;
                }
            }

            return attributes;
        }

        private static double RandomValue(Random random, int instrument)
        {
            var pool = instrument == 0 ? CounterValues : OtherValues;
            return pool[random.Next(pool.Length)];
        }

        private static void ApplyManaged(MetricBuffer buffer, int instrument, double value, MetricAttribute[] attributes)
        {
            var spec = Instruments[instrument];
            switch (spec.Kind)
            {
                case NativeMetricKind.Counter:
                    buffer.AddCounter(spec.Name, value, spec.Unit, attributes);
                    break;
                case NativeMetricKind.UpDownCounter:
                    buffer.AddUpDownCounter(spec.Name, value, spec.Unit, attributes);
                    break;
                case NativeMetricKind.Gauge:
                    buffer.RecordGauge(spec.Name, value, spec.Unit, attributes);
                    break;
                default:
                    buffer.RecordHistogram(spec.Name, value, spec.Unit, attributes);
                    break;
            }
        }

        private static NativeAttr[] ToNative(MetricAttribute[] attributes)
        {
            var result = new NativeAttr[attributes.Length];
            for (var index = 0; index < attributes.Length; index++)
            {
                result[index] = NativeMetricAdapter.ToNative(in attributes[index]);
            }

            return result;
        }

        /// <summary>Normalises an attribute set with the managed buffer's own rules.</summary>
        private static string CanonicalAttributes(MetricAttribute[] attributes, int maxAttributes = 4)
        {
            var oracle = new MetricBuffer(0, 8, maxAttributes);
            oracle.AddCounter("o", 1d, string.Empty, attributes);
            var batch = oracle.Collect(1);
            var snapshot = batch.Metrics[0];
            var builder = new StringBuilder();
            for (var index = 0; index < snapshot.AttributeCount; index++)
            {
                var tag = snapshot.Attributes[index];
                builder.Append(tag.Key).Append('=');
                switch (tag.Kind)
                {
                    case EventTagKind.String:
                        builder.Append('s').Append(tag.Text);
                        break;
                    case EventTagKind.Bool:
                        builder.Append('b').Append(tag.Bits);
                        break;
                    case EventTagKind.Double:
                        builder.Append('d').Append(tag.Bits);
                        break;
                    default:
                        builder.Append('i').Append(tag.Bits);
                        break;
                }

                builder.Append(';');
            }

            return builder.ToString();
        }

        private static void AssertSameResults(MetricBatch batch, Dictionary<uint, string> keyBySeries, bool compareLimits)
        {
            var expected = new Dictionary<string, MetricSnapshot>();
            foreach (var snapshot in batch.Metrics)
            {
                var attributes = new MetricAttribute[snapshot.AttributeCount];
                for (var index = 0; index < attributes.Length; index++)
                {
                    attributes[index] = new MetricAttribute(snapshot.Attributes[index]);
                }

                expected[snapshot.Name + "|" + CanonicalAttributes(attributes, Math.Max(1, attributes.Length))] = snapshot;
            }

            Assert.AreEqual(0, NativeTelemetry.Collect(out var info));
            var actual = new Dictionary<string, NativeMetricPoint>();
            for (var index = 0; index < info.Points; index++)
            {
                Assert.AreEqual(0, NativeTelemetry.ReadPoint(index, out var point));
                Assert.IsTrue(keyBySeries.TryGetValue(point.Series, out var key), "Unknown series " + point.Series);
                actual[key] = point;
            }

            CollectionAssert.AreEquivalent(expected.Keys, actual.Keys);
            var buckets = new ulong[16];
            foreach (var pair in expected)
            {
                var snapshot = pair.Value;
                var point = actual[pair.Key];
                Assert.AreEqual(snapshot.Sum, point.Sum, pair.Key);
                if (snapshot.Kind != MetricKind.Histogram)
                {
                    continue;
                }

                Assert.AreEqual(snapshot.Count, (long)point.Count, pair.Key);
                Assert.AreEqual(snapshot.Min, point.Min, pair.Key);
                Assert.AreEqual(snapshot.Max, point.Max, pair.Key);
                Assert.AreEqual(16, NativeTelemetry.ReadBuckets(point.BucketIndex, buckets));
                for (var bucket = 0; bucket < buckets.Length; bucket++)
                {
                    Assert.AreEqual(snapshot.BucketCounts[bucket], (long)buckets[bucket], pair.Key + " bucket " + bucket);
                }
            }

            if (compareLimits)
            {
                Assert.AreEqual(batch.InstrumentLimitReached, info.SeriesLimitReached);
                Assert.AreEqual(batch.AttributeLimitReached, info.AttributeLimitReached);
            }
        }

        private readonly struct InstrumentSpec
        {
            public InstrumentSpec(string name, string unit, NativeMetricKind kind)
            {
                Name = name;
                Unit = unit;
                Kind = kind;
            }

            public string Name { get; }

            public string Unit { get; }

            public NativeMetricKind Kind { get; }
        }
    }
}
