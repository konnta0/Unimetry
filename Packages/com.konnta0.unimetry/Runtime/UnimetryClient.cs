using System;
using System.Threading;
using System.Threading.Tasks;
#if UNIMETRY_UNITASK
using Cysharp.Threading.Tasks;
#endif
using Unimetry.Internal;

namespace Unimetry
{
    /// <summary>
    /// Public entry point for initializing Unimetry and reporting errors manually.
    /// </summary>
    public static class UnimetryClient
    {
        private static readonly object Gate = new();
        private static UnimetryRuntime runtime;
        private static bool sessionActive;
        private static bool shuttingDown;
        private static bool telemetryActive;
        private static string disableReason = string.Empty;
#if !UNIMETRY_UNITASK
        private static SynchronizationContext mainThreadContext;
        private static TaskScheduler mainThreadScheduler;
#endif

        /// <summary>
        /// Gets whether <see cref="Initialize"/> completed for this process session
        /// (including no-op sessions when disabled or Native Core failed to start).
        /// </summary>
        public static bool IsInitialized
        {
            get
            {
                lock (Gate)
                {
                    return sessionActive;
                }
            }
        }

        /// <summary>
        /// True when Native Core is running and record/export paths are active.
        /// False for an explicit disable or Native init/export failure (no-op session).
        /// </summary>
        public static bool IsTelemetryActive
        {
            get
            {
                lock (Gate)
                {
                    return telemetryActive;
                }
            }
        }

        /// <summary>
        /// Why telemetry is inactive after <see cref="Initialize"/>. Empty when
        /// <see cref="IsTelemetryActive"/> is true or when the caller set
        /// <see cref="UnimetryOptions.Enabled"/> to false without an error.
        /// </summary>
        public static string DisableReason
        {
            get
            {
                lock (Gate)
                {
                    return disableReason ?? string.Empty;
                }
            }
        }

        /// <summary>
        /// Obsolete alias for <see cref="DisableReason"/>.
        /// </summary>
        [Obsolete("Use DisableReason.")]
        public static string BackendFallbackReason => DisableReason;

        /// <summary>
        /// Initializes Unimetry with the supplied options and starts automatic error capture.
        /// Uses Native Core when <see cref="UnimetryOptions.Enabled"/> is true. Init or export
        /// failure activates a no-op session without throwing so the game continues; durable
        /// queue files are left in place.
        /// </summary>
        /// <param name="options">Runtime configuration.</param>
        public static void Initialize(UnimetryOptions options)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            options.Validate();

            if (!options.Enabled)
            {
                ActivateNoOp(string.Empty);
                return;
            }

            if (!Internal.NativeCoreHost.TryInitialize(out var nativeReason))
            {
                ActivateNoOp(nativeReason);
                UnityEngine.Debug.LogWarning(
                    "[Unimetry] Native Core unavailable (" + nativeReason +
                    "); telemetry is no-op so the game can continue.");
                return;
            }

            if (!Internal.NativeCoreHost.TrySetResourceAttributes(
                    Internal.ResourceSnapshot.FromOptions(options),
                    out var resourceReason))
            {
                UnityEngine.Debug.LogWarning(
                    "[Unimetry] Native resource attributes not applied (" + resourceReason +
                    "); OTLP may omit deployment.environment and related fields.");
            }

            if (!Internal.NativeExportTransport.TryStart(options, out var exportReason))
            {
                Internal.NativeCoreHost.Shutdown();
                var reason = "native_export_start_failed: " + exportReason;
                ActivateNoOp(reason);
                UnityEngine.Debug.LogWarning(
                    "[Unimetry] Native export failed to start (" + exportReason +
                    "); telemetry is no-op so the game can continue.");
                return;
            }

            UnimetryRuntime created;
            lock (Gate)
            {
                if (sessionActive)
                {
                    throw new InvalidOperationException("Unimetry is already initialized.");
                }

                created = new UnimetryRuntime(options);
                created.Start();
#if !UNIMETRY_UNITASK
                CaptureMainThreadContext();
#endif
                telemetryActive = true;
                disableReason = string.Empty;
                sessionActive = true;
                Volatile.Write(ref runtime, created);
            }

            created.IngestPreviousCrashes();
            // UMQ1 drain runs on Flush (awaited UnityWebRequest). Never GetResult on init.
        }

        /// <summary>
        /// Records a breadcrumb for the next native-crash artifact.
        /// Does nothing when Unimetry is not initialized, telemetry is inactive, or <see cref="UnimetryOptions.CaptureNativeCrashes"/> is false.
        /// </summary>
        /// <param name="message">Short description. Newlines are replaced with spaces and the text is truncated.</param>
        public static void AddBreadcrumb(string message)
        {
            Volatile.Read(ref runtime)?.AddBreadcrumb(message);
        }

        /// <summary>
        /// Reports an exception or message explicitly.
        /// No-ops when telemetry is inactive.
        /// </summary>
        /// <param name="exception">Exception to report.</param>
        /// <param name="message">Optional override message.</param>
        public static void Report(Exception exception, string message = null)
        {
            var activeRuntime = TryGetRuntime();
            if (activeRuntime == null)
            {
                EnsureSessionAllowsSoftApis();
                return;
            }

            activeRuntime.ReportManual(exception, message);
        }

        /// <summary>
        /// Flushes queued telemetry to the configured OTLP endpoint.
        /// Completes immediately when telemetry is inactive.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A task that completes when the flush attempt finishes.</returns>
        public static Task FlushAsync(CancellationToken cancellationToken = default)
        {
            var current = TryGetRuntime();
            if (current == null)
            {
                EnsureSessionAllowsSoftApis();
#if UNIMETRY_UNITASK
                return Task.CompletedTask;
#else
                return Task.CompletedTask;
#endif
            }

#if UNIMETRY_UNITASK
            return FlushOnMainThreadAsync(current, cancellationToken).AsTask();
#else
            return RunOnMainThread(() => current.FlushAsync(cancellationToken));
#endif
        }

#if UNIMETRY_UNITASK
        /// <summary>
        /// Flushes queued telemetry using UniTask without allocating a compatibility <see cref="Task"/>.
        /// This API is available when UniTask 2.x is installed in the Unity project.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>A UniTask that completes when the flush attempt finishes.</returns>
        public static UniTask FlushUniTaskAsync(CancellationToken cancellationToken = default)
        {
            var current = TryGetRuntime();
            if (current == null)
            {
                EnsureSessionAllowsSoftApis();
                return UniTask.CompletedTask;
            }

            return FlushOnMainThreadAsync(current, cancellationToken);
        }

        private static async UniTask FlushOnMainThreadAsync(
            UnimetryRuntime current,
            CancellationToken cancellationToken)
        {
            // OtlpExporter creates UnityWebRequest objects, which only work on the main thread.
            await UniTask.SwitchToMainThread(cancellationToken);
            await current.FlushAsync(cancellationToken);
        }
#endif

        /// <summary>
        /// Sets or replaces a resource attribute for telemetry recorded after this call.
        /// Passing <see langword="null"/> removes the attribute. Already queued records retain
        /// the resource snapshot captured when they were recorded.
        /// No-ops when telemetry is inactive.
        /// </summary>
        public static void SetResourceAttribute(string key, string value)
        {
            var activeRuntime = TryGetRuntime();
            if (activeRuntime == null)
            {
                EnsureSessionAllowsSoftApis();
                return;
            }

            activeRuntime.SetResourceAttribute(key, value);
        }

        /// <summary>
        /// Flushes queued telemetry, then stops capture hooks and releases runtime resources.
        /// </summary>
        public static Task ShutdownAsync(CancellationToken cancellationToken = default)
        {
#if UNIMETRY_UNITASK
            return ShutdownCoreAsync(cancellationToken).AsTask();
#else
            return RunOnMainThread(() => ShutdownCoreAsync(cancellationToken));
#endif
        }

#if UNIMETRY_UNITASK
        /// <summary>
        /// Flushes queued telemetry and shuts down using UniTask without allocating a compatibility <see cref="Task"/>.
        /// This API is available when UniTask 2.x is installed in the Unity project.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        public static UniTask ShutdownUniTaskAsync(CancellationToken cancellationToken = default)
        {
            return ShutdownCoreAsync(cancellationToken);
        }

        private static async UniTask ShutdownCoreAsync(CancellationToken cancellationToken)
#else
        private static async Task ShutdownCoreAsync(CancellationToken cancellationToken)
#endif
        {
#if UNIMETRY_UNITASK
            // The final flush creates UnityWebRequest objects and Dispose destroys the dispatcher,
            // so both operations need the main thread.
            await UniTask.SwitchToMainThread(cancellationToken);
#endif
            UnimetryRuntime current;
            lock (Gate)
            {
                if (shuttingDown)
                {
                    throw new InvalidOperationException("Unimetry shutdown is already in progress.");
                }

                current = runtime;
                if (sessionActive)
                {
                    shuttingDown = true;
                }
            }

            if (current == null)
            {
                ClearSession();
                return;
            }

            try
            {
                await current.FlushAsync(cancellationToken);
            }
            finally
            {
                // Dispose and native stop/join must not run while holding Gate: the export
                // worker may call back into managed code that needs Client APIs.
                try
                {
                    lock (Gate)
                    {
                        if (ReferenceEquals(runtime, current))
                        {
                            Volatile.Write(ref runtime, null);
                        }
                    }

                    current.Dispose();
                    Internal.NativeCoreHost.Shutdown();
                }
                finally
                {
                    lock (Gate)
                    {
                        sessionActive = false;
                        telemetryActive = false;
                        disableReason = string.Empty;
                        shuttingDown = false;
                    }
                }
            }
        }

        /// <summary>
        /// Stops capture hooks and releases runtime resources.
        /// Queued errors, spans, and events remain on disk for the next initialization.
        /// Use <see cref="ShutdownAsync"/> when the caller can await a final network flush.
        /// </summary>
        public static void Shutdown()
        {
            UnimetryRuntime current;
            lock (Gate)
            {
                if (shuttingDown)
                {
                    throw new InvalidOperationException("Unimetry shutdown is already in progress.");
                }

                current = runtime;
                Volatile.Write(ref runtime, null);
                sessionActive = false;
                telemetryActive = false;
                disableReason = string.Empty;
            }

            if (current != null)
            {
                current.Dispose();
            }
            else
            {
                Internal.EventPipeline.Configure(null, false);
                Internal.MetricPipeline.Configure(false);
            }

            // Native export stop joins the worker thread; never hold Gate across it.
            Internal.NativeCoreHost.Shutdown();
        }

        private static void ActivateNoOp(string reason)
        {
            lock (Gate)
            {
                if (sessionActive)
                {
                    throw new InvalidOperationException("Unimetry is already initialized.");
                }

                // Ensure record APIs stay disabled; do not start pipelines or native export.
                Internal.EventPipeline.Configure(null, false);
                Internal.MetricPipeline.Configure(false);
                Internal.TraceContext.Clear();
                Volatile.Write(ref runtime, null);
                telemetryActive = false;
                disableReason = reason ?? string.Empty;
                sessionActive = true;
            }
        }

        private static void ClearSession()
        {
            lock (Gate)
            {
                Internal.EventPipeline.Configure(null, false);
                Internal.MetricPipeline.Configure(false);
                Internal.NativeCoreHost.Shutdown();
                Volatile.Write(ref runtime, null);
                sessionActive = false;
                telemetryActive = false;
                disableReason = string.Empty;
                shuttingDown = false;
            }
        }

        private static UnimetryRuntime TryGetRuntime()
        {
            return Volatile.Read(ref runtime);
        }

        private static void EnsureSessionAllowsSoftApis()
        {
            lock (Gate)
            {
                if (!sessionActive)
                {
                    throw new InvalidOperationException("Unimetry has not been initialized.");
                }

                if (telemetryActive)
                {
                    throw new InvalidOperationException("Unimetry has not been initialized.");
                }
            }
        }

#if !UNIMETRY_UNITASK
        private static void CaptureMainThreadContext()
        {
            // Initialize runs on the main thread because it creates the dispatcher MonoBehaviour.
            mainThreadContext = SynchronizationContext.Current;
            mainThreadScheduler = mainThreadContext == null
                ? null
                : TaskScheduler.FromCurrentSynchronizationContext();
        }

        private static Task RunOnMainThread(Func<Task> operation)
        {
            // OtlpExporter creates UnityWebRequest objects, which only work on the main thread.
            var scheduler = mainThreadScheduler;
            if (scheduler == null || SynchronizationContext.Current == mainThreadContext)
            {
                return operation();
            }

            return Task.Factory.StartNew(
                    operation,
                    CancellationToken.None,
                    TaskCreationOptions.None,
                    scheduler)
                .Unwrap();
        }
#endif
    }
}
