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
}
