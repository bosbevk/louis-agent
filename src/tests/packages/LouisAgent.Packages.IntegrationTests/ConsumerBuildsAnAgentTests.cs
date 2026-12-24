using System.IO.Compression;
using System.Xml.Linq;
using static LouisAgent.Packages.IntegrationTests.PackedFramework;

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
    private const int PackageCount = 36;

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

    /// <summary>The folder the framework's web serves its own files from.</summary>
    private static readonly string Served = Path.Combine(TestPaths.RepoRoot, "src/web/LouisAgent.Web/wwwroot");

    /// <summary>
    /// The 36 pack; a package's framework dependency names the version of the project it referenced, as "this one or
    /// higher"; and a project outside restores the packages from the folder and runs an agent that answers.
    /// </summary>
    [Test]
    public void AProjectOutside_BuildsAnAgent_FromThePackagesAlone()
    {
        var packages = Directory.EnumerateFiles(Feed, "*.nupkg").ToList();
        Assert.That(packages, Has.Count.EqualTo(PackageCount));
        Assert.That(ReadDependencyVersion(Feed, "LouisAgent.Web", "LouisAgent.Abstractions"),
            Is.EqualTo(PackedVersion));
        // Each eval package names its neighbours at this run's version, never the old 0.1.0 on the feed.
        Assert.That(ReadDependencyVersion(Feed, "LouisAgent.Evals", "LouisAgent.Evals.Contracts"),
            Is.EqualTo(PackedVersion));
        Assert.That(ReadDependencyVersion(Feed, "LouisAgent.Evals", "LouisAgent.Api.Contracts"),
            Is.EqualTo(PackedVersion));
        Assert.That(ReadDependencyVersion(Feed, "LouisAgent.Api.Evals", "LouisAgent.Evals"), Is.EqualTo(PackedVersion));
        Assert.That(ReadDependencyVersion(Feed, "LouisAgent.Api.Evals.Testing", "LouisAgent.Api.Evals"),
            Is.EqualTo(PackedVersion));

        string consumer = WriteConsumer(Feed);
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
        string consumer = WriteAgentConsumer(Feed);
        string output = RunDotnet(consumer, "run");

        var restored = ListRestoredPackages(consumer);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain(AgentAnswer));
            Assert.That(output, Does.Contain("calculators held: 1"));
            Assert.That(restored, Does.Contain($"LouisAgent.Agents.Sample/{PackedVersion}"));
            Assert.That(restored, Does.Contain($"LouisAgent.Packs.Calculator/{PackedVersion}"));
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
        string consumer = WriteServerConsumer(Feed);
        string output = RunDotnet(consumer, "run");

        var restored = ListRestoredPackages(consumer);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain(ServerAnswer));
            Assert.That(output, Does.Contain("server calls: 1"));
            Assert.That(restored, Does.Contain($"LouisAgent.Core.Mcp/{PackedVersion}"));
        });
    }

    /// <summary>
    /// The web test helpers' package carries the recorded turns as content a consumer's build copies beside its
    /// tests, where SessionStreamFixture reads them.
    /// </summary>
    [Test]
    public void TheWebTestHelpers_CarryTheirRecordings_IntoAConsumersOutput()
    {
        using var archive = ZipFile.OpenRead(Path.Combine(Feed, $"LouisAgent.Web.Testing.{PackedVersion}.nupkg"));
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
    /// A site outside compiles the framework's own Sass from the package, as a product's styles do, and the sheet of
    /// the fonts names every font the framework carries for all sites.
    /// </summary>
    [Test]
    public void ASiteOutside_CompilesTheFrameworksSass_FromThePackage()
    {
        string site = WriteStyledSite("site", "LouisAgent.Web",
            "@forward \"web/settings/colours\";\n@forward \"web/settings/fonts\";\n");

        RunDotnet(site, "build");

        // The showroom's faces come with a sheet of their own.
        var fonts = ListCarriedFiles("fonts")
            .Where(file => file.EndsWith(".woff2", StringComparison.Ordinal) && !file.Contains("/showroom/"))
            .ToList();
        string css = File.ReadAllText(Path.Combine(site, "wwwroot", "css", "app.css"));

        Assert.Multiple(() =>
        {
            Assert.That(fonts, Is.Not.Empty, "the carried fonts were found");
            Assert.That(fonts.Where(font => !css.Contains($"_content/LouisAgent.Web/{font}")), Is.Empty,
                "the compiled sheet names each");
        });
    }

    /// <summary>
    /// The framework web's package holds every script, style and font it carries from others, their licences too, byte
    /// for byte as they are here.
    /// </summary>
    [Test]
    public void TheWebsPackage_HoldsEveryCarriedFile_ByteForByte()
    {
        var libraries = ListCarriedFiles("lib");
        var fonts = ListCarriedFiles("fonts");
        using var archive = ZipFile.OpenRead(Path.Combine(Feed, $"LouisAgent.Web.{PackedVersion}.nupkg"));
        var missing = libraries.Concat(fonts).Where(file => !IsPackedAsItIs(archive, file));

        Assert.Multiple(() =>
        {
            Assert.That(libraries, Is.Not.Empty, "the carried libraries were found");
            Assert.That(fonts, Is.Not.Empty, "the carried fonts were found");
            Assert.That(missing, Is.Empty, "the package holds each as it is here");
        });
    }

    /// <summary>The files under one folder the framework's web serves, each by its path there.</summary>
    private static List<string> ListCarriedFiles(string folder) =>
    [
        .. Directory.EnumerateFiles(Path.Combine(Served, folder), "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Served, file).Replace('\\', '/'))
    ];

    /// <summary>Whether the package holds a served file with the same bytes as the source's.</summary>
    private static bool IsPackedAsItIs(ZipArchive archive, string file)
    {
        var entry = archive.GetEntry($"staticwebassets/{file}");
        if (entry is null) return false;

        using var packed = entry.Open();
        using var bytes = new MemoryStream();
        packed.CopyTo(bytes);
        return bytes.ToArray().AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(Served, file)));
    }

    /// <summary>
    /// A site outside takes the themes' package, compiles all three themes, light and dark, and the package holds a
    /// file for every drawing the compiled sheets name.
    /// </summary>
    [Test]
    public void ASiteOutside_WearsTheThemes_DrawingsIncluded_FromThePackage()
    {
        string[] sheets =
        [
            "theme-glass/dark", "theme-glass/light", "theme-flat/dark", "theme-flat/light",
            "theme-after-hours/dark", "theme-after-hours/light"
        ];
        var forwards = sheets.Prepend("web/settings/surfaces").Prepend("web/settings/colours")
            .Select(sheet => $"@forward \"{sheet}\";\n");
        string site = WriteStyledSite("themed-site", "LouisAgent.Web.Themes", string.Concat(forwards));

        RunDotnet(site, "build");

        var drawings = ListNamedDrawings(File.ReadAllText(Path.Combine(site, "wwwroot", "css", "app.css")));
        using var archive = ZipFile.OpenRead(Path.Combine(Feed, $"LouisAgent.Web.Themes.{PackedVersion}.nupkg"));
        var missing = drawings.Where(drawing => archive.GetEntry($"staticwebassets/{drawing}") is null);

        Assert.Multiple(() =>
        {
            Assert.That(drawings, Does.Contain("glass/dark/pane-rest.svg").And.Contain("after-hours/light/sky.svg"),
                "the sheets name their drawings");
            Assert.That(missing, Is.Empty, "the package holds every drawing its sheets name");
        });
    }

    /// <summary>The themes' files a compiled sheet asks a page to fetch, each by its path in the themes.</summary>
    private static List<string> ListNamedDrawings(string css) =>
    [
        .. css.Split("/_content/LouisAgent.Web.Themes/").Skip(1)
            .Select(rest => rest[..rest.IndexOfAny(['?', '"', ')'])])
            .Distinct()
    ];

    /// <summary>
    /// A site outside the repository that takes one of the framework's styled packages and compiles the sheet it is
    /// given, with the framework's Sass where the package unpacks it.
    /// </summary>
    private static string WriteStyledSite(string name, string package, string sheet)
    {
        string site = Path.Combine(Root, name);
        Directory.CreateDirectory(Path.Combine(site, "Styles"));
        WriteSources(site, Feed);

        var references = new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", "AspNetCore.SassCompiler"),
                new XAttribute("Version", SassCompilerVersion), new XAttribute("PrivateAssets", "all")),
            new XElement("PackageReference", new XAttribute("Include", package),
                new XAttribute("Version", PackedVersion)));
        var properties = new XElement("PropertyGroup", new XElement("TargetFramework", TargetFramework));
        new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), properties, references)
            .Save(Path.Combine(site, "Site.csproj"));
        File.WriteAllText(Path.Combine(site, "sasscompiler.json"), """
            { "Source": "Styles", "Target": "wwwroot/css", "GenerateScopedCss": false,
              "IncludePaths": [ "obj/framework-sass" ] }
            """);
        File.WriteAllText(Path.Combine(site, "Styles", "app.scss"), sheet);
        return site;
    }

    /// <summary>The version a package's nuspec names for one of its dependencies.</summary>
    private string ReadDependencyVersion(string feed, string package, string dependency)
    {
        using var archive = ZipFile.OpenRead(Path.Combine(feed, $"{package}.{PackedVersion}.nupkg"));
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
        string project = Path.Combine(Root, "consumer");
        Directory.CreateDirectory(project);
        WriteSources(project, feed);

        var properties = BuildConsoleProperties();
        var references = new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Core"),
                new XAttribute("Version", PackedVersion)),
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Testing"),
                new XAttribute("Version", PackedVersion)));
        new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), properties, references)
            .Save(Path.Combine(project, "Consumer.csproj"));

        // The program the workflow writes to check a release from outside, so it is built against today's code too.
        var workflowFiles = ReadWorkflowFiles("consume");
        Assert.That(workflowFiles, Does.ContainKey("Program.cs"), "the workflow writes no Program.cs");
        File.WriteAllText(Path.Combine(project, "Program.cs"), workflowFiles["Program.cs"]);
        return project;
    }

    /// <summary>
    /// A console program outside the repository that installs the sample agent's package, adds both sample agents with
    /// one line each, and asks the first on a scripted model that calls its own pack's tool.
    /// </summary>
    private string WriteAgentConsumer(string feed)
    {
        string project = Path.Combine(Root, "agent-consumer");
        Directory.CreateDirectory(project);
        WriteSources(project, feed);

        var properties = BuildConsoleProperties();
        var references = new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Agents.Sample"),
                new XAttribute("Version", PackedVersion)),
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Testing"),
                new XAttribute("Version", PackedVersion)));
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
        string project = Path.Combine(Root, "server-consumer");
        Directory.CreateDirectory(project);
        WriteSources(project, feed);

        var properties = BuildConsoleProperties();
        var references = new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Core.Mcp"),
                new XAttribute("Version", PackedVersion)),
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Testing"),
                new XAttribute("Version", PackedVersion)),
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
}
