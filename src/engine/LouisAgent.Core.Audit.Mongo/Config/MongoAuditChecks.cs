using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Mongo.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Settings;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.Config;

/// <summary>
/// Checks the MongoDB store's settings as the host starts, only when <c>Agent:AuditStore</c> names the store: an
/// address that is there and that the driver reads, a lease a writer may hold, and no retention to apply, since this
/// store keeps every line.
/// </summary>
/// <remarks>
/// Joins values of three sections, so it reads core's settings beside its own, as Microsoft's options pattern allows
/// (ADR 0139). No message holds the address, which carries the store's user and password.
/// </remarks>
/// <param name="agent">Core's agent settings, which say whether the MongoDB store is the one in use.</param>
/// <param name="limits">Core's limits, which hold the retention a host asks of the record.</param>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
internal sealed class MongoAuditChecks(IOptions<AgentOptions> agent, IOptions<EngineLimits> limits)
    : IValidateOptions<MongoAuditOptions>
{
    /// <summary>Every check that fails, each naming its key.</summary>
    public ValidateOptionsResult Validate(string? name, MongoAuditOptions options)
    {
        if (agent.Value.AuditStore != AuditStoreKind.Mongo) return ValidateOptionsResult.Success;

        List<string> failures = [];
        if (options.Url is null)
            failures.Add(MessageText.Format(MongoAuditErrorMessage.UrlMissing));
        else if (!IsReadable(options.Url))
            failures.Add(MessageText.Format(MongoAuditErrorMessage.UrlUnreadable));

        if (options.WriterLease < MongoAuditOptions.ShortestWriterLease
            || options.WriterLease > MongoAuditOptions.LongestWriterLease)
        {
            var lease = new WriterLeaseOutOfRangeHoles(options.WriterLease, MongoAuditOptions.ShortestWriterLease,
                MongoAuditOptions.LongestWriterLease);
            failures.Add(MessageText.Format(MongoAuditErrorMessage.WriterLeaseOutOfRange, lease));
        }

        int months = limits.Value.Host.AuditRetentionMonths;
        if (months != 0)
            failures.Add(MessageText.Format(MongoAuditErrorMessage.RetentionBesideMongo,
                new RetentionBesideMongoHoles(months)));

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>Whether the driver reads this address, as the store will read it.</summary>
    private static bool IsReadable(string url)
    {
        try
        {
            MongoUrl.Create(url);
            return true;
        }
        catch (MongoConfigurationException)
        {
            return false;
        }
    }
}
