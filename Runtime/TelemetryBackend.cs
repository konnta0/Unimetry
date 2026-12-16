using System;

namespace Unimetry
{
    /// <summary>
    /// Obsolete. Retained so Unity can deserialize historical <c>UnimetrySettings.Backend</c> values.
    /// New code must use <see cref="UnimetryOptions.Enabled"/>.
    /// Serialized meanings: 0/1 → enabled, 2 → disabled.
    /// </summary>
    [Obsolete("Use UnimetryOptions.Enabled / UnimetrySettings.Enabled. Kept only for Unity serialization migration.")]
    public enum TelemetryBackend
    {
        /// <summary>Historical Managed path (0). Maps to Enabled=true.</summary>
        Managed = 0,

        /// <summary>Historical Native opt-in (1). Maps to Enabled=true.</summary>
        Native = 1,

        /// <summary>Historical off switch (2). Maps to Enabled=false.</summary>
        NoOp = 2,
    }
}
