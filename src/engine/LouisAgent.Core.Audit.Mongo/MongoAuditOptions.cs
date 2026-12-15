namespace LouisAgent.Core.Audit.Mongo;

/// <summary>
/// Where the MongoDB store keeps the audit record: the address of its server and database, signing in as the store's
/// own user.
/// </summary>
public sealed record MongoAuditOptions
{
    /// <summary>The database the record is kept in when the address names none.</summary>
    public const string DefaultDatabase = "louis_agent_audit";

    /// <summary>
    /// The address, with the store's own user and password; a secret, given only through the environment or a vault.
    /// </summary>
    public string? Url { get; init; }

    /// <summary>
    /// How long this process's writer counts as alive after each renewal, by the database's clock; it renews a sixth
    /// of it apart, and stops writing once half of it has passed with no renewal.
    /// </summary>
    public TimeSpan WriterLease { get; init; } = TimeSpan.FromSeconds(30);
}
