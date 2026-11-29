using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace LouisAgent.Acp.IntegrationTests;

/// <summary>
/// Ctrl+Break, sent to a child on Windows: the stop a console host takes there, which .NET names SIGQUIT. Windows has
/// no SIGTERM one process can send another, and Ctrl+Break is the one console signal that can be aimed at a single
/// process group, so the child is started in a group of its own and the signal is sent to that group alone.
/// </summary>
/// <seealso href="https://learn.microsoft.com/windows/console/generateconsolectrlevent">GenerateConsoleCtrlEvent</seealso>
/// <seealso href="https://learn.microsoft.com/dotnet/api/system.diagnostics.processstartinfo.createnewprocessgroup">ProcessStartInfo.CreateNewProcessGroup</seealso>
[SupportedOSPlatform("windows")]
internal static class ConsoleBreak
{
    /// <summary>Windows' number for the Ctrl+Break event.</summary>
    private const uint CtrlBreakEvent = 1;

    /// <summary>
    /// Sends Ctrl+Break to the process group the child leads; false when Windows refused, as it does when the two
    /// share no console.
    /// </summary>
    public static bool TrySend(int processGroup) => GenerateConsoleCtrlEvent(CtrlBreakEvent, (uint)processGroup);

    /// <summary>Windows' own call, in kernel32.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GenerateConsoleCtrlEvent(uint dwCtrlEvent, uint dwProcessGroupId);
}
