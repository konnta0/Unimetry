using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// Host-side OTLP/HTTP transport for the native export worker.
    /// The send callback runs on the export thread (not the Unity main thread).
    /// Headers and TLS policy come from <see cref="UnimetryOptions"/> configured at start.
    /// </summary>
    internal static unsafe class NativeExportTransport
    {
        private const uint FlagMetrics = 1;
        private const uint FlagLogs = 2;
        private const uint FlagDisk = 4;
        private const uint FlagProtobuf = 8;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private unsafe delegate int ExportSend(
            uint signal,
            byte* endpoint,
            int endpointLen,
            byte* body,
            int bodyLen);

        private static readonly object Gate = new object();
        private static ExportSend keepAlive;
        private static HttpClient client;
        private static KeyValuePair<string, string>[] headers = Array.Empty<KeyValuePair<string, string>>();
        private static bool started;
        private static bool starting;

        /// <summary>Whether the callback exporter is running.</summary>
        internal static bool IsStarted
        {
            get
            {
                lock (Gate)
                {
                    return started;
                }
            }
        }

        /// <summary>
        /// Starts the native callback exporter. Fails if already started.
        /// Does not start a second managed OTLP exporter for the same signals.
        /// Native start/stop must not run while holding <see cref="Gate"/>: the export
        /// worker may call <see cref="Send"/> (which takes Gate) or Stop may join that worker.
        /// </summary>
        internal static bool TryStart(UnimetryOptions options, out string reason)
        {
            if (options == null)
            {
                reason = "options null";
                return false;
            }

            if (options.Protocol == OtlpProtocol.HttpProtobuf && NativeCoreFfi.unimetry_abi_version() != NativeCoreFfi.RequiredAbiVersion)
            {
                reason = "OTLP Protobuf requires native core ABI " + NativeCoreFfi.RequiredAbiVersion +
                    "; update all native plugins.";
                return false;
            }

            byte[] traces;
            byte[] metrics;
            byte[] logs;
            byte[] service;
            byte[] disk;
            uint flags;
            uint batchMax;
            uint metricsIntervalMs;
            IntPtr sendPointer;

            lock (Gate)
            {
                if (started || starting)
                {
                    reason = "native export already started";
                    return false;
                }

                starting = true;
                try
                {
                    headers = CopyHeaders(options.Headers);
                    client?.Dispose();
                    client = CreateClient(options.AllowInsecureTls);
                    keepAlive = Send;
                    sendPointer = Marshal.GetFunctionPointerForDelegate(keepAlive);
                    var endpoint = options.Endpoint.TrimEnd('/');
                    NativePersistence.EnsureNativeQueueDirectory();
                    var diskPath = NativePersistence.NativeExportQueuePath;

                    traces = Encoding.UTF8.GetBytes(endpoint + "/v1/traces");
                    metrics = Encoding.UTF8.GetBytes(endpoint + "/v1/metrics");
                    logs = Encoding.UTF8.GetBytes(endpoint + "/v1/logs");
                    service = Encoding.UTF8.GetBytes(
                        string.IsNullOrEmpty(options.ServiceName) ? "unimetry" : options.ServiceName);
                    disk = Encoding.UTF8.GetBytes(diskPath);
                    flags = FlagMetrics | FlagLogs | FlagDisk;
                    if (options.Protocol == OtlpProtocol.HttpProtobuf) flags |= FlagProtobuf;
                    if (!options.CaptureMetrics)
                    {
                        flags &= ~FlagMetrics;
                    }

                    batchMax = (uint)Math.Max(1, options.MaxBatchSize);
                    metricsIntervalMs = (uint)Math.Max(
                        50,
                        (int)options.FlushInterval.TotalMilliseconds);
                }
                catch (Exception exception)
                {
                    ClearTransportLocked();
                    starting = false;
                    reason = exception.GetType().Name + ": " + exception.Message;
                    return false;
                }
            }

            try
            {
                fixed (byte* tracesPtr = traces)
                fixed (byte* metricsPtr = metrics)
                fixed (byte* logsPtr = logs)
                fixed (byte* servicePtr = service)
                fixed (byte* diskPtr = disk)
                {
                    var raw = new NativeCoreFfi.ExportConfigRaw
                    {
                        StructSize = (uint)sizeof(NativeCoreFfi.ExportConfigRaw),
                        Flags = flags,
                        BatchMax = batchMax,
                        MetricsIntervalMs = metricsIntervalMs,
                        DiskMaxBytes = 4UL * 1024UL * 1024UL,
                        TracesEndpoint = tracesPtr,
                        TracesEndpointLen = traces.Length,
                        MetricsEndpoint = metricsPtr,
                        MetricsEndpointLen = metrics.Length,
                        LogsEndpoint = logsPtr,
                        LogsEndpointLen = logs.Length,
                        ServiceName = servicePtr,
                        ServiceNameLen = service.Length,
                        DiskPath = diskPtr,
                        DiskPathLen = disk.Length,
                    };
                    var code = NativeCoreFfi.unimetry_export_start_callback(
                        &raw,
                        (UIntPtr)sendPointer.ToInt64());
                    if (code != NativeCoreFfi.Ok)
                    {
                        lock (Gate)
                        {
                            ClearTransportLocked();
                            starting = false;
                        }

                        reason = "unimetry_export_start_callback returned " + code;
                        return false;
                    }
                }

                lock (Gate)
                {
                    started = true;
                    starting = false;
                }

                reason = "ok";
                return true;
            }
            catch (Exception exception)
            {
                lock (Gate)
                {
                    ClearTransportLocked();
                    starting = false;
                }

                reason = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        /// <summary>Stops the native exporter if this process started it.</summary>
        internal static void Stop()
        {
            var shouldJoin = false;
            lock (Gate)
            {
                if (!started && !starting)
                {
                    ClearTransportLocked();
                    return;
                }

                // Drop started before join so concurrent TryStart fails cleanly, but keep
                // client/headers alive until the export thread has finished Send calls.
                shouldJoin = started;
                started = false;
                starting = false;
            }

            if (shouldJoin)
            {
                try
                {
                    NativeCoreFfi.unimetry_export_stop();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[Unimetry] native export stop failed: " + exception.Message);
                }
            }

            lock (Gate)
            {
                ClearTransportLocked();
            }
        }

        /// <summary>
        /// Wakes the native export worker and waits for one full drain cycle.
        /// No-ops when the exporter was not started by this process.
        /// </summary>
        /// <param name="timeoutMs">Maximum wait in milliseconds; 0 waits without a deadline.</param>
        /// <param name="reason">Empty on success; otherwise a short diagnostic.</param>
        /// <returns>True when flush completed successfully.</returns>
        internal static bool TryFlush(ulong timeoutMs, out string reason)
        {
            lock (Gate)
            {
                if (!started)
                {
                    reason = "native export not started";
                    return false;
                }
            }

            try
            {
                var code = NativeCoreFfi.unimetry_export_flush(timeoutMs);
                if (code == NativeCoreFfi.Ok)
                {
                    reason = string.Empty;
                    return true;
                }

                if (code == NativeCoreFfi.ErrTimeout)
                {
                    reason = "unimetry_export_flush timed out";
                    return false;
                }

                reason = "unimetry_export_flush returned " + code;
                return false;
            }
            catch (Exception exception)
            {
                reason = exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static void ClearTransportLocked()
        {
            keepAlive = null;
            headers = Array.Empty<KeyValuePair<string, string>>();
            if (client != null)
            {
                client.Dispose();
                client = null;
            }
        }

        private static KeyValuePair<string, string>[] CopyHeaders(
            IReadOnlyDictionary<string, string> source)
        {
            if (source == null || source.Count == 0)
            {
                return Array.Empty<KeyValuePair<string, string>>();
            }

            var copy = new KeyValuePair<string, string>[source.Count];
            var index = 0;
            foreach (var pair in source)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                {
                    continue;
                }

                copy[index++] = new KeyValuePair<string, string>(pair.Key, pair.Value ?? string.Empty);
            }

            if (index == copy.Length)
            {
                return copy;
            }

            var trimmed = new KeyValuePair<string, string>[index];
            Array.Copy(copy, trimmed, index);
            return trimmed;
        }

        private static HttpClient CreateClient(bool allowInsecureTls)
        {
            HttpMessageHandler handler;
            if (allowInsecureTls)
            {
                var insecure = new HttpClientHandler();
                insecure.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
                handler = insecure;
            }
            else
            {
                handler = new HttpClientHandler();
            }

            return new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(10),
            };
        }

        [AOT.MonoPInvokeCallback(typeof(ExportSend))]
        private static int Send(
            uint signal,
            byte* endpoint,
            int endpointLen,
            byte* body,
            int bodyLen)
        {
            if (signal != 0 && signal != 1 && signal != 2 && signal != 128 && signal != 129 && signal != 130)
                return NativeCoreFfi.ErrArgument;
            if (endpoint == null || endpointLen <= 0 || body == null || bodyLen < 0)
            {
                return NativeCoreFfi.ErrArgument;
            }

            try
            {
                var url = Encoding.UTF8.GetString(endpoint, endpointLen);
                var payload = new byte[bodyLen];
                if (bodyLen > 0)
                {
                    Marshal.Copy((IntPtr)body, payload, 0, bodyLen);
                }

                return SendRequest(signal, url, payload);
            }
            catch
            {
                return NativeCoreFfi.ErrState;
            }
        }

        internal static int SendRequest(uint signal, string url, byte[] payload)
        {
            HttpClient activeClient;
            KeyValuePair<string, string>[] activeHeaders;
            lock (Gate)
            {
                activeClient = client;
                activeHeaders = headers;
            }
            if (activeClient == null) return NativeCoreFfi.ErrState;

            try
            {

                using (var request = new HttpRequestMessage(HttpMethod.Post, url))
                {
                    var content = new ByteArrayContent(payload);
                    content.Headers.ContentType = new MediaTypeHeaderValue(OtlpProtobuf.ContentType(signal));
                    request.Content = content;
                    for (var index = 0; index < activeHeaders.Length; index++)
                    {
                        request.Headers.TryAddWithoutValidation(
                            activeHeaders[index].Key,
                            activeHeaders[index].Value);
                    }

                    using (var response = activeClient.SendAsync(request).GetAwaiter().GetResult())
                    {
                        if ((signal & OtlpProtobuf.ProtobufFlag) != 0)
                        {
                            var status = (int)response.StatusCode;
                            if (status != 200)
                            {
                                return status == 429 || status == 502 || status == 503 || status == 504
                                    ? NativeCoreFfi.ErrState : 1;
                            }
                            if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "application/x-protobuf", StringComparison.OrdinalIgnoreCase))
                                return NativeCoreFfi.ErrState;
                            var responseBody = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                            var result = OtlpProtobuf.ValidateResponse(signal, responseBody);
                            if (result < 0) return NativeCoreFfi.ErrState;
                            // A partial success is final: retrying duplicates accepted records.
                            return result;
                        }
                        if (!response.IsSuccessStatusCode)
                        {
                            return NativeCoreFfi.ErrState;
                        }
                    }
                }

                return NativeCoreFfi.Ok;
            }
            catch
            {
                return NativeCoreFfi.ErrState;
            }
        }
    }
}
