using LouisAgent.Testing.Secrets;
using LouisAgent.Web.Docs;
using LouisAgent.Web.Framework.Content;
using LouisAgent.Web.Framework.Pages;
using LouisAgent.Web.Text;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Web.Framework.Tests.Pages;

/// <summary>
/// Getting started, at <c>/getting-started</c>, shows a program of your own in a few lines, what it
/// loads, whose is what, and where it reads its settings. Its program and its lists are the coding agent's real ones,
/// read from the files, so the page can't drift from the code.
/// </summary>
public class GettingStartedPageTests
{
    /// <summary>The coding agent's terminal program, which the steps run.</summary>
    private const string CliFolder = "demos/louis-agent/hosts/LouisAgent.CodingCli";

    /// <summary>Where the coding agent's composition is.</summary>
    private const string Program = $"{CliFolder}/CodingCliComposition.cs";

    /// <summary>Where the coding agent's catalogue is.</summary>
    private const string Catalogue = "demos/louis-agent/hosts/LouisAgent.Coding.Catalog/CodingAgent.cs";

    /// <summary>A context the framework's pages draw in: the docs' address their links read.</summary>
    private static BunitContext Context()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(DocsAddress.GitHub("bosbevk/louis-agent", "main"));
        // The site's words: the code listing's copy button reads them.
        ctx.Services.AddSingleton(new ChatText());
        return ctx;
    }

    /// <summary>A file of the repo, its lines ending as on Linux.</summary>
    private static string Read(string path) =>
        File.ReadAllText(Path.Combine(TestPaths.RepoRoot, path)).ReplaceLineEndings("\n");

    /// <summary>The calls that add a part, each followed by the part's type.</summary>
    private static readonly string[] AddCalls = ["AddPack<", "AddIdentity<"];

    /// <summary>
    /// What an agent's facade adds, by its type's name: <c>AddPack&lt;FilesPack&gt;()</c> and
    /// <c>AddIdentity&lt;CodingIdentity&gt;()</c> give <c>FilesPack</c> and <c>CodingIdentity</c>; <c>AddCoding(</c>
    /// gives nothing.
    /// </summary>
    private static List<string> Built(string catalogue) =>
    [
        .. AddCalls.SelectMany(call => TypesAfter(catalogue, call))
            .Where(name => name.EndsWith("Pack", StringComparison.Ordinal) ||
                           name.EndsWith("Identity", StringComparison.Ordinal))
    ];

    /// <summary>The type named between each of a call's <c>&lt;</c> and the <c>&gt;</c> after it.</summary>
    private static IEnumerable<string> TypesAfter(string text, string call)
    {
        for (int at = text.IndexOf(call, StringComparison.Ordinal);
             at >= 0;
             at = text.IndexOf(call, at + call.Length, StringComparison.Ordinal))
        {
            int start = at + call.Length;
            yield return text[start..text.IndexOf('>', start)];
        }
    }

    /// <summary>
    /// It answers at its address with its heading, then its five sections, each an address of its own.
    /// </summary>
    [Test]
    public void ThePage_HasItsHeading_AndItsSections()
    {
        using var ctx = Context();

        var cut = ctx.Render<GettingStartedPage>();

        Assert.Multiple(() =>
        {
            Assert.That(cut.Find("h1").TextContent.Trim(), Is.EqualTo("Your agent, in one call."));
            Assert.That(cut.FindAll("section[id]").Select(section => section.Id),
                Is.EqualTo(new[] { "top", "what-it-loads", "whose-is-what", "where-it-stands", "where-next" }));
            Assert.That(FrameworkContents.All.Pages.Select(entry => entry.Address), Does.Contain("/getting-started"),
                "in the menu");
        });
    }

    /// <summary>The program it shows is the coding agent's whole composition file, as it stands.</summary>
    [Test]
    public void TheProgram_IsTheCodingAgentsWholeFile()
    {
        using var ctx = Context();

        var cut = ctx.Render<GettingStartedPage>();

        Assert.That(cut.Find("section#top figure.code-listing pre code").TextContent + "\n", Is.EqualTo(Read(Program)));
    }

    /// <summary>What it loads names every identity and every pack the coding agent's catalogue builds.</summary>
    [Test]
    public void WhatItLoads_NamesEveryIdentityAndPack()
    {
        using var ctx = Context();
        var built = Built(Read(Catalogue));

        string loads = ctx.Render<GettingStartedPage>().Find("section#what-it-loads").InnerHtml;

        Assert.Multiple(() =>
        {
            Assert.That(built, Has.Count.GreaterThanOrEqualTo(12), "three identities and nine packs at least");
            Assert.That(built.Where(name => !loads.Contains(name)), Is.Empty);
        });
    }

    /// <summary>
    /// Whose is what says the framework's parts ship as NuGet packages, as they do on GitHub Packages, and never that
    /// packaging them is still to come.
    /// </summary>
    [Test]
    public void WhoseIsWhat_SaysTheFrameworkShipsAsPackages()
    {
        using var ctx = Context();

        string whose = ctx.Render<GettingStartedPage>().Find("section#whose-is-what").TextContent;

        Assert.Multiple(() =>
        {
            Assert.That(whose, Does.Contain("NuGet packages on GitHub Packages"));
            Assert.That(whose, Does.Not.Contain("planned"));
        });
    }

    /// <summary>
    /// It ends with where to go once the agent answers: the guides that change who it is, give it tools and put it on
    /// a website.
    /// </summary>
    [Test]
    public void ItEnds_WithTheGuidesThatComeNext()
    {
        using var ctx = Context();

        var links = ctx.Render<GettingStartedPage>().FindAll("section#where-next a.doc-link")
            .Select(link => link.GetAttribute("href")).ToList();

        Assert.That(links, Has.Some.EndsWith("build-an-identity.md")
            .And.Some.EndsWith("build-a-pack.md").And.Some.EndsWith("spawn-a-site.md"));
    }

    /// <summary>
    /// The run steps read the program's own settings: its two files beside it, which exist, and the user secrets
    /// every program shares, where the key is set.
    /// </summary>
    [Test]
    public void TheSteps_UseTheProgramsOwnSettings()
    {
        using var ctx = Context();

        string steps = ctx.Render<GettingStartedPage>().Find("section#where-it-stands").TextContent;

        Assert.Multiple(() =>
        {
            Assert.That(steps, Does.Contain("appsettings.json").And.Contain("appsettings.Development.json"));
            Assert.That(steps, Does.Contain($"--id {DeveloperSecrets.Id}"));
            Assert.That(steps, Does.Not.Contain(".env"), "the .env files are gone");
            Assert.That(File.Exists(Path.Combine(TestPaths.RepoRoot, CliFolder, "appsettings.json")));
            Assert.That(File.Exists(Path.Combine(TestPaths.RepoRoot, CliFolder, "appsettings.Development.json")));
        });
    }
}
