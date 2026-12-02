using LouisAgent.Abstractions.Words;
using LouisAgent.Web.Controls.Lists;
using LouisAgent.Web.Framework.Content.Start.Parts;

namespace LouisAgent.Web.Framework.Content.Start;

/// <summary>
/// What Getting started tells beside its program: whose is what, where a local run's settings come from, and the
/// steps that run the coding agent, each written from the repo as it stands.
/// </summary>
/// <remarks>
/// The page's lists as data, so the page only configures the framework's parts (ADR 0125), each a dictionary factory
/// keyed by its parts (ADR 0132).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class GettingStarted
{
    /// <summary>What you write, and what you take from the framework.</summary>
    public static readonly PartWords<WhoseFiles, Term> WhoseIsWhat = PartWords<WhoseFiles, Term>.Of(files =>
        files switch
        {
            WhoseFiles.YourProgram => new Term(["Program.cs", "AddCoding"],
                "Yours. The program starts a host, and AddCoding names the identities and packs it loads."),
            WhoseFiles.YourIdentityAndSettings => new Term(["identity/", "appsettings.json"],
                "Yours too. Who your agent is, as markdown you can read, and the settings it runs with."),
            WhoseFiles.TheFramework => new Term(["LouisAgent.Core", "LouisAgent.Cli"],
                "The framework's. The engine runs the loop, and this host puts it in the terminal."),
            WhoseFiles.ThePacks => new Term(["packs/tools/"],
                """
                Ready-made packs. Each one is something an agent can do, and you name it in your catalogue or leave it out.
                """),
            _ => throw new ArgumentOutOfRangeException(nameof(files), files, null)
        });

    /// <summary>Where a local run's settings come from, the first that sets a name winning.</summary>
    public static readonly PartWords<SettingsSource, Term> SettingsOrder = PartWords<SettingsSource, Term>.Of(source =>
        source switch
        {
            SettingsSource.YourShell => new Term(["your shell"],
                "What is set already wins, so one run can switch, as `Llm__Profile=ollama dotnet run` does."),
            SettingsSource.YourUserSecrets => new Term(["your user secrets"],
                "Your keys, kept in your user profile and out of git, read in a local run."),
            SettingsSource.DevelopmentFile => new Term(["appsettings.Development.json"],
                "What a local run changes, such as the demo's folders, beside the program."),
            SettingsSource.AppSettings => new Term(["appsettings.json"],
                "Every setting there is, at its default, beside the program."),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, null)
        });

    /// <summary>The steps from a fresh clone to the coding agent answering in the terminal.</summary>
    public static readonly PartWords<RunStep, Step> RunIt = PartWords<RunStep, Step>.Of(step => step switch
    {
        RunStep.SetYourKey => new Step("Set your key.",
            """
            Type `dotnet user-secrets set "Llm:Profiles:anthropic:ApiKey" "your key" --id louis-agent`. Every program here reads it in a local run, and it never enters the repository.
            """),
        RunStep.OrALocalModel => new Step("Or run a local model.",
            """
            To use a model through Ollama instead, set `Llm:Profile` to `ollama` in the program's `appsettings.Development.json`, or `Llm__Profile=ollama` in your shell.
            """),
        RunStep.RunIt => new Step("Run it.",
            """
            From `demos/louis-agent/hosts/LouisAgent.CodingCli`, type `dotnet run`. Its launch profile runs it as Development, so it reads its `appsettings.Development.json` and your key.
            """),
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, null)
    });
}
