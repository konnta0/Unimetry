using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// Soft probe and lifecycle helpers for the optional native core (Phase 6).
    /// The shipping hot path stays managed until native is explicitly selected and quality gates pass.
    /// P/Invoke failures (missing library or entry point) are treated as "unavailable", never as a crash.
    /// </summary>
    internal static class NativeCoreHost
    {
        private const string DllName = "unimetry_core";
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
                    var code = unimetry_init();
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

        /// <summary>Stops the native core if this process initialized it.</summary>
        internal static void Shutdown()
        {
            lock (Gate)
            {
                if (!initialized)
                {
                    return;
                }

                try
                {
                    unimetry_shutdown();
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
                var version = unimetry_abi_version();
                if (version == 0)
                {
                    available = false;
                    lastReason = "unimetry_abi_version returned 0";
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

#if UNITY_IOS && !UNITY_EDITOR
        private const string ResolvedDll = "__Internal";
#else
        private const string ResolvedDll = DllName;
#endif

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint unimetry_abi_version();

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl)]
        private static extern int unimetry_init();

        [DllImport(ResolvedDll, CallingConvention = CallingConvention.Cdecl)]
        private static extern int unimetry_shutdown();
    }
}
