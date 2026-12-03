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

    /// <summary>Where a Linux machine names each user and their home, one user a line.</summary>
    private const string AccountsFile = "/etc/passwd";

    /// <summary>How many fields a line of the accounts file has, and which of them is the home.</summary>
    private const int AccountFields = 7;

    private const int HomeField = 5;

    /// <summary>
    /// The home this account's user has here, as the machine's accounts file gives it and as <c>su -</c> sets it;
    /// none for the host's own, which keeps the host's.
    /// </summary>
    public string? Home => RunAs is { } user && File.Exists(AccountsFile)
        ? HomeIn(File.ReadLines(AccountsFile), user)
        : null;

    /// <summary>The home the accounts file gives this user; none when it names no such user, or no home.</summary>
    internal static string? HomeIn(IEnumerable<string> accounts, string user) =>
        accounts.Select(line => line.Split(':'))
            .FirstOrDefault(fields => fields.Length == AccountFields && fields[0] == user) is { } account &&
        account[HomeField].Length > 0
            ? account[HomeField]
            : null;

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
