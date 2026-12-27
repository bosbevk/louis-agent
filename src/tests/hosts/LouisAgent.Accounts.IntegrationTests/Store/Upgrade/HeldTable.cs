using Microsoft.Data.SqlClient;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade;

/// <summary>
/// One table, held by the test so that everybody can read it and nobody can write to it. So hosts that start together
/// all come as far as their first row there, and go on at once when this is disposed.
/// </summary>
internal sealed class HeldTable : IAsyncDisposable
{
    /// <summary>How long a host may take to come to the table.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly SqlConnection _connection;
    private readonly SqlTransaction _transaction;

    private HeldTable(SqlConnection connection, SqlTransaction transaction) =>
        (_connection, _transaction) = (connection, transaction);

    /// <summary>Holds this table of this database.</summary>
    public static async Task<HeldTable> TakeAsync(string database, string table)
    {
        var address = new SqlConnectionStringBuilder(TestDatabase.Url) { InitialCatalog = database };
        var connection = new SqlConnection(address.ConnectionString);
        await connection.OpenAsync();
        var transaction = connection.BeginTransaction();
        await using var take = new SqlCommand($"SELECT COUNT(*) FROM [{table}] WITH (TABLOCK, HOLDLOCK)", connection,
            transaction);
        await take.ExecuteScalarAsync();
        return new HeldTable(connection, transaction);
    }

    /// <summary>Waits until this many hosts stand waiting to write.</summary>
    public async Task WaitForHostsAsync(int hosts)
    {
        const string waiting = """
                               SELECT COUNT(*) FROM sys.dm_exec_requests
                               WHERE blocking_session_id <> 0 AND database_id = DB_ID()
                               """;
        await using var count = new SqlCommand(waiting, _connection, _transaction);
        using var patience = new CancellationTokenSource(Patience);
        while ((int)(await count.ExecuteScalarAsync(patience.Token))! < hosts)
            await Task.Delay(TimeSpan.FromMilliseconds(50), patience.Token);
    }

    public async ValueTask DisposeAsync()
    {
        await _transaction.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
