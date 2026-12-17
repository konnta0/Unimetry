using System;
using System.IO;
using System.Threading;
#if UNIMETRY_UNITASK
using Cysharp.Threading.Tasks;
#else
using System.Threading.Tasks;
#endif
using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// One-shot drain of legacy UMQ1 durable files into OTLP after Native Core starts.
    /// Never deletes unsent data; writes a marker only when both queues are empty.
    /// Must be awaited on a path that pumps UnityWebRequest (Flush), never via GetResult on init.
    /// </summary>
    internal static class Umq1Migrator
    {
        private const string MarkerFileName = "umq1.migrated";
        private static int migrateGate;

        /// <summary>
        /// Attempts to export remaining managed queue and event files. Safe to call repeatedly.
        /// </summary>
#if UNIMETRY_UNITASK
        internal static async UniTask TryMigrateAsync(UnimetryOptions options, CancellationToken cancellationToken, PersistentQueue pendingQueue = null)
#else
        internal static async Task TryMigrateAsync(UnimetryOptions options, CancellationToken cancellationToken, PersistentQueue pendingQueue = null)
#endif
        {
            if (options == null || IsMigrated())
            {
                return;
            }

            // One in-flight attempt; overlapping Flush calls skip.
            if (Interlocked.CompareExchange(ref migrateGate, 1, 0) != 0)
            {
                return;
            }

            try
            {
                var exporter = new OtlpExporter(options);
                var queueDrained = await TryDrainQueueAsync(exporter, options.MaxBatchSize, cancellationToken, pendingQueue)
#if UNIMETRY_UNITASK
                    ;
#else
                    .ConfigureAwait(false);
#endif
                var eventsDrained = await TryDrainEventsAsync(exporter, options, cancellationToken)
#if UNIMETRY_UNITASK
                    ;
#else
                    .ConfigureAwait(false);
#endif
                if (queueDrained && eventsDrained)
                {
                    WriteMarker();
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Unimetry] UMQ1 migration deferred: " + exception.Message);
            }
            finally
            {
                Interlocked.Exchange(ref migrateGate, 0);
            }
        }

        internal static bool IsMigrated()
        {
            return File.Exists(MarkerPath());
        }

#if UNIMETRY_UNITASK
        private static async UniTask<bool> TryDrainQueueAsync(
#else
        private static async Task<bool> TryDrainQueueAsync(
#endif
            OtlpExporter exporter,
            int maxBatchSize,
            CancellationToken cancellationToken,
            PersistentQueue pendingQueue)
        {
            if (!File.Exists(NativePersistence.ManagedQueuePath))
            {
                return true;
            }

            var queue = pendingQueue ?? new PersistentQueue(int.MaxValue);
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var batch = queue.PeekBatch(maxBatchSize);
                if (batch.Count == 0)
                {
                    break;
                }

                var sent = await exporter.ExportAsync(batch, cancellationToken)
#if UNIMETRY_UNITASK
                    ;
#else
                    .ConfigureAwait(false);
#endif
                if (!sent)
                {
                    return false;
                }
                queue.CommitBatch(batch);
            }

            return queue.Count == 0;
        }

#if UNIMETRY_UNITASK
        private static async UniTask<bool> TryDrainEventsAsync(
#else
        private static async Task<bool> TryDrainEventsAsync(
#endif
            OtlpExporter exporter,
            UnimetryOptions options,
            CancellationToken cancellationToken)
        {
            if (!File.Exists(NativePersistence.ManagedEventsPath))
            {
                return true;
            }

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

                var sent = await exporter.ExportAsync(Array.Empty<PendingExport>(), batch, count, cancellationToken)
#if UNIMETRY_UNITASK
                    ;
#else
                    .ConfigureAwait(false);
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
