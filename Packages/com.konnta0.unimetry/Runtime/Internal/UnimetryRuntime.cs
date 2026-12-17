using System;
using System.IO;
using System.Threading;
#if UNIMETRY_UNITASK
using AsyncTask = Cysharp.Threading.Tasks.UniTask;
#else
using System.Threading.Tasks;
using AsyncTask = System.Threading.Tasks.Task;
#endif
using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// Native Core runtime: record paths use Rust; PersistentQueue remains for crash ingest
    /// and UMQ1 migration drain only.
    /// </summary>
    internal sealed class UnimetryRuntime : IDisposable
    {
        private readonly UnimetryOptions options;
        private readonly ErrorCapture errorCapture;
        private readonly PersistentQueue queue;
        private readonly BackgroundFlusher flusher;
        private readonly OtlpExporter exporter;
        private readonly CrashArtifactStore crashStore;
        private readonly BreadcrumbLog breadcrumbs;
        private readonly ResourceState resourceState;
        private int crashIngested;
        private bool started;

        public UnimetryRuntime(UnimetryOptions options)
        {
            this.options = options;
            resourceState = new ResourceState(options);
            queue = new PersistentQueue(options.MaxQueueSize);
            exporter = new OtlpExporter(options);
            var root = Path.Combine(Application.persistentDataPath, "unimetry");
            crashStore = new CrashArtifactStore(Path.Combine(root, "crashes"));
            breadcrumbs = new BreadcrumbLog(
                options.BreadcrumbCapacity,
                options.BreadcrumbWindow,
                Path.Combine(root, "breadcrumbs.txt"));
            // Null event/metric buffers: live signals go through NativeExportTransport.
            flusher = new BackgroundFlusher(
                queue,
                exporter,
                options,
                null,
                null,
                resourceState,
                IngestPreviousCrashes);
            errorCapture = new ErrorCapture(options, EnqueueCapturedError);
        }

        public void Start()
        {
            if (started)
            {
                return;
            }

            started = true;
            EventPipeline.Configure(options.LogWriter, options.CaptureEvents);
            MetricPipeline.Configure(options.CaptureMetrics);
            if (options.ExportErrorSpans)
            {
                TraceContext.Configure(resourceState.Capture);
            }
            else
            {
                TraceContext.SetSpanRecorder(null, resourceState.Capture);
            }

            if (options.CaptureNativeCrashes)
            {
                crashStore.EnsureDirectory();
                var session = CrashSession.FromUnity();
                WindowsCrashHandler.Install(
                    crashStore,
                    breadcrumbs,
                    session,
                    options.CaptureMinidumps,
                    options.MaxMinidumpBytes);
                PosixCrashHandler.Install(crashStore, breadcrumbs, session);
            }

            errorCapture.Start();
            flusher.Start();
        }

        public void AddBreadcrumb(string message)
        {
            if (!options.CaptureNativeCrashes)
            {
                return;
            }

            breadcrumbs.Add(message);
        }

        public void ReportManual(Exception exception, string message)
        {
            errorCapture.CaptureManual(exception, message);
        }

        public void IngestPreviousCrashes()
        {
            if (Interlocked.Exchange(ref crashIngested, 1) != 0)
            {
                return;
            }

            try
            {
                if (!options.CaptureNativeCrashes)
                {
                    crashStore.DeleteAll();
                    breadcrumbs.DeleteSnapshot();
                    return;
                }

                CrashIngest.EnqueuePending(crashStore, queue, options, resourceState.Capture());
                WindowsCrashHandler.EnsureInstalled();
            }
            catch (Exception exception)
            {
                Interlocked.Exchange(ref crashIngested, 0);
                Debug.LogWarning("Unimetry failed to read native crash artifacts: " + exception.Message);
            }
        }

        public async AsyncTask FlushAsync(CancellationToken cancellationToken)
        {
            await Umq1Migrator.TryMigrateAsync(options, cancellationToken, queue);
            await flusher.FlushAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            const ulong timeoutMs = 30_000UL;
#if UNIMETRY_UNITASK
            await Cysharp.Threading.Tasks.UniTask.SwitchToThreadPool();
            cancellationToken.ThrowIfCancellationRequested();
            FlushNativeExport(timeoutMs);
            await Cysharp.Threading.Tasks.UniTask.SwitchToMainThread(cancellationToken);
#else
            await System.Threading.Tasks.Task.Run(
                () => FlushNativeExport(timeoutMs),
                cancellationToken);
#endif
            cancellationToken.ThrowIfCancellationRequested();
        }

        private static void FlushNativeExport(ulong timeoutMs)
        {
            if (!NativeExportTransport.TryFlush(timeoutMs, out var reason) && !string.IsNullOrEmpty(reason))
            {
                Debug.LogWarning("[Unimetry] Native export flush: " + reason);
            }
        }

        public void SetResourceAttribute(string key, string value)
        {
            resourceState.Set(key, value);
            if (!NativeCoreHost.TrySetResourceAttributes(resourceState.Capture(), out var reason) &&
                !string.IsNullOrEmpty(reason))
            {
                Debug.LogWarning("[Unimetry] Native resource attributes not updated: " + reason);
            }
        }

        public void Dispose()
        {
            WindowsCrashHandler.Uninstall();
            PosixCrashHandler.Uninstall();
            TraceContext.Clear();
            EventPipeline.Configure(null, false);
            MetricPipeline.Configure(false);
            NativeRecordBridge.Deactivate();
            errorCapture.Dispose();
            flusher.Dispose();
        }

        private void EnqueueCapturedError(CapturedError capturedError, string parentSpanId)
        {
            if (capturedError == null)
            {
                return;
            }

            if (!ShouldExport(capturedError))
            {
                return;
            }

            var sanitized = ApplySanitizer(capturedError);
            var unixNano = sanitized.CapturedAtUtc.ToUnixTimeMilliseconds() * 1_000_000L;
            var severity = sanitized.Severity == CapturedErrorSeverity.Fatal
                ? UnimetrySeverity.Fatal
                : UnimetrySeverity.Error;
            var entry = new UnimetryLogEntry(
                UnimetryLogKind.Log,
                "error",
                sanitized.Message,
                severity,
                unixNano,
                unixNano);
            EventPipeline.EmitLog(in entry);

            var body = string.IsNullOrEmpty(sanitized.ExceptionType)
                ? sanitized.Message
                : sanitized.ExceptionType + ": " + sanitized.Message;
            NativeRecordBridge.EmitLog(body, (uint)severity, (ulong)unixNano);

            // Crash-adjacent durable path: keep fingerprintable errors on UMQ1 until migrator clears.
            if (sanitized.Source == CapturedErrorSource.NativeCrash)
            {
                var export = PendingExport.FromCapturedError(sanitized, options.ExportErrorSpans);
                if (!ReferenceEquals(sanitized, capturedError))
                {
                    export.Fingerprint = ExportFingerprint.Resolve(
                        capturedError.Fingerprint,
                        sanitized.Fingerprint,
                        export.ExceptionType,
                        export.Message,
                        export.StackTrace);
                }

                export.ParentSpanId = parentSpanId ?? string.Empty;
                export.Baggage = TraceContext.FormatBaggage();
                export.Resource = resourceState.Capture();
                queue.Enqueue(export);
            }
        }

        private bool ShouldExport(CapturedError captured)
        {
            if (options.ErrorFilter == null)
            {
                return true;
            }

            try
            {
                return options.ErrorFilter(captured);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Unimetry error filter failed: " + exception.Message);
                return true;
            }
        }

        private CapturedError ApplySanitizer(CapturedError captured)
        {
            if (options.Sanitizer == null)
            {
                return captured;
            }

            try
            {
                return options.Sanitizer(captured) ?? captured;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Unimetry sanitizer failed: " + exception.Message);
                return captured;
            }
        }
    }

    internal static class UnimetryBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoInitializeFromEnvironment()
        {
            var endpoint = Environment.GetEnvironmentVariable("UNIMETRY_OTLP_ENDPOINT");
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                TryInitializeFromSettings();
                return;
            }

            var options = new UnimetryOptions
            {
                Endpoint = endpoint,
                ServiceName = Environment.GetEnvironmentVariable("UNIMETRY_SERVICE_NAME") ?? Application.productName,
                ServiceVersion = Environment.GetEnvironmentVariable("UNIMETRY_SERVICE_VERSION") ?? Application.version,
                DeploymentEnvironment = Environment.GetEnvironmentVariable("UNIMETRY_DEPLOYMENT_ENVIRONMENT") ?? "production",
            };

            var allowInsecure = Environment.GetEnvironmentVariable("UNIMETRY_ALLOW_INSECURE_TLS");
            if (string.Equals(allowInsecure, "1", StringComparison.Ordinal) ||
                string.Equals(allowInsecure, "true", StringComparison.OrdinalIgnoreCase))
            {
                options.AllowInsecureTls = true;
            }

            try
            {
                UnimetryClient.Initialize(options);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Unimetry auto-initialization failed: {exception.Message}");
            }
        }

        private static void TryInitializeFromSettings()
        {
            if (UnimetryClient.IsInitialized)
            {
                return;
            }

            var settings = Resources.Load<UnimetrySettings>("UnimetrySettings");
            if (settings == null || string.IsNullOrWhiteSpace(settings.Endpoint))
            {
                return;
            }

            try
            {
                UnimetryClient.Initialize(settings.ToOptions());
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Unimetry settings initialization failed: {exception.Message}");
            }
        }
    }
}
