using NUnit.Framework;
using Unimetry.Internal;

namespace Unimetry.Tests
{
    public sealed class RoadmapTests
    {
        [TearDown]
        public void TearDown()
        {
            TraceContext.Clear();
        }

        [Test]
        public void ExtractTraceParent_StartsChildSpanWithBaggage()
        {
            if (!NativeCoreHost.TryInitialize(out _))
            {
                Assert.Ignore("Native core is unavailable.");
            }

            try
            {
                TraceContext.Configure();
                var header = "00-0123456789abcdef0123456789abcdef-0123456789abcdef-01";

                Assert.IsTrue(UnimetryTrace.ExtractTraceParent(header));
                Assert.IsFalse(UnimetryTrace.ExtractTraceParent("00-00000000000000000000000000000000-0123456789abcdef-01"));
                UnimetryTrace.SetBaggage("user.id", "player=1");

                using (var span = UnimetryTrace.Start("match.load"))
                {
                    Assert.AreEqual("0123456789abcdef0123456789abcdef", span.TraceId);
                    Assert.AreEqual("0123456789abcdef", span.ParentSpanId);
                    Assert.AreNotEqual(0UL, span.NativeHandle);
                }

                StringAssert.Contains("user.id=player1", TraceContext.FormatBaggage());
            }
            finally
            {
                TraceContext.Clear();
                NativeCoreHost.Shutdown();
            }
        }

        [Test]
        public void FormatTraceParent_UsesCurrentSpanIds()
        {
            using (var span = UnimetryTrace.Start("aspire.request"))
            {
                var header = UnimetryTrace.FormatTraceParent(span);

                StringAssert.StartsWith("00-", header);
                StringAssert.Contains(span.TraceId, header);
                StringAssert.Contains(span.SpanId, header);
                StringAssert.EndsWith("-01", header);
                Assert.IsTrue(UnimetryTrace.ExtractTraceParent(header));
            }
        }

        [Test]
        public void ApplyToError_UsesCurrentSpanAsParent()
        {
            using (var span = UnimetryTrace.Start("gameplay"))
            {
                var traceId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
                var parent = string.Empty;
                TraceContext.ApplyToError(ref traceId, ref parent);
                Assert.AreEqual(span.TraceId, traceId);
                Assert.AreEqual(span.SpanId, parent);
            }
        }

        [Test]
        public void PreConfigureParent_IsNotLinkedAfterConfigure()
        {
            if (!NativeCoreHost.TryInitialize(out _))
            {
                Assert.Ignore("Native core is unavailable.");
            }

            try
            {
                using (var parent = UnimetryTrace.Start("before.init"))
                {
                    Assert.AreEqual(0UL, parent.NativeHandle);
                    TraceContext.Configure();
                    using (var child = UnimetryTrace.Start("after.init"))
                    {
                        Assert.AreNotEqual(0UL, child.NativeHandle);
                        Assert.AreEqual(string.Empty, child.ParentSpanId);
                        Assert.AreNotEqual(parent.TraceId, child.TraceId);
                    }
                }
            }
            finally
            {
                TraceContext.Clear();
                NativeCoreHost.Shutdown();
            }
        }

        [Test]
        public void StartExplicit_LinksParentWithoutAmbient()
        {
            if (!NativeCoreHost.TryInitialize(out _))
            {
                Assert.Ignore("Native core is unavailable.");
            }

            try
            {
                TraceContext.Configure();
                using (var ambient = UnimetryTrace.Start("ambient.root"))
                using (var parent = UnimetryTrace.StartExplicit("explicit.parent"))
                using (var child = UnimetryTrace.StartExplicit("explicit.child", parent))
                {
                    Assert.AreNotEqual(0UL, parent.NativeHandle);
                    Assert.AreNotEqual(0UL, child.NativeHandle);
                    Assert.AreEqual(parent.TraceId, child.TraceId);
                    Assert.AreEqual(parent.SpanId, child.ParentSpanId);

                    var traceId = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
                    var parentId = string.Empty;
                    TraceContext.ApplyToError(ref traceId, ref parentId);
                    Assert.AreEqual(ambient.TraceId, traceId);
                    Assert.AreEqual(ambient.SpanId, parentId);

                    using (var ambientChild = UnimetryTrace.Start("ambient.child"))
                    {
                        Assert.AreEqual(ambient.TraceId, ambientChild.TraceId);
                        Assert.AreEqual(ambient.SpanId, ambientChild.ParentSpanId);
                    }
                }
            }
            finally
            {
                TraceContext.Clear();
                NativeCoreHost.Shutdown();
            }
        }
    }
}
