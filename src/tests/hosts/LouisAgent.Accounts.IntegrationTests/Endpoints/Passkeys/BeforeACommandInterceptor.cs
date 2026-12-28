using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LouisAgent.Accounts.IntegrationTests.Endpoints.Passkeys;

/// <summary>
/// Lets a test do something right before a host sends a command to its database, and holds the command until that is
/// done. It does nothing until a test says what.
/// </summary>
internal sealed class BeforeACommandInterceptor : DbCommandInterceptor
{
    /// <summary>What happens before each command, given its text; none lets every command through.</summary>
    public Func<string, Task>? Before { get; set; }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (Before is { } before) await before(command.CommandText);
        return result;
    }
}
