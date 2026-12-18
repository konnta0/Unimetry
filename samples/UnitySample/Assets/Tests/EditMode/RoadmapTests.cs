using System.Threading.Tasks;
using NUnit.Framework;
using Unimetry.Internal;

namespace Unimetry.Tests
{
    public sealed class RoadmapTests
    {
        private const string RemoteTraceId = "0123456789abcdef0123456789abcdef";
        private const string RemoteSpanId = "0123456789abcdef";
        private const string RemoteHeader = "00-" + RemoteTraceId + "-" + RemoteSpanId + "-01";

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

#pragma warning disable 0618 // Verify the legacy public API.
                Assert.IsTrue(UnimetryTrace.ExtractTraceParent(header));
                Assert.IsFalse(UnimetryTrace.ExtractTraceParent("00-00000000000000000000000000000000-0123456789abcdef-01"));
#pragma warning restore 0618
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
#pragma warning disable 0618 // Verify the legacy public API.
                Assert.IsTrue(UnimetryTrace.ExtractTraceParent(header));
#pragma warning restore 0618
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
        public void ExtractTraceParentScope_RestoresRootAfterDisposal()
        {
            using (UnimetryTrace.ExtractTraceParentScope(RemoteHeader))
            using (var child = UnimetryTrace.Start("remote.child"))
            {
                Assert.AreEqual(RemoteTraceId, child.TraceId);
                Assert.AreEqual(RemoteSpanId, child.ParentSpanId);
            }

            using (var root = UnimetryTrace.Start("new.root"))
            {
                Assert.AreEqual(string.Empty, root.ParentSpanId);
                Assert.AreNotEqual(RemoteTraceId, root.TraceId);
            }
        }

        [Test]
        public void ExtractTraceParentScope_RestoresNestedAndExistingParents()
        {
            const string innerHeader = "00-11111111111111111111111111111111-2222222222222222-01";
            using (var ambient = UnimetryTrace.Start("ambient"))
            {
                using (UnimetryTrace.ExtractTraceParentScope(RemoteHeader))
                {
                    using (UnimetryTrace.ExtractTraceParentScope(innerHeader))
                    using (var child = UnimetryTrace.Start("inner"))
                    {
                        Assert.AreEqual("2222222222222222", child.ParentSpanId);
                    }

                    using (UnimetryTrace.ExtractTraceParentScope("invalid"))
                    using (var child = UnimetryTrace.Start("outer"))
                    {
                        Assert.AreEqual(RemoteSpanId, child.ParentSpanId);
                    }
                }

                using (var child = UnimetryTrace.Start("restored"))
                {
                    Assert.AreEqual(ambient.SpanId, child.ParentSpanId);
                }
            }
        }

        [Test]
        public void ExtractTraceParentScope_FlowsAcrossAwaitAndRestoresTheCallingContext()
        {
            // The scope is created on the test thread and disposed on a pool thread after ConfigureAwait(false).
            RecordOnWorker().GetAwaiter().GetResult();
            using (var root = UnimetryTrace.Start("caller.root"))
            {
                Assert.AreEqual(string.Empty, root.ParentSpanId);
            }

            async Task RecordOnWorker()
            {
                using (UnimetryTrace.ExtractTraceParentScope(RemoteHeader))
                {
                    await Task.Run(() =>
                    {
                        using (var child = UnimetryTrace.Start("worker.child"))
                        using (var grandchild = UnimetryTrace.Start("worker.grandchild"))
                        {
                            Assert.AreEqual(RemoteSpanId, child.ParentSpanId);
                            Assert.AreEqual(child.SpanId, grandchild.ParentSpanId);
                        }
                    }).ConfigureAwait(false);
                }

                using (var root = UnimetryTrace.Start("worker.root"))
                {
                    Assert.AreEqual(string.Empty, root.ParentSpanId);
                }
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("invalid")]
        [TestCase("00-0123456789abcdef0123456789abcdef-0000000000000000-01")]
        public void StartExplicit_WithInvalidHeaderStartsRootWithoutChangingAmbient(string header)
        {
            using (var ambient = UnimetryTrace.Start("ambient"))
            using (var root = UnimetryTrace.StartExplicit("explicit", header))
            using (var child = UnimetryTrace.Start("ambient.child"))
            {
                Assert.AreEqual(string.Empty, root.ParentSpanId);
                Assert.AreNotEqual(ambient.TraceId, root.TraceId);
                Assert.AreEqual(ambient.SpanId, child.ParentSpanId);
            }
        }

        [Test]
        public void StartExplicit_WithTraceParentRecordsRemoteChildWithoutChangingAmbient()
        {
            if (!NativeCoreHost.TryInitialize(out _))
            {
                Assert.Ignore("Native core is unavailable.");
            }

            try
            {
                TraceContext.Configure();
                using (var child = UnimetryTrace.StartExplicit("remote.child", RemoteHeader))
                {
                    Assert.AreNotEqual(0UL, child.NativeHandle);
                    Assert.AreEqual(RemoteTraceId, child.TraceId);
                    Assert.AreEqual(RemoteSpanId, child.ParentSpanId);
                }

                using (var root = UnimetryTrace.Start("new.root"))
                {
                    Assert.AreEqual(string.Empty, root.ParentSpanId);
                    Assert.AreNotEqual(RemoteTraceId, root.TraceId);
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
