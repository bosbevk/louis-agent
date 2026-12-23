using System.Runtime.InteropServices;

namespace LouisAgent.Cli.Screens.Rich;

/// <summary>
/// How the Windows console treats what is written to it, kept so it can be put back. Elsewhere there is no such mode,
/// and with no console there is none either, so then it does nothing.
/// </summary>
/// <seealso href="https://learn.microsoft.com/windows/console/setconsolemode">Microsoft: SetConsoleMode</seealso>
internal sealed class ConsoleMode : IDisposable
{
    /// <summary>The number Windows knows a program's standard output by.</summary>
    private const int StandardOutput = -11;

    /// <summary>Colour codes are obeyed, not shown.</summary>
    private const uint ObeysCodes = 0x0004;

    /// <summary>A line feed only goes down, and stays in the column it was in.</summary>
    private const uint StaysInColumn = 0x0008;

    /// <summary>The console's screen.</summary>
    private readonly nint _screen;

    /// <summary>The mode it was in; none when there is no console to ask.</summary>
    private readonly uint? _before;

    /// <summary>Asks for the mode, where there is a console to ask.</summary>
    private ConsoleMode()
    {
        if (!OperatingSystem.IsWindows()) return;

        _screen = FindStandardHandle(StandardOutput);
        if (ReadMode(_screen, out uint mode)) _before = mode;
    }

    /// <summary>Remembers the mode the console is in now.</summary>
    public static ConsoleMode Keep() => new();

    /// <summary>The mode with colour codes obeyed and every new line starting at the left edge.</summary>
    public static uint AddCodes(uint mode) => (mode | ObeysCodes) & ~StaysInColumn;

    /// <summary>Lets the console obey colour codes until it is put back.</summary>
    public void ObeyCodes()
    {
        if (_before is { } mode) _ = SetMode(_screen, AddCodes(mode));
    }

    /// <summary>Puts the mode back.</summary>
    public void Dispose()
    {
        // A console that is gone needs nothing put back, so the answer isn't looked at.
        if (_before is { } mode) _ = SetMode(_screen, mode);
    }

    /// <summary>Windows' <c>GetStdHandle</c>.</summary>
    [DllImport("kernel32.dll", EntryPoint = "GetStdHandle")]
    private static extern nint FindStandardHandle(int number);

    /// <summary>Windows' <c>GetConsoleMode</c>, which fails for a file or a pipe.</summary>
    [DllImport("kernel32.dll", EntryPoint = "GetConsoleMode")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadMode(nint screen, out uint mode);

    /// <summary>Windows' <c>SetConsoleMode</c>.</summary>
    [DllImport("kernel32.dll", EntryPoint = "SetConsoleMode")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetMode(nint screen, uint mode);
}
