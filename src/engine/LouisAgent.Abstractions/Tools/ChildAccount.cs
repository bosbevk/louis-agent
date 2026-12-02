namespace LouisAgent.Abstractions.Tools;

/// <summary>
/// The user a child process runs as: the one <c>Agent:Scripts:RunAs</c> names for whatever the agent starts, or the
/// host's own, for a process the host starts for itself.
/// </summary>
/// <remarks>
/// Introduce Parameter Object. Every process start takes one, never by default, so a new call can't forget to drop
/// the agent's rights, and the host's own children say so where they start.
/// </remarks>
/// <param name="RunAs">The user's name; none runs it as the host's own user.</param>
/// <seealso href="https://refactoring.guru/introduce-parameter-object">Refactoring.Guru: Introduce Parameter Object</seealso>
/// <seealso href="https://cheatsheetseries.owasp.org/cheatsheets/Docker_Security_Cheat_Sheet.html">OWASP: Docker security, rule 2</seealso>
public sealed record ChildAccount(string? RunAs)
{
    /// <summary>A process the host starts for itself, not one the agent asked for, runs as the host.</summary>
    public static ChildAccount Host { get; } = new((string?)null);

    /// <summary>How long the machine has to say whether the user is there.</summary>
    private static readonly TimeSpan LookUpLimit = TimeSpan.FromSeconds(10);

    /// <summary>
    /// A child can run under this account here: as the host's own user, or as one this machine has. On Windows only
    /// the host's own, since a process there can't change its user without a password.
    /// </summary>
    public bool RunsHere() => RunAs switch
    {
        null => true,
        _ when OperatingSystem.IsWindows() => false,
        var user => ProcessRunner.Run("id", ["-u", "--", user], Path.GetTempPath(), LookUpLimit, Host).ExitCode == 0
    };
}
