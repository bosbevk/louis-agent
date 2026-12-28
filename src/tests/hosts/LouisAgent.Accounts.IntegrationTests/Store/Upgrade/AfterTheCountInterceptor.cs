using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using static LouisAgent.Accounts.IntegrationTests.TestDatabase;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade;

/// <summary>
/// Does something else to the database right after the upgrade counted its accounts, and lets the upgrade go on once
/// that is done or stands waiting for it.
/// </summary>
/// <param name="database">The database that is upgraded.</param>
/// <param name="meanwhile">What somebody else does at that moment.</param>
internal sealed class AfterTheCountInterceptor(string database, Func<Task> meanwhile) : DbCommandInterceptor
{
    /// <summary>How long the other may take to finish or to be held up.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    /// <summary>What was started; none when the count never came.</summary>
    public Task? Meanwhile { get; private set; }

    /// <inheritdoc />
    public override async ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        int result, CancellationToken cancellationToken = default)
    {
        if (Meanwhile is null && command.CommandText.Contains("HAVING COUNT"))
        {
            Meanwhile = Task.Run(meanwhile, cancellationToken);
            await FinishedOrHeldAsync(Meanwhile);
        }

        return result;
    }

    /// <summary>Waits until it is done, or until SQL Server says it waits for somebody else's lock.</summary>
    private async Task FinishedOrHeldAsync(Task started)
    {
        await using var master = Open("master");
        using var patience = new CancellationTokenSource(Patience);
        while (!started.IsCompleted)
        {
            int held = await master.Database.SqlQuery<int>(
                $"""
                 SELECT COUNT(*) AS Value FROM sys.dm_exec_requests
                 WHERE blocking_session_id <> 0 AND database_id = DB_ID({database})
                 """).SingleAsync(patience.Token);
            if (held > 0) return;
            await Task.Delay(TimeSpan.FromMilliseconds(50), patience.Token);
        }
    }
}
