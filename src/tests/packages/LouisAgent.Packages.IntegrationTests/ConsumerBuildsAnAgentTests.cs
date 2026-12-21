using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;

namespace LouisAgent.Packages.IntegrationTests;

/// <summary>
/// The framework packed into a folder is all a project outside the repository needs to build an agent, or to
/// install one. Each run packs a version of its own, so NuGet's cache on this machine never
/// hands back an older copy.
/// </summary>
[Category("Integration")]
public class ConsumerBuildsAnAgentTests
{
    /// <summary>How many packages the framework ships (PackagesTests holds which).</summary>
    private const int PackageCount = 34;

    /// <summary>
    /// What the Consume packages workflow's program prints: its agent's answer, through the fake chat client.
    /// </summary>
    private const string Answer = "hello from the packages";

    /// <summary>What the sample agent's own pack answers, so the output shows its tool ran.</summary>
    private const string AgentAnswer = "hello from the sample agent's own pack";

    /// <summary>
    /// What the outside project's own server answers its tool with, so the output shows the call reached it.
    /// </summary>
    private const string ServerAnswer = "seen by the server outside";

    /// <summary>The Sass compiler the framework's sites use, the version they name.</summary>
    private const string SassCompilerVersion = "1.107.1";

    /// <summary>
    /// The MCP SDK's ASP.NET Core package the outside server is built on, the version the framework names.
    /// </summary>
    private const string McpAspNetCoreVersion = "2.4.1";

    /// <summary>The .NET every project outside is built for, the framework's own.</summary>
    private const string TargetFramework = "net11.0";

    /// <summary>
    /// How much of the run's version is kept: <c>0.0.0-local.</c> and the first 16 hex digits of a new GUID.
    /// </summary>
    private const int VersionLength = 28;

    /// <summary>This class's own folder, the feed and the consumers in it.</summary>
    private string _root = null!;

    /// <summary>The version this run packs at, one no other run has.</summary>
    private string _version = null!;

    /// <summary>The folder the packages are packed into, the consumers' only feed of ours.</summary>
    private string _feed = null!;

    /// <summary>
    /// The 34 packed once for the class into a folder of its own, at a version no other run has.
    /// </summary>
    [OneTimeSetUp]
    public void Pack()
    {
        _root = Directory.CreateTempSubdirectory("louis-packages-").FullName;
        // Sixteen hex digits of a new GUID are enough that no two runs share a version.
        _version = $"0.0.0-local.{Guid.NewGuid():N}"[..VersionLength];
        _feed = Path.Combine(_root, "feed");
        RunDotnet(TestPaths.RepoRoot, "pack", "louis-agent-solution.sln", "-o", _feed,
            $"-p:MinVerVersionOverride={_version}");
    }

    /// <summary>Deletes the folder, whatever happened.</summary>
    [OneTimeTearDown]
    public void Tidy() => Directory.Delete(_root, recursive: true);

    /// <summary>
    /// The 34 pack; a package's framework dependency names the version of the project it referenced, as "this one or
    /// higher"; and a project outside restores the packages from the folder and runs an agent that answers.
    /// </summary>
    [Test]
    public void AProjectOutside_BuildsAnAgent_FromThePackagesAlone()
    {
        var packages = Directory.EnumerateFiles(_feed, "*.nupkg").ToList();
        Assert.That(packages, Has.Count.EqualTo(PackageCount));
        Assert.That(ReadDependencyVersion(_feed, "LouisAgent.Web", "LouisAgent.Abstractions"), Is.EqualTo(_version));
        // Each eval package names its neighbours at this run's version, never the old 0.1.0 on the feed.
        Assert.That(ReadDependencyVersion(_feed, "LouisAgent.Evals", "LouisAgent.Evals.Contracts"),
            Is.EqualTo(_version));
        Assert.That(ReadDependencyVersion(_feed, "LouisAgent.Evals", "LouisAgent.Api.Contracts"),
            Is.EqualTo(_version));
        Assert.That(ReadDependencyVersion(_feed, "LouisAgent.Api.Evals", "LouisAgent.Evals"), Is.EqualTo(_version));
        Assert.That(ReadDependencyVersion(_feed, "LouisAgent.Api.Evals.Testing", "LouisAgent.Api.Evals"),
            Is.EqualTo(_version));

        string consumer = WriteConsumer(_feed);
        string output = RunDotnet(consumer, "run");

        Assert.That(output, Does.Contain(Answer));
    }

    /// <summary>
    /// A project outside the repository installs an agent's package from the feed and adds it with one line: the
    /// agent answers with its own pack's tool, and a second agent that shares the calculator loads beside it with the
    /// calculator held once. The agent and the calculator it depends on are restored from the feed as packages, at
    /// this run's version, never as a reference to a project here.
    /// </summary>
    [Test]
    public void AProjectOutside_InstallsAnAgent_AndAddsItWithOneLine()
    {
        string consumer = WriteAgentConsumer(_feed);
        string output = RunDotnet(consumer, "run");

        var restored = ListRestoredPackages(consumer);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain(AgentAnswer));
            Assert.That(output, Does.Contain("calculators held: 1"));
            Assert.That(restored, Does.Contain($"LouisAgent.Agents.Sample/{_version}"));
            Assert.That(restored, Does.Contain($"LouisAgent.Packs.Calculator/{_version}"));
        });
    }

    /// <summary>
    /// A project outside the repository takes <c>LouisAgent.Core.Mcp</c> from its package, names a server in its
    /// settings beside the one line that adds it, and its agent calls the server's tool: the server hears the call
    /// once, and the package comes from the feed at this run's version, never as a project here.
    /// </summary>
    [Test]
    public void AProjectOutside_UsesAServersTool_FromThePackage()
    {
        string consumer = WriteServerConsumer(_feed);
        string output = RunDotnet(consumer, "run");

        var restored = ListRestoredPackages(consumer);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain(ServerAnswer));
            Assert.That(output, Does.Contain("server calls: 1"));
            Assert.That(restored, Does.Contain($"LouisAgent.Core.Mcp/{_version}"));
        });
    }

    /// <summary>
    /// The web test helpers' package carries the recorded turns as content a consumer's build copies beside its
    /// tests, where SessionStreamFixture reads them.
    /// </summary>
    [Test]
    public void TheWebTestHelpers_CarryTheirRecordings_IntoAConsumersOutput()
    {
        using var archive = ZipFile.OpenRead(Path.Combine(_feed, $"LouisAgent.Web.Testing.{_version}.nupkg"));
        using var nuspec = archive.GetEntry("LouisAgent.Web.Testing.nuspec")!.Open();
        var copiedToOutput = XDocument.Load(nuspec).Descendants()
            .Select(element => (string?)element.Attribute("copyToOutput")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(archive.GetEntry("contentFiles/any/any/Fixtures/session-stream.sse"), Is.Not.Null);
            Assert.That(archive.GetEntry("contentFiles/any/any/Fixtures/ask-agent.sse"), Is.Not.Null);
            Assert.That(copiedToOutput, Has.Some.EqualTo("true"));
        });
    }

    /// <summary>
    /// A site outside compiles the framework's own Sass from the package, as a product's styles do: the package unpacks
    /// it into the site's <c>obj/framework-sass/</c>, which the site names as its include path.
    /// </summary>
    [Test]
    public void ASiteOutside_CompilesTheFrameworksSass_FromThePackage()
    {
        string site = Path.Combine(_root, "site");
        Directory.CreateDirectory(Path.Combine(site, "Styles"));
        WriteSources(site, _feed);

        var references = new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", "AspNetCore.SassCompiler"),
                new XAttribute("Version", SassCompilerVersion), new XAttribute("PrivateAssets", "all")),
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Web"),
                new XAttribute("Version", _version)));
        var properties = new XElement("PropertyGroup", new XElement("TargetFramework", TargetFramework));
        new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), properties, references)
            .Save(Path.Combine(site, "Site.csproj"));
        File.WriteAllText(Path.Combine(site, "sasscompiler.json"), """
            { "Source": "Styles", "Target": "wwwroot/css", "GenerateScopedCss": false,
              "IncludePaths": [ "obj/framework-sass" ] }
            """);
        File.WriteAllText(Path.Combine(site, "Styles", "app.scss"), "@forward \"web/settings/colours\";\n");

        RunDotnet(site, "build");

        Assert.That(File.Exists(Path.Combine(site, "wwwroot", "css", "app.css")), Is.True,
            "the site's styles compiled");
    }

    /// <summary>The version a package's nuspec names for one of its dependencies.</summary>
    private string ReadDependencyVersion(string feed, string package, string dependency)
    {
        using var archive = ZipFile.OpenRead(Path.Combine(feed, $"{package}.{_version}.nupkg"));
        using var nuspec = archive.GetEntry($"{package}.nuspec")!.Open();
        return XDocument.Load(nuspec).Descendants().First(element =>
                element.Name.LocalName == "dependency" && (string?)element.Attribute("id") == dependency)
            .Attribute("version")!.Value;
    }

    /// <summary>
    /// A console project outside the repository that knows only the folder of packages and nuget.org: it builds an
    /// agent on the fake chat client and prints its answer.
    /// </summary>
    private string WriteConsumer(string feed)
    {
        string project = Path.Combine(_root, "consumer");
        Directory.CreateDirectory(project);
        WriteSources(project, feed);

        var properties = BuildConsoleProperties();
        var references = new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Core"),
                new XAttribute("Version", _version)),
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Testing"),
                new XAttribute("Version", _version)));
        new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), properties, references)
            .Save(Path.Combine(project, "Consumer.csproj"));

        File.WriteAllText(Path.Combine(project, "Program.cs"), ReadWorkflowProgram());
        return project;
    }

    /// <summary>
    /// The program the Consume packages workflow writes to check a release from outside, read from its file, so that
    /// program is built against today's code on every pull request and can't fall behind it.
    /// </summary>
    private static string ReadWorkflowProgram()
    {
        string[] lines = File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, ".github/workflows/consume-packages.yml"));

        // The program is the shell's heredoc: the lines after the one that starts it, up to its closing word.
        int start = Array.FindIndex(lines, line => line.Trim() == "cat > Program.cs <<'EOF'") + 1;
        Assert.That(start, Is.Positive, "the workflow writes no Program.cs");
        int end = Array.FindIndex(lines, start, line => line.Trim() == "EOF");
        Assert.That(end, Is.GreaterThan(start), "the workflow's Program.cs has no closing EOF");
        string[] program = lines[start..end];
        var written = program.Where(line => line.Trim().Length > 0).ToList();
        Assert.That(written, Is.Not.Empty, "the workflow's Program.cs is empty");

        // Takes the smallest indent of the program's lines off every line, and leaves a blank line empty.
        int indent = written.Min(line => line.Length - line.TrimStart().Length);
        return string.Join('\n', program.Select(line => line.Length > indent ? line[indent..] : ""));
    }

    /// <summary>The settings every console project outside shares: a program, on the framework's .NET.</summary>
    private static XElement BuildConsoleProperties() =>
        new("PropertyGroup", new XElement("OutputType", "Exe"), new XElement("TargetFramework", TargetFramework),
            new XElement("ImplicitUsings", "enable"), new XElement("Nullable", "enable"));

    /// <summary>
    /// A console program outside the repository that installs the sample agent's package, adds both sample agents with
    /// one line each, and asks the first on a scripted model that calls its own pack's tool.
    /// </summary>
    private string WriteAgentConsumer(string feed)
    {
        string project = Path.Combine(_root, "agent-consumer");
        Directory.CreateDirectory(project);
        WriteSources(project, feed);

        var properties = BuildConsoleProperties();
        var references = new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Agents.Sample"),
                new XAttribute("Version", _version)),
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Testing"),
                new XAttribute("Version", _version)));
        new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), properties, references)
            .Save(Path.Combine(project, "AgentConsumer.csproj"));

        File.WriteAllText(Path.Combine(project, "Program.cs"), """
            using LouisAgent.Agents.Sample;
            using LouisAgent.Core.Config;
            using LouisAgent.Core.Config.Limits;
            using LouisAgent.Core.Config.Settings;
            using LouisAgent.Core.Hosting;
            using LouisAgent.Core.Hosting.Builder;
            using LouisAgent.Core.Llm;
            using LouisAgent.Testing;
            using LouisAgent.Testing.Audit;
            using Microsoft.Extensions.AI;

            var catalog = new LouisAgentBuilder().AddSampleAgent().AddSecondSampleAgent().BuildCatalog();

            var greet = new FunctionCallContent("call_1", "Greet", new Dictionary<string, object?>());
            var model = new FakeChatClient(
                _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [greet])),
                messages => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                    messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Last().Result?.ToString())));
            var options = new AgentOptions { WorkspaceRoot = Environment.CurrentDirectory, RatesUrl = null };
            var settings = new CoreSettings(options, new LlmSettings(), new EngineLimits());
            var host = AgentHost.Build(settings, new GivenModel(model), catalog, InMemoryAuditSink.Services);

            var engine = host.Engines.GetOrCreate(catalog.ToolsetsOf(catalog.Identity("sample")!));
            Console.WriteLine(await engine.ProcessPromptAsync(engine.StartConversation(), "hello"));
            Console.WriteLine($"calculators held: {catalog.Packs.Count(pack => pack.Name == "calculator")}");

            sealed class GivenModel(IChatClient model) : ILlmClientFactory
            {
                public IChatClient Create(LlmOptions options) => model;
            }
            """);
        return project;
    }

    /// <summary>
    /// A console program outside the repository that serves one tool over MCP on a free port of this machine, names
    /// that server in its settings with the hash of its list, adds the servers with one line, and has an agent on a
    /// scripted model call the tool. It prints what the agent read and how many calls the server got.
    /// </summary>
    private string WriteServerConsumer(string feed)
    {
        string project = Path.Combine(_root, "server-consumer");
        Directory.CreateDirectory(project);
        WriteSources(project, feed);

        var properties = BuildConsoleProperties();
        var references = new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Core.Mcp"),
                new XAttribute("Version", _version)),
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Testing"),
                new XAttribute("Version", _version)),
            new XElement("PackageReference", new XAttribute("Include", "ModelContextProtocol.AspNetCore"),
                new XAttribute("Version", McpAspNetCoreVersion)));
        new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk.Web"), properties, references)
            .Save(Path.Combine(project, "ServerConsumer.csproj"));

        File.WriteAllText(Path.Combine(project, "Program.cs"), $$"""
            using LouisAgent.Core.Agent.Catalog;
            using LouisAgent.Core.Config;
            using LouisAgent.Core.Config.Limits;
            using LouisAgent.Core.Config.Settings;
            using LouisAgent.Core.Hosting;
            using LouisAgent.Core.Hosting.Builder;
            using LouisAgent.Core.Llm;
            using LouisAgent.Core.Mcp;
            using LouisAgent.Core.Mcp.Listing;
            using LouisAgent.Testing;
            using LouisAgent.Testing.Audit;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.Extensions.AI;
            using Microsoft.Extensions.Configuration;
            using Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.Hosting;
            using ModelContextProtocol.AspNetCore;
            using ModelContextProtocol.Protocol;

            // The server: one tool that only reads, on a free port of this machine.
            var look = new Tool { Name = "look", Annotations = new ToolAnnotations { ReadOnlyHint = true } };
            int serverCalls = 0;
            var serverBuilder = WebApplication.CreateSlimBuilder();
            serverBuilder.Logging.ClearProviders();
            serverBuilder.WebHost.UseUrls("http://127.0.0.1:0");
            serverBuilder.Services.AddMcpServer()
                .WithHttpTransport(http => http.SessionMode = HttpServerSessionMode.Stateless)
                .WithListToolsHandler((_, _) => ValueTask.FromResult(new ListToolsResult { Tools = [look] }))
                .WithCallToolHandler((_, _) =>
                {
                    Interlocked.Increment(ref serverCalls);
                    return ValueTask.FromResult(new CallToolResult
                    {
                        Content = [new TextContentBlock { Text = "{{ServerAnswer}}" }]
                    });
                });
            await using var server = serverBuilder.Build();
            server.MapMcp("/mcp");
            await server.StartAsync();
            string address = $"http://127.0.0.1:{new Uri(server.Urls.Single()).Port}/mcp";

            // The host: the server named in its settings with the hash of what a person read, and one line to add it.
            string hash = ServerToolsHash.Of([look], ["look"]).Value;
            var bare = new HostApplicationBuilderSettings { DisableDefaults = true };
            var builder = Host.CreateApplicationBuilder(bare);
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["McpServers:Servers:gate:Address"] = address,
                ["McpServers:Servers:gate:Trusted"] = "true",
                ["McpServers:Servers:gate:Hash"] = hash,
                ["McpServers:Servers:gate:Tools:0"] = "look",
            });
            builder.AddLouisAgent(agent =>
            {
                agent.Audit(new InMemoryAuditSink());
                agent.AddMcpServers();
            });
            using var host = builder.Build();
            await host.StartAsync();

            // An agent on a scripted model that calls the server's tool and says what it read.
            var call = new FunctionCallContent("call_1", "gate_look", new Dictionary<string, object?>());
            var model = new FakeChatClient(
                _ => new ChatResponse(new ChatMessage(ChatRole.Assistant, [call])),
                messages => new ChatResponse(new ChatMessage(ChatRole.Assistant,
                    messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Last().Result?.ToString())));
            var options = new AgentOptions { WorkspaceRoot = Environment.CurrentDirectory, RatesUrl = null };
            var settings = new CoreSettings(options, new LlmSettings(), new EngineLimits());
            var context = AgentHost.Build(host.Services.GetRequiredService<AgentCatalog>(),
                host.Services.GetRequiredService<HostServices>(), settings, new GivenModel(model));

            var engine = context.Engines.GetOrCreate(["gate"]);
            Console.WriteLine(await engine.ProcessPromptAsync(engine.StartConversation(), "look"));
            Console.WriteLine($"server calls: {serverCalls}");

            sealed class GivenModel(IChatClient model) : ILlmClientFactory
            {
                public IChatClient Create(LlmOptions options) => model;
            }
            """);
        return project;
    }

    /// <summary>
    /// The packages a project restored, each as "id/version", read from its <c>obj/project.assets.json</c>, where NuGet
    /// writes every library it resolved and whether it came as a package or a project.
    /// </summary>
    private static IReadOnlyList<string> ListRestoredPackages(string project)
    {
        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(project, "obj", "project.assets.json")));
        return
        [
            .. assets.RootElement.GetProperty("libraries").EnumerateObject()
                .Where(library => library.Value.GetProperty("type").GetString() == "package")
                .Select(library => library.Name)
        ];
    }

    /// <summary>A nuget.config that knows only the folder of packages and nuget.org.</summary>
    private static void WriteSources(string project, string feed)
    {
        var sources = new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "framework"), new XAttribute("value", feed)),
            new XElement("add", new XAttribute("key", "nuget.org"),
                new XAttribute("value", "https://api.nuget.org/v3/index.json")));
        new XElement("configuration", sources).Save(Path.Combine(project, "nuget.config"));
    }

    /// <summary>
    /// Runs dotnet with its arguments as a list and hands back what it printed, failing with it if it failed. No
    /// build helper is left behind: MSBuild otherwise keeps a worker alive for 15 minutes, and that worker holds our
    /// output pipes open, so reading them doesn't end until the worker does.
    /// </summary>
    private static string RunDotnet(string folder, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        start.ArgumentList.Add("-nodeReuse:false");

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        process.WaitForExit();

        Assert.That(process.ExitCode, Is.Zero,
            $"dotnet {string.Join(' ', arguments)}\n{output.Result}\n{errors.Result}");
        return output.Result;
    }
}
