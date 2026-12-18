using System;
using System.Text;
using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// Soft probe and lifecycle helpers for the optional native core (Phase 6).
    /// P/Invoke failures (missing library or entry point) are treated as "unavailable", never as a crash.
    /// </summary>
    internal static unsafe class NativeCoreHost
    {
        private static readonly object Gate = new object();
        private static bool probed;
        private static bool available;
        private static bool initialized;
        private static string lastReason = "not probed";

        /// <summary>Last probe or init failure reason for diagnostics.</summary>
        internal static string LastReason
        {
            get
            {
                lock (Gate)
                {
                    return lastReason;
                }
            }
        }

        /// <summary>Whether the native library answered an ABI probe in this process.</summary>
        internal static bool IsAvailable
        {
            get
            {
                lock (Gate)
                {
                    EnsureProbed();
                    return available;
                }
            }
        }

        /// <summary>Whether <see cref="TryInitialize"/> succeeded and shutdown has not run.</summary>
        internal static bool IsInitialized
        {
            get
            {
                lock (Gate)
                {
                    return initialized;
                }
            }
        }

        /// <summary>
        /// Attempts to load the native library and call <c>unimetry_init</c>.
        /// Returns false when the library is missing, ABI probe fails, or init returns non-zero.
        /// </summary>
        /// <param name="reason">Human-readable failure or success note.</param>
        /// <returns>True when the native core is running.</returns>
        internal static bool TryInitialize(out string reason)
        {
            lock (Gate)
            {
                EnsureProbed();
                if (!available)
                {
                    reason = lastReason;
                    return false;
                }

                if (initialized)
                {
                    reason = "already initialized";
                    return true;
                }

                try
                {
                    var code = NativeCoreFfi.unimetry_init();
                    if (code != 0)
                    {
                        lastReason = "unimetry_init returned " + code;
                        reason = lastReason;
                        return false;
                    }

                    initialized = true;
                    lastReason = "ok";
                    reason = lastReason;
                    return true;
                }
                catch (DllNotFoundException exception)
                {
                    available = false;
                    lastReason = exception.GetType().Name + ": " + exception.Message;
                    reason = lastReason;
                    return false;
                }
                catch (EntryPointNotFoundException exception)
                {
                    available = false;
                    lastReason = exception.GetType().Name + ": " + exception.Message;
                    reason = lastReason;
                    return false;
                }
            }
        }

        /// <summary>Stops export (if started) and the native core if this process initialized it.</summary>
        internal static void Shutdown()
        {
            NativeExportTransport.Stop();
            NativeRecordBridge.Deactivate();
            lock (Gate)
            {
                if (!initialized)
                {
                    return;
                }

                try
                {
                    NativeCoreFfi.unimetry_shutdown();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[Unimetry] native shutdown failed: " + exception.Message);
                }
                finally
                {
                    initialized = false;
                }
            }
        }

        /// <summary>
        /// Copies the managed resource snapshot into Native Core for OTLP encode.
        /// No-ops when the core is not initialized. Truncates to
        /// <see cref="NativeCoreFfi.MaxResourceAttributes"/>.
        /// </summary>
        internal static bool TrySetResourceAttributes(ResourceSnapshot snapshot, out string reason)
        {
            lock (Gate)
            {
                if (!initialized)
                {
                    reason = "native core not initialized";
                    return false;
                }

                try
                {
                    PushResourceAttributes(snapshot);
                    reason = "ok";
                    return true;
                }
                catch (Exception exception)
                {
                    reason = exception.GetType().Name + ": " + exception.Message;
                    return false;
                }
            }
        }

        private static void PushResourceAttributes(ResourceSnapshot snapshot)
        {
            var attributes = snapshot?.Attributes;
            var count = attributes == null ? 0 : attributes.Length;
            if (count > NativeCoreFfi.MaxResourceAttributes)
            {
                Debug.LogWarning(
                    "[Unimetry] Resource attribute count " + count +
                    " exceeds native max " + NativeCoreFfi.MaxResourceAttributes + "; truncating.");
                count = NativeCoreFfi.MaxResourceAttributes;
            }

            if (count == 0)
            {
                var emptyCode = NativeCoreFfi.unimetry_resource_set(null, 0);
                if (emptyCode != NativeCoreFfi.Ok)
                {
                    throw new InvalidOperationException("unimetry_resource_set returned " + emptyCode);
                }

                return;
            }

            var encoding = Encoding.UTF8;
            var needed = 0;
            for (var index = 0; index < count; index++)
            {
                var item = attributes[index];
                if (item == null || string.IsNullOrEmpty(item.Key))
                {
                    continue;
                }

                needed += encoding.GetMaxByteCount(item.Key.Length);
                needed += encoding.GetMaxByteCount(item.Value == null ? 0 : item.Value.Length);
            }

            var heap = needed == 0 ? Array.Empty<byte>() : new byte[needed];
            var attrs = stackalloc NativeCoreFfi.AttrRaw[count == 0 ? 1 : count];
            fixed (byte* basePointer = heap)
            {
                var used = 0;
                var valid = 0;
                for (var index = 0; index < count; index++)
                {
                    var item = attributes[index];
                    if (item == null || string.IsNullOrEmpty(item.Key))
                    {
                        continue;
                    }

                    var raw = new NativeCoreFfi.AttrRaw
                    {
                        Kind = 0,
                        Key = basePointer + used,
                    };
                    raw.KeyLen = (uint)EncodeUtf8(encoding, item.Key, basePointer + used);
                    used += (int)raw.KeyLen;
                    raw.Text = basePointer + used;
                    raw.TextLen = (uint)EncodeUtf8(encoding, item.Value, basePointer + used);
                    used += (int)raw.TextLen;
                    attrs[valid++] = raw;
                }

                var code = NativeCoreFfi.unimetry_resource_set(valid == 0 ? null : attrs, valid);
                if (code != NativeCoreFfi.Ok)
                {
                    throw new InvalidOperationException("unimetry_resource_set returned " + code);
                }
            }
        }

        /// <summary>
        /// Pushes one baggage key into Native Core. An empty <paramref name="value"/> removes the key.
        /// No-ops when the core is not initialized.
        /// </summary>
        internal static bool TrySetBaggage(string key, string value, out string reason)
        {
            lock (Gate)
            {
                EnsureProbed();
                if (!available)
                {
                    reason = lastReason;
                    return false;
                }

                if (string.IsNullOrEmpty(key))
                {
                    reason = "empty key";
                    return false;
                }

                try
                {
                    var encoding = Encoding.UTF8;
                    var keyBytes = encoding.GetBytes(key);
                    var valueBytes = string.IsNullOrEmpty(value) ? Array.Empty<byte>() : encoding.GetBytes(value);
                    fixed (byte* keyPtr = keyBytes)
                    fixed (byte* valuePtr = valueBytes)
                    {
                        var code = NativeCoreFfi.unimetry_baggage_set(
                            keyPtr,
                            keyBytes.Length,
                            valueBytes.Length == 0 ? null : valuePtr,
                            valueBytes.Length);
                        if (code == NativeCoreFfi.ErrState)
                        {
                            reason = "native core not initialized";
                            return false;
                        }

                        if (code != NativeCoreFfi.Ok)
                        {
                            reason = "unimetry_baggage_set returned " + code;
                            return false;
                        }
                    }

                    reason = "ok";
                    return true;
                }
                catch (Exception exception)
                {
                    reason = exception.GetType().Name + ": " + exception.Message;
                    return false;
                }
            }
        }

        private static int EncodeUtf8(Encoding encoding, string text, byte* destination)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            fixed (char* source = text)
            {
                return encoding.GetBytes(source, text.Length, destination, encoding.GetMaxByteCount(text.Length));
            }
        }

        private static void EnsureProbed()
        {
            if (probed)
            {
                return;
            }

            probed = true;
            try
            {
                var version = NativeCoreFfi.unimetry_abi_version();
                if (version != NativeCoreFfi.RequiredAbiVersion)
                {
                    available = false;
                    lastReason = "native ABI mismatch: expected " + NativeCoreFfi.RequiredAbiVersion + ", received " + version;
                    return;
                }

                available = true;
                lastReason = "abi=" + version;
            }
            catch (DllNotFoundException exception)
            {
                available = false;
                lastReason = exception.GetType().Name + ": " + exception.Message;
            }
            catch (EntryPointNotFoundException exception)
            {
                available = false;
                lastReason = exception.GetType().Name + ": " + exception.Message;
            }
        }
    }
}
