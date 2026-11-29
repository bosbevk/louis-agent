namespace LouisAgent.Web.Testing.Styles.Sheets;

/// <summary>
/// The page names a card sets again inside itself, each beside the name a theme gives a card for it (F185.1). The
/// tests of the card's tool and of a theme's contrast both ask this one list, so they can't drift apart.
/// </summary>
/// <remarks>
/// One list on one type, since no test project references another and a copy in each had already lost a name
/// (ADR 0123).
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0123-ask-the-type.md">ADR 0123: ask the type</seealso>
public static class CardNames
{
    /// <summary>Each text or line name a piece inside a card reads, beside the card's name for it.</summary>
    public static IReadOnlyDictionary<string, string> ForWords { get; } = new Dictionary<string, string>
    {
        ["--bs-emphasis-color"] = "--web-pane-ink",
        ["--web-bright"] = "--web-pane-bright",
        ["--bs-body-color"] = "--web-pane-text",
        ["--web-soft-text"] = "--web-pane-soft-text",
        ["--bs-secondary-color"] = "--web-pane-quiet-text",
        ["--bs-tertiary-color"] = "--web-pane-faint-text",
        ["--bs-link-color"] = "--web-pane-link",
        ["--bs-border-color"] = "--web-pane-line",
        ["--bs-success-text-emphasis"] = "--web-pane-done-text",
        ["--web-ok"] = "--web-pane-ok",
        ["--bs-warning"] = "--web-pane-warning",
        ["--web-tag-ink"] = "--web-pane-tag-ink"
    };

    /// <summary>
    /// The number form of each of those words a theme writes in both forms, which a see-through colour reads: what
    /// is done, what is in place and what is still open.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ForWordsAsNumbers { get; } = new Dictionary<string, string>
    {
        ["--web-success-text-rgb"] = "--web-pane-done-text-rgb",
        ["--web-ok-rgb"] = "--web-pane-ok-rgb",
        ["--bs-warning-rgb"] = "--web-pane-warning-rgb"
    };

    /// <summary>
    /// Each ground name a piece inside a card reads, beside the card's name for it: the page, a panel, the menu and
    /// what is set into the page.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ForGrounds { get; } = new Dictionary<string, string>
    {
        ["--bs-body-bg"] = "--web-pane-page-fill",
        ["--bs-secondary-bg"] = "--web-pane-panel-fill",
        ["--bs-tertiary-bg"] = "--web-pane-menu-fill",
        ["--web-inset-fill"] = "--web-pane-inset-fill"
    };

    /// <summary>
    /// The number form of each ground a theme writes in both forms, which a see-through ground reads: the page, a
    /// panel and the menu.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ForGroundsAsNumbers { get; } = new Dictionary<string, string>
    {
        ["--bs-body-bg-rgb"] = "--web-pane-page-fill-rgb",
        ["--bs-secondary-bg-rgb"] = "--web-pane-panel-fill-rgb",
        ["--bs-tertiary-bg-rgb"] = "--web-pane-menu-fill-rgb"
    };

    /// <summary>Every page name a card sets again, in either form, beside the card's name for it.</summary>
    public static IReadOnlyDictionary<string, string> All { get; } = new[]
        {
            ForWords, ForWordsAsNumbers, ForGrounds, ForGroundsAsNumbers
        }
        .SelectMany(names => names)
        .ToDictionary(name => name.Key, name => name.Value);
}
