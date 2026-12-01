using LouisAgent.Api.Messages;
using LouisAgent.Api.Messages.Holes.Settings;
using LouisAgent.Composition.Messages;
using Microsoft.Extensions.Options;

namespace LouisAgent.Api.Config.Settings;

/// <summary>
/// The API's checks that join two values or read a shape, beside the ranges' generated ones: a Mongo store names its
/// database, and a site's address is a site's.
/// </summary>
internal sealed class ApiSettingsChecks : IValidateOptions<ApiSettings>
{
    /// <summary>Every check that fails, each naming its key.</summary>
    public ValidateOptionsResult Validate(string? name, ApiSettings options)
    {
        List<string> failures = [];
        if (options.Sessions is { Store: SessionStoreKind.Mongo, Url: null })
            failures.Add(MessageText.Format(ApiErrorMessage.SessionStoreUrlMissing));

        if (!options.SiteAddress.IsASitesAddress)
        {
            var site = new SiteAddressNotASitesHoles(options.SiteAddress.Address!.OriginalString);
            failures.Add(MessageText.Format(ApiErrorMessage.SiteAddressNotASites, site));
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
