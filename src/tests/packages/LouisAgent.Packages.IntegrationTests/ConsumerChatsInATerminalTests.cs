using System.IO.Compression;
using System.Xml.Linq;
using static LouisAgent.Packages.IntegrationTests.PackedFramework;

namespace LouisAgent.Packages.IntegrationTests;

/// <summary>
/// A program outside the repository takes the terminal's chat from the packed folder alone and answers a question
/// with it, on the one toolset it names.
/// </summary>
[Category("Integration")]
public class ConsumerChatsInATerminalTests
{
    /// <summary>What the program's scripted model answers.</summary>
    private const string Answer = "hello from the terminal";

    /// <summary>What the program says before the answer.</summary>
    private const string Opening = "the web toolset alone";

    /// <summary>
    /// The program is asked one question on its command line: it says its opening, prints the answer, and its model
    /// was offered the web toolset's tools and the clock, though its catalogue holds more. The chat comes from the
    /// folder as a package, at this run's version, and so does what shows a line, which says no with no chat open.
    /// </summary>
    [Test]
    public void AProgramOutside_AnswersAQuestion_OnTheToolsetItNames()
    {
        string program = WriteProgram("terminal-consumer");
        RunDotnet(program, "build");
        string output = RunDotnet(program, "run", "--no-build", "--", "hello");

        var restored = ListRestoredPackages(program);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain(Answer));
            Assert.That(output, Does.Contain(Opening));
            Assert.That(output, Does.Contain("offered: [FetchUrl GetToday ReadRenderedPage]"));
            Assert.That(output, Does.Contain("shown: False").And.Not.Contain("The gate is open"));
            Assert.That(restored, Does.Contain($"LouisAgent.Cli/{PackedVersion}"));
        });
    }

    /// <summary>
    /// What draws the chat is the package's own affair. The program gets it to run with, but can't compile a line
    /// against it, so the package can draw with something else one day and break no program.
    /// </summary>
    [Test]
    public void AProgramOutside_GetsWhatDrawsTheChat_ButCantCompileAgainstIt()
    {
        string program = WriteProgram("terminal-consumer-drawing");
        string drawing = Path.Combine(program, "Drawing.cs");
        File.WriteAllText(drawing, """
            static class Drawing
            {
                public static object Draw() => new Spectre.Console.Text("mine");
            }
            """);

        bool compiled = TryRunDotnet(program, out string printed, "build");
        File.Delete(drawing);
        RunDotnet(program, "build", "-o", "built");

        string[] built = [.. Directory.EnumerateFiles(Path.Combine(program, "built")).Select(Path.GetFileName)!];
        Assert.Multiple(() =>
        {
            Assert.That(compiled, Is.False, "a line that names Spectre");
            Assert.That(printed, Does.Contain("Drawing.cs").And.Contain("error CS").And.Contain("'Spectre'"));
            Assert.That(built, Does.Contain("Spectre.Console.dll").And.Contain("Spectre.Console.Ansi.dll"));
            Assert.That(ReadExcluded("LouisAgent.Cli", "Spectre.Console"), Does.Contain("Compile"));
        });
    }

    /// <summary>What a package says a program gets none of, from one of the packages it brings.</summary>
    private static string ReadExcluded(string package, string brought)
    {
        using var packed = ZipFile.OpenRead(Path.Combine(Feed, $"{package}.{PackedVersion}.nupkg"));
        using var specification = packed.GetEntry($"{package}.nuspec")!.Open();
        var dependency = XDocument.Load(specification).Descendants()
            .Single(element => element.Name.LocalName == "dependency" && element.Attribute("id")?.Value == brought);
        return dependency.Attribute("exclude")?.Value ?? "";
    }

    /// <summary>
    /// Writes the program, its settings beside it: a host composed on the builder with a provider of its own and the
    /// test toolsets, run as a chat on one of them under a look of its own, which then prints the tools its model was
    /// offered.
    /// </summary>
    private static string WriteProgram(string folder)
    {
        string project = Path.Combine(Root, folder);
        Directory.CreateDirectory(project);
        WriteSources(project, Feed);

        var references = new XElement("ItemGroup",
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Cli"),
                new XAttribute("Version", PackedVersion)),
            new XElement("PackageReference", new XAttribute("Include", "LouisAgent.Testing"),
                new XAttribute("Version", PackedVersion)));
        new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), BuildConsoleProperties(), references)
            .Save(Path.Combine(project, "TerminalConsumer.csproj"));

        // No rates address, so the program asks the network for nothing.
        File.WriteAllText(Path.Combine(project, "appsettings.json"), """
            {
              "Agent": { "RatesUrl": "" },
              "Llm": { "Profile": "given", "Profiles": { "given": { "Provider": "given", "Alias": "given" } } }
            }
            """);
        File.WriteAllText(Path.Combine(project, "Program.cs"), $$"""
            using LouisAgent.Cli;
            using LouisAgent.Cli.Lines;
            using LouisAgent.Cli.Looks;
            using LouisAgent.Core.Config;
            using LouisAgent.Core.Hosting.Builder;
            using LouisAgent.Core.Llm.Providers;
            using LouisAgent.Testing;
            using LouisAgent.Testing.Audit;
            using Microsoft.Extensions.AI;
            using Microsoft.Extensions.DependencyInjection;
            using Microsoft.Extensions.Hosting;

            var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "{{Answer}}")));

            var builder = Host.CreateApplicationBuilder();
            builder.AddLouisAgent(agent => agent.Provider(new GivenProvider(model)).Console().ChatLines()
                .Audit(InMemoryAuditSink.Shared).AddCatalog(TestTools.Catalog));
            var look = new CliLook
            {
                Name = "Outside",
                Status =
                [
                    new CliStatus("Camera", "ok")
                    {
                        Level = CliStatusLevel.Good,
                        Note = "real"
                    },
                    new CliStatus("Horn", "off")
                ]
            };
            var host = builder.Build();
            // A question on the command line opens no chat, so there is none to show a line in.
            bool isShown = host.Services.GetRequiredService<ChatLines>().TryShow("The gate is open");
            await host.RunCliAsync(args, ["web"], "{{Opening}}", look);

            Console.WriteLine($"shown: {isShown}");
            Console.WriteLine($"offered: [{string.Join(' ', model.ToolNamesSent.Single().Order())}]");

            sealed class GivenProvider(IChatClient model) : ILlmProvider
            {
                public string Name => "given";

                public IChatClient Create(LlmOptions options) => model;
            }
            """);
        return project;
    }
}
