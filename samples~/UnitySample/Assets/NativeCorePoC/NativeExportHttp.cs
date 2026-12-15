using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Threading;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Host-side OTLP/HTTP JSON transport for the native exporter. The send callback runs on the
    /// export worker thread, not the Unity main thread. The shipping runtime does not use this.
    /// </summary>
    public static unsafe class NativeExportHttp
    {
        private static readonly HttpClient Client = CreateClient();
        private static NativeExportSend keepAlive;
        private static long okCount;
        private static long failCount;
        private static long bytesSent;

        /// <summary>Successful HTTP posts since the process started (or the last <see cref="ResetCounters"/>).</summary>
        public static long OkCount => Interlocked.Read(ref okCount);

        /// <summary>Failed HTTP posts since the process started (or the last <see cref="ResetCounters"/>).</summary>
        public static long FailCount => Interlocked.Read(ref failCount);

        /// <summary>Payload bytes accepted by successful posts.</summary>
        public static long BytesSent => Interlocked.Read(ref bytesSent);

        /// <summary>Starts the native exporter with this process HttpClient as the sink.</summary>
        /// <param name="config">Exporter settings (endpoints should point at a collector).</param>
        /// <returns>0 on success.</returns>
        public static int Start(in NativeExportConfig config)
        {
            keepAlive = Send;
            ResetCounters();
            return NativeTelemetry.StartCallbackExport(in config, keepAlive);
        }

        /// <summary>Clears the host-side send counters.</summary>
        public static void ResetCounters()
        {
            Interlocked.Exchange(ref okCount, 0);
            Interlocked.Exchange(ref failCount, 0);
            Interlocked.Exchange(ref bytesSent, 0);
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(10);
            return client;
        }

        [AOT.MonoPInvokeCallback(typeof(NativeExportSend))]
        private static int Send(
            uint signal,
            byte* endpoint,
            int endpointLen,
            byte* body,
            int bodyLen)
        {
            _ = signal;
            if (endpoint == null || endpointLen <= 0 || body == null || bodyLen < 0)
            {
                Interlocked.Increment(ref failCount);
                return NativeCoreProbe.ErrArgument;
            }

            try
            {
                var url = System.Text.Encoding.UTF8.GetString(endpoint, endpointLen);
                var payload = new byte[bodyLen];
                if (bodyLen > 0)
                {
                    Marshal.Copy((IntPtr)body, payload, 0, bodyLen);
                }

                using (var content = new ByteArrayContent(payload))
                {
                    content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    // Runs on the export worker; blocking here is intentional so Rust can retry.
                    var response = Client.PostAsync(url, content).GetAwaiter().GetResult();
                    if (!response.IsSuccessStatusCode)
                    {
                        Interlocked.Increment(ref failCount);
                        return NativeCoreProbe.ErrState;
                    }
                }

                Interlocked.Increment(ref okCount);
                Interlocked.Add(ref bytesSent, bodyLen);
                return 0;
            }
            catch
            {
                Interlocked.Increment(ref failCount);
                return NativeCoreProbe.ErrState;
            }
        }
    }
}
