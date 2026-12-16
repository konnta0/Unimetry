namespace Unimetry.Internal
{
    internal static class EventPipeline
    {
        private static volatile EventBuffer buffer;
        private static volatile UnimetryLogWriter writer;
        private static volatile bool useNative;

        public static void Configure(EventBuffer nextBuffer, UnimetryLogWriter nextWriter, bool captureEvents)
        {
            useNative = false;
            buffer = nextBuffer;
            writer = nextWriter;
            UnimetryEvent.EventEnabled = captureEvents && nextBuffer != null ? 1 : 0;
        }

        /// <summary>
        /// Routes finished events to the native core. Call only after native init succeeds.
        /// Does not write the managed <see cref="EventBuffer"/> (no dual send).
        /// </summary>
        public static void ConfigureNative(UnimetryLogWriter nextWriter, bool captureEvents)
        {
            buffer = null;
            useNative = captureEvents;
            writer = nextWriter;
            UnimetryEvent.EventEnabled = captureEvents ? 1 : 0;
            if (captureEvents)
            {
                NativeRecordBridge.Activate();
            }
        }

        public static void Publish(EventHandle handle, long endUnixNano)
        {
            if (useNative)
            {
                NativeRecordBridge.EmitEvent(handle, endUnixNano);
            }
            else
            {
                var activeBuffer = buffer;
                if (activeBuffer != null && handle != null)
                {
                    activeBuffer.WriteHandle(handle, endUnixNano);
                }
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
            if (useNative)
            {
                NativeRecordBridge.EmitEventPoint(name, unixNano, severity);
            }
            else
            {
                var activeBuffer = buffer;
                if (activeBuffer != null)
                {
                    activeBuffer.WritePoint(name, unixNano, severity);
                }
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
            return buffer?.CaptureResource();
        }

        public static int CopyPending(EventRecord[] destination)
        {
            var activeBuffer = buffer;
            if (activeBuffer == null || destination == null)
            {
                return 0;
            }

            return activeBuffer.CopyOldest(destination);
        }

        public static int DroppedCount
        {
            get
            {
                var activeBuffer = buffer;
                return activeBuffer == null ? 0 : activeBuffer.Dropped;
            }
        }
    }
}
