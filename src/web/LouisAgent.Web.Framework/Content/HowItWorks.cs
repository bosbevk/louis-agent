using LouisAgent.Abstractions.Words;
using LouisAgent.Web.Controls.Lists;
using LouisAgent.Web.Framework.Content.Parts;

namespace LouisAgent.Web.Framework.Content;

/// <summary>
/// What How it works tells beside its picture of a turn (F164.1, step 10): the chat pipeline's layers in their real
/// order (<c>ChatPipeline</c>), the web with the backend, every identity and every pack in the repo with a line each
/// from its own description, and the rules every turn keeps with the ADR each comes from.
/// </summary>
/// <remarks>
/// The page's lists as data, so the page only configures the framework's parts (ADR 0125), each list a dictionary
/// factory keyed by its parts (ADR 0132); the page's test holds every identity and pack on the disk to these lists,
/// and the layers to the pipeline's middleware.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class HowItWorks
{
    /// <summary>
    /// The layers every request to the model goes through, outermost first, as the pipeline builds them.
    /// </summary>
    public static readonly PartWords<TurnLayer, Term> Layers = PartWords<TurnLayer, Term>.Of(layer => layer switch
    {
        TurnLayer.ToolLoop => new(["the tool loop"],
            "Runs the tools the model asks for, up to 10 rounds a message. Every call passes the guards first."),
        TurnLayer.ToolsKept => new(["the tools kept"],
            """
            On the last round, sends the same tool list with tool use switched off.
            The model answers in text, and the request still matches the ones before it.
            """),
        TurnLayer.Budgets => new(["the budgets"],
            "Asks the site's budgets before each round is sent, so a request at a limit is never sent at all."),
        TurnLayer.Usage => new(["the usage"], "Writes every request to the ledger, each round as a record of its own."),
        TurnLayer.CutOffCalls => new(["the cut-off calls"],
            "Marks a tool call that the output limit cut short, so it is never run."),
        TurnLayer.Trace => new(["the trace"], "Traces the request and its answer with OpenTelemetry."),
        TurnLayer.Replay => new(["the replay"],
            "Answers from a recorded run when one is kept, so a replay costs nothing."),
        _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, null)
    });

    /// <summary>How a website and the backend meet.</summary>
    public static readonly PartWords<WebPart, Term> TheWeb = PartWords<WebPart, Term>.Of(part => part switch
    {
        WebPart.FrameworkWeb => new(["LouisAgent.Web"],
            "What every site is built on. It is Blazor WebAssembly, so the site is C# running in the browser."),
        WebPart.SiteHost => new(["the site's host"],
            "Draws each page as HTML a search engine can read. Then the app takes over in the browser."),
        WebPart.Api => new(["LouisAgent.Api"],
            "Holds the sessions, and streams each turn back as server-sent events while it is written."),
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
    });

    /// <summary>Every identity in the repo, who it is, in a line.</summary>
    public static readonly PartWords<RepoIdentity, Term> Identities = PartWords<RepoIdentity, Term>.Of(identity =>
        identity switch
        {
            RepoIdentity.Coding => new(["LouisAgent.Identities.Coding"],
                "The coding agent, in Rider and the terminal."),
            RepoIdentity.Triage => new(["LouisAgent.Identities.Triage"], "A team that triages a service's errors."),
            RepoIdentity.Guide => new(["LouisAgent.Identities.Guide"],
                "The guide on louis-agent.dev, who answers visitors and shows them round."),
            RepoIdentity.Framework => new(["LouisAgent.Identities.Framework"],
                "The framework's Orbi, who answers developers on this site from the docs."),
            RepoIdentity.Showroom => new(["LouisAgent.Identities.Showroom"],
                "The agents of the showroom's three made-up businesses."),
            _ => throw new ArgumentOutOfRangeException(nameof(identity), identity, null)
        });

    /// <summary>Every pack in the repo, what it can do, in a line.</summary>
    public static readonly PartWords<RepoPack, Term> Packs = PartWords<RepoPack, Term>.Of(pack => pack switch
    {
        RepoPack.Files => new(["LouisAgent.Packs.Files"],
            "The workspace's files. Read, write, search, and PDF, Word and Excel as text."),
        RepoPack.Git => new(["LouisAgent.Packs.Git"], "Git. Status, diffs, branches, commits, merges and history."),
        RepoPack.DotNet => new(["LouisAgent.Packs.DotNet"], "The .NET SDK. Build, test, run and restore projects."),
        RepoPack.Shell => new(["LouisAgent.Packs.Shell"], "Python, PowerShell and bash scripts."),
        RepoPack.Web => new(["LouisAgent.Packs.Web"],
            "The web. Search, read a page, check a quote, convert the money it names."),
        RepoPack.Docs => new(["LouisAgent.Packs.Docs"], "A project's own docs. List, read and search its markdown."),
        RepoPack.Calculator => new(["LouisAgent.Packs.Calculator"],
            "Sums worked out in code, so a model doesn't do them in its head."),
        RepoPack.Leads => new(["LouisAgent.Packs.Leads"], "Tells a site's owner that someone is interested."),
        RepoPack.Site => new(["LouisAgent.Packs.Site"], "Takes a visitor to a page of the site, and to a place on it."),
        RepoPack.Triage => new(["LouisAgent.Packs.Triage"],
            "What a team triages a service's errors with, starting from the error feed."),
        _ => throw new ArgumentOutOfRangeException(nameof(pack), pack, null)
    });

    /// <summary>The rules every turn keeps, each held in code.</summary>
    public static readonly PartWords<TurnRule, Term> Rules = PartWords<TurnRule, Term>.Of(rule => rule switch
    {
        TurnRule.ArgumentsAsData => new(["arguments as data"],
            """
            A tool gets its arguments as data, never pasted into a shell command,
            so model text can't become a new command.
            """),
        TurnRule.GuardTheContext => new(["guard the context"],
            """
            A tool result over 50,000 characters is summarised, a cut-off call is never run,
            and a failure says why it failed.
            """),
        TurnRule.HistoryIsAppendOnly => new(["history is append-only"],
            "Nothing edits the system prompt, the tools or an earlier message. A finished turn is kept whole."),
        TurnRule.MeasureEveryRequest => new(["measure every request"],
            "Every request is priced in the ledger. A cost nobody knows is written as unknown, never as nought."),
        TurnRule.TakeASitesNo => new(["take a site's no"],
            "Every fetch obeys robots.txt and a page's no-AI signals, and says honestly what it is."),
        _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, null)
    });
}
