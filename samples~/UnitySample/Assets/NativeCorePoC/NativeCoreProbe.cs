using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Unimetry.NativeCore
{
    /// <summary>
    /// Entry points for the native-core proof of concept.
    /// The shipping Unimetry runtime does not call this type.
    /// </summary>
    public static unsafe class NativeCoreProbe
    {
        /// <summary>ABI expected by this binding.</summary>
        public const int AbiVersion = 3;

        /// <summary>The native call completed.</summary>
        public const int Ok = 0;

        /// <summary>The core is not initialized.</summary>
        public const int ErrState = -1;

        /// <summary>An argument was null, empty, or out of range.</summary>
        public const int ErrArgument = -2;

        /// <summary>The fixed instrument or span table is full.</summary>
        public const int ErrFull = -3;

        /// <summary>The native call panicked and the panic was contained.</summary>
        public const int ErrPanic = -4;

        /// <summary>
        /// Gets whether the Editor dylib built by <c>Native~/core/build.sh</c> is present.
        /// </summary>
        public static bool LibraryExists
        {
            get { return File.Exists(LibraryPath); }
        }

        /// <summary>Absolute path of the macOS Editor dylib.</summary>
        public static string LibraryPath
        {
            get { return Path.Combine(Application.dataPath, "Plugins/macOS/libunimetry_core.dylib"); }
        }

        /// <summary>Returns the native ABI version.</summary>
        public static uint Version()
        {
            return NativeMethods.unimetry_abi_version();
        }

        /// <summary>Empty call used to measure P/Invoke cost.</summary>
        public static int Nop()
        {
            return NativeMethods.unimetry_nop();
        }

        /// <summary>Initializes the native core. A second call is a no-op success.</summary>
        public static int Init()
        {
            return NativeMethods.unimetry_init();
        }

        /// <summary>Shuts the native core down. A second call is a no-op success.</summary>
        public static int Shutdown()
        {
            return NativeMethods.unimetry_shutdown();
        }

        /// <summary>Generation incremented once per transition from shut down to initialized.</summary>
        public static uint Generation()
        {
            return NativeMethods.unimetry_generation();
        }

        /// <summary>
        /// Copies <paramref name="name"/> as UTF-8 and registers a counter.
        /// The native side does not keep the managed pointer.
        /// </summary>
        /// <param name="name">Counter name.</param>
        /// <param name="id">Receives a non-zero id when the call succeeds.</param>
        /// <returns>A status code.</returns>
        public static int RegisterCounter(string name, out uint id)
        {
            return Register(name, NativeMethods.unimetry_counter_register, out id);
        }

        /// <summary>Adds a finite positive delta to a registered counter.</summary>
        /// <param name="id">Id from <see cref="RegisterCounter"/>.</param>
        /// <param name="delta">Finite positive amount.</param>
        /// <returns>A status code.</returns>
        public static int AddCounter(uint id, double delta)
        {
            return NativeMethods.unimetry_counter_add(id, delta);
        }

        /// <summary>Reads the current counter sum.</summary>
        /// <param name="id">Id from <see cref="RegisterCounter"/>.</param>
        /// <param name="value">Receives the sum when the call succeeds.</param>
        /// <returns>A status code.</returns>
        public static int ReadCounter(uint id, out double value)
        {
            var slot = 0d;
            int code;
            unsafe
            {
                code = NativeMethods.unimetry_counter_read(id, &slot);
            }

            value = slot;
            return code;
        }

        /// <summary>
        /// Copies <paramref name="name"/> as UTF-8 and registers a span name.
        /// The native side does not keep the managed pointer.
        /// </summary>
        /// <param name="name">Span name.</param>
        /// <param name="id">Receives a non-zero id when the call succeeds.</param>
        /// <returns>A status code.</returns>
        public static int RegisterSpan(string name, out uint id)
        {
            return Register(name, NativeMethods.unimetry_span_register, out id);
        }

        /// <summary>Starts a span and returns a handle. C# does not receive a span object.</summary>
        /// <param name="nameId">Id from <see cref="RegisterSpan"/>.</param>
        /// <param name="handle">Receives a non-zero handle when the call succeeds.</param>
        /// <returns>A status code.</returns>
        public static int BeginSpan(uint nameId, out ulong handle)
        {
            var slot = 0UL;
            int code;
            unsafe
            {
                code = NativeMethods.unimetry_span_begin(nameId, &slot);
            }

            handle = slot;
            return code;
        }

        /// <summary>Ends the span identified by <paramref name="handle"/>.</summary>
        /// <param name="handle">Handle from <see cref="BeginSpan"/>.</param>
        /// <returns>A status code.</returns>
        public static int EndSpan(ulong handle)
        {
            return NativeMethods.unimetry_span_end(handle);
        }

        /// <summary>
        /// Reads allocation counters for this native library since the process started.
        /// Unity's allocator is not included.
        /// </summary>
        /// <param name="count">Number of allocations.</param>
        /// <param name="bytes">Bytes requested.</param>
        /// <param name="freedCount">Number of frees.</param>
        /// <param name="freedBytes">Bytes returned.</param>
        public static void ReadAllocationCounters(
            out ulong count,
            out ulong bytes,
            out ulong freedCount,
            out ulong freedBytes)
        {
            count = NativeMethods.unimetry_alloc_count();
            bytes = NativeMethods.unimetry_alloc_bytes();
            freedCount = NativeMethods.unimetry_dealloc_count();
            freedBytes = NativeMethods.unimetry_dealloc_bytes();
        }

        private delegate int RegisterName(byte* name, int nameLength, uint* outId);

        private static int Register(string name, RegisterName register, out uint id)
        {
            id = 0;
            if (string.IsNullOrEmpty(name))
            {
                return ErrArgument;
            }

            var bytes = Encoding.UTF8.GetBytes(name);
            var slot = 0u;
            int code;
            unsafe
            {
                fixed (byte* pointer = bytes)
                {
                    code = register(pointer, bytes.Length, &slot);
                }
            }

            id = slot;
            return code;
        }
    }
}
