using System;
using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// Soft probe and lifecycle helpers for the optional native core (Phase 6).
    /// P/Invoke failures (missing library or entry point) are treated as "unavailable", never as a crash.
    /// </summary>
    internal static class NativeCoreHost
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
