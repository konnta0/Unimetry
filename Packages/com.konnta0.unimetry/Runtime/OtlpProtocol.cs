namespace Unimetry
{
    /// <summary>OTLP over HTTP encoding. Both protocols use the same HTTP endpoints.</summary>
    public enum OtlpProtocol
    {
        /// <summary>OTLP JSON, the default for existing integrations and settings assets.</summary>
        HttpJson = 0,
        /// <summary>OTLP binary Protobuf. Requires native core ABI 8.</summary>
        HttpProtobuf = 1,
    }
}
