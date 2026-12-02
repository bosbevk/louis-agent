using System.ComponentModel.DataAnnotations;
using System.Reflection;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Abstractions.Packs.Settings;
using LouisAgent.Core.Hosting.Builder.Messages;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting.Builder.Messages.Holes.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LouisAgent.Core.Hosting.Builder.PackSettings;

/// <summary>
/// Gives a pack or an identity asked for by its type the settings its constructor takes: each one an
/// <see cref="IPackOptions{TSelf}"/>, bound once from its section of the host's configuration, checked against its
/// ranges, and kept on the host's services, so nothing binds it twice and a part's other code can ask for it.
/// </summary>
/// <remarks>
/// It reads the configuration as it stands when <c>AddLouisAgent</c> runs, since the catalogue is built there so a
/// broken one stops the program before anything runs; a source added to the configuration after that call is not
/// seen. One generic <c>Bind</c>, made for each options type it meets, so the section is read off the type itself.
/// </remarks>
/// <param name="configuration">The host's configuration.</param>
/// <param name="services">The host's services, where each bound settings object is kept.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0137-a-host-composes-through-one-builder.md">ADR 0137: a host composes through one builder</seealso>
internal sealed class PackOptionsBinding(IConfiguration configuration, IServiceCollection services)
{
    /// <summary>The generic <c>Bind</c>, made for each settings type it meets.</summary>
    private static readonly MethodInfo BindMethod =
        typeof(PackOptionsBinding).GetMethod(nameof(Bind), BindingFlags.NonPublic | BindingFlags.Instance)!;

    /// <summary>The settings bound so far, by their type, so each is bound once.</summary>
    private readonly Dictionary<Type, object> _bound = [];

    /// <summary>
    /// The arguments for the type's longest constructor that takes settings and nothing else it can't do without:
    /// each setting bound from its section, each optional parameter at its default. None when no constructor fits.
    /// </summary>
    public object?[]? ArgumentsFor(Type type)
    {
        foreach (var parameter in type.GetConstructors().SelectMany(candidate => candidate.GetParameters()))
            CheckNamesItself(parameter.ParameterType);

        var constructor = type.GetConstructors()
            .Where(candidate => TakesSettings(candidate.GetParameters()))
            .MaxBy(candidate => candidate.GetParameters().Length);
        return constructor?.GetParameters().Select(ArgumentFor).ToArray();
    }

    /// <summary>A constructor that takes at least one setting, and otherwise only optional parameters.</summary>
    private static bool TakesSettings(ParameterInfo[] parameters) =>
        parameters.Any(IsSetting) && parameters.All(parameter => IsSetting(parameter) || parameter.IsOptional);

    /// <summary>A parameter whose type is a pack's settings, naming itself.</summary>
    private static bool IsSetting(ParameterInfo parameter) =>
        DeclaredSelf(parameter.ParameterType) == parameter.ParameterType;

    /// <summary>
    /// Stops the build when a pack's settings name another type as themselves, with the rule they break, since the
    /// generic binding can't take them; anything else passes.
    /// </summary>
    private static void CheckNamesItself(Type type)
    {
        var declared = DeclaredSelf(type);
        var another = new SettingsNameAnotherTypeHoles(type.Name, declared?.Name ?? "");
        if (declared is not null && declared != type)
            throw new AgentCatalogException(MessageText.Format(BuilderErrorMessage.SettingsNameAnotherType, another));
    }

    /// <summary>The type a pack's settings name as themselves, or none when the type isn't a pack's settings.</summary>
    private static Type? DeclaredSelf(Type type) => type.GetInterfaces()
        .FirstOrDefault(declared => declared.IsGenericType &&
                                    declared.GetGenericTypeDefinition() == typeof(IPackOptions<>))
        ?.GetGenericArguments()[0];

    /// <summary>A setting bound from its section, or an optional parameter's default.</summary>
    private object? ArgumentFor(ParameterInfo parameter) =>
        IsSetting(parameter) ? OptionsOf(parameter.ParameterType) : parameter.DefaultValue;

    /// <summary>The settings of this type, bound the first time they are asked for.</summary>
    private object OptionsOf(Type optionsType)
    {
        if (_bound.TryGetValue(optionsType, out var kept)) return kept;

        // Made for this type, so Bind reads the section the type names; its own failure comes through unwrapped.
        var options = BindMethod.MakeGenericMethod(optionsType)
            .Invoke(this, BindingFlags.DoNotWrapExceptions, null, [], null)!;
        _bound[optionsType] = options;
        return options;
    }

    /// <summary>
    /// The settings read from their section, the defaults kept for what it doesn't set; a value outside its range
    /// stops the program, naming its key.
    /// </summary>
    private TOptions Bind<TOptions>() where TOptions : class, IPackOptions<TOptions>, new()
    {
        var options = new TOptions();
        configuration.GetSection(TOptions.Section).Bind(options);

        var refusals = new List<ValidationResult>();
        if (!Validator.TryValidateObject(options, new ValidationContext(options), refusals,
                validateAllProperties: true))
            throw new OptionsValidationException(TOptions.Section, typeof(TOptions),
                refusals.Select(Refused<TOptions>));

        services.AddSingleton(options);
        services.AddSingleton(new BoundSection(TOptions.Section, typeof(TOptions)));
        return options;
    }

    /// <summary>One refusal, under the setting's key in the host's configuration.</summary>
    private static string Refused<TOptions>(ValidationResult refusal)
        where TOptions : class, IPackOptions<TOptions>, new()
    {
        var refused = new PackSettingRefusedHoles($"{TOptions.Section}:{refusal.MemberNames.FirstOrDefault()}",
            refusal.ErrorMessage ?? "");
        return MessageText.Format(BuilderErrorMessage.PackSettingRefused, refused);
    }
}
