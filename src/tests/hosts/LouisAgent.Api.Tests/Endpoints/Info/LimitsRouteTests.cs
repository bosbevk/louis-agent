using System.Net.Http.Json;
using LouisAgent.Api.Config.Settings;
using LouisAgent.Api.Contracts.Info;
using Microsoft.AspNetCore.TestHost;

namespace LouisAgent.Api.Tests.Endpoints.Info;

/// <summary>
/// A client reads the sizes it checks before it sends from the API, and they are the ones the host set, not a copy.
/// </summary>
public class LimitsRouteTests
{
    /// <summary>The sizes answered are the host's own, set in its limits' section, without a key.</summary>
    [Test]
    public async Task TheLimits_AreTheHostsOwn_AndOpenToRead()
    {
        await using var app = ApiTestHost.Build(apiKey: "a-key", services: (builder, _) =>
        {
            builder.Configuration[$"{ApiSettingsBinding.LimitsSection}:FileBytes"] = "3";
            builder.Configuration[$"{ApiSettingsBinding.LimitsSection}:ChatFileBytes"] = "5";
            builder.Configuration[$"{ApiSettingsBinding.LimitsSection}:UploadBytes"] = "7";
        });
        await app.StartAsync();

        var limits = await app.GetTestClient().GetFromJsonAsync<LimitsReply>("/v1/limits", InfoJson.SnakeCase);

        Assert.That(limits, Is.EqualTo(new LimitsReply(3, 5, 7)));
    }
}
