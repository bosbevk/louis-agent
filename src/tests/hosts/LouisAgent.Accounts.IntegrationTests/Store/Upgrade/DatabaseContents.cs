using System.Globalization;
using Microsoft.Data.SqlClient;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade;

/// <summary>
/// Everything a database holds, as text a test can compare: the tables, columns, indexes and keys it is made of, and
/// every row of every table.
/// </summary>
/// <param name="Schema">One line for each column, index and foreign key.</param>
/// <param name="Rows">Each table's rows, one line for each.</param>
internal sealed record DatabaseContents(
    IReadOnlyList<string> Schema,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Rows)
{
    /// <summary>What the database is made of, read from SQL Server's own catalogue: columns, indexes and keys.</summary>
    private static readonly string[] SchemaQueries =
    [
        """
        SELECT CONCAT('column ', t.name, '.', c.name, ' ', TYPE_NAME(c.user_type_id), ' ', c.max_length, ' ',
                      c.is_nullable, ' ', OBJECT_DEFINITION(c.default_object_id) COLLATE DATABASE_DEFAULT)
        FROM sys.tables t JOIN sys.columns c ON c.object_id = t.object_id
        """,
        """
        SELECT CONCAT('index ', t.name, '.', i.name, ' ', i.is_unique, ' ',
                      i.filter_definition COLLATE DATABASE_DEFAULT, ' ',
                      STRING_AGG(c.name, ',') WITHIN GROUP (ORDER BY ic.key_ordinal))
        FROM sys.tables t
        JOIN sys.indexes i ON i.object_id = t.object_id
        JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
        JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
        GROUP BY t.name, i.name, i.is_unique, i.filter_definition
        """,
        """
        SELECT CONCAT('key ', f.name, ' ', OBJECT_NAME(f.parent_object_id), ' to ',
                      OBJECT_NAME(f.referenced_object_id), ' ',
                      f.delete_referential_action_desc COLLATE DATABASE_DEFAULT)
        FROM sys.foreign_keys f
        """
    ];

    /// <summary>Reads it all, leaving out the columns named here from the rows.</summary>
    public static async Task<DatabaseContents> ReadAsync(string database, params string[] except)
    {
        var address = new SqlConnectionStringBuilder(TestDatabase.Url) { InitialCatalog = database };
        await using var connection = new SqlConnection(address.ConnectionString);
        await connection.OpenAsync();

        var schema = new List<string>();
        foreach (string query in SchemaQueries) schema.AddRange(await ReadLinesAsync(connection, query, []));
        var tables = await ReadLinesAsync(connection, "SELECT name FROM sys.tables ORDER BY name", []);
        var rows = new Dictionary<string, IReadOnlyList<string>>();
        foreach (string table in tables.Select(line => line.Split('=', 2)[1]))
            rows[table] = await ReadLinesAsync(connection, $"SELECT * FROM [{table}]", except);
        return new DatabaseContents(schema, rows);
    }

    /// <summary>Whether another reading holds the same: what the database is made of, and every row.</summary>
    public bool IsSameAs(DatabaseContents other) =>
        Schema.SequenceEqual(other.Schema) && Rows.Count == other.Rows.Count &&
        Rows.All(table => table.Value.SequenceEqual(other.Rows[table.Key]));

    /// <summary>What the query gives, a line for each row and in one order, whichever the server chose.</summary>
    private static async Task<IReadOnlyList<string>> ReadLinesAsync(SqlConnection connection, string query,
        string[] except)
    {
        await using var command = new SqlCommand(query, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var columns = Enumerable.Range(0, reader.FieldCount).Where(at => !except.Contains(reader.GetName(at)))
            .ToList();
        var lines = new List<string>();
        while (await reader.ReadAsync())
            lines.Add(string.Join(" | ", columns.Select(at => $"{reader.GetName(at)}={Text(reader.GetValue(at))}")));
        return [.. lines.Order(StringComparer.Ordinal)];
    }

    /// <summary>One value as text, bytes in hex.</summary>
    private static string Text(object value) => value switch
    {
        DBNull => "none",
        byte[] bytes => Convert.ToHexString(bytes),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    };
}
