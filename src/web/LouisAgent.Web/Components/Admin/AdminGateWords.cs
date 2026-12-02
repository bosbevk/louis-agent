using LouisAgent.Abstractions.Words;

namespace LouisAgent.Web.Components.Admin;

/// <summary>The admin's key box's words, one entry a part; the help in Markdown, for its code.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0132-words-come-from-a-dictionary-factory.md">ADR 0132: words come from a dictionary factory</seealso>
public static class AdminGateWords
{
    /// <summary>Each part's words.</summary>
    public static readonly PartWords<AdminGatePart, string> Words =
        PartWords<AdminGatePart, string>.Of(part => part switch
        {
            AdminGatePart.KeyHelp =>
                "The portal's key is `Api:Admin:Key` (or `Api:ApiKey`) in the host's settings. Enter it here. " +
                "It's kept in this browser, apart from the chat's key.",
            AdminGatePart.KeyLabel => "The key",
            AdminGatePart.Save => "Save and reload",
            _ => throw new ArgumentOutOfRangeException(nameof(part), part, null)
        });
}
