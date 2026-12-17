using System;
using UnityEngine;

namespace Unimetry
{
    /// <summary>
    /// Player settings loaded from a Resources asset named <c>UnimetrySettings</c>.
    /// The Editor project settings window creates <c>Assets/Resources/UnimetrySettings.asset</c>.
    /// </summary>
    [CreateAssetMenu(fileName = "UnimetrySettings", menuName = "Unimetry/Settings")]
    public sealed class UnimetrySettings : ScriptableObject
    {
        /// <summary>
        /// When false, Unimetry initializes as a no-op. When true, Native Core is used.
        /// </summary>
        public bool Enabled = true;

        /// <summary>
        /// Legacy Backend field kept for Unity serialization migration only (0/1 → Enabled, 2 → disabled).
        /// </summary>
#pragma warning disable CS0618 // TelemetryBackend retained for Unity serialization only.
        [SerializeField]
        [HideInInspector]
        private TelemetryBackend Backend = TelemetryBackend.Managed;
#pragma warning restore CS0618

        [SerializeField]
        [HideInInspector]
        private bool backendMigrationApplied;

        /// <summary>OTLP/HTTP base endpoint.</summary>
        public string Endpoint = string.Empty;

        /// <summary>OTLP/HTTP encoding. Defaults to JSON for existing assets.</summary>
        public OtlpProtocol Protocol = OtlpProtocol.HttpJson;

        /// <summary>OpenTelemetry <c>service.name</c>.</summary>
        public string ServiceName = "unity-app";

        /// <summary>OpenTelemetry <c>service.version</c>.</summary>
        public string ServiceVersion = string.Empty;

        /// <summary>OpenTelemetry <c>deployment.environment</c>.</summary>
        public string DeploymentEnvironment = "production";

        /// <summary>Ignore TLS errors. Development only.</summary>
        public bool AllowInsecureTls;

        /// <summary>Export error and gameplay spans.</summary>
        public bool ExportErrorSpans = true;

        /// <summary>Record native crashes on supported players.</summary>
        public bool CaptureNativeCrashes;

        /// <summary>Write a size-capped minidump on Windows.</summary>
        public bool CaptureMinidumps;

        /// <summary>Export application metrics and enabled built-in metrics.</summary>
        public bool CaptureMetrics = true;

        /// <summary>Collect and export built-in FPS, memory, and startup gauges.</summary>
        public bool CaptureBuiltInMetrics = true;

        /// <summary>Export one-shot counters when application metric limits are exceeded.</summary>
        public bool CaptureMetricLimitCounters = true;

        /// <summary>Maximum number of application metric time series retained per initialization.</summary>
        public int MaxInstruments = 128;

        /// <summary>Maximum number of unique attributes retained for each metric measurement.</summary>
        public int MaxAttributes = 4;

        private void OnEnable()
        {
            ApplyBackendMigration();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            ApplyBackendMigration();
        }
#endif

        /// <summary>Builds runtime options from this asset.</summary>
        /// <returns>Options ready for <see cref="UnimetryClient.Initialize"/>.</returns>
        public UnimetryOptions ToOptions()
        {
            ApplyBackendMigration();
            return new UnimetryOptions
            {
                Enabled = Enabled,
                Endpoint = Endpoint ?? string.Empty,
                Protocol = Protocol,
                ServiceName = string.IsNullOrWhiteSpace(ServiceName) ? "unity-app" : ServiceName,
                ServiceVersion = ServiceVersion ?? string.Empty,
                DeploymentEnvironment = string.IsNullOrWhiteSpace(DeploymentEnvironment) ? "production" : DeploymentEnvironment,
                AllowInsecureTls = AllowInsecureTls,
                ExportErrorSpans = ExportErrorSpans,
                CaptureNativeCrashes = CaptureNativeCrashes,
                CaptureMinidumps = CaptureMinidumps,
                CaptureMetrics = CaptureMetrics,
                CaptureBuiltInMetrics = CaptureBuiltInMetrics,
                CaptureMetricLimitCounters = CaptureMetricLimitCounters,
                MaxInstruments = MaxInstruments,
                MaxAttributes = MaxAttributes,
            };
        }

        private void ApplyBackendMigration()
        {
            if (backendMigrationApplied)
            {
                return;
            }

            // Old assets: Backend 0/1 → enabled; Backend 2 (NoOp) → disabled.
            // New assets default Backend=Managed(0) with Enabled=true; applying once is a no-op.
#pragma warning disable CS0618
            Enabled = Backend != TelemetryBackend.NoOp;
#pragma warning restore CS0618
            backendMigrationApplied = true;
        }
    }
}
