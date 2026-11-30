using System.Text.Json;

namespace LouisAgent.SiteNow.GitHub;

/// <summary>The one way GitHub's answers are read.</summary>
/// <remarks>
/// One options object for one wire: GitHub's names are lower case, as the web's defaults read them, and the many
/// fields we don't use are let through, since the answer is GitHub's and not ours to hold to a shape.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0041-json-through-records-by-hand-only-for-bytes.md">ADR 0041: JSON through records</seealso>
public static class GitHubJson
{
    /// <summary>GitHub's options.</summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
