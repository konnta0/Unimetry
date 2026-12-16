using System.IO;
using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// Persistent-queue path policy for legacy UMQ1 files and Native Core durable export.
    /// Formats stay separate so migration never overwrites the other format's data.
    /// </summary>
    internal static class NativePersistence
    {
        /// <summary>Root directory under <see cref="Application.persistentDataPath"/>.</summary>
        internal static string RootPath => Path.Combine(Application.persistentDataPath, "unimetry");

        /// <summary>Legacy UMQ1 encrypted error/span queue (<c>queue.json</c>).</summary>
        internal static string ManagedQueuePath => Path.Combine(RootPath, "queue.json");

        /// <summary>Legacy UMQ1 encrypted event buffer (<c>events.json</c>).</summary>
        internal static string ManagedEventsPath => Path.Combine(RootPath, "events.json");

        /// <summary>
        /// Native ACK durable export file (length-prefixed batches). Separate from UMQ1 files.
        /// Formal decision: plaintext on disk (encryption is a separate issue). Never delete on NoOp.
        /// </summary>
        internal static string NativeExportQueuePath =>
            Path.Combine(RootPath, "native", "export.queue");

        /// <summary>
        /// Ensures the native queue directory exists. Never deletes UMQ1 or native queue files.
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
