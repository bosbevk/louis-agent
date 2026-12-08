using LouisAgent.Abstractions.Packs;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Settings;
using LouisAgent.Core.Llm;
using Microsoft.Extensions.AI;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Core.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LouisAgent.Core.Tests.Hosting.Builder;

/// <summary>
/// <c>AddLouisAgent</c> on .NET's real host builder registers what the builder made: the catalogue
/// and the services at once, so a broken catalogue stops the program before anything runs, and the host's context
/// built only when something first asks for it, so the MCP host can skip the model.
/// </summary>
public class LouisAgentStartupTests
{
    /// <summary>The host gives the builder's catalogue, the same one each time it is asked.</summary>
    [Test]
    public void TheCatalogue_IsTheBuildersOwn_AndOne()
    {
        var whole = new AgentCatalog([], []);
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(agent => agent.AddCatalog(whole).Telemetry(NoTelemetry.Instance));

        using var host = builder.Build();
        var first = host.Services.GetRequiredService<HostServices>();
        var second = host.Services.GetRequiredService<HostServices>();

        Assert.Multiple(() =>
        {
            Assert.That(host.Services.GetRequiredService<AgentCatalog>(), Is.SameAs(whole));
            Assert.That(second, Is.SameAs(first), "one HostServices");
            Assert.That(first.Telemetry, Is.SameAs(NoTelemetry.Instance), "the builder's own");
        });
    }

    /// <summary>
    /// A config/.env beside a host is never read: a host's settings come only from its appsettings files, the
    /// developer's user secrets and the environment, so nothing outside them can set one.
    /// </summary>
    [Test]
    [NonParallelizable]
    public void AnEnvFileBesideTheHost_IsNeverRead()
    {
        const string Setting = "LOUIS_AGENT_BUILDER_ENV_TEST";
        string folder = Directory.CreateTempSubdirectory("builder-env-").FullName;
        Directory.CreateDirectory(Path.Combine(folder, "config"));
        File.WriteAllText(Path.Combine(folder, "config", ".env"), $"{Setting}=from-the-env-file\n");
        string original = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = folder;
            var builder = Host.CreateApplicationBuilder([]);
            string? seenInTheLambda = null;

            builder.AddLouisAgent(_ => seenInTheLambda = Environment.GetEnvironmentVariable(Setting));

            Assert.That((seenInTheLambda, builder.Configuration[Setting]), Is.EqualTo(((string?)null, (string?)null)));
        }
        finally
        {
            Environment.CurrentDirectory = original;
            Environment.SetEnvironmentVariable(Setting, null);
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// <c>AddLouisAgent</c> owns the host's logging: a provider added before it is
    /// removed with the host's own, and one added after it keeps every line.
    /// </summary>
    [Test]
    public void ALoggingProviderAddedBefore_IsRemoved_AndOneAddedAfter_Stays()
    {
        var before = new RecordingProvider();
        var after = new RecordingProvider();
        var builder = Host.CreateApplicationBuilder([]);
        builder.Logging.AddProvider(before);

        builder.AddLouisAgent(_ => { });
        builder.Logging.AddProvider(after);
        using var host = builder.Build();
        host.Services.GetRequiredService<ILogger<LouisAgentStartupTests>>().LogWarning("a line");

        Assert.Multiple(() =>
        {
            Assert.That(before.Lines, Is.Empty, "added before, so removed");
            Assert.That(after.Lines, Does.Contain("a line"), "added after, so it stays");
        });
    }

    /// <summary>A logging provider that keeps every line it is given.</summary>
    private sealed class RecordingProvider : ILoggerProvider
    {
        /// <summary>Every line logged, in order.</summary>
        public List<string> Lines { get; } = [];

        /// <summary>A logger that writes to this provider's lines.</summary>
        public ILogger CreateLogger(string categoryName) => new Recorder(Lines);

        /// <summary>Holds nothing to let go of.</summary>
        public void Dispose()
        {
        }

        /// <summary>A logger that adds each line to the provider's list.</summary>
        private sealed class Recorder(List<string> lines) : ILogger
        {
            /// <summary>No scopes.</summary>
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            /// <summary>Every level is kept.</summary>
            public bool IsEnabled(LogLevel logLevel) => true;

            /// <summary>Adds the line, formatted, to the provider's list.</summary>
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => lines.Add(formatter(state, exception));
        }
    }

    /// <summary>
    /// The context is built from the builder's own catalogue and services, once, and only when first asked: building
    /// the host doesn't build it.
    /// </summary>
    [Test]
    public void TheContext_IsBuiltOnce_WhenAsked_FromTheBuildersOwnParts()
    {
        var calls = new List<(AgentCatalog Catalog, HostServices Services)>();
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(agent => agent.Audit(InMemoryAuditSink.Shared), (catalog, services, _) =>
        {
            calls.Add((catalog, services));
            return AgentHost.Build(new CoreSettings(TestPaths.Agent(), new LlmSettings(), new EngineLimits()),
                new NoModelFactory(),
                catalog, services);
        });

        using var host = builder.Build();
        int beforeAsked = calls.Count;
        host.Services.GetRequiredService<AgentHostContext>();
        host.Services.GetRequiredService<AgentHostContext>();

        Assert.Multiple(() =>
        {
            Assert.That(beforeAsked, Is.Zero, "not built with the host");
            Assert.That(calls, Has.Count.EqualTo(1), "built once");
            Assert.That(calls[0].Catalog, Is.SameAs(host.Services.GetRequiredService<AgentCatalog>()));
            Assert.That(calls[0].Services, Is.SameAs(host.Services.GetRequiredService<HostServices>()));
        });
    }

    /// <summary>A model that is never asked.</summary>
    private sealed class NoModelFactory : ILlmClientFactory
    {
        /// <summary>The fake model.</summary>
        public IChatClient Create(LlmOptions options) => new FakeChatClient();
    }

    /// <summary>The host's context is a singleton built by a factory when first asked, never at start-up.</summary>
    [Test]
    public void TheContext_IsBuiltWhenFirstAsked()
    {
        var builder = Host.CreateApplicationBuilder([]);
        builder.AddLouisAgent(_ => { });

        var context = builder.Services.Single(service => service.ServiceType == typeof(AgentHostContext));

        Assert.Multiple(() =>
        {
            Assert.That(context.Lifetime, Is.EqualTo(ServiceLifetime.Singleton));
            Assert.That(context.ImplementationFactory, Is.Not.Null, "a factory, so nothing is built until asked");
            Assert.That(context.ImplementationInstance, Is.Null);
        });
    }

    /// <summary>A catalogue that breaks a rule stops <c>AddLouisAgent</c> itself, before the host is built.</summary>
    [Test]
    public void ABrokenCatalogue_StopsAddLouisAgentItself()
    {
        var builder = Host.CreateApplicationBuilder([]);

        Assert.Throws<AgentCatalogException>(() =>
            builder.AddLouisAgent(agent => agent.AddCatalog(AgentCatalog.CoreOnly).AddIdentity<NoIdentity>()));
    }

    /// <summary>
    /// A library outside core adds its part through the builder's <c>Services</c>, the host's own collection, as
    /// ASP.NET's AuthenticationBuilder does: what it registers is in the host once it is built, and
    /// <c>Console()</c> registers there the same way.
    /// </summary>
    [Test]
    public void APartALibraryRegistersThroughServices_IsInTheHost()
    {
        var builder = Host.CreateApplicationBuilder([]);
        var part = new LibrarysPart("from a library");

        builder.AddLouisAgent(agent => agent.Console().Services.AddSingleton(part));
        using var host = builder.Build();

        Assert.Multiple(() =>
        {
            Assert.That(host.Services.GetService<LibrarysPart>(), Is.SameAs(part));
            Assert.That(host.Services.GetService<IHostLifetime>(), Is.InstanceOf<ConsoleOwnedLifetime>());
        });
    }

    /// <summary>What a library outside core registers for its part.</summary>
    private sealed record LibrarysPart(string From);

    /// <summary>
    /// An identity type, which a whole catalogue beside it refuses before it is ever built.
    /// </summary>
    private sealed class NoIdentity : IAgentIdentity
    {
        /// <summary>Its name.</summary>
        public string Name => "none";

        /// <summary>No prompts.</summary>
        public IFileProvider Prompts { get; } = new NullFileProvider();

        /// <summary>No packs.</summary>
        public IReadOnlyList<string> Packs => [];
    }
}
