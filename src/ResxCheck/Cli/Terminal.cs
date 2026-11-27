using System.Runtime.InteropServices;

namespace ResxCheck.Cli;

internal static class Terminal
{
    private const int StdOutputHandle = -11;
    private const uint EnableVirtualTerminalProcessing = 0x0004;

    /// <summary>True when stdout is an interactive terminal that will render ANSI colors and NO_COLOR is not set.</summary>
    public static bool ColorByDefault()
    {
        if (Console.IsOutputRedirected || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR")))
        {
            return false;
        }

        return OperatingSystem.IsWindows()
            ? EnableWindowsColor()
            : Environment.GetEnvironmentVariable("TERM") != "dumb";
    }

    /// <summary>Asks the Windows console to interpret ANSI escape sequences. False when it cannot.</summary>
    public static bool EnableWindowsColor()
    {
        if (!OperatingSystem.IsWindows())
        {
            return true;
        }

        var handle = GetStdHandle(StdOutputHandle);
        if (!GetConsoleMode(handle, out var mode))
        {
            return false;
        }

        return (mode & EnableVirtualTerminalProcessing) != 0 || SetConsoleMode(handle, mode | EnableVirtualTerminalProcessing);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GetStdHandle(int handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(nint handle, out uint mode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(nint handle, uint mode);
}
