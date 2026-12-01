using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Config.Settings;

/// <summary>
/// Binds a part's section the one way every part does: recorded for its program's appsettings.json, bound from the
/// configuration and checked as the host starts, and its finished value given to whoever asks for it by type.
/// </summary>
/// <remarks>
/// Microsoft's options pattern behind one call, so no part can skip the check at start or the record, as two parts
/// once did when each wrote the four lines out.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/dotnet/core/extensions/options">Options pattern in .NET</seealso>
public static class SettingsSection
{
    /// <summary>
    /// Binds the section with its checks; the builder it gives back takes the part's post-configure steps.
    /// </summary>
    public static OptionsBuilder<TOptions> Bind<TOptions, TChecks>(IServiceCollection services, string section)
        where TOptions : class
        where TChecks : class, IValidateOptions<TOptions>
    {
        services.AddSingleton<IValidateOptions<TOptions>, TChecks>();
        return Bind<TOptions>(services, section);
    }

    /// <summary>Binds a section whose settings need no check of their own.</summary>
    public static OptionsBuilder<TOptions> Bind<TOptions>(IServiceCollection services, string section)
        where TOptions : class
    {
        services.AddSingleton(new BoundSection(section, typeof(TOptions)));
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<TOptions>>().Value);
        return services.AddOptionsWithValidateOnStart<TOptions>().BindConfiguration(section);
    }
}
