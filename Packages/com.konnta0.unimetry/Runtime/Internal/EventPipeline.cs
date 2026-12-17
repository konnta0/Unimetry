namespace Unimetry.Internal
{
    internal static class EventPipeline
    {
        private static volatile UnimetryLogWriter writer;
        private static volatile EventBuffer mirrorBuffer;
        private static volatile bool captureEvents;

        /// <summary>
        /// Configures event capture. Live export uses Native Core when <paramref name="captureEvents"/>
        /// is true (no-ops when the bridge is inactive). <paramref name="mirror"/> is an optional
        /// in-process buffer for EditMode assertions / diagnostics.
        /// </summary>
        public static void Configure(
            UnimetryLogWriter nextWriter,
            bool captureEvents,
            EventBuffer mirror = null)
        {
            writer = nextWriter;
            mirrorBuffer = mirror;
            EventPipeline.captureEvents = captureEvents;
            UnimetryEvent.EventEnabled = captureEvents || mirror != null ? 1 : 0;
            if (captureEvents)
            {
                NativeRecordBridge.Activate();
            }
        }

        public static void Publish(EventHandle handle, long endUnixNano)
        {
            if (captureEvents)
            {
                NativeRecordBridge.EmitEvent(handle, endUnixNano);
            }

            var mirror = mirrorBuffer;
            if (mirror != null && handle != null)
            {
                mirror.WriteHandle(handle, endUnixNano);
            }

            var logWriter = writer;
            if (logWriter == null || handle == null)
            {
                return;
            }

            var severity = handle.ResolvedSeverity();
            var entry = new UnimetryLogEntry(
                UnimetryLogKind.Event,
                handle.Name,
                handle.Name,
                severity,
                handle.StartUnixNano,
                endUnixNano);
            LogDispatch.Emit(logWriter, in entry);
        }

        public static void PublishPoint(string name, long unixNano, UnimetrySeverity severity)
        {
            if (captureEvents)
            {
                NativeRecordBridge.EmitEventPoint(name, unixNano, severity);
            }

            var mirror = mirrorBuffer;
            if (mirror != null)
            {
                mirror.WritePoint(name, unixNano, severity);
            }

            var logWriter = writer;
            if (logWriter == null)
            {
                return;
            }

            var entry = new UnimetryLogEntry(
                UnimetryLogKind.Event,
                name,
                name,
                severity,
                unixNano,
                unixNano);
            LogDispatch.Emit(logWriter, in entry);
        }

        public static void EmitLog(in UnimetryLogEntry entry)
        {
            LogDispatch.Emit(writer, in entry);
        }

        public static ResourceSnapshot CaptureResource()
        {
            return mirrorBuffer?.CaptureResource();
        }

        public static int CopyPending(EventRecord[] destination)
        {
            var mirror = mirrorBuffer;
            if (mirror == null || destination == null)
            {
                return 0;
            }

            return mirror.CopyOldest(destination);
        }

        public static int DroppedCount
        {
            get
            {
                var mirror = mirrorBuffer;
                return mirror == null ? 0 : mirror.Dropped;
            }
        }
    }
}
