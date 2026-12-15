namespace Unimetry
{
    /// <summary>
    /// Selects which telemetry implementation <see cref="UnimetryClient.Initialize"/> uses.
    /// The zero value is <see cref="Managed"/> so existing settings assets stay on the shipping path.
    /// </summary>
    public enum TelemetryBackend
    {
        /// <summary>Managed Unimetry runtime (default, shipping).</summary>
        Managed = 0,

        /// <summary>
        /// Experimental native core. When the native library cannot be loaded or initialized,
        /// <see cref="UnimetryClient"/> falls back to <see cref="Managed"/> and records the reason.
        /// Native is not the default and must not be treated as production-ready until Phase 6 quality gates pass.
        /// </summary>
        Native = 1,
    }
}
