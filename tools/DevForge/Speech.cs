using System;
using System.Runtime.InteropServices;

namespace DevForge
{
    /// <summary>
    /// prism.dll 的精簡封裝：開發工坊跟遊戲共用同一套 NVDA 單通道朗讀。
    /// 失敗時靜默降級，工坊照樣能用（NVDA 本來就會念原生控制項）。
    /// </summary>
    public static class Speech
    {
        private const string PrismLibrary = "prism.dll";

        // prism.h: PRISM_ERROR_ALREADY_INITIALIZED = 15
        private const int PrismAlreadyInitialized = 15;

        [StructLayout(LayoutKind.Sequential)]
        private struct PrismConfig
        {
            public byte version;
            public IntPtr registry;
            public IntPtr availabilityCallback;
            public IntPtr availabilityUserdata;
            public uint availabilityPollIntervalMs;
            public uint availabilityDebounceSamples;
            public uint availabilityBackoffMaxMs;
            public byte availabilityAutoPowerManage;
            public IntPtr availabilityBaselineCallback;
        }

        [DllImport(PrismLibrary, CallingConvention = CallingConvention.Cdecl)]
        private static extern PrismConfig prism_config_init();

        [DllImport(PrismLibrary, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr prism_init(ref PrismConfig cfg);

        [DllImport(PrismLibrary, CallingConvention = CallingConvention.Cdecl)]
        private static extern void prism_shutdown(IntPtr ctx);

        [DllImport(PrismLibrary, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr prism_registry_create_best(IntPtr ctx);

        [DllImport(PrismLibrary, CallingConvention = CallingConvention.Cdecl)]
        private static extern int prism_backend_initialize(IntPtr backend);

        [DllImport(PrismLibrary, CallingConvention = CallingConvention.Cdecl)]
        private static extern int prism_backend_speak(
            IntPtr backend,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string text,
            [MarshalAs(UnmanagedType.I1)] bool interrupt);

        [DllImport(PrismLibrary, CallingConvention = CallingConvention.Cdecl)]
        private static extern int prism_backend_stop(IntPtr backend);

        [DllImport(PrismLibrary, CallingConvention = CallingConvention.Cdecl)]
        private static extern void prism_backend_free(IntPtr backend);

        private static readonly object Sync = new object();
        private static IntPtr _context = IntPtr.Zero;
        private static IntPtr _backend = IntPtr.Zero;

        public static bool IsInitialized
        {
            get
            {
                lock (Sync)
                {
                    return _context != IntPtr.Zero && _backend != IntPtr.Zero;
                }
            }
        }

        public static void Initialize()
        {
            lock (Sync)
            {
                if (_context != IntPtr.Zero)
                {
                    return;
                }

                try
                {
                    PrismConfig config = prism_config_init();
                    _context = prism_init(ref config);
                    if (_context == IntPtr.Zero)
                    {
                        return;
                    }

                    _backend = prism_registry_create_best(_context);
                    if (_backend == IntPtr.Zero)
                    {
                        prism_shutdown(_context);
                        _context = IntPtr.Zero;
                        return;
                    }

                    int initResult = prism_backend_initialize(_backend);
                    if (initResult != 0 && initResult != PrismAlreadyInitialized)
                    {
                        prism_backend_free(_backend);
                        _backend = IntPtr.Zero;
                        prism_shutdown(_context);
                        _context = IntPtr.Zero;
                    }
                }
                catch (DllNotFoundException)
                {
                    Reset();
                }
                catch (EntryPointNotFoundException)
                {
                    Reset();
                }
                catch (BadImageFormatException)
                {
                    Reset();
                }
            }
        }

        public static void Speak(string text, bool interrupt = true)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            lock (Sync)
            {
                if (_backend == IntPtr.Zero)
                {
                    return;
                }

                try
                {
                    prism_backend_speak(_backend, text, interrupt);
                }
                catch (DllNotFoundException)
                {
                }
                catch (EntryPointNotFoundException)
                {
                }
            }
        }

        public static void Stop()
        {
            lock (Sync)
            {
                if (_backend == IntPtr.Zero)
                {
                    return;
                }

                try
                {
                    prism_backend_stop(_backend);
                }
                catch (DllNotFoundException)
                {
                }
                catch (EntryPointNotFoundException)
                {
                }
            }
        }

        public static void Shutdown()
        {
            lock (Sync)
            {
                if (_backend != IntPtr.Zero)
                {
                    try
                    {
                        prism_backend_stop(_backend);
                    }
                    catch (DllNotFoundException)
                    {
                    }
                    catch (EntryPointNotFoundException)
                    {
                    }
                    finally
                    {
                        prism_backend_free(_backend);
                        _backend = IntPtr.Zero;
                    }
                }

                if (_context != IntPtr.Zero)
                {
                    prism_shutdown(_context);
                    _context = IntPtr.Zero;
                }
            }
        }

        private static void Reset()
        {
            _backend = IntPtr.Zero;
            if (_context != IntPtr.Zero)
            {
                try
                {
                    prism_shutdown(_context);
                }
                catch (DllNotFoundException)
                {
                }
                catch (EntryPointNotFoundException)
                {
                }
                finally
                {
                    _context = IntPtr.Zero;
                }
            }
        }
    }
}
