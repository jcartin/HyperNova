using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Nova.Mac;

/// <summary>The hold-to-talk key, and typing into whatever app is in front.</summary>
internal static unsafe class Keyboard
{
    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    // ponytail: Right Option is fixed; make it a setting once there is a settings screen.
    private const long RightOption = 61;
    private const ulong RightOptionHeld = 0x40; // NX_DEVICERALTKEYMASK
    private const ulong CommandFlag = 0x100000;
    private const ushort VKey = 9;
    private const uint KeyDown = 10, FlagsChanged = 12;
    private const long ShortestHold = 250; // ms; a quick tap of Option is not dictation
    private const int PasteThreshold = 160;

    private static nint _tap;
    private static long _heldSince = -1;
    private static Action _down = null!, _up = null!, _cancel = null!;

    /// <summary>What macOS has not allowed yet, said for a person, or null when all is allowed.</summary>
    public static string? Missing { get; private set; }

    /// <summary>
    /// Calls <paramref name="down"/> when the key goes down, then <paramref name="up"/> when it is let
    /// go, or <paramref name="cancel"/> if it was only tapped or another key was pressed with it.
    /// The callbacks must return quickly. Returns at once; the main thread must then run its run loop.
    /// Without Accessibility it opens that page of System Settings, waits for the switch, then calls
    /// <paramref name="ready"/>; no restart is needed.
    /// </summary>
    public static void Listen(Action down, Action up, Action cancel, Action ready)
    {
        (_down, _up, _cancel) = (down, up, cancel);

        if (!AXIsProcessTrusted())
        {
            Missing = "Nova needs Accessibility to hear the key and type: switch Nova on under System Settings → " +
                      "Privacy & Security → Accessibility.";
            Console.WriteLine(Missing);
            CGRequestPostEventAccess(); // puts Nova in the list, so the user only has to flip its switch
            Settings.Open("Privacy_Accessibility");
        }

        new Thread(() =>
        {
            while (!AXIsProcessTrusted()) Thread.Sleep(2000);
            Start();
            Missing = null;
            Console.WriteLine("Accessibility is on.");
            ready();
        }) { IsBackground = true, Name = "Wait for Accessibility" }.Start();
    }

    private static void Start()
    {
        // Not listen-only: an active tap needs only Accessibility, a listen-only one Input Monitoring as well.
        // It still passes every event through untouched.
        const ulong mask = 1UL << (int)KeyDown | 1UL << (int)FlagsChanged;
        _tap = CGEventTapCreate(1 /* session */, 0 /* head */, 0 /* default */, mask, &OnEvent, 0);
        if (_tap == 0) throw new InvalidOperationException("macOS would not let Nova see the keyboard.");

        var source = CFMachPortCreateRunLoopSource(0, _tap, 0);
        var modes = Marshal.ReadIntPtr(NativeLibrary.GetExport(NativeLibrary.Load(CoreFoundation), "kCFRunLoopCommonModes"));
        CFRunLoopAddSource(CFRunLoopGetMain(), source, modes); // events arrive on the main thread
        CGEventTapEnable(_tap, 1);
    }

    [UnmanagedCallersOnly]
    private static nint OnEvent(nint proxy, uint type, nint e, nint user)
    {
        // macOS switches a tap off if it is ever slow, or during secure input; switch it back on.
        if (type >= 0xFFFFFFFE)
        {
            CGEventTapEnable(_tap, 1);
            return e;
        }

        if (type == FlagsChanged && CGEventGetIntegerValueField(e, 9 /* key code */) == RightOption)
        {
            var held = (CGEventGetFlags(e) & RightOptionHeld) != 0;
            if (held && _heldSince < 0)
            {
                _heldSince = Environment.TickCount64;
                _down();
            }
            else if (!held && _heldSince >= 0)
            {
                var long_ = Environment.TickCount64 - _heldSince >= ShortestHold;
                _heldSince = -1;
                (long_ ? _up : _cancel)();
            }
        }
        else if (type == KeyDown && _heldSince >= 0)
        {
            // Option with another key is a character or a shortcut, not dictation.
            _heldSince = -1;
            _cancel();
        }

        return e;
    }

    /// <summary>
    /// Short text is typed; long or multi-line text is pasted, which is faster and never presses Return.
    /// </summary>
    public static void Type(string text)
    {
        // Without this macOS drops the key presses without a word.
        if (!AXIsProcessTrusted())
            throw new InvalidOperationException(
                "macOS has not allowed Nova to type. Switch it on under System Settings → Privacy & Security → Accessibility.");

        if (text.Contains('\n') || text.Length > PasteThreshold)
        {
            Paste(text);
            return;
        }

        // macOS takes at most 20 characters per key event.
        for (var i = 0; i < text.Length;)
        {
            var n = Math.Min(20, text.Length - i);
            if (i + n < text.Length && char.IsHighSurrogate(text[i + n - 1])) n--; // keep emoji whole
            fixed (char* chars = text.AsSpan(i, n)) Press(0, 0, chars, n);
            i += n;
        }
    }

    // ponytail: only text on the clipboard is put back; an image there is lost. Use NSPasteboard
    // once the app has a native side.
    private static void Paste(string text)
    {
        var previous = Clipboard("pbpaste", null);
        Clipboard("pbcopy", text);
        Press(VKey, CommandFlag, null, 0);
        Thread.Sleep(350); // let the app read the clipboard before it is put back
        Clipboard("pbcopy", previous);
    }

    private static void Press(ushort key, ulong flags, char* text, int length)
    {
        foreach (var down in (byte[])[1, 0])
        {
            var e = CGEventCreateKeyboardEvent(0, key, down);
            CGEventSetFlags(e, flags); // not the Option key still settling from the hold
            if (length > 0) CGEventKeyboardSetUnicodeString(e, (nuint)length, text);
            CGEventPost(0 /* HID */, e);
            CFRelease(e);
        }

        Thread.Sleep(3); // some apps drop events that arrive all at once
    }

    private static string Clipboard(string tool, string? input)
    {
        var start = new ProcessStartInfo("/usr/bin/" + tool)
        {
            RedirectStandardInput = input is not null,
            RedirectStandardOutput = input is null,
            StandardInputEncoding = input is null ? null : new UTF8Encoding(false),
            StandardOutputEncoding = input is null ? Encoding.UTF8 : null,
        };
        start.Environment["LANG"] = "en_US.UTF-8"; // otherwise pbcopy mangles anything beyond ASCII
        using var process = Process.Start(start)!;
        var output = "";
        if (input is null) output = process.StandardOutput.ReadToEnd();
        else
        {
            process.StandardInput.Write(input);
            process.StandardInput.Close();
        }

        process.WaitForExit();
        return output;
    }

    [DllImport(CoreGraphics)]
    private static extern nint CGEventTapCreate(uint tap, uint place, uint options, ulong events,
        delegate* unmanaged<nint, uint, nint, nint, nint> callback, nint userInfo);

    [DllImport(CoreGraphics)] private static extern void CGEventTapEnable(nint tap, byte enable);
    [DllImport(CoreGraphics)] private static extern long CGEventGetIntegerValueField(nint e, uint field);
    [DllImport(CoreGraphics)] private static extern ulong CGEventGetFlags(nint e);
    [DllImport(CoreGraphics)] private static extern void CGEventSetFlags(nint e, ulong flags);
    [DllImport(CoreGraphics)] private static extern nint CGEventCreateKeyboardEvent(nint source, ushort key, byte down);
    [DllImport(CoreGraphics)] private static extern void CGEventKeyboardSetUnicodeString(nint e, nuint length, char* text);
    [DllImport(CoreGraphics)] private static extern void CGEventPost(uint tap, nint e);
    [DllImport(CoreGraphics)] private static extern byte CGRequestPostEventAccess();

    [DllImport("/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool AXIsProcessTrusted(); // unlike the CG checks, sees a switch flipped while running
    [DllImport(CoreFoundation)] private static extern nint CFMachPortCreateRunLoopSource(nint allocator, nint port, nint order);
    [DllImport(CoreFoundation)] private static extern nint CFRunLoopGetMain();
    [DllImport(CoreFoundation)] private static extern void CFRunLoopAddSource(nint loop, nint source, nint mode);
    [DllImport(CoreFoundation)] private static extern void CFRelease(nint o);
}
