using System.Diagnostics;

namespace Nova.Mac;

internal static class Settings
{
    /// <summary>Opens a page of System Settings → Privacy &amp; Security, such as Privacy_Accessibility.</summary>
    public static void Open(string page) =>
        Process.Start("/usr/bin/open", "x-apple.systempreferences:com.apple.preference.security?" + page)?.Dispose();
}
