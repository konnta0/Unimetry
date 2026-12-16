using System;
using System.IO;
using System.Threading;
using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// One-shot drain of legacy UMQ1 durable files into OTLP after Native Core starts.
    /// Never deletes unsent data; writes a marker only when both queues are empty.
    /// </summary>
    internal static class Umq1Migrator
    {
        private const string MarkerFileName = "umq1.migrated";

        /// <summary>
        /// Attempts to export remaining managed queue and event files. Safe to call repeatedly.
        /// </summary>
        internal static void TryMigrate(UnimetryOptions options, CancellationToken cancellationToken)
        {
            if (options == null || IsMigrated())
            {
                return;
            }

            try
            {
                var exporter = new OtlpExporter(options);
                var queueDrained = TryDrainQueue(exporter, options.MaxBatchSize, cancellationToken);
                var eventsDrained = TryDrainEvents(exporter, options, cancellationToken);
                if (queueDrained && eventsDrained)
                {
                    WriteMarker();
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Unimetry] UMQ1 migration deferred: " + exception.Message);
            }
        }

        internal static bool IsMigrated()
        {
            return File.Exists(MarkerPath());
        }

        private static bool TryDrainQueue(
            OtlpExporter exporter,
            int maxBatchSize,
            CancellationToken cancellationToken)
        {
            if (!File.Exists(NativePersistence.ManagedQueuePath))
            {
                return true;
            }

            var queue = new PersistentQueue(Math.Max(1, maxBatchSize));
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var batch = queue.DequeueBatch(maxBatchSize);
                if (batch.Count == 0)
                {
                    break;
                }

                var sent = exporter.ExportAsync(batch, cancellationToken)
#if UNIMETRY_UNITASK
                    .GetAwaiter().GetResult();
#else
                    .GetAwaiter().GetResult();
#endif
                if (!sent)
                {
                    queue.RequeueFront(batch);
                    return false;
                }
            }

            // Empty envelope may remain on disk; Count==0 means nothing left to send.
            return queue.Count == 0;
        }

        private static bool TryDrainEvents(
            OtlpExporter exporter,
            UnimetryOptions options,
            CancellationToken cancellationToken)
        {
            if (!File.Exists(NativePersistence.ManagedEventsPath))
            {
                return true;
            }

            // Load via EventBuffer so OfflineProtector decoding stays in one place.
            var resource = new ResourceState(options);
            var buffer = new EventBuffer(options.MaxEventBuffer, resource, options.Sanitizer);
            var batch = new EventRecord[Math.Max(1, options.MaxBatchSize)];
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = buffer.CopyOldest(batch);
                if (count == 0)
                {
                    break;
                }

                var sent = exporter.ExportAsync(Array.Empty<PendingExport>(), batch, count, cancellationToken)
#if UNIMETRY_UNITASK
                    .GetAwaiter().GetResult();
#else
                    .GetAwaiter().GetResult();
#endif
                if (!sent)
                {
                    return false;
                }

                buffer.Commit(count);
            }

            return !File.Exists(NativePersistence.ManagedEventsPath);
        }

        private static void WriteMarker()
        {
            var path = MarkerPath();
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, "umq1-migrated\n");
        }

        private static string MarkerPath()
        {
            return Path.Combine(NativePersistence.RootPath, MarkerFileName);
        }
    }
}
