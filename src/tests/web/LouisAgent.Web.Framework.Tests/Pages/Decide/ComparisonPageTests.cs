using System.Text.Json;
using LouisAgent.Web.Docs;
using LouisAgent.Web.Framework.Content.Comparison;
using LouisAgent.Web.Framework.Content.Comparison.Parts;
using LouisAgent.Web.Framework.Pages.Decide;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Framework.Tests.Pages.Decide;

/// <summary>
/// F164.1, step 12: Comparison, at <c>/comparison</c>, sets louis-agent beside Microsoft Agent Framework and Semantic
/// Kernel (ADR 0110): each claim about louis-agent names the file that proves it, which the test finds, and the others'
/// cells say only what their own pages say, read on a date the page shows, with each page linked.
/// </summary>
public class ComparisonPageTests
{
    /// <summary>A context the framework's pages draw in: the docs' address their links read.</summary>
    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(DocsAddress.GitHub("bosbevk/louis-agent", "main"));
        return ctx;
    }

    /// <summary>It answers with its heading, the table of the three, and is in the menu.</summary>
    [Test]
    public void ThePage_SetsTheThreeSideBySide()
    {
        using var ctx = Context();

        var cut = ctx.Render<ComparisonPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo("A level above the parts."));
            Assert.That(cut.FindAll("th[scope=col]").Select(th => th.TextContent.Trim()),
                Is.SupersetOf(new[] { "louis-agent", "Microsoft Agent Framework", "Semantic Kernel" }));
            Assert.That(FrameworkContents.All.Pages.Select(entry => entry.Address), Does.Contain("/comparison"));
        });
    }

    /// <summary>Every claim about louis-agent names a file of the repo that proves it.</summary>
    [Test]
    public void EveryClaimOfOurs_NamesTheFileThatProvesIt()
    {
        Assert.Multiple(() =>
        {
            foreach (var claim in Comparisons.All)
                Assert.That(File.Exists(Path.Combine(TestPaths.RepoRoot, claim.Proof)),
                    $"{claim.Topic}: {claim.Proof}");
        });
    }

    /// <summary>
    /// The table tells the whole framework, not only its tools: how it is extended, its prompts, where you reach it,
    /// its guards and its sessions, and the website row says the site is built from parts (Louis, 2026-11-22: "but
    /// we have an whole blazor plugin arhitecture?").
    /// </summary>
    [Test]
    public void TheTable_TellsTheWholeFramework()
    {
        var topics = Comparisons.All.Select(claim => claim.Topic).ToList();
        var website = Comparisons.Claims[ComparisonTopic.AWebsiteWithTheAgent];

        Assert.Multiple(() =>
        {
            Assert.That(topics,
                Is.SupersetOf(new[]
                {
                    "How you extend it", "Prompts", "Where you reach it", "Guards", "Sessions and memory"
                }));
            Assert.That(website.Ours, Does.Contain("Blazor sites built from parts"));
        });
    }

    /// <summary>
    /// louis-agent is an AI bootstrap for .NET, a level above the agent parts the others give, so the page says so at
    /// the top, and the table names what comes with the app around the agent: its users and tenants, limits on what
    /// it spends, and how it is measured, the first two held to the file that does it.
    /// </summary>
    [Test]
    public void TheTable_SaysWhatComesWithTheApp()
    {
        using var ctx = Context();

        var cut = ctx.Render<ComparisonPage>();
        var topics = Comparisons.All.Select(claim => claim.Topic).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("section#top p.summary").TextContent, Does.Contain("an AI bootstrap for .NET"));
            Assert.That(topics, Is.SupersetOf(new[] { "Users and tenants", "Limits on spend", "Measuring an agent" }));
            Assert.That(Comparisons.Claims[ComparisonTopic.UsersAndTenants].Proof,
                Is.EqualTo("src/hosts/LouisAgent.Accounts/Tenants/TenantMiddleware.cs"));
            Assert.That(Comparisons.Claims[ComparisonTopic.LimitsOnSpend].Proof,
                Is.EqualTo("src/hosts/LouisAgent.Api.Budgets/Check/BudgetCheck.cs"));
        });
    }

    /// <summary>
    /// Agent Framework measures agents too, its own evaluation page says, so its cell says what that page says and
    /// the page is among the sources.
    /// </summary>
    [Test]
    public void AgentFrameworksEvaluation_IsFromItsOwnPage()
    {
        var measuring = Comparisons.Claims[ComparisonTopic.MeasuringAnAgent];

        Assert.Multiple(() =>
        {
            Assert.That(measuring.AgentFramework, Does.Contain("evaluation"));
            Assert.That(Comparisons.Sources.InOrder.Select(source => source.Address),
                Does.Contain("https://learn.microsoft.com/en-us/agent-framework/agents/evaluation"));
        });
    }

    /// <summary>
    /// The second row says what the first answer needs: one key or none for louis-agent, held to the settings file
    /// that says so, beside what the others' first samples start with (Louis, 2026-11-23: "this is the core of my
    /// framework it's ease of use").
    /// </summary>
    [Test]
    public void TheSecondRow_SaysWhatTheFirstAnswerNeeds()
    {
        var second = Comparisons.All[1];
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.RepoRoot, second.Proof)));
        var ollama = settings.RootElement.GetProperty("Llm").GetProperty("Profiles").GetProperty("ollama");

        Assert.Multiple(() =>
        {
            Assert.That(second.Topic, Is.EqualTo("What the first answer needs"));
            Assert.That(second.Ours, Does.Contain("no key at all with a local model"));
            Assert.That((ollama.GetProperty("Provider").GetString(), ollama.GetProperty("ApiKey").GetString()),
                Is.EqualTo(("ollama", "")), "the local model's profile holds no key");
            Assert.That(second.AgentFramework, Does.Contain("Azure"));
            Assert.That(second.SemanticKernel, Does.Contain("Azure"));
        });
    }

    /// <summary>
    /// Agent Framework's own hosting page offers Foundry or your own infrastructure (CL74, read 2026-11-29), so its
    /// "Where it runs" names both, and that page is among the sources.
    /// </summary>
    [Test]
    public void AgentFrameworksWhereItRuns_NamesBothOfItsChoices_FromItsHostingPage()
    {
        var runs = Comparisons.Claims[ComparisonTopic.WhereItRuns];

        Assert.Multiple(() =>
        {
            Assert.That(runs.AgentFramework, Does.Contain("Foundry").And.Contain("your own"));
            Assert.That(Comparisons.Sources.InOrder.Select(source => source.Address),
                Does.Contain("https://learn.microsoft.com/en-us/agent-framework/hosting/"));
        });
    }

    /// <summary>
    /// Agent Framework's workflow checkpoints are said on the sessions row (CL74), so the page they were read on is
    /// among the sources.
    /// </summary>
    [Test]
    public void AgentFrameworksCheckpoints_AreFromTheirOwnPage()
    {
        var sessions = Comparisons.Claims[ComparisonTopic.SessionsAndMemory];

        Assert.Multiple(() =>
        {
            Assert.That(sessions.AgentFramework, Does.Contain("workflow checkpoints"));
            Assert.That(Comparisons.Sources.InOrder.Select(source => source.Address),
                Does.Contain("https://learn.microsoft.com/en-us/agent-framework/workflows/checkpoints"));
        });
    }

    /// <summary>
    /// Our sessions survive a restart since F43.1, so the comparison says so, proved by the store's seam (FX250).
    /// </summary>
    [Test]
    public void OurSessions_SurviveARestart_ProvedByTheStore()
    {
        var sessions = Comparisons.Claims[ComparisonTopic.SessionsAndMemory];

        Assert.Multiple(() =>
        {
            Assert.That(sessions.Ours, Does.Contain("survive a restart").And.Not.Contain("planned"));
            Assert.That(sessions.Proof, Is.EqualTo("src/hosts/LouisAgent.Api/Sessions/Store/ISessionStore.cs"));
        });
    }

    /// <summary>The others' pages are linked, with the date they were read on, shown on the page.</summary>
    [Test]
    public void TheOthersPages_AreLinked_WithTheDayTheyWereRead()
    {
        using var ctx = Context();

        var cut = ctx.Render<ComparisonPage>();
        var links = cut.FindAll("section#sources a").Select(link => link.GetAttribute("href")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("section#sources").TextContent, Does.Contain(Comparisons.ReadOn));
            Assert.That(links, Is.SupersetOf(Comparisons.Sources.InOrder.Select(source => source.Address)));
        });
    }
}
