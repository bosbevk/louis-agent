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
    /// folder as a package, at this run's version.
    /// </summary>
    [Test]
    public void AProgramOutside_AnswersAQuestion_OnTheToolsetItNames()
    {
        string program = WriteProgram();
        RunDotnet(program, "build");
        string output = RunDotnet(program, "run", "--no-build", "--", "hello");

        var restored = ListRestoredPackages(program);
        Assert.Multiple(() =>
        {
            Assert.That(output, Does.Contain(Answer));
            Assert.That(output, Does.Contain(Opening));
            Assert.That(output, Does.Contain("offered: [FetchUrl GetToday ReadRenderedPage]"));
            Assert.That(restored, Does.Contain($"LouisAgent.Cli/{PackedVersion}"));
        });
    }

    /// <summary>
    /// Writes the program, its settings beside it: a host composed on the builder with a provider of its own and the
    /// test toolsets, run as a chat on one of them, which then prints the tools its model was offered.
    /// </summary>
    private static string WriteProgram()
    {
        string project = Path.Combine(Root, "terminal-consumer");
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
            using LouisAgent.Core.Config;
            using LouisAgent.Core.Hosting.Builder;
            using LouisAgent.Core.Llm.Providers;
            using LouisAgent.Testing;
            using LouisAgent.Testing.Audit;
            using Microsoft.Extensions.AI;
            using Microsoft.Extensions.Hosting;

            var model = new FakeChatClient(_ => new ChatResponse(new ChatMessage(ChatRole.Assistant, "{{Answer}}")));

            var builder = Host.CreateApplicationBuilder();
            builder.AddLouisAgent(agent => agent.Provider(new GivenProvider(model)).Console()
                .Audit(InMemoryAuditSink.Shared).AddCatalog(TestTools.Catalog));
            await builder.Build().RunCliAsync(args, ["web"], "{{Opening}}");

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
