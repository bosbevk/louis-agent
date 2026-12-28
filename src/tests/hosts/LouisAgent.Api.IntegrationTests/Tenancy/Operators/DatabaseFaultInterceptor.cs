using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LouisAgent.Api.IntegrationTests.Tenancy.Operators;

/// <summary>
/// Stands between a host and its database, and fails every question put to it while a test says so. The error is one
/// the host doesn't ask again after, so the test needn't wait for its tries.
/// </summary>
internal sealed class DatabaseFaultInterceptor : DbCommandInterceptor
{
    /// <summary>Whether the database fails now.</summary>
    public bool IsFailing { get; set; }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default) =>
        IsFailing ? throw new InvalidDataException("The test's database doesn't answer.") : new(result);
}
