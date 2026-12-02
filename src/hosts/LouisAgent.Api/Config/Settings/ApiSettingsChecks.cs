using LouisAgent.Abstractions.Messages;
using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace LouisAgent.Api.Config.Settings;

/// <summary>
/// The API's checks that join two values or read a shape, beside the ranges' generated ones: a Mongo store names a
/// database the driver can read, and a site's address is a site's.
/// </summary>
internal sealed class ApiSettingsChecks : IValidateOptions<ApiSettings>
{
    /// <summary>Every check that fails, each naming its key.</summary>
    public ValidateOptionsResult Validate(string? name, ApiSettings options)
    {
        List<string> failures = [];
        if (options.Sessions is { Store: SessionStoreKind.Mongo, Url: null })
            failures.Add(MessageText.Format(ApiErrorMessage.SessionStoreUrlMissing));
        if (options.Sessions is { Store: SessionStoreKind.Mongo, Url: { } url } && UnreadableMongo(url) is { } reason)
            failures.Add(MessageText.Format(ApiErrorMessage.SessionStoreUrlUnreadable, reason));

        if (!options.SiteAddress.IsASitesAddress)
        {
            var site = new SiteAddressNotASitesHoles(options.SiteAddress.Address!.OriginalString);
            failures.Add(MessageText.Format(ApiErrorMessage.SiteAddressNotASites, site));
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>Why the driver can't read this MongoDB address, or none when it can, as the store will read it.</summary>
    private static SessionStoreUrlUnreadableHoles? UnreadableMongo(string url)
    {
        try
        {
            MongoUrl.Create(url);
            return null;
        }
        catch (MongoConfigurationException refused)
        {
            return new SessionStoreUrlUnreadableHoles(refused.Message);
        }
    }
}
