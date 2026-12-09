using System.Runtime.InteropServices;

namespace Nova.Mac;

/// <summary>Just enough of the Objective-C runtime to talk to AppKit and AVFoundation.</summary>
internal static class ObjC
{
    private const string Lib = "/usr/lib/libobjc.A.dylib";

    internal static nint Class(string name) => objc_getClass(name);
    internal static nint Sel(string name) => sel_registerName(name);
    internal static nint Text(string s) => SendText(Class("NSString"), Sel("stringWithUTF8String:"), s);

    [DllImport(Lib)] private static extern nint objc_getClass([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(Lib)] private static extern nint sel_registerName([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] internal static extern nint Send(nint self, nint sel);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] internal static extern nint Send(nint self, nint sel, nint a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] internal static extern nint Send(nint self, nint sel, long a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] internal static extern nint Send(nint self, nint sel, double a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] internal static extern nint Send(nint self, nint sel, byte a);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] internal static extern nint Send(nint self, nint sel, nint a, nint b);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] internal static extern nint Send(nint self, nint sel, nint a, nint b, byte c);
    [DllImport(Lib, EntryPoint = "objc_msgSend")] internal static extern nint Send(nint self, nint sel, nint a, nint b, nint c);

    [DllImport(Lib, EntryPoint = "objc_msgSend")]
    private static extern nint SendText(nint self, nint sel, [MarshalAs(UnmanagedType.LPUTF8Str)] string s);
}
