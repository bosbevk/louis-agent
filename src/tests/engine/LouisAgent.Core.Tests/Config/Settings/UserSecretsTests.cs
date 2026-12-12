using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using Microsoft.Extensions.Configuration.UserSecrets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace LouisAgent.Core.Tests.Config.Settings;

/// <summary>
/// A host's secrets on a developer's machine are .NET's user secrets: a host on the builder, in Development, reads
/// them from its <c>secrets.json</c>, outside the repository, into the same keys appsettings names, such as
/// <c>Llm:Profiles:anthropic:ApiKey</c>. Anywhere else it doesn't, so a container gets its secrets another way. The
/// secrets folder is moved into the test's own folder, so no real secret is read or written.
/// </summary>
/// <seealso href="https://learn.microsoft.com/aspnet/core/security/app-secrets">Safe storage of app secrets in development</seealso>
[NonParallelizable]
public class UserSecretsTests
{
    /// <summary>This test project's user secrets id, as its project file names it.</summary>
    private const string SecretsId = "louis-agent-core-tests";

    /// <summary>The secret the test writes, as a key a developer sets with <c>dotnet user-secrets set</c>.</summary>
    private const string Secrets = """
                                   { "Llm": { "Profiles": { "anthropic": { "Alias": "haiku", "ApiKey": "sk-from-user-secrets" } } } }
                                   """;

    private string _home = null!;
    private string? _appData;
    private string? _homeVariable;

    /// <summary>The user's folders moved into a folder of the test's own, with the secret written there.</summary>
    [SetUp]
    public void SetUp()
    {
        _home = Directory.CreateTempSubdirectory("user-secrets-").FullName;
        _appData = Environment.GetEnvironmentVariable("APPDATA");
        _homeVariable = Environment.GetEnvironmentVariable("HOME");
        Environment.SetEnvironmentVariable("APPDATA", _home);
        Environment.SetEnvironmentVariable("HOME", _home);

        // Where .NET looks for this id's secrets, asked of .NET itself; a path outside the test's folder stops the
        // test before anything is written.
        string file = PathHelper.GetSecretsPathFromSecretsId(SecretsId);
        Assert.That(file, Does.StartWith(_home), "the secrets would be written outside the test's own folder");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, Secrets);
    }

    /// <summary>The user's folders put back, and the test's folder gone.</summary>
    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable("APPDATA", _appData);
        Environment.SetEnvironmentVariable("HOME", _homeVariable);
        Directory.Delete(_home, recursive: true);
    }

    /// <summary>In Development, a profile's key comes from the user secrets.</summary>
    [Test]
    public void ADevelopmentHost_ReadsItsSecrets_FromTheUserSecrets() =>
        Assert.That(SettingsOf(Environments.Development).Llm.Profiles["anthropic"].ApiKey,
            Is.EqualTo("sk-from-user-secrets"));

    /// <summary>Anywhere else, the user secrets aren't read.</summary>
    [Test]
    public void AProductionHost_DoesntReadTheUserSecrets() =>
        Assert.That(SettingsOf(Environments.Production).Llm.Profiles, Does.Not.ContainKey("anthropic"));

    /// <summary>Core's settings as a host on the builder binds them, in the environment named.</summary>
    private CoreSettings SettingsOf(string environment)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment,
            ApplicationName = typeof(UserSecretsTests).Assembly.GetName().Name,
            ContentRootPath = _home
        });
        builder.AddLouisAgent(_ => { }, (_, _, _) => throw new InvalidOperationException("no host is built here"));
        using var host = builder.Build();
        return host.Services.GetRequiredService<CoreSettings>();
    }
}
