using System.Runtime.InteropServices;
using static Nova.Mac.ObjC;

namespace Nova.Mac;

/// <summary>
/// A menu bar icon that shows what Nova is doing, with one item: Stop Nova.
/// Hovering over it says the same in words.
/// </summary>
internal static class MenuBar
{
    public enum State { Idle, Listening, Working, Problem }

    // Per state: SF Symbol, NSColor class method (null: the menu bar's own colour), and hover text.
    private static readonly (string Symbol, string? Color, string Tip)[] Looks =
    [
        ("waveform", null, "Nova is ready. Hold Right Option to talk."),
        ("mic.fill", "systemRedColor", "Listening…"),
        ("ellipsis.circle.fill", "systemOrangeColor", "Turning speech into text…"),
        ("exclamationmark.triangle.fill", "systemYellowColor", "Something is wrong."),
    ];

    private static readonly nint[] Images = new nint[Looks.Length];
    private static nint _button;

    /// <summary>Runs the app on the main thread until Stop Nova is chosen, which exits the process.</summary>
    /// <param name="problem">If not null, start in <see cref="State.Problem"/> with this as the hover text.</param>
    public static void Run(string? problem)
    {
        NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit");
        var app = Send(Class("NSApplication"), Sel("sharedApplication"));
        Send(app, Sel("setActivationPolicy:"), 1L); // accessory: menu bar only, no Dock icon

        var item = Send(Send(Class("NSStatusBar"), Sel("systemStatusBar")), Sel("statusItemWithLength:"), -1.0);
        Send(item, Sel("retain")); // the icon disappears if the item is ever released

        for (var i = 0; i < Looks.Length; i++)
        {
            var (symbol, color, _) = Looks[i];
            var image = Send(Class("NSImage"), Sel("imageWithSystemSymbolName:accessibilityDescription:"),
                Text(symbol), Text("Nova"));
            if (color is null) Send(image, Sel("setTemplate:"), (byte)1); // follows the menu bar's light or dark look
            else
            {
                var tint = Send(Class("NSImageSymbolConfiguration"), Sel("configurationWithHierarchicalColor:"),
                    Send(Class("NSColor"), Sel(color)));
                image = Send(image, Sel("imageWithSymbolConfiguration:"), tint);
            }

            Images[i] = Send(image, Sel("retain"));
        }

        _button = Send(item, Sel("button"));

        var menu = Send(Send(Class("NSMenu"), Sel("alloc")), Sel("init"));
        var stop = Send(menu, Sel("addItemWithTitle:action:keyEquivalent:"), Text("Stop Nova"), Sel("terminate:"), Text(""));
        Send(stop, Sel("setTarget:"), app);
        Send(item, Sel("setMenu:"), menu);

        Show(problem is null ? State.Idle : State.Problem, problem);
        Send(app, Sel("run"));
    }

    /// <summary>Changes the icon. Safe from any thread; does nothing before <see cref="Run"/>.</summary>
    public static void Show(State state, string? tip = null)
    {
        if (_button == 0) return;
        // AppKit may only be touched on the main thread, so both changes are queued there, in order.
        var onMain = Sel("performSelectorOnMainThread:withObject:waitUntilDone:");
        Send(_button, onMain, Sel("setImage:"), Images[(int)state], (byte)0);
        Send(_button, onMain, Sel("setToolTip:"), Text(tip ?? Looks[(int)state].Tip), (byte)0);
    }
}
