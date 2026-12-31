using System;
using System.Runtime.InteropServices;

namespace RePlays.Recorders {
    // the "stop" signal of an output, with the code that says why it ended. libobs-sharp declares the data of a signal by
    // value, and libobs gives a pointer to it
    static class OutputStopSignal {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void Callback(IntPtr param, IntPtr calldata);

        [DllImport("obs", CallingConvention = CallingConvention.Cdecl)]
        static extern void signal_handler_connect(IntPtr handler, [MarshalAs(UnmanagedType.LPUTF8Str)] string signal, Callback callback, IntPtr data);

        [DllImport("obs", CallingConvention = CallingConvention.Cdecl)]
        static extern void signal_handler_disconnect(IntPtr handler, [MarshalAs(UnmanagedType.LPUTF8Str)] string signal, Callback callback, IntPtr data);

        // the integers of a signal are always kept as 64 bits
        [DllImport("obs", CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool calldata_get_data(IntPtr calldata, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, out long value, UIntPtr size);

        public static void Connect(IntPtr handler, Callback callback) => signal_handler_connect(handler, "stop", callback, IntPtr.Zero);

        public static void Disconnect(IntPtr handler, Callback callback) => signal_handler_disconnect(handler, "stop", callback, IntPtr.Zero);

        public static long CodeOf(IntPtr calldata) => calldata_get_data(calldata, "code", out long code, sizeof(long)) ? code : 0;
    }
}
