using LouisAgent.Abstractions.Settings;
using LouisAgent.Api.Admin;
using LouisAgent.Core.Guardrails.Auth;
using Microsoft.Extensions.Options;

namespace LouisAgent.Api.Config.Settings;

/// <summary>
/// Works the API's settings out as they were read: a blank value is none and the rest is trimmed, the door's names
/// lose their blanks, the site's address ends in a slash, and the admin's key falls back to the API's.
/// </summary>
/// <remarks>
/// Post-configure options: it runs after the binding and before the checks, so the checks see the values the host
/// will use.
/// </remarks>
internal sealed class ApiSettingsDefaults : IPostConfigureOptions<ApiSettings>
{
    /// <summary>Works out the settings in place.</summary>
    public void PostConfigure(string? name, ApiSettings options)
    {
        options.ApiKey = HostAuth.Key(options.ApiKey);
        options.Admin.Key = AdminGate.Key(options.Admin.Key, options.ApiKey);

        var door = options.Door;
        door.Identities = [.. door.Identities.Select(n => n.Trim()).Where(n => n.Length > 0)];
        door.VisitorSalt = string.IsNullOrWhiteSpace(door.VisitorSalt) ? null : door.VisitorSalt;

        var sessions = options.Sessions;
        sessions.Url = SettingText.Given(sessions.Url);

        // A site's address is kept as its host and a slash, so a page's route joins it.
        var site = options.SiteAddress;
        if (site is { IsASitesAddress: true, Address: { } address })
            site.Address = new Uri($"{address.GetLeftPart(UriPartial.Authority)}/");
    }
}
