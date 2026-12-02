using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
// NUnit has a Range of its own; the settings' is the data annotations'.
using SettingRange = System.ComponentModel.DataAnnotations.RangeAttribute;

namespace LouisAgent.Core.Tests.Config.Settings;

/// <summary>
/// What a host's settings rest on, proved against the libraries as they ship: a record of
/// settings bound from configuration with the binder, checked at start by a validator the options source generator
/// writes, the environment over the file, and a host that finds its appsettings files in its own folder.
/// </summary>
public class OptionsPatternProofTests
{
    /// <summary>A record of settings as a host's are shaped: init properties with their defaults and ranges.</summary>
    public sealed record SampleLimits
    {
        /// <summary>How many rounds a turn may take.</summary>
        [SettingRange(1, 100)]
        public int Rounds { get; init; } = 10;

        /// <summary>How long a call may take.</summary>
        [SettingRange(typeof(TimeSpan), "00:00:01", "01:00:00")]
        public TimeSpan Wait { get; init; } = TimeSpan.FromSeconds(30);
    }

    /// <summary>A host with the sample bound from the section, its validator, and the configuration given.</summary>
    private static IHost HostWith(params (string Key, string? Value)[] settings)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings.Select(s => KeyValuePair.Create(s.Key, s.Value)));
        Bind(builder);
        return builder.Build();
    }

    /// <summary>The sample bound from <c>Limits</c> and checked at start, as the builder binds every record.</summary>
    private static void Bind(IHostApplicationBuilder builder)
    {
        builder.Services.AddOptionsWithValidateOnStart<SampleLimits>().BindConfiguration("Limits");
        builder.Services.AddSingleton<IValidateOptions<SampleLimits>, SampleLimitsValidator>();
    }

    /// <summary>A value out of its range stops the host before it starts, and the failure names the setting.</summary>
    [Test]
    public void AValueOutOfItsRange_StopsTheStart_NamingTheSetting()
    {
        using var host = HostWith(("Limits:Rounds", "0"));

        var failed = Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());

        Assert.That(failed!.Message, Does.Contain("Rounds"));
    }

    /// <summary>A setting nobody gives keeps its default, and one given is read.</summary>
    [Test]
    public async Task AMissingSetting_KeepsItsDefault_AGivenOneIsRead()
    {
        using var host = HostWith(("Limits:Wait", "00:01:00"));
        await host.StartAsync();

        var limits = host.Services.GetRequiredService<IOptions<SampleLimits>>().Value;

        Assert.That((limits.Rounds, limits.Wait), Is.EqualTo((10, TimeSpan.FromMinutes(1))));
        await host.StopAsync();
    }

    /// <summary>A source added later, as the environment is after the files, is over the one before.</summary>
    [Test]
    public async Task TheEnvironment_IsOverTheFile()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        // The file's value first, then the environment's, in the order a host adds them.
        builder.Configuration.AddInMemoryCollection([KeyValuePair.Create("Limits:Rounds", (string?)"12")]);
        builder.Configuration.AddInMemoryCollection([KeyValuePair.Create("Limits:Rounds", (string?)"20")]);
        Bind(builder);
        using var host = builder.Build();
        await host.StartAsync();

        int rounds = host.Services.GetRequiredService<IOptions<SampleLimits>>().Value.Rounds;

        Assert.That(rounds, Is.EqualTo(20));
        await host.StopAsync();
    }

    /// <summary>
    /// A host whose content root is its program's folder finds appsettings.json there, and the environment's file
    /// over it, whatever folder it was started from.
    /// </summary>
    [Test]
    public async Task AHostRootedInItsFolder_FindsItsAppsettings_TheEnvironmentsOverTheDefault()
    {
        var folder = Directory.CreateTempSubdirectory("louis-appsettings-").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "appsettings.json"),
                """{ "Limits": { "Rounds": 12, "Wait": "00:00:05" } }""");
            await File.WriteAllTextAsync(Path.Combine(folder, "appsettings.Development.json"),
                """{ "Limits": { "Rounds": 3 } }""");
            var settings = new HostApplicationBuilderSettings
            {
                ContentRootPath = folder,
                EnvironmentName = Environments.Development
            };
            var builder = Host.CreateApplicationBuilder(settings);
            Bind(builder);
            using var host = builder.Build();
            await host.StartAsync();

            var limits = host.Services.GetRequiredService<IOptions<SampleLimits>>().Value;

            Assert.That((limits.Rounds, limits.Wait), Is.EqualTo((3, TimeSpan.FromSeconds(5))));
            await host.StopAsync();
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

/// <summary>The sample's validator, written by the options source generator from its attributes.</summary>
[OptionsValidator]
public sealed partial class SampleLimitsValidator : IValidateOptions<OptionsPatternProofTests.SampleLimits>;
