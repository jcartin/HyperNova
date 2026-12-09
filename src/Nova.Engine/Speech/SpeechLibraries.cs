using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Nova.Engine.Speech;

/// <summary>
/// Makes sure the speech engine runs on the onnxruntime.dll that comes with Nova.
/// <para>
/// The speech library asks Windows for "onnxruntime.dll" by name, and Windows 11 keeps its own,
/// much older copy of that file in System32. When Windows hands the speech library that copy, the
/// two do not fit and the program closes with an access violation inside the first load. Loading
/// Nova's copy first, by its full path, makes every later request by name get Nova's copy, and
/// checking where it came from means a wrong one is reported instead of crashing.
/// </para>
/// </summary>
public static class SpeechLibraries
{
    private const string Name = "onnxruntime.dll";

    private static readonly Lock Gate = new();
    private static bool _ready;

    /// <summary>
    /// Loads Nova's own copy, trying again while Windows is still checking it. Throws, rather than
    /// letting the speech engine go on, if it cannot be loaded or another copy is already in use.
    /// </summary>
    public static void Ensure(TimeSpan patience)
    {
        // Only Windows has an older copy of its own to get confused with.
        if (!OperatingSystem.IsWindows()) return;

        lock (Gate)
        {
            if (_ready) return;

            var ours = Find() ?? throw new FileNotFoundException($"Nova's own {Name} could not be found.");
            var clock = Stopwatch.StartNew();
            var waited = false;
            while (true)
            {
                // Something else got there first: the speech engine would be given that one.
                if (LoadedFrom() is { } existing && !SamePlace(existing, ours))
                    throw new InvalidOperationException($"A different {Name} is already in use by this program.");

                try
                {
                    NativeLibrary.Load(ours);
                    if (LoadedFrom() is not { } now || !SamePlace(now, ours))
                        throw new InvalidOperationException($"A different {Name} is in use by this program.");

                    _ready = true;
                    Log.Info(waited
                        ? $"Speech library ready after {clock.ElapsedMilliseconds} ms of waiting for Windows"
                        : "Speech library ready");
                    return;
                }
                catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or IOException)
                {
                    // Not loadable yet: most likely still being checked by Windows.
                    if (!waited) Log.Info($"Waiting to load the speech library ({e.GetType().Name})");
                    waited = true;
                    if (clock.Elapsed > patience)
                        throw new IOException("The speech library is still being checked by Windows. Try again in a minute.", e);
                }

                Thread.Sleep(250);
            }
        }
    }

    // Nova's copy sits with the libraries the program unpacked for itself, or beside the program.
    private static string? Find()
    {
        var folders = new List<string>();
        if (AppContext.GetData("NATIVE_DLL_SEARCH_DIRECTORIES") is string listed)
            folders.AddRange(listed.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
        folders.Add(AppContext.BaseDirectory);

        return folders.Select(f => Path.Combine(f, Name)).FirstOrDefault(File.Exists);
    }

    // Where the copy already in this program, if any, was loaded from.
    private static string? LoadedFrom()
    {
        var module = GetModuleHandleW(Name);
        if (module == 0) return null;
        var path = new char[1024];
        var length = GetModuleFileNameW(module, path, path.Length);
        return length == 0 ? null : new string(path, 0, (int)length);
    }

    private static bool SamePlace(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandleW(string name);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetModuleFileNameW(nint module, [Out] char[] filename, int size);
}
