using System.Diagnostics;

namespace BPDeliveryHUD;

internal static class PioneerWindowHelper
{
    /// <summary>
    /// Returns true when the given foreground HWND belongs to PioneerRx.
    /// Checks both window title (reliable) and process name (best-effort).
    /// </summary>
    public static bool IsPioneerForeground(IntPtr hwnd, IReadOnlyList<string> processNames, IReadOnlyList<string> titleFragments)
    {
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        // Primary: window title contains any of the configured fragments.
        var title = NativeMethods.GetWindowTitle(hwnd);
        if (!string.IsNullOrEmpty(title))
        {
            foreach (var fragment in titleFragments)
            {
                if (title.Contains(fragment, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        // Fallback: foreground process name matches.
        if (processNames.Count > 0)
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out var processId);
            if (processId != 0)
            {
                try
                {
                    using var process = Process.GetProcessById((int)processId);
                    var name = process.ProcessName;
                    foreach (var candidate in processNames)
                    {
                        if (name.Equals(candidate, StringComparison.OrdinalIgnoreCase) ||
                            name.Contains(candidate, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
                catch
                {
                    // Access denied or process exited — ignore.
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Searches all running processes for a PioneerRx main window handle.
    /// Used to populate the cached HWND before it has been the foreground window.
    /// </summary>
    public static IntPtr FindPioneerWindowHandle(IReadOnlyList<string> processNames)
    {
        foreach (var name in processNames)
        {
            var procs = Process.GetProcessesByName(name);
            foreach (var p in procs)
            {
                try
                {
                    if (p.MainWindowHandle != IntPtr.Zero)
                    {
                        return p.MainWindowHandle;
                    }
                }
                finally
                {
                    p.Dispose();
                }
            }
        }

        return IntPtr.Zero;
    }
}
