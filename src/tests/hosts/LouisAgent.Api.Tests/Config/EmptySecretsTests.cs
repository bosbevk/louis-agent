using System.Text;
using LouisAgent.Api.Admin;
using LouisAgent.Api.Config;
using LouisAgent.Api.Config.Settings;
using LouisAgent.Core.Guardrails.Auth;
using Microsoft.Extensions.Configuration;

namespace LouisAgent.Api.Tests.Config;

/// <summary>
/// The secrets a committed appsettings.json writes empty still refuse a call that brings no key: the API won't start
/// on its empty key, and the admin portal stays closed. An empty key compared with an empty header would match, so a
/// blank must never reach a check as a key.
/// </summary>
public class EmptySecretsTests
{
    /// <summary>The API's secrets as every program's appsettings.json writes them: named, and empty.</summary>
    private const string AsTheFileWritesThem = """
                                               { "Api": { "ApiKey": "", "Auth": "required", "Admin": { "Key": "" } } }
                                               """;

    /// <summary>
    /// The API's settings read from that text, through the same JSON provider a host's file is read by.
    /// </summary>
    private static ApiSettings FromTheFile()
    {
        using var file = new MemoryStream(Encoding.UTF8.GetBytes(AsTheFileWritesThem));
        return ApiSettingsBinding.From(new ConfigurationBuilder().AddJsonStream(file).Build());
    }

    /// <summary>With the key empty and one required, the API refuses to start rather than open.</summary>
    [Test]
    public void TheApisEmptyKey_RefusesTheStart()
    {
        var settings = FromTheFile();

        Assert.That(HostAuth.AtStartup(settings.Auth, settings.ApiKey, lastingHashKey: false),
            Is.EqualTo(HostAuthDecision.Refuse));
    }

    /// <summary>With both keys empty, the admin portal is closed, even to a call that brings an empty key.</summary>
    [Test]
    public void TheAdminsEmptyKey_KeepsThePortalClosed()
    {
        var settings = FromTheFile();

        string? configured = AdminGate.Key(settings.Admin.Key, settings.ApiKey);

        Assert.That(AdminGate.Check(configured, ""), Is.EqualTo(AdminAccess.Closed));
    }
}
