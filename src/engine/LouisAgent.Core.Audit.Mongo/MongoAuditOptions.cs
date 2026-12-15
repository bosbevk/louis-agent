using LouisAgent.Abstractions.Settings;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Core.Audit.Mongo;

/// <summary>
/// Where the MongoDB store keeps the audit record, the host's <c>AuditMongo</c> section: the address of its server and
/// database, signing in as the store's own user, and how long its writer's lease lasts.
/// </summary>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0139-a-hosts-settings-are-options-appsettings-their-defaults.md">ADR 0139: a host's settings are options, appsettings their defaults</seealso>
public sealed record MongoAuditOptions
{
    /// <summary>The section the settings are read from.</summary>
    public const string Section = "AuditMongo";

    /// <summary>The database the record is kept in when the address names none.</summary>
    public const string DefaultDatabase = "louis_agent_audit";

    /// <summary>The shortest lease a writer may hold, since a shorter one would end a live writer's calls.</summary>
    public static readonly TimeSpan ShortestWriterLease = TimeSpan.FromSeconds(5);

    /// <summary>The longest lease a writer may hold, since a longer one leaves a gone writer's calls open that long.</summary>
    public static readonly TimeSpan LongestWriterLease = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The address, with the store's own user and password; a secret, given only through the environment or a vault,
    /// and none when left blank.
    /// </summary>
    public string? Url
    {
        get;
        set => field = SettingText.Given(value);
    }

    /// <summary>
    /// How long this process's writer counts as alive after each renewal, by the database's clock; it renews a sixth
    /// of it apart, and stops writing once half of it has passed with no renewal.
    /// </summary>
    public TimeSpan WriterLease { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>The store's settings from the host's configuration.</summary>
    public static MongoAuditOptions From(IConfiguration configuration)
    {
        var options = new MongoAuditOptions();
        configuration.GetSection(Section).Bind(options);
        return options;
    }
}
