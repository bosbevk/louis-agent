using LouisAgent.Core.Audit.Mongo.Config;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Audit;
using LouisAgent.Core.Hosting.Builder;

namespace LouisAgent.Core.Audit.Mongo;

/// <summary>
/// The MongoDB audit store as a part of the host: <c>agent.MongoAudit()</c> on the builder, so a host whose
/// <c>Agent:AuditStore</c> is <c>mongo</c> keeps its record there.
/// </summary>
/// <remarks>
/// A Strategy kept by the kind it answers to (ADR 0003), composed from outside core as every library's part is
/// (ADR 0137), on the host's <c>AuditMongo</c> settings (ADR 0139).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
public static class MongoAuditPart
{
    /// <summary>
    /// Names how the <c>mongo</c> store is opened, on the host's <c>AuditMongo</c> settings, bound and checked as
    /// every part's are.
    /// </summary>
    public static LouisAgentBuilder MongoAudit(this LouisAgentBuilder agent)
    {
        // Checked as the host starts, and read now as well, since the opener is named as the host is composed.
        SettingsSection.Bind<MongoAuditOptions, MongoAuditChecks>(agent.Services, MongoAuditOptions.Section);
        MongoAuditOptions options = MongoAuditOptions.From(agent.Configuration);
        return agent.AuditStore(new AuditStoreOpener(AuditStoreKind.Mongo,
            (settings, limits) => CheckAndOpen(settings, limits, options)));
    }

    /// <summary>
    /// Refuses settings the checks refuse before anything is opened or written, since a program may open its record
    /// before the host checks its options; then opens the store.
    /// </summary>
    private static MongoAuditStore CheckAndOpen(AgentOptions settings, HostLimits limits, MongoAuditOptions options)
    {
        MongoAuditChecks.EnsureValid(settings, limits, options);
        return MongoAuditStore.Create(options, TimeProvider.System, limits);
    }
}
