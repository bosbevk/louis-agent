using System.Text;
using LouisAgent.Core.Audit.Hashing;

namespace LouisAgent.Core.Agent.Audit.Decisions;

/// <summary>
/// A name the model called that no tool has, as the record keeps it: readable when it has a tool name's shape, ASCII
/// letters, digits, <c>_</c> and <c>-</c> up to 64 long, else hashed, since a made-up name can hold anything.
/// </summary>
internal static class UnknownToolName
{
    /// <summary>The longest name a tool may have.</summary>
    private const int LongestName = 64;

    /// <summary>The name as the record keeps it, hashed under <paramref name="key"/> unless tool-shaped.</summary>
    public static string Kept(string name, AuditHashKey key) =>
        IsToolShaped(name) ? name : key.Hash(Encoding.UTF8.GetBytes(name));

    /// <summary>Whether the name has the shape every tool's name has.</summary>
    private static bool IsToolShaped(string name) =>
        name.Length is > 0 and <= LongestName
        && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');
}
