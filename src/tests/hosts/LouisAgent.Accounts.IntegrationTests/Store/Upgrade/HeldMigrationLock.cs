using Microsoft.Data.SqlClient;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade;

/// <summary>
/// EF Core's own lock on a database's migrations, held by the test, so a host that starts waits at it and the test
/// knows it is there. Disposing it lets the ones that wait go on.
/// </summary>
/// <seealso href="https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying">Applying migrations: the migration lock</seealso>
internal sealed class HeldMigrationLock : IAsyncDisposable
{
    /// <summary>How long a host may take to reach the lock.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly SqlConnection _connection;

    private HeldMigrationLock(SqlConnection connection) => _connection = connection;

    /// <summary>Takes the lock, for as long as this connection is open.</summary>
    public static async Task<HeldMigrationLock> TakeAsync(string database)
    {
        // Outside the pool, so closing it ends the session, and the session's lock with it.
        var address = new SqlConnectionStringBuilder(TestDatabase.Url)
        {
            InitialCatalog = database,
            Pooling = false
        };
        var connection = new SqlConnection(address.ConnectionString);
        await connection.OpenAsync();
        await using var take = new SqlCommand(
            "EXEC sp_getapplock @Resource = '__EFMigrationsLock', @LockOwner = 'Session', @LockMode = 'Exclusive'",
            connection);
        await take.ExecuteNonQueryAsync();
        return new HeldMigrationLock(connection);
    }

    /// <summary>Waits until this many hosts stand at the lock.</summary>
    public async Task WaitForHostsAsync(int hosts)
    {
        const string waiting = """
                               SELECT COUNT(*) FROM sys.dm_tran_locks
                               WHERE resource_type = 'APPLICATION' AND request_status = 'WAIT'
                                 AND resource_database_id = DB_ID()
                               """;
        await using var count = new SqlCommand(waiting, _connection);
        using var patience = new CancellationTokenSource(Patience);
        while ((int)(await count.ExecuteScalarAsync(patience.Token))! < hosts)
            await Task.Delay(TimeSpan.FromMilliseconds(50), patience.Token);
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
