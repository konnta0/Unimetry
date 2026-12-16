using System.IO;
using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// Persistent-queue path policy for Managed vs Native backends.
    /// Formats are intentionally separate so upgrades never overwrite the other backend's data.
    /// </summary>
    internal static class NativePersistence
    {
        /// <summary>Root directory under <see cref="Application.persistentDataPath"/>.</summary>
        internal static string RootPath => Path.Combine(Application.persistentDataPath, "unimetry");

        /// <summary>Managed encrypted error/span queue (<c>queue.json</c> / UMQ1).</summary>
        internal static string ManagedQueuePath => Path.Combine(RootPath, "queue.json");

        /// <summary>Managed encrypted event buffer (<c>events.json</c> / UMQ1).</summary>
        internal static string ManagedEventsPath => Path.Combine(RootPath, "events.json");

        /// <summary>
        /// Native ACK durable export file (length-prefixed batches). Separate from managed files.
        /// Plaintext until an OfflineProtector-equivalent lands; do not delete on backend fallback.
        /// </summary>
        internal static string NativeExportQueuePath =>
            Path.Combine(RootPath, "native", "export.queue");

        /// <summary>
        /// Ensures the native queue directory exists. Never deletes managed or native queue files.
        /// </summary>
        internal static void EnsureNativeQueueDirectory()
        {
            var directory = Path.GetDirectoryName(NativeExportQueuePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }
    }
}
