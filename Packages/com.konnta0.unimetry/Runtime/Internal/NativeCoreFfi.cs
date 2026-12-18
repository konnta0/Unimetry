using System;
using System.Runtime.InteropServices;

namespace Unimetry.Internal
{
    /// <summary>
    /// P/Invoke surface for <c>unimetry_core</c> used by the shipping Native backend.
    /// Pointers are borrowed for the duration of each call only.
    /// </summary>
    internal static unsafe class NativeCoreFfi
    {
        internal const ulong NonRecordingHandle = ulong.MaxValue;
        internal const int Ok = 0;
        internal const int ErrState = -1;
        internal const int ErrArgument = -2;
        internal const int ErrTimeout = -6;
        internal const uint RequiredAbiVersion = 10;
        internal const int MaxResourceAttributes = 32;

        private const string DllName = "unimetry_core";

#if UNITY_IOS && !UNITY_EDITOR
        private const string ResolvedDll = "__Internal";
#else
        private const string ResolvedDll = DllName;
#endif

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern uint unimetry_abi_version();

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_otlp_json_to_protobuf(uint signal, byte* json, int jsonLen, byte* output, int capacity);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_otlp_validate_response(uint signal, byte* body, int length);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_init();

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_shutdown();

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_resource_set(AttrRaw* attributes, int attributeCount);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_metric_instrument(
            byte* name,
            int nameLen,
            byte* unit,
            int unitLen,
            uint kind,
            uint* outInstrument);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_metric_series(
            uint instrument,
            AttrRaw* attributes,
            int attributeCount,
            uint* outSeries);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_metric_record(uint series, double value);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_metric_record_attrs(
            uint instrument,
            double value,
            AttrRaw* attributes,
            int attributeCount);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_span_register(byte* name, int nameLen, uint* outId);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_span_start(
            uint nameId,
            SpanContextRaw* parent,
            SpanStartRaw* @out);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_span_end(ulong handle);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_log_emit_utf16(
            LogRecordRaw* record,
            ushort* textPtr,
            int textLen);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_event_emit(
            LogRecordRaw* record,
            ushort* namePtr,
            int nameLen,
            ulong startUnixNanos,
            AttrRaw* attributes,
            int attributeCount);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_event_name_register(byte* name, int nameLen, uint* outId);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_event_attr_set(
            AttrRaw* attributes,
            int attributeCount,
            uint* outId);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_event_emit_ids(
            LogRecordRaw* record,
            uint nameId,
            ulong startUnixNanos,
            uint attrSetId);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_export_start_callback(ExportConfigRaw* config, UIntPtr send);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_export_stop();

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_export_flush(ulong timeoutMs);

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        internal static extern int unimetry_baggage_set(byte* key, int keyLen, byte* value, int valueLen);

        [StructLayout(LayoutKind.Sequential)]
        internal struct SpanContextRaw
        {
            public ulong TraceHigh;
            public ulong TraceLow;
            public ulong SpanId;
            public uint Flags;
            public uint Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SpanStartRaw
        {
            public ulong Handle;
            public ulong TraceHigh;
            public ulong TraceLow;
            public ulong SpanId;
            public ulong ParentSpanId;
            public uint Flags;
            public uint Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct AttrRaw
        {
            public byte* Key;
            public uint KeyLen;
            public uint Kind;
            public byte* Text;
            public uint TextLen;
            public uint Reserved;
            public ulong Bits;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct LogRecordRaw
        {
            public ulong TimestampUnixNanos;
            public ulong TraceHigh;
            public ulong TraceLow;
            public ulong SpanId;
            public uint Severity;
            public uint Flags;
            public uint BodyLen;
            public uint Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct ExportConfigRaw
        {
            public uint StructSize;
            public uint Flags;
            public uint BatchMax;
            public uint PollMs;
            public uint MaxRetries;
            public uint BaseBackoffMs;
            public uint MetricsIntervalMs;
            public uint Reserved;
            public ulong DiskMaxBytes;
            public byte* TracesEndpoint;
            public int TracesEndpointLen;
            public byte* MetricsEndpoint;
            public int MetricsEndpointLen;
            public byte* LogsEndpoint;
            public int LogsEndpointLen;
            public byte* ServiceName;
            public int ServiceNameLen;
            public byte* DiskPath;
            public int DiskPathLen;
        }
    }
}
