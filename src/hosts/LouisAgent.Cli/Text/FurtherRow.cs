using LouisAgent.Abstractions.Messages;

namespace LouisAgent.Cli.Text;

/// <summary>
/// A row that a text goes on in. No line of the chat's own begins as far in as it does, which is how a person tells the
/// two apart.
/// </summary>
internal static class FurtherRow
{
    /// <summary>What it starts with.</summary>
    public const string Start = "      ";

    /// <summary>
    /// The text with each line of it but the first on such a row, and a code for each character that doesn't show. The
    /// terminal itself breaks a line that is too long.
    /// </summary>
    public static string SetIn(string text) =>
        string.Join($"{Environment.NewLine}{Start}", VisibleText.EscapeLines(text));
}
