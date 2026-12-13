using System.Text.Json;
using LouisAgent.Core.Agent.Audit.Arguments;
using LouisAgent.Core.Agent.Catalog;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Records.Arguments;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Packs.Docs.Tools;
using LouisAgent.Packs.DotNet;
using LouisAgent.Packs.Files;
using LouisAgent.Packs.Files.Documents;
using LouisAgent.Packs.Git;
using LouisAgent.Packs.Leads.Tools;
using LouisAgent.Packs.Shell;
using LouisAgent.Packs.Site.Tools;
using LouisAgent.Packs.Triage.Tools;
using LouisAgent.Packs.Web;
using LouisAgent.Packs.Web.Currency;
using Microsoft.Extensions.AI;

namespace LouisAgent.Packs.Rules.Tests.Audit;

/// <summary>
/// What a pack's real tools leave readable in the audit line and what they hide, read from the function the engine
/// makes and a call's arguments as the audit reads them. No tool is ever called, so a push or a reset touches nothing.
/// </summary>
public class PackArgumentsTests
{
    /// <summary>Writing a file keeps where it went and hides what was written.</summary>
    [Test]
    public void WriteWorkspaceFile_KeepsThePath_AndHashesTheContent()
    {
        var entries = Read(typeof(WorkspaceFileTools), nameof(WorkspaceFileTools.WriteWorkspaceFile),
            """{"relativePath":"src/a.txt","content":"private words"}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "relativePath"), Is.EqualTo("src/a.txt"));
            Assert.That(IsHashed(entries, "content"), Is.True);
        });
    }

    /// <summary>A rename keeps both paths.</summary>
    [Test]
    public void RenameFileOrDirectory_KeepsBothPaths()
    {
        var entries = Read(typeof(WorkspaceOrganiseTools), nameof(WorkspaceOrganiseTools.RenameFileOrDirectory),
            """{"currentPath":"old/a.txt","newPath":"new/b.txt"}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "currentPath"), Is.EqualTo("old/a.txt"));
            Assert.That(KeptValue(entries, "newPath"), Is.EqualTo("new/b.txt"));
        });
    }

    /// <summary>Reading a table keeps the file and hides the sheet's name, which is part of the file's contents.</summary>
    [Test]
    public void ReadTable_KeepsThePath_AndHashesTheSheet()
    {
        var entries = Read(typeof(DocumentTools), nameof(DocumentTools.ReadTable),
            """{"relativePath":"data/book.xlsx","sheet":"Salaries"}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "relativePath"), Is.EqualTo("data/book.xlsx"));
            Assert.That(IsHashed(entries, "sheet"), Is.True);
        });
    }

    /// <summary>A push keeps the remote's name, the branch and whether it was forced.</summary>
    [Test]
    public void Push_KeepsTheRemoteTheBranchAndTheForce()
    {
        var entries = Read(typeof(GitRemoteTools), nameof(GitRemoteTools.Push),
            """{"remote":"origin","branch":"feature/a","force":true}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "remote"), Is.EqualTo("origin"));
            Assert.That(KeptValue(entries, "branch"), Is.EqualTo("feature/a"));
            Assert.That(KeptValue(entries, "force"), Is.EqualTo("true"));
        });
    }

    /// <summary>A remote given as an address with no scheme is kept as the model sent it.</summary>
    [Test]
    public void Push_KeepsARemoteWithNoScheme()
    {
        var entries = Read(typeof(GitRemoteTools), nameof(GitRemoteTools.Push),
            """{"remote":"git@github.com:owner/repo.git"}""");

        Assert.That(KeptValue(entries, "remote"), Is.EqualTo("git@github.com:owner/repo.git"));
    }

    /// <summary>A remote with a scheme may carry a token, so it is hashed whole and no part of it is kept.</summary>
    [Test]
    public void Push_HashesARemoteWithAScheme_AndKeepsNoPartOfItsToken()
    {
        var entries = Read(typeof(GitRemoteTools), nameof(GitRemoteTools.Push),
            """{"remote":"https://x-access-token:abc@github.com/o/r.git"}""");

        Assert.Multiple(() =>
        {
            Assert.That(IsHashed(entries, "remote"), Is.True);
            Assert.That(entries.Select(entry => entry.Value).OfType<string>(), Has.None.Contains("abc"));
            Assert.That(entries.Select(entry => entry.Value).OfType<string>(), Has.None.Contains("x-access-token"));
        });
    }

    /// <summary>Adding a remote keeps its name and hides its address.</summary>
    [Test]
    public void AddRemote_KeepsTheName_AndHashesTheUrl()
    {
        var entries = Read(typeof(GitRemoteTools), nameof(GitRemoteTools.AddRemote),
            """{"name":"upstream","url":"git@github.com:owner/repo.git"}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "name"), Is.EqualTo("upstream"));
            Assert.That(IsHashed(entries, "url"), Is.True);
        });
    }

    /// <summary>A config value may be a person's name or mail, so setting one keeps nothing.</summary>
    [Test]
    public void SetConfig_KeepsNothing()
    {
        var entries = Read(typeof(GitConfigTools), nameof(GitConfigTools.SetConfig),
            """{"key":"user.email","value":"someone@example.com"}""");

        Assert.That(entries.Select(entry => entry.Value), Has.All.Null);
    }

    /// <summary>A commit message is free text, so it is hashed.</summary>
    [Test]
    public void Commit_HashesTheMessage() =>
        Assert.That(IsHashed(Read(typeof(GitChangeTools), nameof(GitChangeTools.Commit),
            """{"message":"fix the thing"}"""), "message"), Is.True);

    /// <summary>An author is a person, so the search for one hides the name.</summary>
    [Test]
    public void SearchCommits_HashesTheAuthor() =>
        Assert.That(IsHashed(Read(typeof(GitHistoryTools), nameof(GitHistoryTools.SearchCommits),
            """{"author":"Jane Doe"}"""), "author"), Is.True);

    /// <summary>Running a program keeps which project and configuration, and hides what it was given and read.</summary>
    [Test]
    public void DotNetRun_KeepsTheProjectAndConfiguration_AndHashesWhatItWasGiven()
    {
        var entries = Read(typeof(DotNetTools), nameof(DotNetTools.DotNetRun),
            """{"project":"src/App","configuration":"Release","arguments":"--token abc","standardInput":"secret"}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "project"), Is.EqualTo("src/App"));
            Assert.That(KeptValue(entries, "configuration"), Is.EqualTo("Release"));
            Assert.That(IsHashed(entries, "arguments"), Is.True);
            Assert.That(IsHashed(entries, "standardInput"), Is.True);
        });
    }

    /// <summary>Running a script file keeps its path and whether it ran strict, and hides an inline script.</summary>
    [Test]
    public void BashRun_KeepsTheScriptPathAndStrict_AndHashesTheScript()
    {
        var entries = Read(typeof(BashTools), nameof(BashTools.BashRun),
            """{"script":"echo hi","scriptPath":"tools/run.sh","strict":false}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "scriptPath"), Is.EqualTo("tools/run.sh"));
            Assert.That(KeptValue(entries, "strict"), Is.EqualTo("false"));
            Assert.That(IsHashed(entries, "script"), Is.True);
        });
    }

    /// <summary>A pip specifier may be an address or carry credentials, so it is hashed.</summary>
    [Test]
    public void PythonInstallPackages_HashesThePackages() =>
        Assert.That(IsHashed(Read(typeof(PythonTools), nameof(PythonTools.PythonInstallPackages),
            """{"packages":"requests numpy>=2"}"""), "packages"), Is.True);

    /// <summary>A search keeps how recent it asked for, and hides its words and the site it was narrowed to.</summary>
    [Test]
    public void WebSearch_KeepsTheFreshness_AndHashesTheQueryAndSite()
    {
        var entries = Read(typeof(WebTools), nameof(WebTools.WebSearch),
            """{"query":"private words","site":"example.com","freshness":"week"}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "freshness"), Is.EqualTo("week"));
            Assert.That(IsHashed(entries, "query"), Is.True);
            Assert.That(IsHashed(entries, "site"), Is.True);
        });
    }

    /// <summary>An address may carry a token or name a private page, so fetching one keeps nothing of it.</summary>
    [Test]
    public void FetchUrl_HashesTheUrl() =>
        Assert.That(IsHashed(Read(typeof(WebTools), nameof(WebTools.FetchUrl),
            """{"url":"example.com/page"}"""), "url"), Is.True);

    /// <summary>Converting money keeps the two currency codes.</summary>
    [Test]
    public void ConvertCurrency_KeepsTheTwoCodes()
    {
        var entries = Read(typeof(CurrencyTools), nameof(CurrencyTools.ConvertCurrency),
            """{"amount":12.5,"from":"ZAR","to":"USD"}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "from"), Is.EqualTo("ZAR"));
            Assert.That(KeptValue(entries, "to"), Is.EqualTo("USD"));
        });
    }

    /// <summary>Reading a doc keeps its path.</summary>
    [Test]
    public void ReadDoc_KeepsThePath() =>
        Assert.That(KeptValue(Read(typeof(DocsTools), nameof(DocsTools.ReadDoc),
            """{"path":"adr/0001-a.md"}"""), "path"), Is.EqualTo("adr/0001-a.md"));

    /// <summary>Showing a page keeps its address.</summary>
    [Test]
    public void ShowPage_KeepsThePath() =>
        Assert.That(KeptValue(Read(typeof(SiteTools), nameof(SiteTools.ShowPage),
            """{"path":"/framework/packs"}"""), "path"), Is.EqualTo("/framework/packs"));

    /// <summary>A card is the agent's words to a visitor, so it keeps nothing.</summary>
    [Test]
    public void ShowCard_KeepsNothing() =>
        Assert.That(Read(typeof(CardTools), nameof(CardTools.ShowCard),
                """{"topic":"BOOKING","title":"The garden room","subtitle":"Karoo"}""").Select(entry => entry.Value),
            Has.All.Null);

    /// <summary>Sorting a case keeps which run, and hides the department it chose and why.</summary>
    [Test]
    public void SortCase_KeepsTheRunId_AndHashesTheDepartmentAndTheReason()
    {
        var entries = Read(typeof(TriageTools), nameof(TriageTools.SortCase),
            """{"runId":"run-1","department":"billing","why":"it names an invoice"}""");

        Assert.Multiple(() =>
        {
            Assert.That(KeptValue(entries, "runId"), Is.EqualTo("run-1"));
            Assert.That(IsHashed(entries, "department"), Is.True);
            Assert.That(IsHashed(entries, "why"), Is.True);
        });
    }

    /// <summary>A lead is a person's name, how to reach them and what they want, so it keeps nothing.</summary>
    [Test]
    public void SendLead_KeepsNothing() =>
        Assert.That(Read(typeof(LeadTools), nameof(LeadTools.SendLead),
                """{"name":"Jane","contact":"jane@example.com","wants":"a room on Friday"}""")
            .Select(entry => entry.Value), Has.All.Null);

    /// <summary>The entries a call of this tool's real function would leave, with the call never made.</summary>
    private static IReadOnlyList<AuditArgument> Read(Type tools, string method, string sent)
    {
        var function = AgentCatalog.FunctionOf(tools.GetMethod(method)!, _ => null!);
        var arguments = new AIFunctionArguments(JsonSerializer.Deserialize<Dictionary<string, object?>>(sent)!);
        return AuditArguments.Of(function, arguments, AuditArgumentRules.Of(function), AuditHashKey.Process,
            new HostLimits()).Declared;
    }

    /// <summary>The readable value kept for this argument, or null when none was.</summary>
    private static string? KeptValue(IEnumerable<AuditArgument> entries, string name) =>
        entries.Single(entry => entry.Name == name).Value;

    /// <summary>Whether this argument is kept only as a hash, with nothing readable.</summary>
    private static bool IsHashed(IEnumerable<AuditArgument> entries, string name)
    {
        var entry = entries.Single(candidate => candidate.Name == name);
        return entry is { Value: null, Hash: not null };
    }
}
