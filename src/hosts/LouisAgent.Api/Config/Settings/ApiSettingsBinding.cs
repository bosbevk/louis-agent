using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Sessions.Store.Mongo;
using LouisAgent.Core.Config.Settings;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace LouisAgent.Api.Config.Settings;

/// <summary>
/// The API's settings bound from the host's configuration, worked out and checked at start, and each part handed to
/// the code that reads it as its own type.
/// </summary>
/// <remarks>
/// Microsoft's options pattern, as core's settings are bound; a value that can't be right stops the host as it starts,
/// naming its key, the door's cap too, so a bad value never opens anything.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public static class ApiSettingsBinding
{
    /// <summary>The section the API's settings are read from.</summary>
    public const string Section = "Api";

    /// <summary>The section the API's own limits are read from, inside the API's.</summary>
    public const string LimitsSection = $"{Section}:Limits";

    /// <summary>
    /// The API's settings from this configuration, through the same registration a host makes; a value that can't be
    /// right throws, naming its key.
    /// </summary>
    public static ApiSettings From(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        Add(services);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<ApiSettings>();
    }

    /// <summary>
    /// Binds the API's settings once, however many parts ask, and registers each part as its own type, the door's only
    /// when the host hasn't named one, and where the chats' database is; the API's limits are bound on their own, as
    /// core's are, and handed whole to what keeps to them.
    /// </summary>
    public static void Add(IServiceCollection services)
    {
        if (services.Any(s => s.ServiceType == typeof(ApiSettings))) return;

        services.AddSingleton(new BoundSection(Section, typeof(ApiSettings)));
        services.AddSingleton(new BoundSection(LimitsSection, typeof(ApiLimits)));

        services.AddOptionsWithValidateOnStart<ApiSettings>().BindConfiguration(Section);
        services.AddSingleton<IPostConfigureOptions<ApiSettings>, ApiSettingsDefaults>();
        services.AddSingleton<IValidateOptions<ApiSettings>, ApiSettingsValidator>();
        services.AddSingleton<IValidateOptions<ApiSettings>, ApiSettingsChecks>();

        services.AddSingleton(provider => provider.GetRequiredService<IOptions<ApiSettings>>().Value);
        services.TryAddSingleton(provider => provider.GetRequiredService<ApiSettings>().Door);
        services.AddSingleton(provider => provider.GetRequiredService<ApiSettings>().Sessions);
        services.AddSingleton(provider => provider.GetRequiredService<ApiSettings>().Admin);
        services.AddSingleton(provider => provider.GetRequiredService<ApiSettings>().SiteAddress);
        services.AddSingleton(provider => SessionDatabase.For(provider.GetRequiredService<SessionStoreOptions>()));

        services.AddOptionsWithValidateOnStart<ApiLimits>().BindConfiguration(LimitsSection);
        services.AddSingleton<IValidateOptions<ApiLimits>, ApiLimitsValidator>();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<ApiLimits>>().Value);
    }
}
