using LouisAgent.Web.Controls.Lists;

namespace LouisAgent.Web.Framework.Content;

/// <summary>
/// What Getting started tells beside its program: whose is what, and the steps that run the coding agent from its
/// own settings, each written from the repo as it stands.
/// </summary>
/// <remarks>
/// The page's lists as data, so the page only configures the framework's parts (ADR 0125).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0125-a-site-is-configured-framework-components.md">ADR 0125: a site is configured framework components</seealso>
public static class GettingStarted
{
    /// <summary>What you write, and what you take from the framework.</summary>
    public static readonly IReadOnlyList<Term> WhoseIsWhat =
    [
        new(["Program.cs", "AddCoding"],
            "Yours. The program starts a host, and AddCoding names the identities and packs it loads."),
        new(["identity/", "config/"],
            "Yours too. Who your agent is, as markdown you can read, and the settings it runs with."),
        new(["LouisAgent.Core", "LouisAgent.Cli"],
            "The framework's. The engine runs the loop, and this host puts it in the terminal."),
        new(["packs/tools/"],
            """
            Ready-made packs. Each one is something an agent can do, and you name it in your catalogue or leave it out.
            """)
    ];

    /// <summary>The steps from a fresh clone to the coding agent answering in the terminal.</summary>
    public static readonly IReadOnlyList<Step> RunIt =
    [
        new("Copy the settings.",
            """
            Copy `demos/louis-agent/config/.env.example` to `.env` beside it, and `.env.secrets.example` to `.env.secrets`.
            """),
        new("Name a model.",
            """
            Put your Anthropic key in `.env.secrets` as `Llm__Profiles__anthropic__ApiKey`, or run a local model through Ollama with `Llm__Profile=ollama`.
            """),
        new("Run it.",
            """
            From `demos/louis-agent/hosts/LouisAgent.CodingCli`, type `dotnet run`. Its launch profile points it at the demo's `config/` folder.
            """)
    ];

    /// <summary>The order the settings are read in, the first that sets a name winning.</summary>
    public static readonly IReadOnlyList<Term> SettingsOrder =
    [
        new(["your shell"],
            "What is set already wins, so one run can switch, as `Llm__Profile=ollama dotnet run` does."),
        new([".env.secrets"], "Your keys, kept out of git."),
        new([".env"], "The demo's settings."),
        new(["appsettings.json"], "Every setting at its default, beside the program, read last.")
    ];
}
