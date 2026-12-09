namespace Nova.Engine;

/// <summary>Where Nova keeps things. Set NOVA_HOME to keep everything somewhere else.</summary>
public static class AppPaths
{
    private static string? Override => Environment.GetEnvironmentVariable("NOVA_HOME") is { Length: > 0 } h ? h : null;

    /// <summary>True for a test or trial copy kept apart with NOVA_HOME, which must not change the real computer.</summary>
    public static bool KeptApart => Override is not null;

    public static string Data => Override is { } home
        ? Path.Combine(home, "data")
        // On a Mac, .NET's ApplicationData is ~/.config; Mac apps keep theirs in ~/Library/Application Support.
        : Path.Combine(Environment.GetFolderPath(OperatingSystem.IsMacOS()
            ? Environment.SpecialFolder.LocalApplicationData
            : Environment.SpecialFolder.ApplicationData), "HyperNova");

    // Models are large and replaceable, so they live outside the roaming profile.
    // NOVA_MODELS lets test runs share one download.
    public static string Models => Environment.GetEnvironmentVariable("NOVA_MODELS") is { Length: > 0 } m
        ? m
        : Override is { } home
            ? Path.Combine(home, "models")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HyperNova", "models");

    public static string Log => Path.Combine(Data, "nova.log");
}

/// <summary>A small local log. It never records what was said.</summary>
public static class Log
{
    private static readonly Lock Gate = new();

    public static void Info(string message) => Write("info", message);

    public static void Error(string message, Exception? e = null) =>
        // Not e.Message: its words come from Windows or a library, and could quote what was being typed.
        Write("error", e is null ? message : $"{message}: {e.GetType().Name} 0x{e.HResult:X8} in {e.TargetSite?.DeclaringType?.Name}.{e.TargetSite?.Name}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.Data);
                var file = new FileInfo(AppPaths.Log);
                if (file.Exists && file.Length > 1_000_000) file.MoveTo(AppPaths.Log + ".old", overwrite: true);
                File.AppendAllText(AppPaths.Log, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {message}{Environment.NewLine}");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Logging must never take the app down.
        }
    }
}
