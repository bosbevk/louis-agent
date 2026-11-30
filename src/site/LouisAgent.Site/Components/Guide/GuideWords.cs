namespace LouisAgent.Site.Components.Guide;

/// <summary>
/// What the site's guide says before anyone asks it anything: its title, its greeting and the hint in its box. The
/// bar at the foot of every page and the guide in the landing's lit window read them here, so the visitor meets one
/// guide with one voice wherever it stands.
/// </summary>
/// <remarks>
/// Named words in one place rather than a dictionary keyed by an enum: they are three fixed words a widget is given,
/// not a list a page walks. Without them each widget of the guide would hold its own copy, and the two would drift.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class GuideWords
{
    /// <summary>The guide's name, labelled AI so nobody takes it for a person.</summary>
    public const string Title = "Orbi · AI";

    /// <summary>The hint in the guide's box: ask it anything.</summary>
    public const string Placeholder = "Ask me anything…";

    /// <summary>Who it is, first, so the visitor knows they speak to an AI.</summary>
    private const string Hello = "Hi, I'm Orbi, Louis's AI agent.";

    /// <summary>What it asks the visitor.</summary>
    private const string WhatBringsYou = "What brings you here?";

    /// <summary>The three reasons a visitor comes, for them to pick from.</summary>
    private const string Reasons =
        "A website with an agent, an agent of your own, or a look under the bonnet of how it's built?";

    /// <summary>The guide's first words, before anyone asks anything.</summary>
    public const string Greeting = $"{Hello} {WhatBringsYou} {Reasons}";
}
