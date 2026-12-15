using NUnit.Framework;
using Unimetry.Internal;
using Unimetry.NativeCore;

namespace Unimetry.Tests
{
    public sealed class NativeCorePoCTests
    {
        [TearDown]
        public void TearDown()
        {
            if (!NativeCoreProbe.LibraryExists)
            {
                return;
            }

            NativeCoreProbe.Shutdown();
            TraceContext.Clear();
        }

        [Test]
        [Timeout(180000)]
        public void NativeCore_RecordsCounterAndSpanWithoutManagedAllocation()
        {
            if (!NativeCoreProbe.LibraryExists)
            {
                Assert.Ignore("Native core dylib is absent. Run Native~/core/build.sh.");
            }

            Assert.AreEqual(NativeCoreProbe.AbiVersion, NativeCoreProbe.Version());
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.Shutdown());
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.Init());
            var generation = NativeCoreProbe.Generation();
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.Init());
            Assert.AreEqual(generation, NativeCoreProbe.Generation());
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.Shutdown());
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.Init());
            Assert.AreEqual(generation + 1, NativeCoreProbe.Generation());

            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeCoreProbe.RegisterCounter(string.Empty, out _));
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.RegisterCounter("game.match.started", out var counterId));
            uint sameId;
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.RegisterCounter("game.match.started", out sameId));
            Assert.AreEqual(counterId, sameId);
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.RegisterCounter("ゲーム", out _));
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.AddCounter(counterId, 1.5d));
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.AddCounter(counterId, 2.5d));
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.ReadCounter(counterId, out var sum));
            Assert.AreEqual(4d, sum);
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeCoreProbe.AddCounter(counterId, double.NaN));

            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.RegisterSpan("match.load", out var spanId));
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.BeginSpan(spanId, out var handle));
            Assert.AreNotEqual(0UL, handle);
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.EndSpan(handle));
            Assert.AreEqual(NativeCoreProbe.ErrArgument, NativeCoreProbe.EndSpan(handle));

            var report = NativeCoreBench.Measure(counterId, spanId);
            TestContext.WriteLine(report);
            Assert.That(report, Does.Contain("runtime=Mono"));
            Assert.That(report, Does.Contain("native_counter ns="));
            Assert.That(report, Does.Contain("gc_alloc_bytes="));
            Assert.That(report, Does.Contain("gc_pause_ns="));
            Assert.That(report, Does.Contain("rust_alloc_count="));
            Assert.That(report, Does.Contain("rust_alloc_bytes="));
            Assert.That(report, Does.Contain("rss_before="));
            Assert.That(report, Does.Contain("trend name=native_counter_span"));
        }

        [Test]
        [Timeout(600000)]
        public void NativeCore_ScenarioBenchmark()
        {
            if (!NativeCoreProbe.LibraryExists)
            {
                Assert.Ignore("Native core dylib is absent. Run Native~/core/build.sh.");
            }

            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.Shutdown());
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.Init());
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.RegisterCounter("scenario.counter", out var counterId));
            Assert.AreEqual(NativeCoreProbe.Ok, NativeCoreProbe.RegisterSpan("scenario.span", out var spanId));

            var report = NativeCoreScenarios.Measure(counterId, spanId);
            TestContext.WriteLine(report);
            Assert.That(report, Does.Contain("phase=span_attr0_csharp"));
            Assert.That(report, Does.Contain("phase=span_baggage5_csharp"));
            Assert.That(report, Does.Contain("phase=span_nested4_csharp"));
            Assert.That(report, Does.Contain("phase=span_pair_async_yield_csharp"));
            Assert.That(report, Does.Contain("async_context_mismatches=0"));
            Assert.That(report, Does.Contain("phase=threads4_counter_native"));
            Assert.That(report, Does.Contain("phase=export_traces32_csharp"));
            Assert.That(report, Does.Contain("frame_series=frames_csharp_span"));
            Assert.That(report, Does.Contain("frame_series=frames_native_span"));
        }

        [Test]
        [Timeout(600000)]
        public void NativeCore_ManagedFastPathBenchmark()
        {
            if (!NativeCoreProbe.LibraryExists)
            {
                Assert.Ignore("Native core dylib is absent. Run Native~/core/build.sh.");
            }

            var report = NativeCoreManagedScenarios.Measure();
            TestContext.WriteLine(report);
            Assert.That(report, Does.Contain("phase=managed_span_no_recorder"));
            Assert.That(report, Does.Contain("latency name=managed_span_no_recorder_latency"));
        }

        [Test]
        [Timeout(1800000)]
        public void NativeCore_Phase2Benchmark()
        {
            if (!NativeCoreProbe.LibraryExists)
            {
                Assert.Ignore("Native core dylib is absent. Run Native~/core/build.sh.");
            }

            var report = NativeCorePhase2Scenarios.Measure();
            TestContext.WriteLine(report);
            Assert.That(report, Does.Contain("phase=p2_counter_prereg_native"));
            Assert.That(report, Does.Contain("phase=p2_span_unsampled_native"));
            Assert.That(report, Does.Contain("phase=p2_threads8_counter_same_native"));
            Assert.That(report, Does.Contain("phase=p2_log_utf16_ascii128_native"));
            Assert.That(report, Does.Contain("frame_series=frames_native2_explicit"));
            Assert.That(report, Does.Contain("async_context_mismatches_native=0"));
            Assert.That(report, Does.Contain("latency name=p2_lat_span_t4 "));
            Assert.That(report, Does.Contain("verify_failures=0"), "A phase lost or repeated records.");
        }

        [Test]
        [Timeout(1800000)]
        public void NativeCore_Phase5ExporterOn()
        {
            if (!NativeCoreProbe.LibraryExists)
            {
                Assert.Ignore("Native core dylib is absent. Run Native~/core/build.sh.");
            }

            var report = NativeCorePhase5Scenarios.Measure();
            TestContext.WriteLine(report);
            Assert.That(report, Does.Contain("latency name=p5_lat_span_export_on"));
            Assert.That(report, Does.Contain("callback_ok="));
            Assert.That(report, Does.Contain("disk_enqueued="));
            Assert.That(report, Does.Contain("frame_series=p5_frames_native_span_export_off"));
            Assert.That(report, Does.Contain("frame_series=p5_frames_native_span_export_on"));
            Assert.That(report, Does.Contain("alloc_control name=positive_256kib"));
            Assert.That(report, Does.Contain("alloc_record name=record_path_export_on"));
            Assert.That(report, Does.Contain("queue_overflow attempts="));
            Assert.That(report, Does.Contain("verify_failures=0"), "Phase 5 export checks failed.");
        }
    }
}
