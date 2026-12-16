namespace Unimetry
{
    /// <summary>
    /// Selects which telemetry implementation <see cref="UnimetryClient.Initialize"/> uses.
    /// Numeric values are stable for Unity serialization: do not reorder or renumber existing members.
    /// </summary>
    public enum TelemetryBackend
    {
        /// <summary>
        /// Managed Unimetry runtime. Still the default shipping path until Native Core gates pass;
        /// scheduled for removal after platform, compatibility, and performance verification.
        /// </summary>
        Managed = 0,

        /// <summary>
        /// Rust Native Core (target long-term implementation). When the library or export worker
        /// cannot start, <see cref="UnimetryClient"/> falls back to <see cref="NoOp"/> (not Managed)
        /// and records <see cref="UnimetryClient.BackendFallbackReason"/>.
        /// </summary>
        Native = 1,

        /// <summary>
        /// Telemetry disabled. Public APIs no-op without throwing so the game keeps running.
        /// Used when Native init fails, when explicitly selected, or on platforms without a native core
        /// (for example WebGL). Does not delete durable queue files.
        /// </summary>
        NoOp = 2,
    }
}
