using System;

namespace Unimetry.Internal
{
    // Native generated schema types keep protobuf reflection and code generation out of IL2CPP.
    internal static unsafe class OtlpProtobuf
    {
        internal const uint SignalMask = 127;
        internal const uint ProtobufFlag = 128;

        internal static string ContentType(uint signal)
        {
            return (signal & ProtobufFlag) != 0 ? "application/x-protobuf" : "application/json";
        }

        internal static byte[] EncodeJson(uint signal, byte[] json)
        {
            fixed (byte* source = json)
            {
                var size = NativeCoreFfi.unimetry_otlp_json_to_protobuf(signal, source, json.Length, null, 0);
                if (size < 0) throw new InvalidOperationException("Invalid OTLP JSON payload: " + size);
                var result = new byte[size];
                fixed (byte* target = result)
                {
                    var written = NativeCoreFfi.unimetry_otlp_json_to_protobuf(signal, source, json.Length, target, size);
                    if (written != size) throw new InvalidOperationException("OTLP Protobuf encoding failed: " + written);
                }
                return result;
            }
        }

        internal static int ValidateResponse(uint signal, byte[] body)
        {
            // UnityWebRequest returns null for the valid, empty protobuf success message.
            body = body ?? Array.Empty<byte>();
            fixed (byte* bytes = body)
            {
                return NativeCoreFfi.unimetry_otlp_validate_response(signal & SignalMask, bytes, body.Length);
            }
        }
    }
}
